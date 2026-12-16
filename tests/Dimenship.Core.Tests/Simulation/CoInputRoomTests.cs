using Dimenship.Core.Content;
using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// Room for a run's output in a facility's own buffer, on the shipped vessel
/// (<c>docs/superpowers/specs/2026-12-16-co-input-room-design.md</c>). The kernel's room rule is
/// pinned on made-up items in <see cref="StorageMathTests"/>; these say what it does to the real
/// chain.
/// </summary>
public class CoInputRoomTests
{
    [Test]
    public void AssembleFrames_StartsInAFactoryBufferFilledWithModulesToItsAdmissionEdge()
    {
        // Fifty modules and the twenty-five frames they become take the same volume. A buffer of
        // modules is filled as far as a feed may fill it: to everything but the floor of one run's
        // frames (a facility's configured schematic keeps no floor of its own). No feed
        // could then bring one more module, the run is admitted, and its frames land inside
        // their own floor. Before the floors (co-input spec Decisions 2 and 3) this test filled
        // the buffer to the brim with modules, which a booked feed no longer can: a buffer full
        // of input has no room for its run's output floor, so its run is never admitted.
        var state = Shipped.State();
        var buffer = state.Vessel.Storages.Single(s => s.Id == DefaultVessel.FactoryABuffer);
        buffer.Stock.Clear();
        buffer.Stock.Add(new StoredItem(DefaultVessel.Module, 2_950));
        var engine = new SimulationEngine(Shipped.Catalog, state);
        Assert.That(engine.FillPermille(DefaultVessel.FactoryABuffer), Is.EqualTo(983), "fixture: full to the frames' floor");

        var queued = (CommandAccepted)engine.Execute(new QueueTask(
            new TaskScript(Array.Empty<Condition>(), new Produce(DefaultVessel.AssembleFrames, 1)),
            DefaultVessel.FactoryA));
        Assert.That(engine.RoomForDelivery(DefaultVessel.FactoryABuffer, DefaultVessel.Module), Is.Zero,
            "fixture: once the frames are queued, no feed could bring one more module");
        var task = state.Tasks.Task(queued.Tasks.Single())!;
        var switchOver = Shipped.Catalog.Facility(new FacilityArchetypeId("factory"))!.SwitchOverTicks;

        for (var tick = 0; tick <= switchOver + 2 && task.FirstStartedAtTick is null; tick++)
        {
            engine.Advance(1);
            Assert.That(engine.FillPermille(DefaultVessel.FactoryABuffer), Is.LessThanOrEqualTo(1_000));
        }

        Assert.That(task.FirstStartedAtTick, Is.Not.Null, "the run never started at the admission edge");

        // And it finishes: a run that starts has to be able to put its output down, and the buffer
        // is never over full by even one rounding unit, which a permille reading cannot see.
        // Fits of nothing asks exactly that: the occupancy is within FullVolume.
        var world = Collaborators.Over(Shipped.Catalog, state);
        for (var tick = 0; tick < 100 && !task.IsFinished; tick++)
        {
            engine.Advance(1);
            Assert.That(task.RunAwaitingDeposit, Is.False, "the run consumed its inputs and could not deposit");
            Assert.That(
                world.Storage.Fits(DefaultVessel.FactoryABuffer, Array.Empty<ItemAmount>()), Is.True,
                "the buffer is over full");
        }

        Assert.That(task.IsFinished, Is.True, "the run never completed");
        Assert.That(engine.Available(DefaultVessel.FactoryABuffer, DefaultVessel.RobotFrame), Is.EqualTo(25));
    }

