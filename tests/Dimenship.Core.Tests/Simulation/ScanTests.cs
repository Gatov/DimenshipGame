using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using NUnit.Framework;
using static Dimenship.Core.Tests.Simulation.CoreVessel;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The scan the computer runs for a site, with the micro-cores nobody else needs
/// (<c>docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md</c>, Decisions 2 to 4). A scan here is 20 ticks of work and uses 1
/// micro-core, on a computer that draws 300 and 20 for each in use.
/// </summary>
public class ScanTests
{
    private static readonly StratumId Far = new("far");
    private const string Flag = "recon";
    private const long Share = 1_000;

    /// <summary>The factories, a computer, and one site a scan has to find.</summary>
    private static WorldBuilder World(int factories, long capacity, long scanTicks = 20, long simulation = 8_000, string? unlock = null) =>
        WithSite(CoreVessel.Of(factories).Computer(
            capacity, powerDraw: 300, powerPerCore: 20, perProgramStep: 50, simulation: simulation, research: Share,
            scanTicks: scanTicks, scanUnlock: unlock));

    private static WorldBuilder WithSite(WorldBuilder world) => world
        .Stratum(Far, MissionKind.Investigation, null, Array.Empty<ItemAmount>(), transitTicks: 10, workTicks: 20)
        .Found(Far, goodForTicks: 90);

    private static void Accepted(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    private static void Refused(SimulationEngine engine, string reason)
    {
        var before = WorldSave.Write(engine.Catalog, engine.State);
        var snapshot = engine.Snapshot;

        Assert.That((engine.Execute(new StartScan()) as CommandRefused)?.Reason, Is.EqualTo(reason));
        Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(before));
        Assert.That(engine.Snapshot, Is.SameAs(snapshot));
    }

    private static ComputerInstance Computer(SimulationEngine engine) => engine.State.Vessel.Computer!;

    private static ComputerReading Reading(SimulationEngine engine) => engine.Snapshot.Computer!;

    private static SimulationEngine Reloaded(WorldBuilder world, SimulationEngine engine)
    {
        var read = WorldSave.Read(WorldSave.Write(engine.Catalog, engine.State), engine.Catalog, new[] { world.Scenario() });
        Assert.That(read.Errors, Is.Empty, string.Join("\n", read.Errors));
        return new SimulationEngine(engine.Catalog, read.State!);
    }

    [Test]
    public void AScan_TakesItsWork_ThenTheSiteIsFound()
    {
        var engine = World(1, 12_000).Engine();
        engine.Advance(5);
        Assert.That(Reading(engine).Scan, Is.Null, "none is under way");

        Accepted(engine, new StartScan());
        Assert.That(Reading(engine).Scan, Is.EqualTo(new ScanReading(0, 20, Runs: true)), "while paused");

        engine.Advance(19);
        Assert.That(Computer(engine).Found, Is.Null);
        Assert.That(Reading(engine).Scan!.Done, Is.EqualTo(19));

        engine.Advance(1);
        Assert.That((Computer(engine).ScanDone, Computer(engine).Found), Is.EqualTo(((long?)null, new FoundSite(Far, 25))));
        Assert.That((Reading(engine).Scan, Reading(engine).Research), Is.EqualTo(((ScanReading?)null, 0L)));

        engine.Advance(30);
        var told = engine.State.Journal.Events.Single(e => e.Code == EventCode.SiteFound);
        Assert.That((told.Tick, told.Category, told.Subject), Is.EqualTo((25L, EventCategory.Planning, Far.Value)));
    }

    /// <summary>One factory uses 1.25 idle and 5.25 at work, so 6 has room for the scan beside it only while it is idle.</summary>
    [Test]
    public void AScanStandsStill_WhileItsShareIsNotFree_AndGoesOnByItself()
    {
        var engine = World(1, 6_000).Engine();
        Accepted(engine, new StartScan());
        engine.Advance(3);
        Ordered(engine, A, 1);
        Until(engine, () => Runs(engine, A));
        var done = Reading(engine).Scan!.Done;
        Assert.That(done, Is.InRange(4, 19), "fixture: it had begun");

        engine.Advance(5);

        Assert.That(Runs(engine, A), Is.True, "fixture");
        Assert.That((Reading(engine).Scan, Reading(engine).Research), Is.EqualTo((new ScanReading(done, 20, Runs: false), 0L)));

        Until(engine, () => Room(engine, A).Batch is null);
        Assert.That(Reading(engine).Scan, Is.EqualTo(new ScanReading(done, 20, Runs: true)));
        Assert.That(Until(engine, () => Computer(engine).ScanDone is null), Is.EqualTo(20 - done), "it kept what it had done");
    }

