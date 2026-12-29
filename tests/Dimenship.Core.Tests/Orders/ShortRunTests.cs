using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// A run that makes less than a full one (batch size spec, Decisions 4 to 6), on a factory whose run is 8 ticks and 2,400
/// energy, making a part of 150 energy from 5 units of ore: 16 parts and 80 of ore in a full run.
/// </summary>
public class ShortRunTests
{
    private const long Unit = 1_000;
    private const long OrePerPart = 5 * Unit;

    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly ItemId Part = WorldBuilder.Alloy;
    private static readonly ItemId Scrap = new("scrap");
    private static readonly SchematicId Press = new("press");
    private static readonly ExecutorId Factory = new("factory");
    private static readonly StorageId Buffer = new("factory_buffer");

    private static SimulationEngine Vessel(long ore, long? energy = null) => Builder(ore, energy).Engine();

    private static WorldBuilder Builder(long ore, long? energy = null)
    {
        var builder = new WorldBuilder()
            .Item(Ore)
            .Item(Part)
            .Scrap(Scrap)
            .Storage(WorldBuilder.Hold, StorageArchetype.FullHold, new ItemAmount(Ore, ore * Unit))
            .Storage(Buffer)
            .Schematic(Press, new ItemAmount(Part, Unit), FacilityType.Factory, energy: 150, inputs: new ItemAmount(Ore, OrePerPart))
            .Producer(Factory, FacilityType.Factory, Press, runTicks: 8, runEnergy: 2_400, storage: Buffer)
            .Transport(new ExecutorId("feed"), WorldBuilder.Hold, Buffer, 1_000 * Unit)
            .Transport(new ExecutorId("home"), Buffer, WorldBuilder.Hold, 1_000 * Unit);
        return energy is { } capacity ? builder.Energy(capacity) : builder;
    }

    /// <summary>Every run the factory starts until <paramref name="done"/>: how much it makes, and the ticks and the energy it took.</summary>
    private static List<(int Lots, long Ticks, long Energy)> Runs(SimulationEngine engine, Func<bool> done, long limit = 400)
    {
        var runs = new List<(int, long, long)>();
        var job = default(TaskInstance);
        var working = 0L;
        var drawn = 0L;
        new MaterialLedger(engine).AdvanceUntil(
            () =>
            {
                var room = Room(engine, Factory);
                var draws = room.PowerDrawLastTick;
                if (draws > 0)
                {
                    working++;
                    drawn += draws;
                }

                if (room.Current is { } current)
                {
                    job = engine.State.Tasks.Task(current);
                }

                var made = engine.State.Tasks.All.Where(t => t.IsJob).Sum(t => t.LotsDone);
                var before = runs.Sum(r => r.Item1);
                if (job is not null && made > before)
                {
                    runs.Add((made - before, working, drawn));
                    (working, drawn) = (0, 0);
                }

                return done();
            },
            limit,
            "the order is done");
        return runs;
    }

    private static long Stock(SimulationEngine engine, ItemId item) => engine.Available(WorldBuilder.Hold, item) + engine.Available(Buffer, item);

    [Test]
    public void AnOrderFor20_IsARunOf16AndARunOf4_AndMakes20()
    {
        var engine = Vessel(ore: 100);
        var order = Order(engine, Part, 20 * Unit);

        var runs = Runs(engine, () => order.IsFinished);

        Assert.That(runs, Is.EqualTo(new[] { (16, 8L, 2_400L), (4, 8L, 600L) }));
        Assert.That((Stock(engine, Part), Stock(engine, Ore)), Is.EqualTo((20 * Unit, 0L)));
    }

    [Test]
    public void AskedFor16WithMaterialFor10_ItWaits_AndSaysWhatIsMissing()
    {
        var engine = Vessel(ore: 50);
        var order = Order(engine, Part, 16 * Unit);

        engine.Advance(50);

        var room = engine.Snapshot.Executors.Single().Room!;
        Assert.That((room.Wait, room.Missing, room.Lots), Is.EqualTo((RoomWait.MissingMaterial, (ItemAmount?)new ItemAmount(Ore, 30 * Unit), 0)));
        Assert.That(Stock(engine, Part), Is.Zero);

        Deposit(engine, Ore, 30 * Unit);

        Assert.That(Runs(engine, () => order.IsFinished), Is.EqualTo(new[] { (16, 8L, 2_400L) }));
    }

