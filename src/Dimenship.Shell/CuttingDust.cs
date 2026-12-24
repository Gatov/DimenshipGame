namespace Dimenship.Shell;

/// <summary>
/// One grain of dust or gas at one moment, in scene units: where it is, how large and how strong, 0 to 1. A struct made
/// afresh on every asking, because a feed draws a hundred and more of them a frame and a list of them would be a list of
/// garbage a frame.
/// </summary>
public readonly record struct Speck(float X, float Y, float Radius, float Alpha)
{
    /// <summary>
    /// A number from 0 to 1 for three small ones, the same on every machine: what makes one grain unlike the next. Every
    /// grain is worked out from numbers of its own and none is drawn from a generator, whose answer would depend on how
    /// many were asked for before it, and so on the frames that were drawn.
    /// </summary>
    internal static float Scatter(int a, int b, int c)
    {
        unchecked
        {
            var h = ((uint)a * 374761393u) + ((uint)b * 668265263u) + ((uint)c * 2147483647u);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / 4294967296f;
        }
    }
}

/// <summary>
/// The dust of a miner's cut (seeded rock field spec, Decision 10): specks that break off the rock's face and curve along
/// the collector's field into its mouth, a few of them lost, and the puff a rock leaves as the last of it goes. The numbers
/// are the approved mockup's (<c>docs/art/rock-field/mockup.html</c>), but for the lives: the mockup's 4 to 8 ticks are
/// longer than most cuts of the game, so next to no dust got to the mouth, and a miner collects the dust it cuts.
/// <para>
/// <b>Each speck is a function of the moment and of nothing else.</b> Particles that were stepped a frame at a time would
/// go on drifting through a pause, and a trip scrubbed backwards would have no dust to show until new ones had been let
/// go; asked this way, a pause holds the dust and a scrub draws the very dust that moment had. Time is in ticks of the
/// trip and never in frames, so at ×30 it streams as fast as the rock shrinks.
/// </para>
/// </summary>
public static class CuttingDust
{
    /// <summary>How many specks one miner's cut keeps in flight.</summary>
    public const int Count = 44;

    /// <summary>How many specks a rock leaves as it goes, and how many ticks they take to thin away.</summary>
    public const int PuffCount = 18, PuffTicks = 14;

    /// <summary>The least and the most ticks a speck is in flight, unless the end of its cut hurries it.</summary>
    public const float ShortestLife = 2f, LongestLife = 4f;

    /// <summary>
    /// The least ticks a hurried speck is in flight. One with less of the cut before it does not break off, so the stream
    /// thins out as a cut ends, where specks let go in its last moments would only blink.
    /// </summary>
    public const float LeastFlight = 0.6f;

    /// <summary>The share of specks the field does not catch.</summary>
    private const float Lost = 0.14f;

    /// <summary>
    /// Speck <paramref name="index"/> of the cut of <paramref name="cutTicks"/> that miner <paramref name="bot"/> began
    /// <paramref name="ticksIntoCut"/> ago, at a rock of <paramref name="radius"/> about <paramref name="rock"/>, on its way to
    /// <paramref name="mouth"/>; null for one that is not in flight. The specks of an index follow one another, one at a time,
    /// through the cut, and the last of them is hurried to be at the mouth as the laser goes out: what was still on its way
    /// then would vanish with it.
    /// </summary>
    public static Speck? At(int index, int bot, float ticksIntoCut, float cutTicks, (float X, float Y) rock, float radius, (float X, float Y) mouth)
    {
        if (ticksIntoCut <= 0f || ticksIntoCut >= cutTicks)
        {
            return null;
        }

        var life = ShortestLife + (Speck.Scatter(index, bot, 1) * (LongestLife - ShortestLife));
        var offset = Speck.Scatter(index, bot, 2);
        var lives = (ticksIntoCut / life) + offset;
        var nth = (int)lives;
        if (nth < offset)
        {
            // The life under way as the laser was lit began before it, so it never broke off.
            return null;
        }

        var born = (nth - offset) * life;
        var flight = Math.Min(life, cutTicks - born);
        if (flight < LeastFlight)
        {
            return null;
        }

        var along = Math.Clamp((ticksIntoCut - born) / flight, 0f, 1f);
        var spread = Speck.Scatter(index, nth, 3) - 0.5f;
        var face = MathF.Atan2(mouth.Y - rock.Y, mouth.X - rock.X);
        var (fromSin, fromCos) = MathF.SinCos(face + (spread * 1.9f));
        var (fromX, fromY) = (rock.X + (fromCos * radius * 0.9f), rock.Y + (fromSin * radius * 0.9f));

        if (Speck.Scatter(index, nth, 4) < Lost)
        {
            var (awaySin, awayCos) = MathF.SinCos(face + (spread * 2.9f));
            var gone = along * 34f;
            return new Speck(fromX + (awayCos * gone), fromY + (awaySin * gone), 0.55f, 0.55f * (1f - along));
        }

        // It bows out along the field and quickens as it nears the mouth, across which the specks come in side by side.
        var (bendSin, bendCos) = MathF.SinCos(face + (spread * 2.6f));
        var (bendX, bendY) = (rock.X + (bendCos * (radius + 13f)), rock.Y + (bendSin * (radius + 13f)));
        var (faceSin, faceCos) = MathF.SinCos(face);
        var (toX, toY) = (mouth.X + (faceSin * spread * 6f), mouth.Y - (faceCos * spread * 6f));
        var t = (along * along * 0.75f) + (along * 0.25f);
        var left = 1f - t;
        return new Speck(
            (left * left * fromX) + (2f * left * t * bendX) + (t * t * toX),
            (left * left * fromY) + (2f * left * t * bendY) + (t * t * toY),
            (0.45f + (Speck.Scatter(index, nth, 5) * 0.8f)) * (1f - (0.45f * along)),
            0.85f * Math.Clamp(Math.Min(along / 0.08f, (1f - along) / 0.1f), 0f, 1f));
    }

    /// <summary>
    /// Speck <paramref name="index"/> of the puff that rock <paramref name="rock"/> of its field, <paramref name="radius"/>
    /// large when whole, left at <paramref name="centre"/> <paramref name="ticksSinceGone"/> ago; null before the rock went
    /// and once the puff has thinned away. The rock's own and no miner's, so two that finish it together leave one puff.
    /// </summary>
    public static Speck? Puff(int index, float ticksSinceGone, int rock, (float X, float Y) centre, float radius)
    {
        if (ticksSinceGone is < 0f or >= PuffTicks)
        {
            return null;
        }

        var (sin, cos) = MathF.SinCos(Speck.Scatter(rock, index, 2) * MathF.Tau);
        var reach = (radius * 0.5f) + (ticksSinceGone * (0.3f + (Speck.Scatter(rock, index, 3) * 1.1f)));
        return new Speck(
            centre.X + (cos * reach), centre.Y + (sin * reach), 0.5f + (Speck.Scatter(rock, index, 4) * 0.6f),
            0.5f * (1f - (ticksSinceGone / PuffTicks)));
    }
}
