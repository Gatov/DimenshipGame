using System.Collections.Generic;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Rasterises line art from its SVG source at the size a view draws it, and caches the result.
/// Shared by the loadout composer's frame art and the mission scenes and glyphs, which are the
/// same kind of art (white strokes, coloured and glowed by <c>projection.gdshader</c>) and want the
/// same treatment; two copies of this cache would be two answers to how sharp a line is.
/// <para>
/// The SVG is rasterised at runtime rather than imported at a fixed scale, rounded up to a quarter
/// step and cached per step. A fixed import either blurs thin lines when the view is enlarged or
/// spends memory at every size, and thin lines are the whole of this art. Rounding up, never down,
/// is what keeps a stroke from being drawn magnified and soft.
/// </para>
/// <para>
/// A failure is cached too, as null, and warned once: an SVG that would not rasterise will not
/// rasterise on the next frame either, and retrying it per frame would flood the log with one
/// problem.
/// </para>
/// <para>
/// A source that is not well-formed XML is never handed to the engine at all
/// (<see cref="SvgSource.IsWellFormed"/>). Godot 4.7.1's <c>Image.LoadSvgFromString</c> crashes the
/// process on malformed SVG text instead of returning an error, so a truncated or hand-broken file
/// would take the meeting's build down rather than cost one drawing. Every SVG that reaches the
/// screen comes through here (demo art, mission glyphs, loadout frames), so this is the one place
/// the guard sits; the callers' existing fallbacks for a drawing that would not rasterise then run
/// unchanged.
/// </para>
/// </summary>
public static class SvgRaster
{
    /// <summary>Rasterise in quarter-scale steps, so a window drag does not re-render every pixel it passes.</summary>
    private const int StepPermille = 250;

    private static readonly Dictionary<(string Key, int Step), ImageTexture?> Textures = new();

    /// <summary>
    /// <paramref name="svg"/> rendered at least as large as <paramref name="scalePermille"/> of its
    /// own size. <paramref name="key"/> names the art in the cache and in the warning, and must be
    /// unique across every caller (prefix it with what the art is, <c>frame:</c>, <c>scene:</c>),
    /// because two drawings under one key would hand one of them the other's pixels. Null when the
    /// scale is zero or the SVG will not rasterise.
    /// </summary>
    public static ImageTexture? Rasterise(string key, string svg, int scalePermille)
    {
        if (scalePermille <= 0)
        {
            return null;
        }

        var step = (scalePermille + StepPermille - 1) / StepPermille;

        if (Textures.TryGetValue((key, step), out var cached))
        {
            return cached;
        }

        if (!SvgSource.IsWellFormed(svg))
        {
            GD.PushWarning($"Line art '{key}' is not well-formed XML, so it is never handed to the rasteriser.");
            Textures[(key, step)] = null;
            return null;
        }

        var image = new Image();
        var error = image.LoadSvgFromString(svg, step * StepPermille / 1000f);
        ImageTexture? texture = null;

        if (error == Error.Ok)
        {
            texture = ImageTexture.CreateFromImage(image);
        }
        else
        {
            GD.PushWarning($"Line art '{key}' could not be rasterised: {error}.");
        }

        Textures[(key, step)] = texture;
        return texture;
    }
}
