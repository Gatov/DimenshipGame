using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// The shipped starting programs in play (tasks book their material spec, Decision 4): each makes what is queued, and stops at
/// a task it cannot start until the player queues what it lacks, or writes a program that makes it.
/// </summary>
public class StartingProgramTests
{
    private static (RoomWait, ItemAmount?, bool) Says(SimulationEngine engine, ExecutorId room) =>
        (Room(engine, room).Wait, Room(engine, room).Missing, Room(engine, room).SomebodyIsMakingIt);

    private static (RoomWait, ItemAmount?, bool) NobodyMakesComponents => (RoomWait.MissingMaterial, new ItemAmount(Component, 4_000), false);

    [Test]
    public void OnAVesselWithOneFactory_BulkheadsStopForWantOfComponents()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 2_000_000));
        Order(engine, Bulkhead, 2_000);

        engine.Advance(5);
        Assert.That(Says(engine, FactoryA), Is.EqualTo(NobodyMakesComponents));

        engine.Advance(495);
        Assert.That(Says(engine, FactoryA), Is.EqualTo(NobodyMakesComponents));
        Assert.That((Room(engine, FactoryA).Batch, InHold(engine, Component)), Is.EqualTo(((Batch?)null, 0L)));
    }

    [Test]
    public void ComponentsQueuedAboveThem_GetThemGoing()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 2_000_000));
        var bulkheads = Order(engine, Bulkhead, 2_000);
        engine.Advance(5);

        var components = Order(engine, Component, 16_000, PressComponents, FactoryA);
        Assert.That(engine.Execute(new RankOrder(components.Id, 0)), Is.TypeOf<CommandAccepted>());

        RunUntilComplete(engine, components.Id, 1_000);
        RunUntilComplete(engine, bulkheads.Id, 1_000);
    }

    [Test]
    public void ASecondFactoryOnBasic_DoesNotHelp()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 2_000_000));
        Order(engine, Bulkhead, 2_000, AssembleBulkheads, FactoryA);

        engine.Advance(50);

        Assert.That(Says(engine, FactoryA), Is.EqualTo(NobodyMakesComponents));
        Assert.That(Room(engine, FactoryB).Wait, Is.EqualTo(RoomWait.NoOrders));
    }

    [Test]
    public void BasicReactor_TakesItsQueueFirst()
    {
        var engine = WithHold(new ItemAmount(MatterMix, 5_000_000));
        Order(engine, Component, 16_000, PressComponents);
        var stock = Order(engine, TechnicalMaterials, 1_250);

        engine.Advance(1);

        Assert.That(Room(engine, ReactorA).Batch!.Job, Is.EqualTo(stock.Jobs.Single()), "though metal is needed");
    }

    /// <summary>A stop the player ends, as a factory's is (Decision 10): nothing else in the queue, and no need, is passed ahead of it.</summary>
    [Test]
    public void AQueuedTaskAReactorCannotStart_StopsIt()
    {
        var engine = WithHold(new ItemAmount(Hydrogen, 1_000_000));
        var stock = Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorA);
        Order(engine, Component, 16_000, PressComponents);

        engine.Advance(200);

        Assert.That(InHold(engine, BasicMetals), Is.Zero);
        Assert.That((Room(engine, ReactorA).Wait, Room(engine, ReactorA).Missing?.Item), Is.EqualTo((RoomWait.MissingMaterial, (ItemId?)MatterMix)));

        engine.Execute(new CancelOrder(stock.Id));
        engine.Advance(1);

        Assert.That(JobRecipe.SetupOf(engine.State.Tasks.Task(Room(engine, ReactorA).Batch!.Job)!.Job), Is.EqualTo(SynthesizeBasic));
    }
}
