using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Tests.Programs;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using NUnit.Framework;
using static Dimenship.Core.Tests.Simulation.SwarmVessel;

namespace Dimenship.Core.Tests.Trips;

/// <summary>
/// A trip flown by tactics (fighter programs spec, Decisions 2 and 15 to 18): how a fight is flown, what a retreat is, whom a drone sees and
/// what the trace says of it. Each holds what a tactic does, and none who wins by it.
/// </summary>
public class TacticTests
{
    private static readonly RuleStep Breaking = new SetTactics(new TacticId("break_distance"));
    private static readonly RuleStep Closing = new SetTactics(new TacticId("head_on"));
    private static readonly RuleStep TakeOne = IfNoTarget(new SetTarget(Enemy, new[] { Nearest }));

    /// <summary>A drone that stands and shoots nobody, and takes whatever is shot at it.</summary>
    private static readonly Fights Target = new() { Guard = Fights.Idle, DroneStrength = Tough, WorkLimit = 200 };

    private static FacilityProgram Flying(params RuleStep[] steps) => Program(Rule("Fly", steps.Prepend(TakeOne).ToArray()));

    /// <summary>These steps while its armour is under <paramref name="percent"/>: a condition that only being shot at makes true.</summary>
    private static RuleStep Under(int percent, params RuleStep[] steps) => SpecPrograms.If(new ArmourIs(Comparison.LessThan, percent), steps);

    /// <summary>These steps while its armour is from <paramref name="low"/> up to <paramref name="high"/>, so that the shots that begin them also end them.</summary>
    private static RuleStep Between(int low, int high, params RuleStep[] steps) =>
        Under(high, SpecPrograms.If(new ArmourIs(Comparison.GreaterOrEqual, low), steps));

    private static long Apart(FieldRun run, long tick, int drone = 0) => run.BotPath(0)[(int)tick].At.DistanceTo(run.DronePath(drone)[(int)tick].At);

    private static BotLeg[] FightsOf(FieldRun run, int bot = 0) => run.Bots[bot].Where(l => l.Kind == LegKind.Engage).ToArray();

    private static string PathOf<T>(FacilityProgram program, int nth = 0)
        where T : RuleStep => ProgramPath.All(program.Rules).Where(s => s.Step is T).ElementAt(nth).Path;

    [Test]
    public void ABotToldNothing_FliesHeadOn_AndHoldsItsRange()
    {
        var run = Target.Fly((Fights.Bare, Flying()));

        var fight = FightsOf(run).Single();
        Assert.That(fight.Flown, Is.EqualTo(Maneuver.HeadOn));
        var settled = run.BotPath(0).Skip(100).Take(90).ToList();
        Assert.That(settled.Select(f => f.At.DistanceTo(Swarm.Ship)), Is.All.InRange(BestRange * 98 / 100, BestRange * 102 / 100));
        Assert.That(settled.Select(f => f.Velocity.Speed), Is.All.LessThan(100), "it stands there");
    }

    [Test]
    public void TheLastTacticReached_IsTheOneFlown()
    {
        Assert.That(FightsOf(Target.Fly((Fights.Bare, Flying(Closing, Circling)))).Single().Flown, Is.EqualTo(Maneuver.Circle));
        Assert.That(FightsOf(Target.Fly((Fights.Bare, Flying(Circling, Closing)))).Single().Flown, Is.EqualTo(Maneuver.HeadOn));
    }

    /// <summary>Of its own gun's range and no other: 60 m here, whatever the drone's is best at.</summary>
    [TestCase("head_on", 50)]
    [TestCase("head_on", 120)]
    [TestCase("circle", 50)]
    [TestCase("circle", 120)]
    public void ANumberOnATactic_IsTheShareOfItsBestRangeItHolds(string tactic, int percent)
    {
        var run = Target.Fly((Fights.Bare, Flying(new SetTactics(new TacticId(tactic), percent))));

        Assert.That(FightsOf(run).Single().RangePercent, Is.EqualTo(percent));
        var range = BestRange * percent / 100;
        Assert.That(
            run.BotPath(0).Skip(120).Take(70).Select(f => f.At.DistanceTo(Swarm.Ship)), Is.All.InRange(range * 97 / 100, range * 103 / 100));
    }

