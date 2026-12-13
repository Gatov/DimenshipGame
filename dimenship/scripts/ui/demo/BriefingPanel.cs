using System;
using System.Collections.Generic;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A directive's briefing: projector glass over the centre view (<see cref="ProjectorGlass"/>), as
/// the owner's sketch draws a mission directive. The kicker and sim clock and the title run across
/// the top; beneath them the beat's line art is projected into a gridded frame on the left, and the
/// body, the objectives, the hint and the two commands stand on the right. The overlay places and
/// sizes it from the centre view (<see cref="Fit"/>) at 16:9, as large as the view allows at
/// 1280x720 and no larger than <see cref="MaxWidth"/> above it.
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
/// back and swings upright from its emitter, and only once it has settled does the line art draw
/// itself like a laser trace, then the rows flicker on top to bottom. <see cref="Reveal"/> draws
/// one moment of that and nothing else; when is the overlay's, which hands it frame time
/// (<see cref="FrameClock"/>), so a click or key can finish it at once. While the glass rises the
/// panel is transparent and the overlay's <see cref="GlassSlab"/>, which draws the same glass, is
/// what is seen.
/// </para>
/// <para>
/// The art's finished raster is drawn by the projection shader, which writes its own colour and
/// ignores the panel's transparency, so the art is held at a trace of nothing until the rise is
/// over, and a trace of nothing shows neither vectors nor raster. A row never holds a shaded child,
/// so a row's own modulate is enough to hide it.
/// </para>
/// <para>
/// It renders and nothing else. The two buttons raise events and the overlay asks the director,
/// so what a press does to the sequence is decided in one place; a panel that called
/// <see cref="DemoDirector.Acknowledge"/> itself would leave the overlay showing a stage the
/// director had already left.
/// </para>
/// </summary>
public sealed partial class BriefingPanel : PanelContainer
{
    /// <summary>The widest the glass grows, in pixels: past it, the orders' lines run longer than reads at a glance.</summary>
    private const float MaxWidth = 1100f;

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
    /// How far the traced drawing sits inside its gridded frame, on every side: the anchors that place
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
    /// never light apart. The art frame is not a row: it is traced before any row lights.
    /// </summary>
    private readonly Control[][] _rows;

    /// <summary>Whether the bound beat names any art; whether it can be shown is <see cref="HasArt"/>.</summary>
    private bool _artBound;

    /// <summary>
    /// The bound drawing's canvas when it is wider than <see cref="WideAspect"/> to one, which lays
    /// it across the glass; null for a drawing beside the orders, or none.
    /// </summary>
    private (int W, int H)? _wide;

    /// <summary>The centre view's size at the last <see cref="Fit"/>, null before the first.</summary>
    private Vector2? _fitted;

    private readonly Label _kicker;
    private readonly Label _clock;
    private readonly Label _title;
    private readonly VBoxContainer _body;
    private readonly ObjectiveChecklist _checklist;

    /// <summary>The OBJECTIVES heading and the checklist under it, shown only for a beat that has any: the debrief has none.</summary>
    private readonly VBoxContainer _objectives;
    private readonly Label _hint;
    private readonly Button _hintButton;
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

        _kicker = ShellTheme.Text("", ShellTheme.Caption);
        _kicker.AddThemeColorOverride("font_color", ShellPalette.Projection);
        _kicker.AddThemeFontSizeOverride("font_size", ShellPalette.FontBody);
        kickerRow.AddChild(_kicker);
        kickerRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        // A reading, so it draws in the fixed-width face and the seconds cannot jitter the line;
        // its colour and size are the caption's beside it, as overrides, because a label carries
        // one variation.
        _clock = ShellTheme.Text("", ShellTheme.Value);
        _clock.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        _clock.AddThemeFontSizeOverride("font_size", ShellPalette.FontBody);
        kickerRow.AddChild(_clock);

        _title = ShellTheme.Text("", ShellTheme.Headline);
        _title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(_title);

        var rule = new ColorRect
        {
            Color = ShellPalette.ProjectionGuide,
            CustomMinimumSize = new Vector2(0, 1),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        column.AddChild(rule);

        var columns = _columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", ShellPalette.Space2Xl);
        column.AddChild(columns);

        // The drawing, projected into a gridded frame, the trace inset from its border.
        _artFrame = new Control { Visible = false, SizeFlagsVertical = SizeFlags.Fill };
        _artFrame.Draw += () => ProjectorGlass.DrawGrid(_artFrame, new Rect2(Vector2.Zero, _artFrame.Size));
        columns.AddChild(_artFrame);

        _art = new LaserArt();
        _art.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.KeepSize, ArtInset);
        _art.ProblemFound += ShowArt;
        _artFrame.AddChild(_art);

