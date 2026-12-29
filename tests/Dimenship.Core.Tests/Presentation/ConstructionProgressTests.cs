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
/// <see cref="ConstructionProgress"/> over construction orders on the shipped vessel, read the way the
/// schematic and the inspector read it. <see cref="OrderProjectionsTests"/> follows one order from
/// queued to built and through a cancel; these hold the rest of the projection's rules: a slot nobody
/// ordered, an order that only prepares the space, a stop the player must answer reported over
/// progress, the unit on its way, and one slot never reading another's order.
/// <para>
/// These rules were pinned against hand-composed old plans until the plans went (room programs plan,
/// Task 12); each is the same rule, read off an order.
/// </para>
/// </summary>
public class ConstructionProgressTests
{
    private static OrderId Build(SimulationEngine engine, ExecutorId slot)
    {
        var facility = engine.State.Vessel.Facilities.Single(f => f.Id == slot);
        var order = ConstructionOrder.For(engine.Catalog.Facility(facility.Archetype)!, facility.Id, facility.LocalStorage)!;
        var result = engine.Execute(new PlaceOrder(engine.PlanOrder(order.Request)));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return ((CommandAccepted)result).Order!.Value;
    }

    [Test]
    public void ASlotNobodyOrdered_ReadsUnplanned_AndABuiltOne_Complete()
    {
        var engine = Shipped.Engine();

        var slot = ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA);
        Assert.That((slot.Phase, slot.Order, slot.BlockedReason), Is.EqualTo((ConstructionPhase.Unplanned, (OrderId?)null, (PostponeReason?)null)));

