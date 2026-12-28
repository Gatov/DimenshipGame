using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Orders;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Simulation.ShippedFight;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// What a trip leaves behind (drone swarm spec, Decisions 6, 7 and 18): what broke goes onto the roster when the craft docks and not
/// before, a crew that fell to the last bot is gone for good, and the vessel goes on without it.
/// </summary>
public class TripAftermathTests
{
    /// <summary>Longer than any trip of these sites, there and back.</summary>
    private const int LongestTrip = 2_000;

    private static readonly FittingId Laser = new("mining_laser_mk1");

    private static Bot Bot(SimulationEngine engine, int at) => engine.State.Bots.Bots[at];

    private static string Written(SimulationEngine engine) => WorldSave.Write(engine.Catalog, engine.State);

    private static SaveLoadResult Load(string saved) => WorldSave.Read(saved, Catalog, new[] { Shipped.StockedVessel });

    private static SimulationEngine Resumed(string saved)
    {
        var loaded = Load(saved);
        Assert.That(loaded.Errors, Is.Empty);
        return new SimulationEngine(Catalog, loaded.State!);
    }

    /// <summary>Plays a tick at a time until the mission is over, looking at the roster and the world after each.</summary>
    private static void UntilOver(SimulationEngine engine, Mission trip, Action? eachTickUnderWay = null)
    {
        for (var tick = 0; trip.IsUnderWay; tick++)
        {
            Assert.That(tick, Is.LessThan(LongestTrip), "fixture: the craft never came home");
            eachTickUnderWay?.Invoke();
            engine.Advance(1);
            Roster.AssertHolds(engine);
        }
    }

    /// <summary>A fighter that comes home from the skirmish with something broken, and what.</summary>
    private static (SimulationEngine Engine, Mission Trip) Damaged()
    {
        // The seed is the mission's, so which trip breaks something is the campaign's: the first that does.
        var engine = Engine(Fighter);
        for (var i = 0; i < 20; i++)
        {
            var trip = Send(engine, Skirmish, Bot(engine, 0).Id);
            UntilOver(engine, trip);
            if (Bot(engine, 0).Build.IsBroken())
            {
                return (engine, trip);
            }
        }

        throw new InvalidOperationException("fixture: nothing ever broke");
    }

    private static (SimulationEngine Engine, Mission Trip) Lost(params BotBuild[] others)
    {
        var engine = Engine(others.Prepend(Fighter).ToArray());
        var trip = Send(engine, Nest, Bot(engine, 0).Id);
        UntilOver(engine, trip);
        Assert.That(trip.Phase, Is.EqualTo(MissionPhase.Lost), "fixture: it got away");
        return (engine, trip);
    }

    // Which bots may launch (Decision 7).

    [Test]
    public void AField_TakesABotThatCannotDoItsWork_AndItComesHomeAsItWas()
    {
        var engine = Engine(Miner.WithBroken("tool"), Fighter.WithBroken("thruster"));
        foreach (var (at, site, says) in new[] { (0, ShallowRift, "BROKEN TOOL"), (1, Skirmish, "BROKEN THRUSTER") })
        {
            var before = Bot(engine, at).Build;
            var trip = Send(engine, site, Bot(engine, at).Id);
            UntilOver(engine, trip);

            var told = engine.Snapshot.Missions.Single(m => m.Id == trip.Id);
            Assert.That(told.Run!.Report.Select(n => RunNote.Text(n, CrewNames.Of(told, engine.Snapshot))),
                Has.Member($"{Bot(engine, at).Name} STAYED ABOARD: {says}"));
            Assert.That((trip.Phase, Bot(engine, at).Build, Bot(engine, at).Hangar), Is.EqualTo((MissionPhase.Delivered, before, (StorageId?)Hangar)));
        }
    }

    [TestCase("tool", "SE-K8 has a broken tool.")]
    [TestCase("power", "SE-K8 has a broken power core.")]
    public void ATimedSite_RefusesABrokenBot_NamingThePart(string socket, string reason)
    {
        // The surveyor runs a camera without a core, so the one a broken core stops has more to feed.
        var camera = Shipped.BasicSet("evidence", Surveyor).With("thruster", new FittingId("standard_thruster")).With("power", new FittingId("power_core_mk1"));
        var engine = Engine(camera.WithBroken(socket));
        var before = Written(engine);

        var refused = engine.Execute(new LaunchExpedition(DockA, NativeDayBehind, new[] { Bot(engine, 0).Id }));

        Assert.That((refused as CommandRefused)?.Reason, Is.EqualTo(reason));
        Assert.That(Written(engine), Is.EqualTo(before));
    }

