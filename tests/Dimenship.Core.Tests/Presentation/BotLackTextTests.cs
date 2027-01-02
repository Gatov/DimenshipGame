using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>What the player reads of a bot that cannot work (bot equipment spec, Decision 6).</summary>
public class BotLackTextTests
{
    private static BotReading Reading(bool thruster) =>
        new(1, 0, 1, 1, 0, 0, 0, 0, null, thruster, Weapon: null, ToolIsBroken: false, IsFed: true, RepairedPower: 0, RepairedAcceleration: 0, Armour: 0, HasCamouflage: false,
            CamouflageIsBroken: false, Hovers: false);

    [TestCase(BotLack.NoTool, false, "NO TOOL")]
    [TestCase(BotLack.ShortOfPower, true, "SHORT OF POWER")]
    [TestCase(BotLack.CannotFly, false, "NO THRUSTER")]
    [TestCase(BotLack.CannotFly, true, "TOO HEAVY FOR ITS THRUSTER")]
    [TestCase(BotLack.NoHold, true, "NO ROOM FOR CARGO")]
    [TestCase(BotLack.BrokenTool, true, "BROKEN TOOL")]
    [TestCase(BotLack.BrokenPowerCore, true, "BROKEN POWER CORE")]
    [TestCase(BotLack.BrokenThruster, true, "BROKEN THRUSTER")]
    [TestCase(BotLack.NoHoverEngine, true, "NO HOVER ENGINE")]
    public void EachLack_HasItsWords(BotLack lack, bool thruster, string words) =>
        Assert.That(BotLackText.Of(lack, Reading(thruster)), Is.EqualTo(words));

    /// <summary>A lack appended with no words would throw out of the first report that had to tell it, or the first launch refused for it.</summary>
    [Test]
    public void EveryLack_HasWords_AndASentence()
    {
        var lacks = Enum.GetValues<BotLack>().Where(l => l != BotLack.None).ToList();
        Assert.That(lacks.Select(l => BotLackText.Of(l, Reading(true))), Is.Unique);
        Assert.That(lacks.Select(l => BotLackText.Refusal("HM-K8", l, Reading(true))), Is.Unique.And.All.StartsWith("HM-K8 "));
    }

    [Test]
    public void ABrokenGun_IsCalledAWeapon_AsTheReportCallsIt() =>
        Assert.That(BotLackText.Of(BotLack.BrokenTool, Reading(true) with { Weapon = new WeaponPart(1, 1, 1, 1, 1) }), Is.EqualTo("BROKEN WEAPON"));

    [Test]
    public void ABotThatLacksNothing_HasNoWords() =>
        Assert.That(() => BotLackText.Of(BotLack.None, Reading(true)), Throws.InstanceOf<ArgumentOutOfRangeException>());
}
