using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// The reactor on need (<c>docs/superpowers/specs/2026-12-18-reactor-program-design.md</c>, Decisions 2 to 5
/// and 7): nobody orders it to make what an order's factory jobs take; it reads what every order together
/// still needs, runs its program and makes it. Every world here is played under <see cref="MaterialLedger"/>,
/// so material a batch of nobody's order lost on its way would fail the test it happened in.
/// </summary>
public class ReactorTests
{
    private const long Kg = 1_000;

    private static FacilityInstance Alpha(SimulationEngine engine) => Room(engine, ReactorA);

    private static (RoomWait Wait, ItemAmount? Missing, bool Somebody) Says(SimulationEngine engine, ExecutorId room)
    {
        var read = engine.Snapshot.Executors.Single(e => e.Id == room).Room!;
        return (read.Wait, read.Missing, read.SomebodyIsMakingIt);
    }

    private static SchematicId? BatchRecipe(SimulationEngine engine, ExecutorId reactor) =>
        Room(engine, reactor).Batch is { } batch ? JobRecipe.SetupOf(engine.State.Tasks.Task(batch.Job)!.Job) : null;

    /// <summary>Advances until <paramref name="done"/>, writing down each batch Reactor Alpha calls: its recipe and its kits.</summary>
    private static List<(string Recipe, int Lots)> Called(SimulationEngine engine, Func<bool> done, long limit, string what)
    {
        var called = new List<(string, int)>();
        Batch? last = null;
        new MaterialLedger(engine).AdvanceUntil(
            () =>
            {
                if (Alpha(engine).Batch is { } batch && !ReferenceEquals(batch, last))
                {
                    last = batch;
                    called.Add((BatchRecipe(engine, ReactorA)!.Value.Value, batch.Lots));
                }

                return done();
            },
            limit,
            what);
        return called;
    }

    /// <summary>The defect the design exists for: storage has one bulkhead's metal and two orders count on it.</summary>
    [Test]
    public void TwoOrdersCountingOnTheSameMetal_BothFinish()
    {
        var engine = WithHold(
            new ItemAmount(BasicMetals, 800 * Kg), new ItemAmount(Component, 8_000), new ItemAmount(MatterMix, 10_000 * Kg));
        var first = Order(engine, Bulkhead, 1_000);
        var second = Order(engine, Bulkhead, 1_000);

        new MaterialLedger(engine).AdvanceUntil(
            () => first.State == OrderState.Complete && second.State == OrderState.Complete, 2_000, "both orders complete");

        Assert.That(InHold(engine, Bulkhead), Is.EqualTo(2_000));
    }

    [Test]
    public void TwoReactors_NeverMakeMoreThanIsNeeded()
    {
        var engine = WithReactorBeta(new ItemAmount(Component, 8_000), new ItemAmount(MatterMix, 20_000 * Kg));
        var order = Order(engine, Bulkhead, 2_000);

        var ledger = new MaterialLedger(engine);
        ledger.Advance(1);
        Assert.That((Alpha(engine).Batch?.Lots, Room(engine, ReactorB).Batch?.Lots), Is.EqualTo(((int?)500, (int?)500)), "of 1,600 kg, 500 at a time");

        ledger.AdvanceUntil(() => order.State == OrderState.Complete, 2_000, "the order completes");
        ledger.Advance(300);
        Assert.That(InHold(engine, BasicMetals), Is.Zero);
        Assert.That(InHold(engine, MatterMix), Is.EqualTo(12_000 * Kg));
    }

    [Test]
    public void ANeedSmallerThanARun_MakesThatMuch()
    {
        var engine = WithHold(
            new ItemAmount(BasicMetals, 799 * Kg), new ItemAmount(Component, 4_000), new ItemAmount(MatterMix, 10_000 * Kg));
        Order(engine, Bulkhead, 1_000);

        new MaterialLedger(engine).Advance(1);

        Assert.That((BatchRecipe(engine, ReactorA), Alpha(engine).Batch?.Lots), Is.EqualTo(((SchematicId?)SeparateBasic, (int?)1)));
    }

