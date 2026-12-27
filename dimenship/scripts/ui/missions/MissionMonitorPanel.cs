using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The Mission Monitor, titled Missions: the console panel that shows every craft away
/// (<c>docs/superpowers/specs/2026-12-13-mission-monitor-dock-design.md</c>). One feed is featured
/// in the main space, and the others wait beside it as square cards at the right edge. There is a
/// feed per Launch Pad with something to show and one for the event log, which in the main space is
/// an <see cref="EventLogPanel"/> hosted here rather than a second log.
/// <para>
/// It is watch-only. A card's click features it, and a pad's card also selects its pad through
/// <see cref="ShellActions.SelectionChanged"/>, the path the base graph uses, so the inspector shows
/// the pad whose craft is on screen; selecting a pad anywhere else features its feed. Nothing here
/// loads, launches or cancels: those stay in the pad's inspector.
/// </para>
/// <para>
/// What is featured, whether the player chose it, and which landings were seen are the
/// <see cref="MissionMonitorModel"/>'s, parked (<see cref="ParkedState"/>) because
/// <see cref="Zone.Show"/> frees this panel on every switch; the events card's unseen count is the
/// model's for the same reason. The panel holds only what it draws, so a world replaced under it (a
/// demo jump) is met by mounting it afresh (<c>ShellRoot.ClearParkedSession</c>) and not by this
/// panel telling one world from another.
/// A trip opened from the log is played again over all of that (<see cref="MissionReplayView"/>), until
/// it is closed or a feed is featured.
/// </para>
/// <para>
/// The panel runs in any campaign: a launch shows its trip here whether or not a demo is running (Decision 10).
/// </para>
/// </summary>
public sealed partial class MissionMonitorPanel : PanelBase
{
    /// <summary>The most of the panel's width the gallery may take before its cards shrink, in permille.</summary>
    private const int GalleryPermille = 400;

    private readonly List<MissionCard> _cards = new();

    private ShellContext _context = null!;
    private IReadOnlyList<ExecutorId> _pads = Array.Empty<ExecutorId>();

    private HBoxContainer _row = null!;
    private MarginContainer _main = null!;
    private MissionFeedView _feed = null!;
    private EventLogPanel _log = null!;
    private MissionReplayView _replay = null!;
    private Control _gallery = null!;

    private WorldSnapshot? _last;

    public override PanelId Id => ShellRoot.MissionMonitorId;

    public override string Title => "Missions";

    /// <summary>
    /// Whether a pad's feed with a mission under way is in the main space
    /// (<see cref="MissionMonitorModel.FeaturedUnderWay"/>): the demo reads it to raise the console
    /// while a trip is on screen (Decision 9), and a landed trip featured for its result does not count.
    /// </summary>
    public bool FeaturedTrip => _context.Parked.Find<MissionMonitorModel>()?.FeaturedUnderWay == true;

    private MissionMonitorModel Model => _context.Parked.Get(() => new MissionMonitorModel(_pads));

    /// <summary>
    /// The demo features the trip it raises the console for (spec Decision 9) through
    /// <c>DemoPorts.FeatureTrip</c>, rather than relying on the monitor's own rule for a launch,
    /// which keeps a launch a card whenever the presenter had chosen the log mid-trip. It is a
    /// selection of the pad, as a click on the graph is, and is drawn at once.
    /// </summary>
    public void Feature(ExecutorId pad)
    {
        Model.Select(pad);
        Redraw();
    }

    /// <summary>
    /// Shows one trip, asked for from the log (<see cref="ShellActions.MissionRequested"/>), live or
    /// again as <see cref="MissionMonitorModel.Open"/> decides. One the world does not have is left alone.
    /// </summary>
    public void Open(MissionId id)
    {
        if (_last?.Missions.FirstOrDefault(m => m.Id == id) is { } mission)
        {
            Model.Open(mission, _context.Catalog, _last);
            Redraw();
        }
    }

    /// <summary>
    /// Plays a simulated trip in the main space, as a replay is played (trip simulation spec, Decisions 9 and 12). The
    /// trip is in no snapshot, so it is handed over whole, and the model keeps it for as long as it plays.
    /// </summary>
    public void OpenSimulation(SimulatedTrip trip)
    {
        Model.OpenSimulation(trip, _last ?? _context.Snapshot(), _context.Catalog);
        Redraw();
    }

    public override void _Ready()
    {
        _row = new HBoxContainer();
        _row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        _row.Resized += Arrange;
        AddChild(_row);

        _main = new MarginContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        _row.AddChild(_main);

        // A plain control and not a box: the cards are squares of the row's height, and a box would
        // feed their size back as the row's minimum, so the console could never be dragged shorter
        // than the cards it last drew.
        _gallery = new Control { MouseFilter = MouseFilterEnum.Pass, Visible = false };
        _row.AddChild(_gallery);
    }