    [Test]
    public void AFighterWithABrokenWeapon_Leaves()
    {
        var engine = Engine(Fighter.WithBroken("tool"));
        var trip = Send(engine, Skirmish, Bot(engine, 0).Id);
        UntilOver(engine, trip);

        Assert.That(engine.Snapshot.Missions.Single().Run!.Outcomes.Single().Left, Is.True);
    }

    // The craft docks (Decision 18).

    /// <summary>
    /// Everything that could tell the player early is read on every tick of the trip: the roster, the build, and the places the hangar has
    /// left, which would count one more the moment a lost bot's was let go.
    /// </summary>
    [TestCase("skirmish")]
    [TestCase("nest")]
    public void WhatATripDid_GoesOntoTheRoster_WhenTheCraftDocks_AndNotBefore(string site)
    {
        var engine = WithABadDayAhead(Fighter, Fighter);
        var trip = Send(engine, new StratumId(site), Bot(engine, 0).Id, Bot(engine, 1).Id);
        var places = OrderEngine.HangarPlaces(engine);

        UntilOver(engine, trip, () => Assert.That(
            (engine.State.Bots.Bots.Count, engine.State.Bots.Bots.All(b => b.Build == Fighter), OrderEngine.HangarPlaces(engine)),
            Is.EqualTo((2, true, places)), $"at tick {engine.State.Clock.Tick}, {trip.Phase}"));

        var run = engine.Snapshot.Missions.Single().Run!;
        Assert.That(run.Outcomes.Sum(o => o.Broken.Count), Is.Positive, "fixture: nothing broke");
        for (var i = 0; i < 2; i++)
        {
            var broken = run.Outcomes[i].Broken.Select(p => p.Socket).ToHashSet();
            var bot = engine.State.Bots.Find(trip.Bots[i]);
            Assert.That(bot?.Build.Sockets.Where(s => s.Broken).Select(s => s.Socket), run.Lost ? Is.Null : Is.EquivalentTo(broken));
        }

        Assert.That(trip.Builds, Is.All.EqualTo(Fighter), "the trip keeps what they left with");
        Assert.That(engine.Snapshot.Missions.Single().DockedAtTick, Is.EqualTo(trip.ArrivesAtTick));
    }

    [Test]
    public void ALostTrip_TakesItsBotsOffTheRoster_AndLandsNothing()
    {
        var (engine, trip) = Lost(Miner);

        Assert.That(engine.State.Bots.Bots.Select(b => (b.Build, b.Hangar)), Is.EqualTo(new[] { (Miner, (StorageId?)Hangar) }));
        Assert.That(engine.Available(Hangar, Hauler), Is.EqualTo(1_000));
        Assert.That(engine.State.Vessel.Storages.Single(s => s.Id == DockAHold).Stock, Is.Empty);
        Assert.That(PadMissions.For(engine.Snapshot, DockA), Is.EqualTo(new PadMissions(null, engine.Snapshot.Missions.Single())));

        var told = engine.State.Journal.Events.Single(e => e.Code is EventCode.ExpeditionLost or EventCode.ExpeditionReturned);
        Assert.That((told.Code, told.Subject, told.Tick), Is.EqualTo((EventCode.ExpeditionLost, DockA.Value, trip.ArrivesAtTick)));

        // It is no bot any more, whatever is asked of it.
        foreach (var command in new Command[]
                 {
                     new LaunchExpedition(DockA, Nest, new[] { trip.Bots[0] }), new RenameBot(trip.Bots[0], "Kitty"), new SetBotProgram(trip.Bots[0], Fight),
                 })
        {
            Assert.That((engine.Execute(command) as CommandRefused)?.Reason, Is.EqualTo("There is no bot 1."));
        }

        Send(engine, ShallowRift, Bot(engine, 0).Id);
    }

