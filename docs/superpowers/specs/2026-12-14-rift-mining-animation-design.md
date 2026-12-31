# The Rift's mining animation: a small miner, small rocks, and a craft that shifts

Status: Built.
Changed 2026-12-23 by `2026-12-23-seeded-rock-field-design.md`, Decision 10: the rocks are the trip's own and are no longer
placed by the scene, and a rock is one pebble that shrinks as it is cut. It replaces the rocks of Decision 4 here and the
halves and shards of Decision 5.
Changed 2026-12-31 by `2026-12-31-trip-camera-design.md`: the Rift is framed by who is there and not by a `viewHeight`, which replaces Decision 2. The rest stands: the craft's shift, the miner, its marks and the rocks' turning.

## Goal

The Shallow Rift's trip is the mining animation every campaign shows in the Missions panel, and the
first one the publisher sees. It reads wrong in scale. The miner is drawn 64 units long beside a
craft of 128, so the bot the craft carries in a cradle is half the craft. Each of the six rocks is
about 110 units across, wider than the craft's hull. Four sorties then fly out to rocks the size of
the ship, cut them, and leave them exactly as they were, so nothing on screen says that 80 units of
Matter Mix left the Rift.

This design puts the scene in proportion and makes the work visible:

- a small miner, about a fifth of the craft, drawn as a silhouette;
- small rocks worked near the craft, one per sortie, each cut apart and gone once it is collected;
- rocks that turn slowly;
- a camera close enough that the small miner still reads;
- a craft that arrives and leaves by dimensional shift, as the story says it travels, instead of
  sliding down a corridor;
- a craft that looks alive while it holds station;
- the miner's marks and cargo drawn at the new scale;
- a card's miner that stays findable when it is only a few pixels long.

Nothing here touches the kernel. The trip's phases, sorties, cargo and timing are the kernel's
today and stay so; this is how the stage draws them.

## Source material

- **The owner's direction in conversation (2026-12-14):**
  - The bot is too large; it could be much smaller, in proportion to the craft.
  - That allows much smaller asteroids, which disappear once they are collected.
  - Asteroids could spin slowly, each its own way, if it looks good.
  - Instead of a detailed glyph, the small miner could be a silhouette: less detail while staying
    consistent with the Funnel.
  - Of the designer's further suggestions, take the craft's shift in and out, the burn, the cargo,
    working near the craft, the craft alive on station and the card's small miner. **Leave out**
    the belt thinning across trips.
- **Two renders made while writing this** (the owner saw both):
  - `2026-12-14-rift-miner-silhouettes.png` compares today's glyph with three silhouettes at 12,
    18, 28 and 48 pixels under a projection glow. Decision 1 is read off it.
  - `2026-12-14-rift-miner-silhouette-draft.svg` is the silhouette as drafted for that comparison,
    on the 24-unit canvas. It is a draft for the builder, not shipped art.
- **`2026-12-12-space-mining-bot-design.md`**: the Funnel frame, sorties from the kernel
  (`SiteWork`, `MissionSorties`), the flip-and-burn flight (`FlightProfile`) and the stage's marks
  (`StageMarks`). This design keeps all of them and changes their scale.
- **`2026-12-13-mission-monitor-dock-design.md`**: the featured feed and its cards, the point of
  interest (`PointOfInterest`), the 1600 by 300 scenes with quiet 40-unit bands top and bottom,
  real-time pacing outside the demo (`PacedSortie`), and calm cards.
- **`docs/design/story.md`** and the craft glyph's own comment: the craft moves by dimensional shift,
  never by thrust.
- **`2026-12-14-start-screen-design.md`**, Decision 4: the dimensional-shift ripple, the look the
  craft's arrival borrows.
- CLAUDE.md, *The Godot shell*, which applies without being restated: `ShellModel` holds no float,
  angles live in `Dimenship.Shell`, decorative time is the sum of `FrameClock.StepMs`, every colour
  is `ShellPalette`'s, and a demo trip is tick-locked and timed for ×5.

