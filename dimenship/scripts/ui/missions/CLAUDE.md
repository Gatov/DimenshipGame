# The Mission Monitor and the mission animation

Loaded when working under `dimenship/scripts/ui/missions/`. Its timing and pose rules are `src/Dimenship.ShellModel/Missions/` and `Demo/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

- **The console's default panel is the Mission Monitor, titled Missions** (`mission_monitor`,
  `docs/superpowers/specs/2026-12-13-mission-monitor-dock-design.md`), and it shows every craft away
  in any campaign. `MissionMonitorPanel` is a row: the featured feed takes the width, and every other
  feed is a square `MissionCard` at the right edge. There is a feed per Launch Pad with something to
  show whose space is ready (`LaunchPads.Ready`; a bare pad has none, and selecting it
  features nothing), in the pads' declaration order (named `PAD 1`, `PAD 2` by that order), and one for events,
  always last. What is featured, whether the player chose it, which landings were seen and how many
  events are unseen are `ShellModel`'s `MissionMonitorModel`, parked for the world's lifetime (a demo jump clears
  it). The model features a new launch on its own only over an events feed the player did not
  choose, and a launch it keeps as a card is marked News until featured. Leaving a pad's feed for
  EVENTS after its trip has landed is not a choice, so the next launch takes the main space again;
  leaving a trip still under way is. **A demo jump mounts the console's panel afresh**
  (`ShellRoot.ClearParkedWorld`, after clearing the model), so the panel never tells one world from
  another: mission ids come from the saved ledger, and a relaunch after a jump back re-mints the old
  id, which a panel kept across the jump would draw as the old trip. **A click on a card features it**, and a pad's card also selects the pad through
  `ShellActions.SelectionChanged` and asks for the inspector through `InspectRequested`, as the graph
  does, so the inspector shows the pad whose craft is on screen. **Selecting a pad elsewhere features its feed**, because
  `ShellRoot`'s `SelectionChanged` calls `PanelBase.OnSelectionChanged` on the console's panel
  (a no-op by default), which the Missions panel answers even when the value is unchanged (the
  graph reports a click on the pad already selected). The events feed in the main space is an
  `EventLogPanel` built `embedded`, which gives it no frost or chrome of its own. As a card
  it shows `MissionMonitorModel.UnseenEvents` (the count since the log was last featured, kept on the
  model so a console panel switch does not restart it) and `LatestNews`, worded by `EventNews.Sentence`
  and coloured by `EventLogPanel.Tag`, the log's own table. **The card and a pad feed's ticker show news
  in words, never the log's line**: `EventNews.IsNews` is a landing or cancel (a trip is news once, as it ends; the launch is `IsPadNews`, for its own pad's ticker only), a facility built, a space made ready (`SpaceReady`; starting one is not news),
  an order done, the story moving on and a frozen belt, and nothing routine (runs,
  hauls, jobs, waits), and the count is of news only. They once showed the log's own
  line, `T+00:06:43 LAUNC DOCK_A mission=0.001`, under a count of every event, which read `76 NEW` over
  the extractor's runs through a quiet demo. A sentence names labels (`Launch Pad 1's craft is home from the
  Shallow Rift`; on the pad's own feed, `Home from the Shallow Rift`) and carries no tick. `LatestNews`
  is kept on the model because the snapshot's recent events are a window routine work scrolls a landing
  out of. **The log has two levels, and info is the default** (`LogLevel`, parked for the session, off on every new shell): at info it lists news alone, each line its time and `EventNews.Sentence` in `Tag`'s colour, and its VERBOSE toggle beside the filters brings back every event in the kernel's own terms with the dropped count. The same flag is the shell's one switch for a developer's readings: the status bar's `tick N` and `STRATUM N-2 (fixed)` and the schematic id after an unbuilt slot's REQUIRES show only at verbose. A schematic has no player-facing label in content, so the shell words it from what it makes (`Labels.Makes`, `Labels.Recipe` over `RecipeWords`) at either level. `event_log` stays
  registered, so a saved layout that chose it keeps it. **The featured feed (`MissionFeedView`) fills
  its view and is never letterboxed**. **A trip to a field is shown in one frame that holds everybody**
  (`docs/superpowers/specs/2026-12-31-trip-camera-design.md`): the craft's station until it arrives, then the craft and all there is at the site, and wider when a bot or a drone comes
  near its edge, up to twice as high, never closer again. `TripCamera` says what has to be held, from the ticks past alone, so a replay, a scrub and a feed opened late show the frame the
  live feed had; `TripFrame` is the arithmetic, `MissionScene.FrameFor` hands it over, and `FrameEase` eases to it, cutting on a new trip, a jump, a new size and under reduce motion, and never because a strip came or went (`Relayout`): the verbose rows come in the frame the craft arrives. Nobody is followed. A tenth of the
  height is kept clear at the top and at the bottom for the strips, fixed and not measured, since a strip that comes and goes would move the camera.
  **A zoom lays nothing out** (`MissionScene.Look`): the artwork and the glyphs are scaled as they were rasterised, through one unrounded `SceneFit`, and laid out once when the camera has settled. What moves stands in a
  `Node2D`, because Godot puts an unturned control on whole pixels, and the actors would slip against the artwork.
  **The corridor's camera is on its one bot**: `PointOfInterest.Frame` around `MissionScene.Focus` as the trip is bound, no taller than the scene's `viewHeight`, and after that it stands still while the
  focus is a quarter of the window (`FollowMarginPermille`) inside every edge and follows only when it comes nearer one (`PointOfInterest.Follow`), easing by `1 - 0.5^(StepMs / 120)` of the gap a frame.
  On a resize either takes the new shape in the same frame. **The scene comes up off the projector as the trip is
  bound, and all that stands on it by the same row** (`MissionScene.Scan`; `docs/superpowers/specs/2027-01-02-scan-reveal-design.md`, Decisions 4 and 5): the scan runs over the window
  and not the artwork, and is stood again whenever the camera moves. Every actor, rock and mark is a child of `_stage`, which `_cut` clips at the row, so a **new actor goes in `_stage`**
  or it shows over the row with no light on it; one drawn through `ProjectionGlow` is heated too, by a line in `Scan`. The covert bot must be, as one light of a row. The
  readings and the pick wait for `SceneWhole`. Reduce motion and a card (`Traced = false`) show the scene whole and cold. **The Rift is drawn as mining**
  (`docs/superpowers/specs/2026-12-14-rift-mining-animation-design.md`, its rocks replaced by
  `2026-12-23-seeded-rock-field-design.md`, Decision 10). **Its rocks are the bound trip's** (`MissionScene.Bind` takes the
  mission), each one pebble whose shape, spin and size are `RockLook`'s: it shrinks as it is cut and is gone at nothing. A
  scene bound with no trip, the launch screen's, draws the artwork and no rocks. **Two clocks**: what the trip does is a function of its moment, so a pause holds it and a scrub draws it right both ways
  (`CuttingDust`, the dust and a gone rock's puff; `ThrusterPuffs`; `StageMarks.HotSpot` and `FieldCurve`), under reduce
  motion too; what decorates runs on frame time (the turning, the laser's shimmer, the scan ring). Every speck is asked
  for by index as it is drawn, so a frame of dust makes no garbage. One puff a rock, at `FieldRun.GoneAt`, thinning by
  `MissionTimeline.SinceArrival`, which goes on past the work. **The rocks are stroked as lines** (`RockField`, over
  `MissionArtLibrary.Rock`'s traced pebble) and not drawn from textures through the projection shader: a texture's lines
  shrank with the rock, the shader's one tint a node could not bring rocks up one by one, and rasterising a field held up
  the frame the craft arrived in. A rock outside the control is not stroked. **A speck, a mote and a star are a soft texture
  (`SoftDots`) and never `DrawCircle`**: an antialiased circle is a polygon and a draw of its own. The rocks and the readings are in `MissionScene.Field.cs`, the rest of the scene in
  `MissionScene.cs`. **A bot collects the dust it cuts before the cut is over**: a speck flies 2 to 4 ticks, or what is left
  of the cut if that is less (`CuttingDust.At` takes the cut's length), because most cuts last 1 to 4 ticks and what is
  still flying when the laser goes out vanishes with it. The laser wanders the outline the rock
  has at that moment and the dust streams from it; the collector's mouth glows
  while it cuts, a load rides lit in the cone while the bot flies with anything aboard, and unloading ends with a pulse into
  the craft (those three draw in a marks layer over the actors, the flame, laser and dust under them).
  **The feed reads out each rock's kilograms and each bot's cargo** (`Readings`, `MissionScene.Read`), over every actor: each
  takes the first of its places clear of the bots at rest, the cuts, the feed's strips (`MissionScene.Covered`) and its
  sides (`StageMarks.FirstClear`), because two bots at one rock stand a bot's width apart, and a weight clear of the other weights, the heaviest rock's first (`StageMarks.PlaceWeights`). A rock with no clear place shows
  no weight, since one cut at an edge is a wrong number; a bar then takes the first in sight. A weight is never under 9 pixels, and all are left off where the miners are
  too small to be drawn. A card has no dust, puffs, field, readings or ring.
  **The craft is never wholly there** (`docs/superpowers/specs/2026-12-31-craft-half-there-design.md`): the hull and the drive are drawn at
  `CraftCopy.Hull`'s strength and never move, because the docks, the lights and the flights are placed by them, and `_echo` drifts behind them. The corner
  lights read how far the hull has shifted in (`_hullIn`) and never how strongly it is drawn, or they would dim with it. To compare stills of either, run with `--fixed-fps 60`: the drift is on frame time.
  The craft shifts in at its station under a contracting ripple, the drive fading in before the hull and its echo,
  and out the same way reversed; a lit arc turns on the station's ring while it waits or fades behind
  the craft. On station the drive turns about once in 40 s, spinning up during a shift, and the six
  emitters pulse one after another every 3 s. The rocks' turning, the drive, the arc and the emitters
  run on the feed's frame time (`MissionScene.Live`, which only a feed is), keep going while paused, hold still under reduce motion,
  and are still on a card. A miner under 12 pixels on screen (`MissionScene.LocatorPx`) is a locator, a lit dot in corner brackets, with no marks.
  Its readings sit on `ShellTheme.Scrim()` strips: a header (pad, site, phase or RECORDING, the
  kilograms landed and aboard (`TripHeader.Progress`), and SITE IN then HOME IN as a `Value`, `TripClock.Countdown`), the cargo bar (`MissionProgress`'s landed of
  the hold, the trip's share at a timed site, or `TO SITE`, the way there, while a field is unseen) and a ticker of the latest news whose subject is the pad. A trip with no
  `TripClock` moment (cancelled while preparing) reads `PAD 1 · SHALLOW RIFT · CANCELLED` with no
  HOME IN and an empty bar over its last frame, and binding a trip clears every reading first, so
  no header or ticker outlives its trip. Together they take at most
  20% of the view's height; the bottom strip is dropped first, then the header. **A card is calm**: a
  `MissionScene` with `Traced = false` and `Simple = true`, which draws each bot out as a bright dot and each drone that flies as a red one, in the trip's own frame for its square, between its two strips. It is presented
  when its standing (mission, phase, kilograms landed) changes and, for a trip to a field, every 1.5 s of frame time while the clock runs: it steps and never plays. It has the phase word, a thin trip
  bar and an attention dot (News `TextPrimary`, Waiting `StateWarn`, Trouble `StateFault`). Its side is
  the row's height, at most 180, shrinking to fit 40% of the width down to 96; below 96 it keeps its
  words only. The cards sit in a plain `Control` that the panel lays out, never a box, because a box
  would feed their size back as the row's minimum and the console could not be dragged shorter. The
  featured trip is presented every frame with `TripClock.Of` over the delivered tick and
  `ShellContext.TickPhasePermille`, the one place the driver's float becomes the trip clock's integer. **The feed is drawn between permilles**: it hands
  `TripClock.PhaseSubPermille` to `MissionScene.Present` and so to `StagePose.At`, which reads the way through an event to a
  thousandth of a phase permille (a permille of the Rift's work is about 45 ms at ×5, and a flight stood still a frame in every
  few), and `MissionScene` stands actors and their marks on `AtExact`, the leg's point unrounded, where the whole scene
  units of `At` hopped two or three pixels at a time; a frame's goal and a rock's cut face keep whole units.
  **A field trip is drawn on the kernel's clock, as its run flies it** (mining bot programs spec, Decision 9):
  `SiteTimelines.Rift(run)` lays one lane per bot from the run's legs and `FieldRun.Left` says what each rock has at the
  same instant (`MissionTimeline.WorkAt`), so every miner is where the kernel has it, and a
  paused, resumed or sped-up feed keeps no clock of its own. `PacedSortie`, which drew a sortie in real seconds
  whatever the trip's length, went with the sorties; a fast trip is fast on screen. Once the trip is `Delivered` or `Lost` the
  featured feed shows the run's report in a scrim strip standing on its footer
  (`MissionMonitorModel.ReportOf`: `HM-K8 AND HM-B3 SPLIT ROCK 3: 350 KG EACH`, `THE HOLD IS FULL`), its lines side by side in as few columns as fit (a
  two-bot trip on Nearest Rock leaves two to eight), while the
  header, report and footer together fit 45% of the view's height, and until the pad's next trip. A report too long for that leaves out its middle and counts
  it (`ReportLine.LeftOut`, `3 MORE LINES`), keeping its first line and its end, where a fight's bill stands; it was hidden whole, which hid the longest fights. Its first line sets the trip
  beside the last to the same site with as many bots (`MissionMonitorModel.Compared`: `HOME IN 2:51. LAST TRIP WITH 2 BOTS: 3:15`),
  and is absent on a first trip and in a replay (`MissionMonitorModel.LiveReportOf`). **The feed is a reconstruction and says so**: `RECONSTRUCTED FROM BOT LOGS` stands in the
  header of a view at least 640 wide, because only logs cross between strata while a craft is out and a recording comes home
  with the bot (`docs/design/world-rules.md` §4.3), which is why the scene is a drawing and no video. There is no beat queue: the departure and landing are the kernel's own
  moments, and a pass the clock has left is never drawn, so none can play stale. A card is a still of
  the kernel's moment and is never paced.
  **`MissionScene` draws a miner per lane** (spec Decision 6): a `CrewLane` is a glyph with a projection material of its own, a marks
  layer for plume, laser and dust, a cargo marks layer and a locator. The scene is made with the first, and `SetCrew` adds the
  others when a trip binds, up to `timeline.Lanes`, and frees them when a later bind has fewer, never per frame.
  Further actors are inserted **under** the first bot, their marks under every actor and their cargo marks
  straight over their own glyph, so a plume never covers a hull and the nearer bot covers all of the farther. A bot from
  any bay past the first is drawn at 82% size and 72% strength, by its bay and not its lane, because each bay flies at its own depth, and each miner's laser, plume, load and locator
  follow its own pose, facing and rock; a load rides home to `dock` or any `dock_{n}`. With one lane no node is added and the
  calls are step A's.
  `MissionMonitorPanel.FeaturedTrip` is for the demo (its `TripFeatured` port, above). The default
  layout opens the console at about 250 pixels at 1536x864 (`ConsoleSplitOffset` 196, measured on
  screen); a saved layout keeps its own, and the demo raises it to 40% of the window while a trip
  plays.
- **A field is unseen until the craft arrives** (seeded rock field spec, Decision 9). The snapshot carries no run and no
  work before that, so a trip is bound with the craft's flight alone, and the feed and its card call `MissionScene.Reveal`
  with every later snapshot: at arrival the scene takes the field, the lanes and the places **where it stands**, with no
  new scan, no camera cut and no reading cleared, and does nothing at any other time. An arrival that is watched is scanned:
  a ring spreads from the craft over a second of frame time and each rock fades in as it passes (`FieldReveal`), a paused
  game included. A moment more than 5 ticks from the last one drawn is a jump and ends the ring. A trip bound after its arrival, a replay scrubbed past it, reduce motion and a card show the rocks at once. A trip first shown after arrival
  has them from its bind. The rocks are drawn by the phase (`TripMoment.FieldSeen`) and never by whether there is a run:
  a replay has its run from the launch and would show its rocks before its craft. A card's words are
  `Labels.ShortPhase`, `WORKING · LANDED 700 kg`: the whole reading was cut at 170 pixels.
- **Behind a field is its own nebula, with stars and drifting dust** (seeded rock field spec, Decision 11;
  `FieldBackdropLayer`, the first child of `MissionScene`, its nearest dust in `Front` over the actors and under the
  readings). It shows from the launch, off `MissionState.FieldSeed`, which is the one use of the seed allowed before arrival:
  its numbers are a stream of their own (`BackdropSequence`), so nothing in it says where a rock is. The nebula and the
  stars are fixed to the view, and the dust slides by the camera's place times its depth. It has frame time of its own, so a
  pause, a speed and a scrub leave it alone; reduce motion holds that time and hides streaks and flashes. A card shows
  nebula and stars, still. The corridor and the launch screen have no field seed and so no layer. **The picture is made
  on a worker thread and no view is ever told it is ready**: a view holds its `NebulaShelf` print and looks at it each frame, so a view
  freed or bound again meanwhile cannot be handed another trip's. Only bytes are made there; the texture is made on the
  main thread. The last four are kept for the process and dropped as the tree's root goes. Colours are
  `ShellPalette.NebulaHues`, in `NebulaPicture.Hue`'s order. **Draw no specks into a field's artwork**: they read as dust a
  miner cut (`TheRiftsArtwork_DrawsNoSpecks`). The rocks' weights are `TextTitle` and not `TextPrimary` because of the
  brightest clouds.
- **The evidence trip has a stage of its own** (`CovertStage`, hosted by `MissionScene`, which leaves its craft, station and
  bot glyphs out at a scene whose sidecar says `craft: "ghost"`). It draws what `CovertActors` reads at the moment and works
  nothing out; frame time is worth a unit or two of hover drift and the ghost's flicker, and none on a card or under reduce
  motion. **The disguise is a light and never a fade**: the bot's dome is a light's outline, stroke and halo included
  (`RigView` sets the halo per piece, since each is rasterised at its own scale), and `CovertStage.Lamp` lights it and every
  light in the row with one drawing. Its lens is drawn at every moment, the one thing that says which light is ours. In flight
  the dome is filled with `BgPanel`, so the wall's lines stop at it; only what it carries mirrors as it turns, because a dome
  mirrored with it shrank to a sliver halfway. **What is past the ripple's line is a clipped container**, whose left edge may
  not start outside the view: one that did drew nothing on a card. `RigView` is one view per colour, because the projection
  shader discards what a part was drawn with. `RecordMark`, the viewfinder, stands on the lab's door until the cleaner comes
  out, on her and her cart while she is there, and then on the stairwell door she wedged, and says the
  recording's time. The wall clock's hands (`ClockHands`, at the sidecar's `clock`) stand at the same time; the artwork's clock has none. **The artwork draws every door shut**, so an
  open one is drawn over it (`Doorways`, and `OpenLeaf` in front of her); she goes out of sight by a clip at the door's open leaf, and the viewfinder stops at that door
  and does not follow her behind the wall (`CovertActors.Middle`). `CovertActors.Viewfinder` is that frame, which the stage draws and the camera holds.
  Once the bot is home the corridor stays as the work left it (`StagePose.CovertDone`), or the wedged door would shut by itself. `GhostCraft` is drawn before the scene, so the wall is over it. The
  sidecar's `focusY` fixes the window's height on the wall and the camera follows along x only. **While the bot records, the
  camera holds the bot and what it films together** (`CovertActors.InView`, `PointOfInterest.Hold`), so it pans to the lab's
  door before the cleaner opens it and goes back west with her; a feed too narrow for both keeps to the bot, and a card is centred
  on it as ever.
- **To see the trip without playing to it**: `godot --path dimenship -- --trip-stills DIR [SITE] [EVERY [FROM TO [HEIGHT]]]` (a
  window is needed; `TripStills`) saves the feed over a card, in permille of the work, at a height in pixels if one is given. A field's
  trip (`shallow_rift`, `ship_wreck`, `lost_freighter`) is two bots' on seed 1, and with no site it is the corridor's.
- **A fight is drawn by one layer over the scene, and the layer decides nothing** (`MissionScene.Fight.cs`; drone swarm spec, Decision 16). Everything it
  strokes is `FightStage.At`'s: the dashed ring, the drones and their numbers, the bots, each shot, each break and fall, the heaps and the dust. A
  bot is two glyphs, `hauler` turned to its nose and `turret` over it turned to its aim, and a drone is one. The
  ship is the artwork's (`ship_wreck.svg`), and `FightStageTests` holds it to where the site puts it. Below a locator's
  size the fliers are dots, as miners are. A lost trip's countdown reads `LOST` and not `LANDED` (`TripHeader.Over`).
- **A bot has two drawings, and its size on the screen chooses** (`docs/superpowers/specs/2027-01-01-bots-drawn-closer-design.md`). From `ClosePx` (32) up a miner and a
  fighter are lines over a solid dark body (`*_lines`, `*_body`), so a nearer bot covers a farther one; under it they are the one silhouette, which reads better there. It is asked
  of the scale the scene was laid out at and never of a zoom's own frame, and of the first bot for the whole crew. The body is a rect of its own, because `projection.gdshader`
  paints all it is given in one colour. A gun is the file named by its fitting's id, else `turret`, so **a new weapon wants a glyph and a row in `MissionGlyphs.Side`**.
  `DrawFlame` is a miner's flame and a fighter's, whose length is `FlierPose.PushPermille`. Drones have none, since red ones would be taken for shots, and no armour
  is drawn, since plates would stay on a bot that has lost them.
- **Any trip that is home can be played again** (`docs/superpowers/specs/2026-12-23-mission-replay-design.md`). A trip's
  line in the log links to it: its landing's at either level (one link a trip; the launch is a line at verbose only, with none), and every line of the log's `missions` filter,
  which reads the mission records (`TripLog`) and not the journal, whose 512 events lose a launch in about two hours.
  The link is `REPLAY`, or `WATCH` for a trip still away, and goes through `ShellActions.MissionRequested`, which opens the
  console on this panel first when it shows something else. `MissionReplayView` stands in the main space over whatever is
  featured, with every feed a card beside it, and has a `MissionFeedView` of its own, because a feed is bound by mission
  id and the last trip home and its replay share one. Its time is `MissionReplay`'s and never the vessel's, so it plays
  while the game is paused. Featuring a feed closes it, the demo's `FeatureTrip` included, so in the campaign a launch
  takes the space from a replay and in Sandbox it waits as a card. `EventLogPanel.Write` leaves unchanged text alone:
  setting it scrolls the log and drops the link under the pointer.
- **A simulation plays as a replay that cannot be taken for a trip**
  (`docs/superpowers/specs/2026-12-27-trip-simulation-and-analysis-design.md`, Decisions 9, 10 and 12; variant B of
  `docs/art/trip-simulation/`). The panel hands `MissionReplayView` the model's `Simulation` beside its `Replay`, and
  everything that marks one is drawn only then: the feed's header opens with a filled `SIMULATION` chip
  (`MissionFeedView.Show(mark:)`), its scene line reads `SIMULATED · NO CRAFT WAS SENT` (`source:`), a dashed edge
  stands round the picture, and its report is that of `SimulatedTrip.Lanes`, the comparison with the trip as flown first and
  every bot named as a virtual one. **The same chip stands in the row of controls, which no size of the view drops**;
  the header goes when the view is short, so the word must not live there alone. The row also carries CHANGE CREW
  (`ShellActions.SimulationRequested(null)`, the setup as it was left) and a GIVE button a gift (`ProgramGift.Of`,
  asked again on every snapshot), disabled with the kernel's reason as its tooltip; a GIVE button clips and shares the
  row's spare width with the scrub, so a long program name cannot widen the console. A real trip's replay offers
  SIMULATE where its line in the log does (`TripLog.CanSimulate`, asked of the trip as the vessel has it and not of the
  replay's record, which is not home until its end), disabled with `SimulationGate`'s tip while the computer's micro-cores
  are not free. CHANGE CREW is never held, since the open simulation has its own.
- **Over the picture of a simulated fight stand its twenty swarms** (`SwarmStrip`; `docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`,
  Decision 6), a numbered button each in its outcome's colour, the words in its tooltip. A press goes through the panel to `MissionMonitorModel.WatchFight`.
  `MissionReplayView.Place` lays it out like the lanes and before them (`ReplayLaneLayout.SwarmLineIn`), so a short console keeps the way to the other fights,
  and `MissionFeedView.Beside` counts it.
- **A replay stands its trip's lanes under the picture, a flown trip's and a simulation's alike** (trip simulation spec,
  Decisions 13 to 15; look A of `docs/art/trip-simulation/`, `lanes-built-*` as built). `ReplayLanesView` draws a
  `ReplayLanes` and decides nothing: what a bot did and when is ShellModel's, every word `ReplayWords`', where a lane, a
  tick, a mark and the legend stand `ReplayLaneLayout`'s, and a tone's colour the palette's (`ShellPalette.Lane…`). It
  asks `LaneLook.ToneOf` and knows no kind of span, so another mode's kinds need no view. It draws `ReplayLanes.All`, a fight's drones under
  its bots, and any lane may be picked, a drone's too.
  - **The lanes are the model's, handed over with the replay** (`MissionMonitorModel.Lanes`, made as a replay or a
    simulation opens and cleared with it). The view makes none: it is freed on every switch of the console's panel, and
    the replay's `Mission` is the trip at the moment on screen, which has no lanes until its end. A trip with no run,
    the corridor's, has none.
  - **The moment's line is a control of its own, moved and never drawn again** (`ReplayLanesView.MomentLine`): drawn
    with the lanes, a playing replay drew every span, name and mark again each frame. The legend is measured once for
    the lanes shown.
  - **A tick stands under the scrub bar's handle for it**: the replay view hands the lanes the scrub's two ends each
    frame (`Between`), since the row's buttons come and go. Names stand left of the scrub's start, the legend right of
    its end. **The scrub gives the legend the room it lacks** (`ReplayLaneLayout.LegendSpare`, through an empty control
    after it in the row): the scrub is the one control that stretches, so the legend's room is otherwise the width of
    the clock and the buttons at any size of window. A legend that still does not all fit is not drawn.
  - **The picture and the lanes share a plain `Control` the replay view lays out, never a box.** In a box the lanes'
    height is a minimum, the console cannot be dragged shorter than it, and the lanes are never given up.
    `ReplayLaneLayout.HeightIn` gives them their whole height or none, so the scene keeps 96 units.
  - **The feed's two strip limits are reckoned over the picture and the lanes together** (`MissionFeedView.Beside`).
    Reckoned over what the lanes leave, the cargo strip goes at the console's usual height and the report with it.
  - A press on a lane is `SeekTick`, and the replay plays or stands as it did; held and moved, it scrubs. A press on a
    mark, or on a line of the report that is about a moment (`MissionFeedView.MomentPressed`), is `SeekTick` and
    `Hold`. A span's tooltip is its kind and length, a mark's its line of the report: the words are
    `ReplayLanes.Tip` and `MarkTip`, and the tick under the pointer `ReplayLaneLayout.TickUnder`.
  - **Only a replay hands the feed lines with a moment** (`ReportLine.At`): such a line is drawn as the log draws a
    link and is the one thing in a feed that takes the pointer. A pad's live feed hands none: its lines are plain labels.
  - `REPLAYED UNDER NEWER RULES` (`MissionReplay.UnderNewerRules`) is a `ShellTheme.DashedChip` in the row where
    SIMULATION stands, its reason the tooltip, and is the scene's line in place of `RECONSTRUCTED FROM BOT LOGS`.
- **Under a replay's lanes one line says what a bot is doing and which rule made it so** (trip simulation spec,
  Decisions 16 and 17; variant A of `docs/art/trip-simulation/`, `reasons-built-*` as built). The view words nothing,
  works no cause out and chooses no bot: `MissionMonitorModel.Said` answers the sentence, the rows, their tones and the
  name to light (from `ReplayReasons`, every word `ReasonWords`'), and `MissionReplayView.Say` asks it again only when
  the tick, the pick, the first lane out, VERBOSE or the lanes' showing changes.
  - **The bot is the one pressed, and before any press the first one out** (`MissionMonitorModel.PickedLane`,
    else `StagePose.LaneOn`, through `MissionFeedView.LaneOn`), so the sentence is never about a bot with nothing to do. Its
    name on its lane is lit behind a pointer (`ReplayLanesView.Mark`): a pick for as long as it stands, any other
    bot only while there is a sentence about it.
  - **A press on a lane, on a mark or on a bot's name picks that bot** (`ReplayLanesView.LanePicked`, told to
    `PickLane`). A press on a name moves nothing, which is how another bot is asked about at the moment on screen.
    Four corner brackets then stand round that bot or drone in the picture (`MissionScene.Picked`, which only a replay sets), and the camera does not move: everybody is in the frame already.
  - **The line has its place wherever the lanes have, and goes with them** (`ReplayLaneLayout.SentenceLine`, inside
    `HeightIn`): empty outside the work, so nothing moves when a sentence comes. It is cut at the view's width and
    never wrapped, and its tooltip is the whole of it. With the lanes given up nothing is asked, the rows included.
  - **At VERBOSE the rocks the pick weighed stand over the picture's foot** (`MissionFeedView.ShowWeighed`,
    `ShellContext.Verbose` read each frame), where the report stands at a trip's end; the two never share the place,
    since rows are of the work and the report of a trip that is home. They take room from the picture alone, a
    column at a time (`ReplayLaneLayout.Verbose`), and where they do not all fit the last cell counts the rocks left
    out: which cells are drawn is `ReplayReasons.Shown`, and the view chooses none. They are drawn as strings on one
    control and build no label. A row is lit by its `RowTone` (`ReasonRow.Tone`): the rock chosen as bright as the
    heading, the refused dim. **The feed is laid out again only when the rows' strip changes height**
    (`WeighedRows.Take`): the heading's tick changes with every tick of a playing replay.
  - A live feed, a card and the corridor's replay have no lanes, so none of this, and `MissionScene.Picked` stays null.
