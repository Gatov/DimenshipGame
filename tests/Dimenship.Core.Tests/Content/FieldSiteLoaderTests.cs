using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The rules the loader holds a rock field site and its bot to (seeded rock field spec, Decision 2). Each refusal starts
/// from a tree that loads clean and breaks one thing: what is refused here would otherwise be found out by the one seed in
/// a thousand whose field it spoils.
/// </summary>
public class FieldSiteLoaderTests
{
    private const string Field = "strata[0].field";

    /// <summary>The tree with alloy a mining bot and a field site it works.</summary>
    private static MemoryContentFileSystem Valid() => ContentTree.Valid()
        .Edit(ContentTree.Items, "\"holdCapacity\": 500000, \"bot\": false", $"\"holdCapacity\": 500000, \"bot\": true, {ContentTree.Mining}, \"targets\": [ \"rock\" ]")
        .Write(ContentTree.Strata, ContentTree.FieldSite);

    private static MemoryContentFileSystem Broken(string find, string replace) => Valid().Edit(ContentTree.Strata, find, replace);

    private static MemoryContentFileSystem WithCraftHold(MemoryContentFileSystem tree, long hold) => tree
        .Edit(ContentTree.Facilities, "\"type\": \"extractor\",", $"\"type\": \"mission_dock\", \"craftHold\": {hold}, \"craftBays\": 2,");

    private static string Messages(ContentLoadResult result) => string.Join("\n", result.Errors.Select(e => e.ToString()));

    /// <summary>The one thing broken is the one thing said, at the field that is wrong.</summary>
    private static void AssertOnlyError(ContentLoadResult result, string path) =>
        Assert.That(result.Errors.Select(e => (e.File, e.Path)), Is.EqualTo(new[] { (ContentTree.Strata, path) }), Messages(result));

    /// <summary>
    /// The same of an item, whose fault costs the tree the item: what names it, its schematic and the site it crews, is
    /// said to be missing it too, in other files.
    /// </summary>
    private static void AssertOnlyItemError(ContentLoadResult result, string path) =>
        Assert.That(result.Errors.Where(e => e.File == ContentTree.Items).Select(e => e.Path), Is.EqualTo(new[] { path }), Messages(result));

    [Test]
    public void AFieldSite_LoadsItsRules_AndItsBotsNumbers()
    {
        var result = WithCraftHold(Valid(), 3999).Load();

        Assert.That(Messages(result), Is.Empty);
        var site = result.Catalog!.Stratum(new StratumId("shelf"))!;
        var field = site.Field!;
        Assert.That(field.Sizes, Is.EqualTo(new long[] { 1000, 2000, 3000 }));
        Assert.That(field with { Sizes = Array.Empty<long>() }, Is.EqualTo(new FieldRules(
            new TargetKindId("rock"), Array.Empty<long>(), LeastTotal: 4000, Fewest: 2, Most: 3, Near: 40_000, Far: 75_000,
            Side: 20_000, Gap: 34_000, Stand: 20_000, UnloadTicks: 2, WorkLimit: 600)));
        Assert.That(site.WorkTicks, Is.Null);
        Assert.That(result.Catalog.Item(new ItemId("alloy"))!.Mining, Is.EqualTo(new BotMining(2000, 500, 10_000, 4)));
    }

    [TestCase("\"sizes\": [ 1000, 2000, 3000 ], ", "sizes")]
    [TestCase("\"leastTotal\": 4000, ", "leastTotal")]
    [TestCase("\"fewest\": 2, ", "fewest")]
    [TestCase("\"most\": 3,", "most")]
    [TestCase("\"near\": 40000, ", "near")]
    [TestCase("\"far\": 75000, ", "far")]
    [TestCase("\"side\": 20000, ", "side")]
    [TestCase("\"gap\": 34000, ", "gap")]
    [TestCase("\"stand\": 20000, ", "stand")]
    [TestCase("\"unloadTicks\": 2, ", "unloadTicks")]
    [TestCase(", \"workLimit\": 600", "workLimit")]
    public void EveryRuleOfAField_IsRequired(string written, string field) =>
        AssertOnlyError(Broken(written, "").Load(), $"{Field}.{field}");

    [Test]
    public void OneSize_IsRefused() => AssertOnlyError(Broken("[ 1000, 2000, 3000 ]", "[ 3000 ]").Load(), $"{Field}.sizes");

    [TestCase("[ 1000, 3000, 2000 ]", 2)]
    [TestCase("[ 1000, 1000, 3000 ]", 1)]
    [TestCase("[ 500, 2000, 3000 ]", 0)]
    [TestCase("[ 0, 2000, 3000 ]", 0)]
    public void SizesThatDoNotRise_OrAreNoWholeKilograms_AreRefused(string sizes, int at) =>
        AssertOnlyError(Broken("[ 1000, 2000, 3000 ]", sizes).Load(), $"{Field}.sizes[{at}]");

    /// <summary>With a craft that holds the least total, no trip is ever ended by a full hold.</summary>
    [Test]
    public void ALeastTotal_NoPadsHoldIsBelow_IsRefused() =>
        AssertOnlyError(WithCraftHold(Valid(), 4000).Load(), $"{Field}.leastTotal");

