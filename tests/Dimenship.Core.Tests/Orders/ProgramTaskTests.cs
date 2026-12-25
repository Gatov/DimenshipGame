using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Programs;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// The tasks a facility's program makes (tasks book their material spec, Decision 5): one stands while the line that made it
/// is reached, though a later line sets the job, and is what stops another facility making the same.
/// <para>
/// A Robot Frame is one run of four Modules, a run of Modules sixteen Components and 1 kg of Technical Materials, and a run of
/// Components 80 kg of Basic Metals.
/// </para>
/// </summary>
public class ProgramTaskTests
{
    private static readonly ProgramTask Modules = new(AssembleModules, 1);
    private static readonly ProgramTask Components = new(PressComponents, 1);

    /// <summary>Two needs answered, the deeper part last, so its line overwrites the job and leaves the Modules to stand.</summary>
    private static ProgramRule[] ModulesThenComponents => new[]
    {
        SpecPrograms.Job(SpecPrograms.If(new FactHolds(Fact.HasNoJob), new RuleStep[] { Answers(Module), Answers(Component) })),
        SpecPrograms.LoadWhatJobNeeds,
    };

    private static Branch Answers(ItemId item) =>
        SpecPrograms.If(SpecPrograms.Needed(item), new RuleStep[] { new SetJob(item, SpecPrograms.UpToNeed(5)) });

