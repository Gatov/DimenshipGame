using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Rehearsal;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Missions;
using Dimenship.ShellModel.Story;
using Godot;

namespace Dimenship.Ui;

/// <summary>Root of the shell. Registers panels, builds the zone tree, and pumps snapshots.</summary>
public sealed partial class ShellRoot : Control
{
    /// <summary>
    /// The centre view. Its value is still "overview" although it now shows the base graph:
    /// the string is written into saved layout files, and renaming it would silently reset every
    /// player's layout to gain nothing.
    /// </summary>
    public static readonly PanelId OverviewId = new("overview");

    public static readonly PanelId RoboticsId = new("robotics");
    public static readonly PanelId DoctrineId = new("doctrine");
    public static readonly PanelId ProcessesId = new("processes");
    public static readonly PanelId EnergyBudgetId = new("energy_budget");
    public static readonly PanelId EventLogId = new("event_log");
    public static readonly PanelId FacilityInspectorId = new("facility_inspector");

    /// <summary>
    /// The Mission Monitor, titled Missions: every craft away, one featured and the rest as cards,
    /// with the event log as one of its feeds. Persisted in layouts like every panel id, so it is
    /// never renamed.
    /// </summary>
    public static readonly PanelId MissionMonitorId = new("mission_monitor");

    /// <summary>
    /// The layout a player without a saved one opens on, and the one the demo and a rehearsal always
    /// use. The console opens on the Missions panel, about 250 pixels tall at 1536x864 (an offset of
    /// 320 gave about 125): a wide scene's slice any thinner is too thin to read (mission monitor
    /// spec, Decision 3).
    /// The offset is the split container's own measure (from the middle, both zones expanding), so it
    /// was set by measuring the console on screen and not by working it out. A saved layout keeps its
    /// own height and panel.
    /// </summary>
    private static readonly LayoutState Defaults =
        new(OverviewId, EnergyBudgetId, MissionMonitorId, 900, 196, false, false);

    /// <summary>
    /// How much of the window's height the console stands at while the demo shows a trip, in
    /// permille (mission monitor spec, Decision 9): a wide scene at the console's everyday 250 pixels
    /// is a strip an audience across a meeting room cannot read. The base graph above it keeps its
    /// camera, so the lowest cards (the Launch Pads) may stand under the raised console until the
    /// trip lands; the pad's inspector stays up beside it, which is where a presenter acts.
    /// </summary>
    public const int RaisedConsolePermille = 400;

    /// <summary>
    /// The side zone's width in pixels, whatever it shows. The zone is as wide as its content's
    /// minimum, and the inspector's content once set it: a pad with a craft away stood about 355
    /// pixels wide and a factory about 270, so every selection moved the graph's edge and refitted
    /// its camera. The inspector's readings wrap inside this instead. A drag can still widen it.
    /// </summary>
    public const int InspectorWidth = 320;

    private readonly PanelRegistry _registry = new();
    private ShellActions _actions = null!;

    private SimulationDriver _driver = null!;
    private ShellContext _context = null!;
    private Rail _rail = null!;
    private Zone _centre = null!;
    private Zone _inspector = null!;

    /// <summary>The inspector zone's column, and the slot under the zone the demo's tracker stands in.</summary>
    private VBoxContainer _side = null!;
    private Control _trackerSlot = null!;
    private Zone _console = null!;
    private HSplitContainer _inspectorSplit = null!;
    private VSplitContainer _consoleSplit = null!;

    private LayoutState _layout = Defaults;

    /// <summary>
    /// True when the layout is the player's, read from and saved to <c>user://layout.json</c>.
    /// False in a rehearsal and in the demo, which run from <see cref="Defaults"/> and save nothing.
    /// </summary>
    private bool _layoutIsOwn;
    private WorldSnapshot? _lastSnapshot;
    private Control? _backdropImage;
    private Control? _backdropScrim;
    private SettingsOverlay? _settings;
    private DemoOverlay? _demo;
    private CampaignIntro? _intro;

    /// <summary>The launch holoscreen while it is up, null otherwise. One at a time, over one pad.</summary>
    private LaunchHoloscreen? _launch;

    /// <summary>
    /// Set when this shell was opened on a new game of a scenario with an intro, and cleared when
    /// the intro opens. The intro waits for the first frame on which the centre zone has a size,
    /// because it is placed on that zone and <c>_Ready</c> runs before any layout.
    /// </summary>
    private bool _introPending;

    /// <summary>
    /// Set when this shell has opened the lawyer's plate because it fell due, so it plays at most once
    /// per shell. The flag the plate records on closing is what keeps it from falling due again, and
    /// this is only the net under that: were the kernel to refuse the flag (content whose sites no
    /// longer wait for it), <see cref="LawyerRequest.Due"/> would stay true and the plate would reopen
    /// on the frame after every close. Session-lifetime, never saved: a save made before the flag
    /// loads into a new shell with the plate still due, as it should.
    /// </summary>
    private bool _lawyerOffered;

    /// <summary>
    /// The demo's director, kept beside the overlay and outliving it: the overlay frees itself after
    /// the last beat, and Previous has to find the visit it finished on.
    /// </summary>
    private DemoDirector? _director;

    private PresenterKit? _presenter;

