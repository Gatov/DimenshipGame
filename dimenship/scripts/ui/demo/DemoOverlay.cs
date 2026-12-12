using System.Collections.Generic;
using Dimenship.Core.Simulation;
using Dimenship.Core.Content;
using Dimenship.Core.State;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The demo director on screen: whichever of the briefing panel, the story plate and the corner
/// tracker the director's stage calls for, laid over the running shell. It owns the
/// <see cref="DemoDirector"/> and is the only thing that tells it anything, so the view and the
/// sequence cannot disagree about which beat is up.
/// <para>
/// A <see cref="Control"/> over the shell, never a <see cref="Window"/>, for the reason
/// <see cref="SettingsOverlay"/> gives: the briefing and the tracker are frosted, and the frost
/// shader samples against <c>SCREEN_UV</c>, which inside a second viewport samples nothing. It
/// takes its theme from the shell it is added to, because the demo only ever runs inside one.
/// </para>
/// <para>
/// Each view is built once and only shown or hidden. A stage or beat change swaps the view and
/// lays it out for the beat; any other snapshot only refreshes the ticks and the clock. Building a
/// view per snapshot would allocate a panel several times a second, and toggling visibility per
/// snapshot would reset a button under the presenter's cursor halfway through a click.
/// </para>
/// <para>
/// While a panel or a plate is up the shell's accelerators are suspended through
/// <see cref="ShellActions.Suspended"/>, as the settings menu does: Space must not pause a vessel
/// the player is not looking at. While tracking they are live, because tracking is the player
/// working that vessel. The root ignores the mouse throughout; the scrim and the plate are what
/// catch clicks, and only while they are shown.
/// </para>
/// <para>
/// A trip under way plays in a <see cref="MissionAnimation"/> at the centre view's foot (publisher
/// demo, Plan 5). It is a layer beside the tracker and not a <see cref="View"/>: the tracker stays
/// up through the trip, so "The craft is home" ticks in sight as the panel closes. It is shown
/// exactly while the director is tracking and <see cref="TripOnScreen.Pick"/> finds a trip at a site
/// with a scene, and hidden in the same <see cref="Present"/> as anything else comes up. It never
/// holds the accelerators: Space, the speed keys and F8 are what a presenter reaches for mid-trip.
/// </para>
/// </summary>
public sealed partial class DemoOverlay : Control
{
    /// <summary>The mission panel's widest, in pixels: past it a 1200x720 scene is wider than the eye takes in at once.</summary>
    private const float TripMaxWidth = 960f;

    /// <summary>The mission panel's share of the centre view's width, in permille, below <see cref="TripMaxWidth"/>.</summary>
    private const int TripWidthPermille = 600;

    private readonly ShellActions _actions;
    private readonly DemoDirector _director;
    private readonly Control _frame;
    private readonly DemoPorts _ports;

    private ColorRect _scrim = null!;
    private BriefingPanel _panel = null!;
    private StoryPlate _plate = null!;
    private ObjectiveTracker _tracker = null!;
    private MissionAnimation _animation = null!;

    private View _view = View.None;
    private int _beat = -1;
    private WorldSnapshot? _snapshot;
    private bool _suspending;
    private bool _finished;

    /// <summary>The trip on screen as of the last snapshot, and its site; both null while the panel is hidden.</summary>
    private MissionState? _mission;

    private StratumDefinition? _site;

    /// <summary>
    /// The last trip the panel was bound to and the speed set for. Kept while the panel is hidden,
    /// so a briefing that comes up mid-trip and goes again neither rebinds the trip nor sets the
    /// speed a second time over the presenter's own choice.
    /// </summary>
    private MissionId? _bound;

    /// <param name="frame">
    /// The control whose top-right corner the tracker sits in: the shell's centre view. The overlay
    /// covers the whole window and knows nothing else of the shell's layout, and the window's own
    /// corner belongs to the inspector, whose header the tracker used to cover.
    /// </param>
    /// <param name="director">
    /// Built by the caller, because the demo's director carries the debrief's resolver
    /// (<see cref="PublisherDemo.CreateDirector"/>) and the overlay is not the place that knows which.
    /// </param>
    /// <param name="ports">The shell's Programs mock, as far as the director watches or opens it.</param>
    public DemoOverlay(ShellActions actions, DemoDirector director, Control frame, DemoPorts ports)
    {
        _actions = actions;
        _director = director;
        _frame = frame;
        _ports = ports;
        Name = "DemoOverlay";
    }

