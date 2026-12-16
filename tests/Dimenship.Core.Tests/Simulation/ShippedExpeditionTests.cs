using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The demo's extraction loop on the shipped vessel, from a new campaign: build the first Launch
/// Pad, assemble an Extraction Bot into the hangar and send it to the Shallow Rift. Bounded at one operational hour,
/// because a demo beat that takes longer than that at the fastest speed is not a beat.
/// </summary>
public class ShippedExpeditionTests
{
    private const long Bound = ShippedPads.Bound;

    [Test]
    public void FromANewCampaign_TheFirstPadABotAndTheShallowRift_BringMatterMixHome()
    {
        var engine = Shipped.Engine();
        var built = ShippedPads.Build(engine, DefaultVessel.DockA);
        var botReady = ShippedPads.AssembleBot(engine, DefaultVessel.ExtractionBot);

        TestContext.Out.WriteLine($"pad built at tick {built}; extraction bot free in the hangar at tick {botReady}");

        var mixBefore = engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix);
        var launch = engine.Execute(new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.ShallowRift));
        Assert.That(launch, Is.InstanceOf<CommandAccepted>(), (launch as CommandRefused)?.Reason);

        engine.Advance(SimulationEngine.LaunchPreparationTicks + 2 * 20 + 160);

        var mission = engine.State.Missions.Missions.Single();
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Available(DefaultVessel.Hangar, DefaultVessel.ExtractionBot), Is.EqualTo(1_000),
            "the bot comes home to the hangar");
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.ExtractionBot), Is.Zero);
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.EqualTo(mixBefore + 8_000_000),
            "and the yield to the pad's hold");
        Assert.That(engine.State.Clock.Tick, Is.LessThanOrEqualTo(Bound));
        Assert.That(engine.ClaimInvariantViolations(), Is.Empty);
    }

    [Test]
    public void EachShippedSite_RequiresOneBot()
    {
        foreach (var site in Shipped.Catalog.Strata)
        {
            Assert.That(site.Requires, Has.Count.EqualTo(1), $"{site.Id}: one bot per trip");
            Assert.That(site.Requires[0].Quantity, Is.EqualTo(1_000), $"{site.Id}: one whole bot");
            Assert.That(Shipped.Catalog.Item(site.Requires[0].Item)!.Bot, Is.True, $"{site.Id}: what a site needs is a bot");
        }
    }

    [Test]
    public void TheShallowRift_NeedsTheExtractionBot_AndYieldsMatterMix()
    {
        var rift = Shipped.Catalog.Stratum(DefaultVessel.ShallowRift)!;

        Assert.That(rift.Label, Is.EqualTo("Shallow Rift"));
        Assert.That(rift.Kind, Is.EqualTo(MissionKind.Mining));
        Assert.That(rift.Requires, Is.EqualTo(new[] { new ItemAmount(DefaultVessel.ExtractionBot, 1_000) }));
        Assert.That(rift.Yields, Is.EqualTo(new[] { new ItemAmount(DefaultVessel.MatterMix, 8_000_000) }));
        Assert.That(rift.TransitTicks, Is.EqualTo(20));
        Assert.That(rift.Sortie, Is.EqualTo(new SortiePlan(Load: 2_000_000, Ticks: 40)), "the work is authored as sorties");
        Assert.That(rift.WorkTicks, Is.Null);
    }

    [Test]
    public void TheDayBehindSite_NeedsTheEvidenceBot_AndYieldsNothing()
    {
        var archive = Shipped.Catalog.Stratum(DefaultVessel.NativeDayBehind)!;

        Assert.That(archive.Label, Is.EqualTo("Native Strata · a day behind"));
        Assert.That(archive.Kind, Is.EqualTo(MissionKind.Investigation));
        Assert.That(archive.Requires, Is.EqualTo(new[] { new ItemAmount(DefaultVessel.EvidenceBot, 1_000) }));
        Assert.That(archive.Yields, Is.Empty);
        Assert.That(archive.TransitTicks, Is.EqualTo(20));
        Assert.That(archive.WorkTicks, Is.EqualTo(200));
    }

    [Test]
    public void TheWorkAtEachSite_IsTheTripsLongestPhase()
    {
        foreach (var site in Shipped.Catalog.Strata)
        {
            Assert.That(SiteWork.Of(site, DockCraftHold).WorkTicks, Is.GreaterThan(site.TransitTicks),
                $"{site.Id}: the demo reads as a trip to somewhere worth the visit");
        }
    }

    [Test]
    public void TheShippedRift_IsFourSorties_AndStillTwoHundredTenTicks()
    {
        var rift = Shipped.Catalog.Stratum(DefaultVessel.ShallowRift)!;
        var work = SiteWork.Of(rift, DockCraftHold);

        Assert.That(work.Sorties, Is.EqualTo(4));
        Assert.That(work.WorkTicks, Is.EqualTo(160));
        Assert.That(work.Amount, Is.EqualTo(8_000_000));
        Assert.That(SimulationEngine.LaunchPreparationTicks + 2 * rift.TransitTicks + work.WorkTicks, Is.EqualTo(210),
            "the trip the demo's checkpoints were recorded against");
    }

    private static long? DockCraftHold => Shipped.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!.CraftHold;

    [Test]
    public void BothBots_AreOneFactoryRun_AndUnlockedOnANewCampaign()
    {
        var catalog = Shipped.Catalog;
        var unlocked = Shipped.DefaultVessel.UnlockedSchematics;

        foreach (var (schematic, bot, inputs) in new[]
                 {
                     (DefaultVessel.AssembleExtractionBot, DefaultVessel.ExtractionBot,
                         new[] { new ItemAmount(DefaultVessel.BasicMetals, 300_000) }),
                     (DefaultVessel.AssembleEvidenceBot, DefaultVessel.EvidenceBot,
                         new[]
                         {
                             new ItemAmount(DefaultVessel.BasicMetals, 65_000),
                             new ItemAmount(DefaultVessel.TechnicalMaterials, 35_000),
                         }),
                 })
        {
            var recipe = catalog.Schematics.Get(schematic);
            Assert.That(recipe.Output, Is.EqualTo(new ItemAmount(bot, 1_000)), $"{schematic}");
            Assert.That(recipe.Inputs, Is.EqualTo(inputs), $"{schematic}: 300 kg of metal for a miner; the evidence bot's Technical Materials are what make it need a trip");
            Assert.That(recipe.RequiredFacilityType, Is.EqualTo(FacilityType.Factory), $"{schematic}");
            Assert.That(unlocked, Does.Contain(schematic), $"{schematic}");
            Assert.That(catalog.Item(bot)!.Bot, Is.True, $"{bot}: a bot lives in the hangar");
            Assert.That(catalog.Item(bot)!.Workpiece, Is.False, $"{bot}: the two tiers are exclusive");
        }
    }
}
