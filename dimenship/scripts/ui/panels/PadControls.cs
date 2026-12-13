using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A built Launch Pad's controls in the inspector: the mission under way and the last one home,
/// a site picker, and the four orders a pad is run by (load, launch, call back, unload). The
/// publisher demo is played through these, and before them a launch existed only as a command
/// the replay harness could send.
/// <para>
/// Built once, when the inspector mounts, and refreshed per snapshot, never rebuilt: a picker
/// rebuilt every tick would close itself under the player's cursor and forget the site they chose,
/// which is the one choice here the snapshot cannot give back. Its items are the catalog's strata,
/// added once in declaration order, because the catalog is loaded once per process and a list
/// refilled from it would only ever be refilled with the same thing.
/// </para>
/// <para>
/// Which orders show is read from the pad's missions (<see cref="PadMissions"/>) and its cargo
/// (<see cref="PadCargo"/>), the projections the demo director reads too, so the inspector never
/// offers what the director would not. Whether an order is allowed is not decided here: every one
/// goes through <see cref="ShellActions.Execute"/>, and a refusal is shown as the kernel worded it
/// (<see cref="Labels.Refusal(CommandRefused)"/>). A LAUNCH on an empty pad is offered and refused
/// with the kernel's reason, rather than greyed out by a second copy of the launch rules that
/// would drift from the first.
/// </para>
/// </summary>
public sealed partial class PadControls : VBoxContainer
{
    private readonly ShellContext _context;

    /// <summary>The catalog's strata, in the picker's item order, which is declaration order.</summary>
    private readonly IReadOnlyList<StratumDefinition> _sites;

    private readonly Label _mission;
    private readonly Control _lastRow;
    private readonly Label _last;
    private readonly OptionButton _site;
    private readonly Button _load;
    private readonly Button _launch;
    private readonly Button _cancel;
    private readonly Button _unload;
    private readonly Label _feedback;

    private WorldSnapshot? _snapshot;
    private ExecutorId _dock;
    private StorageId _padHold;
    private MissionState? _underWay;
    private IReadOnlyList<OrderGoal> _loadOrders = Array.Empty<OrderGoal>();
    private IReadOnlyList<QueueTask> _unloadTasks = Array.Empty<QueueTask>();

    /// <summary>
    /// The pad and the mission under way that the refusal sentence was written against. A refusal
    /// is about the moment it was given; once the inspector shows another pad, or this pad's craft
    /// launches or lands, it describes a situation that is gone, and leaving it up would have the
    /// player reading an old reason under new buttons.
    /// </summary>
    private (ExecutorId Dock, MissionId? Mission)? _feedbackFor;

    public PadControls(ShellContext context)
    {
        _context = context;
        _sites = ShellContent.Catalog.Strata;

        AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        _mission = Reading(Row("MISSION"));

        _lastRow = Row("LAST");
        _last = Reading(_lastRow);
        _lastRow.Visible = false;

        var siteRow = Row("SITE");
        _site = new OptionButton { FocusMode = FocusModeEnum.None };
        foreach (var site in _sites)
        {
            _site.AddItem(Labels.Site(site.Id));
        }

        if (_sites.Count > 0)
        {
            _site.Select(0);
        }

        // A different site is a different question: what the pad lacks and what an unload keeps
        // both depend on it, and a refusal of a launch to the old site no longer applies.
        _site.ItemSelected += _ =>
        {
            ClearFeedback();
            if (_snapshot is { } snapshot)
            {
                Refresh(snapshot, _dock, _padHold);
            }
        };
        siteRow.AddChild(_site);

        var buttons = new HFlowContainer();
        buttons.AddThemeConstantOverride("h_separation", ShellPalette.SpaceSm);
        buttons.AddThemeConstantOverride("v_separation", ShellPalette.SpaceSm);
        AddChild(buttons);

        _load = ControlButton(buttons, "LOAD");
        _load.Pressed += () => IssueAll(_loadOrders);

        _launch = ControlButton(buttons, "LAUNCH");
        _launch.Pressed += () =>
        {
            if (Selected is { } site)
            {
                Issue(new LaunchExpedition(_dock, site.Id));
            }
        };

        _cancel = ControlButton(buttons, "CANCEL");
        _cancel.Pressed += () =>
        {
            if (_underWay is { } mission)
            {
                Issue(new CancelExpedition(mission.Id));
            }
        };

        _unload = ControlButton(buttons, "UNLOAD TO HOLD");
        _unload.Pressed += () => IssueAll(_unloadTasks);

        _feedback = new Label
        {
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            ThemeTypeVariation = ShellTheme.Prose,
        };
        _feedback.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        _feedback.AddThemeColorOverride("font_color", ShellPalette.StateFault);
        AddChild(_feedback);
    }

    private StratumDefinition? Selected => _sites.ElementAtOrDefault(_site.Selected);