    /// <summary>It never left the craft, and the craft comes home whoever is in it.</summary>
    [Test]
    public void ABotThatStayedAboard_ComesHomeFromALostTrip()
    {
        var engine = Engine(Fighter, Fighter.WithBroken("thruster"));
        var trip = Send(engine, Nest, Bot(engine, 0).Id, Bot(engine, 1).Id);
        var aboard = Bot(engine, 1);

        UntilOver(engine, trip);

        Assert.That(trip.Phase, Is.EqualTo(MissionPhase.Lost), "fixture: it got away");
        Assert.That(engine.State.Bots.Bots, Is.EqualTo(new[] { aboard }));
        Assert.That((aboard.Build, aboard.Hangar, aboard.Mission), Is.EqualTo((Fighter.WithBroken("thruster"), (StorageId?)Hangar, (MissionId?)null)));
        Assert.That(engine.Available(Hangar, Hauler), Is.EqualTo(1_000));
        Assert.That(Resumed(Written(engine)).State.Bots.Bots, Has.Count.EqualTo(1));
    }

    [Test]
    public void ALostBotsPlace_IsAnotherBotsOnceItsCraftDocks()
    {
        var engine = Engine(Enumerable.Repeat(Miner, 5).Prepend(Fighter).ToArray());
        var trip = Send(engine, Nest, Bot(engine, 0).Id);
        Assert.That(OrderEngine.HangarPlaces(engine), Is.Zero, "fixture: there was a place to spare");

        UntilOver(engine, trip);

        Assert.That(OrderEngine.HangarPlaces(engine), Is.EqualTo(1));
    }

    // Who they were.

    [Test]
    public void ALostTrip_StillSaysWhoFlew()
    {
        var (engine, trip) = Lost();
        var told = engine.Snapshot.Missions.Single();

        Assert.That((trip.Names, told.Names), Is.EqualTo((new List<string> { "HF-K8" }, new[] { "HF-K8" })));
        Assert.That(CrewNames.Of(told, engine.Snapshot), Is.EqualTo(new Dictionary<int, string> { [1] = "HF-K8" }));
        Assert.That(BotNames.Of(engine.Snapshot, trip.Bots[0]), Is.EqualTo("HF-K8"));
        Assert.That(BotNames.Of(engine.Snapshot, new BotId(99)), Is.Null);
    }

    /// <summary>
    /// A bot renamed between its trips has one name in all of them: the last it had. The mission before the last kept the name it flew
    /// that one under, and answers to it no more than it did while the bot was aboard.
    /// </summary>
    [Test]
    public void ALostBot_IsCalledWhatItWasCalledLast_InEveryTripItFlew()
    {
        var engine = Engine(Fighter);
        var id = Bot(engine, 0).Id;
        UntilOver(engine, Send(engine, Skirmish, id));
        var last = Send(engine, Nest, id);
        Assert.That(engine.Execute(new RenameBot(id, "Kitty")), Is.InstanceOf<CommandAccepted>());
        Assert.That(last.Names, Is.EqualTo(new[] { "Kitty" }), "a rename reaches the trip under way");

        UntilOver(engine, last);

        Assert.That(last.Phase, Is.EqualTo(MissionPhase.Lost), "fixture: it got away");
        Assert.That(engine.State.Missions.Missions[0].Names, Is.EqualTo(new[] { "HF-K8" }));
        Assert.That(engine.Snapshot.Missions.Select(m => CrewNames.Of(m, engine.Snapshot)[1]), Is.All.EqualTo("Kitty"));
        Assert.That(Resumed(Written(engine)).Snapshot.Missions.Count, Is.EqualTo(2));
    }

    /// <summary>An id is what a mission names a bot by, so one given again would put the new bot in the lost one's trip.</summary>
    [Test]
    public void AnIdAndASerial_AreNotGivenAgain()
    {
        var (engine, trip) = Lost();

        var next = Roster.Put(engine.State, engine.Catalog, Hangar, Fighter);

        Assert.That((next.Id, next.Serial, next.Name), Is.EqualTo((new BotId(trip.Bots[0].Value + 1), 2L, "HF-B3")));
    }

    [Test]
    public void ANameMadeForANewBot_IsNeverALostOnes_AndThePlayerMayGiveItAgain()
    {
        var engine = Engine(Fighter);
        Assert.That(engine.Execute(new RenameBot(Bot(engine, 0).Id, "hf-b3")), Is.InstanceOf<CommandAccepted>());
        UntilOver(engine, Send(engine, Nest, Bot(engine, 0).Id));
        Assert.That(engine.State.Bots.Bots, Is.Empty, "fixture: it got away");

        var next = Roster.Put(engine.State, engine.Catalog, Hangar, Fighter);
        Assert.That(next.Name, Is.EqualTo("HF-Q2"));

        Assert.That(engine.Execute(new RenameBot(next.Id, "HF-B3")), Is.InstanceOf<CommandAccepted>());
        Assert.That(Load(Written(engine)).Errors, Is.Empty);
    }

