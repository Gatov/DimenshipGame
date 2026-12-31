using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Missions;
using Dimenship.ShellModel.Story;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class EventNewsTests
{
    private static readonly ExecutorId DockA = new("dock_a");

    private static SimEvent Last(Vessel vessel, EventCode code) =>
        vessel.Engine.Snapshot.RecentEvents.Last(e => e.Code == code);

    /// <summary>A miner ordered as ASSEMBLE orders one, and made.</summary>
    private static void AssembleAMiner(Vessel vessel)
    {
        Assert.That(vessel.Engine.Execute(new PlaceOrder(Vessel.PlanABot(vessel.Engine, new ItemId("hauler")))), Is.InstanceOf<CommandAccepted>());
        for (var tick = 0; tick < 5_000 && vessel.Engine.Snapshot.RecentEvents.All(e => e.Code != EventCode.BotEnrolled); tick++)
            vessel.Engine.Advance(1);
    }

    private static void AdvanceUntilAllHome(Vessel vessel)
    {
        while (vessel.Engine.Snapshot.Missions.Any(m => MissionPhases.IsUnderWay(m.Phase)))
        {
            vessel.Engine.Advance(1);
        }
    }

    [Test]
    public void ALaunch_IsNewsToItsPadAlone_AndNamesThePadAndTheSite_OrTheSiteAloneOnThePadsOwnFeed()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        var launched = Last(vessel, EventCode.ExpeditionLaunched);
        var snapshot = vessel.Engine.Snapshot;

        Assert.That(EventNews.IsNews(launched), Is.False, "the log says a trip once, as it ends");
        Assert.That(EventNews.IsPadNews(launched), Is.True);
        Assert.That(EventNews.Sentence(launched, snapshot, Vessel.Catalog), Is.EqualTo("Launch Pad 1 launched to the Shallow Rift"));
        Assert.That(EventNews.Sentence(launched, snapshot, Vessel.Catalog, about: DockA), Is.EqualTo("Launched to the Shallow Rift"));
    }

    [Test]
    public void ALanding_IsNews_AndSaysTheCraftIsHome()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        AdvanceUntilAllHome(vessel);
        var returned = Last(vessel, EventCode.ExpeditionReturned);
        var snapshot = vessel.Engine.Snapshot;

        Assert.That(EventNews.IsNews(returned), Is.True);
        Assert.That(EventNews.Sentence(returned, snapshot, Vessel.Catalog), Is.EqualTo("Launch Pad 1's craft is home from the Shallow Rift"));
        Assert.That(EventNews.Sentence(returned, snapshot, Vessel.Catalog, about: DockA), Is.EqualTo("Home from the Shallow Rift"));
    }

    [Test]
    public void ACancelledTrip_IsNews_AndSaysWhereItWasNotGoing()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        var mission = vessel.Engine.Snapshot.Missions.Last().Id;
        var cancel = vessel.Engine.Execute(new CancelExpedition(mission));
        Assert.That(cancel, Is.Not.InstanceOf<CommandRefused>(), (cancel as CommandRefused)?.Reason);
        var cancelled = Last(vessel, EventCode.ExpeditionCancelled);

        Assert.That(EventNews.IsNews(cancelled), Is.True);
        Assert.That(EventNews.Sentence(cancelled, vessel.Engine.Snapshot, Vessel.Catalog), Is.EqualTo("Launch Pad 1's trip to the Shallow Rift was cancelled"));
        Assert.That(EventNews.Sentence(cancelled, vessel.Engine.Snapshot, Vessel.Catalog, about: DockA), Is.EqualTo("Trip to the Shallow Rift cancelled"));
    }

    [Test]
    public void ABuiltFacility_AndAFinishedOrder_AreNews_InWords()
    {
        // The rift beat's own history, where the pad is built, and then an order for one more bot.
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        AssembleAMiner(vessel);
        var snapshot = vessel.Engine.Snapshot;

        var built = snapshot.RecentEvents.Last(e => e.Code == EventCode.FacilityBuilt && e.Subject == "dock_a");
        Assert.That(EventNews.IsNews(built), Is.True);
        Assert.That(EventNews.Sentence(built, snapshot, Vessel.Catalog), Is.EqualTo("Launch Pad 1 is built"));

        // The bot's order is done by its own event, which names the order.
        var bot = snapshot.Orders.Single(o => o.Goal.Item.Value == "hauler").Id.Value;
        var done = snapshot.RecentEvents.Last(e => e.Code == EventCode.OrderCompleted && e.Data["order"] == bot);
        Assert.That(EventNews.IsNews(done), Is.True);
        Assert.That(EventNews.Sentence(done, snapshot, Vessel.Catalog), Is.EqualTo("Order done: ×1 Hauler"));
    }

    [Test]
    public void ABotReachingTheHangar_IsNews_ByItsName()
    {
        var vessel = new Vessel();
        AssembleAMiner(vessel);
        var snapshot = vessel.Engine.Snapshot;

        var enrolled = snapshot.RecentEvents.Single(e => e.Code == EventCode.BotEnrolled);
        Assert.That(EventNews.IsNews(enrolled), Is.True);
        Assert.That(EventNews.Sentence(enrolled, snapshot, Vessel.Catalog), Is.EqualTo("HM-K8 JOINED THE HANGAR"));
    }

    [Test]
    public void AFinishedRoomOrder_IsNews_InWords_ByItsGoal()
    {
        // The room programs' order (Task 10): its event carries the order's id and no item, so the
        // sentence reads the goal off the snapshot's orders.
        var vessel = new Vessel();
        var plan = vessel.Engine.PlanOrder(new Dimenship.Core.Orders.OrderRequest(
            new ItemAmount(new ItemId("component"), 2_000)));
        Assert.That(vessel.Engine.Execute(new PlaceOrder(plan)), Is.InstanceOf<CommandAccepted>());
        for (var tick = 0; tick < 5_000 && !vessel.Engine.Snapshot.RecentEvents.Any(e => e.Code == EventCode.OrderCompleted); tick++)
        {
            vessel.Engine.Advance(1);
        }

        var done = Last(vessel, EventCode.OrderCompleted);
        Assert.That(EventNews.IsNews(done), Is.True);
        Assert.That(EventNews.Sentence(done, vessel.Engine.Snapshot, Vessel.Catalog), Is.EqualTo("Order done: ×2 Component"));
    }

    [Test]
    public void AWeighedGoal_IsNews_InKilograms_WithoutItsGrams()
    {
        var vessel = new Vessel();
        var placed = vessel.Engine.Execute(new PlaceOrder(vessel.Engine.PlanOrder(new Dimenship.Core.Orders.OrderRequest(
            new ItemAmount(new ItemId("basic_metals"), 6_199_600)))));
        Assert.That(placed, Is.InstanceOf<CommandAccepted>(), (placed as CommandRefused)?.Reason);
        var done = new SimEvent(
            10, EventCategory.Planning, EventCode.OrderCompleted, "basic_metals",
            new Dictionary<string, long> { ["order"] = ((CommandAccepted)placed).Order!.Value.Value });

        Assert.That(
            EventNews.Sentence(done, vessel.Engine.Snapshot, Vessel.Catalog),
            Is.EqualTo("Order done: 6,199 kg Basic Metals"));
    }

    [Test]
    public void TheLawyersFlag_IsNews_AndSaysWhatHappenedInTheStory()
    {
        var flag = new SimEvent(10, EventCategory.Planning, EventCode.StoryFlagRecorded, LawyerRequest.Flag, SimEvent.NoData);
        var other = flag with { Subject = "some_later_beat" };
        var snapshot = new Vessel().Engine.Snapshot;

        Assert.That(EventNews.IsNews(flag), Is.True);
        Assert.That(EventNews.Sentence(flag, snapshot, Vessel.Catalog), Is.EqualTo("The lawyer asked for evidence"));
        Assert.That(EventNews.Sentence(other, snapshot, Vessel.Catalog), Is.EqualTo("The story moved on"));
    }

    /// <summary>
    /// A space made ready is the end of hours of bulkheads, and the slot can be built in from then
    /// on, so it is news; starting one is the press the player just made, so it is not.
    /// </summary>
    [Test]
    public void ASpaceMadeReady_IsNews_AndStartingOneIsNot()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var ready = new SimEvent(10, EventCategory.Production, EventCode.SpaceReady, "factory_b", SimEvent.NoData);
        var started = ready with
        {
            Code = EventCode.SpacePreparationStarted,
            Data = new Dictionary<string, long> { ["price"] = 6_000 },
        };

        Assert.That(EventNews.IsNews(ready), Is.True);
        Assert.That(EventNews.Sentence(ready, snapshot, Vessel.Catalog), Is.EqualTo("Factory Beta's space is ready"));
        Assert.That(EventNews.Sentence(ready, snapshot, Vessel.Catalog, about: new ExecutorId("factory_b")), Is.EqualTo("Space ready"));
        Assert.That(EventNews.IsNews(started), Is.False);
        Assert.That(EventNews.Sentence(started, snapshot, Vessel.Catalog), Is.Null);
    }

    [Test]
    public void RoutineWork_IsNotNews()
    {
        // A vessel running its standing orders: the extractor's runs and the belt's hauls are the
        // log's business, and the card that counted them read "76 NEW" through a quiet demo.
        var vessel = new Vessel();
        vessel.Engine.Advance(300);
        var routine = vessel.Engine.Snapshot.RecentEvents
            .Where(e => e.Code is EventCode.RunStarted or EventCode.RunCompleted or EventCode.TransferStarted
                or EventCode.TransferCompleted or EventCode.TaskCompleted)
            .ToList();

        Assert.That(routine, Is.Not.Empty, "the vessel did some routine work to judge");
        Assert.That(routine.Where(EventNews.IsNews), Is.Empty);
    }

    [Test]
    public void EveryNewsEvent_OnTheRiftTrip_HasASentence()
    {
        // A news event with no words would put an empty line on the card in front of an audience.
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        AdvanceUntilAllHome(vessel);
        var snapshot = vessel.Engine.Snapshot;

        foreach (var e in snapshot.RecentEvents.Where(EventNews.IsNews))
        {
            Assert.That(EventNews.Sentence(e, snapshot, Vessel.Catalog), Is.Not.Null.And.Not.Empty, $"{e.Code} {e.Subject}");
        }
    }

    /// <summary>
    /// What the computer found and what became of it with nobody sent are both news, since neither is anything the player has just pressed. Each names
    /// the site with its article, as a trip's line does.
    /// </summary>
    [Test]
    public void AFind_AndCoordinatesGoneObsolete_AreNews_AndNameTheSite()
    {
        var vessel = new Vessel();
        Assert.That(vessel.Engine.Execute(new StartScan()), Is.InstanceOf<CommandAccepted>());
        vessel.Engine.Advance(300);
        Assert.That(Told(EventCode.SiteFound), Is.EqualTo("Central Computing found the Ship Wreck"));

        vessel.Engine.Advance(14_400);
        Assert.That(Told(EventCode.LocationObsolete), Is.EqualTo("The coordinates of the Ship Wreck are obsolete"));

        string? Told(EventCode code)
        {
            var e = Last(vessel, code);
            Assert.That(EventNews.IsNews(e), Is.True, $"{code}");
            return EventNews.Sentence(e, vessel.Engine.Snapshot, Vessel.Catalog);
        }
    }

    /// <summary>A refit's goal is one unit of the frame, as a new bot's is, and "Order done: ×1 Hauler" said a bot was made.</summary>
    [Test]
    public void ARefitDone_NamesItsBot_AndANewBotIsStillAnOrderDone()
    {
        var vessel = new Vessel();
        vessel.Put(vessel.Engine.State.Vessel.Hold, new ItemId("basic_metals"), 5_000_000);
        vessel.PutInHangar(Runs.MinerBuild);
        vessel.Engine.Advance(1);
        var bot = vessel.Engine.Snapshot.Bots.Single();

        Finish(BotOrder.Refit(vessel.Engine.Snapshot, bot.Id, Runs.MinerBuild.With("thruster", new FittingId("compact_thruster"))));
        Assert.That(Told(), Is.EqualTo($"{bot.Name} was refitted"));

        Finish(BotOrder.New(vessel.Engine.Snapshot, new BotDesign(Runs.MinerBuild, null)));
        Assert.That(Told(), Is.EqualTo("Order done: ×1 Hauler"));

        string? Told() => EventNews.Sentence(Last(vessel, EventCode.OrderCompleted), vessel.Engine.Snapshot, Vessel.Catalog);

        void Finish(OrderRequest request)
        {
            var placed = vessel.Engine.Execute(new PlaceOrder(vessel.Engine.PlanOrder(request)));
            Assert.That(placed, Is.InstanceOf<CommandAccepted>(), (placed as CommandRefused)?.Reason);
            for (var tick = 0; vessel.Engine.Snapshot.Order(((CommandAccepted)placed).Order!.Value) is { State: OrderState.Active }; tick++)
            {
                Assert.That(tick, Is.LessThan(5_000), "fixture: never done");
                vessel.Engine.Advance(1);
            }
        }
    }
}
