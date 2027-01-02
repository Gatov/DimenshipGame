using System;
using System.Collections.Generic;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A directive's briefing: projector glass over the middle of the window (<see cref="ProjectorGlass"/>), as
/// the owner's sketch draws a mission directive. The kicker and sim clock and the title run across
/// the top; beneath them the beat's line art is projected into a gridded frame on the left, and the
/// body, the objectives, the hint and the two commands stand on the right. <b>Every directive has the same
/// glass in the same place</b> (<see cref="BriefingGlass"/>): words that need more room than it has are scrolled,
/// with the commands under them always in sight.
/// <para>
/// <b>A drawing wider than <see cref="WideAspect"/> to one lies across the glass instead</b>, the
/// whole width under the title's rule, with the orders beneath it: the mission scenes are strips
/// of 16:3, shaped for the console's feed, and in the left half of a 16:9 pane such a strip drew a
/// sliver with half the glass empty above and below it. The glass keeps its 16:9 size either way.
/// </para>
/// <para>
/// It was a strip at two fifths of the window's width along its bottom edge, with a 180-pixel art
/// strip and the body at body size: a playtest found it too small and not like glass in either its
/// shape or its look. The sketch's shape, a drawing beside its orders, gives the drawing room and
/// keeps every line of the orders short.
/// </para>
/// <para>
/// It is revealed in the design's order (D3, <see cref="GlassMotion"/>): the glass rises tilted
/// back and swings upright from its emitter, and only once it has settled does the line art come
/// up off that emitter (<see cref="LaserArt"/>), then the rows flicker on top to bottom. <see cref="Reveal"/> draws
/// one moment of that and nothing else; when is the overlay's, which hands it frame time
/// (<see cref="FrameClock"/>), so a click or key can finish it at once. While the glass rises the
/// panel is transparent and the overlay's <see cref="GlassSlab"/>, which draws the same glass, is
/// what is seen.
/// </para>
/// <para>
/// The art is drawn by the projection shader, which writes its own colour and
/// ignores the panel's transparency, so the art is held at a trace of nothing until the rise is
/// over, and a trace of nothing shows nothing. A row never holds a shaded child,
/// so a row's own modulate is enough to hide it.
/// </para>
/// <para>
/// It renders and nothing else. The buttons raise events and the overlay asks the director,
/// so what a press does to the sequence is decided in one place; a panel that called
/// <see cref="DemoDirector.Acknowledge"/> itself would leave the overlay showing a stage the
/// director had already left.
/// </para>
/// </summary>
public sealed partial class BriefingPanel : PanelContainer
{
    /// <summary>
    /// The art frame's share of the glass's width: a drawing beside its orders, never over them. It
    /// takes the whole height under the title, so the frame and the orders end level.
    /// </summary>
    private const float ArtWidthShare = 0.5f;

    /// <summary>The art frame's shortest, in pixels, for a glass whose orders are shorter than the drawing needs.</summary>
    private const float ArtMinHeight = 160f;

    /// <summary>
    /// The width-to-height ratio past which a drawing lies across the glass under the title rather
    /// than beside the orders. Two to one: every frame and story drawing is near 16:9 or squarer and
    /// stays beside its orders, and the 16:3 mission scenes are well past it.
    /// </summary>
    private const int WideAspect = 2;

    /// <summary>
    /// How far the drawing sits inside its gridded frame, on every side: the anchors that place
    /// it and the height a wide frame is given must agree, or a wide drawing is cropped by the inset
    /// the height did not allow for.
    /// </summary>
    private const int ArtInset = ShellPalette.SpaceLg;

    private readonly VBoxContainer _column;
    private readonly HBoxContainer _columns;
    private readonly Control _artFrame;
    private readonly LaserArt _art;

    /// <summary>
    /// The rows that flicker on, in order, each a group of the panel's controls: the kicker row,
    /// the title with its rule, the body, the objectives, and the hint with the buttons. Grouped
    /// by meaning, so a rule and the title it closes, or a hint and the button that revealed it,
    /// never light apart. The art frame is not a row: its drawing is up before any row lights.
    /// </summary>
    private readonly Control[][] _rows;

    /// <summary>Whether the bound beat names any art; whether it can be shown is <see cref="HasArt"/>.</summary>
    private bool _artBound;

