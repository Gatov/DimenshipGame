using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Trips;

/// <summary>What the report of a fight says (drone swarm spec, Decision 16): what broke, of whom and when, and who came home.</summary>
public class FightReportTests
{
    private static readonly IReadOnlyDictionary<int, string> Crew = new Dictionary<int, string> { [1] = "HF-B7", [2] = "HF-K2" };

    private static string[] Lines(FieldRun run) => run.Report.Select(n => RunNoteText.Of(n, Crew)).ToArray();

    [Test]
    public void EveryLineOfAFight_HasItsWords()
    {
        var lines = new[]
        {
            (new RunNote(RunNoteKind.ArmourLost, 1), "HF-B7 LOST ITS ARMOUR"),
            (new RunNote(RunNoteKind.PartBroken, 1, Parts: new[] { PartKind.Tool }), "HF-B7 LOST ITS WEAPON"),
            (new RunNote(RunNoteKind.PartBroken, 1, Parts: new[] { PartKind.Sensor }), "HF-B7 LOST ITS SENSOR"),
            (new RunNote(RunNoteKind.PartBroken, 1, Parts: new[] { PartKind.Power }), "HF-B7 LOST ITS POWER CORE"),
            (new RunNote(RunNoteKind.BotDown, 1, Parts: new[] { PartKind.Thruster }), "HF-B7 IS DOWN: THRUSTER BROKEN"),
            (new RunNote(RunNoteKind.BotDown, 1, Parts: new[] { PartKind.Power }), "HF-B7 IS DOWN: POWER CORE BROKEN"),
            (new RunNote(RunNoteKind.DroneDown, 2, Drone: 3), "DRONE 3 IS DOWN: HF-K2"),
            (new RunNote(RunNoteKind.CameHomeBroken, 1, Parts: new[] { PartKind.Armour }), "HF-B7 CAME HOME WITH BROKEN ARMOUR"),
            (new RunNote(RunNoteKind.PartBroken, 1, Parts: new[] { PartKind.Camouflage }), "HF-B7 LOST ITS CAMOUFLAGE"),
            (new RunNote(RunNoteKind.CameHomeBroken, 1, Parts: new[] { PartKind.Camouflage }), "HF-B7 CAME HOME WITH BROKEN CAMOUFLAGE"),
            (new RunNote(RunNoteKind.CameHomeBroken, 1, Parts: new[] { PartKind.Tool }), "HF-B7 CAME HOME WITH A BROKEN WEAPON"),
            (new RunNote(RunNoteKind.CameHomeBroken, 1, Parts: new[] { PartKind.Armour, PartKind.Tool, PartKind.Thruster }), "HF-B7 CAME HOME WITH BROKEN ARMOUR, WEAPON AND THRUSTER"),
            (new RunNote(RunNoteKind.EveryBotDown), "EVERY BOT IS DOWN: THE CRAFT CAME HOME EMPTY"),
            (new RunNote(RunNoteKind.EveryBotOutDown), "EVERY BOT THAT LEFT IS DOWN: THE CRAFT CAME HOME WITH NO CARGO"),
            (new RunNote(RunNoteKind.NothingMatched, 1, BotLeg.OpenSpace, Ticks: 9), "HF-B7 WAITED 9 S IN OPEN SPACE: NOTHING MATCHED ITS TARGET"),
            (new RunNote(RunNoteKind.NothingMatched, 1, 0, Ticks: 9), "HF-B7 WAITED 9 S AT THE CRAFT: NOTHING MATCHED ITS TARGET"),
            (new RunNote(RunNoteKind.NothingMatched, 1, 4, Ticks: 9), "HF-B7 WAITED 9 S AT ROCK 4: NOTHING MATCHED ITS TARGET"),
            (new RunNote(RunNoteKind.NeverMatchedAnything, 1), "HF-B7 NEVER LEFT: NOTHING MATCHED ITS TARGET"),
        };

        Assert.That(lines.Select(l => RunNoteText.Of(l.Item1, Crew)), Is.EqualTo(lines.Select(l => l.Item2)));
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

    /// <summary>
    /// A bot that left with its gun broken loses its armour. The report tells of the armour, and never of the gun: that was
    /// told by the trip that broke it, and told again it would read as a second loss.
    /// </summary>
    [Test]
    public void AnOldBreak_IsNotReportedAgain()
    {
        var run = new Fights { Armour = 100, WorkLimit = 60, DroneStrength = SwarmVessel.Tough, DroneGun = Fights.Gun(60, 40_000, 80_000), BotStrength = 100_000 }
            .Fly((Fights.Plated.WithBroken("tool"), Fights.Attack));

        Assert.That(run.Outcomes.Single().Left, Is.True, "it flies, so it leaves");
        Assert.That(run.Shots.Any(s => !s.ByDrone), Is.False, "and fires nothing");
        Assert.That(run.Outcomes.Single().Broken, Is.EqualTo(new[] { new BrokenPart("defense", PartKind.Armour) }));
        Assert.That(Lines(run), Is.EqualTo(new[] { "HF-B7 LOST ITS ARMOUR", "RECALLED AT THE WORK LIMIT", "HF-B7 CAME HOME WITH BROKEN ARMOUR" }));
    }

    /// <summary>It can do nothing out there, and one that set off would be down where it stood.</summary>
    [Test]
    public void ABotThatCannotFlyForABreak_StaysAboard_AndTheReportNamesThePart()
    {
        var run = new Fights().Fly((Fights.Bare.WithBroken("thruster"), Fights.Attack), (Fights.Bare.WithBroken("thruster").WithBroken("tool"), Fights.Attack));

        Assert.That(Lines(run), Is.EqualTo(new[] { "HF-B7 STAYED ABOARD: BROKEN THRUSTER", "HF-K2 STAYED ABOARD: BROKEN THRUSTER" }));
        Assert.That(run.Outcomes.Select(o => (o.Left, o.DownAt, o.Broken.Count)), Is.All.EqualTo((false, (long?)null, 0)));
        Assert.That(run.Lost, Is.False);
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

    /// <summary>
    /// No frame that ships has room for two, and content may have one that does. The first plate is gone and the second all but, which
    /// reads as no percent, and the armour is not lost until it breaks. The bot comes home with one word for the two.
    /// </summary>
    [Test]
    public void TwoPlates_AreOneArmour()
    {
        var fight = new Fights { Armour = 1_000, BotStrength = SwarmVessel.Tough, DroneGun = Fights.Gun(1_995, 80_000, 80_000), DroneStrength = 5_000, Scrap = 0 };
        var light = WorldBuilder.Frame('H', volume: 2_000, mass: 1_000);
        var frame = light with { Sockets = light.Sockets.Append(new SocketDefinition("second", SocketKind.Defense)).ToArray() };
        var catalog = fight.Builder().Item(new("heavy"), bot: true, frame: frame).Catalog();
        var build = BotBuilds.Empty(catalog, new("heavy")).With("defense", Fights.Plate).With("second", Fights.Plate);
        build = Fights.Bare.Sockets.Where(s => s.Fitting is not null).Aggregate(build, (b, s) => b.With(s.Socket, s.Fitting));

        var run = fight.Fly(catalog, (build, Fights.Attack));

        var hits = run.Shots.Where(s => s.ByDrone).ToList();
        Assert.That(hits[0].Damage, Is.EqualTo(1_995), "fixture");
        Assert.That(run.Report.Single(n => n.Kind == RunNoteKind.ArmourLost).At, Is.EqualTo(hits[1].At + 1));
        Assert.That(Lines(run)[^1], Is.EqualTo("HF-B7 CAME HOME WITH BROKEN ARMOUR"));
        Assert.That(run.Outcomes[0].Broken.Select(p => p.Socket), Is.EqualTo(new[] { "defense", "second" }), "and which they were is in the outcome");
    }

    /// <summary>A full bot stands over a heap and is shot there: what it held and what it waited for are told as far as its fall.</summary>
    [Test]
    public void ABotShotWhereItStood_IsToldOfUpToItsFall()
    {
        // It leaves the craft for the nearest drone and after that asks for scrap alone.
        var once = SwarmVessel.Program(
            SwarmVessel.Rule("Out", Tests.Programs.SpecPrograms.If(new FactHolds(Fact.AtCraft), new RuleStep[] { new SetTarget(SwarmVessel.Enemy, new[] { SwarmVessel.Nearest }) })),
            SwarmVessel.Gather, SwarmVessel.Rule("Round", SwarmVessel.Circling));
        FieldRun Fly(long scrap, params (BotBuild, FacilityProgram)[] crew) => new Fights { Carries = 200_000, Scrap = scrap, BotStrength = 500, Armour = 1_000, Drones = Fights.TwoNear, DroneGun = Fights.Gun(20, 40_000, 100_000) }
            .Fly(crew);

        var held = Fly(300_000, (Fights.Plated, once), (Fights.Bare, Fights.Stay));
        var full = held.Bots[0].Single(l => l.Kind == LegKind.Load).End;
        Assert.That((held.Lost, held.DroneDownAt(1)), Is.EqualTo((true, (long?)null)), "fixture");
        var note = held.Report.Single(n => n.Kind == RunNoteKind.HeldCargo);
        Assert.That((note.At, note.Ticks), Is.EqualTo(((long?)full, held.Outcomes[0].DownAt!.Value - full)));

        // Another comes for whatever the first has scratched, when the drones are all after the first already, so the trip does not end with
        // its fall and the wait with the trip.
        var second = SwarmVessel.Program(SwarmVessel.Rule("Hurt", SwarmVessel.IfNoTarget(
            new SetTarget(SwarmVessel.Enemy, new TargetStage[] { new WhereNumber("strength", Comparison.LessThan, 1_000), SwarmVessel.Nearest }))));
        var waited = Fly(0, (Fights.Plated, once), (Fights.Plated, second));
        Assert.That(waited.Outcomes[0].DownAt, Is.LessThan(waited.WorkTicks), "fixture");
        var wait = waited.Report.Single(n => n.Kind == RunNoteKind.NothingMatched && n.Bay == 1);
        Assert.That((wait.At, wait.Ticks), Is.EqualTo((waited.DroneDownAt(0), waited.Outcomes[0].DownAt!.Value - waited.DroneDownAt(0)!.Value)));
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
        var run = new Fights { Guard = Fights.Idle, Carries = 450_000 }.Fly((Fights.Plated, SwarmVessel.Program(SwarmVessel.Attack, SwarmVessel.Gather)));

        Assert.That(Lines(run), Is.EqualTo(new[] { "DRONE 1 IS DOWN: HF-B7" }));
        Assert.That(run.Landed, Is.EqualTo(200_000));
    }

    [Test]
    public void TwoNotes_AreUnequal_WhereOnlyTheDroneOrThePartsDiffer()
    {
        var note = new RunNote(RunNoteKind.BotDown, 1, Parts: new[] { PartKind.Power });

        Assert.That(note, Is.EqualTo(new RunNote(RunNoteKind.BotDown, 1, Parts: new[] { PartKind.Power })));
        Assert.That(note, Is.Not.EqualTo(note with { Parts = new[] { PartKind.Thruster } }));
        Assert.That(note, Is.Not.EqualTo(note with { Drone = 1 }));
    }
}
