using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The single source of truth for shell colours, spacing and type sizes. Nothing in the shell
/// may hard-code a colour: changing the visual direction must mean changing this file only.
/// </summary>
public static class ShellPalette
{
    public static readonly Color BgBase = Color.FromHtml("0A0D0F");
    public static readonly Color BgPanel = Color.FromHtml("12181C");

    /// <summary>
    /// Laid over the backdrop image. The nebula is far brighter than any HUD colour here, so
    /// without this the dim text and hairline borders lose their contrast wherever it is bright.
    /// </summary>
    public static readonly Color BgScrim = Color.FromHtml("0A0D0FA6");

    /// <summary>
    /// Mixed over the blurred backdrop inside a panel. The alpha is a mix weight rather than an
    /// opacity — the frosted pane draws opaque — and it is the dial between a readable panel and
    /// a visible nebula: lower lets more of the image through.
    /// </summary>
    public static readonly Color BgGlass = Color.FromHtml("12181CA6");

    /// <summary>
    /// The base graph's own glass: <see cref="BgGlass"/> at a heavier mix and a shade darker. The
    /// graph is the one view whose content is mostly empty space between hairline strokes and
    /// micro text, so at the ordinary weight the blurred nebula's mid-tones sat right behind the
    /// lowest-contrast readings on screen. The image still shows in the margins and in every other
    /// pane; behind the instrument it is reduced to a hint of depth.
    /// </summary>
    public static readonly Color BgGlassDeep = Color.FromHtml("0B0F12E0");

    /// <summary>
    /// A node card's fill, opaque and a step lighter than the glass it stands on, so a card reads as
    /// a raised object above the wiring rather than as a tinted window onto the same backdrop the
    /// routes cross. It was <see cref="BgGlass"/>, which let every route and the nebula show
    /// through at a third strength and left cards dimmer than the lines joining them.
    /// </summary>
    public static readonly Color BgCard = Color.FromHtml("172128");

    /// <summary>
    /// An unbuilt slot's fill: opaque, and darker than the glass, so the slot reads as a recess
    /// cut for something not yet there. It is a fill tone and not a hue — the unbuilt state still
    /// has no colour ramp of its own (see <see cref="UnbuiltModulate"/>). Opaque is the point: the
    /// slot used to be the built card at 40% alpha, fill included, which over a textured backdrop
    /// read as a rendering fault rather than as the player's next goal.
    /// </summary>
    public static readonly Color BgSlot = Color.FromHtml("080B0D");

    /// <summary>
    /// Hover and press fills for a glassed button. A glassed button has no fill of its own — the
    /// pane behind it is the surface — so these only have to read as a state change over it.
    /// </summary>
    public static readonly Color BgGlassHover = Color.FromHtml("1E2A3199");
    public static readonly Color BgGlassPressed = Color.FromHtml("1E2A31CC");
    public static readonly Color Border = Color.FromHtml("1E2A31");

    /// <summary>
    /// A node card's resting border. <see cref="Border"/> is a hairline meant to vanish into a
    /// pane's edge; a card's edge is what separates it from the routes that reach it, and at
    /// <see cref="Border"/> it vanished into those instead.
    /// </summary>
    public static readonly Color BorderCard = Color.FromHtml("2E414D");
    public static readonly Color TextPrimary = Color.FromHtml("8FA3AD");

    /// <summary>
    /// Secondary text that still carries information: captions, units, explanations. About 5.1:1
    /// over <see cref="BgPanel"/> (UX-02), above the 4.5:1 ordinary-text benchmark, because
    /// nearly every caption, hint and refusal on screen is drawn in it. It was <c>4A6270</c>, at
    /// 2.8:1, which made every explanation work to read.
    /// </summary>
    public static readonly Color TextDim = Color.FromHtml("6B8EA2");

    /// <summary>
    /// For what the player may ignore: inactive, empty or optional readings, such as a queued task
    /// not yet started or a "dropped events" marker. About 3.2:1 over <see cref="BgPanel"/>, kept
    /// deliberately below the benchmark so it still reads as receding; text a decision depends on
    /// belongs in <see cref="TextDim"/> or brighter. It was <c>3D525C</c>, at 2.2:1.
    /// </summary>
    public static readonly Color TextFaint = Color.FromHtml("4F6B78");

