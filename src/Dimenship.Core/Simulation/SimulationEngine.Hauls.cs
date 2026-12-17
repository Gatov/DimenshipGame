using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The hauls the room programs make (room programs spec, Decisions 3, 4, 5 and 7): a call carries a kit
/// from storage into a room, a return carries what the room no longer needs home, a delivery carries an
/// order's goods from storage to the slot it is for, and an unload empties a pad's hold into storage at
/// the player's press. A haul is an
/// ordinary transfer on an ordinary line, so the belt, its booking and its unloading are the ones every
/// transfer has; what differs is said here once, and the line's own code asks <see cref="TaskInstance.Purpose"/>
/// at the few places it must.
/// <para>
/// <b>A haul is quiet and short-lived.</b> It writes no event, because a room calling a kit every few
/// ticks would bury the log and the room's own reading already says what it is doing; and it is
/// forgotten from the task registry the moment its last unit lands, never put in the retired window,
/// because a busy afternoon of hauls would push the jobs and transfers a player is reading out of it.
/// </para>
/// </summary>
public sealed partial class SimulationEngine
{
    /// <summary>
    /// The fastest built line from <paramref name="from"/> to <paramref name="to"/>, and the first
    /// declared of equals (Decision 3), or null when no built line joins them. The player no longer
    /// chooses lines.
    /// </summary>
    private TransportInstance? HaulLine(StorageId from, StorageId to)
    {
        TransportInstance? fastest = null;
        foreach (var line in State.Vessel.Transports)
        {
            if (line.Built && line.From == from && line.To == to
                && (fastest is null || Throughput(line) > Throughput(fastest)))
            {
                fastest = line;
            }
        }

        return fastest;
    }

    /// <summary>
    /// Makes one haul and queues it on its line, after every haul already there: kits travel one after
    /// another, in the order they were called, so the first run starts once the first kit is in.
    /// </summary>
    private void Haul(
        TransportInstance line, HaulPurpose purpose, ItemAmount amount, StorageId from, StorageId to,
        TaskId? job, OrderId? order)
    {
        var task = new TaskInstance
        {
            Id = State.Tasks.Mint(),
            Script = new TaskScript(Array.Empty<Condition>(), new Transfer(amount.Item, amount.Quantity, from, to)),
            ExecutorId = line.Id,
            EnqueuedAtTick = State.Clock.Tick,
            Purpose = purpose,
            ForJob = job,
            ForOrder = order,
        };

        State.Tasks.Add(task);
        line.Queue.Add(task.Id);
    }

    /// <summary>
    /// Cuts every unfinished call for a job to what it has loaded (Decision 9's hold and cancel): what
    /// is aboard still arrives, because cargo on a belt always does, and what is still in storage is no
    /// longer called. Set-aside stock is derived from the unloaded part of the calls
    /// (<see cref="StorageMath.SetAside"/>), so the cut frees it at once and nothing else needs undoing.
    /// <para>
    /// A call left with nothing on its way, because nothing was loaded or everything loaded has already
    /// landed, is finished and forgotten now, as a haul is on its last landing: no unload will come to
    /// finish it, and a call kept unfinished would name its order and keep its room's batch alive for
    /// ever. A line lets go of a call the cut leaves entirely aboard, as it does of any call fully
    /// loaded, so the belt is never parked on it.
    /// </para>
    /// </summary>
    private void CutCalls(TaskId job) =>
        CutHauls(haul => haul.Purpose == HaulPurpose.Call && haul.ForJob == job);

    /// <summary>
    /// Cuts every unfinished delivery of an order to what it has loaded, as <see cref="CutCalls"/> cuts
    /// a job's calls, for the same hold and cancel: what is aboard arrives and counts toward the order
    /// and the slot, and what is still in storage is set aside no longer.
    /// </summary>
    private void CutDeliveries(OrderId order) =>
        CutHauls(haul => haul.Purpose == HaulPurpose.Delivery && haul.ForOrder == order);

