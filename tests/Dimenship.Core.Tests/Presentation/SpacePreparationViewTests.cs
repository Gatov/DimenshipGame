using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// <see cref="SpacePreparation"/> on the shipped unfinished vessel: what the inspector reads of a
/// slot's space, and the order it offers for what is still owed.
/// </summary>
public class SpacePreparationViewTests
{
    private static readonly ItemId Bulkhead = new("bulkhead");
    private static readonly ExecutorId ReactorB = new("reactor_b");
    private static readonly StorageId Hold = new("resource_storage");

    private static SimulationEngine Unfinished() => SimulationEngine.NewGame(Shipped.Catalog, Shipped.Unfinished);

    private static StorageId BufferOf(SimulationEngine engine, ExecutorId slot) =>
        engine.Snapshot.Executors.Single(e => e.Id == slot).LocalStorage;

    /// <summary>Orders the whole price of <paramref name="slot"/> and returns the order, which the tests then cancel or leave.</summary>
    private static OrderId Order(SimulationEngine engine, ExecutorId slot) =>
        // The hold is stocked with bulkheads for the purpose, so the order is a plain delivery of them.
        OrderSome(engine, slot, engine.Snapshot.Executors.Single(e => e.Id == slot).Space.Owed);

    /// <summary>Orders <paramref name="quantity"/> bulkheads into the slot's buffer, as a player ordering part of what is owed would.</summary>
    private static OrderId OrderSome(SimulationEngine engine, ExecutorId slot, long quantity) =>
        Place(engine, new OrderRequest(new ItemAmount(Bulkhead, quantity), BufferOf(engine, slot)));

    private static OrderId Place(SimulationEngine engine, OrderRequest request)
    {
        var result = engine.Execute(new PlaceOrder(engine.PlanOrder(request)));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return ((CommandAccepted)result).Order!.Value;
    }

    private static OrderState StateOf(SimulationEngine engine, OrderId order) =>
        engine.Snapshot.Orders.Single(o => o.Id == order).State;

    private static void StockTheHold(SimulationEngine engine, long quantity)
    {
        var hold = engine.State.Vessel.Storages.Single(s => s.Id == Hold);
        hold.Stock.Add(new StoredItem(Bulkhead, quantity));
        engine.Advance(1);
    }

    [Test]
    public void AVesselWithNoPreparation_ReadsNull()
    {
        var engine = SimulationEngine.NewGame(Shipped.Catalog, Shipped.DefaultVessel);

        Assert.That(SpacePreparation.For(engine.Snapshot, ReactorB, Hold), Is.Null);
    }

    [Test]
    public void ABareSlot_QuotesTheNextPrice_WithNothingToOrder()
    {
        var engine = Unfinished();

        var reading = SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!;

        Assert.That(reading.State, Is.EqualTo(SpaceState.Bare));
        Assert.That(reading.Material, Is.EqualTo(Bulkhead));
        Assert.That(reading.Price, Is.EqualTo(6_000));
        Assert.That(reading.Fitted, Is.Zero);
        Assert.That(reading.InHold, Is.Zero);
        Assert.That(reading.Order, Is.Null);
        Assert.That(reading.Remainder, Is.Null, "nothing is owed until the price is fixed by PREPARE");
    }

    [Test]
    public void TheHoldsStockOfTheMaterial_IsReported()
    {
        var engine = Unfinished();
        StockTheHold(engine, 3_000);

        Assert.That(SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!.InHold, Is.EqualTo(3_000));
    }

    [Test]
    public void InHold_IsTheFreeStock_AfterADeliveryHasTakenItsShare()
    {
        var engine = Unfinished();
        engine.Execute(new PrepareSpace(ReactorB));
        StockTheHold(engine, 5_000);

        // An order for three sends three of the five bulkheads; another draws only the two left free,
        // so that is what the inspector says is in storage, whether the three are still set aside for
        // the delivery or already aboard its line.
        OrderSome(engine, ReactorB, 3_000);
        engine.Advance(1);
        var stock = engine.Snapshot.Storages.Single(s => s.Id == Hold).Items.Single(i => i.Id == Bulkhead);

        Assert.That(SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!.InHold, Is.EqualTo(stock.Amount - stock.Held));
        Assert.That(SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!.InHold, Is.EqualTo(2_000));
    }

    [Test]
    public void APreparationCancelled_OffersTheRemainder()
    {
        var engine = Unfinished();
        engine.Execute(new PrepareSpace(ReactorB));
        StockTheHold(engine, 6_000);
        var order = Order(engine, ReactorB);
        Assert.That(engine.Execute(new CancelOrder(order)), Is.InstanceOf<CommandAccepted>());

        var reading = SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!;

        Assert.That(reading.State, Is.EqualTo(SpaceState.Preparing));
        Assert.That(reading.Order, Is.Null, "the cancelled order is not active");
        Assert.That(reading.Remainder, Is.EqualTo(new OrderRequest(
            new ItemAmount(Bulkhead, 6_000),
            BufferOf(engine, ReactorB))));
        Assert.That(reading.Remainder!.AssemblyTarget, Is.Null);
    }

