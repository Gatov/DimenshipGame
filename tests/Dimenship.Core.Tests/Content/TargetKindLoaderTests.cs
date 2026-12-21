using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The kinds of thing a bot can target, declared in content (target picker spec, Decision 2): what the shipped catalog
/// says, and each rule the loader holds a kind, a bot's <c>targets</c> and a field's <c>kind</c> to. Each refusal starts
/// from a tree that loads clean and breaks one thing.
/// </summary>
public class TargetKindLoaderTests
{
    private static readonly TargetKindId Rock = new("rock");

    private const string Kinds = """
        { "targetKinds": [
            { "id": "rock", "label": "Rock", "properties": [ { "id": "load", "label": "load", "type": "number", "unit": "kg" } ] } ] }
        """;

    /// <summary>The tree with alloy a bot that targets rock, at 10 m a tick, so a field site may be crewed by it.</summary>
    private static MemoryContentFileSystem WithRockBot(string targets = ", \"targets\": [ \"rock\" ]") => ContentTree.Valid()
        .Edit(ContentTree.Items, "\"holdCapacity\": 500000, \"bot\": false", $"\"holdCapacity\": 500000, \"bot\": true, \"speed\": 10000{targets}");

    private static string FieldSite(string kind = "\"kind\": \"rock\", ") => $$"""
        { "strata": [ {
            "id": "shelf", "label": "Shelf", "kind": "mining",
            "requires": [ { "item": "alloy", "quantity": 1000 } ],
            "yields": [ { "item": "ore", "quantity": 500 } ],
            "transitTicks": 5,
            "field": { {{kind}}"rocks": [ { "distance": 60, "load": 500 } ], "cutTicks": 16, "unloadTicks": 2, "workLimit": 600 },
            "botLimit": 2, "energyCost": 0, "hazardPermille": 0 } ] }
        """;

    private static string Messages(ContentLoadResult result) => string.Join("\n", result.Errors.Select(e => e.ToString()));

    private static void AssertError(ContentLoadResult result, string file, string path) =>
        Assert.That(result.Errors.Any(e => e.File == file && e.Path == path), Is.True, Messages(result));

    [Test]
    public void TheShippedCatalog_DeclaresRock_WithLoad()
    {
        var rock = Shipped.Catalog.TargetKind(Rock)!;

        Assert.That(rock.Properties.Select(p => p.Id), Is.EqualTo(new[] { "load" }));
        Assert.That(rock.Properties[0].Type, Is.EqualTo(PropertyType.Number));
        Assert.That(rock.Properties[0].Unit, Is.EqualTo("kg"));
    }

    [Test]
    public void TheExtractionBot_TargetsRock() =>
        Assert.That(Shipped.Catalog.Item(DefaultVessel.ExtractionBot)!.Targets, Is.EqualTo(new[] { Rock }));

    [Test]
    public void TheRift_IsAFieldOfRock() =>
        Assert.That(Shipped.Catalog.Stratum(new StratumId("shallow_rift"))!.Field!.Kind, Is.EqualTo(Rock));

    [Test]
    public void AKind_FindsItsOwnProperties_ThenTheEnginesDistanceAndLocks()
    {
        var rock = Shipped.Catalog.TargetKind(Rock)!;

        Assert.That(rock.Property("load")!.Unit, Is.EqualTo("kg"));
        Assert.That(rock.Property("distance"), Is.SameAs(TargetProperties.Distance));
        Assert.That(rock.Property("locks"), Is.SameAs(TargetProperties.Locks));
        Assert.That(rock.Property("role"), Is.Null);
    }

    [Test]
    public void ACrewedFieldOfRock_Loads()
    {
        var result = WithRockBot().Write(ContentTree.Strata, FieldSite()).Load();

        Assert.That(Messages(result), Is.Empty);
        Assert.That(result.Catalog!.Item(new ItemId("alloy"))!.Targets, Is.EqualTo(new[] { Rock }));
        Assert.That(result.Catalog.Stratum(new StratumId("shelf"))!.Field!.Kind, Is.EqualTo(Rock));
    }

