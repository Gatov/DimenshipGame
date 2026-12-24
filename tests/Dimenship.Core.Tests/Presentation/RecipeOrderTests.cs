using Dimenship.Core.Content;
using Dimenship.Core.Orders;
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
    public void ABotsOrder_DeliversToTheHangar_BeforeAnyPadIsBuilt()
    {
        var opening = Shipped.Engine().Snapshot;
        Assert.That(opening.Executors.Where(e => e.Type == FacilityType.MissionDock).Select(e => e.Built), Is.EqualTo(new[] { false, false }), "fixture");

        var order = RecipeOrder.For(Shipped.Catalog, opening, DefaultVessel.ExtractionBot);

        Assert.That(order, Is.Not.Null);
        Assert.That(order!.Recipe.Id, Is.EqualTo(DefaultVessel.AssembleExtractionBot));
        Assert.That(order.Recipe.Inputs, Is.EqualTo(new[]
        {
            new ItemAmount(DefaultVessel.BasicMetals, 300_000),
        }));
        Assert.That(order.Request.Goal, Is.EqualTo(new ItemAmount(DefaultVessel.ExtractionBot, 1_000)));
        Assert.That(order.Request.Destination, Is.EqualTo(DefaultVessel.Hangar), "the first pad's hangar, where a launch finds it");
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

        var order = RecipeOrder.For(builder.Catalog(), builder.Engine().Snapshot, gadget);

        Assert.That(order, Is.Not.Null);
        Assert.That(order!.Request.Destination, Is.Null, "no destination is the main hold");
    }

    [Test]
    public void For_TheEvidenceBot_Costs65KgOfBasicMetals_And35KgOfTechnicalMaterials()
    {
        var order = RecipeOrder.For(Shipped.Catalog, Shipped.Engine().Snapshot, DefaultVessel.EvidenceBot);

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
        Assert.That(RecipeOrder.For(Shipped.Catalog, Shipped.Engine().Snapshot, DefaultVessel.MatterMix), Is.Null);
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

        Assert.That(RecipeOrder.For(builder.Catalog(), builder.Engine().Snapshot, gadget), Is.Null, "one cost shown and another spent");
    }

    [Test]
    public void UnderWay_CountsAnOrderForTheBot_UntilItCompletes()
    {
        var engine = Shipped.Engine();
        var bot = DefaultVessel.ExtractionBot;

        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, bot), Is.False, "before any order");
        var plan = engine.PlanOrder(RecipeOrder.For(Shipped.Catalog, engine.Snapshot, bot)!.Request);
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
        // A robot frame is three factory jobs: its components, its modules and itself. What the reactor
        // makes for them is no step of the order's.
        var engine = Shipped.Engine();
        var bot = new ItemId("robot_frame");

        Assert.That(RecipeOrder.Progress(engine.Snapshot, bot), Is.Null, "before any order");

        engine.Execute(new PlaceOrder(engine.PlanOrder(RecipeOrder.For(Shipped.Catalog, engine.Snapshot, bot)!.Request)));
        var progress = RecipeOrder.Progress(engine.Snapshot, bot);

        Assert.That(progress, Is.Not.Null);
        var first = progress!.Value;
        Assert.That(first.Done, Is.EqualTo(0));
        Assert.That(first.Total, Is.GreaterThan(1), "an order is several jobs: the components, the modules, then the frame");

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
        Assert.That(RecipeOrder.Progress(engine.Snapshot, bot), Is.Null, "once the order ends");
    }

    [Test]
    public void UnderWay_IsFalse_ForAnOrderDeliveringTheBotAnywhereButTheHoldOrAHangar()
    {
        // A factory's buffer is the one other place a bot may be put down. An order carrying one
        // there is not ASSEMBLE's, and counting it would read ASSEMBLING over nothing assembled.
        var bot = DefaultVessel.ExtractionBot;
        var engine = Shipped.Engine();
        var placed = engine.Execute(new PlaceOrder(engine.PlanOrder(RecipeOrder.For(Shipped.Catalog, engine.Snapshot, bot)!.Request)));
        Assert.That(placed, Is.InstanceOf<CommandAccepted>());
        var snapshot = engine.Snapshot;
        var elsewhere = snapshot with
        {
            Orders = snapshot.Orders.Select(o => o with { Destination = DefaultVessel.FactoryABuffer }).ToList(),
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

        var plan = engine.PlanOrder(RecipeOrder.For(Shipped.Catalog, engine.Snapshot, bot)!.Request);
        var result = engine.Execute(new PlaceOrder(plan));

        Assert.That(plan.Refusal, Is.EqualTo(OrderPlanner.NoHangarPlace));
        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(engine.Snapshot.Orders, Is.Empty, "no order is placed");
        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, bot), Is.False);

        engine.Advance(500);
        Assert.That(
            engine.Snapshot.Transports.Single(t => t.Id == DefaultVessel.FactoryAHangar).Status,
            Is.Not.EqualTo(ExecutorStatus.AllQueuedTasksBlocked));
    }

    /// <summary>
    /// A second bot can be ordered while the first is being made, so the reading says how many are ordered,
    /// and its step is that of the order made first, which is the one ranked highest and not the oldest.
    /// </summary>
    [Test]
    public void Progress_WithTwoOnOrder_CountsBoth_AndReadsTheOneRankedFirst()
    {
        var engine = Shipped.Engine();
        var frame = DefaultVessel.RobotFrame;
        OrderId Order() => ((CommandAccepted)engine.Execute(new PlaceOrder(
            engine.PlanOrder(RecipeOrder.For(Shipped.Catalog, engine.Snapshot, frame)!.Request)))).Order!.Value;
        var first = Order();
        for (var i = 0; i < 3_000 && RecipeOrder.Progress(engine.Snapshot, frame)!.Value.Done == 0; i++)
        {
            engine.Advance(1);
        }

        var second = Order();
        Assert.That(RecipeOrder.Progress(engine.Snapshot, frame), Is.EqualTo(new AssemblyProgress(1, 3, 2)), "fixture: the first is a step in");

        Assert.That(engine.Execute(new RankOrder(second, 0)), Is.InstanceOf<CommandAccepted>());

        var progress = RecipeOrder.Progress(engine.Snapshot, frame)!.Value;
        Assert.That((progress.Done, progress.Orders), Is.EqualTo((0, 2)), "the order now ranked first has made nothing");
        Assert.That(engine.Snapshot.Orders.Single(o => o.Id == first).Place, Is.EqualTo(1));
    }

    [TestCase(0, 2, 1, "ASSEMBLING · STEP 1 OF 2")]
    [TestCase(2, 2, 1, "ASSEMBLING · STEP 2 OF 2")]
    [TestCase(0, 2, 2, "2 ORDERED · STEP 1 OF 2")]
    [TestCase(0, 0, 1, "ASSEMBLING")]
    public void AssemblyProgress_SaysTheStep_AndHowManyAreOrdered(int done, int total, int orders, string words) =>
        Assert.That(new AssemblyProgress(done, total, orders).Words, Is.EqualTo(words));
}
