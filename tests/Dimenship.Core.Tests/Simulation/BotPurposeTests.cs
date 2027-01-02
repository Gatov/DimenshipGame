using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// What a bot is for is what its tool is for, and never its frame (bot equipment spec, Decisions 4 and 5): which bots a site
/// takes, which program a new one starts on, and that the frames may be mixed in one crew. Every world here is the shipped vessel
/// over <see cref="Shipped.AnyFrame"/>, where both frames may carry either tool, so a rule that read the frame would answer some bot
/// wrong. What each frame takes as shipped is <c>FrameSizeTests</c>'s.
/// </summary>
public class BotPurposeTests
{
    private static readonly PurposeId Mining = new("mining");
    private static readonly PurposeId Evidence = new("evidence");
    private static readonly ProgramId NearestRock = new("nearest_rock");
    private static readonly StorageId Hangar = DefaultVessel.Hangar;

    private static ContentCatalog Catalog => Shipped.AnyFrame;

    private static BotBuild Set(PurposeId purpose, ItemId frame) => Catalog.Purpose(purpose)!.BasicSets.Single(s => s.Frame == frame);

    private static BotBuild Empty(ItemId frame) => BotBuilds.Empty(Catalog, frame);

    /// <summary>The stocked vessel with its first pad built and these bots in the hangar, enrolled in this order.</summary>
    private static SimulationEngine With(params BotBuild[] builds)
    {
        var state = Shipped.StockedEngine().State;
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Built = true;
        foreach (var build in builds)
        {
            Roster.Put(state, Catalog, Hangar, build);
        }

        return new SimulationEngine(Catalog, state);
    }

    private static CommandResult Launch(SimulationEngine engine, StratumId site, params long[] bots) =>
        engine.Execute(new LaunchExpedition(DefaultVessel.DockA, site, bots.Select(b => new BotId(b)).ToList()));

    private static string? Refusal(CommandResult result) => (result as CommandRefused)?.Reason;

    [Test]
    public void ALaunch_RefusesABotWhoseToolHasAnotherPurpose_ByName()
    {
        var engine = With(Set(Evidence, DefaultVessel.Hauler), Set(Mining, DefaultVessel.Surveyor));

        Assert.That(Refusal(Launch(engine, DefaultVessel.ShallowRift, 1)), Is.EqualTo("HE-K8 is not what Shallow Rift takes."),
            "the frame that mined until now, with a camera");
        Assert.That(Refusal(Launch(engine, DefaultVessel.NativeDayBehind, 2)),
            Is.EqualTo("SM-K8 is not what Native Strata · a day behind takes."));
        Assert.That(Launch(engine, DefaultVessel.ShallowRift, 2), Is.InstanceOf<CommandAccepted>());
    }

    /// <summary>Camouflage spec, Decision 4: the corridor's bot has to pass for a lamp, and nothing else is asked for one.</summary>
    [Test]
    public void TheCorridor_RefusesABotWithNoWholeCamouflage_ByName_AndTakesOneRepaired()
    {
        var set = Set(Evidence, DefaultVessel.Surveyor);
        var engine = With(set.With("defense", null), set.WithBroken("defense"), set.With("defense", new FittingId("armour_plate_mk1")), set.WithBroken("defense").Repaired());

        Assert.That(Refusal(Launch(engine, DefaultVessel.NativeDayBehind, 1)), Is.EqualTo("SE-K8 has no camouflage."));
        Assert.That(Refusal(Launch(engine, DefaultVessel.NativeDayBehind, 2)), Does.EndWith(" has broken camouflage."));
        Assert.That(Refusal(Launch(engine, DefaultVessel.NativeDayBehind, 3)), Does.EndWith(" has no camouflage."), "a plate hides nobody");
        Assert.That(Launch(engine, DefaultVessel.NativeDayBehind, 4), Is.InstanceOf<CommandAccepted>());
    }

    /// <summary>Frame sizes spec, Decision 8: a bot has to hold itself up in the corridor, and a thruster made for the void does not.</summary>
    [Test]
    public void TheCorridor_RefusesABotWithNoWholeHoverEngine_ByName_AndTakesOneRepaired()
    {
        var set = Set(Evidence, DefaultVessel.Surveyor);
        var broken = set.WithBroken("thruster");
        var thrust = set.With("thruster", new FittingId("compact_thruster")).With("power", new FittingId("power_core_mk1"));
        var engine = With(set.With("thruster", null), broken, thrust, broken.Repaired());

        Assert.That(Refusal(Launch(engine, DefaultVessel.NativeDayBehind, 1)), Is.EqualTo("SE-K8 has no hover engine."));
        Assert.That(Refusal(Launch(engine, DefaultVessel.NativeDayBehind, 2)), Does.EndWith(" has a broken thruster."));
        Assert.That(Refusal(Launch(engine, DefaultVessel.NativeDayBehind, 3)), Does.EndWith(" has no hover engine."));
        Assert.That(Launch(engine, DefaultVessel.NativeDayBehind, 4), Is.InstanceOf<CommandAccepted>());
    }

