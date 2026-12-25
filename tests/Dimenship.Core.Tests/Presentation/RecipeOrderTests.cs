using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Simulation;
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
    public void Progress_SaysWhetherTheOrdersRoomHasBegun_AndIsNullBeforeAndAfter()
    {
        // The opening's metal pays for a miner, so its factory calls for it at once.
        var engine = Shipped.Engine();
        var bot = DefaultVessel.ExtractionBot;
        Assert.That(RecipeOrder.Progress(engine.Snapshot, bot), Is.Null, "before any order");

        engine.Execute(new PlaceOrder(engine.PlanOrder(RecipeOrder.For(Shipped.Catalog, engine.Snapshot, bot)!.Request)));
        Assert.That(RecipeOrder.Progress(engine.Snapshot, bot), Is.EqualTo(new AssemblyProgress(false, 1)), "no room has called for it yet");

        engine.Advance(1);
        for (var i = 0; i < 3_000 && RecipeOrder.UnderWay(engine.Snapshot, bot); i++)
        {
            Assert.That(RecipeOrder.Progress(engine.Snapshot, bot), Is.EqualTo(new AssemblyProgress(true, 1)),
                "its load, its run and its way to the hangar are all assembling");
            engine.Advance(1);
        }

        Assert.That(RecipeOrder.Progress(engine.Snapshot, bot), Is.Null, "once the order ends");
    }

    /// <summary>An order whose parts nobody makes stands still, and must not say otherwise.</summary>
    [Test]
    public void Progress_OfAnOrderWhosePartsNobodyMakes_IsNotBegun()
    {
        var engine = Shipped.Engine();
        var frame = DefaultVessel.RobotFrame;
        engine.Execute(new PlaceOrder(engine.PlanOrder(RecipeOrder.For(Shipped.Catalog, engine.Snapshot, frame)!.Request)));

        engine.Advance(200);

        Assert.That(RecipeOrder.Progress(engine.Snapshot, frame), Is.EqualTo(new AssemblyProgress(false, 1)));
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
        Roster.Put(engine.State, Shipped.Catalog, DefaultVessel.Hangar, bot, 6);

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
    /// and it is of the order made first, which is the one ranked highest and not the oldest.
    /// </summary>
    [Test]
    public void Progress_WithTwoOnOrder_CountsBoth_AndReadsTheOneRankedFirst()
    {
        var engine = Shipped.Engine();
        var bot = DefaultVessel.ExtractionBot;
        OrderId Order() => ((CommandAccepted)engine.Execute(new PlaceOrder(
            engine.PlanOrder(RecipeOrder.For(Shipped.Catalog, engine.Snapshot, bot)!.Request)))).Order!.Value;
        Order();
        engine.Advance(1);
        var second = Order();
        Assert.That(RecipeOrder.Progress(engine.Snapshot, bot), Is.EqualTo(new AssemblyProgress(true, 2)), "fixture: the first is begun");

        Assert.That(engine.Execute(new RankOrder(second, 0)), Is.InstanceOf<CommandAccepted>());

        Assert.That(RecipeOrder.Progress(engine.Snapshot, bot), Is.EqualTo(new AssemblyProgress(false, 2)), "the order now ranked first has not");
    }

    [TestCase(false, 1, "ORDERED · WAITING")]
    [TestCase(true, 1, "ASSEMBLING")]
    [TestCase(false, 2, "2 ORDERED · WAITING")]
    [TestCase(true, 2, "2 ORDERED · ASSEMBLING")]
    public void AssemblyProgress_SaysWhetherItHasBegun_AndHowManyAreOrdered(bool begun, int orders, string words) =>
        Assert.That(new AssemblyProgress(begun, orders).Words, Is.EqualTo(words));
}