    /// <summary>
    /// The console split's offset before the demo raised it, which <see cref="RaiseConsole"/> puts
    /// back; null while the console is not raised. Held here and not in <see cref="_layout"/>, so a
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

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        Theme = ShellTheme.Build();

        // The engine starts on the values in project.godot, and the shell can be the first scene
        // a session sees when it is launched straight into a world.
        Settings.ApplyTo(GetTree());
        Settings.Changed += OnSettingsChanged;

        // First in every frame, ahead of this shell's own _Process: the driver advances, then the
        // shell delivers what it advanced to, then the views read TickPhase. Left in tree order the
        // shell ran first, and on every frame a tick landed each view paired the snapshot of the
        // tick before with the new tick's small fraction, so belt cargo and a demo trip were drawn
        // most of a tick back, once per tick.
        _driver = new SimulationDriver { Name = "SimulationDriver", ProcessPriority = -1 };
        AddChild(_driver);

        _actions = WireActions();
        _context = new ShellContext(_actions)
        {
            PlanOrder = _driver.PlanOrder,
            TickPhase = () => _driver.TickPhase,
            TickPhasePermille = TickPhasePermille,
            MsPerTick = MsPerTick,
            TripProgram = TripProgram,
        };

        RegisterPanels();

        // A Campaign is its own entry (D10): TakeRequest is true only for a shell the start screen's
        // Campaign opened, and it clears as it reads, so a Free play opened afterwards has no director.
        var demo = DemoSession.TakeRequest();

        // Neither a rehearsal nor a presentation reads the player's layout, and neither saves one.
        // Every rehearsal starts from the same layout, or two reports of one build would differ by
        // whatever the last person left docked, and a presenter's Campaign opens as it was rehearsed.
        // A player's Campaign keeps the player's layout, as Free play does, but opens on the base
        // graph its first hint points at: read from the file alone, it opened on whatever view was
        // last showing, which a playtest found to be Robotics, with the hint naming a view not on
        // screen.
        _layoutIsOwn = !RehearsalSession.Active && !(demo && DemoSession.Presenting);
        _layout = _layoutIsOwn ? LayoutStore.Load(_registry.Descriptors, Defaults).State : Defaults;
        if (demo)
        {
            // The console opens on the Missions panel and not on whatever the player's file last held:
            // a trip is drawn only there (mission monitor spec, Decision 10), and a saved layout that
            // chose the Event Log, which the registry keeps registered for exactly that, left a
            // Campaign's launch with no card and no animation, though the rehearsal, which starts from
            // Defaults, played it. Free play keeps the player's choice.
            _layout = _layout with { ActiveFocus = OverviewId, ConsolePanel = MissionMonitorId, ConsoleCollapsed = false };
        }

        BuildTree();
        ApplyLayout();

        if (demo)
        {
            // A Campaign opens running at ×1 and never stops itself (SimulationDriver.KeepsRunning):
            // a clock the presenter must start, and restart after every finished order, is a key
            // pressed in front of the audience each time.
            _driver.KeepsRunning = true;
            _driver.SetSpeed(1);

            var ports = BuildDemoPorts();
            _director = PublisherDemo.CreateDirector();
            AddDemoOverlay(_director, ports);

            // The kit is a presenter's (start-screen spec, Decision 2): a player's Campaign has no
            // F5 to F8, so the beats cannot be jumped and nothing is fast-forwarded past the story.
            if (DemoSession.Presenting)
            {
                _presenter = new PresenterKit(
                    _driver,
                    () => _director,
                    ports,
                    () => _demo is { } demo && IsInstanceValid(demo) && demo.HoldsInput,
                    RestartDemo);
            }
        }

