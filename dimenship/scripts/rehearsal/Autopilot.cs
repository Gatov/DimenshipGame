using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
/// <paramref name="Act"/> does it and answers null, or answers why it could not, in the move's own
/// words. The reason is the move's because only the move knows it: a LAUNCH refused six times read
/// "not on screen" when the caller supplied the reason, which sends whoever reads the report looking
/// for a missing button that was there and pressed.
/// </summary>
public sealed record PresenterMove(string Step, Func<Task<string?>> Act);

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

    /// <summary>A control a move needs is given this long, in frame time, to appear after what opens it.</summary>
    private const long UiWaitMs = 5_000;

    /// <summary>The whole run is capped here, so a demo that never ends reports and quits.</summary>
    private const long RunCapMs = 20 * 60 * 1000;

    /// <summary>What a move that found no control to use answers.</summary>
    private const string NotOnScreen = "not on screen";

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

    /// <summary>
    /// The last glance taken of a live overlay. The overlay frees itself when the last beat is
    /// acknowledged, so the end of a demo is, to the autopilot, an overlay that was there and is
    /// not: this is what it was showing when it went.
    /// </summary>
    private DemoGlance? _lastGlance;

    private bool _overlayGone;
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
            _lastGlance = overlay.Glance;
            _log.Observe(_clockMs, _lastGlance, _presenterWaiting);
        }
    }

    /// <summary>
    /// Sizes the window to <c>--resolution WxH</c> if the run was given one. The engine's own switch
    /// is applied first and then overwritten at startup by the settings' window size (the
    /// player's chosen resolution, 1920x1080 by default), so a rehearsal asked for 1280x720 would
    /// report a window it was not given, and two runs at "different" sizes would be one run twice.
    /// It touches only this process's window and never the settings file, so a rehearsal still
    /// leaves what the presenter chose alone.
    /// </summary>
    private static void HonourResolution()
    {
        // The process's own command line: the engine consumes its switches, so neither
        // OS.GetCmdlineArgs nor the user args still hold this one by the time a node reads them.
        var args = System.Environment.GetCommandLineArgs();
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i] != "--resolution")
            {
                continue;
            }

            var parts = args[i + 1].Split('x');
            if (parts.Length == 2
                && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var width)
                && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var height)
                && width > 0 && height > 0)
            {
                DisplayServer.WindowSetSize(new Vector2I(width, height));
            }

            return;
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
    /// What a presenter does on a beat, in order, as the demo's own D1 script has it. Null means
    /// nothing is known for the beat and the run stops there with that said, which is a different
    /// answer from an empty list (nothing to press, wait for the game), and is how a beat added to
    /// the demo without a rehearsal for it shows up as a report and not as a silent wait. The
    /// plates and the debriefs are acknowledged by the loop and never reach here; the program beat
    /// has nothing to press because acknowledging its briefing opens Programs on Archive Retrieval,
    /// which is its objective.
    /// <para>
    /// Every move looks its control up afresh after waiting for it, and none holds a node, because
    /// the shell frees a view's panels on each switch.
    /// </para>
    /// </summary>
    private IReadOnlyList<PresenterMove>? MovesFor(string beatId)
    {
        switch (beatId)
        {
            case "build_pad":
                return new List<PresenterMove>(SelectPad())
                {
                    Press("press BUILD", "BUILD"),
                    Press("press CONFIRM BUILD", "CONFIRM BUILD"),
                    FastForward(),
                };

            case "extraction_bot":
                return Assemble("Extraction Bot");

            case "evidence_bot":
                return Assemble("Evidence Bot");

            case "rift":
                return new List<PresenterMove>(SelectPad())
                {
                    PickSite("Rift"),
                    LoadIfShown(),
                    PressLaunch(),
                    new("wait for the craft to land (UNLOAD TO HOLD)", () => OnTheGame(async () =>
                    {
                        var startMs = _clockMs;
                        while (Hands.Button("UNLOAD TO HOLD") is null)
                        {
                            if (_clockMs - startMs > WaitTimeoutMs)
                            {
                                return "no UNLOAD TO HOLD in 120 s";
                            }

                            await ResumeIfPaused();
                            await NextFrame();
                        }

                        return null;
                    })),
                    Press("press UNLOAD TO HOLD", "UNLOAD TO HOLD"),
                    FastForward(),
                };

            case "program":
                return new List<PresenterMove>();

            case "archive":
                return Launch("Archive");

            case "fix":
                return new List<PresenterMove>
                {
                    Press("open Programs", "Programs"),
                    new("drop Wait Until Clear before take a sample", async () =>
                    {
                        var dropped = await Hands.DropBefore("Wait Until Clear", "take a sample");
                        await Pause(_pace.ActionMs);
                        return dropped ? null : "not on screen, or the block refused the drop";
                    }),
                }.Concat(Launch("Archive")).ToList();

            default:
                return null;
        }
    }

    /// <summary>
    /// Presses Space if the status bar reads PAUSED, as a presenter would on seeing the game stop
    /// under them. The driver pauses on a plan's completion by design (it is the player's next turn),
    /// and a plan finishing while a craft is away stops the trip's clock; an autopilot that only
    /// watched would wait out its whole timeout on a game that was waiting on it. Looked up at most
    /// once a second of frame time, because it walks the whole tree.
    /// </summary>
    private async Task ResumeIfPaused()
    {
        if (_clockMs - _lastPauseCheckMs < 1_000)
        {
            return;
        }

        _lastPauseCheckMs = _clockMs;
        if (Hands.Label("PAUSED") is not null)
        {
            // Said on the console, never absorbed: a clock that stopped under the presenter is a
            // stall the presenter would hit too, and a report that hid it would look cleaner than
            // the demo is.
            GD.Print($"rehearsal: resumed a paused clock in {_lastGlance?.BeatId ?? _actedBeat}");
            await Hands.Key(Key.Space);
        }
    }

    private long _lastPauseCheckMs;

    private PresenterHands Hands => _hands ??= new PresenterHands(this);

    private PresenterHands? _hands;

    /// <summary>Opens the base graph and selects Launch Pad 1, the way a presenter does: the graph is given focus by a click on a card first, so that F fits it.</summary>
    private IEnumerable<PresenterMove> SelectPad() => new[]
    {
        Press("open the Base Graph", "Base Graph"),
        ClickLabel("click the Resource Storage card", "Resource Storage"),
        PressKey("fit the graph (F)", Key.F),
        ClickLabel("click the Launch Pad 1 card", "Launch Pad 1"),
    };

    private List<PresenterMove> Assemble(string bot) => new()
    {
        Press("open Robotics", "Robotics"),
        ClickLabel($"click {bot}", bot),
        Press("press ASSEMBLE", "ASSEMBLE"),
        Press("press CONFIRM ASSEMBLE", "CONFIRM ASSEMBLE"),
        FastForward(),
    };

    private List<PresenterMove> Launch(string site) => new List<PresenterMove>(SelectPad())
    {
        PickSite(site),
        LoadIfShown(),
        PressLaunch(),
    };

    /// <summary>Waits for a button to be on screen and enabled, then clicks it, then lets a presenter's beat pass.</summary>
    private PresenterMove Press(string step, string prefix) => new(step, async () =>
    {
        if (await Hands.Until(() => Hands.Button(prefix), UiWaitMs) is not { } button)
        {
            return NotOnScreen;
        }

        await Hands.Click(button);
        await Pause(_pace.ActionMs);
        return null;
    });

    /// <summary>
    /// LAUNCH, and again after F8 for as long as the pad says it lacks what the site needs. LOAD
    /// orders the bot onto the pad and F8 fast-forwards, but a fast-forward stops where the director
    /// ticks an objective or a plan leaves Active, which can be before the last of the cargo is
    /// aboard; the pad's inspector then says so in a refusal and a presenter does what the demo's
    /// own script does, which is to wait it out and press LAUNCH again. A bounded number of tries, so
    /// a pad that will never be loaded fails the move and does not press forever. The wait between
    /// tries is a wait on the game (<see cref="OnTheGame{T}"/>), so a screen that stands still in it
    /// is a still run the report can see.
    /// </summary>
    private PresenterMove PressLaunch() => new("press LAUNCH", async () =>
    {
        const int tries = 6;
        for (var attempt = 0; attempt < tries; attempt++)
        {
            if (await Hands.Until(() => Hands.Button("LAUNCH"), UiWaitMs) is not { } button)
            {
                // No LAUNCH button after an earlier try means the craft is away.
                return attempt > 0 ? null : NotOnScreen;
            }

            await Hands.Click(button);
            await Pause(_pace.ActionMs);
            if (Hands.Label("REFUSED") is null)
            {
                return null;
            }

            GD.Print($"rehearsal: LAUNCH refused in {_actedBeat}, pressed F8 and retried");
            await OnTheGame(async () =>
            {
                await Hands.Key(Key.F8);
                await Pause(_pace.ActionMs);
                return true;
            });
        }

        return "LAUNCH refused six times";
    });

    /// <summary>
    /// Runs a wait on the game inside a move with <see cref="_presenterWaiting"/> set, and clears it
    /// however the wait ends. A move's waits ran with the flag false (the rift's wait for UNLOAD TO
    /// HOLD, the F8 between refused LAUNCHes), so a screen standing still there was invisible to
    /// the report, which is the very stall a rehearsal exists to find. A wait for a control to appear
    /// before a click is not wrapped: that is the autopilot's own hands, not the game owing an answer.
    /// </summary>
    private async Task<T> OnTheGame<T>(Func<Task<T>> wait)
    {
        _presenterWaiting = true;
        try
        {
            return await wait();
        }
        finally
        {
            _presenterWaiting = false;
        }
    }

    private PresenterMove ClickLabel(string step, string text) => new(step, async () =>
    {
        if (await Hands.Until(() => Hands.Label(text), UiWaitMs) is not { } label)
        {
            return NotOnScreen;
        }

        await Hands.Click(label);
        await Pause(_pace.ActionMs);
        return null;
    });

    private PresenterMove PressKey(string step, Key key) => new(step, async () =>
    {
        await Hands.Key(key);
        await Pause(_pace.ActionMs);
        return null;
    });

    /// <summary>F8, the presenter's fast-forward, which runs a wait to its end and stops where the director ticks an objective.</summary>
    private PresenterMove FastForward() => PressKey("fast-forward (F8)", Key.F8);

    private PresenterMove PickSite(string site) => new($"pick the {site} site", async () =>
    {
        if (!await Hands.Until(() => Hands.PickSite(site), UiWaitMs))
        {
            return NotOnScreen;
        }

        await Pause(_pace.ActionMs);
        return null;
    });

    /// <summary>
    /// LOAD and F8, only when a LOAD button shows. A pad that already holds what the site needs
    /// shows none (after the program's fix the bot is back on the pad), and a presenter does not
    /// press what is not there. Looked up after the pace's pause, because the pad's inspector
    /// redraws on the tick after a site is picked.
    /// </summary>
    private PresenterMove LoadIfShown() => new("load the pad", async () =>
    {
        if (Hands.Button("LOAD") is not { } load)
        {
            return null;
        }

        await Hands.Click(load);
        await Pause(_pace.ActionMs);
        await Hands.Key(Key.F8);
        await Pause(_pace.ActionMs);
        return null;
    });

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

        // After the shell is up and not before: the settings' own window size is applied while the
        // start screen and the shell load, and a size set earlier is overwritten by it.
        HonourResolution();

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
                if (_lastGlance is not null)
                {
                    // The overlay that was there is gone. It frees itself when the last beat is
                    // done, and spinning on for the run's cap in front of nothing would report a
                    // demo that finished as one that never ended. But it is the end only if the
                    // last beat was on screen: an overlay freed in the middle of the demo (a jump
                    // that failed, a scene change, a fault) read as finished reported CLEAN and
                    // exit 0 over a demo nobody saw through.
                    if (_lastGlance.BeatId == PublisherDemo.Beats[^1].Id)
                    {
                        _overlayGone = true;
                    }
                    else
                    {
                        _log.Stop("finish the demo", $"the demo overlay closed in {_lastGlance.BeatId}");
                    }

                    return;
                }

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
                if (await move.Act() is { } reason)
                {
                    _log.Stop(move.Step, reason);
                    return false;
                }
            }
        }

        return await WaitForChange(glance, $"wait for {glance.BeatId} to move on");
    }

    /// <summary>
    /// Waits, as a presenter waits for the game to answer, until the beat changes or glass comes up
    /// or the demo ends, in frame time. <see cref="_presenterWaiting"/> is true here and inside a
    /// move's own waits on the game (<see cref="OnTheGame{T}"/>), and nowhere else: the log counts
    /// a screen that does not move as a still run only while a move has been made and the game owes
    /// an answer, never during the autopilot's own reading or its hands finding a control.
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

            await ResumeIfPaused();
            await NextFrame();
        }

        return false;
    }

    /// <summary>
    /// Presses the start screen's Demo button with a real click, as the presenter does, through the
    /// same hands as every other move.
    /// </summary>
    private async Task<bool> PressDemo()
    {
        await NextFrame();

        if (await Hands.Until(() => Hands.Button("Demo"), UiWaitMs) is not { } button)
        {
            _log.Stop("press Demo", "not on screen");
            return false;
        }

        await Hands.Click(button);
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
            else if (_overlayGone && _lastGlance is not null)
            {
                _log.Observe(_clockMs, _lastGlance with { Finished = true }, false);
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
