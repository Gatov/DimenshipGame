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
    public void Bookable_HoldsBackOneRunsOutput_ForTheQueuedRun_AndRoomDoesNot()
    {
        // A hundred alloy is a fifth of the buffer, so a feed may fill four fifths of it with ore
        // and the queued run still has somewhere to put its output. The hold-back is the admitted
        // run's output floor (co-input spec Decision 3), which a line books against; a facility set
        // up for the run with nothing queued keeps none, and its feed may fill the buffer.
        var world = Collaborators.Over(Vessel()
            .Schematic(Smelt, new ItemAmount(Alloy, 100), FacilityType.MatterReactor, inputs: new ItemAmount(Ore, 100))
            .Producer(Smelter, FacilityType.MatterReactor, Smelt, storage: Buffer));
        Assert.That(world.Budget.Bookable(Buffer, Ore, world.Budget.Admit(Buffer)), Is.EqualTo(1_000), "nothing queued");

        var queued = Collaborators.Over(Vessel()
            .Schematic(Smelt, new ItemAmount(Alloy, 100), FacilityType.MatterReactor, inputs: new ItemAmount(Ore, 100))
            .Producer(Smelter, FacilityType.MatterReactor, Smelt, storage: Buffer)
            .Task(Smelt, 1, Smelter));

        Assert.That(queued.Storage.Room(Buffer, Ore), Is.EqualTo(1_000));
        Assert.That(queued.Budget.Bookable(Buffer, Ore, queued.Budget.Admit(Buffer)), Is.EqualTo(800));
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

    [Test]
    public void FitsCountingCargoAboard_AndRoom_AgreeWithTheOccupancy_AfterABoundaryRunsInputsAreGone()
    {
        // A buffer full of a bulky ore, a third of it spent, and one thing that is a third of the
        // buffer's volume rounded. A production deposit asks Fits counting cargo aboard (co-input
        // plan, Calls 8), and Room is exact too: both say one fits and two do not, which is what
        // the occupancy reads, each holding floored once. The deposit's old question, a ceiling of
        // the output's volume against a floor of the free volume, said no to the one.
        var ore = new ItemId("m");
        var thing = new ItemId("x");
        var world = Collaborators.Over(new WorldBuilder()
            .Item(ore, holdCapacity: 1_000_000_000)
            .Item(thing, holdCapacity: 3)
            .Storage(Buffer, StorageArchetype.FullHold, new ItemAmount(ore, 1_000_000_000)));

        world.Storage.Withdraw(Buffer, ore, 333_333_333);

        Assert.That(world.Storage.Room(Buffer, thing), Is.EqualTo(1));
        Assert.That(world.Storage.Fits(Buffer, new[] { new ItemAmount(thing, 1) }, countAboard: true), Is.True);
        Assert.That(world.Storage.Fits(Buffer, new[] { new ItemAmount(thing, 2) }, countAboard: true), Is.False,
            "two of it would leave the buffer over full");
    }

    [Test]
    public void MostWithin_IsTheLargestAmountWhoseFlooredVolumeFits()
    {
        // 25 of an item 1,500 fill a storage take 16,666,666 / 10⁹ of it, floored, and 26 take
        // 17,333,333: a room of exactly 16,666,666 holds 25, and one unit of volume less holds 24.
        Assert.That(StorageMath.MostWithin(1_500, 16_666_666), Is.EqualTo(25));
        Assert.That(StorageMath.MostWithin(1_500, 16_666_665), Is.EqualTo(24));
        Assert.That(StorageMath.MostWithin(1_000, -1), Is.Zero, "a negative room holds nothing");
        Assert.That(StorageMath.MostWithin(0, 1_000), Is.Zero, "nor does an item with no capacity");
    }

    [Test]
    public void Aboard_CountsEveryBeltBoundForTheStorage_AndNothingElse()
    {
        // Two feeds into the buffer carry ore and alloy; a line out of it and a line into another
        // storage carry ore too, and neither is bound for the buffer.
        var elsewhere = new StorageId("elsewhere");
        var world = Collaborators.Over(Vessel()
            .Storage(elsewhere)
            .Transport(new ExecutorId("feed_one"), Hold, Buffer, 10, lengthTicks: 3)
            .Transport(new ExecutorId("feed_two"), Hold, Buffer, 10, lengthTicks: 2)
            .Transport(new ExecutorId("out"), Buffer, Hold, 10, lengthTicks: 2)
            .Transport(new ExecutorId("other"), Hold, elsewhere, 10, lengthTicks: 2));
        Load(world, "feed_one", 0, Ore, 7);
        Load(world, "feed_one", 2, Ore, 5);
        Load(world, "feed_two", 1, Alloy, 4);
        Load(world, "out", 0, Ore, 100);
        Load(world, "other", 1, Ore, 1_000);

        Assert.That(world.Storage.Aboard(Buffer, Ore), Is.EqualTo(12));
        Assert.That(world.Storage.Aboard(Buffer, Alloy), Is.EqualTo(4));
        Assert.That(world.Storage.Aboard(Hold, Ore), Is.EqualTo(100), "the line out of the buffer is bound for the hold");
        Assert.That(world.Storage.Aboard(Buffer, WorldBuilder.Chip), Is.Zero);
        Assert.That(
            world.Storage.CargoBoundFor(Buffer), Is.EqualTo(new[] { new ItemAmount(Ore, 12), new ItemAmount(Alloy, 4) }),
            "one entry per item, in the order the belts first show it");
    }

    [Test]
    public void Pending_IsTheOutputOfRunsInProgressThere()
    {
        // A smelter at the buffer runs; an unbuilt one there and a built one at the hold have runs
        // marked too, and neither puts anything down in the buffer.
        var idle = new ExecutorId("idle_smelter");
        var away = new ExecutorId("away_smelter");
        var world = Collaborators.Over(Vessel()
            .Schematic(Smelt, new ItemAmount(Alloy, 100), FacilityType.MatterReactor, inputs: new ItemAmount(Ore, 100))
            .Producer(Smelter, FacilityType.MatterReactor, Smelt, storage: Buffer)
            .Producer(idle, FacilityType.MatterReactor, Smelt, storage: Buffer, builtAtStart: false)
            .Producer(away, FacilityType.MatterReactor, Smelt, storage: Hold)
            .Task(Smelt, 2, Smelter)
            .Task(Smelt, 2, idle)
            .Task(Smelt, 2, away));

        Assert.That(world.Storage.Pending(Buffer, Alloy), Is.Zero, "nothing has started");

        var running = Running(world, Smelter);
        Running(world, idle);
        Running(world, away);
        Assert.That(world.Storage.Pending(Buffer, Alloy), Is.EqualTo(100), "one run's output, from the built smelter alone");
        Assert.That(world.Storage.Pending(Buffer, Ore), Is.Zero, "the inputs are not pending; they are gone");
        Assert.That(world.Storage.Pending(Hold, Alloy), Is.EqualTo(100));

        running.RunActive = false;
        running.RunAwaitingDeposit = true;
        Assert.That(world.Storage.Pending(Buffer, Alloy), Is.EqualTo(100), "a run waiting to deposit is still pending");

        running.RunAwaitingDeposit = false;
        Assert.That(world.Storage.Pending(Buffer, Alloy), Is.Zero, "a deposited run is stock, not pending");
    }

    [Test]
    public void Fits_CountingCargoAboard_FloorsTheArrivalWithTheHolding_AsTheOccupancyWillRead()
    {
        // Three thousand million of a fine powder fill the buffer, so one of it is a third of a
        // volume unit and floors to nothing alone. One in stock and one aboard read as nothing;
        // 3,000,000,001 arriving reads as exactly full alone. Floored apart, the arrival fits;
        // landed together, 3,000,000,003 read one unit over full. Counting cargo aboard is the
        // deposit's question (co-input plan, Calls 8), so it is asked of the holding as it will be.
        var powder = new ItemId("powder");
        var world = Collaborators.Over(Vessel()
            .Item(powder, holdCapacity: 3_000_000_000)
            .Transport(new ExecutorId("feed_one"), Hold, Buffer, 10, lengthTicks: 2));
        world.Storage.Deposit(Buffer, powder, 1);
        Load(world, "feed_one", 0, powder, 1);

        Assert.That(world.Storage.Fits(Buffer, new[] { new ItemAmount(powder, 3_000_000_000) }, countAboard: true), Is.True,
            "3,000,000,002 together read exactly full");
        Assert.That(world.Storage.Fits(Buffer, new[] { new ItemAmount(powder, 3_000_000_001) }, countAboard: true), Is.False,
            "3,000,000,003 together read one unit over full");
        Assert.That(world.Storage.Fits(Buffer, new[] { new ItemAmount(powder, 3_000_000_001) }), Is.True,
            "without cargo aboard the answer floors the arrival apart, as it always did");
    }

    /// <summary>Writes cargo onto one slot of a line's belt, as a load would leave it.</summary>
    private static void Load(Collaborators world, string line, int slot, ItemId item, long quantity) =>
        world.State.Vessel.Transports.Single(t => t.Id == new ExecutorId(line)).Belt[slot] =
            new BeltSlot { Task = new TaskId(1), Item = item, Quantity = quantity };

    /// <summary>Marks a facility's first queued task as its current run, inputs consumed, as a start leaves it.</summary>
    private static TaskInstance Running(Collaborators world, ExecutorId facility)
    {
        var instance = world.State.Vessel.Facilities.Single(f => f.Id == facility);
        var task = world.State.Tasks.Task(instance.Queue[0])!;
        instance.Current = task.Id;
        task.RunActive = true;
        return task;
    }

    [Test]
    public void FitsCountingCargoAboard_IsFalse_ForAnItemTheCatalogDoesNotKnow_AndRoomIsNothing_WhereThereIsNoCapacity()
    {
        // The deposit's question refuses an item the catalog does not know. An output a buffer has
        // no capacity for never gets as far as a deposit: the run rule refuses it at the start
        // (RoomBudget.RunFits), and Room answers nothing for it.
        var sealedHold = new StorageId("sealed");
        var world = Collaborators.Over(Vessel().Storage(sealedHold, capacityPermille: 0));

        Assert.That(world.Storage.Fits(Buffer, new[] { new ItemAmount(new ItemId("unknown"), 1) }, countAboard: true), Is.False);
        Assert.That(world.Storage.Room(sealedHold, Ore), Is.Zero, "no capacity for it at all");
    }

    [Test]
    public void Room_CountsCargoAboard_AndIsExact()
    {
        // Room is what a booked line leaves (co-input plan, Calls 8): 300 ore aboard a line into the
        // buffer have booked three tenths of it, so 700 more fit, or 350 alloy.
        var world = Collaborators.Over(Vessel().Transport(new ExecutorId("feed_one"), Hold, Buffer, 10, lengthTicks: 2));
        Load(world, "feed_one", 1, Ore, 300);

        Assert.That(world.Storage.Room(Buffer, Ore), Is.EqualTo(700));
        Assert.That(world.Storage.Room(Buffer, Alloy), Is.EqualTo(350));
    }
}
