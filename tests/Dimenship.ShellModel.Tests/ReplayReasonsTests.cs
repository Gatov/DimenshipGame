using System.Globalization;
using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// What a bot is doing and the rule behind it, as one sentence (trip simulation spec, Decisions 16 and 17), on trips of
/// the shipped Rift flown by the kernel. Each row of the words table has a program built to bring it about, and its test
/// writes the whole sentence from the run alone: the rock a leg leads to, the rocks with anything left at that tick.
/// No test names a seed for what a field holds; each reads the field it flew.
/// </summary>
[TestFixture]
public sealed class ReplayReasonsTests
{
    private const string Dot = " · ";

    private static readonly TargetKindId Rock = new("rock");
    private static readonly SortBy NearestFirst = new("distance", SortOrder.Low);
    private static readonly WhereNumber Untaken = new("locks", Comparison.LessThan, 1);

    private static FacilityProgram Program(params ProgramRule[] rules) =>
        new(new ProgramId("user:9"), "Test", ProgramFor.OfPurpose(Runs.Mining), rules);

    private static ProgramRule Rule(string name, params RuleStep[] body) => new(name, body);

    private static Branch If(RuleCondition condition, RuleStep[] then, RuleStep[]? otherwise = null) => new(condition, then, otherwise);

    private static ProgramRule Find(params TargetStage[] stages) => Find(Rock, stages);

    private static ProgramRule Find(TargetKindId kind, params TargetStage[] stages) =>
        Rule("Find", If(new FactHolds(Fact.HasNoTarget), new RuleStep[] { new SetTarget(kind, stages) }));

    private static ProgramRule HomeWhen(RuleCondition condition) =>
        Rule("Go home", If(condition, new RuleStep[] { new ReturnToCraft(), new ExitProgram() }));

    /// <summary>Goes home only when full: the spec's <c>if cargo is &gt;= 100 % full</c>.</summary>
    private static readonly FacilityProgram Fill = Program(HomeWhen(new CargoFillIs(Comparison.GreaterOrEqual, 100)), Find(NearestFirst));

    /// <summary>Never goes home, so it stands full at its rock until the work limit recalls it.</summary>
    private static readonly FacilityProgram NeverHome = Program(Find(NearestFirst));

    private static readonly FacilityProgram NoRules = Program();

    /// <summary>Goes for a rock nobody has and never goes home: with its rock cut out and the others taken, it waits where it is.</summary>
    private static readonly FacilityProgram NeverHomeUntaken = Program(Find(Untaken, NearestFirst));

    /// <summary>The Rift with a field of exactly this many rocks, however little they hold.</summary>
    private static StratumDefinition Small(int rocks) =>
        Runs.Rift with { Field = Runs.Rift.Field! with { Fewest = rocks, Most = rocks, LeastTotal = rocks * 1_000_000L } };

    private static CrewMember[] Crew(params FacilityProgram[] programs) => programs.Select(p => new CrewMember(Runs.MinerBuild, p)).ToArray();

    /// <summary>A trip that is home with its lanes and its reasons, the bots named <c>HM-1</c>, <c>HM-2</c> by bay.</summary>
    private sealed record Trip(FieldRun Run, ReplayLanes Lanes, ReplayReasons Reasons, IReadOnlyList<CrewMember> Crew)
    {
        public long Start => Lanes.WorkStart;

        public string Say(int lane, long workTick) => Reasons.Sentence(lane, Start + workTick);

        public IReadOnlyList<string> Rows(int lane, long workTick) => Reasons.Rows(lane, Start + workTick);

        /// <summary>The rocks with anything left as a tick of the work begins, which is what a pick on it weighs.</summary>
        public IReadOnlyList<int> Left(long workTick) =>
            Enumerable.Range(1, Run.Rocks.Count).Where(k => Run.Left(k, workTick * 1000) > 0).ToList();

        public BotLeg First(int bot, Func<BotLeg, bool> which) => Run.Bots[bot].First(which);
    }

    private static MissionState Delivered(FieldRun run, StratumDefinition site) => new(
        new MissionId(7), site.Id, new ExecutorId("dock_a"), MissionKind.Mining, MissionPhase.Delivered,
        DepartedAtTick: 40, PhaseEndsAtTick: null, Manifest: Array.Empty<ItemAmount>(), Bays: run.Bays.ToList(),
        Destination: new StorageId("pad_a_hold"), Work: SiteWork.Of(site, run), Run: run);

    private static Trip Fly(ulong seed, params CrewMember[] crew) => Fly(Runs.Rift, seed, crew);

    private static Trip Fly(StratumDefinition site, ulong seed, params CrewMember[] crew)
    {
        var run = FieldRun.Of(site, Runs.Dock, crew, Vessel.Catalog, seed);
        var lanes = ReplayLanes.Of(Delivered(run, site), site, run.Bays.ToDictionary(bay => bay, bay => $"HM-{bay}"))
            ?? throw new AssertionException("A trip with a run has lanes.");
        var reasons = ReplayReasons.Of(lanes, run, site, Runs.Dock, crew, Vessel.Catalog, seed)
            ?? throw new AssertionException("A trip flown by these rules has reasons.");
        return new Trip(run, lanes, reasons, crew);
    }

    private static string Count(int rocks) => rocks == 1 ? "the only rock left" : $"all {rocks} rocks left";

    private static string Whole(long milli) => (milli / 1000).ToString("N0", CultureInfo.InvariantCulture);

    [Test]
    public void AFlightToTheNearestOfSeveral_NamesTheSort_AndHowManyItChoseAmong()
    {
        var trip = Fly(1, Crew(Runs.NearestRock));
        var flight = trip.Run.Bots[0][0];

        Assert.That(flight.Kind, Is.EqualTo(LegKind.Fly));
        Assert.That(trip.Say(0, 0), Is.EqualTo($"HM-1 · FLYING TO ROCK {flight.Rock} · FIND: sort by distance low first, first of {trip.Run.Rocks.Count}"));
    }

    [Test]
    public void APickWithNoSort_NamesTheTarget()
    {
        var trip = Fly(1, Crew(Program(Find())));

        Assert.That(trip.Say(0, 0), Is.EqualTo($"HM-1 · FLYING TO ROCK 1 · FIND: target = rock, first of {trip.Run.Rocks.Count}"));
    }

