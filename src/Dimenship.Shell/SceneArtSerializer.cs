namespace Dimenship.Shell;

/// <summary>
/// A mission scene's illustration and where each named place sits on it, in the artwork's own
/// coordinates, so the drawing and the glyphs walking it scale together. Placement only: which
/// places a trip visits, and when, is the timeline's, so no edit to this file can change what a
/// trip does — only where on the drawing it is seen to happen.
/// </summary>
/// <param name="Canvas">The artwork's <c>viewBox</c> size.</param>
/// <param name="Places">Every named place, by the id a timeline uses for it.</param>
public sealed record SceneArt(
    string Scene,
    string Artwork,
    (int Width, int Height) Canvas,
    IReadOnlyDictionary<string, (int X, int Y)> Places);

/// <summary>Outcome of reading one scene placement file. <see cref="Art"/> is null exactly when there are warnings.</summary>
public sealed record SceneArtLoadResult(SceneArt? Art, IReadOnlyList<string> Warnings);

/// <summary>
/// Reads a mission scene's placement file (<c>assets/missions/scenes/{scene}.json</c>) on
/// <see cref="FrameArtSerializer"/>'s contract: every degraded input produces warnings rather than
/// an exception, because a broken scene is a presentation problem and the vessel must keep running
/// without its animation (publisher demo spec D11).
/// <para>
/// A problem yields <b>no</b> scene rather than a partial one. A glyph drawn at a defaulted origin
/// would read as the bot walking somewhere the drawing does not show, and nobody watching could
/// tell that from the intended route; a panel with no scene says plainly that there is none.
/// </para>
/// <para>
/// Every DTO field is nullable so a missing one is reported rather than read as zero, unknown
/// fields are rejected so a misspelt <c>lnading</c> coordinate is not silently ignored, and
/// coordinates are integers so a fractional one fails parsing rather than being rounded somewhere
/// nobody sees. Every scene must place <c>approach</c> and <c>landing</c>, because every trip's
/// craft flies in along one and sets down on the other, whatever its site.
/// </para>
/// </summary>
public static class SceneArtSerializer
{
    /// <summary>The place every scene's craft flies in from.</summary>
    public const string Approach = "approach";

    /// <summary>The place every scene's craft sets down on, and every bot starts and ends at.</summary>
    public const string Landing = "landing";

    private sealed record Dto(
        string? Notes,
        string? Scene,
        string? Artwork,
        ArtSidecar.SizeDto? Canvas,
        Dictionary<string, ArtSidecar.PointDto?>? Places);

    public static SceneArtLoadResult Load(string? json)
    {
        if (ArtSidecar.Parse<Dto>(json, out var failure) is not { } dto)
        {
            return new SceneArtLoadResult(null, new[] { failure! });
        }

        var warnings = new List<string>();
        var scene = ArtSidecar.Required(dto.Scene, "scene", warnings);
        var artwork = ArtSidecar.Required(dto.Artwork, "artwork", warnings);
        var canvas = ArtSidecar.ReadCanvas(dto.Canvas, warnings);
        var places = ReadPlaces(dto.Places, canvas, warnings);

        return warnings.Count > 0 || scene is null || artwork is null || canvas is null
            ? new SceneArtLoadResult(null, warnings)
            : new SceneArtLoadResult(new SceneArt(scene, artwork, canvas.Value, places), warnings);
    }

    /// <summary>
    /// Reads the places in the file's order. A place outside the canvas is refused rather than
    /// clamped to its edge, because clamping would draw a glyph somewhere the artist never put
    /// anything and the file would still read as correct.
    /// </summary>
    private static IReadOnlyDictionary<string, (int X, int Y)> ReadPlaces(
        Dictionary<string, ArtSidecar.PointDto?>? dtos, (int Width, int Height)? canvas, List<string> warnings)
    {
        var places = new Dictionary<string, (int X, int Y)>();

        if (dtos is null)
        {
            warnings.Add("placement names no places");
            return places;
        }

        foreach (var (id, dto) in dtos)
        {
            if (!ArtSidecar.IdPattern.IsMatch(id))
            {
                warnings.Add($"place id '{id}' is not a valid id");
                continue;
            }

            if (ArtSidecar.Point(dto, $"place '{id}'", warnings) is not { } point)
            {
                continue;
            }

            if (canvas is { } c && (point.X < 0 || point.Y < 0 || point.X > c.Width || point.Y > c.Height))
            {
                warnings.Add($"place '{id}' ({point.X}, {point.Y}) lies outside the {c.Width}x{c.Height} canvas");
                continue;
            }

            places.Add(id, point);
        }

        foreach (var required in new[] { Approach, Landing })
        {
            if (!dtos.ContainsKey(required))
            {
                warnings.Add($"scene places no {required}");
            }
        }

        return places;
    }

}

/// <summary>
/// Where a glyph stands between two places. Integer and clamped, so a timeline's permille is the
/// only fraction there is, and a clock read a little past the end of an event leaves the glyph on
/// its destination rather than overshooting it.
/// </summary>
public static class ScenePoint
{
    /// <summary>
    /// The point <paramref name="permille"/> thousandths of the way from <paramref name="from"/> to
    /// <paramref name="to"/>, with <paramref name="permille"/> clamped to 0–1000. Exactly
    /// <paramref name="from"/> at 0 and exactly <paramref name="to"/> at 1000.
    /// </summary>
    public static (int X, int Y) Lerp((int X, int Y) from, (int X, int Y) to, int permille)
    {
        var p = Math.Clamp(permille, 0, 1000);
        return (Step(from.X, to.X, p), Step(from.Y, to.Y, p));
    }

    private static int Step(int from, int to, int permille) => (int)(from + ((long)to - from) * permille / 1000);
}
