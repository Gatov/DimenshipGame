using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>What MAKE HERE says of an amount and of the most a run makes (batch size spec, Decision 10), on the shipped machines.</summary>
public class RunWordsTests
{
    [TestCase("press_components", 1, "1 RUN · 8 s")]
    [TestCase("press_components", 16, "1 RUN · 8 s")]
    [TestCase("press_components", 20, "16 + 4 · 2 RUNS · 16 s")]
    [TestCase("press_components", 32, "2 x 16 · 2 RUNS · 16 s")]
    [TestCase("press_components", 100, "6 x 16 + 4 · 7 RUNS · 56 s")]
    [TestCase("assemble_dock_unit", 2, "2 x 1 · 2 RUNS · 32 s")]
    [TestCase("separate_basic", 120, "2 x 50 + 20 kg · 3 RUNS · 24 s")]
    [TestCase("separate_technical", 60, "1.25 + 0.25 kg · 2 RUNS · 16 s")]
    [TestCase("separate_basic", 100_000, "2,000 x 50 kg · 2,000 RUNS · 16,000 s")]
    public void AnAmount_IsSaidInItsRuns(string recipe, int lots, string said)
    {
        var (made, lot, shape) = On(recipe);

        Assert.That(RunWords.Of(made, lot, shape, lots), Is.EqualTo(said));
    }

    [TestCase("press_components", "UP TO 16 A RUN · 150 kJ EACH")]
    [TestCase("assemble_bulkheads", "UP TO 1 A RUN · 2,400 kJ EACH")]
    [TestCase("separate_basic", "UP TO 50 kg A RUN · 48 kJ A KG")]
    [TestCase("synthesize_basic", "UP TO 5 kg A RUN · 480 kJ A KG")]
    [TestCase("separate_technical", "UP TO 1.25 kg A RUN · 1,920 kJ A KG")]
    [TestCase("recycle_scrap", "UP TO 72 kg A RUN · 33 kJ A KG")]
    public void TheMostOfARun_IsSaidWithTheEnergyThatLimitsIt(string recipe, string said)
    {
        var (made, lot, shape) = On(recipe);

        Assert.That(RunWords.Most(made, lot, shape), Is.EqualTo(said));
    }

    private static (ItemDefinition Good, long Lot, Core.Production.RunShape Shape) On(string id)
    {
        var recipe = Shipped.Catalog.Schematics.Get(new(id));
        var machine = Shipped.Catalog.Facilities.Single(f => f.Type == recipe.RequiredFacilityType);
        return (Shipped.Catalog.Item(recipe.Output.Item)!, recipe.Output.Quantity, machine.Run!.Value.Of(recipe));
    }
}
