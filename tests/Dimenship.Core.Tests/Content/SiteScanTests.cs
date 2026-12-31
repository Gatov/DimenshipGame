using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// What a scan is in content (<c>docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md</c>): which site has to be found
/// before a launch may go to it, how long a find is good, and what a computer's scan takes and waits for. The loader tests each break one
/// thing of a valid tree.
/// </summary>
public class SiteScanTests
{
    private const string Flag = "recon";

    private static string Report(ContentLoadResult result) => string.Join("\n", result.Errors.Select(e => e.ToString()));

    private static void AssertOneError(ContentLoadResult result, string file, string path, string fragment)
    {
        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Count(e => e.File == file && e.Path == path && e.Message.Contains(fragment)), Is.EqualTo(1), Report(result));
    }

    /// <summary>A timed site that takes no bot, which is the least a site can be, so that only its scan is in question.</summary>
    private static string Site(string id, string scan) => $$"""
        { "id": "{{id}}", "label": "{{id}}", "kind": "investigation", "purpose": "", "yields": [], "transitTicks": 10, "workTicks": 20,
          "energyCost": 0, "hazardPermille": 0, "botLimit": 1{{scan}} }
        """;

    private static string Sites(params string[] sites) => $$"""{ "strata": [ {{string.Join(",", sites)}} ] }""";

    [Test]
    public void TheShippedShipWreck_MustBeFound_AndIsGoodForFourHours()
    {
        var wreck = Shipped.Catalog.SitesToFind.First();

        Assert.That(wreck.Id, Is.EqualTo(new StratumId("ship_wreck")));
        Assert.That(wreck.Scan, Is.EqualTo(new SiteScan(14_400)));
        Assert.That(Shipped.Catalog.SitesToFind.Skip(1).Select(s => s.Scan!.After), Is.All.EqualTo(wreck.Id), "nothing else is found before its drones are beaten");
    }

    [Test]
    public void TheShippedComputer_ScansForTenMinutes_AndWaitsForTheStory() =>
        Assert.That(Shipped.Catalog.Computers[0].Scan, Is.EqualTo(new ComputerScan(300, Flag)));

    [Test]
    public void ASiteAndAScanWithNoUnlock_AreRead()
    {
        var result = ContentTree.WithComputer()
            .Write(ContentTree.Strata, Sites(Site("near", string.Empty), Site("far", ", \"scan\": { \"goodForTicks\": 90 }")))
            .Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        Assert.That(result.Catalog!.SitesToFind.Select(s => (s.Id.Value, s.Scan)), Is.EqualTo(new[] { ("far", new SiteScan(90)) }));
        Assert.That(result.Catalog.Computers[0].Scan, Is.EqualTo(new ComputerScan(70)));
    }

    [Test]
    public void ACatalogWithNoSiteToFind_SaysSo() =>
        Assert.That(ContentTree.Valid().Load().Catalog!.SitesToFind, Is.Empty);

    [Test]
    public void AComputerWithNoScan_IsRefused()
    {
        var result = ContentTree.WithComputer().Edit(ContentTree.Computers, ", \"scan\": { \"workTicks\": 70 }", string.Empty).Load();

        AssertOneError(result, ContentTree.Computers, "computers[0].scan", "is required");
    }

    [Test]
    public void AScanOfNoLength_IsRefused()
    {
        var computer = ContentTree.WithComputer().Edit(ContentTree.Computers, "\"workTicks\": 70", "\"workTicks\": 0").Load();
        var site = ContentTree.Valid()
            .Write(ContentTree.Strata, Sites(Site("far", ", \"scan\": { \"goodForTicks\": 0 }")))
            .Load();

        AssertOneError(computer, ContentTree.Computers, "computers[0].scan.workTicks", "has to be positive");
        AssertOneError(site, ContentTree.Strata, "strata[0].scan.goodForTicks", "has to be positive");
    }

    [Test]
    public void AScansUnlockThatIsNoId_IsRefused()
    {
        var result = ContentTree.WithComputer()
            .Edit(ContentTree.Computers, "\"workTicks\": 70", "\"workTicks\": 70, \"unlock\": \"Re Con\"")
            .Load();

        AssertOneError(result, ContentTree.Computers, "computers[0].scan.unlock", "does not match");
    }

    private static string ScanAfter(string site) => $", \"scan\": {{ \"goodForTicks\": 90, \"after\": \"{site}\" }}";

    /// <summary>A site to find above it, so that no two wait for each other and the first scan finds something.</summary>
    [TestCase("gone")]
    [TestCase("near", TestName = "ASiteFoundAfterOneAlwaysThere_IsRefused")]
    [TestCase("far", TestName = "ASiteFoundAfterItself_IsRefused")]
    [TestCase("later", TestName = "ASiteFoundAfterOneBelowIt_IsRefused")]
    public void WhatASiteWaitsFor_IsASiteToFindAboveIt(string after)
    {
        var result = ContentTree.Valid()
            .Write(ContentTree.Strata, Sites(Site("near", string.Empty), Site("far", ScanAfter(after)), Site("later", ", \"scan\": { \"goodForTicks\": 90 }")))
            .Load();

        AssertOneError(result, ContentTree.Strata, "strata[1].scan.after", "is no site above this one that a scan finds");
    }

    /// <summary>Nothing would ever be learned there, so the one behind it would be out of reach for good.</summary>
    [Test]
    public void ASiteFoundAfterOneThatTeachesNothing_IsRefused()
    {
        var result = ContentTree.Valid()
            .Write(ContentTree.Strata, Sites(Site("near", ", \"scan\": { \"goodForTicks\": 90 }"), Site("far", ScanAfter("near"))))
            .Load();

        AssertOneError(result, ContentTree.Strata, "strata[1].scan.after", "no drones that use anything to be found");
    }

    [Test]
    public void AScansFlag_IsOneTheStoryMayRecord()
    {
        var engine = Campaign();

        Assert.That(engine.Execute(new RecordStoryFlag(Flag)).Accepted, Is.True);

        var refused = engine.Execute(new RecordStoryFlag("nothing"));
        Assert.That((refused as CommandRefused)?.Reason, Is.EqualTo("No site or scan waits for 'nothing'."));
        Assert.That(engine.State.StoryFlags, Is.EqualTo(new[] { Flag }));
    }

    [Test]
    public void AFlagOfTheScan_LoadsFromASave()
    {
        var engine = Campaign();
        engine.Execute(new RecordStoryFlag(Flag));

        var result = WorldSave.Read(WorldSave.Write(Shipped.Catalog, engine.State), Shipped.Catalog, Shipped.Scenarios);

        Assert.That(result.Errors, Is.Empty, string.Join("\n", result.Errors));
        Assert.That(result.State!.StoryFlags, Is.EqualTo(new[] { Flag }));
    }

    [Test]
    public void AScan_IsClosedOnlyWhereLocksAreOnAndTheFlagIsMissing()
    {
        var scan = new ComputerScan(600, Flag);

        Assert.That(StoryLock.ClosedBy(scan, true, Array.Empty<string>()), Is.EqualTo(Flag));
        Assert.That(StoryLock.ClosedBy(scan, true, new[] { Flag }), Is.Null);
        Assert.That(StoryLock.ClosedBy(scan, false, Array.Empty<string>()), Is.Null);
        Assert.That(StoryLock.ClosedBy(new ComputerScan(600), true, Array.Empty<string>()), Is.Null, "it waits for nothing");
    }

    [Test]
    public void ATestWorld_MaySayItsComputersScan_AndWhichSiteIsToBeFound()
    {
        var far = new StratumId("far");

        var catalog = new WorldBuilder()
            .Computer(8_000, scanTicks: 40, scanUnlock: Flag)
            .Stratum(far, MissionKind.Investigation, null, Array.Empty<ItemAmount>(), transitTicks: 10, workTicks: 20)
            .Found(far, goodForTicks: 90)
            .Catalog();

        Assert.That(catalog.Computers[0].Scan, Is.EqualTo(new ComputerScan(40, Flag)));
        Assert.That(catalog.SitesToFind.Single().Scan, Is.EqualTo(new SiteScan(90)));
        Assert.That(StoryLock.IsWaitedFor(Flag, catalog), Is.True);
        Assert.That(StoryLock.IsWaitedFor("nothing", catalog), Is.False);
    }

    private static SimulationEngine Campaign() =>
        SimulationEngine.NewGame(Shipped.Catalog, Shipped.Scenarios.Single(s => s.Id == "campaign"));
}
