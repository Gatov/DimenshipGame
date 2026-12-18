using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The room programs' composer (Task 10), driven as the view will drive it: one control, then a
/// refresh against the latest snapshot. Before approval the player changes only the quantity and a
/// job's room; the plan is made again on every refresh, and approving never edits an order already placed.
/// </summary>
public class OrderComposerModelTests
{
    private static readonly ItemId BasicMetals = new("basic_metals");
    private static readonly ItemId Component = new("component");
    private static readonly ItemId Scrap = new("scrap");
    private static readonly ExecutorId ReactorA = new("reactor_a");
    private static readonly ExecutorId ReactorB = new("reactor_b");
    private static readonly SchematicId RecycleScrap = new("recycle_scrap");
    private static readonly SchematicId SeparateBasic = new("separate_basic");
    private static readonly SchematicId SynthesizeBasic = new("synthesize_basic");

    /// <summary>Asks for an item, from the first source offered unless the test names its recipe.</summary>
    private static void Produce(OrderComposerModel model, ItemId item, long units, SchematicId? recipe = null)
    {
        model.SetMode(build: false);
        var index = model.ProduceTargets.ToList().FindIndex(t => t.Item == item && (recipe is null || t.Recipe == recipe));
        Assert.That(index, Is.GreaterThanOrEqualTo(0), $"fixture: {item} is offered");
        model.SelectProduceTarget(index);
        model.SetQuantity(units);
    }

    [Test]
    public void TheComposer_KeepsThePlayersRoomPicks_WhenStorageChanges()
    {
        var vessel = new Vessel();
        vessel.Commission(ReactorB);
        var model = vessel.OrderComposer();
        Produce(model, BasicMetals, 8_000);
        model.Refresh(vessel.Engine.Snapshot);
        var job = model.Plan!.Jobs.First(j => j.Room == ReactorA || j.Room == ReactorB);
        var other = job.Room == ReactorA ? ReactorB : ReactorA;

        model.SetRoom(job.Schematic, other);
        model.Refresh(vessel.Engine.Snapshot);
        Assert.That(model.Plan!.Jobs.Single(j => j.Schematic == job.Schematic).Room, Is.EqualTo(other), "the pick is planned");

        Assert.That(vessel.Engine.Execute(new EjectStock(BasicMetals, 1_000_000)), Is.InstanceOf<CommandAccepted>());
        for (var tick = 0; tick < 30; tick++)
        {
            vessel.Engine.Advance(1);
            model.Refresh(vessel.Engine.Snapshot);
        }

        Assert.That(model.Plan!.Jobs.Single(j => j.Schematic == job.Schematic).Room, Is.EqualTo(other),
            "storage changed and the plan was made again, around the player's pick");

        model.SetQuantity(9_000);
        model.Refresh(vessel.Engine.Snapshot);
        Assert.That(model.Plan!.Jobs.Single(j => j.Schematic == job.Schematic).Room, Is.EqualTo(other), "and a new quantity keeps it");
    }

    /// <summary>
    /// An order for goods plans factory work and names its raw materials; only an order for a reactor's own
    /// goods has a job in one, and then the player picks which (reactor program spec, Decisions 1 and 5).
    /// </summary>
    [Test]
    public void AReactorJobsRoom_IsPickedOnlyForAStockOrder()
    {
        var vessel = new Vessel();
        vessel.Commission(ReactorB);
        var model = vessel.OrderComposer();

        Produce(model, new ItemId("bulkhead"), 20);
        model.Refresh(vessel.Engine.Snapshot);
        Assert.That(model.Plan!.Jobs.Select(j => j.Room), Has.None.EqualTo(ReactorA).And.None.EqualTo(ReactorB));
        Assert.That(model.Plan.Raws.Select(r => r.Item), Does.Contain(BasicMetals));

        Produce(model, BasicMetals, 500);
        model.Refresh(vessel.Engine.Snapshot);
        var job = model.Plan!.Jobs.Single();
        var other = job.Room == ReactorA ? ReactorB : ReactorA;
        model.SetRoom(job.Schematic, other);
        model.Refresh(vessel.Engine.Snapshot);
        Assert.That(model.Plan!.Jobs.Single().Room, Is.EqualTo(other));
    }

