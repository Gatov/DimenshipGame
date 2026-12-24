using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Dimenship.Shell;

/// <summary>
/// What every line-art placement file is read with, whatever it places: a loadout frame's sockets
/// (<see cref="FrameArtSerializer"/>) or a mission scene's places (<see cref="SceneArtSerializer"/>).
/// One copy, because the two files share a contract — nullable fields reported when missing,
/// unknown fields refused, integer coordinates, a positive canvas — and a rule or a warning's
/// wording fixed in one reader and not the other would make the same mistake in two files read
/// two ways.
/// </summary>
internal static class ArtSidecar
{
    /// <summary>The catalog's id pattern, so a placed id is spelt the way a content id is.</summary>
    public static readonly Regex IdPattern = new("^[a-z][a-z0-9_]*$", RegexOptions.CultureInvariant);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public sealed record PointDto(int? X, int? Y);

    public sealed record SizeDto(int? Width, int? Height);

    /// <summary>
    /// Parses <paramref name="json"/> as <typeparamref name="T"/>, or answers the one warning that
    /// says why it could not: empty, not valid JSON (an unknown field or a fractional number
    /// included), or null.
    /// </summary>
    public static T? Parse<T>(string? json, out string? failure)
        where T : class
    {
        failure = null;

        if (string.IsNullOrWhiteSpace(json))
        {
            failure = "placement file is empty";
            return null;
        }

        try
        {
            var dto = JsonSerializer.Deserialize<T>(json, Options);
            if (dto is null)
            {
                failure = "placement file deserialized to null";
            }

            return dto;
        }
        catch (JsonException e)
        {
            failure = $"placement file is not valid: {e.Message}";
            return null;
        }
    }

    public static string? Required(string? value, string name, List<string> warnings)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        warnings.Add($"placement names no {name}");
        return null;
    }

    public static (int Width, int Height)? ReadCanvas(SizeDto? dto, List<string> warnings)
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

    public static (int X, int Y)? Point(PointDto? dto, string what, List<string> warnings)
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

    /// <summary>Whether a point lies on a canvas, its edges included.</summary>
    public static bool On((int X, int Y) point, (int Width, int Height) canvas) =>
        point.X >= 0 && point.Y >= 0 && point.X <= canvas.Width && point.Y <= canvas.Height;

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
}
