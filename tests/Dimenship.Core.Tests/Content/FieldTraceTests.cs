using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Programs;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// What a trip says of each bot's orders and their reason (trip simulation spec, Decision 16), on the Rift's rules and the
/// miner of <see cref="FieldRunTests"/>: a rock straight out at 100 m is 10 ticks' flight and a full load 8 ticks' cutting,
/// so a bot alone picks at 0, arrives at 10, is full at 18, is home at 28 and has unloaded at 30.
/// </summary>
public class FieldTraceTests
{
    private const long Hold = 8_000_000;

    private static readonly TargetKindId RockKind = new("rock");
    private static readonly FieldRules Rift = FieldVessel.Field;
    private static readonly ContentCatalog Catalog = FieldRunTests.Catalog;
    private static readonly FacilityProgram Nearest = SpecPrograms.NearestRock;
    private static readonly SortBy NearestFirst = new("distance", SortOrder.Low);
    private static readonly WhereNumber Untaken = new("locks", Comparison.LessThan, 1);
    private static readonly RuleStep[] HomeAndExit = { new ReturnToCraft(), new ExitProgram() };

    /// <summary>Nearest Rock among the rocks no other bot has.</summary>
    private static readonly FacilityProgram SpreadOut = Program(FieldVessel.SpreadOut.ToArray());

    private static FacilityProgram Program(params ProgramRule[] rules) => Nearest with { Rules = rules };

    private static ProgramRule Find(string name, TargetKindId kind, params TargetStage[] stages) =>
        new(name, new RuleStep[] { SpecPrograms.If(new FactHolds(Fact.HasNoTarget), new RuleStep[] { new SetTarget(kind, stages) }) });

    private static ProgramRule Find(params TargetStage[] stages) => Find("Find", RockKind, stages);

    private static FieldTrace Trace(IReadOnlyList<FieldRock> rocks, params FacilityProgram[] programs) => Trace(Rift, rocks, Hold, programs);

    private static FieldTrace Trace(FieldRules rules, IReadOnlyList<FieldRock> rocks, long hold, params FacilityProgram[] programs) =>
        FieldTrace.Of(rules, rocks, FieldVessel.MatterMix, hold, Crew(programs), Catalog);

    private static IReadOnlyList<CrewMember> Crew(IEnumerable<FacilityProgram> programs) =>
        programs.Select(p => new CrewMember(FieldVessel.MinerBuild, p)).ToList();

    /// <summary>The path of the n-th step of a kind, in the order the text has them.</summary>
    private static string PathOf<T>(FacilityProgram program, int nth = 0)
        where T : RuleStep =>
        ProgramPath.All(program.Rules).Where(s => s.Step is T).ElementAt(nth).Path;

    private static IEnumerable<(int Number, int? RefusedBy)> Refusals(TraceEntry entry) =>
        entry.Weighed!.Candidates.Select(c => (c.Number, c.RefusedBy));

    private static void RunsAgree(int seeds, int drawn, int drawnSeeds)
    {
        var site = Shipped.Catalog.Stratum(DefaultVessel.ShallowRift)!;
        var dock = Shipped.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!;
        var most = SiteWork.MostBots(site, dock);
        var purpose = site.Purpose!.Value;
        var shipped = Shipped.Catalog.Programs.Where(p => p.For == ProgramFor.OfPurpose(purpose)).ToList();
        Assert.That(shipped, Is.Not.Empty, "the shipped vessel has a mining program");

        foreach (var program in shipped)
        {
            for (var bots = 1; bots <= most; bots++)
            {
                var crew = Enumerable.Repeat(new CrewMember(Shipped.Catalog.Purpose(purpose)!.BasicSets[0], program), bots).ToList();
                for (ulong seed = 1; seed <= (ulong)seeds; seed++)
                {
                    Assert.That(
                        FieldTrace.Of(site, dock, crew, Shipped.Catalog, seed).Run, Is.EqualTo(FieldRun.Of(site, dock, crew, Shipped.Catalog, seed)),
                        $"{program.Label}, {bots} bots, seed {seed}");
                }
            }
        }

        var own = FieldRunTests.OwnPrograms;
        for (var p = 0; p < own.Count; p++)
        {
            for (var bots = 1; bots <= most; bots++)
            {
                for (ulong seed = 1; seed <= (ulong)seeds; seed++)
                {
                    Agree(Enumerable.Repeat(own[p], bots), seed, $"own program {p}, {bots} bots, seed {seed}");
                }
            }
        }

        // A crew of three on three programs, past the Rift's most: locks of two and a rock shared three ways come up only there.
        for (var n = 1; n <= drawn; n++)
        {
            var programs = Enumerable.Range(n, 3).Select(i => RandomBotPrograms.Of((ulong)i)).ToList();
            for (ulong seed = 1; seed <= (ulong)drawnSeeds; seed++)
            {
                Agree(programs.Take(1), seed, $"drawn {n}, seed {seed}");
                Agree(programs, seed, $"drawn {n} to {n + 2}, seed {seed}");
            }
        }
    }

