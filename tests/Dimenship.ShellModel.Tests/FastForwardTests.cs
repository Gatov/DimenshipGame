using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class FastForwardTests
{
    private static readonly StratumId Rift = new("shallow_rift");
    private static readonly ItemId Hauler = new("hauler");

    private sealed class Reached : Exception;

    /// <summary>ASSEMBLE's order for one miner, as the Robotics screen places it.</summary>
    private static Command AssembleABot(SimulationEngine engine) =>
        new PlaceOrder(Vessel.PlanABot(engine, Hauler));

    private static bool AnOrderActive(WorldSnapshot snapshot) => snapshot.Orders.Any(o => o.State == OrderState.Active);

    /// <summary>
    /// The shipped vessel at the first tick the presenter's path shows a rift mission still
    /// Preparing: the pad built, the miner loaded, the craft launched. It is reached by
    /// playing the demo and stopping the play-through the moment its observation sees the launch.
    /// </summary>
    private static SimulationEngine WithARiftLaunched(Core.Content.Scenario? opening = null)
    {
        var engine = Missions.WithTheCampaignsMiner(new Vessel(opening ?? Vessel.Scenario)).Engine;
        try
        {
            DemoPlaythrough.Run(engine, Vessel.Catalog, PublisherDemo.CreateDirector(),
                beforeObserve: (_, state) =>
                {
                    if (state.Snapshot.Missions.Any(m => m.Site == Rift && m.Phase == MissionPhase.Preparing))
                        throw new Reached();
                });
        }
        catch (Reached)
        {
            return engine;
        }

        throw new InvalidOperationException("The play-through never launched a rift mission.");
    }

    /// <summary>
    /// <see cref="WithARiftLaunched"/>, with twenty Matter Mix ordered to Launch Pad 2 as the craft
    /// leaves: an order that finishes while the craft is away. The presenter's own path leaves none
    /// running at launch once each bot beat waits for its assembly order to finish, so the case is
    /// built here, on a ready hull: no line runs to Launch Pad 2 while its space is bare.
    /// </summary>
    private static SimulationEngine WithARiftLaunchedAndAnOrderRunning()
    {
        var engine = WithARiftLaunched(Vessel.ReadyHull);
        var placed = engine.Execute(new PlaceOrder(engine.PlanOrder(
            new OrderRequest(new ItemAmount(new ItemId("matter_mix"), 20_000), new StorageId("dock_b_hold")))));
        Assert.That(placed, Is.Not.InstanceOf<CommandRefused>(), (placed as CommandRefused)?.Reason);
        Assert.That(AnOrderActive(engine.Snapshot), Is.True);
        return engine;
    }

    /// <summary>The presenter's F8, as <c>PresenterKit</c> binds it: stop where the director would tick.</summary>
    private static long PressF8(SimulationEngine engine, DemoDirector director) =>
        FastForward.Run(() => engine.Snapshot, () => engine.Advance(1),
            snapshot => director.WouldTick(snapshot));

    /// <summary>
    /// LOAD, F8, LAUNCH on the rift beat: the launch is taken at the first press, and no plan
    /// finishes while the craft is away. Before the bot beat waited for its assembly order, F8 stopped
    /// where that order finished with the bot part-way onto the pad, so LAUNCH was refused, and the
    /// second bot the LOAD had ordered finished mid-flight, which pauses the shell's driver and stood
    /// the trip still under the presenter.
    /// </summary>
    [Test]
    public void OnTheRiftBeat_LoadThenF8_ReadiesThePad_AndNoPlanFinishesInFlight()
    {
        var vessel = new Vessel();
        var engine = vessel.Engine;
        Missions.LaunchFromDockA(vessel);

        var completedBefore = engine.Snapshot.Orders.Count(o => o.State == OrderState.Complete);
        Missions.AdvanceUntilAllHome(engine);

        Assert.That(engine.Snapshot.Orders.Count(o => o.State == OrderState.Complete), Is.EqualTo(completedBefore));
    }

    /// <summary>The shipped vessel the tick the rift craft is home, before anything is unloaded.</summary>
    private static (SimulationEngine Engine, DemoDirector Director) WithTheRiftCraftHome()
    {
        var engine = Missions.WithTheCampaignsMiner(new Vessel()).Engine;
        var director = PublisherDemo.CreateDirector();
        try
        {
            DemoPlaythrough.Run(engine, Vessel.Catalog, director,
                beforeObserve: (_, state) =>
                {
                    if (state.Snapshot.Missions.Any(m => m.Site == Rift && m.Phase == MissionPhase.Delivered))
                        throw new Reached();
                });
        }
        catch (Reached)
        {
            return (engine, director);
        }

        throw new InvalidOperationException("The play-through never brought the rift craft home.");
    }

    /// <summary>
    /// UNLOAD TO HOLD is no order, and F8 once saw nothing under way there and advanced nothing: the
    /// presenter then watched 80 Matter Mix crawl down a half-unit-a-tick line for 160 ticks, half a
    /// minute at the demo speed, with nothing to press.
    /// </summary>
    [Test]
    public void FastForward_RunsAnUnloading_ToItsEnd()
    {
        var (engine, _) = WithTheRiftCraftHome();
        var padHold = new StorageId("dock_a_hold");
        var unload = PadCargo.UnloadCommand(engine.Snapshot, new ExecutorId("dock_a"));
        Assert.That(unload, Is.Not.Null);
        Assert.That(engine.Execute(unload!), Is.Not.InstanceOf<CommandRefused>());
        Assert.That(FastForward.SomethingUnderWay(engine.Snapshot), Is.True);

        var ticks = FastForward.Run(() => engine.Snapshot, () => engine.Advance(1), _ => false);

        Assert.That(ticks, Is.GreaterThan(0).And.LessThan(FastForward.Cap));
        var matterOnThePad = engine.Snapshot.Storages.Single(s => s.Id == padHold).Items
            .Where(i => i.Id.Value == "matter_mix").Sum(i => i.Amount);
        Assert.That(matterOnThePad, Is.EqualTo(0));
        Assert.That(FastForward.SomethingUnderWay(engine.Snapshot), Is.False, "the vessel's standing orders are not a wait");
    }

    /// <summary>
    /// The presenter's F8 after UNLOAD TO HOLD stops where the director ticks the beat's last
    /// objective, the Matter Mix off the pad, and not later.
    /// </summary>
    [Test]
    public void AfterUnloadToHold_F8_StopsWhereTheRiftBeatsLastObjectiveTicks()
    {
        var (engine, director) = WithTheRiftCraftHome();
        director.Observe(engine.Snapshot);
        engine.Execute(PadCargo.UnloadCommand(engine.Snapshot, new ExecutorId("dock_a"))!);

        var ticks = PressF8(engine, director);

        Assert.That(ticks, Is.GreaterThan(0));
        Assert.That(director.WouldTick(engine.Snapshot), Is.True);
        Assert.That(director.Observe(engine.Snapshot), Is.True);
        Assert.That(director.Current.Id, Is.Not.EqualTo("rift"));
    }

    [Test]
    public void FastForward_WithNothingUnderWay_AdvancesNothing()
    {
        var engine = new Vessel().Engine;
        var advanced = 0;

        var ticks = FastForward.Run(() => engine.Snapshot, () => { advanced++; engine.Advance(1); }, _ => false);

        Assert.That(ticks, Is.EqualTo(0));
        Assert.That(advanced, Is.EqualTo(0));
        Assert.That(FastForward.SomethingUnderWay(engine.Snapshot), Is.False);
    }

    [Test]
    public void FastForward_StopsTheTickAnAssemblyOrderCompletes()
    {
        var engine = new Vessel().Engine;
        Assert.That(engine.Execute(AssembleABot(engine)), Is.Not.InstanceOf<CommandRefused>());
        Assert.That(FastForward.SomethingUnderWay(engine.Snapshot), Is.True);

        var ticks = FastForward.Run(() => engine.Snapshot, () => engine.Advance(1), _ => false);

        Assert.That(BotOrder.UnderWay(engine.Snapshot, build => build.Frame == Hauler), Is.False);
        Assert.That(ticks, Is.GreaterThan(0).And.LessThan(FastForward.Cap));
        Assert.That(engine.Snapshot.Tick, Is.EqualTo(ticks));

        // One tick earlier, the same world still had the order active.
        var replay = new Vessel().Engine;
        replay.Execute(AssembleABot(replay));
        replay.Advance(ticks - 1);
        Assert.That(BotOrder.UnderWay(replay.Snapshot, build => build.Frame == Hauler), Is.True);
    }

    [Test]
    public void FastForward_TakesATripThroughEveryPhase_InOnePress_AndStopsWhenItIsDelivered()
    {
        var engine = WithARiftLaunchedAndAnOrderRunning();
        Assert.That(engine.Snapshot.Missions.Single(m => m.Site == Rift).Phase, Is.EqualTo(MissionPhase.Preparing));
        var start = engine.Snapshot.Tick;
        var phases = new List<MissionPhase>();
        var orderWasActive = AnOrderActive(engine.Snapshot);
        var orderLeftActiveMidTrip = false;

        var ticks = FastForward.Run(() => engine.Snapshot, () =>
        {
            engine.Advance(1);
            var mission = engine.Snapshot.Missions.Single(m => m.Site == Rift);
            phases.Add(mission.Phase);
            var active = AnOrderActive(engine.Snapshot);
            if (orderWasActive && !active && mission.Phase != MissionPhase.Delivered)
                orderLeftActiveMidTrip = true;
            orderWasActive = active;
        }, _ => false);

        Assert.That(orderLeftActiveMidTrip, Is.True,
            "the order placed at launch finishes while the craft is away, and it must not end the wait");

        Assert.That(engine.Snapshot.Missions.Single(m => m.Site == Rift).Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(phases.Distinct(), Is.SupersetOf(new[]
        {
            MissionPhase.Outbound, MissionPhase.Working, MissionPhase.Inbound,
        }));
        Assert.That(ticks, Is.EqualTo(engine.Snapshot.Tick - start));
        Assert.That(phases.Count(p => p == MissionPhase.Delivered), Is.EqualTo(1), "it stopped on the tick of delivery");
    }

    [Test]
    public void FastForward_AnOrderFinishingWhileACraftIsAway_DoesNotEndTheWait()
    {
        var engine = WithARiftLaunchedAndAnOrderRunning();
        var before = engine.Snapshot;

        // Advance until that order has left Active, with the craft still away; an order that never
        // finishes ends the loop with the craft home, and fails below rather than running for ever.
        var now = before;
        while (AnOrderActive(now) && now.Missions.Any(m => MissionPhases.IsUnderWay(m.Phase)))
        {
            engine.Advance(1);
            now = engine.Snapshot;
        }

        Assert.That(now.Missions.Any(m => MissionPhases.IsUnderWay(m.Phase)), Is.True);
        Assert.That(FastForward.WaitEnded(before, now), Is.False);
    }

    private static bool ScanUnderWay(WorldSnapshot snapshot) => snapshot.Computer?.Scan is not null;

    private static void StartAScan(SimulationEngine engine)
    {
        Assert.That(engine.Execute(new StartScan()), Is.InstanceOf<CommandAccepted>());
        Assert.That(engine.Snapshot.Computer!.Scan, Is.Not.Null, "fixture");
    }

    /// <summary>The wait for a place to fight in is a scan's, with nothing being made and no craft away.</summary>
    [Test]
    public void FastForward_RunsAScan_ToItsEnd()
    {
        var engine = new Vessel().Engine;
        engine.Advance(1);
        StartAScan(engine);
        var takes = engine.Snapshot.Computer!.Scan!.WorkTicks;
        Assert.That(FastForward.SomethingUnderWay(engine.Snapshot), Is.True);

        var ticks = FastForward.Run(() => engine.Snapshot, () => engine.Advance(1), _ => false);

        Assert.That(engine.Snapshot.Location, Is.Not.Null, "it found its site");
        Assert.That((ScanUnderWay(engine.Snapshot), ticks), Is.EqualTo((false, takes)), "and it stopped on the tick it did");
    }

    /// <summary>As for an order: the trip is the wait the press was for, and a scan that ends on the way must not stand the craft still.</summary>
    [Test]
    public void AScanEndingWhileACraftIsAway_DoesNotEndTheWait()
    {
        var engine = WithARiftLaunched();
        var before = engine.Snapshot;
        var scanning = before with { Computer = before.Computer! with { Scan = new ScanReading(299, 300, true) } };

        Assert.That(FastForward.WaitEnded(scanning, before), Is.False);
        var home = before with { Missions = Array.Empty<MissionState>() };
        Assert.That(FastForward.WaitEnded(scanning with { Missions = home.Missions }, home), Is.True, "and with no craft away it does");
    }

    /// <summary>A scan with no micro-cores does nothing until a room gives some up, and a press waiting for it would run the whole hour.</summary>
    [Test]
    public void AScanThatStandsStill_IsNotWaitedFor()
    {
        WorldSnapshot Scanning(bool runs)
        {
            var snapshot = new Vessel().Engine.Snapshot;
            return snapshot with { Computer = snapshot.Computer! with { Scan = new ScanReading(100, 300, runs) } };
        }

        Assert.That(FastForward.SomethingUnderWay(Scanning(runs: true)), Is.True);
        Assert.That(FastForward.SomethingUnderWay(Scanning(runs: false)), Is.False);
    }

    [Test]
    public void FastForward_StopsWhenTheDirectorWouldTickAnObjective()
    {
        var engine = new Vessel().Engine;
        engine.Execute(AssembleABot(engine));
        var start = engine.Snapshot.Tick;

        var ticks = FastForward.Run(() => engine.Snapshot, () => engine.Advance(1), s => s.Tick - start >= 5);

        Assert.That(ticks, Is.EqualTo(5));
    }

    [Test]
    public void FastForward_StopsAtOnce_WhenTimeCannotMove()
    {
        var engine = new Vessel().Engine;
        engine.Execute(AssembleABot(engine));

        var ticks = FastForward.Run(() => engine.Snapshot, () => { }, _ => false);

        Assert.That(ticks, Is.EqualTo(1));
    }

    [Test]
    public void FastForward_NeverRunsPastTheCap()
    {
        var engine = new Vessel().Engine;
        engine.Execute(AssembleABot(engine));

        var ticks = FastForward.Run(() => engine.Snapshot, () => engine.Advance(1), _ => false, cap: 3);

        Assert.That(ticks, Is.EqualTo(3));
    }

    [Test]
    public void WouldTick_LatchesNothing()
    {
        var engine = WithARiftLaunched();
        var director = new DemoDirector(new[]
        {
            new Beat("watch", BeatKind.Directive, "K", "Watch", new[] { "a" },
                new[] { new Objective("launched", s => s.Snapshot.Missions.Any(m => m.Site == Rift)) }, null, Array.Empty<string>()),
            new Beat("end", BeatKind.Plate, "K", "End", new[] { "b" }, Array.Empty<Objective>(), null, Array.Empty<string>()),
        });
        director.Acknowledge();
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Tracking));

        Assert.That(director.WouldTick(engine.Snapshot), Is.True);

        Assert.That(director.Ticks, Is.All.False);
        Assert.That(director.Observe(engine.Snapshot), Is.True);
    }

    [Test]
    public void WouldTick_IsFalseOutsideTracking_AndOnceEveryObjectiveIsTicked()
    {
        var engine = new Vessel().Engine;
        var open = true;
        var director = new DemoDirector(new[]
        {
            new Beat("watch", BeatKind.Directive, "K", "Watch", new[] { "a" },
                new[] { new Objective("open", _ => open) }, null, Array.Empty<string>()),
            new Beat("end", BeatKind.Plate, "K", "End", new[] { "b" }, Array.Empty<Objective>(), null, Array.Empty<string>()),
        });

        Assert.That(director.WouldTick(engine.Snapshot), Is.False, "briefing");

        director.Acknowledge();
        Assert.That(director.WouldTick(engine.Snapshot), Is.True);

        open = false;
        Assert.That(director.WouldTick(engine.Snapshot), Is.False, "nothing holds");
    }

    [Test]
    public void FastForward_RunsToTheReply_WhenNothingElseIsUnderWay()
    {
        var engine = new Vessel().Engine;
        var start = engine.Snapshot.Tick;

        var ticks = FastForward.Run(() => engine.Snapshot, () => engine.Advance(1), s => s.Tick - start >= 30, storyPending: true);

        Assert.That(ticks, Is.EqualTo(30));
    }

    [Test]
    public void FastForward_StillRefusesWhenNothingIsPending()
    {
        var engine = new Vessel().Engine;
        var start = engine.Snapshot.Tick;

        var ticks = FastForward.Run(() => engine.Snapshot, () => engine.Advance(1), s => s.Tick - start >= 30, storyPending: false);

        Assert.That(ticks, Is.EqualTo(0));
    }

    private static Dimenship.Core.Orders.OrderId PlaceComponents(SimulationEngine engine, long units)
    {
        var plan = engine.PlanOrder(new Dimenship.Core.Orders.OrderRequest(new ItemAmount(new ItemId("component"), units * 1_000)));
        var placed = engine.Execute(new PlaceOrder(plan));
        Assert.That(placed, Is.InstanceOf<CommandAccepted>(), (placed as CommandRefused)?.Reason);
        return ((CommandAccepted)placed).Order!.Value;
    }

    [Test]
    public void FastForward_WaitsOutAnOrder_AndStopsTheTickItIsDone()
    {
        // The room programs' order (Task 10) is under way as a plan was, and a room's calls and
        // returns, which come and go many times a minute, never end the wait on their own.
        var engine = new Vessel().Engine;
        var order = PlaceComponents(engine, 2);
        Assert.That(FastForward.SomethingUnderWay(engine.Snapshot), Is.True);

        FastForward.Run(() => engine.Snapshot, () => engine.Advance(1), _ => false);

        var reading = engine.Snapshot.Orders.Single(o => o.Id == order);
        Assert.That(reading.State, Is.EqualTo(OrderState.Complete));
        Assert.That(engine.Snapshot.RecentEvents.Last(e => e.Code == EventCode.OrderCompleted).Tick, Is.EqualTo(engine.Snapshot.Tick),
            "it stopped on the tick the order was done, and not at a call's landing before it");
    }

    [Test]
    public void FastForward_DoesNotWaitOnAHeldOrder()
    {
        var engine = new Vessel().Engine;
        var order = PlaceComponents(engine, 2);
        Assert.That(engine.Execute(new HoldOrder(order)), Is.InstanceOf<CommandAccepted>());

        Assert.That(FastForward.SomethingUnderWay(engine.Snapshot), Is.False, "a held order makes nothing until released");
    }

    /// <summary>The status bar's SKIP, as the driver binds it: the first wait to end, a craft away or not.</summary>
    private static long PressSkip(SimulationEngine engine) =>
        FastForward.Run(() => engine.Snapshot, () => engine.Advance(1), _ => false, throughTrips: false);

    /// <summary>
    /// The player asked for the next event, whichever it is, where the presenter asks to see a trip through: the same order
    /// that <see cref="FastForward_AnOrderFinishingWhileACraftIsAway_DoesNotEndTheWait"/> passes over ends the player's wait.
    /// </summary>
    [Test]
    public void ThePlayersSkip_EndsWhereAnOrderFinishes_WhileACraftIsAway()
    {
        var engine = WithARiftLaunchedAndAnOrderRunning();
        var before = engine.Snapshot;

        var now = before;
        while (AnOrderActive(now) && now.Missions.Any(m => MissionPhases.IsUnderWay(m.Phase)))
        {
            engine.Advance(1);
            now = engine.Snapshot;
        }

        Assert.That(now.Missions.Any(m => MissionPhases.IsUnderWay(m.Phase)), Is.True, "fixture: the order finished first");
        Assert.That(FastForward.WaitEnded(before, now, throughTrips: false), Is.True);
    }

    [Test]
    public void ThePlayersSkip_StopsOnTheTickTheOrderIsDone_WithTheCraftStillAway()
    {
        var engine = WithARiftLaunchedAndAnOrderRunning();

        var ticks = PressSkip(engine);

        Assert.That(ticks, Is.GreaterThan(0).And.LessThan(FastForward.Cap));
        Assert.That(AnOrderActive(engine.Snapshot), Is.False, "the order is what ended");
        Assert.That(engine.Snapshot.Missions.Any(m => MissionPhases.IsUnderWay(m.Phase)), Is.True, "and the craft flies on");
        Assert.That(engine.Snapshot.RecentEvents.Last(e => e.Code == EventCode.OrderCompleted).Tick, Is.EqualTo(engine.Snapshot.Tick));
    }

    [Test]
    public void ThePlayersSkip_EndsWhereAScanFindsItsSite_WhileACraftIsAway()
    {
        var engine = WithARiftLaunched();
        var before = engine.Snapshot;
        var scanning = before with { Computer = before.Computer! with { Scan = new ScanReading(299, 300, true) } };

        Assert.That(FastForward.WaitEnded(scanning, before, throughTrips: false), Is.True);
    }

    /// <summary>With nothing else under way the two presses are one: a trip ends both.</summary>
    [Test]
    public void ThePlayersSkip_SeesATripHome_AsThePresentersDoes()
    {
        var engine = WithARiftLaunched();

        var ticks = PressSkip(engine);

        Assert.That(ticks, Is.GreaterThan(0).And.LessThan(FastForward.Cap));
        Assert.That(engine.Snapshot.Missions.Any(m => MissionPhases.IsUnderWay(m.Phase)), Is.False);
    }

    [Test]
    public void TheWaits_AreCountedByWhatTheyAre()
    {
        var away = WithARiftLaunchedAndAnOrderRunning().Snapshot;
        Assert.That(FastForward.Count(away), Is.EqualTo(new WaitCount(Crafts: 1, Orders: 1, Scan: false, Unloads: 0, Hauls: 0)));

        var scanning = new Vessel().Engine;
        scanning.Advance(1);
        StartAScan(scanning);
        Assert.That(FastForward.Count(scanning.Snapshot), Is.EqualTo(new WaitCount(0, 0, Scan: true, 0, 0)));

        var (home, _) = WithTheRiftCraftHome();
        Assert.That(home.Execute(PadCargo.UnloadCommand(home.Snapshot, new ExecutorId("dock_a"))!), Is.Not.InstanceOf<CommandRefused>());
        var unloading = FastForward.Count(home.Snapshot);
        Assert.That(unloading.Unloads, Is.GreaterThan(0));
        Assert.That(unloading with { Unloads = 0 }, Is.EqualTo(default(WaitCount)), "and nothing else is under way there");
    }

    /// <summary>The button is lit by the count, so the two must never disagree about whether there is anything to reach.</summary>
    [Test]
    public void NothingIsCounted_WhereNothingIsUnderWay()
    {
        var opening = new Vessel().Engine;
        Assert.That(FastForward.Count(opening.Snapshot), Is.EqualTo(default(WaitCount)), "the dust collector's standing order is no wait");
        Assert.That(FastForward.Count(opening.Snapshot).Any, Is.False);

        var order = PlaceComponents(opening, 2);
        Assert.That(FastForward.Count(opening.Snapshot).Any, Is.True);
        Assert.That(opening.Execute(new HoldOrder(order)), Is.InstanceOf<CommandAccepted>());
        Assert.That(FastForward.Count(opening.Snapshot).Orders, Is.EqualTo(0), "a held order makes nothing until released");
        Assert.That(FastForward.Count(opening.Snapshot).Any, Is.EqualTo(FastForward.SomethingUnderWay(opening.Snapshot)));
    }
}