        var orders = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        orders.AddThemeConstantOverride("separation", ShellPalette.SpaceLg);
        columns.AddChild(orders);

        _body = new VBoxContainer();
        _body.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        orders.AddChild(_body);

        _objectives = new VBoxContainer();
        _objectives.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        orders.AddChild(_objectives);

        var heading = ShellTheme.Text("OBJECTIVES", ShellTheme.Caption);
        heading.AddThemeFontSizeOverride("font_size", ShellPalette.FontBody);
        _objectives.AddChild(heading);

        _checklist = new ObjectiveChecklist(ShellPalette.FontBriefing);
        _objectives.AddChild(_checklist);

        _hint = ShellTheme.Text("", ShellTheme.Prose);
        _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _hint.AddThemeColorOverride("font_color", ShellPalette.Projection);
        _hint.AddThemeFontSizeOverride("font_size", ShellPalette.FontBriefing);
        _hint.Visible = false;
        orders.AddChild(_hint);

        // The commands stand at the foot of the orders, wherever the orders end.
        orders.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });

        var buttons = new HBoxContainer();
        orders.AddChild(buttons);

        _hintButton = new Button { Text = "HINT" };
        ShellTheme.ApplyGlass(_hintButton);
        ShellTheme.ApplyCommand(_hintButton);
        _hintButton.CustomMinimumSize = new Vector2(0, ShellPalette.ActionButtonHeight);

        // The keyboard goes back to ACKNOWLEDGE after the hint is out. The press gave HINT the focus,
        // and the refresh that follows hides it, which leaves no control focused: Enter then
        // acknowledged nothing, and a presenter who read the hint had to reach for the mouse.
        _hintButton.Pressed += () =>
        {
            HintRequested?.Invoke();
            FocusDefault();
        };
        buttons.AddChild(_hintButton);

        buttons.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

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
    /// Sizes the glass for a centre view of <paramref name="frame"/>: 16:9, as wide as the view less
    /// its inset allows, up to <see cref="MaxWidth"/>, and no taller than the view less its inset
    /// and the emitter's reach. A beat whose orders need more height than that grows the glass
    /// taller rather than clip them. A beat with no drawing to show (the debrief, or art that
    /// failed) keeps the width and takes only its text's height: a 16:9 pane with four lines of
    /// trace in it read as an empty screen. The overlay reads the size back to place it, and
    /// places it again when a bind or a failed drawing changes the content.
    /// <para>
    /// A wide drawing's frame is the glass's inner width and as tall as the drawing at that width
    /// plus the trace's inset, so the strip fills it edge to edge and the orders take what is left.
    /// </para>
    /// </summary>
    public void Fit(Vector2 frame)
    {
        _fitted = frame;
        var room = frame.Y - (2 * ShellPalette.Space2Xl) - ProjectorGlass.EmitterReach;
        var width = Mathf.Min(Mathf.Min(frame.X - (2 * ShellPalette.Space2Xl), MaxWidth), room * 16f / 9f);

        CustomMinimumSize = new Vector2(width, HasArt ? width * 9f / 16f : 0);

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
    /// Whether the art frame has something to trace: the beat names art and it can be shown. The
    /// reveal's trace takes no time without it (<see cref="GlassMotion.Total"/>), so a beat with no
    /// art, or art that failed, is never a pause in front of an empty frame.
    /// </summary>
    public bool HasArt => _artBound && _art.Problem is null;

    /// <summary>
    /// Draws one moment of the reveal. Rising, the panel is transparent and the overlay's slab is
    /// what is seen. Tracing, the panel and its glass are there, the art draws itself and every row
    /// is still dark. Flickering, the rows light top to bottom by <see cref="GlassMotion.FlickerOn"/>.
    /// Settled, everything is on. Every part is drawn from its own permille, so a moment that jumps
    /// straight to settled, as a skip does, lands every part where it belongs.
    /// <para>
    /// A row that is not yet on is transparent rather than hidden, so it keeps its place and the
    /// panel does not change height under the glass that has just settled onto it.
    /// </para>
    /// </summary>
    public void Reveal(GlassMoment moment)
    {
        Modulate = moment.Stage == GlassStage.Rising ? Colors.Transparent : Colors.White;

        // Held at nothing while rising: the art's raster is drawn by the projection shader, which
        // ignores the panel's transparency, and a trace of nothing shows no raster at all.
        if (HasArt)
        {
            _art.Trace(moment.TracePermille);
        }

        for (var row = 0; row < _rows.Length; row++)
        {
            var on = GlassMotion.FlickerOn(moment.FlickerPermille, row, _rows.Length);
            foreach (var control in _rows[row])
            {
                control.Modulate = on ? Colors.White : Colors.Transparent;
            }
        }
    }

    /// <summary>HINT was pressed.</summary>
    public event Action? HintRequested;

    /// <summary>ACKNOWLEDGE was pressed.</summary>
    public event Action? Acknowledged;

    /// <summary>
    /// Lays the panel out for <paramref name="beat"/>. Called when the beat changes and never per
    /// snapshot, because only here does the number of body lines and checklist rows change.
    /// </summary>
    public void Bind(Beat beat)
    {
        _kicker.Text = beat.Kicker;
        _title.Text = beat.Title;
        _hint.Text = beat.Hint ?? "";

        ClearBody();

        foreach (var line in beat.Body)
        {
            AddBodyLine(line, ShellTheme.Plate);
        }

        BindArt(beat.Art);
        _checklist.Bind(beat);
        _objectives.Visible = beat.Objectives.Count > 0;
    }

    /// <summary>
    /// Lays the panel out as the debrief of the latest archive trip: the kicker counts the attempt,
    /// the title is the outcome's headline, and the body is the rule trace, one line per rule that
    /// fired. A trace line is a reading and draws in the fixed-width face, so rule numbers line up;
    /// the last line is the conclusion and is a sentence, so it draws as one. With no
    /// <paramref name="record"/> (a beat entered before any trip was judged) there is nothing to
    /// report, and the panel says only that it is a debrief rather than inventing an outcome. The
    /// beat's own hint is what HINT reveals, and the overlay decides when it is on offer.
    /// </summary>
    public void BindDebrief(Beat beat, DebriefRecord? record)
    {
        _hint.Text = beat.Hint ?? "";

        ClearBody();

        if (record is null)
        {
            _kicker.Text = "DEBRIEF";
            _title.Text = "Debrief";
        }
        else
        {
            _kicker.Text = $"DEBRIEF \u00b7 ATTEMPT {record.Attempt}";
            _title.Text = record.Outcome.Headline;

            var trace = record.Outcome.Trace;
            for (var i = 0; i < trace.Count; i++)
            {
                var conclusion = i == trace.Count - 1;
                var line = AddBodyLine(trace[i], conclusion ? ShellTheme.Plate : ShellTheme.Value);

                // A trace line is a reading at the briefing's size: one variation per label, so the
                // size is an override, as the clock's is.
                if (!conclusion)
                {
                    line.AddThemeFontSizeOverride("font_size", ShellPalette.FontBriefing);
                }
            }
        }

        BindArt(beat.Art);
        _checklist.Bind(beat);
        _objectives.Visible = beat.Objectives.Count > 0;
    }

    /// <summary>
    /// Binds the frame to the beat's first drawing, at a trace of nothing, or hides it when the beat
    /// names none (the debrief). A briefing has one frame, and every briefing beat names one drawing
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
    /// </summary>
    private void PlaceArtFrame()
    {
        var parent = _wide is null ? (Container)_columns : _column;
        if (_artFrame.GetParent() != parent)
        {
            _artFrame.GetParent().RemoveChild(_artFrame);
            parent.AddChild(_artFrame);
        }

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
        DemoOverlay.SetShown(_artFrame, HasArt);

        // Fitted again, because the glass's height depends on whether there is a drawing, and the
        // 16:9 minimum would otherwise hide the change from the overlay: a debrief after a directive
        // kept the directive's height. A changed minimum is what tells the overlay to place it again.
        if (_fitted is { } frame)
        {
            Fit(frame);
        }
    }

    private void ClearBody()
    {
        foreach (var child in _body.GetChildren())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }
    }

    private Label AddBodyLine(string text, string variation)
    {
        var label = ShellTheme.Text(text, variation);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _body.AddChild(label);
        return label;
    }

    /// <summary>
    /// The readings that move while the panel is up: the latch, the hint and the clock. A null
    /// <paramref name="tick"/> means no snapshot has arrived yet, and the clock is left blank
    /// rather than claiming a time the shell has not been told.
    /// </summary>
    public void Refresh(IReadOnlyList<bool> ticks, bool hintShown, bool hasHint, long? tick)
    {
        _checklist.Refresh(ticks);

        DemoOverlay.SetShown(_hint, hintShown && hasHint);

        // The button goes once the hint is out, and never appears for a beat with no hint: a HINT
        // that revealed nothing would read as broken.
        DemoOverlay.SetShown(_hintButton, hasHint && !hintShown);

        if (tick is { } now)
        {
            _clock.Text = Units.FormatSimTime(now);
        }
    }

    /// <summary>
    /// Puts the keyboard on ACKNOWLEDGE, so the presenter can read and press Enter. Deferred,
    /// because the first call comes from the overlay's <c>_Ready</c>, while the shell is still
    /// adding it, and a control refuses focus until it is inside a tree that can give it.
    /// </summary>
    public void FocusDefault() => _acknowledge.CallDeferred(Control.MethodName.GrabFocus);
}
