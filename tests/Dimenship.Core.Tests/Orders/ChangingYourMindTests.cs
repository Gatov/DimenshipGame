using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Programs;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// Holding and cancelling an order (room programs spec, Decisions 2 and 9). A hold loses nothing: the
/// run in progress finishes and the rest of the batch goes back. A cancel sends back everything not
/// used, keeps what was finished, and turns a factory's run in progress into Scrap weighing its inputs;
/// a reactor's run finishes instead. Material is weighed at every tick (<see cref="MaterialLedger"/>),
/// so nothing a hold or a cancel moves can appear or vanish on the way.
/// </summary>
public class ChangingYourMindTests
{
    private static readonly ItemId Scrap = new("scrap");
    private static readonly SchematicId RecycleScrap = new("recycle_scrap");

    private const long Kit = 250_000;
    private const long Metals = 40_000_000;
    private const long Components = 200_000;

    /// <summary>A hold with metal and components for bulkheads and nothing else, and Factory Alpha on Basic with this batch.</summary>
    private static SimulationEngine ForBulkheads(int batch = 1)
    {
        var engine = WithHold(new ItemAmount(BasicMetals, Metals), new ItemAmount(Component, Components));
        Program(engine, FactoryA, Basic, batch);
        return engine;
    }

    private static Order Bulkheads(SimulationEngine engine, int count) =>
        Order(engine, Bulkhead, 1_000L * count, AssembleBulkheads, FactoryA);

    private static Order Refine(SimulationEngine engine, int runs) =>
        Order(engine, BasicMetals, 50_000L * runs, SeparateBasic, ReactorA);

    private static CommandResult Accept(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return result;
    }

    /// <summary>
    /// Whether nothing an order moved is still moving: no haul, no batch, no scrap waiting, no changeover
    /// (a cancel lets one finish), and every room's own storage empty.
    /// </summary>
    private static bool Settled(SimulationEngine engine) =>
        engine.State.Tasks.All.All(t => t.Purpose == HaulPurpose.None || t.IsFinished)
        && engine.State.Vessel.Facilities.All(f => f.Batch is null && f.PendingScrap == 0 && f.SwitchOverRemaining == 0)
        && new[] { FactoryABuffer, ReactorABuffer }.All(b => engine.State.Vessel.Storages.Single(s => s.Id == b).Stock.All(s => s.Amount == 0));

    [Test]
    public void Holding_FinishesTheRun_AndSendsTheRestOfTheBatchBack_LosingNothing()
    {
        var engine = Shipped.StockedEngine();
        var order = Refine(engine, 5);
        var job = Job(engine, order);
        var mix = InHold(engine, MatterMix);
        var metals = InHold(engine, BasicMetals);
        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => job.RunActive, 100, "the first run starts");
        var room = Room(engine, ReactorA);
        Assert.That(Hauls(engine, HaulPurpose.Call), Is.Not.Empty, "fixture: kits are still on their way");

        var before = MaterialLedger.Weigh(engine);
        Accept(engine, new HoldOrder(order.Id));

        Assert.That(MaterialLedger.Change(before, MaterialLedger.Weigh(engine)), Is.Empty, "a hold moves nothing by itself");
        Assert.That((room.Batch!.Kits, room.Batch.Started), Is.EqualTo((1, 1)), "the batch is cut to the run in progress");
        Assert.That(Hauls(engine, HaulPurpose.Call).Select(c => c.Transfer.Quantity - c.LoadedQuantity), Is.All.Zero,
            "every call is cut to what it has loaded");
        Assert.That(job.RunActive, Is.True, "the run in progress goes on");

        ledger.Rebase();
        ledger.AdvanceUntil(() => Settled(engine), 200, "the rest of the batch goes home");