    private enum View
    {
        None,
        Briefing,
        Plate,
        Tracker,
    }

    public override void _Ready()
    {
        // Anchors and offsets both: the overlay is already in the tree here, and SetAnchorsPreset
        // alone keeps the current rect, which for a new Control is empty, so every briefing
        // anchored to the bottom edge drew above the window and the tracker off its left side.
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        // Stop: while a briefing is up the shell behind it is dimmed and not for clicking, and a
        // click that fell through would select a node the player is not looking at.
        _scrim = new ColorRect { Color = ShellPalette.BgScrim, MouseFilter = MouseFilterEnum.Stop, Visible = false };
        _scrim.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_scrim);

        _panel = new BriefingPanel { Visible = false };
        _panel.HintRequested += OnHint;
        _panel.Acknowledged += OnAcknowledge;
        AddChild(_panel);

        _plate = new StoryPlate { Visible = false };
        _plate.Continued += OnAcknowledge;
        AddChild(_plate);

        _tracker = new ObjectiveTracker { Visible = false };
        AddChild(_tracker);

        // Stop: the panel covers the lower middle of the base graph, and a click on the glass that
        // fell through would select a node the presenter cannot see under it.
        _animation = new MissionAnimation { Visible = false, MouseFilter = MouseFilterEnum.Stop };
        AddChild(_animation);

        // The frame moves whenever a split is dragged or the window resized, and the tracker's
        // minimum changes with the rows a beat gives it, so it is placed again on either rather
        // than once. The mission panel likewise, and its minimum changes when a trip binds a scene
        // or falls back to its one line.
        _frame.ItemRectChanged += PlaceTracker;
        _tracker.MinimumSizeChanged += PlaceTracker;
        PlaceTracker();

        _frame.ItemRectChanged += PlaceTrip;
        _animation.MinimumSizeChanged += PlaceTrip;
        PlaceTrip();

