using System;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Faint copies of a craft that is not wholly at its site, drifting and flickering, each hull with its drive (<see cref="CraftCopy"/>
/// says how strong and where). At a site the craft does not enter they are all there is of it: two, drawn behind the scene's lines
/// with none of the station's lit marks, because those stand on the ground of the place the craft is in (evidence bot spec, Decision 7).
/// </summary>
public sealed partial class GhostCraft : Control
{
    private readonly Copy[] _copies;

    private float _shown;

    /// <summary>The copies it draws, the farthest first.</summary>
    public GhostCraft(params CraftCopy[] copies)
    {
        _copies = Array.ConvertAll(copies, copy => new Copy(copy));
        foreach (var copy in _copies)
        {
            AddChild(copy);
        }
    }

    /// <summary>
    /// Stands the copies at <paramref name="station"/>, <paramref name="shown"/> of the way in, from 0 to 1. Their textures are of the scale the
    /// scene was last laid out at, <paramref name="rasterPermille"/>, and not of <paramref name="fit"/>'s: a zoom goes through a new scale every
    /// frame, and would draw the craft's file anew on its way.
    /// </summary>
    public void Show(float shown, (int X, int Y) station, SceneFit fit, int rasterPermille)
    {
        _shown = shown;
        Visible = _shown > 0f;

        foreach (var copy in _copies)
        {
            copy.Stand(station, fit, rasterPermille);
        }

        Idle(0, 0);
    }

    /// <summary>The drift and the flicker on frame time; a card and reduce motion leave it at 0 and the copies stand apart, still.</summary>
    public void Idle(long ms, double drive)
    {
        if (Visible)
        {
            foreach (var copy in _copies)
            {
                copy.Idle(ms, drive, _shown);
            }
        }
    }

    /// <summary>Cuts and heats the copies at a scan's row, or puts that away (<see cref="ProjectionGlow.Scan"/>).</summary>
    public void Scan((float Row, float Tail)? scan)
    {
        foreach (var copy in _copies)
        {
            copy.Scan(scan);
        }
    }

    private sealed partial class Copy : Control
    {
        private readonly CraftCopy _copy;
        private readonly ShaderMaterial? _glow = ProjectionGlow.Create();
        private (int X, int Y) _station;
        private SceneFit _fit;
        private int _rasterPermille;
        private Vector2 _stray;
        private float _drive;

        public Copy(CraftCopy copy)
        {
            _copy = copy;
            MouseFilter = MouseFilterEnum.Ignore;
            ProjectionGlow.Apply(this, _glow);
        }

        public void Stand((int X, int Y) station, SceneFit fit, int rasterPermille) => (_station, _fit, _rasterPermille) = (station, fit, rasterPermille);

        public void Idle(long ms, double drive, float shown)
        {
            var (x, y) = _copy.StrayAt(ms);
            _stray = new Vector2(x, y);
            _drive = (float)drive * _copy.Side;
            ProjectionGlow.Tint(this, _glow, new Color(ShellPalette.Projection, _copy.StrengthAt(ms) * shown));
            QueueRedraw();
        }

        public void Scan((float Row, float Tail)? scan) => ProjectionGlow.Scan(_glow, scan);

        public override void _Draw()
        {
            var scale = _fit.Scale;
            var side = MissionGlyphs.CraftSide * scale;
            var at = CovertStage.StageIn(_fit, _station.X + _stray.X, _station.Y + _stray.Y);
            foreach (var (name, turn) in new[] { ("craft", 0f), ("craft_drive", _drive) })
            {
                if (MissionArtLibrary.GlyphTexture(name, _rasterPermille) is { } texture)
                {
                    DrawSetTransform(at, turn, Vector2.One);
                    DrawTextureRect(texture, new Rect2(-side / 2, -side / 2, side, side), tile: false);
                }
            }

            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }
}
