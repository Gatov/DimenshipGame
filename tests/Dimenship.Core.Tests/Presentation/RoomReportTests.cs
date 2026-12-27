using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Orders;
using Dimenship.Core.Tests.Programs;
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
        Assert.That(report.ProgramLines.Select(l => l.Text), Is.EqualTo(Lines(OrderEngine.Basic)));
        Assert.That(report.ProgramLines[report.CurrentLine!.Value].Text.Trim(), Is.EqualTo("job = next queued work, 1 full run"));
        Assert.That(report.Wait, Is.EqualTo("WAITING FOR DELIVERY"));
        Assert.That(
            Queue(engine).Select(o => (o.Id, o.Place, Job: o.Jobs.Single(), o.Held))
                .Select(o => (o.Id, o.Place, o.Job.Schematic, o.Job.Made, o.Job.Asked, o.Job.Now, o.Held)),
            Is.EqualTo(new[]
            {
                (first.Id, 0, DefaultVessel.PressComponents, 0L, 32_000L, true, false),
                (second.Id, 1, DefaultVessel.PressComponents, 0L, 16_000L, false, false),
            }));
        Assert.That(Ordered(engine, DefaultVessel.FactoryA), Is.EqualTo(2));
    }

    /// <summary>Factory Alpha's queue, as its inspector lists it under MAKE HERE.</summary>
    private static IReadOnlyList<OrderRow> Queue(SimulationEngine engine) =>
        OrderList.At(OrderList.For(engine.Snapshot, Shipped.Catalog), DefaultVessel.FactoryA);

    /// <summary>The count on a facility's card.</summary>
    private static int Ordered(SimulationEngine engine, ExecutorId facility) =>
        RoomReport.OrderedFor(engine.Snapshot, engine.Snapshot.Executors.Single(e => e.Id == facility));

    private static IReadOnlyList<string> Lines(ProgramId program) =>
        RuleText.Lines(Shipped.Catalog.Program(program)!, Shipped.Catalog).Select(l => l.Text).ToList();

    [Test]
    public void AHeldOrdersJob_IsListedAndMarked()
    {
        var engine = Shipped.Engine();
        var order = OrderEngine.Order(engine, DefaultVessel.Component, 16_000);
        Assert.That(engine.Execute(new HoldOrder(order.Id)), Is.InstanceOf<CommandAccepted>());
        engine.Advance(1);

        var report = RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.FactoryA)!;

        Assert.That(report.Wait, Is.EqualTo("ORDERS HELD"));
        Assert.That(Queue(engine).Single().Held, Is.True);
        Assert.That(Ordered(engine, DefaultVessel.FactoryA), Is.EqualTo(1), "it keeps its place");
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
        Assert.That((row.Status, row.Tone), Is.EqualTo(("MAKING", Tone.Good)));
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

        AdvanceUntil(engine, s => s.Orders.Single(o => o.Id == id) is { State: OrderState.Active } o && o.Jobs.All(j => j.Made >= j.Lots));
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
            new RoomNeedRow(DefaultVessel.BasicMetals, 800_000, 500_000, 1, 0, null),
            new RoomNeedRow(DefaultVessel.TechnicalMaterials, 35_000, 0, 1, 0, DefaultVessel.BasicMetals),
        }));
        Assert.That(report.CurrentLine, Is.EqualTo(5));
        Assert.That(report.ProgramLines[5].Text.Trim(), Is.EqualTo("job = Basic Metals, min(need, 10 full runs)"));
        Assert.That(Ordered(engine, DefaultVessel.ReactorA), Is.Zero, "no order's job is the reactor's");
    }

    [Test]
    public void AReactorOnAStockOrder_IsOnTheLineThatMakesOrderedStock()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.MatterMix, 10_000_000));
        OrderEngine.Order(engine, DefaultVessel.BasicMetals, 100_000);
        engine.Advance(1);

        var report = RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.ReactorA)!;

        Assert.That(report.CurrentLine, Is.Not.Null);
        Assert.That(report.ProgramLines[report.CurrentLine!.Value].Text.Trim(), Is.EqualTo("job = next queued work, 10 full runs"));
        Assert.That(Ordered(engine, DefaultVessel.ReactorA), Is.EqualTo(1));
    }

    /// <summary>
    /// The tasks a program made are rows of the queue too, each above the task its product is for, since that is the order
    /// they get material in (tasks book their material spec, Decision 7).
    /// </summary>
    [Test]
    public void TheQueue_ListsTheTasksAProgramMade_AboveTheOnesTheyAreFor()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.BasicMetals, 80_000), new ItemAmount(DefaultVessel.TechnicalMaterials, 1_000));
        OrderEngine.Run(engine, DefaultVessel.FactoryA, "Makes its parts", SpecPrograms.MakesItsParts);
        var frame = OrderEngine.Order(engine, DefaultVessel.RobotFrame, 1_000, DefaultVessel.AssembleFrames, DefaultVessel.FactoryA);
        engine.Advance(1);

        Assert.That(RoomReport.Queue(engine.Snapshot, Shipped.Catalog, DefaultVessel.FactoryA), Is.EqualTo(new[]
        {
            new QueueRow(null, DefaultVessel.PressComponents, 16_000, 0, ByProgram: true, InHand: true, null, new Produce(DefaultVessel.PressComponents, 16)),
            new QueueRow(null, DefaultVessel.AssembleModules, 4_000, 0, ByProgram: true, InHand: false, new ItemAmount(DefaultVessel.Component, 16_000),
                new Produce(DefaultVessel.AssembleModules, 4)),
            new QueueRow(frame.Id, DefaultVessel.AssembleFrames, 1_000, 0, ByProgram: false, InHand: false, new ItemAmount(DefaultVessel.Module, 4_000),
                new Produce(DefaultVessel.AssembleFrames, 1)),
        }));
        Assert.That(RoomReport.Queue(engine.Snapshot, Shipped.Catalog, DefaultVessel.ReactorA), Is.Empty);
    }

    /// <summary>A task whose product nothing here takes comes after every order, and an order's own batch is marked on its row.</summary>
    [Test]
    public void TheQueue_PutsATaskNothingHereTakes_Last()
    {
        var engine = OrderEngine.WithFactoryBeta(new ItemAmount(DefaultVessel.BasicMetals, 1_000_000));
        OrderEngine.MakesTheQueueThenComponents(engine, DefaultVessel.FactoryA, SpecPrograms.FullRuns(1));
        OrderEngine.Order(engine, OrderEngine.Bulkhead, 1_000, OrderEngine.AssembleBulkheads, DefaultVessel.FactoryB);
        engine.Advance(1);
        var unit = OrderEngine.Order(engine, DefaultVessel.Component, 16_000, DefaultVessel.PressComponents, DefaultVessel.FactoryA);

        Assert.That(
            RoomReport.Queue(engine.Snapshot, Shipped.Catalog, DefaultVessel.FactoryA).Select(r => (r.Order, r.ByProgram, r.InHand)),
            Is.EqualTo(new[] { ((OrderId?)unit.Id, false, false), (null, true, true) }));
    }

    /// <summary>A factory is shown what factories make and some facility waits for, and none of the reactors' needs.</summary>
    [Test]
    public void AFactory_ShowsWhatFacilitiesNeedOfIt()
    {
        var engine = OrderEngine.WithFactoryBeta(new ItemAmount(DefaultVessel.Component, 1_000));
        OrderEngine.MakesNeededComponents(engine, DefaultVessel.FactoryA);
        FacilityProgramPlayTests.BetaStocksBulkheads(engine, below: 10_000);
        engine.Advance(1);

        var alpha = RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.FactoryA)!;
        var reactor = RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.ReactorA)!;

        Assert.That(alpha.Needs, Is.EqualTo(new[]
        {
            new RoomNeedRow(DefaultVessel.Component, 7_000, 7_000, 0, 1, null),
            new RoomNeedRow(OrderEngine.Bulkhead, 0, 2_000, 0, 0, null),
        }), "Alpha presses the seven, and Beta's bulkheads are on their way to storage");
        Assert.That(reactor.Needs.Select(n => (n.Item, n.Orders, n.Facilities)), Does.Contain((DefaultVessel.BasicMetals, 0, 2)),
            "Beta's bulkheads, and the Components Alpha would press for them");
    }

    /// <summary>A job a program chose is no order's, and was shown by no list: only the facility's JOB row can say it.</summary>
    [Test]
    public void AJobAProgramChose_IsShownWithWhatIsMadeOfIt_AndTheLineThatSetIt()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.BasicMetals, 2_000_000));
        OrderEngine.Run(engine, DefaultVessel.FactoryA, "Press",
            SpecPrograms.Job(SpecPrograms.If(new FactHolds(Fact.HasNoJob), new RuleStep[] { new SetJob(DefaultVessel.Component, SpecPrograms.FullRuns(5)) })),
            SpecPrograms.LoadWhatJobNeeds);
        RoomReport Report() => RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.FactoryA)!;

        AdvanceUntil(engine, _ => Report().Job is { Made: 32_000 });

        Assert.That(Report().Job, Is.EqualTo(new RoomJobNow(DefaultVessel.Component, 32_000, 80_000, null, Waiting: false)));
        Assert.That(Report().ProgramLines[Report().CurrentLine!.Value].Text.Trim(), Is.EqualTo("job = Components, 5 full runs"));
        Assert.That(Ordered(engine, DefaultVessel.FactoryA), Is.Zero);
    }

    [Test]
    public void AJobThatCannotLoad_IsShownWaiting_WithTheLineThatSetIt()
    {
        var engine = OrderEngine.WithFactoryBeta();
        FacilityProgramPlayTests.BetaStocksBulkheads(engine, below: 10_000);
        var order = OrderEngine.Order(engine, DefaultVessel.Component, 48_000, DefaultVessel.PressComponents, DefaultVessel.FactoryA);
        OrderEngine.OrderedBatch(engine, DefaultVessel.FactoryA, 2);

        var alpha = RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.FactoryA)!;
        var beta = RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.FactoryB)!;

        Assert.That(beta.Job, Is.EqualTo(new RoomJobNow(new ItemId("bulkhead"), 0, 2_000, null, Waiting: true)));
        Assert.That(beta.ProgramLines[beta.CurrentLine!.Value].Text.Trim(), Is.EqualTo("job = Bulkheads, 2 full runs"));
        Assert.That(alpha.Job, Is.EqualTo(new RoomJobNow(DefaultVessel.Component, 0, 32_000, order.Id, Waiting: true)), "two full runs of the order's 48, as its line says");
    }

    /// <summary>With neither Matter Mix nor void dust a reactor's job has no recipe yet, so how much a full run of it makes cannot be said.</summary>
    [Test]
    public void AJobWhoseSourceIsNotFound_SaysNoNumberOfBatches()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.Component, 4_000));
        OrderEngine.Order(engine, OrderEngine.Bulkhead, 1_000);

        Assert.That(RoomReport.For(engine.Snapshot, Shipped.Catalog, DefaultVessel.ReactorA)!.Job,
            Is.EqualTo(new RoomJobNow(DefaultVessel.BasicMetals, 0, 0, null, Waiting: true)));
    }

    [Test]
    public void AFacilityWithNothingToDo_HasNoJob()
    {
        Assert.That(RoomReport.For(Shipped.Engine().Snapshot, Shipped.Catalog, DefaultVessel.FactoryA)!.Job, Is.Null);
    }

    /// <summary>A reactor takes its queue before any need, but not in the middle of a batch.</summary>
    [Test]
    public void AStockOrderBehindNeeds_SaysWhoHasTheReactor()
    {
        var engine = OrderEngine.WithHold(
            new ItemAmount(DefaultVessel.Component, 4_000),
            new ItemAmount(DefaultVessel.MatterMix, 20_000_000));
        var bulkhead = OrderEngine.Order(engine, OrderEngine.Bulkhead, 1_000);
        engine.Advance(1);
        var stock = OrderEngine.Order(engine, DefaultVessel.BasicMetals, 100_000);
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

        Assert.That(
            list.Select(o => (o.Id, OrderList.NameOf(engine.Snapshot, Shipped.Catalog, o.Id), o.Status, o.Tone)),
            Is.EqualTo(new[]
            {
                (second.Id, "COMPONENTS #1", "WAITING", Tone.Routine),
                (first.Id, "COMPONENTS #2", "HELD", Tone.Routine),
            }));
        Assert.That(list[0].Jobs.Single().RoomLabel, Is.EqualTo("Factory Alpha"));
    }

    [Test]
    public void AnOrderToABareSlot_SaysTheSpaceMustBePreparedFirst()
    {
        // Random play's finding 6: the order is accepted and waits, ranked, for a line that only
        // preparing the space lays, and nothing said so.
        var engine = Shipped.Engine();
        var slot = engine.Snapshot.Executors.Single(e => e.Id == DefaultVessel.DockB);
        Assert.That(slot.Space.State, Is.EqualTo(SpaceState.Bare), "fixture: Launch Pad 2 opens bare");
        var plan = engine.PlanOrder(new OrderRequest(
            new ItemAmount(DefaultVessel.MissionDockConstructionUnit, 1_000), slot.LocalStorage, slot.Id));
        Assert.That(engine.Execute(new PlaceOrder(plan)), Is.InstanceOf<CommandAccepted>());

        var row = OrderList.For(engine.Snapshot, Shipped.Catalog).Single();
        Assert.That((row.Status, row.Tone), Is.EqualTo(("WAITING: PREPARE THIS SPACE FIRST", Tone.Attention)));
    }

    /// <summary>Two orders for Factory Alpha, the second behind the first, with the factory's wait written in.</summary>
    private static (Tone First, Tone Second) TonesWhile(RoomWait wait)
    {
        var engine = Shipped.Engine();
        OrderEngine.Order(engine, DefaultVessel.Component, 32_000);
        OrderEngine.Order(engine, DefaultVessel.Component, 16_000);
        engine.Advance(1);
        var snapshot = engine.Snapshot with
        {
            Executors = engine.Snapshot.Executors
                .Select(e => e.Id == DefaultVessel.FactoryA ? e with { Room = e.Room! with { Wait = wait } } : e)
                .ToList(),
        };
        var rows = OrderList.For(snapshot, Shipped.Catalog);
        Assert.That(rows.Select(r => r.Jobs.Single().Now), Is.EqualTo(new[] { true, false }), "fixture");
        return (rows[0].Tone, rows[1].Tone);
    }

    [TestCase(RoomWait.WaitingForDelivery)]
    [TestCase(RoomWait.GoodsLeaving)]
    [TestCase(RoomWait.ChangingOver)]
    public void AnOrderWhoseRoomIsOnAStepThatEndsByItself_IsRoutine_AndSoIsTheOneBehindIt(RoomWait wait)
    {
        // The list read amber over a changeover that the facility's own card called routine.
        Assert.That(TonesWhile(wait), Is.EqualTo((Tone.Routine, Tone.Routine)));
    }

    [TestCase(RoomWait.MissingMaterial)]
    [TestCase(RoomWait.StorageFull)]
    [TestCase(RoomWait.NoPower)]
    public void AnOrderWhoseRoomIsStopped_AsksForThePlayer_AndSoDoesTheOneBehindIt(RoomWait wait)
    {
        Assert.That(TonesWhile(wait), Is.EqualTo((Tone.Attention, Tone.Attention)));
    }

    [Test]
    public void AnOrderBehindOneBeingMade_IsRoutine()
    {
        Assert.That(TonesWhile(RoomWait.None), Is.EqualTo((Tone.Good, Tone.Routine)));
    }

    [Test]
    public void OrdersAtARoom_AreThoseWithUnfinishedWorkThere_InRankOrder()
    {
        var engine = Shipped.Engine();
        var first = OrderEngine.Order(engine, DefaultVessel.Component, 16_000, DefaultVessel.PressComponents, DefaultVessel.FactoryA);
        OrderEngine.Order(engine, DefaultVessel.BasicMetals, 20_000, DefaultVessel.SynthesizeBasic, DefaultVessel.ReactorA);
        var third = OrderEngine.Order(engine, DefaultVessel.Component, 160_000, DefaultVessel.PressComponents, DefaultVessel.FactoryA);
        OrderId[] At() => OrderList.At(OrderList.For(engine.Snapshot, Shipped.Catalog), DefaultVessel.FactoryA).Select(r => r.Id).ToArray();

        Assert.That(At(), Is.EqualTo(new[] { first.Id, third.Id }), "the reactor's order has nothing here");

        AdvanceUntil(engine, s => s.Orders.Single(o => o.Id == first.Id).Jobs.All(j => j.Made >= j.Lots));

        Assert.That(At(), Is.EqualTo(new[] { third.Id }), "an order whose work here is made has left the queue");
    }
}
