using Dimenship.Core.Programs;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class DemoTimelinesTests
{
    private const string Landing = CorridorWatch.Landing, Alcove = CorridorWatch.Alcove, Corner = CorridorWatch.Corner;

    private static MissionSubject Nearest(ContactClass of) => new(MissionSelector.Nearest, of);
    private static MissionSubject Farthest(ContactClass of) => new(MissionSelector.Farthest, of);
    private static MissionAction Toward(MissionSubject subject) => new(MissionActionKind.MoveToward, subject);
    private static MissionAction Target(MissionSubject subject) => new(MissionActionKind.Target, subject);
    private static MissionCondition Distance(MissionSubject subject, Comparison comparison, int metres) =>
        new(MissionConditionKind.ContactDistance, subject, comparison, metres);
    private static MissionRule Rule(MissionCondition? when, params MissionStatement[] then) => new(when, then);
    private static MissionRule Rule(int priority, MissionCondition? when, params MissionStatement[] then) => new(when, then, priority);

    private static MissionTimeline Of(MissionProgram program) =>
        DemoTimelines.DayBehind(CorridorWatch.Walk(program));

    private static TimelineEvent E(TimelineEventKind kind, string from, string to, int start, int end) =>
        new(kind, from, to, start, end);

    private static MissionAction Do(MissionActionKind kind) => new(kind);

    private static readonly MissionCondition Holding =
        new(MissionConditionKind.SelfHolds, Comparison: Comparison.GreaterOrEqual, Value: 1, Cargo: CorridorWatch.Recording);

    /// <summary>At cover: the alcove and the corner both are.</summary>
    private static readonly MissionCondition AtCover = Distance(Nearest(ContactClass.Cover), Comparison.LessThan, 1);

    /// <summary>The fix with its second rule, the one that brings the recording home, replaced or removed.</summary>
    private static MissionProgram FixWithRuleTwo(MissionRule? rule) => new(
        new[] { CorridorWatch.Uploaded.Rules[0] }
            .Concat(rule is null ? Array.Empty<MissionRule>() : new[] { rule })
            .Append(CorridorWatch.Uploaded.Rules[2])
            .ToList());

    /// <summary>The fix with no rule to bring the recording home: it stalls holding it.</summary>
    private static MissionProgram StallsHoldingTheRecording => FixWithRuleTwo(null);

    /// <summary>The fix whose second rule walks the recording back to the alcove rather than returning with it.</summary>
    private static MissionProgram WalksTheRecordingToTheAlcove =>
        FixWithRuleTwo(Rule(50, Holding, Toward(Farthest(ContactClass.Cover))));

    /// <summary>The fix whose second rule detours by the alcove before returning: Recorded, by a long tail.</summary>
    private static MissionProgram DetoursHome => FixWithRuleTwo(Rule(50, Holding, new MissionBranch(
        new[] { new MissionArm(Distance(Nearest(ContactClass.Objective), Comparison.LessThan, 30), new MissionStatement[] { Toward(Farthest(ContactClass.Cover)) }) },
        new MissionStatement[] { Do(MissionActionKind.ReturnToCraft) })));

    /// <summary>The preset: straight into reach and recording at once, at the corner before the patrol is.</summary>
    private static MissionProgram IsSpottedOnOneMove => CorridorWatch.Preset;

    /// <summary>
    /// To the alcove, then into reach, then darting back to the alcove whenever the drone is in the
    /// sensor's range and back again, until a dart is made in its sight: a long way to the alarm.
    /// </summary>
    private static MissionProgram IsSpottedAfterManyMoves => new(new[]
    {
        Rule(20, Distance(Nearest(ContactClass.Cover), Comparison.GreaterThan, 5), Toward(Nearest(ContactClass.Cover))),
        Rule(10, null, Target(Nearest(ContactClass.Objective))),
        Rule(30, Distance(Nearest(ContactClass.Hostile), Comparison.LessThan, 30), Toward(Farthest(ContactClass.Cover))),
    });

    /// <summary>
    /// Whether the craft has to recall the bot: the walk ran out of rules away from the landing. A
    /// spotted walk is brought home by its alarm and a returned one by its own rule, so neither is.
    /// </summary>
    private static bool NeedsARecall(MissionWalk walk) =>
        walk.Outcome.Kind == OutcomeKind.Stalled
        && walk.Steps.Count > 0
        && walk.Steps[^1].Kind != WalkStepKind.ReturnToCraft
        && walk.Steps[^1].Waypoint != Landing;

    /// <summary>
    /// The programs the animation has to cope with: the two the demo plays, four odd shapes, and
    /// the final review's counter-examples (a recording held with no way home, a recording walked home, a
    /// long tail after the recording, and an alarm reached too early and too late).
    /// </summary>
    private static IEnumerable<(string Name, MissionProgram Program)> Programs()
    {
        yield return ("preset", CorridorWatch.Preset);
        yield return ("fix", CorridorWatch.Uploaded);
        yield return ("empty", new MissionProgram(Array.Empty<MissionRule>()));
        yield return ("never reaches the corner", new MissionProgram(new[] { Rule(null, Toward(Nearest(ContactClass.Cover))) }));
        yield return ("returns empty", new MissionProgram(new[]
        {
            Rule(10, null, Toward(Nearest(ContactClass.Cover))),
            Rule(AtCover, Do(MissionActionKind.ReturnToCraft)),
        }));
        yield return ("bounces", new MissionProgram(new[]
        {
            Rule(AtCover, Toward(Farthest(ContactClass.Cover))),
            Rule(null, Toward(Nearest(ContactClass.Cover))),
        }));
        yield return ("stalls holding the recording", StallsHoldingTheRecording);
        yield return ("walks the recording to the alcove", WalksTheRecordingToTheAlcove);
        yield return ("detours home", DetoursHome);
        yield return ("is spotted on one move", IsSpottedOnOneMove);
        yield return ("is spotted after many moves", IsSpottedAfterManyMoves);
    }

    [Test]
    public void ThePresetsTrip_TripsTheAlarm_WhileThePatrolIsAtTheCorner()
    {
        var bot = Of(CorridorWatch.Preset).Bot;

        Assert.That(bot, Is.EqualTo(new[]
        {
            E(TimelineEventKind.Move, Landing, Corner, 0, 396),
            E(TimelineEventKind.Alarm, Corner, Corner, 396, 546),
            E(TimelineEventKind.Return, Corner, Landing, 546, 746),
        }));
        var alarm = bot.Single(e => e.Kind == TimelineEventKind.Alarm);
        Assert.That(alarm.Start, Is.GreaterThanOrEqualTo(DemoTimelines.PatrolArrives));
        Assert.That(alarm.End, Is.LessThanOrEqualTo(DemoTimelines.PatrolLeaves));
    }

    [Test]
    public void TheFixesTrip_WaitsThePatrolOut_ThenRecordings()
    {
        var bot = Of(CorridorWatch.Uploaded).Bot;

        Assert.That(bot, Is.EqualTo(new[]
        {
            E(TimelineEventKind.Move, Landing, Corner, 0, 396),
            E(TimelineEventKind.Wait, Corner, Corner, 396, 714),
            E(TimelineEventKind.Record, Corner, Corner, 714, 809),
            E(TimelineEventKind.Return, Corner, Landing, 809, 1000),
        }));
        Assert.That(bot.Single(e => e.Kind == TimelineEventKind.Record).Start,
            Is.GreaterThanOrEqualTo(DemoTimelines.PatrolLeaves));
    }

    [Test]
    public void TheFixesWait_EndsWhereTheHoldLetGo_WithTheDroneOutOfSightOfTheCorner()
    {
        var timeline = Of(CorridorWatch.Uploaded);
        var wait = timeline.Bot.Single(e => e.Kind == TimelineEventKind.Wait);

        // The hold lets go with the drone at 61 m, 25 m from the corner, on its way home from 52 to
        // 80 over 650 to 850: 650 + 9 x 200 / 28.
        Assert.That(wait.End, Is.EqualTo(650 + (9 * 200 / 28)));

        // Where the patrol then stands, as a share of its way home, is that far along it.
        var patrol = timeline.PatrolAt(wait.End)!;
        Assert.That(patrol.Permille, Is.EqualTo(ShellMath.Permille(wait.End - DemoTimelines.PatrolLeaves, DemoTimelines.PatrolHome - DemoTimelines.PatrolLeaves)));
        Assert.That(61 - 36, Is.GreaterThan(CorridorWatch.DroneSight), "the bot is out of the drone's sight by then");
    }

    [Test]
    public void ThePatrol_IsTheSameForEveryProgram()
    {
        var preset = Of(CorridorWatch.Preset).Patrol;

        Assert.That(preset, Is.Not.Empty);
        foreach (var (name, program) in Programs())
            Assert.That(Of(program).Patrol, Is.EqualTo(preset), name);
    }

    [Test]
    public void EveryDayBehindTrip_EndsWithTheBotAtTheLanding_InsideTheWorkSpan()
    {
        foreach (var (name, program) in Programs())
        {
            var bot = Of(program).Bot;

            if (bot.Count == 0)
            {
                Assert.That(program.Rules, Is.Empty, $"{name}: only a program that never moved has no bot events");
                continue;
            }

            Assert.That(bot[^1].To, Is.EqualTo(Landing), name);
            Assert.That(bot[^1].End, Is.LessThanOrEqualTo(1000), name);
            for (var i = 0; i < bot.Count; i++)
            {
                Assert.That(bot[i].Start, Is.GreaterThanOrEqualTo(0), name);
                Assert.That(bot[i].Start, Is.LessThan(bot[i].End), $"{name}: event {i} has length");
                if (i > 0)
                {
                    Assert.That(bot[i].Start, Is.GreaterThanOrEqualTo(bot[i - 1].End), $"{name}: event {i} overlaps");
                    Assert.That(bot[i].From, Is.EqualTo(bot[i - 1].To), $"{name}: event {i} starts where the last ended");
                }
            }
        }
    }

    /// <summary>
    /// The animation shows what the bot did and reads as the debrief does: an alarm exactly when
    /// the walk was spotted, a recording exactly when the walk recorded, and a recording carried home by
    /// a return only when it was recorded. A walk that stalled away from the landing stands idle
    /// and is recalled at the very end, so a stall never looks like a homecoming.
    /// </summary>
    [Test]
    public void TheAnimation_NeverContradictsTheDebrief()
    {
        foreach (var (name, program) in Programs())
        {
            var walk = CorridorWatch.Walk(program);
            var bot = DemoTimelines.DayBehind(walk).Bot;
            var kinds = bot.Select(e => e.Kind).ToList();
            var tookARecording = walk.Steps.Any(s => s.Kind == WalkStepKind.Record);

            Assert.That(kinds.Contains(TimelineEventKind.Alarm), Is.EqualTo(walk.Outcome.Kind == OutcomeKind.Spotted), name);
            Assert.That(kinds.Contains(TimelineEventKind.Record), Is.EqualTo(tookARecording), name);

            if (walk.Outcome.Kind != OutcomeKind.Recorded && NeedsARecall(walk))
            {
                Assert.That(bot[^1].Kind, Is.EqualTo(TimelineEventKind.Return), $"{name}: recalled");
                Assert.That(bot[^1].Start, Is.EqualTo(800), $"{name}: the recall waits for the end of the work");
                Assert.That(bot[^1].End, Is.EqualTo(1000), name);
                Assert.That(bot[^2].End, Is.LessThan(800), $"{name}: the bot stands idle before the recall");
            }
        }
    }

    /// <summary>
    /// The moments that meet the patrol sit on the patrol, whatever the route before them: a
    /// recording taken on a recorded trip is taken after the patrol has left the corner, and an alarm
    /// sounds while the patrol stands at its watch. Scaling a long layout to the span once dragged
    /// both off the patrol, which is not scaled.
    /// </summary>
    [Test]
    public void TheMomentsThatMeetThePatrol_StayOnIt_HoweverLongTheRoute()
    {
        foreach (var (name, program) in Programs())
        {
            var walk = CorridorWatch.Walk(program);
            var bot = DemoTimelines.DayBehind(walk).Bot;

            if (walk.Outcome.Kind == OutcomeKind.Recorded)
            {
                foreach (var recording in bot.Where(e => e.Kind == TimelineEventKind.Record))
                    Assert.That(recording.Start, Is.GreaterThanOrEqualTo(DemoTimelines.PatrolLeaves), $"{name}: recorded in front of the patrol");
            }

            if (walk.Outcome.Kind == OutcomeKind.Spotted)
            {
                var alarm = bot.Single(e => e.Kind == TimelineEventKind.Alarm);
                Assert.That(alarm.Start, Is.GreaterThanOrEqualTo(DemoTimelines.PatrolArrives), $"{name}: alarmed before the patrol arrived");
                Assert.That(alarm.Start, Is.LessThan(DemoTimelines.PatrolLeaves), $"{name}: alarmed after the patrol left");
            }
        }
    }

    [Test]
    public void AWalkThatStallsHoldingTheRecording_StandsAtTheCorner_UntilTheCraftRecallsIt()
    {
        Assert.That(Of(StallsHoldingTheRecording).Bot, Is.EqualTo(new[]
        {
            E(TimelineEventKind.Move, Landing, Corner, 0, 396),
            E(TimelineEventKind.Wait, Corner, Corner, 396, 714),
            E(TimelineEventKind.Record, Corner, Corner, 714, 750),
            E(TimelineEventKind.Return, Corner, Landing, 800, 1000),
        }));
    }

    [Test]
    public void ABotAtTheCornerBeforeThePatrol_StandsThere_UntilThePatrolArrives_ThenTripsTheAlarm()
    {
        // No program reaches the corner that early now that a walk's length is its metres (the
        // preset arrives at 396), so the walk is written by hand: 18 m, drawn over 198.
        var early = new MissionWalk(
            new MissionOutcome(OutcomeKind.Spotted, "", Array.Empty<string>()),
            new[] { new WalkStep(WalkStepKind.MoveTo, "cellar", 1, 18), new WalkStep(WalkStepKind.Spotted, "cellar", 1, 18) });

        Assert.That(DemoTimelines.DayBehind(early).Bot, Is.EqualTo(new[]
        {
            E(TimelineEventKind.Move, Landing, "cellar", 0, 198),
            E(TimelineEventKind.Alarm, "cellar", "cellar", DemoTimelines.PatrolArrives, 500),
            E(TimelineEventKind.Return, "cellar", Landing, 500, 700),
        }));
    }

    /// <summary>The shipped Rift flown by one bot on Nearest Rock, on some seed's field.</summary>
    private static FieldRun RiftWork => Runs.Of(1);

    [Test]
    public void Rift_LaysOneLanePerBot_FromTheRun()
    {
        var run = Runs.Of(2);
        var rift = DemoTimelines.Rift(run);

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
            var rift = DemoTimelines.Rift(run);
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
        var at = DemoTimelines.Rift(run).WorkAt(new TripMoment(phase, 500, 500, 1000));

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
        var rift = DemoTimelines.Rift(run);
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
        var rift = DemoTimelines.Rift(run);
        var mission = new MissionState(
            new MissionId(1), Runs.RiftId, new ExecutorId("dock_a"), MissionKind.Mining, MissionPhase.Working, 0, null,
            new[] { new ItemAmount(Runs.Miner, 2_000) }, new[] { 1, 2 }, new StorageId("dock_a_hold"), SiteWork.Of(Runs.Rift, run, 2), run);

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
        var placed = DemoTimelines.Rift(run).Placed!;

        Assert.That(placed.Keys.Count(k => k.StartsWith("rock_")), Is.EqualTo(run.Rocks.Count));
        for (var k = 1; k <= run.Rocks.Count; k++)
        {
            var (x, y) = placed[DemoTimelines.RockPlace(k)];
            Assert.That(x, Is.EqualTo(230 + (run.Rocks[k - 1].At.X * 0.0015)).Within(0.5), $"rock {k}");
            Assert.That(y, Is.EqualTo(150 + (run.Rocks[k - 1].At.Y * 0.0015)).Within(0.5), $"rock {k}");
        }
    }

    /// <summary>A lane leaves from its bot's bay: one bot flown from bay 2 leaves from the second dock.</summary>
    [Test]
    public void Rift_LeavesFromEachBotsBay()
    {
        var run = FieldRun.Of(Runs.Rift, Runs.Dock, new[] { new CrewMember(Runs.Miner, Runs.NearestRock, Bay: 2) }, Vessel.Catalog, Runs.AnySeed);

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
        var rift = DemoTimelines.Rift(run);

        for (var b = 0; b < bots; b++)
        {
            Assert.That(rift.Lanes[b].Where(e => e.Kind == TimelineEventKind.Cut).Select(e => e.Face),
                Is.EqualTo(run.Bots[b].Where(l => l.Kind == LegKind.Cut).Select(l => $"rock_{l.Rock}")));
        }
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
        Assert.That(rift.Patrol, Is.Empty);
        Assert.That(rift.PatrolAt(500), Is.Null);
    }

    [Test]
    public void TheRiftsBot_IsTheMiner_AndTheCorridorsTheWalker()
    {
        Assert.That(DemoTimelines.Rift(RiftWork).BotGlyph, Is.EqualTo("miner"));
        Assert.That(Of(CorridorWatch.Preset).BotGlyph, Is.EqualTo("bot"));
    }

    [Test]
    public void AFlight_IsEasedByTheProfile_AndFacesItsWay()
    {
        var rift = DemoTimelines.Rift(RiftWork);

        var (first, cut) = (rift.Bot[0], rift.Bot[1]);
        (Leg Where, TimelineEventKind Doing, Facing? Facing) At(long milliTick)
        {
            var (permille, sub) = Runs.MomentAt(RiftWork, milliTick);
            return rift.BotWithFacing(permille, sub);
        }

        Assert.That(At(2_000).Where.Permille, Is.EqualTo(FlightProfile.Distance(first, 2_000)));
        Assert.That(At(2_000).Facing, Is.EqualTo(new Facing(first.To, null, 0, Burning: true)));
        Assert.That(At(cut.Start * 1000L).Facing, Is.EqualTo(new Facing(first.Faces, null, 0, Burning: false)), "cutting, it faces the rock");
    }

    [Test]
    public void TheSameMoment_IsAlwaysTheSamePose()
    {
        var rift = DemoTimelines.Rift(RiftWork);
        for (var p = 0; p <= 1000; p += 7)
        {
            var moment = new TripMoment(MissionPhase.Working, p, 500, 1000);
            Assert.That(StagePose.At(moment, rift), Is.EqualTo(StagePose.At(moment with { }, rift)), $"p={p}");
        }
    }

    [Test]
    public void TheCorridorsBot_HasNoFacing()
    {
        var pose = StagePose.At(new TripMoment(MissionPhase.Working, 100, 300, 1000), Of(CorridorWatch.Preset));

        Assert.That(pose.BotFacing, Is.Null);
    }

    [Test]
    public void ThePose_HasTheBotAboard_UntilTheCraftHasShiftedIn()
    {
        var timeline = Of(CorridorWatch.Preset);
        var post = new Leg("patrol_post", "patrol_post", 0);

        var preparing = StagePose.At(new TripMoment(MissionPhase.Preparing, 400, 40, 1000), timeline);
        Assert.That(preparing, Is.EqualTo(new StagePose(new CraftShift(CraftPresence.Absent, 0), null, null, post)));

        var outbound = StagePose.At(new TripMoment(MissionPhase.Outbound, 600, 200, 1000), timeline);
        Assert.That(outbound, Is.EqualTo(new StagePose(new CraftShift(CraftPresence.Awaited, 0), null, null, post)));

        var working = StagePose.At(new TripMoment(MissionPhase.Working, 100, 400, 1000), timeline);
        Assert.That(working.Craft, Is.EqualTo(new CraftShift(CraftPresence.Present, 0)));
        Assert.That(working.Bot, Is.EqualTo(new Leg(Landing, Corner, 252)), "a hundred permille into a walk of 396");
        Assert.That(working.Doing, Is.EqualTo(TimelineEventKind.Move));
        Assert.That(working.Patrol, Is.EqualTo(post));

        var inbound = StagePose.At(new TripMoment(MissionPhase.Inbound, 150, 800, 1000), timeline);
        Assert.That(inbound, Is.EqualTo(new StagePose(new CraftShift(CraftPresence.ShiftingOut, 500), null, null, post)));

        foreach (var phase in new[] { MissionPhase.Unloading, MissionPhase.Delivered })
        {
            var home = StagePose.At(new TripMoment(phase, 1000, 1000, 1000), timeline);
            Assert.That(home, Is.EqualTo(new StagePose(new CraftShift(CraftPresence.Absent, 0), null, null, post)), phase.ToString());
        }
    }

    [Test]
    public void ThePose_RaisesTheAlarm_OnlyDuringTheAlarm()
    {
        var timeline = Of(CorridorWatch.Preset);

        Assert.That(StagePose.At(new TripMoment(MissionPhase.Working, 475, 0, 1000), timeline).Alarm, Is.True);
        Assert.That(StagePose.At(new TripMoment(MissionPhase.Working, 300, 0, 1000), timeline).Alarm, Is.False);
        Assert.That(StagePose.At(new TripMoment(MissionPhase.Working, 600, 0, 1000), timeline).Alarm, Is.False);
    }

    [Test]
    public void BetweenEvents_TheBotStandsWhereTheLastOneLeftIt()
    {
        var timeline = new MissionTimeline(
            new[]
            {
                E(TimelineEventKind.Move, Landing, Alcove, 100, 200),
                E(TimelineEventKind.Record, Alcove, Alcove, 400, 500),
            },
            Array.Empty<TimelineEvent>());

        Assert.That(timeline.BotAt(50), Is.EqualTo((new Leg(Landing, Landing, 0), TimelineEventKind.Hold)), "before the first");
        Assert.That(timeline.BotAt(300), Is.EqualTo((new Leg(Alcove, Alcove, 0), TimelineEventKind.Hold)), "in a gap");
        Assert.That(timeline.BotAt(900), Is.EqualTo((new Leg(Alcove, Alcove, 0), TimelineEventKind.Hold)), "after the last");
        Assert.That(timeline.BotAt(450), Is.EqualTo((new Leg(Alcove, Alcove, 500), TimelineEventKind.Record)), "inside one");
    }

    [Test]
    public void ABotWithNoEvents_IsAboard()
    {
        var empty = Of(new MissionProgram(Array.Empty<MissionRule>()));

        Assert.That(empty.Bot, Is.Empty);
        Assert.That(empty.LaneAt(0, 500), Is.Null);
        Assert.That(Working(empty, 500).Crew, Is.EqualTo(new CrewPose?[] { null }));
    }

    [Test]
    public void ASiteWithNoScene_HasNoTimeline()
    {
        Assert.That(DemoTimelines.For(new StratumId("nowhere"), RiftWork), Is.Null);
        Assert.That(DemoTimelines.Sites, Is.EquivalentTo(new[] { new StratumId("shallow_rift"), new StratumId("native_day_behind") }));
        Assert.That(DemoTimelines.For(new StratumId("shallow_rift"), RiftWork)!.Bot, Is.EqualTo(DemoTimelines.Rift(RiftWork).Bot));
    }

    /// <summary>
    /// A field not yet seen is a craft's flight and nothing else (seeded rock field spec, Decision 9): the feed traces the
    /// station and shifts the craft in, with no rock placed, no miner flying and no word that the scene is missing.
    /// </summary>
    [Test]
    public void ARiftTrip_WhoseRunIsWithheld_IsTheCraftsFlight()
    {
        var unseen = DemoTimelines.For(new StratumId("shallow_rift"), null)!;

        Assert.That(unseen.Placed, Is.Null, "a placed rock would be drawn");
        Assert.That(unseen.Lanes.SelectMany(l => l), Is.Empty);
        Assert.That(unseen.BotGlyph, Is.EqualTo("miner"), "the glyph the crew comes out as");

        var seen = DemoTimelines.Rift(Runs.Of(2));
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
        var rift = DemoTimelines.Rift(Runs.Of(2));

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
        var rift = DemoTimelines.Rift(RiftWork);
        var pose = StagePose.At(new TripMoment(MissionPhase.Working, 100, 300, 1000), rift);

        Assert.That(pose.Crew, Is.EqualTo(new CrewPose?[] { new CrewPose(pose.Bot!, pose.Doing!.Value, pose.BotFacing) }));
        Assert.That(pose.FurtherCrew, Is.Null, "a one-bot pose is the record it always was");
        Assert.That(StagePose.At(new TripMoment(MissionPhase.Preparing, 0, 0, 1000), rift).Crew, Is.EqualTo(new CrewPose?[] { null }));
    }

    [Test]
    public void ATimelinesPlaces_IncludeEveryLanesDock()
    {
        Assert.That(DemoTimelines.Rift(Runs.Of(2)).Places, Does.Contain("dock").And.Contain("dock_2"));
        Assert.That(DemoTimelines.Rift(RiftWork).Places, Does.Not.Contain("dock_2"));
    }

    [Test]
    public void ATimelinesOwnPlaces_AreAmongThoseItNames()
    {
        var own = new Dictionary<string, (int X, int Y)> { ["dock"] = (1, 2), ["stand_1"] = (3, 4), ["rock_1"] = (5, 6) };
        var timeline = new MissionTimeline(
            new[] { new TimelineEvent(TimelineEventKind.Fly, "dock", "stand_1", 0, 500, "rock_1") },
            Array.Empty<TimelineEvent>(),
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
        var timeline = new MissionTimeline(Array.Empty<TimelineEvent>(), Array.Empty<TimelineEvent>(),
            Placed: new Dictionary<string, (int X, int Y)> { ["dock"] = (9, 9) });

        Assert.That(timeline.PlacesOver(sidecar), Is.EquivalentTo(new Dictionary<string, (int X, int Y)>
        {
            ["dock"] = (9, 9),
            ["landing"] = (2, 2),
        }));
        Assert.That((timeline with { Placed = null }).PlacesOver(sidecar), Is.SameAs(sidecar));
    }

    [Test]
    public void TheDayBehind_HasOneLane()
    {
        var corridor = Of(CorridorWatch.Preset);

        Assert.That(corridor.Lanes, Has.Count.EqualTo(1));
        Assert.That(corridor.Lanes[0], Is.SameAs(corridor.Bot));
        Assert.That(corridor.LaneAt(0, 900), Is.EqualTo(corridor.BotWithFacing(900)), "lane 0 stands where the bot stands");
    }

    [Test]
    public void TheDayBehind_IsTheUploadedMissionsTrip()
    {
        var trip = DemoTimelines.For(new StratumId("native_day_behind"), null)!;

        Assert.That(trip.Bot, Is.EqualTo(Of(CorridorWatch.Uploaded).Bot));
    }

    // The cleaner: the witness the recording names, walking the corridor once (demo design, Decision 8).

    private static StagePose Working(MissionTimeline timeline, int permille) =>
        StagePose.At(new TripMoment(MissionPhase.Working, permille, 500, 1000), timeline);

    [Test]
    public void TheCleanerWalksPastTheCorner_WhileTheFixedProgramRecords()
    {
        var timeline = Of(CorridorWatch.Uploaded);
        var record = timeline.Bot.Single(e => e.Kind == TimelineEventKind.Record);
        var walk = timeline.Cleaner!.Single();

        Assert.That(walk.Kind, Is.EqualTo(TimelineEventKind.Move));
        Assert.That(walk.Start, Is.LessThanOrEqualTo(record.Start - 40));
        Assert.That(walk.End, Is.GreaterThanOrEqualTo(record.End + 40));
        Assert.That((walk.From, walk.To), Is.EqualTo(("cleaner_in", "cleaner_out")));
    }

    [Test]
    public void TheBot_IsCamouflaged_OnlyWhileItHoldsAtCover_EasingInAndOut()
    {
        var timeline = Of(CorridorWatch.Uploaded);
        var wait = timeline.Bot.Single(e => e.Kind == TimelineEventKind.Wait);
        var middle = (wait.Start + wait.End) / 2;

        Assert.That(timeline.HiddenPermille(Working(timeline, middle)), Is.EqualTo(1000));
        Assert.That(timeline.HiddenPermille(Working(timeline, wait.Start)), Is.EqualTo(0));
        Assert.That(timeline.HiddenPermille(Working(timeline, wait.Start + 10)), Is.InRange(1, 999));
        Assert.That(timeline.HiddenPermille(Working(timeline, wait.Start - 50)), Is.EqualTo(0), "walking in");
        Assert.That(timeline.HiddenPermille(Working(timeline, wait.End + 20)), Is.EqualTo(0), "recording");
    }

    [Test]
    public void TheSpottedBot_IsNeverCamouflaged_BecauseItWasRecording()
    {
        var timeline = Of(CorridorWatch.Preset);

        for (var p = 0; p < 1000; p += 5)
            Assert.That(timeline.HiddenPermille(Working(timeline, p)), Is.EqualTo(0), $"at {p}");
    }

    [Test]
    public void TheRift_HasNowhereToHide()
    {
        Assert.That(DemoTimelines.Rift(RiftWork).Cover, Is.Null);
    }

    [Test]
    public void TheCleanersWalk_IsTheSameForEveryProgram()
    {
        Assert.That(Of(CorridorWatch.Preset).Cleaner, Is.EqualTo(Of(CorridorWatch.Uploaded).Cleaner));
    }

    [Test]
    public void TheCleaner_StandsOnlyWhileSheWalks()
    {
        var timeline = Of(CorridorWatch.Uploaded);
        var walk = timeline.Cleaner!.Single();

        Assert.That(Working(timeline, walk.Start - 1).Cleaner, Is.Null);
        Assert.That(Working(timeline, (walk.Start + walk.End) / 2).Cleaner, Is.EqualTo(new Leg("cleaner_in", "cleaner_out", 500)));
        Assert.That(Working(timeline, walk.End).Cleaner, Is.Null);
        Assert.That(StagePose.At(new TripMoment(MissionPhase.Inbound, 500, 900, 1000), timeline).Cleaner, Is.Null);
    }

    [Test]
    public void ATimelineWithNoCleaner_PosesNoCleaner()
    {
        var rift = DemoTimelines.Rift(RiftWork);
        Assert.That(rift.Cleaner, Is.Null);
        for (var p = 0; p <= 1000; p += 50)
            Assert.That(Working(rift, p).Cleaner, Is.Null, $"p={p}");
    }

    [Test]
    public void TwoPosesDifferingOnlyInTheCleaner_AreNotEqual()
    {
        var pose = Working(Of(CorridorWatch.Preset), 700);
        Assert.That(pose with { Cleaner = new Leg("cleaner_in", "cleaner_out", 10) },
            Is.Not.EqualTo(pose with { Cleaner = new Leg("cleaner_in", "cleaner_out", 20) }));
    }

    // The glance: the patrol is the point of interest for a moment when the bot meets it.

    [Test]
    public void TheSpottedTrip_LooksAtThePatrol_ForTheFirstHalfOfTheAlarm_ThenAtTheBotAgain()
    {
        var timeline = Of(CorridorWatch.Preset);
        var alarm = timeline.Bot.Single(e => e.Kind == TimelineEventKind.Alarm);
        var half = (alarm.Start + alarm.End) / 2;

        Assert.That(Working(timeline, alarm.Start - 1).PatrolInFocus, Is.False, "walking in");
        Assert.That(Working(timeline, alarm.Start).PatrolInFocus, Is.True, "the alarm goes up");
        Assert.That(Working(timeline, half - 1).PatrolInFocus, Is.True, "still the glance");
        Assert.That(Working(timeline, half).PatrolInFocus, Is.False, "back to the bot");
        Assert.That(Working(timeline, alarm.End).PatrolInFocus, Is.False, "fleeing");
    }

    [Test]
    public void TheFixedTrip_LooksAtThePatrol_AsTheBotStartsToWait_AndNotWhileItRecords()
    {
        var timeline = Of(CorridorWatch.Uploaded);
        var wait = timeline.Bot.Single(e => e.Kind == TimelineEventKind.Wait);
        var record = timeline.Bot.Single(e => e.Kind == TimelineEventKind.Record);

        Assert.That(Working(timeline, wait.Start).PatrolInFocus, Is.True);
        Assert.That(Working(timeline, wait.End - 1).PatrolInFocus, Is.False);
        Assert.That(Working(timeline, record.Start).PatrolInFocus, Is.False);
        Assert.That(Working(timeline, record.Start).Recording, Is.True);
        Assert.That(Working(timeline, wait.Start).Recording, Is.False);
    }

    [Test]
    public void TheGlance_FindsThePatrolAtItsWatch_OnEveryProgramThatMeetsIt()
    {
        // The glance is only worth a pan if the patrol is where the bot met it: at its watch, and
        // not still on its way there or already gone.
        foreach (var (name, program) in Programs())
        {
            var timeline = Of(program);
            for (var p = 0; p <= 1000; p++)
            {
                var pose = Working(timeline, p);
                if (pose.PatrolInFocus && pose.Alarm)
                    Assert.That(pose.Patrol, Is.EqualTo(new Leg("patrol_watch", "patrol_watch", pose.Patrol!.Permille)), $"{name} p={p}");
            }
        }
    }

    [Test]
    public void ASiteWithNoPatrol_AndABotAboard_NeverGlance()
    {
        var rift = DemoTimelines.Rift(RiftWork);
        for (var p = 0; p <= 1000; p += 25)
            Assert.That(Working(rift, p).PatrolInFocus, Is.False, $"rift p={p}");

        var corridor = Of(CorridorWatch.Preset);
        Assert.That(StagePose.At(new TripMoment(MissionPhase.Outbound, 500, 100, 1000), corridor).PatrolInFocus, Is.False);
        Assert.That(StagePose.At(new TripMoment(MissionPhase.Inbound, 500, 900, 1000), corridor).PatrolInFocus, Is.False);
    }
}
