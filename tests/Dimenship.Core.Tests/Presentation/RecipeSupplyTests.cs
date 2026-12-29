using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// Where each input of an ASSEMBLE order comes from, read off the plan the order would place
/// (<see cref="RecipeSupply"/>). A cost box once compared the recipe's inputs with the
/// raw hold and read SHORT on three demo screens whose order then succeeded, because the missing metal
/// was made from rock or void dust. The plan's lines are written by hand but for the shipped vessel's, because the reading asks
/// nothing but the line.
/// </summary>
public class RecipeSupplyTests
{
    [TestCase(100, 100, false, InputSource.Held)]
    [TestCase(10, 5, false, InputSource.Short)]
    [TestCase(100, 60, true, InputSource.Made)]
    [TestCase(10, 10, false, InputSource.Held)]
    public void AnInput_IsHeldWhole_OrMade_OrShort(long asked, long inStorage, bool beingMade, InputSource source) =>
        Assert.That(RecipeSupply.Of(new Ingredient(new ItemId("metal"), asked, inStorage, beingMade)), Is.EqualTo(source));

    /// <summary>The order plan ASSEMBLE would place for <paramref name="bot"/> on the shipped vessel.</summary>
    private static OrderPlan ShippedPlan(SimulationEngine engine, BotBuild bot) =>
        engine.PlanOrder(BotOrder.New(engine.Snapshot, new BotDesign(bot, null)));

    /// <summary>Where the miner's metal comes from on the shipped vessel.</summary>
    private static InputSource MinersMetal(SimulationEngine engine) =>
        RecipeSupply.Of(ShippedPlan(engine, Shipped.BasicSet(DefaultVessel.Hauler)).Takes.Single(t => t.Item == DefaultVessel.BasicMetals));

    /// <summary>A screen lists the plan's lines and asks no recipe, so the plan has to have them all.</summary>
    [Test]
    public void EveryInput_IsListed_InTheRecipesOrder()
    {
        var engine = Shipped.Engine();
        var builds = engine.Catalog.Purposes.SelectMany(p => p.BasicSets).ToList();
        Assert.That(builds.Select(b => JobRecipe.Of(engine.Catalog, new Assemble(new BotDesign(b, null))).Inputs.Count), Has.Some.GreaterThan(1),
            "fixture: a bot of several materials");

        foreach (var build in builds)
        {
            var plan = ShippedPlan(engine, build);
            Assert.That(plan.Takes.Select(t => new ItemAmount(t.Item, t.Asked)), Is.EqualTo(JobRecipe.Of(engine.Catalog, plan.Work!).Inputs));
        }
    }

    [Test]
    public void OnTheShippedVessel_AfterPad1_TheMinersMetal_IsMade()
    {
        // The demo's beat 2: the pad takes 6,000 kg of the opening 6,200, and the miner wants 300.
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, DefaultVessel.DockA);

        Assert.That(MinersMetal(engine), Is.EqualTo(InputSource.Made), "200 kg held, and the opening rock makes the rest");
    }

    [Test]
    public void OnTheShippedVessel_WithAPadAndNothingElse_TheMinersMetal_IsMadeOnceVoidDustIsAboard()
    {
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, DefaultVessel.DockA);
        foreach (var storage in new[] { DefaultVessel.ResourceStorage, DefaultVessel.ExtractorBuffer })
        {
            engine.State.Vessel.Storages.Single(s => s.Id == storage).Stock.Clear();
        }

        engine.Advance(1);
        Assert.That(MinersMetal(engine), Is.EqualTo(InputSource.Short), "a reactor has nothing to make it from yet");

        for (var ticks = 0; ticks < 1_000 && MinersMetal(engine) == InputSource.Short; ticks++)
        {
            engine.Advance(1);
        }

        Assert.That(MinersMetal(engine), Is.EqualTo(InputSource.Made), "the extractor brings void dust, and the order finishes by itself");
    }
}
