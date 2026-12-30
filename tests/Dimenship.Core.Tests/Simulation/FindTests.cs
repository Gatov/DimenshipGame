using System.Text.Json.Nodes;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Programs;
using Dimenship.Core.Tests.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// What a vessel finds in the program of drones it beat (fighter programs spec, Decision 20): when, what it opens, and that until then no command, no list and no
/// save has it. The fights are a test's own, of drones that stand still, so nothing here leans on who wins one.
/// </summary>
public class FindTests
{
    private static readonly StratumId Wreck = new("wreck");
    private static readonly ProgramId Started = new("fighter");
    private static readonly ProgramId Dodge = new("dodge");
    private static readonly FindId Circle = ProgramFinds.Of(new TacticId("circle"));
    private static readonly FindId Aims = ProgramFinds.Of(SwarmVessel.Enemy, "aims");

    private static readonly RuleStep IfAimed = new Branch(
        new AnyMatches(SwarmVessel.Enemy, new[] { new WhereTag("aims", Comparison.Equal, SwarmRules.AimsAtThis) }), new[] { SwarmVessel.Circling }, null);

    /// <summary>Drones that use a tactic, a tag and a word, and never fly or shoot: they take no target.</summary>
    private static readonly ProgramRule[] Teaching = { SwarmVessel.Rule("Teach", IfAimed) };

    private static readonly FieldRules Winnable = new Fights { Guard = Fights.Idle, Carries = 450_000, Scrap = 300_000 }.Rules;

    private static WorldBuilder Builder(ProgramRule[]? guard = null, ProgramRule[]? crew = null, FieldRules? field = null, bool locks = true, long strength = SwarmVessel.Tough)
    {
        var builder = SwarmVessel.Builder(guard ?? Teaching, carries: 450_000, weapon: Fights.Gun(100), strength: strength)
            .ToFind("circle", "aims")
            .Program(SwarmVessel.Program(crew ?? SwarmVessel.Gatherers) with { Id = Started, Label = "Fighter" })
            .Program(SwarmVessel.Program(SwarmVessel.Rule("Dodge", SwarmVessel.Circling)) with { Id = Dodge, Label = "Dodge" })
            .Storage(WorldBuilder.Hold)
            .Storage(FieldVessel.PadHold)
            .Storage(FieldVessel.Hangar, StorageArchetype.FullHold, new ItemAmount(SwarmVessel.Fighter, 2_000))
            .Producer(
                FieldVessel.Pad, FacilityType.MissionDock, null, storage: FieldVessel.PadHold, craftHold: 8_000_000, hangar: FieldVessel.Hangar, craftBays: 2)
            .Stratum(Wreck, MissionKind.Scavenging, SwarmVessel.Combat.Purpose, FieldVessel.MatterMix, FieldVessel.Transit, field ?? Winnable, botLimit: 2);
        return locks ? builder.StoryLocks() : builder;
    }

    private static SimulationEngine Fought(WorldBuilder builder, long ticks = 2_000)
    {
        var engine = builder.Engine();
        Launches.Send(engine, FieldVessel.Pad, Wreck, 2);
        engine.Advance(ticks);
        return engine;
    }

    private static string Reason(CommandResult result) => (result as CommandRefused)?.Reason ?? "accepted";

    [Test]
    public void WhatHasToBeFound_IsWhatContentMarks_AndTheWords_OfThoseASwarmUses()
    {
        var all = SwarmVessel.Rule("All", IfAimed,
            SpecPrograms.If(new TargetDistanceIs(Comparison.GreaterThan, 90_000), new RuleStep[] { new DropTarget() }));

        Assert.That(ProgramFinds.All(Builder(new[] { all }).Catalog()), Is.EqualTo(new[] { Circle, Aims, ProgramFinds.IfAny, ProgramFinds.TargetDistance, ProgramFinds.DropTarget }));
        Assert.That(ProgramFinds.All(Builder().Catalog()), Is.EqualTo(new[] { Circle, Aims, ProgramFinds.IfAny }), "nothing could open the other two");
        Assert.That(ProgramFinds.All(Builder(Fights.Idle).Catalog()), Is.Empty);
    }

