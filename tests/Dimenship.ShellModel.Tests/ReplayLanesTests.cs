using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// A trip's run read as a lane for each bot (trip simulation spec, Decisions 13 and 14), against runs of the shipped
/// Rift flown by the kernel. No test names a seed: each looks through a few fields for the one that shows what it
/// asks about and fails by name when none does, so a retuned Rift moves no expectation.
/// </summary>
[TestFixture]
public sealed class ReplayLanesTests
{
    private static readonly TargetKindId Rock = new("rock");

    private static FacilityProgram Program(string label, params ProgramRule[] rules) =>
        new(new ProgramId("user:9"), label, ProgramFor.OfPurpose(Runs.Mining), rules);

    private static ProgramRule Find(params TargetStage[] stages) => new("Find", new RuleStep[]
    {
        new Branch(new FactHolds(Fact.HasNoTarget), new RuleStep[] { new SetTarget(Rock, stages) }, null),
    });

    /// <summary>Goes for a rock nobody has targeted and never goes home: loaded, it stands at its rock or waits for a free one.</summary>
    private static readonly FacilityProgram NeverHome =
        Program("Never Home", Find(new WhereNumber("locks", Comparison.LessThan, 1), new SortBy("distance", SortOrder.Low)));

    /// <summary>
    /// Goes only for a free rock it can carry whole and never goes home: it cuts one out, has room left, and waits loaded
    /// when no other such rock is free.
    /// </summary>
    private static readonly FacilityProgram SmallRocksOnly = Program("Small Rocks Only", Find(
        new WhereNumber("locks", Comparison.LessThan, 1),
        new WhereNumber("load", Comparison.LessThan, BotReading.Of(Vessel.Catalog, Runs.MinerBuild).Hold),
        new SortBy("load", SortOrder.Low)));

    /// <summary>Goes only for a rock another bot has targeted, so it waits wherever it is until the bot it follows picks one.</summary>
    private static readonly FacilityProgram Follow = Program("Follow", Runs.SpreadOut.Rules[0],
        Find(new WhereNumber("locks", Comparison.GreaterThan, 0), new SortBy("distance", SortOrder.Low)));

    /// <summary><see cref="Follow"/> without the way home: it waits with what it has cut aboard.</summary>
    private static readonly FacilityProgram FollowNeverHome = Program("Follow Never Home", Follow.Rules[1]);

    /// <summary>A target no rock of the Rift answers, so its bot never leaves.</summary>
    private static readonly FacilityProgram NoSuchRock = Program("No Such Rock", Find(new WhereNumber("load", Comparison.LessThan, 1)));

    /// <summary>A program that says nothing, so its bot never leaves.</summary>
    private static readonly FacilityProgram NoRules = Program("No Rules");

    /// <summary>Goes home whenever it has no target and stops there, so its FIND is never reached and its bot never leaves.</summary>
    private static readonly FacilityProgram KeptHome = Program(
        "Kept Home",
        new ProgramRule("Go home", new RuleStep[]
        {
            new Branch(new FactHolds(Fact.HasNoTarget), new RuleStep[] { new ReturnToCraft(), new ExitProgram() }, null),
        }),
        Find(new SortBy("distance", SortOrder.Low)));

    private static BotBuild Grounded => Runs.MinerBuild.With("thruster", null);

    private static FieldRun Fly(ulong seed, params CrewMember[] crew) => FieldRun.Of(Runs.Rift, Runs.Dock, crew, Vessel.Catalog, seed);

    private static CrewMember[] Crew(params FacilityProgram[] programs) => programs.Select(p => new CrewMember(Runs.MinerBuild, p)).ToArray();

    private static CrewMember[] Crew(int bots, FacilityProgram program) => Crew(Enumerable.Repeat(program, bots).ToArray());

    /// <summary>The crews these tests fly: the shipped program and the campaign's, alone and together, and the ones that stand.</summary>
    private static readonly CrewMember[][] Crews =
    {
        Crew(1, Runs.NearestRock), Crew(2, Runs.NearestRock), Crew(3, Runs.NearestRock), Crew(3, Runs.SpreadOut),
        Crew(1, NeverHome), Crew(2, NeverHome), Crew(2, SmallRocksOnly), Crew(3, SmallRocksOnly),
        Crew(Runs.NearestRock, Follow, Follow, Follow), Crew(Runs.NearestRock, FollowNeverHome, FollowNeverHome),
        Crew(Runs.NearestRock, NoSuchRock), Crew(Runs.NearestRock, NoRules),
    };

    /// <summary>Every crew over a dozen fields.</summary>
    private static readonly IReadOnlyList<FieldRun> Trips =
        Crews.SelectMany(crew => Enumerable.Range(1, 12).Select(seed => Fly((ulong)seed, crew))).ToList();

    /// <summary>A trip that is home, as a snapshot carries one, with <paramref name="run"/> for its run.</summary>
    private static MissionState Delivered(FieldRun run) => new(
        new MissionId(7), Runs.RiftId, new ExecutorId("dock_a"), MissionKind.Mining, MissionPhase.Delivered,
        DepartedAtTick: 40, PhaseEndsAtTick: null, Manifest: Array.Empty<ItemAmount>(), Bays: run.Bays.ToList(),
        Destination: new StorageId("pad_a_hold"), Work: SiteWork.Of(Runs.Rift, run), Run: run);