    /// <summary>
    /// Twelve micro-cores let two of the three factories work, and leave 0.25: a scan counted against a room would hold the second one
    /// back.
    /// </summary>
    [Test]
    public void Production_IsTheSame_TickForTick_WithAScanRunning()
    {
        var engine = World(3, 12_000, scanTicks: 200).Engine();
        var twin = World(3, 12_000, scanTicks: 200).Engine();
        foreach (var world in new[] { engine, twin })
        {
            Ordered(world, A, 9);
            Ordered(world, B, 5);
            Ordered(world, C, 7);
        }

        Accepted(engine, new StartScan());
        var (ran, stood) = (0, 0);
        for (var tick = 0; tick < 500; tick++)
        {
            (ran, stood) = Reading(engine).Scan is { } scan ? (ran + (scan.Runs ? 1 : 0), stood + (scan.Runs ? 0 : 1)) : (ran, stood);
            engine.Advance(1);
            twin.Advance(1);

            Assert.That(Production(engine), Is.EqualTo(Production(twin)), $"tick {engine.State.Clock.Tick}");
        }

        Assert.That((ran, stood > 0, Computer(engine).Found is not null), Is.EqualTo((200, true, true)), "fixture: it ran, stood still and ended");
    }

    /// <summary>What every executor is doing and what every storage holds, as text, so that a difference is read off the failure.</summary>
    private static List<string> Production(SimulationEngine engine) =>
        engine.State.Vessel.Facilities.Select(f => $"{f.Id} {f.Status} {f.Wait}")
            .Concat(engine.State.Vessel.Transports.Select(t => $"{t.Id} {t.Status}"))
            .Concat(engine.State.Vessel.Storages.Select(s => $"{s.Id} {string.Join(",", s.Stock.Select(i => $"{i.Item}={i.Amount}"))}"))
            .ToList();

    /// <summary>The factory and the scan use 2.25 of 10, so the simulation's 8 are there only because the scan gives way.</summary>
    [Test]
    public void ASimulation_OpensOverAScan_WhichThenStandsStill()
    {
        var engine = World(1, 10_000).Engine();
        Accepted(engine, new StartScan());
        engine.Advance(5);

        Accepted(engine, new OpenSimulation());
        Assert.That((Reading(engine).Scan, Reading(engine).InUse), Is.EqualTo((new ScanReading(5, 20, Runs: false), Idle + 8_000)), "while paused");
        engine.Advance(10);
        Assert.That(Computer(engine).ScanDone, Is.EqualTo(5));

        Accepted(engine, new CloseSimulation());
        engine.Advance(1);
        Assert.That(Computer(engine).ScanDone, Is.EqualTo(6));
    }

    [Test]
    public void AScan_CountsAsInUse_AndDrawsPower_ButIsFreeToOthers()
    {
        var engine = World(1, 12_000).Engine();
        engine.Advance(1);
        var before = Reading(engine);

        Accepted(engine, new StartScan());

        var read = Reading(engine);
        Assert.That(
            (read.Research, read.InUse, read.PowerDraw, read.Free),
            Is.EqualTo((Share, before.InUse + Share, before.PowerDraw + 20, before.Free)));
        var draw = engine.Snapshot.Energy.Draw;
        engine.Advance(1);
        Assert.That(engine.Snapshot.Energy.Draw, Is.EqualTo(draw + 20), "the tick that works pays for it");
    }

    /// <summary>Ten micro-cores: one factory at work, one idle and the scan use 7.5, and 3.5 are the second factory's to have.</summary>
    [Test]
    public void ARoomThatWaits_IsToldWhatIsFree_WithoutTheScan()
    {
        var engine = World(2, 10_000, scanTicks: 200).Engine();
        Accepted(engine, new StartScan());
        Ordered(engine, A, 3);
        Ordered(engine, B, 3);

        Until(engine, () => Room(engine, B).Wait == RoomWait.NoCores);

        Assert.That(Reading(engine).Scan!.Runs, Is.True, "fixture");
        Assert.That(engine.Snapshot.Executor(B)!.Room!.ForCores, Is.EqualTo(new CoreWait(4_000, 3_500, AnotherIsFirst: false)));
    }

