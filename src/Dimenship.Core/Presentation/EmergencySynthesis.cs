using Dimenship.Core.Content;
using Dimenship.Core.Planning;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// What a reactor's EMERGENCY SYNTHESIS offers: the Hydrogen it would take from the hold, the metals
/// it would bring back, the order that does it, and whether one is already under way
/// (<c>docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md</c>, Decision 7). A pure
/// projection, thrown away when the caller is done, like <see cref="SpacePreparation"/>: the button,
/// its cost row and the order it commits are one object and cannot be read two ways.
/// <para>
/// It exists because the planner always takes the first schematic that makes an item, so every
/// order short of Basic Metals waits for Matter Mix, and a vessel that misspent its opening metals
/// before it had a miner had no control that would ever make more. A planner fallback to the next
/// recipe was rejected because it would change plans and replays everywhere; a general recipe picker
/// is more than this needs. So the order is a fixed <see cref="ProductionPlan"/> committed through
/// <see cref="CommitPlan"/>, never an <see cref="OrderGoal"/>, which the planner would route through
/// the separation again: carry the input from the hold to the reactor's buffer, run the schematic,
/// carry the product home.
/// </para>
/// <para>
/// It names no content id, and finds its recipe by rule. The <i>mined</i> items are the yields of
/// the catalog's mining sites. The synthesis is the first unlocked schematic of the reactor's type,
/// in declaration order, that takes one input, uses no mined item, and makes something another
/// unlocked schematic of that type makes from a mined item: a second way to the separation's
/// product that does not wait for a mission. One input, because the button reads one amount. The
/// target is what the first mining site's bot costs of that product (its recipe's input), in whole
/// runs, cut to what the hold's free stock of the input covers: enough to send a miner again, and
/// no more, because synthesis is a poor source beside one trip and the hold's input is all there is.
/// Unlocked means the scenario's list, because the snapshot does not carry the world's and nothing
/// unlocks a schematic during play.
/// </para>
/// <para>
/// The result is null, and the reactor shows no button, unless the reactor is built, the hold holds
/// none of the mined items, and such a schematic exists: with Matter Mix aboard the ordinary order
/// already works. <see cref="Order"/> is null, a disabled button, when the hold's free input is
/// short of one run, when no built line runs either leg, or while <see cref="UnderWay"/>. The legs
/// go on the lines the planner would choose (<see cref="LineChoice.Best"/>), so this order and a
/// planned one never disagree about which line carries a leg. <see cref="Order"/>'s plan carries no
/// estimate (<see cref="ProductionPlan.EstimatedTicks"/> is zero): nothing shows one for it, and the
/// snapshot does not carry the reactor's effective work rate to make one honestly.
/// </para>
/// <para>
/// <see cref="Reason"/> says which of those it is, and <see cref="PerRun"/> is the input one run
/// takes, so a disabled button can say what it waits for (<c>NEEDS 1.5 HYDROGEN</c>) without the
/// shell finding the schematic again: that search is this type's rule, and a second copy of it in
/// the shell could pick another recipe than the one the order runs. <see cref="Takes"/> alone could
/// not tell short of a run from a missing line, since both leave <see cref="Order"/> null.
/// </para>
/// </summary>
public sealed record EmergencySynthesis(
    ItemAmount Takes, ItemAmount Makes, CommitPlan? Order, bool UnderWay, SynthesisReason Reason, ItemAmount PerRun)
{
    /// <summary>
    /// The synthesis <paramref name="reactor"/> offers, or null when it offers none. The hold is the
    /// scenario's, as <see cref="RecipeOrder"/> takes its dock from it. Throws, as
    /// <see cref="SpacePreparation.For"/> does, when the snapshot has no such executor.
    /// </summary>
    public static EmergencySynthesis? For(
        ContentCatalog catalog, Scenario scenario, WorldSnapshot snapshot, ExecutorId reactor)
    {
        var executor = snapshot.Executors.FirstOrDefault(e => e.Id == reactor)
            ?? throw new KeyNotFoundException($"No executor '{reactor}' in this snapshot.");
        if (!executor.Built)
        {
            return null;
        }

        var hold = snapshot.Storages.FirstOrDefault(s => s.Id == scenario.Hold);
        var mined = MinedItems(catalog);
        if (hold is null || hold.Items.Any(i => mined.Contains(i.Id) && i.Amount > 0))
        {
            return null;
        }

        var unlocked = scenario.UnlockedSchematics.ToHashSet();
        if (Synthesis(catalog, unlocked, mined, executor.Type) is not { } synthesis
            || TargetRuns(catalog, unlocked, synthesis) is not { } target)
        {
            return null;
        }

        var input = synthesis.Inputs[0];
        var stock = hold.Items.FirstOrDefault(i => i.Id == input.Item);
        var free = stock is null ? 0 : stock.Amount - stock.Held;
        var runs = Math.Min(target, free / input.Quantity);
        var takes = new ItemAmount(input.Item, runs * input.Quantity);
        var makes = new ItemAmount(synthesis.Output.Item, runs * synthesis.Output.Quantity);

        var underWay = UnderWayFor(snapshot, synthesis.Id);
        var order = runs > 0 && !underWay
            ? Plan(snapshot, scenario.Hold, executor, synthesis, (int)runs, takes, makes)
            : null;

        // Under way first: the run under way holds the input it took, so the hold reads short too.
        var reason = underWay ? SynthesisReason.UnderWay
            : runs == 0 ? SynthesisReason.ShortOfARun
            : order is null ? SynthesisReason.LineNotBuilt
            : SynthesisReason.Available;

        return new EmergencySynthesis(takes, makes, order, underWay, reason, input);
    }

    /// <summary>The yields of every mining site: what only a mission brings aboard.</summary>
    private static HashSet<ItemId> MinedItems(ContentCatalog catalog) =>
        catalog.Strata
            .Where(site => site.Kind == MissionKind.Mining)
            .SelectMany(site => site.Yields)
            .Select(y => y.Item)
            .ToHashSet();

    private static SchematicDefinition? Synthesis(
        ContentCatalog catalog, HashSet<SchematicId> unlocked, HashSet<ItemId> mined, FacilityType type)
    {
        var ofType = catalog.Schematics.All
            .Where(s => s.RequiredFacilityType == type && unlocked.Contains(s.Id))
            .ToList();

        return ofType.FirstOrDefault(candidate =>
            candidate.Inputs is [var input]
            && !mined.Contains(input.Item)
            && ofType.Any(other => other.Id != candidate.Id
                && other.Output.Item == candidate.Output.Item
                && other.Inputs.Any(i => mined.Contains(i.Item))));
    }

    /// <summary>
    /// The runs that make what the first mining site's bot costs of the synthesis's product, rounded
    /// up so the bot can be made; null when there is no such site, bot, unlocked recipe, or cost.
    /// </summary>
    private static long? TargetRuns(ContentCatalog catalog, HashSet<SchematicId> unlocked, SchematicDefinition synthesis)
    {
        if (catalog.Strata.FirstOrDefault(site => site.Kind == MissionKind.Mining) is not { Requires: [var bot, ..] }
            || catalog.Schematics.ForOutput(bot.Item).FirstOrDefault(s => unlocked.Contains(s.Id)) is not { } recipe)
        {
            return null;
        }

        var cost = recipe.Inputs.Where(i => i.Item == synthesis.Output.Item).Sum(i => i.Quantity);
        if (cost <= 0)
        {
            return null;
        }

        var perRun = synthesis.Output.Quantity;
        return (cost + perRun - 1) / perRun;
    }

    /// <summary>
    /// Whether any plan still active spawned a run of <paramref name="schematic"/>, wherever it runs.
    /// A run retired past the task window is not seen. The window (512 finished tasks) is shared by
    /// the whole vessel, so a return leg stalled while 512 other tasks finish could let the run age
    /// out, and a second press would order again; that is accepted, since it is a valid extra
    /// order and not corruption.
    /// </summary>
    private static bool UnderWayFor(WorldSnapshot snapshot, SchematicId schematic)
    {
        var runs = snapshot.Tasks
            .Where(t => t.Action is Produce produce && produce.Schematic == schematic)
            .Select(t => t.Id)
            .ToHashSet();

        return snapshot.Plans.Any(p => p.State == PlanState.Active && p.SpawnedTasks.Any(runs.Contains));
    }

    /// <summary>The fixed plan, or null when no built line runs one of its legs.</summary>
    private static CommitPlan? Plan(
        WorldSnapshot snapshot, StorageId hold, ExecutorState reactor, SchematicDefinition synthesis,
        int runs, ItemAmount takes, ItemAmount makes)
    {
        var lines = BuiltLines(snapshot);
        // The two legs run opposite routes, so neither can be placed on the other's line, and nothing
        // is placed yet when either is chosen.
        var placed = new Dictionary<ExecutorId, long>();
        if (LineChoice.Best(lines, hold, reactor.LocalStorage, placed) is not { } feed
            || LineChoice.Best(lines, reactor.LocalStorage, hold, placed) is not { } home)
        {
            return null;
        }

        var none = Array.Empty<Programs.Condition>();
        var tasks = new[]
        {
            new PlannedTask(
                new TaskScript(none, new Transfer(takes.Item, takes.Quantity, hold, reactor.LocalStorage)),
                feed.Id,
                takes.Quantity),
            new PlannedTask(new TaskScript(none, new Produce(synthesis.Id, runs)), reactor.Id, 0),
            new PlannedTask(
                new TaskScript(none, new Transfer(makes.Item, makes.Quantity, reactor.LocalStorage, hold)),
                home.Id,
                0),
        };

        return new CommitPlan(new ProductionPlan(makes, null, tasks, Array.Empty<Unplannable>(), 0));
    }

    /// <summary>
    /// The built lines as the planner sees them, load included, so <see cref="LineChoice.Best"/>
    /// reads the same numbers off the snapshot that it reads off the engine's view.
    /// </summary>
    private static List<PlannerTransport> BuiltLines(WorldSnapshot snapshot)
    {
        var queued = snapshot.Tasks
            .Where(t => t.State != TaskState.Complete)
            .GroupBy(t => t.Executor)
            .ToDictionary(g => g.Key, g => (long)g.Count());

        return snapshot.Transports
            .Where(line => line.Built)
            .Select(line => new PlannerTransport(
                line.Id, line.From, line.To, queued.GetValueOrDefault(line.Id), line.ThroughputPerTick, line.LengthTicks))
            .ToList();
    }
}

/// <summary>
/// Why <see cref="EmergencySynthesis.Order"/> is offered or not, in the order the projection asks:
/// a synthesis under way first, then a hold short of one run, then a leg with no built line. Not
/// saved and not ranked, so it may be reordered, but each value is one sentence in the shell and a
/// value added here needs one there.
/// </summary>
public enum SynthesisReason
{
    /// <summary>An order is offered.</summary>
    Available,

    /// <summary>An active plan already spawned a run of the synthesis.</summary>
    UnderWay,

    /// <summary>The hold's free input is short of one run (<see cref="EmergencySynthesis.PerRun"/>).</summary>
    ShortOfARun,

    /// <summary>No built line carries the input to the reactor, or the product home.</summary>
    LineNotBuilt,
}
