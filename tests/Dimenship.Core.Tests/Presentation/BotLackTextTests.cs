using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>What the player reads of a bot that cannot work (bot equipment spec, Decision 6).</summary>
public class BotLackTextTests
{
    private static BotReading Reading(bool thruster) => new(1, 0, 1, 1, 0, 0, 0, 0, null, thruster);

    [TestCase(BotLack.NoTool, false, "NO TOOL")]
    [TestCase(BotLack.ShortOfPower, true, "SHORT OF POWER")]
    [TestCase(BotLack.CannotFly, false, "NO THRUSTER")]
    [TestCase(BotLack.CannotFly, true, "TOO HEAVY FOR ITS THRUSTER")]
    [TestCase(BotLack.NoHold, true, "NO ROOM FOR CARGO")]
    public void EachLack_HasItsWords(BotLack lack, bool thruster, string words) =>
        Assert.That(BotLackText.Of(lack, Reading(thruster)), Is.EqualTo(words));

    [Test]
    public void ABotThatLacksNothing_HasNoWords() =>
        Assert.That(() => BotLackText.Of(BotLack.None, Reading(true)), Throws.InstanceOf<ArgumentOutOfRangeException>());
}