    public override void OnMount(ShellContext context)
    {
        _context = context;

        _feed = new MissionFeedView(context.Catalog) { Visible = false };
        _main.AddChild(_feed);

        _log = new EventLogPanel(embedded: true);
        _main.AddChild(_log);
        _log.OnMount(context);

        _replay = new MissionReplayView(context) { Visible = false };
        _replay.Closed += () =>
        {
            Model.CloseReplay();
            Redraw();
        };
        _main.AddChild(_replay);
    }

    public override void OnUnmount() => _log.OnUnmount();

    /// <summary>
    /// Takes one snapshot: the model observes the world, and the main space and the cards are drawn
    /// from what it decided.
    /// </summary>
    public override void OnSnapshot(WorldSnapshot snapshot)
    {
        // At the first snapshot, which the zone hands the panel as it mounts it: a vessel's pads never change.
        if (_last is null)
        {
            _pads = MissionMonitorModel.PadsOf(snapshot);
        }

        _last = snapshot;
        Model.Observe(snapshot);
        Refresh(snapshot);
    }

    /// <summary>
    /// A pad selected anywhere (the base graph, the inspector, a card here) is featured on that click
    /// and not a tick later: a graph and a monitor describing two things for a tick read as lag. A
    /// click on the pad already selected counts too, because the shell reports it as a selection: a
    /// player who featured the log from its card and then clicked Launch Pad 1 on the graph, still
    /// selected from before, would otherwise see nothing happen. A pad whose space is not ready
    /// (<see cref="MissionMonitorModel.ReadyPads"/>) is not one of the panel's, so selecting the
    /// bare-hull plate on the graph leaves the monitor as it was.
    /// </summary>
    public override void OnSelectionChanged(GraphSelection? selection)
    {
        if (selection is { Kind: GraphNodeKind.Executor } picked
            && _last is { } snapshot
            && MissionMonitorModel.ReadyPads(_pads, snapshot).Contains(new ExecutorId(picked.Id)))
        {
            Model.Select(new ExecutorId(picked.Id));
            Redraw();
        }
    }

    /// <summary>
    /// Presents the featured trip at the driver's share of the next tick, every frame, so the scene
    /// glides between ticks and stands still while paused (<see cref="ShellContext.TickPhasePermille"/>).
    /// Only while the feed can be seen: everything it draws is read off the kernel, so a feed hidden
    /// (the console collapsed or the log featured) has nothing to keep up to date.
    /// </summary>
    public override void _Process(double delta)
    {
        if (_last is not null && _feed.IsVisibleInTree())
        {
            _feed.Frame(delta, _last.Tick, _context.TickPhasePermille(), _context.MsPerTick());
        }
    }

    /// <summary>Draws the last snapshot again after an input, because a paused vessel sends no new one.</summary>
    private void Redraw()
    {
        if (_last is not null)
        {
            Refresh(_last);
        }
    }

    private void Refresh(WorldSnapshot snapshot)
    {
        var model = Model;
        var feeds = model.Feeds;
        var featured = feeds.FirstOrDefault(feed => feed.Key == model.Featured);

        // A featured pad always has a feed after an observation; reading events if it somehow did
        // not keeps the main space from going blank.
        var mainKey = featured?.Key ?? FeedKey.Events;

        // Under a replay nothing is featured on screen, so every feed is a card, the log's included:
        // a click on one is a way out of the replay.
        var replay = model.Replay;
        var cardKeys = feeds.Where(feed => replay is not null || feed.Key != mainKey).Select(feed => feed.Key).ToList();
        if (!cardKeys.SequenceEqual(_cards.Select(card => card.Key)))
        {
            Rebuild(cardKeys);
        }

        _replay.Visible = replay is not null;
        if (replay is not null)
        {
            _feed.Visible = false;
            _log.Visible = false;
            _replay.Show(PadWord(replay.Mission.Dock), replay, model.Lanes, snapshot, model.Simulation);
        }
        else if (mainKey.Pad is { } pad && featured?.Mission is { } mission)
        {
            _log.Visible = false;
            _feed.Visible = true;
            var news = LatestNaming(snapshot, pad);
            var report = MissionMonitorModel.ReportOf(mission, snapshot);

            // How it did against the trip before stands first. A replay has no such line, since the pad's later trips are not
            // what it was flown against.
            if (_context.Catalog.Stratum(mission.Site) is { } site && MissionMonitorModel.Compared(mission, site, snapshot.Missions) is { } comparison)
            {
                report = report.Prepend(comparison).ToList();
            }

            // A live feed's lines lead nowhere: there is no moment of a trip on screen to go to.
            _feed.Show(PadWord(pad), mission, ReportLine.Plain(report), news,
                news is null ? null : EventNews.Sentence(news, snapshot, _context.Catalog, about: pad));
        }
        else
        {
            _feed.Visible = false;
            _log.Visible = true;
            _log.OnSnapshot(snapshot);
        }

        var latest = model.LatestNews;
        var sentence = latest is null ? null : EventNews.Sentence(latest, snapshot, _context.Catalog);
        foreach (var card in _cards)
        {
            if (card.Key.IsEvents)
            {
                card.ShowEvents(model.UnseenEvents, latest, sentence);
            }
            else if (feeds.FirstOrDefault(feed => feed.Key == card.Key) is { } feed)
            {
                card.Show(feed, snapshot.Tick);
            }
        }
    }