    /// <summary>
    /// An order for stock is a manual instruction, so the player names its source and planning never picks
    /// one that the order would then be stuck with (reactor program spec, Decision 5). A good with one source
    /// keeps its plain name, because there is nothing to choose.
    /// </summary>
    [Test]
    public void TheComposer_OffersEverySourceOfAReactorsGood_TogetherAndByName()
    {
        var targets = new Vessel().OrderComposer().ProduceTargets.ToList();

        var metals = targets.Where(t => t.Item == BasicMetals).ToList();
        Assert.That(metals.Select(t => (t.Label, t.Recipe)), Is.EqualTo(new (string, SchematicId?)[]
        {
            ("basic_metals from matter_mix", SeparateBasic),
            ("basic_metals from hydrogen", SynthesizeBasic),
            ("basic_metals from scrap", RecycleScrap),
        }), "the shell's item words, joined, and no entry that leaves the source to planning");
        Assert.That(targets.IndexOf(metals[2]) - targets.IndexOf(metals[0]), Is.EqualTo(2), "listed side by side");

        var technical = targets.Single(t => t.Item == new ItemId("technical_materials"));
        Assert.That((technical.Label, technical.Recipe), Is.EqualTo(("technical_materials", (SchematicId?)null)));
        Assert.That(targets.Count(t => t.Item == Component), Is.EqualTo(1), "a factory's good is offered once");
    }

    [Test]
    public void AStockOrder_IsMadeFromTheSourceThePlayerChose_WhateverStorageHolds()
    {
        var vessel = new Vessel();
        var model = vessel.OrderComposer();
        long Stored(string item) => vessel.Engine.Available(vessel.Engine.Snapshot.Hold!.Value, new ItemId(item));
        var rock = Stored("matter_mix");
        Assert.That(rock, Is.GreaterThanOrEqualTo(250_000), "fixture: the program would choose Matter Mix");

        Produce(model, BasicMetals, 20, SynthesizeBasic);
        model.Refresh(vessel.Engine.Snapshot);
        Assert.That(model.Plan!.Jobs.Single().Schematic, Is.EqualTo(SynthesizeBasic));
        Assert.That(model.Approve(), Is.InstanceOf<CommandAccepted>());
        var metals = Stored("basic_metals");

        for (var tick = 0; tick < 3_000 && vessel.Engine.Snapshot.Orders.Single().State == OrderState.Active; tick++)
        {
            vessel.Tick();
        }

        Assert.That(vessel.Engine.Snapshot.Orders.Single().State, Is.EqualTo(OrderState.Complete));
        Assert.That(Stored("basic_metals"), Is.EqualTo(metals + 20_000));
        Assert.That(Stored("matter_mix"), Is.EqualTo(rock), "no rock was spent on it");
    }

    [Test]
    public void RecyclingScrap_IsPlannedWithNoScrapAboard_AndSaysSo()
    {
        var vessel = new Vessel();
        var model = vessel.OrderComposer();
        Produce(model, BasicMetals, 72, RecycleScrap);
        model.Refresh(vessel.Engine.Snapshot);

        Assert.That(model.Plan!.Request.Recipe, Is.EqualTo(RecycleScrap));
        Assert.That(model.Plan.Jobs.Single().Schematic, Is.EqualTo(RecycleScrap),
            "the recipe runs whatever storage holds of Basic Metals");
        Assert.That(model.Plan.Shortages.Select(s => s.Item), Is.EqualTo(new[] { Scrap }), "and the vessel has no Scrap yet");
    }

    [Test]
    public void Approve_PlacesTheOrderOnce_AndASecondPressSendsNothing()
    {
        var vessel = new Vessel();
        var model = vessel.OrderComposer();
        Produce(model, Component, 2);
        model.Refresh(vessel.Engine.Snapshot);

        var result = model.Approve();
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        vessel.Engine.Advance(1);
        model.Refresh(vessel.Engine.Snapshot);

        Assert.That(model.ApproveLocked, Is.True);
        Assert.That(model.Approve(), Is.Null, "a refresh after approval makes a fresh plan, and the lock keeps it unplaced");
        Assert.That(vessel.Engine.Snapshot.Orders, Has.Count.EqualTo(1));

        model.SetQuantity(3);
        Assert.That(model.ApproveLocked, Is.False, "a real change of what is asked unlocks");
    }

