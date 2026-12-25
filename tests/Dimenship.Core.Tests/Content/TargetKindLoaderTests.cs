using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The kinds of thing a bot can target, declared in content (target picker spec, Decision 2): what the shipped catalog
/// says, and each rule the loader holds a kind and a field's <c>kind</c> to. A purpose's <c>targets</c> are
/// <c>BotPartsLoaderTests</c>'. Each refusal starts
/// from a tree that loads clean and breaks one thing.
/// </summary>
public class TargetKindLoaderTests
{
    private static readonly TargetKindId Rock = new("rock");

    private const string Kinds = """
        { "targetKinds": [
            { "id": "rock", "label": "Rock", "properties": [ { "id": "load", "label": "load", "type": "number", "unit": "kg" } ] } ] }
        """;

    private static string FieldSite(string kind = "\"kind\": \"rock\", ") =>
        ContentTree.FieldSite.Replace("\"kind\": \"rock\", ", kind, StringComparison.Ordinal);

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
    public void Mining_TargetsRock() =>
        Assert.That(Shipped.Catalog.Purpose(new PurposeId("mining"))!.Targets, Is.EqualTo(new[] { Rock }));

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
        var result = ContentTree.WithMiners().Write(ContentTree.Strata, FieldSite()).Load();

        Assert.That(Messages(result), Is.Empty);
        Assert.That(result.Catalog!.Stratum(new StratumId("shelf"))!.Field!.Kind, Is.EqualTo(Rock));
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
    public void AField_WithNoKind_IsRefused()
    {
        var result = ContentTree.WithMiners().Write(ContentTree.Strata, FieldSite(kind: "")).Load();

        AssertError(result, ContentTree.Strata, "strata[0].field.kind");
    }

    [Test]
    public void AField_OfAnUnknownKind_IsRefused()
    {
        var result = ContentTree.WithMiners().Write(ContentTree.Strata, FieldSite("\"kind\": \"gas\", ")).Load();

        AssertError(result, ContentTree.Strata, "strata[0].field.kind");
    }

    /// <summary>A field's rocks carry a distance and a load and nothing else, so a kind asking for more has no value to give.</summary>
    [Test]
    public void AField_OfAKindWithAPropertyRocksDoNotCarry_IsRefused()
    {
        var result = ContentTree.WithMiners()
            .Write(ContentTree.Targets, Kinds.Replace("\"id\": \"load\"", "\"id\": \"purity\"", StringComparison.Ordinal))
            .Write(ContentTree.Strata, FieldSite())
            .Load();

        AssertError(result, ContentTree.Strata, "strata[0].field.kind");
    }
}
