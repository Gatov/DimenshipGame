using Dimenship.Core.Content;
using Dimenship.Core.Planning;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The publisher demo's expeditions (spec D7), crewed from the hangar (launch holoscreen spec
/// Decision 7): a launch takes the site's bot out of the pad's hangar, and the return puts the bot
/// back in the hangar and what the site yields in the pad's hold, both parts or neither. Between
/// them the craft prepares, flies out, works and flies home (spec D13), each phase ending on its
/// own tick, and waits in <see cref="MissionPhase.Unloading"/> while either destination has no
/// room for its part. A refusal changes nothing, down to the snapshot's reference.
/// </summary>
public class ExpeditionTests
{
    private static readonly ItemId Bot = new("bot");
    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly StorageId PadHold = new("pad_hold");
    private static readonly StorageId Hangar = new("hangar");
    private static readonly ExecutorId Pad = new("pad");
    private static readonly ExecutorId Smelter = new("smelter");
    private static readonly StratumId Rift = new("rift");

    private const long Transit = 10;
    private const long Work = 30;

    /// <summary>Launch to landing: preparing, out, working, home.</summary>
    private const long Trip = SimulationEngine.LaunchPreparationTicks + 2 * Transit + Work;

    /// <summary>Bulky filler: 999 of it leaves a thousandth of a full-hold storage free.</summary>
    private static readonly ItemId Slag = new("Slag");

    /// <summary>
    /// A pad crewed from a hangar that starts with <paramref name="bots"/>, and a site that needs
    /// one bot and yields 500 ore. <paramref name="botCapacity"/> is how much bot a full-hold
    /// storage holds, so 1000 makes a hangar with room for one bot and no more.
    /// </summary>
    private static WorldBuilder Vessel(
        bool built = true, long bots = 1_000, long botCapacity = 1_000_000, bool withHangar = true, int botLimit = 1) =>
        new WorldBuilder()
            .Item(Bot, holdCapacity: botCapacity, bot: true)
            .Item(Ore)
            .Item(Slag, holdCapacity: 1_000)
            .Storage(Hold)
            .Storage(PadHold)
            .Storage(Hangar, StorageArchetype.FullHold, bots > 0 ? new[] { new ItemAmount(Bot, bots) } : Array.Empty<ItemAmount>())
            .Producer(Pad, FacilityType.MissionDock, null, storage: PadHold, builtAtStart: built,
                hangar: withHangar ? Hangar : null)
            .Producer(Smelter, FacilityType.MatterReactor, null)
            .Stratum(Rift, MissionKind.Mining, new[] { new ItemAmount(Bot, 1_000) },
                new[] { new ItemAmount(Ore, 500) }, transitTicks: Transit, workTicks: Work, botLimit: botLimit)
            .Stratum(Survey, MissionKind.Investigation, Array.Empty<ItemAmount>(),
                Array.Empty<ItemAmount>(), transitTicks: Transit, workTicks: Work, botLimit: 2);

    /// <summary>A site that requires no bot, whose limit of two a crewless trip can never use.</summary>
    private static readonly StratumId Survey = new("survey");

    private static readonly StratumId Belt = new("belt");

    /// <summary>Bulky rock: 1000 of it fills a full-hold storage, so a fill is a share anyone can read.</summary>
    private static readonly ItemId Rock = new("rock");

    /// <summary>
    /// A vessel with a sortie site: 500 rock in loads of 200, seven ticks a sortie, from a pad whose
    /// craft holds <paramref name="craftHold"/> and whose hold starts with <paramref name="slag"/>.
    /// </summary>
    private static WorldBuilder BeltVessel(long? craftHold, long slag = 0) =>
        new WorldBuilder()
            .Item(Bot, holdCapacity: 1_000_000, bot: true)
            .Item(Rock, holdCapacity: 1_000)
            .Item(Slag, holdCapacity: 1_000)
            .Storage(Hold)
            .Storage(PadHold, StorageArchetype.FullHold,
                slag > 0 ? new[] { new ItemAmount(Slag, slag) } : Array.Empty<ItemAmount>())
            .Storage(Hangar, StorageArchetype.FullHold, new ItemAmount(Bot, 1_000))
            .Producer(Pad, FacilityType.MissionDock, null, storage: PadHold, craftHold: craftHold, hangar: Hangar)
            .Stratum(Belt, MissionKind.Mining, new[] { new ItemAmount(Bot, 1_000) },
                new ItemAmount(Rock, 500), transitTicks: Transit, new SortiePlan(Load: 200, Ticks: 7));