    private static IReadOnlyDictionary<int, string> Names(FieldRun run) => run.Bays.ToDictionary(bay => bay, bay => $"HM-{bay}");

    private static ReplayLanes Lanes(FieldRun run, IReadOnlyList<string>? leading = null) =>
        ReplayLanes.Of(Delivered(run), Runs.Rift, Names(run), leading) ?? throw new AssertionException("A trip with a run has lanes.");

    private static BotLane LaneOf(ReplayLanes lanes, int bay) => lanes.Bots.Single(lane => lane.Bay == bay);

    private static LaneKind KindAt(BotLane lane, long tick) => lane.Spans.Single(span => span.Start <= tick && tick < span.End).Kind;

    private static bool Stands(BotLeg leg) => leg.Kind is LegKind.Docked or LegKind.Hover;

    /// <summary>The ticks of the work a bay's waits cover, by the report's own lines.</summary>
    private static bool Waits(FieldRun run, int bay, long tick) =>
        run.Report.Any(n => n.Kind == RunNoteKind.NoRockMatched && n.Bay == bay && n.At <= tick && tick < n.At + n.Ticks);

    private static long TicksOf(BotLane lane, LaneKind kind) => lane.Spans.Where(s => s.Kind == kind).Sum(s => s.End - s.Start);

    private static long TicksOf(IReadOnlyList<BotLeg> legs, LegKind kind) => legs.Where(l => l.Kind == kind).Sum(l => l.End - l.Start);

    [Test]
    public void ATripsLength_IsItsPhases_AndItsWorkLiesBetweenTheTransits()
    {
        var run = Trips[0];

        var lanes = Lanes(run);

        Assert.That(lanes.WorkStart, Is.EqualTo(SimulationEngine.LaunchPreparationTicks + Runs.Rift.TransitTicks));
        Assert.That(lanes.WorkEnd, Is.EqualTo(lanes.WorkStart + run.WorkTicks));
        Assert.That(lanes.Length, Is.EqualTo(lanes.WorkEnd + Runs.Rift.TransitTicks));
        Assert.That(lanes.Length, Is.EqualTo(new MissionReplay(Delivered(run), Runs.Rift).Length), "the length the replay plays");
    }

    [Test]
    public void ALanesSpans_TileTheWork()
    {
        foreach (var run in Trips)
        {
            var lanes = Lanes(run);

            Assert.That(lanes.Bots.Select(lane => lane.Bay), Is.EqualTo(run.Bays), "a lane a bot, in bay order");
            foreach (var lane in lanes.Bots)
            {
                Assert.That(lane.Name, Is.EqualTo($"HM-{lane.Bay}"));
                Assert.That(lane.Spans[0].Start, Is.EqualTo(lanes.WorkStart));
                Assert.That(lane.Spans[^1].End, Is.EqualTo(lanes.WorkEnd));
                for (var i = 0; i < lane.Spans.Count; i++)
                {
                    Assert.That(lane.Spans[i].End, run.WorkTicks > 0 ? Is.GreaterThan(lane.Spans[i].Start) : Is.EqualTo(lane.Spans[i].Start));
                    if (i > 0)
                    {
                        Assert.That(lane.Spans[i].Start, Is.EqualTo(lane.Spans[i - 1].End), "no gap and no overlap");
                    }
                }
            }
        }
    }

    [Test]
    public void FlyingCuttingAndUnloading_AreTheLegsOfThoseKinds()
    {
        var seen = 0L;
        foreach (var run in Trips)
        {
            var lanes = Lanes(run);
            for (var bot = 0; bot < run.Bots.Count; bot++)
            {
                var lane = LaneOf(lanes, run.Bays[bot]);
                Assert.That(TicksOf(lane, LaneKind.Flying), Is.EqualTo(TicksOf(run.Bots[bot], LegKind.Fly)));
                Assert.That(TicksOf(lane, LaneKind.Cutting), Is.EqualTo(TicksOf(run.Bots[bot], LegKind.Cut)));
                Assert.That(TicksOf(lane, LaneKind.Unloading), Is.EqualTo(TicksOf(run.Bots[bot], LegKind.Unload)));
                seen += TicksOf(lane, LaneKind.Flying) + TicksOf(lane, LaneKind.Cutting) + TicksOf(lane, LaneKind.Unloading);
            }
        }

        Assert.That(seen, Is.Positive, "fixture: somebody flew, cut and unloaded");
    }

    [Test]
    public void AWaitingSpan_IsAsLongAsTheReportsLineForIt()
    {
        var waits = 0;
        foreach (var run in Trips)
        {
            var lanes = Lanes(run);
            foreach (var note in run.Report.Where(n => n.Kind == RunNoteKind.NoRockMatched))
            {
                var spans = LaneOf(lanes, note.Bay).Spans.Where(s => s.Kind == LaneKind.Waiting && s.Start == lanes.WorkStart + note.At).ToList();

                Assert.That(spans, Has.Count.EqualTo(1), RunNoteText.Of(note, Names(run)));
                Assert.That(spans[0].End - spans[0].Start, Is.EqualTo(note.Ticks), RunNoteText.Of(note, Names(run)));
                waits++;
            }

            foreach (var bay in run.Bays.Where(bay => !run.Report.Any(n => n.Kind == RunNoteKind.NeverMatched && n.Bay == bay)))
            {
                Assert.That(LaneOf(lanes, bay).Spans.Count(s => s.Kind == LaneKind.Waiting),
                    Is.EqualTo(run.Report.Count(n => n.Kind == RunNoteKind.NoRockMatched && n.Bay == bay)), "one waiting span a line, and no other");
            }
        }

        Assert.That(waits, Is.GreaterThan(5), "fixture: bots waited");
    }

