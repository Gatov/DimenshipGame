using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>Why a room calls nothing now, or <see cref="None"/> when it calls something.</summary>
internal enum CallRefusal
{
    None,

    /// <summary>Its program came to no job, or to one of nothing: what a <c>min(need, n)</c> is while nothing is needed.</summary>
    NothingToDo,

    /// <summary>The recipe is one the campaign has not unlocked. The lines after it are not tried.</summary>
    Locked,

    /// <summary>There is a job, and no load line was reached that loads for it.</summary>
    NoLoadRule,

    /// <summary><c>load what job needs</c> for a product made from several things, which names none of them.</summary>
    SourceNotNamed,

    /// <summary>There is a job, and storage, the room or its line cannot take one batch of it now.</summary>
    CannotCall,
}

/// <summary>
/// What a room's program came to: the product, the recipe and the batches to call, the ordered job when it is
/// one, and why nothing is called when nothing is.
/// <para>
/// <paramref name="Product"/> is null when no job was chosen, and <paramref name="Recipe"/> while the source is
/// not known. <paramref name="Waiting"/> is the job to keep for the others to read (<see cref="WaitingJob"/>).
/// <paramref name="Unmet"/> is what one load from each source the load lines looked for would take, in the order
/// they looked, when none was found: any one would do. <paramref name="Missing"/> is the first input storage is
/// short of, and by how much, for what is asked of the others: one batch of ordered work, or all of a job the
/// program chose. Null when nothing is short.
/// </para>
/// </summary>
internal sealed record RoomDecision(
    ItemId? Product, SchematicDefinition? Recipe, int Batches, TaskInstance? Ordered,
    WaitingJob? Waiting, IReadOnlyList<ItemAmount> Unmet, CallRefusal Refusal,
    ItemAmount? Missing = null);

/// <summary>
/// One empty room as the snapshot is told of it: what its program comes to, what it will read once it has called
/// (<paramref name="OnceCalled"/>, null when it calls nothing), and the factory that will make what it lacks.
/// Worked out by the engine because the snapshot's builder cannot run a call.
/// </summary>
internal sealed record RoomReading(RoomDecision Decision, RoomWait? OnceCalled, ExecutorId? AnsweredBy);

/// <summary>
/// What the rooms and deliveries decided so far in a call would change once made, so that each later one is decided
/// in the world they leave: the stock taken and where it is bound, what is being made, the ordered runs no longer
/// waiting for a kit, the rooms given over to an order, and the waiting jobs chosen again.
/// <para>
/// The call is decided whole against this and then made, and a reading while paused is the same deciding with nothing
/// made. A call that decided each room in the world the ones before had already changed, beside a forecast that kept a
/// tally, was one rule written twice.
/// </para>
/// </summary>
internal sealed class CallTally
{
    /// <summary>Stock the rooms and deliveries before would take from the hold.</summary>
    public Dictionary<ItemId, long> Spoken { get; } = new();

    /// <summary>What the batches called before would count as coming (<see cref="Needs.Coming"/>).</summary>
    public Dictionary<ItemId, long> Promised { get; } = new();

    /// <summary>What ordered work would stop asking for, its kits being called.</summary>
    public Dictionary<ItemId, long> Answered { get; } = new();

    /// <summary>The rooms that would hold a batch for an order, whose goods an order has spoken for (<see cref="Needs.Coming"/>).</summary>
    public HashSet<ExecutorId> OnOrders { get; } = new();

    /// <summary>The waiting job each room asked before would be left with, null for none.</summary>
    public Dictionary<ExecutorId, WaitingJob?> Waiting { get; } = new();

    private readonly Dictionary<StorageId, List<ItemAmount>> _bound = new();

    /// <summary>
    /// What the calls and deliveries before would have on their way into a storage, beside the hauls there are
    /// (<see cref="StorageMath.StillToLoadInto"/>). Null when nothing is.
    /// </summary>
    public IReadOnlyList<ItemAmount>? BoundFor(StorageId storage) => _bound.GetValueOrDefault(storage);

