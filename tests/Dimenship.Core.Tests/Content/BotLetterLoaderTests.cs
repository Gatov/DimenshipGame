using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The letter a kind of bot gives its bots' names (bots are individuals spec, Decision 2): required on a bot, refused on
/// anything else, one capital, and no two kinds' alike. The tree is <see cref="ContentTree"/> with the alloy a bot.
/// </summary>
public class BotLetterLoaderTests
{
    private const string AlloyItem = "\"holdCapacity\": 500000, \"bot\": false";

    private static MemoryContentFileSystem BotAlloy(string letter) =>
        ContentTree.Valid().Edit(ContentTree.Items, AlloyItem, $"\"holdCapacity\": 500000, \"bot\": true{letter}");

    private static string Report(ContentLoadResult result) =>
        string.Join("\n", result.Errors.Select(e => e.ToString()));

    private static void AssertRefused(ContentLoadResult result, string path, string says) =>
        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Items && e.Path == path && e.Message.Contains(says)),
            Is.True, Report(result));

    [Test]
    public void ABotWithALetter_Loads_AndCarriesIt()
    {
        var result = BotAlloy(", \"letter\": \"D\"").Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        Assert.That(result.Catalog!.Item(new("alloy"))!.Letter, Is.EqualTo('D'));
        Assert.That(result.Catalog.Item(new("ore"))!.Letter, Is.Null);
    }

    [Test]
    public void ABot_WithNoLetter_IsRefused() =>
        AssertRefused(BotAlloy("").Load(), "items[1].letter", "is required");

    [Test]
    public void ALetter_OnAnItemThatIsNoBot_IsRefused() =>
        AssertRefused(
            ContentTree.Valid().Edit(ContentTree.Items, AlloyItem, AlloyItem + ", \"letter\": \"D\"").Load(),
            "items[1].letter", "is for a bot");

    [TestCase("m")]
    [TestCase("MM")]
    [TestCase("1")]
    [TestCase("")]
    [TestCase("É")]
    public void ALetter_ThatIsNotOneCapitalAToZ_IsRefused(string letter) =>
        AssertRefused(BotAlloy($", \"letter\": \"{letter}\"").Load(), "items[1].letter", "one capital letter");

    [Test]
    public void TwoBots_WithOneLetter_AreRefused() =>
        AssertRefused(
            BotAlloy(", \"letter\": \"D\"")
                .Edit(
                    ContentTree.Items, "\"holdCapacity\": 1000000, \"bot\": false",
                    "\"holdCapacity\": 1000000, \"bot\": true, \"letter\": \"D\"")
                .Load(),
            "items[1].letter", "'ore' already");

    [Test]
    public void TheShippedBots_AreMAndE()
    {
        var letters = Shipped.Catalog.Items.Where(i => i.Bot).ToDictionary(i => i.Id.Value, i => i.Letter);

        Assert.That(letters, Is.EquivalentTo(new Dictionary<string, char?> { ["extraction_bot"] = 'M', ["evidence_bot"] = 'E' }));
    }
}
