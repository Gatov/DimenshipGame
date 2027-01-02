using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The rules the loader holds frames, fittings and purposes to (bot equipment spec, Decision 1). Each refusal starts from a
/// tree that loads clean and breaks one thing.
/// </summary>
public class BotPartsLoaderTests
{
    private const string Frame = "items[1].frame";

    /// <summary>
    /// The tree with a bot of three sockets and ore the Scrap, a fitting for each socket, one purpose and its basic set,
    /// and a counted part nothing weighs.
    /// </summary>
    private static MemoryContentFileSystem Valid() => ContentTree.Valid()
        .Write(ContentTree.Items, """
            {
              "items": [
                { "id": "ore", "label": "Ore", "holdCapacity": 1000000, "bot": false, "unit": "kg", "scrap": true },
                { "id": "digger", "label": "Digger", "holdCapacity": 500000, "bot": true, "unit": "count",
                  "frame": { "letter": "A", "size": "large", "volume": 5000, "mass": 2000, "power": 10, "cost": [ { "item": "ore", "quantity": 100 } ],
                             "energy": 1, "sockets": [ { "name": "nose", "kind": "tool" }, { "name": "tail", "kind": "thruster" }, { "name": "belly", "kind": "power" } ] } },
                { "id": "part", "label": "Part", "holdCapacity": 500000, "bot": false, "unit": "count" },
                { "id": "alloy", "label": "Alloy", "holdCapacity": 500000, "bot": false, "unit": "kg" }
              ]
            }
            """)
        .Write(ContentTree.Fittings, """
            { "fittings": [
                { "id": "drill", "label": "Drill", "kind": "tool", "volume": 1000, "mass": 500, "power": -20, "cost": [ { "item": "ore", "quantity": 40 } ],
                  "energy": 90, "tool": { "purpose": "digging", "cutsPerTick": 250 } },
                { "id": "jet", "label": "Jet", "kind": "thruster", "volume": 1100, "mass": 600, "power": -30, "cost": [],
                  "energy": 60, "thruster": { "force": 7000, "turnTicks": 3 } },
                { "id": "cell", "label": "Cell", "kind": "power", "volume": 1200, "mass": 700, "power": 80, "cost": [],
                  "energy": 1 }
            ] }
            """)
        .Write(ContentTree.Purposes, """
            { "purposes": [
                { "id": "digging", "label": "Digging", "letter": "D", "targets": [ "rock" ], "basicSets": [
                    { "frame": "digger", "fittings": [ { "socket": "belly", "fitting": "cell" }, { "socket": "nose", "fitting": "drill" } ] } ] }
            ] }
            """);

    private static string Report(ContentLoadResult result) => string.Join("\n", result.Errors.Select(e => e.ToString()));

