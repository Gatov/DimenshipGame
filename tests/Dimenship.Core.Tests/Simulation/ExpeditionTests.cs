using Dimenship.Core.Content;
using Dimenship.Core.Planning;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The publisher demo's expeditions (spec D7): a launch takes what a site requires out of a pad's
/// hold, and the return, the site's travel ticks later, puts back what went out plus what the site
/// yields. A refusal changes nothing, down to the snapshot's reference.
/// </summary>
public class ExpeditionTests
{
    private static readonly ItemId Bot = new("bot");
    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly StorageId PadHold = new("pad_hold");
    private static readonly ExecutorId Pad = new("pad");
    private static readonly ExecutorId Smelter = new("smelter");
    private static readonly StratumId Rift = new("rift");

    private static WorldBuilder Vessel(bool built = true, long bots = 1_000) =>
        new WorldBuilder()
            .Item(Bot, holdCapacity: 1_000_000)
            .Item(Ore)
            .Storage(Hold)
            .Storage(PadHold, StorageArchetype.FullHold, bots > 0 ? new[] { new ItemAmount(Bot, bots) } : Array.Empty<ItemAmount>())
            .Producer(Pad, FacilityType.MissionDock, null, storage: PadHold, builtAtStart: built)
            .Producer(Smelter, FacilityType.MatterReactor, null)
            .Stratum(Rift, MissionKind.Mining, new[] { new ItemAmount(Bot, 1_000) },
                new[] { new ItemAmount(Ore, 500) }, travelTicks: 10);

