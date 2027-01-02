using System;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A modal screen on projector glass, as the campaign intro and the launch holoscreen are: the scrim over the whole
/// window, the <see cref="GlassSlab"/> that rises, the panel it rises onto, centred over a frame, the reveal in frame
/// time, and closing once. A screen fills the glass (<see cref="Fill"/>), sizes it (<see cref="Fit"/>) and draws its own
/// part of the reveal (<see cref="Reveal"/>).
/// <para>
/// A <see cref="Control"/> over the shell and never a <see cref="Window"/>: the frost samples <c>SCREEN_UV</c>, which
/// inside a second viewport samples nothing. The caller holds the shell's keys, and gives them back on <see cref="Closed"/>.
/// </para>
/// <para>
/// Which press finishes the reveal, and what a key does once the screen is whole, is each screen's own <c>_Input</c>: the
/// intro takes any key, and the launch screen lets the presenter's keys pass and has a picker for Esc to close first.
/// </para>
/// <para>
/// The demo's overlay is not one of these. It lives through the whole demo and shows a briefing only some of the time, so it
/// shares what a briefing needs and no more: <see cref="Scrim"/>, <see cref="Room"/>, <see cref="Mission"/>, <see cref="Centre"/> and <see cref="Skips"/>.
/// </para>
/// </summary>
public abstract partial class GlassScreen : Control
{
    private readonly Control _frame;
    private readonly bool _whole;
    private readonly bool _dashed;

    private ColorRect _scrim = null!;
    private GlassSlab _slab = null!;
    private PanelContainer _panel = null!;
    private Control[][] _rows = null!;
    private long _elapsedMs;

    /// <param name="frame">The control to centre on and fit inside. It outlives the screen.</param>
    /// <param name="whole">Opens with the reveal already over: the player turned decorative motion down.</param>
    /// <param name="dashed">The glass's edge in dashes, as <see cref="ProjectorGlass.Draw"/> says.</param>
    protected GlassScreen(Control frame, bool whole, bool dashed = false)
    {
        _frame = frame;
        _whole = whole;
        _dashed = dashed;
    }

    /// <summary>The screen has gone, by whichever way out. The caller gives the keyboard back.</summary>
    public event Action? Closed;

    /// <summary>
    /// The reveal is still playing, and a press now only finishes it. Read by the rehearsal's autopilot, which waits it out
    /// as a presenter waits for the glass: a press it made sooner would be spent on the reveal and its choice left unmade.
    /// </summary>
    public bool Revealing { get; private set; } = true;

    /// <summary>Whether the screen has closed, which it is for the rest of the frame that frees it.</summary>
    protected bool IsClosed { get; private set; }

    /// <summary>The whole reveal, in milliseconds.</summary>
    protected abstract long Total { get; }

    /// <summary>Fills the glass from the top, and answers the groups of controls that light in turn once it has settled.</summary>
    protected abstract Control[][] Fill(VBoxContainer column);

    /// <summary>
    /// The least size of the glass within <paramref name="room"/> (<see cref="Room"/>). Content that needs more height than
    /// that grows the glass rather than clip, so a screen whose glass is to keep its size fits its content here too.
    /// </summary>
    protected abstract Vector2 Fit(Vector2 room);

    /// <summary>
    /// Draws the reveal at <paramref name="elapsedMs"/>, the glass and its rows by <see cref="Raise"/>, and answers
    /// whether it is over.
    /// </summary>
    protected abstract bool Reveal(long elapsedMs);

    public override void _Ready()
    {
        // Anchors and offsets both: SetAnchorsPreset alone keeps the new control's empty rect, and a scrim of no size
        // dims nothing.
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        _scrim = Scrim(this);
        _slab = new GlassSlab();
        AddChild(_slab);

        // The glass is drawn on the panel's draw signal, which Godot emits after the (empty) stylebox and before any child.
        _panel = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        _panel.AddThemeStyleboxOverride("panel", ShellTheme.Projector());
        _panel.Draw += () => ProjectorGlass.Draw(_panel, new Rect2(Vector2.Zero, _panel.Size), _dashed);
        AddChild(_panel);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        _panel.AddChild(column);
        _rows = Fill(column);

        _frame.ItemRectChanged += Place;
        Place();

        if (_whole)
        {
            _elapsedMs = Total;
        }

        Drive();
    }

    public override void _ExitTree() => _frame.ItemRectChanged -= Place;

    /// <summary>
    /// Drawn while it reveals, and then placed, on every frame: the panel is laid out the frame after it is built, and a
    /// window resized under the screen moves the frame it stands on. A screen that places first says why.
    /// </summary>
    public override void _Process(double delta)
    {
        if (IsClosed)
        {
            return;
        }

        Advance(delta);
        Place();
    }

    /// <summary>Closes the screen, once: whoever asks, the caller hears of it before the screen is freed.</summary>
    public void Close()
    {
        if (IsClosed)
        {
            return;
        }

        IsClosed = true;
        Closed?.Invoke();
        QueueFree();
    }

    /// <summary>Plays one frame of the reveal, and nothing once it is over.</summary>
    protected void Advance(double delta)
    {
        if (Revealing)
        {
            _elapsedMs += FrameClock.StepMs(delta);
            Drive();
        }
    }

