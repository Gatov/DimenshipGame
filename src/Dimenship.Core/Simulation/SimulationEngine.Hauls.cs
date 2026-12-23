using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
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
            Script = new TaskScript(new Transfer(amount.Item, amount.Quantity, from, to)),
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

            haul.Replace(new TaskScript(transfer with { Quantity = haul.LoadedQuantity }));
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
    /// (Decision 7), as <see cref="DeliveryToSend"/> decided it: goods for a slot leave storage as they
    /// become free and as they fit, in rank order, so the higher-ranked order is sent the last bulkhead. At most one haul a tick: what is free in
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
    private void Deliver(Order order, Sending sending)
    {
        if (sending.Quantity > 0)
        {
            Haul(sending.Line!, HaulPurpose.Delivery, new ItemAmount(order.Goal.Item, sending.Quantity), State.Vessel.Hold, sending.To, null, order.Id);
        }
    }

    /// <summary>
    /// One order's delivery in a call: the free stock left for it (<paramref name="Free"/>), what it would send now, and
    /// where and by which line. <paramref name="Quantity"/> is 0 when nothing can leave, and always while no built line
    /// (<paramref name="Line"/>) goes there.
    /// </summary>
    private readonly record struct Sending(long Free, long Quantity, StorageId To, TransportInstance? Line);

    /// <summary>
    /// What <see cref="Deliver"/> sends for an order, changing nothing, or null for one that sends nothing itself: a held
    /// order, a bot's, a storage order. The quantity is the least of what it still has to send, the free stock and the
    /// room at its destination, both beside what <paramref name="tally"/> says goes before it.
    /// </summary>
    private Sending? DeliveryToSend(Order order, CallTally tally)
    {
        if (order.Held || _orders.HangarFor(order.Goal.Item) is not null || DeliversTo(order) is not { } destination)
        {
            return null;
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

        var line = HaulLine(State.Vessel.Hold, destination);
        var free = _orders.Free(item) - tally.Spoken.GetValueOrDefault(item);
        var send = Math.Min(toSend, Math.Min(free, _storage.RoomToSend(destination, item, tally.BoundFor(destination))));
        return new Sending(free, line is null ? 0 : Math.Max(0, send), destination, line);
    }

    /// <summary>
    /// What each order sending goods to a slot reads once its jobs are made and its goal has not all
    /// arrived (final fix wave, item 1), keyed by order, for the snapshot (<see cref="OrderReading.Delivering"/>,
    /// <see cref="OrderReading.HelpComing"/>). Delivering is a delivery of it unfinished, or free stock of
    /// its goods standing in the hold for it by the call's own order (<see cref="DecideCall"/>: what is
    /// free once the rooms and deliveries ranked before it have taken theirs), which its next delivery
    /// sends. Otherwise its goods are not in storage for it, and help coming is the rooms' own predicate
    /// (<see cref="SomebodyMakes"/>), with no room passed over.
    /// <para>
    /// The order list read DELIVERING, and the slot IN TRANSIT, for every such order, so two slot orders
    /// planned on one stock, a higher delivery taking it, or the goods ejected left one reading DELIVERING
    /// for ever while <see cref="Deliver"/> quietly sent nothing. The kernel answers and the projection only
    /// words it, so the words cannot work out a second answer. A reading only: nothing is repaired, and
    /// the order still waits. A held order is passed over (it reads HELD), and so is a bot's, which goes to
    /// its hangar as its room's return and never waits in storage. Computed when a snapshot is built, from
    /// the state alone, so it is never saved and reads the same after a tick and after a command.
    /// </para>
    /// </summary>
    private IReadOnlyDictionary<OrderId, (bool Delivering, bool HelpComing)> DeliveryReadings()
    {
        var readings = new Dictionary<OrderId, (bool, bool)>();
        List<Order>? unsent = null;
        foreach (var order in State.Orders.Ranked)
        {
            if (!AwaitsDelivery(order))
            {
                continue;
            }

            if (State.Tasks.All.Any(t => !t.IsFinished && t.Purpose == HaulPurpose.Delivery && t.ForOrder == order.Id))
            {
                readings[order.Id] = (true, false);
                continue;
            }

            (unsent ??= new List<Order>()).Add(order);
        }

        if (unsent is null)
        {
            return readings;
        }

        var forIt = new Dictionary<OrderId, long>();
        DecideCall(RoomList.Of(State), room: null, (order, sending) => forIt[order.Id] = sending.Free);

        foreach (var order in unsent)
        {
            var inStorage = forIt.GetValueOrDefault(order.Id) > 0;
            readings[order.Id] = (inStorage, !inStorage && SomebodyMakes(null, order.Goal.Item));
        }

        return readings;
    }

    /// <summary>
    /// An order not held whose goods go to a slot, not a hangar, with every job's runs made and its goal
    /// not all arrived: the orders <see cref="DeliveryReadings"/> reads.
    /// </summary>
    private bool AwaitsDelivery(Order order)
    {
        if (order.Held || order.Delivered >= order.Goal.Quantity
            || _orders.HangarFor(order.Goal.Item) is not null || DeliversTo(order) is null)
        {
            return false;
        }

        foreach (var id in order.Jobs)
        {
            if (State.Tasks.Task(id) is { } job && job.CompletedRuns < (job.Produce.Runs ?? 0))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Unloads a Launch Pad's hold (<see cref="Simulation.UnloadPad"/>; Decision 7, the player's
    /// press): one <see cref="HaulPurpose.Unload"/> haul per item in it, the whole of what is there, on
    /// the fastest built line home to storage. Each loads only what storage can take
    /// (<see cref="CanLoad"/>), so a full storage makes it wait at the pad, reading
    /// <see cref="PostponeReason.DestinationFull"/>, and nothing is lost; ejecting resumes it.
    /// <para>
    /// A second press while one is unloading is refused: what a press sends home is what the hold
    /// held when it was pressed, and a second press would send the same goods twice. Every check runs
    /// before the first haul is made, so a refusal changes nothing.
    /// </para>
    /// </summary>
    internal void UnloadPad(ExecutorId pad)
    {
        if (!_facilitiesById.TryGetValue(pad, out var facility))
        {
            throw new ArgumentException($"No facility '{pad}' aboard.");
        }

        if (WhyNotUnload(facility) is { } refusal)
        {
            throw new ArgumentException(refusal);
        }

        Unload(facility);
        Snapshot = AfterCommand();
    }

    /// <summary>
    /// Why a pad cannot be unloaded now, or null when it can. The player's press is refused in these words and a
    /// pad's program acts only on null, so a rule can never do what the press could not.
    /// </summary>
    private string? WhyNotUnload(FacilityInstance pad)
    {
        var name = WorldState.NameOf(Catalog, pad);
        if (Archetype(pad).Type != FacilityType.MissionDock)
        {
            return $"'{name}' is not a launch pad.";
        }

        if (!pad.Built)
        {
            return $"'{name}' is not built yet.";
        }

        if (State.Tasks.All.Any(t => !t.IsFinished && t.Purpose == HaulPurpose.Unload && t.Transfer.From == pad.LocalStorage))
        {
            return $"'{name}' is being unloaded already.";
        }

        return CargoOf(pad).Count == 0 ? $"'{name}' has nothing in its hold to unload."
            : HaulLine(pad.LocalStorage, State.Vessel.Hold) is null ? $"'{name}' has no built line home to storage."
            : null;
    }

    private List<ItemAmount> CargoOf(FacilityInstance pad) =>
        State.Vessel.Storages.First(s => s.Id == pad.LocalStorage).Stock
            .Select(s => new ItemAmount(s.Item, _storage.Free(pad.LocalStorage, s.Item)))
            .Where(a => a.Quantity > 0)
            .ToList();

    private void Unload(FacilityInstance pad)
    {
        var line = HaulLine(pad.LocalStorage, State.Vessel.Hold)!;
        foreach (var stored in CargoOf(pad))
        {
            Haul(line, HaulPurpose.Unload, stored, pad.LocalStorage, State.Vessel.Hold, null, null);
        }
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
}
