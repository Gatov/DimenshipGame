using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Dimenship.Ui;
using Dimenship.ShellModel.Demo;
using Godot;

namespace Dimenship.Rehearsal;

/// <summary>
/// One thing the autopilot does on a beat, as a presenter would: its <paramref name="Step"/> is
/// the sentence the report names if it cannot be done ("could not {Step}"), and
/// <paramref name="Act"/> answers whether the control it needed was on screen to be used.
/// </summary>
public sealed record PresenterMove(string Step, Func<Task<bool>> Act);

/// <summary>
/// Plays the publisher demo by itself, the way a presenter would, and measures it. It is a node on
/// the root and not on the start screen's scene, so it outlives the change to the shell, and it is
/// built only under <c>--rehearse</c> (<see cref="RehearsalSession"/>); a game started any other
/// way has none.
/// <para>
/// <b>All its time is frame time</b>: the sum of process deltas, never a wall clock, so a run at a
/// fixed frame rate (or written to a movie) reports what a live run reports, where a wall clock
/// would call a slow encode a slow demo. The frame clock is uncapped, unlike the overlay's own
/// reveal clock, which a load hitch may not spend: this is meant to record that hitch.
/// </para>
/// <para>
/// <b>It acts only while the demo is tracking</b>: a briefing or plate still revealing is waited
/// on and never acted on, and a settled one is read for the pace's time and then acknowledged
/// with Enter. A rehearsal that skipped a reveal would measure a demo no one sees. When it cannot
/// go on it says why through <see cref="RehearsalLog.Stop"/>, and a run it cannot finish is still
/// a report, never a hang.
/// </para>
/// </summary>
public partial class Autopilot : Node
{
    /// <summary>A wait for the game to answer a move gives up after this much frame time.</summary>
    private const long WaitTimeoutMs = 120_000;

    /// <summary>The whole run is capped here, so a demo that never ends reports and quits.</summary>
    private const long RunCapMs = 20 * 60 * 1000;

    private readonly RehearsalArguments _arguments;
    private readonly RehearsalLog _log = new();
    private readonly PresenterPace _pace = PresenterPace.Calm;

    private DemoOverlay? _overlay;

    /// <summary>
    /// The beat whose moves have been run in the current visit, null before any. A beat's moves run
    /// once per visit: a panel coming up on the same beat and being acknowledged would otherwise
    /// send the presenter through the beat's moves again. It is cleared when a different beat is
    /// seen, so the second visit to a beat (the debrief is visited twice) acts afresh.
    /// </summary>
    private string? _actedBeat;
    private long _clockMs;
    private bool _presenterWaiting;
    private bool _ended;

    public Autopilot(RehearsalArguments arguments)
    {
        _arguments = arguments;
        Name = "Autopilot";
    }

    public override void _Ready()
    {
        _ = Run();
    }

    /// <summary>
    /// Adds a frame's delta to the clock, then gives the log what is on screen. The log is fed once
    /// an overlay exists and not before: the start screen and the shell's loading frames are not the
    /// demo, and a first interval running from the process start would bill the load to the intro.
    /// </summary>
    public override void _Process(double delta)
    {
        if (_ended)
        {
            return;
        }

        _clockMs += (long)Math.Round(delta * 1000);

        var overlay = FindOverlay();
        if (overlay is not null)
        {
            _log.Observe(_clockMs, overlay.Glance, _presenterWaiting);
        }
    }

    private DemoOverlay? FindOverlay()
    {
        if (_overlay is not null && IsInstanceValid(_overlay))
        {
            return _overlay;
        }

        _overlay = GetTree().Root.FindChild("DemoOverlay", true, false) as DemoOverlay;
        return _overlay;
    }

    /// <summary>
    /// The seam Task 3 fills in: what a presenter does on a beat, in order. Null means nothing is
    /// known for the beat and the run stops there with that said, which is a different answer from an
    /// empty list (nothing to press, wait for the game), and is how a beat added to the demo without
    /// a rehearsal for it shows up as a report and not as a silent wait.
    /// </summary>
    private IReadOnlyList<PresenterMove>? MovesFor(string beatId) => null;

