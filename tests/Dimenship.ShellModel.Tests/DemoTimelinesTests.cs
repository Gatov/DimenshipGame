using Dimenship.Core.Programs;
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
        new[] { DemoPlaythrough.AuthoredFix.Rules[0] }
            .Concat(rule is null ? Array.Empty<MissionRule>() : new[] { rule })
            .Append(DemoPlaythrough.AuthoredFix.Rules[2])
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
        yield return ("fix", DemoPlaythrough.AuthoredFix);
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
        var bot = Of(DemoPlaythrough.AuthoredFix).Bot;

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
        var timeline = Of(DemoPlaythrough.AuthoredFix);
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

    /// <summary>The shipped Rift's work under the shipped dock's hold: four sorties.</summary>
    private static SiteWork RiftWork => SiteWork.Of(
        Vessel.Catalog.Stratum(new StratumId("shallow_rift"))!,
        Vessel.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!.CraftHold);

    /// <summary>The corridor's work: a timed site, with no sorties.</summary>
    private static SiteWork DayBehindWork => SiteWork.Of(Vessel.Catalog.Stratum(new StratumId("native_day_behind"))!, craftHold: null);

    /// <summary>A Rift-shaped work of <paramref name="sorties"/> sorties.</summary>
    private static SiteWork Sorties(int sorties) => new(sorties * 40L, sorties, 20000, new ItemId("matter_mix"), sorties * 20000L);

    [Test]
    public void TheRift_TilesTheWork_WithOneSlotPerSortie()
    {
        for (var n = 1; n <= SiteWork.MaxSorties; n++)
        {
            var bot = DemoTimelines.Rift(Sorties(n)).Bot;

            Assert.That(bot, Has.Count.EqualTo(5 * n), $"n={n}");
            Assert.That(bot[0].Start, Is.EqualTo(0), $"n={n}");
            Assert.That(bot[^1].End, Is.EqualTo(1000), $"n={n}");
            for (var i = 1; i < bot.Count; i++)
            {
                Assert.That(bot[i].Start, Is.EqualTo(bot[i - 1].End), $"n={n} event {i}");
                Assert.That(bot[i].End, Is.GreaterThan(bot[i].Start), $"n={n} event {i} has a length");
            }
        }
    }

    [Test]
    public void EachSortie_FliesOutCutsCollectsFliesHomeAndUnloads()
    {
        var bot = DemoTimelines.Rift(RiftWork).Bot;

        Assert.That(bot.Take(5), Is.EqualTo(new[]
        {
            new TimelineEvent(TimelineEventKind.Fly, "dock", "stand_1", 0, 75, Face: "rock_1"),
            new TimelineEvent(TimelineEventKind.Cut, "stand_1", "stand_1", 75, 125, Face: "rock_1"),
            new TimelineEvent(TimelineEventKind.Collect, "stand_1", "stand_1", 125, 175, Face: "rock_1"),
            new TimelineEvent(TimelineEventKind.Fly, "stand_1", "dock", 175, 237, Face: "landing"),
            new TimelineEvent(TimelineEventKind.Unload, "dock", "dock", 237, 250, Face: "landing"),
        }));
        Assert.That(bot.Skip(5).First().To, Is.EqualTo("stand_2"), "the next sortie works the next rock");
    }

    [Test]
    public void SortieBoundaries_AreTheKernelsSlotStarts()
    {
        foreach (var n in new[] { 3, 6, 7 })
        {
            var work = Sorties(n);
            var bot = DemoTimelines.Rift(work).Bot;
            for (var k = 0; k < n; k++)
            {
                Assert.That(bot[5 * k].Start, Is.EqualTo(work.RoundStart(k)), $"n={n} sortie {k}");
                Assert.That(work.RoundAt(bot[5 * k].Start), Is.EqualTo(k));
                Assert.That(work.RoundAt(bot[5 * k + 4].End - 1), Is.EqualTo(k), "the unload is still this sortie's");
            }
        }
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

        Assert.That(rift.BotAt(15).Where.Permille, Is.EqualTo(FlightProfile.Distance(200)), "a fifth of the way out in time");
        var pose = StagePose.At(new TripMoment(MissionPhase.Working, 10, 300), rift);
        Assert.That(pose.BotFacing, Is.EqualTo(new Facing("stand_1", null, 0, Burning: true)));
        Assert.That(StagePose.At(new TripMoment(MissionPhase.Working, 100, 300), rift).BotFacing,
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
    public void TheCorridorsBot_HasNoFacing()
    {
        var pose = StagePose.At(new TripMoment(MissionPhase.Working, 100, 300), Of(CorridorWatch.Preset));

        Assert.That(pose.BotFacing, Is.Null);
    }

    [Test]
    public void ThePose_HasTheBotAboard_UntilTheCraftHasShiftedIn()
    {
        var timeline = Of(CorridorWatch.Preset);
        var post = new Leg("patrol_post", "patrol_post", 0);

        var preparing = StagePose.At(new TripMoment(MissionPhase.Preparing, 400, 40), timeline);
        Assert.That(preparing, Is.EqualTo(new StagePose(new CraftShift(CraftPresence.Absent, 0), null, null, post)));

        var outbound = StagePose.At(new TripMoment(MissionPhase.Outbound, 600, 200), timeline);
        Assert.That(outbound, Is.EqualTo(new StagePose(new CraftShift(CraftPresence.Awaited, 0), null, null, post)));

        var working = StagePose.At(new TripMoment(MissionPhase.Working, 100, 400), timeline);
        Assert.That(working.Craft, Is.EqualTo(new CraftShift(CraftPresence.Present, 0)));
        Assert.That(working.Bot, Is.EqualTo(new Leg(Landing, Corner, 252)), "a hundred permille into a walk of 396");
        Assert.That(working.Doing, Is.EqualTo(TimelineEventKind.Move));
        Assert.That(working.Patrol, Is.EqualTo(post));

        var inbound = StagePose.At(new TripMoment(MissionPhase.Inbound, 150, 800), timeline);
        Assert.That(inbound, Is.EqualTo(new StagePose(new CraftShift(CraftPresence.ShiftingOut, 500), null, null, post)));

        foreach (var phase in new[] { MissionPhase.Unloading, MissionPhase.Delivered })
        {
            var home = StagePose.At(new TripMoment(phase, 1000, 1000), timeline);
            Assert.That(home, Is.EqualTo(new StagePose(new CraftShift(CraftPresence.Absent, 0), null, null, post)), phase.ToString());
        }
    }

    [Test]
    public void ThePose_RaisesTheAlarm_OnlyDuringTheAlarm()
    {
        var timeline = Of(CorridorWatch.Preset);

        Assert.That(StagePose.At(new TripMoment(MissionPhase.Working, 475, 0), timeline).Alarm, Is.True);
        Assert.That(StagePose.At(new TripMoment(MissionPhase.Working, 300, 0), timeline).Alarm, Is.False);
        Assert.That(StagePose.At(new TripMoment(MissionPhase.Working, 600, 0), timeline).Alarm, Is.False);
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
    public void ABotWithNoEvents_StandsAtTheLanding()
    {
        var empty = Of(new MissionProgram(Array.Empty<MissionRule>()));

        Assert.That(empty.Bot, Is.Empty);
        Assert.That(empty.BotAt(500), Is.EqualTo((new Leg("landing", "landing", 0), TimelineEventKind.Hold)));
    }

    [Test]
    public void ASiteWithNoScene_HasNoTimeline()
    {
        Assert.That(DemoTimelines.For(new StratumId("nowhere"), null, RiftWork), Is.Null);
        Assert.That(DemoTimelines.Sites, Is.EquivalentTo(new[] { new StratumId("shallow_rift"), new StratumId("native_day_behind") }));
        Assert.That(DemoTimelines.For(new StratumId("shallow_rift"), null, RiftWork)!.Bot, Is.EqualTo(DemoTimelines.Rift(RiftWork).Bot));
    }

    /// <summary>A Rift-shaped work of <paramref name="sorties"/> sorties flown by <paramref name="bots"/> at once.</summary>
    private static SiteWork Crew(int sorties, int bots)
    {
        var rounds = (sorties + bots - 1) / bots;
        return new(rounds * 40L, sorties, 20000, new ItemId("matter_mix"), sorties * 20000L, bots);
    }

    /// <summary>
    /// The step A layout, written out again from its rule: sortie <c>k</c> in the kernel's slot
    /// <c>[RoundStart(k), RoundStart(k + 1))</c>, its five steps at 300, 500, 700, 950 and 1000 of the
    /// slot, from and to the one dock, to <c>rock_{k + 1}</c> (the rift mining animation's one rock per
    /// sortie). A one-bot trip must still be exactly this.
    /// </summary>
    private static List<TimelineEvent> StepALayout(SiteWork work)
    {
        var events = new List<TimelineEvent>();
        for (var k = 0; k < work.Sorties; k++)
        {
            var (stand, rock) = ($"stand_{k + 1}", $"rock_{k + 1}");
            var start = work.RoundStart(k);
            var length = work.RoundStart(k + 1) - start;
            int At(int share) => start + (length * share / 1000);
            events.Add(new TimelineEvent(TimelineEventKind.Fly, "dock", stand, start, At(300), rock));
            events.Add(new TimelineEvent(TimelineEventKind.Cut, stand, stand, At(300), At(500), rock));
            events.Add(new TimelineEvent(TimelineEventKind.Collect, stand, stand, At(500), At(700), rock));
            events.Add(new TimelineEvent(TimelineEventKind.Fly, stand, "dock", At(700), At(950), Landing));
            events.Add(new TimelineEvent(TimelineEventKind.Unload, "dock", "dock", At(950), At(1000), Landing));
        }

        return events;
    }

    [Test]
    public void OneBotsRift_IsTheTimelineItWasBefore()
    {
        for (var n = 1; n <= SiteWork.MaxSorties; n++)
        {
            var rift = DemoTimelines.Rift(Sorties(n));

            Assert.That(rift.Bot, Is.EqualTo(StepALayout(Sorties(n))), $"n={n}");
            Assert.That(rift.Lanes, Has.Count.EqualTo(1), $"n={n}: one bot is one lane");
            Assert.That(rift.Lanes[0], Is.SameAs(rift.Bot), $"n={n}: the first lane is the bot");
        }

        Assert.That(DemoTimelines.Rift(RiftWork).Bot, Is.EqualTo(StepALayout(RiftWork)), "the shipped Rift");
    }

    [Test]
    public void TwoBotsRift_FliesTwoLanes_EachToItsOwnRock()
    {
        var work = Crew(4, 2);
        var rift = DemoTimelines.Rift(work);

        Assert.That(rift.Lanes, Has.Count.EqualTo(2));
        var outbound = rift.Lanes.Select(lane => lane.Where(e => e.Kind == TimelineEventKind.Fly && e.From.StartsWith("dock")).ToList()).ToList();

        Assert.That(outbound[0].Select(e => e.To), Is.EqualTo(new[] { "stand_1", "stand_3" }), "lane 0, rounds 0 and 1");
        Assert.That(outbound[1].Select(e => e.To), Is.EqualTo(new[] { "stand_2", "stand_4" }), "lane 1, rounds 0 and 1");
        Assert.That(outbound[1].Select(e => e.Face), Is.EqualTo(new[] { "rock_2", "rock_4" }));
        Assert.That(outbound[0].Select(e => e.From), Is.All.EqualTo("dock"));
        Assert.That(outbound[1].Select(e => e.From), Is.All.EqualTo("dock_2"), "the second lane leaves from the second dock");
        Assert.That(rift.Lanes[1].Where(e => e.Kind == TimelineEventKind.Unload).Select(e => e.To), Is.All.EqualTo("dock_2"),
            "and unloads there");

        for (var r = 0; r < work.Rounds; r++)
        {
            var at = work.RoundStart(r) + 1;
            Assert.That(rift.LaneAt(0, at)!.Value.Where.To, Is.EqualTo($"stand_{(2 * r) + 1}"), $"round {r} lane 0");
            Assert.That(rift.LaneAt(1, at)!.Value.Where.To, Is.EqualTo($"stand_{(2 * r) + 2}"), $"round {r} lane 1");
        }

        // The lanes share the round's shares: every step of lane 1 begins and ends where lane 0's does.
        Assert.That(rift.Lanes[1].Select(e => (e.Kind, e.Start, e.End)), Is.EqualTo(rift.Lanes[0].Select(e => (e.Kind, e.Start, e.End))));
    }

    [Test]
    public void ThreeSortiesTwoBots_TheSecondLaneIsAboardInTheLastRound()
    {
        var work = Crew(3, 2);
        var rift = DemoTimelines.Rift(work);

        Assert.That(rift.Lanes[1], Has.Count.EqualTo(5), "one sortie");
        for (var p = work.RoundStart(1); p <= 1000; p++)
        {
            Assert.That(rift.LaneAt(1, p), Is.Null, $"p={p}: the second bot sits the last round out aboard");
            Assert.That(rift.LaneAt(0, p), Is.Not.Null, $"p={p}: the first flies it");
        }

        for (var p = 0; p < work.RoundStart(1); p++)
            Assert.That(rift.LaneAt(1, p), Is.Not.Null, $"p={p}: the second bot flies the first round");
    }

    [Test]
    public void EveryLane_TilesItsRoundsWithNoGapAndNoOverlap()
    {
        for (var bots = 1; bots <= 2; bots++)
        {
            for (var n = 1; n <= SiteWork.MaxSorties; n++)
            {
                var work = Crew(n, bots);
                var rift = DemoTimelines.Rift(work);
                Assert.That(rift.Lanes, Has.Count.EqualTo(Math.Min(bots, n)), $"n={n} bots={bots}");

                for (var b = 0; b < rift.Lanes.Count; b++)
                {
                    var lane = rift.Lanes[b];
                    var rounds = Enumerable.Range(0, work.Rounds).Count(r => (r * bots) + b < n);
                    var name = $"n={n} bots={bots} lane {b}";

                    Assert.That(lane, Has.Count.EqualTo(5 * rounds), name);
                    Assert.That(lane[0].Start, Is.EqualTo(0), name);
                    Assert.That(lane[^1].End, Is.EqualTo(work.RoundStart(rounds)), $"{name}: ends with its last round");
                    for (var i = 1; i < lane.Count; i++)
                    {
                        Assert.That(lane[i].Start, Is.EqualTo(lane[i - 1].End), $"{name} event {i}");
                        Assert.That(lane[i].End, Is.GreaterThan(lane[i].Start), $"{name} event {i} has a length");
                    }

                    for (var r = 0; r < rounds; r++)
                    {
                        Assert.That(lane[5 * r].Start, Is.EqualTo(work.RoundStart(r)), $"{name} round {r} starts on the kernel's slot");
                        Assert.That(work.RoundAt(lane[(5 * r) + 4].End - 1), Is.EqualTo(r), $"{name} round {r}'s unload is its own");
                    }
                }
            }
        }
    }

    [Test]
    public void TheCrew_HasOnePosePerLane_AndTheFirstIsTheBots()
    {
        var rift = DemoTimelines.Rift(Crew(3, 2));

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
        Assert.That(DemoTimelines.Rift(Crew(4, 2)).Places, Does.Contain("dock").And.Contain("dock_2"));
        Assert.That(DemoTimelines.Rift(RiftWork).Places, Does.Not.Contain("dock_2"));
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
    public void TheDayBehindWithNoProgram_IsThePresetsTrip()
    {
        var none = DemoTimelines.For(new StratumId("native_day_behind"), null, DayBehindWork)!;

        Assert.That(none.Bot, Is.EqualTo(Of(CorridorWatch.Preset).Bot));
    }

    // The cleaner: the witness the recording names, walking the corridor once (demo design, Decision 8).

    private static StagePose Working(MissionTimeline timeline, int permille) =>
        StagePose.At(new TripMoment(MissionPhase.Working, permille, 500), timeline);

    [Test]
    public void TheCleanerWalksPastTheCorner_WhileTheFixedProgramRecords()
    {
        var timeline = Of(DemoPlaythrough.AuthoredFix);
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
        var timeline = Of(DemoPlaythrough.AuthoredFix);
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
        Assert.That(DemoTimelines.Rift(new SiteWork(160, 4, 20, null, 80)).Cover, Is.Null);
    }

    [Test]
    public void TheCleanersWalk_IsTheSameForEveryProgram()
    {
        Assert.That(Of(CorridorWatch.Preset).Cleaner, Is.EqualTo(Of(DemoPlaythrough.AuthoredFix).Cleaner));
    }

    [Test]
    public void TheCleaner_StandsOnlyWhileSheWalks()
    {
        var timeline = Of(DemoPlaythrough.AuthoredFix);
        var walk = timeline.Cleaner!.Single();

        Assert.That(Working(timeline, walk.Start - 1).Cleaner, Is.Null);
        Assert.That(Working(timeline, (walk.Start + walk.End) / 2).Cleaner, Is.EqualTo(new Leg("cleaner_in", "cleaner_out", 500)));
        Assert.That(Working(timeline, walk.End).Cleaner, Is.Null);
        Assert.That(StagePose.At(new TripMoment(MissionPhase.Inbound, 500, 900), timeline).Cleaner, Is.Null);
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
        var timeline = Of(DemoPlaythrough.AuthoredFix);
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
        Assert.That(StagePose.At(new TripMoment(MissionPhase.Outbound, 500, 100), corridor).PatrolInFocus, Is.False);
        Assert.That(StagePose.At(new TripMoment(MissionPhase.Inbound, 500, 900), corridor).PatrolInFocus, Is.False);
    }
}
