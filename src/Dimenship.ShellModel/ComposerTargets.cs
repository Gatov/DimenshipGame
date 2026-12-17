using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;

namespace Dimenship.ShellModel;

/// <summary>
/// One slot the composer's Build mode can order: the facility, its label, the order that builds
/// it (one whole construction unit into the slot's own buffer, as the inspector's BUILD asks), and
/// the two archetype readings the preview shows beside it. <see cref="Destination"/> is that
/// order's buffer.
/// </summary>
public readonly record struct BuildTarget(
    ExecutorId Facility,
    string Label,
    ConstructionOrder Order,
    string Purpose,
    long StandingPowerDraw)
{
    public StorageId Destination => Order.Destination;
}

/// <summary>
/// One item the composer's Produce mode can order, with the label its picker shows and where the
/// order delivers: the hangar for a bot, which the hold refuses (Ruling F-2), and null, the main
/// hold, for anything else. Produce has no destination picker, so this is the only answer.
/// <para>
/// <paramref name="Recipe"/> is set only on a target that runs one recipe by request, one planning
/// never picks by itself (recycling Scrap, room programs spec Decision 9), and null on every other,
/// where planning chooses the recipe.
/// </para>
/// </summary>
public readonly record struct ProduceTarget(ItemId Item, string Label, StorageId? Destination = null, SchematicId? Recipe = null);

/// <summary>
/// The composer's two target lists, resolved once from content, because content does not change
/// mid-game. Which build targets are still unbuilt is state, and <see cref="OrderComposerModel"/> reads
/// it per snapshot rather than here.
/// </summary>
public static class ComposerTargets
{
    /// <summary>
    /// Every scenario facility whose archetype names a construction unit, in scenario declaration
    /// order. Reactor Alpha and Factory Alpha are among them, because the unit belongs to the
    /// archetype and not the slot; they never show, because they open built.
    /// </summary>
    public static IReadOnlyList<BuildTarget> Build(ContentCatalog catalog, Scenario scenario)
    {
        var targets = new List<BuildTarget>();
        foreach (var facility in scenario.Facilities)
        {
            var archetype = catalog.Facility(facility.Archetype);
            if (archetype is null || ConstructionOrder.For(archetype, facility.Id, facility.LocalStorage) is not { } order)
            {
                continue;
            }

            targets.Add(new BuildTarget(
                facility.Id, facility.NameOverride ?? archetype.Label, order,
                archetype.Purpose, archetype.StandingPowerDraw));
        }

        return targets;
    }

    /// <summary>
    /// Every item an unlocked schematic produces, in unlock declaration order and de-duplicated by
    /// output, which is the order the planner itself prefers a producer in. Reading the scenario's
    /// unlocked set rather than every schematic in the catalog is what keeps the list to what the
    /// player can plan today. <paramref name="label"/> is the shell's item wording, passed in
    /// because it lives with the rest of the shell's words. Each target's destination is
    /// <see cref="RecipeOrder.Destination"/>, the one ASSEMBLE delivers to, so a bot ordered here
    /// lands in the hangar ASSEMBLE would have put it in.
    /// <para>
    /// <paramref name="byRequest"/> asks for the recipes planning never picks by itself
    /// (<c>byRequestOnly</c>) too, each as its own target after the rest, in unlock order, labelled
    /// <c>{output} from {first input}</c> and carrying its <see cref="ProduceTarget.Recipe"/>: the
    /// orders composer runs it (room programs spec, Decision 9). Off by default, because the plan
    /// composer cannot run a chosen recipe and would show a second Basic Metals that plans the first.
    /// A by-request recipe never claims its item's place among the ordinary targets.
    /// </para>
    /// </summary>
    public static IReadOnlyList<ProduceTarget> Produce(
        ContentCatalog catalog, Scenario scenario, Func<ItemId, string> label, bool byRequest = false)
    {
        var seen = new HashSet<ItemId>();
        var targets = new List<ProduceTarget>();
        var requested = new List<ProduceTarget>();
        foreach (var schematicId in scenario.UnlockedSchematics)
        {
            if (!catalog.Schematics.TryGet(schematicId, out var schematic))
            {
                continue;
            }

            var item = schematic.Output.Item;
            if (schematic.ByRequestOnly)
            {
                if (byRequest)
                {
                    var from = schematic.Inputs.Count > 0 ? $" from {label(schematic.Inputs[0].Item)}" : string.Empty;
                    requested.Add(new ProduceTarget(
                        item, label(item) + from, RecipeOrder.Destination(catalog, scenario, item), schematic.Id));
                }

                continue;
            }

            if (!seen.Add(item))
            {
                continue;
            }

            targets.Add(new ProduceTarget(item, label(item), RecipeOrder.Destination(catalog, scenario, item)));
        }

        targets.AddRange(requested);
        return targets;
    }
}
