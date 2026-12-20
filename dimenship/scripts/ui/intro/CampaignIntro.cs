using System;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Shell;
using Dimenship.ShellModel;
using Dimenship.ShellModel.Story;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A scenario's intro over the paused vessel
/// (<c>docs/superpowers/specs/2026-12-12-projection-panel-and-campaign-intro-design.md</c>, Part 2):
/// the demo's glass, carrying the demo's kind of story plate. The shell dims and frosts behind it,
/// a <see cref="GlassSlab"/> rises onto the place the panel will stand, the heading flickers on,
/// and then the paragraphs play as a plate does, each drawing traced and its sentence lit in turn
/// (<see cref="GlassPlateMotion"/>). BEGIN closes it.
/// <para>
/// The lawyer's chat (launch holoscreen spec, Decision 10) is told on the same glass, its messages where an
/// intro's sentences stand: a plate is what an intro is, and a second overlay for it would be a second rendering of the story to drift.
/// It closes on CONTINUE rather than BEGIN, and offers a command beside it, GO TO LAUNCH PAD, which
/// raises <see cref="Commanded"/> and then closes as the close button does, so the caller learns which
/// way the player left before it learns that they left. The caller does what the command means; the
/// glass only says it was pressed, and knows nothing of pads.
/// </para>
/// <para>
/// It is built from the demo's parts rather than beside them: the slab, the frost, the briefing's
/// stylebox and <see cref="PlateFrame"/>, which the demo's <see cref="StoryPlate"/> draws with too.
/// The story's intro is told by both, and two renderings of one story would drift the first time
/// either was tuned. What it does not take is the director: an intro is read once and has nothing
/// to track, so it is its own small overlay and not a beat.
/// </para>
/// <para>
/// Modal, as the settings menu and a demo briefing are: a <see cref="Control"/> over the shell,
/// never a <see cref="Window"/> (the frost samples <c>SCREEN_UV</c>), with the shell's accelerators
/// suspended while it is up. The caller pauses the vessel and holds the keys; this lets them go by
/// raising <see cref="Closed"/>. While it reveals, any key or mouse press finishes the reveal and is
/// spent there, as in the demo, so Enter or a click on the rising glass never also presses BEGIN
/// unread. Once it is whole, Esc closes it as BEGIN does. With reduce motion on it opens whole.
/// </para>
/// </summary>
public sealed partial class CampaignIntro : Control
{
    /// <summary>
    /// The glass's widest, in pixels. The glass is 16:9 at whatever width the centre view allows up
    /// to this: stacked, four drawings over four sentences made a portrait pane narrower than the
    /// demo's briefing beside it, so the sentences now stand beside the drawings.
    /// </summary>
    private const float MaxWidth = 1100f;

    /// <summary>The sentences' column as a share of the glass's width, and its bounds: a reading measure beside the drawings.</summary>
    private const float ColumnShare = 0.4f;

    private const float ColumnMin = 300f;

    private const float ColumnMax = 440f;

    /// <summary>The drawings' shortest: below it the intro's four quarter-canvas panels stop reading as pictures.</summary>
    private const float ArtMinHeight = 158f;

    private readonly string _kicker;
    private readonly string _title;

    /// <summary>Lays the story out on the plate, once it is built: an intro's paragraphs or a chat's messages.</summary>
    private readonly Action<PlateFrame> _tell;

    private readonly Control _frame;
    private readonly GlassPace _pace;
    private readonly bool _whole;
    private readonly string _closeText;
    private readonly string? _commandText;
    private readonly string _note;

    private ColorRect _scrim = null!;
    private GlassSlab _slab = null!;
    private PanelContainer _panel = null!;
    private PlateFrame _plate = null!;
    private Control[][] _rows = null!;
    private Button _begin = null!;
    private Button? _command;

    private long _elapsedMs;
    private bool _revealing = true;
    private bool _closed;

