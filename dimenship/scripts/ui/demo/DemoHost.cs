using System;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using Dimenship.ShellModel.Robotics;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The demo in a shell the start screen's Campaign opened: its director, the overlay that shows it, the presenter's keys,
/// and the console it raises for a trip. A shell that has one is a demo shell, for as long as it lives; the overlay goes
/// after the last beat and the director stays, because Previous has to find the beat it finished on.
/// <para>
/// It is the one demo type <see cref="ShellRoot"/> names. A beat that needs something new of the shell asks for it here,
/// through a port, and the shell learns nothing of beats.
/// </para>
/// </summary>
public sealed class DemoHost
{
    /// <summary>
    /// How much of the window's height the console stands at while the demo shows a trip or a replay over the base graph, in permille
    /// (<c>docs/superpowers/specs/2027-01-01-rehearsal-polish-design.md</c>, Decision 1): the trip is then what the audience came to see, and the
    /// graph, which fits itself again to what is left, hardly changes meanwhile. At 400 the picture was a quarter of the screen and a
    /// replay's a twelfth, its fighters 15 pixels across.
    /// </summary>
    public const int StageConsolePermille = 560;

    /// <summary>
    /// The same beside any other view (mission monitor spec, Decision 9): the demo has the presenter build a bot on Robotics while the miner is
    /// away, and that screen scrolls its drawing out of sight in less room than this leaves it.
    /// </summary>
    public const int RaisedConsolePermille = 400;

    private readonly Control _shell;
    private readonly ShellContext _context;
    private readonly SimulationDriver _driver;
    private readonly Zone _centre;
    private readonly Zone _console;
    private readonly VSplitContainer _consoleSplit;
    private readonly Control _trackerSlot;
    private readonly Action _closeLaunch;
    private readonly Action _worldReplaced;

    private DemoDirector _director = PublisherDemo.CreateDirector();
    private DemoOverlay? _overlay;
    private PresenterKit? _presenter;

    /// <summary>
    /// The console split's offset before the demo raised it, which <see cref="RaiseConsole"/> puts
    /// back; null while the console is not raised. Held here and not in the layout, so a
    /// raise is never what the layout records, even in a shell that saves one.
    /// </summary>
    private int? _offsetBeforeRaise;

    /// <summary>
    /// Whether the presenter dragged the console split while it was raised. Lowering then keeps the
    /// drag instead of putting back the offset from before the raise, because a height the presenter
    /// chose by hand during a trip is theirs, and undoing it as the craft lands would be the demo
    /// overriding the presenter.
    /// </summary>
    private bool _draggedWhileRaised;

    /// <summary>The split's height when the raise was last measured, so only a change of height measures again.</summary>
    private float _raisedSplitHeight;

    /// <summary>The height the raise was last measured for, in permille, so a change of the centre view measures again.</summary>
    private int _raisedTo;

    private int WantedPermille => _centre.CurrentId == ShellRoot.OverviewId ? StageConsolePermille : RaisedConsolePermille;

    /// <param name="shell">What the overlay is a child of.</param>
    /// <param name="trackerSlot">The slot at the foot of the side column that the objective tracker stands in.</param>
    /// <param name="closeLaunch">Closes the launch holoscreen if it is up.</param>
    /// <param name="worldReplaced">Tells the shell the driver holds another world, for a jump.</param>
    public DemoHost(
        Control shell,
        ShellContext context,
        SimulationDriver driver,
        Zone centre,
        Zone console,
        VSplitContainer consoleSplit,
        Control trackerSlot,
        Action closeLaunch,
        Action worldReplaced)
    {
        _shell = shell;
        _context = context;
        _driver = driver;
        _centre = centre;
        _console = console;
        _consoleSplit = consoleSplit;
        _trackerSlot = trackerSlot;
        _closeLaunch = closeLaunch;
        _worldReplaced = worldReplaced;

        consoleSplit.Dragged += _ => _draggedWhileRaised = _offsetBeforeRaise is not null;
        consoleSplit.Resized += OnConsoleSplitResized;
    }

    /// <summary><see cref="DemoSession.TakeRequest"/>: whether the shell now opening is a Campaign, asked once.</summary>
    public static bool TakeRequest() => DemoSession.TakeRequest();

    /// <summary><see cref="DemoSession.Presenting"/>: whether this process was started to present.</summary>
    public static bool Presenting => DemoSession.Presenting;