    private async Task Run()
    {
        try
        {
            await Play();
        }
        catch (Exception exception)
        {
            // A fault in the autopilot must still end in a report and an exit status: a rehearsal
            // that threw in a continuation would leave the game running with nobody driving it.
            GD.PushError($"Rehearsal autopilot fault: {exception}");
            _log.Stop("keep going", $"autopilot fault: {exception.Message}");
        }

        End();
    }

    private async Task Play()
    {
        if (!await PressDemo() || !await WaitForOverlay())
        {
            return;
        }

        while (!_ended)
        {
            if (_clockMs > RunCapMs)
            {
                _log.Stop("finish the demo", "over 20 minutes");
                return;
            }

            var glance = FindOverlay()?.Glance;
            if (glance is null)
            {
                await NextFrame();
                continue;
            }

            if (glance.Finished)
            {
                return;
            }

            if (_actedBeat is not null && glance.BeatId != _actedBeat)
            {
                _actedBeat = null;
            }

            if (glance.Revealing)
            {
                await NextFrame();
                continue;
            }

            if (glance.AwaitsPresenter)
            {
                if (!await Acknowledge(glance))
                {
                    return;
                }

                continue;
            }

            if (!await ActOn(glance))
            {
                return;
            }
        }
    }

    /// <summary>
    /// Reads the settled panel for the pace's time, which is the autopilot's own and not the game's,
    /// so the log does not count it as a still screen, then presses Enter and waits for the game to
    /// show something else.
    /// </summary>
    private async Task<bool> Acknowledge(DemoGlance glance)
    {
        var readMs = glance.Plate
            ? _pace.ReadPlateMs
            : glance.BeatId == "debrief" ? _pace.ReadDebriefMs : _pace.ReadBriefingMs;

        _presenterWaiting = false;
        await Pause(readMs);

        PressEnter();
        return await WaitForChange(glance, $"wait for {glance.BeatId} to move on");
    }

    /// <summary>Runs a beat's moves once per visit, then waits for the game to move on.</summary>
    private async Task<bool> ActOn(DemoGlance glance)
    {
        if (_actedBeat != glance.BeatId)
        {
            var moves = MovesFor(glance.BeatId);
            if (moves is null)
            {
                _log.Stop($"act on {glance.BeatId}", "no presenter moves for this beat");
                return false;
            }

            _actedBeat = glance.BeatId;
            foreach (var move in moves)
            {
                if (!await move.Act())
                {
                    _log.Stop(move.Step, "not on screen");
                    return false;
                }
            }
        }

        return await WaitForChange(glance, $"wait for {glance.BeatId} to move on");
    }

    /// <summary>
    /// Waits, as a presenter waits for the game to answer, until the beat changes or glass comes up
    /// or the demo ends, in frame time. <see cref="_presenterWaiting"/> is true only here: the
    /// log counts a screen that does not move as a still run only while a move has been made and the
    /// game owes an answer, never during the autopilot's own reading.
    /// </summary>
    private async Task<bool> WaitForChange(DemoGlance from, string step)
    {
        // One frame first: input parsed this frame is flushed at the next, so the unchanged glance
        // is not mistaken for the game having ignored the press.
        await NextFrame();

        _presenterWaiting = true;
        var startMs = _clockMs;
        while (!_ended)
        {
            var now = FindOverlay()?.Glance;
            if (now is null || now.Finished || now.BeatId != from.BeatId
                || now.Briefing != from.Briefing || now.Plate != from.Plate
                || (now.Revealing && !from.Revealing))
            {
                _presenterWaiting = false;
                return true;
            }

            if (_clockMs > RunCapMs)
            {
                _log.Stop("finish the demo", "over 20 minutes");
                return false;
            }

            if (_clockMs - startMs > WaitTimeoutMs)
            {
                _log.Stop(step, "nothing changed in 120 s");
                return false;
            }

            await NextFrame();
        }

        return false;
    }