    /// <summary>
    /// The bound drawing's canvas when it is wider than <see cref="WideAspect"/> to one, which lays
    /// it across the glass; null for a drawing beside the orders, or none.
    /// </summary>
    private (int W, int H)? _wide;

    /// <summary>What the orders say, which scrolls where it is taller than the glass leaves it. The commands are not in it.</summary>
    private readonly ScrollContainer _words;

    private readonly Label _kicker;
    private readonly Label _clock;
    private readonly Label _title;
    private readonly VBoxContainer _body;
    private readonly ObjectiveChecklist _checklist;

    /// <summary>The OBJECTIVES heading and the checklist under it, shown only for a beat that has any.</summary>
    private readonly VBoxContainer _objectives;
    private readonly Label _hint;
    private readonly Button _hintButton;
    private readonly Button _goTo;
    private readonly Button _acknowledge;

    public BriefingPanel()
    {
        AddThemeStyleboxOverride("panel", ShellTheme.Projector());

        var column = _column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(column);

        var kickerRow = new HBoxContainer();
        kickerRow.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        column.AddChild(kickerRow);

        _kicker = ShellTheme.Text("", ShellTheme.Strong);
        _kicker.AddThemeColorOverride("font_color", ShellPalette.Projection);
        kickerRow.AddChild(_kicker);
        kickerRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        // A reading, so it draws in the fixed-width face and the seconds cannot jitter the line, at
        // the theme's body size; dim as an override, because a label carries one variation.
        _clock = ShellTheme.Text("", ShellTheme.Value);
        _clock.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        kickerRow.AddChild(_clock);

        _title = ShellTheme.Wrapped("", ShellTheme.Headline);
        column.AddChild(_title);

        var rule = ShellTheme.Divider(ShellPalette.ProjectionGuide);
        column.AddChild(rule);

        var columns = _columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", ShellPalette.Space2Xl);
        column.AddChild(columns);

        // The drawing, projected into a gridded frame, inset from its border.
        _artFrame = new Control { Visible = false, SizeFlagsVertical = SizeFlags.Fill };
        _artFrame.Draw += () => ProjectorGlass.DrawGrid(_artFrame, new Rect2(Vector2.Zero, _artFrame.Size));
        columns.AddChild(_artFrame);

        _art = new LaserArt { Foot = () => ProjectorGlass.Foot(GetGlobalRect()) };
        _art.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.KeepSize, ArtInset);
        _art.ProblemFound += ShowArt;
        _artFrame.AddChild(_art);

        var orders = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        orders.AddThemeConstantOverride("separation", ShellPalette.SpaceLg);
        columns.AddChild(orders);

        _words = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        orders.AddChild(_words);
        var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        words.AddThemeConstantOverride("separation", ShellPalette.SpaceLg);
        _words.AddChild(words);

        _body = new VBoxContainer();
        _body.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        words.AddChild(_body);

        _objectives = new VBoxContainer();
        words.AddChild(_objectives);

        var heading = ShellTheme.Text("OBJECTIVES", ShellTheme.Caption);
        heading.AddThemeFontSizeOverride("font_size", ShellPalette.FontBody);
        _objectives.AddChild(heading);

        _checklist = new ObjectiveChecklist(ShellPalette.FontBriefing);
        _objectives.AddChild(_checklist);

        _hint = ShellTheme.Wrapped("", ShellTheme.Prose);
        _hint.AddThemeColorOverride("font_color", ShellPalette.Projection);
        _hint.AddThemeFontSizeOverride("font_size", ShellPalette.FontBriefing);
        _hint.Visible = false;
        words.AddChild(_hint);

        // The commands stand at the foot of the glass, under the words and never scrolled with them.
        var buttons = new HBoxContainer();
        orders.AddChild(buttons);

        _hintButton = new Button { Text = "HINT" };
        ShellTheme.ApplySecondary(_hintButton);

        // The keyboard goes back to ACKNOWLEDGE after the hint is out. The press gave HINT the focus,
        // and the refresh that follows hides it, which leaves no control focused: Enter then
        // acknowledged nothing, and a presenter who read the hint had to reach for the mouse.
        _hintButton.Pressed += () =>
        {
            HintRequested?.Invoke();
            FocusDefault();
            ShowHint();
        };
        buttons.AddChild(_hintButton);

        buttons.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        // Beside ACKNOWLEDGE and never in its place: Enter still only acknowledges, which is the presenter's route.
        _goTo = new Button { Visible = false };
        ShellTheme.ApplySecondary(_goTo);
        _goTo.Pressed += () => ScreenRequested?.Invoke();
        buttons.AddChild(_goTo);

