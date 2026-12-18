using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// What a factory's two programs are for, in numbers (room programs spec, "What it should feel like"): the
/// player trades a room held longer for time not spent waiting. The spec's own figures, half the time
/// working on Basic and 60% of Basic's time on Full Load, were a reactor's, and a reactor runs neither
/// program any more (reactor program spec, Decision 8).
/// </summary>
public class RoomTimingTests
{
    private const long Parts = 320_000;

    [Test]
    public void FullLoad_FinishesSoonerThanBasic_ByWaitingLess()
    {
        var (basic, basicWorking) = Press(Basic);
        var (fullLoad, working) = Press(FullLoad);

        TestContext.Out.WriteLine($"Full Load {fullLoad} ticks ({working} working), Basic {basic} ({basicWorking} working)");
        Assert.That(working, Is.EqualTo(basicWorking), "the same runs either way");
        Assert.That(fullLoad, Is.LessThan(basic));
    }

    /// <summary>Presses 320 Components at Factory Alpha under a program, batch 1, and answers the ticks it took and those it worked.</summary>
    private static (long Ticks, long Working) Press(ProgramId program)
    {
        var engine = Shipped.StockedEngine();
        Program(engine, FactoryA, program, 1);
        var order = Order(engine, Component, Parts, PressComponents, FactoryA);
        Assert.That(order.Jobs, Has.Count.EqualTo(1), "fixture: one pressing job of twenty runs");

        var factory = Room(engine, FactoryA);
        long ticks = 0, working = 0;
        while (order.State != OrderState.Complete)
        {
            Assert.That(ticks, Is.LessThan(5_000), "the order did not complete");
            engine.Advance(1);
            ticks++;
            if (factory.Wait == RoomWait.None)
            {
                working++;
            }
        }

        return (ticks, working);
    }
}
