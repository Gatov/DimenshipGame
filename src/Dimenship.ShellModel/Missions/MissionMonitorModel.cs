using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// One thing the Mission Monitor can show: a Launch Pad's feed, or the events feed
/// (<see cref="Events"/>, whose <see cref="Pad"/> is null). A value, so it can key a card and be
/// compared with what is featured.
/// </summary>
public readonly record struct FeedKey(ExecutorId? Pad)
{
    public static FeedKey Events => new(null);

    public bool IsEvents => Pad is null;
}

/// <summary>
/// What a card that is not featured asks of the player, in rising order of urgency. It is a mark and
/// never a command: the monitor does not take the main space from a feed the player chose (spec
/// Decision 6), so a card that needs a look says so instead.
/// </summary>
public enum FeedAttention
{
    None,

    /// <summary>
    /// A mission finished and its result has not been seen, or a launch kept as a card because the
    /// player had chosen what is featured and has not looked at it yet.
    /// </summary>
    News,

    /// <summary>A craft's return did not fit its pad's hangar or hold and it is retrying each tick.</summary>
    Waiting,

    /// <summary>A craft is lost.</summary>
    Trouble,
}

/// <summary>
/// One feed as the gallery lists it. <see cref="Mission"/> is the one under way, else the last
/// finished, and null for the events feed.
/// </summary>
public sealed record MonitorFeed(FeedKey Key, MissionState? Mission, FeedAttention Attention);

/// <summary>
/// The rules of the Mission Monitor (mission monitor dock spec, Decisions 2 and 6): which feeds
/// exist, which one is featured and whether the player chose it, and which finished missions the
/// player has seen. It is fed one snapshot (<see cref="Observe"/>) and one input
/// (<see cref="Choose"/>, <see cref="Select"/>) at a time and never reads the world on its own.
/// <para>
/// It is session state that the panel parks on <c>ShellContext</c>, because <c>Zone.Show</c> frees
/// the panel on every switch and a monitor that forgot its featured feed and its seen results would
/// open on the events feed each time the player looked at another view, and call every landed
/// mission news again. It observes only while the panel is mounted, which is enough: "new" and
/// "seen" are judged from what it sees on its next mount, so a mission that launched and landed
/// while the player was elsewhere comes back as news on its pad's card and not as a launch that
/// takes the main space. It has no clock: waiting is judged from the snapshots' own ticks, so a
/// pause cannot make a return look stuck and a replay cannot disagree with the live run.
/// </para>
/// <para>
/// The one rule that protects the viewer: the monitor features a new mission on its own only when
/// the events feed is featured and the player did not choose it, which is the state it opens in.
/// Swapping out a feed the player is watching, or chose, for a launch they did not ask to see would
/// be the monitor deciding what the player looks at. A launch kept as a card is marked
/// <see cref="FeedAttention.News"/> until it is featured, so it asks instead (Decision 6).
/// </para>
/// <para>
/// The events feed goes back to "not chosen" when the player leaves a pad's feed for it once that
/// pad's trip has landed and been seen: that is the player done with the trip, not choosing the log
/// over trips to come, and a monitor that read it as a choice would never feature a launch again
/// for the rest of the session. Leaving a trip still under way for the log stays a choice.
/// </para>
/// </summary>
public sealed class MissionMonitorModel : IParked
{
    public static ParkedLifetime Lifetime => ParkedLifetime.World;

    private readonly IReadOnlyList<ExecutorId> _pads;
    private readonly Dictionary<ExecutorId, PadMissions> _readings = new();
    private readonly HashSet<MissionId> _knownUnderWay = new();
    private readonly HashSet<MissionId> _seen = new();
    private readonly Dictionary<MissionId, long> _unloadingAt = new();
    private readonly HashSet<MissionId> _waiting = new();

    /// <summary>Missions under way that launched while something else was featured and have not been featured since.</summary>
    private readonly HashSet<MissionId> _unwatched = new();
    private bool _observed;

    /// <summary><see cref="WorldSnapshot.TotalEventsEmitted"/> as of the last observation, which says which recent events are new.</summary>
    private long _emitted;

    /// <summary>The news events (<see cref="EventNews.IsNews"/>) counted since the first observation.</summary>
    private long _eventsTotal;

