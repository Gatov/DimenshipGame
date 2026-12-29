using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

public sealed partial class SimulationEngine
{
    /// <summary>
    /// One tick of one line: unload the head, advance the belt, load the tail.
    /// <para>
    /// The order is the determinism contract. Unloading first is what lets cargo reaching the
    /// destination this tick be there for the production phase that follows; advancing before
    /// loading is what makes a slot loaded now sit <c>LengthTicks</c> away from being deliverable
    /// rather than one short of it.
    /// </para>
    /// <para>
    /// A line loads only what will land at the far end (<c>docs/superpowers/specs/2026-12-16-co-input-room-design.md</c>,
    /// Decision 1), so a loaded head always lands and the freeze below is a defensive path that
    /// play does not reach.
    /// </para>
    /// </summary>
    private void StepHauler(TransportInstance hauler)
    {
        hauler.BlockReason = null;

        if (!Unload(hauler))
        {
            // The head could not be emptied, so nothing behind it moves either: a belt is rigid,
            // not an accumulator. The line keeps exactly the fill it had and takes nothing on,
            // however little that fill is. The other direction of a two-way link is a different
            // line with a different belt and is untouched by this. Unreachable in play since lines
            // book room at loading; kept so cargo written onto a belt by hand, or a rule that one
            // day books wrongly, stops the line visibly rather than losing material.
            return;
        }

        Advance(hauler);
        Load(hauler);
    }

    /// <summary>
    /// Empties the head slot into the destination, as far as it fits, and reports whether the belt
    /// may move. Anything left on the head freezes the line for this tick, which play does not
    /// reach: the cargo booked its room when it was loaded (co-input spec Decision 1).
    /// <para>
    /// The head lands against the destination's physical room alone
    /// (<see cref="StorageMath.MostThatLands"/>: stock only, no cargo aboard, no reservation),
    /// because landing <i>is</i> the booking. Measured against its own booking, or against a floor
    /// that appeared after it was loaded (a run queued there since), it would be refused the room
    /// it holds, and the belt would freeze in front of whatever is queued behind it. It once
    /// unloaded against a free volume less one run's output per facility, and that is exactly how
    /// the co-input deadlock froze Factory Alpha's feed.
    /// </para>
    /// </summary>
    private bool Unload(TransportInstance hauler)
    {
        if (hauler.Belt[0] is not { } head)
        {
            return true;
        }

        var quantity = Math.Min(head.Quantity, _storage.MostThatLands(hauler.To, head.Item));
        if (quantity > 0)
        {
            _storage.Deposit(hauler.To, head.Item, quantity);
            head.Quantity -= quantity;
            hauler.DeliveredLastTick += quantity;
            Credit(hauler, head.Task, quantity);
        }

        if (head.Quantity > 0)
        {
            Freeze(hauler);
            return false;
        }

        hauler.Belt[0] = null;
        return true;
    }

