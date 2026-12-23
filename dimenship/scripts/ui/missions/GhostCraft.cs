using System;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The craft at a site it does not enter: two faint copies of it in the stratum next door, drifting against each other and
/// flickering, never one and never solid (evidence bot spec, Decision 7). Drawn behind the scene's lines, with none of the
/// station's lit marks, because those stand on the ground of the place the craft is in.
/// </summary>
public sealed partial class GhostCraft : Control
{
    /// <summary>How strongly each copy is seen at most, and how far it strays from the station in scene units.</summary>
    private const float Near = 0.30f, Far = 0.17f, Stray = 5f;

    private readonly Copy _near = new(Near, 1f), _far = new(Far, -1f);

    private float _shown;

    public GhostCraft()
    {
        AddChild(_far);
        AddChild(_near);
    }

    public void Show(CraftShift craft, (int X, int Y) station, StageFit fit)
    {
        _shown = craft.Presence switch
        {
            CraftPresence.ShiftingIn => craft.Permille / 1000f,
            CraftPresence.ShiftingOut => 1f - (craft.Permille / 1000f),
            _ => craft.Shown ? 1f : 0f,
        };
        Visible = _shown > 0f;

        foreach (var copy in new[] { _near, _far })
        {
            copy.Stand(station, fit);
        }

        Idle(0, 0);
    }

    /// <summary>The drift and the flicker on frame time; a card and reduce motion leave it at 0 and the copies stand apart, still.</summary>
    public void Idle(long ms, double drive)
    {
        if (Visible)
        {
            _near.Idle(ms, drive, _shown);
            _far.Idle(ms, drive, _shown);
        }
    }

    private sealed partial class Copy : Control
    {
        private readonly float _strength, _side;
        private readonly ShaderMaterial? _glow = ProjectionGlow.Create();
        private (int X, int Y) _station;
        private StageFit _fit;
        private Vector2 _stray;
        private float _drive;

        public Copy(float strength, float side)
        {
            _strength = strength;
            _side = side;
            MouseFilter = MouseFilterEnum.Ignore;
            ProjectionGlow.Apply(this, _glow);
        }

        public void Stand((int X, int Y) station, StageFit fit) => (_station, _fit) = (station, fit);

        public void Idle(long ms, double drive, float shown)
        {
            double Wave(double period, double phase) => Math.Sin((Math.Tau * ms / period) + phase);
            _stray = new Vector2(Stray * _side * (float)(0.7 + (0.3 * Wave(5300, 0))), 2f * (float)Wave(3700, _side));
            _drive = (float)drive * _side;
            var flicker = 0.82 + (0.18 * Wave(910, _side) * Wave(2300, 1));
            var tint = new Color(ShellPalette.Projection, _strength * shown * (float)flicker);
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
            var scale = _fit.ScalePermille / 1000f;
            var side = MissionGlyphs.CraftSide * scale;
            var at = new Vector2(_fit.OffsetX + ((_station.X + _stray.X) * scale), _fit.OffsetY + ((_station.Y + _stray.Y) * scale));
            foreach (var (name, turn) in new[] { ("craft", 0f), ("craft_drive", _drive) })
            {
                if (MissionArtLibrary.Glyph(name) is { } svg && SvgRaster.Rasterise($"glyph:{name}", svg, _fit.ScalePermille) is { } texture)
                {
                    DrawSetTransform(at, turn, Vector2.One);
                    DrawTextureRect(texture, new Rect2(-side / 2, -side / 2, side, side), tile: false);
                }
            }

            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }
}
