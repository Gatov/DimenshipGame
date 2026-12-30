using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel;

/// <summary>
/// How the shell writes an item, an amount of one, a recipe and a kind of facility, over one catalog. It is here and not
/// in the Godot project so that a model can answer in the words a view shows, and a test can read them; the views call it
/// through <c>Labels</c>, which holds the process's catalog, so there is one wording and not two.
/// </summary>
public readonly record struct CatalogWords(ContentCatalog Catalog)
{
    public string Item(ItemId id) =>
        (Catalog.Item(id)?.Label ?? id.Value).ToUpperInvariant();

    /// <summary>
    /// An item's catalog label made plural, in the catalog's own case (<c>Bulkheads</c>), for a
    /// sentence. An <c>S</c> is added as the status bar's counts add one (<c>2 PLANS WAITING</c>),
    /// unless the label already ends in one (<c>Basic Metals</c>). Only for a countable item, such as
    /// the bulkheads a space is fitted with: a mass noun reads as the bare label (<c>15 VOID DUST</c>)
    /// and never comes here. One rule, so the card's tooltip and the inspector's PRICE and button
    /// never name the material two ways, and a scenario whose material is not a bulkhead needs no
    /// change in either.
    /// </summary>
    public string Plural(ItemId id)
    {
        var label = Catalog.Item(id)?.Label ?? id.Value;
        return label.EndsWith('s') || label.EndsWith('S') ? label : $"{label}s";
    }

    /// <summary>
    /// An item's quantity in that item's own unit, with every digit it needs: <c>8,000 kg</c> of a
    /// weighed material, <c>×2</c> of a counted one (<see cref="ItemQuantity.Format"/>). This is the
    /// one way the shell writes how much of an item there is: <c>Units.Format</c> knows no unit, so a
    /// bot and a tonne of ore both read <c>1.000</c> through it, which is the confusion the kilogram
    /// economy ends. An id the catalog lacks falls back to the bare number
    /// (<see cref="Units.FormatCompact"/>) rather than to a unit it cannot know: the snapshot names
    /// only catalog items, so the fallback is a guard, and a guessed unit would be a wrong one.
    /// </summary>
    public string Quantity(ItemId item, long milliUnits) =>
        Catalog.Item(item) is { } definition
            ? ItemQuantity.Format(definition, milliUnits)
            : Units.FormatCompact(milliUnits);

    /// <summary>How much of an amount is made, the unit said once (<see cref="ItemQuantity.OutOf"/>).</summary>
    public string OutOf(ItemId item, long made, long asked) =>
        Catalog.Item(item) is { } definition
            ? ItemQuantity.OutOf(definition, made, asked)
            : $"{Units.FormatCompact(made)}/{Units.FormatCompact(asked)}";

    /// <summary>
    /// A count of a countable item and its upper-cased label, singular at exactly one and plural
    /// otherwise: <c>×6 BULKHEADS</c>, <c>×1 BULKHEAD</c>, <c>×2.5 BULKHEADS</c>. The number is
    /// <see cref="Quantity"/>'s, so a counted item wears its <c>×</c> here as it does everywhere else
    /// and a part-unit keeps its digits rather than being rounded to a count the hold does not hold.
    /// </summary>
    public string Pieces(long milliUnits, ItemId id) =>
        $"{Quantity(id, milliUnits)} {(milliUnits == Units.MilliPerUnit ? Item(id) : Plural(id).ToUpperInvariant())}";

    /// <summary>An amount and its item, upper-cased, the item singular whatever the amount: <c>80 kg BASIC METALS</c>.</summary>
    public string Amount(ItemId id, long milliUnits) => $"{Quantity(id, milliUnits)} {Item(id)}";

    /// <summary>
    /// A facility's kind in the player's words, for the inspector's subtitle. The enum's own name
    /// read <c>MISSIONDOCK</c> under a card the whole game calls a Launch Pad; a kind added to the
    /// enum and not here falls back to that name rather than to nothing.
    /// </summary>
    public static string FacilityKind(FacilityType type) => type switch
    {
        FacilityType.Extractor => "EXTRACTOR",
        FacilityType.MatterReactor => "MATTER REACTOR",
        FacilityType.Factory => "FACTORY",
        FacilityType.MissionDock => "LAUNCH PAD",
        _ => type.ToString().ToUpperInvariant(),
    };

    /// <summary>
    /// A recipe in the player's words, its goods upper-cased: <c>BASIC METALS from MATTER MIX</c>. The kernel's own
    /// rule (<see cref="RecipeWords"/>), which its refusals use too, so an order's job lines and a
    /// refusal naming the same recipe read alike. A factory set up for a frame reads the frame's label, <c>HAULER</c>,
    /// and an id the catalog lacks falls back to the id.
    /// </summary>
    public string Recipe(SchematicId id) =>
        Catalog.Schematics.TryGet(id, out var schematic)
            ? RecipeWords.Of(schematic, Item)
            : JobRecipe.Label(Catalog, id).ToUpperInvariant();
}
