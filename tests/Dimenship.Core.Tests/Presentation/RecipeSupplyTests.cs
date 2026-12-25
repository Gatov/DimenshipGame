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
/// (<see cref="RecipeSupply"/>). The Loadouts cost box once compared the recipe's inputs with the
/// raw hold and read SHORT on three demo screens whose order then succeeded, because the missing metal
/// was made from rock or void dust. Plans are written by hand but for the shipped vessel's, because the reading asks
/// nothing but the plan.
/// </summary>
public class RecipeSupplyTests
{
    private static readonly ItemId Metal = new("metal");
    private static readonly ItemId Wire = new("wire");
    private static readonly SchematicDefinition MakeProbe = new()
    {
        Id = new SchematicId("make_probe"),
        Inputs = new[] { new ItemAmount(Metal, 100), new ItemAmount(Wire, 10) },
        Output = new ItemAmount(new ItemId("probe"), 1),
        EffortPerRun = new WorkAmount(1),
        EnergyPerRun = new EnergyAmount(1),
        RequiredFacilityType = FacilityType.Factory,
    };

    private static IReadOnlyList<InputSupply> Supply(params Ingredient[] takes) =>
        RecipeSupply.Of(new OrderPlan(new OrderRequest(MakeProbe.Output), null, takes, false, 0, null), MakeProbe);

    [Test]
    public void EveryInput_IsListed_InTheRecipesOrder_WithWhereItComesFrom()
    {
        var supply = Supply(new Ingredient(Metal, 100, 100, false), new Ingredient(Wire, 10, 5, false));

        Assert.That(supply, Is.EqualTo(new[]
        {
            new InputSupply(new ItemAmount(Metal, 100), InputSource.Held),
            new InputSupply(new ItemAmount(Wire, 10), InputSource.Short),
        }));
    }

    [Test]
    public void AnInputPartlyHeld_AndTheRestMade_IsMade() =>
        Assert.That(Supply(new Ingredient(Metal, 100, 60, true), new Ingredient(Wire, 10, 10, false)).Select(l => l.Source),
            Is.EqualTo(new[] { InputSource.Made, InputSource.Held }));

    private static InputSupply Line(IReadOnlyList<InputSupply> supply, ItemId item) =>
        supply.Single(line => line.Input.Item == item);

    /// <summary>The order plan ASSEMBLE would place for <paramref name="bot"/> on the shipped vessel, read for its supply.</summary>
    private static IReadOnlyList<InputSupply> ShippedSupply(SimulationEngine engine, ItemId bot)
    {
        var design = new BotDesign(Shipped.BasicSet(bot), null);
        return RecipeSupply.Of(engine.PlanOrder(BotOrder.New(engine.Snapshot, design)), JobRecipe.Of(engine.Catalog, new Assemble(design)));
    }

    [Test]
    public void OnTheShippedVessel_AfterPad1_TheMinersMetal_IsMade()
    {
        // The demo's beat 2: the pad takes 6,000 kg of the opening 6,200, and the miner wants 300.
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, DefaultVessel.DockA);

        var metal = Line(ShippedSupply(engine, DefaultVessel.Hauler), DefaultVessel.BasicMetals);

        Assert.That(metal.Source, Is.EqualTo(InputSource.Made), "200 kg held, and the opening rock makes the rest");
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
        Assert.That(Metal(), Is.EqualTo(InputSource.Short), "a reactor has nothing to make it from yet");

        for (var ticks = 0; ticks < 1_000 && Metal() == InputSource.Short; ticks++)
        {
            engine.Advance(1);
        }

        Assert.That(Metal(), Is.EqualTo(InputSource.Made), "the extractor brings void dust, and the order finishes by itself");

        InputSource Metal() => Line(ShippedSupply(engine, DefaultVessel.Hauler), DefaultVessel.BasicMetals).Source;
    }
}
