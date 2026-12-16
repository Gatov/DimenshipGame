using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Planning;

/// <summary>
/// A production facility, as the planner needs to see it.
/// <para>
/// <paramref name="Occupied"/> is separate from <paramref name="QueuedTicks"/> because a standing
/// order is permanently busy, and a duration cannot say that without picking a large number.
/// A facility with nothing indefinite queued is preferred over one that has, however deep its
/// queue: finite work drains, a standing order does not.
/// </para>
/// <para>
/// <paramref name="QueuedTicks"/> is the finite work queued ahead, in ticks at this facility's
/// rate: each task's remaining runs at its schematic's run length. It replaced a run count (K5b),
/// which weighed a pressing run and a frames run as equal and could not be added to the time a
/// stage's lines take.
/// </para>
/// <para>
/// <paramref name="WorkRatePerTick"/> is the effective rate after upgrades — the same number
/// <c>SimulationEngine.WorkRate</c> charges a run against — so <c>EstimatedTicks</c> divides by
/// what a run will actually cost rather than by the archetype's unmodified figure.
/// </para>
/// <para>
/// <paramref name="Commandable"/> is false for a passive source. Such a facility is listed, unlike an
/// unbuilt one, so that a draft naming it can be told precisely that it is not commandable. The
/// planner never chooses one. The view once left passive sources out, and a draft locked to the
/// extractor then reported <c>UnbuiltExecutor</c>, which was true of nothing. See
/// <c>2026-09-16-editable-production-plans-design.md</c> Decision 11.
/// </para>
/// <para>
/// <paramref name="Setups"/> and <paramref name="SwitchOverTicks"/> let the estimate charge a
/// changeover (K5c). <paramref name="Setups"/> lists every schematic the facility is set up for or
/// will be: the configured one, the one a switch-over in progress is loading, and each unfinished
/// queued task's. A stage on any of them is grouped with that work, because selection prefers the
/// configured schematic. A stage on none of them pays one switch-over. An empty list is a facility
/// never configured, which pays nothing, as in selection. Without them the estimate sent every
/// hardening in situation A to Reactor Alpha, which then switched eight times while Reactor Beta
/// stood idle (<c>docs/reviews/2026-10-10-e3-experiment-report.md</c>). Both default to "no
/// changeover", so a view that predates them estimates as it did.
/// </para>
/// </summary>
public sealed record PlannerFacility(
    ExecutorId Id,
    FacilityType Type,
    StorageId LocalStorage,
    long QueuedTicks,
    bool Occupied,
    long WorkRatePerTick,
    bool Commandable,
    IReadOnlyList<SchematicId>? Setups = null,
    long SwitchOverTicks = 0);

/// <summary>
/// A transport line, as the planner needs to see it. The route is here because a line can only
/// serve the leg it was built for: choosing by load alone would pick a line that cannot make the
/// journey. <paramref name="ThroughputPerTick"/> is the effective, post-upgrade rate, for the same
/// reason <see cref="PlannerFacility.WorkRatePerTick"/> is.
/// <para>
/// <paramref name="LengthTicks"/> is here because it is time a plan spends and cannot spend
/// faster: a leg takes as long as the material needs to be picked up, plus the whole of the belt
/// once. An estimate that left it out would promise every plan a delivery it cannot make.
/// </para>
/// </summary>
public sealed record PlannerTransport(
    ExecutorId Id,
    StorageId From,
    StorageId To,
    long QueuedTransfers,
    long ThroughputPerTick,
    long LengthTicks);

/// <summary>
/// Everything the planner is allowed to know. It takes this rather than the engine, which is what
/// keeps planning pure: a plan is a description of how a goal may be fulfilled, and producing one
/// must not change the world it describes.
/// </summary>
public interface IWorldView
{
    SchematicCatalog Schematics { get; }

    /// <summary>The storage plans route material through.</summary>
    StorageId Hold { get; }

    /// <summary>Production facilities, in world definition order.</summary>
    IReadOnlyList<PlannerFacility> Facilities { get; }

    /// <summary>Transport lines, in world definition order.</summary>
    IReadOnlyList<PlannerTransport> TransportLines { get; }

