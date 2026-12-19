using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A built Launch Pad's controls in the inspector: the mission under way and the last one home,
/// and the three orders a pad is run by (launch, call back, unload). The publisher demo is played
/// through these, and before them a launch existed only as a command the replay harness could send.
/// <para>
/// <b>LAUNCH opens the launch holoscreen</b> (launch holoscreen spec, Decision 12) through
/// <see cref="ShellActions.LaunchRequested"/>, and the launch is chosen and confirmed there: the
/// mission type, the site and the bot. The SITE picker that stood here is gone, and so is LOAD: a
/// launch crews the craft from the hangar, so there is nothing to carry onto the pad first, and a
/// site picked here would be a second copy of the screen's choice that the screen could not see.
/// CANCEL is offered while the craft is <see cref="MissionPhase.Preparing"/>, the one phase in which
/// nothing has left the pad, and UNLOAD TO HOLD sends what a trip brought home to the main hold.
/// </para>
/// <para>
/// Built once, when the inspector mounts, and refreshed per snapshot, never rebuilt: buttons rebuilt
/// every tick would lose the press under the player's cursor and the refusal written under them.
/// </para>
/// <para>
/// Which orders show is read from the pad's missions (<see cref="PadMissions"/>) and its cargo
/// (<see cref="PadCargo"/>), the projections the demo's playthrough reads too, so the inspector
/// never offers what the demo would not press. Whether an order is allowed is not decided here:
/// CANCEL and UNLOAD go through <see cref="ShellActions.Execute"/>, and a refusal is shown as the
/// kernel worded it (<see cref="Labels.Refusal(CommandRefused)"/>); a launch is refused on the
/// screen, by the same door. LAUNCH is offered whenever the pad has no mission under way, with or
/// without a bot free in the hangar, because the screen shows the empty bay and says why, rather
/// than this button being greyed out by a second copy of the launch rules that would drift.
/// </para>
/// </summary>
public sealed partial class PadControls : VBoxContainer
{
    private readonly ShellContext _context;

    private readonly Label _mission;
    private readonly Control _lastRow;
    private readonly Label _last;
    private readonly Button _launch;
    private readonly Button _cancel;
    private readonly Button _unload;
    private readonly Label _program;
    private readonly VBoxContainer _programText;
    private readonly Label _feedback;

    private ExecutorId _dock;
    private MissionState? _underWay;
    /// <summary>
    /// The room programs' one unload (<see cref="PadCargo.UnloadCommand"/>): one <c>UnloadPad</c>, which
    /// the kernel turns into a haul per item. Null while there is nothing free to unload or an unload is
    /// already under way, which is when the button is hidden.
    /// </summary>
    private UnloadPad? _unloadCommand;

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

        AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        _mission = Reading(Row("MISSION"));

        _lastRow = Row("LAST");
        _last = Reading(_lastRow);
        _lastRow.Visible = false;

        _program = Reading(Row("PROGRAM"));
        _programText = RoomControls.Listing();
        AddChild(_programText);

        var buttons = new HFlowContainer();
        buttons.AddThemeConstantOverride("h_separation", ShellPalette.SpaceSm);
        buttons.AddThemeConstantOverride("v_separation", ShellPalette.SpaceSm);
        AddChild(buttons);

        _launch = ControlButton(buttons, "LAUNCH");
        _launch.Pressed += () => _context.Actions.LaunchRequested.Invoke(_dock);

        _cancel = ControlButton(buttons, "CANCEL");
        _cancel.Pressed += () =>
        {
            if (_underWay is { } mission)
            {
                Issue(new CancelExpedition(mission.Id));
            }
        };

        _unload = ControlButton(buttons, "UNLOAD TO HOLD");
        _unload.Pressed += () =>
        {
            if (_unloadCommand is { } unload)
            {
                Issue(unload);
            }
        };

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

    /// <summary>
    /// Brings the readings and the buttons in line with <paramref name="snapshot"/> for the pad
    /// <paramref name="dock"/>. Sets text and visibility
    /// only; no node is made or freed here.
    /// </summary>
    public void Refresh(WorldSnapshot snapshot, ExecutorId dock)
    {
        _dock = dock;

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

        // The pad's program is empty and nothing runs it yet (reactor program spec, Decision 8). It is shown
        // so that the place a program goes is there before the tutorial asks for one, and says who does its
        // work today. There is no CHANGE: a pad's kind has one program.
        var program = snapshot.Executors.FirstOrDefault(e => e.Id == dock)?.Program is { } runs
            ? snapshot.Program(runs) : null;
        _program.Text = (program?.Label ?? "NONE").ToUpperInvariant();
        RoomControls.Fill(_programText,
            program is null or { Rules.Count: 0 } ? new[] { "(no rules: you press UNLOAD)" }
                : RuleText.Lines(program, ShellContent.Catalog).Select(line => line.Text).ToList(),
            null);

        var idle = _underWay is null;

        _unloadCommand = idle ? PadCargo.UnloadCommand(snapshot, dock) : null;

        _launch.Visible = idle;
        _cancel.Visible = _underWay?.Phase == MissionPhase.Preparing;
        _unload.Visible = _unloadCommand is not null;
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
        return row;
    }

    /// <summary>
    /// The reading at the end of a row: <see cref="ShellTheme.Value"/>'s fixed-width face, with
    /// its colour and size as overrides, since a label carries one variation.
    /// </summary>
    private static Label Reading(Control row)
    {
        // The rest of the row, right-aligned, wrapping rather than widening the inspector: a trip's
        // line (NATIVE STRATA · A DAY BEHIND · WORKING · 0:38 LEFT) is the longest reading it shows, and it
        // pushed the panel wider for as long as a craft was away.
        var reading = ShellTheme.Text(string.Empty, ShellTheme.Value);
        reading.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        reading.HorizontalAlignment = HorizontalAlignment.Right;
        reading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        reading.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        reading.AddThemeColorOverride("font_color", ShellPalette.TextPrimary);
        row.AddChild(reading);
        return reading;
    }

    private static Button ControlButton(Control parent, string text)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None, Visible = false };
        ShellTheme.ApplyCommand(button);
        ShellTheme.ApplyGlass(button);
        parent.AddChild(button);
        return button;
    }
}
