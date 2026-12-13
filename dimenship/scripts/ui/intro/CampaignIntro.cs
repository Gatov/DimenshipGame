using System;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Shell;
using Dimenship.ShellModel;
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
    /// <summary>The sentences' width: the story plate's reading measure.</summary>
    private const int ColumnWidth = 560;

    /// <summary>The drawings' tallest, at 16:9. A little under the story plate's, because here the glass and the heading take room too.</summary>
    private const int ArtMaxHeight = 315;

    /// <summary>The drawings' shortest: below it the intro's four quarter-canvas panels stop reading as pictures.</summary>
    private const int ArtMinHeight = 158;

    private readonly ScenarioIntro _intro;
    private readonly Control _frame;
    private readonly GlassPace _pace;
    private readonly bool _whole;

    private ColorRect _scrim = null!;
    private GlassSlab _slab = null!;
    private PanelContainer _panel = null!;
    private PlateFrame _plate = null!;
    private Control[][] _rows = null!;
    private Button _begin = null!;

    private long _elapsedMs;
    private bool _revealing = true;
    private bool _closed;

    /// <param name="intro">What to tell.</param>
    /// <param name="frame">The control to centre on: the shell's centre view, the base graph the intro is read over.</param>
    /// <param name="pace">
    /// <see cref="GlassPace.First"/> for a new game, <see cref="GlassPace.Later"/> when the player asks
    /// for it again from the Vessel menu, as a demo's later briefings are quicker than its first.
    /// </param>
    /// <param name="whole">Opens with the reveal already over: the player turned decorative motion down.</param>
    public CampaignIntro(ScenarioIntro intro, Control frame, GlassPace pace, bool whole)
    {
        _intro = intro;
        _frame = frame;
        _pace = pace;
        _whole = whole;
        Name = "CampaignIntro";
    }

    /// <summary>The intro has gone: BEGIN or Esc. The caller gives the keyboard back.</summary>
    public event Action? Closed;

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

        var kicker = ShellTheme.Text(_intro.Kicker, ShellTheme.Caption);
        column.AddChild(kicker);

        var title = ShellTheme.Text(_intro.Title, ShellTheme.Heading);
        column.AddChild(title);

        var divider = ShellTheme.Divider();
        column.AddChild(divider);

        _plate = new PlateFrame(new Vector2(ArtMaxHeight * 16f / 9f, ArtMaxHeight), ColumnWidth);
        _plate.Bind(
            _intro.Body.Where(p => p.Art is not null).Select(p => StoryArt.PathOf(p.Art!)).ToList(),
            _intro.Body.Select(p => p.Text).ToList());
        column.AddChild(_plate);

        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", ShellPalette.SpaceLg);
        column.AddChild(footer);

        var note = ShellTheme.Text("VESSEL MENU › INTRODUCTION SHOWS THIS AGAIN", ShellTheme.Note);
        note.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        note.VerticalAlignment = VerticalAlignment.Center;
        footer.AddChild(note);

        _begin = new Button { Text = "BEGIN" };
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

    private long Total => GlassPlateMotion.Total(_pace, PlatePace.Default, _plate.Arts, _plate.Lines);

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
        var moment = GlassPlateMotion.At(_pace, PlatePace.Default, _plate.Arts, _plate.Lines, _elapsedMs);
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
        _begin.Modulate = moment.Done ? Colors.White : Colors.Transparent;
        _begin.MouseFilter = moment.Done ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;

        _revealing = !moment.Done;
    }

    /// <summary>
    /// Centres the panel on the centre view at its own size, with the drawings as tall as the view
    /// leaves room for between <see cref="ArtMinHeight"/> and <see cref="ArtMaxHeight"/>: on a
    /// small window the four sentences still fit beneath them rather than running off the glass.
    /// </summary>
    private void Place()
    {
        var frame = _frame.GetGlobalRect();
        var room = frame.Size.Y - (2 * ShellPalette.Space2Xl) - ProjectorGlass.EmitterReach;

        _panel.ResetSize();
        var rest = _panel.Size.Y - _plate.ArtSize.Y;
        var art = Mathf.Clamp(room - rest, ArtMinHeight, ArtMaxHeight);
        if (!Mathf.IsEqualApprox(art, _plate.ArtSize.Y))
        {
            _plate.ArtSize = new Vector2(art * 16f / 9f, art);
            _panel.ResetSize();
        }

        // Centred with the emitter's reach beneath it counted in, so the glass and its emitter
        // together stand at the centre.
        var corner = frame.Position + ((frame.Size - _panel.Size - new Vector2(0, ProjectorGlass.EmitterReach)) / 2);
        _panel.Position = corner - GlobalPosition;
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
