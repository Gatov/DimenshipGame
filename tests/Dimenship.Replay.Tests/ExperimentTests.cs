using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Replay.Tests;

/// <summary>
/// The experiment's manual comparator (E3): the design's fourth policy, scheduling by hand, on the
/// tuning situations. What was pinned is the result the go/no-go leans on (ignored since a bulkhead
/// became one factory run took B's contention away): in situation B one priority, set once, readies
/// the expedition sooner than queue order; it once did what the improved controller does
/// with many decisions, and since the kilogram economy no longer does (known issues, issue 8). The
/// other, a hardening stage assigned to Reactor Beta in situation A (<c>e1-a-manual.json</c>), went
/// with the hardening of blanks (room programs spec, Decision 8). The first follow-up the go/no-go
/// recommended, the changeover-aware estimate (K5c), is pinned here too, on the situation that
/// motivated it.
/// </summary>
public class ExperimentTests
{
    private static readonly ContentLoadResult Content =
        new JsonContentSource(new DirectoryContentFileSystem(Path.Combine(AppContext.BaseDirectory, "content")))
            .Load();

    private static ContentCatalog Catalog =>
        Content.Catalog
        ?? throw new InvalidOperationException(
            "the shipped content does not load:\n" + string.Join("\n", Content.Errors));

    private static ReplayResult Run(string file, IController? controller = null)
    {
        var parsed = ReplayScript.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scripts", file)), Catalog, Content.Scenarios);
        Assert.That(parsed.Errors, Is.Empty, "the fixture script does not parse");
        var script = parsed.Script!;
        return Replay.Run(Catalog, Content.Scenarios.Single(s => s.Id == script.Scenario), script, controller);
    }

    private static Changeovers ChangeoversAt(ReplayResult result, string facility) =>
        result.Changeovers.Single(c => c.Facility == new ExecutorId(facility));

    private static long Working(ReplayResult result, string facility) =>
        result.FacilityTime.Single(f => f.Facility == new ExecutorId(facility))
            .TicksByCategory[(int)UtilizationCategory.Working];

    [Test]
    public void InSituationA_TheChangeoverAwareEstimate_PutsEveryReactorAndFactoryToWork_UnderQueueOrder()
    {
        // K5c. Before it, Reactor Beta never worked in A and Reactor Alpha switched eight times.
        // Each built facility's opening setup now draws the work that matches it.
        //
        // Reactor Alpha is left out since a bulkhead became one factory run (room programs spec,
        // Decision 8): the hardening was A's work for a second reactor, and with the hold stocked
        // with metal the one reactor stage left, the frames' Technical Materials, is 160 ticks at
        // Reactor Beta, whose opening setup matches it. Reactor Alpha now works 0 ticks in A.
        var queue = Run("e1-a-sustained.json");

        Assert.That(
            new[] { "reactor_b", "factory_a", "factory_b", "factory_c" }.Select(f => Working(queue, f)),
            Has.All.GreaterThan(0));
        Assert.That(ChangeoversAt(queue, "reactor_a").Count, Is.LessThanOrEqualTo(1));
        Assert.That(queue.Changeovers.Sum(c => c.Count), Is.LessThan(39 / 2), "under half of E1's 39");
    }

    [Test]
    [Ignore("Situation B no longer has the contention it measures. Its expedition's bulkheads were formed at "
        + "Factory Alpha and hardened at Reactor Alpha while the upgrade held both; since a bulkhead is one factory run "
        + "(room programs spec, Decision 8) the expedition readies in 315 ticks under queue order, one priority and the "
        + "improved controller alike, exactly as e1-b-alone.json does with no upgrade beside it. The situation needs a "
        + "new source of contention, and the old scheduler these policies drive goes at Task 12.")]
    public void InSituationB_OnePriorityOnTheExpedition_ReadiesItSoonerThanQueueOrder_ButNoLongerMatchesTheImprovedController()
    {
        // The design's §6 B expects raising only the final task to change little. A plan's
        // priority is not the final task's: it reaches the reactor's treatment and the factory's
        // forming as well (K6a), so one command still helps.
        //
        // Under a third of queue-order's time until the co-input room rules, and under half after
        // them, about as fast as the improved controller. Room at a buffer is first come, first
        // served, and priority does not jump it: the owner's decision of 2026-12-16
        // (docs/superpowers/specs/2026-12-16-co-input-room-design.md; known issues, issue 8). Since
        // the kilogram economy the upgrade's admitted kits are 800 kg each and hold Factory Alpha's
        // room ahead of the expedition, so one priority readies it in 1,686 ticks against
        // queue-order's 1,858, while the improved controller, which holds the upgrade, takes 978.
        // What readies the expedition now is the hold, not the priority.
        long Expedition(ReplayResult r) =>
            r.Demands.Single(d => d.Demand.Id == "expedition_bulkheads").Readiness!.Value;

        var queue = Run("e1-b-urgent.json");
        var manual = Run("e1-b-manual.json");
        var improved = Run("e1-b-urgent.json", new ImprovedController());

        Assert.That(manual.Interventions, Is.EqualTo(queue.Interventions + 1));
        Assert.That(Expedition(manual), Is.LessThan(Expedition(queue)), "one priority should still help");
        Assert.That(Expedition(manual) - Expedition(improved), Is.GreaterThan(Units.TicksPerHour / 10),
            "one priority matches the improved controller again: the room queue has changed, so revisit known issue 8");
        Assert.That(manual.Demands.All(d => d.ReadyAtTick is not null), Is.True, "the upgrade must still finish");
    }
}
