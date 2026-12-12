namespace Dimenship.Shell;

/// <summary>
/// How much of a drawing a laser has traced at one moment.
/// </summary>
/// <param name="Drawn">
/// The strokes drawn so far, in document order: whole strokes, then at most one partial stroke
/// last, which is a new <see cref="SvgStroke"/> ending on <paramref name="Head"/> with the
/// original's width. Never mutated, so a view may hold it across frames.
/// </param>
/// <param name="Head">
/// Where the laser's bright point is, or null when nothing is being traced: at 0, at 1000 and for
/// a drawing with no length. At an exact stroke boundary it rests at the end of the stroke just
/// finished rather than hopping to the start of the next, which has not been touched yet.
/// </param>
public sealed record TraceFrame(IReadOnlyList<SvgStroke> Drawn, (float X, float Y)? Head);

/// <summary>
/// Reveals a <see cref="SvgDrawing"/> like a laser trace (publisher demo plan 6, D3). Pure, so the
/// reveal can be tested without an engine; the Godot control only draws <see cref="TraceFrame.Drawn"/>.
/// <para>
/// The trace runs through the strokes in document order at one constant speed along their total
/// length, so a long line takes longer than a short one. Spending equal time on every stroke
/// instead would race through a long outline and crawl across a dot, and the drawing would look
/// like it was being wiped on, not traced.
/// </para>
/// <para>
/// A zero-length stroke (every point equal) adds no length: it is drawn whole once the trace has
/// reached it and is never the head, because a head parked on a dot would say the laser had
/// stopped there. A drawing with no length at all is nothing at 0 and everything after, so the
/// reveal still completes instead of dividing by zero.
/// </para>
/// </summary>
public static class StrokeTrace
{
    /// <summary>The total length of every stroke of the drawing, in artwork units.</summary>
    public static float Length(SvgDrawing drawing) => (float)Total(drawing.Strokes);

    /// <summary>
    /// What is drawn when <paramref name="permille"/> of the total length has been traced.
    /// <paramref name="permille"/> is clamped to 0..1000, because a driver's last frame may
    /// overshoot and a drawing that is more than whole is still just whole. Linear in the stroke
    /// count and in the points of the strokes it reaches; the strokes it draws whole are shared,
    /// not copied.
    /// </summary>
    public static TraceFrame At(SvgDrawing drawing, int permille)
    {
        if (permille <= 0)
            return new TraceFrame(Array.Empty<SvgStroke>(), null);

        var strokes = drawing.Strokes;
        if (permille >= 1000)
            return new TraceFrame(strokes, null);

        var total = Total(strokes);
        if (total <= 0)
            return new TraceFrame(strokes, null);

        var remaining = total * permille / 1000.0;
        var drawn = new List<SvgStroke>(strokes.Count);
        (float X, float Y)? head = null;

        foreach (var stroke in strokes)
        {
            var length = StrokeLength(stroke);

            if (length <= 0)
            {
                drawn.Add(stroke);
                continue;
            }

            if (remaining >= length)
            {
                drawn.Add(stroke);
                remaining -= length;
                head = stroke.Points[^1];
                continue;
            }

            // The trace stands exactly on a boundary: the next stroke is untouched, and a stroke
            // of one point would be no stroke at all.
            if (remaining <= 0)
                break;

            var partial = Partial(stroke, remaining);
            drawn.Add(partial);
            head = partial.Points[^1];
            break;
        }

        return new TraceFrame(drawn, head);
    }

    private static SvgStroke Partial(SvgStroke stroke, double distance)
    {
        var points = stroke.Points;
        var part = new List<(float X, float Y)>(points.Count) { points[0] };

        for (var i = 1; i < points.Count; i++)
        {
            var segment = SegmentLength(points[i - 1], points[i]);
            if (distance >= segment)
            {
                part.Add(points[i]);
                distance -= segment;
                continue;
            }

            var t = (float)(distance / segment);
            var from = points[i - 1];
            var to = points[i];
            part.Add((from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t));
            break;
        }

        return new SvgStroke(part, stroke.Width);
    }

    private static double Total(IReadOnlyList<SvgStroke> strokes)
    {
        double total = 0;
        foreach (var stroke in strokes)
            total += StrokeLength(stroke);
        return total;
    }

    private static double StrokeLength(SvgStroke stroke)
    {
        double length = 0;
        var points = stroke.Points;
        for (var i = 1; i < points.Count; i++)
            length += SegmentLength(points[i - 1], points[i]);
        return length;
    }

    private static double SegmentLength((float X, float Y) a, (float X, float Y) b)
    {
        double dx = b.X - a.X;
        double dy = b.Y - a.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
