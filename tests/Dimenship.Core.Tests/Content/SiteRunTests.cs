using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Programs;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// A rock field's trip worked out from the crew's programs (mining bot programs spec, Decisions 1 to 6), on the
/// shipped numbers: rocks at 60, 85, 125, 160, 205, 215, 265 and 300 m of 2,000 kg each, a 16-tick cut, a 2-tick
/// unload, a 600-tick limit, a bot at 10 m a tick and an 8,000 kg hold. The pinned results are the plan's.
/// </summary>
public class SiteRunTests
{
    private static readonly ItemId Bot = new("extraction_bot");
    private static readonly ItemId MatterMix = new("matter_mix");
    private static readonly long[] Distances = { 60, 85, 125, 160, 205, 215, 265, 300 };

    private static readonly RockField Field = new(
        new TargetKindId("rock"), Distances.Select(d => new Rock(d * 1000, 2000000)).ToList(), CutTicks: 16, UnloadTicks: 2, WorkLimit: 600);

    private static readonly ContentCatalog Catalog = new WorldBuilder()
        .Item(Bot, bot: true, speed: 10000)
        .Item(MatterMix)
        .Stratum(new StratumId("rift"), MissionKind.Mining, new[] { new ItemAmount(Bot, 1000) },
            new ItemAmount(MatterMix, 16000000), transitTicks: 25, Field, botLimit: 2)
        .Catalog();

    private static StratumDefinition Rift => Catalog.Stratum(new StratumId("rift"))!;

    private static FacilityArchetype Dock(long hold) => new(
        new FacilityArchetypeId("pad"), "Pad", FacilityType.MissionDock, 0, 0, 0, 0, true, null, "", hold, 2);

    private static FacilityProgram NearestRock => SpecPrograms.NearestRock;

    private static FacilityProgram SpreadOut => NearestRock with
    {
        Id = new ProgramId("user:1"),
        Label = "Spread Out",
        Rules = new[]
        {
            NearestRock.Rules[0],
            new ProgramRule("Find", new RuleStep[]
            {
                SpecPrograms.If(new FactHolds(Fact.HasNoTarget),
                    new RuleStep[] { new SetTarget(new TargetKindId("rock"), new TargetStage[] { new WhereNumber("locks", Comparison.LessThan, 1), new SortBy("distance", SortOrder.Low) }) }),
            }),
        },
    };

    private static FacilityProgram ReturnOnly => NearestRock with { Rules = new[] { NearestRock.Rules[0] } };

    private static FacilityProgram TargetOnly => NearestRock with { Rules = new[] { NearestRock.Rules[1] } };

    private static SiteRun Run(long hold, params FacilityProgram[] programs) =>
        SiteRun.Of(Rift, Dock(hold), programs.Select(p => new CrewMember(Bot, p)).ToList(), Catalog);

    private static IEnumerable<SiteRun> EveryRun()
    {
        yield return Run(8000000, NearestRock);
        yield return Run(8000000, NearestRock, NearestRock);
        yield return Run(8000000, SpreadOut, SpreadOut);
        yield return Run(8000000, ReturnOnly);
        yield return Run(8000000, TargetOnly);
        yield return Run(3000000, NearestRock);
    }

    [Test]
    public void OneBot_OnNearestRock_Works160Ticks_AndFillsTheHold()
    {
        var run = Run(8000000, NearestRock);

        Assert.That(run.WorkTicks, Is.EqualTo(160));
        Assert.That(run.Landed, Is.EqualTo(8000000));
        Assert.That(run.Item, Is.EqualTo(MatterMix));
        Assert.That(run.CutOrder, Is.EqualTo(new[] { 1, 2, 3, 4 }));
        Assert.That(run.Report.Select(n => n.Kind), Is.EqualTo(new[] { RunNoteKind.HoldFull }));
    }