    /// <summary>That count as of the last observation with the events feed featured.</summary>
    private long _eventsSeen;

    private readonly List<SimulatedTrip> _simulated = new();

    public MissionMonitorModel(IReadOnlyList<ExecutorId> pads) => _pads = pads;

    /// <summary>
    /// What a landed field trip says about itself (mining bot programs spec, Decision 6): the run's report, one line a
    /// note in the report's order (<see cref="RunNoteText.Of"/>), such as <c>HM-K8 AND HM-B3 SPLIT ROCK 3: 350 KG
    /// EACH</c>. Empty until the craft is home and unloaded, because the lines explain a trip the player has watched end,
    /// and a line read while the bots still fly would answer a question nobody has asked yet; empty for a trip with no
    /// run. A trip that lost its crew has one all the same, which is where the player reads who fell to what. The notes need no catalog: a field's rocks are weighed, and the bots' names are
    /// <paramref name="snapshot"/>'s, which is the vessel as it is now, for a replay too. A fight's ends with its bill (<see cref="FightBill"/>),
    /// which is what <paramref name="catalog"/> is for.
    /// </summary>
    public static IReadOnlyList<string> ReportOf(MissionState mission, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(mission);
        if (!MissionPhases.IsHome(mission.Phase) || mission.Run is not { } run)
        {
            return Array.Empty<string>();
        }

        var crew = CrewNames.Of(mission, snapshot);
        var lines = run.Report.Select(note => RunNoteText.Of(note, crew)).Concat(EndOf(mission, catalog));
        return (VerdictOf(mission, catalog) is { } verdict ? lines.Prepend(verdict.Text) : lines).ToList();
    }

    /// <summary>
    /// The line a fight's report opens with (<see cref="FightBill.Verdict"/>), for the pad's feed and the replay alike. Null for a trip that met no
    /// swarm, and where the bill is left out too: today's run may have won a fight that was lost on the day.
    /// </summary>
    private static ReportLine? VerdictOf(MissionState mission, ContentCatalog catalog) =>
        mission.Run is { Swarm: not null } run && FliesAsItFlew(mission, catalog) ? FightBill.Verdict(run) : null;

    private static bool FliesAsItFlew(MissionState mission, ContentCatalog catalog) =>
        catalog.Stratum(mission.Site) is { } site && !MissionReplay.FliesOtherwise(mission, site);

    /// <summary>
    /// The lines a report ends with, for the pad's feed and the replay alike, so that the two cannot end otherwise: what was found, and the bill. What was found is
    /// the vessel's record of that day, and so is said of a trip that flies otherwise today too. A simulation's report has neither, since nothing is found by one.
    /// </summary>
    private static IReadOnlyList<string> EndOf(MissionState mission, ContentCatalog catalog) =>
        mission.Finds.Count == 0 ? BillOf(mission, catalog) : BillOf(mission, catalog).Prepend(RunNoteText.Found(mission.Finds, catalog)).ToList();

    /// <summary>
    /// A fight's bill as lines (<see cref="FightBill"/>). None for a trip that flies otherwise
    /// today (<see cref="MissionReplay.FliesOtherwise"/>): the bill is of today's run, and would say the hold got what it did not.
    /// </summary>
    private static IReadOnlyList<string> BillOf(MissionState mission, ContentCatalog catalog) =>
        FightBill.Of(mission, catalog) is { } bill && FliesAsItFlew(mission, catalog)
            ? bill.Lines(catalog)
            : Array.Empty<string>();

    /// <summary>
    /// A trip that is home as a lane for each bot under its replay (<see cref="ReplayLanes"/>), its bots named as
    /// <see cref="ReportOf"/> names them, so the texts of its <see cref="ReplayLanes.Report"/> are that report line
    /// for line. Null for a trip with no run, and for one that is not home: a pad's live feed has no lanes, and a
    /// replay asks once with the trip it was opened on and never with <see cref="MissionReplay.Mission"/>, the trip at
    /// the moment on screen.
    /// </summary>
    public static ReplayLanes? LanesOf(MissionState mission, StratumDefinition site, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(snapshot);
        return ReplayLanes.Of(mission, site, CrewNames.Of(mission, snapshot), trailing: EndOf(mission, catalog), verdict: VerdictOf(mission, catalog));
    }