        var built = ConstructionProgress.For(engine.Snapshot, DefaultVessel.FactoryA);
        Assert.That((built.Phase, built.Order), Is.EqualTo((ConstructionPhase.Complete, (OrderId?)null)));
    }

    [Test]
    public void AnOrderForThePreparationMaterial_IsNotTheSlotsConstruction()
    {
        // Bulkheads go to the same buffer a construction unit does, but they prepare the space and build
        // nothing. Read as the slot's construction, a space just made ready would stay attributed to an
        // order with nothing to build, and BUILD would never be offered.
        var engine = Shipped.Engine();
        Assert.That(engine.Execute(new PrepareSpace(DefaultVessel.DockB)), Is.InstanceOf<CommandAccepted>());
        var remainder = SpacePreparation.For(engine.Snapshot, DefaultVessel.DockB, engine.State.Vessel.Hold)!.Remainder;
        Assert.That(remainder, Is.Not.Null, "fixture: the space owes bulkheads");
        Assert.That(engine.Execute(new PlaceOrder(engine.PlanOrder(remainder!))), Is.InstanceOf<CommandAccepted>());

        var progress = ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockB);

        Assert.That((progress.Phase, progress.Order), Is.EqualTo((ConstructionPhase.Unplanned, (OrderId?)null)));
        Assert.That(ConstructionProgress.ActiveOrder(engine.Snapshot, DefaultVessel.DockB), Is.Null);
    }

    [Test]
    public void AStopThePlayerMustAnswer_IsReportedOverProgress_ByItsRootCause()
    {
        // With no power at all, the room on the order's first job has its kit and cannot run it. That is
        // a stop the player must answer, and the card owes it before how far along the order is.
        var state = Shipped.State();
        state.Vessel.Energy.Capacity = 0;
        var engine = new SimulationEngine(Shipped.Catalog, state);
        var order = Build(engine, DefaultVessel.DockA);

        for (var tick = 0; tick < 600 && !engine.Snapshot.Executors.Any(e => e.Room?.Wait == RoomWait.NoPower); tick++)
        {
            engine.Advance(1);
        }

        Assert.That(engine.Snapshot.Executors.Any(e => e.Room?.Wait == RoomWait.NoPower), Is.True, "fixture: a room waits for power");
        var progress = ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA);
        Assert.That(
            (progress.Phase, progress.BlockedReason, progress.Order),
            Is.EqualTo((ConstructionPhase.Blocked, (PostponeReason?)PostponeReason.InsufficientEnergy, (OrderId?)order)));
    }

    /// <summary>A computer with room for one room at a time, and the reactor is that one: the factory with the unit's job waits its turn.</summary>
    [Test]
    public void ASlotWhoseUnitWaitsForMicroCores_IsStoppedForThat()
    {
        var catalog = Shipped.Catalog with { Computers = Shipped.Catalog.Computers.Select(c => c with { Capacity = 1_000 }).ToList() };
        var engine = SimulationEngine.NewGame(catalog, Shipped.DefaultVessel);
        OrderEngine.Deposit(engine, DefaultVessel.MatterMix, 30_000_000);
        OrderEngine.Order(engine, DefaultVessel.BasicMetals, 3_000_000, DefaultVessel.SeparateBasic, DefaultVessel.ReactorA);
        for (var tick = 0; tick < 100 && OrderEngine.Room(engine, DefaultVessel.ReactorA).Batch is not { StartedLots: > 0 }; tick++)
        {
            engine.Advance(1);
        }

        Build(engine, DefaultVessel.DockA);
        for (var tick = 0; tick < 400 && OrderEngine.Room(engine, DefaultVessel.FactoryA).Wait != RoomWait.NoCores; tick++)
        {
            engine.Advance(1);
        }

        Assert.That(OrderEngine.Room(engine, DefaultVessel.FactoryA).Wait, Is.EqualTo(RoomWait.NoCores), "fixture: it is in line");
        var progress = ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA);
        Assert.That((progress.Phase, progress.BlockedReason), Is.EqualTo((ConstructionPhase.Blocked, (PostponeReason?)PostponeReason.ComputeDeferred)));
    }

    /// <summary>
    /// The metal a reactor makes for it is no job of the order, so the card keeps the phase its factory's job
    /// gives it: queued until a kit is called, and never blocked while the metal is coming.
    /// </summary>
    [Test]
    public void AConstructionOrderWaitingForMetalAReactorIsMaking_IsQueued()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.Component, 100_000), new ItemAmount(DefaultVessel.MatterMix, 50_000_000));
        Build(engine, DefaultVessel.DockA);
        engine.Advance(1);

        Assert.That(OrderEngine.Room(engine, DefaultVessel.ReactorA).Batch, Is.Not.Null, "fixture: a reactor is on it");
        Assert.That(ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA).Phase, Is.EqualTo(ConstructionPhase.Queued));
    }

    [Test]
    public void AUnitMadeAndOnItsWayToTheSlot_ReadsInTransit_BeforeComplete()
    {
        var engine = Shipped.Engine();
        Build(engine, DefaultVessel.DockA);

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

        Assert.That(phases[^1], Is.EqualTo(ConstructionPhase.Complete), "fixture: the slot is built");
        Assert.That(phases, Does.Contain(ConstructionPhase.InTransit));
        Assert.That(phases.IndexOf(ConstructionPhase.InTransit), Is.GreaterThan(phases.IndexOf(ConstructionPhase.ProducingUnit)));
    }

    /// <summary>
    /// Fix round 2, item 2 (ruling R32): a construction order's phase does not go back to QUEUED once a
    /// kit for it has landed, with no hold, release or loss of its goods between. Reactor Beta's
    /// unit is made in Factory Alpha, which is set up for something else and changes over first; its kit
    /// is tonnes of metal and lands after the 60 ticks a changeover takes, so the changeover is made longer
    /// by hand. With the call landed and forgotten and the room still
    /// changing over, the order read QUEUED again after PRODUCING. A room holding a batch for one of the
    /// order's jobs has begun it.
    /// </summary>
    [Test]
    public void AConstructionOrdersPhase_NeverGoesBackwards_WhenItsKitLandsMidChangeover()
    {
        var engine = SimulationEngine.NewGame(
            Shipped.Catalog,
            Shipped.ReadyHull.WithHoldStock(new[] { new ItemAmount(DefaultVessel.BasicMetals, 20_000_000) }));
        var factory = engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryA);
        factory.Configured = DefaultVessel.PressComponents;
        var order = Build(engine, DefaultVessel.ReactorB);
        var rank = new Dictionary<ConstructionPhase, int>
        {
            [ConstructionPhase.Unplanned] = 0, [ConstructionPhase.Queued] = 1, [ConstructionPhase.ProducingUnit] = 2,
            [ConstructionPhase.InTransit] = 3, [ConstructionPhase.Waiting] = 3, [ConstructionPhase.Complete] = 4,
        };
        var highest = ConstructionProgress.For(engine.Snapshot, DefaultVessel.ReactorB).Phase;
        var landedMidChangeover = false;
        for (var tick = 0; tick < 600; tick++)
        {
            engine.Advance(1);
            if (tick == 0)
            {
                Assert.That(factory.SwitchOverRemaining, Is.GreaterThan(0), "fixture: the factory is changing over");
                factory.SwitchOverRemaining = 400;
            }

            var phase = ConstructionProgress.For(engine.Snapshot, DefaultVessel.ReactorB).Phase;
            landedMidChangeover |= engine.State.Vessel.Facilities.Any(f => f.Batch is { } batch
                && engine.State.Orders.Find(order)!.Jobs.Contains(batch.Job)
                && f.SwitchOverRemaining > 0
                && !engine.State.Tasks.All.Any(t => t.Purpose == HaulPurpose.Call && !t.IsFinished && t.ForOrder == order));
            if (phase is ConstructionPhase.Blocked or ConstructionPhase.Held)
            {
                continue;
            }

            Assert.That(rank[phase], Is.GreaterThanOrEqualTo(rank[highest]),
                $"tick {engine.State.Clock.Tick}: {phase} after {highest}");
            highest = rank[phase] > rank[highest] ? phase : highest;
        }

        Assert.That(landedMidChangeover, Is.True, "fixture: a kit landed while its room was still changing over");
        Assert.That(highest, Is.EqualTo(ConstructionPhase.Complete), "fixture: the unit was made, sent and built");
    }

    /// <summary>
    /// Ruling R33 (final fix wave, item 2): a held order is held, whatever its rooms were doing. The card read
    /// QUEUED or PRODUCING UNIT for an order the order list read HELD, before its unit was begun and while it
    /// was being made alike; it reads Held from the command that holds it, paused, and the order list's word.
    /// </summary>
    [Test]
    public void AHeldConstructionOrder_ReadsHeld_BeforeItsUnitIsBegun_AndWhileItIsBeingMade()
    {
        var engine = Shipped.Engine();
        var order = Build(engine, DefaultVessel.DockA);
        Assert.That(ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA).Phase, Is.EqualTo(ConstructionPhase.Queued),
            "fixture: placed and not begun");

        Assert.That(engine.Execute(new HoldOrder(order)), Is.InstanceOf<CommandAccepted>());
        AssertHeld("held before it was begun, read while paused");
        engine.Advance(60);
        AssertHeld("held before it was begun, after ticks");

        Assert.That(engine.Execute(new ReleaseOrder(order)), Is.InstanceOf<CommandAccepted>());
        Assert.That(ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA).Phase, Is.EqualTo(ConstructionPhase.Queued),
            "released with nothing begun, it is queued until a room calls for it");
        for (var tick = 0; tick < 3_000
             && ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA).Phase != ConstructionPhase.ProducingUnit; tick++)
        {
            engine.Advance(1);
        }

        Assert.That(ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA).Phase, Is.EqualTo(ConstructionPhase.ProducingUnit),
            "fixture: the unit is being made");
        Assert.That(engine.Execute(new HoldOrder(order)), Is.InstanceOf<CommandAccepted>());
        AssertHeld("held while its unit was being made, read while paused");
        engine.Advance(60);
        AssertHeld("held while its unit was being made, after ticks");

        void AssertHeld(string when)
        {
            var progress = ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA);
            Assert.That((progress.Phase, progress.Order), Is.EqualTo((ConstructionPhase.Held, (OrderId?)order)), when);
            Assert.That(OrderList.For(engine.Snapshot, engine.Catalog).Single(r => r.Id == order).Status, Is.EqualTo("HELD"), when);
        }
    }

    [Test]
    public void TwoSlots_NeverReadEachOthersOrder()
    {
        var engine = Shipped.Engine();
        var order = Build(engine, DefaultVessel.DockA);
        engine.Advance(50);

        Assert.That(ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockA).Order, Is.EqualTo(order));
        var other = ConstructionProgress.For(engine.Snapshot, DefaultVessel.DockB);
        Assert.That((other.Phase, other.Order), Is.EqualTo((ConstructionPhase.Unplanned, (OrderId?)null)));
        Assert.That(ConstructionProgress.ActiveOrder(engine.Snapshot, DefaultVessel.DockB), Is.Null);
    }
}
