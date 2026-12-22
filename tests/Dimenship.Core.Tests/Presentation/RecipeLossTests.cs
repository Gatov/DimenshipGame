using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// What a recipe loses, on the shipped catalog (issue #98, <c>2026-12-22-reactor-remainder-design.md</c>): the weight
/// of its inputs less its output's, shown only where every one of them is weighed and something is lost.
/// </summary>
public class RecipeLossTests
{
    private static SchematicDefinition Recipe(string id) => Shipped.Catalog.Schematics.Get(new SchematicId(id));

    [TestCase("separate_basic", 200_000)]
    [TestCase("separate_technical", 248_750)]
    [TestCase("synthesize_basic", 80_000)]
    [TestCase("recycle_scrap", 8_000)]
    public void EveryShippedReactorRecipe_LosesItsInputsLessItsOutput(string recipe, long lost)
    {
        Assert.That(RecipeLoss.Of(Recipe(recipe), Shipped.Catalog), Is.EqualTo(lost));
    }

    [TestCase("press_components")]
    [TestCase("assemble_bulkheads")]
    public void ARecipeWithACountedItem_LosesNothingItCanSay(string recipe)
    {
        Assert.That(RecipeLoss.Of(Recipe(recipe), Shipped.Catalog), Is.Null);
    }

    [Test]
    public void ARecipeWithNoInputs_LosesNothing()
    {
        Assert.That(RecipeLoss.Of(Recipe("extract_hydrogen"), Shipped.Catalog), Is.Null, "never a negative loss");
    }

    [Test]
    public void ARecipeWhoseOutputWeighsWhatItsInputsDo_LosesNothing()
    {
        var even = Recipe("separate_basic") with
        {
            Inputs = new[] { new ItemAmount(DefaultVessel.MatterMix, 50_000) },
            Output = new ItemAmount(DefaultVessel.BasicMetals, 50_000),
        };

        Assert.That(RecipeLoss.Of(even, Shipped.Catalog), Is.Null);
        Assert.That(RecipeLoss.EachRun(even, Shipped.Catalog), Is.Null);
    }

    [Test]
    public void EachRun_NamesTheInputsTheOutputAndTheLoss()
    {
        Assert.That(RecipeLoss.EachRun(Recipe("separate_basic"), Shipped.Catalog),
            Is.EqualTo("EACH RUN 250 kg MATTER MIX → 50 kg · 200 kg LOST"));
        Assert.That(RecipeLoss.EachRun(Recipe("press_components"), Shipped.Catalog), Is.Null);
    }

    [Test]
    public void Total_IsTheRunsTimesTheLoss_OfTheJobsThatLoseAnything()
    {
        var reactor = new ExecutorId("reactor_a");
        var factory = new ExecutorId("factory_alpha");
        var separate = new PlannedJob(new SchematicId("separate_basic"), 5, reactor, 0);
        var press = new PlannedJob(new SchematicId("press_components"), 2, factory, 0);

        Assert.That(RecipeLoss.Total(new[] { separate, press }, Shipped.Catalog), Is.EqualTo("1,000 kg LOST"));
        Assert.That(RecipeLoss.Total(new[] { press }, Shipped.Catalog), Is.Null);
        Assert.That(RecipeLoss.Total(Array.Empty<PlannedJob>(), Shipped.Catalog), Is.Null);
    }

    [Test]
    public void ALossThatIsNotWholeKilograms_KeepsEveryDigit_SoTheLineAddsUp()
    {
        Assert.That(RecipeLoss.EachRun(Recipe("separate_technical"), Shipped.Catalog),
            Is.EqualTo("EACH RUN 250 kg MATTER MIX → 1.25 kg · 248.75 kg LOST"));
        Assert.That(ItemQuantity.Kilograms(500), Is.EqualTo("0.5 kg"));
        Assert.That(ItemQuantity.Kilograms(1_200_400), Is.EqualTo("1,200.4 kg"));
    }
}