    /// <summary>
    /// A landed trip's length beside the last trip's with as many bots to the same site (demo teaches the miners spec,
    /// Decision 4): <c>HOME IN 2:29. LAST TRIP WITH 2 BOTS: 3:37</c>. Null until the craft is home, for a trip with no
    /// field run, for one that lost its crew, whose length is not one to beat, and when no such trip came before it. Null for a fight
    /// too: a won one takes longer than one the crew ran from, so the line would read as a win that went worse.
    /// <para>
    /// It says both numbers and passes no verdict: two trips fly two fields, so a better program can still meet a worse
    /// one, and a line that called it slower would blame the player's edit for the rocks. The same number of bots, since
    /// against a smaller crew the second bot would be what was measured.
    /// </para>
    /// </summary>
    public static string? Compared(MissionState mission, StratumDefinition site, IReadOnlyList<MissionState> missions)
    {
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(missions);
        if (mission is not { Phase: MissionPhase.Delivered, Run.Swarm: null, Work: { } work })
        {
            return null;
        }

        var last = missions
            .Where(m => m.Phase == MissionPhase.Delivered && m.Site == mission.Site && m.Bays.Count == mission.Bays.Count
                && m.DepartedAtTick < mission.DepartedAtTick && m.Work is not null)
            .MaxBy(m => m.DepartedAtTick);
        var bots = mission.Bays.Count == 1 ? "1 BOT" : $"{mission.Bays.Count} BOTS";
        return last is null ? null
            : $"HOME IN {TripClock.Text(TripClock.TripLength(site, work))}. LAST TRIP WITH {bots}: {TripClock.Text(TripClock.TripLength(site, last.Work!))}";
    }

    /// <summary>
    /// The report of a pad's live feed as it is drawn: <see cref="LiveReportOf"/> as lines that lead nowhere, a fight's verdict marked as one.
    /// </summary>
    public static IReadOnlyList<ReportLine> LiveLinesOf(MissionState mission, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        var lines = ReportLine.Plain(LiveReportOf(mission, snapshot, catalog));
        return lines.Count > 0 && VerdictOf(mission, catalog) is { } verdict ? lines.Skip(1).Prepend(verdict).ToList() : lines;
    }

    /// <summary>
    /// The report of a pad's live feed: <see cref="ReportOf"/>, and before it how the trip did against the one before, where <see cref="Compared"/>
    /// has a line. A replay has no such line, since the pad's later trips are not what it was flown against.
    /// </summary>
    public static IReadOnlyList<string> LiveReportOf(MissionState mission, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        var report = ReportOf(mission, snapshot, catalog);
        return catalog.Stratum(mission.Site) is { } site && Compared(mission, site, snapshot.Missions) is { } comparison
            ? report.Prepend(comparison).ToList()
            : report;
    }

    /// <summary>The latest event with this pad as its subject that its ticker says (<see cref="EventNews.IsPadNews"/>): a launch, a cancel, a landing, the pad being built.</summary>
    public static SimEvent? LatestNaming(WorldSnapshot snapshot, ExecutorId pad)
    {
        for (var i = snapshot.RecentEvents.Count - 1; i >= 0; i--)
        {
            if (snapshot.RecentEvents[i].Subject == pad.Value && EventNews.IsPadNews(snapshot.RecentEvents[i]))
            {
                return snapshot.RecentEvents[i];
            }
        }

        return null;
    }

    /// <summary>The feed in the main space.</summary>
    public FeedKey Featured { get; private set; } = FeedKey.Events;

    /// <summary>
    /// Whether the player put <see cref="Featured"/> there (a click on a card, or a pad selected
    /// elsewhere). The monitor's own featuring of a new mission is not a choice, so the next launch
    /// may still take the space back.
    /// </summary>
    public bool FeaturedChosen { get; private set; }

    /// <summary>
    /// Whether the featured feed is a pad's with a mission under way, as of the last observation: the
    /// demo raises the console while one is on screen (Decision 9), and a landed trip featured for its
    /// result does not count. False while a replay has the main space, because the trip is then not on
    /// screen.
    /// </summary>
    public bool FeaturedUnderWay => ReadingOf(OnScreen)?.UnderWay is not null;