    [Test]
    public void TwoBots_OnNearestRock_Work103Ticks_AndBay2WaitsAtRock1()
    {
        var run = Run(8000000, NearestRock, NearestRock);

        Assert.That(run.WorkTicks, Is.EqualTo(103));
        Assert.That(run.Landed, Is.EqualTo(8000000));
        Assert.That(run.Report, Does.Contain(new RunNote(RunNoteKind.Waited, 2, 1, 1, 16, 0)));
        Assert.That(run.Bots[1].Take(2), Is.EqualTo(new[]
        {
            new BotLeg(LegKind.Fly, 0, 6, 0, 1, 0),
            new BotLeg(LegKind.Wait, 6, 22, 1, 1, 0),
        }));
        Assert.That(RunNote.Text(new RunNote(RunNoteKind.Waited, 2, 1, 1, 16, 0)),
            Is.EqualTo("BOT 2 WAITED 16 S AT ROCK 1: BOT 1 WAS CUTTING IT"));
    }

    [Test]
    public void TwoBots_OnSpreadOut_Work86Ticks_AndNeverWait()
    {
        var run = Run(8000000, SpreadOut, SpreadOut);

        Assert.That(run.WorkTicks, Is.EqualTo(86));
        Assert.That(run.Landed, Is.EqualTo(8000000));
        Assert.That(run.Report.Select(n => n.Kind), Is.EqualTo(new[] { RunNoteKind.HoldFull }), "no bot waits, for a rock or for a match");
        Assert.That(run.Bots[1][0], Is.EqualTo(new BotLeg(LegKind.Fly, 0, 9, 0, 2, 0)));
    }

    private static FacilityProgram Sorted(params TargetStage[] stages) => NearestRock with
    {
        Rules = new[]
        {
            NearestRock.Rules[0],
            new ProgramRule("Find", new RuleStep[]
            {
                SpecPrograms.If(new FactHolds(Fact.HasNoTarget), new RuleStep[] { new SetTarget(new TargetKindId("rock"), stages) }),
            }),
        },
    };

    private static FacilityProgram FreeFirst => Sorted(new SortBy("locks", SortOrder.Low), new SortBy("distance", SortOrder.Low));

    /// <summary>
    /// The target picker's lesson (target picker spec, Decision 4): preferring the rock with the fewest locks, then the
    /// nearest, flies the Rift as skipping a taken rock did, since a free rock is always left there.
    /// </summary>
    [Test]
    public void SortByLocks_ThenDistance_SpreadsTwoBots_AsTheLocksFilterDid()
    {
        var run = Run(8000000, FreeFirst, FreeFirst);

        Assert.That(run, Is.EqualTo(Run(8000000, SpreadOut, SpreadOut)));
        Assert.That(run.WorkTicks, Is.EqualTo(86));
        Assert.That(run.Report.Select(n => n.Kind), Is.EqualTo(new[] { RunNoteKind.HoldFull }));
    }

    /// <summary>
    /// Where a filter leaves a bot with nothing once every rock is taken, a sort still answers: on two rocks, the third
    /// bot goes to the nearer taken rock and waits there to cut it, where under the filter it never leaves the craft.
    /// </summary>
    [Test]
    public void ThreeBots_OnTheSort_TheThirdWaitsAtATakenRock_RatherThanIdling()
    {
        var field = new RockField(new TargetKindId("rock"), new[] { new Rock(60000, 2000000), new Rock(85000, 2000000) }, 16, 2, 600);
        var catalog = new WorldBuilder()
            .Item(Bot, bot: true, speed: 10000)
            .Item(MatterMix)
            .Stratum(new StratumId("pair"), MissionKind.Mining, new[] { new ItemAmount(Bot, 1000) },
                new ItemAmount(MatterMix, 4000000), transitTicks: 25, field, botLimit: 3)
            .Catalog();
        var dock = new FacilityArchetype(
            new FacilityArchetypeId("pad"), "Pad", FacilityType.MissionDock, 0, 0, 0, 0, true, null, "", 8000000, 3);

        SiteRun Three(FacilityProgram program) => SiteRun.Of(catalog.Stratum(new StratumId("pair"))!, dock,
            Enumerable.Repeat(new CrewMember(Bot, program), 3).ToList(), catalog);

        var sorted = Three(FreeFirst);
        Assert.That(sorted.Report.Select(n => (n.Kind, n.Bay, n.Rock)), Does.Contain((RunNoteKind.Waited, 3, 1)));
        Assert.That(sorted.Report.Select(n => n.Kind), Has.No.Member(RunNoteKind.NoRockMatched));
        Assert.That(Three(SpreadOut).Report.Select(n => (n.Kind, n.Bay)), Does.Contain((RunNoteKind.NeverMatched, 3)), "the filter leaves bay 3 nothing, and it never leaves");
    }

