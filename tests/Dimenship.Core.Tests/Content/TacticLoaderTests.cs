using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// How a fighter may fly, declared in content (fighter programs spec, Decision 19): what the shipped catalog says, and each rule the
/// loader holds a tactic and a purpose's list of them to. Each refusal starts from a tree that loads clean and breaks one thing.
/// </summary>
public class TacticLoaderTests
{
    private const string Four = """
        { "tactics": [
            { "id": "ram", "label": "Ram", "maneuver": "head_on" },
            { "id": "orbit", "label": "Orbit", "maneuver": "circle" },
            { "id": "run", "label": "Run", "maneuver": "break_distance" },
            { "id": "home", "label": "Home", "maneuver": "retreat" } ] }
        """;

    /// <summary>The tree with fighters, whose purpose lists <paramref name="listed"/>.</summary>
    private static MemoryContentFileSystem Tree(string listed = "\"ram\", \"home\"", string tactics = Four) =>
        Listing(Untold(), "\"targets\": [ \"enemy\", \"scrap\" ],", listed).Write(ContentTree.Tactics, tactics);

    private static MemoryContentFileSystem Untold() => ContentTree.WithoutTactics(ContentTree.WithFighters());

    private static MemoryContentFileSystem Listing(MemoryContentFileSystem tree, string after, string listed) =>
        tree.Edit(ContentTree.Purposes, after, $"{after} \"tactics\": [ {listed} ],");

    private static string Messages(ContentLoadResult result) => string.Join("\n", result.Errors.Select(e => e.ToString()));

    private static void AssertError(ContentLoadResult result, string file, string path) =>
        Assert.That(result.Errors.Any(e => e.File == file && e.Path == path), Is.True, Messages(result));

    [Test]
    public void TheShippedCatalog_HasATactic_ForEveryWayTheKernelCanFly()
    {
        Assert.That(Shipped.Catalog.Tactics.Select(t => (t.Id.Value, t.Label, t.Maneuver)), Is.EqualTo(new[]
        {
            ("head_on", "head on", Maneuver.HeadOn), ("circle", "circle", Maneuver.Circle),
            ("break_distance", "break distance", Maneuver.BreakDistance), ("retreat", "retreat", Maneuver.Retreat),
        }));
        Assert.That(Shipped.Catalog.Purpose(new PurposeId("combat"))!.Tactics, Is.EqualTo(Shipped.Catalog.Tactics.Select(t => t.Id)));
        Assert.That(Shipped.Catalog.Purpose(new PurposeId("mining"))!.Tactics, Is.Empty);
    }

    /// <summary>The two that hold a distance take a number, and the upper limit is one of the fights' numbers (balance.md).</summary>
    [Test]
    public void TheShippedCatalog_LetsTheTacticsThatHoldARange_BeToldHowFar() =>
        Assert.That(Shipped.Catalog.Tactics.Select(t => t.Range), Is.EqualTo(new[] { new RangeLimits(50, 120), new RangeLimits(50, 120), null, null }));

    [Test]
    public void ATactic_MaySayBetweenWhatSharesOfTheBestRange_ItIsFlown()
    {
        var result = Tree(tactics: Ranged("\"head_on\"", "{ \"least\": 80, \"most\": 110 }")).Load();

        Assert.That(Messages(result), Is.Empty);
        Assert.That(result.Catalog!.Tactics.Select(t => t.Range), Is.EqualTo(new[] { new RangeLimits(80, 110), null, null, null }));
    }

    [TestCase("\"break_distance\"", "{ \"least\": 80, \"most\": 110 }", "tactics[2].range", TestName = "ARange_OnATacticThatHoldsNone_IsRefused")]
    [TestCase("\"retreat\"", "{ \"least\": 80, \"most\": 110 }", "tactics[3].range", TestName = "ARange_OnARetreat_IsRefused")]
    [TestCase("\"circle\"", "{ \"least\": 0, \"most\": 110 }", "tactics[1].range.least", TestName = "ARange_OfNothing_IsRefused")]
    [TestCase("\"circle\"", "{ \"least\": 110, \"most\": 80 }", "tactics[1].range.most", TestName = "ARange_UpsideDown_IsRefused")]
    [TestCase("\"circle\"", "{ \"least\": 80, \"most\": 1001 }", "tactics[1].range.most", TestName = "ARange_PastTenTimesTheBest_IsRefused")]
    [TestCase("\"circle\"", "{ \"most\": 110 }", "tactics[1].range.least", TestName = "ARange_WithNoLeast_IsRefused")]
    [TestCase("\"circle\"", "{ \"least\": 80 }", "tactics[1].range.most", TestName = "ARange_WithNoMost_IsRefused")]
    public void ATacticsRange_IsTwoSharesInOrder_OfATacticThatHoldsOne(string maneuver, string range, string path) =>
        AssertError(Tree(tactics: Ranged(maneuver, range)).Load(), ContentTree.Tactics, path);

    private static string Ranged(string maneuver, string range) => Four.Replace(maneuver, $"{maneuver}, \"range\": {range}", StringComparison.Ordinal);

