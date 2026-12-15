using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// A placement's span, and the rule that a card standing against a spanning one stands inside it.
/// <see cref="ContentTree"/>'s vessel is a hold at column 1, a refinery at column 0 and the power
/// core at column 2, all in row 0; each test moves the hold or the refinery and nothing else.
/// </summary>
public class PlacementSpanLoaderTests
{
    private const string HoldCell = "\"placement\": { \"column\": 1, \"row\": 0, \"badge\": \"1\" }";
    private const string RefineryCell = "\"placement\": { \"column\": 0, \"row\": 0, \"badge\": \"2\" }";

    private static string Cell(int column, int row, string badge, int? span = null) =>
        span is null
            ? $"\"placement\": {{ \"column\": {column}, \"row\": {row}, \"badge\": \"{badge}\" }}"
            : $"\"placement\": {{ \"column\": {column}, \"row\": {row}, \"badge\": \"{badge}\", \"span\": {span} }}";

    private static ContentLoadResult Load(string hold, string? refinery = null)
    {
        var tree = ContentTree.Valid().Edit(ContentTree.Scenario, HoldCell, hold);
        if (refinery is not null)
        {
            tree = tree.Edit(ContentTree.Scenario, RefineryCell, refinery);
        }

        return tree.Load();
    }

    private static string Report(ContentLoadResult result) =>
        string.Join("\n", result.Errors.Select(e => e.ToString()));

    [Test]
    public void APlacementWithoutASpan_SpansOneColumn()
    {
        var result = ContentTree.Valid().Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        var scenario = result.Scenarios.Single();
        Assert.That(scenario.Storages[0].Placement!.Span, Is.EqualTo(1));
        Assert.That(scenario.Facilities[0].Placement.Span, Is.EqualTo(1));
        Assert.That(scenario.Power.Span, Is.EqualTo(1));
    }

    [Test]
    public void APlacementsSpan_IsCarriedOntoTheScenario()
    {
        var result = Load(Cell(0, 1, "1", span: 3));

        Assert.That(result.Errors, Is.Empty, Report(result));
        Assert.That(result.Scenarios.Single().Storages[0].Placement!.Span, Is.EqualTo(3));
    }

    [Test]
    public void ASpanBelowOne_IsRefused()
    {
        var result = Load(Cell(0, 1, "1", span: 0));

        var error = result.Errors.Single(e => e.Path == "storages[0].placement.span");
        Assert.That(error.Message, Is.EqualTo("a span is at least one column."));
    }

    [Test]
    public void ASpanningCard_OverlapsACardInAnyColumnItCovers()
    {
        // The hold starts at column 1 and now reaches column 2, where the power core stands.
        var result = Load(Cell(1, 0, "1", span: 2));

        Assert.That(
            result.Errors.Any(e => e.Path == "placement" && e.Message.Contains("both sit at column 2, row 0.")),
            Is.True,
            Report(result));
    }

    [Test]
    public void AFacilityUnderASpanningCard_InsideItsSpan_Loads()
    {
        var result = Load(Cell(0, 1, "1", span: 2), Cell(1, 0, "2"));

        Assert.That(result.Errors, Is.Empty, Report(result));
    }

    [Test]
    public void AFacilityUnderASpanningCard_OutsideItsSpan_IsRefused()
    {
        var result = Load(Cell(0, 1, "1", span: 2), Cell(3, 0, "2"));

        // Both of the refinery's lines would be drawn sideways, so both are named.
        Assert.That(
            result.Errors.Single(e => e.Path == "routes[0]").Message,
            Is.EqualTo("'hold_to_refinery' joins 'refinery_a' at column 3 to 'hold', which spans columns 0 to 1."),
            Report(result));
        Assert.That(
            result.Errors.Single(e => e.Path == "routes[1]").Message,
            Is.EqualTo("'refinery_to_hold' joins 'refinery_a' at column 3 to 'hold', which spans columns 0 to 1."),
            Report(result));
        Assert.That(result.Errors, Has.Count.EqualTo(2), Report(result));
    }

    [Test]
    public void ARouteBetweenCardsTwoRowsApart_IsNotHeldToTheSpan()
    {
        // Two rows apart the line goes round whatever stands between, so the span says nothing
        // about where its far end may stand.
        var result = Load(Cell(0, 2, "1", span: 2), Cell(3, 0, "2"));

        Assert.That(result.Errors, Is.Empty, Report(result));
    }

    [Test]
    public void ADockWhoseHangarsSpanMissesIt_IsRefused()
    {
        // HangarLoaderTests' pad stands at column 2, row 1. Its hangar moves under it, two columns
        // wide from column 0, which stops one column short of the pad.
        var result = HangarLoaderTests.Tree()
            .Edit(
                ContentTree.Scenario,
                "\"placement\": { \"column\": 3, \"row\": 1, \"badge\": \"H\" }",
                Cell(0, 2, "H", span: 2))
            .Load();

        Assert.That(
            result.Errors.Single().Message,
            Is.EqualTo("'pad_a' at column 2 docks to 'hangar', which spans columns 0 to 1."),
            Report(result));
        Assert.That(result.Errors.Single().Path, Is.EqualTo("facilities[0].hangar"));
    }

    [Test]
    public void ADockInsideItsHangarsSpan_Loads()
    {
        var result = HangarLoaderTests.Tree()
            .Edit(
                ContentTree.Scenario,
                "\"placement\": { \"column\": 3, \"row\": 1, \"badge\": \"H\" }",
                Cell(1, 2, "H", span: 2))
            .Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
    }
}