    /// <summary>
    /// The trip being played again in the main space, over whatever is <see cref="Featured"/>, or null
    /// (mission replay spec, Decision 6). It is kept here, not on the panel, so a switch of console
    /// panel does not lose the player's place in it, and it goes with this model when a demo jump
    /// replaces the world its mission belongs to.
    /// <para>
    /// While it is open nothing in <see cref="Featured"/> is on screen, so nothing there is seen: a
    /// launch waits as a card, a landing stays news and events count as unseen. The player asked for
    /// this trip, and a monitor that swapped it for a launch would break the one rule that protects the
    /// viewer (see the class remarks).
    /// </para>
    /// </summary>
    public MissionReplay? Replay { get; private set; }

    /// <summary>
    /// The simulation <see cref="Replay"/> is playing, and null exactly while it plays a real trip or nothing (trip
    /// simulation spec, Decisions 9 and 12). The panel reads it to mark what it shows as a simulation, so it is set and
    /// cleared with the replay in one place (<see cref="EndReplay"/>): a replay of a real trip left marked would play
    /// under the word SIMULATION. One is shown and none is listed; <see cref="Simulated"/> remembers each run and shows
    /// none. It goes with this model when the world is replaced.
    /// </summary>
    public SimulatedTrip? Simulation { get; private set; }

    /// <summary>
    /// The lanes of the trip <see cref="Replay"/> plays, a simulation's its own, and null for a trip with no run (the
    /// corridor's) and while nothing plays. Made with the replay and cleared with it (<see cref="EndReplay"/>), from
    /// the trip it was opened on: the replay's <see cref="MissionReplay.Mission"/> is that trip at the moment on screen
    /// and has no lanes until its end. Its bots are named once, as the vessel names them when it opens, so a bot
    /// renamed while its replay stands keeps the old name on its lane and in the report beside it alike. Kept here and
    /// not by the view, which is freed on every switch of the console's panel and could pair a replay with lanes made
    /// for another.
    /// </summary>
    public ReplayLanes? Lanes { get; private set; }

    /// <summary>
    /// Why each bot of <see cref="Lanes"/> does what it does (<see cref="ReplayReasons"/>; trip simulation spec,
    /// Decisions 16 and 17), and null with them, for a trip the kernel's trace does not fly as the mission's run, and
    /// while nothing plays. Made with the lanes and cleared with them, from the crew the trip itself flew: a reason
    /// made by a view, or from the bots as they are fitted now, could stand under the lanes of another trip.
    /// </summary>
    public ReplayReasons? Reasons { get; private set; }

    /// <summary>
    /// The lane of <see cref="Lanes"/> whose bot the player pressed, which the replay's sentence is about, and null
    /// until a press: a view then speaks of the first bot out. It lasts until the replay ends
    /// (<see cref="EndReplay"/>) and no longer, since a lane's number says nothing about the next trip's crew.
    /// </summary>
    public int? PickedLane { get; private set; }

    /// <summary>
    /// Whether a bot was ever picked (<see cref="PickLane"/>) on the replay of a flown trip of two bots or more that
    /// has lanes: the player asked a crew why it flew as it did (demo shows why spec, Decisions 2 and 3). Not a
    /// simulation's lanes, which say what copies would do and not why the real trip was slow, not one bot's, which
    /// shares no rock with anybody, and not a fight's, which is <see cref="AskedAFightWhy"/>: both are remembered for good, and
    /// one answering for the other would tick a lesson not yet begun.
    /// <para>
    /// It outlasts the replay, unlike <see cref="PickedLane"/>, and is the world's as this model is: the demo's
    /// director is shown it after the press, by a caller that may look a frame later, and a step it ticks must last
    /// once it holds. A fact cleared with the replay would be one a director that looked after CLOSE never saw. A
    /// pick sends no command, so nothing in the world could say it instead.
    /// </para>
    /// </summary>
    public bool AskedACrewWhy { get; private set; }

    /// <summary>
    /// Whether a lane was ever picked on the replay of a flown trip that met a swarm: the player asked a fight why it went as it did
    /// (<c>2026-12-30-pgc-demo-fights-design.md</c>, Decision 5). Of a crew of any size, since a rule sends one bot home as it does two. It lasts as
    /// <see cref="AskedACrewWhy"/> does.
    /// </summary>
    public bool AskedAFightWhy { get; private set; }

