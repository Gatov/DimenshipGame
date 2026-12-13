using System;
using System.Collections.Generic;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One piece of demo line art drawn on like a laser trace (publisher demo plan 6, D3), fitted
/// into the control by <see cref="StageGeometry.Fit"/>. <see cref="Trace"/> is told how much is
/// drawn; when is the caller's, so a plate or briefing that finishes at a click finishes every
/// drawing with it.
/// <para>
/// <b>The trace is vectors and the finish is the raster.</b> While the trace runs, the strokes
/// <see cref="StrokeTrace.At"/> answers are stroked here as lines, because a partial drawing is
/// exactly what a rasterised SVG cannot show. Once whole, the art is the same rasterised,
/// projected texture every other piece of line art in the shell is
/// (<see cref="SvgRaster"/> through <see cref="ProjectionGlow"/>), and the vectors crossfade out
/// over <see cref="CrossfadeMs"/>. Leaving the vectors up instead would make a finished trace a
/// second rendering of the art, near but never quite the projection the loadout stage and the
/// mission scenes draw, and the same lawyer would look different on the plate and in a briefing.
/// </para>
/// <para>
/// <b>Nothing here names a colour but the palette's</b>: the line is
/// <see cref="ShellPalette.Projection"/>, its glow pass <see cref="ShellPalette.ProjectionHalo"/>,
/// and the raster is tinted by the projection shader from the same palette entry. A trace in any
/// other colour would visibly change hue as it settled into the raster.
/// </para>
/// <para>
/// Art outside the traceable subset has no strokes to trace and fades in instead, its raster's
/// alpha following the permille, so a drawing that uses a shape the tracer cannot read costs the
/// trace and not the picture. A missing file, or art that will not rasterise, is a
/// <see cref="Problem"/>, and the caller decides what to show in its place.
/// </para>
/// </summary>
public sealed partial class LaserArt : Control
{
    /// <summary>How long the finished trace's vectors take to fade off the raster, in frame milliseconds.</summary>
    public const int CrossfadeMs = 150;

    /// <summary>The glow pass is this many times the width of the line it glows under.</summary>
    internal const float HaloWidths = 3f;

    /// <summary>The laser's head is a dot this many times the line's width across.</summary>
    private const float HeadWidths = 2f;

    private readonly TextureRect _raster;
    private readonly ShaderMaterial? _glow;

    private DemoArtEntry? _entry;
    private int _permille;
    private StageFit _fit;
    private (int W, int H) _canvas;
    private TraceFrame? _frame;

    /// <summary>
    /// Frame milliseconds the vectors have been fading off the raster, summed in <see cref="_Process"/>
    /// from <see cref="FrameClock.StepMs"/>, or null when not fading. It is a sum and not a start
    /// tick read off the wall clock: a fixed-step or recorded run renders slower than real time, and
    /// a fade timed by the wall ended in a frame or two of the video.
    /// </summary>
    private long? _fadeMs;

    public LaserArt()
    {
        MouseFilter = MouseFilterEnum.Ignore;

        // Behind this control's own drawing, so the vectors fading out lie over the finished
        // raster rather than under it.
        _raster = new TextureRect
        {
            MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            ShowBehindParent = true,
            Visible = false,
        };
        _glow = ProjectionGlow.Create();
        ProjectionGlow.Apply(_raster, _glow);
        AddChild(_raster);

        Resized += Layout;
    }

    /// <summary>
    /// Processing is switched off here and not in the constructor: Godot turns it on at READY for
    /// any node that overrides <c>_Process</c>, after the constructor has run, so a constructor's
    /// <c>SetProcess(false)</c> never held and every new drawing ran one <c>_Process</c> it had no
    /// fade for.
    /// </summary>
    public override void _Ready() => SetProcess(_fadeMs is not null);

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

    /// <summary>Shows <paramref name="entry"/>, traced to nothing until <see cref="Trace"/> says otherwise.</summary>
    public void Bind(DemoArtEntry entry)
    {
        _entry = entry;
        Problem = entry.Problem;
        _permille = 0;
        _frame = null;
        _fadeMs = null;
        _canvas = entry.Drawing?.Canvas ?? (0, 0);
        _raster.Texture = null;
        _raster.Visible = false;
        SetProcess(false);

        Layout();
        ApplyTrace();
    }

