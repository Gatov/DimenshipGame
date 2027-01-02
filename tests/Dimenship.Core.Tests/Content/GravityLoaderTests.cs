using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>A site's gravity and the thruster that holds a bot up in it (frame sizes spec, Decision 8), each rule broken by itself.</summary>
public class GravityLoaderTests
{
    private static string Site(string gravity) => $$"""
        { "strata": [ {
            "id": "shelf", "label": "Shelf", "kind": "investigation", "purpose": "", "yields": [],
            "transitTicks": 5, "workTicks": 10, "botLimit": 1, {{gravity}} "energyCost": 0, "hazardPermille": 0 } ] }
        """;

    private static string Jet(string hovers) => $$"""
        { "fittings": [ { "id": "jet", "label": "Jet", "kind": "thruster", "volume": 100, "mass": 100, "power": 0, "cost": [], "energy": 1,
            "thruster": { "force": 7000, "turnTicks": 3{{hovers}} } } ] }
        """;

    [TestCase("\"gravity\": true,", true)]
    [TestCase("\"gravity\": false,", false)]
    [TestCase("", false)]
    public void ASite_HasGravityOnlyWhereItSaysSo(string written, bool gravity)
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site(written)).Load();

        Assert.That(result.Errors, Is.Empty);
        Assert.That(result.Catalog!.Strata.Single().HasGravity, Is.EqualTo(gravity));
    }

    [Test]
    public void GravityAtAField_IsRefused()
    {
        var result = ContentTree.WithMiners()
            .Write(ContentTree.Strata, ContentTree.FieldSite.Replace("\"botLimit\": 2,", "\"botLimit\": 2, \"gravity\": true,")).Load();

        Assert.That(result.Errors.Select(e => (e.File, e.Path)), Is.EqualTo(new[] { (ContentTree.Strata, "strata[0].gravity") }), string.Join("\n", result.Errors));
    }

    [TestCase(", \"hovers\": true", true)]
    [TestCase("", false)]
    public void AThruster_HoversOnlyWhereItSaysSo(string written, bool hovers)
    {
        var result = ContentTree.WithMiners().Write(ContentTree.Purposes, """{ "purposes": [] }""").Write(ContentTree.Fittings, Jet(written)).Load();

        Assert.That(result.Errors, Is.Empty);
        Assert.That(result.Catalog!.Fittings.Single().Thruster, Is.EqualTo(new ThrusterPart(7000, 3, hovers)));
    }
}
