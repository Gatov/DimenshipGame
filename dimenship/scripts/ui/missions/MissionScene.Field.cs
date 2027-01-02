using System;
using System.Collections.Generic;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The scene's field: its rocks, with the puffs and the scan ring drawn among them, and the readings over it. Apart from the
/// rest of the scene because none of it is an actor stood by the pose.
/// </summary>
public sealed partial class MissionScene
{
    /// <summary>The rocks <see cref="Read"/> is placing the weights of, and what it asks with, one for one.</summary>
    private readonly List<Rock> _weighed = new();

    private readonly List<(long Left, StageBox[] Places)> _weights = new();

    /// <summary>
    /// Places the feed's readings (seeded rock field spec, Decision 10): a cargo bar over each miner out of the craft, and
    /// the kilograms left under each rock. Two miners at one rock stand a bot's width apart, so the usual place of a reading
    /// is often another miner's, or the rock's own number is where one hangs its bar; each takes the first of its places
    /// that is clear of them, of the cuts under way, of the host's strips and of the control's sides
    /// (<see cref="StageMarks.FirstClear"/>), the bars first, because a rock has four sides to choose from and a miner two, and then the
    /// weights, the heaviest rock's first (<see cref="StageMarks.PlaceWeights"/>). A
    /// rock with no clear place shows no weight; a bar only has to be in sight, since crossed by something it reads still. Only miners at rest are kept clear of: one
    /// flying past would have every number it crossed hop aside. Where the miners are too small to draw there are no readings: a bar over a dot has nobody to be of.
    /// </summary>
    private void Read()
    {
        var scale = _fit.Scale;
        var letters = Math.Clamp(Mathf.RoundToInt(WeightSize * scale), LeastWeightPx, MostWeightPx);
        _readings.Visible = Live && _rocks.Visible && SceneWhole && _crew[0].Miner.Side * scale >= LocatorPx;

        if (!_readings.Visible)
        {
            return;
        }

        var room = new StageBox(0f, _covered.Top, Size.X, Size.Y - _covered.Top - _covered.Bottom);
        Span<StageBox> taken = stackalloc StageBox[3 * _crew.Count];
        var held = 0;

        foreach (var crew in _crew)
        {
            var lane = crew.Reading;
            if (lane is { Seen: true, Flying: false })
            {
                var half = lane.Side * 0.4f;
                taken[held++] = new StageBox(lane.Centre.X - half, lane.Centre.Y - half, 2f * half, 2f * half);
            }

            if (lane is { Seen: true, Cutting: { } face })
            {
                // From the miner to its rock is where the laser and the dust are.
                var edge = lane.Side * 0.25f;
                var (from, to) = (lane.Centre.Min(face), lane.Centre.Max(face));
                taken[held++] = new StageBox(from.X - edge, from.Y - edge, to.X - from.X + (2f * edge), to.Y - from.Y + (2f * edge));
            }
        }

        _readings.Bars.Clear();

        foreach (var crew in _crew)
        {
            var lane = crew.Reading;
            if (!lane.Seen)
            {
                continue;
            }

            var (width, height) = (lane.Side * 0.83f, Math.Max(2f, 1.7f * scale));
            var (left, away) = (lane.Centre.X - (width / 2f), lane.Side * 0.65f);
            ReadOnlySpan<StageBox> places =
            [
                new(left, lane.Centre.Y - away - height, width, height),
                new(left, lane.Centre.Y + away, width, height),
            ];

            var place = StageMarks.FirstClear(places, taken[..held], room);
            place = place < 0 ? StageMarks.FirstClear(places, default, room) : place;

            if (place >= 0)
            {
                _readings.Bars.Add((places[place], lane.Fill, lane.Strength));
                taken[held++] = places[place];
            }
        }

        _readings.LetterSize = letters;
        _weighed.Clear();
        _weights.Clear();

        foreach (var rock in _rocks.Rocks)
        {
            rock.WeightAt = null;

            if (rock.Radius <= 0f)
            {
                continue;
            }

            var (width, centre, away) = (_readings.WidthOf(rock), Stage(rock.At), (rock.Whole + 3f) * scale);
            var places = rock.Places;
            places[0] = new(centre.X - (width / 2f), centre.Y + away, width, letters);
            places[1] = new(centre.X - (width / 2f), centre.Y - away - letters, width, letters);
            places[2] = new(centre.X + away, centre.Y - (letters / 2f), width, letters);
            places[3] = new(centre.X - away - width, centre.Y - (letters / 2f), width, letters);
            _weighed.Add(rock);
            _weights.Add((rock.WeightOf, places));
        }

        Span<int> placed = stackalloc int[_weights.Count];
        StageMarks.PlaceWeights(_weights, taken[..held], room, placed);
        for (var i = 0; i < placed.Length; i++)
        {
            if (placed[i] >= 0)
            {
                var at = _weighed[i].Places[placed[i]];
                _weighed[i].WeightAt = new Vector2(at.X, at.Y);
            }
        }

        _readings.QueueRedraw();
    }

