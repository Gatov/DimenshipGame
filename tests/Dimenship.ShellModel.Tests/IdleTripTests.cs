using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// Trips on which a bot, or the whole crew, finds nothing to do. A crew that all stays aboard works no time, and the kernel
/// still shows a tick of that work: every reading of it once divided by its length, and the frame that asked was lost to
/// the whole shell.
/// </summary>
public class IdleTripTests
{
    private const int WayOut = 30, Home = 50;

    private static readonly ExecutorId DockA = new("dock_a");

    /// <summary>Nearest Rock for a rock heavier than any the Rift grows, as <c>load ≥ 3,500</c> is on a field with none that big.</summary>
    private static readonly IReadOnlyList<ProgramRule> NoSuchRock = new[]
    {
        new ProgramRule("Find", new RuleStep[]
        {
            new SetTarget(new TargetKindId("rock"), new TargetStage[]
            {
                new WhereNumber("load", Comparison.GreaterOrEqual, 5_000_000), new SortBy("distance", SortOrder.Low),
            }),
        }),
    };

    /// <summary>Not a program but a build: bots on Nearest Rock with nothing to fly by, which stay aboard all the same.</summary>
    private const string NoThruster = "no thruster";

    private static IReadOnlyList<ProgramRule> RulesOf(string program) => program switch
    {
        "empty" => Array.Empty<ProgramRule>(),
        NoThruster => Runs.NearestRock.Rules,
        _ => NoSuchRock,
    };

    private static FacilityProgram Program(string program) => new(new ProgramId("user:9"), "Idle", ProgramFor.OfPurpose(Runs.Mining), RulesOf(program));

    private static void Accepted(CommandResult result) =>
        Assert.That(result, Is.Not.InstanceOf<CommandRefused>(), (result as CommandRefused)?.Reason);

    /// <summary>A vessel with a pad, <paramref name="bots"/> miners and <paramref name="program"/> as what new ones, and so these, keep.</summary>
    private static Vessel WithIdle(string program, int bots)
    {
        var vessel = new Vessel();
        vessel.Commission(DockA);
        Accepted(vessel.Engine.Execute(new AddProgram(ProgramFor.OfPurpose(Runs.Mining), "Idle", RulesOf(program))));
        Accepted(vessel.Engine.Execute(new SetNewBotProgram(Runs.Mining, vessel.Engine.State.Programs.Written[^1].Id)));
        for (var i = 0; i < bots; i++)
            vessel.PutInHangar(program == NoThruster ? Runs.MinerBuild.With("thruster", null) : Runs.MinerBuild);
        vessel.Engine.Advance(1);
        return vessel;
    }