    [Test]
    public void ABoundaryRun_StartsAndCompletes_AtExactlyTheAdmissionEdge()
    {
        // The buffer holds ore up to the queued run's output floor, one thing that is a third of the
        // buffer's volume rounded, so the one sum every room rule reads is exactly full: the run
        // is admitted, starts, and its output lands inside its own floor. The deposit asks the
        // occupancy exactly (Fits counting cargo aboard); asking the output's room the old way, a
        // ceiling of its volume against the floor of what is free, said no once, and a run that
        // had spent its inputs sat awaiting deposit for good. Before the floors this test filled
        // the buffer to the brim with ore, which leaves no room for the output's floor.
        var ore = new ItemId("m");
        var thing = new ItemId("x");
        var run = new SchematicId("m_to_x");
        var smelter = new ExecutorId("smelter");
        var buffer = new StorageId("smelter_buffer");
        var engine = new WorldBuilder()
            .Energy(100_000)
            .Item(ore, holdCapacity: 1_000_000_000)
            .Item(thing, holdCapacity: 3)
            .Storage(WorldBuilder.Hold)
            .Storage(buffer, StorageArchetype.FullHold, new ItemAmount(ore, 666_666_667))
            .Schematic(run, new ItemAmount(thing, 1), FacilityType.MatterReactor, inputs: new ItemAmount(ore, 333_333_333))
            .Producer(smelter, FacilityType.MatterReactor, run, storage: buffer)
            .Engine();

        var queued = (CommandAccepted)engine.Execute(new QueueTask(
            new TaskScript(Array.Empty<Condition>(), new Produce(run, 1)), smelter));
        Assert.That(engine.RoomForDelivery(buffer, ore), Is.Zero, "fixture: the sum is exactly full");
        var task = engine.State.Tasks.Task(queued.Tasks.Single())!;

        for (var tick = 0; tick < 20 && !task.IsFinished; tick++)
        {
            engine.Advance(1);
            Assert.That(task.RunAwaitingDeposit, Is.False, "the run consumed its inputs and could not deposit");
        }

        Assert.That(task.IsFinished, Is.True, "the run never completed");
        Assert.That(engine.Available(buffer, thing), Is.EqualTo(1));
    }

    private static readonly ItemId Bulkhead = new("bulkhead");

    /// <summary>
    /// One order alone on Free play completes, and every room rule holds on every tick of it (spec,
    /// "How we know it works"). Before lines booked room, one input of a two-input run filled
    /// Factory Alpha's buffer while its co-input waited behind it on a frozen belt, and every order
    /// here from 3.8 bulkheads up, and both module orders, waited for good
    /// (<c>docs/reviews/2026-12-16-co-input-deadlock.md</c>). The bound is twice the prototype's
    /// count (the 4-bulkhead bound for 3.75 and 3.8, which the prototype did not measure), so a
    /// slide back to trickle-feeding fails here as well as a deadlock does.
    /// </summary>
    [Category("Slow")]
    [TestCase("bulkhead", 3_750, 4_348)]
    [TestCase("bulkhead", 3_800, 4_348)]
    [TestCase("bulkhead", 4_000, 4_348)]
    [TestCase("bulkhead", 6_000, 6_748)]
    [TestCase("bulkhead", 10_000, 11_068)]
    [TestCase("module", 2_500, 2_110)]
    [TestCase("module", 10_000, 6_818)]
    [TestCase("robot_frame", 5_000, 12_338)]
    public void OneOrderAlone_Completes_WithinTwiceThePrototype_AndKeepsEveryRoomRule(string item, long quantity, long bound)
    {
        var engine = Shipped.Engine();
        var plan = Order(engine, new ItemAmount(new ItemId(item), quantity));
        var watch = new RoomWatch(engine);
        var broken = new List<string>();

        while (engine.State.Clock.Tick < bound && plan.State != PlanState.Complete && broken.Count < 20)
        {
            engine.Advance(1);
            broken.AddRange(watch.AfterTick());
        }

        TestContext.Out.WriteLine($"{quantity} {item}: {plan.State} at tick {engine.State.Clock.Tick}");
        Assert.That(broken, Is.Empty, "a room rule broke");
        Assert.That(plan.State, Is.EqualTo(PlanState.Complete), $"not complete by tick {bound}");
    }

