using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Orders;
using NUnit.Framework;
using static Dimenship.Core.Tests.Simulation.CoreVessel;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// What is in use on the vessel's computer, and what it draws for that
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decisions 3 and 5).
/// </summary>
public class CoreUseTests
{
    private static WorldBuilder WithComputer(int factories = 1) =>
        CoreVessel.Of(factories).Computer(23_000, powerDraw: 300, powerPerCore: 20, perProgramStep: 50, simulation: 8_000);

    private static ComputerReading Computer(SimulationEngine engine) => engine.Snapshot.Computer!;

    private static CoreShare Cores(SimulationEngine engine, ExecutorId id) => engine.Snapshot.Executor(id)!.Cores!.Value;

    [Test]
    public void AnIdleFacility_UsesItsStandingShareAndItsPrograms()
    {
        var engine = WithComputer().Engine();

        Assert.That(Cores(engine, A), Is.EqualTo(new CoreShare(1_000, 250)));
        Assert.That(
            (Computer(engine).Facilities, Computer(engine).Programs, Computer(engine).Simulation, Computer(engine).InUse, Computer(engine).Free),
            Is.EqualTo((1_000L, 250L, 0L, 1_250L, 21_750L)));
    }

    [Test]
    public void ARoom_UsesItsWorkingShare_WhileItsBatchHasARunStarted()
    {
        var engine = WithComputer().Engine();
        OrderEngine.Program(engine, A, OrderEngine.FullLoad);
        Ordered(engine, A, 3);

        engine.Advance(1);
        Assert.That(Room(engine, A).Batch, Is.Not.Null, "fixture: the kit is called");
        Assert.That(Room(engine, A).Batch!.StartedLots, Is.Zero, "fixture: and travels");
        Assert.That(Cores(engine, A).Total, Is.EqualTo(Idle), "its kit travels");

        var between = 0;
        Until(engine, () => Runs(engine, A));
        while (Room(engine, A).Batch is not null)
        {
            Assert.That(Cores(engine, A), Is.EqualTo(new CoreShare(5_000, 250)));
            between += Runs(engine, A) ? 0 : 1;
            engine.Advance(1);
        }

        Assert.That(between, Is.EqualTo(2), "fixture: two ticks ended between two of its three runs");
        Assert.That(Cores(engine, A).Total, Is.EqualTo(Idle), "its last run is put down");
    }

    [Test]
    public void ARoomChangingOver_IsNotWorking()
    {
        var engine = SimulationEngine.NewGame(Shipped.Catalog, Shipped.StockedVessel);
        var alpha = Room(engine, DefaultVessel.FactoryA);
        alpha.Configured = DefaultVessel.AssembleModules;
        OrderEngine.Order(engine, DefaultVessel.Component, 16_000, DefaultVessel.PressComponents, DefaultVessel.FactoryA);

        Until(engine, () => alpha.SwitchOverRemaining > 0);

        Assert.That(alpha.Batch, Is.Not.Null, "fixture: it changes over for a batch");
        Assert.That(Cores(engine, DefaultVessel.FactoryA), Is.EqualTo(new CoreShare(1_000, 250)));
    }

    [Test]
    public void APassiveSource_AlwaysCountsAsWorking()
    {
        var engine = new WorldBuilder().Item(Ore).Storage(Hold)
            .Schematic(new SchematicId("gather"), new ItemAmount(Ore, 10), FacilityType.Extractor)
            .Producer(new ExecutorId("collector"), FacilityType.Extractor, null, commandable: false, coresStanding: 500, coresWorking: 500)
            .Computer(10_000, perProgramStep: 50)
            .Engine();

        Assert.That(Cores(engine, new ExecutorId("collector")), Is.EqualTo(new CoreShare(1_000, 0)), "with nothing to make, it is still what a recovery starts from");
    }

    [Test]
    public void AnUnbuiltSlot_UsesNone()
    {
        var engine = SimulationEngine.NewGame(Shipped.Catalog, Shipped.DefaultVessel);
        var unbuilt = engine.Snapshot.Executors.Where(e => !e.Built).ToList();

        Assert.That(unbuilt, Is.Not.Empty, "fixture");
        Assert.That(unbuilt.Select(e => e.Cores), Is.All.EqualTo((CoreShare?)default(CoreShare)));
    }

    [Test]
    public void ALaunchPad_IsNeverWorking()
    {
        var catalog = Shipped.Catalog;
        var state = Shipped.ReadyState();
        var pad = state.Vessel.Facilities.First(f => catalog.Facility(f.Archetype)!.Type == FacilityType.MissionDock);
        pad.Built = true;
        pad.Program = new ProgramId("empty");
        var use = new CoreUse(catalog, state, new Resolver(catalog, state));

        Assert.That((use.IsWorking(pad), use.Of(pad)), Is.EqualTo((false, new CoreShare(500, 0))));
    }

