using Dimenship.Core.Content;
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

    /// <summary>The reactor's line for a recipe, at its full run.</summary>
    private static string? FullRun(SchematicDefinition recipe) =>
        RecipeLoss.FullRun(recipe, Shipped.Catalog.Facility(new("matter_reactor"))!.Run!.Value.Of(recipe), Shipped.Catalog);

    [TestCase("separate_basic", 4_000)]
    [TestCase("separate_technical", 4_975)]
    [TestCase("synthesize_basic", 4_000)]
    [TestCase("recycle_scrap", 100)]
    public void EveryShippedReactorRecipe_LosesItsInputsLessItsOutput(string recipe, long lost)
    {
        Assert.That(RecipeLoss.Of(Recipe(recipe), 1, Shipped.Catalog), Is.EqualTo(lost));
    }

    [TestCase("press_components")]
    [TestCase("assemble_bulkheads")]
    public void ARecipeWithACountedItem_LosesNothingItCanSay(string recipe)
    {
        Assert.That(RecipeLoss.Of(Recipe(recipe), 1, Shipped.Catalog), Is.Null);
    }

    [Test]
    public void ARecipeWithNoInputs_LosesNothing()
    {
        Assert.That(RecipeLoss.Of(Recipe("extract_hydrogen"), 1, Shipped.Catalog), Is.Null, "never a negative loss");
    }

    [Test]
    public void ARecipeWhoseOutputWeighsWhatItsInputsDo_LosesNothing()
    {
        var even = Recipe("separate_basic") with
        {
            Inputs = new[] { new ItemAmount(DefaultVessel.MatterMix, 1_000) },
            Output = new ItemAmount(DefaultVessel.BasicMetals, 1_000),
        };

        Assert.That(RecipeLoss.Of(even, 1, Shipped.Catalog), Is.Null);
        Assert.That(FullRun(even), Is.Null);
    }

    [Test]
    public void FullRun_NamesTheInputsTheOutputAndTheLoss()
    {
        Assert.That(FullRun(Recipe("separate_basic")),
            Is.EqualTo("FULL RUN 250 kg MATTER MIX → 50 kg · 200 kg LOST"));
        Assert.That(FullRun(Recipe("press_components")), Is.Null);
    }

    [Test]
    public void Total_IsWhatTheWholeJobLoses_ShortRunIncluded()
    {
        var reactor = new ExecutorId("reactor_a");
        var factory = new ExecutorId("factory_alpha");
        var separate = new PlannedJob(new SchematicId("separate_basic"), 252, reactor, 0);
        var press = new PlannedJob(new SchematicId("press_components"), 2, factory, 0);

        Assert.That(RecipeLoss.Total(separate, Shipped.Catalog), Is.EqualTo("1,008 kg LOST"));
        Assert.That(RecipeLoss.Total(press, Shipped.Catalog), Is.Null);
        Assert.That(RecipeLoss.Total(null, Shipped.Catalog), Is.Null);
    }

    [Test]
    public void ALossThatIsNotWholeKilograms_KeepsEveryDigit_SoTheLineAddsUp()
    {
        Assert.That(FullRun(Recipe("separate_technical")),
            Is.EqualTo("FULL RUN 250 kg MATTER MIX → 1.25 kg · 248.75 kg LOST"));
        Assert.That(ItemQuantity.Kilograms(500), Is.EqualTo("0.5 kg"));
        Assert.That(ItemQuantity.Kilograms(1_200_400), Is.EqualTo("1,200.4 kg"));
    }
}
