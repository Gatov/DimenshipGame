using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// The order that makes one run of an item's recipe, for an item exactly one schematic makes. The
/// Loadouts mock's ASSEMBLE and the demo's play-through test both press it, as
/// <see cref="ConstructionOrder"/> serves BUILD, so the cost the button shows and the order the
/// button places are one object and cannot be read two ways.
/// <para>
/// It is an <see cref="OrderRequest"/>, which planning turns into jobs in rooms it picks
/// (<see cref="SimulationEngine.PlanOrder"/>), and not a run of one room by hand: the rooms call their
/// inputs from storage and send the output home. It was a goal for the old planner until the plans
/// went (room programs plan, Task 12).
/// </para>
/// <para>
/// A bot's order delivers to the hangar (launch holoscreen spec Decision 2): a bot is accepted
/// nowhere else but a factory that works it, and the hangar is where a launch finds it. Anything
/// else is delivered to the main hold, as before.
/// </para>
/// <para>
/// There is deliberately no answer when two schematics make the item. A button that silently
/// picked one of two recipes would show one cost and spend another, and which one it picked would
/// be an accident of declaration order. Those items are ordered from Operations, where the player
/// chooses.
/// </para>
/// </summary>
/// <remarks>
/// <see cref="Request"/> is one run's output to its destination. No recipe is named, so a bot's single
/// recipe is the one planned and an input with two recipes is chosen as any order's is (the kilogram
/// economy's Decision 5).
/// </remarks>
public sealed record RecipeOrder(SchematicDefinition Recipe, OrderRequest Request)
{
    /// <summary>
    /// The order for <paramref name="item"/>: one run's output, delivered to the hangar of the
    /// scenario's first mission dock in declaration order when the item is a bot, and to the main
    /// hold (no destination) otherwise. Null when no schematic makes it, or more than one does.
    /// <para>
    /// The scenario and not the snapshot, because the hangar is authored on the dock and a pad
    /// not yet built still names it: ASSEMBLE on a new campaign, before any pad stands, has the
    /// same place to put the bot. A bot on a vessel with no dock, or a dock with no hangar, is
    /// ordered to the main hold, where the kernel refuses it and says why.
    /// </para>
    /// </summary>
    public static RecipeOrder? For(ContentCatalog catalog, Scenario scenario, ItemId item)
    {
        if (catalog.Schematics.ForOutput(item) is not [var recipe])
        {
            return null;
        }

        return new RecipeOrder(recipe, new OrderRequest(recipe.Output, Destination(catalog, scenario, item)));
    }

    /// <summary>
    /// Where an order for <paramref name="item"/> delivers when nobody chose: the hangar of the
    /// scenario's first mission dock in declaration order for a bot, and null, the main hold, for
    /// anything else. One answer for ASSEMBLE and for the Operations composer's Produce (Ruling
    /// F-2), which has no destination picker: the composer once ordered a bot to the hold, which
    /// refuses it, so a bot offered there could only be refused.
    /// </summary>
    public static StorageId? Destination(ContentCatalog catalog, Scenario scenario, ItemId item) =>
        catalog.Item(item) is { Bot: true }
            ? scenario.Facilities
                .FirstOrDefault(f => catalog.Facility(f.Archetype)?.Type == FacilityType.MissionDock)?.Hangar
            : null;

    /// <summary>
    /// True while an order for <paramref name="item"/> is still active, from the snapshot an accepted
    /// order returns until it completes or is cancelled. It is what keeps the replay harness and the demo's
    /// playthrough from ordering a second miner every tick the first is being made. ASSEMBLE asked it too, and
    /// stood aside until the bot was done, until the player had to be able to order two.
    /// <para>
    /// Only an order delivering where <see cref="For"/> orders counts: to the main hold, or to a
    /// storage some executor names as its hangar. A hangar counts only because bots are the only
    /// goods a hangar accepts, so an order delivering there is a bot's, and it is ASSEMBLE's
    /// destination for every bot. An order with any other destination, or one building a slot,
    /// carries the item somewhere else, and counting it would read as a second bot being assembled.
    /// </para>
    /// </summary>
    public static bool UnderWay(WorldSnapshot snapshot, ItemId item) => ActiveOrder(snapshot, item) is not null;

    /// <summary>
    /// How many orders for <paramref name="item"/> are under way, and how far the one made first has got, in
    /// its jobs; null when none is. The one made first is the one ranked highest, not the oldest, because a
    /// player who re-ranks them changes which is worked on.
    /// It is what ASSEMBLING reads, which once said only that: a playtester could not tell
    /// whether anything was happening and went to the base graph to look. Steps and not a time,
    /// because a changeover or a shortage ahead of the run would make any estimate wrong.
    /// <para>
    /// A job is done when all its runs are made: an extraction bot's order reads <c>STEP 1 OF 2</c>
    /// once its metal is refined.
    /// </para>
    /// </summary>
    public static AssemblyProgress? Progress(WorldSnapshot snapshot, ItemId item) =>
        ActiveOrder(snapshot, item) is { } order
            ? new AssemblyProgress(order.Jobs.Count(j => j.Made >= j.Runs), order.Jobs.Count, ActiveOrders(snapshot, item).Count())
            : null;

    private static OrderReading? ActiveOrder(WorldSnapshot snapshot, ItemId item) =>
        ActiveOrders(snapshot, item).MinBy(order => order.Place);

    private static IEnumerable<OrderReading> ActiveOrders(WorldSnapshot snapshot, ItemId item) =>
        snapshot.Orders.Where(order => order.State == OrderState.Active && order.Goal.Item == item
            && order.AssemblyTarget is null
            && (order.Destination is null || order.Destination == snapshot.Hold
                || snapshot.Executors.Any(e => e.Hangar == order.Destination)));
}

/// <summary>
/// An order's finished jobs out of its whole, and how many orders for the item are under way, for
/// <see cref="RecipeOrder.Progress"/>.
/// </summary>
public readonly record struct AssemblyProgress(int Done, int Total, int Orders)
{
    /// <summary>
    /// The reading over ASSEMBLE: <c>ASSEMBLING · STEP 1 OF 2</c> for one order, <c>2 ORDERED · STEP 1 OF 2</c>
    /// for more. The step is the one being worked on, so it counts from one and stays at the last while the
    /// bot is on its way to the hangar.
    /// </summary>
    public string Words
    {
        get
        {
            var what = Orders > 1 ? $"{Orders} ORDERED" : "ASSEMBLING";
            return Total > 0 ? $"{what} · STEP {Math.Min(Done + 1, Total)} OF {Total}" : what;
        }
    }
}
