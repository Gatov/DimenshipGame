namespace Dimenship.Shell;

/// <summary>
/// How a plate drawing's shift layer looks as it leaves (<see cref="PlateShift"/>), at a permille of
/// the shift: the layer folding edge-on and fading, and the rings of the ripple, each as a share of
/// the layer's <see cref="SvgShiftLayer.Radius"/>. The view draws what this answers and decides
/// nothing, so the look is tested here and tuned in one place.
/// <para>
/// It is the craft's station shift told for a still picture: the craft shifts out of a mission
/// scene under a ripple contracting onto its ring and ringing out once, and the vessel leaves the
/// intro the same way, so the shift the story's third sentence names is the one the player then
/// watches the craft make at every site. The layer folds edge-on (its width going, its height
/// mostly kept) rather than shrinking, because a ring turned out of the plane reads as leaving the
/// world, where one shrinking to a point reads as flying away from the viewer.
/// </para>
/// </summary>
public static class PlateShiftRipple
{
    /// <summary>A contracting ring starts this many layer radii out: inside the intro's quarter.</summary>
    public const float StartRadius = 1.2f;

    /// <summary>How many rings contract, one after another.</summary>
    public const int Rings = 3;

    private const float RingStagger = 0.12f, RingSpan = 0.55f, RingEnd = 0.05f, RingAlpha = 0.8f;
    private const float FoldFrom = 0.2f, FoldSpan = 0.6f, FadeFrom = 0.35f, FadeSpan = 0.5f;
    private const float OutFrom = 0.8f, OutRadius = 0.6f;

    /// <summary>One ring of the ripple: its radius in layer radii and its opacity, 0 to 1.</summary>
    public readonly record struct Ring(float Radius, float Alpha);

    /// <summary>The layer at a moment of its shift: its width and height as shares of its own, and its opacity.</summary>
    public readonly record struct Fold(float ScaleX, float ScaleY, float Alpha);

    /// <summary>The layer at <paramref name="permille"/> of its shift: whole at 0, gone at 1000.</summary>
    public static Fold LayerAt(int permille)
    {
        var t = Math.Clamp(permille, 0, 1000) / 1000f;
        var fold = Smooth((t - FoldFrom) / FoldSpan);
        var fade = Smooth((t - FadeFrom) / FadeSpan);
        return new Fold(1f - (0.95f * fold), 1f - (0.3f * fold), t >= 1f ? 0f : 1f - fade);
    }

    /// <summary>
    /// The rings at <paramref name="permille"/> of the shift: <see cref="Rings"/> contracting from
    /// <see cref="StartRadius"/> onto the layer's centre, one after another, then one ringing out from
    /// it as the layer goes. A ring not yet begun or already over is left out, and none is drawn at 0
    /// or 1000, so the drawing before and after the shift is the plain picture.
    /// </summary>
    public static IReadOnlyList<Ring> RingsAt(int permille)
    {
        var rings = new List<Ring>(Rings + 1);
        if (permille <= 0 || permille >= 1000)
        {
            return rings;
        }

        var t = permille / 1000f;

        for (var k = 0; k < Rings; k++)
        {
            var into = (t - (k * RingStagger)) / RingSpan;
            if (into is <= 0f or >= 1f)
            {
                continue;
            }

            // Eased in, so a ring gathers speed as it closes, as the station's does.
            var e = into * into;
            rings.Add(new Ring((StartRadius * (1f - e)) + (RingEnd * e), RingAlpha * MathF.Sin(MathF.PI * into)));
        }

        if (t > OutFrom)
        {
            var into = (t - OutFrom) / (1f - OutFrom);
            rings.Add(new Ring(RingEnd + ((OutRadius - RingEnd) * into), RingAlpha * (1f - into)));
        }

        return rings;
    }

    private static float Smooth(float x)
    {
        var c = Math.Clamp(x, 0f, 1f);
        return c * c * (3f - (2f * c));
    }
}
