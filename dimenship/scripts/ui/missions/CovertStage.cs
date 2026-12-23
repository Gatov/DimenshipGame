using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The evidence trip's stage (evidence bot spec): the corridor's lights, the ripple, the bot that passes for one more light,
/// the cleaner, and the viewfinder of the recording. <see cref="MissionScene"/> hosts it at a site its craft does not enter.
/// <para>
/// <b>It draws and works nothing out.</b> Where everyone is and how they lean is <see cref="CovertActors"/>' at the trip's
/// moment, so a paused feed, a jump and a still card draw one picture. Frame time reaches it only through
/// <see cref="Idle"/>, and is worth a unit or two of drift.
/// </para>
/// <para>
/// <b>The disguise is a light, not a fade.</b> The bot's dome is a light's outline in a light's colour and it is lit by the
/// same <see cref="Lamp"/> as every light in the row; its thrusters, fin and antenna slide into it. The one thing that
/// gives it away is its lens, which is drawn at every moment, so a viewer can always say which of the lights is ours.
/// </para>
/// </summary>
public sealed partial class CovertStage : Control
{
    /// <summary>The ripple's half width and half height in scene units, wide enough for the bot and its antenna, and how long it takes to open, in permille of the work.</summary>
    private const double RippleWidth = 11, RippleHeight = 40, RippleOpens = 12;

    /// <summary>How long the cleaner takes to come into sight in a doorway, in permille of the work.</summary>
    private const double DoorwayFade = 8;

    /// <summary>The viewfinder's frames in scene units from a subject's place on the floor: the lab's door, and her with her cart ahead of her.</summary>
    private static readonly Rect2 DoorFrame = new(-CovertActors.DoorReach, -138, 2 * CovertActors.DoorReach, 130),
        HerFrame = new(-CovertActors.AheadOfHer, -98, CovertActors.AheadOfHer + CovertActors.BehindHer, 110);

    /// <summary>How far the antenna stands over the bot's back, in scene units.</summary>
    private const double AntennaHeight = 12;

    private static readonly string[] Kit = { "clamp_fore", "clamp_aft", "antenna", "fin", "thruster_fore", "thruster_aft" };

    private readonly Lamps _lamps = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly Ripple _ripple = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly RecordMark _mark = new() { MouseFilter = MouseFilterEnum.Ignore, Visible = false };

    /// <summary>What is past the ripple's line: its left edge is the line, so the clip is what makes the bot come out of nothing.</summary>
    private readonly Control _past = new() { MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };

    private readonly Under _under = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly Lens _lens = new() { MouseFilter = MouseFilterEnum.Ignore };

    private readonly RigArt? _botArt = MissionArtLibrary.Rig("evidence_bot"), _herArt = MissionArtLibrary.Rig("cleaner");
    private readonly RigView? _kit, _dome, _cone, _her;

    private SceneArt? _art;
    private CovertTrip? _trip;
    private IReadOnlyList<HoverLeg> _flight = Array.Empty<HoverLeg>();
    private IReadOnlyList<WalkLeg> _walk = Array.Empty<WalkLeg>();

    private StagePose? _pose;
    private double _permille;
    private StageFit _fit;
    private long _idleMs;

    public CovertStage()
    {
        AddChild(_lamps);
        AddChild(_past);
        if (_botArt is not null)
        {
            _kit = new RigView(_botArt, Kit);
            _dome = new RigView(_botArt, "dome");
            _cone = new RigView(_botArt, "cone");

            // The kit under the ground that fills the dome, so a part put away is out of sight and never seen through it.
            _past.AddChild(_kit);
            _past.AddChild(_cone);
        }

        _past.AddChild(_under);
        if (_dome is not null)
        {
            _past.AddChild(_dome);
        }

        _past.AddChild(_lens);
        AddChild(_ripple);
        if (_herArt is not null)
        {
            _her = new RigView(_herArt);
            AddChild(_her);
        }

        AddChild(_mark);
    }

