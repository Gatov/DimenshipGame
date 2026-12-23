using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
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
/// Facilities running programs made of rules (facility programs spec, Decisions 1 to 5 and 10), in play on the
/// shipped vessel: what a job comes to, what it is cut to, how one facility's shortage sets another to work,
/// and what each says when it does nothing.
/// </summary>
public class FacilityProgramPlayTests
{
    private const long Kg = 1_000;

    private static readonly FactHolds NoJob = new(Fact.HasNoJob);

    private static RoomState Reads(SimulationEngine engine, ExecutorId room) =>
        engine.Snapshot.Executors.Single(e => e.Id == room).Room!;

    private static (RoomWait Wait, ItemAmount? Missing, bool Somebody) Says(SimulationEngine engine, ExecutorId room)
    {
        var read = Reads(engine, room);
        return (read.Wait, read.Missing, read.SomebodyIsMakingIt);
    }

    private static (string? Recipe, int? Kits) BatchOf(SimulationEngine engine, ExecutorId room) =>
        Room(engine, room).Batch is { } batch
            ? (engine.State.Tasks.Task(batch.Job)!.Produce.Schematic.Value, batch.Kits)
            : (null, null);

    /// <summary>Beta keeps bulkheads in storage: <c>if storage has Bulkheads &lt; below / job = Bulkheads, 2</c>.</summary>
    internal static void BetaStocksBulkheads(SimulationEngine engine, long below) =>
        Run(engine, FactoryB, "Stock bulkheads",
            SpecPrograms.Job(SpecPrograms.If(NoJob, new RuleStep[]
            {
                SpecPrograms.If(new StockIs(Bulkhead, Comparison.LessThan, below),
                    new RuleStep[] { new SetJob(Bulkhead, SpecPrograms.Batches(2)) }),
            })),
            SpecPrograms.LoadWhatJobNeeds);

    /// <summary>Advances until <paramref name="done"/>, writing down each batch a room calls.</summary>
    private static List<(string? Recipe, int? Kits)> Called(SimulationEngine engine, ExecutorId room, Func<bool> done, long limit, string what)
    {
        var called = new List<(string?, int?)>();
        Batch? last = null;
        new MaterialLedger(engine).AdvanceUntil(
            () =>
            {
                if (Room(engine, room).Batch is { } batch && !ReferenceEquals(batch, last))
                {
                    last = batch;
                    called.Add(BatchOf(engine, room));
                }

                return done();
            },
            limit,
            what);
        return called;
    }

    [TestCase(770, 10_000, "separate_basic", 1)]
    [TestCase(500, 10_000, "separate_basic", 6)]
    [TestCase(500, 0, "synthesize_basic", 10)]
    public void AReactor_MakesOnlyTheBatchesNeeded(long metalKg, long matterMixKg, string recipe, int batches)
    {
        var engine = WithHold(
            new ItemAmount(BasicMetals, metalKg * Kg), new ItemAmount(MatterMix, matterMixKg * Kg),
            new ItemAmount(Hydrogen, 5_000 * Kg), new ItemAmount(Component, 4_000));
        Order(engine, Bulkhead, 1_000);

        new MaterialLedger(engine).Advance(1);

        Assert.That(BatchOf(engine, ReactorA), Is.EqualTo(((string?)recipe, (int?)batches)));
    }

    [Test]
    public void AJob_IsCutToWhatItsLoadBrought()
    {
        var engine = WithHold(
            new ItemAmount(BasicMetals, 300 * Kg), new ItemAmount(MatterMix, 2_000 * Kg), new ItemAmount(Component, 4_000));
        Order(engine, Bulkhead, 1_000);
        engine.Advance(1);
        Deposit(engine, MatterMix, 10_000 * Kg);

        var called = Called(engine, ReactorA, () => InHold(engine, BasicMetals) == 0 && Room(engine, FactoryA).Batch is not null, 1_000, "the factory has its metal");

        Assert.That(called, Is.EqualTo(new (string?, int?)[] { ("separate_basic", 8), ("separate_basic", 2) }));
    }

