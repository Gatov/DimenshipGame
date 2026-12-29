using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Orders;
using NUnit.Framework;
using static Dimenship.Core.Tests.Simulation.CoreVessel;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The line of rooms that wait for the computer's micro-cores
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 4). Three factories idle use 3.75, and each at work 4 more.
/// </summary>
public class CoreLineTests
{
    private const long RoomForOne = 8_000;
    private const long RoomForTwo = 12_000;

    private static WorldBuilder Three(long capacity) => CoreVessel.Of(3).Computer(capacity, perProgramStep: 50, simulation: 8_000);

    private static bool Waits(SimulationEngine engine, ExecutorId id) => Room(engine, id).Wait == RoomWait.NoCores;

    private static string Says(SimulationEngine engine, ExecutorId id) => WaitText.For(engine.Snapshot, engine.Catalog, id);

    private static void SimulationIsOpen(SimulationEngine engine) => engine.State.Vessel.Computer!.SimulationOpen = true;

    /// <summary>The factories in the order each began a batch, until all their orders are done.</summary>
    private static List<ExecutorId> Starts(SimulationEngine engine, params ExecutorId[] of)
    {
        var started = new List<ExecutorId>();
        Until(engine, () =>
        {
            started.AddRange(of.Where(id => Runs(engine, id) && !started.Contains(id)));
            return started.Count == of.Length;
        });
        return started;
    }

    [Test]
    public void ABatch_StartsOnlyWhenItsCoresAreFree()
    {
        var engine = Three(RoomForTwo).Engine();
        foreach (var id in new[] { A, B, C })
        {
            Ordered(engine, id, 1);
        }

        Until(engine, () => Runs(engine, A));

        Assert.That((Runs(engine, B), Runs(engine, C), Waits(engine, C)), Is.EqualTo((true, false, true)));
        Assert.That(Room(engine, C).Batch!.AskedAtTick, Is.EqualTo(engine.State.Clock.Tick));
        Assert.That(engine.Available(Room(engine, C).LocalStorage, Ore), Is.EqualTo(1_000), "its material is in the room");

        Until(engine, () => Room(engine, A).Batch is null);
        Assert.That(Waits(engine, C), Is.True, "the tick that lets a batch go starts none");
        engine.Advance(1);
        Assert.That((Runs(engine, C), Room(engine, C).Batch!.AskedAtTick), Is.EqualTo((true, (long?)null)));
    }

    [Test]
    public void ARoom_KeepsItsCores_ForItsWholeBatch()
    {
        var engine = Three(RoomForOne).Engine();
        OrderEngine.Program(engine, C, OrderEngine.FullLoad);
        Ordered(engine, C, 3);
        Until(engine, () => Runs(engine, C));
        Ordered(engine, A, 1);

        var waited = 0;
        while (Room(engine, C).Batch is not null)
        {
            Assert.That(Runs(engine, A), Is.False, "declared first, and still not between two runs of another's batch");
            waited += Waits(engine, A) ? 1 : 0;
            engine.Advance(1);
        }

        Assert.That(waited, Is.GreaterThan(2 * RunTicks), "fixture: it waited through the runs");
    }

    [Test]
    public void NoRunInHand_IsEverStoppedForCores()
    {
        int TicksToMake(bool simulation)
        {
            var engine = Three(RoomForTwo).Engine();
            OrderEngine.Program(engine, A, OrderEngine.FullLoad);
            Ordered(engine, A, 3);
            Until(engine, () => Runs(engine, A));
            if (simulation)
            {
                SimulationIsOpen(engine);
            }

            return Until(engine, () => Room(engine, A).Batch is null);
        }

        Assert.That(TicksToMake(simulation: true), Is.EqualTo(TicksToMake(simulation: false)));
    }

    [Test]
    public void WhoeverHasWaitedLongest_GoesFirst()
    {
        var engine = Three(RoomForOne).Engine();
        Ordered(engine, C, 1);
        Until(engine, () => Runs(engine, C));
        Ordered(engine, B, 1);
        Until(engine, () => Waits(engine, B));
        Ordered(engine, A, 1);
        Until(engine, () => Waits(engine, A));

        Assert.That(Starts(engine, A, B), Is.EqualTo(new[] { B, A }), "A is declared first and asked later");
    }