    /// <summary>
    /// Review Focus 1: a plan held with its kit half delivered stays in the admitted prefix, so the
    /// room its kit was given stays its own beside a second plan working the same buffer, and on its
    /// release both plans finish. Dropping a held plan from the prefix and re-admitting it on release
    /// is what could strand a half-delivered kit behind a later plan's floors.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void AHeldPlansHalfKit_KeepsItsRoom_AndBothPlansComplete()
    {
        var engine = Shipped.Engine();
        var bulkheads = Order(engine, new ItemAmount(Bulkhead, 4_000));
        var modules = Order(engine, new ItemAmount(DefaultVessel.Module, 2_500));
        var watch = new RoomWatch(engine);
        var broken = new List<string>();

        var componentsIn = bulkheads.SpawnedTasks
            .Select(id => engine.State.Tasks.Task(id)!)
            .Single(t => t.Script.Action is Transfer { Item: var i, To: var to }
                && i == DefaultVessel.Component && to == DefaultVessel.FactoryABuffer);

        while (componentsIn.MovedQuantity == 0 && engine.State.Clock.Tick < 20_000 && broken.Count < 20)
        {
            engine.Advance(1);
            broken.AddRange(watch.AfterTick());
        }

        Assert.That(componentsIn.MovedQuantity, Is.GreaterThan(0), "fixture: the bulkheads' first Component landed");
        Assert.That(engine.Execute(new HoldPlan(bulkheads.Id)), Is.InstanceOf<CommandAccepted>());
        var heldAt = engine.State.Clock.Tick;

        while (engine.State.Clock.Tick < heldAt + 500 && broken.Count < 20)
        {
            engine.Advance(1);
            broken.AddRange(watch.AfterTick());
        }

        Assert.That(engine.Execute(new ReleasePlan(bulkheads.Id)), Is.InstanceOf<CommandAccepted>());

        while ((bulkheads.State != PlanState.Complete || modules.State != PlanState.Complete)
            && engine.State.Clock.Tick < 20_000 && broken.Count < 20)
        {
            engine.Advance(1);
            broken.AddRange(watch.AfterTick());
        }

        TestContext.Out.WriteLine(
            $"held at {heldAt}; bulkheads {bulkheads.State}, modules {modules.State} at tick {engine.State.Clock.Tick}");
        Assert.That(broken, Is.Empty, "a room rule broke");
        Assert.That(bulkheads.State, Is.EqualTo(PlanState.Complete));
        Assert.That(modules.State, Is.EqualTo(PlanState.Complete));
    }

    /// <summary>
    /// Review Focus 2: stock a cancel strands in Factory Alpha's buffer, which nothing queued there
    /// consumes, leaves a later order waiting at its source, where its transfer row reads
    /// <see cref="PostponeReason.DestinationFull"/>, and never on a frozen belt. The kernel never
    /// evicts the stranded stock (GDD §5.10 forbids diverting it), so this asserts only that the
    /// wait is visible and honest, not that the order completes (spec, "The precondition the kernel
    /// cannot supply"), and that every room rule holds on every tick of it. Since a plan stops making
    /// what free stock covers (fix round 1), the modules spend the stranded Component and finish; the
    /// hardened blanks, which nothing queued takes, stay.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void StockStrandedByACancel_LeavesTheNextOrderWaitingAtItsSource_NeverOnAFrozenBelt()
    {
        var engine = Shipped.Engine();
        var bulkheads = Order(engine, new ItemAmount(Bulkhead, 4_000));
        engine.Advance(1_000);
        Assert.That(engine.Execute(new CancelPlan(bulkheads.Id)), Is.InstanceOf<CommandAccepted>());

        var modules = Order(engine, new ItemAmount(DefaultVessel.Module, 2_500));
        var watch = new RoomWatch(engine);
        var broken = new List<string>(watch.AfterTick());
        for (var tick = 0; tick < 2_000 && broken.Count < 20; tick++)
        {
            Assert.DoesNotThrow(() => engine.Advance(1));
            broken.AddRange(watch.AfterTick());
        }

        TestContext.Out.WriteLine($"modules {modules.State} at tick {engine.State.Clock.Tick}");
        Assert.That(broken, Is.Empty, "a room rule broke, or a line froze");
        if (modules.State != PlanState.Complete)
        {
            var waiting = modules.SpawnedTasks
                .Select(id => engine.State.Tasks.Task(id))
                .Where(t => t is { IsFinished: false, Script.Action: Transfer { From: var from } }
                    && from == DefaultVessel.ResourceStorage)
                .ToList();
            Assert.That(waiting.Select(t => t!.LastReason), Has.Some.EqualTo(PostponeReason.DestinationFull),
                "the order waits at its source, saying the buffer is full");
        }
    }

