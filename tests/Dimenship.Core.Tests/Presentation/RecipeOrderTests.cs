using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// The order behind ASSEMBLE, on the shipped vessel. The order is run through <c>Execute</c> as
/// well as inspected, because an order the kernel refuses is no order.
/// </summary>
public class RecipeOrderTests
{
    [Test]
    public void For_TheExtractionBot_IsItsOneRecipe_OrderingOneWholeBotIntoTheHold()
    {
        var order = RecipeOrder.For(Shipped.Catalog, DefaultVessel.ExtractionBot);

        Assert.That(order, Is.Not.Null);
        Assert.That(order!.Recipe.Id, Is.EqualTo(DefaultVessel.AssembleExtractionBot));
        Assert.That(order.Recipe.Inputs, Is.EqualTo(new[]
        {
            new ItemAmount(DefaultVessel.BasicMetals, 2_000),
        }));
        Assert.That(order.Order.Goal, Is.EqualTo(new ItemAmount(DefaultVessel.ExtractionBot, 1_000)));
        Assert.That(order.Order.Destination, Is.Null, "no destination is the main hold");
    }

    [Test]
    public void For_TheEvidenceBot_CostsThreeThousandBasicMetals()
    {
        var order = RecipeOrder.For(Shipped.Catalog, DefaultVessel.EvidenceBot);

        Assert.That(order, Is.Not.Null);
        Assert.That(order!.Recipe.Inputs, Is.EqualTo(new[]
        {
            new ItemAmount(DefaultVessel.BasicMetals, 3_000),
        }));
    }

    [Test]
    public void For_AnItemNothingMakes_IsNull()
    {
        Assert.That(RecipeOrder.For(Shipped.Catalog, DefaultVessel.MatterMix), Is.Null);
    }

    [Test]
    public void For_AnItemTwoRecipesMake_IsNull()
    {
        var gadget = new ItemId("gadget");
        var ore = new ItemId("ore");
        var catalog = new WorldBuilder()
            .Item(gadget)
            .Item(ore)
            .Schematic(new SchematicId("make_gadget_slowly"), new ItemAmount(gadget, 1_000),
                FacilityType.Factory, inputs: new ItemAmount(ore, 1_000))
            .Schematic(new SchematicId("make_gadget_quickly"), new ItemAmount(gadget, 1_000),
                FacilityType.Factory, inputs: new ItemAmount(ore, 2_000))
            .Catalog();

        Assert.That(RecipeOrder.For(catalog, gadget), Is.Null, "one cost shown and another spent");
    }

    [Test]
    public void UnderWay_IsTrue_FromTheMomentTheOrderIsAccepted_UntilItsPlanEnds()
    {
        var engine = Shipped.Engine();
        var bot = DefaultVessel.ExtractionBot;
        var order = RecipeOrder.For(Shipped.Catalog, bot)!;

        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, bot), Is.False, "before any order");

        var result = engine.Execute(order.Order);

        Assert.That(result, Is.InstanceOf<CommandAccepted>());
        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, bot), Is.True, "on the snapshot the press returns");
        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, DefaultVessel.EvidenceBot), Is.False, "another item's order");

        var plan = ((CommandAccepted)result).Plan;
        for (var i = 0; i < 2_000 && engine.Free(DefaultVessel.ResourceStorage, bot) < 1_000; i++)
        {
            engine.Advance(1);
        }

        Assert.That(engine.Free(DefaultVessel.ResourceStorage, bot), Is.EqualTo(1_000), "the bot reached the hold");
        engine.Advance(1);
        Assert.That(engine.Snapshot.Plans.Single(p => p.Id == plan).State, Is.EqualTo(PlanState.Complete));
        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, bot), Is.False, "once the plan ends");
    }

    [Test]
    public void Progress_CountsTheOrdersFinishedSteps_AndIsNullBeforeAndAfter()
    {
        var engine = Shipped.Engine();
        var bot = DefaultVessel.ExtractionBot;

        Assert.That(RecipeOrder.Progress(engine.Snapshot, bot), Is.Null, "before any order");

        engine.Execute(RecipeOrder.For(Shipped.Catalog, bot)!.Order);
        var progress = RecipeOrder.Progress(engine.Snapshot, bot);

        Assert.That(progress, Is.Not.Null);
        var first = progress!.Value;
        Assert.That(first.Done, Is.EqualTo(0));
        Assert.That(first.Total, Is.GreaterThan(1), "an order is several steps: inputs carried, the run, the bot carried home");

        var seen = new List<int> { first.Done };
        for (var i = 0; i < 3_000 && RecipeOrder.UnderWay(engine.Snapshot, bot); i++)
        {
            engine.Advance(1);
            if (RecipeOrder.Progress(engine.Snapshot, bot) is { } now && now.Done != seen[^1])
            {
                Assert.That(now.Total, Is.EqualTo(first.Total), "the step count holds while the order runs");
                seen.Add(now.Done);
            }
        }

        Assert.That(seen, Is.Ordered, "steps only go forward");
        Assert.That(seen.Count, Is.GreaterThan(1), "the reading moves while the order runs");
        Assert.That(RecipeOrder.Progress(engine.Snapshot, bot), Is.Null, "once the plan ends");
    }

    [Test]
    public void UnderWay_IsFalse_ForAPlanThatOnlyCarriesTheItemSomewhere_AsTheLaunchPadsLoadDoes()
    {
        var engine = Shipped.Engine();
        var bot = DefaultVessel.ExtractionBot;
        engine.Execute(RecipeOrder.For(Shipped.Catalog, bot)!.Order);
        for (var i = 0; i < 3_000 && RecipeOrder.UnderWay(engine.Snapshot, bot); i++)
        {
            engine.Advance(1);
        }

        Assert.That(engine.Free(DefaultVessel.ResourceStorage, bot), Is.EqualTo(1_000), "the bot is made and in the hold");

        var load = engine.Execute(new OrderGoal(new ItemAmount(bot, 1_000), DefaultVessel.DockAHold));

        Assert.That(load, Is.InstanceOf<CommandAccepted>());
        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, bot), Is.False,
            "loading a bot onto a pad is not assembling one, and ASSEMBLE must not read ASSEMBLING");
    }
}
