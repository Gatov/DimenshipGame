using System;
using System.Collections.Generic;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Demo;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A directive's briefing: flat glass at the bottom centre of the shell, about two fifths of its
/// width, carrying the kicker and sim clock, the title, the body, the objective checklist, HINT
/// and ACKNOWLEDGE (publisher demo spec, section 3).
/// <para>
/// This is the flat version. The rise, the tilt and the laser-drawn line art are Plan 6's, and
/// they are left out rather than half-built: a panel that rose stiffly would be a worse first
/// impression than one that simply appears.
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

        _body = new VBoxContainer();
        column.AddChild(_body);

        column.AddChild(ShellTheme.Divider());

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

        _checklist.Bind(beat);
    }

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