    /// <summary>
    /// Every tick from the launch to the landing, and between ticks, read as the feed, a card and the pad read it. The work
    /// is over as it begins: a thousand, with nothing past it, and never a made-up length, which would draw a craft still
    /// at work and a clock that counts it.
    /// </summary>
    [TestCase("no such rock", 1)]
    [TestCase("no such rock", 2)]
    [TestCase("empty", 1)]
    [TestCase("empty", 2)]
    [TestCase(NoThruster, 1)]
    [TestCase(NoThruster, 2)]
    public void ATripThatNeedsNoWork_IsReadAtEveryMoment_OutAndHome(string program, int bots)
    {
        var vessel = WithIdle(program, bots);
        var engine = vessel.Engine;
        Accepted(engine.Execute(Launches.Of(engine, DockA, Runs.RiftId, bots)));
        var working = 0;
        TripMoment? before = null;
        long sinceBefore = 0;

        for (var t = 0; t <= Home; t++, engine.Advance(1))
        {
            var mission = engine.Snapshot.Missions.Single();
            var timeline = DemoTimelines.For(mission.Site, mission.Run)!;

            foreach (var sub in new[] { 0, 1, 500, 999 })
            {
                var name = $"tick {t} and {sub}, {mission.Phase}";
                var moment = TripClock.Of(mission, Runs.Rift, engine.Snapshot.Tick, sub)!;
                var past = TripClock.PhaseSubPermille(mission, Runs.Rift, engine.Snapshot.Tick, sub);
                var pose = StagePose.At(moment, timeline, CraftShift.Of(moment), past);
                var since = timeline.SinceArrival(moment, Runs.Rift.TransitTicks, past);

                Assert.That(TripClock.Countdown(mission, Runs.Rift, engine.Snapshot.Tick), Is.EqualTo(
                    t < WayOut ? new TripCountdown(Home: false, WayOut - t) : t < Home ? new TripCountdown(Home: true, Home - t) : (TripCountdown?)null), name);
                Assert.That(pose.Crew, Is.All.Null, $"{name}: nobody ever left the craft");
                Assert.That(timeline.WorkAt(moment, past), Is.Zero, name);
                Assert.That(moment.TripPermille, t < WayOut ? Is.Null : Is.EqualTo(Math.Min(1000, ((t * 1000) + sub) / Home)), name);

                if (before is not null)
                {
                    Assert.That(moment.OutPermille, Is.GreaterThanOrEqualTo(before.OutPermille), name);
                    Assert.That(since - sinceBefore, Is.InRange(0, 1_001), $"{name}: a jump, which would lose the scan of the field");
                }

                if (mission.Phase == MissionPhase.Working)
                {
                    working++;
                    Assert.That((moment.PhasePermille, past), Is.EqualTo((1000, 0)), name);
                    Assert.That(TripClock.PhaseMilliTicks(mission, Runs.Rift, engine.Snapshot.Tick, sub), Is.Zero, name);
                    Assert.That(pose.Craft, Is.EqualTo(new CraftShift(CraftPresence.Present, 0)), name);
                    Assert.That(moment.FieldSeen, Is.True, name);
                    Assert.That(MissionProgress.Of(mission, moment.PhasePermille, past), Is.EqualTo(new RunProgress(0, 0, mission.Run!.Hold)), name);
                }

                (before, sinceBefore) = (moment, since);
            }
        }

        Assert.That(working, Is.EqualTo(4), "the kernel shows one tick of the work that took none");
        Assert.That(engine.Snapshot.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Snapshot.Missions.Single().Work!.WorkTicks, Is.Zero, "fixture");
    }

    /// <summary>
    /// Played again, the work of no length is passed over: at the tick it began and ended the craft is already on its way
    /// home, over a field it has seen.
    /// </summary>
    [TestCase("no such rock", 1)]
    [TestCase("no such rock", 2)]
    [TestCase("empty", 1)]
    [TestCase("empty", 2)]
    [TestCase(NoThruster, 1)]
    [TestCase(NoThruster, 2)]
    public void ATripThatNeededNoWork_IsReplayedFromEndToEnd(string program, int bots)
    {
        var vessel = WithIdle(program, bots);
        Accepted(vessel.Engine.Execute(Launches.Of(vessel.Engine, DockA, Runs.RiftId, bots)));
        Missions.AdvanceUntilAllHome(vessel.Engine);
        var replay = new MissionReplay(vessel.Engine.Snapshot.Missions.Single(), Runs.Rift);
        while (replay.Speed != 1)
            replay.NextSpeed();

        for (var at = 0; at <= Home * 1000; at += 250, replay.Step(250))
        {
            var mission = replay.Mission;
            var moment = TripClock.Of(mission, Runs.Rift, replay.Tick, replay.SubTickPermille)!;
            var past = TripClock.PhaseSubPermille(mission, Runs.Rift, replay.Tick, replay.SubTickPermille);
            var pose = StagePose.At(moment, DemoTimelines.For(mission.Site, mission.Run)!, CraftShift.Of(moment), past);

            Assert.That(moment.Phase, Is.EqualTo(
                at < 10_000 ? MissionPhase.Preparing : at < WayOut * 1000 ? MissionPhase.Outbound : at < Home * 1000 ? MissionPhase.Inbound : MissionPhase.Delivered), $"at {at}");
            Assert.That(moment.TripPermille, Is.EqualTo(at / Home), $"at {at}");
            Assert.That(replay.Permille, Is.EqualTo(at / Home), $"at {at}");
            Assert.That(TripClock.Countdown(mission, Runs.Rift, replay.Tick)?.Ticks, at < Home * 1000 ? Is.EqualTo(Home - (at / 1000)) : Is.Null, $"at {at}");
            Assert.That(pose.Crew, Is.All.Null, $"at {at}");
        }

        Assert.That(replay.AtEnd, Is.True);
    }