    public void Bind(StorageId storage, ItemId item, long quantity)
    {
        if (!_bound.TryGetValue(storage, out var bound))
        {
            _bound[storage] = bound = new List<ItemAmount>();
        }

        StorageMath.AddTo(bound, item, quantity);
    }

    public static void Add(Dictionary<ItemId, long> tally, ItemId item, long quantity) =>
        tally[item] = tally.GetValueOrDefault(item) + quantity;
}

/// <summary>
/// Runs an empty room's program (facility programs spec, Decisions 1 to 5) and answers what it would call,
/// changing nothing. The call makes the batch from the answer, and the reading after a command and the snapshot
/// take the same answers, so the room a player reads while paused is the one the next tick runs.
/// <para>
/// Nothing about priority, amount or source is decided here: each is a line of the program, which is the point
/// of the design. What is here is the kernel's own two limits, which no line can lift: whole batches storage
/// can pay for, and never more than fit.
/// </para>
/// </summary>
internal sealed class RoomCall(ContentCatalog catalog, WorldState state, StorageMath storages, EngineOrderWorld orders, Needs needs)
{
    /// <summary>
    /// What <paramref name="room"/> would call now. <paramref name="firstOrdered"/> is the first unfinished job
    /// orders have for it by rank, or null, and <paramref name="tally"/> what the rooms and deliveries decided
    /// before it would change.
    /// </summary>
    public RoomDecision Decide(FacilityInstance room, TaskInstance? firstOrdered, CallTally tally)
    {
        var readings = new Readings(this, room, firstOrdered, tally);
        var end = RuleRunner.Run(ProgramOf(room), readings);
        if (readings.Job is not { } job)
        {
            return Nothing;
        }

        var recipe = job.Recipe;
        if (readings.Load is not { } loading)
        {
            var sources = end.Unmet
                .Select(u => (u.Batches, Input: InputOf(RecipeTaking(job, u.Item), u.Item)))
                .Where(u => u.Input is not null)
                .Select(u => new ItemAmount(u.Input!.Value.Item, u.Batches * u.Input.Value.Quantity))
                .ToList();
            return sources.Count == 0
                ? Refuse(CallRefusal.NoLoadRule)
                : Refuse(CallRefusal.CannotCall, sources) with
                {
                    Missing = sources[0] with { Quantity = sources[0].Quantity - readings.Stock(sources[0].Item) },
                };
        }

        if (loading.Item is { } source)
        {
            if (RecipeTaking(job, source) is not { } named)
            {
                return Refuse(CallRefusal.NoLoadRule);
            }

            recipe = named;
        }
        else if (recipe is null)
        {
            return Refuse(CallRefusal.SourceNotNamed);
        }

        if (!orders.IsUnlocked(recipe.Id))
        {
            return Refuse(CallRefusal.Locked);
        }

        var batches = (long)Wanted(recipe);
        foreach (var input in recipe.Inputs)
        {
            batches = Math.Min(batches, Math.Max(0, readings.Stock(input.Item)) / input.Quantity);
        }

        var reached = orders.FastestLine(state.Vessel.Hold, room.LocalStorage) is not null;
        var called = reached
            ? RoomFit.MostThatFit(storages, room, recipe, (int)batches, tally.BoundFor(room.LocalStorage))
            : 0;
        return called == 0
            ? Refuse(CallRefusal.CannotCall) with { Missing = FirstShort(recipe) }
            : new RoomDecision(job.Product, recipe, called, job.Ordered, null, Array.Empty<ItemAmount>(), CallRefusal.None);

        int Wanted(SchematicDefinition made) => job.Size.Kind == SizeKind.UpToNeed
            ? (int)Math.Min(job.Size.Batches, IntMath.CeilDiv(readings.Need(job.Product), made.Output.Quantity))
            : job.Ordered is { } ordered
                ? job.Size.OfOrdered(RoomList.RunsLeft(ordered))
                : job.Size.Batches;

        // A room no built line reaches, which content gives no planned room, lacks all of its first input: none can arrive.
        ItemAmount? FirstShort(SchematicDefinition made)
        {
            foreach (var input in made.Inputs)
            {
                var free = reached ? readings.Stock(input.Item) : 0;
                if (free < input.Quantity)
                {
                    return input with { Quantity = (job.Ordered is null ? Wanted(made) : 1L) * input.Quantity - free };
                }
            }

            return null;
        }

        RoomDecision Refuse(CallRefusal why, IReadOnlyList<ItemAmount>? unmet = null) => new(
            job.Product, recipe, 0, job.Ordered,
            job.Ordered is null && recipe is not null ? new WaitingJob(recipe.Id, Wanted(recipe)) : null,
            unmet ?? Array.Empty<ItemAmount>(), why);
    }

