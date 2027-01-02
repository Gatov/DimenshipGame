using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The demo's extraction loop on the shipped vessel, from a new campaign: build the first Launch
/// Pad, assemble a miner into the hangar and send it to the Shallow Rift. Bounded at one operational hour,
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
        var botReady = ShippedPads.AssembleBot(engine, DefaultVessel.Hauler);

        TestContext.Out.WriteLine($"pad built at tick {built}; extraction bot free in the hangar at tick {botReady}");

        var mixBefore = engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix);
        var launch = engine.Execute(Launches.Of(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift));
        Assert.That(launch, Is.InstanceOf<CommandAccepted>(), (launch as CommandRefused)?.Reason);

        engine.Advance(SimulationEngine.LaunchPreparationTicks + 2 * 20 + FieldVessel.FirstWork);

        var mission = engine.State.Missions.Missions.Single();
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Available(DefaultVessel.Hangar, DefaultVessel.Hauler), Is.EqualTo(1_000),
            "the bot comes home to the hangar");
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.Hauler), Is.Zero);
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.EqualTo(mixBefore + 8_000_000),
            "and the yield to the pad's hold");
        Assert.That(engine.State.Clock.Tick, Is.LessThanOrEqualTo(Bound));
    }

    /// <summary>
    /// The Surveyor is built for places with gravity and the Hauler for the void (world rules, section 5). A launch asks for an engine that
    /// hovers where there is gravity, and nobody asks a frame to stay out of the void: no tool goes on both frames, and a part or a site that
    /// broke that would do it in silence, but for this.
    /// </summary>
    [Test]
    public void EachShippedSite_TakesOneFrame_TheSurveyorUnderGravity_AndTheHaulerInTheVoid()
    {
        foreach (var site in Shipped.Catalog.Strata)
        {
            // The story's sites are at home. The rocks and the wrecks are in open space.
            var frame = site.Kind == MissionKind.Investigation ? DefaultVessel.Surveyor : DefaultVessel.Hauler;
            Assert.That(site.HasGravity, Is.EqualTo(site.Kind == MissionKind.Investigation), $"{site.Id}");
            var tools = Shipped.Catalog.Fittings.Where(f => f.Tool?.Purpose == site.Purpose).ToList();

            Assert.That(Shipped.Catalog.Purpose(site.Purpose!.Value)!.BasicSets.Select(s => s.Frame), Is.EqualTo(new[] { frame }), $"{site.Id}");
            Assert.That(tools, Is.Not.Empty, $"{site.Id}");
            foreach (var other in Shipped.Catalog.Items.Where(i => i.Frame is not null && i.Id != frame))
            {
                Assert.That(tools.Where(t => other.Frame!.Takes(t.Size)).Select(t => t.Label), Is.Empty, $"{other.Label} at {site.Id}");
            }
        }
    }

    [Test]
    public void TheShallowRift_TakesBotsThatMine_AndYieldsMatterMix()
    {
        var rift = Shipped.Catalog.Stratum(DefaultVessel.ShallowRift)!;

        Assert.That(rift.Label, Is.EqualTo("Shallow Rift"));
        Assert.That(rift.Kind, Is.EqualTo(MissionKind.Mining));
        Assert.That(rift.Purpose, Is.EqualTo(new PurposeId("mining")));
        Assert.That(rift.Yields, Is.EqualTo(new[] { new ItemAmount(DefaultVessel.MatterMix, 16_000_000) }),
            "the least a field holds, twice what a hold carries home");
        Assert.That(rift.TransitTicks, Is.EqualTo(20));
        Assert.That(rift.Field!.Sizes, Is.EqualTo(FieldVessel.Field.Sizes));
        Assert.That(rift.Field with { Sizes = FieldVessel.Field.Sizes }, Is.EqualTo(FieldVessel.Field));
        Assert.That(rift.WorkTicks, Is.Null);
        var bot = BotReading.Of(Shipped.Catalog, Shipped.BasicSet(DefaultVessel.Hauler));
        Assert.That((bot.Hold, bot.CutsPerTick, bot.Acceleration, bot.TurnTicks),
            Is.EqualTo((FieldVessel.Carries, FieldVessel.CutsPerTick, FieldVessel.Acceleration, FieldVessel.TurnTicks)));
        Assert.That(DockCraftHold, Is.EqualTo(8_000_000), "a full hold is what a trip landed before the field");
    }

    [Test]
    public void TheDayBehindSite_TakesBotsThatGatherEvidence_AndYieldsNothing()
    {
        var archive = Shipped.Catalog.Stratum(DefaultVessel.NativeDayBehind)!;

        Assert.That(archive.Label, Is.EqualTo("Native Strata · a day behind"));
        Assert.That(archive.Kind, Is.EqualTo(MissionKind.Investigation));
        Assert.That(archive.Purpose, Is.EqualTo(new PurposeId("evidence")));
        Assert.That(archive.Yields, Is.Empty);
        Assert.That(archive.TransitTicks, Is.EqualTo(20));
        Assert.That(archive.WorkTicks, Is.EqualTo(200));
    }

    /// <summary>Of the demo's two sites. How long a fight lasts is nobody's to tune yet.</summary>
    [Test]
    public void TheWorkAtEachSite_IsTheTripsLongestPhase()
    {
        foreach (var site in Shipped.Catalog.Strata.Where(s => s.Kind != MissionKind.Combat))
        {
            Assert.That(WorkAt(site, 1), Is.GreaterThan(site.TransitTicks),
                $"{site.Id}: the demo reads as a trip to somewhere worth the visit");
        }
    }

    /// <summary>The first trip of every new game, which the demo's checkpoints were recorded against.</summary>
    [Test]
    public void OneBot_OnItsFirstTripToTheRift_LandsIn267Ticks_WithEightThousandKilograms()
    {
        var engine = PadWithBots(1);
        var mixBefore = engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix);

        Assert.That(TripOf(engine, Launches.Of(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift)), Is.EqualTo(267));
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.EqualTo(mixBefore + 8_000_000));
    }

    [Test]
    public void TwoBots_OnTheDefault_LandIn192Ticks()
    {
        var engine = PadWithBots(2);

        Assert.That(TripOf(engine, Launches.Of(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift, 2)), Is.EqualTo(192));
    }

    [Test]
    public void TwoBots_OnSpreadOut_LandIn176Ticks()
    {
        var engine = PadWithBots(2);
        var written = engine.Execute(new AddProgram(
            Core.Programs.ProgramFor.OfPurpose(new PurposeId("mining")), "Spread Out", FieldVessel.SpreadOut));
        Roster.Keep(engine, ((CommandAccepted)written).Program!.Value);

        Assert.That(TripOf(engine, Launches.Of(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift, 2)), Is.EqualTo(176));
    }

    private static long? DockCraftHold => DockArchetype.CraftHold;

    private static FacilityArchetype DockArchetype => Shipped.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!;

    /// <summary>The work at a site for a crew on the launch program: a run on seed 1's field, or a timed site's ticks.</summary>
    private static long WorkAt(StratumDefinition site, int bots) =>
        site.Field is null
            ? site.WorkTicks!.Value
            : FieldRun.Of(site, DockArchetype,
                Enumerable.Repeat(new CrewMember(Shipped.Catalog.Purpose(site.Purpose!.Value)!.BasicSets[0], Shipped.Catalog.Program(new ProgramId("nearest_rock"))!), bots).ToList(),
                Shipped.Catalog, seed: 1).WorkTicks;

    /// <summary>A new campaign with the first pad built and this many miners free in the hangar.</summary>
    private static SimulationEngine PadWithBots(int bots)
    {
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, DefaultVessel.DockA);
        for (var made = 1; made <= bots; made++)
        {
            var order = BotOrder.New(engine.Snapshot, new BotDesign(Shipped.BasicSet(DefaultVessel.Hauler), null));
            Assert.That(engine.Execute(new PlaceOrder(engine.PlanOrder(order))), Is.InstanceOf<CommandAccepted>());
            var want = made * 1_000L;
            ShippedPads.AdvanceUntil(engine, () => engine.Free(DefaultVessel.Hangar, DefaultVessel.Hauler) == want);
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
    public void EveryBasicSet_IsOneFactoryRun_ThatANewCampaignMayOrder_AndNoRecipeMakesABot()
    {
        var engine = Shipped.Engine();
        foreach (var set in Shipped.Catalog.Purposes.SelectMany(p => p.BasicSets))
        {
            var plan = engine.PlanOrder(BotOrder.New(engine.Snapshot, new BotDesign(set, null)));

            Assert.That((plan.Job!.Lots, plan.Job.Room), Is.EqualTo((1, DefaultVessel.FactoryA)), $"{set.Frame}");
            Assert.That(plan.Refusal, Is.Null, $"{set.Frame}");
        }

        Assert.That(Shipped.Catalog.Items.Where(i => i.Bot && Shipped.Catalog.Schematics.ForOutput(i.Id).Count > 0), Is.Empty);
    }
}
