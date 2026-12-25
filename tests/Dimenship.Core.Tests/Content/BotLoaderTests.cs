using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The bot tier's loader rules. The tree is <see cref="ContentTree.WithMiners"/>, whose digger is a bot and whose schematic
/// has nothing to do with it, and each test breaks exactly one thing.
/// </summary>
public class BotLoaderTests
{
    private const string OreItem =
        "\"holdCapacity\": 1000000, \"bot\": false";

    private static string Site(string purpose, string yields) => $$"""
        {
          "strata": [
            {
              "id": "shelf",
              "label": "Shelf",
              "kind": "mining",
              "purpose": "{{purpose}}",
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
    public void ABotNoSchematicMakes_AndASiteTakes_Loads()
    {
        var result = ContentTree.WithMiners()
            .Write(ContentTree.Strata, Site("mining", ""))
            .Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        Assert.That(result.Catalog!.Item(new("digger"))!.Bot, Is.True);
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

    /// <summary>A recipe names no fitting, so a bot made by one, or taken by one as an ingredient, would be a frame nobody designed.</summary>
    [TestCase("\"output\": { \"item\": \"alloy\", \"quantity\": 100 }", "\"output\": { \"item\": \"digger\", \"quantity\": 1000 }", "schematics[0].output")]
    [TestCase("\"inputs\": [ { \"item\": \"ore\", \"quantity\": 400 } ]", "\"inputs\": [ { \"item\": \"digger\", \"quantity\": 1000 } ]", "schematics[0].inputs")]
    public void ASchematicThatMakesOrTakesABot_IsRejected(string find, string replace, string path)
    {
        var result = ContentTree.WithMiners().Edit(ContentTree.Schematics, find, replace).Load();

        Assert.That(result.Errors.Select(e => (e.File, e.Path)), Is.EqualTo(new[] { (ContentTree.Schematics, path) }), Report(result));
        Assert.That(result.Errors.Single().Message, Does.Contain("'digger' is a bot"));
    }

    [Test]
    public void ABotAsAConstructionUnit_IsRejected()
    {
        var result = ContentTree.WithMiners()
            .Edit(ContentTree.Facilities, "\"constructionUnit\": null", "\"constructionUnit\": \"digger\"")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Facilities && e.Path == "facilities[0].constructionUnit"
                && e.Message.Contains("is a bot")),
            Is.True, Report(result));
    }

    [Test]
    public void ABotAsASiteYield_IsRejected()
    {
        var result = ContentTree.WithMiners()
            .Write(ContentTree.Strata, Site("", """{ "item": "digger", "quantity": 100 }"""))
            .Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Strata && e.Path == "strata[0].yields"
                && e.Message.Contains("is a bot")),
            Is.True, Report(result));
    }

    /// <summary>A site takes what a tool is for and never a frame, so the id of the bot that did its work is no answer.</summary>
    [TestCase("digger")]
    [TestCase("ore")]
    public void ASiteThatNamesAnItem_IsRejected(string purpose)
    {
        var result = ContentTree.WithMiners().Write(ContentTree.Strata, Site(purpose, "")).Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Strata && e.Path == "strata[0].purpose" && e.Message.Contains("no purpose")),
            Is.True, Report(result));
    }

    /// <summary>
    /// A scenario may not send an item where it is never accepted (launch holoscreen Decision 2): here a bot, to the hold.
    /// Checked by the rule the engine enforces, so a world the loader passes is one the engine can hold.
    /// </summary>
    [Test]
    public void AScenarioTransferOfABotToTheHold_IsRejected()
    {
        var result = ContentTree.WithMiners()
            .Edit(
                ContentTree.Scenario,
                """{ "item": "ore", "from": "hold", "to": "refinery_buffer", "executor": "hold_to_refinery" }""",
                """{ "item": "ore", "from": "hold", "to": "refinery_buffer", "executor": "hold_to_refinery" },""" +
                """{ "item": "digger", "from": "refinery_buffer", "to": "hold", "executor": "refinery_to_hold" }""")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Path == "initialTransfers[1]" && e.Message.Contains("does not accept 'digger'")),
            Is.True, Report(result));
    }
}
