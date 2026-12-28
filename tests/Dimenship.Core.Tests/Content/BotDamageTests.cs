using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>What damage does to a bot (drone swarm spec, Decisions 4 and 5): the order things break in, and when it is down.</summary>
public class BotDamageTests
{
    private static readonly ItemId Frame = new("fighter");
    private static readonly PurposeId Combat = new("combat");
    private static readonly WeaponPart Gun = new(1, 1, 1, 1, 1);

    /// <summary>Each strength its own power of ten, so that a sum says which are in it. The frame alone cannot feed the thruster.</summary>
    private static readonly ContentCatalog Catalog = new WorldBuilder()
        .Item(Frame, bot: true, frame: WorldBuilder.Frame('F', power: 10))
        .Fitting(Part("gun", SocketKind.Tool, 10, power: -30) with { Tool = new ToolPart(Combat, 0, Gun) })
        .Fitting(Part("eye", SocketKind.Sensor, 100, power: -5))
        .Fitting(Part("core", SocketKind.Power, 1_000, power: 100))
        .Fitting(Part("thruster", SocketKind.Thruster, 10_000, power: -40) with { Thruster = new ThrusterPart(1_000, 1) })
        .Fitting(Part("light_thruster", SocketKind.Thruster, 10_000, power: -10) with { Thruster = new ThrusterPart(1_000, 1) })
        .Fitting(Part("plate", SocketKind.Defense, 200, power: 0))
        .Catalog();

    private static FittingDefinition Part(string id, SocketKind kind, long strength, long power) =>
        new(new FittingId(id), id, kind, 0, 0, power, Array.Empty<ItemAmount>(), new EnergyAmount(1), null, null, strength);

    private static BotDamage Bot(string thruster = "thruster", string? armour = "plate", string? eye = "eye") => BotDamage.Of(
        Catalog, BotBuilds.Empty(Catalog, Frame).With("tool", new FittingId("gun")).With("power", new FittingId("core"))
            .With("thruster", new FittingId(thruster)).With("defense", armour is null ? null : new FittingId(armour))
            .With("sensor", eye is null ? null : new FittingId(eye)));

    private static IEnumerable<string> Sockets(IEnumerable<BrokenPart> parts) => parts.Select(p => p.Socket);

    [Test]
    public void ArmourBreaksFirst_ThenToolSensorPowerThruster()
    {
        var bot = Bot(thruster: "light_thruster");

        Assert.That(Sockets(bot.Take(199)), Is.Empty);
        Assert.That(Sockets(bot.Take(1)), Is.EqualTo(new[] { "defense" }));
        Assert.That(Sockets(bot.Take(10)), Is.EqualTo(new[] { "tool" }));
        Assert.That(Sockets(bot.Take(100)), Is.EqualTo(new[] { "sensor" }));
        Assert.That(Sockets(bot.Take(1_000)), Is.EqualTo(new[] { "power" }));
        Assert.That(bot.IsDown, Is.False, "the frame feeds a thruster this light");
        Assert.That(Sockets(bot.Take(10_000)), Is.EqualTo(new[] { "thruster" }));
        Assert.That(bot.IsDown, Is.True);
        Assert.That(bot.Broken, Is.EqualTo(new BrokenPart[]
        {
            new("defense", SocketKind.Defense), new("tool", SocketKind.Tool), new("sensor", SocketKind.Sensor),
            new("power", SocketKind.Power), new("thruster", SocketKind.Thruster),
        }));
    }

    /// <summary>The percent a program reads is rounded down, so it is 0 before the armour is gone.</summary>
    [Test]
    public void ABot_IsBareOnceItsLastArmourBreaks_AndNotAtNoPercent()
    {
        var bot = Bot();

        bot.Take(199);
        Assert.That((bot.ArmourPercent, bot.IsBare), Is.EqualTo((0, false)));
        bot.Take(1);
        Assert.That((bot.ArmourPercent, bot.IsBare), Is.EqualTo((0, true)));
        Assert.That(Bot(armour: null).IsBare, Is.True);
    }

