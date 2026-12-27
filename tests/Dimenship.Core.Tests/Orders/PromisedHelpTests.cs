using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Programs;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// What a waiting facility and a plan are told of a part (tasks book their material spec, Decisions 4 and 8): that it is
/// being made only when somebody will make it. A program with a line for the part is not enough, since the line may stand
/// under a question about that facility's own work, and a player told BEING MADE waits for good and is shown no way out.
/// </summary>
public class PromisedHelpTests
{
    private static Ingredient Taken(SimulationEngine engine, ItemId item, long quantity, SchematicId recipe, ExecutorId room, ItemId part) =>
        engine.PlanOrder(new OrderRequest(
                new ItemAmount(item, quantity), Recipe: recipe, Rooms: new Dictionary<SchematicId, ExecutorId> { [recipe] = room }))
            .Takes.Single(t => t.Item == part);

    [Test]
    public void AFactoryThatOnlyMakesItsOwnParts_IsNoHelpToAnother()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 5_000_000));
        Run(engine, FactoryB, "Makes its parts", SpecPrograms.MakesItsParts);
        Assert.That(Taken(engine, Bulkhead, 1_000, AssembleBulkheads, FactoryA, Component).BeingMade, Is.False, "before the press");
        Order(engine, Bulkhead, 1_000, AssembleBulkheads, FactoryA);

        engine.Advance(50);

        Assert.That(WaitLine(engine, FactoryA), Is.EqualTo("NEEDS 4 COMPONENTS · NOBODY IS MAKING THEM"));
        Assert.That(WaitText.WayOut(engine.Snapshot, engine.Catalog, FactoryA), Is.Not.Null);
    }

    [Test]
    public void ThePartsAFactoryWillMakeForItsOwnOrder_AreMadeByIt()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 5_000_000));
        Run(engine, FactoryA, "Makes its parts", SpecPrograms.MakesItsParts);

        Assert.That(Taken(engine, Bulkhead, 1_000, AssembleBulkheads, FactoryA, Component).BeingMade, Is.True);
    }

    [Test]
    public void AFactoryThatAnswersNeeds_IsHelp_BeforeThePressAndAfterIt_PausedOrNot()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 5_000_000));
        Run(engine, FactoryB, "Answers needs", SpecPrograms.AnswersNeeds);
        Assert.That(Taken(engine, Bulkhead, 1_000, AssembleBulkheads, FactoryA, Component).BeingMade, Is.True, "before the press");

        Order(engine, Bulkhead, 1_000, AssembleBulkheads, FactoryA);
        Assert.That(WaitLine(engine, FactoryA), Is.EqualTo("NEEDS 4 COMPONENTS · BEING MADE"), "paused");

        engine.Advance(1);
        Assert.That(WaitLine(engine, FactoryA), Is.EqualTo("NEEDS 4 COMPONENTS · BEING MADE"));
    }

    /// <summary>
    /// The factory's own task for Modules is overwritten by the Frame that waits for them, so it never starts, and it counts as
    /// coming, so the factory that would make them sees no need. Nothing will move, and the player has to be told.
    /// </summary>
    [Test]
    public void AFactoryKeptIdleByATaskThatNeverStarts_IsNoHelp()
    {
        var engine = WithFactoryBeta(new ItemAmount(Component, 16_000), new ItemAmount(TechnicalMaterials, 1_000));
        Run(engine, FactoryA, "Queue over modules",
            SpecPrograms.Job(
                SpecPrograms.MakesNeeded(Module, 5),
                SpecPrograms.If(new FactHolds(Fact.HasOrderedWork), new RuleStep[] { new TakeOrderedWork(SpecPrograms.FullRuns(1)) })),
            SpecPrograms.LoadWhatJobNeeds);
        Run(engine, FactoryB, "Answers needs", SpecPrograms.AnswersNeeds);
        Order(engine, RobotFrame, 1_000, AssembleFrames, FactoryA);

        engine.Advance(50);

        Assert.That(Room(engine, FactoryB).Batch, Is.Null, "fixture: it sees no need");
        Assert.That(WaitLine(engine, FactoryA), Is.EqualTo("NEEDS 4 ROBOT MODULES · NOBODY IS MAKING THEM"));
    }

    /// <summary>
    /// Two factories whose last line wants Modules, over a line for the Components they both lack (#114). Each has a line
    /// that would make them and neither comes to it, so neither is help. They take no queued work either, so the player is
    /// not told to queue anything.
    /// </summary>
    [TestCase(0, TestName = "TwoFactoriesWaitingForTheSamePart_AreNoHelpToEachOther_Paused")]
    [TestCase(1, TestName = "TwoFactoriesWaitingForTheSamePart_AreNoHelpToEachOther_AfterATick")]
    [TestCase(2_000, TestName = "TwoFactoriesWaitingForTheSamePart_AreNoHelpToEachOther_ForGood")]
    public void TwoFactoriesWaitingForTheSamePart_AreNoHelpToEachOther(int ticks)
    {
        var engine = FactoriesShortOfComponents();
        var both = Run(engine, FactoryA, "Both", SpecPrograms.MakesEach(Component, Module), SpecPrograms.LoadWhatJobNeeds);
        Program(engine, FactoryB, both);

        engine.Advance(ticks);

        Assert.That(
            (WaitLine(engine, FactoryA), WaitLine(engine, FactoryB)),
            Is.EqualTo(("NEEDS 32 COMPONENTS · NOBODY IS MAKING THEM", "NEEDS 32 COMPONENTS · NOBODY IS MAKING THEM")));
        Assert.That(WaitText.WayOut(engine.Snapshot, engine.Catalog, FactoryA), Is.EqualTo("RUN A PROGRAM THAT MAKES IT"));
        Assert.That(InHold(engine, Component), Is.Zero, "nobody made any");
    }

    /// <summary>
    /// The same round a longer way: Alpha waits for the Components Beta has a line for, and Beta for the Modules Alpha is
    /// on. Asked only whether the other waits for the same part, each still passes for help.
    /// </summary>
    [Test]
    public void TwoFactoriesWaitingForEachOthersParts_AreNoHelpToEachOther()
    {
        var engine = FactoriesShortOfComponents();
        Run(engine, FactoryA, "Modules", SpecPrograms.MakesEach(Module), SpecPrograms.LoadWhatJobNeeds);
        Run(engine, FactoryB, "Frames last", SpecPrograms.MakesEach(Component, RobotFrame), SpecPrograms.LoadWhatJobNeeds);

        engine.Advance(2_000);

        Assert.That((InHold(engine, Component), InHold(engine, Module)), Is.EqualTo((0L, 0L)), "fixture: neither makes any");
        Assert.That(
            (WaitLine(engine, FactoryA), WaitLine(engine, FactoryB)),
            Is.EqualTo(("NEEDS 32 COMPONENTS · NOBODY IS MAKING THEM", "NEEDS 8 ROBOT MODULES · NOBODY IS MAKING THEM")));
    }

    /// <summary>One of the two given a program that makes the part is help again, and the part is made.</summary>
    [Test]
    public void AProgramThatMakesThePart_GetsTheTwoGoing()
    {
        var engine = FactoriesShortOfComponents();
        var both = Run(engine, FactoryA, "Both", SpecPrograms.MakesEach(Component, Module), SpecPrograms.LoadWhatJobNeeds);
        Program(engine, FactoryB, both);
        engine.Advance(50);

        Run(engine, FactoryB, "Components", SpecPrograms.MakesEach(Component), SpecPrograms.LoadWhatJobNeeds);
        engine.Advance(2);
        Assert.That(WaitLine(engine, FactoryA), Is.EqualTo("NEEDS 32 COMPONENTS · BEING MADE"));

        engine.Advance(500);
        Assert.That(InHold(engine, Module), Is.Positive);
    }

    /// <summary>A factory that waits itself is help all the same when something that is not waiting stands behind it.</summary>
    [Test]
    public void AFactoryWaitingForMetalAReactorMakes_IsHelp()
    {
        var engine = WithFactoryBeta(new ItemAmount(MatterMix, 5_000_000), new ItemAmount(TechnicalMaterials, 10_000));
        Run(engine, FactoryB, "Answers needs", SpecPrograms.AnswersNeeds);
        Order(engine, RobotFrame, 1_000, AssembleFrames, FactoryA);

        engine.Advance(2);

        Assert.That(Room(engine, FactoryB).Wait, Is.EqualTo(RoomWait.MissingMaterial), "fixture: it has no metal yet");
        Assert.That(WaitLine(engine, FactoryA), Is.EqualTo("NEEDS 4 ROBOT MODULES · BEING MADE"));
    }

    [Test]
    public void MetalTheReactorsHaveNothingToMakeFrom_IsNotBeingMade_AndTheCardSaysShort()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 10_000));

        var metal = Taken(engine, Component, 16_000, PressComponents, FactoryA, BasicMetals);

        Assert.That(WaitText.Takes(metal, engine.Catalog), Is.EqualTo("NEEDS 70 kg BASIC METALS · REACTORS NEED MATTER MIX OR VOID DUST"));
        Assert.That(metal, Is.EqualTo(Taken(engine, Component, 16_000, PressComponents, FactoryA, BasicMetals)), "one plan twice is one plan");

        Order(engine, Component, 16_000, PressComponents, FactoryA);
        engine.Advance(2);
        Assert.That(WaitLine(engine, FactoryA), Is.EqualTo("NEEDS 70 kg BASIC METALS · REACTORS NEED MATTER MIX OR VOID DUST"), "as the room says");
        Assert.That(Taken(engine, Component, 16_000, PressComponents, FactoryA, BasicMetals).BeingMade, Is.False, "planned again");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void MetalAReactorCanStartOn_IsBeingMade(bool fromVoidDust)
    {
        var engine = WithHold(new ItemAmount(fromVoidDust ? Hydrogen : MatterMix, 5_000_000));

        Assert.That(Taken(engine, Component, 16_000, PressComponents, FactoryA, BasicMetals).BeingMade, Is.True);
    }

    [Test]
    public void ACommandWhilePaused_LeavesTheTaskAboutToLoadInTheSnapshot()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 80_000), new ItemAmount(TechnicalMaterials, 1_000));
        Run(engine, FactoryA, "Makes its parts", SpecPrograms.MakesItsParts);
        Order(engine, Module, 4_000, AssembleModules, FactoryA);

        var paused = Told();
        engine.Advance(1);

        Assert.That(paused.Parts, Is.EqualTo(1), "the Components are in the queue");
        Assert.That(paused, Is.EqualTo(Told()), "and what is coming and what is free are what the next tick leaves");

        (int Parts, long Coming, long MetalFree) Told()
        {
            var room = engine.Snapshot.Executors.Single(e => e.Id == FactoryA).Room!;
            var parts = room.Standing.Count(t => t.Recipe == PressComponents) + (Room(engine, FactoryA).Batch is null ? 0 : 1);
            return (parts, engine.Snapshot.Needs.Single(n => n.Item == Component).Coming,
                Taken(engine, Component, 16_000, PressComponents, FactoryA, BasicMetals).InStorage);
        }
    }
}
