using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Trips;

/// <summary>How a trip to a swarm ends (drone swarm spec, Decisions 6 and 15), and what the run says became of its crew.</summary>
public class FightEndingTests
{
    private static readonly long Limit = SwarmVessel.Field.WorkLimit;

    [Test]
    public void AClearedField_EndsIt()
    {
        var run = new Fights { Guard = Fights.Idle, Scrap = 0 }.Fly((Fights.Bare, Fights.Attack));

        var home = run.Bots[0].First(l => l.Kind == LegKind.Fly);
        Assert.That((home.Start, home.Rock), Is.EqualTo((run.DroneDownAt(0)!.Value, 0)), "the tick the last drone is down");
        Assert.That(run.WorkTicks, Is.LessThan(Limit));
        Assert.That((run.Lost, run.ComesHome(0)), Is.EqualTo((false, true)));
        Assert.That(run.Outcomes[0], Is.EqualTo(new BotOutcome(true, null, Array.Empty<BrokenPart>())));
    }

    [Test]
    public void ACrewHomeForGood_EndsIt()
    {
        var once = SwarmVessel.Program(SwarmVessel.FighterRules[0], SwarmVessel.Attack);
        var run = new Fights { DroneStrength = SwarmVessel.Tough }.Fly((Fights.Plated, once));

        Assert.That(run.WorkTicks, Is.LessThan(Limit));
        Assert.That(run.DroneDownAt(0), Is.Null);
        Assert.That(run.Lost, Is.False);
    }

    [Test]
    public void EveryBotDown_EndsItAtOnce_AndLosesThemAll()
    {
        var run = new Fights { BotStrength = 100, DroneStrength = SwarmVessel.Tough }.Fly((Fights.Bare, Fights.Attack), (Fights.Bare, Fights.Attack));

        Assert.That(run.WorkTicks, Is.EqualTo(run.Outcomes.Max(o => o.DownAt)));
        Assert.That((run.Lost, run.ComesHome(0), run.ComesHome(1), run.Landed), Is.EqualTo((true, false, false, 0L)));
        Assert.That(run.Outcomes.Select(o => o.Broken.Select(b => b.Socket)), Is.All.EqualTo(new[] { "tool", "thruster" }));
    }

    /// <summary>One bot and one drone with one gun, so the last of each falls on one tick. Who was left standing is all that is asked.</summary>
    [Test]
    public void TheLastBotAndTheLastDrone_FallingTogether_IsALostTrip()
    {
        var run = Fights.Even.Fly((Fights.Plated, Fights.Attack));

        Assert.That((run.Lost, run.WorkTicks), Is.EqualTo((true, run.DroneDownAt(0)!.Value)));
    }

    [Test]
    public void OneSurvivor_BringsEverybodyHome()
    {
        var run = new Fights { BotStrength = 100, Armour = SwarmVessel.Tough, Scrap = 0 }.Fly((Fights.Bare, Fights.Attack), (Fights.Plated, Fights.Attack));

        Assert.That(run.Outcomes.Select(o => o.DownAt is not null), Is.EqualTo(new[] { true, false }));
        Assert.That((run.Lost, run.ComesHome(0), run.ComesHome(1)), Is.EqualTo((false, true, true)));
        Assert.That(run.BotPath(1)[^1].IsAtRestAt(FieldRun.Dock(2)), Is.True);
        Assert.That(run.Bots[0][^1].Kind, Is.EqualTo(LegKind.Down), "the craft gathers it, and the run does not fly it home");
    }

    /// <summary>It is recalled as the others fall and stays where it is, and nothing waits for a bot that was never out.</summary>
    [Test]
    public void ABotThatNeverLeft_ComesHomeFromALostTrip()
    {
        var trace = new Fights { BotStrength = 100, DroneStrength = SwarmVessel.Tough }.Trace((Fights.Bare, Fights.Attack), (Fights.Bare, Fights.Stay));

        var run = trace.Run;
        Assert.That((run.Lost, run.ComesHome(0), run.ComesHome(1)), Is.EqualTo((true, false, true)));
        Assert.That(run.Outcomes[1], Is.EqualTo(new BotOutcome(false, null, Array.Empty<BrokenPart>())));
        Assert.That(run.WorkTicks, Is.EqualTo(run.Outcomes[0].DownAt));
        Assert.That((trace.Bots[1][^1].Cause, trace.Bots[1][^1].Recall), Is.EqualTo((TraceCause.Recalled, RecallCause.AllDown)));
    }

    /// <summary>The last of them falls on the very tick the time is up, which would otherwise be said to have recalled the one aboard.</summary>
    [Test]
    public void ACrewThatFallsAsTheLimitIsReached_IsRecalledForItsFall()
    {
        Fights Fight(long limit) => new() { BotStrength = 100, DroneStrength = SwarmVessel.Tough, WorkLimit = limit };
        var crew = new[] { (Fights.Bare, Fights.Attack), (Fights.Bare, Fights.Stay) };
        var fell = Fight(Limit).Fly(crew).Outcomes[0].DownAt!.Value;

        var trace = Fight(fell).Trace(crew);
        Assert.That(trace.Run.Outcomes[0].DownAt, Is.EqualTo(fell), "fixture");
        Assert.That(trace.Bots[1][^1].Recall, Is.EqualTo(RecallCause.AllDown));
        Assert.That(trace.Run.Report.Select(n => n.Kind), Has.None.EqualTo(RunNoteKind.WorkLimit));
    }

    /// <summary>
    /// The recall is no truce. The slow drone's shots follow a bot until it is out of the ring, and one with little left goes
    /// down on its way home, after the recall that was for another reason.
    /// </summary>
    [Test]
    public void TheWorkLimit_RecallsUnderFire()
    {
        var limit = 0L;
        FieldRun run;
        do
        {
            // The first limit at which the crew is recalled with a shot still to come that is enough.
            limit++;
            run = new Fights { BotStrength = 200, DroneStrength = SwarmVessel.Tough, WorkLimit = limit }.Fly((Fights.Bare, Fights.Attack));
        }
        while (!run.Lost && limit < Limit);

        Assert.That(run.Lost, Is.True, "fixture: every recall came in time");
        Assert.That(run.Bots[0][^1].Kind, Is.EqualTo(LegKind.Fly), "it was on its way");
        Assert.That(run.Outcomes[0].DownAt, Is.GreaterThan(limit).And.EqualTo(run.WorkTicks));
    }

    [Test]
    public void ATripNobodyLeftOn_LosesNobody()
    {
        var run = new Fights().Fly((Fights.Bare, Fights.Stay));

        Assert.That((run.WorkTicks, run.Lost, run.ComesHome(0)), Is.EqualTo((0L, false, true)));
    }
}
