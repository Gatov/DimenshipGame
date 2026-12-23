namespace Dimenship.Shell;

/// <summary>
/// The outline of a ceiling light, and so of the evidence bot: a flattened hemisphere, flat side up. Written once,
/// because the bot passes for a light only while the two are one shape: the stage fills this under the bot and glows it
/// under every light, and a test holds the scene's and the bot's drawings to it.
/// </summary>
public static class DomeShape
{
    /// <summary>A light's size in scene units, which is the bot's with its kit folded.</summary>
    public const int Width = 48, Depth = 14;

    /// <summary>How far along the depth a side's curve is pulled before it turns in, and how far across it then reaches.</summary>
    private const double Side = 9d / 14, Belly = 12.5d / 24;

    /// <summary>The dome's outline as points about the middle of its body, one unit wide and one deep at <paramref name="scale"/> 1.</summary>
    public static IReadOnlyList<(float X, float Y)> Points(double scale = 1, int perSide = 12)
    {
        var points = new List<(float, float)>();
        for (var i = 0; i <= perSide; i++)
        {
            points.Add(At(i / (double)perSide));
        }

        for (var i = perSide - 1; i >= 0; i--)
        {
            var (x, y) = At(i / (double)perSide);
            points.Add((-x, y));
        }

        return points;

        // The right side's curve, from the back's corner to the bottom of the dome.
        (float X, float Y) At(double t)
        {
            var u = 1 - t;
            var half = Width / 2d * scale;
            var x = half * ((u * u * u) + (3 * u * u * t) + (3 * u * t * t * Belly));
            var y = Depth * scale * ((3 * u * u * t * Side) + (3 * u * t * t) + (t * t * t));
            return ((float)x, (float)(y - (Depth * scale / 2)));
        }
    }

    /// <summary>The path of a light whose back is centred on (<paramref name="x"/>, <paramref name="y"/>), as the drawings write it.</summary>
    public static string Path(int x, int y) => FormattableString.Invariant(
        $"M{x - 24} {y} L{x + 24} {y} C{x + 24} {y + 9} {x + 12.5} {y + 14} {x} {y + 14} C{x - 12.5} {y + 14} {x - 24} {y + 9} {x - 24} {y} Z");
}
