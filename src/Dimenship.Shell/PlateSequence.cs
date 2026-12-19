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
/// How long a chat's message stays before the next one comes (demo wins Mara over spec, Decision 4). A plate's sentences
/// share one hold; a chat's lines run from four words to twenty, and one hold for all would leave the short ones standing
/// and rush the long ones. The two numbers are tuned here, in one line each.
/// </summary>
public static class ChatPace
{
    /// <summary>Reading time for a character.</summary>
    public const int PerCharacterMs = 45;

    /// <summary>The least a message stays, so a line of two words is still seen to arrive.</summary>
    public const int LeastMs = 1_200;

    /// <summary>The hold after a message of <paramref name="characters"/> characters.</summary>
    public static int HoldMs(int characters) => Math.Max(LeastMs, Math.Max(0, characters) * PerCharacterMs);
}

/// <summary>
/// One instant of a plate's sequence. <see cref="Step"/> is the step under way, whose drawing and
/// sentence are the current ones; earlier drawings are whole and earlier sentences on. When
/// <see cref="Done"/> it is one past the last step and both permille read 1000.
/// <see cref="HoldMs"/> is how far into the step's hold the moment is, 0 until its sentence is
/// whole: what a drawing that acts after it is read (<see cref="PlateShift"/>) is timed from.
/// </summary>
public readonly record struct PlateMoment(int Step, int TracePermille, int FlickerPermille, bool Done, long HoldMs = 0);

/// <summary>
/// The timing of a plate drawing's shift layer leaving (<see cref="SvgShiftLayer"/>): the intro's
/// third drawing is the vessel, and its sentence says it shifted out of the world, so once the
/// sentence is read the vessel goes, under the same contracting ripple the craft leaves a station by.
/// It plays in the hold after its own sentence, so the plate's length does not change and a step's
/// drawing is still traced before its sentence; a step already past, and a finished plate, show it
/// gone.
/// </summary>
public static class PlateShift
{
    /// <summary>How long after the sentence is whole the shift begins, so the sentence is seen first.</summary>
    public const int DelayMs = 250;

    /// <summary>How long the shift takes, from the first ripple to the vessel gone.</summary>
    public const int ShiftMs = 1200;

    /// <summary>
    /// How far a drawing <paramref name="drawing"/> is through its shift at <paramref name="moment"/>,
    /// in permille: 1000 for a drawing whose step is past, 0 for one whose step is to come, and
    /// read from the hold for the step under way.
    /// </summary>
    public static int Permille(PlateMoment moment, int drawing)
    {
        if (moment.Done || drawing < moment.Step)
        {
            return 1000;
        }

        if (drawing > moment.Step)
        {
            return 0;
        }

        return moment.HoldMs <= DelayMs ? 0 : Math.Min(1000, ShellMath.Permille(moment.HoldMs - DelayMs, ShiftMs));
    }
}

/// <summary>
/// The timing of a story plate's drawings and sentences, as pure functions of elapsed frame
/// milliseconds (<see cref="FrameClock"/>; the intro is "line-art silhouettes drawn on in sequence,
/// one sentence at a time", D1).
/// There are <c>max(arts, lines)</c> steps, so a plate with more sentences than drawings, or the reverse,
/// plays all of both rather than dropping the extras. Step <c>i</c> traces drawing <c>i</c> if there is
/// one, then flickers sentence <c>i</c> if there is one, then holds, except after the last step, where a
/// hold would only be a pause before a button the player is already waiting to press.
/// </summary>
public static class PlateSequence
{
    /// <summary>
    /// The whole sequence in milliseconds, with no hold after the last step. <paramref name="holdsMs"/> is a chat's: the
    /// hold after step <c>i</c>, in place of the pace's one hold for all (<see cref="ChatPace"/>). Null, and a step past
    /// its end, hold as a plate does.
    /// </summary>
    public static long Total(PlatePace pace, int arts, int lines, IReadOnlyList<int>? holdsMs = null)
    {
        var steps = Steps(arts, lines);
        if (steps == 0)
        {
            return 0;
        }

        long total = 0;
        for (var step = 0; step < steps; step++)
        {
            total += Active(pace, step < arts, step < lines) + (step == steps - 1 ? 0 : Hold(pace, holdsMs, step));
        }

        return total;
    }

    /// <summary>
    /// The sequence at an elapsed time; a negative elapsed reads as 0. A part of a step with nothing to
    /// show (no drawing, no sentence) or of no length reads 1000 once its turn has come, and 0 before it,
    /// so a step's drawing never waits on a sentence that is not there. With no drawings and no
    /// sentences the sequence is done at once.
    /// </summary>
    public static PlateMoment At(PlatePace pace, int arts, int lines, long elapsedMs, IReadOnlyList<int>? holdsMs = null)
    {
        var steps = Steps(arts, lines);
        var elapsed = Math.Max(0, elapsedMs);

        if (elapsed >= Total(pace, arts, lines, holdsMs))
        {
            return new PlateMoment(steps, 1000, 1000, true);
        }

        var start = 0L;

        for (var step = 0; step < steps; step++)
        {
            var hasArt = step < arts;
            var hasLine = step < lines;
            var active = Active(pace, hasArt, hasLine);
            var into = elapsed - start;
            var hold = Hold(pace, holdsMs, step);

            if (into < active + (step == steps - 1 ? 0 : hold))
            {
                var trace = hasArt ? ShellMath.Duration(pace.TraceMs) : 0;

                if (into < trace)
                {
                    return new PlateMoment(step, ShellMath.Permille(into, trace), 0, false);
                }

                var flicker = hasLine ? ShellMath.Duration(pace.FlickerMs) : 0;
                var intoFlicker = into - trace;

                return intoFlicker < flicker
                    ? new PlateMoment(step, 1000, ShellMath.Permille(intoFlicker, flicker), false)
                    : new PlateMoment(step, 1000, 1000, false, into - active);
            }

            start += active + hold;
        }

        return new PlateMoment(steps, 1000, 1000, true);
    }

    private static long Hold(PlatePace pace, IReadOnlyList<int>? holdsMs, int step) =>
        ShellMath.Duration(holdsMs is not null && step < holdsMs.Count ? holdsMs[step] : pace.HoldMs);

    private static int Steps(int arts, int lines) => Math.Max(Math.Max(0, arts), Math.Max(0, lines));

    private static long Active(PlatePace pace, bool hasArt, bool hasLine) =>
        (hasArt ? ShellMath.Duration(pace.TraceMs) : 0) + (hasLine ? ShellMath.Duration(pace.FlickerMs) : 0);
}