        _introPending = ShellLaunch.TakeIntro();
    }

    private void AddDemoOverlay(DemoDirector director, DemoPorts ports)
    {
        var overlay = new DemoOverlay(_actions, director, _centre, _trackerSlot, ports);

        // The overlay frees itself after the last beat. Dropping the reference as it leaves the
        // tree is what keeps _Process from delivering a snapshot to a freed node. Compared by
        // reference, because a restart can replace the overlay before the old one has left.
        overlay.TreeExiting += () =>
        {
            if (ReferenceEquals(_demo, overlay))
            {
                _demo = null;
            }
        };
        _demo = overlay;
        AddChild(overlay);
    }

    /// <summary>
    /// Puts a checked checkpoint in play (the presenter kit's jump). The director is restored first,
    /// so a memory it refuses leaves the world untouched. Then, in this order: the world is replaced
    /// and its snapshot delivered to the zones, the program is landed, Base Graph is shown, the
    /// parked session state is cleared, the old overlay is freed and a new one is built over the
    /// restored director.
    /// <para>
    /// The parked state is cleared after the focus change, because <see cref="Zone.Show"/> unmounts
    /// the view it replaces and Operations parks its composer as it goes: cleared before, a jump
    /// made from Operations would carry the old world's draft into the new one. The new overlay
    /// is handed the snapshot directly, because <c>_Process</c> delivers only on a change and the
    /// snapshot this restart made is already the one it last saw.
    /// </para>
    /// </summary>
    private void RestartDemo(WorldState state, MissionProgram program, DirectorMemory memory)
    {
        // A launch screen was planning a trip in the world the jump is leaving, from a hangar that
        // world had: it closes first, so it never launches into the restored one.
        _launch?.Close();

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
        var snapshot = _driver.Snapshot;
        _lastSnapshot = snapshot;
        _centre.Deliver(snapshot);
        _inspector.Deliver(snapshot);
        _console.Deliver(snapshot);

        PresenterKit.PlaceProgram(_context, program);
        _actions.FocusRequested(OverviewId);
        ClearParkedSession();

        if (_demo is { } old && IsInstanceValid(old))
        {
            RemoveChild(old);
            old.QueueFree();
        }

        _director = director;
        AddDemoOverlay(director, BuildDemoPorts());
        _demo!.Deliver(snapshot);
    }

    /// <summary>
    /// What the shell parked for views that no longer describe the world: the Operations composer,
    /// the selection (and the inspector that showed it), the targets a view was about to consume and
    /// the Mission Monitor's model.
    /// <para>
    /// The console's panel is then mounted afresh, which frees the one showing and builds it again
    /// over the zone's last snapshot, the new world's. The Missions panel drew the old world's trips,
    /// and mission ids come from the saved ledger, so a relaunch after a jump back re-mints an id
    /// the old world had: a panel kept across the jump would read it as the trip already bound and go
    /// on drawing the old walk. Remounting is the one way back to nothing drawn, for any panel.
    /// </para>
    /// </summary>
    private void ClearParkedSession()
    {
        _context.OperationsComposer = null;
        _context.PendingOperationsTarget = null;
        _context.PendingProgramKey = null;
        _context.PendingProgramTarget = null;
        _context.ProgramScreen = null;
        _context.MissionMonitor = null;
        if (_console.CurrentId is { } console)
        {
            _console.Show(console);
        }

        _actions.SelectionChanged(null);
    }

    /// <summary>
    /// The demo's reads of and writes to the shell, built once per overlay and closed over this
    /// shell. "Open" is the active focus view being Programs, which this shell already tracks as
    /// <c>_layout.ActiveFocus</c>, and the program being Corridor Watch, which the view writes on
    /// every selection: a program selected and then left behind another view is not on screen.
    /// </summary>
    private DemoPorts BuildDemoPorts() => new(
        Program: _context.WatchProgram,
        ProgramOpen: () => _layout.ActiveFocus == DoctrineId && _context.SelectedProgramKey == CorridorWatch.Key,
        OpenProgram: key =>
        {
            _context.PendingProgramKey = key;
            _actions.FocusRequested(DoctrineId);
        },
        RunTrip: () => _driver.SetSpeed(MissionPace.DemoSpeed),
        TripFeatured: () => _console.Visible && _console.Current is MissionMonitorPanel { FeaturedTrip: true },
        RaiseConsole: RaiseConsole,
        FeatureTrip: pad => (_console.Current as MissionMonitorPanel)?.Feature(pad),
        KeysHeldElsewhere: KeysHeldElsewhere,
        MakeWay: () => _launch?.Close(),
        RecordStoryFlag: flag =>
        {
            if (_actions.Execute(new RecordStoryFlag(flag)) is CommandRefused refused)
            {
                GD.PushWarning($"The story flag '{flag}' was not recorded: {refused.Reason}");
            }
        });

    /// <summary>
    /// Whether any modal surface holds the shell's accelerators: the settings menu, the campaign
    /// intro, a demo panel or plate, or the launch holoscreen. Every close writes this into
    /// <see cref="ShellActions.Suspended"/> rather than false, because the flag has a writer per
    /// surface, and one surface closing over another must not hand the keyboard to a vessel the player
    /// cannot see. One predicate, so a surface added later is added once and every close knows it.
    /// </summary>
    private bool KeysHeld() => KeysHeldElsewhere() || (_demo is { } demo && IsInstanceValid(demo) && demo.HoldsInput);

    /// <summary>
    /// <see cref="KeysHeld"/> without the demo overlay's own hold: what the overlay asks on its release
    /// (<see cref="DemoPorts.KeysHeldElsewhere"/>), which would otherwise always find itself.
    /// </summary>
    private bool KeysHeldElsewhere() => _settings is not null || _intro is not null || _launch is not null;

    /// <summary>
    /// Raises the console to <see cref="RaisedConsolePermille"/> of the window, or puts back the
    /// offset the raise replaced. A collapsed console is left alone: raising a zone nobody can see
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

        _raisedSplitHeight = _consoleSplit.Size.Y;
        _draggedWhileRaised = false;
        var target = Mathf.RoundToInt(GetViewportRect().Size.Y * RaisedConsolePermille / 1000f);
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

    /// <summary>
    /// The driver's fraction of a tick in permille, the one place a float of the clock becomes the
    /// integer the trip clock reads. It belongs to the snapshot this shell delivered this frame,
    /// because the driver runs first (<c>ProcessPriority</c>, in <c>_Ready</c>); capped at 999 so a
    /// full accumulator never reads as the next tick.
    /// </summary>
    private int TickPhasePermille() => Mathf.Min((int)(_driver.TickPhase * 1000), 999);

    /// <summary>
    /// Real milliseconds per tick at the driver's speed, for pacing a sortie in real seconds
    /// (<c>PacedSortie</c>), paused or not, so a pause freezes the paced picture where it stands; and
    /// 0 in a demo shell, whose trips stay tick-locked and timed for ×5 (mission monitor spec, Decision
    /// 7). A demo shell is one that has a director, which outlives its overlay, so the trip after the
    /// last beat is not suddenly paced.
    /// </summary>
    private int MsPerTick() => _director is not null ? 0 : 1000 / _driver.RunningSpeed;

    /// <summary>
    /// The program the Missions panel draws <paramref name="mission"/> by: the one it launched with
    /// (<see cref="DemoDirector.ProgramOf"/>), so a presenter who edits Corridor Watch mid-flight
    /// and features the trip again still sees the walk the debrief judges. Reads the field and not a
    /// director captured once, because a presenter jump replaces the director (with the captured
    /// trips its checkpoint restored), and a closure over the old one would answer for a world that
    /// is gone. The program on screen answers without a director (a campaign), and for a trip the
    /// director has not captured: the frame the console is handed the launch before the director
    /// sees it, when it is the program about to be captured, or a trip to a site whose timeline reads
    /// no program.
    /// </summary>
    private MissionProgram TripProgram(MissionId mission) =>
        _director?.ProgramOf(mission) ?? _context.WatchProgram();

    public override void _UnhandledInput(InputEvent @event) => _actions.Handle(@event);

    public override void _ExitTree() => Settings.Changed -= OnSettingsChanged;

    public override void _Process(double delta)
    {
        if (_introPending && _centre.Size.X > 0)
        {
            _introPending = false;
            OpenIntro(GlassPace.First);
        }

        // Snapshots are replaced wholesale rather than mutated, so reference inequality is an
        // exact change test — no dirty flags, no per-field comparison.
        var snapshot = _driver.Snapshot;
        if (!ReferenceEquals(snapshot, _lastSnapshot))
        {
            _lastSnapshot = snapshot;
            _centre.Deliver(snapshot);
            _inspector.Deliver(snapshot);
            _console.Deliver(snapshot);
            _demo?.Deliver(snapshot);
            _launch?.Deliver(snapshot);
        }

        OfferLawyerPlate();
    }

    /// <summary>
    /// Opens the lawyer's plate once it has fallen due (launch holoscreen spec, Decision 10): the
    /// campaign honours story locks and its first mining trip is home with its yield
    /// (<see cref="LawyerRequest.Due"/>, read off the latest snapshot). Asked every frame and not only
    /// on a new snapshot, because a trip that lands under the launch holoscreen or the settings menu
    /// must wait for it to close, and the clock may be paused by then, so no new snapshot would come to
    /// ask again. It never stacks on another overlay: nothing may hold the keys, and a new game's intro
    /// still to open goes first. Never in a demo shell or a rehearsal, whose director owns the story
    /// there (the default vessel's lack of locks already makes it never due; this says so outright).
    /// </summary>
    private void OfferLawyerPlate()
    {
        if (_lawyerOffered
            || _director is not null
            || RehearsalSession.Active
            || _introPending
            || _centre.Size.X <= 0
            || KeysHeld()
            || _lastSnapshot is not { } snapshot
            || !LawyerRequest.Due(snapshot))
        {
            return;
        }

        _lawyerOffered = true;
        OpenLawyerPlate(GlassPace.First, record: true);
    }

    private void RegisterPanels()
    {
        // The base graph is the centre view the vessel is read from, and it replaced the tile-and-
        // list overview rather than sitting beside it: two answers to "what is this vessel doing"
        // is one too many. Its identifier stays "overview" so a saved layout keeps working.
        _registry.Register(
            new PanelDescriptor(OverviewId, "Base Graph", ZoneKind.Focus),
            () => new BaseGraphFocus());

        // The second concept mock, and labelled as one on screen: it composes loadout templates and
        // nothing builds them. Its title is unchanged, which is what keeps it on Ctrl+4.
        _registry.Register(
            new PanelDescriptor(
                RoboticsId,
                "Robotics",
                ZoneKind.Focus,
                "Concept preview: loadouts composed here are not built, and edits last only until you leave the view."),
            () => new LoadoutsFocus());

        // Its identifier stays "doctrine" so a saved layout keeps working, but its title
        // does not, and because FocusOrder below sorts by title, that title is what fixes this
        // view's accelerator: "Programs" sorts after "Operations" (below), keeping this view at
        // Ctrl+3. Not marked a preview: only its Evidence Bot is one, and it says so itself.
        _registry.Register(
            new PanelDescriptor(DoctrineId, "Programs", ZoneKind.Focus),
            () => new ProgramsFocus());

        // The first live command into the kernel: composing and approving a plan is the first
        // thing anything in dimenship/ has ever asked SimulationEngine to do that is not read a
        // snapshot. Its identifier stays "processes" so a saved layout keeps working, but its
        // title does not — "Operations" sorts second among the four focus titles, which is what
        // keeps this view at Ctrl+2, the accelerator "Processes" held before it.
        _registry.Register(
            new PanelDescriptor(ProcessesId, "Operations", ZoneKind.Focus),
            () => new OperationsFocus());

        // Panels.
        _registry.Register(
            new PanelDescriptor(EnergyBudgetId, "Energy Budget", ZoneKind.Panel),
            () => new EnergyBudgetPanel());
        _registry.Register(
            new PanelDescriptor(EventLogId, "Event Log", ZoneKind.Panel),
            () => new EventLogPanel());
        _registry.Register(
            new PanelDescriptor(FacilityInspectorId, "Facility Inspector", ZoneKind.Panel),
            () => new FacilityInspectorPanel());

        // The console's default (mission monitor spec, Decision 1). The event log stays registered
        // beside it, so a saved layout that chose the log keeps it and nothing rewrites that file.
        _registry.Register(
            new PanelDescriptor(MissionMonitorId, "Missions", ZoneKind.Panel),
            () => new MissionMonitorPanel());

        _actions.FocusOrder = _registry.OfKind(ZoneKind.Focus)
            .OrderBy(d => d.Title)
            .Select(d => d.Id)
            .ToList();
    }

    /// <summary>
    /// The whole command table, built once. Each handler is a lambda or a method of something that
    /// already exists, and runs only when its command does, by which time the tree it reaches for
    /// (the zones, the rail, the context) has been built.
    /// </summary>
    private ShellActions WireActions() => new()
    {
        FocusRequested = id =>
        {
            _layout = _layout with { ActiveFocus = id };
            _centre.Show(id);
            _rail.SetActive(id);
            Persist();
        },
        PauseToggled = _driver.TogglePause,

        // Only a presenter's Campaign has a kit, so the keys do nothing anywhere else. Nor while the
        // settings menu is up: a restart frees the overlay, and the overlay's release of the key
        // lock would lift the menu's.
        PresenterRequested = command =>
        {
            if (_settings is null)
            {
                _presenter?.Handle(command);
            }
        },
        StepRequested = _driver.Step,
        Execute = _driver.Execute,
        // Parks the target on the context, then invokes FocusRequested (above) rather than
        // repeating its layout persistence and rail highlighting here.
        OperationsRequested = target =>
        {
            _context.PendingOperationsTarget = target;
            _actions.FocusRequested(ProcessesId);
        },
        ProgramRequested = facility =>
        {
            _context.PendingProgramTarget = facility;
            _actions.FocusRequested(DoctrineId);
        },
        // Buttons stay focusable so Tab traversal works, which means a focused Button consumes
        // Space before _UnhandledInput sees it. Escape drops focus and hands the accelerators back.
        FocusReleased = () => GetViewport().GuiReleaseFocus(),
        SpeedUpRequested = _driver.SpeedUp,
        SpeedDownRequested = _driver.SpeedDown,
        InspectorToggled = () =>
        {
            _layout = _layout with { InspectorCollapsed = !_layout.InspectorCollapsed };
            ApplyZoneVisibility();
            Persist();
        },
        ConsoleToggled = () =>
        {
            _layout = _layout with { ConsoleCollapsed = !_layout.ConsoleCollapsed };
            ApplyZoneVisibility();
            Persist();
        },

        // The context holds the selection so a panel mounted after the click still renders it.
        // Redelivering the snapshot is what makes the mounted inspector redraw immediately: the
        // selection changed, but the snapshot has not, so _Process would not push one until the
        // next tick and the panel would lag a click behind.
        SelectionChanged = selection =>
        {
            _context.CurrentSelection = selection;
            if (_lastSnapshot is not null)
            {
                _inspector.Deliver(_lastSnapshot);
            }

            // The Missions panel features the pad just selected, on the same click and not a tick
            // later: a graph and a monitor describing two things for a tick read as lag.
            _console.Current?.OnSelectionChanged(selection);

            // And the base graph moves its halo onto it, wherever the selection was made: a
            // Missions card, a briefing's command or the attention summary, not only the graph.
            _centre.Current?.OnSelectionChanged(selection);
        },

        IntroRequested = () => OpenIntro(GlassPace.Later),

        // The order matters, and each step is the one a Missions card's click already takes. The
        // frame is parked first so a graph mounted by the focus change finds it. The selection is
        // made after the focus change, when a mounted graph has built its cards from the snapshot
        // Zone.Show hands it, so the halo pulses: a selection made before then would be drawn
        // settled, as a restored one is. Selecting the pad that is already selected is cleared
        // first, because a card pulses only on a change and the player was just pointed here.
        GoToLaunchPadRequested = () =>
        {
            var pads = MissionMonitorModel.PadsOf(ShellContent.Catalog, ShellLaunch.Scenario ?? ShellContent.DefaultVessel);
            if (_lastSnapshot is null || LaunchPadChoice.For(_lastSnapshot, pads) is not { } pad)
            {
                return;
            }

            var selection = new GraphSelection(GraphNodeKind.Executor, pad.Value);
            _context.PendingGraphFrame = selection;

            if (_layout.ActiveFocus != OverviewId)
            {
                _actions.FocusRequested(OverviewId);
            }

            if (_context.CurrentSelection == selection)
            {
                _actions.SelectionChanged(null);
            }

            _actions.SelectionChanged(selection);
            _actions.InspectRequested();
        },

        LaunchRequested = OpenLaunch,

        // The menu is modal, so the accelerators are suspended for as long as it is up: Space
        // must not pause a simulation the player cannot see while they are setting a volume.
        SettingsRequested = () =>
        {
            if (_settings is not null)
            {
                return;
            }

            _actions.Suspended = true;
            _settings = SettingsOverlay.Open(this);
            _settings.Closed += () =>
            {
                _settings = null;

                // Not simply false: the demo overlay, the intro and the launch screen write this
                // flag too. If a beat completed under the menu, its briefing is up now and must keep
                // the keys off.
                _actions.Suspended = KeysHeld();
            };
        },

        // Unconditionally, on every selection. The player clicked a node to see its detail, and a
        // rule that only sometimes showed it would be worse than one that always does.
        InspectRequested = () =>
        {
            if (_layout.InspectorPanel != FacilityInspectorId)
            {
                _layout = _layout with { InspectorPanel = FacilityInspectorId };
                _inspector.Show(FacilityInspectorId);
            }

            if (_layout.InspectorCollapsed)
            {
                _layout = _layout with { InspectorCollapsed = false };
                ApplyZoneVisibility();
            }

            Persist();
        },
    };

    private void BuildTree()
    {
        AddChild(BuildBackdrop());

        var column = new VBoxContainer();
        column.SetAnchorsPreset(LayoutPreset.FullRect);
        column.AddThemeConstantOverride("separation", 0);
        AddChild(column);

        column.AddChild(BuildMenuBar());

        _rail = new Rail(_registry, _actions) { Name = "Rail" };
        column.AddChild(_rail);

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 0);
        column.AddChild(body);

        _inspectorSplit = new HSplitContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddChild(_inspectorSplit);

        // Horizontal ExpandFill here is load-bearing: within _inspectorSplit, whichever child
        // carries the expand flag is the one that absorbs surplus window width. This is the
        // first child, so it (centre + console, stacked inside it) grows and the inspector does
        // not — see the SizeFlagsHorizontal reset below.
        _consoleSplit = new VSplitContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _inspectorSplit.AddChild(_consoleSplit);

        _centre = new Zone(ZoneKind.Focus, _registry, _context, showPicker: false) { Name = "CentreZone" };
        _consoleSplit.AddChild(_centre);

        _console = new Zone(ZoneKind.Panel, _registry, _context) { Name = "ConsoleZone" };
        _console.CustomMinimumSize = new Vector2(0, 120);
        _consoleSplit.AddChild(_console);

        // The side column: the inspector zone, and under it a slot the demo's objective tracker
        // reserves its height in (DemoOverlay.PlaceTracker). The slot is empty and of no height
        // outside a demo, so the column is then the inspector zone exactly. The tracker stood over
        // the centre view's top-right corner before, which is the base graph's empty corner but
        // Robotics' header and the Programs palette's first blocks, the ones the demo's fix drags.
        _side = new VBoxContainer { Name = "SideColumn" };
        _side.AddThemeConstantOverride("separation", 0);
        _side.CustomMinimumSize = new Vector2(InspectorWidth, 0);
        _inspectorSplit.AddChild(_side);

        // The column keeps a fixed minimum instead of competing for surplus width: within the split
        // the centre takes the rest. The zone inside it claims ExpandFill on both axes in its
        // _Ready, which is right here: it fills the column above the slot.
        _side.SizeFlagsHorizontal = SizeFlags.Fill;

        _inspector = new Zone(ZoneKind.Panel, _registry, _context) { Name = "InspectorZone" };
        _side.AddChild(_inspector);

        _trackerSlot = new Control { Name = "TrackerSlot", MouseFilter = MouseFilterEnum.Ignore };
        _side.AddChild(_trackerSlot);

        column.AddChild(new StatusBar(_driver, _actions, () => _context.Verbose) { Name = "StatusBar" });

        _inspector.PanelChosen += id =>
        {
            _layout = _layout with { InspectorPanel = id };
            _inspector.Show(id);
            Persist();
        };
        _console.PanelChosen += id =>
        {
            _layout = _layout with { ConsolePanel = id };
            _console.Show(id);
            Persist();
        };
        // Dragged fires per mouse-motion frame for the whole duration of a drag; persisting on
        // every one of those would mean a disk write per frame. Update the in-memory layout live
        // so the split tracks the pointer, and defer the write to DragEnded, which fires once.
        _inspectorSplit.Dragged += offset =>
        {
            _layout = _layout with { InspectorSplitOffset = (int)offset };
        };
        _inspectorSplit.DragEnded += Persist;
        _consoleSplit.Dragged += offset =>
        {
            _layout = _layout with { ConsoleSplitOffset = (int)offset };
            _draggedWhileRaised = _offsetBeforeRaise is not null;
        };
        _consoleSplit.DragEnded += Persist;
        _consoleSplit.Resized += OnConsoleSplitResized;
    }

    /// <summary>
    /// The backdrop stack: a flat floor, the nebula over it, a scrim over that. The floor stays
    /// underneath so a missing texture degrades to the old flat fill instead of to bare viewport,
    /// and so the scrim has something opaque to darken towards.
    /// </summary>
    private Control BuildBackdrop()
    {
        var backdrop = new Control { Name = "Backdrop", MouseFilter = MouseFilterEnum.Ignore };
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);

        var floor = new ColorRect { Color = ShellPalette.BgBase, MouseFilter = MouseFilterEnum.Ignore };
        floor.SetAnchorsPreset(LayoutPreset.FullRect);
        backdrop.AddChild(floor);

        if (ShellBackdrop.Texture is not { } texture)
        {
            return backdrop;
        }

        // KeepAspectCovered crops instead of letterboxing, so the image fills every window aspect.
        // IgnoreSize stops the 2516x1664 source from claiming a minimum size larger than the window.
        // FrostPane's shader reproduces this same fit, so the two must change together.
        var image = new TextureRect
        {
            Texture = texture,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        image.SetAnchorsPreset(LayoutPreset.FullRect);
        backdrop.AddChild(image);

        var scrim = new ColorRect { Color = ShellPalette.BgScrim, MouseFilter = MouseFilterEnum.Ignore };
        scrim.SetAnchorsPreset(LayoutPreset.FullRect);
        backdrop.AddChild(scrim);

        // Kept rather than rebuilt, so the setting is a visibility flip and not a reload of a
        // 2516x1664 texture every time the player tries it. The floor beneath them is what the
        // shell falls back to, which is the same thing a missing image already falls back to.
        _backdropImage = image;
        _backdropScrim = scrim;
        ApplyBackdropVisibility();

        return backdrop;
    }

    private void OnSettingsChanged(SettingsState state) => ApplyBackdropVisibility();

    private void ApplyBackdropVisibility()
    {
        var showing = Settings.Current.Graphics.Backdrop;
        if (_backdropImage is not null)
        {
            _backdropImage.Visible = showing;
        }

        if (_backdropScrim is not null)
        {
            _backdropScrim.Visible = showing;
        }
    }

    /// <summary>
    /// The intro of the scenario this shell is running, or null when it has none. Read from the
    /// scenario the start screen launched, since the shell has no load of a save yet; once it has,
    /// this must read the world's scenario id, or a loaded Introduction would lose its menu entry.
    /// </summary>
    private static ScenarioIntro? RunningIntro => (ShellLaunch.Scenario ?? ShellContent.DefaultVessel).Intro;

    /// <summary>
    /// Opens the running scenario's intro over the base graph
    /// (<c>2026-12-12-projection-panel-and-campaign-intro-design.md</c>, Decision 14). The overview
    /// is shown first, because the story ends on the vessel behind the glass. Time is paused, and
    /// not resumed on close, and the accelerators are held until it goes. Under reduce motion it
    /// opens whole, at either pace.
    /// </summary>
    private void OpenIntro(GlassPace pace)
    {
        if (_intro is not null || _settings is not null || RunningIntro is not { } intro)
        {
            return;
        }

        if (_layout.ActiveFocus != OverviewId)
        {
            _actions.FocusRequested(OverviewId);
        }

        _driver.Pause();
        _actions.Suspended = true;

        var overlay = new CampaignIntro(intro, _centre, pace, Settings.Current.Graphics.ReduceMotion);
        overlay.Closed += () =>
        {
            _intro = null;
            _actions.Suspended = KeysHeld();
        };
        _intro = overlay;
        AddChild(overlay);
    }

    /// <summary>
    /// Opens the lawyer's plate (<see cref="StoryPlates.Lawyer"/>) on the campaign intro's glass over
    /// the centre view, paused and with the keys held, as <see cref="OpenIntro"/> is, and with GO TO
    /// LAUNCH PAD beside CONTINUE. The plate is held in <see cref="_intro"/>, so it is one more surface
    /// <see cref="KeysHeld"/> knows and the intro, the launch screen and the plate itself cannot open
    /// over it.
    /// <para>
    /// Closed either way, it first records <see cref="LawyerRequest.Flag"/> when <paramref name="record"/>
    /// (the plate fell due), then gives the keys back, then, if the player chose GO TO LAUNCH PAD, takes
    /// them to the pad: after the close, so the graph is pointed at with the glass gone and the halo
    /// pulses in sight. Recording first means the day-behind site is open by the time the player reaches the pad.
    /// A replay from the Vessel menu records nothing, because the kernel refuses a flag it already holds
    /// and a refusal in the log for re-reading a message would read as a fault.
    /// </para>
    /// </summary>
    private void OpenLawyerPlate(GlassPace pace, bool record)
    {
        if (_intro is not null || KeysHeld())
        {
            return;
        }

        _driver.Pause();
        _actions.Suspended = true;

        var overlay = new CampaignIntro(
            StoryPlates.Lawyer,
            _centre,
            pace,
            Settings.Current.Graphics.ReduceMotion,
            closeText: "CONTINUE",
            commandText: Labels.GoToLaunchPad,
            note: "VESSEL MENU \u203a LAWYER'S REQUEST SHOWS THIS AGAIN");
        var commanded = false;
        overlay.Commanded += () => commanded = true;
        overlay.Closed += () =>
        {
            _intro = null;
            if (record && _actions.Execute(new RecordStoryFlag(LawyerRequest.Flag)) is CommandRefused refused)
            {
                GD.PushWarning($"The lawyer's request was not recorded: {refused.Reason}");
            }

            _actions.Suspended = KeysHeld();
            if (commanded)
            {
                _actions.GoToLaunchPadRequested();
            }
        };
        _intro = overlay;
        AddChild(overlay);
    }

    /// <summary>
    /// Opens the launch holoscreen on <paramref name="pad"/> (launch holoscreen spec, Decision 3),
    /// over the centre column, the base graph and the console beneath it, as the mockup draws it: the
    /// inspector beside it stays in sight, on the pad the screen launches from. It holds the
    /// accelerators while it is up and does not pause the vessel; the spec asks only that it hold the
    /// keys. Nothing happens for an executor that is not a Launch Pad, while the settings menu, the
    /// intro or a screen is already up, or while the pad is unbuilt or has a craft under way: there
    /// would be nothing to launch from it.
    /// </summary>
    private void OpenLaunch(ExecutorId pad)
    {
        if (_settings is not null || _intro is not null || _launch is not null || _lastSnapshot is not { } snapshot)
        {
            return;
        }

        // A pad, first: the composer is built over a Launch Pad, and handed any other executor it
        // would plan a launch from a factory.
        var pads = MissionMonitorModel.PadsOf(ShellContent.Catalog, ShellLaunch.Scenario ?? ShellContent.DefaultVessel);
        if (!pads.Contains(pad)
            || snapshot.Executors.FirstOrDefault(e => e.Id == pad) is not { Built: true }
            || PadMissions.For(snapshot, pad).UnderWay is not null)
        {
            return;
        }

        _actions.Suspended = true;

        var screen = new LaunchHoloscreen(_context, pad, _consoleSplit, Settings.Current.Graphics.ReduceMotion);
        screen.Closed += () =>
        {
            _launch = null;
            _actions.Suspended = KeysHeld();
        };
        _launch = screen;
        AddChild(screen);
        screen.Deliver(snapshot);
    }

    private Control BuildMenuBar()
    {
        var bar = new HBoxContainer();
        bar.CustomMinimumSize = new Vector2(0, 26);
        bar.AddThemeConstantOverride("separation", ShellPalette.SpaceLg);

        var brand = new Label { Text = "\u25ae DIMENSHIP", VerticalAlignment = VerticalAlignment.Center };
        brand.AddThemeColorOverride("font_color", ShellPalette.StateWarn);
        brand.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        bar.AddChild(brand);

        // The chevron marks the two menu-bar buttons as the things that open a menu, which is what
        // separates them from the focus buttons on the rail beneath.
        var vessel = new MenuButton
        {
            Text = "Vessel",
            Icon = IconSlot.Load("control", "chevron_down"),
        };
        // Built afresh each time the menu opens, because an entry can appear mid-campaign: the
        // lawyer's request is offered once the world holds its flag, which a menu built once with
        // the shell would never show.
        void Fill()
        {
            var popup = vessel.GetPopup();
            popup.Clear();
            popup.AddItem("Settings…", 0);

            // Only while the running scenario has an intro: an entry that opened nothing would read
            // as broken, and Free play has none.
            if (RunningIntro is not null)
            {
                popup.AddItem("Introduction", 3);
            }

            // Only once the world holds the flag the plate records, read off the latest snapshot, so
            // a save made after the plate offers it and one made before does not.
            if (_lastSnapshot?.StoryFlags.Contains(LawyerRequest.Flag) == true)
            {
                popup.AddItem("Lawyer's request", 4);
            }

            popup.AddSeparator();
            popup.AddItem("Return to start screen", 1);
            popup.AddItem("Quit", 2);
        }

        Fill();
        vessel.AboutToPopup += Fill;
        vessel.GetPopup().IdPressed += id =>
        {
            switch (id)
            {
                case 0:
                    _actions.SettingsRequested();
                    break;
                case 1:
                    GetTree().ChangeSceneToFile("res://scenes/StartScreen.tscn");
                    break;
                case 3:
                    _actions.IntroRequested();
                    break;
                case 4:
                    OpenLawyerPlate(GlassPace.Later, record: false);
                    break;
                default:
                    GetTree().Quit();
                    break;
            }
        };
        bar.AddChild(vessel);

        if (OS.IsDebugBuild())
        {
            var debug = new MenuButton
            {
                Text = "Debug",
                Icon = IconSlot.Load("control", "chevron_down"),
            };
            debug.GetPopup().AddItem("Advance 1 hour", 0);
            debug.GetPopup().AddItem("Go to launch pad", 1);

            // One tick is one simulated second, so an hour is Units.TicksPerHour — not 60, which
            // is a minute, and not a Step() loop, which no-ops unless the sim is paused.
            debug.GetPopup().IdPressed += id =>
            {
                if (id == 1)
                {
                    _actions.GoToLaunchPadRequested();
                }
                else
                {
                    _driver.AdvanceTicks(Units.TicksPerHour);
                }
            };
            bar.AddChild(debug);
        }

        return bar;
    }

    private void ApplyLayout()
    {
        _centre.Show(_layout.ActiveFocus);
        _inspector.Show(_layout.InspectorPanel);
        _console.Show(_layout.ConsolePanel);
        _rail.SetActive(_layout.ActiveFocus);
        // SplitContainer.SplitOffset is obsolete in Godot 4.7; SplitOffsets is the replacement.
        // Both splits here have exactly two children, so a single-element array is equivalent.
        _inspectorSplit.SplitOffsets = new[] { _layout.InspectorSplitOffset };
        _consoleSplit.SplitOffsets = new[] { _layout.ConsoleSplitOffset };
        ApplyZoneVisibility();
    }

    private void ApplyZoneVisibility()
    {
        _side.Visible = !_layout.InspectorCollapsed;
        _console.Visible = !_layout.ConsoleCollapsed;
    }

    /// <summary>
    /// Saves the layout, except in a rehearsal or a presenter's Campaign: both run on the presenter's
    /// own machine, and one that docked a panel there would change the layout a later game opens with.
    /// </summary>
    private void Persist()
    {
        if (!_layoutIsOwn)
        {
            return;
        }

        LayoutStore.Save(_layout);
    }
}
