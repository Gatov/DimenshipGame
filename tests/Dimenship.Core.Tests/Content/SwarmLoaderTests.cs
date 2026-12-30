using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The rules the loader holds a site with a swarm to (drone swarm spec, Decisions 1, 9 and 10), and the weapon and the program
/// it needs. Each refusal breaks one thing in a tree that loads clean, because what is let through here is found out by a
/// launch, which works its trip out whole and would stop the game.
/// </summary>
public class SwarmLoaderTests
{
    private const string Field = "strata[0].field";
    private const string Swarm = $"{Field}.swarm";

    /// <summary>The rocks' ten numbers, those of <see cref="ContentTree.FieldSite"/>.</summary>
    private const string Sizes =
        "\"kind\": \"rock\", \"sizes\": [ 1000, 2000, 3000 ], \"leastTotal\": 4000, \"fewest\": 2, \"most\": 3,";

    private const string Places = "\"near\": 40000, \"far\": 75000, \"side\": 20000, \"gap\": 34000, \"stand\": 20000, ";

    private const string WeaponText =
        ", \"weapon\": { \"bestRange\": 40000, \"farRange\": 80000, \"damage\": 1, \"fireTicks\": 4, \"turnSpeed\": 200000 }";

    private const string DroneText =
        ",\n                          \"drone\": { \"acceleration\": 8000, \"strength\": 1000000, \"scrap\": 200000" + WeaponText + " }";

    /// <summary>What makes the fighters' tool a weapon.</summary>
    private const string GunText =
        ", \"weapon\": { \"bestRange\": 60000, \"farRange\": 120000, \"damage\": 1, \"fireTicks\": 4, \"turnSpeed\": 200000 }";

    private static MemoryContentFileSystem Valid() => ContentTree.WithFighters().Write(ContentTree.Strata, ContentTree.SwarmSite);

    private static MemoryContentFileSystem Broken(string find, string replace) => Valid().Edit(ContentTree.Strata, find, replace);

    /// <summary>The site with rocks among its drones, and a tool that both cuts and shoots for its bots.</summary>
    private static MemoryContentFileSystem WithRocks() =>
        Broken("\"field\": { ", $"\"field\": {{ {Sizes} {Places}")
            .Edit(ContentTree.Strata, "\"quantity\": 0", "\"quantity\": 4000")
            .Edit(ContentTree.Purposes, "[ \"enemy\", \"scrap\" ]", "[ \"enemy\", \"scrap\", \"rock\" ]")
            .Edit(ContentTree.Fittings, "\"cutsPerTick\": 0", "\"cutsPerTick\": 250");

    /// <summary>With a kind for its drones that declares nothing, so that naming it twice is the only fault.</summary>
    private static MemoryContentFileSystem Plain(MemoryContentFileSystem tree) => tree
        .Edit(ContentTree.Targets, "{ \"id\": \"strength\", \"label\": \"strength\", \"type\": \"number\", \"unit\": \"count\" }", "")
        .Edit(ContentTree.Programs, "{ \"sort\": \"strength\", \"order\": \"low\" }, ", "");

    private static string Messages(ContentLoadResult result) => string.Join("\n", result.Errors.Select(e => e.ToString()));

    private static void AssertOnlyError(MemoryContentFileSystem tree, string path, string file = ContentTree.Strata)
    {
        var result = tree.Load();
        Assert.That(result.Errors.Select(e => (e.File, e.Path)), Is.EqualTo(new[] { (file, path) }), Messages(result));
    }

    /// <summary>
    /// For a fault in a fitting. One that is refused leaves the basic set without it, and that the purpose without its set,
    /// each reported in its turn after the fault.
    /// </summary>
    private static void AssertFirstError(MemoryContentFileSystem tree, string path)
    {
        var result = tree.Load();
        Assert.That(result.Errors.Select(e => (e.File, e.Path)).FirstOrDefault(), Is.EqualTo((ContentTree.Fittings, path)), Messages(result));
    }

