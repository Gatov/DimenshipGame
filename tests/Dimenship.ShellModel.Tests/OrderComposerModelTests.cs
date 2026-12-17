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

    private static void Produce(OrderComposerModel model, ItemId item, long units, SchematicId? recipe = null)
    {
        model.SetMode(build: false);
        model.SelectProduceTarget(model.ProduceTargets.ToList().FindIndex(t => t.Item == item && t.Recipe == recipe));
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

    [Test]
    public void TheComposer_OffersScrapRecyclingAsARecipe()
    {
        var vessel = new Vessel();
        var model = vessel.OrderComposer();

        var recycle = model.ProduceTargets.Single(t => t.Recipe == RecycleScrap);
        Assert.That(recycle.Item, Is.EqualTo(BasicMetals));
        Assert.That(recycle.Label, Is.EqualTo("basic_metals from scrap"), "the shell's item words, joined");
        Assert.That(model.ProduceTargets.Count(t => t.Item == BasicMetals && t.Recipe is null), Is.EqualTo(1),
            "Basic Metals by planning's own choice is still offered once");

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
        Assert.That(model.Plan!.Jobs, Has.Count.GreaterThan(1), "the new plan is shown: the metal is made first");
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
}
