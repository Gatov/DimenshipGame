using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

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

    /// <summary>The catalog's id pattern, so a place id is spelt the way a waypoint id is.</summary>
    private static readonly Regex IdPattern = new("^[a-z][a-z0-9_]*$", RegexOptions.CultureInvariant);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private sealed record PointDto(int? X, int? Y);

    private sealed record SizeDto(int? Width, int? Height);

    private sealed record Dto(
        string? Notes,
        string? Scene,
        string? Artwork,
        SizeDto? Canvas,
        Dictionary<string, PointDto?>? Places);

    public static SceneArtLoadResult Load(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Failed("placement file is empty");
        }

        Dto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<Dto>(json, Options);
        }
        catch (JsonException e)
        {
            return Failed($"placement file is not valid: {e.Message}");
        }

        if (dto is null)
        {
            return Failed("placement file deserialized to null");
        }

        var warnings = new List<string>();
        var scene = Required(dto.Scene, "scene", warnings);
        var artwork = Required(dto.Artwork, "artwork", warnings);
        var canvas = ReadCanvas(dto.Canvas, warnings);
        var places = ReadPlaces(dto.Places, canvas, warnings);

        return warnings.Count > 0 || scene is null || artwork is null || canvas is null
            ? new SceneArtLoadResult(null, warnings)
            : new SceneArtLoadResult(new SceneArt(scene, artwork, canvas.Value, places), warnings);
    }

    private static SceneArtLoadResult Failed(string warning) => new(null, new[] { warning });

    private static string? Required(string? value, string name, List<string> warnings)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        warnings.Add($"placement names no {name}");
        return null;
    }

    private static (int Width, int Height)? ReadCanvas(SizeDto? dto, List<string> warnings)
    {
        if (dto is null)
        {
            warnings.Add("placement names no canvas");
            return null;
        }

        var width = Positive(dto.Width, "width", warnings);
        var height = Positive(dto.Height, "height", warnings);

        return width is { } w && height is { } h ? (w, h) : null;
    }

    private static int? Positive(int? value, string name, List<string> warnings)
    {
        if (value is not { } number)
        {
            warnings.Add($"canvas names no {name}");
            return null;
        }

        if (number > 0)
        {
            return number;
        }

        warnings.Add($"canvas {name} must be positive, not {number}");
        return null;
    }

    /// <summary>
    /// Reads the places in the file's order. A place outside the canvas is refused rather than
    /// clamped to its edge, because clamping would draw a glyph somewhere the artist never put
    /// anything and the file would still read as correct.
    /// </summary>
    private static IReadOnlyDictionary<string, (int X, int Y)> ReadPlaces(
        Dictionary<string, PointDto?>? dtos, (int Width, int Height)? canvas, List<string> warnings)
    {
        var places = new Dictionary<string, (int X, int Y)>();

        if (dtos is null)
        {
            warnings.Add("placement names no places");
            return places;
        }

        foreach (var (id, dto) in dtos)
        {
            if (!IdPattern.IsMatch(id))
            {
                warnings.Add($"place id '{id}' is not a valid id");
                continue;
            }

            if (Point(dto, $"place '{id}'", warnings) is not { } point)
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

    private static (int X, int Y)? Point(PointDto? dto, string what, List<string> warnings)
    {
        if (dto is null)
        {
            warnings.Add($"{what} is missing");
            return null;
        }

        if (dto.X is not { } x)
        {
            warnings.Add($"{what} names no x");
            return null;
        }

        if (dto.Y is not { } y)
        {
            warnings.Add($"{what} names no y");
            return null;
        }

        return (x, y);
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
