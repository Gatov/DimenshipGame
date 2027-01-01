using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Simulation.ShippedFight;

namespace Dimenship.ShellModel.Tests;

/// <summary>What a fight is said to have brought and cost, against the hold it unloaded into and the order that mends its bots.</summary>
public class FightBillTests
{
    /// <summary>The engine with the trip these bots flew, all of them, home from it.</summary>
    private static (SimulationEngine Engine, MissionState Trip) Flown(SimulationEngine engine, StratumId site)
    {
        Send(engine, site, engine.Snapshot.Bots.Select(b => b.Id).ToArray());
        Missions.AdvanceUntilAllHome(engine);
        return (engine, engine.Snapshot.Missions.Single());
    }

    private static long Metals(IEnumerable<ItemAmount> amounts) => amounts.Where(a => a.Item == BasicMetals).Sum(a => a.Quantity);

    /// <summary>The bill, the pad's hold and the order REPAIR places are three sums of one fight, and the player sees all three.</summary>
    [Test]
    public void TheBill_AgreesWithThePadsHold_AndWithWhatRepairPlans()
    {
        var (engine, trip) = Flown(WithABadDayAhead(Fighter, Fighter), Skirmish);
        var bill = FightBill.Of(trip, Catalog)!;

        var hold = engine.Snapshot.Storage(trip.Destination)!.Items;
        Assert.That(trip.Run!.Landed, Is.Positive, "fixture: nothing landed");
        Assert.That(bill.Landed, Is.EqualTo(new[] { new ItemAmount(trip.Run.Item, trip.Run.Landed) }));
        Assert.That(hold.Single(i => i.Id == trip.Run.Item).Amount, Is.EqualTo(trip.Run.Landed));

        var planned = trip.Bots.Select(bot => Roster.Repair(engine.Snapshot, bot)).OfType<OrderRequest>()
            .SelectMany(request => engine.PlanOrder(request).Takes).GroupBy(t => t.Item).ToDictionary(g => g.Key, g => g.Sum(t => t.Asked));
        Assert.That(planned, Is.Not.Empty, "fixture: nothing broke");
        Assert.That(bill.Repair.ToDictionary(a => a.Item, a => a.Quantity), Is.EquivalentTo(planned));
        Assert.That(bill.BotsLost, Is.Zero);
    }

    /// <summary>REPAIR mends all that is broken, and the trip that broke a part is the one that has it on its bill.</summary>
    [Test]
    public void WhatABotLeftWithBroken_IsNotOnTheBill()
    {
        var (engine, trip) = Flown(WithABadDayAhead(Fighter, Fighter.WithBroken("defense")), Skirmish);
        Assert.That(trip.Run!.Outcomes[1].Broken, Is.Not.Empty, "fixture: nothing more broke");

        var repair = engine.PlanOrder(Roster.Repair(engine.Snapshot, trip.Bots[1])!).Takes.Where(t => t.Item == BasicMetals).Sum(t => t.Asked);
        Assert.That(Metals(FightBill.Of(trip, Catalog, bot => bot == 1)!.Repair), Is.EqualTo(repair - Metals(Catalog.Fitting(Plate)!.Cost)));
    }

    /// <summary>The run is today's, so of a trip that flew otherwise it would price a repair of bots that are gone and land what no hold got.</summary>
    [Test]
    public void AReportOfAFightThatFliesOtherwiseToday_HasNoBill()
    {
        var (engine, trip) = Flown(WithABadDayAhead(Fighter, Fighter), Skirmish);
        var bill = FightBill.Of(trip, Catalog)!.Lines(Catalog);
        Assert.That(MissionMonitorModel.ReportOf(trip, engine.Snapshot, Catalog).TakeLast(bill.Count), Is.EqualTo(bill), "fixture: as it flew, it has one");

        var lostThen = trip with { Phase = MissionPhase.Lost };
        Assert.That(MissionMonitorModel.ReportOf(lostThen, engine.Snapshot, Catalog), Has.None.StartsWith("LANDED").And.None.StartsWith("REPAIRING"));
    }

    [Test]
    public void ALostCrew_LandedNothing_AndIsCountedAsGone()
    {
        var (_, trip) = Flown(Engine(Fighter, Fighter), Nest);
        Assert.That(FightBill.Of(trip, Catalog)!.Lines(Catalog), Is.EqualTo(new[] { "LANDED NOTHING", "LOST 2 BOTS" }));
    }

    [Test]
    public void ABotThatNeverLeft_IsNotCountedAsLost()
    {
        var (_, trip) = Flown(Engine(Fighter, Fighter.WithBroken("thruster")), Nest);
        Assert.That(FightBill.Of(trip, Catalog)!.Lines(Catalog), Is.EqualTo(new[] { "LANDED NOTHING", "LOST 1 BOT" }));
    }

    [Test]
    public void AMiningTrip_HasNoBill()
    {
        var (_, trip) = Flown(Engine(Miner), ShallowRift);
        Assert.That(trip.Run, Is.Not.Null, "fixture");
        Assert.That(FightBill.Of(trip, Catalog), Is.Null);
    }

