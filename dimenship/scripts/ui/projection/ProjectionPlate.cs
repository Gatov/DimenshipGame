using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The blank glass a projection panel rises on, and the emitter it is hinged to
/// (<c>docs/superpowers/specs/2026-12-12-projection-panel-and-campaign-intro-design.md</c>,
/// Decisions 1 and 7).
/// <para>
/// A <see cref="Node2D"/> drawing four points, not a <see cref="Control"/> drawn in perspective.
/// Nothing is ever on the plate while it moves, so it needs no texture and no second viewport:
/// the corners come from <see cref="ProjectionGeometry"/>, and the panel's real content is laid on
/// the upright rectangle afterwards. A 3D quad was rejected as the project's first 3D scene, spent
/// on a shape with nothing on it.
/// </para>
/// <para>
/// Translucent, not frosted. The shell's frost samples the nebula backdrop, not what is behind a
/// pane, and behind this one is the dimmed schematic; frosting it would show the nebula through a
/// panel that sits over the vessel.
/// </para>
/// </summary>
public sealed partial class ProjectionPlate : Node2D
{
    /// <summary>How far the emitter's base reaches past the plate on each side.</summary>
    private const float EmitterOverhang = 28f;

    /// <summary>The emitter's base: its gap below the hinge and its depth.</summary>
    private const float EmitterGap = 4f;
    private const float EmitterDepth = 12f;

    /// <summary>How much of the plate's height the emitter's light climbs before it is gone.</summary>
    private const float ConeReach = 0.4f;

    /// <summary>The emitter's light line, as a share of the plate's bottom edge.</summary>
    private const float EmitterLineShare = 0.36f;

    private PlateQuad _quad;
    private int _flash;

    public void Show(PlateQuad quad, ProjectionFrame frame)
    {
        _quad = quad;
        _flash = frame.FlashPermille;
        Modulate = new Color(1, 1, 1, frame.PlatePermille / 1000f);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var tl = Point(_quad.TopLeft);
        var tr = Point(_quad.TopRight);
        var br = Point(_quad.BottomRight);
        var bl = Point(_quad.BottomLeft);

        if (br.X - bl.X < 1f)
        {
            return;
        }

        DrawColoredPolygon(new[] { tl, tr, br, bl }, ShellPalette.BgGlassDeep);

        // The emitter's light on the lower glass: full at the hinge, gone by ConeReach of the way up.
        var reachL = bl.Lerp(tl, ConeReach);
        var reachR = br.Lerp(tr, ConeReach);
        var clear = ShellPalette.ProjectionCone with { A = 0 };
        DrawPolygon(
            new[] { bl, br, reachR, reachL },
            new[] { ShellPalette.ProjectionCone, ShellPalette.ProjectionCone, clear, clear });

        DrawPolyline(new[] { tl, tr, br, bl, tl }, ShellPalette.ProjectionEdge, 1.5f, true);
        DrawLine(tl, tr, ShellPalette.Projection, 2f, true);

        // The emitter: a dark base under the hinge, wider than the plate, with its light line.
        var baseRect = new Rect2(
            bl.X - EmitterOverhang,
            bl.Y + EmitterGap,
            br.X - bl.X + EmitterOverhang * 2,
            EmitterDepth);
        DrawRect(baseRect, ShellPalette.BgPanel);
        DrawRect(baseRect, ShellPalette.Border, false, 1f);

        var centre = (bl.X + br.X) / 2;
        var half = (br.X - bl.X) * EmitterLineShare / 2;
        var lineY = bl.Y + EmitterGap / 2;
        var flash = _flash / 1000f;
        var glow = ShellPalette.ProjectionCone with { A = ShellPalette.ProjectionCone.A * (1 + 3 * flash) };
        DrawLine(new Vector2(centre - half * 1.1f, lineY), new Vector2(centre + half * 1.1f, lineY), glow, 6f, true);
        DrawLine(new Vector2(centre - half, lineY), new Vector2(centre + half, lineY), ShellPalette.Projection, 2f, true);
    }

    private static Vector2 Point(PlatePoint p) => new(p.X, p.Y);
}
