# The Mission Monitor: a docked feed of every craft away

Status: Built.
Changed 2026-12-31 by `2026-12-31-trip-camera-design.md`: a trip to a field is shown in one frame that holds everybody, which replaces the camera of Decision 5 here, and its card shows the
same frame and steps every 1.5 seconds, which replaces the still of Decision 4. Both stand for the corridor.

## Goal

A craft on a mission should be something the player can glance down at while running the vessel,
and enjoy watching when they have a moment: *somewhat informative entertainment*. Today the mission
animation is a 16:9 top-down panel over the middle of the base graph. It exists only in the demo, it
is timed for a 42–50 second trip at ×5, and it lays its moves out as a share of the trip, so a
mission lasting minutes would play the same moves slowly.

This design moves it into the bottom panel as the **Mission Monitor**, the docked, watch-only panel
that `docs/design/mission-monitor.md` asked for. There is one feed per Launch Pad
and one for the event log. The featured feed takes the main space, and the others wait beside it as
square cards, each showing its point of interest. **Animation and pictures take most of the
space**; readings are thin and laid over them.

Today's animation is a stand-in. A future simulation will put several drones in the scene flying,
mining and returning, with cargo bars filling and energy bars draining. This design builds the dock
and the feed around today's stand-in so that the simulation can replace what is drawn without
changing where it is drawn or how the player moves between feeds.

## Source material

- **The owner's direction in conversation (2026-12-13):**
  - The mission view belongs in the bottom panel, beside or instead of the event log.
  - Some missions last minutes or more.
  - What exists now is a stub for a future simulation, and it should become horizontal, which may
    also look better.
  - Several missions at once are shown as a main feed plus a narrow gallery of square cards on the
    right, each showing the point of interest of its animation. A click on a card gives it the
    main space, and the event log becomes a card.
  - There are two or three missions at most, limited by the number of Launch Pads, because the
    craft keeps its link to its pad through the dimensional shift.
  - Statistics are welcome, but animation and images take most of the space.
- **`docs/design/mission-monitor.md`**:
  - a watch-only panel and not the main view;
  - a flat left-to-right presentation;
  - stable systems look stable, and movement draws attention only when something meaningful
    changes;
  - a compact event log of what mattered.
- **`2026-12-11-publisher-demo-design.md`** (D6, D7, D13): expeditions and their phases, and the
  rule that views show the trips under way plus the last one finished per pad (`PadMissions`).
- **`2026-12-12-space-mining-bot-design.md`**: sorties are real and come from the kernel
  (`SiteWork`, `MissionSorties`), and the stand-in animation plays what the kernel decided.
- CLAUDE.md, *The Godot shell*, which applies here without being restated:
  - panel ids are persisted in `user://layout.json`;
  - `Zone.Show` frees the panel on every switch, so state that outlives it is parked on
    `ShellContext`;
  - every colour comes from `ShellPalette`;
  - reveal time is `FrameClock`'s;
  - commands go through `ShellActions`.

## Vocabulary

- **Mission Monitor**: the bottom panel this design adds, which is the proposal's own name for it.
- **Feed**: one thing the monitor can show. There is a pad feed per Launch Pad with something to
  show, and the events feed.
- **Featured feed**: the one feed in the main space.
- **Card**: a feed that is not featured, drawn as a square in the gallery.
- **Point of interest**: the part of a scene a card shows, which is where the action is.
- **Scene**: the site's line art and the actors on it, as today, but drawn wide.

## Decisions

### 1. A new console panel, the Mission Monitor, with the event log inside it

The monitor is a `ZoneKind.Panel` registered as **`mission_monitor`**, titled *Missions*. It is
offered in the console zone (the bottom panel) beside the existing panels, and it is the console
zone's new default.

The event log stays registered as its own panel (`event_log`), so a player whose saved layout chose
it keeps it. Inside the monitor, the events feed is the same `EventLogPanel` hosted as a feed and
not a second log.

- **Rejected: replacing the event log panel.** Its id is in every saved layout, and renaming or
  removing it resets those layouts for nothing (CLAUDE.md).
- **Rejected: plain tabs.** A tab hides every feed but one. A craft in trouble on the other pad
  would be invisible until the player thought to look.
- **Rejected: one lane per mission, stacked.** Lanes share the height equally, so no scene gets
  enough of it to be worth watching. The owner chose a featured feed with cards.

A saved layout that already names `event_log` for the console opens on the event log. The monitor
is one choice away in the zone's selector. No upgrade rewrites the layout file.

### 2. One feed per Launch Pad, in a fixed place

