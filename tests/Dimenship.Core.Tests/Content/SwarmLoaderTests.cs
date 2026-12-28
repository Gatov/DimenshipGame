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
    private const string Rocks =
        "\"kind\": \"rock\", \"sizes\": [ 1000, 2000, 3000 ], \"leastTotal\": 4000, \"fewest\": 2, \"most\": 3, " +
        "\"near\": 40000, \"far\": 75000, \"side\": 20000, \"gap\": 34000, \"stand\": 20000, ";

    private static MemoryContentFileSystem Valid() => ContentTree.WithFighters().Write(ContentTree.Strata, ContentTree.SwarmSite);

    private static MemoryContentFileSystem Broken(string find, string replace) => Valid().Edit(ContentTree.Strata, find, replace);

    /// <summary>The site with rocks among its drones, and a tool that both cuts and shoots for its bots.</summary>
    private static MemoryContentFileSystem WithRocks() =>
        Broken("\"field\": { ", $"\"field\": {{ {Rocks}")
            .Edit(ContentTree.Strata, "\"quantity\": 0", "\"quantity\": 4000")
            .Edit(ContentTree.Purposes, "[ \"enemy\" ]", "[ \"enemy\", \"rock\" ]")
            .Edit(ContentTree.Fittings, "\"cutsPerTick\": 0", "\"cutsPerTick\": 250");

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
        Assert.That(result.Catalog.Fitting(new FittingId("gun"))!.Tool!.Weapon, Is.EqualTo(new WeaponPart(60_000)));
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
        Assert.That(guard.Rules, Has.Count.EqualTo(2));
        Assert.That(catalog.Program(SwarmVessel.Guard), Is.Null);
        Assert.That(catalog.Programs.Select(p => p.Id), Has.None.EqualTo(SwarmVessel.Guard));
        Assert.That(catalog.FirstProgramFor(guard.For), Is.Null, "no new bot starts on it");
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
    [TestCase(",\n                       \"drone\": { \"acceleration\": 8000, \"weapon\": { \"bestRange\": 40000 } }", "drone")]
    [TestCase("\"acceleration\": 8000, ", "drone.acceleration")]
    [TestCase(", \"weapon\": { \"bestRange\": 40000 }", "drone.weapon")]
    [TestCase("\"bestRange\": 40000", "drone.weapon.bestRange")]
    public void EveryRuleOfASwarm_IsRequired(string written, string field)
    {
        // The drone is the last of the block, so the comma before it goes with it.
        var tree = field == "drone"
            ? Broken("\"sprintTicks\": 3,", "\"sprintTicks\": 3").Edit(ContentTree.Strata, "\"drone\": { \"acceleration\": 8000, \"weapon\": { \"bestRange\": 40000 } }", "")
            : Broken(written, "");
        AssertOnlyError(tree, $"{Swarm}.{field}");
    }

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
    [TestCase("\"kind\": \"enemy\"", "\"kind\": \"ghost\"", "kind", TestName = "ASwarmOfNoKnownKind_IsRefused")]
    [TestCase("\"program\": \"guard\"", "\"program\": \"ghost\"", "program", TestName = "ASwarmWithNoSuchProgram_IsRefused")]
    [TestCase("\"program\": \"guard\"", "\"program\": \"basic\"", "program", TestName = "ASwarmOnAProgramOfTheLibrary_IsRefused")]
    public void ASwarmNoTripCouldFly_IsRefused(string find, string replace, string field) =>
        AssertOnlyError(Broken(find, replace), $"{Swarm}.{field}");

    /// <summary>A program may ask any property its kind declares, and a flier with no value for one could never be picked by it.</summary>
    [Test]
    public void AKindThatDeclaresWhatNoFlierCarries_IsRefused() => AssertOnlyError(
        Valid().Edit(
            ContentTree.Targets, "\"label\": \"Enemy\", \"properties\": []",
            "\"label\": \"Enemy\", \"properties\": [ { \"id\": \"mood\", \"label\": \"mood\", \"type\": \"number\", \"unit\": \"count\" } ]"),
        $"{Swarm}.kind");

    /// <summary>One word for both would leave a program that says it with no way to tell a rock from a drone.</summary>
    [Test]
    public void ASwarmOfTheRocksOwnKind_IsRefused() => AssertOnlyError(
        WithRocks().Edit(ContentTree.Strata, "\"kind\": \"rock\"", "\"kind\": \"enemy\""),
        $"{Swarm}.kind");

    [Test]
    public void ASwarmItsBotsCannotTarget_IsRefused() => AssertOnlyError(
        WithRocks().Edit(ContentTree.Purposes, "[ \"enemy\", \"rock\" ]", "[ \"rock\" ]")
            .Edit(ContentTree.Programs, "\"target\": \"enemy\"", "\"target\": \"rock\""),
        "strata[0].purpose");

    [Test]
    public void ASwarmsProgram_ForOtherWorkThanTheSites_IsRefused() => AssertOnlyError(
        Valid().Edit(ContentTree.Programs, "\"for\": \"combat\"", "\"for\": \"mining\"").Edit(ContentTree.Programs, "\"target\": \"enemy\"", "\"target\": \"rock\""),
        $"{Swarm}.program");

    [Test]
    public void ASwarmsProgram_IsCheckedAsAnyOther() => AssertOnlyError(
        Valid().Edit(ContentTree.Programs, "\"sort\": \"distance\"", "\"sort\": \"mood\""),
        "swarmPrograms[0].rules[0].body[0].then[0].stages[0].sort", ContentTree.Programs);

    /// <summary>A find will move the program into the library one day, where a second of its name could not be told from it.</summary>
    [Test]
    public void AnIdInBothListsOfPrograms_IsRefused() => AssertOnlyError(
        Valid().Edit(ContentTree.Programs, "\"id\": \"guard\"", "\"id\": \"empty\"").Edit(ContentTree.Strata, "\"program\": \"guard\"", "\"program\": \"empty\""),
        "swarmPrograms[0].id", ContentTree.Programs);

    /// <summary>With no range to circle at, its bot could not be flown at all.</summary>
    [Test]
    public void ASwarmSite_WhoseToolIsNoWeapon_IsRefused() => AssertOnlyError(
        WithRocks().Edit(ContentTree.Fittings, ", \"weapon\": { \"bestRange\": 60000 }", ""), "strata[0].purpose");

    /// <summary>It would stand at a rock to the work limit and take nothing, whether or not there are drones about.</summary>
    [Test]
    public void AFieldWithRocks_WhoseToolCutsNothing_IsRefused()
    {
        AssertOnlyError(WithRocks().Edit(ContentTree.Fittings, "\"cutsPerTick\": 250, \"weapon\"", "\"cutsPerTick\": 0, \"weapon\""), "strata[0].purpose");
        AssertOnlyError(
            ContentTree.WithFighters().Write(ContentTree.Strata, ContentTree.FieldSite)
                .Edit(ContentTree.Strata, "\"purpose\": \"mining\"", "\"purpose\": \"combat\"")
                .Edit(ContentTree.Purposes, "[ \"enemy\" ]", "[ \"enemy\", \"rock\" ]"),
            "strata[0].purpose");
    }

    [Test]
    public void ATool_ThatNeitherCutsNorShoots_IsRefused_WhereItsPurposeHasTargets() => AssertFirstError(
        Valid().Edit(ContentTree.Fittings, ", \"weapon\": { \"bestRange\": 60000 }", "").Write(ContentTree.Strata, """{ "strata": [] }"""),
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
        var result = Broken("\"field\": { ", "\"field\": { \"kind\": \"rock\", ").Edit(ContentTree.Purposes, "[ \"enemy\" ]", "[ \"enemy\", \"rock\" ]").Load();

        Assert.That(result.Errors.Select(e => e.Path), Is.SupersetOf(new[] { $"{Field}.sizes", $"{Field}.leastTotal", $"{Field}.stand" }), Messages(result));
    }

    [Test]
    public void AFieldWithNeitherRocksNorASwarm_IsRefused()
    {
        var result = ContentTree.WithMiners().Write(ContentTree.Strata, ContentTree.FieldSite.Replace(Rocks.TrimEnd(), string.Empty)
            .Replace("\"kind\": \"rock\", \"sizes\": [ 1000, 2000, 3000 ], \"leastTotal\": 4000, \"fewest\": 2, \"most\": 3,", string.Empty)
            .Replace("\"near\": 40000, \"far\": 75000, \"side\": 20000, \"gap\": 34000, \"stand\": 20000, ", string.Empty)).Load();

        Assert.That(result.Errors.Select(e => e.Path), Does.Contain($"{Field}.kind").And.Contain($"{Field}.sizes"), Messages(result));
    }

    /// <summary>Nothing comes home from drones alone yet, and an amount written here would be room kept for nothing.</summary>
    [Test]
    public void AFieldWithoutRocks_YieldsNothing() => AssertOnlyError(Broken("\"quantity\": 0", "\"quantity\": 1000"), "strata[0].yields");

    /// <summary>The allowance is a swarm's alone: a yield of nothing anywhere else is still a number somebody forgot.</summary>
    [Test]
    public void AYieldOfNothing_IsRefused_WhereThereAreRocks() => AssertOnlyError(
        WithRocks().Edit(ContentTree.Strata, "\"quantity\": 4000", "\"quantity\": 0"), "strata[0].yields[0].quantity");

    /// <summary>Nothing of a fight ships yet (step 5 of the spec), so no shipped screen has met one.</summary>
    [Test]
    public void TheShippedContent_HasNoSwarm_NoWeapon_AndNoSwarmProgram()
    {
        Assert.That(Shipped.Catalog.Strata.Select(s => s.Field?.Swarm), Is.All.Null);
        Assert.That(Shipped.Catalog.Fittings.Select(f => f.Tool?.Weapon), Is.All.Null);
        Assert.That(Shipped.Catalog.SwarmPrograms, Is.Empty);
    }
}
