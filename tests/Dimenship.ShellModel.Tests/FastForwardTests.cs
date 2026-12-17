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
    private static readonly ItemId ExtractionBot = new("extraction_bot");
    private static readonly MissionProgram NoProgram = new(Array.Empty<MissionRule>());

    private sealed class Reached : Exception;

    /// <summary>ASSEMBLE's order for one extraction bot, as the Loadouts mock places it.</summary>
    private static Command AssembleABot(SimulationEngine engine) =>
        new PlaceOrder(engine.PlanOrder(RecipeOrder.For(Vessel.Catalog, Vessel.Scenario, ExtractionBot)!.Request));

    private static bool AnOrderActive(WorldSnapshot snapshot) => snapshot.Orders.Any(o => o.State == OrderState.Active);

    /// <summary>
    /// The shipped vessel at the first tick the presenter's path shows a rift mission still
    /// Preparing: the pad built, the bot made and loaded, the craft launched. It is reached by
    /// playing the demo and stopping the play-through the moment its observation sees the launch.
    /// </summary>
    private static SimulationEngine WithARiftLaunched()
    {
        var engine = new Vessel().Engine;
        try
        {
            DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Scenario, PublisherDemo.CreateDirector(),
                CorridorWatch.Preset, DemoPlaythrough.AuthoredFix,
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
    /// built here.
    /// </summary>
    private static SimulationEngine WithARiftLaunchedAndAnOrderRunning()
    {
        var engine = WithARiftLaunched();
        var placed = engine.Execute(new PlaceOrder(engine.PlanOrder(
            new OrderRequest(new ItemAmount(new ItemId("matter_mix"), 20_000), new StorageId("dock_b_hold")))));
        Assert.That(placed, Is.Not.InstanceOf<CommandRefused>(), (placed as CommandRefused)?.Reason);
        Assert.That(AnOrderActive(engine.Snapshot), Is.True);
        return engine;
    }

    /// <summary>The presenter's F8, as <c>PresenterKit</c> binds it: stop where the director would tick.</summary>
    private static long PressF8(SimulationEngine engine, DemoDirector director) =>
        FastForward.Run(() => engine.Snapshot, () => engine.Advance(1),
            snapshot => director.WouldTick(snapshot, CorridorWatch.Preset, programOpen: false));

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
        var engine = new Vessel().Engine;
        var director = PublisherDemo.CreateDirector();
        try
        {
            DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Scenario, director,
                CorridorWatch.Preset, DemoPlaythrough.AuthoredFix,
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
        director.Observe(engine.Snapshot, CorridorWatch.Preset, false);
        engine.Execute(PadCargo.UnloadCommand(engine.Snapshot, new ExecutorId("dock_a"))!);

        var ticks = PressF8(engine, director);

        Assert.That(ticks, Is.GreaterThan(0));
        Assert.That(director.WouldTick(engine.Snapshot, CorridorWatch.Preset, false), Is.True);
        Assert.That(director.Observe(engine.Snapshot, CorridorWatch.Preset, false), Is.True);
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

        Assert.That(RecipeOrder.UnderWay(engine.Snapshot, ExtractionBot), Is.False);
        Assert.That(ticks, Is.GreaterThan(0).And.LessThan(FastForward.Cap));
        Assert.That(engine.Snapshot.Tick, Is.EqualTo(ticks));

        // One tick earlier, the same world still had the order active.
        var replay = new Vessel().Engine;
        replay.Execute(AssembleABot(replay));
        replay.Advance(ticks - 1);
        Assert.That(RecipeOrder.UnderWay(replay.Snapshot, ExtractionBot), Is.True);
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

        // Advance until that order has left Active, with the craft still away.
        var now = before;
        while (AnOrderActive(now))
        {
            engine.Advance(1);
            now = engine.Snapshot;
        }

        Assert.That(now.Missions.Any(m => MissionPhases.IsUnderWay(m.Phase)), Is.True);
        Assert.That(FastForward.WaitEnded(before, now), Is.False);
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
    public void WouldTick_NeitherLatchesNorCaptures()
    {
        var engine = WithARiftLaunched();
        var director = new DemoDirector(new[]
        {
            new Beat("watch", BeatKind.Directive, "K", "Watch", new[] { "a" },
                new[] { new Objective("launched", s => s.Snapshot.Missions.Any(m => m.Site == Rift)) }, null, Array.Empty<string>()),
            new Beat("end", BeatKind.Plate, "K", "End", new[] { "b" }, Array.Empty<Objective>(), null, Array.Empty<string>()),
        }, new DebriefSource(Rift, _ => throw new InvalidOperationException("no beat judges")));
        director.Acknowledge();
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Tracking));

        Assert.That(director.WouldTick(engine.Snapshot, NoProgram, programOpen: false), Is.True);

        Assert.That(director.Ticks, Is.All.False);
        Assert.That(director.Remember().Captured, Is.Empty);
        Assert.That(director.Observe(engine.Snapshot, NoProgram, false), Is.True);
        Assert.That(director.Remember().Captured, Has.Count.EqualTo(1));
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

        Assert.That(director.WouldTick(engine.Snapshot, NoProgram, false), Is.False, "briefing");

        director.Acknowledge();
        Assert.That(director.WouldTick(engine.Snapshot, NoProgram, false), Is.True);

        open = false;
        Assert.That(director.WouldTick(engine.Snapshot, NoProgram, false), Is.False, "nothing holds");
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
}