    [Test]
    public void ASwarmSite_LoadsItsRules()
    {
        var result = Valid().Load();

        Assert.That(Messages(result), Is.Empty);
        var site = result.Catalog!.Stratum(new StratumId("wreck"))!;
        Assert.That(site.Field!.Swarm, Is.EqualTo(SwarmVessel.Swarm));
        Assert.That((site.Field.HasRocks, site.Field.UnloadTicks, site.Field.WorkLimit), Is.EqualTo((false, 2L, 600L)));
        Assert.That(site.WorkTicks, Is.Null);
        Assert.That(result.Catalog.Fitting(new FittingId("gun"))!.Tool!.Weapon, Is.EqualTo(SwarmVessel.Weapon(60_000)));
        Assert.That(result.Catalog.Fitting(new FittingId("plate"))!.Strength, Is.EqualTo(1_000_000));
        Assert.That(result.Catalog.Fitting(new FittingId("drill"))!.Tool!.Weapon, Is.Null);
    }

    /// <summary>
    /// What the swarm thinks by is a thing the player may find one day and is told by nobody before (Decision 10), so it is in
    /// a list of its own and every list the player reads is built from the other.
    /// </summary>
    [Test]
    public void ASwarmsProgram_IsInNoListThePlayerReads()
    {
        var catalog = Valid().Load().Catalog!;
        var guard = catalog.SwarmProgram(SwarmVessel.Guard)!;

        Assert.That((guard.Label, guard.For), Is.EqualTo(("Guard", ProgramFor.OfPurpose(new PurposeId("combat")))));
        Assert.That(guard.Rules, Has.Count.EqualTo(3));
        Assert.That(catalog.Program(SwarmVessel.Guard), Is.Null);
        Assert.That(catalog.Programs.Select(p => p.Id), Has.None.EqualTo(SwarmVessel.Guard));
        Assert.That(catalog.FirstProgramFor(guard.For)!.Id, Is.EqualTo(new ProgramId("fighter")), "no new bot starts on it");
    }

    /// <summary>The spec's two programs, as a player would read them (Decisions 10 and 13, with the tactics of fighter programs spec, Decisions 18 and 19).</summary>
    [Test]
    public void TheWordsOfAFight_ReadAsTheSpecWritesThem()
    {
        var catalog = Valid().Load().Catalog!;

        Assert.That(RuleText.Lines(catalog.SwarmProgram(SwarmVessel.Guard)!, catalog).Select(l => l.Text), Is.EqualTo(new[]
        {
            "GUARD", "if this has no target", "  target = enemy", "    sort by strength low first", "    sort by distance low first",
            "FLY", "tactics = circle", "HOME", "if this has no target", "  return to craft",
        }));
        Assert.That(RuleText.Lines(catalog.Program(new ProgramId("fighter"))!, catalog).Select(l => l.Text), Is.EqualTo(new[]
        {
            "GO HOME", "if armour is < 30 %", "  tactics = retreat", "  exit", "if this cannot fire", "  tactics = retreat", "  exit",
            "FIGHT", "if this has no target", "  target = enemy", "    sort by distance low first",
            "GATHER", "if this has no target", "  target = scrap", "    sort by distance low first", "if cargo is >= 100 % full", "  return to craft",
        }));
        Assert.That(catalog.SwarmProgram(SwarmVessel.Guard)!.Rules.Select(r => r.Name), Is.EqualTo(SwarmVessel.GuardRules.Select(r => r.Name)));
        Assert.That(
            RuleText.Lines(catalog.Program(new ProgramId("fighter"))! with { Rules = SwarmVessel.FighterRules }, catalog).Select(l => l.Text),
            Is.EqualTo(RuleText.Lines(catalog.Program(new ProgramId("fighter"))!, catalog).Select(l => l.Text)), "the tests' own copy is this one");
    }

    private const string AimsTag = "{ \"id\": \"aims\", \"label\": \"aims\", \"type\": \"tag\", \"values\": [ \"this\", \"friend\", \"nobody\" ] }";

    private static MemoryContentFileSystem Aiming(string property) => Valid().Edit(
        ContentTree.Targets, "\"label\": \"Enemy\", \"properties\": [", $"\"label\": \"Enemy\", \"properties\": [ {property},");

    /// <summary>The engine answers one of three words, so a kind that lists others would have a program wait for a word that never comes.</summary>
    [TestCase("\"nobody\"", "\"noone\"")]
    [TestCase(", \"nobody\"", "")]
    [TestCase("\"type\": \"tag\", \"values\": [ \"this\", \"friend\", \"nobody\" ]", "\"type\": \"number\", \"unit\": \"count\"")]
    public void WhomADroneAimsAt_IsATagOfTheEnginesThreeWords(string find, string replace)
    {
        Assert.That(Messages(Aiming(AimsTag).Load()), Is.Empty);
        AssertOnlyError(Aiming(AimsTag.Replace(find, replace, StringComparison.Ordinal)), $"{Swarm}.kind");
    }

