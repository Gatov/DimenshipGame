using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// Where an unbuilt slot's construction order has got to, in the schematic's and the inspector's own
/// words.
/// <para>
/// <see cref="Unplanned"/> and <see cref="Complete"/> bookend an order's life; <see cref="Queued"/>,
/// <see cref="ProducingUnit"/> and <see cref="InTransit"/> are progress inside it, in the order the
/// GDD's Build plan actually runs (a run, then a delivery); <see cref="Blocked"/> is not a stage in
/// that sequence but a report over it — see <see cref="ConstructionProgress"/>. <see cref="Waiting"/>
/// stands where <see cref="InTransit"/> would when the unit is made and none is in storage for the slot,
/// read in the order list's words; <see cref="Held"/>, like <see cref="Blocked"/>, is a report over the
/// sequence, the player's hold. Members are appended, never inserted.
/// </para>
/// </summary>
public enum ConstructionPhase
{
    Unplanned,
    Queued,
    ProducingUnit,
    InTransit,
    Blocked,
    Complete,

    /// <summary>
    /// Every job made, no delivery of the unit under way and none in storage for the slot: still going
    /// home from its room, taken by another order's delivery, or ejected (final fix wave, item 1). The
    /// order list words it with whether help is coming (<see cref="WaitText.Undelivered"/>), and the card
    /// shows those words.
    /// </summary>
    Waiting,

    /// <summary>
    /// The order is held by the player (ruling R33; final fix wave, item 2): read before its rooms, which
    /// let go of its work, and worded HELD as the order list words it. Without it the card read QUEUED or
    /// PRODUCING UNIT for an order the order list read HELD.
    /// </summary>
    Held,
}

/// <summary>
/// A pure projection of one slot's construction, over a snapshot and nothing else — no engine
/// call, no world reference kept, thrown away the moment the caller is done with it.
/// <para>
/// This exists so the schematic and the Operations detail read one answer rather than two. A phase
/// field on <c>ExecutorState</c> would make the kernel own interface vocabulary and would have to be
/// recomputed every tick for every slot whether or not anything is looking; a helper in
/// <c>Dimenship.Shell</c> cannot name an <see cref="OrderReading"/> at all, since that assembly does
/// not reference <c>Dimenship.Core</c> by construction.
/// </para>
/// <para>
/// <b>Attribution.</b> A slot names no order of its own: the newest order sending its goods to the
/// slot, by its assembly target or its destination, is the one building it, and a cancelled order
/// is followed by the one that replaced it (<see cref="FindOrder"/>).
/// </para>
/// <para>
/// <b>Blocked is reported over every other phase</b>, per the GDD's diagnostic rule that a serious
/// reading answers what is wrong before it answers how far along, and its cause is picked with
/// <see cref="PostponeReasons.RootCause"/>, so the schematic and the Operations detail cannot name two
/// reasons for one stall (<see cref="ForOrder"/>).
/// </para>
/// <para>
/// It read the old committed plans the same way, by their destination and their tasks' last
/// postponements, until the plans went (room programs plan, Task 12).
/// </para>
/// </summary>
public sealed record ConstructionProgress(ConstructionPhase Phase, PostponeReason? BlockedReason, OrderId? Order)
{
    /// <summary>
    /// Projects one slot's construction phase from a snapshot. Pure: calling it twice on the same
    /// snapshot and slot always answers the same way, and nothing about the snapshot or the world
    /// it came from is touched.
    /// </summary>
    public static ConstructionProgress For(WorldSnapshot snapshot, ExecutorId slot)
    {
        ExecutorState? executor = null;
        foreach (var candidate in snapshot.Executors)
        {
            if (candidate.Id == slot)
            {
                executor = candidate;
                break;
            }
        }

        if (executor is null)
        {
            throw new KeyNotFoundException($"No executor '{slot}' in this snapshot.");
        }

        if (FindOrder(snapshot, executor) is { } order)
        {
            return ForOrder(snapshot, executor, order);
        }

        return new ConstructionProgress(executor.Built ? ConstructionPhase.Complete : ConstructionPhase.Unplanned, null, null);
    }

    /// <summary>
    /// The order still building an unbuilt slot, or null: null too for a built slot, for one whose newest
    /// order was cancelled (<see cref="For"/> reads it unplanned and names no order, so the slot offers
    /// BUILD again), and for one whose order finished without commissioning it. <see cref="For"/> names a
    /// finished order as the slot's, which is right for reading a phase (complete) and wrong for choosing
    /// where a control sends the player, so a control navigates by this and never by <see cref="For"/>.
    /// </summary>
    public static OrderId? ActiveOrder(WorldSnapshot snapshot, ExecutorId slot) =>
        For(snapshot, slot) is { Phase: not ConstructionPhase.Complete, Order: { } id }
        && snapshot.Orders.FirstOrDefault(o => o.Id == id) is { State: OrderState.Active }
            ? id
            : null;