## Vocabulary

- **Miner**: the Rift's bot, the Funnel seen small. The archive's walker keeps the name *bot*.
- **Silhouette**: a glyph drawn as one outline with a dim, lit body inside it and no inner detail.
- **Worked rock**: one of the rocks the sorties visit, `rock_1` to `rock_8`, a stage actor.
- **Field rock**: a near rock no sortie visits, also an actor, there to make the belt a belt.
- **Far rock**: the small, dashed rocks drawn into the scene's art behind everything. Unchanged.
- **Wear**: how much of a worked rock is left: whole, split, shards, gone.
- **Shift**: the craft appearing at or leaving its station by dimensional shift.
- **Station ring**: the dashed ring at `landing` where the craft holds station.

## Decisions

### 1. The miner is a silhouette, about a fifth of the craft

The miner is redrawn as a **silhouette on a 24-unit canvas** (today 64), against the craft's 128.
The outline is the Funnel's: the hull with its aft engine, the outrigger pods merged with their
struts, and the collector's cone flaring forward along +x. Nothing is drawn inside it. The body is
filled at about 35% and the edge is drawn at full strength (`fill-opacity`, so the projection
shader's tint and halo need no change).

Why a silhouette, and why this one. At the sizes the miner will actually be drawn, 12 to 30
pixels, the comparison render shows:

- **today's glyph** turns to mush below about 20 pixels: struts, pods and electrode bands blur
  together;
- **an outline alone** holds its shape at 18 pixels but thins to a scribble at 12;
- **a solid fill** reads best at 12 pixels, but at 48 it is a flat blob. It loses the funnel, and it
  would be the only solid bright object in a world of line art;
- **a lit body under an edge** reads as a solid thing at 12 pixels and as line art at 48. It keeps
  the Funnel's outline, so it is the same machine as the Hauler frame in Loadouts.

Consequences for the build:

- `MissionScene` sizes the bot actor from **the timeline's glyph**, not from one `GlyphCanvas`. The
  miner is 24, the archive's bot and the patrol stay 64, and the craft stays 128.
  `EveryGlyph_IsDrawnOnTheSquareItsActorStandsIn` learns the miner's side.
- **A glyph leaves the traceable subset.** Glyphs are rasterised and never traced, because the
  scene traces on and the actors appear once it is whole. `EveryShippedLineArt_TracesWithNoWarnings`
  therefore stops covering `missions/glyphs/`. In its place a glyph test holds what a glyph must be:
  well-formed (`SvgSource.IsWellFormed`), on its actor's square, and with no fill but white. The
  scenes and every other line art stay inside the subset.
- The archive's bot and patrol are not redrawn. At the archive they are walkers at human scale
  beside the craft, and that scene is not changed by this design, except for the craft (Decision 7).

### 2. The Rift is seen closer

A sidecar may carry an optional **`viewHeight`**: the tallest window of the canvas a viewer shows,
in canvas units. `PointOfInterest.Frame` takes it as a cap on the window's height (the width
follows the viewer's shape as today) and still centres the window on the focus and clamps it inside
the canvas. With no `viewHeight` the window is what it is today, which keeps the archive unchanged.

The Rift's `viewHeight` is **200** (of 300). At the console's default height (a feed of about 1100
by 210 pixels) that is about 1.05 pixels a unit:

| View | Scale | Miner | Craft |
| :--- | ---: | ---: | ---: |
| Feed, default console (~210 px tall) | ~1.05 | ~25 px | ~134 px |
| Feed, demo's raised console (~430 px tall) | ~2.15 | ~52 px | ~275 px |
| Card, 180 px | 0.9 | ~22 px | ~115 px |
| Card, 96 px | 0.48 | ~12 px | ~61 px |

Rejected: **keeping the whole height and shrinking the miner alone.** At today's framing the miner
would be about 15 pixels in the feed and 9 on a large card. The small scale would read as
"everything is tiny" instead of "the craft is big".

The 40-unit quiet bands of the canvas stay, but they are no longer enough on their own. The feed's
strips cover up to 20% of the view, so in a 200-unit window about 20 units at each edge are under a
strip. With the window centred on the lane (y 150), that is roughly y 50 to 70 and y 230 to 250.
**The Rift's worked rocks and stand-offs therefore keep between y 75 and y 225.** A field rock may
sit outside that band, because a rock under the header loses nothing the player needs.

### 3. The work is near the craft, one rock per sortie

The Rift is laid out again so that **the eight worked rocks sit within about 520 units of the dock**
(x from about 280 to 750). The craft and the miner then share one window at the default console
height. Today the fifth rock is 1,300 units out, and a small miner flying there would leave the
craft behind.

- **There are eight worked rocks**, `rock_1` to `rock_8`, each with its `stand_k`, numbered in the
  order the sorties visit them. Eight is `SiteWork.MaxSorties`, so **sortie `k` visits `rock_k`**
  and no rock is visited twice in a trip. The `k mod 6` wrap in `DemoTimelines.Rift` goes. A test
  holds that the Rift places at least `MaxSorties` worked rocks.
- **One rock is one sortie's load** (20 units of Matter Mix today). That is what lets a rock vanish
  honestly: when its rock is gone, the sortie's load is in the miner.
- **Worked rocks are 14 to 24 units across**, near the miner's size. Field rocks range from 6 to 28.
  Far rocks stay as drawn.
- **A stand-off is about 14 units off its rock's outline**, on the side facing the dock, and every
  stand-off is still on the lane at the dock's height. The rule that a straight leg from the dock to
  any stand-off crosses no other worked rock stays, and so does its test. Field rocks keep off the
  lane.
- The Rift's work moves outward from the craft. The first sorties take the nearest rocks, which
  keeps the opening flights short and in view.

Rejected: **big rocks worked over several sorties.** That would show progress as a rock shrinking
across visits. It needs the timeline to know which visit of which rock each sortie is, and the
eight-sortie limit already gives a rock per sortie. It belongs to the mining simulation, when rocks
have yields of their own.

### 4. Rocks are actors

Today every rock is in the scene's SVG, so the stage can neither remove one nor turn it. Near rocks
become **actors**, listed in the sidecar:

```json
"rocks": [
  { "place": "rock_1", "shape": "pebble_2", "size": 18 },
  { "place": "field_1", "shape": "pebble_4", "size": 9 }
]
```

- `place` names a place in the same sidecar. Worked rocks use `rock_k`, field rocks `field_k`.
- `shape` names a drawing in `assets/missions/rocks/`, four to six irregular pebbles on a 32-unit
  canvas, each an outline, one ridge and at most one crater. They are line art inside the traceable
  subset.
- `size` is the rock's diameter in scene units. The rock's radius is half of it, and the stage uses
  it for the laser and the spall (Decision 9).
- `SceneArtSerializer` reads the list and collects its problems as warnings, as it does for
  places: an unknown place, a size of zero or below, an unknown shape.
- The scene's SVG keeps the dust, the far rocks, the station ring and the flight lane, and loses its
  six drawn rocks. `EveryShippedScene_HasASidecarCanvasEqualToItsSvgViewBox` is unchanged.

**Rocks appear with the scene.** The scene traces on over 600 ms and the actors stay hidden until
it is whole. Rocks fade in over that trace's last 150 ms, so the belt and the station arrive
together and a rock never pops in after the craft.

### 5. A worked rock is cut apart and collected away

A worked rock's **wear** is one of four stages:

- **Whole**: until the first cut of its sortie ends.
- **Split**: two pieces, each a smaller copy of the next shape in the list at 60% of the rock's
  size, drifting apart from its centre.
- **Shards**: three pieces at 35%, drifting toward the miner's mouth.
- **Gone**: from the moment the miner turns for home, and for the rest of the trip.

Rules:

- **Wear is a pure function of the moment**: of the sortie under way and where the miner is in it.
  It is in `ShellModel` as integers (`RockWear.At`), beside `PacedSortie`. A pause, a jump and a
  recording all show the wear of the moment they land on.
- **Wear never goes back.** Outside the demo, a long sortie loops its cut and collection
  (`PacedSortie`). The loop repeats the miner's moves, but wear is read from the share of the
  sortie's work span the kernel has spent (Whole until the first cut ends, Split to the midpoint of
  what is left, Shards after). A second pass of the loop finds the rock already in pieces. A test
  walks every permille of a sortie, paced and unpaced, and holds that wear never decreases.
