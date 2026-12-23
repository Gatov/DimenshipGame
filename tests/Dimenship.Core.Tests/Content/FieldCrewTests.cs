using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Programs;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// What a crew's programs make of a field: a target kept, a return overwritten, a rock taken or shared by its locks, and
/// what a trip from a site and a dock can land (mining bot programs spec and named rules spec, on seeded rock field spec's
/// fields). How a field is flown and cut is <see cref="FieldRunTests"/>.
/// </summary>
public class FieldCrewTests
{
    private const long Hold = 8_000_000;

    private static readonly TargetKindId Rock = new("rock");
    private static readonly ContentCatalog Catalog = FieldVessel.Builder().Catalog();
    private static readonly IReadOnlyList<FieldRock> SeedSeven = FieldVessel.Field.Grow(7);

    /// <summary>Two rocks, fewer than a crew of three.</summary>
    private static readonly IReadOnlyList<FieldRock> TwoRocks = new[] { At(60, 4_800), At(100, 4_800) };

    private static readonly SortBy NearestFirst = new("distance", SortOrder.Low);

    private static FacilityProgram Nearest => SpecPrograms.NearestRock;

    /// <summary>Skips a rock another bot has.</summary>
    private static FacilityProgram SpreadOut => Rules(FieldVessel.SpreadOut.ToArray());

    private static FacilityProgram FreeFirst => Sorted(new SortBy("locks", SortOrder.Low), NearestFirst);

    private static StratumDefinition Rift => Catalog.Stratum(FieldVessel.Rift)!;

    private static FieldRock At(long metres, long kilograms) => new(new FieldPoint(metres * 1000, 0), kilograms * 1000);

    private static FacilityArchetype Dock(long? hold) => new(
        new FacilityArchetypeId("pad"), "Pad", FacilityType.MissionDock, 0, 0, 0, 0, true, null, "", hold, 2);

    private static FacilityProgram Rules(params ProgramRule[] rules) => Nearest with { Rules = rules };

    private static FacilityProgram Sorted(params TargetStage[] stages) =>
        Rules(Nearest.Rules[0], IfNoTarget("Find", new SetTarget(Rock, stages)));

    private static ProgramRule IfNoTarget(string name, RuleStep then) =>
        new(name, new RuleStep[] { SpecPrograms.If(new FactHolds(Fact.HasNoTarget), new[] { then }) });

    private static FieldRun Run(IReadOnlyList<FieldRock> rocks, params FacilityProgram[] programs) => Run(FieldVessel.Field, rocks, Hold, programs);

    private static FieldRun Run(FieldRules rules, IReadOnlyList<FieldRock> rocks, long hold, params FacilityProgram[] programs) =>
        FieldRun.Of(rules, rocks, FieldVessel.MatterMix, hold, programs.Select(p => new CrewMember(FieldVessel.Miner, p)).ToList(), Catalog);

    private static IEnumerable<int> RocksCut(FieldRun run, int bot = 0) =>
        run.Bots[bot].Where(l => l.Kind == LegKind.Cut).Select(l => l.Rock);

    private static bool FliesToARock(FieldRun run, int bot) => run.Bots[bot].Any(l => l.Kind == LegKind.Fly && l.Rock != 0);

    /// <summary>
    /// The target picker's lesson (target picker spec, Decision 4): while a free rock is always left, preferring the rock
    /// with the fewest locks is skipping the taken ones.
    /// </summary>
    [Test]
    public void SortByLocks_ThenDistance_SpreadsTwoBots_AsTheLocksFilterDoes()
    {
        var run = Run(SeedSeven, FreeFirst, FreeFirst);

        Assert.That(run, Is.EqualTo(Run(SeedSeven, SpreadOut, SpreadOut)));
        Assert.That(run.Bots[0][0].Rock, Is.Not.EqualTo(run.Bots[1][0].Rock), "two rocks from the start");
        Assert.That(run.WorkTicks, Is.LessThan(Run(SeedSeven, Nearest, Nearest).WorkTicks));
    }

