using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The room programs at work (room programs spec, Decisions 2, 4, 5, 6, 10 and 11): a room calls a
/// batch of whole kits from storage when it is empty, makes them one run at a time as each kit lands,
/// and sends home whatever its batch no longer needs. Three phases of the tick, each written here and
/// placed in <see cref="Tick"/>: the call after expeditions and before transport, the room's own step
/// in production's place, and sending home once every room has worked.
/// <para>
/// <b>Every room runs its program, always.</b> A room is a commandable factory or reactor
/// (<see cref="EngineOrderWorld.IsRoom(Content.FacilityArchetype)"/>), with orders or without: one
/// with no order reads <see cref="RoomWait.NoOrders"/> and sends home whatever it holds. The old rules
/// ran a room from a queue of tasks and ran it only in a world with no order; they went, with that
/// switch, in Task 12 of the room programs plan.
/// </para>
/// <para>
/// <b>Everything the kernel does to a room is readable.</b> Each phase leaves the room's
/// <see cref="FacilityInstance.Wait"/> naming why it is not working, whenever it is not, and the
/// utilization window is filled from that same answer, so the share of time a room shows and the cause
/// it names cannot disagree. The kernel never repairs an order, moves a job, or skips a room's first job:
/// a room whose first job lacks material waits and says what is missing (Decision 2).
/// </para>
/// </summary>
public sealed partial class SimulationEngine
{
    /// <summary>
    /// Whether a facility is a room, and so runs its program: a commandable factory or reactor. Built
    /// or not; the phases ask only of built rooms.
    /// </summary>
    private bool IsRoom(FacilityInstance facility) => EngineOrderWorld.IsRoom(Archetype(facility));

    /// <summary>Decision 4's <c>room is empty</c>: no batch, and no scrap waiting to be put down.</summary>
    private static bool IsEmpty(FacilityInstance room) => room.Batch is null && room.PendingScrap == 0;

    /// <summary>
    /// The call (Decisions 2, 4, 6 and 7). The reactors are asked first (<see cref="CallReactor"/>), so what
    /// a factory says it waits for this tick reads what they are doing now. Every empty factory finds its
    /// first job; for each order by rank,
    /// each such room in declaration order whose first job is that order's runs its program, so of two
    /// rooms wanting the last kit the higher-ranked order's gets all of it, and then the order's
    /// delivery sends what is free on to its slot (<see cref="Deliver"/>), so a delivery and a room
    /// wanting the same stock are ranked by their orders too. A room with no job says whether it has
    /// none or only held ones, unless goods leaving it cannot go home for want of room there: then it
    /// says storage is full, as the spec has every room do when storage fills. Its order cannot complete
    /// until those goods land, so <c>NoOrders</c> there hid a wait and its cause (random play, Unfinished
    /// seed 911).
    /// </summary>
    private void CallBatches()
    {
        var firsts = RoomList.Of(State);
        foreach (var reactor in State.Vessel.Facilities)
        {
            if (ReadyForNeed(reactor))
            {
                CallReactor(reactor, firsts);
            }
        }

        foreach (var room in State.Vessel.Facilities)
        {
            if (room.Built && IsRoom(room) && !IsReactor(room) && IsEmpty(room)
                && (!firsts.TryGetValue(room.Id, out var first) || first.Job is null))
            {
                SetWait(room, GoodsCannotGoHome(room) ? RoomWait.StorageFull
                    : firsts.TryGetValue(room.Id, out var held) && held.OnlyHeld ? RoomWait.OrdersHeld : RoomWait.NoOrders);
            }
        }

        InCallOrder(firsts, Call, Deliver);
    }

    /// <summary>
    /// The call's order, written once (fix round 2, item 1): for each order by rank, each empty built room
    /// in declaration order whose first job is that order's, then the order's delivery. <see cref="CallBatches"/>
    /// calls and delivers in it, and <see cref="ReadRooms"/> reads in it, so the reading cannot walk the
    /// rooms in an order the call does not. Reactors are passed over: they work from need and not from the
    /// rank, and have been asked already.
    /// </summary>
    private void InCallOrder(
        IReadOnlyDictionary<ExecutorId, RoomList.First> firsts,
        Action<FacilityInstance, TaskInstance, Order> room,
        Action<Order> delivery)
    {
        foreach (var order in State.Orders.Ranked)
        {
            foreach (var facility in State.Vessel.Facilities)
            {
                if (facility.Built && IsRoom(facility) && !IsReactor(facility) && IsEmpty(facility)
                    && firsts.TryGetValue(facility.Id, out var first) && first.Order == order)
                {
                    room(facility, first.Job!, order);
                }
            }

            delivery(order);
        }
    }

    /// <summary>
    /// One room runs its program for its first job. The kits it asks for are cut to the runs the job
    /// has left, then to the whole kits free in storage, then to the most that fit beside what is in
    /// the room with one run's output (Decision 5, rule 1), and are always whole. A call changes nothing
    /// unless at least one kit survives; otherwise the room says why. A called batch is one haul per
    /// input per kit, in kit order, on the fastest built line from storage; its stock is set aside at
    /// once, so a room calling after it this tick reads it as gone. A room set up for another recipe
    /// starts its changeover here, the tick of the call, so the kits travel while it re-tools.
    /// </summary>
    private void Call(FacilityInstance room, TaskInstance job, Order order)
    {
        var schematic = Catalog.Schematics.Get(job.Produce.Schematic);
        var called = KitsToCall(room, job, schematic, null, out var line);
        if (called == 0)
        {
            Refused(room, schematic);
            return;
        }

        CallKits(room, job, schematic, called, line!, order.Id);
    }