- **Rocks of earlier sorties are gone, rocks of later sorties are whole.** A card, which is redrawn
  only when its standing changes, so shows the trip's progress as missing rocks.
- **Every trip starts with the belt whole.** The belt thinning across trips is not in this design
  (see *Not built*).
- The spall stream (`StageMarks.SpallSources`) runs from the pieces, not from a ring around a rock
  that has broken up.

Rejected: **a rock that simply vanishes when its collection ends.** That reads as a glitch. Cut
apart, it reads as mining.

### 6. Rocks turn slowly

Every near rock, worked or field, **turns slowly about its centre**, and so do a worked rock's
pieces.

- Each rock has its own **period, between 30 and 90 seconds a turn, its own direction and its own
  starting angle**. All three come from a fixed integer hash of the rock's index in the sidecar's
  list: the same every run, and never authored per rock. It is a rule in `Dimenship.Shell`
  (`RockSpin.Angle(index, elapsedMs)`) because it answers an angle, and `ShellModel` holds no float.
- **It runs on frame time**: the scene's sum of `FrameClock.StepMs`, as its trace and the feed's
  camera already do, and not on the trip's clock. The trip's clock would spin the rocks five times
  faster at the demo's ×5 and thirty times faster at ×30.
- **It keeps turning while the vessel is paused.** The kernel's state is frozen, and the status bar
  says so, but the sky does not stop. The start screen's sky does the same.
