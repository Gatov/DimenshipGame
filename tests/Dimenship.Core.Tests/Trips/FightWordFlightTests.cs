using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Tests.Programs;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using NUnit.Framework;
using static Dimenship.Core.Tests.Simulation.SwarmVessel;

namespace Dimenship.Core.Tests.Trips;

/// <summary>
/// The words of a fight as a trip answers them (fighter programs spec, Decisions 8, 9 and 22): whom a flier aims at, whether there is any of a
/// thing, how far the target is, and letting it go. Each is held to what the run's own legs and paths say, tick by tick, and none to who wins.
/// </summary>
public class FightWordFlightTests
{
    private static readonly RuleStep Away = new SetTactics(new TacticId("break_distance"));
    private static readonly RuleStep TakeOne = IfNoTarget(new SetTarget(Enemy, new[] { Nearest }));
    private static readonly RuleStep Drop = new DropTarget();

    /// <summary>Two bots and a drone that shoot at one another all through and hardly hurt.</summary>
    private static readonly Fights Long = new()
    {
        BotGun = Weapon(60_000), DroneGun = Weapon(40_000), BotStrength = Tough, DroneStrength = Tough, WorkLimit = 200, Drones = Fights.TwoNear,
    };

    private static RuleStep If(RuleCondition condition, params RuleStep[] then) => SpecPrograms.If(condition, then);

    private static RuleStep IfAny(TargetKindId kind, TargetStage[] where, params RuleStep[] then) => If(new AnyMatches(kind, where), then);

    private static RuleStep Farther(long than, params RuleStep[] then) => If(new TargetDistanceIs(Comparison.GreaterThan, than), then);

    private static TargetStage Aims(string at) => new WhereTag("aims", Comparison.Equal, at);

    /// <summary>The number of the enemy a flier has as it flies this tick, or 0.</summary>
    private static int EnemyAt(IReadOnlyList<BotLeg> legs, int tick) =>
        tick >= 0 && legs.FirstOrDefault(l => l.Start <= tick && tick < l.End) is { Kind: LegKind.Engage } leg ? leg.Rock : 0;

    /// <summary>
    /// A bot reads of a drone whom it turned to on the tick before, since the bots decide first. The one that asks flies off while the drone reads
    /// as asked and goes round it at every other time, so its legs say what it read.
    /// </summary>
    [TestCase("this", 0)]
    [TestCase("friend", 1)]
    [TestCase("nobody", 0)]
    public void ADroneAims_AtThis_AtAFriend_OrAtNobody(string asked, int asker)
    {
        var fight = Long with { Drones = Fights.OneDrone, Guard = new[] { Rule("Guard", IfNoTarget(new SetTarget(Enemy, new[] { Nearest })), Circling), Rule("Home", IfNoTarget(new ReturnToCraft())) } };
        var asks = Program(Rule("Fly", TakeOne, Circling, IfAny(Enemy, new[] { Aims(asked) }, Away)));
        var run = fight.Fly((Fights.Bare, asker == 0 ? asks : Fights.Attack), (Fights.Bare, asker == 0 ? Fights.Attack : asks));

        var read = new HashSet<string>();
        for (var tick = 0; tick < fight.WorkLimit; tick++)
        {
            var aims = EnemyAt(run.Drones[0], tick - 1) is var at && at == 0 ? "nobody" : at == asker + 1 ? "this" : "friend";
            read.Add(aims);
            Assert.That(
                Fights.LegAt(run.Bots[asker], tick).Flown, Is.EqualTo(aims == asked ? Maneuver.BreakDistance : Maneuver.Circle), $"tick {tick}, {aims}");
        }

        Assert.That(read, Does.Contain(asked), "fixture: it was never so");
    }

    /// <summary>To a drone the word reads the other way round: whom a bot has as its target on this very tick.</summary>
    [Test]
    public void ABotAims_AsADroneReadsIt()
    {
        var fight = Long with { Guard = new[] { GuardRules[0], Rule("Fly", Circling, IfAny(Enemy, new[] { Aims("this") }, Away)), GuardRules[2] } };
        var second = Program(Rule("Attack", IfNoTarget(new SetTarget(Enemy, new[] { new SortBy("distance", SortOrder.High) })), Circling));
        var run = fight.Fly((Fights.Bare, second));

        var told = new HashSet<Maneuver?>();
        for (var drone = 0; drone < 2; drone++)
        {
            foreach (var tick in Enumerable.Range(0, (int)fight.WorkLimit).Where(t => EnemyAt(run.Drones[drone], t) > 0))
            {
                var flown = Fights.LegAt(run.Drones[drone], tick).Flown;
                told.Add(flown);
                Assert.That(flown, Is.EqualTo(EnemyAt(run.Bots[0], tick) == drone + 1 ? Maneuver.BreakDistance : Maneuver.Circle), $"drone {drone + 1}, tick {tick}");
            }
        }

        Assert.That(told, Has.Count.EqualTo(2), "fixture: one aimed at and one not");
    }

