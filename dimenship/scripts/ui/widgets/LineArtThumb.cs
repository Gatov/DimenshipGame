using System.Linq;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A line-art drawing shown small, cropped to its strokes: a bot's frame art as the launch
/// holoscreen's thumbnail of that bot (launch holoscreen spec, Decision 3). The frame drawings are
/// laid out on a wide canvas with margins for the Robotics screen's boxes, so the whole canvas at a
/// thumbnail's size is a speck in a frame of empty space; the strokes' own bounds are what is
/// fitted instead, read once from <see cref="DemoArtLibrary"/>, which already parses every line art
/// for the laser trace.
/// <para>
/// The drawing is rasterised from its source by <see cref="SvgRaster"/> and drawn through
/// <see cref="ProjectionGlow"/>, as Robotics' stage draws the same frame large, so a bot reads as
/// one drawing in both places. It cannot go through <see cref="IconSlot"/>: the frame SVGs import as
/// Keep File, because the stage reads their source, and a Keep File has no texture to load.
/// <see cref="Create"/> is the one place that tells the two kinds of art apart, so a box or a
/// picker row is handed a path and never has to know which it is.
/// </para>
/// </summary>
public sealed partial class LineArtThumb : Control
{
    /// <summary>What a path relative to the assets, such as <see cref="Dimenship.ShellModel.Robotics.BotArt"/>'s, is loaded under.</summary>
    public const string AssetsRoot = "res://assets/";

    private const string GlyphsRoot = AssetsRoot + "missions/glyphs/";

    private readonly string _path;
    private readonly Vector2 _box;

    private ImageTexture? _texture;
    private Rect2 _region;

    /// <summary>
    /// How strong the halo is under a thumbnail's strokes. Twice the full-size drawing's: a frame
    /// rasterised at a third of its size has strokes under a pixel wide, which the filtering then thins
    /// further, and at the shader's own strength a bot's picture read as a faint smudge.
    /// </summary>
    private const float HaloStrength = 0.7f;

    public LineArtThumb(string path, int size, Color tint)
        : this(path, new Vector2(size, size), tint)
    {
    }

    /// <param name="box">The area to fit the drawing's strokes into, keeping their proportions.</param>
    public LineArtThumb(string path, Vector2 box, Color tint)
    {
        _path = path;
        _box = box;
        CustomMinimumSize = box;
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;

        // The glow's colour is a uniform, because the shader writes its own colour and ignores a
        // modulate: a thumbnail greyed by modulate would still draw lit.
        var glow = ProjectionGlow.Create();
        glow?.SetShaderParameter("tint", tint);
        glow?.SetShaderParameter("halo_strength", HaloStrength);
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
        Create(path, new Vector2(size, size), tint);

    /// <summary>
    /// <see cref="Create(string, int, Color)"/> in an area that need not be square: a wide frame drawing
    /// fills a wide box. An icon keeps to the square its shorter side allows.
    /// </summary>
    public static Control Create(string path, Vector2 box, Color tint) =>
        LineArtRoots.Any(root => path.StartsWith(root, System.StringComparison.Ordinal))
            ? new LineArtThumb(path, box, tint)
            : IconSlot.FromPath(path, (int)Mathf.Min(box.X, box.Y), tint);

    public override void _Ready()
    {
        if (_path.StartsWith(GlyphsRoot, System.StringComparison.Ordinal))
        {
            Glyph();
            return;
        }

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
        var scale = (int)(1000 * Mathf.Min(_box.X / width, _box.Y / height));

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

    /// <summary>
    /// A mission glyph fills the square it is drawn on, so it is shown whole. It has a lit body, which puts it outside the
    /// strokes <see cref="DemoArtLibrary"/> reads: asked for its bounds there it has none, and nothing would be drawn.
    /// </summary>
    private void Glyph()
    {
        if (MissionArtLibrary.Glyph(_path[GlyphsRoot.Length..^".svg".Length]) is not { } svg
            || SvgRaster.Rasterise($"thumb:{_path}", svg, 1000) is not { } own)
        {
            return;
        }

        _texture = SvgRaster.Rasterise($"thumb:{_path}", svg, (int)(1000 * Mathf.Min(_box.X / own.GetWidth(), _box.Y / own.GetHeight())));
        _region = _texture is null ? default : new Rect2(Vector2.Zero, _texture.GetSize());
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