- **Reduce motion holds every rock at its starting angle**, as it holds the start screen's sky.
  The miner's flight, cut and collection are information and are drawn regardless, as the belt pips
  are.
- **A card's rocks do not turn.** A card is calm and is a still (monitor spec, Decision 4).
- The angle restarts when a feed is bound to a new trip. That is the moment the scene traces on
  again, so the jump is never seen.

### 7. The craft shifts in and shifts out

The craft no longer slides down the approach corridor. A craft that moves by dimensional shift
**appears at its station and leaves it in place**:

- **Preparing**: the station ring is empty and dark.
- **Outbound**: the station ring wakes. A lit arc turns slowly on it, so an empty station reads as
  a craft on its way and not as nothing. In the phase's last stretch the craft **shifts in**: a
  ripple contracts onto the ring, the craft fades in from the centre out, the drive spins fast
  (Decision 8), and the ripple rings out once as it settles.
- **Working**: the craft holds station, as today.
- **Inbound**: the craft **shifts out** in the phase's first stretch, the reverse of the arrival.
  The ring's arc then fades as the craft heads home, and HOME IN keeps the time.
- **Unloading and Delivered**: the station is empty.

Timing:

- **The shift lasts 1.2 real seconds** (`ShiftMs`). It is measured from the kernel's own clock, as
  `PacedSortie` measures a sortie: the real time left in the phase is its remaining milli-ticks
  (`TripClock.PhaseMilliTicks`) at `ShellContext.MsPerTick`. That keeps it a pure function, and a
  feed shown mid-phase, a resume and a speed change all agree.
- **When there is no real-time reading**, the shift takes the phase's last 300 permille (the first
  300 for a shift out). That covers a demo shell, which stays tick-locked, a paused clock, and a
  phase shorter in real time than `ShiftMs` (every transit at ×30). At the demo's ×5 a 20-tick
  transit is 4 seconds, so its 300 permille is exactly 1.2 seconds, and the demo looks the same as
  a campaign.
