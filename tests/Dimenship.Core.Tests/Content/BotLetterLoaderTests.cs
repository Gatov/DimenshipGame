using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The letters a kind of bot begins its bots' names with (bots are individuals spec, Decision 2): required on a bot, refused on
/// anything else, the frame's capital and then the tool's, if it has one, and no two kinds' alike. The tree is <see cref="ContentTree"/> with the alloy a bot.
/// </summary>
public class BotLetterLoaderTests
{
    private const string AlloyItem = "\"holdCapacity\": 500000, \"bot\": false";

    private static MemoryContentFileSystem BotAlloy(string letters) =>
        ContentTree.Valid().Edit(ContentTree.Items, AlloyItem, $"\"holdCapacity\": 500000, \"bot\": true, {ContentTree.Frame()}{letters}");

    private static string Report(ContentLoadResult result) =>
        string.Join("\n", result.Errors.Select(e => e.ToString()));

    private static void AssertRefused(ContentLoadResult result, string path, string says) =>
        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Items && e.Path == path && e.Message.Contains(says)),
            Is.True, Report(result));

    [TestCase("HM")]
    [TestCase("H")]
    public void ABotWithLetters_Loads_AndCarriesThem(string letters)
    {
        var result = BotAlloy($", \"letters\": \"{letters}\"").Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        Assert.That(result.Catalog!.Item(new("alloy"))!.Letters, Is.EqualTo(letters));
        Assert.That(result.Catalog.Item(new("ore"))!.Letters, Is.Null);
    }

    [Test]
    public void ABot_WithNoLetters_IsRefused() =>
        AssertRefused(BotAlloy("").Load(), "items[1].letters", "is required");

    [Test]
    public void Letters_OnAnItemThatIsNoBot_AreRefused() =>
        AssertRefused(
            ContentTree.Valid().Edit(ContentTree.Items, AlloyItem, AlloyItem + ", \"letters\": \"HM\"").Load(),
            "items[1].letters", "is for a bot");

    [TestCase("hm")]
    [TestCase("HMX")]
    [TestCase("H1")]
    [TestCase("")]
    [TestCase("É")]
    public void Letters_ThatAreNotOneOrTwoCapitals_AreRefused(string letters) =>
        AssertRefused(BotAlloy($", \"letters\": \"{letters}\"").Load(), "items[1].letters", "one or two capital letters");

    [Test]
    public void TwoBots_WithTheSameLetters_AreRefused() =>
        AssertRefused(
            BotAlloy(", \"letters\": \"HM\"")
                .Edit(
                    ContentTree.Items, "\"holdCapacity\": 1000000, \"bot\": false",
                    $"\"holdCapacity\": 1000000, \"bot\": true, \"letters\": \"HM\", {ContentTree.Frame('O')}")
                .Load(),
            "items[1].letters", "'ore' already");

    [Test]
    public void TheShippedBots_AreHMAndSE()
    {
        var letters = Shipped.Catalog.Items.Where(i => i.Bot).ToDictionary(i => i.Id.Value, i => i.Letters);

        Assert.That(letters, Is.EquivalentTo(new Dictionary<string, string?> { ["hauler"] = "HM", ["surveyor"] = "SE" }));
    }
}
