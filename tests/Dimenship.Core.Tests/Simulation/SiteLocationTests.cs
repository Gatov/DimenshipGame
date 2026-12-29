using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// What a location a scan found is worth
/// (<c>docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md</c>, Decisions 6 and 8): one trip, while it is in date. Played on
/// <see cref="ShippedFight"/>'s content with one of its sites made the one to find, under the shipped site's label, since the sentences are the
/// player's.
/// </summary>
public class SiteLocationTests
{
    private const long ScanTicks = 5;
    private const long GoodFor = 100;
    private const string NotFound = "The Ship Wreck has not been found. Scan for it on Central Computing.";
    private const string Taken = "A craft is already on its way to the Ship Wreck.";
    private const string Used = "The coordinates of the Ship Wreck are used. Scan again.";
    private const string Obsolete = "The coordinates of the Ship Wreck are obsolete. Scan again.";

    private static readonly BotId First = new(1);
    private static readonly BotId Second = new(2);
    private static readonly BotId Miner = new(3);

    /// <summary>Both pads, two fighters and a miner, where <paramref name="site"/> has to be found and nothing has been.</summary>
    private static SimulationEngine Vessel(StratumId site, long goodFor = GoodFor)
    {
        var fight = ShippedFight.Catalog;
        var catalog = fight with
        {
            Strata = fight.Strata.Select(s => s.Id == site ? s with { Label = "Ship Wreck", Scan = new SiteScan(goodFor) } : s).ToList(),
            Computers = fight.Computers.Select(c => c with { Scan = c.Scan with { WorkTicks = ScanTicks } }).ToList(),
        };
        var state = ScenarioSeeder.Seed(catalog, Shipped.StockedVessel);
        foreach (var pad in state.Vessel.Facilities.Where(f => f.Id == DockA || f.Id == DockB))
        {
            pad.Built = true;
        }

        foreach (var build in new[] { ShippedFight.Fighter, ShippedFight.Fighter, ShippedFight.Miner })
        {
            Roster.Put(state, catalog, Hangar, build);
        }

        return new SimulationEngine(catalog, state);
    }

    /// <summary>The same with the site found by a scan, on the tick just played.</summary>
    private static SimulationEngine Found(StratumId site, long goodFor = GoodFor)
    {
        var engine = Vessel(site, goodFor);
        Scan(engine);
        return engine;
    }

    private static void Scan(SimulationEngine engine)
    {
        Accepted(engine, new StartScan());
        engine.Advance(ScanTicks);
        Assert.That(engine.State.Vessel.Computer!.Found!.FoundAtTick, Is.EqualTo(engine.State.Clock.Tick), "fixture: the scan stood still");
    }

