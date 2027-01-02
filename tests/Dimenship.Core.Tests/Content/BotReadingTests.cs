using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// What a bot can do, worked out from its build (bot equipment spec, Decision 3), and what may be fitted at all (<see
/// cref="BotBuilds.Fault"/>). The parts are the test's own, so a retune of the shipped ones moves nothing here.
/// </summary>
public class BotReadingTests
{
    private static readonly ItemId Hauler = new("hauler");
    private static readonly PurposeId Mining = new("mining");
    private static readonly FittingId Laser = new("laser");
    private static readonly FittingId Thruster = new("thruster");
    private static readonly FittingId WeakThruster = new("weak_thruster");
    private static readonly FittingId Core = new("core");
    private static readonly FittingId BigCore = new("big_core");
    private static readonly FittingId FillingCore = new("filling_core");

    private static readonly ContentCatalog Catalog = new WorldBuilder()
        .Item(Hauler, bot: true, label: "Hauler", frame: WorldBuilder.Frame('H', volume: 2_400_000, mass: 1_400_000, power: 50_000))
        .Purpose(new PurposeDefinition(Mining, "Mining rocks", 'M', Array.Empty<TargetKindId>(), Array.Empty<BotBuild>()))
        .Fitting(WorldBuilder.Tool(Laser, Mining, cutsPerTick: 200_000, volume: 200_000, mass: 180_000, power: -220_000) with { Label = "Mining Laser Mk1" })
        .Fitting(WorldBuilder.Thruster(Thruster, force: 20_000_000, turnTicks: 4, volume: 400_000, mass: 270_000, power: -210_000))
        .Fitting(WorldBuilder.Thruster(WeakThruster, force: 1_000, turnTicks: 4, volume: 400_000, mass: 270_000, power: -210_000))
        .Fitting(WorldBuilder.Core(Core, power: 600_000, volume: 200_000, mass: 160_000))
        .Fitting(WorldBuilder.Core(BigCore, power: 600_000, volume: 2_000_000, mass: 160_000))
        .Fitting(WorldBuilder.Core(FillingCore, power: 600_000, volume: 1_800_000, mass: 160_000))
        .Catalog();

    private static BotBuild Build(FittingId? tool = null, FittingId? thruster = null, FittingId? power = null) =>
        BotBuilds.Empty(Catalog, Hauler).With("tool", tool).With("thruster", thruster).With("power", power);

    private static BotReading Of(FittingId? tool = null, FittingId? thruster = null, FittingId? power = null) =>
        BotReading.Of(Catalog, Build(tool, thruster, power));

    [Test]
    public void TheHold_IsTheFramesVolume_LessEveryFittings()
    {
        var reading = Of(Laser, Thruster, Core);

        Assert.That(reading.Volume, Is.EqualTo(2_400_000));
        Assert.That(reading.Used, Is.EqualTo(800_000));
        Assert.That(reading.Hold, Is.EqualTo(1_600_000));
        Assert.That(Of().Hold, Is.EqualTo(2_400_000), "an empty frame is all hold");
    }

    [Test]
    public void Acceleration_IsTheForceOverTheMass_RoundedDown_AndTheLoadIsNotCounted()
    {
        var reading = Of(Laser, Thruster, Core);

        // 20,000,000 × 1000 over 2,010,000 is 9,950.2; the 1,600 kg it can carry would make it 5,540.
        Assert.That(reading.Mass, Is.EqualTo(2_010_000));
        Assert.That(reading.Acceleration, Is.EqualTo(9_950));
        Assert.That(reading.TurnTicks, Is.EqualTo(4));
    }

    [Test]
    public void Power_IsTheBaselineAndTheCores_LessWhatTheRestDraws()
    {
        Assert.That(Of(Laser, Thruster, Core).Power, Is.EqualTo(50_000 + 600_000 - 220_000 - 210_000));
        Assert.That(Of().Power, Is.EqualTo(50_000));
    }

    [Test]
    public void TheToolsPurposeAndCut_AreTheBots_AndNoToolIsNeither()
    {
        Assert.That(Of(Laser).Purpose, Is.EqualTo(Mining));
        Assert.That(Of(Laser).CutsPerTick, Is.EqualTo(200_000));
        Assert.That(Of(thruster: Thruster).Purpose, Is.Null);
        Assert.That(Of(thruster: Thruster).CutsPerTick, Is.Zero);
    }