    /// <summary>High first is the other end of the same key: every bot after the first goes where most bots already are.</summary>
    [Test]
    public void SortByLocksHighFirst_SendsTwoBotsToOneRock()
    {
        var run = Run(8000000, NearestRock, Sorted(new SortBy("locks", SortOrder.High), new SortBy("distance", SortOrder.Low)));

        Assert.That(run.Report, Does.Contain(new RunNote(RunNoteKind.Waited, 2, 1, 1, 16, 0)));
    }

    /// <summary>A kind other than the field's matches nothing, and the report says the bot's target matched no rock.</summary>
    [Test]
    public void ATargetOfAnotherKind_MatchesNoRock()
    {
        var gas = NearestRock with
        {
            Rules = new[]
            {
                NearestRock.Rules[0],
                new ProgramRule("Find", new RuleStep[]
                {
                    SpecPrograms.If(new FactHolds(Fact.HasNoTarget), new RuleStep[] { new SetTarget(new TargetKindId("gas"), Array.Empty<TargetStage>()) }),
                }),
            },
        };

        var run = Run(8000000, gas);

        Assert.That(run.Landed, Is.EqualTo(0));
        Assert.That(run.Report.Select(n => (n.Kind, n.Bay)), Does.Contain((RunNoteKind.NeverMatched, 1)));
    }

    [Test]
    public void OneBot_OnSpreadOut_IsOneBotOnNearestRock()
    {
        Assert.That(Run(8000000, SpreadOut).WorkTicks, Is.EqualTo(160));
    }

    [Test]
    public void NoTargetRule_NobodyLeaves_AndTheReportSaysWhy()
    {
        var run = Run(8000000, ReturnOnly);

        Assert.That((run.WorkTicks, run.Landed), Is.EqualTo((0L, 0L)));
        Assert.That(run.Report.Select(n => (n.Kind, n.Bay)), Does.Contain((RunNoteKind.NeverLeft, 1)));
        Assert.That(RunNote.Text(run.Report.First(n => n.Kind == RunNoteKind.NeverLeft)),
            Is.EqualTo("BOT 1 NEVER LEFT: NO RULE GAVE IT A TARGET"));
    }

    [Test]
    public void NoReturnRule_IsRecalledAtTheWorkLimit_AndLandsWhatItCarries()
    {
        var run = Run(8000000, TargetOnly);

        Assert.That(run.Landed, Is.EqualTo(2000000));
        Assert.That(run.WorkTicks, Is.GreaterThan(600));
        Assert.That(run.Report.Select(n => n.Kind), Does.Contain(RunNoteKind.WorkLimit).And.Contain(RunNoteKind.HeldCargo));
        Assert.That(RunNote.Text(run.Report.First(n => n.Kind == RunNoteKind.WorkLimit)),
            Is.EqualTo("RECALLED AT THE WORK LIMIT"));

        // It never cuts a second load over the first (Review Focus 5).
        Assert.That(run.Bots[0].Count(l => l.Kind == LegKind.Cut), Is.EqualTo(1));
    }