    /// <summary>The player may give a lost bot's name to one that flew with it, and the report would then speak of one bot doing two things.</summary>
    [Test]
    public void ATripWhoseBotsShareANameSince_CallsThemWhatItKept()
    {
        var engine = Engine(Fighter, Fighter.WithBroken("thruster"));
        var trip = Send(engine, Nest, Bot(engine, 0).Id, Bot(engine, 1).Id);
        UntilOver(engine, trip);
        var kept = trip.Names.ToList();
        IEnumerable<string> Called() => CrewNames.Of(engine.Snapshot.Missions.Single(), engine.Snapshot).OrderBy(n => n.Key).Select(n => n.Value);

        engine.Execute(new RenameBot(Bot(engine, 0).Id, "ASH"));
        Assert.That(Called(), Is.EqualTo(new[] { kept[0], "ASH" }), "the one aboard by its name now");
        Assert.That(engine.Execute(new RenameBot(Bot(engine, 0).Id, kept[0].ToLowerInvariant())), Is.InstanceOf<CommandAccepted>());
        Assert.That(Called(), Is.EqualTo(kept));
    }

    /// <summary>No fight may strand a vessel (Decision 6): it can always make another miner, with nobody aboard to mine for it.</summary>
    [Test]
    public void WithEveryBotLost_ANewMinerCanBeOrdered_AndIsMade_AndFlies()
    {
        var (engine, _) = Lost();
        Assert.That(engine.State.Bots.Bots, Is.Empty);

        var order = OrderEngine.Order(engine, new BotDesign(Miner, null));
        for (var tick = 0; !order.IsFinished; tick++)
        {
            Assert.That(tick, Is.LessThan(5_000), "the miner was never made");
            engine.Advance(1);
            Roster.AssertHolds(engine);
        }

        var trip = Send(engine, ShallowRift, Bot(engine, 0).Id);
        UntilOver(engine, trip);
        Assert.That(engine.Available(DockAHold, MatterMix), Is.Positive);
    }

    // The save (version 19).

    /// <summary>
    /// A loss saved on each tick round the ones that matter, and a fight that breaks something the same: before it, in it, on the way home,
    /// on the tick before it docks, as it docks and after. Each goes on as the one never saved did.
    /// </summary>
    [TestCase("skirmish")]
    [TestCase("nest")]
    public void AFightSaved_BeforeDuringAndAfter_GoesOnTheSame(string site)
    {
        var engine = WithABadDayAhead(Fighter, Fighter);
        var trip = Send(engine, new StratumId(site), Bot(engine, 0).Id, Bot(engine, 1).Id);
        var saves = new List<string>();
        var phase = trip.Phase;
        var last = Written(engine);
        for (var after = 0; after < 3; after += trip.IsUnderWay ? 0 : 1)
        {
            engine.Advance(1);
            var now = Written(engine);
            if (trip.Phase != phase || !trip.IsUnderWay || engine.State.Clock.Tick % 10 == 0)
            {
                saves.Add(last);
                saves.Add(now);
                phase = trip.Phase;
            }

            last = now;
        }

        var end = engine.State.Clock.Tick;
        Assert.That(engine.Snapshot.Missions.Single().Run!.Outcomes.Any(o => o.Broken.Count > 0), Is.True, "fixture: nothing broke");
        foreach (var saved in saves)
        {
            var resumed = Resumed(saved);
            Assert.That(Written(resumed), Is.EqualTo(saved));
            resumed.Advance(end - resumed.State.Clock.Tick);
            Assert.That(Written(resumed), Is.EqualTo(last));
        }
    }

    private static void AssertRefused(SimulationEngine engine, Action<System.Text.Json.Nodes.JsonNode> edit, string path, string says)
    {
        var tree = System.Text.Json.Nodes.JsonNode.Parse(Written(engine))!;
        edit(tree["state"]!);
        var errors = Load(tree.ToJsonString()).Errors;
        Assert.That(errors.Select(e => (e.Path, e.Message)), Is.EqualTo(new[] { (path, says) }));
    }

    private static System.Text.Json.Nodes.JsonNode Socket(System.Text.Json.Nodes.JsonNode build, string name) =>
        build["sockets"]!.AsArray().Single(s => s!["socket"]!.GetValue<string>() == name)!;