    [Test]
    public void ALoadedBotThatWaits_IsWaitingAndNotHolding()
    {
        var loaded = 0;
        foreach (var run in Trips)
        {
            var lanes = Lanes(run);
            foreach (var note in run.Report.Where(n => n.Kind == RunNoteKind.NoRockMatched))
            {
                var legs = run.Bots[run.Bays.ToList().IndexOf(note.Bay)];
                if (legs.Single(l => l.Start <= note.At && note.At < l.End).CargoBefore == 0)
                {
                    continue;
                }

                loaded++;
                for (var tick = note.At!.Value; tick < note.At + note.Ticks; tick++)
                {
                    Assert.That(KindAt(LaneOf(lanes, note.Bay), lanes.WorkStart + tick), Is.EqualTo(LaneKind.Waiting));
                }
            }
        }

        Assert.That(loaded, Is.Positive, "fixture: a bot waited with cargo aboard");
    }

    /// <summary>Every standing tick of every bot, by the spec's one rule: waiting first, then holding by the cargo, then idle.</summary>
    [TestCase(LaneKind.Holding)]
    [TestCase(LaneKind.Idle)]
    public void AStandingTickOutsideAWait_IsHoldingWithCargo_AndIdleWithout(LaneKind asked)
    {
        var seen = 0;
        var afterLeaving = 0;
        foreach (var run in Trips)
        {
            var lanes = Lanes(run);
            for (var bot = 0; bot < run.Bots.Count; bot++)
            {
                var lane = LaneOf(lanes, run.Bays[bot]);
                var neverMatched = run.Report.Any(n => n.Kind == RunNoteKind.NeverMatched && n.Bay == lane.Bay);
                foreach (var leg in run.Bots[bot].Where(Stands))
                {
                    for (var tick = leg.Start; tick < leg.End; tick++)
                    {
                        var kind = neverMatched || Waits(run, lane.Bay, tick) ? LaneKind.Waiting
                            : leg.CargoBefore > 0 ? LaneKind.Holding
                            : LaneKind.Idle;
                        Assert.That(KindAt(lane, lanes.WorkStart + tick), Is.EqualTo(kind));
                        seen += kind == asked ? 1 : 0;
                        afterLeaving += kind == asked && TicksOf(lane, LaneKind.Flying) > 0 ? 1 : 0;
                    }
                }
            }
        }

        Assert.That(seen, Is.Positive, $"fixture: a bot stood {asked}");
        Assert.That(afterLeaving, Is.Positive, $"fixture: and one that had left the craft did, as after the recall");
    }

    [Test]
    public void ABotThatNeverMatched_WaitsForTheWholeWork()
    {
        var run = Fly(Runs.AnySeed, Crew(Runs.NearestRock, NoSuchRock));
        Assert.That(run.Report.Count(n => n.Kind == RunNoteKind.NeverMatched && n.Bay == 2), Is.EqualTo(1), "fixture");
        Assert.That(run.WorkTicks, Is.Positive, "fixture: the other bot worked");

        var lanes = Lanes(run);

        Assert.That(LaneOf(lanes, 2).Spans, Is.EqualTo(new[] { new LaneSpan(LaneKind.Waiting, lanes.WorkStart, lanes.WorkEnd) }));
        Assert.That(LaneOf(lanes, 2).Marks, Is.Empty, "why it never left is a line about the whole trip");
    }

    [TestCase(RunNoteKind.StayedAboard)]
    [TestCase(RunNoteKind.NeverLeft)]
    [TestCase(RunNoteKind.KeptAtCraft)]
    public void ABotThatStayedAboard_IsIdleForTheWholeWork(RunNoteKind why)
    {
        var second = why switch
        {
            RunNoteKind.StayedAboard => new CrewMember(Grounded, Runs.NearestRock),
            RunNoteKind.KeptAtCraft => new CrewMember(Runs.MinerBuild, KeptHome),
            _ => new CrewMember(Runs.MinerBuild, NoRules),
        };
        var run = Fly(Runs.AnySeed, new CrewMember(Runs.MinerBuild, Runs.NearestRock), second);
        Assert.That(run.Report.Count(n => n.Kind == why && n.Bay == 2), Is.EqualTo(1), "fixture");
        Assert.That(run.WorkTicks, Is.Positive, "fixture: the other bot worked");

        var lanes = Lanes(run);

        Assert.That(LaneOf(lanes, 2).Spans, Is.EqualTo(new[] { new LaneSpan(LaneKind.Idle, lanes.WorkStart, lanes.WorkEnd) }));
        Assert.That(LaneOf(lanes, 2).Marks, Is.Empty);
    }