    [Test]
    public void AFieldMayHoldRocksAndASwarm()
    {
        var result = WithRocks().Load();

        Assert.That(Messages(result), Is.Empty);
        var field = result.Catalog!.Stratum(new StratumId("wreck"))!.Field!;
        Assert.That(field.HasRocks, Is.True);
        Assert.That((field.Kind.Value, field.LeastTotal, field.Swarm), Is.EqualTo(("rock", 4000L, SwarmVessel.Swarm)));
    }

    [TestCase("\"kind\": \"enemy\", ", "kind")]
    [TestCase("\"program\": \"guard\", ", "program")]
    [TestCase("\"distance\": 250000, ", "distance")]
    [TestCase("\"ring\": 120000, ", "ring")]
    [TestCase("\"fewest\": 3, ", "fewest")]
    [TestCase("\"most\": 5,", "most")]
    [TestCase("\"near\": 20000, ", "near")]
    [TestCase("\"far\": 40000, ", "far")]
    [TestCase("\"sprintTicks\": 3,", "sprintTicks")]
    [TestCase("\"scrapKind\": \"scrap\", ", "scrapKind")]
    [TestCase(DroneText, "drone")]
    [TestCase("\"acceleration\": 8000, ", "drone.acceleration")]
    [TestCase("\"strength\": 1000000, ", "drone.strength")]
    [TestCase("\"scrap\": 200000,", "drone.scrap")]
    [TestCase(WeaponText, "drone.weapon")]
    [TestCase("\"bestRange\": 40000, ", "drone.weapon.bestRange")]
    [TestCase("\"farRange\": 80000, ", "drone.weapon.farRange")]
    [TestCase("\"damage\": 1, ", "drone.weapon.damage")]
    [TestCase("\"fireTicks\": 4, ", "drone.weapon.fireTicks")]
    [TestCase(", \"turnSpeed\": 200000", "drone.weapon.turnSpeed")]
    public void EveryRuleOfASwarm_IsRequired(string written, string field) =>
        AssertOnlyError(Broken(written, ""), $"{Swarm}.{field}");

    /// <summary>Apart from the others, since a comma goes with it.</summary>
    [Test]
    public void HowFastScrapIsLoaded_IsRequired() => AssertOnlyError(Broken(", \"loadsPerTick\": 100000,", ","), $"{Swarm}.loadsPerTick");