    /// <summary>
    /// Every trip <see cref="OpenSimulation"/> was handed, in the order run, kept after its replay closes and for as
    /// long as the world is open (demo shows why spec, Decision 3). The trips and not a flag, because what a
    /// simulation tried is asked of the trip that was run (<see cref="SimulatedTrip.Crew"/>) and never of what the bots
    /// keep when somebody looks. <see cref="Simulation"/> is still the one that plays: this is a record of what was
    /// run and offers no way back to any of them.
    /// </summary>
    public IReadOnlyList<SimulatedTrip> Simulated => _simulated;

    /// <summary>
    /// A press on a lane or on a mark of it. One that names no lane of the trip playing is ignored, and leaves an
    /// earlier pick as it was, because a view asks <see cref="Reasons"/> and the pose for this lane without looking.
    /// A pick taken on a flown trip's replay is remembered, as <see cref="AskedAFightWhy"/> or <see cref="AskedACrewWhy"/>.
    /// </summary>
    public void PickLane(int lane)
    {
        if (Lanes is { } lanes && lane >= 0 && lane < lanes.All.Count)
        {
            PickedLane = lane;
            var flown = Simulation is null;
            var fight = Replay?.Mission.Run?.Swarm is not null;
            AskedAFightWhy |= flown && fight;
            AskedACrewWhy |= flown && !fight && lanes.Bots.Count >= 2;
        }
    }

    /// <summary>
    /// What stands under the replay's lanes at <paramref name="ticksFromLaunch"/> (trip simulation spec, Decision 17):
    /// whose sentence it is, the sentence, the rows at the log's verbose level, and the name to light.
    /// <para>
    /// The bot is <see cref="PickedLane"/>, and before any press <paramref name="followed"/>, the first lane whose bot is
    /// out (<c>StagePose.LaneOn</c>), so the line is never about a bot with nothing to do. A pick stays marked wherever the
    /// replay stands; the followed bot is marked only while the line is about it, or a lit name would point at an
    /// empty line through every transit.
    /// </para>
    /// <para>
    /// With <paramref name="lanesShown"/> false the view has given the lanes up, and the line and the rows go with
    /// them: rows over a picture with no line under it would explain a bot the view does not name. The rule is here
    /// and not in the view because nothing drawn by Godot is reached by a test.
    /// </para>
    /// </summary>
    public ReplaySaid Said(int? followed, long ticksFromLaunch, bool lanesShown, bool verbose)
    {
        if (!lanesShown || (Reasons is null && PickedLane is null))
        {
            return ReplaySaid.Nothing;
        }

        var lane = PickedLane ?? followed ?? 0;
        var sentence = Reasons?.Sentence(lane, ticksFromLaunch) ?? "";
        return new ReplaySaid(
            lane,
            sentence,
            verbose && Reasons is not null ? Reasons.Listed(lane, ticksFromLaunch) : Array.Empty<ReasonRow>(),
            PickedLane ?? (sentence.Length > 0 ? lane : null));
    }

    /// <summary>
    /// The feed the player is looking at: <see cref="Featured"/>, or null while a replay stands over it.
    /// Every rule about what has been seen asks this and never <see cref="Featured"/>, which through a
    /// replay is only what CLOSE goes back to.
    /// </summary>
    public FeedKey? OnScreen => Replay is null ? Featured : null;

    /// <summary>
    /// Shows <paramref name="mission"/>, asked for by its line in the log (<see cref="TripLog"/>): the live
    /// feed of one still away, and one that is home from its launch again, in place of any replay open
    /// before it. A trip with nothing to show changes nothing.
    /// </summary>
    public void Open(MissionState mission, ContentCatalog catalog, WorldSnapshot snapshot)
    {
        switch (TripLog.LinkOf(mission, catalog))
        {
            case TripLink.Watch:
                Select(mission.Dock);
                break;
            case TripLink.Replay:
                EndReplay();
                var site = catalog.Stratum(mission.Site)!;
                Replay = new MissionReplay(mission, site);
                Lanes = LanesOf(mission, site, snapshot, catalog);
                Reasons = ReasonsOf(mission, Lanes, snapshot, catalog);
                break;
        }
    }

