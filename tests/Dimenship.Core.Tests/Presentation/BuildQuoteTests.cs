using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// <see cref="BuildQuote"/>: what the inspector says a construction will take before the player
/// commits it (U4). It reads the order plan BUILD places, so the inspector and Build mode cannot
/// disagree about a cost or a shortage.
/// </summary>
public class BuildQuoteTests
{
    private static readonly ItemId Unit = new("unit");
    private static readonly ItemId Metal = new("metal");
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly StorageId FactoryStorage = new("factory_storage");
    private static readonly StorageId SlotStorage = new("slot_storage");
    private static readonly ExecutorId Factory = new("factory");
    private static readonly ExecutorId Slot = new("slot");
    private static readonly SchematicId Assemble = new("assemble_unit");

    /// <summary>
    /// A factory that makes a slot's unit from metal, which nothing aboard produces. The hold
    /// holds <paramref name="metal"/>. An ordinary item travels through the hold, so the unit goes
    /// factory, hold, slot; <paramref name="routed"/> false leaves no line from the hold to the slot.
    /// </summary>
    private static SimulationEngine World(long metal, bool routed = true)
    {
        var builder = new WorldBuilder()
            .Item(Unit)
            .Item(Metal)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Metal, metal))
            .Storage(FactoryStorage)
            .Storage(SlotStorage)
            .Schematic(Assemble, new ItemAmount(Unit, 1000), FacilityType.Factory, effort: 1600,
                inputs: new ItemAmount(Metal, 400))
            .Producer(Factory, FacilityType.Factory, null, storage: FactoryStorage)
            .Producer(Slot, FacilityType.MissionDock, null,
                storage: SlotStorage, builtAtStart: false, constructionUnit: Unit)
            .Transport(new ExecutorId("feed"), Hold, FactoryStorage, throughputPerTick: 50)
            .Transport(new ExecutorId("return"), FactoryStorage, Hold, throughputPerTick: 50);
        if (routed)
        {
            builder.Transport(new ExecutorId("deliver"), Hold, SlotStorage, throughputPerTick: 50);
        }

        return builder.Engine();
    }

    private static BuildQuote Quote(SimulationEngine engine, StorageId slotStorage, ExecutorId slot, ItemId unit) =>
        BuildQuote.For(
            engine.PlanOrder(new OrderRequest(new ItemAmount(unit, 1000), slotStorage, slot)),
            engine.Snapshot,
            engine.Catalog);

    [Test]
    public void FactoryBeta_IsQuotedAtFactoryAlpha_WithItsMetalsFromTheHold_AndAnEstimate()
    {
        // A factory is 10,000 kg of metal, which the opening's 6,200 kg do not cover: on the real
        // opening it is quoted with a shortage, so the clean quote is asked of a stocked hold.
        var engine = Shipped.StockedEngine();

        var quote = Quote(engine, DefaultVessel.FactoryBBuffer, DefaultVessel.FactoryB,
            DefaultVessel.FactoryConstructionUnit);

        Assert.That(quote.Slot, Is.EqualTo(DefaultVessel.FactoryB));
        Assert.That(quote.Unit, Is.EqualTo(DefaultVessel.FactoryConstructionUnit));
        Assert.That(quote.MadeAt, Is.EqualTo(DefaultVessel.FactoryA));
        Assert.That(quote.Takes, Is.EqualTo(new[] { new Ingredient(DefaultVessel.BasicMetals, 10_000_000, 10_000_000, false) }));
        Assert.That(quote.Notes, Is.Empty);
        Assert.That(quote.Refusal, Is.Null);
        Assert.That(quote.Committable, Is.True);
        Assert.That(quote.EstimatedTicks, Is.GreaterThan(0));
    }

    [Test]
    public void AShortHold_IsQuotedAsAWait_NotABlock()
    {
        var quote = Quote(World(metal: 100), SlotStorage, Slot, Unit);

        Assert.That(quote.Takes, Is.EqualTo(new[] { new Ingredient(Metal, 400, 100, false) }));
        Assert.That(quote.Committable, Is.True, "a shortage waits; it never blocks approval");
    }

    /// <summary>
    /// A part's own materials are the cost of the part's order and not of this one: quoted here, a player who queues the
    /// part would read them twice.
    /// </summary>
    [Test]
    public void AUnitWhosePartIsMadeAboard_IsQuotedWithThePart_AndNotWhatThePartIsMadeOf()
    {
        var quote = Quote(SmeltsItsMetal(FacilityType.Factory), SlotStorage, Slot, Unit);

        Assert.That(quote.Takes, Is.EqualTo(new[] { new Ingredient(Metal, 400, 0, false) }));
        Assert.That(quote.Committable, Is.True);
    }

    /// <summary>The unit's metal smelted aboard from ore in the hold, in a room of <paramref name="kind"/>.</summary>
    private static SimulationEngine SmeltsItsMetal(FacilityType kind)
    {
        var ore = new ItemId("ore_raw");
        var smelt = new SchematicId("smelt_metal");
        var refinery = new ExecutorId("refinery");
        var refineryStorage = new StorageId("refinery_storage");
        return new WorldBuilder()
            .Item(Unit)
            .Item(Metal)
            .Item(ore)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(ore, 5000))
            .Storage(FactoryStorage)
            .Storage(SlotStorage)
            .Storage(refineryStorage)
            .Schematic(smelt, new ItemAmount(Metal, 400), kind, effort: 800,
                inputs: new ItemAmount(ore, 2000))
            .Schematic(Assemble, new ItemAmount(Unit, 1000), FacilityType.Factory, effort: 1600,
                inputs: new ItemAmount(Metal, 400))
            .Producer(refinery, kind, null, storage: refineryStorage)
            .Producer(Factory, FacilityType.Factory, null, storage: FactoryStorage)
            .Producer(Slot, FacilityType.MissionDock, null,
                storage: SlotStorage, builtAtStart: false, constructionUnit: Unit)
            .Transport(new ExecutorId("ore_in"), Hold, refineryStorage, throughputPerTick: 50)
            .Transport(new ExecutorId("metal_out"), refineryStorage, Hold, throughputPerTick: 50)
            .Transport(new ExecutorId("feed"), Hold, FactoryStorage, throughputPerTick: 50)
            .Transport(new ExecutorId("return"), FactoryStorage, Hold, throughputPerTick: 50)
            .Transport(new ExecutorId("deliver"), Hold, SlotStorage, throughputPerTick: 50)
            .Engine();
    }

    [Test]
    public void AUnitAlreadyInTheHold_IsItsOwnCost()
    {
        // A cancelled build can leave a unit in the hold. The order spends it rather than making
        // another, and the quote must say that a stocked unit is what the build takes.
        var engine = new WorldBuilder()
            .Item(Unit)
            .Item(Metal)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Unit, 1000), new ItemAmount(Metal, 1000))
            .Storage(FactoryStorage)
            .Storage(SlotStorage)
            .Schematic(Assemble, new ItemAmount(Unit, 1000), FacilityType.Factory, effort: 1600,
                inputs: new ItemAmount(Metal, 400))
            .Producer(Factory, FacilityType.Factory, null, storage: FactoryStorage)
            .Producer(Slot, FacilityType.MissionDock, null,
                storage: SlotStorage, builtAtStart: false, constructionUnit: Unit)
            .Transport(new ExecutorId("feed"), Hold, FactoryStorage, throughputPerTick: 50)
            .Transport(new ExecutorId("return"), FactoryStorage, Hold, throughputPerTick: 50)
            .Transport(new ExecutorId("deliver"), Hold, SlotStorage, throughputPerTick: 50)
            .Engine();

        var quote = Quote(engine, SlotStorage, Slot, Unit);

        Assert.That(quote.Takes, Is.EqualTo(new[] { new Ingredient(Unit, 1000, 1000, false) }));
        Assert.That(quote.MadeAt, Is.Null);
    }

    [Test]
    public void AnOrderThatBuildsNothing_IsNotAQuote()
    {
        var engine = Shipped.Engine();
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(DefaultVessel.Component, 1000)));

        Assert.Throws<ArgumentException>(() => BuildQuote.For(plan, engine.Snapshot, engine.Catalog));
    }
}