    private static void Agree(IEnumerable<FacilityProgram> programs, ulong seed, string trip)
    {
        var crew = Crew(programs);
        var rocks = Rift.Grow(seed);

        Assert.That(
            FieldTrace.Of(Rift, rocks, FieldVessel.MatterMix, Hold, crew, Catalog).Run,
            Is.EqualTo(FieldRun.Of(Rift, rocks, FieldVessel.MatterMix, Hold, crew, Catalog)), trip);
    }

    /// <summary>
    /// The one promise the trace stands on: a sentence about a trip that tracing flew another way would explain a trip
    /// nobody saw.
    /// </summary>
    [Test]
    public void TheRunFlownWhileTracing_IsTheRunFlownWithout() => RunsAgree(seeds: 25, drawn: 50, drawnSeeds: 5);

    [Test, Category("Medium")]
    public void TheRunFlownWhileTracing_IsTheRunFlownWithout_OnManyMoreTrips() => RunsAgree(seeds: 60, drawn: 200, drawnSeeds: 6);

    [Test]
    public void EveryBot_HasACauseFromTheFirstTick_AndNeverTwoAtOneTick()
    {
        var programs = FieldRunTests.OwnPrograms.Concat(Enumerable.Range(1, 40).Select(n => RandomBotPrograms.Of((ulong)n))).ToList();
        for (var p = 0; p < programs.Count; p++)
        {
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var trace = Trace(Rift.Grow(seed), programs[p], programs[(p + 1) % programs.Count]);

                Assert.That(trace.Bots, Has.Count.EqualTo(trace.Run.Bots.Count));
                for (var bot = 0; bot < trace.Bots.Count; bot++)
                {
                    var at = trace.Bots[bot].Select(e => e.At).ToList();
                    var trip = $"program {p}, seed {seed}, bot {bot}";
                    Assert.That(at[0], Is.Zero, trip);
                    Assert.That(at, Is.Ordered.Ascending.And.Unique, trip);
                    Assert.That(at[^1], Is.LessThanOrEqualTo(trace.Run.WorkTicks), trip);
                }
            }
        }
    }

    [Test]
    public void APick_NamesItsAction_ItsRock_AndEveryRockLeft()
    {
        var trace = Trace(new[] { FieldVessel.RockAt(100, 1_600), FieldVessel.RockAt(60, 400) }, Nearest);

        var first = trace.Bots[0][0];
        Assert.That((first.At, first.Cause, first.Rock, first.Action), Is.EqualTo((0L, TraceCause.Picked, (int?)2, PathOf<SetTarget>(Nearest))));
        Assert.That(ProgramPath.Step(Nearest.Rules, first.Action!), Is.SameAs(((Branch)Nearest.Rules[1].Body[0]).Then[0]));
        Assert.That(first.Weighed!.Chosen, Is.EqualTo(2));
        Assert.That(first.Weighed.Candidates.Select(c => (c.Number, c.Place, c.Numbers["distance"], c.Numbers["load"])), Is.EqualTo(new[]
        {
            (1, (int?)2, 100_000L, 1_600_000L),
            (2, (int?)1, 60_000L, 400_000L),
        }));

        var second = trace.Bots[0].Where(e => e.Cause == TraceCause.Picked).ElementAt(1);
        Assert.That(second.Rock, Is.EqualTo(1));
        Assert.That(second.Weighed!.Candidates.Select(c => c.Number), Is.EqualTo(new[] { 1 }), "rock 2 is gone, and is not weighed");
    }

    [Test]
    public void EveryPickOfATrip_WeighsTheRocksWithAnythingLeft_ByWhatTheRunSaysOfThem()
    {
        var free = Program(Nearest.Rules[0], Find(new SortBy("locks", SortOrder.Low), NearestFirst));
        foreach (var program in new[] { Nearest, free, SpreadOut })
        {
            for (ulong seed = 1; seed <= 8; seed++)
            {
                var trace = Trace(Rift.Grow(seed), program, program);
                var run = trace.Run;
                for (var bot = 0; bot < 2; bot++)
                {
                    foreach (var pick in trace.Bots[bot].Where(e => e.Cause == TraceCause.Picked))
                    {
                        var moment = pick.At * 1000;
                        var trip = $"seed {seed}, bot {bot}, tick {pick.At}";
                        var left = Enumerable.Range(1, run.Rocks.Count).Where(k => run.Left(k, moment) > 0).ToList();
                        Assert.That(pick.Weighed!.Candidates.Select(c => c.Number), Is.EqualTo(left), trip);
                        Assert.That(pick.Weighed.Candidates.Single(c => c.Place == 1).Number, Is.EqualTo(pick.Rock), trip);
                        foreach (var rock in pick.Weighed.Candidates)
                        {
                            Assert.That(rock.Numbers["load"], Is.EqualTo(run.Left(rock.Number, moment)), trip);
                            Assert.That(rock.Numbers["distance"], Is.EqualTo(run.Place(bot, moment).DistanceTo(run.Rocks[rock.Number - 1].At)), trip);
                        }
                    }
                }
            }
        }
    }

    [Test]
    public void ATargetKept_NamesItsRock_AndTheTickItWasPicked()
    {
        var trace = Trace(new[] { FieldVessel.RockAt(100, 3_200) }, Nearest);

        Assert.That(trace.Bots[0][1], Is.EqualTo(new TraceEntry(10, TraceCause.Kept, Rock: 1, PickedAt: 0)));
        Assert.That(trace.Bots[0][4], Is.EqualTo(new TraceEntry(40, TraceCause.Kept, Rock: 1, PickedAt: 30)), "the second visit's pick, not the first");
    }

    [Test]
    public void EveryTargetKept_PointsAtThePickThatChoseIt()
    {
        // The drawn programs among them, for the ones that return and pick again every cycle: a pick made again is no new
        // entry, and the target kept after it has to name the entry that is there.
        var crews = Enumerable.Range(1, 40).Select(n => (RandomBotPrograms.Of((ulong)n), RandomBotPrograms.Of((ulong)n + 1))).Prepend((Nearest, SpreadOut));
        foreach (var ((first, second), seed) in crews.SelectMany(c => Enumerable.Range(1, 5).Select(s => (c, (ulong)s))))
        {
            var trace = Trace(Rift.Grow(seed), first, second);
            for (var bot = 0; bot < 2; bot++)
            {
                foreach (var kept in trace.Bots[bot].Where(e => e.Cause == TraceCause.Kept))
                {
                    var pick = trace.At(bot, kept.PickedAt!.Value);
                    Assert.That((pick.Cause, pick.At, pick.Rock), Is.EqualTo((TraceCause.Picked, kept.PickedAt.Value, kept.Rock)), $"seed {seed}, bot {bot}, tick {kept.At}");
                }
            }
        }
    }

    /// <summary>Full at its rock with a target line it reaches every tick: the line picks nothing while a target is held.</summary>
    [Test]
    public void ATargetLineReachedWhileOneIsHeld_IsNoCause()
    {
        var always = Program(new ProgramRule("Find", new RuleStep[] { new SetTarget(RockKind, new TargetStage[] { NearestFirst }) }));

        var trace = Trace(new[] { FieldVessel.RockAt(100, 4_800) }, always);

        Assert.That(trace.Bots[0].Select(e => (e.At, e.Cause)), Is.EqualTo(new[]
        {
            (0L, TraceCause.Picked),
            (10L, TraceCause.Kept),
            (Rift.WorkLimit, TraceCause.Recalled),
        }));
    }

    [Test]
    public void APickThatFindsNothing_LeavesAnEarlierReturnTheCause()
    {
        var program = Program(
            new ProgramRule("Back", new RuleStep[] { new ReturnToCraft() }),
            Find(new WhereNumber("load", Comparison.GreaterThan, 9_000_000)));

        var trace = Trace(new[] { FieldVessel.RockAt(100, 1_600) }, program);

        Assert.That(trace.Bots[0], Is.EqualTo(new[] { new TraceEntry(0, TraceCause.Returned, Action: PathOf<ReturnToCraft>(program)) }));
    }

    [Test]
    public void AReturnThatAPickBelowOverwrites_IsNotTheCause()
    {
        var program = Program(new ProgramRule("Back", new RuleStep[] { new ReturnToCraft() }), Find(NearestFirst));

        var trace = Trace(new[] { FieldVessel.RockAt(100, 1_600) }, program);

        var first = trace.Bots[0][0];
        Assert.That((first.At, first.Cause, first.Rock, first.Action), Is.EqualTo((0L, TraceCause.Picked, (int?)1, PathOf<SetTarget>(program))));
        Assert.That(trace.Bots[0].Select(e => e.Cause), Has.None.EqualTo(TraceCause.Returned));
    }

    /// <summary>
    /// One rule with <c>return to craft</c> under its <c>if</c> and under its <c>else</c>: at the rock the else sends the
    /// bot home, and at the craft, where a pick above it has just chosen again, the if does. The two steps are equal by
    /// value, so only where each stands can tell them apart.
    /// </summary>
    [Test]
    public void OfTwoReturnsThatReadAlike_TheOneThatSetTheCourseIsNamed()
    {
        var program = Program(
            Find(NearestFirst),
            new ProgramRule("Home", new RuleStep[]
            {
                SpecPrograms.If(new FactHolds(Fact.CarriesCargo), new RuleStep[] { new Branch(new FactHolds(Fact.AtCraft), HomeAndExit, HomeAndExit) }),
            }));
        var find = PathOf<SetTarget>(program);
        var atCraft = PathOf<ReturnToCraft>(program);
        var atRock = PathOf<ReturnToCraft>(program, 1);

        var trace = Trace(new[] { FieldVessel.RockAt(100, 4_800) }, program);

        Assert.That(ProgramPath.Step(program.Rules, atCraft), Is.EqualTo(ProgramPath.Step(program.Rules, atRock)), "they read alike");
        Assert.That(atCraft, Does.EndWith("then[0]").And.Not.EqualTo(atRock));
        Assert.That(trace.Bots[0].Select(e => (e.At, e.Cause, e.Action)), Is.EqualTo(new[]
        {
            (0L, TraceCause.Picked, find),
            (10L, TraceCause.Kept, null),
            (18L, TraceCause.Returned, atRock),
            (28L, TraceCause.Returned, atCraft),
            (30L, TraceCause.Picked, find),
            (40L, TraceCause.Kept, null),
            (48L, TraceCause.Returned, atRock),
            (58L, TraceCause.Returned, atCraft),
            (60L, TraceCause.Picked, find),
            (70L, TraceCause.Kept, null),
            (78L, TraceCause.Recalled, (string?)null),
        }));
    }

    /// <summary>
    /// A <c>return to craft</c> in each of two rules, neither ending the run. Half full, only the first is reached; full,
    /// both are, and the later one overwrites the earlier as every action does, so it is the one that set the course.
    /// </summary>
    [Test]
    public void OfTwoReturnsReachedInOneCycle_TheLaterIsNamed()
    {
        static ProgramRule HomeAt(string name, int percent) =>
            new(name, new RuleStep[] { SpecPrograms.If(new CargoFillIs(Comparison.GreaterOrEqual, percent), new RuleStep[] { new ReturnToCraft() }) });

        var program = Program(Find(NearestFirst), HomeAt("Tired", 50), HomeAt("Full", 100));
        var find = PathOf<SetTarget>(program);
        var tired = PathOf<ReturnToCraft>(program);
        var full = PathOf<ReturnToCraft>(program, 1);

        var trace = Trace(new[] { FieldVessel.RockAt(60, 800), FieldVessel.RockAt(100, 3_200) }, program);

        Assert.That(trace.Bots[0].Select(e => (e.Cause, e.Action, e.Rock)), Is.EqualTo(new[]
        {
            (TraceCause.Picked, find, (int?)1),
            (TraceCause.Kept, null, 1),
            (TraceCause.Returned, tired, null),
            (TraceCause.Picked, find, 2),
            (TraceCause.Kept, null, 2),
            (TraceCause.Returned, full, null),
            (TraceCause.Picked, find, 2),
            (TraceCause.Kept, null, 2),
            (TraceCause.Recalled, (string?)null, (int?)null),
        }));
    }

    [Test]
    public void AWait_NamesTheLastTargetLineThatFoundNothing()
    {
        var big = Find("Big", RockKind, new WhereNumber("load", Comparison.GreaterThan, 9_000_000));
        var free = Find("Free", RockKind, Untaken, NearestFirst);
        var rocks = new[] { FieldVessel.RockAt(100, 4_800) };

        foreach (var program in new[] { Program(big, free), Program(free, big) })
        {
            var last = PathOf<SetTarget>(program, 1);

            var trace = Trace(rocks, program, program);

            var pick = trace.Bots[0][0];
            Assert.That((pick.Cause, pick.Action), Is.EqualTo((TraceCause.Picked, PathOf<SetTarget>(program, program.Rules[0] == free ? 0 : 1))));
            var wait = trace.Bots[1][0];
            Assert.That((wait.At, wait.Cause, wait.Rock, wait.Action), Is.EqualTo((0L, TraceCause.FoundNothing, (int?)null, last)));
            Assert.That(Refusals(wait), Is.EqualTo(new[] { (1, (int?)0) }), "the one rock, refused by that line's where");
            Assert.That(wait.Weighed!.Chosen, Is.Null);
        }
    }

    [Test]
    public void ATargetOfAKindTheFieldLacks_FoundNothing_AndWeighedNothing()
    {
        var program = Program(Find("Find", new TargetKindId("wreck"), NearestFirst));

        var trace = Trace(new[] { FieldVessel.RockAt(100, 1_600) }, program);

        Assert.That(trace.Bots[0], Is.EqualTo(new[] { new TraceEntry(0, TraceCause.FoundNothing, Action: PathOf<SetTarget>(program)) }));
    }

    [Test]
    public void AProgramThatReachesNoTargetLine_SaysSo()
    {
        var rocks = new[] { FieldVessel.RockAt(100, 1_600) };

        Assert.That(Trace(rocks, Program(Nearest.Rules[0])).Bots[0], Is.EqualTo(new[] { new TraceEntry(0, TraceCause.NoTargetLine) }));
        Assert.That(Trace(rocks, Program()).Bots[0], Is.EqualTo(new[] { new TraceEntry(0, TraceCause.NoTargetLine) }));
    }

    /// <summary>
    /// A hold of one load is full at 18, a rock of one load is gone at 18, and a limit of 13 falls in the cut. The bot was
    /// under its pick until then; from there the program is not run, and what it would have said is no cause.
    /// </summary>
    [TestCase(RecallCause.HoldFull, 18)]
    [TestCase(RecallCause.Cleared, 18)]
    [TestCase(RecallCause.WorkLimit, 13)]
    public void FromTheRecallOn_TheCauseIsTheRecall(RecallCause cause, long at)
    {
        var trace = cause switch
        {
            RecallCause.HoldFull => Trace(Rift, new[] { FieldVessel.RockAt(100, 4_800) }, 1_600_000, Nearest),
            RecallCause.Cleared => Trace(new[] { FieldVessel.RockAt(100, 1_600) }, Nearest),
            _ => Trace(Rift with { WorkLimit = 13 }, new[] { FieldVessel.RockAt(100, 4_800) }, Hold, Nearest),
        };

        Assert.That(trace.Bots[0].Select(e => (e.At, e.Cause)), Is.EqualTo(new[]
        {
            (0L, TraceCause.Picked),
            (10L, TraceCause.Kept),
            (at, TraceCause.Recalled),
        }));
        Assert.That(trace.Bots[0][^1], Is.EqualTo(new TraceEntry(at, TraceCause.Recalled, Recall: cause)));
        for (var tick = at; tick <= trace.Run.WorkTicks; tick++)
        {
            Assert.That(trace.At(0, tick).Cause, Is.EqualTo(TraceCause.Recalled), $"tick {tick}");
        }
    }

    [Test]
    public void ABotThatCannotWork_HasTheOneEntry_ItsLack()
    {
        var crew = new[] { new CrewMember(FieldVessel.MinerBuild.With("thruster", null), Nearest), new CrewMember(FieldVessel.MinerBuild, Nearest) };

        var trace = FieldTrace.Of(Rift, new[] { FieldVessel.RockAt(100, 3_200) }, FieldVessel.MatterMix, Hold, crew, Catalog);

        Assert.That(trace.Bots[0], Is.EqualTo(new[] { new TraceEntry(0, TraceCause.CannotWork, Lack: BotLack.CannotFly) }));
        Assert.That(trace.Bots[1].Select(e => e.Lack), Is.All.EqualTo(BotLack.None));
        Assert.That(trace.Bots[1][^1].Cause, Is.EqualTo(TraceCause.Recalled), "its partner flew the whole trip");
    }

    /// <summary>
    /// Bot 2 skips a taken rock and there is one rock: it asks every tick for eighteen and is refused the same way, while
    /// the rock's load falls under bot 1's cut. The tick bot 1 turns for home the rock is free, and that is its next entry.
    /// </summary>
    [Test]
    public void TheSameDecisionMadeAgain_IsNotASecondEntry()
    {
        var trace = Trace(new[] { FieldVessel.RockAt(100, 4_800) }, SpreadOut, SpreadOut);

        Assert.That(trace.Bots[0].Take(3).Select(e => (e.At, e.Cause)), Is.EqualTo(new[]
        {
            (0L, TraceCause.Picked),
            (10L, TraceCause.Kept),
            (18L, TraceCause.Returned),
        }));
        Assert.That(trace.Bots[1].Take(2).Select(e => (e.At, e.Cause)), Is.EqualTo(new[]
        {
            (0L, TraceCause.FoundNothing),
            (18L, TraceCause.Picked),
        }));
    }

    /// <summary>
    /// Bot 2 wants a rock of a tonne or more that nobody has. The one rock is taken, so its second where refuses it; four
    /// ticks into bot 1's cut it is under a tonne, and the first does. The loads in between changed nothing that was said.
    /// </summary>
    [Test]
    public void AWaitWhoseRefusalsChange_IsANewEntry()
    {
        var choosy = Program(Find(new WhereNumber("load", Comparison.GreaterOrEqual, 1_000_000), Untaken));

        var trace = Trace(new[] { FieldVessel.RockAt(100, 1_600) }, Nearest, choosy);

        var waits = trace.Bots[1];
        Assert.That(waits.Select(e => (e.At, e.Cause)), Is.EqualTo(new[]
        {
            (0L, TraceCause.FoundNothing),
            (14L, TraceCause.FoundNothing),
            (18L, TraceCause.Recalled),
        }));
        Assert.That(waits[0].Action, Is.EqualTo(waits[1].Action));
        Assert.That(Refusals(waits[0]), Is.EqualTo(new[] { (1, (int?)1) }));
        Assert.That(Refusals(waits[1]), Is.EqualTo(new[] { (1, (int?)0) }));
        Assert.That(waits[1].Weighed!.Candidates[0].Numbers["load"], Is.EqualTo(800_000), "as weighed at the tick it changed");
    }

    [Test]
    public void At_AnswersTheEntryInForce_AtTheTickADecisionIsMade_AndBeforeTheNext()
    {
        var trace = Trace(new[] { FieldVessel.RockAt(100, 3_200) }, Nearest);
        var entries = trace.Bots[0];

        Assert.That(entries.Select(e => (e.At, e.Cause)), Is.EqualTo(new[]
        {
            (0L, TraceCause.Picked),
            (10L, TraceCause.Kept),
            (18L, TraceCause.Returned),
            (30L, TraceCause.Picked),
            (40L, TraceCause.Kept),
            (48L, TraceCause.Recalled),
        }));
        Assert.Multiple(() =>
        {
            Assert.That(trace.At(0, 0), Is.SameAs(entries[0]), "the first tick of the work");
            Assert.That(trace.At(0, 9), Is.SameAs(entries[0]));
            Assert.That(trace.At(0, 10), Is.SameAs(entries[1]), "the tick a decision is made");
            Assert.That(trace.At(0, 17), Is.SameAs(entries[1]));
            Assert.That(trace.At(0, 18), Is.SameAs(entries[2]));
            Assert.That(trace.At(0, 29), Is.SameAs(entries[2]), "home and unloading, still by the return");
            Assert.That(trace.At(0, trace.Run.WorkTicks), Is.SameAs(entries[^1]));
            Assert.That(trace.At(0, long.MaxValue), Is.SameAs(entries[^1]));
            Assert.That(() => trace.At(0, -1), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => trace.At(1, 0), Throws.InstanceOf<ArgumentOutOfRangeException>());
        });
    }

    [Test]
    public void ACrewOfNobody_HasNoBots()
    {
        var rocks = new[] { FieldVessel.RockAt(100, 1_600) };

        var trace = FieldTrace.Of(Rift, rocks, FieldVessel.MatterMix, Hold, Array.Empty<CrewMember>(), Catalog);

        Assert.That(trace.Bots, Is.Empty);
        Assert.That(trace.Run, Is.EqualTo(FieldRun.Of(Rift, rocks, FieldVessel.MatterMix, Hold, Array.Empty<CrewMember>(), Catalog)));
    }
}