    [Test]
    public void ARefusedPlan_IsNotSent_AndTheKernelsRefusalIsShown()
    {
        // Seven extraction bots: the hangar has six places, and the planner refuses the seventh.
        var vessel = new Vessel();
        var model = vessel.OrderComposer();
        Produce(model, new ItemId("extraction_bot"), 7);
        model.Refresh(vessel.Engine.Snapshot);

        Assert.That(model.Plan!.Refusal, Is.Not.Null, "fixture");
        Assert.That(model.Approve(), Is.Null);
        Assert.That(vessel.Engine.Snapshot.Orders, Is.Empty);
    }

    [Test]
    public void BuildMode_OrdersOneUnit_IntoTheSlot_AsItsAssemblyTarget()
    {
        var vessel = new Vessel();
        var model = vessel.OrderComposer();
        Assert.That(model.OpenBuild(new ExecutorId("dock_a")), Is.True);
        model.Refresh(vessel.Engine.Snapshot);

        Assert.That(model.Plan!.Request.AssemblyTarget, Is.EqualTo(new ExecutorId("dock_a")));
        Assert.That(model.Plan.Request.Goal.Quantity, Is.EqualTo(1_000));
        Assert.That(model.Approve(), Is.InstanceOf<CommandAccepted>());
    }

    [Test]
    public void ParkAndRestore_KeepsWhatIsAsked_AndThePicks_AcrossAViewChange()
    {
        // The zone frees Operations on every view change (UX-01): a composer that came back empty
        // lost the order the player was writing for a glance at the vessel.
        var vessel = new Vessel();
        vessel.Commission(ReactorB);
        var model = vessel.OrderComposer();
        Produce(model, BasicMetals, 8_000);
        model.Refresh(vessel.Engine.Snapshot);
        var job = model.Plan!.Jobs.First();
        var other = job.Room == ReactorA ? ReactorB : ReactorA;
        model.SetRoom(job.Schematic, other);

        var kept = model.ToState();
        var remounted = vessel.OrderComposer();
        remounted.FromState(kept);
        remounted.Refresh(vessel.Engine.Snapshot);

        Assert.That(remounted.BuildMode, Is.False);
        Assert.That(remounted.Request, Is.EqualTo(model.Request).Using<OrderRequest>((a, b) =>
            a.Goal == b.Goal && a.Recipe == b.Recipe && a.Destination == b.Destination
            && a.Rooms!.SequenceEqual(b.Rooms!)));
        Assert.That(remounted.Plan!.Jobs.Single(j => j.Schematic == job.Schematic).Room, Is.EqualTo(other));
        Assert.That(remounted.QuantityUnits, Is.EqualTo(8_000));
    }

    [Test]
    public void ParkAndRestore_KeepsTheBuildSlot_AndTheApproveLock()
    {
        var vessel = new Vessel();
        var model = vessel.OrderComposer();
        model.OpenBuild(new ExecutorId("dock_b"));
        model.Refresh(vessel.Engine.Snapshot);
        Assert.That(model.Approve(), Is.InstanceOf<CommandAccepted>());

        var remounted = vessel.OrderComposer();
        remounted.FromState(model.ToState());
        remounted.Refresh(vessel.Engine.Snapshot);

        Assert.That(remounted.SelectedBuildTarget!.Value.Facility, Is.EqualTo(new ExecutorId("dock_b")));
        Assert.That(remounted.ApproveLocked, Is.True, "a remount does not offer the placed order again");
        Assert.That(remounted.Approve(), Is.Null);
        Assert.That(vessel.Engine.Snapshot.Orders, Has.Count.EqualTo(1));
    }