    [Test]
    public void ABotsLackAtItsWork_NamesTheEngineBeforeTheCamouflage_AndOnlyWhereThereIsGravity()
    {
        BotLack LackOf(BotBuild build, ContentCatalog catalog) => BotReading.Of(catalog, build).LackAtItsWork(catalog);
        var bare = Set(Evidence, DefaultVessel.Surveyor).With("thruster", null).With("defense", null);
        var weightless = Shipped.Catalog with { Strata = Shipped.Catalog.Strata.Select(s => s with { HasGravity = false }).ToList() };

        Assert.That(LackOf(bare, Shipped.Catalog), Is.EqualTo(BotLack.NoHoverEngine));
        Assert.That(LackOf(bare, weightless), Is.EqualTo(BotLack.NoCamouflage));
        Assert.That(LackOf(bare.With("tool", null), Shipped.Catalog), Is.EqualTo(BotLack.NoTool));
    }

    [Test]
    public void ABotsLackAtItsWork_SaysThatNothingHidesIt_OnlyWhereItsSitesAskIt()
    {
        BotLack LackOf(BotBuild build, ContentCatalog catalog) => BotReading.Of(catalog, build).LackAtItsWork(catalog);
        var bare = Set(Evidence, DefaultVessel.Surveyor).With("defense", null);
        var open = Shipped.Catalog with { Strata = Shipped.Catalog.Strata.Select(s => s with { Disguise = null }).ToList() };

        Assert.That(LackOf(bare, Shipped.Catalog), Is.EqualTo(BotLack.NoCamouflage));
        Assert.That(LackOf(bare, open), Is.EqualTo(BotLack.None));
        Assert.That(LackOf(bare.With("tool", null), Shipped.Catalog), Is.EqualTo(BotLack.NoTool));
        Assert.That(LackOf(Set(Mining, DefaultVessel.Hauler), Shipped.Catalog), Is.EqualTo(BotLack.None), "a miner hides from nobody");
    }

    [Test]
    public void ALaunch_RefusesABotWithNoTool_ByName()
    {
        var engine = With(Set(Mining, DefaultVessel.Hauler), Empty(DefaultVessel.Hauler));

        Assert.That(Refusal(Launch(engine, DefaultVessel.ShallowRift, 1, 2)), Is.EqualTo("H-K8 has no tool."));
        Assert.That(Refusal(Launch(engine, DefaultVessel.NativeDayBehind, 2)), Is.EqualTo("H-K8 has no tool."));
        Assert.That(engine.Available(Hangar, DefaultVessel.Hauler), Is.EqualTo(2_000), "a refusal changes nothing");
    }

