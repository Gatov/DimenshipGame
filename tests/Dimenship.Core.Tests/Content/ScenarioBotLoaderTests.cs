using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The bots a scenario opens with (bot equipment spec, Decision 8): each an entry of its own that says what is fitted, since
/// stock says how many and never which. The tree is <see cref="HangarLoaderTests.Tree"/> with a bot of one tool socket, a
/// purpose with a basic set for it, a purpose with none, and a thruster no socket takes. Each refusal breaks one thing.
/// </summary>
public class ScenarioBotLoaderTests
{
    private const string Digger = """{ "hangar": "hangar", "frame": "digger", "purpose": "mining" }""";

    private static readonly BotBuild Fitted = new(new ItemId("digger"), new SocketFitting[] { new("tool", new FittingId("drill")) });

    private static MemoryContentFileSystem Tree(params string[] bots) =>
        HangarLoaderTests.Tree()
            .Edit(ContentTree.Items, "\"holdCapacity\": 1000000, \"bot\": false, \"unit\": \"kg\"", "\"holdCapacity\": 1000000, \"bot\": false, \"unit\": \"kg\", \"scrap\": true")
            .Edit(ContentTree.Items, ContentTree.AlloyItem, $$"""
                {{ContentTree.AlloyItem}},
                { "id": "digger", "label": "Digger", "holdCapacity": 100000, "bot": true, "unit": "count", {{ContentTree.Frame('D')}} },
                { "id": "rover", "label": "Rover", "holdCapacity": 100000, "bot": true, "unit": "count", {{ContentTree.Frame('R')}} }
                """)
            .Write(ContentTree.Fittings, """
                { "fittings": [
                    { "id": "drill", "label": "Drill", "kind": "tool", "volume": 100, "mass": 100, "power": 0, "cost": [],
                      "energy": 1, "tool": { "purpose": "mining", "cutsPerTick": 250 } },
                    { "id": "tank", "label": "Tank", "kind": "tool", "volume": 1001, "mass": 100, "power": 0, "cost": [],
                      "energy": 1, "tool": { "purpose": "mining", "cutsPerTick": 250 } },
                    { "id": "jet", "label": "Jet", "kind": "thruster", "volume": 100, "mass": 100, "power": 0, "cost": [],
                      "energy": 1, "thruster": { "force": 1000, "turnTicks": 1 } }
                ] }
                """)
            .Write(ContentTree.Purposes, """
                { "purposes": [
                    { "id": "mining", "label": "Mining rocks", "letter": "M", "targets": [ "rock" ],
                      "basicSets": [ { "frame": "digger", "fittings": [ { "socket": "tool", "fitting": "drill" } ] } ] }
                ] }
                """)
            .Edit(ContentTree.Scenario, "\"sinks\":", $"\"bots\": [ {string.Join(", ", bots)} ],\n  \"sinks\":");

    private static string Report(ContentLoadResult result) => string.Join("\n", result.Errors.Select(e => e.ToString()));

    private static void AssertOnlyError(MemoryContentFileSystem tree, string path, string says)
    {
        var result = tree.Load();

        Assert.That(result.Errors.Select(e => (e.File, e.Path)), Is.EqualTo(new[] { (ContentTree.Scenario, path) }), Report(result));
        Assert.That(result.Errors.Single().Message, Does.Contain(says));
    }

    [Test]
    public void ABotOfABasicSet_AndOneOfItsOwnFittings_Load_AndAreAboardFromTheStart()
    {
        var result = Tree(
            Digger,
            """{ "hangar": "hangar", "frame": "rover", "fittings": { "tool": "drill" } }""",
            """{ "hangar": "hangar", "frame": "digger", "fittings": {} }""").Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        var scenario = result.Scenarios.Single();
        var hangar = new StorageId("hangar");
        Assert.That(scenario.Bots, Is.EqualTo(new[]
        {
            new ScenarioBot(hangar, Fitted),
            new ScenarioBot(hangar, Fitted with { Frame = new ItemId("rover") }),
            new ScenarioBot(hangar, BotBuilds.Empty(result.Catalog!, new ItemId("digger"))),
        }));

        var state = SimulationEngine.NewGame(result.Catalog!, scenario).State;
        Assert.That(state.Bots.Bots.Select(b => b.Build), Is.EqualTo(scenario.Bots.Select(b => b.Build)), "in the scenario's order");
        Assert.That(state.Vessel.Storages.Single(s => s.Id == hangar).WholeUnitsOf(new ItemId("digger")), Is.EqualTo(2));
    }