    /// <summary>Where the bot is in scene units, or null while it is aboard.</summary>
    public (double X, double Y)? Bot { get; private set; }

    /// <summary>The bot and what it films, along x, for a viewer to hold in view (<see cref="CovertActors.InView"/>); null when the bot alone is followed.</summary>
    public (int From, int To)? InView =>
        _trip is null || _pose?.Covert is null ? null : CovertActors.InView(_flight, _walk, _trip.Recording.Start, _permille);

    /// <summary>Whether the bot is drawn: false where it is too small to read and the scene's locator stands in for it.</summary>
    public bool BotShown
    {
        get => _past.Visible;
        set => _past.Visible = value && Bot is not null;
    }

    /// <summary>Takes a trip and the scene it is played on. A timeline that is not covert (a preview of the site) lights the corridor and no more.</summary>
    public void Bind(SceneArt art, MissionTimeline timeline)
    {
        _art = art;
        _trip = timeline.Covert;
        _flight = _trip is null ? Array.Empty<HoverLeg>() : CovertTrip.FlightOf(timeline.Bot, art.Places);
        _walk = _trip?.WalkOn(art.Places) ?? Array.Empty<WalkLeg>();
        _pose = null;
        _idleMs = 0;
        Bot = null;
    }

    public void Show(StagePose pose, double permille, StageFit fit)
    {
        (_pose, _permille, _fit) = (pose, permille, fit);
        Redraw();
    }

    /// <summary>The bot's drift in the air, on frame time: 0 on a card and under reduce motion.</summary>
    public void Idle(long ms)
    {
        if (Visible && ms != _idleMs)
        {
            _idleMs = ms;
            Redraw();
        }
    }

    private void Redraw()
    {
        if (_art is null || _pose is null)
        {
            return;
        }

        var covert = _trip is null ? null : _pose.Covert;
        var lit = (covert?.DisguisePermille ?? 0) / 1000d;
        _lamps.Show(_art.Lights, _fit);

        if (_trip is null || covert is null || _flight.Count == 0)
        {
            Bot = null;
            _past.Visible = false;
            _ripple.Visible = false;
            _mark.Visible = false;
            if (_her is not null)
            {
                _her.Visible = false;
            }

            return;
        }

        var reading = CovertActors.At(_flight, _walk, _trip.Gazes, _permille);
        DrawRipple();
        DrawBot(reading, lit);
        DrawCleaner(reading.Cleaner);
        DrawMark(covert);
    }

    private void DrawRipple()
    {
        var gate = _art!.Places[CovertTrip.Ripple];
        var open = _trip!.Ripples.Max(r => Math.Clamp(Math.Min(_permille - r.Start, r.End - _permille) / RippleOpens, 0, 1));
        _ripple.Show(Stage(gate.X, gate.Y), new Vector2((float)(RippleWidth * open), (float)(RippleHeight * open)) * Scaled, (float)open, (float)(_permille / 9 % 1));

        // The clip's edge is the ripple's line, and what stands inside it is laid out as if it were not there. It starts no
        // further left than the view: a clip begun outside it drew nothing at all in a card, whose window is past the ripple.
        _past.Position = new Vector2(Math.Clamp(Stage(gate.X, 0).X, 0, Size.X), 0);
        _past.Size = new Vector2(Math.Max(0, Size.X - _past.Position.X), Size.Y);
    }

