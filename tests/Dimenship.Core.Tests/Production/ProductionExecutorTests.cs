using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Production;

/// <summary>
/// A facility that is not a room (<c>commandable: false</c>) holds at most its one standing order: one
/// task of its configured recipe, with no run count, never finished, and never a changeover (ruling R31,
/// Task 12 fix round 1). These are the mechanics of a run that it shares with a room's: effort and run
/// length, inputs taken at the start and output put down at the end, room checked first, a finished run
/// held until it fits, and one postponement written per cause. Choosing among queued tasks and a
/// changeover between them went with the old executor; a room's changeover is <c>RoomTests</c>'.
/// </summary>
public class ProductionExecutorTests
{
    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly ItemId Alloy = WorldBuilder.Alloy;
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly SchematicId Smelt = new("smelt");
    private static readonly ExecutorId Reactor = new("reactor");

    /// <summary>A refinery turning 10 ore into 1 alloy on its standing order, with as much ore as the test needs.</summary>
    private static WorldBuilder Smelter(long ore = 1_000, long effort = 100) =>
        new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, ore))
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                effort: effort, inputs: new ItemAmount(Ore, 10))
            .Producer(Reactor, FacilityType.MatterReactor, Smelt, commandable: false);

    [Test]
    public void AnExecutor_NamesTheStorageItWorks()
    {
        // Not derivable from anything else on the snapshot, and a facility inspector that could
        // not say which storage a facility draws from would be describing half a facility.
        var buffer = new StorageId("buffer");
        var engine = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100))
            .Storage(buffer, 100)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Producer(Reactor, FacilityType.MatterReactor, Smelt, storage: buffer)
            .Engine();

        Assert.That(engine.Snapshot.Executors.Single().LocalStorage, Is.EqualTo(buffer));
    }

    [Test]
    public void RunTicksTotal_IsTheWholeRunsCost_AndRemainingCountsDownAgainstIt()
    {
        var engine = Smelter(effort: 250).Engine();

        engine.Advance(1);
        var executor = engine.Snapshot.Executors.Single();

        Assert.That(executor.RunTicksTotal, Is.EqualTo(3), "250 effort at 100 per tick");
        Assert.That(executor.RunTicksRemaining, Is.EqualTo(2));
    }

    [Test]
    public void RunTicksTotal_IsUnmovedByAPostponement()
    {
        // A run progress bar has to be honest across a stall: the run did not get longer because
        // the facility waited, and remaining must not exceed total.
        var engine = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 10))
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                effort: 500, inputs: new ItemAmount(Ore, 10))
            .Producer(Reactor, FacilityType.MatterReactor, Smelt, commandable: false)
            .Engine();

        engine.Advance(2);
        var midRun = engine.Snapshot.Executors.Single();
        Assert.That(midRun.RunTicksTotal, Is.EqualTo(5));

        // The second run has no ore, so the facility stalls between runs.
        engine.Advance(20);
        var stalled = engine.Snapshot.Executors.Single();

        Assert.That(
            stalled.Status, Is.EqualTo(ExecutorStatus.AllQueuedTasksBlocked),
            "the fixture must actually reach a postponement for this test to mean anything");
        Assert.That(
            stalled.RunTicksRemaining, Is.LessThanOrEqualTo(stalled.RunTicksTotal),
            "remaining can never exceed the run it is counting down");
    }

    [Test]
    public void AnIdleFacility_ReportsNoRunAtAll()
    {
        var engine = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 1_000))
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Producer(Reactor, FacilityType.MatterReactor, Smelt)
            .Engine();

        engine.Advance(1);
        var executor = engine.Snapshot.Executors.Single();

        Assert.That(executor.RunTicksTotal, Is.EqualTo(0), "a progress bar with no run is empty");
        Assert.That(executor.RunTicksRemaining, Is.EqualTo(0));
    }

    [Test]
    public void RunLasts_CeilingOfEffortOverWorkRate()
    {
        // 250 effort at 100 per tick is three ticks, not two and a half: the last tick does the
        // remaining 50 and the output lands at its end.
        var engine = Smelter(effort: 250).Engine();

        engine.Advance(2);
        Assert.That(engine.Available(Hold, Alloy), Is.EqualTo(0), "still mid-run after two ticks");

        engine.Advance(1);
        Assert.That(engine.Available(Hold, Alloy), Is.EqualTo(1));
    }

    [Test]
    public void RunLastsOneTick_WhenEffortEqualsWorkRate()
    {
        var engine = Smelter(effort: 100).Engine();

        engine.Advance(1);

        Assert.That(engine.Available(Hold, Alloy), Is.EqualTo(1));
    }

    [Test]
    public void InputsAreConsumedAtRunStart_OutputAppearsOnlyAtRunEnd()
    {
        var engine = Smelter(ore: 100, effort: 300).Engine();

        engine.Advance(1);

        Assert.That(engine.Available(Hold, Ore), Is.EqualTo(90), "the run's inputs are gone immediately");
        Assert.That(engine.Available(Hold, Alloy), Is.EqualTo(0), "and nothing is produced until it finishes");
        Assert.That(engine.Snapshot.Executors[0].Status, Is.EqualTo(ExecutorStatus.RunningTask));
        Assert.That(engine.Snapshot.Executors[0].RunTicksRemaining, Is.EqualTo(2));
    }

    [Test]
    public void PartialExecution_ProducesWhatItCan_Postpones_ThenResumes()
    {
        // The Planning specification's §7 case, on a standing order: there is material for six runs.
        // The order does not wait for more before starting, and does not die when it runs out; it
        // postpones and picks up where it left off.
        var world = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 60))
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Producer(Reactor, FacilityType.MatterReactor, Smelt, commandable: false);
        var engine = world.Engine();

        engine.Advance(20);

        var task = engine.Snapshot.Tasks.Where(t => t.Action is Produce).Single();
        Assert.That(task.CompletedRuns, Is.EqualTo(6), "six runs' worth of ore was all there was");
        Assert.That(task.State, Is.EqualTo(TaskState.Postponed));
        Assert.That(task.LastReason, Is.EqualTo(PostponeReason.InsufficientInputMaterial));
        Assert.That(task.PostponedAtTick, Is.EqualTo(20), "and it is still trying");
        Assert.That(engine.Snapshot.Executors[0].Status, Is.EqualTo(ExecutorStatus.AllQueuedTasksBlocked));
    }

    [Test]
    public void Postponement_IsRecordedOnce_NotOncePerTick()
    {
        // A task blocked on the same thing for two hundred ticks made one decision, not two
        // hundred. Recording every tick would bury the console and fill the history with copies.
        var engine = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Producer(Reactor, FacilityType.MatterReactor, Smelt, commandable: false)
            .Engine();

        engine.Advance(200);

        Assert.That(
            engine.Snapshot.RecentEvents.Count(e => e.Code == EventCode.PostponeInsufficientInput),
            Is.EqualTo(1));
        Assert.That(
            engine.Snapshot.RecentEvents.Count(e => e.Code == EventCode.AllTasksBlocked),
            Is.EqualTo(1));
    }

    [Test]
    public void OutputRoom_IsCheckedBeforeInputsAreConsumed()
    {
        // A facility that cannot place its output must not shred its input for nothing.
        var engine = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy, holdCapacity: 0)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100))
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Producer(Reactor, FacilityType.MatterReactor, Smelt, commandable: false)
            .Engine();

        engine.Advance(5);

        Assert.That(engine.Available(Hold, Ore), Is.EqualTo(100), "not one unit of ore was consumed");
        var task = engine.Snapshot.Tasks.Where(t => t.Action is Produce).Single();
        Assert.That(task.State, Is.EqualTo(TaskState.Postponed));
        Assert.That(task.LastReason, Is.EqualTo(PostponeReason.DestinationFull));
    }

    [Test]
    public void FinishedRun_IsHeldWhenItsOutputNoLongerFits_AndLandsWhenRoomAppears()
    {
        // Room is checked when a run starts. The finished run is held rather than discarded if
        // its room has gone by the time it ends: its work and its consumed inputs both survive
        // until there is somewhere to put the result.
        //
        // The room is taken here by writing two alloy into the hold mid-run. Two alloy fill it, not
        // three: the 990 ore still in the hold take a thousandth of its volume.
        var slow = new ExecutorId("slow");

        var engine = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy, holdCapacity: 3)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 1_000))
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                effort: 300, inputs: new ItemAmount(Ore, 10))
            .Producer(slow, FacilityType.MatterReactor, Smelt, commandable: false)
            .Engine();

        engine.Advance(1);
        Assert.That(engine.Available(Hold, Ore), Is.EqualTo(990), "fixture: the run started");
        engine.State.Vessel.Storages.Single(s => s.Id == Hold).Stock.Add(new StoredItem(Alloy, 2));

        engine.Advance(3);

        var held = engine.Snapshot.Tasks.Where(t => t.Action is Produce).Single();
        Assert.That(held.State, Is.EqualTo(TaskState.Postponed));
        Assert.That(held.LastReason, Is.EqualTo(PostponeReason.DestinationFull));
        Assert.That(held.CompletedRuns, Is.EqualTo(0));
        Assert.That(engine.Available(Hold, Ore), Is.EqualTo(990), "its inputs are still spent, not refunded");

        var hold = engine.State.Vessel.Storages.Single(s => s.Id == Hold);
        hold.Stock[hold.Stock.FindIndex(x => x.Item == Alloy)] = new StoredItem(Alloy, 1);
        engine.Advance(1);

        Assert.That(engine.Available(Hold, Alloy), Is.EqualTo(2), "it landed once there was room");
        Assert.That(engine.Snapshot.Tasks.Where(t => t.Action is Produce).Single().CompletedRuns, Is.EqualTo(1));
    }

    [Test]
    public void AStandingOrder_NeverChangesOver()
    {
        var engine = Smelter().Engine();

        engine.Advance(3);

        Assert.That(engine.Available(Hold, Alloy), Is.EqualTo(3), "three runs in three ticks, no reconfiguration");
        Assert.That(
            engine.Snapshot.RecentEvents.Any(e => e.Code == EventCode.SwitchOverStarted), Is.False);
    }

    [Test]
    public void AStandingOrderThatCannotStart_BlocksTheFacility_AndRecordsWhy()
    {
        var engine = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Producer(Reactor, FacilityType.MatterReactor, Smelt, commandable: false)
            .Engine();

        engine.Advance(1);

        Assert.That(engine.Snapshot.Executors[0].Status, Is.EqualTo(ExecutorStatus.AllQueuedTasksBlocked));
        Assert.That(
            engine.Snapshot.Tasks.Single(t => t.Action is Produce).LastReason,
            Is.EqualTo(PostponeReason.InsufficientInputMaterial),
            "'the vessel stopped' is useless; 'this order lacks ore' is not");
    }
}