    [Test]
    public void TwoThatAskOnOneTick_GoInDeclarationOrder()
    {
        var engine = Three(RoomForOne).Engine();
        foreach (var id in new[] { C, B, A })
        {
            Ordered(engine, id, 1);
        }

        Assert.That(Starts(engine, C, B, A), Is.EqualTo(new[] { A, B, C }));
    }

    /// <summary>B's batch would fit and A's does not: B passing it would leave A waiting for as long as small batches come.</summary>
    [Test]
    public void NobodyPassesTheFirstInLine_ThoughItsOwnBatchWouldFit()
    {
        var engine = WhereEachUses(10_000, 4_000, 4_000).Computer(14_000, perProgramStep: 50).Engine();
        Ordered(engine, C, 1);
        Until(engine, () => Runs(engine, C));
        Ordered(engine, A, 1);
        Until(engine, () => Waits(engine, A));
        Ordered(engine, B, 1);
        Until(engine, () => Waits(engine, B));

        Assert.That(Says(engine, A), Is.EqualTo("WAITING FOR MICRO-CORES: NEEDS 10, 6.2 FREE"));
        Assert.That(Says(engine, B), Is.EqualTo("WAITING FOR MICRO-CORES: ANOTHER FACILITY IS FIRST"), "6.2 are free and it needs 4");
        Assert.That(Starts(engine, A, B), Is.EqualTo(new[] { A, B }));
    }