    /// <summary>A work of no ticks: the craft arrives, nobody leaves, and it comes home. Each bot still has its lane.</summary>
    [TestCase(false, LaneKind.Idle)]
    [TestCase(true, LaneKind.Waiting)]
    public void ACrewThatAllStayedAboard_StillHasLanes(bool neverMatched, LaneKind kind)
    {
        var member = neverMatched ? new CrewMember(Runs.MinerBuild, NoSuchRock) : new CrewMember(Grounded, Runs.NearestRock);
        var run = Fly(Runs.AnySeed, member, member);
        Assert.That(run.WorkTicks, Is.Zero, "fixture: nobody left");

        var lanes = Lanes(run);

        Assert.That(lanes.Length, Is.EqualTo(SimulationEngine.LaunchPreparationTicks + 2 * Runs.Rift.TransitTicks));
        Assert.That(lanes.WorkEnd, Is.EqualTo(lanes.WorkStart));
        Assert.That(lanes.Bots, Has.Count.EqualTo(2));
        foreach (var lane in lanes.Bots)
        {
            Assert.That(lane.Spans, Is.EqualTo(new[] { new LaneSpan(kind, lanes.WorkStart, lanes.WorkStart) }));
            Assert.That(lane.Marks, Is.Empty);
        }

        Assert.That(lanes.Report.Select(line => line.At), Is.All.Null);
        Assert.That(lanes.Report.Select(line => line.Text), Is.EqualTo(run.Report.Select(n => RunNoteText.Of(n, Names(run)))));
    }

    /// <summary>
    /// A crew that never goes home is recalled at the work limit, and a bot standing then flies home. Its stand ends on
    /// the tick that flight begins and its wait is as long as the report says: a span that ran on would show the bot
    /// still waiting while the scene flies it home.
    /// </summary>
    [Test]
    public void AStandThatRunsToTheRecall_EndsWhereTheFlightHomeBegins()
    {
        var limit = Runs.Rift.Field!.WorkLimit;
        var stood = 0;
        var waited = 0;
        foreach (var run in Trips.Where(run => run.Report.Any(n => n.Kind == RunNoteKind.WorkLimit)))
        {
            var lanes = Lanes(run);
            for (var bot = 0; bot < run.Bots.Count; bot++)
            {
                var legs = run.Bots[bot];
                var home = legs.LastOrDefault(leg => leg.Kind == LegKind.Fly && leg.Start >= limit);
                var stand = home is null ? null : legs.SingleOrDefault(leg => Stands(leg) && leg.End == home.Start && leg.End > leg.Start);
                if (home is null || stand is null)
                {
                    continue;
                }

                var lane = lanes.Bots[bot];
                var recalled = lanes.WorkStart + stand.End;
                var last = lane.Spans.Single(span => span.Start < recalled && recalled <= span.End);
                Assert.That(last.Kind, Is.AnyOf(LaneKind.Waiting, LaneKind.Holding, LaneKind.Idle));
                Assert.That(last.End, Is.EqualTo(recalled), "the stand ends as the flight home begins");
                Assert.That(KindAt(lane, recalled), Is.EqualTo(LaneKind.Flying));
                Assert.That(lane.Spans.Max(span => span.End), Is.EqualTo(lanes.WorkEnd), "and the lane ends with the work");
                stood++;

                if (last.Kind == LaneKind.Waiting)
                {
                    var note = run.Report.Single(n => n.Kind == RunNoteKind.NoRockMatched && n.Bay == lane.Bay && n.At + n.Ticks == stand.End);
                    Assert.That(last.End - last.Start, Is.EqualTo(note.Ticks), "a wait the recall ended is as long as its line says");
                    Assert.That(lane.Marks.Count(mark => mark.At == last.Start && mark.Text == RunNoteText.Of(note, Names(run))), Is.EqualTo(1));
                    waited++;
                }
            }

            foreach (var lane in lanes.Bots)
            {
                Assert.That(lane.Marks.All(mark => lanes.WorkStart <= mark.At && mark.At < lanes.WorkEnd), Is.True, "no mark stands in the trip home");
            }
        }

        Assert.That(stood, Is.Positive, "fixture: a bot stood until the recall sent it home");
        Assert.That(waited, Is.Positive, "fixture: and one of them was waiting");
    }

    [Test]
    public void AMomentsLine_IsAMarkOnItsBotsLane_AtItsTick()
    {
        var seen = new HashSet<RunNoteKind>();
        foreach (var run in Trips)
        {
            var lanes = Lanes(run);
            var names = Names(run);
            for (var i = 0; i < run.Report.Count; i++)
            {
                var note = run.Report[i];
                if (note.At is not { } at || note.Kind == RunNoteKind.Split)
                {
                    continue;
                }

                seen.Add(note.Kind);
                var mark = new LaneMark(lanes.WorkStart + at, i, RunNoteText.Of(note, names));
                Assert.That(lanes.Bots.SelectMany(lane => lane.Marks.Where(m => m.Line == i).Select(m => (lane.Bay, Mark: m))),
                    Is.EqualTo(new[] { (note.Bay, mark) }), mark.Text);
                Assert.That(lanes.Report[i], Is.EqualTo(new ReportLine(mark.Text, mark.At)), "the line leads where its mark stands");
            }

            foreach (var lane in lanes.Bots)
            {
                Assert.That(lane.Marks.Select(m => m.At), Is.Ordered, "marks in the order of their moments");
            }
        }

        Assert.That(seen, Is.EquivalentTo(new[] { RunNoteKind.FoundGone, RunNoteKind.NoRockMatched, RunNoteKind.HeldCargo }),
            "fixture: a rock found gone, a wait and held cargo");
    }

