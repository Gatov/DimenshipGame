namespace Dimenship.Shell;

/// <summary>
/// One instant of a glass plate's reveal: where the glass is (<see cref="Glass"/>) and where the
/// plate drawn on it is (<see cref="Plate"/>). Each part is read from its own number, as
/// <see cref="GlassMoment"/>'s are, so a moment that jumps to the end lands every part in place.
/// </summary>
public readonly record struct GlassPlateMoment(GlassMoment Glass, PlateMoment Plate)
{
    /// <summary>Whether the glass has settled and the plate has played out: when the plate's button shows.</summary>
    public bool Done => Glass.Stage == GlassStage.Settled && Plate.Done;
}

/// <summary>
/// A story plate played on rising glass, as the campaign intro is: the briefing's rise
/// (<see cref="GlassMotion"/>) and then the plate's drawings and sentences in turn
/// (<see cref="PlateSequence"/>), back to back, as one pure function of elapsed frame milliseconds
/// (<see cref="FrameClock"/>).
/// <para>
/// The two are composed rather than a third timing written beside them, so the intro rises exactly
/// as a briefing does and its drawings come up exactly as the demo's intro plate's do: a pace tuned
/// for one reaches the other. The glass's own trace takes no time here, because the plate's
/// drawings are traced by the plate, step by step, and a briefing's single art strip is not the
/// shape of a story. Its flicker still runs, for the rows the glass carries around the plate
/// (the heading above, the footer below), which light before the first drawing begins.
/// </para>
/// </summary>
public static class GlassPlateMotion
{
    /// <summary>The whole reveal in milliseconds: the glass's rise and flicker, then the plate, with a
    /// chat's holds when it is one (<see cref="PlateSequence.Total"/>).</summary>
    public static long Total(GlassPace glass, PlatePace plate, int arts, int lines, IReadOnlyList<int>? holdsMs = null) =>
        GlassMotion.Total(glass, hasArt: false) + PlateSequence.Total(plate, arts, lines, holdsMs);

    /// <summary>
    /// The reveal at an elapsed time. Before the glass settles the plate reads as not begun (step 0,
    /// nothing traced); from then on it is the plate <c>elapsed - glass</c> into its sequence. A
    /// negative elapsed reads as 0, and past <see cref="Total"/> everything is done.
    /// </summary>
    public static GlassPlateMoment At(
        GlassPace glass, PlatePace plate, int arts, int lines, long elapsedMs, IReadOnlyList<int>? holdsMs = null)
    {
        var elapsed = Math.Max(0, elapsedMs);
        var settles = GlassMotion.Total(glass, hasArt: false);
        var glassMoment = GlassMotion.At(glass, hasArt: false, elapsed);

        var plateMoment = elapsed < settles
            ? new PlateMoment(0, 0, 0, false)
            : PlateSequence.At(plate, arts, lines, elapsed - settles, holdsMs);

        return new GlassPlateMoment(glassMoment, plateMoment);
    }
}