    /// <summary>One Robot Frame ordered at Factory Beta, and Factory Alpha answering what it lacks.</summary>
    private static (SimulationEngine Engine, Order Frame) AlphaAnswersBetasFrame(long metal)
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, metal), new ItemAmount(TechnicalMaterials, 1_000));
        Run(engine, FactoryA, "Modules then Components", ModulesThenComponents);
        return (engine, Order(engine, RobotFrame, 1_000, AssembleFrames, FactoryB));
    }

    private static long Needed(SimulationEngine engine, ItemId item) =>
        engine.Snapshot.Needs.SingleOrDefault(n => n.Item == item)?.Needed ?? 0;

    [Test]
    public void AJobLineOverwritten_LeavesItsTaskStanding()
    {
        var (engine, _) = AlphaAnswersBetasFrame(metal: 80_000);

        engine.Advance(1);

        Assert.That(engine.State.Tasks.Task(Room(engine, FactoryA).Batch!.Job)!.Produce, Is.EqualTo(new Produce(PressComponents, 1)));
        Assert.That(Room(engine, FactoryA).Standing, Is.EqualTo(new[] { Modules }));
    }

    [Test]
    public void AStandingTask_StopsAnotherFacilityMakingTheSame()
    {
        var (engine, _) = AlphaAnswersBetasFrame(metal: 0);
        Room(engine, FactoryC).Built = true;
        Program(engine, FactoryC, Room(engine, FactoryA).Program!.Value);

        engine.Advance(1);

        Assert.That((Room(engine, FactoryA).Standing, Room(engine, FactoryC).Standing),
            Is.EqualTo((new List<ProgramTask> { Modules, Components }, new List<ProgramTask>())));
    }

    /// <summary>A line reads the need without its own task, or the line that made the task would drop it and make it again by turns.</summary>
    [Test]
    public void AStandingTask_IsNotSwappedEveryCycle()
    {
        var (engine, _) = AlphaAnswersBetasFrame(metal: 0);

        for (var tick = 1; tick <= 20; tick++)
        {
            engine.Advance(1);
            Assert.That(Room(engine, FactoryA).Standing, Is.EqualTo(new[] { Modules, Components }), $"tick {tick}");
            Assert.That(Needed(engine, BasicMetals), Is.EqualTo(80_000), $"tick {tick}");
        }
    }

    [Test]
    public void ATaskWhoseLineIsNoLongerReached_IsDropped()
    {
        var (engine, frame) = AlphaAnswersBetasFrame(metal: 0);
        engine.Advance(1);

        engine.Execute(new CancelOrder(frame.Id));
        engine.Advance(1);

        Assert.That(Room(engine, FactoryA).Standing, Is.Empty);
        Assert.That(engine.Snapshot.Needs, Is.Empty);
    }

    [Test]
    public void ATaskWhoseReasonGoesWhileItsFacilityWorks_StandsUntilTheBatchIsDone()
    {
        var (engine, frame) = AlphaAnswersBetasFrame(metal: 80_000);
        engine.Advance(1);

        engine.Execute(new CancelOrder(frame.Id));

        for (var tick = 0; Room(engine, FactoryA).Batch is not null; tick++)
        {
            Assert.That(Room(engine, FactoryA).Standing, Is.EqualTo(new[] { Modules }), $"tick {tick}");
            Assert.That(tick, Is.LessThan(1_000), "fixture: the Components are pressed");
            engine.Advance(1);
        }

        engine.Advance(1);
        Assert.That(Room(engine, FactoryA).Standing, Is.Empty);
        engine.Advance(100);
        Assert.That(InHold(engine, Component), Is.EqualTo(16_000), "what had begun was finished");
    }

    /// <summary>What the rest would have made is need again, for whoever asks first (Decision 5).</summary>
    [Test]
    public void ALoadCutsAProgramsTask_ToWhatItBrought()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 80_000));
        Run(engine, FactoryA, "Modules then Components", ModulesThenComponents);
        Order(engine, Bulkhead, 8_000, AssembleBulkheads, FactoryB);

        engine.Advance(1);

        Assert.That((Room(engine, FactoryA).Batch?.Kits, Room(engine, FactoryA).Standing.Count), Is.EqualTo(((int?)1, 0)));
        Assert.That(engine.Snapshot.Needs.Single(n => n.Item == Component), Is.EqualTo(new NeedReading(Component, 32_000, 16_000, 1, 0)));
    }

    /// <summary>What it would take is not known, so there is nothing to book, and the other reactor sees the need as it is.</summary>
    [Test]
    public void AJobWithSeveralSourcesAndNoneNamed_MakesNoStandingTask()
    {
        var engine = WithHold();
        Order(engine, Component, 16_000, PressComponents);

        engine.Advance(1);

        Assert.That(Room(engine, ReactorA).Standing, Is.Empty);
        Assert.That(engine.Snapshot.Executors.Single(e => e.Id == ReactorA).Room!.Wait, Is.EqualTo(RoomWait.MissingMaterial));
    }

    /// <summary>A task is dropped by the program that runs next, whichever that is: one of the old program's never outlives the batch.</summary>
    [Test]
    public void AProgramChangedWhileItsFacilityWorks_KeepsNoTaskOfTheOldOne()
    {
        var (engine, _) = AlphaAnswersBetasFrame(metal: 80_000);
        engine.Advance(1);
        Assert.That(Room(engine, FactoryA).Standing, Is.EqualTo(new[] { Modules }), "fixture");

        TakesQueuedWorkOnly(engine, FactoryA);
        for (var tick = 0; Room(engine, FactoryA).Batch is not null && tick < 1_000; tick++)
        {
            engine.Advance(1);
        }

        engine.Advance(1);
        Assert.That((Room(engine, FactoryA).Batch, Room(engine, FactoryA).Standing.Count), Is.EqualTo(((Batch?)null, 0)));
        Assert.That(Needed(engine, Module), Is.EqualTo(4_000), "nobody is making them now");
    }

    [Test]
    public void ASaveInTheMiddle_ChangesNothingThatFollows()
    {
        var (reference, _) = AlphaAnswersBetasFrame(metal: 80_000);
        reference.Advance(440);
        var (saved, _) = AlphaAnswersBetasFrame(metal: 80_000);
        saved.Advance(40);
        Assert.That((Room(saved, FactoryA).Batch, Room(saved, FactoryA).Standing.Count), Is.Not.EqualTo(((Batch?)null, 0)), "fixture: a batch and a task");

        var read = WorldSave.Read(WorldSave.Write(Shipped.Catalog, saved.State), Shipped.Catalog, Shipped.ReadyScenarios);
        Assert.That(read.Succeeded, Is.True, string.Join("\n", read.Errors));
        var loaded = new SimulationEngine(Shipped.Catalog, read.State!);
        loaded.Advance(400);

        Assert.That(WorldSave.Write(Shipped.Catalog, loaded.State), Is.EqualTo(WorldSave.Write(Shipped.Catalog, reference.State)));
    }
}