    /// <summary>
    /// Plays <paramref name="trip"/> in the main space from its launch, as a replay of a real trip is played and in place
    /// of whatever was open. Nothing featured is on screen while it plays, so a launch waits as a card.
    /// </summary>
    public void OpenSimulation(SimulatedTrip trip, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        _simulated.Add(trip);
        Play(trip, snapshot, catalog);
    }

    /// <summary>
    /// Plays another of the open simulation's twenty fights from its launch, by its place from 0 (fighter programs spec, Decision 6), at the speed the player had.
    /// The lane picked goes with the last one, whose drones are not this one's. It is no simulation more (<see cref="Simulated"/>), since nothing
    /// was run. Nothing changes for a place outside the twenty, for the one playing, and while no simulation of a fight is open.
    /// </summary>
    public void WatchFight(int swarm, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        if (Replay is not { } last || Simulation is not { Fights: { } fights } playing
            || swarm < 0 || swarm >= fights.Trips.Count || swarm == playing.Swarm)
        {
            return;
        }

        Play(fights.Trips[swarm], snapshot, catalog);
        Replay.KeepSpeedOf(last);
    }

    private void Play(SimulatedTrip trip, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        EndReplay();
        Replay = new MissionReplay(trip.Mission, trip.Field.Site);
        Simulation = trip;
        Lanes = trip.Lanes(snapshot, catalog);
        Reasons = trip.Reasons(Lanes, catalog);
    }

    /// <summary>
    /// The reasons of a flown trip, traced from the crew the mission kept: its bots' builds and programs as they left
    /// (<see cref="SimulatedTrip.AsFlown"/>), on the field it found. None for a trip that found none, the corridor's among them, which runs no
    /// program. Asked of the field found and not of the fields on offer, or a trip that lost everybody, whose field nobody may simulate, would have no reasons.
    /// </summary>
    private static ReplayReasons? ReasonsOf(MissionState mission, ReplayLanes? lanes, WorldSnapshot snapshot, ContentCatalog catalog) =>
        lanes is not null && PastFields.FoundBy(mission, snapshot, catalog) is { } field
            ? ReplayReasons.Of(lanes, field.Flown, field.Site, field.Dock, SimulatedTrip.Members(SimulatedTrip.AsFlown(field)), catalog, field.Seed)
            : null;

    /// <summary>
    /// Whatever is playing stops, a simulation with it. The one place a replay ends. <see cref="AskedACrewWhy"/> and
    /// <see cref="Simulated"/> are of the world and not of the replay, and stay.
    /// </summary>
    private void EndReplay()
    {
        Replay = null;
        Simulation = null;
        Lanes = null;
        Reasons = null;
        PickedLane = null;
    }

    /// <summary>
    /// CLOSE: the feed that was featured when the replay opened has the main space again, and what it
    /// shows is seen from here on.
    /// </summary>
    public void CloseReplay()
    {
        EndReplay();
        SeeOnScreen();
    }

    /// <summary>
    /// The news events (<see cref="EventNews.IsNews"/>) emitted since the events feed was last
    /// featured, which the events card counts (spec Decision 4: the count of events not yet seen).
    /// Routine work is not counted: every event once was, so a quiet vessel's extractor runs made the
    /// card read <c>76 NEW</c> through a demo in which nothing new had happened. Kept here and not by
    /// the panel, because the panel is freed on every switch and a count it kept would restart at zero
    /// each time the player looked at another console panel; a demo jump, which clears the model,
    /// clears it with the rest. Zero before the first observation, and counted from the first one, so
    /// a monitor opened on a vessel that has already run does not call its whole history new.
    /// </summary>
    public long UnseenEvents => _eventsTotal - _eventsSeen;

    /// <summary>
    /// The latest news event observed, which the events card words. Kept here rather than read off
    /// the snapshot's recent events, because those are a bounded window that an hour of routine work
    /// would scroll a landing out of, and the card would then go blank with nothing new to show.
    /// </summary>
    public SimEvent? LatestNews { get; private set; }

