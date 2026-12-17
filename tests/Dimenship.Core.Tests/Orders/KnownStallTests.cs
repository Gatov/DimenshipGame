using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// The stalls the old rules were known for, and the sequences the Task 6 review traced, as named tests
/// on the room programs (spec, "How we know it works", items 2 and 3): each finishes, with material
/// weighed at every tick (<see cref="MaterialLedger"/>), so nothing a cancel or a hold moves can appear
/// or vanish on the way. The large orders also report how long they took, at batch 1 and batch 5, for
/// <c>docs/reviews/2026-12-16-room-programs-first-measurements.md</c>; a large order that did not finish
/// would go to the owner before any tuning.
/// </summary>
public class KnownStallTests
{
    private static void Accept(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    private static Order Place(SimulationEngine engine, ItemId item, long quantity)
    {
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(item, quantity)));
        Assert.That(plan.Refusal, Is.Null, $"fixture: {item} {quantity} is refused");
        Accept(engine, new PlaceOrder(plan));
        return engine.State.Orders.All[^1];
    }

    /// <summary>
    /// Unfinished seed 911: a room whose order's jobs are all done, with its last goods waiting to go home
    /// to a hold with no room for them, read <c>NoOrders</c>. The spec says rooms wait and say
    /// <c>STORAGE FULL</c> when storage fills, and the order cannot complete until the goods land, so the
    /// reading hid both the wait and its cause.
    /// </summary>
    [Test]
    public void ARoomWithNoJobLeft_WhoseGoodsCannotGoHome_SaysStorageIsFull()
    {
        var engine = Shipped.StockedEngine();
        var order = Place(engine, Module, 4_000);
        var job = Job(engine, order, order.Jobs.Count - 1);
        Assert.That((job.Produce.Schematic, job.ExecutorId), Is.EqualTo((AssembleModules, FactoryA)), "fixture: one module run in Factory Alpha");
        var ledger = new MaterialLedger(engine);
        ledger.AdvanceUntil(() => job.CompletedRuns == 1, 2_000, "the run finishes");

        var hold = engine.State.Vessel.Storages.Single(s => s.Id == ResourceStorage);
        var at = hold.Stock.FindIndex(s => s.Item == Module);
        var room = engine.Room(ResourceStorage, Module);
        if (at < 0)
        {
            hold.Stock.Add(new StoredItem(Module, room));
        }
        else
        {
            hold.Stock[at] = hold.Stock[at] with { Amount = hold.Stock[at].Amount + room };
        }

        ledger.Rebase();
        ledger.Advance(10);

        var factory = Room(engine, FactoryA);
        Assert.That((factory.Batch, engine.Room(ResourceStorage, Module), order.IsFinished), Is.EqualTo(((Batch?)null, 0L, false)),
            "fixture: the batch is let go, the hold has no room for a module, and the order waits for its module");
        Assert.That(engine.Available(FactoryABuffer, Module), Is.GreaterThan(0), "fixture: the module is still in the room");
        Assert.That(factory.Wait, Is.EqualTo(RoomWait.StorageFull));
    }
}