    [Test]
    public void ALaunch_TakesTheSitesRequirementsFromThePadsHold_AndRecordsAnOutboundMission()
    {
        var engine = Vessel().Engine();
        engine.Advance(3);
        var tick = engine.State.Clock.Tick;

        var result = engine.Execute(new LaunchExpedition(Pad, Rift));

        Assert.That(result, Is.InstanceOf<CommandAccepted>());
        Assert.That(engine.Available(PadHold, Bot), Is.Zero);
        var mission = engine.State.Missions.Missions.Single();
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Outbound));
        Assert.That(mission.Target, Is.EqualTo(Rift));
        Assert.That(mission.Kind, Is.EqualTo(MissionKind.Mining));
        Assert.That(mission.Dock, Is.EqualTo(Pad));
        Assert.That(mission.DepartedAtTick, Is.EqualTo(tick));
        Assert.That(mission.ArrivesAtTick, Is.EqualTo(tick + 10));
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
    public void ALaunch_IsRefused_WhenThePadHoldsTooLittle_NamingTheShortage()
    {
        AssertRefused(
            Vessel(bots: 400).Engine(), new LaunchExpedition(Pad, Rift),
            $"'pad' has {Units.Format(400)} bot free to send; the site needs {Units.Format(1_000)}.");
    }

    [Test]
    public void ALaunch_IsRefused_WhileThePadHasAnExpeditionAway()
    {
        var engine = Vessel(bots: 2_000).Engine();
        Assert.That(engine.Execute(new LaunchExpedition(Pad, Rift)), Is.InstanceOf<CommandAccepted>());
        var before = engine.Snapshot;

        var result = engine.Execute(new LaunchExpedition(Pad, Rift));

        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo("'pad' already has an expedition away."));
        Assert.That(engine.State.Missions.Missions, Has.Count.EqualTo(1));
        Assert.That(engine.Available(PadHold, Bot), Is.EqualTo(1_000));
        Assert.That(engine.Snapshot, Is.SameAs(before));
    }

    [Test]
    public void ALaunch_TakesFreeStockOnly_SoStockHeldForAPlanIsRefused()
    {
        var engine = Vessel().Engine();
        engine.State.Claims.Change(new PlanId(7), PadHold, Bot, 1_000);

        AssertRefused(
            engine, new LaunchExpedition(Pad, Rift),
            $"'pad' has {Units.Format(0)} bot free to send; the site needs {Units.Format(1_000)}.");
    }

    [Test]
    public void AnExpedition_Returns_OnItsArrivalTick_WithWhatItTookAndWhatTheSiteYields()
    {
        var engine = Vessel().Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();

        engine.Advance(9);

        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Outbound));
        Assert.That(engine.Available(PadHold, Ore), Is.Zero);
        Assert.That(engine.Available(PadHold, Bot), Is.Zero);

        engine.Advance(1);

        Assert.That(engine.State.Clock.Tick, Is.EqualTo(mission.ArrivesAtTick));
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Available(PadHold, Bot), Is.EqualTo(1_000));
        Assert.That(engine.Available(PadHold, Ore), Is.EqualTo(500));
        Assert.That(
            engine.Snapshot.RecentEvents.Count(e =>
                e.Code == EventCode.ExpeditionReturned && e.Category == EventCategory.Logistics
                && e.Subject == Pad.Value && e.Data["mission"] == mission.Id.Value),
            Is.EqualTo(1));
    }

    [Test]
    public void AReturnThatDoesNotFit_WaitsInbound_AndLandsWhole_WhenRoomAppears()
    {
        // 999 slag fills all but a thousandth of the pad's hold. A thousand bot or five hundred ore
        // would fit there alone; the two together do not, so the return must wait whole.
        var slag = new ItemId("slag");
        var engine = Vessel().Item(slag, holdCapacity: 1_000).Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));
        var mission = engine.State.Missions.Missions.Single();
        var padHold = engine.State.Vessel.Storages.Single(s => s.Id == PadHold);
        padHold.Stock.Add(new StoredItem(slag, 999));

        engine.Advance(10);

        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Inbound));
        Assert.That(engine.Available(PadHold, Bot), Is.Zero, "nothing of the cargo was deposited");
        Assert.That(engine.Available(PadHold, Ore), Is.Zero, "nothing of the cargo was deposited");
        Assert.That(engine.Snapshot.RecentEvents.Any(e => e.Code == EventCode.ExpeditionReturned), Is.False);

        engine.Advance(3);
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Inbound), "it keeps waiting while the hold stays full");

        padHold.Stock[padHold.Stock.FindIndex(x => x.Item == slag)] = new StoredItem(slag, 0);
        engine.Advance(1);

        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Available(PadHold, Bot), Is.EqualTo(1_000));
        Assert.That(engine.Available(PadHold, Ore), Is.EqualTo(500));
        Assert.That(engine.Snapshot.RecentEvents.Count(e => e.Code == EventCode.ExpeditionReturned), Is.EqualTo(1));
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

        engine.Advance(9);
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

        engine.Advance(10);

        Assert.That(engine.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.ClaimInvariantViolations(), Is.Empty);
    }

    [Test]
    public void APad_CanLaunchAgain_OnceItsExpeditionIsDelivered()
    {
        var engine = Vessel().Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));

        engine.Advance(10);
        var again = engine.Execute(new LaunchExpedition(Pad, Rift));

        Assert.That(again, Is.InstanceOf<CommandAccepted>());
        Assert.That(engine.State.Missions.Missions.Select(m => m.Phase),
            Is.EqualTo(new[] { MissionPhase.Delivered, MissionPhase.Outbound }));
        Assert.That(engine.Available(PadHold, Bot), Is.Zero);
        Assert.That(engine.Available(PadHold, Ore), Is.EqualTo(500), "the first trip's ore stays");
    }

    [Test]
    public void ALaunch_IsRefused_WhenThePadsHoldCouldNotTakeWhatTheSiteSendsBack()
    {
        // 999 slag and the bot fill the pad's hold. The bot coming back fits where it left from;
        // the ore beside it never would, so the launch is refused rather than sent on a trip whose
        // return could only wait.
        var slag = new ItemId("slag");
        var engine = Vessel().Item(slag, holdCapacity: 1_000).Engine();
        engine.State.Vessel.Storages.Single(s => s.Id == PadHold).Stock.Add(new StoredItem(slag, 999));
        engine.Advance(1);

        AssertRefused(engine, new LaunchExpedition(Pad, Rift), "'pad' has no room in its hold for what rift sends back.");
    }

    [Test]
    public void AFeedIntoThePad_LeavesRoomForAnExpeditionAway_SoTheReturnLandsOnItsTick()
    {
        // Without the room held back, the feed fills the pad's hold with slag while the bot is
        // away, and the return waits for room nobody will make. With it, the slag the return
        // needs room for waits on the belt, frozen where the player can see it.
        var slag = new ItemId("slag");
        var feed = new ExecutorId("pad_in");
        var engine = Vessel()
            .Item(slag, holdCapacity: 1_000)
            .Storage(new StorageId("slag_heap"), StorageArchetype.FullHold, new ItemAmount(slag, 999))
            .Transport(feed, new StorageId("slag_heap"), PadHold, throughputPerTick: 1_000)
            .Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));
        engine.Enqueue(new TaskScript(Array.Empty<Condition>(), new Transfer(slag, 999, new StorageId("slag_heap"), PadHold)), feed);

        engine.Advance(10);

        Assert.That(engine.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Available(PadHold, Ore), Is.EqualTo(500));
    }

    private static void AssertRefused(SimulationEngine engine, Command command, string sentence)
    {
        var stock = engine.Available(PadHold, Bot);
        var before = engine.Snapshot;

        var result = engine.Execute(command);

        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo(sentence));
        Assert.That(engine.State.Missions.Missions, Is.Empty);
        Assert.That(engine.Available(PadHold, Bot), Is.EqualTo(stock));
        Assert.That(engine.Snapshot, Is.SameAs(before));
    }
}