        _acknowledge = new Button { Text = "ACKNOWLEDGE" };
        ShellTheme.ApplyProjected(_acknowledge);
        _acknowledge.Pressed += () => Acknowledged?.Invoke();
        buttons.AddChild(_acknowledge);

        _rows = new[]
        {
            new Control[] { kickerRow },
            new Control[] { _title, rule },
            new Control[] { _body },
            new Control[] { _objectives },
            new Control[] { _hint, buttons },
        };
    }

    /// <summary>
    /// Sizes the glass for a window of <paramref name="window"/> (<see cref="BriefingGlass.Size"/>), and the drawing's frame in it. The glass
    /// is that size with a drawing that failed too: the words then have the whole width.
    /// </summary>
    public void Fit(Vector2 window)
    {
        var (width, height) = BriefingGlass.Size((window.X, window.Y), ShellPalette.Space2Xl, ProjectorGlass.EmitterReach);
        CustomMinimumSize = new Vector2(width, height);
        FitArtFrame();
    }

    /// <summary>
    /// Sizes the drawing's frame in the glass as <see cref="Fit"/> left it. A wide drawing's frame is the glass's inner width and as tall as the drawing at that width
    /// plus the trace's inset, so the strip fills it edge to edge and the orders take what is left.
    /// </summary>
    private void FitArtFrame()
    {
        var width = CustomMinimumSize.X;
        if (_wide is { } canvas)
        {
            var inset = 2 * ArtInset;
            var inner = width - GetThemeStylebox("panel").GetMinimumSize().X - inset;
            _artFrame.CustomMinimumSize = new Vector2(0, Mathf.Floor(inner * canvas.H / canvas.W) + inset);
        }
        else
        {
            _artFrame.CustomMinimumSize = new Vector2(width * ArtWidthShare, ArtMinHeight);
        }
    }

    /// <summary>The glass beneath every child, and its emitter below the panel's own rect.</summary>
    public override void _Draw() => ProjectorGlass.Draw(this, new Rect2(Vector2.Zero, Size));

    /// <summary>
    /// Whether the art frame has something to bring up: the beat names art and it can be shown. The
    /// reveal's trace takes no time without it (<see cref="GlassMotion.Total"/>), so a beat with no
    /// art, or art that failed, is never a pause in front of an empty frame.
    /// </summary>
    public bool HasArt => _artBound && _art.Problem is null;

    /// <summary>
    /// Draws one moment of the reveal. Rising, the panel is transparent and the overlay's slab is
    /// what is seen. Tracing, the panel and its glass are there, the art comes up and every row
    /// is still dark. Flickering, the rows light top to bottom (<see cref="GlassScreen.Light"/>).
    /// Settled, everything is on. Every part is drawn from its own permille, so a moment that jumps
    /// straight to settled, as a skip does, lands every part where it belongs.
    /// </summary>
    public void Reveal(GlassMoment moment)
    {
        Modulate = moment.Stage == GlassStage.Rising ? Colors.Transparent : Colors.White;

        // Held at nothing while rising: the art is drawn by the projection shader, which ignores the
        // panel's transparency, and a scan not begun shows no art at all.
        if (HasArt)
        {
            _art.Trace(moment.TracePermille);
        }

        GlassScreen.Light(_rows, moment.FlickerPermille);
    }

    /// <summary>HINT was pressed.</summary>
    public event Action? HintRequested;

    /// <summary>ACKNOWLEDGE was pressed.</summary>
    public event Action? Acknowledged;

    /// <summary>The button to the first open step's screen was pressed.</summary>
    public event Action? ScreenRequested;

    /// <summary>
    /// Lays the panel out for <paramref name="beat"/>, saying <paramref name="body"/>, which is the beat's own words for the world as the
    /// briefing rises (<see cref="Beat.BodyOn"/>). Called when the beat changes and never per
    /// snapshot, because only here does the number of body lines and checklist rows change.
    /// </summary>
    public void Bind(Beat beat, IReadOnlyList<string> body)
    {
        _kicker.Text = beat.Kicker;
        _title.Text = beat.Title;
        _hint.Text = beat.Hint ?? "";

        ShellTheme.Clear(_body);
        foreach (var line in body)
        {
            _body.AddChild(ShellTheme.Wrapped(line, ShellTheme.Plate));
        }

        // The last directive may have been left scrolled to its hint.
        _words.ScrollVertical = 0;
        BindArt(beat.Art);
        _checklist.Bind(beat);
        _objectives.Visible = beat.Objectives.Count > 0;
    }

    /// <summary>
    /// Binds the frame to the beat's first drawing, at a trace of nothing, or hides it when the beat
    /// names none. A briefing has one frame, and every briefing beat names one drawing
    /// for it; a plate is where several are drawn in sequence. The frame moves to where the
    /// drawing's shape puts it: across the glass under the title for a wide one, beside the orders
    /// otherwise. A drawing outside the traceable subset has no canvas read here and stays beside
    /// the orders, which is where every such drawing was before.
    /// </summary>
    private void BindArt(IReadOnlyList<string> art)
    {
        _artBound = art.Count > 0;
        _wide = null;

        if (_artBound)
        {
            var entry = DemoArtLibrary.Load(art[0]);
            if (entry.Drawing?.Canvas is { Width: > 0, Height: > 0 } canvas && canvas.Width > WideAspect * canvas.Height)
            {
                _wide = canvas;
            }

            _art.Bind(entry);
        }

        PlaceArtFrame();
        ShowArt();
    }

    /// <summary>
    /// Moves the art frame across the glass (into the column, just above the orders) or back beside
    /// the orders (first in their row). It is the same frame in either place, so the reveal's rows
    /// and the trace are unchanged by where it stands.
    /// <para>
    /// <b>A frame that stands where it belongs is left alone.</b> <c>MoveChild</c> counts the place it is given with the
    /// moved child already taken out, so a frame just above the orders and moved to the orders' index lands below them:
    /// the second of two briefings with wide drawings would draw it under its own buttons.
    /// </para>
    /// </summary>
    private void PlaceArtFrame()
    {
        var parent = _wide is null ? (Container)_columns : _column;
        if (_artFrame.GetParent() == parent)
        {
            return;
        }

        _artFrame.GetParent().RemoveChild(_artFrame);
        parent.AddChild(_artFrame);
        parent.MoveChild(_artFrame, _wide is null ? 0 : _columns.GetIndex());
    }

    /// <summary>
    /// Shows the frame exactly when it has something to show. Run on bind and again when the art
    /// finds a problem at its first layout, since whether an SVG rasterises is only known once it
    /// has a size: a briefing whose art is missing or broken shows without the frame, never with an
    /// empty frame where the drawing should be.
    /// </summary>
    private void ShowArt()
    {
        _artFrame.Visible = HasArt;

        // Fitted again, because the next drawing's frame is its own shape in the same glass.
        FitArtFrame();
    }

    /// <summary>
    /// The readings of <paramref name="beat"/>, the one bound, that move while the panel is up: the
    /// latch, the hint and the clock. A null <paramref name="tick"/> means no snapshot has arrived yet,
    /// and the clock is left blank rather than claiming a time the shell has not been told.
    /// </summary>
    public void Refresh(Beat beat, IReadOnlyList<bool> ticks, bool hintShown, long? tick)
    {
        _checklist.Refresh(beat, ticks);
        ObjectiveTracker.ShowGoTo(_goTo, beat.ScreenFor(ticks));

        var hasHint = beat.Hint is not null;
        _hint.Visible = hintShown && hasHint;

        // The button goes once the hint is out, and never appears for a beat with no hint: a HINT
        // that revealed nothing would read as broken.
        _hintButton.Visible = hasHint && !hintShown;

        if (tick is { } now)
        {
            _clock.Text = Units.FormatSimTime(now);
        }
    }

    /// <summary>
    /// Scrolls to the hint just asked for, which comes up under the objectives and so may be out of sight. A frame later, since a label just shown has
    /// no height to scroll to yet.
    /// </summary>
    private async void ShowHint()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInstanceValid(this) && _hint.Visible)
        {
            _words.EnsureControlVisible(_hint);
        }
    }

    /// <summary>
    /// Puts the keyboard on ACKNOWLEDGE, so the presenter can read and press Enter. Deferred,
    /// because the first call comes from the overlay's <c>_Ready</c>, while the shell is still
    /// adding it, and a control refuses focus until it is inside a tree that can give it.
    /// </summary>
    public void FocusDefault() => _acknowledge.CallDeferred(Control.MethodName.GrabFocus);
}
