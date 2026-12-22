using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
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
/// <paramref name="Recipe"/> is set where the player names the source: a good a reactor can make from more
/// than one thing (reactor program spec, Decision 5), and a recipe planning never picks by itself (recycling
/// Scrap, room programs spec Decision 9). It is null on every other, where there is nothing to choose.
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
    /// Every item an unlocked schematic produces, in unlock declaration order, which is the order the
    /// planner itself prefers a producer in. Reading the scenario's unlocked set rather than every schematic
    /// in the catalog is what keeps the list to what the player can plan today. <paramref name="label"/> is
    /// the shell's item wording, passed in because it lives with the rest of the shell's words. Each target's
    /// destination is <see cref="RecipeOrder.Destination"/>, the one ASSEMBLE delivers to, so a bot ordered
    /// here lands in the hangar ASSEMBLE would have put it in.
    /// <para>
    /// <b>A good a reactor can make from more than one thing is offered once per source, and never without
    /// one</b>: <c>Basic Metals from Matter Mix</c>, <c>from Void Dust</c>, <c>from Scrap</c>, side by side and
    /// worded by <see cref="RecipeWords"/>, as the composer's job rows are. An order for stock is a manual
    /// instruction that keeps its recipe to the end (reactor program spec, Decision 5). A plain <c>Basic
    /// Metals</c> beside them left the source to planning, which chose by what storage held at that moment, so
    /// an order placed with no rock aboard stayed on hydrogen after a trip brought some, and the player had
    /// never been asked. A reactor's own program still chooses for itself what it makes for a need.
    /// </para>
    /// </summary>
    public static IReadOnlyList<ProduceTarget> Produce(ContentCatalog catalog, Scenario scenario, Func<ItemId, string> label)
    {
        var recipes = scenario.UnlockedSchematics
            .Select(id => catalog.Schematics.TryGet(id, out var schematic) ? schematic : null)
            .OfType<SchematicDefinition>();

        var targets = new List<ProduceTarget>();
        foreach (var sources in recipes.GroupBy(r => r.Output.Item))
        {
            var item = sources.Key;
            var destination = RecipeOrder.Destination(catalog, scenario, item);
            var choice = sources.Count() > 1;
            var named = sources
                .Where(r => r.ByRequestOnly || (choice && r.RequiredFacilityType == FacilityType.MatterReactor))
                .ToList();
            if (named.Count < sources.Count())
            {
                targets.Add(new ProduceTarget(item, label(item), destination));
            }

            targets.AddRange(named.Select(r => new ProduceTarget(item, RecipeWords.Of(r, label), destination, r.Id)));
        }

        return targets;
    }
}
