using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// UP and DOWN in a list that shows only some of the orders (facility queues spec, Decision 3), against the
/// kernel's own <see cref="RankOrder"/>. A step of one in the vessel's ranking would often pass an order the
/// player cannot see there, and the press would look dead.
/// </summary>
public class OrderMovesTests
{
    private static readonly ExecutorId FactoryA = new("factory_a");

    /// <summary>Three orders, ranked as placed: a factory's, a reactor's, the factory's again.</summary>
    private static (Vessel Vessel, OrderId First, OrderId Reactors, OrderId Third) Three()
    {
        var vessel = new Vessel();
        OrderId Order(string item, long quantity, string recipe, string room)
        {
            var plan = vessel.Engine.PlanOrder(new OrderRequest(new ItemAmount(new ItemId(item), quantity), Recipe: new SchematicId(recipe),
                Rooms: new Dictionary<SchematicId, ExecutorId> { [new SchematicId(recipe)] = new ExecutorId(room) }));
            return ((CommandAccepted)vessel.Engine.Execute(new PlaceOrder(plan))).Order!.Value;
        }

        return (vessel,
            Order("component", 16_000, "press_components", "factory_a"),
            Order("basic_metals", 20_000, "synthesize_basic", "reactor_a"),
            Order("component", 32_000, "press_components", "factory_a"));
    }

    private static IReadOnlyList<OrderRow> AtTheFactory(Vessel vessel) =>
        OrderList.At(OrderList.For(vessel.Engine.Snapshot, Vessel.Catalog), FactoryA);

    private static IEnumerable<OrderId> Ranking(Vessel vessel) =>
        OrderList.For(vessel.Engine.Snapshot, Vessel.Catalog).Select(r => r.Id);

    [Test]
    public void UpInAFacilitysQueue_PassesTheNeighbourShown_AndTheOrdersBetween()
    {
        var (vessel, first, reactors, third) = Three();

        vessel.Engine.Execute(new RankOrder(third, OrderMoves.Past(AtTheFactory(vessel), third, -1)!.Value));

        Assert.That(Ranking(vessel), Is.EqualTo(new[] { third, first, reactors }));
    }

    [Test]
    public void DownInAFacilitysQueue_LandsUnderTheNeighbourShown()
    {
        var (vessel, first, reactors, third) = Three();

        vessel.Engine.Execute(new RankOrder(first, OrderMoves.Past(AtTheFactory(vessel), first, +1)!.Value));

        Assert.That(Ranking(vessel), Is.EqualTo(new[] { reactors, third, first }));
    }

    [Test]
    public void TheEndsOfTheList_HaveNowhereToGo()
    {
        var (vessel, first, reactors, third) = Three();
        var queue = AtTheFactory(vessel);

        Assert.That(OrderMoves.Past(queue, first, -1), Is.Null);
        Assert.That(OrderMoves.Past(queue, third, +1), Is.Null);
        Assert.That(OrderMoves.Past(queue, reactors, +1), Is.Null, "an order not in the list");
    }
}