    [Test]
    public void WhatABotLacks_IsReadInOrder_NoTool_Power_ThenFlightAndHoldAtAFieldAlone()
    {
        Assert.That(Of(thruster: Thruster).Lack(atField: true), Is.EqualTo(BotLack.NoTool), "short of power too, and the tool is said first");
        Assert.That(Of(Laser).Lack(atField: true), Is.EqualTo(BotLack.ShortOfPower), "it cannot fly either");
        Assert.That(Of(Laser, power: Core).Lack(atField: true), Is.EqualTo(BotLack.CannotFly));
        Assert.That(Of(Laser, power: Core).Lack(atField: false), Is.EqualTo(BotLack.None), "a timed site needs no flight");
        Assert.That(Of(Laser, Thruster, Core).Lack(atField: true), Is.EqualTo(BotLack.None));

        // Every fitting it needs, and they fill the frame to the last kilogram.
        Assert.That(BotBuilds.Fault(Catalog, Build(Laser, Thruster, FillingCore)), Is.Null, "a full frame may be built");
        var full = Of(Laser, Thruster, FillingCore);
        Assert.That((full.Used, full.Hold), Is.EqualTo((2_400_000L, 0L)));
        Assert.That(full.Lack(atField: true), Is.EqualTo(BotLack.NoHold));
        Assert.That(full.Lack(atField: false), Is.EqualTo(BotLack.None));
        Assert.That((full with { Acceleration = 0, RepairedAcceleration = 0 }).Lack(atField: true), Is.EqualTo(BotLack.CannotFly), "flight is said before the hold");
    }

    [Test]
    public void ExactlyEnoughPower_IsNotShort() =>
        Assert.That((Of(Laser) with { Power = 0 }).Lack(atField: false), Is.EqualTo(BotLack.None));

    [Test]
    public void AThrusterTooWeakToMoveTheMass_CannotFly()
    {
        var reading = Of(Laser, WeakThruster, Core);

        Assert.That(reading.HasThruster, Is.True);
        Assert.That(reading.Acceleration, Is.Zero);
        Assert.That(reading.Lack(atField: true), Is.EqualTo(BotLack.CannotFly));
        Assert.That(Of(Laser, power: Core).HasThruster, Is.False);
    }

    [Test]
    public void FittingsLargerThanTheFrame_AreAFault_GivingBothNumbers() =>
        Assert.That(
            BotBuilds.Fault(Catalog, Build(Laser, Thruster, BigCore)),
            Is.EqualTo("A Hauler has 2,400 kg of space, and these fittings take 2,600 kg."));

    [Test]
    public void FittingsAsLargeAsTheFrame_AreNoFault() =>
        Assert.That(BotBuilds.Fault(Catalog, Build(thruster: Thruster, power: BigCore)), Is.Null);

    [Test]
    public void AFittingInASocketOfAnotherKind_IsAFault() =>
        Assert.That(
            BotBuilds.Fault(Catalog, Build(thruster: Laser)),
            Is.EqualTo("Mining Laser Mk1 does not go in a thruster socket."));

    /// <summary>The words name the size the part is for, which is the frame to put it on; the space has nothing to do with it.</summary>
    [Test]
    public void AFittingForFramesOfAnotherSize_IsAFault_AndOneForAnySize_IsNone()
    {
        static ContentCatalog With(FrameSize frame, FrameSize? part) => Catalog with
        {
            Items = Catalog.Items.Select(i => i.Id == Hauler ? i with { Frame = i.Frame! with { Size = frame } } : i).ToList(),
            Fittings = Catalog.Fittings.Select(f => f.Id == Laser ? f with { Size = part } : f).ToList(),
        };

        Assert.That(BotBuilds.Fault(With(FrameSize.Small, FrameSize.Large), Build(Laser)), Is.EqualTo("Mining Laser Mk1 goes only on a large frame."));
        Assert.That(BotBuilds.Fault(With(FrameSize.Large, FrameSize.Small), Build(Laser)), Is.EqualTo("Mining Laser Mk1 goes only on a small frame."));
        foreach (var size in Enum.GetValues<FrameSize>())
        {
            Assert.That(BotBuilds.Fault(With(size, size), Build(Laser)), Is.Null, $"{size}");
            Assert.That(BotBuilds.Fault(With(size, null), Build(Laser)), Is.Null, $"{size}");
        }
    }

    [Test]
    public void ABuildWithNoTool_IsNoFault()
    {
        Assert.That(BotBuilds.Fault(Catalog, Build(thruster: Thruster)), Is.Null);
        Assert.That(BotBuilds.Fault(Catalog, Build()), Is.Null);
    }

