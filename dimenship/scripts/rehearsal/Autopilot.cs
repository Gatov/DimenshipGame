using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Ui;
using Dimenship.ShellModel.Computing;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using Dimenship.ShellModel.Robotics;
using Godot;

namespace Dimenship.Rehearsal;

/// <summary>
/// One thing the autopilot does on a beat, as a presenter would: its <paramref name="Step"/> is
/// the sentence the report names if it cannot be done ("could not {Step}"), and
/// <paramref name="Act"/> does it and answers null, or answers why it could not, in the move's own
/// words. The reason is the move's because only the move knows it: a move that failed for a reason of
/// its own once read "not on screen" when the caller supplied the reason, which sends whoever reads
/// the report looking for a missing button that was there and pressed.
/// <para>
/// <paramref name="Skips"/> is a move that takes the picture away from what is being said of it, F8 above all, so a presenter who speaks finishes the
/// sentence first.
/// </para>
/// </summary>
public sealed record PresenterMove(string Step, Func<Task<string?>> Act, bool Skips = false);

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
    /// <summary>
    /// A wait for the game to answer a move gives up after this much frame time: longer when the pace watches its
    /// waits at ×5 (<see cref="PresenterPace.WatchesWaits"/>), since it sees the evidence bot's assembly
    /// through, which F8 skips.
    /// </summary>
    private long WaitTimeoutMs => _pace.WatchesWaits ? 360_000 : 120_000;

    /// <summary>The whole run is capped here, so a demo that never ends reports and quits.</summary>
    private const long RunCapMs = 20 * 60 * 1000;

    /// <summary>What a move that found no control to use answers.</summary>
    private const string NotOnScreen = "not on screen";

    /// <summary>How a wait that timed out says so, from the timeout itself so the two cannot disagree.</summary>
    private string NothingFor => $"{WaitTimeoutMs / 1000} s";

    private readonly RehearsalArguments _arguments;
    private readonly RehearsalLog _log = new();
    private readonly PresenterPace _pace;

    private DemoOverlay? _overlay;

    /// <summary>
    /// The beat whose moves have been run, null before any. A beat's moves run once: a panel coming
    /// up on the same beat and being acknowledged would otherwise send the presenter through the
    /// beat's moves again.
    /// </summary>
    private string? _actedBeat;

    /// <summary>
    /// The frame time so far, in seconds, summed whole and rounded only when it is read. A movie's frames are 33.3 ms, and rounding each one ran the clock
    /// a hundredth slow, which is six seconds of subtitles at the end of ten minutes.
    /// </summary>
    private double _seconds;

    private long _clockMs;

    /// <summary>What a movie of this run had already drawn when the autopilot came to be, so a subtitle is timed from the video's first frame.</summary>
    private long _drawnBeforeMs;

    /// <summary>The presenter's words as they are said, at a pace that speaks (<see cref="PresenterPace.Speaks"/>).</summary>
    private readonly SubtitleTrack _subtitles = new();

    /// <summary>
    /// The last glance taken of a live overlay. The overlay frees itself when the last beat is
    /// acknowledged, so the end of a demo is, to the autopilot, an overlay that was there and is
    /// not: this is what it was showing when it went.
    /// </summary>
    private DemoGlance? _lastGlance;

    private bool _presenterWaiting;
    private long _lastPauseCheckMs;

    public Autopilot(RehearsalArguments arguments)
    {
        _arguments = arguments;
        _pace = arguments.Pace;
        Hands = new PresenterHands(this);
        Name = "Autopilot";
    }

    private PresenterHands Hands { get; }

    public override void _Ready()
    {
        _drawnBeforeMs = (long)(Engine.GetProcessFrames() * GetProcessDeltaTime() * 1000);
        _ = Run();
    }

    /// <summary>
    /// Adds a frame's delta to the clock, then gives the log what is on screen. The log is fed once
    /// an overlay exists and not before: the start screen and the shell's loading frames are not the
    /// demo, and a first interval running from the process start would bill the load to the intro.
    /// </summary>
    public override void _Process(double delta)
    {
        _seconds += delta;
        _clockMs = (long)(_seconds * 1000);

        var overlay = FindOverlay();
        if (overlay is not null)
        {
            _lastGlance = overlay.Glance;
            _log.Observe(_clockMs, _lastGlance, _presenterWaiting);
        }
    }

    /// <summary>
    /// Says once a beat that the computer's own mouse moved over the window. A click cannot be lost to it (<see cref="PresenterHands.ClickAt"/>), but a drag still
    /// can, and a run that stopped should say whether a hand was on the mouse. The pad's drag moves that mouse itself, so its beat says it too.
    /// </summary>
    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseMotion { Device: not PresenterHands.Device } && _lastGlance?.BeatId is { } beat && beat != _mouseSeenIn)
        {
            _mouseSeenIn = beat;
            GD.Print($"rehearsal: the computer's own mouse moved in {beat}");
        }
    }

    private string? _mouseSeenIn;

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
        if (Array.IndexOf(args, "--resolution") is var at and >= 0 && at + 1 < args.Length
            && args[at + 1].Split('x') is [var across, var down]
            && int.TryParse(across, NumberStyles.None, CultureInfo.InvariantCulture, out var width)
            && int.TryParse(down, NumberStyles.None, CultureInfo.InvariantCulture, out var height)
            && width > 0 && height > 0)
        {
            DisplayServer.WindowSetSize(new Vector2I(width, height));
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
    /// plates are acknowledged by the loop and never reach here.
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
                return
                [
                    .. SelectPad(),
                    Press("press BUILD", "BUILD"),
                    Press("press CONFIRM BUILD", "CONFIRM BUILD"),
                    FastForward(),
                ];

            case "evidence_bot":
                // The camera, the hover engine and the camouflage before ASSEMBLE, which would make the bot without them. A click on its row only highlights it.
                return Assemble(
                    ClickWhen("press SURVEYOR", () => Choice(CardWords.Frame, "SURVEYOR")),
                    ClickWhen("press the TOOL box", () => SocketOnStage("TOOL")),
                    ClickWhen("click the High-Res Evidence Camera", () => PanelSaying<PickerRow>("High-Res Evidence Camera")),
                    Press("press FIT HIGH-RES EVIDENCE CAMERA", "FIT HIGH-RES"),
                    ClickWhen("press the THRUSTER box", () => SocketOnStage("THRUSTER")),
                    ClickWhen("click the Hover Engine", () => PanelSaying<PickerRow>("Hover Engine")),
                    Press("press FIT HOVER ENGINE", "FIT HOVER ENGINE"),
                    ClickWhen("press the DEFENSE box", () => SocketOnStage("DEFENSE")),
                    ClickWhen("click the Camouflage", () => PanelSaying<PickerRow>("Camouflage")),
                    Press("press FIT CAMOUFLAGE", "FIT CAMOUFLAGE"));

            case "rift":
                return
                [
                    .. Launch("MINING", "SHALLOW RIFT"),
                    .. VisitTheEvents(),
                    .. LandAndUnload(),
                    FastForward(),
                ];

            // The lesson as its hints tell it. Empty is the built-in the pad starts on, and the first rule copies it.
            case "automate_pad":
                return
                [
                    .. SelectPad(),
                    Press("press PROGRAM: EMPTY", "PROGRAM: EMPTY"),
                    Press("press + ADD RULE", "+ ADD RULE"),
                    new("drag IF this carries cargo into the rule", () => DragIntoTheGap("this carries cargo")),
                    new("drag UNLOAD this into the IF", () => DragIntoTheGap("this")),

                    // The lawyer's messages begin as the program is applied.
                    Press("press APPLY", "APPLY") with { Skips = true },
                ];

            case "watch":
                return Launch("INVESTIGATION", "NATIVE STRATA · A DAY BEHIND");

            // While Mara checks: the scan, the miner and the second fighter, given one after another, and none of them waited for until all three
            // are under way (demo fights spec, Decision 3).
            case "prepare":
                return
                [
                    .. ScanForSites(),
                    .. Launch("MINING", "SHALLOW RIFT"),
                    Press("open Robotics", "Robotics"),
                    ClickWhen("press the fighter in the list", () => Fighter() is { } name ? PanelSaying<RosterList.Entry>(name) : null),
                    Press("press CREATE COPY", CardWords.CreateCopy),
                    .. OrderTheBot(),
                    new("fast-forward (F8) until all three are done", FastForwardOutOf, Skips: true),
                ];

            // The first bay is filled with the first fighter as the screen opens. The beat ends as the craft lands, so the wait for it is the loop's own.
            case "ship_wreck":
                return
                [
                    .. Launch("COMBAT", "SHIP WRECK",
                        ClickLabel("click bay 2's ADD A BOT", "ADD A BOT"),
                        new("pick the second fighter for bay 2", () => PickInBayPicker("Hauler"))),
                    new("watch the fight", () => Pause(WatchTripMs)),
                ];

            // The fighters' lesson as its hints tell it: scan, why, change, try, fly. The scan comes first since it takes a minute, and the rest is done
            // under it. The fight is played again from its line of the log and the bot that ran asked why, where it turned back. Then its number lowered,
            // and twenty swarms flown against it, whose totals are left up to be read. Then the same crew: the launch screen opens with the crew last
            // sent, so nothing is picked. Then the wait for Mara's reply, fast-forwarded.
            case "fix_fighters":
                return
                [
                    .. ScanForSites(),
                    new("click the EVENTS card", ShowTheEvents),
                    new("press REPLAY on the fight in the log", PressReplay),
                    new("press the lane where the first bot turned back", PressWhereTheFirstTurnedBack),
                    new("read why it left", ReadAndGoOn),
                    Press("open Programs", "Programs"),
                    ClickWhen("click Fighting drones under BOTS", () => PanelSaying<ListRow>("Fighting drones")),
                    new("type 15 over the 30 in IF armour is < 30 %", () => TypeOver("IF", 30, 15)),
                    Press("press APPLY", "APPLY"),
                    Press("press SIMULATE", SimulationWords.Simulate),
                    new("see the simulation's setup settle", () => WaitToSettle(SimulationSetupScreen)),
                    new("read the twenty fights", ReadAndGoOn),
                    new("press RUN SIMULATION", RunSimulation),
                    new("watch the simulation", ReadAndGoOn),
                    new("wait for the scan's coordinates", WaitForTheCoordinates, Skips: true),
                    .. Launch("COMBAT", "SHIP WRECK"),
                    new("wait for the craft to land", WaitForTheCraft),
                    new("read the fight's report", ReadAndGoOn),
                    new("fast-forward (F8) to Mara's reply", FastForwardOutOf, Skips: true),
                ];

            default:
                return null;
        }
    }

    /// <summary>
    /// The vessel as the driver has it. Read for one thing, which trip the log's line is about: the presenter reads that
    /// off the line's words, and the autopilot has no eyes for a sentence.
    /// </summary>
    private WorldSnapshot? Vessel() => (GetTree().Root.FindChild("SimulationDriver", true, false) as SimulationDriver)?.Snapshot;

    /// <summary>
    /// The log in the console's main space: a click on the EVENTS card, and nothing where the log already stands there,
    /// as it does after a jump, when no pad has a feed yet and the events are the one feed there is. A presenter who
    /// sees the log does not look for its card, and a move that did would stop a run over a log in plain sight.
    /// </summary>
    private async Task<string?> ShowTheEvents()
    {
        if (Hands.All<EventLogPanel>("Control").Any(log => log.IsVisibleInTree()))
        {
            return null;
        }

        return await ClickWhen("click the EVENTS card", () => Card(events: true)).Act();
    }

    /// <summary>The replay's lanes as they stand on screen, or null while no replay shows any.</summary>
    private ReplayLanesView? LanesOnScreen() =>
        Hands.All<ReplayLanesView>("Control").FirstOrDefault(view => view.IsVisibleInTree() && view.ShowsLanes);

    /// <summary>
    /// REPLAY on the line of the last trip home, pressed where the log draws it, and the replay standing with its lanes,
    /// which is how a press that was taken shows. The place is the log's own answer (<c>EventLogPanel.LinkPlace</c>) and
    /// is asked again each frame until it has one, since the log is drawn a frame or two after its card is pressed.
    /// </summary>
    private async Task<string?> PressReplay()
    {
        if (Vessel()?.Missions.LastOrDefault(mission => mission.Phase == MissionPhase.Delivered) is not { } trip)
        {
            return "no trip is home";
        }

        (Control Output, Vector2 At)? Link() =>
            Hands.All<EventLogPanel>("Control").Select(log => log.LinkPlace(trip.Id)).FirstOrDefault(place => place is not null);

        if (!await Hands.Until(() => Link() is not null, PresenterHands.UiWaitMs) || Link() is not { } link)
        {
            return "the log shows no REPLAY for the last trip home";
        }

        await Hands.ClickAt(link.Output, link.At);
        if (!await Hands.Until(() => LanesOnScreen() is not null, PresenterHands.UiWaitMs))
        {
            return "no replay with lanes came up";
        }

        await Hands.Pause(_pace.ActionMs);
        return null;
    }

    /// <summary>
    /// A press on the lane of the bot that left the fight first, where it turned back, and the lesson's step for it ticking, which is how the
    /// press shows as one that asked a bot why: a press that missed the lanes would move nothing and tick nothing.
    /// </summary>
    private async Task<string?> PressWhereTheFirstTurnedBack()
    {
        if (LanesOnScreen() is not { } view || view.PlaceOfRetreat(PublisherDemo.FirstToLeave) is not { } turned)
        {
            return "no lane shows a bot turning back";
        }

        var asked = ObjectiveOf(FightersLesson, "See why");
        await Hands.ClickAt(view, turned);
        if (!await Hands.Until(() => Ticked(FightersLesson, asked), PresenterHands.UiWaitMs))
        {
            return "the press did not tick the lesson's step for it";
        }

        await Hands.Pause(_pace.ActionMs);
        return null;
    }

    /// <summary>The fighters' lesson, whose offered steps the autopilot holds its presses to.</summary>
    private const string FightersLesson = "fix_fighters";

    /// <summary>The name of the fighter that was aboard from the start, as the roster has it.</summary>
    private string? Fighter() => Vessel()?.Bots.FirstOrDefault(bot => bot.Purpose == new PurposeId("combat"))?.Name;

    /// <summary>
    /// SCAN FOR SITES on Central Computing. The button is off while a scan is under way, so a press that was not taken leaves it as it was and the
    /// move says so, where the beat would wait for a find that is not coming.
    /// </summary>
    private List<PresenterMove> ScanForSites() =>
    [
        .. FitTheGraph(),
        ClickLabel("click the Central Computing card", "Central Computing"),
        Press("press SCAN FOR SITES", ScanWords.Scan),
        new("see the scan under way", async () =>
            await Hands.Until(() => Vessel()?.Computer?.Scan is not null, PresenterHands.UiWaitMs) ? null : "no scan began"),
    ];

    /// <summary>
    /// The wreck the lesson's scan was for, found. It ends while the lesson is talked through, or a little after, and then F8 runs the rest of it: a
    /// launch with no coordinates is one the launch screen does not offer.
    /// </summary>
    private async Task<string?> WaitForTheCoordinates()
    {
        bool Found() => Vessel()?.Location is { Standing: LocationStanding.Good };
        if (Found())
        {
            return null;
        }

        if (await FastForward().Act() is { } stopped)
        {
            return stopped;
        }

        return await WaitOnTheGame(Found, "no coordinates");
    }

    /// <summary>The place on <paramref name="beatId"/>'s checklist of the step whose words start with <paramref name="startsWith"/>, or -1.</summary>
    private static int ObjectiveOf(string beatId, string startsWith) =>
        PublisherDemo.Beats.First(beat => beat.Id == beatId).Objectives.ToList()
            .FindIndex(objective => objective.Text.StartsWith(startsWith, StringComparison.Ordinal));

    /// <summary>Whether step <paramref name="index"/> of <paramref name="beatId"/> has ticked on the checklist on screen. A step the beat has not (-1) never has.</summary>
    private bool Ticked(string beatId, int index) =>
        FindOverlay()?.Glance is { } glance && glance.BeatId == beatId && index >= 0 && glance.Ticked(index);

    /// <summary>
    /// The launch holoscreen that stands under <paramref name="name"/>. A launch's and the simulation's setup are one
    /// screen under two names, so a wait for either is never answered by the other.
    /// </summary>
    private LaunchHoloscreen? Holoscreen(string name) => GetTree().Root.FindChild(name, true, false) as LaunchHoloscreen;

    /// <summary>The screen is up and has finished rising: a press while it rises only finishes the rise. The autopilot's own eyes, not a wait on the game.</summary>
    private async Task<string?> WaitToSettle(Func<LaunchHoloscreen?> screen) =>
        await Hands.Until(() => screen() is { Revealing: false }, PresenterHands.UiWaitMs) ? null : NotOnScreen;

    private LaunchHoloscreen? SimulationSetupScreen() => Holoscreen("SimulationSetup");

    /// <summary>
    /// RUN SIMULATION, the setup closing on it, and the lesson's step for it ticking, which is how a simulation that
    /// tried the lesson shows: a setup that closed over copies on the old program would otherwise pass as the try.
    /// </summary>
    private async Task<string?> RunSimulation()
    {
        if (await Hands.Until(() => Hands.Button(SimulationWords.Run), PresenterHands.UiWaitMs) is not { } run)
        {
            return NotOnScreen;
        }

        var tried = ObjectiveOf(FightersLesson, "Try it");
        await Hands.Click(run);
        if (!await Hands.Until(() => SimulationSetupScreen() is not { } screen || screen.IsQueuedForDeletion(), PresenterHands.UiWaitMs))
        {
            return "the simulation's setup stayed open";
        }

        if (!await Hands.Until(() => Ticked(FightersLesson, tried), PresenterHands.UiWaitMs))
        {
            return "the simulation did not tick the lesson's step for it";
        }

        await Hands.Pause(_pace.ActionMs);
        return null;
    }

    /// <summary>
    /// Presses the first row of the kind <paramref name="kind"/> in the launch screen's open bay picker, whose rows read
    /// <c>HM-K8 · HAULER</c>. Looked for inside the picker and nowhere else, because the same words stand on the
    /// hangar's card and the inspector, and a click on one of those would choose nothing.
    /// </summary>
    private async Task<string?> PickInBayPicker(string kind)
    {
        // The engine's own walk, as PresenterHands' lookups use, and not a managed recursion, which
        // marshals a child array per node on every frame of the poll.
        Control? Row()
        {
            var picker = LaunchScreen()?.FindChildren("*", "Control", true, false).OfType<FittingPicker>().FirstOrDefault();
            return picker?.FindChildren("*", "Label", true, false).OfType<Label>()
                .FirstOrDefault(label => label.IsVisibleInTree() && label.Text.EndsWith($"· {kind}", StringComparison.OrdinalIgnoreCase));
        }

        if (await Hands.Until(Row, PresenterHands.UiWaitMs) is not { } row)
        {
            return $"no bay picker offering a bot of the kind '{kind}' on screen";
        }

        await ClickAndPause(row);
        return null;
    }

    /// <summary>
    /// The first mining trip's look at the console's other feed (demo teaches the miners spec, Decision 6): once the trip
    /// has been watched a while, the EVENTS card, the log for a moment, and the pad's card back to the trip. Back by hand
    /// because leaving a trip under way is a choice the monitor keeps: nothing would feature it again but its landing.
    /// </summary>
    private List<PresenterMove> VisitTheEvents() =>
    [
        new("watch the trip", () => Pause(WatchTripMs)),
        ClickWhen("click the EVENTS card", () => Card(events: true)),
        new("read the event log", ReadAndGoOn),
        ClickWhen("click the mission's card", () => Card(events: false)),
    ];

    /// <summary>How long the first trip is watched before the log is opened, and how long a reading is left up.</summary>
    private const int WatchTripMs = 6_000;

    private const int ReadMs = 4_000;

    private MissionCard? Card(bool events) =>
        Hands.All<Control>("PanelContainer").OfType<MissionCard>().FirstOrDefault(card => card.IsVisibleInTree() && card.Key.IsEvents == events);

    private Task<string?> ReadAndGoOn() => Pause(ReadMs);

    private async Task<string?> Pause(int ms)
    {
        await Hands.Pause(ms);
        return null;
    }

    /// <summary>Whether a visible row, block or entry has a label of exactly these words.</summary>
    private static bool Says(Control control, string words) =>
        control.IsVisibleInTree()
        && control.FindChildren("*", "Label", true, false).OfType<Label>().Any(label => string.Equals(label.Text, words, StringComparison.OrdinalIgnoreCase));

    /// <summary>The first visible row, block or entry of one kind that says <paramref name="words"/>. By its kind, since the same words can stand on another's.</summary>
    private T? PanelSaying<T>(string words) where T : Control =>
        Hands.All<Control>("PanelContainer").OfType<T>().FirstOrDefault(panel => Says(panel, words));

    /// <summary>A palette's block. Among the palette's entries alone, since <c>this</c> is also what the block says once it is in the rule.</summary>
    private PaletteEntry? InPalette(string words) => PanelSaying<PaletteEntry>(words);

    /// <summary>A block standing in the program, by the word on its cap.</summary>
    private BlockView? InProgram(string cap) => PanelSaying<BlockView>(cap);

    /// <summary>
    /// Types <paramref name="to"/> over the number <paramref name="from"/> of the first block with this cap. The number is found by what it says, since a block may have
    /// several, and what shows it was taken is the box saying the new one once Enter has given it: a box still being typed into says the old one.
    /// </summary>
    private async Task<string?> TypeOver(string cap, int from, int to)
    {
        var box = await Hands.Until(
            () => InProgram(cap)?.FindChildren("*", "SpinBox", true, false).OfType<NumberBox>().FirstOrDefault(number => number.IsVisibleInTree() && (int)number.Value == from),
            PresenterHands.UiWaitMs);
        if (box is null)
        {
            return NotOnScreen;
        }

        await Hands.Click(box.GetLineEdit());
        await Hands.TypeOver(to.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await Hands.Pause(_pace.ActionMs);
        return InProgram(cap)?.FindChildren("*", "SpinBox", true, false).OfType<NumberBox>().Any(number => (int)number.Value == to) == true ? null : "the number did not change";
    }

    /// <summary>
    /// Drags the palette's block of these words into the program's one empty list. An <c>if</c> fills the rule and opens a
    /// gap of its own, so what shows the drop landed is the gap that was there being gone, and not there being none.
    /// </summary>
    private async Task<string?> DragIntoTheGap(string words)
    {
        if (await Hands.Until(() => InPalette(words), PresenterHands.UiWaitMs) is not { } block)
        {
            return $"no \"{words}\" among the blocks";
        }

        if (await Hands.Until(() => Hands.Label("DROP A BLOCK HERE"), PresenterHands.UiWaitMs) is not { } place)
        {
            return "nothing empty to drop it into";
        }

        await Hands.Drag(block, place);
        await Hands.Pause(_pace.ActionMs);
        return IsInstanceValid(place) && place.IsVisibleInTree() ? "the block did not land" : null;
    }

    /// <summary>
    /// F8 until the beat moves on, as a presenter presses it again when a fast-forward stops short:
    /// it stops where a wait ends (the unload finishing) as well as where an objective ticks, and the
    /// wait for Mara's reply is one more press after that. Capped, so a reply that never comes is a
    /// named stop and not a loop.
    /// </summary>
    private async Task<string?> FastForwardOutOf()
    {
        // A pace that watches its waits sees Mara's reply come on her own clock, at ×5, like every other wait.
        if (_pace.WatchesWaits)
        {
            return await RunAtDemoSpeed();
        }

        var beat = FindOverlay()?.Glance?.BeatId;
        for (var press = 0; press < MaxFastForwardPresses; press++)
        {
            await KeyAndPause(Key.F8);
            if (FindOverlay()?.Glance is not { } glance || glance.BeatId != beat || glance.Briefing || glance.Plate)
            {
                return null;
            }
        }

        return $"still on {beat} after {MaxFastForwardPresses} presses";
    }

    private const int MaxFastForwardPresses = 6;

    /// <summary>
    /// Presses Space if the status bar reads PAUSED, as a presenter would on seeing the game stop
    /// under them. An order's completion resets the speed to ×1 and never pauses, so this answers
    /// a jump, which lands paused, or a pause the presenter left; an autopilot that only watched would
    /// wait out its whole timeout on a game that was waiting on it. Looked up at most
    /// once a second of frame time, because it walks the whole tree.
    /// </summary>
    private async Task ResumeIfPaused()
    {
        if (_clockMs - _lastPauseCheckMs < 1_000)
        {
            return;
        }

        _lastPauseCheckMs = _clockMs;
        await HoldDemoSpeed();
        if (Hands.Label("PAUSED") is not null)
        {
            // Said on the console, never absorbed: a clock that stopped under the presenter is a
            // stall the presenter would hit too, and a report that hid it would look cleaner than
            // the demo is.
            GD.Print($"rehearsal: resumed a paused clock in {_lastGlance?.BeatId ?? _actedBeat}");
            await Hands.Key(Key.Space);
        }
    }

    /// <summary>Opens the base graph and selects Launch Pad 1, the way a presenter does: the graph is given focus by a click on a card first, so that F fits it.</summary>
    private List<PresenterMove> SelectPad() =>
    [
        .. FitTheGraph(),
        ClickLabel("click the Launch Pad 1 card", "Launch Pad 1"),
    ];

    private List<PresenterMove> FitTheGraph() =>
    [
        Press("open the Base Graph", "Base Graph"),
        ClickLabel("click the Resource Storage card", "Resource Storage"),
        PressKey("fit the graph (F)", Key.F),
    ];

    /// <summary>
    /// The first choice in the bot card's row captioned <paramref name="caption"/> whose words start with <paramref name="startsWith"/>.
    /// In that row alone, because what a choice says, a frame's name or a bot's, can stand on a button elsewhere.
    /// </summary>
    private Button? Choice(string caption, string startsWith = "") =>
        Hands.All<Control>("HBoxContainer").OfType<ChoiceButtons>().Where(row => Says(row, caption))
            .SelectMany(row => row.FindChildren("*", "Button", true, false).OfType<Button>())
            .FirstOrDefault(button => !button.Disabled && button.IsVisibleInTree() && button.Text.StartsWith(startsWith, StringComparison.OrdinalIgnoreCase));

    /// <summary>A socket's box on the bot's drawing, by its kind, which a mark can follow on the same line.</summary>
    private FittingBox? SocketOnStage(string kind) =>
        Hands.All<Control>("PanelContainer").OfType<FittingBox>().FirstOrDefault(box =>
            box.IsVisibleInTree()
            && box.FindChildren("*", "Label", true, false).OfType<Label>().Any(label => label.Text.StartsWith(kind, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// A new bot as a presenter builds one: NEW BOT, then <paramref name="design"/>, ASSEMBLE and its confirming press, then
    /// the wait: F8, or at a pace that watches its waits, ×5 with the Base Graph open, because Robotics
    /// stands still while the bot is made and the graph shows the reactor and the factory at work.
    /// </summary>
    private List<PresenterMove> Assemble(params PresenterMove[] design) =>
    [
        Press("open Robotics", "Robotics"),
        Press("press NEW BOT", RoboticsScreen.NewBotName),
        .. design,
        .. OrderTheBot(),
    ];

    /// <summary>The draft on the card ordered and waited for, however it was drawn.</summary>
    private List<PresenterMove> OrderTheBot() =>
    [
        Press("press ASSEMBLE", "ASSEMBLE"),
        Press("press CONFIRM ASSEMBLE", "CONFIRM ASSEMBLE"),
        FastForward(),
        .. (_pace.WatchesWaits ? new[] { Press("open the Base Graph to watch the wait", "Base Graph") } : []),
    ];

    /// <summary>
    /// A launch the way a presenter makes one: the pad's LAUNCH in the inspector opens the launch
    /// holoscreen, and on it the mission type, the site and CONFIRM LAUNCH. The type and the site are
    /// the screen's own button texts. Nothing waits for the pad first: a launch crews the craft from
    /// the hangar, and the beat's first objective has already said the bot is there. The screen is
    /// let settle before its first press, as a presenter waits for the glass to rise, because a press
    /// while it reveals only finishes the reveal and would leave the type unchosen.
    /// </summary>
    private List<PresenterMove> Launch(string kind, string site, params PresenterMove[] beforeConfirm) =>
    [
        .. SelectPad(),
        Press("press LAUNCH", "LAUNCH"),
        new("see the launch screen settle", () => WaitToSettle(LaunchScreen)),
        Press($"choose {kind}", kind),
        Press($"choose {site}", site),
        .. beforeConfirm,
        new("press CONFIRM LAUNCH", ConfirmLaunch),
    ];

    /// <summary>
    /// The craft home, which is when the pad offers UNLOAD TO HOLD, and its cargo sent to the hold by hand, as the first
    /// Rift trip ends. The pad's program does the second's.
    /// </summary>
    private List<PresenterMove> LandAndUnload() =>
    [
        new("wait for the craft to land (UNLOAD TO HOLD)", () => WaitForPadButton("UNLOAD TO HOLD")),
        Press("press UNLOAD TO HOLD", "UNLOAD TO HOLD"),
    ];

    private LaunchHoloscreen? LaunchScreen() => Holoscreen("LaunchHoloscreen");

    /// <summary>
    /// CONFIRM LAUNCH, and the screen closing on it, which is how an accepted launch shows. A launch
    /// the kernel refused leaves the screen up with the refusal on it, and the move fails there and
    /// says so, rather than the beat then waiting out its whole timeout for a craft that never left.
    /// </summary>
    private async Task<string?> ConfirmLaunch()
    {
        if (await Hands.Until(() => Hands.Button("CONFIRM LAUNCH"), PresenterHands.UiWaitMs) is not { } confirm)
        {
            return NotOnScreen;
        }

        await Hands.Click(confirm);
        if (!await Hands.Until(() => LaunchScreen() is not { } screen || screen.IsQueuedForDeletion(), PresenterHands.UiWaitMs))
        {
            return LaunchScreen()?.Refusal is { } refusal
                ? $"the launch screen stayed open and refused the launch: {refusal}"
                : "the launch screen stayed open with no refusal on it";
        }

        await Hands.Pause(_pace.ActionMs);
        return null;
    }

    /// <summary>
    /// The crew's craft is home when the pad offers LAUNCH again. It must be seen to go first: straight after CONFIRM
    /// LAUNCH the old button can still be up for a frame, and a wait that took it for the landing would press F8 over
    /// the trip it is there to show.
    /// </summary>
    private async Task<string?> WaitForTheCraft() =>
        await Hands.Until(() => Hands.Button("LAUNCH") is null, PresenterHands.UiWaitMs)
            ? await WaitForPadButton("LAUNCH")
            : "the pad still offers LAUNCH after the craft was sent";

    private Task<string?> WaitForPadButton(string text) => WaitOnTheGame(() => Hands.Button(text) is not null, $"no {text}");

    /// <summary>Waits for a button to be on screen and enabled, then clicks it, then lets a presenter's beat pass.</summary>
    private PresenterMove Press(string step, string prefix) => ClickWhen(step, () => Hands.Button(prefix));

    private PresenterMove ClickLabel(string step, string text) => ClickWhen(step, () => Hands.Label(text));

    private PresenterMove ClickWhen(string step, Func<Control?> find) => new(step, async () =>
    {
        if (await Hands.Until(find, PresenterHands.UiWaitMs) is not { } control)
        {
            return NotOnScreen;
        }

        await ClickAndPause(control);
        return null;
    });

    private async Task ClickAndPause(Control control)
    {
        await Hands.Click(control);
        await Hands.Pause(_pace.ActionMs);
    }

    private async Task KeyAndPause(Key key)
    {
        await Hands.Key(key);
        await Hands.Pause(_pace.ActionMs);
    }

    /// <summary>
    /// Runs a wait on the game inside a move with <see cref="_presenterWaiting"/> set, and clears it
    /// however the wait ends. A move's waits on the game (the rift's wait for UNLOAD TO HOLD) once ran
    /// with the flag false, so a screen standing still there was invisible to the report, though that
    /// is the very stall a rehearsal exists to find. A wait for a control to appear before a click is
    /// not wrapped: that is the autopilot's own hands, not the game owing an answer.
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

    /// <summary>
    /// A move's wait on the game: asked again each frame until <paramref name="done"/>, or until the timeout, whose reason
    /// is <paramref name="missing"/> and how long that was.
    /// </summary>
    private Task<string?> WaitOnTheGame(Func<bool> done, string missing) => OnTheGame<string?>(async () =>
    {
        var startMs = _clockMs;
        while (!done())
        {
            if (_clockMs - startMs > WaitTimeoutMs)
            {
                return $"{missing} in {NothingFor}";
            }

            await ResumeIfPaused();
            await Hands.NextFrame();
        }

        return null;
    });

    private PresenterMove PressKey(string step, Key key) => new(step, async () =>
    {
        await KeyAndPause(key);
        return null;
    });

    /// <summary>
    /// F8, which runs a wait to its end and stops where the director ticks an objective, or at a pace that watches its waits,
    /// ×5 on the status bar: the wait is then seen through by the beat's wait for the game, and <see cref="HoldDemoSpeed"/>
    /// keeps the clock at ×5 while it runs.
    /// </summary>
    private PresenterMove FastForward() =>
        _pace.WatchesWaits ? new("run the wait at ×5", RunAtDemoSpeed) : PressKey("fast-forward (F8)", Key.F8) with { Skips = true };

    /// <summary>Presses ×5 on the status bar unless it is already the speed, which disables its button.</summary>
    private async Task<string?> RunAtDemoSpeed()
    {
        if (Hands.Button(DemoSpeedButton) is { } button)
        {
            await ClickAndPause(button);
        }

        return null;
    }

    private static readonly string DemoSpeedButton = $"×{MissionPace.DemoSpeed}";

    /// <summary>
    /// At a pace that watches its waits, presses ×5 whenever the autopilot is waiting on the game and the clock runs
    /// at anything else. The driver drops to ×1 when an order finishes (<c>SimulationDriver.CheckOrderCompleted</c>),
    /// and the evidence bot's wait is several orders long, so one press at its start would leave most of it at ×1.
    /// Never while the autopilot reads or acts, which a presenter does at whatever speed the clock has.
    /// </summary>
    private async Task HoldDemoSpeed()
    {
        if (!_pace.WatchesWaits || !_presenterWaiting || Hands.Button(DemoSpeedButton) is not { } button)
        {
            return;
        }

        GD.Print($"rehearsal: ran the wait in {_lastGlance?.BeatId ?? _actedBeat} at {DemoSpeedButton}");
        await Hands.Click(button);
    }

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
        if (!await PressCampaign() || !await WaitForOverlay())
        {
            return;
        }

        // After the shell is up and not before: the settings' own window size is applied while the
        // start screen and the shell load, and a size set earlier is overwritten by it.
        HonourResolution();

        while (true)
        {
            if (_clockMs > RunCapMs)
            {
                _log.Stop("finish the demo", "over 20 minutes");
                return;
            }

            var glance = FindOverlay()?.Glance;
            if (glance is null && _lastGlance is null)
            {
                await Hands.NextFrame();
                continue;
            }

            if (glance is null)
            {
                // The overlay that was there is gone. It frees itself when the last beat is done,
                // and spinning on for the run's cap in front of nothing would report a demo that
                // finished as one that never ended. But it is the end only if the last beat was on
                // screen: an overlay freed in the middle of the demo (a jump that failed, a scene
                // change, a fault) read as finished reported CLEAN and exit 0 over a demo nobody
                // saw through.
                if (_lastGlance!.BeatId == PublisherDemo.DemoEnds)
                {
                    _log.Observe(_clockMs, _lastGlance with { Finished = true }, false);
                }
                else
                {
                    _log.Stop("finish the demo", $"the demo overlay closed in {_lastGlance.BeatId}");
                }

                return;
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
                await Hands.NextFrame();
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
        var readMs = glance.Plate ? _pace.ReadPlateMs : _pace.ReadBriefingMs;

        await Say(PresenterLines.At(glance.BeatId, null));
        await Hands.Pause(readMs);
        await UntilSaid();
        await Hands.Key(Key.Enter);
        return await WaitForChange(glance);
    }

    /// <summary>Says a line, once the one before it has been said; nothing for no line, and at a pace that does not speak.</summary>
    private async Task Say(PresenterLine? line)
    {
        if (line is null || !_pace.Speaks)
        {
            return;
        }

        await UntilSaid();
        _subtitles.Say(line, _drawnBeforeMs + _clockMs);
    }

    /// <summary>Waits for the line being said to end. The presenter's own time, as a pause to read is, and never a wait on the game.</summary>
    private async Task UntilSaid()
    {
        while (_drawnBeforeMs + _clockMs < _subtitles.BusyUntilMs)
        {
            await Hands.NextFrame();
        }
    }

    /// <summary>Runs a beat's moves once, then waits for the game to move on.</summary>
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

            // A line whose move was renamed would be left out of the video and missed by nobody, since the rest of the run is sound.
            if (_pace.Speaks && PresenterLines.All.FirstOrDefault(line =>
                    line.BeatId == glance.BeatId && line.Step is { } step && !moves.Any(move => move.Step.StartsWith(step, StringComparison.Ordinal))) is { } unsaid)
            {
                _log.Stop($"say \"{unsaid.Words}\"", $"no move of {glance.BeatId} begins with \"{unsaid.Step}\"");
                return false;
            }

            foreach (var move in moves)
            {
                if (move.Skips)
                {
                    await UntilSaid();
                }

                await Say(PresenterLines.At(glance.BeatId, move.Step));
                if (await move.Act() is { } reason)
                {
                    _log.Stop(move.Step, reason);
                    return false;
                }
            }
        }

        return await WaitForChange(glance);
    }

    /// <summary>
    /// Waits, as a presenter waits for the game to answer, until the beat changes or glass comes up
    /// or the demo ends, in frame time. <see cref="_presenterWaiting"/> is true here and inside a
    /// move's own waits on the game (<see cref="OnTheGame{T}"/>), and nowhere else: the log counts
    /// a screen that does not move as a still run only while a move has been made and the game owes
    /// an answer, never during the autopilot's own reading or its hands finding a control.
    /// </summary>
    private async Task<bool> WaitForChange(DemoGlance from)
    {
        // One frame first: input parsed this frame is flushed at the next, so the unchanged glance
        // is not mistaken for the game having ignored the press.
        await Hands.NextFrame();

        return await OnTheGame(async () =>
        {
            var startMs = _clockMs;
            while (true)
            {
                var now = FindOverlay()?.Glance;
                if (now is null || now.Finished || now.BeatId != from.BeatId
                    || now.Briefing != from.Briefing || now.Plate != from.Plate
                    || (now.Revealing && !from.Revealing))
                {
                    return true;
                }

                if (_clockMs > RunCapMs)
                {
                    _log.Stop("finish the demo", "over 20 minutes");
                    return false;
                }

                if (_clockMs - startMs > WaitTimeoutMs)
                {
                    _log.Stop($"wait for {from.BeatId} to move on", $"nothing changed in {NothingFor}");
                    return false;
                }

                await ResumeIfPaused();
                await Hands.NextFrame();
            }
        });
    }

    /// <summary>
    /// Presses the start screen's Campaign button with a real click, as the presenter does, through
    /// the same hands as every other move, once the menu's glass has risen. The rehearsal switch
    /// makes the process a presentation, so the Campaign it opens has the presenter's keys this
    /// autopilot presses.
    /// </summary>
    private async Task<bool> PressCampaign()
    {
        await Hands.NextFrame();

        // Once the menu's glass has settled, which is when its commands take clicks: a press on the
        // rising glass only finishes the reveal, as a presenter's would, and would leave this waiting
        // for an overlay nothing opened.
        if (await Hands.Until(
                () => Hands.Button("Campaign") is { MouseFilter: Control.MouseFilterEnum.Stop } settled ? settled : null,
                PresenterHands.UiWaitMs) is not { } button)
        {
            _log.Stop("press Campaign", NotOnScreen);
            return false;
        }

        await Hands.Click(button);
        return true;
    }

    /// <summary>
    /// Waits for the demo's overlay to exist, in frame time. A press of Campaign that never produces one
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
                _log.Stop("open the demo", $"no demo overlay in {NothingFor}");
                return false;
            }

            await Hands.NextFrame();
        }

        return true;
    }

    /// <summary>
    /// Judges the log, writes <c>report.md</c>, prints the same Markdown and quits with the report's
    /// exit status (0 clean, 1 findings, 2 could not finish). A report that could not be written is
    /// an error on the console and does not change the status, because the printed copy is whole.
    /// </summary>
    private void End()
    {
        try
        {
            // The demo's last glance is taken in here and not left to _Process: a continuation runs
            // before this frame's _Process, so a run that ends on seeing the demo finished would
            // otherwise report INCOMPLETE and cut the last beat a frame short.
            if (FindOverlay()?.Glance is { Finished: true } finished)
            {
                _log.Observe(_clockMs, finished, false);
            }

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
                if (_pace.Speaks)
                {
                    File.WriteAllText(Path.Combine(dir, "subtitles.srt"), _subtitles.ToSrt(), new UTF8Encoding(false));
                }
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
            GD.PushError($"Rehearsal could not report: {exception}");
            GetTree().Quit(2);
        }
    }
}
