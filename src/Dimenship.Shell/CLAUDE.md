# Dimenship.Shell — engine-free shell types

Loaded when working in `src/Dimenship.Shell/` (and, by import, `tests/Dimenship.Shell.Tests/`).

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

`PanelId`, `PanelDescriptor`, `ZoneKind`, `LayoutState`, `LayoutSerializer`, `GraphGeometry`,
`GraphGrid` (cells to rectangles where a card may span columns and a row of nothing but spanning
cards is the shorter `WideHeight`; in grid space, origin at column 0 row 0, with `LaneMarginX` and
`LaneMarginY` the room a view keeps left of and above it for routes that go round the first column
or over the first row, which is why a route from `GraphRouting` may hold negative coordinates),
`GraphSelection`, `FlowBands`, `SelectionHalo` (how bright a selected card's halo is, from the time since it was selected: full at the moment, falling to a steady share over `PulseMs`, so a selection pulses once and then stays lit; `PulseMs` 600 and `SteadyPermille` 600, tuned on screen), `FrameArtSerializer`, `SceneArtSerializer` (a mission scene's canvas
and named places, with `ScenePoint.Lerp` between two of them, an optional `viewHeight` the corridor's
camera and a ship at rest are framed no taller than, and `SceneArt.WindowAtRest`, the one choice of what a scene with nobody on it is looked at for: its `ship`, else where the viewer asks, else its
middle; a trip's rocks are the trip's own and a sidecar that lists any is refused), `TripFrame` (the integer frame of a trip that holds everybody and only widens), `FrameEase` (the picture's way to it on frame time, never slower than the trip), `SceneFit` (a scene's scale and offset unrounded, for a picture that zooms; `StageFit` is the whole-permille one of a stage that stands still), `CraftCopy` (one copy of a craft that is never wholly at its site: its strength, drift and flicker on frame time; the hull has no drift, since the docks, the lights and the flights are placed by it), `StageGeometry`, `BayLayout`, `BriefingGlass` (the one size of every directive's glass, from the window alone) and
`ShellMath` (a meter's share of its track, worked out once). The Rift's animation
(`docs/superpowers/specs/2026-12-14-rift-mining-animation-design.md`) adds `MissionGlyphs` (each
glyph's square: craft and its drive 128, the miner 24, and the craft's six emitter
centres), `RockSpin` (a rock's slow turn, 30 to 90 s a lap, a hash of its index over frame time) and
`RockLook` (seeded rock field spec, Decision 10: the radius a rock is drawn at for what is left of it, `7 × ∛(kg / 533)`
scene units, and the pebble and spin it takes from its field's seed and its number, so a replay's rocks are the trip's). The field's look (the same Decision) is maths here and drawing in `MissionScene`:
`CuttingDust` (the specks of a cut and the puff of a gone rock), `ThrusterPuffs` (the gas of a turn), `StageMarks` (the
hot spot, the collector's field, the laser's ramp, and `FirstClear`, which places a reading) and `FieldReveal` (the scan
ring of an arrival, the one with a clock). **A `Speck` is a function of its index, its cut and the trip's moment and of nothing
else**: a particle stepped a frame at a time would drift through a pause and be missing after a scrub. `ThrusterPuffs.At`
is told whether the bot turns and not its `FlightStage`, which is the kernel's.
Behind a field (Decision 11) are `NebulaPicture` (the picture's bytes and which of four hues, from the seed), `NebulaShelf` (the last four
pictures, each made once on a worker; called from one thread, and looked at rather than told) and `FieldBackdrop` (stars, three
depths of dust, and the streaks and flashes, all functions of frame time). They draw on the seed through `BackdropSequence`,
which mixes it first: the rocks come of the same seed and are unseen when the background shows.
Pure logic that the Godot
layer renders, so it can be tested without booting an engine. It does not reference
`Dimenship.Core`. `BayLayout.Place` is the rule that stands a craft's bays on the launch holoscreen
(launch holoscreen spec Decision 6, Ruling TB5-1): bays 1 and 2 keep the boxes the craft's sidecar authors,
to port and above and below the hull; bays 3 and 4 stand in a second column **starboard** of them, one
box and a gap over, at their heights, so they sit above and below the hull clear of the route that leaves
the starboard cradle at mid-height, each joined to the sidecar's anchor for that bay; past four every bay
is a slot in a strip under the craft with no box and no leader. The plan's first reading, a column
further to port, was rejected because a leader from it ran through bay 1's or bay 2's box. **Nothing is
moved**: a collision is a `StageGeometry.Problems` entry, as a bot frame's is, and a bay the sidecar
gives no anchor is `StageProblemKind.NoAnchor` (appended) naming it rather than a box with a leader to
nowhere. It is in drawing units and holds no float, so the second column stands exactly a box and a gap
from the first at any scale, and a craft with more bays needs a sidecar edit and no new screen. The
shipped craft has two bays, so nothing yet draws the second column. Plan 6's glass and story art are five rule types here. `SvgStrokes.Parse` reads one
of the game's hand-written line-art SVGs into polylines in document order and, like
`SceneArtSerializer`, **collects every problem as a warning and answers a drawing only when there
are none**: an element or attribute outside the traceable subset is refused by name, never skipped
in silence, because a shape dropped quietly is missing from the ink a scan is measured by and from a rock (the subset is
in `dimenship/scripts/ui/glass/CLAUDE.md`). **`ScanReveal` is how every drawing comes up**
(`docs/superpowers/specs/2027-01-02-scan-reveal-design.md`): a row of light climbs the box it is given, what is under the
row is drawn, and a line cools with its distance under it, over a tail that is a share of the height and never a time, so a
scan of any length has one picture at one permille. Its three numbers (400 ms, 160 to cool, full heat) are the
owner's (quicker, and about a quarter of the drawing seen to glow), and the paces take theirs from it. `GlassMotion` answers, for a pace (`GlassPace.First`,
`GlassPace.Later`, whose drawing comes up in half of `ScanReveal.Ms`, because a later briefing may take about half the first's time; the
rules' tests work against fixed paces of their own so a tuning moves none of them) and elapsed time, which stage a briefing is in (rise, trace,
flicker) and how far through it in permille, plus `Slab`'s four corners for the tilted pane and
`FlickerOn` per row. `PlateSequence` does the same for a story plate's steps, `max(arts, lines)` of
them, each bringing up a drawing and flickering its sentence. `GlassPlateMotion` composes the two for
the campaign intro, a plate on rising glass: the rise and its flicker with no art strip, then the
plate. Both take an optional list of holds, one per step, for a chat, whose messages each stay as long as they take to read
(`ChatPace`); without it every step holds the pace's own 1.8 s. All of them are functions of elapsed time,
so finishing a reveal at once is passing a large one, and a pause or a skipped frame cannot leave
it in a state the numbers do not describe; the paces live beside their tests so that tuning on
the meeting laptop is a one-line edit. The fifth is `SvgSource.IsWellFormed`, and it carries a rule
that fails by crashing the process: **Godot 4.7.1's `Image.LoadSvgFromString` crashes the whole
process on malformed XML (an unterminated comment, a truncated file) instead of returning an
error, so nothing calls `LoadSvgFromString` except `SvgRaster.Rasterise`**, which asks
`SvgSource.IsWellFormed` first and caches a refusal as a failed rasterise. The drawing's own
fallback then runs and the build does not go down; a second call site would be one more way to
lose the meeting to a hand-broken file. It is deliberately not `SvgStrokes`' question: a drawing
outside the traceable subset is well-formed and still shows. **The elapsed time the reveal rules are
handed is a sum of `FrameClock.StepMs`, a frame's delta in whole milliseconds capped at 100, and the
overlay's reveal, `MissionScene`'s scan and `LaserArt`'s cooling all use it and nothing
else; none of them asks `Time.GetTicksMsec`** (`ComputingSection` does, for how long ago a simulation
was closed, which a paused game must not stop). They once kept three clocks, one
capped, one not and one reading the wall, so a hitch could spend the uncapped one unseen, and a
`--fixed-fps` or `--write-movie` run, which renders slower than real time on a fixed step, saw a
fade finish in a frame or two of the video because the wall had moved on while the frames had not.
A recording therefore draws what a live run draws.

**`ReplayLaneLayout` is where a replay's lanes stand** (trip simulation spec, Decision 13; look A of
`docs/art/trip-simulation/`), in layout units: a lane 10 high and 4 apart, 6 and 3 past four bots, with a margin of 4
over the first and under the last where a mark's pip and the moment's cap stand, and one line under them all.

- **The lanes are shown whole or not at all** (`HeightIn`): they take their height from the scene, and where that would
  leave it under `SceneLeast` (96) none is shown. Half the lanes would read as the whole crew.
- **A tick stands where the scrub bar's handle stands for it** (`X`, `TickAt`): the view hands in the scrub's two ends
  each frame and no width is kept here, so a button coming or going in the row cannot part a mark from the handle.
  **A press means the nearest tick and a reading the tick the pointer is in** (`TickUnder`, -1 off the scrub): a
  tooltip rounded as a press is names the next span over the last half tick of this one.
- **The scrub bar gives the legend the room it lacks** (`LegendWidth`, `LegendSpare`): the legend stands right of the
  scrub, which is the one control of its row that stretches, so its room is otherwise the clock's and the buttons' at
  any size of window, and a one-bot replay or a trip with a wait has no legend. The scrub keeps `ScrubLeast` (240).
  **A legend that still does not all fit is left out whole** (`Legend`), for the same reason as the lanes.
- **The sentence under the lanes goes with them** (`SentenceLine`, 20, inside `HeightIn`; trip simulation spec,
  Decision 17, variant A): lanes kept where their sentence did not fit would take its height from the scene.
- **The verbose rows stand a column at a time over the picture's foot** (`Verbose`, a `VerboseRows`; Decision 17), in as
  many columns as fit and no more rows than they need. **Where they do not all fit, the last cell that does counts
  those left out**, and where not even the heading and that count fit, none is shown: rows cut off with no word read
  as every rock the pick weighed.
- `LaneAt`, `InBand`, `MarkLaneAt` and `MarkAt` say what a pointer is on: a mark's pip stands half over its lane's top edge, so
  the room just over a lane is that lane's for a mark, and a pointer within `MarkReach` of a mark means the mark.

**The evidence trip's actors are posed here** (`docs/superpowers/specs/2026-12-17-evidence-drone-design.md`).
`HoverFlight` (the bot's place, lean, clamps and thrust), `HoverEye` (where its lens looks) and `CleanerGait` (her legs, by
two-bone reach, with the standing foot still) are functions of the authored legs and the moment and of nothing remembered, so
a paused feed, a jump and a still card agree; only `HoverFlight.Drift` takes frame time, and it is worth at most a unit and a
half. `RigSerializer` reads an actor drawn in jointed pieces (`assets/missions/glyphs/{rig}.json`) on `SceneArtSerializer`'s
contract, and `RigPose.Place` stands its parts: they are listed in **drawing** order, which is not parent order, and a part
with a `folded` joint is put away there. `DomeShape` is a ceiling light's outline and so the bot's, written once, because the
disguise is one shape or nothing; a test holds the bot's drawing to it. The cleaner's thigh and shin in the drawing are the
lengths `CleanerGait` walks on, which a test holds too: a redrawn leg of another length would slide.
**What she does at the stairwell door is `CleanerErrand`'s**, timed by the trip's `DoorErrand`: the cart left and taken up, the
mop lifted out of it, the door opened, the mop planted under the leaf, both her arms and her turns, which go through a front view
(`ErrandPose.Widths`) so she never narrows to nothing. `CleanerErrand.Angles` turns the pose into the rig's angles, and a test holds the hand it draws to the hand the others measure. It is posed so a test can measure her hand on
the handle and on the mop, because the lead's words are that she wedged the door and a trip that did not show it said she had
not. `CleanerGait`'s hips rise over the standing leg; the cart hangs from the fixed `HipHeight`. `DoorLeaf` is the corridor's one door leaf swung on its hinge, and matches the drawing's shut one.