    /// <summary>
    /// Sets the vessel running and puts the first beat up. Apart from the constructor, so the shell already holds its host
    /// when the overlay enters the tree and what asks whether this is a demo shell is answered.
    /// </summary>
    public void Start()
    {
        // A Campaign opens running at ×1, where Sandbox opens paused: a clock the presenter must
        // start is a key pressed in front of the audience. A finished order resets the speed to ×1
        // in both, and stops neither (SimulationDriver.CheckOrderCompleted).
        _driver.SetSpeed(1);

        AddOverlay();

        // The kit is a presenter's (start-screen spec, Decision 2): a player's Campaign has no
        // F5 to F8, so the beats cannot be jumped and nothing is fast-forwarded past the story.
        if (DemoSession.Presenting)
        {
            _presenter = new PresenterKit(
                _driver,
                () => _director,
                () => _overlay is { HoldsInput: true },
                Facts,
                Restart);
        }
    }

    public void Deliver(WorldSnapshot snapshot) => _overlay?.Deliver(snapshot);

    /// <summary>A presenter's key. Only a presenter's Campaign has a kit, so the keys do nothing in a player's.</summary>
    public void Handle(PresenterCommand command) => _presenter?.Handle(command);

    /// <summary>
    /// Whether the director would tick an objective on <paramref name="snapshot"/>, for the status bar's SKIP, which
    /// every player of a Campaign has: it stops there as the presenter's F8 does, or a press would carry the clock past
    /// the step a beat was waiting on and the briefing would rise an hour late. It asks the director and changes nothing.
    /// </summary>
    public bool WouldTick(WorldSnapshot snapshot) => _director.WouldTick(snapshot, Facts());

    /// <summary>
    /// Whether the story's reply is on its way (<see cref="DemoDirector.ReplyPending"/>): a wait with nothing aboard
    /// moving, which SKIP runs to as F8 does, and which lights it with nothing else under way.
    /// </summary>
    public bool StoryPending => _director.ReplyPending;

    private void AddOverlay()
    {
        _overlay = new DemoOverlay(_context.Actions, _director, _centre, _consoleSplit, _trackerSlot, Ports());

        // The overlay frees itself after the last beat. Dropping the reference as it leaves the
        // tree is what keeps <see cref="Deliver"/> from delivering a snapshot to a freed node. A restart takes
        // the old one out of the tree before it adds the new, so what is dropped is never the new one.
        _overlay.TreeExiting += () => _overlay = null;
        _shell.AddChild(_overlay);
    }

    /// <summary>
    /// Puts a checked checkpoint in play (the presenter kit's jump). The director is restored first,
    /// so a memory it refuses leaves the world untouched. Then, in this order: the world is replaced, the shell lets go of
    /// the old one, the old overlay is freed and a new one is built over the restored director. The new overlay is handed
    /// the snapshot directly, because the shell delivers only on a change and has already seen this one.
    /// </summary>
    private void Restart(WorldState state, DirectorMemory memory)
    {
        // A launch screen was planning a trip in the world the jump is leaving, from a hangar that
        // world had: it closes first, so it never launches into the restored one.
        _closeLaunch();

        var director = PublisherDemo.CreateDirector();
        try
        {
            director.Restore(memory);
        }
        catch (System.ArgumentException e)
        {
            GD.PushError($"Presenter kit: the checkpoint's director memory was refused, and nothing was changed: {e.Message}");
            return;
        }

        _driver.Load(state);
        _worldReplaced();

        if (_overlay is { } old)
        {
            _shell.RemoveChild(old);
            old.QueueFree();
        }

        _director = director;
        AddOverlay();
        Deliver(_driver.Snapshot);
    }

    /// <summary>
    /// The demo's reads of and writes to the shell, built once per overlay and closed over this
    /// shell.
    /// </summary>
    private DemoPorts Ports() => new(
        RunTrip: () => _driver.SetSpeed(MissionPace.DemoSpeed),
        TripFeatured: () => _console.Visible && _console.Current is MissionMonitorPanel { FeaturedTrip: true },
        RaiseConsole: RaiseConsole,
        ReplayShown: () => _console.Visible && _console.Current is MissionMonitorPanel { ReplayShown: true },
        FeatureTrip: pad => (_console.Current as MissionMonitorPanel)?.Feature(pad),
        MakeWay: _closeLaunch,
        RecordStoryFlag: flag =>
        {
            if (_context.Actions.Execute(new RecordStoryFlag(flag)) is CommandRefused refused)
            {
                GD.PushWarning($"The story flag '{flag}' was not recorded: {refused.Reason}");
            }
        },
        ProgramsShown: () => _centre.CurrentId == ShellRoot.DoctrineId,
        Facts: Facts,
        OpenScreen: OpenScreen);

