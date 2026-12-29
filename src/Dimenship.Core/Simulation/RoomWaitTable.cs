using Dimenship.Core.Presentation;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// Everything a <see cref="RoomWait"/> means that follows from the wait alone. What needs the room as well
/// (the item it is missing, the recipe that is locked, Scrap being cleared) is worded in <see cref="WaitText"/>,
/// which falls back to <paramref name="Words"/>.
/// </summary>
/// <param name="Category">The share of time one tick of it is counted under.</param>
/// <param name="StopsHelp">
/// Whether a room in this wait will make nothing for anyone until the player acts, so that it is no help to a room
/// waiting for its goods. Narrower than "only the player can end it": a room that takes no queued work still takes
/// up a part its own lines make, and one whose orders are held may too. Marking either would tell a waiting room that
/// nobody is making what is about to be made. Missing material stops help only while nobody brings it, which the wait
/// alone does not say, so the engine asks that beside this.
/// </param>
/// <param name="Words">The wait in the player's words, with nothing said of the rest of the vessel.</param>
/// <param name="Standing">How the facility's card stands.</param>
/// <param name="Reason">
/// The nearest postponement reason, or null when none is true: a kit on its line and goods on their way out are waits
/// that no reason names, and the nearest one, missing input, is a cause the room does not have.
/// </param>
/// <param name="Subject">What the wait is about when the wait alone says so, or null (<see cref="WaitSubject"/>).</param>
internal sealed record RoomWaitRow(
    UtilizationCategory Category,
    bool StopsHelp,
    string Words,
    ExecutorStanding Standing,
    PostponeReason? Reason = null,
    WaitSubjectKind? Subject = null);

/// <summary>
/// The one table of what each <see cref="RoomWait"/> means: the utilization window, the engine's test of who can help,
/// a room's saved status, the words and the card's standing all read it. Each once had a switch of its own, so a new
/// wait was an edit in every one of them, and a switch it was left out of threw in play or fell through to a
/// neighbour's answer. Now a wait needs a row here and one in the shell's icons, and <c>EveryWait_HasARow</c> fails by
/// name without it.
/// <para>
/// It stands beside <see cref="RoomWait"/> and not among the projections, because a tick reads it: the category is
/// counted into the saved utilization, and who can help into what a room says.
/// </para>
/// <para>
/// It is about rooms only. A transport line and a passive source have <see cref="ExecutorStatus"/> and
/// <see cref="PostponeReason"/>, and share none of these waits.
/// </para>
/// </summary>
internal static class RoomWaitTable
{
    private static readonly IReadOnlyDictionary<RoomWait, RoomWaitRow> Rows = new Dictionary<RoomWait, RoomWaitRow>
    {
        [RoomWait.None] = new(UtilizationCategory.Working, false, "WORKING", ExecutorStanding.Working),

        // Not that it has no orders: a program can choose a job by itself, so a factory with none is as often one
        // whose program asks for nothing now.
        [RoomWait.NoOrders] = new(UtilizationCategory.Idle, false, "NOTHING TO DO", ExecutorStanding.Idle),
        [RoomWait.OrdersHeld] = new(
            UtilizationCategory.Held, false, "ORDERS HELD", ExecutorStanding.Held, PostponeReason.SafetyLock, WaitSubjectKind.Orders),
        [RoomWait.WaitingForDelivery] = new(
            UtilizationCategory.WaitingForDelivery, false, "WAITING FOR DELIVERY", ExecutorStanding.Waiting),
        [RoomWait.ChangingOver] = new(UtilizationCategory.SwitchingOver, false, "CHANGING OVER", ExecutorStanding.ChangingOver),
        [RoomWait.MissingMaterial] = new(
            UtilizationCategory.MissingMaterial, false, "WAITING FOR MATERIAL", ExecutorStanding.Waiting,
            PostponeReason.InsufficientInputMaterial),
        [RoomWait.StorageFull] = new(
            UtilizationCategory.StorageFull, false, "STORAGE FULL", ExecutorStanding.Blocked,
            PostponeReason.DestinationFull, WaitSubjectKind.Storage),
        [RoomWait.NoPower] = new(
            UtilizationCategory.Throttled, false, "NO POWER", ExecutorStanding.Throttled, PostponeReason.InsufficientEnergy),

        [RoomWait.NoCores] = new(
            UtilizationCategory.Throttled, false, "WAITING FOR MICRO-CORES", ExecutorStanding.Throttled, PostponeReason.ComputeDeferred),

        // Counted as waiting for delivery: its kit is in storage and comes once the room has made room, which is a
        // delivery on its way and not a storage at fault.
        [RoomWait.GoodsLeaving] = new(
            UtilizationCategory.WaitingForDelivery, false, "FINISHED GOODS ARE LEAVING", ExecutorStanding.Waiting),
        [RoomWait.NothingNeeded] = new(UtilizationCategory.Idle, false, "NOTHING NEEDED", ExecutorStanding.Idle),

        // Their time counts as idle, and their standing does not: a card that read idle showed a room only the player can
        // start again as one with nothing to do.
        [RoomWait.RecipeLocked] = new(UtilizationCategory.Idle, true, "ITS RECIPE IS NOT UNLOCKED YET", ExecutorStanding.ProgramStuck),
        [RoomWait.NoLoadRule] = new(UtilizationCategory.Idle, true, "NO RULE LOADS THIS JOB", ExecutorStanding.ProgramStuck),
        [RoomWait.SourceNotNamed] = new(UtilizationCategory.Idle, true, "NAME A SOURCE TO LOAD", ExecutorStanding.ProgramStuck),
        [RoomWait.NoOrderedWorkRule] = new(UtilizationCategory.Idle, false, "NO RULE TAKES QUEUED WORK", ExecutorStanding.ProgramStuck),
    };

    /// <summary>A wait's row. Throws for a wait with none: any answer made up here would be a cause nothing reported.</summary>
    public static RoomWaitRow Of(RoomWait wait) => Rows.TryGetValue(wait, out var row)
        ? row
        : throw new ArgumentOutOfRangeException(nameof(wait), wait, "A room wait with no row.");
}