    /// <summary>
    /// An unbuilt slot's dashed outline at rest. Brighter than <see cref="BorderCard"/>, because a
    /// dash is half gap and reads fainter than a solid line of the same colour, and because this
    /// outline is most of what tells the player where they can build. It aliases
    /// <see cref="TextFaint"/> and is named separately for the reason the flow bands are.
    /// <para>
    /// It must stay below <see cref="TextFaint"/> in this file. Static fields initialise in
    /// declaration order, and an alias declared above its source reads the source's default — a
    /// transparent black — with no warning from the compiler.
    /// </para>
    /// </summary>
    public static readonly Color SlotOutline = TextFaint;

    /// <summary>
    /// The facility's icon on a bare-hull slot, all that slot shows. Quieter than the same icon on an
    /// unbuilt card (<see cref="TextDim"/> under <see cref="UnbuiltModulate"/>), so a slot that can be
    /// built in still draws the eye before one that cannot. It aliases <see cref="BorderCard"/>, and must
    /// stay below it for the reason <see cref="SlotOutline"/> gives.
    /// </summary>
    public static readonly Color BareMark = BorderCard;
    public static readonly Color StateOk = Color.FromHtml("00E5C0");
    public static readonly Color StateWarn = Color.FromHtml("FFB000");
    public static readonly Color StateFault = Color.FromHtml("FF4D4D");

    /// <summary><see cref="StateFault"/> under the pointer (<see cref="ShellTheme.ApplyDestructive"/>): lighter, as a
    /// hovered button is, and still red.</summary>
    public static readonly Color StateFaultLit = Color.FromHtml("FF8080");

    /// <summary>
    /// The active tab, the focused control, the informational status dot and a normally-loaded
    /// edge: "this is the thing that is working, and nothing is wrong with it".
    /// <para>
    /// <see cref="StateWarn"/> used to double as this. It stops here, because a selection
    /// highlight drawn in the warning colour teaches the player that selection means warning.
    /// </para>
    /// <para>
    /// Selection is this colour as a line. As a solid fill it is a panel's main command
    /// (<see cref="ShellTheme.ApplyPrimary"/>), so nothing else may be filled with it at a button's size.
    /// </para>
    /// </summary>
    public static readonly Color Accent = Color.FromHtml("58A6D9");

    /// <summary>
    /// A brighter tier than <see cref="TextPrimary"/>, for card and panel titles and the large
    /// numeric readouts. A title at <see cref="TextPrimary"/> over <see cref="BgGlass"/>
    /// disappears into its own rows.
    /// </summary>
    public static readonly Color TextTitle = Color.FromHtml("D6E4EC");

    /// <summary>
    /// Projected line art, a bot's frame and a mission scene alike: a pale cyan, as a laser projected onto dark glass. Kept
    /// apart from <see cref="Accent"/> on purpose — the art is always on screen, and selection has
    /// to stand out against it, so the two cannot be one colour.
    /// </summary>
    public static readonly Color Projection = Color.FromHtml("9CE6F2");

    /// <summary>
    /// The glow pass under a line that is stroked as a vector, a rock's or a ripple's (<see cref="LaserArt.GlowArc"/>): the
    /// projection colour, at a quarter strength, three times as wide beneath each line. The projection shader's halo cannot
    /// reach a vector, and without this pass one would read as thinner and colder than the artwork it stands beside. Declared
    /// below <see cref="Projection"/>, or it would initialise from a colour not yet set.
    /// </summary>
    public static readonly Color ProjectionHalo = new(Projection, 0.25f);

    /// <summary>
    /// An unselected leader line: the projection colour, quieted, so five guides do not compete
    /// with the drawing they point into. A selected leader uses <see cref="Accent"/>.
    /// </summary>
    public static readonly Color ProjectionGuide = Color.FromHtml("2E5A66");

    /// <summary>
    /// The tones of a replay's lanes (trip simulation spec, Decision 13; look A of <c>docs/art/trip-simulation/</c>): a
    /// flat bar a bot, a tone a kind of span. Each is a colour the feed above already uses for the same thing, so a
    /// lane needs no key to be half read: the art's cyan for the bot at work and dimmed for it on its way, the accent
    /// for a hand-over, and amber, the shell's colour for a wait that may need the player, full for time lost and
    /// dimmed for time spent carrying. A quiet span is an empty slot. Declared below the colours they are made of.
    /// </summary>
    public static readonly Color LaneTravel = new(Projection, 0.30f);
    public static readonly Color LaneWork = Projection;
    public static readonly Color LaneHandover = Accent;
    public static readonly Color LaneLost = StateWarn;
    public static readonly Color LaneBurdened = new(StateWarn, 0.42f);
    public static readonly Color LaneQuiet = BgSlot;