    /// <summary>
    /// A field of fewer rocks than the crew has bots, each skipping a taken rock: the last bot to decide finds every rock
    /// taken, on the first tick. The Rift itself always has more rocks than a crew, so the field is made small here.
    /// </summary>
    [Test]
    public void AWaitOneStageCaused_NamesThatStage_AndTheRocksItRefused()
    {
        var two = Fly(Small(2), 1, Crew(Runs.SpreadOut, Runs.SpreadOut, Runs.SpreadOut));
        var one = Fly(Small(1), 1, Crew(Runs.SpreadOut, Runs.SpreadOut));

        Assert.That(two.Run.Rocks, Has.Count.EqualTo(2));
        Assert.That(two.Say(2, 0), Is.EqualTo("HM-3 · WAITING AT THE CRAFT · FIND: where locks < 1 refused all 2 rocks left"));
        Assert.That(one.Say(1, 0), Is.EqualTo("HM-2 · WAITING AT THE CRAFT · FIND: where locks < 1 refused the only rock left"));
    }

    /// <summary>A bot that waits away from the craft says at which rock, wherever a crew of three on some field comes to wait at one.</summary>
    [Test]
    public void AWaitAtARock_SaysWhichRock()
    {
        var found = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var trip = Fly(Small(2), seed, Crew(NeverHomeUntaken, NeverHomeUntaken, NeverHomeUntaken));
            for (var lane = 0; lane < 3; lane++)
            {
                foreach (var wait in trip.Lanes.Bots[lane].Spans.Where(s => s.Kind == LaneKind.Waiting))
                {
                    var work = wait.Start - trip.Start;
                    if (trip.Run.LegAt(lane, work * 1000).Rock is var rock and not 0)
                    {
                        Assert.That(
                            trip.Reasons.Sentence(lane, wait.Start),
                            Is.EqualTo($"HM-{lane + 1} · WAITING AT ROCK {rock} · FIND: where locks < 1 refused {Count(trip.Left(work).Count)}"),
                            $"seed {seed}, lane {lane}, tick {wait.Start}");
                        found++;
                    }
                }
            }
        }