- The rule is `CraftShift.At` in `ShellModel`, integers only, beside `PacedSortie`. `StagePose`
  carries the craft's presence (absent, shifting in by permille, present, shifting out by permille)
  in place of today's leg from `approach` to `landing`.

**The craft is the same craft at every site**, so the archive's craft shifts too. Both scenes lose
their approach corridors and chevrons. `approach` leaves the scene contract: a scene must place
`landing`, and the sidecars drop `approach`. The point of interest already falls back from the
craft to `dock` and then `landing`, so an empty station frames itself.

Rejected: **keeping the corridor and fading the craft along it.** It still says the craft flew in.

### 8. The craft is alive on station

While the craft is shown, two quiet motions say it is holding station on its drive:

- **The drive turns.** The craft's glyph is split into two drawings on the same 128-unit canvas:
  `craft.svg`, the hull, deck and bays, and `craft_drive.svg`, the rings and iris at its heart. They
  are drawn together, and the drive turns slowly about the centre, about one turn in 40 seconds.
  During a shift it spins up to about one turn a second, and back down as the shift ends.
- **The emitters pulse.** The six corner emitters brighten one after another around the hull, about
  one lap every 3 seconds. They are drawn as marks over the hull at the emitter positions taken from
  `craft.svg`, in `ShellPalette.Projection`. During a shift all six are lit at once.

Both run on frame time and keep running while paused. Reduce motion holds them still, and a card
draws them still, as for the rocks (Decision 6). They apply at the archive too, since it is the same
craft.

### 9. The miner's marks, and its cargo, at the new scale

The miner's marks already exist (`MissionScene.Marks`): a plume while it burns, the laser while it
cuts, the spall while it collects. They are sized in scene units around a 64-unit glyph. The plume
reaches 93 units aft, the nose is 23 units ahead, and the laser stops 50 units short of a rock
centre. All of that is wrong at 24 units.

- **Every mark is sized from the miner's canvas.** The plume, the nose's reach and the dot sizes are
  shares of the miner's side, not constants about a 64-unit drawing.
- **The laser ends at the rock's outline**, from the rock's authored radius (Decision 4), and is
  no longer a fixed stand-off. The spall comes from the pieces (Decision 5).
- **The plume becomes a flame.** Today it is five dashed strokes about a glyph long, which at this
  size would be a few dots. It becomes one short, solid tapered stroke from the engine over a faint
  halo, its length flickering by the moment, like the laser's `StageMarks.BeamOn`, so a paused burn
  stands still. The burn timing is `FlightProfile`'s, unchanged.

The cargo is drawn so that the work reads as hauling:

- **While collecting**, the collector's mouth glows: a lit arc across the cone's opening.
- **Flying home**, the miner carries **a small lit load** inside the cone.
- **At the cradle**, unloading ends with one short pulse from the dock into the craft. The feed's
  cargo bar already steps up exactly as a sortie's slot ends (`MissionSorties` counts a load once its
  slot has ended), so the pulse and the bar's step land together.

### 10. A miner too small to see is a locator

Below **12 pixels** on screen (a card under about 100 pixels square), the miner is drawn as a
**locator** instead of its silhouette: a lit dot at its centre inside four corner brackets about 10
pixels across, in the projection colour. The plume, laser, spall and cargo marks are not drawn at
that size. Its rocks are drawn as they are, because a missing rock is still legible as a gap.

The threshold is a constant beside the stage's other sizes, so the owner can tune it on the meeting
laptop. The silhouette holds at 12 pixels in the comparison render, which is why the locator is
needed only on the smallest cards and not at 16 pixels as first proposed.

## Build order