    /// <summary>Whole runs go and the short one is left for later: bringing 35 would make a run of 3 nobody asked for.</summary>
    [Test]
    public void AskedFor40WithMaterialFor35_ItLoads32First()
    {
        var engine = Vessel(ore: 175);
        Program(engine, Factory, FullLoad);
        var order = Order(engine, Part, 40 * Unit);

        engine.Advance(1);

        Assert.That(Room(engine, Factory).Batch!.Lots, Is.EqualTo(32));
        Assert.That(Hauls(engine, HaulPurpose.Call).Select(h => h.Transfer.Quantity), Is.EqualTo(new long?[] { 80 * Unit, 80 * Unit }), "a haul a run");

        Runs(engine, () => engine.Snapshot.Executors.Single().Room!.Wait == RoomWait.MissingMaterial);
        Assert.That(engine.Snapshot.Executors.Single().Room!.Missing, Is.EqualTo(new ItemAmount(Ore, 25 * Unit)));

        Deposit(engine, Ore, 25 * Unit);
        Runs(engine, () => order.IsFinished);
        Assert.That(Stock(engine, Part), Is.EqualTo(40 * Unit));
    }

    [Test]
    public void AShortRun_GoesOnUnderAPowerLimitThatRefusesAFullOne()
    {
        var small = Vessel(ore: 80, energy: 100);
        var order = Order(small, Part, 4 * Unit);
        Assert.That(Runs(small, () => order.IsFinished), Is.EqualTo(new[] { (4, 8L, 600L) }));

        var full = Vessel(ore: 80, energy: 100);
        Order(full, Part, 16 * Unit);
        full.Advance(50);
        Assert.That(full.Snapshot.Executors.Single().Room!.Wait, Is.EqualTo(RoomWait.NoPower));
        Assert.That(Stock(full, Part), Is.Zero);
    }

    [Test]
    public void ACancelledShortRun_IsScrapOfItsOwnWeight()
    {
        var engine = Vessel(ore: 100);
        var order = Order(engine, Part, 4 * Unit);
        var factory = Room(engine, Factory);
        new MaterialLedger(engine).AdvanceUntil(() => factory.Current is not null, 50, "the run starts");

        Assert.That(engine.Execute(new CancelOrder(order.Id)), Is.TypeOf<CommandAccepted>());
        engine.Advance(20);

        Assert.That((Stock(engine, Scrap), Stock(engine, Ore), Stock(engine, Part)), Is.EqualTo((20 * Unit, 80 * Unit, 0L)));
    }

    [Test]
    public void AShortRunInHand_SurvivesASave()
    {
        var builder = Builder(ore: 100);
        var engine = builder.Engine();
        Order(engine, Part, 20 * Unit);
        new MaterialLedger(engine).AdvanceUntil(
            () => Room(engine, Factory).Current is { } now && engine.State.Tasks.Task(now)!.RunLots == 4, 200, "the short run is in hand");
        engine.Advance(3);
        var catalog = engine.Catalog;
        var saved = WorldSave.Write(catalog, engine.State);

        var loaded = WorldSave.Read(saved, catalog, new[] { builder.Scenario() });
        Assert.That(loaded.Errors, Is.Empty);
        var again = new SimulationEngine(catalog, loaded.State!);
        engine.Advance(50);
        again.Advance(50);

        Assert.That(WorldSave.Write(catalog, again.State), Is.EqualTo(WorldSave.Write(catalog, engine.State)));
        Assert.That(Stock(again, Part), Is.EqualTo(20 * Unit));
    }

    [Test]
    public void AVeryLargeOrder_IsPlacedAndCalled_WithoutAHaulForEveryLot()
    {
        var engine = Vessel(ore: 800);
        Program(engine, Factory, FullLoad);
        Order(engine, Part, 1_000_000_000L * Unit);

        engine.Advance(1);

        var batch = Room(engine, Factory).Batch!;
        Assert.That(batch.Lots, Is.GreaterThan(16).And.Matches<int>(lots => lots % 16 == 0));
        Assert.That(Hauls(engine, HaulPurpose.Call), Has.Count.EqualTo(batch.Lots / 16));
    }
}