    /// <summary>
    /// Draws <paramref name="permille"/> of the art, clamped to 0..1000. At 1000 the raster shows
    /// and, if any of the trace was on screen, the vectors fade off it; a jump straight from
    /// nothing to whole has no vectors to fade and shows the raster at once.
    /// </summary>
    public void Trace(int permille)
    {
        permille = Math.Clamp(permille, 0, 1000);
        if (permille == _permille || _entry is null)
        {
            return;
        }

        var was = _permille;
        _permille = permille;

        if (_entry.Drawing is not null && permille == 1000 && was > 0)
        {
            _fadeMs = 0;
            SetProcess(true);
        }
        else if (permille < 1000)
        {
            _fadeMs = null;
            SetProcess(false);
        }

        ApplyTrace();
    }

    public override void _Process(double delta)
    {
        // Redrawn every frame only while fading: a settled drawing is the raster alone, and
        // nothing about it changes until the next Trace. With no fade running there is nothing to
        // do and, above all, nothing to clear: the vectors of a trace in progress live in _frame,
        // and a stray call that dropped them would blank a drawing halfway through its trace.
        if (_fadeMs is not { } faded)
        {
            SetProcess(false);
            return;
        }

        _fadeMs = faded + FrameClock.StepMs(delta);

        // Only a fade that has actually ended lets go of the vectors it was fading.
        if (Fade() <= 0f)
        {
            _fadeMs = null;
            _frame = null;
            SetProcess(false);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_frame is null || _fit.ScalePermille <= 0)
        {
            return;
        }

        var alpha = _permille >= 1000 ? Fade() : 1f;
        if (alpha <= 0f)
        {
            return;
        }

        var scale = _fit.ScalePermille / 1000f;
        var line = new Color(ShellPalette.Projection, ShellPalette.Projection.A * alpha);
        var halo = new Color(ShellPalette.ProjectionHalo, ShellPalette.ProjectionHalo.A * alpha);
        var strokes = new List<(Vector2[] Points, float Width)>(_frame.Drawn.Count);

        foreach (var stroke in _frame.Drawn)
        {
            if (stroke.Points.Count < 2)
            {
                continue;
            }

            var points = new Vector2[stroke.Points.Count];
            for (var i = 0; i < points.Length; i++)
            {
                points[i] = ToStage(stroke.Points[i], scale);
            }

            strokes.Add((points, Mathf.Max(1f, stroke.Width * scale)));
        }

        // Every glow beneath every line, so a halo never dims a line drawn before it.
        foreach (var (points, width) in strokes)
        {
            DrawPolyline(points, halo, width * HaloWidths, antialiased: true);
        }

        foreach (var (points, width) in strokes)
        {
            DrawPolyline(points, line, width, antialiased: true);
        }

        if (_frame.Head is { } head && _frame.Drawn.Count > 0)
        {
            var width = Mathf.Max(1f, _frame.Drawn[^1].Width * scale);
            DrawCircle(ToStage(head, scale), width * HeadWidths / 2f, line, antialiased: true);
        }
    }

    /// <summary>The raster and the vectors for the current permille.</summary>
    private void ApplyTrace()
    {
        if (_entry is null)
        {
            return;
        }

        if (_entry.Drawing is { } drawing)
        {
            _frame = _permille >= 1000 && _fadeMs is null ? null : StrokeTrace.At(drawing, _permille);
            _raster.Visible = _permille >= 1000 && _raster.Texture is not null;
            RasterAlpha(1f);
        }
        else
        {
            _frame = null;
            _raster.Visible = _permille > 0 && _raster.Texture is not null;
            RasterAlpha(_permille / 1000f);
        }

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

        ApplyTrace();
    }

    /// <summary>
    /// Marks the art as one that will not rasterise (<see cref="SvgRaster"/> has warned), once.
    /// The trace is dropped with it: a drawing that would trace and then vanish at its finish is
    /// worse than one left out.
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

    /// <summary>
    /// The raster's opacity. The projection shader writes its colour from its tint and discards
    /// the modulate, so the fade goes through the tint's alpha; with no shader the fallback is the
    /// projection colour as a modulate, and the fade goes there.
    /// </summary>
    private void RasterAlpha(float alpha)
    {
        var tint = new Color(ShellPalette.Projection, ShellPalette.Projection.A * alpha);

        if (_glow is not null)
        {
            _glow.SetShaderParameter("tint", tint);
        }
        else
        {
            _raster.SelfModulate = tint;
        }
    }

    /// <summary>How much of the vectors is left over the finished raster: 1 at the start of the crossfade, 0 at its end and after.</summary>
    private float Fade()
    {
        if (_fadeMs is not { } elapsed)
        {
            return 0f;
        }

        return elapsed >= CrossfadeMs ? 0f : 1f - (elapsed / (float)CrossfadeMs);
    }

    private Vector2 ToStage((float X, float Y) point, float scale) =>
        new(_fit.OffsetX + (point.X * scale), _fit.OffsetY + (point.Y * scale));
}
