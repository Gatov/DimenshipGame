using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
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
    public void TheProgramsOnOffer_AreWordedAtTheRoomsBatch_AndTheCurrentOneIsMarked()
    {
        // Fix round 1, item 7: CHANGE listed every program at batch 1 beside a room set to 4, so the
        // text the player chose by was not the text the room would run.
        var engine = Shipped.Engine();
        OrderEngine.Program(engine, DefaultVessel.FactoryA, OrderEngine.FullLoad, 4);

        var report = RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.FactoryA)!;

        Assert.That(report.Choices.Select(c => c.Id), Is.EqualTo(new[] { OrderEngine.Basic, OrderEngine.FullLoad }),
            "a factory is offered a factory's programs and no other kind's");
        foreach (var choice in report.Choices)
        {
            Assert.That(choice.Lines, Is.EqualTo(ProgramText.Lines(Shipped.Catalog.Program(choice.Id)!, 4, Shipped.Catalog)), choice.Id.Value);
        }

        Assert.That(report.Choices.Single(c => c.Current).Id, Is.EqualTo(OrderEngine.FullLoad));
        Assert.That(report.Choices.Single(c => c.Id == OrderEngine.Basic).Lines,
            Is.Not.EqualTo(ProgramText.Lines(Shipped.Catalog.Program(OrderEngine.Basic)!, 1, Shipped.Catalog)),
            "fixture: the batch shows in the program's text");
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
    public void TheTimeShares_OfARoomWithNoHistory_AreEmpty_NotAHundredPercentOfAnything()
    {
        var engine = Shipped.Engine();
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == DefaultVessel.FactoryA).Utilization.Measured, Is.Zero, "fixture");

        Assert.That(RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.FactoryA)!.Time, Is.Empty);
    }

    [Test]
    public void AnOrderARoomIsWorkingOn_IsMaking_AndIsDoneByWhatItsLastJobMade()
    {
        var engine = Shipped.Engine();
        var order = OrderEngine.Order(engine, DefaultVessel.Component, 32_000);
        AdvanceUntil(engine, s => s.Executors.Single(e => e.Id == DefaultVessel.FactoryA).Room!.Wait == RoomWait.None);

        var row = OrderList.For(engine.Snapshot, Shipped.Catalog).Single(r => r.Id == order.Id);
        Assert.That(row.Status, Is.EqualTo("MAKING"));
        Assert.That(row.Jobs.Single(j => j.Room == DefaultVessel.FactoryA).Now, Is.True);

        AdvanceUntil(engine, s => s.Orders.Single(o => o.Id == order.Id).Jobs[^1].Made >= 2);
        var reading = engine.Snapshot.Orders.Single(o => o.Id == order.Id);
        var perRun = Shipped.Catalog.Schematics.Get(reading.Jobs[^1].Schematic).Output.Quantity;
        Assert.That(OrderList.For(engine.Snapshot, Shipped.Catalog).Single(r => r.Id == order.Id).Done,
            Is.EqualTo(Math.Min(reading.Jobs[^1].Made * perRun, 32_000L)));
    }

    /// <summary>
    /// The unit made, it goes home to storage from its room first and is delivered from there (Decision 7):
    /// until it is in storage nothing is delivering it, and the order says it is on its way (final fix
    /// wave, item 1; this read DELIVERING from the tick the unit was made).
    /// </summary>
    [Test]
    public void AConstructionOrderWhoseUnitIsMade_SaysItIsOnTheWay_ThenIsDelivering_AndIsDoneByWhatArrived()
    {
        var engine = Shipped.Engine();
        var slot = engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA);
        var request = ConstructionOrder.For(engine.Catalog.Facility(slot.Archetype)!, slot.Id, slot.LocalStorage)!.Request;
        var placed = (CommandAccepted)engine.Execute(new PlaceOrder(engine.PlanOrder(request)));
        var id = placed.Order!.Value;

        AdvanceUntil(engine, s => s.Orders.Single(o => o.Id == id) is { State: OrderState.Active } o && o.Jobs.All(j => j.Made >= j.Runs));
        Assert.That(OrderList.For(engine.Snapshot, Shipped.Catalog).Single(r => r.Id == id).Status,
            Is.EqualTo("WAITING: NONE IN STORAGE · ON THE WAY"));

        AdvanceUntil(engine, s => OrderList.For(s, Shipped.Catalog).Single(r => r.Id == id).Status == "DELIVERING");
        var row = OrderList.For(engine.Snapshot, Shipped.Catalog).Single(r => r.Id == id);
        Assert.That(row.Done, Is.EqualTo(engine.Snapshot.Orders.Single(o => o.Id == id).Delivered).And.Zero,
            "a slot's order is done by what arrived, and the unit is made but not there");
    }

    private static void AdvanceUntil(SimulationEngine engine, Func<WorldSnapshot, bool> done)
    {
        for (var tick = 0; tick < 3_000 && !done(engine.Snapshot); tick++)
        {
            engine.Advance(1);
        }

        Assert.That(done(engine.Snapshot), "fixture: the condition never held");
    }

    [Test]
    public void AnythingNotARoom_HasNoReport()
    {
        var snapshot = Shipped.Engine().Snapshot;

        Assert.That(RoomReport.For(snapshot, Shipped.Catalog, DefaultVessel.Extractor01), Is.Null);
        Assert.That(RoomReport.For(snapshot, Shipped.Catalog, new ExecutorId("nowhere")), Is.Null);
    }

    /// <summary>
    /// A reactor works for every order, so its inspector shows what they need together and which comes first,
    /// with the line of its program it is on (reactor program spec, Decisions 3 and 6).
    /// </summary>
    [Test]
    public void AReactor_ShowsWhatIsNeeded_WhatComesFirst_AndTheLineItIsOn()
    {
        var engine = WaitTextTests.TechnicalMaterialsBehindMetal();

        var report = RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.ReactorA)!;

        Assert.That(report.Needs, Is.EqualTo(new[]
        {
            new RoomNeedRow(DefaultVessel.BasicMetals, 800_000, 800_000, 2, null),
            new RoomNeedRow(DefaultVessel.TechnicalMaterials, 35_000, 0, 1, DefaultVessel.BasicMetals),
        }));
        Assert.That(report.CurrentLine, Is.EqualTo(3));
        Assert.That(report.ProgramLines[3], Does.Contain("make Basic Metals from Matter Mix"));
        Assert.That(report.UsesBatch, Is.False);
        Assert.That(report.Notes, Is.EqualTo(ProgramText.Notes(Shipped.Catalog.Program(OrderEngine.BasicReactor)!)));
        Assert.That(report.Jobs, Is.Empty, "no order's job is the reactor's");
    }

    [Test]
    public void AReactorOnAStockOrder_IsOnTheLineThatMakesOrderedStock()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.MatterMix, 10_000_000));
        OrderEngine.Order(engine, DefaultVessel.BasicMetals, 100_000);
        engine.Advance(1);

        var report = RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.ReactorA)!;

        Assert.That(report.CurrentLine, Is.Not.Null);
        Assert.That(report.ProgramLines[report.CurrentLine!.Value].Trim(), Is.EqualTo("make ordered stock, batch(10)"));
        Assert.That(report.Jobs, Has.Count.EqualTo(1));
    }

    [Test]
    public void AFactory_ShowsNoNeeds_AndItsProgramUsesTheRoomsBatch()
    {
        var engine = WaitTextTests.TechnicalMaterialsBehindMetal();

        var report = RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.FactoryA)!;

        Assert.That((report.Needs.Count, report.UsesBatch, report.CurrentLine, report.Notes.Count), Is.EqualTo((0, true, (int?)null, 0)));
    }

    [Test]
    public void AStockOrderBehindNeeds_SaysWhoHasTheReactor()
    {
        var engine = OrderEngine.WithHold(
            new ItemAmount(DefaultVessel.Component, 4_000),
            new ItemAmount(DefaultVessel.MatterMix, 20_000_000));
        var stock = OrderEngine.Order(engine, DefaultVessel.BasicMetals, 100_000);
        var bulkhead = OrderEngine.Order(engine, OrderEngine.Bulkhead, 1_000);
        string Status() => OrderList.For(engine.Snapshot, Shipped.Catalog).Single(o => o.Id == stock.Id).Status;
        engine.Advance(1);

        Assert.That(Status(), Is.EqualTo("WAITING: ORDERS NEED THE REACTOR FIRST"));

        engine.Execute(new CancelOrder(bulkhead.Id));
        OrderEngine.RunUntilComplete(engine, stock.Id, 2_000);
        Assert.That(OrderList.For(engine.Snapshot, Shipped.Catalog), Is.Empty);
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
