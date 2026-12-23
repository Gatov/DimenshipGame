using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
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
/// dust, plume, cargo marks, cargo bar and locator. A one-bot trip builds no further glyph, so it draws
/// exactly the nodes it drew before crews. A miner from a bay past the first is drawn smaller, dimmer and behind.
/// </para>
/// <para>
/// <b>The scene traces itself on as it is bound</b> (publisher demo plan 6), over
/// <see cref="SceneTraceMs"/> of frame time, and the actors stand hidden until it is whole. It runs on
/// the frame's own delta and not on ticks, so a paused trip still shows its scene drawn in, where a
/// trace waiting on a tick would never finish. A card has no use for the flourish and sets
/// <see cref="Traced"/> false, which shows the scene whole at once.
/// </para>
/// <para>
/// <b>Two clocks</b> (seeded rock field spec, Decision 10). What the trip does is drawn from its moment: where the miners
/// are, what is left of a rock, and every speck of dust, puff and thruster jet, so a pause holds them and a scrub draws
/// them right in either direction. What only decorates runs on frame time while the scene is <see cref="Live"/>: the
/// rocks' and the drive's turning, the laser's shimmer, and the scan ring of an arrival (<see cref="FieldReveal"/>).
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
    /// dust goes in. A share and not a length, so the marks follow the glyph if it is redrawn at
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

    /// <summary>
    /// The size and the strength of a miner from a bay past the first, in permille: each bay flies at its own depth, which is
    /// why two miners may cross (seeded rock field spec, Decision 5), and drawn alike they would be seen to collide.
    /// </summary>
    private const int DeepSizePermille = 820, DeepStrengthPermille = 720;

    /// <summary>
    /// A weight's letters in scene units, and the least and the most pixels they are drawn at. Under the least every reading
    /// is left off, the cargo bars with them, because a smear of a number is worse than none.
    /// </summary>
    private const float WeightSize = 6.5f;

    private const int LeastWeightPx = 9, MostWeightPx = ShellPalette.FontBriefing;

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

    /// <summary>The plume, the thruster puffs, the laser and the dust, under the actors.</summary>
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

    private readonly AlarmRing _ring;

    /// <summary>Stands in for the bot when its glyph would be smaller than <see cref="LocatorPx"/>.</summary>
    private readonly Locator _locator;

    /// <summary>Whether the bot is drawn as the locator at the current scale, set by <see cref="Layout"/>.</summary>
    private bool _locating;

    /// <summary>The trip's own rocks, what is left hanging of those that are gone, and the scan ring, under the craft (seeded rock field spec, Decision 10).</summary>
    private readonly RockField _rocks;

    /// <summary>How far the bound trip's field has come into sight, which is all of it unless its arrival is being watched.</summary>
    private readonly FieldReveal _reveal = new();

    /// <summary>The rocks' fade last set, by the trace and by the reveal, in permille, so an unchanged one is not set again.</summary>
    private (int Traced, int Revealed) _rockShown = (-1, -1);

    /// <summary>How far the farthest rock is from the craft, in scene units, which is how far the scan ring goes.</summary>
    private float _farthest;

    /// <summary>The weight under each rock and the cargo bar over each miner, over everything else.</summary>
    private readonly Readings _readings;

    /// <summary>What each miner's cargo bar is drawn from, by lane, set as the miner is stood (<see cref="Mark"/>).</summary>
    private LaneReading[] _lanes = new LaneReading[1];

    /// <summary>See <see cref="Covered"/>.</summary>
    private (float Top, float Bottom) _covered;

    /// <summary>
    /// Frame milliseconds the rocks have turned for since <see cref="Bind"/>, the sum of
    /// <see cref="FrameClock.StepMs"/>: frame time and never the trip's clock, which would spin them
    /// five times faster at ×5 (<see cref="RockSpin"/>). It restarts on a bind, which traces the scene
    /// on again, so the jump is never seen.
    /// </summary>
    private long _spinMs;

    private StratumDefinition? _site;
    private MissionTimeline? _timeline;

    /// <summary>
    /// The bound trip's run at a rock field, whose rocks these are and which says what is left of each at a moment
    /// (<see cref="FieldRun.Left"/>) and what each miner has aboard; null for a scene with no trip, at a timed site, and
    /// until the craft arrives (<see cref="Reveal"/>).
    /// </summary>
    private FieldRun? _run;

    /// <summary>The seed the bound trip's field was grown from, which its rocks' looks are read from (<see cref="RockLook.Index"/>).</summary>
    private ulong _fieldSeed;

    /// <summary>The rock actor on each place, for the laser and the dust to find its outline.</summary>
    private readonly Dictionary<string, Rock> _rockOn = new();

    /// <summary>How far into its work the presented moment is, in milli-ticks (<see cref="MissionTimeline.WorkAt"/>).</summary>
    private long _workMilliTick;

    /// <summary>
    /// The milli-tick the rocks were last worn at, or -1 for rocks just laid out whole. The feed's camera stands the actors
    /// again on frames whose moment has not moved, and most frames are of a phase in which nothing is cut.
    /// </summary>
    private long _wornMilliTick = -1;

    private SceneArt? _art;

    /// <summary>
    /// The one lookup every place is read through: the bound trip's own places over the scene's
    /// (<see cref="MissionTimeline.PlacesOver"/>), built at <see cref="Bind"/> with <see cref="_art"/>, and again at
    /// <see cref="Reveal"/>, and read only while that is set. Reading the sidecar beside it would stand a trip's rock where the scene's was.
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
        var glow = ProjectionGlow.Create();

        // Sized by Layout to exactly the rect the actors' fit is worked out against, so a point of
        // the sidecar is the same point of the drawing.
        _scene = new LaserArt { MouseFilter = MouseFilterEnum.Ignore };
        _scene.ProblemFound += CheckScene;
        AddChild(_scene);

        // Over the scene's art and under everything that moves through the belt.
        _rocks = new RockField { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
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

        _readings = new Readings(_rocks) { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        AddChild(_readings);
    }

    /// <summary>
    /// Whether <see cref="Bind"/> traces the scene on over <see cref="SceneTraceMs"/> (the demo's
    /// panel) or shows it whole at once with the actors standing (a card, which opens on a trip
    /// already under way and has no beat to flourish on). Read at <see cref="Bind"/>, so it is set
    /// before one: flipping it mid-trace would leave a half-drawn scene with no one to finish it.
    /// </summary>
    public bool Traced { get; set; } = true;

    /// <summary>
    /// Whether this is a feed, drawn every frame, and not a still. A feed's rocks turn (<see cref="RockSpin"/>) and its
    /// craft's drive with them, its cuts have dust and its turns puffs, it reads out weights and cargo, and an arrival is
    /// scanned; a card has none of them, because a card is calm and is a still (mission monitor spec, Decision 4). Reduce
    /// motion holds what runs on frame time, read each frame so a change in settings applies at once.
    /// </summary>
    public bool Live { get; set; }

    /// <summary>
    /// How much of this control's top and bottom its host lays strips over, in pixels: a rock's weight or a miner's cargo
    /// bar that would fall under one is drawn on the other side of it.
    /// </summary>
    public (float Top, float Bottom) Covered
    {
        get => _covered;
        set
        {
            if (value != _covered)
            {
                _covered = value;
                Read();
            }
        }
    }

    /// <summary>
    /// Why the scene cannot be drawn, worded by site file and artwork name, or null while it can.
    /// Cleared by each <see cref="Bind"/> and set by whatever finds one after it: the bind itself (a sidecar that will not
    /// load, a place the timeline visits that it does not place), a layout later <see cref="LaserArt"/>
    /// (artwork that is missing or will not rasterise), or <see cref="Reveal"/>, when the field the craft finds sends a
    /// miner somewhere nothing places.
    /// </summary>
    public string? Problem { get; private set; }

    /// <summary>Raised when <see cref="Problem"/> is set, whether inside <see cref="Bind"/> or long after it.</summary>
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
    /// The rock the first miner is cutting, in canvas units, or null while it cuts none. A following viewer keeps it in view
    /// beside <see cref="Interest"/>: a miner works 20 metres off its rock, a quarter of the Rift's window, so a camera
    /// that minded the miner alone could stand with the rock it cuts under the header.
    /// </summary>
    public (int X, int Y)? Worked =>
        _art is not null && _pose is { Doing: TimelineEventKind.Cut, BotFacing: { } facing } ? _places[facing.Toward] : null;

    /// <summary>
    /// Lays the scene out for one trip to <paramref name="site"/>, acted out by
    /// <paramref name="timeline"/>. Called once per trip and never per frame, because only here
    /// does the scene change, and checking a scene's places against a timeline every frame would
    /// be the same answer sixty times a second.
    /// </summary>
    /// <param name="mission">
    /// The trip, whose field's rocks are drawn, or null for a scene bound with no trip (the launch screen's previews of a
    /// site): a field is a trip's, so a site with nobody there yet has no rocks to show. A trip whose craft has not arrived
    /// has none to show either, and takes them later (<see cref="Reveal"/>).
    /// </param>
    public void Bind(StratumDefinition site, MissionTimeline timeline, MissionState? mission)
    {
        _site = site;
        Problem = null;
        Take(timeline, mission);

        // Nothing stands on the new scene until the first moment is presented, so the last trip's
        // actors are not left where its pose put them.
        _pose = null;
        _presented = null;
        _workMilliTick = 0;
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
            SetProcess(Live);
        }

        Layout();
        CheckScene();
    }

    /// <summary>
    /// Gives the bound trip its field once <paramref name="mission"/> carries one, which is when its craft arrives (seeded
    /// rock field spec, Decision 9): its rocks, its lanes and its places, taken where the scene stands. The trace, the
    /// presented pose, the crop and what turns are left alone, because the trip is the one already on screen: bound again,
    /// the scene would be drawn from nothing and the camera cut to the dock at the very moment there is something to see.
    /// Nothing happens for a trip that has its run, or none yet, so a host may call it with every snapshot.
    /// </summary>
    public void Reveal(MissionState mission)
    {
        if (_run is not null || _art is null || _site is null
            || mission.Run is not { } run || DemoTimelines.For(_site.Id, run) is not { } timeline)
        {
            return;
        }

        if (MissingPlace(_site.Id, _art, timeline) is { } missing)
        {
            FallBack(missing);
            return;
        }

        Take(timeline, mission);
        _places = timeline.PlacesOver(_art.Places);
        Layout();
    }

    /// <summary>Takes the trip's timeline and run, and the actors they call for, which the next <see cref="Layout"/> sizes.</summary>
    private void Take(MissionTimeline timeline, MissionState? mission)
    {
        _timeline = timeline;
        _run = mission?.Run;
        _fieldSeed = mission?.FieldSeed ?? 0;

        // The glyph is the timeline's (a walker at the corridor, the funnel drone at the rift), and
        // Layout rasterises it under its own name, which is its cache key, at its own size.
        _bot = _bot with { Name = timeline.BotGlyph, Canvas = MissionGlyphs.Side(timeline.BotGlyph) };
        SetCrew(timeline.FurtherLanes?.Count ?? 0, timeline.BotGlyph);
        _bot = _bot with { SizePermille = Deep(0) ? DeepSizePermille : 1000 };

        for (var i = 0; i < _crew.Count; i++)
        {
            var deep = Deep(i + 1);
            _crew[i] = _crew[i] with { Actor = _crew[i].Actor with { SizePermille = deep ? DeepSizePermille : 1000 } };
            Tint(_crew[i].Glow, _crew[i].Actor.Rect, deep ? DeepStrengthPermille : 1000, -1);
        }

        _lanes = new LaneReading[_crew.Count + 1];
        _actors = new[] { _patrol, _craft, _drive, _bot, _cleaner }.Concat(_crew.Select(c => c.Actor)).ToArray();
    }

    /// <summary>
    /// Whether lane <paramref name="lane"/>'s miner flies behind: any from a bay past the first, by the bay and not by the
    /// lane, so that a miner sent alone from bay 2 is drawn as it would be beside another.
    /// </summary>
    private bool Deep(int lane) => _run is { } run && lane < run.Bays.Count && run.Bays[lane] > 1;

    /// <summary>
    /// Holds <paramref name="further"/> lanes past the first, each a glyph named
    /// <paramref name="glyph"/> (every lane shares the timeline's one) with its marks, cargo marks and
    /// locator. Nodes are added or freed only when the count changes, so binding trip after trip of
    /// one crew builds nothing, and a one-bot trip after a crew's frees what the crew had.
    /// <para>
    /// A further miner is drawn under the first, at its own depth behind it, its marks under every actor and its cargo marks
    /// straight over its own glyph, so a plume never covers a hull and the nearer miner covers all of the farther. Its glyph
    /// has a projection material of its own, whose tint carries how dim it is. The ring stays over them all: it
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
            var (over, overMarks) = _crew.Count == 0 ? (_bot, _marks) : (_crew[^1].Actor, _crew[^1].Marks);

            var marks = new Marks { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
            AddChild(marks);
            MoveChild(marks, overMarks.GetIndex());

            var glow = ProjectionGlow.Create();
            var actor = new Actor(glyph, Projected(glow), MissionGlyphs.Side(glyph));
            AddChild(actor.Rect);
            MoveChild(actor.Rect, over.Rect.GetIndex());

            var cargo = new Marks { MouseFilter = MouseFilterEnum.Ignore, Visible = false, Cargo = true };
            AddChild(cargo);
            MoveChild(cargo, over.Rect.GetIndex());

            var locator = new Locator { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
            AddChild(locator);
            MoveChild(locator, _locator.GetIndex());

            _crew.Add(new CrewLane(actor, glow, marks, cargo, locator));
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

        if (Live)
        {
            _reveal.Step(_presented is { FieldSeen: true }, step, Settings.Current.Graphics.ReduceMotion);
            Fade();
        }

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
        else if (Live && !Settings.Current.Graphics.ReduceMotion)
        {
            // The rocks turn, the drive turns, the emitters pulse and a laser shimmers, all on frame time, which keeps
            // running while the vessel is paused (rift mining animation spec, Decisions 6 and 8).
            _spinMs += step;
            _driveAngle = (_driveAngle + (Mathf.Tau * step * DriveRate(_pose?.Craft))) % Mathf.Tau;
            _rocks.SpinMs = _spinMs;
            _rocks.QueueRedraw();
            _marks.Shimmer(_spinMs);

            foreach (var lane in _crew)
            {
                lane.Marks.Shimmer(_spinMs);
            }

            Alive();
        }

        // Nothing is left to do until the next Bind, which switches processing back on, unless
        // something turns.
        if (_sceneWhole && !Live)
        {
            SetProcess(false);
        }
    }

    /// <summary>
    /// The rocks' share of the trace's last <see cref="RockFadeMs"/>: hidden before it, whole once the
    /// scene is, so they arrive with the station and the actors stand on a belt already there. Each is then as strong as the
    /// scan ring has left it (<see cref="FieldReveal.Shown"/>). None is drawn at a moment
    /// before the craft arrives (<see cref="TripMoment.FieldSeen"/>), a replay's included, whose rocks are laid out from its
    /// launch.
    /// </summary>
    private void Fade()
    {
        var traced = _sceneWhole ? 1000 : ShellMath.Permille(Math.Max(0, _traceMs - (SceneTraceMs - RockFadeMs)), RockFadeMs);
        var seen = traced > 0 && _rocks.Rocks.Count > 0 && _presented is { FieldSeen: true };
        var shown = (traced, _reveal.Permille);

        // Called every frame a moment is presented; nothing is set until something changes.
        if (shown == _rockShown && seen == _rocks.Visible)
        {
            return;
        }

        _rockShown = shown;
        _rocks.Visible = seen;

        foreach (var rock in _rocks.Rocks)
        {
            rock.Shown = _reveal.Shown(rock.Away, _farthest) * traced / 1000f;
        }

        _rocks.Ring = Live && shown.Permille is > 0 and < 1000 ? (_reveal.Radius(_farthest), _reveal.RingAlpha) : null;
        _rocks.QueueRedraw();
        _readings.QueueRedraw();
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
            Present(moment, CraftShift.Of(moment));
        }
    }

    /// <summary>
    /// Draws <paramref name="moment"/> with the craft at <paramref name="craft"/>: the feed's, whose shift is read from real time and not from the moment it draws
    /// (<see cref="CraftShift.At"/>), which is what lets a shift last 1.2 real seconds whatever the transit's length.
    /// </summary>
    public void Present(TripMoment moment, CraftShift craft, int phaseSubPermille = 0)
    {
        if (_timeline is null
            || (moment == _presented && phaseSubPermille == _presentedSub && _pose?.Craft == craft))
        {
            return;
        }

        _workMilliTick = _timeline.WorkAt(moment, phaseSubPermille);
        _rocks.SinceArrival = _timeline.SinceArrival(moment, _site?.TransitTicks ?? 0, phaseSubPermille) / 1000f;

        // A still, a scene just bound and a scrub that landed past the arrival come to a field that was found already;
        // only a trip watched up to its arrival has one to scan.
        if (!Live || _presented is null || (moment.FieldSeen && !_presented.FieldSeen && !FieldReveal.IsWatched(_workMilliTick)))
        {
            _reveal.Bind(moment.FieldSeen);
        }

        _presented = moment;
        _presentedSub = phaseSubPermille;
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
        _readings.Visible = false;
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
        _readings.Position = Vector2.Zero;
        _readings.Size = Size;
        LayOutRocks();

        if (_art is null)
        {
            return;
        }

        foreach (var actor in _actors)
        {
            var scale = StageGeometry.Scale(_fit.ScalePermille, actor.SizePermille);
            var actorSize = StageGeometry.Scale(actor.Canvas, scale);
            actor.Rect.Size = new Vector2(actorSize, actorSize);
            actor.Rect.Texture = MissionArtLibrary.Glyph(actor.Name) is { } svg
                ? SvgRaster.Rasterise($"glyph:{actor.Name}", svg, scale)
                : null;
        }

        // The ring circles the bot, so it is the bot's size and not the craft's.
        var botPx = StageGeometry.Scale(_bot.Canvas, StageGeometry.Scale(_fit.ScalePermille, _bot.SizePermille));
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
    /// The trip's rocks at the current fit: where each stands, its drawing, and when it goes. A rock whose pebble will not
    /// load is left out, which costs that rock and not the scene.
    /// <para>
    /// A rock is drawn as lines and not from a texture (<see cref="RockField"/>), so there is nothing to rasterise here: the
    /// textures of a field, one a pebble and a size, were made in the frame its craft arrived, which held that frame up.
    /// </para>
    /// </summary>
    private void LayOutRocks()
    {
        _rocks.Rocks.Clear();
        _rockOn.Clear();
        _rocks.Fit = _fit;
        _rocks.SpinMs = _spinMs;
        _rocks.Dusty = Live;
        _farthest = 0f;

        if (_art is null)
        {
            return;
        }

        var craft = _places[SceneArtSerializer.Landing];
        _rocks.Craft = new Vector2(craft.X, craft.Y);

        for (var number = 1; number <= (_run?.Rocks.Count ?? 0); number++)
        {
            var index = RockLook.Index(_fieldSeed, number);

            if (MissionArtLibrary.Rock(RockLook.Shape(index)) is not { } drawing)
            {
                continue;
            }

            var place = DemoTimelines.RockPlace(number);
            var at = new Vector2(_places[place].X, _places[place].Y);
            var whole = RockLook.Radius(_run!.Rocks[number - 1].Load);
            var rock = new Rock(number, index, at, drawing, whole, at.DistanceTo(_rocks.Craft), _run.GoneAt(number)) { Radius = whole };
            _farthest = Math.Max(_farthest, rock.Away);
            _rocks.Rocks.Add(rock);
            _rockOn[place] = rock;
        }

        _rockShown = (-1, -1);
        Fade();
        _wornMilliTick = -1;
        Wear();
        _rocks.QueueRedraw();
    }

    /// <summary>
    /// Draws each rock at the size of what is left of it at the presented moment, and one with nothing left not at all.
    /// Nothing is done while that moment of the work stands (<see cref="_wornMilliTick"/>).
    /// </summary>
    private void Wear()
    {
        if (_run is null || _wornMilliTick == _workMilliTick)
        {
            return;
        }

        _wornMilliTick = _workMilliTick;

        foreach (var rock in _rocks.Rocks)
        {
            rock.Radius = RockLook.Radius(_run.Left(rock.Number, _workMilliTick));

            // The weight is the last whole tick's, as the header's kilograms are (MissionProgress), so the two add up and a
            // number that is falling can be read; the text is made again only when it changes.
            var left = _run.Left(rock.Number, _workMilliTick / 1000 * 1000);
            if (Live && left != rock.WeightOf)
            {
                rock.WeightOf = left;
                rock.Weight = Labels.ShortQuantity(_run.Item, left);
                rock.WeightWidth = null;
            }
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

        // Before the scene is whole as well: the rocks fade in with it, and a feed opened on a half-done trip would show
        // them uncut and then snap them to their size.
        Wear();

        // The actors wait for the scene to be drawn: a craft standing on a half-traced pad would
        // show the panel ahead of its own picture.
        if (!_sceneWhole)
        {
            HideActors();
            Fade();
            return;
        }

        Fade();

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
        Mark(0, _marks, _cargo, _bot, _pose.Bot, _pose.Doing, _pose.BotFacing, heading);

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
                Mark(i + 1, lane.Marks, lane.Cargo, lane.Actor, member?.Where, member?.Doing, member?.Facing, turned);
            }
        }

        Read();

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
        var shimmer = _hidden > 0 && Live && !Settings.Current.Graphics.ReduceMotion
            ? (int)(CloakShimmerPermille * Math.Sin(Mathf.Tau * (_spinMs % CloakShimmerMs) / CloakShimmerMs))
            : 0;
        var strength = 1000 - ((1000 - CloakedPermille) * _hidden / 1000) + (shimmer * _hidden / 1000);
        _botShown = Tint(_botGlow, _bot.Rect, Math.Clamp(strength, 0, 1000) * (Deep(0) ? DeepStrengthPermille : 1000) / 1000, _botShown);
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
    /// Hands <paramref name="marks"/> and <paramref name="cargo"/> what the miner of lane <paramref name="lane"/>
    /// (<paramref name="actor"/>, standing on <paramref name="where"/>) is doing: a
    /// plume while it burns, a puff while it turns, the laser and the dust while it cuts, and the cargo's
    /// glow, load and pulse, and notes what its cargo bar reads. Every mark is worked out from that bot's pose, its run and
    /// the scene's places, so it is the moment's and never a frame's, and called once per lane, because each miner cuts at a
    /// rock and a rate of its own.
    /// </summary>
    private void Mark(
        int lane, Marks marks, Marks cargo, Actor actor, Leg? where, TimelineEventKind? doing, Facing? toward, double? facingAngle)
    {
        marks.Visible = actor.Rect.Visible && facingAngle is not null;
        cargo.Visible = marks.Visible;
        _lanes[lane] = default;

        if (!marks.Visible || _art is null || where is not { } leg || toward is not { } facing)
        {
            return;
        }

        var heading = facingAngle!.Value;
        var at = AtExact(leg);
        var direction = new Vector2(Mathf.Cos((float)heading), Mathf.Sin((float)heading));
        var mouth = at + (direction * actor.Side * NoseReachPermille / 1000f);
        var carried = _run is { } run && lane < run.Bots.Count ? run.Carried(lane, _workMilliTick) : 0;

        marks.Origin = Stage(0f, 0f);
        marks.PixelScale = _fit.ScalePermille / 1000f;
        marks.Side = actor.Side;
        marks.Strength = Deep(lane) ? DeepStrengthPermille / 1000f : 1f;
        marks.Dusty = Live;
        marks.Centre = Stage(at);
        marks.Heading = (float)heading;
        marks.Burning = facing.Burning;
        marks.FlamePermille = _presented is { } burning ? StageMarks.FlamePermille(burning.PhasePermille) : 1000;
        marks.Turning = facing.TurningFrom is not null;
        marks.TurnPermille = facing.TurnPermille;
        marks.Cut = null;
        marks.Load = false;
        marks.Pulse = null;

        // Another miner may be taking the rock too, so it can be gone while this one is still drawn at it.
        if (doing == TimelineEventKind.Cut && _run is { } flown && _rockOn.TryGetValue(facing.Toward, out var rock) && rock.Radius > 0)
        {
            var ticks = (_workMilliTick - (flown.LegAt(lane, _workMilliTick).Start * 1000)) / 1000f;
            marks.Cut = new Cutting((rock.At.X, rock.At.Y), rock.Radius, (mouth.X, mouth.Y), ticks, lane);
        }
        else if (doing == TimelineEventKind.Fly && carried > 0)
        {
            // What was collected rides lit inside the cone: home, or on to the next rock while there is room for more.
            marks.Load = true;
        }
        else if (doing == TimelineEventKind.Unload && _places.TryGetValue(facing.Toward, out var craft))
        {
            // The load goes into the craft as one pulse, as the feed's cargo bar steps up.
            marks.Pulse = Stage(mouth).Lerp(Stage(craft.X, craft.Y), leg.Permille / 1000f);
        }

        if (_run is not null)
        {
            _lanes[lane] = new LaneReading(
                Seen: true, Flying: doing == TimelineEventKind.Fly, marks.Cut is { } under ? Stage(under.Rock.X, under.Rock.Y) : null,
                Stage(at), actor.Side * marks.PixelScale,
                Math.Clamp(carried / (float)_run.Carries(lane), 0f, 1f), marks.Strength);
        }

        cargo.Follow(marks);
        marks.QueueRedraw();
        cargo.QueueRedraw();
    }

    /// <summary>
    /// Places the feed's readings (seeded rock field spec, Decision 10): a cargo bar over each miner out of the craft, and
    /// the kilograms left under each rock. Two miners at one rock stand a bot's width apart, so the usual place of a reading
    /// is often another miner's, or the rock's own number is where one hangs its bar; each takes the first of its places
    /// that is clear of them, of the cuts under way and of the host's strips (<see cref="StageMarks.FirstClear"/>), the bars
    /// first, because a rock has four sides to choose from and a miner two. Only miners at rest are kept clear of: one
    /// flying past would have every number it crossed hop aside.
    /// </summary>
    private void Read()
    {
        var scale = _fit.ScalePermille / 1000f;
        var letters = Math.Min(MostWeightPx, Mathf.RoundToInt(WeightSize * scale));
        _readings.Visible = Live && _rocks.Visible && _sceneWhole && letters >= LeastWeightPx;

        if (!_readings.Visible)
        {
            return;
        }

        var (top, bottom) = (_covered.Top, Size.Y - _covered.Bottom);
        Span<StageBox> taken = stackalloc StageBox[3 * _lanes.Length];
        var held = 0;

        foreach (var lane in _lanes)
        {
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

        foreach (var lane in _lanes)
        {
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

            if (StageMarks.FirstClear(places, taken[..held], top, bottom) is >= 0 and var place)
            {
                _readings.Bars.Add((places[place], lane.Fill, lane.Strength));
                taken[held++] = places[place];
            }
        }

        _readings.LetterSize = letters;

        foreach (var rock in _rocks.Rocks)
        {
            rock.WeightAt = null;

            if (rock.Radius <= 0f)
            {
                continue;
            }

            var (width, centre, away) = (_readings.WidthOf(rock), Stage(rock.At), (rock.Whole + 3f) * scale);
            ReadOnlySpan<StageBox> places =
            [
                new(centre.X - (width / 2f), centre.Y + away, width, letters),
                new(centre.X - (width / 2f), centre.Y - away - letters, width, letters),
                new(centre.X + away, centre.Y - (letters / 2f), width, letters),
                new(centre.X - away - width, centre.Y - (letters / 2f), width, letters),
            ];

            if (StageMarks.FirstClear(places, taken[..held], top, bottom) is >= 0 and var place)
            {
                rock.WeightAt = new Vector2(places[place].X, places[place].Y);
            }
        }

        _readings.QueueRedraw();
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
    /// <paramref name="SizePermille"/> is how much of that size it is drawn at, for its depth.
    /// </summary>
    private sealed record Actor(string Name, TextureRect Rect, int Canvas, int SizePermille = 1000)
    {
        /// <summary>The square it is drawn in, in scene units, which its marks are shares of.</summary>
        public float Side => Canvas * SizePermille / 1000f;
    }

    /// <summary>A crew's further miner: its glyph and that glyph's own material, its marks under the actors, its cargo marks over it, and its locator.</summary>
    private sealed record CrewLane(Actor Actor, ShaderMaterial? Glow, Marks Marks, Marks Cargo, Locator Locator);

    /// <summary>
    /// What a miner's cargo bar is drawn from: the centre of the rock it is cutting, if it is, where it is and how large, all
    /// in control pixels, how full, and how strong it is drawn. The default is a miner aboard, which has no bar.
    /// </summary>
    private readonly record struct LaneReading(bool Seen, bool Flying, Vector2? Cutting, Vector2 Centre, float Side, float Fill, float Strength);

    /// <summary>
    /// A cut at one moment, in scene units: the rock's centre and the radius it has left, the miner's mouth, how many ticks
    /// the cut has run, and the miner's lane, which tells its dust from another's.
    /// </summary>
    private readonly record struct Cutting((float X, float Y) Rock, float Radius, (float X, float Y) Mouth, float Ticks, int Lane);

    /// <summary>
    /// What the miner does that is not the glyph: the plume of its burns, the gas of its turns, and the laser, the
    /// collector's field and the dust of a cut. Drawn rather than authored,
    /// because each is a state of the work at a moment and not of the drawing, and drawn under
    /// the actors so a plume trails behind the glyph that leaves it. The dust and the gas are asked for by index as they are
    /// drawn (<see cref="CuttingDust"/>, <see cref="ThrusterPuffs"/>), so a frame of them makes nothing to collect.
    /// </summary>
    private sealed partial class Marks : Control
    {
        /// <summary>
        /// The flame in the miner's own frame, in permille of its side (nose along
        /// +x): it leaves the aft engine, as wide as the engine, and fades out over half a side at
        /// full length. One stroke and not the dashes of the large glyph's plume, which at a
        /// 24-unit miner would be a few dots (rift mining animation spec, Decision 9).
        /// </summary>
        private const int EngineX = -375, EngineWidth = 125, FlameReach = 500;

        /// <summary>
        /// The cargo marks in the miner's own frame, in permille of its side: the collector's mouth and
        /// the radius its glowing arc bows on (the mouth is <see cref="NoseReachPermille"/>), how far either side of the nose the arc sweeps, and where
        /// a load rides inside the cone and how large it is (rift mining animation spec, Decision 9).
        /// </summary>
        private const int MouthArc = 260, LoadX = 230, LoadRadius = 85;

        private const float MouthSweepDegrees = 42f;

        /// <summary>The laser's glow, its core and its hot spot, and a line of the field, in scene units.</summary>
        private const float BeamGlowWidth = 2.4f, BeamWidth = 0.7f, HotSpotRadius = 1.8f, FieldWidth = 0.6f;

        /// <summary>How many straight pieces a line of the field is drawn in.</summary>
        private const int FieldPieces = 10;

        /// <summary>
        /// Whether this layer draws the cargo marks, over the actors, and not the flame, laser and
        /// dust, under them. Both layers are handed one set of readings (<see cref="Follow"/>).
        /// </summary>
        public bool Cargo { get; init; }

        /// <summary>The miner's side in scene units, which every mark is a share of.</summary>
        public float Side { get; set; } = MissionGlyphs.MinerSide;

        /// <summary>How strong the miner is drawn, 0 to 1, and everything it does with it.</summary>
        public float Strength { get; set; } = 1f;

        /// <summary>Whether a cut has its dust and its field and a turn its gas: a feed's, and not a still's.</summary>
        public bool Dusty { get; set; }

        /// <summary>How long the flame is this moment, in permille of its full reach (<see cref="StageMarks.FlamePermille"/>).</summary>
        public int FlamePermille { get; set; } = 1000;

        /// <summary>Where the scene's own origin is, in this control's pixels.</summary>
        public Vector2 Origin { get; set; }

        /// <summary>Stage pixels per scene unit.</summary>
        public float PixelScale { get; set; }

        public Vector2 Centre { get; set; }

        public float Heading { get; set; }

        public bool Burning { get; set; }

        /// <summary>Whether the miner is in one of its flight's three turns, and how far through it.</summary>
        public bool Turning { get; set; }

        public int TurnPermille { get; set; }

        /// <summary>The cut under way, while the collector's mouth glows too; null for a miner that is not cutting.</summary>
        public Cutting? Cut { get; set; }

        /// <summary>Whether a load rides lit inside the cone, on the way home.</summary>
        public bool Load { get; set; }

        /// <summary>Where the unloading pulse is, on its way from the mouth into the craft.</summary>
        public Vector2? Pulse { get; set; }

        /// <summary>Frame milliseconds, which the laser and the field shimmer by.</summary>
        private long _frameMs;

        /// <summary>Takes <paramref name="under"/>'s readings, so the two layers draw one moment.</summary>
        public void Follow(Marks under)
        {
            Side = under.Side;
            Strength = under.Strength;
            PixelScale = under.PixelScale;
            Centre = under.Centre;
            Heading = under.Heading;
            Cut = under.Cut;
            Load = under.Load;
            Pulse = under.Pulse;
        }

        /// <summary>Moves the shimmer on to <paramref name="frameMs"/>, which only a cut in sight has to be drawn again for.</summary>
        public void Shimmer(long frameMs)
        {
            _frameMs = frameMs;

            if (Visible && Cut is not null)
            {
                QueueRedraw();
            }
        }

        public override void _Draw()
        {
            var unit = Side * PixelScale / 1000f;

            if (Cargo)
            {
                DrawCargo(unit, Mathf.Max(1f, Side * PixelScale / 16f));
                return;
            }

            if (Cut is { } cut)
            {
                DrawCut(cut);
            }

            if (Burning)
            {
                DrawPolylineColors(
                    [Point(EngineX, 0, unit), Point(EngineX - (FlameReach * FlamePermille / 1000f), 0, unit)],
                    [Dimmed(ShellPalette.Exhaust), ShellPalette.ExhaustEnd], EngineWidth * unit, antialiased: true);
            }

            for (var i = 0; Dusty && i < ThrusterPuffs.Count; i++)
            {
                if (ThrusterPuffs.At(Turning, TurnPermille, i) is { } puff)
                {
                    var share = 1000f / MissionGlyphs.MinerSide;
                    DrawSpeck(this, puff, Point(puff.X * share, puff.Y * share, unit), PixelScale, Dimmed(ShellPalette.ThrusterGas));
                }
            }
        }

        private void DrawCut(in Cutting cut)
        {
            var ram = StageMarks.Ram(cut.Ticks);

            for (var i = 0; Dusty && i < StageMarks.FieldCurveCount; i++)
            {
                DrawFieldLine(cut, i, Dimmed(ShellPalette.CollectorField, ram * StageMarks.FieldShimmer(i, _frameMs)));
            }

            var from = OnStage(cut.Mouth);
            var to = OnStage(StageMarks.HotSpot(cut.Rock, cut.Radius, cut.Mouth, cut.Ticks, cut.Lane));
            DrawLine(from, to, Dimmed(ShellPalette.CutGlow, ram), BeamGlowWidth * PixelScale, antialiased: true);
            DrawLine(from, to, Dimmed(ShellPalette.CutBeam, ram * StageMarks.BeamShimmer(_frameMs)), Mathf.Max(1f, BeamWidth * PixelScale), antialiased: true);
            DrawCircle(to, HotSpotRadius * PixelScale, Dimmed(ShellPalette.CutSpark, 0.9f * ram), antialiased: true);

            for (var i = 0; Dusty && i < CuttingDust.Count; i++)
            {
                if (CuttingDust.At(i, cut.Lane, cut.Ticks, cut.Rock, cut.Radius, cut.Mouth) is { } speck)
                {
                    // Three specks in ten glow from the cut.
                    var colour = i % 10 < 3 ? ShellPalette.CutSpark : ShellPalette.Projection;
                    DrawSpeck(this, speck, OnStage((speck.X, speck.Y)), PixelScale, Dimmed(colour));
                }
            }
        }

        private void DrawFieldLine(in Cutting cut, int index, Color colour)
        {
            var (from, bend, to) = StageMarks.FieldCurve(index, cut.Rock, cut.Radius, cut.Mouth);
            var (start, middle, end) = (OnStage(from), OnStage(bend), OnStage(to));
            Span<Vector2> points = stackalloc Vector2[FieldPieces + 1];

            for (var i = 0; i <= FieldPieces; i++)
            {
                var t = i / (float)FieldPieces;
                points[i] = start.Lerp(middle, t).Lerp(middle.Lerp(end, t), t);
            }

            DrawPolyline(points, colour, Mathf.Max(1f, FieldWidth * PixelScale), antialiased: true);
        }

        private void DrawCargo(float unit, float width)
        {
            var (light, halo) = (Dimmed(ShellPalette.Projection), Dimmed(ShellPalette.ProjectionHalo));

            if (Cut is not null)
            {
                // A lit arc across the cone's open end, bowed outward, over a halo three times as wide.
                var radius = MouthArc * unit;
                var centre = Point(NoseReachPermille - MouthArc, 0, unit);
                var sweep = Mathf.DegToRad(MouthSweepDegrees);
                DrawArc(centre, radius, Heading - sweep, Heading + sweep, 12, halo, width * LaserArt.HaloWidths, antialiased: true);
                DrawArc(centre, radius, Heading - sweep, Heading + sweep, 12, light, width, antialiased: true);
            }

            if (Load)
            {
                var load = Point(LoadX, 0, unit);
                DrawCircle(load, LoadRadius * unit * 2f, halo);
                DrawCircle(load, LoadRadius * unit, light);
            }

            if (Pulse is { } pulse)
            {
                DrawCircle(pulse, LoadRadius * unit * 2f, halo);
                DrawCircle(pulse, LoadRadius * unit, light);
            }
        }

        private Color Dimmed(Color colour, float alpha = 1f) => new(colour, colour.A * Strength * alpha);

        /// <summary>A point in scene units, in this control's pixels.</summary>
        private Vector2 OnStage((float X, float Y) at) => Origin + (new Vector2(at.X, at.Y) * PixelScale);

        /// <summary>A point of the miner's own frame, in permille of its side, turned to its heading and put on the stage.</summary>
        private Vector2 Point(float x, float y, float unit) => Centre + new Vector2(x * unit, y * unit).Rotated(Heading);
    }

    /// <summary>
    /// Draws one speck of dust or gas on <paramref name="layer"/> at <paramref name="at"/>, at <paramref name="scale"/> pixels
    /// a scene unit. Never under half a pixel in radius: thinner, it falls between two pixels and flickers as it moves.
    /// </summary>
    private static void DrawSpeck(CanvasItem layer, in Speck speck, Vector2 at, float scale, Color colour) =>
        layer.DrawCircle(at, Mathf.Max(0.5f, speck.Radius * scale), new Color(colour, colour.A * speck.Alpha), antialiased: true);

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
    /// A rock is stroked as lines over a dark body, with the glow pass a laser trace has (<see cref="LaserArt"/>), and not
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
        public StageFit Fit { get; set; }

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
            var scale = Fit.ScalePermille / 1000f;

            if (Ring is { } ring)
            {
                var (light, halo) = (ShellPalette.Projection, ShellPalette.ProjectionHalo);
                var width = Mathf.Max(1f, RingWidth * scale);
                DrawArc(OnStage(Craft), ring.Radius * scale, 0f, Mathf.Tau, 128, new Color(halo, halo.A * ring.Alpha), width * LaserArt.HaloWidths, antialiased: true);
                DrawArc(OnStage(Craft), ring.Radius * scale, 0f, Mathf.Tau, 128, new Color(light, light.A * ring.Alpha), width, antialiased: true);
            }

            foreach (var rock in Rocks)
            {
                if (rock.Radius > 0f)
                {
                    DrawRock(rock, scale);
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
            var turned = new Transform2D(new Vector2(cos, sin), new Vector2(-sin, cos), OnStage(rock.At)).ScaledLocal(Vector2.One * rock.Radius * scale);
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
                    DrawSpeck(this, speck, OnStage(new Vector2(speck.X, speck.Y)), scale, ShellPalette.Projection);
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

        private Vector2 OnStage(Vector2 at) => new Vector2(Fit.OffsetX, Fit.OffsetY) + (at * Fit.ScalePermille / 1000f);
    }

    /// <summary>
    /// The feed's readings over the scene: the kilograms left of each rock and a bar of each miner's cargo, which turns the
    /// colour of a thing done when the miner is full. Where each goes is <see cref="Read"/>'s; this writes them, over every
    /// actor, because a number under a miner is no number.
    /// </summary>
    private sealed partial class Readings(RockField field) : Control
    {
        private const float WeightAlpha = 0.85f, TroughAlpha = 0.9f;

        /// <summary>
        /// The dark edge about a weight, in pixels. The scene's own specks and lane of dashes run behind the numbers, and one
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
                        new Color(ShellPalette.TextPrimary, WeightAlpha * rock.Shown));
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