    /// <summary>A scenario's intro: its paragraphs, BEGIN, and no command beside it.</summary>
    /// <param name="intro">What to tell.</param>
    /// <param name="frame">The control to centre on: the shell's centre view, the base graph the intro is read over.</param>
    /// <param name="pace">
    /// <see cref="GlassPace.First"/> for a new game, <see cref="GlassPace.Later"/> when the player asks
    /// for it again from the Vessel menu, as a demo's later briefings are quicker than its first.
    /// </param>
    /// <param name="whole">Opens with the reveal already over: the player turned decorative motion down.</param>
    public CampaignIntro(ScenarioIntro intro, Control frame, GlassPace pace, bool whole)
        : this(
            intro.Kicker,
            intro.Title,
            plate => plate.Bind(
                intro.Body.Where(p => p.Art is not null).Select(p => StoryArt.PathOf(p.Art!)).ToList(),
                intro.Body.Select(p => p.Text).ToList()),
            frame,
            pace,
            whole,
            closeText: "BEGIN",
            commandText: null,
            note: "VESSEL MENU \u203a INTRODUCTION SHOWS THIS AGAIN")
    {
    }

    /// <summary>
    /// A chat met mid-campaign, the lawyer's. Its messages arrive one at a time and stay as long as each takes to read,
    /// as they do on the demo's plate.
    /// </summary>
    /// <param name="chat">What to tell.</param>
    /// <param name="frame">As the intro's.</param>
    /// <param name="pace">As the intro's.</param>
    /// <param name="whole">As the intro's.</param>
    /// <param name="closeText">The close button's word: CONTINUE, where a scenario's intro says BEGIN.</param>
    /// <param name="commandText">
    /// A second button beside the close, or none: the lawyer's GO TO LAUNCH PAD. Pressed, it raises
    /// <see cref="Commanded"/> and then closes.
    /// </param>
    /// <param name="note">
    /// The footer's line, where the player finds this again. The intro's is the Vessel menu's
    /// Introduction, and a plate with its own menu entry says that entry instead, because a note
    /// pointing at the intro under the lawyer's message would send the player to the wrong story.
    /// </param>
    public CampaignIntro(
        StoryChat chat, Control frame, GlassPace pace, bool whole, string closeText, string? commandText, string note)
        : this(chat.Kicker, chat.Title, plate => plate.BindChat(chat), frame, pace, whole, closeText, commandText, note)
    {
    }

    private CampaignIntro(
        string kicker,
        string title,
        Action<PlateFrame> tell,
        Control frame,
        GlassPace pace,
        bool whole,
        string closeText,
        string? commandText,
        string note)
    {
        _kicker = kicker;
        _title = title;
        _tell = tell;
        _frame = frame;
        _pace = pace;
        _whole = whole;
        _closeText = closeText;
        _commandText = commandText;
        _note = note;
        Name = "CampaignIntro";
    }

    /// <summary>The glass has gone: the close button, the command or Esc. The caller gives the keyboard back.</summary>
    public event Action? Closed;

    /// <summary>
    /// The command button was pressed. Raised before <see cref="Closed"/>, so the caller knows which
    /// way the player left by the time the glass has gone, and can act on it after giving the keys back.
    /// </summary>
    public event Action? Commanded;

    public override void _Ready()
    {
        // Anchors and offsets both, as the demo overlay does: SetAnchorsPreset alone keeps the new
        // control's empty rect, and a scrim of no size dims nothing.
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        // Stop: the vessel behind is not for clicking while the intro is up.
        _scrim = new ColorRect { Color = ShellPalette.BgScrim, MouseFilter = MouseFilterEnum.Stop };
        _scrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_scrim);

        if (ShellBackdrop.CreateFrostMaterial() is { } scrimFrost)
        {
            _scrim.AddChild(new FrostPane(_scrim)
            {
                Name = "FrostPane",
                Material = scrimFrost,
                Radius = 0,
                ShowBehindParent = true,
                Modulate = ShellPalette.ScrimFrostModulate,
            });
        }