    /// <summary>
    /// A target is kept until its rock is gone, or a RETURN action drops it (spec Decision 2). A TARGET action with no
    /// condition above it is reached every tick; were it to choose again, "sort by distance high first" from where the bot stands would
    /// flip on each arrival and the bot would fly between the ends of the field for the whole work limit, landing
    /// nothing (final review, Important 2). Kept, the bot cuts the farthest rock first.
    /// </summary>
    [Test]
    public void AnUnconditionalTarget_KeepsItsRock_UntilItIsCut()
    {
        var farthest = NearestRock with
        {
            Rules = new[]
            {
                NearestRock.Rules[0],
                new ProgramRule("Find", new RuleStep[] { new SetTarget(new TargetKindId("rock"), new TargetStage[] { new SortBy("distance", SortOrder.High) }) }),
            },
        };

        var run = Run(8000000, farthest);

        Assert.That(run.CutOrder[0], Is.EqualTo(8), "the farthest rock from the craft is cut first");
        Assert.That(run.Landed, Is.EqualTo(8000000));
        Assert.That(run.Report.Select(n => n.Kind), Does.Not.Contain(RunNoteKind.WorkLimit));
    }

    [Test]
    public void ASmallHold_CapsWhatLands()
    {
        var run = Run(3000000, NearestRock);

        Assert.That(run.Landed, Is.EqualTo(2000000));
        Assert.That(run.Report.Select(n => n.Kind), Is.EqualTo(new[] { RunNoteKind.HoldFull }));
        Assert.That(run.CutOrder, Is.EqualTo(new[] { 1 }));
    }

    [Test]
    public void EveryBotsLegs_TileTheWork_AndEndDocked() => Assert.Multiple(() =>
    {
        foreach (var run in EveryRun())
        {
            foreach (var legs in run.Bots)
            {
                var at = 0L;
                foreach (var leg in legs)
                {
                    Assert.That(leg.Start, Is.EqualTo(at), $"a gap or overlap at {at}");
                    Assert.That(leg.End, Is.GreaterThan(leg.Start));
                    at = leg.End;
                }

                Assert.That(at, Is.EqualTo(run.WorkTicks));
                if (legs.Count > 0)
                {
                    Assert.That(legs[^1].To, Is.EqualTo(0), "the last leg ends at the craft");
                }
            }
        }
    });

    /// <summary>Two runs are equal when everything they say is: a run compares its lists by what they hold.</summary>
    [Test]
    public void TheSameInputs_GiveTheSameRun()
    {
        var first = Run(8000000, NearestRock, NearestRock);

        Assert.That(Run(8000000, NearestRock, NearestRock), Is.EqualTo(first));
        Assert.That(Run(8000000, NearestRock, NearestRock).GetHashCode(), Is.EqualTo(first.GetHashCode()));
        Assert.That(Run(8000000, SpreadOut, SpreadOut), Is.Not.EqualTo(first));
    }

    /// <summary>
    /// What a trip could land at most travels with the run, so a reading of its progress has the hold to measure against
    /// and not what this crew happened to land.
    /// </summary>
    [Test]
    public void ARun_CarriesTheMostItCouldLand()
    {
        Assert.That(Run(8000000, ReturnOnly).Hold, Is.EqualTo(8000000), "a trip that lands nothing still had the hold");
        Assert.That(Run(3000000, NearestRock).Hold, Is.EqualTo(3000000));
        Assert.That(Run(20000000, NearestRock).Hold, Is.EqualTo(16000000), "the rocks weigh less than the hold");
    }

    /// <summary>
    /// A bot flies from the bay it launched in, and the report and the scene number it by that bay: a craft whose bay 1
    /// was left empty sends its one bot from bay 2, and the report says BOT 2.
    /// </summary>
    [Test]
    public void ABot_IsNumberedByItsBay()
    {
        var alone = SiteRun.Of(Rift, Dock(8000000), new[] { new CrewMember(Bot, ReturnOnly, Bay: 2) }, Catalog);

        Assert.That(alone.Bays, Is.EqualTo(new[] { 2 }));
        Assert.That(alone.Report.Select(n => (n.Kind, n.Bay)), Does.Contain((RunNoteKind.NeverLeft, 2)));
        Assert.That(Run(8000000, NearestRock, NearestRock).Bays, Is.EqualTo(new[] { 1, 2 }), "a crew with no bays named fills them in order");
    }