    [Test]
    public void AnEmptySocketSaidToBeBroken_IsRefused_ByPath() => AssertRefused(
        Engine(Miner), state => Socket(state["bots"]!["bots"]![0]!["build"]!, "sensor")["broken"] = true,
        "bots.bots[0].build.sockets[3].broken", "There is nothing in the sensor socket to be broken.");

    [Test]
    public void AJobThatMakesABrokenPart_IsRefused_ByPath()
    {
        var building = Engine(Miner);
        OrderEngine.Order(building, new BotDesign(Miner, null));
        AssertRefused(building, state => Socket(state["tasks"]!["tasks"]!.AsArray().Single(t => t!["action"]!["design"] is not null)!["action"]!["design"]!["build"]!, "tool")["broken"] = true,
            $"tasks.tasks[{building.State.Tasks.All.ToList().FindIndex(t => t.Script.Action is Assemble)}].action.design.build.sockets[0].broken", "No factory makes a broken part.");

        var refitting = Engine(Miner);
        var plan = refitting.PlanOrder(BotOrder.Refit(refitting.Snapshot, Bot(refitting, 0).Id, Miner.With("power", null)));
        Assert.That(refitting.Execute(new PlaceOrder(plan)), Is.InstanceOf<CommandAccepted>());
        AssertRefused(refitting, state => Socket(state["tasks"]!["tasks"]!.AsArray().Single(t => t!["action"]!["toBuild"] is not null)!["action"]!["toBuild"]!, "tool")["broken"] = true,
            $"tasks.tasks[{refitting.State.Tasks.All.ToList().FindIndex(t => t.Script.Action is Refit)}].action.toBuild.sockets[0].broken", "No factory makes a broken part.");
    }

    [Test]
    public void ATripsNames_AreHeldToTheBotsItFlew_ByPath()
    {
        const string at = "missions.missions[0].names";
        var (lost, _) = Lost();
        AssertRefused(lost, state => state["missions"]!["missions"]![0]!["names"]!.AsArray().Clear(), at, "holds 0 names for a crew of 1, one each.");
        AssertRefused(lost, state => state["missions"]!["missions"]![0]!["names"]![0] = "Kitty!", $"{at}[0]", "is 'Kitty!', which is no name for a bot.");

        var away = Engine(Fighter, Fighter);
        Send(away, Skirmish, Bot(away, 0).Id, Bot(away, 1).Id);
        AssertRefused(away, state => state["missions"]!["missions"]![0]!["names"]![1] = "hf-k8", $"{at}[1]", "is 'hf-k8', which another bot of the trip is called too.");
        AssertRefused(away, state => state["missions"]!["missions"]![0]!["names"]![1] = "Kitty", $"{at}[1]", "is 'Kitty', and bot 2 is called 'HF-B3'.");
    }

    /// <summary>A bot that is missing is one a trip lost, or one the save has dropped.</summary>
    [Test]
    public void ABotOffTheRoster_IsRefused_UnlessTheLastTripItFlewWasLost()
    {
        const string gone = "names bots 1, and the roster does not have each of them on it.";
        var (lost, _) = Lost();
        AssertRefused(lost, state => state["missions"]!["missions"]![0]!["phase"] = "Delivered", "missions.missions[0].bots", gone);
        AssertRefused(lost, state => state["bots"]!["nextBotId"] = 0, "missions.missions[0].bots", gone);

        // A trip after the one it was lost on.
        var tree = System.Text.Json.Nodes.JsonNode.Parse(Written(lost))!;
        Edited(tree["state"]!);
        Assert.That(Load(tree.ToJsonString()).Errors.Select(e => (e.Path, e.Message)),
            Is.EqualTo(new[] { ("missions.missions[0].bots", gone), ("missions.missions[1].bots", gone) }));

        // A trip still out before the one it was lost on: its docking would look for a bot nobody has.
        tree = System.Text.Json.Nodes.JsonNode.Parse(Written(lost))!;
        Edited(tree["state"]!);
        tree["state"]!["missions"]!["missions"]![0]!["phase"] = "Inbound";
        tree["state"]!["missions"]!["missions"]![1]!["phase"] = "Lost";
        Assert.That(Load(tree.ToJsonString()).Errors.Select(e => (e.Path, e.Message)), Does.Contain(("missions.missions[0].bots", gone)));

        static void Edited(System.Text.Json.Nodes.JsonNode state)
        {
            var missions = state["missions"]!["missions"]!.AsArray();
            var again = missions[0]!.DeepClone();
            again["id"] = 2;
            again["phase"] = "Cancelled";
            missions.Add(again);
            state["missions"]!["nextMissionId"] = 2;
        }
    }

