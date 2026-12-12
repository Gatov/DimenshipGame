namespace Dimenship.Shell;

/// <summary>
/// How long a story plate spends on each part of a step, in milliseconds: tracing its drawing, then
/// flickering on its sentence, then holding so the sentence can be read. Like <see cref="GlassPace"/>
/// the numbers live here so tuning them on the meeting laptop (D12) is a one-line edit with its tests
/// beside it.
/// </summary>
public sealed record PlatePace(int TraceMs, int FlickerMs, int HoldMs)
{
    public static PlatePace Default { get; } = new(700, 150, 1800);
}

/// <summary>
/// One instant of a plate's sequence. <see cref="Step"/> is the step under way, whose drawing and
/// sentence are the current ones; earlier drawings are whole and earlier sentences on. When
/// <see cref="Done"/> it is one past the last step and both permille read 1000.
/// </summary>
public readonly record struct PlateMoment(int Step, int TracePermille, int FlickerPermille, bool Done);

/// <summary>
/// The timing of a story plate's drawings and sentences, as pure functions of elapsed wall-clock
/// milliseconds (the intro is "line-art silhouettes drawn on in sequence, one sentence at a time", D1).
/// There are <c>max(arts, lines)</c> steps, so a plate with more sentences than drawings, or the reverse,
/// plays all of both rather than dropping the extras. Step <c>i</c> traces drawing <c>i</c> if there is
/// one, then flickers sentence <c>i</c> if there is one, then holds, except after the last step, where a
/// hold would only be a pause before a button the player is already waiting to press.
/// </summary>
public static class PlateSequence
{
    /// <summary>The whole sequence in milliseconds, with no hold after the last step.</summary>
    public static long Total(PlatePace pace, int arts, int lines)
    {
        var steps = Steps(arts, lines);
        if (steps == 0)
        {
            return 0;
        }

        long total = Math.Max(0, steps - 1) * Len(pace.HoldMs);
        for (var step = 0; step < steps; step++)
        {
            total += Active(pace, step < arts, step < lines);
        }

        return total;
    }

    /// <summary>
    /// The sequence at an elapsed time; a negative elapsed reads as 0. A part of a step with nothing to
    /// show (no drawing, no sentence) or of no length reads 1000 once its turn has come, and 0 before it,
    /// so a step's drawing never waits on a sentence that is not there. With no drawings and no
    /// sentences the sequence is done at once.
    /// </summary>
    public static PlateMoment At(PlatePace pace, int arts, int lines, long elapsedMs)
    {
        var steps = Steps(arts, lines);
        var elapsed = Math.Max(0, elapsedMs);

        if (elapsed >= Total(pace, arts, lines))
        {
            return new PlateMoment(steps, 1000, 1000, true);
        }

        var hold = Len(pace.HoldMs);
        var start = 0L;

        for (var step = 0; step < steps; step++)
        {
            var hasArt = step < arts;
            var hasLine = step < lines;
            var active = Active(pace, hasArt, hasLine);
            var into = elapsed - start;

            if (into < active + (step == steps - 1 ? 0 : hold))
            {
                var trace = hasArt ? Len(pace.TraceMs) : 0;

                if (into < trace)
                {
                    return new PlateMoment(step, Share(into, trace), 0, false);
                }

                var flicker = hasLine ? Len(pace.FlickerMs) : 0;
                var intoFlicker = into - trace;

                return new PlateMoment(step, 1000, intoFlicker < flicker ? Share(intoFlicker, flicker) : 1000, false);
            }

            start += active + hold;
        }

        return new PlateMoment(steps, 1000, 1000, true);
    }

    private static int Steps(int arts, int lines) => Math.Max(Math.Max(0, arts), Math.Max(0, lines));

    private static long Active(PlatePace pace, bool hasArt, bool hasLine) =>
        (hasArt ? Len(pace.TraceMs) : 0) + (hasLine ? Len(pace.FlickerMs) : 0);

    private static long Len(int ms) => Math.Max(0, ms);

    private static int Share(long into, long of) => of <= 0 ? 1000 : (int)(into * 1000 / of);
}
