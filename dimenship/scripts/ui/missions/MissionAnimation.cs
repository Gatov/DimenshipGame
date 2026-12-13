using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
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
/// The scene is a <see cref="LaserArt"/> with its own projection material, and the glyphs share one
/// <see cref="ProjectionGlow"/> material between them, so the colour and glow of both are the
/// palette's and nothing here names a colour but the alarm ring's
/// <see cref="ShellPalette.StateFault"/>. Text is never drawn through those materials, so the
/// header stays sharp.
/// </para>
/// <para>
/// <b>The scene traces itself on as the trip opens</b> (publisher demo plan 6), as a
/// <see cref="LaserArt"/> over <see cref="SceneTraceMs"/> of wall time, and the actors stand
/// hidden until it is whole. That is how the panel appears, not where anyone stands: the trace
/// never touches the pose, the meter, the header or the phase word, which keep following ticks
/// throughout. It runs on the frame's own delta and not on ticks, so a paused trip still shows
/// its scene drawn in, where a trace waiting on a tick would never finish.
/// </para>
/// <para>
/// A scene that will not load (no sidecar, a bad one, missing artwork, artwork that will not
/// rasterise, or a place the timeline visits that the sidecar does not place) replaces the stage
/// with one line naming the first problem and a meter of the trip. The panel still shows: a broken file costs the art and not
/// the trip (D11). Whether the artwork rasterises is <see cref="LaserArt"/>'s to find, at its
/// first layout, and is read here from <see cref="LaserArt.Problem"/> and never checked a second time.
/// </para>
/// </summary>
public sealed partial class MissionAnimation : PanelContainer
{
    /// <summary>
    /// The bots' and the patrol's authored size: each is drawn on a 64-unit square viewBox about
    /// its centre, in the scene's own units, so it scales with the drawing it walks.
    /// </summary>
    private const int GlyphCanvas = 64;

    /// <summary>
    /// The craft's authored size, a 128-unit square, twice a bot's because it carries them: drawn
    /// at a bot's size it read as smaller than the miner beside it, whose strokes are heavier. It
    /// still fits inside the archive's pad brackets and the rift's station ring.
    /// </summary>
    private const int CraftCanvas = 128;

    /// <summary>The alarm ring's diameter as a share of a glyph's size, in permille: clear of the bot's legs.</summary>
    private const int RingPermille = 1500;

    private const int MeterHeight = 6;

    /// <summary>
    /// How far ahead of its centre the miner's collector mouth is, in scene units: the mouth's
    /// ellipse in <c>miner.svg</c>, which is where the laser leaves and the spall goes in.
    /// </summary>
    private const int NoseReach = 23;

    /// <summary>
    /// How far a stand-off is from its rock's outline, in scene units: the rift's sidecar places
    /// each <c>stand_k</c> this far off, so the laser stops here and the spall streams from here.
    /// </summary>
    private const int StandOff = 50;

    /// <summary>How many spall dots stream into the collector while it gathers.</summary>
    private const int SpallDots = 12;

    /// <summary>
    /// How long the scene takes to trace on, in wall-clock milliseconds: quick enough that the trip
    /// does not wait on its own opening, slow enough to be seen drawn.
    /// </summary>
    public const int SceneTraceMs = 600;

    /// <summary>Missing places already warned about, by site and place, so each is warned once per process.</summary>
    private static readonly HashSet<(StratumId Site, string Place)> WarnedPlaces = new();

    private readonly Label _title;
    private readonly Label _phase;
    private readonly Label _left;

    private readonly Control _stage;
    private readonly LaserArt _scene;
    private readonly Actor _craft;
    private readonly Actor _patrol;

    /// <summary>The bot, renamed on each <see cref="Bind"/> to the glyph its timeline names.</summary>
    private Actor _bot;

    /// <summary>The three actors in drawing order, patrol under craft under bot.</summary>
    private Actor[] _actors;

    /// <summary>The plume, the laser and the spall, under the actors.</summary>
    private readonly Marks _marks;

    private readonly AlarmRing _ring;

    private readonly VBoxContainer _fallback;
    private readonly Label _problem;
    private readonly ProgressBar _meter;

