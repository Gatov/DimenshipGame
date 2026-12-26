using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// A scenario's <c>computing</c> entry: the cell of the vessel's computer and the two figures its card shows
/// (<c>docs/superpowers/specs/2026-12-26-central-computing-card-design.md</c>, Decision 2).
/// <see cref="ContentTree"/>'s vessel is a refinery at column 0, a hold at column 1 and the power core at column 2, all
/// in row 0, and has no computer; each test adds one and breaks one thing about it.
/// </summary>
public class ComputingLoaderTests
{
    private const string Guided = "scenarios/guided.json";

    private const string Sinks = "\"sinks\": [ \"stabilization_field\" ],";

    private static string Report(ContentLoadResult result) =>
        string.Join("\n", result.Errors.Select(e => e.ToString()));

    /// <summary>The valid tree with <paramref name="entry"/> as its scenario's <c>computing</c>.</summary>
    private static MemoryContentFileSystem With(string entry) =>
        ContentTree.Valid().Edit(ContentTree.Scenario, Sinks, $"\"computing\": {entry},\n{Sinks}");

    private static void AssertOneError(ContentLoadResult result, string file, string path, string fragment)
    {
        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Count(e => e.File == file && e.Path == path && e.Message.Contains(fragment)),
            Is.EqualTo(1),
            Report(result));
    }

    [Test]
    public void TheShippedVessel_HasItsComputer_BetweenTheCollectorAndPower()
    {
        Assert.That(
            Shipped.DefaultVessel.Computing,
            Is.EqualTo(new ScenarioComputing(new NodePlacement(3, 0, "C"), 64000, 500)));
    }

    [Test]
    public void ACampaign_TakesItsBasesComputer()
    {
        var campaign = Shipped.Scenarios.Single(s => s.Id == "campaign");

        Assert.That(campaign.Computing, Is.EqualTo(Shipped.DefaultVessel.Computing));
    }

    [Test]
    public void AScenarioWithNoComputer_LoadsWithNone()
    {
        var result = ContentTree.Valid().Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        Assert.That(result.Scenarios.Single().Computing, Is.Null);
    }

    [Test]
    public void AComputer_IsCarriedOntoTheScenario_AndOntoItsLayout()
    {
        var result = With("{ \"column\": 3, \"row\": 0, \"badge\": \"C\", \"compute\": 8000, \"powerDraw\": 250 }").Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        var scenario = result.Scenarios.Single();
        Assert.That(scenario.Computing, Is.EqualTo(new ScenarioComputing(new NodePlacement(3, 0, "C"), 8000, 250)));
        Assert.That(BaseGraphLayout.For(scenario).Computing, Is.EqualTo(new NodePlacement(3, 0, "C")));
    }

    [Test]
    public void AComputerInATakenCell_IsRefused()
    {
        var result = With("{ \"column\": 2, \"row\": 0, \"badge\": \"C\", \"compute\": 8000, \"powerDraw\": 250 }").Load();

        AssertOneError(result, ContentTree.Scenario, "placement", "both sit at column 2, row 0.");
    }

    [Test]
    public void AComputerUnderASpanningCard_IsRefused()
    {
        var result = With("{ \"column\": 2, \"row\": 1, \"badge\": \"C\", \"compute\": 8000, \"powerDraw\": 250 }")
            .Edit(
                ContentTree.Scenario,
                "\"placement\": { \"column\": 1, \"row\": 0, \"badge\": \"1\" }",
                "\"placement\": { \"column\": 0, \"row\": 1, \"badge\": \"1\", \"span\": 3 }")
            .Load();

        AssertOneError(result, ContentTree.Scenario, "placement", "both sit at column 2, row 1.");
    }

    [TestCase("compute", "{ \"column\": 3, \"row\": 0, \"badge\": \"C\", \"powerDraw\": 250 }")]
    [TestCase("powerDraw", "{ \"column\": 3, \"row\": 0, \"badge\": \"C\", \"compute\": 8000 }")]
    public void AComputerWithoutAFigure_IsRefused(string figure, string entry)
    {
        AssertOneError(With(entry).Load(), ContentTree.Scenario, $"computing.{figure}", "is required.");
    }

    [TestCase("compute", 0)]
    [TestCase("compute", -1)]
    [TestCase("powerDraw", 0)]
    [TestCase("powerDraw", -1)]
    public void AFigureThatIsNotPositive_IsRefused(string figure, long value)
    {
        var compute = figure == "compute" ? value : 8000;
        var draw = figure == "powerDraw" ? value : 250;
        var result = With(
            $"{{ \"column\": 3, \"row\": 0, \"badge\": \"C\", \"compute\": {compute}, \"powerDraw\": {draw} }}").Load();

        AssertOneError(result, ContentTree.Scenario, $"computing.{figure}", "it has to be positive.");
    }

    [Test]
    public void AComputerWithoutACell_IsRefused()
    {
        var result = With("{ \"badge\": \"C\", \"compute\": 8000, \"powerDraw\": 250 }").Load();

        AssertOneError(result, ContentTree.Scenario, "computing.column", "is required.");
        AssertOneError(result, ContentTree.Scenario, "computing.row", "is required.");
    }

    /// <summary>The card is one cell wide, so its rows always fit: a span is no field of the entry.</summary>
    [Test]
    public void ASpanOnTheComputer_IsRefused()
    {
        var result = With(
            "{ \"column\": 3, \"row\": 0, \"badge\": \"C\", \"span\": 2, \"compute\": 8000, \"powerDraw\": 250 }").Load();

        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Scenario && e.Message.Contains("span")), Is.True, Report(result));
    }

    [Test]
    public void AComputerBesideBasedOn_IsRefused()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Manifest, "\"scenarios\": [ \"vessel.json\" ]", "\"scenarios\": [ \"guided.json\", \"vessel.json\" ]")
            .Write(
                Guided,
                "{ \"id\": \"guided\", \"label\": \"Guided\", \"basedOn\": \"vessel\", " +
                "\"computing\": { \"column\": 3, \"row\": 0, \"badge\": \"C\", \"compute\": 8000, \"powerDraw\": 250 } }")
            .Load();

        AssertOneError(result, Guided, "computing", "beside basedOn");
    }
}
