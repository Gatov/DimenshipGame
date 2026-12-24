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

    /// <summary>How far down a side's curve is pulled before it turns in, and how far across it then reaches, in scene units.</summary>
    private const double Side = 9, Belly = 12.5;

    /// <summary>The dome's outline as points about the middle of its body, in scene units.</summary>
    public static IReadOnlyList<(float X, float Y)> Points()
    {
        const int perSide = 12;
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
            var x = (Width / 2d * ((u * u * u) + (3 * u * u * t))) + (Belly * 3 * u * t * t);
            var y = (Side * 3 * u * u * t) + (Depth * ((3 * u * t * t) + (t * t * t)));
            return ((float)x, (float)(y - (Depth / 2d)));
        }
    }

    /// <summary>The path of a light whose back is centred on (<paramref name="x"/>, <paramref name="y"/>), as the drawings write it.</summary>
    public static string Path(int x, int y)
    {
        const int half = Width / 2;
        return FormattableString.Invariant(
            $"M{x - half} {y} L{x + half} {y} C{x + half} {y + Side} {x + Belly} {y + Depth} {x} {y + Depth} C{x - Belly} {y + Depth} {x - half} {y + Side} {x - half} {y} Z");
    }
}
