using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Simulation;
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
        engine.Execute(Launches.Of(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift));
        engine.Advance(SimulationEngine.LaunchPreparationTicks + 2 * 60 + 360);
        return engine;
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
}