    /// <summary>
    /// One rock of the trip's: its number in the run, the index it turns by (<see cref="RockLook.Index"/>), where it stands
    /// in scene units, its pebble, the radius it had whole, how far it is from the craft, and the tick of the work it is gone
    /// at, if it goes. What changes is the radius it has at the presented moment, 0 for one that is gone, how strongly it is
    /// drawn, and its weight as <see cref="Readings"/> writes it.
    /// </summary>
    private sealed class Rock(int number, int index, Vector2 at, RockDrawing drawing, float whole, float away, long? gone)
    {
        public int Number { get; } = number;

        public int Index { get; } = index;

        public Vector2 At { get; } = at;

        public RockDrawing Drawing { get; } = drawing;

        public float Whole { get; } = whole;

        public float Away { get; } = away;

        public long? Gone { get; } = gone;

        public float Radius { get; set; }

        public float Shown { get; set; }

        /// <summary>What <see cref="Weight"/> says, in milli-units; -1 for nothing yet.</summary>
        public long WeightOf { get; set; } = -1;

        public string Weight { get; set; } = "";

        /// <summary>The weight's width in pixels at a letter size, measured once for each text and size.</summary>
        public (int Letters, float Pixels)? WeightWidth { get; set; }

        /// <summary>Where its weight may be written, best first, filled by <see cref="Read"/>, which runs every frame and would otherwise make these each time.</summary>
        public StageBox[] Places { get; } = new StageBox[4];

        /// <summary>The top left corner of the weight in the control's pixels, or null for one with no place in sight.</summary>
        public Vector2? WeightAt { get; set; }
    }

    /// <summary>
    /// The trip's rocks, every one drawn from this one node, each
    /// turned about its centre by <see cref="RockSpin"/> (rift mining animation spec, Decision 6), with the puffs of those
    /// that are gone and the scan ring of an arrival.
    /// One node and not a rect per rock, because sixteen rotated rects would each need laying out
    /// on every slide of the camera, and here a slide is one redraw.
    /// <para>
    /// A rock is stroked as lines over a dark body, with the glow pass every stroked line has (<see cref="LaserArt.HaloWidths"/>), and not
    /// drawn from a texture through the projection shader. A texture's lines shrink with it, so a rock cut down to a stone
    /// was drawn in hairlines beside a whole one; the shader takes one tint a node, so the rocks could not come up one by
    /// one behind the ring; and every pebble was rasterised at every size as the craft arrived.
    /// </para>
    /// </summary>
    private sealed partial class RockField : Control
    {
        /// <summary>A rock's outline and its facets' edges, in scene units, whatever the rock's size, and how strong an edge is.</summary>
        private const float OutlineWidth = 1.15f, FacetWidth = 0.7f, FacetAlpha = 0.5f;

        private const float RingWidth = 1.2f;

        public List<Rock> Rocks { get; } = new();

        /// <summary>How scene units land in this control's pixels.</summary>
        public SceneFit Fit { get; set; }

        /// <summary>Frame milliseconds of turning, which <see cref="RockSpin.Angle"/> reads.</summary>
        public long SpinMs { get; set; }

        /// <summary>Whether a rock that goes leaves a puff: a feed's, and not a still's.</summary>
        public bool Dusty { get; set; }

        /// <summary>Ticks since the craft arrived (<see cref="MissionTimeline.SinceArrival"/>), which a puff thins by.</summary>
        public float SinceArrival { get; set; }

        /// <summary>The craft, in scene units, which the ring spreads from.</summary>
        public Vector2 Craft { get; set; }

        /// <summary>The scan ring's radius in scene units and its strength, or null with no arrival to scan.</summary>
        public (float Radius, float Alpha)? Ring { get; set; }

        public override void _Draw()
        {
            var scale = Fit.Scale;
            var view = new Rect2(Vector2.Zero, Size);

            if (Ring is { } ring)
            {
                LaserArt.GlowArc(
                    this, Stage(Fit, Craft), ring.Radius * scale, 0f, Mathf.Tau, 128, Mathf.Max(1f, RingWidth * scale), ring.Alpha);
            }

            foreach (var rock in Rocks)
            {
                if (rock.Radius > 0f)
                {
                    // Half as far again as its outline goes, about, and its glow. The strokes are the cost of a field, and a
                    // window as tall as a feed's leaves some of its rocks out.
                    var reach = Vector2.One * ((rock.Radius * scale * 1.5f) + (OutlineWidth * scale * LaserArt.HaloWidths));
                    if (view.Intersects(new Rect2(Stage(Fit, rock.At) - reach, reach * 2f)))
                    {
                        DrawRock(rock, scale);
                    }
                }
                else if (Dusty && rock.Gone is { } gone)
                {
                    DrawPuff(rock, SinceArrival - gone, scale);
                }
            }
        }

