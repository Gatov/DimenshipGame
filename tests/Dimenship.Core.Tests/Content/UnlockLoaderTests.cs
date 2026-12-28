using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The flags a purpose and a fitting may wait for (drone swarm spec, Decision 20), and what holds them to the site's: each test takes a
/// tree where one flag closes a whole fight and breaks one thing.
/// </summary>
public class UnlockLoaderTests
{
    private const string Flag = "\"unlock\": \"wreck_found\"";

    /// <summary>One flag on the site, the purpose and the plate, with the plate in the basic set.</summary>
    private static MemoryContentFileSystem Locked() => ContentTree.WithFighters()
        .Write(ContentTree.Strata, ContentTree.SwarmSite)
        .Edit(ContentTree.Items, "\"kind\": \"tool\" }", "\"kind\": \"tool\" }, { \"name\": \"defense\", \"kind\": \"defense\" }")
        .Edit(ContentTree.Strata, "\"botLimit\": 2,", $"\"botLimit\": 2, {Flag},")
        .Edit(ContentTree.Purposes, "\"letter\": \"F\",", $"\"letter\": \"F\", {Flag},")
        .Edit(ContentTree.Purposes, "\"fitting\": \"gun\" }", "\"fitting\": \"gun\" }, { \"socket\": \"defense\", \"fitting\": \"plate\" }")
        .Edit(ContentTree.Fittings, "\"kind\": \"defense\",", $"\"kind\": \"defense\", {Flag},");

    private static void AssertOnlyError(MemoryContentFileSystem tree, string file, string path)
    {
        var result = tree.Load();
        Assert.That(result.Errors.Select(e => (e.File, e.Path)), Is.EqualTo(new[] { (file, path) }), string.Join("\n", result.Errors));
    }

    [Test]
    public void OneFlag_LoadsOntoTheSite_ThePurpose_AndTheArmour()
    {
        var result = Locked().Load();

        Assert.That(result.Errors, Is.Empty);
        var catalog = result.Catalog!;
        Assert.That(
            new[] { catalog.Stratum(new StratumId("wreck"))!.Unlock, catalog.Purpose(new PurposeId("combat"))!.Unlock, catalog.Fitting(new FittingId("plate"))!.Unlock },
            Is.All.EqualTo("wreck_found"));
        Assert.That(catalog.Fitting(new FittingId("gun"))!.Unlock, Is.Null, "a tool waits with its purpose");
    }

    /// <summary>The first error, since what names the refused tool is told after it.</summary>
    [Test]
    public void AToolWithAFlagOfItsOwn_IsRefused()
    {
        var result = Locked().Edit(ContentTree.Fittings, "\"id\": \"gun\",", $"\"id\": \"gun\", {Flag},").Load();

        Assert.That((result.Errors[0].File, result.Errors[0].Path), Is.EqualTo((ContentTree.Fittings, "fittings[0].unlock")));
    }

    [Test]
    public void AFlagWrittenWrong_IsRefused_OnAFittingAsOnASite() =>
        AssertOnlyError(
            ContentTree.WithFighters().Edit(ContentTree.Fittings, "\"kind\": \"defense\",", "\"kind\": \"defense\", \"unlock\": \"Wreck Found\","),
            ContentTree.Fittings, "fittings[1].unlock");

    /// <summary>A world records only a flag some site waits for, so this one would never open.</summary>
    [Test]
    public void AFlagNoSiteWaitsFor_IsRefused_OnAFitting() =>
        AssertOnlyError(
            ContentTree.WithFighters().Edit(ContentTree.Fittings, "\"kind\": \"defense\",", $"\"kind\": \"defense\", {Flag},"),
            ContentTree.Fittings, "fittings[1].unlock");

    [Test]
    public void AFlagNoSiteWaitsFor_IsRefused_OnAPurpose() =>
        AssertOnlyError(
            ContentTree.WithFighters().Edit(ContentTree.Purposes, "\"letter\": \"F\",", $"\"letter\": \"F\", {Flag},"),
            ContentTree.Purposes, "purposes[0].unlock");

    /// <summary>The story would open a site nobody can be sent to.</summary>
    [Test]
    public void ASiteThatOpensBeforeItsWork_IsRefused()
    {
        var other = ContentTree.SwarmSite.Replace("\"id\": \"wreck\"", "\"id\": \"wreck_two\"", StringComparison.Ordinal);
        var second = other[(other.IndexOf('[') + 1)..other.LastIndexOf(']')];
        AssertOnlyError(
            Locked().Edit(ContentTree.Strata, "\"hazardPermille\": 0 } ] }", $"\"hazardPermille\": 0 }}, {second} ] }}"),
            ContentTree.Strata, "strata[1].unlock");
    }

    /// <summary>AUTO-FIT would offer a bot the kernel refuses.</summary>
    [Test]
    public void ABasicSetOfOpenWork_MayHoldNoPartThatWaits() =>
        AssertOnlyError(
            Locked().Edit(ContentTree.Purposes, $"\"letter\": \"F\", {Flag},", "\"letter\": \"F\","), ContentTree.Purposes, "purposes[0].basicSets[0]");

    /// <summary>A tool names no flag of its own, so one looked for on the part alone lets a closed weapon into a set the player may order.</summary>
    [Test]
    public void ABasicSetOfOpenWork_MayHoldNoToolOfWorkThatWaits() =>
        AssertOnlyError(
            Locked().Edit(ContentTree.Purposes, "\"fitting\": \"drill\"", "\"fitting\": \"gun\""),
            ContentTree.Purposes, "purposes[1].basicSets[0]");
}
