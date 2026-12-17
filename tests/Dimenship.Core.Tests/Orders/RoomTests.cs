using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// A room runs its program (room programs spec, Decisions 2, 4, 5, 6, 10 and 11): it calls a batch
/// of whole kits from storage when it is empty, makes them, and sends home what it no longer needs.
/// Refining on Reactor Alpha is the worked case: a kit is 250 kg of Matter Mix, a run 8 ticks and
/// 50 kg of Basic Metals, the feed 33 kg a tick over 2 ticks of belt.
/// </summary>
public class RoomTests
{
    private const long Kit = 250_000;

    private static Order Refine(SimulationEngine engine, int runs, ExecutorId? room = null) =>
        Order(engine, BasicMetals, 50_000L * runs, SeparateBasic, room);

    [Test]
    public void ARoomCallsOnlyWhenItIsEmpty()
    {
        var engine = Shipped.StockedEngine();
        var order = Refine(engine, 3);
        var reactor = Room(engine, ReactorA);
        var seen = new HashSet<TaskId>();
        var calls = 0;

        for (var tick = 0; tick < 200 && order.State == OrderState.Active; tick++)
        {
            var wasEmpty = reactor.Batch is null && reactor.PendingScrap == 0;
            engine.Advance(1);
            foreach (var call in engine.State.Tasks.All.Where(t => t.Purpose == HaulPurpose.Call && seen.Add(t.Id)))
            {
                calls++;
                Assert.That(wasEmpty, Is.True, $"tick {engine.State.Clock.Tick}: {call.Id} was called into a room that was not empty");
            }
        }

        Assert.That(order.State, Is.EqualTo(OrderState.Complete));
        Assert.That(calls, Is.EqualTo(3), "Basic with a batch of one calls one kit at a time");
    }

    [Test]
    public void ABatch_IsWholeKits_AndStopsAtWhatTheJobNeeds()
    {
        var engine = Shipped.StockedEngine();
        Program(engine, ReactorA, Basic, 10);
        var order = Refine(engine, 3);

        engine.Advance(1);

        var batch = Room(engine, ReactorA).Batch!;
        Assert.That((batch.Job, batch.Kits, batch.Started), Is.EqualTo((order.Jobs.Single(), 3, 0)));
        var calls = Hauls(engine, HaulPurpose.Call);
        Assert.That(calls.Select(c => (c.Transfer.Item, c.Transfer.Quantity, c.Transfer.From, c.Transfer.To, c.ExecutorId)),
            Is.All.EqualTo((MatterMix, (long?)Kit, ResourceStorage, ReactorABuffer, ReactorAFeed)));
        Assert.That(calls, Has.Count.EqualTo(3), "one haul per input per kit");
        Assert.That(calls.Select(c => (c.ForJob, c.ForOrder)), Is.All.EqualTo(((TaskId?)order.Jobs.Single(), (OrderId?)order.Id)));
    }

    [Test]
    public void ABatch_ShrinksToTheWholeKitsStorageHas()
    {
        // 625 kg of Matter Mix is two and a half kits.
        var engine = WithHold(new ItemAmount(MatterMix, 625_000));
        Program(engine, ReactorA, Basic, 5);
        Refine(engine, 5);

        engine.Advance(1);

        Assert.That(Room(engine, ReactorA).Batch!.Kits, Is.EqualTo(2));
        Assert.That(Hauls(engine, HaulPurpose.Call).Sum(c => c.Transfer.Quantity), Is.EqualTo(2 * Kit));
    }

    [Test]
    public void KitsTravelOneAfterAnother_SoTheFirstRunStartsBeforeTheBatchIsIn()
    {
        var engine = Shipped.StockedEngine();
        Program(engine, ReactorA, Basic, 3);
        var order = Refine(engine, 3);
        var job = Job(engine, order);

        var ticks = 0;
        while (!job.RunActive && ticks++ < 100)
        {
            engine.Advance(1);
        }

        // Called on tick 1, the first kit loads 33 kg a tick for 8 ticks and lands two ticks later.
        Assert.That(job.FirstStartedAtTick, Is.EqualTo(10));
        Assert.That(Room(engine, ReactorA).Batch!.Kits, Is.EqualTo(3));
        Assert.That(Hauls(engine, HaulPurpose.Call), Has.Count.EqualTo(2), "the second and third kits are still on their way");
    }