    private void DrawBot(CovertReading reading, double lit)
    {
        var bot = reading.Bot;
        var (driftX, driftY) = HoverFlight.Drift(_idleMs, bot.Airborne * (1 - lit));
        var (x, y) = (bot.X + driftX, bot.Y + driftY);
        Bot = (x, y);
        _past.Visible = true;

        // Everything in the clip is drawn from its left edge.
        var inside = _fit with { OffsetX = _fit.OffsetX - (int)Math.Round(_past.Position.X) };
        var ink = ShellPalette.GlassRim.Lerp(ShellPalette.Projection, (float)lit);

        if (_botArt is not null)
        {
            var swing = bot.ThrusterTilt - bot.Tilt;
            var turned = new Dictionary<string, double> { ["thruster_fore"] = swing, ["thruster_aft"] = swing };
            var folds = _botArt.Parts.Where(p => p.Folded is not null).ToDictionary(p => p.Id, _ => lit);

            // The antenna goes in as the ceiling comes near and not with the rest, or it would stand through it.
            var gap = _art!.Lights is { } lights ? Math.Max(0, y - (DomeShape.Depth / 2d) - lights.Y) : double.MaxValue;
            folds["antenna"] = Math.Max(lit, 1 - Math.Clamp((gap - 2) / AntennaHeight, 0, 1));

            // The clamps reach up for the ceiling and draw the body after them, so their pads stay where they touched. The
            // dome is one shape from either side, so only what it carries turns round: mirrored with them it shrank to a
            // sliver halfway through the turn and left its eye behind.
            var placed = RigPose.Place(_botArt, (x, y), bot.Tilt, bot.Heading, turned, folds)
                .Select(p => p.Part.Parent is null ? p with { Mirror = 1 }
                    : p.Part.Id.StartsWith("clamp", StringComparison.Ordinal) && bot.Clamp > 0 ? p with { Y = p.Y - (gap * bot.Clamp) } : p).ToArray();

            _kit!.Show(placed, inside, new Color(ink, (float)(1 - lit)));
            _cone!.Show(placed, inside, new Color(ShellPalette.Projection, (float)(lit * lit)));
            _dome!.Show(placed, inside, ink);
            _under.Show(Domed(x, y, bot.Tilt, inside), placed.Where(p => p.Part.Id.StartsWith("thruster", StringComparison.Ordinal))
                .Select(p => (StageIn(inside, p.X, p.Y), (float)p.Angle)).ToArray(), (float)(bot.Thrust * (1 - lit)), (float)(lit * lit), StageIn(inside, x, y), Scaled);
        }

        // On the dome's edge, drawn in a little so it sits on the body and not half off it.
        var (sin, cos) = Math.SinCos(reading.Eye);
        var (eyeX, eyeY) = (DomeShape.Width / 2d * 0.8 * cos, (-DomeShape.Depth / 2d) + (DomeShape.Depth * 0.74 * sin));
        var (tiltSin, tiltCos) = Math.SinCos(bot.Tilt);
        _lens.Show(StageIn(inside, x + (eyeX * tiltCos) - (eyeY * tiltSin), y + (eyeX * tiltSin) + (eyeY * tiltCos)), Scaled);
    }

    private void DrawCleaner(WalkPose? walk)
    {
        if (_her is null || _herArt is null)
        {
            return;
        }

        if (walk is not { } at)
        {
            _her.Visible = false;
            return;
        }

        // She is drawn walking west, the only way she goes, so an angle toward where she walks turns clockwise.
        var angles = new Dictionary<string, double>
        {
            ["near_upper"] = at.Near.Upper,
            ["near_lower"] = at.Near.Lower - at.Near.Upper,
            ["far_upper"] = at.Far.Upper,
            ["far_lower"] = at.Far.Lower - at.Far.Upper,
            ["arm"] = at.Arm,
            ["wheel_fore"] = -at.Wheel,
            ["wheel_aft"] = -at.Wheel,
        };
        var seen = Math.Clamp(Math.Min(_permille - _walk[0].Start, _walk[^1].End - _permille) / DoorwayFade, 0, 1);
        _her.Show(RigPose.Place(_herArt, (at.X, at.Y - CleanerGait.HipHeight), 0, 1, angles), _fit, new Color(ShellPalette.Projection, (float)seen));
    }