    [Test]
    public void ATacticAtAHundredPercent_IsFlownAsOneWithNoNumber()
    {
        foreach (var tactic in new[] { "head_on", "circle" })
        {
            var said = Target.Fly((Fights.Bare, Flying(new SetTactics(new TacticId(tactic), 100))));
            var plain = Target.Fly((Fights.Bare, Flying(new SetTactics(new TacticId(tactic)))));

            Assert.That(said.BotPath(0), Is.EqualTo(plain.BotPath(0)), tactic);
            Assert.That(FightsOf(plain).Single().RangePercent, Is.Null);
        }
    }

    [Test]
    public void AChangeOfTheNumberAlone_IsAnotherLegOfTheSameFight()
    {
        var fight = Target with { Guard = null, DroneGun = Fights.Gun(50, 40_000, 100_000) };
        var run = fight.Fly((Fights.Plated, Flying(Circling, Under(80, new SetTactics(new TacticId("circle"), 80)))));

        Assert.That(FightsOf(run).Take(2).Select(l => (l.Rock, l.Flown, l.RangePercent)), Is.EqualTo(new (int, Maneuver?, int?)[]
        {
            (1, Maneuver.Circle, null), (1, Maneuver.Circle, 80),
        }));
        Assert.That(FightsOf(run)[1].Start, Is.EqualTo(FightsOf(run)[0].End));
    }

    /// <summary>The program said so: brought in to where the gun reaches, it would fly by a rule that stands in no line of it.</summary>
    [Test]
    public void ABotToldToStayPastItsGunsReach_StaysThere_AndHitsNothing()
    {
        var run = (Target with { BotGun = Fights.Gun(100, 60_000, 66_000) }).Fly((Fights.Bare, Flying(new SetTactics(new TacticId("head_on"), 120))));

        Assert.That(run.Shots, Is.Empty);
        Assert.That(run.BotPath(0).Skip(120).Take(70).Select(f => f.At.DistanceTo(Swarm.Ship)), Is.All.InRange(70_000, 74_000));
    }

    /// <summary>Content may give a gun either, and a range no flier can hold would stop the launch that works the trip out.</summary>
    [Test]
    public void AShareOfTheShortestRange_AndOfTheLongest_CanBeFlown()
    {
        foreach (var (gun, percent) in new[] { (Fights.Gun(100, 1, 2), 50), (Fights.Gun(100, FieldRules.LongestDistance - 1, FieldRules.LongestDistance), 120) })
        {
            foreach (var tactic in new[] { "head_on", "circle" })
            {
                var fight = Target with { BotGun = gun, WorkLimit = 60 };
                Assert.That(FightsOf(fight.Fly((Fights.Bare, Flying(new SetTactics(new TacticId(tactic), percent))))), Is.Not.Empty, $"{tactic}, {gun.BestRange}");
            }
        }
    }

    /// <summary>Kept from the tick before, the circle would go on when no rule says it any more.</summary>
    [Test]
    public void ATacticNobodySaysAnyMore_IsFlownNoMore_AndEachIsALegOfOneFight()
    {
        var fight = Target with { Guard = null, DroneGun = Fights.Gun(50, 40_000, 100_000) };
        var run = fight.Fly((Fights.Plated, Flying(Between(40, 80, Circling))));

        var legs = FightsOf(run);
        Assert.That(legs.Select(l => l.Flown).Take(3), Is.EqualTo(new Maneuver?[] { Maneuver.HeadOn, Maneuver.Circle, Maneuver.HeadOn }));
        Assert.That(legs.Select(l => l.Rock), Is.All.EqualTo(1), "one enemy throughout");
        Assert.That(legs[1].Start, Is.EqualTo(legs[0].End));
        Assert.That(1_000 - Fights.Hurt(run, 0, legs[1].Start), Is.InRange(400, 799), "asked on the tick the shot had landed by");
        Assert.That(1_000 - Fights.Hurt(run, 0, legs[2].Start), Is.LessThan(400));
    }