    /// <summary>A build lists every socket its frame declares, in the frame's order: anything else was not made by the game.</summary>
    [Test]
    public void ABuildThatIsNotItsFrames_IsAFault()
    {
        var build = Build(Laser);

        Assert.That(BotBuilds.Fault(Catalog, build with { Frame = new ItemId("barge") }), Does.Contain("barge"));
        Assert.That(BotBuilds.Fault(Catalog, build with { Sockets = build.Sockets.Skip(1).ToList() }), Is.Not.Null, "a socket missing");
        Assert.That(BotBuilds.Fault(Catalog, build with { Sockets = build.Sockets.Reverse().ToList() }), Is.Not.Null, "another order");
        Assert.That(BotBuilds.Fault(Catalog, build with { Sockets = build.Sockets.Append(new("spare", null)).ToList() }), Is.Not.Null, "one too many");
        Assert.That(BotBuilds.Fault(Catalog, Build(new FittingId("lost"))), Does.Contain("lost"));
    }

    [Test]
    public void AnEmptyBuild_HasEverySocketOfItsFrame_InItsOrder()
    {
        var build = BotBuilds.Empty(Catalog, Hauler);

        Assert.That(build.Sockets.Select(s => s.Socket), Is.EqualTo(new[] { "tool", "thruster", "power", "sensor", "defense" }));
        Assert.That(build.Sockets.Select(s => s.Fitting), Is.All.Null);
    }

    [Test]
    public void WithAFitting_ChangesOneSocketAlone_AndASocketTheBuildLacksIsRefused()
    {
        var before = Build(Laser);
        var after = before.With("power", Core);

        Assert.That(after.Sockets.Select(s => s.Fitting), Is.EqualTo(new FittingId?[] { Laser, null, Core, null, null }));
        Assert.That(before.Sockets[2].Fitting, Is.Null, "the build it was made from is unchanged");
        Assert.That(() => before.With("cargo", Core), Throws.ArgumentException);
    }

    [Test]
    public void TwoBuilds_WithTheSameParts_AreEqual()
    {
        Assert.That(Build(Laser, Thruster), Is.EqualTo(Build(Laser, Thruster)));
        Assert.That(Build(Laser, Thruster).GetHashCode(), Is.EqualTo(Build(Laser, Thruster).GetHashCode()));
        Assert.That(Build(Laser, Thruster), Is.Not.EqualTo(Build(Laser)));
        Assert.That(Build(Laser), Is.Not.EqualTo(Build(Laser) with { Frame = new ItemId("barge") }));
    }

    /// <summary>A bot with a hole where its core was is worth telling from a whole one everywhere a build is compared: a plan, a launch and a save.</summary>
    [Test]
    public void ABrokenBuild_IsNotTheWholeOne_AndTheBuildItCameFromIsUntouched()
    {
        var whole = Build(Laser, Thruster, Core);
        var broken = whole.WithBroken("power");

        Assert.That(broken, Is.Not.EqualTo(whole));
        Assert.That(broken, Is.EqualTo(Build(Laser, Thruster, Core).WithBroken("power")));
        Assert.That((whole.IsBroken(), broken.IsBroken()), Is.EqualTo((false, true)));
        Assert.That(broken.Repaired(), Is.EqualTo(whole));
        Assert.That(whole.Repaired(), Is.SameAs(whole));
        Assert.That(broken.Sockets.Single(s => s.Broken), Is.EqualTo(new SocketFitting("power", Core, true)));
    }

    [Test]
    public void AFittingPutIn_IsWhole_AndBreaksNoOther()
    {
        var broken = Build(Laser, Thruster, Core).WithBroken("power").WithBroken("tool");

        Assert.That(broken.With("power", Core), Is.EqualTo(Build(Laser, Thruster, Core).WithBroken("tool")), "the same one, made again");
        Assert.That(broken.With("power", null).Sockets.Single(s => s.Socket == "power"), Is.EqualTo(new SocketFitting("power", null)));
    }

    [Test]
    public void AnEmptySocket_CannotBeBroken()
    {
        var empty = Build(Laser);

        Assert.That(() => empty.WithBroken("power"), Throws.ArgumentException);
        Assert.That(() => empty.WithBroken("cargo"), Throws.ArgumentException);
        Assert.That(BotBuilds.Fault(Catalog, empty with { Sockets = empty.Sockets.Select(s => s with { Broken = true }).ToList() }),
            Is.EqualTo("There is nothing in the thruster socket to be broken."));
        Assert.That(BotBuilds.Fault(Catalog, Build(Laser, Thruster, Core).WithBroken("tool")), Is.Null, "a bot may be broken");
    }