    /// <summary>In the hold, where no bot is accepted, as in the hangar, where one is.</summary>
    [TestCase("\"initial\": [ { \"item\": \"ore\", \"quantity\": 1000 } ]", "storages[2].initial[0].item")]
    [TestCase("\"nameOverride\": \"Hangar\",\n      \"initial\": []", "storages[1].initial[0].item")]
    public void ABotInAStoragesOpeningStock_IsRefused(string find, string path) =>
        AssertOnlyError(
            Tree().Edit(ContentTree.Scenario, find, find[..find.IndexOf('[')] + "[ { \"item\": \"digger\", \"quantity\": 1000 } ]"),
            path, "'digger' is a bot");

    /// <summary>A hangar is a crew room and takes bots only, so goods opening in one would sit where no line takes them home.</summary>
    [Test]
    public void GoodsInAHangarsOpeningStock_AreRefused() =>
        AssertOnlyError(
            Tree().Edit(
                ContentTree.Scenario,
                "\"nameOverride\": \"Hangar\",\n      \"initial\": []",
                "\"nameOverride\": \"Hangar\",\n      \"initial\": [ { \"item\": \"ore\", \"quantity\": 1000 } ]"),
            "storages[1].initial", "does not accept 'ore'");

    [TestCase("""{ "hangar": "hangar", "frame": "digger" }""")]
    [TestCase("""{ "hangar": "hangar", "frame": "digger", "purpose": "mining", "fittings": { "tool": "drill" } }""")]
    public void ABotNamingNeitherAPurposeNorFittings_OrBoth_IsRefused(string bot) => AssertOnlyError(Tree(bot), "bots[0]", "not both");

    [Test]
    public void APurposeWithNoSetForTheFrame_OrThatIsNone_IsRefused()
    {
        AssertOnlyError(Tree(Digger, Digger.Replace("digger", "rover")), "bots[1].purpose", "'mining' has no basic set for 'rover'");
        AssertOnlyError(Tree(Digger.Replace("mining", "digging")), "bots[0].purpose", "no purpose 'digging'");
    }

    [TestCase("\"nose\": \"drill\"", "bots[0].fittings.nose", "no socket 'nose'")]
    [TestCase("\"tool\": \"lens\"", "bots[0].fittings.tool", "no fitting 'lens'")]
    [TestCase("\"tool\": \"jet\"", "bots[0].fittings", "Jet")]
    [TestCase("\"tool\": \"tank\"", "bots[0].fittings", "kg")]
    public void ABuildWithAFault_IsRefused(string fitting, string path, string says) =>
        AssertOnlyError(Tree($$"""{ "hangar": "hangar", "frame": "digger", "fittings": { {{fitting}} } }"""), path, says);

    [Test]
    public void ABotInNoHangar_IsRefused()
    {
        AssertOnlyError(Tree("""{ "frame": "digger", "purpose": "mining" }"""), "bots[0].hangar", "is required");
        AssertOnlyError(Tree(Digger.Replace("\"hangar\": \"hangar\"", "\"hangar\": \"hold\"")), "bots[0].hangar", "'hold' is no dock's hangar");
    }

    [Test]
    public void AFrameThatIsNone_IsRefused() => AssertOnlyError(Tree(Digger.Replace("digger", "alloy")), "bots[0].frame", "'alloy' is no frame");

