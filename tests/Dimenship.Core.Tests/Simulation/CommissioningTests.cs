using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// Commissioning consumes one whole construction unit from local storage and sets Built. A unit
/// delivered this tick commissions this tick; the facility produces from the next.
/// </summary>
public class CommissioningTests
{
    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly ItemId Alloy = WorldBuilder.Alloy;
    private static readonly ItemId DockUnit = new("dock_unit");
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly StorageId Buffer = new("buffer");
    private static readonly SchematicId Smelt = new("smelt");
    private static readonly ExecutorId Smelter = new("smelter");
    private static readonly ExecutorId Feed = new("feed");

    [Test]
    public void AFacilityCommissions_TheTickItsUnitArrives_AndProducesNothingThatTick()
    {
        // Commissioning is the phase after transport, so a unit delivered this tick commissions this
        // tick, and production does not run on it the same tick. That the facility then produced the
        // tick after was asserted on work written onto its queue while unbuilt, which nothing in play
        // can do (ruling R31: a passive source's standing order is seeded only when built, and a room
        // takes an order only once built), and went with that fixture.
        var engine = new WorldBuilder()
            .Energy(100_000)
            .Item(Ore, holdCapacity: 1_000)
            .Item(Alloy, holdCapacity: 100)
            .Item(DockUnit, holdCapacity: 40_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(DockUnit, 1_000))
            .Storage(Buffer, StorageArchetype.FullHold, new ItemAmount(Ore, 10))
            .Schematic(Smelt, new ItemAmount(Alloy, 2), FacilityType.MatterReactor,
                energy: 0, effort: 100, inputs: new ItemAmount(Ore, 10))
            .Producer(Smelter, FacilityType.MatterReactor, Smelt, standingDraw: 0,
                storage: Buffer, builtAtStart: false, constructionUnit: DockUnit, commandable: false)
            .Transport(Feed, Hold, Buffer, throughputPerTick: 1_000)
            .Transfer(DockUnit, 1_000, Hold, Buffer, Feed)
            .Engine();

        // Two ticks, not one: the feed line is a belt one tick long, so the unit is picked up on
        // the first tick and lands on the second. Commissioning is still the same tick as the
        // delivery, which is the part under test.
        engine.Advance(2);

        Assert.That(engine.State.Vessel.Facilities.Single(f => f.Id == Smelter).Built, Is.True);
        Assert.That(engine.Available(Buffer, DockUnit), Is.Zero, "the whole unit was consumed");
        Assert.That(
            engine.Snapshot.RecentEvents.Any(e =>
                e.Code == EventCode.FacilityBuilt && e.Subject == Smelter.Value),
            Is.True);
        Assert.That(engine.Available(Buffer, Alloy), Is.Zero, "commissioned this tick; nothing produced on it");
        Assert.That(engine.Available(Buffer, Ore), Is.EqualTo(10), "and nothing consumed");
    }

    [Test]
    public void Commissioning_ConsumesExactlyOneWholeUnit_AndLeavesTheRemainder()
    {
        var engine = new WorldBuilder()
            .Item(DockUnit, holdCapacity: 40_000)
            .Storage(Buffer, StorageArchetype.FullHold, new ItemAmount(DockUnit, 2_500))
            .Producer(Smelter, FacilityType.MatterReactor, initialSchematic: null,
                storage: Buffer, builtAtStart: false, constructionUnit: DockUnit)
            .Engine();

        engine.Advance(1);

        Assert.That(engine.State.Vessel.Facilities.Single(f => f.Id == Smelter).Built, Is.True);
        Assert.That(engine.Available(Buffer, DockUnit), Is.EqualTo(1_500));
    }

    [Test]
    public void LessThanOneWholeUnit_LeavesTheFacilityUnbuilt_AndTheStockUntouched()
    {
        var engine = new WorldBuilder()
            .Item(DockUnit, holdCapacity: 40_000)
            .Storage(Buffer, StorageArchetype.FullHold, new ItemAmount(DockUnit, 999))
            .Producer(Smelter, FacilityType.MatterReactor, initialSchematic: null,
                storage: Buffer, builtAtStart: false, constructionUnit: DockUnit)
            .Engine();

        engine.Advance(1);

        Assert.That(engine.State.Vessel.Facilities.Single(f => f.Id == Smelter).Built, Is.False);
        Assert.That(engine.Available(Buffer, DockUnit), Is.EqualTo(999));
        Assert.That(
            engine.Snapshot.RecentEvents.Any(e => e.Code == EventCode.FacilityBuilt),
            Is.False);
    }

    /// <summary>
    /// A null <c>constructionUnit</c> is how the content says "never commissioned this way", and it
    /// is the shape the extractor still carries. Without this, a slot authored unbuilt on such an
    /// archetype would commission off whatever happened to be lying in its buffer.
    /// </summary>
    [Test]
    public void AFacilityWhoseArchetypeNamesNoUnit_NeverCommissions()
    {
        var engine = new WorldBuilder()
            .Item(DockUnit, holdCapacity: 40_000)
            .Storage(Buffer, StorageArchetype.FullHold, new ItemAmount(DockUnit, 5_000))
            .Producer(Smelter, FacilityType.MatterReactor, initialSchematic: null,
                storage: Buffer, builtAtStart: false, constructionUnit: null)
            .Engine();

        engine.Advance(100);

        Assert.That(engine.State.Vessel.Facilities.Single(f => f.Id == Smelter).Built, Is.False);
        Assert.That(
            engine.Available(Buffer, DockUnit),
            Is.EqualTo(5_000),
            "no unit is consumed by an archetype that names none");
    }
}