    /// <summary>Until the cargo is in the hold a bill would say what the hold does not.</summary>
    [Test]
    public void AFightNotYetUnloaded_HasNoBill()
    {
        var engine = WithABadDayAhead(Fighter, Fighter);
        Send(engine, Skirmish, engine.Snapshot.Bots.Select(b => b.Id).ToArray());
        while (engine.Snapshot.Missions.Single() is var trip && trip.Phase != MissionPhase.Delivered)
        {
            Assert.That(FightBill.Of(trip, Catalog), Is.Null, $"{trip.Phase}");
            engine.Advance(1);
        }

        Assert.That(FightBill.Of(engine.Snapshot.Missions.Single(), Catalog), Is.Not.Null);
    }

    [Test]
    public void TheLines_NameEachItem_ByItsUnit_AndSayWhenThereIsNothing()
    {
        IReadOnlyList<string> Lines(ItemAmount[] landed, ItemAmount[] repair, int lost) => new FightBill(landed, repair, lost).Lines(Catalog);
        var none = Array.Empty<ItemAmount>();
        var scrap = new ItemAmount(Catalog.Scrap!.Value, 2_150_000);
        var metals = new ItemAmount(BasicMetals, 90_000);
        var parts = new ItemAmount(new ItemId("component"), 2_000);

        Assert.That(Lines(new[] { scrap }, new[] { metals }, 0), Is.EqualTo(new[] { "LANDED 2,150 KG OF SCRAP", "REPAIRING WHAT BROKE TAKES 90 KG OF BASIC METALS" }));
        Assert.That(Lines(none, none, 0), Is.EqualTo(new[] { "LANDED NOTHING", "NOTHING TO REPAIR" }));
        Assert.That(Lines(none, new[] { metals, parts }, 1), Is.EqualTo(
            new[] { "LANDED NOTHING", "LOST 1 BOT", "REPAIRING WHAT BROKE TAKES 90 KG OF BASIC METALS AND ×2 COMPONENT" }));
    }

    /// <summary>
    /// How a fight came out is the first thing its report says, on the pad's feed and on the replay. Nothing in this file's other tests would fail if the
    /// percent counted what was fired at a drone already down, which reads as all of it while one still flies.
    /// </summary>
    [Test]
    public void AReport_OpensWithHowTheFightCameOut_AndHowMuchOfTheSwarmWasTakenOff()
    {
        var (won, wonTrip) = Flown(WithABadDayAhead(Fighter, Fighter), Skirmish);
        Assert.That(FightTotals.Of(new[] { wonTrip.Run! }).Won, Is.EqualTo(1), "fixture");
        Assert.That(FightBill.DamagePercent(wonTrip.Run!), Is.EqualTo(100));

        var (lost, lostTrip) = Flown(Engine(Fighter, Fighter), Nest);
        Assert.That(lostTrip.Run!.Lost, Is.True, "fixture");
        var percent = FightBill.DamagePercent(lostTrip.Run!);
        Assert.That(percent, Is.InRange(0, 99), "a drone is still flying");

        foreach (var (engine, trip, verdict) in new[] { (won, wonTrip, "WON"), (lost, lostTrip, $"CREW LOST · {percent} % DAMAGE DEALT") })
        {
            var report = MissionMonitorModel.ReportOf(trip, engine.Snapshot, Catalog);
            Assert.That(report[0], Is.EqualTo(verdict));

            var drawn = MissionMonitorModel.LiveLinesOf(trip, engine.Snapshot, Catalog);
            Assert.That(drawn.Select(l => l.Text), Is.EqualTo(report));
            Assert.That(drawn.Select(l => l.Outcome is not null), Is.EqualTo(report.Select((_, i) => i == 0)), "the verdict alone is marked as one");

            var lanes = MissionMonitorModel.LanesOf(trip, Catalog.Stratum(trip.Site)!, engine.Snapshot, Catalog)!;
            Assert.That(lanes.Report[0], Is.EqualTo(drawn[0]), "the replay opens with the same line");
            Assert.That(lanes.All.SelectMany(l => l.Marks).All(m => lanes.Report[m.Line].Text == m.Text), Is.True, "and its marks still name their own lines");
        }
    }

    [Test]
    public void TwoBills_AddUp_WithEachItemOnce()
    {
        var metals = new ItemAmount(BasicMetals, 90_000);
        var scrap = new ItemAmount(Catalog.Scrap!.Value, 1_000);
        var sum = new FightBill(new[] { scrap }, new[] { metals }, 1).And(new FightBill(new[] { scrap }, new[] { scrap, metals }, 2));

        Assert.That(sum.Landed, Is.EqualTo(new[] { scrap with { Quantity = 2_000 } }));
        Assert.That(sum.Repair, Is.EqualTo(new[] { metals with { Quantity = 180_000 }, scrap }));
        Assert.That(sum.BotsLost, Is.EqualTo(3));
    }
}
