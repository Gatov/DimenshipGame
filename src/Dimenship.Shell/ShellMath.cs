namespace Dimenship.Shell;

/// <summary>
/// Small numbers the shell draws from, worked out once. Before this, each meter worked out its own
/// share of a track: the base graph's cards, the inspector and the energy budget held four copies
/// of one clamp, two of which tested the denominator as <c>== 0</c> and two as <c>&lt;= 0</c>.
/// </summary>
public static class ShellMath
{
    /// <summary>
    /// How much of a bar <paramref name="amount"/> fills out of <paramref name="capacity"/>, from 0
    /// to 1. An empty bar rather than a division whenever there is no denominator. Clamped rather
    /// than trusted: a scenario may seed a storage over its own capacity, and a bar drawn past its
    /// track would be a rendering fault on screen. A storage's fill, already a permille of one
    /// shared volume, is passed with the full-hold permille as its capacity.
    /// </summary>
    public static float Fill(long amount, long capacity) =>
        capacity <= 0 ? 0f : Math.Clamp((float)((double)amount / capacity), 0f, 1f);

    /// <summary>
    /// An authored length of time in milliseconds, never below zero: a pace tuned to a negative
    /// stage would otherwise run the reveal backwards. The briefing's rise and a plate's steps both
    /// read their paces through this, so the two cannot disagree on what a bad number means.
    /// </summary>
    public static long Duration(int ms) => Math.Max(0, ms);

    /// <summary>
    /// How far <paramref name="into"/> is through <paramref name="of"/>, in permille. A stage of no
    /// length is already finished (1000), never a division by zero, which is how a pace with a stage
    /// tuned to zero skips it rather than stalls on it.
    /// </summary>
    public static int Permille(long into, long of) => of <= 0 ? 1000 : (int)(into * 1000 / of);

    /// <summary>
    /// <paramref name="x"/>, held to 0 to 1, eased at both ends (smoothstep): what comes up and goes by it neither starts
    /// nor stops with a jerk.
    /// </summary>
    public static float Smooth(float x)
    {
        var t = Math.Clamp(x, 0f, 1f);
        return t * t * (3f - (2f * t));
    }

    /// <summary><see cref="Smooth(float)"/> for a frame or a view that moves, which is worked out in doubles: gentler to write than <see cref="HoverFlight.Ease"/>, whose speed an actor's lean is read from.</summary>
    public static double Smooth(double u)
    {
        u = Math.Clamp(u, 0, 1);
        return u * u * (3 - (2 * u));
    }
}