    /// <summary>
    /// Calls a batch: one haul per input per kit, in kit order, and the room set up for it. A batch of no
    /// order's (<see cref="CallReactor"/>) names none on its hauls.
    /// </summary>
    private void CallKits(
        FacilityInstance room, TaskInstance job, SchematicDefinition schematic, int kits, TransportInstance line, OrderId? order)
    {
        room.Batch = new Batch { Job = job.Id, Kits = kits };
        for (var kit = 0; kit < kits; kit++)
        {
            foreach (var input in schematic.Inputs)
            {
                Haul(line, HaulPurpose.Call, input, State.Vessel.Hold, room.LocalStorage, job.Id, order);
            }
        }

        SetUp(room, job, schematic);
    }

    /// <summary>A matter reactor the player commands: the rooms that run on need (reactor program spec).</summary>
    private bool IsReactor(FacilityInstance facility) =>
        IsRoom(facility) && Archetype(facility).Type == FacilityType.MatterReactor;

    /// <summary>A reactor whose program is run at this call: built and empty.</summary>
    private bool ReadyForNeed(FacilityInstance facility) => facility.Built && IsReactor(facility) && IsEmpty(facility);

    /// <summary>
    /// One empty reactor runs its program and calls what it comes to (reactor program spec, Decisions 2 to
    /// 5), in declaration order, so the second of two sees what the first has just called and they never
    /// both make the same metal.
    /// <para>
    /// What it makes for a need is <b>no order's</b>: a job is minted for the batch alone, in the registry
    /// and in no queue, its hauls name no order, and it is forgotten when the batch is let go
    /// (<see cref="SendHome"/>). Giving it to the order that needed it most would tie the metal to an order
    /// again, and a cancel of that order would scrap what three others wait for. A stock order's job is its
    /// own order's, and holding or cancelling it works as for a factory's.
    /// </para>
    /// </summary>
    private void CallReactor(FacilityInstance reactor, IReadOnlyDictionary<ExecutorId, RoomList.First> firsts)
    {
        var decision = Decide(reactor, firsts, null, null);
        if (decision.Kits == 0)
        {
            CannotMake(reactor, decision, firsts, null);
            return;
        }

        var job = decision.StockJob;
        if (job is null)
        {
            job = new TaskInstance
            {
                Id = State.Tasks.Mint(),
                Script = new TaskScript(new Produce(decision.Recipe!.Id, decision.Kits)),
                ExecutorId = reactor.Id,
                EnqueuedAtTick = State.Clock.Tick,
            };
            State.Tasks.Add(job);
        }

        CallKits(
            reactor, job, decision.Recipe!, decision.Kits, HaulLine(State.Vessel.Hold, reactor.LocalStorage)!,
            State.Orders.Owning(job.Id)?.Id);
    }

    /// <summary>
    /// What a reactor's program comes to now (<see cref="ReactorCall.Decide"/>), for its first stock order's
    /// job, and no kits when no built line reaches it. The call, the forecast and the snapshot all ask here.
    /// </summary>
    private ReactorDecision Decide(
        FacilityInstance reactor, IReadOnlyDictionary<ExecutorId, RoomList.First> firsts,
        IReadOnlyDictionary<ItemId, long>? spoken, IReadOnlyDictionary<ItemId, long>? promised)
    {
        var decision = _reactors.Decide(reactor, firsts.GetValueOrDefault(reactor.Id).Job, spoken, promised);
        return decision.Kits > 0 && HaulLine(State.Vessel.Hold, reactor.LocalStorage) is null
            ? decision with { Kits = 0 }
            : decision;
    }

    /// <summary>
    /// Why a reactor called nothing (reactor program spec, Decision 6). A recipe it chose is locked, or
    /// cannot be called as a factory's kit cannot (<see cref="Refused"/>). With none chosen it lacks the
    /// first thing its program looked for, and help is coming when any of them is, because any one would do.
    /// With nothing looked for, nothing is needed, and it says so unless goods in it cannot go home or its
    /// only stock orders are held.
    /// </summary>
    private void CannotMake(
        FacilityInstance reactor, ReactorDecision decision, IReadOnlyDictionary<ExecutorId, RoomList.First> firsts,
        IReadOnlyDictionary<ItemId, long>? spoken)
    {
        if (decision.Recipe is { } recipe)
        {
            if (IsUnlocked(recipe.Id))
            {
                Refused(reactor, recipe, spoken);
            }
            else
            {
                SetWait(reactor, RoomWait.RecipeLocked);
            }
        }
        else if (decision.Unmet.Count > 0)
        {
            var first = decision.Unmet[0];
            SetWait(reactor, RoomWait.MissingMaterial,
                new ItemAmount(first.Item, first.Quantity - FreeBeside(first.Item, spoken)),
                decision.Unmet.Any(u => SomebodyMakes(reactor, u.Item)));
        }
        else
        {
            SetWait(reactor, GoodsCannotGoHome(reactor) ? RoomWait.StorageFull
                : firsts.GetValueOrDefault(reactor.Id).OnlyHeld ? RoomWait.OrdersHeld : RoomWait.NothingNeeded);
        }
    }

    /// <summary>
    /// Every empty reactor asked what it would call, in declaration order, changing nothing:
    /// <paramref name="spoken"/> grows by what each would take from storage, as the call's hauls would set it
    /// aside, and a second tally by what each would make, as its batch would count toward need. Each is told
    /// to <paramref name="reactor"/> before its own share is added.
    /// </summary>
    private void ForecastReactors(
        IReadOnlyDictionary<ExecutorId, RoomList.First> firsts, Dictionary<ItemId, long> spoken,
        Action<FacilityInstance, ReactorDecision>? reactor)
    {
        var promised = new Dictionary<ItemId, long>();
        foreach (var facility in State.Vessel.Facilities)
        {
            if (!ReadyForNeed(facility))
            {
                continue;
            }

            var decision = Decide(facility, firsts, spoken, promised);
            reactor?.Invoke(facility, decision);
            if (decision is { Kits: > 0 and var kits, Recipe: { } recipe })
            {
                foreach (var input in recipe.Inputs)
                {
                    spoken[input.Item] = spoken.GetValueOrDefault(input.Item) + (long)kits * input.Quantity;
                }

                var made = recipe.Output;
                promised[made.Item] = promised.GetValueOrDefault(made.Item) + (long)kits * made.Quantity;
            }
        }
    }

