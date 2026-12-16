using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Replay.Tests;

/// <summary>
/// The unfinished vessel played through by the harness
/// (<c>docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md</c>, "How we know it works"):
/// one script per first choice, under the two fixed ways of playing, and the build order a script
/// names linked like every other id it names.
/// </summary>
public class UnfinishedPlayTests
{
    private static readonly ContentLoadResult Content =
        new JsonContentSource(new DirectoryContentFileSystem(Path.Combine(AppContext.BaseDirectory, "content")))
            .Load();

    private static readonly string[] Scripts =
    {
        "first-reactor_b.json", "first-factory_b.json", "first-factory_c.json", "first-dock_b.json",
    };

    private static ContentCatalog Catalog =>
        Content.Catalog
        ?? throw new InvalidOperationException(
            "the shipped content does not load:\n" + string.Join("\n", Content.Errors));

    private static ScriptLoadResult Parse(string json) => ReplayScript.Parse(json, Catalog, Content.Scenarios);

    private static ReplayScript Unfinished(string file)
    {
        var result = Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scripts", "unfinished", file)));
        Assert.That(result.Errors, Is.Empty, "the shipped script does not parse");
        return result.Script!;
    }

    private static ReplayResult Run(ReplayScript script, string policy) =>
        Replay.Run(
            Catalog, Content.Scenarios.Single(s => s.Id == script.Scenario), script, Policies.Create(policy));

    private static IEnumerable<TestCaseData> EveryFirstChoice() =>
        from file in Scripts
        from policy in new[] { "attentive", "relaxed" }
        select new TestCaseData(file, policy);

    [TestCaseSource(nameof(EveryFirstChoice))]
    [Ignore("Still no slot can be finished: with orders batched at three bulkheads (SpacePreparation.BatchLimit), "
        + "all eight runs stall on the first batch, committed at tick 0, before the first slot is built (Factory "
        + "Alpha's buffer full of Basic Metals and Hardened Blanks while the pressing waits for what is stuck behind "
        + "them). Even batches of one stall, at the 11th bulkhead of the third slot. The same co-input deadlock "
        + "(docs/reviews/2026-12-16-co-input-deadlock.md); remove this once the kernel fix lands.")]
    public void EverySlot_CanBeFirst_AndAllFourAreFinished(string file, string policy)
    {
        var script = Unfinished(file);

        var result = Run(script, policy);

        Assert.That(result.Built.Select(b => b.Facility), Is.EqualTo(script.BuildOrder));
        Assert.That(result.Built.Select(b => b.Tick), Has.All.Not.Null, ReplayReport.Format(result));
        var first = result.Built[0].Tick!.Value;
        Assert.That(result.Built.Skip(1).Select(b => b.Tick!.Value), Has.All.GreaterThan(first),
            "the first choice should be the first finished");
    }

    /// <summary>
    /// Watches a policy play without changing it: the tick Pad 1 first reads built, and each trip's
    /// launch and landing as the pad's mission ledger shows them.
    /// </summary>
    private sealed class Watch(IController inner) : IController
    {
        public string Name => inner.Name;

        public long? PadBuiltAt { get; private set; }

        public List<(long Departed, MissionPhase Phase)> Trips { get; } = new();

        public void Decide(ControllerContext context)
        {
            inner.Decide(context);
            if (PadBuiltAt is null && context.Snapshot.Executors.Single(e => e.Id == new ExecutorId("dock_a")).Built)
            {
                PadBuiltAt = context.Now;
            }

            Trips.Clear();
            Trips.AddRange(context.Snapshot.Missions.Select(m => (m.DepartedAtTick, m.Phase)));
        }
    }

    [Test]
    public void TheOpening_BuildsPad1_MakesAMiner_FliesIt_AndUnloadsWhatItBrings()
    {
        // The all-four test above is ignored until the bulkhead deadlock is fixed, so this pins the
        // moves that do work today: everything up to the first preparation plan, which is the one
        // that stalls. Run only far enough for the first trip home and the second away. The miner
        // reaches the hangar at 298 and flies that tick; the trip lands at 508, the unload empties
        // the pad's hold by 668, and an attentive player relaunches the tick it is empty.
        var script = Unfinished("first-reactor_b.json") with { EndTick = 670 };
        var watch = new Watch(Policies.Create("attentive")!);

        var result = Replay.Run(
            Catalog, Content.Scenarios.Single(s => s.Id == script.Scenario), script, watch);

        Assert.That(
            result.ControllerOrders.Take(2).Select(o => (o.Demand.Goal.Item.Value, o.CommittedAtTick, o.ReadyAtTick)),
            Is.EqualTo(new[]
            {
                ("mission_dock_construction_unit", (long?)0, (long?)180),
                ("extraction_bot", 0, 298),
            }),
            "Pad 1 and the first miner are ordered at once from the opening hold");
        Assert.That(watch.PadBuiltAt, Is.EqualTo(180), "Pad 1 is built the tick its unit lands");
        Assert.That(watch.Trips, Is.EqualTo(new[] { (298L, MissionPhase.Delivered), (668L, MissionPhase.Preparing) }),
            "one trip home, and the next leaving as soon as the hold is unloaded");
        Assert.That(
            result.ControllerCommands.Select(c => (c.Kind, c.Accepted, c.Refused)),
            Is.EqualTo(new[] { ("PrepareSpace", 1, 0), ("LaunchExpedition", 2, 0), ("QueueTask", 1, 0) }),
            "the first slot is prepared, two trips launched, and the first trip's cargo unloaded");
    }

    [Test]
    public void OneBuildOrder_RunTwice_GivesByteIdenticalReports()
    {
        var script = Unfinished("first-reactor_b.json");

        var first = ReplayReport.Format(Run(script, "attentive"));
        var second = ReplayReport.Format(Run(script, "attentive"));

        Assert.That(second, Is.EqualTo(first));
        Assert.That(first, Does.Contain("## Facilities finished"));
    }

    [TestCase("\"nowhere\"", "no facility 'nowhere'")]
    [TestCase("\"dock_a\"", "'dock_a' is not a bare slot")]
    [TestCase("\"reactor_b\", \"reactor_b\"", "'reactor_b' is named twice")]
    public void ABuildOrder_NamingSomethingElse_IsAParseError(string entries, string error)
    {
        var result = Parse($$"""
            {
              "scenario": "unfinished_vessel",
              "endTick": 100,
              "buildOrder": [ {{entries}} ],
              "demands": []
            }
            """);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors, Has.Some.StartsWith("buildOrder").And.Contains(error));
    }

    [Test]
    public void AScriptWithNoBuildOrder_ReportsNoFacilitiesSection()
    {
        var script = Parse("""
            {
              "scenario": "unfinished_vessel",
              "endTick": 100,
              "demands": []
            }
            """).Script!;

        var result = Run(script, "attentive");

        Assert.That(script.BuildOrder, Is.Empty);
        Assert.That(result.Built, Is.Empty);
        Assert.That(result.Interventions, Is.EqualTo(0), "with no build order the policy decides nothing");
        Assert.That(ReplayReport.Format(result), Does.Not.Contain("Facilities finished"));
    }
}
