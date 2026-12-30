using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class TripClockTests
{
    private static readonly StratumId DayBehind = new("native_day_behind");

    private static StratumDefinition Site(string id) => Vessel.Catalog.Strata.Single(s => s.Id.Value == id);

    private static MissionState TheTrip(Vessel vessel) => vessel.Engine.Snapshot.Missions.Single();

    private static bool Landed(MissionState m) => m.Phase is MissionPhase.Unloading or MissionPhase.Delivered;

    /// <summary>One tick at a time from the launch to the landing, each snapshot's moment at each sub-tick given.</summary>
    private static List<(long Tick, MissionState Mission, TripMoment Moment, int Sub)> Fly(Vessel vessel, params int[] subs)
    {
        var site = Site("native_day_behind");
        var seen = new List<(long, MissionState, TripMoment, int)>();
        for (var i = 0; i < 1_000; i++)
        {
            var snapshot = vessel.Engine.Snapshot;
            var mission = TheTrip(vessel);
            foreach (var sub in subs)
                seen.Add((snapshot.Tick, mission, TripClock.Of(mission, site, snapshot.Tick, sub)!, sub));
            if (Landed(mission))
                return seen;
            vessel.Engine.Advance(1);
        }

        Assert.Fail("the craft never landed");
        return seen;
    }

    [Test]
    public void TheTrip_ReachesAThousand_OnTheTickItLands()
    {
        var vessel = new Vessel();
        vessel.LaunchToTheDayBehind();
        var site = Site("native_day_behind");
        var launched = TheTrip(vessel);

        // The trip is measured from DepartedAtTick, so that has to be the tick of the launch.
        Assert.That(launched.DepartedAtTick, Is.EqualTo(vessel.Engine.Snapshot.Tick));
        Assert.That(launched.Phase, Is.EqualTo(MissionPhase.Preparing));

        var length = TripClock.TripLength(site, launched.Work!);
        for (var i = 0; i < 1_000; i++)
        {
            var snapshot = vessel.Engine.Snapshot;
            var mission = TheTrip(vessel);
            var moment = TripClock.Of(mission, site, snapshot.Tick, 0)!;
            if (Landed(mission))
            {
                Assert.That(snapshot.Tick - launched.DepartedAtTick, Is.EqualTo(length));
                Assert.That(moment.TripPermille, Is.EqualTo(1000));
                return;
            }

            Assert.That(moment.TripPermille, Is.LessThan(1000), $"tick {snapshot.Tick}");
            vessel.Engine.Advance(1);
        }

        Assert.Fail("the craft never landed");
    }

    [Test]
    public void TheMoment_NeverGoesBackward_AsTicksAndSubTicksAdvance()
    {
        var vessel = new Vessel();
        vessel.LaunchToTheDayBehind();
        var moments = Fly(vessel, 0, 250, 999);

        for (var i = 1; i < moments.Count; i++)
        {
            var (before, after) = (moments[i - 1], moments[i]);
            Assert.That(after.Moment.TripPermille, Is.GreaterThanOrEqualTo(before.Moment.TripPermille!.Value), $"tick {after.Tick} sub {after.Sub}");
            if (after.Moment.Phase == before.Moment.Phase)
                Assert.That(after.Moment.PhasePermille, Is.GreaterThanOrEqualTo(before.Moment.PhasePermille), $"tick {after.Tick} sub {after.Sub}");
        }
    }

    [Test]
    public void APhase_StartsAtZero_AndEndsAtAThousand()
    {
        var vessel = new Vessel();
        vessel.LaunchToTheDayBehind();
        var moments = Fly(vessel, 0, 999);

        var firstOutbound = moments.First(m => m.Moment.Phase == MissionPhase.Outbound && m.Sub == 0);
        Assert.That(firstOutbound.Moment.PhasePermille, Is.EqualTo(0));

        var lastBeforeWorking = moments.Last(m => m.Moment.Phase == MissionPhase.Outbound && m.Sub == 999);
        Assert.That(lastBeforeWorking.Moment.PhasePermille, Is.GreaterThanOrEqualTo(990));
    }

    /// <summary>
    /// The craft has seen nothing until it is there, so until then the clock counts to the site and says nothing of the
    /// whole trip (seeded rock field spec, Decision 9). From arrival it is the exact time home, to the tick it lands.
    /// </summary>
    [Test]
    public void BeforeArrival_TheCountdownIsToTheSite_AndAfterItHome()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        var engine = vessel.Engine;
        var rift = Site("shallow_rift");
        var departed = TheTrip(vessel).DepartedAtTick;
        const long wayOut = 30;

        MissionState lastOut = TheTrip(vessel);
        for (var tick = 0L; tick < wayOut; tick++)
        {
            lastOut = TheTrip(vessel);
            var moment = TripClock.Of(lastOut, rift, departed + tick, 0)!;
            Assert.That(TripClock.Countdown(lastOut, rift, engine.Snapshot.Tick), Is.EqualTo(new TripCountdown(Home: false, wayOut - tick)));
            Assert.That(moment.TripPermille, Is.Null, $"tick {tick}: a share of the trip would tell its length");
            Assert.That(moment.OutPermille, Is.EqualTo(tick * 1000 / wayOut));
            Assert.That(moment.BarPermille, Is.EqualTo(moment.OutPermille));
            Assert.That(moment.FieldSeen, Is.False);
            engine.Advance(1);
        }

        Assert.That(TripClock.Countdown(lastOut, rift, departed + wayOut), Is.EqualTo(new TripCountdown(Home: false, 0)), "it runs out as the craft arrives");
        Assert.That(TheTrip(vessel).Phase, Is.EqualTo(MissionPhase.Working));
        var length = TripClock.TripLength(rift, TheTrip(vessel).Work!);

        for (var tick = wayOut; tick < length; tick++)
        {
            var moment = TripClock.Of(TheTrip(vessel), rift, engine.Snapshot.Tick, 0)!;
            Assert.That(TripClock.Countdown(TheTrip(vessel), rift, engine.Snapshot.Tick), Is.EqualTo(new TripCountdown(Home: true, length - tick)));
            Assert.That(moment.TripPermille, Is.EqualTo(tick * 1000 / length));
            Assert.That((moment.OutPermille, moment.BarPermille), Is.EqualTo((1000, moment.TripPermille!.Value)));
            Assert.That(moment.FieldSeen, Is.True);
            engine.Advance(1);
        }

        Assert.That(TheTrip(vessel).Phase, Is.EqualTo(MissionPhase.Delivered), "home on the tick it said");
        Assert.That(TripClock.Countdown(TheTrip(vessel), rift, engine.Snapshot.Tick), Is.Null, "and nothing left to count");
    }

    /// <summary>A timed site is known from the launch, so its trip is measured whole from the launch.</summary>
    [Test]
    public void ATimedTrip_CountsHome_FromTheLaunch()
    {
        var vessel = new Vessel();
        vessel.LaunchToTheDayBehind();
        var site = Site("native_day_behind");
        var length = TripClock.TripLength(site, TheTrip(vessel).Work!);

        foreach (var (tick, mission, moment, _) in Fly(vessel, 0).Where(m => !Landed(m.Mission)))
        {
            Assert.That(TripClock.Countdown(mission, site, tick), Is.EqualTo(new TripCountdown(Home: true, length - (tick - mission.DepartedAtTick))));
            Assert.That(moment.TripPermille, Is.Not.Null);
        }
    }

    [Test]
    public void ACancelledFieldTrip_CountsDownToNothing_AndHasNoMoment()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        vessel.Engine.Advance(4);
        Assert.That(vessel.Engine.Execute(new CancelExpedition(TheTrip(vessel).Id)), Is.InstanceOf<CommandAccepted>());

        var cancelled = TheTrip(vessel);
        Assert.That(TripClock.Countdown(cancelled, Site("shallow_rift"), vessel.Engine.Snapshot.Tick), Is.Null);
        Assert.That(TripClock.Of(cancelled, Site("shallow_rift"), vessel.Engine.Snapshot.Tick, 0), Is.Null);
        Assert.That(MissionMonitorModel.ReportOf(cancelled, vessel.Engine.Snapshot, Vessel.Catalog), Is.Empty);
    }

    [Test]
    public void ACancelledTrip_HasNoMoment_AndIsNotOnScreen()
    {
        var vessel = new Vessel();
        vessel.LaunchToTheDayBehind();
        var mission = TheTrip(vessel);

        Assert.That(vessel.Engine.Execute(new CancelExpedition(mission.Id)), Is.InstanceOf<CommandAccepted>());

        var cancelled = TheTrip(vessel);
        Assert.That(cancelled.Phase, Is.EqualTo(MissionPhase.Cancelled));
        Assert.That(TripClock.Of(cancelled, Site("native_day_behind"), vessel.Engine.Snapshot.Tick, 0), Is.Null);
        Assert.That(TripOnScreen.Pick(vessel.Engine.Snapshot, new[] { DayBehind }), Is.Null);
    }

    [Test]
    public void ADeliveredTrip_IsNotOnScreen()
    {
        var vessel = new Vessel();
        vessel.LaunchToTheDayBehind();
        Fly(vessel, 0);

        Assert.That(TheTrip(vessel).Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(TripOnScreen.Pick(vessel.Engine.Snapshot, new[] { DayBehind }), Is.Null);
    }

    [Test]
    public void OnScreen_IsTheNewestTripUnderWay_AtASiteWithAScene()
    {
        var vessel = new Vessel();
        var template = new MissionState(new MissionId(3), DayBehind, new ExecutorId("dock_a"), MissionKind.Investigation,
            MissionPhase.Working, 0, 100, Array.Empty<ItemAmount>(), new[] { 1 }, new StorageId("dock_a_hold"),
            SiteWork.Of(Site("native_day_behind"), null));
        var rift = new StratumId("shallow_rift");
        var snapshot = vessel.Engine.Snapshot with
        {
            Missions = new[]
            {
                template,
                template with { Id = new MissionId(5), Phase = MissionPhase.Outbound },
                template with { Id = new MissionId(7), Site = rift },
                template with { Id = new MissionId(9), Phase = MissionPhase.Delivered },
            },
        };

        Assert.That(TripOnScreen.Pick(snapshot, new[] { DayBehind })!.Id, Is.EqualTo(new MissionId(5)));
        Assert.That(TripOnScreen.Pick(snapshot, new[] { DayBehind, rift })!.Id, Is.EqualTo(new MissionId(7)));
        Assert.That(TripOnScreen.Pick(snapshot, new[] { new StratumId("elsewhere") }), Is.Null);
    }

    [Test]
    public void EveryTimedTrip_PlaysInThirtyFiveToFiftyFiveSeconds_AtTheDemoSpeed()
    {
        var timed = Vessel.Catalog.Strata.Where(s => s.Field is null).ToList();
        Assert.That(timed, Is.Not.Empty);

        foreach (var site in timed)
            Assert.That(Seconds(site, SiteWork.Of(site, null)), Is.InRange(35, 55), $"{site.Id}");
    }

    /// <summary>
    /// A field's trip is as long as its rocks and its programs make it, so it is the middle one that is held to the window
    /// and not each: a lone bot sent to a poor field plays for longer, and that is the player's to mend.
    /// </summary>
    [TestCase(1)]
    [TestCase(2)]
    public void TheTypicalTrip_PlaysInThirtyFiveToFiftyFiveSeconds(int bots)
    {
        var seconds = Enumerable.Range(1, 200).Select(seed => RiftSeconds(Runs.Of(bots, seed: (ulong)seed))).Order().ToList();

        Assert.That(seconds[100], Is.InRange(35, 55));
    }

    /// <summary>
    /// The two trips the demo flies, on the fields every new game meets first and second: one bot, then two on Nearest Rock
    /// or on the program the lesson after the demo ends with. The numbers are the plan's model's.
    /// </summary>
    [Test]
    public void TheDemosOwnTrips_PlayInThirtyFiveToFiftyFiveSeconds()
    {
        var random = new Vessel().Engine.State.Random;
        var (first, second) = (random.Next(RngDomain.Mission), random.Next(RngDomain.Mission));
        var trips = new[] { Runs.Of(1, seed: first), Runs.Of(2, seed: second), Runs.Of(2, Runs.FreeFirst, second) };

        Assert.That(trips.Select(run => TripClock.TripLength(Site("shallow_rift"), Work(run))), Is.EqualTo(new long[] { 267, 217, 192 }));
        Assert.That(trips.Select(RiftSeconds), Is.All.InRange(35, 55));
    }

    [Test]
    public void TheTripLength_OfAField_IsTheRunsWork()
    {
        var run = Runs.Of(1);

        Assert.That(TripClock.TripLength(Site("shallow_rift"), Work(run)), Is.EqualTo(SimulationEngine.LaunchPreparationTicks + (2 * 20) + run.WorkTicks));
    }

    private static double RiftSeconds(FieldRun run) => Seconds(Site("shallow_rift"), Work(run));

    private static double Seconds(StratumDefinition site, SiteWork work) => (double)TripClock.TripLength(site, work) / MissionPace.DemoSpeed;

    private static SiteWork Work(FieldRun run) => SiteWork.Of(Site("shallow_rift"), run);
}
