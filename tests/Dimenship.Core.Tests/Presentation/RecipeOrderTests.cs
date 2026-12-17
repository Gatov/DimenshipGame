using Dimenship.Core.Content;
using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Production;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// The order behind ASSEMBLE, on the shipped vessel. The order is run through <c>Execute</c> as
/// well as inspected, because an order the kernel refuses is no order. A bot's order delivers to
/// the hangar (launch holoscreen spec Decision 2), the one place a launch crews from.
/// </summary>
public class RecipeOrderTests
{
    [Test]
    public void ABotsOrder_DeliversToTheHangar()
    {
        var order = RecipeOrder.For(Shipped.Catalog, Shipped.DefaultVessel, DefaultVessel.ExtractionBot);

        Assert.That(order, Is.Not.Null);
        Assert.That(order!.Recipe.Id, Is.EqualTo(DefaultVessel.AssembleExtractionBot));
        Assert.That(order.Recipe.Inputs, Is.EqualTo(new[]
        {
            new ItemAmount(DefaultVessel.BasicMetals, 300_000),
        }));
        Assert.That(order.Order.Goal, Is.EqualTo(new ItemAmount(DefaultVessel.ExtractionBot, 1_000)));
        Assert.That(order.Order.Destination, Is.EqualTo(DefaultVessel.Hangar), "the first pad's hangar, where a launch finds it");
    }

    [Test]
    public void AnOrderForAnythingButABot_DeliversToTheMainHold()
    {
        var gadget = new ItemId("gadget");
        var ore = new ItemId("ore");
        var builder = new WorldBuilder()
            .Item(gadget)
            .Item(ore)
            .Storage(new StorageId("hangar"))
            .Producer(new ExecutorId("pad"), FacilityType.MissionDock, null, hangar: new StorageId("hangar"))
            .Schematic(new SchematicId("make_gadget"), new ItemAmount(gadget, 1_000),
                FacilityType.Factory, inputs: new ItemAmount(ore, 1_000));

        var order = RecipeOrder.For(builder.Catalog(), builder.Scenario(), gadget);

        Assert.That(order, Is.Not.Null);
        Assert.That(order!.Order.Destination, Is.Null, "no destination is the main hold");
    }

    [Test]
    public void For_TheEvidenceBot_Costs65KgOfBasicMetals_And35KgOfTechnicalMaterials()
    {
        var order = RecipeOrder.For(Shipped.Catalog, Shipped.DefaultVessel, DefaultVessel.EvidenceBot);

        Assert.That(order, Is.Not.Null);
        Assert.That(order!.Recipe.Inputs, Is.EqualTo(new[]
        {
            new ItemAmount(DefaultVessel.BasicMetals, 65_000),
            new ItemAmount(DefaultVessel.TechnicalMaterials, 35_000),
        }));
    }

    [Test]
    public void For_AnItemNothingMakes_IsNull()
    {
        Assert.That(RecipeOrder.For(Shipped.Catalog, Shipped.DefaultVessel, DefaultVessel.MatterMix), Is.Null);
    }

    [Test]
    public void For_AnItemTwoRecipesMake_IsNull()
    {
        var gadget = new ItemId("gadget");
        var ore = new ItemId("ore");
        var builder = new WorldBuilder()
            .Item(gadget)
            .Item(ore)
            .Schematic(new SchematicId("make_gadget_slowly"), new ItemAmount(gadget, 1_000),
                FacilityType.Factory, inputs: new ItemAmount(ore, 1_000))
            .Schematic(new SchematicId("make_gadget_quickly"), new ItemAmount(gadget, 1_000),
                FacilityType.Factory, inputs: new ItemAmount(ore, 2_000));

        Assert.That(RecipeOrder.For(builder.Catalog(), builder.Scenario(), gadget), Is.Null, "one cost shown and another spent");
    }

