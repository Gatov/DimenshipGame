using System.Collections.Generic;
using System.Globalization;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One trip drawn as projected line art on glass: a header with the site, the phase and the trip
/// time left, over the site's scene with the craft, the bot and the patrol standing where
/// <see cref="StagePose"/> puts them (publisher demo, Plan 5).
/// <para>
/// It draws and decides nothing. Where an actor stands is the pose's, which is the timeline's,
/// which for the archive is the walk the debrief judges; when a moment is drawn is the caller's,
/// from <see cref="TripClock"/> and so from the kernel's ticks. A panel with a clock of its own
/// would drift from the mission the first time the presenter paused, and a panel that placed an
/// actor itself would be a second answer to where the bot was when the alarm went off.
/// </para>
/// <para>
/// The scene and the glyphs are white strokes drawn through one <see cref="ProjectionGlow"/>
/// material, so their colour and glow are the palette's and nothing here names a colour but the
/// alarm ring's <see cref="ShellPalette.StateFault"/>. Text is never drawn through that material,
/// so the header stays sharp.
/// </para>
/// <para>
/// A scene that will not load (no sidecar, a bad one, missing artwork, artwork that will not
/// rasterise, or a place the timeline visits that the sidecar does not place) replaces the stage
/// with one line naming the first problem and a meter of the trip. The panel still shows: a broken file costs the art and not
/// the trip (D11).
/// </para>
/// </summary>
public sealed partial class MissionAnimation : PanelContainer
{
    /// <summary>
    /// The glyphs' authored size: each is drawn on a 64-unit square viewBox about its centre, in
    /// the scene's own units, so it scales with the drawing it walks and a craft never outgrows the
    /// pad it lands on.
    /// </summary>
    private const int GlyphCanvas = 64;

    /// <summary>The alarm ring's diameter as a share of a glyph's size, in permille: clear of the bot's legs.</summary>
    private const int RingPermille = 1500;

    private const int MeterHeight = 6;

    /// <summary>Missing places already warned about, by site and place, so each is warned once per process.</summary>
    private static readonly HashSet<(StratumId Site, string Place)> WarnedPlaces = new();

    /// <summary>Sites whose scene artwork would not rasterise, so each is warned once per process.</summary>
    private static readonly HashSet<StratumId> UnrasterisedScenes = new();

    private readonly Label _title;
    private readonly Label _phase;
    private readonly Label _left;

    private readonly Control _stage;
    private readonly TextureRect _scene;
    private readonly Actor _craft;
    private readonly Actor _bot;
    private readonly Actor _patrol;
    private readonly AlarmRing _ring;

    private readonly VBoxContainer _fallback;
    private readonly Label _problem;
    private readonly ProgressBar _meter;

    private StratumDefinition? _site;
    private MissionTimeline? _timeline;
    private SceneArt? _art;
    private string? _svg;

    private StageFit _fit;
    private int _glyphSize;
    private StagePose? _pose;

    private string? _shownWord;
    private long _shownLeft = -1;