    private StratumDefinition? _site;
    private MissionTimeline? _timeline;
    private SceneArt? _art;

    /// <summary>The scene's artwork as loaded, which is how a missing file is told from one that will not draw.</summary>
    private DemoArtEntry? _sceneEntry;

    /// <summary>Wall-clock milliseconds the scene has been tracing since <see cref="Bind"/>.</summary>
    private double _traceMs;

    /// <summary>Whether the scene is whole, which is when the actors may stand on it.</summary>
    private bool _sceneWhole;

    private StageFit _fit;
    private StagePose? _pose;

    /// <summary>The moment last drawn, so a paused trip is not drawn again sixty times a second.</summary>
    private TripMoment? _presented;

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

        // One material for every glyph (the scene's LaserArt makes its own): the halo is measured in
        // each texture's own pixels, so sharing it costs nothing, and the actors glow as the drawing does.
        var glow = ProjectionGlow.Create();

        // Fills the stage and is sized by Layout to exactly the rect the actors' fit is worked out
        // against, so a point of the sidecar is the same point of the drawing.
        _scene = new LaserArt { MouseFilter = MouseFilterEnum.Ignore };
        _scene.ProblemFound += CheckScene;
        _stage.AddChild(_scene);

        // Over the scene and under every actor, so a plume trails behind the glyph it leaves.
        _marks = new Marks { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        _stage.AddChild(_marks);

        _craft = new Actor("craft", Projected(glow), CraftCanvas);
        _bot = new Actor("bot", Projected(glow), GlyphCanvas);
        _patrol = new Actor("patrol", Projected(glow), GlyphCanvas);
        _actors = new[] { _patrol, _craft, _bot };

        foreach (var actor in _actors)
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

        // The glyph is the timeline's (a walker at the archive, the funnel drone at the rift), and
        // Layout below rasterises it under its own name, which is its cache key.
        _bot = _bot with { Name = timeline.BotGlyph };
        _actors = new[] { _patrol, _craft, _bot };
        _shownLeft = -1;

        // Nothing stands on the new scene until the first moment is presented, so the last trip's
        // actors are not left where its pose put them.
        _pose = null;
        _presented = null;
        _traceMs = 0;
        _sceneWhole = false;
        HideActors();

        _title.Text = $"MISSION · {Labels.Site(site.Id)}";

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
        _sceneEntry = DemoArtLibrary.Load(MissionArtLibrary.ScenePath(entry.Art!.Artwork));
        _stage.Visible = true;
        _fallback.Visible = false;
        _problem.Text = "";

        // Restarted here and not in Present: a trace that restarted per frame would never finish.
        // Bound before the layout, because the layout is what gives it a size to find out whether
        // its artwork rasterises at.
        _scene.Bind(_sceneEntry);
        SetProcess(true);

        Layout();
        CheckScene();
    }

    /// <summary>
    /// Traces the scene on by the frame's own time while the panel is shown, and lets the actors
    /// stand on it once it is whole. Time while hidden is not counted, so a trip bound a moment
    /// before its panel is shown still has its whole trace to watch.
    /// </summary>
    public override void _Process(double delta)
    {
        if (_art is null || _sceneWhole || !IsVisibleInTree())
        {
            return;
        }

        _traceMs += delta * 1000d;
        _sceneWhole = _traceMs >= SceneTraceMs;
        _scene.Trace(_sceneWhole ? 1000 : (int)(_traceMs * 1000d / SceneTraceMs));

        if (_sceneWhole)
        {
            // A paused trip presents no new moment, so nothing else would stand the actors up.
            // Nothing is left to trace until the next Bind, which switches processing back on.
            Place();
            SetProcess(false);
        }
    }

