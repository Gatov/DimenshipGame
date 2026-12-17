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
