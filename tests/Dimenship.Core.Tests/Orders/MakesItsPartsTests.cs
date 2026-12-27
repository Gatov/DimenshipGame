using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Programs;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// A program that makes the parts its queued work lacks (tasks book their material spec, Decision 6), played: the parts of a
/// Robot Frame are sixteen Components, from 80 kg of Basic Metals, and four Modules, from those and 1 kg of Technical Materials.
/// </summary>
public class MakesItsPartsTests
{
    private static SimulationEngine WithMetalForFrames(int frames, bool beta = false)
    {
        var stock = new[] { new ItemAmount(BasicMetals, 80_000L * frames), new ItemAmount(TechnicalMaterials, 1_000L * frames) };
        return beta ? WithFactoryBeta(stock) : WithHold(stock);
    }

    /// <summary>What each of these factories called for until something is done, in the order they called.</summary>
    private static List<(ExecutorId Room, SchematicId Recipe, int Lots)> Called(SimulationEngine engine, Func<bool> done, params ExecutorId[] rooms)
    {
        var called = new List<(ExecutorId, SchematicId, int)>();
        var last = new Dictionary<ExecutorId, Batch?>();
        new MaterialLedger(engine).AdvanceUntil(
            () =>
            {
                foreach (var room in rooms)
                {
                    if (Room(engine, room).Batch is { } batch && !ReferenceEquals(batch, last.GetValueOrDefault(room)))
                    {
                        last[room] = batch;
                        called.Add((room, JobRecipe.SetupOf(engine.State.Tasks.Task(batch.Job)!.Job), batch.Lots));
                    }
                }

                return done();
            },
            4_000,
            "it is done");
        return called;
    }

    [Test]
    public void ALoneFactory_MakesAFrameFromMetalAndTechnicalMaterials()
    {
        var engine = WithMetalForFrames(1);
        Run(engine, FactoryA, "Makes its parts", SpecPrograms.MakesItsParts);
        var frame = Order(engine, RobotFrame, 1_000, AssembleFrames, FactoryA);

        var called = Called(engine, () => frame.IsFinished, FactoryA);

        Assert.That(called, Is.EqualTo(new[] { (FactoryA, PressComponents, 16), (FactoryA, AssembleModules, 4), (FactoryA, AssembleFrames, 1) }));
        Assert.That((InHold(engine, RobotFrame), InHold(engine, Module), InHold(engine, Component)), Is.EqualTo((1_000L, 0L, 0L)));
    }

    /// <summary>
    /// Need is what the whole order lacks, so <c>min(need, 5 full runs)</c> presses the parts of both at once and <c>min(need, 1 full run)</c>
    /// those of one. Neither waits for the Modules on their way home: the parts of the second Frame are begun meanwhile.
    /// </summary>
    [Test]
    public void WithTwoFramesQueued_TheLineSaysHowManyPartsAreMadeAtOnce()
    {
        Assert.That(Kinds(5).First(), Is.EqualTo((PressComponents, 32)));
        Assert.That(Kinds(1), Is.EqualTo(new[]
        {
            (PressComponents, 16), (AssembleModules, 4), (PressComponents, 16), (AssembleFrames, 1), (AssembleModules, 4), (AssembleFrames, 1),
        }));

        IEnumerable<(SchematicId, int)> Kinds(int most)
        {
            var engine = WithMetalForFrames(2);
            Run(engine, FactoryA, "Makes its parts", SpecPrograms.PartsOf(most));
            var frames = Order(engine, RobotFrame, 2_000, AssembleFrames, FactoryA);
            return Called(engine, () => frames.IsFinished, FactoryA).Select(c => (c.Recipe, c.Lots)).ToList();
        }
    }

    /// <summary>The question is of one run: with the parts of one Frame of two aboard, that Frame is made before any more parts.</summary>
    [Test]
    public void AJobWithMaterialForOneRun_LacksNone()
    {
        var engine = WithMetalForFrames(1);
        Deposit(engine, Module, 4_000);
        Run(engine, FactoryA, "Makes its parts", SpecPrograms.MakesItsParts);
        Order(engine, RobotFrame, 2_000, AssembleFrames, FactoryA);

        engine.Advance(1);

        Assert.That(JobRecipe.SetupOf(engine.State.Tasks.Task(Room(engine, FactoryA).Batch!.Job)!.Job), Is.EqualTo(AssembleFrames));
        Assert.That(Room(engine, FactoryA).Standing, Is.Empty);
    }

    [Test]
    public void CancellingTheFrame_DropsWhatHasNotStarted_AndFinishesWhatHas()
    {
        var engine = WithMetalForFrames(1);
        Run(engine, FactoryA, "Makes its parts", SpecPrograms.MakesItsParts);
        var frame = Order(engine, RobotFrame, 1_000, AssembleFrames, FactoryA);
        engine.Advance(1);
        Assert.That(Room(engine, FactoryA).Standing, Is.EqualTo(new[] { new ProgramTask(AssembleModules, 4) }), "fixture: Components in work");

        engine.Execute(new CancelOrder(frame.Id));
        var called = Called(engine, () => InHold(engine, Component) == 16_000, FactoryA);

        Assert.That(called, Has.Count.EqualTo(1), "the Components that had begun, and nothing after them");
        engine.Advance(1);
        Assert.That((Room(engine, FactoryA).Batch, Room(engine, FactoryA).Standing.Count, engine.Snapshot.Needs.Count), Is.EqualTo(((Batch?)null, 0, 0)));
    }

    [Test]
    public void AHeldOrder_LosesTheTasksMadeForIt()
    {
        var engine = WithHold();
        Run(engine, FactoryA, "Makes its parts", SpecPrograms.MakesItsParts);
        var frame = Order(engine, RobotFrame, 1_000, AssembleFrames, FactoryA);
        Assert.That(Room(engine, FactoryA).Standing, Has.Count.EqualTo(2), "fixture: Modules and Components, and nothing to make them of");

        engine.Execute(new HoldOrder(frame.Id));

        Assert.That(Room(engine, FactoryA).Standing, Is.Empty);
        Assert.That(engine.Snapshot.Needs, Is.Empty);
    }

    [Test]
    public void TwoFactoriesAnsweringOneNeed_MakeThePartsOnce()
    {
        var engine = WithMetalForFrames(1, beta: true);
        Program(engine, FactoryB, Run(engine, FactoryA, "Answers needs", SpecPrograms.AnswersNeeds));
        Deposit(engine, BasicMetals, 1_000_000);
        Deposit(engine, TechnicalMaterials, 10_000);
        var frame = Order(engine, RobotFrame, 1_000, AssembleFrames, FactoryA);

        var called = Called(engine, () => frame.IsFinished, FactoryA, FactoryB);

        Assert.That(called.Where(c => c.Recipe == PressComponents).Sum(c => c.Lots), Is.EqualTo(16), "Components");
        Assert.That(called.Where(c => c.Recipe == AssembleModules).Sum(c => c.Lots), Is.EqualTo(4), "Modules");
    }

    /// <summary>The stop the starting programs keep on purpose (Decision 4).</summary>
    [Test]
    public void OnAProgramThatOnlyTakesTheQueue_TheSameOrderStops_AndSaysNobodyIsMakingThem()
    {
        var engine = WithMetalForFrames(1);
        TakesQueuedWorkOnly(engine, FactoryA);
        Order(engine, RobotFrame, 1_000, AssembleFrames, FactoryA);

        engine.Advance(5);

        var room = Room(engine, FactoryA);
        Assert.That((room.Wait, room.Missing, room.SomebodyIsMakingIt),
            Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(Module, 4_000), false)));
    }
}
