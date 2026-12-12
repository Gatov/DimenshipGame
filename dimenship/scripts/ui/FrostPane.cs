using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Draws the frosted fill for one or more host controls.
///
/// A Node2D rather than a Control on purpose: containers lay out every Control child — a panel's
/// children inset by the stylebox content margins, a rail's stacked into the column — whereas a
/// Node2D is left out of that pass entirely and can cover its hosts exactly. Draw order is tree
/// order, so the pane must sit ahead of whatever it frosts: child zero of a panel, ahead of the
/// buttons in a rail.
/// </summary>
public sealed partial class FrostPane : Node2D
{
    private readonly Control[] _hosts;

    private StyleBoxFlat _shape = null!;

    public FrostPane(params Control[] hosts) => _hosts = hosts;

    /// <summary>
    /// The corner radius of the chrome this pane frosts. It has to match, because a plain
    /// <c>DrawRect</c> squares the corners and leaves four opaque corners protruding past a
    /// rounded border, while a radius larger than the host's pulls the fill inside its own border
    /// and shows the backdrop through the gap. Panes are <see cref="ShellPalette.RadiusLg"/>;
    /// the rail frosts buttons, which are <see cref="ShellPalette.RadiusMd"/>.
    /// </summary>
    public int Radius { get; init; } = ShellPalette.RadiusLg;

    public override void _Ready()
    {
        // White, because what lands on screen is the shader's output modulated by this fill.
        _shape = new StyleBoxFlat { BgColor = Colors.White };
        _shape.SetCornerRadiusAll(Radius);

        // ItemRectChanged, not Resized: a rail button that keeps its size but slides up the column
        // still needs the pane redrawn under its new position.
        foreach (var host in _hosts)
        {
            host.ItemRectChanged += QueueRedraw;
        }
    }

    /// <summary>
    /// Each pane answers the frost setting for itself rather than being switched off by a walk of
    /// the tree, so a panel mounted after the player changed it is already right.
    /// <para>
    /// Subscribed here rather than in <c>_Ready</c>, which runs once: a node removed and re-added
    /// would unsubscribe on the way out and never come back, and the pane would be stuck at
    /// whatever the setting was when it first appeared.
    /// </para>
    /// </summary>
    public override void _EnterTree()
    {
        Settings.Changed += OnSettingsChanged;
        ApplyVisibility();
    }

    public override void _ExitTree() => Settings.Changed -= OnSettingsChanged;

    private void OnSettingsChanged(SettingsState state) => ApplyVisibility();

    /// <summary>
    /// The frost is a blur of the backdrop, so with no backdrop there is nothing to blur — the
    /// shader would sample an image the player has turned off and the panes would be the only
    /// place the nebula still showed.
    /// </summary>
    private void ApplyVisibility() => Visible = Frosted;

    /// <summary>
    /// Whether frost is drawn at all under the current settings. Every frosted surface asks this,
    /// the panes and the demo's rising glass alike, so a setting added to the rule reaches them all.
    /// </summary>
    public static bool Frosted
    {
        get
        {
            var graphics = Settings.Current.Graphics;
            return graphics.Backdrop && graphics.FrostedPanels;
        }
    }

    public override void _Draw()
    {
        // Hosts are not necessarily in this node's coordinate space — a panel's pane is its own
        // child, a rail's pane is a sibling of the buttons — so go through global space.
        var toLocal = GetGlobalTransform().AffineInverse();

        foreach (var host in _hosts)
        {
            // Grow(-1) insets by the stylebox's 1px border so the hairline survives. Panels have
            // no other stake in the pane's position: the shader picks its sample from SCREEN_UV,
            // so a pane that moves re-samples on its own.
            var rect = host.GetGlobalRect().Grow(-1);
            if (rect.Size.X <= 0 || rect.Size.Y <= 0)
            {
                continue;
            }

            // DrawStyleBox rather than DrawRect: it issues its primitives on this same canvas
            // item, so the frost material still applies, and it can round the corners.
            DrawStyleBox(_shape, new Rect2(toLocal * rect.Position, rect.Size));
        }
    }
}