    [Test]
    public void TheSumOfTheFacilities_IsWhatTheComputerReads()
    {
        var engine = Shipped.StockedEngine();
        OrderEngine.Order(engine, DefaultVessel.Component, 160_000, DefaultVessel.PressComponents, DefaultVessel.FactoryA);
        engine.Advance(30);

        var shares = engine.Snapshot.Executors.Select(e => e.Cores!.Value).ToList();
        Assert.That(
            (Computer(engine).Facilities, Computer(engine).Programs),
            Is.EqualTo((shares.Sum(s => s.Facility), shares.Sum(s => s.Program))));
        Assert.That(Computer(engine).Facilities, Is.GreaterThan(4_000), "fixture: a room works");
    }

    [Test]
    public void AnOpenSimulation_IsInUse()
    {
        var world = WithComputer();
        var state = world.State();
        state.Vessel.Computer!.SimulationOpen = true;

        var read = Computer(new SimulationEngine(world.Catalog(), state));

        Assert.That((read.SimulationOpen, read.Simulation, read.InUse), Is.EqualTo((true, 8_000L, Idle + 8_000)));
    }

    /// <summary>
    /// The draw is of what was in use as the tick began, so the tick a room starts in draws what it did before, and the next
    /// one more by the room's 4 micro-cores.
    /// </summary>
    [Test]
    public void TheComputersDraw_IsStanding_AndIsWhatWasInUseAsTheTickBegan()
    {
        var engine = WithComputer().Engine();
        engine.Advance(1);
        Assert.That(engine.Snapshot.Energy.Draw, Is.EqualTo(325), "300, and 20 for each of 1.25");

        Ordered(engine, A, 1);
        Until(engine, () => Runs(engine, A));
        Assert.That(engine.Snapshot.Energy.Draw, Is.EqualTo(325 + 100), "the run's own hundred, and the computer as it was");

        engine.Advance(1);
        Assert.That(engine.Snapshot.Energy.Draw, Is.EqualTo(405 + 100), "and now with 5.25 in use");
    }

    [Test]
    public void TheComputersReading_StandsForTheUseNow()
    {
        var engine = WithComputer(2).Engine();
        engine.Advance(1);
        Assert.That(engine.Snapshot.Energy.Draw, Is.EqualTo(350), "fixture");

        OrderEngine.Run(engine, A, "Nothing");

        Assert.That((Computer(engine).Programs, Computer(engine).PowerDraw), Is.EqualTo((250L, 345L)), "while paused, straight after the command");
        Assert.That(engine.Snapshot.Energy.Draw, Is.EqualTo(350), "and the last tick's draw is what it was");
    }

    [Test]
    public void AShortageOfPower_StopsRuns_AndNotTheComputer()
    {
        var engine = WithComputer().Energy(420).Engine();
        Ordered(engine, A, 1);

        engine.Advance(20);

        Assert.That(Room(engine, A).Wait, Is.EqualTo(RoomWait.NoPower));
        Assert.That(engine.Snapshot.Energy.Draw, Is.LessThanOrEqualTo(420).And.GreaterThanOrEqualTo(325));
    }

    /// <summary>
    /// Whoever lists what draws power has the computer's part too, or the list does not add up to the draw above it: while a room starts, after a
    /// command that changes what is in use, and on a loaded vessel that has not moved.
    /// </summary>
    [Test]
    public void EverythingThatDraws_AddsUpToTheVesselsDraw()
    {
        static void AddsUp(SimulationEngine engine, string when)
        {
            var now = engine.Snapshot;
            Assert.That(
                now.Sinks.Sum(s => s.PowerDraw) + now.Computer!.PowerDrawLastTick + now.Executors.Sum(e => e.PowerDraw) + now.Transports.Sum(t => t.PowerDraw),
                Is.EqualTo(now.Energy.Draw), when);
        }

        var engine = Shipped.StockedEngine();
        for (var i = 0; i < 50; i++)
        {
            engine.Advance(1);
            AddsUp(engine, $"tick {engine.State.Clock.Tick}");
        }

        Assert.That(engine.Execute(new OpenSimulation()), Is.TypeOf<CommandAccepted>());
        Assert.That(engine.Snapshot.Computer!.PowerDraw, Is.EqualTo(engine.Snapshot.Computer.PowerDrawLastTick + 160), "fixture: the next tick pays more");
        AddsUp(engine, "after a command, while paused");

        var read = WorldSave.Read(WorldSave.Write(engine.Catalog, engine.State), engine.Catalog, Shipped.ReadyScenarios);
        Assert.That(read.Errors, Is.Empty);
        AddsUp(new SimulationEngine(engine.Catalog, read.State!), "loaded");
    }

    [Test]
    public void AVesselWithNoComputer_DrawsWhatItDid_AndReadsNone()
    {
        var engine = CoreVessel.Of(1).Engine();
        Ordered(engine, A, 1);
        engine.Advance(1);
        Assert.That(engine.Snapshot.Energy.Draw, Is.Zero);

        Until(engine, () => Runs(engine, A));

        Assert.That(engine.Snapshot.Energy.Draw, Is.EqualTo(100));
        Assert.That((engine.Snapshot.Computer, engine.Snapshot.Executor(A)!.Cores), Is.EqualTo(((ComputerReading?)null, (CoreShare?)null)));
    }
}
