using System;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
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
/// <see cref="SettingsOverlay"/> gives: the scrim behind a briefing and the tracker are frosted, and the frost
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
/// A trip under way plays in the console's Missions panel (<see cref="MissionMonitorPanel"/>), as
/// it does in any campaign, and not in a panel of the overlay's own (mission monitor spec,
/// Decision 9): two renderings of one trip would drift, and the meeting would show a view the game
/// does not have. What stays the demo's is the staging. On the snapshot that first picks a new trip
/// (<see cref="TripOnScreen.Pick"/>, while tracking) the overlay features it in the Missions panel,
/// raises the console for the audience (as it does for a replay) and sets the vessel running at the demo speed, once per trip; it lowers the console
/// again when that trip is no longer under way, and when the overlay goes (the last beat, or a
/// presenter jump). The tracker stays up under the inspector throughout, which the raised console does not cover,
/// so "The craft is home" ticks in sight as the craft lands. Nothing here holds the accelerators
/// during a trip: Space, the speed keys and F8 are what a presenter reaches for mid-trip.
/// </para>
/// <para>
/// A briefing or a plate is revealed rather than shown (publisher demo D3): a briefing's glass
/// rises as a <see cref="GlassSlab"/>, its art comes up and its rows flicker on, and a plate draws
/// its drawings and sentences in turn. Both are pure functions of elapsed frame time (<see cref="FrameClock"/>), which this
/// overlay accumulates in <c>_Process</c> and hands over each frame, so a pause of the vessel never
/// stalls a story and a skip is the same call with the whole reveal's length. The first briefing of
/// an overlay gets the full pace and every later one the quicker (<see cref="GlassPace"/>), because
/// a demo that repeated the full rise for every directive would feel slow, and D3 says it must
/// never. The overlay is rebuilt on a presenter jump, so the first briefing after one is full pace
/// again, as it would be in front of a fresh audience.
/// </para>
/// </summary>
public sealed partial class DemoOverlay : Control
{
    private readonly ShellActions _actions;
    private readonly DemoDirector _director;
    private readonly Control _frame;
    private readonly Control _glassFrame;
    private readonly Control _trackerSlot;
    private readonly DemoPorts _ports;

    private ColorRect _scrim = null!;
    private GlassSlab _slab = null!;
    private BriefingPanel _panel = null!;
    private StoryPlate _plate = null!;
    private ObjectiveTracker _tracker = null!;

    private View _view = View.None;
    private int _beat = -1;
    private WorldSnapshot? _snapshot;

    /// <summary>This overlay's hold on the shell's keys while a panel or a plate is up, null while tracking.</summary>
    private IDisposable? _keys;

    /// <summary>Whether the tracker was last placed with the Programs screen up, which is where its corner moves.</summary>
    private bool _placedOverPrograms;

    /// <summary>The shell's facts the director was last handed.</summary>
    private ShellFacts _facts;

    /// <summary>Frame milliseconds (<see cref="FrameClock"/>) into the reveal of the briefing or plate on screen.</summary>
    private long _revealMs;

    /// <summary>
    /// Whether a reveal is still playing: driven per frame, and the time any click or key finishes
    /// rather than reaches what is under it. Cleared once the reveal has settled, so a settled
    /// panel costs nothing per frame and a press reaches its buttons again.
    /// </summary>
    private bool _revealing;

    /// <summary>How many briefings this overlay has begun to reveal, which picks the pace of the next.</summary>
    private int _briefingsRevealed;

    /// <summary>The pace of the briefing on screen.</summary>
    private GlassPace _pace = GlassPace.First;

    /// <summary>
    /// Whether the scrim was already up when this briefing began, because the view before it was a
    /// briefing too. It then stays up rather than following the new rise from nothing: a
    /// scrim that dropped and dimmed again between two briefings would read as the shell flashing.
    /// </summary>
    private bool _scrimHeld;

