using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Replay;

/// <summary>
/// A reference controller (E2): a policy the replay runs beside a script, deciding once per tick.
/// <para>
/// It is C#, not a program, by the scheduling plan's Decision 6: the room programs in
/// <c>programs.json</c> decide only what material a room calls, and cannot place an order. What keeps it honest is the door it
/// uses. It reads the snapshot, and changes the world only through <see cref="ControllerContext"/>,
/// which is <see cref="SimulationEngine.Execute"/> and the player's plan-then-place path for an
/// order. Those are the player's own controls, so a policy that wins here is one a player could
/// play, and one a program could later run, with no command the other lacks.
/// </para>
/// <para>
/// A controller must be deterministic. Nothing it reads may be a clock or a random source, and
/// nothing it iterates may be a hash order, or the report stops being one report per script.
/// </para>
/// </summary>
public interface IController
{
    /// <summary>The policy's name, as the report prints it.</summary>
    string Name { get; }

    /// <summary>Called once per tick, after the script's demands and commands for that tick.</summary>
    void Decide(ControllerContext context);
}

/// <summary>
/// An order the run placed, as a controller sees it: the demand or order that placed it, what it
/// asked for and where, and whether the controller placed it. <paramref name="Id"/> is the script's
/// demand id, or <c>{item}#{n}</c> for the controller's own order.
/// </summary>
public sealed record KnownOrder(
    string Id, ItemAmount Goal, StorageId? Destination, ExecutorId? Assemble, OrderId Order, bool ByController);

/// <summary>
/// What a controller may read and do. Reading is the snapshot and the orders this run placed;
/// doing is a command or an order, and each one accepted is an intervention in the report.
/// </summary>
public sealed class ControllerContext
{
    private readonly Replay.Accumulators _run;

    internal ControllerContext(
        Replay.Accumulators run, ContentCatalog catalog, Scenario scenario, IReadOnlyList<ExecutorId> buildOrder)
    {
        _run = run;
        Catalog = catalog;
        Scenario = scenario;
        BuildOrder = buildOrder;
    }

    public long Now => _run.Engine.Snapshot.Tick;

    /// <summary>
    /// The rulebook the run is played under. A policy finds what it needs here by rule (the first
    /// mining site, the bot it requires, the recipe that makes it) rather than naming shipped ids,
    /// so a renamed item or a second site changes what it reads, not whether it compiles.
    /// </summary>
    public ContentCatalog Catalog { get; }

    /// <summary>
    /// The scenario the run opened, for what the snapshot does not carry: which dock is first in
    /// declaration order, the archetype of an unbuilt slot. The shell's projections take it for the
    /// same reasons.
    /// </summary>
    public Scenario Scenario { get; }

    /// <summary>The script's <see cref="ReplayScript.BuildOrder"/>: empty when it names none.</summary>
    public IReadOnlyList<ExecutorId> BuildOrder { get; }

    public WorldSnapshot Snapshot => _run.Engine.Snapshot;

    /// <summary>The main storage, which orders plan from and rooms call from.</summary>
    public StorageId Hold => _run.Engine.State.Vessel.Hold;

    /// <summary>Every order a scripted demand or the controller placed, in placing order.</summary>
    public IReadOnlyList<KnownOrder> Orders => _run.Known;

    /// <summary>
    /// What the hold has of an item that nothing has set aside, read off the snapshot: present less
    /// what plans hold there (none, in a run of orders) less what every unfinished haul out of the
    /// hold has still to load. In a run of orders every transfer out of the hold is a room's call or
    /// an order's delivery, so this is the free stock an order plans from and an eject may take
    /// (room programs spec, Decisions 4 and 5), and a controller reading it never disagrees with the
    /// kernel it orders through.
    /// </summary>
    public long FreeInHold(ItemId item)
    {
        var snapshot = Snapshot;
        var stock = snapshot.Storages.Single(s => s.Id == Hold).Items.FirstOrDefault(i => i.Id == item);
        if (stock is null)
        {
            return 0;
        }

        var aside = 0L;
        foreach (var task in snapshot.Tasks)
        {
            if (task.State != TaskState.Complete
                && task.Action is Transfer { Quantity: { } quantity } transfer
                && transfer.From == Hold && transfer.Item == item)
            {
                aside += Math.Max(0, quantity - task.LoadedQuantity);
            }
        }

        return Math.Max(0, stock.Amount - stock.Held - aside);
    }

    /// <summary>One command through <see cref="SimulationEngine.Execute"/>.</summary>
    public CommandResult Execute(Command command) => _run.Execute(command);

