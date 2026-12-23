using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class MissionReplayTests
{
    private static StratumDefinition SiteOf(MissionState mission) => Vessel.Catalog.Stratum(mission.Site)!;

    /// <summary>
    /// The trip under way flown home, with the moment the live feed read at every tick of it, from
    /// the launch to the landing.
    /// </summary>
    private static (MissionState Home, List<(long Tick, TripMoment Moment)> Live) FlyHome(Vessel vessel)
    {
        var id = vessel.Engine.Snapshot.Missions[^1].Id;
        var live = new List<(long, TripMoment)>();
        while (true)
        {
            var snapshot = vessel.Engine.Snapshot;
            var mission = snapshot.Missions.Single(m => m.Id == id);
            live.Add((snapshot.Tick, TripClock.Of(mission, SiteOf(mission), snapshot.Tick, 0)!));
            if (mission.Phase == MissionPhase.Delivered)
            {
                return (mission, live);
            }

            vessel.Engine.Advance(1);
        }
    }

    private static MissionReplay RiftReplay()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        var (home, _) = FlyHome(vessel);
        return new MissionReplay(home, SiteOf(home));
    }

    private static void AssertReplaysAsItFlew(Vessel vessel)
    {
        var (home, live) = FlyHome(vessel);
        var replay = new MissionReplay(home, SiteOf(home));
        while (replay.Speed != 1)
        {
            replay.NextSpeed();
        }

        foreach (var (tick, moment) in live)
        {
            Assert.That(replay.Tick, Is.EqualTo(tick));
            Assert.That(TripClock.Of(replay.Mission, SiteOf(home), replay.Tick, replay.SubTickPermille), Is.EqualTo(moment),
                $"at tick {tick - home.DepartedAtTick} of the trip");
            replay.Step(1000);
        }

        Assert.That(replay.AtEnd, Is.True, "the replay lands on the tick the craft did");
    }

    [Test]
    public void AFieldTrip_IsReplayedTickForTick_AsItFlew()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);

        AssertReplaysAsItFlew(vessel);
    }

    [Test]
    public void ATimedTrip_IsReplayedTickForTick_AsItFlew()
    {
        var vessel = new Vessel();
        vessel.LaunchToTheDayBehind();

        AssertReplaysAsItFlew(vessel);
    }

    [Test]
    public void AReplayedMission_KeepsTheRunAndCrewItFlewWith()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        var (home, _) = FlyHome(vessel);

        var replay = new MissionReplay(home, SiteOf(home));

        Assert.That(home.Run, Is.Not.Null);
        Assert.That(replay.Mission.Run, Is.SameAs(home.Run));
        Assert.That(replay.Mission.Crew, Is.SameAs(home.Crew));
    }

    [Test]
    public void ASecondAtItsSpeed_IsThatManyTicks()
    {
        var replay = RiftReplay();
        var start = replay.Tick;
        Assert.That(replay.Speed, Is.EqualTo(5), "it opens at the speed the demo flies its trips at");

        replay.Step(1100);

        Assert.That(replay.Tick - start, Is.EqualTo(5));
        Assert.That(replay.SubTickPermille, Is.EqualTo(500));
    }

    [Test]
    public void ThePhaseRecord_IsTheSameOne_UntilThePhaseChanges()
    {
        var replay = RiftReplay();
        var preparing = replay.Mission;

        replay.Step(1000);
        Assert.That(replay.Mission, Is.SameAs(preparing));

        replay.Step(1000);
        Assert.That(replay.Mission.Phase, Is.EqualTo(MissionPhase.Outbound));
    }

    [Test]
    public void Paused_ItStandsStill_AndPlaysOnFromThere()
    {
        var replay = RiftReplay();
        replay.Step(3000);
        var at = replay.Tick;

        replay.TogglePlay();
        replay.Step(3000);
        Assert.That(replay.Playing, Is.False);
        Assert.That(replay.Tick, Is.EqualTo(at));

        replay.TogglePlay();
        replay.Step(1000);
        Assert.That(replay.Tick, Is.EqualTo(at + 5));
    }

    [Test]
    public void AtItsEnd_ItStops_ReadsAsDelivered_AndPlayStartsItAgain()
    {
        var replay = RiftReplay();
        var start = replay.Tick;

        replay.Step(10_000_000);

        Assert.That(replay.AtEnd, Is.True);
        Assert.That(replay.Playing, Is.False);
        Assert.That(replay.Permille, Is.EqualTo(1000));
        Assert.That(replay.Mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(MissionMonitorModel.ReportOf(replay.Mission), Is.Not.Empty, "the report shows as after a landing");

        replay.TogglePlay();

        Assert.That(replay.Playing, Is.True);
        Assert.That(replay.Tick, Is.EqualTo(start));
        Assert.That(replay.Mission.Phase, Is.EqualTo(MissionPhase.Preparing));
    }

    [Test]
    public void AScrubBack_FromTheEnd_ShowsTheMomentAskedFor_AndStandsThere()
    {
        var replay = RiftReplay();
        replay.Step(10_000_000);

        replay.Seek(500);

        Assert.That(replay.Permille, Is.EqualTo(500));
        Assert.That(replay.Mission.Phase, Is.EqualTo(MissionPhase.Working));
        Assert.That(replay.AtEnd, Is.False);
        Assert.That(replay.Playing, Is.False);
    }

    [Test]
    public void AScrub_KeepsItPlaying_AndPastEitherEndIsThatEnd()
    {
        var replay = RiftReplay();

        replay.Seek(300);
        Assert.That(replay.Playing, Is.True);

        replay.Seek(-5);
        Assert.That(replay.Permille, Is.Zero);

        replay.Seek(5000);
        Assert.That(replay.AtEnd, Is.True);
        Assert.That(replay.Playing, Is.False);
    }

    [Test]
    public void TheSpeeds_GoRound_AndTimeATick()
    {
        var replay = RiftReplay();

        var seen = new List<(int, int)>();
        for (var i = 0; i < 4; i++)
        {
            seen.Add((replay.Speed, replay.MsPerTick));
            replay.NextSpeed();
        }

        Assert.That(seen, Is.EqualTo(new[] { (5, 200), (30, 33), (1, 1000), (5, 200) }));
    }

    [Test]
    public void ATripThatIsNotHome_IsRefused()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        var away = vessel.Engine.Snapshot.Missions[^1];

        Assert.That(() => new MissionReplay(away, SiteOf(away)), Throws.ArgumentException);
    }
}
