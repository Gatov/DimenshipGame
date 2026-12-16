using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// <see cref="StorageMath"/> on its own, over a catalog and a state with no engine. The engine's
/// storage tests (<see cref="SharedHoldVolumeTests"/>, <see cref="StorageTests"/>) cover the rules
/// as a tick meets them; these pin what the split promised: the answers come from the state as it
/// stands, and the writes land in the state rather than in anything beside it.
/// </summary>
public class StorageMathTests
{
    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly ItemId Alloy = WorldBuilder.Alloy;
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly StorageId Buffer = new("smelter_buffer");
    private static readonly SchematicId Smelt = new("smelt");
    private static readonly ExecutorId Smelter = new("smelter");

    /// <summary>A thousand ore or five hundred alloy fill either storage.</summary>
    private static WorldBuilder Vessel(params ItemAmount[] holdInitial) =>
        new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Item(Alloy, holdCapacity: 500)
            .Storage(Hold, StorageArchetype.FullHold, holdInitial)
            .Storage(Buffer);

    [Test]
    public void RoomForDelivery_HoldsBackOneRunsOutput_ForTheFacilitySetUpThere_AndRoomDoesNot()
    {
        // A hundred alloy is a fifth of the buffer, so a feed may fill four fifths of it with ore
        // and production still has somewhere to put its run.
        var world = Collaborators.Over(Vessel()
            .Schematic(Smelt, new ItemAmount(Alloy, 100), FacilityType.MatterReactor, inputs: new ItemAmount(Ore, 100))
            .Producer(Smelter, FacilityType.MatterReactor, Smelt, storage: Buffer));

        Assert.That(world.Storage.Room(Buffer, Ore), Is.EqualTo(1_000));
        Assert.That(world.Storage.RoomForDelivery(Buffer, Ore), Is.EqualTo(800));
    }

    [Test]
    public void Deposits_AreWrittenIntoTheStatesStockList_InFirstDepositOrder_AndReadBackFromIt()
    {
        var world = Collaborators.Over(Vessel());
        var hold = world.State.Vessel.Storages.Single(s => s.Id == Hold);

        world.Storage.Deposit(Hold, Alloy, 5);
        world.Storage.Deposit(Hold, Ore, 3);
        world.Storage.Withdraw(Hold, Alloy, 2);

        Assert.That(hold.Stock, Is.EqualTo(new[] { new StoredItem(Alloy, 3), new StoredItem(Ore, 3) }));

        // Nothing is cached beside the state: a change made to it directly is the next answer.
        hold.Stock[1] = new StoredItem(Ore, 9);
        Assert.That(world.Storage.Available(Hold, Ore), Is.EqualTo(9));
        Assert.That(world.Storage.TotalOf(Ore), Is.EqualTo(9));
    }

    [Test]
    public void Free_IsWhatNoPlanHolds_AndNeverLessThanNothing()
    {
        var world = Collaborators.Over(Vessel(new ItemAmount(Ore, 100)));

        world.State.Claims.Change(new PlanId(1), Hold, Ore, 30);
        Assert.That(world.Storage.Free(Hold, Ore), Is.EqualTo(70));
        Assert.That(world.Storage.Available(Hold, Ore), Is.EqualTo(100), "Available stays physically present.");

        world.State.Claims.Change(new PlanId(2), Hold, Ore, 200);
        Assert.That(world.Storage.Free(Hold, Ore), Is.Zero);
    }

    [Test]
    public void AWriteToAStorageTheVesselDoesNotHave_Throws_RatherThanLosingTheMaterial()
    {
        var world = Collaborators.Over(Vessel());
        var nowhere = new StorageId("nowhere");

        Assert.Throws<InvalidOperationException>(() => world.Storage.Deposit(nowhere, Ore, 5));
        Assert.Throws<InvalidOperationException>(() => world.Storage.Withdraw(nowhere, Ore, 5));
        Assert.That(world.Storage.Available(nowhere, Ore), Is.Zero, "A read still answers nothing.");
    }
    [Test]
    public void Fits_IsTrue_WhenTheAmountsTogetherFillTheStorageExactly()
    {
        var world = Collaborators.Over(Vessel());

        Assert.That(world.Storage.Fits(Buffer, new[] { new ItemAmount(Ore, 500), new ItemAmount(Alloy, 250) }), Is.True);
    }

    [Test]
    public void Fits_IsFalse_WhenEachFitsAloneButNotTogether()
    {
        // Three fifths of a buffer each: either alone has room, the pair would come out over full.
        var world = Collaborators.Over(Vessel());
        var amounts = new[] { new ItemAmount(Ore, 600), new ItemAmount(Alloy, 300) };

        Assert.That(world.Storage.Room(Buffer, Ore), Is.GreaterThanOrEqualTo(600));
        Assert.That(world.Storage.Room(Buffer, Alloy), Is.GreaterThanOrEqualTo(300));
        Assert.That(world.Storage.Fits(Buffer, amounts), Is.False);
    }

    [Test]
    public void Fits_CountsWhatTheStorageAlreadyHolds()
    {
        var world = Collaborators.Over(Vessel(new ItemAmount(Ore, 400)));

        Assert.That(world.Storage.Fits(Hold, new[] { new ItemAmount(Alloy, 300) }), Is.True);
        Assert.That(world.Storage.Fits(Hold, new[] { new ItemAmount(Alloy, 301) }), Is.False);
    }

