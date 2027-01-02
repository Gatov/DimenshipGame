using System;
using System.Collections.Generic;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One piece of line art brought up off the projector: a row of light climbs it from the foot, what the row has passed is
/// drawn, and a line just drawn is hotter than the rest and cools (<see cref="ScanReveal"/>,
/// <c>2027-01-02-scan-reveal-design.md</c>). The art is fitted into the control by <see cref="StageGeometry.Fit"/>.
/// <see cref="Trace"/> is told how much is drawn; when is the caller's, so a plate or briefing that finishes at a click
/// finishes every drawing with it. What is left after that, the cooling, is this control's own.
/// <para>
/// <b>There is one rendering of the art, the rasterised, projected texture</b> every other piece of line art in the shell is
/// (<see cref="SvgRaster"/> through <see cref="ProjectionGlow"/>), and the scan is that texture cut and heated by its shader. So
/// the same lawyer looks the same on the plate, in a briefing and half drawn, and nothing has to change over when she is whole.
/// It stroked the drawing as vectors before, and had to crossfade off them.
/// </para>
/// <para>
/// <b>The light comes from below</b>: a sheet of it reaches from <see cref="Foot"/>, the emitter of the glass the art stands on,
/// up to the row, and the row's own glow is under it and never over, since what is over the row has no light yet. Both are only as
/// wide as the drawing: the intro's four share a frame, each in its own quarter, and a row across all of it would
/// scan three places where nothing comes.
/// </para>
/// <para>
/// <b>Nothing here names a colour but the palette's</b>: the art is tinted <see cref="ShellPalette.Projection"/> and heated
/// with <see cref="ShellPalette.ScanHot"/>.
/// </para>
/// <para>
/// A missing file, or art that will not rasterise, is a <see cref="Problem"/>, and the caller decides what to show in its
/// place. Art outside the subset <see cref="SvgStrokes"/> reads has no strokes to measure and is scanned over its whole canvas.
/// With no shader there is nothing to cut the art with, and it fades in.
/// </para>
/// <para>
/// <b>A drawing with a shift layer can let it go</b> (<see cref="Shift"/>, <see cref="SvgShiftLayer"/>):
/// the whole drawing comes up as one raster, and once a shift begins that raster gives
/// way to two, the rest and the layer, which stacked are the same picture; the layer then folds
/// edge-on and fades under the ripple <see cref="PlateShiftRipple"/> answers, drawn here as vectors
/// in the projection colour over its halo. Each half has its own projection material,
/// because the shader discards a modulate and the layer's fade goes through its tint.
/// </para>
/// </summary>
public sealed partial class LaserArt : Control
{
    /// <summary>The glow pass under a line stroked as a vector is this many times the line's width.</summary>
    internal const float HaloWidths = 3f;

    /// <summary>A ripple ring's width in drawing units, the intro's outline weight (its detail weight read as a hairline on screen), and how finely it is drawn.</summary>
    private const float RippleWidth = 3f;
    private const int RippleSegments = 64;

    /// <summary>How far past the drawing's ink the row of light reaches at either side, in drawing units.</summary>
    private const float RowReach = 30f;

    /// <summary>The row of light: the line itself and the glow under it, in pixels.</summary>
    private const float RowWidth = 1.5f, RowGlow = 9f;

    /// <summary>The share of a drawing's width the light enters by where no glass says: the emitter's share of a pane.</summary>
    private const float FootShare = 0.26f;

    private readonly TextureRect _raster;
    private readonly ShaderMaterial? _glow;

    /// <summary>The drawing without its shift layer, and the layer alone: shown only while a shift is under way or done.</summary>
    private readonly TextureRect _rest, _layer;
    private readonly ShaderMaterial? _restGlow, _layerGlow;

    /// <summary>How far the shift layer has gone, 0 to 1000; 0 for a drawing with none.</summary>
    private int _shift;

    private DemoArtEntry? _entry;
    private int _permille;
    private StageFit _fit;
    private (int W, int H) _canvas;
    private Rect2? _view;

    /// <summary>What the bound drawing's strokes cover, in its own units; its whole canvas where there are none to read.</summary>
    private InkBox _ink;

    /// <summary>
    /// Frame milliseconds the drawing has been whole and still cooling, summed in <see cref="_Process"/>
    /// from <see cref="FrameClock.StepMs"/>, or null when not cooling. It is a sum and not a start
    /// tick read off the wall clock: a fixed-step or recorded run renders slower than real time, and
    /// a cooling timed by the wall would end in a frame or two of the video.
    /// </summary>
    private long? _sinceWholeMs;

    public LaserArt()
    {
        MouseFilter = MouseFilterEnum.Ignore;

        _raster = Picture(out _glow);
        _rest = Picture(out _restGlow);
        _layer = Picture(out _layerGlow);

        Resized += Layout;
    }

