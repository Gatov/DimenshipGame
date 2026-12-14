namespace Dimenship.Shell;

/// <summary>
/// How bright the base graph's selection halo is, a given time after the card was selected: one
/// pulse, then steady (launch holoscreen spec, Decision 3). Before it a selection was an accent
/// border and nothing else, which a player could miss, and the card the inspector is open on is
/// the one they need to find again.
/// <para>
/// One pulse and never a loop. A halo that kept breathing would be motion on the graph that
/// means nothing, beside belt pips whose motion is a reading, and the eye would learn to ignore
/// both. Steady afterwards rather than gone, because the halo is the selection's signal for as
/// long as the selection stands, not a notification of it.
/// </para>
/// <para>
/// A function of elapsed time, as the reveal rules are, so the card sums
/// <see cref="FrameClock.StepMs"/> and asks; a skipped frame or a paused clock cannot leave the
/// halo at a strength these numbers do not describe. Both constants were tuned on screen, and
/// the tests read them rather than repeating them, so retuning is a one-line edit.
/// </para>
/// </summary>
public static class SelectionHalo
{
    /// <summary>How long the pulse takes to settle, in milliseconds of frame time.</summary>
    public const int PulseMs = 600;

    /// <summary>The settled strength, in permille of the pulse's peak.</summary>
    public const int SteadyPermille = 600;

    /// <summary>
    /// 1000 at the moment of selection, falling linearly to <see cref="SteadyPermille"/> at
    /// <see cref="PulseMs"/> and holding there. A negative time reads as the moment of selection,
    /// so a clock that has not started cannot read brighter than the peak.
    /// </summary>
    public static int StrengthPermille(long sinceSelectedMs)
    {
        if (sinceSelectedMs <= 0)
        {
            return 1000;
        }

        if (sinceSelectedMs >= PulseMs)
        {
            return SteadyPermille;
        }

        return (int)(1000 - ((1000 - SteadyPermille) * sinceSelectedMs / PulseMs));
    }
}