    [Test]
    public void ALostTrip_WithNobodyLost_OrNothingToLoseThemTo_IsRefused_ByPath()
    {
        var home = Engine(Fighter);
        UntilOver(home, Send(home, Skirmish, Bot(home, 0).Id));
        AssertRefused(home, state => state["missions"]!["missions"]![0]!["phase"] = "Lost",
            "missions.missions[0].phase", "is Lost, and every bot it names is on the roster.");

        var mined = Engine(Miner);
        UntilOver(mined, Send(mined, ShallowRift, Bot(mined, 0).Id));
        AssertRefused(mined, state => state["missions"]!["missions"]![0]!["phase"] = "Lost",
            "missions.missions[0].phase", "is Lost, and there is nothing at Shallow Rift to lose a crew to.");
    }

    // Repair is a refit (Decision 7).

    private static Order Ordered(SimulationEngine engine, OrderRequest request)
    {
        var plan = engine.PlanOrder(request);
        Assert.That(plan.Refusal, Is.Null, "fixture: the plan is refused");
        var result = engine.Execute(new PlaceOrder(plan));
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return engine.State.Orders.Find(((CommandAccepted)result).Order!.Value)!;
    }

    private static void Finish(SimulationEngine engine, Order order)
    {
        var ledger = new MaterialLedger(engine);
        for (var tick = 0; !order.IsFinished; tick++)
        {
            Assert.That(tick, Is.LessThan(5_000), "fixture: the refit never ended");
            ledger.Advance(1);
            Roster.AssertHolds(engine);
        }
    }

    [Test]
    public void ABrokenPart_IsReplacedByTheSameOne_ForItsMaterial_AndLeavesItsScrap()
    {
        var engine = Engine(Miner.WithBroken("tool"));
        var before = OrderEngine.InHold(engine, BasicMetals);
        var order = Ordered(engine, BotOrder.Refit(engine.Snapshot, Bot(engine, 0).Id, Miner));
        var cost = Catalog.Fitting(Laser)!.Cost.Single();
        Assert.That(engine.Snapshot.Order(order.Id)!.Jobs, Has.Count.EqualTo(1));

        Finish(engine, order);
        for (var tick = 0; tick < 200; tick++)
        {
            engine.Advance(1);
        }

        Assert.That(Bot(engine, 0).Build, Is.EqualTo(Miner));
        Assert.That(before - OrderEngine.InHold(engine, BasicMetals), Is.EqualTo(cost.Quantity));
        Assert.That(OrderEngine.InHold(engine, Catalog.Scrap!.Value), Is.EqualTo(cost.Quantity), "Basic Metals weigh what they count");
    }

    [Test]
    public void ARefitOfAnotherSocket_LeavesABrokenOneBroken()
    {
        var damaged = Miner.WithBroken("tool");
        var to = damaged.With("thruster", new FittingId("compact_thruster"));
        var engine = Engine(damaged);
        var order = Ordered(engine, BotOrder.Refit(engine.Snapshot, Bot(engine, 0).Id, to));
        Assert.That(engine.Execute(new LaunchExpedition(DockA, ShallowRift, new[] { Bot(engine, 0).Id })), Is.TypeOf<CommandRefused>(), "it is set aside");

        Finish(engine, order);

        Assert.That((Bot(engine, 0).Build, to.IsBroken()), Is.EqualTo((to, true)));
    }

    /// <summary>It would be paid for as a whole one, and be none.</summary>
    [Test]
    public void NobodyOrdersABrokenPart()
    {
        var engine = Engine(Miner.WithBroken("tool"));
        var bot = Bot(engine, 0);
        foreach (var request in new[]
                 {
                     BotOrder.New(engine.Snapshot, new BotDesign(Miner.WithBroken("power"), null)),
                     BotOrder.Refit(engine.Snapshot, bot.Id, Miner.WithBroken("power")),
                     BotOrder.Refit(engine.Snapshot, bot.Id, bot.Build.WithBroken("power")),

                     // Another part than the one that is broken there now.
                     BotOrder.Refit(engine.Snapshot, bot.Id, Miner.With("tool", Gun).WithBroken("tool")),
                 })
        {
            Assert.That(engine.PlanOrder(request).Refusal, Is.EqualTo("No factory makes a broken part."));
        }

        // Nor by a plan written by hand.
        var good = engine.PlanOrder(BotOrder.New(engine.Snapshot, new BotDesign(Miner, null)));
        var bad = good with { Request = good.Request with { Design = new BotDesign(Miner.WithBroken("power"), null) } };
        Assert.That((engine.Execute(new PlaceOrder(bad)) as CommandRefused)?.Reason, Is.EqualTo("No factory makes a broken part."));
    }