        _slab = new GlassSlab();
        AddChild(_slab);

        // The demo briefing's projector glass, drawn beneath the panel's children on its draw signal,
        // which Godot emits after the (empty) stylebox and before any child.
        _panel = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        _panel.AddThemeStyleboxOverride("panel", ShellTheme.Projector());
        _panel.Draw += () => ProjectorGlass.Draw(_panel, new Rect2(Vector2.Zero, _panel.Size));
        AddChild(_panel);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        _panel.AddChild(column);

        // The kicker and title as a briefing's are, so the two projections read as one console.
        var kicker = ShellTheme.Text(_kicker, ShellTheme.Caption);
        kicker.AddThemeColorOverride("font_color", ShellPalette.Projection);
        kicker.AddThemeFontSizeOverride("font_size", ShellPalette.FontBody);
        column.AddChild(kicker);

        var title = ShellTheme.Text(_title, ShellTheme.Headline);
        column.AddChild(title);

        var divider = ShellTheme.Divider();
        column.AddChild(divider);

        _plate = new PlateFrame(new Vector2(ArtMinHeight * 16f / 9f, ArtMinHeight), ColumnMin, beside: true)
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        _tell(_plate);
        column.AddChild(_plate);

        // Wider with two buttons: each draws its corner brackets just outside itself, and at the
        // intro's spacing the brackets of neighbouring buttons met in the gap between them.
        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", _commandText is null ? ShellPalette.SpaceLg : ShellPalette.Space2Xl);
        column.AddChild(footer);

        var note = ShellTheme.Text(_note, ShellTheme.Note);
        note.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        note.VerticalAlignment = VerticalAlignment.Center;
        footer.AddChild(note);

        // The command stands before the close, so the close is the last thing on the glass and the
        // button that has the focus, as BEGIN does: Enter on a whole plate continues and never
        // travels anywhere the player did not choose.
        if (_commandText is not null)
        {
            _command = new Button { Text = _commandText };
            ShellTheme.ApplyProjected(_command);
            _command.Pressed += Command;
            footer.AddChild(_command);
        }

        _begin = new Button { Text = _closeText };
        ShellTheme.ApplyProjected(_begin);
        _begin.Pressed += Close;
        footer.AddChild(_begin);

        // The rows the glass lights around the plate, top to bottom. The plate lights itself.
        _rows = new[]
        {
            new Control[] { kicker, title, divider },
            new Control[] { note },
        };

        _frame.ItemRectChanged += Place;
        Place();

        if (_whole)
        {
            _elapsedMs = Total;
        }