    [Test]
    public void ASplit_IsMarkedOnEveryLaneThatSharedIt()
    {
        var splits = 0;
        foreach (var run in Trips)
        {
            var lanes = Lanes(run);
            for (var i = 0; i < run.Report.Count; i++)
            {
                var note = run.Report[i];
                if (note.Kind != RunNoteKind.Split)
                {
                    continue;
                }

                splits++;
                var mark = new LaneMark(lanes.WorkStart + note.At!.Value, i, RunNoteText.Of(note, Names(run)));
                Assert.That(note.Shares!.Count, Is.GreaterThan(1), "fixture: a split is shared");
                Assert.That(lanes.Bots.Where(lane => lane.Marks.Contains(mark)).Select(lane => lane.Bay), Is.EqualTo(note.Shares.Select(s => s.Bay)));
                Assert.That(lanes.Bots.Sum(lane => lane.Marks.Count(m => m.Line == i)), Is.EqualTo(note.Shares.Count), "and on no other lane");
                Assert.That(lanes.Report[i], Is.EqualTo(new ReportLine(mark.Text, mark.At)));
            }
        }

        Assert.That(splits, Is.Positive, "fixture: two bots split a rock");
    }

    [Test]
    public void ALineAboutTheWholeTrip_HasNoMarkAndNoMoment()
    {
        var seen = new HashSet<RunNoteKind>();
        foreach (var run in Trips)
        {
            var lanes = Lanes(run);
            Assert.That(lanes.Report.Select(line => line.Text), Is.EqualTo(run.Report.Select(n => RunNoteText.Of(n, Names(run)))),
                "the report's lines, in the report's order and words");
            for (var i = 0; i < run.Report.Count; i++)
            {
                if (run.Report[i].At is null)
                {
                    seen.Add(run.Report[i].Kind);
                    Assert.That(lanes.Report[i].At, Is.Null);
                    Assert.That(lanes.Bots.SelectMany(lane => lane.Marks).Any(m => m.Line == i), Is.False);
                }
            }
        }

        Assert.That(seen, Is.SupersetOf(new[] { RunNoteKind.Short, RunNoteKind.HoldFull, RunNoteKind.WorkLimit, RunNoteKind.NeverMatched }),
            "fixture: every line about the whole trip was seen");
    }

    [Test]
    public void LeadingLines_ComeFirst_AndLeadNowhere()
    {
        var run = Trips.First(r => r.Report.Count(n => n.At is not null) > 2);
        var plain = Lanes(run);

        var lanes = Lanes(run, new[] { "SIMULATION 3:02", "AS FLOWN 3:40" });

        Assert.That(lanes.Report.Take(2), Is.EqualTo(new[] { new ReportLine("SIMULATION 3:02", null), new ReportLine("AS FLOWN 3:40", null) }));
        Assert.That(lanes.Report.Skip(2), Is.EqualTo(plain.Report));
        foreach (var (lane, was) in lanes.Bots.Zip(plain.Bots))
        {
            Assert.That(lane.Spans, Is.EqualTo(was.Spans));
            Assert.That(lane.Marks, Is.EqualTo(was.Marks.Select(m => m with { Line = m.Line + 2 })));
            Assert.That(lane.Marks.All(m => lanes.Report[m.Line] == new ReportLine(m.Text, m.At)), Is.True, "a mark still names its own line");
        }
    }

    [Test]
    public void ATripWithNoRun_HasNoLanes()
    {
        var vessel = new Vessel();
        vessel.LaunchToTheDayBehind();
        Missions.AdvanceUntilAllHome(vessel.Engine);
        var corridor = vessel.Engine.Snapshot.Missions.Single();
        Assert.That(corridor.Phase, Is.EqualTo(MissionPhase.Delivered), "fixture: home");
        Assert.That(corridor.Run, Is.Null, "fixture: a timed site's trip has no run");

        Assert.That(ReplayLanes.Of(corridor, Vessel.Catalog.Stratum(corridor.Site)!, CrewNames.Of(corridor, vessel.Engine.Snapshot)), Is.Null);
    }

    /// <summary>A run holds the whole trip, and a trip still away has only flown part of it.</summary>
    [TestCase(MissionPhase.Working)]
    [TestCase(MissionPhase.Inbound)]
    [TestCase(MissionPhase.Unloading)]
    public void ATripStillAway_HasNoLanes(MissionPhase phase)
    {
        var run = Trips[0];

        Assert.That(ReplayLanes.Of(Delivered(run) with { Phase = phase }, Runs.Rift, Names(run)), Is.Null);
    }

    [Test]
    public void AFlownTripsLanes_NameItsBotsAndSayItsReport()
    {
        var vessel = new Vessel();
        var home = Missions.HomeFromTheRift(vessel);
        var snapshot = vessel.Engine.Snapshot;

        var lanes = ReplayLanes.Of(home, Runs.Rift, CrewNames.Of(home, snapshot))!;

        Assert.That(lanes.Bots.Select(lane => lane.Name), Is.EqualTo(home.Bots.Select(id => snapshot.Bots.Single(b => b.Id == id).Name)));
        Assert.That(lanes.Report.Select(line => line.Text), Is.EqualTo(MissionMonitorModel.ReportOf(home, snapshot, Vessel.Catalog)));
        Assert.That(lanes.Length, Is.EqualTo(home.DockedAtTick - home.DepartedAtTick), "launch to landing, as it flew");
    }

