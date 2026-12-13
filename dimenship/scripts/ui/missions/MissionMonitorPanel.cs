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
/// <see cref="MissionMonitorModel"/>'s, parked on <see cref="ShellContext.MissionMonitor"/> because
/// <see cref="Zone.Show"/> frees this panel on every switch; the events card's unseen count is the
/// model's for the same reason. The panel holds only what it draws.
/// It runs in any campaign: a launch shows its trip here whether or not a demo is running (Decision 10).
/// </para>
/// </summary>
public sealed partial class MissionMonitorPanel : PanelBase
{
    /// <summary>The most of the panel's width the gallery may take before its cards shrink, in permille.</summary>
    private const int GalleryPermille = 400;

    private readonly List<MissionCard> _cards = new();
    private List<FeedKey> _cardKeys = new();

    private ShellContext _context = null!;
    private IReadOnlyList<ExecutorId> _pads = Array.Empty<ExecutorId>();

    private HBoxContainer _row = null!;
    private MarginContainer _main = null!;
    private MissionFeedView _feed = null!;
    private EventLogPanel _log = null!;
    private Control _gallery = null!;

    private WorldSnapshot? _last;
    private GraphSelection? _lastSelection;

    /// <summary>
    /// The model this panel drew from last. A different instance means the world was replaced (a
    /// demo jump clears the parked model and the next read makes a new one), and the panel then
    /// forgets what it drew (<see cref="ForgetWorld"/>).
    /// </summary>
    private MissionMonitorModel? _drawnFrom;

    public override PanelId Id => ShellRoot.MissionMonitorId;

    public override string Title => "Missions";

    /// <summary>
    /// Whether a pad's feed with a mission under way is in the main space: the demo reads it to raise
    /// the console while a trip is on screen (Decision 9), and a landed trip featured for its result
    /// does not count.
    /// </summary>
    public bool FeaturedTrip { get; private set; }

    private MissionMonitorModel Model
    {
        get
        {
            var model = _context.MissionMonitor ??= new MissionMonitorModel(_pads);
            if (!ReferenceEquals(model, _drawnFrom))
            {
                if (_drawnFrom is not null)
                {
                    ForgetWorld();
                }

                _drawnFrom = model;
            }

            return model;
        }
    }

    /// <summary>
    /// The demo features the trip it raises the console for (spec Decision 9) through
    /// <c>DemoPorts.FeatureTrip</c>, rather than relying on the monitor's own rule for a launch,
    /// which keeps a launch a card whenever the presenter had chosen the log mid-trip. It is a
    /// selection of the pad, as a click on the graph is, and is drawn at once.
    /// </summary>
    public void Feature(ExecutorId pad)
    {
        Model.Select(pad);
        if (_last is not null)
        {
            Refresh(_last);
        }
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
        _pads = MissionMonitorModel.PadsOf(ShellContent.Catalog, ShellLaunch.Scenario ?? ShellContent.DefaultVessel);
        _lastSelection = context.CurrentSelection;

        _feed = new MissionFeedView(context.TripProgram) { Visible = false };
        _main.AddChild(_feed);

        _log = new EventLogPanel();
        _log.Embed();
        _main.AddChild(_log);
        _log.OnMount(context);
    }

    public override void OnUnmount() => _log.OnUnmount();

    /// <summary>
    /// Takes one snapshot: a pad selected since the last one is featured, the model observes the
    /// world, and the main space and the cards are drawn from what it decided. Also called with the
    /// same snapshot when the selection changes, so a pad picked on the graph is featured on that
    /// click and not a tick later.
    /// <para>
    /// A selection counts when it differs from the last one read, or when the snapshot comes again
    /// unchanged, which is the shell redelivering it for a selection: the graph reports a click on the
    /// pad already selected as a selection too. Without the second, a player who featured the log from
    /// its card and then clicked Launch Pad 1 on the graph, still selected from before, would see
    /// nothing happen.
    /// </para>
    /// </summary>
    public override void OnSnapshot(WorldSnapshot snapshot)
    {
        var redelivered = ReferenceEquals(snapshot, _last);
        _last = snapshot;

        var selection = _context.CurrentSelection;
        if (selection != _lastSelection || redelivered)
        {
            _lastSelection = selection;
            if (selection is { Kind: GraphNodeKind.Executor } picked && _pads.Contains(new ExecutorId(picked.Id)))
            {
                Model.Select(new ExecutorId(picked.Id));
            }
        }

        Model.Observe(snapshot);
        Refresh(snapshot);
    }