    private static void Accepted(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    private static string? Refusal(SimulationEngine engine, Command command) => (engine.Execute(command) as CommandRefused)?.Reason;

    private static LaunchExpedition To(StratumId site, ExecutorId pad, BotId bot) => new(pad, site, new[] { bot });

    private static LocationStanding? Standing(SimulationEngine engine) => engine.Snapshot.Location?.Standing;

    /// <summary>The ticks a location was said to be obsolete on.</summary>
    private static long[] Said(SimulationEngine engine) =>
        engine.State.Journal.Events.Where(e => e.Code == EventCode.LocationObsolete).Select(e => e.Tick).ToArray();

    private static Mission Fly(SimulationEngine engine)
    {
        var trip = engine.State.Missions.Missions[^1];
        for (var tick = 0; trip.IsUnderWay; tick++)
        {
            Assert.That(tick, Is.LessThan(2_000), "the craft never came home");
            engine.Advance(1);
        }

        return trip;
    }

    [Test]
    public void ASiteNobodyFound_IsRefused()
    {
        var engine = Vessel(ShippedFight.Skirmish);
        Assert.That(engine.Snapshot.Location, Is.Null);

        Assert.That(Refusal(engine, To(ShippedFight.Skirmish, DockA, First)), Is.EqualTo(NotFound));
        Assert.That(engine.State.Missions.Missions, Is.Empty);

        var elsewhere = new LocationReading(ShippedFight.Nest, 0, GoodFor, LocationStanding.Good);
        Assert.That(SiteLocation.Refusal(engine.Catalog.Stratum(ShippedFight.Skirmish)!, elsewhere), Is.EqualTo(NotFound), "a find elsewhere is no find here");
    }

    /// <summary>The pad's own busy craft is not what is told, since the other pad's answer would then differ.</summary>
    [Test]
    public void ALaunch_TakesTheLocation_FromTheOtherPadToo()
    {
        var engine = Found(ShippedFight.Skirmish);
        Assert.That(Standing(engine), Is.EqualTo(LocationStanding.Good));

        Accepted(engine, To(ShippedFight.Skirmish, DockA, First));

        Assert.That(Standing(engine), Is.EqualTo(LocationStanding.Taken), "launched on the very tick of the find, and while paused");
        Assert.That(Refusal(engine, To(ShippedFight.Skirmish, DockB, Second)), Is.EqualTo(Taken));
        Assert.That(Refusal(engine, To(ShippedFight.Skirmish, DockA, Second)), Is.EqualTo(Taken));
    }

    [Test]
    public void ATripThatIsOver_HasUsedIt_HomeOrLost()
    {
        foreach (var (site, end) in new[] { (ShippedFight.Skirmish, MissionPhase.Delivered), (ShippedFight.Nest, MissionPhase.Lost) })
        {
            var engine = Found(site, goodFor: 5_000);
            Accepted(engine, To(site, DockA, First));

            Assert.That(Fly(engine).Phase, Is.EqualTo(end), "fixture");

            Assert.That(Standing(engine), Is.EqualTo(LocationStanding.Used), $"{end}");
            Assert.That(Refusal(engine, To(site, DockB, Second)), Is.EqualTo(Used), $"{end}");
        }
    }

    [Test]
    public void ItIsGood_UntilItsLastTick_AndObsoleteOnTheNext()
    {
        var engine = Found(ShippedFight.Skirmish);
        var found = engine.State.Clock.Tick;

        engine.Advance(GoodFor - 1);
        Assert.That(
            engine.Snapshot.Location, Is.EqualTo(new LocationReading(ShippedFight.Skirmish, found, found + GoodFor, LocationStanding.Good)));

        engine.Advance(1);
        Assert.That(Standing(engine), Is.EqualTo(LocationStanding.Obsolete));
        Assert.That(Refusal(engine, To(ShippedFight.Skirmish, DockA, First)), Is.EqualTo(Obsolete));
    }

    [Test]
    public void ALaunchCalledBack_GivesItBack()
    {
        var engine = Found(ShippedFight.Skirmish);
        Accepted(engine, To(ShippedFight.Skirmish, DockA, First));
        engine.Advance(3);

        Accepted(engine, new CancelExpedition(engine.State.Missions.Missions[^1].Id));

        Assert.That(Standing(engine), Is.EqualTo(LocationStanding.Good));
        Accepted(engine, To(ShippedFight.Skirmish, DockB, First));
    }

    [Test]
    public void ALaunchCalledBack_AfterItsTimeRanOut_LeavesItObsolete()
    {
        var engine = Found(ShippedFight.Skirmish);
        engine.Advance(GoodFor - 1);
        Accepted(engine, To(ShippedFight.Skirmish, DockA, First));
        engine.Advance(3);
        Assert.That(Standing(engine), Is.EqualTo(LocationStanding.Taken), "fixture");

        Accepted(engine, new CancelExpedition(engine.State.Missions.Missions[^1].Id));

        Assert.That(Standing(engine), Is.EqualTo(LocationStanding.Obsolete));
        Assert.That(Refusal(engine, To(ShippedFight.Skirmish, DockA, First)), Is.EqualTo(Obsolete));
    }

    /// <summary>One launched at once and one on the last good tick, which still prepares when the time runs out.</summary>
    [Test]
    public void ACraftAlreadyLaunched_FliesItsTrip_ThoughTheTimeRunsOut()
    {
        foreach (var (wait, phase) in new[] { (0L, MissionPhase.Working), (GoodFor - 1, MissionPhase.Preparing) })
        {
            var engine = Found(ShippedFight.Skirmish);
            var found = engine.State.Clock.Tick;
            engine.Advance(wait);
            Accepted(engine, To(ShippedFight.Skirmish, DockA, First));

            engine.Advance(found + GoodFor - engine.State.Clock.Tick);
            Assert.That(engine.State.Missions.Missions[^1].Phase, Is.EqualTo(phase), "fixture: where it is as the time runs out");
            Assert.That(Standing(engine), Is.EqualTo(LocationStanding.Taken));

            Assert.That(Fly(engine).Phase, Is.EqualTo(MissionPhase.Delivered));
            Assert.That(engine.State.Bots.Bots.Single(b => b.Id == First).Hangar, Is.EqualTo((StorageId?)Hangar));
        }
    }

    [Test]
    public void ANewFind_WhileACraftIsAway_IsGood_AndThatTripsEndDoesNotUseIt()
    {
        var engine = Found(ShippedFight.Skirmish, goodFor: 5_000);
        Accepted(engine, To(ShippedFight.Skirmish, DockA, First));

        Scan(engine);
        Assert.That(engine.State.Missions.Missions[^1].IsUnderWay, Is.True, "fixture");
        Assert.That(Standing(engine), Is.EqualTo(LocationStanding.Good));

        Fly(engine);
        Assert.That(Standing(engine), Is.EqualTo(LocationStanding.Good));
        Accepted(engine, To(ShippedFight.Skirmish, DockB, Second));
        Assert.That(Standing(engine), Is.EqualTo(LocationStanding.Taken));
    }

    [Test]
    public void AnUnusedLocation_IsSaidToBeObsoleteOnce_AndAUsedOneNever()
    {
        var unused = Found(ShippedFight.Skirmish);
        var found = unused.State.Clock.Tick;
        unused.Advance(GoodFor - 1);
        Assert.That(Said(unused), Is.Empty);
        unused.Advance(20);
        Assert.That(Said(unused), Is.EqualTo(new[] { found + GoodFor }));
        var told = unused.State.Journal.Events.Single(e => e.Code == EventCode.LocationObsolete);
        Assert.That((told.Category, told.Subject), Is.EqualTo((EventCategory.Planning, ShippedFight.Skirmish.Value)));

        var used = Found(ShippedFight.Skirmish);
        Accepted(used, To(ShippedFight.Skirmish, DockA, First));
        Fly(used);
        used.Advance(20);
        Assert.That(used.State.Clock.Tick, Is.GreaterThan(used.Snapshot.Location!.ExpiresAtTick), "fixture");
        Assert.That(Standing(used), Is.EqualTo(LocationStanding.Used));
        Assert.That(Said(used), Is.Empty);
    }

    /// <summary>The old one is no longer held, so a line about it would be read as one about the find beside it.</summary>
    [Test]
    public void AFindOnTheTickTheOldOneRunsOut_TakesItsPlace_AndNothingIsSaidOfTheOld()
    {
        var engine = Found(ShippedFight.Skirmish);
        engine.Advance(GoodFor - ScanTicks);

        Scan(engine);

        Assert.That(Standing(engine), Is.EqualTo(LocationStanding.Good));
        Assert.That(Said(engine), Is.Empty);
    }

    [Test]
    public void SavedAndLoadedOnItsLastTick_ItGoesObsoleteOnTheSameOne()
    {
        var whole = Found(ShippedFight.Skirmish);
        whole.Advance(GoodFor - 1);
        var read = WorldSave.Read(WorldSave.Write(whole.Catalog, whole.State), whole.Catalog, new[] { Shipped.StockedVessel });
        Assert.That(read.Errors, Is.Empty, string.Join("\n", read.Errors));
        var loaded = new SimulationEngine(whole.Catalog, read.State!);
        Assert.That(loaded.Snapshot.Location, Is.EqualTo(whole.Snapshot.Location));

        whole.Advance(5);
        loaded.Advance(5);

        Assert.That(Said(loaded), Has.Length.EqualTo(1));
        Assert.That(WorldSave.Write(loaded.Catalog, loaded.State), Is.EqualTo(WorldSave.Write(whole.Catalog, whole.State)));
    }

    [Test]
    public void ASiteWithNoScan_NeedsNoLocation()
    {
        var engine = Vessel(ShippedFight.Skirmish);
        Assert.That(engine.Snapshot.Location, Is.Null, "fixture");

        Accepted(engine, To(ShallowRift, DockA, Miner));
    }

    /// <summary>A player sent to scan for a site the story keeps closed would find it and still be refused.</summary>
    [Test]
    public void AStoryLock_IsToldBeforeAMissingLocation()
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.StockedVessel with { StoryLocks = true });
        state.Vessel.Facilities.Single(f => f.Id == DockA).Built = true;
        var engine = new SimulationEngine(Shipped.Catalog, state);
        var launch = To(new StratumId("ship_wreck"), DockA, First);

        Assert.That(Refusal(engine, launch), Is.EqualTo("Ship Wreck is closed until the story reaches it."));
        Accepted(engine, new RecordStoryFlag("ship_wreck"));
        Assert.That(Refusal(engine, launch), Is.EqualTo(NotFound));
    }
}
