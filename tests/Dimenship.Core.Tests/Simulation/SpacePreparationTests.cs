using Dimenship.Core.Content;
using Dimenship.Core.Planning;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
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
    private static readonly ExecutorId OtherSupply = new("other_supply");
    private static readonly ExecutorId SmelterOut = new("smelter_out");
    private static readonly ExecutorId Link = new("link");
    private static readonly ExecutorId Interconnect = new("interconnect");
    private static readonly StorageId Hold = WorldBuilder.Hold;

    private static WorldBuilder Vessel(params ItemAmount[] hold) =>
        Vessel(StorageArchetype.FullHold, 40_000, hold);

    /// <summary>
    /// The vessel with the smelter's buffer at <paramref name="bufferPermille"/> of a full hold and
    /// the construction unit's hold capacity at <paramref name="unitCapacity"/>, so a test can say
    /// how much of a small buffer the waiting unit takes.
    /// </summary>
    private static WorldBuilder Vessel(long bufferPermille, long unitCapacity, params ItemAmount[] hold) =>
        new WorldBuilder()
            .Item(Bulkhead, holdCapacity: 100_000)
            .Item(DockUnit, holdCapacity: unitCapacity)
            .Storage(Hold, StorageArchetype.FullHold, hold)
            .Storage(Buffer, bufferPermille, new ItemAmount(DockUnit, 1_000))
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

        // A space under preparation always has its price fixed; one of zero would be fitted, and
        // so ready, on the first tick.
        slot.Space.Price = 6_000;

        engine.Advance(3);

        Assert.That(slot.Built, Is.False);

        slot.Space.State = SpaceState.Ready;
        engine.Advance(1);

        Assert.That(slot.Built, Is.True, "the same unit commissions once the space is ready");
        Assert.That(engine.Available(Buffer, DockUnit), Is.Zero);
    }

    /// <summary>
    /// Two bare slots, the smelter's and the other's, priced 6 and then 10 bulkheads, over a hold of
    /// 20. Each has its supply line from the hold; the smelter's buffer also has a line back to the
    /// hold, a line on to the other's buffer, and an interconnect from the hold that the scenario
    /// leaves unbuilt. The smelter's buffer already holds its construction unit.
    /// </summary>
    private static SimulationEngine TwoBareSlots(
        bool otherBare = true, long[]? prices = null, long bufferPermille = StorageArchetype.FullHold,
        long unitCapacity = 40_000)
    {
        var slots = new List<BareSlot> { new(Smelter, Supply, "Gutted.") };
        if (otherBare)
        {
            slots.Add(new BareSlot(Other, OtherSupply, "Open to space."));
        }

        return Lines(Vessel(bufferPermille, unitCapacity, new ItemAmount(Bulkhead, 20_000)))
            .Unfinished(Bulkhead, prices ?? new long[] { 6_000, 10_000 }, slots.ToArray(), Interconnect)
            .Engine();
    }

    private static WorldBuilder Lines(WorldBuilder vessel) =>
        vessel
            .Transport(Supply, Hold, Buffer, 1_000)
            .Transport(OtherSupply, Hold, OtherBuffer, 1_000)
            .Transport(SmelterOut, Buffer, Hold, 1_000)
            .Transport(Link, Buffer, OtherBuffer, 1_000)
            .Transport(Interconnect, Hold, Buffer, 1_000, builtAtStart: false);

    private static FacilityInstance Slot(SimulationEngine engine, ExecutorId id) =>
        engine.State.Vessel.Facilities.Single(f => f.Id == id);

    private static bool IsBuilt(SimulationEngine engine, ExecutorId line) =>
        engine.State.Vessel.Transports.Single(t => t.Id == line).Built;

    private static SpaceReading Reading(SimulationEngine engine, ExecutorId id) =>
        engine.Snapshot.Executors.Single(e => e.Id == id).Space;

    private static int Count(SimulationEngine engine, EventCode code) =>
        engine.State.Journal.Events.Count(e => e.Code == code);

    /// <summary>Hauls <paramref name="quantity"/> bulkheads from the hold by hand, with no plan.</summary>
    private static void Deliver(SimulationEngine engine, long quantity, ExecutorId line, StorageId to) =>
        engine.Enqueue(
            new TaskScript(Array.Empty<Condition>(), new Transfer(Bulkhead, quantity, Hold, to)), line);

    /// <summary>Prepares a slot's space and brings it its whole price down its supply line.</summary>
    private static void Ready(SimulationEngine engine, ExecutorId slot, ExecutorId supply, StorageId buffer)
    {
        engine.PrepareSpace(slot);
        Deliver(engine, Slot(engine, slot).Space.Price, supply, buffer);
        engine.Advance(Slot(engine, slot).Space.Price / 1_000 + 1);
        Assert.That(Slot(engine, slot).Space.State, Is.EqualTo(SpaceState.Ready), "test setup readies the slot");
    }

    [Test]
    public void Preparing_FixesThePrice_BuildsTheSupplyLine_AndMovesNothing()
    {
        var engine = TwoBareSlots();
        var lines = engine.State.Vessel.Transports.Where(t => t.Built).Select(t => t.Id).ToList();

        var result = engine.Execute(new PrepareSpace(Smelter));

        Assert.That(result.Accepted, Is.True, (result as CommandRefused)?.Reason);
        var space = Slot(engine, Smelter).Space;
        Assert.That(space.State, Is.EqualTo(SpaceState.Preparing));
        Assert.That(space.Price, Is.EqualTo(6_000));
        Assert.That(space.Fitted, Is.Zero);
        Assert.That(
            engine.State.Vessel.Transports.Where(t => t.Built).Select(t => t.Id),
            Is.EquivalentTo(lines.Append(Supply)),
            "only the supply line is built");
        Assert.That(engine.Available(Hold, Bulkhead), Is.EqualTo(20_000), "nothing is taken");
        Assert.That(engine.Available(Buffer, Bulkhead), Is.Zero, "nothing is sent");
        Assert.That(engine.Available(Buffer, DockUnit), Is.EqualTo(1_000));
        Assert.That(Count(engine, EventCode.SpacePreparationStarted), Is.EqualTo(1));
        var started = engine.State.Journal.Events.Single(e => e.Code == EventCode.SpacePreparationStarted);
        Assert.That(started.Subject, Is.EqualTo(Smelter.Value));
        Assert.That(started.Category, Is.EqualTo(EventCategory.Production));
        Assert.That(started.Data["price"], Is.EqualTo(6_000));
        Assert.That(Reading(engine, Smelter), Is.EqualTo(new SpaceReading(SpaceState.Preparing, 6_000, 0, 6_000)));
        Assert.That(engine.Snapshot.PreparationMaterial, Is.EqualTo(Bulkhead));
    }

    [Test]
    public void TheSecondSpaceStarted_TakesTheSecondPrice_WhicheverItIs()
    {
        var engine = TwoBareSlots();
        Assert.That(Reading(engine, Smelter), Is.EqualTo(new SpaceReading(SpaceState.Bare, 6_000, 0, 0)),
            "a bare slot reads the price it would take now");

        engine.PrepareSpace(Other);

        Assert.That(Slot(engine, Other).Space.Price, Is.EqualTo(6_000), "the first start takes the first price");
        Assert.That(Reading(engine, Smelter).Price, Is.EqualTo(10_000),
            "the unstarted slot now reads the second price");

        engine.PrepareSpace(Smelter);

        Assert.That(Slot(engine, Smelter).Space.Price, Is.EqualTo(10_000));
        Assert.That(engine.State.Vessel.Preparation!.Started, Is.EqualTo(2));
    }

    [TestCase("unknown", "No facility 'nowhere'.")]
    [TestCase("ready", "other is ready to be built in already.")]
    [TestCase("preparing", "smelter is being prepared already.")]
    [TestCase("whole", "This vessel has no bare hull to prepare.")]
    [TestCase("no price left", "No price is left for another space.")]
    public void PreparingIsRefused_AndChangesNothing(string situation, string reason)
    {
        var (engine, slot) = situation switch
        {
            "unknown" => (TwoBareSlots(), new ExecutorId("nowhere")),
            "ready" => (TwoBareSlots(otherBare: false), Other),
            "preparing" => (TwoBareSlots(), Smelter),
            "whole" => (Lines(Vessel(new ItemAmount(Bulkhead, 20_000))).Engine(), Smelter),
            _ => (TwoBareSlots(prices: new long[] { 6_000 }), Other),
        };
        if (situation is "preparing" or "no price left")
        {
            engine.PrepareSpace(Smelter);
        }

        var before = Fingerprint(engine);
        var snapshot = engine.Snapshot;

        var result = engine.Execute(new PrepareSpace(slot));

        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo(reason));
        Assert.That(Fingerprint(engine), Is.EqualTo(before));
        Assert.That(engine.Snapshot, Is.SameAs(snapshot));
    }

    /// <summary>
    /// The save, which carries the lines and the journal, and the spaces and starts beside it,
    /// which the save does not carry yet.
    /// </summary>
    private static string Fingerprint(SimulationEngine engine) =>
        WorldSave.Write(engine.Catalog, engine.State)
        + string.Join(";", engine.State.Vessel.Facilities.Select(f => $"{f.Id}:{f.Space.State}/{f.Space.Price}/{f.Space.Fitted}"))
        + $";started {engine.State.Vessel.Preparation?.Started}";

    [Test]
    public void BulkheadsAreFitted_TheTickTheyArrive_UpToThePrice()
    {
        var engine = TwoBareSlots();
        engine.PrepareSpace(Smelter);
        Deliver(engine, 2_000, Supply, Buffer);

        for (var tick = 0; tick < 5; tick++)
        {
            engine.Advance(1);
            Assert.That(engine.Available(Buffer, Bulkhead), Is.Zero, "nothing waits in the buffer past its tick");
        }

        var space = Slot(engine, Smelter).Space;
        Assert.That(space.Fitted, Is.EqualTo(2_000));
        Assert.That(space.State, Is.EqualTo(SpaceState.Preparing));
        Assert.That(engine.Available(Hold, Bulkhead), Is.EqualTo(18_000));
        Assert.That(Reading(engine, Smelter), Is.EqualTo(new SpaceReading(SpaceState.Preparing, 6_000, 2_000, 4_000)));
    }

    /// <summary>
    /// Puts bulkheads straight into a buffer. No order can send a slot more than it is owed, so a
    /// surplus there is one the world already held, and only a write to the state can make one.
    /// </summary>
    private static void Stock(SimulationEngine engine, StorageId storage, long quantity)
    {
        var stock = engine.State.Vessel.Storages.Single(s => s.Id == storage).Stock;
        var held = stock.FindIndex(s => s.Item == Bulkhead);
        if (held < 0)
        {
            stock.Add(new StoredItem(Bulkhead, quantity));
        }
        else
        {
            stock[held] = stock[held] with { Amount = stock[held].Amount + quantity };
        }
    }

    [Test]
    public void BulkheadsBeyondThePrice_StayInTheBuffer()
    {
        var engine = TwoBareSlots();
        Stock(engine, Buffer, 7_000);
        engine.PrepareSpace(Smelter);

        engine.Advance(1);

        Assert.That(Slot(engine, Smelter).Space.Fitted, Is.EqualTo(6_000));
        Assert.That(engine.Available(Buffer, Bulkhead), Is.EqualTo(1_000), "only the price is fitted");
    }

    [Test]
    public void Owed_CountsWhatIsFitted_InTheBuffer_OnTheLine_AndOrdered_Alike()
    {
        var engine = TwoBareSlots();
        Assert.That(engine.Owed(Smelter), Is.Zero, "a bare space owes nothing until it starts");

        engine.PrepareSpace(Smelter);
        Assert.That(engine.Owed(Smelter), Is.EqualTo(6_000));

        Deliver(engine, 2_000, Supply, Buffer);
        Assert.That(engine.Owed(Smelter), Is.EqualTo(4_000), "ordered and not yet loaded");

        engine.Advance(1);
        Assert.That(engine.Owed(Smelter), Is.EqualTo(4_000), "one aboard, one ordered");

        engine.Advance(4);
        Assert.That(engine.Owed(Smelter), Is.EqualTo(4_000), "both fitted");

        Stock(engine, Buffer, 9_000);
        Assert.That(engine.Owed(Smelter), Is.Zero, "never below nothing");
        Assert.That(engine.Owed(Other), Is.Zero);
        Assert.That(engine.Owed(new ExecutorId("nowhere")), Is.Zero);
    }

    [Test]
    public void TheLastBulkhead_ReadiesTheSpace_AndLaysItsLines_InOneTick()
    {
        var engine = TwoBareSlots();
        engine.PrepareSpace(Smelter);
        Deliver(engine, 6_000, Supply, Buffer);

        var ticks = 0;
        while (Slot(engine, Smelter).Space.Fitted < 6_000)
        {
            Assert.That(Slot(engine, Smelter).Space.State, Is.EqualTo(SpaceState.Preparing));
            Assert.That(IsBuilt(engine, SmelterOut), Is.False, "no line but the supply line before it is ready");
            engine.Advance(1);
            Assert.That(++ticks, Is.LessThan(20));
        }

        Assert.That(Slot(engine, Smelter).Space.State, Is.EqualTo(SpaceState.Ready), "ready the tick it is fitted");
        Assert.That(Count(engine, EventCode.SpaceReady), Is.EqualTo(1));
        var ready = engine.State.Journal.Events.Single(e => e.Code == EventCode.SpaceReady);
        Assert.That(ready.Subject, Is.EqualTo(Smelter.Value));
        Assert.That(ready.Category, Is.EqualTo(EventCategory.Production));
        Assert.That(IsBuilt(engine, Supply), Is.True);
        Assert.That(IsBuilt(engine, SmelterOut), Is.True, "its line back to the hold is laid with it");
        Assert.That(Reading(engine, Smelter).State, Is.EqualTo(SpaceState.Ready));

        engine.Advance(5);
        Assert.That(Count(engine, EventCode.SpaceReady), Is.EqualTo(1), "a ready space is not readied again");
    }

    [Test]
    public void ALineBetweenTwoBareSlots_WaitsForTheSecond()
    {
        var engine = TwoBareSlots();

        Ready(engine, Smelter, Supply, Buffer);

        Assert.That(IsBuilt(engine, Link), Is.False, "the other end is still bare hull");

        Ready(engine, Other, OtherSupply, OtherBuffer);

        Assert.That(IsBuilt(engine, Link), Is.True, "laid when the second space is ready");
    }

    [Test]
    public void TwoSpacesReadyInOneTick_LayTheLineBetweenThem()
    {
        // Equal prices on equal lines, so both last bulkheads land on the same tick. The smelter is
        // visited first and passes the link by; the other, readied after it, lays it.
        var engine = TwoBareSlots(prices: new long[] { 6_000, 6_000 });
        engine.PrepareSpace(Smelter);
        engine.PrepareSpace(Other);
        Deliver(engine, 6_000, Supply, Buffer);
        Deliver(engine, 6_000, OtherSupply, OtherBuffer);

        var ticks = 0;
        while (Slot(engine, Smelter).Space.State != SpaceState.Ready)
        {
            engine.Advance(1);
            Assert.That(++ticks, Is.LessThan(20));
        }

        Assert.That(Slot(engine, Other).Space.State, Is.EqualTo(SpaceState.Ready), "both on one tick");
        Assert.That(IsBuilt(engine, Link), Is.True);
    }

    [Test]
    public void ALineTheScenarioLeavesUnbuilt_StaysUnbuilt()
    {
        var engine = TwoBareSlots();

        Ready(engine, Smelter, Supply, Buffer);

        Assert.That(IsBuilt(engine, Interconnect), Is.False);
    }

    [Test]
    public void AUnitWaitingInTheBuffer_IsCommissioned_TheTickItsSpaceIsReady()
    {
        var engine = TwoBareSlots();
        engine.PrepareSpace(Smelter);
        Deliver(engine, 6_000, Supply, Buffer);

        var ticks = 0;
        while (Slot(engine, Smelter).Space.State != SpaceState.Ready)
        {
            Assert.That(Slot(engine, Smelter).Built, Is.False);
            engine.Advance(1);
            Assert.That(++ticks, Is.LessThan(20));
        }

        Assert.That(Slot(engine, Smelter).Built, Is.True, "commissioned in the tick that readied it");
        Assert.That(engine.Available(Buffer, DockUnit), Is.Zero);
        var tick = engine.State.Clock.Tick;
        Assert.That(
            engine.State.Journal.Events.Single(e => e.Code == EventCode.FacilityBuilt).Tick, Is.EqualTo(tick));
        Assert.That(
            engine.State.Journal.Events.Single(e => e.Code == EventCode.SpaceReady).Tick, Is.EqualTo(tick));
    }

    /// <summary>Orders bulkheads into a storage as the shell does: a plan, with no assembly target.</summary>
    private static CommandResult Order(SimulationEngine engine, long quantity, StorageId to) =>
        engine.Execute(new OrderGoal(new ItemAmount(Bulkhead, quantity), to));

    private static PlanId Ordered(SimulationEngine engine, long quantity, StorageId to)
    {
        var result = Order(engine, quantity, to);
        Assert.That(result.Accepted, Is.True, (result as CommandRefused)?.Reason);
        return ((CommandAccepted)result).Plan!.Value;
    }

    private static QueueTask ByHand(long? quantity, ExecutorId line, StorageId to) =>
        new(new TaskScript(Array.Empty<Condition>(), new Transfer(Bulkhead, quantity, Hold, to)), line);

    /// <summary>Advances a tick at a time until <paramref name="done"/>, checking each tick, and never past the limit.</summary>
    private static void RunUntil(SimulationEngine engine, Func<bool> done, Action? eachTick = null, int limit = 200)
    {
        for (var i = 0; i < limit && !done(); i++)
        {
            engine.Advance(1);
            eachTick?.Invoke();
        }

        Assert.That(done(), "the condition never came true");
    }

    [TestCase("over the price", "'smelter' is owed 6.000 more and cannot be sent 6.001.")]
    [TestCase("beside an order under way", "'smelter' is owed 0.000 more and cannot be sent 0.001.")]
    [TestCase("open-ended", "'smelter' is owed 6.000 more and cannot be sent an open-ended supply.")]
    [TestCase("bare", "'smelter' is owed 0.000 more and cannot be sent 1.000.")]
    [TestCase("ready, not built", "'other' is owed 0.000 more and cannot be sent 1.000.")]
    public void MoreThanIsOwed_IsRefused(string situation, string reason)
    {
        var engine = TwoBareSlots(otherBare: situation != "ready, not built");
        if (situation == "bare")
        {
            // No built line reaches a bare slot, so a test lays one to ask the question at all.
            engine.State.Vessel.Transports.Single(t => t.Id == Supply).Built = true;
        }
        else if (situation != "ready, not built")
        {
            engine.PrepareSpace(Smelter);
        }

        if (situation == "beside an order under way")
        {
            Ordered(engine, 6_000, Buffer);
        }

        var before = Fingerprint(engine);
        var snapshot = engine.Snapshot;

        Command command = situation switch
        {
            "over the price" => new OrderGoal(new ItemAmount(Bulkhead, 6_001), Buffer),
            "beside an order under way" => new OrderGoal(new ItemAmount(Bulkhead, 1), Buffer),
            "open-ended" => ByHand(null, Supply, Buffer),
            "bare" => ByHand(1_000, Supply, Buffer),
            _ => ByHand(1_000, OtherSupply, OtherBuffer),
        };
        var result = engine.Execute(command);

        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo(reason));
        Assert.That(Fingerprint(engine), Is.EqualTo(before));
        Assert.That(engine.Snapshot, Is.SameAs(snapshot));
    }

    [Test]
    public void AmendingAPreparationPlan_IsRefused()
    {
        var engine = TwoBareSlots();
        engine.PrepareSpace(Smelter);
        var plan = Ordered(engine, 6_000, Buffer);
        engine.Advance(2);
        var before = Fingerprint(engine);

        var result = engine.Execute(new AmendPlan(plan, 3_000));

        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo(
            $"Plan '{plan}' prepares smelter's space and cannot be amended. Cancel it and order the remainder."));
        Assert.That(Fingerprint(engine), Is.EqualTo(before));
    }

    [Test]
    public void ABuiltFacility_TakesBulkheadsAsAnyStorageDoes()
    {
        var engine = TwoBareSlots();
        Ready(engine, Smelter, Supply, Buffer);
        Assert.That(Slot(engine, Smelter).Built, Is.True, "test setup builds the smelter");

        var sent = engine.Execute(ByHand(7_000, Supply, Buffer));
        var standing = engine.Execute(ByHand(null, Supply, Buffer));

        Assert.That(sent.Accepted, Is.True, (sent as CommandRefused)?.Reason);
        Assert.That(standing.Accepted, Is.True, (standing as CommandRefused)?.Reason);
        engine.Advance(20);
        Assert.That(engine.Available(Buffer, Bulkhead), Is.GreaterThan(7_000), "nothing fits a built slot's buffer");
    }

    [Test]
    public void CancelledWithCargoAboard_TheRemainderIsWhatIsMissing()
    {
        var engine = TwoBareSlots();
        engine.PrepareSpace(Smelter);
        var plan = Ordered(engine, 6_000, Buffer);
        var leg = engine.State.Tasks.All.Single(t => t.IsTransfer && t.Transfer.To == Buffer);
        RunUntil(engine, () => leg.MovedQuantity >= 2_000 && leg.LoadedQuantity - leg.MovedQuantity == 1_000);

        engine.Execute(new CancelPlan(plan));
        var owed = engine.Owed(Smelter);
        Assert.That(owed, Is.EqualTo(6_000 - leg.LoadedQuantity), "the cargo aboard is not owed again");
        Ordered(engine, owed, Buffer);

        RunUntil(
            engine,
            () => Slot(engine, Smelter).Space.State == SpaceState.Ready,
            () => Assert.That(
                engine.Snapshot.Transports.Single(t => t.Id == Supply).Status,
                Is.Not.EqualTo(ExecutorStatus.AllQueuedTasksBlocked), $"tick {engine.State.Clock.Tick}"));

        Assert.That(Slot(engine, Smelter).Space.Fitted, Is.EqualTo(6_000));
        Assert.That(engine.Available(Buffer, Bulkhead), Is.Zero);
        Assert.That(engine.Available(Hold, Bulkhead), Is.EqualTo(14_000), "exactly the price left the hold");
    }

    [Test]
    public void AUnitDeliveredEarly_DoesNotStopTheBulkheads()
    {
        // The buffer holds 2,500 bulkheads' worth, and the waiting unit takes two fifths of it.
        var engine = TwoBareSlots(bufferPermille: 25, unitCapacity: 100_000);
        Assert.That(engine.Available(Buffer, DockUnit), Is.EqualTo(1_000), "test setup: the unit is waiting");
        engine.PrepareSpace(Smelter);
        Ordered(engine, engine.Owed(Smelter), Buffer);

        RunUntil(engine, () => Slot(engine, Smelter).Space.State == SpaceState.Ready);

        Assert.That(Slot(engine, Smelter).Built, Is.True, "the unit is commissioned the tick the space is ready");
        Assert.That(engine.Available(Buffer, Bulkhead), Is.Zero);
    }

    [Test]
    public void TwoSpacesAtOnce_BothFinish()
    {
        var engine = TwoBareSlots();
        engine.PrepareSpace(Smelter);
        engine.PrepareSpace(Other);
        Ordered(engine, engine.Owed(Smelter), Buffer);
        Ordered(engine, engine.Owed(Other), OtherBuffer);

        RunUntil(engine, () => Slot(engine, Smelter).Space.State == SpaceState.Ready
            && Slot(engine, Other).Space.State == SpaceState.Ready);

        Assert.That(Slot(engine, Smelter).Space.Fitted, Is.EqualTo(6_000));
        Assert.That(Slot(engine, Other).Space.Fitted, Is.EqualTo(10_000));
        Assert.That(engine.Available(Hold, Bulkhead), Is.EqualTo(4_000));
        Assert.That(engine.Available(Buffer, Bulkhead) + engine.Available(OtherBuffer, Bulkhead), Is.Zero);
    }

    [Test]
    public void APlanDeliveringBulkheads_KeepsTheClaimInvariant_UntilTheSpaceIsReady()
    {
        var engine = TwoBareSlots();
        engine.PrepareSpace(Smelter);
        Ordered(engine, 6_000, Buffer);
        Assert.That(engine.ClaimInvariantViolations(), Is.Empty);

        RunUntil(
            engine,
            () => Slot(engine, Smelter).Space.State == SpaceState.Ready,
            () => Assert.That(engine.ClaimInvariantViolations(), Is.Empty, $"tick {engine.State.Clock.Tick}"));
    }

    private static readonly ItemId Ore = new("ore");
    private static readonly SchematicId Press = new("press");
    private static readonly ExecutorId Alpha = new("alpha");
    private static readonly ExecutorId Beta = new("beta");
    private static readonly StorageId BufferA = new("buffer_a");
    private static readonly StorageId BufferB = new("buffer_b");

    /// <summary>
    /// The smelter's slot, bare and priced at 6 bulkheads, beside two factories that press them out
    /// of ore, each fed from the hold and returning to it. A run takes three ticks and its ore one,
    /// so a move lands with some runs' ore aboard and the rest still in the hold.
    /// </summary>
    private static SimulationEngine TwoPresses() => Presses().Engine();

    private static WorldBuilder Presses() =>
        new WorldBuilder()
            .Item(Bulkhead, holdCapacity: 100_000)
            .Item(DockUnit, holdCapacity: 40_000)
            .Item(Ore, holdCapacity: 100_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 20_000))
            .Storage(Buffer, StorageArchetype.FullHold, new ItemAmount(DockUnit, 1_000))
            .Storage(BufferA)
            .Storage(BufferB)
            .Schematic(Press, new ItemAmount(Bulkhead, 1_000), FacilityType.Factory, effort: 300,
                inputs: new ItemAmount(Ore, 1_000))
            .Producer(Smelter, FacilityType.MatterReactor, initialSchematic: null,
                storage: Buffer, builtAtStart: false, constructionUnit: DockUnit)
            .Producer(Alpha, FacilityType.Factory, null, storage: BufferA)
            .Producer(Beta, FacilityType.Factory, null, storage: BufferB)
            .Transport(Supply, Hold, Buffer, 1_000)
            .Transport(new ExecutorId("feed_a"), Hold, BufferA, 1_000)
            .Transport(new ExecutorId("return_a"), BufferA, Hold, 1_000)
            .Transport(new ExecutorId("feed_b"), Hold, BufferB, 1_000)
            .Transport(new ExecutorId("return_b"), BufferB, Hold, 1_000)
            .Unfinished(Bulkhead, new long[] { 6_000 }, new[] { new BareSlot(Smelter, Supply, "Gutted.") });

    [Test]
    public void MovingTheBulkheadRuns_NeverOverships()
    {
        var engine = TwoPresses();
        engine.PrepareSpace(Smelter);
        var plan = Ordered(engine, 6_000, Buffer);
        var runs = engine.State.Tasks.All.Single(t => t.IsProduce);
        Assert.That(runs.ExecutorId, Is.EqualTo(Alpha), "test setup: the planner presses on Alpha");
        RunUntil(engine, () => runs.RunActive);

        var moved = engine.Execute(new MoveWork(plan, Press, Beta));

        Assert.That(moved.Accepted, Is.True, (moved as CommandRefused)?.Reason);
        RunUntil(
            engine,
            () => Slot(engine, Smelter).Space.State == SpaceState.Ready,
            () => Assert.That(engine.ClaimInvariantViolations(), Is.Empty, $"tick {engine.State.Clock.Tick}"));
        engine.Advance(20);

        Assert.That(Slot(engine, Smelter).Space.Fitted, Is.EqualTo(6_000));
        Assert.That(
            new[] { Hold, Buffer, BufferA, BufferB }.Sum(s => engine.Available(s, Bulkhead)), Is.Zero,
            "exactly the price was pressed, and all of it was fitted");
        Assert.That(engine.Available(Hold, Ore), Is.EqualTo(14_000));
    }

    [Test]
    public void MovingRunsThatDeliverStraightToTheSlot_ResendsWhatItCuts_AndNoMore()
    {
        // Each press has a line straight to the slot's buffer, and the plan presses there directly,
        // so the move cuts a leg into the slot and queues another. The slot is owed nothing beyond
        // the plan, so only what the cut releases lets the new leg through. A line into bare hull
        // starts unbuilt, so the test lays both.
        var outA = new ExecutorId("out_a");
        var outB = new ExecutorId("out_b");
        var engine = Presses()
            .Transport(outA, BufferA, Buffer, 1_000)
            .Transport(outB, BufferB, Buffer, 1_000)
            .Engine();
        foreach (var line in engine.State.Vessel.Transports.Where(t => t.Id == outA || t.Id == outB))
        {
            line.Built = true;
        }

        engine.PrepareSpace(Smelter);
        engine.Commit(new ProductionPlan(
            new ItemAmount(Bulkhead, 6_000), Buffer,
            new[]
            {
                new PlannedTask(Script(new Transfer(Ore, 6_000, Hold, BufferA)), new ExecutorId("feed_a"), 0),
                new PlannedTask(Script(new Produce(Press, 6)), Alpha, 0),
                new PlannedTask(Script(new Transfer(Bulkhead, 6_000, BufferA, Buffer)), outA, 0),
            },
            Array.Empty<Unplannable>(), EstimatedTicks: 1));
        var plan = engine.State.Plans.Plans[^1].Id;
        Assert.That(engine.Owed(Smelter), Is.Zero, "test setup: the plan is all the slot is owed");
        var runs = engine.State.Tasks.All.Single(t => t.IsProduce);
        RunUntil(engine, () => runs.RunActive);

        var moved = engine.Execute(new MoveWork(plan, Press, Beta));

        Assert.That(moved.Accepted, Is.True, (moved as CommandRefused)?.Reason);
        Assert.That(engine.Owed(Smelter), Is.Zero, "the new leg sends exactly what the cut released");
        RunUntil(engine, () => Slot(engine, Smelter).Space.State == SpaceState.Ready);
        engine.Advance(20);
        Assert.That(Slot(engine, Smelter).Space.Fitted, Is.EqualTo(6_000));
        Assert.That(new[] { Hold, Buffer, BufferA, BufferB }.Sum(s => engine.Available(s, Bulkhead)), Is.Zero);

        static TaskScript Script(TaskAction action) => new(Array.Empty<Condition>(), action);
    }
}