    /// <summary>
    /// Processing is switched off here and not in the constructor: Godot turns it on at READY for
    /// any node that overrides <c>_Process</c>, after the constructor has run, so a constructor's
    /// <c>SetProcess(false)</c> never held and every new drawing ran one <c>_Process</c> it had nothing to
    /// cool for.
    /// </summary>
    public override void _Ready() => SetProcess(_sinceWholeMs is not null);

    /// <summary>
    /// Raised when <see cref="Problem"/> is first set by a layout, which is after
    /// <see cref="Bind"/>: whether an SVG rasterises is only known once there is a size to
    /// rasterise it at, and a caller that read the problem once on bind would never learn of it.
    /// </summary>
    public event Action? ProblemFound;

    /// <summary>
    /// Why this art cannot be shown: the entry's (a missing file), or that it would not rasterise,
    /// set at the first layout with a size. Null while the art is fine.
    /// </summary>
    public string? Problem { get; private set; }

    /// <summary>
    /// The edge the sheet of light comes up from, in global pixels, or null for straight under what is scanned: with no emitter in
    /// sight, a sheet leaning in from the middle of the frame comes from nowhere. Asked
    /// as it is drawn and not handed over, because the glass is laid out again with the window.
    /// </summary>
    public Func<(Vector2 Left, Vector2 Right)>? Foot { get; init; }

    /// <summary>
    /// The part of this control the scan climbs, in its own pixels, or null for the drawing's ink. A mission scene is shown
    /// through a window that may hold a tenth of the artwork, and a scan of all of it would be out of sight for most of its
    /// time; what stands on the scene is cut by the same row, which is the window's then and not the artwork's.
    /// </summary>
    public Rect2? View
    {
        get => _view;
        set
        {
            if (value != _view)
            {
                _view = value;
                if (_permille is > 0 and < 1000 || _sinceWholeMs is not null)
                {
                    ApplyTrace();
                }
            }
        }
    }

    /// <summary>Shows <paramref name="entry"/>, with nothing drawn until <see cref="Trace"/> says otherwise.</summary>
    public void Bind(DemoArtEntry entry)
    {
        _entry = entry;
        Problem = entry.Problem;
        _permille = 0;
        _shift = 0;
        _rest.Texture = null;
        _layer.Texture = null;
        _sinceWholeMs = null;
        _canvas = entry.Drawing?.Canvas ?? (0, 0);
        _ink = entry.Drawing is { } drawing ? InkBox.Of(drawing) : default;
        _raster.Texture = null;
        _raster.Visible = false;
        SetProcess(false);

        Layout();
        ApplyTrace();
    }

    /// <summary>
    /// Draws <paramref name="permille"/> of the art from its foot up, clamped to 0..1000. At 1000 it is whole and what was
    /// drawn last goes on cooling (<see cref="ScanReveal.CoolMs"/>); a jump straight from nothing to whole was
    /// never scanned, and is shown cold.
    /// </summary>
    public void Trace(int permille)
    {
        permille = Math.Clamp(permille, 0, 1000);
        if (permille == _permille || _entry is null)
        {
            return;
        }

        _sinceWholeMs = permille == 1000 && _permille > 0 ? 0 : null;
        _permille = permille;
        SetProcess(_sinceWholeMs is not null);
        ApplyTrace();
    }

    /// <summary>
    /// Lets the drawing's shift layer go to <paramref name="permille"/>, clamped to 0..1000: at 0 the
    /// drawing is whole, at 1000 the layer is gone. A drawing with no shift layer, or one not yet
    /// traced whole, ignores it, so a plate can hand every drawing its step's shift.
    /// </summary>
    public void Shift(int permille)
    {
        permille = _entry?.Shift is null ? 0 : Math.Clamp(permille, 0, 1000);
        if (permille == _shift)
        {
            return;
        }

        _shift = permille;
        ApplyTrace();
    }

    public override void _Process(double delta)
    {
        // Only while cooling: a cold drawing is its raster alone, and nothing about it changes until the next Trace.
        if (_sinceWholeMs is not { } cooled)
        {
            SetProcess(false);
            return;
        }

        cooled += FrameClock.StepMs(delta);
        _sinceWholeMs = ScanReveal.Cold(cooled) ? null : cooled;
        SetProcess(_sinceWholeMs is not null);
        ApplyTrace();
    }

    public override void _Draw()
    {
        DrawRipple();
        DrawLight();
    }