    /// <summary>
    /// What each empty reactor would call as the world stands, for the snapshot: the recipe its program came
    /// to, what it looked for and did not find, and what it will read once it has called.
    /// </summary>
    private IReadOnlyDictionary<ExecutorId, ReactorDecision> ReactorReadings()
    {
        var readings = new Dictionary<ExecutorId, ReactorDecision>();
        ForecastReactors(RoomList.Of(State), new Dictionary<ItemId, long>(), (reactor, decision) =>
            readings[reactor.Id] = decision.Kits > 0
                ? decision with { OnceCalled = SetUpWait(reactor, decision.Recipe!) }
                : decision);
        return readings;
    }

    /// <summary>
    /// The hold's free stock of an item less what <paramref name="spoken"/> says the call's order has
    /// already given to a room or a delivery before this one: the call's own measure of what is left
    /// (<see cref="ReadRooms"/>). With no tally it is the free stock, which the call itself reads.
    /// </summary>
    private long FreeBeside(ItemId item, IReadOnlyDictionary<ItemId, long>? spoken) =>
        _orders.Free(item) - (spoken is not null && spoken.TryGetValue(item, out var taken) ? taken : 0);

    /// <summary>
    /// How many whole kits a room would call for its job now, changing nothing: the program's kits cut
    /// to the runs the job has left, then to the whole kits free in storage, then to the most that fit
    /// beside what is in the room with one run's output; none when no built line reaches the room.
    /// <see cref="Call"/> calls them, and <see cref="ReadRooms"/> reads a room that has yet to call, with
    /// <paramref name="spoken"/> the stock the rooms and deliveries before it in the call's order would take
    /// (null in the call itself, where each call has already set its stock aside).
    /// </summary>
    private int KitsToCall(
        FacilityInstance room, TaskInstance job, SchematicDefinition schematic, IReadOnlyDictionary<ItemId, long>? spoken,
        out TransportInstance? line)
    {
        var runsLeft = RoomList.RunsLeft(job);
        var readings = new RoomReadings(_storage, room, schematic, runsLeft);
        // Never another program in its place (final fix wave, item 5): the catalog's first one ran here in
        // silence. A save naming a program the catalog lacks is refused at load and SetRoomProgram refuses
        // one, so reaching this is a state built wrong, and the call stops rather than run a program the
        // player never chose.
        var program = (room.Program is { } chosen ? Catalog.Program(chosen) : null)
            ?? throw new InvalidOperationException(
                $"Room '{room.Id}' runs program '{room.Program}', which the catalog does not hold.");

        long kits = Math.Min(ProgramRunner.KitsToCall(program, room.BatchRuns, readings), runsLeft);
        foreach (var input in schematic.Inputs)
        {
            kits = Math.Min(kits, FreeBeside(input.Item, spoken) / input.Quantity);
        }

        line = HaulLine(State.Vessel.Hold, room.LocalStorage);
        return kits > 0 && line is not null ? readings.MostThatFit((int)kits) : 0;
    }

    /// <summary>
    /// Reads every room as it stands, after an accepted command and before its snapshot (Task 12, D),
    /// changing nothing but the readings. Only a tick set a reading before, so a cancel pressed while
    /// the game was paused left a room reading WORKING beside no jobs and the Scrap of the run it had
    /// just lost, and an order placed then left NO ORDERS beside the job, until time ran again. Each room
    /// reads as its own step would leave it: Scrap waiting; a run in hand keeps its reading (working, or
    /// no power, which only a tick's grant can change); a batch waits for its kit or on a full storage, or
    /// changes over; a room with no job, or only held ones, says so.
    /// <para>
    /// A room with a job it has yet to call for is read in the call's own order, walked by the same code
    /// (<see cref="InCallOrder"/>: orders by rank, each order's rooms in declaration order, then that
    /// order's delivery), with a tally of the free stock the rooms and deliveries before it would take, by
    /// the call's own arithmetic (<see cref="KitsToCall"/>, <see cref="DeliveryToSend"/>). So of two rooms
    /// wanting the last kit the lower reads what it lacks now, as the next tick's call will leave it (fix
    /// round 1, item 1); one the call would serve reads what <see cref="SetUp"/> will leave it, waiting
    /// for its kit or changing over. Nothing is called, set aside or counted. The tally's sum (kits times
    /// each input's quantity, and a delivery's quantity) is what the call's hauls set aside; it is not
    /// shared code, so <c>ChangingYourMindTests.ACommandWhilePaused_ReadsEveryRoomAsTheNextTickWill_UnlessTheTickMovesItOn</c>
    /// is what fails if the two drift: in each of its worlds the reading a command leaves must be the
    /// next tick's wherever the tick did not move the room on.
    /// </para>
    /// <para>
    /// No time share is counted: utilization is recorded once a tick, after the room's step, which sets
    /// every room's reading again before it is counted, so a reading made here never reaches a share or
    /// moves the simulation.
    /// </para>
    /// </summary>
    private void ReadRooms()
    {
        var firsts = RoomList.Of(State);
        foreach (var room in State.Vessel.Facilities)
        {
            if (!room.Built || !IsRoom(room))
            {
                continue;
            }

            if (room.PendingScrap > 0)
            {
                SetWait(room, room.SwitchOverRemaining > 0 ? RoomWait.ChangingOver
                    : GoodsCannotGoHome(room) ? RoomWait.StorageFull : RoomWait.GoodsLeaving);
            }
            else if (CurrentOf(room) is { RunActive: true } or { RunAwaitingDeposit: true })
            {
                continue;
            }
            else if (room.Batch is { } batch)
            {
                SetWait(room, room.SwitchOverRemaining > 0 ? RoomWait.ChangingOver
                    : CallCannotLoad(room, batch) && GoodsCannotGoHome(room) ? RoomWait.StorageFull : RoomWait.WaitingForDelivery);
            }
            else if (!IsReactor(room) && (!firsts.TryGetValue(room.Id, out var first) || first.Job is null))
            {
                SetWait(room, room.SwitchOverRemaining > 0 ? RoomWait.ChangingOver
                    : GoodsCannotGoHome(room) ? RoomWait.StorageFull
                    : firsts.TryGetValue(room.Id, out var held) && held.OnlyHeld ? RoomWait.OrdersHeld : RoomWait.NoOrders);
            }
        }

        ForecastCall(
            firsts,
            (reactor, decision, spoken) =>
            {
                if (decision.Kits > 0)
                {
                    SetWait(reactor, SetUpWait(reactor, decision.Recipe!));
                    return;
                }

                CannotMake(reactor, decision, firsts, spoken);
                if (reactor.SwitchOverRemaining > 0)
                {
                    SetWait(reactor, RoomWait.ChangingOver);
                }
            },
            (room, schematic, kits, spoken) =>
            {
                if (kits == 0)
                {
                    // Refused, the room calls nothing, and a changeover under way goes on through the
                    // tick, which reads it (StepRoom).
                    Refused(room, schematic, spoken);
                    if (room.SwitchOverRemaining > 0)
                    {
                        SetWait(room, RoomWait.ChangingOver);
                    }

                    return;
                }

                // Called, the room reads what SetUp will leave: a changeover taken over or started, or
                // none, when the call goes back to the recipe the room is still set up for, which abandons
                // one under way (fix round 2, item 1: it read CHANGING OVER here and the tick then read
                // WAITING FOR DELIVERY).
                SetWait(room, SetUpWait(room, schematic));
            },
            delivery: null);
    }

