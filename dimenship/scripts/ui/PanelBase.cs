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
    protected PanelBase(Color? glass = null)
    {
        // Constructed here, not in _Ready: every subclass overrides _Ready to build its contents
        // and none call base, and the pane has to be child zero so it draws beneath everything
        // they add. Null material means the backdrop asset is missing — the panel then just shows
        // the theme's flat fill.
        if (ShellBackdrop.CreateFrostMaterial(glass) is { } frost)
        {
            AddChild(new FrostPane(this) { Name = "FrostPane", Material = frost });
        }
    }

    /// <summary>
    /// Takes this panel's own glass away, for a panel hosted inside another rather than in a zone
    /// (the event log as the Missions panel's events feed). The host is already a frosted pane: a
    /// second frost samples the same backdrop for no depth, and a second chrome insets the log by a
    /// margin and darkens it by a fill the console's own log does not have. Called before the panel
    /// enters the tree.
    /// </summary>
    public void Embed()
    {
        if (GetNodeOrNull("FrostPane") is { } frost)
        {
            RemoveChild(frost);
            frost.QueueFree();
        }

        AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
    }

    public abstract PanelId Id { get; }

    public abstract string Title { get; }

    /// <summary>Called once, after the node enters the tree and before the first snapshot.</summary>
    public virtual void OnMount(ShellContext context)
    {
    }

    /// <summary>Called only when the snapshot has actually changed.</summary>
    public abstract void OnSnapshot(WorldSnapshot snapshot);

    public virtual void OnUnmount()
    {
    }
}