    /// <summary>
    /// Credits a delivery to the transfer that loaded it, and finishes that transfer when the last
    /// of it has arrived. The task is found by id rather than taken from the line's current task,
    /// because by the time cargo lands the line has usually moved on to the next haul.
    /// <para>
    /// A haul the kernel made counts toward <see cref="Order.Delivered"/> where it lands an order's goods where the order sends
    /// them, and it finishes without an event, forgotten at once rather than retired (see the type's remarks on hauls).
    /// </para>
    /// </summary>
    private void Credit(TransportInstance hauler, TaskId id, long quantity)
    {
        if (State.Tasks.Task(id) is not { } task)
        {
            return;
        }

        task.MovedQuantity += quantity;

        var isHaul = task.Purpose != HaulPurpose.None;
        if (isHaul && task.ForOrder is { } served && State.Orders.Find(served) is { } order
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
        if (isHaul)
        {
            State.Tasks.Forget(task.Id);
            return;
        }

        task.RecordAttempt(State.Clock.Tick, TaskAttemptOutcome.Completed, null);
        Emit(EventCategory.Logistics, EventCode.TransferCompleted, hauler.Id.Value,
            new Dictionary<string, long>
            {
                ["task"] = task.Id.Value,
                ["moved"] = task.MovedQuantity,
            });
        State.Tasks.Retire(task.Id);
    }

    /// <summary>
    /// Reports the whole line blocked on its destination. Every transfer still waiting to be
    /// picked up is postponed for the same reason, because under a frozen belt that is the truth:
    /// none of them can be loaded, whatever their own source looks like.
    /// <para>
    /// Defensive since lines book room at loading (co-input spec Decisions 1 and 7): a head that
    /// booked its room always lands, so play never freezes a belt, and the shell's BLOCKED edge
    /// stays wired for the case that would mean a booking rule had broken. A jam now shows as a
    /// full buffer and a transfer row reading <see cref="PostponeReason.DestinationFull"/> at its
    /// source.
    /// </para>
    /// </summary>
    private void Freeze(TransportInstance hauler)
    {
        // The one place a line reports itself blocked, and the only place its BlockReason is set.
        // A belt can be frozen with nothing left in the queue to postpone, and the line is blocked
        // all the same: the cargo stuck on the head is the fault, not the queue behind it.
        hauler.BlockReason = PostponeReason.DestinationFull;

        var pending = 0;
        foreach (var task in Queued(hauler))
        {
            if (!Loadable(task))
            {
                continue;
            }

            pending++;
            Postpone(hauler, task, PostponeReason.DestinationFull);
        }

        if (pending > 0 && hauler.Status != ExecutorStatus.AllQueuedTasksBlocked)
        {
            Emit(EventCategory.Logistics, EventCode.AllTasksBlocked, hauler.Id.Value,
                new Dictionary<string, long> { ["queued"] = pending });
        }

        hauler.Status = ExecutorStatus.AllQueuedTasksBlocked;
    }

    /// <summary>
    /// Moves the belt one slot toward the destination. The head is empty by the time this runs, so
    /// nothing is advanced over, and the tail is freed for this tick's intake.
    /// </summary>
    private static void Advance(TransportInstance hauler)
    {
        hauler.Belt.RemoveAt(0);
        hauler.Belt.Add(null);
    }

    /// <summary>
    /// Picks up for at most one transfer, into the tail slot: the transfer in hand first, then queue
    /// order, the first that can load (<see cref="WhyNotLoad"/>). A transfer whose destination has no room
    /// for any of it now is passed over to the next, and says so on its own row; when none can load,
    /// each records why and the line loads nothing at all. There is no fallback load: the co-input
    /// prototype measured that loading the usual pick anyway recreates the frozen head.
    /// <para>
    /// Priority tiers chose among transfers here until the old plans went (room programs plan,
    /// Task 12). Every haul the kernel makes now joins the back of its line's queue, so queue order
    /// is the order hauls were made in, which is the rank order the call phase made them in.
    /// </para>
    /// </summary>
    private void Load(TransportInstance hauler)
    {
        // Transfers passed over because their destination had no room: each says so on its own row
        // (co-input spec Decision 1), or a jam would read as a transfer that is simply queued.
        var noRoom = new List<TaskInstance>();

        // Continue the transfer already in hand before looking at anything else, for the same reason
        // a facility prefers its loaded configuration: finishing beats starting.
        var loaded = CurrentOf(hauler) is { } current && Loadable(current) && TryLoad(hauler, current, noRoom);
        if (!loaded)
        {
            foreach (var task in Queued(hauler))
            {
                if (Loadable(task) && TryLoad(hauler, task, noRoom))
                {
                    loaded = true;
                    break;
                }
            }
        }

        if (loaded)
        {
            foreach (var passed in noRoom)
            {
                Postpone(hauler, passed, PostponeReason.DestinationFull);
            }

            return;
        }

        var pending = 0;
        foreach (var task in Queued(hauler))
        {
            // A transfer entirely on the belt is neither finished nor blocked — it is travelling.
            // Postponing it would report a stall that is not happening.
            if (!Loadable(task))
            {
                continue;
            }

            // Each was tried above, and one not refused for want of room had nothing at its source.
            pending++;
            Postpone(hauler, task, noRoom.Contains(task) ? PostponeReason.DestinationFull : PostponeReason.InsufficientSourceMaterial);
        }

        // Whether there was anything to pick up or not, a line still holding cargo is working: it
        // is carrying what it has toward a destination that is taking it. Only an empty belt is a
        // line doing nothing.
        if (hauler.CargoQuantity > 0)
        {
            hauler.Status = ExecutorStatus.RunningTask;
            return;
        }

        hauler.Current = null;

        // Queued work that could not be picked up is not this line being blocked. Blocked means
        // cargo aboard that the destination will not take; this belt is empty, so the line is
        // stopping nothing and has nothing stuck on it. Reporting a fault here would light up
        // every line downstream of an empty storage — a shortage the storage itself already
        // reports, and one the line has no part in.
        hauler.Status = pending > 0
            ? ExecutorStatus.NothingToCarry
            : ExecutorStatus.NoTasksQueued;
    }

    /// <summary>A transfer still to load: not finished, and not yet entirely aboard.</summary>
    private static bool Loadable(TaskInstance task) => !task.IsFinished && !FullyLoaded(task);

    /// <summary>True when every unit a transfer asked for is on the belt or past it.</summary>
    private static bool FullyLoaded(TaskInstance task) =>
        task.Transfer.Quantity is { } target && task.LoadedQuantity >= target;

    /// <summary>
    /// Why a transfer can load nothing now, or null when it can. <paramref name="quantity"/> is then how
    /// much: the least of the line's throughput, what it still asks for
    /// (everything, for a standing haul), what it may take at its source, and what its destination
    /// will take with every cargo aboard counted, less the room held back for expeditions away
    /// (<see cref="StorageMath.RoomForHaul"/>). A line loads only what will land, so a loaded head
    /// always lands (co-input spec Decision 1).
    /// <para>
    /// What a transfer may take at its source: a kernel haul takes what is there, set-aside stock
    /// included, because the stock set aside is its own, and a call or a delivery is only made when
    /// storage's free stock covers it. A standing haul the scenario seeded takes free stock only
    /// (<see cref="StorageMath.Free"/>), so it can never load what a room has called. The room budget
    /// and the claims were asked here until the old plans went (room programs plan, Task 12).
    /// </para>
    /// <para>
    /// The source is asked first (co-input plan, Calls 10). A transfer with nothing at its source
    /// reports the source; it reads <see cref="PostponeReason.DestinationFull"/> only when its
    /// material is there and the destination will take none of it. A material wait belongs upstream,
    /// and naming the destination over it would send the player to the wrong end of the route.
    /// </para>
    /// </summary>
    private PostponeReason? WhyNotLoad(TransportInstance hauler, TaskInstance task, out long quantity)
    {
        var transfer = task.Transfer;
        var outstanding = transfer.Quantity is { } requested ? requested - task.LoadedQuantity : long.MaxValue;
        var atSource = task.Purpose == HaulPurpose.None
            ? Free(transfer.From, transfer.Item)
            : Available(transfer.From, transfer.Item);

        quantity = Math.Min(Math.Min(Throughput(hauler), outstanding), atSource);
        if (quantity <= 0)
        {
            return PostponeReason.InsufficientSourceMaterial;
        }

        quantity = Math.Min(quantity, _storage.RoomForHaul(transfer.To, transfer.Item));
        return quantity > 0 ? null : PostponeReason.DestinationFull;
    }

    /// <summary>
    /// Loads one transfer into the tail slot if it can load, which takes its room at the far end
    /// from this tick. A transfer refused for want of that room is added to <paramref name="noRoom"/>,
    /// once, so the caller can record why it was passed over.
    /// </summary>
    private bool TryLoad(TransportInstance hauler, TaskInstance task, List<TaskInstance> noRoom)
    {
        if (WhyNotLoad(hauler, task, out var quantity) is { } reason)
        {
            if (reason == PostponeReason.DestinationFull && !noRoom.Contains(task))
            {
                noRoom.Add(task);
            }

            return false;
        }

        _storage.Withdraw(task.Transfer.From, task.Transfer.Item, quantity);
        hauler.Belt[^1] = new BeltSlot
        {
            Task = task.Id,
            Item = task.Transfer.Item,
            Quantity = quantity,
        };

        task.LoadedQuantity += quantity;
        hauler.LoadedLastTick += quantity;
        task.State = TaskState.Running;
        task.LastReason = null;
        task.PostponedAtTick = null;
        task.FirstStartedAtTick ??= State.Clock.Tick;
        hauler.Current = task.Id;
        hauler.Status = ExecutorStatus.RunningTask;

        if (task.RecordAttempt(State.Clock.Tick, TaskAttemptOutcome.Started, null) && task.Purpose == HaulPurpose.None)
        {
            var data = new Dictionary<string, long> { ["task"] = task.Id.Value };
            if (task.Transfer.Quantity is { } requested)
            {
                data["quantity"] = requested;
            }

            Emit(EventCategory.Logistics, EventCode.TransferStarted, hauler.Id.Value, data);
        }

        // The line takes the next transfer on the moment this one is entirely aboard. Holding it
        // as current until delivery would park the belt for a whole LengthTicks between two hauls,
        // which is the cost having a belt exists to avoid.
        if (FullyLoaded(task))
        {
            hauler.Current = null;
        }

        return true;
    }

    /// <summary>
    /// Records why one transfer could not be picked up. It deliberately does not touch the line’s
    /// own <see cref="TransportInstance.BlockReason"/>: a postponed transfer is a fact about that
    /// transfer, and only <see cref="Freeze"/> — cargo aboard the destination will not take — is a
    /// fact about the line. Setting it here is what used to report an empty line as blocked. A
    /// transfer whose destination has no room is postponed here, at its source, reading
    /// <see cref="PostponeReason.DestinationFull"/>: the line itself is stopping nothing, so it reads
    /// <see cref="ExecutorStatus.NothingToCarry"/>, or <see cref="ExecutorStatus.RunningTask"/> while
    /// it drains.
    /// </summary>
    private void Postpone(TransportInstance hauler, TaskInstance task, PostponeReason reason) =>
        PostponeTask(hauler.Id, task, reason, EventCategory.Logistics);
}