    /// <summary>A flier that is down, to the end of its lane: red, since of all a lane shows it is the one thing the trip does not get back.</summary>
    public static readonly Color LaneFallen = new(StateFault, 0.7f);

    /// <summary>The hairline round a quiet span and round the transits, which are fills too dark to be seen without one.</summary>
    public static readonly Color LaneEdge = BorderCard;

    /// <summary>A mark on a lane and the line of the moment on screen: the brightest thing on the band, on a dark rim.</summary>
    public static readonly Color LaneMark = TextTitle;

    /// <summary>
    /// A changeover on a facility's chart (<see cref="BusyChartView"/>;
    /// <c>docs/superpowers/specs/2027-01-02-changeovers-on-the-busyness-chart-design.md</c>, Decisions 3 and 4): a body much darker than
    /// the work beside it, under a cap brighter than it. By brightness and not by a hue, so the two are told apart at two
    /// pixels a bar and by a player who sees no difference between blue and violet. Not <see cref="StateWarn"/>: a changeover
    /// ends by itself and asks nothing of the player. Declared below the colours they are made of.
    /// </summary>
    public static readonly Color ChartChangeover = new(TextFaint, 0.6f);
    public static readonly Color ChartChangeoverCap = TextTitle;

    /// <summary>
    /// A miner's laser at a rock: the core of its beam, the soft glow about it, and the white-hot point it cuts at, which
    /// three in ten of the specks it throws off still have. Brighter and greener than the art they cross, so the one thing
    /// at work on a stage of outlines is seen first. The glow is <see cref="StateOk"/>'s hue and is declared below it.
    /// </summary>
    public static readonly Color CutBeam = Color.FromHtml("BEFFF0");
    public static readonly Color CutGlow = new(StateOk, 0.25f);
    public static readonly Color CutSpark = Color.FromHtml("D6FFF6");

    /// <summary>
    /// The static field a miner draws dust in along, in <see cref="Accent"/>: blue, so its lines are never taken for the
    /// laser they lie beside.
    /// </summary>
    public static readonly Color CollectorField = Accent;

    /// <summary>
    /// A miner's plume, at the engine and where it has thinned to nothing, and the gas of its small thrusters, which is
    /// unlit and so nearly white.
    /// </summary>
    public static readonly Color Exhaust = new(Color.FromHtml("D6FAFF"), 0.95f);
    public static readonly Color ExhaustEnd = new(Accent, 0f);
    public static readonly Color ThrusterGas = TextTitle;

    /// <summary>
    /// A fight's own (drone swarm spec, Decision 16): the swarm's fliers and what they shoot, in the lit red nothing of ours is ever drawn in; the
    /// ring they watch; and whatever has fallen, of either crew, in the grey of a thing with nobody in it. Our bots are the art's cyan, as every bot is.
    /// </summary>
    public static readonly Color Drone = StateFaultLit;
    public static readonly Color DroneRing = new(StateFaultLit, 0.35f);
    public static readonly Color Wreck = TextFaint;

    /// <summary>A rock's body, dark and all but solid, so what lies behind a rock is behind it and not in it.</summary>
    public static readonly Color RockBody = new(Color.FromHtml("101E26"), 0.92f);

    /// <summary>A bot's body under its lit lines, where it is drawn close: dark and all but solid, so a nearer bot covers a farther one. A little bluer than a rock's, as its lines are.</summary>
    public static readonly Color BotBody = new(Color.FromHtml("12303F"), 0.96f);

    /// <summary>
    /// A line drawn on the lit projector glass, where <see cref="ProjectionGuide"/> all but vanishes:
    /// the launch holoscreen's leader lines, its glass boxes' borders and a closed bay's dashes. The
    /// projection colour at a little over half strength, so it reads against the glass and still
    /// stands back from the drawing and from a selected box's full <see cref="Projection"/> border.
    /// Declared below <see cref="Projection"/>, as every alias of it must be.
    /// </summary>
    public static readonly Color ProjectionLine = new(Projection, 0.55f);

