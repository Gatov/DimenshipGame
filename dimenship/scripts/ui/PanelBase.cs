using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Every mountable surface in the shell, focus views included. A panel never reads the engine;
/// the shell hands it a snapshot. That symmetry is what lets a focus view be swapped into the
/// centre zone with no special-casing.
/// </summary>
public abstract partial class PanelBase : PanelContainer
{
    /// <param name="glass">
    /// The pane's glass, <see cref="ShellPalette.BgGlass"/> when omitted. A constructor argument
    /// rather than a virtual property, because the pane is built here and a virtual read from a
    /// base constructor runs before the subclass has initialised anything.
    /// </param>
    /// <param name="embedded">
    /// Whether the panel is hosted inside another rather than in a zone (the event log as the Missions
    /// panel's events feed), and so has no glass of its own. The host is already a frosted pane: a
    /// second frost samples the same backdrop for no depth, and a second chrome insets the panel by a
    /// margin and darkens it by a fill the zone's own panel does not have. Decided here, so an
    /// embedded panel never builds a frost only to take it away again.
    /// </param>
    protected PanelBase(Color? glass = null, bool embedded = false)
    {
        if (embedded)
        {
            AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
            return;
        }

        // Constructed here, not in _Ready: every subclass overrides _Ready to build its contents
        // and none call base, and the pane has to be child zero so it draws beneath everything
        // they add. Null material means the backdrop asset is missing — the panel then just shows
        // the theme's flat fill.
        if (ShellBackdrop.CreateFrostMaterial(glass) is { } frost)
        {
            AddChild(new FrostPane(this) { Name = "FrostPane", Material = frost });
        }
    }

    public abstract PanelId Id { get; }

    /// <summary>
    /// What a zone's heading says. <see cref="PanelRegistry.Create"/> gives a registered panel the title it is registered by, so the rail,
    /// the picker and the heading cannot name one panel two ways; one never registered (a lent panel, the fault surface) sets its own.
    /// </summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Called once, after the node enters the tree and before the first snapshot.</summary>
    public virtual void OnMount(ShellContext context)
    {
    }

    /// <summary>Called only when the snapshot has actually changed.</summary>
    public abstract void OnSnapshot(WorldSnapshot snapshot);

    public virtual void OnUnmount()
    {
    }

    /// <summary>
    /// The player selected something (the base graph, a card, the status bar), or cleared the
    /// selection. Called on the console's panel and the centre view's when the selection changes,
    /// so a panel that follows the selection can act on the click itself rather than inferring it
    /// from a snapshot delivered again unchanged. Does nothing by default.
    /// </summary>
    public virtual void OnSelectionChanged(GraphSelection? selection)
    {
    }
}
