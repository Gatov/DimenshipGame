using System;
using System.Collections.Generic;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A directive's briefing: glass at the bottom centre of the shell, about two fifths of its
/// width, carrying the kicker and sim clock, the title, the beat's line art, the body, the
/// objective checklist, HINT and ACKNOWLEDGE (publisher demo spec, section 3).
/// <para>
/// It is revealed in the design's order (D3, <see cref="GlassMotion"/>): the glass rises tilted
/// back and swings upright, and only once it has settled does the line art draw itself like a
/// laser trace, then the rows flicker on top to bottom. <see cref="Reveal"/> draws one moment of
/// that and nothing else; when is the overlay's, which hands it frame time
/// (<see cref="FrameClock"/>), so a click or key can finish it at once. While the glass rises the
/// panel is transparent and the overlay's
/// <see cref="GlassSlab"/> is what is seen: the content appears only once the glass settles, so
/// only glass moves, and a drawn slab stands in for it because a panel rendered into a viewport
/// to be tilted would starve the frost of the screen it samples.
/// </para>
/// <para>
/// Two children are drawn by shaders that write their own colour: the frost, and the art's
/// finished raster, which the projection shader tints. The frost shader takes its opacity from the
/// modulate it is drawn under, so the panel's transparency reaches it. The projection shader does
/// not, so the art is held at a trace of nothing until the rise is over, and a trace of nothing
/// shows neither vectors nor raster. A row never holds a shaded child, so a row's own modulate is
/// enough to hide it.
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
    /// <summary>
    /// The panel's share of the shell's width. Wide enough for a three-line body at body size, and
    /// narrow enough that the base graph still shows on both sides of it, which is what lets the
    /// player see the slot a directive names while reading it.
    /// </summary>
    private const float WidthShare = 0.4f;

    /// <summary>
    /// The art strip's height, in pixels. The briefing art is drawn wide and short for it, and at
    /// this height a frame or a scene still reads while the body stays the panel's main business.
    /// </summary>
    private const int ArtStripHeight = 180;

    private readonly LaserArt _art;

    /// <summary>
    /// The rows that flicker on, in order, each a group of the column's children: the kicker row,
    /// the title, the body, the divider with the checklist, and the hint with the buttons. Grouped
    /// by meaning, so a rule and the list it heads, or a hint and the button that revealed it,
    /// never light apart. The art strip is not a row: it is traced before any row lights.
    /// </summary>
    private readonly Control[][] _rows;

    /// <summary>Whether the bound beat names any art; whether it can be shown is <see cref="HasArt"/>.</summary>
    private bool _artBound;

    private readonly Label _kicker;
    private readonly Label _separator;
    private readonly Label _clock;
    private readonly Label _title;
    private readonly VBoxContainer _body;
    private readonly ObjectiveChecklist _checklist;
    private readonly Label _hint;
    private readonly Button _hintButton;
    private readonly Button _acknowledge;

    public BriefingPanel()
    {
        // Child zero, so the frost draws beneath everything added after it, as PanelBase does.
        // A missing backdrop asset leaves the stylebox's flat fill, which still reads.
        if (ShellBackdrop.CreateFrostMaterial() is { } frost)
        {
            AddChild(new FrostPane(this) { Name = "FrostPane", Material = frost });
        }

        AddThemeStyleboxOverride("panel", ShellTheme.Briefing());

        // Anchored to the bottom edge and grown upward, so a longer body lifts the panel's top
        // rather than pushing it off the bottom of the screen.
        AnchorLeft = (1f - WidthShare) / 2f;
        AnchorRight = 1f - AnchorLeft;
        AnchorTop = 1f;
        AnchorBottom = 1f;
        OffsetTop = -ShellPalette.Space2Xl;
        OffsetBottom = -ShellPalette.Space2Xl;
        GrowVertical = GrowDirection.Begin;

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(column);

        var kickerRow = new HBoxContainer();
        kickerRow.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        column.AddChild(kickerRow);

        _kicker = ShellTheme.Text("", ShellTheme.Caption);
        kickerRow.AddChild(_kicker);
        _separator = ShellTheme.Text("", ShellTheme.Caption);
        kickerRow.AddChild(_separator);

        // A reading, so it draws in the fixed-width face and the seconds cannot jitter the line;
        // its colour and size are the caption's beside it, as overrides, because a label carries
        // one variation.
        _clock = ShellTheme.Text("", ShellTheme.Value);
        _clock.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        _clock.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        kickerRow.AddChild(_clock);

        _title = ShellTheme.Text("", ShellTheme.Heading);
        _title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(_title);

        // Full width, the strip's height, and the drawing fitted inside it.
        _art = new LaserArt { CustomMinimumSize = new Vector2(0, ArtStripHeight), Visible = false };
        _art.ProblemFound += ShowArt;
        column.AddChild(_art);

        _body = new VBoxContainer();
        column.AddChild(_body);

        var divider = ShellTheme.Divider();
        column.AddChild(divider);

        _checklist = new ObjectiveChecklist();
        column.AddChild(_checklist);

        _hint = ShellTheme.Text("", ShellTheme.Prose);
        _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _hint.AddThemeColorOverride("font_color", ShellPalette.Projection);
        _hint.Visible = false;
        column.AddChild(_hint);

        var buttons = new HBoxContainer();
        column.AddChild(buttons);

        _hintButton = new Button { Text = "HINT" };
        ShellTheme.ApplyGlass(_hintButton);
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
        ShellTheme.ApplyGlass(_acknowledge);
        _acknowledge.Pressed += () => Acknowledged?.Invoke();
        buttons.AddChild(_acknowledge);

        _rows = new[]
        {
            new Control[] { kickerRow },
            new Control[] { _title },
            new Control[] { _body },
            new Control[] { divider, _checklist },
            new Control[] { _hint, buttons },
        };
    }

    /// <summary>
    /// Whether the art strip has something to trace: the beat names art and it can be shown. The
    /// reveal's trace takes no time without it (<see cref="GlassMotion.Total"/>), so a beat with no
    /// art, or art that failed, is never a pause in front of an empty strip.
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
            AddBodyLine(line, ShellTheme.Prose);
        }

        BindArt(beat.Art);
        _checklist.Bind(beat);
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
                AddBodyLine(trace[i], i == trace.Count - 1 ? ShellTheme.Prose : ShellTheme.Value);
            }
        }

        BindArt(beat.Art);
        _checklist.Bind(beat);
    }

    /// <summary>
    /// Binds the strip to the beat's first drawing, at a trace of nothing, or hides it when the beat
    /// names none (the debrief). A briefing has one strip, and every briefing beat names one drawing
    /// for it; a plate is where several are drawn in sequence.
    /// </summary>
    private void BindArt(IReadOnlyList<string> art)
    {
        _artBound = art.Count > 0;

        if (_artBound)
        {
            _art.Bind(DemoArtLibrary.Load(art[0]));
        }

        ShowArt();
    }

    /// <summary>
    /// Shows the strip exactly when it has something to show. Run on bind and again when the art
    /// finds a problem at its first layout, since whether an SVG rasterises is only known once it
    /// has a size: a briefing whose art is missing or broken shows without the strip, never with an
    /// empty frame where the drawing should be.
    /// </summary>
    private void ShowArt() => DemoOverlay.SetShown(_art, HasArt);

    private void ClearBody()
    {
        foreach (var child in _body.GetChildren())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void AddBodyLine(string text, string variation)
    {
        var label = ShellTheme.Text(text, variation);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _body.AddChild(label);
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
            _separator.Text = "·";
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