    [Test]
    public void AReactor_TurnsToHydrogen_ForOneJob_AndGoesBack()
    {
        var engine = WithHold(new ItemAmount(Hydrogen, 5_000 * Kg), new ItemAmount(Component, 4_000));
        var order = Order(engine, Bulkhead, 1_000);
        new MaterialLedger(engine).Advance(1);
        Assert.That((BatchRecipe(engine, ReactorA), Alpha(engine).Batch?.Lots), Is.EqualTo(((SchematicId?)SynthesizeBasic, (int?)50)));

        Deposit(engine, MatterMix, 10_000 * Kg);
        var called = Called(engine, () => order.State == OrderState.Complete, 2_000, "the order completes");

        Assert.That(called, Is.EqualTo(new[] { ("synthesize_basic", 50), ("separate_basic", 500), ("separate_basic", 250) }), "50 kg of 800 came from void dust");
    }

    [TestCase(250_000, "separate_basic", 50)]
    [TestCase(249_999, "synthesize_basic", 50)]
    public void ExactlyOneRunOfMatterMix_IsUsed(long matterMix, string recipe, int kilograms)
    {
        var engine = WithHold(
            new ItemAmount(MatterMix, matterMix), new ItemAmount(Hydrogen, 5_000 * Kg), new ItemAmount(Component, 4_000));
        Order(engine, Bulkhead, 1_000);

        new MaterialLedger(engine).Advance(1);

        Assert.That((BatchRecipe(engine, ReactorA)?.Value, Alpha(engine).Batch?.Lots), Is.EqualTo((recipe, (int?)kilograms)));
    }

    [Test]
    public void TechnicalMaterials_WaitForMetal_ThenAreMade()
    {
        var engine = WithHold(new ItemAmount(MatterMix, 20_000 * Kg));
        var order = Order(engine, Design("evidence", Surveyor));

        var called = Called(engine, () => order.State == OrderState.Complete, 3_000, "the bot is in its hangar");

        Assert.That(called, Is.EqualTo(new[] { ("separate_basic", 65), ("separate_technical", 500), ("separate_technical", 500), ("separate_technical", 400) }));
    }