    /// <summary>
    /// Falls back if the scene's art cannot be drawn: a file that is not there, or one that would
    /// not rasterise, which <see cref="LaserArt"/> finds at its layout and so after
    /// <see cref="Bind"/>, and says through <see cref="LaserArt.ProblemFound"/>. Worded as the
    /// scene's other problems are, by site file and artwork name.
    /// </summary>
    private void CheckScene()
    {
        if (_art is null || _site is null || _sceneEntry is null || _scene.Problem is null)
        {
            return;
        }

        var what = _sceneEntry.Svg is null ? "is missing" : "would not rasterise";
        FallBack($"{_site.Id}.json: artwork '{_art.Artwork}' {what}");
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
        _sceneEntry = null;
        HideActors();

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

    private void HideActors()
    {
        foreach (var actor in _actors)
        {
            actor.Rect.Visible = false;
        }

        _ring.Visible = false;
        _marks.Visible = false;
    }

    /// <summary>
    /// Draws <paramref name="mission"/> at <paramref name="tick"/> and <paramref name="permille"/>
    /// of the next (<see cref="TripClock.Of"/>, over the site <see cref="Bind"/> was given). Called
    /// per frame while the panel is shown, and cheap enough for it: the glyph textures are rasterised on
    /// <see cref="Bind"/> and resize only, a moment already drawn is not drawn again, and a frame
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
    /// and draws nothing; <see cref="TripOnScreen.Pick"/> never answers one.
    /// </para>
    /// </summary>
    public void Present(MissionState mission, long tick, int permille)
    {
        if (_site is null || _timeline is null
            || TripClock.Of(mission, _site, tick, permille) is not { } moment
            || moment == _presented)
        {
            return;
        }

        _presented = moment;
        _pose = StagePose.At(moment, _timeline);

        var word = _pose.Alarm
            ? "ALARM"
            : TripHeader.Word(PhaseWord(moment.Phase), MissionSorties.Of(mission.Work, moment.Phase, moment.PhasePermille));
        if (word != _shownWord)
        {
            _shownWord = word;
            _phase.Text = word;
        }

        var length = TripClock.TripLength(_site, mission.Work);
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
        if (_art is null || _site is null)
        {
            return;
        }

        _fit = StageGeometry.Fit(_art.Canvas, ((int)_stage.Size.X, (int)_stage.Size.Y));

        // The scene fits its SVG's viewBox into its own rect with the same StageGeometry.Fit, so
        // giving it the whole stage makes the fit the actors are placed through (the sidecar's
        // canvas) the one the drawing has, provided the two canvases are equal: a scene whose
        // sidecar canvas differs from its viewBox draws one place and stands the bot on another,
        // which EveryShippedScene_HasASidecarCanvasEqualToItsSvgViewBox holds. Artwork that will not
        // rasterise is found by the layout this resize causes, which falls back and drops _art, so
        // there is nothing left here to place.
        _scene.Position = Vector2.Zero;
        _scene.Size = _stage.Size;
        _marks.Position = Vector2.Zero;
        _marks.Size = _stage.Size;

        if (_art is null)
        {
            return;
        }

        foreach (var actor in _actors)
        {
            var size = StageGeometry.Scale(actor.Canvas, _fit.ScalePermille);
            actor.Rect.Size = new Vector2(size, size);
            actor.Rect.Texture = MissionArtLibrary.Glyph(actor.Name) is { } svg
                ? SvgRaster.Rasterise($"glyph:{actor.Name}", svg, _fit.ScalePermille)
                : null;
        }

        // The ring circles the bot, so it is a bot's size and not the craft's.
        var ring = StageGeometry.Scale(StageGeometry.Scale(GlyphCanvas, _fit.ScalePermille), RingPermille);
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

        // The actors wait for the scene to be drawn: a craft standing on a half-traced pad would
        // show the panel ahead of its own picture.
        if (!_sceneWhole)
        {
            HideActors();
            return;
        }

        Put(_craft, _pose.Craft);
        Put(_bot, _pose.Bot);
        Put(_patrol, _pose.Patrol);

        Turn(_pose);
        Mark(_pose);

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
        actor.Rect.Position = new Vector2(x, y) - (actor.Rect.Size / 2);
    }

    /// <summary>
    /// The bot's centre in scene units at <paramref name="pose"/>, where <see cref="Put"/> stands it.
    /// </summary>
    private (int X, int Y) BotCentre(StagePose pose) =>
        ScenePoint.Lerp(_art!.Places[pose.Bot!.From], _art.Places[pose.Bot.To], pose.Bot.Permille);

    /// <summary>
    /// The angle the bot's glyph is drawn at, or null to draw it upright: a walker, and a bot
    /// between events, faces nothing. A turn blends from facing <see cref="Facing.TurningFrom"/> to
    /// facing <see cref="Facing.Toward"/>, the shorter way (<see cref="StageMarks.Turn"/>), each
    /// looked at from the place its leg names (<see cref="Leg.Viewpoint"/>) and never from where
    /// the bot is drawn, which is rounded and made the flip's half turn swing both ways by turns.
    /// </summary>
    private double? Heading(StagePose pose)
    {
        if (pose.Bot is not { } leg || pose.BotFacing is not { } facing || _art is null)
        {
            return null;
        }

        var toward = Look(leg, facing.Toward);

        return facing.TurningFrom is { } from
            ? StageMarks.Turn(Look(leg, from), toward, facing.TurnPermille)
            : toward;
    }

    /// <summary>The heading toward <paramref name="place"/>, from where <paramref name="leg"/> says the bot looks.</summary>
    private double Look(Leg leg, string place) =>
        StageMarks.Heading(_art!.Places[leg.Viewpoint(place)], _art.Places[place]);

    /// <summary>Turns the bot's glyph about its centre to face where the pose says it faces.</summary>
    private void Turn(StagePose pose)
    {
        _bot.Rect.PivotOffset = _bot.Rect.Size / 2;
        _bot.Rect.Rotation = (float)(Heading(pose) ?? 0d);
    }

    /// <summary>
    /// Hands the marks layer what the bot is doing at <paramref name="pose"/>, in stage pixels: a
    /// plume while it burns, the laser while it cuts and the spall while it gathers. Every mark is
    /// worked out from the pose and the scene's places, so it is the moment's and never a frame's.
    /// </summary>
    private void Mark(StagePose pose)
    {
        _marks.Visible = _bot.Rect.Visible && pose.Bot is not null && Heading(pose) is not null;

        if (!_marks.Visible || _art is null || pose.BotFacing is not { } facing)
        {
            return;
        }

        var heading = Heading(pose)!.Value;
        var at = BotCentre(pose);
        var scale = _fit.ScalePermille / 1000f;
        var direction = new Vector2(Mathf.Cos((float)heading), Mathf.Sin((float)heading));
        var centre = Stage(at.X, at.Y);
        var nose = centre + (direction * NoseReach * scale);

        _marks.PixelScale = scale;
        _marks.Centre = centre;
        _marks.Heading = (float)heading;
        _marks.Burning = facing.Burning;
        _marks.Beam = null;
        _marks.Spall.Clear();

        var rock = _art.Places[facing.Toward];
        var reach = Distance(at, rock) - StandOff;

        if (pose.Doing == TimelineEventKind.Cut && _presented is { } moment && StageMarks.BeamOn(moment.PhasePermille))
        {
            var (x, y) = StageMarks.Toward(at, rock, StandOff);
            _marks.Beam = (nose, Stage(x, y));
        }
        else if (pose.Doing == TimelineEventKind.Collect && reach > 0f)
        {
            var sources = StageMarks.SpallSources(rock, at, reach);
            var mouth = (X: at.X + (direction.X * NoseReach), Y: at.Y + (direction.Y * NoseReach));

            for (var i = 0; i < SpallDots; i++)
            {
                var (x, y) = StageMarks.SpallDot(sources[i % sources.Count], mouth, i, pose.Bot!.Permille);
                _marks.Spall.Add(Stage(x, y));
            }
        }

        _marks.QueueRedraw();
    }

    /// <summary>A point in scene units, in stage pixels: the fit's scale and offset, unrounded.</summary>
    private Vector2 Stage(float x, float y) =>
        new(_fit.OffsetX + (x * _fit.ScalePermille / 1000f), _fit.OffsetY + (y * _fit.ScalePermille / 1000f));

    private static float Distance((int X, int Y) a, (int X, int Y) b) =>
        new Vector2(b.X - a.X, b.Y - a.Y).Length();

    /// <summary>
    /// The first place <paramref name="timeline"/> sends an actor that <paramref name="art"/> does
    /// not place, worded as a problem, or null. Checked once here rather than per frame, because a
    /// lookup that failed mid-trip would throw on every frame from the one where the bot set off
    /// for it; and refused as a whole scene rather than by skipping the actor, because a bot that
    /// vanished on its way to the shelf would read as the program's doing.
    /// </summary>
    private static string? MissingPlace(StratumId site, SceneArt art, MissionTimeline timeline)
    {
        if (timeline.Places.FirstOrDefault(place => !art.Places.ContainsKey(place)) is not { } place)
        {
            return null;
        }

        var problem = $"{site}.json: the trip visits '{place}', which the scene does not place";

        if (WarnedPlaces.Add((site, place)))
        {
            GD.PushWarning($"Mission art: {problem}");
        }

        return problem;
    }

    /// <summary>
    /// The pad's own phase words (<see cref="Labels.Phase"/>), but for the time on site: the panel
    /// is showing what the bot does there, so it reads <c>ON SITE</c> where the pad reads <c>WORKING</c>.
    /// </summary>
    private static string PhaseWord(MissionPhase phase) =>
        phase == MissionPhase.Working ? "ON SITE" : Labels.Phase(phase);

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

        ProjectionGlow.Apply(rect, glow);
        return rect;
    }

