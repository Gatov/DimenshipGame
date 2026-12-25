using Dimenship.Core.Content;
using Dimenship.Core.Orders;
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
/// What tasks lack and nothing is bringing (tasks book their material spec, Decision 3), read off worlds the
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
        Assert.That(engine.Snapshot.Needs, Is.EqualTo(new[]
        {
            new NeedReading(BasicMetals, 1_100_000, 0, 1, 0), new NeedReading(Component, 8_000, 0, 1, 0),
        }));

        Order(engine, Bulkhead, 2_000);
        Assert.That(StillToMake(engine), Is.EqualTo(2_700_000));
        Assert.That(Over(engine).StillToMake(BasicMetals, null, Promised(BasicMetals, 2_700_000)), Is.Zero, "what another reactor has promised");
        Assert.That(engine.Snapshot.Needs, Is.EqualTo(new[]
        {
            new NeedReading(BasicMetals, 2_700_000, 0, 2, 0), new NeedReading(Component, 16_000, 0, 2, 0),
        }));
    }

    /// <summary>
    /// What an order makes for storage is anybody's until something books it, and what it makes for a slot is nobody
    /// else's (Decision 3). A call is decided before any batch is made, and has to say the same of a room it is about to give one.
    /// </summary>
    [TestCase(false, 1_000)]
    [TestCase(true, 0)]
    public void AnOrdersGoods_AreComing_UnlessTheyLeaveStorage(bool elsewhere, long coming)
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 6_000_000));
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(Bulkhead, 1_000), elsewhere ? FactoryBBuffer : null));
        var job = Job(engine, engine.State.Orders.Find(((CommandAccepted)engine.Execute(new PlaceOrder(plan))).Order!.Value)!);
        var needs = Over(engine);
        Assert.That(needs.Coming(Bulkhead), Is.Zero, "not until its run is loaded");
        var tally = new CallTally();

        tally.Call(Room(engine, job.ExecutorId), Calls(job));

        var decided = needs.Coming(Bulkhead, null, tally);
        Room(engine, job.ExecutorId).Batch = new Batch { Job = job.Id, Kits = 1 };
        Assert.That((decided, needs.Coming(Bulkhead)), Is.EqualTo((coming, coming)), "decided, and made");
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

    /// <summary>Its own facility sees it too: a line further down its program is how it makes the parts itself.</summary>
    [Test]
    public void WhatAProgramsTaskLacks_IsNeeded_ByItsOwnFacilityToo()
    {
        var engine = BetaWaitsForBulkheads(new ItemAmount(Component, 3_000));
        var needs = Over(engine);

        Assert.That((needs.StillToMake(Component, FactoryA), needs.StillToMake(Component, FactoryB), needs.StillToMake(Component, null)),
            Is.EqualTo((5_000L, 5_000L, 5_000L)));
        Assert.That(needs.All(), Is.EqualTo(new[]
        {
            new NeedReading(BasicMetals, 1_600_000, 0, 0, 1), new NeedReading(Component, 5_000, 0, 0, 1),
            new NeedReading(Bulkhead, 0, 2_000, 0, 0),
        }));
    }

    /// <summary>
    /// A task a program made answers the need before it starts, for everybody but the facility it is in: that one would
    /// read no need, drop it, and make it again a tick later.
    /// </summary>
    [Test]
    public void AProgramsTaskNotStarted_IsComing_ForEverybodyButItsOwnFacility()
    {
        var engine = BetaWaitsForBulkheads(new ItemAmount(Component, 3_000));
        Room(engine, FactoryA).Standing.Add(new ProgramTask(PressComponents, 1));
        var needs = Over(engine);

        Assert.That((needs.StillToMake(Component, FactoryB), needs.StillToMake(Component, FactoryA)), Is.EqualTo((0L, 5_000L)));
    }

    /// <summary>One run answers the need whoever it is for, once it is loaded.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public void PartsBeingMade_AreComing_WhoeverOrderedThem(bool ordered)
    {
        var engine = WithFactoryBeta(new ItemAmount(Component, 3_000));
        var order = ordered ? Order(engine, Component, 16_000, PressComponents, FactoryA) : null;
        Room(engine, FactoryB).Standing.Add(new ProgramTask(AssembleBulkheads, 2));
        Assert.That(Over(engine).StillToMake(Component, FactoryC), Is.EqualTo(5_000), "not until its run is loaded");

        PressComponentsInAlpha(engine, order is null ? null : Job(engine, order));

        Assert.That(Over(engine).StillToMake(Component, FactoryC), Is.Zero);
    }

    [Test]
    public void AWaitingJobsMetal_IsNeededBesideTheOrders()
    {
        var engine = BetaWaitsForBulkheads(new ItemAmount(Component, 100_000));
        Order(engine, Bulkhead, 1_000);
        Room(engine, FactoryB).Standing.Add(new ProgramTask(AssembleBulkheads, 2));

        Assert.That(Over(engine).All(), Is.EqualTo(new[]
        {
            new NeedReading(BasicMetals, 2_400_000, 0, 1, 1), new NeedReading(Bulkhead, 0, 2_000, 0, 0),
        }));
    }

    [Test]
    public void ReactorGoods_AreWhatAReactorMakesWithoutBeingAsked() =>
        Assert.That(Over(Shipped.Engine()).ReactorGoods, Is.EqualTo(new[] { BasicMetals, TechnicalMaterials }));
}
