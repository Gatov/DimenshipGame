using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Orders;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// A room as its inspector shows it (room programs spec, "What the player sees"): the program and its
/// text, the batch, the wait in words, the time shares and the job list in the order the room works it.
/// </summary>
public class RoomReportTests
{
    [Test]
    public void ARoomOnAnOrder_ShowsItsProgram_ItsWait_AndItsJobsInRankOrder()
    {
        var engine = Shipped.Engine();
        var first = OrderEngine.Order(engine, DefaultVessel.Component, 32_000);
        var second = OrderEngine.Order(engine, DefaultVessel.Component, 16_000);
        engine.Advance(1);

        var report = RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.FactoryA)!;

        Assert.That(report.Program, Is.EqualTo("Basic"));
        Assert.That(report.ProgramLines, Is.EqualTo(new[] { "when room is empty", "  get batch(1)" }));
        Assert.That(report.Batch, Is.EqualTo(1));
        Assert.That(report.Wait, Is.EqualTo("WAITING FOR DELIVERY"));
        Assert.That(report.Jobs.Select(j => (j.Order, j.Place, j.Schematic, j.Made, j.Runs, j.Now, j.Held)), Is.EqualTo(new[]
        {
            (first.Id, 0, DefaultVessel.PressComponents, 0, 2, true, false),
            (second.Id, 1, DefaultVessel.PressComponents, 0, 1, false, false),
        }));
    }

    [Test]
    public void AHeldOrdersJob_IsListedAndMarked()
    {
        var engine = Shipped.Engine();
        var order = OrderEngine.Order(engine, DefaultVessel.Component, 16_000);
        Assert.That(engine.Execute(new HoldOrder(order.Id)), Is.InstanceOf<CommandAccepted>());
        engine.Advance(1);

        var report = RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.FactoryA)!;

        Assert.That(report.Wait, Is.EqualTo("ORDERS HELD"));
        Assert.That(report.Jobs.Single().Held, Is.True);
    }

    [Test]
    public void TheTimeShares_AddUpTo100()
    {
        var engine = Shipped.Engine();
        OrderEngine.Order(engine, DefaultVessel.Component, 160_000);
        engine.Advance(97);

        var time = RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.FactoryA)!.Time;

        Assert.That(time.Sum(t => t.Percent), Is.EqualTo(100));
        Assert.That(time.Select(t => t.Category), Does.Contain(UtilizationCategory.Working).And.Contain(UtilizationCategory.WaitingForDelivery));
        Assert.That(time.All(t => t.Percent > 0), "a category with no ticks is left out");
    }

    [Test]
    public void TheTimeShares_AddUpTo100_WhenThirdsWouldRoundTo99()
    {
        var snapshot = Shipped.Engine().Snapshot;
        var thirds = new UtilizationReading(3, 1, 0, 1, 1, 0, 0, 0, 0);
        snapshot = snapshot with
        {
            Executors = snapshot.Executors.Select(e => e.Id == DefaultVessel.FactoryA ? e with { Utilization = thirds } : e).ToList(),
        };

        var time = RoomReport.For(snapshot, Shipped.Catalog, DefaultVessel.FactoryA)!.Time;

        Assert.That(time, Is.EqualTo(new[]
        {
            (UtilizationCategory.Working, 34),
            (UtilizationCategory.WaitingForDelivery, 33),
            (UtilizationCategory.MissingMaterial, 33),
        }));
    }

    [Test]
    public void AnythingNotARoom_HasNoReport()
    {
        var snapshot = Shipped.Engine().Snapshot;

        Assert.That(RoomReport.For(snapshot, Shipped.Catalog, DefaultVessel.Extractor01), Is.Null);
        Assert.That(RoomReport.For(snapshot, Shipped.Catalog, new ExecutorId("nowhere")), Is.Null);
    }

    [Test]
    public void TheOrderList_IsInRankOrder_AndNamesEachOrderByItsPlace()
    {
        var engine = Shipped.Engine();
        var first = OrderEngine.Order(engine, DefaultVessel.Component, 32_000);
        var second = OrderEngine.Order(engine, DefaultVessel.Component, 16_000);
        Assert.That(engine.Execute(new RankOrder(second.Id, 0)), Is.InstanceOf<CommandAccepted>());
        Assert.That(engine.Execute(new HoldOrder(first.Id)), Is.InstanceOf<CommandAccepted>());

        var list = OrderList.For(engine.Snapshot, Shipped.Catalog);

        Assert.That(list.Select(o => (o.Id, o.Name, o.Status)), Is.EqualTo(new[]
        {
            (second.Id, "COMPONENTS #1", "WAITING"),
            (first.Id, "COMPONENTS #2", "HELD"),
        }));
        Assert.That(list[0].Jobs.Single().RoomLabel, Is.EqualTo("Factory Alpha"));
    }

    [Test]
    public void AnOrderToABareSlot_SaysTheSpaceMustBePreparedFirst()
    {
        // Random play's finding 6: the order is accepted and waits, ranked, for a line that only
        // preparing the space lays, and nothing said so.
        var engine = SimulationEngine.NewGame(Shipped.Catalog, Shipped.Unfinished);
        var slot = engine.Snapshot.Executors.Single(e => e.Id == DefaultVessel.DockB);
        Assert.That(slot.Space.State, Is.EqualTo(SpaceState.Bare), "fixture: Launch Pad 2 opens bare");
        var plan = engine.PlanOrder(new OrderRequest(
            new ItemAmount(DefaultVessel.MissionDockConstructionUnit, 1_000), slot.LocalStorage, slot.Id));
        Assert.That(engine.Execute(new PlaceOrder(plan)), Is.InstanceOf<CommandAccepted>());

        Assert.That(OrderList.For(engine.Snapshot, Shipped.Catalog).Single().Status, Is.EqualTo("WAITING: PREPARE THIS SPACE FIRST"));
    }
}
