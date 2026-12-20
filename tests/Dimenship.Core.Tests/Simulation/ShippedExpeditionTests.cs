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
        Assert.That(rift.Yields, Is.EqualTo(new[] { new ItemAmount(DefaultVessel.MatterMix, 16_000_000) }),
            "the rocks' total, twice what a hold carries home");
        Assert.That(rift.TransitTicks, Is.EqualTo(20));
        Assert.That(rift.Field!.Rocks.Select(r => r.DistanceMm / 1000), Is.EqualTo(new long[] { 60, 85, 125, 160, 205, 215, 265, 300 }));
        Assert.That(rift.Field.Rocks.Select(r => r.Load), Is.All.EqualTo(2_000_000));
        Assert.That((rift.Field.CutTicks, rift.Field.UnloadTicks, rift.Field.WorkLimit), Is.EqualTo((16L, 2L, 600L)));
        Assert.That(rift.WorkTicks, Is.Null);
        Assert.That(Shipped.Catalog.Item(DefaultVessel.ExtractionBot)!.Speed, Is.EqualTo(10_000), "10 m a tick");
        Assert.That(DockCraftHold, Is.EqualTo(8_000_000), "a full hold is what a trip landed before the field");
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
            Assert.That(WorkAt(site, 1), Is.GreaterThan(site.TransitTicks),
                $"{site.Id}: the demo reads as a trip to somewhere worth the visit");
        }
    }

    [Test]
    public void TheShippedRift_OnNearestRock_IsStillTwoHundredTenTicks()
    {
        var rift = Shipped.Catalog.Stratum(DefaultVessel.ShallowRift)!;

        Assert.That(WorkAt(rift, 1), Is.EqualTo(160));
        Assert.That(SimulationEngine.LaunchPreparationTicks + 2 * rift.TransitTicks + WorkAt(rift, 1), Is.EqualTo(210),
            "the trip the demo's checkpoints were recorded against");
    }

    [Test]
    public void OneBot_ToTheRift_LandsInTwoHundredTenTicks_WithEightThousandKilograms()
    {
        var engine = PadWithBots(1);
        var mixBefore = engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix);

        Assert.That(TripOf(engine, new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.ShallowRift)), Is.EqualTo(210));
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.EqualTo(mixBefore + 8_000_000));
    }

    [Test]
    public void TwoBots_OnTheDefault_LandIn153Ticks()
    {
        var engine = PadWithBots(2);

        Assert.That(TripOf(engine, new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.ShallowRift, 2)), Is.EqualTo(153));
    }

    [Test]
    public void TwoBots_OnSpreadOut_LandIn136Ticks()
    {
        var engine = PadWithBots(2);
        var written = engine.Execute(new AddProgram(
            Core.Programs.ProgramFor.OfBot(DefaultVessel.ExtractionBot), "Spread Out", FieldVessel.SpreadOut));
        var spread = ((CommandAccepted)written).Program!.Value;

        Assert.That(TripOf(engine, new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.ShallowRift, 2, new[] { spread, spread })),
            Is.EqualTo(136));
    }

    private static long? DockCraftHold => DockArchetype.CraftHold;

    private static FacilityArchetype DockArchetype => Shipped.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!;

    /// <summary>The work at a site for a crew on the launch program: a field's run, or a timed site's ticks.</summary>
    private static long WorkAt(StratumDefinition site, int bots) =>
        site.Field is null
            ? site.WorkTicks!.Value
            : SiteRun.Of(site, DockArchetype,
                Enumerable.Repeat(new CrewMember(site.Requires[0].Item, Shipped.Catalog.Program(new ProgramId("nearest_rock"))!), bots).ToList(),
                Shipped.Catalog).WorkTicks;

    /// <summary>A new campaign with the first pad built and this many Extraction Bots free in the hangar.</summary>
    private static SimulationEngine PadWithBots(int bots)
    {
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, DefaultVessel.DockA);
        for (var made = 1; made <= bots; made++)
        {
            var order = RecipeOrder.For(engine.Catalog, Shipped.DefaultVessel, DefaultVessel.ExtractionBot)!.Request;
            Assert.That(engine.Execute(new PlaceOrder(engine.PlanOrder(order))), Is.InstanceOf<CommandAccepted>());
            var want = made * 1_000L;
            ShippedPads.AdvanceUntil(engine, () => engine.Free(DefaultVessel.Hangar, DefaultVessel.ExtractionBot) == want);
        }

        return engine;
    }

    private static long TripOf(SimulationEngine engine, LaunchExpedition launch)
    {
        var result = engine.Execute(launch);
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return FieldVessel.UntilDelivered(engine);
    }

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
        }
    }
}
