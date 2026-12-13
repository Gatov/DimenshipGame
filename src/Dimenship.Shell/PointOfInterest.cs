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
    public static (int X, int Y, int Width, int Height) Frame(
        (int Width, int Height) canvas, (int X, int Y) focus, (int Width, int Height) shape)
    {
        if (shape.Width <= 0 || shape.Height <= 0)
            return (0, 0, canvas.Width, canvas.Height);

        // Compare the two fits by cross-multiplication in long, so no ratio is rounded before it is
        // chosen between: a near-square shape must not switch to the wrong fit on a rounding error.
        int width, height;
        if ((long)shape.Width * canvas.Height >= (long)canvas.Width * shape.Height)
        {
            width = canvas.Width;
            height = (int)((long)canvas.Width * shape.Height / shape.Width);
        }
        else
        {
            height = canvas.Height;
            width = (int)((long)canvas.Height * shape.Width / shape.Height);
        }

        int x = Math.Clamp(focus.X - width / 2, 0, canvas.Width - width);
        int y = Math.Clamp(focus.Y - height / 2, 0, canvas.Height - height);
        return (x, y, width, height);
    }
}
