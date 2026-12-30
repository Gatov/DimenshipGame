using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Orders;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// An order sending goods to a slot, once its jobs are made, reads DELIVERING (and its slot IN
/// TRANSIT) only while a delivery of it is under way or free stock stands in the hold for it by the
/// call's own order (final fix wave, item 1). It read so for ever when nothing was moving and nothing
/// was coming: two slot orders planned on one stock, a higher delivery taking it, or the goods ejected,
/// while the kernel's delivery quietly sent nothing. Otherwise it waits, worded like a room's wait with
/// the kernel's own answer of whether help is coming. Nothing is repaired: the order still waits.
/// </summary>
public class UndeliveredOrderTests
{
    private const string NobodyIt = "WAITING: NONE IN STORAGE · NOBODY IS MAKING IT";
    private const string NobodyThem = "WAITING: NONE IN STORAGE · NOBODY IS MAKING THEM";
    private const string BeingMade = "WAITING: NONE IN STORAGE · BEING MADE";
    private const string OnTheWay = "WAITING: NONE IN STORAGE · ON THE WAY";

    private static OrderId Place(SimulationEngine engine, OrderRequest request)
    {
        var result = engine.Execute(new PlaceOrder(engine.PlanOrder(request)));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return ((CommandAccepted)result).Order!.Value;
    }

    private static OrderId Build(SimulationEngine engine, ExecutorId slot)
    {
        var facility = engine.State.Vessel.Facilities.Single(f => f.Id == slot);
        return Place(engine, ConstructionOrder.For(engine.Catalog.Facility(facility.Archetype)!, facility.Id, facility.LocalStorage)!.Request);
    }

    private static string StatusOf(SimulationEngine engine, OrderId order) =>
        OrderList.For(engine.Snapshot, engine.Catalog).Single(r => r.Id == order).Status;

    private static bool DeliveryUnderWay(SimulationEngine engine, OrderId order) =>
        OrderEngine.Hauls(engine, HaulPurpose.Delivery).Any(h => h.ForOrder == order);

