using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// What the room tests do to an engine, written once: place an order the way the shell will (plan,
/// then <see cref="PlaceOrder"/> through <see cref="SimulationEngine.Execute"/>), set a room's program,
/// and run until an order is done. Test support, as <see cref="Shipped"/> is.
/// </summary>
internal static class OrderEngine
{
    public static readonly ItemId Bulkhead = new("bulkhead");
    public static readonly SchematicId AssembleBulkheads = new("assemble_bulkheads");
    public static readonly ProgramId Basic = new("basic");
    public static readonly ProgramId FullLoad = new("full_load");
    public static readonly ProgramId BasicReactor = new("basic_reactor");

    /// <summary>
    /// Plans and places an order for <paramref name="quantity"/> milli-units of <paramref name="item"/>,
    /// asserting the plan is not refused and the command is accepted.
    /// </summary>
    public static Order Order(
        SimulationEngine engine,
        ItemId item,
        long quantity,
        SchematicId? recipe = null,
        ExecutorId? room = null)
    {
        IReadOnlyDictionary<SchematicId, ExecutorId>? rooms = recipe is { } chosen && room is { } picked
            ? new Dictionary<SchematicId, ExecutorId> { [chosen] = picked }
            : null;
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(item, quantity), Recipe: recipe, Rooms: rooms));
        Assert.That(plan.Refusal, Is.Null, "fixture: the plan is refused");
        var result = engine.Execute(new PlaceOrder(plan));
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return engine.State.Orders.Find(((CommandAccepted)result).Order!.Value)!;
    }

    /// <summary>Sets a room's program and batch through the command, asserting it is accepted.</summary>
    public static void Program(SimulationEngine engine, ExecutorId room, ProgramId program, int batch)
    {
        var result = engine.Execute(new SetRoomProgram(room, program, batch));
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    /// <summary>
    /// Advances one tick at a time until the order is complete, and answers the ticks it took. Fails,
    /// naming where every room stood, when <paramref name="limit"/> ticks pass first.
    /// </summary>
    public static long RunUntilComplete(SimulationEngine engine, OrderId order, long limit)
    {
        var placed = engine.State.Orders.Find(order)!;
        for (var ticks = 1L; ticks <= limit; ticks++)
        {
            engine.Advance(1);
            if (placed.State == OrderState.Complete)
            {
                return ticks;
            }
        }

        Assert.Fail(
            $"order {order} did not complete within {limit} ticks; rooms: "
            + string.Join("; ", engine.Snapshot.Executors.Where(e => e.Room is not null)
                .Select(e => $"{e.Id} {e.Room!.Wait} {e.Room.Missing}")));
        return limit;
    }

    public static FacilityInstance Room(SimulationEngine engine, ExecutorId room) =>
        engine.State.Vessel.Facilities.Single(f => f.Id == room);

    public static TaskInstance Job(SimulationEngine engine, Order order, int index = 0) =>
        engine.State.Tasks.Task(order.Jobs[index])!;

    /// <summary>The unfinished hauls of one purpose, in the registry's order.</summary>
    public static IReadOnlyList<TaskInstance> Hauls(SimulationEngine engine, HaulPurpose purpose) =>
        engine.State.Tasks.All.Where(t => t.Purpose == purpose && !t.IsFinished).ToList();

    /// <summary>A shipped vessel whose hold opens with exactly this stock and nothing else.</summary>
    public static SimulationEngine WithHold(params ItemAmount[] stock) =>
        SimulationEngine.NewGame(Shipped.Catalog, Shipped.DefaultVessel.WithHoldStock(stock));

    /// <summary>The same, with Reactor Beta built, so two reactors can want one kit.</summary>
    public static SimulationEngine WithReactorBeta(params ItemAmount[] stock)
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.DefaultVessel.WithHoldStock(stock));
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.ReactorB).Built = true;
        return new SimulationEngine(Shipped.Catalog, state);
    }

    /// <summary>The same, with Factory Beta built, so two rooms can want one kit by their orders' rank.</summary>
    public static SimulationEngine WithFactoryBeta(params ItemAmount[] stock)
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.DefaultVessel.WithHoldStock(stock));
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryB).Built = true;
        return new SimulationEngine(Shipped.Catalog, state);
    }

    public static long InHold(SimulationEngine engine, ItemId item) =>
        engine.Available(engine.State.Vessel.Hold, item);
}