    [TestCase("\"ring\": 120000", "\"ring\": 250000", "ring", TestName = "ARingThatReachesTheCraft_IsRefused")]
    [TestCase("\"far\": 40000", "\"far\": 120001", "far", TestName = "ADroneThatStandsOutsideItsRing_IsRefused")]
    [TestCase("\"near\": 20000", "\"near\": 40001", "near", TestName = "ANearPastTheFar_IsRefused")]
    [TestCase("\"fewest\": 3", "\"fewest\": 6", "fewest", TestName = "FewestDronesPastTheMost_IsRefused")]
    [TestCase("\"most\": 5", "\"most\": 33", "most", TestName = "MoreDronesThanATripCanWeigh_AreRefused")]
    [TestCase("\"distance\": 250000", "\"distance\": 500001", "distance", TestName = "AShipTooFarOut_IsRefused")]
    [TestCase("\"sprintTicks\": 3", "\"sprintTicks\": 3601", "sprintTicks", TestName = "ASprintOfMoreThanAnHour_IsRefused")]
    [TestCase("\"acceleration\": 8000", "\"acceleration\": 99", "drone.acceleration", TestName = "ADroneTooWeakToSteer_IsRefused")]
    [TestCase("\"acceleration\": 8000", "\"acceleration\": 500001", "drone.acceleration", TestName = "ADroneTooStrongToSteer_IsRefused")]
    [TestCase("\"bestRange\": 40000", "\"bestRange\": 500001", "drone.weapon.bestRange", TestName = "ARangeTooLongToCircleAt_IsRefused")]
    [TestCase("\"farRange\": 80000", "\"farRange\": 39999", "drone.weapon.farRange", TestName = "AFarRangeNearerThanTheBest_IsRefused")]
    [TestCase("\"damage\": 1,", "\"damage\": 0,", "drone.weapon.damage", TestName = "AWeaponThatDoesNothing_IsRefused")]
    [TestCase("\"damage\": 1,", "\"damage\": 1000000001,", "drone.weapon.damage", TestName = "ADamageThatWouldWrap_IsRefused")]
    [TestCase("\"fireTicks\": 4", "\"fireTicks\": 3601", "drone.weapon.fireTicks", TestName = "AWeaponSlowerThanAnHour_IsRefused")]
    [TestCase("\"turnSpeed\": 200000", "\"turnSpeed\": 10000001", "drone.weapon.turnSpeed", TestName = "AGunFasterThanAnyTarget_IsRefused")]
    [TestCase("\"strength\": 1000000", "\"strength\": 1000000001", "drone.strength", TestName = "AStrengthThatWouldWrap_IsRefused")]
    [TestCase("\"scrap\": 200000", "\"scrap\": 1500", "drone.scrap", TestName = "ScrapOfHalfAKilogram_IsRefused")]
    [TestCase("\"scrap\": 200000", "\"scrap\": 1000001000", "drone.scrap", TestName = "ScrapThatWouldWrap_IsRefused")]
    [TestCase("\"loadsPerTick\": 100000", "\"loadsPerTick\": 0", "loadsPerTick", TestName = "ScrapNobodyCouldLoad_IsRefused")]
    [TestCase("\"scrapKind\": \"scrap\"", "\"scrapKind\": \"ghost\"", "scrapKind", TestName = "ScrapOfNoKnownKind_IsRefused")]
    [TestCase("\"kind\": \"enemy\"", "\"kind\": \"ghost\"", "kind", TestName = "ASwarmOfNoKnownKind_IsRefused")]
    [TestCase("\"program\": \"guard\"", "\"program\": \"ghost\"", "program", TestName = "ASwarmWithNoSuchProgram_IsRefused")]
    [TestCase("\"program\": \"guard\"", "\"program\": \"basic\"", "program", TestName = "ASwarmOnAProgramOfTheLibrary_IsRefused")]
    public void ASwarmNoTripCouldFly_IsRefused(string find, string replace, string field) =>
        AssertOnlyError(Broken(find, replace), $"{Swarm}.{field}");

    /// <summary>
    /// A bot sent there with it would never lose it. Asked for at the fitting, since that is where it is missing, and only of what
    /// such a bot may carry: the miner's drill, which no fighter takes, has none in this tree.
    /// </summary>
    [Test]
    public void AStrength_IsAskedOfWhatAFighterMayCarry_AndOfNothingElse()
    {
        AssertOnlyError(
            Valid().Edit(ContentTree.Fittings, "\"energy\": 1, \"strength\": 1000000 }", "\"energy\": 1 }"),
            "fittings[1].strength", ContentTree.Fittings);
        AssertOnlyError(
            Valid().Edit(ContentTree.Fittings, "\"strength\": 1000000, \"tool\"", "\"tool\""),
            "fittings[0].strength", ContentTree.Fittings);
        Assert.That(Valid().Load().Catalog!.Fitting(new FittingId("drill"))!.Strength, Is.Null);

        var peaceful = Valid().Edit(ContentTree.Fittings, "\"energy\": 1, \"strength\": 1000000 }", "\"energy\": 1 }")
            .Write(ContentTree.Strata, ContentTree.FieldSite).Load();
        Assert.That(Messages(peaceful), Is.Empty, "and of none where nobody shoots");
    }

    [TestCase("0")]
    [TestCase("1000000001")]
    public void AFittingsStrength_IsHeldToWhatADamageCanReach(string strength) => AssertFirstError(
        Valid().Edit(ContentTree.Fittings, "\"strength\": 1000000, \"tool\"", $"\"strength\": {strength}, \"tool\""),
        "fittings[0].strength");

