using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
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

    /// <summary>The tree with bots that mine and a field site they work.</summary>
    private static MemoryContentFileSystem Valid() => ContentTree.WithMiners().Write(ContentTree.Strata, ContentTree.FieldSite);

    private static MemoryContentFileSystem Broken(string find, string replace) => Valid().Edit(ContentTree.Strata, find, replace);

    private static MemoryContentFileSystem WithCraftHold(MemoryContentFileSystem tree, long hold) => tree
        .Edit(ContentTree.Facilities, "\"type\": \"extractor\",\n      \"runTicks\": 16,\n      \"runEnergy\": 200,", $"\"type\": \"mission_dock\", \"craftHold\": {hold}, \"craftBays\": 2,");

    private static string Messages(ContentLoadResult result) => string.Join("\n", result.Errors.Select(e => e.ToString()));

    /// <summary>The one thing broken is the one thing said, at the field that is wrong.</summary>
    private static void AssertOnlyError(ContentLoadResult result, string path) =>
        Assert.That(result.Errors.Select(e => (e.File, e.Path)), Is.EqualTo(new[] { (ContentTree.Strata, path) }), Messages(result));

    [Test]
    public void AFieldSite_LoadsItsRules()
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
        Assert.That((site.Purpose, site.BotLimit), Is.EqualTo(((PurposeId?)new PurposeId("mining"), 2)));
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

    /// <summary>Past the most a number may be, a field's sums wrap or its trip takes the game's time to work out.</summary>
    [TestCase("[ 1000, 2000, 3000 ]", "[ 1000, 2000, 1000001000 ]", "sizes[2]")]
    [TestCase("\"most\": 3", "\"most\": 65", "most")]
    [TestCase("\"unloadTicks\": 2", "\"unloadTicks\": 3601", "unloadTicks")]
    [TestCase("\"workLimit\": 600", "\"workLimit\": 901", "workLimit")]
    public void ANumberPastItsMost_IsRefused(string find, string replace, string field) =>
        AssertOnlyError(Broken(find, replace).Load(), $"{Field}.{field}");

    /// <summary>At a millimetre the eight places round a rock are five, and a full crew has a bot with nowhere to stand.</summary>
    [Test]
    public void AStandWhosePlacesRunTogether_IsRefused()
    {
        Assert.That(Messages(Broken("\"stand\": 20000", "\"stand\": 1000").Load()), Is.Empty);
        AssertOnlyError(Broken("\"stand\": 20000", "\"stand\": 999").Load(), $"{Field}.stand");
    }

    [Test]
    public void ALeastTotal_ThatIsNoWholeKilograms_IsRefused() => AssertOnlyError(
        Broken("\"leastTotal\": 4000", "\"leastTotal\": 4001").Edit(ContentTree.Strata, "\"quantity\": 4000", "\"quantity\": 4001").Load(),
        $"{Field}.leastTotal");

    /// <summary>With a craft that holds the least total, no trip is ever ended by a full hold.</summary>
    [Test]
    public void ALeastTotal_NoPadsHoldIsBelow_IsRefused() =>
        AssertOnlyError(WithCraftHold(Valid(), 4000).Load(), $"{Field}.leastTotal");

    [Test]
    public void TooFewRocksToReachTheTotal_IsRefused() => AssertOnlyError(
        Broken("\"leastTotal\": 4000", "\"leastTotal\": 10000").Edit(ContentTree.Strata, "\"quantity\": 4000", "\"quantity\": 10000").Load(),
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

    /// <summary>The longest flight the loader allows, at the least acceleration: its sums still hold, so it goes forward and arrives.</summary>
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

    /// <summary>
    /// The largest field the loader takes, worked by the largest crew at the least acceleration and at the most, by a program that
    /// goes home, by one that never does, and by one whose full bots look for a rock there is none of, and so weigh every
    /// rock again on every tick to the limit, which is the most work a trip can be. None throws or wraps: what the rocks lose
    /// is what lands, and every trip ends.
    /// </summary>
    [Test]
    public void TheLargestField_IsWorkedToItsEnd(
        [Values(1, FieldRules.LongestDistance)] long thrust, [Values(1, FieldRules.LongestTicks)] long wait, [Values(0, 1, 2)] int program)
    {
        const long far = FieldRules.LongestDistance;
        const long load = FieldRules.LargestLoad;
        var rules = new FieldRules(
            new TargetKindId("rock"), new[] { load - 1000, load }, LeastTotal: FieldRules.MostRocks * load, Fewest: FieldRules.MostRocks,
            Most: FieldRules.MostRocks, Near: 1, Far: far, Side: far, Gap: far / 8, Stand: far, UnloadTicks: wait, WorkLimit: FieldRules.LongestWork);
        var nearest = Shipped.Catalog.Program(new ProgramId("nearest_rock"))!;
        var never = new SetTarget(rules.Kind, new TargetStage[] { new WhereNumber("load", Comparison.LessThan, 0), new SortBy("distance", SortOrder.Low) });
        var flown = nearest with
        {
            Rules = program switch
            {
                0 => nearest.Rules,
                1 => new[] { nearest.Rules[1] },
                _ => new[] { new ProgramRule("Find", new RuleStep[] { new Branch(new FactHolds(Fact.CarriesCargo), new RuleStep[] { never }, nearest.Rules[1].Body) }) },
            },
        };
        var bot = new ItemId("hauler");
        var catalog = new WorldBuilder().Miner(bot, load, load, thrust, wait).Catalog();
        var rocks = rules.Grow(1);

        var run = FieldRun.Of(
            rules, rocks, new ItemId("matter_mix"), rules.LeastTotal, Enumerable.Repeat(new CrewMember(WorldBuilder.MinerBuild(bot), flown), FieldRun.PlacesAtARock).ToList(), catalog);

        var left = Enumerable.Range(1, rocks.Count).Sum(rock => run.Left(rock, run.WorkTicks * 1000));
        Assert.That(rocks.Sum(r => r.Load), Is.EqualTo(rules.LeastTotal));
        Assert.That(rules.LeastTotal - left, Is.EqualTo(run.Landed));
        Assert.That(run.LandedAt(run.WorkTicks * 1000), Is.EqualTo(run.Landed));
        if (program == 2)
        {
            Assert.That(run.WorkTicks, Is.GreaterThanOrEqualTo(FieldRules.LongestWork), "it asked to the limit");
        }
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
    public void AFieldSite_WhosePurposeTargetsNoRock_IsRefused() =>
        AssertOnlyError(
            Valid().Edit(ContentTree.Purposes, "\"targets\": [ \"rock\" ]", "\"targets\": []").Load(), "strata[0].purpose");

    /// <summary>A field is worked by bots: a field site that asks for none would launch an empty craft that lands nothing.</summary>
    [Test]
    public void AFieldSite_CrewedByNoBot_IsRefused() => AssertOnlyError(
        Broken("\"purpose\": \"mining\"", "\"purpose\": \"\"").Load(), "strata[0].purpose");

    [Test]
    public void ASite_ForAnUnknownPurpose_IsRefused() => AssertOnlyError(
        Broken("\"purpose\": \"mining\"", "\"purpose\": \"knitting\"").Load(), "strata[0].purpose");

    /// <summary>A site says what it takes even when that is nobody, so a line left out is not read as a site no bot goes to.</summary>
    [Test]
    public void ASite_NotSayingItsPurpose_IsRefused() => AssertOnlyError(
        Broken("\"purpose\": \"mining\",", "").Load(), "strata[0].purpose");

    [Test]
    public void ASite_AuthoringFieldAndWorkTicks_IsRefused() =>
        AssertOnlyError(Broken("\"transitTicks\": 5,", "\"transitTicks\": 5, \"workTicks\": 10,").Load(), Field);

    /// <summary>What a bot can do is worked out from its frame and fittings, so an item that says it as well could disagree with them.</summary>
    [Test]
    public void ABotsNumbers_OnItsItem_AreRefused()
    {
        var result = Valid().Edit(
            ContentTree.Items, "\"bot\": true,",
            "\"bot\": true, \"mining\": { \"carries\": 2000, \"cutsPerTick\": 500, \"thrust\": 10000, \"turnTicks\": 4 },").Load();

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.Select(e => e.File), Is.EqualTo(new[] { ContentTree.Items }), Messages(result));
        Assert.That(Messages(result), Does.Contain("mining"));
    }
}
