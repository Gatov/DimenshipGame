using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// Orders whose goods do not stay in storage (room programs spec, Decision 7, and the unfinished
/// vessel): a construction unit or bulkheads go on from storage to a slot as they become free and as
/// they fit, in rank order, a bot goes to the hangar, and a pad's hold is unloaded when the player
/// presses. Material is weighed at every tick (<see cref="MaterialLedger"/>), which counts a unit
/// commissioned and a bulkhead fitted, so nothing a delivery moves can appear or vanish on the way.
/// </summary>
public class DeliveryTests
{
    /// <summary>The unfinished vessel with its hold opening on exactly this stock.</summary>
    private static SimulationEngine Unfinished(params ItemAmount[] stock) =>
        SimulationEngine.NewGame(Shipped.Catalog, Shipped.DefaultVessel.WithHoldStock(stock));

    private static CommandResult Place(
        SimulationEngine engine, ItemId item, long quantity, StorageId destination, ExecutorId? target = null) =>
        engine.Execute(new PlaceOrder(engine.PlanOrder(new OrderRequest(new ItemAmount(item, quantity), destination, target))));

    /// <summary>Places an order to <paramref name="destination"/>, asserting it is accepted.</summary>
    private static Order Send(
        SimulationEngine engine, ItemId item, long quantity, StorageId destination, ExecutorId? target = null)
    {
        var result = Place(engine, item, quantity, destination, target);
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return engine.State.Orders.Find(((CommandAccepted)result).Order!.Value)!;
    }

    private static void Accept(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    private static string Refused(SimulationEngine engine, Command command)
    {
        var before = engine.Snapshot;
        var result = engine.Execute(command);
        Assert.That(result, Is.TypeOf<CommandRefused>());
        Assert.That(engine.Snapshot, Is.SameAs(before), "a refusal changes nothing");
        return ((CommandRefused)result).Reason;
    }

    private static FacilitySpace Space(SimulationEngine engine, ExecutorId slot) => Room(engine, slot).Space;

    private static TransportInstance Line(SimulationEngine engine, ExecutorId line) =>
        engine.State.Vessel.Transports.Single(t => t.Id == line);

    [Test]
    public void AnOrderToAStorageThatRefusesItsItem_IsRefused_InTheItemsWords()
    {
        // The composer shows the kernel's refusal as it is (Task 10), so it names the item as the
        // player reads it and never by its id.
        var engine = Shipped.Engine();
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(DefaultVessel.MatterMix, 1_000), DefaultVessel.Hangar));

