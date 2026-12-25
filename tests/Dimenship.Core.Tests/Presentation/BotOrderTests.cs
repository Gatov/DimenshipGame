using Dimenship.Core.Programs;
using Dimenship.Core.Tests.Simulation;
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

    /// <summary>The bot a refit is for, while it is ordered and once it is done; a new bot's order has the same goal and names none.</summary>
    [Test]
    public void Refitted_IsTheBotOfARefit_FinishedOrNot_AndNobodyForANewBot()
    {
        var engine = WithHold(new ItemAmount(DefaultVessel.BasicMetals, 1_000_000), new ItemAmount(DefaultVessel.TechnicalMaterials, 100_000));
        var bot = Roster.Put(engine.State, engine.Catalog, DefaultVessel.Hangar, Shipped.BasicSet("mining", DefaultVessel.Hauler));
        engine.Advance(1);
        var to = bot.Build.With("thruster", new FittingId("compact_thruster"));
        var result = (CommandAccepted)engine.Execute(new PlaceOrder(engine.PlanOrder(BotOrder.Refit(engine.Snapshot, bot.Id, to))));
        var made = Order(engine, Design("mining", DefaultVessel.Hauler));

        Assert.That(BotOrder.Refitted(engine.Snapshot, result.Order!.Value)?.Id, Is.EqualTo(bot.Id));
        Assert.That(BotOrder.Refitted(engine.Snapshot, made.Id), Is.Null);
        Assert.That(BotOrder.Refitted(engine.Snapshot, new OrderId(99)), Is.Null);
        Assert.That(BotOrder.RefitTitle(engine.Snapshot, result.Order!.Value), Is.EqualTo($"{bot.Name} · REFIT"));
        Assert.That(BotOrder.RefitTitle(engine.Snapshot, made.Id), Is.Null, "a new bot's order is named by its goal, as goods are");

        RunUntilComplete(engine, result.Order!.Value, 5_000);
        Assert.That(BotOrder.Refitted(engine.Snapshot, result.Order!.Value)?.Id, Is.EqualTo(bot.Id), "its news is told once it is done");
    }

    /// <summary>Held against the bot itself: what the reading says beforehand is what the kernel enrols it with.</summary>
    [Test]
    public void StartsOn_IsTheProgramTheBotIsEnrolledWith()
    {
        var engine = Shipped.Engine();
        var written = ((CommandAccepted)engine.Execute(new AddProgram(ProgramFor.OfPurpose(Mining), "Mine", FieldVessel.SpreadOut))).Program!.Value;
        var gone = ((CommandAccepted)engine.Execute(new AddProgram(ProgramFor.OfPurpose(Mining), "Gone", FieldVessel.SpreadOut))).Program!.Value;
        Assert.That(engine.Execute(new DeleteProgram(gone)), Is.InstanceOf<CommandAccepted>());

        Assert.That(Starts(Design("mining", DefaultVessel.Hauler, written)), Is.EqualTo(written));
        Assert.That(Starts(Design("mining", DefaultVessel.Hauler, gone)), Is.EqualTo(engine.Snapshot.NewBotPrograms[Mining]));
        Assert.That(Starts(Design("evidence", DefaultVessel.Hauler, written)), Is.Null, "it is for another tool");
        Assert.That(Starts(new BotDesign(BotBuilds.Empty(engine.Catalog, DefaultVessel.Hauler), written)), Is.Null, "no tool at all");

        ProgramId? Starts(BotDesign design)
        {
            var said = BotOrder.StartsOn(engine.Snapshot, engine.Catalog, design);
            Assert.That(engine.State.Enrol(engine.Catalog, design, DefaultVessel.Hangar).Program, Is.EqualTo(said));
            return said;
        }
    }
}