    [Test]
    public void Fits_AddsUpEveryAmount_EvenOfOneItem()
    {
        var world = Collaborators.Over(Vessel());

        Assert.That(world.Storage.Fits(Buffer, new[] { new ItemAmount(Ore, 500), new ItemAmount(Ore, 500) }), Is.True);
        Assert.That(world.Storage.Fits(Buffer, new[] { new ItemAmount(Ore, 500), new ItemAmount(Ore, 501) }), Is.False);
    }

    [Test]
    public void Fits_IsFalse_ForAWorkpieceTheStorageDoesNotAccept()
    {
        var blank = new ItemId("blank");
        var world = Collaborators.Over(Vessel().Item(blank, holdCapacity: 1_000, workpiece: true));

        Assert.That(world.Storage.Fits(Hold, new[] { new ItemAmount(blank, 1) }), Is.False);
    }

    [Test]
    public void Fits_IsFalse_ForAStorageTheVesselDoesNotHave()
    {
        var world = Collaborators.Over(Vessel());

        Assert.That(world.Storage.Fits(new StorageId("nowhere"), new[] { new ItemAmount(Ore, 1) }), Is.False);
    }

    /// <summary>
    /// A buffer full of 3,000 of M, with a schematic turning 50 of M into 25 of F, F filling the
    /// buffer at <paramref name="fullAt"/> of it: at 1,500 the output takes exactly its inputs' volume.
    /// </summary>
    private static (Collaborators World, StorageInstance Buffer, SchematicDefinition Run) FullOfM(long fullAt)
    {
        var m = new ItemId("m");
        var f = new ItemId("f");
        var run = new SchematicId("m_to_f");
        var world = Collaborators.Over(new WorldBuilder()
            .Item(m, holdCapacity: 3_000)
            .Item(f, holdCapacity: fullAt)
            .Storage(Buffer, StorageArchetype.FullHold, new ItemAmount(m, 3_000))
            .Schematic(run, new ItemAmount(f, 25), FacilityType.MatterReactor, inputs: new ItemAmount(m, 50))
            .Producer(Smelter, FacilityType.MatterReactor, run, storage: Buffer));
        return (world, world.State.Vessel.Storages.Single(s => s.Id == Buffer), world.Catalog.Schematics.Get(run));
    }

    [Test]
    public void RunFits_AtExactlyFull_WhenTheOutputTakesExactlyItsInputsVolume()
    {
        // 50 of 3,000 M and 25 of 1,500 F are each a sixtieth of the buffer's volume: the run
        // leaves a full buffer exactly as full, and nothing about it is over.
        var (world, buffer, run) = FullOfM(fullAt: 1_500);

        Assert.That(world.Storage.RunFits(buffer, run), Is.True);
    }

    [Test]
    public void RunFits_IsFalse_WhenTheRunWouldLeaveTheBufferOverFull()
    {
        // The same run with F at 1,000 a buffer: 25 of it takes more volume than the 50 M it came from.
        var (world, buffer, run) = FullOfM(fullAt: 1_000);

        Assert.That(world.Storage.RunFits(buffer, run), Is.False);
    }

    [Test]
    public void DepositFits_WhereverRunFitsAdmitted_OnceTheInputsAreGone()
    {
        // A buffer full of a bulky ore, a third of it spent, and one thing that is a third of the
        // buffer's volume rounded. The start check admits the run; the deposit has to as well, and
        // asking Room (a ceiling against a floor) is one unit short of it.
        var ore = new ItemId("m");
        var thing = new ItemId("x");
        var run = new SchematicId("m_to_x");
        var world = Collaborators.Over(new WorldBuilder()
            .Item(ore, holdCapacity: 1_000_000_000)
            .Item(thing, holdCapacity: 3)
            .Storage(Buffer, StorageArchetype.FullHold, new ItemAmount(ore, 1_000_000_000))
            .Schematic(run, new ItemAmount(thing, 1), FacilityType.MatterReactor, inputs: new ItemAmount(ore, 333_333_333))
            .Producer(Smelter, FacilityType.MatterReactor, run, storage: Buffer));
        var buffer = world.State.Vessel.Storages.Single(s => s.Id == Buffer);

        Assert.That(world.Storage.RunFits(buffer, world.Catalog.Schematics.Get(run)), Is.True, "fixture: the run starts");

        world.Storage.Withdraw(Buffer, ore, 333_333_333);

        Assert.That(world.Storage.Room(Buffer, thing), Is.Zero, "fixture: the plain room says no");
        Assert.That(world.Storage.DepositFits(buffer, thing, 1), Is.True);
        Assert.That(world.Storage.DepositFits(buffer, thing, 2), Is.False, "two of it would leave the buffer over full");
    }

    [Test]
    public void DepositFits_IsFalse_ForAnItemTheCatalogDoesNotKnow_AndOneTheStorageCannotHold()
    {
        var sealedHold = new StorageId("sealed");
        var world = Collaborators.Over(Vessel().Storage(sealedHold, capacityPermille: 0));
        var buffer = world.State.Vessel.Storages.Single(s => s.Id == Buffer);
        var sealedStorage = world.State.Vessel.Storages.Single(s => s.Id == sealedHold);

        Assert.That(world.Storage.DepositFits(buffer, new ItemId("unknown"), 1), Is.False);
        Assert.That(world.Storage.DepositFits(sealedStorage, Ore, 1), Is.False, "no capacity for it at all");
    }
}