    public MissionAnimation()
    {
        // Child zero, so the frost draws beneath everything added after it, as BriefingPanel does.
        if (ShellBackdrop.CreateFrostMaterial() is { } frost)
        {
            AddChild(new FrostPane(this) { Name = "FrostPane", Material = frost });
        }

        AddThemeStyleboxOverride("panel", ShellTheme.Briefing());

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(column);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", ShellPalette.SpaceLg);
        column.AddChild(header);

        _title = ShellTheme.Text("", ShellTheme.Caption);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _title.VerticalAlignment = VerticalAlignment.Center;
        header.AddChild(_title);

        _phase = ShellTheme.Text("", ShellTheme.Value);
        _phase.VerticalAlignment = VerticalAlignment.Center;
        header.AddChild(_phase);

        _left = ShellTheme.Text("", ShellTheme.Value);
        _left.VerticalAlignment = VerticalAlignment.Center;
        header.AddChild(_left);

        _stage = new Control
        {
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        _stage.Resized += Layout;
        column.AddChild(_stage);

        // One material for the scene and every glyph: the halo is measured in each texture's own
        // pixels, so sharing it costs nothing, and the actors glow exactly as the drawing does.
        var glow = ProjectionGlow.Create();

        _scene = Projected(glow);
        _scene.Visible = true;
        _stage.AddChild(_scene);

        _craft = new Actor("craft", Projected(glow));
        _bot = new Actor("bot", Projected(glow));
        _patrol = new Actor("patrol", Projected(glow));

        foreach (var actor in new[] { _patrol, _craft, _bot })
        {
            _stage.AddChild(actor.Rect);
        }

        // Last, so the ring draws over the scene's strokes rather than under them.
        _ring = new AlarmRing { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        _stage.AddChild(_ring);

        _fallback = new VBoxContainer { Visible = false, SizeFlagsVertical = SizeFlags.ExpandFill };
        _fallback.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        column.AddChild(_fallback);

        _problem = ShellTheme.Text("", ShellTheme.Note);
        _problem.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _fallback.AddChild(_problem);

        _meter = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1000,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, MeterHeight),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _meter.AddThemeStyleboxOverride("fill", ShellTheme.MeterFill(ShellPalette.Projection, MeterHeight));
        _meter.AddThemeStyleboxOverride("background", ShellTheme.MeterTrough(MeterHeight));
        _fallback.AddChild(_meter);
    }

    /// <summary>
    /// Lays the panel out for one trip to <paramref name="site"/>, acted out by
    /// <paramref name="timeline"/>. Called once per trip and never per frame, because only here
    /// does the scene change, and checking a scene's places against a timeline every frame would
    /// be the same answer sixty times a second.
    /// </summary>
    public void Bind(StratumDefinition site, MissionTimeline timeline)
    {
        _site = site;
        _timeline = timeline;
        _shownWord = null;
        _shownLeft = -1;

        // Nothing stands on the new scene until the first moment is presented, so the last trip's
        // actors are not left where its pose put them.
        _pose = null;
        _craft.Rect.Visible = _bot.Rect.Visible = _patrol.Rect.Visible = _ring.Visible = false;

        _title.Text = $"MISSION · {site.Label.ToUpperInvariant()}";

        var entry = MissionArtLibrary.Scene(site.Id);
        var problem = entry.Warnings.Count > 0 ? entry.Warnings[0] : null;

        if (entry.Art is { } art && MissingPlace(site.Id, art, timeline) is { } missing)
        {
            problem = missing;
        }

        _meter.Value = 0;

        if (problem is not null)
        {
            FallBack(problem);
            return;
        }

        _art = entry.Art;
        _svg = entry.Svg;
        _stage.Visible = true;
        _fallback.Visible = false;
        _problem.Text = "";

        Layout();
    }

    /// <summary>
    /// Replaces the stage with one line naming <paramref name="problem"/> and the meter. Dropping
    /// the art is what keeps it replaced: <see cref="Layout"/>, <see cref="Place"/> and
    /// <see cref="FitWidth"/> all read a null scene as nothing to draw, so the next resize neither
    /// retries the art nor asks for the scene's height again. Hiding the stage changes the panel's
    /// minimum, which is what tells the overlay to place it again at the short height.
    /// </summary>
    private void FallBack(string problem)
    {
        _art = null;
        _svg = null;
        _craft.Rect.Visible = _bot.Rect.Visible = _patrol.Rect.Visible = _ring.Visible = false;

        _stage.Visible = false;
        _fallback.Visible = true;
        _problem.Text = $"SCENE UNAVAILABLE — {problem}";
    }

    /// <summary>
    /// Asks for the stage height that keeps the bound scene's canvas aspect across a panel
    /// <paramref name="width"/> wide, inside the glass's own margins, so the caller sizes the panel
    /// to its minimum and the scene fills it without letterbox bars. In fallback the stage is
    /// hidden and asks for nothing, so the panel shrinks to the header, the problem line and the
    /// meter: kept at the scene's height, it was a slab of empty glass with one line at its top.
    /// </summary>
    public void FitWidth(float width)
    {
        var inner = width - GetThemeStylebox("panel").GetMinimumSize().X;
        var height = _art is { } art && inner > 0f ? inner * art.Canvas.Height / art.Canvas.Width : 0f;
        _stage.CustomMinimumSize = new Vector2(0, Mathf.Floor(height));
    }

    /// <summary>
    /// Draws <paramref name="moment"/>. Called per frame while the panel is shown, and cheap enough
    /// for it: the textures are rasterised on <see cref="Bind"/> and resize only, and a frame
    /// moves glyphs and rewrites a label only when its text changed.
    /// <para>
    /// The time left is derived from the moment rather than handed in as a tick: the trip's
    /// length less <see cref="TripMoment.TripPermille"/> of it. A permille is finer than a tick on
    /// every trip under a thousand ticks long, and where it is not the floor makes the reading
    /// round up, so <c>00:00</c> shows on the landing and not a tick before it. Taking the tick
    /// as well would be a second clock the caller could hand in out of step with the first.
    /// </para>
    /// <para>
    /// A cancelled or lost trip has no moment (<see cref="TripClock.Of"/> answers null for both),
    /// so handing one in is the caller's bug, and <see cref="StagePose.At"/> says so by throwing.
    /// </para>
    /// </summary>
    public void Present(TripMoment moment)
    {
        if (_site is null || _timeline is null)
        {
            return;
        }

        _pose = StagePose.At(moment, _timeline);

        var word = _pose.Alarm ? "ALARM" : PhaseWord(moment.Phase);
        if (word != _shownWord)
        {
            _shownWord = word;
            _phase.Text = word;
        }

        var length = TripClock.TripLength(_site);
        var left = length - (moment.TripPermille * length / 1000);
        if (left != _shownLeft)
        {
            _shownLeft = left;
            _left.Text = Clock(left);
        }

        _meter.Value = moment.TripPermille;

        Place();
    }

    /// <summary>The scene and the glyph textures at the stage's current size.</summary>
    private void Layout()
    {
        if (_art is null || _svg is null || _site is null)
        {
            return;
        }

        _fit = StageGeometry.Fit(_art.Canvas, ((int)_stage.Size.X, (int)_stage.Size.Y));

        var scene = SvgRaster.Rasterise($"scene:{_site.Id}", _svg, _fit.ScalePermille);

        // A stage of no size rasterises nothing and is not a fault; a stage with a size and no
        // texture is artwork that will not rasterise, which left alone drew the glyphs walking on
        // empty glass with no meter, the one failure the fallback did not cover.
        if (scene is null && _fit.ScalePermille > 0)
        {
            var problem = $"{_site.Id}.json: artwork '{_art.Artwork}' would not rasterise";

            if (UnrasterisedScenes.Add(_site.Id))
            {
                GD.PushWarning($"Mission art: {problem}");
            }

            FallBack(problem);
            return;
        }

        _scene.Position = new Vector2(_fit.OffsetX, _fit.OffsetY);
        _scene.Size = new Vector2(
            StageGeometry.Scale(_art.Canvas.Width, _fit.ScalePermille),
            StageGeometry.Scale(_art.Canvas.Height, _fit.ScalePermille));
        _scene.Texture = scene;

        _glyphSize = StageGeometry.Scale(GlyphCanvas, _fit.ScalePermille);

        foreach (var actor in new[] { _craft, _bot, _patrol })
        {
            actor.Rect.Size = new Vector2(_glyphSize, _glyphSize);
            actor.Rect.Texture = MissionArtLibrary.Glyph(actor.Name) is { } svg
                ? SvgRaster.Rasterise($"glyph:{actor.Name}", svg, _fit.ScalePermille)
                : null;
        }

        var ring = StageGeometry.Scale(_glyphSize, RingPermille);
        _ring.Size = new Vector2(ring, ring);

        Place();
    }

    /// <summary>The glyphs and the ring at the last presented pose.</summary>
    private void Place()
    {
        if (_art is null || _pose is null)
        {
            return;
        }

        Put(_craft, _pose.Craft);
        Put(_bot, _pose.Bot);
        Put(_patrol, _pose.Patrol);

        _ring.Visible = _pose.Alarm && _bot.Rect.Visible;

        if (_ring.Visible)
        {
            _ring.Position = _bot.Rect.Position + ((_bot.Rect.Size - _ring.Size) / 2);
        }
    }

    /// <summary>
    /// Stands <paramref name="actor"/> on <paramref name="leg"/>, centred on its point, or hides
    /// it: an actor with no leg is not on the ground (a bot aboard, a site with no patrol), and one
    /// with no texture has no glyph to draw.
    /// </summary>
    private void Put(Actor actor, Leg? leg)
    {
        actor.Rect.Visible = leg is not null && actor.Rect.Texture is not null;

        if (leg is null || _art is null)
        {
            return;
        }

        // Bind has checked that the sidecar places every place the timeline names.
        var point = ScenePoint.Lerp(_art.Places[leg.From], _art.Places[leg.To], leg.Permille);
        var (x, y) = StageGeometry.ToStage(_fit, point);
        actor.Rect.Position = new Vector2(x - (_glyphSize / 2), y - (_glyphSize / 2));
    }

    /// <summary>
    /// The first place <paramref name="timeline"/> sends an actor that <paramref name="art"/> does
    /// not place, worded as a problem, or null. Checked once here rather than per frame, because a
    /// lookup that failed mid-trip would throw on every frame from the one where the bot set off
    /// for it; and refused as a whole scene rather than by skipping the actor, because a bot that
    /// vanished on its way to the shelf would read as the program's doing.
    /// </summary>
    private static string? MissingPlace(StratumId site, SceneArt art, MissionTimeline timeline)
    {
        // The craft's two places are not listed: the sidecar was refused already if it lacked
        // either (SceneArtSerializer), and a bot with no events stands on the landing.
        var places = new List<string>();

        foreach (var e in timeline.Bot)
        {
            places.Add(e.From);
            places.Add(e.To);
        }

        foreach (var e in timeline.Patrol)
        {
            places.Add(e.From);
            places.Add(e.To);
        }

        foreach (var place in places)
        {
            if (art.Places.ContainsKey(place))
            {
                continue;
            }

            var problem = $"{site}.json: the trip visits '{place}', which the scene does not place";

            if (WarnedPlaces.Add((site, place)))
            {
                GD.PushWarning($"Mission art: {problem}");
            }

            return problem;
        }

        return null;
    }

    private static string PhaseWord(MissionPhase phase) => phase switch
    {
        MissionPhase.Preparing => "PREPARING",
        MissionPhase.Outbound => "OUTBOUND",
        MissionPhase.Working => "ON SITE",
        MissionPhase.Inbound => "INBOUND",
        MissionPhase.Unloading => "UNLOADING",
        _ => phase.ToString().ToUpperInvariant(),
    };

    /// <summary>Simulated time as <c>mm:ss</c>. A trip is minutes long, so it never needs the hour.</summary>
    private static string Clock(long ticks) => string.Create(
        CultureInfo.InvariantCulture,
        $"{ticks / Units.TicksPerMinute:00}:{ticks % Units.TicksPerMinute:00}");

    private static TextureRect Projected(ShaderMaterial? glow)
    {
        var rect = new TextureRect
        {
            MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Visible = false,
        };

        // A missing shader leaves the art in the projection colour with no halo, as LoadoutStage
        // falls back: it still reads, only without its glow.
        if (glow is not null)
        {
            rect.Material = glow;
        }
        else
        {
            rect.SelfModulate = ShellPalette.Projection;
        }

        return rect;
    }

    /// <summary>A glyph's name, which is both its file and its cache key, and the rect it is drawn in.</summary>
    private sealed record Actor(string Name, TextureRect Rect);

    /// <summary>
    /// The ring around a bot that set the alarm off, in the fault colour. Drawn rather than
    /// authored, because it is a state of the trip and not of the site, and an SVG would arrive
    /// white and glowing like the rest of the art and read as part of the drawing.
    /// </summary>
    private sealed partial class AlarmRing : Control
    {
        private const float LineWidth = 2f;
        private const int Segments = 48;

        public override void _Draw()
        {
            var radius = (Mathf.Min(Size.X, Size.Y) / 2f) - LineWidth;

            if (radius > 0f)
            {
                DrawArc(Size / 2f, radius, 0f, Mathf.Tau, Segments, ShellPalette.StateFault, LineWidth, antialiased: true);
            }
        }
    }
}