    [Test]
    public void ABrokenFitting_WeighsAndFillsAsItDid_AndDoesNothing()
    {
        var whole = Of(Laser, Thruster, Core);
        BotReading Without(string socket) => BotReading.Of(Catalog, Build(Laser, Thruster, Core).WithBroken(socket));

        foreach (var socket in new[] { "tool", "thruster", "power" })
        {
            var broken = Without(socket);
            Assert.That((broken.Used, broken.Hold, broken.Mass, broken.Purpose), Is.EqualTo((whole.Used, whole.Hold, whole.Mass, whole.Purpose)), socket);
            Assert.That((broken.RepairedPower, broken.RepairedAcceleration), Is.EqualTo((whole.Power, whole.Acceleration)), socket);
        }

        Assert.That((Without("tool").CutsPerTick, Without("tool").Power, Without("tool").ToolIsBroken), Is.EqualTo((0L, whole.Power + 220_000, true)));
        Assert.That((Without("thruster").Acceleration, Without("thruster").Power, Without("thruster").HasThruster), Is.EqualTo((0L, whole.Power + 210_000, true)));
        Assert.That((Without("power").Power, Without("power").IsFed, whole.IsFed), Is.EqualTo((whole.Power - 600_000, false, true)));
        Assert.That((whole.RepairedPower, whole.RepairedAcceleration), Is.EqualTo((whole.Power, whole.Acceleration)));
    }

    /// <summary>A repair is offered for what is told as broken, so a part is told so only where a whole one would do.</summary>
    [Test]
    public void ABrokenPart_IsTheLack_OnlyWhereAWholeOneWouldDo()
    {
        BotLack Lack(BotBuild build, bool atField = true) => BotReading.Of(Catalog, build).Lack(atField);
        var good = Build(Laser, Thruster, Core);

        Assert.That(Lack(good.WithBroken("tool")), Is.EqualTo(BotLack.BrokenTool));
        Assert.That(Lack(good.WithBroken("tool"), atField: false), Is.EqualTo(BotLack.BrokenTool), "it does its work nowhere");
        Assert.That(Lack(good.WithBroken("power"), atField: false), Is.EqualTo(BotLack.BrokenPowerCore));
        Assert.That(Lack(good.WithBroken("thruster")), Is.EqualTo(BotLack.BrokenThruster));
        Assert.That(Lack(good.WithBroken("thruster"), atField: false), Is.EqualTo(BotLack.None), "a timed site needs no flight");

        Assert.That(Lack(Build(Laser, WeakThruster, Core).WithBroken("thruster")), Is.EqualTo(BotLack.CannotFly), "a new one would be as weak");
        Assert.That(Lack(Build(Laser, Thruster).WithBroken("tool")), Is.EqualTo(BotLack.ShortOfPower), "and a new laser as hungry");
        Assert.That(Lack(Build(Laser, Thruster, FillingCore).WithBroken("thruster")), Is.EqualTo(BotLack.BrokenThruster), "before the hold, as flight is");
    }

    /// <summary>A broken thruster draws nothing, so what a whole one would draw keeps no bot from work that needs no thruster.</summary>
    [Test]
    public void ABotFedAsItStands_IsNotShortOfPower_ForWhatItsBrokenPartWouldDraw()
    {
        var whole = Build(Laser, Thruster);
        var catalog = Catalog with
        {
            Items = Catalog.Items
                .Select(i => i.Id == whole.Frame ? i with { Frame = i.Frame! with { Power = -Catalog.Fitting(Laser)!.Power } } : i).ToList(),
        };

        Assert.That(BotReading.Of(catalog, whole).Lack(atField: false), Is.EqualTo(BotLack.ShortOfPower), "fixture");
        var damaged = BotReading.Of(catalog, whole.WithBroken("thruster"));
        Assert.That((damaged.Power, damaged.Lack(atField: false)), Is.EqualTo((0L, BotLack.None)));
    }

    /// <summary>With no site chosen the catalog's own say whether the work wants flight, or a camera bot would read as broken.</summary>
    [Test]
    public void WhatABotLacksAtItsWork_AsksForAThruster_OnlyWhereAFieldTakesItsPurpose()
    {
        var field = Shipped.Catalog.Stratum(DefaultVessel.ShallowRift)!;
        var noThruster = Of(Laser, power: Core);

        Assert.That(noThruster.LackAtItsWork(Catalog with { Strata = new[] { field } }), Is.EqualTo(BotLack.CannotFly));
        Assert.That(noThruster.LackAtItsWork(Catalog with { Strata = new[] { field with { Field = null } } }), Is.EqualTo(BotLack.None), "a timed site");
        Assert.That(noThruster.LackAtItsWork(Catalog with { Strata = new[] { field with { Purpose = new PurposeId("evidence") } } }),
            Is.EqualTo(BotLack.None), "a field for other work");
        Assert.That(Of(power: Core).LackAtItsWork(Catalog with { Strata = new[] { field } }), Is.EqualTo(BotLack.NoTool));
    }
}
