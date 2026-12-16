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

    /// <summary>Orders the whole price of <paramref name="slot"/> and returns the plan, which the tests then cancel or leave.</summary>
    private static PlanId Order(SimulationEngine engine, ExecutorId slot)
    {
        // The hold holds none of what a bulkhead is made from, so the order is committed as a plain
        // delivery of stock put there for the purpose, which is what the planner would chain to.
        var owed = engine.Snapshot.Executors.Single(e => e.Id == slot).Space.Owed;
        var result = engine.Execute(new OrderGoal(new ItemAmount(Bulkhead, owed), BufferOf(engine, slot)));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return ((CommandAccepted)result).Plan!.Value;
    }

    /// <summary>Orders <paramref name="quantity"/> bulkheads into the slot's buffer, as a player ordering part of what is owed would.</summary>
    private static PlanId OrderSome(SimulationEngine engine, ExecutorId slot, long quantity)
    {
        var result = engine.Execute(new OrderGoal(new ItemAmount(Bulkhead, quantity), BufferOf(engine, slot)));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return ((CommandAccepted)result).Plan!.Value;
    }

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
        Assert.That(reading.Plan, Is.Null);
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
    public void InHold_IsTheFreeStock_LessWhatPlansHold()
    {
        var engine = Unfinished();
        engine.Execute(new PrepareSpace(ReactorB));
        StockTheHold(engine, 5_000);

        // An order for three claims three of the five bulkheads; another draws only the two left
        // free, so that is what the inspector says is in storage.
        OrderSome(engine, ReactorB, 3_000);
        var stock = engine.Snapshot.Storages.Single(s => s.Id == Hold).Items.Single(i => i.Id == Bulkhead);
        Assert.That(stock.Held, Is.EqualTo(3_000));

        Assert.That(SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!.InHold, Is.EqualTo(stock.Amount - stock.Held));
        Assert.That(SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!.InHold, Is.EqualTo(2_000));
    }

    [Test]
    public void APreparationCancelled_OffersTheRemainder()
    {
        var engine = Unfinished();
        engine.Execute(new PrepareSpace(ReactorB));
        StockTheHold(engine, 6_000);
        var plan = Order(engine, ReactorB);
        Assert.That(engine.Execute(new CancelPlan(plan)), Is.InstanceOf<CommandAccepted>());

        var reading = SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!;

        Assert.That(reading.State, Is.EqualTo(SpaceState.Preparing));
        Assert.That(reading.Plan, Is.Null, "the cancelled plan is not active");
        Assert.That(reading.Remainder, Is.EqualTo(new OrderGoal(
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

        Assert.That(reading.Plan, Is.Not.Null);
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == ReactorB).Space.Owed, Is.EqualTo(4_000));
        Assert.That(reading.Remainder!.Goal.Quantity, Is.EqualTo(4_000));
        Assert.That(engine.Execute(reading.Remainder), Is.InstanceOf<CommandAccepted>(), "the offer is never an over-order");
    }

    [Test]
    public void AfterAPartialOrderCompletes_WhatIsLeftIsOffered()
    {
        var engine = Unfinished();
        engine.Execute(new PrepareSpace(ReactorB));
        StockTheHold(engine, 6_000);
        var plan = OrderSome(engine, ReactorB, 3_000);
        for (var i = 0; i < 5_000
            && engine.Snapshot.Plans.Single(p => p.Id == plan).State == PlanState.Active; i++)
        {
            engine.Advance(1);
        }
        Assert.That(engine.Snapshot.Plans.Single(p => p.Id == plan).State, Is.Not.EqualTo(PlanState.Active));

        var reading = SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!;

        Assert.That(reading.Plan, Is.Null);
        Assert.That(reading.State, Is.EqualTo(SpaceState.Preparing));
        Assert.That(reading.Remainder, Is.EqualTo(new OrderGoal(
            new ItemAmount(Bulkhead, 3_000), BufferOf(engine, ReactorB))));
    }

    [Test]
    public void WhileAPlanCoversIt_NoRemainderIsOffered()
    {
        var engine = Unfinished();
        engine.Execute(new PrepareSpace(ReactorB));
        StockTheHold(engine, 6_000);
        var plan = Order(engine, ReactorB);

        var reading = SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!;

        Assert.That(reading.Plan, Is.EqualTo(plan));
        Assert.That(reading.Remainder, Is.Null, "the order already covers what is owed");
    }

    [Test]
    public void ThePlan_IsTheNewestActiveOneForTheMaterial_EndingAtTheSlot()
    {
        var engine = Unfinished();
        engine.Execute(new PrepareSpace(ReactorB));
        StockTheHold(engine, 6_000);
        var first = Order(engine, ReactorB);
        engine.Execute(new CancelPlan(first));
        var second = Order(engine, ReactorB);

        Assert.That(second, Is.Not.EqualTo(first));
        Assert.That(SpacePreparation.For(engine.Snapshot, ReactorB, Hold)!.Plan, Is.EqualTo(second));
    }

    [Test]
    public void AfterPreparation_TheSlotIsUnplanned_AndHasNoActivePlan()
    {
        var engine = Unfinished();
        engine.Execute(new PrepareSpace(ReactorB));
        StockTheHold(engine, 6_000);
        var plan = Order(engine, ReactorB);

        // The bulkhead plan ends at the reactor's buffer, and that must not read as its construction.
        Assert.That(ConstructionProgress.For(engine.Snapshot, ReactorB).Phase, Is.EqualTo(ConstructionPhase.Unplanned));
        Assert.That(ConstructionProgress.ActivePlan(engine.Snapshot, ReactorB), Is.Null);

        engine.Advance(2_000);
        Assert.That(engine.Snapshot.Plans.Single(p => p.Id == plan).State, Is.Not.EqualTo(PlanState.Active));
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == ReactorB).Space.State, Is.EqualTo(SpaceState.Ready));
        Assert.That(ConstructionProgress.For(engine.Snapshot, ReactorB).Phase, Is.EqualTo(ConstructionPhase.Unplanned));
        Assert.That(ConstructionProgress.ActivePlan(engine.Snapshot, ReactorB), Is.Null);
    }

    [Test]
    public void AConstructionPlan_IsStillAttributed_WhenThePreparationPlanCameFirst()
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
        var result = engine.Execute(new OrderGoal(build.Goal, build.Destination, build.Slot));
        Assert.That(result, Is.InstanceOf<CommandAccepted>());

        Assert.That(ConstructionProgress.For(engine.Snapshot, ReactorB).Phase, Is.Not.EqualTo(ConstructionPhase.Unplanned));
        Assert.That(ConstructionProgress.ActivePlan(engine.Snapshot, ReactorB), Is.EqualTo(((CommandAccepted)result).Plan));
    }
}