        Assert.That((job.CompletedRuns, job.IsFinished), Is.EqualTo((1, false)));
        Assert.That((order.State, order.Held), Is.EqualTo((OrderState.Active, true)));
        Assert.That(InHold(engine, MatterMix), Is.EqualTo(mix - Kit), "every kit not started came back");
        Assert.That(InHold(engine, BasicMetals), Is.EqualTo(metals + 50_000));
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == ReactorA).Room!.Wait, Is.EqualTo(RoomWait.OrdersHeld));
    }

    [Test]
    public void Releasing_CallsAgain()
    {
        var engine = Shipped.StockedEngine();
        var order = Refine(engine, 3);
        var job = Job(engine, order);
        Accept(engine, new HoldOrder(order.Id));
        engine.Advance(20);
        Assert.That((Room(engine, ReactorA).Batch, Hauls(engine, HaulPurpose.Call).Count), Is.EqualTo(((Batch?)null, 0)),
            "fixture: a held order is never called");

        Accept(engine, new ReleaseOrder(order.Id));
        Assert.That(order.Held, Is.False);
        engine.Advance(1);

        Assert.That(Room(engine, ReactorA).Batch!.Job, Is.EqualTo(job.Id));
        Assert.That(Hauls(engine, HaulPurpose.Call), Has.Count.EqualTo(3), "a stock order is called in batches of up to ten");
        RunUntilComplete(engine, order.Id, 300);
        Assert.That(job.CompletedRuns, Is.EqualTo(3));
    }

    [Test]
    public void AHeldOrder_IsPassedOver_AndTheRoomTakesTheNextOrdersJob()
    {
        var engine = Shipped.StockedEngine();
        var first = Refine(engine, 2);
        var second = Refine(engine, 1);
        Accept(engine, new HoldOrder(first.Id));

        engine.Advance(1);

        Assert.That(Room(engine, ReactorA).Batch!.Job, Is.EqualTo(second.Jobs.Single()));
        RunUntilComplete(engine, second.Id, 300);
        engine.Advance(20);
        Assert.That((first.State, Job(engine, first).CompletedRuns, Job(engine, first).FirstStartedAtTick),
            Is.EqualTo((OrderState.Active, 0, (long?)null)));
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == ReactorA).Room!.Wait, Is.EqualTo(RoomWait.OrdersHeld));
    }

    [Test]
    public void ReleasingDuringAChangeover_GoesOnWithIt_AndDoesNotStartItAgain()
    {
        // The call starts a 60-tick changeover; a hold lets the batch go, the changeover goes on, and
        // the release's call finds it under way toward the same recipe.
        var engine = Shipped.StockedEngine();
        var order = Order(engine, TechnicalMaterials, 1_250, SeparateTechnical, ReactorA);
        engine.Advance(10);
        Accept(engine, new HoldOrder(order.Id));
        engine.Advance(10);
        var room = Room(engine, ReactorA);
        Assert.That((room.Batch, room.SwitchOverRemaining), Is.EqualTo(((Batch?)null, 40L)), "fixture: the batch let go mid-changeover");

        Accept(engine, new ReleaseOrder(order.Id));
        RunUntilComplete(engine, order.Id, 300);

        Assert.That(room.Configured, Is.EqualTo(SeparateTechnical));
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == ReactorA).Utilization.SwitchingOver, Is.EqualTo(50),
            "ten ticks before the hold and forty after it; the ten between, with nothing waiting for the changeover, read as held");
    }

    [Test]
    public void Cancelling_ReturnsEverythingUnused([Values(1, 2)] int batch)
    {
        // A 2-bulkhead order, cancelled at every 7th tick of its life: whatever was made is kept,
        // every kit not started comes back, and a run being made is Scrap.
        // The whole order first, weighed at every tick, for how long it lives.
        var reference = ForBulkheads(batch);
        var whole = Bulkheads(reference, 2);
        new MaterialLedger(reference).AdvanceUntil(() => whole.State == OrderState.Complete, 2_000, "the order completes");
        var lifetime = reference.State.Clock.Tick;

        for (var at = 7L; at < lifetime; at += 7)
        {
            var engine = ForBulkheads(batch);
            var order = Bulkheads(engine, 2);
            var job = Job(engine, order);
            var ledger = new MaterialLedger(engine);
            ledger.Advance(at);
            var scrapped = job.RunActive && !job.RunAwaitingDeposit;
            var made = job.CompletedRuns + (job.RunAwaitingDeposit ? 1 : 0);

            var before = MaterialLedger.Weigh(engine);
            Accept(engine, new CancelOrder(order.Id));

            var expected = scrapped
                ? new Dictionary<ItemId, long> { [BasicMetals] = -800_000, [Component] = -4_000, [Scrap] = 820_000 }
                : new Dictionary<ItemId, long>();
            Assert.That(MaterialLedger.Change(before, MaterialLedger.Weigh(engine)), Is.EquivalentTo(expected),
                $"tick {at}: the cancel itself scraps the run being made and nothing else");
            Assert.That(order.State, Is.EqualTo(OrderState.Cancelled));

            ledger.Rebase();
            ledger.AdvanceUntil(() => Settled(engine), 500, $"tick {at}: everything goes home");

            var started = made + (scrapped ? 1 : 0);
            Assert.That(
                (InHold(engine, BasicMetals), InHold(engine, Component), InHold(engine, Bulkhead), InHold(engine, Scrap)),
                Is.EqualTo((Metals - 800_000L * started, Components - 4_000L * started, 1_000L * made, scrapped ? 820_000L : 0L)),
                $"tick {at}: {made} made, {(scrapped ? "one" : "none")} scrapped");
            Assert.That((job.IsFinished, job.CompletedRuns), Is.EqualTo((true, made)), $"tick {at}");
            ledger.Advance(1);
            Assert.That(engine.Snapshot.Executors.Single(e => e.Id == FactoryA).Room!.Wait, Is.EqualTo(RoomWait.NoOrders), $"tick {at}");
        }
    }

    [Test]
    public void CancellingABulkheadRun_LeavesExactly820KilogramsOfScrap()
    {
        var engine = ForBulkheads();
        var order = Bulkheads(engine, 4);
        var job = Job(engine, order);
        while (!job.RunActive && engine.State.Clock.Tick < 200)
        {
            engine.Advance(1);
        }

        Accept(engine, new CancelOrder(order.Id));

        var room = Room(engine, FactoryA);
        Assert.That((room.PendingScrap, room.Current, job.RunActive), Is.EqualTo((820_000L, (TaskId?)null, false)));
        Assert.That(job.IsFinished, Is.True, "a cancelled job with nothing in hand is done");

        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => Settled(engine), 200, "the scrap goes to storage");
        Assert.That(InHold(engine, Scrap), Is.EqualTo(820_000));
    }

    /// <summary>
    /// Task 12, D: a cancel pressed while the game is paused scraps the run at once, and the room read
    /// WORKING beside no jobs and its Scrap until the next tick, because only a tick set a room's
    /// reading. An accepted command now leaves every room reading as it then is, with no tick and no
    /// time share counted for it.
    /// </summary>
    [Test]
    public void ACancelWhilePaused_ReadsTheRoomAsItIs_WithNoTickAndNoTimeCounted()
    {
        var engine = ForBulkheads();
        var order = Bulkheads(engine, 4);
        var job = Job(engine, order);
        while (!job.RunActive && engine.State.Clock.Tick < 200)
        {
            engine.Advance(1);
        }

        Assert.That(Room(engine, FactoryA).Wait, Is.EqualTo(RoomWait.None), "fixture: the room is working");
        var tick = engine.State.Clock.Tick;
        var time = engine.Snapshot.Executors.Single(e => e.Id == FactoryA).Utilization;

        Accept(engine, new CancelOrder(order.Id));

        var factory = engine.Snapshot.Executors.Single(e => e.Id == FactoryA);
        Assert.That(Room(engine, FactoryA).PendingScrap, Is.EqualTo(820_000), "fixture: the run is Scrap");
        Assert.That((factory.Room!.Wait, Room(engine, FactoryA).Wait), Is.EqualTo((RoomWait.GoodsLeaving, RoomWait.GoodsLeaving)));
        Assert.That(factory.Status, Is.Not.EqualTo(ExecutorStatus.RunningTask));
        Assert.That((engine.State.Clock.Tick, factory.Utilization), Is.EqualTo((tick, time)), "no tick and no time share");
    }

    /// <summary>
    /// The same for an order placed, ranked or starved by an eject while paused: a room with no job read
    /// NO ORDERS beside the job it had just been given. It now waits for the kit it will call, and once
    /// that kit is ejected says at once what it lacks.
    /// </summary>
    [Test]
    public void AnOrderPlacedWhilePaused_ReadsTheRoomAsItIs_WithNoTickAndNoTimeCounted()
    {
        var engine = WithHold(new ItemAmount(MatterMix, Kit));
        engine.Advance(3);
        Assert.That((Room(engine, ReactorA).Wait, Room(engine, FactoryA).Wait), Is.EqualTo((RoomWait.NothingNeeded, RoomWait.NoOrders)),
            "fixture: no room has a job");
        var tick = engine.State.Clock.Tick;
        var time = engine.Snapshot.Executors.Single(e => e.Id == ReactorA).Utilization;

        Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorA);
        var reactor = engine.Snapshot.Executors.Single(e => e.Id == ReactorA);
        Assert.That(reactor.Room!.Wait, Is.EqualTo(RoomWait.WaitingForDelivery), "its kit is free, and it calls it at the next tick");

        Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorA);
        Accept(engine, new RankOrder(engine.State.Orders.Ranked[1].Id, 0));
        reactor = engine.Snapshot.Executors.Single(e => e.Id == ReactorA);
        Assert.That(reactor.Room!.Wait, Is.EqualTo(RoomWait.WaitingForDelivery), "fixture: the other order is first, and its kit is free too");

        Accept(engine, new EjectStock(MatterMix, Kit));
        reactor = engine.Snapshot.Executors.Single(e => e.Id == ReactorA);
        Assert.That((reactor.Room!.Wait, reactor.Room.Missing?.Item, reactor.Room.SomebodyIsMakingIt),
            Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)MatterMix, false)), "with the Matter Mix ejected, nothing brings it");
        Assert.That((engine.State.Clock.Tick, reactor.Utilization), Is.EqualTo((tick, time)), "no tick and no time share");
    }

    private static (RoomWait Wait, ItemAmount? Missing, bool SomebodyIsMakingIt) Reading(SimulationEngine engine, ExecutorId room) =>
        engine.Snapshot.Executors.Single(e => e.Id == room).Room is { } r ? (r.Wait, r.Missing, r.SomebodyIsMakingIt) : default;

    /// <summary>
    /// Fix round 1, item 1: two rooms want the one free kit, their orders placed while paused. The call
    /// gives it to the higher order's room (Decision 6), so the lower reads what it lacks at once, and
    /// the next tick's reading agrees for both. Read room by room, both once read as waiting for it.
    /// </summary>
    [Test]
    public void TwoRoomsWantingTheLastKit_WhilePaused_ReadAsTheCallWillDecide()
    {
        var engine = WithReactorBeta(new ItemAmount(MatterMix, Kit));
        Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorA);
        Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorB);
        var alpha = Reading(engine, ReactorA);
        var beta = Reading(engine, ReactorB);

        Assert.That(alpha.Wait, Is.Not.EqualTo(RoomWait.MissingMaterial), "the higher order's room gets the kit");
        Assert.That((beta.Wait, beta.Missing?.Item), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)MatterMix)));

        engine.Advance(1);

        Assert.That((Reading(engine, ReactorA), Reading(engine, ReactorB)), Is.EqualTo((alpha, beta)), "the tick reads them alike");
    }

    /// <summary>
    /// The same when it is a higher order's delivery that takes the stock: the call phase sends an order's
    /// delivery right after its own rooms have called, before any lower order's rooms. Reactors have called
    /// before either, so the room below is a factory, wanting the Components the delivery takes.
    /// </summary>
    [Test]
    public void AHigherOrdersDelivery_TakesTheLastKit_WhilePaused_AndTheRoomBelowReadsWhatItLacks()
    {
        var engine = WithHold(new ItemAmount(Component, 16_000), new ItemAmount(TechnicalMaterials, 1_000));
        var sent = engine.PlanOrder(new OrderRequest(new ItemAmount(Component, 16_000), ReactorBBuffer));
        Assert.That((sent.Refusal, sent.Job), Is.EqualTo(((string?)null, (PlannedJob?)null)), "fixture: a delivery of what the hold has");
        Accept(engine, new PlaceOrder(sent));
        Order(engine, Module, 4_000, AssembleModules, FactoryA);
        var alpha = Reading(engine, FactoryA);

        Assert.That((alpha.Wait, alpha.Missing?.Item), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)Component)));

        engine.Advance(1);

        Assert.That(Reading(engine, FactoryA), Is.EqualTo(alpha), "the tick reads it alike");
        Assert.That(OrderEngine.Hauls(engine, HaulPurpose.Delivery), Has.Count.EqualTo(1), "fixture: the delivery took the kit");
    }

    /// <summary>
    /// Fix round 2, item 1: Reactor Alpha is set up for Basic and changing over to Technical when the
    /// Technical order is held; a Basic order is then placed while paused. The call it will make goes back
    /// to the recipe the room is still set up for, which abandons the changeover at no cost, so the room
    /// waits for its kit. It read CHANGING OVER until the tick, which then read WAITING FOR DELIVERY.
    /// </summary>
    [Test]
    public void AChangeoverTheCallWillAbandon_ReadsAsTheCallLeavesIt_WhilePaused()
    {
        var engine = Shipped.StockedEngine();
        var technical = Order(engine, TechnicalMaterials, 1_250, SeparateTechnical, ReactorA);
        engine.Advance(1);
        Accept(engine, new HoldOrder(technical.Id));
        Assert.That((Room(engine, ReactorA).Batch, Room(engine, ReactorA).SwitchOverRemaining > 0),
            Is.EqualTo(((Batch?)null, true)), "fixture: the batch let go mid-changeover");

        Refine(engine, 1);
        var read = Reading(engine, ReactorA);

        Assert.That(read.Wait, Is.EqualTo(RoomWait.WaitingForDelivery), "the call goes back to Basic, which the room is set up for");

        engine.Advance(1);

        Assert.That(Reading(engine, ReactorA), Is.EqualTo(read), "the tick reads it alike");
        Assert.That(Room(engine, ReactorA).SwitchOverRemaining, Is.Zero, "fixture: the call abandoned the changeover");
    }

    /// <summary>The worlds <see cref="ACommandWhilePaused_ReadsEveryRoomAsTheNextTickWill_UnlessTheTickMovesItOn"/> gives a command in.</summary>
    private static readonly string[] PausedWorlds =
    {
        "rooms empty", "mid-changeover", "mid-batch", "waiting for material", "storage full", "order held",
        "order cancelled", "two rooms contending", "a batch takes the last kits", "a delivery takes the last kit",
        "changeover abandoned", "two reactors on one need", "two reactors and one kit for a need",
    };

    /// <summary>
    /// Fix round 2, item 1, the general rule: the reading a command leaves is the one the next tick
    /// leaves when nothing else happens. In each world a command is given while paused, every room is
    /// read, one tick passes with nothing else done, and each room is read again. A room's reading may
    /// differ only where the tick itself moved the room on, which here means one of: the room works after
    /// the tick (a kit landed and a run started, or a run went on); a run of it started, finished or was
    /// put down; its changeover ended; Scrap waiting in it changed; its own storage's stock changed (a kit
    /// landed, goods left for home); or storage gained some of an input of its job or of what it named
    /// missing (goods came home, the extractor made some). Stock leaving storage is not moving on: that is
    /// the call loading what the reading already counted on.
    /// </summary>
    [TestCaseSource(nameof(PausedWorlds))]
    public void ACommandWhilePaused_ReadsEveryRoomAsTheNextTickWill_UnlessTheTickMovesItOn(string world)
    {
        var (engine, command) = PausedWorld(world);
        Accept(engine, command);
        var before = Moments(engine);
        Assert.That(before, Is.Not.Empty, "fixture: there are rooms to read");

        engine.Advance(1);

        var after = Moments(engine);
        var compared = 0;
        foreach (var (room, then) in before)
        {
            var now = after[room];
            var movedOn = now.Wait == RoomWait.None
                || now.Run != then.Run
                || (then.SwitchOver == 1 && now.SwitchOver == 0)
                || now.Scrap != then.Scrap
                || now.Buffer != then.Buffer
                || then.Inputs.Concat(now.Inputs).Distinct().Any(item => InHold(engine, item) > then.Hold.GetValueOrDefault(item));
            if (movedOn)
            {
                continue;
            }

            compared++;
            Assert.That((now.Wait, now.Missing, now.Somebody), Is.EqualTo((then.Wait, then.Missing, then.Somebody)),
                $"{world}: {room} read {then.Wait} after the command and {now.Wait} after the tick");
        }

        Assert.That(compared, Is.GreaterThan(0), $"{world}: the tick moved every room on, so nothing was compared");
    }

    private sealed record RoomMoment(
        RoomWait Wait, ItemAmount? Missing, bool Somebody, long SwitchOver, long Scrap, string Run, string Buffer,
        IReadOnlyList<ItemId> Inputs, IReadOnlyDictionary<ItemId, long> Hold);

    /// <summary>Every built room's reading, with what the test needs to tell a room the tick moved on.</summary>
    private static Dictionary<ExecutorId, RoomMoment> Moments(SimulationEngine engine)
    {
        var moments = new Dictionary<ExecutorId, RoomMoment>();
        foreach (var executor in engine.Snapshot.Executors.Where(e => e.Built && e.Room is not null))
        {
            var room = Room(engine, executor.Id);
            var reading = executor.Room!;
            var current = room.Current is { } id ? engine.State.Tasks.Task(id) : null;
            var job = reading.Job is { } j ? engine.State.Tasks.Task(j) : null;
            var inputs = (job is null ? Array.Empty<ItemId>()
                    : engine.Catalog.Schematics.Get(job.Produce.Schematic).Inputs.Select(i => i.Item))
                .Concat(reading.Missing is { } missing ? new[] { missing.Item } : Array.Empty<ItemId>())
                .Distinct()
                .ToList();
            var buffer = engine.State.Vessel.Storages.Single(s => s.Id == room.LocalStorage).Stock
                .Where(s => s.Amount != 0).OrderBy(s => s.Item.Value, StringComparer.Ordinal)
                .Select(s => $"{s.Item}={s.Amount}");
            moments[executor.Id] = new RoomMoment(
                reading.Wait, reading.Missing, reading.SomebodyIsMakingIt, room.SwitchOverRemaining, room.PendingScrap,
                $"{room.Current}/{current?.RunActive}/{current?.RunAwaitingDeposit}/{current?.CompletedRuns}/{room.Batch?.Started ?? 0}",
                string.Join(",", buffer),
                inputs,
                inputs.ToDictionary(i => i, i => InHold(engine, i)));
        }

        return moments;
    }

    /// <summary>One of <see cref="PausedWorlds"/>, and the command given in it while paused.</summary>
    private static (SimulationEngine Engine, Command Command) PausedWorld(string world)
    {
        static Command Placing(SimulationEngine engine, ItemId item, long quantity, SchematicId recipe, ExecutorId room) =>
            new PlaceOrder(engine.PlanOrder(new OrderRequest(new ItemAmount(item, quantity), Recipe: recipe,
                Rooms: new Dictionary<SchematicId, ExecutorId> { [recipe] = room })));

        static void Until(SimulationEngine engine, Func<bool> done, string what)
        {
            while (!done() && engine.State.Clock.Tick < 2_000)
            {
                engine.Advance(1);
            }

            Assert.That(done(), $"fixture: {what}");
        }

        switch (world)
        {
            case "rooms empty":
            {
                var engine = Shipped.StockedEngine();
                engine.Advance(3);
                return (engine, Placing(engine, Component, 16_000, PressComponents, FactoryA));
            }

            case "mid-changeover":
            {
                var engine = Shipped.StockedEngine();
                Order(engine, TechnicalMaterials, 1_250, SeparateTechnical, ReactorA);
                engine.Advance(10);
                return (engine, Placing(engine, Component, 16_000, PressComponents, FactoryA));
            }

            case "mid-batch":
            {
                var engine = Shipped.StockedEngine();
                Refine(engine, 3);
                Until(engine, () => Room(engine, ReactorA) is { Batch: not null, Wait: RoomWait.WaitingForDelivery }, "a batch waits for its kits");
                return (engine, Placing(engine, Component, 16_000, PressComponents, FactoryA));
            }

            case "waiting for material":
            {
                var engine = WithHold(new ItemAmount(MatterMix, Kit / 2));
                Refine(engine, 1);
                engine.Advance(2);
                Assert.That(Room(engine, ReactorA).Wait, Is.EqualTo(RoomWait.MissingMaterial), "fixture: half a kit");
                return (engine, Placing(engine, Component, 16_000, PressComponents, FactoryA));
            }

            case "storage full":
            {
                var engine = WithHold(
                    new ItemAmount(MatterMix, 1_000),
                    new ItemAmount(BasicMetals, 30_000_000),
                    new ItemAmount(Component, 200_000));
                Program(engine, FactoryA, Basic, 99);
                var job = Job(engine, Order(engine, Bulkhead, 26_000, AssembleBulkheads, FactoryA));
                Until(engine, () => job.CompletedRuns >= 3 && Room(engine, FactoryA).Wait == RoomWait.WaitingForDelivery, "three bulkheads made");
                KeepStorageFull(engine);
                Add(engine, FactoryABuffer, Bulkhead, engine.Room(FactoryABuffer, Bulkhead));
                for (var tick = 0; tick < 30; tick++)
                {
                    KeepStorageFull(engine);
                    engine.Advance(1);
                }

                KeepStorageFull(engine);
                Assert.That(Room(engine, FactoryA).Wait, Is.EqualTo(RoomWait.StorageFull), "fixture: goods cannot go home");

                // A command that loads nothing from storage, so it stays full through the tick.
                return (engine, new SetRoomProgram(ReactorA, BasicReactor));
            }

            case "order held":
            {
                var engine = Shipped.StockedEngine();
                var order = Refine(engine, 3);
                Until(engine, () => Room(engine, ReactorA) is { Batch: not null, Wait: RoomWait.WaitingForDelivery }, "a batch waits for its kits");
                return (engine, new HoldOrder(order.Id));
            }

            case "order cancelled":
            {
                var engine = ForBulkheads();
                var order = Bulkheads(engine, 4);
                var job = Job(engine, order);
                Until(engine, () => job.RunActive, "a bulkhead is being made");
                return (engine, new CancelOrder(order.Id));
            }

            case "two rooms contending":
            {
                var engine = WithReactorBeta(new ItemAmount(MatterMix, Kit));
                Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorA);
                return (engine, Placing(engine, BasicMetals, 50_000, SeparateBasic, ReactorB));
            }

            case "a batch takes the last kits":
            {
                // Two kits, and Alpha's batch calls both: Beta reads what it lacks only if the
                // reading counts a call by its kits, as the call sets them aside.
                var engine = WithReactorBeta(new ItemAmount(MatterMix, 2 * Kit));
                Order(engine, BasicMetals, 100_000, SeparateBasic, ReactorA);
                return (engine, Placing(engine, BasicMetals, 50_000, SeparateBasic, ReactorB));
            }

            case "a delivery takes the last kit":
            {
                var engine = WithHold(new ItemAmount(Component, 16_000), new ItemAmount(TechnicalMaterials, 1_000));
                Accept(engine, new PlaceOrder(engine.PlanOrder(new OrderRequest(new ItemAmount(Component, 16_000), ReactorBBuffer))));
                return (engine, Placing(engine, Module, 4_000, AssembleModules, FactoryA));
            }

            case "changeover abandoned":
            {
                var engine = Shipped.StockedEngine();
                var technical = Order(engine, TechnicalMaterials, 1_250, SeparateTechnical, ReactorA);
                engine.Advance(1);
                Accept(engine, new HoldOrder(technical.Id));
                return (engine, Placing(engine, BasicMetals, 50_000, SeparateBasic, ReactorA));
            }

            case "two reactors on one need":
            {
                // One press wants 80 kg of metal: Alpha's two runs cover it, and Beta reads that nothing is
                // needed only if the reading counts what Alpha will make, as its batch will be counted.
                var engine = WithReactorBeta(new ItemAmount(MatterMix, 10 * Kit));
                return (engine, Placing(engine, Component, 16_000, PressComponents, FactoryA));
            }

            case "two reactors and one kit for a need":
            {
                // The same need with one kit: Alpha calls it, and Beta reads what it lacks only if the
                // reading takes Alpha's kit out of storage, as the call sets it aside.
                var engine = WithReactorBeta(new ItemAmount(MatterMix, Kit));
                return (engine, Placing(engine, Component, 16_000, PressComponents, FactoryA));
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(world), world, null);
        }
    }

    [Test]
    public void CancellingAMinerRun_LeavesExactly300KilogramsOfScrap()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 1_000_000));
        var order = Order(engine, ExtractionBot, 1_000);
        var job = Job(engine, order);
        while (!job.RunActive && engine.State.Clock.Tick < 200)
        {
            engine.Advance(1);
        }

        Accept(engine, new CancelOrder(order.Id));

        Assert.That(Room(engine, FactoryA).PendingScrap, Is.EqualTo(300_000));
        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => Settled(engine), 200, "the scrap goes to storage");
        Assert.That((InHold(engine, Scrap), InHold(engine, BasicMetals), engine.Available(Hangar, ExtractionBot)),
            Is.EqualTo((300_000L, 700_000L, 0L)));
    }

    [Test]
    public void AReactorsRun_FinishesAfterACancel()
    {
        var engine = Shipped.StockedEngine();
        var order = Refine(engine, 3);
        var job = Job(engine, order);
        var mix = InHold(engine, MatterMix);
        var metals = InHold(engine, BasicMetals);
        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => job.RunActive, 100, "the first run starts");

        var before = MaterialLedger.Weigh(engine);
        Accept(engine, new CancelOrder(order.Id));

        Assert.That(MaterialLedger.Change(before, MaterialLedger.Weigh(engine)), Is.Empty, "nothing is scrapped");
        Assert.That((job.RunActive, job.IsFinished, Room(engine, ReactorA).PendingScrap), Is.EqualTo((true, false, 0L)));

        ledger.Rebase();
        ledger.AdvanceUntil(() => Settled(engine), 200, "the run finishes and everything goes home");

        Assert.That((job.IsFinished, job.CompletedRuns), Is.EqualTo((true, 1)));
        Assert.That((InHold(engine, MatterMix), InHold(engine, BasicMetals), InHold(engine, Scrap)),
            Is.EqualTo((mix - Kit, metals + 50_000, 0L)));
        Assert.That(engine.State.Journal.Events.Count(e => e.Code == EventCode.JobFinished), Is.Zero,
            "a job finished is a job made in full; a cancelled one only stops");
    }

    [Test]
    public void AFinishedBot_GoesToTheHangar_AfterACancel()
    {
        // Batch 2: the second run starts the tick after the first bot is made, while that bot is still
        // on its way to the hangar.
        var engine = WithHold(new ItemAmount(BasicMetals, 1_000_000));
        Program(engine, FactoryA, Basic, 2);
        var order = Order(engine, ExtractionBot, 2_000);
        var job = Job(engine, order);
        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => job.CompletedRuns == 1 && job.RunActive, 500, "the second run starts");
        Assert.That(engine.Available(Hangar, ExtractionBot), Is.Zero, "fixture: the first bot is not home yet");

        Accept(engine, new CancelOrder(order.Id));

        Assert.That(engine.PlanOrder(new OrderRequest(new ItemAmount(ExtractionBot, 6_000))).Refusal, Is.EqualTo(OrderPlanner.NoHangarPlace),
            "the finished bot still takes its place");
        ledger.Rebase();
        ledger.AdvanceUntil(() => Settled(engine), 300, "the bot and the scrap go home");

        Assert.That((engine.Available(Hangar, ExtractionBot), InHold(engine, Scrap), InHold(engine, BasicMetals)),
            Is.EqualTo((1_000L, 300_000L, 400_000L)));
        Assert.That(order.Delivered, Is.EqualTo(1_000), "the bot that arrived is counted");
    }

    [Test]
    public void CancelWithStorageFull_KeepsTheFinishedRunAndTheScrap_UntilThereIsSpace()
    {
        var engine = WithHold(
            new ItemAmount(MatterMix, 1_000),
            new ItemAmount(BasicMetals, 30_000_000),
            new ItemAmount(Component, 200_000));
        Program(engine, FactoryA, Basic, 2);
        var order = Bulkheads(engine, 2);
        var job = Job(engine, order);

        // Both kits come in, then storage is kept full: the first bulkhead cannot go home.
        engine.Advance(1);
        while (Hauls(engine, HaulPurpose.Call).Count > 0 && engine.State.Clock.Tick < 500)
        {
            engine.Advance(1);
        }

        while (!(job.CompletedRuns == 1 && job.RunActive) && engine.State.Clock.Tick < 1_000)
        {
            KeepStorageFull(engine);
            engine.Advance(1);
        }

        Assert.That(engine.Available(FactoryABuffer, Bulkhead), Is.EqualTo(1_000), "fixture: the first bulkhead is stuck in the room");
        Accept(engine, new CancelOrder(order.Id));

        // And the room is filled by hand, so the scrap cannot be put down in it either.
        var filled = engine.Room(FactoryABuffer, BasicMetals);
        Add(engine, FactoryABuffer, BasicMetals, filled);
        for (var tick = 0; tick < 20; tick++)
        {
            KeepStorageFull(engine);
            engine.Advance(1);
        }

        var room = engine.Snapshot.Executors.Single(e => e.Id == FactoryA).Room!;
        Assert.That((Room(engine, FactoryA).PendingScrap, engine.Available(FactoryABuffer, Bulkhead)), Is.EqualTo((820_000L, 1_000L)),
            "the scrap waits, and the finished run stays");
        Assert.That(room.Wait, Is.EqualTo(RoomWait.StorageFull));
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == FactoryA).Utilization.StorageFull, Is.GreaterThan(0));

        // Space is made in storage, and everything goes home by itself.
        Add(engine, ResourceStorage, MatterMix, -60_000_000);
        for (var tick = 0; tick < 1_000 && !Settled(engine); tick++)
        {
            engine.Advance(1);
        }

        Assert.That(Settled(engine), Is.True, "everything went home");
        Assert.That((InHold(engine, Bulkhead), InHold(engine, Scrap), InHold(engine, BasicMetals)),
            Is.EqualTo((1_000L, 820_000L, 30_000_000L - 1_600_000L + filled)));
    }

    [Test]
    public void SavedWithScrapWaiting_ContinuesIdentically()
    {
        var catalog = Shipped.Catalog;
        SimulationEngine Cancelled()
        {
            var engine = ForBulkheads(2);
            var order = Bulkheads(engine, 3);
            var job = Job(engine, order);
            while (!job.RunActive && engine.State.Clock.Tick < 200)
            {
                engine.Advance(1);
            }

            Accept(engine, new CancelOrder(order.Id));
            Assert.That(Room(engine, FactoryA).PendingScrap, Is.EqualTo(820_000), "fixture: scrap is waiting");
            return engine;
        }

        var reference = Cancelled();
        reference.Advance(100);

        var engine = Cancelled();
        for (var tick = 0; tick < 100; tick++)
        {
            var result = WorldSave.Read(WorldSave.Write(catalog, engine.State), catalog, Shipped.ReadyScenarios);
            Assert.That(result.Succeeded, Is.True, $"tick {tick}: " + string.Join("\n", result.Errors));
            engine = new SimulationEngine(catalog, result.State!);
            engine.Advance(1);
        }

        Assert.That(WorldSave.Write(catalog, engine.State), Is.EqualTo(WorldSave.Write(catalog, reference.State)));
        Assert.That(InHold(engine, Scrap), Is.EqualTo(820_000), "and the scrap reached storage");
    }

    [Test]
    public void CancellingTwice_IsRefused()
    {
        var engine = ForBulkheads();
        var order = Bulkheads(engine, 2);
        engine.Advance(5);
        Accept(engine, new CancelOrder(order.Id));
        var saved = WorldSave.Write(engine.Catalog, engine.State);

        var again = engine.Execute(new CancelOrder(order.Id));

        Assert.That(again, Is.TypeOf<CommandRefused>());
        Assert.That(((CommandRefused)again).Reason, Does.Contain("Cancelled"));
        Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(saved));
    }

    [Test]
    public void WhatAnOrderCannotBeAsked_IsRefused_ChangingNothing()
    {
        var engine = Shipped.StockedEngine();
        var held = Refine(engine, 2);
        var running = Refine(engine, 1);
        var done = Order(engine, MatterMix, 1_000);
        Assert.That(done.State, Is.EqualTo(OrderState.Complete), "fixture: storage covers it at once");
        Accept(engine, new HoldOrder(held.Id));
        engine.Advance(3);
        var saved = WorldSave.Write(engine.Catalog, engine.State);
        var nobody = new OrderId(999);

        foreach (var command in new Command[]
                 {
                     new HoldOrder(held.Id), new HoldOrder(done.Id), new HoldOrder(nobody),
                     new ReleaseOrder(running.Id), new ReleaseOrder(done.Id), new ReleaseOrder(nobody),
                     new CancelOrder(done.Id), new CancelOrder(nobody),
                 })
        {
            Assert.That(engine.Execute(command), Is.TypeOf<CommandRefused>(), command.ToString());
        }

        Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(saved));
    }

    [Test]
    public void Scrap_RecyclesToNinetyPercent_WhenOrdered()
    {
        var engine = WithHold(new ItemAmount(Scrap, 800_000));
        var order = Order(engine, BasicMetals, 720_000, RecycleScrap, ReactorA);
        Assert.That(Job(engine, order).Produce.Runs, Is.EqualTo(10), "fixture: 72 kg a run");
        var ledger = new MaterialLedger(engine);

        ledger.AdvanceUntil(() => order.State == OrderState.Complete, 1_000, "the order completes");

        Assert.That((InHold(engine, Scrap), InHold(engine, BasicMetals)), Is.EqualTo((0L, 720_000L)));
    }

    /// <summary>
    /// Factory Alpha has a job and no rule that loads it, and is still changing over for an order the player cancelled, so
    /// Factory Beta reads that nobody helps. Read with Alpha changing over before Beta was asked, as a command once read
    /// them, Beta said its parts were being made until the next tick, for ejecting a little metal that has to do with
    /// neither room.
    /// </summary>
    [Test]
    public void ACommandThatTouchesNeitherRoom_LeavesTheirReadingsAsTheTickDid()
    {
        var engine = FactoriesShortOfComponents();
        var bot = Order(engine, ExtractionBot, 1_000, AssembleExtractionBot, FactoryA);
        engine.Advance(1);
        Accept(engine, new CancelOrder(bot.Id));
        var alpha = Room(engine, FactoryA);
        Assert.That((alpha.Batch, alpha.SwitchOverRemaining > 3), Is.EqualTo(((Batch?)null, true)), "fixture: the job let go mid-changeover");
        Run(engine, FactoryB, "Modules", SpecPrograms.MakesEach(Module), SpecPrograms.LoadWhatJobNeeds);
        Run(engine, FactoryA, "Never loads", SpecPrograms.MakesEach(Component), SpecPrograms.NeverLoads);
        engine.Advance(3);
        Assert.That((alpha.Wait, alpha.SwitchOverRemaining > 0), Is.EqualTo((RoomWait.NoLoadRule, true)), "fixture: the changeover is still running");

        var ticked = WaitLine(engine, FactoryB);
        Accept(engine, new EjectStock(BasicMetals, 1_000));
        var paused = WaitLine(engine, FactoryB);
        engine.Advance(1);

        Assert.That(
            (ticked, paused, WaitLine(engine, FactoryB)),
            Is.EqualTo((
                "NEEDS 32 COMPONENTS · NOBODY IS MAKING THEM",
                "NEEDS 32 COMPONENTS · NOBODY IS MAKING THEM",
                "NEEDS 32 COMPONENTS · NOBODY IS MAKING THEM")));
    }

    /// <summary>
    /// A changeover no batch is waiting for holds nothing up: the room is asked every tick, and what it calls takes the
    /// changeover over or gives it up. Said in place of the answer, it hid from the player what the room lacks, and from a
    /// room asked earlier that this one is stuck: Alpha, asked before Beta, read that its parts were being made for as
    /// long as the changeover ran (issue #118).
    /// </summary>
    [Test]
    public void AChangeoverOfACancelledJob_DoesNotCoverWhyTheRoomStands_NorPassForHelp()
    {
        var engine = FactoriesShortOfComponents();
        var beta = Room(engine, FactoryB);
        beta.Configured = AssembleModules;
        var parts = Order(engine, Component, 16_000, PressComponents, FactoryB);
        engine.Advance(1);
        Accept(engine, new CancelOrder(parts.Id));
        Run(engine, FactoryA, "Modules", SpecPrograms.MakesEach(Module), SpecPrograms.LoadWhatJobNeeds);
        Run(engine, FactoryB, "Never loads", SpecPrograms.MakesEach(Component), SpecPrograms.NeverLoads);

        engine.Advance(3);

        Assert.That((beta.Batch, beta.SwitchOverRemaining > 0), Is.EqualTo(((Batch?)null, true)), "fixture: the changeover is still running");
        Assert.That(beta.Wait, Is.EqualTo(RoomWait.NoLoadRule));
        Assert.That(WaitLine(engine, FactoryA), Is.EqualTo("NEEDS 32 COMPONENTS · NOBODY IS MAKING THEM"));
    }

    /// <summary>The same of a reactor, whose lack the factory waiting for it is told of.</summary>
    [Test]
    public void AReactorShortOfRock_SaysSo_WhileACancelledJobsChangeoverRunsOut()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 1_000_000), new ItemAmount(Hydrogen, 1_500_000), new ItemAmount(Component, 100_000));
        var metals = Order(engine, BasicMetals, 20_000, new SchematicId("synthesize_basic"), ReactorA);
        engine.Advance(1);
        Accept(engine, new CancelOrder(metals.Id));
        Order(engine, Module, 1_000, room: FactoryA, recipe: AssembleModules);

        engine.Advance(3);

        Assert.That(Room(engine, ReactorA).SwitchOverRemaining, Is.Positive, "fixture: the changeover is still running");
        Assert.That(WaitLine(engine, ReactorA), Does.EndWith("MATTER MIX: MINING ONLY"));
        Assert.That(WaitLine(engine, FactoryA), Does.Contain("MATTER MIX"), "the factory is told what the reactor lacks");
    }

    /// <summary>Tops storage up with Matter Mix to exactly full, as a trip landing would.</summary>
    private static void KeepStorageFull(SimulationEngine engine)
    {
        var room = engine.Room(ResourceStorage, MatterMix);
        if (room > 0)
        {
            Add(engine, ResourceStorage, MatterMix, room);
        }
    }

    /// <summary>Changes one storage's stock of an item by hand, as a test fixture does.</summary>
    private static void Add(SimulationEngine engine, StorageId storage, ItemId item, long quantity)
    {
        var stock = engine.State.Vessel.Storages.Single(s => s.Id == storage).Stock;
        var at = stock.FindIndex(s => s.Item == item);
        if (at < 0)
        {
            stock.Add(new StoredItem(item, quantity));
            return;
        }

        stock[at] = stock[at] with { Amount = stock[at].Amount + quantity };
    }
}
