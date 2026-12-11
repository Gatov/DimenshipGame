using Dimenship.Core.Presentation;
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

        Assert.That(engine.Execute(new OrderGoal(order.Goal, order.Destination)), Is.InstanceOf<CommandAccepted>());
        return AdvanceUntil(engine, () => pad.Built);
    }

    /// <summary>Orders one bot into the pad's hold and advances until it is free there.</summary>
    public static long BringBot(SimulationEngine engine, StorageId padHold, ItemId bot)
    {
        Assert.That(engine.Execute(new OrderGoal(new ItemAmount(bot, 1_000), padHold)), Is.InstanceOf<CommandAccepted>());
        return AdvanceUntil(engine, () => engine.Free(padHold, bot) == 1_000);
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