    [Test]
    public void TwoBulkheadOrdersToTwoPreparingSlots_FromOneStock_TheOneLeftShortWaits_AndSaysNobodyIsMakingThem()
    {
        var engine = SimulationEngine.NewGame(Shipped.Catalog, Shipped.DefaultVessel.WithHoldStock(new[]
        {
            new ItemAmount(DefaultVessel.BasicMetals, 6_300_000),
            new ItemAmount(OrderEngine.Bulkhead, 6_000),
        }));
        Assert.That(engine.Execute(new PrepareSpace(DefaultVessel.DockB)), Is.InstanceOf<CommandAccepted>());
        Assert.That(engine.Execute(new PrepareSpace(DefaultVessel.ReactorB)), Is.InstanceOf<CommandAccepted>());
        var dock = engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockB).LocalStorage;
        var reactor = engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.ReactorB).LocalStorage;

        var first = Place(engine, new OrderRequest(new ItemAmount(OrderEngine.Bulkhead, 6_000), dock));
        var second = Place(engine, new OrderRequest(new ItemAmount(OrderEngine.Bulkhead, 6_000), reactor));
        Assert.That(engine.State.Orders.Find(first)!.Jobs, Is.Empty, "fixture: the stock covers the first");
        Assert.That(engine.State.Orders.Find(second)!.Jobs, Is.Empty, "fixture: and, planned on the same stock, the second");

        // Read while paused, as the next tick's call will leave them.
        var paused = OrderList.For(engine.Snapshot, engine.Catalog).Select(r => (r.Id, r.Status)).ToList();
        engine.Advance(1);
        Assert.That(OrderList.For(engine.Snapshot, engine.Catalog).Select(r => (r.Id, r.Status)), Is.EqualTo(paused),
            "a command while paused reads each order as the next tick leaves it");

        for (var tick = 0; tick < 600 && (OrderEngine.Hauls(engine, HaulPurpose.Delivery).Count > 0
                 || engine.Free(engine.State.Vessel.Hold, OrderEngine.Bulkhead) > 0); tick++)
        {
            engine.Advance(1);
        }

        Assert.That(engine.Free(engine.State.Vessel.Hold, OrderEngine.Bulkhead), Is.Zero, "fixture: the stock is gone");
        var waiting = engine.State.Orders.Ranked.Where(o => o.Delivered < o.Goal.Quantity).ToList();
        Assert.That(waiting, Is.Not.Empty, "fixture: one stock cannot fill both orders");

        engine.Advance(300);
        foreach (var order in waiting)
        {
            Assert.That(order.State, Is.EqualTo(OrderState.Active), "the order is never repaired or dropped");
            Assert.That(DeliveryUnderWay(engine, order.Id), Is.False);
            var left = order.Goal.Quantity - order.Delivered;
            Assert.That(StatusOf(engine, order.Id), Is.EqualTo(left > 1_000 ? NobodyThem : NobodyIt), $"order {order.Id}");
        }
    }

    [Test]
    public void TwoUnitOrdersFromOneUnit_TheSlotLeftShort_ReadsWaitingOnItsCard_ThenBeingMade_OnTheWay_AndDelivering()
    {
        var engine = OrderEngine.WithHold(
            new ItemAmount(DefaultVessel.MissionDockConstructionUnit, 1_000),
            new ItemAmount(DefaultVessel.MatterMix, 100_000_000),
            new ItemAmount(DefaultVessel.BasicMetals, 40_000_000));
        var first = Build(engine, DefaultVessel.DockA);
        var second = Build(engine, DefaultVessel.DockB);
        Assert.That(engine.State.Orders.Find(second)!.Jobs, Is.Empty, "fixture: both planned on the one unit");

        Assert.That(StatusOf(engine, first), Is.EqualTo("DELIVERING"));
        Assert.That(ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA).Phase, Is.EqualTo(ConstructionPhase.InTransit));
        Assert.That(StatusOf(engine, second), Is.EqualTo(NobodyIt), "the first order's delivery takes the one unit first");
        Assert.That(ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockB).Phase, Is.EqualTo(ConstructionPhase.Waiting));

        engine.Advance(200);
        Assert.That(StatusOf(engine, second), Is.EqualTo(NobodyIt), "nothing is coming, and nothing repairs the order");
        Assert.That(ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockB).Phase, Is.EqualTo(ConstructionPhase.Waiting));

        // Another unit ordered to storage is help coming, as the kernel answers it.
        Place(engine, new OrderRequest(new ItemAmount(DefaultVessel.MissionDockConstructionUnit, 1_000)));
        var readings = new List<string> { StatusOf(engine, second) };
        for (var tick = 0; tick < 5_000 && !engine.Snapshot.Executors.Single(e => e.Id == DefaultVessel.DockB).Built; tick++)
        {
            engine.Advance(1);
            if (engine.Snapshot.Executors.Single(e => e.Id == DefaultVessel.DockB).Built)
            {
                break;
            }

            var status = StatusOf(engine, second);
            var phase = ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockB).Phase;
            Assert.That(phase, Is.EqualTo(status == "DELIVERING" ? ConstructionPhase.InTransit : ConstructionPhase.Waiting),
                $"tick {engine.Snapshot.Tick}: the slot's card reads what the order list reads ({status})");
            Assert.That(engine.Snapshot.Orders.Single(o => o.Id == second).Help is { Kind: not HelpKind.Nobody } || status == "DELIVERING", Is.True,
                $"tick {engine.Snapshot.Tick}: help is coming from the moment the unit is ordered");
            if (readings[^1] != status)
            {
                readings.Add(status);
            }
        }

        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == DefaultVessel.DockB).Built, Is.True, "fixture: the slot is built");
        Assert.That(readings, Is.EqualTo(new[] { BeingMade, OnTheWay, "DELIVERING" }));
    }

    [Test]
    public void AUnitEjectedAfterLanding_LeavesItsOrderWaiting_WithNobodyMakingIt_AndItsSlotWaitingToo()
    {
        var engine = Shipped.StockedEngine();
        var order = Build(engine, DefaultVessel.DockA);
        var unit = DefaultVessel.MissionDockConstructionUnit;
        var hold = engine.State.Vessel.Hold;
        for (var tick = 0; tick < 3_000 && !(engine.Free(hold, unit) > 0 && !DeliveryUnderWay(engine, order)); tick++)
        {
            engine.Advance(1);
        }

        Assert.That(engine.Free(hold, unit), Is.EqualTo(1_000), "fixture: the unit has landed in storage");
        Assert.That(StatusOf(engine, order), Is.EqualTo("DELIVERING"), "the next call delivers it");
        Assert.That(ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA).Phase, Is.EqualTo(ConstructionPhase.InTransit));

        Assert.That(engine.Execute(new EjectStock(unit, 1_000)), Is.InstanceOf<CommandAccepted>());

        Assert.That(StatusOf(engine, order), Is.EqualTo(NobodyIt), "read at once, while paused");
        Assert.That(ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA).Phase, Is.EqualTo(ConstructionPhase.Waiting));
        engine.Advance(200);
        Assert.That(StatusOf(engine, order), Is.EqualTo(NobodyIt));
        Assert.That(ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA).Phase, Is.EqualTo(ConstructionPhase.Waiting));
        Assert.That(engine.State.Orders.Find(order)!.State, Is.EqualTo(OrderState.Active), "the order still waits");
    }
}
