using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The command surface (C0): one door, refusals as answers, and a refused command that changed
/// nothing.
/// </summary>
public class CommandTests
{
    private static string Save(SimulationEngine engine) => WorldSave.Write(Shipped.Catalog, engine.State);

    private static Command PlaceOrder(SimulationEngine engine, ItemId item, long quantity, StorageId? to = null) =>
        new PlaceOrder(engine.PlanOrder(new OrderRequest(new ItemAmount(item, quantity), to)));

    private static OrderId Order(SimulationEngine engine, ItemId item, long quantity, StorageId? to = null)
    {
        var result = engine.Execute(PlaceOrder(engine, item, quantity, to));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), () => ((CommandRefused)result).Reason);
        return ((CommandAccepted)result).Order!.Value;
    }

    [Test]
    public void ARefusedCommand_LeavesTheSnapshotAsItWas()
    {
        // A refusal changed nothing (C0), so there is nothing to show: the shell's reference test
        // must not read a refused press as a new world.
        var engine = Shipped.Engine();
        var before = engine.Snapshot;

        Assert.That(engine.Execute(new HoldOrder(new OrderId(999))).Accepted, Is.False, "fixture: a throw");
        Assert.That(engine.Snapshot, Is.SameAs(before), "a refusal by exception");

        // An order the planner refuses is answered without a throw, so it takes the other path out.
        Assert.That(
            engine.Execute(PlaceOrder(engine, DefaultVessel.ExtractionBot, 7_000)).Accepted,
            Is.False, "fixture: seven bots, for a hangar with six places");
        Assert.That(engine.Snapshot, Is.SameAs(before), "a refusal by the planner");
    }

    [Test]
    public void AStaleCommand_IsRefused_AndChangesNothing()
    {
        // A controller acting on a world one tick old, or a player pressing cancel on an order that
        // just finished, is ordinary. It must be an answer, not a fault.
        var engine = Shipped.Engine();
        var order = Order(engine, DefaultVessel.Component, 1_000);
        engine.Advance(3_000);
        Assert.That(engine.State.Orders.Find(order)!.State, Is.EqualTo(OrderState.Complete), "fixture");
        var before = Save(engine);

        foreach (var command in new Command[]
                 {
                     new CancelOrder(order),
                     new HoldOrder(order),
                     new ReleaseOrder(order),
                     new RankOrder(order, 0),
                     new CancelOrder(new OrderId(999)),
                 })
        {
            var result = engine.Execute(command);
            Assert.That(result, Is.InstanceOf<CommandRefused>(), command.ToString());
            Assert.That(((CommandRefused)result).Reason, Is.Not.Empty);
        }

        Assert.That(Save(engine), Is.EqualTo(before));
    }

    [Test]
    public void AnOrderForNothing_IsRefused()
    {
        var engine = Shipped.Engine();

        var result = engine.Execute(PlaceOrder(engine, DefaultVessel.Component, 0));

        Assert.That(result, Is.InstanceOf<CommandRefused>(), "a goal of nothing was accepted");
        Assert.That(engine.State.Orders.All, Is.Empty);
    }
}
