using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The bot tier's loader rules. The tree is <see cref="ContentTree"/>, in which the alloy is made
/// by a schematic, and each test makes one item a bot and breaks exactly one thing about it.
/// </summary>
public class BotLoaderTests
{
    private const string OreItem =
        "\"holdCapacity\": 1000000, \"bot\": false";

    private const string AlloyItem =
        "\"holdCapacity\": 500000, \"bot\": false";

    private static readonly string BotAlloy =
        $"\"holdCapacity\": 500000, \"bot\": true, \"letters\": \"A\", {ContentTree.Frame()}";

    private static string Site(string requires, string yields) => $$"""
        {
          "strata": [
            {
              "id": "shelf",
              "label": "Shelf",
              "kind": "mining",
              "requires": [ {{requires}} ],
              "yields": [ {{yields}} ],
              "transitTicks": 5,
              "workTicks": 10,
              "botLimit": 1,
              "energyCost": 0,
              "hazardPermille": 0
            }
          ]
        }
        """;

    private static string Report(ContentLoadResult result) =>
        string.Join("\n", result.Errors.Select(e => e.ToString()));

    [Test]
    public void ABotSomeSchematicMakes_AndASiteRequires_Loads()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, AlloyItem, BotAlloy)
            .Write(ContentTree.Strata, Site("""{ "item": "alloy", "quantity": 1000 }""", ""))
            .Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        Assert.That(result.Catalog!.Item(new("alloy"))!.Bot, Is.True);
        Assert.That(result.Catalog.Item(new("ore"))!.Bot, Is.False);
    }

    [Test]
    public void AnItemWithoutABotFlag_IsRejected_RatherThanDefaultedToStorable()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, OreItem, "\"holdCapacity\": 1000000")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Items && e.Path == "items[0].bot" && e.Message.Contains("is required")),
            Is.True, Report(result));
    }

    [Test]
    public void ABotNoSchematicMakes_IsRejected()
    {
        // Ore is the one item the tree's only schematic consumes and does not make.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, OreItem, $"\"holdCapacity\": 1000000, \"bot\": true, \"letters\": \"O\", {ContentTree.Frame('O')}")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Items && e.Path == "items[0]"
                && e.Message.Contains("no schematic produces it")),
            Is.True, Report(result));
    }

    [Test]
    public void ABotAsAConstructionUnit_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, AlloyItem, BotAlloy)
            .Edit(ContentTree.Facilities, "\"constructionUnit\": null", "\"constructionUnit\": \"alloy\"")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Facilities && e.Path == "facilities[0].constructionUnit"
                && e.Message.Contains("is a bot")),
            Is.True, Report(result));
    }

    [Test]
    public void ABotAsASiteYield_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, AlloyItem, BotAlloy)
            .Write(ContentTree.Strata, Site("", """{ "item": "alloy", "quantity": 100 }"""))
            .Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Strata && e.Path == "strata[0].yields"
                && e.Message.Contains("is a bot")),
            Is.True, Report(result));
    }

    [TestCase("""{ "item": "alloy", "quantity": 1000 }, { "item": "alloy", "quantity": 1000 }""",
        "strata[0].requires", "one bot")]
    [TestCase("""{ "item": "ore", "quantity": 1000 }""",
        "strata[0].requires[0]", "is not a bot")]
    [TestCase("""{ "item": "alloy", "quantity": 500 }""",
        "strata[0].requires[0]", "one whole bot")]
    public void ASiteThatRequiresTwoEntries_OrANonBot_OrAPartBot_IsRejected(string requires, string path, string says)
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, AlloyItem, BotAlloy)
            .Write(ContentTree.Strata, Site(requires, ""))
            .Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Strata && e.Path == path && e.Message.Contains(says)),
            Is.True, Report(result));
    }

    /// <summary>
    /// A scenario may not open with an item where it is never accepted (launch holoscreen Decision 2):
    /// here the alloy is a bot and the hold refuses it. Checked by the rule the engine enforces, so a
    /// world the loader passes is one the engine can hold.
    /// </summary>
    [Test]
    public void AScenarioOpeningWithABotInTheHold_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, AlloyItem, BotAlloy)
            .Edit(
                ContentTree.Scenario,
                "\"initial\": [ { \"item\": \"ore\", \"quantity\": 1000 } ]",
                "\"initial\": [ { \"item\": \"ore\", \"quantity\": 1000 }, { \"item\": \"alloy\", \"quantity\": 1000 } ]")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Path == "storages[0].initial" && e.Message.Contains("does not accept 'alloy'")),
            Is.True, Report(result));
    }

    /// <summary>The same rule for a transfer the scenario queues at the start: a bot sent to the hold.</summary>
    [Test]
    public void AScenarioTransferOfABotToTheHold_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, AlloyItem, BotAlloy)
            .Edit(
                ContentTree.Scenario,
                """{ "item": "ore", "from": "hold", "to": "refinery_buffer", "executor": "hold_to_refinery" }""",
                """{ "item": "ore", "from": "hold", "to": "refinery_buffer", "executor": "hold_to_refinery" },""" +
                """{ "item": "alloy", "from": "refinery_buffer", "to": "hold", "executor": "refinery_to_hold" }""")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Path == "initialTransfers[1]" && e.Message.Contains("does not accept 'alloy'")),
            Is.True, Report(result));
    }
}