    /// <summary>Whether a Launch Pad's program says to unload it now. Whether it can is the engine's to check.</summary>
    public bool Unloads(FacilityInstance pad)
    {
        var readings = new Readings(this, pad, null, null);
        RuleRunner.Run(ProgramOf(pad), readings);
        return readings.Unloading;
    }

    /// <summary>
    /// Whether the room's program has a line that sets a job making this item and one that loads for it, by a
    /// recipe the campaign has unlocked: whether it will be any help to a room short of it, whatever it is doing
    /// now. A recipe made only by request counts when a line names what it takes, as the load itself has it.
    /// </summary>
    public bool Answers(FacilityInstance room, ItemId item)
    {
        var rules = ProgramOf(room).Rules;
        return ProgramPath.Any(rules, step => step is SetJob job && job.Product == item)
            && RecipesFor(room, item).Any(r => orders.IsUnlocked(r.Id) && ProgramPath.Any(rules, step =>
                step is LoadJob load && (load.Item is { } source ? InputOf(r, source) is not null : !r.ByRequestOnly)));
    }

    /// <summary>A job chosen and not loaded for: what, how much, and the recipe when there is no choice of one.</summary>
    private sealed record Chosen(ItemId Product, JobSize Size, TaskInstance? Ordered, SchematicDefinition? Recipe, FacilityInstance Room);

    private static RoomDecision Nothing { get; } =
        new(null, null, 0, null, null, Array.Empty<ItemAmount>(), CallRefusal.NothingToDo);

    /// <summary>
    /// What one job line comes to, or null for nothing, which the cycle sets as the job, overwriting the one before
    /// (named rules spec, Decision 3). A <c>min(need, n)</c> of something not needed is nothing to do and is settled
    /// here: left to the load, a room with no source would say it lacked one for a job nobody wants.
    /// </summary>
    private Chosen? Choose(FacilityInstance room, RuleStep line, Readings readings)
    {
        switch (line)
        {
            case TakeOrderedWork take:
                if (readings.Ordered is not { } ordered)
                {
                    return null;
                }

                var asked = catalog.Schematics.Get(ordered.Produce.Schematic);
                return new Chosen(asked.Output.Item, take.Size, ordered, asked, room);
            case SetJob set:
                if (set.Size.Kind == SizeKind.UpToNeed && readings.Need(set.Product) <= 0)
                {
                    return null;
                }

                var ways = RecipesFor(room, set.Product).Where(r => !r.ByRequestOnly).ToList();
                return new Chosen(set.Product, set.Size, null, ways.Count == 1 ? ways[0] : null, room);
            default:
                throw new InvalidOperationException($"A {line.GetType().Name} sets no job.");
        }
    }

    private IEnumerable<SchematicDefinition> RecipesFor(FacilityInstance room, ItemId product)
    {
        var type = catalog.Facility(room.Archetype)!.Type;
        return catalog.Schematics.ForOutput(product).Where(r => r.RequiredFacilityType == type);
    }

