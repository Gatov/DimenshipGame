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
/// spall, plume, cargo marks and locator. A one-bot trip builds no further glyph, so it draws
/// exactly the nodes it drew before crews.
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

    /// <summary>
    /// The station ring's radius in scene units, where its arc turns and the shift's ripple settles:
    /// the Rift's dashed ring, which the corridor's craft shares (rift mining animation spec, Decision 7).
    /// </summary>
    private const int StationRadius = 78;

    /// <summary>The bot's strength while hidden at cover, and its shimmer's depth and period.</summary>
    private const int CloakedPermille = 300, CloakShimmerPermille = 80, CloakShimmerMs = 1600;

    /// <summary>
    /// How far the drone's sight reaches above the patrol's place, and below it to the floor, in
    /// canvas units: the corridor's walkers stand 22 units above the floor and are 64 tall.
    /// </summary>
    private const int SightAbove = 40, SightFloor = 22;

    /// <summary>Frame milliseconds for one lap of the station's arc, of the emitters' pulse, and of the drive on station and mid-shift.</summary>
    private const int ArcLapMs = 8000, EmitterLapMs = 3000, DriveLapMs = 40_000, DriveShiftLapMs = 1000;

    /// <summary>The hull's and the drive's fade last set, in permille, so an unchanged one is not set again.</summary>
    private int _hullShown = -1, _driveShown = -1;

    /// <summary>
    /// The bot's own projection material, so it can be drawn camouflaged at cover without fading the
    /// patrol and the cleaner that share the glyphs' material, and the strength last set through it.
    /// </summary>
    private readonly ShaderMaterial? _botGlow;
    private int _botShown = -1;

    /// <summary>How hidden the bot is at the presented pose (<see cref="MissionTimeline.HiddenPermille"/>), 0 seen to 1000 hidden.</summary>
    private int _hidden;

    /// <summary>The drone's sight along the floor, under every actor.</summary>
    private readonly Sight _sight;

    /// <summary>The place a miner flies home to and unloads at, beside the craft's cradle.</summary>
    private const string DockPlace = "dock";

    /// <summary>How many spall dots stream into the collector while it gathers.</summary>
    private const int SpallDots = 12;

    /// <summary>
    /// How long the scene takes to trace on, in frame milliseconds (<see cref="FrameClock"/>): quick
    /// enough that the trip does not wait on its own opening, slow enough to be seen drawn.
    /// </summary>
    public const int SceneTraceMs = 300;

    /// <summary>Missing places already warned about, by site and place, so each is warned once per process.</summary>
    private static readonly HashSet<(StratumId Site, string Place)> WarnedPlaces = new();

    private readonly LaserArt _scene;
    private readonly Actor _craft;

    /// <summary>The craft's drive (<c>craft_drive.svg</c>), drawn over its hull and turned on its own (Decision 8).</summary>
    private readonly Actor _drive;

    /// <summary>The hull's and the drive's own projection materials, whose tints carry the shift's fade; null with no shader.</summary>
    private readonly ShaderMaterial? _hullGlow, _driveGlow;

    /// <summary>The station's arc, the shift's ripple and the emitters' pulses, over the craft and under the bot.</summary>
    private readonly Station _station;

    /// <summary>
    /// The drive's angle in radians, summed from frame time at a rate that spins up during a shift
    /// (<see cref="DriveRate"/>), so a change of rate never jumps the drive. Frame time and never the
    /// trip's clock, as the rocks' turning is, and held still under reduce motion and on a card.
    /// </summary>
    private double _driveAngle;
    private readonly Actor _patrol;

    /// <summary>
    /// The cleaner, the witness the corridor's recording names (demo design, Decision 8). She stands
    /// only while she walks (<see cref="StagePose.Cleaner"/>), drawn over the bot because she walks
    /// in front of it, and is hidden on every timeline without her.
    /// </summary>
    private readonly Actor _cleaner;

    /// <summary>
    /// The viewfinder the bot's Record step draws: lit corner brackets on the corridor in front of the
    /// bot and a lamp that pulses with the step's progress, so the recording is seen being made. A
    /// moment's reading and no clock of its own, so a card shows it still.
    /// </summary>
    private readonly RecordMark _record;

    /// <summary>The bot, renamed on each <see cref="Bind"/> to the glyph its timeline names.</summary>
    private Actor _bot;

    /// <summary>The actors in drawing order, patrol under craft under bot under cleaner, then any further lane.</summary>
    private Actor[] _actors;

    /// <summary>The plume, the laser and the spall, under the actors.</summary>
    private readonly Marks _marks;

    /// <summary>
    /// The cargo marks (the collector's glow, a load carried home, the unloading pulse), over the
    /// actors: under them the miner's lit body would swallow its own mouth.
    /// </summary>
    private readonly Marks _cargo;

    /// <summary>
    /// One lane past the first per entry (<see cref="MissionTimeline.FurtherLanes"/>), in lane order:
    /// a crew's second miner and any after it, each with its own marks, cargo marks and locator,
    /// because a mark is a function of one miner's pose and facing and two miners cutting two rocks
    /// need two beams. Built by <see cref="Bind"/> to the timeline's lane count and never per frame,
    /// so a one-bot trip has none and draws the nodes it drew before crews. The first lane is
    /// <see cref="_bot"/>, which every trip has, so the corridor's walker and its alarm ring are
    /// untouched by a crew.
    /// </summary>
    private readonly List<CrewLane> _crew = new();

    /// <summary>The glyphs' shared projection material, kept so a crew's glyphs built at a later bind glow as the first ones do.</summary>
    private readonly ShaderMaterial? _glow;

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

    /// <summary>The bound trip's work, which a moment's rock wear is read against (<see cref="RockWear.At"/>).</summary>
    private SiteRun? _run;

    /// <summary>
    /// The place each worked rock is cut from, by the rock's place: a cut's own stand-off, read off the
    /// timeline once on <see cref="Bind"/>, which is where its halves part from and its shards fly to.
    /// </summary>
    private readonly Dictionary<string, (int Rock, string Stand)> _worked = new();

    /// <summary>The rock actor on each place, for the laser and the spall to find its pieces.</summary>
    private readonly Dictionary<string, RockField.Rock> _rockOn = new();

    /// <summary>The wear last presented with <see cref="_presented"/>.</summary>
    private RockWear _wear = RockWear.Untouched;
    private SceneArt? _art;

    /// <summary>
    /// The one lookup every place is read through: the bound trip's own places over the scene's
    /// (<see cref="MissionTimeline.PlacesOver"/>), built at <see cref="Bind"/> with <see cref="_art"/> and read
    /// only while that is set. Reading the sidecar beside it would stand a trip's rock where the scene's was.
    /// </summary>
    private IReadOnlyDictionary<string, (int X, int Y)> _places = new Dictionary<string, (int X, int Y)>();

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

        // The hull and the drive fade on their own as the craft shifts, through their tints, so each
        // has its own material: a modulate is discarded by the projection shader.
        _hullGlow = ProjectionGlow.Create();
        _driveGlow = ProjectionGlow.Create();
        _craft = new Actor("craft", Projected(_hullGlow ?? glow), MissionGlyphs.CraftSide);
        _drive = new Actor("craft_drive", Projected(_driveGlow ?? glow), MissionGlyphs.CraftSide);
        _botGlow = ProjectionGlow.Create();
        _bot = new Actor("bot", Projected(_botGlow ?? glow), MissionGlyphs.WalkerSide);
        _patrol = new Actor("patrol", Projected(glow), MissionGlyphs.WalkerSide);
        _cleaner = new Actor("cleaner", Projected(glow), MissionGlyphs.Side("cleaner"));
        _actors = new[] { _patrol, _craft, _drive, _bot, _cleaner };

        _station = new Station { MouseFilter = MouseFilterEnum.Ignore, Visible = false };

        // The drone's sight lies on the floor under every actor, so the bot is seen standing in it.
        _sight = new Sight { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        AddChild(_sight);

        // Patrol under craft, the drive on the hull, the station's marks over both, and the bot on top.
        AddChild(_patrol.Rect);
        AddChild(_craft.Rect);
        AddChild(_drive.Rect);
        AddChild(_station);
        AddChild(_bot.Rect);
        AddChild(_cleaner.Rect);

        _record = new RecordMark { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        AddChild(_record);

        _cargo = new Marks { MouseFilter = MouseFilterEnum.Ignore, Visible = false, Cargo = true };
        AddChild(_cargo);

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
    /// else the craft at its station, else the place <c>dock</c>, else <c>landing</c>; null if the
    /// scene has none of them (or no scene). A bot aboard the craft has no leg, so the craft is the
    /// focus then, and an empty station frames itself on the dock beside it.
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

            if (_pose?.Craft.Shown == true && _places.TryGetValue(SceneArtSerializer.Landing, out var station))
            {
                return station;
            }

            if (_places.TryGetValue("dock", out var dock))
            {
                return dock;
            }

            return _places.TryGetValue("landing", out var landing) ? landing : null;
        }
    }

    /// <summary>
    /// What a following viewer looks at: <see cref="Focus"/>, but the patrol for the moment the pose
    /// says it is the point of interest (<see cref="StagePose.PatrolInFocus"/>: the start of the step
    /// in which the bot meets it). The featured feed follows this and a card does not: a card is a
    /// still cropped square around the bot, and one centred on the patrol would crop the bot out of
    /// its own trip, where the feed's wide window pans to take the patrol in and still holds the bot.
    /// </summary>
    public (int X, int Y)? Interest =>
        _art is not null && _pose is { PatrolInFocus: true, Patrol: { } patrol } ? At(patrol) : Focus;


    /// <summary>
    /// Lays the scene out for one trip to <paramref name="site"/>, acted out by
    /// <paramref name="timeline"/>. Called once per trip and never per frame, because only here
    /// does the scene change, and checking a scene's places against a timeline every frame would
    /// be the same answer sixty times a second.
    /// </summary>
    /// <paramref name="run"/> is the trip's run at a rock field, which wears its rocks, and null for a scene bound with
    /// no trip (the launch screen's previews of a site) or a timed site, where every rock stands whole.
    public void Bind(StratumDefinition site, MissionTimeline timeline, SiteRun? run)
    {
        _site = site;
        _timeline = timeline;
        _run = run;
        Problem = null;

        // Which rock of the run each place is, and where it is cut from, so a rock's wear and its pieces' stand-off are
        // the timeline's and never a second numbering of the rocks.
        _worked.Clear();
        foreach (var (place, rock) in RockWear.Worked(timeline))
        {
            var stand = timeline.Lanes.SelectMany(l => l).First(e => e.Kind == TimelineEventKind.Cut && e.Faces == place).From;
            _worked[place] = (rock, stand);
        }

        // The glyph is the timeline's (a walker at the corridor, the funnel drone at the rift), and
        // Layout below rasterises it under its own name, which is its cache key, at its own size.
        _bot = _bot with { Name = timeline.BotGlyph, Canvas = MissionGlyphs.Side(timeline.BotGlyph) };
        SetCrew(timeline.FurtherLanes?.Count ?? 0, timeline.BotGlyph);
        _actors = new[] { _patrol, _craft, _drive, _bot, _cleaner }.Concat(_crew.Select(c => c.Actor)).ToArray();

        // Nothing stands on the new scene until the first moment is presented, so the last trip's
        // actors are not left where its pose put them.
        _pose = null;
        _presented = null;
        _wear = RockWear.Untouched;
        _traceMs = 0;
        _spinMs = 0;
        _driveAngle = 0;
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
        _places = timeline.PlacesOver(entry.Art!.Places);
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
    /// Holds <paramref name="further"/> lanes past the first, each a glyph named
    /// <paramref name="glyph"/> (every lane shares the timeline's one) with its marks, cargo marks and
    /// locator. Nodes are added or freed only when the count changes, so binding trip after trip of
    /// one crew builds nothing, and a one-bot trip after a crew's frees what the crew had.
    /// <para>
    /// A further miner is drawn over the first, its marks under every actor and its cargo marks over
    /// them, as the first's are, so a plume never covers a hull. The ring stays over them all: it
    /// belongs to the first lane alone.
    /// </para>
    /// </summary>
    private void SetCrew(int further, string glyph)
    {
        while (_crew.Count > further)
        {
            var last = _crew[^1];
            last.Actor.Rect.QueueFree();
            last.Marks.QueueFree();
            last.Cargo.QueueFree();
            last.Locator.QueueFree();
            _crew.RemoveAt(_crew.Count - 1);
        }

        for (var i = 0; i < _crew.Count; i++)
        {
            _crew[i] = _crew[i] with { Actor = _crew[i].Actor with { Name = glyph, Canvas = MissionGlyphs.Side(glyph) } };
        }

        while (_crew.Count < further)
        {
            var marks = new Marks { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
            AddChild(marks);
            MoveChild(marks, _patrol.Rect.GetIndex());

            var actor = new Actor(glyph, Projected(_glow), MissionGlyphs.Side(glyph));
            AddChild(actor.Rect);
            MoveChild(actor.Rect, _cargo.GetIndex());

            var cargo = new Marks { MouseFilter = MouseFilterEnum.Ignore, Visible = false, Cargo = true };
            AddChild(cargo);
            MoveChild(cargo, _ring.GetIndex());

            var locator = new Locator { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
            AddChild(locator);

            _crew.Add(new CrewLane(actor, marks, cargo, locator));
        }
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
        else if (Spinning && !Settings.Current.Graphics.ReduceMotion)
        {
            // The rocks turn, the drive turns and the emitters pulse, all on frame time, which keeps
            // running while the vessel is paused (rift mining animation spec, Decisions 6 and 8).
            _spinMs += step;
            _driveAngle = (_driveAngle + (Mathf.Tau * step * DriveRate(_pose?.Craft))) % Mathf.Tau;
            _rocks.SpinMs = _spinMs;
            _rocks.QueueRedraw();
            Alive();
        }

        // Nothing is left to do until the next Bind, which switches processing back on, unless
        // something turns.
        if (_sceneWhole && !Spinning)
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
        if (_timeline is not null)
        {
            Present(moment, RockWear.At(moment, _run), CraftShift.Of(moment));
        }
    }

    /// <summary>
    /// Draws <paramref name="moment"/> with the rocks worn to <paramref name="wear"/> and the craft at
    /// <paramref name="craft"/>: the feed's, whose shift is read from real time and not from the moment it draws
    /// (<see cref="CraftShift.At"/>), which is what lets a shift last 1.2 real seconds whatever the transit's length.
    /// </summary>
    public void Present(TripMoment moment, RockWear wear, CraftShift craft, int phaseSubPermille = 0)
    {
        if (_timeline is null
            || (moment == _presented && phaseSubPermille == _presentedSub && wear == _wear && _pose?.Craft == craft))
        {
            return;
        }

        _presented = moment;
        _presentedSub = phaseSubPermille;
        _wear = wear;
        _pose = StagePose.At(moment, _timeline, craft, phaseSubPermille);
        Place();
    }

    /// <summary>
    /// The pose last presented, so a host can word what the scene shows (the panel's ALARM) from the
    /// pose it is drawing and not from a second walk of the timeline.
    /// </summary>
    public StagePose? Pose => _pose;

    /// <summary>The sub-permille last presented beside <see cref="_presented"/>, so a frame between two permilles redraws.</summary>
    private int _presentedSub;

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
        _record.Visible = false;
        _marks.Visible = false;
        _cargo.Visible = false;
        _locator.Visible = false;
        _rocks.Visible = false;
        _station.Visible = false;
        _sight.Visible = false;

        foreach (var lane in _crew)
        {
            lane.Marks.Visible = false;
            lane.Cargo.Visible = false;
            lane.Locator.Visible = false;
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
        _cargo.Position = Vector2.Zero;
        _cargo.Size = Size;

        foreach (var lane in _crew)
        {
            lane.Marks.Position = Vector2.Zero;
            lane.Marks.Size = Size;
            lane.Cargo.Position = Vector2.Zero;
            lane.Cargo.Size = Size;
        }
        _station.Position = Vector2.Zero;
        _station.Size = Size;
        _sight.Position = Vector2.Zero;
        _sight.Size = Size;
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
        _rockOn.Clear();
        _rocks.Fit = _fit;
        _rocks.SpinMs = _spinMs;

        if (_art is null)
        {
            return;
        }

        // A worked rock breaks into smaller copies of the next shape in the list, so a half never
        // reads as the whole rock shrunk.
        var shapes = _art.Rocks.Select(r => r.Shape).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();

        for (var i = 0; i < _art.Rocks.Count; i++)
        {
            var rock = _art.Rocks[i];
            var texture = Pebble(rock.Shape, rock.Size * 1000);

            if (texture is null)
            {
                continue;
            }

            var worked = _worked.ContainsKey(rock.Place);
            var next = shapes[(shapes.IndexOf(rock.Shape) + 1) % shapes.Count];
            var actor = new RockField.Rock(i, _places[rock.Place], rock.Size, texture)
            {
                HalfTexture = worked ? Pebble(next, rock.Size * RockPieces.HalfPermille) : null,
                ShardTexture = worked ? Pebble(next, rock.Size * RockPieces.ShardPermille) : null,
            };

            _rocks.Add(actor);
            _rockOn[rock.Place] = actor;
        }

        Fade();
        Wear();
        _rocks.QueueRedraw();
    }

    /// <summary>
    /// Pebble <paramref name="shape"/> rasterised at <paramref name="milliUnits"/> across, in
    /// thousandths of a scene unit; null if it will not load or rasterise.
    /// </summary>
    private Texture2D? Pebble(string shape, int milliUnits)
    {
        var scale = (int)((long)_fit.ScalePermille * milliUnits / 1000 / RockCanvas);
        return MissionArtLibrary.Rock(shape) is { } svg && scale > 0
            ? SvgRaster.Rasterise($"rock:{shape}", svg, scale)
            : null;
    }

    /// <summary>
    /// Wears each worked rock to the presented moment (<see cref="RockWear"/>): whole, its two halves
    /// parting, its shards flying into the miner's mouth, or gone. Every other rock is scenery.
    /// </summary>
    private void Wear()
    {
        if (_art is null)
        {
            return;
        }

        var mouthReach = _bot.Canvas * NoseReachPermille / 1000f;

        foreach (var (place, (number, stand)) in _worked)
        {
            if (!_rockOn.TryGetValue(place, out var rock) || !_places.TryGetValue(stand, out var standAt))
            {
                continue;
            }

            var (stage, permille) = _wear.Of(number);
            rock.Gone = stage == WearStage.Gone;
            rock.Pieces = stage switch
            {
                WearStage.Split => RockPieces.Halves(rock.At, rock.Size, standAt, permille),
                WearStage.Shards => RockPieces.Shards(rock.At, rock.Size, StageMarks.Toward(standAt, rock.At, mouthReach), permille),
                _ => null,
            };
        }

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
        Wear();

        var station = _pose.Craft.Shown ? new Leg(SceneArtSerializer.Landing, SceneArtSerializer.Landing, 0) : null;
        Put(_craft, station);
        Put(_drive, station);
        Shift(_pose.Craft);
        Put(_bot, _pose.Bot);
        Put(_patrol, _pose.Patrol);
        Put(_cleaner, _pose.Cleaner);
        See(_pose);
        _hidden = _timeline?.HiddenPermille(_pose) ?? 0;
        Cloak();

        // Too small to read, the bot gives its place to the locator, and its marks and ring go with
        // it: a laser from a dot reads as a line from nowhere.
        Locate(_bot, _locator);

        var heading = Heading(_pose.Bot, _pose.BotFacing);
        Turn(_bot, heading);
        Mark(_marks, _cargo, _bot, _pose.Bot, _pose.Doing, _pose.BotFacing, heading);

        if (_crew.Count > 0)
        {
            // Read once: Crew allocates a list on every read. Lane i + 1 is _crew[i], and a lane
            // past the pose's crew (never, while one timeline bound both) stands aboard.
            var crew = _pose.Crew;

            for (var i = 0; i < _crew.Count; i++)
            {
                var lane = _crew[i];
                var member = i + 1 < crew.Count ? crew[i + 1] : null;
                Put(lane.Actor, member?.Where);
                Locate(lane.Actor, lane.Locator);
                var turned = Heading(member?.Where, member?.Facing);
                Turn(lane.Actor, turned);
                Mark(lane.Marks, lane.Cargo, lane.Actor, member?.Where, member?.Doing, member?.Facing, turned);
            }
        }

        _ring.Visible = _pose.Alarm && _bot.Rect.Visible;

        if (_ring.Visible)
        {
            _ring.Position = _bot.Rect.Position + ((_bot.Rect.Size - _ring.Size) / 2);
        }

        _record.Visible = _pose.Doing == TimelineEventKind.Record && _bot.Rect.Visible && _pose.Bot is not null;

        if (_record.Visible)
        {
            var side = _bot.Rect.Size.X;

            if (_pose.Cleaner is not null && _cleaner.Rect.Visible)
            {
                // Someone is in the corridor: the frame closes on her and walks with her, so what the
                // recording caught is seen being caught. Standing east of the bot it framed her for a
                // third of the step and then an empty corridor, after she had passed the bot.
                var subject = _cleaner.Rect;
                var grow = subject.Size * RecordMark.SubjectGrow;
                _record.Size = subject.Size + (grow * 2f);
                _record.Position = subject.Position - grow;
            }
            else
            {
                // Nobody to frame: it stands a bot's width east of the bot, down the corridor it
                // watches, as tall as the bot and half again as wide.
                _record.Size = new Vector2(side * 1.5f, side);
                _record.Position = _bot.Rect.Position + new Vector2(side * 0.9f, 0f);
            }

            // The lamp pulses three times over the step.
            _record.LampPermille = (int)(500 + (500 * Math.Cos(Math.PI * 6 * _pose.Bot!.Permille / 1000d)));
            _record.Worded = side >= RecordMark.WordedSidePx;
            _record.QueueRedraw();
        }
    }

    /// <summary>
    /// The craft at <paramref name="craft"/>: the hull and the drive faded in from the centre out as it
    /// shifts in (the drive first, then the hull) and out the same way reversed, and the station's
    /// arc and ripple laid out on its ring (rift mining animation spec, Decisions 7 and 8).
    /// </summary>
    private void Shift(CraftShift craft)
    {
        var shift = craft.Presence switch
        {
            CraftPresence.ShiftingIn => craft.Permille,
            CraftPresence.ShiftingOut => 1000 - craft.Permille,
            _ => 1000,
        };

        _hullShown = Tint(_hullGlow, _craft.Rect, Math.Clamp((shift - 400) * 1000 / 600, 0, 1000), _hullShown);
        _driveShown = Tint(_driveGlow, _drive.Rect, Math.Clamp(shift * 1000 / 600, 0, 1000), _driveShown);

        _station.Visible = craft.StationAwake && _places.TryGetValue(SceneArtSerializer.Landing, out _);
        if (!_station.Visible)
        {
            return;
        }

        var landing = _places[SceneArtSerializer.Landing];
        var radius = StationRadius * _fit.ScalePermille / 1000f;
        _station.Centre = Stage(landing.X, landing.Y);
        _station.Radius = radius;
        _station.Width = Mathf.Max(1f, 2f * _fit.ScalePermille / 1000f);
        _station.ArcAlpha = craft.Presence switch
        {
            CraftPresence.Awaited => 1f,
            CraftPresence.ShiftingIn or CraftPresence.Departed => 1f - (craft.Permille / 1000f),
            CraftPresence.ShiftingOut => craft.Permille / 1000f,
            _ => 0f,
        };

        // The ripple contracts onto the ring, then rings out once as the craft settles; a shift out is
        // the same, played backwards.
        _station.Ripple = null;
        if (craft.Presence is CraftPresence.ShiftingIn or CraftPresence.ShiftingOut)
        {
            _station.Ripple = shift < 700
                ? (radius * (2.2f - (1.2f * shift / 700f)), 0.2f + (0.6f * shift / 700f))
                : (radius * (1f + (0.6f * (shift - 700) / 300f)), 0.8f * (1f - ((shift - 700) / 300f)));
        }

        // The emitters sit on the hull's corners, which never turns; they are as lit as the hull is.
        var hull = _craft.Rect;
        _station.Emitters.Clear();
        foreach (var (x, y) in MissionGlyphs.CraftEmitters)
        {
            _station.Emitters.Add(hull.Position + new Vector2(x, y) * (hull.Size.X / MissionGlyphs.CraftSide));
        }

        _station.EmitterRadius = MissionGlyphs.CraftEmitterRadius * hull.Size.X / MissionGlyphs.CraftSide;
        _station.EmitterAlpha = craft.Shown ? _hullShown / 1000f : 0f;
        _station.AllLit = craft.Presence is CraftPresence.ShiftingIn or CraftPresence.ShiftingOut;

        Alive();
    }

    /// <summary>
    /// The motions of a craft on station that run on frame time and not on the trip's clock: the
    /// drive's angle, the station arc's, and which emitter is lit. Called each frame the feed's scene
    /// processes, and from <see cref="Shift"/>, so a card draws them still at their first frame.
    /// </summary>
    private void Alive()
    {
        _drive.Rect.PivotOffset = _drive.Rect.Size / 2;
        _drive.Rect.Rotation = (float)_driveAngle;
        Cloak();

        if (_station.Visible)
        {
            _station.ArcAngle = Mathf.Tau * (_spinMs % ArcLapMs) / ArcLapMs;
            _station.Lap = (_spinMs % EmitterLapMs) * MissionGlyphs.CraftEmitters.Count / (float)EmitterLapMs;
            _station.QueueRedraw();
        }
    }

    /// <summary>
    /// The bot drawn camouflaged while it holds at cover (<see cref="_hidden"/>): faded to
    /// <see cref="CloakedPermille"/> of its strength, the projection seen through it as an adaptive
    /// skin would let the wall be, with a slow shimmer on the feed's frame time so a viewer reads it
    /// as a bot hiding and not a bot gone. Translucency was chosen over an outline-only or dithered
    /// glyph because it needs no second drawing of the bot and reads at a card's size too; a card,
    /// which does not spin, and reduce motion hold the shimmer still. The resolver's rule is the
    /// same one (hidden is at cover and still), so the bot the drone does not see is the bot drawn
    /// hidden, and a bot that records at cover is never drawn so.
    /// </summary>
    private void Cloak()
    {
        var shimmer = _hidden > 0 && Spinning && !Settings.Current.Graphics.ReduceMotion
            ? (int)(CloakShimmerPermille * Math.Sin(Mathf.Tau * (_spinMs % CloakShimmerMs) / CloakShimmerMs))
            : 0;
        var strength = 1000 - ((1000 - CloakedPermille) * _hidden / 1000) + (shimmer * _hidden / 1000);
        _botShown = Tint(_botGlow, _bot.Rect, Math.Clamp(strength, 0, 1000), _botShown);
    }

    /// <summary>
    /// Lays the drone's sight under it: <see cref="SceneArt.PatrolSight"/> canvas units either side
    /// of the patrol, from its sensor down to the floor it stands on, in the waiting colour while the
    /// corridor is quiet and the fault colour while the alarm rings. Shown only while the patrol
    /// stands and the scene says how far it sees.
    /// </summary>
    private void See(StagePose pose)
    {
        _sight.Visible = pose.Patrol is not null && _patrol.Rect.Visible && _art?.PatrolSight is not null;
        if (!_sight.Visible)
        {
            return;
        }

        var scale = _fit.ScalePermille / 1000f;
        var patrol = Stage(AtExact(pose.Patrol!));
        var (x, y) = (patrol.X, patrol.Y);
        var reach = _art!.PatrolSight!.Value * scale;
        var top = y - (SightAbove * scale);
        var floor = y + (SightFloor * scale);
        _sight.Area = new Rect2(x - reach, top, reach * 2f, floor - top);
        _sight.Colour = pose.Alarm ? ShellPalette.StateFault : ShellPalette.StateWarn;
        _sight.Width = Mathf.Max(1f, 1.5f * scale);
        _sight.QueueRedraw();
    }

    /// <summary>
    /// The drive's rate in turns per frame millisecond: about one turn in 40 seconds on station,
    /// spinning up to about one a second at the height of a shift and back down as it ends.
    /// </summary>
    private static double DriveRate(CraftShift? craft)
    {
        const double onStation = 1d / DriveLapMs, shifting = 1d / DriveShiftLapMs;

        if (craft is not { Presence: CraftPresence.ShiftingIn or CraftPresence.ShiftingOut } c)
        {
            return onStation;
        }

        return onStation + ((shifting - onStation) * Math.Sin(Math.PI * c.Permille / 1000d));
    }

    /// <summary>
    /// Sets <paramref name="item"/>'s tint to the projection colour at <paramref name="permille"/> of its
    /// strength, through <paramref name="material"/>'s tint (the shader discards a modulate) or, with no
    /// shader, its own modulate; only when it differs from <paramref name="was"/>. Answers what it set.
    /// </summary>
    private static int Tint(ShaderMaterial? material, CanvasItem item, int permille, int was)
    {
        if (permille == was)
        {
            return was;
        }

        var tint = new Color(ShellPalette.Projection, ShellPalette.Projection.A * permille / 1000f);
        if (material is not null)
        {
            material.SetShaderParameter("tint", tint);
        }
        else
        {
            item.SelfModulate = tint;
        }

        return permille;
    }

    /// <summary>A leg's point in canvas units: the leg's two places blended by how far along it is.</summary>
    private (int X, int Y) At(Leg leg) =>
        ScenePoint.Lerp(_places[leg.From], _places[leg.To], leg.Permille);

    /// <summary>
    /// <see cref="At"/> unrounded, in scene units: what an actor and its marks stand on. The rounded point stepped a
    /// whole scene unit at a time, two or three pixels on the featured feed, and a drone gliding across the Rift
    /// was drawn hopping; the camera and a card's crop keep <see cref="At"/>, since they only frame.
    /// </summary>
    private Vector2 AtExact(Leg leg)
    {
        var (fromX, fromY) = _places[leg.From];
        var (toX, toY) = _places[leg.To];
        var t = Math.Clamp(leg.Permille, 0, 1000) / 1000f;
        return new Vector2(fromX + ((toX - fromX) * t), fromY + ((toY - fromY) * t));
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

        // Bind has checked that the trip or the sidecar places every place the timeline names.
        actor.Rect.Position = Stage(AtExact(leg)) - (actor.Rect.Size / 2);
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
            ? StageMarks.FacingAngle(_places, leg.Viewpoint, toward.Toward, toward.TurningFrom, toward.TurnPermille)
            : null;

    /// <summary>Draws <paramref name="actor"/> at <paramref name="heading"/> about its centre, or upright with none.</summary>
    private static void Turn(Actor actor, double? heading)
    {
        actor.Rect.PivotOffset = actor.Rect.Size / 2;
        actor.Rect.Rotation = (float)(heading ?? 0d);
    }

    /// <summary>
    /// Gives <paramref name="actor"/>'s place to <paramref name="locator"/> while the glyph is too
    /// small to read, hiding the glyph, so its marks (which follow the glyph's visibility) go with it.
    /// </summary>
    private void Locate(Actor actor, Locator locator)
    {
        locator.Visible = _locating && actor.Rect.Visible;
        if (locator.Visible)
        {
            actor.Rect.Visible = false;
            locator.Position = actor.Rect.Position + (actor.Rect.Size / 2) - (locator.Size / 2);
        }
    }

    /// <summary>
    /// Hands <paramref name="marks"/> and <paramref name="cargo"/> what one bot
    /// (<paramref name="actor"/>, standing on <paramref name="where"/>) is doing, in control pixels: a
    /// plume while it burns, the laser while it cuts and the spall while it gathers, and the cargo's
    /// glow, load and pulse. Every mark is worked out from that bot's pose and the scene's places, so
    /// it is the moment's and never a frame's, and called once per lane, because each miner cuts and
    /// gathers at its own rock.
    /// </summary>
    private void Mark(Marks marks, Marks cargo, Actor actor, Leg? where, TimelineEventKind? doing, Facing? toward, double? facingAngle)
    {
        marks.Visible = actor.Rect.Visible && facingAngle is not null;
        cargo.Visible = marks.Visible;

        if (!marks.Visible || _art is null || where is not { } leg || toward is not { } facing)
        {
            return;
        }

        var heading = facingAngle!.Value;
        var exact = AtExact(leg);
        var at = (X: exact.X, Y: exact.Y);
        // The rock's cut face and its spall are the rock's and not the drone's, so they are read from the scene's own
        // whole units, as they always were; only what the drone carries with it moves with the drone's exact point.
        var atUnits = ((int)MathF.Round(exact.X), (int)MathF.Round(exact.Y));
        var scale = _fit.ScalePermille / 1000f;
        var direction = new Vector2(Mathf.Cos((float)heading), Mathf.Sin((float)heading));
        var centre = Stage(at.X, at.Y);
        var noseReach = actor.Canvas * NoseReachPermille / 1000f;
        var mouth = (X: at.X + (direction.X * noseReach), Y: at.Y + (direction.Y * noseReach));
        var nose = Stage(mouth.X, mouth.Y);

        marks.PixelScale = scale;
        marks.Side = actor.Canvas;
        marks.Centre = centre;
        marks.Heading = (float)heading;
        marks.Burning = facing.Burning;
        marks.FlamePermille = _presented is { } burning ? StageMarks.FlamePermille(burning.PhasePermille) : 1000;
        marks.Beam = null;
        marks.Spall.Clear();
        marks.Glow = false;
        marks.Load = false;
        marks.Pulse = null;

        _rockOn.TryGetValue(facing.Toward, out var worked);
        var pieces = worked?.Pieces;
        var gone = worked?.Gone == true;

        if (doing == TimelineEventKind.Cut && !gone && _presented is { } shown && StageMarks.BeamOn(shown.PhasePermille))
        {
            // A rock in pieces is cut at the piece nearest the miner, a whole one at its outline.
            var (x, y) = pieces is not null && RockPieces.Nearest(pieces, mouth) is { } piece
                ? RockPieces.Face(piece, mouth)
                : CutFace(atUnits, _places[facing.Toward], facing.Toward);
            marks.Beam = (nose, Stage(x, y));
        }
        else if (doing == TimelineEventKind.Collect && !gone)
        {
            // The spall streams from the pieces once there are any, never from a ring around a rock
            // that has broken up (rift mining animation spec, Decision 5).
            var sources = pieces is not null
                ? pieces.Select(p => RockPieces.Face(p, mouth)).ToList()
                : StageMarks.SpallSources(_places[facing.Toward], atUnits, RadiusOf(facing.Toward));

            for (var i = 0; i < SpallDots && sources.Count > 0; i++)
            {
                var (x, y) = StageMarks.SpallDot(sources[i % sources.Count], mouth, i, leg.Permille);
                marks.Spall.Add(Stage(x, y));
            }

            marks.Glow = true;
        }
        else if (doing == TimelineEventKind.Fly && IsDock(leg.To))
        {
            // Home with a load: what was collected rides lit inside the cone.
            marks.Load = true;
        }
        else if (doing == TimelineEventKind.Unload && _places.TryGetValue(facing.Toward, out var craft))
        {
            // The load goes into the craft as one pulse, as the feed's cargo bar steps up.
            var to = Stage(craft.X, craft.Y);
            marks.Pulse = nose.Lerp(to, leg.Permille / 1000f);
        }

        cargo.Follow(marks);
        marks.QueueRedraw();
        cargo.QueueRedraw();
    }

    /// <summary>
    /// Whether <paramref name="place"/> is a miner's dock: <c>dock</c>, or a further lane's
    /// <c>dock_{n}</c> (<see cref="Dimenship.ShellModel.Demo.DemoTimelines.Rift"/>), where a load carried home is going.
    /// </summary>
    private static bool IsDock(string place) =>
        place == DockPlace || place.StartsWith(DockPlace + "_", StringComparison.Ordinal);

    /// <summary>The point on a whole rock's outline that a laser from <paramref name="at"/> stops at.</summary>
    private (float X, float Y) CutFace((int X, int Y) at, (int X, int Y) target, string place) =>
        StageMarks.Toward(at, target, StageMarks.Distance(at, target) - RadiusOf(place));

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
    private Vector2 Stage(Vector2 point) => Stage(point.X, point.Y);

    /// <summary>A point in scene units, in control pixels: the fit's scale and offset, unrounded.</summary>
    private Vector2 Stage(float x, float y) =>
        new(_fit.OffsetX + (x * _fit.ScalePermille / 1000f), _fit.OffsetY + (y * _fit.ScalePermille / 1000f));

    /// <summary>
    /// The first place <paramref name="timeline"/> sends an actor that <paramref name="art"/> does
    /// not place and the trip does not place itself, worded as a problem, or null. Checked once here
    /// rather than per frame, because a lookup that failed mid-trip would throw on every frame from the
    /// one where the bot set off for it; and refused as a whole scene rather than by skipping the actor,
    /// because a bot that vanished on its way to the corner would read as the program's doing.
    /// </summary>
    private static string? MissingPlace(StratumId site, SceneArt art, MissionTimeline timeline)
    {
        if (timeline.MissingFrom(art.Places).FirstOrDefault() is not { } place)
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

    /// <summary>A crew's further miner: its glyph, its marks under the actors, its cargo marks over them, and its locator.</summary>
    private sealed record CrewLane(Actor Actor, Marks Marks, Marks Cargo, Locator Locator);

    /// <summary>
    /// What the miner does that is not the glyph: the plume of its burns, the laser it cuts with
    /// and the spall it draws in, in the palette's projection colours. Drawn rather than authored,
    /// because each is a state of the work at a moment and not of the drawing, and drawn under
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

        /// <summary>
        /// The cargo marks in the miner's own frame, in permille of its side: the collector's mouth and
        /// the radius its glowing arc bows on (the mouth is <see cref="NoseReachPermille"/>), how far either side of the nose the arc sweeps, and where
        /// a load rides inside the cone and how large it is (rift mining animation spec, Decision 9).
        /// </summary>
        private const int MouthArc = 260, LoadX = 230, LoadRadius = 85;

        private const float MouthSweepDegrees = 42f;

        /// <summary>The glow's stroke against the laser's: heavier, so it reads across the miner's lit body.</summary>
        private const float GlowWidth = 1.5f;

        /// <summary>The flame's colour: the projection, faint, so it reads as exhaust and not as hull.</summary>
        private static readonly Color FlameColour = new(ShellPalette.Projection, 0.7f);

        /// <summary>
        /// Whether this layer draws the cargo marks, over the actors, and not the flame, laser and
        /// spall, under them. Both layers are handed one set of readings (<see cref="Follow"/>).
        /// </summary>
        public bool Cargo { get; init; }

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

        /// <summary>Whether the collector's mouth glows, while it gathers.</summary>
        public bool Glow { get; set; }

        /// <summary>Whether a load rides lit inside the cone, on the way home.</summary>
        public bool Load { get; set; }

        /// <summary>Where the unloading pulse is, on its way from the mouth into the craft.</summary>
        public Vector2? Pulse { get; set; }

        /// <summary>The flame's three corners and its halo's, reused: the flame redraws every frame it burns.</summary>
        private readonly Vector2[] _flame = new Vector2[3];
        private readonly Vector2[] _halo = new Vector2[3];

        /// <summary>Takes <paramref name="under"/>'s readings, so the two layers draw one moment.</summary>
        public void Follow(Marks under)
        {
            Side = under.Side;
            PixelScale = under.PixelScale;
            Centre = under.Centre;
            Heading = under.Heading;
            Glow = under.Glow;
            Load = under.Load;
            Pulse = under.Pulse;
        }

        public override void _Draw()
        {
            var unit = Side * PixelScale / 1000f;
            var width = Mathf.Max(1f, Side * PixelScale / 16f);

            if (Cargo)
            {
                DrawCargo(unit, width);
                return;
            }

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

        private void DrawCargo(float unit, float width)
        {
            if (Glow)
            {
                // A lit arc across the cone's open end, bowed outward, over a halo three times as wide.
                var radius = MouthArc * unit;
                var centre = Point(NoseReachPermille - MouthArc, 0, unit);
                var sweep = Mathf.DegToRad(MouthSweepDegrees);
                var lit = width * GlowWidth;
                DrawArc(centre, radius, Heading - sweep, Heading + sweep, 12, ShellPalette.ProjectionHalo, lit * LaserArt.HaloWidths, antialiased: true);
                DrawArc(centre, radius, Heading - sweep, Heading + sweep, 12, ShellPalette.Projection, lit, antialiased: true);
            }

            if (Load)
            {
                var load = Point(LoadX, 0, unit);
                DrawCircle(load, LoadRadius * unit * 2f, ShellPalette.ProjectionHalo);
                DrawCircle(load, LoadRadius * unit, ShellPalette.Projection);
            }

            if (Pulse is { } pulse)
            {
                DrawCircle(pulse, LoadRadius * unit * 2f, ShellPalette.ProjectionHalo);
                DrawCircle(pulse, LoadRadius * unit, ShellPalette.Projection);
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
        /// <summary>
        /// One rock: its index in the sidecar's list (its spin), where it stands, its size across, its
        /// texture, and for a worked rock its pieces' textures and its wear at the presented moment.
        /// </summary>
        public sealed class Rock(int index, (int X, int Y) at, int size, Texture2D texture)
        {
            public int Index { get; } = index;

            public (int X, int Y) At { get; } = at;

            public int Size { get; } = size;

            public Texture2D Texture { get; } = texture;

            /// <summary>A half's texture (<see cref="RockPieces.HalfPermille"/> of the rock), for a worked rock.</summary>
            public Texture2D? HalfTexture { get; init; }

            /// <summary>A shard's texture (<see cref="RockPieces.ShardPermille"/> of the rock), for a worked rock.</summary>
            public Texture2D? ShardTexture { get; init; }

            /// <summary>The pieces drawn in its place while it is split or in shards, else null.</summary>
            public IReadOnlyList<RockPieces.Piece>? Pieces { get; set; }

            /// <summary>Whether it has been collected, and is not drawn.</summary>
            public bool Gone { get; set; }
        }

        /// <summary>
        /// A spin index for piece <paramref name="number"/> of rock <paramref name="index"/>, apart from
        /// every rock's own, so two pieces and their rock never turn as one.
        /// </summary>
        private static int PieceSpin(int index, int number) => 1000 + (index * 8) + number;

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
                if (rock.Gone)
                {
                    continue;
                }

                if (rock.Pieces is { } pieces)
                {
                    // Halves and shards are told apart by their size, which is all that differs.
                    var shards = pieces.Count > 2;
                    var texture = (shards ? rock.ShardTexture : rock.HalfTexture) ?? rock.Texture;

                    foreach (var piece in pieces)
                    {
                        DrawRock(texture, piece.At.X, piece.At.Y, piece.Size, PieceSpin(rock.Index, piece.Number), scale);
                    }

                    continue;
                }

                DrawRock(rock.Texture, rock.At.X, rock.At.Y, rock.Size, rock.Index, scale);
            }

            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        /// <summary>A pebble of <paramref name="size"/> scene units centred at (<paramref name="x"/>, <paramref name="y"/>), turned by spin <paramref name="spin"/>.</summary>
        private void DrawRock(Texture2D texture, float x, float y, float size, int spin, float scale)
        {
            var side = size * scale;
            DrawSetTransform(new Vector2(Fit.OffsetX + (x * scale), Fit.OffsetY + (y * scale)), (float)RockSpin.Angle(spin, SpinMs), Vector2.One);
            DrawTextureRect(texture, new Rect2(-side / 2, -side / 2, side, side), tile: false);
        }
    }

    /// <summary>
    /// The drone's sight: a faint wash over the stretch of corridor it sees, dashed at its two edges,
    /// and a bracket on the floor between them, so the audience sees the bot caught standing in it on
    /// a spotted trip and waiting outside it on the uploaded mission. Drawn rather than authored, because it
    /// moves with the drone and turns the fault colour with the alarm.
    /// </summary>
    private sealed partial class Sight : Control
    {
        private const float FillAlpha = 0.10f, EdgeAlpha = 0.55f, Dash = 6f;

        public Rect2 Area { get; set; }

        public Color Colour { get; set; } = ShellPalette.StateWarn;

        public float Width { get; set; } = 1f;

        public override void _Draw()
        {
            if (Area.Size.X <= 0f)
            {
                return;
            }

            DrawRect(Area, new Color(Colour, FillAlpha));

            var edge = new Color(Colour, EdgeAlpha);
            var (left, right) = (Area.Position.X, Area.End.X);
            DrawDashedLine(new Vector2(left, Area.Position.Y), new Vector2(left, Area.End.Y), edge, Width, Dash * Width);
            DrawDashedLine(new Vector2(right, Area.Position.Y), new Vector2(right, Area.End.Y), edge, Width, Dash * Width);

            // The floor bracket: the stretch the drone sees, with its ends turned up.
            var floor = Area.End.Y;
            var tick = Mathf.Min(Area.Size.Y * 0.25f, 8f * Width);
            DrawPolyline(new[]
            {
                new Vector2(left, floor - tick), new Vector2(left, floor), new Vector2(right, floor), new Vector2(right, floor - tick),
            }, edge, Width, antialiased: true);
        }
    }

    /// <summary>
    /// The craft's station: a lit arc turning on its ring while the station waits for the craft or
    /// fades behind it, the ripple of a shift, and the six emitters pulsing one after another round
    /// the hull, all lit at once during a shift (rift mining animation spec, Decisions 7 and 8). Drawn
    /// rather than authored, because each is a state of the trip and of frame time, not of the drawing.
    /// </summary>
    private sealed partial class Station : Control
    {
        /// <summary>How far round the ring the arc reaches.</summary>
        private const float ArcSweep = 1.2f;

        public Vector2 Centre { get; set; }

        public float Radius { get; set; }

        public float Width { get; set; } = 1f;

        public float ArcAngle { get; set; }

        public float ArcAlpha { get; set; }

        /// <summary>The shift's ripple, its radius in pixels and its strength, or null with no shift.</summary>
        public (float Radius, float Alpha)? Ripple { get; set; }

        public List<Vector2> Emitters { get; } = new();

        public float EmitterRadius { get; set; }

        /// <summary>How lit the emitters may be at all, with the hull's fade.</summary>
        public float EmitterAlpha { get; set; }

        /// <summary>Where the pulse is round the emitters, from 0 up to their count.</summary>
        public float Lap { get; set; }

        public bool AllLit { get; set; }

        public override void _Draw()
        {
            var c = ShellPalette.Projection;
            var halo = ShellPalette.ProjectionHalo;

            if (ArcAlpha > 0f && Radius > 0f)
            {
                DrawArc(Centre, Radius, ArcAngle, ArcAngle + ArcSweep, 24, new Color(halo, halo.A * ArcAlpha), Width * LaserArt.HaloWidths, antialiased: true);
                DrawArc(Centre, Radius, ArcAngle, ArcAngle + ArcSweep, 24, new Color(c, c.A * ArcAlpha), Width, antialiased: true);
            }

            if (Ripple is { } ripple && ripple.Radius > 0f)
            {
                DrawArc(Centre, ripple.Radius, 0f, Mathf.Tau, 64, new Color(halo, halo.A * ripple.Alpha), Width * LaserArt.HaloWidths, antialiased: true);
                DrawArc(Centre, ripple.Radius, 0f, Mathf.Tau, 64, new Color(c, c.A * ripple.Alpha), Width, antialiased: true);
            }

            if (EmitterAlpha <= 0f || EmitterRadius <= 0f)
            {
                return;
            }

            for (var i = 0; i < Emitters.Count; i++)
            {
                // The pulse's distance from emitter i, the short way round the six.
                var gap = Mathf.Abs(Lap - i);
                gap = Mathf.Min(gap, Emitters.Count - gap);
                var lit = (AllLit ? 1f : Mathf.Max(0f, 1f - (gap / 1.2f))) * EmitterAlpha;

                if (lit > 0f)
                {
                    DrawCircle(Emitters[i], EmitterRadius * 1.8f, new Color(halo, halo.A * lit));
                    DrawCircle(Emitters[i], EmitterRadius * 0.8f, new Color(c, c.A * lit));
                }
            }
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
    /// The Record step's viewfinder: four lit corner brackets around its rect, and over its top left
    /// corner a lamp at <see cref="LampPermille"/> of full strength beside the word REC. Drawn in the
    /// projection colour, because it is the bot's own sight and not a fault.
    /// <para>
    /// The word and the heavier stroke came from the demo's first review as a publisher would see it:
    /// two thin brackets beside the bot were the whole of the moment the trip was sent for, and read
    /// as part of the corridor's drawing. A card's bot is too small for a word
    /// (<see cref="WordedSidePx"/>), so there it keeps the brackets and the lamp alone.
    /// </para>
    /// </summary>
    private sealed partial class RecordMark : Control
    {
        /// <summary>How far past its subject the frame stands on each side, as a share of the subject's size.</summary>
        public const float SubjectGrow = 0.2f;

        /// <summary>The least a bot may measure on screen, in pixels, for the frame to carry its word.</summary>
        public const float WordedSidePx = 40f;

        private const float LineWidth = 3f;
        private const string Word = "REC";

        /// <summary>How bright the lamp is, 0 to 1000, read off the step's progress.</summary>
        public int LampPermille { get; set; } = 1000;

        /// <summary>Whether the frame says REC beside its lamp: false where the scene is drawn too small to read it.</summary>
        public bool Worded { get; set; } = true;

        public override void _Draw()
        {
            var arm = Mathf.Min(Size.X, Size.Y) / 4f;
            var w = Size.X;
            var h = Size.Y;
            var colour = ShellPalette.Projection;

            DrawPolyline(new[] { new Vector2(0, arm), Vector2.Zero, new Vector2(arm, 0) }, colour, LineWidth, antialiased: true);
            DrawPolyline(new[] { new Vector2(w - arm, 0), new Vector2(w, 0), new Vector2(w, arm) }, colour, LineWidth, antialiased: true);
            DrawPolyline(new[] { new Vector2(w, h - arm), new Vector2(w, h), new Vector2(w - arm, h) }, colour, LineWidth, antialiased: true);
            DrawPolyline(new[] { new Vector2(arm, h), new Vector2(0, h), new Vector2(0, h - arm) }, colour, LineWidth, antialiased: true);

            var lamp = new Color(colour, colour.A * LampPermille / 1000f);

            if (!Worded)
            {
                DrawCircle(new Vector2(arm * 0.9f, arm * 0.9f), Mathf.Max(2f, arm / 4f), lamp);
                return;
            }

            // The lamp and the word sit on the frame's top edge, outside it, so they never cover
            // whoever the frame holds.
            var font = GetThemeDefaultFont();
            var size = ShellPalette.FontMicro;
            var radius = size / 3f;
            var baseline = -ShellPalette.SpaceSm;
            DrawCircle(new Vector2(radius, baseline - radius), radius, lamp);
            DrawString(font, new Vector2((radius * 2f) + ShellPalette.SpaceSm, baseline), Word, HorizontalAlignment.Left, -1, size, colour);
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