        Assert.That(Refused(engine, new PlaceOrder(plan)), Does.EndWith("does not take Matter Mix."));
    }

    [Test]
    public void AConstructionUnit_IsDeliveredToItsSlot_AndTheSlotIsBuilt()
    {
        // Launch Pad 1's slot is ready from the start and its unit is the opening hold's metal: the
        // unit is made in Factory Alpha, goes home, and leaves storage for the pad's own hold.
        var engine = Shipped.Engine();
        var order = Send(engine, MissionDockConstructionUnit, 1_000, DockAHold, DockA);
        Assert.That(order.Jobs, Has.Count.EqualTo(1), "fixture: the unit is made, not taken from storage");
        var ledger = new MaterialLedger(engine);

        ledger.AdvanceUntil(() => order.State == OrderState.Complete, 600, "the pad's order completes");

        Assert.That(Room(engine, DockA).Built, Is.True, "the unit delivered to the pad's hold commissions it");
        Assert.That(order.Delivered, Is.EqualTo(1_000));
        Assert.That(engine.Available(DockAHold, MissionDockConstructionUnit), Is.Zero);
        Assert.That(InHold(engine, MissionDockConstructionUnit), Is.Zero);
        Assert.That(engine.State.Tasks.All.Where(t => t.Purpose != HaulPurpose.None), Is.Empty);
    }

    [Test]
    public void TwoFactoryBuildsOrderedTogether_BothCommission()
    {
        // The defect the scheduling baseline found, under the old plans: the second build read the
        // first build's unit as its own supply and never commissioned. An order reads storage's free
        // stock only and makes its own unit, so two builds placed back to back each press one. Two
        // factories are 20,000 kg of metal, which the stocked hold has.
        var engine = Shipped.StockedEngine();
        var b = Send(engine, FactoryConstructionUnit, 1_000, FactoryBBuffer, FactoryB);
        var c = Send(engine, FactoryConstructionUnit, 1_000, FactoryCBuffer, FactoryC);
        Assert.That((b.Jobs.Count, c.Jobs.Count), Is.EqualTo((1, 1)), "fixture: each order makes its own unit");
        var ledger = new MaterialLedger(engine);

        ledger.AdvanceUntil(() => b.IsFinished && c.IsFinished, 3_000, "both builds finish");

        Assert.That((b.State, c.State), Is.EqualTo((OrderState.Complete, OrderState.Complete)));
        Assert.That(Room(engine, FactoryB).Built, Is.True);
        Assert.That(Room(engine, FactoryC).Built, Is.True);
    }

    [Test]
    public void AConstructionUnit_OrderedBeforeItsSpaceIsReady_WaitsInTheSlot_AndIsCommissionedWhenItIs()
    {
        var engine = Unfinished(new ItemAmount(MatterReactorConstructionUnit, 1_000), new ItemAmount(Bulkhead, 6_000));
        Accept(engine, new PrepareSpace(ReactorB));
        var unit = Send(engine, MatterReactorConstructionUnit, 1_000, ReactorBBuffer, ReactorB);
        var ledger = new MaterialLedger(engine);

        ledger.AdvanceUntil(() => unit.State == OrderState.Complete, 50, "the unit reaches the slot");
        ledger.Advance(5);

        Assert.That(engine.Available(ReactorBBuffer, MatterReactorConstructionUnit), Is.EqualTo(1_000),
            "the unit waits in the slot's buffer while its space is prepared");
        Assert.That(Room(engine, ReactorB).Built, Is.False);

        var bulkheads = Send(engine, Bulkhead, 6_000, ReactorBBuffer, ReactorB);
        ledger.AdvanceUntil(() => Room(engine, ReactorB).Built, 50, "the slot is built once its space is ready");

        Assert.That(bulkheads.State, Is.EqualTo(OrderState.Complete));
        Assert.That(Space(engine, ReactorB).State, Is.EqualTo(SpaceState.Ready));
        Assert.That(engine.Available(ReactorBBuffer, MatterReactorConstructionUnit), Is.Zero);
    }

    [Test]
    public void AUnitForABareSlot_WaitsForItsSupplyLine_AndADestinationNoLineWillReach_IsRefused()
    {
        // A bare slot's supply line is laid when its space is started, so its unit is accepted and
        // waits in storage until then; the extractor's buffer has no line from storage at all.
        var engine = Unfinished(new ItemAmount(MatterReactorConstructionUnit, 1_000), new ItemAmount(BasicMetals, 1_000_000));
        var unit = Send(engine, MatterReactorConstructionUnit, 1_000, ReactorBBuffer, ReactorB);
        Assert.That(Refused(engine, new PlaceOrder(engine.PlanOrder(new OrderRequest(new ItemAmount(MatterMix, 1_000), ExtractorBuffer)))),
            Is.EqualTo("No line from storage reaches Extractor Buffer, so nothing could be delivered there."));
        var ledger = new MaterialLedger(engine);

        ledger.Advance(20);
        Assert.That((Hauls(engine, HaulPurpose.Delivery).Count, InHold(engine, MatterReactorConstructionUnit)), Is.EqualTo((0, 1_000L)),
            "no built line reaches the bare slot, so the unit waits in storage");

        Accept(engine, new PrepareSpace(ReactorB));
        ledger.AdvanceUntil(() => unit.State == OrderState.Complete, 20, "the unit leaves on the supply line");
        Assert.That(engine.Available(ReactorBBuffer, MatterReactorConstructionUnit), Is.EqualTo(1_000));
    }

    [Test]
    public void Bulkheads_LeaveForTheSlotAsTheyAreMade_InRankOrder()
    {
        // As they are made: six bulkheads made one at a time in Factory Alpha; the first is fitted
        // before the last is made.
        var engine = Unfinished(new ItemAmount(BasicMetals, 40_000_000), new ItemAmount(Component, 200_000));
        Accept(engine, new PrepareSpace(ReactorB));
        var order = Send(engine, Bulkhead, 6_000, ReactorBBuffer, ReactorB);
        var job = Job(engine, order, order.Jobs.Count - 1);
        Assert.That(engine.Catalog.Schematics.Get(job.Produce.Schematic).Output.Item, Is.EqualTo(Bulkhead), "fixture: the last job makes the bulkheads");
        var ledger = new MaterialLedger(engine);

        ledger.AdvanceUntil(() => Space(engine, ReactorB).Fitted > 0, 2_000, "the first bulkhead is fitted");
        Assert.That(job.CompletedRuns, Is.LessThan(6), "a bulkhead leaves for the slot as soon as it is home");

        ledger.AdvanceUntil(() => order.State == OrderState.Complete, 5_000, "the order completes");
        Assert.That((Space(engine, ReactorB).State, Space(engine, ReactorB).Fitted), Is.EqualTo((SpaceState.Ready, 6_000L)));
        Assert.That(order.Delivered, Is.EqualTo(6_000));
        Assert.That(InHold(engine, Bulkhead), Is.Zero);

        // In rank order: two orders count on the same two bulkheads, and the one ranked first gets both.
        var ranked = Unfinished(new ItemAmount(Bulkhead, 2_000));
        Accept(ranked, new PrepareSpace(ReactorB));
        Accept(ranked, new PrepareSpace(FactoryB));
        var placedFirst = Send(ranked, Bulkhead, 2_000, FactoryBBuffer, FactoryB);
        var rankedFirst = Send(ranked, Bulkhead, 2_000, ReactorBBuffer, ReactorB);
        Assert.That(placedFirst.Jobs.Concat(rankedFirst.Jobs), Is.Empty, "fixture: both read storage as covering them");
        Accept(ranked, new RankOrder(rankedFirst.Id, 0));
        var rankedLedger = new MaterialLedger(ranked);

        rankedLedger.Advance(1);

        var delivery = Hauls(ranked, HaulPurpose.Delivery).Single();
        Assert.That((delivery.ForOrder, delivery.Transfer.To, delivery.Transfer.Quantity),
            Is.EqualTo(((OrderId?)rankedFirst.Id, ReactorBBuffer, (long?)2_000)));

        rankedLedger.AdvanceUntil(() => rankedFirst.State == OrderState.Complete, 50, "the first-ranked order completes");
        rankedLedger.Advance(20);
        Assert.That((placedFirst.State, placedFirst.Delivered), Is.EqualTo((OrderState.Active, 0L)),
            "the order ranked second waits for bulkheads nobody is making");
        Assert.That(Space(ranked, FactoryB).Fitted, Is.Zero);
    }

    /// <summary>
    /// Two orders may send goods to one place in one tick, and the second must count what the first is sending. The whole
    /// call is decided before any haul is made, so storage alone cannot say so: decided without it, both would send all
    /// that fits, and one haul would wait at storage for good.
    /// </summary>
    [Test]
    public void TwoOrdersSentToOnePlace_TogetherSendNoMoreThanItHolds()
    {
        var engine = WithFactoryBeta(new ItemAmount(Component, 500_000_000));
        Assert.That(engine.Room(FactoryBBuffer, Component), Is.EqualTo(800_000), "fixture: less than either order");
        for (var order = 0; order < 2; order++)
        {
            Send(engine, Component, 1_000_000, FactoryBBuffer);
        }

        engine.Advance(1);

        Assert.That(Hauls(engine, HaulPurpose.Delivery).Select(h => h.Transfer.Quantity), Is.EqualTo(new long?[] { 800_000 }));
    }

    [Test]
    public void ASlot_IsNeverSentMoreThanItOwes()
    {
        var engine = Unfinished(new ItemAmount(Bulkhead, 10_000));
        Accept(engine, new PrepareSpace(ReactorB));
        var four = Send(engine, Bulkhead, 4_000, ReactorBBuffer, ReactorB);
        Assert.That(engine.Owed(ReactorB), Is.EqualTo(2_000), "an order's undelivered bulkheads are still to come");

        Assert.That(Refused(engine, new PlaceOrder(engine.PlanOrder(new OrderRequest(new ItemAmount(Bulkhead, 3_000), ReactorBBuffer, ReactorB)))),
            Does.Contain("is owed"));
        var two = Send(engine, Bulkhead, 2_000, ReactorBBuffer, ReactorB);
        Assert.That(engine.Owed(ReactorB), Is.Zero);

        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => four.State == OrderState.Complete && two.State == OrderState.Complete, 100, "both orders complete");

        Assert.That((Space(engine, ReactorB).State, Space(engine, ReactorB).Fitted), Is.EqualTo((SpaceState.Ready, 6_000L)));
        Assert.That(engine.Available(ReactorBBuffer, Bulkhead), Is.Zero, "nothing past the price reached the slot");
        Assert.That(InHold(engine, Bulkhead), Is.EqualTo(4_000));

        // A bare slot is owed nothing, so it is sent nothing.
        Assert.That(Refused(engine, new PlaceOrder(engine.PlanOrder(new OrderRequest(new ItemAmount(Bulkhead, 1_000), FactoryBBuffer, FactoryB)))),
            Does.Contain("is owed"));
    }

    // ------------------------------------------------------------------------------------------------
    // A slot is never sent a unit it does not need (the owner, 2026-12-17; random play's finding 4).
    // Three units in a preparing slot used to fill its buffer, so no bulkhead could ever arrive.
    // ------------------------------------------------------------------------------------------------

    private static string RefusedUnits(SimulationEngine engine, ItemId unit, long quantity, StorageId to, ExecutorId? target = null) =>
        Refused(engine, new PlaceOrder(engine.PlanOrder(new OrderRequest(new ItemAmount(unit, quantity), to, target))));

    [Test]
    public void ThreeUnitsAtOnce_AreRefused_InEverySpaceState_UntilTheSlotIsBuilt()
    {
        var bare = Unfinished(new ItemAmount(MatterReactorConstructionUnit, 3_000));
        Assert.That(RefusedUnits(bare, MatterReactorConstructionUnit, 3_000, ReactorBBuffer),
            Is.EqualTo("'Matter Reactor Beta' needs 1 more Matter Reactor Construction Unit and cannot be sent 3."),
            "a bare slot");

        Accept(bare, new PrepareSpace(ReactorB));
        Assert.That(RefusedUnits(bare, MatterReactorConstructionUnit, 3_000, ReactorBBuffer, ReactorB),
            Is.EqualTo("'Matter Reactor Beta' needs 1 more Matter Reactor Construction Unit and cannot be sent 3."),
            "a preparing slot, sent as an assembly target");

        var ready = Shipped.StockedEngine();
        var hold = ready.State.Vessel.Storages.Single(s => s.Id == ResourceStorage);
        hold.Stock.Add(new StoredItem(MatterReactorConstructionUnit, 2_000));
        Assert.That(RefusedUnits(ready, MatterReactorConstructionUnit, 2_000, ReactorBBuffer),
            Is.EqualTo("'Matter Reactor Beta' needs 1 more Matter Reactor Construction Unit and cannot be sent 2."),
            "a ready slot not built yet");
    }

    [Test]
    public void ASecondOrderForTheSameSlot_IsRefused_WhileTheFirstStillSendsItsUnit()
    {
        var engine = Unfinished(new ItemAmount(MatterReactorConstructionUnit, 2_000));
        Accept(engine, new PrepareSpace(ReactorB));
        var first = Send(engine, MatterReactorConstructionUnit, 1_000, ReactorBBuffer, ReactorB);

        Assert.That(RefusedUnits(engine, MatterReactorConstructionUnit, 1_000, ReactorBBuffer, ReactorB),
            Is.EqualTo("'Matter Reactor Beta' needs no more Matter Reactor Construction Unit and cannot be sent 1."));

        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => first.State == OrderState.Complete, 100, "the first unit arrives");
        Assert.That(RefusedUnits(engine, MatterReactorConstructionUnit, 1_000, ReactorBBuffer, ReactorB),
            Does.Contain("needs no more"), "the unit waiting in the buffer counts as well");
    }

    [Test]
    public void AnOrderAfterACancel_IsRefused_WhileTheCancelledUnitIsStillAboard()
    {
        var engine = Unfinished(new ItemAmount(MatterReactorConstructionUnit, 2_000));
        Accept(engine, new PrepareSpace(ReactorB));
        var cancelled = Send(engine, MatterReactorConstructionUnit, 1_000, ReactorBBuffer, ReactorB);
        var ledger = new MaterialLedger(engine);
        ledger.Advance(1);
        Assert.That(Line(engine, ReactorBFeed).CargoQuantity, Is.EqualTo(1_000), "fixture: the unit is aboard");

        Accept(engine, new CancelOrder(cancelled.Id));

        Assert.That(RefusedUnits(engine, MatterReactorConstructionUnit, 1_000, ReactorBBuffer, ReactorB),
            Does.Contain("needs no more"), "the unit a cancel left aboard is still on its way");
        ledger.AdvanceUntil(() => engine.Available(ReactorBBuffer, MatterReactorConstructionUnit) == 1_000, 50,
            "the cargo arrives");
        Assert.That(InHold(engine, MatterReactorConstructionUnit), Is.EqualTo(1_000), "the second unit stays home");
    }

    [Test]
    public void AnOrderAfterACancel_IsAccepted_WhenNothingWasLoaded()
    {
        var engine = Unfinished(new ItemAmount(MatterReactorConstructionUnit, 1_000));
        Accept(engine, new PrepareSpace(ReactorB));
        var cancelled = Send(engine, MatterReactorConstructionUnit, 1_000, ReactorBBuffer, ReactorB);
        Accept(engine, new CancelOrder(cancelled.Id));

        var again = Send(engine, MatterReactorConstructionUnit, 1_000, ReactorBBuffer, ReactorB);

        new MaterialLedger(engine).AdvanceUntil(() => again.State == OrderState.Complete, 100, "the one unit arrives");
        Assert.That(engine.Available(ReactorBBuffer, MatterReactorConstructionUnit), Is.EqualTo(1_000));
    }

    [Test]
    public void TheWrongKindOfUnit_IsRefused()
    {
        var engine = Unfinished(new ItemAmount(FactoryConstructionUnit, 1_000));
        Accept(engine, new PrepareSpace(ReactorB));

        Assert.That(RefusedUnits(engine, FactoryConstructionUnit, 1_000, ReactorBBuffer, ReactorB),
            Is.EqualTo("'Matter Reactor Beta' is built from a Matter Reactor Construction Unit and cannot be sent a Factory Construction Unit."));
    }

    [Test]
    public void OneUnit_IsAccepted_AndTheSlotFinishes()
    {
        var engine = Unfinished(new ItemAmount(MatterReactorConstructionUnit, 1_000), new ItemAmount(Bulkhead, 6_000));
        Accept(engine, new PrepareSpace(ReactorB));
        var unit = Send(engine, MatterReactorConstructionUnit, 1_000, ReactorBBuffer, ReactorB);
        var bulkheads = Send(engine, Bulkhead, 6_000, ReactorBBuffer, ReactorB);

        new MaterialLedger(engine).AdvanceUntil(() => Room(engine, ReactorB).Built, 500, "the slot is built");

        Assert.That((unit.State, bulkheads.State), Is.EqualTo((OrderState.Complete, OrderState.Complete)));
        Assert.That(engine.Available(ReactorBBuffer, MatterReactorConstructionUnit), Is.Zero);
    }

    [Test]
    public void CancelledWithBulkheadsOnTheLine_TheyArriveAndCount()
    {
        var engine = Unfinished(new ItemAmount(Bulkhead, 6_000));
        Accept(engine, new PrepareSpace(ReactorB));
        var cancelled = Send(engine, Bulkhead, 4_000, ReactorBBuffer, ReactorB);
        var ledger = new MaterialLedger(engine);
        ledger.Advance(1);
        Assert.That(Line(engine, ReactorBFeed).CargoQuantity, Is.EqualTo(4_000), "fixture: the four are aboard");

        Accept(engine, new CancelOrder(cancelled.Id));

        Assert.That(cancelled.State, Is.EqualTo(OrderState.Cancelled));
        Assert.That(engine.Owed(ReactorB), Is.EqualTo(2_000), "the bulkheads aboard still count toward the slot");
        Assert.That(Refused(engine, new PlaceOrder(engine.PlanOrder(new OrderRequest(new ItemAmount(Bulkhead, 3_000), ReactorBBuffer, ReactorB)))),
            Does.Contain("is owed"));

        ledger.AdvanceUntil(() => Space(engine, ReactorB).Fitted == 4_000, 50, "the cargo arrives and is fitted");
        var remainder = Send(engine, Bulkhead, 2_000, ReactorBBuffer, ReactorB);
        ledger.AdvanceUntil(() => remainder.State == OrderState.Complete, 50, "the remainder completes the price");

        Assert.That((Space(engine, ReactorB).State, Space(engine, ReactorB).Fitted), Is.EqualTo((SpaceState.Ready, 6_000L)));
        Assert.That(engine.Available(ReactorBBuffer, Bulkhead), Is.Zero);
        Assert.That(InHold(engine, Bulkhead), Is.Zero);
    }

    [Test]
    public void Deliveries_SurviveASaveEveryTick_ByteForByte()
    {
        SimulationEngine Start()
        {
            var engine = Unfinished(new ItemAmount(Bulkhead, 6_000), new ItemAmount(MatterReactorConstructionUnit, 1_000));
            Accept(engine, new PrepareSpace(ReactorB));
            Send(engine, MatterReactorConstructionUnit, 1_000, ReactorBBuffer, ReactorB);
            Send(engine, Bulkhead, 6_000, ReactorBBuffer, ReactorB);
            return engine;
        }

        var catalog = Shipped.Catalog;
        var reference = Start();
        reference.Advance(30);
        var saved = Start();
        for (var tick = 0; tick < 30; tick++)
        {
            var result = Core.State.Save.WorldSave.Read(Core.State.Save.WorldSave.Write(catalog, saved.State), catalog, Shipped.Scenarios);
            Assert.That(result.Succeeded, Is.True, $"tick {tick}: " + string.Join("\n", result.Errors));
            saved = new SimulationEngine(catalog, result.State!);
            saved.Advance(1);
        }

        Assert.That(Room(reference, ReactorB).Built, Is.True, "fixture: the slot is built within the run");
        Assert.That(Core.State.Save.WorldSave.Write(catalog, saved.State), Is.EqualTo(Core.State.Save.WorldSave.Write(catalog, reference.State)));
    }

    [Test]
    public void ABotsPlace_IsKeptForBotsAwayAndBotsStillToBeMade()
    {
        // A six-place hangar: three bots, two of them launched, so one inside and two away.
        var state = Shipped.State();
        state.Vessel.Facilities.Single(f => f.Id == DockA).Built = true;
        Roster.Put(state, Shipped.Catalog, Hangar, Hauler, 3);
        var engine = new SimulationEngine(Shipped.Catalog, state);
        Accept(engine, Launches.Of(engine, DockA, ShallowRift, 2));
        var stale = PlanFor(engine, Design("mining", Hauler));
        Assert.That(stale.Refusal, Is.Null, "fixture: three places are left");

        foreach (var _ in Enumerable.Range(0, 3))
        {
            Order(engine, Design("mining", Hauler));
        }

        Assert.That(PlanFor(engine, Design("mining", Hauler)).Refusal,
            Is.EqualTo(OrderPlanner.NoHangarPlace), "one inside, two away and three on order fill six places");
        Assert.That(Refused(engine, new PlaceOrder(stale)), Is.EqualTo(OrderPlanner.NoHangarPlace),
            "a plan made before the places went is refused at placing");
    }

    [Test]
    public void AHeldOrder_DeliversNothing()
    {
        var engine = Unfinished(new ItemAmount(Bulkhead, 10_000), new ItemAmount(MatterReactorConstructionUnit, 1_000));
        Accept(engine, new PrepareSpace(ReactorB));
        var order = Send(engine, Bulkhead, 6_000, ReactorBBuffer, ReactorB);
        Accept(engine, new HoldOrder(order.Id));
        var ledger = new MaterialLedger(engine);

        ledger.Advance(20);

        Assert.That(Hauls(engine, HaulPurpose.Delivery), Is.Empty);
        Assert.That((order.Delivered, Space(engine, ReactorB).Fitted, InHold(engine, Bulkhead)), Is.EqualTo((0L, 0L, 10_000L)));

        // Released below the slot's construction unit: both deliveries leave on the tick, and the
        // supply line loads one haul a tick, so the bulkheads wait behind the unit, set aside and unloaded.
        var unit = Send(engine, MatterReactorConstructionUnit, 1_000, ReactorBBuffer, ReactorB);
        Accept(engine, new RankOrder(unit.Id, 0));
        Accept(engine, new ReleaseOrder(order.Id));
        ledger.Advance(1);
        var waiting = Hauls(engine, HaulPurpose.Delivery).Single(d => d.ForOrder == order.Id);
        Assert.That((waiting.Transfer.Quantity, waiting.LoadedQuantity), Is.EqualTo(((long?)6_000, 0L)),
            "fixture: the bulkheads' delivery has loaded nothing");

        Accept(engine, new HoldOrder(order.Id));

        Assert.That(Hauls(engine, HaulPurpose.Delivery).Where(d => d.ForOrder == order.Id), Is.Empty,
            "a delivery that loaded nothing is cut to nothing and forgotten");
        Assert.That(engine.PlanOrder(new OrderRequest(new ItemAmount(Bulkhead, 10_000))).Takes.Single(t => t.Item == Bulkhead).InStorage,
            Is.EqualTo(10_000), "what it had set aside is free again");
        ledger.Advance(20);
        Assert.That((order.Delivered, Space(engine, ReactorB).Fitted, InHold(engine, Bulkhead)), Is.EqualTo((0L, 0L, 10_000L)));

        // Released, its delivery loads whole in a tick; held then, what is aboard arrives and counts.
        Accept(engine, new ReleaseOrder(order.Id));
        ledger.Advance(1);
        Assert.That(Hauls(engine, HaulPurpose.Delivery).Single().LoadedQuantity, Is.EqualTo(6_000), "fixture: the bulkheads are aboard");
        Accept(engine, new HoldOrder(order.Id));

        ledger.AdvanceUntil(() => order.State == OrderState.Complete, 20, "the cargo aboard arrives");
        Assert.That((order.Delivered, Space(engine, ReactorB).State, InHold(engine, Bulkhead)), Is.EqualTo((6_000L, SpaceState.Ready, 4_000L)));
        Assert.That(Room(engine, ReactorB).Built, Is.True, "the unit waiting in the slot is commissioned");
    }

    [Test]
    public void Unloading_WaitsWhileStorageIsFull_AndResumes()
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.ReadyHull.WithHoldStock(new[] { new ItemAmount(MatterMix, 200_000_000) }));
        state.Vessel.Facilities.Single(f => f.Id == DockA).Built = true;
        state.Vessel.Storages.Single(s => s.Id == DockAHold).Stock.Add(new StoredItem(MatterMix, 5_000_000));
        var engine = new SimulationEngine(Shipped.Catalog, state);
        Assert.That(engine.Room(ResourceStorage, MatterMix), Is.Zero, "fixture: storage is full");
        Assert.That(Refused(engine, new UnloadPad(DockB)), Is.EqualTo("'Launch Pad 2' is not built yet."));
        var ledger = new MaterialLedger(engine);

        Accept(engine, new UnloadPad(DockA));
        Assert.That(Refused(engine, new UnloadPad(DockA)), Is.EqualTo("'Launch Pad 1' is being unloaded already."));
        ledger.Advance(10);

        var unload = Hauls(engine, HaulPurpose.Unload).Single();
        Assert.That((unload.Transfer.From, unload.Transfer.To, unload.Transfer.Quantity),
            Is.EqualTo((DockAHold, ResourceStorage, (long?)5_000_000)));
        Assert.That(unload.LoadedQuantity, Is.Zero, "nothing loads while storage is full");
        Assert.That(unload.LastReason, Is.EqualTo(PostponeReason.DestinationFull));
        Assert.That(engine.Available(DockAHold, MatterMix), Is.EqualTo(5_000_000));

        Accept(engine, new EjectStock(MatterMix, 20_000_000));
        ledger.Rebase();
        ledger.AdvanceUntil(() => Hauls(engine, HaulPurpose.Unload).Count == 0, 50, "the unloading resumes and finishes");

        Assert.That(engine.Available(DockAHold, MatterMix), Is.Zero);
        Assert.That(Refused(engine, new UnloadPad(DockA)), Is.EqualTo("'Launch Pad 1' has nothing in its hold to unload."));
    }

    /// <summary>Launch Pad 1 built with this cargo in its hold.</summary>
    private static SimulationEngine PadHolding(params ItemAmount[] cargo)
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.ReadyHull.WithHoldStock(Array.Empty<ItemAmount>()));
        state.Vessel.Facilities.Single(f => f.Id == DockA).Built = true;
        var hold = state.Vessel.Storages.Single(s => s.Id == DockAHold).Stock;
        foreach (var amount in cargo)
        {
            hold.Add(new StoredItem(amount.Item, amount.Quantity));
        }

        return new SimulationEngine(Shipped.Catalog, state);
    }

    [Test]
    public void Unloading_SendsEveryItemInThePadsHold_OneHaulAnItem()
    {
        var engine = PadHolding(new ItemAmount(MatterMix, 2_000_000), new ItemAmount(BasicMetals, 300_000));
        var ledger = new MaterialLedger(engine);

        Accept(engine, new UnloadPad(DockA));

        Assert.That(Hauls(engine, HaulPurpose.Unload).Select(h => (h.Transfer.Item, h.Transfer.From, h.Transfer.To, h.Transfer.Quantity)),
            Is.EqualTo(new[]
            {
                (MatterMix, DockAHold, ResourceStorage, (long?)2_000_000),
                (BasicMetals, DockAHold, ResourceStorage, (long?)300_000),
            }));
        ledger.AdvanceUntil(() => Hauls(engine, HaulPurpose.Unload).Count == 0, 500, "both hauls land");
        Assert.That((InHold(engine, MatterMix), InHold(engine, BasicMetals)), Is.EqualTo((2_000_000L, 300_000L)));
        Assert.That(engine.Available(DockAHold, MatterMix) + engine.Available(DockAHold, BasicMetals), Is.Zero);
    }

    [Test]
    public void Unloading_IsRefused_WhenThePadHasNoBuiltLineHome_AndChangesNothing()
    {
        var engine = PadHolding(new ItemAmount(MatterMix, 2_000_000));
        Line(engine, DockAReturn).Built = false;
        var written = WorldSave.Write(engine.Catalog, engine.State);

        Assert.That(Refused(engine, new UnloadPad(DockA)), Is.EqualTo("'Launch Pad 1' has no built line home to storage."));
        Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(written));
    }

    /// <summary>
    /// The pads' programs run after the rooms have been asked, so a reactor was told for one tick that only mining
    /// brings the rock its own pad had just begun to unload (issue #117).
    /// </summary>
    [Test]
    public void AReactor_ReadsOnTheWay_TheTickAPadsProgramStartsToUnload()
    {
        var engine = PadHolding();
        Run(engine, DockA, "Unload", new ProgramRule("Unload", new RuleStep[] { new UnloadThis() }));
        Order(engine, BasicMetals, 100_000, SeparateBasic, ReactorA);
        engine.Advance(1);
        Assert.That(WaitLine(engine, ReactorA), Does.EndWith("MINING ONLY"), "fixture: no rock aboard");
        engine.State.Vessel.Storages.Single(s => s.Id == DockAHold).Stock.Add(new StoredItem(MatterMix, 8_000_000));

        engine.Advance(1);

        Assert.That(Hauls(engine, HaulPurpose.Unload), Has.Count.EqualTo(1), "fixture: the program unloads it this tick");
        Assert.That(WaitLine(engine, ReactorA), Does.EndWith("ON THE WAY"));
    }

    /// <summary>
    /// A pad's cargo is on its way once its program will unload it at the next tick, and not merely for being there. Read
    /// off the unloading alone, a program set while paused left the reactor saying MINING ONLY until time ran.
    /// </summary>
    [Test]
    public void AReactor_ReadsOnTheWay_AsSoonAsAPausedPadIsGivenAProgramThatUnloads()
    {
        var engine = PadHolding(new ItemAmount(MatterMix, 8_000_000));
        Order(engine, BasicMetals, 100_000, SeparateBasic, ReactorA);
        Run(engine, DockA, "When full", new ProgramRule("Unload", new RuleStep[]
        {
            new Branch(new StorageFillIs(Comparison.GreaterThan, 80), new RuleStep[] { new UnloadThis() }, null),
        }));
        engine.Advance(1);
        Assert.That(WaitLine(engine, ReactorA), Does.EndWith("MINING ONLY"), "the program does not unload it");

        Run(engine, DockA, "Unload", new ProgramRule("Unload", new RuleStep[] { new UnloadThis() }));

        Assert.That(Hauls(engine, HaulPurpose.Unload), Is.Empty, "fixture: nothing is unloading while paused");
        Assert.That(WaitLine(engine, ReactorA), Does.EndWith("ON THE WAY"));

        engine.Advance(1);

        Assert.That(WaitLine(engine, ReactorA), Does.EndWith("ON THE WAY"), "the tick reads it alike");
    }

    /// <summary>
    /// A bot order goes to the hangar whatever destination it names: the main storage takes no bot, and
    /// the order is not refused for naming it but sends the bot where every bot goes.
    /// </summary>
    [Test]
    public void ABotOrderNamingTheMainStorage_StillGoesToTheHangar()
    {
        var engine = Shipped.Engine();
        var plan = engine.PlanOrder(BotOrder.New(engine.Snapshot, Design("mining", Hauler)) with { Destination = ResourceStorage });
        Assert.That(plan.Refusal, Is.Null, "fixture");
        Accept(engine, new PlaceOrder(plan));
        var order = engine.State.Orders.Ranked.Single();

        RunUntilComplete(engine, order.Id, 5_000);

        Assert.That((engine.Available(Hangar, Hauler), InHold(engine, Hauler), order.Delivered), Is.EqualTo((1_000L, 0L, 1_000L)));
    }

    [Test]
    public void ALaunch_IsRefused_WhenThePadsHoldCannotTakeTheReturn()
    {
        // The pad's hold takes 10,000 kg of Matter Mix and the Rift sends back 8,000 kg.
        SimulationEngine Pad(long mixInHold)
        {
            var state = Shipped.State();
            state.Vessel.Facilities.Single(f => f.Id == DockA).Built = true;
            Roster.Put(state, Shipped.Catalog, Hangar, Hauler, 1);
            state.Vessel.Storages.Single(s => s.Id == DockAHold).Stock.Add(new StoredItem(MatterMix, mixInHold));
            var engine = new SimulationEngine(Shipped.Catalog, state);
            Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorA);
            return engine;
        }

        var full = Pad(2_000_001);
        Assert.That(Refused(full, Launches.Of(full, DockA, ShallowRift)),
            Is.EqualTo("'Launch Pad 1' has no room in its hold for what Shallow Rift sends back."));
        var fits = Pad(2_000_000);
        Accept(fits, Launches.Of(fits, DockA, ShallowRift));
        Assert.That(fits.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Preparing));
    }
}
