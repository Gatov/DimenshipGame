using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// The order that unloads a pad, on the shipped vessel. The unload is run through <c>Execute</c>
/// as well as inspected, because an order the kernel refuses is no order. There is nothing to load
/// any more: a launch crews from the hangar (launch holoscreen spec Decision 12).
/// </summary>
public class PadCargoTests
{
    private static SimulationEngine PadAfterARiftTrip()
    {
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, DefaultVessel.DockA);
        ShippedPads.AssembleBot(engine, DefaultVessel.ExtractionBot);
        engine.Execute(new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.ShallowRift));
        engine.Advance(SimulationEngine.LaunchPreparationTicks + 2 * 60 + 360);
        return engine;
    }

    [Test]
    public void Unload_SendsEverythingFreeInThePadsHold_KeepingNothingBack()
    {
        var engine = PadAfterARiftTrip();
        engine.State.Vessel.Storages.Single(s => s.Id == DefaultVessel.DockAHold)
            .Stock.Add(new StoredItem(DefaultVessel.BasicMetals, 5_000));
        engine.Advance(1);
        var before = engine.Available(DefaultVessel.ResourceStorage, DefaultVessel.MatterMix);

        var tasks = PadCargo.Unload(engine.Snapshot, Shipped.DefaultVessel, DefaultVessel.DockAHold);

        Assert.That(tasks.Select(t => t.Executor), Has.All.EqualTo(DefaultVessel.DockAReturn));
        Assert.That(tasks.Select(t => t.Script.Conditions), Has.All.Empty);
        Assert.That(
            tasks.Select(t => t.Script.Action),
            Is.EquivalentTo(new[]
            {
                new Transfer(DefaultVessel.MatterMix, 8_000_000, DefaultVessel.DockAHold, DefaultVessel.ResourceStorage),
                new Transfer(DefaultVessel.BasicMetals, 5_000, DefaultVessel.DockAHold, DefaultVessel.ResourceStorage),
            }),
            "all of it, whatever it is: a pad's hold never holds a bot, so there is nothing to keep");

        foreach (var task in tasks)
        {
            var result = engine.Execute(task);
            Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        }

        engine.Advance(300); // 8,005 kg down a line of 500 kg a tick, and the belt's length

        Assert.That(engine.Available(DefaultVessel.ResourceStorage, DefaultVessel.MatterMix), Is.EqualTo(before + 8_000_000));
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.Zero);
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.BasicMetals), Is.Zero);
    }

    [Test]
    public void Unload_AfterAnAcceptedUnload_QueuesNothingMore()
    {
        var engine = PadAfterARiftTrip();
        foreach (var task in PadCargo.Unload(engine.Snapshot, Shipped.DefaultVessel, DefaultVessel.DockAHold))
        {
            Assert.That(engine.Execute(task), Is.InstanceOf<CommandAccepted>());
        }

        engine.Advance(1);

        Assert.That(engine.Free(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.GreaterThan(0), "the belt has not loaded it all");
        Assert.That(
            PadCargo.Unload(engine.Snapshot, Shipped.DefaultVessel, DefaultVessel.DockAHold),
            Is.Empty,
            "a second press must not queue a second transfer of the same cargo");
    }

    [Test]
    public void UnloadCommand_IsOffered_ForCargoInThePadsHold_AndNotWhileAnUnloadIsUnderWay()
    {
        // The room programs' UNLOAD (Decision 7): one press, and the kernel refuses a second while
        // the first is still loading, so the projection does not offer it then.
        var engine = PadAfterARiftTrip();

        var command = PadCargo.UnloadCommand(engine.Snapshot, DefaultVessel.DockA);

        Assert.That(command, Is.EqualTo(new UnloadPad(DefaultVessel.DockA)));
        Assert.That(engine.Execute(command!), Is.InstanceOf<CommandAccepted>());
        engine.Advance(1);
        Assert.That(engine.Free(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.GreaterThan(0), "fixture: the belt has not loaded it all");
        Assert.That(PadCargo.UnloadCommand(engine.Snapshot, DefaultVessel.DockA), Is.Null, "while the unload is under way");

        engine.Advance(300);
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.Zero, "fixture: unloaded");
        Assert.That(PadCargo.UnloadCommand(engine.Snapshot, DefaultVessel.DockA), Is.Null, "with nothing left to unload");
    }

    [Test]
    public void UnloadCommand_IsNotOffered_ForAPadNotBuilt()
    {
        Assert.That(PadCargo.UnloadCommand(Shipped.Engine().Snapshot, DefaultVessel.DockA), Is.Null);
    }

    [Test]
    public void Unload_WithNothingToMove_QueuesNothing()
    {
        var engine = Shipped.Engine();

        Assert.That(PadCargo.Unload(engine.Snapshot, Shipped.DefaultVessel, DefaultVessel.DockAHold), Is.Empty);
    }

    [Test]
    public void Unload_WithNoBuiltRouteHome_QueuesNothing()
    {
        var engine = PadAfterARiftTrip();
        var noRoutes = Shipped.DefaultVessel with
        {
            Routes = Shipped.DefaultVessel.Routes.Where(r => r.Id != DefaultVessel.DockAReturn).ToList(),
        };

        Assert.That(PadCargo.Unload(engine.Snapshot, noRoutes, DefaultVessel.DockAHold), Is.Empty);
    }
}