    [Test]
    public void OneBot_OnSpreadOut_IsOneBotOnNearestRock() =>
        Assert.That(Run(SeedSeven, SpreadOut), Is.EqualTo(Run(SeedSeven, Nearest)), "alone, no rock is ever taken");

    /// <summary>Where a filter leaves a third bot with nothing, a sort still answers, and it shares the nearer taken rock.</summary>
    [Test]
    public void ThreeBots_OnTheSort_TheThirdSharesATakenRock_RatherThanIdling()
    {
        var sorted = Run(TwoRocks, FreeFirst, FreeFirst, FreeFirst);
        var filtered = Run(TwoRocks, SpreadOut, SpreadOut, SpreadOut);

        Assert.That(sorted.Bots.Select(legs => legs[0].Rock), Is.EqualTo(new[] { 1, 2, 1 }));
        Assert.That(sorted.Report.Select(n => n.Kind), Has.No.Member(RunNoteKind.NoRockMatched));
        Assert.That(filtered.Bots[2][0].Kind, Is.EqualTo(LegKind.Docked), "the filter leaves bay 3 at the craft");
        Assert.That(filtered.Report.Select(n => (n.Kind, n.Bay)), Does.Contain((RunNoteKind.NoRockMatched, 3)));
    }

    /// <summary>High first is the other end of the same key: every bot after the first goes where most bots already are.</summary>
    [Test]
    public void SortByLocksHighFirst_SendsTwoBotsToOneRock()
    {
        var run = Run(SeedSeven, Sorted(new SortBy("distance", SortOrder.High)), Sorted(new SortBy("locks", SortOrder.High), NearestFirst));

        Assert.That(run.Bots.Select(legs => legs[0].Rock), Is.EqualTo(new[] { 8, 8 }));
    }

    /// <summary>
    /// A target is kept until its rock is gone, or a RETURN action drops it (named rules spec, Decision 5). A TARGET action
    /// with no condition above it is reached whenever the bot decides; were it to choose again, "sort by distance high
    /// first" would flip on each arrival and the bot would fly between the ends of the field for the whole work limit.
    /// </summary>
    [Test]
    public void AnUnconditionalTarget_KeepsItsRock_AsAConditionalOneDoes()
    {
        var farthest = new SetTarget(Rock, new TargetStage[] { new SortBy("distance", SortOrder.High) });

        var always = Run(SeedSeven, Rules(Nearest.Rules[0], new ProgramRule("Find", new RuleStep[] { farthest })));

        Assert.That(RocksCut(always).First(), Is.EqualTo(SeedSeven.Count), "the farthest rock from the craft is cut first");
        Assert.That(always.Landed, Is.EqualTo(Hold));
        Assert.That(always, Is.EqualTo(Run(SeedSeven, Rules(Nearest.Rules[0], IfNoTarget("Find", farthest)))));
    }

    [Test]
    public void ATargetBelowAReturn_SendsTheBotToTheRock()
    {
        var run = Run(SeedSeven, Rules(
            new ProgramRule("Back", new RuleStep[] { new ReturnToCraft() }),
            new ProgramRule("Find", new RuleStep[] { new SetTarget(Rock, new TargetStage[] { NearestFirst }) })));

        Assert.That(FliesToARock(run, 0), Is.True);
        Assert.That(run.Report.Select(n => n.Kind), Has.No.Member(RunNoteKind.KeptAtCraft));
    }

    [Test]
    public void NearestRock_WithoutItsExit_KeepsALadenBotAmongTheRocks()
    {
        var noExit = Rules(
            new ProgramRule("Go home", new RuleStep[] { SpecPrograms.If(new FactHolds(Fact.CarriesCargo), new RuleStep[] { new ReturnToCraft() }) }),
            Nearest.Rules[1]);

        var run = Run(SeedSeven, noExit);

        Assert.That(run.Report.Select(n => n.Kind), Does.Contain(RunNoteKind.HeldCargo).And.Contain(RunNoteKind.WorkLimit));
        Assert.That(run.Landed, Is.EqualTo(1_600_000), "one load, brought home by the recall");
    }

