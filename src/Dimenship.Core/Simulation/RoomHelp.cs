using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// Whether anything will bring what a room or an order waits for, and who. A reading only: no room calls, waits or
/// hauls by it. Built over the catalog and the state and never handed the engine, as its other collaborators are.
/// <para>
/// It reads what the other rooms last said (<see cref="FacilityInstance.Wait"/>), because a stuck room is no help, so
/// when it is asked matters: as each room's call is made, and never while the calls are decided, or a factory would
/// not see the batch a reactor before it has just called.
/// </para>
/// </summary>
internal sealed class RoomHelp(
    ContentCatalog catalog, WorldState state, Resolver resolve, StorageMath storages, EngineOrderWorld orders, RoomCall calls)
{
    /// <summary>
    /// Whether help is coming for an item a room lacks (Decision 6: the room "says whether help is
    /// coming"), which is whether some of it will reach storage without the player: a built passive
    /// source set up for it (the extractor's void dust); an unfinished order not held with a job left that
    /// makes it; a room's batch of it that is no order's; a room whose program has a line for it and that is not
    /// itself stuck (<see cref="WouldMake"/>), which comes to it once what its program puts first is made; or some of it already made and on its way to
    /// storage (<see cref="OnItsWayToStorage"/>).
    /// Any amount counts, as any job with a run left does: when what lands is not enough, the reading
    /// turns false by itself. A held order's jobs are passed over, so it is making nothing until it is
    /// released. A job in the waiting room itself is passed over too: it sits behind the job that waits,
    /// and a room never skips its first job, so it cannot run first and would read as help that never
    /// comes. So is a job in a room whose program takes no ordered work, which would never begin it.
    /// <para>
    /// A job in another room is counted even when that room could be stuck behind something of its
    /// own, and goods on their way are counted even when storage is full and they cannot land yet
    /// (random play's finding 2, which stays open): telling which can come first would be predicting
    /// the rooms, and the reading stays a plain question of whether anything means to bring it. Goods
    /// set aside for or staying in another room, a delivery to a slot, and cargo in a pad's hold that
    /// nobody is unloading are not coming. Before random play's finding 8 only the source and the jobs
    /// were counted, and a recycling told nobody is making the Scrap a cancel had left in a room on its
    /// way home. A reading only: no room calls, waits or hauls by it.
    /// </para>
    /// <para>
    /// An order whose goods for a slot are made and not in storage asks it too, with no waiting room
    /// (<paramref name="waiting"/> null, so no job is passed over), and the snapshot carries its answer
    /// (<see cref="OrderReading.HelpComing"/>; final fix wave, item 1), so the order list and the rooms
    /// say whether help is coming by one predicate.
    /// </para>
    /// </summary>
    public bool SomebodyMakes(FacilityInstance? waiting, ItemId item)
    {
        if (orders.IsMadePassively(item))
        {
            return true;
        }

        foreach (var order in state.Orders.Ranked)
        {
            if (order.Held)
            {
                continue;
            }

            foreach (var id in order.Jobs)
            {
                if (state.Tasks.Task(id) is { IsFinished: false } job
                    && job.ExecutorId != waiting?.Id
                    && state.Vessel.Facilities.FirstOrDefault(f => f.Id == job.ExecutorId) is { } maker && TakesOrderedWork(maker)
                    && RoomList.RunsLeft(job) > 0
                    && catalog.Schematics.Get(job.Produce.Schematic).Output.Item == item)
                {
                    return true;
                }
            }
        }

        return IsBeingMadeForANeed(item)
            || (waiting is not null && state.Vessel.Facilities.Any(f => WouldMake(f, waiting, item)))
            || OnItsWayToStorage(item);
    }

    /// <summary>Whether a room's program has a line for the work orders list for it. A batch already called for one needs no line.</summary>
    public bool TakesOrderedWork(FacilityInstance room) =>
        state.ProgramOf(catalog, room) is { TakesOrderedWork: true };

    /// <summary>Whether a room has a batch of the item that no order owns, its kits still travelling or not.</summary>
    private bool IsBeingMadeForANeed(ItemId item) => state.Vessel.Facilities.Any(f =>
        f.Batch is { } batch && state.Orders.Owning(batch.Job) is null
        && state.Tasks.Task(batch.Job) is { } job && catalog.Schematics.Get(job.Produce.Schematic).Output.Item == item);

    /// <summary>
    /// Whether another room's program will come to an item <paramref name="waiting"/> lacks: it has a line for it
    /// and nothing stops it. A factory part counts only for a job the waiting room's own program chose, because an
    /// order's parts are no need and that line would never answer them (facility programs spec, Decision 5):
    /// saying it would is a promise nothing keeps.
    /// </summary>
    private bool WouldMake(FacilityInstance room, FacilityInstance waiting, ItemId item) =>
        room.Built && resolve.IsRoom(room) && room != waiting && !IsStuck(room)
        && (resolve.IsReactor(room) || waiting.Waiting is not null)
        && calls.Answers(room, item);

    /// <summary>
    /// A room nothing will get moving without the player: it lacks material nobody brings, or its wait stops help
    /// (<see cref="RoomWaitRow.StopsHelp"/>). The lines after the one it stopped at are not tried, so it is no help
    /// to another room waiting for what they would make either.
    /// </summary>
    private static bool IsStuck(FacilityInstance room) =>
        RoomWaitTable.Of(room.Wait).StopsHelp
        || (room.Wait == RoomWait.MissingMaterial && !room.SomebodyIsMakingIt);

    /// <summary>
    /// Whether some of an item is already made and will reach the main storage by itself: Scrap a cancel
    /// left waiting in a room; a return or an unloading to storage not yet fully landed, which counts
    /// goods in a room that are leaving and cargo aboard alike; a room's run in hand or waiting to be put
    /// down, an order's whatever its state (a cancelled order's last run is finished, and its goods go
    /// home) or a reactor's for a need; or cargo aboard a call that its room will send home as it lands, more than its
    /// batch still needs (<see cref="StorageMath.CallGoingHome"/>), as after a hold or cancel cut the
    /// call short; or goods in a room that it will send home at the end of this tick
    /// (<see cref="StorageMath.SendingHome"/>), which no return carries yet. Each is something the
    /// player need not do anything for.
    /// </summary>
    private bool OnItsWayToStorage(ItemId item)
    {
        if (item == catalog.Scrap && state.Vessel.Facilities.Any(f => f.PendingScrap > 0))
        {
            return true;
        }

        foreach (var room in state.Vessel.Facilities)
        {
            if (room.Built && resolve.IsRoom(room) && storages.SendingHome(room, item) > 0)
            {
                return true;
            }
        }

        var hold = state.Vessel.Hold;
        foreach (var task in state.Tasks.All)
        {
            if (task.IsFinished)
            {
                continue;
            }

            if (task.Purpose is HaulPurpose.Return or HaulPurpose.Unload
                && task.Script.Action is Transfer { Quantity: { } quantity } transfer
                && transfer.Item == item && transfer.To == hold && task.MovedQuantity < quantity)
            {
                return true;
            }

            if (task.IsProduce && (task.RunActive || task.RunAwaitingDeposit)
                && task.Produce.Runs is not null
                && catalog.Schematics.Get(task.Produce.Schematic).Output.Item == item)
            {
                return true;
            }

            if (task.IsTransfer && task.Transfer.Item == item && storages.CallGoingHome(task))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The factory that will make what a room waits for and has not begun: the first other built one whose
    /// program has a line for it, while it is on something else. Null when some of it is already being made or on
    /// its way, when that factory is free and so takes it up at the next call, and for ordered work, whose parts
    /// are no need and which no line answers (Decision 5).
    /// </summary>
    public ExecutorId? WhoWillMakeIt(FacilityInstance room)
    {
        if (room is not { Wait: RoomWait.MissingMaterial, SomebodyIsMakingIt: true, Waiting: not null, Missing: { } missing }
            || IsBeingMadeForANeed(missing.Item) || OnItsWayToStorage(missing.Item))
        {
            return null;
        }

        var answering = state.Vessel.Facilities.FirstOrDefault(f => !resolve.IsReactor(f) && WouldMake(f, room, missing.Item));
        return answering is { Batch: not null } ? answering.Id : null;
    }
}
