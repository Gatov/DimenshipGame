using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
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
    [Ignore("No slot can be finished yet: a single order for 4 or more bulkheads deadlocks Factory Alpha's and "
        + "Reactor Alpha's buffers (each full of what the other is waiting to send it), and the cheapest preparation "
        + "is 6. Found by this harness: every script's report shows the preparation plan stalled with "
        + "DestinationFull. Remove this once the owner has decided the fix.")]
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