    /// <summary>It shoots the drone behind it as long as the drone is in reach, and goes on away from it when it is not.</summary>
    [Test]
    public void ABotThatBreaksDistance_FiresWhileInReach_AndGoesOn()
    {
        var near = SpecPrograms.If(new FactHolds(Fact.CannotFire), new RuleStep[] { new ReturnToCraft() });
        var fight = Target with { Guard = null, DroneGun = Fights.Gun(100, 40_000, 100_000), Armour = Tough, BotStrength = 200 };
        var run = fight.Fly((Fights.Bare.With("defense", Fights.Plate), Program(Rule("Fly", TakeOne, Breaking, near))));

        // Away from a drone it never came near: it flies off from the craft, and never fires.
        var away = FightsOf(run).Single();
        Assert.That(away.Flown, Is.EqualTo(Maneuver.BreakDistance));
        Assert.That(Apart(run, 50), Is.GreaterThan(Apart(run, 0)));
        Assert.That(run.Shots.Where(s => !s.ByDrone), Is.Empty);

        // Told it once it is hurt, it is in reach as it turns, and shoots until it is not.
        var hurt = (Target with { Guard = null, DroneGun = Fights.Gun(100, 40_000, 100_000) }).Fly((Fights.Plated, Flying(Under(90, Breaking))));
        var turn = FightsOf(hurt).First(l => l.Flown == Maneuver.BreakDistance);
        var shots = hurt.Shots.Where(s => !s.ByDrone && s.At >= turn.Start && s.At < turn.End).ToList();
        Assert.That(shots, Is.Not.Empty);
        Assert.That(shots.Select(s => Apart(hurt, s.At)), Is.All.LessThanOrEqualTo(Target.BotGun.FarRange));
        var out_ = Enumerable.Range((int)turn.Start, 60).First(t => Apart(hurt, t) > Target.BotGun.FarRange);
        Assert.That(shots.Select(s => s.At), Is.All.LessThan(out_));
        Assert.That(Apart(hurt, out_ + 10), Is.GreaterThan(Apart(hurt, out_)), "and still goes");
    }

    /// <summary>The field has no edge, so what brings such a bot home is the work limit.</summary>
    [Test]
    public void ABotToldNothingButToBreakDistance_IsBroughtHomeByTheWorkLimit()
    {
        var run = (Target with { WorkLimit = 1_000 }).Fly((Fights.Bare, Flying(Breaking)));

        Assert.That(run.WorkTicks, Is.GreaterThan(1_000));
        Assert.That(run.Report.Select(n => n.Kind), Does.Contain(RunNoteKind.WorkLimit));
        Assert.That(run.BotPath(0)[^1].At, Is.EqualTo(run.BotPath(0)[0].At));
    }

    /// <summary>The way to scrap and the way home by <c>return to craft</c> are flown as they were, whatever tactic is set.</summary>
    [Test]
    public void ATacticIsReadOnlyAtAnEnemy()
    {
        var spoils = new Fights { Guard = Fights.Idle, Carries = 200_000 };
        FieldRun With(params RuleStep[] tactic) => spoils.Fly((Fights.Plated, Program(Attack, Rule("Then", Gather.Body.Concat(Full.Body).Concat(tactic).ToArray()))));

        var plain = With(Circling);
        var told = With(SpecPrograms.If(new FactHolds(Fact.HasNoTarget), new[] { Breaking }), Circling);
        Assert.That(told.Bots[0], Is.EqualTo(plain.Bots[0]));

        var away = Program(Attack, Gather, Full, Rule("Away", SpecPrograms.If(new CargoFillIs(Comparison.GreaterOrEqual, 1), new[] { Breaking })));
        Assert.That(Fights.Kinds(spoils.Fly((Fights.Plated, away)).Bots[0]).Skip(1), Is.EqualTo(new[] { LegKind.Fly, LegKind.Load, LegKind.Fly, LegKind.Unload }));
    }

    /// <summary>At the craft its armour is as low, its gun as whole and the drone as near, and it stays: nothing asks its program.</summary>
    [Test]
    public void ABotThatRetreats_Docks_AndItsProgramIsOff()
    {
        var program = Program(Rule("Out", TakeOne, Under(80, SpecPrograms.If(new FactHolds(Fact.AtCraft), new RuleStep[] { new ExitProgram() }), Retreating)));
        var fight = Target with { Guard = null, DroneGun = Fights.Gun(100, 40_000, 100_000), WorkLimit = 400 };
        var trace = fight.Trace((Fights.Plated, program), (Fights.Plated, Flying(Under(95, Breaking))));
        var run = trace.Run;

        var retreat = run.Bots[0].Single(l => l.Kind == LegKind.Retreat);
        Assert.That((retreat.To, retreat.Rock), Is.EqualTo((run.BotPath(0)[0].At, 1)));
        Assert.That(run.BotPath(0)[(int)retreat.End], Is.EqualTo(run.BotPath(0)[0]), "at its dock, and at rest");
        Assert.That(run.Bots[0].Where(l => l.Start >= retreat.End).Select(l => l.Kind), Is.All.EqualTo(LegKind.Docked));
        Assert.That(retreat.End, Is.LessThan(run.WorkTicks), "fixture: the other is still out");
        Assert.That(trace.At(0, retreat.End), Is.EqualTo(new TraceEntry(retreat.End, TraceCause.SwitchedOff, Flown: Maneuver.Retreat, FlownBy: PathOf<SetTactics>(program))));
    }