    [Test]
    public void UnderWay_CountsAPlanDeliveringTheBotToTheHangar()
    {
        var engine = Shipped.Engine();
        var bot = DefaultVessel.ExtractionBot;
        var order = RecipeOrder.For(Shipped.Catalog, Shipped.DefaultVessel, bot)!;

        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, bot), Is.False, "before any order");

        var result = engine.Execute(order.Order);

        Assert.That(result, Is.InstanceOf<CommandAccepted>());
        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, bot), Is.True, "on the snapshot the press returns");
        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, DefaultVessel.EvidenceBot), Is.False, "another item's order");

        var plan = ((CommandAccepted)result).Plan;
        for (var i = 0; i < 2_000 && engine.Available(DefaultVessel.Hangar, bot) < 1_000; i++)
        {
            engine.Advance(1);
        }

        Assert.That(engine.Available(DefaultVessel.Hangar, bot), Is.EqualTo(1_000), "the bot reached the hangar");
        engine.Advance(1);
        Assert.That(engine.Snapshot.Plans.Single(p => p.Id == plan).State, Is.EqualTo(PlanState.Complete));
        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, bot), Is.False, "once the plan ends");
    }

    [Test]
    public void UnderWay_CountsAnOrderForTheBot_BesideThePlans_UntilItCompletes()
    {
        // The replay harness places orders (room programs plan, Task 9) while the shell still
        // commits plans; read only the plans, it ordered a second miner every tick the first was made.
        var engine = Shipped.Engine();
        var bot = DefaultVessel.ExtractionBot;
        var goal = RecipeOrder.For(Shipped.Catalog, Shipped.DefaultVessel, bot)!.Order;

        var plan = engine.PlanOrder(new Dimenship.Core.Orders.OrderRequest(goal.Goal, goal.Destination));
        Assert.That(engine.Execute(new PlaceOrder(plan)), Is.InstanceOf<CommandAccepted>());

        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, bot), Is.True, "on the snapshot the order returns");
        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, DefaultVessel.EvidenceBot), Is.False, "another item's order");

        for (var i = 0; i < 3_000 && engine.Snapshot.Orders.Single().State == OrderState.Active; i++)
        {
            engine.Advance(1);
        }

        Assert.That(engine.Snapshot.Orders.Single().State, Is.EqualTo(OrderState.Complete), "fixture: the bot was made");
        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, bot), Is.False, "once the order completes");
    }

    [Test]
    public void Progress_CountsTheOrdersFinishedSteps_AndIsNullBeforeAndAfter()
    {
        var engine = Shipped.Engine();
        var bot = DefaultVessel.ExtractionBot;

        Assert.That(RecipeOrder.Progress(engine.Snapshot, bot), Is.Null, "before any order");

        engine.Execute(RecipeOrder.For(Shipped.Catalog, Shipped.DefaultVessel, bot)!.Order);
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
    public void UnderWay_IsFalse_ForAPlanDeliveringTheBotAnywhereButTheHoldOrAHangar()
    {
        // A factory's buffer is the one other place a bot may be put down. A plan carrying one
        // there is not ASSEMBLE's, and counting it would read ASSEMBLING over nothing assembled.
        var bot = DefaultVessel.ExtractionBot;
        var snapshot = Shipped.Engine().Snapshot;
        var elsewhere = snapshot with
        {
            Plans = new[]
            {
                new CommittedPlanState(new PlanId(1), new ItemAmount(bot, 1_000), DefaultVessel.FactoryABuffer, 0,
                    Array.Empty<TaskId>(), 0, PlanState.Active, Priority.Normal, false),
            },
        };

        Assert.That(RecipeOrder.UnderWay(elsewhere, bot), Is.False);
        Assert.That(RecipeOrder.Progress(elsewhere, bot), Is.Null);
    }

    [Test]
    public void AFullHangar_RefusesTheSeventhBot_AtTheOrder_AndNoBeltFreezes()
    {
        // Six bots fill the hangar (capacityPermille 30 of a bot's 200000), and a bot never leaves
        // it but on a launch that holds its room. A seventh, ordered anyway, used to be made and
        // then wait at the head of the factory's line for good, holding every later bot behind it
        // (Ruling F-1). It is refused at the order now, which is a state the player can recover from.
        var engine = Shipped.Engine();
        var bot = DefaultVessel.ExtractionBot;
        engine.State.Vessel.Storages.Single(s => s.Id == DefaultVessel.Hangar).Stock.Add(new StoredItem(bot, 6_000));

        var result = engine.Execute(RecipeOrder.For(Shipped.Catalog, Shipped.DefaultVessel, bot)!.Order);

        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Issues.Select(i => i.Kind), Does.Contain(DraftIssueKind.HangarFull));
        Assert.That(engine.Snapshot.Plans, Is.Empty, "no plan is placed");
        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, bot), Is.False);

        engine.Advance(500);
        Assert.That(
            engine.Snapshot.Transports.Single(t => t.Id == DefaultVessel.FactoryAHangar).Status,
            Is.Not.EqualTo(ExecutorStatus.AllQueuedTasksBlocked));
    }
}