    [Test]
    public void ASpansWords_SayItsKindAndItsLength()
    {
        Assert.That(ReplayWords.Span(LaneKind.Waiting, 12), Is.EqualTo("WAITING 12 S"));
        Assert.That(ReplayWords.Span(LaneKind.Holding, 1), Is.EqualTo("HOLDING CARGO 1 S"));
        Assert.That(Enum.GetValues<LaneKind>().Select(ReplayWords.Of), Is.EqualTo(new[]
        {
            "FLYING", "CUTTING", "UNLOADING", "WAITING", "HOLDING CARGO", "IDLE",
            "FIGHTING", "LOADING SCRAP", "DOWN", "PATROLLING", "RETREATING",
        }));
        Assert.That(ReplayWords.Transit, Is.EqualTo("IN TRANSIT"));
        Assert.That(ReplayWords.Mark, Is.EqualTo("A LINE OF THE REPORT"));
        Assert.That(ReplayWords.NewerRules, Is.EqualTo("REPLAYED UNDER NEWER RULES"));
        Assert.That(ReplayWords.NewerRulesTip, Is.EqualTo("The rules have changed since this trip flew. This is the trip as they fly it today."));
    }

    /// <summary>
    /// What a pointer on a lane reads is the lanes' to say and no view's: a transit outside the work, on any lane and
    /// between two, and inside it the span the tick is in, by its kind and its whole length.
    /// </summary>
    [Test]
    public void APointerOnALane_ReadsTheSpanItsTickIsIn_AndATransitOutsideTheWork()
    {
        foreach (var run in Trips)
        {
            var lanes = Lanes(run);

            for (var i = -1; i < lanes.Bots.Count; i++)
            {
                Assert.That(lanes.Tip(i, 0), Is.EqualTo(ReplayWords.Transit));
                Assert.That(lanes.Tip(i, lanes.WorkStart - 1), Is.EqualTo(ReplayWords.Transit));
                Assert.That(lanes.Tip(i, lanes.WorkEnd), Is.EqualTo(ReplayWords.Transit), "a span ends before its last tick's end");
                Assert.That(lanes.Tip(i, lanes.Length), Is.EqualTo(ReplayWords.Transit));
                Assert.That(lanes.Tip(i, -1), Is.Empty);
                Assert.That(lanes.Tip(i, lanes.Length + 1), Is.Empty);
            }

            for (var i = 0; i < lanes.Bots.Count; i++)
            {
                foreach (var span in lanes.Bots[i].Spans.Where(s => s.End > s.Start))
                {
                    var words = ReplayWords.Span(span.Kind, span.End - span.Start);
                    Assert.That(lanes.Tip(i, span.Start), Is.EqualTo(words));
                    Assert.That(lanes.Tip(i, span.End - 1), Is.EqualTo(words));
                }
            }

            if (lanes.WorkEnd > lanes.WorkStart)
            {
                Assert.That(lanes.Tip(-1, lanes.WorkStart), Is.Empty, "between two lanes, in the work, there is nothing to read");
                Assert.That(lanes.Tip(lanes.Bots.Count, lanes.WorkStart), Is.Empty);
            }
        }
    }

    /// <summary>After a seek to mid-trip the report is not on screen, so a mark must say every line that stands on it.</summary>
    [Test]
    public void AMarksTip_IsEveryLineOfItsLaneAtThatTick()
    {
        var several = 0;
        foreach (var run in Trips)
        {
            var lanes = Lanes(run);
            for (var i = 0; i < lanes.Bots.Count; i++)
            {
                foreach (var at in lanes.Bots[i].Marks.Select(m => m.At).Distinct())
                {
                    var lines = lanes.Bots[i].Marks.Where(m => m.At == at).Select(m => m.Text).ToList();
                    Assert.That(lanes.MarkTip(i, at), Is.EqualTo(string.Join("\n", lines)));
                    several += lines.Count > 1 ? 1 : 0;
                }

                Assert.That(lanes.MarkTip(i, -5), Is.Empty, "no mark, no words");
            }
        }

        Assert.That(several, Is.GreaterThan(0), "fixture: some tick of some lane has two lines");
    }

    [Test]
    public void APlainLine_LeadsNowhere()
    {
        Assert.That(ReportLine.Plain(new[] { "THE HOLD IS FULL", "HOME IN 2:29" }), Is.EqualTo(new[]
        {
            new ReportLine("THE HOLD IS FULL", null), new ReportLine("HOME IN 2:29", null),
        }));
    }

    /// <summary>
    /// The lanes are not mining's alone, so a kind is drawn by the tone it names and by nothing the view knows of it.
    /// Two kinds may share a tone; none may be without one.
    /// </summary>
    [Test]
    public void EveryKindOfSpan_NamesItsTone()
    {
        Assert.That(Enum.GetValues<LaneKind>().Select(LaneLook.ToneOf), Is.EqualTo(new[]
        {
            LaneTone.Travel, LaneTone.Work, LaneTone.Handover, LaneTone.Lost, LaneTone.Burdened, LaneTone.Quiet,
            LaneTone.Work, LaneTone.Handover, LaneTone.Fallen, LaneTone.Quiet, LaneTone.Travel,
        }));
    }

