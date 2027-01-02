using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Orders;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>Who a launch could take from a hangar, as the launch screen and the replay tool read it.</summary>
public class HangarBotsTests
{
    [Test]
    public void TheFreeBotsOfAKind_AreTheOnesHome_InRosterOrder()
    {
        var engine = Crewed();
        Launches.Send(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift);

        Assert.That(Free(engine), Is.EqualTo(new[] { new BotId(3), new BotId(4) }), "the first miner is away, and the Evidence Bot is no miner");
    }

    /// <summary>
    /// A launch takes free stock only, and stock does not say which bot a delivery took: the last ones of the roster are
    /// left out, so a view never offers more bots than the kernel would send.
    /// </summary>
    [Test]
    public void ABotSetAside_IsLeftOut()
    {
        var engine = Crewed();
        engine.State.Tasks.Add(new TaskInstance
        {
            Id = engine.State.Tasks.Mint(),
            Script = new TaskScript(new Transfer(DefaultVessel.Hauler, 1_000, DefaultVessel.Hangar, DefaultVessel.DockAHold)),
            ExecutorId = new ExecutorId("anywhere"),
            Purpose = HaulPurpose.Delivery,
        });
        engine.Advance(1);

        Assert.That(Free(engine), Is.EqualTo(new[] { new BotId(1), new BotId(3) }));
    }

    [Test]
    public void WhoIsIn_IsEveryKind_AndNullForAStorageNoPadLaunchesFrom()
    {
        var engine = Crewed();
        Launches.Send(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift);

        Assert.That(HangarBots.In(engine.Snapshot, DefaultVessel.Hangar)!.Select(b => b.Id), Is.EqualTo(new[] { new BotId(2), new BotId(3), new BotId(4) }));
        Assert.That(HangarBots.In(engine.Snapshot, DefaultVessel.DockAHold), Is.Null);
    }

    private static IEnumerable<BotId> Free(SimulationEngine engine) =>
        HangarBots.Free(engine.Snapshot, DefaultVessel.Hangar, new PurposeId("mining")).Select(b => b.Id);

    /// <summary>Launch Pad 1 built, and a miner, an Evidence Bot and two miners in the hangar.</summary>
    private static SimulationEngine Crewed()
    {
        var state = Shipped.State();
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Built = true;
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.Hauler, 1);
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.Surveyor, 1);
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.Hauler, 2);
        return new SimulationEngine(Shipped.Catalog, state);
    }

    /// <summary>A hangar's card shows who is out in its own place, so it lists everybody the hangar keeps a place for.</summary>
    [Test]
    public void WhoKeepsAPlace_IsEveryBotOfTheHangar_HomeAwayOrAtAFactory_InRosterOrder()
    {
        var engine = Crewed();
        Launches.Send(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift);
        var snapshot = engine.Snapshot;
        var atFactory = snapshot.Bots.Select(b => b.Id == new BotId(2) ? b with { Hangar = null, Factory = DefaultVessel.FactoryA } : b).ToList();
        snapshot = snapshot with { Bots = atFactory };

        var kept = HangarBots.Kept(snapshot, DefaultVessel.Hangar)!;

        Assert.That(kept.Select(b => b.Id), Is.EqualTo(new[] { new BotId(1), new BotId(2), new BotId(3), new BotId(4) }));
        Assert.That(kept.Where(b => b.Hangar == DefaultVessel.Hangar).Select(b => b.Id), Is.EqualTo(new[] { new BotId(3), new BotId(4) }), "one is away and one at the factory");
        Assert.That(kept, Has.Count.EqualTo(HangarBots.Count(snapshot, Shipped.Catalog).Bots), "the card and the count are one rule");
        Assert.That(HangarBots.Kept(snapshot, DefaultVessel.DockAHold), Is.Null, "a pad's hold is no hangar");
    }

    /// <summary>One away or at a factory keeps the place it will come back to, as the kernel counts when it refuses a bot.</summary>
    [Test]
    public void TheCount_IsEveryBotThatKeepsAPlace_WhereverItIs()
    {
        var engine = Crewed();
        Assert.That(HangarBots.Count(engine.Snapshot, Shipped.Catalog), Is.EqualTo((4, 6L)));

        Launches.Send(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift);
        var snapshot = engine.Snapshot;
        Assert.That(HangarBots.Count(snapshot, Shipped.Catalog), Is.EqualTo((4, 6L)), "one is away");

        var atFactory = snapshot.Bots.Select(b => b.Id == new BotId(2) ? b with { Hangar = null, Factory = DefaultVessel.FactoryA } : b).ToList();
        Assert.That(HangarBots.Count(snapshot with { Bots = atFactory }, Shipped.Catalog), Is.EqualTo((4, 6L)), "and one is being refitted");
    }

    /// <summary>
    /// The shell's count and the planner's are two pieces of code over one rule. Drifted apart, the foot of the roster would
    /// read 5 OF 6 over a button that says HANGAR FULL. With no new bot on order the two add up to the hangar's places.
    /// </summary>
    [Test]
    public void TheCount_LeavesThePlacesThePlannerHas_WithABotOnATripAndOneAtAFactory()
    {
        var engine = Crewed();
        engine.Advance(1);
        AssertTheyAgree();

        Launches.Send(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift);
        var refitted = new BotId(3);
        var to = engine.Snapshot.Bots.Single(b => b.Id == refitted).Build.With("thruster", new FittingId("compact_thruster"));
        var placed = engine.Execute(new PlaceOrder(engine.PlanOrder(BotOrder.Refit(engine.Snapshot, refitted, to))));
        Assert.That(placed, Is.InstanceOf<CommandAccepted>(), (placed as CommandRefused)?.Reason);

        var bothAway = false;
        for (var tick = 0; tick < 5_000 && engine.Snapshot.Order(((CommandAccepted)placed).Order!.Value)!.State == OrderState.Active; tick++)
        {
            engine.Advance(1);
            AssertTheyAgree();
            bothAway |= engine.Snapshot.Bots.Any(b => b.Mission is not null) && engine.Snapshot.Bots.Any(b => b.Factory is not null);
        }

        Assert.That(bothAway, Is.True, "fixture: one on a trip while one is at the factory");

        void AssertTheyAgree()
        {
            var (bots, places) = HangarBots.Count(engine.Snapshot, engine.Catalog);
            Assert.That(places - bots, Is.EqualTo(OrderEngine.HangarPlaces(engine)), $"tick {engine.Snapshot.Tick}");
        }
    }
}