    [Test]
    public void ACallNeverExceedsWhatFits_WithOneRunsOutput()
    {
        // Reactor Alpha's room holds 10,000 kg of Matter Mix: 39 kits, 9,750 kg, and room for one
        // run's 50 kg of Basic Metals. A fortieth kit would fill it with no room for the output.
        var engine = Shipped.StockedEngine();
        Program(engine, ReactorA, Basic, 99);
        Refine(engine, 50);

        engine.Advance(1);

        Assert.That(Room(engine, ReactorA).Batch!.Kits, Is.EqualTo(39));
        Assert.That(Hauls(engine, HaulPurpose.Call), Has.Count.EqualTo(39));
    }

    [Test]
    public void WhatARoomCalled_AnotherRoomCannotTake()
    {
        // One kit in storage. Reactor Alpha calls it, and the line has loaded 33 kg of it by the end
        // of the tick: the rest is still in storage, set aside, and Reactor Beta's order cannot have it.
        var engine = WithReactorBeta(new ItemAmount(MatterMix, Kit));
        Refine(engine, 1, ReactorA);
        engine.Advance(1);
        Refine(engine, 1, ReactorB);

        engine.Advance(1);

        Assert.That(InHold(engine, MatterMix), Is.GreaterThan(0), "fixture: part of the kit is still in storage");
        var beta = engine.Snapshot.Executors.Single(e => e.Id == ReactorB).Room!;
        Assert.That(Room(engine, ReactorB).Batch, Is.Null);
        Assert.That((beta.Wait, beta.Missing), Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(MatterMix, Kit))));
        Assert.That(engine.PlanOrder(new OrderRequest(new ItemAmount(BasicMetals, 50_000), Recipe: SeparateBasic)).Shortages,
            Is.EqualTo(new[] { new Shortage(MatterMix, Kit) }), "planning reads the set-aside stock as gone too");
    }

    [Test]
    public void TwoRoomsCallingTheLastKit_TheHigherOrderGetsAllOfIt_AndTheOtherNamesWhatIsMissing()
    {
        // Reactor Beta's order is ranked first, though Reactor Alpha is declared first.
        var engine = WithReactorBeta(new ItemAmount(MatterMix, Kit));
        var first = Refine(engine, 1, ReactorB);
        var second = Refine(engine, 1, ReactorA);

        engine.Advance(1);

        Assert.That(Room(engine, ReactorB).Batch, Is.Not.Null);
        Assert.That(Room(engine, ReactorB).Batch!.Job, Is.EqualTo(first.Jobs.Single()));
        Assert.That(Room(engine, ReactorA).Batch, Is.Null);
        Assert.That(Hauls(engine, HaulPurpose.Call).Select(c => (c.Transfer.To, c.Transfer.Quantity)),
            Is.EqualTo(new[] { (ReactorBBuffer, (long?)Kit) }), "one room gets the whole kit, the other none of it");

        var alpha = engine.Snapshot.Executors.Single(e => e.Id == ReactorA).Room!;
        Assert.That(
            (alpha.Wait, alpha.Missing, alpha.SomebodyIsMakingIt, alpha.Job),
            Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(MatterMix, Kit), false, (TaskId?)second.Jobs.Single())));
    }

    [Test]
    public void ARoomWithNothingToCall_WaitsOnItsFirstJob_AndDoesNotSkip()
    {
        // The first order needs Matter Mix, of which there is none; the second could run on the
        // hydrogen storage holds, and is not started.
        var engine = WithHold(new ItemAmount(Hydrogen, 1_000_000));
        Refine(engine, 1);
        var second = Order(engine, BasicMetals, 20_000, SynthesizeBasic, ReactorA);

        engine.Advance(50);

        var reactor = engine.Snapshot.Executors.Single(e => e.Id == ReactorA);
        Assert.That((reactor.Room!.Wait, reactor.Room.Missing), Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(MatterMix, Kit))));
        Assert.That(reactor.Room.SomebodyIsMakingIt, Is.False, "nothing aboard makes Matter Mix");
        Assert.That(Job(engine, second).FirstStartedAtTick, Is.Null);
        Assert.That(Hauls(engine, HaulPurpose.Call), Is.Empty);
        Assert.That(reactor.Status, Is.EqualTo(ExecutorStatus.AllQueuedTasksBlocked));
        Assert.That(reactor.Utilization.MissingMaterial, Is.EqualTo(50));
    }

    [Test]
    public void ARoomWaitingOnHydrogen_SaysTheExtractorIsMakingIt()
    {
        // Ruling R9: hydrogen is neither a job nor a shortage, and the room says help is coming.
        var engine = WithHold(new ItemAmount(Hydrogen, 50_000));
        Order(engine, BasicMetals, 20_000, SynthesizeBasic, ReactorA);

        engine.Advance(1);

        var room = engine.Snapshot.Executors.Single(e => e.Id == ReactorA).Room!;
        Assert.That(room.Wait, Is.EqualTo(RoomWait.MissingMaterial));
        Assert.That(room.Missing!.Value.Item, Is.EqualTo(Hydrogen));
        Assert.That(room.SomebodyIsMakingIt, Is.True);
    }

    [Test]
    public void ARoomWaitingOnWhatAJobMakes_SaysSomebodyIsMakingIt()
    {
        // No metal in storage: the order refines it on Reactor Alpha first, and Factory Alpha's press
        // job waits for it, told that it is coming.
        var engine = WithHold(new ItemAmount(MatterMix, 1_000_000));
        var order = Order(engine, Component, 16_000, PressComponents);
        Assert.That(order.Jobs.Select(j => engine.State.Tasks.Task(j)!.ExecutorId), Is.EqualTo(new[] { ReactorA, FactoryA }),
            "fixture: the order refines its own metal");

        engine.Advance(1);

        var room = engine.Snapshot.Executors.Single(e => e.Id == FactoryA).Room!;
        Assert.That(
            (room.Wait, room.Missing, room.SomebodyIsMakingIt, room.Job),
            Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(BasicMetals, 80_000), true, (TaskId?)order.Jobs[1])));
    }

    [Test]
    public void ARerank_TakesEffectAfterTheBatchInHand()
    {
        var engine = Shipped.StockedEngine();
        Program(engine, ReactorA, Basic, 2);
        var first = Refine(engine, 4);
        var second = Refine(engine, 2);
        engine.Advance(1);
        var reactor = Room(engine, ReactorA);
        Assert.That(reactor.Batch!.Job, Is.EqualTo(first.Jobs.Single()));

        Assert.That(engine.Execute(new RankOrder(second.Id, 0)), Is.TypeOf<CommandAccepted>());

        while (reactor.Batch?.Job != second.Jobs.Single() && engine.State.Clock.Tick < 300)
        {
            Assert.That(reactor.Batch is null || reactor.Batch.Job == first.Jobs.Single(), "the batch in hand changed job");
            engine.Advance(1);
        }

        Assert.That(reactor.Batch!.Job, Is.EqualTo(second.Jobs.Single()));
        Assert.That(Job(engine, first).CompletedRuns, Is.EqualTo(2), "the batch in hand finished first, and only it");
        Assert.That(RunUntilComplete(engine, first.Id, 500), Is.GreaterThan(0));
        Assert.That(second.State, Is.EqualTo(OrderState.Complete));
    }

    [Test]
    public void ChangingTheProgramMidBatch_WaitsForTheNextCall()
    {
        var engine = Shipped.StockedEngine();
        var order = Refine(engine, 6);
        engine.Advance(1);
        var reactor = Room(engine, ReactorA);
        var inHand = reactor.Batch!;
        Assert.That(inHand.Kits, Is.EqualTo(1));

        Program(engine, ReactorA, Basic, 3);

        Assert.That(reactor.Batch, Is.SameAs(inHand));
        while (reactor.Batch == inHand && engine.State.Clock.Tick < 100)
        {
            Assert.That(inHand.Kits, Is.EqualTo(1), "the batch in hand is not resized");
            engine.Advance(1);
        }

        while (reactor.Batch is null && engine.State.Clock.Tick < 100)
        {
            engine.Advance(1);
        }

        Assert.That(reactor.Batch!.Kits, Is.EqualTo(3), "the next call takes the new batch size");
        Assert.That(Job(engine, order).CompletedRuns, Is.EqualTo(1));
    }

    [Test]
    public void AChangeover_StartsWhenTheBatchIsCalled_AndCosts60Ticks()
    {
        // Reactor Alpha is set up for separate_basic; separate_technical needs a changeover.
        var engine = Shipped.StockedEngine();
        var order = Order(engine, TechnicalMaterials, 1_250, SeparateTechnical, ReactorA);

        engine.Advance(1);

        var reactor = Room(engine, ReactorA);
        Assert.That(reactor.Batch, Is.Not.Null);
        Assert.That(reactor.SwitchOverRemaining, Is.EqualTo(59), "the tick of the call is the changeover's first");
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == ReactorA).Room!.Wait, Is.EqualTo(RoomWait.ChangingOver));
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == ReactorA).Status, Is.EqualTo(ExecutorStatus.SwitchingOver));

        RunUntilComplete(engine, order.Id, 200);

        Assert.That(Job(engine, order).FirstStartedAtTick, Is.EqualTo(61), "60 ticks of changeover, then the run");
        Assert.That(reactor.Configured, Is.EqualTo(SeparateTechnical));
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == ReactorA).Utilization.SwitchingOver, Is.EqualTo(60));
    }

    [Test]
    public void GoodsGoHomeToStorage_AndABotToTheHangar()
    {
        var engine = Shipped.StockedEngine();
        var metals = InHold(engine, BasicMetals);
        var mix = InHold(engine, MatterMix);
        var refining = Refine(engine, 2);

        RunUntilComplete(engine, refining.Id, 200);

        Assert.That(InHold(engine, BasicMetals) - metals, Is.EqualTo(100_000));
        Assert.That(mix - InHold(engine, MatterMix), Is.EqualTo(2 * Kit));
        Assert.That(engine.State.Vessel.Storages.Single(s => s.Id == ReactorABuffer).Stock.Sum(s => s.Amount), Is.Zero);
        Assert.That(refining.Delivered, Is.Zero, "a storage order's goods are home when they are made");

        var bot = Order(engine, ExtractionBot, 1_000);
        Assert.That(bot.Jobs.Select(j => engine.State.Tasks.Task(j)!.ExecutorId), Is.EqualTo(new[] { FactoryA }));
        RunUntilComplete(engine, bot.Id, 500);

        Assert.That(engine.Available(Hangar, ExtractionBot), Is.EqualTo(1_000));
        Assert.That(engine.Available(FactoryABuffer, ExtractionBot), Is.Zero);
        Assert.That(bot.Delivered, Is.EqualTo(1_000), "a bot's arrival at the hangar is counted");
        Assert.That(engine.State.Tasks.All.Where(t => t.Purpose != HaulPurpose.None), Is.Empty, "a finished haul is forgotten");
        Assert.That(engine.State.Tasks.Retired, Is.Empty, "and never put in the retired window");

        // The extractor and its line still journal as they always did; the rooms and their lines
        // write a job started, a job finished and an order complete, and nothing per haul or run.
        var journal = engine.State.Journal.Events
            .Where(e => e.Subject != Extractor01.Value && e.Subject != ExtractorOut.Value)
            .Select(e => e.Code).ToList();
        Assert.That(journal.Count(c => c == EventCode.JobStarted), Is.EqualTo(2));
        Assert.That(journal.Count(c => c == EventCode.JobFinished), Is.EqualTo(2));
        Assert.That(journal.Count(c => c == EventCode.OrderCompleted), Is.EqualTo(2));
        Assert.That(journal, Is.All.AnyOf(EventCode.JobStarted, EventCode.JobFinished, EventCode.OrderCompleted),
            "a call or a return writes no event");
    }

    [Test]
    public void ABotWaitingInItsRoom_StillTakesAHangarPlace()
    {
        // A bot made and not yet on its way: its run is done, so no job counts it, and it is not yet
        // aboard a line. It still takes a place, or a seventh bot could be ordered into its room.
        var engine = Shipped.StockedEngine();
        var bot = Order(engine, ExtractionBot, 1_000);
        var job = Job(engine, bot);
        var before = engine.PlanOrder(new OrderRequest(new ItemAmount(ExtractionBot, 6_000))).Refusal;
        Assert.That(before, Is.EqualTo(OrderPlanner.NoHangarPlace), "fixture: one bot on order leaves five places");

        while (job.CompletedRuns == 0 && engine.State.Clock.Tick < 500)
        {
            engine.Advance(1);
        }

        Assert.That(engine.Available(FactoryABuffer, ExtractionBot) + engine.State.Vessel.Transports.Single(t => t.Id == FactoryAHangar).CargoQuantity,
            Is.EqualTo(1_000), "fixture: the bot has not reached the hangar");
        Assert.That(engine.PlanOrder(new OrderRequest(new ItemAmount(ExtractionBot, 6_000))).Refusal, Is.EqualTo(OrderPlanner.NoHangarPlace));
        Assert.That(engine.PlanOrder(new OrderRequest(new ItemAmount(ExtractionBot, 5_000))).Refusal, Is.Null);
    }

    [Test]
    public void AFullStorage_StopsTheRoom_AndItSaysSo()
    {
        // A factory unit's kit is 10,000 kg of metal, 40% of Factory Alpha's room, and the unit a third
        // of it. With storage kept full, the first unit cannot go home, and the second kit and its
        // unit no longer fit beside it.
        var engine = Shipped.StockedEngine();
        var order = Order(engine, FactoryConstructionUnit, 2_000, AssembleFactoryUnit);
        var job = Job(engine, order);

        for (var tick = 0; tick < 400; tick++)
        {
            KeepStorageFull(engine);
            engine.Advance(1);
        }

        var room = engine.Snapshot.Executors.Single(e => e.Id == FactoryA);
        Assert.That(job.CompletedRuns, Is.EqualTo(1), "fixture: the first unit is made");
        Assert.That(engine.Available(FactoryABuffer, FactoryConstructionUnit), Is.EqualTo(1_000), "and cannot leave");
        Assert.That((room.Room!.Wait, room.Room.Missing), Is.EqualTo((RoomWait.StorageFull, (ItemAmount?)null)));
        Assert.That(room.Utilization.StorageFull, Is.GreaterThan(100));
        Assert.That(Room(engine, FactoryA).Batch, Is.Null);

        // Space appears (10,000 kg of Matter Mix taken out by hand, as an eject would), and the room
        // goes on by itself.
        var stock = engine.State.Vessel.Storages.Single(s => s.Id == ResourceStorage).Stock;
        var at = stock.FindIndex(s => s.Item == MatterMix);
        stock[at] = stock[at] with { Amount = stock[at].Amount - 10_000_000 };
        RunUntilComplete(engine, order.Id, 1_000);
        Assert.That(InHold(engine, FactoryConstructionUnit), Is.EqualTo(2_000));
    }

    /// <summary>Tops storage up with Matter Mix to exactly full, as a trip landing would.</summary>
    private static void KeepStorageFull(SimulationEngine engine)
    {
        var room = engine.Room(ResourceStorage, MatterMix);
        if (room <= 0)
        {
            return;
        }

        var stock = engine.State.Vessel.Storages.Single(s => s.Id == ResourceStorage).Stock;
        var at = stock.FindIndex(s => s.Item == MatterMix);
        stock[at] = stock[at] with { Amount = stock[at].Amount + room };
    }

    [Test]
    public void AKitThatWaitsForGoodsGoingHome_SaysGoodsLeaving_NotStorageFull()
    {
        // The first factory unit is made and sent home with room for it in storage. The next tick the
        // second kit (40% of the room) does not fit beside the unit (a third) and one run's output, but
        // the unit is on its way out: that is goods leaving, and storage is not full.
        var engine = Shipped.StockedEngine();
        var order = Order(engine, FactoryConstructionUnit, 2_000, AssembleFactoryUnit);
        var job = Job(engine, order);
        while (job.CompletedRuns == 0 && engine.State.Clock.Tick < 1_000)
        {
            engine.Advance(1);
        }

        engine.Advance(1);

        var room = engine.Snapshot.Executors.Single(e => e.Id == FactoryA).Room!;
        Assert.That(Room(engine, FactoryA).Batch, Is.Null, "fixture: the second kit was not called");
        Assert.That(Hauls(engine, HaulPurpose.Return).Where(r => r.Transfer.Item == FactoryConstructionUnit), Is.Not.Empty,
            "fixture: the unit is on its way home");
        Assert.That((room.Wait, room.Missing), Is.EqualTo((RoomWait.GoodsLeaving, (ItemAmount?)null)));
        Assert.That(UtilizationWindow.CategoryOf(RoomWait.GoodsLeaving), Is.EqualTo(UtilizationCategory.WaitingForDelivery));

        RunUntilComplete(engine, order.Id, 1_000);
    }

    [Test]
    public void AMakerBehindTheWaitingJobInItsOwnRoom_IsNotSomebodyMakingIt()
    {
        // Both jobs are Factory Alpha's. The bulkhead is planned while storage holds its components,
        // and they are gone before it is called; the press job that would make more is behind it in
        // the same room, which never skips its first job, so nobody is making them.
        var engine = WithHold(new ItemAmount(BasicMetals, 40_000_000), new ItemAmount(Component, 4_000));
        var bulkhead = Order(engine, Bulkhead, 1_000, AssembleBulkheads, FactoryA);
        var press = Order(engine, Component, 16_000, PressComponents, FactoryA);
        Assert.That((bulkhead.Jobs.Count, Job(engine, press).ExecutorId), Is.EqualTo((1, FactoryA)),
            "fixture: one bulkhead job, and the maker in the same room");
        var stock = engine.State.Vessel.Storages.Single(s => s.Id == ResourceStorage).Stock;
        stock.RemoveAll(s => s.Item == Component);

        engine.Advance(1);

        var room = engine.Snapshot.Executors.Single(e => e.Id == FactoryA).Room!;
        Assert.That(
            (room.Wait, room.Missing!.Value.Item, room.SomebodyIsMakingIt),
            Is.EqualTo((RoomWait.MissingMaterial, Component, false)));
    }

    [Test]
    public void GoodsThatCannotGoHome_StopTheBatchMidway_AndTheRoomSaysStorageFull()
    {
        // A batch of 26 bulkheads is called and has begun. Then storage is full and the room is full of
        // bulkheads that cannot go home, between two runs: the next kit's call has no room to load
        // into, and the bulkheads no room to go to. That is storage full, not a delivery on its way.
        // The room is filled by hand because play does not fill it: every kit a call loads frees 0.0018
        // of the hold, and the return line, stepped after the feed, sends 0.9 of a bulkhead home into
        // it, so a bulkhead batch beside a full hold finishes (fix report, task 5, round 1).
        var engine = WithHold(
            new ItemAmount(MatterMix, 1_000),
            new ItemAmount(BasicMetals, 30_000_000),
            new ItemAmount(Component, 200_000));
        Program(engine, FactoryA, Basic, 99);
        var order = Order(engine, Bulkhead, 26_000, AssembleBulkheads, FactoryA);
        var job = Job(engine, order);
        while ((job.CompletedRuns < 3 || Room(engine, FactoryA).Wait != RoomWait.WaitingForDelivery)
            && engine.State.Clock.Tick < 1_000)
        {
            engine.Advance(1);
        }

        var made = job.CompletedRuns;
        KeepStorageFull(engine);
        var buffer = engine.State.Vessel.Storages.Single(s => s.Id == FactoryABuffer).Stock;
        var stuck = engine.Room(FactoryABuffer, Bulkhead);
        var at = buffer.FindIndex(s => s.Item == Bulkhead);
        buffer[at] = buffer[at] with { Amount = buffer[at].Amount + stuck };
        for (var tick = 0; tick < 30; tick++)
        {
            KeepStorageFull(engine);
            engine.Advance(1);
        }

        var room = engine.Snapshot.Executors.Single(e => e.Id == FactoryA).Room!;
        Assert.That((Room(engine, FactoryA).Batch!.Kits, job.CompletedRuns, job.RunActive), Is.EqualTo((26, made, false)),
            "fixture: the batch stopped midway, between runs");
        Assert.That(made, Is.InRange(3, 25), "fixture: midway");
        Assert.That(Hauls(engine, HaulPurpose.Call).Where(c => c.LoadedQuantity < c.Transfer.Quantity), Is.Not.Empty,
            "fixture: kits of the batch are still to load");
        Assert.That(room.Wait, Is.EqualTo(RoomWait.StorageFull));

        // Space is made in storage, and the batch finishes by itself.
        var stock = engine.State.Vessel.Storages.Single(s => s.Id == ResourceStorage).Stock;
        var mix = stock.FindIndex(s => s.Item == MatterMix);
        stock[mix] = stock[mix] with { Amount = stock[mix].Amount - 60_000_000 };
        RunUntilComplete(engine, order.Id, 2_000);
        Assert.That(InHold(engine, Bulkhead), Is.EqualTo(26_000 + stuck));
    }

    [Test]
    public void TheExtractor_StillFillsStorageWithHydrogen()
    {
        var engine = Shipped.StockedEngine();
        var order = Refine(engine, 2);
        var hydrogen = InHold(engine, Hydrogen);

        engine.Advance(400);

        Assert.That(order.State, Is.EqualTo(OrderState.Complete), "fixture: orders run in this world");
        Assert.That(InHold(engine, Hydrogen), Is.GreaterThan(hydrogen));
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == Extractor01).Room, Is.Null, "the extractor runs no program");
    }

    [Test]
    public void AStorageOrderWithNoJob_CompletesOnceStorageCoversIt()
    {
        // Hydrogen: no job, and the extractor makes it by itself.
        var engine = Shipped.StockedEngine();
        var hydrogen = InHold(engine, Hydrogen);
        var order = Order(engine, Hydrogen, hydrogen + 20_000);
        Assert.That((order.Jobs.Count, order.State), Is.EqualTo((0, OrderState.Active)), "fixture: storage does not cover it yet");

        RunUntilComplete(engine, order.Id, 600);

        Assert.That(InHold(engine, Hydrogen), Is.GreaterThanOrEqualTo(hydrogen + 20_000));
    }

    [Test]
    public void AFinishedOrder_IsKeptInTheBook_WhileAHaulStillNamesIt()
    {
        // A cancelled order's goods may still be on their way home (Decision 9). The book drops the
        // oldest finished orders past its capacity, but not one a haul names, or the save would name an
        // order it no longer has and refuse to load.
        var engine = Shipped.StockedEngine();
        var named = Refine(engine, 1);
        engine.Advance(1);
        Assert.That(Hauls(engine, HaulPurpose.Call), Has.Count.EqualTo(1), "fixture: the kit is called");
        engine.FinishOrder(named, OrderState.Cancelled);

        for (var i = 0; i < OrderBook.FinishedCapacity + 5; i++)
        {
            var other = Order(engine, BasicMetals, 1_000);
            Assert.That(other.State, Is.EqualTo(OrderState.Complete), "fixture: storage covers it at once");
        }

        Assert.That(engine.State.Orders.Find(named.Id), Is.SameAs(named));
        Assert.That(engine.State.Tasks.Task(named.Jobs.Single()), Is.Not.Null);
        Assert.That(WorldSave.Read(WorldSave.Write(engine.Catalog, engine.State), engine.Catalog, Shipped.Scenarios).Succeeded, Is.True);

        // Once nothing names it, the next finished order lets it go.
        engine.Advance(60);
        Assert.That(engine.State.Tasks.All.Where(t => t.ForOrder == named.Id), Is.Empty, "fixture: its hauls have landed");
        Assert.That(Room(engine, ReactorA).Batch, Is.Null, "fixture: and its batch is done");
        Order(engine, BasicMetals, 1_000);
        Assert.That(engine.State.Orders.Find(named.Id), Is.Null);
        Assert.That(engine.State.Orders.All.Count(o => o.IsFinished), Is.EqualTo(OrderBook.FinishedCapacity));
    }

    [Test]
    public void SavingAtEveryTickOfAnOrder_ContinuesIdentically()
    {
        var catalog = Shipped.Catalog;
        var reference = Shipped.StockedEngine();
        var order = Order(reference, Bulkhead, 4_000);
        var ticks = RunUntilComplete(reference, order.Id, 5_000);

        var engine = Shipped.StockedEngine();
        Order(engine, Bulkhead, 4_000);
        for (var tick = 1L; tick <= ticks; tick++)
        {
            engine.Advance(1);
            if (tick % 7 == 0)
            {
                var result = WorldSave.Read(WorldSave.Write(catalog, engine.State), catalog, Shipped.Scenarios);
                Assert.That(result.Succeeded, Is.True, $"tick {tick}: " + string.Join("\n", result.Errors));
                engine = new SimulationEngine(catalog, result.State!);
            }
        }

        Assert.That(engine.State.Orders.All.Single().State, Is.EqualTo(OrderState.Complete));
        Assert.That(WorldSave.Write(catalog, engine.State), Is.EqualTo(WorldSave.Write(catalog, reference.State)));
    }
}