    /// <summary>One trip lands one item. Were it another, the scrap of a fight would land as metal ore.</summary>
    [Test]
    public void ScrapThatIsNotTheSitesYield_IsRefused()
    {
        AssertOnlyError(Broken("\"item\": \"ore\"", "\"item\": \"alloy\""), "strata[0].yields");
        AssertOnlyError(WithRocks().Edit(ContentTree.Strata, "\"item\": \"ore\"", "\"item\": \"alloy\""), "strata[0].yields");

        var none = Broken("\"item\": \"ore\"", "\"item\": \"alloy\"").Edit(ContentTree.Strata, "\"scrap\": 200000", "\"scrap\": 0").Load();
        Assert.That(Messages(none), Is.Empty, "drones that leave none ask for nothing");
    }

    [Test]
    public void ScrapOfTheRocksKind_OrTheDrones_IsRefused()
    {
        AssertOnlyError(WithRocks().Edit(ContentTree.Strata, "\"scrapKind\": \"scrap\"", "\"scrapKind\": \"rock\""), $"{Swarm}.scrapKind");
        AssertOnlyError(Plain(Valid()).Edit(ContentTree.Strata, "\"scrapKind\": \"scrap\"", "\"scrapKind\": \"enemy\""), $"{Swarm}.scrapKind");
    }

    /// <summary>A program may ask any property its kind declares, and a flier with no value for one could never be picked by it.</summary>
    [Test]
    public void AKindThatDeclaresWhatNoFlierCarries_IsRefused() => AssertOnlyError(
        Valid().Edit(
            ContentTree.Targets, "[ { \"id\": \"strength\"",
            "[ { \"id\": \"mood\", \"label\": \"mood\", \"type\": \"number\", \"unit\": \"count\" }, { \"id\": \"strength\""),
        $"{Swarm}.kind");

    /// <summary>One word for both would leave a program that says it with no way to tell a rock from a drone.</summary>
    [Test]
    public void ASwarmOfTheRocksOwnKind_IsRefused() => AssertOnlyError(
        Plain(WithRocks()).Edit(ContentTree.Strata, "\"kind\": \"rock\"", "\"kind\": \"enemy\""),
        $"{Swarm}.kind");

    [Test]
    public void ASwarmItsBotsCannotTarget_IsRefused() => AssertOnlyError(
        WithRocks().Edit(ContentTree.Purposes, "[ \"enemy\", \"scrap\", \"rock\" ]", "[ \"rock\" ]")
            .Edit(ContentTree.Programs, "\"target\": \"enemy\"", "\"target\": \"rock\"").Edit(ContentTree.Programs, "\"target\": \"scrap\"", "\"target\": \"rock\"")
            .Edit(ContentTree.Programs, "\"sort\": \"strength\"", "\"sort\": \"load\""),
        "strata[0].purpose");

    /// <summary>No program could name it, so it would lie there, with a pad's room kept for it and a crew that won standing over it.</summary>
    [Test]
    public void ScrapItsBotsCannotTarget_IsRefused()
    {
        MemoryContentFileSystem Untargeted() => Valid().Edit(ContentTree.Purposes, "[ \"enemy\", \"scrap\" ]", "[ \"enemy\" ]")
            .Edit(ContentTree.Programs, "\"target\": \"scrap\"", "\"target\": \"enemy\"");

        AssertOnlyError(Untargeted(), "strata[0].purpose");
        Assert.That(Messages(Untargeted().Edit(ContentTree.Strata, "\"scrap\": 200000", "\"scrap\": 0").Load()), Is.Empty, "drones that leave none ask for nothing");
    }

    [Test]
    public void ASwarmsProgram_ForOtherWorkThanTheSites_IsRefused() => AssertOnlyError(
        ContentTree.WithoutTactics(Valid()).Edit(ContentTree.Programs, "\"label\": \"Guard\", \"for\": \"combat\"", "\"label\": \"Guard\", \"for\": \"mining\"")
            .Edit(ContentTree.Programs, "\"target\": \"enemy\", \"stages\": [\n", "\"target\": \"rock\", \"stages\": [\n")
            .Edit(ContentTree.Programs, "\"sort\": \"strength\"", "\"sort\": \"load\""),
        $"{Swarm}.program");

    [Test]
    public void ASwarmsProgram_IsCheckedAsAnyOther() => AssertOnlyError(
        Valid().Edit(ContentTree.Programs, "\"sort\": \"strength\"", "\"sort\": \"mood\""),
        "swarmPrograms[0].rules[0].body[0].then[0].stages[0].sort", ContentTree.Programs);

