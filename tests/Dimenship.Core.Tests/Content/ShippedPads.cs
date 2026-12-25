using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The shipped vessel driven to the states a Launch Pad test starts from, through
/// <see cref="SimulationEngine.Execute"/> and <see cref="SimulationEngine.Advance"/> and nothing
/// else, the way the player gets there. Test support, shared by the expedition and the pad
/// projection tests so the build-a-pad, make-a-bot setup is written once.
/// </summary>
internal static class ShippedPads
{
    /// <summary>One operational hour, the bound no step of a demo beat may overrun.</summary>
    public const long Bound = Units.TicksPerHour;

    /// <summary>
    /// Orders the pad's build the way the inspector does, then advances until it is built. The
    /// tick it was built at.
    /// </summary>
    public static long Build(SimulationEngine engine, ExecutorId dock)
    {
        var pad = engine.State.Vessel.Facilities.Single(f => f.Id == dock);
        var order = ConstructionOrder.For(engine.Catalog.Facility(pad.Archetype)!, pad.Id, pad.LocalStorage)!;

        Assert.That(engine.Execute(new PlaceOrder(engine.PlanOrder(order.Request))), Is.InstanceOf<CommandAccepted>());
        return AdvanceUntil(engine, () => pad.Built);
    }

    /// <summary>
    /// Presses ASSEMBLE for one bot (<see cref="BotOrder"/>, which delivers it to the hangar)
    /// built as the demo builds one on this frame,
    /// and advances until it is free there. The tick it was.
    /// </summary>
    public static long AssembleBot(SimulationEngine engine, ItemId bot)
    {
        var order = BotOrder.New(engine.Snapshot, new BotDesign(Shipped.BasicSet(bot), null));
        Assert.That(engine.Execute(new PlaceOrder(engine.PlanOrder(order))), Is.InstanceOf<CommandAccepted>());
        return AdvanceUntil(engine, () => engine.Free(DefaultVessel.Hangar, bot) == 1_000);
    }

    public static long AdvanceUntil(SimulationEngine engine, Func<bool> done)
    {
        while (!done())
        {
            Assert.That(engine.State.Clock.Tick, Is.LessThan(Bound), "the demo's extraction loop overran an operational hour");
            engine.Advance(1);
        }

        return engine.State.Clock.Tick;
    }
}
