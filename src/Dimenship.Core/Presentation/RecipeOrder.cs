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
    /// <para>
    /// Only a plan delivering to the main hold counts, which is what <see cref="For"/> orders. A
    /// plan with a destination of its own carries the item somewhere, as a Launch Pad's LOAD does
    /// with a bot already made, and counting it read as a second bot being assembled.
    /// </para>
    /// </summary>
    public static bool UnderWay(WorldSnapshot snapshot, ItemId item) => Active(snapshot, item) is not null;

    /// <summary>
    /// How far the order under way for <paramref name="item"/> has got, in its plan's steps (the
    /// inputs carried to the factory, the run, the output carried home), or null when none is under
    /// way. It is what ASSEMBLING reads, which once said only that: a playtester could not tell
    /// whether anything was happening and went to the base graph to look. Steps and not a time,
    /// because a changeover or a shortage ahead of the run would make any estimate wrong.
    /// </summary>
    public static AssemblyProgress? Progress(WorldSnapshot snapshot, ItemId item) =>
        Active(snapshot, item) is { } plan
            ? new AssemblyProgress(plan.CompletedTasks, plan.SpawnedTasks.Count)
            : null;

    private static CommittedPlanState? Active(WorldSnapshot snapshot, ItemId item) =>
        snapshot.Plans.FirstOrDefault(plan => plan.State == PlanState.Active && plan.Goal.Item == item
            && plan.Destination is null);
}

/// <summary>An order's finished steps out of its plan's whole, for <see cref="RecipeOrder.Progress"/>.</summary>
public readonly record struct AssemblyProgress(int Done, int Total);
