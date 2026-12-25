using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Replay.Tests;

/// <summary>
/// The experiment's situations (E1 to E3), played on the room programs. What the go/no-go leaned on
/// went with the old plans: situation B's contention with a bulkhead's one factory run (room programs
/// spec, Decision 8), the manual policy's priority with priority levels, and situation A's hardening
/// assigned to Reactor Beta with the hardening of blanks. The first follow-up the go/no-go
/// recommended, the changeover-aware estimate (K5c), lives on in how a job's room is chosen
/// (Decision 3: soonest finished, counting the listed work and one changeover), and is pinned here on
/// the situation that motivated it.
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
    [Ignore("Plays the old rules until Task 9 of docs/superpowers/plans/2026-12-25-tasks-book-their-material.md")]
    public void InSituationA_EveryFactoryWorks_AReactorMakesWhatTheyNeed_AndChangeoversStayUnderHalfOfE1s()
    {
        // K5c, as Decision 3 keeps it. Before it, Reactor Beta never worked in A and Reactor Alpha
        // switched eight times; each job now goes to the room that finishes it soonest, a changeover
        // counted. No reactor job is planned any more (reactor program spec, Decision 4): the one
        // reactor good A runs short of, the frames' Technical Materials, is made by the first reactor
        // whose program asks, Reactor Alpha, in one batch that covers it, so Reactor Beta has nothing
        // left to make. The bound on Alpha's changeovers stays, the guard against the eight it once made.
        var queue = Run("e1-a-sustained.json");

        Assert.That(
            new[] { "reactor_a", "factory_a", "factory_b", "factory_c" }.Select(f => Working(queue, f)),
            Has.All.GreaterThan(0));
        Assert.That(ChangeoversAt(queue, "reactor_a").Count, Is.LessThanOrEqualTo(1));
        Assert.That(queue.Changeovers.Sum(c => c.Count), Is.LessThan(39 / 2), "under half of E1's 39");
        Assert.That(queue.Demands.Where(d => d.ReadyAtTick is null).Select(d => d.Demand.Id), Is.Empty);
    }
}
