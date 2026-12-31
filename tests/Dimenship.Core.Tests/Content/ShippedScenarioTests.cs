using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;
using static Dimenship.Core.Tests.Simulation.Commands;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The shipped scenarios (<c>docs/superpowers/specs/2026-12-14-start-screen-design.md</c>, Decision 1, as
/// amended): the default vessel, which the start screen offers as Sandbox, and Campaign, which is that
/// vessel with the story's locks on, so the Native Strata Archive waits for the lawyer's request. Both open
/// with the four bare slots of
/// <c>docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md</c>, Decision 6.
/// <para>
/// No shipped scenario carries an <c>intro</c>. The field, <c>basedOn</c> and the campaign intro that
/// shows it stay, held by the loader's own tests over an in-memory tree, for the guided scenario a
/// later design may want; a shipped one would bring a test back here.
/// </para>
/// </summary>
public class ShippedScenarioTests
{
    [Test]
    public void Sandbox_AndCampaign_AreTheShippedScenarios()
    {
        Assert.That(
            Shipped.Scenarios.Select(s => (s.Id, s.Label)),
            Is.EqualTo(new[] { ("default_vessel", "Sandbox"), ("campaign", "Campaign") }));
        Assert.That(Shipped.Scenarios.Select(s => s.Intro), Is.All.Null, "Campaign's first plate tells the story's opening");
    }

    [Test]
    public void TheVessel_OpensWithFourBareSlots_AndNineLines()
    {
        // docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md, Decision 6 and "What the numbers come to".
        var catalog = Shipped.Catalog;
        var scenario = Shipped.DefaultVessel;
        var state = ScenarioSeeder.Seed(catalog, scenario);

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
        // hardening of blanks (room programs spec, Decision 8), and their 400 with them. The line from the hangar to
        // Factory Alpha, by which a bot goes to its refit, draws 100 (bot equipment spec, Decision 9).
        Assert.That(standing, Is.EqualTo(6_050), "the standing draw the vessel opens at");
        Assert.That(state.Vessel.Transports.Count(t => t.Built), Is.EqualTo(9));
    }

    /// <summary>
    /// Every slot finished and every line laid, the vessel's standing draw is within what it can supply. The loader holds only
    /// what is built at the start to it, so lines unbuilt in content could take a finished vessel past its capacity, where
    /// no facility works.
    /// </summary>
    [Test]
    public void TheVesselBuiltOut_DrawsNoMoreThanItCanSupply()
    {
        var catalog = Shipped.Catalog;
        var vessel = Shipped.DefaultVessel;

        var standing =
            vessel.Sinks.Sum(id => catalog.Sinks.Single(s => s.Id == id).PowerDraw)
            + vessel.Facilities.Sum(f => catalog.Facility(f.Archetype)!.StandingPowerDraw)
            + vessel.Routes.Sum(r => catalog.Transport(r.Archetype)!.StandingPowerDraw);

        Assert.That(standing, Is.LessThanOrEqualTo(vessel.EnergyCapacity));
    }

    [Test]
    public void WithNoMetalNoMatterMixAndNoMiner_AMinerOrder_IsMadeOnHydrogen()
    {
        // docs/superpowers/specs/2026-12-16-kilogram-economy-design.md, Decision 5, which replaced
        // the reactor's EMERGENCY SYNTHESIS: a player who spent the opening metals on something else
        // presses ASSEMBLE on a miner once, and it finishes by itself. The order names no source since the
        // reactor program: its plan says the metal will be made, and the reactor turns to void dust.
        var catalog = Shipped.Catalog;
        var engine = SimulationEngine.NewGame(catalog, Shipped.DefaultVessel.WithHoldStock(
            new[] { new ItemAmount(DefaultVessel.Hydrogen, 1_500_000) }));
        Assert.That(engine.InHold(DefaultVessel.BasicMetals), Is.Zero, "fixture: no metal left");

        var miner = engine.PlanOrder(BotOrder.New(engine.Snapshot, new BotDesign(Shipped.BasicSet(DefaultVessel.Hauler), null)));

        Assert.That(miner.Job!.Schematic, Is.EqualTo(JobRecipe.SetupOf(DefaultVessel.Hauler)));
        Assert.That(miner.Takes, Is.EqualTo(new[] { new Ingredient(DefaultVessel.BasicMetals, 300_000, 0, true) }));
        Assert.That(miner.Refusal, Is.Null);

        Accept(engine, new PlaceOrder(miner));
        var bound = Units.TicksPerHour * 3;
        var made = new HashSet<SchematicId>();
        for (var tick = 0L; tick < bound && !MinerInTheHangar(engine); tick++)
        {
            engine.Advance(1);
            made.UnionWith(engine.State.Tasks.All.Where(t => t.ExecutorId == DefaultVessel.ReactorA && t.IsJob).Select(t => JobRecipe.SetupOf(t.Job)));
        }

        Assert.That(MinerInTheHangar(engine), Is.True, $"no miner reached the hangar within {bound} ticks");
        Assert.That(made, Is.EqualTo(new[] { DefaultVessel.SynthesizeBasic }), "no Matter Mix and no miner: the metal is separated from void dust");
    }

    private static bool MinerInTheHangar(SimulationEngine engine) =>
        engine.Snapshot.Storages.Single(s => s.Id == DefaultVessel.Hangar).Items
            .Any(i => i.Id == DefaultVessel.Hauler && i.Amount >= SimulationEngine.WholeConstructionUnit);

    [Test]
    public void Campaign_IsTheDefaultVessel_WithTheStorysLocksOn_TwoBotsAboard_AndASeedOfItsOwn()
    {
        var campaign = Shipped.Scenarios.Single(s => s.Id == "campaign");
        var sandbox = Shipped.DefaultVessel;

        Assert.That(campaign.StoryLocks, Is.True);
        Assert.That(sandbox.StoryLocks, Is.False);
        // basedOn takes the vessel whole: every node and its placement, the opening's work and its bare slots.
        Assert.That(campaign.Unfinished, Is.EqualTo(sandbox.Unfinished));
        Assert.That(campaign.EnergyCapacity, Is.EqualTo(sandbox.EnergyCapacity));
        Assert.That(campaign.Hold, Is.EqualTo(sandbox.Hold));
        Assert.That(campaign.Storages, Is.EqualTo(sandbox.Storages));
        Assert.That(campaign.Facilities, Is.EqualTo(sandbox.Facilities));
        Assert.That(campaign.Routes, Is.EqualTo(sandbox.Routes));
        Assert.That(campaign.UnlockedSchematics, Is.EqualTo(sandbox.UnlockedSchematics));
        Assert.That(campaign.InitialTransfers, Is.EqualTo(sandbox.InitialTransfers));

        // What the demo needs from its first minute is the campaign's alone, so Sandbox opens as it always did (spec 2026-12-30, Decisions 1 and 6).
        Assert.That(campaign.Bots.Select(b => (b.Hangar.Value, b.Build)), Is.EqualTo(new[] { "mining", "combat" }
            .Select(purpose => ("hangar", Shipped.Catalog.Purpose(new PurposeId(purpose))!.BasicSet(new ItemId("hauler"))!))));
        Assert.That(campaign.StartSeed, Is.Not.Null);
        Assert.That((sandbox.Bots.Count, sandbox.StartSeed), Is.EqualTo((0, (ulong?)null)));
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
