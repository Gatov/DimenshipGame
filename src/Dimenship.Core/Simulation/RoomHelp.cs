using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// Whether anything will bring what a room or an order waits for, and who. A reading only: no room calls, waits or
/// hauls by it. <see cref="SomebodyMakes"/> is the yes or no a room is told as it is asked; <see cref="OfRooms"/> and
/// <see cref="OfOrder"/> say, for the snapshot, what the help is. Built over the catalog and the state and never handed
/// the engine, as its other collaborators are.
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
    /// itself stuck, nor idle over it, nor waiting on the room that asks (<see cref="WouldMake"/>), which comes to it once what its program puts first is made; or some of it already made and on its way to
    /// storage (<see cref="OnItsWayToStorage"/>).
    /// Any amount counts, as any job with a run left does: when what lands is not enough, the reading
    /// turns false by itself. A held order's jobs are passed over, so it is making nothing until it is
    /// released. A job in the waiting room itself is passed over too: it sits behind the job that waits,
    /// and a room never skips its first job, so it cannot run first and would read as help that never
    /// comes. So is a job in a room whose program takes no queued work, which would never begin it.
    /// <para>
    /// A job in another room is counted even when that room could be stuck behind something of its
    /// own, and goods on their way are counted even when storage is full and they cannot land yet
    /// (random play's finding 2, which stays open): telling which can come first would be predicting
    /// the rooms, and the reading stays a plain question of whether anything means to bring it. Goods
    /// set aside for or staying in another room, a delivery to a slot, and cargo in a pad's hold that
    /// nobody is unloading, nor its program about to, are not coming. Before random play's finding 8 only the source and the jobs
    /// were counted, and a recycling told nobody is making the Scrap a cancel had left in a room on its
    /// way home. A reading only: no room calls, waits or hauls by it.
    /// </para>
    /// <para>
    /// An order whose goods for a slot are made and not in storage asks it too, with no waiting room
    /// (<paramref name="waiting"/> null, so no job is passed over), through <see cref="OfOrder"/>, so the order list and the
    /// rooms say whether help is coming by one predicate.
    /// </para>
    /// </summary>
    public bool SomebodyMakes(FacilityInstance? waiting, ItemId item) => SomebodyMakes(waiting, item, new HashSet<ExecutorId>());

    /// <param name="standing">
    /// The rooms that wait, each on the next, down to the one asking, and <paramref name="waiting"/> joins them while it asks.
    /// None is help to another: what it would make comes after what it waits for.
    /// </param>
    private bool SomebodyMakes(FacilityInstance? waiting, ItemId item, HashSet<ExecutorId> standing)
    {
        if (orders.IsMadePassively(item) || IsBeingMadeForANeed(item) || OnItsWayToStorage(item))
        {
            return true;
        }

        if (waiting is null)
        {
            return state.Vessel.Facilities.Any(f => HasOrderedWorkFor(f, item));
        }

        standing.Add(waiting.Id);
        var made = state.Vessel.Facilities.Any(f =>
            !standing.Contains(f.Id) && (HasOrderedWorkFor(f, item) || WouldMake(f, item, standing)));
        standing.Remove(waiting.Id);
        return made;
    }

    /// <summary>
    /// Whether an item would come if an order not placed yet, whose job is in <paramref name="room"/>, lacked this much of it:
    /// somebody makes it already, or a room's program would start on it. Asked for a plan, which would otherwise read
    /// <c>NOBODY IS MAKING IT</c> over every order for metal and over a reactor that starts on it the moment the order is placed.
    /// <para>
    /// An empty room is asked what it would do, by its own program, with that need added; a line for the item is no answer,
    /// since the question over it may be false. What the order's own room will do cannot be asked before the order is there, so a
    /// line counts for it. A reactor with nothing to load is no help, and says what it needs, though the extractor
    /// brings void dust in time: that is what the room will say too, and it is what a trip would end.
    /// </para>
    /// </summary>
    public Supply WouldBeMade(ItemId item, long lacked, ExecutorId? room) =>
        WouldBeMade(new ItemAmount(item, lacked), room, new HashSet<ExecutorId>());

    /// <param name="asked">The rooms whose own lack is being looked into: one that waits for itself, round a loop, brings nothing.</param>
    private Supply WouldBeMade(ItemAmount lacked, ExecutorId? room, HashSet<ExecutorId> asked)
    {
        if (SomebodyMakes(null, lacked.Item))
        {
            return Supply.Made;
        }

        var sources = new List<ItemId>();
        foreach (var maker in state.Vessel.Facilities)
        {
            if (!maker.Built || !resolve.IsRoom(maker) || asked.Contains(maker.Id) || !calls.Answers(maker, lacked.Item))
            {
                continue;
            }

            if (maker.Id == room || !IsEmpty(maker))
            {
                if (!IsStuck(maker))
                {
                    return Supply.Made;
                }

                continue;
            }

            var decision = Decide(maker, lacked);
            if (decision.Refusal == CallRefusal.None)
            {
                return Supply.Made;
            }

            if (decision.Refusal != CallRefusal.CannotCall)
            {
                continue;
            }

            var looked = decision.Unmet.Count > 0 ? decision.Unmet
                : decision.Missing is { } missing ? new[] { missing }
                : Array.Empty<ItemAmount>();
            if (resolve.IsReactor(maker) && looked.Count > 0)
            {
                sources.AddRange(looked.Select(l => l.Item).Except(sources).ToList());
                continue;
            }

            asked.Add(maker.Id);
            if (looked.Count == 0 || looked.Any(l => WouldBeMade(l, null, asked).BeingMade))
            {
                return Supply.Made;
            }
        }

        return sources.Count == 0 ? Supply.Nobody : new Supply(false, sources);
    }

    /// <summary>
    /// What help each room that lacks material can expect, for the snapshot. <paramref name="readings"/> is what the
    /// next call comes to, for two things the state does not hold: a reactor whose source has landed since it was asked
    /// lacks nothing any more, and a room that looked for several sources says which.
    /// </summary>
    public IReadOnlyDictionary<ExecutorId, HelpReading> OfRooms(IReadOnlyDictionary<ExecutorId, RoomReading> readings)
    {
        var help = new Dictionary<ExecutorId, HelpReading>();
        var waitsOn = new Lazy<IReadOnlyDictionary<ExecutorId, IReadOnlyList<ExecutorId>>>(() => WaitsOn(readings));
        foreach (var room in state.Vessel.Facilities)
        {
            if (Lacks(room, readings) is { } item)
            {
                help[room.Id] = Of(room, item, readings, waitsOn);
            }
        }

        return help;
    }

    /// <summary>
    /// What help an order can expect whose goods for a slot are made and not in storage. It never says more than whether
    /// they are being made or going home: an order waits on no program and is in no loop, and the reactors' reasons are
    /// told by the rooms.
    /// </summary>
    public HelpReading OfOrder(ItemId item) => new(
        !SomebodyMakes(null, item) ? HelpKind.Nobody
        : Makers(null, item).Count == 0 && !orders.IsMadePassively(item) && IsGoingHome(item) ? HelpKind.OnTheWay
        : HelpKind.BeingMade);

    /// <summary>
    /// One room's help. The order of the questions is the rule: each is asked only when the ones above it do not answer.
    /// A full storage is named before goods on their way, which cannot land; the loop before a full storage, because a
    /// loop lasts though storage is emptied; and what the reactors make first only when nothing else is at work.
    /// </summary>
    private HelpReading Of(
        FacilityInstance room, ItemId item, IReadOnlyDictionary<ExecutorId, RoomReading> readings,
        Lazy<IReadOnlyDictionary<ExecutorId, IReadOnlyList<ExecutorId>>> waitsOn)
    {
        // Any of several sources would do, so none of the questions about one item below fits.
        var lookedFor = LookedFor(room, item, readings);
        if (lookedFor.Count > 1)
        {
            return new(!room.SomebodyIsMakingIt ? HelpKind.Nobody
                : HoldIsFull ? HelpKind.StorageFull
                : lookedFor.Any(IsGoingHome) ? HelpKind.OnTheWay
                : HelpKind.BeingMade);
        }

        if (WhoWillMakeIt(room) is { } busy)
        {
            return new(HelpKind.WillMake, busy);
        }

        if (!room.SomebodyIsMakingIt)
        {
            return WhyNoReactorDoes(item, readings);
        }

        var makers = Makers(room, item);
        var passive = orders.PassiveSources(item).ToList();
        var goingHome = IsGoingHome(item);
        if (makers.Count == 0 && passive.Count == 0)
        {
            return goingHome
                ? new(HoldIsFull ? HelpKind.StorageFull : HelpKind.OnTheWay)
                : WhatReactorsDoFirst(item, readings) ?? new(HelpKind.BeingMade);
        }

        if (WaitingLoop.Of(room.Id, waitsOn.Value) is { Count: > 0 } loop)
        {
            return new(HelpKind.Loop, loop, Array.Empty<ItemId>());
        }

        if ((!goingHome || HoldIsFull)
            && makers.All(m => WaitOf(m, readings) == RoomWait.StorageFull)
            && passive.All(p => HoldIsFull || p.BlockReason == PostponeReason.DestinationFull))
        {
            return new(HelpKind.StorageFull);
        }

        // A stock order waiting its turn in a reactor is a maker, and the turn comes after the needs.
        return (passive.Count == 0 && !goingHome ? WhatReactorsDoFirst(item, readings) : null) ?? new(HelpKind.BeingMade);
    }

    private bool HoldIsFull => storages.FillPermille(state.Vessel.Hold) >= StorageArchetype.FullHold;

    /// <summary>A room's wait as the snapshot shows it.</summary>
    private static RoomWait WaitOf(FacilityInstance room, IReadOnlyDictionary<ExecutorId, RoomReading> readings) =>
        readings.GetValueOrDefault(room.Id)?.OnceCalled ?? room.Wait;

    /// <summary>The item a room is told it lacks, or null for one that lacks none.</summary>
    private static ItemId? Lacks(FacilityInstance room, IReadOnlyDictionary<ExecutorId, RoomReading> readings) =>
        WaitOf(room, readings) == RoomWait.MissingMaterial ? room.Missing?.Item : null;

    /// <summary>The sources a room looked for and did not find, in the order it looked, or the one item it lacks.</summary>
    private static IReadOnlyList<ItemId> LookedFor(
        FacilityInstance room, ItemId lacks, IReadOnlyDictionary<ExecutorId, RoomReading> readings) =>
        readings.GetValueOrDefault(room.Id)?.Decision.Unmet is { Count: > 0 } unmet
            ? unmet.Select(u => u.Item).ToList()
            : new[] { lacks };

    /// <summary>
    /// The rooms with an item in work, in declaration order: one with an order's job of it left that it will take up
    /// (<see cref="HasOrderedWorkFor"/>), or a batch of it no order owns, or a reactor's batch of it whoever it is for.
    /// A job in <paramref name="waiting"/> itself is passed over, behind the job that waits.
    /// </summary>
    private IReadOnlyList<FacilityInstance> Makers(FacilityInstance? waiting, ItemId item) =>
        state.Vessel.Facilities.Where(f => f != waiting
                && (HasOrderedWorkFor(f, item)
                    || (Making(f) == item && (resolve.IsReactor(f) || state.Orders.Owning(f.Batch!.Job) is null))))
            .ToList();

    /// <summary>What a room's batch makes, its kits still travelling or not, or null for a room with none.</summary>
    private ItemId? Making(FacilityInstance room) =>
        room.Batch is { } batch && state.Tasks.Task(batch.Job) is { } job
            ? JobRecipe.Of(catalog, job.Job).Output.Item
            : null;

    /// <summary>
    /// Each room that waits only on other rooms, and those rooms: it lacks an item help is said to be coming for, which
    /// nothing gathers by itself and none of which is made or in hand.
    /// </summary>
    private IReadOnlyDictionary<ExecutorId, IReadOnlyList<ExecutorId>> WaitsOn(IReadOnlyDictionary<ExecutorId, RoomReading> readings)
    {
        var makers = new Dictionary<ExecutorId, IReadOnlyList<ExecutorId>>();
        foreach (var room in state.Vessel.Facilities)
        {
            if (Lacks(room, readings) is { } item && room.SomebodyIsMakingIt
                && !orders.IsMadePassively(item) && !OnItsWayToStorage(item))
            {
                makers[room.Id] = Makers(room, item).Select(m => m.Id).ToList();
            }
        }

        return makers;
    }

    /// <summary>
    /// The built reactors whose program has a line making the item, in declaration order. A line for a recipe not
    /// unlocked counts here: whether help is coming is settled, and this is only whose state explains it.
    /// </summary>
    private IReadOnlyList<FacilityInstance> ReactorsFor(ItemId item) =>
        state.Vessel.Facilities.Where(f => f.Built && resolve.IsReactor(f) && calls.HasJobLineFor(f, item)).ToList();

    /// <summary>
    /// Why no reactor will make an item (reactor program spec, Decision 6): what those that would lack, or that a locked
    /// recipe stops them; otherwise nobody makes it.
    /// </summary>
    private HelpReading WhyNoReactorDoes(ItemId item, IReadOnlyDictionary<ExecutorId, RoomReading> readings)
    {
        var reactors = ReactorsFor(item);
        return WhatReactorsLack(reactors, readings)
            ?? (reactors.FirstOrDefault(r => WaitOf(r, readings) == RoomWait.RecipeLocked) is { } locked
                ? new(HelpKind.Locked, locked.Id)
                : new(HelpKind.Nobody));
    }

    /// <summary>
    /// What explains the wait for an item reactors make when none is making it: storage full, what they are making first,
    /// or what they lack. Null when one is making it, or when none of these is so.
    /// </summary>
    private HelpReading? WhatReactorsDoFirst(ItemId item, IReadOnlyDictionary<ExecutorId, RoomReading> readings)
    {
        var reactors = ReactorsFor(item);
        if (reactors.Count == 0 || reactors.Any(r => Making(r) == item))
        {
            return null;
        }

        if (reactors.All(r => WaitOf(r, readings) == RoomWait.StorageFull))
        {
            return new(HelpKind.StorageFull);
        }

        return reactors.FirstOrDefault(r => Making(r) is not null) is { } busy
            ? new(HelpKind.Behind, busy.Id, reactors.Select(Making).OfType<ItemId>().Distinct().ToList())
            : WhatReactorsLack(reactors, readings);
    }

    /// <summary>
    /// The first of the reactors short of material, and every source any of them looked for, once each; null when none is
    /// short.
    /// </summary>
    private static HelpReading? WhatReactorsLack(
        IReadOnlyList<FacilityInstance> reactors, IReadOnlyDictionary<ExecutorId, RoomReading> readings)
    {
        var lacking = reactors.Where(r => Lacks(r, readings) is not null).ToList();
        return lacking.Count == 0
            ? null
            : new(HelpKind.Lacking, lacking[0].Id,
                lacking.SelectMany(r => LookedFor(r, r.Missing!.Value.Item, readings)).Distinct().ToList());
    }

    /// <summary>Whether a room's program has a line for the work orders list for it. A batch already called for one needs no line.</summary>
    public bool TakesOrderedWork(FacilityInstance room) =>
        state.ProgramOf(catalog, room) is { TakesOrderedWork: true };

    /// <summary>
    /// Whether an order not held has a job of the item left in a room, and the room's program will take it up. A program
    /// that takes no queued work would never begin it.
    /// </summary>
    private bool HasOrderedWorkFor(FacilityInstance room, ItemId item)
    {
        if (!TakesOrderedWork(room))
        {
            return false;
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
                    && job.ExecutorId == room.Id
                    && RoomList.RunsLeft(job) > 0
                    && JobRecipe.Of(catalog, job.Job).Output.Item == item)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Whether a room has a batch of the item that no order owns, its kits still travelling or not.</summary>
    private bool IsBeingMadeForANeed(ItemId item) => state.Vessel.Facilities.Any(f =>
        Making(f) == item && state.Orders.Owning(f.Batch!.Job) is null);

    /// <summary>
    /// Whether a room's program will come to an item another lacks: it has a line for it
    /// and nothing stops it. What an order waits for counts as what a program's task does: both are need, which is what
    /// the line answers (tasks book their material spec, Decision 3).
    /// <para>
    /// An empty room whose program comes to nothing is no help, whatever lines it has: the question over the line is about its own
    /// work, as in a program that makes only its own parts, or it reads that the need is answered already by a task that never
    /// starts. Counted as help, the waiting room said BEING MADE for good beside a factory with nothing to do. A task
    /// standing in it for the item is one it means to make.
    /// </para>
    /// <para>
    /// An empty room that waits for material itself is help only when that is coming, and not from a room that waits on it
    /// (<paramref name="standing"/>). Two factories whose last line wants Modules, over a line for the Components both lack,
    /// each took the other for help and said BEING MADE for good (issue #114).
    /// </para>
    /// </summary>
    private bool WouldMake(FacilityInstance room, ItemId item, HashSet<ExecutorId> standing)
    {
        if (!room.Built || !resolve.IsRoom(room) || IsStuck(room) || !calls.Answers(room, item))
        {
            return false;
        }

        if (!IsEmpty(room))
        {
            return true;
        }

        var decision = Decide(room);
        return decision.Refusal switch
        {
            CallRefusal.NothingToDo => room.Standing.Any(t => catalog.Schematics.Get(t.Recipe).Output.Item == item),
            CallRefusal.CannotCall when decision.Unmet.Count > 0 => decision.Unmet.Any(u => SomebodyMakes(room, u.Item, standing)),
            CallRefusal.CannotCall when decision.Missing is { } missing => SomebodyMakes(room, missing.Item, standing),
            _ => true,
        };
    }

    private static bool IsEmpty(FacilityInstance room) => room.Batch is null && room.PendingScrap == 0;

    /// <summary>What an empty room's program comes to as the world stands: a room asked after the waiting one has not answered this call yet.</summary>
    private RoomDecision Decide(FacilityInstance room, ItemAmount? supposing = null) =>
        calls.Decide(room, RoomList.Of(state).GetValueOrDefault(room.Id).Job, new CallTally(), supposing);

    /// <summary>
    /// A room nothing will get moving without the player: it lacks material nobody brings, or its wait stops help
    /// (<see cref="RoomWaitRow.StopsHelp"/>). The lines after the one it stopped at are not tried, so it is no help
    /// to another room waiting for what they would make either.
    /// </summary>
    private static bool IsStuck(FacilityInstance room) =>
        RoomWaitTable.Of(room.Wait).StopsHelp
        || (room.Wait == RoomWait.MissingMaterial && !room.SomebodyIsMakingIt);

    /// <summary>
    /// Whether some of an item is already made or in hand and will reach the main storage by itself: something the player
    /// need not do anything for, so a room waiting for it is not stuck.
    /// </summary>
    private bool OnItsWayToStorage(ItemId item) => IsGoingHome(item) || HasRunInHand(item) || ARefitWillLeave(item);

    /// <summary>
    /// Whether some of an item is made and going home to the main storage: Scrap a cancel left waiting in a room; a
    /// return or an unloading to storage not yet fully landed, which counts goods in a room that are leaving and cargo
    /// aboard alike; cargo aboard a call that its room will send home as it lands, more than its batch still needs
    /// (<see cref="StorageMath.CallGoingHome"/>), as after a hold or cancel cut the call short; goods in a room that it
    /// will send home at the end of this tick (<see cref="StorageMath.SendingHome"/>), which no
    /// return carries yet; or cargo a pad's program will unload in this call or the next (<see cref="RoomCall.Unloads"/>),
    /// because the pads' programs run after the rooms are asked. A standing transfer the scenario seeded is not counted:
    /// nothing says its goods were made for anyone.
    /// </summary>
    private bool IsGoingHome(ItemId item)
    {
        if (item == catalog.Scrap && state.Vessel.Facilities.Any(f => f.PendingScrap > 0))
        {
            return true;
        }

        foreach (var facility in state.Vessel.Facilities)
        {
            if ((facility.Built && resolve.IsRoom(facility) && storages.SendingHome(facility, item) > 0)
                || (calls.Unloads(facility) && calls.CargoOf(facility).Any(cargo => cargo.Item == item)))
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

            if (task.IsTransfer && task.Transfer.Item == item && storages.CallGoingHome(task))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a room has a run of an item in hand or waiting to be put down: an order's whatever its state (a cancelled
    /// order's last run is finished, and its goods go home), or one its own program chose.
    /// </summary>
    private bool HasRunInHand(ItemId item) => state.Tasks.All.Any(task =>
        !task.IsFinished && task.IsJob && (task.RunActive || task.RunAwaitingDeposit)
        && task.Runs is not null
        && JobRecipe.Of(catalog, task.Job).Output.Item == item);

    /// <summary>
    /// Whether an item is the Scrap a refit under way will leave beside its bot. It is under way from the bot's leaving the
    /// hangar and not from the run: nothing stops the refit from then on, and until then a hold or a cancel may.
    /// </summary>
    private bool ARefitWillLeave(ItemId item) => item == catalog.Scrap && state.Tasks.All.Any(task =>
        !task.IsFinished && task is { IsJob: true, Job: Refit refit }
        && state.Bots.Find(refit.Bot) is { Factory: not null } && JobRecipe.ScrapOf(catalog, refit) > 0);

    /// <summary>
    /// The factory that will make what a room waits for and has not begun: the first other built one whose
    /// program has a line for it, while it is on something else. Null when some of it is already being made or on
    /// its way, or when that factory is free and so takes it up at the next call.
    /// </summary>
    private ExecutorId? WhoWillMakeIt(FacilityInstance room)
    {
        if (room is not { Wait: RoomWait.MissingMaterial, SomebodyIsMakingIt: true, Missing: { } missing }
            || IsBeingMadeForANeed(missing.Item) || OnItsWayToStorage(missing.Item))
        {
            return null;
        }

        var standing = new HashSet<ExecutorId> { room.Id };
        var answering = state.Vessel.Facilities.FirstOrDefault(f => f != room && !resolve.IsReactor(f) && WouldMake(f, missing.Item, standing));
        return answering is { Batch: not null } ? answering.Id : null;
    }
}