    /// <summary>
    /// The Task 4 review's sequence, as the shell's Cancel reaches it: bulkheads, modules and a frame
    /// ordered together, the bulkheads cancelled with their kit in Factory Alpha's buffer, and a
    /// second bulkhead order behind. The cancel frees 1,970 Component there; the modules' and the
    /// frame's runs spend it, so each plan's own pressing is cover it no longer needs. Before a plan
    /// stopped making what it was covered for, its surplus pressing came home as free stock while its
    /// press's output floor still counted it, the admitted prefix lost the frame's tasks, and the frame
    /// waited for good at a buffer 98% full.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void ACancelledOrdersKit_IsSpentByTheOrdersBesideIt_WhichStopMakingWhatItCovers_AndComplete()
    {
        var engine = Shipped.Engine();
        var bulkheads = Order(engine, new ItemAmount(Bulkhead, 4_000));
        var modules = Order(engine, new ItemAmount(DefaultVessel.Module, 2_500));
        var frame = Order(engine, new ItemAmount(DefaultVessel.RobotFrame, 1_000));
        engine.Advance(2_100);
        Assert.That(engine.Execute(new CancelPlan(bulkheads.Id)), Is.InstanceOf<CommandAccepted>());
        var reorder = Order(engine, new ItemAmount(Bulkhead, 4_000));
        Assert.That(reorder.SpawnedTasks, Is.Not.Empty, "fixture: the reorder has work beyond the hold's bulkheads");

        var broken = Watch(engine, 22_100, modules, frame, reorder);

        Assert.That(broken, Is.Empty, "a room rule broke");
        Assert.That(new[] { modules.State, frame.State, reorder.State }, Is.All.EqualTo(PlanState.Complete));
    }

    /// <summary>
    /// The fix round 2 review's amend (repro A): modules and a frame ordered together, the modules
    /// amended down at tick 600, and the frame cancelled a little later. An amend replans against the
    /// hold and nets nothing the plan already holds in Factory Alpha's buffer, so the plan's holding
    /// there plus its new work passed its need by up to that holding. Its runs drew their own
    /// holding, so no free stock was ever drawn and nothing cut the surplus: with a gap of 400 the
    /// prefix lost the amended press, and with 200 its last legs waited for good to carry Component
    /// and technical materials into a full buffer where it needed none.
    /// </summary>
    [Category("Slow")]
    [TestCase(200)]
    [TestCase(400)]
    public void AnAmendDown_SettlesWhatItsBufferHoldingCovers_AndTheAmendedOrderCompletes(int gap)
    {
        var engine = Shipped.Engine();
        var modules = Order(engine, new ItemAmount(DefaultVessel.Module, 2_500));
        var frame = Order(engine, new ItemAmount(DefaultVessel.RobotFrame, 1_000));
        engine.Advance(600);
        Assert.That(engine.Execute(new AmendPlan(modules.Id, 1_500)), Is.InstanceOf<CommandAccepted>());
        engine.Advance(gap);
        Assert.That(engine.Execute(new CancelPlan(frame.Id)), Is.InstanceOf<CommandAccepted>());

        var broken = Watch(engine, 16_000, modules);

        Assert.That(broken, Is.Empty, "a room rule broke");
        Assert.That(modules.State, Is.EqualTo(PlanState.Complete));
    }