    /// <summary>
    /// A glyph's name, which is both its file and its cache key, the rect it is drawn in, and its
    /// authored square in scene units, which must equal the size of its SVG's viewBox: the SVG is
    /// rasterised at its own size, so a rect larger than the drawing would stretch it soft.
    /// </summary>
    private sealed record Actor(string Name, TextureRect Rect, int Canvas);

    /// <summary>
    /// What the miner does that is not the glyph: the plume of its burns, the laser it cuts with
    /// and the spall it draws in, in the palette's projection colours. Drawn rather than authored,
    /// because each is a state of the sortie at a moment and not of the drawing, and drawn under
    /// the actors so a plume trails behind the glyph that leaves it.
    /// </summary>
    private sealed partial class Marks : Control
    {
        /// <summary>
        /// The plume's strokes in the miner's own frame (scene units about its centre, nose along
        /// +x): three from the aft engine and one from each outrigger pod, about a glyph long.
        /// </summary>
        private static readonly (Vector2 From, Vector2 To)[] Plume =
        {
            (new Vector2(-25, -3), new Vector2(-89, -9)),
            (new Vector2(-25, 0), new Vector2(-93, 0)),
            (new Vector2(-25, 3), new Vector2(-89, 9)),
            (new Vector2(-23, -20), new Vector2(-63, -22)),
            (new Vector2(-23, 20), new Vector2(-63, 22)),
        };

