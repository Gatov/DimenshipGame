using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>
/// What a recipe loses: the weight of its inputs less the weight of its output, which a reactor burns in the
/// separation or leaves as waste nothing aboard can use (issue #98, <c>2026-12-22-reactor-remainder-design.md</c>;
/// <c>docs/Dimenship World Rules.md</c> §5). Without it 200 of every 250 kg of Matter Mix vanished from the hold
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
    /// <summary>What one run of <paramref name="recipe"/> loses, in milli-kilograms, or null when it is not all weighed or loses nothing.</summary>
    public static long? Of(SchematicDefinition recipe, ContentCatalog catalog)
    {
        if (recipe.Inputs.Count == 0 || !Weighed(recipe.Output, catalog) || !recipe.Inputs.All(input => Weighed(input, catalog)))
        {
            return null;
        }

        var lost = recipe.Inputs.Sum(input => input.Quantity) - recipe.Output.Quantity;
        return lost > 0 ? lost : null;
    }

    /// <summary>
    /// The inspector's line under a reactor's JOB: <c>EACH RUN 250 kg MATTER MIX → 50 kg · 200 kg LOST</c>, or null when
    /// <see cref="Of"/> is. The output is named by its amount alone, since the JOB row above already names it.
    /// </summary>
    public static string? EachRun(SchematicDefinition recipe, ContentCatalog catalog)
    {
        if (Of(recipe, catalog) is not { } lost)
        {
            return null;
        }

        var inputs = string.Join(" + ", recipe.Inputs.Select(input => $"{Weight(input, catalog)} {Label(input.Item, catalog)}"));
        return $"EACH RUN {inputs} → {Weight(recipe.Output, catalog)} · {ItemQuantity.Kilograms(lost)} LOST";
    }

    /// <summary>
    /// The MAKE form's line for an order's plan: each job's runs times its recipe's loss, summed, as
    /// <c>1,000 kg LOST</c>; null when no job loses anything. Shipped, only a reactor's job does, because a plan stops at
    /// what a reactor makes.
    /// </summary>
    public static string? Total(IEnumerable<PlannedJob> jobs, ContentCatalog catalog)
    {
        var total = 0L;
        foreach (var job in jobs)
        {
            if (catalog.Schematics.TryGet(job.Schematic, out var recipe) && Of(recipe, catalog) is { } lost)
            {
                total += lost * job.Runs;
            }
        }

        return total > 0 ? $"{ItemQuantity.Kilograms(total)} LOST" : null;
    }

    private static bool Weighed(ItemAmount amount, ContentCatalog catalog) =>
        catalog.Item(amount.Item) is { Unit: ItemUnit.Kilogram };

    private static string Weight(ItemAmount amount, ContentCatalog catalog) =>
        ItemQuantity.Format(catalog.Item(amount.Item)!, amount.Quantity);

    private static string Label(ItemId item, ContentCatalog catalog) =>
        (catalog.Item(item)?.Label ?? item.Value).ToUpperInvariant();
}
