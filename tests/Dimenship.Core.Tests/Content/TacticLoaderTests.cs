using Dimenship.Core.Content;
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