        /// <summary>The plume's colour: the projection, faint, so it reads as exhaust and not as hull.</summary>
        private static readonly Color PlumeColour = new(ShellPalette.Projection, 0.55f);

        /// <summary>Stage pixels per scene unit.</summary>
        public float PixelScale { get; set; }

        public Vector2 Centre { get; set; }

        public float Heading { get; set; }

        public bool Burning { get; set; }

        public (Vector2 From, Vector2 To)? Beam { get; set; }

        public List<Vector2> Spall { get; } = new();

        public override void _Draw()
        {
            var width = Mathf.Max(1f, 2f * PixelScale);

            if (Burning)
            {
                foreach (var (from, to) in Plume)
                {
                    var points = new[] { Centre + (from * PixelScale).Rotated(Heading), Centre + (to * PixelScale).Rotated(Heading) };
                    ShellTheme.DrawDashedPolyline(this, points, PlumeColour, width);
                }
            }

            if (Beam is { } beam)
            {
                DrawLine(beam.From, beam.To, ShellPalette.ProjectionHalo, width * 3f, antialiased: true);
                DrawLine(beam.From, beam.To, ShellPalette.Projection, width, antialiased: true);
            }

            foreach (var dot in Spall)
            {
                DrawCircle(dot, Mathf.Max(1.5f, 3f * PixelScale), ShellPalette.Projection);
            }
        }
    }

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
