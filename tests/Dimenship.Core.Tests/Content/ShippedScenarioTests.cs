using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The shipped scenarios (<c>docs/superpowers/specs/2026-12-14-start-screen-design.md</c>, Decision 1):
/// Free play, and Campaign's own, which the start screen's Campaign door starts and never offers as a
/// button of its own. Campaign is Free play's vessel with the story's locks on, so the Native Strata
/// Archive waits for the lawyer's request. The Introduction it once stood beside was Free play's vessel with the story's four
/// sentences in front of it, which is what Campaign's first plate already shows, so it was a second
/// copy of the opening and a choice a new player could not make well.
/// <para>
/// The unfinished vessel stands between them (<c>docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md</c>,
/// Decisions 6 and 7): Free play's vessel with four slots bare and a thin opening hold of its own.
/// </para>
/// <para>
/// No shipped scenario carries an <c>intro</c>. The field, <c>basedOn</c> and the campaign intro that
/// shows it stay, held by the loader's own tests over an in-memory tree, for the guided scenario a
/// later design may want; a shipped one would bring a test back here.
/// </para>
/// </summary>
public class ShippedScenarioTests
{
    [Test]
    public void FreePlay_TheUnfinishedVessel_AndCampaign_AreTheShippedScenarios()
    {
        Assert.That(
            Shipped.Scenarios.Select(s => (s.Id, s.Label)),
            Is.EqualTo(new[]
            {
                ("default_vessel", "Free play"), ("unfinished_vessel", "Unfinished vessel"), ("campaign", "Campaign"),
            }));
    }

    [Test]
    public void TheUnfinishedVessel_OpensAsTheSpecSays()
    {
        // docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md, Decisions 6 and 7, and
        // "What the numbers come to".
        var catalog = Shipped.Catalog;
        var scenario = Shipped.Unfinished;
        var state = ScenarioSeeder.Seed(catalog, scenario);

        var aboard = state.Vessel.Storages
            .SelectMany(s => s.Stock.Where(stock => stock.Amount > 0).Select(stock => (s.Id.Value, stock.Item.Value, stock.Amount)))
            .ToList();
        Assert.That(
            aboard,
            Is.EquivalentTo(new[] { ("resource_storage", "basic_metals", 6_300_000L), ("resource_storage", "hydrogen", 1_500_000L) }),
            "6,300 kg of Basic Metals and 1,500 kg of Hydrogen, and nothing else aboard (the kilogram economy's revision)");

        var unfinished = scenario.Unfinished!;
        Assert.That(unfinished.Material.Value, Is.EqualTo("bulkhead"));
        Assert.That(unfinished.Prices, Is.EqualTo(new long[] { 6_000, 10_000, 16_000, 24_000 }));
        Assert.That(
            unfinished.LinesLeftUnbuilt.Select(l => l.Value),
            Is.EqualTo(new[] { "factory_link_ab", "factory_link_bc" }));
        Assert.That(
            unfinished.Slots.Select(s => (s.Facility.Value, s.SupplyLine.Value, s.History)),
            Is.EqualTo(new[]
            {
                ("reactor_b", "reactor_b_feed", "Shielding never installed."),
                ("factory_b", "factory_b_feed_components", "Deck plating never laid."),
                ("factory_c", "factory_c_feed_modules", "Frame open to the outer hull."),
                ("dock_b", "dock_b_supply", "Cradle mounts never fitted."),
            }));

        var standing =
            state.Vessel.Sinks.Sum(id => catalog.Sinks.Single(s => s.Id == id).PowerDraw)
            + state.Vessel.Facilities.Where(f => f.Built).Sum(f => catalog.Facility(f.Archetype)!.StandingPowerDraw)
            + state.Vessel.Transports.Where(t => t.Built).Sum(t => catalog.Transport(t.Archetype)!.StandingPowerDraw);
        // The spec opened at 6,350 with Reactor Alpha's two treatment lines built; they went with the
        // hardening of blanks (room programs spec, Decision 8), and their 400 with them.
        Assert.That(standing, Is.EqualTo(5_950), "the standing draw the vessel opens at");
        Assert.That(state.Vessel.Transports.Count(t => t.Built), Is.EqualTo(8));
    }

    [Test]
    public void TheUnfinishedVessel_IsFreePlaysVessel_WithFreePlaysRecipes()
    {
        var unfinished = Shipped.Unfinished;
        var freePlay = Shipped.DefaultVessel;

        Assert.That(freePlay.Unfinished, Is.Null);
        Assert.That(unfinished.StoryLocks, Is.False);
        Assert.That(unfinished.Facilities, Is.EqualTo(freePlay.Facilities));
        Assert.That(unfinished.Routes, Is.EqualTo(freePlay.Routes));
        Assert.That(unfinished.UnlockedSchematics, Is.EqualTo(freePlay.UnlockedSchematics));
        Assert.That(unfinished.InitialTransfers, Is.EqualTo(freePlay.InitialTransfers));
    }

