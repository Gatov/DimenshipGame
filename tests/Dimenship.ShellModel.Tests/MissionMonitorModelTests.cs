using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class MissionMonitorModelTests
{
    private static readonly ExecutorId DockA = new("dock_a");
    private static readonly ExecutorId DockB = new("dock_b");

    private static MissionMonitorModel NewModel() =>
        new(LaunchPads.Of(new Vessel().Engine.Snapshot));

    /// <summary>Ticks until every craft is home, watched the way a mounted panel watches: one observation per tick.</summary>
    private static void AdvanceUntilAllHome(Vessel vessel, MissionMonitorModel model)
    {
        while (vessel.Engine.Snapshot.Missions.Any(m => MissionPhases.IsUnderWay(m.Phase)))
        {
            vessel.Engine.Advance(1);
            model.Observe(vessel.Engine.Snapshot);
        }
    }

    private static FeedAttention AttentionOf(MissionMonitorModel model, ExecutorId pad) =>
        model.Feeds.Single(f => f.Key == new FeedKey(pad)).Attention;

    [Test]
    public void OnANewVessel_ThereIsOnlyTheEventsFeed_AndItIsFeatured()
    {
        var vessel = new Vessel();
        var model = NewModel();

        model.Observe(vessel.Engine.Snapshot);

        Assert.That(model.Feeds.Select(f => f.Key), Is.EqualTo(new[] { FeedKey.Events }));
        Assert.That(model.Featured, Is.EqualTo(FeedKey.Events));
        Assert.That(model.FeaturedChosen, Is.False);
    }

    /// <summary>The news among the events emitted after the first <paramref name="since"/>, read off the snapshot's recent events.</summary>
    private static List<SimEvent> NewsSince(WorldSnapshot snapshot, long since)
    {
        var firstIndex = snapshot.TotalEventsEmitted - snapshot.RecentEvents.Count;
        return snapshot.RecentEvents
            .Where((e, i) => firstIndex + i >= since && EventNews.IsNews(e))
            .ToList();
    }

    [Test]
    public void UnseenEvents_CountTheNewsSinceTheLastLookAtTheLog_AndClearWhenTheLogIsChosen()
    {
        var vessel = new Vessel();
        vessel.Engine.Advance(5);
        var model = NewModel();

        model.Observe(vessel.Engine.Snapshot);
        Assert.That(model.UnseenEvents, Is.Zero, "history from before the monitor looked is not news");
        var lastSeen = vessel.Engine.Snapshot.TotalEventsEmitted;

        // The launch takes the main space from the log, so from here on the log is a card and counts.
        // Getting to the rift beat builds the pad and orders a bot, so there is news before the launch.
        Missions.LaunchFromDockA(vessel);
        model.Observe(vessel.Engine.Snapshot);
        Assert.That(model.Featured, Is.EqualTo(new FeedKey(DockA)));
        Assert.That(model.UnseenEvents, Is.EqualTo(NewsSince(vessel.Engine.Snapshot, lastSeen).Count));
        Assert.That(model.UnseenEvents, Is.Positive);

        model.Choose(FeedKey.Events);
        Assert.That(model.UnseenEvents, Is.Zero, "featuring the log is seeing it");
        lastSeen = vessel.Engine.Snapshot.TotalEventsEmitted;

        model.Choose(new FeedKey(DockA));
        AdvanceUntilAllHome(vessel, model);
        Assert.That(model.UnseenEvents, Is.EqualTo(NewsSince(vessel.Engine.Snapshot, lastSeen).Count));
        Assert.That(model.UnseenEvents, Is.Positive, "a landing is news, counted while the log is a card");
        Assert.That(model.UnseenEvents, Is.LessThan(vessel.Engine.Snapshot.TotalEventsEmitted - lastSeen),
            "the extractor's runs and the belts' hauls during the trip are not news");
    }

    [Test]
    public void LatestNews_IsTheLastNewsEvent_AndOutlivesTheRoutineWorkAfterIt()
    {
        var vessel = new Vessel();
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);

        Missions.LaunchFromDockA(vessel);
        model.Observe(vessel.Engine.Snapshot);
        Assert.That(model.LatestNews?.Code, Is.Not.Null.And.Not.EqualTo(EventCode.ExpeditionLaunched), "a launch is not the log's news");

        AdvanceUntilAllHome(vessel, model);
        Assert.That(model.LatestNews?.Code, Is.EqualTo(EventCode.ExpeditionReturned));

        // Long after, with only routine work since, the card still has the landing to show.
        for (var i = 0; i < 600; i++)
        {
            vessel.Engine.Advance(1);
            model.Observe(vessel.Engine.Snapshot);
        }

        Assert.That(model.LatestNews?.Code, Is.EqualTo(EventCode.ExpeditionReturned));
    }

    [Test]
    public void UnseenEvents_LiveWithTheModel_SoASecondReaderSeesTheSameCount()
    {
        // The panel is freed on every switch and reads the parked model on its next mount: what it
        // shows then must be the model's count, not a count restarted by the remount.
        var vessel = new Vessel();
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);
        Missions.LaunchFromDockA(vessel);
        model.Observe(vessel.Engine.Snapshot);
        var before = model.UnseenEvents;

        model.Observe(vessel.Engine.Snapshot);

        Assert.That(before, Is.Positive);
        Assert.That(model.UnseenEvents, Is.EqualTo(before), "observing the same snapshot again changes nothing");
    }

    [Test]
    public void LaunchPads_OfTheShippedVessel_AreDockAThenDockB()
    {
        Assert.That(LaunchPads.Of(new Vessel().Engine.Snapshot), Is.EqualTo(new[] { DockA, DockB }));
    }

    [Test]
    public void ALaunch_AddsThePadsFeed_BeforeTheEventsFeed_AndFeaturesIt()
    {
        var vessel = new Vessel();
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);

        Missions.LaunchFromDockA(vessel);
        model.Observe(vessel.Engine.Snapshot);

        Assert.That(model.Feeds.Select(f => f.Key), Is.EqualTo(new[] { new FeedKey(DockA), FeedKey.Events }));
        Assert.That(model.Featured, Is.EqualTo(new FeedKey(DockA)));
        Assert.That(model.FeaturedChosen, Is.False, "the monitor's own featuring is not the player's choice");
        Assert.That(model.Feeds[0].Mission, Is.Not.Null);
        Assert.That(model.Feeds[1].Mission, Is.Null);
    }

    [Test]
    public void ALaunch_DoesNotTakeTheMainSpace_FromAnEventsFeedThePlayerChose()
    {
        var vessel = new Vessel();
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);
        model.Choose(FeedKey.Events);

        Missions.LaunchFromDockA(vessel);
        model.Observe(vessel.Engine.Snapshot);

        Assert.That(model.Featured, Is.EqualTo(FeedKey.Events));
        Assert.That(model.FeaturedChosen, Is.True);
        Assert.That(AttentionOf(model, DockA), Is.EqualTo(FeedAttention.News),
            "a launch kept as a card asks with its mark instead (spec Decision 6)");
    }

    [Test]
    public void ALaunchKeptAsACard_StopsBeingNews_OnceFeatured()
    {
        var vessel = new Vessel();
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);
        model.Choose(FeedKey.Events);
        Missions.LaunchFromDockA(vessel);
        model.Observe(vessel.Engine.Snapshot);

        model.Choose(new FeedKey(DockA));
        model.Choose(FeedKey.Events);

        Assert.That(AttentionOf(model, DockA), Is.EqualTo(FeedAttention.None), "seen once, it is no longer news");
    }

    [Test]
    public void AfterWatchingATripLand_ChoosingEvents_LetsTheNextLaunchTakeTheMainSpace()
    {
        var vessel = new Vessel(Vessel.ReadyHull);
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);
        Missions.LaunchFromDockA(vessel);
        model.Observe(vessel.Engine.Snapshot);
        AdvanceUntilAllHome(vessel, model);

        model.Choose(FeedKey.Events);
        Assert.That(model.FeaturedChosen, Is.False, "leaving a landing already seen is giving the space back");

        Missions.LaunchFromDockB(vessel);
        model.Observe(vessel.Engine.Snapshot);

        Assert.That(model.Featured, Is.EqualTo(new FeedKey(DockB)));
    }

    [Test]
    public void ChoosingEventsMidTrip_KeepsTheNextLaunchACard_MarkedNews()
    {
        var vessel = new Vessel(Vessel.ReadyHull);
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);
        Missions.LaunchFromDockA(vessel);
        model.Observe(vessel.Engine.Snapshot);
        vessel.Engine.Advance(1);
        model.Observe(vessel.Engine.Snapshot);

        model.Choose(FeedKey.Events);
        Assert.That(model.FeaturedChosen, Is.True, "leaving a trip still under way is a choice");

        Missions.LaunchFromDockB(vessel);
        model.Observe(vessel.Engine.Snapshot);

        Assert.That(model.Featured, Is.EqualTo(FeedKey.Events));
        Assert.That(AttentionOf(model, DockB), Is.EqualTo(FeedAttention.News));
    }

    [Test]
    public void ALaunch_NeverSwapsOutAWatchedMission()
    {
        var vessel = new Vessel(Vessel.ReadyHull);
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);
        Missions.LaunchFromDockA(vessel);
        model.Observe(vessel.Engine.Snapshot);
        model.Choose(new FeedKey(DockA));

        Missions.LaunchFromDockB(vessel);
        model.Observe(vessel.Engine.Snapshot);

        Assert.That(model.Featured, Is.EqualTo(new FeedKey(DockA)));
        Assert.That(model.Feeds.Select(f => f.Key), Is.EqualTo(new[] { new FeedKey(DockA), new FeedKey(DockB), FeedKey.Events }));
    }

    [Test]
    public void ALaunch_NeverSwapsOutAWatchedMission_EvenOneTheMonitorFeaturedItself()
    {
        var vessel = new Vessel();
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);
        Missions.LaunchFromDockA(vessel);
        model.Observe(vessel.Engine.Snapshot);

        Missions.LaunchFromDockB(vessel);
        model.Observe(vessel.Engine.Snapshot);

        Assert.That(model.Featured, Is.EqualTo(new FeedKey(DockA)));
    }

    [Test]
    public void AMissionThatLandsWhileFeatured_KeepsItsFeed_UntilThePlayerMovesAway()
    {
        var vessel = new Vessel();
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);
        Missions.LaunchFromDockA(vessel);
        model.Observe(vessel.Engine.Snapshot);

        AdvanceUntilAllHome(vessel, model);

        Assert.That(vessel.Engine.Snapshot.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(model.Feeds.Select(f => f.Key), Is.EqualTo(new[] { new FeedKey(DockA), FeedKey.Events }));
        Assert.That(model.Feeds[0].Mission!.Phase, Is.EqualTo(MissionPhase.Delivered));

        model.Choose(FeedKey.Events);

        Assert.That(model.Feeds.Select(f => f.Key), Is.EqualTo(new[] { FeedKey.Events }));
    }

    [Test]
    public void AMissionThatLandsUnwatched_ShowsNews_UntilFeatured()
    {
        var vessel = new Vessel();
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);
        model.Choose(FeedKey.Events);
        Missions.LaunchFromDockA(vessel);
        model.Observe(vessel.Engine.Snapshot);

        AdvanceUntilAllHome(vessel, model);

        Assert.That(AttentionOf(model, DockA), Is.EqualTo(FeedAttention.News));

        model.Choose(new FeedKey(DockA));
        model.Observe(vessel.Engine.Snapshot);

        Assert.That(AttentionOf(model, DockA), Is.EqualTo(FeedAttention.None));

        model.Choose(FeedKey.Events);

        Assert.That(model.Feeds.Select(f => f.Key), Is.EqualTo(new[] { FeedKey.Events }));
    }

    [Test]
    public void AMissionThatLandsWhileThePanelWasUnmounted_IsNewsOnTheNextMount_AndDoesNotTakeTheMainSpace()
    {
        var vessel = new Vessel();
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);
        Missions.LaunchFromDockA(vessel);
        Missions.AdvanceUntilAllHome(vessel.Engine);

        model.Observe(vessel.Engine.Snapshot);

        Assert.That(model.Featured, Is.EqualTo(FeedKey.Events));
        Assert.That(AttentionOf(model, DockA), Is.EqualTo(FeedAttention.News));
    }

    [Test]
    public void MissionsFinishedBeforeTheFirstObservation_AreSeen()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        Missions.AdvanceUntilAllHome(vessel.Engine);
        var model = NewModel();

        model.Observe(vessel.Engine.Snapshot);

        Assert.That(model.Feeds.Select(f => f.Key), Is.EqualTo(new[] { FeedKey.Events }));
        Assert.That(model.Featured, Is.EqualTo(FeedKey.Events));
    }

    /// <summary>
    /// Launch Pad 2 opens as bare hull, and a pad whose space is not ready
    /// is not one the Missions panel lists (unfinished vessel spec, Decision 8). No play can launch
    /// from such a pad, so the feed's side is shown by editing the snapshot: Launch Pad 1's craft is
    /// away, and its space is read as still being prepared.
    /// </summary>
    [Test]
    public void APadWithNoSpace_HasNoFeed_UntilItsSpaceIsReady()
    {
        var vessel = new Vessel();
        var pads = LaunchPads.Of(new Vessel().Engine.Snapshot);
        var model = new MissionMonitorModel(pads);
        Assert.That(LaunchPads.Ready(pads, vessel.Engine.Snapshot), Is.EqualTo(new[] { DockA }),
            "Launch Pad 2 is bare hull");

        vessel.Commission(DockA);
        vessel.PutInHangar(new ItemId("hauler"));
        var launch = vessel.Engine.Execute(Launches.Of(vessel.Engine, DockA, Missions.Rift));
        Assert.That(launch, Is.InstanceOf<CommandAccepted>(), (launch as CommandRefused)?.Reason);
        var away = vessel.Engine.Snapshot;
        var unready = away with
        {
            Executors = away.Executors
                .Select(e => e.Id == DockA ? e with { Space = new SpaceReading(SpaceState.Preparing, 6_000, 2_000, 4_000) } : e)
                .ToList(),
        };

        model.Observe(unready);
        Assert.That(LaunchPads.Ready(pads, unready), Is.Empty);
        Assert.That(model.Feeds.Select(f => f.Key), Is.EqualTo(new[] { FeedKey.Events }));
        model.Select(DockA);
        Assert.That(model.Featured, Is.EqualTo(FeedKey.Events), "a pad with no feed cannot be featured");

        model.Observe(away);
        Assert.That(model.Feeds.Select(f => f.Key), Is.EqualTo(new[] { new FeedKey(DockA), FeedKey.Events }));
    }

    [Test]
    public void SelectingAPadWithNoFeed_ChangesNothing()
    {
        var vessel = new Vessel();
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);

        model.Select(DockB);

        Assert.That(model.Featured, Is.EqualTo(FeedKey.Events));
        Assert.That(model.FeaturedChosen, Is.False);
    }

    [Test]
    public void SelectingAPadWithAFeed_FeaturesItAsChosen()
    {
        var vessel = new Vessel();
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);
        model.Choose(FeedKey.Events);
        Missions.LaunchFromDockA(vessel);
        model.Observe(vessel.Engine.Snapshot);

        model.Select(DockA);

        Assert.That(model.Featured, Is.EqualTo(new FeedKey(DockA)));
        Assert.That(model.FeaturedChosen, Is.True);
    }

    /// <summary>
    /// A return that did not fit reads Unloading on tick after tick. The kernel does not do that on
    /// the shipped vessel (a launch is refused unless the cargo will fit), so the snapshot is
    /// edited: the one craft's phase is set and the tick moved on.
    /// </summary>
    [Test]
    public void ACraftSeenUnloadingAtTwoTicks_ShowsWaiting_ButAtOneTickDoesNot()
    {
        var vessel = new Vessel();
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);
        model.Choose(FeedKey.Events);
        Missions.LaunchFromDockA(vessel);
        var unloading = vessel.Engine.Snapshot with
        {
            Missions = vessel.Engine.Snapshot.Missions.Select(m => m with { Phase = MissionPhase.Unloading }).ToList(),
        };

        model.Observe(unloading);
        model.Observe(unloading);
        Assert.That(AttentionOf(model, DockA), Is.EqualTo(FeedAttention.News),
            "one tick looked at twice is one look, so the card is still only the unwatched launch");

        model.Observe(unloading with { Tick = unloading.Tick + 1 });
        Assert.That(AttentionOf(model, DockA), Is.EqualTo(FeedAttention.Waiting));
    }

    [Test]
    public void ALostCraft_ShowsTrouble_UntilFeatured()
    {
        var vessel = new Vessel();
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);
        model.Choose(FeedKey.Events);
        Missions.LaunchFromDockA(vessel);
        model.Observe(vessel.Engine.Snapshot);

        model.Observe(vessel.Engine.Snapshot with
        {
            Missions = vessel.Engine.Snapshot.Missions.Select(m => m with { Phase = MissionPhase.Lost }).ToList(),
        });

        Assert.That(AttentionOf(model, DockA), Is.EqualTo(FeedAttention.Trouble));
    }

    // The trip's report (mining bot programs spec, Decision 6).

    private static MissionState RiftTrip(MissionPhase phase, int bots) =>
        new(new MissionId(1), Runs.RiftId, DockA, MissionKind.Mining, phase, 0, null,
            new[] { new ItemAmount(Runs.Miner, bots * 1_000L) }, Enumerable.Range(1, bots).ToList(), new StorageId("dock_a_hold"),
            SiteWork.Of(Runs.Rift, Runs.Of(bots)), Runs.Of(bots))
        {
            Bots = Enumerable.Range(1, bots).Select(id => new BotId(id)).ToList(),
        };

    /// <summary>A vessel with that many miners, which <see cref="RiftTrip"/>'s crew are.</summary>
    private static WorldSnapshot Crewed(int bots)
    {
        var vessel = new Vessel();
        for (var i = 0; i < bots; i++)
            vessel.PutInHangar(Runs.Miner);
        vessel.Engine.Advance(1);
        return vessel.Engine.Snapshot;
    }

    [TestCase(MissionPhase.Preparing)]
    [TestCase(MissionPhase.Outbound)]
    [TestCase(MissionPhase.Working)]
    [TestCase(MissionPhase.Inbound)]
    [TestCase(MissionPhase.Unloading)]
    public void TheReport_IsEmpty_WhileTheCraftIsAway(MissionPhase phase)
    {
        Assert.That(MissionMonitorModel.ReportOf(RiftTrip(phase, 2), Crewed(2), Vessel.Catalog), Is.Empty);
    }

    [Test]
    public void AReportLine_NamesTheBot_WhereItSaidItsBay()
    {
        Assert.That(MissionMonitorModel.ReportOf(RiftTrip(MissionPhase.Delivered, 2), Crewed(2), Vessel.Catalog), Is.EqualTo(new[]
        {
            "HM-K8 FOUND ROCK 1 GONE: HM-B3 HAD CUT IT",
            "HM-B3 FOUND ROCK 3 GONE: HM-K8 HAD CUT IT",
            "HM-K8 FOUND ROCK 4 GONE: HM-B3 HAD CUT IT",
            "THE HOLD IS FULL",
        }));
    }

    /// <summary>The trip's length beside the last one's with as many bots (demo teaches the miners spec, Decision 4).</summary>
    [Test]
    public void ALandedTrip_IsComparedWithTheLastOneWithAsManyBots()
    {
        MissionState Trip(long id, long departed, int bots, ulong seed, MissionPhase phase = MissionPhase.Delivered) =>
            RiftTrip(phase, bots) with
            {
                Id = new MissionId(id), DepartedAtTick = departed, Run = Runs.Of(bots, seed: seed),
                Work = SiteWork.Of(Runs.Rift, Runs.Of(bots, seed: seed)),
            };
        string Length(MissionState trip) => TripClock.Text(TripClock.TripLength(Runs.Rift, trip.Work!));
        var older = Trip(1, 100, 2, 3);
        var last = Trip(2, 500, 2, 4);
        var alone = Trip(3, 900, 1, 5);
        var away = Trip(4, 1_000, 2, 6, MissionPhase.Working);
        var home = Trip(5, 1_300, 2, 7);
        var missions = new[] { older, last, alone, away, home };

        Assert.That(MissionMonitorModel.Compared(home, Runs.Rift, missions), Is.EqualTo($"HOME IN {Length(home)}. LAST TRIP WITH 2 BOTS: {Length(last)}"));
        Assert.That(MissionMonitorModel.Compared(older, Runs.Rift, missions), Is.Null, "the first with two bots");
        Assert.That(MissionMonitorModel.Compared(alone, Runs.Rift, missions), Is.Null, "the only one with one bot");
        Assert.That(MissionMonitorModel.Compared(home with { Phase = MissionPhase.Inbound }, Runs.Rift, missions), Is.Null, "not home yet");
    }

    /// <summary>The panel shows this list as it is, so what stands first in it is settled here and not in the view.</summary>
    [Test]
    public void ALiveFeedsReport_IsLedByTheComparison_WhereThereIsOne()
    {
        var home = RiftTrip(MissionPhase.Delivered, 2) with { Id = new MissionId(2), DepartedAtTick = 500 };
        var first = Crewed(2) with { Missions = new[] { home } };
        var second = first with { Missions = new[] { RiftTrip(MissionPhase.Delivered, 2), home } };
        var report = MissionMonitorModel.ReportOf(home, first, Vessel.Catalog);
        Assert.That(report, Is.Not.Empty, "fixture");

        Assert.That(MissionMonitorModel.LiveReportOf(home, first, Vessel.Catalog), Is.EqualTo(report), "no trip before it");
        Assert.That(MissionMonitorModel.LiveReportOf(home, second, Vessel.Catalog),
            Is.EqualTo(report.Prepend(MissionMonitorModel.Compared(home, Runs.Rift, second.Missions)!)));
        Assert.That(MissionMonitorModel.LanesOf(home, Runs.Rift, second, Vessel.Catalog)!.Report.Select(line => line.Text), Is.EqualTo(report), "a replay's has none");
        Assert.That(MissionMonitorModel.LiveReportOf(home with { Phase = MissionPhase.Inbound }, second, Vessel.Catalog), Is.Empty, "not home yet");
        Assert.That(MissionMonitorModel.LiveReportOf(home with { Site = new StratumId("gone") }, second, Vessel.Catalog), Is.EqualTo(report), "a site the content no longer has");
    }

    [Test]
    public void APadsTicker_SaysTheLatestNewsAboutThatPad_ItsLaunchIncluded()
    {
        SimEvent Event(long tick, EventCode code, ExecutorId subject) => new(tick, EventCategory.Logistics, code, subject.Value, SimEvent.NoData);
        var built = Event(1, EventCode.FacilityBuilt, DockA);
        var launched = Event(2, EventCode.ExpeditionLaunched, DockA);
        var snapshot = new Vessel().Engine.Snapshot with
        {
            RecentEvents = new[] { built, launched, Event(3, EventCode.RunStarted, DockA), Event(4, EventCode.ExpeditionReturned, DockB) },
        };

        Assert.That(MissionMonitorModel.LatestNaming(snapshot, DockA), Is.SameAs(launched), "a run is not news, and the landing is another pad's");
        Assert.That(MissionMonitorModel.LatestNaming(snapshot with { RecentEvents = new[] { launched, built } }, DockA), Is.SameAs(built), "the last listed");
        Assert.That(MissionMonitorModel.LatestNaming(snapshot with { RecentEvents = new[] { launched } }, DockB), Is.Null);
    }

    [Test]
    public void ATripWithNoRun_HasNoReport()
    {
        Assert.That(MissionMonitorModel.ReportOf(RiftTrip(MissionPhase.Delivered, 1) with { Run = null }, Crewed(1), Vessel.Catalog), Is.Empty);
    }

    /// <summary>A vessel whose first Rift trip is home, that trip, and a monitor on its log.</summary>
    private static (Vessel Vessel, MissionMonitorModel Model, MissionState Home) AfterATrip()
    {
        var vessel = new Vessel(Vessel.ReadyHull);
        var home = Missions.HomeFromTheRift(vessel);
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);
        return (vessel, model, home);
    }

    private static MissionReplay OpenReplay(MissionMonitorModel model, MissionState home, Vessel vessel)
    {
        model.Open(home, Vessel.Catalog, vessel.Engine.Snapshot);
        Assert.That(model.Replay, Is.Not.Null);
        Assert.That(model.OnScreen, Is.Null, "the featured feed is under it");
        return model.Replay!;
    }

    [Test]
    public void OpeningATripStillAway_FeaturesItsPad_AndOneCalledBack_ChangesNothing()
    {
        var (vessel, model, home) = AfterATrip();
        Missions.LaunchFromDockB(vessel);
        var away = vessel.Engine.Snapshot.Missions[^1];
        var replay = OpenReplay(model, home, vessel);
        model.Observe(vessel.Engine.Snapshot);

        model.Open(away with { Phase = MissionPhase.Cancelled }, Vessel.Catalog, vessel.Engine.Snapshot);
        Assert.That(model.Replay, Is.SameAs(replay));

        model.Open(away, Vessel.Catalog, vessel.Engine.Snapshot);
        Assert.That(model.Replay, Is.Null);
        Assert.That(model.OnScreen, Is.EqualTo(new FeedKey(DockB)));
    }

    [Test]
    public void ALaunchDuringAReplay_WaitsAsACard_AndTakesNothing()
    {
        var (vessel, model, home) = AfterATrip();
        var replay = OpenReplay(model, home, vessel);

        Missions.LaunchFromDockB(vessel);
        model.Observe(vessel.Engine.Snapshot);

        Assert.That(model.Replay, Is.SameAs(replay));
        Assert.That(model.Featured, Is.EqualTo(FeedKey.Events));
        Assert.That(model.FeaturedUnderWay, Is.False);
        Assert.That(AttentionOf(model, DockB), Is.EqualTo(FeedAttention.News));

        model.CloseReplay();

        Assert.That(model.Replay, Is.Null);
        Assert.That(model.Featured, Is.EqualTo(FeedKey.Events));
        Assert.That(AttentionOf(model, DockB), Is.EqualTo(FeedAttention.News), "the launch still asks for a look");
    }

    [Test]
    public void NewsBehindAReplay_IsUnseenUntilTheReplayClosesOnTheLog()
    {
        var (vessel, model, home) = AfterATrip();
        OpenReplay(model, home, vessel);
        Missions.LaunchFromDockB(vessel);
        AdvanceUntilAllHome(vessel, model);

        Assert.That(model.Featured, Is.EqualTo(FeedKey.Events));
        Assert.That(model.UnseenEvents, Is.Positive, "the log is what CLOSE goes back to, and is not on screen");

        model.CloseReplay();

        Assert.That(model.UnseenEvents, Is.Zero);
    }

    [Test]
    public void ALandingBehindAReplay_IsNewsUntilTheReplayCloses()
    {
        var (vessel, model, home) = AfterATrip();
        Missions.LaunchFromDockB(vessel);
        model.Observe(vessel.Engine.Snapshot);
        Assert.That(model.Featured, Is.EqualTo(new FeedKey(DockB)));
        Assert.That(model.FeaturedUnderWay, Is.True);

        var replay = OpenReplay(model, home, vessel);
        Assert.That(model.FeaturedUnderWay, Is.False, "the trip is not on screen");
        AdvanceUntilAllHome(vessel, model);

        Assert.That(model.Replay, Is.SameAs(replay));
        Assert.That(AttentionOf(model, DockB), Is.EqualTo(FeedAttention.News));

        model.CloseReplay();
        Assert.That(model.Featured, Is.EqualTo(new FeedKey(DockB)));
        Assert.That(AttentionOf(model, DockB), Is.EqualTo(FeedAttention.None));
    }

    [Test]
    public void FeaturingAFeed_ClosesTheReplay_AndSelectingAPadWithNone_DoesNot()
    {
        var (vessel, model, home) = AfterATrip();
        var replay = OpenReplay(model, home, vessel);

        model.Select(DockB);
        Assert.That(model.Replay, Is.SameAs(replay), "a pad with no trip has no feed to put in its place");

        model.Choose(FeedKey.Events);
        Assert.That(model.Replay, Is.Null);

        OpenReplay(model, home, vessel);
        Missions.LaunchFromDockB(vessel);
        model.Observe(vessel.Engine.Snapshot);
        model.Select(DockB);
        Assert.That(model.Replay, Is.Null);
        Assert.That(model.Featured, Is.EqualTo(new FeedKey(DockB)));
    }

    /// <summary>The trip that is home, flown again by copies of the crew it flew with (trip simulation spec, Decision 9).</summary>
    private static SimulatedTrip Simulated(Vessel vessel)
    {
        var field = PastFields.Of(vessel.Engine.Snapshot, Vessel.Catalog)[0];
        return SimulatedTrip.Fly(field, SimulatedTrip.AsFlown(field), Vessel.Catalog);
    }

    [Test]
    public void ASimulation_HoldsTheMainSpaceAsAReplayDoes()
    {
        var (vessel, model, _) = AfterATrip();
        var trip = Simulated(vessel);

        Assert.That(model.Simulation, Is.Null);

        model.OpenSimulation(trip, vessel.Engine.Snapshot, Vessel.Catalog);

        Assert.That(model.Simulation, Is.SameAs(trip));
        Assert.That(model.Replay!.Mission.Id, Is.EqualTo(SimulatedTrip.Id), "it plays the copies' trip, which is no mission of the world's");
        Assert.That(model.Replay.Mission.Run, Is.EqualTo(trip.Run));
        Assert.That(model.OnScreen, Is.Null, "the featured feed is under it");
    }

    [Test]
    public void FeaturingAFeed_ClosesASimulation()
    {
        var (vessel, model, _) = AfterATrip();
        model.OpenSimulation(Simulated(vessel), vessel.Engine.Snapshot, Vessel.Catalog);

        model.Choose(FeedKey.Events);

        Assert.That((model.Simulation, model.Replay), Is.EqualTo(((SimulatedTrip?)null, (MissionReplay?)null)));
        Assert.That(model.OnScreen, Is.EqualTo(FeedKey.Events));
    }

    /// <summary>A replay left marked as a simulation would play a real trip under the word SIMULATION.</summary>
    [Test]
    public void OpeningATripsReplay_ClosesASimulation()
    {
        var (vessel, model, home) = AfterATrip();
        model.OpenSimulation(Simulated(vessel), vessel.Engine.Snapshot, Vessel.Catalog);

        model.Open(home with { Phase = MissionPhase.Cancelled }, Vessel.Catalog, vessel.Engine.Snapshot);
        Assert.That(model.Simulation, Is.Not.Null, "a trip with nothing to show changes nothing");

        model.Open(home, Vessel.Catalog, vessel.Engine.Snapshot);

        Assert.That(model.Simulation, Is.Null);
        Assert.That(model.Replay!.Mission.Id, Is.EqualTo(home.Id));
    }

    [Test]
    public void Close_ClosesASimulation()
    {
        var (vessel, model, _) = AfterATrip();
        model.OpenSimulation(Simulated(vessel), vessel.Engine.Snapshot, Vessel.Catalog);

        model.CloseReplay();

        Assert.That((model.Simulation, model.Replay), Is.EqualTo(((SimulatedTrip?)null, (MissionReplay?)null)));
    }

    [Test]
    public void ARealReplay_IsNoSimulation()
    {
        var (vessel, model, home) = AfterATrip();

        OpenReplay(model, home, vessel);

        Assert.That(model.Simulation, Is.Null);
    }

    [Test]
    public void ASecondSimulation_TakesTheFirstsPlace()
    {
        var (vessel, model, _) = AfterATrip();
        model.OpenSimulation(Simulated(vessel), vessel.Engine.Snapshot, Vessel.Catalog);
        var first = model.Replay;
        var second = Simulated(vessel);

        model.OpenSimulation(second, vessel.Engine.Snapshot, Vessel.Catalog);

        Assert.That(model.Simulation, Is.SameAs(second));
        Assert.That(model.Replay, Is.Not.SameAs(first), "from its launch again");
    }

    /// <summary>
    /// The lanes are the model's, made with the replay and named once: a view that made its own could pair a replay
    /// with another trip's lanes, and would name the bots again on every mount.
    /// </summary>
    [Test]
    public void AReplayOpens_WithItsTripsLanes_AndKeepsThemWhateverTheMoment()
    {
        var (vessel, model, home) = AfterATrip();
        var snapshot = vessel.Engine.Snapshot;
        Assert.That(model.Lanes, Is.Null);

        var replay = OpenReplay(model, home, vessel);
        var lanes = model.Lanes;

        Assert.That(lanes, Is.Not.Null);
        Assert.That(lanes!.Report.Select(line => line.Text), Is.EqualTo(MissionMonitorModel.ReportOf(home, snapshot, Vessel.Catalog)));
        Assert.That(lanes.Length, Is.EqualTo(replay.Length));

        replay.Seek(500);
        Assert.That(replay.Mission.Phase, Is.EqualTo(MissionPhase.Working), "fixture: mid-flight on screen, where the trip shown has no lanes");
        Assert.That(model.Lanes, Is.SameAs(lanes), "the lanes are the whole trip's");

        model.CloseReplay();
        Assert.That(model.Lanes, Is.Null);
    }

    [Test]
    public void ASimulationOpens_WithItsOwnLanes_AndARealReplayTakesTheirPlace()
    {
        var (vessel, model, home) = AfterATrip();
        var trip = Simulated(vessel);

        model.OpenSimulation(trip, vessel.Engine.Snapshot, Vessel.Catalog);

        Assert.That(model.Lanes!.Report.Select(line => line.Text), Is.EqualTo(trip.Report(vessel.Engine.Snapshot)));
        Assert.That(model.Lanes.Report[0], Is.EqualTo(new ReportLine(trip.Compared, null)), "the comparison leads, about no moment");

        OpenReplay(model, home, vessel);
        Assert.That(model.Lanes!.Report.Select(line => line.Text), Is.EqualTo(MissionMonitorModel.ReportOf(home, vessel.Engine.Snapshot, Vessel.Catalog)));

        model.Choose(FeedKey.Events);
        Assert.That(model.Lanes, Is.Null, "the lanes go with the replay");
    }

    [Test]
    public void AReplaysLanes_SayWhatItsReportSays()
    {
        var vessel = new Vessel();
        var home = Missions.HomeFromTheRift(vessel);
        var snapshot = vessel.Engine.Snapshot;

        var lanes = MissionMonitorModel.LanesOf(home, Runs.Rift, snapshot, Vessel.Catalog)!;

        Assert.That(MissionMonitorModel.ReportOf(home, snapshot, Vessel.Catalog), Is.Not.Empty, "fixture: the trip has a report");
        Assert.That(lanes.Report.Select(line => line.Text), Is.EqualTo(MissionMonitorModel.ReportOf(home, snapshot, Vessel.Catalog)));
        Assert.That(lanes.Bots.Select(lane => lane.Name), Is.EqualTo(home.Bots.Select(id => snapshot.Bots.Single(b => b.Id == id).Name)),
            "a lane is named as the report names its bot");
        Assert.That(lanes.Length, Is.EqualTo(new MissionReplay(home, Runs.Rift).Length));
    }

    [Test]
    public void ATripThatIsNotHome_HasNoLanesToReplay()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        while (vessel.Engine.Snapshot.Missions.Single().Phase != MissionPhase.Working)
        {
            vessel.Engine.Advance(1);
        }

        var away = vessel.Engine.Snapshot.Missions.Single();
        Assert.That(away.Run, Is.Not.Null, "fixture: the craft has arrived, so the snapshot carries the run");
        Assert.That(MissionMonitorModel.LanesOf(away, Runs.Rift, vessel.Engine.Snapshot, Vessel.Catalog), Is.Null, "the pad's live feed has no lanes");

        Missions.AdvanceUntilAllHome(vessel.Engine);
        var home = vessel.Engine.Snapshot.Missions.Single();
        var replay = new MissionReplay(home, Runs.Rift);
        replay.Seek(500);

        Assert.That(MissionMonitorModel.LanesOf(replay.Mission, Runs.Rift, vessel.Engine.Snapshot, Vessel.Catalog), Is.Null,
            "nor the moment a replay shows: the lanes are the whole trip's");
        Assert.That(MissionMonitorModel.LanesOf(home, Runs.Rift, vessel.Engine.Snapshot, Vessel.Catalog), Is.Not.Null);
    }

    /// <summary>
    /// The reasons are the model's, made with the lanes they speak of and cleared with them: a view that kept its own
    /// could put one trip's sentence under another's lanes.
    /// </summary>
    [Test]
    public void AReplayOfAFieldTrip_HasReasons()
    {
        var (vessel, model, home) = AfterATrip();
        Assert.That(model.Reasons, Is.Null);

        OpenReplay(model, home, vessel);

        var lanes = model.Lanes!;
        Assert.That(model.Reasons, Is.Not.Null);
        Assert.That(model.Reasons!.Sentence(0, lanes.WorkStart), Does.StartWith(lanes.Bots[0].Name + ReasonWords.Dot + ReplayWords.Flying));
        Assert.That(model.Reasons.Sentence(0, lanes.WorkStart - 1), Is.Empty, "the craft is still on its way");
    }

    [Test]
    public void ASimulation_HasReasons_ThatNameItsCopies()
    {
        var (vessel, model, home) = AfterATrip();
        var snapshot = vessel.Engine.Snapshot;
        var name = snapshot.Bots.Single(b => b.Id == home.Bots[0]).Name;

        model.OpenSimulation(Simulated(vessel), snapshot, Vessel.Catalog);

        Assert.That(model.Reasons, Is.Not.Null);
        Assert.That(model.Reasons!.Sentence(0, model.Lanes!.WorkStart), Does.StartWith(SimulationWords.Copy(name) + ReasonWords.Dot));
    }

    /// <summary>The corridor's trip runs no program, so it has no lanes and nothing to give a reason for.</summary>
    [Test]
    public void TheCorridorsReplay_HasNone()
    {
        var vessel = new Vessel();
        vessel.LaunchToTheDayBehind();
        Missions.AdvanceUntilAllHome(vessel.Engine);
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);

        OpenReplay(model, vessel.Engine.Snapshot.Missions.Single(), vessel);

        Assert.That((model.Lanes, model.Reasons), Is.EqualTo(((ReplayLanes?)null, (ReplayReasons?)null)));
        model.PickLane(0);
        Assert.That(model.PickedLane, Is.Null, "with no lanes there is no bot to pick");
    }

    /// <summary>A pick left behind would open the next replay on a lane the player never pressed, or one it has not.</summary>
    [Test]
    public void ClosingAReplay_ForgetsItsReasonsAndItsPick()
    {
        var (vessel, model, home) = AfterATrip();
        OpenReplay(model, home, vessel);
        Assert.That(model.PickedLane, Is.Null, "nobody is picked until a press");
        model.PickLane(0);
        Assert.That(model.PickedLane, Is.EqualTo(0));

        model.CloseReplay();

        Assert.That((model.Reasons, model.PickedLane), Is.EqualTo(((ReplayReasons?)null, (int?)null)));

        OpenReplay(model, home, vessel);
        model.PickLane(0);
        model.Choose(FeedKey.Events);
        Assert.That((model.Reasons, model.PickedLane), Is.EqualTo(((ReplayReasons?)null, (int?)null)), "a feed featured ends it too");
    }

    [Test]
    public void OpeningAnotherReplay_ForgetsThePick()
    {
        var (vessel, model, home) = AfterATrip();
        OpenReplay(model, home, vessel);
        model.PickLane(0);
        var first = model.Reasons;

        OpenReplay(model, home, vessel);
        Assert.That(model.PickedLane, Is.Null);
        Assert.That(model.Reasons, Is.Not.Null.And.Not.SameAs(first), "made again with the lanes");

        model.PickLane(0);
        model.OpenSimulation(Simulated(vessel), vessel.Engine.Snapshot, Vessel.Catalog);
        Assert.That(model.PickedLane, Is.Null);
    }

    [Test]
    public void APickOutsideTheLanes_IsIgnored()
    {
        var (vessel, model, home) = AfterATrip();
        model.PickLane(0);
        Assert.That(model.PickedLane, Is.Null, "nothing plays");

        OpenReplay(model, home, vessel);
        var lanes = model.Lanes!.Bots.Count;

        model.PickLane(-1);
        model.PickLane(lanes);
        Assert.That(model.PickedLane, Is.Null);

        model.PickLane(lanes - 1);
        model.PickLane(lanes);
        Assert.That(model.PickedLane, Is.EqualTo(lanes - 1), "a press that picks nobody leaves the pick where it was");
    }

    /// <summary>
    /// The crew is the one the mission kept. Read off the bots as they are now, two bots since given a program that
    /// shares the rocks out would be traced on a trip they never flew, and the replay would have no reasons at all.
    /// </summary>
    [Test]
    public void AProgramGivenSinceTheTrip_ChangesNothingOfItsReasons()
    {
        var (vessel, _, home) = AfterATripOfTwo();
        Assert.That(home.Crew, Is.All.EqualTo(Runs.NearestRock), "fixture: both flew the program a new bot starts on");
        var before = NewModel();
        before.Open(home, Vessel.Catalog, vessel.Engine.Snapshot);
        var work = before.Lanes!.WorkStart;
        var said = Enumerable.Range(0, 40).Select(t => before.Reasons!.Sentence(1, work + t)).ToList();

        var spread = ((CommandAccepted)vessel.Engine.Execute(
            new AddProgram(ProgramFor.OfPurpose(Runs.Mining), "Spread Out", Runs.SpreadOut.Rules))).Program!.Value;
        foreach (var bot in home.Bots)
        {
            var given = vessel.Engine.Execute(new SetBotProgram(bot, spread));
            Assert.That(given, Is.InstanceOf<CommandAccepted>(), (given as CommandRefused)?.Reason);
        }

        var field = PastFields.Of(home.Id, vessel.Engine.Snapshot, Vessel.Catalog)!;
        var asKeptNow = SimulatedTrip.AsFlown(field).Select(c => c with { Program = Runs.SpreadOut }).ToList();
        Assert.That(SimulatedTrip.Fly(field, asKeptNow, Vessel.Catalog).Run, Is.Not.EqualTo(home.Run),
            "fixture: on the programs the bots keep now the trip is another, which a trace of them would not match");

        var after = NewModel();
        after.Open(vessel.Engine.Snapshot.Missions.Single(), Vessel.Catalog, vessel.Engine.Snapshot);

        Assert.That(after.Reasons, Is.Not.Null);
        Assert.That(Enumerable.Range(0, 40).Select(t => after.Reasons!.Sentence(1, work + t)), Is.EqualTo(said));
    }

    private static (Vessel Vessel, MissionMonitorModel Model, MissionState Home) AfterATripOfTwo()
    {
        var vessel = new Vessel();
        var dock = new ExecutorId("dock_a");
        vessel.Commission(dock);
        vessel.PutInHangar(Runs.MinerBuild);
        vessel.PutInHangar(Runs.MinerBuild);
        vessel.Engine.Advance(1);
        Launches.Send(vessel.Engine, dock, Runs.RiftId, 2);
        Missions.AdvanceUntilAllHome(vessel.Engine);
        var model = NewModel();
        model.Observe(vessel.Engine.Snapshot);
        return (vessel, model, vessel.Engine.Snapshot.Missions.Single());
    }

    /// <summary>
    /// Whose sentence stands under the lanes is one rule, here and not in the view that shows it: the bot pressed, and
    /// before any press the bot the picture follows, so the line is never about a bot the player cannot see.
    /// </summary>
    [Test]
    public void TheLineUnderTheLanes_IsAboutTheBotPressed_AndBeforeAnyPressTheOneThePictureFollows()
    {
        var (vessel, model, home) = AfterATripOfTwo();
        OpenReplay(model, home, vessel);
        var reasons = model.Reasons!;
        var tick = model.Lanes!.WorkStart + 5;
        Assert.That(reasons.Sentence(0, tick), Is.Not.EqualTo(reasons.Sentence(1, tick)), "fixture: the two bots read apart");

        Assert.That(model.Said(followed: 1, tick, lanesShown: true, verbose: false).Sentence, Is.EqualTo(reasons.Sentence(1, tick)));
        Assert.That(model.Said(followed: 0, tick, lanesShown: true, verbose: false).Sentence, Is.EqualTo(reasons.Sentence(0, tick)));
        Assert.That(model.Said(followed: null, tick, lanesShown: true, verbose: false).Sentence, Is.EqualTo(reasons.Sentence(0, tick)),
            "a picture that follows nobody speaks of the first bot");

        model.PickLane(1);

        var said = model.Said(followed: 0, tick, lanesShown: true, verbose: false);
        Assert.That((said.Lane, said.Sentence), Is.EqualTo((1, reasons.Sentence(1, tick))), "the pick, whoever the picture would follow");
    }

    /// <summary>
    /// A pick is the player's and stays marked wherever the replay stands. The bot the picture follows was nobody's
    /// choice, so its name is lit only while the line says something of it: a lit name over an empty line in transit
    /// would point at nothing.
    /// </summary>
    [Test]
    public void ANameIsMarked_ForAPickWhereverTheReplayStands_AndForTheBotFollowedOnlyWhileTheLineIsAboutIt()
    {
        var (vessel, model, home) = AfterATripOfTwo();
        OpenReplay(model, home, vessel);
        var lanes = model.Lanes!;
        var transit = lanes.WorkStart - 1;

        Assert.That(model.Said(followed: 1, lanes.WorkStart, lanesShown: true, verbose: false).Marked, Is.EqualTo(1));
        var before = model.Said(followed: 1, transit, lanesShown: true, verbose: false);
        Assert.That((before.Sentence, before.Marked), Is.EqualTo(("", (int?)null)));
        Assert.That(model.Said(followed: 1, lanes.WorkEnd, lanesShown: true, verbose: false).Marked, Is.Null, "the work's end is outside it");

        model.PickLane(0);

        var after = model.Said(followed: 1, transit, lanesShown: true, verbose: false);
        Assert.That((after.Sentence, after.Marked), Is.EqualTo(("", (int?)0)));
    }

    /// <summary>
    /// The line and the rows go with the lanes. Rows over a picture with no line under it would explain a bot the view
    /// does not name, and a view that asked for them anyway would pay for words it never shows.
    /// </summary>
    [Test]
    public void WithTheLanesGivenUp_NothingIsSaid_AndNoRowIsGiven()
    {
        var (vessel, model, home) = AfterATripOfTwo();
        OpenReplay(model, home, vessel);
        var tick = model.Lanes!.WorkStart;
        Assert.That(model.Said(followed: 0, tick, lanesShown: true, verbose: true).Rows, Is.Not.Empty, "fixture");

        var said = model.Said(followed: 0, tick, lanesShown: false, verbose: true);

        Assert.That((said.Sentence, said.Rows.Count, said.Marked), Is.EqualTo(("", 0, (int?)null)));
    }

    [Test]
    public void TheRocksAPickWeighed_AreGivenAtVerboseOnly_ARowAndItsToneEach()
    {
        var (vessel, model, home) = AfterATripOfTwo();
        OpenReplay(model, home, vessel);
        var reasons = model.Reasons!;
        var tick = model.Lanes!.WorkStart;

        var plain = model.Said(followed: 1, tick, lanesShown: true, verbose: false);
        Assert.That(plain.Rows, Is.Empty);
        Assert.That(plain.Sentence, Is.Not.Empty);

        var verbose = model.Said(followed: 1, tick, lanesShown: true, verbose: true);
        Assert.That(verbose.Rows, Is.EqualTo(reasons.Listed(1, tick)));
        Assert.That(verbose.Rows.Select(row => row.Tone), Is.EqualTo(reasons.Tones(1, tick)));
        Assert.That(verbose.Sentence, Is.EqualTo(plain.Sentence));
    }

    /// <summary>The corridor's replay has no lanes and no reasons, and a view asks without looking.</summary>
    [Test]
    public void WithNoReasons_OrNothingPlaying_NothingIsSaid_AndNobodyIsMarked()
    {
        var (vessel, model, home) = AfterATripOfTwo();

        Assert.That(model.Said(followed: 0, 40, lanesShown: true, verbose: true), Is.EqualTo(ReplaySaid.Nothing));

        OpenReplay(model, home, vessel);
        model.PickLane(1);
        model.CloseReplay();

        Assert.That(model.Said(followed: 0, 40, lanesShown: true, verbose: true), Is.EqualTo(ReplaySaid.Nothing));
    }

    /// <summary>
    /// The demo's director asks after the press, and a step must last once it holds: a fact that went with the replay
    /// would untick nothing (a tick latches) but would be missed by a director shown the world a frame later.
    /// </summary>
    [Test]
    public void APickOnAFlownCrewsReplay_IsRemembered_AfterTheReplayCloses()
    {
        var (vessel, model, home) = AfterATripOfTwo();
        OpenReplay(model, home, vessel);
        Assert.That(model.AskedACrewWhy, Is.False, "opening a replay asks nobody anything");

        model.PickLane(1);
        Assert.That(model.AskedACrewWhy, Is.True);

        model.CloseReplay();
        Assert.That(model.AskedACrewWhy, Is.True, "the replay is gone and the asking was still done");

        model.OpenSimulation(Simulated(vessel), vessel.Engine.Snapshot, Vessel.Catalog);
        model.Choose(FeedKey.Events);
        Assert.That(model.AskedACrewWhy, Is.True);
    }

    /// <summary>One bot shares no rock with anybody, so its replay cannot say why a crew was slow.</summary>
    [Test]
    public void APickOnAOneBotTripsReplay_IsNotAskingACrew()
    {
        var (vessel, model, home) = AfterATrip();
        Assert.That(home.Bots, Has.Count.EqualTo(1), "fixture");
        OpenReplay(model, home, vessel);

        model.PickLane(0);

        Assert.That(model.PickedLane, Is.EqualTo(0), "fixture: the pick was taken");
        Assert.That(model.AskedACrewWhy, Is.False);
    }

    /// <summary>A simulation's lanes say what the copies would do, which is no answer to why the real trip was slow.</summary>
    [Test]
    public void APickOnASimulationsLanes_IsNotAskingACrew()
    {
        var (vessel, model, _) = AfterATripOfTwo();
        model.OpenSimulation(Simulated(vessel), vessel.Engine.Snapshot, Vessel.Catalog);
        Assert.That(model.Lanes!.Bots, Has.Count.EqualTo(2), "fixture: a crew's simulation");

        model.PickLane(0);

        Assert.That(model.PickedLane, Is.EqualTo(0), "fixture: the pick was taken");
        Assert.That(model.AskedACrewWhy, Is.False);
    }

    /// <summary>
    /// The demo asks a fight why and the campaign after it asks two miners, and each pick is remembered for as long as the world is open: one that
    /// answered both would tick the miners' step before they had flown.
    /// </summary>
    [Test]
    public void APickOnAFightsReplay_AsksAFight_AndNoMiners()
    {
        var (engine, _) = Fights.Home(Fights.Build, Fights.Build);
        var model = NewModel();
        model.Open(engine.Snapshot.Missions.Single(), Vessel.Catalog, engine.Snapshot);
        Assert.That(model.AskedAFightWhy, Is.False, "opening a replay asks nobody anything");

        model.PickLane(0);
        model.CloseReplay();

        Assert.That((model.AskedAFightWhy, model.AskedACrewWhy), Is.EqualTo((true, false)));
    }

    [Test]
    public void APickOnTheMinersReplay_AsksNoFight()
    {
        var (vessel, model, home) = AfterATripOfTwo();
        OpenReplay(model, home, vessel);

        model.PickLane(0);

        Assert.That((model.AskedAFightWhy, model.AskedACrewWhy), Is.EqualTo((false, true)));
    }

    /// <summary>A fight of one bot has a rule that sent it home as a pair's has.</summary>
    [Test]
    public void APickOnOneFightersReplay_AsksAFight_AndASimulationsDoesNot()
    {
        var (engine, field) = Fights.Home(Fights.Build);
        var model = NewModel();
        model.OpenSimulation(SimulatedFights.Fly(field, SimulatedTrip.AsFlown(field), Vessel.Catalog).Trips[0], engine.Snapshot, Vessel.Catalog);
        model.PickLane(0);
        Assert.That((model.PickedLane, model.AskedAFightWhy), Is.EqualTo(((int?)0, false)), "what copies would do is no answer to why the real ones left");

        model.Open(engine.Snapshot.Missions.Single(), Vessel.Catalog, engine.Snapshot);
        model.PickLane(0);
        Assert.That(model.AskedAFightWhy, Is.True);
    }

    [Test]
    public void APickThatNamesNoLane_IsNotRemembered()
    {
        var (vessel, model, home) = AfterATripOfTwo();
        model.PickLane(0);
        Assert.That(model.AskedACrewWhy, Is.False, "nothing plays");

        OpenReplay(model, home, vessel);
        model.PickLane(-1);
        model.PickLane(2);

        Assert.That(model.AskedACrewWhy, Is.False);
    }

    [Test]
    public void EverySimulationRun_IsKept_InTheOrderRun()
    {
        var (vessel, model, _) = AfterATrip();
        Assert.That(model.Simulated, Is.Empty);
        var first = Simulated(vessel);
        var second = Simulated(vessel);

        model.OpenSimulation(first, vessel.Engine.Snapshot, Vessel.Catalog);
        model.OpenSimulation(second, vessel.Engine.Snapshot, Vessel.Catalog);

        Assert.That(model.Simulated, Has.Count.EqualTo(2));
        Assert.That(model.Simulated[0], Is.SameAs(first));
        Assert.That(model.Simulated[1], Is.SameAs(second));
        Assert.That(model.Simulation, Is.SameAs(second), "one plays, and both were run");
    }

    [Test]
    public void ASimulationRun_IsKept_AfterAnotherReplayOpens()
    {
        var (vessel, model, home) = AfterATrip();
        var trip = Simulated(vessel);
        model.OpenSimulation(trip, vessel.Engine.Snapshot, Vessel.Catalog);

        OpenReplay(model, home, vessel);
        Assert.That(model.Simulation, Is.Null, "fixture: the real trip's replay took its place");
        Assert.That(model.Simulated, Is.EqualTo(new[] { trip }));

        model.CloseReplay();
        Assert.That(model.Simulated, Is.EqualTo(new[] { trip }));
    }
}