    /// <summary>The viewfinder: on the lab's door until she comes out of it, on her while she walks, and back on the door once she has gone.</summary>
    private void DrawMark(CovertPose covert)
    {
        _mark.Visible = covert.Recording && _walk.Count > 0;
        if (!_mark.Visible)
        {
            return;
        }

        var (enters, leaves) = (_walk[0].Start, _walk[^1].End);
        var door = At(DoorFrame, _walk[0].From.X, _walk[0].From.Y);
        var her = CleanerGait.At(_walk, Math.Clamp(_permille, enters, leaves - 0.001))!.Value;
        var on = Smooth((_permille - enters) / CovertActors.FrameSwing) - Smooth((_permille - leaves) / CovertActors.FrameSwing);
        var held = At(HerFrame, her.X, her.Y);
        var from = door.Position.Lerp(held.Position, on);
        _mark.Position = Stage(from.X, from.Y);
        _mark.Size = door.Size.Lerp(held.Size, on) * Scaled;
        _mark.LampPermille = (int)(650 + (350 * Math.Cos(Math.Tau * _permille / 30)));
        _mark.Worded = _mark.Size.X >= RecordMark.WordedSidePx;
        _mark.QueueRedraw();

        static Rect2 At(Rect2 frame, double x, double y) => new(frame.Position + new Vector2((float)x, (float)y), frame.Size);
        static float Smooth(double u) => (float)Math.Clamp(u, 0, 1) is var t ? t * t * (3f - (2f * t)) : 0f;
    }

    private float Scaled => _fit.ScalePermille / 1000f;

    private Vector2 Stage(double x, double y) => StageIn(_fit, x, y);

    private static Vector2 StageIn(StageFit fit, double x, double y) =>
        new((float)(fit.OffsetX + (x * fit.ScalePermille / 1000d)), (float)(fit.OffsetY + (y * fit.ScalePermille / 1000d)));

    /// <summary>The dome's outline on the stage, leaned.</summary>
    private static Vector2[] Domed(double x, double y, double tilt, StageFit fit) =>
        DomeShape.Points().Select(p => StageIn(fit, x, y) + (new Vector2(p.X, p.Y) * fit.ScalePermille / 1000f).Rotated((float)tilt)).ToArray();

    /// <summary>
    /// A ceiling light's light: a soft fill in its dome and a fall of it down the wall. One drawing for every light and for
    /// the bot, because a disguise lit by code of its own would be a different light.
    /// </summary>
    private static void Lamp(CanvasItem on, Vector2[] dome, Vector2 back, float scale, float strength)
    {
        if (strength <= 0f)
        {
            return;
        }

        on.DrawColoredPolygon(dome, new Color(ShellPalette.Projection, 0.30f * strength));

        var (top, foot) = (back.Y + (15f * scale), back.Y + (82f * scale));
        var bright = new Color(ShellPalette.Projection, 0.09f * strength);
        var dark = new Color(ShellPalette.Projection, 0f);
        on.DrawPolygon(
            new[] { new Vector2(back.X - (17f * scale), top), new Vector2(back.X + (17f * scale), top), new Vector2(back.X + (44f * scale), foot), new Vector2(back.X - (44f * scale), foot) },
            new[] { bright, bright, dark, dark });
    }

    /// <summary>The scene's own lights, lit.</summary>
    private sealed partial class Lamps : Control
    {
        private SceneLights? _lights;
        private StageFit _fit;

        public void Show(SceneLights? lights, StageFit fit)
        {
            if (lights != _lights || fit != _fit)
            {
                (_lights, _fit) = (lights, fit);
                QueueRedraw();
            }
        }

        public override void _Draw()
        {
            foreach (var x in _lights?.At ?? Array.Empty<int>())
            {
                Lamp(this, Domed(x, _lights!.Y + (_lights.Depth / 2d), 0, _fit), StageIn(_fit, x, _lights.Y), _fit.ScalePermille / 1000f, 1f);
            }
        }
    }

