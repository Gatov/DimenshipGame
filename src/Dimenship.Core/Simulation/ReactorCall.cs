using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// What a reactor's program came to: the recipe it chose and the whole kits of it to call, the stock order's
/// job when it is one, and the readings of stock that were false on the way.
/// <para>
/// With no kits, <paramref name="Recipe"/> says the program chose one that cannot be called now, and null that
/// it chose none: then <paramref name="Unmet"/> names what it looked for and did not find, and is empty when
/// nothing was wanted.
/// </para>
/// </summary>
internal sealed record ReactorDecision(
    SchematicDefinition? Recipe, int Kits, TaskInstance? StockJob, IReadOnlyList<StockAtLeast> Unmet)
{
    /// <summary>
    /// What the reactor will read once it has called these kits, filled in for the snapshot only, and null
    /// for one that can call nothing.
    /// </summary>
    public RoomWait? OnceCalled { get; init; }
}

/// <summary>
/// Runs an empty reactor's program (<c>docs/superpowers/specs/2026-12-18-reactor-program-design.md</c>,
/// Decisions 2 to 5) and answers what it would call, changing nothing. The call makes the batch from the
/// answer, and the reading after a command and the snapshot ask the same question, so the reactor a player
/// reads while paused is the one the next tick runs.
/// <para>
/// Nothing about priority or source is decided here: both are the program's lines, which is the point of the
/// design. What is here is the two limits <c>fill</c> and <c>batch</c> carry, never more than needed and
/// never more than storage can pay for, and the kernel's own, never more than fits.
/// </para>
/// </summary>
internal sealed class ReactorCall(ContentCatalog catalog, WorldState state, StorageMath storages, Needs needs)
{
    /// <summary>
    /// What <paramref name="reactor"/> would call now. <paramref name="stockJob"/> is the job of its first
    /// stock order by rank, or null. <paramref name="spoken"/> and <paramref name="promised"/> are what
    /// reactors asked before this one would take from storage and would make, when the call is only being
    /// forecast; null in the call itself, where each of them has its batch and its kits set aside already.
    /// </summary>
    public ReactorDecision Decide(
        FacilityInstance reactor, TaskInstance? stockJob,
        IReadOnlyDictionary<ItemId, long>? spoken, IReadOnlyDictionary<ItemId, long>? promised)
    {
        var readings = new Readings(this, reactor, stockJob is not null, spoken, promised);
        var outcome = ProgramRunner.Run(ProgramOf(reactor), readings);

        SchematicDefinition recipe;
        long wanted;
        switch (outcome.Step)
        {
            case null:
                return new ReactorDecision(null, 0, null, outcome.Unmet);
            case MakeStep make:
                recipe = catalog.Schematics.Get(make.Recipe);
                wanted = Math.Min(make.Runs ?? int.MaxValue,
                    IntMath.CeilDiv(readings.Needed(recipe.Output.Item), recipe.Output.Quantity));
                stockJob = null;
                break;
            case MakeOrderedStockStep stock when stockJob is not null:
                recipe = catalog.Schematics.Get(stockJob.Produce.Schematic);
                wanted = Math.Min(stock.Runs ?? int.MaxValue, RoomList.RunsLeft(stockJob));
                break;
            case MakeOrderedStockStep:
                return new ReactorDecision(null, 0, null, outcome.Unmet);
            default:
                throw new InvalidOperationException(
                    $"A program step of type {outcome.Step.GetType().Name} is no reactor's.");
        }

        if (wanted <= 0)
        {
            // Reached with nothing needed, by a program that did not ask first: never more than needed.
            return new ReactorDecision(null, 0, null, outcome.Unmet);
        }

        if (!IsUnlocked(recipe.Id))
        {
            return new ReactorDecision(recipe, 0, stockJob, outcome.Unmet);
        }

        foreach (var input in recipe.Inputs)
        {
            wanted = Math.Min(wanted, Math.Max(0, readings.Stock(input.Item)) / input.Quantity);
        }

        var kits = new RoomReadings(storages, reactor, recipe, (int)wanted).MostThatFit((int)wanted);
        return new ReactorDecision(recipe, kits, stockJob, outcome.Unmet);
    }

    /// <summary>
    /// Whether the reactor's program has a line that makes the item, by a recipe the campaign has unlocked:
    /// whether it will ever be any help to a factory short of it, whatever it is doing now.
    /// </summary>
    public bool CanMake(FacilityInstance reactor, ItemId item) =>
        ProgramText.Steps(ProgramOf(reactor).Body).OfType<MakeStep>().Any(make =>
            IsUnlocked(make.Recipe) && catalog.Schematics.Get(make.Recipe).Output.Item == item);

    private bool IsUnlocked(SchematicId recipe) => state.Progress.UnlockedSchematics.Contains(recipe);

    // Never another program in its place, as a factory's is not: the player would be shown one and run another.
    private RoomProgram ProgramOf(FacilityInstance reactor) =>
        (reactor.Program is { } chosen ? catalog.Program(chosen) : null)
        ?? throw new InvalidOperationException(
            $"Reactor '{reactor.Id}' runs program '{reactor.Program}', which the catalog does not hold.");

    /// <summary>
    /// A reactor's readings. A factory's words throw, as a reactor's do in a factory
    /// (<see cref="RoomReadings"/>): the loader refuses them, and a reactor has no job for them to be about.
    /// </summary>
    private sealed class Readings(
        ReactorCall call, FacilityInstance reactor, bool stockIsOrdered,
        IReadOnlyDictionary<ItemId, long>? spoken, IReadOnlyDictionary<ItemId, long>? promised)
        : IRoomReadings
    {
        public bool RoomIsEmpty => reactor.Batch is null && reactor.PendingScrap == 0;

        public bool StockIsOrdered => stockIsOrdered;

        public long Needed(ItemId item) => call.Needed(item, reactor.Id, promised?.GetValueOrDefault(item) ?? 0);

        public long Stock(ItemId item) => call.Free(item) - (spoken?.GetValueOrDefault(item) ?? 0);

        public int TotalNeeded => throw NotAReactorsWord("total_needed");

        public bool Fits(int kits) => throw NotAReactorsWord("total_needed fits room");

        private static InvalidOperationException NotAReactorsWord(string word) =>
            new($"A reactor was asked for {word}, which only a room with a job answers.");
    }

    private long Needed(ItemId item, ExecutorId asking, long promised) => needs.StillToMake(item, asking, promised);

    private long Free(ItemId item) => storages.Free(state.Vessel.Hold, item);
}