    /// <summary>
    /// A return that holds a bot at the craft is named, and not blamed on the target. It needs its exit: without one the
    /// FIND below would pick a rock and overwrite it (named rules spec, Decision 3).
    /// </summary>
    [Test]
    public void AReturnRule_ThatKeepsABotHome_IsNamed()
    {
        var run = Run(SeedSeven, Rules(
            new ProgramRule("Go home", new RuleStep[]
            {
                SpecPrograms.If(new FactHolds(Fact.HasNoTarget), new RuleStep[] { new ReturnToCraft(), new ExitProgram() }),
            }),
            Nearest.Rules[1]));

        Assert.That(run.Report.Select(n => (n.Kind, n.Bay)), Does.Contain((RunNoteKind.KeptAtCraft, 1)));
        Assert.That(run.Report.Select(n => n.Kind), Has.No.Member(RunNoteKind.NeverLeft));
    }

    [Test]
    public void GiveUp_SendsHomeTheBotWhosePickFoundNothing_InTheSameCycle()
    {
        var none = new SetTarget(Rock, new TargetStage[] { new WhereNumber("load", Comparison.GreaterThan, 9_000_000) });

        var givesUp = Run(SeedSeven, Nearest, Rules(Nearest.Rules[0], IfNoTarget("Find", none), IfNoTarget("Give up", new ReturnToCraft())));
        var waits = Run(SeedSeven, Nearest, Rules(Nearest.Rules[0], IfNoTarget("Find", none)));

        Assert.That(givesUp.Report.Where(n => n.Bay == 2).Select(RunNote.Text), Is.EqualTo(new[] { "BOT 2 NEVER LEFT: RETURN TO CRAFT KEPT IT AT THE CRAFT" }));
        Assert.That(waits.Report.Where(n => n.Bay == 2).Select(RunNote.Text), Is.EqualTo(new[] { "BOT 2 NEVER LEFT: NO ROCK MATCHED ITS TARGET" }),
            "said once, and not again as a wait at the craft");
    }

    /// <summary>
    /// A bot out among the rocks whose filter matches none is waiting, and the report says where and for how long. Bay 2
    /// goes only where bay 1 already is. It comes to rock 1 as bay 1 takes the last of it, and has nowhere to go while bay 1
    /// flies home, 9 ticks, and unloads, 2.
    /// </summary>
    [Test]
    public void ABotInTheField_WhoseTargetNoRockAnswers_IsReported()
    {
        var follow = Sorted(new WhereNumber("locks", Comparison.GreaterThan, 0), NearestFirst);

        var run = Run(new[] { At(60, 400), At(120, 4_800) }, Nearest, follow);

        var gone = run.Bots[1].Single(l => l.Kind == LegKind.Hover);
        Assert.That((gone.Rock, gone.End), Is.EqualTo((1, run.Bots[0].First(l => l.Kind == LegKind.Unload).End)));
        Assert.That(run.Report.Select(RunNote.Text), Does.Contain($"BOT 2 WAITED {gone.End - gone.Start} S AT ROCK 1: NO ROCK MATCHED ITS TARGET"));
    }

    /// <summary>
    /// A recall comes first and overrides the program (named rules spec, Decision 6), so a free bot runs no rule while it
    /// is called home and marks no rock as targeted: the short trip names every rock no bot ever went for.
    /// </summary>
    [Test]
    public void ARecall_RunsNoRule_SoTheShortTripNamesEveryRockNoBotWentFor()
    {
        var run = Run(FieldVessel.Field with { WorkLimit = 40 }, SeedSeven, Hold, Nearest);

        var flown = run.Bots[0].Where(l => l.Kind == LegKind.Fly && l.Rock != 0).Select(l => l.Rock).ToHashSet();
        Assert.That(flown, Is.Not.Empty);
        Assert.That(run.Report.Single(n => n.Kind == RunNoteKind.Short).Untargeted,
            Is.EqualTo(Enumerable.Range(1, SeedSeven.Count).Where(k => !flown.Contains(k))));
    }

