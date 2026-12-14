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
    /// <summary>The alarm ring's diameter as a share of a glyph's size, in permille: clear of the bot's legs.</summary>
    private const int RingPermille = 1500;

    /// <summary>
    /// How far ahead of its centre the miner's collector mouth is, as a share of the miner's side in
    /// permille: the cone's open end in <c>miner.svg</c>, which is where the laser leaves and the
    /// spall goes in. A share and not a length, so the marks follow the glyph if it is redrawn at
    /// another size (rift mining animation spec, Decision 9).
    /// </summary>
    private const int NoseReachPermille = 420;

    /// <summary>
    /// Below this many pixels on screen the bot is drawn as a locator, a lit dot in corner brackets,
    /// and not as its glyph (rift mining animation spec, Decision 10): a silhouette smaller than
    /// this is a smudge, and a card under about 100 pixels square would lose the miner altogether.
    /// Its marks are not drawn then either. A constant here so it can be tuned on the meeting laptop.
    /// </summary>
    public const int LocatorPx = 12;

    /// <summary>The square every pebble is drawn on (<c>assets/missions/rocks/</c>), scaled to each rock's size.</summary>
    private const int RockCanvas = 32;

    /// <summary>
    /// How long the rocks take to fade in at the end of the trace, in frame milliseconds: the belt
    /// arrives with the station and never pops in after the craft (rift mining animation spec,
    /// Decision 4).
    /// </summary>
    private const int RockFadeMs = 150;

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

    /// <summary>The three actors in drawing order, patrol under craft under bot.</summary>
    private Actor[] _actors;

    /// <summary>The plume, the laser and the spall, under the actors.</summary>
    private readonly Marks _marks;

    private readonly AlarmRing _ring;

    /// <summary>Stands in for the bot when its glyph would be smaller than <see cref="LocatorPx"/>.</summary>
    private readonly Locator _locator;

    /// <summary>Whether the bot is drawn as the locator at the current scale, set by <see cref="Layout"/>.</summary>
    private bool _locating;

    /// <summary>The scene's rocks, drawn as actors under the craft (rift mining animation spec, Decision 4).</summary>
    private readonly RockField _rocks;

    /// <summary>The rocks' own projection material, whose tint carries their fade; null with no shader.</summary>
    private readonly ShaderMaterial? _rockGlow;

    /// <summary>The rocks' fade last set, in permille, so an unchanged one is not set again.</summary>
    private int _rockShown = -1;

    /// <summary>
    /// Frame milliseconds the rocks have turned for since <see cref="Bind"/>, the sum of
    /// <see cref="FrameClock.StepMs"/>: frame time and never the trip's clock, which would spin them
    /// five times faster at ×5 (<see cref="RockSpin"/>). It restarts on a bind, which traces the scene
    /// on again, so the jump is never seen.
    /// </summary>
    private long _spinMs;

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
        var glow = ProjectionGlow.Create();

        // Sized by Layout to exactly the rect the actors' fit is worked out against, so a point of
        // the sidecar is the same point of the drawing.
        _scene = new LaserArt { MouseFilter = MouseFilterEnum.Ignore };
        _scene.ProblemFound += CheckScene;
        AddChild(_scene);

        // Over the scene's art and under everything that moves through the belt.
        // Their own material, because the rocks fade in and the projection shader writes its colour
        // from its tint and discards a modulate, so the fade goes through the tint's alpha.
        _rockGlow = ProjectionGlow.Create();
        _rocks = new RockField { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        ProjectionGlow.Apply(_rocks, _rockGlow);
        AddChild(_rocks);

        // Over the scene and under every actor, so a plume trails behind the glyph it leaves.
        _marks = new Marks { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        AddChild(_marks);

        _craft = new Actor("craft", Projected(glow), MissionGlyphs.CraftSide);
        _bot = new Actor("bot", Projected(glow), MissionGlyphs.WalkerSide);
        _patrol = new Actor("patrol", Projected(glow), MissionGlyphs.WalkerSide);
        _actors = new[] { _patrol, _craft, _bot };

        foreach (var actor in _actors)
        {
            AddChild(actor.Rect);
        }

        // Last, so the ring draws over the scene's strokes rather than under it.
        _ring = new AlarmRing { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        AddChild(_ring);

        _locator = new Locator { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        AddChild(_locator);
    }

    /// <summary>
    /// Whether <see cref="Bind"/> traces the scene on over <see cref="SceneTraceMs"/> (the demo's
    /// panel) or shows it whole at once with the actors standing (a card, which opens on a trip
    /// already under way and has no beat to flourish on). Read at <see cref="Bind"/>, so it is set
    /// before one: flipping it mid-trace would leave a half-drawn scene with no one to finish it.
    /// </summary>
    public bool Traced { get; set; } = true;

    /// <summary>
    /// Whether the rocks turn (<see cref="RockSpin"/>). The featured feed sets it; a card does not,
    /// because a card is calm and is a still (mission monitor spec, Decision 4). Reduce motion holds
    /// them at their starting angles either way, read each frame so a change in settings applies at once.
    /// </summary>
    public bool Spinning { get; set; }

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

        return PointOfInterest.Frame(canvas, Focus ?? (canvas.Width / 2, canvas.Height / 2), shape, _art?.ViewHeight);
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
        // Layout below rasterises it under its own name, which is its cache key, at its own size.
        _bot = _bot with { Name = timeline.BotGlyph, Canvas = MissionGlyphs.Side(timeline.BotGlyph) };
        _actors = new[] { _patrol, _craft, _bot };

        // Nothing stands on the new scene until the first moment is presented, so the last trip's
        // actors are not left where its pose put them.
        _pose = null;
        _presented = null;
        _traceMs = 0;
        _spinMs = 0;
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
            SetProcess(Spinning);
        }

        Layout();
        CheckScene();
    }

    /// <summary>
    /// Traces the scene on by the frame's own time while it is shown, and lets the actors stand on
    /// it once it is whole. Time while hidden is not counted, so a trip bound a moment before its
    /// scene is shown still has its whole trace to watch.
    /// </summary>
    public override void _Process(double delta)
    {
        if (_art is null || !IsVisibleInTree())
        {
            return;
        }

        var step = FrameClock.StepMs(delta);

        if (!_sceneWhole)
        {
            _traceMs += step;
            _sceneWhole = _traceMs >= SceneTraceMs;
            _scene.Trace(_sceneWhole ? 1000 : ShellMath.Permille(_traceMs, SceneTraceMs));
            Fade();

            if (_sceneWhole)
            {
                // A paused trip presents no new moment, so nothing else would stand the actors up.
                Place();
            }
        }
        else if (Spinning && _rocks.Count > 0 && !Settings.Current.Graphics.ReduceMotion)
        {
            _spinMs += step;
            _rocks.SpinMs = _spinMs;
            _rocks.QueueRedraw();
        }

        // Nothing is left to do until the next Bind, which switches processing back on, unless the
        // rocks turn.
        if (_sceneWhole && !(Spinning && _rocks.Count > 0))
        {
            SetProcess(false);
        }
    }

    /// <summary>
    /// The rocks' share of the trace's last <see cref="RockFadeMs"/>: hidden before it, whole once the
    /// scene is, so they arrive with the station and the actors stand on a belt already there.
    /// </summary>
    private void Fade()
    {
        var shown = _sceneWhole ? 1000 : ShellMath.Permille(Math.Max(0, _traceMs - (SceneTraceMs - RockFadeMs)), RockFadeMs);
        _rocks.Visible = shown > 0 && _rocks.Count > 0;

        // Place calls this every frame a moment is presented; the tint is set only when it changes.
        if (shown == _rockShown)
        {
            return;
        }

        _rockShown = shown;
        var tint = new Color(ShellPalette.Projection, ShellPalette.Projection.A * shown / 1000f);

        if (_rockGlow is not null)
        {
            _rockGlow.SetShaderParameter("tint", tint);
        }
        else
        {
            _rocks.SelfModulate = tint;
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
        _locator.Visible = false;
        _rocks.Visible = false;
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
        _rocks.Position = Vector2.Zero;
        _rocks.Size = Size;
        LayOutRocks();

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

        // The ring circles the bot, so it is the bot's size and not the craft's.
        var botPx = StageGeometry.Scale(_bot.Canvas, _fit.ScalePermille);
        var ring = StageGeometry.Scale(botPx, RingPermille);
        _ring.Size = new Vector2(ring, ring);
        _locating = botPx < LocatorPx;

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
        _rocks.Fit = _fit;
        _rocks.QueueRedraw();
        Place();
    }

    /// <summary>
    /// The rocks at the current fit: each one's texture, rasterised at its own size, and where and
    /// how large it is drawn. A rock whose pebble will not load is left out: the art library has
    /// already refused a scene naming a pebble that is not there, so this is a drawing that would
    /// not rasterise, which costs that rock and not the scene.
    /// </summary>
    private void LayOutRocks()
    {
        _rocks.Clear();
        _rocks.Fit = _fit;
        _rocks.SpinMs = _spinMs;

        if (_art is null)
        {
            return;
        }

        for (var i = 0; i < _art.Rocks.Count; i++)
        {
            var rock = _art.Rocks[i];
            var scale = (int)((long)_fit.ScalePermille * rock.Size / RockCanvas);
            var texture = MissionArtLibrary.Rock(rock.Shape) is { } svg
                ? SvgRaster.Rasterise($"rock:{rock.Shape}", svg, scale)
                : null;

            if (texture is not null)
            {
                _rocks.Add(new RockField.Rock(i, _art.Places[rock.Place], rock.Size, texture));
            }
        }

        Fade();
        _rocks.QueueRedraw();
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
            Fade();
            return;
        }

        Fade();

        Put(_craft, _pose.Craft);
        Put(_bot, _pose.Bot);
        Put(_patrol, _pose.Patrol);

        // Too small to read, the bot gives its place to the locator, and its marks and ring go with
        // it: a laser from a dot reads as a line from nowhere.
        _locator.Visible = _locating && _bot.Rect.Visible;
        if (_locator.Visible)
        {
            _bot.Rect.Visible = false;
            _locator.Position = _bot.Rect.Position + (_bot.Rect.Size / 2) - (_locator.Size / 2);
        }

        var heading = Heading(_pose);
        _bot.Rect.PivotOffset = _bot.Rect.Size / 2;
        _bot.Rect.Rotation = (float)(heading ?? 0d);
        Mark(_pose, heading);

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
    private double? Heading(StagePose pose) =>
        pose.Bot is { } leg && pose.BotFacing is { } facing && _art is not null
            ? StageMarks.FacingAngle(_art.Places, leg.Viewpoint, facing.Toward, facing.TurningFrom, facing.TurnPermille)
            : null;

    /// <summary>
    /// Hands the marks layer what the bot is doing at <paramref name="pose"/>, in control pixels: a
    /// plume while it burns, the laser while it cuts and the spall while it gathers. Every mark is
    /// worked out from the pose and the scene's places, so it is the moment's and never a frame's.
    /// </summary>
    private void Mark(StagePose pose, double? facingAngle)
    {
        _marks.Visible = _bot.Rect.Visible && facingAngle is not null;

        if (!_marks.Visible || _art is null || pose.Bot is not { } leg || pose.BotFacing is not { } facing)
        {
            return;
        }

        var heading = facingAngle!.Value;
        var at = At(leg);
        var scale = _fit.ScalePermille / 1000f;
        var direction = new Vector2(Mathf.Cos((float)heading), Mathf.Sin((float)heading));
        var centre = Stage(at.X, at.Y);
        var noseReach = _bot.Canvas * NoseReachPermille / 1000f;
        var mouth = (X: at.X + (direction.X * noseReach), Y: at.Y + (direction.Y * noseReach));
        var nose = Stage(mouth.X, mouth.Y);

        _marks.PixelScale = scale;
        _marks.Side = _bot.Canvas;
        _marks.Centre = centre;
        _marks.Heading = (float)heading;
        _marks.Burning = facing.Burning;
        _marks.FlamePermille = _presented is { } burning ? StageMarks.FlamePermille(burning.PhasePermille) : 1000;
        _marks.Beam = null;
        _marks.Spall.Clear();

        if (pose.Doing == TimelineEventKind.Cut && _presented is { } shown && StageMarks.BeamOn(shown.PhasePermille))
        {
            var target = _art.Places[facing.Toward];
            var (x, y) = StageMarks.Toward(at, target, StageMarks.Distance(at, target) - RadiusOf(facing.Toward));
            _marks.Beam = (nose, Stage(x, y));
        }
        else if (pose.Doing == TimelineEventKind.Collect && _art.Places[facing.Toward] is var rock)
        {
            var sources = StageMarks.SpallSources(rock, at, RadiusOf(facing.Toward));

            for (var i = 0; i < SpallDots; i++)
            {
                var (x, y) = StageMarks.SpallDot(sources[i % sources.Count], mouth, i, leg.Permille);
                _marks.Spall.Add(Stage(x, y));
            }
        }

        _marks.QueueRedraw();
    }

    /// <summary>
    /// The radius of the rock standing on <paramref name="place"/>, in scene units, where the laser
    /// stops and the spall starts; zero for a place no rock actor stands on, so a scene that names
    /// none cuts at the place itself.
    /// </summary>
    private int RadiusOf(string place)
    {
        foreach (var rock in _art!.Rocks)
        {
            if (rock.Place == place)
            {
                return rock.Radius;
            }
        }

        return 0;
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
        /// The flame's shape in the miner's own frame, as shares of its side in permille (nose along
        /// +x): it leaves the aft engine, as wide as the engine, and reaches back about a side at
        /// full length. One tapered stroke and not the dashes of the large glyph's plume, which at a
        /// 24-unit miner would be a few dots (rift mining animation spec, Decision 9).
        /// </summary>
        private const int EngineX = -375, EngineHalfWidth = 90, FlameReach = 900;

        /// <summary>The flame's colour: the projection, faint, so it reads as exhaust and not as hull.</summary>
        private static readonly Color FlameColour = new(ShellPalette.Projection, 0.7f);

        /// <summary>The miner's side in scene units, which every mark is a share of.</summary>
        public int Side { get; set; } = MissionGlyphs.MinerSide;

        /// <summary>How long the flame is this moment, in permille of its full reach (<see cref="StageMarks.FlamePermille"/>).</summary>
        public int FlamePermille { get; set; } = 1000;

        /// <summary>Stage pixels per scene unit.</summary>
        public float PixelScale { get; set; }

        public Vector2 Centre { get; set; }

        public float Heading { get; set; }

        public bool Burning { get; set; }

        public (Vector2 From, Vector2 To)? Beam { get; set; }

        public List<Vector2> Spall { get; } = new();

        /// <summary>The flame's three corners and its halo's, reused: the flame redraws every frame it burns.</summary>
        private readonly Vector2[] _flame = new Vector2[3];
        private readonly Vector2[] _halo = new Vector2[3];

        public override void _Draw()
        {
            var unit = Side * PixelScale / 1000f;
            var width = Mathf.Max(1f, Side * PixelScale / 16f);

            if (Burning)
            {
                var reach = EngineX - (FlameReach * FlamePermille / 1000f);
                _halo[0] = Point(EngineX, -EngineHalfWidth * 1.8f, unit);
                _halo[1] = Point(reach - 120, 0, unit);
                _halo[2] = Point(EngineX, EngineHalfWidth * 1.8f, unit);
                DrawColoredPolygon(_halo, ShellPalette.ProjectionHalo);

                _flame[0] = Point(EngineX, -EngineHalfWidth, unit);
                _flame[1] = Point(reach, 0, unit);
                _flame[2] = Point(EngineX, EngineHalfWidth, unit);
                DrawColoredPolygon(_flame, FlameColour);
            }

            if (Beam is { } beam)
            {
                DrawLine(beam.From, beam.To, ShellPalette.ProjectionHalo, width * LaserArt.HaloWidths, antialiased: true);
                DrawLine(beam.From, beam.To, ShellPalette.Projection, width, antialiased: true);
            }

            foreach (var dot in Spall)
            {
                DrawCircle(dot, Mathf.Max(1f, Side * PixelScale / 20f), ShellPalette.Projection);
            }
        }

        /// <summary>A point of the miner's own frame, in permille of its side, turned to its heading and put on the stage.</summary>
        private Vector2 Point(float x, float y, float unit) => Centre + new Vector2(x * unit, y * unit).Rotated(Heading);
    }

    /// <summary>
    /// The scene's rocks, every one drawn from this one node through the projection material, each
    /// turned about its centre by <see cref="RockSpin"/> (rift mining animation spec, Decisions 4 and
    /// 6). One node and not a rect per rock, because thirty rotated rects would each need laying out
    /// on every slide of the camera, and here a slide is one redraw.
    /// </summary>
    private sealed partial class RockField : Control
    {
        /// <summary>One rock: its index in the sidecar's list (its spin), where it stands, its size across, its texture.</summary>
        public sealed record Rock(int Index, (int X, int Y) At, int Size, Texture2D Texture);

        private readonly List<Rock> _rocks = new();

        /// <summary>How scene units land in this control's pixels.</summary>
        public StageFit Fit { get; set; }

        /// <summary>Frame milliseconds of turning, which <see cref="RockSpin.Angle"/> reads.</summary>
        public long SpinMs { get; set; }

        public int Count => _rocks.Count;

        public void Clear() => _rocks.Clear();

        public void Add(Rock rock) => _rocks.Add(rock);

        public override void _Draw()
        {
            var scale = Fit.ScalePermille / 1000f;

            foreach (var rock in _rocks)
            {
                var centre = new Vector2(Fit.OffsetX + (rock.At.X * scale), Fit.OffsetY + (rock.At.Y * scale));
                var side = rock.Size * scale;
                DrawSetTransform(centre, (float)RockSpin.Angle(rock.Index, SpinMs), Vector2.One);
                DrawTextureRect(rock.Texture, new Rect2(-side / 2, -side / 2, side, side), tile: false);
            }

            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }

    /// <summary>
    /// The bot when it is too small to draw (<see cref="LocatorPx"/>): a lit dot inside four corner
    /// brackets, in the projection colour, so a card a few pixels across still says where the miner
    /// is. Drawn rather than authored, because it is a size of the stage and not a drawing of the bot.
    /// </summary>
    private sealed partial class Locator : Control
    {
        private const float Box = 10f, Arm = 3f, Dot = 1.6f;

        public Locator()
        {
            Size = new Vector2(Box, Box);
        }

        public override void _Draw()
        {
            var c = ShellPalette.Projection;
            DrawCircle(Size / 2, Dot, c);

            foreach (var (x, y, dx, dy) in new[] { (0f, 0f, 1f, 1f), (Box, 0f, -1f, 1f), (0f, Box, 1f, -1f), (Box, Box, -1f, -1f) })
            {
                DrawLine(new Vector2(x, y), new Vector2(x + (dx * Arm), y), c, 1f, antialiased: true);
                DrawLine(new Vector2(x, y), new Vector2(x, y + (dy * Arm)), c, 1f, antialiased: true);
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