    /// <summary>The bots are named surveyor first, so a manifest in the catalog's order would be seen.</summary>
    [Test]
    public void ACrew_MayMixFrames_AndEachUnitLeavesAndComesHomeAsItsOwn()
    {
        var engine = With(Set(Mining, DefaultVessel.Hauler), Set(Mining, DefaultVessel.Surveyor), Set(Mining, DefaultVessel.Hauler));

        Assert.That(Refusal(Launch(engine, DefaultVessel.ShallowRift, 2, 1)), Is.Null);

        var mission = engine.State.Missions.Missions.Single();
        Assert.That(mission.Manifest, Is.EqualTo(new[]
        {
            new ItemAmount(DefaultVessel.Surveyor, 1_000), new ItemAmount(DefaultVessel.Hauler, 1_000),
        }));
        Assert.That(mission.Builds, Is.EqualTo(new[] { Set(Mining, DefaultVessel.Surveyor), Set(Mining, DefaultVessel.Hauler) }));
        Assert.That(
            (engine.Available(Hangar, DefaultVessel.Hauler), engine.Available(Hangar, DefaultVessel.Surveyor)), Is.EqualTo((1_000L, 0L)));
        Roster.AssertHolds(engine);

        FieldVessel.UntilDelivered(engine);

        Assert.That(
            (engine.Available(Hangar, DefaultVessel.Hauler), engine.Available(Hangar, DefaultVessel.Surveyor)), Is.EqualTo((2_000L, 1_000L)));
        Assert.That(engine.Snapshot.Bots.Select(b => (b.Name, b.Hangar)), Is.EqualTo(new[]
        {
            ("HM-K8", (StorageId?)Hangar), ("SM-K8", Hangar), ("HM-B3", Hangar),
        }));
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.EqualTo(8_000_000));
        Roster.AssertHolds(engine);
    }

    /// <summary>A crew called back is put away as it was taken: each unit of the frame it is, and each bot in the hangar by name.</summary>
    [Test]
    public void ACrewOfBothFrames_CalledBack_IsInTheHangarAsItWas()
    {
        var engine = With(Set(Mining, DefaultVessel.Hauler), Set(Mining, DefaultVessel.Surveyor), Set(Mining, DefaultVessel.Hauler));
        var before = engine.Snapshot.Bots;
        Assert.That(Refusal(Launch(engine, DefaultVessel.ShallowRift, 2, 1)), Is.Null);

        Assert.That(Refusal(engine.Execute(new CancelExpedition(engine.State.Missions.Missions.Single().Id))), Is.Null);

        Assert.That(engine.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Cancelled));
        Assert.That(
            (engine.Available(Hangar, DefaultVessel.Hauler), engine.Available(Hangar, DefaultVessel.Surveyor)), Is.EqualTo((2_000L, 1_000L)));
        Assert.That(engine.Snapshot.Bots, Is.EqualTo(before));
        Roster.AssertHolds(engine);
    }

    [Test]
    public void ACrewOfBothFrames_SavedWhileAway_ComesHomeAsTheSameWorld()
    {
        var straight = With(Set(Mining, DefaultVessel.Hauler), Set(Mining, DefaultVessel.Surveyor), Set(Mining, DefaultVessel.Hauler));
        Assert.That(Refusal(Launch(straight, DefaultVessel.ShallowRift, 2, 1)), Is.Null);
        straight.Advance(60);
        Assert.That(straight.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Working), "fixture: saved at the site");

        var read = WorldSave.Read(WorldSave.Write(Catalog, straight.State), Catalog, new[] { Shipped.StockedVessel });
        Assert.That(read.Errors, Is.Empty);
        var loaded = new SimulationEngine(Catalog, read.State!);
        Roster.AssertHolds(loaded);

        FieldVessel.UntilDelivered(straight);
        FieldVessel.UntilDelivered(loaded);

        Roster.AssertHolds(loaded);
        Assert.That(
            (loaded.Available(Hangar, DefaultVessel.Hauler), loaded.Available(Hangar, DefaultVessel.Surveyor)), Is.EqualTo((2_000L, 1_000L)));
        Assert.That(WorldSave.Write(Catalog, loaded.State), Is.EqualTo(WorldSave.Write(Catalog, straight.State)));
    }

    [Test]
    public void ABotWithNoTool_AndOneWithTheCamera_KeepNoProgram()
    {
        var engine = With(Empty(DefaultVessel.Hauler), Set(Evidence, DefaultVessel.Hauler));

        Assert.That(engine.Snapshot.Bots.Select(b => (b.Purpose, b.Program)),
            Is.EqualTo(new[] { ((PurposeId?)null, (ProgramId?)null), (Evidence, null) }));
        Assert.That(Refusal(engine.Execute(new SetBotProgram(new BotId(1), NearestRock))), Is.EqualTo("H-K8 has no tool."));
        Assert.That(Refusal(engine.Execute(new SetBotProgram(new BotId(2), NearestRock))),
            Is.EqualTo("'Nearest Rock' is no program for story missions."));
    }

    [Test]
    public void ANewBotOfAPurpose_StartsOnThatPurposesProgram_WhateverItsFrame()
    {
        var engine = With(Set(Mining, DefaultVessel.Hauler));
        var written = (CommandAccepted)engine.Execute(new AddProgram(ProgramFor.OfPurpose(Mining), "Spread Out", FieldVessel.SpreadOut));
        Assert.That(engine.Execute(new SetNewBotProgram(Mining, written.Program!.Value)), Is.InstanceOf<CommandAccepted>());

        Roster.Put(engine.State, Catalog, Hangar, Set(Mining, DefaultVessel.Surveyor));
        Roster.Put(engine.State, Catalog, Hangar, Set(Mining, DefaultVessel.Hauler));
        engine.Advance(1);

        Assert.That(engine.Snapshot.Bots.Select(b => b.Program), Is.EqualTo(new ProgramId?[] { NearestRock, written.Program, written.Program }));
        Assert.That(engine.Snapshot.NewBotPrograms, Is.EqualTo(new Dictionary<PurposeId, ProgramId> { [Mining] = written.Program.Value, [new PurposeId("combat")] = new ProgramId("basic_fighter") }),
            "one entry a purpose with programs, and the camera's has none");
    }

    /// <summary>The free ones are one purpose's, in roster order, and no more of a frame than the hangar has free.</summary>
    [Test]
    public void TheHangarsFreeBots_AreOnePurposes_OfEitherFrame()
    {
        var engine = With(
            Set(Mining, DefaultVessel.Hauler), Set(Evidence, DefaultVessel.Hauler), Set(Mining, DefaultVessel.Surveyor), Empty(DefaultVessel.Hauler));

        Assert.That(HangarBots.Free(engine.Snapshot, Hangar, Mining).Select(b => b.Name), Is.EqualTo(new[] { "HM-K8", "SM-K8" }));
        Assert.That(HangarBots.Free(engine.Snapshot, Hangar, Evidence).Select(b => b.Name), Is.EqualTo(new[] { "HE-K8" }));
    }
}
