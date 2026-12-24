using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Which panel each zone shows, which zones are open and where the splits stand, and the saving of it. Everything that
/// changes one of those goes through here, so none can change without being saved, and a rehearsal's or a presenter's
/// layout is never written over the player's.
/// </summary>
public sealed class LayoutController
{
    /// <summary>
    /// The layout a player without a saved one opens on, and the one the demo and a rehearsal always
    /// use. The side panel opens on the inspector, whose ORDERS tell a new player where to make something
    /// (facility queues spec, Decision 4). The console opens on the Missions panel, about 250 pixels tall at 1536x864: a wide
    /// scene's slice any thinner is too thin to read (mission monitor spec, Decision 3).
    /// The offset is the split container's own measure (from the middle, both zones expanding), so it
    /// was set by measuring the console on screen and not by working it out. A saved layout keeps its
    /// own height and panel.
    /// </summary>
    public static readonly LayoutState Defaults =
        new(ShellRoot.OverviewId, ShellRoot.FacilityInspectorId, ShellRoot.MissionMonitorId, 900, 196, false, false);

    private readonly Rail _rail;
    private readonly Zone _centre;
    private readonly Zone _inspector;
    private readonly Zone _console;
    private readonly Control _side;
    private readonly HSplitContainer _inspectorSplit;
    private readonly VSplitContainer _consoleSplit;
    private readonly bool _own;

    private LayoutState _state;

    /// <summary>
    /// Whether the side column shows while a centre view has lent it a panel (<see cref="ShellActions.SideLent"/>),
    /// or null while nothing is lent. Kept apart from <see cref="LayoutState.InspectorCollapsed"/> so a
    /// panel the player needs to compose in opens even over a collapsed zone, and the collapse the
    /// player chose is still there when they leave, whatever was persisted in between.
    /// </summary>
    private bool? _lentSideVisible;

    /// <param name="opening">The layout to open on, shown by <see cref="Apply"/>.</param>
    /// <param name="own">
    /// Whether the layout is the player's, saved to <c>user://layout.json</c> as it changes. False saves nothing.
    /// </param>
    public LayoutController(
        LayoutState opening,
        bool own,
        Rail rail,
        Zone centre,
        Zone inspector,
        Zone console,
        Control side,
        HSplitContainer inspectorSplit,
        VSplitContainer consoleSplit)
    {
        _state = opening;
        _own = own;
        _rail = rail;
        _centre = centre;
        _inspector = inspector;
        _console = console;
        _side = side;
        _inspectorSplit = inspectorSplit;
        _consoleSplit = consoleSplit;

        _inspector.PanelChosen += id =>
        {
            _state = _state with { InspectorPanel = id };
            _inspector.Show(id);
            Persist();
        };
        _console.PanelChosen += id =>
        {
            _state = _state with { ConsolePanel = id };
            _console.Show(id);
            Persist();
        };
        // Dragged fires per mouse-motion frame for the whole duration of a drag; persisting on
        // every one of those would mean a disk write per frame. Update the in-memory layout live
        // so the split tracks the pointer, and defer the write to DragEnded, which fires once.
        _inspectorSplit.Dragged += offset =>
        {
            _state = _state with { InspectorSplitOffset = (int)offset };
        };
        _inspectorSplit.DragEnded += Persist;
        _consoleSplit.Dragged += offset =>
        {
            _state = _state with { ConsoleSplitOffset = (int)offset };
        };
        _consoleSplit.DragEnded += Persist;
    }

    /// <summary>The centre view showing.</summary>
    public PanelId ActiveFocus => _state.ActiveFocus;

    public void Focus(PanelId id)
    {
        _state = _state with { ActiveFocus = id };
        _centre.Show(id);
        _rail.SetActive(id);
        Persist();
    }

    public void ToggleInspector()
    {
        // While a view has lent the side zone its panel, the toggle hides and shows that panel
        // for this visit only: the saved preference belongs to the zone's own panel.
        if (_lentSideVisible is { } lent)
        {
            _lentSideVisible = !lent;
            ApplyZoneVisibility();
            return;
        }

        _state = _state with { InspectorCollapsed = !_state.InspectorCollapsed };
        ApplyZoneVisibility();
        Persist();
    }

    public void ToggleConsole()
    {
        _state = _state with { ConsoleCollapsed = !_state.ConsoleCollapsed };
        ApplyZoneVisibility();
        Persist();
    }

    /// <summary>Opens the console, if it is collapsed, on <paramref name="panel"/>.</summary>
    public void OpenConsoleOn(PanelId panel)
    {
        if (_console.CurrentId != panel)
        {
            _console.Show(panel);
        }

        _state = _state with { ConsolePanel = panel, ConsoleCollapsed = false };
        ApplyZoneVisibility();
        Persist();
    }

    /// <summary>Opens the side zone, if it is collapsed, on the inspector.</summary>
    public void OpenInspector()
    {
        if (_state.InspectorPanel != ShellRoot.FacilityInspectorId)
        {
            _state = _state with { InspectorPanel = ShellRoot.FacilityInspectorId };
            _inspector.Show(ShellRoot.FacilityInspectorId);
        }

        if (_state.InspectorCollapsed)
        {
            _state = _state with { InspectorCollapsed = false };
            ApplyZoneVisibility();
        }

        Persist();
    }

    /// <summary>A centre view puts its own panel in the side zone, open whatever the player had chosen.</summary>
    public void Lend(PanelBase panel)
    {
        _inspector.Lend(panel);
        _lentSideVisible = true;
        ApplyZoneVisibility();
    }

    public void Reclaim()
    {
        _inspector.Reclaim();
        _lentSideVisible = null;
        ApplyZoneVisibility();
    }

    public void Apply()
    {
        _centre.Show(_state.ActiveFocus);
        _inspector.Show(_state.InspectorPanel);
        _console.Show(_state.ConsolePanel);
        _rail.SetActive(_state.ActiveFocus);
        // SplitContainer.SplitOffset is obsolete in Godot 4.7; SplitOffsets is the replacement.
        // Both splits here have exactly two children, so a single-element array is equivalent.
        _inspectorSplit.SplitOffsets = new[] { _state.InspectorSplitOffset };
        _consoleSplit.SplitOffsets = new[] { _state.ConsoleSplitOffset };
        ApplyZoneVisibility();
    }

    private void ApplyZoneVisibility()
    {
        _side.Visible = _lentSideVisible ?? !_state.InspectorCollapsed;
        _console.Visible = !_state.ConsoleCollapsed;
    }

    /// <summary>
    /// Saves the layout, except in a rehearsal or a presenter's Campaign: both run on the presenter's
    /// own machine, and one that docked a panel there would change the layout a later game opens with.
    /// </summary>
    private void Persist()
    {
        if (!_own)
        {
            return;
        }

        LayoutStore.Save(_state);
    }
}
