using Dimenship.Core.Content;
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
/// It is an <see cref="OrderGoal"/>, a planner order, and not a raw production task queued on a
/// factory. The planner routes the inputs from the hold to the factory and the output back, and
/// picks the facility. A task queued by hand would start with the inputs still in the hold and
/// stall on a shortage no one can see.
/// </para>
/// <para>
/// There is deliberately no answer when two schematics make the item. A button that silently
/// picked one of two recipes would show one cost and spend another, and which one it picked would
/// be an accident of declaration order. Those items are ordered from Operations, where the player
/// chooses.
/// </para>
/// </summary>
public sealed record RecipeOrder(SchematicDefinition Recipe, OrderGoal Order)
{
    /// <summary>
    /// The order for <paramref name="item"/>: one run's output, delivered to the main hold (no
    /// destination). Null when no schematic makes it, or more than one does.
    /// </summary>
    public static RecipeOrder? For(ContentCatalog catalog, ItemId item) =>
        catalog.Schematics.ForOutput(item) is [var recipe]
            ? new RecipeOrder(recipe, new OrderGoal(recipe.Output))
            : null;

    /// <summary>
    /// True while any plan for <paramref name="item"/> is still active, from the snapshot an
    /// accepted order returns until the plan completes or is abandoned. It is what disables
    /// ASSEMBLE after a press, so a second press cannot order a second bot by accident.
    /// </summary>
    public static bool UnderWay(WorldSnapshot snapshot, ItemId item) =>
        snapshot.Plans.Any(plan => plan.State == PlanState.Active && plan.Goal.Item == item);
}