        Drive();
        _begin.CallDeferred(Control.MethodName.GrabFocus);
    }

    public override void _ExitTree() => _frame.ItemRectChanged -= Place;

    private long Total => GlassPlateMotion.Total(_pace, PlatePace.Default, _plate.Arts, _plate.Lines, _plate.HoldsMs);

    /// <summary>
    /// Finishes a reveal on any press, ahead of the GUI, and closes a whole intro on Esc. An echo is
    /// not a press, so a held key finishes the reveal once and does not then reach BEGIN through its
    /// repeats.
    /// </summary>
    public override void _Input(InputEvent @event)
    {
        if (_closed)
        {
            return;
        }

        if (_revealing && @event is InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true })
        {
            GetViewport().SetInputAsHandled();
            _elapsedMs = Total;
            Drive();
            return;
        }

        if (!_revealing && @event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
        {
            GetViewport().SetInputAsHandled();
            Close();
        }
    }

    /// <summary>
    /// Per frame, and placed every frame too: the panel is laid out the frame after it is built, and
    /// its height settles only once its wrapped sentences know their width, so the glass is aimed at
    /// where the panel is now rather than where it was first measured.
    /// </summary>
    public override void _Process(double delta)
    {
        if (_closed)
        {
            return;
        }

        if (_revealing)
        {
            _elapsedMs += FrameClock.StepMs(delta);
        }

        Place();
        Drive();
    }

    /// <summary>
    /// Draws the reveal at <see cref="_elapsedMs"/>: the scrim dims as the glass rises, the slab
    /// stands in for the panel until it settles, then the heading flickers on and the plate plays.
    /// </summary>
    private void Drive()
    {
        var moment = GlassPlateMotion.At(_pace, PlatePace.Default, _plate.Arts, _plate.Lines, _elapsedMs, _plate.HoldsMs);
        var glass = moment.Glass;

        _scrim.Modulate = new Color(Colors.White, glass.RisePermille / 1000f);
        _panel.Modulate = glass.Stage == GlassStage.Rising ? Colors.Transparent : Colors.White;

        var target = _panel.GetGlobalRect();
        target.Position -= GlobalPosition;
        _slab.Place(target, 0, glass.RisePermille);

        for (var row = 0; row < _rows.Length; row++)
        {
            var on = GlassMotion.FlickerOn(glass.FlickerPermille, row, _rows.Length);
            foreach (var control in _rows[row])
            {
                control.Modulate = on ? Colors.White : Colors.Transparent;
            }
        }

        // Held at nothing while the glass rises: the drawings' finished raster is drawn by the
        // projection shader, which ignores the panel's transparency.
        _plate.Show(moment.Plate);

        // Transparent and letting clicks through until the story is told, but focused throughout,
        // so the key that presses it is the one already under the player's finger.
        foreach (var button in Buttons)
        {
            button.Modulate = moment.Done ? Colors.White : Colors.Transparent;
            button.MouseFilter = moment.Done ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        }

        _revealing = !moment.Done;
    }

    /// <summary>
    /// Sizes the glass to 16:9 within the centre view, less its inset and the emitter's reach, up to
    /// <see cref="MaxWidth"/>; gives the sentences their column and the drawings the rest of the
    /// width, at 16:9; and centres the glass and its emitter on the view. On a small window the
    /// sentences can need more height than 16:9 gives, and the glass then grows taller rather than
    /// clip them.
    /// </summary>
    private void Place()
    {
        var frame = _frame.GetGlobalRect();
        var room = frame.Size.Y - (2 * ShellPalette.Space2Xl) - ProjectorGlass.EmitterReach;
        var width = Mathf.Min(Mathf.Min(frame.Size.X - (2 * ShellPalette.Space2Xl), MaxWidth), room * 16f / 9f);
        var column = Mathf.Clamp(width * ColumnShare, ColumnMin, ColumnMax);
        var art = Mathf.Max(width - (3 * ShellPalette.Space2Xl) - column, ArtMinHeight * 16f / 9f);

        _plate.ColumnWidth = column;
        _plate.ArtSize = new Vector2(art, art * 9f / 16f);
        _panel.CustomMinimumSize = new Vector2(width, width * 9f / 16f);
        _panel.ResetSize();

        // Centred with the emitter's reach beneath it counted in, so the glass and its emitter
        // together stand at the centre; never above the view's own inset.
        var free = frame.Size - _panel.Size - new Vector2(0, ProjectorGlass.EmitterReach);
        var corner = frame.Position + new Vector2(free.X / 2, Mathf.Max(ShellPalette.Space2Xl, free.Y / 2));
        _panel.Position = corner - GlobalPosition;
    }

    /// <summary>The footer's buttons, the command first when there is one.</summary>
    private Button[] Buttons => _command is null ? new[] { _begin } : new[] { _command, _begin };

    private void Command()
    {
        if (_closed)
        {
            return;
        }

        Commanded?.Invoke();
        Close();
    }

    private void Close()
    {
        if (_closed)
        {
            return;
        }

        _closed = true;
        Closed?.Invoke();
        QueueFree();
    }
}
