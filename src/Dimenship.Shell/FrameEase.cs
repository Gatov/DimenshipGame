namespace Dimenship.Shell;

/// <summary>A window of a scene part way through a movement, in scene units: no whole numbers, or the picture would step.</summary>
public readonly record struct FrameView(double X, double Y, double Width, double Height)
{
    public static FrameView Of((int X, int Y, int Width, int Height) window) => new(window.X, window.Y, window.Width, window.Height);
}

/// <summary>
/// The movement of a feed's picture to the frame it is given (trip camera spec, Decision 6): its middle and its size together, the same share of what is
/// left in every span of time.
/// <para>
/// It runs on frame time (<see cref="FrameClock.StepMs"/>) and not on the trip's, because on the trip's a player who paused as the craft arrived would be
/// left with a picture half way there. The trip's own speed only hastens it: at ×30 a second is thirty ticks, and an ease of the usual length would still
/// be opening when the bots had left the picture.
/// </para>
/// </summary>
public sealed class FrameEase
{
    /// <summary>How long half of what is left takes, in frame milliseconds, at a speed that leaves time for it.</summary>
    public const int HalfLifeMs = 320;

    /// <summary>The most of that in ticks of the trip.</summary>
    private const double HalfLifeTicks = 1.6;

    /// <summary>How near in scene units is there: under a pixel at any size a feed has.</summary>
    private const double Near = 0.25;

    /// <summary>The window to draw, or null before the first frame was given.</summary>
    public FrameView? At { get; private set; }

    /// <summary>Whether it is there, which is when a drawing is worth making sharp at its size.</summary>
    public bool Settled { get; private set; }

    /// <summary>The half-life at <paramref name="msPerTick"/> real milliseconds a tick, or the usual one where a tick has no length.</summary>
    public static double HalfLife(int msPerTick) => msPerTick <= 0 ? HalfLifeMs : Math.Min(HalfLifeMs, HalfLifeTicks * msPerTick);

    /// <summary>Goes to <paramref name="goal"/> at once: for a frame nobody watched the picture come from.</summary>
    public void Cut((int X, int Y, int Width, int Height) goal) => (At, Settled) = (FrameView.Of(goal), true);

    /// <summary>A frame of <paramref name="stepMs"/> toward <paramref name="goal"/>; the first of all is a <see cref="Cut"/>.</summary>
    public void Step((int X, int Y, int Width, int Height) goal, long stepMs, int msPerTick)
    {
        if (At is not { } from)
        {
            Cut(goal);
            return;
        }

        var to = FrameView.Of(goal);
        var share = 1 - Math.Pow(0.5, Math.Max(0, stepMs) / HalfLife(msPerTick));
        var x = Toward(from.X + (from.Width / 2), to.X + (to.Width / 2), share);
        var y = Toward(from.Y + (from.Height / 2), to.Y + (to.Height / 2), share);
        var height = Toward(from.Height, to.Height, share);

        if (Math.Abs(x - to.X - (to.Width / 2)) < Near && Math.Abs(y - to.Y - (to.Height / 2)) < Near && Math.Abs(height - to.Height) < Near)
        {
            Cut(goal);
            return;
        }

        // The width follows the height in the goal's shape: eased on its own it would squash the picture where the two shapes differ by a rounding.
        var width = to.Height > 0 ? height * to.Width / to.Height : to.Width;
        (At, Settled) = (new FrameView(x - (width / 2), y - (height / 2), width, height), false);
    }

    private static double Toward(double from, double to, double share) => from + ((to - from) * share);
}
