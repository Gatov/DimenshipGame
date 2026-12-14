namespace Dimenship.Shell;

/// <summary>
/// One dimensional-shift ripple on the start screen's backdrop: which one it is, how far it has
/// spread, in permille of its life, and the point it spreads from, in permille of the window's
/// width and height.
/// </summary>
public readonly record struct RippleMoment(int Index, int ProgressPermille, int OriginXPermille, int OriginYPermille);

/// <summary>
/// The start screen's backdrop as pure functions of elapsed frame milliseconds
/// (<see cref="FrameClock"/>): the nebula's slow pan and the occasional shift ripple
/// (<c>docs/superpowers/specs/2026-12-14-start-screen-design.md</c>, Decision 3). The view sums the
/// frame clock and hands the shader what these answer, so a still frame (reduce motion) is elapsed
/// held at zero, a <c>--write-movie</c> run draws what a live one does, and the timing is tested here
/// rather than eyeballed in a shader.
/// <para>
/// The stratum is where "time runs slow", so the backdrop is nearly still on purpose: the pan takes
/// minutes, and the one event is a ripple every <see cref="RippleIntervalMs"/>. A constant motion,
/// such as a particle field, was the alternative the owner was offered and set aside: it competes
/// with the menu and says nothing about the place.
/// </para>
/// </summary>
public static class BackdropMotion
{
    /// <summary>One full sway of the nebula from side to side and back.</summary>
    public const long DriftXPeriodMs = 150_000;

    /// <summary>
    /// One full sway up and down. A period unrelated to <see cref="DriftXPeriodMs"/>, so the pan
    /// traces a slow figure and not a line the eye learns.
    /// </summary>
    public const long DriftYPeriodMs = 210_000;

    /// <summary>When the first ripple starts: long enough for the glass to settle, soon enough to be seen.</summary>
    public const long FirstRippleMs = 6_000;

    /// <summary>From one ripple's start to the next's.</summary>
    public const long RippleIntervalMs = 24_000;

    /// <summary>How long a ripple takes to spread past the window's far corner and fade.</summary>
    public const long RippleMs = 3_600;

    /// <summary>
    /// The points ripples spread from, in turn, as permille of the window. Authored rather than drawn
    /// from a random source, because the screen then looks the same on every run and a rehearsal
    /// video matches the live one. None is near the centre, where the menu stands, so a ripple is
    /// seen arriving rather than starting under the glass.
    /// </summary>
    public static IReadOnlyList<(int X, int Y)> RippleOrigins { get; } = new[]
    {
        (160, 240),
        (840, 760),
        (900, 180),
        (120, 820),
        (520, 60),
    };

    /// <summary>
    /// The nebula's pan at an elapsed time, as permille of its overhang on each axis: 500 is centred,
    /// 0 and 1000 the two edges. A sine on each axis, so it starts centred and eases at each end
    /// rather than turning on the spot. A negative elapsed reads as 0.
    /// </summary>
    public static (int X, int Y) Drift(long elapsedMs)
    {
        var elapsed = Math.Max(0, elapsedMs);
        return (Sway(elapsed, DriftXPeriodMs), Sway(elapsed, DriftYPeriodMs));
    }

    /// <summary>
    /// The ripple under way at an elapsed time, or null between ripples and before the first. A
    /// ripple lasts <see cref="RippleMs"/> from <see cref="FirstRippleMs"/> plus a whole number of
    /// <see cref="RippleIntervalMs"/>, and spreads from the next of <see cref="RippleOrigins"/> in turn.
    /// </summary>
    public static RippleMoment? Ripple(long elapsedMs)
    {
        var since = elapsedMs - FirstRippleMs;
        if (since < 0)
        {
            return null;
        }

        var index = since / RippleIntervalMs;
        var into = since - (index * RippleIntervalMs);
        if (into >= RippleMs)
        {
            return null;
        }

        var (x, y) = RippleOrigins[(int)(index % RippleOrigins.Count)];
        return new RippleMoment((int)index, ShellMath.Permille(into, RippleMs), x, y);
    }

    private static int Sway(long elapsed, long period)
    {
        var phase = (double)(elapsed % period) / period;
        return 500 + (int)Math.Round(500 * Math.Sin(phase * 2 * Math.PI));
    }
}