    /// <summary>
    /// The last trip the speed was set for and the console raised for. Kept after the trip lands,
    /// so a briefing that comes up mid-trip and goes again neither sets the speed a second time
    /// over the presenter's own choice nor raises the console again.
    /// </summary>
    private MissionId? _bound;

    /// <summary>Whether <see cref="_bound"/> is under way, for which the console is raised (<see cref="StageConsole"/>).</summary>
    private bool _tripUnderWay;

    /// <param name="frame">
    /// The shell's centre view, whose top-right corner the tracker falls back to when its slot is hidden. The overlay
    /// covers the whole window and knows nothing else of the shell's layout.
    /// </param>
    /// <param name="glassFrame">
    /// The centre view and the console together, which a briefing is sized for and centred over, as the launch screen is.
    /// Never the centre view alone, whose height is the console's split to give: the glass would shrink and move with a
    /// console raised for a trip or dragged, and be another glass from one mission to the next.
    /// </param>
    /// <param name="trackerSlot">
    /// The empty control under the inspector zone that the tracker stands over and reserves its own
    /// height in, so it covers nothing (see <see cref="PlaceTracker"/>).
    /// </param>
    /// <param name="director">
    /// Built by the caller (<see cref="PublisherDemo.CreateDirector"/>), because a presenter's jump hands
    /// the overlay one it has already put back on a beat.
    /// </param>
    /// <param name="ports">What the overlay may read or change outside itself.</param>
    public DemoOverlay(
        ShellActions actions, DemoDirector director, Control frame, Control glassFrame, Control trackerSlot, DemoPorts ports)
    {
        _actions = actions;
        _director = director;
        _frame = frame;
        _glassFrame = glassFrame;
        _trackerSlot = trackerSlot;
        _ports = ports;
        Name = "DemoOverlay";
    }

    /// <summary>
    /// What the rehearsal's autopilot may see of the overlay: the beat on screen and which glass is
    /// up. Read by nothing else, and it allocates only when read, so a game that is not being rehearsed pays nothing
    /// for it. It is a read and never a handle: the autopilot acts through input, as a presenter
    /// does, and not through anything this overlay exposes. It reads finished once the publisher's demo is over, at
    /// Mara's reply (<see cref="PublisherDemo.DemoIsOver"/>), while the overlay itself goes on to the campaign's lessons.
    /// </summary>
    public DemoGlance Glance => new(
        _director.Current.Id,
        PublisherDemo.DemoIsOver(_director),
        _view == View.Briefing,
        _view == View.Plate,
        _revealing,
        _ports.TripFeatured(),
        TickedMask());

    /// <summary>The director's ticks as bits, for <see cref="DemoGlance.TickedMask"/>.</summary>
    private int TickedMask()
    {
        var mask = 0;
        var ticks = _director.Ticks;
        for (var i = 0; i < ticks.Count && i < 31; i++)
        {
            if (ticks[i])
            {
                mask |= 1 << i;
            }
        }

        return mask;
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

        _scrim = GlassScreen.Scrim(this);
        _scrim.Visible = false;

        // Beneath the panel: the slab is the glass rising onto the place the panel then appears in.
        _slab = new GlassSlab();
        AddChild(_slab);

        _panel = new BriefingPanel { Visible = false };
        _panel.HintRequested += OnHint;
        _panel.Acknowledged += OnAcknowledge;
        _panel.ScreenRequested += OnScreenRequested;
        AddChild(_panel);

        _plate = new StoryPlate { Visible = false };
        _plate.Continued += OnAcknowledge;
        AddChild(_plate);

        _tracker = new ObjectiveTracker { Visible = false };
        _tracker.ScreenRequested += OnScreenRequested;
        AddChild(_tracker);

        // The centre view moves whenever a split is dragged or the window resized (and when the console
        // is raised for a trip), and the tracker's minimum changes with the rows a beat gives it, so it is placed
        // again on either rather than once. The briefing's glass moves with the window and the inspector alone.
        _frame.ItemRectChanged += PlaceTracker;
        _glassFrame.ItemRectChanged += PlaceBriefing;
        _panel.MinimumSizeChanged += PlaceBriefing;
        _tracker.MinimumSizeChanged += PlaceTracker;

        // The slot is laid out a frame after the tracker asks it for room, and moves when the
        // window does; the tracker's showing and hiding is what takes and gives back that room.
        _trackerSlot.ItemRectChanged += PlaceTracker;
        _tracker.VisibilityChanged += PlaceTracker;
        PlaceBriefing();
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
        if (_director.Stage == DirectorStage.Finished)
        {
            return;
        }

        _snapshot = snapshot;
        Observe(snapshot);
        Present();
    }