    /// <summary>One thing is said at the place that is wrong. What names a refused part may say it is missing, elsewhere.</summary>
    private static void AssertRefused(MemoryContentFileSystem tree, string file, string path, string says)
    {
        var result = tree.Load();

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.Count(e => e.File == file && e.Path == path && e.Message.Contains(says)), Is.EqualTo(1), Report(result));
        Assert.That(result.Errors.Count(e => e.File == file), Is.EqualTo(1), Report(result));
    }

    private static void AssertItemRefused(string find, string replace, string path, string says) =>
        AssertRefused(Valid().Edit(ContentTree.Items, find, replace), ContentTree.Items, path, says);

    private static void AssertFittingRefused(string find, string replace, string path, string says) =>
        AssertRefused(Valid().Edit(ContentTree.Fittings, find, replace), ContentTree.Fittings, path, says);

    private static void AssertPurposeRefused(string find, string replace, string path, string says) =>
        AssertRefused(Valid().Edit(ContentTree.Purposes, find, replace), ContentTree.Purposes, path, says);

    [Test]
    public void FramesFittingsAndPurposes_Load()
    {
        var result = Valid().Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        var catalog = result.Catalog!;
        var frame = catalog.Item(new("digger"))!.Frame!;
        Assert.That((frame.Letter, frame.Volume, frame.Mass, frame.Power, frame.Energy),
            Is.EqualTo(('A', 5000L, 2000L, 10L, new EnergyAmount(1))));
        Assert.That(frame.Cost, Is.EqualTo(new[] { new ItemAmount(new("ore"), 100) }));
        Assert.That(frame.Sockets, Is.EqualTo(new[]
        {
            new SocketDefinition("nose", SocketKind.Tool), new SocketDefinition("tail", SocketKind.Thruster), new SocketDefinition("belly", SocketKind.Power),
        }));
        Assert.That(catalog.Item(new("ore"))!.Frame, Is.Null);

        Assert.That(catalog.Fittings.Select(f => f.Id.Value), Is.EqualTo(new[] { "drill", "jet", "cell" }));
        var drill = catalog.Fitting(new("drill"))!;
        Assert.That((drill.Label, drill.Kind, drill.Volume, drill.Mass, drill.Power, drill.Energy),
            Is.EqualTo(("Drill", SocketKind.Tool, 1000L, 500L, -20L, new EnergyAmount(90))));
        Assert.That(drill.Tool, Is.EqualTo(new ToolPart(new("digging"), 250)));
        Assert.That(drill.Thruster, Is.Null);
        Assert.That(catalog.Fitting(new("jet"))!.Thruster, Is.EqualTo(new ThrusterPart(7000, 3)));
        Assert.That(catalog.Fitting(new("lost")), Is.Null);

        var digging = catalog.Purpose(new("digging"))!;
        Assert.That((digging.Label, digging.Letter), Is.EqualTo(("Digging", 'D')));
        Assert.That(digging.Targets, Is.EqualTo(new[] { new TargetKindId("rock") }));
        Assert.That(digging.BasicSets, Is.EqualTo(new[]
        {
            new BotBuild(new("digger"), new SocketFitting[] { new("nose", new("drill")), new("tail", null), new("belly", new("cell")) }),
        }), "every socket of the frame, in the frame's order and not the file's");
        Assert.That(catalog.Purpose(new("lost")), Is.Null);
    }

    [Test]
    public void ACatalogWithNoBots_NeedsNoFittingsAndNoPurposes()
    {
        var result = ContentTree.Valid().Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        Assert.That(result.Catalog!.Fittings, Is.Empty);
        Assert.That(result.Catalog.Purposes, Is.Empty);
    }

    [Test]
    public void ABot_WithNoFrame_IsRefused() =>
        AssertRefused(
            ContentTree.Valid().Edit(ContentTree.Items, "\"holdCapacity\": 500000, \"bot\": false", "\"holdCapacity\": 500000, \"bot\": true"),
            ContentTree.Items, Frame, "is required");

    [Test]
    public void AFrame_OnAnItemThatIsNoBot_IsRefused() =>
        AssertRefused(
            ContentTree.Valid().Edit(ContentTree.Items, "\"holdCapacity\": 500000, \"bot\": false", $"\"holdCapacity\": 500000, \"bot\": false, {ContentTree.Frame()}"),
            ContentTree.Items, Frame, "is for a bot");

    [Test]
    public void TwoFrames_WithOneLetter_AreRefused()
    {
        var tree = Valid()
            .Edit(ContentTree.Items, "\"unit\": \"count\" }", $"\"unit\": \"count\" }}, {{ \"id\": \"rover\", \"label\": \"Rover\", \"holdCapacity\": 500000, \"bot\": true, \"unit\": \"count\", {ContentTree.Frame('A')} }}");

        AssertRefused(tree, ContentTree.Items, "items[3].frame.letter", "'digger' already");
    }

    /// <summary>
    /// What a bot is named by and may target is its frame's and its purpose's to say, and a site names a purpose: the fields
    /// that said it of an item are refused, or an author's edit of one would change nothing in silence.
    /// </summary>
    [TestCase("\"letters\": \"AD\"")]
    [TestCase("\"targets\": [ \"rock\" ]")]
    public void WhatABotIsFor_AuthoredOnItsItem_IsRefused(string field) =>
        Assert.That(
            Valid().Edit(ContentTree.Items, "\"bot\": true,", $"\"bot\": true, {field},").Load().Errors.Any(e => e.File == ContentTree.Items),
            Is.True);

    [Test]
    public void ASiteThatRequiresABotsItem_IsRefused() =>
        Assert.That(
            ContentTree.WithMiners()
                .Write(ContentTree.Strata, ContentTree.FieldSite.Replace(
                    "\"purpose\": \"mining\"", "\"purpose\": \"mining\", \"requires\": [ { \"item\": \"digger\", \"quantity\": 1000 } ]", StringComparison.Ordinal))
                .Load().Errors.Any(e => e.File == ContentTree.Strata),
            Is.True);

    [Test]
    public void TwoPurposes_WithOneLetter_AreRefused() =>
        AssertPurposeRefused(
            "\"purposes\": [",
            "\"purposes\": [ { \"id\": \"mining\", \"label\": \"Mining\", \"letter\": \"D\", \"targets\": [], \"basicSets\": [ { \"frame\": \"digger\", \"fittings\": [] } ] },",
            "purposes[1].letter", "'mining' already");

    [TestCase("a")]
    [TestCase("AB")]
    [TestCase("1")]
    [TestCase("É")]
    public void ALetter_ThatIsNoCapital_IsRefused(string letter)
    {
        AssertItemRefused("\"letter\": \"A\"", $"\"letter\": \"{letter}\"", $"{Frame}.letter", "one capital letter");
        AssertPurposeRefused("\"letter\": \"D\"", $"\"letter\": \"{letter}\"", "purposes[0].letter", "one capital letter");
    }

    [Test]
    public void ASocketNamedTwice_IsRefused() =>
        AssertItemRefused("\"name\": \"tail\"", "\"name\": \"nose\"", $"{Frame}.sockets[1].name", "twice");

    [Test]
    public void ASocketsName_OutsideTheIdPattern_IsRefused() =>
        AssertItemRefused("\"name\": \"tail\"", "\"name\": \"Tail 1\"", $"{Frame}.sockets[1].name", "does not match");

    [Test]
    public void AnUnknownSocketKind_IsRefused()
    {
        AssertItemRefused("\"kind\": \"power\"", "\"kind\": \"cargo\"", $"{Frame}.sockets[2].kind", "'cargo' is not a socket kind");
        AssertFittingRefused("\"kind\": \"power\"", "\"kind\": \"cargo\"", "fittings[2].kind", "'cargo' is not a socket kind");
    }

    /// <summary>A bot's purpose and its cut are its tool's, and its flight its thruster's, so a second of either would go unread.</summary>
    [TestCase("tool")]
    [TestCase("thruster")]
    public void AFrame_WithTwoSocketsForAToolOrAThruster_IsRefused(string kind)
    {
        AssertItemRefused("\"kind\": \"power\"", $"\"kind\": \"{kind}\"", $"{Frame}.sockets[2].kind", $"a second {kind} socket");
    }

    [Test]
    public void ATool_WithNoPurposeOrAnUnknownOne_IsRefused()
    {
        AssertFittingRefused("\"purpose\": \"digging\", ", "", "fittings[0].tool.purpose", "is required");
        AssertFittingRefused("\"purpose\": \"digging\"", "\"purpose\": \"singing\"", "fittings[0].tool.purpose", "no purpose 'singing'");
        AssertFittingRefused(", \"tool\": { \"purpose\": \"digging\", \"cutsPerTick\": 250 }", "", "fittings[0].tool", "is required");
    }

    [Test]
    public void AThruster_WithNoForceToGive_IsRefused() =>
        AssertFittingRefused(", \"thruster\": { \"force\": 7000, \"turnTicks\": 3 }", "", "fittings[1].thruster", "is required");

    [Test]
    public void AToolsOrAThrustersNumbers_OnAFittingOfAnotherKind_AreRefused()
    {
        AssertFittingRefused("\"energy\": 1 }", "\"energy\": 1, \"tool\": { \"purpose\": \"digging\", \"cutsPerTick\": 1 } }", "fittings[2].tool", "is for a tool");
        AssertFittingRefused("\"energy\": 1 }", "\"energy\": 1, \"thruster\": { \"force\": 1, \"turnTicks\": 1 } }", "fittings[2].thruster", "is for a thruster");
    }

    [TestCase("\"volume\": 5000", "volume", 1_000_000_000L)]
    [TestCase("\"mass\": 2000", "mass", 1_000_000_000L)]
    public void AFramesVolumeOrMass_BelowOneOrOverItsCap_IsRefused(string find, string field, long most)
    {
        AssertItemRefused(find, $"\"{field}\": 0", $"{Frame}.{field}", "positive");
        AssertItemRefused(find, $"\"{field}\": {most + 1}", $"{Frame}.{field}", $"at most {most}");
    }

    [TestCase("\"volume\": 1100", "volume", "", 1_000_000_000L)]
    [TestCase("\"mass\": 600", "mass", "", 1_000_000_000L)]
    [TestCase("\"force\": 7000", "force", "thruster.", 1_000_000_000_000L)]
    [TestCase("\"turnTicks\": 3", "turnTicks", "thruster.", 3600L)]
    public void AFittingsNumber_BelowOneOrOverItsCap_IsRefused(string find, string field, string within, long most)
    {
        AssertFittingRefused(find, $"\"{field}\": 0", $"fittings[1].{within}{field}", "positive");
        AssertFittingRefused(find, $"\"{field}\": {most + 1}", $"fittings[1].{within}{field}", $"at most {most}");
    }

    /// <summary>The reading adds the power of every part, so a figure near the end of a long would wrap a shortage into plenty.</summary>
    [TestCase(1_000_000_001L)]
    [TestCase(-1_000_000_001L)]
    public void Power_PastItsCapEitherWay_IsRefused(long power)
    {
        AssertItemRefused("\"power\": 10", $"\"power\": {power}", $"{Frame}.power", "1000000000");
        AssertFittingRefused("\"power\": 80", $"\"power\": {power}", "fittings[2].power", "1000000000");
    }

    [TestCase("\"cutsPerTick\": 250", "\"cutsPerTick\": null", "fittings[0].tool.cutsPerTick")]
    [TestCase("\"force\": 7000, ", "", "fittings[1].thruster.force")]
    [TestCase(", \"turnTicks\": 3", "", "fittings[1].thruster.turnTicks")]
    public void AToolsOrAThrustersNumber_LeftOut_IsRefused(string find, string replace, string path) =>
        AssertFittingRefused(find, replace, path, "is required");

    /// <summary>A laser that cuts nothing would hold its bot at a rock to the work limit; a camera cuts nothing and has no rock.</summary>
    [Test]
    public void AToolThatCutsNothing_IsRefused_WhereItsPurposeHasTargets()
    {
        AssertFittingRefused("\"cutsPerTick\": 250", "\"cutsPerTick\": 0", "fittings[0].tool.cutsPerTick", "'digging' has targets");

        var camera = Valid()
            .Edit(ContentTree.Fittings, "\"cutsPerTick\": 250", "\"cutsPerTick\": 0")
            .Edit(ContentTree.Purposes, "[ \"rock\" ]", "[]").Load();
        Assert.That(camera.Errors, Is.Empty, Report(camera));
    }

    /// <summary>
    /// The cap on what a bot's item once said it flew at, held by the lightest bot the thruster could fly. The tree's frame
    /// and jet weigh 2.6 kg together, and a reading rounds down.
    /// </summary>
    [Test]
    public void AThruster_ThatFliesABareFramePastTheMostAFlightTakes_IsRefused()
    {
        var most = Valid().Edit(ContentTree.Fittings, "\"force\": 7000", "\"force\": 1300002").Load();
        Assert.That(most.Errors, Is.Empty, Report(most));
        Assert.That(
            BotReading.Of(most.Catalog!, BotBuilds.Empty(most.Catalog!, new("digger")).With("tail", new FittingId("jet"))).Acceleration,
            Is.EqualTo(FieldRules.LongestDistance));

        AssertFittingRefused("\"force\": 7000", "\"force\": 1300003", "fittings[1].thruster.force", "a Digger at 500001 mm");
    }

    /// <summary>A thruster is held to the frames it goes on: one too strong for a frame that cannot have it flies nothing too fast.</summary>
    [Test]
    public void AThruster_IsNotHeldToAFrameOfAnotherSize()
    {
        var other = Valid().Edit(ContentTree.Fittings, "\"force\": 7000", "\"force\": 1300003")
            .Edit(ContentTree.Fittings, "\"kind\": \"thruster\"", "\"kind\": \"thruster\", \"size\": \"small\"").Load();

        Assert.That(other.Errors, Is.Empty, Report(other));
    }

    [Test]
    public void AFramesSize_IsRequired_AndAFittingsIsOptional_AndBothAreOfTheKnownOnes()
    {
        var sized = Valid().Edit(ContentTree.Fittings, "\"kind\": \"tool\"", "\"kind\": \"tool\", \"size\": \"large\"").Load();
        Assert.That(sized.Errors, Is.Empty, Report(sized));
        Assert.That(sized.Catalog!.Item(new("digger"))!.Frame!.Size, Is.EqualTo(FrameSize.Large));
        Assert.That(sized.Catalog.Fittings.Select(f => f.Size), Is.EqualTo(new FrameSize?[] { FrameSize.Large, null, null }));

        AssertItemRefused("\"size\": \"large\", ", "", $"{Frame}.size", "is required");
        AssertItemRefused("\"size\": \"large\"", "\"size\": \"huge\"", $"{Frame}.size", "'huge' is not a frame size. Known: small, large.");
        AssertFittingRefused("\"kind\": \"tool\"", "\"kind\": \"tool\", \"size\": \"huge\"", "fittings[0].size", "'huge' is not a frame size. Known: small, large.");
    }

    [Test]
    public void TheLargestNumbersTheLoaderTakes_AreReadWithoutWrapping()
    {
        var result = Valid()
            .Edit(ContentTree.Items, "\"volume\": 5000", "\"volume\": 1000000000")
            .Edit(ContentTree.Items, "\"mass\": 2000", "\"mass\": 1000000000")
            .Edit(ContentTree.Fittings, "\"mass\": 600", "\"mass\": 1000000000")
            .Edit(ContentTree.Fittings, "\"force\": 7000", "\"force\": 1000000000000")
            .Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        var build = BotBuilds.Empty(result.Catalog!, new("digger")).With("tail", new FittingId("jet"));
        Assert.That(BotReading.Of(result.Catalog!, build).Acceleration, Is.EqualTo(500_000));
    }

    [TestCase("digger", "is a bot")]
    [TestCase("lost", "no item 'lost'")]
    [TestCase("part", "has no weight")]
    public void ACost_InSomethingThatCannotBecomeScrap_IsRefused(string item, string says)
    {
        AssertItemRefused("\"item\": \"ore\"", $"\"item\": \"{item}\"", $"{Frame}.cost[0].item", says);
        AssertFittingRefused("\"item\": \"ore\"", $"\"item\": \"{item}\"", "fittings[0].cost[0].item", says);
    }

    [Test]
    public void AFrame_WithoutItsCostOrItsSockets_IsRefused()
    {
        AssertItemRefused("\"cost\": [ { \"item\": \"ore\", \"quantity\": 100 } ],", "", $"{Frame}.cost", "is required");
        AssertItemRefused("\"sockets\": [ { \"name\": \"nose\", \"kind\": \"tool\" }, { \"name\": \"tail\", \"kind\": \"thruster\" }, { \"name\": \"belly\", \"kind\": \"power\" } ]", "\"sockets\": null", $"{Frame}.sockets", "is required");
    }

    [TestCase("lost")]
    [TestCase("ore")]
    public void ABasicSet_ForSomethingThatIsNoFrame_IsRefused(string frame) =>
        AssertPurposeRefused("\"frame\": \"digger\"", $"\"frame\": \"{frame}\"", "purposes[0].basicSets[0].frame", $"'{frame}' is no frame");

    [Test]
    public void TwoBasicSets_ForOneFrame_AreRefused() =>
        AssertPurposeRefused("\"basicSets\": [", "\"basicSets\": [ { \"frame\": \"digger\", \"fittings\": [] },", "purposes[0].basicSets[1].frame", "already");

    [Test]
    public void ABasicSet_ThatMayNotBeBuilt_IsRefused_InTheWordsOfItsFault()
    {
        AssertPurposeRefused("\"socket\": \"belly\"", "\"socket\": \"tail\"", "purposes[0].basicSets[0]", "Cell does not go in a thruster socket.");
        AssertRefused(
            Valid().Edit(ContentTree.Fittings, "\"volume\": 1000", "\"volume\": 4000"),
            ContentTree.Purposes, "purposes[0].basicSets[0]", "A Digger has 5 kg of space, and these fittings take 5.2 kg.");
        AssertRefused(
            Valid().Edit(ContentTree.Fittings, "\"kind\": \"power\"", "\"kind\": \"power\", \"size\": \"small\""),
            ContentTree.Purposes, "purposes[0].basicSets[0]", "Cell goes only on a small frame.");
    }

    [Test]
    public void ABasicSet_NamingASocketOrAFittingThereIsNot_OrASocketTwice_IsRefused()
    {
        AssertPurposeRefused("\"socket\": \"belly\"", "\"socket\": \"wing\"", "purposes[0].basicSets[0].fittings[0].socket", "no socket 'wing'");
        AssertPurposeRefused("\"socket\": \"belly\"", "\"socket\": \"nose\"", "purposes[0].basicSets[0].fittings[1].socket", "twice");
        AssertPurposeRefused("\"fitting\": \"cell\"", "\"fitting\": \"lost\"", "purposes[0].basicSets[0].fittings[0].fitting", "no fitting 'lost'");
    }

    [Test]
    public void APurpose_WithNoBasicSet_IsRefused() =>
        AssertRefused(
            Valid().Write(ContentTree.Purposes, """{ "purposes": [ { "id": "digging", "label": "Digging", "letter": "D", "targets": [], "basicSets": [] } ] }"""),
            ContentTree.Purposes, "purposes[0].basicSets", "at least one frame");

    [Test]
    public void APurpose_TargetingAnUnknownKind_OrNotSayingWhatItTargets_IsRefused()
    {
        AssertPurposeRefused("[ \"rock\" ]", "[ \"gas\" ]", "purposes[0].targets[0]", "'gas' is no kind of target");
        AssertPurposeRefused("\"targets\": [ \"rock\" ], ", "", "purposes[0].targets", "is required");
    }

    [Test]
    public void Fittings_InACatalogWithNoScrap_AreRefused() =>
        AssertRefused(Valid().Edit(ContentTree.Items, ", \"scrap\": true", ""), ContentTree.Fittings, "fittings", "Scrap");
}
