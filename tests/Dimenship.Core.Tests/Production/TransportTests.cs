using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Production;

public class TransportTests
{
    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly ItemId Alloy = WorldBuilder.Alloy;
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly StorageId Buffer = new("buffer");
    private static readonly ExecutorId Line = new("line");
    private static readonly SchematicId Mine = new("mine");
    private static readonly SchematicId Smelt = new("smelt");

    /// <summary>A hold, a buffer, and one line between them. No production at all.</summary>
    private static WorldBuilder Route(
        long atSource,
        long quantity,
        long throughput = 10,
        long bufferPermille = StorageArchetype.FullHold) =>
        new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, atSource))
            .Storage(Buffer, bufferPermille)
            .Transport(Line, Hold, Buffer, throughput)
            .Transfer(Ore, quantity, Hold, Buffer, Line);

    /// <summary>
    /// Writes cargo onto one slot of a line's belt, as a load would leave it, for the transfer
    /// queued on it, and counts it loaded. Booking at loading (co-input spec Decision 1) means play
    /// no longer puts a head on a belt that its destination cannot take, so the frozen belt, which
    /// stays as the defensive path, is reached by writing the state a broken rule would leave.
    /// </summary>
    private static void PutAboard(SimulationEngine engine, int slot, ItemId item, long quantity, int transfer = 0)
    {
        var task = engine.State.Tasks.All.Where(t => t.IsTransfer).ElementAt(transfer);
        engine.State.Vessel.Transports.Single().Belt[slot] = new BeltSlot { Task = task.Id, Item = item, Quantity = quantity };
        task.LoadedQuantity += quantity;
    }

    /// <summary>Fills a storage's stock with one item directly, as the fixture of a defensive test.</summary>
    private static void Stock(SimulationEngine engine, StorageId storage, ItemId item, long quantity) =>
        engine.State.Vessel.Storages.Single(s => s.Id == storage).Stock.Add(new StoredItem(item, quantity));

    [Test]
    public void ATransfer_PicksUpItsThroughputEachTick_AndDeliversATickBehind()
    {
        var engine = Route(atSource: 100, quantity: 100, throughput: 10).Engine();

        engine.Advance(3);

        Assert.That(engine.Available(Buffer, Ore), Is.EqualTo(20), "three picked up, two arrived");
        Assert.That(engine.Available(Hold, Ore), Is.EqualTo(70));
        Assert.That(engine.Snapshot.Transports[0].Cargo.Single().Amount, Is.EqualTo(10),
            "the third tick's load is still on the belt");
    }

    [Test]
    public void ATransfer_CompletesAtItsRequestedQuantity_AndStopsThere()
    {
        var engine = Route(atSource: 100, quantity: 25, throughput: 10).Engine();

        engine.Advance(10);

        Assert.That(engine.Available(Buffer, Ore), Is.EqualTo(25), "not a unit more than asked for");
        var transfer = engine.Snapshot.Tasks.Where(t => t.Action is Transfer).Single();
        Assert.That(transfer.State, Is.EqualTo(TaskState.Complete));
        Assert.That(transfer.MovedQuantity, Is.EqualTo(25));
        Assert.That(engine.Snapshot.Transports[0].Status, Is.EqualTo(ExecutorStatus.NoTasksQueued));
        Assert.That(engine.Snapshot.Transports[0].Cargo, Is.Empty);
    }

    [Test]
    public void ATransfer_CompletesOnDelivery_NotOnPickup()
    {
        // The distinction the belt introduces: a haul whose last unit is aboard has been picked up
        // in full and moved nothing yet. Completing here would tell a plan its material had
        // arrived a whole belt early.
        var engine = Route(atSource: 100, quantity: 10, throughput: 10).Engine();

        engine.Advance(1);

        var transfer = engine.Snapshot.Tasks.Where(t => t.Action is Transfer).Single();
        Assert.That(transfer.LoadedQuantity, Is.EqualTo(10), "all of it is aboard");
        Assert.That(transfer.MovedQuantity, Is.Zero, "and none of it has arrived");
        Assert.That(transfer.State, Is.EqualTo(TaskState.Running));

        engine.Advance(1);
        transfer = engine.Snapshot.Tasks.Where(t => t.Action is Transfer).Single();
        Assert.That(transfer.MovedQuantity, Is.EqualTo(10));
        Assert.That(transfer.State, Is.EqualTo(TaskState.Complete));
    }

    [Test]
    public void CargoTakesTheWholeBelt_HoweverLongTheRouteIs()
    {
        var engine = new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100))
            .Storage(Buffer)
            .Transport(Line, Hold, Buffer, throughputPerTick: 10, lengthTicks: 4)
            .Transfer(Ore, 10, Hold, Buffer, Line)
            .Engine();

        engine.Advance(4);
        Assert.That(engine.Available(Buffer, Ore), Is.Zero, "four ticks of belt, and it is not across yet");
        Assert.That(engine.Snapshot.Transports[0].Cargo.Single().Amount, Is.EqualTo(10));

        engine.Advance(1);
        Assert.That(engine.Available(Buffer, Ore), Is.EqualTo(10), "the fifth tick lands it");
    }

    [Test]
    public void ParcelsReadFromTheHead_AndStepOneSlotTowardsItEachTick()
    {
        // What the base graph draws moving down a line. A parcel loaded this tick sits at the
        // source end, and every tick after it is one slot nearer the head, where it unloads.
        var engine = new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100))
            .Storage(Buffer)
            .Transport(Line, Hold, Buffer, throughputPerTick: 10, lengthTicks: 4)
            .Transfer(Ore, 20, Hold, Buffer, Line)
            .Engine();

        Assert.That(engine.Snapshot.Transports[0].Parcels, Is.Empty, "nothing is aboard before the first tick");

        engine.Advance(1);
        Assert.That(engine.Snapshot.Transports[0].Parcels, Is.EqualTo(new[] { new BeltParcel(3, Ore, 10) }));

        engine.Advance(1);
        Assert.That(
            engine.Snapshot.Transports[0].Parcels,
            Is.EqualTo(new[] { new BeltParcel(2, Ore, 10), new BeltParcel(3, Ore, 10) }),
            "head first, and the second load behind the first");

        engine.Advance(3);
        Assert.That(engine.Snapshot.Transports[0].Parcels, Is.EqualTo(new[] { new BeltParcel(0, Ore, 10) }));
        Assert.That(engine.Available(Buffer, Ore), Is.EqualTo(10));
    }

    [Test]
    public void AFrozenBelt_KeepsItsParcelsWhereTheyStopped()
    {
        // The base graph stops a frozen line's parcels dead. That is only honest if the kernel
        // really does leave them in place. Defensive since lines book room: the parcels are
        // written aboard a line into a buffer that is already full.
        var engine = new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100))
            .Storage(Buffer, capacityPermille: 10, new ItemAmount(Ore, 10))
            .Transport(Line, Hold, Buffer, throughputPerTick: 10, lengthTicks: 3)
            .Transfer(Ore, 100, Hold, Buffer, Line)
            .Engine();
        PutAboard(engine, 0, Ore, 10);
        PutAboard(engine, 2, Ore, 10);

        engine.Advance(1);
        var before = engine.Snapshot.Transports[0];
        Assert.That(before.Status, Is.EqualTo(ExecutorStatus.AllQueuedTasksBlocked), "the buffer is full");

        engine.Advance(5);
        Assert.That(engine.Snapshot.Transports[0].Parcels, Is.EqualTo(before.Parcels));
    }

    [Test]
    public void ALinesCapacity_IsOneTicksThroughputPerTickOfLength()
    {
        var engine = new WorldBuilder()
            .Item(Ore, holdCapacity: 10_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 1_000))
            .Storage(Buffer)
            .Transport(Line, Hold, Buffer, throughputPerTick: 10, lengthTicks: 4)
            .Transfer(Ore, null, Hold, Buffer, Line)
            .Engine();

        Assert.That(engine.Snapshot.Transports[0].Capacity, Is.EqualTo(40));

        // Four ticks of loading fill the belt to the head before the first load lands: the four
        // ticks it took are all it ever holds. (It once showed this by freezing against a buffer
        // with no room; a line now books room at loading and loads nothing toward one.)
        engine.Advance(4);

        var line = engine.Snapshot.Transports[0];
        Assert.That(line.Cargo.Single().Amount, Is.EqualTo(40));
        Assert.That(line.CargoFillPermille, Is.EqualTo(1_000));
        Assert.That(engine.Available(Hold, Ore), Is.EqualTo(960), "and it took no more than that");
    }

    [Test]
    public void PartialTransfer_PicksUpWhatIsThere_PostponesTheRest_AndFinishesWhenMoreArrives()
    {
        // The Planning specification's §7 case: a request to move 60 with 19 at the source takes
        // the 19 immediately rather than waiting for the other 41, and picks the rest up later.
        var extractor = new ExecutorId("extractor");
        var engine = new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 19))
            .Storage(Buffer)
            // Listed after the transport in tick order regardless, since transport steps first.
            .Schematic(Mine, new ItemAmount(Ore, 41), FacilityType.Extractor, effort: 500)
            .Producer(extractor, FacilityType.Extractor, Mine, storage: Hold)
            .Transport(Line, Hold, Buffer, 100)
            .Transfer(Ore, 60, Hold, Buffer, Line)
            .Task(Mine, 1, extractor)
            .Engine();

        engine.Advance(1);

        var transfer = engine.Snapshot.Tasks.Where(t => t.Action is Transfer).Single();
        Assert.That(transfer.LoadedQuantity, Is.EqualTo(19), "it took what was there");
        Assert.That(transfer.State, Is.EqualTo(TaskState.Running));

        engine.Advance(1);
        transfer = engine.Snapshot.Tasks.Where(t => t.Action is Transfer).Single();
        Assert.That(transfer.MovedQuantity, Is.EqualTo(19), "and delivered it a tick later");
        Assert.That(transfer.State, Is.EqualTo(TaskState.Postponed));
        Assert.That(transfer.LastReason, Is.EqualTo(PostponeReason.InsufficientSourceMaterial));
        Assert.That(
            engine.Snapshot.Transports[0].Status,
            Is.EqualTo(ExecutorStatus.NothingToCarry),
            "nothing aboard and nothing to pick up is an empty line, not a blocked one");
        Assert.That(
            engine.Snapshot.Transports[0].BlockReason, Is.Null,
            "the reason belongs to the transfer; the line is stopping nothing");

        // The extractor's five-tick run lands 41 more ore in the hold, and the line finishes.
        engine.Advance(10);
        transfer = engine.Snapshot.Tasks.Where(t => t.Action is Transfer).Single();
        Assert.That(transfer.MovedQuantity, Is.EqualTo(60));
        Assert.That(transfer.State, Is.EqualTo(TaskState.Complete));
    }

    [Test]
    public void AFullDestination_StopsTheTransferAtItsSource_AndNothingIsLeftOnTheBelt()
    {
        // The buffer holds 100 of the 1,000-unit hold capacity, and the transfer asks for 200. The
        // line books what will land (40, 40, then 20) and the rest waits in the hold, where the
        // transfer row says the destination is full. Before lines booked room, the third load was
        // a whole 40, the head kept the 20 that did not fit, and the belt froze.
        var engine = Route(atSource: 500, quantity: 200, throughput: 40, bufferPermille: 100).Engine();

        engine.Advance(10);

        var transfer = engine.Snapshot.Tasks.Where(t => t.Action is Transfer).Single();
        Assert.That(transfer.MovedQuantity, Is.EqualTo(100), "it filled the destination and stopped");
        Assert.That(transfer.LoadedQuantity, Is.EqualTo(100), "and loaded no more than would land");
        Assert.That(transfer.State, Is.EqualTo(TaskState.Postponed));
        Assert.That(transfer.LastReason, Is.EqualTo(PostponeReason.DestinationFull));

        var line = engine.Snapshot.Transports[0];
        Assert.That(line.BlockReason, Is.Null, "nothing aboard, so nothing frozen");
        Assert.That(line.Status, Is.EqualTo(ExecutorStatus.NothingToCarry));
        Assert.That(line.Cargo, Is.Empty);
        Assert.That(engine.Available(Hold, Ore), Is.EqualTo(400), "the rest waits at its source");
    }

    [Test]
    public void AHeadThatDoesNotFit_FreezesTheBelt_AndHoldsWhatWillNotFit()
    {
        // The defensive path: a head its destination cannot take, written aboard as a broken
        // booking would leave it. Ninety of a hundred are in, twenty arrive: ten land, the head
        // keeps ten, and the belt freezes rather than dropping them.
        var engine = Route(atSource: 500, quantity: 200, throughput: 40, bufferPermille: 100).Engine();
        Stock(engine, Buffer, Ore, 90);
        PutAboard(engine, 0, Ore, 20);

        engine.Advance(3);

        var transfer = engine.Snapshot.Tasks.Where(t => t.Action is Transfer).Single();
        Assert.That(transfer.MovedQuantity, Is.EqualTo(10), "what fit landed");
        Assert.That(transfer.LastReason, Is.EqualTo(PostponeReason.DestinationFull));

        var line = engine.Snapshot.Transports[0];
        Assert.That(line.BlockReason, Is.EqualTo(PostponeReason.DestinationFull));
        Assert.That(line.Status, Is.EqualTo(ExecutorStatus.AllQueuedTasksBlocked));
        Assert.That(line.Cargo.Single().Amount, Is.EqualTo(10), "the head keeps what would not fit");
        Assert.That(
            engine.Available(Hold, Ore) + line.Cargo.Single().Amount + engine.Available(Buffer, Ore),
            Is.EqualTo(500 + 20 + 90),
            "nothing vanished in transit");
    }

    [Test]
    public void AFrozenBelt_KeepsItsFill_HoweverPartial_AndTakesNothingOnWhileItIsStuck()
    {
        // The issue's case: the belt is nowhere near full when the far side stops accepting, and
        // it stays exactly that full. Thirty units on a hundred-unit belt, and a destination with
        // no room at all — a belt is rigid, so nothing behind the stuck head moves and the source
        // is not drawn down another unit. Defensive since lines book room: the thirty are written
        // aboard, as a broken booking would leave them.
        var engine = new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 470))
            .Storage(Buffer, 0)
            .Transport(Line, Hold, Buffer, throughputPerTick: 10, lengthTicks: 10)
            .Transfer(Ore, 30, Hold, Buffer, Line)
            .Engine();
        PutAboard(engine, 0, Ore, 10);
        PutAboard(engine, 1, Ore, 10);
        PutAboard(engine, 2, Ore, 10);

        engine.Advance(12);

        var line = engine.Snapshot.Transports[0];
        Assert.That(line.BlockReason, Is.EqualTo(PostponeReason.DestinationFull));
        Assert.That(line.Capacity, Is.EqualTo(100));
        Assert.That(line.CargoFillPermille, Is.EqualTo(300), "blocked at three tenths, not at full");
        Assert.That(engine.Available(Hold, Ore), Is.EqualTo(470));

        engine.Advance(50);

        line = engine.Snapshot.Transports[0];
        Assert.That(line.CargoFillPermille, Is.EqualTo(300), "frozen, not filling");
        Assert.That(engine.Available(Hold, Ore), Is.EqualTo(470), "and picking nothing up");
        Assert.That(line.LoadedLastTick, Is.Zero);
    }

    [Test]
    public void AFrozenBelt_ResumesFromWhereItStopped_WhenTheDestinationFrees()
    {
        // Defensive: a full buffer and a head written aboard that it cannot take. When room
        // appears, the head lands and the belt moves on from exactly where it stopped.
        var engine = new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 500))
            .Storage(Buffer, 30, new ItemAmount(Ore, 30))
            .Transport(Line, Hold, Buffer, throughputPerTick: 10, lengthTicks: 4)
            .Transfer(Ore, null, Hold, Buffer, Line)
            .Engine();
        PutAboard(engine, 0, Ore, 10);
        PutAboard(engine, 2, Ore, 10);

        engine.Advance(5);
        Assert.That(
            engine.Snapshot.Transports[0].BlockReason, Is.EqualTo(PostponeReason.DestinationFull),
            "the buffer is full and the belt stopped");
        Assert.That(engine.Snapshot.Transports[0].Parcels, Is.EqualTo(new[] { new BeltParcel(0, Ore, 10), new BeltParcel(2, Ore, 10) }));

        // Ten units of room appear, and the head lands into them.
        var buffer = engine.State.Vessel.Storages.Single(s => s.Id == Buffer);
        buffer.Stock[0] = new StoredItem(Ore, 20);
        engine.Advance(1);

        Assert.That(engine.Snapshot.Transports[0].DeliveredLastTick, Is.EqualTo(10), "the head landed");
        Assert.That(engine.Snapshot.Transports[0].BlockReason, Is.Null, "and the belt moved again");
        Assert.That(engine.Snapshot.Transports[0].Parcels, Is.EqualTo(new[] { new BeltParcel(1, Ore, 10) }));
    }

    [Test]
    public void AFeedWaitsAtItsSource_AndLoadsAgain_WhenARunFreesTheDestination()
    {
        // The booked behaviour the frozen belt became. A standing feed fills the buffer to all but
        // the queued run's output floor and then waits in the hold, its line empty and nothing
        // frozen. The run is held until then, so it takes nothing; released, it takes ten ore, and
        // the line loads again into the room it freed. The run is queued first because an output
        // floor is kept only for queued work: a feed into a buffer where nothing is queued fills it
        // to the brim, and a run queued afterwards finds no room for its output.
        var refinery = new ExecutorId("refinery");
        var engine = new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Item(Alloy, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 500))
            .Storage(Buffer, 30)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Producer(refinery, FacilityType.MatterReactor, Smelt, storage: Buffer)
            .Transport(Line, Hold, Buffer, throughputPerTick: 10, lengthTicks: 4)
            .Transfer(Ore, null, Hold, Buffer, Line)
            .Engine();
        var run = engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Produce(Smelt, 1)), refinery);
        engine.Hold(run);

        engine.Advance(20);
        var line = engine.Snapshot.Transports[0];
        Assert.That(line.BlockReason, Is.Null, "the buffer filled and nothing froze");
        Assert.That(line.Status, Is.EqualTo(ExecutorStatus.NothingToCarry));
        Assert.That(engine.Available(Buffer, Ore), Is.EqualTo(29), "all but the one alloy's floor");
        var transfer = engine.State.Tasks.All.Single(t => t.IsTransfer);
        Assert.That(transfer.LastReason, Is.EqualTo(PostponeReason.DestinationFull));
        var loaded = transfer.LoadedQuantity;

        engine.Release(run);
        engine.Advance(3);

        Assert.That(engine.Available(Buffer, Alloy), Is.EqualTo(1), "the run consumed the ore");
        Assert.That(transfer.LoadedQuantity, Is.GreaterThan(loaded), "and the line loaded again");
        Assert.That(engine.Snapshot.Transports[0].BlockReason, Is.Null);
    }

    [Test]
    public void AnEmptySource_IsReportedAsSourceMaterial_NotAsAFullDestination()
    {
        // With nothing to move and nowhere to put it, naming the destination would send the
        // player to the wrong end of the route.
        var engine = Route(atSource: 0, quantity: 50, bufferPermille: 0).Engine();

        engine.Advance(1);

        Assert.That(
            engine.Snapshot.Tasks.Where(t => t.Action is Transfer).Single().LastReason,
            Is.EqualTo(PostponeReason.InsufficientSourceMaterial));
    }

    [Test]
    public void Postponement_IsRecordedOnce_NotOncePerTick()
    {
        var engine = Route(atSource: 0, quantity: 50).Engine();

        engine.Advance(200);

        Assert.That(
            engine.Snapshot.RecentEvents.Count(e => e.Code == EventCode.PostponeInsufficientSource),
            Is.EqualTo(1));
    }

    [Test]
    public void ALineWithNothingToPickUp_RaisesNoAlarm_HoweverFullItsDestinationIs()
    {
        // The line has never had anything aboard, so there is nothing it is failing to deliver and
        // nothing for the schematic to paint red. The shortage is upstream, at a storage that
        // reports it perfectly well on its own.
        var engine = Route(atSource: 0, quantity: 50, bufferPermille: 0).Engine();

        engine.Advance(200);

        var line = engine.Snapshot.Transports[0];
        Assert.That(line.Status, Is.EqualTo(ExecutorStatus.NothingToCarry));
        Assert.That(line.BlockReason, Is.Null);
        Assert.That(
            engine.Snapshot.RecentEvents.Any(e => e.Code == EventCode.AllTasksBlocked), Is.False,
            "an empty line blocks nothing, so it announces nothing");

        // The transfer still says exactly why it is waiting. That reading never moved.
        Assert.That(
            engine.Snapshot.Tasks.Where(t => t.Action is Transfer).Single().LastReason,
            Is.EqualTo(PostponeReason.InsufficientSourceMaterial));
    }

    [Test]
    public void ALineStillDelivering_IsRunning_EvenWithNothingLeftToPickUp()
    {
        // A belt draining after its source ran dry is working, not idle and not blocked: it has
        // cargo aboard and the destination is taking it.
        var engine = new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 20))
            .Storage(Buffer)
            .Transport(Line, Hold, Buffer, throughputPerTick: 10, lengthTicks: 4)
            .Transfer(Ore, null, Hold, Buffer, Line)
            .Engine();

        engine.Advance(3);

        var line = engine.Snapshot.Transports[0];
        Assert.That(line.LoadedLastTick, Is.Zero, "the hold ran out after two ticks");
        Assert.That(line.Cargo.Single().Amount, Is.EqualTo(20), "and it is all still travelling");
        Assert.That(line.Status, Is.EqualTo(ExecutorStatus.RunningTask));
    }

    [Test]
    public void TransportRunsBeforeProduction_SoMaterialArrivingThisTickIsUsableThisTick()
    {
        // The ore is in the hold; the refinery works the buffer. The haul takes a tick of belt, so
        // the ore lands on the second tick — and the question this asks is whether the run happens
        // on that same second tick or waits for a third. Transport first means the ore lands and
        // the run begins together, which is what the alloy count below detects.
        var refinery = new ExecutorId("refinery");
        var engine = new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Item(Alloy, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 10))
            .Storage(Buffer)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Producer(refinery, FacilityType.MatterReactor, Smelt, storage: Buffer)
            .Transport(Line, Hold, Buffer, 10)
            .Transfer(Ore, 10, Hold, Buffer, Line)
            .Task(Smelt, 1, refinery)
            .Engine();

        engine.Advance(2);

        Assert.That(
            engine.Available(Buffer, Alloy), Is.EqualTo(1),
            "delivered and smelted in one tick; production-first ordering would need another");
    }

    [Test]
    public void ATransportLine_FinishesLoadingOneTransferBeforeStartingTheNext()
    {
        // Both transfers ride the one route the line runs, so the queue position is the only
        // thing that separates them.
        var engine = new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100))
            .Storage(Buffer)
            .Transport(Line, Hold, Buffer, 10)
            .Transfer(Ore, 30, Hold, Buffer, Line)
            .Transfer(Ore, 30, Hold, Buffer, Line)
            .Engine();

        engine.Advance(3);

        var transfers = engine.Snapshot.Tasks.Where(t => t.Action is Transfer).ToList();
        Assert.That(transfers[0].LoadedQuantity, Is.EqualTo(30), "the first transfer is entirely aboard");
        Assert.That(transfers[1].LoadedQuantity, Is.Zero, "the second has not begun");

        // And the next tick it moves on rather than idling while the first one travels.
        engine.Advance(1);
        transfers = engine.Snapshot.Tasks.Where(t => t.Action is Transfer).ToList();
        Assert.That(transfers[0].State, Is.EqualTo(TaskState.Complete));
        Assert.That(transfers[1].LoadedQuantity, Is.EqualTo(10), "no tick was wasted between them");

        engine.Advance(3);
        Assert.That(
            engine.Snapshot.Tasks.Where(t => t.Action is Transfer).ElementAt(1).State,
            Is.EqualTo(TaskState.Complete));
        Assert.That(engine.Available(Buffer, Ore), Is.EqualTo(60));
    }

    [Test]
    public void ATransferWithNothingToPickUp_DoesNotStallTheOnesBehindIt()
    {
        // The first transfer asks for an item the hold has none of. A line that simply held its
        // queue position would do nothing at all; it must move on to work it can actually do.
        // This is a source-side block, which is the one that leaves the belt free to run.
        var engine = new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Item(Alloy, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100))
            .Storage(Buffer)
            .Transport(Line, Hold, Buffer, 10)
            .Transfer(Alloy, 30, Hold, Buffer, Line)
            .Transfer(Ore, 30, Hold, Buffer, Line)
            .Engine();

        engine.Advance(4);

        Assert.That(engine.Available(Buffer, Ore), Is.EqualTo(30), "the second transfer ran");
        Assert.That(
            engine.Snapshot.Tasks.Where(t => t.Action is Transfer).ElementAt(0).State,
            Is.EqualTo(TaskState.Postponed),
            "and the first is still waiting for material that never came");
    }

    [Test]
    public void ADestinationBlock_StopsTheWholeLine_IncludingTheTransfersBehindIt()
    {
        // The other half of the rule above, and the price of a rigid belt: a head that cannot be
        // put down stops everything, because there is nowhere for the queue behind it to go. The
        // opposing direction is a different line and is not affected by any of this. Defensive
        // since lines book room: the ore head is written aboard a line into a full buffer.
        var engine = new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Item(Alloy, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold,
                new ItemAmount(Ore, 500), new ItemAmount(Alloy, 500))
            .Storage(Buffer, 30, new ItemAmount(Ore, 30))
            .Transport(Line, Hold, Buffer, throughputPerTick: 10, lengthTicks: 2)
            .Transfer(Ore, null, Hold, Buffer, Line)
            .Transfer(Alloy, 30, Hold, Buffer, Line)
            .Engine();
        PutAboard(engine, 0, Ore, 10);

        engine.Advance(20);

        Assert.That(engine.Snapshot.Transports[0].Status, Is.EqualTo(ExecutorStatus.AllQueuedTasksBlocked));
        var alloy = engine.Snapshot.Tasks.Where(t => t.Action is Transfer).ElementAt(1);
        Assert.That(alloy.LoadedQuantity, Is.Zero, "nothing behind the block got aboard");
        Assert.That(alloy.LastReason, Is.EqualTo(PostponeReason.DestinationFull),
            "and it is told what is actually stopping it");
    }

    [Test]
    public void AConditionStopsThePickup_ButCargoAlreadyAboardStillArrives()
    {
        // The producer's carve-out, in transfer form: a condition gates the next pickup and never
        // strands what is already travelling. The gate closes once the hold is down to 70, with
        // three ticks of cargo already on the belt behind it.
        var engine = new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100))
            .Storage(Buffer)
            .Transport(Line, Hold, Buffer, throughputPerTick: 10, lengthTicks: 3)
            .Engine();

        engine.Enqueue(
            new TaskScript(
                new[]
                {
                    new Condition(
                        ConditionKind.StorageItemAmount,
                        new Operand[]
                        {
                            new TargetRef(TargetKind.Storage, Hold.Value),
                            new TargetRef(TargetKind.Item, Ore.Value),
                        },
                        Comparison.GreaterThan,
                        new Literal(70)),
                },
                new Transfer(Ore, null, Hold, Buffer)),
            Line);

        engine.Advance(3);

        Assert.That(engine.Snapshot.Transports[0].Cargo.Single().Amount, Is.EqualTo(30),
            "three ticks of belt, three ticks of cargo, none of it arrived");
        Assert.That(engine.Available(Buffer, Ore), Is.Zero);

        engine.Advance(3);

        var transfer = engine.Snapshot.Tasks.Where(t => t.Action is Transfer).Single();
        Assert.That(transfer.LastReason, Is.EqualTo(PostponeReason.ConditionNotMet),
            "the gate closed on the pickup");
        Assert.That(engine.Available(Buffer, Ore), Is.EqualTo(30), "and the belt still cleared");
        Assert.That(engine.Snapshot.Transports[0].Cargo, Is.Empty);
    }

    [Test]
    public void EnqueueTransfer_RejectsNonsenseRoutes()
    {
        var engine = Route(atSource: 10, quantity: 10).Engine();

        Assert.Throws<ArgumentOutOfRangeException>(() => engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Transfer(Ore, 0, Hold, Buffer)), Line));
        Assert.Throws<ArgumentException>(() => engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Transfer(Ore, 10, Hold, Hold)), Line));
        Assert.Throws<ArgumentException>(
            () => engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Transfer(Ore, 10, Hold, new StorageId("nowhere"))), Line));
        Assert.Throws<ArgumentException>(
            () => engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Transfer(Ore, 10, Hold, Buffer)), new ExecutorId("nobody")));
        Assert.Throws<ArgumentException>(
            () => engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Transfer(new ItemId("unobtanium"), 10, Hold, Buffer)), Line));
    }

    [Test]
    public void ALine_RefusesATransferThatIsNotOnItsRoute()
    {
        // Without this the transfer would sit in a queue no line aboard can serve, which reads as
        // a stalled vessel rather than as the planning mistake it is. A two-way link is two lines,
        // and this is the one that runs the other way refusing work that is not its own.
        var engine = Route(atSource: 10, quantity: 10).Engine();

        Assert.Throws<ArgumentException>(
            () => engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Transfer(Ore, 10, Buffer, Hold)), Line),
            "the line runs hold to buffer, and this asks it to run the other way");
    }

    [Test]
    public void LoadedLastTick_IsWhatTheLineTookOnThatTick()
    {
        var engine = Route(atSource: 100, quantity: 100, throughput: 10).Engine();

        engine.Advance(1);

        Assert.That(engine.Snapshot.Transports[0].LoadedLastTick, Is.EqualTo(10));
        Assert.That(engine.Snapshot.Transports[0].DeliveredLastTick, Is.Zero, "nothing has arrived yet");
    }

    [Test]
    public void TheTickReadings_ReturnToZeroOnAnIdleTick()
    {
        // Without the reset an edge would keep its colour after the line stopped, which is the
        // one thing a live load reading must never do.
        var engine = Route(atSource: 10, quantity: 10, throughput: 10).Engine();

        engine.Advance(2);
        Assert.That(engine.Snapshot.Transports[0].DeliveredLastTick, Is.EqualTo(10), "it finished");

        engine.Advance(1);
        Assert.That(engine.Snapshot.Transports[0].LoadedLastTick, Is.Zero);
        Assert.That(engine.Snapshot.Transports[0].DeliveredLastTick, Is.Zero);
    }

    [Test]
    public void TheTickReadings_CountOnlyTheTickJustFinished_NotTheRunningTotal()
    {
        var engine = Route(atSource: 100, quantity: 100, throughput: 10).Engine();

        engine.Advance(3);

        Assert.That(engine.Snapshot.Tasks.Where(t => t.Action is Transfer).ElementAt(0).MovedQuantity, Is.EqualTo(20));
        Assert.That(
            engine.Snapshot.Transports[0].LoadedLastTick, Is.EqualTo(10),
            "the task accumulates, the line reports one tick");
        Assert.That(engine.Snapshot.Transports[0].DeliveredLastTick, Is.EqualTo(10));
    }

    [Test]
    public void ALineReportsItsRouteAndWhatItCarries()
    {
        var engine = Route(atSource: 100, quantity: 100, throughput: 10).Engine();

        engine.Advance(1);
        var line = engine.Snapshot.Transports[0];

        Assert.That(line.From, Is.EqualTo(Hold));
        Assert.That(line.To, Is.EqualTo(Buffer));
        Assert.That(line.ThroughputPerTick, Is.EqualTo(10));
        Assert.That(line.LengthTicks, Is.EqualTo(1));
        Assert.That(line.Capacity, Is.EqualTo(10));
        Assert.That(line.Cargo.Single().Id, Is.EqualTo(Ore));
        Assert.That(line.CargoFillPermille, Is.EqualTo(1_000));
    }

    [Test]
    public void AnIdleLine_CarriesNothing()
    {
        var engine = Route(atSource: 10, quantity: 10, throughput: 10).Engine();

        engine.Advance(3);

        Assert.That(engine.Snapshot.Transports[0].Cargo, Is.Empty);
        Assert.That(engine.Snapshot.Transports[0].CargoFillPermille, Is.Zero);
    }
    [Test]
    public void DefaultWorld_HoldStarCanCarryFactoryOutput_WhenAPlanQueuesIt()
    {
        // Interconnects are unbuilt. A plan that produces components at Factory Alpha and hauls
        // them through the hold must use the star return, not the A-B link. Two press runs take
        // 160 kg of metal, all of it fed, so both are under way.
        var engine = Shipped.StockedEngine();

        engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Produce(DefaultVessel.PressComponents, 2)), DefaultVessel.FactoryA);
        engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Transfer(DefaultVessel.BasicMetals, 160_000, DefaultVessel.ResourceStorage, DefaultVessel.FactoryABuffer)), DefaultVessel.FactoryAFeed);
        engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Transfer(DefaultVessel.Component, null, DefaultVessel.FactoryABuffer, DefaultVessel.ResourceStorage)), DefaultVessel.FactoryAReturn);

        engine.Advance(600);

        Assert.That(
            engine.Available(DefaultVessel.ResourceStorage, DefaultVessel.Component),
            Is.GreaterThan(0),
            "components reached the hold on the star return");
        Assert.That(
            engine.Snapshot.Tasks.Where(t => t.Action is Transfer)
                .Single(t => t.Executor == DefaultVessel.FactoryAReturn)
                .MovedQuantity,
            Is.GreaterThan(0));
        Assert.That(
            engine.Snapshot.Transports.Single(t => t.Id == DefaultVessel.FactoryLinkAb).Status,
            Is.EqualTo(ExecutorStatus.NoTasksQueued),
            "the unbuilt interconnect must not have been stepped into service");
    }

    /// <summary>
    /// A buffer whose last thousandth of volume is free: room for one unit of a light item and none
    /// of a bulky one. Ore fills a ten-permille buffer at 10 units, Alloy at 1,000, so 9 ore and
    /// 99 alloy leave room for exactly one alloy (<paramref name="alloy"/> 100 leaves none), and a
    /// line queued with an ore transfer ahead of an alloy one.
    /// </summary>
    private static SimulationEngine AlmostFull(long alloy) =>
        new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Item(Alloy, holdCapacity: 100_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100), new ItemAmount(Alloy, 100))
            .Storage(Buffer, 10, new ItemAmount(Ore, 9), new ItemAmount(Alloy, alloy))
            .Transport(Line, Hold, Buffer, throughputPerTick: 10)
            .Transfer(Ore, 5, Hold, Buffer, Line)
            .Transfer(Alloy, 5, Hold, Buffer, Line)
            .Engine();

    [Test]
    public void ALine_PassesOverATransferWithNoRoom_ToLoadTheOneBehindIt()
    {
        // A line books room at its far end when it loads (co-input spec Decision 1), so a transfer
        // whose destination has no room for it is passed over and the next one in queue order
        // loads, as much as its own room allows and no more. Before, the ore was loaded whatever
        // the far end held, froze at the head, and the alloy behind it never got aboard.
        var engine = AlmostFull(alloy: 99);

        engine.Advance(1);

        var transfers = engine.Snapshot.Tasks.Where(t => t.Action is Transfer).ToList();
        Assert.That(transfers[0].LoadedQuantity, Is.Zero, "no room for one ore, so none is loaded");
        Assert.That(transfers[0].LastReason, Is.EqualTo(PostponeReason.DestinationFull));
        Assert.That(transfers[1].LoadedQuantity, Is.EqualTo(1), "room for one alloy, and exactly one is loaded");
        Assert.That(engine.Snapshot.Transports[0].BlockReason, Is.Null);

        engine.Advance(5);

        Assert.That(engine.Available(Buffer, Alloy), Is.EqualTo(100), "the booked alloy landed");
        Assert.That(engine.FillPermille(Buffer), Is.EqualTo(1_000));
        Assert.That(engine.Snapshot.Transports[0].BlockReason, Is.Null, "and nothing ever froze");
    }

    [Test]
    public void ALine_LoadsNothing_WhenNoTransferHasRoom()
    {
        // No fallback to the transfer in queue order: the prototype measured that loading anyway
        // when nothing has room recreates a frozen head, and even four bulkheads deadlocked.
        var engine = AlmostFull(alloy: 100);

        engine.Advance(3);

        var line = engine.Snapshot.Transports[0];
        Assert.That(line.Status, Is.EqualTo(ExecutorStatus.NothingToCarry), "an empty line waiting at its source");
        Assert.That(line.BlockReason, Is.Null, "nothing aboard, so nothing frozen");
        Assert.That(line.Cargo, Is.Empty);
        Assert.That(
            engine.Snapshot.Tasks.Where(t => t.Action is Transfer).Select(t => t.LastReason),
            Is.All.EqualTo(PostponeReason.DestinationFull),
            "each waiting transfer says its destination is full");
        Assert.That(engine.Available(Hold, Ore), Is.EqualTo(100), "and the material waits at its source");
    }

    [Test]
    public void ACargoBookedBeforeAReservationAppeared_StillLands()
    {
        // Eighty ore is aboard when a run is queued whose output floor would refuse that booking
        // now. The cargo landing is the booking it made, so it lands against the buffer's physical
        // room alone (StorageMath.MostThatLands), never against a reservation made after it loaded:
        // counting that would refuse the cargo its own room and freeze the belt.
        var refinery = new ExecutorId("refinery");
        var engine = new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Item(Alloy, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 500))
            .Storage(Buffer, 100)
            .Schematic(Smelt, new ItemAmount(Alloy, 50), FacilityType.MatterReactor, inputs: new ItemAmount(Ore, 10))
            .Producer(refinery, FacilityType.MatterReactor, null, storage: Buffer)
            .Transport(Line, Hold, Buffer, throughputPerTick: 40, lengthTicks: 3)
            .Transfer(Ore, 90, Hold, Buffer, Line)
            .Engine();

        engine.Advance(2);
        var transfer = engine.State.Tasks.All.Single(t => t.IsTransfer);
        Assert.That(transfer.LoadedQuantity, Is.EqualTo(80), "fixture: two loads aboard");

        engine.Execute(new QueueTask(new TaskScript(Array.Empty<Condition>(), new Produce(Smelt, 1)), refinery));
        engine.Advance(6);

        Assert.That(transfer.LoadedQuantity, Is.EqualTo(80), "the queued run's kit leaves no room to book more");
        Assert.That(transfer.LastReason, Is.EqualTo(PostponeReason.DestinationFull));
        Assert.That(engine.Available(Buffer, Ore), Is.EqualTo(80), "every unit booked landed whole");
        Assert.That(engine.Snapshot.Transports[0].Cargo, Is.Empty);
        Assert.That(engine.Snapshot.Transports[0].BlockReason, Is.Null, "and the belt never froze");
    }

    private static readonly ItemId Bot = new("bot");
    private static readonly ItemId Slag = new("slag");
    private static readonly StorageId PadHold = new("pad_hold");
    private static readonly StorageId Hangar = new("hangar");
    private static readonly StorageId SlagHeap = new("slag_heap");
    private static readonly ExecutorId Pad = new("pad");
    private static readonly ExecutorId PadIn = new("pad_in");
    private static readonly StratumId Rift = new("rift");

    /// <summary>
    /// A pad crewed from a hangar holding one bot, a site yielding 500 ore, and a line from a heap
    /// of 1,000 slag into the pad's hold, which 1,000 slag fills. Ore fills the hold at
    /// <paramref name="oreCapacity"/>.
    /// </summary>
    private static WorldBuilder PadVessel(long oreCapacity, long lengthTicks = 1) =>
        new WorldBuilder()
            .Item(Bot, holdCapacity: 1_000_000, bot: true)
            .Item(Ore, holdCapacity: oreCapacity)
            .Item(Slag, holdCapacity: 1_000)
            .Storage(Hold)
            .Storage(PadHold)
            .Storage(Hangar, StorageArchetype.FullHold, new ItemAmount(Bot, 1_000))
            .Storage(SlagHeap, StorageArchetype.FullHold, new ItemAmount(Slag, 1_000))
            .Producer(Pad, FacilityType.MissionDock, null, storage: PadHold, hangar: Hangar)
            .Stratum(Rift, MissionKind.Mining, new[] { new ItemAmount(Bot, 1_000) },
                new[] { new ItemAmount(Ore, 500) }, transitTicks: 10, workTicks: 30)
            .Transport(PadIn, SlagHeap, PadHold, throughputPerTick: 1_000, lengthTicks: lengthTicks);

    [Test]
    public void AFeedIntoThePad_WaitsAtItsSource_AndTheReturnLandsOnItsTick()
    {
        // Review Focus 3, and what ExpeditionTests pinned as a frozen head before lines booked
        // room: the room an expedition away will land in is held back from booking, so the feed
        // loads the 999 slag that fit beside it, and the last unit waits at the heap, not on the
        // belt. The return lands on its tick, and the line is never frozen.
        var trip = SimulationEngine.LaunchPreparationTicks + 2 * 10 + 30;
        var engine = PadVessel(oreCapacity: 1_000_000).Engine();
        Assert.That(engine.Execute(new LaunchExpedition(Pad, Rift)), Is.InstanceOf<CommandAccepted>());
        engine.Execute(new QueueTask(
            new TaskScript(Array.Empty<Condition>(), new Transfer(Slag, 1_000, SlagHeap, PadHold)), PadIn));

        for (var tick = 1; tick <= trip; tick++)
        {
            engine.Advance(1);
            Assert.That(engine.Snapshot.Transports.Single().BlockReason, Is.Null, $"the feed froze at tick {tick}");
            if (tick < trip)
            {
                Assert.That(engine.State.Missions.Missions.Single().Phase, Is.Not.EqualTo(MissionPhase.Delivered));
            }
        }

        Assert.That(engine.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered),
            "the return landed on its tick");
        Assert.That(engine.Available(PadHold, Ore), Is.EqualTo(500));
        Assert.That(engine.Available(PadHold, Slag), Is.EqualTo(999), "every unit that fit beside the return");
        Assert.That(engine.Available(SlagHeap, Slag), Is.EqualTo(1), "and the last waits at its source");
        Assert.That(engine.Snapshot.Transports.Single().Cargo, Is.Empty);
        Assert.That(engine.State.Tasks.All.Single(t => t.IsTransfer).LastReason,
            Is.EqualTo(PostponeReason.DestinationFull));
    }

    [Test]
    public void ALaunch_CountsCargoAboardBoundForThePad()
    {
        // 600 slag aboard a long line into the pad's hold has booked six tenths of it, and the
        // 500 ore the site sends back takes half. The stock alone has room for the yield, the
        // stock and the cargo together do not, and a launch that forgot the cargo would promise
        // the return room the slag is about to land in.
        var engine = PadVessel(oreCapacity: 1_000, lengthTicks: 5).Engine();
        engine.Execute(new QueueTask(
            new TaskScript(Array.Empty<Condition>(), new Transfer(Slag, 600, SlagHeap, PadHold)), PadIn));
        engine.Advance(1);
        Assert.That(engine.Snapshot.Transports.Single().Cargo.Single().Amount, Is.EqualTo(600), "fixture: aboard");
        Assert.That(engine.Available(PadHold, Slag), Is.Zero, "fixture: and none landed");

        var refused = engine.Execute(new LaunchExpedition(Pad, Rift));

        Assert.That(refused, Is.InstanceOf<CommandRefused>());
        Assert.That(engine.State.Missions.Missions, Is.Empty);

        // Without the cargo the same launch is accepted, so it was the cargo that refused it.
        var empty = PadVessel(oreCapacity: 1_000, lengthTicks: 5).Engine();
        Assert.That(empty.Execute(new LaunchExpedition(Pad, Rift)), Is.InstanceOf<CommandAccepted>());
    }

    [Test]
    public void AStandingFeed_StopsAtItsShare_AndThePartnerStillArrives()
    {
        // Review Focus 5. A standing feed of one input into a buffer whose facility has two-input
        // work queued stops at that input's share (co-input spec Decision 4): the room above the
        // output floor, split in proportion to one run of each input. Then the partner, queued
        // behind it on the same line, has room for its whole transfer. Without the share the feed
        // takes everything above the kits, and the partner gets one run's kit and no more.
        var mix = new SchematicId("mix");
        var a = new ItemId("a");
        var b = new ItemId("b");
        var q = new ItemId("q");
        var fab = new ExecutorId("fab");
        var engine = new WorldBuilder()
            .Item(a, holdCapacity: 10_000)
            .Item(b, holdCapacity: 10_000)
            .Item(q, holdCapacity: 10_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(a, 6_000), new ItemAmount(b, 1_000))
            .Storage(Buffer)
            .Schematic(mix, new ItemAmount(q, 100), FacilityType.MatterReactor,
                inputs: new[] { new ItemAmount(a, 100), new ItemAmount(b, 100) })
            .Producer(fab, FacilityType.MatterReactor, mix, storage: Buffer)
            .Transport(Line, Hold, Buffer, throughputPerTick: 50, lengthTicks: 2)
            .Engine();

        // The work is queued and held, so it stays admitted and consumes nothing.
        var work = (CommandAccepted)engine.Execute(new QueueTask(
            new TaskScript(Array.Empty<Condition>(), new Produce(mix, 50)), fab));
        engine.Execute(new HoldTask(work.Tasks.Single()));
        engine.Execute(new QueueTask(new TaskScript(Array.Empty<Condition>(), new Transfer(a, null, Hold, Buffer)), Line));
        var partner = (CommandAccepted)engine.Execute(new QueueTask(
            new TaskScript(Array.Empty<Condition>(), new Transfer(b, 500, Hold, Buffer)), Line));

        // One run's kit of each input is 100 of 10,000, a hundredth; the output floor another
        // hundredth. The room above the floor, 990 thousandths, splits evenly: 4,950 of each.
        const long share = 4_950;
        for (var tick = 0; tick < 400; tick++)
        {
            engine.Advance(1);
            var aboard = engine.State.Vessel.Transports.Single().Belt
                .Where(s => s is not null && s.Item == a).Sum(s => s!.Quantity);
            Assert.That(engine.Available(Buffer, a) + aboard, Is.LessThanOrEqualTo(share), $"past its share at tick {tick}");
            Assert.That(engine.Snapshot.Transports.Single().BlockReason, Is.Null);
        }

        Assert.That(engine.Available(Buffer, a), Is.EqualTo(share), "the feed filled its share");
        Assert.That(engine.State.Tasks.Task(partner.Tasks.Single()), Is.Null.Or.Property("IsFinished").True,
            "and the partner arrived whole");
        Assert.That(engine.Available(Buffer, b), Is.EqualTo(500));
    }
}
