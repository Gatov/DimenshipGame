using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The demo's extraction loop on the shipped vessel, from a new campaign: build the first Launch
/// Pad, make an Extraction Bot and send it to the Shallow Rift. Bounded at one operational hour,
/// because a demo beat that takes longer than that at the fastest speed is not a beat.
/// </summary>
public class ShippedExpeditionTests
{
    private const long Bound = Units.TicksPerHour;

    [Test]
    public void FromANewCampaign_TheFirstPadABotAndTheShallowRift_BringMatterMixHome()
    {
        var engine = Shipped.Engine();
        var pad = engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA);
        var order = ConstructionOrder.For(engine.Catalog.Facility(pad.Archetype)!, pad.Id, pad.LocalStorage)!;

        Assert.That(engine.Execute(new OrderGoal(order.Goal, order.Destination)), Is.InstanceOf<CommandAccepted>());
        var built = AdvanceUntil(engine, () => pad.Built);

        Assert.That(
            engine.Execute(new OrderGoal(new ItemAmount(DefaultVessel.ExtractionBot, 1_000), DefaultVessel.DockAHold)),
            Is.InstanceOf<CommandAccepted>());
        var botReady = AdvanceUntil(engine, () => engine.Free(DefaultVessel.DockAHold, DefaultVessel.ExtractionBot) == 1_000);

        TestContext.Out.WriteLine($"pad built at tick {built}; extraction bot free on the pad at tick {botReady}");

        var mixBefore = engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix);
        var launch = engine.Execute(new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.ShallowRift));
        Assert.That(launch, Is.InstanceOf<CommandAccepted>(), (launch as CommandRefused)?.Reason);

        engine.Advance(SimulationEngine.LaunchPreparationTicks + 2 * 60 + 360);

        var mission = engine.State.Missions.Missions.Single();
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.ExtractionBot), Is.EqualTo(1_000));
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.EqualTo(mixBefore + 80_000));
        Assert.That(engine.State.Clock.Tick, Is.LessThanOrEqualTo(Bound));
        Assert.That(engine.ClaimInvariantViolations(), Is.Empty);
    }

    [Test]
    public void TheShallowRift_NeedsTheExtractionBot_AndYieldsMatterMix()
    {
        var rift = Shipped.Catalog.Stratum(DefaultVessel.ShallowRift)!;

        Assert.That(rift.Label, Is.EqualTo("Shallow Rift"));
        Assert.That(rift.Kind, Is.EqualTo(MissionKind.Mining));
        Assert.That(rift.Requires, Is.EqualTo(new[] { new ItemAmount(DefaultVessel.ExtractionBot, 1_000) }));
        Assert.That(rift.Yields, Is.EqualTo(new[] { new ItemAmount(DefaultVessel.MatterMix, 80_000) }));
        Assert.That(rift.TransitTicks, Is.EqualTo(60));
        Assert.That(rift.WorkTicks, Is.EqualTo(360));
    }

    [Test]
    public void TheArchiveSite_NeedsTheEvidenceBot_AndYieldsNothing()
    {
        var archive = Shipped.Catalog.Stratum(DefaultVessel.NativeArchive)!;

        Assert.That(archive.Label, Is.EqualTo("Native Strata Archive"));
        Assert.That(archive.Kind, Is.EqualTo(MissionKind.Investigation));
        Assert.That(archive.Requires, Is.EqualTo(new[] { new ItemAmount(DefaultVessel.EvidenceBot, 1_000) }));
        Assert.That(archive.Yields, Is.Empty);
        Assert.That(archive.TransitTicks, Is.EqualTo(90));
        Assert.That(archive.WorkTicks, Is.EqualTo(480));
    }

    [Test]
    public void TheWorkAtEachSite_IsTheTripsLongestPhase()
    {
        foreach (var site in Shipped.Catalog.Strata)
        {
            Assert.That(site.WorkTicks, Is.GreaterThan(site.TransitTicks), $"{site.Id}: the demo reads as a trip to somewhere worth the visit");
        }
    }

    [Test]
    public void BothBots_AreOneFactoryRunFromBasicMetals_AndUnlockedOnANewCampaign()
    {
        var catalog = Shipped.Catalog;
        var unlocked = Shipped.DefaultVessel.UnlockedSchematics;

        foreach (var (schematic, bot, metals) in new[]
                 {
                     (DefaultVessel.AssembleExtractionBot, DefaultVessel.ExtractionBot, 2_000L),
                     (DefaultVessel.AssembleEvidenceBot, DefaultVessel.EvidenceBot, 3_000L),
                 })
        {
            var recipe = catalog.Schematics.Get(schematic);
            Assert.That(recipe.Output, Is.EqualTo(new ItemAmount(bot, 1_000)), $"{schematic}");
            Assert.That(recipe.Inputs, Is.EqualTo(new[] { new ItemAmount(DefaultVessel.BasicMetals, metals) }), $"{schematic}");
            Assert.That(recipe.RequiredFacilityType, Is.EqualTo(FacilityType.Factory), $"{schematic}");
            Assert.That(unlocked, Does.Contain(schematic), $"{schematic}");
            Assert.That(catalog.Item(bot)!.Workpiece, Is.False, $"{bot}: a bot leaves through a pad, which accepts no workpiece");
        }
    }

    private static long AdvanceUntil(SimulationEngine engine, Func<bool> done)
    {
        while (!done())
        {
            Assert.That(engine.State.Clock.Tick, Is.LessThan(Bound), "the demo's extraction loop overran an operational hour");
            engine.Advance(1);
        }

        return engine.State.Clock.Tick;
    }
}
