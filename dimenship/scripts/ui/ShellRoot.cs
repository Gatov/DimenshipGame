using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Rehearsal;
using Dimenship.Shell;
using Dimenship.ShellModel;
using Dimenship.ShellModel.Computing;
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
    private Zone _centre = null!;
    private Zone _inspector = null!;

    /// <summary>Everything of the shell that a modal surface stands over: the menu bar, the rail, the zones and the status bar.</summary>
    private Control _chrome = null!;

    /// <summary>The slot under the inspector zone that the demo's tracker stands in.</summary>
    private Control _trackerSlot = null!;
    private Zone _console = null!;
    private VSplitContainer _consoleSplit = null!;

    private LayoutController _layout = null!;
    private WorldSnapshot? _lastSnapshot;

    /// <summary>The status bar's SKIP: its state, its question and the jump. Built before the tree, which draws its button.</summary>
    private SkipCommand _skip = null!;

    /// <summary>The status bar, for the button SKIP's question stands over; null until the tree is built.</summary>
    private StatusBar? _statusBar;

    /// <summary>The nebula and its scrim, which the Backdrop setting shows and hides. Empty when the texture is missing.</summary>
    private Control[] _nebula = [];

    /// <summary>The demo, in a shell the start screen's Campaign opened, and null in any other.</summary>
    private DemoHost? _demo;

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
        _skip = new SkipCommand(this, _driver, _actions, () => _demo, () => _statusBar?.SkipButton);
        _context = new ShellContext(_actions)
        {
            Catalog = ShellContent.Catalog,
            Scenario = ShellLaunch.Playing,
            PlanOrder = _driver.PlanOrder,
            Snapshot = () => _driver.Snapshot,
            TickPhase = () => _driver.TickPhase,
            TickPhasePermille = TickPhasePermille,
            MsPerTick = MsPerTick,
            RunningMsPerTick = RunningMsPerTick,
        };

        RegisterPanels();

        // A Campaign is its own entry (D10): TakeRequest is true only for a shell the start screen's
        // Campaign opened, and it clears as it reads, so a Sandbox opened afterwards has no director.
        var demo = DemoHost.TakeRequest();

        // Neither a rehearsal nor a presentation reads the player's layout, and neither saves one.
        // Every rehearsal starts from the same layout, or two reports of one build would differ by
        // whatever the last person left docked, and a presenter's Campaign opens as it was rehearsed.
        // A player's Campaign keeps the player's layout, as Sandbox does, but opens on the base
        // graph its first hint points at: read from the file alone, it opened on whatever view was
        // last showing, which a playtest found to be Robotics, with the hint naming a view not on
        // screen.
        var ownLayout = !RehearsalSession.Active && !(demo && DemoHost.Presenting);
        var opening = ownLayout ? LayoutStore.Load(_registry.Descriptors, LayoutController.Defaults) : LayoutController.Defaults;
        if (demo)
        {
            // The console opens on the Missions panel and not on whatever the player's file last held:
            // a trip is drawn only there (mission monitor spec, Decision 10), and a saved layout that
            // chose the Event Log, which the registry keeps registered for exactly that, left a
            // Campaign's launch with no card and no animation, though the rehearsal, which starts from
            // Defaults, played it. Sandbox keeps the player's choice.
            opening = opening with { ActiveFocus = OverviewId, ConsolePanel = MissionMonitorId, ConsoleCollapsed = false };
        }

        BuildTree(opening, ownLayout);
        _layout.Apply();

        if (demo)
        {
            _demo = new DemoHost(this, _context, _driver, _centre, _console, _consoleSplit, _trackerSlot, () => _launch?.Close(), OnWorldReplaced);
            _demo.Start();
        }

        _introPending = ShellLaunch.TakeIntro();
    }

    /// <summary>
    /// The driver holds another world: every zone is handed it, the base graph is shown and what spoke of the old one is
    /// dropped, in that order. The parked state is dropped after the focus change, because <see cref="Zone.Show"/> unmounts
    /// the view it replaces and a view may park what it holds as it goes.
    /// </summary>
    private void OnWorldReplaced()
    {
        DeliverToZones(_driver.Snapshot);
        _actions.FocusRequested(OverviewId);
        ClearParkedWorld();

        // Once more, now that the old world's chart is gone: the graph's card was handed the new world while that chart was still
        // parked, and a jump lands paused, so no tick would come to correct it.
        DeliverToZones(_driver.Snapshot);
    }

    private void DeliverToZones(WorldSnapshot snapshot)
    {
        _lastSnapshot = snapshot;

        // First, so the chart fills whatever is on screen, and a view that draws it draws it with this snapshot in it.
        if (snapshot.Computer is { } computer)
        {
            _context.Parked.Get<BusyChart>().Observe(snapshot.Tick, computer.InUse, computer.Capacity);
        }

        _centre.Deliver(snapshot);
        _inspector.Deliver(snapshot);
        _console.Deliver(snapshot);
    }

    /// <summary>
    /// Drops what the views parked about the last world (<see cref="ParkedState.DropWorld"/>) and the selection, with the
    /// inspector that showed it.
    /// <para>
    /// The console's and the side panel are then mounted afresh, which frees the one showing and builds it again
    /// over the zone's last snapshot, the new world's. The Missions panel drew the old world's trips,
    /// and mission ids come from the saved ledger, so a relaunch after a jump back re-mints an id
    /// the old world had: a panel kept across the jump would read it as the trip already bound and go
    /// on drawing the old walk, and the inspector's order cards are kept by order id, which the restored world counts
    /// from its own. Remounting is the one way back to nothing drawn, for any panel.
    /// </para>
    /// </summary>
    private void ClearParkedWorld()
    {
        _context.Parked.DropWorld();
        _actions.SelectionChanged(null);
        foreach (var zone in new[] { _console, _inspector })
        {
            if (zone.CurrentId is { } showing)
            {
                zone.Show(showing);
            }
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
    /// Real milliseconds per tick at the driver's speed, for timing the craft's shift in real seconds
    /// (<c>CraftShift.At</c>), paused or not, so a pause freezes the picture where it stands; and
    /// 0 in a demo shell, whose trips stay tick-locked and timed for ×5 (mission monitor spec, Decision
    /// 7). A demo shell is one that has a <see cref="DemoHost"/>, which outlives its overlay, so the trip after the
    /// last beat is not suddenly paced.
    /// </summary>
    private int MsPerTick() => _demo is not null ? 0 : RunningMsPerTick();

    private int RunningMsPerTick() => 1000 / _driver.RunningSpeed;

    public override void _UnhandledInput(InputEvent @event) => _actions.Handle(@event);

    public override void _ExitTree() => Settings.Changed -= OnSettingsChanged;

    public override void _Process(double delta)
    {
        if (_introPending && _centre.Size.X > 0)
        {
            _introPending = false;
            OpenIntro(GlassPace.First);
        }

        // Before the snapshot is read, so the frame that forgets a simulation already draws its micro-cores free.
        CloseForgottenSimulation();

        // Snapshots are replaced wholesale rather than mutated, so reference inequality is an
        // exact change test — no dirty flags, no per-field comparison.
        var snapshot = _driver.Snapshot;
        if (!ReferenceEquals(snapshot, _lastSnapshot))
        {
            DeliverToZones(snapshot);
            _demo?.Deliver(snapshot);
            _launch?.Deliver(snapshot);
        }

        OfferLawyerPlate();
    }

    /// <summary>
    /// Nothing of the shell can take the keyboard while a modal surface is up. A surface stops the mouse with its scrim,
    /// and that stops no key: Tab and the arrows walk every control of the window, so from CONFIRM LAUNCH they reached the
    /// rail, and Enter there opened Programs behind the open screen. Worked out from <see cref="ShellActions.Modals"/> on
    /// each change of it, as the accelerators are, so a surface has nothing to set and none can leave the shell shut by
    /// closing over another.
    /// <para>
    /// A surface's own controls are not under <see cref="_chrome"/>, so Tab goes round among them. One surface over another
    /// is not kept apart by this: from the settings menu the keys can still reach a launch screen beneath it.
    /// </para>
    /// </summary>
    private void KeepTheKeysOffTheChrome()
    {
        // A surface that closes as the shell is freed lets go of its hold then, and there is no chrome left to open.
        if (!IsInstanceValid(_chrome))
        {
            return;
        }

        _chrome.FocusBehaviorRecursive =
            _actions.Modals.Any ? FocusBehaviorRecursiveEnum.Disabled : FocusBehaviorRecursiveEnum.Inherited;
    }

    /// <summary>
    /// Tells the kernel that the open simulation is over once nothing of it is left (<see cref="SimulationGate.IsForgotten"/>), and the one
    /// place that does. Asked every frame and not on a new snapshot, because a simulation is closed while the game is paused too.
    /// What plays is the parked model's and not the panel's, which is freed when the console shows another.
    /// </summary>
    private void CloseForgottenSimulation()
    {
        if (SimulationGate.IsForgotten(
                _driver.Snapshot,
                setupOpen: _launch is { IsSimulation: true },
                playing: _context.Parked.Find<MissionMonitorModel>()?.Simulation is not null))
        {
            _actions.Execute(new CloseSimulation());
        }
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
            || _demo is not null
            || RehearsalSession.Active
            || _introPending
            || _centre.Size.X <= 0
            || _actions.Modals.Any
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
        _registry.Register(OverviewId, "Base Graph", ZoneKind.Focus, () => new BaseGraphFocus());

        // The vessel's bots, the one being designed and the refits planned. Its title is what puts it on Ctrl+3.
        _registry.Register(RoboticsId, "Robotics", ZoneKind.Focus, () => new RoboticsFocus());

        // Its identifier stays "doctrine" so a saved layout keeps working, but its title
        // does not, and because the registry sorts by title, that title is what fixes this
        // view's accelerator, Ctrl+2: "Programs" sorts after "Base Graph".
        _registry.Register(DoctrineId, "Programs", ZoneKind.Focus, () => new ProgramsFocus());

        // Panels.
        _registry.Register(EnergyBudgetId, "Energy Budget", ZoneKind.Panel, () => new EnergyBudgetPanel());
        _registry.Register(EventLogId, "Event Log", ZoneKind.Panel, () => new EventLogPanel());
        _registry.Register(FacilityInspectorId, "Facility Inspector", ZoneKind.Panel, () => new FacilityInspectorPanel());

        // The console's default (mission monitor spec, Decision 1). The event log stays registered
        // beside it, so a saved layout that chose the log keeps it and nothing rewrites that file.
        _registry.Register(MissionMonitorId, "Missions", ZoneKind.Panel, () => new MissionMonitorPanel());

        _actions.FocusOrder = _registry.OfKind(ZoneKind.Focus).Select(d => d.Id).ToList();
    }

    /// <summary>
    /// The whole command table, built once. Each handler is a lambda or a method of something that
    /// already exists, and runs only when its command does, by which time the tree it reaches for
    /// (the zones, the rail, the context) has been built.
    /// </summary>
    private ShellActions WireActions() => new()
    {
        FocusRequested = id => _layout.Focus(id),
        PauseToggled = _driver.TogglePause,

        // Not while the settings menu is up: a jump would replace the world under a menu nobody has closed.
        PresenterRequested = command =>
        {
            if (!_actions.Modals.IsOpen(ModalLayer.Settings))
            {
                _demo?.Handle(command);
            }
        },
        SkipRequested = () => _skip.Request(),
        Execute = _driver.Execute,
        // Parks the facility on the context, then invokes FocusRequested (above) rather than
        // repeating its layout persistence and rail highlighting here.
        ProgramRequested = facility =>
        {
            _context.Parked.Park(new PendingProgram(facility, null));
            _actions.FocusRequested(DoctrineId);
        },
        BotProgramRequested = purpose =>
        {
            _context.Parked.Park(new PendingProgram(null, purpose));
            _actions.FocusRequested(DoctrineId);
        },
        // Buttons stay focusable so Tab traversal works, which means a focused Button consumes
        // Space before _UnhandledInput sees it. Escape drops focus and hands the accelerators back.
        FocusReleased = () => GetViewport().GuiReleaseFocus(),
        SpeedUpRequested = _driver.SpeedUp,
        SpeedDownRequested = _driver.SpeedDown,
        InspectorToggled = () => _layout.ToggleInspector(),
        ConsoleToggled = () => _layout.ToggleConsole(),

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

        GoToLaunchPadRequested = () =>
        {
            if (_lastSnapshot is not { } snapshot
                || LaunchPadChoice.For(snapshot, LaunchPads.Of(snapshot)) is not { } pad)
            {
                return;
            }

            PointAt(new GraphSelection(GraphNodeKind.Executor, pad.Value));
        },

        GoToCentralComputingRequested = () =>
        {
            if (_lastSnapshot?.Computer is not null)
            {
                PointAt(new GraphSelection(GraphNodeKind.Computing, ComputingServices.NodeId));
            }
        },

        LaunchRequested = OpenLaunch,
        SimulationRequested = OpenSimulation,

        // It ends what is on screen and sends nothing: the kernel is told where every other way out is.
        SimulationClosed = () =>
        {
            if (_launch is { IsSimulation: true } setup)
            {
                setup.Close();
            }

            // Only a simulation's: the replay of a real trip stands in the same place and is none of the computer's.
            if (_context.Parked.Find<MissionMonitorModel>() is { Simulation: not null } monitor)
            {
                monitor.CloseReplay();
            }
        },

        MissionRequested = mission =>
        {
            _layout.OpenConsoleOn(MissionMonitorId);
            (_console.Current as MissionMonitorPanel)?.Open(mission);
        },

        // The menu is modal, so the accelerators are held for as long as it is up: Space
        // must not pause a simulation the player cannot see while they are setting a volume.
        SettingsRequested = () =>
        {
            if (!_actions.Modals.MayOpen(ModalLayer.Settings))
            {
                return;
            }

            var keys = _actions.Modals.Open(ModalLayer.Settings);
            SettingsOverlay.Open(this).Closed += keys.Dispose;
        },

        SideLent = panel => _layout.Lend(panel),
        SideReclaimed = () => _layout.Reclaim(),

        // Unconditionally, on every selection. The player clicked a node to see its detail, and a
        // rule that only sometimes showed it would be worse than one that always does.
        InspectRequested = () => _layout.OpenInspector(),
    };

    /// <summary>
    /// Shows the player one card of the base graph: the graph focused, the card framed and selected with its halo, and the
    /// inspector open on it. Every command that points at a card goes through here, because the order matters and is easy to lose.
    /// The frame is parked first so a graph mounted by the focus change finds it. The selection is made after the focus change,
    /// when a mounted graph has built its cards from the snapshot Zone.Show hands it, so the halo pulses: a selection made before
    /// then would be drawn settled, as a restored one is. Selecting what is already selected is cleared first, because a card
    /// pulses only on a change and the player was just pointed here.
    /// </summary>
    private void PointAt(GraphSelection selection)
    {
        _context.Parked.Park(new PendingGraphFrame(selection));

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
    }

    private void BuildTree(LayoutState opening, bool ownLayout)
    {
        AddChild(BuildBackdrop());

        var column = new VBoxContainer();
        column.SetAnchorsPreset(LayoutPreset.FullRect);
        column.AddThemeConstantOverride("separation", 0);
        AddChild(column);
        _chrome = column;
        _actions.Modals.Changed += KeepTheKeysOffTheChrome;

        column.AddChild(BuildMenuBar());

        var rail = new Rail(_registry, _actions) { Name = "Rail" };
        column.AddChild(rail);

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 0);
        column.AddChild(body);

        var inspectorSplit = new HSplitContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddChild(inspectorSplit);

        // Horizontal ExpandFill here is load-bearing: within inspectorSplit, whichever child
        // carries the expand flag is the one that absorbs surplus window width. This is the
        // first child, so it (centre + console, stacked inside it) grows and the inspector does
        // not — see the SizeFlagsHorizontal reset below.
        _consoleSplit = new VSplitContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        inspectorSplit.AddChild(_consoleSplit);

        _centre = new Zone(ZoneKind.Focus, _registry, _context, showPicker: false) { Name = "CentreZone" };
        _consoleSplit.AddChild(_centre);

        _console = new Zone(ZoneKind.Panel, _registry, _context) { Name = "ConsoleZone" };
        _console.CustomMinimumSize = new Vector2(0, 120);
        _consoleSplit.AddChild(_console);

        // The side column: the inspector zone, and under it a slot the demo's objective tracker
        // reserves its height in (DemoOverlay.PlaceTracker). The slot is empty and of no height
        // outside a demo, so the column is then the inspector zone exactly. The tracker stood over
        // the centre view's top-right corner before, which is the base graph's empty corner but
        // Robotics' header and the Programs screen's first controls.
        var side = new VBoxContainer { Name = "SideColumn" };
        side.AddThemeConstantOverride("separation", 0);
        side.CustomMinimumSize = new Vector2(InspectorWidth, 0);
        inspectorSplit.AddChild(side);

        // The column keeps a fixed minimum instead of competing for surplus width: within the split
        // the centre takes the rest. The zone inside it claims ExpandFill on both axes in its
        // _Ready, which is right here: it fills the column above the slot.
        side.SizeFlagsHorizontal = SizeFlags.Fill;

        _inspector = new Zone(ZoneKind.Panel, _registry, _context) { Name = "InspectorZone" };
        side.AddChild(_inspector);

        _trackerSlot = new Control { Name = "TrackerSlot", MouseFilter = MouseFilterEnum.Ignore };
        side.AddChild(_trackerSlot);

        // Inset from the window's edges, where its first and last words stood flush against the glass.
        var foot = new MarginContainer();
        foot.AddThemeConstantOverride("margin_left", ShellPalette.SpaceLg);
        foot.AddThemeConstantOverride("margin_right", ShellPalette.SpaceLg);
        _statusBar = new StatusBar(_driver, _actions, () => _context.Verbose, () => _skip.State) { Name = "StatusBar" };
        foot.AddChild(_statusBar);
        column.AddChild(foot);

        _layout = new LayoutController(
            opening, ownLayout, rail, _centre, _inspector, _console, side, inspectorSplit, _consoleSplit);
    }

    /// <summary>
    /// The backdrop stack: a flat floor, the nebula over it, a scrim over that. The floor stays
    /// underneath so a missing texture degrades to the old flat fill instead of to bare viewport,
    /// and so the scrim has something opaque to darken towards.
    /// </summary>
    private Control BuildBackdrop()
    {
        var backdrop = Layer(new Control { Name = "Backdrop" });
        backdrop.AddChild(Layer(new ColorRect { Color = ShellPalette.BgBase }));

        if (ShellBackdrop.Texture is not { } texture)
        {
            return backdrop;
        }

        // KeepAspectCovered crops instead of letterboxing, so the image fills every window aspect.
        // IgnoreSize stops the 2516x1664 source from claiming a minimum size larger than the window.
        // FrostPane's shader reproduces this same fit, so the two must change together.
        var image = Layer(new TextureRect
        {
            Texture = texture,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        });
        backdrop.AddChild(image);

        var scrim = Layer(new ColorRect { Color = ShellPalette.BgScrim });
        backdrop.AddChild(scrim);

        // Kept rather than rebuilt, so the setting is a visibility flip and not a reload of a
        // 2516x1664 texture every time the player tries it. The floor beneath them is what the
        // shell falls back to, which is the same thing a missing image already falls back to.
        _nebula = [image, scrim];
        ApplyBackdropVisibility();

        return backdrop;
    }

    /// <summary>A layer of the backdrop: as large as what it stands in, and no stop to the mouse.</summary>
    private static T Layer<T>(T layer) where T : Control
    {
        layer.MouseFilter = MouseFilterEnum.Ignore;
        layer.SetAnchorsPreset(LayoutPreset.FullRect);
        return layer;
    }

    private void OnSettingsChanged(SettingsState state) => ApplyBackdropVisibility();

    private void ApplyBackdropVisibility()
    {
        foreach (var layer in _nebula)
        {
            layer.Visible = Settings.Current.Graphics.Backdrop;
        }
    }

    /// <summary>
    /// The intro of the scenario this shell is running, or null when it has none. Read off the
    /// context, whose scenario is the one the start screen launched, since the shell has no load of a save yet; once it
    /// has, the context must hold the loaded world's, or a loaded Introduction would lose its menu entry.
    /// </summary>
    private ScenarioIntro? RunningIntro => _context.Scenario.Intro;

    /// <summary>
    /// Opens the running scenario's intro over the base graph
    /// (<c>2026-12-12-projection-panel-and-campaign-intro-design.md</c>, Decision 14). The overview
    /// is shown first, because the story ends on the vessel behind the glass. Time is paused, and
    /// not resumed on close, and the accelerators are held until it goes. Under reduce motion it
    /// opens whole, at either pace.
    /// </summary>
    private void OpenIntro(GlassPace pace)
    {
        if (!_actions.Modals.MayOpen(ModalLayer.Plate) || RunningIntro is not { } intro)
        {
            return;
        }

        if (_layout.ActiveFocus != OverviewId)
        {
            _actions.FocusRequested(OverviewId);
        }

        _driver.Pause();
        var keys = _actions.Modals.Open(ModalLayer.Plate);

        var overlay = new CampaignIntro(intro, _centre, pace, Settings.Current.Graphics.ReduceMotion);
        overlay.Closed += keys.Dispose;
        AddChild(overlay);
    }

    /// <summary>
    /// Opens the lawyer's plate (<see cref="StoryChats.Lawyer"/>) on the campaign intro's glass over
    /// the centre view, paused and with the keys held, as <see cref="OpenIntro"/> is, and with GO TO
    /// LAUNCH PAD beside CONTINUE. It opens over nothing, a briefing included: it is news, and nothing it tells is urgent.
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
        if (_actions.Modals.Any)
        {
            return;
        }

        _driver.Pause();
        var keys = _actions.Modals.Open(ModalLayer.Plate);

        var overlay = new CampaignIntro(
            StoryChats.Lawyer,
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
            if (record && _actions.Execute(new RecordStoryFlag(LawyerRequest.Flag)) is CommandRefused refused)
            {
                GD.PushWarning($"The lawyer's request was not recorded: {refused.Reason}");
            }

            keys.Dispose();
            if (commanded)
            {
                _actions.GoToLaunchPadRequested();
            }
        };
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
        if (!_actions.Modals.MayOpen(ModalLayer.Launch) || _lastSnapshot is not { } snapshot)
        {
            return;
        }

        // A pad, first: the composer is built over a Launch Pad, and handed any other executor it
        // would plan a launch from a factory.
        if (snapshot.Executor(pad) is not { Built: true, Type: FacilityType.MissionDock }
            || PadMissions.For(snapshot, pad).UnderWay is not null)
        {
            return;
        }

        ShowLaunch(new LaunchComposer(_context.Catalog, snapshot, pad), snapshot);
    }

    /// <summary>Puts the launch holoscreen up over <paramref name="setup"/>, with the accelerators held until it closes.</summary>
    private LaunchHoloscreen ShowLaunch(ILaunchSetup setup, WorldSnapshot snapshot)
    {
        var keys = _actions.Modals.Open(ModalLayer.Launch);
        var screen = new LaunchHoloscreen(_context, setup, _consoleSplit, Settings.Current.Graphics.ReduceMotion);
        screen.Closed += () =>
        {
            _launch = null;
            keys.Dispose();
        };
        _launch = screen;
        AddChild(screen);
        screen.Deliver(snapshot);
        return screen;
    }

    /// <summary>
    /// Opens the simulation's setup (trip simulation spec, Decisions 7, 11 and 12): the launch holoscreen over a
    /// <see cref="SimulationComposer"/>, on the field of <paramref name="trip"/> or, with null, as the player last left
    /// it. No pad is asked and no craft need be home. Nothing happens while another modal surface is up, or for a trip
    /// that offers no field, or before any does: the doors are disabled then, and this is the net.
    /// <para>
    /// It stands where a launch's screen does and is held in the same field, so whatever closes a launch's screen with
    /// its world (a presenter's jump) closes this one, and the two can never both be up. What the player set is parked
    /// (<see cref="SimulationSetup"/>) and goes with the world.
    /// </para>
    /// <para>
    /// RUN SIMULATION closes it and plays the trip in the Missions panel, opening the console on that panel as a trip's
    /// link in the log does.
    /// </para>
    /// <para>
    /// The kernel is told that a simulation is open unless one already is (micro-cores spec, Decision 6), and nothing opens when it
    /// refuses. The buttons are off while it would, so a refusal is a link pressed in the frame its micro-cores went.
    /// </para>
    /// </summary>
    private void OpenSimulation(MissionId? trip)
    {
        if (!_actions.Modals.MayOpen(ModalLayer.Launch) || _lastSnapshot is not { } snapshot)
        {
            return;
        }

        var catalog = _context.Catalog;
        if (trip is { } asked ? PastFields.Of(asked, snapshot, catalog) is null : PastFields.Of(snapshot, catalog).Count == 0)
        {
            return;
        }

        // Asked of the driver and not of the snapshot last delivered, which a command this frame may have left behind.
        if (_driver.Snapshot.Computer is not { SimulationOpen: true } && _actions.Execute(new OpenSimulation()) is CommandRefused)
        {
            return;
        }

        var screen = ShowLaunch(
            new SimulationComposer(catalog, snapshot, _context.Parked.Get<SimulationSetup>(), trip), snapshot);
        screen.Simulated += flown =>
        {
            screen.Close();
            _layout.OpenConsoleOn(MissionMonitorId);
            (_console.Current as MissionMonitorPanel)?.OpenSimulation(flown);
        };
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

        var vessel = Menu("Vessel");

        // Built afresh each time the menu opens, because an entry can appear mid-campaign: the
        // lawyer's request is offered once the world holds its flag, which a menu built once with
        // the shell would never show.
        void Fill()
        {
            var popup = vessel.GetPopup();
            popup.Clear();
            popup.AddItem("Settings…", 0);

            // Only while the running scenario has an intro: an entry that opened nothing would read
            // as broken, and Sandbox has none.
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
            var debug = Menu("Debug");
            debug.GetPopup().AddItem("Advance 1 tick", 2);
            debug.GetPopup().AddItem("Advance 1 hour", 0);
            debug.GetPopup().AddItem("Go to launch pad", 1);

            // One tick at a time is a developer's reading of the kernel and stands here, not among the player's speeds
            // (skip spec, Decision 7). One tick is one simulated second, so an hour is Units.TicksPerHour, not 60, which
            // is a minute. Both advance whether or not the clock is paused.
            debug.GetPopup().IdPressed += id =>
            {
                switch (id)
                {
                    case 1:
                        _actions.GoToLaunchPadRequested();
                        break;
                    case 2:
                        _driver.AdvanceTicks(1);
                        break;
                    default:
                        _driver.AdvanceTicks(Units.TicksPerHour);
                        break;
                }
            };
            bar.AddChild(debug);
        }

        return bar;
    }

    /// <summary>
    /// A button of the menu bar. The chevron marks it as a thing that opens a menu, which is what separates it from the
    /// focus buttons on the rail beneath.
    /// </summary>
    private static MenuButton Menu(string text) =>
        new() { Text = text, Icon = IconSlot.Load("control", "chevron_down") };
}
