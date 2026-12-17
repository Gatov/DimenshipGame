using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Orders;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// The shell's projections read orders beside the old plans (room programs plan, Task 10): a slot's
/// construction, its space, a build's quote, a room's standing, what is where, and the snapshot's free
/// stock. Each is driven on the shipped vessel the way the shell will drive it, by placing an order.
/// The plan readings these projections still carry are tested in their own files and go in Task 12.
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
        Assert.That(quote.MadeAt, Is.EqualTo(plan.Jobs[^1].Room));
        Assert.That(quote.FromHold, Is.EqualTo(plan.Uses.Select(u => new ItemAmount(u.Item, u.Quantity))));
        Assert.That(quote.Short, Is.Empty);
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
        var engine = SimulationEngine.NewGame(Shipped.Catalog, Shipped.Unfinished);
        Assert.That(engine.Execute(new PrepareSpace(DefaultVessel.DockB)), Is.InstanceOf<CommandAccepted>());
        var hold = engine.State.Vessel.Hold;
        var before = SpacePreparation.For(engine.Snapshot, DefaultVessel.DockB, hold)!;
        Assert.That(before.Order, Is.Null);
        Assert.That(before.RemainderRequest, Is.Not.Null, "fixture: the space owes bulkheads");

        var order = Place(engine, engine.PlanOrder(before.RemainderRequest!));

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
        var snapshot = AdvanceUntil(engine, s => Stock(s, DefaultVessel.ResourceStorage, DefaultVessel.BasicMetals).Held > 0);

        var held = HeldStock.For(snapshot, Shipped.Catalog, DefaultVessel.ResourceStorage);

        foreach (var item in snapshot.Storages.Single(s => s.Id == DefaultVessel.ResourceStorage).Items)
        {
            Assert.That(held.Where(h => h.Item == item.Id).Sum(h => h.Amount), Is.EqualTo(item.Held), item.Id.Value);
        }

        var call = held.Single(h => h.Item == DefaultVessel.BasicMetals);
        Assert.That(call.For, Is.EqualTo("CALLED BY FACTORY ALPHA"));
        Assert.That(HeldStock.For(snapshot, Shipped.Catalog, DefaultVessel.DockAHold), Is.Empty);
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
}