    [Test]
    public void ASortieSite_WorksForItsSortiesTimesTheirTicks()
    {
        var engine = BeltVessel(craftHold: 1_000).Engine();
        engine.Execute(new LaunchExpedition(Pad, Belt));
        var mission = engine.State.Missions.Missions.Single();

        engine.Advance(SimulationEngine.LaunchPreparationTicks + Transit);
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Working));

        engine.Advance(3 * 7 - 1);
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Working), "three sorties of seven ticks");
        engine.Advance(1);
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Inbound));
    }

    [Test]
    public void ACraftHoldBelowTheAmount_LandsOnlyTheHold()
    {
        var engine = BeltVessel(craftHold: 300).Engine();
        engine.Execute(new LaunchExpedition(Pad, Belt));

        engine.Advance(SimulationEngine.LaunchPreparationTicks + 2 * Transit + 2 * 7);

        Assert.That(engine.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered),
            "two sorties carry the hold's 300, so the trip is two sorties long");
        Assert.That(engine.Available(PadHold, Rock), Is.EqualTo(300));
    }

    [Test]
    public void ACraftHoldBelowTheAmount_IsWhatTheLaunchChecksRoomFor()
    {
        // 600 slag leaves 40% of the pad's hold: room for the craft hold's 300 rock (30%), not the
        // site's 500 (50%).
        var engine = BeltVessel(craftHold: 300, slag: 600).Engine();

        Assert.That(engine.Execute(new LaunchExpedition(Pad, Belt)), Is.InstanceOf<CommandAccepted>());
    }

    [Test]
    public void ADockWithNoCraftHold_LandsTheWholeYield()
    {
        var engine = BeltVessel(craftHold: null).Engine();
        engine.Execute(new LaunchExpedition(Pad, Belt));

        engine.Advance(SimulationEngine.LaunchPreparationTicks + 2 * Transit + 3 * 7);

        Assert.That(engine.Available(PadHold, Rock), Is.EqualTo(500));
    }

    [Test]
    public void ALaunch_TakesTheBotFromThePadsHangar_AndRecordsAMission()
    {
        var engine = Vessel(bots: 3_000).Engine();
        engine.Advance(3);
        var tick = engine.State.Clock.Tick;

        var result = engine.Execute(new LaunchExpedition(Pad, Rift));

        Assert.That(result, Is.InstanceOf<CommandAccepted>());
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(2_000), "one bot left the hangar");
        Assert.That(engine.State.Vessel.Storages.Single(s => s.Id == PadHold).Stock, Is.Empty,
            "the pad's hold is untouched: no bot was ever there");
        var mission = engine.State.Missions.Missions.Single();
        Assert.That(mission.Target, Is.EqualTo(Rift));
        Assert.That(mission.Kind, Is.EqualTo(MissionKind.Mining));
        Assert.That(mission.Dock, Is.EqualTo(Pad));
        Assert.That(mission.DepartedAtTick, Is.EqualTo(tick));
        Assert.That(mission.Manifest, Is.EqualTo(new[] { new ItemAmount(Bot, 1_000) }));
        Assert.That(mission.Destination, Is.EqualTo(PadHold));
        Assert.That(mission.Group, Is.Empty);
        Assert.That(mission.ForPlan, Is.Null);
        Assert.That(mission.RngStream, Is.Zero);
        Assert.That(
            engine.Snapshot.RecentEvents.Count(e =>
                e.Code == EventCode.ExpeditionLaunched && e.Category == EventCategory.Logistics
                && e.Subject == Pad.Value && e.Data["mission"] == mission.Id.Value),
            Is.EqualTo(1));
    }

    [Test]
    public void ALaunch_StartsPreparing_AndEndsPreparationAfterTheConstant()
    {
        var engine = Vessel().Engine();
        engine.Advance(3);
        var tick = engine.State.Clock.Tick;

        engine.Execute(new LaunchExpedition(Pad, Rift));

        var mission = engine.State.Missions.Missions.Single();
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Preparing));
        Assert.That(mission.ArrivesAtTick, Is.EqualTo(tick + SimulationEngine.LaunchPreparationTicks));
        Assert.That(engine.Available(Hangar, Bot), Is.Zero, "the bots are aboard the craft while it prepares");
    }

    [Test]
    public void AMission_PassesThroughEveryTimedPhase_OnItsTick()
    {
        var engine = Vessel().Engine();
        engine.Advance(3);
        engine.Execute(new LaunchExpedition(Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();

        foreach (var (from, length, to, next) in new[]
                 {
                     (MissionPhase.Preparing, SimulationEngine.LaunchPreparationTicks, MissionPhase.Outbound, Transit),
                     (MissionPhase.Outbound, Transit, MissionPhase.Working, Work),
                     (MissionPhase.Working, Work, MissionPhase.Inbound, Transit),
                 })
        {
            engine.Advance(length - 1);
            Assert.That(mission.Phase, Is.EqualTo(from), $"{from} lasts its whole {length} ticks");

            engine.Advance(1);
            Assert.That(mission.Phase, Is.EqualTo(to), $"{from} ends on its tick");
            Assert.That(mission.ArrivesAtTick, Is.EqualTo(engine.State.Clock.Tick + next), $"{to} lasts {next} ticks");
            Assert.That(engine.Available(PadHold, Ore), Is.Zero, "nothing lands before the craft is home");
        }

        engine.Advance(Transit - 1);
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Inbound));

        engine.Advance(1);
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Delivered), "a craft home with room lands the tick it docks");
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(1_000));
        Assert.That(engine.Available(PadHold, Ore), Is.EqualTo(500));
        Assert.That(engine.Snapshot.RecentEvents.Count(e => e.Code == EventCode.ExpeditionLaunched), Is.EqualTo(1));
        Assert.That(engine.Snapshot.RecentEvents.Count(e => e.Code == EventCode.ExpeditionReturned), Is.EqualTo(1),
            "no phase change emits an event: the journal reads two lines per trip");
    }

    [Test]
    public void APad_WithAMissionPreparingOrWorking_RefusesASecondLaunch()
    {
        var engine = Vessel(bots: 2_000).Engine();
        Assert.That(engine.Execute(new LaunchExpedition(Pad, Rift)), Is.InstanceOf<CommandAccepted>());
        Assert.That(engine.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Preparing));

        AssertRefused(engine, new LaunchExpedition(Pad, Rift), "'pad' already has an expedition away.");

        engine.Advance(SimulationEngine.LaunchPreparationTicks + Transit);
        Assert.That(engine.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Working));

        AssertRefused(engine, new LaunchExpedition(Pad, Rift), "'pad' already has an expedition away.");
    }

    [Test]
    public void ALaunch_IsRefused_AndChangesNothing_WhenThePadIsNotBuilt()
    {
        AssertRefused(Vessel(built: false).Engine(), new LaunchExpedition(Pad, Rift), "'pad' is not built yet.");
    }

    [Test]
    public void ALaunch_IsRefused_ForAFacilityThatIsNotALaunchPad()
    {
        AssertRefused(Vessel().Engine(), new LaunchExpedition(Smelter, Rift), "'smelter' is not a launch pad.");
    }

    [Test]
    public void ALaunch_IsRefused_ForAFacilityTheVesselDoesNotHave()
    {
        AssertRefused(Vessel().Engine(), new LaunchExpedition(new ExecutorId("nowhere"), Rift), "No facility 'nowhere' aboard.");
    }

    [Test]
    public void ALaunch_IsRefused_ForASiteTheCatalogDoesNotHave()
    {
        AssertRefused(Vessel().Engine(), new LaunchExpedition(Pad, new StratumId("moon")), "No site 'moon' in the catalog.");
    }

    [Test]
    public void ALaunch_IsRefused_WhenTheHangarHoldsTooFewFreeBots_NamingTheHangar()
    {
        AssertRefused(
            Vessel(bots: 400).Engine(), new LaunchExpedition(Pad, Rift),
            $"'hangar' has {Units.Format(400)} bot free to send; the site needs {Units.Format(1_000)}.");
    }

    [Test]
    public void ALaunch_IsRefused_ForAPadWithNoHangar()
    {
        AssertRefused(
            Vessel(withHangar: false).Engine(), new LaunchExpedition(Pad, Rift),
            "'pad' has no hangar to launch from.");
    }

    [Test]
    public void ALaunch_IsRefused_WhileThePadHasAnExpeditionAway()
    {
        var engine = Vessel(bots: 2_000).Engine();
        Assert.That(engine.Execute(new LaunchExpedition(Pad, Rift)), Is.InstanceOf<CommandAccepted>());

        AssertRefused(engine, new LaunchExpedition(Pad, Rift), "'pad' already has an expedition away.");
    }

    [Test]
    public void ALaunch_TakesFreeStockOnly_SoStockHeldForAPlanIsRefused()
    {
        var engine = Vessel().Engine();
        engine.State.Claims.Change(new PlanId(7), Hangar, Bot, 1_000);

        AssertRefused(
            engine, new LaunchExpedition(Pad, Rift),
            $"'hangar' has {Units.Format(0)} bot free to send; the site needs {Units.Format(1_000)}.");
    }

    [Test]
    public void AReturn_PutsTheBotInTheHangar_AndTheYieldInThePadsHold_OnItsTick()
    {
        var engine = Vessel().Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();

        engine.Advance(Trip - 1);

        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Inbound));
        Assert.That(engine.Available(PadHold, Ore), Is.Zero);
        Assert.That(engine.Available(Hangar, Bot), Is.Zero);

        engine.Advance(1);

        Assert.That(engine.State.Clock.Tick, Is.EqualTo(mission.ArrivesAtTick));
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(1_000), "the bot is back in the hangar");
        Assert.That(engine.Available(PadHold, Bot), Is.Zero, "and never in the pad's hold");
        Assert.That(engine.Available(PadHold, Ore), Is.EqualTo(500), "the yield lands in the pad's hold");
        Assert.That(engine.Available(Hangar, Ore), Is.Zero);
        Assert.That(
            engine.Snapshot.RecentEvents.Count(e =>
                e.Code == EventCode.ExpeditionReturned && e.Category == EventCategory.Logistics
                && e.Subject == Pad.Value && e.Data["mission"] == mission.Id.Value),
            Is.EqualTo(1));
    }

    [Test]
    public void AReturnWithNoRoom_WaitsInUnloading_NotInbound()
    {
        // A full hold of slag, written past the room the return holds back: the ore cannot land,
        // and the bot, which has room in the hangar, must not land without it.
        var engine = Vessel().Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();
        var padHold = engine.State.Vessel.Storages.Single(s => s.Id == PadHold);
        padHold.Stock.Add(new StoredItem(Slag, 1_000));

        engine.Advance(Trip);

        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Unloading), "the craft is home; only the hold is not ready");
        Assert.That(engine.Snapshot.Missions.Single().PhaseEndsAtTick, Is.Null, "unloading lasts until it fits, not to a tick");
        Assert.That(engine.Available(Hangar, Bot), Is.Zero, "nothing of the cargo was deposited");
        Assert.That(engine.Available(PadHold, Ore), Is.Zero, "nothing of the cargo was deposited");
        Assert.That(engine.Snapshot.RecentEvents.Any(e => e.Code == EventCode.ExpeditionReturned), Is.False);

        engine.Advance(3);
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Unloading), "it keeps waiting while the hold stays full");
        AssertRefused(engine, new LaunchExpedition(Pad, Rift), "'pad' already has an expedition away.");

        padHold.Stock[padHold.Stock.FindIndex(x => x.Item == Slag)] = new StoredItem(Slag, 0);
        engine.Advance(1);

        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(1_000));
        Assert.That(engine.Available(PadHold, Ore), Is.EqualTo(500));
        Assert.That(engine.Snapshot.RecentEvents.Count(e => e.Code == EventCode.ExpeditionReturned), Is.EqualTo(1));
    }

    [Test]
    public void AReturnWhoseBotCannotFitTheHangar_WaitsInUnloading_AndLandsNeitherPart()
    {
        // A hangar with room for one bot, filled behind the launch's back past the room the return
        // holds there: the ore has room in the pad's hold, and must not land without the bot.
        var engine = Vessel(botCapacity: 1_000).Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();
        var hangar = engine.State.Vessel.Storages.Single(s => s.Id == Hangar);
        hangar.Stock[hangar.Stock.FindIndex(x => x.Item == Bot)] = new StoredItem(Bot, 1_000);

        engine.Advance(Trip + 3);

        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Unloading), "the craft is home; only the hangar is not ready");
        Assert.That(engine.Available(PadHold, Ore), Is.Zero, "the yield waits aboard with the bot");
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(1_000), "the hangar holds only what was written there");
        Assert.That(engine.Snapshot.RecentEvents.Any(e => e.Code == EventCode.ExpeditionReturned), Is.False);

        hangar.Stock[hangar.Stock.FindIndex(x => x.Item == Bot)] = new StoredItem(Bot, 0);
        engine.Advance(1);

        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(1_000));
        Assert.That(engine.Available(PadHold, Ore), Is.EqualTo(500));
    }

    [Test]
    public void ABotAssembledWhileAnotherIsAway_WaitsAtTheBeltHead_AndTheReturnLands()
    {
        // A hangar with room for one bot, that bot away, and a second bot already made in the
        // factory's buffer and sent up the factory's line to the hangar. Without the room held back
        // for the return, the new bot takes it and the returning one waits for good; with it, the
        // new bot waits in the factory's buffer, its transfer reading a full destination, because a
        // line books room when it loads (co-input spec Decision 1). It once froze at the belt head.
        var factory = new ExecutorId("factory");
        var factoryBuffer = new StorageId("factory_buffer");
        var line = new ExecutorId("hangar_link");
        var assemble = new SchematicId("assemble_bot");
        var engine = Vessel(botCapacity: 1_000)
            .Schematic(assemble, new ItemAmount(Bot, 1_000), FacilityType.Factory, inputs: new[] { new ItemAmount(Ore, 10) })
            .Storage(factoryBuffer, StorageArchetype.FullHold, new ItemAmount(Bot, 1_000))
            .Producer(factory, FacilityType.Factory, null, storage: factoryBuffer)
            .Transport(line, factoryBuffer, Hangar, throughputPerTick: 1_000, lengthTicks: 2)
            .Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();
        engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Transfer(Bot, 1_000, factoryBuffer, Hangar)), line);

        engine.Advance(Trip - 1);

        var hauler = engine.Snapshot.Transports.Single(t => t.Id == line);
        Assert.That(hauler.Status, Is.EqualTo(ExecutorStatus.NothingToCarry), "the new bot waits at its source");
        Assert.That(hauler.BlockReason, Is.Null, "nothing aboard, nothing frozen");
        Assert.That(engine.Snapshot.Tasks.Single(t => t.Action is Transfer).LastReason, Is.EqualTo(PostponeReason.DestinationFull));
        Assert.That(engine.Available(factoryBuffer, Bot), Is.EqualTo(1_000));
        Assert.That(engine.Available(Hangar, Bot), Is.Zero, "the returning bot's room was never taken");

        engine.Advance(1);

        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Delivered), "the return lands on its tick");
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(1_000), "one bot: the one that came home");
        Assert.That(engine.Available(PadHold, Ore), Is.EqualTo(500));
    }

    [Test]
    public void ReturnedCargo_IsPickedUpByAnOutboundLine_TheTickItLands()
    {
        var padOut = new ExecutorId("pad_out");
        var engine = Vessel()
            .Transport(padOut, PadHold, Hold, throughputPerTick: 100, lengthTicks: 3)
            .Transfer(Ore, 500, PadHold, Hold, padOut)
            .Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));

        engine.Advance(Trip - 1);
        Assert.That(engine.Snapshot.Transports.Single(t => t.Id == padOut).Parcels, Is.Empty);

        engine.Advance(1);

        Assert.That(engine.Snapshot.Transports.Single(t => t.Id == padOut).Parcels, Is.Not.Empty,
            "a return is an unload, and runs before transport loads");
    }

    [Test]
    public void AReturn_LeavesNoClaimShortWhileFreeStockSitsBesideIt()
    {
        // A plan that will haul the site's ore away from the pad: its need at the pad's hold has
        // nothing inbound, so ore landing there must be held for it the tick it lands.
        var padOut = new ExecutorId("pad_out");
        var engine = Vessel()
            .Transport(padOut, PadHold, Hold, throughputPerTick: 100, lengthTicks: 3)
            .Engine();
        engine.Commit(new ProductionPlan(
            new ItemAmount(Ore, 500),
            Hold,
            new[] { new PlannedTask(new TaskScript(Array.Empty<Condition>(), new Transfer(Ore, 500, PadHold, Hold)), padOut, 0) },
            Array.Empty<Unplannable>(),
            0));
        engine.Execute(new LaunchExpedition(Pad, Rift));

        engine.Advance(Trip);

        Assert.That(engine.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.ClaimInvariantViolations(), Is.Empty);
    }

    [Test]
    public void APad_CanLaunchAgain_OnceItsExpeditionIsDelivered()
    {
        var engine = Vessel().Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));

        engine.Advance(Trip);
        var again = engine.Execute(new LaunchExpedition(Pad, Rift));

        Assert.That(again, Is.InstanceOf<CommandAccepted>());
        Assert.That(engine.State.Missions.Missions.Select(m => m.Phase),
            Is.EqualTo(new[] { MissionPhase.Delivered, MissionPhase.Preparing }));
        Assert.That(engine.Available(Hangar, Bot), Is.Zero, "the bot that came home went out again");
        Assert.That(engine.Available(PadHold, Ore), Is.EqualTo(500), "the first trip's ore stays");
    }

    [Test]
    public void ALaunch_IsRefused_WhenThePadsHoldCouldNotTakeWhatTheSiteSendsBack()
    {
        // Slag fills the pad's hold. The bot coming back has room in the hangar; the ore never
        // would in the hold, so the launch is refused rather than sent on a trip whose return
        // could only wait.
        var engine = Vessel().Engine();
        engine.State.Vessel.Storages.Single(s => s.Id == PadHold).Stock.Add(new StoredItem(Slag, 1_000));
        engine.Advance(1);

        AssertRefused(engine, new LaunchExpedition(Pad, Rift), "'pad' has no room in its hold for what rift sends back.");
    }

    [Test]
    public void AFeedIntoThePad_LeavesRoomForAnExpeditionAway_SoTheReturnLandsOnItsTick()
    {
        // Without the room held back, the feed fills the pad's hold with slag while the bot is
        // away, and the return waits for room nobody will make. With it, the slag the yield
        // needs room for waits at its source: a line books room when it loads, and loads none of
        // the yield's (co-input spec Decision 1). It once waited on the belt, frozen.
        var feed = new ExecutorId("pad_in");
        var engine = Vessel()
            .Storage(new StorageId("slag_heap"), StorageArchetype.FullHold, new ItemAmount(Slag, 1_000))
            .Transport(feed, new StorageId("slag_heap"), PadHold, throughputPerTick: 1_000)
            .Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));
        engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Transfer(Slag, 1_000, new StorageId("slag_heap"), PadHold)), feed);

        engine.Advance(Trip);

        Assert.That(engine.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Available(PadHold, Ore), Is.EqualTo(500));
        Assert.That(engine.Available(PadHold, Slag), Is.LessThan(1_000), "the last of the slag waits at its source");
    }

    [Test]
    public void ACancel_WhilePreparing_PutsTheBotBackInTheHangar()
    {
        var engine = Vessel().Engine();
        engine.Advance(3);
        engine.Execute(new LaunchExpedition(Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();
        engine.Advance(4);

        var result = engine.Execute(new CancelExpedition(mission.Id));

        Assert.That(result, Is.InstanceOf<CommandAccepted>());
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Cancelled));
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(1_000), "the whole manifest is back in the hangar");
        Assert.That(engine.Free(Hangar, Bot), Is.EqualTo(1_000), "and free to be sent or planned again");
        Assert.That(engine.Available(PadHold, Bot), Is.Zero, "and never in the pad's hold");
        Assert.That(engine.Available(PadHold, Ore), Is.Zero, "the site was never reached, so it yielded nothing");
        Assert.That(engine.Snapshot.Missions.Single().Phase, Is.EqualTo(MissionPhase.Cancelled));
        Assert.That(engine.Snapshot.Missions.Single().PhaseEndsAtTick, Is.Null);
        Assert.That(
            engine.Snapshot.RecentEvents.Count(e =>
                e.Code == EventCode.ExpeditionCancelled && e.Category == EventCategory.Logistics
                && e.Subject == Pad.Value && e.Data["mission"] == mission.Id.Value),
            Is.EqualTo(1));
        Assert.That(engine.ClaimInvariantViolations(), Is.Empty);

        Assert.That(engine.Execute(new LaunchExpedition(Pad, Rift)), Is.InstanceOf<CommandAccepted>(),
            "a cancelled mission is not under way, so the pad can launch again");
        Assert.That(engine.State.Missions.Missions.Select(m => m.Phase),
            Is.EqualTo(new[] { MissionPhase.Cancelled, MissionPhase.Preparing }));
    }

    [Test]
    public void ACancel_OnTheLastTickOfPreparation_IsAccepted()
    {
        var engine = Vessel().Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();
        engine.Advance(SimulationEngine.LaunchPreparationTicks - 1);
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Preparing));

        Assert.That(engine.Execute(new CancelExpedition(mission.Id)), Is.InstanceOf<CommandAccepted>());
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Cancelled));
    }

    [Test]
    public void ACancel_OnceTheCraftHasLeft_IsRefused_AndNothingChanges()
    {
        var engine = Vessel().Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();
        engine.Advance(SimulationEngine.LaunchPreparationTicks);
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Outbound));

        AssertRefused(
            engine, new CancelExpedition(mission.Id),
            "The craft to rift has left; only a craft still preparing can be called back.");

        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Outbound));
    }

    [Test]
    public void ACancel_OfNoSuchMission_IsRefused()
    {
        var engine = Vessel().Engine();

        AssertRefused(engine, new CancelExpedition(new MissionId(99)), "No mission 99.");
    }

    [Test]
    public void ACancel_OfAFinishedMission_IsRefused()
    {
        var engine = Vessel().Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();
        engine.Advance(Trip);
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Delivered));

        AssertRefused(
            engine, new CancelExpedition(mission.Id),
            "The craft to rift has left; only a craft still preparing can be called back.");
    }

    [Test]
    public void ACancelledMission_IsKept_AndHoldsNoRoom()
    {
        // A full hold's worth of slag on its way to the pad. While the mission is under way the
        // yield's room is held back, so the feed cannot take it; once cancelled, the ore is not
        // coming, so that room is free to a delivery again.
        var feed = new ExecutorId("pad_in");
        var heap = new StorageId("slag_heap");
        var engine = Vessel()
            .Storage(heap, StorageArchetype.FullHold, new ItemAmount(Slag, 1_000))
            .Transport(feed, heap, PadHold, throughputPerTick: 1_000)
            .Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();
        engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Transfer(Slag, 1_000, heap, PadHold)), feed);

        engine.Advance(3);
        Assert.That(engine.Available(PadHold, Slag), Is.LessThan(1_000), "the reserved room keeps some of the slag out while the mission is under way");

        engine.Execute(new CancelExpedition(mission.Id));
        engine.Advance(5);

        Assert.That(engine.State.Missions.Missions, Has.Count.EqualTo(1), "a cancelled mission stays in the ledger");
        Assert.That(engine.Available(PadHold, Slag), Is.EqualTo(1_000), "and holds no room: the slag lands now");
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(1_000));
    }

    [Test]
    public void ACancel_OffersTheBotsToOutstandingClaims()
    {
        // A plan that will haul bots out of the hangar to a second pad's hangar: its need there has
        // nothing inbound while the bots are aboard, so the bots a cancel puts back must be held for
        // it that tick.
        var otherHangar = new StorageId("other_hangar");
        var hangarOut = new ExecutorId("hangar_out");
        var engine = Vessel()
            .Storage(new StorageId("other_pad_hold"))
            .Storage(otherHangar)
            .Producer(new ExecutorId("other_pad"), FacilityType.MissionDock, null,
                storage: new StorageId("other_pad_hold"), hangar: otherHangar)
            .Transport(hangarOut, Hangar, otherHangar, throughputPerTick: 100, lengthTicks: 3)
            .Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();
        var plan = engine.Commit(new ProductionPlan(
            new ItemAmount(Bot, 1_000),
            otherHangar,
            new[] { new PlannedTask(new TaskScript(Array.Empty<Condition>(), new Transfer(Bot, 1_000, Hangar, otherHangar)), hangarOut, 0) },
            Array.Empty<Unplannable>(),
            0));
        Assert.That(engine.State.Claims.Held(plan.Plan, Hangar, Bot), Is.Zero, "the bots are away, so nothing is held yet");

        engine.Execute(new CancelExpedition(mission.Id));

        Assert.That(engine.State.Claims.Held(plan.Plan, Hangar, Bot), Is.EqualTo(1_000), "the plan receives the returned bots");
        Assert.That(engine.Free(Hangar, Bot), Is.Zero);
        Assert.That(engine.ClaimInvariantViolations(), Is.Empty);
    }

    [Test]
    public void LaunchingTwo_TakesTwoFromTheHangar_AndBothComeHome()
    {
        var engine = ShippedPadWithBots(2);
        var mixBefore = engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix);
        var launchedAt = engine.State.Clock.Tick;

        var result = engine.Execute(new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.ShallowRift, Bots: 2));

        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        Assert.That(engine.Available(DefaultVessel.Hangar, DefaultVessel.ExtractionBot), Is.Zero, "both bots left the hangar");
        var mission = engine.State.Missions.Missions.Single();
        Assert.That(mission.Manifest, Is.EqualTo(new[] { new ItemAmount(DefaultVessel.ExtractionBot, 2_000) }),
            "one entry for the item, carrying the whole crew");
        Assert.That(engine.Snapshot.Missions.Single().Work.Bots, Is.EqualTo(2));
        Assert.That(engine.Snapshot.Missions.Single().Work.Rounds, Is.EqualTo(2));

        engine.Advance(129);
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Inbound), "two rounds of forty, so the trip is 130 ticks");

        engine.Advance(1);
        Assert.That(engine.State.Clock.Tick, Is.EqualTo(launchedAt + 130));
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Available(DefaultVessel.Hangar, DefaultVessel.ExtractionBot), Is.EqualTo(2_000), "both bots are home");
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.EqualTo(mixBefore + 80_000),
            "the yield is the site's, whatever the crew");
        Assert.That(engine.ClaimInvariantViolations(), Is.Empty);
    }

    [Test]
    public void LaunchingThreeToTheRift_IsRefused_NamingTheLimit()
    {
        var engine = ShippedPadWithBots(3);

        AssertShippedRefused(engine, new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.ShallowRift, Bots: 3),
            "'Launch Pad 1' can send 1 to 2 bots to Shallow Rift.");
    }

    [Test]
    public void LaunchingTwoToTheArchive_IsRefused()
    {
        var engine = ShippedPadWithBots(2, DefaultVessel.EvidenceBot);

        AssertShippedRefused(engine, new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.NativeDayBehind, Bots: 2),
            "'Launch Pad 1' can send only 1 bot to Native Strata · a day behind.", DefaultVessel.EvidenceBot);
    }

    [Test]
    public void LaunchingTwo_WithOneFree_IsRefused_ForTheTotal()
    {
        AssertRefused(
            Vessel(botLimit: 2).Engine(), new LaunchExpedition(Pad, Rift, Bots: 2),
            $"'hangar' has {Units.Format(1_000)} bot free to send; the site needs {Units.Format(2_000)}.");
    }

    [Test]
    public void LaunchingZero_IsRefused()
    {
        AssertRefused(Vessel(botLimit: 2).Engine(), new LaunchExpedition(Pad, Rift, Bots: 0), "'pad' can send 1 to 2 bots to rift.");
        AssertRefused(Vessel(botLimit: 2).Engine(), new LaunchExpedition(Pad, Rift, Bots: -1), "'pad' can send 1 to 2 bots to rift.");
    }

    [Test]
    public void TheCount_IsBoundedByThePadsBays_AsWellAsTheSitesLimit()
    {
        var engine = Vessel(bots: 3_000, botLimit: 3).Engine();

        AssertRefused(engine, new LaunchExpedition(Pad, Rift, Bots: 3), "'pad' can send 1 to 2 bots to rift.");
        Assert.That(engine.Execute(new LaunchExpedition(Pad, Rift, Bots: 2)), Is.InstanceOf<CommandAccepted>());
    }

    [Test]
    public void TheCount_IsCheckedBeforeTheStock()
    {
        AssertRefused(Vessel(bots: 0, botLimit: 2).Engine(), new LaunchExpedition(Pad, Rift, Bots: 3),
            "'pad' can send 1 to 2 bots to rift.");
    }

    [Test]
    public void ASiteThatRequiresNoBot_LaunchesOne_AndRefusesMore()
    {
        var engine = Vessel(bots: 2_000).Engine();

        AssertRefused(engine, new LaunchExpedition(Pad, Survey, Bots: 2), "'pad' can send only 1 bot to survey.");
        Assert.That(engine.Execute(new LaunchExpedition(Pad, Survey)), Is.InstanceOf<CommandAccepted>());
        Assert.That(engine.State.Missions.Missions.Single().Manifest, Is.Empty, "a crewless trip takes nothing");
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(2_000));
        Assert.That(engine.Snapshot.Missions.Single().Work.Bots, Is.EqualTo(1), "a manifest with no bot reads as a crew of one");
    }

    [Test]
    public void CancellingATwoBotLaunch_PutsBothBack()
    {
        var engine = Vessel(bots: 2_000, botLimit: 2).Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift, Bots: 2));
        var mission = engine.State.Missions.Missions.Single();
        Assert.That(engine.Available(Hangar, Bot), Is.Zero);

        var result = engine.Execute(new CancelExpedition(mission.Id));

        Assert.That(result, Is.InstanceOf<CommandAccepted>());
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(2_000), "both bots are back");
        Assert.That(engine.Free(Hangar, Bot), Is.EqualTo(2_000));
        Assert.That(engine.ClaimInvariantViolations(), Is.Empty);
    }

    /// <summary>
    /// The shipped vessel with Launch Pad 1 built and <paramref name="count"/> whole bots of
    /// <paramref name="bot"/> (the extraction bot unless named) seeded in the hangar, as a test seeds
    /// a crew rather than assembles one.
    /// </summary>
    private static SimulationEngine ShippedPadWithBots(int count, ItemId? bot = null)
    {
        var state = Shipped.State();
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Built = true;
        state.Vessel.Storages.Single(s => s.Id == DefaultVessel.Hangar).Stock
            .Add(new StoredItem(bot ?? DefaultVessel.ExtractionBot, count * 1_000L));
        return new SimulationEngine(Shipped.Catalog, state);
    }

    private static void AssertShippedRefused(SimulationEngine engine, Command command, string sentence, ItemId? bot = null)
    {
        var item = bot ?? DefaultVessel.ExtractionBot;
        var stock = engine.Available(DefaultVessel.Hangar, item);
        var before = engine.Snapshot;

        var result = engine.Execute(command);

        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo(sentence));
        Assert.That(engine.State.Missions.Missions, Is.Empty);
        Assert.That(engine.Available(DefaultVessel.Hangar, item), Is.EqualTo(stock));
        Assert.That(engine.Snapshot, Is.SameAs(before));
    }

    private static void AssertRefused(SimulationEngine engine, Command command, string sentence)
    {
        var stock = engine.Available(Hangar, Bot);
        var missions = engine.State.Missions.Missions.Count;
        var before = engine.Snapshot;

        var result = engine.Execute(command);

        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo(sentence));
        Assert.That(engine.State.Missions.Missions, Has.Count.EqualTo(missions));
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(stock));
        Assert.That(engine.Snapshot, Is.SameAs(before));
    }
}