    /// <summary>
    /// The thrusters' flames, the ground that fills the bot's dome, and the light it gives once it is one. The ground is what
    /// makes it a body: without it the wall's lines ran through the bot and it read as part of the drawing.
    /// </summary>
    private sealed partial class Under : Control
    {
        private Vector2[] _dome = Array.Empty<Vector2>();
        private IReadOnlyList<(Vector2 At, float Angle)> _thrusters = Array.Empty<(Vector2, float)>();
        private Vector2 _middle;
        private float _thrust, _lit, _scale;

        public void Show(Vector2[] dome, IReadOnlyList<(Vector2 At, float Angle)> thrusters, float thrust, float lit, Vector2 middle, float scale)
        {
            (_dome, _thrusters, _thrust, _lit, _middle, _scale) = (dome, thrusters, thrust, lit, middle, scale);
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (_dome.Length == 0 || _scale <= 0f)
            {
                return;
            }

            if (_thrust > 0f)
            {
                foreach (var (at, angle) in _thrusters)
                {
                    var (mouth, half) = (9.5f * _scale, 2.6f * _scale);
                    var reach = mouth + (11f * _thrust * _scale);
                    Vector2 P(float x, float y) => at + new Vector2(x, y).Rotated(angle);
                    DrawColoredPolygon(new[] { P(-half * 1.7f, mouth), P(half * 1.7f, mouth), P(0, reach + (2f * _scale)) }, ShellPalette.ProjectionHalo);
                    DrawColoredPolygon(new[] { P(-half, mouth), P(half, mouth), P(0, reach) }, new Color(ShellPalette.GlassRim, 0.8f));
                }
            }

            DrawColoredPolygon(_dome, ShellPalette.BgPanel);
            Lamp(this, _dome, _middle - new Vector2(0, DomeShape.Depth / 2f * _scale), _scale, _lit);
        }
    }

    /// <summary>The bot's eye: a bright point that turns, and the one difference between it and a light.</summary>
    private sealed partial class Lens : Control
    {
        private Vector2 _at;
        private float _scale;

        public void Show(Vector2 at, float scale)
        {
            (_at, _scale) = (at, scale);
            QueueRedraw();
        }

        public override void _Draw()
        {
            DrawCircle(_at, Mathf.Max(3f, 4.6f * _scale), ShellPalette.ProjectionHalo, antialiased: true);
            DrawCircle(_at, Mathf.Max(1.4f, 2.1f * _scale), ShellPalette.GlassRim, antialiased: true);
        }
    }

    /// <summary>The way in from the next stratum: an upright ring, seen nearly edge on, with rings running in it while it stands open.</summary>
    private sealed partial class Ripple : Control
    {
        private const int Segments = 48;

        private Vector2 _at, _radii;
        private float _open, _run;

        public void Show(Vector2 at, Vector2 radii, float open, float run)
        {
            Visible = open > 0f;
            (_at, _radii, _open, _run) = (at, radii, open, run);
            QueueRedraw();
        }

        public override void _Draw()
        {
            Ring(1f, 1f, 2f);
            Ring(0.35f + (0.65f * _run), 0.5f * (1f - _run), 1f);
            Ring(1f + (0.45f * _run), 0.45f * (1f - _run), 1f);
        }

        private void Ring(float size, float strength, float width)
        {
            var points = new Vector2[Segments + 1];
            for (var i = 0; i <= Segments; i++)
            {
                var (sin, cos) = Mathf.SinCos(Mathf.Tau * i / Segments);
                points[i] = _at + new Vector2(cos * _radii.X * size, sin * _radii.Y * size);
            }

            var alpha = strength * _open;
            DrawPolyline(points, new Color(ShellPalette.ProjectionHalo, ShellPalette.ProjectionHalo.A * alpha), width * LaserArt.HaloWidths, antialiased: true);
            DrawPolyline(points, new Color(ShellPalette.Projection, alpha), width, antialiased: true);
        }
    }
}
