using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The projector glass a briefing and the campaign intro stand on, drawn as the owner's sketch draws
/// it (<c>docs/art/projection-panel-sketch.jpg</c>): a pane of transparent glass lit from an
/// emitter at its foot, its fill brighter where the light enters, a cone of that light rising
/// through it, faint scanlines, a diagonal sheen, a glowing edge and a bright top rim. It replaced a
/// frosted <see cref="ShellPalette.BgPanel"/> box with a hairline border, which a playtest read as
/// one more docked panel and not as glass.
/// <para>
/// Not frosted, as the projection panel design's Decision 7 argued: the frost samples the
/// backdrop, and behind this glass is the dimmed shell, which a projection on glass would show
/// faintly through. The scrim behind it still dims and half-frosts the shell, so text on the glass
/// reads against a quiet field.
/// </para>
/// <para>
/// Drawing only, and on whatever canvas item asks: the settled panel draws it beneath its children
/// from its own draw, and the rising <see cref="GlassSlab"/> draws the same pane on its trapezoid,
/// so the glass that rises is the glass that settles and nothing changes look on the frame it lands.
/// Every pass is computed from the four corners, which is what lets one routine serve both.
/// </para>
/// </summary>
public static class ProjectorGlass
{
    /// <summary>The gap between the glass's bottom edge and the emitter housing, in pixels.</summary>
    public const float EmitterGap = 8f;

    /// <summary>The emitter housing's height, in pixels.</summary>
    public const float EmitterHousingHeight = 12f;

    /// <summary>How far below the glass the emitter reaches: what a placement leaves free under it.</summary>
    public const float EmitterReach = EmitterGap + EmitterHousingHeight;

    /// <summary>The scanlines' pitch, in pixels of the settled glass.</summary>
    private const float ScanlinePitch = 3f;

    /// <summary>The grid's pitch behind a briefing's drawing, in pixels.</summary>
    private const float GridPitch = 24f;

    /// <summary>A corner bracket's arm, and how far outside the button it stands.</summary>
    private const float BracketArm = 10f;

    private const float BracketOffset = 5f;

    /// <summary>The housing's share of the glass's width, and the lit bar's share of it, in permille.</summary>
    private const int HousingPermille = 920;

    private const int LightPermille = 260;

    /// <summary>
    /// The whole glass on a settled rect: the pane and its emitter. Called from the panel's own
    /// draw, in its own space, so <paramref name="rect"/> is <c>(0, 0, size)</c>.
    /// </summary>
    /// <param name="dashed">
    /// The pane's edge in dashes, the shell's sign for what is not real: a simulation's glass, which sends nothing.
    /// </param>
    public static void Draw(CanvasItem canvas, Rect2 rect, bool dashed = false)
    {
        var corners = new[]
        {
            rect.Position,
            new Vector2(rect.End.X, rect.Position.Y),
            rect.End,
            new Vector2(rect.Position.X, rect.End.Y),
        };

        DrawPane(canvas, corners, dashed);
        DrawEmitter(canvas, corners[3], corners[2]);
    }

    /// <summary>
    /// The pane on four corners: top-left, top-right, bottom-right, bottom-left, as
    /// <c>GlassMotion.Slab</c> answers them. The cone of light is drawn into it from its bottom edge.
    /// </summary>
    public static void DrawPane(CanvasItem canvas, Vector2[] corners, bool dashed = false)
    {
        var (topLeft, topRight, bottomRight, bottomLeft) = (corners[0], corners[1], corners[2], corners[3]);

        canvas.DrawPolygon(corners, new[]
        {
            ShellPalette.GlassFill, ShellPalette.GlassFill, ShellPalette.GlassFillLit, ShellPalette.GlassFillLit,
        });

        // The cone: from the lit bar's width at the bottom edge, widening to the whole top edge and
        // fading out as it rises.
        var light = (1000 - LightPermille) / 2000f;
        canvas.DrawPolygon(
            new[] { topLeft, topRight, bottomRight.Lerp(bottomLeft, light), bottomLeft.Lerp(bottomRight, light) },
            new[] { Colors.Transparent, Colors.Transparent, ShellPalette.GlassCone, ShellPalette.GlassCone });

        // Scanlines, as one batch: a line per pitch of height, each from the left edge to the right
        // edge at that height, so they follow the trapezoid while it rises.
        var height = Mathf.Max(bottomLeft.Y - topLeft.Y, 1f);
        var lines = (int)(height / ScanlinePitch);
        if (lines > 0)
        {
            var points = new Vector2[lines * 2];
            for (var i = 0; i < lines; i++)
            {
                var share = (i + 0.5f) / lines;
                points[i * 2] = topLeft.Lerp(bottomLeft, share);
                points[(i * 2) + 1] = topRight.Lerp(bottomRight, share);
            }

            canvas.DrawMultiline(points, ShellPalette.GlassLine);
        }

        // A reflection leaning to the right, from the top edge's right half to the bottom edge's left.
        canvas.DrawColoredPolygon(
            new[]
            {
                topLeft.Lerp(topRight, 0.55f), topLeft.Lerp(topRight, 0.70f),
                bottomLeft.Lerp(bottomRight, 0.38f), bottomLeft.Lerp(bottomRight, 0.23f),
            },
            ShellPalette.GlassSheen);

        // The edge: two soft passes under a lit hairline, closed back onto the first corner.
        var outline = new[] { topLeft, topRight, bottomRight, bottomLeft, topLeft };
        canvas.DrawPolyline(outline, ShellPalette.GlassGlow, 9f, antialiased: true);
        canvas.DrawPolyline(outline, ShellPalette.GlassGlow, 4f, antialiased: true);
        if (dashed)
        {
            ShellTheme.DrawDashedPolyline(canvas, outline, ShellPalette.Projection, 1.5f);
        }
        else
        {
            canvas.DrawPolyline(outline, ShellPalette.Projection, 1.5f, antialiased: true);
        }

        // The top rim, where the light leaves the glass: the brightest line on it.
        var inset = (topRight - topLeft).Normalized() * ShellPalette.SpaceLg;
        canvas.DrawLine(topLeft + inset, topRight - inset, ShellPalette.GlassGlow, 6f, antialiased: true);
        canvas.DrawLine(topLeft + inset, topRight - inset, ShellPalette.GlassRim, 2f, antialiased: true);
    }

