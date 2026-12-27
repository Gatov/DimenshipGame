using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Simulation;
using Dimenship.ShellModel.Demo;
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
        var home = Missions.HomeFromTheRift(new Vessel());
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
            var replayed = TripClock.Of(replay.Mission, SiteOf(home), replay.Tick, replay.SubTickPermille)!;

            // The one thing a replay says that the live trip did not: how long it all is, before the craft had seen it.
            Assert.That(replayed with { TripPermille = moment.TripPermille }, Is.EqualTo(moment), $"at tick {tick - home.DepartedAtTick} of the trip");
            Assert.That(replayed.TripPermille, moment.TripPermille is { } known ? Is.EqualTo(known) : Is.Not.Null);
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

    /// <summary>
    /// The trip is grown again from its seed after a load and again for a replay, so what is drawn then is what was drawn:
    /// each bot's place, and what is left of every rock, at every tick (seeded rock field spec, Decision 1). It is saved
    /// and loaded half way out among the rocks, and another trip flies between, on another field.
    /// </summary>
    [Test]
    public void ATripReplayed_IsTheTripFlown()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        var engine = vessel.Engine;
        var id = engine.Snapshot.Missions[^1].Id;
        var live = new List<(StagePose Pose, string Rocks)>();
        MissionState Mission() => engine.Snapshot.Missions.Single(m => m.Id == id);
        while (Mission().Phase != MissionPhase.Delivered)
        {
            // Before arrival there is no run to draw: the craft flies alone.
            if (Mission().Run is not null)
                live.Add(Drawn(Mission(), engine.Snapshot.Tick));
            if (live.Count == 70)
            {
                Assert.That(Mission().Phase, Is.EqualTo(MissionPhase.Working), "fixture");
                var read = WorldSave.Read(WorldSave.Write(Vessel.Catalog, engine.State), Vessel.Catalog, new[] { Vessel.Scenario, Vessel.Campaign });
                Assert.That(read.Errors, Is.Empty);
                engine = new SimulationEngine(Vessel.Catalog, read.State!);
            }

            engine.Advance(1);
        }

        Assert.That(engine.Execute(new UnloadPad(new ExecutorId("dock_a"))), Is.InstanceOf<CommandAccepted>());
        engine.Advance(1_000);
        var launch = engine.Execute(Launches.Of(engine, new ExecutorId("dock_a"), Missions.Rift));
        Assert.That(launch, Is.InstanceOf<CommandAccepted>(), (launch as CommandRefused)?.Reason);
        Missions.AdvanceUntilAllHome(engine);
        Assert.That(engine.Snapshot.Missions[^1].Run!.Rocks, Is.Not.EqualTo(Mission().Run!.Rocks), "another trip, another field");

        var replay = new MissionReplay(Mission(), SiteOf(Mission()));
        while (replay.Speed != 1)
            replay.NextSpeed();
        replay.Step((SimulationEngine.LaunchPreparationTicks + SiteOf(Mission()).TransitTicks) * 1000);
        foreach (var (pose, rocks) in live)
        {
            Assert.That(Drawn(replay.Mission, replay.Tick), Is.EqualTo((pose, rocks)), $"at tick {replay.Tick - Mission().DepartedAtTick} of the trip");
            replay.Step(1000);
        }

        static (StagePose, string) Drawn(MissionState mission, long tick)
        {
            var moment = TripClock.Of(mission, SiteOf(mission), tick, 0)!;
            var sub = TripClock.PhaseSubPermille(mission, SiteOf(mission), tick, 0);
            var run = mission.Run!;
            var rift = DemoTimelines.Rift(run);
            var at = rift.WorkAt(moment, sub);
            if (moment.Phase == MissionPhase.Working)
                Assert.That(at, Is.EqualTo(TripClock.PhaseMilliTicks(mission, SiteOf(mission), tick, 0)));
            return (StagePose.At(moment, rift, CraftShift.Of(moment), sub),
                string.Join(" ", Enumerable.Range(1, run.Rocks.Count).Select(k => run.Left(k, at))));
        }
    }

    /// <summary>
    /// A replay is of a trip that is home, so its length and the way home are told from its first moment, where the live
    /// trip told neither; its rocks still wait for the craft, as they did (seeded rock field spec, Decision 9).
    /// </summary>
    [Test]
    public void AReplay_KnowsItsLengthFromTheStart()
    {
        var home = Missions.HomeFromTheRift(new Vessel());
        var site = SiteOf(home);
        var replay = new MissionReplay(home, site);
        var length = TripClock.TripLength(site, home.Work!);

        var first = TripClock.Of(replay.Mission, site, replay.Tick, 0)!;
        Assert.That(first.TripPermille, Is.Zero);
        Assert.That(TripClock.Countdown(replay.Mission, site, replay.Tick), Is.EqualTo(new TripCountdown(Home: true, length)));
        Assert.That(replay.Mission.Run, Is.Not.Null, "the run is known");
        Assert.That(first.FieldSeen, Is.False, "and its rocks are not there yet");

        while (replay.Speed != 1)
            replay.NextSpeed();
        replay.Step((SimulationEngine.LaunchPreparationTicks + site.TransitTicks) * 1000);
        Assert.That(TripClock.Of(replay.Mission, site, replay.Tick, 0)!.FieldSeen, Is.True, "until the craft is");
        Assert.That(TripClock.Countdown(replay.Mission, site, replay.Tick),
            Is.EqualTo(new TripCountdown(Home: true, home.Work!.WorkTicks + site.TransitTicks)));
    }

    [Test]
    public void AReplayedMission_KeepsTheRunAndCrewItFlewWith()
    {
        var home = Missions.HomeFromTheRift(new Vessel());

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
        var vessel = new Vessel();
        var home = Missions.HomeFromTheRift(vessel);
        var replay = new MissionReplay(home, SiteOf(home));
        var start = replay.Tick;

        replay.Step(10_000_000);

        Assert.That(replay.AtEnd, Is.True);
        Assert.That(replay.Playing, Is.False);
        Assert.That(replay.Permille, Is.EqualTo(1000));
        Assert.That(replay.Mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(MissionMonitorModel.ReportOf(replay.Mission, vessel.Engine.Snapshot), Is.Not.Empty, "the report shows as after a landing");
        Assert.That(MissionMonitorModel.ReportOf(replay.Mission, vessel.Engine.Snapshot),
            Is.EqualTo(MissionMonitorModel.ReportOf(home, vessel.Engine.Snapshot)), "and names the same bots");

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
    public void AReplayOfATripFlownUnderTodaysRules_SaysNothing()
    {
        var vessel = new Vessel();
        var home = Missions.HomeFromTheRift(vessel);

        var replay = new MissionReplay(home, SiteOf(home));

        Assert.That(home.DockedAtTick, Is.Not.Null, "fixture: the trip says when it docked");
        Assert.That(replay.Length, Is.EqualTo(home.DockedAtTick - home.DepartedAtTick), "launch to landing, as it flew");
        Assert.That(replay.UnderNewerRules, Is.False);
    }

    /// <summary>
    /// A trip is worked out again with today's catalog, so one flown before a retune replays at another length than it
    /// took. The docking tick is the one thing the save still holds of the trip as it was.
    /// </summary>
    [TestCase(7)]
    [TestCase(-7)]
    public void AReplayWhoseLengthDiffersFromItsDocking_SaysSo(int moved)
    {
        var home = Missions.HomeFromTheRift(new Vessel());
        var flownUnderOtherRules = home with { DockedAtTick = home.DockedAtTick + moved };

        var replay = new MissionReplay(flownUnderOtherRules, SiteOf(home));

        Assert.That(replay.UnderNewerRules, Is.True);
        Assert.That(replay.Length, Is.EqualTo(home.DockedAtTick - home.DepartedAtTick), "and it plays the trip as it flies today");
    }

    [Test]
    public void ASimulation_NeverSaysSo()
    {
        var vessel = new Vessel();
        Missions.HomeFromTheRift(vessel);
        var field = PastFields.Of(vessel.Engine.Snapshot, Vessel.Catalog)[0];
        var trip = SimulatedTrip.Fly(field, SimulatedTrip.AsFlown(field).Select(c => c with { Program = Runs.SpreadOut }).ToList(), Vessel.Catalog);

        var replay = new MissionReplay(trip.Mission, field.Site);

        Assert.That(trip.Mission.DockedAtTick, Is.Null, "a simulation never docked anywhere");
        Assert.That(replay.Length, Is.EqualTo(trip.Ticks));
        Assert.That(replay.UnderNewerRules, Is.False);
    }

    [Test]
    public void SeekTick_GoesToThatTickExactly()
    {
        var home = Missions.HomeFromTheRift(new Vessel());
        var replay = new MissionReplay(home, SiteOf(home));
        replay.Step(777);

        foreach (var ticks in new long[] { 0, 1, 37, replay.Length - 1 })
        {
            replay.SeekTick(ticks);

            Assert.That(replay.Tick, Is.EqualTo(home.DepartedAtTick + ticks));
            Assert.That(replay.SubTickPermille, Is.Zero, $"{ticks} ticks from the launch, and no part of the next");
            Assert.That(replay.Playing, Is.True, "it keeps playing or standing as it was, as a scrub does");
        }
    }

    [Test]
    public void SeekTick_IsClampedToTheTrip()
    {
        var home = Missions.HomeFromTheRift(new Vessel());
        var replay = new MissionReplay(home, SiteOf(home));

        replay.SeekTick(-5);
        Assert.That(replay.Tick, Is.EqualTo(home.DepartedAtTick));
        Assert.That(replay.Permille, Is.Zero);

        replay.SeekTick(replay.Length + 100);
        Assert.That(replay.AtEnd, Is.True);
        Assert.That(replay.Tick, Is.EqualTo(home.DepartedAtTick + replay.Length));
        Assert.That(replay.Playing, Is.False);
    }

    /// <summary>A press on a mark or on a line of the report: the replay goes to the moment and stands there.</summary>
    [Test]
    public void HeldAtAMoment_ItStandsThere_AndPlayRunsItOn()
    {
        var home = Missions.HomeFromTheRift(new Vessel());
        var replay = new MissionReplay(home, SiteOf(home));

        replay.SeekTick(37);
        replay.Hold();
        replay.Step(5_000);

        Assert.That(replay.Playing, Is.False);
        Assert.That(replay.TicksFromLaunch, Is.EqualTo(37));

        replay.Hold();
        Assert.That(replay.Playing, Is.False, "held twice is held");

        replay.TogglePlay();
        replay.Step(1_000);

        Assert.That(replay.Playing, Is.True);
        Assert.That(replay.TicksFromLaunch, Is.EqualTo(37 + replay.Speed), "from where it stood");
    }

    [Test]
    public void TheTicksFromItsLaunch_AreWhatSeekTickTakes()
    {
        var home = Missions.HomeFromTheRift(new Vessel());
        var replay = new MissionReplay(home, SiteOf(home));
        Assert.That(replay.TicksFromLaunch, Is.Zero);

        replay.Step(2_500);
        var there = replay.TicksFromLaunch;
        Assert.That(there, Is.EqualTo(replay.Tick - home.DepartedAtTick));

        replay.SeekTick(there);
        Assert.That(replay.TicksFromLaunch, Is.EqualTo(there));

        replay.Step(10_000_000);
        Assert.That(replay.TicksFromLaunch, Is.EqualTo(replay.Length));
    }

    /// <summary>The trip a replay was opened on is home at every moment of it, which is what its lanes are made from.</summary>
    [Test]
    public void TheTripItPlays_IsTheOneItWasOpenedOn_WhateverTheMoment()
    {
        var vessel = new Vessel();
        var home = Missions.HomeFromTheRift(vessel);
        var replay = new MissionReplay(home, SiteOf(home));

        replay.Seek(500);

        Assert.That(replay.Mission.Phase, Is.EqualTo(MissionPhase.Working), "fixture: mid-flight on screen");
        Assert.That(replay.Trip, Is.SameAs(home));
        Assert.That(MissionMonitorModel.LanesOf(replay.Trip, SiteOf(home), vessel.Engine.Snapshot), Is.Not.Null);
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