    [Test]
    public void ABotThatRetreatsWithCargo_PutsItDown_AndStays()
    {
        // Its hold is never full by one heap, and it retreats as soon as it has any.
        var fight = new Fights { Guard = Fights.Idle, Carries = 450_000, Scrap = 300_000, Drones = new[] { new FieldPoint(230_000, 0), new FieldPoint(270_000, 0) } };
        var once = Program(Attack, Gather, Rule("Home", SpecPrograms.If(new CargoFillIs(Comparison.GreaterOrEqual, 1), new[] { Retreating })));
        var run = fight.Fly((Fights.Plated, once));

        Assert.That(Fights.Kinds(run.Bots[0])[^2..], Is.EqualTo(new[] { LegKind.Retreat, LegKind.Unload }));
        Assert.That((run.Landed, run.WorkTicks < fight.WorkLimit), Is.EqualTo((300_000L, true)), "and nobody waits for the scrap only it could carry");
    }

    /// <summary>
    /// A return sends it home and no more: aboard, it is asked again. One full of scrap is out again for the rest, where one that retreated is not.
    /// </summary>
    [Test]
    public void ABotThatReturnsWithCargo_FliesOutAgain()
    {
        var fight = new Fights { Guard = Fights.Idle, Carries = 200_000, Scrap = 400_000 };
        var run = fight.Fly((Fights.Plated, Program(Attack, Gather, Full)));

        Assert.That((run.Bots[0].Count(l => l.Kind == LegKind.Unload), run.Landed), Is.EqualTo((2, 400_000L)));
    }

