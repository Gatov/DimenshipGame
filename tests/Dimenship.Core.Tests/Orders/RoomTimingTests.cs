using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// What the room programs should feel like, in numbers (room programs spec, "What it should feel
/// like" and item 5 of "How we know it works"): refining 1,000 kg of Basic Metals, twenty runs, at
/// Reactor Alpha on the stocked vessel. Each assertion carries what was measured, so a miss reports
/// the number to take to the owner rather than a bare failure; no price, speed or timing is tuned to
/// make one pass.
/// </summary>
public class RoomTimingTests
{
    private const long Metals = 1_000_000;

    [Test]
    public void OnBasic_AReactorWorksAboutHalfItsTime()
    {
        var (ticks, working) = Refine(Basic);

        var share = working * 1000 / ticks;
        TestContext.Out.WriteLine($"Basic, batch 1: worked {working} of {ticks} ticks, {share} permille");
        Assert.That(share, Is.InRange(400, 550),
            $"measured: Reactor Alpha worked {working} of {ticks} ticks, {share} permille, on Basic with a batch of 1");
    }

    [Test]
    public void FullLoad_TakesAtMost60PercentOfBasicsTime()
    {
        var (basic, _) = Refine(Basic);
        var (fullLoad, working) = Refine(FullLoad);

        var ratio = fullLoad * 1000 / basic;
        TestContext.Out.WriteLine($"Full Load {fullLoad} ticks ({working} working), Basic {basic} ticks: {ratio} permille");
        Assert.That(ratio, Is.LessThanOrEqualTo(600),
            $"measured: Full Load took {fullLoad} ticks ({working} working), Basic {basic}: {ratio} permille");
    }

    /// <summary>Refines 1,000 kg of Basic Metals on Reactor Alpha under a program, batch 1, and answers the ticks it took and those it worked.</summary>
    private static (long Ticks, long Working) Refine(ProgramId program)
    {
        var engine = Shipped.StockedEngine();
        Program(engine, ReactorA, program, 1);
        var order = Order(engine, BasicMetals, Metals, SeparateBasic, ReactorA);
        Assert.That(order.Jobs, Has.Count.EqualTo(1), "fixture: one refining job of twenty runs");

        var reactor = Room(engine, ReactorA);
        long ticks = 0, working = 0;
        while (order.State != OrderState.Complete)
        {
            Assert.That(ticks, Is.LessThan(5_000), "the order did not complete");
            engine.Advance(1);
            ticks++;
            if (reactor.Wait == RoomWait.None)
            {
                working++;
            }
        }

        return (ticks, working);
    }
}
