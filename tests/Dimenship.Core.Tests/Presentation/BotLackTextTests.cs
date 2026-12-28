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
    [TestCase(BotLack.BrokenTool, true, "BROKEN TOOL")]
    [TestCase(BotLack.BrokenPowerCore, true, "BROKEN POWER CORE")]
    [TestCase(BotLack.BrokenThruster, true, "BROKEN THRUSTER")]
    public void EachLack_HasItsWords(BotLack lack, bool thruster, string words) =>
        Assert.That(BotLackText.Of(lack, Reading(thruster)), Is.EqualTo(words));

    /// <summary>A lack appended with no words would throw out of the first report that had to tell it.</summary>
    [Test]
    public void EveryLack_HasWords() =>
        Assert.That(Enum.GetValues<BotLack>().Where(l => l != BotLack.None).Select(l => BotLackText.Of(l, Reading(true))), Is.Unique);

    [Test]
    public void ABrokenGun_IsCalledAWeapon_AsTheReportCallsIt() =>
        Assert.That(BotLackText.Of(BotLack.BrokenTool, Reading(true) with { Weapon = new WeaponPart(1, 1, 1, 1, 1) }), Is.EqualTo("BROKEN WEAPON"));

    [Test]
    public void ABotThatLacksNothing_HasNoWords() =>
        Assert.That(() => BotLackText.Of(BotLack.None, Reading(true)), Throws.InstanceOf<ArgumentOutOfRangeException>());
}
