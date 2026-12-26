using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// The witness itself (<see cref="MaterialLedger"/>), where it could be wrong about a world that is right. A false alarm
/// there costs a Slow run of hours and a search for material that was never lost.
/// </summary>
public class MaterialLedgerTests
{
    /// <summary>
    /// The book keeps so many finished orders and then drops the oldest, in the tick another completes, and its jobs leave the
    /// registry with it. A cancelled one goes with runs it never made, so a job that has gone is no proof that it made them.
    /// </summary>
    [Test]
    public void ACancelledOrderTheBookDrops_MadeNothingInThatTick()
    {
        var engine = Shipped.StockedEngine();
        var cancelled = Order(engine, BasicMetals, 250_000, SeparateBasic, ReactorA);
        var job = Job(engine, cancelled).Id;
        engine.CancelOrder(cancelled.Id);
        for (var i = 1; i < OrderBook.FinishedCapacity; i++)
        {
            engine.CancelOrder(Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorA).Id);
        }

        var last = Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorA);
        Assert.That(engine.State.Tasks.Task(job)?.CompletedRuns, Is.Zero, "fixture: the book is full and still has the cancelled order");

        new MaterialLedger(engine).AdvanceUntil(() => last.IsFinished, 300, "the last order completes");

        Assert.That(engine.State.Tasks.Task(job), Is.Null, "fixture: the cancelled order was dropped as the last one completed");
    }
}