1. **Scale and silhouette.** The miner at 24 units with per-glyph actor sizes, the glyph tests, the
   marks resized (Decision 9's first three points), and the locator (Decision 10). The current
   scene is unchanged, so the step can be judged on its own.
2. **The near field and the camera.** The sidecar's `viewHeight` and `rocks`, the rock shapes, the
   Rift redrawn with eight worked rocks near the craft, sortie `k` visiting `rock_k`, rock actors
   with the trace fade, and `RockSpin`.
3. **Wear.** `RockWear` with its monotonicity tests, pieces, spall from pieces, and the cargo marks.
4. **The craft.** `CraftShift` and `StagePose`'s craft presence, the station ring's arc, the shift
   ripple, both corridors and `approach` removed, the hull and drive split, and the emitter pulses.
5. **Rehearse.** `tools/rehearse.sh` at 1920x1080 and 1280x720, because the demo's two trips play in
   the feed. Then update CLAUDE.md's account of the featured feed, the scene contract and the
   traceable subset.

The kernel, the content under `dimenship/content/`, and so the demo checkpoints are not touched. A
build that makes `TheShippedCheckpoints_AreWhatRecordingGivesToday` fail has strayed outside this
design.

## Not built, and not designed here

- **The belt thinning across trips.** Each trip starts with every rock whole. The owner left it
  out. It could later be derived from the missions ledger without saving anything.
- **Rocks with yields of their own, worked over several sorties.** That belongs to the mining
  simulation.
- **Several miners at once**, energy bars, hazards: the simulation's.
- **The archive's walkers at a new scale.** The archive gets only the craft's shift and life.
- **Sound.**

## Calls made in writing this, for the owner to check

- The silhouette is a **lit body under a full-strength edge**, not a solid fill and not an outline
  alone.
- The miner is **24 units**, against a craft of 128.
- The Rift is framed **200 units tall** of its 300, and the archive keeps its full height.
- **One rock per sortie**, eight worked rocks, all within about 520 units of the dock.
- Rocks, the drive and the emitters **keep moving while the vessel is paused**, and reduce motion
  stops them. Cards draw them still.
- The craft **shifts at both sites**, so the archive loses its corridor too, and the demo's archive
  trip changes in that one respect.
- The shift lasts **1.2 real seconds**, and the locator takes over **below 12 pixels**.

## Decided in building

Steps 1 to 3:

- **A glyph is held to its own rule, not to the traceable subset.** The silhouette's lit body is a
  fill, which the tracer refuses by name, and a glyph is never traced: it stands on the scene as a
  rasterised actor. `EveryGlyph_IsWellFormed_OnTheSquareItsActorStandsIn_AndFilledOnlyInWhite` holds
  every glyph to well-formed XML, a viewBox of its actor's square (`MissionGlyphs.Side`) and fills of
  none or white only; the scenes, frames and pebbles stay inside the traceable subset.
- **A stand-off is 20 units off its rock's outline, on the line from the dock**, not on a lane at the
  dock's height. On the lane a leg to a far rock passed across a near one; from the dock every leg is
  clear of every other worked rock, which `NoLegFromTheDock_CrossesAnotherRock` holds. At 14 units
  the miner's mouth touched its rock.
- **The pebbles have no crater.** At 16 to 24 units a crater read as an eye; each pebble is an
  outline and two facets.
- **Wear's thresholds are shares of the sortie's work span**, from the end of the flight out to the
  turn for home: whole until the first cut ends, split to the midpoint of what is left, shards to the
  turn, gone after. On the kernel's clock the first cut is the timeline's `Cut` (the first half of the
  span); paced, it is the loop's cut of one pass (two seconds), held to at most half the span, so a
  sortie paced at ×5, whose work is two seconds, still splits and shards in sight of the miner.
  `PacedSortie.Frame` answers the drawn moment and the wear from one reading of the sortie's time.
- **A pause keeps the pacing.** The mission monitor spec drew the kernel's own moment while paused
  (`MsPerTick` 0), which jumped the drone from its paced place to the kernel's and, with wear, would
  mend a rock it had half mined. `MsPerTick` is now the speed the clock runs at or will resume at
  (`SimulationDriver.RunningSpeed`), and since the pacing reads the kernel's clock, which a pause
  stops, a paused feed stands still where it was. A demo shell is still 0 and tick-locked.
- **A speed change may redraw the wear**, as it already moves the drone: wear never goes back within
  one way of drawing a sortie, and a change between paced and kernel time (to ×30, say) is a change
  of the way. It is rare and reads as the jump it is.
- **The cargo marks draw over the actors**, in a second marks layer: under the miner's lit body the
  collector's glow was lost. The flame, the laser and the spall stay under, so a flame trails behind
  the glyph that leaves it.
- **Halves and shards are drawn from the next pebble in the list** at 60% and 35%, each turning by its
  own `RockSpin` index, and the laser cuts the piece nearest the mouth, at its outline
  (`RockPieces.Nearest`, `RockPieces.Face`).

Step 4:

- **A paused clock shifts in real time too.** Decision 7 listed a pause among the cases with no
  real-time reading; since a pause now keeps the clock's speed (above), a shift paused half way
  stands still half way, and does not jump to the 300-permille fallback.
- **"From the centre out" is the drive leading the hull**: the drive fades in over the shift's first
  600 permille and the hull over its last 600, and a shift out is the same reversed. A radial mask
  would need a shader of its own for one second of motion; the drive at the craft's heart already
  reads as the centre.
- **The station's arc marks an empty station**: lit while the craft is awaited, fading out as it
  shifts in, hidden while it holds station (when the drive and the emitters say it is alive), fading
  back in as it shifts out and away over the rest of the transit home. It turns once in 8 seconds,
  on the Rift's dashed ring (78 units), and the archive's craft uses the same radius over its pad.
- **A sidecar that still places `approach` is accepted.** Nothing stands on it, so it is harmless,
  and refusing it would turn a stale point into a scene that does not draw.
- **The drive, the station and the emitters process with the rocks**, on the feed's frame time, at
  both sites; a card shows them at their first frame, and reduce motion holds them there.

Step 5:

- **The rehearsal plays the demo through at both sizes.** Run from the editor build under a virtual
  display with software rendering (the cloud session has no Windows export), it finishes every beat:
  4:33 and clean at 1280x720, 4:37 at 1920x1080 with two briefing reveals at 1.3 s against the 1.1 s
  limit. The commit before this design, rehearsed the same way, also takes 4:37 at 1920x1080 with the
  same beat times and also flags briefing 4 (1.2 s), and reveal times move by about 0.2 s between runs
  there, so the reveal findings are the renderer's and not this design's. The rehearsal on the meeting
  laptop's export is still the owner's to run.

## Verification

- **Dimenship.Shell.Tests:**
  - `PointOfInterest` caps a window at `viewHeight`, still centres and clamps it, and is unchanged
    without one.
  - `RockSpin` gives the same angle for the same index and time, a period within 30 to 90 seconds,
    and both directions across the shipped rocks.
  - The sidecar reader reports every bad rock entry.
  - Every shipped glyph is well-formed and on its actor's square, and every rock shape and scene
    still traces with no warnings.
- **Dimenship.ShellModel.Tests:**
  - `RockWear` never decreases over every permille of a sortie, paced and unpaced, and a rock is gone
    from its sortie's homeward turn to the end of the trip.
  - Sortie `k` visits `rock_k`, and the Rift places at least `SiteWork.MaxSorties` worked rocks.
  - `CraftShift` lasts at most `ShiftMs` of real time when paced, falls back to 300 permille when
    there is no real-time reading, and shows the craft present through all of Working.
  - `MinerFacingTests` still samples the new trip with no jump.
  - No straight leg from the dock to a stand-off crosses another worked rock.
- **On screen** (play-harness screenshots, as the monitor's build used):
  - the feed at 1536x864 with the console at its default height, and the demo's raised console;
  - a card at 180 and at 96 pixels;
  - one sortie from flight out to unload, with a paused frame mid-cut;
  - a shift in and a shift out, and the same with reduce motion on.
- **The rehearsal** runs clean at 1920x1080 and 1280x720.
