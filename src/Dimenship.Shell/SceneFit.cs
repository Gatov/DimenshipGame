namespace Dimenship.Shell;

/// <summary>
/// How a mission scene's units land in the pixels of the view that shows it: one scale for both axes and an offset, unrounded.
/// <para>
/// Apart from <see cref="StageFit"/>, whose scale is whole permille and whose offsets are whole pixels. That serves a stage that stands still. Under a picture that
/// zooms they round at different moments, so the actors would slip against the artwork and the whole of it would step (trip camera spec, Decision 7).
/// </para>
/// </summary>
public readonly record struct SceneFit(float Scale, float OffsetX, float OffsetY)
{
    /// <summary>The scale to ask a texture at, in permille: rounded up, because a line drawn larger than it was rasterised is soft.</summary>
    public int RasterPermille => (int)MathF.Ceiling(Scale * 1000f);

    /// <summary><paramref name="window"/> filling a view of <paramref name="view"/> pixels, centred along the axis it does not fill; a scale of 0 for a view or a window with no area.</summary>
    public static SceneFit Of(FrameView window, (float Width, float Height) view)
    {
        if (window.Width <= 0 || window.Height <= 0 || view.Width <= 0 || view.Height <= 0)
        {
            return default;
        }

        var scale = Math.Min(view.Width / window.Width, view.Height / window.Height);
        return new SceneFit(
            (float)scale,
            (float)(((view.Width - (window.Width * scale)) / 2) - (window.X * scale)),
            (float)(((view.Height - (window.Height * scale)) / 2) - (window.Y * scale)));
    }

    /// <summary>The whole of a drawing in a view, as a scene with no window is shown.</summary>
    public static SceneFit Whole((int Width, int Height) canvas, (float Width, float Height) view) =>
        Of(new FrameView(0, 0, canvas.Width, canvas.Height), view);

    /// <summary>A point in scene units, in the view's pixels.</summary>
    public (float X, float Y) Stage(float x, float y) => (OffsetX + (x * Scale), OffsetY + (y * Scale));
}