    /// <summary>
    /// Where the emitter's light enters a settled glass: the lit bar's share of the bottom edge, which is the foot of the
    /// cone drawn in <see cref="DrawPane"/> and of the sheet a scan draws (<see cref="LaserArt.Foot"/>), so the two are one light.
    /// </summary>
    public static (Vector2 Left, Vector2 Right) Foot(Rect2 glass)
    {
        var half = new Vector2(glass.Size.X * LightPermille / 2000f, 0f);
        var middle = new Vector2(glass.Position.X + (glass.Size.X / 2f), glass.End.Y);
        return (middle - half, middle + half);
    }

    /// <summary>
    /// The emitter under the glass's bottom edge (<paramref name="left"/> to <paramref name="right"/>):
    /// a dark housing a little narrower than the glass, its lit bar at the centre, and hatching at
    /// each end. It stays where the bottom edge is, which during a rise is the hinge the pane swings
    /// up from.
    /// </summary>
    public static void DrawEmitter(CanvasItem canvas, Vector2 left, Vector2 right)
    {
        var width = right.X - left.X;
        var centre = (left.X + right.X) / 2f;
        var top = left.Y + EmitterGap;
        var housing = width * HousingPermille / 1000f;

        var box = new Rect2(centre - (housing / 2f), top, housing, EmitterHousingHeight);
        canvas.DrawRect(box, ShellPalette.EmitterHousing);
        canvas.DrawRect(box, ShellPalette.ProjectionGuide, filled: false, width: 1f);

        var bar = width * LightPermille / 1000f / 2f;
        var barY = top + 3f;
        canvas.DrawLine(new Vector2(centre - bar, barY), new Vector2(centre + bar, barY), ShellPalette.GlassGlow, 9f, antialiased: true);
        canvas.DrawLine(new Vector2(centre - bar, barY), new Vector2(centre + bar, barY), ShellPalette.Projection, 3f, antialiased: true);

        for (var k = 0; k < 4; k++)
        {
            var step = k * 6f;
            canvas.DrawLine(
                new Vector2(box.Position.X + 12f + step, top + 3f),
                new Vector2(box.Position.X + 16f + step, top + 9f),
                ShellPalette.ProjectionGuide);
            canvas.DrawLine(
                new Vector2(box.End.X - 34f + step, top + 3f),
                new Vector2(box.End.X - 30f + step, top + 9f),
                ShellPalette.ProjectionGuide);
        }
    }

    /// <summary>
    /// The faint grid and border a drawing is projected into on the glass, as the sketch frames its
    /// terrain map: it gives the drawing a place, so a drawing smaller than its frame does not float on the pane.
    /// </summary>
    public static void DrawGrid(CanvasItem canvas, Rect2 rect)
    {
        var columns = (int)(rect.Size.X / GridPitch);
        var rows = (int)(rect.Size.Y / GridPitch);
        var points = new Vector2[(columns + rows) * 2];
        var n = 0;

        for (var i = 1; i <= columns; i++)
        {
            var x = rect.Position.X + (i * GridPitch);
            points[n++] = new Vector2(x, rect.Position.Y);
            points[n++] = new Vector2(x, rect.End.Y);
        }

        for (var i = 1; i <= rows; i++)
        {
            var y = rect.Position.Y + (i * GridPitch);
            points[n++] = new Vector2(rect.Position.X, y);
            points[n++] = new Vector2(rect.End.X, y);
        }

        if (n > 0)
        {
            canvas.DrawMultiline(points, ShellPalette.GlassLine);
        }

        canvas.DrawRect(rect, ShellPalette.ProjectionGuide, filled: false, width: 1f);
    }

    /// <summary>Four corner brackets standing just outside <paramref name="rect"/>, in the projection colour.</summary>
    public static void DrawBrackets(CanvasItem canvas, Rect2 rect)
    {
        var colour = ShellPalette.Projection;
        var (x0, y0) = (rect.Position.X - BracketOffset, rect.Position.Y - BracketOffset);
        var (x1, y1) = (rect.End.X + BracketOffset, rect.End.Y + BracketOffset);

        foreach (var (x, y, dx, dy) in new[] { (x0, y0, 1f, 1f), (x1, y0, -1f, 1f), (x0, y1, 1f, -1f), (x1, y1, -1f, -1f) })
        {
            canvas.DrawLine(new Vector2(x, y), new Vector2(x + (dx * BracketArm), y), colour, 2f);
            canvas.DrawLine(new Vector2(x, y), new Vector2(x, y + (dy * BracketArm)), colour, 2f);
        }
    }
}