    [Test]
    public void TheLegend_IsTheKindsTheLanesHold_InTheTablesOrder()
    {
        var one = Lanes(Fly(Runs.AnySeed, Crew(1, Runs.NearestRock)));
        Assert.That(one.Kinds, Is.EqualTo(new[] { LaneKind.Flying, LaneKind.Cutting, LaneKind.Unloading }), "a bot alone neither waits nor stands");

        foreach (var run in Trips)
        {
            var lanes = Lanes(run);
            Assert.That(lanes.Kinds, Is.EqualTo(lanes.Bots.SelectMany(lane => lane.Spans).Select(s => s.Kind).Distinct().OrderBy(k => k)));
        }
    }

    /// <summary>A drone has a lane of its own under the bots' (drone swarm spec, Decision 16), and a trip to the Rift has none but the bots'.</summary>
    [Test]
    public void AFightsLanes_AreTheBots_ThenTheDrones()
    {
        foreach (var (run, _, _) in Fights.Trips)
        {
            var lanes = Fights.Lanes(run);

            Assert.That(lanes.Bots.Select(l => l.Name), Is.EqualTo(run.Bays.Select(bay => $"HF-{bay}")));
            Assert.That(lanes.All.Select(l => l.Name), Is.EqualTo(
                run.Bays.Select(bay => $"HF-{bay}").Concat(Enumerable.Range(1, run.Drones.Count).Select(n => $"DRONE {n}"))));
            Assert.That(lanes.All.Skip(run.Bots.Count).Select(l => l.Bay), Is.All.EqualTo(0));
        }

        var mined = Lanes(Fly(Runs.AnySeed, Crew(2, Runs.NearestRock)));
        Assert.That(mined.All, Is.EqualTo(mined.Bots));
    }

    [Test]
    public void EveryLaneOfAFight_CoversTheWork_AndSaysWhatItsLegsSay()
    {
        var kinds = new HashSet<LaneKind>();
        foreach (var (run, _, _) in Fights.Trips)
        {
            var lanes = Fights.Lanes(run);
            var legs = run.Bots.Concat(run.Drones).ToList();
            for (var i = 0; i < lanes.All.Count; i++)
            {
                var spans = lanes.All[i].Spans;
                Assert.That(spans[0].Start, Is.EqualTo(lanes.WorkStart));
                Assert.That(spans[^1].End, Is.EqualTo(lanes.WorkEnd));
                Assert.That(spans.Zip(spans.Skip(1)), Is.All.Matches<(LaneSpan, LaneSpan)>(pair => pair.Item1.End == pair.Item2.Start));
                kinds.UnionWith(spans.Select(s => s.Kind));

                foreach (var (kind, leg) in new[] { (LaneKind.Fighting, LegKind.Engage), (LaneKind.Loading, LegKind.Load), (LaneKind.Down, LegKind.Down), (LaneKind.Patrolling, LegKind.Patrol), (LaneKind.Retreating, LegKind.Retreat) })
                {
                    Assert.That(spans.Where(s => s.Kind == kind).Sum(s => s.End - s.Start), Is.EqualTo(TicksOf(legs[i], leg)), $"{kind}");
                }
            }
        }

        Assert.That(kinds, Is.SupersetOf(new[] { LaneKind.Flying, LaneKind.Fighting, LaneKind.Loading, LaneKind.Unloading, LaneKind.Down, LaneKind.Retreating }), "fixture");
    }

    /// <summary>
    /// A long fight's report outgrew its strip, which was then hidden whole. The first line and the end stay, the bill in it, and a line of its own
    /// says how many are missing, in the place of the first of them.
    /// </summary>
    [TestCase(12, 12, 0)]
    [TestCase(4, 12, 0)]
    [TestCase(14, 12, 3)]
    [TestCase(13, 12, 2)]
    [TestCase(9, 3, 7)]
    public void AReportThatDoesNotFit_LeavesOutItsMiddle(int lines, int cells, int left)
    {
        Assert.That(ReportLine.LeftOut(lines, cells), Is.EqualTo(left));
        Assert.That(left == 0 ? lines : lines - left + 1, Is.LessThanOrEqualTo(cells), "what is left and the line that counts the rest");
    }

    /// <summary>One line and a count would say nothing of how it ended.</summary>
    [Test]
    public void AReport_NeedsRoomForItsFirstLine_TheCount_AndTheLast() => Assert.That(ReportLine.LeftOut(9, 2), Is.Null);

