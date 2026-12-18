using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// The stalls the old rules were known for, and the sequences the Task 6 review traced, as named tests
/// on the room programs (spec, "How we know it works", items 2 and 3): each finishes, with material
/// weighed at every tick (<see cref="MaterialLedger"/>), so nothing a cancel or a hold moves can appear
/// or vanish on the way. The large orders also report how long they took, at batch 1 and batch 5, for
/// <c>docs/reviews/2026-12-16-room-programs-first-measurements.md</c>; a large order that did not finish
/// would go to the owner before any tuning.
/// </summary>
public class KnownStallTests
{
    private const long Limit = 200_000;

    private static void Accept(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    private static Order Place(SimulationEngine engine, ItemId item, long quantity)
    {
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(item, quantity)));
        Assert.That(plan.Refusal, Is.Null, $"fixture: {item} {quantity} is refused");
        Accept(engine, new PlaceOrder(plan));
        return engine.State.Orders.All[^1];
    }

    /// <summary>
    /// A cancel weighed: the material changes by exactly the factory run it scraps (its inputs out,
    /// their weight in Scrap) and by nothing else, and the ledger starts again from there.
    /// </summary>
    private static void Cancel(SimulationEngine engine, MaterialLedger ledger, Order order)
    {
        var expected = new Dictionary<ItemId, long>();
        foreach (var id in order.Jobs)
        {
            if (engine.State.Tasks.Task(id) is { RunActive: true, RunAwaitingDeposit: false } job
                && Room(engine, job.ExecutorId) is var room
                && engine.Catalog.Facility(room.Archetype)!.Type == FacilityType.Factory)
            {
                foreach (var input in engine.Catalog.Schematics.Get(job.Produce.Schematic).Inputs)
                {
                    expected[input.Item] = expected.GetValueOrDefault(input.Item) - input.Quantity;
                    expected[engine.Catalog.Scrap!.Value] = expected.GetValueOrDefault(engine.Catalog.Scrap!.Value)
                        + engine.Catalog.Item(input.Item)!.WeightOf(input.Quantity);
                }
            }
        }

        var before = MaterialLedger.Weigh(engine);
        Accept(engine, new CancelOrder(order.Id));
        Assert.That(MaterialLedger.Change(before, MaterialLedger.Weigh(engine)), Is.EquivalentTo(expected),
            "a cancel scraps the factory run being made and moves nothing else");
        ledger.Rebase();
    }

    /// <summary>Nothing an order moved is still moving: no haul, no batch, no scrap waiting.</summary>
    private static bool Settled(SimulationEngine engine) =>
        engine.State.Tasks.All.All(t => t.Purpose == HaulPurpose.None || t.IsFinished)
        && engine.State.Vessel.Facilities.All(f => f.Batch is null && f.PendingScrap == 0);

    // ------------------------------------------------------------------------------------------------
    // The old rules' known stalls.
    // ------------------------------------------------------------------------------------------------

    /// <summary>
    /// The co-input review's sequence (<c>CoInputRoomTests.ACancelledOrdersKit_...</c>): bulkheads,
    /// modules and a frame ordered together on the shipped vessel, the bulkheads cancelled a hundred
    /// ticks in with their kit in Factory Alpha, and a second bulkhead order behind. Under the old rules
    /// the frame once waited for good at a buffer 98% full.
    /// </summary>
    [Test]
    public void CancellingBesideTwoOrders_BothFinish()
    {
        var engine = Shipped.StockedEngine();
        var bulkheads = Place(engine, Bulkhead, 4_000);
        var modules = Place(engine, Module, 2_500);
        var frame = Place(engine, RobotFrame, 1_000);
        var ledger = new MaterialLedger(engine);
        ledger.Advance(100);
        Cancel(engine, ledger, bulkheads);
        var again = Place(engine, Bulkhead, 2_000);

        ledger.AdvanceUntil(() => modules.IsFinished && frame.IsFinished && again.IsFinished, 20_000, "the three orders finish");

        Assert.That((modules.State, frame.State, again.State), Is.EqualTo((OrderState.Complete, OrderState.Complete, OrderState.Complete)));
    }

    /// <summary>Three orders for Factory Alpha; the first is cancelled mid-batch, the second a while later, and the third finishes.</summary>
    [Test]
    public void TwoOrdersCancelledInTurn_TheThirdFinishes()
    {
        var engine = Shipped.StockedEngine();
        Program(engine, FactoryA, Basic, 3);
        var first = Place(engine, Bulkhead, 4_000);
        var second = Place(engine, Module, 4_000);
        var third = Place(engine, RobotFrame, 2_000);
        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => Job(engine, first, first.Jobs.Count - 1).RunActive, 2_000, "the bulkheads' run starts");
        Cancel(engine, ledger, first);
        ledger.AdvanceUntil(() => second.Jobs.Any(j => engine.State.Tasks.Task(j)!.RunActive), 2_000, "the modules' work starts");
        Cancel(engine, ledger, second);

        ledger.AdvanceUntil(() => third.IsFinished, 20_000, "the frames finish");

        Assert.That(third.State, Is.EqualTo(OrderState.Complete));
        ledger.AdvanceUntil(() => Settled(engine), 1_000, "everything goes home");
    }

    /// <summary>
    /// Known issue 4 (<c>docs/reviews/2026-12-16-known-issues.md</c>): five modules ordered, cancelled
    /// part-way, and a module and a half ordered again; the old rules left the new order waiting for good
    /// beside the stock. Under the old rules the cancel came 1,200 ticks in; rooms make five modules far
    /// sooner, so it comes when the modules' own job has started, with Components and Technical Materials
    /// made. The new order plans from what the first made, which is in storage now, and finishes.
    /// </summary>
    [Test]
    public void ReorderingAfterACancel_UsesWhatWasMade_AndFinishes()
    {
        var engine = Shipped.StockedEngine();
        var first = Place(engine, Module, 5_000);
        var assemble = Job(engine, first, first.Jobs.Count - 1);
        Assert.That(assemble.Produce.Schematic, Is.EqualTo(AssembleModules), "fixture: the last job assembles the modules");
        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => assemble.RunActive, 2_000, "the modules' first run starts");
        Cancel(engine, ledger, first);
        ledger.AdvanceUntil(() => Settled(engine), 1_000, "the cancelled order's goods go home");
        var made = new[] { Component, TechnicalMaterials, Module }.Where(i => InHold(engine, i) > 0).ToList();
        Assert.That(made, Is.Not.Empty, "fixture: the first order made something");

        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(Module, 1_500)));
        Assert.That(plan.Uses.Select(u => u.Item).Intersect(made), Is.Not.Empty, "the new plan uses what was made");
        Accept(engine, new PlaceOrder(plan));
        var again = engine.State.Orders.All[^1];

        ledger.AdvanceUntil(() => again.IsFinished, 20_000, "the new order finishes");
        Assert.That(again.State, Is.EqualTo(OrderState.Complete));
    }

    /// <summary>
    /// Large orders on Free play's stocked vessel (spec item 3), every room on Basic at batch 1 and at
    /// batch 5. Each prints the ticks it took for the measurements document.
    /// </summary>
    [TestCase("bulkhead", 4)]
    [TestCase("bulkhead", 6)]
    [TestCase("bulkhead", 10)]
    [TestCase("module", 10)]
    [TestCase("robot_frame", 5)]
    public void ALargeOrder_Finishes(string item, int pieces)
    {
        foreach (var batch in new[] { 1, 5 })
        {
            var engine = Shipped.StockedEngine();
            foreach (var room in new[] { ReactorA, FactoryA })
            {
                Program(engine, room, Basic, batch);
            }

            var order = Place(engine, new ItemId(item), pieces * 1_000L);
            var ledger = new MaterialLedger(engine);
            ledger.AdvanceUntil(() => order.IsFinished, Limit, $"{pieces} {item} at batch {batch} finish");

            Assert.That(order.State, Is.EqualTo(OrderState.Complete));
            TestContext.Out.WriteLine($"{pieces} {item}, batch {batch}: {engine.State.Clock.Tick} ticks");
        }
    }

    // ------------------------------------------------------------------------------------------------
    // The Task 6 review's sequences.
    // ------------------------------------------------------------------------------------------------

    /// <summary>
    /// A factory's batch held with a run in progress and kits on the line, then cancelled while that
    /// run is still being made: the run is scrapped, everything else goes home, and the room is free.
    /// </summary>
    [Test]
    public void HoldingThenCancelling_ScrapsTheRunInProgress_AndSendsTheRestHome()
    {
        var engine = Shipped.StockedEngine();
        Program(engine, FactoryA, Basic, 3);
        var order = Order(engine, Bulkhead, 3_000, AssembleBulkheads, FactoryA);
        var job = Job(engine, order, order.Jobs.Count - 1);
        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => job.RunActive, 2_000, "the first bulkhead run starts");
        Accept(engine, new HoldOrder(order.Id));
        ledger.Advance(1);
        Assert.That(job.RunActive, Is.True, "fixture: the run goes on through the hold");

        Cancel(engine, ledger, order);

        Assert.That((job.IsFinished, Room(engine, FactoryA).PendingScrap), Is.EqualTo((true, 820_000L)));
        ledger.AdvanceUntil(() => Settled(engine), 1_000, "everything goes home");
        Assert.That(InHold(engine, engine.Catalog.Scrap!.Value), Is.EqualTo(820_000));
        ledger.Advance(1);
        Assert.That(Room(engine, FactoryA).Wait, Is.EqualTo(RoomWait.NoOrders));
    }

    /// <summary>An order held before any room called for it, then cancelled: nothing moves, and the order is gone from the rank.</summary>
    [Test]
    public void CancellingAHeldOrder_NobodyCalledFor_MovesNothing()
    {
        var engine = Shipped.StockedEngine();
        var order = Order(engine, Bulkhead, 2_000, AssembleBulkheads, FactoryA);
        Accept(engine, new HoldOrder(order.Id));
        var ledger = new MaterialLedger(engine);
        ledger.Advance(10);
        Assert.That(Room(engine, FactoryA).Wait, Is.EqualTo(RoomWait.OrdersHeld));

        Cancel(engine, ledger, order);

        Assert.That((order.State, engine.State.Orders.Ranked.Count), Is.EqualTo((OrderState.Cancelled, 0)));
        Assert.That(order.Jobs.Select(j => engine.State.Tasks.Task(j)!.IsFinished), Is.All.True);
        ledger.Advance(5);
        Assert.That((Settled(engine), Room(engine, FactoryA).Wait), Is.EqualTo((true, RoomWait.NoOrders)));
    }

    /// <summary>
    /// A hold and a release in the same tick: the hold cut the batch to the run in progress, and the
    /// release calls again at the next call. The order makes exactly what it was asked for, and the same
    /// as an order never held, losing nothing.
    /// </summary>
    [Test]
    public void ReleasingInTheTickOfTheHold_CallsAgain_AndFinishesTheWholeOrder()
    {
        var engine = Shipped.StockedEngine();
        Program(engine, FactoryA, Basic, 3);
        var order = Order(engine, Bulkhead, 4_000, AssembleBulkheads, FactoryA);
        var job = Job(engine, order, order.Jobs.Count - 1);
        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => job.RunActive, 2_000, "the first bulkhead run starts");
        var bulkheads = InHold(engine, Bulkhead);

        Accept(engine, new HoldOrder(order.Id));
        Accept(engine, new ReleaseOrder(order.Id));

        ledger.AdvanceUntil(() => order.IsFinished, 5_000, "the order finishes");
        Assert.That((order.State, job.CompletedRuns, InHold(engine, Bulkhead) - bulkheads), Is.EqualTo((OrderState.Complete, 4, 4_000L)));
        ledger.AdvanceUntil(() => Settled(engine), 500, "everything goes home");
    }

    /// <summary>
    /// An order cancelled mid-run and a new one for the same room placed in the same breath: the room
    /// puts down the scrap and sends home the old kits before it calls, and the new order finishes.
    /// </summary>
    [Test]
    public void ANewOrderInTheSameRoom_StraightAfterACancel_Finishes()
    {
        var engine = Shipped.StockedEngine();
        Program(engine, FactoryA, Basic, 3);
        var order = Order(engine, Bulkhead, 3_000, AssembleBulkheads, FactoryA);
        var job = Job(engine, order, order.Jobs.Count - 1);
        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => job.RunActive, 2_000, "the first bulkhead run starts");

        Cancel(engine, ledger, order);
        var again = Order(engine, Bulkhead, 2_000, AssembleBulkheads, FactoryA);

        ledger.AdvanceUntil(() => again.IsFinished, 5_000, "the new order finishes");
        Assert.That(again.State, Is.EqualTo(OrderState.Complete));
        ledger.AdvanceUntil(() => Settled(engine), 500, "everything goes home");
        Assert.That(InHold(engine, engine.Catalog.Scrap!.Value), Is.EqualTo(820_000), "the cancelled run's scrap reached storage");
    }

    /// <summary>
    /// A cancel while a factory's run is made and waits to be put down because the room is full: the run
    /// is finished goods, not scrap, so it stays, is put down once the room has made room, and goes home.
    /// A bot is the case that matters: it keeps its place in the hangar throughout, and its arrival there
    /// counts toward the cancelled order.
    /// </summary>
    [Test]
    public void ACancelWhileARunWaitsToBePutDown_KeepsTheRun_AndABotItsHangarPlace()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 1_000_000));
        var order = Order(engine, ExtractionBot, 1_000);
        var job = Job(engine, order);
        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => job.RunActive, 500, "the bot's run starts");

        // The room is filled by hand behind the run, so the bot cannot be put down when it is made.
        var buffer = engine.State.Vessel.Storages.Single(s => s.Id == FactoryABuffer);
        void Fill()
        {
            var room = engine.Room(FactoryABuffer, BasicMetals);
            var at = buffer.Stock.FindIndex(s => s.Item == BasicMetals);
            if (at < 0)
            {
                buffer.Stock.Add(new StoredItem(BasicMetals, room));
            }
            else
            {
                buffer.Stock[at] = buffer.Stock[at] with { Amount = buffer.Stock[at].Amount + room };
            }

            ledger.Rebase();
        }

        Fill();
        while (!job.RunAwaitingDeposit && job.RunActive)
        {
            ledger.Advance(1);
            Fill();
        }

        Assert.That(job.RunAwaitingDeposit, Is.True, "fixture: the bot is made and waits to be put down");
        Cancel(engine, ledger, order);

        Assert.That((job.IsFinished, job.RunAwaitingDeposit, Room(engine, FactoryA).PendingScrap), Is.EqualTo((false, true, 0L)),
            "a run waiting to be put down is not scrapped");
        Assert.That(engine.PlanOrder(new OrderRequest(new ItemAmount(ExtractionBot, 6_000))).Refusal, Is.EqualTo(OrderPlanner.NoHangarPlace),
            "the bot still waiting in the factory keeps its hangar place");

        ledger.AdvanceUntil(() => Settled(engine) && engine.Available(Hangar, ExtractionBot) == 1_000, 2_000, "the bot reaches the hangar");
        Assert.That((job.IsFinished, job.CompletedRuns, order.Delivered), Is.EqualTo((true, 1, 1_000L)));
        Assert.That(engine.PlanOrder(new OrderRequest(new ItemAmount(ExtractionBot, 5_000))).Refusal, Is.Null,
            "five places are left beside the bot that arrived");
    }

    // ------------------------------------------------------------------------------------------------
    // Random play's failing seeds. Each is a finding the measurements review reports
    // (docs/reviews/2026-12-16-room-programs-first-measurements.md), finished by a remedy a player has;
    // none was a kernel fault to fix. Each pins the remedy it needed, so a change of rule that makes
    // the remedy unnecessary shows here first. A whole session each, so they run with the slow suite.
    // Review fix round 1 changed what random play does (it ejects any good now and then, and keeps a
    // re-order's recipe and rooms), which moved seeds 72, 24 and 911 off their findings; each test is
    // pinned again on a seed of the final run that shows its finding, and names it.
    // ------------------------------------------------------------------------------------------------

    /// <summary>
    /// Finding 1, found on Stocked seed 72 (also seeds 6 and 59), pinned on seed 6 since fix round 1, which
    /// cancels and orders again twice for it: two rooms wait on each other. Factory Alpha's first
    /// job lacks Components that only a job behind Factory Gamma's first job makes, and Gamma's first job
    /// lacks Components that only a job behind Alpha's makes. Both read <c>MissingMaterial</c> with
    /// somebody making it, which by <c>SomebodyMakes</c>'s documented reading is true and by the vessel's
    /// play is not: nothing would ever move again. Only a cancel of a waiting room's first order, ordered
    /// again, finishes the session.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void Seed6_TwoRoomsWaitOnEachOther_UntilTheirFirstOrderIsCancelledAndOrderedAgain()
    {
        var result = RandomPlayer.Play(PlayedVessel.Stocked, 6);

        Assert.That(result.Fault, Is.Null, result.Fault);
        Assert.That(result.Remedies.GetValueOrDefault("cycle"), Is.GreaterThan(0), "the rooms waited on each other");
    }

    /// <summary>
    /// Finding 2, found on Stocked seed 24, pinned on seed 150 since fix round 1 (its finishing part ejects
    /// 20 t of Matter Mix once). On seed 24: Matter Mix filled the hold to 999 permille, the extractor could not put
    /// its 20 kg of hydrogen down, and Reactor Alpha's first job (a synthesis) waited 779 milli-units short
    /// of a kit, reading <c>MissingMaterial</c> with somebody making it, while every room behind it waited
    /// on the reactor. No room read <c>StorageFull</c>. Ejecting Matter Mix finishes it.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void Seed150_AFullHoldStopsTheExtractor_WhileTheReactorReadsSomebodyIsMakingIt_UntilMatterMixIsEjected()
    {
        var result = RandomPlayer.Play(PlayedVessel.Stocked, 150);

        Assert.That(result.Fault, Is.Null, result.Fault);
        Assert.That(result.Remedies.GetValueOrDefault("eject"), Is.GreaterThan(0), "Matter Mix was ejected");
    }

    /// <summary>
    /// Finding 3, Unfinished seed 1 (also Stocked seeds 2 and 4): seven Launch Pad units ordered on a vessel
    /// that cannot mine plan 2,095 syntheses, 210 t of hydrogen the extractor makes at a third of a
    /// kilogram a tick: some 630,000 ticks. Mined Matter Mix does not help: the 210 t of it the same order
    /// needs by separation is more than the hold takes, so a new plan of the whole order chooses hydrogen
    /// again. Ordering it again in parts each the hold can pay for finishes it.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void Unfinished1_AnOrderTooLargeForTheHoldsMatterMix_PlansOnHydrogen_UntilOrderedAgainInParts()
    {
        var result = RandomPlayer.Play(PlayedVessel.Unfinished, 1);

        Assert.That(result.Fault, Is.Null, result.Fault);
        Assert.That(result.Remedies.GetValueOrDefault("reorder in parts"), Is.GreaterThan(0), "an order was split");
    }

    // Finding 4 (Unfinished seeds 4, 35, 45 and 52: three units filled a preparing slot's buffer, so no
    // bulkhead could arrive) is resolved: the owner decided on 2026-12-17 that a slot is never sent a unit
    // it does not need, and DeliveryTests pins the refusal.

    /// <summary>
    /// Finding 5, every vessel (three Scrap orders dropped in Stocked seed 1 alone): an order for Scrap
    /// to storage is accepted with a bare shortage. Nothing makes Scrap but a cancel, so it waits until
    /// a cancel happens to scrap enough, or for ever, with every room reading <c>NoOrders</c>. The plan's
    /// shortage says what mined material would say, so a screen cannot tell "mine it" from "nothing makes
    /// it" by the plan alone.
    /// </summary>
    [Test]
    public void AnOrderForScrap_IsAccepted_AndWaitsForWhatNothingMakes()
    {
        var engine = Shipped.StockedEngine();
        var scrap = engine.Catalog.Scrap!.Value;
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(scrap, 5_000)));
        Assert.That((plan.Refusal, plan.Jobs.Count), Is.EqualTo(((string?)null, 0)));
        Assert.That(plan.Shortages, Is.EquivalentTo(new[] { new Shortage(scrap, 5_000) }));
        Accept(engine, new PlaceOrder(plan));
        var order = engine.State.Orders.All[^1];

        new MaterialLedger(engine).Advance(10_000);

        Assert.That(order.IsFinished, Is.False, "nothing makes Scrap");
        Assert.That(engine.State.Vessel.Facilities.Where(f => f.Built && (f.Id == ReactorA || f.Id == FactoryA)).Select(f => f.Wait),
            Is.All.EqualTo(RoomWait.NoOrders), "no room names the wait");
    }

    /// <summary>
    /// Finding 6, Unfinished seeds 102, 146, 185, 228, 256 and others of the 2,000: an order to a bare
    /// slot is accepted, because the slot's supply line will be laid when its space is prepared
    /// (<c>RequireDeliverable</c>), and then waits, with nothing reading the wait, until the player
    /// prepares the space, which is not among the remedies the brief names. Preparing it delivers the order.
    /// </summary>
    [Test]
    public void AnOrderToABareSlot_WaitsUnnamed_UntilItsSpaceIsPrepared()
    {
        var engine = SimulationEngine.NewGame(Shipped.Catalog, Shipped.Unfinished);
        var slot = engine.State.Vessel.Facilities.Single(f => f.Id == ReactorB);
        Assert.That(slot.Space.State, Is.EqualTo(SpaceState.Bare), "fixture: Reactor Beta's slot is bare");
        engine.State.Vessel.Storages.Single(s => s.Id == ResourceStorage).Stock.Add(new StoredItem(MatterReactorConstructionUnit, 1_000));
        var ledger = new MaterialLedger(engine);

        var order = PlaceTo(engine, MatterReactorConstructionUnit, 1_000, ReactorBBuffer);
        ledger.Advance(5_000);
        Assert.That((order.IsFinished, order.Delivered), Is.EqualTo((false, 0L)), "nothing is delivered to a bare slot");
        Assert.That(new[] { ReactorA, FactoryA }.Select(id => engine.State.Vessel.Facilities.Single(f => f.Id == id).Wait),
            Is.All.EqualTo(RoomWait.NoOrders), "no room names the wait");

        Accept(engine, new PrepareSpace(ReactorB));
        ledger.AdvanceUntil(() => order.IsFinished, 2_000, "the unit is delivered once the space is prepared");
        Assert.That(order.Delivered, Is.EqualTo(1_000));
    }

    // ------------------------------------------------------------------------------------------------
    // Kernel faults random play found and the kernel now fixes.
    // ------------------------------------------------------------------------------------------------

    /// <summary>
    /// Finding 8 (review fix round 2, ruling R19 point 4): a room said nobody is making what it lacks while
    /// it was on its way. A cancel left Factory Alpha's press run as 80 kg of Scrap waiting in the room,
    /// and a recycling that needs that Scrap read <c>MissingMaterial</c> with <c>SomebodyIsMakingIt</c>
    /// false the whole time the Scrap was put down and carried home, though it arrived without the player
    /// and the order then finished. Spec Decision 6 has the room say "whether help is coming"; goods
    /// already made and coming home are help. RoomTests pins the other cases (finding 8's fix).
    /// </summary>
    [Test]
    public void ARoomSaysSomebodyIsMakingIt_WhileWhatItLacksIsOnItsWayHome()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 80_000));
        var press = Order(engine, Component, 16_000, PressComponents, FactoryA);
        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => Job(engine, press).WorkDoneThisRun > 0, 2_000, "the press run starts");
        Accept(engine, new CancelOrder(press.Id));
        var factory = Room(engine, FactoryA);
        Assert.That(factory.PendingScrap, Is.EqualTo(80_000), "fixture: the run is Scrap waiting in the room");
        ledger.Rebase();

        var recycle = Order(engine, BasicMetals, 72_000, new SchematicId("recycle_scrap"));
        var reactor = Room(engine, Job(engine, recycle).ExecutorId);
        var scrap = engine.Catalog.Scrap!.Value;
        var (pending, onItsWay) = (0, 0);
        while (!recycle.IsFinished && engine.State.Clock.Tick < 5_000)
        {
            var wasPending = factory.PendingScrap > 0;
            var wasOnItsWay = Hauls(engine, HaulPurpose.Return).Any(h => h.Transfer.Item == scrap);
            ledger.Advance(1);
            if (reactor.Wait == RoomWait.MissingMaterial && reactor.Missing?.Item == scrap && (wasPending || wasOnItsWay))
            {
                pending += wasPending ? 1 : 0;
                onItsWay += wasOnItsWay ? 1 : 0;
                Assert.That(reactor.SomebodyIsMakingIt, Is.True, $"tick {engine.State.Clock.Tick}: the Scrap was coming");
            }
        }

        Assert.That(recycle.IsFinished, Is.True, "the recycling finishes once the Scrap is home");
        Assert.That((pending > 0, onItsWay > 0), Is.EqualTo((true, true)),
            "fixture: the reactor read the wait while the Scrap waited in the room and while it was on its way");
    }

    /// <summary>
    /// Unfinished seed 911: a room whose order's jobs are all done, with its last goods waiting to go home
    /// to a hold with no room for them, read <c>NoOrders</c>. The spec says rooms wait and say
    /// <c>STORAGE FULL</c> when storage fills, and the order cannot complete until the goods land, so the
    /// reading hid both the wait and its cause.
    /// </summary>
    [Test]
    public void ARoomWithNoJobLeft_WhoseGoodsCannotGoHome_SaysStorageIsFull()
    {
        var engine = Shipped.StockedEngine();
        var order = Place(engine, Module, 4_000);
        var job = Job(engine, order, order.Jobs.Count - 1);
        Assert.That((job.Produce.Schematic, job.ExecutorId), Is.EqualTo((AssembleModules, FactoryA)), "fixture: one module run in Factory Alpha");
        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => job.CompletedRuns == 1, 2_000, "the run finishes");

        var hold = engine.State.Vessel.Storages.Single(s => s.Id == ResourceStorage);
        var at = hold.Stock.FindIndex(s => s.Item == Module);
        var room = engine.Room(ResourceStorage, Module);
        if (at < 0)
        {
            hold.Stock.Add(new StoredItem(Module, room));
        }
        else
        {
            hold.Stock[at] = hold.Stock[at] with { Amount = hold.Stock[at].Amount + room };
        }

        ledger.Rebase();
        ledger.Advance(10);

        var factory = Room(engine, FactoryA);
        Assert.That((factory.Batch, engine.Room(ResourceStorage, Module), order.IsFinished), Is.EqualTo(((Batch?)null, 0L, false)),
            "fixture: the batch is let go, the hold has no room for a module, and the order waits for its module");
        Assert.That(engine.Available(FactoryABuffer, Module), Is.GreaterThan(0), "fixture: the module is still in the room");
        Assert.That(factory.Wait, Is.EqualTo(RoomWait.StorageFull));
    }

    /// <summary>
    /// Stocked seed 605 (Task 12, B): the same room, but the player ejects a little hydrogen before every
    /// tick, as random play's remedy did. Each eject opens room in storage before the call phase, so the
    /// room read its goods as able to go home and said <c>NoOrders</c>; the extractor's line, declared
    /// before the room's way home, then filled that room the same tick, and the goods never left. The
    /// reading the player sees is the one at the end of the tick, so it must say what the tick left:
    /// storage is full.
    /// </summary>
    [Test]
    public void Seed605_ARoomWithNoJobLeft_SaysStorageIsFull_WhenTheRoomStorageOpensIsTakenTheSameTick()
    {
        var engine = Shipped.StockedEngine();
        var order = Place(engine, Module, 4_000);
        var job = Job(engine, order, order.Jobs.Count - 1);
        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => job.CompletedRuns == 1, 2_000, "the run finishes");

        var hold = engine.State.Vessel.Storages.Single(s => s.Id == ResourceStorage);
        var at = hold.Stock.FindIndex(s => s.Item == Module);
        var room = engine.Room(ResourceStorage, Module);
        if (at < 0)
        {
            hold.Stock.Add(new StoredItem(Module, room));
        }
        else
        {
            hold.Stock[at] = hold.Stock[at] with { Amount = hold.Stock[at].Amount + room };
        }

        ledger.Rebase();
        ledger.Advance(10);
        var factory = Room(engine, FactoryA);
        Assert.That((factory.Batch, factory.Wait), Is.EqualTo(((Batch?)null, RoomWait.StorageFull)), "fixture: the 911 reading");

        for (var tick = 0; tick < 5; tick++)
        {
            Assert.That(engine.Execute(new EjectStock(Hydrogen, 400)), Is.TypeOf<CommandAccepted>());
            Assert.That(engine.Room(ResourceStorage, Module), Is.GreaterThan(0), "fixture: the eject opens room for some module");
            ledger.Rebase();
            ledger.Advance(1);

            Assert.That(engine.Room(ResourceStorage, Module), Is.Zero, "fixture: the extractor's hydrogen took that room");
            Assert.That(engine.Available(FactoryABuffer, Module), Is.GreaterThan(0), "fixture: the module is still in the room");
            Assert.That(factory.Wait, Is.EqualTo(RoomWait.StorageFull), $"tick {tick}");
        }
    }

    /// <summary>
    /// Finding 7, found on Unfinished seed 911 (which was also the room reading above): the hold filled with
    /// made goods (components, modules, frames, construction units) until no mined material and no room's
    /// goods could come in, and with the raw materials gone nothing could be ejected. Since the owner's
    /// decision of 2026-12-17 anything in storage can be. Pinned on seed 171 since fix round 1: its
    /// finishing part ejects a bulkhead and two dock units as well as raw materials, and every order
    /// finishes. The room's reading is checked on every tick and never says <c>NoOrders</c> while its
    /// goods cannot go home.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void Unfinished171_AHoldFullOfMadeGoods_IsEmptiedByEjectingThem_AndEveryOrderFinishes()
    {
        var result = RandomPlayer.Play(PlayedVessel.Unfinished, 171);

        Assert.That(result.Fault, Is.Null, result.Fault);
        Assert.That(result.Remedies.GetValueOrDefault("eject"), Is.GreaterThan(0), "storage was full and the player ejected");
    }

    private static Order PlaceTo(SimulationEngine engine, ItemId item, long quantity, StorageId to)
    {
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(item, quantity), to));
        Assert.That(plan.Refusal, Is.Null, $"fixture: {item} {quantity} to {to} is refused");
        Accept(engine, new PlaceOrder(plan));
        return engine.State.Orders.All[^1];
    }
}