    /// <summary>One drone near and another that is after this bot are not one drone near that is after it.</summary>
    [Test]
    public void IfAny_IsOfOneThing_ThatPassesEveryWhere()
    {
        var fight = Long with { Drones = Fights.OneDrone };
        TargetStage[] where = { Aims("this"), new WhereNumber("distance", Comparison.LessThan, 70_000) };
        var run = fight.Fly((Fights.Bare, Program(Rule("Fly", TakeOne, Circling, IfAny(Enemy, where, Away)))));

        var both = 0;
        for (var tick = 0; tick < fight.WorkLimit; tick++)
        {
            var near = run.BotPath(0)[tick].At.DistanceTo(run.DronePath(0)[tick].At) < 70_000;
            var holds = near && EnemyAt(run.Drones[0], tick - 1) == 1;
            both += holds ? 1 : 0;
            Assert.That(Fights.LegAt(run.Bots[0], tick).Flown, Is.EqualTo(holds ? Maneuver.BreakDistance : Maneuver.Circle), $"tick {tick}");
        }

        Assert.That(both, Is.InRange(1, fight.WorkLimit - 1));
    }

    /// <summary>Scrap that a bot has no hold for is no scrap to it, as a target line finds none: told that there is some it would fly off for nothing.</summary>
    [TestCase(200_000, true)]
    [TestCase(0, false)]
    public void IfAnyScrap_IsWhatThisBotCouldTake(long carries, bool finds)
    {
        var fight = new Fights { Guard = Fights.Idle, Carries = carries, Drones = Fights.TwoNear, WorkLimit = 300 };
        var run = fight.Fly((Fights.Plated, Program(Rule("Fly", TakeOne, Circling, IfAny(Scrap, Array.Empty<TargetStage>(), Away)))));

        var fell = run.DroneDownAt(0) ?? run.DroneDownAt(1);
        Assert.That(fell, Is.Not.Null, "fixture: one fell");
        var after = run.Bots[0].Where(l => l.Kind == LegKind.Engage && l.Start >= fell).Select(l => l.Flown).ToList();
        Assert.That(after, Is.Not.Empty);
        Assert.That(after, finds ? Is.All.EqualTo(Maneuver.BreakDistance) : Is.All.EqualTo(Maneuver.Circle));
        Assert.That(run.Bots[0].Where(l => l.Kind == LegKind.Engage && l.End <= fell).Select(l => l.Flown), Is.All.EqualTo(Maneuver.Circle));
    }

    [Test]
    public void TargetDistance_IsFromTheFlierToItsTarget_AsTheTickBegins()
    {
        var fight = Long with { Drones = Fights.OneDrone };
        var run = fight.Fly((Fights.Bare, Program(Rule("Fly", TakeOne, Circling, Farther(90_000, new SetTactics(new TacticId("head_on")))))));

        for (var tick = 0; tick < fight.WorkLimit; tick++)
        {
            var far = run.BotPath(0)[tick].At.DistanceTo(run.DronePath(0)[tick].At) > 90_000;
            Assert.That(Fights.LegAt(run.Bots[0], tick).Flown, Is.EqualTo(far ? Maneuver.HeadOn : Maneuver.Circle), $"tick {tick}");
        }
    }