    [Test]
    public void ARepair_IsTheRefitOfEveryBrokenSocketAtOnce_AndThereIsNoneForAWholeBot()
    {
        var damaged = Miner.WithBroken("tool").WithBroken("power");
        var engine = Engine(damaged, Miner);

        var repair = BotOrder.Repair(engine.Snapshot, Bot(engine, 0).Id)!;

        Assert.That(repair, Is.EqualTo(BotOrder.Refit(engine.Snapshot, Bot(engine, 0).Id, Miner)));
        Assert.That(engine.PlanOrder(repair).Takes.Single().Asked, Is.EqualTo(90_000), "a laser and a core");
        Assert.That(BotOrder.Repair(engine.Snapshot, Bot(engine, 1).Id), Is.Null);
        Assert.That(BotOrder.Repair(engine.Snapshot, new BotId(99)), Is.Null);
        Finish(engine, Ordered(engine, repair));
        Assert.That(engine.State.Bots.Bots.Select(b => b.Build), Is.All.EqualTo(Miner));
    }

    /// <summary>A plan is priced from the build it was made of, and a trip can break more of the bot before it is placed.</summary>
    [Test]
    public void ARepairPlannedBeforeATripBrokeMore_IsRefused_ForWhatHappened()
    {
        var engine = WithABadDayAhead(Fighter, Fighter.WithBroken("defense"));
        var bot = Bot(engine, 1);
        var plan = engine.PlanOrder(BotOrder.Repair(engine.Snapshot, bot.Id)!);
        UntilOver(engine, Send(engine, Skirmish, Bot(engine, 0).Id, bot.Id));
        Assert.That(bot.Build.Sockets.Count(s => s.Broken), Is.GreaterThan(1), "fixture: nothing more broke");

        Assert.That((engine.Execute(new PlaceOrder(plan)) as CommandRefused)?.Reason, Is.EqualTo($"{bot.Name} has been damaged since this was planned."));
    }

    [Test]
    public void ARepairSaved_AtEveryStage_GoesOnTheSame()
    {
        var (engine, _) = Damaged();
        var order = Ordered(engine, BotOrder.Repair(engine.Snapshot, Bot(engine, 0).Id)!);
        var saves = new List<string> { Written(engine) };
        for (var tick = 0; !order.IsFinished; tick++)
        {
            Assert.That(tick, Is.LessThan(5_000), "fixture: the repair never ended");
            engine.Advance(1);
            saves.Add(Written(engine));
        }

        Assert.That(Bot(engine, 0).Build, Is.EqualTo(Fighter));
        foreach (var saved in saves.Where((_, i) => i % 5 == 0 || i > saves.Count - 3))
        {
            var resumed = Resumed(saved);
            resumed.Advance(engine.State.Clock.Tick - resumed.State.Clock.Tick);
            Assert.That(Written(resumed), Is.EqualTo(saves[^1]));
        }
    }

    /// <summary>The orders that fitted it are history, and are still the bot's by name once a trip has lost it.</summary>
    [Test]
    public void TheRefitOfALostBot_KeepsItsName_AndLoads()
    {
        var engine = Engine(Fighter.WithBroken("defense"));
        var id = Bot(engine, 0).Id;
        var order = Ordered(engine, BotOrder.Repair(engine.Snapshot, id)!);
        Finish(engine, order);
        UntilOver(engine, Send(engine, Nest, id));
        Assert.That(engine.State.Bots.Bots, Is.Empty, "fixture: it got away");

        Assert.That((BotOrder.Refitted(engine.Snapshot, order.Id), BotOrder.RefitTitle(engine.Snapshot, order.Id)), Is.EqualTo(((BotId?)id, "HF-K8 · REFIT")));
        Assert.That(Written(Resumed(Written(engine))), Is.EqualTo(Written(engine)));
    }
}