    /// <summary>
    /// The craft leaves on the tick it arrived, as its replay has it leave. The kernel shows that tick as work, and a craft
    /// held at its station for it was then a second into a shift of 1.2: at ×1 it was gone between one frame and the next.
    /// </summary>
    [TestCase(1000)]
    [TestCase(200)]
    [TestCase(33)]
    [TestCase(0)]
    public void ACraftWithNoWork_ShiftsOutWithoutAJump(int msPerTick)
    {
        var vessel = WithIdle("empty", 1);
        var engine = vessel.Engine;
        Accepted(engine.Execute(Launches.Of(engine, DockA, Runs.RiftId)));
        var live = new List<(int At, CraftShift Craft)>();
        CraftShift Drawn(MissionState mission, long tick, int sub) =>
            CraftShift.At(TripClock.Of(mission, Runs.Rift, tick, sub)!, mission, Runs.Rift, tick, sub, msPerTick);

        for (var t = 0; t < Home; t++, engine.Advance(1))
            foreach (var sub in new[] { 0, 250, 500, 750 })
                live.Add(((t * 1000) + sub, Drawn(engine.Snapshot.Missions.Single(), engine.Snapshot.Tick, sub)));

        engine.Advance(1);
        var replay = new MissionReplay(engine.Snapshot.Missions.Single(), Runs.Rift);
        while (replay.Speed != 1)
            replay.NextSpeed();

        foreach (var (at, craft) in live)
        {
            var replayed = Drawn(replay.Mission, replay.Tick, replay.SubTickPermille);
            Assert.That(craft, Is.EqualTo(at == WayOut * 1000 ? new CraftShift(CraftPresence.Present, 0) : replayed), $"at {at}");
            replay.Step(250);
        }
    }

    [TestCase("no such rock", 1)]
    [TestCase("no such rock", 2)]
    [TestCase("empty", 1)]
    [TestCase("empty", 2)]
    [TestCase(NoThruster, 1)]
    [TestCase(NoThruster, 2)]
    public void TheLaunchScreensEstimate_OfACrewThatFindsNothing_IsTheWayThereAndBack(string program, int bots)
    {
        var vessel = WithIdle(program, bots);
        var composer = new LaunchComposer(Vessel.Catalog, vessel.Engine.Snapshot, DockA);
        if (bots == 2)
            Assert.That(composer.Fill(2, new BotId(2)), Is.True);

        Assert.That(composer.Command!.Bots, Has.Count.EqualTo(bots), "fixture");
        Assert.That(composer.Estimate, Is.EqualTo(new TripEstimate(10, 20, 0, 20, Home, new TripRange(Home, Home, Home), Sampled: true)));
        Assert.That((composer.Estimate.Total, composer.Estimate.Saving), Is.EqualTo(((long)Home, 0L)));
    }

    private static StagePose PoseAt(FieldRun run, MissionTimeline timeline, long milliTick)
    {
        var (permille, sub) = Runs.MomentAt(run, milliTick);
        return StagePose.At(new TripMoment(MissionPhase.Working, permille, 500, 1000), timeline, new CraftShift(CraftPresence.Present, 0), sub);
    }

    /// <summary>
    /// A bot with nothing to do is in the craft, whichever bay it is in. The first was drawn standing on the landing for the
    /// whole of the work, and the camera, which followed it, watched it stand while the second one mined out of sight.
    /// </summary>
    [TestCase("no such rock")]
    [TestCase("empty")]
    [TestCase(NoThruster)]
    public void ABotThatNeverLeaves_IsAboard_AndTheOneThatWorksIsFollowed(string program)
    {
        var idle = new CrewMember(program == NoThruster ? Runs.MinerBuild.With("thruster", null) : Runs.MinerBuild, Program(program));
        var run = FieldRun.Of(Runs.Rift, Runs.Dock, new[] { idle, new CrewMember(Runs.MinerBuild, Runs.NearestRock) }, Vessel.Catalog, Runs.AnySeed);
        var timeline = DemoTimelines.Rift(run);

        for (var tick = 0L; tick < run.WorkTicks; tick++)
        {
            var pose = PoseAt(run, timeline, (tick * 1000) + 500);

            Assert.That((pose.Bot, pose.Doing, pose.BotFacing), Is.EqualTo(((Leg?)null, (TimelineEventKind?)null, (Facing?)null)), $"tick {tick}");
            Assert.That(pose.Crew[0], Is.Null, $"tick {tick}");
            Assert.That(pose.Followed, Is.EqualTo(pose.Crew[1]!.Where), $"tick {tick}");
            Assert.That(Kept(pose), Is.EqualTo(
                pose.Crew[1]!.Doing == TimelineEventKind.Cut ? new[] { At(pose.Crew[1]!.Facing!.Toward) } : Array.Empty<Leg>()),
                $"tick {tick}: its rock, and nobody beside it");
        }
    }