    /// <summary>
    /// The projector glass's fill at its top edge (<see cref="ProjectorGlass"/>): a dark teal that
    /// lets the dimmed shell show faintly through, which is what makes it read as glass and not as
    /// a box. Lighter and more opaque toward the bottom (<see cref="GlassFillLit"/>), where the
    /// emitter's light enters it.
    /// </summary>
    public static readonly Color GlassFill = Color.FromHtml("0F2633A8");

    /// <summary>The glass's fill at its bottom edge, nearest the emitter; see <see cref="GlassFill"/>.</summary>
    public static readonly Color GlassFillLit = Color.FromHtml("16364AD0");

    /// <summary>
    /// The glass's lit edge, a wide soft pass under a hairline in <see cref="Projection"/>. Declared
    /// below <see cref="Projection"/>, as every alias of it must be.
    /// </summary>
    public static readonly Color GlassGlow = new(Projection, 0.16f);

    /// <summary>The faint scanlines across the glass and the grid behind a briefing's drawing.</summary>
    public static readonly Color GlassLine = new(Projection, 0.05f);

    /// <summary>The diagonal sheen across the glass: a reflection, so barely there.</summary>
    public static readonly Color GlassSheen = new(Projection, 0.04f);

    /// <summary>The glass's top rim, where the projected light leaves it: the brightest edge.</summary>
    public static readonly Color GlassRim = Color.FromHtml("DCFAFF");

    /// <summary>The light cone from the emitter up into the glass, fading to nothing at the top.</summary>
    public static readonly Color GlassCone = new(Projection, 0.10f);

    /// <summary>
    /// A drawing coming up off the projector (<see cref="LaserArt"/>): what a line just drawn is heated with, which is the glass's rim
    /// and its brightest colour; the row of light the scan stands on; and the sheet of light that reaches up to it, at its foot
    /// and at the row. The sheet is a little over <see cref="GlassCone"/>, or it would be lost in it.
    /// </summary>
    public static readonly Color ScanHot = GlassRim;
    public static readonly Color ScanRow = new(Projection, 0.34f);
    public static readonly Color ScanFoot = new(Projection, 0.13f);
    public static readonly Color ScanHead = new(Projection, 0.03f);

    /// <summary>The emitter's housing under the glass: a dark bar with a <see cref="ProjectionGuide"/> outline.</summary>
    public static readonly Color EmitterHousing = Color.FromHtml("0E1820F2");

    /// <summary>
    /// A command on the glass (<see cref="ShellTheme.ApplyProjected"/>): the projection colour at a
    /// low mix, so the button is lit glass with a lit border rather than an opaque block on it.
    /// </summary>
    public static readonly Color GlassCommand = new(Projection, 0.14f);

    /// <summary>A command on the glass under the pointer or keyboard; see <see cref="GlassCommand"/>.</summary>
    public static readonly Color GlassCommandHover = new(Projection, 0.26f);

    /// <summary>
    /// The start screen's stars (<c>space_backdrop.gdshader</c>): most in <see cref="TextTitle"/>, the
    /// screen's own white, and about a quarter leaning to <see cref="BackdropStarTint"/>, the
    /// projection's cyan, so the sky and the glass in front of it read as lit by one light. A pure
    /// white star would be the brightest thing on the screen and pull the eye off the menu.
    /// </summary>
    public static readonly Color BackdropStar = TextTitle;

    /// <summary>The tint a share of the stars lean to; see <see cref="BackdropStar"/>.</summary>
    public static readonly Color BackdropStarTint = Projection;

    /// <summary>
    /// The nebula behind a rock field, by <c>NebulaPicture.Hue</c>: cold, violet, ember and green, each the two colours
    /// its clouds are in. Dark enough that a rock's line in <see cref="Projection"/> is brighter than the brightest of them.
    /// </summary>
    public static readonly (Color First, Color Second)[] NebulaHues =
    [
        (Color.FromHtml("185C78"), Color.FromHtml("264078")),
        (Color.FromHtml("463080"), Color.FromHtml("1C5078")),
        (Color.FromHtml("783E22"), Color.FromHtml("4A2656")),
        (Color.FromHtml("106054"), Color.FromHtml("183C60")),
    ];

