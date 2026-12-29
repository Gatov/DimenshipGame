using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Trips;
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
            .Worker(Bot, botCapacity)
            .Item(Ore)
            .Item(Slag, holdCapacity: 1_000)
            .Storage(Hold)
            .Storage(PadHold)
            .Storage(Hangar, StorageArchetype.FullHold, bots > 0 ? new[] { new ItemAmount(Bot, bots) } : Array.Empty<ItemAmount>())
            .Producer(Pad, FacilityType.MissionDock, null, storage: PadHold, builtAtStart: built,
                hangar: withHangar ? Hangar : null)
            .Producer(Smelter, FacilityType.MatterReactor, null)
            .Stratum(Rift, MissionKind.Mining, WorldBuilder.Work,
                new[] { new ItemAmount(Ore, 500) }, transitTicks: Transit, workTicks: Work, botLimit: botLimit)
            .Stratum(Survey, MissionKind.Investigation, null,
                Array.Empty<ItemAmount>(), transitTicks: Transit, workTicks: Work, botLimit: 2);

    /// <summary>A site that takes no bot, whose limit of two a crewless trip can never use.</summary>
    private static readonly StratumId Survey = new("survey");

    private static readonly StratumId Belt = new("belt");

    /// <summary>Bulky rock: 1000 of it fills a full-hold storage, so a fill is a share anyone can read.</summary>
    private static readonly ItemId Rock = new("rock");

    /// <summary>The bot a belt is mined by: it mines, so the test builder's Nearest Rock is its program.</summary>
    private static readonly ItemId Miner = new("hauler");

    /// <summary>
    /// A vessel with a small field site, of two or three rocks holding 500 kg at the least, from a pad whose craft holds
    /// <paramref name="craftHold"/> and whose hold, full at 1,000 kg of either item, starts with <paramref name="slag"/>.
    /// </summary>
    private static WorldBuilder BeltVessel(long? craftHold, long slag = 0) =>
        new WorldBuilder()
            .Miner(Miner, carries: 100_000, cutsPerTick: 50_000, acceleration: 10_000, turnTicks: 1)
            .Item(Rock, holdCapacity: 1_000_000)
            .Item(Slag, holdCapacity: 1_000_000)
            .Storage(Hold)
            .Storage(PadHold, StorageArchetype.FullHold,
                slag > 0 ? new[] { new ItemAmount(Slag, slag) } : Array.Empty<ItemAmount>())
            .Storage(Hangar, StorageArchetype.FullHold, new ItemAmount(Miner, 1_000))
            .Producer(Pad, FacilityType.MissionDock, null, storage: PadHold, craftHold: craftHold, hangar: Hangar)
            .Stratum(Belt, MissionKind.Mining, FieldVessel.Mining,
                Rock, transitTicks: Transit, new FieldRules(
                    new TargetKindId("rock"), new long[] { 200_000, 300_000 }, LeastTotal: 500_000, Fewest: 2, Most: 3, Near: 40_000,
                    Far: 110_000, Side: 20_000, Gap: 34_000, Stand: 20_000, UnloadTicks: 1, WorkLimit: 600));

    /// <summary>The work of a trip launched: what the site, the pad, the crew and the seed come to, asked apart from the engine.</summary>
    private static long WorkOf(SimulationEngine engine, long? craftHold)
    {
        var mission = engine.State.Missions.Missions.Single();
        var catalog = engine.Catalog;
        var dock = catalog.Facility(engine.State.Vessel.Facilities.Single(f => f.Id == Pad).Archetype)!;
        Assert.That(dock.CraftHold, Is.EqualTo(craftHold), "fixture");
        return FieldRun.Of(catalog.Stratum(Belt)!, dock, new[] { new CrewMember(WorldBuilder.MinerBuild(Miner), mission.Crew.Single()) }, catalog, mission.FieldSeed!.Value).WorkTicks;
    }

    [Test]
    public void AFieldSite_WorksForItsRun()
    {
        var engine = BeltVessel(craftHold: 400_000).Engine();
        engine.Execute(Launches.Of(engine, Pad, Belt));
        var mission = engine.State.Missions.Missions.Single();

        engine.Advance(SimulationEngine.LaunchPreparationTicks + Transit);
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Working));

        var work = WorkOf(engine, craftHold: 400_000);
        Assert.That(work, Is.GreaterThan(4 * 10), "four loads of 100 kg, each fetched from 20 m or more");
        engine.Advance(work - 1);
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Working));
        engine.Advance(1);
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Inbound));
    }

    [Test]
    public void ACraftHoldBelowTheAmount_LandsOnlyWhatFits()
    {
        var engine = BeltVessel(craftHold: 330_000).Engine();
        engine.Execute(Launches.Of(engine, Pad, Belt));

        engine.Advance(SimulationEngine.LaunchPreparationTicks + 2 * Transit + WorkOf(engine, craftHold: 330_000));

        Assert.That(engine.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Available(PadHold, Rock), Is.EqualTo(330_000), "three loads of 100 kg and 30 of a fourth");
    }

    [Test]
    public void ACraftHoldBelowTheAmount_IsWhatTheLaunchChecksRoomFor()
    {
        // 600 kg of slag leaves 40% of the pad's hold: room for the craft hold's 300 kg of rock (30%), not the
        // site's 500 (50%).
        var engine = BeltVessel(craftHold: 300_000, slag: 600_000).Engine();

        Assert.That(engine.Execute(Launches.Of(engine, Pad, Belt)), Is.InstanceOf<CommandAccepted>());
    }

    [Test]
    public void ADockWithNoCraftHold_LandsTheLeastTotal_WhichTheLaunchMadeRoomFor()
    {
        var engine = BeltVessel(craftHold: null).Engine();
        engine.Execute(Launches.Of(engine, Pad, Belt));

        engine.Advance(SimulationEngine.LaunchPreparationTicks + 2 * Transit + WorkOf(engine, craftHold: null));

        Assert.That(engine.Available(PadHold, Rock), Is.EqualTo(500_000));
    }

    [Test]
    public void ALaunch_TakesTheBotFromThePadsHangar_AndRecordsAMission()
    {
        var engine = Vessel(bots: 3_000).Engine();
        engine.Advance(3);
        var tick = engine.State.Clock.Tick;

        var result = engine.Execute(Launches.Of(engine, Pad, Rift));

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
        Assert.That(mission.FieldSeed, Is.Null, "a timed site grows no field");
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

        engine.Execute(Launches.Of(engine, Pad, Rift));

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
        engine.Execute(Launches.Of(engine, Pad, Rift));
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
        Assert.That(engine.Execute(Launches.Of(engine, Pad, Rift)), Is.InstanceOf<CommandAccepted>());
        Assert.That(engine.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Preparing));

        AssertRefused(engine, Launches.Of(engine, Pad, Rift), "'pad' already has an expedition away.");

        engine.Advance(SimulationEngine.LaunchPreparationTicks + Transit);
        Assert.That(engine.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Working));

        AssertRefused(engine, Launches.Of(engine, Pad, Rift), "'pad' already has an expedition away.");
    }

    [Test]
    public void ALaunch_IsRefused_AndChangesNothing_WhenThePadIsNotBuilt()
    {
        AssertRefused(Vessel(built: false).Engine(), e => Launches.Of(e, Pad, Rift), "'pad' is not built yet.");
    }

    [Test]
    public void ALaunch_IsRefused_ForAFacilityThatIsNotALaunchPad()
    {
        AssertRefused(Vessel().Engine(), e => Launches.Of(e, Smelter, Rift), "'smelter' is not a launch pad.");
    }

    [Test]
    public void ALaunch_IsRefused_ForAFacilityTheVesselDoesNotHave()
    {
        AssertRefused(Vessel().Engine(), e => Launches.Of(e, new ExecutorId("nowhere"), Rift), "No facility 'nowhere' aboard.");
    }

    [Test]
    public void ALaunch_IsRefused_ForASiteTheCatalogDoesNotHave()
    {
        AssertRefused(Vessel().Engine(), e => Launches.Of(e, Pad, new StratumId("moon")), "No site 'moon' in the catalog.");
    }

    [Test]
    public void AnUnknownBot_IsRefused()
    {
        // 0.4 of a bot is on its way in: it is nobody yet, so a launch has nobody to name.
        AssertRefused(Vessel(bots: 400).Engine(), _ => new LaunchExpedition(Pad, Rift, new[] { new BotId(1) }), "There is no bot 1.");
    }

    [Test]
    public void ALaunch_FliesTheBotsItNames_EachFromItsBay()
    {
        var engine = Vessel(bots: 3_000, botLimit: 2).Engine();

        var result = engine.Execute(new LaunchExpedition(Pad, Rift, new[] { new BotId(3), new BotId(1) }));

        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        var mission = engine.State.Missions.Missions.Single();
        Assert.That(mission.Bots, Is.EqualTo(new[] { new BotId(3), new BotId(1) }), "in bay order, whatever the roster's");
        Assert.That(mission.Bays, Is.EqualTo(new[] { 1, 2 }));
        Assert.That(mission.Manifest, Is.EqualTo(new[] { new ItemAmount(Bot, 2_000) }));
        Assert.That(engine.State.Bots.Bots.Select(b => b.Hangar), Is.EqualTo(new StorageId?[] { null, Hangar, null }));
        Roster.AssertHolds(engine);
    }

    [Test]
    public void ABotThatIsAway_IsRefused_ByName()
    {
        var other = new ExecutorId("other_pad");
        var engine = Vessel(bots: 2_000)
            .Storage(new StorageId("other_hold"))
            .Producer(other, FacilityType.MissionDock, null, storage: new StorageId("other_hold"), hangar: Hangar)
            .Engine();
        Assert.That(engine.Execute(new LaunchExpedition(other, Rift, new[] { new BotId(1) })), Is.InstanceOf<CommandAccepted>());

        AssertRefused(engine, new LaunchExpedition(Pad, Rift, new[] { new BotId(1) }), "BW-K8 is not in the hangar.");
        Assert.That(engine.Execute(new LaunchExpedition(Pad, Rift, new[] { new BotId(2) })), Is.InstanceOf<CommandAccepted>(), "its brother is");
    }

    [Test]
    public void ABotInAnotherPadsHangar_IsNotInThisOnes()
    {
        var far = new StorageId("far_hangar");
        var engine = Vessel(bots: 0)
            .Storage(new StorageId("other_hold"))
            .Storage(far, StorageArchetype.FullHold, new ItemAmount(Bot, 1_000))
            .Producer(new ExecutorId("other_pad"), FacilityType.MissionDock, null, storage: new StorageId("other_hold"), hangar: far)
            .Engine();

        AssertRefused(engine, new LaunchExpedition(Pad, Rift, new[] { new BotId(1) }), "BW-K8 is not in the hangar.");
    }

    [Test]
    public void ABotNamedTwice_IsRefused()
    {
        AssertRefused(
            Vessel(bots: 2_000, botLimit: 2).Engine(), _ => new LaunchExpedition(Pad, Rift, new[] { new BotId(1), new BotId(1) }),
            "BW-K8 is named twice.");
    }

    [Test]
    public void ABotForAnotherPurpose_IsRefused_ByName()
    {
        var state = Shipped.State();
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Built = true;
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.Surveyor, 1);
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.Hauler, 1);
        var engine = new SimulationEngine(Shipped.Catalog, state);

        AssertShippedRefused(engine, new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.ShallowRift, new[] { new BotId(1) }),
            "SE-K8 is not what Shallow Rift takes.", DefaultVessel.Surveyor);
        AssertShippedRefused(engine, new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.NativeDayBehind, new[] { new BotId(2) }),
            "HM-K8 is not what Native Strata · a day behind takes.");
    }

    [Test]
    public void ARefusedLaunch_ChangesNothing_AndDrawsNoSeed()
    {
        var engine = FieldVessel.Builder().Engine();
        var before = WorldSave.Write(engine.Catalog, engine.State);
        var bot = new BotId(1);

        foreach (var bots in new[] { new[] { new BotId(9) }, new[] { bot, bot }, new[] { bot, new BotId(9) }, Array.Empty<BotId>() })
        {
            Assert.That(engine.Execute(new LaunchExpedition(FieldVessel.Pad, FieldVessel.Rift, bots)), Is.InstanceOf<CommandRefused>());
            Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(before), "roster, stock and streams as they were");
        }
    }

    [Test]
    public void AnEvidenceBot_IsLaunchedByName_AndTheCrewOfProgramsIsEmpty()
    {
        var engine = ShippedPadWithBots(2, DefaultVessel.Surveyor);

        var result = engine.Execute(new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.NativeDayBehind, new[] { new BotId(2) }));

        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        var mission = engine.State.Missions.Missions.Single();
        Assert.That(mission.Bots, Is.EqualTo(new[] { new BotId(2) }));
        Assert.That(mission.Crew, Is.Empty);
    }

    /// <summary>The wording is the one a count had, read off how many bots are named.</summary>
    [Test]
    public void TheCountAndBayRefusals_ReadAsTheyDid()
    {
        var engine = Vessel(bots: 3_000, botLimit: 2).Engine();
        var (first, second, third) = (new BotId(1), new BotId(2), new BotId(3));

        AssertRefused(engine, new LaunchExpedition(Pad, Rift, Array.Empty<BotId>()), "'pad' can send 1 to 2 bots to rift.");
        AssertRefused(engine, new LaunchExpedition(Pad, Rift, new[] { first, second, third }), "'pad' can send 1 to 2 bots to rift.");
        AssertRefused(engine, new LaunchExpedition(Pad, Rift, new[] { first, second }, new[] { 1 }),
            "2 bots go to rift, and 1 bays were named for them.");
        AssertRefused(engine, new LaunchExpedition(Pad, Rift, new[] { first, second }, new[] { 2, 1 }), "Bays 2, 1 are not in bay order.");
        AssertRefused(engine, new LaunchExpedition(Pad, Rift, new[] { first }, new[] { 3 }), "'pad' sends bots from bays 1 to 2, not bay 3.");
    }

    [Test]
    public void ALaunch_IsRefused_ForAPadWithNoHangar()
    {
        AssertRefused(
            Vessel(withHangar: false).Engine(), e => Launches.Of(e, Pad, Rift),
            "'pad' has no hangar to launch from.");
    }

    [Test]
    public void ALaunch_IsRefused_WhileThePadHasAnExpeditionAway()
    {
        var engine = Vessel(bots: 2_000).Engine();
        Assert.That(engine.Execute(Launches.Of(engine, Pad, Rift)), Is.InstanceOf<CommandAccepted>());

        AssertRefused(engine, Launches.Of(engine, Pad, Rift), "'pad' already has an expedition away.");
    }

    [Test]
    public void ALaunch_TakesFreeStockOnly_SoABotSetAsideForADeliveryIsRefused()
    {
        // A delivery out of the hangar not yet loaded sets its bot aside (free is the amount less
        // what unloaded calls and deliveries take), so the launch does not send it away from under it.
        var engine = Vessel().Engine();
        SetAsideABot(engine);

        AssertRefused(
            engine, Launches.Of(engine, Pad, Rift),
            "'hangar' has ×0 bot free to send; the launch takes ×1.");
    }

    [Test]
    public void AReturn_PutsTheBotInTheHangar_AndTheYieldInThePadsHold_OnItsTick()
    {
        var engine = Vessel().Engine();
        engine.Execute(Launches.Of(engine, Pad, Rift));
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
    public void ATripThatIsHome_SaysWhenItDocked()
    {
        // The hold is full when the craft docks, so it waits a few ticks before it is delivered: the docking tick is
        // the tick it came home, and not the tick its cargo found room.
        var engine = Vessel().Engine();
        engine.Advance(4);
        engine.Execute(Launches.Of(engine, Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();
        var padHold = engine.State.Vessel.Storages.Single(s => s.Id == PadHold);
        padHold.Stock.Add(new StoredItem(Slag, 1_000));

        engine.Advance(Trip);

        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Unloading), "fixture: docked, and waiting for room");
        Assert.That(engine.Snapshot.Missions.Single().DockedAtTick, Is.EqualTo(4 + Trip));

        padHold.Stock[padHold.Stock.FindIndex(x => x.Item == Slag)] = new StoredItem(Slag, 0);
        engine.Advance(3);

        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Snapshot.Missions.Single().DockedAtTick, Is.EqualTo(4 + Trip), "the same tick once the cargo has landed");
    }

    [Test]
    public void ATripStillOut_SaysNoDockingTick()
    {
        var engine = Vessel().Engine();
        engine.Execute(Launches.Of(engine, Pad, Rift));
        var seen = new List<MissionPhase>();

        for (var tick = 0; tick < Trip; tick++)
        {
            var mission = engine.Snapshot.Missions.Single();
            seen.Add(mission.Phase);
            Assert.That(mission.DockedAtTick, Is.Null, $"{mission.Phase}, {tick} ticks after the launch");
            engine.Advance(1);
        }

        Assert.That(seen.Distinct(), Is.EqualTo(new[]
        {
            MissionPhase.Preparing, MissionPhase.Outbound, MissionPhase.Working, MissionPhase.Inbound,
        }), "fixture: every phase before the docking was read");
    }

    [Test]
    public void ACancelledTrip_SaysNone()
    {
        var engine = Vessel().Engine();
        engine.Execute(Launches.Of(engine, Pad, Rift));
        engine.Advance(4);

        engine.Execute(new CancelExpedition(engine.State.Missions.Missions.Single().Id));
        engine.Advance(Trip);

        Assert.That(engine.Snapshot.Missions.Single().Phase, Is.EqualTo(MissionPhase.Cancelled));
        Assert.That(engine.Snapshot.Missions.Single().DockedAtTick, Is.Null);
    }

    /// <summary>The docking tick is read off what a mission already saves, so a save holds nothing new for it.</summary>
    [Test]
    public void TheDockingTick_SurvivesASave()
    {
        var builder = Vessel();
        var engine = builder.Engine();
        engine.Advance(4);
        engine.Execute(Launches.Of(engine, Pad, Rift));
        engine.Advance(Trip + 20);
        Assert.That(engine.Snapshot.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered), "fixture: home");

        var save = WorldSave.Write(engine.Catalog, engine.State);
        var read = WorldSave.Read(save, engine.Catalog, new[] { builder.Scenario() });
        Assert.That(read.Errors, Is.Empty);
        var loaded = new SimulationEngine(engine.Catalog, read.State!);

        Assert.That(loaded.Snapshot.Missions.Single().DockedAtTick, Is.EqualTo(4 + Trip));
        Assert.That(WorldSave.CurrentVersion, Is.EqualTo(21));
        Assert.That(save, Does.Not.Contain("docked").IgnoreCase, "nothing new is saved for it");
    }

    [Test]
    public void AReturnWithNoRoom_WaitsInUnloading_NotInbound()
    {
        // A full hold of slag, written past the room the return holds back: the ore cannot land,
        // and the bot, which has room in the hangar, must not land without it.
        var engine = Vessel().Engine();
        engine.Execute(Launches.Of(engine, Pad, Rift));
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
        AssertRefused(engine, Launches.Of(engine, Pad, Rift), "'pad' already has an expedition away.");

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
        engine.Execute(Launches.Of(engine, Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();
        var hangar = engine.State.Vessel.Storages.Single(s => s.Id == Hangar);
        Roster.Put(engine.State, engine.Catalog, Hangar, Bot, 1);

        engine.Advance(Trip + 3);

        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Unloading), "the craft is home; only the hangar is not ready");
        Assert.That(engine.Available(PadHold, Ore), Is.Zero, "the yield waits aboard with the bot");
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(1_000), "the hangar holds only what was written there");
        Assert.That(engine.Snapshot.RecentEvents.Any(e => e.Code == EventCode.ExpeditionReturned), Is.False);

        hangar.Stock[hangar.Stock.FindIndex(x => x.Item == Bot)] = new StoredItem(Bot, 0);
        engine.State.Bots.Bots.RemoveAll(b => b.Hangar == Hangar);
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
        var engine = Vessel(botCapacity: 1_000)
            .Storage(factoryBuffer, StorageArchetype.FullHold, new ItemAmount(Bot, 1_000))
            // Not a room: a room would send the bot home itself, and the haul under test is the scenario's.
            .Producer(factory, FacilityType.Factory, null, storage: factoryBuffer, commandable: false)
            .Transport(line, factoryBuffer, Hangar, throughputPerTick: 1_000, lengthTicks: 2)
            .Transfer(Bot, 1_000, factoryBuffer, Hangar, line)
            .Engine();
        engine.Execute(Launches.Of(engine, Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();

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
        engine.Execute(Launches.Of(engine, Pad, Rift));

        engine.Advance(Trip - 1);
        Assert.That(engine.Snapshot.Transports.Single(t => t.Id == padOut).Parcels, Is.Empty);

        engine.Advance(1);

        Assert.That(engine.Snapshot.Transports.Single(t => t.Id == padOut).Parcels, Is.Not.Empty,
            "a return is an unload, and runs before transport loads");
    }

    [Test]
    public void APad_CanLaunchAgain_OnceItsExpeditionIsDelivered()
    {
        var engine = Vessel().Engine();
        engine.Execute(Launches.Of(engine, Pad, Rift));

        engine.Advance(Trip);
        var again = engine.Execute(Launches.Of(engine, Pad, Rift));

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

        AssertRefused(engine, Launches.Of(engine, Pad, Rift), "'pad' has no room in its hold for what rift sends back.");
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
            .Transfer(Slag, 1_000, new StorageId("slag_heap"), PadHold, feed)
            .Engine();
        engine.Execute(Launches.Of(engine, Pad, Rift));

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
        engine.Execute(Launches.Of(engine, Pad, Rift));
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

        Assert.That(engine.Execute(Launches.Of(engine, Pad, Rift)), Is.InstanceOf<CommandAccepted>(),
            "a cancelled mission is not under way, so the pad can launch again");
        Assert.That(engine.State.Missions.Missions.Select(m => m.Phase),
            Is.EqualTo(new[] { MissionPhase.Cancelled, MissionPhase.Preparing }));
    }

    [Test]
    public void ACancel_OnTheLastTickOfPreparation_IsAccepted()
    {
        var engine = Vessel().Engine();
        engine.Execute(Launches.Of(engine, Pad, Rift));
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
        engine.Execute(Launches.Of(engine, Pad, Rift));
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
        engine.Execute(Launches.Of(engine, Pad, Rift));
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
            .Transfer(Slag, 1_000, heap, PadHold, feed)
            .Engine();
        engine.Execute(Launches.Of(engine, Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();

        engine.Advance(3);
        Assert.That(engine.Available(PadHold, Slag), Is.LessThan(1_000), "the reserved room keeps some of the slag out while the mission is under way");

        engine.Execute(new CancelExpedition(mission.Id));
        engine.Advance(5);

        Assert.That(engine.State.Missions.Missions, Has.Count.EqualTo(1), "a cancelled mission stays in the ledger");
        Assert.That(engine.Available(PadHold, Slag), Is.EqualTo(1_000), "and holds no room: the slag lands now");
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(1_000));
    }

    [Test]
    public void LaunchingTwo_TakesTwoFromTheHangar_AndBothComeHome()
    {
        var engine = ShippedPadWithBots(2);
        var mixBefore = engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix);
        var launchedAt = engine.State.Clock.Tick;

        var result = engine.Execute(Launches.Of(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift, 2));

        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        Assert.That(engine.Available(DefaultVessel.Hangar, DefaultVessel.Hauler), Is.Zero, "both bots left the hangar");
        var mission = engine.State.Missions.Missions.Single();
        Assert.That(mission.Manifest, Is.EqualTo(new[] { new ItemAmount(DefaultVessel.Hauler, 2_000) }),
            "one entry for the item, carrying the whole crew");
        Assert.That(engine.Snapshot.Missions.Single().Bays, Is.EqualTo(new[] { 1, 2 }));

        var trip = FieldVessel.Trip(FieldVessel.FirstWorkOfTwo);
        engine.Advance(trip - 1);
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Inbound), "142 ticks of work on Nearest Rock, so the trip is 192 ticks");
        Assert.That(engine.Snapshot.Missions.Single().Run!.Bots, Has.Count.EqualTo(2));

        engine.Advance(1);
        Assert.That(engine.State.Clock.Tick, Is.EqualTo(launchedAt + trip));
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Available(DefaultVessel.Hangar, DefaultVessel.Hauler), Is.EqualTo(2_000), "both bots are home");
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.EqualTo(mixBefore + 8_000_000),
            "the yield is the site's, whatever the crew");
    }

    [Test]
    public void LaunchingThreeToTheRift_IsRefused_NamingTheLimit()
    {
        var engine = ShippedPadWithBots(3);

        AssertShippedRefused(engine, Launches.Of(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift, 3),
            "'Launch Pad 1' can send 1 to 2 bots to Shallow Rift.");
    }

    [Test]
    public void LaunchingTwoToTheArchive_IsRefused()
    {
        var engine = ShippedPadWithBots(2, DefaultVessel.Surveyor);

        AssertShippedRefused(engine, Launches.Of(engine, DefaultVessel.DockA, DefaultVessel.NativeDayBehind, 2),
            "'Launch Pad 1' can send only 1 bot to Native Strata · a day behind.", DefaultVessel.Surveyor);
    }

    [Test]
    public void LaunchingTwo_WithOneFree_IsRefused_ForTheTotal()
    {
        // Both are in the hangar by name, and one is set aside for a delivery not loaded yet.
        var engine = Vessel(bots: 2_000, botLimit: 2).Engine();
        SetAsideABot(engine);

        AssertRefused(engine, Launches.Of(engine, Pad, Rift, 2), "'hangar' has ×1 bot free to send; the launch takes ×2.");
    }

    [Test]
    public void LaunchingZero_IsRefused()
    {
        AssertRefused(Vessel(botLimit: 2).Engine(), e => Launches.Of(e, Pad, Rift, 0), "'pad' can send 1 to 2 bots to rift.");
    }

    [Test]
    public void TheCount_IsBoundedByThePadsBays_AsWellAsTheSitesLimit()
    {
        var engine = Vessel(bots: 3_000, botLimit: 3).Engine();

        AssertRefused(engine, Launches.Of(engine, Pad, Rift, 3), "'pad' can send 1 to 2 bots to rift.");
        Assert.That(engine.Execute(Launches.Of(engine, Pad, Rift, 2)), Is.InstanceOf<CommandAccepted>());
    }

    [Test]
    public void TheCount_IsCheckedBeforeTheStock()
    {
        AssertRefused(Vessel(bots: 0, botLimit: 2).Engine(), e => Launches.Of(e, Pad, Rift, 3),
            "'pad' can send 1 to 2 bots to rift.");
    }

    [Test]
    public void ASiteThatTakesNoBot_IsFlownToByNobody()
    {
        var engine = Vessel(bots: 2_000).Engine();

        AssertRefused(engine, new LaunchExpedition(Pad, Survey, new[] { new BotId(1), new BotId(2) }), "'pad' can send only 1 bot to survey.");
        AssertRefused(engine, new LaunchExpedition(Pad, Survey, new[] { new BotId(1) }), "BW-K8 is not what survey takes.");
        Assert.That(engine.Execute(new LaunchExpedition(Pad, Survey, Array.Empty<BotId>())), Is.InstanceOf<CommandAccepted>());
        Assert.That(engine.State.Missions.Missions.Single().Manifest, Is.Empty, "a crewless trip takes nothing");
        Assert.That(engine.State.Missions.Missions.Single().Bays, Is.EqualTo(new[] { 1 }), "and its craft is one bay, as it was");
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(2_000));
    }

    [Test]
    public void CancellingATwoBotLaunch_PutsBothBack()
    {
        var engine = Vessel(bots: 2_000, botLimit: 2).Engine();
        engine.Execute(Launches.Of(engine, Pad, Rift, 2));
        var mission = engine.State.Missions.Missions.Single();
        Assert.That(engine.Available(Hangar, Bot), Is.Zero);

        var result = engine.Execute(new CancelExpedition(mission.Id));

        Assert.That(result, Is.InstanceOf<CommandAccepted>());
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(2_000), "both bots are back");
        Assert.That(engine.Free(Hangar, Bot), Is.EqualTo(2_000));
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
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, bot ?? DefaultVessel.Hauler, count);
        return new SimulationEngine(Shipped.Catalog, state);
    }

    private static void AssertShippedRefused(SimulationEngine engine, Command command, string sentence, ItemId? bot = null)
    {
        var item = bot ?? DefaultVessel.Hauler;
        var stock = engine.Available(DefaultVessel.Hangar, item);
        var before = engine.Snapshot;

        var result = engine.Execute(command);

        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo(sentence));
        Assert.That(engine.State.Missions.Missions, Is.Empty);
        Assert.That(engine.Available(DefaultVessel.Hangar, item), Is.EqualTo(stock));
        Assert.That(engine.Snapshot, Is.SameAs(before));
    }

    private static readonly FittingId Drain = new("drain");

    /// <summary>
    /// A bot with no thruster, sent to a field beside one that flies: the craft reaches the site, works for the one, lands what
    /// it cut and brings both home. The room the pad's hold keeps is the site's to say and not the crew's.
    /// </summary>
    [Test]
    public void ACrewWithABotThatCannotWork_FliesItsTrip_AndBringsBothHome()
    {
        var engine = FieldVessel.Builder().Engine();
        engine.State.Bots.Bots[0].Build = FieldVessel.MinerBuild.With("thruster", null);
        long Room() => Collaborators.Over(engine.Catalog, engine.State).Storage.RoomForHaul(FieldVessel.PadHold, FieldVessel.MatterMix);
        var before = Room();
        Launches.Send(engine, FieldVessel.Pad, FieldVessel.Rift, 2);

        engine.Advance(SimulationEngine.LaunchPreparationTicks + FieldVessel.Transit + 40);

        var trip = engine.Snapshot.Missions.Single();
        Assert.That(trip.Phase, Is.EqualTo(MissionPhase.Working));
        Assert.That(RunNoteText.Of(trip.Run!.Report[0], CrewNames.Of(trip, engine.Snapshot)), Is.EqualTo("HM-K8 STAYED ABOARD: NO THRUSTER"));
        Assert.That(Room(), Is.EqualTo(before - 8_000_000), "the most the site lands, whoever flies");
        var progress = MissionProgress.Of(trip, 500)!;
        Assert.That(progress.Landed + progress.Carried, Is.InRange(1, progress.Hold), "the one that flies");

        FieldVessel.UntilDelivered(engine);

        Assert.That(engine.Available(FieldVessel.PadHold, FieldVessel.MatterMix), Is.EqualTo(8_000_000));
        Assert.That(engine.Available(FieldVessel.Hangar, FieldVessel.Miner), Is.EqualTo(2_000));
        Roster.AssertHolds(engine);
    }

    [Test]
    public void ATripWhoseBotsAllStayAboard_IsItsTwoFlights_AndLandsNothing()
    {
        var engine = Grounded();

        Assert.That(FieldVessel.UntilDelivered(engine), Is.EqualTo(FieldVessel.Trip(0)), "out and back, and no work");

        Assert.That(engine.Available(FieldVessel.PadHold, FieldVessel.MatterMix), Is.Zero);
        Assert.That(Collaborators.Over(engine.Catalog, engine.State).Storage.ReturningVolume(FieldVessel.PadHold), Is.Zero,
            "the room kept for a load is let go of");
        Assert.That(engine.Available(FieldVessel.Hangar, FieldVessel.Miner), Is.EqualTo(2_000));
        Assert.That(engine.Snapshot.Missions.Single().Work, Is.EqualTo(new SiteWork(0, FieldVessel.MatterMix, 0)));
        Roster.AssertHolds(engine);
    }

    /// <summary>A loaded world works a trip out again as soon as it is looked at, so a save must not be one that throws there.</summary>
    [TestCase(20)]
    [TestCase(200)]
    public void ASave_WithATripOfBotsThatStayedAboard_LoadsAndPlaysOnAsTheSameWorld(int after)
    {
        var straight = Grounded();
        straight.Advance(SimulationEngine.LaunchPreparationTicks + after);
        Assert.That(straight.Snapshot.Missions.Single().Run, Is.Not.Null, "fixture: it has arrived");

        var read = WorldSave.Read(WorldSave.Write(straight.Catalog, straight.State), straight.Catalog, new[] { FieldVessel.Builder().Scenario() });
        Assert.That(read.Errors, Is.Empty);
        var loaded = new SimulationEngine(straight.Catalog, read.State!);

        Assert.That(loaded.Snapshot.Missions.Single().Run, Is.EqualTo(straight.Snapshot.Missions.Single().Run));
        straight.Advance(100);
        loaded.Advance(100);
        Assert.That(WorldSave.Write(loaded.Catalog, loaded.State), Is.EqualTo(WorldSave.Write(straight.Catalog, straight.State)));
    }

    /// <summary>The Rift's vessel with both its bots launched there and neither fitted with a thruster.</summary>
    private static SimulationEngine Grounded()
    {
        var engine = FieldVessel.Builder().Engine();
        foreach (var bot in engine.State.Bots.Bots)
        {
            bot.Build = FieldVessel.MinerBuild.With("thruster", null);
        }

        Launches.Send(engine, FieldVessel.Pad, FieldVessel.Rift, 2);
        return engine;
    }

    /// <summary>
    /// A timed site has no report to say a bot stayed aboard in, so it turns the bot away (bot equipment spec, Decision 6).
    /// What only a field asks for, a thruster and a hold, it does not.
    /// </summary>
    [Test]
    public void ATimedSite_RefusesABotShortOfPower_ByName()
    {
        var engine = Vessel(bots: 2_000).Fitting(WorldBuilder.Core(Drain, power: -1)).Engine();
        var (first, second) = (engine.State.Bots.Bots[0], engine.State.Bots.Bots[1]);
        second.Build = second.Build.With("power", Drain);
        var able = BotReading.Of(engine.Catalog, first.Build);
        Assert.That((able.HasThruster, able.Lack(atField: true)), Is.EqualTo((false, BotLack.CannotFly)), "fixture: the one it takes could work no field");

        AssertRefused(engine, new LaunchExpedition(Pad, Rift, new[] { second.Id }), $"{second.Name} is short of power.");

        Assert.That(engine.Execute(new LaunchExpedition(Pad, Rift, new[] { first.Id })), Is.InstanceOf<CommandAccepted>());
    }

    [Test]
    public void TheCorridor_RefusesAnEvidenceBotShortOfPower_ByName()
    {
        var state = Shipped.StockedEngine().State;
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Built = true;
        var camera = Shipped.Catalog.Purpose(new PurposeId("evidence"))!.BasicSets.Single(s => s.Frame == DefaultVessel.Surveyor);
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, camera.With("thruster", new FittingId("standard_thruster")));
        var engine = new SimulationEngine(Shipped.Catalog, state);

        var refused = engine.Execute(new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.NativeDayBehind, new[] { new BotId(1) }));

        Assert.That((refused as CommandRefused)?.Reason, Is.EqualTo("SE-K8 is short of power."));
    }

    /// <summary>A delivery out of the hangar not yet loaded, which sets one bot aside.</summary>
    private static void SetAsideABot(SimulationEngine engine) =>
        engine.State.Tasks.Add(new TaskInstance
        {
            Id = engine.State.Tasks.Mint(),
            Script = new TaskScript(new Transfer(Bot, 1_000, Hangar, PadHold)),
            ExecutorId = new ExecutorId("anywhere"),
            Purpose = HaulPurpose.Delivery,
        });

    /// <summary>The refusal of a command formed over the engine it is given to, for a test that opens a vessel for it.</summary>
    private static void AssertRefused(SimulationEngine engine, Func<SimulationEngine, Command> command, string sentence) =>
        AssertRefused(engine, command(engine), sentence);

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