    /// <summary>
    /// Cuts each unfinished haul <paramref name="cut"/> picks, and not yet entirely loaded, to what it
    /// has loaded; one left with nothing on its way is finished and forgotten at once (see
    /// <see cref="CutCalls"/>).
    /// </summary>
    private void CutHauls(Func<TaskInstance, bool> cut)
    {
        foreach (var haul in State.Tasks.All.ToList())
        {
            if (haul.IsFinished
                || !cut(haul)
                || haul.Transfer is not { Quantity: { } quantity } transfer
                || haul.LoadedQuantity >= quantity)
            {
                continue;
            }

            haul.Replace(new TaskScript(haul.Script.Conditions, transfer with { Quantity = haul.LoadedQuantity }));
            var line = _linesById[haul.ExecutorId];
            if (line.Current == haul.Id)
            {
                line.Current = null;
            }

            if (haul.MovedQuantity >= haul.LoadedQuantity)
            {
                haul.State = TaskState.Complete;
                haul.CompletedAtTick = State.Clock.Tick;
                line.Queue.Remove(haul.Id);
                State.Tasks.Forget(haul.Id);
            }
        }
    }

    /// <summary>
    /// Where an order's goods are delivered when that is not storage, or null for a storage order
    /// (Decision 7): the hangar for a bot, else the order's destination, or its slot's buffer, when it
    /// is not the main hold (<see cref="StorageMath.DestinationOf"/>). <see cref="Order.Delivered"/>
    /// counts what of the goal arrives there.
    /// </summary>
    private StorageId? DeliversTo(Order order)
    {
        if (_orders.HangarFor(order.Goal.Item) is { } hangar)
        {
            return hangar;
        }

        return _storage.DestinationOf(order) is { } destination && destination != State.Vessel.Hold ? destination : null;
    }

    /// <summary>
    /// An order's delivery, the last part of its turn in the call phase, after its rooms have called
    /// (Decision 7): goods for a slot leave storage as they become free and as they fit, in rank order,
    /// so the higher-ranked order is sent the last bulkhead. At most one haul a tick: what is free in
    /// storage (a call or another delivery has not set it aside), up to what the order has still to
    /// send, and up to what the destination will take beside everything already on its way there
    /// (<see cref="StorageMath.RoomToSend"/>), on the fastest built line. What it carries is set aside
    /// at once, as a call's is.
    /// <para>
    /// A held order sends nothing. A bot's order sends nothing either: a bot goes from its factory to
    /// the hangar as the room's return. A delivery that cannot leave, for want of room or of a built
    /// line, simply waits, and is tried again next tick; the goods stay in storage, where any room may
    /// still call them, because no order owns stock (Decision 6).
    /// </para>
    /// </summary>
    private void Deliver(Order order)
    {
        if (order.Held || _orders.HangarFor(order.Goal.Item) is not null || DeliversTo(order) is not { } to)
        {
            return;
        }

        var item = order.Goal.Item;
        var toSend = order.Goal.Quantity - order.Delivered;
        foreach (var task in State.Tasks.All)
        {
            if (!task.IsFinished
                && task.Purpose == HaulPurpose.Delivery
                && task.ForOrder == order.Id
                && task.Transfer.Quantity is { } quantity)
            {
                toSend -= Math.Max(0, quantity - task.MovedQuantity);
            }
        }

        var hold = State.Vessel.Hold;
        var send = Math.Min(toSend, Math.Min(_orders.Free(item), _storage.RoomToSend(to, item)));
        if (send > 0 && HaulLine(hold, to) is { } line)
        {
            Haul(line, HaulPurpose.Delivery, new ItemAmount(item, send), hold, to, null, order.Id);
        }
    }