    /// <summary>How strongly that nebula lies over its panel: the Medium of the three the owner was shown.</summary>
    public const float NebulaStrength = 0.55f;

    /// <summary>
    /// The dust that drifts behind and before a rock field, in the stars' white: the dust a miner cuts is
    /// <see cref="Projection"/>, and this is none of the work.
    /// </summary>
    public static readonly Color BackdropDust = BackdropStar;

    /// <summary>
    /// How hard a transport line is working, reading grey → green → blue → pale blue → red: idle,
    /// plenty of headroom, working, near capacity, stopped. All but two alias another token and
    /// they are named separately anyway — an edge asking for <see cref="StateOk"/> when it means
    /// "low load" is how the rule that nothing outside this file names a colour erodes.
    /// <para>
    /// <see cref="FlowHigh"/> is the other one that aliases nothing. It was <see cref="StateWarn"/>, and
    /// amber means waiting in the shell's vocabulary (UX-04): a conveyor near capacity is the vessel
    /// working well, and drawing it in the colour the status bar uses for ATTENTION taught the player
    /// to stop reading amber (UX-06, issue #80). It is the accent brightened, so a busy line reads as
    /// more of the same healthy flow; not <see cref="Projection"/>, which is the selection halo's.
    /// </para>
    /// <para>
    /// <see cref="FlowIdle"/> is the exception that aliases nothing. It was <see cref="TextDim"/>,
    /// which made a dozen idle routes the brightest, longest marks on the graph: the eye landed on
    /// wiring before it found a facility. An idle route is structure, not a reading, so it sits
    /// below <see cref="TextFaint"/> — present, traceable, and quieter than every card it joins.
    /// A line carrying anything at all jumps to a saturated band, which is the contrast that was
    /// being spent on the idle ones.
    /// </para>
    /// </summary>
    public static readonly Color FlowIdle = Color.FromHtml("3A5260");
    public static readonly Color FlowLow = StateOk;
    public static readonly Color FlowNormal = Accent;
    public static readonly Color FlowHigh = Color.FromHtml("B8DCF2");
    public static readonly Color FlowBlocked = StateFault;

    /// <summary>
    /// A docking clamp on the base graph: the short solid link between a Launch Pad and the hangar
    /// it draws its crew from (launch holoscreen spec, Decision 1). Not a flow colour, because a
    /// clamp is not a line and carries nothing: a bot leaves the hangar and is aboard the craft on
    /// the same tick, and a clamp drawn in a band colour would read as a belt that had failed to
    /// show it moving. Brighter than <see cref="FlowIdle"/> and drawn wider, so it reads as
    /// structure joining two cards rather than as one more quiet route. It aliases
    /// <see cref="TextFaint"/> and must stay below it, or it initialises to transparent black.
    /// </summary>
    public static readonly Color ClampLine = TextFaint;

    /// <summary>
    /// The modulate an unbuilt node draws under: a slot the base graph has authored but nothing
    /// has commissioned yet, such as a Mission Dock before its construction unit arrives. Alpha
    /// only — the RGB channels stay white — so it dims a card or a line as a whole, icon, text,
    /// meters and border alike, without a second colour ramp to keep in step with the built one
    /// every time this file's palette moves. Multiplied against whatever colour a reading would
    /// otherwise draw in, the same way <see cref="IconSlot"/> tints a glyph, rather than replacing
    /// it: an unbuilt facility blocked for a reason still reads as blocked, only fainter.
    /// <para>
    /// On a card it dims the contents, never the frame: the frame stays an opaque
    /// <see cref="BgSlot"/> so the dimmed text is read against a flat surface rather than against
    /// whatever route or nebula happens to be behind it. That is what let it rise from 0.4 to 0.5
    /// without the slot starting to read as built.
    /// </para>
    /// </summary>
    public static readonly Color UnbuiltModulate = new(1f, 1f, 1f, 0.5f);

    /// <summary>
    /// How strongly the demo's briefing frosts the shell behind it, as an alpha-only modulate on a
    /// full-window frost under <see cref="BgScrim"/> (publisher demo D3: the shell behind it dims
    /// and frosts). Partial on purpose: the frost is the blurred backdrop and not a blur of the
    /// shell, so at full strength it would replace the base graph outright, and a directive is read
    /// beside the slot it names.
    /// </summary>
    public static readonly Color ScrimFrostModulate = new(1f, 1f, 1f, 0.5f);