    private void OpenScreen(StepScreen screen)
    {
        switch (screen)
        {
            case { Kind: StepScreenKind.LaunchPad }:
                _context.Actions.GoToLaunchPadRequested();
                break;
            case { Kind: StepScreenKind.Robotics }:
                _context.Actions.FocusRequested(ShellRoot.RoboticsId);
                break;
            case { Kind: StepScreenKind.CentralComputing }:
                _context.Actions.GoToCentralComputingRequested();
                break;
            case { Kind: StepScreenKind.Programs, Facility: { } facility }:
                _context.Actions.ProgramRequested(facility);
                break;
            case { Kind: StepScreenKind.Programs, Purpose: { } purpose }:
                _context.Actions.BotProgramRequested(purpose);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(screen), screen, "A step names a screen the shell cannot open.");
        }
    }

    /// <summary>
    /// The shell's facts for the director (demo shows why spec, Decision 3), read off the two parked models that hold
    /// them: the Robotics screen's for the draft, and the Missions panel's for the crew asked why and the simulations
    /// run. Both are there whether or not their screen is up, and both are the world's, so a jump forgets what they
    /// say. Found and never made: asking must not park a Missions model before its panel opens, which would be made
    /// over no pads the panel chose and would then be the panel's.
    /// </summary>
    private ShellFacts Facts() =>
        PublisherDemo.Facts(
            _context.Catalog, _driver.Snapshot, _context.Parked.Find<RoboticsScreen>()?.Draft, _context.Parked.Find<MissionMonitorModel>());

    /// <summary>
    /// Raises the console to <see cref="WantedPermille"/> of the window, or puts back the
    /// offset the raise replaced. Asked every frame: while raised it measures again only when the centre view has changed, and a
    /// height the presenter dragged is left alone then too. A collapsed console is left alone: raising a zone nobody can see
    /// would only move the split the player finds when they open it again.
    /// <para>
    /// The offset is found by measuring and not worked out: the console's height moves one pixel
    /// against each pixel of offset, so the offset that gives the target is the current one plus
    /// the console's height less the target. Working it out from the split container's own rule
    /// would tie this to how Godot shares a split between two expanding zones, which the layout's
    /// own default was measured rather than derived for the same reason. A window resized while
    /// raised measures again once the split has laid itself out (<see cref="OnConsoleSplitResized"/>).
    /// </para>
    /// <para>
    /// Lowering keeps a drag the presenter made while raised (<see cref="_draggedWhileRaised"/>); only a
    /// height the raise set is put back. A window resized after such a drag measures the raise again,
    /// which wins over the drag: the raise is a share of the window, and the drag was a share of a
    /// window that is gone.
    /// </para>
    /// </summary>
    private void RaiseConsole(bool raise)
    {
        if (raise == _offsetBeforeRaise.HasValue)
        {
            if (raise && !_draggedWhileRaised && _raisedTo != WantedPermille)
            {
                PlaceRaisedConsole();
            }

            return;
        }

        if (!raise)
        {
            if (!_draggedWhileRaised)
            {
                _consoleSplit.SplitOffsets = new[] { _offsetBeforeRaise!.Value };
            }

            _offsetBeforeRaise = null;
            _draggedWhileRaised = false;
            return;
        }

        if (!_console.Visible)
        {
            return;
        }

        _offsetBeforeRaise = _consoleSplit.SplitOffsets[0];
        PlaceRaisedConsole();
    }

    private void PlaceRaisedConsole()
    {
        if (_offsetBeforeRaise is null || !_console.Visible)
        {
            return;
        }

        // A view that asks for more height than the raise leaves it has stopped the split short of its offset, and what is measured from a
        // split that stands elsewhere than its offset says would be off by the difference.
        _consoleSplit.ClampSplitOffset();
        _raisedTo = WantedPermille;
        _raisedSplitHeight = _consoleSplit.Size.Y;
        _draggedWhileRaised = false;
        var target = Mathf.RoundToInt(_shell.GetViewportRect().Size.Y * _raisedTo / 1000f);
        var error = Mathf.RoundToInt(_console.Size.Y) - target;
        if (error != 0)
        {
            _consoleSplit.SplitOffsets = new[] { _consoleSplit.SplitOffsets[0] + error };
        }
    }

    /// <summary>
    /// The split changed height (the window was resized) while the console is raised: measure again,
    /// deferred, because the split lays its zones out after it is resized and the console's height
    /// read now would be the old one. A change of width alone (the inspector opened or closed) moves
    /// no console height and measures nothing, and neither does a drag of the split, which moves no
    /// size here, so a presenter's drag is undone only by a change of window height.
    /// </summary>
    private void OnConsoleSplitResized()
    {
        if (_offsetBeforeRaise is not null && !Mathf.IsEqualApprox(_consoleSplit.Size.Y, _raisedSplitHeight))
        {
            Callable.From(PlaceRaisedConsole).CallDeferred();
        }
    }
}