    /// <summary>
    /// Finishes the reveal at a press, which is spent on it: taken ahead of the GUI, so Enter or a click on the rising
    /// glass never also presses a button nobody has read.
    /// </summary>
    protected void Finish()
    {
        GetViewport().SetInputAsHandled();
        _elapsedMs = Total;
        Drive();
    }

    /// <summary>
    /// Draws the glass at one moment: the scrim dims as it rises, the slab stands in for the panel until it settles, and
    /// then the rows flicker on.
    /// </summary>
    protected void Raise(GlassMoment glass)
    {
        _scrim.Modulate = new Color(Colors.White, glass.RisePermille / 1000f);
        _panel.Modulate = glass.Stage == GlassStage.Rising ? Colors.Transparent : Colors.White;
        _slab.RiseOnto(_panel, glass.RisePermille);
        Light(_rows, glass.FlickerPermille);
    }

    /// <summary>Sizes the glass for the frame as it is now, and centres it there.</summary>
    protected void Place()
    {
        var frame = _frame.GetGlobalRect();
        _panel.CustomMinimumSize = Fit(Room(frame.Size));
        Centre(_panel, frame);
    }

    /// <summary>Where the light enters the glass, in global pixels, for a drawing on it to come up from (<see cref="LaserArt.Foot"/>).</summary>
    protected (Vector2 Left, Vector2 Right) Foot() => ProjectorGlass.Foot(_panel.GetGlobalRect());

    private void Drive() => Revealing = !Reveal(_elapsedMs);

    /// <summary>
    /// Lays a scrim over the whole of <paramref name="host"/>. It stops the mouse, because the shell behind is not for
    /// clicking while a panel is up, and it frosts under its dim colour, so its modulate fades both in together. The frost
    /// is square, because it covers the window, and at partial strength (<see cref="ShellPalette.ScrimFrostModulate"/>).
    /// </summary>
    public static ColorRect Scrim(Control host)
    {
        var scrim = new ColorRect { Color = ShellPalette.BgScrim, MouseFilter = MouseFilterEnum.Stop };
        scrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        host.AddChild(scrim);

        if (ShellBackdrop.CreateFrostMaterial() is { } frost)
        {
            scrim.AddChild(new FrostPane(scrim)
            {
                Name = "FrostPane",
                Material = frost,
                Radius = 0,
                ShowBehindParent = true,
                Modulate = ShellPalette.ScrimFrostModulate,
            });
        }

        return scrim;
    }

    /// <summary>The room a glass has over a frame of <paramref name="frame"/>: the frame less its inset and the emitter's reach.</summary>
    public static Vector2 Room(Vector2 frame) => new(
        frame.X - (2 * ShellPalette.Space2Xl),
        frame.Y - (2 * ShellPalette.Space2Xl) - ProjectorGlass.EmitterReach);

    /// <summary>
    /// The glass of a mission within <paramref name="room"/> (<see cref="MissionGlass"/>), which a briefing and a launch
    /// share: whoever shows a mission asks here and adds nothing of its own.
    /// </summary>
    public static Vector2 Mission(Vector2 room)
    {
        var (width, height) = MissionGlass.Size(room.X, room.Y);
        return new Vector2(width, height);
    }

    /// <summary>
    /// Centres <paramref name="panel"/> over <paramref name="frame"/> with the emitter's reach beneath it counted in, so
    /// the glass and its emitter together stand at the centre, and never above the frame's own inset. Back to its minimum
    /// first: a wrapped label asks for a tall box before it knows its width, and a control placed by position is only ever
    /// grown by layout.
    /// </summary>
    public static void Centre(Control panel, Rect2 frame)
    {
        panel.ResetSize();

        var free = frame.Size - panel.Size - new Vector2(0, ProjectorGlass.EmitterReach);
        var corner = frame.Position + new Vector2(free.X / 2, Mathf.Max(ShellPalette.Space2Xl, free.Y / 2));
        panel.Position = corner - panel.GetParentControl().GlobalPosition;
    }

    /// <summary>
    /// Lights groups of controls top to bottom at one point of the flicker. A group not yet on is transparent rather than
    /// hidden, so it keeps its place and the glass does not change height.
    /// </summary>
    public static void Light(Control[][] rows, int flickerPermille)
    {
        for (var row = 0; row < rows.Length; row++)
        {
            var on = GlassMotion.FlickerOn(flickerPermille, row, rows.Length);
            foreach (var control in rows[row])
            {
                control.Modulate = on ? Colors.White : Colors.Transparent;
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="event"/> finishes a reveal where a presenter may be at the keys: a key press other than
    /// theirs, or a mouse button press. An echo is not a press, so a held key finishes a reveal once and does not then
    /// reach a button through its repeats.
    /// </summary>
    public static bool Skips(InputEvent @event) => @event switch
    {
        InputEventKey { Pressed: true, Echo: false } key when ShellActions.IsPresenterKey(key.Keycode) => false,
        InputEventKey { Pressed: true, Echo: false } => true,
        InputEventMouseButton { Pressed: true } => true,
        _ => false,
    };
}
