namespace Dimenship.Shell;

/// <summary>A point on screen, in pixels, y growing downwards as the engine's does.</summary>
public readonly record struct PlatePoint(float X, float Y);

/// <summary>
/// The four corners of a projection panel's plate, clockwise from the top left. A quad rather than
/// a rectangle because the plate is drawn in perspective for most of its rise.
/// </summary>
public readonly record struct PlateQuad(PlatePoint TopLeft, PlatePoint TopRight, PlatePoint BottomRight, PlatePoint BottomLeft)
{
    /// <summary>The quad of an upright rectangle: what the plate is once it has risen.</summary>
    public static PlateQuad Of((float X, float Y, float W, float H) rect) => new(
        new PlatePoint(rect.X, rect.Y),
        new PlatePoint(rect.X + rect.W, rect.Y),
        new PlatePoint(rect.X + rect.W, rect.Y + rect.H),
        new PlatePoint(rect.X, rect.Y + rect.H));

    public float TopWidth => TopRight.X - TopLeft.X;

    public float BottomWidth => BottomRight.X - BottomLeft.X;

    /// <summary>From the bottom edge up to the top edge. Both edges stay level, so one number says it.</summary>
    public float Height => BottomLeft.Y - TopLeft.Y;
}

/// <summary>
/// Where a projection panel's plate is drawn while it lifts out of its origin and rises from flat
/// to upright (<c>docs/superpowers/specs/2026-12-12-projection-panel-and-campaign-intro-design.md</c>,
/// Decisions 2 and 3). Engine-free so the rule is tested here rather than judged by eye.
/// <para>
/// One pinhole projection gives every frame, rather than an interpolation between the sketch's
/// three drawings. The plate is the final rectangle hinged on its bottom edge and tilted back by
/// an angle from 0° (lying flat, top edge away from the viewer) to 90° (upright, in the screen
/// plane), seen by a camera in front of the screen. A point on the top edge sits <c>H·sin θ</c>
/// above the hinge and <c>H·cos θ</c> behind the screen, so it is scaled by
/// <c>s = D / (D + H·cos θ)</c> and drawn <c>E + (H·sin θ − E)·s</c> above the hinge.
/// Interpolating corners between keyframes instead was rejected: three drawn frames say nothing
/// about the ones between them, and a straight line between two trapezoids is not a tilt.
/// </para>
/// <para>
/// The camera is fitted to the owner's sketch, whose flat frame is about 37% of the upright
/// height with a top edge about 74% of the bottom, and whose 45° frame is about 85% and 85%.
/// It is above the upright plate's top edge, which a steep flat frame needs: the viewer looks down
/// on the console. So a plate still leaning back just before upright reads about 1% taller than
/// it ends, and settles. That is real perspective and is kept; a camera low enough to make the
/// height grow strictly could not draw the sketch's flat frame without a far sharper keystone.
/// </para>
/// </summary>
public static class ProjectionGeometry
{
    /// <summary>The camera's distance in front of the screen, in plate heights.</summary>
    public const float CameraDistance = 3f;

    /// <summary>The camera's height above the hinge, in plate heights.</summary>
    public const float CameraElevation = 1.5f;

    /// <summary>The permille of tilt that is upright: 1000 is 90°.</summary>
    public const int Upright = 1000;

    /// <summary>
    /// The plate at <paramref name="tiltPermille"/> of the way from flat to upright. The bottom edge
    /// is the hinge and never moves, and the top edge stays centred over it.
    /// </summary>
    public static PlateQuad Corners((float X, float Y, float W, float H) rect, int tiltPermille)
    {
        var tilt = Math.Clamp(tiltPermille, 0, Upright);
        if (tilt == Upright || rect.H <= 0)
        {
            // Exact at the end, rather than whatever the trigonometry rounds to: the panel's real
            // content is placed on this rectangle, and a plate a hair off it would show a seam.
            return PlateQuad.Of(rect);
        }

        var angle = tilt / (double)Upright * (Math.PI / 2);
        var distance = CameraDistance * rect.H;
        var elevation = CameraElevation * rect.H;
        var scale = distance / (distance + rect.H * Math.Cos(angle));
        var height = (float)(elevation + (rect.H * Math.Sin(angle) - elevation) * scale);
        var topWidth = (float)(rect.W * scale);

        var hinge = rect.Y + rect.H;
        var centre = rect.X + rect.W / 2;
        return new PlateQuad(
            new PlatePoint(centre - topWidth / 2, hinge - height),
            new PlatePoint(centre + topWidth / 2, hinge - height),
            new PlatePoint(rect.X + rect.W, hinge),
            new PlatePoint(rect.X, hinge));
    }

    /// <summary>
    /// The flat plate on its way out of <paramref name="origin"/>: each corner
    /// <paramref name="progressPermille"/> of the way from the origin's to the flat plate's. At
    /// 1000 it is exactly <see cref="Corners"/> at no tilt, which is where the rise takes over, so
    /// the lift and the rise meet without a jump.
    /// </summary>
    public static PlateQuad Lift(
        (float X, float Y, float W, float H) origin,
        (float X, float Y, float W, float H) rect,
        int progressPermille)
    {
        var from = PlateQuad.Of(origin);
        var to = Corners(rect, 0);
        var t = Math.Clamp(progressPermille, 0, 1000) / 1000f;
        return new PlateQuad(
            Between(from.TopLeft, to.TopLeft, t),
            Between(from.TopRight, to.TopRight, t),
            Between(from.BottomRight, to.BottomRight, t),
            Between(from.BottomLeft, to.BottomLeft, t));
    }

    /// <summary>
    /// The plate for one frame of the timeline: lifting until the lift is complete, then rising.
    /// The one place a caller turns a frame into corners, so no view can rise before it has lifted.
    /// </summary>
    public static PlateQuad At(
        (float X, float Y, float W, float H) origin,
        (float X, float Y, float W, float H) rect,
        ProjectionFrame frame) =>
        frame.LiftPermille < 1000
            ? Lift(origin, rect, frame.LiftPermille)
            : Corners(rect, frame.TiltPermille);

    private static PlatePoint Between(PlatePoint a, PlatePoint b, float t) =>
        new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
}
