using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Missions;

namespace Dimenship.Ui;

/// <summary>
/// Small, shared catalog-label lookups. Falling back to the raw id when the catalog has no label
/// for it, then upper-casing the result, is a real policy decision — it lived as two byte-for-byte
/// identical private copies, in the Operations view of the time and
/// <see cref="FacilityInspectorPanel"/>, before this. Only <c>ItemLabel</c> is consolidated here:
/// each panel's own <c>StorageLabel</c> / <c>FactoryLabel</c> / <c>TransportLabel</c> closes over
/// its own <c>_lastSnapshot</c> field and has exactly one call site, and the two archetype-lookup
/// call sites elsewhere resolve a facility to its archetype in genuinely different shapes — neither
/// is this kind of drift-prone duplication, so neither is folded in here.
/// </summary>
public static class Labels
{
    /// <summary>
    /// The command that takes the player to the Launch Pad to use (<see cref="ShellActions.GoToLaunchPadRequested"/>).
    /// Its words are fixed here because the campaign's lawyer plate carries them as a button, and
    /// the Debug menu's entry is the same command. The demo's directives do not carry it (launch
    /// holoscreen spec, Decision 3).
    /// </summary>
    public const string GoToLaunchPad = "GO TO LAUNCH PAD";

    /// <summary>
    /// The caption of the button under a room's WAIT line (<see cref="RoomControls"/>, issue #80): <c>INSPECT
    /// RESOURCE STORAGE</c>, <c>INSPECT FACTORY ALPHA</c>, <c>SHOW ORDERS</c>, or <see cref="GoToLaunchPad"/>. Its
    /// first words are none the rehearsal presses (<c>ALL ORDERS</c> is the QUEUE heading's), so it never finds this
    /// button in that one's place. A subject the snapshot no longer has is named by its id rather than dropped.
    /// </summary>
    public static string WaitSubject(Dimenship.Core.Presentation.WaitSubject subject, WorldSnapshot snapshot) => subject.Kind switch
    {
        WaitSubjectKind.Storage when subject.Storage is { } storage =>
            $"INSPECT {(snapshot.Storage(storage)?.Label ?? storage.Value).ToUpperInvariant()}",
        WaitSubjectKind.Facility when subject.Facility is { } facility =>
            $"INSPECT {snapshot.LabelOf(facility).ToUpperInvariant()}",
        WaitSubjectKind.Orders => "SHOW ORDERS",
        WaitSubjectKind.LaunchPad => GoToLaunchPad,
        _ => string.Empty,
    };

    public static string Item(ItemId id) =>
        (ShellContent.Catalog.Item(id)?.Label ?? id.Value).ToUpperInvariant();

