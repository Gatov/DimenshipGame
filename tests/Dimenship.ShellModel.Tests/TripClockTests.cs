using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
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

        var length = TripClock.TripLength(site, launched.Work);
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
            Assert.That(after.Moment.TripPermille, Is.GreaterThanOrEqualTo(before.Moment.TripPermille), $"tick {after.Tick} sub {after.Sub}");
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
            MissionPhase.Working, 0, 100, Array.Empty<ItemAmount>(), new StorageId("dock_a_hold"),
            SiteWork.Of(Site("native_day_behind"), DockCraftHold));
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
    public void EveryShippedTrip_PlaysInThirtyFiveToFiftyFiveSeconds_AtTheDemoSpeed()
    {
        foreach (var site in Vessel.Catalog.Strata)
        {
            var seconds = (double)TripClock.TripLength(site, SiteWork.Of(site, DockCraftHold)) / MissionPace.DemoSpeed;
            Assert.That(seconds, Is.InRange(35, 55), $"{site.Id}");
        }
    }

    [Test]
    public void TheTripLength_OfASortieSite_CountsItsSorties()
    {
        var rift = Site("shallow_rift");

        Assert.That(TripClock.TripLength(rift, SiteWork.Of(rift, DockCraftHold)), Is.EqualTo(210));
        Assert.That(TripClock.TripLength(rift, SiteWork.Of(rift, craftHold: 4_000_000)), Is.EqualTo(10 + 40 + 2 * 40),
            "a smaller hold is fewer sorties and a shorter trip");
    }

    [Test]
    public void TwoBotsToTheRift_WorkEightyTicks_AndTheTripIsOneHundredThirty()
    {
        var rift = Site("shallow_rift");

        Assert.That(TripClock.TripLength(rift, SiteWork.Of(rift, DockCraftHold, bots: 2)), Is.EqualTo(130),
            "two bots fly the four sorties in two rounds");
    }

    private static long? DockCraftHold => Vessel.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!.CraftHold;
}