    /// <summary>The number is a word of its own: the tactic may be said before it, and a swarm that only circles teaches no number.</summary>
    [Test]
    public void ANumberOnATactic_HasToBeFound_ApartFromTheTactic()
    {
        var numbered = new SetTactics(new TacticId("circle"), 110);
        var catalog = Builder(new[] { SwarmVessel.Rule("Teach", numbered) }).Catalog();

        Assert.That(ProgramFinds.All(catalog), Is.EqualTo(new[] { Circle, ProgramFinds.TacticRange }));
        Assert.That(ProgramFinds.UsedBy(new[] { SwarmVessel.Rule("A", SwarmVessel.Circling) }, catalog), Is.EqualTo(new[] { Circle }));
        Assert.That(ProgramFinds.Lacking(new[] { SwarmVessel.Rule("A", numbered) }, new[] { Circle }, catalog), Is.EqualTo(new[] { ProgramFinds.TacticRange }));
        Assert.That(
            ProgramFinds.Refusal(ProgramFinds.TacticRange, catalog),
            Is.EqualTo("'at % of best range' has not been found yet. Beat drones that use it and bring their scrap home."));
        Assert.That(ProgramFinds.All(Builder().Catalog()), Does.Not.Contain(ProgramFinds.TacticRange));
    }

    [Test]
    public void AProgram_UsesWhatItSaysAnywhere_InTheCatalogsOrder_EachOnce()
    {
        var catalog = Builder().Catalog();
        var rules = new[] { SwarmVessel.Rule("A", IfAimed), SwarmVessel.Rule("B", IfAimed, SwarmVessel.Circling) };

        Assert.That(ProgramFinds.UsedBy(rules, catalog), Is.EqualTo(new[] { Circle, Aims, ProgramFinds.IfAny }));
        Assert.That(ProgramFinds.Lacking(rules, new[] { Aims }, catalog), Is.EqualTo(new[] { Circle, ProgramFinds.IfAny }));
        Assert.That(ProgramFinds.UsedBy(SwarmVessel.FighterRules, catalog), Is.Empty, "what a fighter starts on is anybody's to say");
        Assert.That(ProgramFinds.UsedBy(rules, catalog).Select(id => ProgramFinds.Label(id, catalog)), Is.EqualTo(new[] { "circle", "aims", "if any" }));
    }

    [Test]
    public void AFightThatBroughtScrapHome_FindsWhatTheDronesUsed_AndOnlyThen()
    {
        var engine = Fought(Builder(), 0);
        var before = 0;
        while (engine.State.Missions.Missions.Single().IsUnderWay)
        {
            Assert.That(engine.Snapshot.Finds, Is.Empty, "nothing is known of it while the craft is away");
            engine.Advance(1);
            Assert.That(++before, Is.LessThan(5_000), "fixture");
        }

        var trip = engine.Snapshot.Missions.Single();
        Assert.That(trip.Run!.LandedScrap, Is.True, "fixture");
        Assert.That(engine.Snapshot.Finds, Is.EqualTo(new[] { Circle, Aims, ProgramFinds.IfAny }));
        Assert.That(trip.Finds, Is.EqualTo(engine.Snapshot.Finds));
        Assert.That(RunNoteText.Found(trip.Finds, engine.Catalog), Is.EqualTo("FOUND IN THE DRONES' PROGRAM: CIRCLE, AIMS, IF ANY"));
    }

    [Test]
    public void ASecondFight_FindsNothingTwice()
    {
        var engine = Fought(Builder());
        Launches.Send(engine, FieldVessel.Pad, Wreck, 2);
        engine.Advance(2_000);

        Assert.That(engine.Snapshot.Missions.Select(m => m.Run!.LandedScrap), Is.EqualTo(new[] { true, true }), "fixture");
        Assert.That(engine.State.Finds, Has.Count.EqualTo(3));
        Assert.That(engine.Snapshot.Missions[^1].Finds, Is.Empty);
    }

    [Test]
    public void AFightWithNoScrap_FindsNothing()
    {
        var engine = Fought(Builder(crew: new[] { SwarmVessel.Attack }));

        var trip = engine.Snapshot.Missions.Single();
        Assert.That((trip.Phase, trip.Run!.Drones.Select((_, i) => trip.Run.DroneDownAt(i) is not null).Any(d => d)), Is.EqualTo((MissionPhase.Delivered, true)), "fixture");
        Assert.That(engine.State.Finds, Is.Empty);
    }

