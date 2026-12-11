using System.Collections.Generic;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Demo;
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
/// </summary>
public sealed partial class DemoOverlay : Control
{
    private readonly ShellActions _actions;
    private readonly DemoDirector _director;
    private readonly Control _frame;
    private readonly DemoPorts _ports;

    private ColorRect _scrim = null!;
    private BriefingPanel _panel = null!;
    private StoryPlate _plate = null!;
    private ObjectiveTracker _tracker = null!;

    private View _view = View.None;
    private int _beat = -1;
    private WorldSnapshot? _snapshot;
    private bool _suspending;
    private bool _finished;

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

        // The frame moves whenever a split is dragged or the window resized, and the tracker's
        // minimum changes with the rows a beat gives it, so it is placed again on either rather
        // than once.
        _frame.ItemRectChanged += PlaceTracker;
        _tracker.MinimumSizeChanged += PlaceTracker;
        PlaceTracker();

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

        // The centre view outlives the overlay, which frees itself after the last beat; a handler
        // left on it would be called on a freed node the next time a split moved.
        _frame.ItemRectChanged -= PlaceTracker;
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
