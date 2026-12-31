namespace Dimenship.Shell;

/// <summary>A box in scene units, both edges in it: what a trip's frame has to hold.</summary>
public readonly record struct FrameBox(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;

    /// <summary>The square about <paramref name="at"/> that reaches <paramref name="reach"/> units each way.</summary>
    public static FrameBox About((int X, int Y) at, int reach) => new(at.X - reach, at.Y - reach, at.X + reach, at.Y + reach);

    public FrameBox Grown(int by) => new(Left - by, Top - by, Right + by, Bottom + by);

    /// <summary>The smallest box over both.</summary>
    public FrameBox With(FrameBox other) =>
        new(Math.Min(Left, other.Left), Math.Min(Top, other.Top), Math.Max(Right, other.Right), Math.Max(Bottom, other.Bottom));

    public bool Holds(FrameBox other) => Left <= other.Left && Top <= other.Top && Right >= other.Right && Bottom >= other.Bottom;
}

/// <summary>
/// The view a frame is worked out for: its size in pixels, and how much of its height its strips cover at the top and at the
/// bottom, in permille. The strips are a share and not a measure, because one that comes and goes would move the camera
/// (trip camera spec, Decision 3).
/// </summary>
public readonly record struct FrameShape(int Width, int Height, int CoveredTop, int CoveredBottom);

/// <summary>
/// The window a trip to a field is seen in (trip camera spec, Decisions 3, 4 and 8): the smallest of the view's shape that holds a
/// box, and the same window widened for a flier that nears its edge. It has no way to narrow, because one that closed in again as a
/// fight bunched up would pulse.
/// <para>
/// Whole numbers, and every rounding outward, so that a live feed and a replay of the trip come to one frame, and nothing asked for is
/// ever a unit outside it. <see cref="PointOfInterest"/> beside it is the corridor's camera, whose window has one height and only slides.
/// </para>
/// </summary>
public static class TripFrame
{
    /// <summary>The room left on arrival round all that is there, in scene units.</summary>
    public const int Margin = 24;

    /// <summary>How near an edge of the clear part a flier's centre may come before the window widens, in scene units.</summary>
    public const int EdgeMargin = 20;

    /// <summary>How much further in than that it then is, so that a flier drawing away does not move the camera on every tick.</summary>
    public const int Step = 24;

    /// <summary>How many times its height on arrival a window may come to: one that kept a bot which flies off for good would shrink the fight to dots.</summary>
    public const int MostTimes = 2;

    /// <summary>
    /// The smallest window of <paramref name="shape"/> with <paramref name="held"/> in its clear part. It may pass the top and the bottom of the
    /// drawing, where only the backdrop is. Sideways it stays inside, at the drawing's left edge when it is the wider of the two, or the
    /// picture would lurch as it grew past the drawing's width; but what it holds comes first. The whole drawing for a view with no size.
    /// </summary>
    public static (int X, int Y, int Width, int Height) Holding(FrameBox held, FrameShape shape, (int Width, int Height) canvas)
    {
        if (!HasRoom(shape))
        {
            return (0, 0, canvas.Width, canvas.Height);
        }

        var room = 1000 - shape.CoveredTop - shape.CoveredBottom;
        var height = Math.Max(1, (int)Math.Max((long)held.Height * 1000 / room, (long)held.Width * shape.Height / shape.Width));

        // Both quotients are rounded down, and each strip is rounded up, so the least height is at most a few units on.
        while (WidthOf(height, shape) < held.Width || ClearOf(height, shape) < held.Height)
        {
            height++;
        }

        var width = WidthOf(height, shape);
        var x = width >= canvas.Width ? 0 : Math.Clamp(held.Left - ((width - held.Width) / 2), 0, canvas.Width - width);
        x = Math.Max(Math.Min(x, held.Left), held.Right - width);
        var y = held.Top - ((ClearOf(height, shape) - held.Height) / 2) - Covered(height, shape.CoveredTop);
        return (x, y, width, height);
    }

    /// <summary>
    /// <paramref name="window"/>, wide enough for each of <paramref name="fliers"/>, by its centre: one nearer than <see cref="EdgeMargin"/> to an
    /// edge of the clear part, or past it, is brought <see cref="Step"/> further in, and all that was held still is. One that would need
    /// more than <paramref name="mostHeight"/> is let go, and asks nothing of the others.
    /// </summary>
    public static (int X, int Y, int Width, int Height) Widened(
        (int X, int Y, int Width, int Height) window, IReadOnlyList<(int X, int Y)> fliers, FrameShape shape, (int Width, int Height) canvas, int mostHeight)
    {
        if (!HasRoom(shape))
        {
            return window;
        }

        foreach (var flier in fliers)
        {
            var clear = Clear(window, shape);
            if (clear.Holds(FrameBox.About(flier, EdgeMargin)))
            {
                continue;
            }

            var wider = Holding(clear.With(FrameBox.About(flier, EdgeMargin + Step)), shape, canvas);
            window = wider.Height <= mostHeight ? wider : window;
        }

        return window;
    }

    /// <summary>The part of <paramref name="window"/> that no strip covers.</summary>
    public static FrameBox Clear((int X, int Y, int Width, int Height) window, FrameShape shape) => new(
        window.X, window.Y + Covered(window.Height, shape.CoveredTop),
        window.X + window.Width, window.Y + window.Height - Covered(window.Height, shape.CoveredBottom));

    /// <summary>A console dragged shut, or a view not laid out yet, has no window to work out and nothing to divide by.</summary>
    private static bool HasRoom(FrameShape shape) => shape.Width > 0 && shape.Height > 0 && shape.CoveredTop + shape.CoveredBottom < 1000;

    private static int WidthOf(int height, FrameShape shape) => (int)((((long)height * shape.Width) + shape.Height - 1) / shape.Height);

    private static int ClearOf(int height, FrameShape shape) => height - Covered(height, shape.CoveredTop) - Covered(height, shape.CoveredBottom);

    private static int Covered(int height, int permille) => (int)((((long)height * permille) + 999) / 1000);
}