    [Test]
    public void AnOrderedSource_IsWaitedFor()
    {
        var engine = WithHold(new ItemAmount(Hydrogen, 5_000 * Kg));
        Order(engine, BasicMetals, 100 * Kg, SeparateBasic, ReactorA);

        engine.Advance(50);

        Assert.That(BatchOf(engine, ReactorA), Is.EqualTo(((string?)null, (int?)null)));
        Assert.That(Says(engine, ReactorA), Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(MatterMix, 250 * Kg), false)));
    }

    /// <summary>
    /// The design's own case: neither program names the other factory. Alpha presses one run, which is twice
    /// what Beta lacks, and not another while those parts travel home.
    /// </summary>
    [Test]
    public void OneFactorysShortage_IsAnothersJob()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 20_000 * Kg));
        BetaStocksBulkheads(engine, below: 10_000);

        var pressed = Called(engine, FactoryA, () => Room(engine, FactoryB).Batch is not null, 200, "Beta has its parts");
        Assert.That(pressed, Is.EqualTo(new (string?, int?)[] { ("press_components", 1) }));
        Assert.That(BatchOf(engine, FactoryB), Is.EqualTo(((string?)"assemble_bulkheads", (int?)2)));

        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => InHold(engine, Bulkhead) >= 10_000, 2_000, "storage has ten");
        ledger.Advance(500);
        Assert.That(InHold(engine, Bulkhead), Is.InRange(10_000, 12_000), "two may be on their way when the tenth is counted");
    }

    /// <summary>Four bulkheads ordered from Alpha plan their own sixteen parts; Beta's two lack eight more. Two runs do for both.</summary>
    [Test]
    public void AnOrdersOwnParts_AreMadeOnce()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 20_000 * Kg));
        Program(engine, FactoryA, FullLoad, 1);
        BetaStocksBulkheads(engine, below: 5_000);
        var plan = engine.PlanOrder(new OrderRequest(
            new ItemAmount(Bulkhead, 4_000),
            Rooms: new Dictionary<SchematicId, ExecutorId> { [PressComponents] = FactoryA, [AssembleBulkheads] = FactoryA }));
        var order = engine.State.Orders.Find(((CommandAccepted)engine.Execute(new PlaceOrder(plan))).Order!.Value)!;

        var called = Called(engine, FactoryA, () => order.State == OrderState.Complete && InHold(engine, Bulkhead) >= 6_000, 2_000, "both have theirs");

        Assert.That(called.Where(c => c.Recipe == "press_components").Sum(c => c.Kits), Is.EqualTo(2));
    }

    [Test]
    public void WithNoLineForIt_NobodyIsMakingThem()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 20_000 * Kg));
        BetaStocksBulkheads(engine, below: 10_000);
        Run(engine, FactoryA, "Orders only",
            SpecPrograms.Job(SpecPrograms.If(new FactHolds(Fact.HasOrderedWork), new RuleStep[] { new TakeOrderedWork(SpecPrograms.Batches(1)) })),
            SpecPrograms.LoadWhatJobNeeds);

        engine.Advance(20);

        Assert.That(Says(engine, FactoryB), Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(Component, 8_000), false)));
    }

    /// <summary>An order's parts are no need, so Alpha's line for Components would never answer them, and saying it would is a promise nothing keeps.</summary>
    [Test]
    public void OrderedWorkShortOfAPart_IsPromisedNothing()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 20_000 * Kg), new ItemAmount(Component, 4_000));
        Order(engine, Bulkhead, 1_000, AssembleBulkheads, FactoryB);
        engine.Execute(new EjectStock(Component, 4_000));

        engine.Advance(20);

        Assert.That(Says(engine, FactoryB), Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(Component, 4_000), false)));
        Assert.That(Room(engine, FactoryA).Batch, Is.Null);
    }

    [Test]
    public void AWaitingJob_IsChosenAgain()
    {
        var engine = WithHold(new ItemAmount(Component, 4_000));
        var order = Order(engine, Bulkhead, 1_000);
        engine.Advance(1);
        Assert.That(Says(engine, FactoryA).Wait, Is.EqualTo(RoomWait.MissingMaterial));

        engine.Execute(new CancelOrder(order.Id));

        Assert.That(Says(engine, FactoryA).Wait, Is.EqualTo(RoomWait.NoOrders));
    }

    /// <summary>The waiting job another facility's program reads is dropped at once when its own program would no longer choose it.</summary>
    [Test]
    public void AProgramChangedWhilePaused_DropsTheWaitingJob()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 20_000 * Kg));
        BetaStocksBulkheads(engine, below: 10_000);
        Assert.That(Room(engine, FactoryB).Waiting, Is.EqualTo(new WaitingJob(AssembleBulkheads, 2)));

        Program(engine, FactoryB, Basic, 1);

        Assert.That(Room(engine, FactoryB).Waiting, Is.Null);
        Assert.That(Says(engine, FactoryB).Wait, Is.EqualTo(RoomWait.NoOrders));
    }

    [Test]
    public void AFactoryWithNoRules_DoesNothing()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 20_000 * Kg));
        Run(engine, FactoryA, "Nothing");
        Order(engine, Component, 16_000);

        engine.Advance(50);

        Assert.That((Room(engine, FactoryA).Batch, Reads(engine, FactoryA).Wait, Reads(engine, FactoryA).Job),
            Is.EqualTo(((Batch?)null, RoomWait.NoOrderedWorkRule, (TaskId?)null)), "it has ordered work and says why it does none");
    }

    /// <summary>Beta makes parts others need and takes nothing ordered: a factory given over to one thing.</summary>
    internal static void BetaOnlyMakesNeededParts(SimulationEngine engine) =>
        Run(engine, FactoryB, "Parts only",
            SpecPrograms.Job(SpecPrograms.If(SpecPrograms.Needed(Component), new RuleStep[] { new SetJob(Component, SpecPrograms.UpToNeed(5)) })),
            SpecPrograms.LoadWhatJobNeeds);

    [Test]
    public void AnOrder_IsPlannedOntoAFactoryThatTakesOrderedWork()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 20_000 * Kg), new ItemAmount(Component, 100_000));
        BetaOnlyMakesNeededParts(engine);

        // Alpha has work listed and Beta none, so Beta would be chosen by when it ends.
        Order(engine, Component, 160_000);
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(Bulkhead, 4_000)));

        Assert.That(plan.Jobs.Select(j => j.Room), Is.All.EqualTo(FactoryA));
        Assert.That(WaitText.Warnings(plan, engine.Snapshot, Shipped.Catalog), Has.None.Contains("TAKES NO ORDERED WORK"));
    }

    [Test]
    public void OrderedWorkAProgramNeverTakes_IsSaidByTheFacility_TheOrderAndThePlan()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 20_000 * Kg));
        BetaOnlyMakesNeededParts(engine);
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(Bulkhead, 4_000),
            Rooms: new Dictionary<SchematicId, ExecutorId> { [PressComponents] = FactoryB, [AssembleBulkheads] = FactoryA }));
        Assert.That(WaitText.Warnings(plan, engine.Snapshot, Shipped.Catalog), Does.Contain("FACTORY BETA'S PROGRAM TAKES NO ORDERED WORK"));

        Assert.That(engine.Execute(new PlaceOrder(plan)), Is.TypeOf<CommandAccepted>());
        engine.Advance(200);

        Assert.That(WaitText.For(engine.Snapshot, Shipped.Catalog, FactoryB), Is.EqualTo("NO RULE TAKES ORDERED WORK"));
        Assert.That(WaitText.For(engine.Snapshot, Shipped.Catalog, FactoryA), Does.StartWith("NEEDS").And.EndsWith("NOBODY IS MAKING THEM"), "Beta's ordered parts are nobody's work");
        Assert.That(OrderList.For(engine.Snapshot, Shipped.Catalog).Single().Status, Is.EqualTo("WAITING: FACTORY BETA'S PROGRAM TAKES NO ORDERED WORK"));
    }

    [Test]
    public void AProgramWithNoLoadRule_SaysSo()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 20_000 * Kg));
        Run(engine, FactoryA, "No load", SpecPrograms.Job(new SetJob(Component, SpecPrograms.Batches(1))));

        engine.Advance(1);

        Assert.That((Reads(engine, FactoryA).Wait, Reads(engine, FactoryA).Product), Is.EqualTo((RoomWait.NoLoadRule, (ItemId?)Component)));
    }

    [Test]
    public void AProductWithSeveralSources_NeedsOneNamed()
    {
        var engine = WithHold(new ItemAmount(MatterMix, 20_000 * Kg));
        Run(engine, ReactorA, "Metal", SpecPrograms.Job(new SetJob(BasicMetals, SpecPrograms.Batches(2))), SpecPrograms.LoadWhatJobNeeds);

        engine.Advance(1);

        Assert.That(Reads(engine, ReactorA).Wait, Is.EqualTo(RoomWait.SourceNotNamed));
    }

    [Test]
    public void SavingAWaitingJobAndAJobInHand_ChangesNothingAfter()
    {
        SimulationEngine Waiting()
        {
            var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 20_000 * Kg));
            BetaStocksBulkheads(engine, below: 10_000);
            engine.Advance(5);
            Assert.That((Room(engine, FactoryB).Waiting, Room(engine, FactoryA).Batch), Is.EqualTo(
                (new WaitingJob(AssembleBulkheads, 2), Room(engine, FactoryA).Batch!)), "fixture");
            return engine;
        }

        var reference = Waiting();
        reference.Advance(500);
        var read = WorldSave.Read(WorldSave.Write(Shipped.Catalog, Waiting().State), Shipped.Catalog, Shipped.ReadyScenarios);
        Assert.That(read.Succeeded, Is.True, string.Join("\n", read.Errors));
        var loaded = new SimulationEngine(Shipped.Catalog, read.State!);
        loaded.Advance(500);

        Assert.That(WorldSave.Write(Shipped.Catalog, loaded.State), Is.EqualTo(WorldSave.Write(Shipped.Catalog, reference.State)));
    }

    private static string SaveWithAWrittenProgram()
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, 20_000 * Kg));
        Run(engine, FactoryA, "Components", SpecPrograms.Job(new SetJob(Component, SpecPrograms.Batches(3))), SpecPrograms.LoadWhatJobNeeds);
        Run(engine, FactoryB, "Bulkheads", SpecPrograms.Job(new SetJob(Bulkhead, SpecPrograms.Batches(2))), SpecPrograms.LoadWhatJobNeeds);
        return WorldSave.Write(Shipped.Catalog, engine.State);
    }

    [Test]
    public void SavingAWrittenProgram_KeepsIt()
    {
        var saved = SaveWithAWrittenProgram();

        var read = WorldSave.Read(saved, Shipped.Catalog, Shipped.ReadyScenarios);

        Assert.That(read.Succeeded, Is.True, string.Join("\n", read.Errors));
        Assert.That(WorldSave.Write(Shipped.Catalog, read.State!), Is.EqualTo(saved));
        Assert.That(read.State!.Programs.Written.Select(p => p.Label), Is.EqualTo(new[] { "Components", "Bulkheads" }));
    }

    [TestCase("an item the catalog lacks", "programs[0].rules[0].body[0].item")]
    [TestCase("an id of the catalog's", "programs[0].id")]
    [TestCase("an id twice", "programs[1].id")]
    [TestCase("a name twice", "programs[1].label")]
    public void ASavedProgram_NoPlayerCouldHaveWritten_IsReported(string broken, string path)
    {
        var json = System.Text.Json.Nodes.JsonNode.Parse(SaveWithAWrittenProgram())!;
        var programs = json["state"]!["programs"]!.AsArray();
        switch (broken)
        {
            case "an item the catalog lacks":
                programs[0]!["rules"]![0]!["body"]![0]!["item"] = "moon_cheese";
                break;
            case "an id of the catalog's":
                programs[0]!["id"] = "components";
                break;
            case "an id twice":
                programs[1]!["id"] = programs[0]!["id"]!.GetValue<string>();
                break;
            default:
                programs[1]!["label"] = "COMPONENTS";
                break;
        }

        var read = WorldSave.Read(json.ToJsonString(), Shipped.Catalog, Shipped.ReadyScenarios);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Errors.Select(e => e.Path), Has.Some.EqualTo(path), string.Join("\n", read.Errors));
    }
}