    /// <summary>
    /// Orders <paramref name="goal"/> as the player does: planned against the world as it stands
    /// (<see cref="SimulationEngine.PlanOrder"/>) and placed as planned (<see cref="PlaceOrder"/>).
    /// Null when planning or placing refused it. <paramref name="destination"/> null means the hold.
    /// <para>
    /// <paramref name="assign"/> is the player's room pick (Decision 3), exactly as a scripted
    /// demand's <c>assign</c> is: each listed recipe's job goes to the listed room, and each job it
    /// moves is an intervention. A pick the plan cannot honour, such as a room of the wrong type,
    /// makes planning refuse the order, and it counts for nothing.
    /// </para>
    /// <para>
    /// <paramref name="assemble"/> makes it a construction order, the inspector's BUILD, exactly as a
    /// scripted demand's <c>assemble</c> does; the unit is then delivered into the slot's own buffer
    /// when no destination is given.
    /// </para>
    /// <para>
    /// <paramref name="recipe"/> asks for the goal's recipe by name, as the player may
    /// (<see cref="OrderRequest.Recipe"/>); null lets planning choose.
    /// </para>
    /// </summary>
    public OrderId? Order(
        ItemAmount goal,
        StorageId? destination = null,
        IReadOnlyList<ScriptedAssignment>? assign = null,
        ExecutorId? assemble = null,
        SchematicId? recipe = null) =>
        _run.Order(goal, destination, assign, assemble, recipe);

    /// <summary>
    /// What ordering <paramref name="goal"/> would plan now, without placing it: the plan the player
    /// reads before approving (<see cref="SimulationEngine.PlanOrder"/>). It changes nothing, so it is
    /// no intervention. A construction goal with no destination is planned into the slot's buffer, as
    /// <see cref="Order"/> sends it.
    /// </summary>
    public OrderPlan Plan(ItemAmount goal, StorageId? destination = null, ExecutorId? assemble = null)
    {
        if (destination is null && assemble is { } slot)
        {
            destination = Snapshot.Executors.Single(e => e.Id == slot).LocalStorage;
        }

        return _run.Engine.PlanOrder(new OrderRequest(goal, destination, assemble));
    }
}

/// <summary>
/// The baseline: decides nothing. Every demand runs as placed, in the rank it was placed in.
/// </summary>
public sealed class QueueOrder : IController
{
    public string Name => "queue order";

    public void Decide(ControllerContext context)
    {
    }
}

/// <summary>
/// Simple replenishment, the first rung of the scheduling design's learning progression (§6): keep
/// a target stock of each item that has been demanded, and order more whenever a reading falls
/// short.
/// <para>
/// The target is learned, not configured: the largest single demand seen so far for that item,
/// construction demands aside. A configured target would be a parameter tuned per situation, and
/// the point of this policy is to be the one a player writes first, without tuning.
/// </para>
/// <para>
/// Its flaw is deliberate, and it is the one the design names. A reading counts only free stock in
/// the hold, never what is already being made or carried, so every reading taken while an order is
/// still in production orders again. The design's own sentence is that such a policy "repeatedly
/// changes recipes"; this one also over-produces, and the report's end stock shows by how much. Each
/// order joins the bottom of the rank, so a restock never overtakes the demand it restocks.
/// Readings are taken every <see cref="ReadingTicks"/>, not every tick: once a tick it would order
/// hundreds of duplicates per shortage, which measures nothing but the queue's length.
/// </para>
/// </summary>
public sealed class SimpleReplenishment : IController
{
    /// <summary>Five operational minutes between readings.</summary>
    public const long ReadingTicks = 5 * Units.TicksPerMinute;

    private readonly List<ItemId> _stocked = new();
    private readonly Dictionary<ItemId, long> _targets = new();
    private int _seen;

    public string Name => "simple replenishment";

    public void Decide(ControllerContext context)
    {
        for (; _seen < context.Orders.Count; _seen++)
        {
            var plan = context.Orders[_seen];
            if (plan.ByController || plan.Assemble is not null)
            {
                continue;
            }

            var item = plan.Goal.Item;
            if (!_targets.ContainsKey(item))
            {
                _stocked.Add(item);
            }

            _targets[item] = Math.Max(_targets.GetValueOrDefault(item), plan.Goal.Quantity);
        }

        if (context.Now % ReadingTicks != 0)
        {
            return;
        }

        foreach (var item in _stocked)
        {
            var shortBy = _targets[item] - context.FreeInHold(item);
            if (shortBy > 0)
            {
                context.Order(new ItemAmount(item, shortBy));
            }
        }
    }
}

/// <summary>
/// The reference controllers by the name the command line takes. A controller holds state across
/// ticks, so each run gets a fresh one.
/// </summary>
public static class Policies
{
    /// <summary>
    /// The first is the default. <c>queue-order</c> and <c>replenishment</c> are the scheduling
    /// design's first two rungs; <c>improved</c> drove the old scheduler with priority and holds, and
    /// went with it (room programs spec, "What goes away"). The two ways of playing the unfinished
    /// vessel come after them, and decide nothing on a script with no build order.
    /// </summary>
    public static IReadOnlyList<string> Names { get; } =
        new[] { "queue-order", "replenishment", "attentive", "relaxed" };

    public static IController? Create(string name) => name switch
    {
        "queue-order" => new QueueOrder(),
        "replenishment" => new SimpleReplenishment(),
        "attentive" => new UnfinishedPlay("attentive", 0),
        "relaxed" => new UnfinishedPlay("relaxed", UnfinishedPlay.RelaxedRestTicks),
        _ => null,
    };
}
