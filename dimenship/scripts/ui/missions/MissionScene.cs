using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One site's scene with the craft, the bot and the patrol standing on it where
/// <see cref="StagePose"/> puts them: the stage of a mission animation, lifted out of the demo's
/// old centre panel so the same drawing can be made in the Missions feed and in a square card
/// without two copies of how an actor is placed (mission monitor, Task 3). The centre panel itself
/// is gone (Decision 9): the demo plays its trips in the feed too.
/// <para>
/// It draws and decides nothing, as the panel it came from did. Where an actor stands is the
/// pose's, which is the timeline's; when a moment is drawn is the caller's, who computes the
/// <see cref="TripMoment"/> (<see cref="TripClock"/>) and hands it to <see cref="Present"/>. A scene
/// that read the tick itself would be a second clock, and the feed's paced moment would then not be
/// the one its scene drew.
/// </para>
/// <para>
/// The scene is a <see cref="LaserArt"/> with its own projection material, and the glyphs share one
/// <see cref="ProjectionGlow"/> material between them, so the colour and glow of both are the
/// palette's and nothing here names a colour but the alarm ring's
/// <see cref="ShellPalette.StateFault"/>.
/// </para>
/// <para>
/// <b>A crew draws a miner per lane</b> (launch holoscreen spec, step B): one glyph per lane of
/// <see cref="MissionTimeline.Lanes"/>, built when the timeline is bound, each stood on its own
/// <see cref="StagePose.Crew"/> pose, hidden while that bot is aboard, and given its own laser,
/// spall and plume. A one-bot trip builds no further glyph, so it draws exactly the nodes it drew
/// before crews.
/// </para>
/// <para>
/// <b>The scene traces itself on as it is bound</b> (publisher demo plan 6), over
/// <see cref="SceneTraceMs"/> of frame time, and the actors stand hidden until it is whole. It runs on
/// the frame's own delta and not on ticks, so a paused trip still shows its scene drawn in, where a
/// trace waiting on a tick would never finish. A card has no use for the flourish and sets
/// <see cref="Traced"/> false, which shows the scene whole at once.
/// </para>
/// <para>
/// <b>A window of the scene can be shown</b> (<see cref="Crop"/>): the part of the canvas where the
/// action is, drawn to fill the control, scene and actors alike. A crop is a different fit of one
/// canvas and never a different canvas, so a point of the sidecar is the same point of the drawing at
/// every size and window, which is what keeps a bot standing on its rock.
/// </para>
/// <para>
/// A scene that will not load (no sidecar, a bad one, missing artwork, artwork that will not
/// rasterise, or a place the timeline visits that the sidecar does not place) draws nothing and
/// names the first problem in <see cref="Problem"/>, raising <see cref="ProblemFound"/>; what
/// replaces it is the host's to decide, because a panel falls back to a line of text and a card to
/// its own empty frame. Whether the artwork rasterises is <see cref="LaserArt"/>'s to find, at its
/// first layout, and is read here and never checked a second time.
/// </para>
/// </summary>
public sealed partial class MissionScene : Control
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
    /// How long the scene takes to trace on, in frame milliseconds (<see cref="FrameClock"/>): quick
    /// enough that the trip does not wait on its own opening, slow enough to be seen drawn.
    /// </summary>
    public const int SceneTraceMs = 600;

    /// <summary>Missing places already warned about, by site and place, so each is warned once per process.</summary>
    private static readonly HashSet<(StratumId Site, string Place)> WarnedPlaces = new();

    private readonly LaserArt _scene;
    private readonly Actor _craft;
    private readonly Actor _patrol;

    /// <summary>The bot, renamed on each <see cref="Bind"/> to the glyph its timeline names.</summary>
    private Actor _bot;

    /// <summary>
    /// The actors in drawing order: patrol under craft under bot, then a crew's further miners
    /// (<see cref="_crew"/>) in lane order over the first.
    /// </summary>
    private Actor[] _actors;

    /// <summary>The plume, the laser and the spall of the first lane's bot, under the actors.</summary>
    private readonly Marks _marks;

    /// <summary>
    /// One glyph per lane past the first (<see cref="MissionTimeline.FurtherLanes"/>), in lane order:
    /// a crew's second miner and any after it. Built by <see cref="Bind"/> to the timeline's lane
    /// count and never per frame, so a one-bot trip has none and draws the nodes it drew before crews.
    /// The first lane is <see cref="_bot"/>, which every trip has, so the archive's walker and its
    /// alarm ring are untouched by a crew.
    /// </summary>
    private readonly List<Actor> _crew = new();

    /// <summary>
    /// Each further lane's own plume, laser and spall, beside <see cref="_crew"/> by index: a mark
    /// is a function of one miner's pose and facing, and two miners cutting two rocks need two
    /// beams. Under every actor, as <see cref="_marks"/> is.
    /// </summary>
    private readonly List<Marks> _crewMarks = new();

    /// <summary>The glyphs' shared projection material, kept so a crew's glyphs built at a later bind glow as the first ones do.</summary>
    private readonly ShaderMaterial? _glow;

    private readonly AlarmRing _ring;

    private StratumDefinition? _site;
    private MissionTimeline? _timeline;
    private SceneArt? _art;

    /// <summary>The scene's artwork as loaded, which is how a missing file is told from one that will not draw.</summary>
    private DemoArtEntry? _sceneEntry;

    /// <summary>
    /// Frame milliseconds the scene has been tracing since <see cref="Bind"/>, summed from
    /// <see cref="FrameClock.StepMs"/> so a load hitch cannot spend the trace unseen and a fixed-step
    /// run traces for as many frames as a live one.
    /// </summary>
    private long _traceMs;

    /// <summary>Whether the scene is whole, which is when the actors may stand on it.</summary>
    private bool _sceneWhole;

    /// <summary>
    /// How canvas points land in this control's pixels, with the crop's origin already folded into
    /// the offsets, so <see cref="StageGeometry.ToStage"/> serves a window and the whole canvas
    /// alike and nothing downstream knows which it is drawing.
    /// </summary>
    private StageFit _fit;

    private StagePose? _pose;
    private (int X, int Y, int Width, int Height)? _crop;

    /// <summary>
    /// The moment last drawn, so a paused trip is not drawn again sixty times a second. Cleared by
    /// <see cref="Bind"/>, so a second trip that arrives at an identical moment is still drawn.
    /// </summary>
    private TripMoment? _presented;

    /// <summary>Set while <see cref="SetShape"/> resizes the control, which lays out once itself.</summary>
    private bool _shaping;

    public MissionScene()
    {
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Ignore;
        Resized += () =>
        {
            if (!_shaping)
            {
                Layout();
            }
        };

        // One material for every glyph (the scene's LaserArt makes its own): the halo is measured in
        // each texture's own pixels, so sharing it costs nothing, and the actors glow as the drawing does.
        var glow = _glow = ProjectionGlow.Create();

        // Sized by Layout to exactly the rect the actors' fit is worked out against, so a point of
        // the sidecar is the same point of the drawing.
        _scene = new LaserArt { MouseFilter = MouseFilterEnum.Ignore };
        _scene.ProblemFound += CheckScene;
        AddChild(_scene);

        // Over the scene and under every actor, so a plume trails behind the glyph it leaves.
        _marks = new Marks { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        AddChild(_marks);

        _craft = new Actor("craft", Projected(glow), CraftCanvas);
        _bot = new Actor("bot", Projected(glow), GlyphCanvas);
        _patrol = new Actor("patrol", Projected(glow), GlyphCanvas);
        _actors = new[] { _patrol, _craft, _bot };

        foreach (var actor in _actors)
        {
            AddChild(actor.Rect);
        }

        // Last, so the ring draws over the scene's strokes rather than under it.
        _ring = new AlarmRing { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        AddChild(_ring);
    }

    /// <summary>
    /// Whether <see cref="Bind"/> traces the scene on over <see cref="SceneTraceMs"/> (the demo's
    /// panel) or shows it whole at once with the actors standing (a card, which opens on a trip
    /// already under way and has no beat to flourish on). Read at <see cref="Bind"/>, so it is set
    /// before one: flipping it mid-trace would leave a half-drawn scene with no one to finish it.
    /// </summary>
    public bool Traced { get; set; } = true;

    /// <summary>
    /// Why the scene cannot be drawn, worded by site file and artwork name, or null while it can.
    /// Set once per <see cref="Bind"/>: by the bind itself (a sidecar that will not load, a place
    /// the timeline visits that it does not place) or, a layout later, by <see cref="LaserArt"/>
    /// (artwork that is missing or will not rasterise).
    /// </summary>
    public string? Problem { get; private set; }

    /// <summary>Raised when <see cref="Problem"/> is set, whether inside <see cref="Bind"/> or after it.</summary>
    public event Action? ProblemFound;

    /// <summary>
    /// The window of the canvas shown, in canvas units, fitted uniformly to this control (one scale
    /// for both axes, through <see cref="StageGeometry.Fit"/>), so a window of the control's aspect,
    /// which is what <see cref="PointOfInterest.Frame"/> answers, fills it exactly. Null fits the
    /// whole canvas into the control. A window with no area is null as well: a division by it would
    /// put every actor at infinity.
    /// <para>
    /// A window that only moves its corner (the feed's eased camera) slides the scene and stands the
    /// actors again, and lays nothing out: the scale is the same, so the glyphs and the ring are too.
    /// </para>
    /// </summary>
    public (int X, int Y, int Width, int Height)? Crop
    {
        get => _crop;
        set
        {
            var next = Usable(value);

            if (next == _crop)
            {
                return;
            }

            var slides = _crop is { } was && next is { } now && was.Width == now.Width && was.Height == now.Height;
            _crop = next;

            if (slides)
            {
                Slide();
            }
            else
            {
                Layout();
            }
        }
    }

    /// <summary>
    /// Sizes the control to <paramref name="size"/> and shows <paramref name="crop"/> of it, laid out
    /// once: set one after the other, a resize lays the scene out for the old window and the crop
    /// then lays it out again for the new one.
    /// </summary>
    public void SetShape(Vector2 size, (int X, int Y, int Width, int Height)? crop)
    {
        _shaping = true;
        Size = size;
        _shaping = false;

        _crop = Usable(crop);
        Layout();
    }

    /// <summary>
    /// The window of <paramref name="size"/>'s shape around <see cref="Focus"/>, or around the
    /// canvas's centre if the scene places nothing to focus on (<see cref="PointOfInterest.Frame"/>);
    /// null with no scene, or a size with no area. What a host frames, eased (the feed) or whole (a card).
    /// </summary>
    public (int X, int Y, int Width, int Height)? WindowFor(Vector2 size)
    {
        var shape = ((int)size.X, (int)size.Y);
        if (Canvas is not { } canvas || shape.Item1 <= 0 || shape.Item2 <= 0)
        {
            return null;
        }

        return PointOfInterest.Frame(canvas, Focus ?? (canvas.Width / 2, canvas.Height / 2), shape);
    }

    private static (int X, int Y, int Width, int Height)? Usable((int X, int Y, int Width, int Height)? crop) =>
        crop is { Width: > 0, Height: > 0 } ? crop : null;

    /// <summary>
    /// The bound scene's canvas in its own units, which a viewer frames a window of
    /// (<see cref="PointOfInterest.Frame"/>); null with no scene, or one that fell back.
    /// </summary>
    public (int Width, int Height)? Canvas => _art?.Canvas;

    /// <summary>
    /// Where the action is, in canvas units, for a viewer to frame: the bot if it is on the scene,
    /// else the craft, else the place <c>dock</c>, else <c>landing</c>; null if the scene has none
    /// of the four (or no scene). A bot aboard the craft has no leg, so the craft is the focus then,
    /// and a trip not yet presented rests on the dock where its craft will first stand.
    /// </summary>
    public (int X, int Y)? Focus
    {
        get
        {
            if (_art is null)
            {
                return null;
            }

            if (_pose?.Bot is { } bot)
            {
                return At(bot);
            }

            if (_pose?.Craft is { } craft)
            {
                return At(craft);
            }

            if (_art.Places.TryGetValue("dock", out var dock))
            {
                return dock;
            }

            return _art.Places.TryGetValue("landing", out var landing) ? landing : null;
        }
    }

    /// <summary>
    /// Lays the scene out for one trip to <paramref name="site"/>, acted out by
    /// <paramref name="timeline"/>. Called once per trip and never per frame, because only here
    /// does the scene change, and checking a scene's places against a timeline every frame would
    /// be the same answer sixty times a second.
    /// </summary>
    public void Bind(StratumDefinition site, MissionTimeline timeline)
    {
        _site = site;
        _timeline = timeline;
        Problem = null;

        // The glyph is the timeline's (a walker at the archive, the funnel drone at the rift), and
        // Layout below rasterises it under its own name, which is its cache key.
        _bot = _bot with { Name = timeline.BotGlyph };
        SetCrew(timeline.FurtherLanes?.Count ?? 0, timeline.BotGlyph);
        _actors = new[] { _patrol, _craft, _bot }.Concat(_crew).ToArray();

        // Nothing stands on the new scene until the first moment is presented, so the last trip's
        // actors are not left where its pose put them.
        _pose = null;
        _presented = null;
        _traceMs = 0;
        _sceneWhole = false;
        HideActors();

        var entry = MissionArtLibrary.Scene(site.Id);
        var problem = entry.Warnings.Count > 0 ? entry.Warnings[0] : null;

        if (entry.Art is { } art && MissingPlace(site.Id, art, timeline) is { } missing)
        {
            problem = missing;
        }

        if (problem is not null)
        {
            FallBack(problem);
            return;
        }

        _art = entry.Art;
        _sceneEntry = DemoArtLibrary.Load(MissionArtLibrary.ScenePath(entry.Art!.Artwork));

        // Restarted here and not in Present: a trace that restarted per frame would never finish.
        // Bound before the layout, because the layout is what gives it a size to find out whether
        // its artwork rasterises at.
        _scene.Bind(_sceneEntry);

        if (Traced)
        {
            SetProcess(true);
        }
        else
        {
            _sceneWhole = true;
            _scene.Trace(1000);
            SetProcess(false);
        }

        Layout();
        CheckScene();
    }

    /// <summary>
    /// Holds <paramref name="further"/> glyphs for the lanes past the first, each named
    /// <paramref name="glyph"/> (every lane shares the timeline's one), with a marks layer apiece.
    /// Nodes are added or freed only when the count changes, so binding trip after trip of one crew
    /// builds nothing, and a one-bot trip after a crew's frees what the crew had.
    /// <para>
    /// A further miner is drawn over the first and its marks under every actor, as the first's are,
    /// so a plume never covers a hull. The ring stays last: it belongs to the first lane alone.
    /// </para>
    /// </summary>
    private void SetCrew(int further, string glyph)
    {
        while (_crew.Count > further)
        {
            var last = _crew.Count - 1;
            _crew[last].Rect.QueueFree();
            _crewMarks[last].QueueFree();
            _crew.RemoveAt(last);
            _crewMarks.RemoveAt(last);
        }

        for (var i = 0; i < _crew.Count; i++)
        {
            _crew[i] = _crew[i] with { Name = glyph };
        }

        while (_crew.Count < further)
        {
            var marks = new Marks { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
            AddChild(marks);
            MoveChild(marks, _patrol.Rect.GetIndex());
            _crewMarks.Add(marks);

            var actor = new Actor(glyph, Projected(_glow), GlyphCanvas);
            AddChild(actor.Rect);
            MoveChild(actor.Rect, _ring.GetIndex());
            _crew.Add(actor);
        }
    }

    /// <summary>
    /// Traces the scene on by the frame's own time while it is shown, and lets the actors stand on
    /// it once it is whole. Time while hidden is not counted, so a trip bound a moment before its
    /// scene is shown still has its whole trace to watch.
    /// </summary>
    public override void _Process(double delta)
    {
        if (_art is null || _sceneWhole || !IsVisibleInTree())
        {
            return;
        }

        _traceMs += FrameClock.StepMs(delta);
        _sceneWhole = _traceMs >= SceneTraceMs;
        _scene.Trace(_sceneWhole ? 1000 : ShellMath.Permille(_traceMs, SceneTraceMs));

        if (_sceneWhole)
        {
            // A paused trip presents no new moment, so nothing else would stand the actors up.
            // Nothing is left to trace until the next Bind, which switches processing back on.
            Place();
            SetProcess(false);
        }
    }

    /// <summary>
    /// Draws the actors where <paramref name="moment"/> puts them (<see cref="StagePose.At"/>, over
    /// the timeline <see cref="Bind"/> was given). Called per frame while the scene is shown, and
    /// cheap enough for it: the glyph textures are rasterised on <see cref="Bind"/> and resize
    /// only, and a moment already drawn is not drawn again.
    /// <para>
    /// The moment is the caller's: the demo hands the kernel's, and the feed can hand a paced one,
    /// which is the whole reason the scene does not work it out from a tick.
    /// </para>
    /// </summary>
    public void Present(TripMoment moment)
    {
        if (_timeline is null || moment == _presented)
        {
            return;
        }

        _presented = moment;
        _pose = StagePose.At(moment, _timeline);
        Place();
    }

    /// <summary>
    /// The pose last presented, so a host can word what the scene shows (the panel's ALARM) from the
    /// pose it is drawing and not from a second walk of the timeline.
    /// </summary>
    public StagePose? Pose => _pose;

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
    /// Drops the scene and names <paramref name="problem"/>. Dropping the art is what keeps it
    /// dropped: <see cref="Layout"/> and <see cref="Place"/> both read a null scene as nothing
    /// to draw, so the next resize does not retry the art.
    /// </summary>
    private void FallBack(string problem)
    {
        _art = null;
        _sceneEntry = null;
        HideActors();

        Problem = problem;
        ProblemFound?.Invoke();
    }

    private void HideActors()
    {
        foreach (var actor in _actors)
        {
            actor.Rect.Visible = false;
        }

        _ring.Visible = false;
        _marks.Visible = false;

        foreach (var marks in _crewMarks)
        {
            marks.Visible = false;
        }
    }

    /// <summary>The scene and the glyph textures at the control's current size and crop.</summary>
    private void Layout()
    {
        if (_art is null || _site is null)
        {
            return;
        }

        var size = ((int)Size.X, (int)Size.Y);

        // The scene fits its SVG's viewBox into its own rect with the same StageGeometry.Fit, so
        // giving it the whole control makes the fit the actors are placed through (the sidecar's
        // canvas) the one the drawing has, provided the two canvases are equal: a scene whose
        // sidecar canvas differs from its viewBox draws one place and stands the bot on another,
        // which EveryShippedScene_HasASidecarCanvasEqualToItsSvgViewBox holds. Artwork that will not
        // rasterise is found by the layout this resize causes, which falls back and drops _art, so
        // there is nothing left here to place.
        if (_crop is { } crop)
        {
            // The whole canvas at the window's scale, slid so the window's corner is the control's:
            // the clip does the cropping, and the actors and marks go through the same fit. The
            // rect is rounded up so the art's own fit is never a permille under the actors'.
            _fit = WindowFit(crop, size);
            _scene.Position = new Vector2(_fit.OffsetX, _fit.OffsetY);
            _scene.Size = new Vector2(
                Ceil(_art.Canvas.Width, _fit.ScalePermille),
                Ceil(_art.Canvas.Height, _fit.ScalePermille));
        }
        else
        {
            _fit = StageGeometry.Fit(_art.Canvas, size);
            _scene.Position = Vector2.Zero;
            _scene.Size = Size;
        }

        _marks.Position = Vector2.Zero;
        _marks.Size = Size;

        foreach (var marks in _crewMarks)
        {
            marks.Position = Vector2.Zero;
            marks.Size = Size;
        }

        if (_art is null)
        {
            return;
        }

        foreach (var actor in _actors)
        {
            var actorSize = StageGeometry.Scale(actor.Canvas, _fit.ScalePermille);
            actor.Rect.Size = new Vector2(actorSize, actorSize);
            actor.Rect.Texture = MissionArtLibrary.Glyph(actor.Name) is { } svg
                ? SvgRaster.Rasterise($"glyph:{actor.Name}", svg, _fit.ScalePermille)
                : null;
        }

        // The ring circles the bot, so it is a bot's size and not the craft's.
        var ring = StageGeometry.Scale(StageGeometry.Scale(GlyphCanvas, _fit.ScalePermille), RingPermille);
        _ring.Size = new Vector2(ring, ring);

        Place();
    }

    /// <summary>
    /// The corner of a window of the same size moved: the fit's offsets and the scene's position follow
    /// it and the actors are stood again, and the sizes <see cref="Layout"/> worked out stay.
    /// </summary>
    private void Slide()
    {
        if (_art is null || _site is null || _crop is not { } crop)
        {
            return;
        }

        _fit = WindowFit(crop, ((int)Size.X, (int)Size.Y));
        _scene.Position = new Vector2(_fit.OffsetX, _fit.OffsetY);
        Place();
    }

    /// <summary>The fit that shows <paramref name="crop"/> of the canvas filling a control of <paramref name="size"/>.</summary>
    private static StageFit WindowFit((int X, int Y, int Width, int Height) crop, (int Width, int Height) size)
    {
        var window = StageGeometry.Fit((crop.Width, crop.Height), size);
        return new StageFit(
            window.ScalePermille,
            window.OffsetX - StageGeometry.Scale(crop.X, window.ScalePermille),
            window.OffsetY - StageGeometry.Scale(crop.Y, window.ScalePermille));
    }

    private static int Ceil(int value, int permille) => (int)(((long)value * permille) + 999) / 1000;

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

        var heading = Heading(_pose.Bot, _pose.BotFacing);
        Turn(_bot, heading);
        Mark(_marks, _bot, _pose.Bot, _pose.Doing, _pose.BotFacing, heading);

        if (_crew.Count > 0)
        {
            // Read once: Crew allocates a list on every read. Lane i + 1 is _crew[i], and a lane
            // past the pose's crew (never, while one timeline bound both) stands aboard.
            var crew = _pose.Crew;

            for (var i = 0; i < _crew.Count; i++)
            {
                var member = i + 1 < crew.Count ? crew[i + 1] : null;
                Put(_crew[i], member?.Where);
                var turned = Heading(member?.Where, member?.Facing);
                Turn(_crew[i], turned);
                Mark(_crewMarks[i], _crew[i], member?.Where, member?.Doing, member?.Facing, turned);
            }
        }

        _ring.Visible = _pose.Alarm && _bot.Rect.Visible;

        if (_ring.Visible)
        {
            _ring.Position = _bot.Rect.Position + ((_bot.Rect.Size - _ring.Size) / 2);
        }
    }

    /// <summary>A leg's point in canvas units: the leg's two places blended by how far along it is.</summary>
    private (int X, int Y) At(Leg leg) =>
        ScenePoint.Lerp(_art!.Places[leg.From], _art.Places[leg.To], leg.Permille);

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
        var (x, y) = StageGeometry.ToStage(_fit, At(leg));
        actor.Rect.Position = new Vector2(x, y) - (actor.Rect.Size / 2);
    }

    /// <summary>
    /// The angle the bot's glyph is drawn at, or null to draw it upright: a walker, and a bot
    /// between events, faces nothing. A turn blends from facing <see cref="Facing.TurningFrom"/> to
    /// facing <see cref="Facing.Toward"/>, the shorter way (<see cref="StageMarks.Turn"/>), each
    /// looked at from the place its leg names (<see cref="Leg.Viewpoint"/>) and never from where
    /// the bot is drawn, which is rounded and made the flip's half turn swing both ways by turns.
    /// </summary>
    private double? Heading(Leg? where, Facing? facing) =>
        where is { } leg && facing is { } toward && _art is not null
            ? StageMarks.FacingAngle(_art.Places, leg.Viewpoint, toward.Toward, toward.TurningFrom, toward.TurnPermille)
            : null;

    /// <summary>Draws <paramref name="actor"/> at <paramref name="heading"/> about its centre, or upright with none.</summary>
    private static void Turn(Actor actor, double? heading)
    {
        actor.Rect.PivotOffset = actor.Rect.Size / 2;
        actor.Rect.Rotation = (float)(heading ?? 0d);
    }

    /// <summary>
    /// Hands <paramref name="marks"/> what one bot (<paramref name="actor"/>, standing on
    /// <paramref name="where"/>) is doing, in control pixels: a plume while it burns, the laser while
    /// it cuts and the spall while it gathers. Every mark is worked out from that bot's pose and the
    /// scene's places, so it is the moment's and never a frame's, and called once per lane, because
    /// each miner cuts and gathers at its own rock.
    /// </summary>
    private void Mark(Marks marks, Actor actor, Leg? where, TimelineEventKind? doing, Facing? toward, double? facingAngle)
    {
        marks.Visible = actor.Rect.Visible && facingAngle is not null;

        if (!marks.Visible || _art is null || where is not { } leg || toward is not { } facing)
        {
            return;
        }

        var heading = facingAngle!.Value;
        var at = At(leg);
        var scale = _fit.ScalePermille / 1000f;
        var direction = new Vector2(Mathf.Cos((float)heading), Mathf.Sin((float)heading));
        var centre = Stage(at.X, at.Y);
        var mouth = (X: at.X + (direction.X * NoseReach), Y: at.Y + (direction.Y * NoseReach));
        var nose = Stage(mouth.X, mouth.Y);

        marks.PixelScale = scale;
        marks.Centre = centre;
        marks.Heading = (float)heading;
        marks.Burning = facing.Burning;
        marks.Beam = null;
        marks.Spall.Clear();

        if (doing == TimelineEventKind.Cut && _presented is { } shown && StageMarks.BeamOn(shown.PhasePermille))
        {
            var (x, y) = StageMarks.Toward(at, _art.Places[facing.Toward], StandOff);
            marks.Beam = (nose, Stage(x, y));
        }
        else if (doing == TimelineEventKind.Collect
            && _art.Places[facing.Toward] is var rock
            && StageMarks.Distance(at, rock) - StandOff is var reach and > 0f)
        {
            var sources = StageMarks.SpallSources(rock, at, reach);

            for (var i = 0; i < SpallDots; i++)
            {
                var (x, y) = StageMarks.SpallDot(sources[i % sources.Count], mouth, i, leg.Permille);
                marks.Spall.Add(Stage(x, y));
            }
        }

        marks.QueueRedraw();
    }

    /// <summary>A point in scene units, in control pixels: the fit's scale and offset, unrounded.</summary>
    private Vector2 Stage(float x, float y) =>
        new(_fit.OffsetX + (x * _fit.ScalePermille / 1000f), _fit.OffsetY + (y * _fit.ScalePermille / 1000f));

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

        /// <summary>One plume stroke's two points, reused: the plume redraws every frame it burns.</summary>
        private readonly Vector2[] _stroke = new Vector2[2];

        public override void _Draw()
        {
            var width = Mathf.Max(1f, 2f * PixelScale);

            if (Burning)
            {
                foreach (var (from, to) in Plume)
                {
                    _stroke[0] = Centre + (from * PixelScale).Rotated(Heading);
                    _stroke[1] = Centre + (to * PixelScale).Rotated(Heading);
                    ShellTheme.DrawDashedPolyline(this, _stroke, PlumeColour, width);
                }
            }

            if (Beam is { } beam)
            {
                DrawLine(beam.From, beam.To, ShellPalette.ProjectionHalo, width * LaserArt.HaloWidths, antialiased: true);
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
