using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>What the report of a fight says (drone swarm spec, Decision 16): what broke, of whom and when, and who came home.</summary>
public class FightReportTests
{
    private static readonly IReadOnlyDictionary<int, string> Crew = new Dictionary<int, string> { [1] = "HF-B7", [2] = "HF-K2" };

    private static readonly ProgramRule Gather = SwarmVessel.Rule("Gather", SwarmVessel.IfNoTarget(new SetTarget(SwarmVessel.Scrap, new[] { SwarmVessel.Nearest })));

    private static string[] Lines(FieldRun run) => run.Report.Select(n => RunNote.Text(n, Crew)).ToArray();

    [Test]
    public void EveryLineOfAFight_HasItsWords()
    {
        var lines = new[]
        {
            (new RunNote(RunNoteKind.ArmourLost, 1), "HF-B7 LOST ITS ARMOUR"),
            (new RunNote(RunNoteKind.PartBroken, 1, Parts: new[] { SocketKind.Tool }), "HF-B7 LOST ITS WEAPON"),
            (new RunNote(RunNoteKind.PartBroken, 1, Parts: new[] { SocketKind.Sensor }), "HF-B7 LOST ITS SENSOR"),
            (new RunNote(RunNoteKind.PartBroken, 1, Parts: new[] { SocketKind.Power }), "HF-B7 LOST ITS POWER CORE"),
            (new RunNote(RunNoteKind.BotDown, 1, Parts: new[] { SocketKind.Thruster }), "HF-B7 IS DOWN: THRUSTER BROKEN"),
            (new RunNote(RunNoteKind.BotDown, 1, Parts: new[] { SocketKind.Power }), "HF-B7 IS DOWN: POWER CORE BROKEN"),
            (new RunNote(RunNoteKind.DroneDown, 2, Drone: 3), "DRONE 3 IS DOWN: HF-K2"),
            (new RunNote(RunNoteKind.CameHomeBroken, 1, Parts: new[] { SocketKind.Defense }), "HF-B7 CAME HOME WITH BROKEN ARMOUR"),
            (new RunNote(RunNoteKind.CameHomeBroken, 1, Parts: new[] { SocketKind.Tool }), "HF-B7 CAME HOME WITH A BROKEN WEAPON"),
            (new RunNote(RunNoteKind.CameHomeBroken, 1, Parts: new[] { SocketKind.Defense, SocketKind.Tool, SocketKind.Thruster }), "HF-B7 CAME HOME WITH BROKEN ARMOUR, WEAPON AND THRUSTER"),
            (new RunNote(RunNoteKind.EveryBotDown), "EVERY BOT IS DOWN: THE CRAFT CAME HOME EMPTY"),
            (new RunNote(RunNoteKind.EveryBotOutDown), "EVERY BOT THAT LEFT IS DOWN: THE CRAFT CAME HOME WITH NO CARGO"),
            (new RunNote(RunNoteKind.NothingMatched, 1, BotLeg.OpenSpace, Ticks: 9), "HF-B7 WAITED 9 S IN OPEN SPACE: NOTHING MATCHED ITS TARGET"),
            (new RunNote(RunNoteKind.NothingMatched, 1, 0, Ticks: 9), "HF-B7 WAITED 9 S AT THE CRAFT: NOTHING MATCHED ITS TARGET"),
            (new RunNote(RunNoteKind.NothingMatched, 1, 4, Ticks: 9), "HF-B7 WAITED 9 S AT ROCK 4: NOTHING MATCHED ITS TARGET"),
            (new RunNote(RunNoteKind.NeverMatchedAnything, 1), "HF-B7 NEVER LEFT: NOTHING MATCHED ITS TARGET"),
        };

        Assert.That(lines.Select(l => RunNote.Text(l.Item1, Crew)), Is.EqualTo(lines.Select(l => l.Item2)));
    }

    /// <summary>Each line's tick worked out again from the shots: the tick after the one that brought the damage to that strength.</summary>
    [Test]
    public void TheReport_SaysWhatBroke_WhenAndToWhom()
    {
        var run = new Fights { BotStrength = 300, Armour = SwarmVessel.Tough, DroneStrength = 5_000, Scrap = 0 }.Fly((Fights.Plated, Fights.Attack), (Fights.Bare, Fights.Attack));

        long Broke(int bot, long strength) => run.Shots.Where(s => s.ByDrone).First(s => Fights.Hurt(run, bot, s.At + 1) >= strength).At + 1;
        Assert.That(run.Lost, Is.False);
        Assert.That(run.Report.Where(n => n.Bay == 2 && n.Kind is RunNoteKind.PartBroken or RunNoteKind.BotDown).Select(n => (n.Kind, n.At)), Is.EqualTo(new[]
        {
            (RunNoteKind.PartBroken, (long?)Broke(1, 300)), (RunNoteKind.BotDown, Broke(1, 600)),
        }));
        Assert.That(run.Outcomes[1].DownAt, Is.EqualTo(Broke(1, 600)));
        Assert.That(run.Report.Single(n => n.Kind == RunNoteKind.DroneDown), Is.EqualTo(new RunNote(RunNoteKind.DroneDown, 1, At: run.DroneDownAt(0), Drone: 1)));
        Assert.That(Lines(run)[^1], Is.EqualTo("HF-K2 CAME HOME WITH BROKEN WEAPON AND THRUSTER"));
    }