    [Test]
    public void WhatIsLeftOfAShot_GoesOnToTheNextFitting()
    {
        var bot = Bot();

        Assert.That(Sockets(bot.Take(200 + 10 + 40)), Is.EqualTo(new[] { "defense", "tool" }));
        Assert.That(Sockets(bot.Take(59)), Is.Empty);
        Assert.That(Sockets(bot.Take(1)), Is.EqualTo(new[] { "sensor" }));
    }

    [Test]
    public void ABrokenCore_IsDown_OnlyWhereTheThrusterIsShortOfPower()
    {
        var heavy = Bot();
        Assert.That(Sockets(heavy.Take(1_310)), Is.EqualTo(new[] { "defense", "tool", "sensor", "power" }));
        Assert.That(heavy.IsDown, Is.True, "the frame's 10 are not the 40 it draws");

        var light = Bot(thruster: "light_thruster");
        light.Take(1_310);
        Assert.That(light.IsDown, Is.False);
    }

    [Test]
    public void OneThatIsDown_TakesNoMore()
    {
        var bot = Bot();

        Assert.That(Sockets(bot.Take(1_000_000)), Is.EqualTo(new[] { "defense", "tool", "sensor", "power" }), "the thruster is whole, for want of power");
        Assert.That(bot.Take(1_000_000), Is.Empty);
        Assert.That(bot.Broken, Has.Count.EqualTo(4));
        Assert.That(bot.Strength, Is.Zero);
    }

    /// <summary>What a drone picks the weakest by. The thruster is not in it where the core breaks first and fells the bot.</summary>
    [Test]
    public void ItsStrength_IsWhatItTakesUntilItIsDown()
    {
        Assert.That((Bot().Strength, Bot(thruster: "light_thruster").Strength), Is.EqualTo((1_310L, 11_310L)));
        Assert.That(Bot(armour: null, eye: null).Strength, Is.EqualTo(1_010));

        var bot = Bot();
        for (var taken = 1; taken <= 1_310; taken++)
        {
            Assert.That(bot.IsDown, Is.False);
            bot.Take(1);
            Assert.That(bot.Strength, Is.EqualTo(1_310 - taken));
        }

        Assert.That(bot.IsDown, Is.True);
    }

    [Test]
    public void Armour_IsReadInPercent_RoundedDown()
    {
        var bot = Bot();
        Assert.That(bot.ArmourPercent, Is.EqualTo(100));
        bot.Take(1);
        Assert.That(bot.ArmourPercent, Is.EqualTo(99));
        bot.Take(140);
        Assert.That(bot.ArmourPercent, Is.EqualTo(29));
        bot.Take(59);
        Assert.That(bot.ArmourPercent, Is.Zero);
        Assert.That(Bot(armour: null).ArmourPercent, Is.Zero, "with none fitted");
    }

    [Test]
    public void ABotCannotFire_WithABrokenWeapon_OrWithoutThePower()
    {
        var bot = Bot();
        bot.Take(209);
        Assert.That(bot.CannotFire, Is.False);
        bot.Take(1);
        Assert.That(bot.CannotFire, Is.True);

        var unfed = BotDamage.Of(Catalog, BotBuilds.Empty(Catalog, Frame).With("tool", new FittingId("gun")).With("thruster", new FittingId("light_thruster")));
        Assert.That(unfed.CannotFire, Is.True, "10 from the frame, and 40 to draw");
        Assert.That(BotDamage.Of(Catalog, BotBuilds.Empty(Catalog, Frame)).CannotFire, Is.True, "no weapon at all");
    }

    [Test]
    public void ArmourWithNoStrength_ReadsWhole_AndNobodyIsDownForNothing()
    {
        var miner = BotDamage.Of(Shipped.Catalog, Shipped.Catalog.Purposes[0].BasicSets[0]);

        Assert.That((miner.IsDown, miner.ArmourPercent, miner.CannotFire), Is.EqualTo((false, 0, true)));
    }
}
