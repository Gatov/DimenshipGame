using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Programs;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Trips;

/// <summary>
/// A crew working a field of rocks it shares and leaves half cut (seeded rock field spec, Decisions 3 to 8), on the
/// Rift's rules and the numbers of the Hauler's mining set: 1,600 kg carried, 200 kg cut a tick, 10 m a tick every tick, 4 ticks
/// of turning, and a hold of 8,000 kg. The pinned results are the plan's, from a model of the rules apart from this code.
/// </summary>
public class FieldRunTests
{
    private const long Hold = 8_000_000;
    private const long Carries = 1_600_000;
    private const long BotWidth = 16_000;
    private const ulong LastSeed = 200;

    private static readonly TargetKindId RockKind = new("rock");
    private static readonly ItemId SlowBot = new("slow_bot");

    private static readonly FieldRules Rift = FieldVessel.Field;

    internal static readonly ContentCatalog Catalog = new WorldBuilder()
        .Miner(FieldVessel.Miner, Carries, FieldVessel.CutsPerTick, FieldVessel.Acceleration, FieldVessel.TurnTicks)
        .Miner(SlowBot, Carries, FieldVessel.CutsPerTick, acceleration: 1_000, FieldVessel.TurnTicks)
        .Item(FieldVessel.MatterMix)
        .Catalog();

    internal static readonly RuleStep[] HomeAndExit = { new ReturnToCraft(), new ExitProgram() };

    private static readonly FacilityProgram Nearest = SpecPrograms.NearestRock;

    /// <summary>Nearest Rock, going home only when full: the improvement the design wants a player to find.</summary>
    private static readonly FacilityProgram Fill = Program(FillsFirst(100), Nearest.Rules[1]);

    /// <summary>Nearest Rock, taking a rock nobody has before a nearer one somebody has.</summary>
    private static readonly FacilityProgram Free = Program(
        Nearest.Rules[0], Find(new SortBy("locks", SortOrder.Low), new SortBy("distance", SortOrder.Low)));

    private static readonly FacilityProgram NoReturn = Program(Nearest.Rules[1]);

    /// <summary>Nearest Rock among rocks with 2,500 kg or more left: it leaves the rest of a rock behind once it is under that.</summary>
    private static readonly FacilityProgram OnlyBig = Program(
        Nearest.Rules[0], Find(new WhereNumber("load", Comparison.GreaterOrEqual, 2_500_000), new SortBy("distance", SortOrder.Low)));

    /// <summary>
    /// The trips of seeds 1 to 200 which the invariants are asked of: one bot and two on Nearest Rock, and two on Fill,
    /// whose bots go on to a second rock with cargo aboard.
    /// </summary>
    private static readonly Lazy<IReadOnlyList<(string Trip, FieldRun Run)>> Trips = new(() =>
        (from seed in Enumerable.Range(1, (int)LastSeed)
         let rocks = Rift.Grow((ulong)seed)
         from crew in new[] { ("one on Nearest", new[] { Nearest }), ("two on Nearest", new[] { Nearest, Nearest }), ("two on Fill", new[] { Fill, Fill }) }
         select ($"seed {seed}, {crew.Item1}", Run(rocks, crew.Item2))).ToList());

    /// <summary>Every program this fixture flies, the awkward ones included, for a test that asks something of them all.</summary>
    internal static IReadOnlyList<FacilityProgram> OwnPrograms =>
        new[] { Nearest, Fill, Free, NoReturn, OnlyBig }.Concat(AwkwardPrograms().Select(c => (FacilityProgram)c.Arguments[0]!)).ToList();

    internal static FacilityProgram Program(params ProgramRule[] rules) => Nearest with { Rules = rules };

    private static ProgramRule FillsFirst(int percent) =>
        new("Go home", new RuleStep[] { SpecPrograms.If(new CargoFillIs(Comparison.GreaterOrEqual, percent), HomeAndExit) });

    internal static ProgramRule Find(params TargetStage[] stages) => Find("Find", RockKind, stages);

    internal static ProgramRule Find(string name, TargetKindId kind, params TargetStage[] stages) =>
        new(name, new RuleStep[] { SpecPrograms.If(new FactHolds(Fact.HasNoTarget), new RuleStep[] { new SetTarget(kind, stages) }) });

    private static FieldRun Run(IReadOnlyList<FieldRock> rocks, params FacilityProgram[] programs) =>
        Run(rocks, Hold, programs.Select(p => new CrewMember(FieldVessel.MinerBuild, p)).ToArray());

    private static FieldRun Run(IReadOnlyList<FieldRock> rocks, long hold, params CrewMember[] crew) =>
        FieldRun.Of(Rift, rocks, FieldVessel.MatterMix, hold, crew, Catalog);

    private static IEnumerable<string> Texts(FieldRun run) => run.Report.Select(FieldVessel.Text);

    [Test]
    public void OneRockOfALoad_IsOneBotsTrip_AndTwoBotsSplitIt()
    {
        var rocks = new[] { FieldVessel.RockAt(100, 1_600) };

        var one = Run(rocks, Nearest);
        var two = Run(rocks, Nearest, Nearest);

        Assert.Multiple(() =>
        {
            Assert.That(one.WorkTicks, Is.EqualTo(30));
            Assert.That(one.Landed, Is.EqualTo(1_600_000));
            Assert.That(one.Hold, Is.EqualTo(1_600_000), "the most this field could land");
            Assert.That(one.Item, Is.EqualTo(FieldVessel.MatterMix));
            Assert.That(one.Report, Is.Empty);
            Assert.That(two.WorkTicks, Is.EqualTo(28));
            Assert.That(Texts(two), Is.EqualTo(new[] { "HM-K8 AND HM-B3 SPLIT ROCK 1: 1,000 AND 600 KG" }));
        });
    }

    [Test]
    public void ASmallRock_IsSplitUnequally()
    {
        var run = Run(new[] { FieldVessel.RockAt(100, 700) }, Nearest, Nearest);

        Assert.That(run.WorkTicks, Is.EqualTo(26));
        Assert.That(run.Landed, Is.EqualTo(700_000));
        Assert.That(Texts(run), Is.EqualTo(new[] { "HM-K8 AND HM-B3 SPLIT ROCK 1: 500 AND 200 KG" }));
    }