    [Test]
    public void Approve_PlansAgainFirst_AndPlacesNothing_WhenThePlanShownIsNoLongerWhatTheWorldAllows()
    {
        // Shown: Basic Metals covered by storage. Then storage loses them before the press. The press
        // places what the world allows now, so it shows the new plan and waits for a second press.
        var vessel = new Vessel();
        var model = vessel.OrderComposer();
        Produce(model, Component, 16);
        model.Refresh(vessel.Engine.Snapshot);
        var shown = model.Plan!;
        Assert.That(shown.Jobs.Select(j => j.Schematic.Value), Is.EqualTo(new[] { "press_components" }), "fixture");

        var metals = vessel.Engine.Snapshot.Storages.Single(s => s.Id == Vessel.Scenario.Hold).Items.Single(i => i.Id == BasicMetals);
        Assert.That(vessel.Engine.Execute(new EjectStock(BasicMetals, metals.Amount - metals.Held)), Is.InstanceOf<CommandAccepted>());

        Assert.That(model.Approve(), Is.Null, "the plan changed under the press");
        Assert.That(model.Replanned, Is.True);
        Assert.That(model.Plan!.Raws.Single(r => r.Item == BasicMetals).Source, Is.EqualTo(RawSource.Reactors),
            "the new plan is shown: the reactors have to make the metal first");
        Assert.That(vessel.Engine.Snapshot.Orders, Is.Empty);

        Assert.That(model.Approve(), Is.InstanceOf<CommandAccepted>(), "the second press places what was shown");
        Assert.That(model.Replanned, Is.False);
        Assert.That(vessel.Engine.Snapshot.Orders.Single().Jobs, Has.Count.EqualTo(model.Plan.Jobs.Count));
    }

    [Test]
    public void ARoomPicker_OffersTheBuiltRoomsOfTheJobsKind_AndNothingElse()
    {
        var vessel = new Vessel();
        var separate = Vessel.Catalog.Schematics.Get(new SchematicId("separate_basic"));
        var press = Vessel.Catalog.Schematics.Get(new SchematicId("press_components"));

        Assert.That(OrderComposerModel.RoomsFor(separate, vessel.Engine.Snapshot).Select(e => e.Id), Is.EqualTo(new[] { ReactorA }),
            "Reactor Beta is not built yet");
        vessel.Commission(ReactorB);
        vessel.Engine.Advance(1);
        Assert.That(OrderComposerModel.RoomsFor(separate, vessel.Engine.Snapshot).Select(e => e.Id), Is.EqualTo(new[] { ReactorA, ReactorB }));
        Assert.That(OrderComposerModel.RoomsFor(press, vessel.Engine.Snapshot).Select(e => e.Id), Is.EqualTo(new[] { new ExecutorId("factory_a") }));
    }

    [Test]
    public void Discard_ForgetsThePlan_AndThePicks()
    {
        var vessel = new Vessel();
        vessel.Commission(ReactorB);
        var model = vessel.OrderComposer();
        Produce(model, BasicMetals, 8_000);
        model.Refresh(vessel.Engine.Snapshot);
        var job = model.Plan!.Jobs.First();
        model.SetRoom(job.Schematic, job.Room == ReactorA ? ReactorB : ReactorA);

        model.Discard();

        Assert.That(model.Plan, Is.Null);
        Assert.That(model.Rooms, Is.Empty);
        Assert.That(model.QuantityUnits, Is.EqualTo(1));
    }

    // Four behaviours the plan composer's tests pinned (ComposerModelTests, deleted at Task 11), ported to
    // the order composer so a slot commissioning under the Build picker is still pinned (fix round 1, item 4).

    [Test]
    public void AnUnreadySlot_IsNotOfferedByBuild_UntilItsSpaceIsReady()
    {
        var vessel = new Vessel("unfinished_vessel");
        var model = new OrderComposerModel(
            ComposerTargets.Build(Vessel.Catalog, Vessel.Unfinished),
            ComposerTargets.Produce(Vessel.Catalog, Vessel.Unfinished, item => item.Value))
        {
            Planner = vessel.Engine.PlanOrder,
            Placer = plan => vessel.Engine.Execute(new PlaceOrder(plan)),
        };
        model.Refresh(vessel.Engine.Snapshot);

        Assert.That(model.VisibleBuildTargets.Select(t => t.Facility.Value), Is.EqualTo(new[] { "dock_a" }),
            "reactor_b, the factories and Pad 2 are bare hull, which nothing can be built in");

        vessel.Engine.Execute(new PrepareSpace(ReactorB));
        vessel.Tick();
        model.Refresh(vessel.Engine.Snapshot);
        Assert.That(model.VisibleBuildTargets.Select(t => t.Facility.Value), Is.EqualTo(new[] { "dock_a" }),
            "preparing is not ready");

        vessel.Engine.State.Vessel.Facilities.Single(f => f.Id == ReactorB).Space.State = SpaceState.Ready;
        vessel.Tick();
        model.Refresh(vessel.Engine.Snapshot);
        Assert.That(model.VisibleBuildTargets.Select(t => t.Facility.Value), Is.EquivalentTo(new[] { "dock_a", "reactor_b" }));
    }