    /// <summary>
    /// An item's catalog label made plural, in the catalog's own case (<c>Bulkheads</c>), for a
    /// sentence. An <c>S</c> is added as the status bar's counts add one (<c>2 PLANS WAITING</c>),
    /// unless the label already ends in one (<c>Basic Metals</c>). Only for a countable item, such as
    /// the bulkheads a space is fitted with: a mass noun reads as the bare label (<c>15 VOID DUST</c>)
    /// and never comes here. One rule, so the card's tooltip and the inspector's PRICE and button
    /// never name the material two ways, and a scenario whose material is not a bulkhead needs no
    /// change in either.
    /// </summary>
    public static string Plural(ItemId id)
    {
        var label = ShellContent.Catalog.Item(id)?.Label ?? id.Value;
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
    public static string Quantity(ItemId item, long milliUnits) =>
        ShellContent.Catalog.Item(item) is { } definition
            ? ItemQuantity.Format(definition, milliUnits)
            : Units.FormatCompact(milliUnits);

    /// <summary>
    /// <see cref="Quantity"/> without the fraction once there is a whole unit to read
    /// (<see cref="ItemQuantity.Short"/>), for a card or a feed where thousands of kilograms are not
    /// made clearer by the grams. Below one whole unit the fraction is kept, so a real quantity is
    /// never written as <c>0 kg</c>. The same fallback as <see cref="Quantity"/> for an unknown id.
    /// </summary>
    public static string ShortQuantity(ItemId item, long milliUnits) =>
        ShellContent.Catalog.Item(item) is { } definition
            ? ItemQuantity.Short(definition, milliUnits)
            : Units.FormatCompact(milliUnits);

    /// <summary>
    /// The unit word a quantity box wears beside its number: <c>kg</c> for a weighed item and nothing
    /// for a counted one, whose box is a plain count. A box takes whole units, so the suffix is what
    /// tells the player that <c>5</c> is five kilograms of ore and five bots alike without a word of
    /// its own. An item the catalog lacks gets none, the same guard as <see cref="Quantity"/>.
    /// </summary>
    public static string UnitSuffix(ItemId item) =>
        ShellContent.Catalog.Item(item) is { Unit: ItemUnit.Kilogram } ? "kg" : string.Empty;

    /// <summary>
    /// A count of a countable item and its upper-cased label, singular at exactly one and plural
    /// otherwise: <c>×6 BULKHEADS</c>, <c>×1 BULKHEAD</c>, <c>×2.5 BULKHEADS</c>. The number is
    /// <see cref="Quantity"/>'s, so a counted item wears its <c>×</c> here as it does everywhere else
    /// and a part-unit keeps its digits rather than being rounded to a count the hold does not hold.
    /// </summary>
    public static string Pieces(long milliUnits, ItemId id) =>
        $"{Quantity(id, milliUnits)} {(milliUnits == Units.MilliPerUnit ? Item(id) : Plural(id).ToUpperInvariant())}";

    /// <summary>An amount and its item, upper-cased, the item singular whatever the amount: <c>80 kg BASIC METALS</c>.</summary>
    public static string Amount(ItemId id, long milliUnits) => $"{Quantity(id, milliUnits)} {Item(id)}";

    /// <summary>
    /// What an order would wait for, on MAKE's lines and on BUILD's: a wait and not a lack, because it never blocks
    /// placing.
    /// </summary>
    public static string WaitsFor(ItemId id, long milliUnits) => $"WILL WAIT FOR {Amount(id, milliUnits)}";

    /// <summary>
    /// Where an input the hold lacks will come from, named by the inputs of the schematic the
    /// order's draft chose to make it with (<see cref="RecipeSupply"/>): <c>FROM MATTER MIX</c>,
    /// <c>FROM VOID DUST</c>, two or more joined with <c>+</c>. Read off the draft and never written
    /// from item ids here, so a recipe added to content names itself. One wording for the Loadouts
    /// cost box and its strip, which once read SHORT in warning colours over orders the planner then
    /// made from rock or void dust; an empty list (a schematic with no inputs) reads <c>MADE</c>.
    /// </summary>
    public static string MadeFrom(IReadOnlyList<ItemId> inputs) =>
        inputs.Count == 0 ? "MADE" : $"FROM {string.Join(" + ", inputs.Select(Item))}";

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
    /// A command the kernel refused, in its own sentence. One copy, shared by every control that sends a
    /// command, so one refusal is never worded two ways: the plan controls and the inspector each once
    /// wrote their own, and they disagreed. It named the old planner's issues beside the sentence too,
    /// until the plans and their drafts went (room programs plan, Task 12).
    /// </summary>
    public static string Refusal(CommandRefused refused) => Refusal(refused.Reason);

    /// <summary>The same for a plan the planner refused, which no command was sent for.</summary>
    public static string Refusal(string reason) => $"REFUSED: {reason}";

    /// <summary>
    /// A mission's phase in one word. One copy, shared by the pad's card and the pad's controls,
    /// so the card that reads <c>WORKING</c> never sits beside an inspector that says something
    /// else for the same craft. The fallback names the phase, so one appended to the kernel
    /// without a word here is visibly unworded rather than silently blank.
    /// </summary>
    public static string Phase(MissionPhase phase) => phase switch
    {
        MissionPhase.Preparing => "PREPARING",
        MissionPhase.Outbound => "OUTBOUND",
        MissionPhase.Working => "WORKING",
        MissionPhase.Inbound => "INBOUND",
        MissionPhase.Unloading => "UNLOADING",
        MissionPhase.Delivered => "DELIVERED",
        MissionPhase.Cancelled => "CANCELLED",
        MissionPhase.Lost => "LOST",
        _ => $"UNWORDED PHASE ({phase.ToString().ToUpperInvariant()})",
    };

    /// <summary>
    /// A mission's phase word, followed while its crew works a rock field by the cargo landed and aboard
    /// (<c>WORKING · LANDED 2,400 kg · ABOARD 800 kg</c>). It is read off the same moment of the work the Missions
    /// feed's scene reads (<see cref="TripClock"/>, then <see cref="MissionProgress"/>), so a pad's
    /// card and the feed never weigh a craft's cargo differently.
    /// </summary>
    public static string Phase(MissionState mission, long tick) =>
        AtWork(mission, tick) is { } progress ? $"{Phase(mission.Phase)} · {TripHeader.Progress(progress)}" : Phase(mission.Phase);

    /// <summary>
    /// <see cref="Phase(MissionState, long)"/> for a card, whose line is too narrow for all of it: <c>WORKING · LANDED 2,400
    /// kg</c>. What is aboard is left to the inspector and the feed.
    /// </summary>
    public static string ShortPhase(MissionState mission, long tick) =>
        AtWork(mission, tick) is { } progress ? $"{Phase(mission.Phase)} · {TripHeader.Landed(progress)}" : Phase(mission.Phase);

    /// <summary>
    /// A mission on the pad's graph card: the site and the phase, and while the crew works a rock field
    /// <see cref="ShortPhase"/> alone. With the site and the whole reading the line was cut in the middle of the kilograms,
    /// <c>LANDED 5…</c>, the one figure on it that moves.
    /// </summary>
    public static string CardLine(MissionState mission, long tick) =>
        AtWork(mission, tick) is null ? $"{Site(mission.Site)} · {Phase(mission.Phase)}" : ShortPhase(mission, tick);

    /// <summary>The cargo of a craft whose crew is working a rock field at <paramref name="tick"/>, and null for any other.</summary>
    private static RunProgress? AtWork(MissionState mission, long tick) =>
        mission.Phase == MissionPhase.Working
        && ShellContent.Catalog.Stratum(mission.Site) is { } site
        && TripClock.Of(mission, site, tick, 0) is { } moment
            ? MissionProgress.Of(mission, moment.PhasePermille, TripClock.PhaseSubPermille(mission, site, tick, 0))
            : null;

    /// <summary>
    /// A site's label, upper-cased, falling back to its id: the policy <see cref="Item"/> applies
    /// to items, for the same two readers as <see cref="Phase"/>. A mission naming a site the
    /// catalog lost is save drift the loader reports, so the fallback is a last resort, not a path.
    /// </summary>
    public static string Site(StratumId id) =>
        (ShellContent.Catalog.Stratum(id)?.Label ?? id.Value).ToUpperInvariant();

    /// <summary>
    /// A recipe in the player's words, upper-cased: <c>BASIC METALS FROM MATTER MIX</c>. The kernel's own
    /// rule (<see cref="RecipeWords"/>), which its refusals use too, so an order's job lines and a
    /// refusal naming the same recipe read alike. An id the catalog lacks falls back to the id.
    /// </summary>
    public static string Recipe(SchematicId id) =>
        ShellContent.Catalog.Schematics.TryGet(id, out var schematic)
            ? RecipeWords.Of(schematic, Item)
            : id.Value.ToUpperInvariant();

    /// <summary>
    /// What an order or a job is of, upper-cased and plural for a counted item (<c>COMPONENTS</c>) and the bare
    /// label for a weighed one (<c>BASIC METALS</c>).
    /// </summary>
    public static string Goods(ItemId id) =>
        ShellContent.Catalog.Item(id) is { Unit: ItemUnit.Kilogram } ? Item(id) : Plural(id).ToUpperInvariant();

    /// <summary>
    /// The <see cref="Goods"/> a recipe makes: the short name of a job in a list, as the spec's order list and
    /// room inspector name a job by what it makes.
    /// </summary>
    public static string Makes(SchematicId id) =>
        ShellContent.Catalog.Schematics.TryGet(id, out var schematic)
            ? Goods(schematic.Output.Item)
            : id.Value.ToUpperInvariant();

    /// <summary>
    /// What an order's job is called on the order's own card: <see cref="Makes"/> for a factory's, and the
    /// source alone for a reactor's, <c>FROM VOID DUST</c>. That job is a stock order, so the card's title names
    /// what it makes and the source is what the player chose. The whole recipe beside a room's name was too long
    /// for the card and cut the room to <c>MATTER REACTO…</c>, which hid whether it was Alpha or Beta.
    /// </summary>
    public static string Job(SchematicId id) =>
        ShellContent.Catalog.Schematics.TryGet(id, out var schematic)
        && schematic is { RequiredFacilityType: FacilityType.MatterReactor, Inputs.Count: > 0 }
            ? $"FROM {string.Join(" AND ", schematic.Inputs.Select(i => Item(i.Item)))}"
            : Makes(id);

    /// <summary>
    /// A share of a room's time in the player's words (the room inspector's TIME, and the spec's
    /// <c>WORKING 42%   WAITING FOR DELIVERY 58%</c>), worded by <see cref="WaitText.Time"/> beside the wait
    /// line's words, so the two cannot name one wait two ways.
    /// </summary>
    public static string Time(UtilizationCategory category) => WaitText.Time(category);
}