    /// <summary>
    /// Repro B of the same review: the cancel sequence above, then the modules amended down at tick
    /// 2,300 and the frame cancelled at 2,700.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void TheCancelSequence_ThenAnAmendAndASecondCancel_StillCompletes()
    {
        var engine = Shipped.Engine();
        var bulkheads = Order(engine, new ItemAmount(Bulkhead, 4_000));
        var modules = Order(engine, new ItemAmount(DefaultVessel.Module, 2_500));
        var frame = Order(engine, new ItemAmount(DefaultVessel.RobotFrame, 1_000));
        engine.Advance(2_100);
        Assert.That(engine.Execute(new CancelPlan(bulkheads.Id)), Is.InstanceOf<CommandAccepted>());
        engine.Advance(200);
        Assert.That(engine.Execute(new AmendPlan(modules.Id, 1_500)), Is.InstanceOf<CommandAccepted>());
        engine.Advance(400);
        Assert.That(engine.Execute(new CancelPlan(frame.Id)), Is.InstanceOf<CommandAccepted>());

        var broken = Watch(engine, 30_000, modules);

        Assert.That(broken, Is.Empty, "a room rule broke");
        Assert.That(modules.State, Is.EqualTo(PlanState.Complete));
    }

    /// <summary>
    /// The spec's Goal case, found in fix round 2 and older than this change: one order alone, beside
    /// free stock a cancelled order left in Factory Alpha's buffer that its own runs take. Its kit
    /// floor was counted on top of the free stock it would draw, so its run and its feeds waited
    /// <see cref="PostponeReason.DestinationFull"/> for good with every room rule holding. Free stock
    /// that queued work there takes is now claimed for the earliest plan in the queue that takes it,
    /// and that plan's own making of it is cut, as any cover is.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void AnOrderAlone_BesideFreeStockItsRunsTake_ClaimsIt_AndCompletes()
    {
        var engine = Shipped.Engine();
        var first = Order(engine, new ItemAmount(DefaultVessel.Module, 5_000));
        engine.Advance(1_200);
        Assert.That(engine.Execute(new CancelPlan(first.Id)), Is.InstanceOf<CommandAccepted>());
        var modules = Order(engine, new ItemAmount(DefaultVessel.Module, 1_500));
        Assert.That(modules.SpawnedTasks, Is.Not.Empty, "fixture: the order has work");

        var broken = Watch(engine, 20_000, modules);

        Assert.That(broken, Is.Empty, "a room rule broke");
        Assert.That(modules.State, Is.EqualTo(PlanState.Complete));
    }

    /// <summary>
    /// Steps one tick at a time until every plan named is no longer active or the horizon is reached,
    /// checking every room rule on every tick, and returns what broke (at most twenty).
    /// </summary>
    private static List<string> Watch(SimulationEngine engine, long horizon, params CommittedPlan[] plans)
    {
        var watch = new RoomWatch(engine);
        var broken = new List<string>(watch.AfterTick());
        while (plans.Any(p => p.State == PlanState.Active) && engine.State.Clock.Tick < horizon && broken.Count < 20)
        {
            engine.Advance(1);
            broken.AddRange(watch.AfterTick());
        }

        TestContext.Out.WriteLine(
            $"{string.Join(", ", plans.Select(p => $"p{p.Id} {p.Goal.Item} {p.State}"))} at tick {engine.State.Clock.Tick}");
        return broken;
    }

