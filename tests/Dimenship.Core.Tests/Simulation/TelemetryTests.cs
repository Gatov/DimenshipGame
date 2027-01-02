using Dimenship.Core.Orders;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// Scheduling telemetry (plan M1): the utilization window a facility fills every tick, the three
/// lifecycle ticks a task carries, and the material tied up in unfinished work, which is projected
/// on the snapshot rather than stored. The facility measured is not a room: it works its standing
/// order (ruling R31), a run every time the last ends while ore lasts. A room's changeover and a job's
/// lifecycle ticks are <c>RoomTests</c>'.
/// </summary>
public class TelemetryTests
{
    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly ItemId Alloy = WorldBuilder.Alloy;
    private static readonly ItemId Chip = WorldBuilder.Chip;
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly SchematicId Smelt = new("smelt");
    private static readonly ExecutorId Reactor = new("reactor");

    private static WorldBuilder Smelter(long ore = 1_000, long runTicks = 1, long energy = 0) =>
        new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Item(Chip)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, ore))
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                energy: energy, inputs: new ItemAmount(Ore, 10))
            .Producer(Reactor, FacilityType.MatterReactor, Smelt, runTicks: runTicks, commandable: false);

    private static UtilizationReading Reading(SimulationEngine engine) =>
        engine.Snapshot.Executors.Single(e => e.Id == Reactor).Utilization;

    private static long Sum(UtilizationReading r) =>
        r.Working + r.Idle + r.WaitingForDelivery + r.MissingMaterial + r.StorageFull + r.Throttled + r.SwitchingOver + r.Held;

    [Test]
    public void AFacilityWorkingEveryTick_CountsEveryTickAsWorking()
    {
        var engine = Smelter().Engine();

        engine.Advance(25);

        var reading = Reading(engine);
        Assert.That(reading.Working, Is.EqualTo(25));
        Assert.That(reading.Measured, Is.EqualTo(25));
    }

    [Test]
    public void TheSnapshotsBars_AreTheRingsWorkedShares_OldestFirst()
    {
        // One run's worth of ore: a tick of work and then none, so the first bar is a tenth and the rest are floor.
        var engine = Smelter(ore: 10).Engine();

        engine.Advance(25);

        var executor = engine.Snapshot.Executors.Single(e => e.Id == Reactor);
        var bars = new[] { new WorkBar(100, 0), new WorkBar(0, 0), new WorkBar(0, 0) };
        Assert.That(executor.History.Bars, Is.EqualTo(bars));
        Assert.That(executor.History.Bars.Sum(b => b.Worked) / 100, Is.EqualTo(executor.Utilization.Working));
        Assert.That(executor.History, Is.EqualTo(new WorkHistory(bars)), "by its shares, or two snapshots of one world would differ");
    }

    [Test]
    public void AStarvedFacility_CountsMissingMaterial_NotIdle()
    {
        // One run's worth of ore. The standing order's second run has no ore, which is a shortage and
        // not an idle machine — the distinction the GDD's inspector line exists to make.
        var engine = Smelter(ore: 10).Engine();

        engine.Advance(5);

        var reading = Reading(engine);
        Assert.That(reading.Working, Is.EqualTo(1));
        Assert.That(reading.MissingMaterial, Is.EqualTo(4));
        Assert.That(reading.Idle, Is.EqualTo(0));
    }

    [Test]
    public void AFacilityWithNothingQueued_CountsIdle()
    {
        // Set up for no recipe, so it has no standing order.
        var engine = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 1_000))
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Producer(Reactor, FacilityType.MatterReactor, null, commandable: false)
            .Engine();

        engine.Advance(4);

        var reading = Reading(engine);
        Assert.That(reading.Working, Is.EqualTo(0));
        Assert.That(reading.Idle, Is.EqualTo(4));
    }

    [Test]
    public void AFullBuffer_CountsStorageFull()
    {
        // Room for one alloy and not a second (the ore takes a sliver of the shared volume), so the
        // second run is refused for want of somewhere to put it.
        var engine = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy, holdCapacity: 2)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 1_000))
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Producer(Reactor, FacilityType.MatterReactor, Smelt, commandable: false)
            .Engine();

        engine.Advance(5);

        var reading = Reading(engine);
        Assert.That(reading.Working, Is.EqualTo(1));
        Assert.That(reading.StorageFull, Is.EqualTo(4));
    }

    [Test]
    public void ARefusedEnergyCharge_CountsThrottled()
    {
        var engine = Smelter(energy: 1_000).Energy(10).Engine();

        engine.Advance(3);

        Assert.That(Reading(engine).Throttled, Is.EqualTo(3));
    }

    [Test]
    public void ARoomWhoseOrderIsHeld_CountsHeld_NotMissingMaterial()
    {
        // A room whose only order the player holds is neither short of input nor idle. Folding it
        // into either would name the wrong cause, and a percentage without the right cause is the
        // thing the GDD says is not enough.
        var buffer = new StorageId("reactor_buffer");
        var engine = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 1_000))
            .Storage(buffer)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Producer(Reactor, FacilityType.MatterReactor, null, storage: buffer)
            .Transport(new ExecutorId("feed"), Hold, buffer, 1_000)
            .Transport(new ExecutorId("home"), buffer, Hold, 1_000)
            .Engine();
        var order = engine.PlaceOrder(engine.PlanOrder(new OrderRequest(new ItemAmount(Alloy, 1))));
        Assert.That(engine.Execute(new HoldOrder(order.Id)), Is.InstanceOf<CommandAccepted>());

        engine.Advance(6);

        var reading = Reading(engine);
        Assert.That(reading.Held, Is.EqualTo(6));
        Assert.That(reading.MissingMaterial, Is.EqualTo(0));
    }

    [Test]
    public void ARoomsJob_CarriesItsPlacedStartedAndFinishedTicks()
    {
        // The three lifecycle ticks, on a job: placed is the tick the order was placed, started the
        // tick its first run began, finished the tick of its JobFinished. Moved onto a room from work
        // queued on a facility mid-game, which nothing in play does any more (ruling R31).
        var buffer = new StorageId("reactor_buffer");
        var engine = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 1_000))
            .Storage(buffer)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Producer(Reactor, FacilityType.MatterReactor, Smelt, storage: buffer)
            .Transport(new ExecutorId("feed"), Hold, buffer, 1_000)
            .Transport(new ExecutorId("home"), buffer, Hold, 1_000)
            .Engine();
        engine.Advance(3);
        var order = engine.PlaceOrder(engine.PlanOrder(new OrderRequest(new ItemAmount(Alloy, 2))));
        for (var i = 0; i < 100 && !order.IsFinished; i++)
        {
            engine.Advance(1);
        }

        var job = engine.State.Tasks.Task(order.Jobs.Single())!;
        var started = engine.State.Journal.Events.Single(e => e.Code == EventCode.JobStarted);
        var finished = engine.State.Journal.Events.Single(e => e.Code == EventCode.JobFinished);
        // Pinned exactly, as the test it replaced pinned them (fix round 2, item 4): placed on tick 3;
        // both kits called on tick 4 and carried over the one-tick feed, landing on tick 5, where the
        // first run is made in one tick and the second on tick 6.
        Assert.That(
            (job.EnqueuedAtTick, job.FirstStartedAtTick, job.CompletedAtTick),
            Is.EqualTo(((long?)3, (long?)5, (long?)6)));
        Assert.That((started.Tick, finished.Tick), Is.EqualTo((5L, 6L)), "the job's events carry the same ticks");
    }

    [Test]
    public void AnUnbuiltFacility_MeasuresNothing()
    {
        var engine = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 1_000))
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Producer(Reactor, FacilityType.MatterReactor, null, builtAtStart: false)
            .Engine();

        engine.Advance(10);

        Assert.That(Reading(engine).Measured, Is.EqualTo(0));
    }

    [Test]
    public void TheCategories_SumToMeasured_AfterTheRingHasWrapped()
    {
        // Working, then starved, across more ticks than the window is wide, so buckets have been
        // recycled. Measured is the divisor, and it is only honest if it is the sum.
        var engine = Smelter(ore: 1_000, runTicks: 3).Engine();

        engine.Advance(UtilizationWindow.DefaultWindowTicks + 137);

        var reading = Reading(engine);
        Assert.That(Sum(reading), Is.EqualTo(reading.Measured));
        Assert.That(reading.Measured, Is.LessThanOrEqualTo(UtilizationWindow.DefaultWindowTicks));
        Assert.That(
            reading.Measured,
            Is.GreaterThan(UtilizationWindow.DefaultWindowTicks - UtilizationWindow.DefaultBucketTicks),
            "a wrapped ring is short of the window by at most the bucket it is filling");
        Assert.That(reading.Working, Is.GreaterThan(0));
        Assert.That(reading.MissingMaterial, Is.GreaterThan(0));
    }

    [Test]
    public void TheWindow_ForgetsWhatFellOutOfIt()
    {
        // 300 ticks of work and then no ore for far longer than the window: the window must read the
        // shortage that holds now, not remember the work.
        var engine = Smelter(ore: 3_000).Engine();

        engine.Advance(300 + UtilizationWindow.DefaultWindowTicks + UtilizationWindow.DefaultBucketTicks);

        var reading = Reading(engine);
        Assert.That(reading.Working, Is.EqualTo(0));
        Assert.That(reading.MissingMaterial, Is.EqualTo(reading.Measured));
    }

    [Test]
    public void EveryStatusAndReason_MapsToExactlyOneCategory()
    {
        // The engine never sets a blocked status without a reason, but every reason it could set
        // has to land somewhere: an unmapped one would throw mid-tick.
        foreach (var reason in Enum.GetValues<PostponeReason>())
        {
            Assert.DoesNotThrow(() =>
                UtilizationWindow.CategoryOf(ExecutorStatus.AllQueuedTasksBlocked, reason));
        }

        Assert.That(
            UtilizationWindow.CategoryOf(ExecutorStatus.AllQueuedTasksBlocked, PostponeReason.SafetyLock),
            Is.EqualTo(UtilizationCategory.Held));
        Assert.That(
            UtilizationWindow.CategoryOf(ExecutorStatus.AllQueuedTasksBlocked, PostponeReason.DestinationFull),
            Is.EqualTo(UtilizationCategory.StorageFull));
    }

    [Test]
    public void AFirstStart_IsNotMovedByALaterRun()
    {
        var engine = Smelter().Engine();

        engine.Advance(2);

        var task = engine.State.Tasks.All.Single();
        Assert.That(task.EnqueuedAtTick, Is.EqualTo(0), "a standing order is seeded before the first tick");
        Assert.That(task.FirstStartedAtTick, Is.EqualTo(1));
        Assert.That(task.CompletedAtTick, Is.Null, "a standing order never finishes");
    }

    [Test]
    public void ATransfer_StartsAtPickup_AndCompletesAtDelivery()
    {
        var buffer = new StorageId("buffer");
        var line = new ExecutorId("line");
        var engine = new WorldBuilder()
            .Item(Ore)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100))
            .Storage(buffer)
            .Transport(line, Hold, buffer, throughputPerTick: 10, lengthTicks: 4)
            .Transfer(Ore, 10, Hold, buffer, line)
            .Engine();

        engine.Advance(10);

        var task = engine.State.Tasks.All.Single();
        var completed = engine.Snapshot.RecentEvents.Single(e => e.Code == EventCode.TransferCompleted);
        Assert.That(task.EnqueuedAtTick, Is.EqualTo(0));
        Assert.That(task.FirstStartedAtTick, Is.EqualTo(1));
        Assert.That(task.CompletedAtTick, Is.EqualTo(completed.Tick));
        Assert.That(task.CompletedAtTick, Is.GreaterThan(task.FirstStartedAtTick!.Value), "a belt takes time");
    }

    [Test]
    public void InputsHeldByARun_AreMaterialInProcess_UntilItDeposits()
    {
        var engine = Smelter(runTicks: 3).Engine();

        engine.Advance(1);
        Assert.That(InProcess(engine, Ore).InRuns, Is.EqualTo(10), "consumed at run start, not yet output");

        // The run deposits at the end of its third tick; the next starts the tick after.
        engine.Advance(2);
        Assert.That(InProcess(engine, Ore).InRuns, Is.EqualTo(0), "the run deposited");
    }

    [Test]
    public void CargoOnABelt_IsMaterialInProcess()
    {
        var buffer = new StorageId("buffer");
        var line = new ExecutorId("line");
        var engine = new WorldBuilder()
            .Item(Ore)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100))
            .Storage(buffer)
            .Transport(line, Hold, buffer, throughputPerTick: 10, lengthTicks: 4)
            .Transfer(Ore, 30, Hold, buffer, line)
            .Engine();

        engine.Advance(2);

        Assert.That(
            InProcess(engine, Ore).OnBelts,
            Is.EqualTo(engine.Snapshot.Transports.Single().Cargo.Single().Amount));
        Assert.That(InProcess(engine, Ore).OnBelts, Is.EqualTo(20));
    }

    [Test]
    public void MaterialInProcess_ListsEveryItem_InCatalogOrder()
    {
        var engine = Smelter().Engine();

        Assert.That(
            engine.Snapshot.InProcess.Select(i => i.Id),
            Is.EqualTo(new[] { Ore, Alloy, Chip }));
    }

    private static ItemInProcess InProcess(SimulationEngine engine, ItemId item) =>
        engine.Snapshot.InProcess.Single(i => i.Id == item);
}
