using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One site's scene with the craft and its bots standing on it where
/// <see cref="StagePose"/> puts them: the stage of a mission animation, lifted out of the demo's
/// old centre panel so the same drawing can be made in the Missions feed and in a square card
/// without two copies of how an actor is placed (mission monitor, Task 3). The centre panel itself
/// is gone (Decision 9): the demo plays its trips in the feed too.
/// <para>
/// It draws and decides nothing, as the panel it came from did. Where an actor stands is the
/// pose's, which is the timeline's; when a moment is drawn is the caller's, who computes the
/// <see cref="TripMoment"/> (<see cref="TripClock"/>) and hands it to <see cref="Present"/>. A scene
/// that read the tick itself would be a second clock, and a replay, whose time is not the vessel's, could
/// not be drawn on it.
/// </para>
/// <para>
/// The scene is a <see cref="LaserArt"/> with its own projection material, and each glyph is drawn through one of its own
/// (<see cref="Actor"/>), whose tint carries how strongly it is drawn: a miner's by its depth, and the craft's hull and its
/// drive as each fades in while it shifts, to <see cref="CraftCopy.Hull"/>'s strength and never to full, since the craft is never wholly there. The rocks, the dust, the lasers and the readings are stroked in their own colours, with no
/// material, because that shader paints everything one tint a node. Every colour is <see cref="ShellPalette"/>'s.
/// </para>
/// <para>
/// <b>A crew draws a miner per lane</b> (launch holoscreen spec, step B): one glyph per lane of
/// <see cref="MissionTimeline.Lanes"/>, built when the timeline is bound, each stood on its own
/// lane of the pose, hidden while that bot is aboard, and given its own laser,
/// dust, plume, cargo marks, cargo bar and locator (<see cref="CrewLane"/>). A one-bot trip builds no further glyph, so it draws
/// exactly the nodes it drew before crews. A miner from a bay past the first is drawn smaller, dimmer and behind.
/// </para>
/// <para>
/// <b>The scene comes up off the projector as it is bound</b> (<c>2027-01-02-scan-reveal-design.md</c>), over
/// <see cref="ScanReveal.Ms"/> of frame time: one row climbs the window, and the artwork and every actor on it are cut by it
/// alike (<see cref="_cut"/>), so a craft is there as the light reaches it. It runs on
/// the frame's own delta and not on ticks, so a paused trip still shows its scene come up, where a
/// scan waiting on a tick would never finish. A card has no use for the flourish and sets
/// <see cref="Traced"/> false, which shows the scene whole at once, as reduce motion does.
/// </para>
/// <para>
/// <b>Two clocks</b> (seeded rock field spec, Decision 10). What the trip does is drawn from its moment: where the miners
/// are, what is left of a rock, and every speck of dust, puff and thruster jet, so a pause holds them and a scrub draws
/// them right in either direction. What only decorates runs on frame time while the scene is <see cref="Live"/>: the
/// rocks' and the drive's turning, the laser's shimmer, the scan ring of an arrival (<see cref="FieldReveal"/>), and the
/// background's dust and stars (<see cref="FieldBackdropLayer"/>).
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
    /// How many pixels across a bot has to be to be drawn close, in lines over a solid body (bots drawn closer spec, Decision 1). Side by side from 12 to 57
    /// pixels, those lines run together under about 30, and the plain silhouette reads better there.
    /// </summary>
    private const int ClosePx = 32;

    /// <summary>
    /// The size and the strength of a miner from a bay past the first, in permille: each bay flies at its own depth, which is
    /// why two miners may cross (seeded rock field spec, Decision 5), and drawn alike they would be seen to collide.
    /// </summary>
    private const int DeepSizePermille = 820, DeepStrengthPermille = 720;

    /// <summary>
    /// A weight's letters in scene units, and the least and the most pixels they are drawn at. In a frame wide enough to hold everybody they are at the least, which can still
    /// be read, and the fewer there is room for (<see cref="StageMarks.PlaceWeights"/>).
    /// </summary>
    private const float WeightSize = 6.5f;

    private const int LeastWeightPx = 9, MostWeightPx = ShellPalette.FontBriefing;

    /// <summary>
    /// The station ring's radius in scene units, where its arc turns and the shift's ripple settles:
    /// the Rift's dashed ring, which the corridor's craft shares (rift mining animation spec, Decision 7).
    /// </summary>
    private const int StationRadius = 78;

    /// <summary>Frame milliseconds for one lap of the station's arc, of the emitters' pulse, and of the drive on station and mid-shift.</summary>
    private const int ArcLapMs = 8000, EmitterLapMs = 3000, DriveLapMs = 40_000, DriveShiftLapMs = 1000;

    /// <summary>Missing places already warned about, by site and place, so each is warned once per process.</summary>
    private static readonly HashSet<(StratumId Site, string Place)> WarnedPlaces = new();

    /// <summary>The nebula, the stars and the dust of the bound trip's field, under the scene, its nearest dust over the actors.</summary>
    private readonly FieldBackdropLayer _backdrop;

    private readonly LaserArt _scene;

    /// <summary>
    /// What the scan has reached: a clip from its row down, which everything but the sky behind it stands in, through a
    /// stage held still inside it so that a place is the same pixel at every row. A clip and not each
    /// actor's own: a field is rocks stroked as lines, plumes, lights and two dozen glyphs, and one left out would hang over the row
    /// with no light on it.
    /// </summary>
    private readonly Control _cut = new() { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>The scene and its actors, at this control's size whatever <see cref="_cut"/> shows of it.</summary>
    private readonly Control _stage = new() { MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>
    /// What the artwork stands in, which carries its place and its zoom. A plain node and not the artwork's own position, because the engine puts a
    /// control that is not turned on a whole pixel, and the artwork would then slip against what is drawn on it.
    /// </summary>
    private readonly Node2D _artwork = new();

    /// <summary>The craft's hull, and its drive (<c>craft_drive.svg</c>), drawn over the hull and turned on its own (Decision 8).</summary>
    private readonly Actor _craft = new("craft"), _drive = new("craft_drive");

    /// <summary>The station's arc, the shift's ripple and the emitters' pulses, over the craft and under the bot.</summary>
    private readonly Station _station;

    /// <summary>
    /// The drive's angle in radians, summed from frame time at a rate that spins up during a shift
    /// (<see cref="DriveRate"/>), so a change of rate never jumps the drive. Frame time and never the
    /// trip's clock, as the rocks' turning is, and held still under reduce motion and on a card.
    /// </summary>
    private double _driveAngle;

    /// <summary>
    /// The covert trip's stage: the ripple, the lights, the evidence bot and the cleaner. A control of its own because none
    /// of it is a glyph on a leg, which is what everything else here is.
    /// </summary>
    private readonly CovertStage _covert;

    /// <summary>The craft that stays next door, behind the scene's own lines, at a site whose sidecar says so.</summary>
    private readonly GhostCraft _ghost;

    /// <summary>What shows, behind the hull, of a craft that is never wholly at its site (World Rules §4.2). The corridor has <see cref="_ghost"/> instead.</summary>
    private readonly GhostCraft _echo;

    /// <summary>
    /// How far the hull and the drive have shifted in, in permille. Apart from how strongly they are drawn, because the corner
    /// lights are as lit as the hull has come in: read off its strength they would be dimmed with it, and they are the doorway.
    /// </summary>
    private int _hullIn, _driveIn;

    /// <summary>What fills the control with no glyph or miner of its own, for <see cref="Layout"/> to size and <see cref="HideActors"/> to hide.</summary>
    private readonly List<Control> _layers = new();

    /// <summary>
    /// One entry per lane (<see cref="MissionTimeline.Lanes"/>), in lane order: a miner with its own marks, cargo marks and
    /// locator, because a mark is a function of one miner's pose and facing and two miners cutting two rocks
    /// need two beams. The first is made with the scene, since every trip has it; the rest follow the bound
    /// timeline's lane count and are never made per frame. A covert trip's bot is <see cref="_covert"/>'s, and borrows the first lane's locator.
    /// </summary>
    private readonly List<CrewLane> _crew = new() { new CrewLane() };

    /// <summary>The trip's own rocks, what is left hanging of those that are gone, and the scan ring, under the craft (seeded rock field spec, Decision 10).</summary>
    private readonly RockField _rocks;

    /// <summary>How far the bound trip's field has come into sight, which is all of it unless its arrival is being watched.</summary>
    private readonly FieldReveal _reveal = new();

    /// <summary>How far the rocks were last shown to have come into sight, in permille, so an unchanged one is not set again.</summary>
    private int _rockShown = -1;

    /// <summary>How far the farthest rock is from the craft, in scene units, which is how far the scan ring goes.</summary>
    private float _farthest;

    /// <summary>The weight under each rock and the cargo bar over each miner, over everything else.</summary>
    private readonly Readings _readings;

    /// <summary>See <see cref="Covered"/>.</summary>
    private (float Top, float Bottom) _covered;

    /// <summary>
    /// Frame milliseconds the rocks have turned for since <see cref="Bind"/>, the sum of
    /// <see cref="FrameClock.StepMs"/>: frame time and never the trip's clock, which would spin them
    /// five times faster at ×5 (<see cref="RockSpin"/>). It restarts on a bind, which brings the scene
    /// up again from nothing, so the jump is never seen.
    /// </summary>
    private long _spinMs;

    /// <summary>
    /// The camera of the bound trip to a field (trip camera spec), or null for the corridor, whose camera follows its bot, and for a scene bound with no trip.
    /// Made with the run it is worked out from, and so again as the craft arrives (<see cref="Reveal"/>).
    /// </summary>
    private TripCamera? _camera;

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

    /// <summary>How long the craft had been at its field at the last moment drawn, in milli-ticks (<see cref="MissionTimeline.SinceArrival"/>).</summary>
    private long _sinceArrival;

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

    /// <summary>
    /// Frame milliseconds since <see cref="Bind"/> began to bring the scene up, through its scan and until its last line is cold,
    /// summed from <see cref="FrameClock.StepMs"/> so a load hitch cannot spend the scan unseen and a fixed-step
    /// run scans for as many frames as a live one.
    /// </summary>
    private long _traceMs;

    /// <summary>Whether the scan is over, which is when what is read and not seen may stand on the scene: the weights, the cargo bars and the pick.</summary>
    private bool SceneWhole => _traceMs >= ScanReveal.Ms;

    /// <summary>Whether the glyphs were last left cut and hot by a scan, which is then still to be put away (<see cref="Scan"/>).</summary>
    private bool _scanned;

    /// <summary>Whether the scene is whole and every line of it has cooled.</summary>
    private bool SceneCold => ScanReveal.Cold(_traceMs - ScanReveal.Ms);

    /// <summary>
    /// How canvas points land in this control's pixels, with the crop's origin already folded into
    /// the offsets, so <see cref="SceneFit.Stage"/> serves a window and the whole canvas
    /// alike and nothing downstream knows which it is drawing.
    /// </summary>
    private SceneFit _fit;

    /// <summary>The scale the artwork and the glyphs were last rasterised for (<see cref="Layout"/>), in permille. Between layouts they are scaled as they stand.</summary>
    private int _laid;

    /// <summary>The window shown, or null for the whole canvas: <see cref="Crop"/>'s, or the one a camera is passing through (<see cref="Look"/>).</summary>
    private FrameView? _window;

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

        _backdrop = new FieldBackdropLayer();
        AddChild(_backdrop);
        AddChild(_cut);
        _cut.AddChild(_stage);

        // First, so the wall is drawn over it: it is not in the corridor.
        _ghost = Layer(new GhostCraft(CraftCopy.CorridorFar, CraftCopy.CorridorNear));

        // Sized by Layout to exactly the rect the actors' fit is worked out against, so a point of
        // the sidecar is the same point of the drawing.
        _scene = new LaserArt { MouseFilter = MouseFilterEnum.Ignore };
        _scene.ProblemFound += CheckScene;
        _artwork.AddChild(_scene);
        _stage.AddChild(_artwork);

        // Over the scene's art and under everything that moves through the belt.
        _rocks = Layer(new RockField());

        // Over the scene and under every actor, so a plume trails behind the glyph it leaves.
        _stage.AddChild(_crew[0].Marks);

        // The echo, the hull over it, the drive on the hull, the station's marks over them, and the bot on top.
        _echo = Layer(new GhostCraft(CraftCopy.Echo));
        _stage.AddChild(_craft.Node);
        _stage.AddChild(_drive.Node);
        _station = Layer(new Station());
        _stage.AddChild(_crew[0].Miner.Node);

        // Over the craft, which its bots leave and come back to.
        _fight = Layer(new FightLayer());
        _covert = Layer(new CovertStage());
        _stage.AddChild(_crew[0].Cargo);
        _stage.AddChild(_crew[0].Locator);
        _stage.AddChild(_backdrop.Front);
        _readings = Layer(new Readings(_rocks));
        _pick = Layer(new Pick());

        T Layer<T>(T layer)
            where T : Control
        {
            layer.MouseFilter = MouseFilterEnum.Ignore;
            layer.Visible = false;
            _layers.Add(layer);
            _stage.AddChild(layer);
            return layer;
        }
    }

    /// <summary>
    /// Whether <see cref="Bind"/> brings the scene up by a scan (a feed) or shows it whole at once with the actors standing (a card,
    /// which opens on a trip already under way and has no beat to flourish on). Read at <see cref="Bind"/>, so it is set
    /// before one: flipping it mid-scan would leave a half-drawn scene with no one to finish it.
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
    /// Whether this is a card's (trip camera spec, Decision 11), read as a trip is bound: each bot out is a bright dot and each drone that flies a red one, with nothing round them. A
    /// frame of the whole trip in a square of 180 pixels leaves a bot about eight, which is a smudge of line art and a plume. The craft, the ship, the
    /// rocks and what has fallen are drawn as ever. The corridor has one bot, drawn as ever too.
    /// </summary>
    public bool Simple { get; set; }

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
    /// for both axes, through <see cref="SceneFit.Of"/>), so a window of the control's aspect,
    /// which is what <see cref="PointOfInterest.Frame"/> answers, fills it exactly. Null fits the
    /// whole canvas into the control. A window with no area is null as well: a division by it would
    /// put every actor at infinity.
    /// <para>
    /// A window that only moves its corner (the feed's eased camera) slides the scene and stands the
    /// actors again, and lays nothing out: the scale is the same, so the glyphs are too.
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
            _window = next is { } shown ? FrameView.Of(shown) : null;

            if (slides)
            {
                Stand();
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
        _window = _crop is { } shown ? FrameView.Of(shown) : null;
        Layout();
    }

    /// <summary>
    /// Shows <paramref name="window"/>, one a camera is passing through on its way to a frame (trip camera spec, Decision 7): everything is scaled as it
    /// stands, and nothing is laid out until the camera has <paramref name="settled"/>, and then once. A layout for each frame of a zoom would
    /// rasterise the artwork for each, and hold every one of them up.
    /// </summary>
    public void Look(FrameView window, bool settled)
    {
        var moved = window != _window;
        _window = window;
        _crop = null;

        if (settled && SceneFit.Of(window, (Size.X, Size.Y)).RasterPermille != _laid)
        {
            Layout();
        }
        else if (moved)
        {
            Stand();
        }
    }

    /// <summary>
    /// The window of <paramref name="size"/>'s shape around <see cref="Focus"/> (<see cref="PointOfInterest.Frame"/>);
    /// null with no scene, or a size with no area. What a host frames, eased (the feed) or whole (a card).
    /// </summary>
    public (int X, int Y, int Width, int Height)? WindowFor(Vector2 size)
    {
        var shape = ((int)size.X, (int)size.Y);
        return _art is not null && Focus is { } focus && shape.Item1 > 0 && shape.Item2 > 0
            ? PointOfInterest.Frame(_art.Canvas, focus, shape, _art.ViewHeight)
            : null;
    }

    /// <summary>
    /// The window of <paramref name="size"/>'s shape for a scene with nobody on it (<see cref="SceneArt.WindowAtRest"/>, which says what it is about);
    /// null with no scene, or a size with no area. The launch screen's thumbnail and hexagon show a site through it.
    /// </summary>
    public (int X, int Y, int Width, int Height)? WindowAtRest(Vector2 size, (int X, int Y)? otherwise = null)
    {
        var shape = ((int)size.X, (int)size.Y);
        return _art is not null && shape.Item1 > 0 && shape.Item2 > 0 ? _art.WindowAtRest(shape, otherwise) : null;
    }

    private static (int X, int Y, int Width, int Height)? Usable((int X, int Y, int Width, int Height)? crop) =>
        crop is { Width: > 0, Height: > 0 } ? crop : null;

    /// <summary>
    /// The bound scene's canvas in its own units, which a viewer frames a window of
    /// (<see cref="PointOfInterest.Frame"/>); null with no scene, or one that fell back.
    /// </summary>
    public (int Width, int Height)? Canvas => _art?.Canvas;

    /// <summary>
    /// Where the action is, in canvas units, for a viewer to frame: the first bot that is out
    /// (<see cref="StagePose.Followed"/>), or the first where it stands if none is, else the craft at its station, else the place <c>dock</c>, else <c>landing</c>, which
    /// every scene has; null with no scene. A bot aboard the craft has no leg, so the craft is the
    /// focus then, and an empty station frames itself on the dock beside it.
    /// </summary>
    /// <remarks>A scene that gives a <see cref="SceneArt.FocusY"/> is framed at that height whatever the bot does, and follows along x alone.</remarks>
    /// <remarks>A trip to a field is not framed by it (<see cref="FrameFor"/>).</remarks>
    public (int X, int Y)? Focus => Action is { } at ? (at.X, _art?.FocusY ?? at.Y) : null;

    /// <summary>
    /// The lane whose bot a viewer reads of in place of the first one out, or null for that one. Only a replay sets
    /// it, to the lane the player pressed (<c>MissionMonitorModel.PickedLane</c>). It moves no camera: everybody is in the frame, and a frame that went with a press
    /// would not be the one the trip was seen in. A lane the trip has not is no pick.
    /// </summary>
    public int? Picked
    {
        get => _picked;
        set
        {
            if (value != _picked)
            {
                // At once, because a replay that is paused presents no new moment to mark it at.
                _picked = value;
                MarkPicked();
            }
        }
    }

    private int? _picked;

    private readonly Pick _pick;

    /// <summary>The lane of the bot a viewer follows now (<see cref="StagePose.LaneOn"/>), or null before a moment is drawn.</summary>
    public int? LaneOn => FightLane ?? _pose?.LaneOn(Picked);

    /// <summary>The stretch a viewer should hold in view along x, wider than <see cref="Focus"/>, or null when the focus is all there is to follow.</summary>
    public (int From, int To)? InView => _covert.Visible ? _covert.InView : null;

    private (int X, int Y)? Action
    {
        get
        {
            if (_art is null)
            {
                return null;
            }

            if (_covert.Visible && _covert.Bot is { } covert)
            {
                return ((int)Math.Round(covert.X), (int)Math.Round(covert.Y));
            }

            if (_pose?.Followed is { } bot)
            {
                return At(bot);
            }

            return _pose?.Craft.Shown != true && _places.TryGetValue("dock", out var dock) ? dock : _places[SceneArtSerializer.Landing];
        }
    }

    /// <summary>
    /// The frame a view of <paramref name="shape"/> has at the moment presented (<see cref="TripCamera.At"/>), or null for a scene with no such camera. It is the
    /// station's until the moment is of a craft that has arrived. Whether there is a run does not say so: a replay has its run from the launch, and a frame of the field before
    /// anybody saw it would give the field away.
    /// </summary>
    public (int X, int Y, int Width, int Height)? FrameFor(FrameShape shape) =>
        _art is null ? null : _camera?.At(_presented is { FieldSeen: true } ? _workMilliTick / 1000 : null, shape);

    /// <summary>How long the craft has been at its field at the moment presented, in milli-ticks, 0 before it is; null with no moment presented yet.</summary>
    public long? SinceArrival => _presented is null ? null : _sinceArrival;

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
        _traceMs = Traced && !Settings.Current.Graphics.ReduceMotion ? 0 : ScanReveal.Ms + ScanReveal.CoolMs;
        _spinMs = 0;
        _driveAngle = 0;
        HideActors();

        var entry = MissionArtLibrary.Scene(site.Id);
        if ((entry.Art is { } found ? MissingPlace(site.Id, found, timeline) : entry.Warnings[0]) is { } problem)
        {
            FallBack(problem);
            return;
        }

        _art = entry.Art!;
        _places = timeline.PlacesOver(_art.Places);
        Film(mission);

        // From the launch on, when the rocks of the same seed are still unseen (seeded rock field spec, Decision 9). A trip
        // to a site with no field has no seed and no background, and the launch screen's scene has no trip.
        _backdrop.Live = Live;
        _backdrop.Bind(mission?.FieldSeed);

        // Begun here and not in Present: a scan that began again per frame would never finish.
        // Bound before the layout, because the layout is what gives it a size to find out whether
        // its artwork rasterises at.
        _scene.Bind(DemoArtLibrary.Load(MissionArtLibrary.ScenePath(_art.Artwork)));
        _covert.Bind(_art, timeline);

        SetProcess(!SceneCold || Live);
        Layout();
        CheckScene();
    }

    /// <summary>
    /// Gives the bound trip its field once <paramref name="mission"/> carries one, which is when its craft arrives (seeded
    /// rock field spec, Decision 9): its rocks, its lanes and its places, taken where the scene stands. The scan, the
    /// presented pose, the crop and what turns are left alone, because the trip is the one already on screen: bound again,
    /// the scene would be drawn from nothing and the camera cut to the dock at the very moment there is something to see.
    /// Nothing happens for a trip that has its run, or none yet, so a host may call it with every snapshot.
    /// </summary>
    public void Reveal(MissionState mission)
    {
        if (_run is not null || _art is null || _site is null
            || mission.Run is null || SiteTimelines.For(mission, ShellContent.Catalog) is not { } timeline)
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
        Film(mission);
        Layout();
    }

    /// <summary>Makes the camera of a trip to a field. The corridor's craft stays next door, and its camera is about its bot alone.</summary>
    private void Film(MissionState? mission) =>
        _camera = mission is null || _art is not { Ghost: false } art ? null : TripCamera.Of(_timeline!, _run, _places, art.Canvas);

    /// <summary>Takes the trip's timeline and run, and the actors they call for, which the next <see cref="Layout"/> sizes.</summary>
    private void Take(MissionTimeline timeline, MissionState? mission)
    {
        _timeline = timeline;
        _run = mission?.Run;
        _fieldSeed = mission?.FieldSeed ?? 0;

        SetCrew(timeline.Lanes.Count);

        for (var i = 0; i < _crew.Count; i++)
        {
            // Behind is any miner from a bay past the first, by the bay and not by the lane, so that a miner sent alone from
            // bay 2 is drawn as it would be beside another.
            var deep = _run is { } run && i < run.Bays.Count && run.Bays[i] > 1;
            _crew[i].Miner.SizePermille = deep ? DeepSizePermille : 1000;
            _crew[i].Miner.Strength = deep ? DeepStrengthPermille : 1000;
        }
    }

    /// <summary>
    /// Holds <paramref name="lanes"/> miners, one of them at the least. Nodes are added or freed only when the count changes, so
    /// binding trip after trip of one crew builds nothing, and a one-bot trip after a crew's frees what the crew had.
    /// <para>
    /// A further miner is drawn under the one before it, at its own depth behind it, its marks under every actor and its cargo marks
    /// straight over its own glyph, so a plume never covers a hull and the nearer miner covers all of the farther.
    /// </para>
    /// </summary>
    private void SetCrew(int lanes)
    {
        while (_crew.Count > lanes)
        {
            var last = _crew[^1];
            last.Miner.Node.QueueFree();
            last.Marks.QueueFree();
            last.Cargo.QueueFree();
            last.Locator.QueueFree();
            _crew.RemoveAt(_crew.Count - 1);
        }

        while (_crew.Count < lanes)
        {
            var (over, lane) = (_crew[^1], new CrewLane());
            Under(over.Marks, lane.Marks);
            Under(over.Miner.Node, lane.Miner.Node);
            Under(over.Miner.Node, lane.Cargo);
            Under(_crew[0].Locator, lane.Locator);
            _crew.Add(lane);
        }

        void Under(Node above, Node added)
        {
            _stage.AddChild(added);
            _stage.MoveChild(added, above.GetIndex());
        }
    }

    /// <summary>
    /// Brings the scene up by the frame's own time while it is shown, and turns what turns once it is whole.
    /// Time while hidden is not counted, so a trip bound a moment before its
    /// scene is shown still has its whole scan to watch.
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

        if (!SceneCold)
        {
            var was = SceneWhole;
            _traceMs += step;
            Scan();

            if (SceneWhole && !was)
            {
                // A paused trip presents no new moment, so nothing else would write the readings and mark the pick.
                Place();
            }
        }

        if (SceneWhole && Live && !Settings.Current.Graphics.ReduceMotion)
        {
            // The rocks turn, the drive turns, the emitters pulse and a laser shimmers, all on frame time, which keeps
            // running while the vessel is paused (rift mining animation spec, Decisions 6 and 8).
            _spinMs += step;
            _driveAngle = (_driveAngle + (Mathf.Tau * step * DriveRate(_pose?.Craft))) % Mathf.Tau;
            _rocks.SpinMs = _spinMs;
            _rocks.QueueRedraw();

            foreach (var lane in _crew)
            {
                lane.Marks.Shimmer(_spinMs);
            }

            Alive();
        }

        // Nothing is left to do until the next Bind, which switches processing back on, unless
        // something turns.
        if (SceneCold && !Live)
        {
            SetProcess(false);
        }
    }

    /// <summary>
    /// Stands the scan's row where it has got to in the window, for all that is under it at once: the artwork and the glyphs are cut
    /// and heated by it in their shader, and everything in <see cref="_stage"/> is clipped at it. Run again whenever the window or
    /// the size changes, since the row is a share of what is seen and not of the artwork.
    /// </summary>
    private void Scan()
    {
        var permille = ShellMath.Permille(Math.Min(_traceMs, ScanReveal.Ms), ScanReveal.Ms);
        var moment = ScanReveal.At(0f, Size.Y, permille, Math.Max(0, _traceMs - ScanReveal.Ms));

        // A whole pixel: the engine puts a control on one, and a clip and a stage rounded apart would shake everything on the scene as it came up.
        var row = Mathf.Floor(Mathf.Max(0f, moment.Row));

        _cut.Position = new Vector2(0f, row);
        _cut.Size = new Vector2(Size.X, Size.Y - row);
        _stage.Position = new Vector2(0f, -row);
        _stage.Size = Size;

        _scene.View = _artwork.Scale.X > 0f
            ? new Rect2(-_artwork.Position / _artwork.Scale, Size / _artwork.Scale)
            : null;
        _scene.Trace(permille);

        var canvas = GetGlobalTransform();
        (float Row, float Tail)? scan = SceneCold ? null : ((canvas * new Vector2(0f, moment.Row)).Y, moment.Tail * canvas.Scale.Y);

        // Every slide of the camera comes through here, and a cold scene has nothing to put away twice.
        if (scan is null && !_scanned)
        {
            return;
        }

        _scanned = scan is not null;
        _craft.Scan(scan);
        _drive.Scan(scan);
        _echo.Scan(scan);
        _covert.Scan(scan);
        foreach (var lane in _crew)
        {
            lane.Miner.Scan(scan);
        }
    }

    /// <summary>
    /// How strongly each rock is drawn, which is as strongly as the scan ring of an arrival has left it
    /// (<see cref="FieldReveal.Shown"/>). None is drawn at a moment
    /// before the craft arrives (<see cref="TripMoment.FieldSeen"/>), a replay's included, whose rocks are laid out from its
    /// launch.
    /// </summary>
    private void Fade()
    {
        var seen = _rocks.Rocks.Count > 0 && _presented is { FieldSeen: true };
        var shown = _reveal.Permille;

        // Called every frame a moment is presented; nothing is set until something changes.
        if (shown == _rockShown && seen == _rocks.Visible)
        {
            return;
        }

        _rockShown = shown;
        _rocks.Visible = seen;

        foreach (var rock in _rocks.Rocks)
        {
            rock.Shown = _reveal.Shown(rock.Away, _farthest);
        }

        _rocks.Ring = Live && shown is > 0 and < 1000 ? (_reveal.Radius(_farthest), _reveal.RingAlpha) : null;
        _rocks.QueueRedraw();
        _readings.QueueRedraw();
    }

    /// <summary>
    /// Draws the actors where <paramref name="moment"/> puts them (<see cref="StagePose.At"/>, over
    /// the timeline <see cref="Bind"/> was given). Called per frame while the scene is shown, and
    /// cheap enough for it: the glyph textures are rasterised on <see cref="Bind"/> and resize
    /// only, and a moment already drawn is not drawn again.
    /// <para>
    /// The craft stands at <paramref name="craft"/>, which a feed reads from real time and not from the moment
    /// (<see cref="CraftShift.At(TripMoment, long, long?, int)"/>), so that a shift lasts 1.2 real seconds whatever the transit's length.
    /// </para>
    /// </summary>
    public void Present(TripMoment moment, CraftShift craft, int phaseSubPermille)
    {
        if (_timeline is null
            || (moment == _presented && phaseSubPermille == _presentedSub && _pose?.Craft == craft))
        {
            return;
        }

        _workMilliTick = _timeline.WorkAt(moment, phaseSubPermille);
        var since = _timeline.SinceArrival(moment, _site?.TransitTicks ?? 0, phaseSubPermille);

        // A still, a scene just bound and a moment that was jumped to come to a field that was found already; only a trip
        // watched up to its arrival has one to scan, and only for as long as it is watched.
        _reveal.Present(moment.FieldSeen, since, follows: Live && _presented is not null);

        if (since != _sinceArrival)
        {
            // The puffs thin by it, on the flight home too, when no rock wears and, under reduce motion, none turns.
            _sinceArrival = since;
            _rocks.SinceArrival = since / 1000f;
            _rocks.QueueRedraw();
        }

        _presented = moment;
        _presentedSub = phaseSubPermille;
        _pose = StagePose.At(moment, _timeline, craft, phaseSubPermille);
        Place();
    }

    /// <summary>
    /// The pose last presented, so a host can word what the scene shows (the feed's RECORDING) from the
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
        if (_art is null || _site is null || _scene.Problem is null)
        {
            return;
        }

        var what = DemoArtLibrary.Load(MissionArtLibrary.ScenePath(_art.Artwork)).Svg is null ? "is missing" : "would not rasterise";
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
        _camera = null;
        _backdrop.Bind(null);
        HideActors();

        Problem = problem;
        ProblemFound?.Invoke();
    }

    private void HideActors()
    {
        _craft.Node.Visible = false;
        _drive.Node.Visible = false;

        foreach (var layer in _layers)
        {
            layer.Visible = false;
        }

        foreach (var lane in _crew)
        {
            lane.Miner.Node.Visible = false;
            lane.Marks.Visible = false;
            lane.Cargo.Visible = false;
            lane.Locator.Visible = false;
        }
    }

    /// <summary>The scene and the glyph textures at the control's current size and crop.</summary>
    private void Layout()
    {
        if (_art is null)
        {
            return;
        }

        // The artwork is laid out whole, on whole pixels, at a scale rounded up, and then scaled by what little is over (Fit): the one fit the
        // actors are placed through is then the drawing's too, provided the sidecar's canvas is the drawing's viewBox, which
        // EveryShippedScene_HasASidecarCanvasEqualToItsSvgViewBox holds. A rect rounded up keeps the drawing's own fit from coming out a permille
        // under. Artwork that will not rasterise is found by the layout this resize causes, which falls back and drops _art, so
        // there is nothing left here to fit or to place.
        _laid = FitNow().RasterPermille;
        _scene.Size = new Vector2(Ceil(_art.Canvas.Width, _laid), Ceil(_art.Canvas.Height, _laid));
        if (_art is null)
        {
            return;
        }

        Fit();

        foreach (var layer in _layers)
        {
            layer.Size = Size;
        }

        foreach (var lane in _crew)
        {
            lane.Marks.Size = Size;
            lane.Cargo.Size = Size;
        }

        LayOutRocks();
        Dress(_craft);
        Dress(_drive);
        foreach (var lane in _crew)
        {
            Dress(lane.Miner);
        }

        Place();
    }

    /// <summary><paramref name="actor"/>'s glyph and its rect at the scene's scale and the actor's own size.</summary>
    private void Dress(Actor actor)
    {
        // By the first bot's size for them all, so that a crew is never drawn two ways at once.
        var close = actor.Closer is not null && DrawnClose(_crew[0].Miner.Side * _laid / 1000f);
        // An even side, so that half of it is a whole pixel and the engine has nothing to round.
        var scale = Mathf.CeilToInt(_laid * actor.SizePermille / 1000f);
        var side = 2 * Mathf.CeilToInt(actor.Canvas * scale / 2000f);
        actor.Rect.Size = new Vector2(side, side);
        actor.Rect.Position = new Vector2(-side / 2, -side / 2);
        var lines = close ? MissionArtLibrary.GlyphTexture($"{actor.Closer}_lines", scale) : null;
        actor.Rect.Texture = lines ?? MissionArtLibrary.GlyphTexture(actor.Name, scale);
        if (actor.Body is { } body)
        {
            (body.Size, body.Position) = (actor.Rect.Size, actor.Rect.Position);
            body.Texture = lines is null ? null : MissionArtLibrary.GlyphTexture($"{actor.Closer}_body", scale);
        }
    }

    /// <summary>
    /// The window moved or changed its size: everything is fitted to it as it stands, and the actors are stood again. What <see cref="Layout"/> worked out stays.
    /// </summary>
    private void Stand()
    {
        if (_art is null)
        {
            return;
        }

        Fit();
        _rocks.Fit = _fit;
        _rocks.QueueRedraw();
        Place();
    }

    private SceneFit FitNow() => _window is { } window
        ? SceneFit.Of(window, (Size.X, Size.Y))
        : SceneFit.Whole(_art!.Canvas, (Size.X, Size.Y));

    /// <summary>Takes the fit of the window as it is now, and puts the artwork, the background and the scan's row where it has them.</summary>
    private void Fit()
    {
        _fit = FitNow();
        _artwork.Position = new Vector2(_fit.OffsetX, _fit.OffsetY);
        _artwork.Scale = Vector2.One * (_laid > 0 ? _fit.Scale * 1000f / _laid : 1f);
        LookAtBackdrop();
        Scan();
    }

    /// <summary>The background at the control's size, with the camera where the fit has it: the pixels the scene has been slid by.</summary>
    private void LookAtBackdrop() => _backdrop.Look(Size, new Vector2(-_fit.OffsetX, -_fit.OffsetY));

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

            var place = SiteTimelines.RockPlace(number);
            var at = new Vector2(_places[place].X, _places[place].Y);
            var whole = RockLook.Radius(_run!.Rocks[number - 1].Load);
            var rock = new Rock(number, index, at, drawing, whole, at.DistanceTo(_rocks.Craft), _run.GoneAt(number)) { Radius = whole };
            _farthest = Math.Max(_farthest, rock.Away);
            _rocks.Rocks.Add(rock);
            _rockOn[place] = rock;
        }

        _rockShown = -1;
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

    private static int Ceil(int value, int permille) => (int)(((long)value * permille) + 999) / 1000;

    /// <summary>The glyphs and their marks at the last presented pose.</summary>
    private void Place()
    {
        if (_art is null || _pose is null)
        {
            return;
        }

        // While the scene comes up as well, and the actors with it: each is cut by the scan's row (_cut), so none shows ahead of its light.
        Wear();
        Fade();

        if (_art.Ghost)
        {
            PlaceCovert(_pose);
            return;
        }

        var station = _pose.Craft.Shown ? new Leg(SceneArtSerializer.Landing, SceneArtSerializer.Landing, 0) : null;
        Put(_craft, station);
        Put(_drive, station);
        Shift(_pose.Craft);

        for (var i = 0; i < _crew.Count; i++)
        {
            var (where, doing, facing) = _pose.Lane(i);

            Put(_crew[i].Miner, where);
            Locate(_crew[i]);
            var heading = Heading(where, facing);
            Turn(_crew[i].Miner, heading);
            Mark(i, _crew[i], where, doing, facing, heading);
        }

        PlaceFight();
        Read();
        MarkPicked();
    }

    /// <summary>
    /// Stands the brackets round the flier of the lane <see cref="Picked"/>, a drone's too (trip camera spec, Decision 10), or puts them away with no pick, for one that is aboard
    /// and for a heap that was taken. The corridor has one bot, and nobody to tell it from.
    /// </summary>
    private void MarkPicked()
    {
        (Vector2 At, float Side, Color Colour)? flier = null;
        if (Picked is { } lane && SceneWhole && _art is { Ghost: false })
        {
            flier = _fight.Visible ? _fight.Flier(lane)
                : lane >= 0 && lane < _crew.Count && _pose?.Lane(lane).Where is { } where ? (AtExact(where), _crew[lane].Miner.Side, ShellPalette.Projection)
                : null;
        }

        _pick.Visible = flier is not null;
        if (flier is { } marked)
        {
            _pick.Mark(Stage(marked.At), Mathf.Max(LeastPickPx, marked.Side * PickSides * _fit.Scale), marked.Colour);
        }
    }

    /// <summary>The brackets round a picked flier: how many of its own sides across, and the least pixels, under which they would lie on the flier they mark.</summary>
    private const float PickSides = 1.4f, LeastPickPx = 16f;

    /// <summary>
    /// A site the craft does not enter: its ghost behind the wall, and the covert stage in front of it. The station's ring,
    /// arc and emitters are never drawn here, because they are lit marks on the ground of a place it is not in.
    /// </summary>
    private void PlaceCovert(StagePose pose)
    {
        var shown = pose.Craft.Presence switch
        {
            CraftPresence.ShiftingIn => pose.Craft.Permille / 1000f,
            CraftPresence.ShiftingOut => 1f - (pose.Craft.Permille / 1000f),
            _ => pose.Craft.Shown ? 1f : 0f,
        };
        _ghost.Show(shown, _art!.Places[SceneArtSerializer.Landing], _fit, _laid);
        _covert.Visible = true;
        _covert.Show(pose, (_presented?.PhasePermille ?? 0) + (_presentedSub / 1000d), _fit);

        var locator = _crew[0].Locator;
        locator.Bare = false;
        locator.Visible = _covert.Bot is not null && DomeShape.Width * _fit.Scale < LocatorPx;
        if (locator.Visible && _covert.Bot is { } at)
        {
            _covert.HideBot();
            locator.Position = Stage((float)at.X, (float)at.Y);
        }
    }

    /// <summary>
    /// The craft at <paramref name="craft"/>: the hull and the drive faded in from the centre out as it
    /// shifts in (the drive first, then the hull and its echo) and out the same way reversed, and the station's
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

        _hullIn = Math.Clamp((shift - 400) * 1000 / 600, 0, 1000);
        _driveIn = Math.Clamp(shift * 1000 / 600, 0, 1000);
        _echo.Show(craft.Shown ? _hullIn / 1000f : 0f, _art!.Places[SceneArtSerializer.Landing], _fit, _laid);

        _station.Visible = craft.StationAwake;
        if (!_station.Visible)
        {
            return;
        }

        var landing = _places[SceneArtSerializer.Landing];
        var radius = StationRadius * _fit.Scale;
        _station.Centre = Stage(landing.X, landing.Y);
        _station.Radius = radius;
        _station.Width = Mathf.Max(1f, 2f * _fit.Scale);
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

        // The emitters sit on the hull's corners, which never turns; they are as lit as the hull has come in (_hullIn), and never as dim as it is drawn.
        _station.Emitters.Clear();
        foreach (var (x, y) in MissionGlyphs.CraftEmitters)
        {
            _station.Emitters.Add(_craft.Node.Position + ((new Vector2(x, y) - (Vector2.One * MissionGlyphs.CraftSide / 2f)) * _fit.Scale));
        }

        _station.EmitterRadius = MissionGlyphs.CraftEmitterRadius * _fit.Scale;
        _station.EmitterAlpha = craft.Shown ? _hullIn / 1000f : 0f;
        _station.AllLit = craft.Presence is CraftPresence.ShiftingIn or CraftPresence.ShiftingOut;

        Alive();
    }

    /// <summary>
    /// The motions of a craft on station that run on frame time and not on the trip's clock: the
    /// drive's angle, the hull's flicker and its echo's drift, the station arc's angle, and which emitter is lit. Called each frame the feed's scene
    /// processes, and from <see cref="Shift"/>, so a card draws them still at their first frame.
    /// </summary>
    private void Alive()
    {
        _ghost.Idle(_spinMs, _driveAngle);
        _echo.Idle(_spinMs, _driveAngle);
        var hull = CraftCopy.Hull.StrengthAt(_spinMs);
        _craft.Strength = (int)(_hullIn * hull);
        _drive.Strength = (int)(_driveIn * hull);
        _covert.Idle(_spinMs);
        _drive.Node.Rotation = (float)_driveAngle;
        if (_station.Visible)
        {
            _station.ArcAngle = Mathf.Tau * (_spinMs % ArcLapMs) / ArcLapMs;
            _station.Lap = (_spinMs % EmitterLapMs) * MissionGlyphs.CraftEmitters.Count / (float)EmitterLapMs;
            _station.QueueRedraw();
        }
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
    /// it: an actor with no leg is not on the ground (a bot aboard), and one
    /// with no texture has no glyph to draw.
    /// </summary>
    private void Put(Actor actor, Leg? leg)
    {
        actor.Node.Visible = leg is not null && actor.Rect.Texture is not null;

        if (leg is not null)
        {
            // Bind has checked that the trip or the sidecar places every place the timeline names.
            actor.Node.Position = Stage(AtExact(leg));
            actor.Node.Scale = Vector2.One * (actor.Rect.Size.X > 0 ? actor.Side * _fit.Scale / actor.Rect.Size.X : 1f);
        }
    }

    /// <summary>
    /// The angle the bot's glyph is drawn at, or null to draw it upright: a bot
    /// between events faces nothing. A turn blends from facing <see cref="Facing.TurningFrom"/> to
    /// facing <see cref="Facing.Toward"/>, the shorter way (<see cref="StageMarks.Turn"/>), each
    /// looked at from the place its leg names (<see cref="Leg.Viewpoint"/>) and never from where
    /// the bot is drawn, which is rounded and made the flip's half turn swing both ways by turns.
    /// </summary>
    private double? Heading(Leg? where, Facing? facing) =>
        where is { } leg && facing is { } toward
            ? StageMarks.FacingAngle(_places, leg.Viewpoint, toward.Toward, toward.TurningFrom, toward.TurnPermille)
            : null;

    /// <summary>Draws <paramref name="actor"/> at <paramref name="heading"/> about its centre, or upright with none.</summary>
    private static void Turn(Actor actor, double? heading) => actor.Node.Rotation = (float)(heading ?? 0d);

    /// <summary>
    /// Gives the miner's place to its locator while the glyph is too small to read, hiding the glyph, so its marks (which follow the
    /// glyph's visibility) go with it: a laser from a dot reads as a line from nowhere. How small is the first miner's to say for them all, and on a <see cref="Simple"/> scene it
    /// is always so.
    /// </summary>
    private void Locate(CrewLane lane)
    {
        var (first, node, locator) = (_crew[0].Miner, lane.Miner.Node, lane.Locator);
        locator.Visible = node.Visible && (Simple || first.Side * _fit.Scale < LocatorPx);
        locator.Bare = Simple;
        if (locator.Visible)
        {
            node.Visible = false;
            locator.Position = node.Position;
        }
    }

    /// <summary>
    /// Hands the marks of <paramref name="lane"/>, which is lane <paramref name="index"/> of the trip, what its miner is doing on
    /// <paramref name="where"/>: a plume while it burns, a puff while it turns, the laser and the dust while it cuts, and the cargo's
    /// glow, load and pulse, and notes what its cargo bar reads. Every mark is worked out from that bot's pose, its run and
    /// the scene's places, so it is the moment's and never a frame's, and called once per lane, because each miner cuts at a
    /// rock and a rate of its own.
    /// </summary>
    private void Mark(int index, CrewLane lane, Leg? where, TimelineEventKind? doing, Facing? toward, double? facingAngle)
    {
        var (miner, marks) = (lane.Miner, lane.Marks);
        marks.Visible = miner.Node.Visible && facingAngle is not null;
        lane.Cargo.Visible = marks.Visible;
        lane.Reading = default;

        if (!marks.Visible || where is not { } leg || toward is not { } facing)
        {
            return;
        }

        var heading = facingAngle!.Value;
        var at = AtExact(leg);
        var direction = new Vector2(Mathf.Cos((float)heading), Mathf.Sin((float)heading));
        var mouth = at + (direction * miner.Side * NoseReachPermille / 1000f);
        var carried = _run is { } run && index < run.Bots.Count ? run.Carried(index, _workMilliTick) : 0;

        marks.Origin = Stage(0f, 0f);
        marks.PixelScale = _fit.Scale;
        marks.Side = miner.Side;
        marks.Strength = miner.Strength / 1000f;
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
            var cut = flown.LegAt(index, _workMilliTick);
            var ticks = (_workMilliTick - (cut.Start * 1000)) / 1000f;
            marks.Cut = new Cutting(
                (rock.At.X, rock.At.Y), rock.Radius, (mouth.X, mouth.Y), ticks, cut.End - cut.Start, flown.Bays[index]);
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
            lane.Reading = new LaneReading(
                Seen: true, Flying: doing == TimelineEventKind.Fly, marks.Cut is { } under ? Stage(under.Rock.X, under.Rock.Y) : null,
                Stage(at), miner.Side * marks.PixelScale,
                Math.Clamp(carried / (float)_run.Carries(index), 0f, 1f), marks.Strength);
        }

        marks.QueueRedraw();
        lane.Cargo.QueueRedraw();
    }

    /// <summary>A point in scene units, in control pixels: the fit's scale and offset, unrounded.</summary>
    private Vector2 Stage(Vector2 point) => Stage(_fit, point);

    /// <summary>A point in scene units, in control pixels: the fit's scale and offset, unrounded.</summary>
    private Vector2 Stage(float x, float y) => Stage(new Vector2(x, y));

    /// <summary>
    /// A point in scene units as <paramref name="fit"/> lands it, unrounded: the one sum the miners, the readings and the
    /// rocks (<see cref="RockField"/>) are all placed by, or a rock would stand a hair off the miner cutting it.
    /// </summary>
    private static Vector2 Stage(SceneFit fit, Vector2 point)
    {
        var (x, y) = fit.Stage(point.X, point.Y);
        return new Vector2(x, y);
    }

    /// <summary>
    /// The first place <paramref name="timeline"/> sends an actor that <paramref name="art"/> does
    /// not place and the trip does not place itself, worded as a problem, or null. Checked once here
    /// rather than per frame, because a lookup that failed mid-trip would throw on every frame from the
    /// one where the bot set off for it; and refused as a whole scene rather than by skipping the actor,
    /// because a bot that vanished on its way would read as the program's doing.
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

    /// <summary>
    /// A glyph on the stage: the rect it is drawn in, the node that stands it, and the projection material it is drawn through, which is its own because its tint
    /// carries how strongly it is drawn and the shader discards a modulate.
    /// <para>
    /// The place, the turn and the zoom are the node's, about the glyph's middle, and the rect keeps the size it was rasterised for. A rect placed itself would be put on
    /// whole pixels by the engine whenever it was not turned, and a miner flying level would hop beside its own flame.
    /// </para>
    /// </summary>
    private sealed class Actor
    {
        private readonly ShaderMaterial? _glow = ProjectionGlow.Create();

        private int _strength = -1;

        public Actor(string name, string? closer = null)
        {
            (Name, Closer) = (name, closer);
            Canvas = MissionGlyphs.Side(name);
            if (closer is not null)
            {
                Body = new TextureRect
                {
                    MouseFilter = MouseFilterEnum.Ignore,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.Scale,
                    Modulate = ShellPalette.BotBody,
                };
                Node.AddChild(Body);
            }

            ProjectionGlow.Apply(Rect, _glow);
            Node.AddChild(Rect);
        }

        /// <summary>What stands on the stage, whose origin is the glyph's middle.</summary>
        public Node2D Node { get; } = new() { Visible = false };

        /// <summary>The glyph's name, which is both its file and its cache key.</summary>
        public string Name { get; }

        /// <summary>The bot whose closer drawing this actor has from <see cref="ClosePx"/> up (<c>miner_lines</c> over <c>miner_body</c>), or null for an actor drawn one way.</summary>
        public string? Closer { get; }

        /// <summary>
        /// The solid body under the closer drawing's lines. A rect of its own because the projection material paints all it is given in one colour, and it
        /// stays solid where the lines are dimmed for their depth: a body seen through would melt into the bot behind it.
        /// </summary>
        public TextureRect? Body { get; }

        /// <summary>Its authored square in scene units, the size of its SVG's viewBox: a rect larger than the drawing would stretch it soft.</summary>
        public int Canvas { get; }

        public TextureRect Rect { get; } = new()
        {
            MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        };

        /// <summary>How much of that size it is drawn at, for its depth.</summary>
        public int SizePermille { get; set; } = 1000;

        /// <summary>The square it is drawn in, in scene units, which its marks are shares of.</summary>
        public float Side => Canvas * SizePermille / 1000f;

        /// <summary>How strongly it is drawn, in permille of the projection colour. Set on every frame, so only a change reaches the material.</summary>
        public int Strength
        {
            get => _strength;
            set
            {
                if (value != _strength)
                {
                    _strength = value;
                    ProjectionGlow.Tint(Rect, _glow, new Color(ShellPalette.Projection, ShellPalette.Projection.A * value / 1000f));
                }
            }
        }

        /// <summary>Cuts and heats the glyph at a scan's row, in canvas pixels, or puts that away (<see cref="ProjectionGlow.Scan"/>).</summary>
        public void Scan((float Row, float Tail)? scan) => ProjectionGlow.Scan(_glow, scan);
    }

    /// <summary>A lane's miner and what is drawn for it alone: its marks under the actors, its cargo marks over them, its locator, and what its cargo bar reads.</summary>
    private sealed class CrewLane
    {
        public CrewLane() => Cargo = new Cargo(Marks) { MouseFilter = MouseFilterEnum.Ignore, Visible = false };

        public Actor Miner { get; } = new("miner", closer: "miner");

        public Marks Marks { get; } = new() { MouseFilter = MouseFilterEnum.Ignore, Visible = false };

        public Cargo Cargo { get; }

        /// <summary>Stands in for the miner when its glyph would be smaller than <see cref="LocatorPx"/>.</summary>
        public Locator Locator { get; } = new() { Visible = false };

        /// <summary>What the miner's cargo bar is drawn from, set as it is stood (<see cref="Mark"/>).</summary>
        public LaneReading Reading { get; set; }
    }

    /// <summary>
    /// What a miner's cargo bar is drawn from: the centre of the rock it is cutting, if it is, where it is and how large, all
    /// in control pixels, how full, and how strong it is drawn. The default is a miner aboard, which has no bar.
    /// </summary>
    private readonly record struct LaneReading(bool Seen, bool Flying, Vector2? Cutting, Vector2 Centre, float Side, float Fill, float Strength);

    /// <summary>
    /// A cut at one moment, in scene units: the rock's centre and the radius it has left, the miner's mouth, how many ticks
    /// the cut has run and how many it lasts, and the miner's bay, which tells its dust from another's: by its lane, a miner
    /// sent alone from bay 2 would have bay 1's.
    /// </summary>
    private readonly record struct Cutting((float X, float Y) Rock, float Radius, (float X, float Y) Mouth, float Ticks, float Length, int Bay);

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

            if (Cut is { } cut)
            {
                DrawCut(cut);
            }

            if (Burning)
            {
                DrawFlame(this, Centre, Heading, unit, FlamePermille, Strength);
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
            var to = OnStage(StageMarks.HotSpot(cut.Rock, cut.Radius, cut.Mouth, cut.Ticks, cut.Bay));
            DrawLine(from, to, Dimmed(ShellPalette.CutGlow, ram), BeamGlowWidth * PixelScale, antialiased: true);
            DrawLine(from, to, Dimmed(ShellPalette.CutBeam, ram * StageMarks.BeamShimmer(_frameMs)), Mathf.Max(1f, BeamWidth * PixelScale), antialiased: true);
            DrawCircle(to, HotSpotRadius * PixelScale, Dimmed(ShellPalette.CutSpark, 0.9f * ram), antialiased: true);

            for (var i = 0; Dusty && i < CuttingDust.Count; i++)
            {
                if (CuttingDust.At(i, cut.Bay, cut.Ticks, cut.Length, cut.Rock, cut.Radius, cut.Mouth) is { } speck)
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

        /// <summary>Draws the collector's glow, a load carried home and the unloading pulse on <paramref name="on"/>, the lane's <see cref="Cargo"/>.</summary>
        public void DrawCargo(CanvasItem on)
        {
            var (unit, width) = (Side * PixelScale / 1000f, Mathf.Max(1f, Side * PixelScale / 16f));
            var (light, halo) = (Dimmed(ShellPalette.Projection), Dimmed(ShellPalette.ProjectionHalo));

            if (Cut is not null)
            {
                // A lit arc across the cone's open end, bowed outward, over a halo three times as wide.
                var radius = MouthArc * unit;
                var centre = Point(NoseReachPermille - MouthArc, 0, unit);
                var sweep = Mathf.DegToRad(MouthSweepDegrees);
                LaserArt.GlowArc(on, centre, radius, Heading - sweep, Heading + sweep, 12, width, Strength);
            }

            if (Load)
            {
                var load = Point(LoadX, 0, unit);
                on.DrawCircle(load, LoadRadius * unit * 2f, halo);
                on.DrawCircle(load, LoadRadius * unit, light);
            }

            if (Pulse is { } pulse)
            {
                on.DrawCircle(pulse, LoadRadius * unit * 2f, halo);
                on.DrawCircle(pulse, LoadRadius * unit, light);
            }
        }

        private Color Dimmed(Color colour, float alpha = 1f) => new(colour, colour.A * Strength * alpha);

        /// <summary>A point in scene units, in this control's pixels.</summary>
        private Vector2 OnStage((float X, float Y) at) => Origin + (new Vector2(at.X, at.Y) * PixelScale);

        /// <summary>A point of the miner's own frame, in permille of its side, turned to its heading and put on the stage.</summary>
        private Vector2 Point(float x, float y, float unit) => Centre + new Vector2(x * unit, y * unit).Rotated(Heading);
    }

    /// <summary>
    /// The cargo marks of <paramref name="under"/>'s miner, on a sheet of their own over the actors: under them the miner's lit body would
    /// swallow its own mouth. They are read off <paramref name="under"/> as they are drawn, so the two sheets show one moment.
    /// </summary>
    private sealed partial class Cargo(Marks under) : Control
    {
        public override void _Draw() => under.DrawCargo(this);
    }

    /// <summary>
    /// A bot's flame in its own frame, in permille of its side (nose along +x): it leaves the aft engine, as wide as the
    /// engine, and fades out over half a side at full length. One stroke and not the dashes of the large glyph's plume, which at a
    /// 24-unit miner would be a few dots (rift mining animation spec, Decision 9).
    /// </summary>
    private const int EngineX = -375, EngineWidth = 125, FlameReach = 500;

    /// <summary>
    /// Draws the flame of a bot that stands at <paramref name="centre"/>, turned to <paramref name="heading"/>, <paramref name="unit"/> pixels to a permille of its
    /// side, <paramref name="permille"/> of the full length. A miner's and a fighter's are this one, since they are one machine.
    /// </summary>
    private static void DrawFlame(CanvasItem layer, Vector2 centre, float heading, float unit, float permille, float strength)
    {
        var nose = Vector2.Right.Rotated(heading) * unit;
        layer.DrawPolylineColors(
            [centre + (nose * EngineX), centre + (nose * (EngineX - (FlameReach * permille / 1000f)))],
            [new Color(ShellPalette.Exhaust, ShellPalette.Exhaust.A * strength), ShellPalette.ExhaustEnd], EngineWidth * unit, antialiased: true);
    }

    /// <summary>Whether a bot <paramref name="pixels"/> across at the scale the scene was laid out at is drawn close. Never asked of a zoom's own frame, or a bot would change while the camera moves.</summary>
    private static bool DrawnClose(float pixels) => pixels >= ClosePx;

    /// <summary>
    /// Draws one speck of dust or gas on <paramref name="layer"/> at <paramref name="at"/>, at <paramref name="scale"/> pixels
    /// a scene unit. Never under half a pixel in radius: thinner, it falls between two pixels and flickers as it moves.
    /// A texture and not a circle, for the reason the background's motes are (<see cref="SoftDots"/>): two miners cutting
    /// have some seventy specks in the air.
    /// </summary>
    private static void DrawSpeck(CanvasItem layer, in Speck speck, Vector2 at, float scale, Color colour)
    {
        var reach = Vector2.One * (Mathf.Max(0.5f, speck.Radius * scale) + SoftDots.SpeckEdge);
        layer.DrawTextureRect(SoftDots.Speck, new Rect2(at - reach, reach * 2f), false, new Color(colour, colour.A * speck.Alpha));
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
                LaserArt.GlowArc(this, Centre, Radius, ArcAngle, ArcAngle + ArcSweep, 24, Width, ArcAlpha);
            }

            if (Ripple is { } ripple && ripple.Radius > 0f)
            {
                LaserArt.GlowArc(this, Centre, ripple.Radius, 0f, Mathf.Tau, 64, Width, ripple.Alpha);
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
    /// is. Drawn rather than authored, because it is a size of the stage and not a drawing of the bot. A <see cref="Node2D"/> with its middle at
    /// its place, because the engine puts a control on whole pixels, and the dot would hop against the rocks as the picture widens.
    /// </summary>
    private sealed partial class Locator : Node2D
    {
        private const float Box = 10f, Arm = 3f, Dot = 1.6f, BareDot = 2.4f;

        private bool _bare;

        /// <summary>Whether it is a dot alone, a larger one, as a card has it.</summary>
        public bool Bare
        {
            get => _bare;
            set
            {
                if (value != _bare)
                {
                    _bare = value;
                    QueueRedraw();
                }
            }
        }

        public override void _Draw()
        {
            var c = ShellPalette.Projection;
            DrawCircle(Vector2.Zero, Bare ? BareDot : Dot, c, antialiased: true);
            if (Bare)
            {
                return;
            }

            Corners(this, new Rect2(-Box / 2f, -Box / 2f, Box, Box), Arm, c, 1f);
        }
    }

    /// <summary>The four corner brackets round the flier a replay's viewer picked (<see cref="Picked"/>), over everything: a mark under a rock's number would be no mark.</summary>
    private sealed partial class Pick : Control
    {
        private (Vector2 At, float Across, Color Colour) _marked;

        public void Mark(Vector2 at, float across, Color colour)
        {
            if (_marked != (at, across, colour))
            {
                _marked = (at, across, colour);
                QueueRedraw();
            }
        }

        public override void _Draw() => Corners(
            this, new Rect2(_marked.At - (Vector2.One * _marked.Across / 2f), Vector2.One * _marked.Across), _marked.Across * 0.28f, _marked.Colour, 1.5f);
    }

    /// <summary>Draws the corners of <paramref name="box"/> on <paramref name="on"/>, each as two strokes <paramref name="arm"/> long.</summary>
    private static void Corners(CanvasItem on, Rect2 box, float arm, Color colour, float width)
    {
        Span<Vector2> ways = [new(1f, 1f), new(-1f, 1f), new(1f, -1f), new(-1f, -1f)];
        foreach (var way in ways)
        {
            var corner = box.GetCenter() - (way * box.Size / 2f);
            on.DrawLine(corner, corner + new Vector2(way.X * arm, 0f), colour, width, antialiased: true);
            on.DrawLine(corner, corner + new Vector2(0f, way.Y * arm), colour, width, antialiased: true);
        }
    }
}