    /// <summary>The feeds as of the last observation: the pads that have one in declaration order (a pad's space must be ready, <see cref="LaunchPads.Ready"/>), then events.</summary>
    public IReadOnlyList<MonitorFeed> Feeds
    {
        get
        {
            var feeds = new List<MonitorFeed>();
            foreach (var pad in _pads)
            {
                if (_readings.TryGetValue(pad, out var reading) && Exists(pad, reading))
                {
                    var key = new FeedKey(pad);
                    feeds.Add(new MonitorFeed(key, reading.UnderWay ?? reading.LastFinished, AttentionOf(key, reading)));
                }
            }

            feeds.Add(new MonitorFeed(FeedKey.Events, null, FeedAttention.None));
            return feeds;
        }
    }

    /// <summary>
    /// Takes one snapshot: learns each pad's mission, features a new one if it may, marks the
    /// featured pad's finished mission seen and gives the main space back to events when the
    /// featured pad has nothing left to show.
    /// </summary>
    public void Observe(WorldSnapshot snapshot)
    {
        var first = !_observed;
        _observed = true;

        // A pad with no space yet has no feed: its reading is dropped rather than kept from an
        // earlier look, so it is neither listed nor featurable until its space is ready.
        _readings.Clear();
        foreach (var pad in LaunchPads.Ready(_pads, snapshot))
        {
            var reading = PadMissions.For(snapshot, pad);
            _readings[pad] = reading;

            // A mission already finished when the monitor first looks is old news, not news.
            if (first && reading.LastFinished is { } finished)
            {
                _seen.Add(finished.Id);
            }

            if (reading.UnderWay is { } underWay && _knownUnderWay.Add(underWay.Id))
            {
                // The first launch may take the main space; every launch that did not is a card asking for a look.
                var key = new FeedKey(pad);
                if (OnScreen == FeedKey.Events && !FeaturedChosen)
                {
                    Featured = key;
                }
                else if (OnScreen != key)
                {
                    _unwatched.Add(underWay.Id);
                }
            }
        }

        TrackUnloading(snapshot);

        // A landed trip is news by the seen rule from here on, so it is dropped from this one.
        _unwatched.RemoveWhere(id => !_readings.Values.Any(r => r.UnderWay?.Id == id));

        if (Featured.Pad is { } featured && !HasFeed(featured))
        {
            Featured = FeedKey.Events;
            FeaturedChosen = false;
        }

        // After the featured feed is settled, so a pad that gave the main space back this tick has its
        // events counted as seen: the log is what the player is looking at now.
        CountNews(snapshot, first);
        SeeOnScreen();
    }

    /// <summary>
    /// Counts the news among the events emitted since the last observation, which are the newest of
    /// the snapshot's recent events, and keeps the latest. On the first observation nothing is counted
    /// (history is not news) but the latest news in it is kept, so the card has a line to show. Should
    /// more events have been emitted between two observations than the window holds, the ones that
    /// scrolled out go uncounted; a panel observes every delivered snapshot, so that needs one frame to
    /// emit hundreds of events.
    /// </summary>
    private void CountNews(WorldSnapshot snapshot, bool first)
    {
        var recent = snapshot.RecentEvents;
        var fresh = first
            ? recent.Count
            : (int)Math.Clamp(snapshot.TotalEventsEmitted - _emitted, 0, recent.Count);
        _emitted = snapshot.TotalEventsEmitted;

        for (var i = recent.Count - fresh; i < recent.Count; i++)
        {
            if (!EventNews.IsNews(recent[i]))
            {
                continue;
            }

            LatestNews = recent[i];
            if (!first)
            {
                _eventsTotal++;
            }
        }
    }

    /// <summary>
    /// The player featured a card. A pad with no feed cannot be featured. Choosing the events feed
    /// over a pad whose trip has landed is not a choice (see the class remarks), so the next launch
    /// may take the main space again; over a trip still under way it is. A feed featured closes an open
    /// replay.
    /// </summary>
    public void Choose(FeedKey key)
    {
        if (key.Pad is { } pad && !HasFeed(pad))
        {
            return;
        }

        var leftLanding = key.IsEvents && ReadingOf(Featured) is { UnderWay: null };

        EndReplay();
        Featured = key;
        FeaturedChosen = !leftLanding;
        SeeOnScreen();
    }