    /// <summary>
    /// The guard of the spec's LET GO: a target past the limit is dropped, and the nearest taken in its place in the same tick, so no tick goes by
    /// with nobody. The first bot draws it and flies off, and the second is there.
    /// </summary>
    [Test]
    public void ADroneWithALimit_LetsGoOfABotThatGotAway_AndTakesTheNearer()
    {
        const long limit = 70_000;
        var pick = IfNoTarget(new SetTarget(Enemy, new[] { Nearest }));
        var fight = Long with
        {
            Drones = Fights.OneDrone, WorkLimit = 300,
            Guard = new[] { Rule("Let go", Farther(limit, Drop)), Rule("Guard", pick, Circling), GuardRules[2] },
        };
        var run = fight.Fly(
            (Fights.Bare, Program(Rule("Fly", TakeOne, Circling, IfAny(Enemy, new[] { Aims("this") }, Away)))), (Fights.Bare, Fights.Attack));

        var changes = 0;
        for (var tick = 1; tick < fight.WorkLimit; tick++)
        {
            var before = EnemyAt(run.Drones[0], tick - 1);
            var now = EnemyAt(run.Drones[0], tick);
            if (before == 0 || now == 0)
            {
                continue;
            }

            long From(int bot) => run.BotPath(bot - 1)[tick].At.DistanceTo(run.DronePath(0)[tick].At);
            Assert.That(now, Is.EqualTo(From(before) > limit ? From(1) <= From(2) ? 1 : 2 : before), $"tick {tick}");
            changes += now != before ? 1 : 0;
        }

        Assert.That(changes, Is.GreaterThan(0), "fixture: it never had to");
    }

    /// <summary>Dropped and picked again, the same drone is the same fight: a leg a tick would be a lane of slivers and a report nobody reads.</summary>
    [Test]
    public void ABotThatDropsAndPicksTheSameDroneEveryTick_FliesOneFight()
    {
        var fight = Long with { Drones = Fights.OneDrone };
        var plain = fight.Fly((Fights.Bare, Program(Rule("Fly", TakeOne, Circling))));
        var trace = fight.Trace((Fights.Bare, Program(Rule("Fly", Drop, TakeOne, Circling))));

        Assert.That(trace.Run.Bots[0], Is.EqualTo(plain.Bots[0]));
        Assert.That(trace.Bots[0].Count(e => e.Cause == TraceCause.Picked), Is.EqualTo(2), "the first of them dropped nothing");
        Assert.That(trace.Run, Is.EqualTo(fight.Fly((Fights.Bare, Program(Rule("Fly", Drop, TakeOne, Circling))))), "traced and not, one trip");
    }

    /// <summary>A pick below overwrites a drop, and a drop below a pick is not overwritten: the run is like statements.</summary>
    [Test]
    public void ABotThatDropsWhatItPicks_NeverLeaves_AndTheReportSaysWhy()
    {
        var run = Long.Fly((Fights.Bare, Program(Rule("Fly", TakeOne, Drop))), (Fights.Bare, Fights.Attack));

        Assert.That(run.Bots[0].Select(l => l.Kind), Is.All.EqualTo(LegKind.Docked));
        Assert.That(run.Report.Where(n => n.Bay == 1), Is.EqualTo(new[] { new RunNote(RunNoteKind.DroppedEveryTarget, 1) }));
        Assert.That(FieldVessel.Text(new RunNote(RunNoteKind.DroppedEveryTarget, 1)), Is.EqualTo("HM-K8 NEVER LEFT: ITS PROGRAM DROPPED EVERY TARGET IT PICKED"));
    }

    /// <summary>With no target there is nothing to drop, and the way home a rule above set stands.</summary>
    [Test]
    public void ADropWithNoTarget_DoesNothing()
    {
        var program = Program(Rule("Home", new ReturnToCraft(), Drop));

        Assert.That(Long.Fly((Fights.Bare, program), (Fights.Bare, Fights.Attack)), Is.EqualTo(
            Long.Fly((Fights.Bare, Program(Rule("Home", new ReturnToCraft()))), (Fights.Bare, Fights.Attack))));
    }

    /// <summary>What it has left of its strength, tick by tick: asked by <c>armour</c>, the word a bot asks by.</summary>
    [Test]
    public void ADronesArmour_IsTheShareOfItsStrengthLeft()
    {
        var fight = new Fights
        {
            Guard = new[] { GuardRules[0], Rule("Fly", Circling, If(new ArmourIs(Comparison.LessThan, 60), Away)), GuardRules[2] },
            Armour = Tough, DroneStrength = 1_000, BotGun = Fights.Gun(100, 60_000, 120_000), DroneGun = Fights.Gun(1), WorkLimit = 200,
        };
        var run = fight.Fly((Fights.Plated, Fights.Attack));

        var hurt = 0;
        foreach (var tick in Enumerable.Range(0, (int)(run.DroneDownAt(0) ?? fight.WorkLimit)).Where(t => EnemyAt(run.Drones[0], t) > 0))
        {
            var left = 1_000 - run.Shots.Where(s => !s.ByDrone && s.At < tick).Sum(s => s.Damage);
            hurt += left < 600 ? 1 : 0;
            Assert.That(Fights.LegAt(run.Drones[0], tick).Flown, Is.EqualTo(left < 600 ? Maneuver.BreakDistance : Maneuver.Circle), $"tick {tick}, {left} left");
        }

        Assert.That(hurt, Is.GreaterThan(0));
    }