    /// <summary>
    /// A loaded bot that does anything but head home is holding its cargo, however briefly: here it flies on to the next
    /// rock and is recalled three ticks after its cut, short of the six its flight home would take.
    /// </summary>
    [Test]
    public void ALoadedBot_ThatDoesAnythingButGoHome_IsReported_HoweverBriefly()
    {
        var site = Rift with { Field = Field with { WorkLimit = 24 } };

        var run = SiteRun.Of(site, Dock(8000000), new[] { new CrewMember(Bot, TargetOnly) }, Catalog);

        Assert.That(run.Report, Does.Contain(new RunNote(RunNoteKind.HeldCargo, 1, 1, 0, 3, 0)));
    }

    /// <summary>
    /// A return that holds a bot at the craft is named, and not blamed on the target. It needs its exit: without one the
    /// FIND below would pick a rock and overwrite it (named rules spec, Decision 3).
    /// </summary>
    [Test]
    public void AReturnRule_ThatKeepsABotHome_IsNamed()
    {
        var stayHome = NearestRock with
        {
            Rules = new[]
            {
                new ProgramRule("Go home", new RuleStep[]
                {
                    SpecPrograms.If(new FactHolds(Fact.HasNoTarget), new RuleStep[] { new ReturnToCraft(), new ExitProgram() }),
                }),
                NearestRock.Rules[1],
            },
        };

        var run = Run(8000000, stayHome);

        Assert.That(run.Report.Select(n => (n.Kind, n.Bay)), Does.Contain((RunNoteKind.KeptAtCraft, 1)));
        Assert.That(run.Report.Select(n => n.Kind), Has.No.Member(RunNoteKind.NeverLeft));
    }

    /// <summary>A TARGET action that no rock answers keeps a bot home, and the report says so.</summary>
    [Test]
    public void ATargetNoRockAnswers_IsNamed_WhenTheBotNeverLeaves()
    {
        var run = Run(8000000, Locked(Comparison.GreaterThan, 0));

        Assert.That(run.Report.Select(n => (n.Kind, n.Bay)), Does.Contain((RunNoteKind.NeverMatched, 1)));
        Assert.That(run.Report.Select(n => n.Kind), Has.No.Member(RunNoteKind.NeverLeft).And.No.Member(RunNoteKind.NoRockMatched));
    }

    /// <summary>
    /// A bot that is out among the rocks with no target, because its filter matches no rock, is waiting, and the report
    /// says where and for how long. Bay 2 goes only where bay 1 already is; when bay 1 heads home with its load, nothing
    /// has a lock and bay 2 hovers at rock 1.
    /// </summary>
    [Test]
    public void ABotInTheField_WhoseTargetNoRockAnswers_IsReported()
    {
        var run = Run(8000000, NearestRock, Locked(Comparison.GreaterThan, 0));

        var waits = run.Report.Where(n => n.Kind == RunNoteKind.NoRockMatched && n.Bay == 2).ToList();
        Assert.That(waits, Is.Not.Empty);
        Assert.That(waits[0].Rock, Is.EqualTo(1));
        Assert.That(waits[0].Ticks, Is.GreaterThan(0));
    }

    [Test]
    public void TheNewLines_SayWhichRuleKeptTheBot()
    {
        Assert.That(RunNote.Text(new RunNote(RunNoteKind.KeptAtCraft, 1, 0, 0, 0, 0)),
            Is.EqualTo("BOT 1 NEVER LEFT: RETURN TO CRAFT KEPT IT AT THE CRAFT"));
        Assert.That(RunNote.Text(new RunNote(RunNoteKind.NeverMatched, 2, 0, 0, 0, 0)),
            Is.EqualTo("BOT 2 NEVER LEFT: NO ROCK MATCHED ITS TARGET"));
        Assert.That(RunNote.Text(new RunNote(RunNoteKind.NoRockMatched, 2, 1, 0, 12, 0)),
            Is.EqualTo("BOT 2 WAITED 12 S AT ROCK 1: NO ROCK MATCHED ITS TARGET"));
        Assert.That(RunNote.Text(new RunNote(RunNoteKind.NoRockMatched, 2, 0, 0, 30, 0)),
            Is.EqualTo("BOT 2 WAITED 30 S AT THE CRAFT: NO ROCK MATCHED ITS TARGET"));
    }