    /// <summary>A find will move the program into the library one day, where a second of its name could not be told from it.</summary>
    [Test]
    public void AnIdInBothListsOfPrograms_IsRefused() => AssertOnlyError(
        Valid().Edit(ContentTree.Programs, "\"id\": \"guard\"", "\"id\": \"empty\"").Edit(ContentTree.Strata, "\"program\": \"guard\"", "\"program\": \"empty\""),
        "swarmPrograms[0].id", ContentTree.Programs);

    /// <summary>With no range to circle at, its bot could not be flown at all.</summary>
    [Test]
    public void ASwarmSite_WhoseToolIsNoWeapon_IsRefused() => AssertOnlyError(
        ContentTree.WithoutTactics(WithRocks()).Edit(ContentTree.Fittings, GunText, ""), "strata[0].purpose");

    /// <summary>It would stand at a rock to the work limit and take nothing, whether or not there are drones about.</summary>
    [Test]
    public void AFieldWithRocks_WhoseToolCutsNothing_IsRefused()
    {
        AssertOnlyError(WithRocks().Edit(ContentTree.Fittings, "\"purpose\": \"combat\", \"cutsPerTick\": 250", "\"purpose\": \"combat\", \"cutsPerTick\": 0"), "strata[0].purpose");
        AssertOnlyError(
            ContentTree.WithFighters().Write(ContentTree.Strata, ContentTree.FieldSite)
                .Edit(ContentTree.Strata, "\"purpose\": \"mining\"", "\"purpose\": \"combat\"")
                .Edit(ContentTree.Purposes, "[ \"enemy\", \"scrap\" ]", "[ \"enemy\", \"scrap\", \"rock\" ]"),
            "strata[0].purpose");
    }

    [Test]
    public void ATool_ThatNeitherCutsNorShoots_IsRefused_WhereItsPurposeHasTargets() => AssertFirstError(
        Valid().Edit(ContentTree.Fittings, GunText, "").Write(ContentTree.Strata, """{ "strata": [] }"""),
        "fittings[0].tool.cutsPerTick");

    [TestCase("0")]
    [TestCase("500001")]
    public void AWeaponsRange_IsHeldToWhatAFlierCanCircleAt(string range) => AssertFirstError(
        Valid().Edit(ContentTree.Fittings, "\"bestRange\": 60000", $"\"bestRange\": {range}"),
        "fittings[0].tool.weapon.bestRange");

    /// <summary>One number of the rocks left in is a field of rocks with the rest forgotten, and says so for each.</summary>
    [Test]
    public void AFieldWithSomeOfItsRockNumbers_IsAskedForTheRest()
    {
        var result = Broken("\"field\": { ", "\"field\": { \"kind\": \"rock\", ").Edit(ContentTree.Purposes, "[ \"enemy\", \"scrap\" ]", "[ \"enemy\", \"rock\" ]").Load();

        Assert.That(result.Errors.Select(e => e.Path), Is.SupersetOf(new[] { $"{Field}.sizes", $"{Field}.leastTotal", $"{Field}.stand" }), Messages(result));
    }

    [Test]
    public void AFieldWithNeitherRocksNorASwarm_IsRefused()
    {
        var result = ContentTree.WithMiners().Write(ContentTree.Strata, ContentTree.FieldSite)
            .Edit(ContentTree.Strata, Sizes, "").Edit(ContentTree.Strata, Places, "").Load();

        Assert.That(result.Errors.Select(e => e.Path), Does.Contain($"{Field}.kind").And.Contain($"{Field}.sizes"), Messages(result));
    }

    /// <summary>What a fight brings home is what falls in it, and an amount written here would make a miner of a fighter.</summary>
    [Test]
    public void AFieldWithoutRocks_YieldsNothing() => AssertOnlyError(Broken("\"quantity\": 0", "\"quantity\": 1000"), "strata[0].yields");

    /// <summary>The allowance is a swarm's alone: a yield of nothing anywhere else is still a number somebody forgot.</summary>
    [Test]
    public void AYieldOfNothing_IsRefused_WhereThereAreRocks() => AssertOnlyError(
        WithRocks().Edit(ContentTree.Strata, "\"quantity\": 4000", "\"quantity\": 0"), "strata[0].yields[0].quantity");
}