    // --- the trace

    private static string PathOf<T>(FacilityProgram program, int nth = 0)
        where T : RuleStep => ProgramPath.All(program.Rules).Where(s => s.Step is T).ElementAt(nth).Path;

    [Test]
    public void APickAfterADrop_SaysWhatWasDroppedAndByWhichLine()
    {
        var program = Program(Rule("Let go", Farther(75_000, Drop)), Rule("Fly", TakeOne, Circling));
        var fight = Long with { Drones = new FieldPoint[] { new(180_000, 0), new(280_000, 0) }, WorkLimit = 400 };
        var trace = fight.Trace((Fights.Bare, program));

        var picks = trace.Bots[0].Where(e => e.Cause == TraceCause.Picked).ToList();
        Assert.That(picks[0].Dropped, Is.Null, "it had none before");
        Assert.That(picks.Count, Is.GreaterThan(1), "fixture: it never let one go");
        Assert.That(picks.Skip(1).Select(e => e.Dropped!.By), Is.All.EqualTo(PathOf<DropTarget>(program)));
        for (var i = 1; i < picks.Count; i++)
        {
            Assert.That((picks[i].Dropped!.Kind, picks[i].Dropped!.Number), Is.EqualTo((Enemy, picks[i - 1].Rock)), $"pick {i}");
        }

        Assert.That(trace.Run, Is.EqualTo(fight.Fly((Fights.Bare, program))));
    }

    /// <summary>
    /// The tick after there is nothing to drop, and the bot still has nobody for that reason: a trace that said only that it has no target line would
    /// send the player to the wrong rule.
    /// </summary>
    [Test]
    public void ADropWithNoPickAfterIt_IsWhatStands_UntilThereIsAPick()
    {
        var program = Program(
            Rule("Out", If(new FactHolds(Fact.AtCraft), new SetTarget(Enemy, new[] { Nearest })), Circling), Rule("Let go", If(new TargetDistanceIs(Comparison.LessThan, 90_000), Drop)));
        var trace = (Long with { Drones = Fights.OneDrone }).Trace((Fights.Bare, program));

        var after = trace.Bots[0].SkipWhile(e => e.Cause != TraceCause.NoTargetLine).ToList();
        Assert.That(after.Select(e => e.Cause), Is.EqualTo(new[] { TraceCause.NoTargetLine, TraceCause.Recalled }));
        Assert.That(after[0].Dropped, Is.EqualTo(new DroppedTarget(Enemy, 1, PathOf<DropTarget>(program))));
        Assert.That(after[1].Dropped, Is.Null);
    }

    // --- what a find asks

    [Test]
    public void ScrapIsLanded_OnlyByABotThatLoadedSomeAndDocked()
    {
        var spoils = new Fights { Guard = Fights.Idle, Carries = 200_000 };
        var gathers = Program(Gatherers);

        Assert.That(spoils.Fly((Fights.Plated, gathers)).LandedScrap, Is.True);
        Assert.That((spoils with { Scrap = 0 }).Fly((Fights.Plated, gathers)).LandedScrap, Is.False, "they left none");
        Assert.That((spoils with { Carries = 0 }).Fly((Fights.Plated, gathers)).LandedScrap, Is.False, "it has no hold");
        Assert.That(spoils.Fly((Fights.Plated, Fights.Attack)).LandedScrap, Is.False, "it never went for it");
        Assert.That(spoils.Fly((Fights.Bare, Fights.Stay)).LandedScrap, Is.False);
    }

    /// <summary>Rock is landed there and no word with it: what is learned is learned from a drone.</summary>
    [Test]
    public void RocksBesideASwarm_AreNoScrap()
    {
        var fight = new Fights
        {
            Guard = Fights.Idle, Carries = 800_000, Cuts = 100_000, Rocks = new[] { FieldVessel.RockAt(100, 800) }, Hold = 800_000, Drones = new FieldPoint[] { new(400_000, 0) },
        };
        var run = fight.Fly((Fights.Plated, Program(Rule("Cut", IfNoTarget(new SetTarget(new TargetKindId("rock"), new[] { Nearest })), Full.Body[0]))));

        Assert.That((run.Landed, run.LandedScrap), Is.EqualTo((800_000L, false)));
    }
}
