using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// The order that makes one run of an item's recipe, for an item exactly one schematic makes, delivered to the main hold. As
/// <see cref="ConstructionOrder"/> serves BUILD, so the cost a button shows and the order the
/// button places are one object and cannot be read two ways.
/// <para>
/// It is an <see cref="OrderRequest"/>, whose one job planning puts in a room it picks
/// (<see cref="SimulationEngine.PlanOrder"/>), and not a run of one room by hand.
/// </para>
/// <para>
/// A bot is made by no recipe, so there is no answer for one: it is ordered by a design (<see cref="BotOrder"/>).
/// </para>
/// <para>
/// There is deliberately no answer when two schematics make the item. A button that silently
/// picked one of two recipes would show one cost and spend another, and which one it picked would
/// be an accident of declaration order. Those items are ordered at a facility (MAKE HERE), where the
/// player chooses.
/// </para>
/// </summary>
/// <remarks>
/// <see cref="Request"/> is one run's output. No recipe is named, so an input with two recipes is chosen as any order's is
/// (the kilogram economy's Decision 5).
/// </remarks>
public sealed record RecipeOrder(SchematicDefinition Recipe, OrderRequest Request)
{
    /// <summary>
    /// The order for <paramref name="item"/>: one run's output, to the main hold. Null when no schematic makes it, as none
    /// makes a bot, or more than one does.
    /// </summary>
    public static RecipeOrder? For(ContentCatalog catalog, ItemId item) =>
        catalog.Schematics.ForOutput(item) is [var recipe] ? new RecipeOrder(recipe, new OrderRequest(recipe.Output)) : null;

    /// <summary>
    /// True while an order for <paramref name="item"/> is still active, from the snapshot an accepted
    /// order returns until it completes or is cancelled. Orders for every design on one frame count alike here; <see cref="BotOrder.UnderWay"/> asks what a bot is for.
    /// <para>
    /// Only an order delivering where <see cref="For"/> orders counts: to the main hold, or to a
    /// storage some executor names as its hangar. A hangar counts only because bots are the only
    /// goods a hangar accepts, so an order delivering there is a bot's, and it is ASSEMBLE's
    /// destination for every bot. An order with any other destination, or one building a slot,
    /// carries the item somewhere else, and counting it would read as a second bot being assembled.
    /// </para>
    /// </summary>
    public static bool UnderWay(WorldSnapshot snapshot, ItemId item) => ActiveOrders(snapshot, item).Any();

    /// <summary>
    /// How many orders for <paramref name="item"/> are under way, and whether a room has begun on the one ranked highest;
    /// null when none is. The highest and not the oldest, because a player who re-ranks them changes which is worked on.
    /// <para>
    /// ASSEMBLING once said only that, and a playtester could not tell whether anything was happening and went to the
    /// base graph to look. It is no time left, because a changeover or a shortage ahead of the run would make any
    /// estimate wrong, and no count of steps, because an order is one job.
    /// </para>
    /// </summary>
    public static AssemblyProgress? Progress(WorldSnapshot snapshot, ItemId item)
    {
        var orders = ActiveOrders(snapshot, item).ToList();
        return orders.MinBy(order => order.Place) is { } first
            ? new AssemblyProgress(Begun(snapshot, first), orders.Count)
            : null;
    }

    /// <summary>Whether a facility has begun on every job of an order: it has made some of it, or has called for all it takes.</summary>
    internal static bool Begun(WorldSnapshot snapshot, OrderReading order) =>
        order.Jobs.All(job => job.Made > 0
            || snapshot.Executor(job.Room)?.Room is { Wait: not RoomWait.MissingMaterial, Kits: > 0 } room && room.Job == job.Id);

    private static IEnumerable<OrderReading> ActiveOrders(WorldSnapshot snapshot, ItemId item) =>
        snapshot.Orders.Where(order => order.State == OrderState.Active && order.Goal.Item == item
            && order.AssemblyTarget is null
            && (order.Destination is null || order.Destination == snapshot.Hold
                || snapshot.Executors.Any(e => e.Hangar == order.Destination)));
}

/// <summary>
/// Whether a room has begun on the order for an item, and how many orders for it are under way, for
/// <see cref="RecipeOrder.Progress"/>.
/// </summary>
public readonly record struct AssemblyProgress(bool Begun, int Orders)
{
    /// <summary>
    /// The reading over ASSEMBLE: <c>ASSEMBLING</c> once its room has called for it, which it keeps while the bot is on its
    /// way to the hangar, <c>ORDERED · WAITING</c> until then, and <c>2 ORDERED · ASSEMBLING</c> for more than one.
    /// </summary>
    public string Words => (Orders > 1 ? $"{Orders} ORDERED · " : Begun ? string.Empty : "ORDERED · ") + (Begun ? "ASSEMBLING" : "WAITING");
}