    [Test]
    public void ATree_WithTactics_LinksThemInFileOrder_AndThePurposesInItsOwn()
    {
        var result = Tree("\"home\", \"ram\"").Load();

        Assert.That(Messages(result), Is.Empty);
        Assert.That(result.Catalog!.Tactics.Select(t => t.Maneuver), Is.EqualTo(Enum.GetValues<Maneuver>()));
        Assert.That(result.Catalog.Tactic(new TacticId("orbit"))!.Label, Is.EqualTo("Orbit"));
        Assert.That(result.Catalog.Tactic(Maneuver.Retreat)!.Id, Is.EqualTo(new TacticId("home")));
        Assert.That(result.Catalog.Purpose(new PurposeId("combat"))!.Tactics, Is.EqualTo(new[] { new TacticId("home"), new TacticId("ram") }));
    }

    [Test]
    public void ATacticAndAProperty_MayHaveToBeFound()
    {
        var result = Found("circle").Edit(ContentTree.Targets, "\"id\": \"strength\", \"label\": \"strength\",", "\"id\": \"strength\", \"label\": \"strength\", \"find\": true,").Load();

        Assert.That(Messages(result), Is.Empty);
        Assert.That(result.Catalog!.Tactics.Where(t => t.ToFind).Select(t => t.Id.Value), Is.EqualTo(new[] { "circle" }));
        Assert.That(ProgramFinds.All(result.Catalog).Select(id => id.Value), Is.EqualTo(new[] { "tactic:circle", "property:enemy.strength" }));
    }

    /// <summary>Marked all the same, it would be closed for good: nothing in the campaign could open it.</summary>
    [Test]
    public void WhatNoSwarmUses_CannotHaveToBeFound()
    {
        AssertError(Found("head_on").Load(), ContentTree.Tactics, "tactics[0].find");
        AssertError(
            Found("circle").Edit(ContentTree.Targets, "\"id\": \"load\", \"label\": \"load\", \"type\": \"number\", \"unit\": \"kg\" } ] },", "\"id\": \"load\", \"label\": \"load\", \"type\": \"number\", \"unit\": \"kg\", \"find\": true } ] },").Load(),
            ContentTree.Targets, "targetKinds[1].properties[0].find");
    }

    /// <summary>A new bot would start on a program its vessel may not write.</summary>
    [Test]
    public void TheFirstProgramOfAPurpose_SaysNothingThatHasToBeFound() =>
        AssertError(
            Found("circle").Edit(ContentTree.Programs, "{ \"name\": \"Fight\", \"body\": [", "{ \"name\": \"Fight\", \"body\": [ { \"tactics\": \"circle\" },").Load(),
            ContentTree.Programs, "programs[0].rules");

    /// <summary>The tree with fighters and a swarm that circles, whose <paramref name="tactic"/> has to be found.</summary>
    private static MemoryContentFileSystem Found(string tactic) => ContentTree.WithFighters().Write(ContentTree.Strata, ContentTree.SwarmSite)
        .Edit(ContentTree.Tactics, $"\"maneuver\": \"{tactic}\"", $"\"maneuver\": \"{tactic}\", \"find\": true");

    [Test]
    public void APurpose_ThatSaysNothingOfTactics_HasNone() =>
        Assert.That(Untold().Load().Catalog!.Purpose(new PurposeId("combat"))!.Tactics, Is.Empty);

    [TestCase("\"head_on\"", "\"zigzag\"", TestName = "AManeuver_TheKernelHasNot_IsRefused")]
    [TestCase("\"circle\"", "\"head_on\"", TestName = "ASecondTactic_OfOneManeuver_IsRefused")]
    [TestCase(", \"maneuver\": \"circle\"", "", TestName = "ATactic_WithNoManeuver_IsRefused")]
    public void ATacticsManeuver_IsOneOfTheKernels_AndItsAlone(string said, string instead)
    {
        var result = Tree(tactics: Four.Replace(said, instead, StringComparison.Ordinal)).Load();

        AssertError(result, ContentTree.Tactics, $"tactics[{(said == "\"head_on\"" ? 0 : 1)}].maneuver");
    }

    [Test]
    public void APurpose_ListingATacticThereIsNot_IsRefused() =>
        AssertError(Tree("\"ram\", \"loop\"").Load(), ContentTree.Purposes, "purposes[0].tactics[1]");

    [Test]
    public void APurpose_ListingATacticTwice_IsRefused() =>
        AssertError(Tree("\"ram\", \"ram\"").Load(), ContentTree.Purposes, "purposes[0].tactics[1]");

    /// <summary>A bot flies head on with nothing said, and a report has to have a word for it.</summary>
    [Test]
    public void Tactics_WithNoneThatFliesHeadOn_AreRefused_WhereAPurposeListsAny()
    {
        var none = Four.Replace("{ \"id\": \"ram\", \"label\": \"Ram\", \"maneuver\": \"head_on\" },", string.Empty, StringComparison.Ordinal);

        AssertError(Tree("\"home\"", none).Load(), ContentTree.Purposes, "purposes[0].tactics");
    }

    [Test]
    public void APurpose_WhoseToolIsNoWeapon_MayListNoTactic()
    {
        var tree = Listing(ContentTree.WithMiners(), "\"targets\": [ \"rock\" ],", "\"ram\"").Write(ContentTree.Tactics, Four);

        AssertError(tree.Load(), ContentTree.Purposes, "purposes[0].tactics");
    }
}