    private static FacilityProgram Locked(Comparison compare, int count) => NearestRock with
    {
        Rules = new[]
        {
            NearestRock.Rules[0],
            new ProgramRule("Find", new RuleStep[]
            {
                SpecPrograms.If(new FactHolds(Fact.HasNoTarget),
                    new RuleStep[] { new SetTarget(new TargetKindId("rock"), new TargetStage[] { new WhereNumber("locks", compare, count), new SortBy("distance", SortOrder.Low) }) }),
            }),
        },
    };

    [Test]
    public void MostLanded_IsTheLeastOfTheRocksAndTheHold()
    {
        Assert.That(SiteRun.MostLanded(Rift, Dock(8000000)), Is.EqualTo(8000000));
        Assert.That(SiteRun.MostLanded(Rift, Dock(20000000)), Is.EqualTo(16000000));
        Assert.That(SiteRun.MostLanded(Rift, null), Is.EqualTo(16000000));
    }

    [Test]
    public void TheShortNote_NamesTheRocksNoBotTargeted()
    {
        var note = new RunNote(RunNoteKind.Short, 0, 0, 0, 0, 4000000, new[] { 5, 6, 7, 8 });

        Assert.That(RunNote.Text(note), Is.EqualTo("4,000 KG SHORT: NO BOT TARGETED ROCKS 5 TO 8"));
        Assert.That(RunNote.Text(new RunNote(RunNoteKind.HoldFull, 0, 0, 0, 0, 0)), Is.EqualTo("THE HOLD IS FULL"));
        Assert.That(RunNote.Text(new RunNote(RunNoteKind.HeldCargo, 1, 0, 0, 40, 0)),
            Is.EqualTo("BOT 1 HELD CARGO 40 S: NO RULE RETURNS IT"));
    }

    // A bot's program runs once a cycle as statements (named rules spec, Decisions 2 to 5).

    private static readonly SetTarget FreeNearest = new(new TargetKindId("rock"),
        new TargetStage[] { new WhereNumber("locks", Comparison.LessThan, 1), new SortBy("distance", SortOrder.Low) });

    private static FacilityProgram Rules(params ProgramRule[] rules) => NearestRock with { Rules = rules };

    private static ProgramRule IfNoTarget(string name, RuleStep then) =>
        new(name, new RuleStep[] { SpecPrograms.If(new FactHolds(Fact.HasNoTarget), new[] { then }) });

    private static SiteRun OnTwoRocks(params FacilityProgram[] programs)
    {
        var field = new RockField(new TargetKindId("rock"), new[] { new Rock(60000, 2000000), new Rock(85000, 2000000) }, 16, 2, 600);
        var catalog = new WorldBuilder()
            .Item(Bot, bot: true, speed: 10000)
            .Item(MatterMix)
            .Stratum(new StratumId("pair"), MissionKind.Mining, new[] { new ItemAmount(Bot, 1000) },
                new ItemAmount(MatterMix, 4000000), transitTicks: 25, field, botLimit: 3)
            .Catalog();
        var dock = new FacilityArchetype(
            new FacilityArchetypeId("pad"), "Pad", FacilityType.MissionDock, 0, 0, 0, 0, true, null, "", 8000000, 3);
        return SiteRun.Of(catalog.Stratum(new StratumId("pair"))!, dock, programs.Select(p => new CrewMember(Bot, p)).ToList(), catalog);
    }

    private static bool FliesToARock(SiteRun run, int bot) => run.Bots[bot].Any(l => l.Kind == LegKind.Fly && l.To != 0);

    [Test]
    public void GiveUp_SendsHomeTheBotWhosePickFoundNothing_InTheSameCycle()
    {
        var program = Rules(NearestRock.Rules[0], IfNoTarget("Find", FreeNearest), IfNoTarget("Give up", new ReturnToCraft()));

        var run = OnTwoRocks(program, program, program);

        Assert.That((FliesToARock(run, 0), FliesToARock(run, 1), FliesToARock(run, 2)), Is.EqualTo((true, true, false)));
        Assert.That(run.Report.Where(n => n.Bay == 3).Select(n => n.Kind), Is.EqualTo(new[] { RunNoteKind.KeptAtCraft }));
        Assert.That(RunNote.Text(run.Report.Single(n => n.Bay == 3)), Is.EqualTo("BOT 3 NEVER LEFT: RETURN TO CRAFT KEPT IT AT THE CRAFT"));
    }