    /// <summary>
    /// The next call walked without making it: the reactors first (<see cref="ForecastReactors"/>), then in
    /// the call's own order (<see cref="InCallOrder"/>), each
    /// empty room with a first job is told the kits it would call (<see cref="KitsToCall"/>) beside the
    /// stock the rooms and deliveries before it would take, and each order's delivery is told that stock
    /// before its own share (<see cref="DeliveryToSend"/>) is counted. Nothing is called, set aside or
    /// counted in the world. <see cref="ReadRooms"/> reads the rooms by it and
    /// <see cref="DeliveryReadings"/> the deliveries (final fix wave, item 1), so the two readings walk one
    /// tally and cannot each keep a copy that drifts from the other's or from the call's.
    /// </summary>
    private void ForecastCall(
        IReadOnlyDictionary<ExecutorId, RoomList.First> firsts,
        Action<FacilityInstance, ReactorDecision, IReadOnlyDictionary<ItemId, long>>? reactor,
        Action<FacilityInstance, SchematicDefinition, int, IReadOnlyDictionary<ItemId, long>>? room,
        Action<Order, IReadOnlyDictionary<ItemId, long>>? delivery)
    {
        var spoken = new Dictionary<ItemId, long>();
        ForecastReactors(firsts, spoken, (asked, decision) => reactor?.Invoke(asked, decision, spoken));
        InCallOrder(
            firsts,
            (facility, job, order) =>
            {
                var schematic = Catalog.Schematics.Get(job.Produce.Schematic);
                var kits = KitsToCall(facility, job, schematic, spoken, out _);
                room?.Invoke(facility, schematic, kits, spoken);
                foreach (var input in schematic.Inputs)
                {
                    spoken[input.Item] = spoken.GetValueOrDefault(input.Item) + (long)kits * input.Quantity;
                }
            },
            order =>
            {
                delivery?.Invoke(order, spoken);
                if (DeliveryToSend(order, spoken, out _, out _) is > 0 and var sent)
                {
                    spoken[order.Goal.Item] = spoken.GetValueOrDefault(order.Goal.Item) + sent;
                }
            });
    }

    /// <summary>
    /// The snapshot an accepted command leaves: every room read as it then is (<see cref="ReadRooms"/>),
    /// then the snapshot built. Every command method ends with it, and <see cref="Execute"/>'s net too.
    /// </summary>
    private WorldSnapshot AfterCommand()
    {
        ReadRooms();
        return BuildSnapshot();
    }

    /// <summary>
    /// Sets a room up for the recipe of the job it has just called for. A room already set up for it
    /// starts at once; one set up for another starts its changeover now, so the kits travel while it
    /// re-tools.
    /// <para>
    /// A hold or a cancel can let a batch go while its changeover is under way (Decision 9), and the
    /// changeover goes on, since a room half re-tooled is a fact. A call that finds one under way toward
    /// the same recipe takes it over and does not start it again, or a hold released a few ticks later
    /// would charge the full 60 ticks twice. One toward another recipe is given up for the call's: back
    /// toward the recipe the room is still set up for costs nothing, because <see cref="FacilityInstance.Configured"/>
    /// moves only when a changeover ends, and toward a third starts afresh.
    /// </para>
    /// </summary>
    private void SetUp(FacilityInstance room, TaskInstance job, SchematicDefinition schematic)
    {
        if (TakesOverChangeover(room, schematic))
        {
            room.SwitchTarget = job.Id;
            SetWait(room, RoomWait.ChangingOver);
            return;
        }

        if (NeedsChangeover(room, schematic))
        {
            room.SwitchOverRemaining = SwitchOverTicks(room);
            room.SwitchTarget = job.Id;
            SetWait(room, RoomWait.ChangingOver);
            return;
        }

        room.SwitchOverRemaining = 0;
        room.SwitchTarget = null;
        room.Configured = schematic.Id;
        SetWait(room, RoomWait.WaitingForDelivery);
    }

    /// <summary>A changeover under way toward the recipe a call is for, which the call takes over.</summary>
    private bool TakesOverChangeover(FacilityInstance room, SchematicDefinition schematic) =>
        room.SwitchOverRemaining > 0
        && room.SwitchTarget is { } target
        && State.Tasks.Task(target)?.Produce.Schematic == schematic.Id;