    /// <summary>
    /// Presses the start screen's Demo button. This is the one direct emission the run allows, since
    /// no real click is on hand yet; it is a stand-in for a click made through the presenter's
    /// hands, and is replaced by one.
    /// </summary>
    private async Task<bool> PressDemo()
    {
        await NextFrame();

        var button = GetTree().CurrentScene?.FindChild("DemoButton", true, false) as Button;
        if (button is null)
        {
            _log.Stop("press Demo", "not on screen");
            return false;
        }

        button.EmitSignal(BaseButton.SignalName.Pressed);
        return true;
    }

    /// <summary>
    /// Waits for the demo's overlay to exist, in frame time. A press of Demo that never produces one
    /// (the shell failed to open, or the request was refused) must end the run with a reason inside
    /// the step's own timeout, and not spin to the twenty-minute cap with nothing on screen.
    /// </summary>
    private async Task<bool> WaitForOverlay()
    {
        var startMs = _clockMs;
        while (FindOverlay() is null)
        {
            if (_clockMs - startMs > WaitTimeoutMs)
            {
                _log.Stop("open the demo", "no demo overlay in 120 s");
                return false;
            }

            await NextFrame();
        }

        return true;
    }

    private void PressEnter()
    {
        foreach (var pressed in new[] { true, false })
        {
            Input.ParseInputEvent(new InputEventKey
            {
                Keycode = Key.Enter,
                PhysicalKeycode = Key.Enter,
                Pressed = pressed,
            });
        }
    }

    /// <summary>A pause of the autopilot's own, on a game-time timer, with nothing awaited from the game.</summary>
    private async Task Pause(long ms)
    {
        await ToSignal(GetTree().CreateTimer(ms / 1000.0), SceneTreeTimer.SignalName.Timeout);
    }

    private async Task NextFrame()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>
    /// Judges the log, writes <c>report.md</c>, prints the same Markdown and quits with the report's
    /// exit status (0 clean, 1 findings, 2 could not finish). A report that could not be written is
    /// an error on the console and does not change the status, because the printed copy is whole.
    /// </summary>
    private void End()
    {
        if (_ended)
        {
            return;
        }

        try
        {
            // The demo's last glance is taken in here and not left to _Process: a continuation runs
            // before this frame's _Process, so a run that ends on seeing the demo finished would
            // otherwise report INCOMPLETE and cut the last beat a frame short.
            if (FindOverlay()?.Glance is { Finished: true } finished)
            {
                _log.Observe(_clockMs, finished, false);
            }

            _ended = true;

            var report = RehearsalReport.Of(_log, RehearsalTargets.D1, RehearsalLimits.Spec);
            var window = GetWindow().Size;
            var markdown = report.ToMarkdown(
                string.Create(CultureInfo.InvariantCulture, $"{window.X}x{window.Y}"), _pace);

            try
            {
                var dir = _arguments.OutDir.StartsWith("user://", StringComparison.Ordinal)
                    ? ProjectSettings.GlobalizePath(_arguments.OutDir)
                    : _arguments.OutDir;
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "report.md"), markdown, new UTF8Encoding(false));
            }
            catch (Exception exception)
            {
                GD.PushError($"Rehearsal could not write its report to {_arguments.OutDir}: {exception.Message}");
            }

            GD.Print(markdown);
            GetTree().Quit(report.ExitCode);
        }
        catch (Exception exception)
        {
            // Whatever went wrong building the report, the process must still end: this runs in a
            // task nobody awaits, so an exception left to escape would leave the game running with
            // no autopilot and no exit status.
            _ended = true;
            GD.PushError($"Rehearsal could not report: {exception}");
            GetTree().Quit(2);
        }
    }
}