A pad has a feed while `PadMissions.For(snapshot, pad)` holds a mission under way, or a finished
mission whose result the player has not seen (Decision 6). Feeds are ordered by the pad's
declaration order, and the events feed always comes last. A pad's card therefore keeps its place:
a new mission from Launch Pad 1 appears in Launch Pad 1's square, and the gallery never reshuffles.

The number of feeds is bounded by the pads, which is two today and at most three or four by the
owner's direction. Nothing here pages or scrolls the gallery. If a vessel ever has more pads than
fit, the extra cards shrink before anything else does (Decision 4). Paging is deliberately left for
a later design.

### 3. Layout: the featured feed takes most of the width, and cards are squares on the right

```
┌─ Missions ───────────────────────────────────────────────────────┬────────┬────────┐
│ PAD 1 · SHALLOW RIFT · WORKING · SORTIE 2/4            ↩ 01:40   │ PAD 2  │ EVENTS │
│                                                                  │        │        │
│   ⬡══>      ✦          ◇      ◇          ◇     ✦      ◇          │ ▒▒▒▒▒▒ │  3 new │
│                    ✦        ◇                         ◇          │ ▒▒▒▒▒▒ │ ▸ WAIT │
│                                                                  │INBOUND │        │
│ ▮▮▮▮▮▮▯▯▯▯ cargo                    Sortie 1 done · +20 Matter Mix│ ▬▬▬▭▭  │        │
└──────────────────────────────────────────────────────────────────┴────────┴────────┘
```

- **Cards** are squares whose side is the monitor's content height, at most 180 pixels, standing
  in one row at the right edge with `SpaceMd` between them. With the events card and two pads,
  that is about 3 × 160 pixels at 1080p.
- **The featured feed** takes every pixel left, and the scene fills it edge to edge. The feed's
  readings sit **on** the scene and not beside it:
  - a header line across the top (pad, site, phase word, sortie, and the time until the craft is
    home), in `ShellTheme.Value` for the readings and `Caption` for the words;
  - at most one thin bar at the bottom left;
  - a one-line ticker of the latest event at the bottom right.

  Each sits over a scrim strip just dark enough to read against. The scene keeps at least
  **80% of the feed's area** unobscured. This is the owner's direction made a number: statistics
  welcome, pictures first.
- **Nothing is beside the scene.** A statistics column was considered and rejected: at the
  bottom panel's height, a column of readings would take the width the picture needs.
- **The scene fills the feed and follows the action. It is never letterboxed.** The feed shows the
  largest window of the scene that has the feed's own shape. That window is centred on the point of
  interest (Decision 5) and pans to keep it in view. In a tall console, the window is the whole
  scene height, and the camera pans along it. In a short console, it is a full-width slice around
  the action. A mock (2026-12-13) showed why: fitted whole into the default console, a 4:1 scene
  used a third of the feed's width, and the cargo bar and ticker sat on the art.
- **The console's default height grows to about 250 pixels** at 1536x864, from about 140. Below
  that, a 4:1 scene's slice is too thin to read. This changes only the default. A player's saved
  layout keeps its own height.

### 4. A card is calm: a still frame and its standing, never full-rate motion

A card shows its scene **cropped to the point of interest** (Decision 5) as a **still frame**. It is
redrawn only when its feed's standing changes: a phase, a sortie, a landing or an alert. Under the
frame are the phase word and a progress bar, and an attention mark sits in a corner:
- `TextPrimary` for news the player has not seen;
- `StateWarn` for waiting;
- `StateFault` for trouble.

Only the featured feed animates at full rate. This is the proposal's rule that stable things look
stable: three thumbnails moving at full rate in the corner of the eye are three distractions with
nothing to say.

A card's still is drawn by the same code that draws the featured scene, from the same scene texture
and actor glyphs, cropped and at the card's size. It is **not** a capture of the featured feed
through a second viewport, because a viewport starves the frost shader of the screen it samples
(CLAUDE.md) and costs a render target per card. The events card shows the count of events not yet
seen and the latest event's line, coloured by `Conditions.Colour`.

If cards do not fit (more pads than the width allows), each card drops to a square of the largest
side that fits, down to 96 pixels. Below that the still is dropped and the card keeps only its text.

### 5. The point of interest follows the action

A card frames the actor that produced the feed's latest event. In today's stand-in, that is the bot
or the craft, at its `StagePose`; once the simulation exists, it is the drone whose event it was.
The frame is **the largest window of the viewer's shape that fits the scene**: a square for a card,
and the feed's own shape for the featured feed. It is centred on that actor and clamped inside the
scene's canvas, so it is never zoomed past the scene's own detail. If the actor is off the scene
(the craft is in transit), the frame is centred on the scene's dock place.