    /// <summary>
    /// A rule block's category in the programming view: control, branch, condition, action.
    /// Category and nothing finer — the same action drawn in two hues would be teaching the player
    /// a distinction the language does not have.
    /// <para>
    /// The colour is redundant by construction: every block also wears its category as a word in
    /// its keyword cap, which is what the rule against state carried by colour alone requires.
    /// </para>
    /// <para>
    /// These three values are read off the concept image with nothing to anchor them, and are
    /// expected to be tuned against the real backdrop, as <see cref="Accent"/> was.
    /// </para>
    /// </summary>
    public static readonly Color BlockControl = Color.FromHtml("1E4A66");

    /// <summary>The alternative path: <c>ELSE IF</c> and <c>ELSE</c>.</summary>
    public static readonly Color BlockBranch = Color.FromHtml("6B4A16");

    /// <summary>Every command. See <see cref="BlockControl"/> for the rule these four follow.</summary>
    public static readonly Color BlockAction = Color.FromHtml("2A4A2E");

    /// <summary>
    /// A condition's slot strip. It aliases <see cref="Border"/> and is named separately anyway —
    /// a block asking for <see cref="Border"/> when it means "this is a condition" is how the rule
    /// that nothing outside this file names a colour erodes.
    /// </summary>
    public static readonly Color BlockCondition = Border;

    /// <summary>Bar troughs, and bar fills at 6px height or above.</summary>
    public const int RadiusSm = 2;

    /// <summary>Buttons, tabs, chips, badges and item rows.</summary>
    public const int RadiusMd = 4;

    /// <summary>Panes, boxes, node cards and the legend.</summary>
    public const int RadiusLg = 8;

    /// <summary>
    /// The mark and the space of a dashed outline: what an unbuilt node card and an unbuilt route
    /// are drawn with, through <see cref="ShellTheme.DrawDashedPolyline"/>. Two values rather than
    /// one because a mark the same length as the space between marks reads as a worn solid line
    /// rather than as a deliberate one — the longer stroke is what says "authored, not yet made".
    /// They are the pair <see cref="UnbuiltModulate"/> does not have to become a second colour ramp
    /// to say the same thing: unbuilt-ness is carried by alpha, by a dash and by a word, and by no
    /// hue of its own.
    /// </summary>
    public const int DashLength = 6;

    /// <summary>The gap between marks. See <see cref="DashLength"/> for why it is its own value.</summary>
    public const int DashGap = 4;

    /// <summary>
    /// A docking clamp's stroke (<see cref="ClampLine"/>). Twice a working route's, because a clamp
    /// is short and has no arrowhead, band or word to be told apart by: its width is what says it
    /// is a fixed joint and not a line.
    /// </summary>
    public const int ClampWidth = 4;

    /// <summary>
    /// The selection halo's core stroke around a node card, in <see cref="Projection"/>. A soft
    /// pass three times as wide goes beneath it in <see cref="ProjectionHalo"/>, as under a laser
    /// trace, so the halo reads as light around the card and not as a second border.
    /// </summary>
    public const int HaloWidth = 2;

    public const int SpaceXs = 2;
    public const int SpaceSm = 4;
    public const int SpaceMd = 8;
    public const int SpaceLg = 12;
    public const int SpaceXl = 16;

    /// <summary>
    /// Pane padding and the gaps between top-bar groups. A separate step rather than a stretched
    /// <see cref="SpaceXl"/>: a scale whose largest value covers both a row gap and a pane inset
    /// has stopped meaning anything.
    /// </summary>
    public const int Space2Xl = 24;

    /// <summary>
    /// Captions and the small readings on cards. Up from 9 (UX-02), at which the explanations beside
    /// every number were visible rather than readable, and up again from 10 after a playtest at
    /// 1536x864 (a 1080p laptop at 125%), where the stretch draws 10 at 8 px and the inspector's
    /// rows and the cards' second lines were the text a newcomer squinted at most. A step at a
    /// time, because the graph's cards are fixed cells (<c>GraphGeometry.CellWidth</c> ×
    /// <c>CellHeight</c>) and their contents are sized at this; further enlargement is the
    /// interface scale setting's job.
    /// </summary>
    public const int FontMicro = 11;

