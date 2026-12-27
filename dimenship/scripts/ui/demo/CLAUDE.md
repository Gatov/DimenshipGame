# The publisher demo (Campaign): overlay, briefings, plates and presenter kit

Loaded when working under `dimenship/scripts/ui/demo/`. The director, beats and objectives are `src/Dimenship.ShellModel/Demo/`; read `src/Dimenship.ShellModel/CLAUDE.md` before changing a beat.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

- **The start screen's Campaign entry is the only way the director runs** (publisher demo spec D5
  and D10; `docs/superpowers/specs/2026-12-14-start-screen-design.md`). The publisher demo *is* the
  story's first campaign: what a player gets from Campaign is what the publisher sees, and the code
  keeps the demo's names (`DemoSession`, `DemoOverlay`, `PublisherDemo`) rather than churn them.
  Campaign is first on the start screen and takes focus. It calls `DemoSession.Request()`, a static
  flag because `ChangeSceneToFile` frees the start screen before the shell exists, and `ShellRoot`
  calls `DemoHost.TakeRequest()`, which reads and clears it, so a spent request can never make a later Free
  play run the beats over a player's own vessel. **What is the presenter's and not the story's
  sits behind `DemoSession.Presenting`**, set for the life of the process by the `--presenter` user
  switch, or by `--rehearse`, whose autopilot presses F8: the presenter kit (F5 to F8) exists only
  then, and **a presenter's Campaign neither reads nor saves `user://layout.json`**, as a rehearsal
  does not, and opens on `LayoutController.Defaults`. A player's Campaign reads and saves the player's
  layout as Sandbox does, with its focus set to the base graph and its console to the Missions panel, open (a saved layout that
  chose the Event Log left a launch with no card and no animation, since a trip is drawn only in Missions), which the first hint names, because
  a Campaign that read the file alone opened on whatever view was last showing (a playtest found
  Robotics). A player's Campaign cannot be saved and resumed mid-story yet: the director's memory is
  not in `WorldState`, and only the checkpoints carry it. A demo shell adds `DemoOverlay` (a `Control` over the shell, never a
  `Window`, for the frost shader's sake) over the shipped vessel: glass briefings, a story
  plate and an objective tracker, all built once. The overlay holds `ShellActions.Suspended`
  while a panel or plate is up and releases it while tracking, and closing settings asks
  `DemoOverlay.HoldsInput` before it releases the flag. As it starts holding, the overlay calls
  `DemoPorts.MakeWay`, which the shell binds to an open launch holoscreen's own `Close()` (Ruling
  F-3), so a beat completing under the screen raises its briefing in sight and the keys pass on as
  every close passes them. The plates' sentences (intro,
  lead) and the three chats with Mara are the story's, from `docs/design/story.md`; the
  directives and hints are authored copy. **The demo ends by waiting on
  Mara** (`docs/superpowers/specs/2026-12-14-demo-watches-the-night-again-design.md`): the lead plate's
  button is `Beat.CloseText` (SUBMIT TO MARA, which `StoryPlate` shows in place of CONTINUE; a lead is
  confirmed and never chosen), and acknowledging a `Beat.SubmitsLead` beat makes the director remember the
  tick (`DemoDirector.LeadSubmittedAt`, in `DirectorMemory` and the checkpoint file). DIRECTIVE 7
  (`prepare`) is the second bot and the crew's trip, and DIRECTIVE 8 (`tune_miners`) is the program every miner keeps, the same crew's
  second trip and `PublisherDemo.ReplyArrived`, `ReplyLagTicks` (930: the playthrough's gap plus `PresenterTicks`, measured on the
  playthrough) after the press. That line is the one **awaited** objective (`Objective.Awaited`): it is the clock's and not the
  player's. The miners' lesson has the two **suggested** objectives there are, the trip's replay asked why and a simulation of the lesson (`Objective.Suggested`, which the checklist draws faint and worded
  `Suggested · `, and which never holds a beat). The crew line counts only a Rift trip of two bots launched after the lead.
  **Three of the demo's lines are ticked by what the shell alone knows** (`DemoPorts.Facts`, a `ShellFacts` answered by `PublisherDemo.Facts` over the Robotics draft and the parked `MissionMonitorModel`, which `DemoHost` asks for with `Find` and never `Get`, since asking must not make one; `docs/superpowers/specs/2026-12-27-demo-shows-why-and-tries-it-design.md`): the evidence bot's camera, a crew's replay asked why and a simulation that tries the lesson. The overlay asks each frame whether the facts
  have changed and delivers the snapshot again when they have, because fitting a draft, pressing a lane and running a simulation change no snapshot and a paused vessel would leave the line unticked. The camera holds nothing back: ASSEMBLE works without it, and makes a bot that cannot fly the trip.
  F8 runs to her reply from DIRECTIVE 8 when nothing else is under way (`DemoDirector.ReplyPending`, `FastForward`'s
  `storyPending`), and the demo ends on her reply. Between the press and the wait she answers at once, in the
  `answer` chat, which `PresenterTicks` (320) counts with the briefings, the program's edit and the lesson's replay and simulation. **A demo trip
  plays in the console's Missions panel, as every launch in any campaign does** (mission monitor
  spec, Decisions 9 and 10); the demo's own centre panel (`MissionAnimation`) is gone, because two
  renderings of one trip would drift and the meeting would show a view the game does not have.
  What stays the demo's is the staging, through four of `DemoPorts`' delegates, which keep the overlay
  from knowing how the shell is laid out. On the snapshot delivery that
  first picks a new mission id (`TripOnScreen.Pick` over `DemoTimelines.Sites`, while tracking) the
  overlay calls **`FeatureTrip`** with the trip's pad, which features that pad's feed on the mounted
  Missions panel as selecting the pad does (`MissionMonitorPanel.Feature`), so the demo never relies
  on the monitor's own rule for a launch; **`RaiseConsole(true)`**, which sets the console split so
  the console is `DemoHost.RaisedConsolePermille` (40%) of the window; and **`RunTrip`**, which sets
  ×5 and unpauses. All three once per trip, so a pause, speed or card the presenter picks during the
  trip is kept. It calls `RaiseConsole(false)` when that mission is no longer under way (landed, or
  cancelled while preparing), when the overlay goes after the last beat, and on a jump (the old
  overlay's `_ExitTree`); it puts back the offset the raise replaced, unless the presenter dragged
  the split while raised, and then the drag stays. The offset is found by measuring (the console's
  height moves one pixel against each pixel of offset) and measured again when the split's height
  changes while raised (a window resize, which also overrides a drag made before it), never on a
  change of width alone such as the inspector opening; it is never written to the layout, and a
  collapsed console is not raised.
  **`TripFeatured`** is `MissionMonitorPanel.FeaturedTrip` on the mounted console panel (false
  while the console is collapsed or shows another panel), and it is what `DemoGlance.TripShown`
  reads, so the rehearsal's still-screen rule credits a trip only while the audience can see it.
  **The tracker shows the open step's hint under it** (`ObjectiveChecklist(hints: true)`, the model's `Beat.HintedObjectives`: the first step that must be done and each open suggested step straight before it, so the miners' lesson shows two); the briefing's checklist does not, since its HINT button gives the beat's.
  **The tracker stands at the foot of the side column, under the inspector, in a slot that holds exactly its height** (`DemoOverlay.PlaceTracker` sets the slot's minimum while the tracker shows and zero otherwise; `ShellRoot._trackerSlot`), beside the raised console and not under it, so "The craft is home" ticks in sight and the tracker covers nothing. It stood in the centre view's top-right corner, which is empty on the base graph but is Robotics' header and the first blocks of the Programs palette. With the inspector collapsed there is no slot on screen and it falls back to that corner, or on the Programs screen to the foot of that side (`DemoPorts.ProgramsShown`, read each frame because a paused vessel sends no snapshot), so it never stands on the block the pad's lesson asks for. The base graph fits again as the console rises and falls, while the
  camera is still the fit (`GraphView.Fitted`), so the Launch Pads stay in view through the
  trip; a camera the presenter moved is kept, and the pad's inspector stays up beside it. **The driver runs first in every frame** (`ProcessPriority = -1`),
  so the shell delivers the tick the driver has just advanced to before any view reads `TickPhase`;
  in tree order the shell delivered first, and on every frame a tick landed the trip and the belt
  cargo were drawn most of a tick back. The overlay never holds the accelerators during a trip. The
  corridor's trip is authored whole and always the same (`DemoTimelines.DayBehind`). **The scene is traced on as a trip opens** (Plan 6), over `SceneTraceMs` (300 ms, halved with every trace on 2026-12-22)
  of the frame's own delta and not of ticks, so a paused trip still shows its scene drawn in; the
  craft and its bots stay hidden until it is whole. A scene that will not load costs the art and
  not the trip: the feed names the problem over its readings, which go on following ticks. The
  Robotics screen and the uploaded mission live in every
  campaign (D11); only the director, beats and story texts are demo-only. The Launch Pad's controls are not part of the demo:
  `PadControls` (LAUNCH, CANCEL MISSION, UNLOAD TO HOLD) are in the inspector of any built pad, in any
  campaign. There is no LOAD and no SITE picker: LAUNCH opens the holoscreen (`ShellActions.LaunchRequested`,
  below), CANCEL MISSION is offered in `Preparing`, and it and UNLOAD go through `ShellActions.Execute`; UNLOAD
  sends the one `UnloadPad` command `PadCargo.UnloadCommand` answers, which makes one haul home per item in the
  pad's hold, each loading only what storage takes.
  LAUNCH is offered whenever the pad has no craft under way, with or without a bot free, because the
  screen shows the empty bay and says why, where a button greyed out by a second copy of the launch
  rules would drift from them. The demo launches through the same screen, and its directives name
  MINING or INVESTIGATION and the site, then CONFIRM LAUNCH.
- **A briefing is revealed as rising glass, then a trace, then a flicker, and a plate in sequence**
  (publisher demo spec D3 and D12, Plan 6). **The briefing is projector glass, as the owner's sketch
  draws a mission directive** (`docs/art/projection-panel-sketch.jpg`): `ProjectorGlass` draws a
  transparent pane lit from an emitter at its foot (a fill brighter toward the bottom, a cone of light,
  scanlines, a sheen, a glowing edge, a bright top rim) and the emitter housing below the panel's rect,
  never frosted (the projection design's Decision 7: the frost samples the backdrop, and behind this
  glass is the dimmed shell). The panel draws it in `_Draw`, beneath its children, over an empty
  `ShellTheme.Projector()` box; the campaign intro draws it the same way and so shares the look. The
  overlay sizes and centres the briefing over the centre view at 16:9 (`BriefingPanel.Fit`, at most
  1100 wide, growing taller only if its orders need it): title across the top, the beat's drawing in a
  gridded frame on the left half, and the body (at plate size), objectives, hint and commands on the
  right. **A drawing wider than 2:1 lies across the glass instead** (`BriefingPanel.WideAspect`, read
  off the drawing's traced canvas): the frame takes the glass's full width under the title's rule,
  as tall as the drawing at that width, and the orders stand beneath it, so the rift and corridor
  beats' 16:3 mission scenes are not a sliver in the left half; the glass is 16:9 either way, and
  every other drawing stays beside its orders. A beat whose drawing will not load keeps the width and takes its text's height. The campaign intro is 16:9
  too, its drawings beside its sentences (`PlateFrame`'s `beside`), where the demo's opaque plate keeps
  them stacked. ACKNOWLEDGE and BEGIN are `ShellTheme.ApplyProjected`,
  lit glass in corner brackets. It replaced a frosted strip at two fifths of the window's width along
  its foot, which a playtest found too small and not like glass. The `GlassSlab` draws the same pane
  on the trapezoid `GlassMotion.Slab` answers, swinging up from the emitter (a drop of 0) onto the
  panel's rect, with the emitter under the rect throughout; the panel is transparent meanwhile, so the
  glass that rises is the glass that settles. The slab is a drawn stand-in and not the panel rendered
  into a viewport and tilted, because only glass moves until it settles and a Control cannot take a
  perspective transform. Once it settles the panel's art frame (a `LaserArt`) traces itself, and then
  the five rows flicker on top to bottom. **The first briefing gets the full rise
  (`GlassPace.First`, about a second) and every later one about half (`GlassPace.Later`)**: the
  presenter sees six or more in ten minutes and it must never feel slow. The overlay sums
  `FrameClock.StepMs` per frame and drives the reveal from it, a frame's step capped at 100 ms so a load
  hitch cannot spend the intro's first drawing unseen, and re-reads the panel's rect every frame
  so a resize mid-rise lands the glass where the panel is. A swap starts the new view's reveal from
  zero and draws it in the same frame, so a panel is never on screen at full strength before it
  rises. The shell behind dims and frosts: the scrim carries a `FrostPane` under its dim colour,
  both faded by its modulate, with the frost at `ShellPalette.ScrimFrostModulate` (half strength,
  because the frost is the blurred backdrop and at full strength it would replace the base graph a
  directive is read beside). `frosted_glass.gdshader` writes `COLOR.a` and not 1.0, which is the
  white fill under every existing pane's modulate of 1; with 1.0 a modulate's alpha was dropped, so
  a briefing's frost stood at full strength while the briefing was transparent and a scrim frost
  could not fade. **Skipping: while a reveal plays, any key press that is not an echo, or any mouse
  button press, finishes it and is consumed ahead of the GUI**, so Enter or a click on the rising
  glass never also acknowledges. Space finishes it and still pauses, and F5 to F8 pass through to the
  presenter kit untouched. A plate draws each path in `Beat.Art` as a `LaserArt` stacked in one
  720x405 frame, so the intro's four drawings, each in its own quarter of the canvas, build up into
  one strip. **A chat is drawn on the same plate** (`View.Plate`, `StoryPlate`'s second `PlateFrame`, `beside`): the title, the
  drawing on the left, and on the right each message as its speaker's name and the words (no home time since 2026-12-22), `ME` in `Accent` and
  `MARA` in `Projection`. It is watched: messages arrive one at a time and stay, a press shows it whole and is spent there, and
  CONTINUE comes after the last. `FitChat` trades the drawing's width for the messages' until title, messages and CONTINUE
  stand on the screen. **The demo's opaque plate scales with the window** (`StoryPlate.Fit`): frame, column and
  type are laid out for 1280x720 and grow with it up to twice that, and the drawing gives up height
  (to half) before the sentences or CONTINUE leave the screen, because at a fixed 720x405 and 20-pixel
  type the lawyer and the evidence filled a third of a 1080p screen. It plays `PlateSequence`'s
  steps: drawing `i` traced, then sentence `i` flickered on,
  later sentences kept transparent so nothing moves as they arrive. CONTINUE is transparent and lets
  clicks through until the plate is done but keeps the focus, and a press before the end finishes
  the plate and does not skip it. **`LaserArt` draws a trace as vectors from `StrokeTrace.At`** (each
  stroke in the projection colour over a pass three times as wide in `ProjectionHalo`, a dot at the
  head), and at 1000 shows the same rasterised, projected texture as every other line art in the
  shell, crossfading the vectors off it over 150 ms. Keeping the vectors as the finished picture
  was rejected: a second rendering of the art, near but never the projection, would make the
  lawyer look different on the plate and in a briefing. It switches processing off in `_Ready`
  and not in its constructor, because Godot switches it back on at READY for any node overriding
  `_Process`, and that one stray call cleared the trace's vectors halfway through a reveal.
  **A drawing can let a layer go** (`SvgShiftLayer`, `PlateShift`, `PlateShiftRipple`): a `g` with
  `id="shift"` that is a direct child of the root is split off when the art library reads the file, and
  once the step's sentence is whole and `PlateShift.DelayMs` (250) more has passed, the plate hands its
  `LaserArt` a shift over `ShiftMs` (1200) of that step's hold. The settled raster then gives way to two,
  the rest and the layer, each its own projection material and at the whole drawing's fit, and the layer
  folds edge-on and fades about its largest ring's centre under three contracting rings and one ringing
  out, drawn as vectors as a trace is. It is the craft's station shift told for a still, so the vessel
  leaves the intro the way the player then watches it arrive at every site. `intro_3.svg`'s vessel is
  the only shift layer shipped; the blueprint's frame, construction and callouts stay. A plate finished
  at a press ends with the layer gone (a finished plate's moment is `Done`). Two files named by the beat
  were rejected: five drawings for four sentences would mispair them. **The
  traceable subset is what every shipped line art must stay inside**: elements `svg`, `g`, `path`,
  `line`, `polyline`, `polygon`, `rect` (with `rx`/`ry`), `circle` and `ellipse`; path commands
  `M L H V C S Q T A Z`, absolute and relative; attributes `viewBox` (on the root, `0 0 W H` with
  positive integers), `transform` (`translate`, `rotate`, `scale`, `matrix`), `stroke`,
  `stroke-width` and `stroke-dasharray`, the last three inherited, and `display="none"`. SVG's
  default stroke is none, so a shape with no `stroke` on it or any ancestor is not traced (every
  shipped file sets `fill="none" stroke="#ffffff"` on its root), and `stroke="none"` skips one.
  **Refused by name**: a `fill` other than `none`; `style`, `stroke-dashoffset` and `pathLength`,
  which put dashes where the finished picture does not; and `opacity`, `stroke-opacity`,
  `visibility`, `clip-path`, `mask`, `marker-start`, `marker-mid`, `marker-end` and `filter`, each
  of which changes the finished raster and not the trace, so the trace would draw one picture and
  the crossfade pop in another. **Ignored**, because they change nothing a stroke shows: `fill="none"`,
  `stroke-linecap`, `stroke-linejoin`, `width`, `height`, `id`, and any attribute not named here. A
  scene's sidecar `canvas` must equal its SVG's `viewBox` (the stage fits the viewBox, the actors
  fit the sidecar), which `EveryShippedScene_HasASidecarCanvasEqualToItsSvgViewBox` holds. It is enforced in two places and not by
  discipline: `EveryShippedLineArt_TracesWithNoWarnings` traces every SVG under `dimenship/assets`
  except the icons and the mission glyphs (34 files), and `EveryBeatsArt_IsShippedLineArtThatTraces` holds every path a
  beat names to a shipped file that traces with no warnings, so a typo or a drawing the tracer
  refuses fails the build and does not draw an empty frame in front of an audience. **The mission
  glyphs are held to their own rule**: a glyph stands on a scene as a rasterised actor and is never
  traced, so the miner's silhouette may fill in white, and
  `EveryGlyph_IsWellFormed_OnTheSquareItsActorStandsIn_AndFilledOnlyInWhite` holds each to well-formed
  XML, a viewBox of its `MissionGlyphs.Side` square and fills of none or white. Art outside the
  subset that reaches `LaserArt` anyway keeps its source and fades in rather than being traced.
  `DemoArtLibrary` reads each file once per process through `FileAccess` (an export packs `res://`),
  warns once, and a missing file is a problem the frame names (`ART UNAVAILABLE`) when every drawing
  has one, while one failing alone is left out of the stack. Briefings reuse drawings that
  already existed (`hauler_frame`, `surveyor_frame` and the two mission scenes) and no callouts
  were drawn; `ShellTheme.ArtPlaceholder` is gone.
- **The presenter kit** (publisher demo spec D4 and D9, Plan 4) is four keys in a presenter's
  Campaign (`--presenter` or `--rehearse`) and nothing outside one: **F5** resets the current beat, **F6** goes to the previous beat, **F7** to
  the next and **F8** fast-forwards. They are dispatched before `ShellActions.Suspended` is read,
  because a briefing is up exactly when the presenter needs them, and ignored while settings is
  open. F5 to F7 jump to a checkpoint (`{index:00}-{beatId}.world.json` and `.demo.json` under
  `res://demo/checkpoints/`); F8 lands on none. `CheckpointChoice` picks the checkpoint of
  the beat on screen, F6 and F7 step from it, and a beat with no checkpoint is a logged warning that
  changes nothing.
  `PresenterKit` reads and checks both files before anything moves and hands the whole checked pair
  to `DemoHost`'s restart; a refusal is a logged error and changes nothing. A jump **rebuilds the
  driver's engine, the director and the overlay**, never edits them, and **lands paused on the base
  graph**, with the console's and the side panel mounted afresh, so no panel needs a rule for a jump.
  Fast-forward runs the wait to its end and no further: it stops when a craft under way is
  Delivered or Cancelled, when an order under way (active, not held) stops being under way while no craft
  is away, when work with an end that no order owns finishes (the same rule, behind the same "no craft
  away"), or when the director would tick
  an objective, does nothing when nothing is under way unless Mara's reply is pending (then it runs to
  it, `storyPending`), is ignored while a briefing or
  plate is up, and is capped at one hour of ticks. **Work no order owns counts only if it has an end**:
  a pad's unloading (`HaulPurpose.Unload`, what UNLOAD TO HOLD makes), or a seeded transfer of a stated
  quantity or production of a stated number of runs; a room's own calls, returns and deliveries never
  count. Without that F8 after UNLOAD saw nothing to wait for and advanced nothing,
  and the Matter Mix then went down the line at the clock's speed. Open-ended standing orders (the
  dust collector's run and the line out of its buffer) are never a wait, or every press between
  beats would run the full hour of `FastForward.Cap`. The checkpoints are **recorded by playing the
  demo through** (`tools/Dimenship.DemoCheckpoints`), never hand-edited, and
  `TheShippedCheckpoints_AreWhatRecordingGivesToday` fails the build when they go stale. After a
  content or beat change, regenerate them:
  `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`.
  The meeting runs an export: `GODOT=<Godot 4.7.1 .NET console exe> tools/export-demo.sh` writes
  `build/windows/Dimenship.exe` (export templates for `4.7.1.stable.mono` must be installed, and
  the preset's `include_filter="*.json"` is what puts the content and the checkpoints, which are
  JSON, into the package). `Dimenship.console.exe --headless -- --verify-checkpoints` prints one
  line per checkpoint (`00-intro ok`) and exits 0 only if every one loads, so the owner can ask the
  build on the laptop before the meeting. **Run the console exe, not `Dimenship.exe`**: the GUI exe
  returns at once in PowerShell or cmd with no output and no exit code. The preset's
  `debug/export_console_wrapper=2` (always) is what ships the console exe beside it in a release
  export. The switch uses `PresenterKit.VerifyAll`, which shares a jump's read-and-check but is not
  the whole of a jump: a jump also restores the director and builds an engine, which the switch
  does not, so an `ok` line says the files read and agree with the content, not that F7 has been
  tried.
