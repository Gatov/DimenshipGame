using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;
using static Dimenship.Core.Tests.Simulation.CoreVessel;

namespace Dimenship.Core.Tests.Orders;

/// <summary>That <see cref="CoreWitness"/> catches each rule broken, and finds nothing in play that breaks none.</summary>
public class CoreWitnessTests
{
    /// <summary>Three factories on a computer with room for one at work: C works, and A and then B wait.</summary>
    private static SimulationEngine WithALine()
    {
        var engine = CoreVessel.Of(3).Computer(8_000, perProgramStep: 50, simulation: 8_000).Engine();
        foreach (var id in new[] { C, A, B })
        {
            Ordered(engine, id, 1);
            Until(engine, () => Room(engine, id).Batch is { } batch && (batch.StartedLots > 0 || batch.AskedAtTick is not null));
        }

        return engine;
    }

    private static string? Judged(SimulationEngine engine, Action<SimulationEngine> tick)
    {
        var witness = new CoreWitness();
        witness.Look(engine);
        tick(engine);
        return witness.Judge(engine);
    }

    private static void Start(SimulationEngine engine, ExecutorId id)
    {
        Room(engine, id).Batch!.StartedLots = 1;
        Room(engine, id).Batch!.AskedAtTick = null;
    }

    /// <summary>With room for one at work, and with room for none, where one works all the same.</summary>
    [TestCase(8_000)]
    [TestCase(5_000)]
    public void PlayByTheRules_HasNoFault(long capacity)
    {
        var engine = CoreVessel.Of(3).Computer(capacity, perProgramStep: 50).Engine();
        var orders = new[] { C, A, B }.Select(id => Ordered(engine, id, 1)).ToList();
        var witness = new CoreWitness();
        for (var i = 0; i < 60; i++)
        {
            witness.Look(engine);
            engine.Advance(1);
            Assert.That(witness.Judge(engine), Is.Null, $"tick {engine.State.Clock.Tick}");
        }

        Assert.That(orders, Has.All.Matches<Order>(o => o.IsFinished), "fixture: the whole line had its turn");
        Assert.That(witness.Waited.Any, Is.GreaterThan(witness.Waited.Several).And.GreaterThan(0));
    }

    [Test]
    public void ABatchStartedOverTheLimit_WhileAnotherRoomWorks_IsAFault() =>
        Assert.That(Judged(WithALine(), e => Start(e, A)), Does.StartWith("factory_a started a batch with 11750 of 8000 micro-cores in use"));

    [Test]
    public void AStartPastSomebodyWhoAskedEarlier_IsAFault() =>
        Assert.That(Judged(WithALine(), e =>
        {
            Room(e, C).Batch = null;
            Start(e, B);
        }), Does.StartWith("factory_b started").And.Contains("before factory_a"));

    [Test]
    public void AWaitWhileNobodyWorks_IsAFault()
    {
        var engine = WithALine();
        Room(engine, C).Batch = null;

        Assert.That(Judged(engine, _ => { }), Does.Contain("no room works"));
    }

    [Test]
    public void APlaceInTheLineThatMoves_IsAFault() =>
        Assert.That(Judged(WithALine(), e => Room(e, A).Batch!.AskedAtTick++), Does.StartWith("factory_a has asked since"));

    [Test]
    public void ASumThatMissesSomething_IsAFault() =>
        Assert.That(Judged(WithALine(), e => e.State.Vessel.Computer!.SimulationOpen = true), Does.StartWith("the computer reads 7750 in use"));

    [Test]
    public void ARoomThatNeedNotWait_IsToldApart()
    {
        var engine = WithALine();
        Assert.That(CoreWitness.FalseWait(engine, Room(engine, A)), Is.Null);
        Assert.That(CoreWitness.FalseWait(engine, Room(engine, C)), Is.Not.Null, "it works");

        Room(engine, C).Batch = null;
        Assert.That(CoreWitness.FalseWait(engine, Room(engine, A)), Is.Not.Null);
        Assert.That(CoreWitness.FalseWait(engine, Room(engine, B)), Is.Null, "A is before it");
    }
}