        Assert.That(found, Is.Positive, "no bot waited at a rock on any of twelve fields");
    }

    /// <summary>Wants a rock somebody has that is bigger than any: the one its partner took fails the second where, the rest the first.</summary>
    [Test]
    public void AWaitSeveralStagesCaused_SaysItsFilters()
    {
        var program = Program(Find(new WhereNumber("locks", Comparison.GreaterThan, 0), new WhereNumber("load", Comparison.GreaterThan, 9_000_000)));

        var trip = Fly(1, Crew(Runs.NearestRock, program));

        Assert.That(trip.Say(1, 0), Is.EqualTo($"HM-2 · WAITING AT THE CRAFT · FIND: its filters refused all {trip.Run.Rocks.Count} rocks left"));
    }

    [Test]
    public void ATargetOfAKindTheFieldHasNoneOf_SaysItMatchesNothing()
    {
        var trip = Fly(1, Crew(Runs.NearestRock, Program(Find(new TargetKindId("wreck"), NearestFirst))));

        Assert.That(trip.Say(1, 0), Is.EqualTo("HM-2 · WAITING AT THE CRAFT · FIND: target = wreck matches nothing here"));
    }

    [Test]
    public void AKeptTarget_ReadsAsThePickThatChoseIt()
    {
        var trip = Fly(1, Crew(Runs.NearestRock));
        var cut = trip.First(0, l => l.Kind == LegKind.Cut);

        var picked = $"FIND: sort by distance low first, first of {trip.Run.Rocks.Count}";
        Assert.That(trip.Say(0, cut.Start), Is.EqualTo($"HM-1 · CUTTING ROCK {cut.Rock} · {picked}"));
        Assert.That(trip.Say(0, cut.End - 1), Is.EqualTo($"HM-1 · CUTTING ROCK {cut.Rock} · {picked}"));
        Assert.That(trip.Rows(0, cut.Start)[0], Is.EqualTo($"TICK {trip.Start + cut.Start} · DECIDED AT TICK {trip.Start + cut.Start} · PICKED AT TICK {trip.Start}"));
        Assert.That(trip.Rows(0, cut.Start).Skip(1), Is.EqualTo(trip.Rows(0, 0).Skip(1)), "the rocks as the pick weighed them");
    }

    [Test]
    public void AFlightHomeUnderAnIf_NamesItsCondition()
    {
        var full = Fly(1, Crew(Fill));
        var shipped = Fly(1, Crew(Runs.NearestRock));

        Assert.That(
            full.Say(0, full.First(0, l => l.Kind == LegKind.Fly && l.Rock == 0).Start),
            Is.EqualTo("HM-1 · FLYING HOME · GO HOME: if cargo is >= 100 % full"));
        Assert.That(
            shipped.Say(0, shipped.First(0, l => l.Kind == LegKind.Fly && l.Rock == 0).Start),
            Is.EqualTo("HM-1 · FLYING HOME · GO HOME: if this carries cargo"));
        Assert.That(
            shipped.Say(0, shipped.First(0, l => l.Kind == LegKind.Unload).Start),
            Is.EqualTo("HM-1 · UNLOADING · GO HOME: if this carries cargo"));
    }

    [Test]
    public void AFlightHomeUnderAnElse_SaysElse_AndTheIfItFollows()
    {
        var program = Program(
            Find(NearestFirst),
            Rule("Home", If(new CargoFillIs(Comparison.LessThan, 100), new RuleStep[] { new ExitProgram() }, new RuleStep[] { new ReturnToCraft() })));

        var trip = Fly(1, Crew(program));

        Assert.That(
            trip.Say(0, trip.First(0, l => l.Kind == LegKind.Fly && l.Rock == 0).Start),
            Is.EqualTo("HM-1 · FLYING HOME · HOME: else, after if cargo is < 100 % full"));
    }

    [Test]
    public void AReturnUnderNoIf_IsNamedByItsRule()
    {
        var trip = Fly(1, Crew(Runs.NearestRock, Program(Rule("Back", new ReturnToCraft()))));

        Assert.That(trip.Say(1, 0), Is.EqualTo("HM-2 · IDLE AT THE CRAFT · BACK: return to craft"));
    }

    [Test]
    public void ABotNoRuleGaveATarget_SaysSo()
    {
        var trip = Fly(1, Crew(Runs.NearestRock, NoRules));

        Assert.That(trip.Say(1, 0), Is.EqualTo("HM-2 · IDLE AT THE CRAFT · NO RULE GAVE IT A TARGET"));
    }

    [Test]
    public void AFlightHomeOnTheRecall_SaysWhichRecall()
    {
        // The Rift holds twice the craft's hold, so the shipped program's trip ends by a full hold, and a bot that never
        // goes home stands at its rock to the limit. No field of a site is ever cut out before its hold is full, since a
        // field holds at least what a trip may land, so the third recall is asked of the words alone.
        var cases = new[]
        {
            (Fly(1, Crew(Runs.NearestRock)), "THE HOLD IS FULL"),
            (Fly(1, Crew(NeverHome)), "THE WORK LIMIT IS REACHED"),
        };

        foreach (var (trip, why) in cases)
        {
            var home = trip.Run.Bots[0].Last(l => l.Kind == LegKind.Fly);
            Assert.That(home.Rock, Is.Zero);
            Assert.That(trip.Say(0, home.Start), Is.EqualTo($"HM-1 · FLYING HOME · THE CRAFT RECALLED IT: {why}"));
            Assert.That(trip.Rows(0, home.Start), Has.Count.EqualTo(1));
        }

        Assert.That(ReasonWords.Recalled(RecallCause.Cleared), Is.EqualTo("THE CRAFT RECALLED IT: THE FIELD IS CLEARED"));
        Assert.That(ReasonWords.Recalled(RecallCause.AllDown), Is.EqualTo("THE CRAFT RECALLED IT: EVERY BOT THAT LEFT IS DOWN"));
        Assert.That(Enum.GetValues<RecallCause>().Select(ReasonWords.Recalled), Is.Unique, "each has its words");
    }

    [Test]
    public void ABotStandingLoadedAtItsRock_HoldsCargoThere_ByThePickItKeeps()
    {
        var trip = Fly(1, Crew(NeverHome));
        var stand = trip.First(0, l => l.Kind == LegKind.Hover && l.CargoBefore > 0);

        Assert.That(
            trip.Say(0, stand.Start),
            Is.EqualTo($"HM-1 · HOLDING CARGO AT ROCK {stand.Rock} · FIND: sort by distance low first, first of {trip.Run.Rocks.Count}"));
    }

    [Test]
    public void ABotThatCannotWork_SaysWhatItLacks()
    {
        var grounded = new CrewMember(Runs.MinerBuild.With("thruster", null), Runs.NearestRock);

        var trip = Fly(1, grounded, new CrewMember(Runs.MinerBuild, Runs.NearestRock));

        Assert.That(trip.Say(0, 0), Is.EqualTo("HM-1 · IDLE AT THE CRAFT · IT CANNOT WORK THE FIELD: NO THRUSTER"));
        Assert.That(trip.Rows(0, 0), Is.EqualTo(new[] { $"TICK {trip.Start} · DECIDED AT TICK {trip.Start}" }));
    }

    private static IEnumerable<Trip> Trips()
    {
        var grounded = new CrewMember(Runs.MinerBuild.With("thruster", null), Runs.NearestRock);
        var crews = new[]
        {
            Crew(Runs.NearestRock), Crew(Runs.NearestRock, Runs.NearestRock), Crew(Runs.SpreadOut, Runs.SpreadOut, Runs.SpreadOut),
            Crew(Fill, Runs.FreeFirst), Crew(NeverHome, NeverHome), Crew(Runs.NearestRock, NoRules),
            new[] { grounded, new CrewMember(Runs.MinerBuild, Runs.NearestRock) },
        };
        return crews.SelectMany(crew => Enumerable.Range(1, 6).Select(seed => Fly((ulong)seed, crew)));
    }

    [Test]
    public void ThereIsASentence_AtEveryTickOfTheWork_ForEveryBot()
    {
        foreach (var trip in Trips())
        {
            for (var lane = 0; lane < trip.Lanes.Bots.Count; lane++)
            {
                for (var tick = trip.Lanes.WorkStart; tick < trip.Lanes.WorkEnd; tick++)
                {
                    var parts = trip.Reasons.Sentence(lane, tick).Split(Dot);
                    Assert.That(parts, Has.Length.EqualTo(3), $"lane {lane}, tick {tick}");
                    Assert.That(parts, Has.None.Empty);
                    Assert.That(parts[0], Is.EqualTo(trip.Lanes.Bots[lane].Name));
                    Assert.That(trip.Reasons.Rows(lane, tick)[0], Does.StartWith($"TICK {tick} · DECIDED AT TICK "));
                }
            }
        }
    }

    /// <summary>
    /// A program of <paramref name="seed"/>, the same each time: one to four rules of targets with their stages,
    /// returns, exits and ifs with an else or an else if, kept only when the editor would take it. The trips above are
    /// shaped by hand to bring each row of the words table about; these are shaped by nobody.
    /// </summary>
    private static FacilityProgram Drawn(int seed)
    {
        var miners = ProgramFor.OfPurpose(Runs.Mining);
        var catalog = Vessel.Catalog;
        for (var attempt = 0; ; attempt++)
        {
            var random = new Random((seed * 7919) + attempt);
            var rules = Enumerable.Range(1, random.Next(1, 5)).Select(n => Rule($"Rule {n}", DrawnSteps(random, 0))).ToList();
            if (ProgramCheck.Faults(miners, rules, catalog).Count == 0)
            {
                return new FacilityProgram(new ProgramId($"user:{seed}"), $"Drawn {seed}", miners, rules);
            }
        }
    }

    private static RuleStep[] DrawnSteps(Random random, int depth) =>
        Enumerable.Range(0, random.Next(1, 3)).Select(_ => DrawnStep(random, depth)).ToArray();

    private static RuleStep DrawnStep(Random random, int depth)
    {
        string[] properties = { "distance", "locks", "load" };
        var comparisons = Enum.GetValues<Comparison>();
        Fact[] facts = { Fact.HasNoTarget, Fact.CarriesCargo, Fact.AtCraft };
        RuleCondition Condition() => random.Next(4) == 0
            ? new CargoFillIs(comparisons[random.Next(comparisons.Length)], random.Next(0, 11) * 10)
            : new FactHolds(facts[random.Next(facts.Length)]);
        TargetStage Where() => random.Next(3) switch
        {
            0 => new WhereNumber("distance", comparisons[random.Next(comparisons.Length)], random.Next(0, 31) * 10_000L),
            1 => new WhereNumber("locks", comparisons[random.Next(comparisons.Length)], random.Next(0, 4)),
            _ => new WhereNumber("load", comparisons[random.Next(comparisons.Length)], random.Next(0, 11) * 500_000L),
        };

        switch (random.Next(depth < 2 ? 10 : 6))
        {
            case < 3:
                var count = random.Next(0, 5);
                var wheres = random.Next(0, count + 1);
                return new SetTarget(Rock, Enumerable.Range(0, count)
                    .Select(i => i < wheres ? Where() : new SortBy(properties[random.Next(3)], random.Next(2) == 0 ? SortOrder.Low : SortOrder.High))
                    .ToList());
            case < 5:
                return new ReturnToCraft();
            case 5:
                return new ExitProgram();
            default:
                var otherwise = random.Next(4) switch
                {
                    0 => DrawnSteps(random, depth + 1),
                    1 => new RuleStep[] { If(Condition(), DrawnSteps(random, depth + 1), random.Next(2) == 0 ? DrawnSteps(random, depth + 1) : null) },
                    _ => null,
                };
                return If(Condition(), DrawnSteps(random, depth + 1), otherwise);
        }
    }

    /// <summary>
    /// The sentence is asked on every tick a replay plays, so a program whose shape it cannot word would throw on each
    /// frame of that replay. Whatever a program does, every tick of the work has its three parts, and its rows a tone each.
    /// </summary>
    [Test]
    public void WhateverTheProgram_EveryTickOfTheWorkHasItsSentence_AndItsRowsATone()
    {
        var doings = new HashSet<string>();
        var causes = new HashSet<string>();
        for (var seed = 1; seed <= 40; seed++)
        {
            var crew = seed % 2 == 0 ? Crew(Drawn(seed)) : Crew(Drawn(seed), Drawn(seed + 1000));
            var trip = Fly((ulong)((seed % 5) + 1), crew);
            for (var lane = 0; lane < trip.Lanes.Bots.Count; lane++)
            {
                for (var tick = trip.Lanes.WorkStart; tick < trip.Lanes.WorkEnd; tick++)
                {
                    var where = $"program {seed}, lane {lane}, tick {tick}";
                    var parts = trip.Reasons.Sentence(lane, tick).Split(Dot);
                    Assert.That(parts, Has.Length.EqualTo(3), where);
                    Assert.That(parts, Has.None.Empty, where);
                    var rows = trip.Reasons.Rows(lane, tick);
                    Assert.That(rows[0], Does.StartWith($"TICK {tick} · DECIDED AT TICK "), where);
                    Assert.That(trip.Reasons.Tones(lane, tick), Has.Count.EqualTo(rows.Count), where);
                    doings.Add(parts[1].Split(' ')[0]);
                    causes.Add(parts[2]);
                }
            }
        }

        Assert.That(doings, Is.SupersetOf(new[] { "FLYING", "CUTTING", "UNLOADING", "WAITING", "IDLE" }), "fixture: the drawn trips do every kind of thing");
        Assert.That(causes, Has.Count.GreaterThan(40), "fixture: and for many reasons");
    }

    /// <summary>
    /// An <c>else if</c> is the <c>if</c> the bot was sent home under, and reads as one: named as the <c>else</c> of the
    /// condition above it, the sentence would give a condition that was false as the reason.
    /// </summary>
    [Test]
    public void AFlightHomeUnderAnElseIf_NamesItsOwnCondition()
    {
        var never = new CargoFillIs(Comparison.LessThan, 0);
        var program = Program(
            Rule("Go home", If(never, new RuleStep[] { new ReturnToCraft() }, new RuleStep[]
            {
                If(new FactHolds(Fact.CarriesCargo), new RuleStep[] { new ReturnToCraft(), new ExitProgram() }),
            })),
            Find(NearestFirst));
        var trip = Fly(1, Crew(program));
        var home = trip.First(0, l => l.Kind == LegKind.Fly && l.Rock == 0);

        Assert.That(trip.Say(0, home.Start), Is.EqualTo("HM-1 · FLYING HOME · GO HOME: if this carries cargo"));
    }

    [Test]
    public void TheDoing_IsTheWordOfTheLanesSpan()
    {
        foreach (var trip in Trips())
        {
            for (var lane = 0; lane < trip.Lanes.Bots.Count; lane++)
            {
                foreach (var span in trip.Lanes.Bots[lane].Spans)
                {
                    for (var tick = span.Start; tick < span.End; tick++)
                    {
                        Assert.That(trip.Reasons.Sentence(lane, tick).Split(Dot)[1], Does.StartWith(ReplayWords.Of(span.Kind)), $"lane {lane}, tick {tick}");
                    }
                }
            }
        }
    }

    [Test]
    public void OutsideTheWork_ThereIsNone()
    {
        var trip = Fly(1, Crew(Runs.NearestRock, Runs.NearestRock));
        var lanes = trip.Lanes;

        foreach (var tick in new[] { -1, 0, lanes.WorkStart - 1, lanes.WorkEnd, lanes.WorkEnd + 1, lanes.Length, lanes.Length + 1 })
        {
            Assert.That(trip.Reasons.Sentence(0, tick), Is.Empty, $"tick {tick}");
            Assert.That(trip.Reasons.Rows(0, tick), Is.Empty, $"tick {tick}");
        }

        Assert.That(trip.Reasons.Sentence(0, lanes.WorkStart), Is.Not.Empty, "the first tick of the work");
        Assert.That(trip.Reasons.Sentence(0, lanes.WorkEnd - 1), Is.Not.Empty, "its last");
        Assert.That(trip.Reasons.Sentence(-1, lanes.WorkStart), Is.Empty, "no such lane");
        Assert.That(trip.Reasons.Sentence(2, lanes.WorkStart), Is.Empty);
        Assert.That(trip.Reasons.Rows(2, lanes.WorkStart), Is.Empty);
    }

    [Test]
    public void TheRows_HoldEveryRockThePickWeighed_ItsNumbers_AndWhatRefusedItOrItsPlace()
    {
        var trip = Fly(1, Crew(Runs.NearestRock, Runs.SpreadOut));
        var rocks = trip.Run.Rocks;
        var taken = trip.Run.Bots[0][0].Rock;

        // Bot 1 picks at its dock with nobody targeting anything: every rock is placed by its distance, ties by number.
        var first = trip.Rows(0, 0);
        var dock = trip.Run.Place(0, 0);
        var order = Enumerable.Range(1, rocks.Count).OrderBy(k => dock.DistanceTo(rocks[k - 1].At)).ThenBy(k => k).ToList();
        string[] ordinals = { "1ST", "2ND", "3RD", "4TH", "5TH", "6TH", "7TH", "8TH", "9TH", "10TH", "11TH", "12TH", "13TH", "14TH", "15TH", "16TH" };
        Assert.That(first[0], Is.EqualTo($"TICK {trip.Start} · DECIDED AT TICK {trip.Start}"));
        Assert.That(first.Skip(1), Is.EqualTo(Enumerable.Range(1, rocks.Count).Select(k =>
            $"ROCK {k} · {Whole(dock.DistanceTo(rocks[k - 1].At))} M · 0 LOCKS · {Whole(rocks[k - 1].Load)} KG · {ordinals[order.IndexOf(k)]}")));
        Assert.That(order[0], Is.EqualTo(taken));

        // Bot 2 picks the same tick, after bot 1: that rock has a lock, and its where refuses it.
        var second = trip.Rows(1, 0);
        var away = trip.Run.Place(1, 0);
        Assert.That(second[taken], Is.EqualTo(
            $"ROCK {taken} · {Whole(away.DistanceTo(rocks[taken - 1].At))} M · 1 LOCK · {Whole(rocks[taken - 1].Load)} KG · REFUSED BY where locks < 1"));
        Assert.That(second.Skip(1).Count(row => row.EndsWith(" · 1ST", StringComparison.Ordinal)), Is.EqualTo(1));
        Assert.That(second, Has.Count.EqualTo(rocks.Count + 1));
    }

    /// <summary>
    /// Sixteen rows of one tone make the player read every one for the rock that was chosen. A view lights the rows by
    /// what became of each rock, and is told which is which: it reads no row's words to find out.
    /// </summary>
    [Test]
    public void EachRowHasATone_TheHeading_TheRockChosen_TheOthersLeft_AndTheRefused()
    {
        var trip = Fly(1, Crew(Runs.NearestRock, Runs.SpreadOut));
        var taken = trip.Run.Bots[0][0].Rock;

        var first = trip.Reasons.Tones(0, trip.Start);
        Assert.That(first, Has.Count.EqualTo(trip.Rows(0, 0).Count), "a tone a row");
        Assert.That(
            trip.Reasons.Listed(0, trip.Start).Select(row => (row.Text, row.Tone)), Is.EqualTo(trip.Rows(0, 0).Zip(first)),
            "one list, which the rows and the tones are each a half of");
        Assert.That(first[0], Is.EqualTo(RowTone.Heading));
        Assert.That(first[taken], Is.EqualTo(RowTone.Chosen));
        Assert.That(first.Count(tone => tone == RowTone.Chosen), Is.EqualTo(1));
        Assert.That(first.Skip(1).Where(tone => tone != RowTone.Chosen), Is.All.EqualTo(RowTone.Left), "nothing refuses a rock of the first pick");

        var rows = trip.Rows(1, 0);
        var second = trip.Reasons.Tones(1, trip.Start);
        Assert.That(second[taken], Is.EqualTo(RowTone.Refused), "its where refuses the rock the first bot took");
        for (var i = 1; i < rows.Count; i++)
        {
            Assert.That(second[i], Is.EqualTo(
                rows[i].EndsWith(" · 1ST", StringComparison.Ordinal) ? RowTone.Chosen
                : rows[i].Contains("REFUSED BY", StringComparison.Ordinal) ? RowTone.Refused
                : RowTone.Left), rows[i]);
        }

        var home = Fly(1, Crew(Runs.NearestRock));
        var flight = home.First(0, l => l.Kind == LegKind.Fly && l.Rock == 0);
        Assert.That(home.Reasons.Tones(0, home.Start + flight.Start + 1), Is.EqualTo(new[] { RowTone.Heading }), "a cause with no pick");
        Assert.That(home.Reasons.Tones(0, home.Start - 1), Is.Empty, "outside the work");
        Assert.That(home.Reasons.Tones(5, home.Start), Is.Empty, "a lane the trip has not");
    }

    [Test]
    public void ACauseWithNoPick_HasTheOneRow()
    {
        var trip = Fly(1, Crew(Runs.NearestRock));
        var home = trip.First(0, l => l.Kind == LegKind.Fly && l.Rock == 0);

        Assert.That(trip.Rows(0, home.Start + 1), Is.EqualTo(new[] { $"TICK {trip.Start + home.Start + 1} · DECIDED AT TICK {trip.Start + home.Start}" }));
    }

    /// <summary>A rule named as no shipped rule is: the words can only have come from the crew's own copy.</summary>
    [Test]
    public void TheSentence_ReadsTheProgramTheTripFlew()
    {
        var program = Program(Rule("Zanzibar", If(new FactHolds(Fact.HasNoTarget), new RuleStep[] { new SetTarget(Rock, new TargetStage[] { new SortBy("load", SortOrder.High) }) })));
        Assert.That(Vessel.Catalog.Programs.SelectMany(p => p.Rules).Select(r => r.Name), Has.None.EqualTo("Zanzibar").IgnoreCase);

        var trip = Fly(1, Crew(program));

        Assert.That(trip.Say(0, 0), Does.EndWith($"ZANZIBAR: sort by load high first, first of {trip.Run.Rocks.Count}"));
    }

    /// <summary>A view too short for every row says how many rocks it left out, in the table's words like every other.</summary>
    [Test]
    public void TheRowsLeftOut_AreCounted()
    {
        Assert.That(ReasonWords.More(9), Is.EqualTo("+ 9 MORE ROCKS"));
        Assert.That(ReasonWords.More(1), Is.EqualTo("+ 1 MORE ROCK"));
    }

    /// <summary>
    /// Which cell is the count, and that it reads as the heading does, is said where a test reaches it: a view that
    /// chose the cell would be the one place the rows' order is decided with nothing to hold it.
    /// </summary>
    [Test]
    public void WhereTheRowsDoNotAllFit_TheCellAfterThoseKept_CountsTheRest_AndReadsAsTheHeading()
    {
        var rows = new[]
        {
            new ReasonRow("TICK 9", RowTone.Heading), new ReasonRow("ROCK 1", RowTone.Chosen), new ReasonRow("ROCK 2", RowTone.Left),
            new ReasonRow("ROCK 3", RowTone.Refused), new ReasonRow("ROCK 4", RowTone.Left),
        };

        Assert.That(
            ReplayReasons.Shown(rows, new VerboseRows(Columns: 1, Rows: 3, Kept: 2, More: 3)),
            Is.EqualTo(new[] { rows[0], rows[1], new ReasonRow("+ 3 MORE ROCKS", RowTone.Heading) }));
        Assert.That(ReplayReasons.Shown(rows, new VerboseRows(Columns: 2, Rows: 3, Kept: 5, More: 0)), Is.EqualTo(rows), "all of them, and no count");
        Assert.That(ReplayReasons.Shown(rows, default), Is.Empty, "no room for the heading and a count is no row at all");
    }

    [Test]
    public void ARunThatIsNotTheTraces_HasNoReasons()
    {
        var crew = Crew(Runs.NearestRock);
        var trip = Fly(1, crew);
        var other = FieldRun.Of(Runs.Rift, Runs.Dock, crew, Vessel.Catalog, 2);
        Assert.That(other, Is.Not.EqualTo(trip.Run));

        Assert.That(ReplayReasons.Of(trip.Lanes, other, Runs.Rift, Runs.Dock, crew, Vessel.Catalog, 1), Is.Null, "another field's run");
        Assert.That(ReplayReasons.Of(trip.Lanes, trip.Run, Runs.Rift, Runs.Dock, Crew(Fill), Vessel.Catalog, 1), Is.Null, "another crew's programs");
        Assert.That(ReplayReasons.Of(trip.Lanes, trip.Run, Runs.Rift, Runs.Dock, crew, Vessel.Catalog, 1), Is.Not.Null);
    }

    [Test]
    public void ATripWithNoLanes_HasNoReasons()
    {
        var nobody = Array.Empty<CrewMember>();
        var run = FieldRun.Of(Runs.Rift, Runs.Dock, nobody, Vessel.Catalog, 1);
        var lanes = ReplayLanes.Of(Delivered(run, Runs.Rift), Runs.Rift, new Dictionary<int, string>())!;

        Assert.That(ReplayReasons.Of(lanes, run, Runs.Rift, Runs.Dock, nobody, Vessel.Catalog, 1), Is.Null);
    }

    /// <summary>The tick, of any fight, at which <paramref name="which"/> of a lane's leg is so, and what is said there.</summary>
    private static List<(FieldRun Run, int Lane, BotLeg Leg, string Said)> SaidOf(Func<FieldRun, int, BotLeg, bool> which)
    {
        var said = new List<(FieldRun, int, BotLeg, string)>();
        foreach (var (run, crew, seed) in Fights.Trips)
        {
            var (lanes, reasons) = (Fights.Lanes(run), Fights.Reasons(run, crew, seed));
            var legs = run.Bots.Concat(run.Drones).ToList();
            for (var lane = 0; lane < legs.Count; lane++)
            {
                said.AddRange(legs[lane].Where(leg => leg.End > leg.Start && which(run, lane, leg))
                    .Select(leg => (run, lane, leg, reasons.Sentence(lane, lanes.WorkStart + leg.Start))));
            }
        }

        Assert.That(said, Is.Not.Empty, "fixture: no fight shows it");
        return said;
    }

    [Test]
    public void AFightersSentence_NamesTheDrone_AndTheRuleThatPickedIt()
    {
        foreach (var (run, lane, leg, said) in SaidOf((run, lane, leg) => lane < run.Bots.Count && leg.Kind == LegKind.Engage && leg.Start == 0))
        {
            var pick = run.Drones.Count == 1 ? "the only drone" : $"first of {run.Drones.Count}";
            Assert.That(said, Does.StartWith($"HF-{lane + 1} · FIGHTING DRONE {leg.Rock} · HEAD ON, NO RULE SETS ONE · FIGHT: "));
            Assert.That(said, run.Drones.Count == 1 ? Does.Not.Contain("ROCK") : Does.EndWith(pick));
        }
    }

    [Test]
    public void AFlightToAHeap_AndItsLoading_CallItScrap()
    {
        foreach (var (_, _, leg, said) in SaidOf((run, lane, leg) => lane < run.Bots.Count && leg.IsScrap && leg.Kind == LegKind.Load))
        {
            Assert.That(said, Does.Contain($" · LOADING SCRAP {leg.Rock} · GATHER: "));
        }

        foreach (var (_, _, leg, said) in SaidOf((run, lane, leg) => lane < run.Bots.Count && leg.IsScrap && leg.Kind == LegKind.Fly && leg.Rock > 0))
        {
            Assert.That(said, Does.Contain($" · FLYING TO SCRAP {leg.Rock} · GATHER: "));
        }
    }

    [Test]
    public void ABotThatIsDown_SaysSo()
    {
        foreach (var (_, lane, _, said) in SaidOf((run, lane, leg) => lane < run.Bots.Count && leg.Kind == LegKind.Down))
        {
            Assert.That(said, Does.StartWith($"HF-{lane + 1} · DOWN "));
        }
    }

    /// <summary>The swarm's program is a find of a later step, and a line of it here would give it away (drone swarm spec, Decision 16).</summary>
    [Test]
    public void ADrone_SaysWhatItDoes_AndNeverWhy()
    {
        foreach (var (run, lane, leg, said) in SaidOf((run, lane, _) => lane >= run.Bots.Count))
        {
            var doing = leg.Kind switch
            {
                LegKind.Engage => $"FIGHTING HF-{leg.Rock} · {Vessel.Catalog.Tactic(leg.Flown!.Value)!.Label.ToUpperInvariant()}",
                LegKind.Down => "DOWN IN OPEN SPACE",
                _ => "PATROLLING THE SHIP",
            };
            var parts = said.Split(" · ");
            var told = $"DRONE {lane - run.Bots.Count + 1} · {doing}".Split(" · ");
            Assert.That(parts.Take(told.Length), Is.EqualTo(told));

            // It may have fired on the very tick it turned to this one, and what a shot did is no reason.
            Assert.That(parts.Skip(told.Length).ToArray(), Has.Length.LessThanOrEqualTo(leg.Kind == LegKind.Engage ? 1 : 0).And.All.StartWith("LAST SHOT FOR "));
        }

        var (first, crew, seed) = Fights.Trips[0];
        var lanes = Fights.Lanes(first);
        Assert.That(Fights.Reasons(first, crew, seed).Rows(first.Bots.Count, lanes.WorkStart), Is.Empty);
    }

    /// <summary>What each share took, and not what it left: the player asks what became of the rest.</summary>
    [TestCase(80, 1000, 1000, "LAST SHOT FOR 80: NOTHING LOST")]
    [TestCase(48, 600, 1000, "LAST SHOT FOR 48: RANGE TOOK 40 %")]
    [TestCase(20, 1000, 255, "LAST SHOT FOR 20: TURNING TOOK 74.5 %")]
    [TestCase(20, 500, 500, "LAST SHOT FOR 20: RANGE TOOK 50 %, TURNING 50 % OF THE REST")]
    [TestCase(0, 0, 400, "LAST SHOT FOR 0: RANGE TOOK 100 %")]
    public void AShot_SaysWhatEachShareTook(long damage, long range, long following, string words) =>
        Assert.That(ReasonWords.LastShot(new Shot(3, true, 1, 1, damage, new ShotShares(range, following))), Is.EqualTo(words));

    /// <summary>At every tick of every fight: the last shot at the target the flier has now, and none where it has not fired at it.</summary>
    [Test]
    public void AFightersSentence_SaysItsLastShotAtItsTarget_AndNoOlderOne()
    {
        var (told, silent) = (0, 0);
        foreach (var (run, crew, seed) in Fights.Trips)
        {
            var (lanes, reasons) = (Fights.Lanes(run), Fights.Reasons(run, crew, seed));
            for (var lane = 0; lane < lanes.All.Count; lane++)
            {
                var (drone, number) = lane < run.Bots.Count ? (false, lane + 1) : (true, lane - run.Bots.Count + 1);
                var own = run.Shots.Where(s => s.ByDrone == drone && s.Shooter == number).ToList();
                for (var tick = lanes.WorkStart; tick < lanes.WorkEnd; tick++)
                {
                    var span = lanes.SpanAt(lane, tick)!;
                    var shots = own.Where(s => lanes.WorkStart + s.At >= span.Start && lanes.WorkStart + s.At <= tick).ToList();
                    var said = reasons.Sentence(lane, tick);
                    if (span.Whom is not null && shots.Count > 0)
                    {
                        Assert.That(said, Does.StartWith($"{lanes.All[lane].Name} · {ReplayWords.Of(span.Kind, span.Whom)} · ").And.Contain($" · {ReasonWords.LastShot(shots[^1])}"));
                        told++;
                    }
                    else
                    {
                        Assert.That(said, Does.Not.Contain("SHOT"));
                        silent += span.Kind == LaneKind.Fighting ? 1 : 0;
                    }
                }
            }
        }

        Assert.That((told > 0, silent > 0), Is.EqualTo((true, true)), "fixture: nobody fired, or everybody always had");
    }

    /// <summary>
    /// The bot's own sentence, at every tick of a trip that flies all three: how it flies and by which rule, or that none says, and why it left.
    /// </summary>
    [Test]
    public void AFightersSentence_NamesItsTactic_AndTheRuleBehindIt()
    {
        var (run, crew, seed) = Fights.Changing;
        var (lanes, reasons) = (Fights.Lanes(run), Fights.Reasons(run, crew, seed));
        var said = new HashSet<string>();
        for (var tick = 0; tick < run.WorkTicks; tick++)
        {
            var leg = run.LegAt(0, tick * 1000L);
            var sentence = reasons.Sentence(0, lanes.WorkStart + tick);
            switch (leg.Kind)
            {
                case LegKind.Engage:
                    var flown = leg.Flown == Maneuver.HeadOn ? "HEAD ON, NO RULE SETS ONE" : "CIRCLE BY DODGE";
                    Assert.That(sentence, Does.StartWith($"HF-1 · FIGHTING DRONE {leg.Rock} · {flown} · ").And.EndWith($"FIGHT: sort by distance low first, first of {sentence.Split(' ')[^1]}"));
                    said.Add(flown);
                    break;
                case LegKind.Retreat:
                    Assert.That(sentence, Does.StartWith(leg.Rock > 0 ? $"HF-1 · RETREATING FROM DRONE {leg.Rock} · " : "HF-1 · RETREATING · ").And.EndWith(" · LEAVE: if armour is < 70 %"));
                    said.Add("retreat");
                    break;
            }
        }

        Assert.That(said, Is.EquivalentTo(new[] { "HEAD ON, NO RULE SETS ONE", "CIRCLE BY DODGE", "retreat" }), "fixture");
    }

    /// <summary>How far off it is flown is half of what the line said, and changes with nothing else in the sentence.</summary>
    [Test]
    public void AFightersSentence_SaysHowFarOffItsTacticIsFlown()
    {
        var (run, crew, seed) = Fights.ClosingIn;
        var (lanes, reasons) = (Fights.Lanes(run), Fights.Reasons(run, crew, seed));
        var said = new HashSet<int?>();
        for (var tick = 0; tick < run.WorkTicks; tick++)
        {
            var leg = run.LegAt(0, tick * 1000L);
            if (leg.Kind == LegKind.Engage)
            {
                var flown = leg.RangePercent == 120 ? "HEAD ON AT 120 % BY HOLD" : "HEAD ON AT 60 % BY CLOSE IN";
                Assert.That(reasons.Sentence(0, lanes.WorkStart + tick), Does.StartWith($"HF-1 · FIGHTING DRONE {leg.Rock} · {flown} · "));
                said.Add(leg.RangePercent);
            }
        }

        Assert.That(said, Is.EquivalentTo(new int?[] { 120, 60 }), "fixture");
    }

    /// <summary>A drone's number is a find, and is seen in how it flies: its sentence would read it out before the player had won it.</summary>
    [Test]
    public void ADronesSentence_KeepsItsNumberToItself()
    {
        var site = Vessel.Catalog.Stratum(new StratumId("lost_freighter"))!;
        var crew = Fights.Crew(Fights.Fighter, Fights.Fighter);
        var told = 0;
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var run = FieldRun.Of(site, Runs.Dock, crew, Vessel.Catalog, seed);
            var lanes = ReplayLanes.Of(Fights.Over(run), site, Fights.Names(run))!;
            var reasons = ReplayReasons.Of(lanes, run, site, Runs.Dock, crew, Vessel.Catalog, seed)!;
            for (var drone = 0; drone < run.Drones.Count; drone++)
            {
                foreach (var leg in run.Drones[drone].Where(l => l.RangePercent is not null && l.End > l.Start))
                {
                    var said = reasons.Sentence(run.Bots.Count + drone, lanes.WorkStart + leg.Start);
                    Assert.That(said, Does.Contain($" · FIGHTING HF-{leg.Rock} · CIRCLE").And.Not.Contain("110"));
                    told++;
                }
            }
        }

        Assert.That(told, Is.Positive, "fixture: none flew by a number");
    }

    /// <summary>The first is aboard with its program off while the other fights on.</summary>
    [Test]
    public void ABotSwitchedOff_SaysThatItRetreated()
    {
        var crew = Fights.Crew(Fights.Tactical, Fights.ToTheEnd);
        var (run, seed) = Enumerable.Range(1, 60).Select(s => (Fights.Fly((ulong)s, crew), (ulong)s))
            .First(t => t.Item1.Bots[0].Any(l => l.Kind == LegKind.Docked && l.Start > 0 && l.End > l.Start));
        var docked = run.Bots[0].Last(l => l.Kind == LegKind.Docked);

        Assert.That(
            Fights.Reasons(run, crew, seed).Sentence(0, Fights.Lanes(run).WorkStart + docked.Start),
            Is.EqualTo("HF-1 · IDLE AT THE CRAFT · IT RETREATED, AND ITS PROGRAM IS OFF"));
    }

    /// <summary>The fight the player most wants explained: every shot of it that did less than half says what took the rest.</summary>
    [Test]
    public void ALostFight_SaysWhetherRangeOrTurningTookAWeakShot()
    {
        var (run, crew, seed) = Fights.Trips.FirstOrDefault(t => t.Run.Lost);
        Assert.That(run, Is.Not.Null, "fixture: no fight is lost");
        var (lanes, reasons) = (Fights.Lanes(run), Fights.Reasons(run, crew, seed));
        var weak = run.Shots.Where(s => s.ByDrone && s.Damage * 2 < run.Swarm!.Drone.Weapon.Damage).ToList();
        Assert.That(weak, Is.Not.Empty, "fixture: every shot did much");
        foreach (var shot in weak)
        {
            var said = reasons.Sentence(run.Bots.Count + shot.Shooter - 1, lanes.WorkStart + shot.At);
            Assert.That(said, Does.Contain("RANGE TOOK").Or.Contain("TURNING TOOK"));
        }
    }

    /// <summary>No sentence and no row of a fight calls anything in it a rock, and every one at every tick can be said.</summary>
    [Test]
    public void NothingSaidOfAFight_NamesARock()
    {
        foreach (var (run, crew, seed) in Fights.Trips)
        {
            var (lanes, reasons) = (Fights.Lanes(run), Fights.Reasons(run, crew, seed));
            for (var lane = 0; lane < lanes.All.Count; lane++)
            {
                for (var tick = lanes.WorkStart; tick < lanes.WorkEnd; tick++)
                {
                    Assert.That(reasons.Sentence(lane, tick), Is.Not.Empty.And.Not.Contain("ROCK").IgnoreCase);
                    Assert.That(reasons.Rows(lane, tick), Has.None.Contain("ROCK").IgnoreCase);
                }
            }
        }
    }

    [Test]
    public void TheWeighedDrones_AreRowsOfDrones()
    {
        foreach (var (run, crew, seed) in Fights.Trips)
        {
            var rows = Fights.Reasons(run, crew, seed).Listed(0, Fights.Lanes(run).WorkStart);

            Assert.That(rows.Skip(1).Select(r => r.What), Is.All.EqualTo(TargetNoun.Drone));
            Assert.That(rows.Skip(1).Select(r => r.Text.Split(' ')[0]), Is.All.EqualTo("DRONE"));
            Assert.That(rows, Has.Count.EqualTo(run.Drones.Count + 1));
        }
    }

    [Test]
    public void ATargetWithNoneLeft_IsToldAsThat()
    {
        Assert.That(ReasonWords.NoneLeft("Fight", TargetNoun.Drone), Is.EqualTo("FIGHT: there is no drone left"));
        Assert.That(ReasonWords.NoneLeft("Gather", TargetNoun.Scrap), Is.EqualTo("GATHER: there is no heap of scrap left"));
        Assert.That(ReasonWords.Refused("Fight", "where locks < 1", 3, TargetNoun.Drone), Is.EqualTo("FIGHT: where locks < 1 refused all 3 drones left"));
        Assert.That(ReasonWords.Filtered("Gather", 1, TargetNoun.Scrap), Is.EqualTo("GATHER: its filters refused the only heap of scrap left"));
        Assert.That(ReasonWords.More(2, TargetNoun.Drone), Is.EqualTo("+ 2 MORE DRONES"));
        Assert.That(ReasonWords.More(1, TargetNoun.Scrap), Is.EqualTo("+ 1 MORE HEAP OF SCRAP"));
    }
}