    /// <summary>A room set up for another recipe, which a call for this one starts a changeover in.</summary>
    private bool NeedsChangeover(FacilityInstance room, SchematicDefinition schematic) =>
        room.Configured is { } configured && configured != schematic.Id && SwitchOverTicks(room) > 0;

    /// <summary>What <see cref="SetUp"/> leaves a room reading once it has called for this recipe.</summary>
    private RoomWait SetUpWait(FacilityInstance room, SchematicDefinition schematic) =>
        TakesOverChangeover(room, schematic) || NeedsChangeover(room, schematic) ? RoomWait.ChangingOver : RoomWait.WaitingForDelivery;

    /// <summary>
    /// Every room making a batch for one of <paramref name="order"/>'s jobs stops calling the rest of it
    /// (Decision 9's hold and cancel share this): the batch's kits drop to the runs started, the one in
    /// progress included, and each of its calls is cut to what it has loaded (<see cref="CutCalls"/>).
    /// A cancel then scraps a factory's run being made (<see cref="ScrapRun"/>). A batch with no run left
    /// in hand is let go at once, so the room is empty from the next call and never reads as waiting
    /// for a delivery it no longer wants; one with a run in hand is let go when that run is down, as
    /// any batch is.
    /// <para>
    /// Nothing is moved here. Sending home takes it from there by its one rule, since what the batch no
    /// longer needs is everything not used by a run started: kits in the room, and cargo still on the
    /// line once it lands.
    /// </para>
    /// </summary>
    private void LetGoOfBatches(Order order, bool scrapRuns)
    {
        foreach (var room in State.Vessel.Facilities)
        {
            if (room.Batch is not { } batch || !order.Jobs.Contains(batch.Job))
            {
                continue;
            }

            batch.Kits = batch.Started;
            CutCalls(batch.Job);
            if (scrapRuns)
            {
                ScrapRun(room);
            }

            if (CurrentOf(room) is not { RunActive: true } and not { RunAwaitingDeposit: true })
            {
                room.Batch = null;
            }
        }
    }

    /// <summary>
    /// Stops a factory's run being made and turns its inputs into Scrap of their weight, waiting in the
    /// room until it can be put down (Decision 9). Only a factory's run: a reactor's product is a raw
    /// material storage always takes, so it finishes; and a run already made and waiting to be put down
    /// is finished goods, not work in progress, so it stays. A vessel whose content names no Scrap item
    /// has nothing to turn the run into, and the run finishes too rather than its inputs vanishing.
    /// The energy the run drew is spent.
    /// </summary>
    private void ScrapRun(FacilityInstance room)
    {
        if (Archetype(room).Type != FacilityType.Factory
            || Catalog.Scrap is null
            || CurrentOf(room) is not { RunActive: true, RunAwaitingDeposit: false } run)
        {
            return;
        }

        foreach (var input in Catalog.Schematics.Get(run.Produce.Schematic).Inputs)
        {
            room.PendingScrap += Catalog.Item(input.Item)!.WeightOf(input.Quantity);
        }

        run.RunActive = false;
        run.WorkDoneThisRun = 0;
        run.EnergyChargedThisRun = 0;
        room.Current = null;
    }

    /// <summary>
    /// Puts the Scrap a cancel left in a room down in it, when it fits with every cargo aboard counted,
    /// for the room to send home by its ordinary rule (Decision 9: Scrap travels through storage). Until
    /// it fits the room is not empty and calls nothing, and says why: storage full when goods in the room
    /// cannot go home for want of room there, which is what keeps the room full, and goods leaving while
    /// they are on their way out. The tick it is put down reads as goods leaving, which it now is.
    /// </summary>
    private void PutDownScrap(FacilityInstance room)
    {
        var scrap = new ItemAmount(Catalog.Scrap!.Value, room.PendingScrap);
        if (_storage.Fits(room.LocalStorage, new[] { scrap }, countAboard: true))
        {
            _storage.Deposit(room.LocalStorage, scrap.Item, scrap.Quantity);
            room.PendingScrap = 0;
            SetWait(room, RoomWait.GoodsLeaving);
            return;
        }

        SetWait(room, GoodsCannotGoHome(room) ? RoomWait.StorageFull : RoomWait.GoodsLeaving);
    }

    /// <summary>
    /// Why a room called nothing. Missing material names the first input storage's free stock cannot
    /// make one kit of, at what the kit still lacks, and says whether anything will bring it. Every
    /// input free and still nothing called means the kit does not fit beside what is in the room, which
    /// is goods that must leave first: storage full when one of them cannot go home now for want of room
    /// there (<see cref="GoodsCannotGoHome"/>), and goods leaving otherwise, because a room making room
    /// in the ordinary way is not at fault and a player told storage is full would look for a fault
    /// and not find one. A room with no built line from storage, which content gives no planned room,
    /// reads as missing its first input, since none of it can arrive.
    /// </summary>
    private void Refused(FacilityInstance room, SchematicDefinition schematic, IReadOnlyDictionary<ItemId, long>? spoken = null)
    {
        var line = HaulLine(State.Vessel.Hold, room.LocalStorage);
        foreach (var input in schematic.Inputs)
        {
            var free = FreeBeside(input.Item, spoken);
            if (line is null || free < input.Quantity)
            {
                var lacks = line is null ? input.Quantity : input.Quantity - free;
                SetWait(room, RoomWait.MissingMaterial, new ItemAmount(input.Item, lacks), SomebodyMakes(room, input.Item));
                return;
            }
        }

        SetWait(room, GoodsCannotGoHome(room) ? RoomWait.StorageFull : RoomWait.GoodsLeaving);
    }