    /// <summary>
    /// Presents the featured trip at the driver's share of the next tick, every frame, so the scene
    /// glides between ticks and stands still while paused (<see cref="ShellContext.TickPhasePermille"/>).
    /// </summary>
    public override void _Process(double delta)
    {
        if (_last is not null && _feed.Visible)
        {
            _feed.Frame(delta, _last.Tick, _context.TickPhasePermille(), _context.MsPerTick());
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

        var cardKeys = feeds.Where(feed => feed.Key != mainKey).Select(feed => feed.Key).ToList();
        if (!cardKeys.SequenceEqual(_cardKeys))
        {
            Rebuild(cardKeys);
        }

        if (mainKey.Pad is { } pad && featured?.Mission is { } mission)
        {
            _log.Visible = false;
            _feed.Visible = true;
            _feed.Show(PadWord(pad), mission, LatestNaming(snapshot, pad));
            FeaturedTrip = MissionPhases.IsUnderWay(mission.Phase);
        }
        else
        {
            _feed.Visible = false;
            _log.Visible = true;
            _log.OnSnapshot(snapshot);
            FeaturedTrip = false;
        }

        var latest = snapshot.RecentEvents.Count > 0 ? snapshot.RecentEvents[^1] : null;
        foreach (var card in _cards)
        {
            if (card.Key.IsEvents)
            {
                card.ShowEvents(model.UnseenEvents, latest);
            }
            else if (feeds.FirstOrDefault(feed => feed.Key == card.Key) is { } feed)
            {
                card.Show(feed, snapshot.Tick);
            }
        }

    }

    /// <summary>
    /// The world was replaced under this panel, which a demo jump does without remounting it: the
    /// feed forgets its trip and every card is rebuilt, so a relaunch that re-mints a mission id the
    /// old world had is bound afresh (traced on, camera snapped, its own walk) and not drawn as the
    /// old trip. A future in-shell load gets the same by clearing the parked model.
    /// </summary>
    private void ForgetWorld()
    {
        _feed.Forget();
        Rebuild(new List<FeedKey>());
    }

    /// <summary>
    /// Replaces the cards, only when the set of feeds shown as cards changes: a card rebuilt per
    /// snapshot would rebind its scene and lose the still it holds. Freed by queue, because a card's
    /// own click can be what changes the set.
    /// </summary>
    private void Rebuild(List<FeedKey> keys)
    {
        foreach (var card in _cards)
        {
            _gallery.RemoveChild(card);
            card.QueueFree();
        }

        _cards.Clear();
        _cardKeys = keys;

        foreach (var key in keys)
        {
            var card = new MissionCard(key, key.Pad is { } pad ? PadWord(pad) : "EVENTS", _context.TripProgram);
            card.Pressed += OnCardPressed;
            _cards.Add(card);
            _gallery.AddChild(card);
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
            // The shell redelivers the snapshot to this panel on a selection, which refreshes it. The
            // inspector is then asked for, as the base graph and the status bar ask after a selection:
            // a selection alone leaves the inspector zone on whatever panel it showed, and the spec's
            // point is that the inspector shows the pad whose craft is on screen (Decision 6).
            _context.Actions.SelectionChanged(new GraphSelection(GraphNodeKind.Executor, pad.Value));
            _context.Actions.InspectRequested();
        }

        if (_last is not null)
        {
            Refresh(_last);
        }
    }

    /// <summary>
    /// A pad's short name, <c>PAD 1</c>, by its place among the scenario's pads: the order the feeds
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

    /// <summary>The latest event the kernel emitted with this pad as its subject: a launch, a cancel, a landing.</summary>
    private static SimEvent? LatestNaming(WorldSnapshot snapshot, ExecutorId pad)
    {
        for (var i = snapshot.RecentEvents.Count - 1; i >= 0; i--)
        {
            if (snapshot.RecentEvents[i].Subject == pad.Value)
            {
                return snapshot.RecentEvents[i];
            }
        }

        return null;
    }
}
