using System.Diagnostics;
using Dimenship.Core.Orders;
using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// What a tick costs under the room programs against the old rules doing similar work, on the stocked
/// default vessel with ten orders (or ten plans) under way all the time: whenever one finishes, the next
/// goal in the list is placed, outside the clock. Each room reads the task registry several times a tick
/// (set aside, leaving, on its way in), so the cost grows with the hauls alive; this is the measurement
/// the room programs plan asked for before random play, and its numbers are in
/// <c>docs/reviews/2026-12-16-room-programs-first-measurements.md</c>. Explicit, because a wall clock is
/// a measurement and never a pass or a fail.
/// </summary>
[Explicit("a timing measurement, run by hand")]
public class TickCostMeasurement
{
    private const int Ticks = 4_000;
    private const int Step = 20;
    private const int Repeats = 5;
    private const int UnderWay = 10;

    /// <summary>
    /// Goals placed in turn, the same for both rule sets. An order names its recipe, so storage never
    /// covers it and every one is made; an old plan nets the hold, so some of its goals are partly covered.
    /// </summary>
    private static readonly (ItemAmount Goal, SchematicId Recipe)[] Goals =
    {
        (new(Component, 160_000), PressComponents),
        (new(Bulkhead, 2_000), AssembleBulkheads),
        (new(TechnicalMaterials, 12_500), SeparateTechnical),
        (new(Module, 8_000), AssembleModules),
        (new(RobotFrame, 2_000), AssembleFrames),
        (new(Component, 64_000), PressComponents),
        (new(BasicMetals, 500_000), SeparateBasic),
        (new(Module, 4_000), AssembleModules),
    };

    /// <summary>
    /// Measured on a fresh campaign, and again after <paramref name="warmUp"/> ticks of the same play,
    /// when the book keeps its 128 finished orders and their jobs, which every scan of the registry reads.
    /// </summary>
    [TestCase(0)]
    [TestCase(60_000)]
    public void ATick_UnderRooms_AgainstTheOldRules(int warmUp)
    {
        var rooms = Measure(engine =>
        {
            var placed = 0;
            return () =>
            {
                for (var tries = 0; tries < Goals.Length && engine.State.Orders.Ranked.Count < UnderWay; tries++)
                {
                    var (goal, recipe) = Goals[placed++ % Goals.Length];
                    Assert.That(engine.Execute(new PlaceOrder(engine.PlanOrder(new OrderRequest(goal, Recipe: recipe)))), Is.TypeOf<CommandAccepted>(), $"{goal}");
                }
            };
        }, warmUp, out var roomsTasks);

        var old = Measure(engine =>
        {
            var placed = 0;
            return () =>
            {
                for (var tries = 0; tries < Goals.Length && engine.State.Plans.Plans.Count(p => p.State == PlanState.Active) < UnderWay; tries++)
                {
                    var (goal, _) = Goals[placed++ % Goals.Length];
                    var approval = PlanDraftEditor.Approve(PlanDraftEditor.Create(goal, engine), engine);
                    Assert.That(approval, Is.InstanceOf<PlanApprovalCommitted>(), $"{goal}");
                    Assert.That(engine.Execute(new CommitPlan(((PlanApprovalCommitted)approval).Plan)), Is.TypeOf<CommandAccepted>());
                }
            };
        }, warmUp, out var oldTasks);

        TestContext.Out.WriteLine($"rooms: {rooms.Tick:F1} us/tick, {rooms.WithSnapshot:F1} with a snapshot each tick (unfinished tasks, mean {roomsTasks:F1})");
        TestContext.Out.WriteLine($"old:   {old.Tick:F1} us/tick, {old.WithSnapshot:F1} with a snapshot each tick (unfinished tasks, mean {oldTasks:F1})");
    }

    /// <summary>
    /// The best of several runs, in microseconds per tick: ticks advanced <see cref="Step"/> at a time
    /// (one snapshot each), and one tick a call as a frame at speed 1 advances (a snapshot every tick);
    /// and the mean count of unfinished tasks in the registry. <paramref name="topUp"/> keeps ten under
    /// way and runs outside the clock.
    /// </summary>
    private static (double Tick, double WithSnapshot) Measure(Func<SimulationEngine, Action> topUp, int warmUp, out double registry)
    {
        double registrySeen = 0;

        double Best(int step, bool census)
        {
            var best = double.MaxValue;
            for (var repeat = 0; repeat < (census ? 1 : Repeats); repeat++)
            {
                var engine = Shipped.StockedEngine();
                var keep = topUp(engine);
                for (var tick = 0; tick < warmUp; tick += 100)
                {
                    keep();
                    engine.Advance(100);
                }

                var clock = new Stopwatch();
                long seen = 0, all = 0, underWay = 0;
                for (var tick = 0; tick < Ticks; tick += step)
                {
                    keep();
                    clock.Start();
                    engine.Advance(step);
                    clock.Stop();
                    seen += engine.State.Tasks.All.Count(t => !t.IsFinished);
                    all += engine.State.Tasks.All.Count;
                    underWay += engine.State.Orders.Ranked.Count + engine.State.Plans.Plans.Count(p => p.State == PlanState.Active);
                }

                var samples = (double)(Ticks / step);
                registrySeen = seen / samples;
                if (census)
                {
                    TestContext.Out.WriteLine($"  mean under way {underWay / samples:F1}, registry {all / samples:F0} tasks of which {seen / samples:F1} unfinished");
                }

                best = Math.Min(best, clock.Elapsed.TotalMilliseconds * 1000 / Ticks);
            }

            return best;
        }

        Best(1, census: true);
        registry = registrySeen;
        return (Best(Step, census: false), Best(1, census: false));
    }
}