    /// <summary>
    /// How much of an item sits in <see cref="Hold"/> right now. It is the planner's only supply.
    /// <para>
    /// Nothing else counts: not a facility buffer, not a Launch Pad hold, not cargo on a belt, and
    /// not the output of work already queued, even work bound for the hold. The planner can only
    /// route material out of the hold, so stock anywhere else is stock it cannot spend. Counting
    /// another plan's output was worse still: a second order read the first order's unit as its own,
    /// planned only a final haul, and stalled for good. The scheduling baseline
    /// (<c>docs/reviews/2026-10-09-scheduling-baseline.md</c>) records that defect, and this rule
    /// replaced the old vessel-wide <c>Uncommitted</c> arithmetic to remove it.
    /// </para>
    /// <para>
    /// The consequence is deliberate. Two plans ordered back to back each order their own
    /// production, and two plans that both read the same hold stock may both count on it.
    /// Sequencing orders, avoiding over-production and spending stock that is not yet in the hold
    /// is the optimization the game hands the player, not one the planner makes for them.
    /// </para>
    /// </summary>
    long InHold(ItemId item);

    /// <summary>
    /// Whether the vessel has, or will have, a bot that a site with a yield takes: one in any
    /// storage (a hangar, a factory buffer), on a belt, crewing a trip still under way, or the
    /// output of unfinished production. The planner asks it only when no recipe for an item is
    /// covered by the hold (<c>2026-12-16-kilogram-economy-design.md</c>, Decision 5): a vessel that
    /// can mine waits for the first recipe's mined input, and one that cannot plans on what a
    /// passive source makes instead.
    /// <para>
    /// It is a question about the world and not about the plan, and it reads every place a bot can
    /// be, because a miner the view missed would be read as none, and an order then committed to
    /// synthesis would spend hydrogen while a trip was bringing the rock home. A miner being made
    /// counts, or the first miner's own order would read the vessel as one that cannot mine and send
    /// every later order to the passive source while the miner was on the line.
    /// </para>
    /// </summary>
    bool CanMine { get; }

    /// <summary>
    /// Whether the player may build from a schematic. The planner asks the world rather than the
    /// catalog: what is unlocked is a property of campaign progress, and the catalog holding that
    /// set today is where it lives, not where it belongs.
    /// </summary>
    bool IsUnlocked(SchematicId schematic);

    /// <summary>
    /// Whether <paramref name="item"/> may be put down in <paramref name="storage"/>: an ordinary
    /// item anywhere but a hangar, a workpiece only in a buffer whose facility type works it (K3),
    /// and a bot only in a hangar or such a buffer (launch holoscreen Decision 2). The draft asks
    /// this so a move the engine would refuse is refused before approval.
    /// </summary>
    bool Accepts(StorageId storage, ItemId item);

    /// <summary>
    /// Whether <paramref name="item"/> is a bot. The draft asks it of the goal: a bot goal with a
    /// destination is delivered straight there and never through the hold, which refuses it. It
    /// is asked rather than inferred from <see cref="Accepts"/> because the hold refuses a
    /// workpiece too, and a workpiece goal with a destination must stay the draft it always was.
    /// </summary>
    bool IsBot(ItemId item);

    /// <summary>
    /// Whether <paramref name="storage"/> is a hangar, which takes bots only. The draft asks it to
    /// word a refusal: ordinary stock sent into a hangar is refused as the hangar refuses it, with
    /// <see cref="Draft.DraftIssueKind.BotNotAccepted"/>, and never as a misplaced workpiece, which
    /// it is not. The same sentence then reaches the player from the draft, from <c>Enqueue</c>
    /// and from a save.
    /// </summary>
    bool IsHangar(StorageId storage);

    /// <summary>
    /// Whether <paramref name="hangar"/> has room for <paramref name="bots"/> beside everything
    /// already bound for it: its stock, the bots of every expedition away that will land there, and
    /// what every unfinished transfer into it has still to deliver. The draft asks it of a bot goal
    /// and marks a goal that does not fit <see cref="Draft.DraftIssueKind.HangarFull"/> (Ruling
    /// F-1). A hangar's room for delivery alone cannot answer it, because a bot bound there by a
    /// plan is not in it until it lands, and two orders asked in turn would each be told about the
    /// same room; a hangar has no way out, so the bot that finds it taken waits at its line's head
    /// for good.
    /// </summary>
    bool HangarHasRoom(StorageId hangar, ItemAmount bots);
}
