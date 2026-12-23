using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class DemoTimelinesTests
{
    private const string Landing = SceneArtSerializer.Landing;

    private static TimelineEvent E(TimelineEventKind kind, string from, string to, int start, int end) =>
        new(kind, from, to, start, end);

    /// <summary>The shipped Rift flown by one bot on Nearest Rock: four rocks, one at a time, in 160 ticks.</summary>
    private static SiteRun RiftWork => Runs.Of(1);

    /// <summary>The permille at which tick <paramref name="tick"/> of <paramref name="run"/>'s work is laid, floored.</summary>
    private static int At(SiteRun run, long tick) => (int)(tick * 1000 / run.WorkTicks);

    [Test]
    public void Rift_LaysOneLanePerBot_FromTheRun()
    {
        // Two bots on Nearest Rock both make for rock 1; bot 2 waits there while bot 1 cuts it, ticks 6 to 22.
        var run = Runs.Of(2);
        var rift = DemoTimelines.Rift(run);

        Assert.That(rift.Lanes, Has.Count.EqualTo(2));
        Assert.That(rift.Lanes[1], Does.Contain(new TimelineEvent(TimelineEventKind.Hold, "stand_1", "stand_1", At(run, 6), At(run, 22), "rock_1")));
        Assert.That(rift.Lanes[0][0], Is.EqualTo(new TimelineEvent(TimelineEventKind.Fly, "dock", "stand_1", 0, At(run, 6), "rock_1")));
        Assert.That(rift.Lanes[1][0], Is.EqualTo(new TimelineEvent(TimelineEventKind.Fly, "dock_2", "stand_1", 0, At(run, 6), "rock_1")),
            "the second lane leaves from the second dock");
        Assert.That(rift.Lanes[0][1], Is.EqualTo(new TimelineEvent(TimelineEventKind.Cut, "stand_1", "stand_1", At(run, 6), At(run, 14), "rock_1")));
        Assert.That(rift.Lanes[0][2], Is.EqualTo(new TimelineEvent(TimelineEventKind.Collect, "stand_1", "stand_1", At(run, 14), At(run, 22), "rock_1")),
            "a cut is a cut for its first half and a collection for its second");
    }

    /// <summary>A lane leaves from its bot's bay: one bot flown from bay 2 leaves from the second dock.</summary>
    [Test]
    public void Rift_LeavesFromEachBotsBay()
    {
        var run = SiteRun.Of(Runs.Rift, Runs.Dock, new[] { new CrewMember(Runs.Miner, Runs.NearestRock, Bay: 2) }, Vessel.Catalog);

        Assert.That(DemoTimelines.Rift(run).Lanes[0][0].From, Is.EqualTo("dock_2"));
    }

    [TestCase(1, false)]
    [TestCase(1, true)]
    [TestCase(2, false)]
    [TestCase(2, true)]
    public void Rift_LanesTileTheWork_AndEndAtTheirDocks(int bots, bool spread)
    {
        var run = Runs.Of(bots, spread);
        var rift = DemoTimelines.Rift(run);

        Assert.That(rift.Lanes, Has.Count.EqualTo(bots));
        for (var b = 0; b < bots; b++)
        {
            var lane = rift.Lanes[b];
            var dock = b == 0 ? "dock" : $"dock_{b + 1}";
            var name = $"bots={bots} spread={spread} lane {b}";

            Assert.That(lane[0].Start, Is.EqualTo(0), name);
            for (var i = 0; i < lane.Count; i++)
            {
                Assert.That(lane[i].End, Is.GreaterThan(lane[i].Start), $"{name} event {i} has a length");
                if (i > 0)
                    Assert.That(lane[i].Start, Is.EqualTo(lane[i - 1].End), $"{name} event {i}: no gap while the bot is out");
            }

            Assert.That(lane[^1].Kind, Is.EqualTo(TimelineEventKind.Unload), $"{name}: the last thing a bot does is unload");
            Assert.That(lane.Where(e => e.Kind == TimelineEventKind.Unload).Select(e => e.To), Is.All.EqualTo(dock), $"{name}: it unloads at its own dock");
        }

        Assert.That(rift.Lanes.Max(l => l[^1].End), Is.EqualTo(1000), "the last bot home ends the work");
    }

    [TestCase(1, false)]
    [TestCase(2, false)]
    [TestCase(2, true)]
    public void Rift_VisitsOnlyRocksTheRunCut(int bots, bool spread)
    {
        var run = Runs.Of(bots, spread);
        var events = DemoTimelines.Rift(run).Lanes.SelectMany(l => l).ToList();

        var cut = events.Where(e => e.Kind == TimelineEventKind.Cut).Select(e => e.Face).ToList();
        Assert.That(cut, Is.EquivalentTo(run.CutOrder.Select(k => $"rock_{k}")), "every rock the run cut, once");
        Assert.That(events.Select(e => e.To).Where(t => t.StartsWith("stand_")).Distinct(),
            Is.SubsetOf(run.CutOrder.Select(k => $"stand_{k}")), "no bot goes where the run did not");
    }

    [Test]
    public void TwoBotsThatSpreadOut_AreDrawnMakingForTwoRocks()
    {
        var rift = DemoTimelines.Rift(Runs.Of(2, spread: true));

        Assert.That(rift.Lanes[0][0].To, Is.Not.EqualTo(rift.Lanes[1][0].To));
    }

    [Test]
    public void TheBot_EndsTheWorkAtTheDock()
    {
        var rift = DemoTimelines.Rift(RiftWork);

        Assert.That(rift.Bot[^1].To, Is.EqualTo("dock"));
        Assert.That(rift.BotAt(1000).Where, Is.EqualTo(new Leg("dock", "dock", 0)));
    }

    [Test]
    public void TheRiftsBot_IsTheMiner_AndItsTripIsNotCovert()
    {
        Assert.That(DemoTimelines.Rift(RiftWork).BotGlyph, Is.EqualTo("miner"));
        Assert.That(DemoTimelines.Rift(RiftWork).Covert, Is.Null);
        Assert.That(Working(DemoTimelines.Rift(RiftWork), 500).Covert, Is.Null);
    }

    [Test]
    public void AFlight_IsEasedByTheProfile_AndFacesItsWay()
    {
        var rift = DemoTimelines.Rift(RiftWork);

        var first = rift.Bot[0];
        var fifth = first.Start + ((first.End - first.Start) / 5);
        Assert.That(rift.BotAt(fifth).Where.Permille, Is.EqualTo(FlightProfile.Distance((fifth - first.Start) * 1000 / (first.End - first.Start))),
            "a fifth of the way out in time");
        var pose = StagePose.At(new TripMoment(MissionPhase.Working, 10, 300), rift);
        Assert.That(pose.BotFacing, Is.EqualTo(new Facing("stand_1", null, 0, Burning: true)));
        Assert.That(StagePose.At(new TripMoment(MissionPhase.Working, rift.Bot[1].Start + 1, 300), rift).BotFacing,
            Is.EqualTo(new Facing("rock_1", null, 0, Burning: false)), "cutting, it faces the rock");
    }

    [Test]
    public void TheSameMoment_IsAlwaysTheSamePose()
    {
        var rift = DemoTimelines.Rift(RiftWork);
        for (var p = 0; p <= 1000; p += 7)
        {
            var moment = new TripMoment(MissionPhase.Working, p, 500);
            Assert.That(StagePose.At(moment, rift), Is.EqualTo(StagePose.At(moment with { }, rift)), $"p={p}");
        }
    }

    [Test]
    public void BetweenEvents_TheBotStandsWhereTheLastOneLeftIt()
    {
        var timeline = new MissionTimeline(
            new[]
            {
                E(TimelineEventKind.Move, Landing, "away", 100, 200),
                E(TimelineEventKind.Collect, "away", "away", 400, 500),
            });

        Assert.That(timeline.BotAt(50), Is.EqualTo((new Leg(Landing, Landing, 0), TimelineEventKind.Hold)), "before the first");
        Assert.That(timeline.BotAt(300), Is.EqualTo((new Leg("away", "away", 0), TimelineEventKind.Hold)), "in a gap");
        Assert.That(timeline.BotAt(900), Is.EqualTo((new Leg("away", "away", 0), TimelineEventKind.Hold)), "after the last");
        Assert.That(timeline.BotAt(450), Is.EqualTo((new Leg("away", "away", 500), TimelineEventKind.Collect)), "inside one");
    }

    [Test]
    public void ABotWithNoEvents_StandsAtTheLanding()
    {
        var empty = new MissionTimeline(Array.Empty<TimelineEvent>());

        Assert.That(empty.Bot, Is.Empty);
        Assert.That(empty.BotAt(500), Is.EqualTo((new Leg("landing", "landing", 0), TimelineEventKind.Hold)));
    }

    [Test]
    public void ASiteWithNoScene_HasNoTimeline()
    {
        Assert.That(DemoTimelines.For(new StratumId("nowhere"), RiftWork), Is.Null);
        Assert.That(DemoTimelines.Sites, Is.EquivalentTo(new[] { new StratumId("shallow_rift"), new StratumId("native_day_behind") }));
        Assert.That(DemoTimelines.For(new StratumId("shallow_rift"), RiftWork)!.Bot, Is.EqualTo(DemoTimelines.Rift(RiftWork).Bot));
        Assert.That(DemoTimelines.For(new StratumId("shallow_rift"), null), Is.Null, "a Rift trip with no run has nothing to draw");
    }

    [Test]
    public void TheCrew_HasOnePosePerLane_AndTheFirstIsTheBots()
    {
        var rift = DemoTimelines.Rift(Runs.Of(2));

        for (var p = 0; p <= 1000; p += 7)
        {
            var moment = new TripMoment(MissionPhase.Working, p, 500);
            var pose = StagePose.At(moment, rift);

            Assert.That(pose.Crew, Has.Count.EqualTo(2), $"p={p}");
            Assert.That(pose.Crew[0], Is.EqualTo(new CrewPose(pose.Bot!, pose.Doing!.Value, pose.BotFacing)), $"p={p}");
            var lane1 = rift.LaneAt(1, p);
            Assert.That(pose.Crew[1], Is.EqualTo(lane1 is { } l ? new CrewPose(l.Where, l.Doing, l.Facing) : null), $"p={p}");
            Assert.That(pose, Is.EqualTo(StagePose.At(moment with { }, rift)), $"p={p}: the same moment is the same pose");
        }

        foreach (var phase in new[] { MissionPhase.Preparing, MissionPhase.Outbound, MissionPhase.Inbound, MissionPhase.Delivered })
            Assert.That(StagePose.At(new TripMoment(phase, 500, 500), rift).Crew, Is.EqualTo(new CrewPose?[] { null, null }), $"{phase}: all aboard");
    }

    [Test]
    public void OneBotsPose_HasOneCrewPose_AndNoFurther()
    {
        var rift = DemoTimelines.Rift(RiftWork);
        var pose = StagePose.At(new TripMoment(MissionPhase.Working, 100, 300), rift);

        Assert.That(pose.Crew, Is.EqualTo(new CrewPose?[] { new CrewPose(pose.Bot!, pose.Doing!.Value, pose.BotFacing) }));
        Assert.That(pose.FurtherCrew, Is.Null, "a one-bot pose is the record it always was");
        Assert.That(StagePose.At(new TripMoment(MissionPhase.Preparing, 0, 0), rift).Crew, Is.EqualTo(new CrewPose?[] { null }));
    }

    [Test]
    public void ATimelinesPlaces_IncludeEveryLanesDock()
    {
        Assert.That(DemoTimelines.Rift(Runs.Of(2)).Places, Does.Contain("dock").And.Contain("dock_2"));
        Assert.That(DemoTimelines.Rift(RiftWork).Places, Does.Not.Contain("dock_2"));
    }

    private static StagePose Working(MissionTimeline timeline, int permille) =>
        StagePose.At(new TripMoment(MissionPhase.Working, permille, 500), timeline);
}
