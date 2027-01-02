using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>Camouflage, its patterns and the disguise a site names (camouflage spec, Decisions 1 and 3), each rule broken by itself.</summary>
public class CamouflageLoaderTests
{
    private const string Lamp = """{ "patterns": [ { "id": "lamp", "label": "Lamp" } ] }""";

    private static string Fitting(string kind, string extra) => $$"""
        { "fittings": [ { "id": "part", "label": "Part", "kind": "{{kind}}", "volume": 100, "mass": 100, "power": 0, "cost": [], {{extra}} "energy": 1 } ] }
        """;

    private static string Site(string disguise) => $$"""
        { "strata": [ {
            "id": "shelf", "label": "Shelf", "kind": "investigation", "purpose": "", "yields": [],
            "transitTicks": 5, "workTicks": 10, "botLimit": 1, {{disguise}} "energyCost": 0, "hazardPermille": 0 } ] }
        """;

    private static void AssertOnlyError(ContentLoadResult result, string file, string path) =>
        Assert.That(result.Errors.Select(e => (e.File, e.Path)), Is.EqualTo(new[] { (file, path) }), string.Join("\n", result.Errors));

    /// <summary>With an item marked scrap, which a tree with any fitting has to have.</summary>
    private static MemoryContentFileSystem WithFitting(string kind, string extra) =>
        ContentTree.WithMiners().Write(ContentTree.Purposes, """{ "purposes": [] }""").Write(ContentTree.Fittings, Fitting(kind, extra));

    [Test]
    public void ADefenseFitting_IsCamouflageOnlyWhereItSaysSo()
    {
        FittingDefinition Load(string extra)
        {
            var result = WithFitting("defense", extra).Load();
            Assert.That(result.Errors, Is.Empty);
            return result.Catalog!.Fittings.Single();
        }

        Assert.That(Load("\"camouflage\": true,").Part, Is.EqualTo(PartKind.Camouflage));
        Assert.That(Load("\"camouflage\": false,").Part, Is.EqualTo(PartKind.Armour));
        Assert.That(Load("").Part, Is.EqualTo(PartKind.Armour));
    }

    [Test]
    public void CamouflageInAnotherSocket_IsRefused() =>
        AssertOnlyError(WithFitting("power", "\"camouflage\": true,").Load(), ContentTree.Fittings, "fittings[0].camouflage");

    [Test]
    public void ASitesDisguise_IsAPatternListed_AndOptional()
    {
        var worn = ContentTree.Valid().Write(ContentTree.Patterns, Lamp).Write(ContentTree.Strata, Site("\"disguise\": \"lamp\",")).Load();
        Assert.That(worn.Errors, Is.Empty);
        Assert.That(worn.Catalog!.Strata.Single().Disguise, Is.EqualTo(new PatternId("lamp")));
        Assert.That(worn.Catalog.Pattern(new PatternId("lamp"))!.Label, Is.EqualTo("Lamp"));

        Assert.That(ContentTree.Valid().Write(ContentTree.Strata, Site("")).Load().Catalog!.Strata.Single().Disguise, Is.Null);
    }

    [Test]
    public void ADisguiseNoPatternIs_IsRefused() => AssertOnlyError(
        ContentTree.Valid().Write(ContentTree.Patterns, Lamp).Write(ContentTree.Strata, Site("\"disguise\": \"pipe\",")).Load(),
        ContentTree.Strata, "strata[0].disguise");

    [Test]
    public void ADisguiseAtAField_IsRefused() => AssertOnlyError(
        ContentTree.WithMiners().Write(ContentTree.Patterns, Lamp)
            .Write(ContentTree.Strata, ContentTree.FieldSite.Replace("\"botLimit\": 2,", "\"botLimit\": 2, \"disguise\": \"lamp\",")).Load(),
        ContentTree.Strata, "strata[0].disguise");

    [TestCase("""{ "patterns": [ { "id": "Lamp", "label": "Lamp" } ] }""", "patterns[0].id")]
    [TestCase("""{ "patterns": [ { "id": "lamp" } ] }""", "patterns[0].label")]
    [TestCase("""{ "patterns": [ { "id": "lamp", "label": "Lamp" }, { "id": "lamp", "label": "Again" } ] }""", "patterns[1].id")]
    public void APattern_HasAnIdOfItsOwn_AndALabel(string patterns, string path) =>
        AssertOnlyError(ContentTree.Valid().Write(ContentTree.Patterns, patterns).Load(), ContentTree.Patterns, path);

    /// <summary>The Surveyor runs both off its own power, so the evidence bot needs no core (Decision 1).</summary>
    [Test]
    public void TheShippedCorridor_AsksForACeilingLight_AndASurveyorRunsTheCameraAndTheCamouflage()
    {
        Assert.That(Shipped.Catalog.Stratum(DefaultVessel.NativeDayBehind)!.Disguise, Is.EqualTo(new PatternId("ceiling_light")));
        var camouflage = Shipped.Catalog.Fittings.Single(f => f.Part == PartKind.Camouflage);

        var reading = BotReading.Of(Shipped.Catalog, BotBuilds.Empty(Shipped.Catalog, DefaultVessel.Surveyor)
            .With("tool", new FittingId("high_res_evidence_camera")).With("defense", camouflage.Id));

        Assert.That(reading.Power, Is.GreaterThanOrEqualTo(0));
        Assert.That((reading.Armour, reading.Lack(atField: false)), Is.EqualTo((0L, BotLack.None)));
    }
}