    /// <summary>
    /// The sheet of light from the foot up to the row, and the row, as wide as what is scanned. Nothing at either end of a
    /// scan, and nothing for art that is not there to be lit.
    /// </summary>
    private void DrawLight()
    {
        var box = Scanned();
        var moment = ScanReveal.At(box.Top, box.Bottom, _permille);
        if (!moment.Lit || _glow is null || _raster.Texture is null)
        {
            return;
        }

        var (left, right) = (new Vector2(box.Left, moment.Row), new Vector2(box.Right, moment.Row));
        var (footLeft, footRight) = LightFrom(box);

        // A row still at the foot has no sheet under it, and a polygon with no area is one Godot logs an error for.
        if (Mathf.Min(footLeft.Y, footRight.Y) - moment.Row > 1f)
        {
            DrawPolygon(
                new[] { left, right, footRight, footLeft },
                new[] { ShellPalette.ScanHead, ShellPalette.ScanHead, ShellPalette.ScanFoot, ShellPalette.ScanFoot });
        }

        var under = new Vector2(0f, Mathf.Min(RowGlow, box.Bottom - moment.Row));
        if (under.Y > 1f && box.Width > 1f)
        {
            DrawPolygon(
                new[] { left, right, right + under, left + under },
                new[] { ShellPalette.ScanRow, ShellPalette.ScanRow, Colors.Transparent, Colors.Transparent });
        }

        DrawLine(left, right, ShellPalette.ScanRow, RowWidth);
    }

    /// <summary>What the scan climbs, in this control's pixels: <see cref="View"/>, or the ink with the row's reach at its sides.</summary>
    private InkBox Scanned()
    {
        if (_view is { } view)
        {
            return new InkBox(view.Position.X, view.Position.Y, view.End.X, view.End.Y);
        }

        var scale = _fit.ScalePermille / 1000f;
        return new InkBox(
            _fit.OffsetX + (Mathf.Max(0f, _ink.Left - RowReach) * scale),
            _fit.OffsetY + (_ink.Top * scale),
            _fit.OffsetX + (Mathf.Min(_canvas.W, _ink.Right + RowReach) * scale),
            _fit.OffsetY + (_ink.Bottom * scale));
    }

    /// <summary>Where the sheet stands, in this control's pixels: <see cref="Foot"/>'s edge, or the middle of the foot of what is scanned.</summary>
    private (Vector2 Left, Vector2 Right) LightFrom(InkBox box)
    {
        if (Foot is not null)
        {
            var (left, right) = Foot();
            var own = GetGlobalTransform().AffineInverse();
            return (own * left, own * right);
        }

        var (middle, half) = ((box.Left + box.Right) / 2f, box.Width * FootShare / 2f);
        return (new Vector2(middle - half, box.Bottom), new Vector2(middle + half, box.Bottom));
    }

    /// <summary>The raster for the current permille: cut at the row, hot just under it, and with neither once it is whole and cold.</summary>
    private void ApplyTrace()
    {
        if (_entry is null)
        {
            return;
        }

        var shifting = Shifting;
        _raster.Visible = _permille > 0 && _raster.Texture is not null && !shifting;
        Tint(_raster, _glow, _glow is null ? _permille / 1000f : 1f);

        (float Row, float Tail)? scan = null;
        if (_permille < 1000 || _sinceWholeMs is not null)
        {
            var box = Scanned();
            var moment = ScanReveal.At(box.Top, box.Bottom, _permille, _sinceWholeMs ?? 0);
            var canvas = GetGlobalTransform();
            scan = ((canvas * new Vector2(0f, moment.Row)).Y, moment.Tail * canvas.Scale.Y);
        }

        ProjectionGlow.Scan(_glow, scan);
        ApplyShift(shifting);
        QueueRedraw();
    }

    /// <summary>
    /// The fitted raster at the control's size. An SVG with no drawing has no canvas of its own
    /// here, so its natural size is learned from a raster at full scale, which the cache keeps.
    /// </summary>
    private void Layout()
    {
        if (_entry?.Svg is not { } svg)
        {
            return;
        }

        var size = ((int)Size.X, (int)Size.Y);
        if (size.Item1 <= 0 || size.Item2 <= 0)
        {
            return;
        }

        var key = $"demo:{_entry.Path}";

        if (_canvas.W <= 0 || _canvas.H <= 0)
        {
            if (SvgRaster.Rasterise(key, svg, 1000) is not { } natural)
            {
                Unrasterisable();
                return;
            }

            _canvas = (natural.GetWidth(), natural.GetHeight());
            _ink = new InkBox(0f, 0f, _canvas.W, _canvas.H);
        }

        _fit = StageGeometry.Fit(_canvas, size);
        var texture = SvgRaster.Rasterise(key, svg, _fit.ScalePermille);

        if (texture is null && _fit.ScalePermille > 0)
        {
            Unrasterisable();
            return;
        }

        _raster.Position = new Vector2(_fit.OffsetX, _fit.OffsetY);
        _raster.Size = new Vector2(
            StageGeometry.Scale(_canvas.W, _fit.ScalePermille),
            StageGeometry.Scale(_canvas.H, _fit.ScalePermille));
        _raster.Texture = texture;

        if (_entry.Shift is { } shift)
        {
            // The halves at the whole drawing's fit, so stacked they stand exactly where it does.
            foreach (var (half, svgHalf, name) in new[] { (_rest, shift.Rest, "rest"), (_layer, shift.Layer, "shift") })
            {
                half.Position = _raster.Position;
                half.Size = _raster.Size;
                half.Texture = SvgRaster.Rasterise($"{key}#{name}", svgHalf, _fit.ScalePermille);
            }
        }

        ApplyTrace();
    }