    [TestCase("distance")]
    [TestCase("locks")]
    public void AKind_DeclaringAPropertyTheEngineWorksOut_IsRefused(string property)
    {
        var result = ContentTree.Valid()
            .Write(ContentTree.Targets, Kinds.Replace("\"id\": \"load\"", $"\"id\": \"{property}\"", StringComparison.Ordinal))
            .Load();

        AssertError(result, ContentTree.Targets, "targetKinds[0].properties[0].id");
    }

    [TestCase(", \"unit\": \"kg\"", "")]
    [TestCase("\"kg\"", "\"furlong\"")]
    public void ANumberProperty_WithNoUnitOrAnUnknownOne_IsRefused(string find, string replace)
    {
        var result = ContentTree.Valid().Write(ContentTree.Targets, Kinds.Replace(find, replace, StringComparison.Ordinal)).Load();

        AssertError(result, ContentTree.Targets, "targetKinds[0].properties[0].unit");
    }

    [Test]
    public void ATag_WithNoValues_IsRefused()
    {
        var result = ContentTree.Valid()
            .Write(ContentTree.Targets, Kinds.Replace("\"type\": \"number\", \"unit\": \"kg\"", "\"type\": \"tag\"", StringComparison.Ordinal))
            .Load();

        AssertError(result, ContentTree.Targets, "targetKinds[0].properties[0].values");
    }

    [Test]
    public void ATag_WithAUnit_IsRefused()
    {
        var result = ContentTree.Valid()
            .Write(ContentTree.Targets, Kinds.Replace("\"type\": \"number\"", "\"type\": \"tag\", \"values\": [ \"small\" ]", StringComparison.Ordinal))
            .Load();

        AssertError(result, ContentTree.Targets, "targetKinds[0].properties[0].unit");
    }

    [Test]
    public void Targets_OnAnItemThatIsNoBot_IsRefused()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, "\"holdCapacity\": 500000, \"bot\": false", "\"holdCapacity\": 500000, \"bot\": false, \"targets\": [ \"rock\" ]")
            .Load();

        AssertError(result, ContentTree.Items, "items[1].targets");
    }

    [Test]
    public void Targets_NamingAnUnknownKind_IsRefused()
    {
        var result = WithRockBot(", \"targets\": [ \"gas\" ]").Load();

        AssertError(result, ContentTree.Items, "items[1].targets[0]");
    }

    [Test]
    public void AField_WithNoKind_IsRefused()
    {
        var result = WithRockBot().Write(ContentTree.Strata, FieldSite(kind: "")).Load();

        AssertError(result, ContentTree.Strata, "strata[0].field.kind");
    }

    [Test]
    public void AField_OfAnUnknownKind_IsRefused()
    {
        var result = WithRockBot().Write(ContentTree.Strata, FieldSite("\"kind\": \"gas\", ")).Load();

        AssertError(result, ContentTree.Strata, "strata[0].field.kind");
    }

    /// <summary>A field's rocks carry a distance and a load and nothing else, so a kind asking for more has no value to give.</summary>
    [Test]
    public void AField_OfAKindWithAPropertyRocksDoNotCarry_IsRefused()
    {
        var result = WithRockBot()
            .Write(ContentTree.Targets, Kinds.Replace("\"id\": \"load\"", "\"id\": \"purity\"", StringComparison.Ordinal))
            .Write(ContentTree.Strata, FieldSite())
            .Load();

        AssertError(result, ContentTree.Strata, "strata[0].field.kind");
    }

    [Test]
    public void AFieldSite_WhoseBotCannotTargetItsKind_IsRefused()
    {
        var result = WithRockBot(targets: "").Write(ContentTree.Strata, FieldSite()).Load();

        AssertError(result, ContentTree.Strata, "strata[0].requires[0]");
    }
}
