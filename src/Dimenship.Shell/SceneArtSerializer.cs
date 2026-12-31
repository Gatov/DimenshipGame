namespace Dimenship.Shell;

/// <summary>
/// A mission scene's illustration and where each named place sits on it, in the artwork's own
/// coordinates, so the drawing and the glyphs walking it scale together. Placement only: which
/// places a trip visits, and when, is the timeline's, so no edit to this file can change what a
/// trip does — only where on the drawing it is seen to happen.
/// </summary>
/// <param name="Canvas">The artwork's <c>viewBox</c> size.</param>
/// <param name="Places">Every named place, by the id a timeline uses for it.</param>
/// <param name="ViewHeight">
/// The tallest window of the canvas a viewer shows, in canvas units, or null for the whole height
/// (<see cref="PointOfInterest.Frame"/>). The corridor sets it for its camera, and the
/// ships' scenes for what is shown of them with nobody there. A trip to a field is framed by who is there (<see cref="TripFrame"/>) and never asks.
/// </param>
/// <param name="Ghost">
/// Whether the craft shows as little as it ever does, two faint copies behind the scene's lines and no ring (<c>craft: "ghost"</c>), in
/// place of holding station half there, as it does wherever a scene says nothing (World Rules §4.2). The scene's to say, because it is
/// about the place: nothing the player owns may stand in the corridor.
/// </param>
/// <param name="FocusY">
/// The height a viewer's window is centred on, or null to follow the action's own. The corridor sets it: its bot works at
/// the very top, and a window centred on it would show the ceiling and lose the floor the cleaner walks on.
/// </param>
/// <param name="Lights">The ceiling lights drawn in the artwork, for the stage to light and for the bot to pass for one, or null.</param>
public sealed record SceneArt(
    string Scene,
    string Artwork,
    (int Width, int Height) Canvas,
    IReadOnlyDictionary<string, (int X, int Y)> Places,
    int? ViewHeight = null,
    bool Ghost = false,
    int? FocusY = null,
    SceneLights? Lights = null)
{
    /// <summary>
    /// The window of <paramref name="shape"/> to show of the scene with nobody on it: about its <see cref="SceneArtSerializer.Ship"/> where it places
    /// one, else about <paramref name="otherwise"/>, else about the middle of the drawing. The launch screen shows a site twice, small in its list
    /// and large at the end of the flight plan, and asks here for both. A host that chose for itself would frame the middle, where a scene need not
    /// have drawn anything: the wreck stands well to the left of it, and its window would be empty. A window about a ship is no taller than
    /// <see cref="ViewHeight"/>, or a drawing with room above and below its ship would show it small in a great deal of nothing.
    /// </summary>
    public (int X, int Y, int Width, int Height) WindowAtRest((int Width, int Height) shape, (int X, int Y)? otherwise = null)
    {
        return Places.TryGetValue(SceneArtSerializer.Ship, out var ship)
            ? PointOfInterest.Frame(Canvas, ship, shape, ViewHeight)
            : PointOfInterest.Frame(Canvas, otherwise ?? (Canvas.Width / 2, Canvas.Height / 2), shape);
    }
}

/// <summary>
/// The scene's ceiling lights: domes (<see cref="DomeShape"/>) hung from the line at <see cref="Y"/>, one at each x of
/// <see cref="At"/>. The artwork draws them and the stage lights them. Their size is not the scene's to say: the bot passes
/// for one, so a light of another size here would be one it could not copy.
/// </summary>
public sealed record SceneLights(int Y, IReadOnlyList<int> At);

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
/// nobody sees. Every scene must place <c>landing</c>, because every trip's craft shifts in and
/// out there, whatever its site. There is no <c>approach</c> any more: a craft that moves by
/// dimensional shift appears at its station and never flies in (rift mining animation spec,
/// Decision 7), so a scene that still places one is placing a point nothing stands on, which is
/// allowed and harmless.
/// </para>
/// </summary>
public static class SceneArtSerializer
{
    /// <summary>The place every scene's craft shifts in and holds station at, and every bot starts and ends at.</summary>
    public const string Landing = "landing";

    /// <summary>The place of the ship a site is about, on a scene that has one. It is what such a site is looked at for (<see cref="SceneArt.WindowAtRest"/>).</summary>
    public const string Ship = "ship";

    private const string Standing = "standing", Ghost = "ghost";

    private sealed record Dto(
        string? Notes,
        string? Scene,
        string? Artwork,
        ArtSidecar.SizeDto? Canvas,
        Dictionary<string, ArtSidecar.PointDto?>? Places,
        int? ViewHeight,
        string? Craft,
        int? FocusY,
        LightsDto? Lights);

    private sealed record LightsDto(int? Y, List<int>? At);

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
        if (OffCanvas(dto.ViewHeight, 1, canvas))
        {
            warnings.Add($"viewHeight {dto.ViewHeight} is not between 1 and the canvas's height");
        }

        if (OffCanvas(dto.FocusY, 0, canvas))
        {
            warnings.Add($"focusY {dto.FocusY} lies outside the canvas");
        }

        var lights = ReadLights(dto.Lights, canvas, warnings);
        if (dto.Craft is not (null or Standing or Ghost))
        {
            warnings.Add($"craft '{dto.Craft}' is neither '{Standing}' nor '{Ghost}'");
        }

        return warnings.Count > 0 || scene is null || artwork is null || canvas is null
            ? new SceneArtLoadResult(null, warnings)
            : new SceneArtLoadResult(
                new SceneArt(scene, artwork, canvas.Value, places, dto.ViewHeight, dto.Craft == Ghost, dto.FocusY, lights), warnings);
    }

    /// <summary>
    /// Whether one of the window's optional heights is given and is under <paramref name="least"/> or past the canvas. It is
    /// refused, because it would be clamped somewhere nobody sees and the file would still read as correct.
    /// </summary>
    private static bool OffCanvas(int? height, int least, (int Width, int Height)? canvas) =>
        height < least || (canvas is { } c && height > c.Height);

    /// <summary>The optional lights. A light half off the canvas is refused, because the bot would copy it.</summary>
    private static SceneLights? ReadLights(LightsDto? dto, (int Width, int Height)? canvas, List<string> warnings)
    {
        if (dto is null)
        {
            return null;
        }

        if (dto is not { Y: { } y, At: { Count: > 0 } at })
        {
            warnings.Add("lights must give y and at");
            return null;
        }

        if (canvas is { } c && (y < 0 || y + DomeShape.Depth > c.Height || at.Any(x => x < 0 || x > c.Width)))
        {
            warnings.Add($"lights hang outside the {c.Width}x{c.Height} canvas");
            return null;
        }

        return new SceneLights(y, at);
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

            if (canvas is { } c && !ArtSidecar.On(point, c))
            {
                warnings.Add($"place '{id}' ({point.X}, {point.Y}) lies outside the {c.Width}x{c.Height} canvas");
                continue;
            }

            places.Add(id, point);
        }

        if (!dtos.ContainsKey(Landing))
        {
            warnings.Add($"scene places no {Landing}");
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
