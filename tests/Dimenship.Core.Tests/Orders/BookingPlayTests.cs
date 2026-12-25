using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Programs;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// What booking does to play (tasks book their material spec, Decisions 2 and 3): a load takes only what is set aside for
/// its task, and a need is what tasks lack. Who is handed what is <c>BookingsTests</c>.
/// </summary>
public class BookingPlayTests
{
    private const long Kit = 80_000;

    private static NeedReading? Need(SimulationEngine engine, ItemId item) => engine.Snapshot.Needs.SingleOrDefault(n => n.Item == item);

    private static RoomState Reading(SimulationEngine engine, ExecutorId room) =>
        engine.Snapshot.Executors.Single(e => e.Id == room).Room!;

    private static void Accept(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    /// <summary>Two press runs ordered, the first at Factory Alpha, which never loads, and metal for one of them.</summary>
    private static (SimulationEngine Engine, OrderId First) TheMetalOfOneRunIsTheFirstOrders()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, Kit));
        Run(engine, FactoryA, "Never loads", SpecPrograms.Job(new Core.Programs.TakeOrderedWork(SpecPrograms.Batches(1))));
        var first = Order(engine, Component, 16_000, PressComponents, FactoryA);
        Order(engine, Component, 16_000, PressComponents, FactoryB);
        return (engine, first.Id);
    }

    [Test]
    public void ALowerOrder_CannotLoadWhatAHigherOneBooked()
    {
        var (engine, _) = TheMetalOfOneRunIsTheFirstOrders();

        engine.Advance(50);

        Assert.That(Room(engine, FactoryB).Batch, Is.Null);
        Assert.That((Reading(engine, FactoryB).Wait, Reading(engine, FactoryB).Missing),
            Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(BasicMetals, Kit))));
    }

    [Test]
    public void ACancelledOrder_FreesWhatItHeld()
    {
        var (engine, first) = TheMetalOfOneRunIsTheFirstOrders();
        engine.Advance(5);

        Accept(engine, new CancelOrder(first));
        engine.Advance(1);

        Assert.That(Room(engine, FactoryB).Batch, Is.Not.Null);
    }

    /// <summary>What <c>TOP GETS MATERIAL FIRST</c> says of UP.</summary>
    [Test]
    public void AnOrderMovedUp_TakesTheStockOfTheOnesBelow()
    {
        var (engine, _) = TheMetalOfOneRunIsTheFirstOrders();
        engine.Advance(5);

        Accept(engine, new RankOrder(engine.State.Orders.Ranked[1].Id, 0));
        engine.Advance(1);

        Assert.That(Room(engine, FactoryB).Batch, Is.Not.Null);
    }

    [Test]
    public void StockThatLands_GoesToTheTopmostTaskThatLacksIt()
    {
        // Factory Beta's order is the first, though Factory Alpha is declared first.
        var engine = WithFactoryBeta();
        Order(engine, Component, 16_000, PressComponents, FactoryB);
        Order(engine, Component, 16_000, PressComponents, FactoryA);
        engine.Advance(3);

        Deposit(engine, BasicMetals, Kit);
        engine.Advance(1);

        Assert.That((Room(engine, FactoryA).Batch, Room(engine, FactoryB).Batch?.Kits), Is.EqualTo(((Core.State.Batch?)null, (int?)1)));
    }

    /// <summary>A booking is no lock: only a call or a delivery protects stock from EJECT (Decision 2).</summary>
    [Test]
    public void EjectedStock_IsNeededAgain_AtOnce()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, Kit));
        Order(engine, Component, 16_000, PressComponents);
        Assert.That(Need(engine, BasicMetals), Is.Null, "the order has its metal");

        Accept(engine, new EjectStock(BasicMetals, Kit));

        Assert.That(Need(engine, BasicMetals)?.Needed, Is.EqualTo(Kit), "with no tick");
        Assert.That(Reading(engine, FactoryA).Wait, Is.EqualTo(RoomWait.MissingMaterial));
    }

    [Test]
    public void AHeldOrder_AsksForNothing_AtOnce()
    {
        var engine = WithHold();
        var order = Order(engine, Component, 16_000, PressComponents);
        Assert.That(Need(engine, BasicMetals)?.Needed, Is.EqualTo(Kit), "fixture");

        Accept(engine, new HoldOrder(order.Id));
        Assert.That(Need(engine, BasicMetals), Is.Null);

        Accept(engine, new ReleaseOrder(order.Id));
        Assert.That(Need(engine, BasicMetals)?.Needed, Is.EqualTo(Kit));
    }

    /// <summary>An order's part is needed like metal: nobody plans it any more, so a program may answer it.</summary>
    [Test]
    public void AnOrdersPart_IsANeed_WhateverMakesIt()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 800_000));

        Order(engine, Bulkhead, 1_000);

        Assert.That(Need(engine, Component), Is.EqualTo(new NeedReading(Component, 4_000, 0, 1, 0)));
    }

    [Test]
    public void ReactorsMakeWhatTasksLack()
    {
        var engine = WithHold(new ItemAmount(Component, 4_000), new ItemAmount(MatterMix, 10_000_000));
        var order = Order(engine, Bulkhead, 1_000);
        var mix = InHold(engine, MatterMix);

        RunUntilComplete(engine, order.Id, 2_000);

        Assert.That((mix - InHold(engine, MatterMix)) / 250_000, Is.EqualTo(16), "800 kg is sixteen separations, and no more");
    }
}