    [Test]
    public void WhenTheSelectedSlotCommissions_TheSelectionFallsBackToTheFirst_AndApproveUnlocks()
    {
        var vessel = new Vessel();
        var model = vessel.OrderComposer();
        model.Refresh(vessel.Engine.Snapshot);
        var last = model.VisibleBuildTargets.Count - 1;
        var leaving = model.VisibleBuildTargets[last].Facility;
        model.SelectBuildTarget(last);
        model.Refresh(vessel.Engine.Snapshot);
        Assert.That(model.Approve(), Is.InstanceOf<CommandAccepted>());
        Assume.That(model.ApproveLocked);

        vessel.Commission(leaving);
        vessel.Tick();
        var changed = model.Refresh(vessel.Engine.Snapshot);

        Assert.That(changed, Is.True, "the view was not told to rebuild its picker");
        Assert.That(model.VisibleBuildTargets.Select(t => t.Facility), Has.No.Member(leaving));
        Assert.That(model.BuildIndex, Is.Zero);
        Assert.That(model.SelectedBuildTarget!.Value.Facility, Is.EqualTo(model.VisibleBuildTargets[0].Facility));
        Assert.That(model.ApproveLocked, Is.False, "APPROVE stayed locked for a slot the player never ordered");
        Assert.That(model.Plan!.Request.AssemblyTarget, Is.EqualTo(model.VisibleBuildTargets[0].Facility),
            "the plan was not made for the slot now selected");
    }

    [Test]
    public void WhenAnotherSlotCommissions_TheSelectionFollowsItsFacility_AndTheLockHolds()
    {
        var vessel = new Vessel();
        var model = vessel.OrderComposer();
        model.Refresh(vessel.Engine.Snapshot);
        var last = model.VisibleBuildTargets.Count - 1;
        var kept = model.VisibleBuildTargets[last].Facility;
        model.SelectBuildTarget(last);
        model.Refresh(vessel.Engine.Snapshot);
        Assert.That(model.Approve(), Is.InstanceOf<CommandAccepted>());

        vessel.Commission(model.VisibleBuildTargets[0].Facility);
        vessel.Tick();
        model.Refresh(vessel.Engine.Snapshot);

        Assert.That(model.BuildIndex, Is.EqualTo(last - 1), "the index was not moved to follow its facility");
        Assert.That(model.SelectedBuildTarget!.Value.Facility, Is.EqualTo(kept));
        Assert.That(model.ApproveLocked, Is.True);
    }

    [Test]
    public void ASlotCommissioning_DoesNotUnlockAProduceOrderJustApproved()
    {
        var vessel = new Vessel();
        var model = vessel.OrderComposer();
        model.Refresh(vessel.Engine.Snapshot);
        var first = model.VisibleBuildTargets[0].Facility;
        Produce(model, Component, 2);
        model.Refresh(vessel.Engine.Snapshot);
        Assert.That(model.Approve(), Is.InstanceOf<CommandAccepted>());
        var orders = vessel.Engine.Snapshot.Orders.Count;

        vessel.Commission(first);
        vessel.Tick();
        model.Refresh(vessel.Engine.Snapshot);

        Assert.That(model.ApproveLocked, Is.True, "a slot elsewhere reopened APPROVE on a placed order");
        Assert.That(model.Approve(), Is.Null);
        Assert.That(vessel.Engine.Snapshot.Orders.Count, Is.EqualTo(orders));
    }
}