        // Beat zero is on screen before the first snapshot arrives: the intro plate is the first
        // thing the demo shows, and it should not wait on the simulation to be shown it.
        Present();
    }

    /// <summary>
    /// Hands the director a new snapshot. It latches what the snapshot shows done and may move to
    /// the next beat; the view follows whatever the director then says.
    /// </summary>
    public void Deliver(WorldSnapshot snapshot)
    {
        if (_finished)
        {
            return;
        }

        _snapshot = snapshot;
        Observe(snapshot);
        Present();
    }

    /// <summary>
    /// The program is read afresh on every observation and never held: the director captures the
    /// one a trip launched with, and a program converted once and kept would judge a fix the player
    /// made after the craft left.
    /// </summary>
    private void Observe(WorldSnapshot snapshot) =>
        _director.Observe(snapshot, _ports.Program(), _ports.ProgramOpen());

    /// <summary>
    /// Whether a panel or a plate is up, which is to say whether this overlay is what holds the
    /// accelerators off. <see cref="ShellActions.Suspended"/> is one flag with two writers, this
    /// overlay and the settings menu, so the settings menu cannot lift it on close without asking:
    /// a beat that completes under the menu raises a briefing whose <see cref="Suspend"/> changes
    /// nothing (the menu already set the flag), and the menu closing would then hand the keyboard
    /// to a vessel the presenter is not looking at.
    /// </summary>
    public bool HoldsInput => _suspending;

    /// <summary>
    /// While a briefing or plate is up, a plain Space still pauses the vessel and does nothing else.
    /// Both views grab keyboard focus on their button, and Godot's <c>ui_accept</c> includes Space,
    /// so the focused button would consume it before <see cref="ShellActions.Handle"/> ever saw it:
    /// a presenter reaching for Space to stop the clock under a briefing would acknowledge it
    /// unread, in front of a publisher, and time would keep running. The accelerators are suspended
    /// here, so nothing else could pause. This runs ahead of the GUI, takes the press, and routes it
    /// to the shell's own pause command; Enter still acknowledges through the focused button. While
    /// tracking, nothing is held and Space reaches the shell's binding as it always did.
    /// </summary>
    public override void _Input(InputEvent @event)
    {
        if (!HoldsInput
            || @event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space } key
            || key.CtrlPressed || key.AltPressed || key.ShiftPressed || key.MetaPressed)
        {
            return;
        }

        GetViewport().SetInputAsHandled();
        _actions.PauseToggled();
    }

    /// <summary>
    /// Gives the keyboard back if the overlay leaves the tree with a panel still up, such as when
    /// the shell is closed mid-briefing. Only if this overlay is the one holding it: an overlay
    /// leaving while tracking never suspended anything, and must not lift a suspension the
    /// settings menu holds.
    /// </summary>
    public override void _ExitTree()
    {
        Suspend(false);

        // The centre view outlives the overlay, which frees itself after the last beat and is
        // replaced on every presenter jump; a handler left on it would be called on a freed node
        // the next time a split moved.
        _frame.ItemRectChanged -= PlaceTracker;
        _frame.ItemRectChanged -= PlaceTrip;
    }

    /// <summary>
    /// Draws the trip on screen at this frame's moment. Per frame rather than per snapshot, because
    /// at ×5 a tick lasts twelve frames and the bot would step rather than walk; the moment is still
    /// the kernel's, from the delivered tick and the driver's fraction of the next, so pausing,
    /// a speed change or F8 cannot put the picture out of step with the mission.
    /// </summary>
    public override void _Process(double delta)
    {
        if (_finished || _mission is null || _site is null || _snapshot is null)
        {
            return;
        }

        // Null only for a cancelled or lost trip, which Pick never answers.
        if (TripClock.Of(_mission, _site, _snapshot.Tick, _ports.TickPhasePermille()) is { } moment)
        {
            _animation.Present(moment);
        }
    }

    /// <summary>
    /// Puts the tracker in the centre view's top-right corner, inset as the briefing is from the
    /// bottom edge, and grown leftward from there.
    /// </summary>
    private void PlaceTracker()
    {
        // Back to its minimum first. A control placed by position is only ever grown by layout,
        // never shrunk, and a wrapped label asks for a tall box before it knows its width: left
        // alone, the tracker stayed the height of the whole centre view, a slab of glass over it.
        _tracker.ResetSize();

        var frame = _frame.GetGlobalRect();
        var corner = new Vector2(
            frame.End.X - _tracker.Size.X - ShellPalette.Space2Xl,
            frame.Position.Y + ShellPalette.Space2Xl);
        _tracker.Position = corner - GlobalPosition;
    }

    /// <summary>
    /// Puts the mission panel at the centre view's bottom centre, inset as the tracker is from its
    /// corner: the smaller of 60% of the view's width and <see cref="TripMaxWidth"/>, and as tall as
    /// the scene's aspect at that width plus the header (<see cref="MissionAnimation.FitWidth"/>).
    /// </summary>
    private void PlaceTrip()
    {
        var frame = _frame.GetGlobalRect();
        var width = Mathf.Min(frame.Size.X * TripWidthPermille / 1000f, TripMaxWidth);

        // A height of zero is raised to the panel's minimum, which FitWidth has just set, so the
        // panel is never left at a taller height an earlier scene or a wider frame gave it.
        _animation.FitWidth(width);
        _animation.Size = new Vector2(width, 0);

        var corner = new Vector2(
            frame.Position.X + ((frame.Size.X - _animation.Size.X) / 2),
            frame.End.Y - _animation.Size.Y - ShellPalette.Space2Xl);
        _animation.Position = corner - GlobalPosition;
    }

    /// <summary>
    /// Shows <paramref name="node"/> or hides it, and leaves it alone when it already is. Setting
    /// <c>Visible</c> to what it already is emits nothing today, but every view here is shown from
    /// a path that runs per snapshot, and the rule this keeps is that nothing on screen is touched
    /// by a snapshot that changed nothing about it.
    /// </summary>
    internal static void SetShown(CanvasItem node, bool visible)
    {
        if (node.Visible != visible)
        {
            node.Visible = visible;
        }
    }

    private void OnHint()
    {
        _director.ShowHint();
        Present();
    }

    /// <summary>
    /// ACKNOWLEDGE and CONTINUE both. After acknowledging, the director is handed the last
    /// snapshot again, so a directive whose objectives the vessel already meets moves on at once.
    /// Waiting for the next snapshot would leave a finished checklist in the corner for as long as
    /// the simulation stays paused, and a new campaign starts paused. Observing a snapshot twice is
    /// harmless: the latch only ever sets.
    /// </summary>
    private void OnAcknowledge()
    {
        // A beat that sends the presenter to a program does so on the press that closes its
        // briefing, and only a briefing that the director takes: after tracking began, the same
        // beat's key would reopen the program on every stray press.
        var opens = _director.Stage == DirectorStage.Briefing ? _director.Current.OpensProgram : null;
        _director.Acknowledge();

        if (opens is not null)
        {
            _ports.OpenProgram(opens);
        }

        if (_snapshot is not null)
        {
            Observe(_snapshot);
        }

        Present();
    }

    private void Present()
    {
        if (_finished)
        {
            return;
        }

        if (_director.Stage == DirectorStage.Finished)
        {
            Finish();
            return;
        }

        var beat = _director.Current;
        var view = _director.Stage == DirectorStage.Tracking
            ? View.Tracker
            : beat.Kind == BeatKind.Plate ? View.Plate : View.Briefing;

        if (view != _view || _director.Index != _beat)
        {
            Swap(view, beat);
        }

        Refresh(beat);
        ShowTrip();
    }

    /// <summary>
    /// Shows the trip under way, or hides the panel. A trip first on screen is bound to the timeline
    /// of the program it launched with, as the debrief judges it, and the vessel is set running at
    /// the demo speed, once per trip: a presenter who then pauses or picks another speed keeps that
    /// choice, and the animation follows the ticks either way.
    /// </summary>
    private void ShowTrip()
    {
        var mission = _director.Stage == DirectorStage.Tracking && _snapshot is { } snapshot
            ? TripOnScreen.Pick(snapshot, DemoTimelines.Sites)
            : null;
        var site = mission is null ? null : ShellContent.Catalog.Stratum(mission.Site);

        if (mission is null || site is null)
        {
            _mission = null;
            _site = null;
            SetShown(_animation, false);
            return;
        }

        if (mission.Id != _bound)
        {
            // Pick only answers sites DemoTimelines has a scene for, so For is never null here.
            var timeline = DemoTimelines.For(site.Id, _director.ProgramOf(mission.Id) ?? _ports.Program())!;
            _animation.Bind(site, timeline);
            _bound = mission.Id;
            PlaceTrip();
            _ports.RunTrip();
        }

        _mission = mission;
        _site = site;
        SetShown(_animation, true);
    }

    /// <summary>
    /// Lays the new view out for the beat and shows it alone. The only place anything here is
    /// built after <c>_Ready</c>, and it runs a handful of times in the whole demo.
    /// </summary>
    private void Swap(View view, Beat beat)
    {
        _view = view;
        _beat = _director.Index;

        switch (view)
        {
            case View.Briefing when beat.Kind == BeatKind.Debrief:
                _panel.BindDebrief(beat, _director.LastDebrief);
                break;
            case View.Briefing:
                _panel.Bind(beat);
                break;
            case View.Plate:
                _plate.Bind(beat);
                break;
            case View.Tracker:
                _tracker.Bind(beat);
                break;
        }

        SetShown(_scrim, view == View.Briefing);
        SetShown(_panel, view == View.Briefing);
        SetShown(_plate, view == View.Plate);
        SetShown(_tracker, view == View.Tracker);
        Suspend(view != View.Tracker);

        if (view == View.Briefing)
        {
            _panel.FocusDefault();
        }
        else if (view == View.Plate)
        {
            _plate.FocusDefault();
        }
    }

    private void Refresh(Beat beat)
    {
        switch (_view)
        {
            case View.Briefing:
                // A debrief offers its hint only once the trip has failed twice: the first
                // failure is the demo's point, and a recovery needs none.
                var hasHint = beat.Hint is not null
                              && (beat.Kind != BeatKind.Debrief || _director.DebriefHintAvailable);
                _panel.Refresh(_director.Ticks, _director.HintShown, hasHint, _snapshot?.Tick);
                break;
            case View.Tracker:
                _tracker.Refresh(_director.Ticks);
                break;
        }
    }

    /// <summary>
    /// The last beat is done: the keyboard goes back to the shell and the overlay goes. Queued
    /// rather than immediate, because the last press arrives inside CONTINUE's own signal.
    /// </summary>
    private void Finish()
    {
        _finished = true;
        Suspend(false);
        SetShown(_animation, false);
        QueueFree();
    }

    private void Suspend(bool suspended)
    {
        if (_suspending == suspended)
        {
            return;
        }

        _suspending = suspended;
        _actions.Suspended = suspended;
    }
}
