using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// A storage is one volume that every item competes for, not a silo per item. These are the tests
/// that fail if it ever goes back to being a silo per item, which is the shape it had first and
/// which let the shipped vessel's global hold reach 123% of a hold without anything noticing.
/// </summary>
public class SharedHoldVolumeTests
{
    private static readonly ItemId Ore = new("ore");
    private static readonly ItemId Alloy = new("alloy");
    private static readonly StorageId Hold = new("hold");
    private static readonly StorageId Buffer = new("smelter_buffer");

    private static readonly SchematicId Smelt = new("smelt");
    private static readonly ExecutorId Smelter = new("smelter");
    private static readonly ExecutorId Feed = new("feed");

    /// <summary>
    /// A hold that a thousand ore would fill, or five hundred alloy. So one ore occupies a
    /// thousandth of it and one alloy a five-hundredth: alloy is twice as bulky per unit.
    /// </summary>
    private static WorldBuilder Vessel(params ItemAmount[] holdInitial) =>
        new WorldBuilder()
            .Energy(100_000)
            .Item(Ore, holdCapacity: 1_000)
            .Item(Alloy, holdCapacity: 500)
            .Storage(Hold, StorageArchetype.FullHold, holdInitial);

    [Test]
    public void AStoragesFill_IsTheSumOfEachItemsShareOfTheWholeVolume()
    {
        // A third of the hold in ore and a half of it in alloy is five sixths full, which is the
        // rule this whole model exists to state. 333 + 500 permille, floored per item.
        var engine = Vessel(new ItemAmount(Ore, 333), new ItemAmount(Alloy, 250)).Engine();

        Assert.That(engine.FillPermille(Hold), Is.EqualTo(833));
    }

    [Test]
    public void AnEmptyStorage_ReadsEmpty_AgainstARealVolume()
    {
        var engine = Vessel().Engine();

        Assert.That(engine.FillPermille(Hold), Is.Zero);
        Assert.That(engine.Room(Hold, Ore), Is.EqualTo(1_000));
    }

    [Test]
    public void RoomForOneItem_ShrinksAsAnotherItemTakesTheVolume()
    {
        // Half the volume is alloy, so half is left — for either item, measured in that item's
        // own units. Under a silo per item this was 1,000 and 250.
        var engine = Vessel(new ItemAmount(Alloy, 250)).Engine();

        Assert.That(engine.Room(Hold, Ore), Is.EqualTo(500));
        Assert.That(engine.Room(Hold, Alloy), Is.EqualTo(250));
    }

    [Test]
    public void AHoldFullOfOneItem_HasNoRoomForAnother()
    {
        var engine = Vessel(new ItemAmount(Ore, 1_000)).Engine();

        Assert.That(engine.FillPermille(Hold), Is.EqualTo(1_000));
        Assert.That(engine.Room(Hold, Alloy), Is.Zero);
        Assert.That(engine.Room(Hold, Ore), Is.Zero);
    }

    [Test]
    public void ATransportStops_WhenTheDestinationHasNoVolumeLeft_NotWhenItsOwnItemIsCapped()
    {
        // The destination holds no ore at all, so an ore ceiling of its own would say it has room
        // for a hundred. It is full of alloy, and full is full: the line books no room there, so it
        // loads nothing and the ore waits in the hold (co-input spec Decision 1). It once loaded a
        // tick of ore and froze holding it at the head.
        var engine = new WorldBuilder()
            .Energy(100_000)
            .Item(Ore, holdCapacity: 1_000)
            .Item(Alloy, holdCapacity: 500)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 400))
            .Storage(Buffer, 100, new ItemAmount(Alloy, 50))
            .Transport(Feed, Hold, Buffer, throughputPerTick: 10)
            .Transfer(Ore, null, Hold, Buffer, Feed)
            .Engine();

        engine.Advance(10);

        Assert.That(engine.Available(Buffer, Ore), Is.Zero);

        var line = engine.Snapshot.Transports.Single(t => t.Id == Feed);
        Assert.That(line.BlockReason, Is.Null, "nothing aboard, so nothing frozen");
        Assert.That(line.Cargo, Is.Empty);
        Assert.That(
            engine.Snapshot.Tasks.Single(t => t.Action is Transfer).LastReason,
            Is.EqualTo(PostponeReason.DestinationFull), "the transfer says why it waits");
        Assert.That(engine.Available(Hold, Ore), Is.EqualTo(400), "nothing was moved, and nothing was lost");
    }

    [Test]
    public void AFacilityRuns_WhenItsOutputFitsTheVolumeItsOwnInputsFree()
    {
        // The buffer is full: 998 ore and one alloy. The run takes four ore out — four thousandths
        // of the volume — and puts a second alloy in, two thousandths. It fits, but only afterwards:
        // checking the output against a buffer still holding the inputs would deadlock the facility.
        // The facility is not a room (a room calls only a kit that fits beside its output), so its
        // run is written onto its queue.
        var engine = new WorldBuilder()
            .Energy(100_000)
            .Item(Ore, holdCapacity: 1_000)
            .Item(Alloy, holdCapacity: 500)
            .Storage(Buffer, StorageArchetype.FullHold, new ItemAmount(Ore, 998), new ItemAmount(Alloy, 1))
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                energy: 1_000, effort: 100, inputs: new ItemAmount(Ore, 4))
            .Producer(Smelter, FacilityType.MatterReactor, null, storage: Buffer, commandable: false)
            .Queued(Smelt, 1, Smelter)
            .Engine();

        Assert.That(engine.FillPermille(Buffer), Is.EqualTo(1_000), "fixture: full");

        engine.Advance(2);

        Assert.That(engine.Available(Buffer, Ore), Is.EqualTo(994));
        Assert.That(engine.Available(Buffer, Alloy), Is.EqualTo(2));
        Assert.That(engine.FillPermille(Buffer), Is.EqualTo(998));
    }

    [Test]
    public void AFacilityPostpones_WhenItsOutputIsBulkierThanTheInputsItFrees()
    {
        // Two ore become one alloy: two thousandths of the volume out, two thousandths in, and
        // the run needs one more thousandth than it releases. A full buffer cannot run it.
        var engine = new WorldBuilder()
            .Energy(100_000)
            .Item(Ore, holdCapacity: 1_000)
            .Item(Alloy, holdCapacity: 500)
            .Storage(Buffer, StorageArchetype.FullHold, new ItemAmount(Ore, 1_000))
            .Schematic(Smelt, new ItemAmount(Alloy, 2), FacilityType.MatterReactor,
                energy: 1_000, effort: 100, inputs: new ItemAmount(Ore, 2))
            .Producer(Smelter, FacilityType.MatterReactor, null, storage: Buffer, commandable: false)
            .Queued(Smelt, 1, Smelter)
            .Engine();

        engine.Advance(2);

        Assert.That(engine.Available(Buffer, Ore), Is.EqualTo(1_000), "no input was shredded");
        Assert.That(engine.Available(Buffer, Alloy), Is.Zero);

        var facility = engine.Snapshot.Executors.Single(e => e.Id == Smelter);
        Assert.That(facility.BlockReason, Is.EqualTo(PostponeReason.DestinationFull));
    }

    [Test]
    public void FillAndRoom_AreZeroForAStorageThatDoesNotExist()
    {
        var engine = Vessel().Engine();

        Assert.That(engine.FillPermille(new StorageId("nowhere")), Is.Zero);
        Assert.That(engine.Room(new StorageId("nowhere"), Ore), Is.Zero);
    }
}
