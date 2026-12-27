using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.ShellModel;

/// <summary>
/// One thing a facility can be asked to make: the recipe, what it makes, how the picker words it, the least that can be
/// made of it in milli-units, and what a run of it is on the facility's machine. A target is a recipe and not an item, because the order names it: with only
/// an item, the planner takes storage's own stock first, and an order for 16 with 20 aboard makes nothing.
/// </summary>
public sealed record MakeTarget(SchematicId Recipe, ItemDefinition Good, string Label, long Lot, RunShape Shape)
{
    public ItemId Item => Good.Id;

    /// <summary>What a full run makes, in milli-units.</summary>
    public long FullRun => Shape.FullRun * Lot;
}

/// <summary>
/// What each kind of facility offers under MAKE
/// (<c>docs/superpowers/specs/2026-12-22-facility-queues-design.md</c>, Decision 1).
/// </summary>
public static class MakeTargets
{
    /// <summary>
    /// The recipes <paramref name="machine"/> runs that are unlocked in the world, in catalog order, which is the order the planner
    /// itself prefers a producer in. The world's (<see cref="WorldSnapshot.UnlockedRecipes"/>) and not the
    /// scenario's opening set, or a recipe unlocked during play would be offered by the Programs view and not here.
    /// <paramref name="label"/> is the shell's item wording, passed in because it lives with the rest of the shell's
    /// words.
    /// <para>
    /// <b>Bots and construction units are left out</b>, read from content and not from a list of ids: Robotics'
    /// ASSEMBLE is the one way to a bot, and a slot's BUILD the one way to its unit. A unit made for stock here
    /// would be taken by the next slot's order, and a bot ordered in two places is counted in neither.
    /// </para>
    /// <para>
    /// <b>A good a reactor can make from more than one thing names its source</b>: <c>Basic Metals from Matter
    /// Mix</c>, <c>from Void Dust</c>, <c>from Scrap</c>, worded by <see cref="RecipeWords"/>. An order for stock
    /// is a manual instruction that keeps its recipe to the end (reactor program spec, Decision 5), so the
    /// player has to see which one they are choosing.
    /// </para>
    /// </summary>
    public static IReadOnlyList<MakeTarget> For(ContentCatalog catalog, WorldSnapshot snapshot, FacilityArchetypeId machine, Func<ItemId, string> label)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(label);

        if (catalog.Facility(machine) is not { Run: { } run, Type: var kind })
        {
            return Array.Empty<MakeTarget>();
        }

        var unlocked = catalog.Schematics.All.Where(r => snapshot.UnlockedRecipes.Contains(r.Id)).ToList();

        return unlocked
            .Where(r => r.RequiredFacilityType == kind
                && catalog.Item(r.Output.Item) is not { Bot: true }
                && ItemTiers.Commissions(catalog, r.Output.Item) is null)
            .Select(r => new MakeTarget(
                r.Id,
                catalog.Item(r.Output.Item)!,
                NamesItsSource(r, unlocked) ? RecipeWords.Of(r, label) : label(r.Output.Item),
                r.Output.Quantity,
                run.Of(r)))
            .ToList();
    }

    /// <summary>A recipe planning never picks by itself (recycling Scrap), or one of a reactor's several for one good.</summary>
    private static bool NamesItsSource(SchematicDefinition recipe, IReadOnlyList<SchematicDefinition> unlocked) =>
        recipe.ByRequestOnly
        || (recipe.RequiredFacilityType == FacilityType.MatterReactor && unlocked.Count(r => r.Output.Item == recipe.Output.Item) > 1);
}