    [Test]
    public void ALostFight_FindsNothing()
    {
        var nest = new Fights { Guard = Fights.Idle, Carries = 450_000, Scrap = 300_000, DroneGun = Fights.Gun(1_000, best: 60_000, far: 120_000), DroneStrength = 1_000_000 }.Rules;
        var engine = Fought(Builder(new[] { SwarmVessel.Attack, SwarmVessel.Rule("Teach", IfAimed) }, new[] { SwarmVessel.Attack }, nest, strength: 100));

        Assert.That(engine.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Lost), "fixture");
        Assert.That(engine.State.Finds, Is.Empty);
    }

    [Test]
    public void WithNoStoryLocks_EverythingMayBeUsed_AndNothingIsRecorded()
    {
        var engine = Fought(Builder(locks: false));

        Assert.That(engine.State.Finds, Is.Empty);
        Assert.That(engine.Snapshot.Finds, Is.EqualTo(ProgramFinds.All(engine.Catalog)));
        Assert.That(engine.Snapshot.Missions.Single().Finds, Is.Empty);
        Assert.That(engine.Snapshot.Programs.Select(p => p.Id), Has.Some.EqualTo(Dodge));
    }

    /// <summary>By each command that could put one in the player's hands, in words that say how it is come by; and all of them after the find.</summary>
    [Test]
    public void AWordNotFound_IsRefusedByEveryCommand_AndTakenOnceItIs()
    {
        var engine = Builder().Engine();
        var written = Written(engine);
        var says = new[] { SwarmVessel.Rule("Fly", SwarmVessel.Circling) };
        var bot = engine.State.Bots.Bots[0].Id;
        var commands = new Command[]
        {
            new AddProgram(SwarmVessel.Combat, "Dodger", says), new ChangeProgram(written, says), new CloneProgram(Dodge, null),
            new SetNewBotProgram(SwarmVessel.Combat.Purpose!.Value, Dodge), new SetBotProgram(bot, Dodge),
        };
        var before = WorldSave.Write(engine.Catalog, engine.State);

        foreach (var command in commands)
        {
            Assert.That(
                Reason(engine.Execute(command)), Is.EqualTo("'circle' has not been found yet. Beat drones that use it and bring their scrap home."), $"{command}");
        }

        Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(before));

        engine = Fought(Builder());
        engine.Execute(new AddProgram(SwarmVessel.Combat, "Mine", SwarmVessel.Gatherers));
        foreach (var command in commands)
        {
            Assert.That(Reason(engine.Execute(command)), Is.EqualTo("accepted"), $"{command}");
        }
    }

    [Test]
    public void AShippedProgram_ThatSaysWhatIsNotFound_IsNotListed()
    {
        Assert.That(Builder().Engine().Snapshot.Programs.Select(p => p.Id), Has.None.EqualTo(Dodge).And.Some.EqualTo(Started));
        Assert.That(Fought(Builder()).Snapshot.Programs.Select(p => p.Id), Has.Some.EqualTo(Dodge));
    }

    [Test]
    public void WhatWasFound_IsSavedAndLoaded()
    {
        var builder = Builder();
        var engine = Fought(builder);
        var saved = WorldSave.Write(engine.Catalog, engine.State);
        var loaded = Read(builder, saved);

        Assert.That(loaded.Errors, Is.Empty);
        Assert.That(loaded.State!.Finds, Is.EqualTo(engine.State.Finds));
        Assert.That(WorldSave.Write(engine.Catalog, loaded.State), Is.EqualTo(saved));
        Assert.That(new SimulationEngine(engine.Catalog, loaded.State).Snapshot.Missions.Single().Finds, Has.Count.EqualTo(3), "the report says it after a load too");
    }

    [TestCase("missing", "finds")]
    [TestCase("unknown", "finds[0].id")]
    [TestCase("twice", "finds[1].id")]
    [TestCase("no trip", "finds[0].trip")]
    [TestCase("a trip still away", "finds[0].trip")]
    public void AFindNoPlayLeaves_IsRefusedByPath(string how, string path)
    {
        var builder = Builder();
        var engine = Fought(builder);
        if (how == "a trip still away")
        {
            Launches.Send(engine, FieldVessel.Pad, Wreck, 2);
        }

        var errors = Broken(builder, engine, state =>
        {
            var finds = state["finds"]!.AsArray();
            switch (how)
            {
                case "missing": state.Remove("finds"); break;
                case "unknown": finds[0]!["id"] = "tactic:loop"; break;
                case "twice": finds[1]!["id"] = finds[0]!["id"]!.GetValue<string>(); break;
                case "no trip": finds[0]!["trip"] = 99; break;
                default: finds[0]!["trip"] = 2; break;
            }
        });

        Assert.That(errors, Has.Count.EqualTo(1).And.Some.Matches<SaveError>(e => e.Path == path), string.Join("\n", errors));
    }

    /// <summary>A trip home from a place with no field met nobody it could have learned from.</summary>
    [Test]
    public void AFind_FromATripToASiteWithNoField_IsRefusedByPath()
    {
        var quiet = new StratumId("quiet");
        var builder = Builder().Stratum(
            quiet, MissionKind.Scavenging, SwarmVessel.Combat.Purpose, new[] { new ItemAmount(FieldVessel.MatterMix, 1_000) }, FieldVessel.Transit, workTicks: 5, botLimit: 1);
        var engine = Fought(builder);
        var there = Launches.Send(engine, FieldVessel.Pad, quiet);
        engine.Advance(500);
        Assert.That(engine.State.Missions.Missions.Single(m => m.Id == there).Phase, Is.EqualTo(MissionPhase.Delivered), "fixture");

        var errors = Broken(builder, engine, state => state["finds"]!.AsArray()[0]!["trip"] = there.Value);

        Assert.That(errors.Select(e => e.Path), Is.EqualTo(new[] { "finds[0].trip" }));
    }

    [Test]
    public void AFind_InAWorldWithoutStoryLocks_IsRefused()
    {
        var builder = Builder(locks: false);
        var errors = Broken(builder, Fought(builder), state => state["finds"] = new JsonArray(new JsonObject { ["id"] = Circle.Value, ["trip"] = 1 }));

        Assert.That(errors.Select(e => e.Path), Is.EqualTo(new[] { "finds" }));
    }

    /// <summary>A save edited by hand, or one from before the catalog closed a word, would hand the player a program no command takes.</summary>
    [Test]
    public void AProgramWithAWordNotFound_IsRefused_WhereverTheSaveHasIt()
    {
        var builder = Builder();
        var engine = Fought(builder);
        engine.Execute(new AddProgram(SwarmVessel.Combat, "Dodger", new[] { SwarmVessel.Rule("Fly", SwarmVessel.Circling) }));
        engine.Execute(new SetNewBotProgram(SwarmVessel.Combat.Purpose!.Value, Dodge));
        engine.Execute(new SetBotProgram(engine.State.Bots.Bots[1].Id, Dodge));
        Launches.Send(engine, FieldVessel.Pad, Wreck, 2);

        var errors = Broken(builder, engine, state => state["finds"]!.AsArray().RemoveAt(0));

        Assert.That(errors.Select(e => e.Path), Is.EqualTo(new[] { "programs[0].rules", "newBotPrograms[0].program", "bots.bots[1].program", "missions.missions[1].crew[1].rules" }));
        Assert.That(errors[0].Message, Does.Contain("'circle'"));
    }

    private static ProgramId Written(SimulationEngine engine)
    {
        Assert.That(Reason(engine.Execute(new AddProgram(SwarmVessel.Combat, "Mine", SwarmVessel.Gatherers))), Is.EqualTo("accepted"));
        return engine.State.Programs.Written[^1].Id;
    }

    private static SaveLoadResult Read(WorldBuilder builder, string saved) => WorldSave.Read(saved, builder.Catalog(), new[] { builder.Scenario() });

    private static IReadOnlyList<SaveError> Broken(WorldBuilder builder, SimulationEngine engine, Action<JsonObject> change)
    {
        var tree = JsonNode.Parse(WorldSave.Write(engine.Catalog, engine.State))!;
        change(tree["state"]!.AsObject());
        return Read(builder, tree.ToJsonString()).Errors;
    }
}
