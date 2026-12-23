# The Mission Monitor and the mission animation

Loaded when working under `dimenship/scripts/ui/missions/`. Its timing and pose rules are `src/Dimenship.ShellModel/Missions/` and `Demo/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

- **The console's default panel is the Mission Monitor, titled Missions** (`mission_monitor`,
  `docs/superpowers/specs/2026-12-13-mission-monitor-dock-design.md`), and it shows every craft away
  in any campaign. `MissionMonitorPanel` is a row: the featured feed takes the width, and every other
  feed is a square `MissionCard` at the right edge. There is a feed per Launch Pad with something to
  show whose space is ready (`MissionMonitorModel.ReadyPads`; a bare pad has none, and selecting it
  features nothing), in the pads' declaration order (named `PAD 1`, `PAD 2` by that order), and one for events,
  always last. What is featured, whether the player chose it, which landings were seen and how many
  events are unseen are `ShellModel`'s `MissionMonitorModel`, parked on `ShellContext.MissionMonitor` (a demo jump clears
  it). The model features a new launch on its own only over an events feed the player did not
  choose, and a launch it keeps as a card is marked News until featured. Leaving a pad's feed for
  EVENTS after its trip has landed is not a choice, so the next launch takes the main space again;
  leaving a trip still under way is. **A demo jump mounts the console's panel afresh**
  (`ShellRoot.ClearParkedSession`, after clearing the model), so the panel never tells one world from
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
  in words, never the log's line**: `EventNews.IsNews` is a launch, landing or cancel, a facility built, a space made ready (`SpaceReady`; starting one is not news),
  an order done, the story moving on and a frozen belt, and nothing routine (runs,
  hauls, jobs, waits), and the count is of news only. They once showed the log's own
  line, `T+00:06:43 LAUNC DOCK_A mission=0.001`, under a count of every event, which read `76 NEW` over
  the extractor's runs through a quiet demo. A sentence names labels (`Launch Pad 1 launched to the
  Shallow Rift`; on the pad's own feed, `Launched to the Shallow Rift`) and carries no tick. `LatestNews`
  is kept on the model because the snapshot's recent events are a window routine work scrolls a landing
  out of. **The log has two levels, and info is the default** (`ShellContext.Verbose`, session-lifetime, off on every new shell): at info it lists news alone, each line its time and `EventNews.Sentence` in `Tag`'s colour, and its VERBOSE toggle beside the filters brings back every event in the kernel's own terms with the dropped count. The same flag is the shell's one switch for a developer's readings: the status bar's `tick N` and `STRATUM N-2 (fixed)` and the schematic id after an unbuilt slot's REQUIRES show only at verbose. A schematic has no player-facing label in content, so the shell words it from what it makes (`Labels.Makes`, `Labels.Recipe` over `RecipeWords`) at either level. `event_log` stays
  registered, so a saved layout that chose it keeps it. **The featured feed (`MissionFeedView`) fills
  its view and is never letterboxed**: the scene's window is `PointOfInterest.Frame` of the view's
  own shape around `MissionScene.Focus` as a trip is bound, never taller than the scene's `viewHeight`
  (the Rift's is 200 of its 300 units, so its small miner reads). **After that the camera stands still
  while the focus is a quarter of the window (`FollowMarginPermille`) inside every edge, and follows
  only when it comes nearer one** (`PointOfInterest.Follow`, per axis, just far enough), easing there
  by `1 - 0.5^(StepMs / 120)` of the gap per frame and snapping on a new trip: a camera that kept the
  drone centred moved with every step it took. What it follows is `MissionScene.Focus`. A card is still `Frame` around `Focus`, centred, because it is a still.
  On a resize the window takes the new shape in the same frame and keeps its corner. The scene is
  traced on as the trip is bound, and its rock actors fade in over the trace's last 150 ms. **The Rift is drawn as mining**
  (`docs/superpowers/specs/2026-12-14-rift-mining-animation-design.md`): each rock the run cuts is cut in two,
  broken to shards that fly into the miner's mouth, and gone as the miner turns for home; the laser
  cuts the piece nearest the mouth and the spall streams from the pieces; the collector's mouth glows
  while it gathers, a load rides lit in the cone on the way home, and unloading ends with a pulse into
  the craft (those three draw in a marks layer over the actors, the flame, laser and spall under them).
  The craft shifts in at its station under a contracting ripple, the drive fading in before the hull,
  and out the same way reversed; a lit arc turns on the station's ring while it waits or fades behind
  the craft. On station the drive turns about once in 40 s, spinning up during a shift, and the six
  emitters pulse one after another every 3 s. The rocks' turning, the drive, the arc and the emitters
  run on the feed's frame time (`Spinning`), keep going while paused, hold still under reduce motion,
  and are still on a card. A miner under 12 pixels on screen (`MissionScene.LocatorPx`, a card under
  about 100 square) is a locator, a lit dot in corner brackets, with no marks.
  Its readings sit on `ShellTheme.Scrim()` strips: a header (pad, site, phase or ALARM or RECORDING, the rocks cut
  and kilograms landed (`TripHeader.Progress`), and HOME IN as a `Value`), the cargo bar (`MissionProgress`'s landed of
  the hold, or the trip's share at a timed site) and a ticker of the latest news whose subject is the pad. A trip with no
  `TripClock` moment (cancelled while preparing) reads `PAD 1 · SHALLOW RIFT · CANCELLED` with no
  HOME IN and an empty bar over its last frame, and binding a trip clears every reading first, so
  no header or ticker outlives its trip. Together they take at most
  20% of the view's height; the bottom strip is dropped first, then the header. **A card is calm**: a
  `MissionScene` with `Traced = false`, cropped to its own square around the focus, presented only
  when its standing (mission, phase, rocks cut, attention) changes, with the phase word, a thin trip
  bar and an attention dot (News `TextPrimary`, Waiting `StateWarn`, Trouble `StateFault`). Its side is
  the row's height, at most 180, shrinking to fit 40% of the width down to 96; below 96 it keeps its
  words only. The cards sit in a plain `Control` that the panel lays out, never a box, because a box
  would feed their size back as the row's minimum and the console could not be dragged shorter. The
  featured trip is presented every frame with `TripClock.Of` over the delivered tick and
  `ShellContext.TickPhasePermille`, the one place the driver's float becomes the trip clock's integer. **The feed is drawn between permilles**: it hands
  `TripClock.PhaseSubPermille` to `MissionScene.Present` and so to `StagePose.At`, which reads the way through an event to a
  thousandth of a phase permille (a permille of the Rift's work is 32 ms at ×5, and a flight stood still a frame in every
  few), and `MissionScene` stands actors and their marks on `AtExact`, the leg's point unrounded, where the whole scene
  units of `At` hopped two or three pixels at a time; the camera, a card and a rock's cut face keep whole units.
  **A field trip is drawn on the kernel's clock, as its run flies it** (mining bot programs spec, Decision 9):
  `DemoTimelines.Rift(run)` lays one lane per bot from the run's legs and `RockWear.At(moment, run)` wears the rocks,
  so every miner is where the kernel has it, a bot that waits at a taken rock is seen hovering there facing it, and a
  paused, resumed or sped-up feed keeps no clock of its own. `PacedSortie`, which drew a sortie in real seconds
  whatever the trip's length, went with the sorties; a fast trip is fast on screen. Once the trip is `Delivered` the
  featured feed shows the run's report in a scrim strip standing on its footer
  (`MissionMonitorModel.ReportOf`: `BOT 2 WAITED 16 S AT ROCK 1: BOT 1 WAS CUTTING IT`, `THE HOLD IS FULL`), while the
  header, report and footer together fit 45% of the view's height, and until the pad's next trip. There is no beat queue: the departure and landing are the kernel's own
  moments, and a pass the clock has left is never drawn, so none can play stale. A card is a still of
  the kernel's moment and is never paced.
  **`MissionScene` draws a miner per lane** (spec Decision 6): `SetCrew` builds a `CrewLane` (a glyph, a marks
  layer for plume, laser and spall, a cargo marks layer and a locator) for each lane past the first when a
  trip binds, sized to `timeline.FurtherLanes`, and frees them when a later bind has fewer, never per frame.
  Further actors are inserted over the first bot, their marks under every actor and their cargo marks
  under the alarm ring, so a plume never covers a hull, and each miner's laser, plume, load and locator
  follow its own pose, facing and rock; a load rides home to `dock` or any `dock_{n}`. With one lane no node is added and the
  calls are step A's. **The camera follows lane 0 only** (Ruling TB6-1): `MissionScene.Focus`, the feed's
  window and a card's crop are unchanged, because the spec asks for a miner per bot and not a reframed
  camera, and the wide feed shows both rocks at the shipped sizes. The cost is that on a narrow feed or a
  card, which is a calm still, the second miner may be out of frame while the words say `2 BOTS`. `MissionMonitorPanel.FeaturedTrip` is for the demo (its `TripFeatured` port, above). The default
  layout opens the console at about 250 pixels at 1536x864 (`ConsoleSplitOffset` 196, measured on
  screen); a saved layout keeps its own, and the demo raises it to 40% of the window while a trip
  plays.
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
  and does not follow her behind the wall (`CleanerErrand.Middle`).
  Once the bot is home the corridor stays as the work left it (`StagePose.CovertDone`), or the wedged door would shut by itself. `GhostCraft` is drawn before the scene, so the wall is over it. The
  sidecar's `focusY` fixes the window's height on the wall and the camera follows along x only. **While the bot records, the
  camera holds the bot and what it films together** (`CovertActors.InView`, `PointOfInterest.Hold`), so it pans to the lab's
  door before the cleaner opens it and goes back west with her; a feed too narrow for both keeps to the bot, and a card is centred
  on it as ever.
- **To see the trip without playing to it**: `godot --path dimenship -- --trip-stills DIR [EVERY [FROM TO [HEIGHT]]]` (a window is
  needed; `TripStills`) saves the feed over a card, in permille of the work, at a height in pixels if one is given.
- **Any trip that is home can be played again** (`docs/superpowers/specs/2026-12-23-mission-replay-design.md`). A trip's
  line in the log links to it: a launch's and a landing's at either level, and every line of the log's `missions` filter,
  which reads the mission records (`TripLog`) and not the journal, whose 512 events lose a launch in about two hours.
  The link is `REPLAY`, or `WATCH` for a trip still away, and goes through `ShellActions.MissionRequested`, which opens the
  console on this panel first when it shows something else. `MissionReplayView` stands in the main space over whatever is
  featured, with every feed a card beside it, and has a `MissionFeedView` of its own, because a feed is bound by mission
  id and the last trip home and its replay share one. Its time is `MissionReplay`'s and never the vessel's, so it plays
  while the game is paused. Featuring a feed closes it, the demo's `FeatureTrip` included, so in the campaign a launch
  takes the space from a replay and in Sandbox it waits as a card. `EventLogPanel.Write` leaves unchanged text alone:
  setting it scrolls the log and drops the link under the pointer.
- **The corridor draws the drone's sight and a hiding bot** (`MissionScene.Sight`, `Cloak`). The sight is a
  faint wash with dashed edges and a floor bracket, `SceneArt.PatrolSight` canvas units either side of the
  patrol (the sidecar's `patrolSight`, 335: the resolver's 20 m at the drawing's scale, which
  `TheCorridorsPatrolSight_IsTheDronesSight_AtTheDrawingsScale` holds to the corner and the watch), under
  every actor, `StateWarn` while quiet and `StateFault` while the alarm rings, so a spotted bot is
  seen caught inside it and the uploaded mission's waits outside it. A scene with no `patrolSight` draws none. The bot
  has its own projection material (the shader discards a modulate, and the patrol and cleaner share the
  glyphs'), and while `MissionTimeline.HiddenPermille` says it hides it is drawn at 30% of its strength
  with a slow shimmer on the feed's frame time, still on a card and under reduce motion. Translucency was
  chosen over an outline-only or dithered glyph, which would need a second drawing of every bot.
