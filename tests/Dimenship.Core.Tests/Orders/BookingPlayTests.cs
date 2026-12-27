using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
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
        Run(engine, FactoryA, "Never loads", SpecPrograms.Job(new Core.Programs.TakeOrderedWork(SpecPrograms.FullRuns(1))));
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

        Assert.That((Room(engine, FactoryA).Batch, Room(engine, FactoryB).Batch?.Lots), Is.EqualTo(((Core.State.Batch?)null, (int?)16)));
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

    /// <summary>
    /// Bulkheads at Factory Alpha, which never loads, holding their four Components and 800 kg of metal, with what is given beside.
    /// </summary>
    private static SimulationEngine BulkheadsHoldFourComponents(long spareComponents)
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 800_000 + Kit), new ItemAmount(Component, 4_000 + spareComponents));
        Run(engine, FactoryA, "Never loads", SpecPrograms.Job(new Core.Programs.TakeOrderedWork(SpecPrograms.FullRuns(1))));
        Order(engine, Bulkhead, 1_000, AssembleBulkheads, FactoryA);
        return engine;
    }

    /// <summary>
    /// An order that names no recipe and no facility, as BUILD, ASSEMBLE and ORDER BULKHEADS name none. Counting the booked
    /// Components, it would be complete with nothing made.
    /// </summary>
    [Test]
    public void AGoalInStorageThatAHigherTaskBooked_IsMade()
    {
        var engine = BulkheadsHoldFourComponents(spareComponents: 0);

        var quoted = engine.PlanOrder(new OrderRequest(new ItemAmount(Component, 4_000)));
        Assert.That(quoted.Takes, Is.EqualTo(new[] { new Ingredient(BasicMetals, 20_000, 20_000, false) }), "the quote promises no booked Component");

        var order = Order(engine, Component, 4_000);
        Assert.That((order.State, order.Jobs.Count), Is.EqualTo((OrderState.Active, 1)));

        RunUntilComplete(engine, order.Id, 2_000);
        Assert.That(InHold(engine, Component), Is.EqualTo(8_000), "the Bulkheads' four, and the four ordered");
    }

    [Test]
    public void AGoalInStorageThatNoTaskBooked_CoversTheOrder()
    {
        var engine = BulkheadsHoldFourComponents(spareComponents: 4_000);

        var quoted = engine.PlanOrder(new OrderRequest(new ItemAmount(Component, 4_000)));
        Assert.That(quoted.Takes, Is.EqualTo(new[] { new Ingredient(Component, 4_000, 4_000, false) }));
        Assert.That(quoted.Takes.Select(t => WaitText.Takes(t, engine.Catalog)), Is.EqualTo(new[] { "IN STORAGE" }));

        var order = Order(engine, Component, 4_000);
        Assert.That((order.State, order.Jobs.Count), Is.EqualTo((OrderState.Complete, 0)));
    }

    /// <summary>Nothing makes Matter Mix, so an order for it has no job and is done by what storage has. What a reactor's task holds is not that.</summary>
    [Test]
    public void AnOrderWithNoJob_IsDone_OnceUnbookedStockCoversIt()
    {
        var engine = WithHold(new ItemAmount(MatterMix, 250_000));
        Run(engine, ReactorA, "Never loads", SpecPrograms.Job(new Core.Programs.TakeOrderedWork(SpecPrograms.FullRuns(1))));
        var metal = Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorA);

        var quoted = engine.PlanOrder(new OrderRequest(new ItemAmount(MatterMix, 250_000)));
        Assert.That(quoted.Takes, Is.EqualTo(new[] { new Ingredient(MatterMix, 250_000, 0, false) }));

        var mix = Order(engine, MatterMix, 250_000);
        engine.Advance(5);
        Assert.That(mix.State, Is.EqualTo(OrderState.Active), "all there is waits for the reactor");

        Accept(engine, new CancelOrder(metal.Id));
        engine.Advance(1);
        Assert.That(mix.State, Is.EqualTo(OrderState.Complete));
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
