using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The glass as it rises (publisher demo D3): a pane tilted back, swinging up from its emitter onto
/// the panel's place, drawn as the trapezoid <see cref="GlassMotion.Slab"/> answers. It is shown only
/// while the panel rises; once the glass has settled the panel itself is there, in the same rect, and
/// the slab is hidden.
/// <para>
/// A drawn stand-in rather than the panel tilted, because only glass moves: the panel's content
/// appears once the glass has settled, so there is nothing on the glass to carry while it rises,
/// and a Control cannot be given a perspective transform at all.
/// </para>
/// <para>
/// It draws <see cref="ProjectorGlass"/>, the same pane and emitter the settled panel draws beneath
/// its children, so the glass that lands is the glass that rose. The emitter stays at the panel's
/// foot throughout, as the hinge the pane swings up from. It ignores the mouse: the scrim behind it
/// already takes every click, and the overlay spends any click during a rise on finishing it.
/// </para>
/// </summary>
public sealed partial class GlassSlab : Control
{
    /// <summary>The trapezoid's corners in this control's space, reused frame to frame. All at the origin until the first draw, which is why the slab starts hidden.</summary>
    private readonly Vector2[] _corners = new Vector2[4];

    /// <summary>The panel's place, whose bottom edge the emitter stands under.</summary>
    private Rect2 _target;

    public GlassSlab()
    {
        Name = "GlassSlab";
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public override void _Ready() => SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    /// <summary>
    /// Places the glass rising onto <paramref name="panel"/>. Its rect is read at each call and not once at the start: a
    /// panel is laid out the frame after it is filled and a window can be resized mid-rise, so the glass lands where the
    /// panel is and not where it was.
    /// </summary>
    public void RiseOnto(Control panel, int risePermille)
    {
        var target = panel.GetGlobalRect();
        target.Position -= GlobalPosition;
        Place(target, 0, risePermille);
    }

    /// <summary>
    /// Places the glass rising onto <paramref name="target"/> (in this control's space), its bottom
    /// edge starting <paramref name="drop"/> below its place, <paramref name="risePermille"/> of the
    /// way up. Hidden at 1000, which is every stage after the rise, and while the target has no
    /// size yet: a panel bound this frame is laid out next frame, and a trapezoid of no area is a
    /// polygon Godot refuses to triangulate, with an error in the log for every frame it is asked.
    /// </summary>
    public void Place(Rect2 target, float drop, int risePermille)
    {
        var shown = risePermille < 1000 && target.Size.X > 1f && target.Size.Y > 1f;
        Visible = shown;

        if (!shown)
        {
            return;
        }

        var corners = GlassMotion.Slab(
            (target.Position.X, target.Position.Y, target.Size.X, target.Size.Y), drop, risePermille);

        for (var i = 0; i < _corners.Length; i++)
        {
            _corners[i] = new Vector2(corners[i].X, corners[i].Y);
        }

        _target = target;
        QueueRedraw();
    }

    public override void _Draw()
    {
        ProjectorGlass.DrawPane(this, _corners);
        ProjectorGlass.DrawEmitter(this, new Vector2(_target.Position.X, _target.End.Y), _target.End);
    }
}
