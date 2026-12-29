using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// A scenario's <c>computing</c> entry: the cell of the vessel's computer and the catalog's computer it is
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 2; what a computer is, in
/// <see cref="ComputerCatalogTests"/>).
/// <see cref="ContentTree"/>'s vessel is a refinery at column 0, a hold at column 1 and the power core at column 2, all
/// in row 0, and has no computer; each test adds one and breaks one thing about it.
/// </summary>
public class ComputingLoaderTests
{
    private const string Guided = "scenarios/guided.json";

    private const string Sinks = "\"sinks\": [ \"stabilization_field\" ],";

    private static string Report(ContentLoadResult result) =>
        string.Join("\n", result.Errors.Select(e => e.ToString()));

    /// <summary>The valid tree with one computer, and <paramref name="entry"/> as its scenario's <c>computing</c>.</summary>
    private static MemoryContentFileSystem With(string entry) =>
        ContentTree.WithComputer().Edit(ContentTree.Scenario, Sinks, $"\"computing\": {entry},\n{Sinks}");

    private static void AssertOneError(ContentLoadResult result, string file, string path, string fragment)
    {
        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Count(e => e.File == file && e.Path == path && e.Message.Contains(fragment)),
            Is.EqualTo(1),
            Report(result));
    }

    [Test]
    public void TheShippedVessel_NamesTheFirstComputer()
    {
        Assert.That(
            Shipped.DefaultVessel.Computing,
            Is.EqualTo(new ScenarioComputing(new NodePlacement(3, 0, "C"), new ComputerId("central_computing_mk1"))));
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
        var result = With("{ \"column\": 3, \"row\": 0, \"badge\": \"C\", \"model\": \"thinker\" }").Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        var scenario = result.Scenarios.Single();
        Assert.That(scenario.Computing, Is.EqualTo(new ScenarioComputing(new NodePlacement(3, 0, "C"), new ComputerId("thinker"))));
        Assert.That(BaseGraphLayout.For(scenario).Computing, Is.EqualTo(new NodePlacement(3, 0, "C")));
    }

    [Test]
    public void AComputerInATakenCell_IsRefused()
    {
        var result = With("{ \"column\": 2, \"row\": 0, \"badge\": \"C\", \"model\": \"thinker\" }").Load();

        AssertOneError(result, ContentTree.Scenario, "placement", "both sit at column 2, row 0.");
    }

    [Test]
    public void AComputerUnderASpanningCard_IsRefused()
    {
        var result = With("{ \"column\": 2, \"row\": 1, \"badge\": \"C\", \"model\": \"thinker\" }")
            .Edit(
                ContentTree.Scenario,
                "\"placement\": { \"column\": 1, \"row\": 0, \"badge\": \"1\" }",
                "\"placement\": { \"column\": 0, \"row\": 1, \"badge\": \"1\", \"span\": 3 }")
            .Load();

        AssertOneError(result, ContentTree.Scenario, "placement", "both sit at column 2, row 1.");
    }

    [Test]
    public void AComputerWithNoModel_IsRefused()
    {
        AssertOneError(With("{ \"column\": 3, \"row\": 0, \"badge\": \"C\" }").Load(), ContentTree.Scenario, "computing.model", "is required.");
    }

    [Test]
    public void AnUnknownModel_IsRefused()
    {
        var result = With("{ \"column\": 3, \"row\": 0, \"badge\": \"C\", \"model\": \"abacus\" }").Load();

        AssertOneError(result, ContentTree.Scenario, "computing.model", "no computer 'abacus'.");
    }

    /// <summary>The figures are the computer's own now, so one left on a scenario would be a number nothing reads.</summary>
    [TestCase("compute")]
    [TestCase("powerDraw")]
    public void AFigureOnTheScenario_IsAnUnknownField(string figure)
    {
        var result = With($"{{ \"column\": 3, \"row\": 0, \"badge\": \"C\", \"model\": \"thinker\", \"{figure}\": 8000 }}").Load();

        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Scenario && e.Message.Contains(figure)), Is.True, Report(result));
    }

    [Test]
    public void AComputerWithoutACell_IsRefused()
    {
        var result = With("{ \"badge\": \"C\", \"model\": \"thinker\" }").Load();

        AssertOneError(result, ContentTree.Scenario, "computing.column", "is required.");
        AssertOneError(result, ContentTree.Scenario, "computing.row", "is required.");
    }

    /// <summary>The card is one cell wide, so its rows always fit: a span is no field of the entry.</summary>
    [Test]
    public void ASpanOnTheComputer_IsRefused()
    {
        var result = With(
            "{ \"column\": 3, \"row\": 0, \"badge\": \"C\", \"span\": 2, \"model\": \"thinker\" }").Load();

        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Scenario && e.Message.Contains("span")), Is.True, Report(result));
    }

    [Test]
    public void AComputerBesideBasedOn_IsRefused()
    {
        var result = ContentTree.WithComputer()
            .Edit(ContentTree.Manifest, "\"scenarios\": [ \"vessel.json\" ]", "\"scenarios\": [ \"guided.json\", \"vessel.json\" ]")
            .Write(
                Guided,
                "{ \"id\": \"guided\", \"label\": \"Guided\", \"basedOn\": \"vessel\", " +
                "\"computing\": { \"column\": 3, \"row\": 0, \"badge\": \"C\", \"model\": \"thinker\" } }")
            .Load();

        AssertOneError(result, Guided, "computing", "beside basedOn");
    }
}
