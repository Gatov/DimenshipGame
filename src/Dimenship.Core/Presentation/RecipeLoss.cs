using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>
/// What a recipe loses: the weight of its inputs less the weight of its output, which a reactor burns in the
/// separation or leaves as waste nothing aboard can use (issue #98, <c>2026-12-22-reactor-remainder-design.md</c>;
/// <c>docs/design/world-rules.md</c> §5). Without it 200 of every 250 kg of Matter Mix vanished from the hold
/// without a word, and a player watching a trip's rock become a fifth of its weight in metal had nothing to say
/// where the rest went.
/// <para>
/// It is one figure, worded LOST, and never burnt and wasted apart (the owner, 2026-12-22): nothing in the game
/// treats the two differently, so two figures would be a distinction the player cannot act on.
/// </para>
/// <para>
/// It is said only of a recipe whose every input and output is weighed, and only when something is lost. A factory
/// turns kilograms into counted pieces, and a piece's authored weight is how much hold it takes, not a claim about
/// where the rest of the metal went, so a factory recipe says nothing rather than a loss the content never meant.
/// A recipe with no inputs (the dust collector's) would lose a negative amount, and says nothing too.
/// </para>
/// <para>
/// It is worked out from the catalog each time and never stored: no state, save, event or content field carries it,
/// so it cannot disagree with the recipe it describes. When a reactor's yield can be upgraded the figure has to
/// follow the run as made, and this is where that changes.
/// </para>
/// </summary>
public static class RecipeLoss
{
    /// <summary>What <paramref name="lots"/> of <paramref name="recipe"/> lose, in milli-kilograms, or null when it is not all weighed or loses nothing.</summary>
    public static long? Of(SchematicDefinition recipe, long lots, ContentCatalog catalog)
    {
        if (recipe.Inputs.Count == 0 || !Weighed(recipe.Output, catalog) || !recipe.Inputs.All(input => Weighed(input, catalog)))
        {
            return null;
        }

        var lost = lots * (recipe.Inputs.Sum(input => input.Quantity) - recipe.Output.Quantity);
        return lost > 0 ? lost : null;
    }

    /// <summary>
    /// The inspector's line under a reactor's JOB: <c>FULL RUN 250 kg MATTER MIX → 50 kg · 200 kg LOST</c>, or null when
    /// <see cref="Of"/> is. The output is named by its amount alone,
    /// since the JOB row above already names it. A full run and not the recipe's own amounts: those are of one kilogram,
    /// and a run is what the player sees going in and coming out.
    /// </summary>
    public static string? FullRun(SchematicDefinition recipe, RunShape shape, ContentCatalog catalog)
    {
        var lots = shape.FullRun;
        if (Of(recipe, lots, catalog) is not { } lost)
        {
            return null;
        }

        var inputs = string.Join(" + ", recipe.Inputs.Select(input => $"{Weight(input, lots, catalog)} {Label(input.Item, catalog)}"));
        return $"FULL RUN {inputs} → {Weight(recipe.Output, lots, catalog)} · {ItemQuantity.Kilograms(lost)} LOST";
    }

    /// <summary>
    /// The MAKE form's line for an order's plan: what its job loses, however it divides into runs, as
    /// <c>1,000 kg LOST</c>; null when it has no job or loses nothing.
    /// </summary>
    public static string? Total(PlannedJob? job, ContentCatalog catalog) =>
        job is not null && catalog.Schematics.TryGet(job.Schematic, out var recipe) && Of(recipe, job.Lots, catalog) is { } lost
            ? $"{ItemQuantity.Kilograms(lost)} LOST"
            : null;

    private static bool Weighed(ItemAmount amount, ContentCatalog catalog) =>
        catalog.Item(amount.Item) is { Unit: ItemUnit.Kilogram };

    private static string Weight(ItemAmount amount, long lots, ContentCatalog catalog) =>
        ItemQuantity.Format(catalog.Item(amount.Item)!, lots * amount.Quantity);

    private static string Label(ItemId item, ContentCatalog catalog) =>
        (catalog.Item(item)?.Label ?? item.Value).ToUpperInvariant();
}