    /// <summary>
    /// Brings the cards to <paramref name="keys"/>, only when the set of feeds shown as cards changes:
    /// a card that stays keeps its scene and the still it holds, a feed new to the gallery gets a card,
    /// and one that left it is freed, by queue, because a card's own click can be what changes the set.
    /// A card rebuilt per change would rebind its scene and draw its still again for a neighbour's sake.
    /// </summary>
    private void Rebuild(List<FeedKey> keys)
    {
        var kept = _cards.ToDictionary(card => card.Key);
        _cards.Clear();

        foreach (var key in keys)
        {
            if (kept.Remove(key, out var card))
            {
                _cards.Add(card);
                continue;
            }

            card = new MissionCard(_context.Catalog, key, key.Pad is { } pad ? PadWord(pad) : "EVENTS");
            card.Pressed += OnCardPressed;
            _cards.Add(card);
            _gallery.AddChild(card);
        }

        foreach (var departed in kept.Values)
        {
            _gallery.RemoveChild(departed);
            departed.QueueFree();
        }

        Arrange();
    }

    /// <summary>
    /// Sizes the cards (Decision 4): a square of the row's height, at most <see cref="MissionCard.MaxSide"/>.
    /// If the cards with their gaps would take more than <see cref="GalleryPermille"/> of the width,
    /// the side shrinks to fit, down to <see cref="MissionCard.MinSide"/>; a row shorter than that
    /// makes cards shorter still, which drop their stills and keep their words.
    /// </summary>
    private void Arrange()
    {
        var count = _cards.Count;
        _gallery.Visible = count > 0;

        if (count == 0)
        {
            _gallery.CustomMinimumSize = Vector2.Zero;
            return;
        }

        var gap = ShellPalette.SpaceMd;
        var side = Math.Min((int)_row.Size.Y, MissionCard.MaxSide);
        var budget = (int)(_row.Size.X * GalleryPermille / 1000f);

        if ((count * side) + (count * gap) > budget)
        {
            side = Math.Min(side, Math.Max(MissionCard.MinSide, (budget / count) - gap));
        }

        side = Math.Max(side, 0);
        _gallery.CustomMinimumSize = new Vector2((count * side) + ((count - 1) * gap), 0);

        for (var i = 0; i < count; i++)
        {
            var card = _cards[i];
            card.Position = new Vector2(i * (side + gap), 0);
            card.Size = new Vector2(side, side);
            card.SetSide(side);
        }
    }

    private void OnCardPressed(FeedKey key)
    {
        Model.Choose(key);

        if (key.Pad is { } pad)
        {
            // The shell hands the selection back to this panel (OnSelectionChanged), which features
            // the pad already chosen here. The inspector is then asked for, as the base graph and the
            // status bar ask after a selection: a selection alone leaves the inspector zone on whatever
            // panel it showed, and the spec's point is that the inspector shows the pad whose craft is
            // on screen (Decision 6).
            _context.Actions.SelectionChanged(new GraphSelection(GraphNodeKind.Executor, pad.Value));
            _context.Actions.InspectRequested();
        }

        Redraw();
    }

    /// <summary>
    /// A pad's short name, <c>PAD 1</c>, by its place among the vessel's pads: the order the feeds
    /// keep for good, so a pad's card and its header say the same number.
    /// </summary>
    private string PadWord(ExecutorId pad)
    {
        for (var i = 0; i < _pads.Count; i++)
        {
            if (_pads[i] == pad)
            {
                return $"PAD {i + 1}";
            }
        }

        return pad.Value.ToUpperInvariant();
    }

    /// <summary>The latest event with this pad as its subject that its ticker says (<see cref="EventNews.IsPadNews"/>): a launch, a cancel, a landing, the pad being built.</summary>
    private static SimEvent? LatestNaming(WorldSnapshot snapshot, ExecutorId pad)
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
}
