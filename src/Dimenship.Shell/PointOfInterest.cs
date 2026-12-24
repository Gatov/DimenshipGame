namespace Dimenship.Shell;

/// <summary>
/// The window of a scene a viewer shows: the largest rectangle with the shape's aspect that fits in
/// the canvas, centred on the point of interest and moved inside the canvas. It is a rule here and
/// not in the view because a camera that jumps or slides off the canvas is a bug no screenshot
/// catches, and the rule has to be testable without an engine (mission monitor dock spec,
/// <c>2026-12-13-mission-monitor-dock-design.md</c>, Decision 5).
/// </summary>
/// <remarks>
/// It never letterboxes. A square card or a wide feed is cropped to the part of a scene where the
/// action is, because the owner's mock showed a fitted scene using a third of the feed and the rest
/// left empty. A shape taller than the scene is the whole height and pans; a shape wider than the
/// scene is a full-width slice around the focus. The arithmetic is integer, so two machines frame
/// one scene the same way.
/// </remarks>
public static class PointOfInterest
{
    /// <summary>
    /// The window to show, in canvas units. A zero dimension in <paramref name="shape"/> has no
    /// aspect to fit, so it answers the whole canvas rather than a division by zero or a window of
    /// nothing. The focus is centred and then clamped, so a point near an edge never shows the
    /// canvas's void beyond it.
    /// </summary>
    /// <para>
    /// <paramref name="viewHeight"/>, when given, is the tallest window to show: the window is fitted
    /// inside the canvas's width and that height, then centred and clamped inside the whole canvas.
    /// It is how a scene with small actors is seen close (the Rift, rift mining animation spec,
    /// Decision 2) while a scene without one frames exactly as before.
    /// </para>
    public static (int X, int Y, int Width, int Height) Frame(
        (int Width, int Height) canvas, (int X, int Y) focus, (int Width, int Height) shape, int? viewHeight = null)
    {
        if (shape.Width <= 0 || shape.Height <= 0)
            return (0, 0, canvas.Width, canvas.Height);

        // The window is fitted to the shown area, which is the canvas at most viewHeight tall.
        var shown = (Width: canvas.Width, Height: Math.Clamp(viewHeight ?? canvas.Height, 1, canvas.Height));

        // Compare the two fits by cross-multiplication in long, so no ratio is rounded before it is
        // chosen between: a near-square shape must not switch to the wrong fit on a rounding error.
        int width, height;
        if ((long)shape.Width * shown.Height >= (long)shown.Width * shape.Height)
        {
            width = shown.Width;
            height = (int)((long)shown.Width * shape.Height / shape.Width);
        }
        else
        {
            height = shown.Height;
            width = (int)((long)shown.Height * shape.Width / shape.Height);
        }

        int x = Math.Clamp(focus.X - width / 2, 0, canvas.Width - width);
        int y = Math.Clamp(focus.Y - height / 2, 0, canvas.Height - height);
        return (x, y, width, height);
    }

    /// <summary>
    /// Where a following camera's <paramref name="window"/> goes next: nowhere while the focus is at
    /// least <paramref name="marginPermille"/> of the window's width and height inside its edges, and
    /// otherwise just far enough that it is that far inside again, moved inside the canvas. A camera
    /// that kept the focus centred moved on every step the bot took, which across a trip was a scene
    /// that never stood still; this one stands still while the action is comfortably in view and
    /// follows only an approach to an edge, on each axis alone. The window's size is the caller's
    /// (<see cref="Frame"/> chooses it), and a margin past half the window is a margin of half.
    /// </summary>
    public static (int X, int Y, int Width, int Height) Follow(
        (int Width, int Height) canvas,
        (int X, int Y, int Width, int Height) window,
        (int X, int Y) focus,
        int marginPermille)
    {
        var permille = Math.Clamp(marginPermille, 0, 500);
        int x = Along(window.X, window.Width, focus.X, (int)((long)window.Width * permille / 1000));
        int y = Along(window.Y, window.Height, focus.Y, (int)((long)window.Height * permille / 1000));
        return (
            Math.Clamp(x, 0, Math.Max(0, canvas.Width - window.Width)),
            Math.Clamp(y, 0, Math.Max(0, canvas.Height - window.Height)),
            window.Width,
            window.Height);
    }

    /// <summary>
    /// As <c>Follow</c>, but along x the window goes just far enough to hold the whole of <paramref name="span"/>:
    /// a bot and what it films are two things a viewer has to see at once, and a camera that knew only the bot left the
    /// other off screen. A span wider than the window cannot be held, and then the focus alone is followed, so what is lost
    /// is never the bot.
    /// </summary>
    public static (int X, int Y, int Width, int Height) Hold(
        (int Width, int Height) canvas,
        (int X, int Y, int Width, int Height) window,
        (int X, int Y) focus,
        (int From, int To) span,
        int marginPermille)
    {
        var followed = Follow(canvas, window, focus, marginPermille);
        if (span.To - span.From > window.Width)
        {
            return followed;
        }

        var x = Math.Clamp(window.X, span.To - window.Width, span.From);
        return (Math.Clamp(x, 0, Math.Max(0, canvas.Width - window.Width)), followed.Y, window.Width, window.Height);
    }

    /// <summary>
    /// <see cref="Follow((int, int), (int, int, int, int), (int, int), int)"/> for each of <paramref name="points"/> in
    /// turn. All of them end up in view, and the camera with one place to stand, only while the farthest two apart are nearer
    /// than the band between the margins: any farther, and each would push the last one out again
    /// (<c>SharedRockCameraTests</c>). With no points the window stays where it is.
    /// </summary>
    public static (int X, int Y, int Width, int Height) Follow(
        (int Width, int Height) canvas,
        (int X, int Y, int Width, int Height) window,
        IReadOnlyList<(int X, int Y)> points,
        int marginPermille)
    {
        for (var i = 0; i < points.Count; i++)
        {
            window = Follow(canvas, window, points[i], marginPermille);
        }

        return window;
    }

    /// <summary>One axis of <c>Follow</c>: the window's start, moved only to keep the focus a margin inside.</summary>
    private static int Along(int start, int length, int focus, int margin)
    {
        if (focus < start + margin)
        {
            return focus - margin;
        }

        if (focus > start + length - margin)
        {
            return focus + margin - length;
        }

        return start;
    }
}
