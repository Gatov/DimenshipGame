using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Orders;
using Dimenship.Core.Tests.Programs;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// The shell's projections read orders (room programs plan, Tasks 10 and 12): a slot's construction,
/// its space, a build's quote, a room's standing, what is where, and the snapshot's free stock. Each is
/// driven on the shipped vessel the way the shell drives it, by placing an order.
/// </summary>
public class OrderProjectionsTests
{
    private static OrderPlan PlanToBuild(SimulationEngine engine, ExecutorId slot)
    {
        var facility = engine.State.Vessel.Facilities.Single(f => f.Id == slot);
        var order = ConstructionOrder.For(engine.Catalog.Facility(facility.Archetype)!, facility.Id, facility.LocalStorage)!;
        return engine.PlanOrder(order.Request);
    }

    private static OrderId Place(SimulationEngine engine, OrderPlan plan)
    {
        var result = engine.Execute(new PlaceOrder(plan));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return ((CommandAccepted)result).Order!.Value;
    }

    [Test]
    public void AConstructionOrder_IsFollowedFromQueuedThroughMakingToBuilt()
    {
        var engine = Shipped.Engine();
        var order = Place(engine, PlanToBuild(engine, DefaultVessel.DockA));

        var queued = ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA);
        Assert.That((queued.Phase, queued.Order), Is.EqualTo((ConstructionPhase.Queued, (OrderId?)order)));
        Assert.That(ConstructionProgress.ActiveOrder(engine.Snapshot, DefaultVessel.DockA), Is.EqualTo(order));

