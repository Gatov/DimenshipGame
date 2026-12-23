using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Draws some parts of a rig (<see cref="RigArt"/>) in one colour, where <see cref="RigPose"/> stands them. One view per
/// colour and not per part: the projection shader writes its tint over whatever a part was drawn with, so parts that fade
/// apart (the evidence bot's kit going away while its dome stays) need a material each.
/// </summary>
public sealed partial class RigView : Control
{
    /// <summary>The halo's reach in screen pixels, <c>projection.gdshader</c>'s own, which a scene drawn at one to one has.</summary>
    private const float HaloPx = 3f;

    private readonly RigArt _art;
    private readonly HashSet<string> _drawn;
    private readonly ShaderMaterial? _glow;

    private IReadOnlyList<PlacedPart> _placed = Array.Empty<PlacedPart>();
    private StageFit _fit;

    /// <summary>A view of the parts of <paramref name="art"/> named in <paramref name="parts"/>, or of all of them when none is.</summary>
    public RigView(RigArt art, params string[] parts)
    {
        _art = art;
        _drawn = (parts.Length > 0 ? parts : art.Parts.Select(p => p.Id)).ToHashSet();
        _glow = ProjectionGlow.Create();
        MouseFilter = MouseFilterEnum.Ignore;
        ProjectionGlow.Apply(this, _glow);
    }

    public void Show(IReadOnlyList<PlacedPart> placed, StageFit fit, Color tint)
    {
        Visible = tint.A > 0.004f;
        _placed = placed;
        _fit = fit;
        if (_glow is not null)
        {
            _glow.SetShaderParameter("tint", tint);
        }
        else
        {
            SelfModulate = tint;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        // Each piece is rasterised on a scale of its own, so the halo is set in its pixels to come out the width it has on
        // the scene's lines. A halo of another width is how the eye would find the light that is not one.
        var shown = _fit.ScalePermille * _art.ScalePermille / 1000;
        var scale = shown / 1000f;

        foreach (var placed in _placed)
        {
            var piece = _art.PieceOf(placed.Part);
            if (!_drawn.Contains(placed.Part.Id) || Math.Abs(placed.Mirror) < 0.02
                || MissionArtLibrary.Piece(piece) is not { } svg
                || SvgRaster.Rasterise($"rig:{piece.Artwork}", svg, shown) is not { } texture)
            {
                continue;
            }

            var perPixel = texture.GetWidth() / (piece.Canvas.Width * scale);
            _glow?.SetShaderParameter("halo_px", Mathf.Min(8f, HaloPx * perPixel));

            // Drawn past its own edges, so a halo that leaves the canvas is not cut off square.
            var size = new Vector2(piece.Canvas.Width, piece.Canvas.Height) * scale;
            var pad = new Vector2(HaloPx + 1f, HaloPx + 1f);
            var origin = -new Vector2(piece.Pivot.X, piece.Pivot.Y) * scale;
            var (from, to) = (origin - pad, origin + size + pad);
            var (uvFrom, uvTo) = (-pad / size, Vector2.One + (pad / size));

            DrawSetTransform(
                new Vector2(_fit.OffsetX + ((float)placed.X * _fit.ScalePermille / 1000f), _fit.OffsetY + ((float)placed.Y * _fit.ScalePermille / 1000f)),
                (float)placed.Angle, new Vector2((float)placed.Mirror, 1f));
            DrawPolygon(
                new[] { from, new Vector2(to.X, from.Y), to, new Vector2(from.X, to.Y) },
                new[] { Colors.White },
                new[] { uvFrom, new Vector2(uvTo.X, uvFrom.Y), uvTo, new Vector2(uvFrom.X, uvTo.Y) },
                texture);
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
