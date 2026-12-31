namespace Dimenship.Shell;

/// <summary>
/// How a trip's field comes into sight (seeded rock field spec, Decision 9): a scan ring spreads from the craft over a
/// second as it arrives, and each rock fades in as the ring passes it.
/// <para>
/// <b>Only an arrival that is watched plays it.</b> A feed opened in the middle of a trip, or a replay scrubbed into one,
/// is shown a field the craft found long ago, and a ring there would report something that did not happen. So this holds
/// whether the craft had arrived, beside its own milliseconds, and is bound afresh wherever the moment jumped, a jump on
/// from the ring's own second included.
/// </para>
/// <para>
/// It runs on frame time (<see cref="FrameClock.StepMs"/>) and not on the trip's, unlike the dust: on the trip's a player
/// who paused as the craft arrived would be left with half a field, and at ×30 the ring would be over in two frames.
/// </para>
/// </summary>
public sealed class FieldReveal
{
    /// <summary>How long the ring takes to pass the farthest rock, in frame milliseconds.</summary>
    public const int DurationMs = 1000;

    /// <summary>How far behind the ring a rock is at its full strength, in scene units.</summary>
    private const float Fade = 60f;

    /// <summary>
    /// How far a moment may be from the last one drawn and still follow from it, in milli-ticks: more than the longest step a frame
    /// takes (<see cref="FrameClock.MaxStepMs"/> at ×30 is three ticks), and less than a scrub is likely to land on.
    /// </summary>
    private const long WatchedMilliTicks = 5_000;

    private bool _arrived;
    private long _ms;

    /// <summary>Milli-ticks from the arrival to the last moment drawn, 0 for any before it.</summary>
    private long _sinceArrival;

    /// <summary>Whether a moment drawn after another, both in milli-ticks from the arrival, is one nobody watched the trip come to: a scrub, or a demo's jump.</summary>
    public static bool IsJump(long fromMilliTick, long toMilliTick) => Math.Abs(toMilliTick - fromMilliTick) > WatchedMilliTicks;

    /// <summary>How far the reveal has got: 0 while the field is unseen, 1000 once every rock is there.</summary>
    public int Permille => _arrived ? (int)(_ms * 1000 / DurationMs) : 0;

    /// <summary>
    /// Takes the moment about to be drawn, <paramref name="sinceArrival"/> milli-ticks past the arrival (0 for any before
    /// it). One nobody watched the trip come to starts afresh, with all of the field or none of it: one that
    /// <paramref name="follows"/> no other, as a still and the first of a trip do, and one past the arrival that is a jump
    /// from the last.
    /// </summary>
    public void Present(bool arrived, long sinceArrival, bool follows)
    {
        if (!follows || (arrived && IsJump(_sinceArrival, sinceArrival)))
        {
            _arrived = arrived;
            _ms = arrived ? DurationMs : 0;
        }

        _sinceArrival = sinceArrival;
    }

    /// <summary>
    /// A frame of <paramref name="ms"/> on a trip whose craft has <paramref name="arrived"/> or not.
    /// <paramref name="still"/> is reduce motion, which has the rocks there at once and no ring.
    /// </summary>
    public void Step(bool arrived, long ms, bool still)
    {
        _arrived = arrived;
        _ms = !arrived ? 0 : still ? DurationMs : Math.Min(DurationMs, _ms + Math.Max(0, ms));
    }

    /// <summary>The ring's radius about the craft, in scene units, for a field whose farthest rock is <paramref name="farthest"/> from it.</summary>
    public float Radius(float farthest) => (farthest + Fade) * Permille / 1000f;

    /// <summary>How strongly a rock <paramref name="distance"/> from the craft is drawn, 0 ahead of the ring to 1 well behind it.</summary>
    public float Shown(float distance, float farthest) =>
        Permille >= 1000 ? 1f : Math.Clamp((Radius(farthest) - distance) / Fade, 0f, 1f);

    /// <summary>The ring's strength, 0 to 1: it leaves the craft at its brightest and is gone as it passes the last rock.</summary>
    public float RingAlpha => _arrived ? 1f - MathF.Pow(Permille / 1000f, 3f) : 0f;
}