    /// <summary>
    /// One slot's order read as a phase (room programs spec, Decisions 4 and 7): complete once the slot
    /// is built or the order has delivered; unplanned once it was cancelled, which builds nothing; held while
    /// the player holds it, before anything its rooms are doing (ruling R33); queued until a job is begun (a
    /// run made, a kit called for one of its jobs, a batch called for one, or a room working on one), and
    /// not queued again while it stays begun (ruling R32: a kit landing mid-changeover keeps it begun).
    /// The phase is not a ladder that only climbs: a hold reads held from the command, a released order
    /// whose rooms let go of its batches and made no run reads queued again until a room calls for it, and
    /// a unit in transit that another delivery takes or the player ejects reads waiting.
    /// Blocked while a room on one of its jobs is stopped by something the player
    /// must answer (material nobody is making, a full storage, no power), named by the postpone reason
    /// closest to it; producing while its jobs are under way; and once every job is made, in transit
    /// while the unit is moving to the slot (<see cref="OrderReading.Delivering"/>, the order list's
    /// DELIVERING), and waiting while none is in storage for it, as the order list's WAITING: NONE IN
    /// STORAGE (final fix wave, item 1: it read in transit for ever when another delivery had taken the
    /// unit or the player had ejected it).
    /// </summary>
    private static ConstructionProgress ForOrder(WorldSnapshot snapshot, ExecutorState slot, OrderReading order)
    {
        ConstructionProgress Read(ConstructionPhase phase, PostponeReason? reason = null) =>
            new(phase, reason, order.Id);

        if (slot.Built || order.State == OrderState.Complete)
        {
            return Read(ConstructionPhase.Complete);
        }

        if (order.State == OrderState.Cancelled)
        {
            return new ConstructionProgress(ConstructionPhase.Unplanned, null, null);
        }

        if (order.Held)
        {
            return Read(ConstructionPhase.Held);
        }

        var working = snapshot.Executors
            .Where(e => e.Room?.Job is { } job && order.Jobs.Any(j => j.Id == job && j.Made < j.Runs))
            .ToList();
        var rooms = working.Select(e => e.Room!).ToList();
        var blocked = rooms.Select(r => r switch
            {
                { Wait: RoomWait.MissingMaterial, SomebodyIsMakingIt: false } => PostponeReason.InsufficientInputMaterial,
                { Wait: RoomWait.StorageFull } => PostponeReason.DestinationFull,
                { Wait: RoomWait.NoPower } => PostponeReason.InsufficientEnergy,
                _ => (PostponeReason?)null,
            })
            .Where(r => r is not null)
            .Select(r => r!.Value)
            .ToList();
        if (blocked.Count > 0)
        {
            return Read(ConstructionPhase.Blocked, PostponeReasons.RootCause(blocked));
        }

        if (order.Jobs.All(j => j.Made >= j.Runs))
        {
            return Read(order.Delivering ? ConstructionPhase.InTransit : ConstructionPhase.Waiting);
        }

        // Begun (ruling R32): a run made, a room working or without power on a job, a kit called and on its
        // way, or a batch called whose kits have landed in a room still changing over, which once read
        // QUEUED again after PRODUCING (fix round 2, item 2). A released order whose rooms let go of its
        // batches while it was held, with no run made, is not begun until a room calls for it again.
        var begun = order.Jobs.Any(j => j.Made > 0)
            || working.Any(e => e.Room!.Wait is RoomWait.None or RoomWait.NoPower || e.Room.Kits > 0 || Called(snapshot, e, order));
        return Read(begun ? ConstructionPhase.ProducingUnit : ConstructionPhase.Queued);
    }

    /// <summary>
    /// Whether a room has called a kit for one of this order's jobs: a call of the order into its room
    /// still under way. A room given a job reads from the command that gave it one as the call will
    /// leave it (Task 12, D; fix round 1, item 1), waiting for its kit or changing over, the tick before
    /// it calls, so its wait alone does not say the work has begun; and another order's call into the
    /// same room, cut short and still carrying its cargo there, is not this slot's work (item 5).
    /// </summary>
    private static bool Called(WorldSnapshot snapshot, ExecutorState room, OrderReading order) =>
        snapshot.Tasks.Any(t => t.Purpose == HaulPurpose.Call && t.State != TaskState.Complete && t.ForOrder == order.Id
            && t.Action is Transfer { } transfer && transfer.To == room.LocalStorage);

    /// <summary>
    /// The newest order sending its goods to the slot, by assembly target or by destination, less one
    /// for the preparation material, which prepares the space and builds nothing: read as the slot's
    /// construction, a finished one would leave a space just made ready attributed to an order with
    /// nothing to build, and BUILD would never be offered. Newest is the highest id: a cancelled order
    /// is followed by the one that replaced it.
    /// </summary>
    private static OrderReading? FindOrder(WorldSnapshot snapshot, ExecutorState slot)
    {
        OrderReading? found = null;
        foreach (var order in snapshot.Orders)
        {
            if ((order.AssemblyTarget == slot.Id || order.Destination == slot.LocalStorage)
                && order.Goal.Item != snapshot.PreparationMaterial
                && (found is null || order.Id.Value > found.Id.Value))
            {
                found = order;
            }
        }

        return found;
    }
}
