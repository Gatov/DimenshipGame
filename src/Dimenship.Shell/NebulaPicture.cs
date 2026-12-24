namespace Dimenship.Shell;

/// <summary>
/// The nebula behind a trip's field (seeded rock field spec, Decision 11): two clouds of colour and the dark lanes across
/// them, in the approved mockup's noise (<c>docs/art/rock-field/mockup.html</c>, <c>backdrop()</c>).
/// <para>
/// A picture made once and not a shader, because each pixel is five sums of five octaves, two of which bend the others:
/// a shader would work that out again for every pixel of the feed, every frame, for a sky that never changes. It is small and
/// drawn large, which costs nothing to see in a thing with no edges. It takes long enough to be made off the main thread, so
/// it names no Godot type and touches nothing but its own array.
/// </para>
/// </summary>
public static class NebulaPicture
{
    /// <summary>The picture's size in pixels.</summary>
    public const int Width = 420, Height = 130;

    /// <summary>How many pairs of colours there are to pick from.</summary>
    public const int HueCount = 4;

    /// <summary>The most any channel is, so that a rock's line stays the brightest thing on the stage.</summary>
    private const float Brightest = 200f;

    /// <summary>Pixels to a step of the noise's coarsest octave.</summary>
    private const float Step = 62f;

    /// <summary>Which pair of colours the nebula of <paramref name="seed"/> is in, 0 to 3.</summary>
    public static int Hue(ulong seed) => (int)(new BackdropSequence(seed, BackdropSequence.Nebula).Next() % HueCount);

    /// <summary>The picture of <paramref name="seed"/> in two colours, row by row, three bytes a pixel.</summary>
    public static byte[] Render(ulong seed, (byte R, byte G, byte B) first, (byte R, byte G, byte B) second)
    {
        var numbers = new BackdropSequence(seed, BackdropSequence.Nebula);
        numbers.Next(); // The hue's own.
        var salt = (int)numbers.Next();
        var picture = new byte[Width * Height * 3];

        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var (u, v) = (x / Step, y / Step);
                var bend = Clouds(u, v, salt);
                var twist = Clouds(u + 4.1f, v + 2.7f, salt + 9);
                var near = Density(Clouds(u + (2.4f * bend), v + (2.4f * twist), salt + 20) - 0.36f, 1.5f);
                var far = Density(Clouds((u * 0.7f) - (1.8f * twist), (v * 0.7f) + (1.6f * bend), salt + 40) - 0.40f, 1.6f);
                var lane = 1f - (0.65f * Math.Clamp((Clouds((u * 2f) + bend, v * 2f, salt + 60) - 0.5f) * 4f, 0f, 1f));

                var light = lane * 1.25f;
                var red = ((first.R * near) + (second.R * far)) * light;
                var green = ((first.G * near) + (second.G * far)) * light;
                var blue = ((first.B * near) + (second.B * far)) * light;

                // Dimmed as a whole: a channel cut off on its own would turn the brightest clouds another colour.
                var dimmed = Math.Min(1f, Brightest / Math.Max(1f, Math.Max(red, Math.Max(green, blue))));
                var at = ((y * Width) + x) * 3;
                picture[at] = (byte)(red * dimmed);
                picture[at + 1] = (byte)(green * dimmed);
                picture[at + 2] = (byte)(blue * dimmed);
            }
        }

        return picture;
    }

    private static float Density(float over, float power) => MathF.Pow(Math.Clamp(over * 2.6f, 0f, 1f), power);

    /// <summary>Five octaves of <see cref="Noise"/>, 0 to 1.</summary>
    private static float Clouds(float x, float y, int salt)
    {
        var (sum, share) = (0f, 0.5f);

        for (var octave = 0; octave < 5; octave++)
        {
            sum += share * Noise(x, y, salt + octave);
            (x, y, share) = (x * 2.03f, y * 2.03f, share * 0.5f);
        }

        return sum;
    }

    /// <summary>A number for each whole point of the plane, blended smoothly between the four about a place.</summary>
    private static float Noise(float x, float y, int salt)
    {
        var (left, top) = (MathF.Floor(x), MathF.Floor(y));
        var (across, down) = (Smooth(x - left), Smooth(y - top));
        var (i, j) = ((int)left, (int)top);
        var above = Blend(Speck.Scatter(i, j, salt), Speck.Scatter(i + 1, j, salt), across);
        var below = Blend(Speck.Scatter(i, j + 1, salt), Speck.Scatter(i + 1, j + 1, salt), across);
        return Blend(above, below, down);
    }

    private static float Blend(float from, float to, float t) => from + ((to - from) * t);

    private static float Smooth(float t) => t * t * (3f - (2f * t));
}