    [Test]
    public void ASecondPress_IsRefused_AndKeepsTheWorkDone()
    {
        var engine = World(1, 12_000).Engine();
        Accepted(engine, new StartScan());
        engine.Advance(7);

        Refused(engine, "A scan is already running.");

        Assert.That(Computer(engine).ScanDone, Is.EqualTo(7));
    }

    /// <summary>One room may always work, so 5.25 are in use of 5, and the scan's 1 would make it worse.</summary>
    [Test]
    public void OverItsCapacity_TheScanStandsStill_AndFreeIsZero()
    {
        var engine = World(1, 5_000).Engine();
        Ordered(engine, A, 1);
        Until(engine, () => Runs(engine, A));

        Accepted(engine, new StartScan());
        engine.Advance(3);

        Assert.That((Reading(engine).InUse, Reading(engine).Free), Is.EqualTo((Working, 0L)));
        Assert.That(Reading(engine).Scan, Is.EqualTo(new ScanReading(0, 20, Runs: false)));
    }

    [Test]
    public void AScan_TakesExactlyWhatIsFree_AndNoLess()
    {
        foreach (var (capacity, runs) in new[] { (Idle + Share, true), (Idle + Share - 1, false) })
        {
            var engine = World(1, capacity).Engine();
            Accepted(engine, new StartScan());
            Assert.That(Reading(engine).Scan!.Runs, Is.EqualTo(runs), $"{capacity}");
        }
    }

    [Test]
    public void AScan_IsRefused_WithNoComputer_WithNoSiteToFind_AndBeforeTheStoryOpensIt()
    {
        Refused(WithSite(CoreVessel.Of(1)).Engine(), "This vessel has no computer.");
        Refused(CoreVessel.Of(1).Computer(12_000).Engine(), "There is no site to scan for.");

        var campaign = World(1, 12_000, unlock: Flag).StoryLocks().Engine();
        Refused(campaign, "Scanning for sites is closed until the story reaches it.");
        Accepted(campaign, new RecordStoryFlag(Flag));
        Accepted(campaign, new StartScan());

        Accepted(World(1, 12_000, unlock: Flag).Engine(), new StartScan());
    }

    [Test]
    public void AScanMayStart_WhileALocationIsHeld_WhichStaysUntilTheNewOne()
    {
        var engine = World(1, 12_000).Engine();
        Accepted(engine, new StartScan());
        engine.Advance(20);
        var first = Computer(engine).Found;
        Assert.That(first, Is.EqualTo(new FoundSite(Far, 20)), "fixture");

        Accepted(engine, new StartScan());
        engine.Advance(19);
        Assert.That(Computer(engine).Found, Is.EqualTo(first));

        engine.Advance(1);
        Assert.That(Computer(engine).Found, Is.EqualTo(new FoundSite(Far, 40)));
    }

    [Test]
    public void SavedAndLoadedHalfDone_AndStandingStill_ItEndsOnTheSameTick()
    {
        var world = World(1, 6_000);
        var whole = world.Engine();
        Accepted(whole, new StartScan());
        whole.Advance(8);

        var loaded = Reloaded(world, whole);
        Assert.That(loaded.Snapshot.Computer, Is.EqualTo(whole.Snapshot.Computer), "half done");

        foreach (var engine in new[] { whole, loaded })
        {
            Ordered(engine, A, 2);
            Until(engine, () => Runs(engine, A));
            engine.Advance(2);
        }

        Assert.That(Reading(whole).Scan!.Runs, Is.False, "fixture: it stands still");
        loaded = Reloaded(world, loaded);
        Assert.That(loaded.Snapshot.Computer, Is.EqualTo(whole.Snapshot.Computer), "standing still");

        whole.Advance(100);
        loaded.Advance(100);

        Assert.That(Computer(whole).Found, Is.Not.Null, "fixture: it ended");
        Assert.That(WorldSave.Write(loaded.Catalog, loaded.State), Is.EqualTo(WorldSave.Write(whole.Catalog, whole.State)));
    }

    [TestCase(20)]
    [TestCase(500)]
    [TestCase(long.MaxValue)]
    public void AScanDoneFurtherThanItNowTakes_Loads_AndEndsOnItsNextTick(long done)
    {
        var world = World(1, 12_000);
        var engine = world.Engine();
        engine.Advance(3);
        Computer(engine).ScanDone = done;

        var loaded = Reloaded(world, engine);
        Assert.That(Computer(loaded).ScanDone, Is.EqualTo(done));
        loaded.Advance(1);

        Assert.That((Computer(loaded).ScanDone, Computer(loaded).Found), Is.EqualTo(((long?)null, new FoundSite(Far, 4))));
    }
}
