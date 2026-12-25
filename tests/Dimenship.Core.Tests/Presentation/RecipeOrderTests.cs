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
/// The order for an item one recipe makes, and how the orders for an item stand, on the shipped vessel. The orders read are
/// for bots (<see cref="BotOrder"/>), whose room, hangar and end are what the readings are about. An order is run through
/// <c>Execute</c> as well as inspected, because an order the kernel refuses is no order.
/// </summary>
public class RecipeOrderTests
{
    private static OrderRequest Miner(SimulationEngine engine) =>
        BotOrder.New(engine.Snapshot, new BotDesign(Shipped.BasicSet(DefaultVessel.Hauler), null));

    [Test]
    public void AnOrder_IsOneRun_DeliveredToTheMainHold()
    {
        var gadget = new ItemId("gadget");
        var ore = new ItemId("ore");
        var builder = new WorldBuilder()
            .Item(gadget)
            .Item(ore)
            .Schematic(new SchematicId("make_gadget"), new ItemAmount(gadget, 1_000),
                FacilityType.Factory, inputs: new ItemAmount(ore, 1_000));

        var order = RecipeOrder.For(builder.Catalog(), gadget);

        Assert.That(order, Is.Not.Null);
        Assert.That(order!.Request, Is.EqualTo(new OrderRequest(new ItemAmount(gadget, 1_000))), "no destination is the main hold");
    }

    [Test]
    public void For_AnItemNoRecipeMakes_IsNull()
    {
        Assert.That(RecipeOrder.For(Shipped.Catalog, DefaultVessel.MatterMix), Is.Null);
        Assert.That(RecipeOrder.For(Shipped.Catalog, DefaultVessel.Hauler), Is.Null, "a bot is built from a design");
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

        Assert.That(RecipeOrder.For(builder.Catalog(), gadget), Is.Null, "one cost shown and another spent");
    }

    [Test]
    public void UnderWay_CountsAnOrderForTheBot_UntilItCompletes()
    {
        var engine = Shipped.Engine();
        var bot = DefaultVessel.Hauler;

        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, bot), Is.False, "before any order");
        var plan = engine.PlanOrder(Miner(engine));
        Assert.That(engine.Execute(new PlaceOrder(plan)), Is.InstanceOf<CommandAccepted>());

        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, bot), Is.True, "on the snapshot the order returns");
        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, DefaultVessel.Surveyor), Is.False, "another item's order");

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
        var bot = DefaultVessel.Hauler;
        Assert.That(RecipeOrder.Progress(engine.Snapshot, bot), Is.Null, "before any order");

        engine.Execute(new PlaceOrder(engine.PlanOrder(Miner(engine))));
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
        engine.Execute(new PlaceOrder(engine.PlanOrder(RecipeOrder.For(Shipped.Catalog, frame)!.Request)));

        engine.Advance(200);

        Assert.That(RecipeOrder.Progress(engine.Snapshot, frame), Is.EqualTo(new AssemblyProgress(false, 1)));
    }

    [Test]
    public void UnderWay_IsFalse_ForAnOrderDeliveringTheBotAnywhereButTheHoldOrAHangar()
    {
        // A factory's buffer is the one other place a bot may be put down. An order carrying one
        // there is not ASSEMBLE's, and counting it would read ASSEMBLING over nothing assembled.
        var bot = DefaultVessel.Hauler;
        var engine = Shipped.Engine();
        var placed = engine.Execute(new PlaceOrder(engine.PlanOrder(Miner(engine))));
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
        var bot = DefaultVessel.Hauler;
        Roster.Put(engine.State, Shipped.Catalog, DefaultVessel.Hangar, bot, 6);

        var plan = engine.PlanOrder(Miner(engine));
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
        var bot = DefaultVessel.Hauler;
        OrderId Order() => ((CommandAccepted)engine.Execute(new PlaceOrder(
            engine.PlanOrder(Miner(engine))))).Order!.Value;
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
