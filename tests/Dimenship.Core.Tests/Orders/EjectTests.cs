using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// Ejecting (room programs spec, Decision 5): the way out of a full storage that always works. The
/// player picks any item in the main storage and an amount, and it is gone for good, from the main
/// storage's free stock and from nowhere else. Any item, since the owner's decision of 2026-12-17: a
/// storage full of made goods, with the raw materials gone, otherwise left the player no way out
/// (random play's finding 7).
/// </summary>
public class EjectTests
{
    private const long Kit = 250_000;

    [Test]
    public void Ejecting_RemovesExactlyThatMuch_ForGood()
    {
        var engine = Shipped.StockedEngine();
        var before = MaterialLedger.Weigh(engine);

        var result = engine.Execute(new EjectStock(MatterMix, 1_000_000));

        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        Assert.That(MaterialLedger.Change(before, MaterialLedger.Weigh(engine)),
            Is.EquivalentTo(new Dictionary<ItemId, long> { [MatterMix] = -1_000_000 }));
        Assert.That(engine.Snapshot.Storages.Single(s => s.Id == ResourceStorage).Items.Single(s => s.Id == MatterMix).Amount,
            Is.EqualTo(InHold(engine, MatterMix)), "the snapshot shows it gone at once");

        // Nothing brings it back: the vessel's material only changes by what is made from here on.
        new MaterialLedger(engine).Advance(100);
    }

    [TestCase("matter_reactor_construction_unit")]
    [TestCase("module")]
    [TestCase("scrap")]
    public void AnyItemInStorage_IsEjected(string item)
    {
        var id = new ItemId(item);
        var engine = WithHold(new ItemAmount(id, 3_000), new ItemAmount(MatterMix, 100_000));
        var before = MaterialLedger.Weigh(engine);

        var result = engine.Execute(new EjectStock(id, 1_000));

        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        Assert.That(MaterialLedger.Change(before, MaterialLedger.Weigh(engine)),
            Is.EquivalentTo(new Dictionary<ItemId, long> { [id] = -1_000 }));
        Assert.That(InHold(engine, id), Is.EqualTo(2_000));
    }

    /// <summary>
    /// Random play's finding 7, by hand: a storage full of construction units, with no raw material left to
    /// throw out, stops the extractor (its line home waits for room), so an order for hydrogen never
    /// completes. Ejecting a few of the units gets it moving again.
    /// </summary>
    [Test]
    public void AStorageFullOfMadeGoods_GetsMovingAgain_WhenSomeAreEjected()
    {
        var engine = WithHold(new ItemAmount(MatterReactorConstructionUnit, 60_000));
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(Hydrogen, 40_000)));
        Assert.That(engine.Execute(new PlaceOrder(plan)), Is.TypeOf<CommandAccepted>());
        var order = engine.State.Orders.All[^1];
        var ledger = new MaterialLedger(engine);
        ledger.Advance(600);
        Assert.That(order.IsFinished, Is.False, "fixture: nothing reaches a full storage");
        Assert.That(InHold(engine, Hydrogen), Is.Zero, "fixture: nothing reaches a full storage");

        var result = engine.Execute(new EjectStock(MatterReactorConstructionUnit, 5_000));
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        ledger.Rebase();

        ledger.AdvanceUntil(() => order.IsFinished, 1_000, "the hydrogen order completes");
        Assert.That(order.State, Is.EqualTo(OrderState.Complete));
    }

    [Test]
    public void EjectingMoreThanIsFree_IsRefused()
    {
        // One kit and 100 kg more. Reactor Alpha calls the kit: the line has loaded 33 kg of it, and
        // the rest is still in storage, set aside for the room, so only the 100 kg are free.
        var engine = WithHold(new ItemAmount(MatterMix, Kit + 100_000));
        Order(engine, BasicMetals, 50_000, SeparateBasic, ReactorA);
        engine.Advance(1);
        Assert.That(InHold(engine, MatterMix), Is.GreaterThan(100_000), "fixture: part of the kit is still in storage");
        var saved = WorldSave.Write(engine.Catalog, engine.State);

        foreach (var quantity in new[] { 100_001L, 0L, -1L })
        {
            Assert.That(engine.Execute(new EjectStock(MatterMix, quantity)), Is.TypeOf<CommandRefused>(), $"{quantity}");
        }

        Assert.That(engine.Execute(new EjectStock(new ItemId("unobtainium"), 1)), Is.TypeOf<CommandRefused>());
        Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(saved));

        Assert.That(engine.Execute(new EjectStock(MatterMix, 100_000)), Is.TypeOf<CommandAccepted>());
        Assert.That(InHold(engine, MatterMix), Is.EqualTo(Kit - 33_000), "the kit the room called is untouched");
    }
}