    private static Leg At(string place) => new(place, place, 0);

    /// <summary>What the camera keeps in view beside the one it follows.</summary>
    private static List<Leg> Kept(StagePose pose)
    {
        var kept = new List<Leg> { At("left from the last frame") };
        pose.KeptInView(kept);
        return kept;
    }

    /// <summary>
    /// The camera follows the first miner that is out: the first while it is, one with work in hand at its dock included, and
    /// the second while the first stands idle at its dock.
    /// </summary>
    [Test]
    public void TheFirstMinerThatIsOut_IsTheOneFollowed()
    {
        CrewPose Idle(string dock) => new(At(dock), TimelineEventKind.Hold, null);
        CrewPose Cuts(string stand, string rock) => new(At(stand), TimelineEventKind.Cut, new Facing(rock, null, 0, false));
        StagePose Pose(CrewPose? first, params CrewPose?[] further) =>
            new(new CraftShift(CraftPresence.Present, 0), first?.Where, first?.Doing, first?.Facing, further.Length == 0 ? null : further);

        var second = Cuts("stand_2", "rock_2");
        Assert.That(Pose(Cuts("stand_1", "rock_1"), second).Followed, Is.EqualTo(At("stand_1")));
        Assert.That(Kept(Pose(Cuts("stand_1", "rock_1"), second)), Is.EqualTo(new[] { At("rock_1") }), "the other is at another rock");
        Assert.That(Pose(new CrewPose(At("dock"), TimelineEventKind.Unload, new Facing("landing", null, 0, false)), second).Followed, Is.EqualTo(At("dock")));
        Assert.That(Pose(new CrewPose(At("stand_1"), TimelineEventKind.Hold, new Facing("rock_1", null, 0, false)), second).Followed,
            Is.EqualTo(At("stand_1")), "hovering at a rock is out");
        Assert.That(Pose(Idle("dock"), second).Followed, Is.EqualTo(At("stand_2")));
        Assert.That(Kept(Pose(Idle("dock"), second)), Is.EqualTo(new[] { At("rock_2") }));
        Assert.That(Pose(null, null, second).Followed, Is.EqualTo(At("stand_2")));

        var third = Cuts("stand_3", "rock_2");
        Assert.That(Kept(Pose(null, second, third)), Is.EqualTo(new[] { At("rock_2"), At("stand_3") }),
            "beside the one followed, whichever lane it is, and not that one itself");

        Assert.That(Pose(Idle("dock"), Idle("dock_2")).Followed, Is.EqualTo(At("dock")), "nobody is out: the first, as it stands");
        Assert.That(Pose(Idle("dock")).Followed, Is.EqualTo(At("dock")));
        Assert.That(Pose(null, new CrewPose?[] { null }).Followed, Is.Null, "nobody is out and the first is aboard: the craft's to be looked at");
        Assert.That(Kept(Pose(null, new CrewPose?[] { null })), Is.Empty);
    }

    private static CrewPose IdleAt(string dock) => new(At(dock), TimelineEventKind.Hold, null);

    private static CrewPose CutsAt(string stand, string rock) => new(At(stand), TimelineEventKind.Cut, new Facing(rock, null, 0, false));

    private static StagePose PoseOf(CrewPose? first, params CrewPose?[] further) =>
        new(new CraftShift(CraftPresence.Present, 0), first?.Where, first?.Doing, first?.Facing, further.Length == 0 ? null : further);