    /// <summary>
    /// A bot's name beside its lane once the lanes are thin (more than four bots, at nine units apart): text
    /// under <see cref="FontMicro"/>, because a name a line of micro tall would lie over the name under it. The name is
    /// also in every line of the report and every tooltip, so this size only says which lane is whose.
    /// It is also as far as <see cref="ShellTheme.FitType"/> shrinks a card's name before it cuts it.
    /// </summary>
    public const int FontLaneCompact = 9;

    /// <summary>Body text and controls. Up from 11, then 12, for the reasons
    /// <see cref="FontMicro"/> gives.</summary>
    public const int FontBody = 13;
    public const int FontHeading = 14;

    /// <summary>
    /// A command button's least height (<see cref="ShellTheme.ApplyPrimary"/>, <see cref="ShellTheme.ApplySecondary"/>): BUILD,
    /// LAUNCH, UNLOAD TO HOLD and a plate's CONTINUE. At a row's height BUILD was a small box a playtester
    /// had to hunt for under the readings above it.
    /// </summary>
    public const int ActionButtonHeight = 34;

    /// <summary>A command button's least width; see <see cref="ActionButtonHeight"/>.</summary>
    public const int ActionButtonWidth = 150;

    /// <summary>
    /// A story plate's sentences. The plate is the one screen with nothing on it but a drawing and
    /// its words, and at body size in the prose face the words were the hardest text in the game to
    /// read, under the brightest art in it, which a playtest named first.
    /// </summary>
    public const int FontPlate = 20;

    /// <summary>
    /// A briefing's hint and objectives on the projector glass: between body and
    /// <see cref="FontPlate"/>, because they sit beside the body at plate size and at body size they
    /// read as footnotes to it, which a hint the presenter has just asked for is not.
    /// </summary>
    public const int FontBriefing = 16;

    /// <summary>A briefing's title on the projector glass: the one line read from across a meeting room.</summary>
    public const int FontHeadline = 24;
    public const int FontNumeric = 22;

    /// <summary>The operational-time readout in the top bar. One instance, deliberately.</summary>
    public const int FontDisplay = 26;

    /// <summary>The game's name on the start screen's glass, the one word on it read before anything else.</summary>
    public const int FontTitle = 56;

    /// <summary>
    /// A start-screen command's least size: the briefing's projected command, larger, because these
    /// are the screen's only controls and a column of them reads as a menu only when they are equal.
    /// </summary>
    public const int StartCommandWidth = 300;

    public const int StartCommandHeight = 44;

    /// <summary>
    /// The console's three typefaces, IBM Plex under the SIL OFL 1.1 (<c>assets/fonts/OFL.txt</c>).
    /// Chosen by the project owner from a blind trial of eight candidates on the shell's own cards,
    /// status bar, inspector and log (issue #3). Godot's built-in Open Sans was the baseline.
    /// <para>
    /// Three roles rather than one face everywhere, because the trial showed them that way.
    /// <b>Labels</b>, the uppercase captions most of the console is made of, are Sans Condensed
    /// SemiBold. That is the theme's default font, so a label needs no marking. The condensed width
    /// is what keeps a caption inside a 220 px card. <b>Prose</b>, the few real sentences, is the
    /// same family at Regular, because a sentence in SemiBold reads as shouted. <b>Values</b>,
    /// readings that change while the player watches, are Plex Mono Medium. A fixed-width digit
    /// cannot jitter a counter sideways, and that is the whole of UX-02's tabular-numerals ask.
    /// </para>
    /// <para>
    /// Paths, not loaded fonts, so this file stays the plain table of constants it is.
    /// <see cref="ShellTheme"/> loads them, and is the only thing that does.
    /// </para>
    /// </summary>
    public const string TypefaceLabel = "res://assets/fonts/IBMPlexSansCondensed-SemiBold.ttf";

    /// <inheritdoc cref="TypefaceLabel"/>
    public const string TypefaceProse = "res://assets/fonts/IBMPlexSansCondensed-Regular.ttf";

    /// <inheritdoc cref="TypefaceLabel"/>
    public const string TypefaceValue = "res://assets/fonts/IBMPlexMono-Medium.ttf";
}