    /// <summary>
    /// The retreat ends the tick no rule says it. The target was picked long before, and it goes on with that one: the trace finds the pick
    /// through the retreat, or a replay would say that the bot picked it as it turned back.
    /// </summary>
    [Test]
    public void ARetreatCalledOff_GoesOnWithTheTargetItHad()
    {
        var program = Flying(Circling, Between(40, 80, Retreating));
        var fight = Target with { Guard = null, DroneGun = Fights.Gun(60, 200_000, 400_000, ticks: 1), BotGun = Fights.Gun(100, 60_000, 300_000) };
        var trace = fight.Trace((Fights.Plated, program));

        var legs = trace.Run.Bots[0].Take(3).ToList();
        Assert.That(legs.Select(l => (l.Kind, l.Rock, l.Flown)), Is.EqualTo(new (LegKind, int, Maneuver?)[]
        {
            (LegKind.Engage, 1, Maneuver.Circle), (LegKind.Retreat, 1, null), (LegKind.Engage, 1, Maneuver.Circle),
        }));
        Assert.That(legs[1].To, Is.Not.EqualTo(trace.Run.BotPath(0)[0].At), "called off on the way");
        Assert.That(trace.Run.Shots.Where(s => !s.ByDrone && s.At >= legs[1].Start && s.At < legs[1].End), Is.Not.Empty, "it shot on the way");
        var entries = trace.Bots[0].Take(4).ToList();
        Assert.That(entries.Select(e => (e.Cause, e.Rock, e.PickedAt, e.Flown, e.FlownBy)), Is.EqualTo(new (TraceCause, int?, long?, Maneuver?, string?)[]
        {
            (TraceCause.Picked, 1, null, Maneuver.Circle, PathOf<SetTactics>(program)),
            (TraceCause.Kept, 1, 0, Maneuver.Circle, PathOf<SetTactics>(program)),
            (TraceCause.Kept, 1, 0, Maneuver.Retreat, PathOf<SetTactics>(program, 1)),
            (TraceCause.Kept, 1, 0, Maneuver.Circle, PathOf<SetTactics>(program)),
        }));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ARetreat_WinsOverAReturn_WhicheverStandsFirst(bool retreatFirst)
    {
        var both = retreatFirst ? new[] { Retreating, new ReturnToCraft() } : new[] { new ReturnToCraft(), Retreating };
        var fight = Target with { Guard = null, DroneGun = Fights.Gun(100, 40_000, 100_000) };
        var run = fight.Fly((Fights.Plated, Flying(Under(80, both))));

        Assert.That(run.Bots[0].Select(l => l.Kind), Has.None.EqualTo(LegKind.Fly));
        Assert.That(run.Bots[0].Count(l => l.Kind == LegKind.Retreat), Is.EqualTo(1));
        Assert.That(run.WorkTicks, Is.LessThan(fight.WorkLimit), "aboard for good, and nobody else is out");
    }

    [Test]
    public void ABotThatSaysRetreatAboard_NeverLeaves_AndTheReportSaysWhy()
    {
        var program = Flying(Retreating);
        var trace = Target.Trace((Fights.Bare, program), (Fights.Bare, Fights.Attack));

        Assert.That(trace.Run.Bots[0].Select(l => l.Kind), Is.All.EqualTo(LegKind.Docked));
        Assert.That(trace.Run.Report.Where(n => n.Bay == 1), Is.EqualTo(new[] { new RunNote(RunNoteKind.KeptByRetreat, 1) }));
        Assert.That(FieldVessel.Text(new RunNote(RunNoteKind.KeptByRetreat, 1)), Is.EqualTo("HM-K8 NEVER LEFT: RETREAT KEPT IT AT THE CRAFT"));
        Assert.That(trace.Bots[0][0], Is.EqualTo(new TraceEntry(0, TraceCause.SwitchedOff, Flown: Maneuver.Retreat, FlownBy: PathOf<SetTactics>(program))));
        Assert.That(trace.Run.Outcomes[0].Left, Is.False);
    }

    /// <summary>
    /// The first has scrap aboard and is on its way in when the last drone falls to the second. The craft waits for what it carries, and lands it.
    /// </summary>
    [Test]
    public void TheFieldClearedDuringARetreat_StillLandsWhatTheBotCarries()
    {
        var fight = new Fights
        {
            Guard = Fights.Idle, Carries = 300_000, Scrap = 300_000,
        };
        var thief = Program(Gather, Attack, Rule("Home", SpecPrograms.If(new CargoFillIs(Comparison.GreaterOrEqual, 1), new[] { Retreating })));
        var far = Program(Rule("Far", IfNoTarget(new SetTarget(Enemy, new TargetStage[] { new SortBy("distance", SortOrder.High) }))));

        // The other's plate takes up its hold, so what the first carries and could carry is all there is to wait for.
        var bulk = new FittingId("bulk");
        var meanwhile = 0;
        var catalog = fight.Builder().Fitting(WorldBuilder.Armour(bulk, 1_000) with { Volume = 300_000 }).Catalog();
        for (var x = 300_000; x <= 700_000; x += 40_000)
        {
            var run = (fight with { Drones = new[] { new FieldPoint(150_000, 0), new FieldPoint(x, 0) } }).Fly(catalog, (Fights.Plated, thief), (Fights.Bare.With("defense", bulk), far));
            var way = run.Bots[0].Where(l => l.Kind == LegKind.Retreat).ToList();
            meanwhile += run.DroneDownAt(1) > way[0].Start && run.DroneDownAt(1) < way[^1].End ? 1 : 0;
            Assert.That(run.WorkTicks, Is.LessThan(fight.WorkLimit), $"the other at {x}");
            Assert.That(run.LandedBy(0), Is.EqualTo(300_000), $"the other at {x}");
        }

        Assert.That(meanwhile, Is.GreaterThan(0), "fixture: it never fell on the way");
    }

    /// <summary>It is seen by what it can do, and only a gun that reaches a drone of the swarm can do anything to it from out there.</summary>
    [Test]
    public void ADroneSees_ABotOutsideTheRing_ThatHasADroneInItsReach()
    {
        // Its gun reaches 200 m and stands off at 150, where the ring is 120.
        var fight = new Fights { BotGun = Fights.Gun(100, 150_000, 200_000), DroneStrength = Tough, WorkLimit = 200 };
        var run = fight.Fly((Fights.Bare, Flying()));

        var seen = run.Drones[0].First(l => l.Kind == LegKind.Engage).Start;
        Assert.That(Swarm.Guards(run.BotPath(0)[(int)seen].At), Is.False);
        Assert.That(Apart(run, seen), Is.LessThanOrEqualTo(200_000));
        Assert.That(Apart(run, seen - 1), Is.GreaterThan(200_000), "and not a tick before it was in reach");
    }

    [Test]
    public void ABotOutsideTheRing_IsLetGo_AsItsGunBreaks()
    {
        var fight = new Fights
        {
            BotGun = Fights.Gun(100, 150_000, 200_000), DroneGun = Fights.Gun(100, 40_000, 160_000), DroneStrength = Tough, BotStrength = Tough, WorkLimit = 200,
        };
        var run = fight.Fly((Fights.Bare.With("tool", Fights.FragileGun), Flying()));

        var broke = (int)run.Report.Single(n => n.Kind == RunNoteKind.PartBroken).At!.Value;
        Assert.That(Swarm.Guards(run.BotPath(0)[broke].At), Is.False, "fixture: it was shot outside the ring");
        Assert.That(Fights.LegAt(run.Drones[0], broke - 1).Kind, Is.EqualTo(LegKind.Engage));
        Assert.That(Fights.LegAt(run.Drones[0], broke).Kind, Is.EqualTo(LegKind.Patrol));
        Assert.That(Apart(run, broke), Is.LessThanOrEqualTo(200_000), "though the drone is as near as before");
    }

    /// <summary>
    /// Once it is out of the ring and has no drone in its own reach the drone has no target, and its way home is its circle. Every tick of
    /// it, by the rule and from the paths.
    /// </summary>
    [Test]
    public void ABotThatBreaksDistance_IsLetGo_OutsideTheRingAndOutOfItsOwnReach()
    {
        var fight = Target with { Guard = null, DroneGun = Fights.Gun(50, 40_000, 100_000) };
        var run = fight.Fly((Fights.Plated, Flying(Circling, Under(90, Breaking))));

        Assert.That(FightsOf(run).Select(l => l.Flown), Does.Contain(Maneuver.BreakDistance));
        Assert.That(run.Drones[0][^1].Kind, Is.EqualTo(LegKind.Patrol));
        for (var tick = 0; tick < run.WorkTicks; tick++)
        {
            var bot = Fights.LegAt(run.Bots[0], tick);
            var shoots = bot.Kind == LegKind.Engage && Apart(run, tick) <= fight.BotGun.FarRange;
            Assert.That(
                Fights.LegAt(run.Drones[0], tick).Kind == LegKind.Engage, Is.EqualTo(Swarm.Guards(run.BotPath(0)[tick].At) || shoots), $"tick {tick}");
        }
    }

    [Test]
    public void ADroneToldToRetreat_GoesHomeToItsCircle()
    {
        var fight = new Fights { Guard = new[] { GuardRules[0], Rule("Run", Under(1_000, Retreating), Retreating) }, WorkLimit = 200 };
        var run = fight.Fly((Fights.Plated, Fights.Attack));

        Assert.That(run.Drones[0].Where(l => l.Kind != LegKind.Down).Select(l => l.Kind), Is.All.EqualTo(LegKind.Patrol));
    }

    [Test]
    public void AFightWithNoTacticSaid_IsTraced_HeadOnByNobody()
    {
        var trace = Target.Trace((Fights.Bare, Flying()));

        Assert.That(trace.Bots[0].Take(2).Select(e => (e.Cause, e.Flown, e.FlownBy)), Is.EqualTo(new (TraceCause, Maneuver?, string?)[]
        {
            (TraceCause.Picked, Maneuver.HeadOn, null), (TraceCause.Kept, Maneuver.HeadOn, null),
        }));
        Assert.That(trace.Run, Is.EqualTo(Target.Fly((Fights.Bare, Flying()))));
    }

    /// <summary>No swarm flies there, so the flight home is planned as it begins, and the bot stays aboard after it all the same.</summary>
    [Test]
    public void ARetreatWhereNoSwarmFlies_IsAFlightHome_AndTheLast()
    {
        var program = Program(Rule("Out", IfNoTarget(new SetTarget(new TargetKindId("rock"), new[] { Nearest })),
            SpecPrograms.If(new CargoFillIs(Comparison.GreaterOrEqual, 100), new[] { Retreating })));
        var rules = Mixed with { Swarm = null };
        var catalog = Builder(carries: 800_000, cutsPerTick: 100_000).Catalog();
        var run = FieldRun.Of(
            rules, new[] { FieldVessel.RockAt(100, 3_200) }, FieldVessel.MatterMix, 8_000_000, new[] { new CrewMember(FighterBuild, program) }, catalog);

        Assert.That(Fights.Kinds(run.Bots[0]), Is.EqualTo(new[] { LegKind.Fly, LegKind.Cut, LegKind.Fly, LegKind.Unload }));
        Assert.That(run.Landed, Is.EqualTo(800_000));
    }
}