    [Test]
    public void WithoutGiveUp_TheSameField_StillWaits()
    {
        var program = Rules(NearestRock.Rules[0], IfNoTarget("Find", FreeNearest));

        var run = OnTwoRocks(program, program, program);

        Assert.That(run.Report.Where(n => n.Bay == 3).Select(n => n.Kind), Is.EqualTo(new[] { RunNoteKind.NeverMatched }));
    }

    [Test]
    public void AnUnconditionalPick_KeepsItsTarget_UntilTheRockIsMined()
    {
        var farthest = new SetTarget(new TargetKindId("rock"), new TargetStage[] { new SortBy("distance", SortOrder.High) });

        var always = Run(8000000, Rules(NearestRock.Rules[0], new ProgramRule("Find", new RuleStep[] { farthest })));
        var once = Run(8000000, Rules(NearestRock.Rules[0], IfNoTarget("Find", farthest)));

        Assert.That(always.Landed, Is.GreaterThan(0));
        Assert.That((always.Landed, always.CutOrder), Is.EqualTo((once.Landed, once.CutOrder)));
    }

    [Test]
    public void ATargetBelowAReturn_SendsTheBotToTheRock()
    {
        var run = Run(8000000, Rules(
            new ProgramRule("Back", new RuleStep[] { new ReturnToCraft() }),
            new ProgramRule("Find", new RuleStep[] { NearestRock.Rules[1].Body.OfType<Branch>().Single().Then.OfType<SetTarget>().Single() })));

        Assert.That(FliesToARock(run, 0), Is.True);
        Assert.That(run.Report.Select(n => n.Kind), Has.No.Member(RunNoteKind.KeptAtCraft));
    }

    [Test]
    public void NearestRock_WithoutItsExit_SendsALadenBotBackToARock()
    {
        var noExit = Rules(
            new ProgramRule("Go home", new RuleStep[] { SpecPrograms.If(new FactHolds(Fact.CarriesCargo), new RuleStep[] { new ReturnToCraft() }) }),
            NearestRock.Rules[1]);

        var run = Run(8000000, noExit);

        Assert.That(run.Bots[0].Any(l => l.Kind == LegKind.Fly && l.Cargo > 0 && l.To != 0), Is.True, "laden, it heads for a rock");
        Assert.That(run.Report.Select(n => n.Kind), Does.Contain(RunNoteKind.HeldCargo));
        Assert.That(run.Landed, Is.LessThan(Run(8000000, NearestRock).Landed), "with the exit, the shipped run lands more");
    }

    /// <summary>
    /// A recall comes first and overrides the program (named rules spec, Decision 6), so a free bot runs no rule while it
    /// is called home and marks no rock as targeted: the short trip names every rock no bot ever went for (final review,
    /// Important 1, where a work limit of 40 read ROCKS 4 TO 8).
    /// </summary>
    [Test]
    public void ARecall_RunsNoRule_SoTheShortTripNamesEveryRockNoBotWentFor()
    {
        var field = Field with { WorkLimit = 40 };
        var catalog = new WorldBuilder()
            .Item(Bot, bot: true, speed: 10000)
            .Item(MatterMix)
            .Stratum(new StratumId("rift"), MissionKind.Mining, new[] { new ItemAmount(Bot, 1000) },
                new ItemAmount(MatterMix, 16000000), transitTicks: 25, field, botLimit: 2)
            .Catalog();

        var run = SiteRun.Of(catalog.Stratum(new StratumId("rift"))!, Dock(8000000), new[] { new CrewMember(Bot, NearestRock) }, catalog);

        Assert.That(run.Report.Single(n => n.Kind == RunNoteKind.Short).Untargeted, Is.EqualTo(new[] { 3, 4, 5, 6, 7, 8 }));
    }
}
