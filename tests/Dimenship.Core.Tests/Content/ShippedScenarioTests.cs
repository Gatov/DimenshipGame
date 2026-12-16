using Dimenship.Core.Content;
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
            Is.EquivalentTo(new[] { ("resource_storage", "basic_metals", 2_400L), ("resource_storage", "hydrogen", 18_000L) }),
            "2.4 Basic Metals and 18 Hydrogen, and nothing else aboard");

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
        Assert.That(standing, Is.EqualTo(6_350), "the standing draw the spec opens at");
        Assert.That(state.Vessel.Transports.Count(t => t.Built), Is.EqualTo(10));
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
    public void EmergencySynthesis_TakesOneAndAHalfHydrogenARun_SoTheExtractorAloneCanReplaceAMiner()
    {
        // Decision 7: 1.5 Hydrogen a run instead of 6, shared by every scenario. The planner never
        // picks it (separate_basic, declared first, also makes Basic Metals), so no plan moves.
        var recipe = Shipped.Catalog.Schematics.Get(new SchematicId("synthesize_basic"));

        Assert.That(recipe.Inputs, Is.EqualTo(new[] { new ItemAmount(new ItemId("hydrogen"), 1_500) }));
        Assert.That(recipe.Output, Is.EqualTo(new ItemAmount(new ItemId("basic_metals"), 200)));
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
        Assert.That(campaign.InitialTasks, Is.EqualTo(freePlay.InitialTasks));
        Assert.That(campaign.InitialTransfers, Is.EqualTo(freePlay.InitialTransfers));
    }

    [Test]
    public void FreePlay_HasNoIntro_BecauseCampaignTellsTheStory()
    {
        Assert.That(Shipped.DefaultVessel.Intro, Is.Null);
    }
}
