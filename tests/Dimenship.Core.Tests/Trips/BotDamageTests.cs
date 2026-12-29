using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Trips;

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
        .Fitting(Part("veil", SocketKind.Defense, 50, power: 0) with { IsCamouflage = true })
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
            new("defense", PartKind.Armour), new("tool", PartKind.Tool), new("sensor", PartKind.Sensor),
            new("power", PartKind.Power), new("thruster", PartKind.Thruster),
        }));
    }

    /// <summary>Camouflage goes in armour's socket and is none, or a program would send a disguised bot out as a plated one.</summary>
    [Test]
    public void Camouflage_IsNoArmour_AndBreaksBeforeTheTool()
    {
        var bot = Bot(armour: "veil");

        Assert.That((bot.ArmourPercent, bot.IsBare), Is.EqualTo((0, true)));
        Assert.That(BotReading.Of(Catalog, BotBuilds.Empty(Catalog, Frame).With("defense", new FittingId("veil"))).Armour, Is.Zero);
        Assert.That(BotReading.Of(Catalog, BotBuilds.Empty(Catalog, Frame).With("defense", new FittingId("plate"))).Armour, Is.EqualTo(200));
        Assert.That(bot.Take(50), Is.EqualTo(new[] { new BrokenPart("defense", PartKind.Camouflage) }));
        Assert.That(Sockets(bot.Take(10)), Is.EqualTo(new[] { "tool" }));
    }

    /// <summary>The plates are counted as the first parts, so camouflage in an earlier socket has to wait its turn.</summary>
    [Test]
    public void BesideAPlate_CamouflageBreaksSecond_WhicheverSocketItIsIn()
    {
        var sockets = WorldBuilder.Frame('F', power: 100).Sockets.Append(new SocketDefinition("defense_2", SocketKind.Defense)).ToList();
        var catalog = Catalog with
        {
            Items = Catalog.Items.Select(i => i.Id == Frame ? i with { Frame = i.Frame! with { Sockets = sockets } } : i).ToList(),
        };
        var bot = BotDamage.Of(catalog, BotBuilds.Empty(catalog, Frame).With("defense", new FittingId("veil"))
            .With("defense_2", new FittingId("plate")).With("tool", new FittingId("gun")).With("thruster", new FittingId("light_thruster")));

        Assert.That(Sockets(bot.Take(100)), Is.Empty);
        Assert.That(bot.ArmourPercent, Is.EqualTo(50));
        Assert.That(Sockets(bot.Take(150)), Is.EqualTo(new[] { "defense_2", "defense" }));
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

    private static BotBuild Built(string thruster = "thruster") => BotBuilds.Empty(Catalog, Frame).With("tool", new FittingId("gun"))
        .With("power", new FittingId("core")).With("thruster", new FittingId(thruster)).With("defense", new FittingId("plate")).With("sensor", new FittingId("eye"));

    /// <summary>What an earlier trip broke need not be first in the order: a weapon may be broken under a plate a refit put in since.</summary>
    [Test]
    public void APartBrokenBefore_IsPassedOver_WhereverItStandsInTheOrder()
    {
        var bot = BotDamage.Of(Catalog, Built("light_thruster").WithBroken("tool").WithBroken("power"));

        Assert.That(bot.Broken, Is.Empty, "nothing of this trip's");
        Assert.That((bot.CannotFire, bot.ToolIsBroken, bot.IsBare, bot.Strength), Is.EqualTo((true, true, false, 200 + 100 + 10_000L)));
        Assert.That(Sockets(bot.Take(200)), Is.EqualTo(new[] { "defense" }));
        Assert.That(Sockets(bot.Take(100)), Is.EqualTo(new[] { "sensor" }));
        Assert.That(bot.IsDown, Is.False);
        Assert.That(Sockets(bot.Take(10_000)), Is.EqualTo(new[] { "thruster" }));
        Assert.That((bot.IsDown, bot.Strength), Is.EqualTo((true, 0L)));
        Assert.That(Sockets(bot.Broken), Is.EqualTo(new[] { "defense", "sensor", "thruster" }));
    }

    /// <summary>The core is what fells one with a heavy thruster, and with its gun broken before the core is reached ten sooner.</summary>
    [Test]
    public void WhatFellsABot_IsWorkedOutFromWhatIsStillWhole()
    {
        var bot = BotDamage.Of(Catalog, Built().WithBroken("tool"));

        Assert.That(bot.Strength, Is.EqualTo(1_300));
        Assert.That(Sockets(bot.Take(1_300)), Is.EqualTo(new[] { "defense", "sensor", "power" }));
        Assert.That(bot.IsDown, Is.True);
    }

    [Test]
    public void ArmourBrokenBefore_ReadsAsArmourGone()
    {
        var bot = BotDamage.Of(Catalog, Built().WithBroken("defense"));

        Assert.That((bot.ArmourPercent, bot.IsBare), Is.EqualTo((0, true)));
        Assert.That(Sockets(bot.Take(10)), Is.EqualTo(new[] { "tool" }), "and shields it from nothing");
    }

    /// <summary>One plate of two is half its armour, or a bot sent out half bare would read whole and never turn home.</summary>
    [Test]
    public void OnePlateOfTwoBrokenBefore_IsHalfTheArmour()
    {
        var sockets = WorldBuilder.Frame('F', power: 100).Sockets.Append(new SocketDefinition("defense_2", SocketKind.Defense)).ToList();
        var twice = new ItemId("twice");
        var catalog = Catalog with { Items = Catalog.Items.Append(Catalog.Item(Frame)! with { Id = twice, Frame = Catalog.Item(Frame)!.Frame! with { Sockets = sockets } }).ToList() };
        var build = BotBuilds.Empty(catalog, twice).With("defense", new FittingId("plate")).With("defense_2", new FittingId("plate"))
            .With("thruster", new FittingId("light_thruster")).WithBroken("defense");
        var bot = BotDamage.Of(catalog, build);

        Assert.That(bot.ArmourPercent, Is.EqualTo(50));
        bot.Take(100);
        Assert.That(bot.ArmourPercent, Is.EqualTo(25));
        Assert.That(Sockets(bot.Take(100)), Is.EqualTo(new[] { "defense_2" }));
        Assert.That(bot.IsBare, Is.True);
    }

    [Test]
    public void ArmourWithNoStrength_ReadsWhole_AndNobodyIsDownForNothing()
    {
        var miner = BotDamage.Of(Shipped.Catalog, Shipped.Catalog.Purposes[0].BasicSets[0]);

        Assert.That((miner.IsDown, miner.ArmourPercent, miner.CannotFire), Is.EqualTo((false, 0, true)));
    }
}