    private void Observe(WorldSnapshot snapshot)
    {
        _facts = _ports.Facts();
        _director.Observe(snapshot, _facts);
    }

    /// <summary>
    /// Whether a panel or a plate is up, which is to say whether this overlay is what holds the
    /// accelerators off (<see cref="ModalLayer.Demo"/>).
    /// </summary>
    public bool HoldsInput => _keys is not null;

    /// <summary>
    /// While a briefing or plate is up, a plain Space still pauses the vessel and does nothing else.
    /// Both views grab keyboard focus on their button, and Godot's <c>ui_accept</c> includes Space,
    /// so the focused button would consume it before <see cref="ShellActions.Handle"/> ever saw it:
    /// a presenter reaching for Space to stop the clock under a briefing would acknowledge it
    /// unread, in front of a publisher, and time would keep running. The accelerators are suspended
    /// here, so nothing else could pause. This runs ahead of the GUI, takes the press, and routes it
    /// to the shell's own pause command; Enter still acknowledges through the focused button. While
    /// tracking, nothing is held and Space reaches the shell's binding as it always did.
    /// <para>
    /// While a reveal plays, any key press or mouse button press finishes it (D3: any click or key
    /// finishes the animation at once) and is spent there. It runs ahead of the GUI for the same
    /// reason Space does: Enter on the focused ACKNOWLEDGE, or a click landing on the rising glass,
    /// would otherwise also acknowledge a briefing nobody has read. Space finishes the reveal and
    /// still pauses, so the presenter's pause key means the same thing whenever it is pressed. F5 to
    /// F8 pass untouched to the shell, which dispatches them ahead of its suspension: a presenter
    /// who jumps mid-rise means the jump. An echo is not a press, so a held key finishes a reveal
    /// once and does not then reach a settled panel's button through its repeats.
    /// </para>
    /// </summary>
    public override void _Input(InputEvent @event)
    {
        var skips = _revealing && GlassScreen.Skips(@event);
        var pauses = HoldsInput && IsPlainSpace(@event);
        if (!skips && !pauses)
        {
            return;
        }

        GetViewport().SetInputAsHandled();
        if (skips)
        {
            FinishReveal();
        }

        if (pauses)
        {
            _actions.PauseToggled();
        }
    }