    /// <summary>
    /// Whether goods a room has sent home cannot go now for want of room at their home: an item with
    /// some of it still in the room and leaving (<see cref="StorageMath.Leaving"/>), whose home (its
    /// hangar for a bot, else storage) has no room a haul may load into. That, and nothing weaker, is
    /// what <see cref="RoomWait.StorageFull"/> names. A home with room left, however little, takes some
    /// of them this tick, so the room is still making room and storage is not what stops it.
    /// </summary>
    private bool GoodsCannotGoHome(FacilityInstance room)
    {
        var buffer = room.LocalStorage;
        foreach (var stored in State.Vessel.Storages.First(s => s.Id == buffer).Stock)
        {
            if (stored.Amount > 0
                && _storage.Leaving(buffer, stored.Item) > 0
                && _storage.RoomForHaul(_orders.HangarFor(stored.Item) ?? State.Vessel.Hold, stored.Item) == 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a batch's own call has a kit still to load and no room in the room to load it into
    /// (<see cref="StorageMath.RoomForHaul"/>, the measure its line loads by).
    /// </summary>
    private bool CallCannotLoad(FacilityInstance room, Batch batch)
    {
        foreach (var task in State.Tasks.All)
        {
            if (!task.IsFinished
                && task.Purpose == HaulPurpose.Call
                && task.ForJob == batch.Job
                && task.Script.Action is Transfer { Quantity: { } quantity } transfer
                && transfer.To == room.LocalStorage
                && task.LoadedQuantity < quantity
                && _storage.RoomForHaul(transfer.To, transfer.Item) == 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether help is coming for an item a room lacks (Decision 6: the room "says whether help is
    /// coming"), which is whether some of it will reach storage without the player: a built passive
    /// source set up for it (the extractor's hydrogen); an unfinished order not held with a job left that
    /// makes it; a reactor whose program makes it and that is not itself stuck (<see cref="IsStuck"/>), which
    /// comes to it once what its program puts first is made; or some of it already made and on its way to
    /// storage (<see cref="OnItsWayToStorage"/>).
    /// Any amount counts, as any job with a run left does: when what lands is not enough, the reading
    /// turns false by itself. A held order's jobs are passed over, so it is making nothing until it is
    /// released. A job in the waiting room itself is passed over too: it sits behind the job that waits,
    /// and a room never skips its first job, so it cannot run first and would read as help that never
    /// comes.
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
    private bool SomebodyMakes(FacilityInstance? waiting, ItemId item)
    {
        if (_orders.IsMadePassively(item))
        {
            return true;
        }

        foreach (var order in State.Orders.Ranked)
        {
            if (order.Held)
            {
                continue;
            }

            foreach (var id in order.Jobs)
            {
                if (State.Tasks.Task(id) is { IsFinished: false } job
                    && job.ExecutorId != waiting?.Id
                    && RoomList.RunsLeft(job) > 0
                    && Catalog.Schematics.Get(job.Produce.Schematic).Output.Item == item)
                {
                    return true;
                }
            }
        }

        foreach (var reactor in State.Vessel.Facilities)
        {
            if (reactor.Built && IsReactor(reactor) && reactor != waiting && !IsStuck(reactor) && _reactors.CanMake(reactor, item))
            {
                return true;
            }
        }

        return OnItsWayToStorage(item);
    }

    /// <summary>
    /// A reactor nothing will get moving without the player: it lacks material nobody brings, or its
    /// program has come to a recipe the campaign has not unlocked. The lines after the one it stopped at are
    /// not tried, so it is no help to a factory waiting for what they would make either.
    /// </summary>
    private static bool IsStuck(FacilityInstance reactor) =>
        reactor.Wait == RoomWait.RecipeLocked || (reactor.Wait == RoomWait.MissingMaterial && !reactor.SomebodyIsMakingIt);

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
        if (item == Catalog.Scrap && State.Vessel.Facilities.Any(f => f.PendingScrap > 0))
        {
            return true;
        }

        foreach (var room in State.Vessel.Facilities)
        {
            if (room.Built && IsRoom(room) && _storage.SendingHome(room).Any(g => g.Item == item))
            {
                return true;
            }
        }

        var hold = State.Vessel.Hold;
        foreach (var task in State.Tasks.All)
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
                && Catalog.Schematics.Get(task.Produce.Schematic).Output.Item == item)
            {
                return true;
            }

            if (task.IsTransfer && task.Transfer.Item == item && _storage.CallGoingHome(task))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A room's own step, in production's place: a changeover counts down; Scrap a cancel left is put
    /// down (<see cref="PutDownScrap"/>); a run whose output would not fit tries again to put it down; a run in progress works; and otherwise the next kit of its batch,
    /// once it is all in the room, starts a run and works it the same tick. A run's kit is the whole of
    /// one run's inputs present and not already sent home. A room with no batch keeps what the call said,
    /// except that goods the call read as able to go home and that transport then left with no room at
    /// home are storage full.
    /// A kit not yet in the room is waiting for delivery, unless its call cannot load for want of room in
    /// the room while goods there cannot go home for want of room at theirs: then nothing is on its way,
    /// and the room is stopped by storage being full.
    /// </summary>
    private void StepRoom(FacilityInstance room)
    {
        room.BlockReason = null;

        if (room.SwitchOverRemaining > 0)
        {
            room.SwitchOverRemaining--;
            if (room.SwitchOverRemaining == 0)
            {
                if (room.SwitchTarget is { } target && State.Tasks.Task(target) is { } job)
                {
                    room.Configured = job.Produce.Schematic;
                }

                room.SwitchTarget = null;
            }

            SetWait(room, RoomWait.ChangingOver);
            return;
        }

        if (room.PendingScrap > 0)
        {
            PutDownScrap(room);
            return;
        }

        if (CurrentOf(room) is { RunAwaitingDeposit: true } holding)
        {
            if (PutDown(room, holding))
            {
                SetWait(room, RoomWait.None);
            }

            return;
        }

        if (CurrentOf(room) is { RunActive: true } running)
        {
            WorkRun(room, running);
            return;
        }

        room.Current = null;
        if (room.Batch is not { } batch)
        {
            // The call phase read this room before any line loaded. Room in storage it saw for goods
            // going home can be taken by a line declared before theirs the same tick (the extractor's
            // hydrogen, into room an eject opened), and the goods then do not leave. What the player
            // reads is what the tick left, so a room that said it had no job, only held ones, or goods
            // leaving says storage is full when, after transport, they cannot go home (Stocked seed 605).
            // A StorageFull the call read stays so for the tick, even if transport has since made room.
            var wait = room.Wait is RoomWait.NoOrders or RoomWait.OrdersHeld or RoomWait.NothingNeeded or RoomWait.GoodsLeaving && GoodsCannotGoHome(room)
                ? RoomWait.StorageFull
                : room.Wait;
            SetWait(room, wait, room.Missing, room.SomebodyIsMakingIt);
            return;
        }

        if (batch.Started < batch.Kits && State.Tasks.Task(batch.Job) is { } next && KitInRoom(room, next))
        {
            StartRun(room, next, batch);
            return;
        }

        SetWait(room, CallCannotLoad(room, batch) && GoodsCannotGoHome(room) ? RoomWait.StorageFull : RoomWait.WaitingForDelivery);
    }

    /// <summary>Whether one run's inputs are all in the room, not counting what is already on its way home.</summary>
    private bool KitInRoom(FacilityInstance room, TaskInstance job)
    {
        foreach (var input in Catalog.Schematics.Get(job.Produce.Schematic).Inputs)
        {
            if (Available(room.LocalStorage, input.Item) - _storage.Leaving(room.LocalStorage, input.Item) < input.Quantity)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Starts a run of a room's job from the kit in the room, and works it this tick. The first run of
    /// an order's job is the one event a job's start writes; a reactor's batch for a need writes none, here
    /// or when it is made, because it is no job the player gave anyone and one would come every few minutes.
    /// </summary>
    private void StartRun(FacilityInstance room, TaskInstance job, Batch batch)
    {
        foreach (var input in Catalog.Schematics.Get(job.Produce.Schematic).Inputs)
        {
            _storage.Withdraw(room.LocalStorage, input.Item, input.Quantity);
        }

        room.Current = job.Id;
        job.RunActive = true;
        job.WorkDoneThisRun = 0;
        job.EnergyChargedThisRun = 0;
        job.State = TaskState.Running;
        job.LastReason = null;
        job.PostponedAtTick = null;
        job.RecordAttempt(State.Clock.Tick, TaskAttemptOutcome.Started, null);
        batch.Started++;

        if (job.FirstStartedAtTick is null)
        {
            job.FirstStartedAtTick = State.Clock.Tick;
            if (State.Orders.Owning(job.Id) is not null)
            {
                Emit(EventCategory.Production, EventCode.JobStarted, room.Id.Value, new Dictionary<string, long>
                {
                    ["task"] = job.Id.Value,
                    ["runs"] = job.Produce.Runs ?? 0,
                });
            }
        }

        WorkRun(room, job);
    }

    /// <summary>
    /// One tick of a room's run, powered by the same rule as every run (<see cref="PowerRefused"/>), and
    /// its output put down when its effort is done.
    /// </summary>
    private void WorkRun(FacilityInstance room, TaskInstance job)
    {
        var effort = Catalog.Schematics.Get(job.Produce.Schematic).EffortPerRun.Value;
        var charge = RunCharge(room, job, out var work, out var targetTotal);
        if (PowerRefused(job, charge) is not null)
        {
            _starvedThisTick = true;
            PostponeTask(room.Id, job, PostponeReason.InsufficientEnergy, EventCategory.Power);
            SetWait(room, RoomWait.NoPower);
            return;
        }

        Work(room, job, charge, work, targetTotal);
        SetWait(room, RoomWait.None);

        if (job.WorkDoneThisRun >= effort)
        {
            PutDown(room, job);
        }
    }

    /// <summary>
    /// Puts a finished run's output down in the room, when it fits with every cargo aboard counted, and
    /// finishes the job with its last run. The call kept room for one output, so this fits in play;
    /// until it does, the room waits on a full room. A job is never retired: it is forgotten only with
    /// its order (<see cref="OrderBook"/>).
    /// </summary>
    private bool PutDown(FacilityInstance room, TaskInstance job)
    {
        var output = Catalog.Schematics.Get(job.Produce.Schematic).Output;
        if (!_storage.Fits(room.LocalStorage, new[] { output }, countAboard: true))
        {
            job.RunAwaitingDeposit = true;
            PostponeTask(room.Id, job, PostponeReason.DestinationFull, EventCategory.Production);
            SetWait(room, RoomWait.StorageFull);
            return false;
        }

        _storage.Deposit(room.LocalStorage, output.Item, output.Quantity);
        job.RunActive = false;
        job.RunAwaitingDeposit = false;
        job.WorkDoneThisRun = 0;
        job.EnergyChargedThisRun = 0;
        job.CompletedRuns++;
        job.RecordAttempt(State.Clock.Tick, TaskAttemptOutcome.RunCompleted, null);
        room.Current = null;

        if (job.Produce.Runs is { } runs && job.CompletedRuns >= runs)
        {
            job.State = TaskState.Complete;
            job.CompletedAtTick = State.Clock.Tick;
            job.RecordAttempt(State.Clock.Tick, TaskAttemptOutcome.Completed, null);
            if (State.Orders.Owning(job.Id) is not null)
            {
                Emit(EventCategory.Production, EventCode.JobFinished, room.Id.Value,
                    new Dictionary<string, long> { ["task"] = job.Id.Value });
            }
        }
        else if (State.Orders.Owning(job.Id) is { State: OrderState.Cancelled })
        {
            // The run a cancel let finish (Decision 9) was the job's last. Quietly: JobFinished says a
            // job was made in full, and a cancelled one only stopped.
            job.State = TaskState.Complete;
            job.CompletedAtTick = State.Clock.Tick;
        }

        return true;
    }

    /// <summary>
    /// Sends home what each room no longer needs (Decision 5, rule 2), then lets go of a batch whose
    /// runs are all made. Per item, in the room's stock order: what is in the room and not already
    /// leaving, plus what is on its way in, less what the batch's runs not yet started still need,
    /// never more than what is in the room and not already leaving. A bot goes to its hangar and
    /// everything else to storage, each on the fastest built line, carrying the batch's job and order
    /// so a bot's arrival counts as its order's delivery.
    /// <para>
    /// A reactor's batch for a need is no order's, and its job is forgotten here, as the batch is let go:
    /// nothing else names it, and a registry that kept one for every load of metal would grow without end.
    /// Its returns name no job, because they are still on their way when it goes.
    /// </para>
    /// </summary>
    private void SendHome()
    {
        foreach (var room in State.Vessel.Facilities)
        {
            if (!room.Built || !IsRoom(room))
            {
                continue;
            }

            var buffer = room.LocalStorage;
            var batch = room.Batch;
            var order = batch is null ? null : State.Orders.Owning(batch.Job);

            foreach (var stored in State.Vessel.Storages.First(s => s.Id == buffer).Stock.ToList())
            {
                var send = _storage.ToSendHome(room, stored.Item);
                var home = _orders.HangarFor(stored.Item) ?? State.Vessel.Hold;
                if (send > 0 && HaulLine(buffer, home) is { } line)
                {
                    Haul(line, HaulPurpose.Return, new ItemAmount(stored.Item, send), buffer, home, order is null ? null : batch?.Job, order?.Id);
                }
            }

            if (batch is not null && batch.Started >= batch.Kits
                && CurrentOf(room) is not { RunActive: true } and not { RunAwaitingDeposit: true })
            {
                room.Batch = null;
                if (order is null)
                {
                    State.Tasks.Forget(batch.Job);
                }
            }
        }
    }

    /// <summary>
    /// Completes every unfinished order whose work is done (Decisions 1 and 7): its jobs finished, no
    /// room's batch for them, and no haul still carrying for it. A storage order with jobs is then done,
    /// its goods home; one with none, which planning left for mined or passively made material, is done
    /// once storage's free stock covers its goal. An order delivering elsewhere is done once what has
    /// arrived there covers its goal.
    /// </summary>
    private void CompleteOrders()
    {
        foreach (var order in State.Orders.Ranked.ToList())
        {
            if (IsDone(order))
            {
                FinishOrder(order, OrderState.Complete);
            }
        }
    }

    private bool IsDone(Order order)
    {
        foreach (var id in order.Jobs)
        {
            if (State.Tasks.Task(id) is { IsFinished: false })
            {
                return false;
            }
        }

        foreach (var room in State.Vessel.Facilities)
        {
            if (room.Batch is { } batch && order.Jobs.Contains(batch.Job))
            {
                return false;
            }
        }

        foreach (var task in State.Tasks.All)
        {
            if (!task.IsFinished && task.ForOrder == order.Id)
            {
                return false;
            }
        }

        return DeliversTo(order) is null
            ? order.Jobs.Count > 0 || _orders.Free(order.Goal.Item) >= order.Goal.Quantity
            : order.Delivered >= order.Goal.Quantity;
    }

    /// <summary>
    /// Says why a room is not working, or that it is, and the status and reason the shell's executor
    /// readings take from it: the card and the status bar read <see cref="ExecutorStatus"/> and
    /// <see cref="FacilityInstance.BlockReason"/> through <c>ExecutorCondition</c>, so each wait is given
    /// the reading closest to it. Waiting for delivery and goods leaving name no postpone reason: the room
    /// is short of nothing, its kit is coming in or its goods are going home, and the reading for a full
    /// destination would name the fault the goods-leaving wait exists to deny. Both read
    /// InsufficientInputMaterial, saved and on the snapshot, which told any reader of the executor's reason
    /// that the room lacked input it had called (final fix wave, item 3). Only material missing names it.
    /// A room's status stays AllQueuedTasksBlocked with no reason, which nothing reads by its reason: the
    /// card reads the room's wait (<c>ExecutorCondition</c>) and utilization counts it by its wait
    /// (<see cref="UtilizationWindow.CategoryOf(RoomWait)"/>).
    /// </summary>
    private static void SetWait(FacilityInstance room, RoomWait wait, ItemAmount? missing = null, bool somebodyIsMakingIt = false)
    {
        room.Wait = wait;
        room.Missing = wait == RoomWait.MissingMaterial ? missing : null;
        room.SomebodyIsMakingIt = wait == RoomWait.MissingMaterial && somebodyIsMakingIt;
        (room.Status, room.BlockReason) = wait switch
        {
            RoomWait.None => (ExecutorStatus.RunningTask, (PostponeReason?)null),
            RoomWait.NoOrders or RoomWait.NothingNeeded or RoomWait.RecipeLocked => (ExecutorStatus.NoTasksQueued, null),
            RoomWait.ChangingOver => (ExecutorStatus.SwitchingOver, null),
            RoomWait.OrdersHeld => (ExecutorStatus.AllQueuedTasksBlocked, PostponeReason.SafetyLock),
            RoomWait.WaitingForDelivery or RoomWait.GoodsLeaving => (ExecutorStatus.AllQueuedTasksBlocked, null),
            RoomWait.MissingMaterial => (ExecutorStatus.AllQueuedTasksBlocked, PostponeReason.InsufficientInputMaterial),
            RoomWait.StorageFull => (ExecutorStatus.AllQueuedTasksBlocked, PostponeReason.DestinationFull),
            RoomWait.NoPower => (ExecutorStatus.AllQueuedTasksBlocked, PostponeReason.InsufficientEnergy),
            _ => throw new ArgumentOutOfRangeException(nameof(wait), wait, "A room wait with no reading."),
        };
    }
}
