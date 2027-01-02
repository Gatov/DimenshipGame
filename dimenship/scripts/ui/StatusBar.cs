using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Bottom strip: time state, transport controls, sim clock, vessel health and the attention
/// summary.
/// <para>
/// Time and health are two readings, never one word (UX-04,
/// <c>docs/superpowers/specs/2026-10-19-ux-review-adoption-design.md</c>). The bar used to say
/// NOMINAL whenever the simulation ran without a kernel fault, beside a red count of blocked
/// facilities, and to count only what it derived itself: the kernel's own alert list never
/// reached a screen, so an alert the kernel raised was seen by nobody. Nothing raises one now that
/// the old plans' waiting alert went (room programs plan, Task 12), and the list is still read.
/// </para>
/// </summary>
public sealed partial class StatusBar : HBoxContainer
{
    private readonly SimulationDriver _driver;
    private readonly ShellActions _actions;
    private readonly Func<bool> _verbose;
    private readonly Func<SkipState> _skipState;

    private Label _time = null!;
    private IconSlot _stateIcon = null!;
    private Label _state = null!;
    private Button _playPause = null!;
    private Button _skip = null!;
    private Label _clock = null!;
    private Label _tick = null!;
    private Label _stratum = null!;
    private IconSlot _alertIcon = null!;
    private Button _attention = null!;
    private readonly List<Button> _speedButtons = new();

    /// <summary>Which face the transport button is currently wearing. <see cref="Refresh"/> runs
    /// every frame, and swapping a texture it is already showing is work for nothing.</summary>
    private bool? _offeringPlay;

    /// <summary>The tooltip SKIP is wearing, for the same reason: it says why the button is off, and is asked every frame.</summary>
    private string? _skipTip;

    /// <summary>The snapshot and the fault the clock, the health and the summary were last drawn from. Reference
    /// inequality is the change test, as in <see cref="ShellRoot"/>: they are drawn per snapshot, not per frame.</summary>
    private WorldSnapshot? _shownSnapshot;
    private string? _shownFault;

    private List<AttentionItem> _items = new();

    /// <summary>Which item the next press opens. Pressing again walks the list, so a second
    /// problem is one press away rather than behind a search of the graph.</summary>
    private int _cursor;

    /// <param name="verbose">
    /// Whether the shell is at its verbose level (<see cref="ShellContext.Verbose"/>), read every
    /// frame: the tick count and the stratum's code are the developer's readings and show only then.
    /// The clock beside them is the player's and always shows.
    /// </param>
    /// <param name="skip">
    /// What SKIP stands on (<see cref="SkipState"/>), read every frame: whether it is lit and what its tooltip says. The
    /// bar is handed it and works none of it out, so the button cannot be lit by another rule than the press runs on.
    /// </param>
    public StatusBar(SimulationDriver driver, ShellActions actions, Func<bool> verbose, Func<SkipState> skip)
    {
        _driver = driver;
        _actions = actions;
        _verbose = verbose;
        _skipState = skip;
    }

    /// <summary>The SKIP button, which its question stands over.</summary>
    public Control SkipButton => _skip;

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(0, 24);
        AddThemeConstantOverride("separation", 12);

        _time = AddLabel("RUNNING ×1");
        _time.AddThemeColorOverride("font_color", ShellPalette.TextPrimary);

        _playPause = AddIconButton("pause", _driver.TogglePause);

        foreach (var speed in SimulationDriver.Speeds.Skip(1))
        {
            _speedButtons.Add(AddButton($"×{speed}", () => _driver.SetSpeed(speed)));
        }

        // Right of the fastest speed, since it goes further than any of them (skip spec, Decision 1).
        _skip = AddIconButton("fast_forward", () => _actions.SkipRequested());

        AddChild(new IconSlot("status", "time", IconSlot.RowSize, ShellPalette.TextDim));
        _clock = AddReading(Units.FormatSimTime(0));
        _tick = AddReading("tick 0");
        _stratum = AddLabel("STRATUM N-2 (fixed)");

        var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        AddChild(spacer);

        // The health reads twice: once as a glyph, once as the word for it. Colour never travels
        // alone here for the same reason it never does on a card.
        _stateIcon = new IconSlot("status", "active", IconSlot.RowSize, ShellPalette.StateOk);
        AddChild(_stateIcon);
        _state = AddLabel("NOMINAL");

        // Both halves of the attention readout are hidden together while nothing needs it: an
        // alert glyph sitting on the bar with no count beside it would read as a live warning.
        _alertIcon = new IconSlot("status", "alert", IconSlot.RowSize, ShellPalette.StateFault)
        {
            Visible = false,
        };
        AddChild(_alertIcon);