    /// <summary>The hangar is 30 permille of the frame's 100, which is three, and the fourth is said once.</summary>
    [Test]
    public void MoreBotsThanTheHangarHolds_AreRefused()
    {
        Assert.That(Tree(Digger, Digger, Digger).Load().Errors, Is.Empty);
        AssertOnlyError(Tree(Digger, Digger, Digger, Digger, Digger), "bots[3]", "at most 3 bots");
    }

    private const string Based = "scenarios/based.json";

    /// <summary>The tree with a second scenario on the vessel of the first, which opens with <paramref name="aboard"/>.</summary>
    private static MemoryContentFileSystem WithBased(string fields, params string[] aboard) =>
        Tree(aboard)
            .Edit(ContentTree.Manifest, "\"scenarios\": [ \"vessel.json\" ]", "\"scenarios\": [ \"vessel.json\", \"based.json\" ]")
            .Write(Based, $"{{ \"id\": \"based\", \"label\": \"Based\", \"basedOn\": \"vessel\"{fields} }}");

    private static Scenario Load(MemoryContentFileSystem tree, string id)
    {
        var result = tree.Load();
        Assert.That(result.Errors, Is.Empty, Report(result));
        return result.Scenarios.Single(s => s.Id == id);
    }

    private static void AssertBasedRefused(string fields, string path, string says)
    {
        var result = WithBased(fields).Load();

        Assert.That(result.Errors.Select(e => (e.File, e.Path)), Is.EqualTo(new[] { (Based, path) }), Report(result));
        Assert.That(result.Errors.Single().Message, Does.Contain(says));
    }

    /// <summary>A campaign's bots are its own: read into the vessel it takes, they would stand in the Sandbox's hangar too.</summary>
    [Test]
    public void BotsBesideBasedOn_AreAboardThatScenario_AndNotItsBase()
    {
        var tree = WithBased($", \"bots\": [ {Digger} ]");

        Assert.That(Load(tree, "based").Bots, Is.EqualTo(new[] { new ScenarioBot(new StorageId("hangar"), Fitted) }));
        Assert.That(Load(tree, "vessel").Bots, Is.Empty);
    }

    [Test]
    public void ABasedScenarioWithNoBots_KeepsItsBases_AndOneWithItsOwnReplacesThem()
    {
        Assert.That(Load(WithBased("", Digger, Digger), "based").Bots, Has.Count.EqualTo(2));
        Assert.That(Load(WithBased($", \"bots\": [ {Digger} ]", Digger, Digger), "based").Bots, Has.Count.EqualTo(1));
        Assert.That(Load(WithBased(", \"bots\": []", Digger), "based").Bots, Is.Empty);
    }

    [Test]
    public void ABotBesideBasedOn_IsHeldToTheBasesHangar()
    {
        AssertBasedRefused($", \"bots\": [ {Digger.Replace("\"hangar\": \"hangar\"", "\"hangar\": \"hold\"")} ]", "bots[0].hangar", "'hold' is no dock's hangar");
        AssertBasedRefused($", \"bots\": [ {string.Join(", ", Enumerable.Repeat(Digger, 5))} ]", "bots[3]", "at most 3 bots");
    }

    [Test]
    public void AStartSeed_IsTheScenariosOwn_OnAVesselOfItsOwnOrBased()
    {
        var tree = WithBased(", \"startSeed\": 91").Edit(ContentTree.Scenario, "\"sinks\":", "\"startSeed\": 7,\n  \"sinks\":");

        Assert.That(Load(tree, "vessel").StartSeed, Is.EqualTo(7ul));
        Assert.That(Load(tree, "based").StartSeed, Is.EqualTo(91ul));
        Assert.That(Load(WithBased(""), "based").StartSeed, Is.Null);
    }

    [TestCase("0")]
    [TestCase("-3")]
    public void AStartSeedOfZeroOrLess_IsRefused(string seed) => AssertBasedRefused($", \"startSeed\": {seed}", "startSeed", "has to be positive");
}
