using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The briefing's glass as it rises (publisher demo D3): a pane tilted back, coming up off the
/// bottom edge and swinging upright onto the panel's place, drawn as the trapezoid
/// <see cref="GlassMotion.Slab"/> answers. It is shown only while the panel rises; once the glass
/// has settled the panel itself is there, in the same rect, and the slab is hidden.
/// <para>
/// A drawn stand-in rather than the panel tilted, because only glass moves: the panel's content
/// appears once the glass has settled, so there is nothing on the glass to carry while it rises.
/// Rendering the real panel into a viewport and skewing that would starve the frost, which samples
/// against <c>SCREEN_UV</c> and inside a second viewport samples nothing, and a Control cannot be
/// given a perspective transform at all.
/// </para>
/// <para>
/// Drawn in three layers, as a pane is: the <see cref="ShellPalette.BgPanel"/> fill, the frost over
/// it, and the <see cref="ShellPalette.ProjectionGuide"/> edge over both. The fill is what shows
/// when the frost is missing or switched off, exactly as a pane's stylebox does under its
/// <see cref="FrostPane"/>; the edge goes over the frost because the frost shader writes its own
/// colour, and an edge beneath it would be painted out. It ignores the mouse: the scrim behind it
/// already takes every click, and the overlay spends any click during a rise on finishing it.
/// </para>
/// </summary>
public sealed partial class GlassSlab : Control
{
    /// <summary>The edge's width, in pixels: the panel's own border is a hairline, and a hairline on a moving trapezoid shimmers.</summary>
    private const float EdgeWidth = 2f;

    private readonly Node2D? _frost;
    private readonly Node2D _edge;

    /// <summary>The trapezoid's corners in this control's space, reused frame to frame. All at the origin until the first draw, which is why the slab starts hidden.</summary>
    private readonly Vector2[] _corners = new Vector2[4];

    /// <summary>The corners closed back onto the first, for the edge's polyline.</summary>
    private readonly Vector2[] _outline = new Vector2[5];

    public GlassSlab()
    {
        Name = "GlassSlab";
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;

        // Plain Node2Ds drawn through their draw signal, not subclasses: each is one polygon, and
        // a Node2D is left out of every layout pass, so it covers exactly what it is told to.
        if (ShellBackdrop.CreateFrostMaterial() is { } frost)
        {
            var pane = new Node2D { Name = "Frost", Material = frost };

            // White, because what lands on screen is the shader's output under this fill's alpha.
            pane.Draw += () => pane.DrawColoredPolygon(_corners, Colors.White);
            AddChild(pane);
            _frost = pane;
        }

        _edge = new Node2D { Name = "Edge" };
        _edge.Draw += () => _edge.DrawPolyline(_outline, ShellPalette.ProjectionGuide, EdgeWidth, antialiased: true);
        AddChild(_edge);
    }

    public override void _Ready() => SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    /// <summary>
    /// The frost answers the setting for itself, as a <see cref="FrostPane"/> does, and for the
    /// same reason subscribes on entering the tree rather than once in <c>_Ready</c>.
    /// </summary>
    public override void _EnterTree()
    {
        Settings.Changed += OnSettingsChanged;
        ApplyFrost();
    }

    public override void _ExitTree() => Settings.Changed -= OnSettingsChanged;

    /// <summary>
    /// Draws the glass rising onto <paramref name="target"/> (in this control's space), its bottom
    /// edge starting <paramref name="drop"/> below its place, <paramref name="risePermille"/> of the
    /// way up. Hidden at 1000, which is every stage after the rise, and while the target has no
    /// size yet: a panel bound this frame is laid out next frame, and a trapezoid of no area is a
    /// polygon Godot refuses to triangulate, with an error in the log for every frame it is asked.
    /// <para>
    /// It hides the inherited draw signal's name on purpose: this is the call the overlay makes
    /// every frame of a rise, and the name says what it does. Nothing subscribes to this node's
    /// own draw signal; its layers subscribe to theirs.
    /// </para>
    /// </summary>
    public new void Draw(Rect2 target, float drop, int risePermille)
    {
        var shown = risePermille < 1000 && target.Size.X > 1f && target.Size.Y > 1f;
        DemoOverlay.SetShown(this, shown);

        if (!shown)
        {
            return;
        }

        var corners = GlassMotion.Slab(
            (target.Position.X, target.Position.Y, target.Size.X, target.Size.Y), drop, risePermille);

        for (var i = 0; i < _corners.Length; i++)
        {
            _corners[i] = new Vector2(corners[i].X, corners[i].Y);
            _outline[i] = _corners[i];
        }

        _outline[^1] = _corners[0];

        // Each layer is its own canvas item, and a redraw queued on this one reaches neither child.
        QueueRedraw();
        _frost?.QueueRedraw();
        _edge.QueueRedraw();
    }

    public override void _Draw() => DrawColoredPolygon(_corners, ShellPalette.BgPanel);

    private void OnSettingsChanged(SettingsState state) => ApplyFrost();

    /// <summary>
    /// The frost is a blur of the backdrop, so with the backdrop or frosted panels switched off the
    /// slab is its flat fill, as every pane in the shell then is.
    /// </summary>
    private void ApplyFrost()
    {
        if (_frost is null)
        {
            return;
        }

        var graphics = Settings.Current.Graphics;
        _frost.Visible = graphics.Backdrop && graphics.FrostedPanels;
    }
}