    [TestCase(5_000, false, TestName = "OneRoom_MayAlwaysWork(under programs longer than the computer)")]
    [TestCase(50, true, TestName = "OneRoom_MayAlwaysWork(beside a simulation that takes the whole computer)")]
    public void OneRoom_MayAlwaysWork(long perStep, bool simulation)
    {
        var engine = CoreVessel.Of(3).Computer(RoomForOne, perProgramStep: perStep, simulation: 8_000).Engine();
        if (simulation)
        {
            SimulationIsOpen(engine);
        }

        var orders = new[] { A, B, C }.Select(id => Ordered(engine, id, 2)).ToList();
        var most = 0;
        Until(engine, () =>
        {
            most = Math.Max(most, new[] { A, B, C }.Count(id => Runs(engine, id)));
            return orders.All(o => o.State == OrderState.Complete);
        });

        Assert.That(most, Is.EqualTo(1), "one at a time");
        Assert.That(engine.Snapshot.Computer!.InUse, Is.GreaterThan(RoomForOne), "fixture: and nothing else would have started one");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ABatchLetGoWhileItWaits_LeavesTheLine(bool cancelled)
    {
        var engine = Three(RoomForOne).Engine();
        Ordered(engine, C, 1);
        Until(engine, () => Runs(engine, C));
        var first = Ordered(engine, A, 1);
        Until(engine, () => Waits(engine, A));
        Ordered(engine, B, 1);
        Until(engine, () => Waits(engine, B));
        Until(engine, () => Room(engine, C).Batch is null);

        Assert.That(engine.Execute(cancelled ? new CancelOrder(first.Id) : new HoldOrder(first.Id)), Is.TypeOf<CommandAccepted>());
        Assert.That(Says(engine, B), Is.EqualTo("WAITING FOR MICRO-CORES"), "nobody is before it now, and it starts as time runs");
        engine.Advance(1);

        Assert.That((Runs(engine, B), Waits(engine, A)), Is.EqualTo((true, false)));
    }

    /// <summary>
    /// The next batch of a room finds the cancelled one's material still there, and it goes home as the tick ends. A batch that asked with
    /// it would stand in the line with nothing to run, and hold up every room behind it until its own load has come.
    /// </summary>
    [Test]
    public void ABatch_AsksWithItsOwnMaterial_AndNotWithWhatACancelLeftToGoHome()
    {
        var engine = Three(RoomForOne).Engine();
        Ordered(engine, C, 1);
        Until(engine, () => Runs(engine, C));
        var first = Ordered(engine, A, 1);
        Ordered(engine, A, 1);
        Until(engine, () => Waits(engine, A));
        engine.Execute(new CancelOrder(first.Id));
        engine.Advance(1);

        var room = Room(engine, A);
        Assert.That(engine.State.Tasks.All.Any(t => t.Purpose == HaulPurpose.Return && t.Transfer.From == room.LocalStorage), Is.True, "fixture: it goes home");
        Assert.That((room.Batch!.AskedAtTick, room.Wait), Is.EqualTo(((long?)null, RoomWait.WaitingForDelivery)));

        Until(engine, () => Waits(engine, A));
        Assert.That(room.Batch!.AskedAtTick, Is.EqualTo(engine.State.Clock.Tick), "it asks once its own has come");
        Until(engine, () => Runs(engine, A));
    }

    /// <summary>With micro-cores free the same material is worked at once, as it is on a vessel with no computer.</summary>
    [Test]
    public void ABatch_StillStartsOnWhatACancelLeft_WhenItNeedNotWait()
    {
        var engine = Three(RoomForOne).Engine();
        Ordered(engine, C, 1);
        Until(engine, () => Runs(engine, C));
        var first = Ordered(engine, A, 1);
        Ordered(engine, A, 1);
        Until(engine, () => Waits(engine, A));
        Until(engine, () => Room(engine, C).Batch is null);
        engine.Execute(new CancelOrder(first.Id));
        engine.Advance(1);

        Assert.That(Runs(engine, A), Is.True);
    }

    [Test]
    public void ThePassiveSource_NeverWaits()
    {
        var collector = new ExecutorId("collector");
        var engine = new WorldBuilder().Item(Ore).Storage(Hold)
            .Schematic(new SchematicId("gather"), new ItemAmount(Ore, 10), FacilityType.Extractor)
            .Producer(collector, FacilityType.Extractor, new SchematicId("gather"), commandable: false, coresStanding: 500, coresWorking: 500)
            .Computer(100)
            .Engine();

        engine.Advance(20);

        Assert.That(engine.Available(Hold, Ore), Is.EqualTo(200), "a run a tick, on a computer that has room for none of it");
    }

    [Test]
    public void ARoomThatWaits_SaysSo()
    {
        var engine = Three(RoomForTwo).Engine();
        foreach (var id in new[] { A, B, C })
        {
            Ordered(engine, id, 3);
        }

        Until(engine, () => Waits(engine, C));
        Assert.That(Says(engine, C), Is.EqualTo("WAITING FOR MICRO-CORES: NEEDS 4, 0.2 FREE"));
        Assert.That(engine.Snapshot.Executor(C)!.Room!.ForCores, Is.EqualTo(new CoreWait(4_000, 250, false)));

        SimulationIsOpen(engine);
        OrderEngine.OrderedBatch(engine, A, 2);

        Assert.That(Waits(engine, C), Is.True, "read again after a command while paused");
        Assert.That(Says(engine, C), Is.EqualTo("WAITING FOR MICRO-CORES: NEEDS 4, 0.0 FREE · A SIMULATION USES 8"));
        Assert.That(engine.Snapshot.Executor(A)!.Room!.ForCores, Is.Null, "one that works waits for nothing");
    }

    [Test]
    public void AWaitForCores_IsCountedAsThrottled()
    {
        var engine = Three(RoomForOne).Engine();
        Ordered(engine, A, 1);
        Ordered(engine, B, 1);
        Until(engine, () => Waits(engine, B));
        var before = engine.Snapshot.Executor(B)!.Utilization.Throttled;

        engine.Advance(3);

        var room = engine.Snapshot.Executor(B)!;
        Assert.That(room.Utilization.Throttled, Is.EqualTo(before + 3));
        Assert.That(room.BlockReason, Is.EqualTo(PostponeReason.ComputeDeferred));
        Assert.That(ExecutorCondition.For(engine.Snapshot, engine.Catalog, B).Standing, Is.EqualTo(ExecutorStanding.Throttled));
    }

    // ---- The save -------------------------------------------------------------------------------

    /// <summary>A vessel with a simulation open and a room in line, 500 ticks in.</summary>
    private static (WorldBuilder World, SimulationEngine Engine) WithALine()
    {
        var world = Three(RoomForTwo);
        var engine = world.Engine();
        SimulationIsOpen(engine);
        foreach (var id in new[] { A, B, C })
        {
            Ordered(engine, id, 100);
        }

        engine.Advance(500);
        Assert.That(new[] { A, B, C }.Count(id => Waits(engine, id)), Is.EqualTo(2), "fixture: two wait in line");
        return (world, engine);
    }

    [Test]
    public void ASaveWithALine_GoesOnAsTheWorldItWasMadeFrom()
    {
        var (world, engine) = WithALine();
        var read = WorldSave.Read(WorldSave.Write(engine.Catalog, engine.State), engine.Catalog, new[] { world.Scenario() });
        Assert.That(read.Errors, Is.Empty);
        var loaded = new SimulationEngine(engine.Catalog, read.State!);

        engine.Advance(500);
        loaded.Advance(500);

        Assert.That(WorldSave.Write(loaded.Catalog, loaded.State), Is.EqualTo(WorldSave.Write(engine.Catalog, engine.State)));
    }

    [TestCase("before", -1L, "is -1, before the world began.")]
    [TestCase("later", 501L, "is 501, and the save is from tick 500.")]
    [TestCase("started", 400L, "is 400 on a batch with a run started, which waits for nothing.")]
    public void AnAskingTickNoPlayCouldLeave_IsRefusedByPath(string which, long tick, string says)
    {
        var (world, engine) = WithALine();
        var index = engine.State.Vessel.Facilities.FindIndex(f => Waits(engine, f.Id) == (which != "started"));
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(engine.Catalog, engine.State))!;
        tree["state"]!["vessel"]!["facilities"]![index]!["batch"]!["askedAtTick"] = tick;

        var read = WorldSave.Read(tree.ToJsonString(), engine.Catalog, new[] { world.Scenario() });

        Assert.That(read.Errors.Select(e => (e.Path, e.Message)), Is.EqualTo(new[] { ($"vessel.facilities[{index}].batch.askedAtTick", says) }));
    }