    /// <summary>
    /// The recipe that makes the job's product from this item, or null. Ordered work has its recipe already, and
    /// no line of a program changes it (Decision 4). One made only by request counts: the player's line asked.
    /// </summary>
    private SchematicDefinition? RecipeTaking(Chosen job, ItemId item) =>
        job.Ordered is not null
            ? InputOf(job.Recipe, item) is null ? null : job.Recipe
            : RecipesFor(job.Room, job.Product).FirstOrDefault(r => InputOf(r, item) is not null);

    private static ItemAmount? InputOf(SchematicDefinition? recipe, ItemId item)
    {
        foreach (var input in recipe?.Inputs ?? Array.Empty<ItemAmount>())
        {
            if (input.Item == item)
            {
                return input;
            }
        }

        return null;
    }

    // Never another program in its place: the player would be shown one and run another.
    private FacilityProgram ProgramOf(FacilityInstance room) =>
        state.ProgramOf(catalog, room)
        ?? throw new InvalidOperationException(
            $"Room '{room.Id}' runs program '{room.Program}', which neither the catalog nor the campaign holds.");

    /// <summary>
    /// An empty room's cycle: its readings, and what the actions reached have set so far (named rules spec, Decision 3).
    /// Each action overwrites what it sets, so what stands at the end of the run is what the last one reached said; a
    /// question about the job reads the job set so far, so <c>job needs material</c> above every job line is false. The
    /// load is only recorded, and applies to the job that stands at the end: a load line above the job line loads for it.
    /// It lives for one decision and changes nothing, which is what lets a forecast run the same cycle a call does.
    /// </summary>
    private sealed class Readings(RoomCall call, FacilityInstance room, TaskInstance? ordered, CallTally? tally) : IProgramCycle
    {
        private (ItemId Item, long Amount)? _need;

        public Chosen? Job { get; private set; }

        public LoadJob? Load { get; private set; }

        public bool Unloading { get; private set; }

        public TaskInstance? Ordered => ordered;

        public void Do(RuleStep action)
        {
            switch (action)
            {
                case SetJob or TakeOrderedWork:
                    Job = call.Choose(room, action, this);
                    break;
                case LoadJob load:
                    Load = load;
                    break;
                case UnloadThis:
                    Unloading = true;
                    break;
                default:
                    throw new InvalidOperationException($"A {action.GetType().Name} is no action of a facility.");
            }
        }

        public bool Holds(Fact fact) => fact switch
        {
            Fact.HasNoJob => room.Batch is null && room.PendingScrap == 0 && Job is null,
            Fact.HasOrderedWork => ordered is not null,
            Fact.JobNeedsMaterial => Job is not null,
            Fact.JobIsOrderedWork => Job?.Ordered is not null,
            _ => throw new ArgumentOutOfRangeException(nameof(fact), fact, "A fact no room answers."),
        };

        /// <summary>
        /// The last one asked is kept, since a line that sets a job for what is needed asks it three times over: in
        /// its <c>if</c>, for the job and for its size. Safe only here: this lives for one decision, which changes
        /// nothing, and the next room asked must see what this one took.
        /// </summary>
        public long Need(ItemId item)
        {
            if (_need is not { } last || last.Item != item)
            {
                _need = last = (item, call.StillToMake(item, room.Id, tally));
            }

            return last.Amount;
        }

        public long Stock(ItemId item) => call.Free(item) - (tally?.Spoken.GetValueOrDefault(item) ?? 0);

        public int StoragePercentFull => call.PercentFull;

        public bool? StockCovers(ItemId item, int batches) =>
            Job is not { } job ? null
            : InputOf(call.RecipeTaking(job, item), item) is { } input && Stock(item) >= batches * input.Quantity;
    }

    private long StillToMake(ItemId item, ExecutorId asking, CallTally? tally) => needs.StillToMake(item, asking, tally);

    private long Free(ItemId item) => storages.Free(state.Vessel.Hold, item);

    private int PercentFull => (int)(storages.FillPermille(state.Vessel.Hold) / 10);
}
