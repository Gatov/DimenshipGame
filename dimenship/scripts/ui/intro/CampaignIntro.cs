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
/// Modal (<see cref="GlassScreen"/>), and the caller pauses the vessel as well as holding the keys. While it
/// reveals, any key or mouse press finishes the reveal and is spent there. Once it is whole, Esc closes it as
/// BEGIN does. With reduce motion on it opens whole.
/// </para>
/// </summary>
public sealed partial class CampaignIntro : GlassScreen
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

    private readonly GlassPace _pace;
    private readonly string _closeText;
    private readonly string? _commandText;
    private readonly string _note;

    private PlateFrame _plate = null!;
    private Button _begin = null!;
    private Button? _command;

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
        : base(frame, whole)
    {
        _kicker = kicker;
        _title = title;
        _tell = tell;
        _pace = pace;
        _closeText = closeText;
        _commandText = commandText;
        _note = note;
        Name = "CampaignIntro";
    }

    /// <summary>
    /// The command button was pressed. Raised before <see cref="GlassScreen.Closed"/>, so the caller knows which
    /// way the player left by the time the glass has gone, and can act on it after giving the keys back.
    /// </summary>
    public event Action? Commanded;

    protected override long Total =>
        GlassPlateMotion.Total(_pace, PlatePace.Default, _plate.Arts, _plate.Lines, _plate.HoldsMs);

    protected override Control[][] Fill(VBoxContainer column)
    {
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
        _begin.CallDeferred(Control.MethodName.GrabFocus);

        // The rows the glass lights around the plate. The plate lights itself.
        return new[]
        {
            new Control[] { kicker, title, divider },
            new Control[] { note },
        };
    }

    /// <summary>
    /// Finishes a reveal on any press, the presenter's keys included, and closes a whole intro on Esc. An echo is not
    /// a press, so a held key finishes the reveal once and does not then reach BEGIN through its repeats.
    /// </summary>
    public override void _Input(InputEvent @event)
    {
        if (IsClosed)
        {
            return;
        }

        if (Revealing && @event is InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true })
        {
            Finish();
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
        {
            GetViewport().SetInputAsHandled();
            Close();
        }
    }

    /// <summary>
    /// Placed before it is drawn and not after: the panel's height settles only once its wrapped sentences know their
    /// width, so the glass is aimed at where the panel is now rather than where it was first measured.
    /// </summary>
    public override void _Process(double delta)
    {
        if (IsClosed)
        {
            return;
        }

        Place();
        Advance(delta);
    }

    /// <summary>The heading flickers on as the glass settles, the plate plays, and then the buttons are there to press.</summary>
    protected override bool Reveal(long elapsedMs)
    {
        var moment = GlassPlateMotion.At(_pace, PlatePace.Default, _plate.Arts, _plate.Lines, elapsedMs, _plate.HoldsMs);
        Raise(moment.Glass);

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

        return moment.Done;
    }

    /// <summary>
    /// The glass at 16:9 within the room, up to <see cref="MaxWidth"/>: the sentences get their column and the
    /// drawings the rest of the width, at 16:9. On a small window the sentences can need more height than 16:9 gives,
    /// and the glass then grows taller rather than clip them.
    /// </summary>
    protected override Vector2 Fit(Vector2 room)
    {
        var width = Mathf.Min(Mathf.Min(room.X, MaxWidth), room.Y * 16f / 9f);
        var column = Mathf.Clamp(width * ColumnShare, ColumnMin, ColumnMax);
        var art = Mathf.Max(width - (3 * ShellPalette.Space2Xl) - column, ArtMinHeight * 16f / 9f);

        _plate.ColumnWidth = column;
        _plate.ArtSize = new Vector2(art, art * 9f / 16f);
        return new Vector2(width, width * 9f / 16f);
    }

    /// <summary>The footer's buttons, the command first when there is one.</summary>
    private Button[] Buttons => _command is null ? new[] { _begin } : new[] { _command, _begin };

    private void Command()
    {
        if (IsClosed)
        {
            return;
        }

        Commanded?.Invoke();
        Close();
    }
}