        var phases = new List<ConstructionPhase>();
        for (var tick = 0; tick < 3_000 && !engine.Snapshot.Executors.Single(e => e.Id == DefaultVessel.DockA).Built; tick++)
        {
            engine.Advance(1);
            var phase = ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA).Phase;
            if (phases.Count == 0 || phases[^1] != phase)
            {
                phases.Add(phase);
            }
        }

        Assert.That(phases, Does.Contain(ConstructionPhase.ProducingUnit));
        Assert.That(phases[^1], Is.EqualTo(ConstructionPhase.Complete));
        Assert.That(ConstructionProgress.ActiveOrder(engine.Snapshot, DefaultVessel.DockA), Is.Null, "once built");
    }

    /// <summary>
    /// Fix round 1, item 5: a call still on its way into the room is not this slot's work unless it
    /// serves one of this order's jobs. Another order's call, cut short by a cancel and still carrying its
    /// cargo into the same room, read the slot's order as begun before the room had called anything for it.
    /// </summary>
    [Test]
    public void AnotherOrdersCallIntoTheSameRoom_DoesNotBeginThisSlotsConstruction()
    {
        var engine = Shipped.Engine();
        var plan = PlanToBuild(engine, DefaultVessel.DockA);
        var first = plan.Job!;
        var made = engine.Catalog.Schematics.Get(first.Schematic).Output;
        var other = OrderEngine.Order(engine, made.Item, made.Quantity, first.Schematic, first.Room);
        for (var tick = 0; tick < 30 && !OrderEngine.Hauls(engine, HaulPurpose.Call).Any(h => h.LoadedQuantity > 0); tick++)
        {
            engine.Advance(1);
        }

        Assert.That(engine.Execute(new CancelOrder(other.Id)), Is.InstanceOf<CommandAccepted>());
        Assert.That(OrderEngine.Hauls(engine, HaulPurpose.Call).Any(h => h.ForOrder == other.Id && h.Transfer.To == OrderEngine.Room(engine, first.Room).LocalStorage),
            Is.True, "fixture: the other order's call is still on its way into the room");

        var order = Place(engine, PlanToBuild(engine, DefaultVessel.DockA));

        Assert.That(ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA).Phase, Is.EqualTo(ConstructionPhase.Queued));
    }

    [Test]
    public void ACancelledConstructionOrder_LeavesTheSlotUnplanned_AndOffersBuildAgain()
    {
        var engine = Shipped.Engine();
        var order = Place(engine, PlanToBuild(engine, DefaultVessel.DockA));
        Assert.That(engine.Execute(new CancelOrder(order)), Is.InstanceOf<CommandAccepted>());

        Assert.That(ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA).Phase, Is.EqualTo(ConstructionPhase.Unplanned));
        Assert.That(ConstructionProgress.ActiveOrder(engine.Snapshot, DefaultVessel.DockA), Is.Null);
    }

    [Test]
    public void ABuildQuote_ReadsTheOrderPlan_ItsRoomItsCostAndNoBlock()
    {
        var engine = Shipped.Engine();
        var plan = PlanToBuild(engine, DefaultVessel.DockA);

        var quote = BuildQuote.For(plan, engine.Snapshot, engine.Catalog);

        Assert.That(quote.Slot, Is.EqualTo(DefaultVessel.DockA));
        Assert.That(quote.Unit, Is.EqualTo(DefaultVessel.MissionDockConstructionUnit));
        Assert.That(quote.MadeAt, Is.EqualTo(plan.Job!.Room));
        Assert.That(quote.Takes, Is.EqualTo(plan.Takes));
        Assert.That(quote.TakesWords, Is.EqualTo(new[] { "IN STORAGE" }), "the opening has the pad's metal");
        Assert.That(quote.Notes, Is.Empty);
        Assert.That(quote.Committable, Is.True);
        Assert.That(quote.EstimatedTicks, Is.EqualTo(plan.EstimatedTicks));
    }

    [Test]
    public void ABuildQuote_ForARefusedPlan_IsNotCommittable_AndSaysWhy()
    {
        var engine = Shipped.Engine();
        var plan = PlanToBuild(engine, DefaultVessel.DockA) with { Refusal = "No." };

        var quote = BuildQuote.For(plan, engine.Snapshot, engine.Catalog);

        Assert.That(quote.Committable, Is.False);
        Assert.That(quote.Refusal, Is.EqualTo("No."));
    }

    [Test]
    public void ASpaceBeingPrepared_NamesTheOrderBringingItsBulkheads_AndOffersOnlyTheRest()
    {
        var engine = Shipped.Engine();
        Assert.That(engine.Execute(new PrepareSpace(DefaultVessel.DockB)), Is.InstanceOf<CommandAccepted>());
        var hold = engine.State.Vessel.Hold;
        var before = SpacePreparation.For(engine.Snapshot, DefaultVessel.DockB, hold)!;
        Assert.That(before.Order, Is.Null);
        Assert.That(before.Remainder, Is.Not.Null, "fixture: the space owes bulkheads");

        var order = Place(engine, engine.PlanOrder(before.Remainder!));

        var after = SpacePreparation.For(engine.Snapshot, DefaultVessel.DockB, hold)!;
        Assert.That(after.Order, Is.EqualTo(order));
        Assert.That(after.Remainder, Is.Null, "the order covers everything owed");
    }

    [Test]
    public void TheSnapshotsHeldStock_CountsWhatARoomsCallHasSetAside()
    {
        // Free stock is what an order may plan on and an eject may take; stock a call has set aside and
        // its line has not loaded is neither, so the snapshot's held part counts it.
        var engine = Shipped.Engine();
        var before = Stock(engine.Snapshot, DefaultVessel.BasicMetals);
        OrderEngine.Order(engine, DefaultVessel.Component, 16_000);
        engine.Advance(1);

        var after = Stock(engine.Snapshot, DefaultVessel.BasicMetals);
        var setAside = engine.State.Tasks.All
            .Where(t => !t.IsFinished && t.Purpose == HaulPurpose.Call)
            .Sum(t => t.Script.Action is Dimenship.Core.Production.Transfer { Item: var item, Quantity: { } quantity } && item == DefaultVessel.BasicMetals
                ? quantity - t.LoadedQuantity
                : 0);
        Assert.That(before.Held, Is.Zero);
        Assert.That(setAside, Is.GreaterThan(0), "fixture: the call has metal still to load");
        Assert.That(after.Held, Is.EqualTo(setAside));
    }

    [Test]
    public void ARoomOnItsProgram_StandsAsItsWaitSays()
    {
        var engine = Shipped.Engine();
        OrderEngine.Order(engine, DefaultVessel.Component, 32_000);
        engine.Advance(1);
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == DefaultVessel.FactoryA).Room!.Wait, Is.EqualTo(RoomWait.WaitingForDelivery),
            "fixture");

        Assert.That(ExecutorCondition.For(engine.Snapshot, DefaultVessel.FactoryA).Standing, Is.EqualTo(ExecutorStanding.Waiting));

        var working = AdvanceUntil(engine, s => s.Executors.Single(e => e.Id == DefaultVessel.FactoryA).Room!.Wait == RoomWait.None);
        Assert.That(ExecutorCondition.For(working, DefaultVessel.FactoryA).Standing, Is.EqualTo(ExecutorStanding.Working));
        Assert.That(ExecutorCondition.For(working, DefaultVessel.ReactorB).Standing, Is.EqualTo(ExecutorStanding.Unbuilt));
    }

    [Test]
    public void ARoomWaitingForItsKit_IsNotSaidToMissInput_AndItsCardReadsWhatItsInspectorReads()
    {
        // A kit on its line is not missing input (task 11 addendum, items 12 and 13): the card's cause
        // is the inspector's wait line, word for word, and no postponement reason is put in its mouth.
        var engine = Shipped.Engine();
        OrderEngine.Order(engine, DefaultVessel.Component, 32_000);
        engine.Advance(1);

        var waiting = ExecutorCondition.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.FactoryA);
        Assert.That(waiting.Standing, Is.EqualTo(ExecutorStanding.Waiting));
        Assert.That(waiting.Reason, Is.Null);
        Assert.That(waiting.Cause, Is.EqualTo("WAITING FOR DELIVERY"));
        Assert.That(waiting.Cause, Is.EqualTo(WaitText.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.FactoryA)));

        var working = AdvanceUntil(engine, s => s.Executors.Single(e => e.Id == DefaultVessel.FactoryA).Room!.Wait == RoomWait.None);
        Assert.That(ExecutorCondition.For(working, Shipped.Catalog, DefaultVessel.FactoryA).Cause, Is.Null, "working needs no cause");
        Assert.That(ExecutorCondition.For(working, DefaultVessel.FactoryA).Cause, Is.Null, "the catalog-free reading words nothing");
    }

    [Test]
    public void ARoomWhoseFinishedGoodsAreLeaving_IsNotSaidToMissInput()
    {
        // RoomTests' own fixture for goods leaving: the second factory unit's kit waits on the first going home.
        var engine = Shipped.StockedEngine();
        OrderEngine.Order(engine, DefaultVessel.FactoryConstructionUnit, 2_000, DefaultVessel.AssembleFactoryUnit);
        var leaving = AdvanceUntil(engine, s => s.Executors.Single(e => e.Id == DefaultVessel.FactoryA).Room!.Wait == RoomWait.GoodsLeaving);
        Assert.That(leaving.Executors.Single(e => e.Id == DefaultVessel.FactoryA).Room!.Wait, Is.EqualTo(RoomWait.GoodsLeaving), "fixture");

        var condition = ExecutorCondition.For(leaving, Shipped.Catalog, DefaultVessel.FactoryA);
        Assert.That(condition.Reason, Is.Null);
        Assert.That(condition.Cause, Is.EqualTo(WaitText.For(leaving, Shipped.Catalog, DefaultVessel.FactoryA)));
    }

    [Test]
    public void ARoomWaitingForDelivery_AfterARunWaitedForRoom_IsNotReadAsBlocked()
    {
        // A job postponed once for want of room keeps its last reason while the room goes on to wait
        // for its next kit; the old reading took that reason as output the room could not put down.
        var engine = Shipped.Engine();
        OrderEngine.Order(engine, DefaultVessel.Component, 32_000);
        var snapshot = AdvanceUntil(engine, s => s.Executors.Single(e => e.Id == DefaultVessel.FactoryA).Room!.Wait == RoomWait.WaitingForDelivery
            && s.Tasks.Any(t => t.Executor == DefaultVessel.FactoryA));
        snapshot = snapshot with
        {
            Tasks = snapshot.Tasks
                .Select(t => t.Executor == DefaultVessel.FactoryA && t.Action is Dimenship.Core.Production.Produce
                    ? t with { State = TaskState.Postponed, LastReason = PostponeReason.DestinationFull }
                    : t)
                .ToList(),
        };

        Assert.That(ExecutorCondition.For(snapshot, DefaultVessel.FactoryA).Standing, Is.EqualTo(ExecutorStanding.Waiting));
    }

    [Test]
    public void ScrapACancelLeftInARoom_IsListedWhereItIs_AndAsBoundForTheRoom()
    {
        var engine = Shipped.Engine();
        var order = OrderEngine.Order(engine, DefaultVessel.Component, 32_000);
        AdvanceUntil(engine, s => s.Executors.Single(e => e.Id == DefaultVessel.FactoryA).Room!.Wait == RoomWait.None);
        Assert.That(engine.Execute(new CancelOrder(order.Id)), Is.InstanceOf<CommandAccepted>());
        var scrap = Shipped.Catalog.Scrap!.Value;
        var waiting = engine.Snapshot.Executors.Single(e => e.Id == DefaultVessel.FactoryA).Room!.PendingScrap;
        Assert.That(waiting, Is.GreaterThan(0), "fixture: the run being made became Scrap");

        Assert.That(StockLocations.For(engine.Snapshot, scrap),
            Is.EqualTo(new[] { new StockAt(StockPlace.Scrap, null, DefaultVessel.FactoryA, waiting, 0) }));
        Assert.That(StockLocations.BoundFor(engine.Snapshot, DefaultVessel.FactoryABuffer),
            Does.Contain(new Incoming(StockPlace.Scrap, DefaultVessel.FactoryA, scrap, waiting)));
    }

    private static ItemStock Stock(WorldSnapshot snapshot, ItemId item) =>
        snapshot.Storages.Single(s => s.Id == DefaultVessel.ResourceStorage).Items.Single(i => i.Id == item);

    [Test]
    public void WhatAStorageHolds_IsListedByWhoHoldsIt_AndTheListSumsToTheHeldFigure()
    {
        // The storage inspector's HELD figure counts stock set aside for a room's call; the list under it
        // once named old plans' claims alone, so the two disagreed (task 11 addendum, item 11).
        var engine = Shipped.Engine();
        OrderEngine.Order(engine, DefaultVessel.Component, 32_000);
        var snapshot = AdvanceUntil(engine, s => s.Tasks.Any(t => t.Purpose == HaulPurpose.Call));

        var held = HeldStock.For(snapshot, Shipped.Catalog, DefaultVessel.ResourceStorage);

        foreach (var item in snapshot.Storages.Single(s => s.Id == DefaultVessel.ResourceStorage).Items)
        {
            Assert.That(held.Where(h => h.Item == item.Id).Sum(h => h.Amount), Is.EqualTo(item.Held), item.Id.Value);
        }

        Assert.That(held.Select(h => (h.Item, h.For)), Is.EqualTo(new[]
        {
            (DefaultVessel.BasicMetals, "CALLED BY FACTORY ALPHA"), (DefaultVessel.BasicMetals, "COMPONENTS #1"),
        }), "the run called for, then the one the order still books for");
        Assert.That(HeldStock.For(snapshot, Shipped.Catalog, DefaultVessel.DockAHold), Is.Empty);
    }

    /// <summary>Stock a task has booked is not free, and the list names the task (tasks book their material spec, Decision 8).</summary>
    [Test]
    public void StockATaskBooked_IsHeld_AndTheListNamesTheOrderOrTheProgram()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.BasicMetals, 1_000_000), new ItemAmount(DefaultVessel.TechnicalMaterials, 1_000));
        OrderEngine.Run(engine, DefaultVessel.FactoryA, "Makes its parts", SpecPrograms.MakesItsParts);
        OrderEngine.Order(engine, DefaultVessel.RobotFrame, 1_000, DefaultVessel.AssembleFrames, DefaultVessel.FactoryA);
        OrderEngine.Order(engine, OrderEngine.Bulkhead, 1_000, OrderEngine.AssembleBulkheads, DefaultVessel.FactoryA);
        engine.Advance(1);
        var snapshot = engine.Snapshot;

        var held = HeldStock.For(snapshot, Shipped.Catalog, DefaultVessel.ResourceStorage);

        SumsToTheHeldFigure(snapshot, held);
        Assert.That(held, Does.Contain(new HeldRow(DefaultVessel.BasicMetals, 800_000, "BULKHEADS #2")));
        Assert.That(held, Does.Contain(new HeldRow(DefaultVessel.TechnicalMaterials, 1_000, "BY PROGRAM · FACTORY ALPHA")));
        Assert.That(
            StockLocations.For(snapshot, DefaultVessel.TechnicalMaterials).Single(p => p.Storage == DefaultVessel.ResourceStorage).Held,
            Is.EqualTo(1_000));
    }

    /// <summary>
    /// A refit's goal is a unit of the frame, as a new bot's is. Named by it, the list says the metal is for a bot being made
    /// while the order's own card says whose refit it is.
    /// </summary>
    [Test]
    public void StockARefitBooked_IsHeldForThatBotsRefit_AndANewBotsForItsOrder()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.BasicMetals, 1_000_000));
        var miner = Shipped.BasicSet("mining", DefaultVessel.Hauler);
        var bot = Roster.Put(engine.State, engine.Catalog, DefaultVessel.Hangar, miner);
        Place(engine, engine.PlanOrder(BotOrder.Refit(engine.Snapshot, bot.Id, miner.With("thruster", new FittingId("compact_thruster")))));
        Place(engine, engine.PlanOrder(BotOrder.New(engine.Snapshot, new BotDesign(miner, null))));

        var held = HeldStock.For(engine.Snapshot, engine.Catalog, DefaultVessel.ResourceStorage);

        SumsToTheHeldFigure(engine.Snapshot, held);
        Assert.That(held, Is.EqualTo(new[]
        {
            new HeldRow(DefaultVessel.BasicMetals, 30_000, $"{bot.Name} · REFIT"), new HeldRow(DefaultVessel.BasicMetals, 300_000, "HAULERS #2"),
        }));
    }

    [Test]
    public void StockSetAsideForADelivery_IsListedAsToBeSent_AndSumsToTheHeldFigure()
    {
        // Fix round 1, item 10: a delivery out of the hold sets stock aside as a call does.
        var engine = Shipped.Engine();
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(DefaultVessel.MatterMix, 1_000_000), DefaultVessel.DockAHold));
        Assert.That(plan.Refusal, Is.Null, "fixture: the delivery is refused");
        Assert.That(engine.Execute(new PlaceOrder(plan)), Is.InstanceOf<CommandAccepted>());
        var snapshot = AdvanceUntil(engine, s => s.Tasks.Any(t => t.Purpose == HaulPurpose.Delivery && t.State != TaskState.Complete)
            && Stock(s, DefaultVessel.ResourceStorage, DefaultVessel.MatterMix).Held > 0);

        var held = HeldStock.For(snapshot, Shipped.Catalog, DefaultVessel.ResourceStorage);

        SumsToTheHeldFigure(snapshot, held);
        var pad = snapshot.Executors.Single(e => e.LocalStorage == DefaultVessel.DockAHold).Label.ToUpperInvariant();
        Assert.That(held.Select(h => h.For), Does.Contain($"TO BE SENT TO {pad}"));
    }

    [Test]
    public void ADeliveryToAStorageNoFacilityOwns_IsNamedByTheStoragesLabel_NeverItsId()
    {
        var engine = Shipped.Engine();
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(DefaultVessel.MatterMix, 1_000_000), DefaultVessel.DockAHold));
        Assert.That(engine.Execute(new PlaceOrder(plan)), Is.InstanceOf<CommandAccepted>());
        var real = AdvanceUntil(engine, s => s.Tasks.Any(t => t.Purpose == HaulPurpose.Delivery && t.State != TaskState.Complete)
            && Stock(s, DefaultVessel.ResourceStorage, DefaultVessel.MatterMix).Held > 0);
        // No shipped storage a delivery can reach is a storage alone; the pad is taken off the snapshot so
        // its hold is one.
        var snapshot = real with { Executors = real.Executors.Where(e => e.Id != DefaultVessel.DockA).ToList() };

        var held = HeldStock.For(snapshot, Shipped.Catalog, DefaultVessel.ResourceStorage);

        var label = snapshot.Storages.Single(s => s.Id == DefaultVessel.DockAHold).Label.ToUpperInvariant();
        Assert.That(held.Select(h => h.For), Does.Contain($"TO BE SENT TO {label}"));
        Assert.That(held.Select(h => h.For), Has.None.Contains(DefaultVessel.DockAHold.Value.ToUpperInvariant()));
    }

    // ---- What a cancel would scrap (fix round 1, item 6) -------------------------------------------
    // Each case asks the projection, then cancels through the kernel and compares: the armed CANCEL
    // warns of Scrap exactly when the kernel's own rule (ScrapRun) makes some.

    private static long ScrapWaiting(SimulationEngine engine) =>
        engine.Snapshot.Executors.Sum(e => e.Room?.PendingScrap ?? 0);

    private static (bool Said, bool Scrapped) CancelAndCompare(SimulationEngine engine, OrderId order)
    {
        var said = OrderList.CancelScrapsARun(engine.Snapshot, Shipped.Catalog, order);
        var before = ScrapWaiting(engine);
        Assert.That(engine.Execute(new CancelOrder(order)), Is.InstanceOf<CommandAccepted>());
        return (said, ScrapWaiting(engine) > before);
    }

    [Test]
    public void CancellingAnOrderWhoseFactoryRunIsBeingMade_SaysTheRunBecomesScrap_AndItDoes()
    {
        var engine = Shipped.Engine();
        var order = OrderEngine.Order(engine, DefaultVessel.Component, 32_000);
        AdvanceUntil(engine, s => s.Executors.Single(e => e.Id == DefaultVessel.FactoryA) is { Room.Wait: RoomWait.None, RunTicksRemaining: > 0 });

        Assert.That(OrderList.CancelCost(engine.Snapshot, Shipped.Catalog, order.Id), Is.EqualTo("THE RUN BEING MADE BECOMES SCRAP"));
        Assert.That(CancelAndCompare(engine, order.Id), Is.EqualTo((true, true)));
    }

    [Test]
    public void CancellingAnOrderNoRoomHasStarted_SaysOnlyCancel_AndNothingBecomesScrap()
    {
        var engine = Shipped.Engine();
        var order = OrderEngine.Order(engine, DefaultVessel.Component, 32_000);

        Assert.That(OrderList.CancelCost(engine.Snapshot, Shipped.Catalog, order.Id), Is.Null);
        Assert.That(CancelAndCompare(engine, order.Id), Is.EqualTo((false, false)));
    }

    [Test]
    public void CancellingAnOrderWhoseReactorRunIsBeingMade_SaysOnlyCancel_BecauseAReactorsRunFinishes()
    {
        var engine = Shipped.Engine();
        var order = OrderEngine.Order(engine, DefaultVessel.BasicMetals, 400_000, DefaultVessel.SeparateBasic, DefaultVessel.ReactorA);
        AdvanceUntil(engine, s => s.Executors.Single(e => e.Id == DefaultVessel.ReactorA) is { Room.Wait: RoomWait.None, RunTicksRemaining: > 0 });

        Assert.That(OrderList.CancelCost(engine.Snapshot, Shipped.Catalog, order.Id), Is.Null);
        Assert.That(CancelAndCompare(engine, order.Id), Is.EqualTo((false, false)));
    }

    [Test]
    public void CancellingAnOrderBesideAnotherOrdersFactoryRun_SaysOnlyCancel()
    {
        var engine = Shipped.Engine();
        OrderEngine.Order(engine, DefaultVessel.Component, 32_000);
        var second = OrderEngine.Order(engine, DefaultVessel.Component, 8_000);
        AdvanceUntil(engine, s => s.Executors.Single(e => e.Id == DefaultVessel.FactoryA) is { Room.Wait: RoomWait.None, RunTicksRemaining: > 0 });

        Assert.That(CancelAndCompare(engine, second.Id), Is.EqualTo((false, false)), "the run being made is the first order's");
    }

    // Fix round 2 (ruling R29): the three cases the kernel's rule turns on that the first four did not reach.

    [Test]
    public void CancellingAnOrderWhoseFactoryRunWaitsToBePutDown_SaysOnlyCancel_BecauseAMadeRunIsKept()
    {
        var engine = Shipped.Engine();
        var order = OrderEngine.Order(engine, DefaultVessel.Component, 32_000);
        AdvanceUntil(engine, s => s.Executors.Single(e => e.Id == DefaultVessel.FactoryA) is { Room.Wait: RoomWait.None, RunTicksRemaining: > 0 });
        var job = engine.State.Tasks.All.Single(t => order.Jobs.Contains(t.Id) && t.RunActive);

        // The room is filled by hand behind the run, so the component cannot be put down when it is made
        // (as KnownStallTests does for a bot: play keeps room for the output, so only a hand reaches this).
        var buffer = engine.State.Vessel.Storages.Single(s => s.Id == DefaultVessel.FactoryABuffer);
        void Fill()
        {
            var room = engine.Room(DefaultVessel.FactoryABuffer, DefaultVessel.BasicMetals);
            var at = buffer.Stock.FindIndex(s => s.Item == DefaultVessel.BasicMetals);
            if (at < 0)
            {
                buffer.Stock.Add(new StoredItem(DefaultVessel.BasicMetals, room));
            }
            else
            {
                buffer.Stock[at] = buffer.Stock[at] with { Amount = buffer.Stock[at].Amount + room };
            }
        }

        Fill();
        for (var tick = 0; tick < 500 && !job.RunAwaitingDeposit && job.RunActive; tick++)
        {
            engine.Advance(1);
            Fill();
        }

        Assume.That(job.RunAwaitingDeposit, Is.True, "fixture: the component is made and waits to be put down");
        Assert.That(OrderList.CancelCost(engine.Snapshot, Shipped.Catalog, order.Id), Is.Null);
        Assert.That(CancelAndCompare(engine, order.Id), Is.EqualTo((false, false)));
        Assert.That(job.RunAwaitingDeposit, Is.True, "the made run stays, to be put down");
    }

    [Test]
    public void CancellingAHeldOrderWithAFactoryRunInHand_SaysTheRunBecomesScrap_AndItDoes()
    {
        var engine = Shipped.Engine();
        var order = OrderEngine.Order(engine, DefaultVessel.Component, 32_000);
        AdvanceUntil(engine, s => s.Executors.Single(e => e.Id == DefaultVessel.FactoryA) is { Room.Wait: RoomWait.None, RunTicksRemaining: > 1 });
        Assert.That(engine.Execute(new HoldOrder(order.Id)), Is.InstanceOf<CommandAccepted>());
        engine.Advance(1);
        Assume.That(engine.Snapshot.Executors.Single(e => e.Id == DefaultVessel.FactoryA).RunTicksRemaining, Is.GreaterThan(0),
            "fixture: a hold lets the run in hand go on");

        Assert.That(OrderList.CancelCost(engine.Snapshot, Shipped.Catalog, order.Id), Is.EqualTo("THE RUN BEING MADE BECOMES SCRAP"));
        Assert.That(CancelAndCompare(engine, order.Id), Is.EqualTo((true, true)));
    }

    [Test]
    public void CancellingAnOrderWhoseKitIsOnItsWay_SaysOnlyCancel_AndTheKitGoesBack()
    {
        var engine = Shipped.Engine();
        var order = OrderEngine.Order(engine, DefaultVessel.Component, 32_000);
        AdvanceUntil(engine, _ => OrderEngine.Hauls(engine, HaulPurpose.Call).Any(c => c.ForOrder == order.Id && c.LoadedQuantity > c.MovedQuantity));
        Assume.That(engine.Snapshot.Executors.Single(e => e.Id == DefaultVessel.FactoryA).RunTicksRemaining, Is.Zero,
            "fixture: no run has started");

        Assert.That(OrderList.CancelCost(engine.Snapshot, Shipped.Catalog, order.Id), Is.Null);
        Assert.That(CancelAndCompare(engine, order.Id), Is.EqualTo((false, false)));
    }

    /// <summary>
    /// The row reads the kernel's own check, so the buttons go off on the tick the bot leaves and come back on the tick a press
    /// would be taken again. Nor does it say that a cancel would scrap the run, since there can be none.
    /// </summary>
    [Test]
    public void TheOrdersRow_SaysWhyHoldAndCancelAreOff_WhileTheBotIsAway()
    {
        var engine = OrderEngine.WithHold(
            new ItemAmount(DefaultVessel.BasicMetals, 1_000_000), new ItemAmount(DefaultVessel.TechnicalMaterials, 100_000));
        var miner = Shipped.BasicSet("mining", DefaultVessel.Hauler);
        var bot = Roster.Put(engine.State, engine.Catalog, DefaultVessel.Hangar, miner);
        var refit = Place(engine, engine.PlanOrder(BotOrder.Refit(engine.Snapshot, bot.Id, miner.With("power", new FittingId("power_core_mk2")))));
        var made = Place(engine, engine.PlanOrder(BotOrder.New(engine.Snapshot, OrderEngine.Design("mining", DefaultVessel.Hauler))));
        OrderRow Row(OrderId id) => OrderList.For(engine.Snapshot, engine.Catalog).Single(r => r.Id == id);
        Assert.That(Row(refit).Locked, Is.Null, "the bot has not left");

        var scrapping = 0;
        AdvanceUntil(engine, s =>
        {
            if (s.Order(refit)!.State != OrderState.Active)
            {
                return true;
            }

            Assert.That(Row(refit).Locked, Is.EqualTo(bot.Hangar is null ? "HM-K8 HAS LEFT FOR ITS REFIT" : null));
            Assert.That(Row(made).Locked, Is.Null);
            Assert.That(OrderList.CancelCost(s, engine.Catalog, refit), Is.Null);
            scrapping += OrderEngine.Room(engine, DefaultVessel.FactoryA).Current is not null ? 1 : 0;
            return false;
        });
        Assert.That(scrapping, Is.GreaterThan(0), "fixture: its run was seen");
    }

    private static void SumsToTheHeldFigure(WorldSnapshot snapshot, IReadOnlyList<HeldRow> held)
    {
        foreach (var item in snapshot.Storages.Single(s => s.Id == DefaultVessel.ResourceStorage).Items)
        {
            Assert.That(held.Where(h => h.Item == item.Id).Sum(h => h.Amount), Is.EqualTo(item.Held), item.Id.Value);
        }
    }

    private static ItemStock Stock(WorldSnapshot snapshot, StorageId storage, ItemId item) =>
        snapshot.Storages.Single(s => s.Id == storage).Items.Single(i => i.Id == item);

    private static WorldSnapshot AdvanceUntil(SimulationEngine engine, Func<WorldSnapshot, bool> done)
    {
        for (var tick = 0; tick < 2_000 && !done(engine.Snapshot); tick++)
        {
            engine.Advance(1);
        }

        Assert.That(done(engine.Snapshot), "fixture: the condition never held");
        return engine.Snapshot;
    }

    /// <summary>
    /// Two Launch Pads' build orders have one name, and so do bulkheads for a space and bulkheads for stock,
    /// so a list of them says which slot each is for.
    /// </summary>
    [Test]
    public void AnOrderForASlot_NamesTheSlot_WhetherItBuildsItOrPreparesIt()
    {
        var engine = Shipped.Engine();
        Place(engine, PlanToBuild(engine, DefaultVessel.DockA));
        Assert.That(engine.Execute(new PrepareSpace(DefaultVessel.ReactorB)), Is.InstanceOf<CommandAccepted>());
        var space = SpacePreparation.For(engine.Snapshot, DefaultVessel.ReactorB, engine.State.Vessel.Hold)!;
        Place(engine, engine.PlanOrder(space.Remainder!));
        OrderEngine.Order(engine, DefaultVessel.Component, 160_000);

        Assert.That(OrderList.For(engine.Snapshot, Shipped.Catalog).Select(r => r.Slot),
            Is.EqualTo(new[] { "Launch Pad 1", "Matter Reactor Beta", null }));
    }
}
