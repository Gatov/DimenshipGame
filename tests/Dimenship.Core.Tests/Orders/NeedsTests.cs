using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// What every order together still needs made (reactor program spec, Decision 2), read off worlds the
/// engine reached. A bulkhead is one factory run of 800 kg of Basic Metals and four Components, and a press
/// run of sixteen Components takes 80 kg.
/// </summary>
public class NeedsTests
{
    private static Needs Over(SimulationEngine engine) => Collaborators.Over(engine.Catalog, engine.State).Needs;

    private static CallTally Promised(ItemId item, long quantity)
    {
        var tally = new CallTally();
        var recipe = Shipped.Catalog.Schematics.ForOutput(item).First() with { Output = new ItemAmount(item, quantity) };
        tally.Call(Room(WithHold(), ReactorA), new RoomDecision(item, recipe, 1, null, Array.Empty<ProgramTask>(), Array.Empty<ItemAmount>(), CallRefusal.None));
        return tally;
    }

    private static long StillToMake(SimulationEngine engine) => Over(engine).StillToMake(BasicMetals, null);

    [Test]
    public void WhatOrdersTake_LessWhatStorageHasFree_IsStillToMake()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 500_000));
        Assert.That(StillToMake(engine), Is.Zero, "nothing is ordered");
        Assert.That(engine.Snapshot.Needs, Is.Empty);

        Order(engine, Bulkhead, 2_000);
        Assert.That(StillToMake(engine), Is.EqualTo(1_100_000));
        Assert.That(engine.Snapshot.Needs, Is.EqualTo(new[] { new NeedReading(BasicMetals, 1_100_000, 0, 1, 0) }));

        Order(engine, Bulkhead, 2_000);
        Assert.That(StillToMake(engine), Is.EqualTo(2_700_000));
        Assert.That(Over(engine).StillToMake(BasicMetals, null, Promised(BasicMetals, 2_700_000)), Is.Zero, "what another reactor has promised");
        Assert.That(engine.Snapshot.Needs, Is.EqualTo(new[] { new NeedReading(BasicMetals, 2_700_000, 0, 2, 0) }));
    }

    /// <summary>
    /// An order has spoken for all that goes home from a room on its batch, so parts in such a room answer nobody else.
    /// A call is decided before any batch is made, and has to say so of a room it is about to give one.
    /// </summary>
    [Test]
    public void PartsGoingHome_AnswerNobodyElse_OnceTheCallGivesTheirRoomToAnOrder()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 500_000));
        var job = Job(engine, Order(engine, Component, 16_000, PressComponents, FactoryA));
        engine.State.Vessel.Storages.Single(s => s.Id == FactoryABuffer).Stock.Add(new StoredItem(Component, 10_000));
        Room(engine, FactoryB).Standing.Add(new ProgramTask(AssembleModules, 2));
        var needs = Over(engine);
        var tally = new CallTally();
        Assert.That(needs.StillToMake(Component, null, tally), Is.EqualTo(22_000), "fixture: 32 wanted, 10 going home");

        tally.Call(Room(engine, FactoryA), Calls(job));

        var decided = needs.StillToMake(Component, null, tally);
        PressComponentsInAlpha(engine, job);
        Assert.That((decided, needs.StillToMake(Component, null)), Is.EqualTo((32_000L, 32_000L)), "decided, and made");
    }

    /// <summary>Two runs of 80 kg are ordered and 100 kg is there. A kit takes its metal and its run's asking together, decided or made.</summary>
    [Test]
    public void AKitDecidedForAnOrder_LeavesItNeedingWhatItNeeded()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 100_000));
        var job = Job(engine, Order(engine, Component, 32_000, PressComponents, FactoryA));
        var tally = new CallTally();
        Assert.That(StillToMake(engine), Is.EqualTo(60_000));

        tally.Call(Room(engine, FactoryA), Calls(job));

        Assert.That(Over(engine).StillToMake(BasicMetals, null, tally), Is.EqualTo(60_000));
    }

    /// <summary>A call of one batch for an ordered job.</summary>
    private static RoomDecision Calls(TaskInstance job)
    {
        var recipe = Shipped.Catalog.Schematics.Get(job.Produce.Schematic);
        return new RoomDecision(recipe.Output.Item, recipe, 1, job, Array.Empty<ProgramTask>(), Array.Empty<ItemAmount>(), CallRefusal.None);
    }

    [Test]
    public void AHeldOrder_NeedsNothing_UntilItIsReleased()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 500_000));
        var order = Order(engine, Bulkhead, 2_000);

        engine.HoldOrder(order.Id);
        Assert.That(StillToMake(engine), Is.Zero);
        engine.ReleaseOrder(order.Id);
        Assert.That(StillToMake(engine), Is.EqualTo(1_100_000));
    }

    /// <summary>Storage holds exactly one kit's metal, so a kit counted as taken after it left storage would read as 800 kg short.</summary>
    [Test]
    public void ACalledKit_IsNotNeededAgain_WhileItTravels()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 800_000), new ItemAmount(Component, 4_000));
        var order = Order(engine, Bulkhead, 1_000);
        Assert.That(StillToMake(engine), Is.Zero);

        while (Room(engine, FactoryA).Batch is not { Started: > 0 })
        {
            engine.Advance(1);
            Assert.That(StillToMake(engine), Is.Zero, $"tick {engine.State.Clock.Tick}");
            Assert.That(engine.State.Clock.Tick, Is.LessThan(200), "fixture: the run starts");
        }

        Assert.That(order.Jobs, Has.Count.EqualTo(1), "fixture: one bulkhead run and nothing else");
    }

    /// <summary>
    /// Two orders of one bulkhead and one kit's metal. The first is held with its kit on the way: the metal
    /// comes back, on the belt and then from the room, and must count for the second at every tick of it.
    /// </summary>
    [Test]
    public void MetalOnItsWayBack_IsComing_AndIsNotMadeAgain()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 800_000), new ItemAmount(Component, 8_000));
        var first = Order(engine, Bulkhead, 1_000);
        var second = Order(engine, Bulkhead, 1_000);
        Assert.That(StillToMake(engine), Is.EqualTo(800_000));

        engine.Advance(6);
        Assert.That(Hauls(engine, HaulPurpose.Call).Sum(h => h.LoadedQuantity - h.MovedQuantity), Is.Positive, "fixture: some of the kit is aboard");
        engine.HoldOrder(first.Id);

        Assert.That(StillToMake(engine), Is.Zero);
        var sawComing = false;
        while (Room(engine, FactoryA).Batch is null)
        {
            engine.Advance(1);
            sawComing |= Over(engine).Coming(BasicMetals) > 0;
            Assert.That(StillToMake(engine), Is.Zero, $"tick {engine.State.Clock.Tick}");
            Assert.That(engine.State.Clock.Tick, Is.LessThan(500), "fixture: the second order calls the metal");
        }

        Assert.That(sawComing, Is.True, "fixture: metal was on its way back");
        Assert.That(second.Jobs, Does.Contain(Room(engine, FactoryA).Batch!.Job));
    }

    [Test]
    public void TheLargestJob_DoesNotOverflow()
    {
        var engine = WithHold(new ItemAmount(Component, 4_000));
        var order = Order(engine, Bulkhead, 1_000);
        var job = Job(engine, order, order.Jobs.Count - 1);
        job.Replace(new TaskScript(job.Produce with { Runs = int.MaxValue }));

        Assert.That(StillToMake(engine), Is.EqualTo(int.MaxValue * 800_000L));
    }

    /// <summary>Two batches of bulkheads Factory Beta's program chose and cannot load: 1,600 kg of metal and eight Components.</summary>
    private static SimulationEngine BetaWaitsForBulkheads(params ItemAmount[] stock)
    {
        var engine = WithFactoryBeta(stock);
        Room(engine, FactoryB).Standing.Add(new ProgramTask(AssembleBulkheads, 2));
        return engine;
    }

    /// <summary>A batch Factory Alpha is on, its kit still to come, for an order or for nobody's.</summary>
    private static void PressComponentsInAlpha(SimulationEngine engine, TaskInstance? ordered)
    {
        var job = ordered;
        if (job is null)
        {
            job = new TaskInstance
            {
                Id = engine.State.Tasks.Mint(),
                Script = new TaskScript(new Produce(PressComponents, 1)),
                ExecutorId = FactoryA,
                EnqueuedAtTick = 0,
            };
            engine.State.Tasks.Add(job);
        }

        Room(engine, FactoryA).Batch = new Batch { Job = job.Id, Kits = 1 };
    }

    [Test]
    public void WhatAWaitingJobLacks_IsNeededByEveryFacilityButItself()
    {
        var engine = BetaWaitsForBulkheads(new ItemAmount(Component, 3_000));
        var needs = Over(engine);

        Assert.That(needs.StillToMake(Component, FactoryA), Is.EqualTo(5_000));
        Assert.That(needs.StillToMake(Component, FactoryB), Is.Zero, "a facility does not see its own shortage");
        Assert.That(needs.StillToMake(Component, null), Is.EqualTo(5_000));
        Assert.That(needs.All(), Is.EqualTo(new[]
        {
            new NeedReading(BasicMetals, 1_600_000, 0, 0, 1), new NeedReading(Component, 5_000, 0, 0, 1),
        }));
    }

    [Test]
    public void PartsNobodyOrdered_AreComingForANeed_AndPartsForAnOrderAreNot()
    {
        var engine = BetaWaitsForBulkheads(new ItemAmount(Component, 3_000));
        PressComponentsInAlpha(engine, ordered: null);
        Assert.That(Over(engine).StillToMake(Component, FactoryC), Is.Zero);

        engine = BetaWaitsForBulkheads(new ItemAmount(Component, 3_000));
        var order = Order(engine, Component, 16_000, PressComponents, FactoryA);
        Room(engine, FactoryB).Standing.Add(new ProgramTask(AssembleBulkheads, 2));
        PressComponentsInAlpha(engine, Job(engine, order));
        Assert.That(Over(engine).StillToMake(Component, FactoryC), Is.EqualTo(5_000));
    }

    [Test]
    public void AnOrdersOwnParts_AreNoNeed()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 8_000_000));
        Order(engine, Bulkhead, 4_000);

        Assert.That(Over(engine).StillToMake(Component, FactoryB), Is.Zero);
    }

    [Test]
    public void AWaitingJobsMetal_IsNeededBesideTheOrders()
    {
        var engine = BetaWaitsForBulkheads(new ItemAmount(Component, 100_000));
        Order(engine, Bulkhead, 1_000);
        Room(engine, FactoryB).Standing.Add(new ProgramTask(AssembleBulkheads, 2));

        Assert.That(Over(engine).All(), Is.EqualTo(new[] { new NeedReading(BasicMetals, 2_400_000, 0, 1, 1) }));
    }

    [Test]
    public void ReactorGoods_AreWhatAReactorMakesWithoutBeingAsked() =>
        Assert.That(Over(Shipped.Engine()).ReactorGoods, Is.EqualTo(new[] { BasicMetals, TechnicalMaterials }));
}
