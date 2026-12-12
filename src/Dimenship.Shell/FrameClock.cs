namespace Dimenship.Shell;

/// <summary>
/// The one clock every reveal runs on: a frame's own delta, in whole milliseconds, capped. A
/// briefing's rise, a scene's trace and a crossfade used to keep three clocks, one capped, one
/// not, and one reading the wall (<c>Time.GetTicksMsec</c>). A load hitch could then spend the
/// uncapped trace unseen, and a <c>--write-movie</c> or <c>--fixed-fps</c> run, which renders
/// slower than real time on a fixed step, saw a fade finish in a frame or two of the video
/// because the wall clock had moved on while the frames had not. Summing this step is the only
/// way a reveal's progress can agree with the frames that were drawn.
/// </summary>
public static class FrameClock
{
    /// <summary>
    /// The most one frame may add. A hitch (a scene loading, a window drag) is a single huge delta,
    /// and spending it whole would finish a reveal in a frame nobody saw drawn part-way.
    /// </summary>
    public const long MaxStepMs = 100;

    /// <summary>
    /// A frame's delta in whole milliseconds, clamped to <c>0..MaxStepMs</c>. Never negative, so a
    /// reveal's sum cannot run backwards on a delta the engine reports below zero.
    /// </summary>
    public static long StepMs(double deltaSeconds)
    {
        var ms = (long)Math.Round(deltaSeconds * 1000d);
        return Math.Clamp(ms, 0, MaxStepMs);
    }
}
