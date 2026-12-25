using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The fixed rule from a bot's serial to its name (bots are individuals spec, Decision 2). A name is never saved, so a
/// change to the rule renames every bot in every campaign: the first ones are held here by their exact words.
/// </summary>
public class BotNamesTests
{
    [Test]
    public void TheFirstSerials_ReadAsDesignations()
    {
        Assert.Multiple(() =>
        {
            Assert.That(BotNames.Of('M', 1), Is.EqualTo("M4-B3"));
            Assert.That(BotNames.Of('M', 2), Is.EqualTo("M8-T0"));
            Assert.That(BotNames.Of('E', 1), Is.EqualTo("E4-B3"));
        });
    }

    [Test]
    public void EverySerialOfAKind_HasItsOwnName()
    {
        var names = Enumerable.Range(1, 5_000).Select(serial => BotNames.Of('M', serial)).ToHashSet();

        Assert.That(names, Has.Count.EqualTo(5_000));
    }

    [Test]
    public void NoName_UsesTheLettersOAndI()
    {
        for (var serial = 1; serial <= 5_000; serial++)
        {
            Assert.That(BotNames.Of('M', serial)[1..], Does.Not.Contain("O").And.Not.Contain("I"), $"serial {serial}");
        }
    }

    [Test]
    public void EveryShortName_IsALetterADigitADashALetterAndADigit()
    {
        for (var serial = 1; serial <= BotNames.ShortNames; serial++)
        {
            Assert.That(BotNames.Of('M', serial), Does.Match("^M[1-9]-[A-Z][0-9]$"), $"serial {serial}");
        }
    }

    [Test]
    public void TheFirst2160_AreFiveCharacters_AndTheNext_GainALetter()
    {
        Assert.Multiple(() =>
        {
            Assert.That(BotNames.Of('M', 2160), Has.Length.EqualTo(5));
            Assert.That(BotNames.Of('M', 2161), Is.EqualTo("M4-B3A"));
        });
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void ASerialBelowOne_IsRefused(long serial) =>
        Assert.That(() => BotNames.Of('M', serial), Throws.InstanceOf<ArgumentOutOfRangeException>());
}
