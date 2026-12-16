using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// A slot's space, beside whether anything stands in it: a unit that reaches bare hull waits in
/// the buffer, and a vessel nobody called unfinished is all Ready.
/// </summary>
public class SpacePreparationTests
{
    private static readonly ItemId Bulkhead = new("bulkhead");
    private static readonly ItemId DockUnit = new("dock_unit");
    private static readonly StorageId Buffer = new("buffer");
    private static readonly StorageId OtherBuffer = new("other_buffer");
    private static readonly ExecutorId Smelter = new("smelter");
    private static readonly ExecutorId Other = new("other");
    private static readonly ExecutorId Supply = new("supply");

    private static WorldBuilder Vessel() =>
        new WorldBuilder()
            .Item(Bulkhead, holdCapacity: 100_000)
            .Item(DockUnit, holdCapacity: 40_000)
            .Storage(WorldBuilder.Hold)
            .Storage(Buffer, StorageArchetype.FullHold, new ItemAmount(DockUnit, 1_000))
            .Storage(OtherBuffer, StorageArchetype.FullHold)
            .Producer(Smelter, FacilityType.MatterReactor, initialSchematic: null,
                storage: Buffer, builtAtStart: false, constructionUnit: DockUnit)
            .Producer(Other, FacilityType.MatterReactor, initialSchematic: null,
                storage: OtherBuffer, builtAtStart: false, constructionUnit: DockUnit);

    [Test]
    public void ABareSlot_HoldingAWholeConstructionUnit_IsNotBuilt_AndKeepsTheUnit()
    {
        var engine = Vessel()
            .Unfinished(Bulkhead, new long[] { 6_000 }, new[] { new BareSlot(Smelter, Supply, "Gutted.") })
            .Engine();

        engine.Advance(10);

        Assert.That(engine.State.Vessel.Facilities.Single(f => f.Id == Smelter).Built, Is.False);
        Assert.That(engine.Available(Buffer, DockUnit), Is.EqualTo(1_000),
            "the unit waits in the buffer and is not lost");
        Assert.That(
            engine.State.Vessel.Facilities.Single(f => f.Id == Other).Space.State,
            Is.EqualTo(SpaceState.Ready));
        Assert.That(engine.State.Vessel.Facilities.Single(f => f.Id == Other).Built, Is.False,
            "no unit there, so it stays unbuilt for its own reason");
    }

    [Test]
    public void ASlotWhoseSpaceIsReady_IsStillCommissionedByAWholeUnit()
    {
        var engine = Vessel().Engine();

        engine.Advance(1);

        Assert.That(engine.State.Vessel.Facilities.Single(f => f.Id == Smelter).Built, Is.True);
        Assert.That(engine.Available(Buffer, DockUnit), Is.Zero);
    }

    [Test]
    public void ASlotWhoseSpaceIsPreparing_IsNotCommissioned_UntilItIsReady()
    {
        var engine = Vessel()
            .Unfinished(Bulkhead, new long[] { 6_000 }, new[] { new BareSlot(Smelter, Supply, "Gutted.") })
            .Engine();
        var slot = engine.State.Vessel.Facilities.Single(f => f.Id == Smelter);
        slot.Space.State = SpaceState.Preparing;

        engine.Advance(3);

        Assert.That(slot.Built, Is.False);

        slot.Space.State = SpaceState.Ready;
        engine.Advance(1);

        Assert.That(slot.Built, Is.True, "the same unit commissions once the space is ready");
        Assert.That(engine.Available(Buffer, DockUnit), Is.Zero);
    }
}