    [Test]
    public void TheRemainder_IsEverythingStillOwed_InOneOrder()
    {
        var engine = Unfinished();
        engine.Execute(new PrepareSpace(ReactorB));
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == ReactorB).Space.Owed, Is.EqualTo(6_000));

        var reading = SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!;

        Assert.That(reading.Remainder!.Goal.Quantity, Is.EqualTo(6_000), "there is no batch limit");
        Assert.That(reading.Remainder.Destination, Is.EqualTo(BufferOf(engine, ReactorB)));
    }

    [Test]
    public void APartlyCoveredSpace_OffersWhatIsLeft()
    {
        var engine = Unfinished();
        engine.Execute(new PrepareSpace(ReactorB));
        StockTheHold(engine, 6_000);
        OrderSome(engine, ReactorB, 2_000);

        var reading = SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!;

        Assert.That(reading.Order, Is.Not.Null);
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == ReactorB).Space.Owed, Is.EqualTo(4_000));
        Assert.That(reading.Remainder!.Goal.Quantity, Is.EqualTo(4_000));
        Assert.That(engine.Execute(new PlaceOrder(engine.PlanOrder(reading.Remainder))), Is.InstanceOf<CommandAccepted>(),
            "the offer is never an over-order");
    }

    [Test]
    public void AfterAPartialOrderCompletes_WhatIsLeftIsOffered()
    {
        var engine = Unfinished();
        engine.Execute(new PrepareSpace(ReactorB));
        StockTheHold(engine, 6_000);
        var order = OrderSome(engine, ReactorB, 3_000);
        for (var i = 0; i < 5_000 && StateOf(engine, order) == OrderState.Active; i++)
        {
            engine.Advance(1);
        }
        Assert.That(StateOf(engine, order), Is.Not.EqualTo(OrderState.Active));

        var reading = SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!;

        Assert.That(reading.Order, Is.Null);
        Assert.That(reading.State, Is.EqualTo(SpaceState.Preparing));
        Assert.That(reading.Remainder, Is.EqualTo(new OrderRequest(
            new ItemAmount(Bulkhead, 3_000), BufferOf(engine, ReactorB))));
    }

    [Test]
    public void WhileAnOrderCoversIt_NoRemainderIsOffered()
    {
        var engine = Unfinished();
        engine.Execute(new PrepareSpace(ReactorB));
        StockTheHold(engine, 6_000);
        var order = Order(engine, ReactorB);

        var reading = SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!;

        Assert.That(reading.Order, Is.EqualTo(order));
        Assert.That(reading.Remainder, Is.Null, "the order already covers what is owed");
    }

    [Test]
    public void TheOrder_IsTheNewestActiveOneForTheMaterial_EndingAtTheSlot()
    {
        var engine = Unfinished();
        engine.Execute(new PrepareSpace(ReactorB));
        StockTheHold(engine, 6_000);
        var first = Order(engine, ReactorB);
        engine.Execute(new CancelOrder(first));
        var second = Order(engine, ReactorB);

        Assert.That(second, Is.Not.EqualTo(first));
        Assert.That(SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!.Order, Is.EqualTo(second));
    }

    [Test]
    public void AfterPreparation_TheSlotIsUnplanned_AndHasNoActiveOrder()
    {
        var engine = Unfinished();
        engine.Execute(new PrepareSpace(ReactorB));
        StockTheHold(engine, 6_000);
        var order = Order(engine, ReactorB);

        // The bulkhead order ends at the reactor's buffer, and that must not read as its construction.
        Assert.That(ConstructionProgress.For(engine.Snapshot, ReactorB).Phase, Is.EqualTo(ConstructionPhase.Unplanned));
        Assert.That(ConstructionProgress.ActiveOrder(engine.Snapshot, ReactorB), Is.Null);

        engine.Advance(2_000);
        Assert.That(StateOf(engine, order), Is.Not.EqualTo(OrderState.Active));
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == ReactorB).Space.State, Is.EqualTo(SpaceState.Ready));
        Assert.That(ConstructionProgress.For(engine.Snapshot, ReactorB).Phase, Is.EqualTo(ConstructionPhase.Unplanned));
        Assert.That(ConstructionProgress.ActiveOrder(engine.Snapshot, ReactorB), Is.Null);
    }

    [Test]
    public void AConstructionOrder_IsStillAttributed_WhenThePreparationOrderCameFirst()
    {
        var engine = Unfinished();
        engine.Execute(new PrepareSpace(ReactorB));
        StockTheHold(engine, 6_000);
        Order(engine, ReactorB);
        engine.Advance(2_000);
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == ReactorB).Space.State, Is.EqualTo(SpaceState.Ready));

        var archetype = Shipped.Catalog.Facility(
            engine.State.Vessel.Facilities.Single(f => f.Id == ReactorB).Archetype)!;
        var build = ConstructionOrder.For(archetype, ReactorB, BufferOf(engine, ReactorB))!;
        var order = Place(engine, build.Request);

        Assert.That(ConstructionProgress.For(engine.Snapshot, ReactorB).Phase, Is.Not.EqualTo(ConstructionPhase.Unplanned));
        Assert.That(ConstructionProgress.ActiveOrder(engine.Snapshot, ReactorB), Is.EqualTo(order));
    }
}