    [Test]
    public void TooFewRocksToReachTheTotal_IsRefused() => AssertOnlyError(
        Broken("\"leastTotal\": 4000", "\"leastTotal\": 9001").Edit(ContentTree.Strata, "\"quantity\": 4000", "\"quantity\": 9001").Load(),
        $"{Field}.most");

    [Test]
    public void FewestOverMost_IsRefused() => AssertOnlyError(Broken("\"fewest\": 2", "\"fewest\": 4").Load(), $"{Field}.fewest");

    /// <summary>35 m of depth and 40 of width hold two rows of two at 34 m, and no fifth.</summary>
    [Test]
    public void AnAreaWithNoRoomForTheRocks_IsRefused()
    {
        Assert.That(Messages(Broken("\"most\": 3", "\"most\": 4").Load()), Is.Empty);
        AssertOnlyError(Broken("\"most\": 3", "\"most\": 5").Load(), $"{Field}.gap");
    }

    [Test]
    public void AFarNearerThanTheNear_IsRefused() => AssertOnlyError(Broken("\"far\": 75000", "\"far\": 39999").Load(), $"{Field}.far");

    /// <summary>
    /// A flight multiplies its distance by the square of its time, so a distance past what the sums hold is refused, not
    /// wrapped round into a rock beside the craft.
    /// </summary>
    [TestCase("500001")]
    [TestCase("9000000000000000000")]
    public void ADistanceTooLongToFly_IsRefused(string far) =>
        AssertOnlyError(Broken("\"far\": 75000", $"\"far\": {far}").Load(), $"{Field}.far");

    /// <summary>The longest flight the loader allows, at the least thrust: its sums still hold, so it goes forward and arrives.</summary>
    [Test]
    public void TheLongestFlightAllowed_NeverRunsBackward()
    {
        var reach = 2 * FieldRules.LongestDistance;
        var distance = new FieldPoint(reach, 2 * reach).DistanceTo(new FieldPoint(0, 0));
        var ticks = Flight.Ticks(distance, 1, 4);
        long before = 0;
        for (var tick = 0L; tick <= ticks; tick++)
        {
            var travelled = Flight.Travelled(distance, ticks, 4, tick * 1000);
            Assert.That(travelled, Is.InRange(before, distance), $"tick {tick}");
            before = travelled;
        }

        Assert.That(before, Is.EqualTo(distance));
    }

    [Test]
    public void MoreBotsThanPlacesRoundARock_AreRefused()
    {
        Assert.That(Messages(Broken("\"botLimit\": 2", "\"botLimit\": 8").Load()), Is.Empty);
        AssertOnlyError(Broken("\"botLimit\": 2", "\"botLimit\": 9").Load(), "strata[0].botLimit");
    }

    [Test]
    public void AYield_ThatIsNotTheLeastTotal_IsRefused() =>
        AssertOnlyError(Broken("\"quantity\": 4000", "\"quantity\": 4001").Load(), "strata[0].yields");

    [Test]
    public void AFieldSite_WhoseBotDoesNotMine_IsRefused() =>
        AssertOnlyError(Valid().Edit(ContentTree.Items, $"{ContentTree.Mining}, ", "").Load(), "strata[0].requires[0]");

    /// <summary>A field is worked by bots: a field site that asks for none would launch an empty craft that lands nothing.</summary>
    [Test]
    public void AFieldSite_CrewedByNoBot_IsRefused() => AssertOnlyError(
        Broken("[ { \"item\": \"alloy\", \"quantity\": 1000 } ]", "[]").Load(), "strata[0].requires");

    [Test]
    public void ASite_AuthoringFieldAndWorkTicks_IsRefused() =>
        AssertOnlyError(Broken("\"transitTicks\": 5,", "\"transitTicks\": 5, \"workTicks\": 10,").Load(), Field);

    [TestCase("\"carries\": 2000", "\"carries\": 0", "carries")]
    [TestCase("\"cutsPerTick\": 500", "\"cutsPerTick\": 0", "cutsPerTick")]
    [TestCase("\"thrust\": 10000", "\"thrust\": 0", "thrust")]
    [TestCase("\"turnTicks\": 4", "\"turnTicks\": -1", "turnTicks")]
    [TestCase("\"carries\": 2000, ", "", "carries")]
    [TestCase("\"cutsPerTick\": 500, ", "", "cutsPerTick")]
    [TestCase("\"thrust\": 10000, ", "", "thrust")]
    [TestCase(", \"turnTicks\": 4", "", "turnTicks")]
    public void ABotsNumbers_AreRequired_AndAtLeastOne_OrNoTurns(string find, string replace, string field)
    {
        var result = Valid().Edit(ContentTree.Items, find, replace).Load();

        AssertOnlyItemError(result, $"items[1].mining.{field}");
    }

    [Test]
    public void ABotThatNeedsNoTurns_Loads() =>
        Assert.That(Messages(Valid().Edit(ContentTree.Items, "\"turnTicks\": 4", "\"turnTicks\": 0").Load()), Is.Empty);

    [Test]
    public void Mining_OnAnItemThatIsNoBot_IsRefused() =>
        AssertOnlyItemError(Valid().Edit(ContentTree.Items, "\"bot\": true", "\"bot\": false").Edit(ContentTree.Items, ", \"targets\": [ \"rock\" ]", "").Load(), "items[1].mining");
}
