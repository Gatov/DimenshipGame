using Dimenship.Core.Content;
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