The featured feed's camera **eases** toward the frame over a few hundred milliseconds of frame time.
That way, a focus passing from the bot to the craft is a pan and not a cut. A card's still jumps,
because it is a still.

The framing is a pure rule in `Dimenship.Shell`: `PointOfInterest.Frame(canvas, focus, shape)`
returns a rect, tested there, because a camera that jumps or slides off the canvas is the kind of
bug a screenshot never catches.

### 6. The player chooses what is featured; the monitor only asks

- **A click on a card features it.** A pad card's click also selects that pad through
  `ShellActions.SelectionChanged`, the path the base graph already uses, so the inspector shows the
  pad whose craft is on screen.
- **Selecting a pad elsewhere features its feed**, whether on the base graph or by its row in the
  inspector. The graph, the inspector and the monitor then describe one thing.
- **The monitor never takes the main space away from a feed the player chose.** The only feed the
  monitor features on its own is a new mission. It does so only when what is featured is the events
  feed **and** the player did not choose it, which is the state the monitor opens in. A watched
  mission is never swapped out from under the viewer. A card asks with its attention mark instead.
- **When the featured feed's pad has nothing left to show**, the monitor features the events feed,
  not as a choice, so the next launch takes the main space again. That happens when the result has
  been seen and the player moves away.
- **A finished mission's feed stays until its result has been seen**, meaning it was featured at
  least once after landing. Its main view then shows the landing's last frame and its outcome line
  (cargo landed and how much; the debrief's headline at the archive).

All of this is session state on `ShellContext`: what is featured, whether it was chosen, and which
results have been seen. `Zone.Show` frees the panel on every switch. None of it is saved, which
matches the composer and the camera (session-lifetime, CLAUDE.md). The rules themselves are a
pure model, **`MissionMonitorModel`** in `Dimenship.ShellModel`, holding the feeds, the featured
feed and the seen set, and fed one snapshot and one input at a time. It is tested there against
the shipped vessel the way `ComposerModel` is.

### 7. Time: phases from the kernel, motion in real seconds

This decision is what makes a mission of minutes or hours watchable.

- **What is shown is the kernel's**: the phase, the sortie, the cargo landed and the time left, read
  from the snapshot every delivery, as today.
- **How it moves is real time.** Within a phase, the scene plays a short loop at a fixed real-time
  pace, whatever the phase's length in ticks:
  - the craft holding at the dock;
  - the drone cutting;
  - the drone in flight between rock and craft.
- **When the kernel's standing changes**, the scene plays a short **beat** of 2 to 4 real seconds:
  - a sortie's unloading;
  - the craft's departure or landing;
  - the alarm at the archive.
- **At high speed, beats the clock has already passed are dropped and not queued.** The scene
  shows the newest standing. It is never behind the kernel and never replays history.

The demo's trips are the one place that keeps today's tick-locked timeline: `DemoTimelines` and
`TripClock` lay the archive walk and the Rift's sorties out in permille, timed for ×5. A demo trip
still plays exactly as it does today, now drawn wide. Outside the demo, a trip uses the real-time
loops and beats.

- **Rejected: stretching the permille timeline to any trip's length.** A 20-minute trip would
  crawl.
- **Rejected: dropping the tick-locked timeline from the demo.** The demo's craft lands as the trip
  ends, which the rehearsal and the presenter rely on.

This means two clocks under one scene: the demo's permille timeline and everyone else's real-time
loops. That is accepted until the simulation exists, at which point both are replaced by the
simulation's own events.

### 8. The scenes are drawn wide

Each site's scene is redrawn as a **wide, thin strip shaped like the bottom panel**: a `viewBox` of
`0 0 1600 300`, about 16:3. That is the shape of the featured feed at the console's default height
(about 1100 by 210 pixels at 1536x864), so at the default the whole scene shows with no crop. The
follow camera (Decision 5) pans only when the player drags the console taller. The owner asked for
this after Task 4 (2026-12-13): the animation must suit the bottom panel, wide and thin. The
scene is seen side-on, with the dock at the left and the work towards the right. That is the proposal's
left-to-right reading, in which left to right is progress. The sidecar's named places keep their
names (`dock`, `stand_1` … `stand_6`, the archive's waypoints and the patrol's posts) and move to
the new canvas. The timelines, `StagePose` and `StageMarks` are written against places and not
coordinates, so they carry over unchanged.

The 16:9 scenes are retired, not kept beside the wide ones. Two drawings of one site drift.
`EveryShippedScene_HasASidecarCanvasEqualToItsSvgViewBox` and the traceable-subset tests hold the
new files as they held the old.

### 9. The demo shows its trips in the monitor, made taller

The demo's centre panel (`MissionAnimation` placed by `DemoOverlay.PlaceTrip`) is removed. The
demo shell opens with the console zone showing the Missions panel. While a demo trip is featured,
the overlay raises the console split to about **40% of the window**, so the audience sees the scene
large. When the trip lands, it puts the split back. A demo shell never saves the layout (already
true), so this costs the player's layout nothing.

- The overlay's other duties stand: it sets ×5 once per trip, and the scene is traced on as a trip
  opens.
- **Rejected: keeping the centre panel for the demo only.** Two renderings of one trip would drift,
  and the meeting would show a view the game does not have.

The rehearsal's autopilot never touches the mission panel, so it needs no new moves. Its timing
report may shift slightly, because the scene is traced on at a new size. That is checked, not
assumed.

### 10. The campaign gets it too

The animation has been demo-only (*"a campaign launch shows no animation"*). With the monitor
docked, every launch in any campaign has a feed. The demo-only parts remain the director, the
beats, the story text and the ×5 and split changes.

## Build order

The first three steps are this design's build. Step 4 belongs to the simulation's own design.

1. **The dock, with today's art.**
   - `MissionMonitorModel` (feeds, featuring, seen) with its tests.
   - `PointOfInterest` with its tests.
   - The panel, with the featured feed hosting today's scene under the follow camera, the cards,
     and the events feed hosting `EventLogPanel`.
   - The console's default height raised to about 250 pixels.
   - The selection link.
   - A campaign launch now shows its trip.
2. **Wide scenes.** Redraw the Shallow Rift and the Native Strata Archive at 16:3 with their sidecars,
   and move the demo onto the monitor with the taller split (Decision 9). Rehearse at 1920x1080 and
   1280x720.
3. **Real-time motion outside the demo** (Decision 7): phase loops and standing beats, with stale
   beats dropped at speed.
4. **Later, with the mining simulation:** several drones, cargo and energy bars from the
   simulation's own state, beats from its events, and a point of interest on the drone that made
   the latest event.

## Not built, and not designed here

- The mining simulation itself: drones as entities, energy, hazards.
- A pop-out or full-screen monitor. The proposal allows "a larger temporary view" only if it proves
  useful, and the demo's taller split is the experiment that will show whether it does.
- Paging the gallery past four cards.
- Sound.
- Any control from the monitor. It is watch-only, as the proposal requires. A card or the featured
  feed selects a pad and does nothing else, and LOAD, LAUNCH and the rest stay in the pad's
  inspector.

## Calls made in writing this, for the owner to check

- The panel's id is `mission_monitor` and its title *Missions*. It becomes the console's default,
  and the event log stays as its own panel too.
- Cards are at most 180 pixels square, and the featured scene keeps at least 80% of its area
  unobscured, with one bar and one ticker line laid over it.
- The featured scene fills its feed and follows the action rather than letterboxing, and the
  console defaults to about 250 pixels tall. The owner chose both after the mock.
- A new mission takes the main space only from an events feed the player did not choose.
- A finished mission's card stays until its result has been featured once.
- The wide scenes are 16:3 (1600 by 300), the feed's own shape at the default console height, and
  replace the 16:9 ones outright.
- The demo raises the console to about 40% of the window during its trips, instead of keeping a
  centre panel.
- The demo keeps its tick-locked timeline. Real-time loops and beats are for every other trip.

## Decided in building

These were settled while the plan was built, each where the design left a choice open or the build
showed the design was wrong.

- **The Mission Monitor's two clock-fed values are required on `ShellContext`.** `TickPhasePermille`
  and `MsPerTick` are `required` init members, like `TickPhase`, because every context delegate is
  required: a panel that finds one unbound is a compile error, not a trip that quietly stops
  gliding. The cost is that a new context has to bind both.
- **The screenshot checks were play-harness runs, beside the rehearsal.** A rehearsal gives no
  pictures and a refactor can misplace actors silently, so the scene tasks were checked by playing
  and looking: a campaign route for the campaign launch (build the pad, assemble the bot, load,
  launch) and the demo's route for the demo's.
- **A pad card click selects the pad and opens its inspector.** Decision 6 says the click selects the
  pad "so the inspector shows the pad", so the card calls `InspectRequested` as the base graph does,
  and does not only change the selection. Without it the pad was featured while the inspector kept
  showing whatever it had.
- **The scenes are 1600 by 300, drawn wide and thin, at the owner's direction.** Part-way through the
  build the owner asked for the animation to be redrawn to suit the bottom panel. The canvas became
  16:3, the feed's measured shape at the console's default height, with quiet 40-unit bands above and
  below for the overlays, and actors scaled down by named constants where needed. Decision 8 and the
  plan's scene task were rewritten to that shape.
- **A briefing of art wider than 2:1 lays it across the glass.** The rift and archive briefings would
  otherwise have shown a 16:3 strip lost in the left half of a 16:9 pane. The art takes the glass's
  full width under the title, orders stand beneath it, and the glass is still 16:9. The beats keep
  their scene art, so the presenter shows where the craft is going.
- **A trip is drawn by the program it launched with.** The feed and the cards bind a trip through
  `ShellContext.TripProgram`: in a demo shell the program the director captured at launch (the one
  the debrief judges), in a campaign the program on screen. Reading the live draft let a mid-flight
  edit animate a walk the debrief contradicted.
- **A rehearsal stop that did not recur is accepted as not reproduced.** One run stopped on a card
  not on screen before any mission panel was up. The check it hit reads visibility only, and no graph
  click happens while the console is raised, so the raised console cannot cause it. Two clean
  rehearsals at two sizes followed.
- **The archive stays tick-locked everywhere.** Its walk is anchored to the patrol, and pacing it in
  real seconds would break the alarm's timing, so only a mined site's sorties are paced
  (`PacedSortie`). The Rift's pacing is three passes in the sortie's own slot: three seconds out, a
  four-second loop of cut and collect, and three seconds back and unloading at the slot's end. A slot
  too short in real time to hold the out and the back (a sortie under six seconds, which is every
  sortie at ×30) is drawn by the kernel's moment as before.
- **The spec's beats are those spans, and none is queued.** The return and unload are the sortie's
  beat. The departure and landing stay the kernel's Preparing, Outbound and Inbound moments, which
  already move the craft and do not crawl, since only the craft moves. The alarm is the archive's. A
  beat that is never queued cannot play stale, which is the property the spec wanted from dropping
  passed beats.
- **A pause draws the kernel's moment.** `MsPerTick` is 0 while paused, and in a demo shell, so
  pausing draws the kernel's exact position and the demo is untouched. The time spent in a sortie is
  the real time the kernel has spent in its slot at the clock's speed, read from the trip clock's
  milli-ticks (`TripClock.PhaseMilliTicks`), so the drone's place is a pure function of the kernel: a
  sortie watched throughout plays out, loops and comes back, and a feed shown again after being
  hidden, a clock resumed after a pause (with single steps in it or not) and a speed change all draw
  it where the kernel has it, never flown out from the dock for a rock the kernel left. An earlier
  build summed frame time per sortie and re-seeded it from the kernel whenever it guessed continuity
  was lost; the sum existed only because the phase permille was too coarse to move the drone
  smoothly. The return pass is tested first, so the drone is always home as the slot ends.
- **Leaving a seen landing for EVENTS gives the main space back.** Decision 6's route back to the
  unchosen events feed ran only when the featured pad had nothing left to show, and a featured
  landing is kept for as long as it is featured, so a player who watched a trip land and then
  pressed EVENTS had chosen the log for good and no launch was ever featured again. Pressing EVENTS
  over a pad whose trip has landed is therefore the unchosen events feed, and the next launch takes
  the main space. Pressing it while the featured trip is still under way stays a choice.
- **A launch kept as a card is marked News.** Decision 6 says a card asks with its attention mark
  instead of taking the main space, and the plan had left such a launch unmarked. It is News until
  it is featured, as a landing nobody has looked at is.
- **The demo features the trip it raises the console for.** The overlay calls a fifth port,
  `FeatureTrip`, with the trip's pad, which selects that pad's feed on the mounted panel, so the demo
  never depends on the monitor's own rule for a launch, or on which card the presenter pressed last.
- **A world replaced under the panel is drawn afresh.** Mission ids come from the saved ledger, so a
  relaunch after a jump back re-mints the id the old world had, and a panel kept across the jump went
  on drawing the old walk. A jump now mounts the console's panel afresh once it has cleared the parked
  model, so the panel never has to tell one world from another. An earlier build kept the panel and
  had it forget its trip and cards whenever the parked model was a new instance.
- **The campaign archive's outcome line is not built here.** Decision 6 gives a landed archive feed
  the debrief's headline. The demo's debrief shows that headline, and in a campaign the archive's
  program is a mock that nothing executes, so a landed archive feed in a campaign shows its last frame
  and the cargo line only.
