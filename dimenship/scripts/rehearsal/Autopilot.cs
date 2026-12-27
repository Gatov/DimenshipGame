using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.Ui;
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
    private long _clockMs;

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
        _ = Run();
    }

    /// <summary>
    /// Adds a frame's delta to the clock, then gives the log what is on screen. The log is fed once
    /// an overlay exists and not before: the start screen and the shell's loading frames are not the
    /// demo, and a first interval running from the process start would bill the load to the intro.
    /// </summary>
    public override void _Process(double delta)
    {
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

            case "extraction_bot":
                return Assemble(
                    ClickWhen("press HAULER", () => Choice(CardWords.Frame, "HAULER")),
                    new("press AUTO FIT and choose Mining rocks", () => AutoFit("Mining rocks")));

            case "evidence_bot":
                // The camera before ASSEMBLE, which would make the bot without it. A click on its row only highlights it.
                return Assemble(
                    ClickWhen("press SURVEYOR", () => Choice(CardWords.Frame, "SURVEYOR")),
                    ClickWhen("press the TOOL box", () => SocketOnStage("TOOL")),
                    ClickWhen("click the High-Res Evidence Camera", () => Hands.All<Control>("PanelContainer").OfType<PickerRow>().FirstOrDefault(row => Says(row, "High-Res Evidence Camera"))),
                    Press("press FIT HIGH-RES EVIDENCE CAMERA", "FIT HIGH-RES"));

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
                    Press("press APPLY", "APPLY"),
                ];

            case "watch":
                return Launch("INVESTIGATION", "NATIVE STRATA · A DAY BEHIND");

            // While Mara checks: a crew of two at the Rift, on the program the bots came with. The beat ends as the
            // craft lands, so the wait for it is the loop's own.
            case "prepare":
                return
                [
                    // The miner is the first bot the demo made, so its name is the first beside COPY OF.
                    .. Assemble(ClickWhen("press the first miner's name beside COPY OF", () => Choice(CardWords.CopyOf))),
                    new("wait for the second bot to be whole", () => WaitForObjective("prepare", "A second extraction bot")),
                    .. Launch("MINING", "SHALLOW RIFT",
                        ClickLabel("click bay 2's ADD A BOT", "ADD A BOT"),
                        new("pick the second Hauler for bay 2", () => PickInBayPicker("Hauler"))),
                ];

            // The miners' lesson as its hints tell it: why, try, fly. The crew's trip is played again from its line of the
            // log and a bot asked why, at a mark and at the moment before it. Then the lesson, and a simulation of it over
            // the same rocks: its setup's two times and its replay are each left up to be read. Then the same crew on it:
            // the launch screen opens with the crew last sent, so nothing is picked. Its typical trip and the report's two
            // times are what the lesson bought, so each is left up too. Then the wait for Mara's reply, fast-forwarded.
            case "tune_miners":
                return
                [
                    new("click the EVENTS card", ShowTheEvents),
                    new("press REPLAY on the crew's trip in the log", PressReplay),
                    new("press the first mark on the first bot's lane", PressTheFirstMark),
                    new("press the lane before the mark", PressBeforeTheMark),
                    new("read why the bot flew there", ReadAndGoOn),
                    Press("open Programs", "Programs"),
                    ClickWhen("click Mining rocks under BOTS", () => Hands.All<Control>("PanelContainer").OfType<ListRow>().FirstOrDefault(row => Says(row, "Mining rocks"))),
                    new("drag WHERE above SORT BY", DragWhereAboveSortBy),
                    new("set WHERE to load", () => PickInBlock("WHERE", "load")),
                    new("type 1600 kg", () => TypeInBlock("WHERE", "1600")),
                    Press("press APPLY", "APPLY"),
                    Press("press SIMULATE", SimulationWords.Simulate),
                    new("see the simulation's setup settle", WaitForSimulationSetup),
                    new("read the setup's two times", ReadAndGoOn),
                    new("press RUN SIMULATION", RunSimulation),
                    new("watch the simulation", ReadAndGoOn),
                    .. Launch("MINING", "SHALLOW RIFT", new PresenterMove("read the typical trip", ReadAndGoOn)),
                    new("wait for the craft to land (the pad unloads it)", WaitForTheCraft),
                    new("read the report's two times", ReadAndGoOn),
                    new("fast-forward (F8) to Mara's reply", FastForwardOutOf),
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

        if (await Hands.Until(() => Card(events: true), PresenterHands.UiWaitMs) is not { } card)
        {
            return NotOnScreen;
        }

        await ClickAndPause(card);
        return null;
    }

    /// <summary>The replay's lanes as they stand on screen, or null while no replay shows any.</summary>
    private ReplayLanesView? LanesOnScreen() =>
        Hands.All<ReplayLanesView>("Control").FirstOrDefault(view => view.IsVisibleInTree() && view.Lanes is not null);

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
    /// A press on the first mark of the first bot's lane, and the lesson's first step ticking on it, which is how the
    /// press shows as one that asked a bot why: a press that missed the lanes would move nothing and tick nothing.
    /// </summary>
    private async Task<string?> PressTheFirstMark()
    {
        if (LanesOnScreen() is not { } view || view.PlaceOfMark(0, 0) is not { } mark)
        {
            return "the first bot's lane has no mark";
        }

        await Hands.ClickAt(view, mark);
        if (!await Hands.Until(() => Ticked("See why"), PresenterHands.UiWaitMs))
        {
            return "the press did not tick the lesson's first step";
        }

        await Hands.Pause(_pace.ActionMs);
        return null;
    }

    /// <summary>Whether the step of the miners' lesson whose words start with <paramref name="startsWith"/> has ticked on the checklist.</summary>
    private bool Ticked(string startsWith) =>
        FindOverlay()?.Glance is { BeatId: "tune_miners" } glance
        && glance.Ticked(PublisherDemo.Beats.First(beat => beat.Id == "tune_miners").Objectives.ToList()
            .FindIndex(objective => objective.Text.StartsWith(startsWith, StringComparison.Ordinal)));

    /// <summary>
    /// A press on the first bot's lane just left of its first mark: what the bot was doing when it chose. The tick is the
    /// nearest before the mark whose place the lanes take for the lane and for no mark (<see cref="ReplayLaneLayout.MarkAt"/>,
    /// the press's own rule), found from the lanes as they stand: a fixed number of ticks is a few pixels in a narrow
    /// window, and a press that near is a second press on the mark, played and reported as the lane's.
    /// </summary>
    private async Task<string?> PressBeforeTheMark()
    {
        if (LanesOnScreen() is not { } view || view.Lanes is not { } lanes || lanes.Bots[0].Marks.Count == 0)
        {
            return "the first bot's lane has no mark";
        }

        var marks = Enumerable.Range(0, lanes.Bots[0].Marks.Count).Select(mark => view.PlaceOfMark(0, mark)!.Value.X).ToList();
        for (var tick = lanes.Bots[0].Marks[0].At - 1; tick >= lanes.WorkStart; tick--)
        {
            if (view.PlaceOf(0, tick) is { } place && ReplayLaneLayout.MarkAt(marks, place.X) < 0)
            {
                await Hands.ClickAt(view, place);
                await Hands.Pause(_pace.ActionMs);
                return null;
            }
        }

        return "no place on the lane left of its first mark is clear of a mark";
    }

    /// <summary>
    /// The simulation's setup, which is the launch holoscreen under a name of its own, so a wait for it is never
    /// answered by a launch's screen nor a launch's by it.
    /// </summary>
    private LaunchHoloscreen? SimulationSetupScreen() =>
        GetTree().Root.FindChild("SimulationSetup", true, false) as LaunchHoloscreen;

    /// <summary>The setup is up and has finished rising: a press while it rises only finishes the rise.</summary>
    private async Task<string?> WaitForSimulationSetup() =>
        await Hands.Until(() => SimulationSetupScreen() is { Revealing: false }, PresenterHands.UiWaitMs)
            ? null
            : NotOnScreen;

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

        await Hands.Click(run);
        if (!await Hands.Until(() => SimulationSetupScreen() is not { } screen || screen.IsQueuedForDeletion(), PresenterHands.UiWaitMs))
        {
            return "the simulation's setup stayed open";
        }

        if (!await Hands.Until(() => Ticked("Try it"), PresenterHands.UiWaitMs))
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

    /// <summary>A palette's block. Among the palette's entries alone, since <c>this</c> is also what the block says once it is in the rule.</summary>
    private PaletteEntry? InPalette(string words) =>
        Hands.All<Control>("PanelContainer").OfType<PaletteEntry>().FirstOrDefault(entry => Says(entry, words));

    /// <summary>A block standing in the program, by the word on its cap.</summary>
    private BlockView? InProgram(string cap) =>
        Hands.All<Control>("PanelContainer").OfType<BlockView>().FirstOrDefault(block => Says(block, cap));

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

    /// <summary>The miners' lesson's drag: WHERE let go on the upper half of the target's SORT BY, which puts it above.</summary>
    private async Task<string?> DragWhereAboveSortBy()
    {
        if (await Hands.Until(() => InPalette("WHERE"), PresenterHands.UiWaitMs) is not { } block)
        {
            return "no WHERE among the blocks";
        }

        if (await Hands.Until(() => InProgram("SORT BY"), PresenterHands.UiWaitMs) is not { } sort)
        {
            return "no SORT BY in the program";
        }

        await Hands.Drag(block, sort, down: 0.25f);
        await Hands.Pause(_pace.ActionMs);
        return InProgram("WHERE") is null ? "the WHERE did not land" : null;
    }

    /// <summary>
    /// Clicks <paramref name="opener"/>, then picks <paramref name="option"/> in the menu it opens: the arrows go to the option and
    /// Enter takes it, which is the one way to an item of a menu that is a window of its own. The option is looked for once the
    /// menu is open, because some are filled as they open.
    /// </summary>
    private async Task<string?> PickInMenu(Control opener, PopupMenu menu, string whose, string option)
    {
        await Hands.Click(opener);
        if (!await Hands.Until(() => menu.Visible, PresenterHands.UiWaitMs))
        {
            return $"{whose} did not open";
        }

        var wanted = Enumerable.Range(0, menu.ItemCount).FirstOrDefault(i => menu.GetItemText(i) == option, -1);
        if (wanted < 0)
        {
            return $"{whose} has no \"{option}\"";
        }

        await Hands.Pause(_pace.ActionMs);
        for (var press = 0; press <= menu.ItemCount && menu.GetFocusedItem() != wanted; press++)
        {
            await Hands.Key(Key.Down);
        }

        await KeyAndPause(Key.Enter);
        return null;
    }

    /// <summary>Picks <paramref name="option"/> in the first list of a block.</summary>
    private async Task<string?> PickInBlock(string cap, string option)
    {
        if (await Hands.Until(() => InProgram(cap)?.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().FirstOrDefault(), PresenterHands.UiWaitMs) is not { } list)
        {
            return $"no list on the {cap} block";
        }

        if (await PickInMenu(list, list.GetPopup(), $"the {cap} block's list", option) is { } stopped)
        {
            return stopped;
        }

        return InProgram(cap)?.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().FirstOrDefault() is { } now
            && now.GetItemText(now.Selected) == option ? null : $"the {cap} block does not say \"{option}\"";
    }

    /// <summary>Types a number over the one in a block, and Enter, which is what gives it.</summary>
    private async Task<string?> TypeInBlock(string cap, string number)
    {
        if (await Hands.Until(() => InProgram(cap)?.FindChildren("*", "SpinBox", true, false).OfType<SpinBox>().FirstOrDefault(), PresenterHands.UiWaitMs) is not { } box)
        {
            return $"no number on the {cap} block";
        }

        await Hands.Click(box.GetLineEdit());
        await Hands.TypeOver(number);
        await KeyAndPause(Key.Enter);
        return InProgram(cap)?.FindChildren("*", "SpinBox", true, false).OfType<SpinBox>().FirstOrDefault() is { } now
            && now.Value.ToString("0", CultureInfo.InvariantCulture) == number ? null : $"the {cap} block does not say {number}";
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

    private const int MaxFastForwardPresses = 5;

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
        Press("open the Base Graph", "Base Graph"),
        ClickLabel("click the Resource Storage card", "Resource Storage"),
        PressKey("fit the graph (F)", Key.F),
        ClickLabel("click the Launch Pad 1 card", "Launch Pad 1"),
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

    /// <summary>AUTO FIT for a purpose, and the tool box filled by it, which is how a purpose taken shows.</summary>
    private async Task<string?> AutoFit(string purpose)
    {
        if (await Hands.Until(() => Hands.Button(CardWords.AutoFit) as MenuButton, PresenterHands.UiWaitMs) is not { } button)
        {
            return NotOnScreen;
        }

        if (await PickInMenu(button, button.GetPopup(), CardWords.AutoFit, purpose) is { } stopped)
        {
            return stopped;
        }

        return SocketOnStage("TOOL") is { } tool && !Says(tool, "EMPTY") ? null : $"{CardWords.AutoFit} left the tool socket empty";
    }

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
        Press("press ASSEMBLE", "ASSEMBLE"),
        Press("press CONFIRM ASSEMBLE", "CONFIRM ASSEMBLE"),
        FastForward(),
        .. (_pace.WatchesWaits ? new[] { Press("open the Base Graph to watch the wait", "Base Graph") } : []),
    ];

    /// <summary>
    /// Waits on the game until the objective of <paramref name="beatId"/> whose words start with
    /// <paramref name="startsWith"/> has ticked, read off the glance's checklist. A wait the hands cannot see on screen,
    /// and the only one the autopilot reads off the checklist, because the second bot's work and the launch's
    /// press share one beat.
    /// </summary>
    private Task<string?> WaitForObjective(string beatId, string startsWith) => OnTheGame<string?>(async () =>
    {
        var index = PublisherDemo.Beats.First(b => b.Id == beatId).Objectives.ToList()
            .FindIndex(o => o.Text.StartsWith(startsWith, StringComparison.Ordinal));
        if (index < 0)
        {
            return $"no objective \"{startsWith}\" in {beatId}";
        }

        var startMs = _clockMs;
        while (FindOverlay()?.Glance is not { } glance || glance.BeatId != beatId || !glance.Ticked(index))
        {
            if (FindOverlay()?.Glance is { } moved && moved.BeatId != beatId)
            {
                return null;
            }

            if (_clockMs - startMs > WaitTimeoutMs)
            {
                return $"\"{startsWith}\" did not tick in {NothingFor}";
            }

            await ResumeIfPaused();
            await Hands.NextFrame();
        }

        return null;
    });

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
        new("see the launch screen settle", WaitForLaunchScreen),
        Press($"choose {kind}", kind),
        Press($"choose {site}", site),
        .. beforeConfirm,
        new("press CONFIRM LAUNCH", ConfirmLaunch),
    ];

    /// <summary>The craft home and its cargo sent to the hold by hand, as the first Rift trip ends. The pad's program does the second's.</summary>
    private List<PresenterMove> LandAndUnload() =>
    [
        new("wait for the craft to land (UNLOAD TO HOLD)", WaitForLanding),
        Press("press UNLOAD TO HOLD", "UNLOAD TO HOLD"),
    ];

    private LaunchHoloscreen? LaunchScreen() =>
        GetTree().Root.FindChild("LaunchHoloscreen", true, false) as LaunchHoloscreen;

    /// <summary>The launch holoscreen is up and has finished rising; the autopilot's own eyes, not a wait on the game.</summary>
    private async Task<string?> WaitForLaunchScreen() =>
        await Hands.Until(() => LaunchScreen() is { Revealing: false }, PresenterHands.UiWaitMs)
            ? null
            : NotOnScreen;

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

    /// <summary>The rift's craft is home when the pad offers UNLOAD TO HOLD; a wait on the game, so a still screen in it is seen.</summary>
    private Task<string?> WaitForLanding() => WaitForPadButton("UNLOAD TO HOLD");

    /// <summary>
    /// The crew's craft is home when the pad offers LAUNCH again. It must be seen to go first: straight after CONFIRM
    /// LAUNCH the old button can still be up for a frame, and a wait that took it for the landing would press F8 over
    /// the trip it is there to show.
    /// </summary>
    private async Task<string?> WaitForTheCraft() =>
        await Hands.Until(() => Hands.Button("LAUNCH") is null, PresenterHands.UiWaitMs)
            ? await WaitForPadButton("LAUNCH")
            : "the pad still offers LAUNCH after the craft was sent";

    private Task<string?> WaitForPadButton(string text) => OnTheGame(async () =>
    {
        var startMs = _clockMs;
        while (Hands.Button(text) is null)
        {
            if (_clockMs - startMs > WaitTimeoutMs)
            {
                return $"no {text} in {NothingFor}";
            }

            await ResumeIfPaused();
            await Hands.NextFrame();
        }

        return (string?)null;
    });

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

    private PresenterMove PressKey(string step, Key key) => new(step, async () =>
    {
        await KeyAndPause(key);
        return null;
    });

    /// <summary>F8, the presenter's fast-forward, which runs a wait to its end and stops where the director ticks an objective.</summary>
    /// <summary>
    /// F8, or at a pace that watches its waits, ×5 on the status bar: the wait is then seen through by the beat's
    /// wait for the game, and <see cref="HoldDemoSpeed"/> keeps the clock at ×5 while it runs.
    /// </summary>
    private PresenterMove FastForward() =>
        _pace.WatchesWaits ? new("run the wait at ×5", RunAtDemoSpeed) : PressKey("fast-forward (F8)", Key.F8);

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

        await Hands.Pause(readMs);
        await Hands.Key(Key.Enter);
        return await WaitForChange(glance, $"wait for {glance.BeatId} to move on");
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
                    _log.Stop(step, $"nothing changed in {NothingFor}");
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
            _log.Stop("press Campaign", "not on screen");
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
