using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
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

    private static readonly LayoutState Defaults =
        new(OverviewId, EnergyBudgetId, EventLogId, 900, 320, false, false);

    private readonly PanelRegistry _registry = new();
    private ShellActions _actions = null!;

    private SimulationDriver _driver = null!;
    private ShellContext _context = null!;
    private Rail _rail = null!;
    private Zone _centre = null!;
    private Zone _inspector = null!;
    private Zone _console = null!;
    private HSplitContainer _inspectorSplit = null!;
    private VSplitContainer _consoleSplit = null!;

    private LayoutState _layout = Defaults;
    private WorldSnapshot? _lastSnapshot;
    private Control? _backdropImage;
    private Control? _backdropScrim;
    private SettingsOverlay? _settings;
    private ProjectionPanel? _projection;

    /// <summary>
    /// Set when this shell was opened on a new game of a scenario with an intro, and cleared when
    /// the intro opens. The intro waits for the first frame on which the centre zone has a size,
    /// because it rises out of that zone and <c>_Ready</c> runs before any layout.
    /// </summary>
    private bool _introPending;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        Theme = ShellTheme.Build();

        // The engine starts on the values in project.godot, and the shell can be the first scene
        // a session sees when it is launched straight into a world.
        Settings.ApplyTo(GetTree());
        Settings.Changed += OnSettingsChanged;

        _driver = new SimulationDriver { Name = "SimulationDriver" };
        AddChild(_driver);

        _actions = WireActions();
        _context = new ShellContext(_actions)
        {
            ComposeDraft = _driver.Draft,
            AdjustDraft = _driver.Adjust,
            TickPhase = () => _driver.TickPhase,
        };

        RegisterPanels();

        _layout = LayoutStore.Load(_registry.Descriptors, Defaults).State;

        BuildTree();
        ApplyLayout();

        _introPending = ShellLaunch.TakeIntro();
    }

    public override void _UnhandledInput(InputEvent @event) => _actions.Handle(@event);

    public override void _ExitTree() => Settings.Changed -= OnSettingsChanged;

    public override void _Process(double delta)
    {
        if (_introPending && _centre.Size.X > 0)
        {
            _introPending = false;
            OpenIntro(ProjectionVariant.Full);
        }

        // Snapshots are replaced wholesale rather than mutated, so reference inequality is an
        // exact change test — no dirty flags, no per-field comparison.
        var snapshot = _driver.Snapshot;
        if (ReferenceEquals(snapshot, _lastSnapshot))
        {
            return;
        }

        _lastSnapshot = snapshot;
        _centre.Deliver(snapshot);
        _inspector.Deliver(snapshot);
        _console.Deliver(snapshot);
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

        // A concept mock, not the programming system: it authors rule cards and nothing executes
        // them. Its identifier stays "doctrine" so a saved layout keeps working, but its title
        // does not, and because FocusOrder below sorts by title, that title is what fixes this
        // view's accelerator: "Programs" sorts after "Operations" (below), keeping this view at
        // Ctrl+3.
        _registry.Register(
            new PanelDescriptor(
                DoctrineId,
                "Programs",
                ZoneKind.Focus,
                "Concept preview: programs written here do not run on the vessel, and edits last only until you leave the view."),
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
        StepRequested = _driver.Step,
        Execute = _driver.Execute,
        PlanApproved = draft =>
        {
            var result = _driver.Approve(draft);
            if (result is PlanApprovalCommitted { Plan: var plan }
                && _driver.Execute(new CommitPlan(plan)) is CommandRefused refused)
            {
                // The world moved between approval and commit in a way the plan cannot survive.
                // The composer reads a refusal as "not committed", which is the truth.
                GD.PushWarning($"Plan not committed: {refused.Reason}");
                return new PlanApprovalRefused(refused.Issues);
            }

            return result;
        },
        // Parks the target on the context, then invokes FocusRequested (above) rather than
        // repeating its layout persistence and rail highlighting here.
        OperationsRequested = target =>
        {
            _context.PendingOperationsTarget = target;
            _actions.FocusRequested(ProcessesId);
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
        },

        IntroRequested = () => OpenIntro(ProjectionVariant.Short),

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
                _actions.Suspended = false;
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

        _inspector = new Zone(ZoneKind.Panel, _registry, _context) { Name = "InspectorZone" };
        _inspector.CustomMinimumSize = new Vector2(240, 0);
        _inspectorSplit.AddChild(_inspector);
        // Zone._Ready runs synchronously during AddChild and unconditionally claims ExpandFill on
        // both axes. That is correct for the centre and console zones but wrong for the inspector,
        // which must keep a fixed minimum instead of competing for surplus width, so it is reset
        // here, after the child has entered the tree and _Ready has already run.
        _inspector.SizeFlagsHorizontal = SizeFlags.Fill;

        column.AddChild(new StatusBar(_driver, _actions) { Name = "StatusBar" });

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
        };
        _consoleSplit.DragEnded += Persist;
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

    /// <summary>The intro of the scenario this shell is running, or null when it has none.</summary>
    private static ScenarioIntro? RunningIntro => (ShellLaunch.Scenario ?? ShellContent.DefaultVessel).Intro;

    /// <summary>
    /// Opens the running scenario's intro over the base graph, rising from the bottom of the centre
    /// zone (<c>2026-12-12-projection-panel-and-campaign-intro-design.md</c>, Decision 14). The
    /// overview is shown first, because the intro talks about the vessel behind it. Time is paused
    /// and the accelerators held until the fold begins. Under reduce motion every opening fades.
    /// </summary>
    private void OpenIntro(ProjectionVariant variant)
    {
        if (_projection is not null || _settings is not null || RunningIntro is not { } intro)
        {
            return;
        }

        if (_layout.ActiveFocus != OverviewId)
        {
            _actions.FocusRequested(OverviewId);
        }

        _driver.Pause();
        _actions.Suspended = true;

        var centre = _centre.GetGlobalRect();
        var origin = new Rect2(centre.GetCenter().X - IntroOriginWidth / 2, centre.End.Y - ShellPalette.Space2Xl, IntroOriginWidth, ShellPalette.SpaceSm);
        _projection = CampaignIntro.Open(
            this,
            intro,
            origin,
            Settings.Current.Graphics.ReduceMotion ? ProjectionVariant.Reduced : variant);
        _projection.Released += () => _actions.Suspended = false;
        _projection.Closed += () => _projection = null;
    }

    /// <summary>The strip at the foot of the centre zone the intro rises out of.</summary>
    private const float IntroOriginWidth = 160f;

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
        if (RunningIntro is not null)
        {
            vessel.GetPopup().AddItem("Introduction", 3);
        }

        vessel.GetPopup().AddItem("Settings…", 0);
        vessel.GetPopup().AddSeparator();
        vessel.GetPopup().AddItem("Return to start screen", 1);
        vessel.GetPopup().AddItem("Quit", 2);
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

            // One tick is one simulated second, so an hour is Units.TicksPerHour — not 60, which
            // is a minute, and not a Step() loop, which no-ops unless the sim is paused.
            debug.GetPopup().IdPressed += _ => _driver.AdvanceTicks(Units.TicksPerHour);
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
        _inspector.Visible = !_layout.InspectorCollapsed;
        _console.Visible = !_layout.ConsoleCollapsed;
    }

    private void Persist() => LayoutStore.Save(_layout);
}
