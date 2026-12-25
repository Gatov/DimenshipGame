using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// The order for a new bot and how one stands (bot equipment spec, Decision 8), on the shipped vessel. It delivers to the
/// hangar (launch holoscreen spec Decision 2), the one place a launch crews from.
/// </summary>
public class BotOrderTests
{
    private static readonly PurposeId Mining = new("mining");
    private static readonly PurposeId Evidence = new("evidence");

    [Test]
    public void New_IsOneOfTheFrame_ForTheHangar_BeforeAnyPadIsBuilt()
    {
        var opening = Shipped.Engine().Snapshot;
        Assert.That(opening.Executors.Where(e => e.Type == FacilityType.MissionDock).Select(e => e.Built), Is.EqualTo(new[] { false, false }), "fixture");
        var design = Design("evidence", DefaultVessel.Hauler);

        Assert.That(BotOrder.New(opening, design),
            Is.EqualTo(new OrderRequest(new ItemAmount(DefaultVessel.Hauler, 1_000), DefaultVessel.Hangar, Design: design)));
    }

    /// <summary>A miner on a Surveyor is a miner under way, and a camera on a Hauler is none.</summary>
    [Test]
    public void UnderWay_AsksWhatTheBotIsFor_AndNeverItsFrame()
    {
        var engine = WithHold(new ItemAmount(DefaultVessel.BasicMetals, 1_000_000), new ItemAmount(DefaultVessel.TechnicalMaterials, 100_000));
        Assert.That(UnderWay(Mining), Is.False, "before any order");

        var camera = Order(engine, Design("evidence", DefaultVessel.Hauler));
        Assert.That((UnderWay(Mining), UnderWay(Evidence)), Is.EqualTo((false, true)));

        var miner = Order(engine, Design("mining", DefaultVessel.Surveyor));
        Assert.That(engine.Execute(new CancelOrder(camera.Id)), Is.InstanceOf<CommandAccepted>());
        Assert.That((UnderWay(Mining), UnderWay(Evidence)), Is.EqualTo((true, false)));

        RunUntilComplete(engine, miner.Id, 5_000);
        Assert.That(UnderWay(Mining), Is.False, "once the order completes");

        bool UnderWay(PurposeId purpose) => BotOrder.UnderWay(engine.Snapshot, engine.Catalog, purpose);
    }

    [Test]
    public void Progress_IsOfTheOneOrderAsked_AndNullOnceItIsFinished()
    {
        var engine = Shipped.Engine();
        var first = Order(engine, Design("mining", DefaultVessel.Hauler));
        var second = Order(engine, Design("mining", DefaultVessel.Hauler));
        engine.Advance(1);

        Assert.That(BotOrder.Progress(engine.Snapshot, first.Id), Is.EqualTo(new AssemblyProgress(true, 1)));
        Assert.That(BotOrder.Progress(engine.Snapshot, second.Id), Is.EqualTo(new AssemblyProgress(false, 1)), "one of the same frame, and another order");

        RunUntilComplete(engine, first.Id, 5_000);
        Assert.That(BotOrder.Progress(engine.Snapshot, first.Id), Is.Null);
        Assert.That(BotOrder.Progress(engine.Snapshot, new OrderId(99)), Is.Null);
    }

    [Test]
    public void Progress_OfAnOrderForGoods_IsNull()
    {
        var engine = Shipped.Engine();
        var order = Order(engine, new ItemId("component"), 16_000);

        Assert.That(BotOrder.Progress(engine.Snapshot, order.Id), Is.Null);
    }
}
