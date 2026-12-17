using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Planning;
using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Missions;

namespace Dimenship.Ui;

/// <summary>
/// Small, shared catalog-label lookups. Falling back to the raw id when the catalog has no label
/// for it, then upper-casing the result, is a real policy decision — it lived as two byte-for-byte
/// identical private copies, in <see cref="OperationsFocus"/> and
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

    public static string Item(ItemId id) =>
        (ShellContent.Catalog.Item(id)?.Label ?? id.Value).ToUpperInvariant();

    /// <summary>
    /// An item's catalog label made plural, in the catalog's own case (<c>Bulkheads</c>), for a
    /// sentence. An <c>S</c> is added as the status bar's counts add one (<c>2 PLANS WAITING</c>),
    /// unless the label already ends in one (<c>Basic Metals</c>). Only for a countable item, such as
    /// the bulkheads a space is fitted with: a mass noun reads as the bare label (<c>15 HYDROGEN</c>)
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

    /// <summary>
    /// Where an input the hold lacks will come from, named by the inputs of the schematic the
    /// order's draft chose to make it with (<see cref="RecipeSupply"/>): <c>FROM MATTER MIX</c>,
    /// <c>FROM HYDROGEN</c>, two or more joined with <c>+</c>. Read off the draft and never written
    /// from item ids here, so a recipe added to content names itself. One wording for the Loadouts
    /// cost box and its strip, which once read SHORT in warning colours over orders the planner then
    /// made from rock or hydrogen; an empty list (a schematic with no inputs) reads <c>MADE</c>.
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
    /// A draft issue in the shell's words. One copy, shared by the composer, the plan controls and
    /// the inspector's build quote (U4), so one issue is never named two ways.
    /// <para>
    /// Every kind has its own sentence, in the player's vocabulary (facility, line, storage) rather
    /// than the kernel's (executor, endpoint) (UX-09). Four kinds once fell through to the enum's
    /// own name, so a player short of a line read <c>NOEXECUTORORLINE</c>. The planning kinds share
    /// their wording with <see cref="Unplannable"/>, since a committed plan reports the same
    /// conditions after the fact. The fallback still names the kind, so a kind appended to the
    /// kernel without a sentence here is visibly unworded rather than silently blank.
    /// </para>
    /// </summary>
    public static string Issue(DraftIssueKind kind) => kind switch
    {
        DraftIssueKind.IncompatibleExecutor => "THAT FACILITY CANNOT RUN THIS",
        DraftIssueKind.NoSuchRoute => "NO LINE RUNS THAT ROUTE",
        DraftIssueKind.UnknownEndpoint => "UNKNOWN STORAGE",
        DraftIssueKind.NonPositiveQuantity => "QUANTITY MUST BE ABOVE ZERO",
        DraftIssueKind.UnbuiltExecutor => "FACILITY NOT BUILT YET",
        DraftIssueKind.NotCommandable => "PASSIVE SOURCE — IT CANNOT BE ORDERED",
        DraftIssueKind.MaterialShortage => "NOT IN HOLD — ACQUIRE",
        DraftIssueKind.GoalShortfall => "THIS ORDER FALLS SHORT OF ITS GOAL",
        DraftIssueKind.LockedSchematic => Unplannable(UnplannableReason.LockedSchematic),
        DraftIssueKind.NoExecutorOrLine => Unplannable(UnplannableReason.NoExecutorOrLine),
        DraftIssueKind.CyclicSchematic => Unplannable(UnplannableReason.CyclicSchematic),
        DraftIssueKind.BotNotAccepted => "BOTS GO TO THE HANGAR",
        DraftIssueKind.HangarFull => "HANGAR FULL",
        _ => $"UNWORDED ISSUE ({kind.ToString().ToUpperInvariant()})",
    };

    /// <summary>
    /// A command the kernel refused: its own reason, then the planner's issues when an amend or a
    /// move could not be planned. One copy beside <see cref="Issue"/>, for the same reason: the plan
    /// controls and the inspector each wrote their own, and they disagreed, one leading with the
    /// kernel's reason and the other showing the issues alone.
    /// </summary>
    public static string Refusal(CommandRefused refused) => Refusal(refused.Reason, refused.Issues);

    /// <summary>
    /// A draft approval refused: there is no kernel sentence, only the draft's issues. The
    /// inspector's BUILD shows this.
    /// </summary>
    public static string Refusal(PlanApprovalRefused refused) => Refusal(null, refused.Issues);

    private static string Refusal(string? reason, IReadOnlyList<DraftIssue> issues)
    {
        var named = string.Join(", ", issues.Select(i => Issue(i.Kind)).Distinct());
        return (reason, named.Length > 0) switch
        {
            (null, true) => $"REFUSED: {named}",
            (null, false) => "REFUSED",
            (_, true) => $"REFUSED: {reason} ({named})",
            (_, false) => $"REFUSED: {reason}",
        };
    }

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
    /// A mission's phase word, followed while its bot works a sortie site by the sortie it is on
    /// (<c>WORKING · SORTIE 2/4</c>). The sortie is read off the same working permille the Missions
    /// feed's scene reads (<see cref="TripClock"/>, then <see cref="MissionSorties"/>), so a pad's
    /// card and the feed never name two different sorties for one craft.
    /// </summary>
    public static string Phase(MissionState mission, long tick)
    {
        var word = Phase(mission.Phase);
        if (mission.Phase != MissionPhase.Working
            || ShellContent.Catalog.Stratum(mission.Site) is not { } site
            || TripClock.Of(mission, site, tick, 0) is not { } moment
            || MissionSorties.Of(mission.Work, mission.Phase, moment.PhasePermille) is not { } sorties)
        {
            return word;
        }

        return $"{word} · {TripHeader.Sortie(sorties)}";
    }

    /// <summary>
    /// A site's label, upper-cased, falling back to its id: the policy <see cref="Item"/> applies
    /// to items, for the same two readers as <see cref="Phase"/>. A mission naming a site the
    /// catalog lost is save drift the loader reports, so the fallback is a last resort, not a path.
    /// </summary>
    public static string Site(StratumId id) =>
        (ShellContent.Catalog.Stratum(id)?.Label ?? id.Value).ToUpperInvariant();

    /// <summary>
    /// A recipe in the player's words, upper-cased: <c>BASIC METALS FROM MATTER MIX</c>. The kernel's own
    /// rule (<see cref="RecipeWords"/>), which its refusals use too, so the composer's job rows and a
    /// refusal naming the same recipe read alike. An id the catalog lacks falls back to the id.
    /// </summary>
    public static string Recipe(SchematicId id) =>
        ShellContent.Catalog.Schematics.TryGet(id, out var schematic)
            ? RecipeWords.Of(schematic, Item)
            : id.Value.ToUpperInvariant();

    /// <summary>
    /// What a recipe makes, upper-cased and plural for a counted item (<c>COMPONENTS</c>) and the bare
    /// label for a weighed one (<c>BASIC METALS</c>): the short name of a job in a list, as the spec's
    /// order list and room inspector name a job by what it makes.
    /// </summary>
    public static string Makes(SchematicId id)
    {
        if (!ShellContent.Catalog.Schematics.TryGet(id, out var schematic))
        {
            return id.Value.ToUpperInvariant();
        }

        var output = schematic.Output.Item;
        return ShellContent.Catalog.Item(output) is { Unit: ItemUnit.Kilogram } ? Item(output) : Plural(output).ToUpperInvariant();
    }

    /// <summary>
    /// A share of a room's time in the player's words (the room inspector's TIME, and the spec's
    /// <c>WORKING 42%   WAITING FOR DELIVERY 58%</c>). The fallback names the category, so one appended to
    /// the kernel without words here is visibly unworded rather than blank.
    /// </summary>
    public static string Time(UtilizationCategory category) => category switch
    {
        UtilizationCategory.Working => "WORKING",
        UtilizationCategory.Idle => "IDLE",
        UtilizationCategory.WaitingForDelivery => "WAITING FOR DELIVERY",
        UtilizationCategory.MissingMaterial => "MISSING MATERIAL",
        UtilizationCategory.StorageFull => "STORAGE FULL",
        UtilizationCategory.Throttled => "SHORT OF POWER",
        UtilizationCategory.SwitchingOver => "CHANGING OVER",
        UtilizationCategory.Held => "HELD",
        _ => $"UNWORDED ({category.ToString().ToUpperInvariant()})",
    };

    /// <summary>Why a committed plan could not supply something, in the same words a draft uses.</summary>
    public static string Unplannable(UnplannableReason reason) => reason switch
    {
        UnplannableReason.LockedSchematic => "NO UNLOCKED SCHEMATIC MAKES THIS",
        UnplannableReason.NoExecutorOrLine => "NO BUILT FACILITY OR LINE CAN MAKE OR MOVE THIS",
        UnplannableReason.CyclicSchematic => "ITS SCHEMATIC NEEDS ITS OWN OUTPUT",
        _ => $"UNWORDED REASON ({reason.ToString().ToUpperInvariant()})",
    };
}
