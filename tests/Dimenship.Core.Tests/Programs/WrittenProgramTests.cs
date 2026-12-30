using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Orders;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Programs;

/// <summary>
/// The programs the player writes (facility programs spec, Decision 8): added, cloned, changed, named and
/// deleted through commands, shared by every facility that runs them, and refused whole when anything is wrong.
/// </summary>
public class WrittenProgramTests
{
    private const long Kg = 1_000;

    private static ProgramId Accepted(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return ((CommandAccepted)result).Program ?? default;
    }

    private static string Refused(SimulationEngine engine, Command command)
    {
        var before = WorldSave.Write(engine.Catalog, engine.State);
        var snapshot = engine.Snapshot;

        var result = engine.Execute(command);

        Assert.That(result, Is.TypeOf<CommandRefused>());
        Assert.That(engine.Snapshot, Is.SameAs(snapshot));
        Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(before), "a refusal changes nothing");
        return ((CommandRefused)result).Reason;
    }

    private static ProgramRule[] Makes(ItemId item, int batches) => new[]
    {
        SpecPrograms.Job(SpecPrograms.If(new FactHolds(Fact.HasNoJob), new RuleStep[] { new SetJob(item, SpecPrograms.FullRuns(batches)) })),
        SpecPrograms.LoadWhatJobNeeds,
    };

    private static SimulationEngine WithMetal() => WithFactoryBeta(new ItemAmount(BasicMetals, 20_000 * Kg));

    private static FacilityProgram Running(SimulationEngine engine, ExecutorId room) =>
        engine.Snapshot.Program(engine.Snapshot.Executors.Single(e => e.Id == room).Program!.Value)!;

    /// <summary>The owner's own steps: set F.A on Factory Beta, clone it there, name the clone F.B, and change it.</summary>
    [Test]
    public void TheOwnersSteps()
    {
        var engine = WithMetal();
        var first = Accepted(engine, new AddProgram(FacilityType.Factory, "F.A", Makes(Component, 3)));
        Accepted(engine, new SetRoomProgram(FactoryA, first));
        Accepted(engine, new SetRoomProgram(FactoryB, first));

        var second = Accepted(engine, new CloneProgram(first, FactoryB));
        Assert.That(Running(engine, FactoryB), Is.EqualTo(engine.Snapshot.Program(second)));
        Assert.That(Running(engine, FactoryB).Label, Is.EqualTo("F.A v2"));
        Accepted(engine, new RenameProgram(second, "F.B"));
        Accepted(engine, new ChangeProgram(second, Makes(Component, 5)));

        engine.Advance(1);
        Assert.That((Running(engine, FactoryA).Label, Room(engine, FactoryA).Batch!.Lots), Is.EqualTo(("F.A", 48)));
        Assert.That((Running(engine, FactoryB).Label, Room(engine, FactoryB).Batch!.Lots), Is.EqualTo(("F.B", 80)));
        Assert.That(engine.Snapshot.Programs.Select(p => p.Label),
            Is.EqualTo(new[] { "Basic", "Full Load", "Basic Reactor", "Empty", "Nearest Rock", "Basic Fighter", "Take Turns", "Focus Fire", "Stand Off", "F.A", "F.B" }));
    }

    [Test]
    public void CloningForAFacilityThatRunsSomethingElse_ChangesNoFacility()
    {
        var engine = WithMetal();

        var clone = Accepted(engine, new CloneProgram(FullLoad, FactoryA));

        Assert.That(engine.Snapshot.Program(clone)!.Label, Is.EqualTo("Full Load v2"));
        Assert.That(Room(engine, FactoryA).Program, Is.EqualTo(Basic));
    }

    /// <summary>
    /// A copy of a program with no rules is a new program, named as + NEW PROGRAM names one, and the pad that ran the
    /// original runs it: the pad's Empty copied and given an unload rule once read EMPTY V2 beside that rule.
    /// </summary>
    [Test]
    public void ACopyOfAProgramWithNoRules_IsNamedAsANewProgramIs()
    {
        var engine = WithMetal();
        var empty = new ProgramId("empty");

        var first = Accepted(engine, new CloneProgram(empty, DockA));
        var second = Accepted(engine, new CloneProgram(empty, null));

        Assert.That((engine.Snapshot.Program(first)!.Label, Running(engine, DockA).Id), Is.EqualTo(("Program 1", first)));
        Assert.That(engine.Snapshot.Program(second)!.Label, Is.EqualTo("Program 2"));
    }

    /// <summary>The job in hand is finished as it was set; a facility with none reads the new rules at once, paused or not.</summary>
    [Test]
    public void ChangingAProgram_LeavesTheJobInHand_AndIsReadAtOnceByTheRest()
    {
        var engine = WithMetal();
        var shared = Accepted(engine, new AddProgram(FacilityType.Factory, "Shared", Makes(Component, 3)));
        Accepted(engine, new SetRoomProgram(FactoryA, shared));
        engine.Advance(5);
        var batch = Room(engine, FactoryA).Batch!;
        Accepted(engine, new SetRoomProgram(FactoryB, shared));

        Accepted(engine, new ChangeProgram(shared, Makes(SpecPrograms.Bulkhead, 2)));

        Assert.That((Room(engine, FactoryA).Batch, batch.Lots), Is.EqualTo((batch, 48)));
        var beta = engine.Snapshot.Executors.Single(e => e.Id == FactoryB).Room!;
        Assert.That((beta.Wait, beta.Product, beta.Missing),
            Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)SpecPrograms.Bulkhead, (ItemAmount?)new ItemAmount(Component, 8_000))));
    }

    [Test]
    public void ABuiltInProgram_IsChangedByCloningIt()
    {
        var engine = WithMetal();
        const string refusal = "Basic is built in. Clone it to change it.";

        Assert.That(Refused(engine, new ChangeProgram(Basic, Makes(Component, 1))), Is.EqualTo(refusal));
        Assert.That(Refused(engine, new RenameProgram(Basic, "Mine")), Is.EqualTo(refusal));
        Assert.That(Refused(engine, new DeleteProgram(Basic)), Is.EqualTo("Basic is built in and cannot be deleted."));
    }

    [Test]
    public void AName_IsItsOwn_AmongProgramsOfItsType()
    {
        var engine = WithMetal();
        var mine = Accepted(engine, new AddProgram(FacilityType.Factory, "Mine", Makes(Component, 1)));
        Accepted(engine, new AddProgram(FacilityType.Factory, "Other", Makes(Component, 1)));

        Assert.That(Refused(engine, new RenameProgram(mine, "other")), Is.EqualTo("There is already a program named other."));
        Assert.That(Refused(engine, new RenameProgram(mine, "full load")), Is.EqualTo("There is already a program named full load."));
        Assert.That(Refused(engine, new RenameProgram(mine, " ")), Is.EqualTo("A program's name is 1 to 24 characters."));
        Assert.That(Refused(engine, new AddProgram(FacilityType.Factory, "Mine", Makes(Component, 1))), Is.EqualTo("There is already a program named Mine."));

        Accepted(engine, new RenameProgram(mine, "MINE"));
        Accepted(engine, new AddProgram(FacilityType.MissionDock, "Mine", Array.Empty<ProgramRule>()));
        Assert.That(engine.Snapshot.Program(mine)!.Label, Is.EqualTo("MINE"), "its own name in other letters is not taken");
    }

    [Test]
    public void AProgramInUse_IsNotDeleted_AndTheRefusalNamesWhoRunsIt()
    {
        var engine = WithMetal();
        var mine = Accepted(engine, new AddProgram(FacilityType.Factory, "Mine", Makes(Component, 1)));
        Accepted(engine, new SetRoomProgram(FactoryA, mine));
        Accepted(engine, new SetRoomProgram(FactoryB, mine));

        Assert.That(Refused(engine, new DeleteProgram(mine)), Is.EqualTo("Factory Alpha and Factory Beta run Mine."));
        Accepted(engine, new SetRoomProgram(FactoryA, Basic));
        Assert.That(Refused(engine, new DeleteProgram(mine)), Is.EqualTo("Factory Beta runs Mine."));
        Accepted(engine, new SetRoomProgram(FactoryB, Basic));
        Accepted(engine, new DeleteProgram(mine));

        Assert.That(engine.Snapshot.Program(mine), Is.Null);
        Assert.That(Accepted(engine, new AddProgram(FacilityType.Factory, "Mine", Makes(Component, 1))), Is.Not.EqualTo(mine), "an id is never given twice");
    }

    [Test]
    public void RulesThatCannotRun_AreRefused_WithTheirPlace()
    {
        var engine = WithMetal();
        var mine = Accepted(engine, new AddProgram(FacilityType.Factory, "Mine", Makes(Component, 1)));

        Assert.That(Refused(engine, new ChangeProgram(mine, Makes(BasicMetals, 1))), Does.StartWith("rules[0].body[0].then[0].item: "));
        Assert.That(Refused(engine, new AddProgram(FacilityType.Factory, "Pad's", SpecPrograms.UnloadBelow80.Rules)), Does.StartWith("rules[0]"));
        Assert.That(Refused(engine, new AddProgram(FacilityType.Extractor, "None", Array.Empty<ProgramRule>())), Is.EqualTo("No program is for this kind of facility."));
        Assert.That(Refused(engine, new ChangeProgram(new ProgramId("user:99"), Makes(Component, 1))), Is.EqualTo("There is no program 'user:99'."));
        Assert.That(Refused(engine, new CloneProgram(Basic, new ExecutorId("nowhere"))), Is.EqualTo("No facility 'nowhere' aboard."));
    }

    /// <summary>Planning ahead is the player's to do: the facility says the recipe is locked when it comes to it.</summary>
    [Test]
    public void AProductOfALockedRecipe_IsNotRefused()
    {
        var engine = WithMetal();
        engine.State.Progress.UnlockedSchematics.Remove(PressComponents);

        Accepted(engine, new SetRoomProgram(FactoryA, Accepted(engine, new AddProgram(FacilityType.Factory, "Mine", Makes(Component, 1)))));

        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == FactoryA).Room!.Wait, Is.EqualTo(RoomWait.RecipeLocked));
    }

    [TestCase("F.A", "F.A v2")]
    [TestCase("F.A v2", "F.A v3")]
    [TestCase("F.A v9", "F.A v10")]
    [TestCase("Twenty-four characters!!", "Twenty-four character v2")]
    [TestCase("v2", "v2 v2")]
    public void AClonesName_CountsOnFromItsSources(string source, string clone) =>
        Assert.That(ProgramNames.NextClone(source, new[] { source }), Is.EqualTo(clone));

    [Test]
    public void AClonesName_PassesOverTheOnesTaken() =>
        Assert.That(ProgramNames.NextClone("F.A", new[] { "F.A", "f.a V2", "F.A v3" }), Is.EqualTo("F.A v4"));

    /// <summary>Priority is the order of the lines, so swapping two of them is how the player changes it.</summary>
    [Test]
    public void SwappedLines_MakeTechnicalMaterialsFirst()
    {
        var engine = WithHold(new ItemAmount(MatterMix, 20_000 * Kg));
        Order(engine, Design("evidence", Surveyor));
        RuleStep Line(ItemId item, RuleStep after) => SpecPrograms.If(
            SpecPrograms.Needed(item), new RuleStep[] { new SetJob(item, SpecPrograms.UpToNeed(10)) }, new[] { after });
        var clone = Accepted(engine, new CloneProgram(BasicReactor, ReactorA));
        Accepted(engine, new ChangeProgram(clone, new[]
        {
            SpecPrograms.Job(SpecPrograms.If(new FactHolds(Fact.HasNoJob), new[]
            {
                Line(TechnicalMaterials, Line(BasicMetals, new TakeOrderedWork(SpecPrograms.FullRuns(10)))),
            })),
            SpecPrograms.BasicReactor.Rules[1],
        }));

        engine.Advance(1);

        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == ReactorA).Room!.Product, Is.EqualTo(TechnicalMaterials));
    }

    [Test]
    public void TheLongestChainOfChoices_IsSavedAndReadBack()
    {
        // As many choices as the limit on steps allows: one level as it is written, and two of the file's for each.
        IReadOnlyList<RuleStep> chain = new RuleStep[] { new SetJob(Component, SpecPrograms.FullRuns(1)) };
        for (var i = 0; i < 48; i++)
        {
            chain = new RuleStep[] { SpecPrograms.If(new StockIs(Component, Comparison.LessThan, 1_000 * (i + 1)), new RuleStep[] { new SetJob(Component, SpecPrograms.FullRuns(2)) }, chain) };
        }

        var engine = Shipped.Engine();
        var id = Accepted(engine, new AddProgram(FacilityType.Factory, "Long", new[] { new ProgramRule("Choose a job", chain), SpecPrograms.LoadWhatJobNeeds }));

        var text = WorldSave.Write(Shipped.Catalog, engine.State);
        var read = WorldSave.Read(text, Shipped.Catalog, Shipped.Scenarios);

        Assert.That(read.Succeeded, Is.True, string.Join("\n", read.Errors));
        Assert.That(WorldSave.Write(Shipped.Catalog, read.State!), Is.EqualTo(text));
    }

    [Test]
    public void ATactic_IsSavedAndReadBack_AndASaveThatGivesAMinerOne_IsRefusedAtItsPath()
    {
        var engine = Shipped.Engine();
        Accepted(engine, new AddProgram(ProgramFor.OfPurpose(new PurposeId("combat")), "Dodge", new[] { new ProgramRule("Dodge", new RuleStep[] { new SetTactics(new TacticId("circle")) }) }));

        var text = WorldSave.Write(Shipped.Catalog, engine.State);
        var read = WorldSave.Read(text, Shipped.Catalog, Shipped.Scenarios);

        Assert.That(read.Succeeded, Is.True, string.Join("\n", read.Errors));
        Assert.That(WorldSave.Write(Shipped.Catalog, read.State!), Is.EqualTo(text));

        var miners = text.Replace("\"for\": \"combat\"", "\"for\": \"mining\"");
        Assert.That(miners, Is.Not.EqualTo(text), "the save says what a program is for in these words");
        Assert.That(
            string.Join("\n", WorldSave.Read(miners, Shipped.Catalog, Shipped.Scenarios).Errors), Does.Contain("rules[0].body[0].tactics"));
    }
}