        _attention = new Button { Visible = false, FocusMode = FocusModeEnum.None };
        ShellTheme.ApplyGlass(_attention);
        _attention.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        _attention.Pressed += OpenNextItem;
        AddChild(_attention);

        Refresh();
    }

    public override void _Process(double delta) => Refresh();

    private void Refresh()
    {
        _tick.Visible = _stratum.Visible = _verbose();
        _time.Text = _driver.IsPaused ? "PAUSED" : $"RUNNING ×{_driver.Speed}";

        // The button shows what pressing it does, so a running sim offers PAUSE and a paused one
        // offers PLAY.
        if (_offeringPlay != _driver.IsPaused)
        {
            _offeringPlay = _driver.IsPaused;
            _playPause.Icon = IconSlot.Load("control", _driver.IsPaused ? "play" : "pause");
            _playPause.TooltipText = _driver.IsPaused ? "PLAY" : "PAUSE";
        }

        var skip = _skipState();
        _skip.Disabled = !skip.Lit;
        if (_skipTip != skip.Tip)
        {
            _skipTip = skip.Tip;
            _skip.TooltipText = skip.Tip;
        }

        for (var i = 0; i < _speedButtons.Count; i++)
        {
            // Speeds[0] is pause, so the button at index i maps to Speeds[i + 1].
            _speedButtons[i].Disabled = _driver.Speed == SimulationDriver.Speeds[i + 1];
        }

        // The rest changes only with the snapshot or the driver's fault, which is asked beside it because a tick that
        // throws may leave the snapshot as it was.
        var snapshot = _driver.Snapshot;
        if (ReferenceEquals(snapshot, _shownSnapshot) && _driver.FaultMessage == _shownFault)
        {
            return;
        }

        _shownSnapshot = snapshot;
        _shownFault = _driver.FaultMessage;

        _clock.Text = Units.FormatSimTime(snapshot.Tick);
        _tick.Text = $"tick {snapshot.Tick}";

        _items = Attention(snapshot);
        var blocked = _items.Count(i => i.Blocked);
        var anyFault = _items.Any(i => i.Fault);

        _alertIcon.Visible = _items.Count > 0;
        _attention.Visible = _items.Count > 0;
        if (_items.Count > 0)
        {
            var colour = anyFault ? ShellPalette.StateFault : ShellPalette.StateWarn;
            _attention.Text = Summary(blocked, _items.Count - blocked);
            NameNextItem();
            _attention.AddThemeColorOverride("font_color", colour);
            _alertIcon.SetTint(colour);
        }

        if (_shownFault is { } message)
        {
            SetHealth(message, "blocked", ShellPalette.StateFault);
        }
        else if (anyFault)
        {
            SetHealth(blocked > 0 ? "BLOCKED" : "CRITICAL", "blocked", ShellPalette.StateFault);
        }
        else if (_items.Count > 0)
        {
            SetHealth("ATTENTION", "alert", ShellPalette.StateWarn);
        }
        else
        {
            SetHealth("NOMINAL", "active", ShellPalette.StateOk);
        }
    }

    private void SetHealth(string text, string icon, Color colour)
    {
        _state.Text = text;
        _state.AddThemeColorOverride("font_color", colour);
        _stateIcon.SetIcon("status", icon);
        _stateIcon.SetTint(colour);
    }

    /// <summary>
    /// What needs the player, in a fixed order: blocked facilities, then blocked lines, then the
    /// kernel's live alerts in the order raised. Derived, never stored.
    /// <para>
    /// Blocked is U3's rule, output that cannot be put down, read through
    /// <see cref="ExecutorCondition"/>; one waiting for input is not here, or every vessel short of
    /// ore would carry a red number. Transport counts as well as production, because a vessel whose
    /// haulage has stalled is exactly as stopped as one whose furnaces have.
    /// </para>
    /// <para>
    /// Each subject is counted once. The derived readings already cover a blocked executor, so an
    /// <see cref="AlertCode.ExecutorBlocked"/> alert (nothing raises one today) is skipped rather
    /// than counted a second time beside it.
    /// </para>
    /// </summary>
    private static List<AttentionItem> Attention(WorldSnapshot snapshot)
    {
        var items = new List<AttentionItem>();

        foreach (var executor in snapshot.Executors)
        {
            if (ExecutorCondition.For(snapshot, executor.Id).Standing == ExecutorStanding.Blocked)
            {
                items.Add(new AttentionItem(
                    executor.Label.ToUpperInvariant(),
                    Blocked: true,
                    Fault: true,
                    new GraphSelection(GraphNodeKind.Executor, executor.Id.Value)));
            }
        }

        foreach (var line in snapshot.Transports)
        {
            if (line.Status == ExecutorStatus.AllQueuedTasksBlocked)
            {
                items.Add(new AttentionItem(
                    line.Label.ToUpperInvariant(),
                    Blocked: true,
                    Fault: true,
                    new GraphSelection(GraphNodeKind.Transport, line.Id.Value)));
            }
        }

        foreach (var alert in snapshot.Alerts)
        {
            if (alert.Acknowledged || alert.Code == AlertCode.ExecutorBlocked)
            {
                continue;
            }

            items.Add(new AttentionItem(
                "ALERT",
                Blocked: false,
                Fault: alert.Severity == AlertSeverity.Critical,
                Selection: null));
        }

        return items;
    }

    /// <summary>
    /// Opens the item under the cursor and moves the cursor on. A facility or line is selected, inspected, and the base graph shown again, which remounts it
    /// on the new selection: the graph reads the selection on mount, so a selection made from
    /// here would otherwise leave the old card highlighted.
    /// </summary>
    private void OpenNextItem()
    {
        if (_items.Count == 0)
        {
            return;
        }

        var item = _items[_cursor % _items.Count];
        _cursor = (_cursor + 1) % _items.Count;
        NameNextItem();

        if (item.Selection is { } selection)
        {
            _actions.SelectionChanged.Invoke(selection);
            _actions.InspectRequested.Invoke();
            _actions.FocusRequested.Invoke(ShellRoot.OverviewId);
        }
    }

    /// <summary>The tooltip names what the next press opens, so it follows the cursor as well as the list.</summary>
    private void NameNextItem() => _attention.TooltipText = $"OPEN {_items[_cursor % _items.Count].Name}";

    /// <summary>"2 BLOCKED · 1 ALERT": one count per kind present.</summary>
    private static string Summary(int blocked, int alerts)
    {
        var parts = new List<string>(2);
        if (blocked > 0)
        {
            parts.Add($"{blocked} BLOCKED");
        }

        if (alerts > 0)
        {
            parts.Add($"{alerts} ALERT{(alerts == 1 ? "" : "S")}");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>One thing the attention summary can open: a graph selection, or nothing. What is not blocked is a kernel
    /// alert. <see cref="Fault"/> carries the colour separately, because an alert's severity is its own.</summary>
    private readonly record struct AttentionItem(string Name, bool Blocked, bool Fault, GraphSelection? Selection);

    private Label AddLabel(string text)
    {
        var label = ShellTheme.Text(text, ShellTheme.Caption);
        label.VerticalAlignment = VerticalAlignment.Center;
        AddChild(label);
        return label;
    }

    /// <summary>
    /// A label for a reading, in <see cref="ShellTheme.Value"/>'s mono face. Value replaces
    /// <see cref="AddLabel"/>'s Caption, since a label carries one variation, so Caption's colour
    /// and size come back as overrides. R6 set Value alone, and the clock and tick then drew
    /// brighter and larger than everything else on the bar.
    /// </summary>
    private Label AddReading(string text)
    {
        var label = AddLabel(text);
        label.ThemeTypeVariation = ShellTheme.Value;
        label.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        label.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        return label;
    }

    /// <summary>
    /// A control of the clock. <b>None takes the keyboard's focus</b>: each has a key (Space, <c>[</c>, <c>]</c>, <c>.</c>),
    /// and a focused button takes Space as a press of itself. ×30 pressed by the mouse would then be pressed again by the
    /// Space meant to pause, after a skip or a finished order had brought the clock back to ×1, and the clock would run on
    /// at ×30 past what it stopped for.
    /// </summary>
    private Button AddButton(string text, Action onPressed)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None };
        button.Pressed += onPressed;
        AddChild(button);
        return button;
    }

    /// <summary>
    /// A control of the clock: the glyph alone, with the word for it as the tooltip. PAUSE and SKIP stand
    /// at the two ends of the speeds in a fixed order and are the only two of the bar's controls with no text, which is what
    /// makes them readable without labels; anything else on the bar keeps its text.
    /// </summary>
    private Button AddIconButton(string name, Action onPressed)
    {
        var button = AddButton(string.Empty, onPressed);
        button.Icon = IconSlot.Load("control", name);
        button.TooltipText = name.ToUpperInvariant();
        return button;
    }
}