    /// <summary>A drone that turned to the other bot would read as one long fight, and its lane never say that it had turned.</summary>
    [Test]
    public void AFightsSpans_EndWhereTheTargetChanges_AndNameIt()
    {
        var turned = 0;
        foreach (var (run, _, _) in Fights.Trips)
        {
            var lanes = Fights.Lanes(run);
            var legs = run.Bots.Concat(run.Drones).ToList();
            for (var i = 0; i < legs.Count; i++)
            {
                string Name(BotLeg leg) => i < run.Bots.Count ? $"DRONE {leg.Rock}" : $"HF-{run.Bays[leg.Rock - 1]}";
                foreach (var leg in legs[i].Where(l => l.Kind == LegKind.Engage && l.End > l.Start))
                {
                    var span = lanes.SpanAt(i, lanes.WorkStart + leg.Start)!;
                    Assert.That((span.Kind, span.Whom), Is.EqualTo((LaneKind.Fighting, Name(leg))));
                    Assert.That(lanes.Tip(i, lanes.WorkStart + leg.Start), Is.EqualTo($"FIGHTING {Name(leg)} · {span.End - span.Start} S"));
                }

                var spans = lanes.All[i].Spans;
                Assert.That(spans.Where(s => s.Kind is not (LaneKind.Fighting or LaneKind.Retreating)).Select(s => s.Whom), Is.All.Null);
                foreach (var way in legs[i].Where(l => l.Kind == LegKind.Retreat && l.End > l.Start))
                {
                    var span = lanes.SpanAt(i, lanes.WorkStart + way.Start)!;
                    Assert.That((span.Kind, span.Whom), Is.EqualTo((LaneKind.Retreating, way.Rock > 0 ? Name(way) : null)));
                    Assert.That(
                        lanes.Tip(i, lanes.WorkStart + way.Start),
                        Is.EqualTo(way.Rock > 0 ? $"RETREATING FROM {Name(way)} · {span.End - span.Start} S" : $"RETREATING {span.End - span.Start} S"));
                }

                var next = spans.Zip(spans.Skip(1)).Where(p => p.First.Kind == LaneKind.Fighting && p.Second.Kind == LaneKind.Fighting).ToList();
                Assert.That(next.Any(p => p.First.Whom == p.Second.Whom), Is.False, "one target is one span");
                turned += next.Count;
            }
        }

        Assert.That(turned, Is.Positive, "fixture: nobody turned to another target");
    }

    /// <summary>It is one fight with one enemy, and a lane cut at every change of tactic would show as many as the program changes its mind.</summary>
    [Test]
    public void AFightFlownByTwoTactics_IsOneSpan()
    {
        var run = Fights.Changing.Run;
        var legs = run.Bots[0].Where(l => l.Kind == LegKind.Engage && l.End > l.Start).ToList();
        var pair = legs.Zip(legs.Skip(1)).First(p => p.First.Rock == p.Second.Rock && p.First.End == p.Second.Start);
        var lanes = Fights.Lanes(run);

        Assert.That(pair.First.Flown, Is.Not.EqualTo(pair.Second.Flown));
        Assert.That(lanes.SpanAt(0, lanes.WorkStart + pair.First.Start), Is.EqualTo(lanes.SpanAt(0, lanes.WorkStart + pair.Second.Start)));
    }

    /// <summary>The number is a word of the same line, and to change it alone is no other fight either.</summary>
    [Test]
    public void AFightWhoseNumberChanges_IsOneSpan()
    {
        var run = Fights.ClosingIn.Run;
        var pair = run.Bots[0].Zip(run.Bots[0].Skip(1)).First(p => p.First.RangePercent == 120 && p.Second.RangePercent == 60 && p.First.Rock == p.Second.Rock);
        var lanes = Fights.Lanes(run);

        Assert.That(lanes.SpanAt(0, lanes.WorkStart + pair.First.Start), Is.SameAs(lanes.SpanAt(0, lanes.WorkStart + pair.Second.Start)));
    }

    /// <summary>A drone's fall is in the lane of the bot that felled it and in its own, on one tick and in one line of the report.</summary>
    [Test]
    public void EveryBreakAndFall_IsAMarkOnTheLaneOfWhomItIsAbout()
    {
        var (breaks, falls) = (0, 0);
        foreach (var (run, _, _) in Fights.Trips)
        {
            var lanes = Fights.Lanes(run);
            for (var i = 0; i < run.Report.Count; i++)
            {
                var note = run.Report[i];
                if (note.Kind is RunNoteKind.ArmourLost or RunNoteKind.PartBroken or RunNoteKind.BotDown or RunNoteKind.DroneDown)
                {
                    var mark = new LaneMark(lanes.WorkStart + note.At!.Value, i, lanes.Report[i].Text);
                    Assert.That(LaneOf(lanes, note.Bay).Marks, Does.Contain(mark));
                    breaks++;
                    if (note.Kind == RunNoteKind.DroneDown)
                    {
                        Assert.That(lanes.All[run.Bots.Count + note.Drone - 1].Marks, Is.EqualTo(new[] { mark }));
                        falls++;
                    }
                }
            }
        }

        Assert.That((breaks > falls, falls > 0), Is.EqualTo((true, true)), "fixture: nothing broke, or no drone fell");
    }

    [Test]
    public void APointer_ReadsADronesLaneToo()
    {
        var run = Fights.Trips.First(t => t.Run.Report.Any(n => n.Kind == RunNoteKind.DroneDown)).Run;
        var fall = run.Report.First(n => n.Kind == RunNoteKind.DroneDown);
        var lanes = Fights.Lanes(run);
        var lane = run.Bots.Count + fall.Drone - 1;

        Assert.That(lanes.MarkTip(lane, lanes.WorkStart + fall.At!.Value), Does.Contain($"DRONE {fall.Drone}"));
        if (fall.At < run.WorkTicks)
        {
            Assert.That(lanes.Tip(lane, lanes.WorkStart + fall.At.Value), Does.StartWith("DOWN "));
        }
    }
}
