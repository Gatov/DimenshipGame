using System.Linq;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A line-art drawing shown small, cropped to its strokes: a bot's frame art as the launch
/// holoscreen's thumbnail of that bot (launch holoscreen spec, Decision 3). The frame drawings are
/// laid out on a wide canvas with margins for the loadout console's boxes, so the whole canvas at a
/// thumbnail's size is a speck in a frame of empty space; the strokes' own bounds are what is
/// fitted instead, read once from <see cref="DemoArtLibrary"/>, which already parses every line art
/// for the laser trace.
/// <para>
/// The drawing is rasterised from its source by <see cref="SvgRaster"/> and drawn through
/// <see cref="ProjectionGlow"/>, as the loadout stage draws the same frame large, so a bot reads as
/// one drawing in both places. It cannot go through <see cref="IconSlot"/>: the frame SVGs import as
/// Keep File, because the stage reads their source, and a Keep File has no texture to load.
/// <see cref="Create"/> is the one place that tells the two kinds of art apart, so a box or a
/// picker row is handed a path and never has to know which it is.
/// </para>
/// </summary>
public sealed partial class LineArtThumb : Control
{
    private const string AssetsRoot = "res://assets/";

    private readonly string _path;
    private readonly int _size;

    private ImageTexture? _texture;
    private Rect2 _region;

    public LineArtThumb(string path, int size, Color tint)
    {
        _path = path;
        _size = size;
        CustomMinimumSize = new Vector2(size, size);
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;

        // The glow's colour is a uniform, because the shader writes its own colour and ignores a
        // modulate: a thumbnail greyed by modulate would still draw lit.
        var glow = ProjectionGlow.Create();
        glow?.SetShaderParameter("tint", tint);
        ProjectionGlow.Apply(this, glow);
        if (glow is null)
        {
            SelfModulate = tint;
        }
    }

    /// <summary>
    /// The folders whose drawings import as Keep File, which is every line art the shell traces or
    /// projects: the loadout frames, the mission scenes and glyphs, and the demo's own art. Everything
    /// else under <c>assets</c> (the icons, the fitting images) imports as a texture.
    /// <see cref="ResourceLoader.Exists(string, string)"/> cannot tell the two apart, because it answers
    /// true for a Keep File too, and then the icon path's load fails with an engine error per row.
    /// </summary>
    private static readonly string[] LineArtRoots =
    {
        AssetsRoot + "loadouts/frames/",
        AssetsRoot + "missions/",
        AssetsRoot + "demo/",
    };

    /// <summary>
    /// The control that shows the art at <paramref name="path"/> in a square of
    /// <paramref name="size"/>: a thumbnail of line art kept as its source (a frame drawing), else an
    /// <see cref="IconSlot"/>, which also reserves the space of a missing file; either is drawn in
    /// <paramref name="tint"/>.
    /// </summary>
    public static Control Create(string path, int size, Color tint) =>
        LineArtRoots.Any(root => path.StartsWith(root, System.StringComparison.Ordinal))
            ? new LineArtThumb(path, size, tint)
            : IconSlot.FromPath(path, size, tint);

    public override void _Ready()
    {
        var entry = DemoArtLibrary.Load(_path[AssetsRoot.Length..]);
        if (entry.Svg is not { } svg || entry.Drawing is not { Strokes.Count: > 0 } drawing)
        {
            return;
        }

        var points = drawing.Strokes.SelectMany(stroke => stroke.Points).ToList();
        var pad = drawing.Strokes.Max(stroke => stroke.Width);
        var left = points.Min(p => p.X) - pad;
        var top = points.Min(p => p.Y) - pad;
        var width = points.Max(p => p.X) + pad - left;
        var height = points.Max(p => p.Y) + pad - top;
        var scale = (int)(_size * 1000 / Mathf.Max(width, height));

        _texture = SvgRaster.Rasterise($"thumb:{_path}", svg, scale);
        if (_texture is null)
        {
            return;
        }

        // The raster is rounded up to SvgRaster's step, so the region is read off its real scale.
        var k = _texture.GetWidth() / (float)drawing.Canvas.Width;
        _region = new Rect2(left * k, top * k, width * k, height * k);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_texture is null || _region.Size.X <= 0 || _region.Size.Y <= 0)
        {
            return;
        }

        var fit = Mathf.Min(Size.X / _region.Size.X, Size.Y / _region.Size.Y);
        var drawn = _region.Size * fit;
        DrawTextureRectRegion(_texture, new Rect2((Size - drawn) / 2, drawn), _region);
    }
}
