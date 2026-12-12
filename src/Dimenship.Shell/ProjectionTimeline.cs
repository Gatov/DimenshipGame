namespace Dimenship.Shell;

/// <summary>
/// How a projection panel opens
/// (<c>docs/superpowers/specs/2026-12-12-projection-panel-and-campaign-intro-design.md</c>,
/// Decision 5).
/// </summary>
public enum ProjectionVariant
{
    /// <summary>Lift out of the origin, rise, flash, sweep, text. The first opening of a panel.</summary>
    Full,

    /// <summary>
    /// Upright at once, then flash, sweep and text. A panel already seen this session: the rise
    /// was worth a second the first time and is a wait every time after.
    /// </summary>
    Short,

    /// <summary>A fade and nothing else, for the reduce-motion setting.</summary>
    Reduced,
}

/// <summary>
/// The state of every part of a projection panel at one moment, each a permille of the way to
/// its settled value, except <see cref="FlashPermille"/>, which rises and falls back.
/// <para>
/// Input is two flags rather than one because opening and folding need them apart. While it
/// opens, the panel already blocks the shell (a click must not fall through to a card) but its
/// buttons are not yet live (nothing may be pressed half-seen). While it folds, it blocks nothing,
/// so a player who dismissed it is not held for a third of a second.
/// </para>
/// </summary>
public readonly record struct ProjectionFrame(
    int ScrimPermille,
    int PlatePermille,
    int LiftPermille,
    int TiltPermille,
    int FlashPermille,
    int SweepPermille,
    int TextPermille,
    bool BlocksShell,
    bool ButtonsLive,
    bool Done);

/// <summary>
/// A projection panel's motion as a pure function of milliseconds since it started opening or
/// folding. The view only asks for a frame and draws it, so the timing is tested here rather than
/// judged by eye, and skipping is not a code path of its own: it asks for the last frame.
/// <para>
/// Under a second in full, because the full variant is paid once per panel per session and
/// anything longer is a wait. There is no overshoot in any part: a plate that bounces past
/// upright is a toy, and the shell is a console. There is no flicker or glitch either, because in
/// a SCADA shell a fault look must mean a fault.
/// </para>
/// </summary>
public static class ProjectionTimeline
{
    /// <summary>The fold is faster than any opening: leaving should never cost what arriving did.</summary>
    public const int FoldMs = 320;

    private const int Settled = 1000;

    /// <summary>Every part settled and the buttons live. What any press during the opening jumps to.</summary>
    public static readonly ProjectionFrame Ready = new(
        ScrimPermille: Settled,
        PlatePermille: Settled,
        LiftPermille: Settled,
        TiltPermille: Settled,
        FlashPermille: 0,
        SweepPermille: Settled,
        TextPermille: Settled,
        BlocksShell: true,
        ButtonsLive: true,
        Done: true);

    /// <summary>Everything gone and nothing blocked. Where the fold ends.</summary>
    public static readonly ProjectionFrame Gone = new(0, 0, 0, 0, 0, 0, 0, false, false, true);

    /// <summary>How long the opening takes, which is also where a skip lands.</summary>
    public static int Duration(ProjectionVariant variant) => variant switch
    {
        ProjectionVariant.Full => 940,
        ProjectionVariant.Short => 260,
        ProjectionVariant.Reduced => 120,
        _ => throw new ArgumentOutOfRangeException(nameof(variant), variant, null),
    };

    /// <summary>The opening, <paramref name="elapsedMs"/> after it began.</summary>
    public static ProjectionFrame Opening(ProjectionVariant variant, int elapsedMs)
    {
        if (elapsedMs >= Duration(variant))
        {
            return Ready;
        }

        var t = Math.Max(0, elapsedMs);
        return variant switch
        {
            // The scrim deepens over the lift; the rise starts where the lift ends, then the
            // emitter flashes, the light sweeps up the glass, and the text arrives over the
            // sweep's last stretch.
            ProjectionVariant.Full => Frame(
                scrim: Linear(t, 0, 180),
                plate: Settled,
                lift: EaseOut(t, 0, 180),
                tilt: EaseOut(t, 180, 540),
                flash: Pulse(t, 540, 600),
                sweep: Linear(t, 600, 860),
                text: Linear(t, 780, 940)),
            ProjectionVariant.Short => Frame(
                scrim: Linear(t, 0, 120),
                plate: Settled,
                lift: Settled,
                tilt: Settled,
                flash: Pulse(t, 0, 60),
                sweep: Linear(t, 0, 200),
                text: Linear(t, 140, 260)),
            ProjectionVariant.Reduced => Frame(
                scrim: Linear(t, 0, 120),
                plate: Linear(t, 0, 120),
                lift: Settled,
                tilt: Settled,
                flash: 0,
                sweep: Settled,
                text: Linear(t, 0, 120)),
            _ => throw new ArgumentOutOfRangeException(nameof(variant), variant, null),
        };
    }

    /// <summary>
    /// The fold, <paramref name="elapsedMs"/> after dismissal. The content goes at once; the plate
    /// tips back to flat and then shrinks into its origin, the rise and the lift reversed. Under
    /// reduced motion it fades where it stands. The shell is released from the first frame.
    /// </summary>
    public static ProjectionFrame Folding(ProjectionVariant variant, int elapsedMs)
    {
        var length = variant == ProjectionVariant.Reduced ? Duration(ProjectionVariant.Reduced) : FoldMs;
        if (elapsedMs >= length)
        {
            return Gone;
        }

        var t = Math.Max(0, elapsedMs);
        var frame = variant == ProjectionVariant.Reduced
            ? Frame(
                scrim: Settled - Linear(t, 0, length),
                plate: Settled - Linear(t, 0, length),
                lift: Settled,
                tilt: Settled,
                flash: 0,
                sweep: 0,
                text: 0)
            : Frame(
                scrim: Settled - Linear(t, 0, length),
                plate: Settled,
                // The rise reversed: the eased curve run backwards starts slowly and falls fast,
                // which is how something tipping over looks.
                tilt: EaseOut(200 - t, 0, 200),
                lift: EaseOut(length - t, 0, length - 200),
                flash: 0,
                sweep: 0,
                text: 0);
        return frame with { BlocksShell = false, ButtonsLive = false, Done = false };
    }

    private static ProjectionFrame Frame(int scrim, int plate, int lift, int tilt, int flash, int sweep, int text) =>
        new(scrim, plate, lift, tilt, flash, sweep, text, BlocksShell: true, ButtonsLive: false, Done: false);

    /// <summary>Permille of the way from <paramref name="start"/> to <paramref name="end"/>, held at either end.</summary>
    private static int Linear(int t, int start, int end) =>
        t <= start ? 0 : t >= end ? Settled : (int)((long)(t - start) * Settled / (end - start));

    /// <summary>Ease-out cubic: fast away, slow to settle, and never past the end.</summary>
    private static int EaseOut(int t, int start, int end)
    {
        var x = Linear(t, start, end) / (double)Settled;
        var remaining = 1 - x;
        return (int)Math.Round(Settled * (1 - remaining * remaining * remaining));
    }

    /// <summary>Up to full at the midpoint of the window and back to nothing at its end.</summary>
    private static int Pulse(int t, int start, int end)
    {
        var x = Linear(t, start, end);
        return x <= Settled / 2 ? x * 2 : (Settled - x) * 2;
    }
}