    private static bool IsPlainSpace(InputEvent @event) =>
        @event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space } key
        && !key.CtrlPressed && !key.AltPressed && !key.ShiftPressed && !key.MetaPressed;

    /// <summary>
    /// Gives the keyboard back if the overlay leaves the tree with a panel still up, such as when
    /// the shell is closed mid-briefing. Only if this overlay is the one holding it: an overlay
    /// leaving while tracking never suspended anything, and must not lift a suspension the
    /// settings menu holds.
    /// </summary>
    public override void _ExitTree()
    {
        Suspend(false);

        // A jump replaces this overlay and the last beat frees it: either way the trip it raised
        // the console for is no longer its to stage, and a console left raised would stay so for
        // the rest of the session.
        _ports.RaiseConsole(false);

        // The centre view outlives the overlay, which frees itself after the last beat and is
        // replaced on every presenter jump; a handler left on it would be called on a freed node
        // the next time a split moved.
        _frame.ItemRectChanged -= PlaceTracker;
        _glassFrame.ItemRectChanged -= PlaceBriefing;

        // The slot outlives the overlay too, and must not keep the room of a tracker that is gone.
        _trackerSlot.ItemRectChanged -= PlaceTracker;
        _trackerSlot.CustomMinimumSize = Vector2.Zero;
    }

    /// <summary>Drives a reveal while one plays, by frame time (<see cref="FrameClock"/>).</summary>
    public override void _Process(double delta)
    {
        if (_director.Stage == DirectorStage.Finished)
        {
            return;
        }

        // Fitting the camera to a draft, picking a bot on a replay and running a simulation change no snapshot, so while
        // the vessel is paused nothing would be delivered and the checklist would stand unticked over what the player
        // has just done.
        if (_snapshot is not null && _facts != _ports.Facts())
        {
            Deliver(_snapshot);
        }

        // Asked each frame and not on a snapshot: a paused vessel sends none, and the player opens Programs paused too.
        if (_placedOverPrograms != _ports.ProgramsShown())
        {
            PlaceTracker();
        }

        StageConsole();

        if (_revealing)
        {
            _revealMs += FrameClock.StepMs(delta);
            DriveReveal();
        }
    }

    /// <summary>
    /// Starts the reveal of the view just swapped in, from nothing: a new beat arriving mid-reveal
    /// starts its own rather than inheriting the old one's time, and nothing of the old one stays
    /// hidden, because every part of the new one is drawn from this moment on. Drawn at once, in
    /// the frame of the swap, so the panel is never on screen for a frame at full strength before
    /// it rises.
    /// </summary>
    private void StartReveal(View view, View was)
    {
        _revealMs = 0;
        _revealing = view is View.Briefing or View.Plate;
        _slab.Visible = false;

        if (view == View.Briefing)
        {
            _pace = _briefingsRevealed == 0 ? GlassPace.First : GlassPace.Later;
            _briefingsRevealed++;
            _scrimHeld = was == View.Briefing;
        }

        if (_revealing)
        {
            DriveReveal();
        }
    }

    /// <summary>Draws the reveal at <see cref="_revealMs"/>.</summary>
    private void DriveReveal()
    {
        switch (_view)
        {
            case View.Briefing:
                var moment = GlassMotion.At(_pace, _panel.HasArt, _revealMs);
                _panel.Reveal(moment);

                var dim = _scrimHeld ? 1f : moment.RisePermille / 1000f;
                _scrim.Modulate = new Color(Colors.White, dim);
                _slab.RiseOnto(_panel, moment.RisePermille);

                _revealing = moment.Stage != GlassStage.Settled;
                break;
            case View.Plate:
                _plate.Advance(_revealMs);
                _revealing = !_plate.Done;
                break;
        }
    }

    /// <summary>The whole reveal at once: a briefing to its settled moment, a plate to its end.</summary>
    private void FinishReveal()
    {
        if (_view == View.Plate)
        {
            _plate.Finish();
            _revealing = false;
            return;
        }

        _revealMs = GlassMotion.Total(_pace, _panel.HasArt);
        DriveReveal();
    }

    /// <summary>
    /// Sizes the briefing's glass and centres it where the launch screen's stands, so the glass of one mission is the
    /// glass of the next.
    /// </summary>
    private void PlaceBriefing()
    {
        var frame = _glassFrame.GetGlobalRect();
        _panel.Fit(GlassScreen.Room(frame.Size));
        GlassScreen.Centre(_panel, frame);
    }

    /// <summary>
    /// Puts the tracker over its slot at the foot of the side column, under the inspector, and has
    /// the slot hold exactly the room it takes, so the tracker covers nothing in any view.
    /// <para>
    /// It stood in the centre view's top-right corner before. That corner is empty on the base graph,
    /// but it is Robotics' header and the first controls of the Programs screen, and no one corner of the centre view is free in all three. With the side
    /// column hidden (the inspector collapsed) there is no slot to stand over, and the tracker goes
    /// back to that corner, inset as the briefing is. On the Programs screen it goes to the foot of that side instead,
    /// under the last of the blocks: at the top it would stand on the block the pad's lesson asks the player to drag.
    /// </para>
    /// </summary>
    private void PlaceTracker()
    {
        // Back to its minimum first. A control placed by position is only ever grown by layout,
        // never shrunk, and a wrapped label asks for a tall box before it knows its width: left
        // alone, the tracker stayed the height of the whole centre view, a slab of glass over it.
        _tracker.ResetSize();
        _placedOverPrograms = _ports.ProgramsShown();

        // The room is the tracker's height and a margin either side while it shows, and nothing
        // while a briefing or a plate is up. Setting a minimum to what it already is emits nothing,
        // so the slot's own rect change, which calls this again, settles in one pass.
        var room = _tracker.Visible ? _tracker.Size.Y + (2 * ShellPalette.SpaceMd) : 0f;
        _trackerSlot.CustomMinimumSize = new Vector2(0, room);

        Vector2 corner;
        if (_trackerSlot.IsVisibleInTree())
        {
            var slot = _trackerSlot.GetGlobalRect();
            corner = new Vector2(
                slot.Position.X + Mathf.Max(0f, (slot.Size.X - _tracker.Size.X) / 2f),
                slot.Position.Y + ShellPalette.SpaceMd);
        }
        else
        {
            var frame = _frame.GetGlobalRect();
            corner = new Vector2(
                frame.End.X - _tracker.Size.X - ShellPalette.Space2Xl,
                _placedOverPrograms
                    ? frame.End.Y - _tracker.Size.Y - ShellPalette.Space2Xl
                    : frame.Position.Y + ShellPalette.Space2Xl);
        }

        _tracker.Position = corner - GlobalPosition;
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
        // The press records the beat's story flags, before the director moves on, so the lawyer's
        // request has opened the day-behind site by the time the next directive names it. Asked of the beat
        // against the latest snapshot, which is what the playthrough asks, so neither records twice.
        if (_director.Stage == DirectorStage.Briefing && _snapshot is not null)
        {
            foreach (var flag in _director.Current.FlagsToRecord(_snapshot))
            {
                _ports.RecordStoryFlag(flag);
            }
        }

        _director.Acknowledge();

        if (_snapshot is not null)
        {
            Observe(_snapshot);
        }

        Present();
    }

    /// <summary>
    /// The button to the step's screen. On a briefing it acknowledges first, since going to do the work is taking the order,
    /// and the shell under a briefing answers nothing. The screen is asked for afterwards and not carried by the press: the
    /// vessel may already meet the first step, or the whole beat, and then the next briefing is up and nothing is opened.
    /// </summary>
    private void OnScreenRequested()
    {
        var beat = _director.Index;
        if (_director.Stage == DirectorStage.Briefing)
        {
            OnAcknowledge();
        }

        if (_director.Stage == DirectorStage.Tracking && _director.Index == beat
            && _director.Current.ScreenFor(_director.Ticks) is { } screen)
        {
            _ports.OpenScreen(screen);
        }
    }

    private void Present()
    {
        if (_director.Stage == DirectorStage.Finished)
        {
            Finish();
            return;
        }

        // A briefing that words itself by the world waits for the first snapshot of it, which a jump delivers straight after this overlay is
        // made. Laid out before, it would stand with the words of another world, since a view is laid out once.
        var beat = _director.Current;
        if (_snapshot is null && beat.OtherBodies.Count > 0)
        {
            return;
        }

        var view = _director.Stage == DirectorStage.Tracking
            ? View.Tracker
            : beat.Kind == BeatKind.Directive ? View.Briefing : View.Plate;

        if (view != _view || _director.Index != _beat)
        {
            Swap(view, beat);
        }

        Refresh(beat);
        FollowTrip();
    }

    /// <summary>
    /// Stages the demo's trips: lowers the console once the trip it was raised for is no longer
    /// under way (landed, or cancelled before it left), and on the snapshot that first picks a new
    /// trip while tracking, features it in the Missions panel, raises the console and sets the vessel
    /// running at the demo speed. Once per trip: a presenter who then pauses, picks another speed or
    /// features another card keeps that choice. The trip itself is drawn by the Missions panel, which
    /// the overlay tells which feed to feature (<see cref="DemoPorts.FeatureTrip"/>) rather than
    /// trusting the monitor's own rule for a launch, and the rehearsal reads whether it is on screen
    /// from there (<see cref="DemoPorts.TripFeatured"/>).
    /// </summary>
    private void FollowTrip()
    {
        if (_tripUnderWay && _bound is { } bound && _snapshot is { } now)
        {
            _tripUnderWay = now.Mission(bound) is { } trip && MissionPhases.IsUnderWay(trip.Phase);
        }

        var mission = _director.Stage == DirectorStage.Tracking && _snapshot is { } snapshot
            ? TripOnScreen.Pick(snapshot, SiteTimelines.Sites)
            : null;

        if (mission is not null && mission.Id != _bound)
        {
            _bound = mission.Id;
            _tripUnderWay = true;
            _ports.FeatureTrip(mission.Dock);
            _ports.RunTrip();
        }

        StageConsole();
    }

    /// <summary>
    /// The console raised while the bound trip is under way or a replay is up, and back down after. Asked every frame, because a replay is opened
    /// and closed, and a view changed, with no snapshot. A replay gives way to the Programs screen: the lesson goes from why the bots ran straight
    /// to the block that sent them home, and the editor needs the room more than a picture already read.
    /// </summary>
    private void StageConsole() => _ports.RaiseConsole(_tripUnderWay || (_ports.ReplayShown() && !_ports.ProgramsShown()));

    /// <summary>
    /// Lays the new view out for the beat and shows it alone. The only place anything here is
    /// built after <c>_Ready</c>, and it runs a handful of times in the whole demo.
    /// </summary>
    private void Swap(View view, Beat beat)
    {
        var was = _view;
        _view = view;
        _beat = _director.Index;

        switch (view)
        {
            case View.Briefing:
                _panel.Bind(beat, _snapshot is { } world ? beat.BodyOn(world) : beat.Body);
                break;
            case View.Plate:
                _plate.Bind(beat);
                break;
            case View.Tracker:
                _tracker.Bind(beat);
                break;
        }

        _scrim.Visible = view == View.Briefing;
        _panel.Visible = view == View.Briefing;
        _plate.Visible = view == View.Plate;
        _tracker.Visible = view == View.Tracker;
        Suspend(view != View.Tracker);

        if (view == View.Briefing)
        {
            _panel.FocusDefault();
        }
        else if (view == View.Plate)
        {
            _plate.FocusDefault();
        }

        StartReveal(view, was);
    }

    private void Refresh(Beat beat)
    {
        switch (_view)
        {
            case View.Briefing:
                _panel.Refresh(beat, _director.Ticks, _director.HintShown, _snapshot?.Tick);
                break;
            case View.Tracker:
                _tracker.Refresh(beat, _director.Ticks);
                break;
        }
    }

    /// <summary>
    /// The last beat is done: the keyboard goes back to the shell and the overlay goes. Queued
    /// rather than immediate, because the last press arrives inside CONTINUE's own signal.
    /// </summary>
    private void Finish()
    {
        _revealing = false;
        Suspend(false);
        _slab.Visible = false;
        _ports.RaiseConsole(false);
        QueueFree();
    }

    private void Suspend(bool suspended)
    {
        if (HoldsInput == suspended)
        {
            return;
        }

        if (!suspended)
        {
            _keys?.Dispose();
            _keys = null;
            return;
        }

        // Held before the launch screen closes, so the keys are never free between the two. A briefing or plate is never
        // drawn under that screen (DemoPorts.MakeWay).
        _keys = _actions.Modals.Open(ModalLayer.Demo);
        _ports.MakeWay();
    }
}