    /// <summary>It would be first in line for ever, since nothing ever steps it as a room.</summary>
    [Test]
    public void ABatchThatAsks_OnAFacilityThatIsNoRoom_IsRefused()
    {
        var world = Three(RoomForTwo)
            .Schematic(new SchematicId("gather"), new ItemAmount(Ore, 10), FacilityType.Extractor)
            .Producer(new ExecutorId("collector"), FacilityType.Extractor, new SchematicId("gather"), commandable: false, coresWorking: 500);
        var engine = world.Engine();
        Ordered(engine, A, 1);
        Until(engine, () => Room(engine, A).Batch is not null);
        var taken = Room(engine, A).Batch!;
        engine.State.Vessel.Facilities[^1].Batch = new Batch { Job = taken.Job, Lots = 1, AskedAtTick = 1 };

        var read = WorldSave.Read(WorldSave.Write(engine.Catalog, engine.State), engine.Catalog, new[] { world.Scenario() });

        Assert.That(read.Errors.Select(e => e.Path), Is.EqualTo(new[] { "vessel.facilities[3].batch.job" }), "the batch itself, which no such facility has");
    }

    [Test]
    public void AnAskingTick_OnAVesselWithNoComputer_IsRefused()
    {
        var world = CoreVessel.Of(1);
        var engine = world.Engine();
        Ordered(engine, A, 1);
        engine.Advance(1);
        Room(engine, A).Batch!.AskedAtTick = 1;

        var read = WorldSave.Read(WorldSave.Write(engine.Catalog, engine.State), engine.Catalog, new[] { world.Scenario() });

        Assert.That(read.Errors.Select(e => (e.Path, e.Message)), Is.EqualTo(new[]
        {
            ("vessel.facilities[0].batch.askedAtTick", "is 1 on a vessel with no computer to wait for."),
        }));
    }
}