    /// <summary>
    /// Cover a line loads, two buffers upstream: a bulkhead order cancelled mid-chain leaves its
    /// blanks free in Reactor Alpha's buffer and its hardened blanks free in Factory Alpha's, and the
    /// same order placed again spends them. Its hardening leg loads free hardened blanks at the
    /// reactor, and its hardening runs start on free plate blanks there, so its own hardening and
    /// forming are cut, through the workpiece legs between the two buffers, and it finishes having
    /// made fewer blanks than it planned. Every room rule holds on every tick.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void AReorder_SpendsTheBlanksACancelLeftInBothBuffers_AndMakesFewerOfItsOwn()
    {
        var engine = Shipped.Engine();
        var first = Order(engine, new ItemAmount(Bulkhead, 4_000));
        engine.Advance(1_000);
        Assert.That(engine.Available(DefaultVessel.ReactorABuffer, new ItemId("hardened_blank")), Is.GreaterThan(0),
            "fixture: the cancel leaves hardened blanks at the reactor");
        Assert.That(engine.Execute(new CancelPlan(first.Id)), Is.InstanceOf<CommandAccepted>());

        var again = Order(engine, new ItemAmount(Bulkhead, 4_000));
        var hardening = again.SpawnedTasks.Select(id => engine.State.Tasks.Task(id)!)
            .Single(t => t.Script.Action is Produce { Schematic: var s } && s.Value == "harden_blanks");
        var planned = hardening.Produce.Runs;

        var watch = new RoomWatch(engine);
        var broken = new List<string>(watch.AfterTick());
        while (again.State != PlanState.Complete && engine.State.Clock.Tick < 20_000 && broken.Count < 20)
        {
            engine.Advance(1);
            broken.AddRange(watch.AfterTick());
        }

        TestContext.Out.WriteLine(
            $"again {again.State} at tick {engine.State.Clock.Tick}; hardening ran {hardening.CompletedRuns} of {planned} planned");
        Assert.That(broken, Is.Empty, "a room rule broke");
        Assert.That(again.State, Is.EqualTo(PlanState.Complete));
        Assert.That(hardening.CompletedRuns, Is.LessThan(planned), "the hardening the free blanks covered was cut");
    }

    /// <summary>
    /// Review Focus 4: a save taken in the middle of a large order, with cargo aboard and its kits
    /// booked, loads and continues byte for byte as if it had never been saved. Admission, booking
    /// and shares are all derived from stock, belts and queues and nothing new is saved (spec
    /// Decision 5), so a rule that kept something of its own in the engine diverges here.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void SavingMidOrder_ContinuesIdentically()
    {
        var catalog = Shipped.Catalog;
        var interrupted = Shipped.Engine();
        Order(interrupted, new ItemAmount(Bulkhead, 4_000));
        interrupted.Advance(1_000);

        Assert.That(interrupted.State.Vessel.Transports.Any(l => l.CargoQuantity > 0), Is.True,
            "fixture: cargo is aboard at the save");
        var admitted = Collaborators.Over(catalog, interrupted.State).Budget.Admit(DefaultVessel.FactoryABuffer);
        TestContext.Out.WriteLine($"admitted at the save: {admitted.Tasks.Count} task(s)");

        var loaded = WorldSave.Read(WorldSave.Write(catalog, interrupted.State), catalog, new[] { Shipped.DefaultVessel });
        Assert.That(loaded.Errors, Is.Empty);
        var resumed = new SimulationEngine(catalog, loaded.State!);
        resumed.Advance(1_500);

        var straight = Shipped.Engine();
        Order(straight, new ItemAmount(Bulkhead, 4_000));
        straight.Advance(2_500);

        Assert.That(WorldSave.Write(catalog, resumed.State), Is.EqualTo(WorldSave.Write(catalog, straight.State)));
    }

    /// <summary>One order committed as the composer commits it: drafted, approved, then <see cref="CommitPlan"/>.</summary>
    private static CommittedPlan Order(SimulationEngine engine, ItemAmount goal)
    {
        var approval = PlanDraftEditor.Approve(PlanDraftEditor.Create(goal, engine), engine);
        Assert.That(approval, Is.InstanceOf<PlanApprovalCommitted>(), $"fixture: {goal} is approved");
        var accepted = (CommandAccepted)engine.Execute(new CommitPlan(((PlanApprovalCommitted)approval).Plan));
        return engine.State.Plans.Plans.Single(p => p.Id == accepted.Plan);
    }
}
