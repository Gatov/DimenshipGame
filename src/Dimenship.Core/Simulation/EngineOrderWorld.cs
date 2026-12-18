using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The live world as order planning reads it (<see cref="IOrderWorld"/>): storage as it stands, the
/// built rooms with the work their jobs have listed, the lines, the hangar and the orders already
/// counting on stock (room programs spec, Decisions 1 to 7). Built over the state and the engine's
/// stateless collaborators and never handed the engine, so a plan cannot depend on when in a tick it
/// was asked for. The old planner's view of the world stood beside it until the plans went (room
/// programs plan, Task 12).
/// <para>
/// Every list is walked in declaration order, and the orders in rank order, because planning breaks
/// its ties by the order it is answered in.
/// </para>
/// </summary>
internal sealed class EngineOrderWorld(
    ContentCatalog catalog,
    WorldState state,
    Resolver resolve,
    StorageMath storages,
    ItemAcceptance acceptance)
    : IOrderWorld
{
    public SchematicCatalog Schematics => catalog.Schematics;

    public StorageId Storage => state.Vessel.Hold;

    /// <summary>
    /// The built factories and reactors that take commands, in declaration order. A pad runs no
    /// recipe and the extractor takes no order, so neither is a room.
    /// </summary>
    public IReadOnlyList<RoomView> Rooms
    {
        get
        {
            var rooms = new List<RoomView>();
            foreach (var facility in state.Vessel.Facilities)
            {
                if (!IsRoom(facility) || !facility.Built)
                {
                    continue;
                }

                rooms.Add(new RoomView(
                    facility.Id,
                    resolve.Archetype(facility).Type,
                    resolve.WorkRate(facility),
                    ListedTicks(facility),
                    LastRecipe(facility),
                    resolve.SwitchOverTicks(facility)));
            }

            return rooms;
        }
    }

    /// <summary>
    /// Whether a facility is a room: a factory or a reactor that takes commands. One question, which
    /// placing an order and setting a room's program ask too.
    /// </summary>
    public static bool IsRoom(FacilityArchetype archetype) =>
        archetype.Commandable && archetype.Type is FacilityType.Factory or FacilityType.MatterReactor;

    private bool IsRoom(FacilityInstance facility) => IsRoom(resolve.Archetype(facility));

    /// <inheritdoc />
    /// <remarks>Physically present less what a call or a delivery has set aside and not loaded yet (<see cref="StorageMath.Free"/>).</remarks>
    public long Free(ItemId item) => storages.Free(Storage, item);

    public bool IsUnlocked(SchematicId schematic) => state.Progress.UnlockedSchematics.Contains(schematic);

    /// <inheritdoc />
    /// <remarks>
    /// The miners are found by rule, never named: every bot some site with a yield requires. A miner
    /// counts wherever it is: in any storage (a hangar, a factory's room), aboard a line, crewing a trip
    /// still under way, or still to be made by an unfinished job with a run left. A belt is read whether
    /// its line is built or not, since cargo aboard always arrives.
    /// <para>
    /// Story locks are not read (<see cref="StoryLock.ClosedBy"/>). That is harmless on shipped content,
    /// where the one story-locked site yields nothing and so names no miner. If a yielding site were
    /// story-locked and its bot the vessel's only miner, this would answer true while no launch could
    /// reach the yield; the fix then is to skip a site <see cref="StoryLock.ClosedBy"/> names.
    /// </para>
    /// </remarks>
    public bool CanMine
    {
        get
        {
            var miners = new HashSet<ItemId>();
            foreach (var site in catalog.Strata)
            {
                if (site.Yields.Count == 0)
                {
                    continue;
                }

                foreach (var required in site.Requires)
                {
                    if (acceptance.IsBot(required.Item))
                    {
                        miners.Add(required.Item);
                    }
                }
            }

            if (miners.Count == 0)
            {
                return false;
            }

            if (miners.Any(miner => storages.TotalOf(miner) > 0)
                || state.Vessel.Transports.Any(line => line.Belt.Any(slot => slot is { } cargo && miners.Contains(cargo.Item)))
                || state.Missions.Missions.Any(mission => mission.IsUnderWay && mission.Manifest.Any(a => miners.Contains(a.Item))))
            {
                return true;
            }

            foreach (var task in state.Tasks.All)
            {
                if (!task.IsFinished && task.IsProduce
                    && (task.Produce.Runs is null || task.Produce.Runs > task.CompletedRuns)
                    && miners.Contains(catalog.Schematics.Get(task.Produce.Schematic).Output.Item))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <inheritdoc />
    /// <remarks>A built facility that takes no command, configured for a recipe that makes the item: the extractor and its hydrogen.</remarks>
    public bool IsMadePassively(ItemId item)
    {
        foreach (var facility in state.Vessel.Facilities)
        {
            if (facility.Built
                && !resolve.Archetype(facility).Commandable
                && facility.Configured is { } configured
                && catalog.Schematics.TryGet(configured, out var schematic)
                && schematic.Output.Item == item)
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    /// <remarks>Built lines only; the fastest, and the first declared of equals, which is the line a haul takes.</remarks>
    public long? FastestLine(StorageId from, StorageId to)
    {
        long? fastest = null;
        foreach (var line in state.Vessel.Transports)
        {
            if (line.Built && line.From == from && line.To == to)
            {
                var rate = resolve.Throughput(line);
                if (fastest is not { } best || rate > best)
                {
                    fastest = rate;
                }
            }
        }

        return fastest;
    }

    public StorageId BufferOf(ExecutorId room) =>
        state.Vessel.Facilities.First(f => f.Id == room).LocalStorage;

    /// <inheritdoc />
    /// <remarks>
    /// The hangar the first dock in declaration order names, built or not, as the old ASSEMBLE chose
    /// it: a pad not built yet still names it, so a bot ordered on a new campaign has a place to go.
    /// </remarks>
    public StorageId? HangarFor(ItemId item) => acceptance.IsBot(item) ? Hangar : null;

    public string LabelOf(ItemId item) => catalog.Item(item)?.Label ?? item.Value;

    public string NameOf(ExecutorId room) =>
        state.Vessel.Facilities.FirstOrDefault(f => f.Id == room) is { } facility
            ? WorldState.NameOf(catalog, facility)
            : room.Value;

    private StorageId? Hangar => state.Vessel.Facilities.FirstOrDefault(f => f.Hangar is not null)?.Hangar;

    /// <inheritdoc />
    /// <remarks>
    /// The hangar's capacity for a bot, less every bot it must keep a place for: those inside, those on
    /// their way in (every unfinished transfer into it, at what it has still to deliver, cargo aboard
    /// included), those away on a trip that will land there, those made and still in a room or in the
    /// run a cancel let finish, and those unfinished orders still have to make. Counted in milli-units of bots, which is exact while every
    /// bot has one hold capacity, as both shipped bots do; bots of different sizes would need it counted
    /// in volume.
    /// <para>
    /// A room's return to the hangar counts only what it has aboard, because the rest of it is still in
    /// the room and counted there. A bot whose run has finished is no longer a run left of any job, and
    /// until it is aboard a line it is nowhere else: without the room's stock a seventh bot could be
    /// ordered into the place of one waiting to leave its factory.
    /// </para>
    /// </remarks>
    public long HangarPlacesLeft
    {
        get
        {
            if (Hangar is not { } hangar || catalog.Items.FirstOrDefault(i => acceptance.IsBot(i.Id)) is not { } bot)
            {
                return 0;
            }

            var taken = 0L;
            foreach (var stored in state.Vessel.Storages.First(s => s.Id == hangar).Stock)
            {
                if (acceptance.IsBot(stored.Item))
                {
                    taken += stored.Amount;
                }
            }

            foreach (var task in state.Tasks.All)
            {
                if (!task.IsFinished && task.Script.Action is Transfer { To: var to } transfer && to == hangar)
                {
                    taken += task.Purpose == HaulPurpose.Return
                        ? Math.Max(0, task.LoadedQuantity - task.MovedQuantity)
                        : Math.Max(0, (transfer.Quantity ?? task.LoadedQuantity) - task.MovedQuantity);
                }
            }

            foreach (var facility in state.Vessel.Facilities)
            {
                if (!IsRoom(facility))
                {
                    continue;
                }

                foreach (var stored in state.Vessel.Storages.First(s => s.Id == facility.LocalStorage).Stock)
                {
                    if (acceptance.IsBot(stored.Item))
                    {
                        taken += stored.Amount;
                    }
                }

                // A run a cancel let finish, made and not yet put down: its order has left the rank,
                // so no run left counts it below, and the bot is still coming.
                if (facility.Current is { } current
                    && state.Tasks.Task(current) is { IsProduce: true } run
                    && (run.RunActive || run.RunAwaitingDeposit)
                    && state.Orders.Owning(run.Id) is { IsFinished: true })
                {
                    var output = catalog.Schematics.Get(run.Produce.Schematic).Output;
                    if (acceptance.IsBot(output.Item))
                    {
                        taken += output.Quantity;
                    }
                }
            }

            foreach (var mission in state.Missions.Missions)
            {
                if (mission.IsUnderWay && storages.HangarOf(mission) == hangar)
                {
                    taken += mission.Manifest.Where(a => acceptance.IsBot(a.Item)).Sum(a => a.Quantity);
                }
            }

            foreach (var order in state.Orders.Ranked)
            {
                foreach (var job in UnfinishedJobs(order))
                {
                    var output = catalog.Schematics.Get(job.Produce.Schematic).Output;
                    if (acceptance.IsBot(output.Item))
                    {
                        taken += RunsLeft(job) * output.Quantity;
                    }
                }
            }

            return Math.Max(0, storages.CapacityOf(hangar, bot.Id) - taken);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Per unfinished order, in rank order, held ones too (a held order still means to use its stock):
    /// what its jobs' runs not yet started still need of the item, less the kits its rooms have
    /// already called for them (in the room or on their way), plus its goal not yet delivered, less what
    /// its own jobs will still make and what its deliveries are carrying. An order whose sum is not
    /// above nothing counts on nothing and is left out.
    /// </remarks>
    public IReadOnlyList<(OrderId Order, long Quantity)> CountedOn(ItemId item)
    {
        var counted = new List<(OrderId, long)>();
        foreach (var order in state.Orders.Ranked)
        {
            var quantity = order.Goal.Item == item ? order.Goal.Quantity - order.Delivered : 0;
            foreach (var job in UnfinishedJobs(order))
            {
                var schematic = catalog.Schematics.Get(job.Produce.Schematic);
                var notStarted = RunsLeft(job) - (job.RunActive ? 1 : 0);
                var called = KitsCalledNotStarted(job);
                foreach (var input in schematic.Inputs)
                {
                    if (input.Item == item)
                    {
                        quantity += Math.Max(0, notStarted - called) * input.Quantity;
                    }
                }

                if (schematic.Output.Item == item)
                {
                    quantity -= RunsLeft(job) * schematic.Output.Quantity;
                }
            }

            foreach (var task in state.Tasks.All)
            {
                if (!task.IsFinished
                    && task.Purpose == HaulPurpose.Delivery
                    && task.ForOrder == order.Id
                    && task.Script.Action is Transfer { Quantity: { } delivering } transfer
                    && transfer.Item == item)
                {
                    quantity -= Math.Max(0, delivering - task.MovedQuantity);
                }
            }

            if (quantity > 0)
            {
                counted.Add((order.Id, quantity));
            }
        }

        return counted;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Storage's stock with <paramref name="takenOut"/> gone, never below nothing (an order may take
    /// out stock storage does not hold yet: a shortage, or hydrogen the extractor has still to make),
    /// and <paramref name="putIn"/> added, each item's volume floored as a holding's is. Summed in a
    /// 128-bit integer, because an amount times the full volume overflows a long past nine million
    /// units, and an order that large is exactly the one this must call over full.
    /// </remarks>
    public long StorageVolumeAfter(IReadOnlyList<ItemAmount> takenOut, IReadOnlyList<ItemAmount> putIn)
    {
        var after = new List<(ItemId Item, long Amount)>();
        foreach (var stored in state.Vessel.Storages.First(s => s.Id == Storage).Stock)
        {
            Add(stored.Item, stored.Amount);
        }

        foreach (var taken in takenOut)
        {
            Add(taken.Item, -taken.Quantity);
        }

        foreach (var put in putIn)
        {
            Add(put.Item, put.Quantity);
        }

        Int128 volume = 0;
        foreach (var (item, amount) in after)
        {
            var capacity = storages.CapacityOf(Storage, item);
            if (amount > 0 && capacity > 0)
            {
                volume += (Int128)amount * StorageArchetype.FullVolume / capacity;
            }
        }

        var permille = volume * StorageArchetype.FullHold / StorageArchetype.FullVolume;
        return permille > long.MaxValue ? long.MaxValue : (long)permille;

        void Add(ItemId item, long change)
        {
            var at = after.FindIndex(entry => entry.Item == item);
            if (at < 0)
            {
                after.Add((item, change));
            }
            else
            {
                after[at] = (item, after[at].Amount + change);
            }
        }
    }

    /// <summary>
    /// The ticks of work a room's unfinished jobs still have, by remaining runs: the work listed for
    /// it, whatever their orders' rank, held orders included, because a room reaches every job in its
    /// list sooner or later.
    /// </summary>
    private long ListedTicks(FacilityInstance room)
    {
        var rate = Math.Max(1, resolve.WorkRate(room));
        var listed = 0L;
        foreach (var job in RoomJobs(room))
        {
            var effort = catalog.Schematics.Get(job.Produce.Schematic).EffortPerRun.Value;
            listed += RunsLeft(job) * IntMath.CeilDiv(effort, rate);
        }

        return listed;
    }

    /// <summary>
    /// What a room will be set up for when it reaches a new job: the recipe of the last unfinished job
    /// in its list, or what it is set up for now when it has none.
    /// </summary>
    private SchematicId? LastRecipe(FacilityInstance room)
    {
        var last = room.Configured;
        foreach (var job in RoomJobs(room))
        {
            last = job.Produce.Schematic;
        }

        return last;
    }

    /// <summary>A room's unfinished jobs, by its orders' rank and then their place in the order.</summary>
    private IEnumerable<TaskInstance> RoomJobs(FacilityInstance room)
    {
        foreach (var order in state.Orders.Ranked)
        {
            foreach (var job in UnfinishedJobs(order))
            {
                if (job.ExecutorId == room.Id)
                {
                    yield return job;
                }
            }
        }
    }

    private IEnumerable<TaskInstance> UnfinishedJobs(Order order)
    {
        foreach (var id in order.Jobs)
        {
            if (state.Tasks.Task(id) is { IsFinished: false } job)
            {
                yield return job;
            }
        }
    }

    /// <summary>A job's runs not yet finished, the one in progress included.</summary>
    private static long RunsLeft(TaskInstance job) => Math.Max(0, (job.Produce.Runs ?? 0) - job.CompletedRuns);

    /// <summary>Kits a room has called for this job and not started a run from yet: in the room or on their way.</summary>
    private long KitsCalledNotStarted(TaskInstance job)
    {
        foreach (var facility in state.Vessel.Facilities)
        {
            if (facility.Batch is { } batch && batch.Job == job.Id)
            {
                return Math.Max(0, batch.Kits - batch.Started);
            }
        }

        return 0;
    }
}
