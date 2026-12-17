using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// What the inspector's CONFIRM PREPARE leaves alone. The panel used to order the first batch of
/// bulkheads on the snapshot after the press, which took the opening Basic Metals meant for Pad 1
/// and stalled a player who prepared a slot first; the owner amended the design so ordering is a
/// second, separate press (unfinished vessel spec, Decision 3 as amended 2026-12-16). The kernel
/// never ordered, the panel did, so this pins the sequence the panel's half must leave true.
/// </summary>
[TestFixture]
public sealed class PreparingFirstTests
{
    private static readonly ExecutorId ReactorB = new("reactor_b");
    private static readonly ExecutorId DockA = new("dock_a");
    private static readonly ItemId BasicMetals = new("basic_metals");

    [Test]
    public void PreparingASlotBeforePadOne_KeepsTheOpeningMetalsFree_AndPadOneIsBuiltAsIfItWerent()
    {
        var prepared = new Vessel("unfinished_vessel");
        var untouched = new Vessel("unfinished_vessel");
        var hold = Vessel.Unfinished.Hold;

        Assert.That(prepared.Engine.Execute(new PrepareSpace(ReactorB)), Is.InstanceOf<CommandAccepted>());
        prepared.Tick();

        Assert.That(prepared.Engine.Snapshot.Orders, Is.Empty, "preparing ordered something");
        Assert.That(prepared.Engine.Free(hold, BasicMetals), Is.EqualTo(6_300_000),
            "the opening metals meant for Pad 1 were taken");
        var space = SpacePreparation.For(prepared.Engine.Snapshot, ReactorB, hold)!;
        Assert.That(space.State, Is.EqualTo(SpaceState.Preparing));
        Assert.That(space.Remainder, Is.Not.Null, "ORDER BULKHEADS is offered, not taken");

        // The prepared game spent a tick on the snapshot the panel used to order on; the other
        // spends it idle, so both order Pad 1 on the same tick and the built ticks compare.
        untouched.Tick();
        Assert.That(untouched.Engine.State.Clock.Tick, Is.EqualTo(prepared.Engine.State.Clock.Tick));

        var builtAt = new List<long>();
        foreach (var vessel in new[] { prepared, untouched })
        {
            var engine = vessel.Engine;
            var pad = engine.State.Vessel.Facilities.Single(f => f.Id == DockA);
            var order = ConstructionOrder.For(engine.Catalog.Facility(pad.Archetype)!, pad.Id, pad.LocalStorage)!;
            Assert.That(engine.Execute(new PlaceOrder(engine.PlanOrder(order.Request))), Is.InstanceOf<CommandAccepted>());

            while (!pad.Built)
            {
                Assert.That(engine.State.Clock.Tick, Is.LessThan(Units.TicksPerHour), "Pad 1 was not built within an operational hour");
                engine.Advance(1);
            }

            builtAt.Add(engine.State.Clock.Tick);
        }

        Assert.That(builtAt[0], Is.EqualTo(builtAt[1]), "preparing first delayed Pad 1");
    }
}