    [Test]
    public void TheUnfinishedVessel_WithNoMetalAndNoMiner_AMinerOrder_IsMadeOnHydrogen()
    {
        // docs/superpowers/specs/2026-12-16-kilogram-economy-design.md, Decision 5, which replaced
        // the reactor's EMERGENCY SYNTHESIS: a player who spent the opening metals on something else
        // presses ASSEMBLE on a miner once, and it finishes by itself. The order names no source since the
        // reactor program: its plan says to mine or wait, and the reactor turns to hydrogen.
        var catalog = Shipped.Catalog;
        var engine = SimulationEngine.NewGame(catalog, Shipped.Unfinished);
        // The opening metal is spent: ejected here, since an order only counts on free stock and two
        // orders may count on the same stock (the planner's supply is storage's free stock and nothing
        // else), so an order placed first would not take it out of the miner's reach until called.
        var metals = engine.Snapshot.Resources.Single(r => r.Id == DefaultVessel.BasicMetals).Amount;
        Accept(engine, new EjectStock(DefaultVessel.BasicMetals, metals));
        Assert.That(engine.InHold(DefaultVessel.BasicMetals), Is.Zero, "fixture: no metal left");

        var miner = engine.PlanOrder(RecipeOrder.For(catalog, Shipped.Unfinished, DefaultVessel.ExtractionBot)!.Request);

        Assert.That(miner.Jobs.Select(j => j.Schematic), Is.EqualTo(new[] { new SchematicId("assemble_extraction_bot") }));
        Assert.That(miner.Raws.Single(r => r.Item == DefaultVessel.MatterMix).Source, Is.EqualTo(RawSource.MineOrWait));
        Assert.That(miner.Refusal, Is.Null);

        Accept(engine, new PlaceOrder(miner));
        var bound = Units.TicksPerHour * 3;
        var made = new HashSet<SchematicId>();
        for (var tick = 0L; tick < bound && !MinerInTheHangar(engine); tick++)
        {
            engine.Advance(1);
            made.UnionWith(engine.State.Tasks.All.Where(t => t.ExecutorId == DefaultVessel.ReactorA && t.IsProduce).Select(t => t.Produce.Schematic));
        }

        Assert.That(MinerInTheHangar(engine), Is.True, $"no miner reached the hangar within {bound} ticks");
        Assert.That(made, Is.EqualTo(new[] { DefaultVessel.SynthesizeBasic }), "no Matter Mix and no miner: the metal is synthesized from hydrogen");
    }

    private static bool MinerInTheHangar(SimulationEngine engine) =>
        engine.Snapshot.Storages.Single(s => s.Id == DefaultVessel.Hangar).Items
            .Any(i => i.Id == DefaultVessel.ExtractionBot && i.Amount >= SimulationEngine.WholeConstructionUnit);

    private static void Accept(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    [Test]
    public void Campaign_IsFreePlaysVessel_WithTheStorysLocksOn()
    {
        var campaign = Shipped.Scenarios.Single(s => s.Id == "campaign");
        var freePlay = Shipped.DefaultVessel;

        Assert.That(campaign.StoryLocks, Is.True);
        Assert.That(freePlay.StoryLocks, Is.False);
        Assert.That(campaign.Intro, Is.Null, "Campaign's intro is the director's plate, not a scenario intro");
        // basedOn takes the vessel whole: every node and its placement, and the opening's work.
        Assert.That(campaign.EnergyCapacity, Is.EqualTo(freePlay.EnergyCapacity));
        Assert.That(campaign.Hold, Is.EqualTo(freePlay.Hold));
        Assert.That(campaign.Storages, Is.EqualTo(freePlay.Storages));
        Assert.That(campaign.Facilities, Is.EqualTo(freePlay.Facilities));
        Assert.That(campaign.Routes, Is.EqualTo(freePlay.Routes));
        Assert.That(campaign.UnlockedSchematics, Is.EqualTo(freePlay.UnlockedSchematics));
        Assert.That(campaign.InitialTransfers, Is.EqualTo(freePlay.InitialTransfers));
    }

    [Test]
    public void FreePlay_HasNoIntro_BecauseCampaignTellsTheStory()
    {
        Assert.That(Shipped.DefaultVessel.Intro, Is.Null);
    }

    [Test]
    public void WithHoldStock_ReplacesTheHoldsOpeningList_AndTouchesNoOtherStorage()
    {
        var vessel = Shipped.DefaultVessel;
        var stock = new[] { new ItemAmount(new ItemId("hydrogen"), 5000) };

        var stocked = vessel.WithHoldStock(stock);

        Assert.That(stocked.Storages.Single(s => s.Id == vessel.Hold).Initial, Is.EqualTo(stock));
        Assert.That(
            stocked.Storages.Where(s => s.Id != vessel.Hold),
            Is.EqualTo(vessel.Storages.Where(s => s.Id != vessel.Hold)));
        Assert.That(
            vessel.Storages.Single(s => s.Id == vessel.Hold).Initial, Has.Some.Matches<ItemAmount>(a => a.Item.Value == "matter_mix"),
            "the scenario it copied from is unchanged");

        var world = ScenarioSeeder.Seed(Shipped.Catalog, stocked);
        var hold = world.Vessel.Storages.Single(s => s.Id == vessel.Hold);
        Assert.That(hold.Stock.Select(i => (i.Item.Value, i.Amount)), Is.EqualTo(new[] { ("hydrogen", 5000L) }));
    }
}