    private static List<Leg> Kept(StagePose pose, int? lane)
    {
        var kept = new List<Leg> { At("left from the last frame") };
        pose.KeptInView(kept, lane);
        return kept;
    }

    /// <summary>
    /// A replay's sentence is about the bot the player picked, so the viewer stays on that bot: idle at its dock while
    /// another mines, and at the craft while it is aboard. A sentence about a bot off the picture explains nothing.
    /// </summary>
    [Test]
    public void TheViewerFollowsTheLanePicked_WhateverItsBotDoes()
    {
        var first = CutsAt("stand_1", "rock_1");
        var third = CutsAt("stand_3", "rock_1");

        Assert.That(PoseOf(first, IdleAt("dock_2")).FollowedOn(1), Is.EqualTo(At("dock_2")), "idle at its dock, and still the one");
        Assert.That(Kept(PoseOf(first, IdleAt("dock_2")), 1), Is.Empty, "it cuts nothing");
        Assert.That(PoseOf(first, null, third).FollowedOn(1), Is.Null, "aboard: the craft is where it is");
        Assert.That(Kept(PoseOf(first, null, third), 1), Is.Empty);
        Assert.That(PoseOf(first, null, third).FollowedOn(2), Is.EqualTo(At("stand_3")));
        Assert.That(Kept(PoseOf(first, null, third), 2), Is.EqualTo(new[] { At("rock_1"), At("stand_1") }), "its rock, and who shares it");
        Assert.That(PoseOf(IdleAt("dock"), CutsAt("stand_2", "rock_2")).FollowedOn(0), Is.EqualTo(At("dock")));
    }

    /// <summary>
    /// The sentence under a replay is about the bot its viewer is on, so the two are asked one question: before any
    /// pick that is the first bot out, and a sentence about the first lane would be about a bot still aboard.
    /// </summary>
    [Test]
    public void TheLaneAViewerIsOn_IsTheOnePicked_AndWithNoneTheOneItFollows()
    {
        var out2 = PoseOf(IdleAt("dock"), CutsAt("stand_2", "rock_2"));

        Assert.That(out2.LaneOn(null), Is.EqualTo(1), "the first that is out");
        Assert.That(out2.LaneOn(0), Is.Zero, "picked, though it idles");
        Assert.That(out2.LaneOn(9), Is.EqualTo(1), "a lane the trip has not is no pick");
        Assert.That(out2.LaneOn(-1), Is.EqualTo(1));
        Assert.That(PoseOf(null, null, CutsAt("stand_3", "rock_2")).LaneOn(null), Is.EqualTo(2));
        Assert.That(PoseOf(IdleAt("dock")).LaneOn(null), Is.Zero, "none out: the first");

        foreach (var pose in new[] { out2, PoseOf(null, null, CutsAt("stand_3", "rock_2")), PoseOf(IdleAt("dock")) })
        {
            for (int? lane = -1; lane < 4; lane++)
            {
                Assert.That(pose.FollowedOn(lane), Is.EqualTo(pose.FollowedOn(pose.LaneOn(lane))), "the lane named is the lane followed");
            }
        }
    }

    [Test]
    public void WithNoPick_TheViewerFollowsAsBefore()
    {
        var poses = new[]
        {
            PoseOf(CutsAt("stand_1", "rock_1"), CutsAt("stand_2", "rock_1")),
            PoseOf(IdleAt("dock"), CutsAt("stand_2", "rock_2")),
            PoseOf(null, null, CutsAt("stand_3", "rock_2")),
            PoseOf(IdleAt("dock")),
            PoseOf(null, new CrewPose?[] { null }),
        };

        foreach (var pose in poses)
        {
            Assert.That(pose.FollowedOn(null), Is.EqualTo(pose.Followed));
            Assert.That(Kept(pose, null), Is.EqualTo(Kept(pose)));

            // A pick of a lane the trip has not is no pick: the monitor refuses one, and a pose asked anyway must not throw.
            Assert.That(pose.FollowedOn(9), Is.EqualTo(pose.Followed));
            Assert.That(pose.FollowedOn(-1), Is.EqualTo(pose.Followed));
            Assert.That(Kept(pose, 9), Is.EqualTo(Kept(pose)));
        }
    }
}