    /// <summary>
    /// At 100 m bot 2's flight is a tick longer than bot 1's, since the nearest place is taken; at 120 m the two last the
    /// same, so the shares are equal. Fields seldom make it so, and this is what keeps the word EACH read.
    /// </summary>
    [Test]
    public void TwoBotsThatArriveTogether_SplitItEqually()
    {
        var run = Run(new[] { FieldVessel.RockAt(120, 1_600) }, Nearest, Nearest);

        Assert.That(run.Bots.Select(legs => legs[0].End), Is.EqualTo(new[] { 11L, 11L }));
        Assert.That(Texts(run), Is.EqualTo(new[] { "HM-K8 AND HM-B3 SPLIT ROCK 1: 800 KG EACH" }));
    }

    /// <summary>
    /// Bot 2 begins its cut on the tick bot 1 takes the last of the rock. It cut nothing, so it split nothing: a share of
    /// 0 KG would tell the player two bots did a job that one did.
    /// </summary>
    [Test]
    public void ABotThatArrivesAsTheLastOfItGoes_FoundItGone()
    {
        var run = Run(new[] { FieldVessel.RockAt(100, 400) }, Nearest, Nearest);

        var cut = run.Bots[1].Single(l => l.Kind == LegKind.Cut);
        Assert.That((cut.Start, cut.End, cut.CargoBefore, cut.CargoAfter), Is.EqualTo((11L, 12L, 0L, 0L)));
        Assert.That(run.Report, Is.EqualTo(new[] { new RunNote(RunNoteKind.FoundGone, 2, 1, 1, 0, 0, At: cut.End) }));
        Assert.That(Texts(run), Is.EqualTo(new[] { "HM-B3 FOUND ROCK 1 GONE: HM-K8 HAD CUT IT" }));
        Assert.That(run.WorkTicks, Is.EqualTo(24));
    }

    /// <summary>Two bots that both leave full have split nothing worth a line: neither flew home with room to spare.</summary>
    [Test]
    public void ABigRock_IsWorkedInSeveralVisits_AndNoFullBotIsSaidToSplitIt()
    {
        var rocks = new[] { FieldVessel.RockAt(100, 4_800) };

        Assert.That(Run(rocks, Nearest).WorkTicks, Is.EqualTo(90));
        Assert.That(Run(rocks, Nearest, Nearest).WorkTicks, Is.EqualTo(59));
        Assert.That(Run(new[] { FieldVessel.RockAt(100, 3_200) }, Nearest, Nearest).Report, Is.Empty);
    }

    [Test]
    public void TwoSmallRocks_AreOneTrip_ForABotThatFillsUp()
    {
        var rocks = new[] { FieldVessel.RockAt(60, 800), FieldVessel.RockAt(100, 800) };

        Assert.That(Run(rocks, Nearest).WorkTicks, Is.EqualTo(48));
        Assert.That(Run(rocks, Fill).WorkTicks, Is.EqualTo(36));
    }

    [Test]
    public void TwoBotsSplittingARock_AreBothNamed_AndSoAreThree() => Assert.Multiple(() =>
    {
        Assert.That(Split((1, 982_000), (2, 800_000)), Is.EqualTo("HM-K8 AND HM-B3 SPLIT ROCK 3: 982 AND 800 KG"));
        Assert.That(Split((1, 350_000), (2, 350_000), (3, 350_000)), Is.EqualTo("HM-K8, HM-B3 AND HM-Q2 SPLIT ROCK 3: 350 KG EACH"));
        Assert.That(Split((1, 350_000), (2, 1_410_500), (3, 90_000)), Is.EqualTo("HM-K8, HM-B3 AND HM-Q2 SPLIT ROCK 3: 350, 1,410.5 AND 90 KG"));

        static string Split(params (int Bay, long Amount)[] shares) => FieldVessel.Text(
            new RunNote(RunNoteKind.Split, 1, 3, 0, 0, 0, Shares: shares.Select(s => new BotShare(s.Bay, s.Amount)).ToList()));
    });

