using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Programs;
using NUnit.Framework;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// What a size in a program comes to (batch size spec, Decision 4), on a reactor whose run is 2,400 energy and which makes metal
/// two ways: 1 kg from 5 kg of rock at 48, so 50 kg a run, or from 5 kg of gas at 480, so 5 kg a run.
/// </summary>
public class JobSizeTests
{
    private const long Unit = 1_000;

    private static readonly ItemId Rock = WorldBuilder.Ore;
    private static readonly ItemId Gas = new("gas");
    private static readonly ItemId Metal = WorldBuilder.Alloy;
    private static readonly ItemId Part = new("part");
    private static readonly SchematicId FromRock = new("from_rock");
    private static readonly SchematicId FromGas = new("from_gas");
    private static readonly SchematicId Press = new("press");
    private static readonly ExecutorId Reactor = new("reactor");
    private static readonly ExecutorId Factory = new("factory");
    private static readonly StorageId ReactorBuffer = new("reactor_buffer");
    private static readonly StorageId FactoryBuffer = new("factory_buffer");

    private static SimulationEngine Vessel(long rock, long gas) => new WorldBuilder()
        .Item(Rock).Item(Gas).Item(Metal).Item(Part)
        .Storage(WorldBuilder.Hold, StorageArchetype.FullHold, new ItemAmount(Rock, rock * Unit), new ItemAmount(Gas, gas * Unit))
        .Storage(ReactorBuffer, 10 * StorageArchetype.FullHold)
        .Storage(FactoryBuffer)
        .Schematic(FromRock, new ItemAmount(Metal, Unit), FacilityType.MatterReactor, energy: 48, inputs: new ItemAmount(Rock, 5 * Unit))
        .Schematic(FromGas, new ItemAmount(Metal, Unit), FacilityType.MatterReactor, energy: 480, inputs: new ItemAmount(Gas, 5 * Unit))
        .Schematic(Press, new ItemAmount(Part, Unit), FacilityType.Factory, energy: 150, inputs: new ItemAmount(Metal, 5 * Unit))
        .Producer(Reactor, FacilityType.MatterReactor, FromRock, runTicks: 8, runEnergy: 2_400, storage: ReactorBuffer)
        .Producer(Factory, FacilityType.Factory, Press, runTicks: 8, runEnergy: 2_400, storage: FactoryBuffer)
        .Transport(new ExecutorId("rock_in"), WorldBuilder.Hold, ReactorBuffer, 1_000 * Unit)
        .Transport(new ExecutorId("metal_out"), ReactorBuffer, WorldBuilder.Hold, 1_000 * Unit)
        .Transport(new ExecutorId("metal_in"), WorldBuilder.Hold, FactoryBuffer, 1_000 * Unit)
        .Transport(new ExecutorId("parts_out"), FactoryBuffer, WorldBuilder.Hold, 1_000 * Unit)
        .Engine();

    private static ProgramRule LoadsFrom(ItemId source) => SpecPrograms.Load(SpecPrograms.If(
        new StockCovers(source, 1), new RuleStep[] { new LoadJob(source) }));

    /// <summary>What the reactor loads in one tick by a program whose one job line has this size, from one source.</summary>
    private static int? Loads(SimulationEngine engine, JobSize size, ItemId source)
    {
        OrderEngine.Run(engine, Reactor, "Metal", SpecPrograms.Job(new SetJob(Metal, size)), LoadsFrom(source));
        engine.Advance(1);
        return Room(engine, Reactor).Batch?.Lots;
    }

    private static long Metals(SimulationEngine engine) => engine.Available(WorldBuilder.Hold, Metal);

    /// <summary>Twelve parts take 60 kg: a full run of 50 and a run of 10, where a whole number of runs made 100.</summary>
    [Test]
    public void MinNeed_MakesWhatIsNeeded_AndNoMore()
    {
        var engine = Vessel(rock: 1_000, gas: 0);
        var order = Order(engine, Part, 12 * Unit);

        new MaterialLedger(engine).AdvanceUntil(() => order.IsFinished, 200, "the parts are made");

        engine.Advance(50);
        Assert.That((engine.Available(WorldBuilder.Hold, Part), Metals(engine)), Is.EqualTo((12 * Unit, 0L)));
        Assert.That(engine.Available(WorldBuilder.Hold, Rock), Is.EqualTo(700 * Unit), "300 kg of rock for 60 of metal");
    }

    /// <summary>The size grows with the run and so with what the job is made from, which is why it is not a number of kilograms.</summary>
    [Test]
    public void TenFullRuns_FromGas_AreFewerKilogramsThanFromRock() => Assert.Multiple(() =>
    {
        Assert.That(Loads(Vessel(rock: 10_000, gas: 10_000), SpecPrograms.FullRuns(10), Gas), Is.EqualTo(50));
        Assert.That(Loads(Vessel(rock: 10_000, gas: 10_000), SpecPrograms.FullRuns(10), Rock), Is.EqualTo(500));
    });

    [Test]
    public void AnAmount_IsThatMuch_WhateverItIsMadeFrom() => Assert.Multiple(() =>
    {
        Assert.That(Loads(Vessel(rock: 10_000, gas: 10_000), SpecPrograms.Amount(60 * Unit), Gas), Is.EqualTo(60));
        Assert.That(Loads(Vessel(rock: 10_000, gas: 10_000), SpecPrograms.Amount(60 * Unit), Rock), Is.EqualTo(60));
    });

    /// <summary>A job for 10 kg takes 50 kg of rock, and a full run takes 250: asked about the full run, it would wait for rock it has no use for.</summary>
    [Test]
    public void StorageHasItForARun_AsksAboutAJobSmallerThanARun() => Assert.Multiple(() =>
    {
        Assert.That(Loads(Vessel(rock: 50, gas: 0), SpecPrograms.Amount(10 * Unit), Rock), Is.EqualTo(10));

        var little = Vessel(rock: 49, gas: 0);
        Assert.That(Loads(little, SpecPrograms.Amount(10 * Unit), Rock), Is.Null);
        Assert.That(Room(little, Reactor).Missing, Is.EqualTo(new ItemAmount(Rock, Unit)), "and it lacks the last of the job's 50 kg, not of a full run's 250");
    });

    /// <summary>The largest size there is on a machine whose run has no end still comes to a number of lots a job can have.</summary>
    [Test]
    public void ASizeNoJobCouldHold_IsHeldAtTheMostOneCan()
    {
        var recipe = new SchematicDefinition
        {
            Id = Press,
            Output = new ItemAmount(Part, 1),
            Inputs = Array.Empty<ItemAmount>(),
            Energy = new EnergyAmount(1),
            RequiredFacilityType = FacilityType.Factory,
        };

        Assert.That(JobSize.FullRuns(ProgramCheck.MostRuns).Lots(recipe, new RunShape(1, 8, long.MaxValue), 0, null), Is.EqualTo(int.MaxValue));
        Assert.That((recipe with { Output = new ItemAmount(Part, 2) }).LotsFor(long.MaxValue), Is.EqualTo(long.MaxValue / 2 + 1), "and rounding up does not wrap");
    }
}