        private void DrawRock(Rock rock, float scale)
        {
            var (sin, cos) = MathF.SinCos((float)RockSpin.Angle(rock.Index, SpinMs));
            var turned = new Transform2D(new Vector2(cos, sin), new Vector2(-sin, cos), Stage(Fit, rock.At)).ScaledLocal(Vector2.One * rock.Radius * scale);
            var outline = rock.Drawing.Outline;
            Span<Vector2> points = stackalloc Vector2[outline.Length];
            Put(outline, turned, points);

            var (light, halo, body) = (ShellPalette.Projection, ShellPalette.ProjectionHalo, ShellPalette.RockBody);
            var width = Mathf.Max(1f, OutlineWidth * scale);

            // The outline repeats its first point last, which a filled polygon must not. A rock's last crumbs are all outline,
            // and too small a polygon is one Godot cannot fill and logs an error for.
            if (rock.Radius * scale > width)
            {
                DrawColoredPolygon(points[..^1], new Color(body, body.A * rock.Shown), default, null);
            }

            DrawPolyline(points, new Color(halo, halo.A * rock.Shown), width * LaserArt.HaloWidths, antialiased: true);
            DrawPolyline(points, new Color(light, light.A * rock.Shown), width, antialiased: true);

            foreach (var facet in rock.Drawing.Facets)
            {
                DrawFacet(facet, turned, new Color(light, light.A * rock.Shown * FacetAlpha), Mathf.Max(1f, FacetWidth * scale));
            }
        }

        private void DrawFacet(Vector2[] facet, in Transform2D turned, Color colour, float width)
        {
            Span<Vector2> points = stackalloc Vector2[facet.Length];
            Put(facet, turned, points);
            DrawPolyline(points, colour, width, antialiased: true);
        }

        private void DrawPuff(Rock rock, float ticks, float scale)
        {
            for (var i = 0; i < CuttingDust.PuffCount; i++)
            {
                if (CuttingDust.Puff(i, ticks, rock.Number, (rock.At.X, rock.At.Y), rock.Whole) is { } speck)
                {
                    DrawSpeck(this, speck, Stage(Fit, new Vector2(speck.X, speck.Y)), scale, ShellPalette.Projection);
                }
            }
        }

        private static void Put(Vector2[] line, in Transform2D turned, Span<Vector2> points)
        {
            for (var i = 0; i < line.Length; i++)
            {
                points[i] = turned * line[i];
            }
        }
    }

    /// <summary>
    /// The feed's readings over the scene: the kilograms left of each rock and a bar of each miner's cargo, which turns the
    /// colour of a thing done when the miner is full. Where each goes is <see cref="Read"/>'s; this writes them, over every
    /// actor, because a number under a miner is no number.
    /// </summary>
    private sealed partial class Readings(RockField field) : Control
    {
        /// <summary>
        /// How strong a weight and a bar's trough are. A weight is in the title's colour and not the body's, which the brightest
        /// clouds of a field's nebula all but swallow, and held back so that the rock over it is still seen first.
        /// </summary>
        private const float WeightAlpha = 0.75f, TroughAlpha = 0.9f;

        /// <summary>
        /// The dark edge about a weight, in pixels. The stars, the dust and the lane of dashes run behind the numbers, and one
        /// beside a comma reads as another number.
        /// </summary>
        private const int WeightEdge = 5;

        /// <summary>How far down its box a line of writing stands, as a share of its letters' size.</summary>
        private const float Baseline = 0.8f;

        private Font? _font;

        public int LetterSize { get; set; }

        /// <summary>Each bar's box, in this control's pixels, how full it is, 0 to 1, and how strongly it is drawn.</summary>
        public List<(StageBox Box, float Fill, float Strength)> Bars { get; } = new();

        /// <summary>How wide <paramref name="rock"/>'s weight is written at <see cref="LetterSize"/>, in pixels.</summary>
        public float WidthOf(Rock rock)
        {
            if (rock.WeightWidth is not { } width || width.Letters != LetterSize)
            {
                width = (LetterSize, Face().GetStringSize(rock.Weight, HorizontalAlignment.Left, -1, LetterSize).X);
                rock.WeightWidth = width;
            }

            return width.Pixels;
        }

        public override void _Draw()
        {
            foreach (var rock in field.Rocks)
            {
                if (rock.WeightAt is { } at && rock.Shown > 0f)
                {
                    var foot = at + new Vector2(0f, LetterSize * Baseline);
                    var edge = ShellPalette.RockBody;
                    DrawStringOutline(
                        Face(), foot, rock.Weight, HorizontalAlignment.Left, -1, LetterSize, WeightEdge, new Color(edge, edge.A * rock.Shown));
                    DrawString(
                        Face(), foot, rock.Weight, HorizontalAlignment.Left, -1, LetterSize,
                        new Color(ShellPalette.TextTitle, WeightAlpha * rock.Shown));
                }
            }

            foreach (var (box, fill, strength) in Bars)
            {
                var full = fill >= 1f ? ShellPalette.StateOk : ShellPalette.Projection;
                DrawRect(new Rect2(box.X, box.Y, box.Width, box.Height), new Color(ShellPalette.BorderCard, TroughAlpha * strength));
                DrawRect(new Rect2(box.X, box.Y, box.Width * fill, box.Height), new Color(full, strength));
            }
        }

        private Font Face() => _font ??= GetThemeFont("font", ShellTheme.Value);
    }
}