    /// <summary>
    /// Marks the art as one that will not rasterise (<see cref="SvgRaster"/> has warned), once.
    /// The light goes with it: a row climbing an empty frame would promise a drawing.
    /// </summary>
    private void Unrasterisable()
    {
        _raster.Texture = null;
        _raster.Visible = false;

        if (Problem is not null || _entry is null)
        {
            return;
        }

        Problem = $"'{_entry.Path}' would not rasterise";
        ProblemFound?.Invoke();
    }

    /// <summary>A picture's opacity, which goes through its tint's alpha, because the projection shader discards a modulate.</summary>
    private static void Tint(TextureRect picture, ShaderMaterial? glow, float alpha) =>
        ProjectionGlow.Tint(picture, glow, new Color(ShellPalette.Projection, ShellPalette.Projection.A * alpha));

    /// <summary>Whether the shift layer is going or gone: the drawing is whole and both halves rasterised.</summary>
    private bool Shifting =>
        _shift > 0 && _permille >= 1000 && _rest.Texture is not null && _layer.Texture is not null;

    /// <summary>
    /// The two halves for the current shift: hidden while the drawing is whole, the rest at full
    /// strength and the layer folded and faded (<see cref="PlateShiftRipple.LayerAt"/>) about the
    /// ring's centre while it goes, and the rest alone once it has gone.
    /// </summary>
    private void ApplyShift(bool shifting)
    {
        _rest.Visible = shifting;
        _layer.Visible = shifting && _shift < 1000;

        if (!shifting || _entry?.Shift is not { } shift)
        {
            return;
        }

        Tint(_rest, _restGlow, 1f);

        var fold = PlateShiftRipple.LayerAt(_shift);
        var scale = _fit.ScalePermille / 1000f;
        _layer.PivotOffset = new Vector2(shift.Centre.X * scale, shift.Centre.Y * scale);
        _layer.Scale = new Vector2(fold.ScaleX, fold.ScaleY);
        Tint(_layer, _layerGlow, fold.Alpha);
    }

    /// <summary>The ripple's rings at the current shift, over the halves, in the projection's colours.</summary>
    private void DrawRipple()
    {
        if (!Shifting || _entry?.Shift is not { } shift || _fit.ScalePermille <= 0)
        {
            return;
        }

        var scale = _fit.ScalePermille / 1000f;
        var centre = ToStage(shift.Centre, scale);
        var width = Mathf.Max(1f, RippleWidth * scale);

        foreach (var ring in PlateShiftRipple.RingsAt(_shift))
        {
            var radius = ring.Radius * shift.Radius * scale;
            if (radius <= width)
            {
                continue;
            }

            GlowArc(this, centre, radius, 0f, Mathf.Tau, RippleSegments, width, ring.Alpha);
        }
    }

    /// <summary>
    /// Draws an arc on <paramref name="on"/> as the projection's lines are drawn: <paramref name="width"/> pixels wide over
    /// its glow, <see cref="HaloWidths"/> as wide, both at <paramref name="alpha"/> of their strength.
    /// </summary>
    internal static void GlowArc(CanvasItem on, Vector2 centre, float radius, float from, float to, int segments, float width, float alpha)
    {
        var (light, halo) = (ShellPalette.Projection, ShellPalette.ProjectionHalo);
        on.DrawArc(centre, radius, from, to, segments, new Color(halo, halo.A * alpha), width * HaloWidths, antialiased: true);
        on.DrawArc(centre, radius, from, to, segments, new Color(light, light.A * alpha), width, antialiased: true);
    }

    /// <summary>
    /// A raster of the drawing or of one half of it, with its own material. It stands behind this control's own drawing, so
    /// the light and the ripple lie over it rather than under it.
    /// </summary>
    private TextureRect Picture(out ShaderMaterial? glow)
    {
        var picture = new TextureRect
        {
            MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            ShowBehindParent = true,
            Visible = false,
        };
        glow = ProjectionGlow.Create();
        ProjectionGlow.Apply(picture, glow);
        AddChild(picture);
        return picture;
    }

    private Vector2 ToStage((float X, float Y) point, float scale) =>
        new(_fit.OffsetX + (point.X * scale), _fit.OffsetY + (point.Y * scale));
}