    /// <summary>
    /// Brings the readings and the buttons in line with <paramref name="snapshot"/> for the pad
    /// <paramref name="dock"/>, whose hold is <paramref name="padHold"/>. Sets text and visibility
    /// only; no node is made or freed here.
    /// </summary>
    public void Refresh(WorldSnapshot snapshot, ExecutorId dock, StorageId padHold)
    {
        _snapshot = snapshot;
        _dock = dock;
        _padHold = padHold;

        var missions = PadMissions.For(snapshot, dock);
        _underWay = missions.UnderWay;

        if (_feedbackFor is { } written && written != (dock, _underWay?.Id))
        {
            ClearFeedback();
        }

        _mission.Text = _underWay is { } mission ? UnderWay(mission, snapshot.Tick) : "NONE";

        _lastRow.Visible = missions.LastFinished is not null;
        if (missions.LastFinished is { } last)
        {
            _last.Text = $"{Labels.Site(last.Site)} · {Labels.Phase(last.Phase)}";
        }

        var site = Selected;
        var idle = _underWay is null;

        _loadOrders = idle && site is not null
            ? PadCargo.Load(snapshot, site, padHold)
            : Array.Empty<OrderGoal>();
        _unloadTasks = idle
            ? PadCargo.Unload(snapshot, ShellContent.DefaultVessel, padHold, site)
            : Array.Empty<QueueTask>();

        // LOAD names what it orders, so the press says what the pad lacks without a row for it:
        // LOAD EXTRACTION BOT on the shipped mining site.
        _load.Visible = _loadOrders.Count > 0;
        if (_load.Visible)
        {
            _load.Text = "LOAD " + string.Join(" + ", _loadOrders.Select(o => Labels.Item(o.Goal.Item)));
        }

        _launch.Visible = idle && site is not null;
        _cancel.Visible = _underWay?.Phase == MissionPhase.Preparing;
        _unload.Visible = _unloadTasks.Count > 0;
    }

    /// <summary>
    /// The mission under way in one line: the site, the phase and, for a timed phase, the time
    /// left in m:ss. A tick is a simulated second. Unloading ends on room rather than on a tick,
    /// so it has no end to count down to and shows none, rather than a clock that never moves.
    /// </summary>
    private static string UnderWay(MissionState mission, long tick)
    {
        var text = $"{Labels.Site(mission.Site)} · {Labels.Phase(mission, tick)}";
        if (mission.PhaseEndsAtTick is not { } ends)
        {
            return text;
        }

        var left = Math.Max(0, ends - tick);
        var minutes = left / Units.TicksPerMinute;
        var seconds = left % Units.TicksPerMinute;
        return string.Create(CultureInfo.InvariantCulture, $"{text} · {minutes}:{seconds:00} LEFT");
    }

    /// <summary>
    /// Sends each command in turn and shows the first refusal. The rest are still sent: a load of
    /// two items where one cannot be planned should still order the other, as two presses would.
    /// </summary>
    private void IssueAll<T>(IReadOnlyList<T> commands) where T : Command
    {
        string? refusal = null;
        foreach (var command in commands.ToList())
        {
            if (_context.Actions.Execute.Invoke(command) is CommandRefused refused)
            {
                refusal ??= Labels.Refusal(refused);
            }
        }

        ShowFeedback(refusal);
    }

    private void Issue(Command command) =>
        ShowFeedback(_context.Actions.Execute.Invoke(command) is CommandRefused refused
            ? Labels.Refusal(refused)
            : null);

    /// <summary>
    /// Shows a refusal, or clears the last one on acceptance. Acceptance needs no words: the
    /// engine rebuilds its snapshot inside the command, so the next frame shows the pad as it now
    /// is, paused or not.
    /// </summary>
    private void ShowFeedback(string? refusal)
    {
        if (refusal is null)
        {
            ClearFeedback();
            return;
        }

        _feedback.Text = refusal;
        _feedback.Visible = true;
        _feedbackFor = (_dock, _underWay?.Id);
    }

    private void ClearFeedback()
    {
        _feedback.Text = string.Empty;
        _feedback.Visible = false;
        _feedbackFor = null;
    }

    /// <summary>A name and a reading on one line, the inspector's own row look.</summary>
    private HBoxContainer Row(string name)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(row);

        row.AddChild(ShellTheme.Text(name, ShellTheme.Caption));
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        return row;
    }

    /// <summary>
    /// The reading at the end of a row: <see cref="ShellTheme.Value"/>'s fixed-width face, with
    /// its colour and size as overrides, since a label carries one variation.
    /// </summary>
    private static Label Reading(Control row)
    {
        var reading = ShellTheme.Text(string.Empty, ShellTheme.Value);
        reading.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        reading.AddThemeColorOverride("font_color", ShellPalette.TextPrimary);
        row.AddChild(reading);
        return reading;
    }

    private static Button ControlButton(Control parent, string text)
    {
        var button = new Button
        {
            Text = text,
            FocusMode = FocusModeEnum.None,
            Visible = false,
            CustomMinimumSize = new Vector2(ShellPalette.ActionButtonWidth, ShellPalette.ActionButtonHeight),
        };
        button.AddThemeFontSizeOverride("font_size", ShellPalette.FontHeading);
        ShellTheme.ApplyGlass(button);
        parent.AddChild(button);
        return button;
    }
}
