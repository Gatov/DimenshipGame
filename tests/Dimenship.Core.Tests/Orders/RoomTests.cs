using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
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
        var order = Refine(engine, 15);
        var reactor = Room(engine, ReactorA);
        var seen = new HashSet<TaskId>();
        var calls = 0;
        var batches = 0;

        for (var tick = 0; tick < 1_000 && order.State == OrderState.Active; tick++)
        {
            var wasEmpty = reactor.Batch is null && reactor.PendingScrap == 0;
            engine.Advance(1);
            batches += wasEmpty && reactor.Batch is not null ? 1 : 0;
            foreach (var call in engine.State.Tasks.All.Where(t => t.Purpose == HaulPurpose.Call && seen.Add(t.Id)))
            {
                calls++;
                Assert.That(wasEmpty, Is.True, $"tick {engine.State.Clock.Tick}: {call.Id} was called into a room that was not empty");
            }
        }

        Assert.That(order.State, Is.EqualTo(OrderState.Complete));
        Assert.That((batches, calls), Is.EqualTo((2, 15)), "a stock order is called in batches of ten: ten kits, then five");
    }

    [Test]
    public void ABatch_IsWholeKits_AndStopsAtWhatTheJobNeeds()
    {
        var engine = Shipped.StockedEngine();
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
        Refine(engine, 5);

        engine.Advance(1);

        Assert.That(Room(engine, ReactorA).Batch!.Kits, Is.EqualTo(2));
        Assert.That(Hauls(engine, HaulPurpose.Call).Sum(c => c.Transfer.Quantity), Is.EqualTo(2 * Kit));
    }

    [Test]
    public void KitsTravelOneAfterAnother_SoTheFirstRunStartsBeforeTheBatchIsIn()
    {
        var engine = Shipped.StockedEngine();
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
        // Reactor Alpha's room holds 6,000 kg of Matter Mix: 23 kits, 5,750 kg, and room for one
        // run's 50 kg of Basic Metals. A twenty-fourth kit would fill it with no room for the output.
        // Thirty-two presses need 2,560 kg of metal, 52 runs, and its program asks for as many as there are.
        var engine = WithHold(new ItemAmount(MatterMix, 60 * Kit));
        Run(engine, ReactorA, "All that is needed",
            SpecPrograms.Job(new SetJob(BasicMetals, SpecPrograms.UpToNeed(99))), SpecPrograms.Load(new LoadJob(MatterMix)));
        Order(engine, Component, 32 * 16_000, PressComponents, FactoryA);

        engine.Advance(1);

        Assert.That(Room(engine, ReactorA).Batch!.Kits, Is.EqualTo(23));
        Assert.That(Hauls(engine, HaulPurpose.Call), Has.Count.EqualTo(23));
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
        // Factory Beta's order is ranked first, though Factory Alpha is declared first. Reactors do not
        // go by the rank: they call first, in declaration order (ReactorTests).
        var engine = WithFactoryBeta(new ItemAmount(Component, 16_000), new ItemAmount(TechnicalMaterials, 2_000));
        var first = Order(engine, Module, 4_000, AssembleModules, FactoryB);
        var second = Order(engine, Module, 4_000, AssembleModules, FactoryA);

        engine.Advance(1);

        Assert.That(Room(engine, FactoryB).Batch, Is.Not.Null);
        Assert.That(Room(engine, FactoryB).Batch!.Job, Is.EqualTo(first.Jobs.Single()));
        Assert.That(Room(engine, FactoryA).Batch, Is.Null);
        Assert.That(Hauls(engine, HaulPurpose.Call).Select(c => (c.Transfer.Item, c.Transfer.To, c.Transfer.Quantity)),
            Is.EqualTo(new[] { (Component, FactoryBBuffer, (long?)16_000), (TechnicalMaterials, FactoryBBuffer, (long?)1_000) }),
            "one room gets the whole kit, the other none of it");

        var alpha = engine.Snapshot.Executors.Single(e => e.Id == FactoryA).Room!;
        Assert.That(
            (alpha.Wait, alpha.Missing, alpha.SomebodyIsMakingIt, alpha.Job),
            Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(Component, 16_000), false, (TaskId?)second.Jobs.Single())));
    }

    [TestCase(10, 10, "first")]
    [TestCase(10, 20, "second")]
    public void ACall_RidesTheFastestBuiltLine_AndTheFirstDeclaredOfEquals(int first, int second, string carrier)
    {
        // Decision 3: the player no longer chooses lines, so the kernel's rule is the one the console
        // shows. The faster line carries the call even declared second, and of two equal lines the
        // first declared does, so a world never depends on anything but its own order.
        var ore = WorldBuilder.Ore;
        var buffer = new StorageId("reactor_buffer");
        var engine = new WorldBuilder()
            .Item(ore)
            .Item(WorldBuilder.Alloy)
            .Storage(WorldBuilder.Hold, StorageArchetype.FullHold, new ItemAmount(ore, 100))
            .Storage(buffer)
            .Schematic(new SchematicId("smelt"), new ItemAmount(WorldBuilder.Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(ore, 10))
            .Producer(new ExecutorId("reactor"), FacilityType.MatterReactor, null, storage: buffer)
            .Transport(new ExecutorId("first"), WorldBuilder.Hold, buffer, first)
            .Transport(new ExecutorId("second"), WorldBuilder.Hold, buffer, second)
            .Transport(new ExecutorId("home"), buffer, WorldBuilder.Hold, 10)
            .Engine();
        engine.PlaceOrder(engine.PlanOrder(new OrderRequest(new ItemAmount(WorldBuilder.Alloy, 1))));

        engine.Advance(1);

        var call = engine.State.Tasks.All.Single(t => t.Purpose == HaulPurpose.Call);
        Assert.That(call.ExecutorId, Is.EqualTo(new ExecutorId(carrier)));
    }

    [Test]
    public void ARoomWithNothingToCall_WaitsOnItsFirstJob_AndDoesNotSkip()
    {
        // The first order needs Matter Mix, of which there is none; the second could run on the
        // void dust storage holds, and is not started.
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
        // Ruling R9: void dust is neither a job nor a shortage, and the room says help is coming.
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
        // No Components in storage: the order presses them in Factory Beta first, and Factory Alpha's
        // module job waits for them, told that they are coming.
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 80_000), new ItemAmount(TechnicalMaterials, 1_000));
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(Module, 4_000), Rooms: new Dictionary<SchematicId, ExecutorId>
        {
            [PressComponents] = FactoryB, [AssembleModules] = FactoryA,
        }));
        Assert.That(engine.Execute(new PlaceOrder(plan)), Is.TypeOf<CommandAccepted>());
        var order = engine.State.Orders.All.Single();
        Assert.That(order.Jobs.Select(j => engine.State.Tasks.Task(j)!.ExecutorId), Is.EqualTo(new[] { FactoryB, FactoryA }),
            "fixture: the order presses its own components");

        engine.Advance(1);

        var room = engine.Snapshot.Executors.Single(e => e.Id == FactoryA).Room!;
        Assert.That(
            (room.Wait, room.Missing, room.SomebodyIsMakingIt, room.Job),
            Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(Component, 16_000), true, (TaskId?)order.Jobs[1])));
    }

    [Test]
    public void ARoomWaitingOnWhatAReactorMakes_SaysSomebodyIsMakingIt()
    {
        // No metal in storage: Reactor Alpha makes it because the press needs it, for no job of the order's.
        var engine = WithHold(new ItemAmount(MatterMix, 1_000_000));
        var order = Order(engine, Component, 16_000, PressComponents);

        engine.Advance(1);

        var room = engine.Snapshot.Executors.Single(e => e.Id == FactoryA).Room!;
        Assert.That(
            (room.Wait, room.Missing, room.SomebodyIsMakingIt, room.Job),
            Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(BasicMetals, 80_000), true, (TaskId?)order.Jobs.Single())));
    }

    // ------------------------------------------------------------------------------------------------
    // Help coming (random play's finding 8; spec Decision 6, a room "says whether help is coming"):
    // goods already made that will reach storage by themselves count as well as a job with runs left.
    // Factory Alpha's press needs a kit of 80 kg of Basic Metals that storage no longer has.
    // ------------------------------------------------------------------------------------------------

    /// <summary>
    /// Reactor Alpha refines 50 kg of metal for a stock order while storage's 80 kg, which the press planned
    /// on, is ejected, so the press waits on metal. The recipes for metal are then locked by hand: a reactor
    /// that can make it is help coming by itself, and these tests are about the goods already made.
    /// </summary>
    private static (SimulationEngine Engine, Order Refine) PressShortOfMetal()
    {
        var engine = WithHold(new ItemAmount(MatterMix, Kit), new ItemAmount(BasicMetals, 80_000));
        var refine = Refine(engine, 1, ReactorA);
        engine.Advance(1);
        Assert.That(Room(engine, ReactorA).Batch?.Job, Is.EqualTo(refine.Jobs.Single()), "fixture: the stock order is in hand");
        engine.State.Progress.UnlockedSchematics.Remove(SeparateBasic);
        engine.State.Progress.UnlockedSchematics.Remove(SynthesizeBasic);
        Order(engine, Component, 16_000, PressComponents, FactoryA);
        Assert.That(engine.Execute(new EjectStock(BasicMetals, 80_000)), Is.TypeOf<CommandAccepted>());
        return (engine, refine);
    }

    /// <summary>What Factory Alpha's room last read: its wait, what it lacks, and whether help is coming.</summary>
    private static (RoomWait Wait, ItemId? Missing, bool SomebodyIsMakingIt) PressReading(SimulationEngine engine)
    {
        var room = Room(engine, FactoryA);
        return (room.Wait, room.Missing?.Item, room.SomebodyIsMakingIt);
    }

    [Test]
    public void FinishedGoodsLeavingARoom_AreHelpComing()
    {
        var (engine, refine) = PressShortOfMetal();
        var job = Job(engine, refine);
        for (var tick = 0; tick < 200 && !job.IsFinished; tick++)
        {
            engine.Advance(1);
        }

        var home = Hauls(engine, HaulPurpose.Return).Single(h => h.Transfer.Item == BasicMetals);
        Assert.That((job.IsFinished, engine.Available(ReactorABuffer, BasicMetals), home.LoadedQuantity), Is.EqualTo((true, 50_000L, 0L)),
            "fixture: the refining is done and its metal is still in the room, leaving");

        engine.Advance(1);

        Assert.That(PressReading(engine), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)BasicMetals, true)));
    }

    [Test]
    public void AReturnNotYetLanded_IsHelpComing_AndOnceItHasLandedShortTheReadingTurnsFalse()
    {
        var (engine, refine) = PressShortOfMetal();
        var job = Job(engine, refine);
        for (var tick = 0; tick < 200 && !job.IsFinished; tick++)
        {
            engine.Advance(1);
        }

        engine.Advance(1);
        var aboard = 0;
        for (var tick = 0; tick < 50 && Hauls(engine, HaulPurpose.Return).Any(h => h.Transfer.Item == BasicMetals); tick++)
        {
            var home = Hauls(engine, HaulPurpose.Return).Single(h => h.Transfer.Item == BasicMetals);
            var onTheLine = home.LoadedQuantity > home.MovedQuantity;
            engine.Advance(1);
            if (onTheLine)
            {
                aboard++;
                Assert.That(PressReading(engine), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)BasicMetals, true)),
                    $"tick {engine.State.Clock.Tick}: the metal was on its way home");
            }
        }

        Assert.That(aboard, Is.GreaterThan(0), "fixture: the metal was seen on the line");
        Assert.That(InHold(engine, BasicMetals), Is.EqualTo(50_000), "fixture: it landed, short of a kit");

        engine.Advance(1);

        Assert.That(PressReading(engine), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)BasicMetals, false)),
            "what landed is not enough and nothing more is coming");
    }

    [Test]
    public void ALastRunInHand_OfACancelledOrder_IsHelpComing()
    {
        var (engine, refine) = PressShortOfMetal();
        var job = Job(engine, refine);
        for (var tick = 0; tick < 50 && !job.RunActive; tick++)
        {
            engine.Advance(1);
        }

        Assert.That(engine.Execute(new CancelOrder(refine.Id)), Is.TypeOf<CommandAccepted>());
        Assert.That(job.RunActive, Is.True, "fixture: a reactor's run finishes after a cancel");

        engine.Advance(1);

        Assert.That(job.RunActive, Is.True, "fixture: the run is still in hand");
        Assert.That(PressReading(engine), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)BasicMetals, true)));
    }

    /// <summary>
    /// Task 12, C: a call cut short by a hold keeps what it has aboard, which lands in a room that no
    /// longer wants it and goes straight back to storage. Some of the item is on its way there, so a
    /// room waiting for it is not told nobody is making it.
    /// </summary>
    [Test]
    public void ACallCutShort_WithCargoAboard_IsHelpComing()
    {
        var engine = WithReactorBeta(new ItemAmount(MatterMix, 2 * Kit));
        var first = Order(engine, BasicMetals, 100_000, SeparateBasic, ReactorA);
        for (var tick = 0; tick < 20 && !Hauls(engine, HaulPurpose.Call).Any(h => h.LoadedQuantity > 0); tick++)
        {
            engine.Advance(1);
        }

        Assert.That(engine.Execute(new HoldOrder(first.Id)), Is.TypeOf<CommandAccepted>());
        Assert.That(engine.Execute(new EjectStock(MatterMix, engine.Free(ResourceStorage, MatterMix))), Is.TypeOf<CommandAccepted>());
        Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorB);

        engine.Advance(1);

        var cut = Hauls(engine, HaulPurpose.Call).Single(h => h.Transfer.Item == MatterMix);
        Assert.That(cut.LoadedQuantity - cut.MovedQuantity, Is.GreaterThan(0), "fixture: Matter Mix is still aboard the cut call");
        Assert.That(Hauls(engine, HaulPurpose.Return), Is.Empty, "fixture: none of it has landed and been sent home yet");
        Assert.That(engine.Free(ResourceStorage, MatterMix), Is.Zero, "fixture: storage has none to call");
        var beta = Room(engine, ReactorB);
        Assert.That((beta.Wait, beta.Missing?.Item, beta.SomebodyIsMakingIt), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)MatterMix, true)));
        Assert.That(WaitLine(engine, ReactorB), Does.EndWith("ON THE WAY"), "and the room's words say so");
    }

    /// <summary>
    /// Fix round 1, item 2: a hold cuts the call, a release lets the room call the same job again, and
    /// the old call's cargo, still aboard, is more than the new batch needs, so the room will send it home
    /// as it lands. It was not counted, because the room's batch was again for the call's job with a kit
    /// to start, and a third room was told nobody was making the Matter Mix on its way back.
    /// </summary>
    [Test]
    public void ACallCutShort_ThenCalledAgainForTheSameJob_IsStillHelpComing()
    {
        var engine = WithReactorBeta(new ItemAmount(MatterMix, 3 * Kit));
        var first = Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorA);
        for (var tick = 0; tick < 20 && !Hauls(engine, HaulPurpose.Call).Any(h => h.LoadedQuantity > 0); tick++)
        {
            engine.Advance(1);
        }

        var cut = Hauls(engine, HaulPurpose.Call).Single();
        Assert.That(engine.Execute(new HoldOrder(first.Id)), Is.TypeOf<CommandAccepted>());
        Assert.That(engine.Execute(new ReleaseOrder(first.Id)), Is.TypeOf<CommandAccepted>());
        engine.Advance(1);

        var alpha = Room(engine, ReactorA);
        Assert.That(alpha.Batch is { } batch && batch.Job == cut.ForJob && batch.Started < batch.Kits, Is.True,
            "fixture: Alpha has called the same job again");
        Assert.That(cut.LoadedQuantity - cut.MovedQuantity, Is.GreaterThan(0), "fixture: the old call still has Matter Mix aboard");

        Assert.That(engine.Execute(new EjectStock(MatterMix, engine.Free(ResourceStorage, MatterMix))), Is.TypeOf<CommandAccepted>());
        Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorB);

        var beta = Room(engine, ReactorB);
        Assert.That((beta.Wait, beta.Missing?.Item, beta.SomebodyIsMakingIt), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)MatterMix, true)));
        Assert.That(WaitLine(engine, ReactorB), Does.EndWith("ON THE WAY"), "and the room's words say so");
    }

    /// <summary>
    /// Fix round 3 (the seven seeds of the 2,000-seed run on 198231e): goods in a room that its batch no
    /// longer wants, after a hold or cancel let the batch go, go home at the end of the next tick
    /// (<c>SendHome</c>). Every room is read before that, at the call, and the goods, neither aboard nor
    /// yet leaving, were not counted, so a room waiting for the item was told for one tick that nobody
    /// was making what was about to go home. Here, as in seed 836, Factory Alpha's components for its
    /// first modules order have landed and the Technical Materials are still aboard when that order is
    /// held; its next job, the second order's, wants components storage no longer has.
    /// </summary>
    [Test]
    public void GoodsInARoomThatNoLongerWantsThem_AreHelpComing_BeforeTheyAreSentHome()
    {
        var engine = WithHold(new ItemAmount(Component, 32_000), new ItemAmount(TechnicalMaterials, 2_000));
        engine.State.Vessel.Facilities.Single(f => f.Id == FactoryA).Configured = AssembleModules;
        var first = Order(engine, Module, 4_000, AssembleModules, FactoryA);
        Order(engine, Module, 4_000, AssembleModules, FactoryA);
        for (var tick = 0; tick < 20 && engine.Available(FactoryABuffer, Component) == 0; tick++)
        {
            engine.Advance(1);
        }

        Assert.That(
            (Room(engine, FactoryA).Batch?.Started, engine.Available(FactoryABuffer, Component), engine.Available(FactoryABuffer, TechnicalMaterials)),
            Is.EqualTo(((int?)0, 16_000L, 0L)), "fixture: the components have landed, and the run waits for the Technical Materials");
        Assert.That(engine.Execute(new EjectStock(Component, engine.Free(ResourceStorage, Component))), Is.TypeOf<CommandAccepted>());

        Assert.That(engine.Execute(new HoldOrder(first.Id)), Is.TypeOf<CommandAccepted>());

        var alpha = Room(engine, FactoryA);
        Assert.That((alpha.Batch, alpha.Wait, alpha.Missing?.Item, alpha.SomebodyIsMakingIt),
            Is.EqualTo(((Batch?)null, RoomWait.MissingMaterial, (ItemId?)Component, true)), "after the hold, while paused");
        Assert.That(WaitLine(engine, FactoryA), Does.EndWith("ON THE WAY"), "and the room's words say so");
        Assert.That(Hauls(engine, HaulPurpose.Return).Where(h => h.Transfer.Item == Component), Is.Empty,
            "fixture: nothing is sent home until the tick");

        engine.Advance(1);

        Assert.That((alpha.Wait, alpha.Missing?.Item, alpha.SomebodyIsMakingIt), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)Component, true)),
            "at the next tick's call, before the components are sent home");
        Assert.That(Hauls(engine, HaulPurpose.Return).Where(h => h.Transfer.Item == Component).Sum(h => h.Transfer.Quantity), Is.EqualTo(16_000),
            "fixture: the components were sent home at the end of that tick");
        Assert.That(WaitLine(engine, FactoryA), Does.EndWith("ON THE WAY"));
    }

    /// <summary>
    /// Fix round 3's neighbour: a cancel (seeds 872, 1197 and 1582 were cancels), a reactor (as in 1667,
    /// 872 and 1582), and another room waiting (as in 1667, where Reactor Beta held the Matter Mix and
    /// Reactor Alpha waited). Reactor Alpha's kit of Matter Mix has landed while it changes over, and its
    /// order is cancelled, which lets the batch go with nothing in hand; the kit goes home at the end of
    /// the next tick, and Reactor Beta, short of Matter Mix, must hear that some is coming meanwhile.
    /// </summary>
    [Test]
    public void AKitLeftInAnotherRoomByACancel_IsHelpComing_BeforeItIsSentHome()
    {
        var engine = WithReactorBeta(new ItemAmount(MatterMix, Kit));
        Room(engine, ReactorA).Configured = SeparateTechnical;
        var first = Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorA);
        for (var tick = 0; tick < 30 && engine.Available(ReactorABuffer, MatterMix) < Kit; tick++)
        {
            engine.Advance(1);
        }

        Assert.That((Room(engine, ReactorA).SwitchOverRemaining > 0, engine.Available(ReactorABuffer, MatterMix)), Is.EqualTo((true, Kit)),
            "fixture: the kit has landed while Alpha changes over");
        Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorB);
        var beta = Room(engine, ReactorB);
        Assert.That((beta.Wait, beta.Missing?.Item, beta.SomebodyIsMakingIt), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)MatterMix, false)),
            "fixture: while Alpha's batch wants its kit, nothing is coming for Beta");

        Assert.That(engine.Execute(new CancelOrder(first.Id)), Is.TypeOf<CommandAccepted>());

        Assert.That((Room(engine, ReactorA).Batch, beta.SomebodyIsMakingIt), Is.EqualTo(((Batch?)null, true)), "after the cancel, while paused");
        Assert.That(WaitLine(engine, ReactorB), Does.EndWith("ON THE WAY"));

        engine.Advance(1);

        Assert.That((beta.Wait, beta.Missing?.Item, beta.SomebodyIsMakingIt), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)MatterMix, true)),
            "at the next tick's call, before the kit is sent home");
        Assert.That(Hauls(engine, HaulPurpose.Return).Where(h => h.Transfer.Item == MatterMix).Sum(h => h.Transfer.Quantity), Is.EqualTo(Kit),
            "fixture: the kit was sent home at the end of that tick");
    }

    [Test]
    public void ALastRunWaitingToBePutDown_OfACancelledOrder_IsHelpComing()
    {
        var (engine, refine) = PressShortOfMetal();
        var job = Job(engine, refine);
        for (var tick = 0; tick < 50 && !job.RunActive; tick++)
        {
            engine.Advance(1);
        }

        // Storage and the reactor's room are filled by hand, so nothing leaves the room and the run's
        // 50 kg cannot be put down: goods that cannot go home still count (finding 2's misreading).
        Fill(engine, ResourceStorage, MatterMix);
        Fill(engine, ReactorABuffer, MatterMix);
        Assert.That(engine.Execute(new CancelOrder(refine.Id)), Is.TypeOf<CommandAccepted>());
        for (var tick = 0; tick < 50 && !job.RunAwaitingDeposit; tick++)
        {
            engine.Advance(1);
        }

        Assert.That(job.RunAwaitingDeposit, Is.True, "fixture: the run is made and waits to be put down");

        engine.Advance(1);

        Assert.That(PressReading(engine), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)BasicMetals, true)));
    }

    /// <summary>
    /// Power short goes to the oldest run in progress, by task id, and not to the room declared first
    /// (D3, Decision 4; <c>GrantPowerToRunsInProgress</c>). Reactor Beta's job is placed first and so is
    /// the older; Reactor Alpha is declared first, so visit order would feed it. The two runs drew power
    /// together last tick, and the capacity is then set one short of that.
    /// </summary>
    [Test]
    public void PowerShortOfTwoRuns_GoesToTheOlderJob_NotToTheRoomDeclaredFirst()
    {
        var engine = WithReactorBeta(new ItemAmount(MatterMix, 30 * Kit));
        var older = Refine(engine, 1, ReactorB);
        var younger = Refine(engine, 20, ReactorA);
        Assert.That(Job(engine, older).Id.Value, Is.LessThan(Job(engine, younger).Id.Value), "fixture: Reactor Beta's job is the older");
        long standing(ExecutorId room) => Shipped.Catalog.Facility(Room(engine, room).Archetype)!.StandingPowerDraw;
        bool bothDrew() =>
            Room(engine, ReactorA).PowerDrawLastTick > standing(ReactorA)
            && Room(engine, ReactorB).PowerDrawLastTick > standing(ReactorB)
            && Job(engine, older) is { RunActive: true, RunAwaitingDeposit: false }
            && Job(engine, younger) is { RunActive: true, RunAwaitingDeposit: false };
        for (var tick = 0; tick < 200 && !bothDrew(); tick++)
        {
            engine.Advance(1);
        }

        Assert.That(bothDrew(), Is.True, "fixture: both runs drew power together and are still in progress");
        engine.State.Vessel.Energy.Capacity = engine.State.Vessel.Energy.DrawLastTick - 1;

        engine.Advance(1);

        Assert.That((Room(engine, ReactorB).Wait, Room(engine, ReactorA).Wait), Is.EqualTo((RoomWait.None, RoomWait.NoPower)));
    }

    /// <summary>The journal's events about one room with the code a postpone for this reason writes.</summary>
    private static int PostponeEvents(SimulationEngine engine, ExecutorId room, PostponeReason reason) =>
        engine.State.Journal.Events.Count(e => e.Subject == room.Value && e.Code == PostponeReasons.EventCodeOf(reason));

    /// <summary>
    /// Fix round 1, item 7: a room's job says why it waits on its row and on its room, and writes no
    /// postpone event (room programs spec, Decision 11), as an order's job never did at 47449b3. Task 12
    /// narrowed the exclusion to hauls, and a room with no power wrote one at its first starved tick.
    /// </summary>
    [Test]
    public void ARoomStarvedOfPower_WritesNoPostponeEvent()
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.ReadyHull.WithHoldStock(new[] { new ItemAmount(MatterMix, Kit) }));
        state.Vessel.Energy.Capacity = 0;
        var engine = new SimulationEngine(Shipped.Catalog, state);
        Refine(engine, 1, ReactorA);
        for (var tick = 0; tick < 100 && Room(engine, ReactorA).Wait != RoomWait.NoPower; tick++)
        {
            engine.Advance(1);
        }

        Assert.That(Room(engine, ReactorA).Wait, Is.EqualTo(RoomWait.NoPower), "fixture: the room has its kit and no power");
        engine.Advance(5);

        Assert.That(PostponeEvents(engine, ReactorA, PostponeReason.InsufficientEnergy), Is.Zero);
    }

    /// <summary>The same for a run made whose output cannot be put down for a full room.</summary>
    [Test]
    public void ARoomWhoseOutputCannotBePutDown_WritesNoPostponeEvent()
    {
        var engine = WithHold(new ItemAmount(MatterMix, Kit));
        var refine = Refine(engine, 1, ReactorA);
        var job = Job(engine, refine);
        for (var tick = 0; tick < 50 && !job.RunActive; tick++)
        {
            engine.Advance(1);
        }

        Fill(engine, ResourceStorage, MatterMix);
        Fill(engine, ReactorABuffer, MatterMix);
        for (var tick = 0; tick < 100 && !job.RunAwaitingDeposit; tick++)
        {
            engine.Advance(1);
        }

        Assert.That(job.RunAwaitingDeposit, Is.True, "fixture: the run is made and waits to be put down");
        engine.Advance(5);

        Assert.That(PostponeEvents(engine, ReactorA, PostponeReason.DestinationFull), Is.Zero);
    }

    /// <summary>Adds as much of an item to a storage as it has room for.</summary>
    private static void Fill(SimulationEngine engine, StorageId storage, ItemId item)
    {
        var stock = engine.State.Vessel.Storages.Single(s => s.Id == storage).Stock;
        var room = engine.Room(storage, item);
        var at = stock.FindIndex(s => s.Item == item);
        if (at < 0)
        {
            stock.Add(new StoredItem(item, room));
        }
        else
        {
            stock[at] = stock[at] with { Amount = stock[at].Amount + room };
        }
    }

    [Test]
    public void ADeliveryToASlot_IsNotHelpComing()
    {
        var engine = WithHold(new ItemAmount(Component, 16_000), new ItemAmount(TechnicalMaterials, 1_000));
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(Component, 16_000), ReactorBBuffer));
        Assert.That(plan.Refusal, Is.Null, "fixture: the components can be sent to Reactor Beta's slot");
        Assert.That(engine.Execute(new PlaceOrder(plan)), Is.TypeOf<CommandAccepted>());
        var modules = Order(engine, Module, 4_000, AssembleModules, FactoryA);
        Assert.That(modules.Jobs, Has.Count.EqualTo(1), "fixture: the modules plan on the components in storage");

        engine.Advance(1);

        Assert.That(Hauls(engine, HaulPurpose.Delivery).Select(h => (h.Transfer.Item, h.Transfer.To)),
            Is.EqualTo(new[] { (Component, ReactorBBuffer) }), "fixture: the components are being delivered to the slot");
        Assert.That(PressReading(engine), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)Component, false)));
    }

    /// <summary>Launch Pad 1 built with a kit of Matter Mix in its hold, storage empty, and a refining ordered.</summary>
    private static SimulationEngine MixInThePadsHold()
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.ReadyHull.WithHoldStock(Array.Empty<ItemAmount>()));
        state.Vessel.Facilities.Single(f => f.Id == DockA).Built = true;
        state.Vessel.Storages.Single(s => s.Id == DockAHold).Stock.Add(new StoredItem(MatterMix, Kit));
        var engine = new SimulationEngine(Shipped.Catalog, state);
        Refine(engine, 1, ReactorA);
        return engine;
    }

    [Test]
    public void CargoInAPadsHold_NobodyIsUnloading_IsNotHelpComing()
    {
        var engine = MixInThePadsHold();

        engine.Advance(1);

        var room = Room(engine, ReactorA);
        Assert.That((room.Wait, room.Missing?.Item, room.SomebodyIsMakingIt), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)MatterMix, false)),
            "the player must unload it");
    }

    [Test]
    public void AnUnloadingNotYetLanded_IsHelpComing()
    {
        var engine = MixInThePadsHold();
        Assert.That(engine.Execute(new UnloadPad(DockA)), Is.TypeOf<CommandAccepted>());

        engine.Advance(1);

        var room = Room(engine, ReactorA);
        Assert.That((room.Wait, room.Missing?.Item, room.SomebodyIsMakingIt), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)MatterMix, true)));
    }

    /// <summary>
    /// A room whose program takes no ordered work stands beside its orders until the player acts, and is help all the
    /// same to a room short of what its own lines make: it takes the part up at the next call. Counted as stuck, it
    /// had the waiting room told that nobody was making what was about to be made.
    /// </summary>
    [Test]
    public void ARoomThatTakesNoOrderedWork_IsStillHelp_ForWhatItsOwnLinesMake()
    {
        var engine = FactoriesShortOfComponents();
        FacilityProgramPlayTests.BetaOnlyMakesNeededParts(engine);
        Order(engine, Component, 16_000, PressComponents, FactoryB);
        engine.Advance(1);
        Assert.That(Room(engine, FactoryB).Wait, Is.EqualTo(RoomWait.NoOrderedWorkRule), "fixture");

        // Read while paused: Factory Beta still says what it said before anything needed its parts.
        Run(engine, FactoryA, "Modules", SpecPrograms.MakesEach(Module), SpecPrograms.LoadWhatJobNeeds);

        Assert.That(PressReading(engine), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)Component, true)));
    }

    /// <summary>
    /// Two orders may send goods to one place in one tick, and the second must count what the first is sending. The whole
    /// call is decided before any haul is made, so storage alone cannot say so: decided without it, both would send all
    /// that fits, and one haul would wait at storage for good.
    /// </summary>
    [Test]
    public void TwoOrdersSentToOnePlace_TogetherSendNoMoreThanItHolds()
    {
        var engine = WithFactoryBeta(new ItemAmount(Component, 500_000_000));
        Assert.That(engine.Room(FactoryBBuffer, Component), Is.EqualTo(800_000), "fixture: less than either order");
        for (var order = 0; order < 2; order++)
        {
            var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(Component, 1_000_000), FactoryBBuffer));
            Assert.That(engine.Execute(new PlaceOrder(plan)), Is.TypeOf<CommandAccepted>());
        }

        engine.Advance(1);

        Assert.That(Hauls(engine, HaulPurpose.Delivery).Select(h => h.Transfer.Quantity), Is.EqualTo(new long?[] { 800_000 }));
    }

    /// <summary>
    /// The rooms are read one after another, so a room read first asks of a later one what it said a tick ago. That is
    /// why a room's wait is saved: with Factory Beta's last word lost, Factory Alpha is told for a tick that help is
    /// coming, and a loaded world would read otherwise than the one that was saved.
    /// </summary>
    [TestCase(false, "NEEDS 32 COMPONENTS · NOBODY IS MAKING THEM")]
    [TestCase(true, "NEEDS 32 COMPONENTS · BEING MADE")]
    public void ARoomAskedFirst_ReadsWhatAStuckRoomSaidLast(bool forgotten, string says)
    {
        var engine = FactoriesShortOfComponents();
        Run(engine, FactoryA, "Modules", SpecPrograms.MakesEach(Module), SpecPrograms.LoadWhatJobNeeds);
        Run(engine, FactoryB, "Never loads", SpecPrograms.MakesEach(Component), SpecPrograms.NeverLoads);
        engine.Advance(3);
        Assert.That(Room(engine, FactoryB).Wait, Is.EqualTo(RoomWait.NoLoadRule), "fixture");

        if (forgotten)
        {
            Room(engine, FactoryB).Wait = RoomWait.NoOrders;
        }

        engine.Advance(1);

        Assert.That(WaitLine(engine, FactoryA), Is.EqualTo(says));
    }

    /// <summary>
    /// What a room says is a reading only: nothing the rooms do reads it, though another room's reading may
    /// (<see cref="ARoomAskedFirst_ReadsWhatAStuckRoomSaidLast"/>). A busy vessel (refining, pressing, modules,
    /// bulkheads, and a cancel that leaves Scrap to recycle) is played with what every room said altered after every
    /// tick, and the worlds stay the same in everything else, the counted time included. Its last order that can end does
    /// by tick 300, and it stops at the counted window's length, because a longer play pushes the busy ticks out of it.
    /// No room here comes to wait for its goods to leave. The status and block reason are written from the wait and
    /// are not altered.
    /// </summary>
    [Test]
    public void WhatARoomSays_ChangesNothingTheRoomsDo()
    {
        static void Forget(FacilityInstance room)
        {
            room.Wait = RoomWait.NoOrders;
            room.Missing = null;
            room.SomebodyIsMakingIt = false;
        }

        static string Play(Action<FacilityInstance> alter)
        {
            var engine = Shipped.StockedEngine();
            Program(engine, FactoryA, Basic, 3);
            var press = Order(engine, Component, 64_000, PressComponents, FactoryA);
            Order(engine, Module, 8_000);
            Order(engine, Bulkhead, 2_000);
            Refine(engine, 4, ReactorA);
            for (var tick = 0; tick < UtilizationWindow.DefaultWindowTicks; tick++)
            {
                if (tick == 20)
                {
                    Assert.That(engine.Execute(new CancelOrder(press.Id)), Is.TypeOf<CommandAccepted>());
                    Order(engine, BasicMetals, 72_000, new SchematicId("recycle_scrap"));
                }

                engine.Advance(1);
                engine.State.Vessel.Facilities.ForEach(alter);
            }

            // What the rooms say is all the worlds may differ in, so it is left out of every save.
            engine.State.Vessel.Facilities.ForEach(Forget);
            return WorldSave.Write(engine.Catalog, engine.State);
        }

        var untouched = Play(_ => { });

        Assert.That(Play(room => room.SomebodyIsMakingIt = !room.SomebodyIsMakingIt), Is.EqualTo(untouched), "help coming inverted");
        Assert.That(Play(Forget), Is.EqualTo(untouched), "every room's wait forgotten");
    }

    [Test]
    public void ARerank_TakesEffectAfterTheBatchInHand()
    {
        var engine = Shipped.StockedEngine();
        Program(engine, FactoryA, Basic, 2);
        var first = Order(engine, Component, 4 * 16_000, PressComponents, FactoryA);
        var second = Order(engine, Component, 2 * 16_000, PressComponents, FactoryA);
        engine.Advance(1);
        var factory = Room(engine, FactoryA);
        Assert.That(factory.Batch!.Job, Is.EqualTo(first.Jobs.Single()));

        Assert.That(engine.Execute(new RankOrder(second.Id, 0)), Is.TypeOf<CommandAccepted>());

        while (factory.Batch?.Job != second.Jobs.Single() && engine.State.Clock.Tick < 300)
        {
            Assert.That(factory.Batch is null || factory.Batch.Job == first.Jobs.Single(), "the batch in hand changed job");
            engine.Advance(1);
        }

        Assert.That(factory.Batch!.Job, Is.EqualTo(second.Jobs.Single()));
        Assert.That(Job(engine, first).CompletedRuns, Is.EqualTo(2), "the batch in hand finished first, and only it");
        Assert.That(RunUntilComplete(engine, first.Id, 500), Is.GreaterThan(0));
        Assert.That(second.State, Is.EqualTo(OrderState.Complete));
    }

    [Test]
    public void ChangingTheProgramMidBatch_WaitsForTheNextCall()
    {
        var engine = Shipped.StockedEngine();
        var order = Order(engine, Component, 6 * 16_000, PressComponents, FactoryA);
        engine.Advance(1);
        var factory = Room(engine, FactoryA);
        var inHand = factory.Batch!;
        Assert.That(inHand.Kits, Is.EqualTo(1));

        Program(engine, FactoryA, Basic, 3);

        Assert.That(factory.Batch, Is.SameAs(inHand));
        while (factory.Batch == inHand && engine.State.Clock.Tick < 100)
        {
            Assert.That(inHand.Kits, Is.EqualTo(1), "the batch in hand is not resized");
            engine.Advance(1);
        }

        while (factory.Batch is null && engine.State.Clock.Tick < 100)
        {
            engine.Advance(1);
        }

        Assert.That(factory.Batch!.Kits, Is.EqualTo(3), "the next call takes the new batch size");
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

    /// <summary>
    /// Final fix wave, item 3: a room waiting for its kit to come in, or for its goods to go home, is short
    /// of nothing, so it names no postpone reason. Both read InsufficientInputMaterial, which was saved and
    /// on the snapshot, so any reader of the executor's reason was told the room lacked input it had
    /// called and was receiving. A room missing material still names it.
    /// </summary>
    [Test]
    public void ARoomWaitingForDeliveryOrForGoodsLeaving_NamesNoPostponeReason_AndOneMissingMaterialStillDoes()
    {
        var engine = Shipped.StockedEngine();
        Refine(engine, 3);
        engine.Advance(1);
        AssertReason(engine, ReactorA, RoomWait.WaitingForDelivery, null);

        var factory = Shipped.StockedEngine();
        var order = Order(factory, FactoryConstructionUnit, 2_000, AssembleFactoryUnit);
        var job = Job(factory, order);
        while (job.CompletedRuns == 0 && factory.State.Clock.Tick < 1_000)
        {
            factory.Advance(1);
        }

        factory.Advance(1);
        AssertReason(factory, FactoryA, RoomWait.GoodsLeaving, null);

        var (shortOfMetal, _) = PressShortOfMetal();
        shortOfMetal.Advance(1);
        AssertReason(shortOfMetal, FactoryA, RoomWait.MissingMaterial, PostponeReason.InsufficientInputMaterial);

        static void AssertReason(SimulationEngine engine, ExecutorId id, RoomWait wait, PostponeReason? reason)
        {
            var executor = engine.Snapshot.Executors.Single(e => e.Id == id);
            Assert.That((executor.Room!.Wait, executor.Status, executor.BlockReason),
                Is.EqualTo((wait, ExecutorStatus.AllQueuedTasksBlocked, reason)), $"{wait}: the snapshot");
            Assert.That(Room(engine, id).BlockReason, Is.EqualTo(reason), $"{wait}: the state a save writes");
        }
    }

    /// <summary>
    /// Final fix wave, item 5: a room whose program the catalog does not hold ran the catalog's first
    /// program instead, in silence. A save naming one is refused at load (CheckDrift) and SetRoomProgram
    /// refuses one, so only a state built by hand reaches the call; it now stops there, naming the room
    /// and the program, rather than calling kits by a program the player never chose.
    /// </summary>
    [Test]
    public void ARoomWhoseProgramTheCatalogDoesNotHold_StopsTheCall_NamingTheRoomAndTheProgram_NeverRunsAnother()
    {
        var engine = Shipped.StockedEngine();
        Refine(engine, 3);
        Room(engine, ReactorA).Program = new ProgramId("no_such_program");

        var thrown = Assert.Throws<InvalidOperationException>(() => engine.Advance(1));

        Assert.That(thrown!.Message, Does.Contain(ReactorA.ToString()).And.Contain("no_such_program"));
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
        Assert.That((Room(engine, FactoryA).Batch!.Kits, job.CompletedRuns, job.RunActive), Is.EqualTo((21, made, false)),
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
        // Void dust: no job, and the extractor makes it by itself.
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
            var other = Order(engine, MatterMix, 1_000);
            Assert.That(other.State, Is.EqualTo(OrderState.Complete), "fixture: storage covers it at once");
        }

        Assert.That(engine.State.Orders.Find(named.Id), Is.SameAs(named));
        Assert.That(engine.State.Tasks.Task(named.Jobs.Single()), Is.Not.Null);
        Assert.That(WorldSave.Read(WorldSave.Write(engine.Catalog, engine.State), engine.Catalog, Shipped.ReadyScenarios).Succeeded, Is.True);

        // Once nothing names it, the next finished order lets it go.
        engine.Advance(60);
        Assert.That(engine.State.Tasks.All.Where(t => t.ForOrder == named.Id), Is.Empty, "fixture: its hauls have landed");
        Assert.That(Room(engine, ReactorA).Batch, Is.Null, "fixture: and its batch is done");
        Order(engine, MatterMix, 1_000);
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
                var result = WorldSave.Read(WorldSave.Write(catalog, engine.State), catalog, Shipped.ReadyScenarios);
                Assert.That(result.Succeeded, Is.True, $"tick {tick}: " + string.Join("\n", result.Errors));
                engine = new SimulationEngine(catalog, result.State!);
            }
        }

        Assert.That(engine.State.Orders.All.Single().State, Is.EqualTo(OrderState.Complete));
        Assert.That(WorldSave.Write(catalog, engine.State), Is.EqualTo(WorldSave.Write(catalog, reference.State)));
    }
}
