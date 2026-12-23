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
/// (<see cref="PointOfInterest.Frame"/>). The Rift sets it so a small miner is seen close
/// (<c>2026-12-14-rift-mining-animation-design.md</c>, Decision 2); the corridor does not.
/// </param>
/// <param name="Rocks">The scene's rocks the stage draws as actors, in the file's order, which is the order their spin is drawn from.</param>
/// <param name="Ghost">
/// Whether the craft stays in the stratum next door and is only seen through (<c>craft: "ghost"</c>), in place of standing
/// at its station. The scene's to say, because it is about the place: nothing the player owns may stand in the corridor.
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
    IReadOnlyList<SceneRock>? Rocks = null,
    bool Ghost = false,
    int? FocusY = null,
    SceneLights? Lights = null)
{
    /// <summary>The scene's rocks, none if the file lists none.</summary>
    public IReadOnlyList<SceneRock> Rocks { get; init; } = Rocks ?? Array.Empty<SceneRock>();
}

/// <summary>
/// The scene's ceiling lights: domes <see cref="Width"/> wide and <see cref="Depth"/> deep hung from the line at
/// <see cref="Y"/>, one at each x of <see cref="At"/>. The artwork draws them and the stage lights them, so the numbers are
/// here once, and a disguised bot takes its size and its height from them.
/// </summary>
public sealed record SceneLights(int Y, int Width, int Depth, IReadOnlyList<int> At);

/// <summary>
/// One rock the stage draws as an actor rather than as part of the scene's artwork, so it can be
/// cut apart, collected away and turned (rift mining animation spec, Decision 4). It stands on
/// <see cref="Place"/>, is drawn as the pebble <see cref="Shape"/> names
/// (<c>assets/missions/rocks/{shape}.svg</c>) and is <see cref="Size"/> scene units across, whose
/// half is the radius the laser stops at and the spall streams from.
/// </summary>
public sealed record SceneRock(string Place, string Shape, int Size)
{
    /// <summary>The rock's radius in scene units: the laser ends here, and the spall starts here.</summary>
    public int Radius => Size / 2;
}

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

    private const string Standing = "standing", Ghost = "ghost";

    private sealed record Dto(
        string? Notes,
        string? Scene,
        string? Artwork,
        ArtSidecar.SizeDto? Canvas,
        Dictionary<string, ArtSidecar.PointDto?>? Places,
        int? ViewHeight,
        List<RockDto?>? Rocks,
        string? Craft,
        int? FocusY,
        LightsDto? Lights);

    private sealed record LightsDto(int? Y, int? Width, int? Depth, List<int>? At);

    private sealed record RockDto(string? Place, string? Shape, int? Size);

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
        var viewHeight = ReadViewHeight(dto.ViewHeight, canvas, warnings);
        var rocks = ReadRocks(dto.Rocks, places, warnings);
        var focusY = ReadFocusY(dto.FocusY, canvas, warnings);
        var lights = ReadLights(dto.Lights, canvas, warnings);
        if (dto.Craft is not (null or Standing or Ghost))
        {
            warnings.Add($"craft '{dto.Craft}' is neither '{Standing}' nor '{Ghost}'");
        }

        return warnings.Count > 0 || scene is null || artwork is null || canvas is null
            ? new SceneArtLoadResult(null, warnings)
            : new SceneArtLoadResult(new SceneArt(scene, artwork, canvas.Value, places, viewHeight, rocks, dto.Craft == Ghost, focusY, lights), warnings);
    }

    /// <summary>The optional height a window is centred on, which must be on the canvas for <see cref="ReadViewHeight"/>'s reason.</summary>
    private static int? ReadFocusY(int? focusY, (int Width, int Height)? canvas, List<string> warnings)
    {
        if (focusY is { } y && (y < 0 || (canvas is { } c && y > c.Height)))
        {
            warnings.Add($"focusY {y} lies outside the canvas");
            return null;
        }

        return focusY;
    }

    /// <summary>The optional lights. A light half off the canvas or with no size is refused, because the bot would copy it.</summary>
    private static SceneLights? ReadLights(LightsDto? dto, (int Width, int Height)? canvas, List<string> warnings)
    {
        if (dto is null)
        {
            return null;
        }

        if (dto is not { Y: { } y, Width: > 0 and { } width, Depth: > 0 and { } depth, At: { Count: > 0 } at })
        {
            warnings.Add("lights must give y, width, depth and at");
            return null;
        }

        if (canvas is { } c && (y < 0 || y + depth > c.Height || at.Any(x => x < 0 || x > c.Width)))
        {
            warnings.Add($"lights hang outside the {c.Width}x{c.Height} canvas");
            return null;
        }

        return new SceneLights(y, width, depth, at);
    }

    /// <summary>
    /// The optional window height: absent is the whole canvas, and anything present must be a
    /// positive height no taller than the canvas, because a window taller than the drawing would be
    /// clamped to it somewhere nobody sees and the file would still read as correct.
    /// </summary>
    private static int? ReadViewHeight(int? viewHeight, (int Width, int Height)? canvas, List<string> warnings)
    {
        if (viewHeight is not { } height)
        {
            return null;
        }

        if (height <= 0 || (canvas is { } c && height > c.Height))
        {
            warnings.Add($"viewHeight {height} is not between 1 and the canvas's height");
            return null;
        }

        return height;
    }

    /// <summary>
    /// The optional rocks, in the file's order. Every problem is named and none is skipped, because
    /// a rock dropped quietly is a miner flying to empty space.
    /// </summary>
    private static IReadOnlyList<SceneRock> ReadRocks(
        List<RockDto?>? dtos, IReadOnlyDictionary<string, (int X, int Y)> places, List<string> warnings)
    {
        var rocks = new List<SceneRock>();

        if (dtos is null)
        {
            return rocks;
        }

        var stood = new HashSet<string>();

        for (var i = 0; i < dtos.Count; i++)
        {
            if (dtos[i] is not { } dto)
            {
                warnings.Add($"rock {i} is null");
                continue;
            }

            var place = dto.Place;
            var shape = dto.Shape;

            if (place is null || !places.ContainsKey(place))
            {
                warnings.Add($"rock {i} stands on '{place}', which the scene does not place");
                continue;
            }

            if (!stood.Add(place))
            {
                warnings.Add($"rock {i} stands on '{place}', where another rock already stands");
                continue;
            }

            if (shape is null || !ArtSidecar.IdPattern.IsMatch(shape))
            {
                warnings.Add($"rock {i} ('{place}') names no valid shape");
                continue;
            }

            if (dto.Size is not > 0)
            {
                warnings.Add($"rock {i} ('{place}') has no positive size");
                continue;
            }

            rocks.Add(new SceneRock(place, shape, dto.Size.Value));
        }

        return rocks;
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