    /// <summary>
    /// What the main space shows is seen: a pad's trip under way is no longer an unwatched launch, its finished mission is
    /// no longer news, and the log's events are read.
    /// </summary>
    private void SeeOnScreen()
    {
        var reading = ReadingOf(OnScreen);
        if (reading?.UnderWay is { } underWay)
        {
            _unwatched.Remove(underWay.Id);
        }

        if (reading?.LastFinished is { } finished)
        {
            _seen.Add(finished.Id);
        }

        if (OnScreen == FeedKey.Events)
        {
            _eventsSeen = _eventsTotal;
        }
    }

    /// <summary>
    /// The player selected a pad elsewhere (the base graph, the inspector). It features that pad's
    /// feed as chosen if the pad has one, and otherwise does nothing: a selection that took the main
    /// space for an empty feed would blank the monitor to show nothing.
    /// </summary>
    public void Select(ExecutorId pad) => Choose(new FeedKey(pad));

    /// <summary>The missions behind a pad's feed as of the last observation, and null for the events feed, no feed, and a pad not observed.</summary>
    private PadMissions? ReadingOf(FeedKey? feed) => feed?.Pad is { } pad ? _readings.GetValueOrDefault(pad) : null;

    private bool HasFeed(ExecutorId pad) => _readings.TryGetValue(pad, out var reading) && Exists(pad, reading);

    /// <summary>
    /// A feed exists while a mission is under way, or a finished one's result is unseen, or the pad
    /// is featured with a finished mission to show: the landing stays on the main space until the
    /// player moves away from it.
    /// </summary>
    private bool Exists(ExecutorId pad, PadMissions reading) =>
        reading.UnderWay is not null
        || (reading.LastFinished is { } finished && (!_seen.Contains(finished.Id) || Featured == new FeedKey(pad)));

    private FeedAttention AttentionOf(FeedKey key, PadMissions reading)
    {
        if (key == OnScreen)
        {
            return FeedAttention.None;
        }

        if (reading.UnderWay is { } underWay)
        {
            return _waiting.Contains(underWay.Id) ? FeedAttention.Waiting
                : _unwatched.Contains(underWay.Id) ? FeedAttention.News
                : FeedAttention.None;
        }

        if (reading.LastFinished is { } finished && !_seen.Contains(finished.Id))
        {
            return finished.Phase == MissionPhase.Lost ? FeedAttention.Trouble : FeedAttention.News;
        }

        return FeedAttention.None;
    }

    /// <summary>
    /// A mission seen in <see cref="MissionPhase.Unloading"/> on two consecutive observations at
    /// different ticks is a return that did not fit. One observation proves nothing, since every
    /// landing is Unloading for the tick it deposits in, and two at one tick are one look.
    /// </summary>
    private void TrackUnloading(WorldSnapshot snapshot)
    {
        var unloading = new HashSet<MissionId>();
        foreach (var reading in _readings.Values)
        {
            if (reading.UnderWay is { Phase: MissionPhase.Unloading } mission)
            {
                unloading.Add(mission.Id);
                if (!_unloadingAt.TryAdd(mission.Id, snapshot.Tick) && _unloadingAt[mission.Id] != snapshot.Tick)
                {
                    _waiting.Add(mission.Id);
                }
            }
        }

        foreach (var id in _unloadingAt.Keys.Where(id => !unloading.Contains(id)).ToList())
        {
            _unloadingAt.Remove(id);
            _waiting.Remove(id);
        }
    }
}

/// <summary>
/// What a replay shows under its lanes at one moment (<see cref="MissionMonitorModel.Said"/>): the lane its sentence is
/// about, the sentence (empty outside the work), the rows of the rocks its pick weighed with a tone each (none below
/// the log's verbose level), and the lane whose name is lit, null for none.
/// </summary>
public sealed record ReplaySaid(int Lane, string Sentence, IReadOnlyList<ReasonRow> Rows, int? Marked)
{
    /// <summary>Nothing to say and nobody to mark: no replay, no lanes on screen, or a trip with no reasons and no pick.</summary>
    public static ReplaySaid Nothing { get; } = new(0, "", Array.Empty<ReasonRow>(), null);
}