    [Test]
    public void ASmallHold_IsFilledToTheKilogram_AndNoFurther()
    {
        var run = Run(FieldVessel.Field, SeedSeven, 3_000_000, Nearest);

        Assert.That((run.Landed, run.Hold), Is.EqualTo((3_000_000L, 3_000_000L)));
        Assert.That(run.Report[^1].Kind, Is.EqualTo(RunNoteKind.HoldFull));
    }

    [Test]
    public void TheShortNote_NamesTheRocksNoBotTargeted() => Assert.Multiple(() =>
    {
        Assert.That(Short(5, 6, 7, 8), Is.EqualTo("4,000 KG SHORT: NO BOT TARGETED ROCKS 5 TO 8"));
        Assert.That(Short(2, 5, 6, 8), Is.EqualTo("4,000 KG SHORT: NO BOT TARGETED ROCKS 2, 5 TO 6 AND 8"));
        Assert.That(Short(5), Is.EqualTo("4,000 KG SHORT: NO BOT TARGETED ROCK 5"));
        Assert.That(Short(), Is.EqualTo("4,000 KG SHORT"));

        static string Short(params int[] rocks) => RunNote.Text(new RunNote(RunNoteKind.Short, 0, 0, 0, 0, 4_000_000, rocks));
    });

    // A trip as the kernel asks for it: a site, a dock, a crew and a seed.

    [Test]
    public void ASitesTrip_IsItsSeedsField_FlownByItsCrew()
    {
        var crew = new[] { new CrewMember(FieldVessel.Miner, Nearest), new CrewMember(FieldVessel.Miner, Nearest) };

        var run = FieldRun.Of(Rift, Dock(Hold), crew, Catalog, seed: 7);

        Assert.That(run, Is.EqualTo(Run(SeedSeven, Nearest, Nearest)));
        Assert.That(run.WorkTicks, Is.EqualTo(116), "the plan's");
        Assert.That(run.Bays, Is.EqualTo(new[] { 1, 2 }), "a crew with no bays named fills them in order");
        Assert.That(FieldRun.Of(Rift, Dock(Hold), crew, Catalog, seed: 8).Rocks, Is.EqualTo(FieldVessel.Field.Grow(8)));
    }

    [Test]
    public void MostLanded_IsTheLessOfTheLeastTotalAndTheHold()
    {
        Assert.That(FieldRun.MostLanded(Rift, Dock(Hold)), Is.EqualTo(Hold));
        Assert.That(FieldRun.MostLanded(Rift, Dock(20_000_000)), Is.EqualTo(16_000_000));
        Assert.That(FieldRun.MostLanded(Rift, null), Is.EqualTo(16_000_000));
    }

    /// <summary>
    /// The launch keeps room for the least total, and a field holds more. A dock whose craft would take it all must still
    /// land no more than was made room for, or the return would wait for ever at a pad with no room.
    /// </summary>
    [Test]
    public void ATrip_LandsNoMoreThanTheLaunchKeptRoomFor()
    {
        Assert.That(SeedSeven.Sum(r => r.Load), Is.GreaterThan(16_000_000), "fixture: a field richer than the least");

        var run = FieldRun.Of(Rift, Dock(null), new[] { new CrewMember(FieldVessel.Miner, Nearest) }, Catalog, seed: 7);

        Assert.That((run.Landed, run.Hold), Is.EqualTo((16_000_000L, 16_000_000L)));
    }

    [Test]
    public void ASiteThatIsNoField_HasNoRun()
    {
        var timed = Rift with { Field = null, WorkTicks = 200 };

        Assert.That(() => FieldRun.Of(timed, Dock(Hold), Array.Empty<CrewMember>(), Catalog, 7), Throws.ArgumentException);
        Assert.That(() => FieldRun.MostLanded(timed, Dock(Hold)), Throws.ArgumentException);
    }
}