    [Test]
    public void SeedSeven_IsWorkedIn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Work(7, Nearest), Is.EqualTo(211));
            Assert.That(Work(7, Nearest, Nearest), Is.EqualTo(116));
            Assert.That(Work(7, Fill), Is.EqualTo(172));
            Assert.That(Work(7, Fill, Fill), Is.EqualTo(115));
            Assert.That(Work(7, Free, Free), Is.EqualTo(112));
            Assert.That(Work(1, Nearest), Is.EqualTo(215));
            Assert.That(Work(1, Nearest, Nearest), Is.EqualTo(131));
            Assert.That(Work(1, Fill), Is.EqualTo(184));
            Assert.That(Work(1, Fill, Fill), Is.EqualTo(115));
            Assert.That(Work(1, Free, Free), Is.EqualTo(108));
        });

        static long Work(ulong seed, params FacilityProgram[] programs) => Run(Rift.Grow(seed), programs).WorkTicks;
    }

    [Test]
    public void EveryField_FillsTheHold_BeforeTheLimit()
    {
        foreach (var (trip, run) in Trips.Value)
        {
            Assert.That(run.Landed, Is.EqualTo(Hold), trip);
            Assert.That(run.WorkTicks, Is.LessThan(Rift.WorkLimit), trip);
            Assert.That(run.Report[^1].Kind, Is.EqualTo(RunNoteKind.HoldFull), trip);
        }
    }

    /// <summary>
    /// Every sum here is read off the legs. What ties those to the kernel's own books, kept a tick at a time, is
    /// <see cref="ABotsLegs_FollowOneAnother_AndACutIsAtTheFullRate"/>, <see cref="EveryField_FillsTheHold_BeforeTheLimit"/>
    /// and the pinned trips, whose <c>Landed</c> and length are the books' and not the legs'.
    /// </summary>
    [Test]
    public void NoBotTakesMoreThanItMay_AndNothingIsLost()
    {
        foreach (var (trip, run) in Trips.Value)
        {
            var bots = Enumerable.Range(0, run.Bots.Count).ToList();
            var total = run.Rocks.Sum(r => r.Load);
            var before = bots.Select(_ => 0L).ToList();
            for (var tick = 0L; tick <= run.WorkTicks; tick++)
            {
                var now = tick * 1000;
                var carried = bots.Select(b => run.Carried(b, now)).ToList();
                var left = Enumerable.Range(1, run.Rocks.Count).Select(k => run.Left(k, now)).ToList();
                var landed = run.LandedAt(now);
                if (carried.Any(c => c is < 0 or > Carries) || left.Any(l => l < 0) || landed + carried.Sum() > Hold
                    || total - left.Sum() != landed + carried.Sum()
                    || carried.Zip(before).Any(c => c.First - c.Second > FieldVessel.CutsPerTick))
                {
                    Assert.Fail($"{trip}, tick {tick}: carried {string.Join(" and ", carried)}, landed {landed}, rocks lost {total - left.Sum()}");
                }

                before = carried;
            }

            Assert.That(run.LandedAt(run.WorkTicks * 1000), Is.EqualTo(run.Landed), trip);
        }
    }

    /// <summary>
    /// What lets a run answer for any moment from its legs alone: they tile the work, each begins where and with what the
    /// last one ended, and a cut took its full rate on every tick but its last.
    /// </summary>
    [Test]
    public void ABotsLegs_FollowOneAnother_AndACutIsAtTheFullRate()
    {
        foreach (var (trip, run) in Trips.Value)
        {
            foreach (var (legs, bay) in run.Bots.Zip(run.Bays))
            {
                var tick = 0L;
                var at = new FieldPoint(0, BotWidth * (bay - 1));
                var cargo = 0L;
                foreach (var leg in legs)
                {
                    Assert.That((leg.Start, leg.From, leg.CargoBefore), Is.EqualTo((tick, at, cargo)), $"{trip}, bay {bay}: {leg}");
                    Assert.That(leg.End, Is.GreaterThan(leg.Start), $"{trip}, bay {bay}: {leg}");
                    (tick, at, cargo) = (leg.End, leg.To, leg.CargoAfter);
                    if (leg.Kind == LegKind.Cut)
                    {
                        var (ticks, taken) = (leg.End - leg.Start, leg.CargoAfter - leg.CargoBefore);
                        Assert.That(taken, Is.InRange((ticks - 1) * FieldVessel.CutsPerTick, ticks * FieldVessel.CutsPerTick), $"{trip}, bay {bay}: {leg}");
                        Assert.That(at.DistanceTo(run.Rocks[leg.Rock - 1].At), Is.InRange(Rift.Stand - 2, Rift.Stand), $"{trip}, bay {bay}: {leg}");
                    }
                }

                Assert.That((tick, cargo), Is.EqualTo((run.WorkTicks, 0L)), $"{trip}, bay {bay}");
            }
        }
    }

    [Test]
    public void TwoBots_AreNeverPlacedCloserThanABot()
    {
        var stood = 0;
        foreach (var (trip, run) in Trips.Value.Where(t => t.Run.Bots.Count == 2))
        {
            for (var tick = 0L; tick < run.WorkTicks; tick++)
            {
                var now = tick * 1000;
                if (run.LegAt(0, now).Kind == LegKind.Fly || run.LegAt(1, now).Kind == LegKind.Fly)
                {
                    continue;
                }

                stood++;
                var apart = run.Place(0, now).DistanceTo(run.Place(1, now));
                if (apart < BotWidth)
                {
                    Assert.Fail($"{trip}, tick {tick}: the bots stand {apart} mm apart");
                }
            }
        }

        Assert.That(stood, Is.GreaterThan(1000), "ticks on which both bots stood still");
    }

    /// <summary>Two rocks as near as a field puts them: the place between them is too near the other, until that one is gone.</summary>
    [Test]
    public void ABotKeepsClear_OfARockStillThere()
    {
        var rocks = new[] { FieldVessel.RockAt(60, 1_600), FieldVessel.RockAt(94, 1_600) };

        var beside = Run(rocks, Program(Nearest.Rules[0], Find(new SortBy("distance", SortOrder.High))));
        var after = Run(rocks, Nearest);

        Assert.That(beside.Bots[0][0].To, Is.EqualTo(new FieldPoint(79_858, 14_142)), "of two places as near, the lower number");
        Assert.That(after.Bots[0].First(l => l.Rock == 2).To, Is.EqualTo(new FieldPoint(74_000, 0)));
    }

    /// <summary>A crew too many to stand a bot's width apart still has a place each, and works.</summary>
    [Test]
    public void EightBotsAtOneRock_HaveAPlaceEach()
    {
        var run = Run(new[] { FieldVessel.RockAt(100, 4_800) }, Enumerable.Repeat(Nearest, FieldRules.PlacesAtARock).ToArray());

        Assert.That(run.Bots.Select(legs => legs[0].To).Distinct().Count(), Is.EqualTo(FieldRules.PlacesAtARock));
        Assert.That(run.Landed, Is.EqualTo(4_800_000));
    }

    /// <summary>
    /// The two lines the shared rock brought, worked out again from the legs: every rock that ran out under two bots that
    /// had each cut some of it, one of them not full; and every bot that came to a rock gone, or going as it began on it.
    /// Each is said once and nothing else is said, so no share is 0.
    /// </summary>
    [Test]
    public void TheReport_NamesEverySplit_AndEveryRockFoundGone()
    {
        var (splits, gone) = (0, 0);
        foreach (var (trip, run) in Trips.Value)
        {
            var legs = run.Bots.SelectMany((bot, i) => bot.Select(leg => (Bay: run.Bays[i], Leg: leg))).ToList();
            var expected = new List<RunNote>();
            for (var rock = 1; rock <= run.Rocks.Count; rock++)
            {
                var cuts = legs.Where(l => l.Leg.Kind == LegKind.Cut && l.Leg.Rock == rock).ToList();
                if (cuts.Count == 0 || run.Left(rock, run.WorkTicks * 1000) > 0)
                {
                    continue;
                }

                var ranOut = cuts.Max(c => c.Leg.End);
                var last = cuts.Where(c => c.Leg.End == ranOut && c.Leg.CargoAfter > c.Leg.CargoBefore).OrderBy(c => c.Bay).ToList();
                if (last.Count > 1 && last.Any(c => c.Leg.CargoAfter < Carries))
                {
                    splits++;
                    expected.Add(new RunNote(RunNoteKind.Split, last[0].Bay, rock, 0, 0, 0,
                        Shares: last.Select(c => new BotShare(c.Bay, c.Leg.CargoAfter - c.Leg.CargoBefore)).ToList(), At: ranOut));
                }

                foreach (var late in legs.Where(l => l.Leg.Rock == rock
                    && (l.Leg.Kind == LegKind.Fly ? l.Leg.End >= ranOut : l.Leg.Kind == LegKind.Cut && l.Leg.CargoAfter == l.Leg.CargoBefore)))
                {
                    gone++;
                    expected.Add(new RunNote(RunNoteKind.FoundGone, late.Bay, rock, last[^1].Bay, 0, 0, At: late.Leg.End));
                }
            }

            Assert.That(run.Report.Where(n => n.Kind is RunNoteKind.Split or RunNoteKind.FoundGone), Is.EquivalentTo(expected), trip);
            Assert.That(run.Report.SelectMany(n => n.Shares ?? Array.Empty<BotShare>()).Select(s => s.Amount), Has.All.GreaterThan(0), trip);
        }

        Assert.That((splits > 0, gone > 0), Is.EqualTo((true, true)), $"{splits} splits and {gone} rocks found gone over these trips");
    }

    [Test]
    public void AProgramThatSkipsSmallRocks_NeverTargetsOne_WhileABiggerIsLeft()
    {
        const long small = 1_000_000;
        var skip = Program(
            FillsFirst(100),
            Find("Find a big one", RockKind, new WhereNumber("load", Comparison.GreaterOrEqual, small), new SortBy("distance", SortOrder.Low)),
            Find("Or any", RockKind, new SortBy("distance", SortOrder.Low)));

        Assert.That(FlightsToSmall(skip), Is.Empty);
        Assert.That(FlightsToSmall(Fill), Is.Not.Empty, "the same program without the filter does fly to one");
        Assert.That(Run(new[] { FieldVessel.RockAt(60, 600), FieldVessel.RockAt(120, 1_600) }, skip).Bots[0].Where(l => l.Kind == LegKind.Cut).Select(l => l.Rock),
            Is.EqualTo(new[] { 2, 1 }), "the small rock is nearer, and is still worked once no bigger is left");

        static List<string> FlightsToSmall(FacilityProgram program) =>
            (from seed in Enumerable.Range(1, 40)
             let run = Run(Rift.Grow((ulong)seed), program, program)
             from leg in run.Bots.SelectMany(legs => legs)
             where leg.Kind == LegKind.Fly && leg.Rock != 0 && run.Left(leg.Rock, leg.Start * 1000) < small
                && Enumerable.Range(1, run.Rocks.Count).Any(k => run.Left(k, leg.Start * 1000) >= small)
             select $"seed {seed}: {leg}").ToList();
    }

    /// <summary>
    /// What a program is worth is mostly time, since every field can fill the hold and a program that takes any rock does.
    /// The amount is the program's too: seed 7 has three rocks of 2,500 kg or more, one load brings each under that, and a
    /// program that takes no other goes home with three loads from a field that Nearest Rock fills the hold from.
    /// </summary>
    [Test]
    public void TwoPrograms_LandDifferentAmounts_FromTheSameField()
    {
        var rocks = Rift.Grow(7);

        var any = Run(rocks, Nearest);
        var onlyBig = Run(rocks, OnlyBig);

        Assert.Multiple(() =>
        {
            Assert.That(onlyBig.Rocks, Is.EqualTo(any.Rocks), "one field");
            Assert.That(any.Landed, Is.EqualTo(Hold));
            Assert.That(onlyBig.Landed, Is.EqualTo(3 * Carries));
            Assert.That(Texts(any), Does.Contain("THE HOLD IS FULL"));
            Assert.That(Texts(onlyBig).Single(), Does.StartWith("3,200 KG SHORT"));
        });
    }

    private static IEnumerable<TestCaseData> AwkwardPrograms()
    {
        yield return new TestCaseData(NoReturn).SetArgDisplayNames("no return rule");
        yield return new TestCaseData(Program(Nearest.Rules[0])).SetArgDisplayNames("no target rule");
        yield return new TestCaseData(Program(Nearest.Rules[0], Find(new WhereNumber("load", Comparison.GreaterThan, 9_000_000))))
            .SetArgDisplayNames("a target no rock matches");
        yield return new TestCaseData(Program(
                new ProgramRule("Go home", new RuleStep[] { SpecPrograms.If(new CargoFillIs(Comparison.GreaterThan, 100), HomeAndExit) }),
                Nearest.Rules[1]))
            .SetArgDisplayNames("home at more than it holds");
        yield return new TestCaseData(Program()).SetArgDisplayNames("no rules");
        yield return new TestCaseData(Program(Find(new SortBy("distance", SortOrder.High)),
                new ProgramRule("Go home", new RuleStep[] { SpecPrograms.If(new FactHolds(Fact.AtCraft), Array.Empty<RuleStep>(), HomeAndExit) })))
            .SetArgDisplayNames("out and home for ever, cutting nothing");
    }

    [TestCaseSource(nameof(AwkwardPrograms))]
    public void ATripAlwaysEnds(FacilityProgram program)
    {
        for (ulong seed = 1; seed <= 20; seed++)
        {
            foreach (var bots in new[] { 1, 2 })
            {
                var trip = $"seed {seed}, {bots} bots";
                var run = Run(Rift.Grow(seed), Enumerable.Repeat(program, bots).ToArray());
                var end = run.WorkTicks * 1000;
                var lost = run.Rocks.Sum(r => r.Load) - Enumerable.Range(1, run.Rocks.Count).Sum(k => run.Left(k, end));

                Assert.That(run.WorkTicks, Is.LessThanOrEqualTo(Rift.WorkLimit + 40), trip);
                Assert.That(run.Landed, Is.EqualTo(lost), trip);
                Assert.That(Enumerable.Range(0, bots).Sum(b => run.Carried(b, end)), Is.Zero, trip);
            }
        }
    }

    /// <summary>
    /// The limit ends a cut under way, and what the bot has comes home. On a rock of no end to a bot that carries more
    /// than it can cut by then, nothing else would end it.
    /// </summary>
    [Test]
    public void ACutUnderWayAtTheLimit_EndsThere_AndItsCargoLands()
    {
        var early = Rift with { WorkLimit = 13 };

        var run = FieldRun.Of(early, new[] { FieldVessel.RockAt(100, 4_800) }, FieldVessel.MatterMix, Hold, new[] { new CrewMember(FieldVessel.MinerBuild, Nearest) }, Catalog);

        Assert.That(run.Bots[0][1], Is.EqualTo(
            new BotLeg(LegKind.Cut, 10, 13, 1, new FieldPoint(80_000, 0), new FieldPoint(80_000, 0), 0, 600_000)));
        Assert.That((run.WorkTicks, run.Landed), Is.EqualTo((25L, 600_000L)));
        Assert.That(Texts(run), Is.EqualTo(new[] { "RECALLED AT THE WORK LIMIT", "4,200 KG SHORT" }));
    }

    [Test]
    public void ABotWhoseRockIsGone_ArrivesFirst_AndChoosesThere()
    {
        var run = Run(new[] { FieldVessel.RockAt(60, 400), FieldVessel.RockAt(120, 1_600) }, Hold, new CrewMember(FieldVessel.MinerBuild, Nearest), new CrewMember(WorldBuilder.MinerBuild(SlowBot), Nearest));

        var gone = run.Bots[0].First(l => l.Kind == LegKind.Cut).End;
        var (there, on) = (run.Bots[1][0], run.Bots[1][1]);
        Assert.Multiple(() =>
        {
            Assert.That((there.Kind, there.Rock), Is.EqualTo((LegKind.Fly, 1)));
            Assert.That(there.End, Is.GreaterThan(gone), "it is still flying when the rock runs out");
            Assert.That(there.End, Is.EqualTo(Flight.Ticks(there.From.DistanceTo(there.To), 1_000, 4)), "and flies on to the end");
            Assert.That((on.Kind, on.Rock, on.Start, on.From), Is.EqualTo((LegKind.Fly, 2, there.End, there.To)), "and chooses from there");
            Assert.That(run.Report[0], Is.EqualTo(new RunNote(RunNoteKind.FoundGone, 2, 1, 1, 0, 0, At: there.End)));
            Assert.That(Texts(run).First(), Is.EqualTo("HM-B3 FOUND ROCK 1 GONE: HM-K8 HAD CUT IT"));
        });
    }

    [Test]
    public void ABotRecalledInFlight_FinishesIt_ThenComesHome()
    {
        var run = Run(new[] { FieldVessel.RockAt(60, 1_600) }, 400_000, new CrewMember(FieldVessel.MinerBuild, Nearest), new CrewMember(WorldBuilder.MinerBuild(SlowBot), Nearest));

        var spoken = run.Bots[0].First(l => l.Kind == LegKind.Cut).End;
        var legs = run.Bots[1];
        Assert.Multiple(() =>
        {
            Assert.That(legs.Select(l => (l.Kind, l.Rock)), Is.EqualTo(new[] { (LegKind.Fly, 1), (LegKind.Fly, 0) }));
            Assert.That(legs[0].End, Is.GreaterThan(spoken), "the hold is spoken for while it flies");
            Assert.That((legs[1].Start, legs[1].From), Is.EqualTo((legs[0].End, legs[0].To)));
            Assert.That(legs[1].To, Is.EqualTo(new FieldPoint(0, BotWidth)), "its own dock");
            Assert.That(run.WorkTicks, Is.EqualTo(legs[1].End));
            Assert.That((run.Landed, run.Hold), Is.EqualTo((400_000L, 400_000L)));
            Assert.That(Texts(run), Is.EqualTo(new[] { "THE HOLD IS FULL" }), "its rock is still there, so it found nothing gone");
        });
    }

    [Test]
    public void ALoadedBotOnItsWayToAnotherRock_HeldNothing()
    {
        var rocks = new[] { FieldVessel.RockAt(60, 800), FieldVessel.RockAt(100, 800) };

        var run = Run(rocks, Fill);

        Assert.That(run.Bots[0].Any(l => l.Kind == LegKind.Fly && l.Rock == 2 && l.CargoBefore == 800_000), Is.True);
        Assert.That(run.Report, Is.Empty);
    }

    /// <summary>
    /// Full at rock 1 on tick 16, the bot flies on to rock 2 and stands there with no room and no way home until the
    /// limit. The flight is not cargo held: only the standing is.
    /// </summary>
    [Test]
    public void ABotWithNoWayHome_HeldItsCargo_OnlyWhileItStood()
    {
        var run = Run(new[] { FieldVessel.RockAt(60, 1_600), FieldVessel.RockAt(100, 1_600) }, NoReturn);

        var stood = run.Bots[0].Single(l => l.Kind == LegKind.Hover);
        Assert.That((stood.Start, stood.End, stood.Rock, stood.CargoBefore), Is.EqualTo((24L, 600L, 2, Carries)));
        Assert.That(Texts(run), Is.EqualTo(new[]
        {
            "HM-K8 HELD CARGO 576 S: NO RULE RETURNS IT", "RECALLED AT THE WORK LIMIT", "1,600 KG SHORT",
        }));
    }

    [Test]
    public void ABotThatNeverLeft_SaysWhatKeptIt() => Assert.Multiple(() =>
    {
        var rocks = Rift.Grow(7);
        Assert.That(Texts(Run(rocks, Program(Nearest.Rules[0])))
            .First(), Is.EqualTo("HM-K8 NEVER LEFT: NO RULE GAVE IT A TARGET"));
        Assert.That(Texts(Run(rocks, Program(Find("Find", new TargetKindId("gas")))))
            .First(), Is.EqualTo("HM-K8 NEVER LEFT: NO ROCK MATCHED ITS TARGET"));
        Assert.That(Texts(Run(rocks, Program(new ProgramRule("Stay", new RuleStep[] { new ReturnToCraft() }))))
            .First(), Is.EqualTo("HM-K8 NEVER LEFT: RETURN TO CRAFT KEPT IT AT THE CRAFT"));
    });

    /// <summary>
    /// A bot that takes only free rocks has none while the other two are at both. It waits until bot 2, full on tick 18,
    /// goes home and lets rock 2 go; rock 1 ran out on tick 10.
    /// </summary>
    [Test]
    public void ABotWithNoRockToAnswerItsTarget_SaysSo()
    {
        var unlocked = Program(Nearest.Rules[0], Find(new WhereNumber("locks", Comparison.LessThan, 1), new SortBy("distance", SortOrder.Low)));

        var run = Run(new[] { FieldVessel.RockAt(60, 400), FieldVessel.RockAt(100, 4_800) }, unlocked, unlocked, unlocked);

        Assert.That(run.Report.First(n => n.Bay == 3).Kind, Is.EqualTo(RunNoteKind.NoRockMatched));
        Assert.That(Texts(run).First(t => t.StartsWith("HM-Q2", StringComparison.Ordinal)),
            Is.EqualTo("HM-Q2 WAITED 18 S AT THE CRAFT: NO ROCK MATCHED ITS TARGET"));
    }

    /// <summary>
    /// The tick on which a trip is found to have ended is not a tick of it. The bot comes home, unloads and finds no rock
    /// of 2,500 kg left on that very tick, and so waited nowhere: <c>BOT 1 WAITED 1 S AT THE CRAFT</c> would send the player
    /// looking for a wait nobody saw.
    /// </summary>
    [Test]
    public void TheTickThatEndsATrip_IsNoWait()
    {
        var run = Run(Rift.Grow(7), OnlyBig);

        Assert.That(run.Report.Select(n => n.Kind), Is.EqualTo(new[] { RunNoteKind.Short }));
        Assert.That(run.Bots[0][^1].Kind, Is.EqualTo(LegKind.Unload));
        Assert.That(run.Bots[0][^1].End, Is.EqualTo(run.WorkTicks), "the trip ends as the last load lands");
    }

    /// <summary>
    /// Nobody aboard, nobody to report on: a short-hold line would blame a program nobody flew. The site's own hold is
    /// still the hold, which a reading of the trip's progress measures against.
    /// </summary>
    [Test]
    public void ACrewOfNobody_WorksNoTime_AndReportsNothing()
    {
        var run = Run(Rift.Grow(7));

        Assert.That((run.WorkTicks, run.Landed, run.Hold), Is.EqualTo((0L, 0L, Hold)));
        Assert.That(run.Report, Is.Empty);
        Assert.That(run.Bots, Is.Empty);
        Assert.That(run.Left(1, 0), Is.EqualTo(run.Rocks[0].Load));
    }

    /// <summary>
    /// The percent rounds down, so a bot a kilogram short of full is not full and goes on to the next rock, and one
    /// holding exactly half answers that it is half full.
    /// </summary>
    [Test]
    public void ABotIsFull_AtItsCapacityAndNotAKilogramUnder()
    {
        Assert.Multiple(() =>
        {
            Assert.That(NextAfterFirstCut(1_599, 100), Is.EqualTo(2), "at 1,599 kg");
            Assert.That(NextAfterFirstCut(1_600, 100), Is.EqualTo(0), "at 1,600 kg");
            Assert.That(NextAfterFirstCut(800, 50), Is.EqualTo(0), "at 800 kg, asked for half");
            Assert.That(NextAfterFirstCut(799, 50), Is.EqualTo(2), "at 799 kg, asked for half");
        });

        static int NextAfterFirstCut(long kilograms, int percent)
        {
            var run = Run(new[] { FieldVessel.RockAt(60, kilograms), FieldVessel.RockAt(100, 1_600) }, Program(FillsFirst(percent), Nearest.Rules[1]));
            return run.Bots[0][2].Rock;
        }
    }

    [Test]
    public void TheAnswersAtAMoment_AreTheLegs()
    {
        var run = Run(Rift.Grow(7), Nearest, Nearest);
        for (var bot = 0; bot < 2; bot++)
        {
            foreach (var leg in run.Bots[bot])
            {
                Assert.That(run.LegAt(bot, leg.Start * 1000), Is.EqualTo(leg));
                Assert.That(run.LegAt(bot, leg.End * 1000 - 1), Is.EqualTo(leg));
                Assert.That((run.Place(bot, leg.Start * 1000), run.Place(bot, leg.End * 1000)), Is.EqualTo((leg.From, leg.To)), $"{leg}");
                Assert.That((run.Carried(bot, leg.Start * 1000), run.Carried(bot, leg.End * 1000)), Is.EqualTo((leg.CargoBefore, leg.CargoAfter)), $"{leg}");
            }
        }
    }

    [Test]
    public void BetweenTicks_ACutGrowsEvenly_AndAMomentOutsideTheRunIsItsEnd()
    {
        // Out in 10 ticks, 700 kg cut in 4 of which the last takes 100, home in 10, unloaded in 2.
        var run = Run(new[] { FieldVessel.RockAt(100, 700) }, Nearest);

        Assert.Multiple(() =>
        {
            Assert.That(run.WorkTicks, Is.EqualTo(26));
            Assert.That(run.Carried(0, 11_250), Is.EqualTo(250_000));
            Assert.That(run.Left(1, 11_250), Is.EqualTo(450_000));
            Assert.That(run.Carried(0, 13_500), Is.EqualTo(650_000), "half of the last tick's 100 kg");
            Assert.That(run.Place(0, 5_000).X, Is.EqualTo(40_000).Within(20), "halfway, give or take the turns' rounding");
            Assert.That((run.Carried(0, 25_000), run.LandedAt(25_000)), Is.EqualTo((700_000L, 0L)), "an unload lands at its end");
            Assert.That((run.Carried(0, 25_500), run.LandedAt(25_500)), Is.EqualTo((350_000L, 350_000L)));
            Assert.That((run.LandedAt(99_000), run.Carried(0, 99_000), run.Left(1, 99_000)), Is.EqualTo((700_000L, 0L, 0L)));
            Assert.That((run.LandedAt(-5), run.Left(1, -5), run.Place(0, -5)), Is.EqualTo((0L, 700_000L, new FieldPoint(0, 0))));
        });
    }

    /// <summary>
    /// The tick a rock is gone at is the first with nothing left of it, whoever cut it and in however many visits, and a rock
    /// a full bot left something of has none.
    /// </summary>
    [Test]
    public void ARockIsGone_AtTheTickTheLastOfItIsCut()
    {
        foreach (var (trip, run) in Trips.Value)
        {
            for (var rock = 1; rock <= run.Rocks.Count; rock++)
            {
                if (run.GoneAt(rock) is { } tick)
                {
                    Assert.That(run.Left(rock, tick * 1000), Is.Zero, $"{trip}, rock {rock}");
                    Assert.That(run.Left(rock, (tick * 1000) - 1), Is.Positive, $"{trip}, rock {rock}");
                }
                else
                {
                    Assert.That(run.Left(rock, run.WorkTicks * 1000), Is.Positive, $"{trip}, rock {rock}");
                }
            }
        }

        Assert.That(Trips.Value.Count(t => Enumerable.Range(1, t.Run.Rocks.Count).Any(k => t.Run.GoneAt(k) is null)), Is.Positive, "fixture: some rock is left");
    }

    /// <summary>A cargo bar is what a bot carries over what it can, so the most any bot is ever seen with is a full bar and never more.</summary>
    [Test]
    public void ABotsCargo_IsMeasuredAgainstWhatItCarries()
    {
        var fullest = (from trip in Trips.Value
                       from bot in Enumerable.Range(0, trip.Run.Bots.Count)
                       from leg in trip.Run.Bots[bot]
                       select leg.CargoAfter - trip.Run.Carries(bot)).Max();

        Assert.That(fullest, Is.Zero);
    }

    /// <summary>A craft whose bay 1 is empty sends its bot from bay 2, which docks there and is called bay 2.</summary>
    [Test]
    public void ABotAloneInBayTwo_FliesFromItsOwnDock()
    {
        var run = Run(Rift.Grow(7), Hold, new CrewMember(FieldVessel.MinerBuild, Program(Nearest.Rules[0]), Bay: 2));

        Assert.That(run.Bays, Is.EqualTo(new[] { 2 }));
        Assert.That(run.Report[0].Bay, Is.EqualTo(2));
        Assert.That(run.WorkTicks, Is.Zero);
        Assert.That((run.LegAt(0, 0).Kind, run.Place(0, 0)), Is.EqualTo((LegKind.Docked, new FieldPoint(0, BotWidth))), "it has no legs, and is still somewhere");
    }

    [Test]
    public void TheSameTrip_IsAnEqualRun_AndAnotherIsNot()
    {
        var run = Run(Rift.Grow(7), Nearest, Nearest);

        Assert.That(Run(Rift.Grow(7), Nearest, Nearest), Is.EqualTo(run));
        Assert.That(Run(Rift.Grow(7), Nearest, Nearest).GetHashCode(), Is.EqualTo(run.GetHashCode()));
        Assert.That(Run(Rift.Grow(7), Free, Free), Is.Not.EqualTo(run));
        Assert.That(Run(Rift.Grow(8), Nearest, Nearest), Is.Not.EqualTo(run));
    }

    /// <summary>What no launch could have sent. A bot that is only fitted wrong is not here: it stays aboard (<see cref="FieldCrewTests"/>).</summary>
    [Test]
    public void ACrewNoLaunchCouldSend_IsRefused() => Assert.Multiple(() =>
    {
        var rocks = Rift.Grow(7);
        Assert.That(() => Run(rocks, Hold, new CrewMember(new BotBuild(FieldVessel.MatterMix, Array.Empty<SocketFitting>()), Nearest)), Throws.ArgumentException, "an item that is no frame");
        var blunt = new FittingId("blunt");
        var parts = FieldVessel.Builder().Fitting(WorldBuilder.Tool(blunt, FieldVessel.Mining, cutsPerTick: 0)).Catalog();
        Assert.That(
            () => FieldRun.Of(Rift, rocks, FieldVessel.MatterMix, Hold, new[] { new CrewMember(FieldVessel.MinerBuild.With("tool", blunt), Nearest) }, parts),
            Throws.ArgumentException, "a tool that cuts nothing, which the loader refuses");
        Assert.That(() => Run(rocks, Hold, new CrewMember(FieldVessel.MinerBuild, Nearest, 2), new CrewMember(FieldVessel.MinerBuild, Nearest, 1)), Throws.ArgumentException, "bays out of order");
        Assert.That(() => Run(rocks, Enumerable.Repeat(Nearest, 9).ToArray()), Throws.ArgumentException, "more bots than places at a rock");
    });

    /// <summary>A bot is credited with its own unloads, and nothing landed is credited to nobody or twice.</summary>
    [Test]
    public void WhatEachBotLanded_AddsUpToTheTrips()
    {
        var split = Run(new[] { FieldVessel.RockAt(100, 700) }, Nearest, Nearest);
        Assert.That((split.LandedBy(0), split.LandedBy(1)), Is.EqualTo((500_000L, 200_000L)));

        Assert.Multiple(() =>
        {
            foreach (var (trip, run) in Trips.Value)
            {
                Assert.That(Enumerable.Range(0, run.Bots.Count).Sum(run.LandedBy), Is.EqualTo(run.Landed), trip);
            }
        });
    }

    /// <summary>Skips a rock another bot has, so the third of three bots over two rocks waits at the craft.</summary>
    private static readonly FacilityProgram SpreadOut = Program(FieldVessel.SpreadOut.ToArray());

    /// <summary>Goes only where another bot already is, so it waits among the rocks while the other is away.</summary>
    private static readonly FacilityProgram Follow = Program(
        Nearest.Rules[0], Find(new WhereNumber("locks", Comparison.GreaterThan, 0), new SortBy("distance", SortOrder.Low)));

    private static readonly RunNoteKind[] AboutAMoment =
        { RunNoteKind.Split, RunNoteKind.FoundGone, RunNoteKind.NoRockMatched, RunNoteKind.HeldCargo };

    private static bool Stands(BotLeg leg) => leg.Kind is LegKind.Docked or LegKind.Hover;

    /// <summary>
    /// A line about a moment says which (trip simulation spec, Decision 14), in ticks of the work, read here off the legs:
    /// a rock found gone as the flight to it ends or as the cut that took nothing ends, a split as the last cut of its
    /// rock ends, a wait and held cargo as the bot first stands.
    /// </summary>
    [Test]
    public void ANoteAboutAMoment_CarriesItsTick()
    {
        var late = Run(new[] { FieldVessel.RockAt(60, 400), FieldVessel.RockAt(120, 1_600) }, Hold, new CrewMember(FieldVessel.MinerBuild, Nearest), new CrewMember(WorldBuilder.MinerBuild(SlowBot), Nearest));
        var asItWent = Run(new[] { FieldVessel.RockAt(100, 400) }, Nearest, Nearest);
        var split = Run(new[] { FieldVessel.RockAt(100, 1_600) }, Nearest, Nearest);
        var among = Run(new[] { FieldVessel.RockAt(60, 400), FieldVessel.RockAt(120, 4_800) }, Nearest, Follow);
        var atCraft = Run(new[] { FieldVessel.RockAt(60, 4_800), FieldVessel.RockAt(100, 4_800) }, SpreadOut, SpreadOut, SpreadOut);
        var held = Run(Rift.Grow(7), NoReturn);

        var hover = among.Bots[1].Single(l => l.Kind == LegKind.Hover);
        var wait = among.Report.Single(n => n.Kind == RunNoteKind.NoRockMatched && n.Rock == hover.Rock);
        var home = atCraft.Report.First(n => n.Kind == RunNoteKind.NoRockMatched);
        var stood = held.Bots[0].First(l => Stands(l) && l.CargoBefore > 0);
        Assert.Multiple(() =>
        {
            Assert.That(late.Report[0].At, Is.EqualTo(late.Bots[1][0].End), "found gone, as the flight that reached the rock ends");
            Assert.That(asItWent.Report.Single().At, Is.EqualTo(asItWent.Bots[1].Single(l => l.Kind == LegKind.Cut).End), "found gone, as the cut that took nothing ends");
            Assert.That(split.Report.Single().At, Is.EqualTo(split.Bots.SelectMany(legs => legs).Where(l => l.Kind == LegKind.Cut).Max(l => l.End)), "a split, as its last cut ends");
            Assert.That((wait.At, wait.Ticks), Is.EqualTo(((long?)hover.Start, hover.End - hover.Start)), "a wait among the rocks, from its first tick");
            Assert.That((home.Bay, home.Rock, home.At), Is.EqualTo((3, 0, (long?)0L)), "a wait at the craft");
            Assert.That(held.Report.Single(n => n.Kind == RunNoteKind.HeldCargo).At, Is.EqualTo(stood.Start), "held cargo, from the first tick it stood loaded");
        });
    }

    [Test]
    public void ANoteAboutTheWholeTrip_CarriesNone()
    {
        var none = new SetTarget(RockKind, new TargetStage[] { new WhereNumber("load", Comparison.GreaterThan, 9_000_000) });
        var keptHome = Program(
            new ProgramRule("Go home", new RuleStep[] { SpecPrograms.If(new FactHolds(Fact.HasNoTarget), HomeAndExit) }), Nearest.Rules[1]);
        var rocks = Rift.Grow(7);
        var runs = new[]
        {
            Run(rocks, Nearest, Nearest),
            FieldRun.Of(Rift with { WorkLimit = 13 }, new[] { FieldVessel.RockAt(100, 4_800) }, FieldVessel.MatterMix, Hold, new[] { new CrewMember(FieldVessel.MinerBuild, Nearest) }, Catalog),
            Run(rocks, Nearest, Program(Nearest.Rules[0])),
            Run(rocks, Nearest, keptHome),
            Run(rocks, Nearest, Program(Nearest.Rules[0], new ProgramRule("Find", new RuleStep[] { none }))),
            Run(rocks, Hold, new CrewMember(FieldVessel.MinerBuild.With("thruster", null), Nearest), new CrewMember(FieldVessel.MinerBuild, Nearest)),
        };

        var whole = runs.SelectMany(run => run.Report).Where(n => !AboutAMoment.Contains(n.Kind)).ToList();
        Assert.That(whole.Select(n => n.Kind).Distinct(), Is.EquivalentTo(new[]
        {
            RunNoteKind.HoldFull, RunNoteKind.WorkLimit, RunNoteKind.Short, RunNoteKind.NeverLeft, RunNoteKind.KeptAtCraft,
            RunNoteKind.NeverMatched, RunNoteKind.StayedAboard,
        }), "fixture: one of each");
        Assert.That(whole.Select(n => n.At), Has.All.Null);
        Assert.That(runs.SelectMany(run => run.Report).Where(n => AboutAMoment.Contains(n.Kind)).Select(n => n.At), Has.None.Null);
    }

    /// <summary>
    /// A wait is a stretch of standing and nothing else, so a lane may draw it as one span as long as the report says
    /// (trip simulation spec, Decision 13).
    /// </summary>
    [Test]
    public void AWait_StartsAtItsTick_AndLastsItsTicks_AllOfThemStanding()
    {
        var waits = 0;
        Assert.Multiple(() =>
        {
            foreach (var seed in Enumerable.Range(1, 10))
            {
                var rocks = Rift.Grow((ulong)seed);
                foreach (var crew in new[] { new[] { Nearest, Follow }, new[] { SpreadOut, SpreadOut, SpreadOut }, new[] { OnlyBig, OnlyBig }, new[] { Fill, Follow, SpreadOut } })
                {
                    var run = Run(rocks, crew);
                    foreach (var note in run.Report.Where(n => n.Kind == RunNoteKind.NoRockMatched))
                    {
                        waits++;
                        var legs = run.Bots[run.Bays.ToList().IndexOf(note.Bay)];
                        var start = note.At!.Value;
                        Assert.That(note.Ticks, Is.GreaterThan(0), $"seed {seed}");
                        Assert.That(start + note.Ticks, Is.LessThanOrEqualTo(run.WorkTicks), $"seed {seed}: it ends with the work at the latest");
                        Assert.That(
                            Enumerable.Range(0, (int)note.Ticks).Select(i => start + i).All(tick => legs.Any(l => Stands(l) && l.Start <= tick && tick < l.End)),
                            Is.True, $"seed {seed}, bay {note.Bay}: standing from {start} for {note.Ticks}");
                    }
                }
            }
        });

        Assert.That(waits, Is.GreaterThan(3), "fixture: these crews wait");
    }

    [Test]
    public void TheReportsWords_DoNotChange()
    {
        var notes = new[]
        {
            new RunNote(RunNoteKind.NeverLeft, 1), new RunNote(RunNoteKind.HeldCargo, 1, 2, Ticks: 9), new RunNote(RunNoteKind.Short, Amount: 4_000_000, Untargeted: new[] { 2, 3 }),
            new RunNote(RunNoteKind.HoldFull), new RunNote(RunNoteKind.WorkLimit), new RunNote(RunNoteKind.KeptAtCraft, 2), new RunNote(RunNoteKind.NeverMatched, 2),
            new RunNote(RunNoteKind.NoRockMatched, 2, 4, Ticks: 12), new RunNote(RunNoteKind.Split, 1, 3, Shares: new[] { new BotShare(1, 350_000), new BotShare(2, 200_000) }),
            new RunNote(RunNoteKind.FoundGone, 2, 4, 1),
            new RunNote(RunNoteKind.ArmourLost, 1), new RunNote(RunNoteKind.PartBroken, 1, Parts: new[] { PartKind.Tool }), new RunNote(RunNoteKind.BotDown, 1, Parts: new[] { PartKind.Power }),
            new RunNote(RunNoteKind.DroneDown, 2, Drone: 3), new RunNote(RunNoteKind.CameHomeBroken, 1, Parts: new[] { PartKind.Armour, PartKind.Tool }),
            new RunNote(RunNoteKind.EveryBotDown), new RunNote(RunNoteKind.EveryBotOutDown), new RunNote(RunNoteKind.NothingMatched, 1, BotLeg.OpenSpace, Ticks: 9),
            new RunNote(RunNoteKind.NeverMatchedAnything, 1), new RunNote(RunNoteKind.KeptByRetreat, 1),
            new RunNote(RunNoteKind.DroppedEveryTarget, 1),
            Run(Rift.Grow(7), Hold, new CrewMember(FieldVessel.MinerBuild.With("thruster", null), Nearest)).Report[0],
        };

        Assert.That(notes.Select(n => n.Kind), Is.EquivalentTo(Enum.GetValues<RunNoteKind>()), "fixture: one of each kind");
        Assert.That(notes.Select(n => FieldVessel.Text(n with { At = 5 })), Is.EqualTo(notes.Select(FieldVessel.Text)));
    }

    /// <summary>A note's tick is part of what it says: two runs that are equal put every line at the same moment.</summary>
    [Test]
    public void TwoNotesThatDifferOnlyInTheirTick_AreNotEqual()
    {
        var note = new RunNote(RunNoteKind.FoundGone, 2, 4, 1, At: 31);

        Assert.That(note, Is.EqualTo(new RunNote(RunNoteKind.FoundGone, 2, 4, 1, At: 31)));
        Assert.That(note, Is.Not.EqualTo(note with { At = 32 }));
        Assert.That(note, Is.Not.EqualTo(note with { At = null }));
    }
}
