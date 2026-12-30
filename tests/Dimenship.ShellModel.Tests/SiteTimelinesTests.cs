using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class SiteTimelinesTests
{
    private const string Landing = SceneArtSerializer.Landing;

    private static TimelineEvent E(TimelineEventKind kind, string from, string to, int start, int end) =>
        new(kind, from, to, start, end);

    /// <summary>The shipped Rift flown by one bot on Nearest Rock, on some seed's field.</summary>
    private static FieldRun RiftWork => Runs.Of(1);

    [Test]
    public void Rift_LaysOneLanePerBot_FromTheRun()
    {
        var run = Runs.Of(2);
        var rift = SiteTimelines.Rift(run);

        Assert.That(rift.WorkTicks, Is.EqualTo(run.WorkTicks));
        Assert.That(rift.Lanes, Has.Count.EqualTo(2));
        for (var b = 0; b < 2; b++)
        {
            var (fly, cut) = (run.Bots[b][0], run.Bots[b][1]);
            Assert.That((fly.Kind, cut.Kind), Is.EqualTo((LegKind.Fly, LegKind.Cut)), "fixture");
            var (stand, rock) = (rift.Lanes[b][0].To, $"rock_{fly.Rock}");
            Assert.That(stand, Does.StartWith($"stand_{fly.Rock}_"));

            Assert.That(rift.Lanes[b].Take(2), Is.EqualTo(new[]
            {
                new TimelineEvent(TimelineEventKind.Fly, b == 0 ? "dock" : "dock_2", stand, 0, (int)fly.End, rock, TurnTicks: 4),
                new TimelineEvent(TimelineEventKind.Cut, stand, stand, (int)cut.Start, (int)cut.End, rock),
            }), $"bot {b + 1}");
        }

        Assert.That(rift.Lanes[0][0].To, Is.Not.EqualTo(rift.Lanes[1][0].To), "each to a place of its own");
    }

    /// <summary>
    /// The rule the scene stands on (seeded rock field spec, Decision 4): at every tick and half way through each, on
    /// twenty fields, the pose the panel is given for the moment is the kernel's own place at the field's one scale. It
    /// asks as the panel does, by the clock's permille, so the reading back from permille to ticks is held too.
    /// </summary>
    [Test]
    public void ABotIsDrawn_WhereTheKernelHasIt()
    {
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var run = Runs.Of(2, seed: seed);
            var rift = SiteTimelines.Rift(run);
            for (var milliTick = 0L; milliTick < run.WorkTicks * 1000; milliTick += 500)
            {
                var (permille, sub) = Runs.MomentAt(run, milliTick);
                var crew = StagePose.At(new TripMoment(MissionPhase.Working, permille, 500, 1000), rift, new CraftShift(CraftPresence.Present, 0), sub).Crew;
                for (var b = 0; b < 2; b++)
                {
                    var leg = run.LegAt(b, milliTick);
                    var name = $"seed {seed}, bot {b + 1}, milli-tick {milliTick}, {leg.Kind}";
                    if (crew[b] is not { } pose)
                    {
                        Assert.That(leg.Kind, Is.EqualTo(LegKind.Docked), name);
                        continue;
                    }

                    var (from, to) = (rift.Placed![pose.Where.From], rift.Placed[pose.Where.To]);
                    var at = run.Place(b, milliTick);
                    double Drawn(int f, int t) => f + ((t - f) * pose.Where.Permille / 1000d);
                    Assert.That(Drawn(from.X, to.X), Is.EqualTo(230 + (at.X * 0.0015)).Within(1), name);
                    Assert.That(Drawn(from.Y, to.Y), Is.EqualTo(150 + (at.Y * 0.0015)).Within(1), name);
                    Assert.That(pose.Doing, Is.AnyOf(leg.Kind switch
                    {
                        LegKind.Fly => new object[] { TimelineEventKind.Fly },
                        LegKind.Cut => new object[] { TimelineEventKind.Cut },
                        LegKind.Unload => new object[] { TimelineEventKind.Unload },
                        _ => new object[] { TimelineEventKind.Hold },
                    }), name);
                }
            }
        }
    }

    /// <summary>
    /// The rocks are whole until the crew works, and on a trip called back before it left, and what was cut of them stays
    /// cut from then on: read as no work at all, the flight home would grow every one of them back.
    /// </summary>
    [TestCase(MissionPhase.Preparing, false)]
    [TestCase(MissionPhase.Outbound, false)]
    [TestCase(MissionPhase.Cancelled, false)]
    [TestCase(MissionPhase.Inbound, true)]
    [TestCase(MissionPhase.Unloading, true)]
    [TestCase(MissionPhase.Delivered, true)]
    public void OutsideTheWork_TheRocksAreWholeBefore_AndStayCutAfter(MissionPhase phase, bool worked)
    {
        var run = Runs.Of(2);
        var at = SiteTimelines.Rift(run).WorkAt(new TripMoment(phase, 500, 500, 1000));

        var left = Enumerable.Range(1, run.Rocks.Count).Select(k => run.Left(k, at)).ToList();

        Assert.That(left, Is.EqualTo(worked
            ? Enumerable.Range(1, run.Rocks.Count).Select(k => run.Left(k, run.WorkTicks * 1000))
            : run.Rocks.Select(r => r.Load)));
        Assert.That(left.Sum(), Is.EqualTo(run.Rocks.Sum(r => r.Load) - (worked ? run.Landed : 0)));
    }

    /// <summary>
    /// A rock may go a few ticks before the work ends, and its dust thins for longer than that. Read by the work alone, which
    /// ends with it, the puff would hang there half thinned all the way home.
    /// </summary>
    [Test]
    public void TheTimeSinceTheArrival_RunsOnPastTheWork()
    {
        var run = Runs.Of(2);
        var rift = SiteTimelines.Rift(run);
        const long transit = 20;
        long At(MissionPhase phase, int permille, int sub = 0) => rift.SinceArrival(new TripMoment(phase, permille, 500, 1000), transit, sub);

        var (permille, sub) = Runs.MomentAt(run, 31_500);
        Assert.That(At(MissionPhase.Outbound, 500), Is.Zero);
        Assert.That(At(MissionPhase.Working, permille, sub), Is.EqualTo(31_500), "the work's own time while it lasts");
        Assert.That(At(MissionPhase.Inbound, 0), Is.EqualTo(run.WorkTicks * 1000));
        Assert.That(At(MissionPhase.Inbound, 250), Is.EqualTo((run.WorkTicks + 5) * 1000));
        Assert.That(At(MissionPhase.Delivered, 1000), Is.EqualTo((run.WorkTicks + transit) * 1000));
    }

    /// <summary>
    /// The header and the rocks are read off one moment by one rounding: at every whole tick of the demo's two-bot trip what
    /// the rocks have lost is what the header says is landed and aboard. The header once read the permille alone, and ran up to a
    /// tick behind the scene over it.
    /// </summary>
    [Test]
    public void TheHeader_CountsWhatTheRocksHaveLost_AtEveryTick()
    {
        var random = new Vessel().Engine.State.Random;
        random.Next(RngDomain.Mission);
        var run = Runs.Of(2, seed: random.Next(RngDomain.Mission));
        var rift = SiteTimelines.Rift(run);
        var mission = new MissionState(
            new MissionId(1), Runs.RiftId, new ExecutorId("dock_a"), MissionKind.Mining, MissionPhase.Working, 0, null,
            new[] { new ItemAmount(Runs.Miner, 2_000) }, new[] { 1, 2 }, new StorageId("dock_a_hold"), SiteWork.Of(Runs.Rift, run), run);

        for (var tick = 0L; tick < run.WorkTicks; tick++)
        {
            var (permille, sub) = Runs.MomentAt(run, tick * 1000);
            var at = rift.WorkAt(new TripMoment(MissionPhase.Working, permille, 500, 1000), sub);
            var header = MissionProgress.Of(mission, permille, sub)!;

            Assert.That(at, Is.EqualTo(tick * 1000));
            Assert.That(header.Landed + header.Carried,
                Is.EqualTo(Enumerable.Range(1, run.Rocks.Count).Sum(k => run.Rocks[k - 1].Load - run.Left(k, at))), $"at tick {tick}");
        }
    }

    /// <summary>Every rock of the field is placed, one no bot goes near too, at the scale the bots fly by.</summary>
    [Test]
    public void Rift_PlacesEveryRockOfTheField()
    {
        var run = RiftWork;
        var placed = SiteTimelines.Rift(run).Placed!;

        Assert.That(placed.Keys.Count(k => k.StartsWith("rock_")), Is.EqualTo(run.Rocks.Count));
        for (var k = 1; k <= run.Rocks.Count; k++)
        {
            var (x, y) = placed[SiteTimelines.RockPlace(k)];
            Assert.That(x, Is.EqualTo(230 + (run.Rocks[k - 1].At.X * 0.0015)).Within(0.5), $"rock {k}");
            Assert.That(y, Is.EqualTo(150 + (run.Rocks[k - 1].At.Y * 0.0015)).Within(0.5), $"rock {k}");
        }
    }

    /// <summary>A lane leaves from its bot's bay: one bot flown from bay 2 leaves from the second dock.</summary>
    [Test]
    public void Rift_LeavesFromEachBotsBay()
    {
        var run = FieldRun.Of(Runs.Rift, Runs.Dock, new[] { new CrewMember(Runs.MinerBuild, Runs.NearestRock, Bay: 2) }, Vessel.Catalog, Runs.AnySeed);

        Assert.That(SiteTimelines.Rift(run).Lanes[0][0].From, Is.EqualTo("dock_2"));
    }

    [TestCase(1, false)]
    [TestCase(1, true)]
    [TestCase(2, false)]
    [TestCase(2, true)]
    public void Rift_LanesTileTheWork_AndEndAtTheirDocks(int bots, bool spread)
    {
        var run = Runs.Of(bots, spread);
        var rift = SiteTimelines.Rift(run);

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
                if (i > 0 && lane[i - 1].Kind != TimelineEventKind.Unload)
                    Assert.That(lane[i].Start, Is.EqualTo(lane[i - 1].End), $"{name} event {i}: no gap while the bot is out");
                if (i > 0)
                    Assert.That(lane[i].From, Is.EqualTo(lane[i - 1].To), $"{name} event {i} starts where the last ended");
            }

            Assert.That(lane[^1].To, Is.EqualTo(dock), $"{name}: it ends at its own dock, to unload or with nothing aboard");
            Assert.That(lane.Where(e => e.Kind == TimelineEventKind.Unload).Select(e => e.To), Is.All.EqualTo(dock), $"{name}: it unloads at its own dock");
        }

        Assert.That(rift.Lanes.Max(l => l[^1].End), Is.EqualTo(run.WorkTicks), "the last bot home ends the work");
    }

    [TestCase(1, false)]
    [TestCase(2, false)]
    [TestCase(2, true)]
    public void Rift_CutsTheRocksTheRunCut_InItsOrder(int bots, bool spread)
    {
        var run = Runs.Of(bots, spread);
        var rift = SiteTimelines.Rift(run);

        for (var b = 0; b < bots; b++)
        {
            Assert.That(rift.Lanes[b].Where(e => e.Kind == TimelineEventKind.Cut).Select(e => e.Face),
                Is.EqualTo(run.Bots[b].Where(l => l.Kind == LegKind.Cut).Select(l => $"rock_{l.Rock}")));
        }
    }

    [Test]
    public void TwoBotsThatSpreadOut_AreDrawnMakingForTwoRocks()
    {
        var rift = SiteTimelines.Rift(Runs.Of(2, spread: true));

        Assert.That(rift.Lanes[0][0].To, Is.Not.EqualTo(rift.Lanes[1][0].To));
    }

    [Test]
    public void TheBot_EndsTheWorkAtTheDock()
    {
        var rift = SiteTimelines.Rift(RiftWork);

        Assert.That(rift.Bot[^1].To, Is.EqualTo("dock"));
        Assert.That(rift.LaneAt(0, 1000)!.Value.Where, Is.EqualTo(new Leg("dock", "dock", 0)));
    }

    [Test]
    public void TheRiftsTrip_IsNotCovert()
    {
        Assert.That(SiteTimelines.Rift(RiftWork).Covert, Is.Null);
        Assert.That(Working(SiteTimelines.Rift(RiftWork), 500).Covert, Is.Null);
    }

    [Test]
    public void AFlight_IsEasedByTheProfile_AndFacesItsWay()
    {
        var rift = SiteTimelines.Rift(RiftWork);

        var (first, cut) = (rift.Bot[0], rift.Bot[1]);
        (Leg Where, TimelineEventKind Doing, Facing? Facing) At(long milliTick)
        {
            var (permille, sub) = Runs.MomentAt(RiftWork, milliTick);
            return rift.LaneAt(0, permille, sub)!.Value;
        }

        Assert.That(At(2_000).Where.Permille, Is.EqualTo(FlightProfile.Distance(first, 2_000)));
        Assert.That(At(2_000).Facing, Is.EqualTo(new Facing(first.To, null, 0, Burning: true)));
        Assert.That(At(cut.Start * 1000L).Facing, Is.EqualTo(new Facing(first.Faces, null, 0, Burning: false)), "cutting, it faces the rock");
    }

    [Test]
    public void TheSameMoment_IsAlwaysTheSamePose()
    {
        var rift = SiteTimelines.Rift(RiftWork);
        for (var p = 0; p <= 1000; p += 7)
        {
            var moment = new TripMoment(MissionPhase.Working, p, 500, 1000);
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
                E(TimelineEventKind.Look, "away", "away", 400, 500),
            });

        Assert.That(timeline.LaneAt(0, 50), Is.EqualTo((new Leg(Landing, Landing, 0), TimelineEventKind.Hold, (Facing?)null)), "before the first");
        Assert.That(timeline.LaneAt(0, 300), Is.EqualTo((new Leg("away", "away", 0), TimelineEventKind.Hold, (Facing?)null)), "in a gap");
        Assert.That(timeline.LaneAt(0, 900), Is.EqualTo((new Leg("away", "away", 0), TimelineEventKind.Hold, (Facing?)null)), "after the last");
        Assert.That(timeline.LaneAt(0, 450), Is.EqualTo((new Leg("away", "away", 500), TimelineEventKind.Look, (Facing?)null)), "inside one");
    }

    [Test]
    public void ABotWithNoEvents_IsAboard()
    {
        var empty = new MissionTimeline(Array.Empty<TimelineEvent>());

        Assert.That(empty.Bot, Is.Empty);
        Assert.That(empty.LaneAt(0, 500), Is.Null);
        Assert.That(Working(empty, 500).Crew, Is.EqualTo(new CrewPose?[] { null }));
    }

    [Test]
    public void ASiteWithNoScene_HasNoTimeline()
    {
        Assert.That(SiteTimelines.For(new StratumId("nowhere"), RiftWork, hidden: false), Is.Null);
        Assert.That(SiteTimelines.Sites, Is.EquivalentTo(new[] { new StratumId("shallow_rift"), new StratumId("native_day_behind"), Fights.ShipWreck, new StratumId("lost_freighter") }));
        Assert.That(SiteTimelines.For(new StratumId("shallow_rift"), RiftWork, hidden: false)!.Bot, Is.EqualTo(SiteTimelines.Rift(RiftWork).Bot));
    }

    /// <summary>
    /// A field not yet seen is a craft's flight and nothing else (seeded rock field spec, Decision 9): the feed traces the
    /// station and shifts the craft in, with no rock placed, no miner flying and no word that the scene is missing.
    /// </summary>
    [Test]
    public void ARiftTrip_WhoseRunIsWithheld_IsTheCraftsFlight()
    {
        var unseen = SiteTimelines.For(new StratumId("shallow_rift"), null, hidden: false)!;

        Assert.That(unseen.Placed, Is.Null, "a placed rock would be drawn");
        Assert.That(unseen.Lanes.SelectMany(l => l), Is.Empty);

        var seen = SiteTimelines.Rift(Runs.Of(2));
        foreach (var phase in new[] { MissionPhase.Preparing, MissionPhase.Outbound })
            for (var p = 0; p <= 1000; p += 50)
            {
                var moment = new TripMoment(phase, p, null, p);
                var (before, after) = (StagePose.At(moment, unseen), StagePose.At(moment, seen));
                Assert.That(before.Craft, Is.EqualTo(after.Craft), $"{phase} {p}: the craft flies as it does with the run known");
                Assert.That(before.Crew.Concat(after.Crew), Is.All.Null, $"{phase} {p}: all aboard");
                Assert.That(unseen.WorkAt(moment), Is.Zero);
            }
    }

    [Test]
    public void TheCrew_HasOnePosePerLane_AndTheFirstIsTheBots()
    {
        var rift = SiteTimelines.Rift(Runs.Of(2));

        for (var p = 0; p <= 1000; p += 7)
        {
            var moment = new TripMoment(MissionPhase.Working, p, 500, 1000);
            var pose = StagePose.At(moment, rift);

            Assert.That(pose.Crew, Has.Count.EqualTo(2), $"p={p}");
            Assert.That(pose.Crew[0], Is.EqualTo(new CrewPose(pose.Bot!, pose.Doing!.Value, pose.BotFacing)), $"p={p}");
            var lane1 = rift.LaneAt(1, p);
            Assert.That(pose.Crew[1], Is.EqualTo(lane1 is { } l ? new CrewPose(l.Where, l.Doing, l.Facing) : null), $"p={p}");
            Assert.That(pose, Is.EqualTo(StagePose.At(moment with { }, rift)), $"p={p}: the same moment is the same pose");
        }

        foreach (var phase in new[] { MissionPhase.Preparing, MissionPhase.Outbound, MissionPhase.Inbound, MissionPhase.Delivered })
            Assert.That(StagePose.At(new TripMoment(phase, 500, 500, 1000), rift).Crew, Is.EqualTo(new CrewPose?[] { null, null }), $"{phase}: all aboard");
    }

    [Test]
    public void OneBotsPose_HasOneCrewPose_AndNoFurther()
    {
        var rift = SiteTimelines.Rift(RiftWork);
        var pose = StagePose.At(new TripMoment(MissionPhase.Working, 100, 300, 1000), rift);

        Assert.That(pose.Crew, Is.EqualTo(new CrewPose?[] { new CrewPose(pose.Bot!, pose.Doing!.Value, pose.BotFacing) }));
        Assert.That(pose.FurtherCrew, Is.Null, "a one-bot pose is the record it always was");
        Assert.That(pose.Lane(0).Where, Is.EqualTo(pose.Bot));
        Assert.That(pose.Lane(1).Where, Is.Null, "a scene that knows of a second lane first finds nobody in it");
        Assert.That(StagePose.At(new TripMoment(MissionPhase.Preparing, 0, 0, 1000), rift).Crew, Is.EqualTo(new CrewPose?[] { null }));
    }

    [Test]
    public void ATimelinesPlaces_IncludeEveryLanesDock()
    {
        Assert.That(SiteTimelines.Rift(Runs.Of(2)).Places, Does.Contain("dock").And.Contain("dock_2"));
        Assert.That(SiteTimelines.Rift(RiftWork).Places, Does.Not.Contain("dock_2"));
    }

    [Test]
    public void ATimelinesOwnPlaces_AreAmongThoseItNames()
    {
        var own = new Dictionary<string, (int X, int Y)> { ["dock"] = (1, 2), ["stand_1"] = (3, 4), ["rock_1"] = (5, 6) };
        var timeline = new MissionTimeline(
            new[] { new TimelineEvent(TimelineEventKind.Fly, "dock", "stand_1", 0, 500, "rock_1") },
            Placed: own);
        var empty = new Dictionary<string, (int X, int Y)>();

        Assert.That(timeline.MissingFrom(empty), Is.Empty);
        Assert.That((timeline with { Placed = null }).MissingFrom(empty), Is.EquivalentTo(own.Keys),
            "with no places of its own, the sidecar has to place them all");
    }

    [Test]
    public void APlaceInBoth_IsTheTimelinesOwn()
    {
        var sidecar = new Dictionary<string, (int X, int Y)> { ["dock"] = (1, 1), ["landing"] = (2, 2) };
        var timeline = new MissionTimeline(Array.Empty<TimelineEvent>(),
            Placed: new Dictionary<string, (int X, int Y)> { ["dock"] = (9, 9) });

        Assert.That(timeline.PlacesOver(sidecar), Is.EquivalentTo(new Dictionary<string, (int X, int Y)>
        {
            ["dock"] = (9, 9),
            ["landing"] = (2, 2),
        }));
        Assert.That((timeline with { Placed = null }).PlacesOver(sidecar), Is.SameAs(sidecar));
    }

    private static StagePose Working(MissionTimeline timeline, int permille) =>
        StagePose.At(new TripMoment(MissionPhase.Working, permille, 500, 1000), timeline);
}
