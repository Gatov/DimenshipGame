namespace Dimenship.Shell;

/// <summary>
/// Where a briefing panel is in its reveal. The order is the design's (publisher demo D3): the panel
/// rises, and only once it has settled does its line art come up off the projector (<see cref="ScanReveal"/>), then its text flickers on.
/// Append-only: a stage is read by name from the view.
/// </summary>
public enum GlassStage
{
    Rising,
    Tracing,
    Flickering,
    Settled,
}

/// <summary>
/// How long each stage of a briefing's reveal takes, in milliseconds. The numbers live here, in one
/// place with their tests beside them, so tuning them on the meeting laptop (D12) is a one-line edit
/// and not a hunt through the view for a literal. The first panel gets the full rise and later ones
/// about half (D3): a pace that repeated the first for every briefing would make the demo feel slow,
/// and D3 says it must never. That is why a later briefing's drawing comes up in half of
/// <see cref="ScanReveal.Ms"/> and not in all of it.
/// </summary>
public sealed record GlassPace(int RiseMs, int TraceMs, int FlickerMs)
{
    public static GlassPace First { get; } = new(1000, ScanReveal.Ms, 200);

    public static GlassPace Later { get; } = new(500, ScanReveal.Ms / 2, 120);
}

/// <summary>
/// One instant of a briefing's reveal: the stage and how far through each part of it the panel is, in
/// permille. A part not yet reached reads 0 and a part passed reads 1000, so a view can draw each part
/// from its own number without asking which stage it is in.
/// </summary>
public readonly record struct GlassMoment(GlassStage Stage, int RisePermille, int TracePermille, int FlickerPermille);

/// <summary>
/// The timing and the geometry of a briefing panel's reveal, as pure functions of elapsed frame
/// milliseconds (<see cref="FrameClock"/>). The view calls these every frame and draws what they
/// answer, so what it shows can be tested without an engine, and an animation that is a function of
/// elapsed time can be finished at once by passing a large one (D3: any click or key finishes it).
/// </summary>
public static class GlassMotion
{
    /// <summary>How far, as permille of a pane's width, each top corner is pulled in while it is tilted fully back.</summary>
    public const int TiltInsetPermille = 180;

    /// <summary>How much of a pane's height is lost, as permille, while it is tilted fully back and so seen edge-on.</summary>
    public const int ForeshortenPermille = 450;

    // Rows start spread over the first half of the flicker, so the last has blinked and settled well
    // before 1000 and the flicker has a quiet tail rather than ending on its last row's blink.
    private const int FlickerSpreadPermille = 500;
    private const int FlickerOnPermille = 150;
    private const int FlickerOffPermille = 100;

    /// <summary>
    /// The whole reveal in milliseconds. With no art the trace takes no time, because a stage with
    /// nothing to draw that still took its pace would be a pause the player waits through for nothing.
    /// </summary>
    public static long Total(GlassPace pace, bool hasArt) =>
        ShellMath.Duration(pace.RiseMs) + (hasArt ? ShellMath.Duration(pace.TraceMs) : 0) + ShellMath.Duration(pace.FlickerMs);

    /// <summary>
    /// The reveal at an elapsed time. Stages run back to back, a stage of no length is skipped and reads
    /// 1000 once passed, a negative elapsed reads as 0, and past the total the panel is settled. With no
    /// art the trace reads 1000 from the moment the rise ends.
    /// </summary>
    public static GlassMoment At(GlassPace pace, bool hasArt, long elapsedMs)
    {
        var elapsed = Math.Max(0, elapsedMs);
        var rise = ShellMath.Duration(pace.RiseMs);
        if (elapsed < rise)
        {
            return new GlassMoment(GlassStage.Rising, ShellMath.Permille(elapsed, rise), 0, 0);
        }

        var trace = hasArt ? ShellMath.Duration(pace.TraceMs) : 0;
        var intoTrace = elapsed - rise;
        if (intoTrace < trace)
        {
            return new GlassMoment(GlassStage.Tracing, 1000, ShellMath.Permille(intoTrace, trace), 0);
        }

        var flicker = ShellMath.Duration(pace.FlickerMs);
        var intoFlicker = intoTrace - trace;
        return intoFlicker < flicker
            ? new GlassMoment(GlassStage.Flickering, 1000, 1000, ShellMath.Permille(intoFlicker, flicker))
            : new GlassMoment(GlassStage.Settled, 1000, 1000, 1000);
    }

    /// <summary>
    /// The four corners (top-left, top-right, bottom-right, bottom-left, in that order) of the panel as it
    /// rises, in screen coordinates where Y grows downward and the rect is (X, Y, W, H). It is a pane
    /// tilted back and rising: eased out, so it is quick off the bottom edge and settles gently, with the
    /// bottom edge in its place throughout, the height foreshortened and grown up from the bottom edge,
    /// and each top corner pulled in by the tilt. At 1000 the corners are the target
    /// rect exactly, so the settled panel is the panel and not an approximation of it.
    /// </summary>
    public static (float X, float Y)[] Slab(
        (float X, float Y, float W, float H) target, int risePermille)
    {
        var t = Math.Clamp(risePermille, 0, 1000) / 1000f;
        var left = (1f - t) * (1f - t) * (1f - t); // 1 - p, with p = 1 - (1 - t)^3 the eased rise

        var bottom = target.Y + target.H;

        // Height is H * (1 - 0.45 * (1 - p)) grown up from the bottom edge, so the top sits at the
        // bottom minus it. Written as the target's top plus what was lost, so that at 1000 it is the
        // target's own Y with no float rounding of Y + H - H.
        var foreshortened = target.H * ((ForeshortenPermille / 1000f) * left);
        var top = target.Y + foreshortened;
        var inset = target.W * (TiltInsetPermille / 1000f) * left;

        return new[]
        {
            (target.X + inset, top),
            (target.X + target.W - inset, top),
            (target.X + target.W, bottom),
            (target.X, bottom),
        };
    }

    /// <summary>
    /// Whether a text row is lit at a point in the flicker. Row <c>r</c> of <c>n</c> starts at
    /// <c>s = r * 500 / n</c> permille and is on in <c>[s, s + 150)</c>, off in <c>[s + 150, s + 250)</c>
    /// and on from <c>s + 250</c>, so rows light top to bottom and each blinks once. At 1000 every row is
    /// on and at 0 none is, which is what keeps a finished panel from ending dark and a fresh one from
    /// opening lit. With no rows only the end reads on. A row outside <c>0..rows-1</c> is the caller's
    /// bug and is clamped to the nearest row rather than answered with a throw mid-frame.
    /// </summary>
    public static bool FlickerOn(int flickerPermille, int row, int rows)
    {
        if (flickerPermille >= 1000)
        {
            return true;
        }

        if (flickerPermille <= 0 || rows <= 0)
        {
            return false;
        }

        var start = Math.Clamp(row, 0, rows - 1) * FlickerSpreadPermille / rows;

        if (flickerPermille < start)
        {
            return false;
        }

        var into = flickerPermille - start;

        return into < FlickerOnPermille || into >= FlickerOnPermille + FlickerOffPermille;
    }
}
