using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The hauls the room programs make (room programs spec, Decisions 3, 4 and 5): a call carries a kit
/// from storage into a room, a return carries what the room no longer needs home. A haul is an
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
    private void CutCalls(TaskId job)
    {
        foreach (var call in State.Tasks.All.ToList())
        {
            if (call.IsFinished
                || call.Purpose != HaulPurpose.Call
                || call.ForJob != job
                || call.Transfer is not { Quantity: { } quantity } transfer
                || call.LoadedQuantity >= quantity)
            {
                continue;
            }

            call.Replace(new TaskScript(call.Script.Conditions, transfer with { Quantity = call.LoadedQuantity }));
            var line = _linesById[call.ExecutorId];
            if (line.Current == call.Id)
            {
                line.Current = null;
            }

            if (call.MovedQuantity >= call.LoadedQuantity)
            {
                call.State = TaskState.Complete;
                call.CompletedAtTick = State.Clock.Tick;
                line.Queue.Remove(call.Id);
                State.Tasks.Forget(call.Id);
            }
        }
    }

    /// <summary>
    /// Where an order's goods are delivered when that is not storage, or null for a storage order
    /// (Decision 7): the hangar for a bot, else the order's destination when it is not the main hold.
    /// <see cref="Order.Delivered"/> counts what of the goal arrives there.
    /// </summary>
    private StorageId? DeliversTo(Order order)
    {
        if (_orders.HangarFor(order.Goal.Item) is { } hangar)
        {
            return hangar;
        }

        return order.Destination is { } destination && destination != State.Vessel.Hold ? destination : null;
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