    /// <summary>
    /// Unloads a Launch Pad's hold (<see cref="Simulation.UnloadPad"/>; Decision 7, the player's
    /// press): one <see cref="HaulPurpose.Unload"/> haul per item in it, the whole of what is there, on
    /// the fastest built line home to storage. Each loads only what storage can take
    /// (<see cref="CanLoadHaul"/>), so a full storage makes it wait at the pad, reading
    /// <see cref="PostponeReason.DestinationFull"/>, and nothing is lost; ejecting resumes it.
    /// <para>
    /// A second press while one is unloading is refused: what a press sends home is what the hold
    /// held when it was pressed, and a second press would send the same goods twice. Every check runs
    /// before the first haul is made, so a refusal changes nothing.
    /// </para>
    /// </summary>
    public void UnloadPad(ExecutorId pad)
    {
        if (!_facilitiesById.TryGetValue(pad, out var facility))
        {
            throw new ArgumentException($"No facility '{pad}' aboard.");
        }

        var name = WorldState.NameOf(Catalog, facility);
        if (Archetype(facility).Type != FacilityType.MissionDock)
        {
            throw new ArgumentException($"'{name}' is not a launch pad.");
        }

        if (!facility.Built)
        {
            throw new ArgumentException($"'{name}' is not built yet.");
        }

        var padHold = facility.LocalStorage;
        foreach (var task in State.Tasks.All)
        {
            if (!task.IsFinished && task.Purpose == HaulPurpose.Unload && task.Transfer.From == padHold)
            {
                throw new ArgumentException($"'{name}' is being unloaded already.");
            }
        }

        var cargo = State.Vessel.Storages.First(s => s.Id == padHold).Stock
            .Select(s => new ItemAmount(s.Item, _storage.Free(padHold, s.Item)))
            .Where(a => a.Quantity > 0)
            .ToList();
        if (cargo.Count == 0)
        {
            throw new ArgumentException($"'{name}' has nothing in its hold to unload.");
        }

        var hold = State.Vessel.Hold;
        var line = HaulLine(padHold, hold)
            ?? throw new ArgumentException($"'{name}' has no built line home to storage.");

        foreach (var stored in cargo)
        {
            Haul(line, HaulPurpose.Unload, stored, padHold, hold, null, null);
        }

        Snapshot = BuildSnapshot();
    }

    /// <summary>
    /// Credits cargo landed for a haul, and finishes it when the last unit is in: no event, and forgotten
    /// from the registry at once rather than retired (see the type's remarks). Cargo of an order's goal
    /// landing where the order sends it counts toward <see cref="Order.Delivered"/>.
    /// </summary>
    private void CreditHaul(TransportInstance hauler, TaskInstance task, long quantity)
    {
        task.MovedQuantity += quantity;

        if (task.ForOrder is { } id && State.Orders.Find(id) is { } order
            && task.Transfer.Item == order.Goal.Item && DeliversTo(order) == task.Transfer.To)
        {
            order.Delivered += quantity;
        }

        if (task.Transfer.Quantity is not { } target || task.MovedQuantity < target)
        {
            return;
        }

        task.State = TaskState.Complete;
        task.CompletedAtTick = State.Clock.Tick;
        if (hauler.Current == task.Id)
        {
            hauler.Current = null;
        }

        hauler.Queue.Remove(task.Id);
        State.Tasks.Forget(task.Id);
    }

    /// <summary>
    /// How much a haul may load now: the least of the line's throughput, what it still asks for, what
    /// is at its source, and what its destination will take with every cargo aboard counted
    /// (<see cref="StorageMath.RoomForHaul"/>). The room budget is not asked: a room's call already
    /// fitted the kit, and nothing else books room in the room programs (Decision 5).
    /// <para>
    /// The source is read as it stands, set-aside stock included, because the stock set aside is this
    /// haul's own; a call is only ever made when storage's free stock covers it, so a haul never loads
    /// another's.
    /// </para>
    /// </summary>
    private bool CanLoadHaul(TransportInstance hauler, TaskInstance task, out long quantity, out PostponeReason reason)
    {
        var transfer = task.Transfer;
        var outstanding = (transfer.Quantity ?? 0) - task.LoadedQuantity;
        quantity = Math.Min(Math.Min(Throughput(hauler), outstanding), Available(transfer.From, transfer.Item));
        if (quantity <= 0)
        {
            quantity = 0;
            reason = PostponeReason.InsufficientSourceMaterial;
            return false;
        }

        quantity = Math.Min(quantity, _storage.RoomForHaul(transfer.To, transfer.Item));
        if (quantity > 0)
        {
            reason = PostponeReason.SafetyLock;
            return true;
        }

        reason = PostponeReason.DestinationFull;
        return false;
    }
}