    [Test]
    public void AStockOrder_MakesItsFullAmount_WhateverStorageHolds()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 2_000 * Kg), new ItemAmount(MatterMix, 20_000 * Kg));
        var order = Order(engine, BasicMetals, 1_000 * Kg);
        Assert.That(order.State, Is.EqualTo(OrderState.Active));

        var called = Called(engine, () => order.State == OrderState.Complete, 2_000, "the stock order completes");

        Assert.That(called, Is.EqualTo(new[] { ("separate_basic", 500), ("separate_basic", 500) }));
        Assert.That(InHold(engine, BasicMetals), Is.EqualTo(3_000 * Kg));
    }

    /// <summary>Basic Reactor takes its queue first (tasks book their material spec, Decision 4), and what tasks lack after it.</summary>
    [Test]
    public void AStockOrder_IsMadeBeforeNeeds()
    {
        var engine = WithHold(new ItemAmount(Component, 4_000), new ItemAmount(MatterMix, 20_000 * Kg));
        var stock = Order(engine, BasicMetals, 100 * Kg);
        var bulkhead = Order(engine, Bulkhead, 1_000);

        var called = Called(engine, () => bulkhead.State == OrderState.Complete, 2_000, "the bulkhead is made");

        Assert.That(stock.State, Is.EqualTo(OrderState.Complete));
        Assert.That(called, Is.EqualTo(new[] { ("separate_basic", 100), ("separate_basic", 500), ("separate_basic", 200) }), "the stock, then what the bulkhead lacks beside it");
    }

    [Test]
    public void AReactorGood_IsOrderedToStorageOnly_WhatsoeverThePlanSays()
    {
        var engine = Shipped.StockedEngine();
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(BasicMetals, 100 * Kg)));
        Assert.That(plan.Refusal, Is.Null);

        var placed = engine.Execute(new PlaceOrder(plan with { Request = plan.Request with { Destination = FactoryABuffer } }));

        Assert.That((placed as CommandRefused)?.Reason, Is.EqualTo("Basic Metals can be ordered to storage only."));
        Assert.That(engine.State.Orders.All, Is.Empty);
    }

    /// <summary>The batch is nobody's order's, so it is finished (Decision 7), and then nothing of it is left behind.</summary>
    [Test]
    public void CancellingAFactoryOrder_LetsTheReactorFinish()
    {
        var engine = WithHold(new ItemAmount(Component, 4_000), new ItemAmount(MatterMix, 20_000 * Kg));
        var order = Order(engine, Bulkhead, 1_000);
        var ledger = new MaterialLedger(engine);
        ledger.Advance(10);
        var job = Alpha(engine).Batch!.Job;
        Assert.That(engine.State.Orders.Owning(job), Is.Null);

        Assert.That(engine.Execute(new CancelOrder(order.Id)), Is.TypeOf<CommandAccepted>());
        Assert.That(Alpha(engine).Batch?.Lots, Is.EqualTo(500), "the batch goes on");
        ledger.AdvanceUntil(() => Alpha(engine).Batch is null, 500, "the batch is finished");
        ledger.AdvanceUntil(() => InHold(engine, BasicMetals) == 500 * Kg, 200, "and its metal reaches storage");

        Assert.That(engine.State.Tasks.Task(job), Is.Null, "the job is forgotten with its batch");
        Assert.That(engine.State.Tasks.All.Where(t => t.ForJob == job), Is.Empty);
        Assert.That(Says(engine, ReactorA).Wait, Is.EqualTo(RoomWait.NothingNeeded));
        Assert.That(engine.State.Journal.Events.Where(e => e.Subject == ReactorA.Value), Is.Empty, "a batch for need is no job of the player's to read about");
    }

    [Test]
    public void HeldAndReleased_NothingIsMadeTwice()
    {
        var engine = WithHold(new ItemAmount(Component, 4_000), new ItemAmount(MatterMix, 20_000 * Kg));
        var order = Order(engine, Bulkhead, 1_000);
        var ledger = new MaterialLedger(engine);
        ledger.Advance(30);
        engine.HoldOrder(order.Id);
        ledger.Advance(200);
        engine.ReleaseOrder(order.Id);

        ledger.AdvanceUntil(() => order.State == OrderState.Complete, 1_000, "the order completes");
        ledger.Advance(300);

        Assert.That(InHold(engine, BasicMetals), Is.InRange(0, 50 * Kg));
    }

    [Test]
    public void ALockedRecipe_IsNotMade_AndTheReactorSaysSo()
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.ReadyHull.WithHoldStock(new[]
        {
            new ItemAmount(Component, 4_000), new ItemAmount(MatterMix, 10_000 * Kg), new ItemAmount(Hydrogen, 5_000 * Kg),
        }));
        state.Progress.UnlockedSchematics.Remove(SeparateBasic);
        var engine = new SimulationEngine(Shipped.Catalog, state);
        Order(engine, Bulkhead, 1_000);

        new MaterialLedger(engine).Advance(50);

        var alpha = engine.Snapshot.Executors.Single(e => e.Id == ReactorA).Room!;
        Assert.That((Alpha(engine).Batch, alpha.Wait, alpha.Recipe), Is.EqualTo(((Batch?)null, RoomWait.RecipeLocked, (SchematicId?)SeparateBasic)));
        Assert.That(Says(engine, FactoryA), Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(BasicMetals, 800 * Kg), false)),
            "the lines after the locked one are not tried, so nobody is making the metal");
    }

    /// <summary>What a reactor lacks is the first line it read, and any of them will do (Decision 6).</summary>
    [Test]
    public void WithNothingToMakeItFrom_TheReactorNamesEverySourceItTried()
    {
        var engine = WithHold(new ItemAmount(Component, 4_000));
        Order(engine, Bulkhead, 1_000);
        engine.Advance(1);

        var alpha = engine.Snapshot.Executors.Single(e => e.Id == ReactorA).Room!;
        Assert.That(Says(engine, ReactorA), Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(MatterMix, 250 * Kg), true)), "the extractor brings void dust");
        Assert.That(alpha.AnyOf, Is.EqualTo(new[] { MatterMix, Hydrogen }));
        Assert.That(Says(engine, FactoryA), Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(BasicMetals, 800 * Kg), true)));
    }

    /// <summary>Technical Materials come from Matter Mix alone, so with none and no miner nobody is making them.</summary>
    [Test]
    public void AReactorThatIsStuck_IsNoHelpToAFactory()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 1_000 * Kg), new ItemAmount(Hydrogen, 5_000 * Kg));
        Order(engine, Design("evidence", Surveyor));
        engine.Advance(1);

        Assert.That(Says(engine, ReactorA), Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(MatterMix, 250 * Kg), false)));
        Assert.That(Says(engine, FactoryA), Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(TechnicalMaterials, 35 * Kg), false)));
    }

    [Test]
    public void ItsOnlyStockOrderHeld_TheReactorSaysSo()
    {
        var engine = Shipped.StockedEngine();
        var order = Order(engine, BasicMetals, 100 * Kg);
        engine.HoldOrder(order.Id);
        engine.Advance(1);

        Assert.That(Says(engine, ReactorA).Wait, Is.EqualTo(RoomWait.OrdersHeld));
    }

    [Test]
    public void SavedInTheMiddleOfANeedBatch_ContinuesIdentically()
    {
        SimulationEngine MidBatch()
        {
            var engine = WithHold(new ItemAmount(Component, 8_000), new ItemAmount(MatterMix, 20_000 * Kg));
            Order(engine, Bulkhead, 2_000);
            engine.Advance(60);
            Assert.That(Alpha(engine).Batch, Is.Not.Null.With.Property("StartedLots").GreaterThan(0), "fixture: mid-batch");
            return engine;
        }

        var reference = MidBatch();
        reference.Advance(500);

        var read = WorldSave.Read(WorldSave.Write(Shipped.Catalog, MidBatch().State), Shipped.Catalog, Shipped.ReadyScenarios);
        Assert.That(read.Succeeded, Is.True, string.Join("\n", read.Errors));
        var loaded = new SimulationEngine(Shipped.Catalog, read.State!);
        loaded.Advance(500);

        Assert.That(WorldSave.Write(Shipped.Catalog, loaded.State), Is.EqualTo(WorldSave.Write(Shipped.Catalog, reference.State)));
    }

    /// <summary>A job nothing names is work no tick reaches; a need batch's job and its batch must agree.</summary>
    [TestCase("no batch", "tasks.tasks")]
    [TestCase("other kits", "batch.job")]
    public void ASavedNeedBatch_ThatPlayCouldNotLeave_IsReported(string broken, string path)
    {
        var engine = WithHold(new ItemAmount(Component, 4_000), new ItemAmount(MatterMix, 20_000 * Kg));
        Order(engine, Bulkhead, 1_000);
        engine.Advance(1);
        var job = engine.State.Tasks.Task(Alpha(engine).Batch!.Job)!;
        if (broken == "no batch")
        {
            Alpha(engine).Batch = null;
            foreach (var call in Hauls(engine, HaulPurpose.Call))
            {
                engine.State.Vessel.Transports.Single(t => t.Id == call.ExecutorId).Queue.Remove(call.Id);
                engine.State.Tasks.Forget(call.Id);
            }
        }
        else
        {
            job.Replace(new TaskScript((Produce)job.Job with { Lots = 17 }));
        }

        var read = WorldSave.Read(WorldSave.Write(Shipped.Catalog, engine.State), Shipped.Catalog, Shipped.ReadyScenarios);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Errors.Select(e => e.Path), Has.Some.Contains(path));
    }
}