    /// <summary>One shot through everything: the armour, the gun and what felled it, and not a line more.</summary>
    [Test]
    public void OneShot_MayBreakItAll()
    {
        var run = new Fights { BotStrength = 10, Armour = 10, DroneStrength = SwarmVessel.Tough }.Fly((Fights.Plated, Fights.Attack));

        Assert.That(Lines(run), Is.EqualTo(new[]
        {
            "HF-B7 LOST ITS ARMOUR", "HF-B7 LOST ITS WEAPON", "HF-B7 IS DOWN: THRUSTER BROKEN", "EVERY BOT IS DOWN: THE CRAFT CAME HOME EMPTY",
        }));
        Assert.That(run.Report.Take(3).Select(n => n.At), Is.All.EqualTo(run.WorkTicks));
        Assert.That(run.Report[^1].At, Is.Null);
    }

    /// <summary>With rocks in the field too, which a trip that landed them would be told it is short of.</summary>
    [Test]
    public void ALostTrip_SaysSo_AndNothingOfItsHold()
    {
        var run = new Fights { BotStrength = 10, DroneStrength = SwarmVessel.Tough, Carries = 100_000, Cuts = 1, Rocks = new[] { FieldVessel.RockAt(100, 3_200) } }
            .Fly((Fights.Bare, Fights.Attack), (Fights.Bare, Fights.Stay));

        Assert.That(Lines(run)[^1], Is.EqualTo("EVERY BOT THAT LEFT IS DOWN: THE CRAFT CAME HOME WITH NO CARGO"));
        Assert.That(run.Report.Select(n => n.Kind), Is.EquivalentTo(new[]
        {
            RunNoteKind.KeptAtCraft, RunNoteKind.PartBroken, RunNoteKind.BotDown, RunNoteKind.EveryBotOutDown,
        }));
    }

    /// <summary>It waits for scrap where it shot its drone down, which is at no rock and no matter of a rock.</summary>
    [Test]
    public void AWaitInAFight_SpeaksOfNoRock()
    {
        var far = SwarmVessel.Program(
            SwarmVessel.Rule("Near", SwarmVessel.IfNoTarget(new SetTarget(SwarmVessel.Enemy, new TargetStage[] { new WhereNumber("distance", Comparison.LessThan, 240_000), SwarmVessel.Nearest }))));
        var run = new Fights { Guard = Fights.Idle, WorkLimit = 200, Drones = new[] { new FieldPoint(230_000, 0), new FieldPoint(230_000, 300_000) } }.Fly((Fights.Plated, far));

        var wait = run.Report.Single(n => n.Kind == RunNoteKind.NothingMatched);
        Assert.That(wait, Is.EqualTo(new RunNote(RunNoteKind.NothingMatched, 1, BotLeg.OpenSpace, Ticks: 200 - run.DroneDownAt(0)!.Value, At: run.DroneDownAt(0))));
        Assert.That(Lines(run), Has.None.Contains("ROCK"));
    }

    [Test]
    public void AFightWonWhole_SaysOnlyWhoFell()
    {
        var run = new Fights { Guard = Fights.Idle, Carries = 450_000 }.Fly((Fights.Plated, SwarmVessel.Program(SwarmVessel.Attack, Gather)));

        Assert.That(Lines(run), Is.EqualTo(new[] { "DRONE 1 IS DOWN: HF-B7" }));
        Assert.That(run.Landed, Is.EqualTo(200_000));
    }

    [Test]
    public void TwoNotes_AreUnequal_WhereOnlyTheDroneOrThePartsDiffer()
    {
        var note = new RunNote(RunNoteKind.BotDown, 1, Parts: new[] { SocketKind.Power });

        Assert.That(note, Is.EqualTo(new RunNote(RunNoteKind.BotDown, 1, Parts: new[] { SocketKind.Power })));
        Assert.That(note, Is.Not.EqualTo(note with { Parts = new[] { SocketKind.Thruster } }));
        Assert.That(note, Is.Not.EqualTo(note with { Drone = 1 }));
    }
}
