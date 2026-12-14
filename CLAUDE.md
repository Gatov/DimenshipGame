# CLAUDE.md

Guidance for AI assistants working in this repository.

## What this is

**Dimenship** — a deterministic, operational-time strategy game built in **Godot 4.7.1 with C#**.
The player supervises a dimensional vessel through a SCADA-style schematic: production facilities,
transport lines, storage, energy, and (eventually) autonomous missions, robots and a case board.

`docs/Game Design v0.9.md` is the authoritative design document. When two documents disagree on
vocabulary or behaviour, the GDD wins — that rule is stated in the specs and is followed by the code
(`FacilityType`'s members, item ids and facility labels all come from GDD §5.8 / §5.9).

## Layout

```
DimenshipGame.sln            All ten projects
Directory.Build.props        Nullable enable, LangVersion latest — applies to every project
src/Dimenship.Core/          The simulation kernel. No Godot, no float.
src/Dimenship.Shell/         Engine-free shell types: panel ids, layout state, graph geometry.
src/Dimenship.ShellModel/    The shell's interaction models (the Operations composer), over Core. No Godot.
dimenship/                   The Godot project (res:// root). References both src projects.
tests/Dimenship.Core.Tests/  NUnit tests for the kernel.
tests/Dimenship.Shell.Tests/ NUnit tests for the shell types.
tests/Dimenship.ShellModel.Tests/ NUnit tests for the shell models, against the shipped vessel.
tools/Dimenship.Replay/      Headless replay harness: a script of demands in, a metrics report out.
tests/Dimenship.Replay.Tests/ NUnit tests for the harness.
tools/Dimenship.DemoCheckpoints/ Plays the demo through and writes its checkpoints into dimenship/demo/checkpoints/.
tools/export-demo.sh         Exports the Windows build of the demo to build/windows/ (gitignored).
tools/rehearse.sh            Rehearses the exported build on its own (and, with --movie, records the fallback video).
docs/                        GDD, transcribed specs, design specs, plans, reviews, and the presenter's
                             one-page rehearsal sheet (publisher-demo-rehearsal-sheet.md).
.claude/skills/              Repo-local skills: svg-icon-maker, and yolo (the /yolo autonomous driver).
```

### `src/Dimenship.Core` — the kernel

| Namespace | What lives there |
| :--- | :--- |
| `Content/` | The catalog and scenarios: `ContentCatalog`, `Scenario`, `Archetypes`, the JSON loader (`JsonContentSource`) and its file-system seam (`IContentFileSystem`), and where an item may be stored: `ItemAcceptance`, one question over `WorkpieceAcceptance` and `BotAcceptance`. `StoryLock` is the one question of whether the story has opened a site: `ClosedBy(site, storyLocks, flags)` answers the flag the site still waits for, or null, and `IsOpen` is that being null, so the kernel's launch and the launch composer cannot each decide it. |
| `Simulation/` | `SimulationEngine`, `WorldSnapshot`, `Ids`, `Quantities`, `Units`, `SimEvent`. The engine is one partial class across ten files by concern: `SimulationEngine.cs` (state, `Advance`, `Tick`, the forwards to its collaborators) and `.Commands`, `.Validation`, `.Production`, `.Transport`, `.Power`, `.Claims`, `.PlanCommands`, `.Explanations`, `.Expeditions`. A new member goes in the file of its concern; `Tick` stays the one place the phase order is written. Beside it are four internal, stateless collaborators, each built over the catalog and the state and never handed the engine, so none can read its per-tick scratch: `Resolver` (archetypes, rates, queues, effective priority), `StorageMath` (stock, free stock, room, volume, the writes; a write to a storage the vessel lacks throws), `SnapshotBuilder` (the snapshot, given the tick's deltas as an argument) and `EngineWorldView` (the planner's `IWorldView`, which the engine still implements by forwarding, with `AmendView` a decorator over it). Each has direct tests (`Collaborators.Over` builds them with no engine). |
| `Production/` | `SchematicDefinition`, `SchematicCatalog`, `ProductionTask`, `TransportTask`. |
| `Planning/` | `ProductionPlanner` (pure) over `IWorldView`; `Planning/Draft/` — immutable `PlanDraft` requirement graph, `PlanDraftEditor.Create` / `Adjust` / `Approve`, flattened to `ProductionPlan` on demand. |
| `State/` | `WorldState` and its ledgers, `VesselState`, `ScenarioSeeder`, and `State/Save/` (the save DTOs and `WorldSave`). `WorldState.StoryLocks` and `StoryFlags` are the story's two facts the kernel keeps (the Gotchas have the rules). |
| `Presentation/` | `BaseGraphLayout` / `BaseGraphNodes` — grid cells, not pixels. `ConstructionProgress` — one unbuilt slot's phase, projected from a snapshot and thrown away. `WaitCause`, `StockLocations` (what is where for one item, and what is bound for one storage) and `ExecutorCondition` (a facility's standing: waiting, throttled, held or blocked) are projections of the same kind. So are U4's `BuildQuote` (a construction draft's maker, cost from the hold, shortages, warnings and blocks), `FacilityQueue` (a facility's unfinished work, current first, by plan) and `MoveOptions` (where a plan's stages could move). `ConstructionOrder` is the order that builds one slot (one whole unit into the slot's own buffer), which the inspector's BUILD and the build composer both draft. `RecipeOrder` is its counterpart for an item: the `OrderGoal` for one run of the one schematic that makes it, which the Loadouts mock's ASSEMBLE presses and shows the cost of. It takes the scenario and delivers a **bot to the hangar** of the first mission dock in declaration order (the scenario and not the snapshot, because a pad not yet built still names it, so ASSEMBLE on a new campaign has a place to put the bot), and anything else to the main hold; `RecipeOrder.Destination` is that choice alone, which the Operations composer's Produce reads too (Ruling F-2). It answers null when two schematics make the item, because a button that picked one would show one cost and spend another, and `UnderWay` is what turns ASSEMBLE into ASSEMBLING until the plan finishes, so a second press cannot order a second bot; it counts only a plan delivering where `For` orders, the main hold or a storage some executor names as its hangar (a hangar takes bots only, so a plan delivering there is a bot's), so a plan carrying a bot to a factory that works it is not read as assembling one, and `Progress` is the plan's steps done of its whole, which ASSEMBLING shows (`ASSEMBLING · STEP 2 OF 3`). `ItemTiers` sorts the catalog's items into raw, processed, workpiece and construction unit, derived from schematics, the workpiece flag and archetypes and never authored. `ItemTiers.Base` is the materials the vessel plans with (raw, or made from raw alone), and `MadeGoods` the stored goods past that step. `PadMissions` (a Launch Pad's mission under way plus the last one finished, which is D13's "views show what is current" filter written once, so the pad card, the inspector and the demo cannot each filter differently) and `PadCargo` (now `Unload` alone: what a trip brought home to the pad's hold, netting transfers already queued off it so a second press queues nothing twice, and keeping nothing back, because a launch crews from the hangar and a pad's hold never holds a bot) are projections of the same kind. The base graph's resource strip gives each base material a standing tile and shows a made good only as a chip while the hold has some; workpieces and construction units are not on it. |

### `src/Dimenship.Shell` — engine-free shell types

`PanelId`, `PanelDescriptor`, `ZoneKind`, `LayoutState`, `LayoutSerializer`, `GraphGeometry`,
`GraphSelection`, `FlowBands`, `SelectionHalo` (how bright a selected card's halo is, from the time since it was selected: full at the moment, falling to a steady share over `PulseMs`, so a selection pulses once and then stays lit; `PulseMs` 600 and `SteadyPermille` 600, tuned on screen), `FrameArtSerializer`, `SceneArtSerializer` (a mission scene's canvas
and named places, with `ScenePoint.Lerp` between two of them, an optional `viewHeight` the feed's
camera frames no taller than, and the `rocks` the stage draws as actors), `StageGeometry`, `BayLayout` and
`ShellMath` (a meter's share of its track, worked out once). The Rift's animation
(`docs/superpowers/specs/2026-12-14-rift-mining-animation-design.md`) adds `MissionGlyphs` (each
glyph's square: craft and its drive 128, the miner 24, a walker 64, and the craft's six emitter
centres), `RockSpin` (a rock's slow turn, 30 to 90 s a lap, a hash of its index over frame time) and
`RockPieces` (a worked rock's halves parting across the cut and its shards flying into the miner's
mouth). Pure logic that the Godot
layer renders, so it can be tested without booting an engine. It does not reference
`Dimenship.Core`. `BayLayout.Place` is the rule that stands a craft's bays on the launch holoscreen
(launch holoscreen spec Decision 6, Ruling TB5-1): bays 1 and 2 keep the boxes the craft's sidecar authors,
to port and above and below the hull; bays 3 and 4 stand in a second column **starboard** of them, one
box and a gap over, at their heights, so they sit above and below the hull clear of the route that leaves
the starboard cradle at mid-height, each joined to the sidecar's anchor for that bay; past four every bay
is a slot in a strip under the craft with no box and no leader. The plan's first reading, a column
further to port, was rejected because a leader from it ran through bay 1's or bay 2's box. **Nothing is
moved**: a collision is a `StageGeometry.Problems` entry, as a loadout frame's is, and a bay the sidecar
gives no anchor is `StageProblemKind.NoAnchor` (appended) naming it rather than a box with a leader to
nowhere. It is in drawing units and holds no float, so the second column stands exactly a box and a gap
from the first at any scale, and a craft with more bays needs a sidecar edit and no new screen. The
shipped craft has two bays, so nothing yet draws the second column. Plan 6's glass and story art are five rule types here. `SvgStrokes.Parse` reads one
of the game's hand-written line-art SVGs into polylines in document order and, like
`SceneArtSerializer`, **collects every problem as a warning and answers a drawing only when there
are none**: an element or attribute outside the traceable subset is refused by name, never skipped
in silence, because a shape dropped quietly traces a picture the artist did not draw (the subset is
under the DEMO bullet below). `StrokeTrace.At` answers how much of a drawing is drawn at a permille
of its total length, and where the laser's head is: one constant speed through the strokes in
document order, so a long outline takes longer than a short one, never equal time per stroke, which
wipes a drawing on rather than tracing it. `GlassMotion` answers, for a pace (`GlassPace.First`,
`GlassPace.Later`) and elapsed time, which stage a briefing is in (rise, trace,
flicker) and how far through it in permille, plus `Slab`'s four corners for the tilted pane and
`FlickerOn` per row. `PlateSequence` does the same for a story plate's steps, `max(arts, lines)` of
them, each tracing a drawing and flickering its sentence. `GlassPlateMotion` composes the two for
the campaign intro, a plate on rising glass: the rise and its flicker with no art strip, then the
plate. All of them are functions of elapsed time,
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
overlay's reveal, `MissionScene`'s scene trace and `LaserArt`'s crossfade all use it and nothing
else; `Time.GetTicksMsec` appears nowhere in `scripts/ui`.** They once kept three clocks, one
capped, one not and one reading the wall, so a hitch could spend the uncapped trace unseen, and a
`--fixed-fps` or `--write-movie` run, which renders slower than real time on a fixed step, saw a
fade finish in a frame or two of the video because the wall had moved on while the frames had not.
A recording therefore draws what a live run draws.

### `src/Dimenship.ShellModel` — the shell's interaction models

State a view holds across frames and edits, and the rules about it, where those need kernel
types and so cannot live in `Dimenship.Shell`. It references Core and Shell and never Godot
(`ShellModelAssemblyTests` checks it). `ComposerModel` is the Operations composer: mode, target,
quantity, draft, undo and redo, the approve lock, and the UX-01 park and restore through
`ToState()` / `FromState(OperationsComposerState)`. It reaches the kernel through three delegates
the view binds on mount (`Compose`, `Adjust`, `Approver`), and tells the view when a draft was
re-expanded (`Adjusted`) and when the revision stack was thrown away (`RevisionsCleared`). Its
choices only set state; the view follows each with `Refresh(snapshot, freshCompose: true)`, which
says whether the build picker needs rebuilding. `ComposerTargets` resolves the build and produce
lists from content once. `ConfirmGate` is the two-press arm-then-confirm of inspector BUILD and
plan CANCEL. `StoryArt.PathOf` turns a campaign intro paragraph's drawing name into the file the
demo's art library loads (`intro_1` is `demo/intro_1.svg`), one rule for both so a scenario's
campaign intro and the demo draw one picture per sentence. `Demo/` holds the director (publisher demo spec D5): `Beat` and `Objective` are data,
`DemoDirector` walks a beat list and ticks objectives off a `DemoState` (Briefing, then Tracking,
then Finished), and `PublisherDemo.Beats` is the demo's thirteen beats. `DemoState` is the snapshot
plus what only the shell knows: the `MissionProgram` as the Programs view has it, whether that view
is open, the trips already judged, and the tick the lead went to Mara (`LeadSubmittedAt`). An objective is therefore no longer a function of the
snapshot alone, because "program the bot" is done in a view and the world cannot see it until the
craft is sent. A beat's `Next` names the beat to go to after it (null, or a null result, means the
following one), which is how the demo loops through a fix without a second director, and
`OpensProgram` is a key the overlay opens in Programs on acknowledge, which the director never
reads. A `BeatKind.Debrief` beat judges the latest delivered, unjudged trip to the corridor as it is
entered, through a `DebriefSource` (the site, and the resolver handed in so the director stays
the durable part). **A trip is judged by the program it launched with**: `Observe` captures the
program on the first call that sees the mission, the next snapshot after the press that launched
it, and capturing at landing would credit a mid-flight fix to a trip that never flew it.
`DebriefHintAvailable` offers the fix hint only from the second failure, so a presenter who gets
it right in one or two trips is never nagged. `MissionProgram` is a neutral record of a mission
program (rules of conditions and actions or branches, with an `Other` kind for any block with no
meaning at a site), and `CorridorWatch.Resolve` reads it and never a Programs mock draft. It
is a stand-in the real program runtime replaces, said so in its doc comment: a pure function of
the program with no clock and no random source, walking an authored three-waypoint corridor (landing,
alcove, corner) and answering Recorded, Spotted or Stalled with a rule trace; a rule fires at most once per
(rule, waypoint), so it terminates whatever the program is. `CorridorWatch.Walk` is that walk
with the bot's steps recorded (`MissionWalk`), and `Resolve` is its outcome, so the debrief and the
animation read one walk. An objective latches, so a
checklist never un-ticks work the player did, and **an objective must also last once it holds, as a
rule for any new beat**: F8 stops on the tick one first holds, and a running clock may advance once
more before the shell hands the director a snapshot, so a condition true for a single tick is one the
director misses and the beat then stands still. **The two bot beats' objective is a bot aboard with no
order for it still under way** (`RecipeOrder.UnderWay`), not a whole bot anywhere: ASSEMBLE's plan holds
the bot until it reaches the hangar, a beat that opened sooner let the next order plan a second bot by
the planner's hold-only supply rule, and a bot whole in the factory's buffer for one tick was an
objective F8 could stop on and the director then miss. The director observes only; it changes the world
through nothing but `Execute`. `Beat.Art` is the list of line-art paths a beat shows, relative to
`res://assets/` and in drawing order, and empty for the debrief; a plate pairs art `i` with sentence
`i`, so the intro's four sentences have four drawings, and `Directive` and `Plate` take it as a
parameter so a beat cannot be added without deciding what it shows. The director never reads a
path. The intro, lawyer, lead and reply plates carry the story's sentences, copied from
`docs/Story v0.1.md`, which is where a change to them starts (the lawyer's is `StoryPlates.Lawyer`, one copy that the demo's lawyer beat and the campaign's plate both draw, below); no placeholder ships, and
`EveryStoryPlate_SaysSomething_AndNoPlaceholderShips` holds that. The directive bodies, hints,
trace lines and outcome headlines are authored copy. A read projection thrown away after use still belongs in `Core/Presentation`;
this project is for state that persists across frames. Its tests drive a real engine on the shipped
vessel the way the view does, one control then one refresh.
Plan 4's presenter kit lives here too, as pure rules: `DirectorMemory` (the director's visit, index,
captured trips, judged trips and counts, which `DemoDirector.Remember` / `Restore` hand across),
`DemoCheckpoint` and `DemoCheckpointFile` (a checkpoint's demo half: beat, memory and program, in a
version-checked JSON file read the way a save is), `DemoPlaythrough` (plays the demo through on a
real engine by the commands the shell issues, deriving each move from the snapshot), `DemoCheckpoints`
(records one world and demo file per beat entered, both ending in `\n`), `FastForward` (runs a wait
to its end, capped), `PresenterCommand` (the four keys' names) and `CheckpointChoice` (which
checkpoint a jump lands on, by beat and whether the recording is made, never by visit alone).
Plan 7's rehearsal rules are in `Demo/Rehearsal/`: `DemoGlance` (what the overlay shows this frame,
read and never acted on), `RehearsalLog` (fed one glance per frame of frame time, with whether the
presenter is waiting on the game), `RehearsalReport` (the log judged against `RehearsalTargets.D1`, the
spec's eight beat-time rows summing to 9:45, under `RehearsalLimits.Spec`: under ten minutes, no still
screen over 3 s, and a briefing from its third appearance revealed in `GlassMotion.Total(GlassPace.Later,
hasArt: true)` plus 200 ms), `PresenterPace.Calm` (the autopilot's pauses) and `RehearsalArguments` (the
switch's parse). A report is Markdown in the invariant culture, and carries the exit code.
Plan 5's mission animation rules live here as well, in `Missions/` and `Demo/`. `TripClock.Of` turns
a mission, its site and a tick (plus the driver's sub-tick share, in permille) into a `TripMoment`:
how far through its phase and through the whole trip, both permille, from the kernel's stored phase
end and the site's authored lengths, and never from a clock of its own. `PacedSortie.Moment` is the one exception outside the demo, and it moves the drawn sortie, not the kernel's: a mined site's sortie drawn in real seconds (3 s out, a 4 s loop, 3 s back), whatever the trip's length, from the kernel's own clock and nothing the feed keeps (the Godot section's account of the featured feed has the rules). `TripOnScreen.Pick` is the
newest trip under way at a site with a scene, and `MissionPace.DemoSpeed` (×5) the speed the demo's
trips are timed for. A `MissionTimeline` is a bot's and a patrol's `TimelineEvent`s over the work
span in permille, and `StagePose.At` where the craft, the bot and the patrol stand at a moment.
`DemoTimelines.For` is the demo's two: the Rift's mining trip, and the corridor's bot laid
out from `CorridorWatch.Walk` beside one authored patrol that is the same for every program
(D2). **The corridor has a third walker, the cleaner** (`MissionTimeline.Cleaner`, a defaulted list,
and `StagePose.Cleaner`, which joins the hand-written equality): one walk from Varn's lab door
(`cleaner_in`) to the stairwell (`cleaner_out`) over `DemoTimelines.CleanerEnters` to `CleanerLeaves`
(610 to 790 permille), spanning the fixed program's recording with 40 to spare either side, the same
for every program, and standing only while she walks (`CleanerAt` is null outside it); the stage draws
her over the bot, and the bot's Record step draws a viewfinder (`MissionScene.RecordMark`). The bot's first wait ends as the patrol leaves and its alarm sounds while the patrol is at its
watch, with the steps around them compressed to fit and never the anchor moved, because the patrol
is not scaled; a bot that stalls away from the landing stands idle and is recalled at `[800,1000]`,
so a stall holding the recording never reads as a homecoming. `DemoDirector.ProgramOf` answers the program a trip launched with, as the debrief judges it.
The Rift's trip is the kernel's sorties (`SiteWork`, below) and nothing authored per sortie:
`DemoTimelines.Rift(work)` lays each **round** in the kernel's own slot (`SiteWork.RoundStart`), so the
pad card, the header and the drone never name two rounds, and **a crew has a lane per bot that flies**
(`MissionTimeline.Lanes`: `Bot` first, then `FurtherLanes`, null for one bot so a one-bot timeline is the
record it was; `Lanes.Count` is `min(Bots, Sorties)`, not the crew, because a bot with no sortie to fly in any
round gets no lane). Lane `b` flies sortie `k = r × Bots + b` in round `r` while `k < Sorties`, so a short last
round leaves the further lanes aboard, and in its slot a lane flies `dock` → `stand_{k+1}` (`Fly`), cuts
(`Cut`), gathers (`Collect`), flies back (`Fly`) and unloads (`Unload`), the four kinds appended after
`Return`; lane 0 docks at `dock` and lane `b` at `dock_{b+1}`. Sortie `k` (from 0) visits `rock_{k+1}` from
`stand_{k+1}`, and the Rift places one worked rock for each of the most sorties a site may have
(`SiteWork.MaxSorties`, eight), all near the craft. `RockWear` is the worked rocks' stage at a moment,
whole, split, shards or gone, read from the round's work span (whole until the first cut ends, split to
the midpoint of what is left, shards to the turn for home), never going back, with earlier rounds'
rocks gone and later ones whole; a crew's round wears its rocks together, because every lane is on the
same step (`RockWear.Of(sortie)` reads the sortie's round, `sortie / Bots`), and `RockWear.Worked`
numbers the rocks across every lane. `PacedSortie.Frame` answers the drawn moment and the wear from one
reading of the round's time. `CraftShift` is the craft's presence at its station (absent, awaited,
shifting in, present, shifting out, departed): a shift lasts `ShiftMs` (1.2 s) of real time read from
the kernel's clock, or 300 permille of the transit with no real-time reading, which at ×5 is the same
1.2 s. `StagePose.Craft` carries it, and
`MissionTimeline.BotGlyph` is `"miner"` there and `"bot"` at the corridor, one glyph for every lane.
`MissionTimeline.LaneAt` says where a lane stands, and a further lane is **aboard (null) outside its
first and last event** unless its last runs to the end of the work, because standing such a miner at its
dock would draw it idling outside the craft through a round it never flew. `StagePose.Crew` is one
`CrewPose` per lane, the first from `Bot`, `Doing` and `BotFacing` so they cannot disagree, and
`StagePose` compares its `FurtherCrew` by sequence in a hand-written `Equals` that a new member must join,
or the same moment is two poses whenever a crew flies. The Rift scene places **`dock_2` starboard of
`dock`, a miner's side (24 units) below it** (Ruling TB3-1, re-placed for the 24-unit miner): a dock
mirrored to port sent lane 1's every flight through the craft's hull, and above `dock` a leg to `stand_3`
or `stand_7` crosses `rock_1`; `NoLegFromADock_CrossesAnotherRock` holds both docks to every stand-off.
Only two docks are placed, which the shipped limits need; a crew of three would fail
`EveryPlaceATimelineNames_IsPlacedInItsScene` until the scene places `dock_3`. A `Fly` is a flip and
burn (`FlightProfile`): turn from what the last event faced over the first 60 permille, burn
toward the target, flip between 470 and 530, burn to stop, and turn to face what it came for from
940, eased by `Distance` and never a straight lerp. Each place is looked at from the place
`Leg.Viewpoint` names (a leg's end from its other end), never from the bot's rounded position,
which made the flip swing both ways by turns; `MinerFacingTests` samples every permille of the
shipped trip for a jump. `MissionTimeline.Places` includes the places the bot only faces.
`StagePose.BotFacing` names the place the drone faces (and the one it is turning from) and never
an angle, because ShellModel holds no float; `Dimenship.Shell`'s `StageMarks` turns it into one,
a half turn always counter-clockwise, and works out the laser's end and the spall dots from the
moment alone. `TripHeader.Sortie` words the sortie under way, `SORTIE 2/4`, for the pad's card and
the Missions feed's header alike (`WORKING · SORTIE 2/4`), and past one bot `SORTIE 2/4 · 2 BOTS` (the
sortie is the highest under way, because a round flies `Bots` at once, so two bots read 2/4 and then 4/4), and the feed's cargo bar shows
what is mined.
The craft does not fly; it moves by dimensional shift, so it appears at its station (`landing`) and
leaves it in place, and no scene has an approach corridor or an `approach` place any more. Its glyph
is a hexagonal hull with no nose or tail, never rotated, on a 128-unit canvas (`MissionGlyphs.CraftSide`,
twice a walker's), split into the hull (`craft.svg`) and the drive (`craft_drive.svg`) so the drive can
turn. The Rift's miner is a 24-unit silhouette, a lit body under a full-strength edge, about a fifth of
the craft. The miner's `dock` is outside the craft's open starboard cradle.
`Launch/` holds the launch holoscreen's rules (launch holoscreen spec, Decisions 3 to 9, as built through
step B). `LaunchComposer` is the screen's model: the mission type, the site, the bays (`LaunchBay`, **one
per bay of the pad's craft**, `craftBays`; those past `OpenBays`, the least of the site's `botLimit` and
the craft's bays, are closed and say `CLOSED · SITE LIMIT {n}`, and at a site that needs no bot the first
says `NO BOT NEEDED` and the rest are closed at the kernel's limit of 1, so no closed bay promises a limit
the kernel does not hold), the hangar's bots as the pad sees them (`HangarBot`, free stock only, because a launch
takes free stock and a count that included a bot held for a plan would offer one the kernel then
refuses), the `TripEstimate` from `SiteWork` and the phases the kernel will step, and the one
`LaunchExpedition` a LAUNCH press issues, carrying `Crew`, the bays that hold a bot. `TripEstimate` has the
rounds the crew flies and `OneBotTotal`, the same trip flown by one bot, so `Saving` is what the crew buys
(80 ticks for two at the Rift, which the screen draws as the ghost of the one-bot trip and as `2:10 −1:20`,
U+2212). **It adds no launch rule of its own**: `Command` is formed
whenever a bay holds the site's bot, and a refusal is the kernel's, worded by the kernel, because a
composer that re-derived the launch's checks would one day hide a launch the kernel takes or offer
one it refuses. It is **built afresh on each opening and never parked or saved**, because the bays' bots
are derived, so a rebuilt composer shows what a kept one would and a parked
one would be a second copy of the hangar that could go stale. **The screen opens with the crew last
sent** (Decision 9): the bots in the manifest of the latest mission of the chosen kind, from any pad and
in any phase (a trip called back while preparing still says what the player meant to send), clipped to the
hangar's free bots and both limits, and one the first time. The count is read off the snapshot's missions
and stored nowhere, because a count kept in the composer is lost on every opening and one kept in the world
is the count stored a second way. Each bay carries a private `BayChoice` (`Auto`, `Filled`, `Emptied`)
and **`Fill(int bay, ItemId?)`** is per bay, refusing a closed bay, a bot the site does not take and one
more bot than the hangar has free, so the screen cannot show bays the launch would not fly. Bots go to
bays in bay order, so a bot that leaves empties the last bay that held one. It keeps two kinds of empty
bay apart, per bay: one the player emptied with LEAVE EMPTY stays empty until they fill it, and one
empty because no bot was free (or its bot left) fills again on a later refresh, so a screen open while
ASSEMBLE finishes needs no hand to put the new bot in; choosing another kind or site forgets every
choice, which were about the old one. A bot that adds no round, because the work is as many rounds
with it as without (a third bot at the Rift), is noted `SAVES NO TIME`, counted by bots aboard and not by
bay number, so emptying bay 1 does not make bay 2's bot a second one. `LaunchPadChoice.For` is the pad `GO TO LAUNCH PAD` lands on: the first
built pad with no craft under way, else the first built pad, else the first pad, so the command never
answers nothing while a pad exists (a button that did nothing on a new campaign would read as broken),
in the pads' declaration order, which the Missions feeds keep too.
`Story/` holds step C's two rules. `StoryPlates.Lawyer` is Mara Quell's plate (kicker `A MESSAGE FROM HOME`,
the `lawyer` drawing and the story's Beat 4 sentence), a `ScenarioIntro` so the campaign plays it on the
intro's glass, and the demo's lawyer beat is built from it through `PublisherDemo.Plate(string, ScenarioIntro)`:
the demo and the campaign cannot show two lawyers. `LawyerRequest` is the shell's side of a split the
kernel keeps: `Flag` (`lawyer_request`, the one the Native Strata a day behind's `unlock` names), `Due(snapshot)`
(locks on, the flag not yet recorded, and a Mining trip delivered, so it is never due in free play or the
demo, and a cancelled trip does not count), `Reason(flag)` (`Opens when the lawyer asks for evidence.` for
that flag, `Opens later in the story.` for any other) and `Awaiting` (`AWAITING A REQUEST`). **The kernel
never decides when a story beat happens**; it remembers that one did, and `Due` is the shell deciding.
`LaunchComposer` shows a closed site and refuses it, never hides it: `KindLock(kind)` is null while some
site of the kind is open, else the reason for the flag its first site waits for, `SiteLock(site)` the same
for one site, and both read `StoryLock.ClosedBy` over the snapshot, never a site's `Unlock`. `ChooseKind`
and `ChooseSite` return `bool` (false, and no change, for a locked choice; they still throw for a kind or
site that does not exist). A `Refresh` that finds the chosen site closed moves the choice to the first open
kind and its first open site, so a composer built before its first snapshot, which opens on the
first kind, lands somewhere that can launch once it reads the locks; when nothing is open anywhere
the choice stays and the kernel's refusal speaks. Flags only accumulate, so a later refresh can only open.

### `dimenship/` — the Godot project

```
scenes/StartScreen.tscn      Main scene (project.godot points here)
scenes/Shell.tscn            The game shell; script is scripts/ui/ShellRoot.cs
scripts/ShellContent.cs      Loads the catalog once per process out of res://content
scripts/GodotContentFileSystem.cs   The one place in the repo that must name a Godot type to read content
scripts/ui/                  Shell chrome: ShellRoot, Zone, Rail, StatusBar, ShellActions, panels
scripts/ui/focus/            Centre views — BaseGraphFocus, cards, GraphCanvas, IconSlot
scripts/ui/focus/programs/   The programming view (a concept mock — see below)
scripts/ui/focus/loadouts/   The loadout composer (a concept mock — see below)
scripts/ui/demo/              The publisher demo's glass: DemoOverlay, BriefingPanel, StoryPlate, GlassSlab
                             (the rising pane), ProjectorGlass (the glass and its emitter, drawn), PlateFrame (a plate's drawings and sentences, which the
                             campaign intro draws with too), LaserArt (a drawing traced as a laser), DemoArtLibrary
                             (the art a beat names), ObjectiveTracker, ObjectiveChecklist, DemoSession,
                             DemoPorts, and PresenterKit (the presenter's four keys)
scripts/ui/intro/            CampaignIntro: a scenario's intro, and the lawyer's plate, each a story plate on the demo's rising glass
scripts/ui/launch/           The launch holoscreen: LaunchHoloscreen (a pad's LAUNCH, on the projector glass),
                             FlightPlanStage (the craft, its bays and the route to the site), CraftBayArt (the craft's
                             drawing and where its bays sit) and TripBar (the trip's phases, to scale)
scripts/ui/missions/         The mission animation and the Mission Monitor: MissionScene (a site's scene with its actors,
                             drawn whole or as a window), MissionMonitorPanel (the console's Missions panel), MissionFeedView (its featured feed),
                             MissionCard (a feed as a square card), MissionArtLibrary (a site's scene and the glyphs)
                             and SvgRaster
scripts/rehearsal/           The demo's autopilot (Plan 7): Autopilot, PresenterHands, RehearsalSession.
                             Present in every build, started only by `--rehearse`.
demo/checkpoints/            The recorded checkpoints: a world save and a director record per beat visit
export_presets.cfg           The Windows Desktop export preset (Dimenship.sln beside it is what the C# export requires)
content/                     The JSON content tree: manifest.json, catalog/, scenarios/
assets/icons/{facility,item,status,control}/   Flat SVG icons, tinted at runtime
assets/loadouts/{frames,fittings}/   Loadout frame line art + JSON placement sidecars, fitting images
assets/missions/scenes/      A site's scene line art + its JSON sidecar of named places, one pair per site
assets/missions/glyphs/      The craft (hull and drive), miner, bot, patrol and cleaner glyphs the mission animation stands on a scene
assets/missions/rocks/       The pebbles a scene's rock actors are drawn as, in line art on a 32-unit square
assets/demo/                 The demo's own line art (Plan 6, the intro redrawn to the story): four intro panels, the lawyer, the evidence,
                             the corridor (the lead's recording), the launch pad and the program card, each with a Keep File sidecar
```

## The rules that are enforced, not just agreed

`tests/Dimenship.Core.Tests/Content/CoreAssemblyTests.cs` asserts two invariants by reflection.
Breaking either fails the build's tests, and both fail quietly if left to discipline:

1. **`Dimenship.Core` references neither Godot nor `Dimenship.Shell`.** The kernel is replaceable-UI
   by construction. Anything that must touch Godot goes behind a seam — `IContentFileSystem` is the
   worked example, implemented by `GodotContentFileSystem` in the game and by
   `MemoryContentFileSystem` / `DirectoryContentFileSystem` in tests.
2. **No `float` or `double` anywhere in `Dimenship.Core`** — not in a field, property, parameter or
   return type. Two machines replaying the same tick must reach the same number, and floating point
   does not promise that.

Additional guards in the test suite: `NoStateType_HoldsAContentRecord` (state names content by id
only), `EveryValueTheSnapshotShows_ComesFromTheCatalogAndTheState`, and
`DeterminismSurvivesASave_WhichIsWhatCatchesAFieldLivingOnlyInTheEngine`.

## Numeric conventions

- **Integers only in the kernel, `decimal` included.** `Units.Format` is a quotient and a
  remainder (R7). The reflection guard reads signatures, so a cast inside a method body is the
  reviewer's to catch. Quantities are **milli-units** (`3600000` = 3,600 units), work is
  in milli-work, energy in the same milli-watt units as capacity and draw.
- **Ratios are permille**: `WorkRatePermille`, `CapacityPermille`, `IntegrityPermille`, all `1000` =
  100%. Divide by `1000` (or `StorageArchetype.FullHold`) at the point of use.
- **One tick is one simulated second.** Scale through `Units.TicksPerMinute` / `TicksPerHour`; never
  hand-roll a `60`.
- The content loader **rejects a fractional literal outright** — there is no float in the JSON format.

## The four-tier data model

Specified in `docs/superpowers/specs/2026-08-10-static-content-and-world-state-design.md`. Sorting a
new piece of data into the right tier is the first question to ask on any kernel change.

1. **Catalog** (`ContentCatalog`) — the rulebook. Loaded **once per process**, immutable, shared by
   every world opened during that run. Never copied into a save; a save references it by
   `ContentVersion` and by ids, and by nothing else.
2. **Scenario** (`Scenario`) — one campaign's authored starting position and node placements.
   **Retained, not discarded**: it holds every node slot the campaign will ever show, including ones
   nothing has been built in yet. Placement stays in content and never reaches a save, so editing a
   layout reaches campaigns already in progress. A link the engine needs on every tick is therefore
   not placement: a Launch Pad's `hangar` is authored on the scenario facility beside `localStorage`,
   copied onto `FacilityInstance.Hangar` and saved, and a save whose dock names another is reported as
   drift (`CheckDrift`), because a dock loaded without its hangar would refuse every launch in silence.
3. **World State** (`WorldState`) — everything that changes during play. Mutable classes, not
   records: the engine mutates it hundreds of times per tick. **State stores ids and deltas, never
   definitions, and never a value the catalog can already answer** — a label copied onto an instance
   means a rename in content never reaches an existing save.
4. **Authored content** — what the player wrote (programs). Ids carry a `user:` prefix, which the
   catalog id pattern `^[a-z][a-z0-9_]*$` cannot represent, so the two id spaces are provably
   disjoint rather than disjoint by convention.

A **plan draft** is none of the four: it is a proposal the shell holds across frames while the
player edits it. It is never saved, never on the snapshot, and structurally incapable of reaching
`SimulationEngine.Commit` — approval flattens to an ordinary `ProductionPlan` first. Identity of a
draft step is its `RequirementKey` (parent + role + item), never the row index, so locks survive
neighbours being inserted or removed. Legs merge at flatten by `(item, from, to, executor)`; line
choice is per route per draft so an unedited draft still commits byte-identically to what the old
flat planner emitted. An `ASSEMBLE` / `DraftAssemble` row is the root of a construction draft and
flattens to **no** task — commissioning is already a tick phase and `ConstructionProgress.For`
already reads it. See `docs/superpowers/specs/2026-09-16-editable-production-plans-design.md`.

Name resolution goes through `WorldState.NameOf(catalog, instance)` and nowhere else, so no call
site can forget the archetype fallback.

## Determinism contract

- `SimulationEngine` holds **no wall-clock reference and constructs no random source**. All time
  enters through `Advance(long ticks)`; randomness comes from `WorldState.Random`'s per-domain
  streams (`RngDomain` is append-only, and a shorter saved array is extended rather than rejected).
- Pause, speed multiplier and catch-up live in `SimulationDriver` (the Godot layer), deliberately
  outside the reproducible path.
- **Declaration order is the determinism contract.** Content order, executor order, item order — a
  helper that reorders anything is hiding a bug. `WorldBuilder` in the tests preserves it for this
  reason.
- **A tick advances expeditions, then runs transport, then commissioning, then production, in that
  order.** A mission steps one timed phase and, once docked, lands its cargo: a landing is an
  unload, and it comes first for the reason a belt unloads before it advances: cargo an
  expedition lands this tick can be picked up by a line leaving the pad this same tick (`ReturnedCargo_IsPickedUpByAnOutboundLine_TheTickItLands`). Commissioning is
  the phase between them: for each unbuilt facility whose archetype names a `ConstructionUnit` and
  whose local storage already holds a whole unit (1000 milli-units of it), the phase withdraws
  exactly that much, sets `Built = true`, and emits `FacilityBuilt`. The placement is the
  determinism contract itself — a unit a transport delivers this tick commissions this tick, and
  the facility's first production run is next tick, never the same one. Local storage is the
  interim stand-in for an upgrade socket
  (`docs/superpowers/specs/2026-08-20-recycling-refit-and-construction-design.md`); nothing here
  builds a line, which stays authored `Built` and only that.
- **A transport line is a conveyor that holds cargo.** A line has an authored `LengthTicks` and a
  `Belt` of exactly that many slots, index `0` at the destination end. Its tick is **unload, then
  advance, then load**: unloading first is what keeps material reaching the head usable by
  production the same tick; advancing before loading is what makes a slot loaded now sit a full
  `LengthTicks` from being deliverable. One slot holds one item for one task, because a line
  services at most one task per tick — which is why **capacity is `ThroughputPerTick × LengthTicks`
  and is never authored**. A head that cannot be emptied **freezes the belt in place**: nothing
  advances, nothing is picked up, and the fill stays exactly where it was, however partial. The
  opposing direction of a two-way link is a separate `TransportInstance` with its own belt and
  `BlockReason`, and no code path lets one stop the other. **Blocked means cargo it cannot put
  down, and nothing else**: only a frozen belt sets `AllQueuedTasksBlocked` and a `BlockReason`, and
  the transport `Postpone` deliberately does not touch the line. Queued work that could not be
  picked up onto an empty belt is `ExecutorStatus.NothingToCarry` — transport-only, no reason, not a
  fault — because the shortage belongs to the storage upstream, which reports it already; the
  transfer still carries `InsufficientSourceMaterial` on its own row. A line still delivering with
  nothing left to pick up is `RunningTask`, because a belt draining after its source ran dry is
  working. Progress counts **deliveries**
  (`MovedQuantity`); pickup is counted separately (`LoadedQuantity`), and `Current` clears when a
  transfer is entirely aboard rather than when it completes, so the belt is never parked between two
  hauls. Conditions gate pickup only — cargo already travelling always arrives. This is the GDD's
  §5.10 promise (*a part in transit is never lost*) made real; before it, `TryMove` withdrew and
  deposited inside one tick and nothing was ever in transit. See
  `docs/superpowers/specs/2026-09-04-conveyor-belt-design.md`.
- **`Built` gates an executor everywhere.** An unbuilt facility or transport line draws no standing
  power, is stepped by nothing, is invisible to `ProductionPlanner`, and is refused by
  `SimulationEngine.Enqueue` — the two old task entry points and today's one collapsed into a single
  check. Its local storage still accepts a delivery, because holding back the room commissioning
  needs would be exactly what stops it from ever completing.
- **`Commandable` gates scheduling the same way.** A passive source (`commandable: false`, the
  Emergency Hydrogen Extractor) is listed by `IWorldView.Facilities` flagged `Commandable = false`,
  never chosen by the planner, and refused by `EnqueueProduce`
  with the content loader's sentence. The planner therefore cannot quietly pick it; Hydrogen on the
  shipped vessel is honestly `NoExecutorOrLine`.
- `PostponeReason.ConditionNotMet` is **appended last**, deliberately: declaration order is
  root-cause priority (see `PostponeReasons.RootCause` in `Simulation/Ids.cs`), and a task script
  whose start condition is false must still report a missing input or a full destination over the
  condition, so a factory short of ore is never told it is gated rather than starved.
- Dictionaries built in the engine constructor are **indexes rebuilt from state, never saved**.
- The save contract is that `(catalog, state)` is sufficient: advance 500 ticks, save, load, advance
  500 more must equal advancing 1,000 in one go, byte-for-byte.

## Content pipeline

- Content is JSON under `dimenship/content/` (inside the Godot project, because `res://` is that
  directory and content outside it is content the export never sees).
- `manifest.json` lists every catalog file and every scenario. **A catalog file listed must exist**,
  and the required set is fixed in `JsonContentSource` rather than inferred from the manifest.
  Scenarios are listed in the order the start screen offers them, after *Campaign*: today
  `default_vessel` (labelled *Free play*). `campaign` is listed too but is the scenario the Campaign
  door starts under the director, never a button of its own (`ShellContent.CampaignId`). Scenario ids are
  unique across files, because a save names its scenario by id.
- **A scenario may take another's vessel whole with `basedOn`** instead of copying it, which would
  drift. Beside it only `id`, `label`, `notes`, `intro` and `storyLocks` are allowed, one level only. The
  linker resolves it into an ordinary `Scenario`, so nothing downstream knows. A scenario may carry an
  `intro`: optional, plain, length-checked text the kernel never reads, carried for the shell's
  campaign intro. Each paragraph is `{ text, art? }`, at most four; `art` names a drawing, never a
  path (`StoryArt.PathOf`). **No shipped scenario has an intro today**: the Introduction, which was
  `basedOn: default_vessel` plus the story's four intro sentences and `storyLocks: true`, was removed
  because Campaign's first plate tells the same opening
  (`docs/superpowers/specs/2026-12-14-start-screen-design.md`, Decision 1). `campaign` is
  `basedOn: default_vessel` plus `storyLocks: true` and nothing else. The loader keeps `intro`, tested
  over in-memory trees, for a guided scenario a later design may want; a shipped intro would be a
  second copy of the story's opening to hold to `PublisherDemo`'s by a test.
- **The story lock** (launch holoscreen spec, step C). A site's optional `unlock` names a story flag, and
  a scenario's optional `storyLocks: true` makes the sites hold to them; it is a bool and not a number,
  and is allowed beside `basedOn`. **Only Campaign has locks** (the `campaign` scenario), so Free play
  opens every site and behaves as it did before them (its saves carry the two fields, `storyLocks` and
  `storyFlags`, which moved the replay SHA lines once). In Campaign the Native Strata a day behind waits for
  `lawyer_request` while the Rift has no `unlock`, and **the demo's lawyer plate records it as it is
  acknowledged** (`Beat.RecordsFlag`, asked through `Beat.FlagToRecord` by the overlay, through the
  `DemoPorts.RecordStoryFlag` port, and by `DemoPlaythrough` alike), so Investigation is dashed on the
  holoscreen through the Rift's trip and opens for the evidence bot's beat. The checkpoints are
  recorded on `campaign`, and from `05-evidence_bot` on they hold the flag. A malformed `unlock` is a collected loader error naming
  `strata[i].unlock`, and a site's `unlock: null` reads as absent. A flag is only a gate: nothing in
  content says when it is recorded, which is the shell's (Gotchas, and `LawyerRequest`).
- The loader runs in two phases: **parse** (malformed JSON, unknown field, fractional number,
  unknown enum name) then **link** (resolve every id, check every invariant).
- **Errors are collected, not thrown on the first one.** An author fixing eleven dangling ids should
  see eleven messages, not eleven runs. The engine constructor still throws, because a constructor
  is meeting a programmer.
- A content load failure in the game is **fatal and says so** (`ShellContent`), never limped along.
- `catalog/strata.json` is no longer empty: it ships the publisher demo's two sites, the Shallow
  Rift (mining) and the Native Strata a day behind (`native_day_behind`, investigation: a stratum where
  home's night of the murder is still to come). A site may carry an optional `unlock`, a
  flag id of the catalog id pattern, which the day-behind site sets to `lawyer_request`: see the story lock below. A site's `kind`, `requires` and
  `transitTicks` are required (`travelTicks` is gone, and the loader refuses it), and so is
  **exactly one of** `workTicks` (a timed site, the day behind) and `sortie` (`{ load, ticks }`, a
  mining site, the Rift); `requires` may be an empty array but never omitted. A sortie site has
  exactly one yield and at most `SiteWork.MaxSorties` (8) sorties. A `mission_dock` archetype
  requires a positive `craftHold` (the most its craft brings back) and no other archetype may carry
  one. **A `mission_dock` likewise requires a positive `craftBays`** (launch holoscreen spec step B: how
  many bays its craft has, each holding one bot, so the most one trip from it may carry), refused
  elsewhere, and **every site requires a positive `botLimit`**, the most bots the site takes. Both are
  required and never defaulted, so a site cannot quietly take a crew no one chose; the shipped dock
  authors `craftBays: 2`, the Shallow Rift `botLimit: 2` and the Native Strata a day behind `botLimit: 1`. A
  launch's count is `1..min(botLimit, craftBays)`, and exactly 1 at a site that requires no bot. Nothing
  else about them is stored: the crew is read off a mission's manifest.
- **The hangar and the bot tier are content** (launch holoscreen spec, Decisions 1 and 2). `storages.json`
  ships a `hangar` archetype (`capacityPermille` 30: six bots, the arithmetic is in its notes), the
  default vessel a placed `hangar` node under the Launch Pads and between them (one for the vessel, not
  one per pad, built from the start) and three `hangar_link` lines, one from each factory's buffer. Every
  mission dock's scenario facility names it with `hangar`, and the loader requires one on every dock.
  `items.json` requires `bot` on every item beside `workpiece`, and a bot is none of the other tiers.
  A site's `requires` is **at most one entry, one whole bot** (`CheckCrew`), which is one bay's worth: a launch
  multiplies it by the crew, withdrawing it from a hangar that holds bots only and landing it back there,
  and two entries or part of a bot would be a bay the launch cannot fill. `hangar_link`'s `standingPowerDraw` is 100 and the vessel's energy
  capacity stays 10,000: the power budget is the owner's balance knob, and a new line does not move it.
- `catalog/programs.json` is required to be **empty** until the program language exists. Do not
  invent a schema for it.
- Each JSON file carries a `notes` field explaining its own conventions — read it before editing.
- The test project copies the shipped tree beside the test binary, so the fidelity test reads the
  same files the game will. Every other loader test builds its tree in memory.

## Save format

`src/Dimenship.Core/State/Save/` — `SaveFile.cs` holds one DTO per state type, mirroring the tree
rather than reusing it, and `WorldSave.cs` maps between them.

- `SaveEnvelope` carries `saveVersion`, `contentVersion`, `savedAtTick` around the world. Versions
  live on the file, not inside the world.
- A line's belt is written **sparsely, sorted by position** — the occupied slots only, never an
  array with a null per empty one. A saved position the belt no longer has is reported as content
  drift, not clamped or dropped: both would be a vessel silently changing how much material it owns
  across a load.
- Every DTO field is **nullable**, so a missing field is a reported error rather than a silent
  default. `[JsonUnmappedMemberHandling(Disallow)]` rejects unknown fields. Restore reads every
  field through `SaveFields`, never through `??`, except the two appended after their version
  without a bump: a utilization window's `held` (absent loads as zeros) and a plan's
  `lastProgressAtTick` (absent reads as its commit tick, which every save before K8 relies on). `EveryFieldTheSaveWrites_IsReportedWhenMissing_UnlessTheStateHoldsItAsOptional`
  walks a written save and removes each field in turn, so a new field read through a default
  fails it by name. Enums are read by exact declared name; `Enum.Parse` would throw out of the
  loader, and `TryParse` alone accepts `"42"`.
- **Sets are written sorted** and ordered collections as arrays, so two saves of one world are
  byte-identical and a diff between saves means something.
- Saves are **version 5**, which added each Launch Pad's hangar and, in step C, the story's two facts (below), and **every older save is refused**
  (launch holoscreen spec Decision 11). That is the one deliberate exception to "an older save is
  upgraded", and it is recorded here so it is not mistaken for an oversight: no released build wrote a
  player save, the demo's checkpoints are re-recorded by a tool, and a dock with no hangar cannot be made
  one by guessing which storage the vessel meant. `WorldSave.Read` checks the version before the chain can
  run, and its message says the save predates the hangar. The three upgrade steps are kept as the seam,
  **unreachable and documented as such**: `PriorityMovesOntoThePlan` (version 1, moving task priorities
  onto their plans), `ClaimsStartEmpty` (version 2: nothing was held before claims existed) and
  `NothingQueuedByHandWasHeld` (version 3, giving every plan-less task a released flag). They stop at
  version 4, which is refused, so the next upgrader must also put the loop back in `Read`. A holding the
  world cannot back is reported, never clamped. Outside that exception an older save is upgraded
  through `WorldSave.Upgraders`, one step per version, never read best-effort.
- **The save carries the story's two facts, `storyLocks` and `storyFlags`, and stays version 5** (step C): no
  released build wrote a v5 save, so adding them needed no bump and no upgrader, and the demo's checkpoints
  were re-recorded with them (`"storyLocks": false`, `"storyFlags": []`, and nothing else moved). Both are
  required and read through `SaveFields`, so a save missing one is a reported error. The flags are written
  sorted by an explicit ordinal sort, as `progress.flags` is, and written even when empty. Two drifts are
  reported and never absorbed: a save whose `storyLocks` differs from its scenario's (the report names the
  scenario), and a recorded flag no site's `unlock` names (at path `storyFlags`, the flag named, not
  indexed, because the world holds a sorted set and an index would not match a hand-edited save).
- A newer `saveVersion` is refused rather than half-read. Content drift (a save naming an id the
  catalog no longer has) is **reported, listing every reference**, never absorbed. So is the
  reverse: a storage, facility or route the scenario has and the save lacks (K4's treatment lines
  were the first) is named per node, never added to the loaded world in silence.
- Restore records each plan through `PlanRegistry.Record`, as a commit does, and nothing else can
  add one: `Plans` is read-only (R7), because a plan added past `Record` leaves its tasks reading
  as queued by hand.
- Every load resumes paused. `TimeFlow` is not saved; `AutoPauseOnCriticalAlert` is, because it is a
  preference the player set.

## The Godot shell

- **`WorldSnapshot` is replaced wholesale, never mutated**, so `ShellRoot._Process` uses reference
  inequality as an exact change test — no dirty flags, no per-field comparison.
- **Panel ids are persisted in `user://layout.json`** and must not be renamed casually. Three carry
  historical names on purpose: the centre view is `"overview"` although it draws the base graph, the
  programming view is `"doctrine"` although it is titled Programs, and the Operations view is
  `"processes"` although its title moved on from Processes once it stopped being a placeholder.
  Renaming any of them would silently reset every player's layout to gain nothing.
- Focus views are ordered by **title** for the `Ctrl+1..9` accelerators, so retitling a view moves
  its shortcut.
- All commands route through `ShellActions`; accelerators and buttons never bind handlers directly.
  Every handler is a required init-only property, built once in `ShellRoot.WireActions`, so one
  left unwired is a compile error rather than a button that does nothing; `ShellContext`'s
  `ComposeDraft` and `AdjustDraft` are required the same way. A refusal is worded by
  `Labels.Refusal` and nowhere else, beside `Labels.Issue`.
  Current bindings: `Space` pause, `.` step, `[` / `]` speed, `Esc` release focus, `Ctrl+I`
  inspector, `` Ctrl+` `` console, `Ctrl+1..9` focus views. `ShellActions.Suspended` holds all of
  them while a modal surface is up — the flag lives beside the table so a modal never has to carry
  its own copy of which keys to swallow.
- **Settings are the second `user://` file**, `user://settings.json`, and follow the layout file's
  conventions exactly: `SettingsState` / `SettingsSerializer` in `Dimenship.Shell` (engine-free and
  unit-tested), `SettingsStore` in the Godot layer, degraded input producing warnings rather than an
  exception, and a bad file quarantined to `.bad` rather than deleted. Every DTO field there is
  nullable, unlike the layout's — a missing volume must be reported, not deserialize to silence.
  `GraphicsSettings.ReduceMotion` turns decorative motion off (the campaign intro opens whole;
  the demo's glass ignores it, because a presenter shows that motion on purpose);
  the belt pips' glide is information and ignores it.
  `Settings` is the only way to change one, and `SettingsApplier` the only place one reaches
  `DisplayServer`, `AudioServer` or the root viewport. See
  `docs/superpowers/specs/2026-08-20-settings-design.md`.
- `SettingsOverlay` is a `Control` over the running scene, never a `Window`: the frost shader
  samples `SCREEN_UV`, and a second viewport would sample nothing. It carries its own theme, so it
  never depends on the scene it opens over having one. Its Gameplay tab is a deliberate, labelled stub.
- **The audio buses are `Master`, `Music` and `SFX`; only Music has a source.**
  `default_bus_layout.tres` and `AudioBuses` give the Sound settings somewhere real to land.
  `MusicPlayer` is a Godot **autoload** — the only one in the project — looping
  `assets/audio/gravity_between_stars.mp3` into the Music bus for the life of the process, because
  the start screen and the shell are separate scenes and the track has to survive
  `ChangeSceneToFile`. Being the first node in the tree, it applies the settings before it plays,
  so the track never sounds for a frame at the engine's default volume. Disabling music **mutes
  the bus and leaves the track running**, which is why nothing in the audio path subscribes to
  `Settings.Changed`. Nothing plays into SFX yet, and the tab says so.
- **Nothing in the shell may hard-code a colour.** `ShellPalette` is the single source of truth for
  colours, spacing and type sizes; `ShellTheme` builds the Godot theme and supplies the box
  vocabulary (pane, box, card, chip, meter, divider) by name. A new control type is themed there,
  not at the call site — `HSlider` is the worked example, including the handle texture, which is
  generated from a palette colour because Godot draws it from a texture rather than a stylebox.
  `OptionButton` needs no entry: theme items resolve through the class chain, so it inherits
  `Button`'s.
- **The console has three type roles, and a site marks its role, never a font**
  (`docs/superpowers/specs/2026-10-20-console-typeface-design.md`, issue #3). Labels are IBM Plex
  Sans Condensed SemiBold and the theme's default font, so a caption needs nothing. A reading
  (clock, count, quantity, percentage) sets `ThemeTypeVariation = ShellTheme.Value` and draws in
  IBM Plex Mono Medium, whose fixed-width digits are the shell's tabular numerals. A sentence sets
  `ShellTheme.Prose` (Sans Condensed Regular), and those stay rare. A label's colour and size are
  one of six named styles set the same way (R6): `Caption` (dim, micro), `Note` (faint, micro),
  `Micro` (primary, micro), `Tag` (title, micro), `Strong` (title, body) and `Heading` (title,
  heading), built in `ShellTheme.Build`. `ShellTheme.Text(text, style)` is the label factory. A
  colour that changes with state stays an override set where the state is read, and an override
  wins over the style beneath it; a `font_size` of `FontBody` is the theme default and is never
  set by hand. A label can carry one variation, so a `Value` reading keeps its colour and size as
  overrides. `RichTextLabel`, which is only
  the event log, draws in the Mono. The paths live in `ShellPalette` and only `ShellTheme.Build`
  loads them. A face that fails to load is a warning and Godot's own font, never fatal. The fonts
  ship unmodified with `assets/fonts/OFL.txt`, and their `.import` sidecars come from the editor,
  never by hand.
- Icons go through `IconSlot`, which reserves its space whether or not a file is present and tints
  every glyph from the palette — an icon with a colour of its own would be a literal outside the
  palette. Domains: `facility`, `item`, `status`, `control` under `res://assets/icons`. They import
  at `svg/scale=2.0`, which is why button icons are capped at row size in the theme.
- An edge's colour band reads a line's **intake** (`LoadedLastTick`), not what it delivered:
  intake is what working at a fraction of throughput means for a conveyor, and it is the reading
  that is right on the first tick of a haul. Beside each arrowhead, in that direction's own band
  colour, `GraphCanvas` draws how full that direction's belt is — per side, with no merged figure,
  because the worse-of-two rule that suits the shared stroke would report a jam on the side that
  has none.
- **Cargo on a line draws where the kernel says it is** (`BeltLayer`, the first child of
  `GraphCanvas`, so it draws over the routes and under the cards). `TransportExecutorState.Parcels`
  lists a belt's occupied slots, head first, beside the summed `Cargo`. Each parcel is a small
  ringed pip in its direction's band colour (a draining, idle-band belt draws in `FlowLow`). Between
  ticks it glides by `SimulationDriver.TickPhase`, which is zero while paused, so a paused graph
  shows the kernel's exact positions. A parcel is in flight for exactly `LengthTicks` ticks, so a
  parcel at slot `p` sits `p + 1 - phase` slots from the head: loaded at the source end, arriving
  at the destination on the tick before it unloads. Slot centres (`p + 0.5`) were tried and are
  wrong: they drop the first and last half slot, which on a two-tick line carrying one load at a
  time puts the cargo in the middle of the route. A frozen belt (`AllQueuedTasksBlocked`) does not
  glide, and its parcels wait at `p`, the head at the destination it cannot unload into: its pips
  stand still while working lines flow, which is how a jam reads at a glance. Every line's
  pips ride a few pixels to the right of travel, a one-way line's included, so a merged pair's two
  directions pass each other and no line's cargo looks different from the rest. Item icons replace pips only
  on the selected edge or above the resting zoom step. The layer redraws per frame only while some
  belt is free to move.
- **The base graph's camera rules are `Dimenship.Shell`'s `GraphCamera`**, tested there: fixed
  zoom steps, zoom in anchored on the cursor, zoom out never below the largest step at which the
  whole scheme fits, each step out blending the pan from the cursor's anchor towards the scheme
  centred by one over the steps left, and a step out at that floor re-centring. `F` is
  `GraphCamera.Fit`, and it is also the session's first view (`ShellContext.GraphFramed`), because
  the resting step left both Launch Pads under the event log on a 1080p window. `GraphCamera.Centre`
  pans a card to the middle of the view and **keeps the step**, because a command that points at a card
  has no business changing how much of the scheme the player chose to see. `BaseGraphFocus`
  only holds the step and pan and applies them. **A fitted camera stays fitted**
  (`ShellContext.GraphFitted`): while the camera is the fit and the player has not zoomed, panned or
  pointed it at a card since, a change of the view's size fits again, so the console rising for a demo
  trip, the inspector opening and a window resize keep the whole vessel in view, and a camera the
  player moved is kept. Before it, the raised console hid both Launch Pads for the length of a trip.
- **Edges are routed all together, by `GraphRouting.Route`, once per layout** (`BaseGraphFocus`
  caches the polylines by line id; they never depend on what a line carries). An edge never draws
  through a card, the two it joins included. Each card side spreads its endpoints by
  `PortSpacing`, in the order of where they head, centred on any level edge so a same-row route
  stays straight; edges heading one way nest, the farthest-reaching outermost. An elbow's leg goes
  at the midpoint or a gutter, wherever it crosses no card and the fewest other edges, and legs on
  one x are spread into lanes in the order that crosses least. Then a **detour candidate**: each elbow
  in turn is offered the way round its source, leaving by the side facing away from the target and
  turning in a gutter beyond it, and **keeps it only if the whole layout then crosses strictly fewer**
  and runs through no more cards, so a graph with no reason to go round routes exactly as it did. The
  facing sides alone could not reach the hangar under the Launch Pads from the factory column without
  16 crossings, and the hangar's three lines now go round the factory column. **The shipped vessel
  is four rows of five columns** (reactors over the power core on the left, the factories on the right,
  Resource Storage in the middle with the extractor under it between the Launch Pads, and the hangar under
  those), chosen by routing every layout that keeps that reading order with the real router: it crosses
  twice (the six-row vessel before it crossed 5, the per-edge router 11), and at 1292 by 632 it reads at
  the 75% step at 1080p with the console default, where the six rows fit only at 50%. Under the demo's
  raised console it fits at 65%, a step `GraphCamera.Steps` gained for that fit alone (75% is too tall
  there, and at 50% the cards could not be read); tests name a step by its percentage, never its index.
  `OnTheShippedVessel_TheEdgesCrossAtMostAHandfulOfTimes` holds the bound at 2. Fix a crossing in the
  router before moving a card, and a moved card keeps its routes' lengths (the Gotchas). The
  detour makes a route cost a few hundred milliseconds where it cost a few, and the base graph is
  freed and remounted on every view change, so it asks **`GraphRouting.Remembered`**, which answers
  from memory when the layout equals the last one routed (compared by value, because a remount builds
  its lists afresh; one layout is remembered, since a process shows one vessel, and the first mount of
  a process still pays the full route).
- An unbuilt facility draws dimmed on the base graph, through `ShellPalette.UnbuiltModulate` — an
  alpha-only modulate, not a second colour ramp, applied to a card's contents at once
  (`NodeCard.SetBuilt`, body and badge) or a whole edge (`GraphCanvas.Edge.Built`) rather than to
  each reading inside it separately. **Never to a card's frame**: the slot's fill is an opaque,
  recessed `BgSlot` (a built card's is a raised `BgCard`), so dimmed text reads against a flat
  surface and not through to the routes and nebula behind it.
- **The graph's contrast order is cards, then slots, then wiring.** An idle route draws in
  `FlowIdle` (its own quiet colour, aliasing nothing), at `IdleLineWidth`, with no `IDLE` word
  unless selected; any load brings back the band colour, full width and the word. The graph pane
  frosts with `BgGlassDeep` (`PanelBase(glass)`) so the nebula is a hint behind it, not a texture
  under the micro text. A palette alias must be declared **below** its source, or it initialises
  to transparent black. An
  edge reaching an unbuilt facility is dimmed too (`Edge.EndsBuilt`) while it is idle and empty
  (`Edge.Faded`), so a feed carrying the construction unit keeps its live colour. Only an unbuilt
  line is dashed. Double-clicking an unbuilt card opens Operations on building it (its plan while
  `ConstructionProgress.ActivePlan` names one, else the Build composer on that slot) through
  `OperationsRequested`. `ActivePlan`, not `For(...).Plan`, is what a control navigates by: `For`
  keeps attributing a cancelled plan, which is right for a phase and a dead end for a button.
  `ExecutorCard.Refresh` reads `ExecutorState.Built` off every snapshot delivery, which is what
  re-chromes a card the tick commissioning sets it — there is no separate `FacilityBuilt` event
  handler, because the snapshot already carries the flag on every delivery there is one to read.
- `ProgramsFocus` and everything under `scripts/ui/focus/programs/` is an explicitly labelled
  **concept mock**: it authors programs, nothing executes them, nothing persists. Its mutable model
  lives in the Godot assembly on purpose so it cannot break the tested kernel. Do not build the real
  program runtime on top of it — when that system ships, the model moves to `Dimenship.Core` and
  becomes records. It now speaks one bot's mission: a **Mission domain** of seven blocks
  (conditions *At Waypoint*, *Patrol In Range*, *Holding Recording*; actions *Move To*, *Wait Until
  Clear*, *Record*, *Return To Craft*), and **Corridor Watch**, first in the library, which
  is the evidence bot's preset program. `MissionDraftBridge` is the one place a draft and a
  `MissionProgram` are converted, and it refuses a program holding an `Other`, because that has no
  block to come back as. The player's edits survive a view change because the list is parked on
  `ShellContext.Programs` (`Zone.Show` frees the panel on every switch); `PendingProgramKey` is
  how the demo opens a program and `SelectedProgramKey` how the director learns which is showing.
  That is session-lifetime and nothing about it is saved. Still nothing executes a draft: the
  stand-in resolver in `ShellModel` reads the converted record. The preset never checks for the
  patrol, so the drone spots the bot on its first trip and nothing is recorded. The authored fix is a
  *Wait Until Clear* block ahead of *Record* in rule 3; a patrol rule that runs first also works, because the
  resolver fires the rule with the highest priority that holds (list position breaks a tie) and
  the canvas cannot reorder rules, so a rule added at the bottom needs a higher priority to go
  first. The Spotted trace says "before any rule waited for it" when the program mentions the
  patrol anywhere and "Nothing in the program checks for the patrol" when it does not.
- `LoadoutsFocus` and everything under `scripts/ui/focus/loadouts/` is the second labelled
  **concept mock**, on the same terms: it composes loadout templates, nothing persists, and no
  robot, socket storage or refit task exists anywhere in the kernel. Nothing builds a template
  except for two presets, which are **recipe-bound** (Extraction Bot on the Hauler frame, Evidence
  Bot on the Surveyor). The Hauler is a space hull, the **Funnel**: a pressure body with an aft ion
  engine and two outrigger pods, and forward the Electrostatic Collector's cone with the Mining
  Laser Mk1 on its axis. The Extraction Bot fits both (the laser has the old mining head's stats
  and cost; the collector draws 120 for its field), at +170 and COMPLETE. In both, `LoadoutDraft.Recipe` names the schematic that makes the bot, they
  are locked against every edit, and their cost is the recipe's inputs rather than a roll-up of
  frame and fittings, so the cost shown is what the factory consumes. **ASSEMBLE is the mock's one
  command**: two presses through `ConfirmGate` (ASSEMBLE, then CONFIRM ASSEMBLE) place the
  recipe's `OrderGoal` (`RecipeOrder`) through `ShellActions.Execute`, a planner order and never a
  task queued by hand, and the bot is an item of the bot tier, delivered to the hangar, with no
  robot created. While the order's draft carries `DraftIssueKind.HangarFull` the button reads
  HANGAR FULL and is disabled rather than arming, read off the draft (`ShellContext.ComposeDraft`)
  and never re-derived in the view. QUEUE BUILD is hidden for them because ASSEMBLE is the control
  that orders. Every other template is still
  only composed. Its live reading is the build cost, which compares against
  `WorldSnapshot.Resources` through one shared `VesselStock` rather than inventing stock. Its vocabulary is fixed and deliberate — **loadout
  template**, **socket**, **fitting** — and *fitting* is not *module*, because `module` is the
  shipped bulk commodity; *fitting* is the word `2026-08-21-bot-composition-design.md` settled, and
  the mock's earlier placeholder *part* is gone. It is presented as a **glass console**
  (`docs/superpowers/specs/2026-09-14-glass-console-loadout-editor-design.md`): `LoadoutStage` draws
  the frame's line art from `assets/loadouts/frames/`, rasterised at runtime and tinted and glowed
  by `projection.gdshader` from `ShellPalette.Projection`, with one `FittingBox` per socket joined to
  its connector by a leader line and a `FittingPicker` beside the selected box. A preview rolls up a
  **copy** of the template, never the template, so it cannot reach the undo stack. Box placement
  lives in a JSON sidecar beside each frame SVG, read by `Dimenship.Shell`'s `FrameArtSerializer`;
  box positions are authored and **never moved automatically** — `StageGeometry.Problems` reports a
  collision instead — and a bad sidecar falls back for the whole frame to a plain column that names
  the problem. Frame SVGs import as Keep File because the stage reads their source; fitting images
  are found by convention at `assets/loadouts/fittings/{id}.svg`. There is no drag and drop. See
  both specs, including their *Not built* lists, before building anything on it.
- **A new game of a scenario with an `intro` opens it as a story plate on rising glass**
  (`CampaignIntro`, `docs/superpowers/specs/2026-12-12-projection-panel-and-campaign-intro-design.md`,
  whose Part 1 projection panel this replaced and was never built). No shipped scenario has one
  since the Introduction was removed, so it shows only for content that adds one. The start screen
  offers Campaign, then one button per scenario (Free play), then Settings and Quit, and records the
  press in `ShellLaunch` across `ChangeSceneToFile`, as `DemoSession` does; the driver starts from
  `ShellContent.NewGame(ShellLaunch.Scenario)`, and `ShellLaunch.TakeIntro()` answers true once
  per new game, so nothing records that the intro was seen. Campaign records the `campaign` scenario,
  which has no intro. The intro is the demo's glass and the demo's plate, not a copy of either: the
  scrim with its frost, a `GlassSlab`, `ProjectorGlass` under an empty `Projector` box, and a `PlateFrame` timed by
  `GlassPlateMotion`, with `GlassPace.First` on a new game and `Later` from the Vessel menu's
  *Introduction* (present only while the running scenario has one). It pauses the vessel and
  suspends the accelerators, and closing resumes neither the clock nor anything else; the settings
  menu's close keeps the keys suspended while the intro or a demo panel holds them. A press while
  it reveals finishes it, BEGIN or Esc closes it once whole, and its drawings are fitted to the
  centre view so the sentences still fit at 1280x720.
- **The lawyer's plate is `CampaignIntro` again, opened mid-campaign** (launch holoscreen spec, step C), and it
  opens only in a campaign with story locks that is not the demo's (Campaign's lawyer is its own beat),
  with three constructor parameters the intro leaves at their defaults: `closeText` (`CONTINUE`, where the
  intro says `BEGIN`), `commandText` (`GO TO LAUNCH PAD`, a button before the close button that raises
  `Commanded` and then closes the plate as CONTINUE does; with it present the footer's gap widens, or the
  two buttons' corner brackets meet) and `note` (the footer's line, `VESSEL MENU › LAWYER'S REQUEST SHOWS THIS
  AGAIN` where the intro's names the Introduction; the wording is the implementer's and the owner's to
  change). **When it opens:** `ShellRoot.OfferLawyerPlate` is asked **every frame**, not on a new snapshot,
  because a trip that lands under the launch holoscreen or settings must wait for that to close and the
  clock may be paused by then, so no snapshot would come to ask again. It opens only when `LawyerRequest.Due`
  holds on the latest snapshot, the shell is not a demo's and not a rehearsal's, no new game's intro is
  still to open, the centre view has a size, `KeysHeld()` is false and it has not been offered before: the
  session guard `_lawyerOffered` is set when it opens and not saved, and without it a kernel refusal of
  the flag (content whose sites no longer wait for it) would reopen the plate every frame. It is held in
  `_intro`, so the intro, the holoscreen and the plate cannot stack, and it pauses the vessel and holds
  the keys as the intro does; it does not switch the centre view. **On the first close, by either button
  or Esc, the shell records `RecordStoryFlag(lawyer_request)` through `ShellActions.Execute` (a refusal is
  a pushed warning), then releases the keys (`Suspended = KeysHeld()`), then, if GO TO LAUNCH PAD was the
  button, calls `GoToLaunchPadRequested`**, in that order, so the day-behind site is open by the time the player
  reaches the pad. The Vessel menu lists *Lawyer's request* while the snapshot holds the flag, rebuilt on
  the menu's `AboutToPopup`, and it replays the plate at `GlassPace.Later` with `record` false: a replay
  records nothing, so the kernel is never asked twice and logs no refusal, and its GO TO LAUNCH PAD still
  works. The menu calls `OpenLawyerPlate` directly, as *Return to start screen* and *Quit* do, and not
  through a new `ShellActions` command. A Vessel popup already open when a trip lands lets the plate open
  under it, as the intro would.
- **The start screen is projector glass over a slow sky**
  (`docs/superpowers/specs/2026-12-14-start-screen-design.md`, Decisions 3 and 4). `SpaceBackdrop` is
  one rect under `assets/space_backdrop.gdshader`: the shell's nebula panning over minutes, three
  depths of twinkling stars, and a dimensional-shift ripple every 24 s from one of five authored
  origins. The shader reads no clock: `Dimenship.Shell`'s `BackdropMotion` answers the pan and the
  ripple from the summed `FrameClock.StepMs`, reduce motion holds that sum at zero (the centred
  still frame), and the Backdrop setting off swaps the nebula for the flat floor. The menu takes the
  shell's theme and stands on `ProjectorGlass`, its commands `ShellTheme.ApplyProjected` in
  capitals, and rises as a briefing does (`GlassPace.First` once per process, `Later` after, whole
  under reduce motion); a press while it rises finishes it and is consumed. Along the foot of the sky, outside
  the glass and still from the first frame, `StartScreen.PrototypeNotice` says the game is a proof of
  concept whose art, music and voice are mostly AI-generated placeholders.
- **The start screen's Campaign entry is the only way the director runs** (publisher demo spec D5
  and D10; `docs/superpowers/specs/2026-12-14-start-screen-design.md`). The publisher demo *is* the
  story's first campaign: what a player gets from Campaign is what the publisher sees, and the code
  keeps the demo's names (`DemoSession`, `DemoOverlay`, `PublisherDemo`) rather than churn them.
  Campaign is first on the start screen and takes focus. It calls `DemoSession.Request()`, a static
  flag because `ChangeSceneToFile` frees the start screen before the shell exists, and `ShellRoot`
  calls `TakeRequest()`, which reads and clears it, so a spent request can never make a later Free
  play run the beats over a player's own vessel. **What is the presenter's and not the story's
  sits behind `DemoSession.Presenting`**, set for the life of the process by the `--presenter` user
  switch, or by `--rehearse`, whose autopilot presses F8: the presenter kit (F5 to F8) exists only
  then, and **a presenter's Campaign neither reads nor saves `user://layout.json`**, as a rehearsal
  does not, and opens on `ShellRoot`'s Defaults. A player's Campaign reads and saves the player's
  layout as Free play does, with its focus set to the base graph, which the first hint names, because
  a Campaign that read the file alone opened on whatever view was last showing (a playtest found
  Robotics). A player's Campaign cannot be saved and resumed mid-story yet: the director's memory is
  not in `WorldState`, and only the checkpoints carry it. A demo shell adds `DemoOverlay` (a `Control` over the shell, never a
  `Window`, for the frost shader's sake) over the shipped vessel: glass briefings, a story
  plate and a corner objective tracker, all built once. The overlay holds `ShellActions.Suspended`
  while a panel or plate is up and releases it while tracking, and closing settings asks
  `DemoOverlay.HoldsInput` before it releases the flag. As it starts holding, the overlay calls
  `DemoPorts.MakeWay`, which the shell binds to an open launch holoscreen's own `Close()` (Ruling
  F-3), so a beat completing under the screen raises its briefing in sight and the keys pass on as
  every close passes them. The four story plates' sentences (intro,
  lawyer, lead, Mara's reply) are the story's, from `docs/Story v0.1.md`; the
  directives, hints, trace lines and outcome headlines are authored copy. **The demo ends by waiting on
  Mara** (`docs/superpowers/specs/2026-12-14-demo-watches-the-night-again-design.md`): the lead plate's
  button is `Beat.CloseText` (SUBMIT TO MARA, which `StoryPlate` shows in place of CONTINUE; a lead is
  confirmed and never chosen), and acknowledging a `Beat.SubmitsLead` beat makes the director remember the
  tick (`DemoDirector.LeadSubmittedAt`, in `DirectorMemory` and the checkpoint file, version 2). DIRECTIVE 8
  (`prepare`) has three **suggested** objectives (`Objective.Suggested`: they tick like any other, the
  checklist draws them faint and worded `Suggested · `, and the director advances when every *required*
  one holds) and one required, `PublisherDemo.ReplyArrived`, `ReplyLagTicks` (440: the playthrough's gap plus `PresenterTicks`, measured on the
  playthrough) after the press. The crew line counts only a Rift trip of two bots launched after the lead.
  F8 runs to her reply when nothing else is under way (`DemoDirector.ReplyPending`, `FastForward`'s
  `storyPending`), and the demo ends on her reply's plate. The debrief is a view of the overlay's briefing panel, bound to the
  director's `DebriefRecord`, and the program beat opens Programs on Corridor Watch through
  `DemoPorts`, whose first three delegates (program, whether it is open, open it) keep the overlay
  from knowing how the shell is laid out; `Program` is converted afresh on each call, never cached,
  because a cached one would be the same object after the player edited the draft. **A demo trip
  plays in the console's Missions panel, as every launch in any campaign does** (mission monitor
  spec, Decisions 9 and 10); the demo's own centre panel (`MissionAnimation`) is gone, because two
  renderings of one trip would drift and the meeting would show a view the game does not have.
  What stays the demo's is the staging, through four more ports. On the snapshot delivery that
  first picks a new mission id (`TripOnScreen.Pick` over `DemoTimelines.Sites`, while tracking) the
  overlay calls **`FeatureTrip`** with the trip's pad, which features that pad's feed on the mounted
  Missions panel as selecting the pad does (`MissionMonitorPanel.Feature`), so the demo never relies
  on the monitor's own rule for a launch; **`RaiseConsole(true)`**, which sets the console split so
  the console is `ShellRoot.RaisedConsolePermille` (40%) of the window; and **`RunTrip`**, which sets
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
  The tracker stays in the centre view's top-right corner, above the raised console, so "The craft
  is home" ticks in sight. The base graph fits again as the console rises and falls, while the
  camera is still the fit (`ShellContext.GraphFitted`), so the Launch Pads stay in view through the
  trip; a camera the presenter moved is kept, and the pad's inspector stays up beside it. **The driver runs first in every frame** (`ProcessPriority = -1`),
  so the shell delivers the tick the driver has just advanced to before any view reads `TickPhase`;
  in tree order the shell delivered first, and on every frame a tick landed the trip and the belt
  cargo were drawn most of a tick back. The overlay never holds the accelerators during a trip. The
  bot's corridor moves are **derived from the same walk the debrief judges** (`CorridorWatch.Walk`);
  only the patrol, the cleaner and the Rift's work are authored. **The feed and the cards draw a trip by
  `ShellContext.TripProgram`**: in a demo shell `DemoDirector.ProgramOf`, the program the trip
  launched with, read off the current director so a jump's restored one answers; in a
  campaign, or for a trip not yet captured (the frame the console is handed the launch before the
  director sees it), the program on screen. So a presenter who edits Corridor Watch mid-flight and
  features the trip again still sees the walk the debrief judges. **The scene is traced on as a trip opens** (Plan 6), over `SceneTraceMs` (600 ms)
  of the frame's own delta and not of ticks, so a paused trip still shows its scene drawn in; the
  craft, bot and patrol stay hidden until it is whole. A scene that will not load costs the art and
  not the trip: the feed names the problem over its readings, which go on following ticks. The recipe
  presets, ASSEMBLE, the Mission domain and Corridor Watch are mock content and live in every
  campaign (D11); only the director, beats and story texts are demo-only. The Launch Pad's controls are not part of the demo:
  `PadControls` (LAUNCH, CANCEL, UNLOAD TO HOLD) are in the inspector of any built pad, in any
  campaign. LOAD and the SITE picker are gone: LAUNCH opens the holoscreen (`ShellActions.LaunchRequested`,
  below), CANCEL is offered in `Preparing`, and CANCEL and UNLOAD go through `ShellActions.Execute`.
  LAUNCH is offered whenever the pad has no craft under way, with or without a bot free, because the
  screen shows the empty bay and says why, where a button greyed out by a second copy of the launch
  rules would drift from them. The demo launches through the same screen, and its directives name
  MINING or INVESTIGATION and the site, then CONFIRM LAUNCH.
- **A pad's LAUNCH opens the launch holoscreen, and the launch is chosen and confirmed there**
  (`LaunchHoloscreen`, `scripts/ui/launch/`; `docs/superpowers/specs/2026-12-13-launch-holoscreen-design.md`
  Decisions 3 and 12). It renders `LaunchComposer` as `OperationsFocus` renders `ComposerModel`: a choice
  sets state, a refresh follows against the latest snapshot, and the view draws what the model says.
  The player picks the mission type, then the site, sees the craft with its bays (placed by `BayLayout`),
  the hangar's bots on a rail and the trip as a bar (`TripBar`, drawn from the kernel's own phase lengths,
  so the bar and the trip cannot disagree), and presses CONFIRM LAUNCH, which issues the composer's `LaunchExpedition`
  through `ShellActions.Execute` and closes on an accepted launch; a refusal stays on the screen in the
  kernel's words. `ShellRoot.OpenLaunch` is `ShellActions.LaunchRequested`, from the pad's LAUNCH and from
  a double-click on a built pad's card, and opens it only for a built pad with no craft under way. The
  screen is a `Control` over the shell, never a `Window` (the frost samples `SCREEN_UV`), on the demo's
  projector glass at `GlassPace.Later` (reduce motion opens it whole), framed over the centre view and
  the console so the inspector stays visible. **It holds the accelerators and does not pause the
  vessel**, because the spec asks only that it hold the keys; Space does nothing while it is up, because a focused button
  would take it as a press, and Esc closes the bay picker, then the screen. A key or click during the rise
  finishes it and is spent there, the presenter's keys excepted, and `Revealing` says it is still rising.
  **Its content is hidden, not merely transparent, while the glass rises**: the craft, the thumbnails and
  the site are drawn through the projection shader, which writes its own colour and ignores a modulate.
  **A mission type the story still holds back is drawn, dashed, and cannot be pressed** (step C): in
  Campaign before the lawyer's plate is acknowledged, Investigation is a `DashedPanel` (the glass with a dashed
  `ProjectionLine` outline, a lock, the type's name, `AWAITING A REQUEST` and the composer's reason in a
  wrapped sentence, `Opens when the lawyer asks for evidence.`), `Render` choosing it over the type's button
  by `LaunchComposer.KindLock`, and it takes no press. A locked site inside an open type is a disabled
  dashed button whose detail lines say the same two things and whose tooltip carries the reason; that case
  is unreachable on shipped content. The screen is built afresh on each opening, so one opened before the
  flag shows Investigation locked and one opened after it shows it open, and in free play no
  lock is ever drawn, because `KindLock` is null there.
  The craft's bays are authored on its drawing: `assets/missions/glyphs/craft.json` is a
  `FrameArtSerializer` sidecar, as a loadout frame's is, naming each bay's anchor and its box, and
  `CraftBaysSidecarTests` holds it. **A bay is filled from its own picker** (`LaunchHoloscreen` opens
  one beside the bay pressed, titled `BAY 2 · CHOOSE A BOT`, and `Pick` calls `Fill(bay, bot)`), an empty
  open bay says `ADD A BOT` when a spare is free and `ASSEMBLE ONE IN ROBOTICS` when none is, a closed one
  `CLOSED · SITE LIMIT 1`, and a picker row says `NONE IN HANGAR` or `ALL IN BAYS` for a bot it cannot
  give; an emptied bay and an untouched one read alike (Ruling TB5-2). The view's own spare count only
  chooses copy and `Fill` stays the arbiter. The route's ring draws one segment per round, thick for a
  round with one lane and n thin concentric arcs for n, and `TripBar` scales to the one-bot trip when
  a crew saves time, leaving the crew's trip with a dashed outline run on to `1 BOT 3:30`. The hangar's
  rows say `IN BAY 1` or `IN BAYS 1, 2`. `FlightPlanStage` takes the composer's bay count, and a bay the
  sidecar gives no anchor falls back to step A's column with the notice `CRAFT ART UNAVAILABLE`.
  **A four-bay craft must also move bays 1 and 2's boxes** in `craft.json`, because bays 3 and 4 stand a
  column starboard of them and the shipped boxes would put that column over the hull. **`ShellRoot.KeysHeld()` is the one predicate for releasing the
  accelerators**: the settings menu, the intro, the holoscreen and the demo overlay each used to release
  them alone, so closing one under another handed the keys back while a briefing was still up. Every close
  asks it, and the overlay asks `DemoPorts.KeysHeldElsewhere`, which is it without the overlay's own
  hold, or the overlay would block its own release.
- **The hangar is a card on the base graph, docked to the pads by clamps, and the selected card has a
  halo.** `StorageCard` says HANGAR rather than HOLD for exactly the storage some executor names as its
  hangar (read off the snapshot, so a renamed archetype changes nothing) and lists bots alone, counted
  (`EXTRACTION BOT ×2`), because the snapshot lists every item in every storage and a hangar's first
  rows were matter mix, hydrogen and basic metals at nothing, which it can never hold. A pad is joined
  to its hangar by a **docking clamp**: no transport line and no belt, one structural edge per facility
  that names a hangar (`BaseGraphFocus.Clamps`; its id carries a colon, which no catalog id can),
  routed with the belts by `GraphRouting`, drawn in `ShellPalette.ClampLine` at `ClampWidth` (twice a
  working route's), dimmed with its pad while the pad is unbuilt and skipped by the belt layer. The halo
  is `NodeCard`'s: drawn outside the frame in `ShellPalette.Projection` (`HaloWidth`) at
  `SelectionHalo.StrengthPermille`, with elapsed time summed from `FrameClock.StepMs` and processing on
  only while the pulse runs. **It pulses once on a change of selection and is settled on a restore**: a
  graph remounted with the selection it already had draws the halo steady, so a view change does not
  pulse again. A selection made anywhere reaches the graph through `PanelBase.OnSelectionChanged`,
  because every selection goes through `ShellRoot`'s one handler. An unbuilt card keeps its dashed
  outline inside the halo.
- **`GO TO LAUNCH PAD` is a command, `ShellActions.GoToLaunchPadRequested`, used by the Debug menu and by
  the lawyer's plate** (`Labels.GoToLaunchPad`; the Debug menu exists in debug builds only, `OS.IsDebugBuild`,
  beside *Advance 1 hour*; the plate's button is the one above). The demo's directives still keep their
  ACKNOWLEDGE and carry no such button (spec Decision 3), because the command would change the
  rehearsal's route. It picks the pad by `LaunchPadChoice.For`, parks the node in
  `ShellContext.PendingGraphFrame`, switches to the base graph, selects the pad **after** the focus
  change, so the mounted graph has built its cards and the halo pulses (a selection made before would
  draw settled, as a restored one does), clearing the selection first if the pad is already selected,
  because a card pulses only on a change, and opens the inspector. The graph centres the card one frame
  later with `GraphCamera.Centre`, once the inspector's narrowing has taken effect, so the card is centred
  in the view the player then sees. It never opens the holoscreen: it points at the pad, and LAUNCH is
  the player's to press.
- **The console's default panel is the Mission Monitor, titled Missions** (`mission_monitor`,
  `docs/superpowers/specs/2026-12-13-mission-monitor-dock-design.md`), and it shows every craft away
  in any campaign. `MissionMonitorPanel` is a row: the featured feed takes the width, and every other
  feed is a square `MissionCard` at the right edge. There is a feed per Launch Pad with something to
  show, in the pads' declaration order (named `PAD 1`, `PAD 2` by that order), and one for events,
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
  in words, never the log's line**: `EventNews.IsNews` is a launch, landing or cancel, a facility built,
  an order done or short, an alert, the story moving on and a frozen belt, and nothing routine (runs,
  hauls, queued tasks, claims, waits), and the count is of news only. They once showed the log's own
  line, `T+00:06:43 LAUNC DOCK_A mission=0.001`, under a count of every event, which read `76 NEW` over
  the extractor's runs through a quiet demo. A sentence names labels (`Launch Pad 1 launched to the
  Shallow Rift`; on the pad's own feed, `Launched to the Shallow Rift`) and carries no tick. `LatestNews`
  is kept on the model because the snapshot's recent events are a window routine work scrolls a landing
  out of. The log itself is unchanged and shows everything, in its own terms. `event_log` stays
  registered, so a saved layout that chose it keeps it. **The featured feed (`MissionFeedView`) fills
  its view and is never letterboxed**: the scene's window is `PointOfInterest.Frame` of the view's
  own shape around `MissionScene.Focus` as a trip is bound, never taller than the scene's `viewHeight`
  (the Rift's is 200 of its 300 units, so its small miner reads). **After that the camera stands still
  while the focus is a quarter of the window (`FollowMarginPermille`) inside every edge, and follows
  only when it comes nearer one** (`PointOfInterest.Follow`, per axis, just far enough), easing there
  by `1 - 0.5^(StepMs / 120)` of the gap per frame and snapping on a new trip: a camera that kept the
  drone centred moved with every step it took. A card is still `Frame`, centred, because it is a still.
  On a resize the window takes the new shape in the same frame and keeps its corner. The scene is
  traced on as the trip is bound, and its rock actors fade in over the trace's last 150 ms. **The Rift is drawn as mining**
  (`docs/superpowers/specs/2026-12-14-rift-mining-animation-design.md`): each sortie's rock is cut in two,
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
  Its readings sit on `ShellTheme.Scrim()` strips: a header (pad, site, phase or ALARM, sortie, and
  HOME IN as a `Value`), the cargo bar (`MissionSorties` mined of the amount, or the trip's share at
  a timed site) and a ticker of the latest news whose subject is the pad. A trip with no
  `TripClock` moment (cancelled while preparing) reads `PAD 1 · SHALLOW RIFT · CANCELLED` with no
  HOME IN and an empty bar over its last frame, and binding a trip clears every reading first, so
  no header or ticker outlives its trip. Together they take at most
  20% of the view's height; the bottom strip is dropped first, then the header. **A card is calm**: a
  `MissionScene` with `Traced = false`, cropped to its own square around the focus, presented only
  when its standing (mission, phase, sortie, attention) changes, with the phase word, a thin trip
  bar and an attention dot (News `TextPrimary`, Waiting `StateWarn`, Trouble `StateFault`). Its side is
  the row's height, at most 180, shrinking to fit 40% of the width down to 96; below 96 it keeps its
  words only. The cards sit in a plain `Control` that the panel lays out, never a box, because a box
  would feed their size back as the row's minimum and the console could not be dragged shorter. The
  featured trip is presented every frame with `TripClock.Of` over the delivered tick and
  `ShellContext.TickPhasePermille`, the one place the driver's float becomes the trip clock's integer.
  **Outside a demo a mined sortie moves in real seconds, whatever the trip's length** (`PacedSortie`,
  spec Decision 7): the readings stay the kernel's, but the drone is drawn three seconds flying out, then
  a four-second loop of cut and collect, then, in the last three real seconds of the kernel's slot,
  flying back and unloading. `ShellContext.MsPerTick` (`1000 / Speed`, and the speed it will resume at
  while paused, so a paused feed stands still where it was and never mends a half-mined rock) is what
  `MissionFeedView` hands it, with `TripClock.PhaseMilliTicks`, the milli-tick reading the phase
  permille is rounded from: the real time in a sortie is the kernel's time in its slot at that speed,
  a pure function, so a feed shown mid-sortie, a resume after a pause and a speed change all draw the
  drone where the kernel has it and the feed keeps no clock to re-seed. **A demo shell, the corridor
  (a timed site: its walk is anchored to the patrol) and a slot too short in real time to hold the
  out and the back (every sortie at ×30) all draw the kernel's moment unchanged**, so the demo stays
  tick-locked and timed for ×5. A crew is paced as one: every lane shares the round's five steps, so one drawn
  permille puts every miner on the same step and a short last round leaves the further lane aboard. There is no beat queue: the departure and landing are the kernel's own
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
  card, which is a calm still, the second miner may be out of frame while the words say `2 BOTS`; the
  alarm ring belongs to lane 0. `MissionMonitorPanel.FeaturedTrip` is for the demo (its `TripFeatured` port, above). The default
  layout opens the console at about 250 pixels at 1536x864 (`ConsoleSplitOffset` 196, measured on
  screen); a saved layout keeps its own, and the demo raises it to 40% of the window while a trip
  plays.
- **A briefing is revealed as rising glass, then a trace, then a flicker, and a plate in sequence**
  (publisher demo spec D3 and D12, Plan 6). **The briefing is projector glass, as the owner's sketch
  draws a mission directive** (`docs/Dimenship Projection Panel Sketch.jpg`): `ProjectorGlass` draws a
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
  every other drawing stays beside its orders. A beat with no drawing to show (the debrief) keeps the width and takes its text's height,
  because a 16:9 pane holding four lines of trace read as an empty screen. The campaign intro is 16:9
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
  one strip. **The demo's opaque plate scales with the window** (`StoryPlate.Fit`): frame, column and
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
  `_Process`, and that one stray call cleared the trace's vectors halfway through a reveal. **The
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
  open. F5 to F7 jump to a checkpoint (`{visit:00}-{beatId}.world.json` and `.demo.json` under
  `res://demo/checkpoints/`, named by visit because the debrief is visited twice); F8 lands on
  none. **A jump is resolved by beat, not by visit**: `CheckpointChoice` picks the checkpoint for
  the beat on screen and whether the recording has been made, because the director's visit count
  equals a stem's number only on the scripted path (spotted once, fixed once), and a second
  failure or an early fix moves it off. F6 and F7 step from the checkpoint F5 would have chosen,
  and a beat with no checkpoint in that state is a logged warning that changes nothing.
  `PresenterKit` reads and checks both files before anything moves and hands the whole checked pair
  to `ShellRoot`'s restart; a refusal is a logged error and changes nothing. A jump **rebuilds the
  driver's engine, the director and the overlay**, never edits them, and **lands paused on the base
  graph**. It also **replaces the Corridor Watch draft in Programs with the checkpoint's
  program, which discards the player's edits to it**: a jump back to before the fix opens the
  preset, and a jump to the fix beat opens the fix.
  Fast-forward runs the wait to its end and no further: it stops when a craft under way is
  Delivered or Cancelled, when a plan leaves Active while no craft is away, when work queued by hand
  finishes (the same rule as a plan, behind the same "no craft away"), or when the director would tick
  an objective, does nothing when nothing is under way unless Mara's reply is pending (then it runs to
  it, `storyPending`), is ignored while a briefing or
  plate is up, and is capped at one hour of ticks. **Work queued by hand counts only if it has an end**:
  a transfer of a stated quantity, or a production of a stated number of runs, which is what UNLOAD TO
  HOLD queues, with no plan. Without that F8 after UNLOAD saw nothing to wait for and advanced nothing,
  and the Matter Mix then went down the line at the clock's speed. Open-ended standing orders (the
  Hydrogen extractor's run and the line out of its buffer) are never a wait, or every press between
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
- **`--rehearse` is the only way the autopilot runs** (Plan 7, `docs/superpowers/plans/2026-12-12-publisher-demo-7-rehearsal-kit.md`).
  The start screen's `RehearsalArguments.Parse` over the user args (after the bare `--`) calls
  `RehearsalSession.Begin`, a static flag never cleared, because it is the life of the process and a
  spent one would let the shell's second read find the presenter's own layout and save over it. An
  `Autopilot` node on the tree's root then presses Campaign and plays beats 0 to 8 the way a presenter does,
  and without the switch no such node exists. **It never reads or writes `layout.json`**: `ShellRoot` uses
  its Defaults while `RehearsalSession.Active`, so a rehearsal on the meeting laptop moves nobody's
  panels and two reports of one build start from one layout. **All its time is frame time**, the sum of
  process deltas and never a wall clock, so a `--fixed-fps` or `--write-movie` run reports what a live
  one does. It judges the run against D1 through `RehearsalReport` and writes `report.md` into
  `--rehearse-out`; **its exit codes are 0 clean, 1 findings, 2 incomplete**, with a 120 s wait timeout
  and a 20-minute cap. **A step it cannot take stops the run and names itself** (`could not press
  CONFIRM BUILD`), through `RehearsalLog.Stop`, so a beat added without a rehearsal for it is a report
  and never a silent wait. `PresenterHands` finds controls by their text and presses them with pushed
  motion, press and release, or with keys, so a button a card covers is not reached past the cover;
  **one move is made through handlers and not input**. `DropBefore` calls
  the palette entry's `_GetDragData` and the block's `_CanDropData` and `_DropData`, because a pushed
  mouse drag is not a reliable Godot drag gesture and a move that sometimes failed would make a
  report that cannot be believed either way; it costs one harmless engine `gui_is_dragging` error
  line per run. The launch is pressed like any other control: LAUNCH, then **a wait for the holoscreen
  to settle** (`LaunchHoloscreen.Revealing`, the one read-only property it needed, because a click
  during the rise is consumed by the skip and an early press would be a press that did nothing), then
  the mission type and the site by their text, then `ConfirmLaunch`, **its own move**: it presses CONFIRM
  LAUNCH and takes the screen's closing as the launch's acceptance, and a launch the kernel refused leaves
  the screen up and the move fails there and says so, where a bare press would wait out the beat's whole
  timeout for a craft that never left. The site `OptionButton`'s `PickSite`, LOAD and the retry of LAUNCH
  after F8 are gone, because nothing waits now. A move answers its own reason when it fails, never a
  caller's guess. One workaround remains, and it prints a `rehearsal:` line when it acts, so a regression
  shows on the console and is not absorbed: it presses Space when the clock reads PAUSED. It reads a demo overlay that has freed itself as the demo finishing
  only when the last beat was on screen, and one gone earlier stops the run (`the demo overlay closed
  in rift`), and it honours the engine's `--resolution WxH` itself, from `System.Environment.GetCommandLineArgs()`,
  because the settings applier overwrites the window size at startup. `tools/rehearse.sh OUT_DIR
  [--movie]` runs the exported build at 1920x1080 and prints the report's path, and `--movie` records
  the fallback video from the release template (MJPEG works there: 4:31 is 943 MiB at 1080p). The
  record is `docs/reviews/2026-12-12-publisher-demo-rehearsal.md`: at its HEAD the demo rehearses
  clean in 5:22 at 1920x1080 through Mara's reply (before the wait was added it was 4:30 at 1920x1080 and at 1280x720), and it lists what is open for the owner, among it that a plan finishing during a demo
  trip still pauses the driver under the animation (the campaign's rule, kept). The presenter's own
  page is `docs/publisher-demo-rehearsal-sheet.md`.
- `OperationsFocus` and everything under `scripts/ui/focus/operations/` is **not** a concept mock,
  unlike `ProgramsFocus` and `LoadoutsFocus` beside it: it is the first surface in `dimenship/` that
  calls into the kernel rather than only reading a snapshot. Its composer state and rules are
  `ShellModel/ComposerModel` (R5); the view keeps the widgets, the build picker and the REPLANNED
  flash, and renders what the model says. The composer holds a `PlanDraft` from
  `ShellContext.ComposeDraft` (bound to `SimulationDriver.Draft`); edits go through
  `ShellContext.AdjustDraft` → `PlanDraftEditor.Adjust`; APPROVE is
  `ShellActions.PlanApproved` as `Func<PlanDraft, PlanApproval>` into `SimulationDriver.Approve`
  then `SimulationDriver.Execute(new CommitPlan(plan))` on success — a deliberate exception to the
  command-as-`Action` table, because a refusal must return on the same press. The draft is discarded on approve or discard, and on nothing
  else: `OnUnmount` parks the composer (mode, target by facility, draft, undo and redo, open plan)
  as `ComposerModel.ToState()` on `ShellContext.OperationsComposer` and `OnMount` restores it without firing the controls'
  change signals, so a view change keeps it and the first snapshot refreshes it against the world
  (UX-01). BACK and "+ NEW" resume it. Session-lifetime; nothing about it is saved. The row list shows the requirement graph (including a construction `ASSEMBLE` root);
  flatten-merge means two rows on one route still commit as one task. Build mode enumerates every
  scenario facility whose archetype names a construction unit, filtered per snapshot to whichever
  the snapshot still reports unbuilt — Reactor Beta, Factory Beta, Factory Gamma and both Launch
  Pads on a new campaign, since the opening build is only the Extractor, Reactor Alpha and Factory
  Alpha. The Alphas name a unit as well (it belongs to the archetype, not the slot) and drop out
  because they open built. Produce has no destination picker: a produce target's destination is
  `RecipeOrder.Destination`, the hangar for a bot and the main hold for the rest (Ruling F-2), so a
  bot ordered here is planned as ASSEMBLE plans it and not refused as a bot bound for the hold.
  Pressing APPROVE clears the draft and disables the button until
  the composer changes, which is what stops a second press from committing the same plan again.
  `Processes` was the last `PlaceholderPanel`; it is not one now. A committed plan's detail carries
  its controls (U1, `OperationsFocus.PlanControls.cs`): priority, hold/release, cancel with a
  confirming second press, and amend, each through `ShellActions.Execute`. They are built once and
  refreshed per snapshot, never rebuilt with the detail rows, and they leave what is allowed to the
  kernel's refusal rather than re-deriving it.
  See `docs/superpowers/specs/2026-09-03-launch-pad-design.md` Decision 8 and
  `docs/superpowers/specs/2026-09-16-editable-production-plans-design.md`.
- **An unbuilt slot reads as unbuilt without a second colour.** `UnbuiltModulate` above is still the
  whole of the colour story — one alpha silhouette, no parallel ramp — and the two signals added
  beside it are deliberately not colours. `ExecutorCard` spends an unbuilt card's schematic line on
  the construction phase instead (`UNBUILT`, `QUEUED`, `PRODUCING`, `IN TRANSIT`,
  `BLOCKED — {root cause}`, `COMMISSIONING`), read off `Presentation/ConstructionProgress.For` rather
  than re-derived, so the card, the inspector and the Operations detail cannot name one condition
  three ways. Before any plan the card writes `DOUBLE-CLICK TO BUILD` there instead of
  `UNBUILT`, because its headline already reads Not built; every later phase names itself. `ShellTheme.DrawDashedPolyline` — mark and space as the separate `ShellPalette`
  constants `DashLength` and `DashGap` — outlines an unbuilt card (`NodeCard._Draw`, over a frame
  whose stylebox gives its border up) and strokes an unbuilt route (`GraphCanvas`), both, because
  `factory_link_ab` and `factory_link_bc` ship unbuilt and a vocabulary covering cards but not the
  lines between them would say two different things about one state. Godot's own `DrawDashedLine` is
  **not** used and should not be swapped back in: it spends one length on the mark and the gap alike,
  and it restarts its pattern per call, which over the eight short segments of a `GraphCanvas` elbow
  arc draws a rounded corner solid. Selection stays a border colour and nothing else, so a selected
  unbuilt card is a dashed outline in the accent — the signals compose rather than contend for one
  channel. Anything that reads `_built`, `_selected` or `_focused` must `QueueRedraw()`, which is why
  `NodeCard.ApplyChrome` does it once for all three.
- **A production facility is blocked only by output it cannot put down** (U3), the same rule as a
  transport line. The card, the inspector and the status bar's alert count read
  `Presentation/ExecutorCondition`, never `ExecutorStatus.AllQueuedTasksBlocked` directly: that
  status also covers missing input (waiting), short energy (throttled) and holds (held), and
  only blocked takes the fault colour. A postpone reason is worded by `Conditions.Describe` and
  nowhere else, and coloured by `Conditions.Colour` wherever it is shown alone (a task row, a log
  line), which reads the same `UtilizationWindow.CategoryOf` standing the card does.
- **The status bar keeps time and health apart, and shows the kernel's alerts** (UX-04,
  `docs/superpowers/specs/2026-10-19-ux-review-adoption-design.md`). Time is PAUSED or RUNNING ×N;
  health is NOMINAL, ATTENTION, BLOCKED, CRITICAL or the driver's fault. The attention summary
  counts blocked facilities and lines (U3) plus `WorldSnapshot.Alerts`, skipping an
  `ExecutorBlocked` alert the derived reading already covers, and each press opens the next item.
  Before it, `Alerts` was read nowhere in the shell and `PlanWaiting` reached no screen. That spec
  also fixes the colour vocabulary: `Accent` for selection, `TextPrimary` for routine and held,
  `StateWarn` for waiting, `StateFault` for output that cannot be put down. The rail and zone
  headings no longer use `StateWarn`. A new campaign starts paused, and a concept view's
  `PanelDescriptor.PreviewNote` marks it PREVIEW on the rail with a sentence saying what is kept.
- **The inspector builds an unbuilt slot itself** (U4,
  `docs/superpowers/specs/2026-10-11-playable-inspector-and-move-control-design.md`). It composes
  the draft through `ShellContext.ComposeDraft`, renders `BuildQuote`, and commits through
  `ShellActions.PlanApproved` on a second press (BUILD, then CONFIRM BUILD). Any other selection
  disarms it. This reverses construction-interface Decision 3, which kept feasibility in
  Operations. A built facility's QUEUE renders `FacilityQueue`. A `DetailRow` whose line names a
  plan takes a press and opens Operations on it, reading the plan from the line it holds now. The
  plan detail's controls gain MOVE, from `MoveOptions`, which issues K6d's `MoveWork`. Draft issues
  are worded by `Labels.Issue` and nowhere else. **The side zone is a fixed width**
  (`ShellRoot.InspectorWidth`, 320, as its minimum), because it is as wide as its content's minimum
  and the inspector once set it: a pad with a craft away stood wider than a factory, so each
  selection moved the graph's edge. So nothing in the inspector may ask for width: a row's value
  takes the rest of the row and wraps, a row's name keeps its width up to `NameMaxWidth` and is then
  cut with an ellipsis and a tooltip, and the title and the pad's readings wrap. A Launch Pad's
  standing is `Conditions.Standing(condition, underWay)`: `Preparing launch`, `Craft away` or
  `Unloading` while its craft is under way, where its condition alone read Idle beside a mission
  line reading WORKING; the card and the inspector both read it.
- **`ShellActions.OperationsRequested` is the inspector's VIEW PLAN and queue-row action**, carrying a
  `PendingOperationsTarget` that `ShellContext` parks for `OperationsFocus.OnMount` to consume — the
  same reason `CurrentSelection` is parked there, since the panel that will read it does not exist
  when the button is pressed. It is a separate command from `FocusRequested`, not a widening of it:
  one says "show me that view" and the other "show me that view opened on this slot", and merging
  them would put a payload on every focus switch that only one of them ever has. The base graph's
  camera moved to `ShellContext.GraphZoom` / `GraphPan` for the round trip that button starts, since
  `Zone.Show` frees the panel on every view change — and `BaseGraphFocus.OnMount` restores the pair
  **and then calls `ApplyTransform()` again**, which is easy to leave out and is the only thing that
  writes the canvas's `Position` and `Scale`; `_Ready` has already run by then, with the resting
  camera. Session-lifetime state, deliberately not in `user://layout.json`. Alongside it,
  `FacilityArchetype.purpose` is a required one-sentence player-facing string in the catalog, read by
  both the inspector's PURPOSE row and the construction preview's capability line — content, never
  derived from `FacilityType`, so a fifth facility kind is a content edit and not a code change. See
  `docs/superpowers/specs/2026-09-13-vessel-construction-interface-design.md`.

## Building and testing

```bash
dotnet build DimenshipGame.sln
dotnet test tests/Dimenship.Core.Tests
dotnet test tests/Dimenship.Shell.Tests
dotnet test tests/Dimenship.ShellModel.Tests
dotnet test tests/Dimenship.Replay.Tests
dotnet test DimenshipGame.sln          # all four suites

# A replay: content root, then script. Prints a Markdown report to stdout.
dotnet run --project tools/Dimenship.Replay -- dimenship/content tools/Dimenship.Replay/scripts/smoke.json
# The same, under a reference controller: queue-order (default), replenishment or improved.
dotnet run --project tools/Dimenship.Replay -- dimenship/content tools/Dimenship.Replay/scripts/e1-b-urgent.json improved

# A refactor's behaviour check: every script under every policy, built at a base ref and in the
# working tree, reports diffed. Exit 0 only if all are identical. About five minutes.
tools/replay-diff.sh master
# Across a commit that adds a required content or script field, the base build refuses the working
# tree's content, so every run fails. --base-content gives the base its own content and scripts; a
# difference may then come from content as well as code, so it is never the check for a refactor.
tools/replay-diff.sh --base-content master

# The demo: re-record its checkpoints after a content or beat change, then export the Windows build
# and ask it whether its checkpoints load (fourteen `ok` lines, exit 0).
dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints
GODOT=<console exe> tools/export-demo.sh && build/windows/Dimenship.console.exe --headless -- --verify-checkpoints

# The rehearsal: the exported build plays the demo by itself and writes OUT_DIR/report.md (exit 0 clean,
# 1 findings, 2 could not finish). --movie also records OUT_DIR/dimenship-demo.avi, the fallback video.
tools/rehearse.sh build/rehearsal/run [--movie]
# On the meeting laptop, in PowerShell, from the build folder (the console exe, never Dimenship.exe):
#   .\Dimenship.console.exe -- --rehearse --rehearse-out C:\rehearsal
```

Notes:

- `dimenship/Dimenship.csproj` uses `Godot.NET.Sdk/4.7.1` and needs that SDK on the NuGet feed; the
  non-Godot projects build with a plain .NET 8 SDK. **If only the SDK for plain projects is
  available, build and test the `src/`, `tools/` and `tests/` projects directly rather than the whole
  solution** — the kernel and shell suites are where the behaviour lives.
- There is **no `dotnet` toolchain preinstalled in the cloud session container**, but Ubuntu's
  archive is reachable: `apt-get install -y dotnet-sdk-8.0` installs a .NET 8 SDK that builds and
  runs the `src/`, `tools/` and `tests/` projects, and `dotnet build dimenship/Dimenship.csproj`
  compiles the Godot assembly too, since `Godot.NET.Sdk` comes from nuget.org. Microsoft's own download hosts are blocked there.
  Where no toolchain can be had, verify by reading carefully, and do not claim tests passed if you
  could not run them.
- CI is `.github/workflows/ci.yml` and is **on-demand only** — `workflow_dispatch`, run from the
  Actions tab against a chosen ref. It restores, builds and tests `src/`, `tools/` and `tests/` on .NET 8,
  uploads the `.trx` results and writes a per-suite table to the run summary, then builds the Godot
  assembly as its own step (`Godot.NET.Sdk/4.7.1` resolves from nuget.org, so a stock runner is
  enough; the step is separate, and behind an input, so an SDK-availability failure is never
  mistaken for a failing suite). Nothing runs on push or on a pull request; a run happens because
  someone asked for one.
- **NUnit is held at 4.5.1 in both test projects, on purpose.** 4.6.0 added an
  `Assert.Throws<T>(Action)` overload beside the existing `TestDelegate` one; both are void-returning
  and take no arguments, so every lambda call site becomes `CS0121` ambiguous and the kernel suite
  stops compiling entirely. The pin carries that reason in a comment beside it. Raise it only once
  NUnit withdraws the overload.
- Every project targets `net8.0`. The GDD says .NET 10; the repository does not, and the specs
  record that discrepancy deliberately. Do not "fix" the target framework without being asked.
- Godot itself is only needed to run the game (`dimenship/project.godot`, main scene
  `res://scenes/StartScreen.tscn`).

## Code conventions

- **Nullable reference types are on everywhere**; `ImplicitUsings` is on in every project.
- Ids are `readonly record struct` wrappers over a `string` or `long`, one per concept, each with a
  `ToString()`. Do not pass bare strings where an id type exists — the whole point is that
  "Factory Alpha" (an `ExecutorId`) and "standard factory" (a `FacilityArchetypeId`) cannot be
  confused.
- Immutable data is `sealed record`; live mutable state is `sealed class` with `required` members.
- **XML doc comments explain *why*, and name the failure they prevent.** This is the house style and
  it is unusually consistent — see `ContentCatalog`, `WorldState`, `UtilizationWindow`,
  `EnergyState`. New public types are expected to carry the same kind of comment: what the thing is,
  what alternative was rejected, and what goes wrong if the rule is broken. Match the register of
  the surrounding file; do not add thin comments that restate the signature.
- Where something is deliberately absent (shipped programs, the robot domain, mission systems), say
  so in the doc comment rather than leaving a gap.

## The replay harness

`tools/Dimenship.Replay` is the scheduling plan's M2: the measuring instrument every later
scheduling ticket reports against. It references `Dimenship.Core` only.

- A script (`scripts/*.json`) names a scenario, an `endTick` and a list of demands `(id, tick,
  item, quantity, destination?, assemble?)`. It is parsed and linked like content: unknown fields
  and fractional numbers are refused, and errors are collected rather than stopping at the first.
- A demand goes through `PlanDraftEditor.Create` → `Approve` → `Execute(CommitPlan)`, which is
  the composer's APPROVE path, because `SimulationDriver.Draft` and `Approve` are thin wrappers
  over the first two. A construction demand (`assemble`) with no destination delivers into the
  slot's own buffer, as build mode does. Without that the unit lands in the hold, the plan still
  reads ready, and the facility never builds.
- The engine is stepped **one tick at a time** and events are drained against
  `TotalEventsEmitted` every tick, because the journal and task registry are bounded. A tick that
  emitted more than the journal holds throws instead of reporting from a partial record.
- The report is integers only, written in the invariant culture, ending every line in `\n`, with no
  path or clock in it. It ends with a SHA-256 of the final save. Two runs of one script are
  byte-identical, and `OneScript_RunTwice_GivesByteIdenticalReports` pins it.
- A script may carry `commands` (C0): priority, hold, release, cancel, amend, relinquish,
  reassign and move, each at a tick and naming a demand, never a plan id. `reassign` moves held
  stock between plans. `move` (K6d) moves work to a facility, and takes a `schematic` and a
  `facility`, linked as `assign` is. They follow the demands of the
  same tick and go through `SimulationEngine.Execute`. Accepted ones are interventions; a refused
  one is listed with the kernel's reason and counts for nothing. A field given to a kind that has
  no use for it is a parse error.
- **A controller (E2) is `IController`, called once per tick** after that tick's scripted demands
  and commands. It reads the snapshot and acts only through `ControllerContext.Execute` and
  `Order`, which is the draft, approve and commit path. Both are counted as interventions.
  It is C#, not a program, and must be deterministic: no clock, no random source, no hash-order
  iteration. `Order` takes the same `assign` list a scripted demand does (E4). Each move counts
  as an intervention, and an assignment the draft cannot honour makes approval refuse the order. The replay's third argument picks one of `Policies.Names`: `queue-order` (the
  default, which decides nothing, so every pre-E2 hash still holds), `replenishment` or
  `improved`. Results are in `docs/reviews/2026-10-10-e2-reference-controllers.md`.
- The experiment's fixtures are the `e1-*.json` scripts (E1): A, B with its `-alone` control, and
  C. **C is held out**: no controller is tuned on it, or it stops measuring whether a policy
  carries. The `situation-*.json` scripts are the M3–K5b record, and predate the chain.
- **A demand may carry `assign`** (E3), a list of `{ schematic, facility }` pairs. Before
  approval, each pair moves the draft's steps to that facility by `SetExecutor`, the composer
  picker's edit. Each move counts as an intervention. A facility that cannot run the schematic is
  a parse error, because the picker never offers one. `e1-a-manual.json` and `e1-b-manual.json`
  are the design's manual-scheduling policy on A and B. The go/no-go is
  `docs/reviews/2026-10-10-e3-experiment-report.md`.

## Tests

NUnit 4 (`Microsoft.NET.Test.Sdk` 18.8.1, `NUnit3TestAdapter` 6.2.0), mirroring the source folders.

- Test names read as sentences with underscores between clauses:
  `RunLasts_CeilingOfEffortOverWorkRate`, `EveryStorage_IsEitherPlaced_OrOneFacilitysBuffer`,
  `PartialExecution_ProducesWhatItCan_Postpones_ThenResumes`.
- `WorldBuilder` builds a catalog and scenario for kernel tests without the JSON loader — loader
  rules are tested against the loader.
- `Shipped` loads the real content tree once for tests that want the actual vessel, and
  `DefaultVessel` beside it names that vessel's ids as constants. Both are test support: the kernel
  names no content tree (R7), and the two shell sites that name a shipped id (`PowerCard`'s sink,
  the programs mock's library) carry their own strings.
- `ContentTree` / `MemoryContentFileSystem` build a minimal valid tree; a loader test copies it and
  **breaks exactly one thing**, so the failure is about the rule under test.

## Documentation workflow

Design work lands in `docs/` before the code does:

- `docs/Game Design v0.9.md` — the foundation GDD, and the tiebreaker on vocabulary.
- `docs/specs/` — transcriptions of the project owner's handwritten pages (schematics, planning and
  task execution). These are the cited copies; duplicates at the `docs/` root are superseded.
- `docs/Dimenship Programming v0.1.md` — programs as first-class objects.
- `docs/Dimenship Mission Visualization Proposal.md` — the Mission Monitor: a docked, watch-only
  left-to-right rendering of a mission the simulation is already resolving. Its dock is being built
  as the console's Missions panel (`2026-12-13-mission-monitor-dock-design.md`); the wide scenes
  and the real-time motion are not yet.
- `docs/superpowers/specs/` — dated design specs (`YYYY-MM-DD-topic-design.md`), each with a Goal,
  Source material, and the decisions with their reasoning.
- `docs/superpowers/plans/` — dated implementation plans (`YYYY-MM-DD-topic.md`) with a `Status:`
  line (Draft / Built) and a `## Why`.
- `docs/reviews/` — reviews of a design, and the adjudication of that review.

For anything larger than a small fix, read the relevant spec first; the code cites these documents
by filename in its comments, and the specs record decisions the code alone does not explain.

### Designed but not built

`docs/superpowers/specs/2026-08-20-recycling-refit-and-construction-design.md` specifies equipment
refit, salvage and facility construction, and **none of it exists in code** — there are no slots, no
reverse runs and no construction units today. Read it before implementing any of them, because its
central decisions are ones an implementer would otherwise make differently and wrongly:

- **Two words in that spec already mean something else in this repo. Do not merge the meanings.**
  `module` is a shipped **bulk commodity** (`"id": "module"`, *Robot Module*, `holdCapacity`
  120000), produced by `assemble_modules` and consumed by `assemble_frames` — an ordinary stored,
  fungible factory-chain ingredient. `slot` is an authored **facility node position**
  (`FacilityState.BuiltAtStart` false), which is how the fixed layout reveals facilities as they are
  built. The spec's *module* is a fitted piece of equipment and its *slot* is the socket holding
  one; neither is the shipped concept. Whether the new concepts get different words is an open
  vocabulary question for the GDD — see the spec's open items — but a change that quietly makes the
  shipped `module` item unstorable would break the factory chain.
- **An equipment socket is a storage.** A fitted module is an item occupying one, so equipping and
  removing are `TransportTask`s. There is no `RefitOrder`, no `UpgradeTask` and no refit state
  machine — a refit is a plan of ordinary tasks, and every intermediate state is "a part is in a
  storage".
- **Salvage reverses the build schematic; never author a recycle schematic.** A recycle names the
  build schematic and a direction, and returns its inputs scaled by a permille recovery fraction.
  Authoring a separate recycle recipe duplicates the inputs into a record that can drift from them,
  and the symptom of that drift is an economy exploit: rebalance a recipe, forget its twin, and the
  vessel becomes a material source.
- **Fitted equipment is never in Resource Storage** — only in a socket, a facility buffer, or a
  transport in flight. *A transport in flight is now a literal place*: cargo sits on a belt slot,
  and a line whose destination is not ready freezes holding it. Storage is `ItemId → long` and
  holds quantities of interchangeable goods; a stockpiled part with wear would need per-instance
  identity. A transport whose destination is not ready holds its part and retries. There is no
  fallback line and no timeout. **This restricts only the equipment tier**; materials and components, including the shipped `module` commodity, are
  stored normally.
- **A *workpiece* is not a fitting, and not a `component`.**
  `docs/superpowers/specs/2026-09-24-storage-topology-and-direct-routes-design.md` (GDD v0.9.2,
  §5.8) adds workpieces. They are interchangeable intermediates that are never in Resource
  Storage, accepted only by a buffer whose facility type has a schematic consuming or producing
  them. That rule is derived from the catalog and never authored per storage. It also adds
  treatment lines between Factory Alpha and both reactors. The tier is built (K3,
  `Content/WorkpieceAcceptance`, `ItemDefinition.Workpiece` required in `items.json`), and so is
  the chain (K4): `plate_blank` and `hardened_blank` are the only workpieces, `bulkhead` is
  stored, and four built treatment lines join `factory_a_buffer` to both reactor buffers. The
  planner routes a workpiece leg straight from the buffer that makes it to the buffer that uses it
  (K5b-w), so a bulkhead is an ordinary order from Operations. Every other shipped
  item, `component` and `module` included, stays storable (the two bots are the next bullet's). A misplaced workpiece is refused at
  `Enqueue` and in the draft (`DraftIssueKind.WorkpieceNotAccepted`, structural), **never at the
  belt head**, because a destination that will never accept its cargo freezes that belt for good.
  `Room` answers 0 there, and a save holding one there is drift.
- **A *bot* is a third tier, accepted by the hangar and by the factories that work it, and by nothing
  else** (launch holoscreen spec Decision 2; built in step A). `bot` is required on every item beside
  `workpiece`, for the same reason: a default of false would let an author who forgot it leave a new bot
  in the main hold, where no launch could find it. `Content/ItemAcceptance` is the one question the
  engine, the draft and the save's drift check all ask, over `WorkpieceAcceptance` and `BotAcceptance`:
  a bot is accepted by a **hangar** (a storage some facility names as its `Hangar`) and by the buffer of
  a facility whose *type* has a schematic making or consuming it, and the main hold refuses it; a hangar
  accepts bots **and nothing else**, because it is a crew room and not overflow storage, and ore a hand-
  queued transfer sent there would fill it and leave a returning bot no room. It reads the whole catalog
  and never the unlocked schematics, so acceptance never changes mid-campaign, and a vessel with no bot
  and no hangar accepts everything everywhere, which keeps one from before bots byte-identical. A bot
  goal is planned factory to hangar through `deliverTo` (`PlanDraftEditor`, gated on `IWorldView.IsBot`,
  so a workpiece draft stays byte-identical); a factory with no line to the hangar is **skipped, not
  ranked last**, as a workpiece's is; and a draft that sends anything else into a hangar says
  `DraftIssueKind.BotNotAccepted` (`IWorldView.IsHangar` chooses the hangar's sentence, because
  "workpiece not accepted there" on a hangar would mislead). A misplaced bot is refused at `Enqueue` and
  in the draft, never at the belt head, and a save holding one is drift. **A bot the hangar has no room
  left for is refused at the order too** (Ruling F-1): a bot goal bound for a hangar is marked
  `DraftIssueKind.HangarFull`, structural, when `IWorldView.HangarHasRoom` says its stock, the bots of
  every expedition away and what every unfinished transfer into it has still to deliver leave less than
  the goal. A hangar has no way out but a launch, which holds its own return's room, so a seventh bot
  ordered on the shipped vessel used to be made and then freeze `factory_a_hangar` at its head for good
  (cargo aboard always arrives, so a cancel could not clear it), holding every later bot of either kind
  behind it. An amend reads its own old delivery as cut (`EngineWorldView.AfterCut` takes a transfer's cut
  as well as a run's), so it is not told its own bot has taken its room. A return deposits past `Enqueue`,
  so the expedition's split return (the Gotchas) leans on `StorageMath.Fits` alone.
- **An *objective* is a committed plan, and a *claim* is not a *reservation*.**
  `docs/superpowers/specs/2026-09-24-demand-objectives-and-material-claims-design.md` gives
  `CommittedPlan` a priority and a held flag, and adds no `Objective` type, because the GDD uses
  that word for story objectives. A claim is material held for one plan's withdrawals.
  `RoomForDelivery`'s reservation is buffer *room*, and keeps that name. It is built through K6c
  (see the Gotchas). Two rules are easy to get wrong. Priority never moves stock that is already held; only a command
  does. A held plan still counts as coverage, or every pause reads as a shortage and a
  replenishment loop orders a duplicate.
- **Multi-amount deposit is for the reverse direction only.** A reverse run deposits several
  `ItemAmount`s and must hold all of them until all fit; depositing what fits and dropping the rest
  destroys material. `SchematicDefinition` is unchanged and a forward run still has one output.

## Git conventions

- Work on `claude/<topic>` branches off `master`; merge via pull request.
- Commit subjects use a conventional prefix (`feat:`, `test:`, `docs:`, `refactor:`) followed by a
  **lowercase declarative sentence describing the behaviour**, not the files touched — e.g.
  `feat: a world can be put down and picked up`,
  `test: the in-memory content tree stops caring about line endings`.
- Commit bodies are prose paragraphs explaining what changed and why, including what was rejected.
  They are long by design in this repository; match that.
- The Godot project normalises line endings to LF (`dimenship/.gitattributes`).
- `.godot/`, `bin/`, `obj/`, `.superpowers/` and IDE folders are ignored.
- Godot `.uid` and `.import` sidecar files are committed alongside their assets — keep them in sync
  when adding or removing an asset or script.

## Gotchas

- A route's `lengthTicks` lives on the **scenario route**, not on the transport archetype: it is
  physical distance, and the four hold-star legs share two archetypes without sharing a distance.
  The shipped vessel's lengths were the Manhattan distance in grid cells between the two cards a
  route joins on the six-row layout, and **the four-row layout kept every length**: the schematic is
  a diagram, not a map to scale, and re-deriving the lengths would have moved the economy, the demo's
  checkpoints and every replay hash for a change of drawing. It is optional and defaults to `1`;
  below `1` is rejected.
- Adding an item, facility, schematic or scenario means editing JSON in `dimenship/content/`, not
  C#. The vessel is content; there is no longer a hand-written `WorldDefinition` to construct one
  from.
- Adding a `RngDomain` is append-only. Inserting one in the middle re-points every existing save.
- Facilities with `commandable: false` (the Emergency Hydrogen Extractor) must stay unschedulable —
  no scenario may queue a task on one, and no program may target one. This is a GDD rule, stated
  three times.
- `ProductionPlanner.MaxDepth` (32) turns a cyclic schematic chain into a diagnosable shortage
  rather than a stack overflow.
- **A facility is chosen by estimated finish** (K5b, narrow): unoccupied first, then the least of
  queued ticks ahead plus the longer of the stage's work and its slowest hold line plus belt
  lengths, then declaration order. Only routes count, never stock outside the hold. Least run count
  sent situation B's pressing to Factory Gamma and its 4-a-tick line home.
- **The estimate charges one switch-over** (K5c) when the facility is not set up for the stage.
  Set up means its configured schematic, the one a switch-over is loading, any unfinished queued
  task's, or one this draft already placed there (`PlannerFacility.Setups`). A facility never set
  up pays nothing, as in selection. Only the switch in is charged. The switch back belongs to work
  nobody has ordered yet. Without it, situation A sent everything to Reactor Alpha, which switched
  eight times while Reactor Beta stood idle.
- **A workpiece leg never touches the hold** (K5b-w). The planner calls an item a workpiece when
  `IWorldView.Accepts(Hold, item)` is false. Such an input is required with `deliverTo` set to the
  consumer's buffer. Its producer's output then moves straight there, and the consumer emits no
  hold leg for it. A facility that cannot take part is **skipped, not ranked last**: one with no
  line to that buffer, or a consumer with no line in from any buffer that makes its workpiece.
  Ranking last would still pick it when it is the only free one, and plan a blank into a buffer it
  can never leave. Every ordinary leg is untouched, so a draft outside the chain is byte-identical.
  A workpiece surplus is not added to the hold budget, because it is not in the hold.
- When several lines run one leg, the planner picks by **least load, then highest throughput, then
  declaration order**. Throughput sits ahead of declaration order because two lines already feed
  Factory Beta's buffer at 7 and 50 a tick, and declaration order alone sent a whole construction
  unit down the slow one. `EveryShippedUnbuiltSlot_CommissionsFromAQuietVessel_AsFastAsTheFirstLaunchPad`
  pins it on shipped content.
- `EnergyState.CapHits` and `StarvedTicks` are independent; reading either alone will mislead.
- **Priority ranks first in selection, and only among tasks that can start** (K2, D1 Decisions
  2–4). Within the top tier, the old order holds: current task, then `Configured`, then queue
  order.
  - A run in progress is never displaced. A switch-over yields only to a strictly higher priority,
    by retarget, cancel or restart.
  - `PostponeReason.Outranked` is recorded **only for a strictly higher priority**, never at equal
    priority. That is what keeps a world where nobody set a priority byte-identical to one from
    before K2. Do not "complete" it to equal priority without deciding the setup-preference
    explanation K8 left out.
  - **A plan task's priority is its plan's, read live** (K6a; D3 Decision 1). It goes through
    `SimulationEngine.PriorityOf` and nowhere else. `SetPriority(TaskId)` refuses a plan task and
    names the plan. Only a task queued by hand carries its own `TaskInstance.Priority`, and only
    that one is saved on the task.
  - **`CommittedPlan.Held`** stops a plan's unstarted work. Its tasks between runs, and its
    transfers not yet loaded, are not ready and postpone with `SafetyLock`. Runs in progress,
    switch-overs toward it and cargo aboard all finish.
  - **Hold, release, cancel and amend** are engine commands (K6c; D3 Decisions 6–7). `Hold`,
    `Release` and `Cancel` take a `PlanId`, or a `TaskId` for a task queued by hand; a plan's
    task is refused and the refusal names the plan, and so is a task on a passive source.
    A hand-queued task's `TaskInstance.Held` is saved on the task, like its priority.
  - **Cancel is truncation.** `CutBack` rewrites each task's script to the work already
    started (completed runs plus the one in progress; what a transfer has loaded), and the task
    finishes by the ordinary completion path. No task state was added. The plan becomes
    `Abandoned` *before* its tasks finish, or the last one would mark it complete. Every cut,
    cancel's, amend's and move's, goes through `ApplyCut`, which holds the one extra rule: a line
    lets go of a transfer the cut leaves entirely aboard.
  - **A task a facility is switching over toward is never finished by a cut.** The switch-over
    completes (D1 Decision 4), and `AdvanceSwitchOver` or `TryAbandonSwitchOver` finishes the
    target then. Finishing it at once would leave the countdown with no target to load.
  - **Amend replans the new goal like a fresh order**, against the hold's free stock plus what the
    plan itself holds there (`AmendView`). It plans against the cut without applying it
    (`CutPlan`, `EngineWorldView.AfterCut`) and checks every new task first, so a refusal changes
    nothing and there is no undo. It appends tasks to the same plan, which keeps its id,
    priority and held flag, then trims holdings to the new need. Work already finished or in
    flight is not netted, by the hold-only rule.
  - **Move (K6d, `MoveWork`) sends a plan's unstarted runs of one schematic to another
    facility.** Only runs whose material has not left its source move: the least of unstarted runs
    and each leg's unloaded remainder per run. A run in progress stays, and so does input already
    loaded. Old tasks are cut, and new runs and legs are appended, on lines picked by the planner's
    route rule. A route with no built line refuses the move, which is what keeps the revisit
    chain's forming and finishing on Factory Alpha. Claims are not settled afterwards. This is
    deliberate: need and inbound move together at every buffer. See
    `docs/superpowers/specs/2026-10-10-moving-committed-work-design.md`.
  - **Power on a starved tick goes by (priority, task id), not facility order.** Runs already in
    progress are granted before any facility steps (`GrantPowerToRunsInProgress`). A run starting
    this tick draws on what is left, in visit order, for that one tick. Do not restructure this
    into D3's literal select-all / grant / advance-all passes: that reorders the journal and moves
    deposits relative to selection, so a tick with enough power stops being identical.
  - A trickle-fed urgent task makes its facility ping-pong between it and the work it outranks,
    paying a full changeover each way (`docs/reviews/2026-10-09-k2-priority.md`). That is
    measured, specified behaviour, and the project owner chose to keep it (no setup hysteresis).
    Do not "fix" it in selection; the cure is allocation (K6b, K6c).
- **Anything outside the kernel changes the world through `SimulationEngine.Execute(Command)`**
  (C0; `docs/superpowers/specs/2026-10-09-kernel-command-surface-design.md`). The shell goes
  through `SimulationDriver.Execute` / `ShellActions.Execute`, and the harness and future
  controllers call it directly. The engine's command methods stay public for the kernel suite.
  - An `ArgumentException` becomes `CommandRefused`; any other exception is a fault. That is honest
    only because **every command validates before it mutates**. `Commit` checks every task
    (`RequireQueueable`) before queueing any (`Queue`). A new command must keep that split, or a
    refusal will report "nothing happened" over a half-applied change.
  - **An accepted command leaves a fresh snapshot** (R7). Every command method rebuilds its own,
    because the kernel suite calls them directly, and `Execute` rebuilds after a dispatch whose
    method did not, as the net for a new command that forgets (`Enqueue` once did). A refusal
    keeps the snapshot it had, reference and all.
  - Commands are inputs, like `Advance`: never logged in state, never saved.
- **Committed plans own stock** (K6b, `ClaimLedger`; D3 Decision 5). The ledger stores only
  `held(plan, storage, item)`. Need and inbound are derived from the plan's tasks by `ClaimMath`,
  which the engine and the save validation share.
  - A plan's task withdraws its own holding, then free stock. A plan-less task, and
    commissioning, take free stock only (`SimulationEngine.Free`). Present-but-held stock
    postpones with `MaterialClaimed`.
  - A plan's own delivery is held for it. Free stock is offered to outstanding claims by priority,
    then plan id, skipping held plans.
  - `Available` still means physically present: fill, room and the snapshot read it.
  - Anything that can leave free stock beside an outstanding claim must call `AllocateFree`:
    arrival, commit, relinquish, release, cancel, amend and a completed plan.
    `ClaimInvariantViolations` is how a test checks it.
- **A postponement names its other party** (K8), on `TaskAttempt.ByTask` / `ByPlan`. `Outranked`
  names the chosen task, `MaterialClaimed` the plan holding the stock, and `DestinationFull` the
  other plan holding most in the storage with no room. The names are resolved in `PostponeTask`
  and nowhere else. The snapshot's `WaitingOnTask` / `WaitingOnPlan` read the last attempt, and
  `Presentation/WaitCause` words it once for the shell and the replay.
  - The cause is part of the de-duplication. Waiting behind a different plan is a new attempt
    row and a new event.
  - `AlertCode.PlanWaiting` is the kernel's first alert (`ReviewWaitingPlans`, end of the tick).
    It is raised after `WaitingPlanAlertTicks` without progress
    (`CommittedPlan.LastProgressAtTick`) while waiting behind another plan, skips held plans, and
    clears with its condition. It corrects nothing: aging was rejected.
- **The planner's supply is the main hold and nothing else** (`IWorldView.InHold`), and only the
  hold's *free* stock: what no plan holds. Workpieces are the one exception to the routing, never to
  the supply: they move buffer to buffer, and the planner still counts none already made. Facility
  buffers, Launch Pad holds, belt cargo and the output of queued work are not supply, even when
  bound for the hold. Two plans ordered back to back each order their own production, and two
  plans that read the same hold stock may both count on it. Sequencing orders and avoiding
  over-production is the player's optimization, by the project owner's decision. A raw material
  nothing aboard makes is still planned around in full and reported as
  `DraftIssueKind.MaterialShortage`, which never blocks approval. `InHold` replaced the
  vessel-wide `Uncommitted`, under which a second order read the first order's output as its own
  and stalled for good. Do not reintroduce netting into the planner; see
  `docs/reviews/2026-10-09-scheduling-baseline.md`.
- A facility's `UtilizationWindow` is filled once per tick, after its step, through
  `UtilizationWindow.CategoryOf(Status, BlockReason)` and nowhere else. Its categories sum to
  `Measured` exactly, and `Measured` is the divisor, not `WindowTicks`. `Held` was appended last,
  and a save without it loads as zeros. A new `PostponeReason` must be placed in `CategoryOf`, or
  the tick that first reports it throws.
- The `TaskRegistry` retires finished tasks into a bounded window (512), as does the journal. Do not
  make either unbounded.
- **An expedition is a launch, four timed phases and an unloading** (publisher demo, Plans 1 and 2;
  `docs/superpowers/specs/2026-12-11-publisher-demo-design.md` D6–D7 and D13; launch holoscreen spec
  Decisions 2, 7 and 12; step B). `LaunchExpedition(Dock, Site, Bots = 1)` is a C0 command: it takes a
  site's `requires`, one whole bot, **times the crew**, from the pad's **hangar** and records a `Mission`,
  which the save already carried. **The crew is the manifest**: it is the bot items' quantity in
  `Mission.Manifest` over a unit, and one when it holds none, read by `Resolver.WorkOf`, so no count is
  stored, nothing was added to `WorldState` or the save DTOs, and saves stay version 5. The manifest is the
  site's `requires` grouped by item and summed (Ruling TB2-1), which for the shipped one-entry sites is
  what it always was. A count outside `1..min(botLimit, craftBays)` is refused, **before the stock is
  checked** so a crew no pad could carry is told the limit and not sent to find bots it could never launch,
  `'{pad}' can send 1 to {n} bots to {site}.` and, at a limit of one, `can send only 1 bot to {site}.`
  (Ruling TB2-2: "1 to 1 bots" reads as a typo); the stock check is then for the whole crew. A cancel
  puts the whole manifest back. **The launch is
  instant**: the bots are in the hangar both pads reach, so nothing is loaded onto the pad and no line is
  waited on, and the craft is crewed the moment the command is accepted. What flies is a craft launched
  from the pad; the Dimenship never moves, so the pad stands empty while it is away and the other pad
  can launch. **A dock names its hangar** (`FacilityInstance.Hangar`, from the scenario's `hangar` beside
  `localStorage`, saved: placement never reaches a save and the engine is built from `(catalog, state)`
  alone), a launch from a dock with none is refused (only test content can reach it), and the launch
  is refused if the yield would not fit the pad's hold or the hangar holds no free bot.
  - **The lifecycle is `Preparing`, `Outbound`, `Working`, `Inbound`, `Unloading`, `Delivered`**,
    with `Unloading` and then `Cancelled` appended after `Lost` (enums are appended, never
    inserted). A launch prepares for `SimulationEngine.LaunchPreparationTicks` (10, a constant of
    the pad and not per site); a site then authors `transitTicks` (one leg, and the trip home takes
    as long) and its work. `AdvanceExpeditions` (renamed from `ReturnExpeditions`, in the same
    place in the tick, so a landing is still picked up by a line leaving the pad that tick) steps
    each mission one timed phase per tick. A landing moves `Inbound` to `Unloading` and deposits in
    the same tick.
  - **`Mission.ArrivesAtTick` is the tick the current timed phase ends**, and the snapshot reads it
    as `MissionState.PhaseEndsAtTick` (null outside the four timed phases). The saved name predates
    the lifecycle and was kept: no released build wrote a mission, so reinterpreting it needs no
    upgrader. No event is emitted per phase change, because the snapshot already carries the phase
    on every tick.
  - **`CancelExpedition` works only while `Preparing`**, the one phase in which nothing has left the
    pad. It puts the bot back in the pad's **hangar** and makes the mission `Cancelled`, and emits
    `ExpeditionCancelled`. It always fits, because the reservation covers every under-way mission
    (`MissionPhases.IsUnderWay` / `Mission.IsUnderWay`, Preparing through Unloading) from the launch
    on. A cancel is an arrival, so it calls `AllocateFree` per item, at the hangar.
  - **A site the story has not reached is closed, and the kernel says so first** (step C). The check
    in `RequireLaunchable` is `StoryLock.ClosedBy(site, State.StoryLocks, State.StoryFlags)`, run straight
    after the site is resolved and before the under-way, hangar and hold checks, so a closed site on a busy
    pad still reads as closed: `{site label} is closed until the story reaches it.` It refuses before it
    changes anything, as every command does. `WorldState.StoryLocks` is **copied from the scenario when the
    world is seeded**, as a dock's hangar is, and saved, because the engine is built from `(catalog, state)`
    alone and a scenario's flag read at launch would be a second source that a save could disagree with
    (that is the drift above). `WorldState.StoryFlags` is a `SortedSet<string>` with the ordinal comparer,
    the world's one record of which beats happened; `ProgressLedger.Flags` is a separate set for one-shot
    tutorial marks only, and nothing story-shaped belongs there. The one way a flag gets in is the C0
    command `RecordStoryFlag(flag)`, checked before it writes: a flag outside the id pattern (null
    included) or one no site's `unlock` names is refused `No site waits for '{flag}'.`, and one already held
    `'{flag}' is already recorded.`, and a refusal changes nothing and emits nothing. The check reads
    the catalog and not `StoryLocks`, so the game can only save what the next load will accept.
    Accepted, it emits `EventCode.StoryFlagRecorded` (appended last; category Planning, the flag as its
    subject, because an event's data is numbers only; the event log tags it `STORY`) and the snapshot
    carries `StoryLocks` and `StoryFlags` (sorted) as its last two fields, so the shell reads them off the
    snapshot like everything else. The kernel never decides when a story beat happens.
  - A launch takes **free stock only**, of the hangar, as commissioning takes the buffer's. A bot held
    for the plan that made it is refused, naming the shortage and the hangar, never launched out from
    under the claim.
  - **A return splits, and each part lands whole or not at all at its own destination**
    (`StorageMath.Fits`): the bot to the pad's hangar (`ReturnedBots`, the mission's manifest) and the
    yield to the pad's hold (`ReturnedYield`). The split is forced, because a pad's hold accepts no bot, so
    a bot landed there could never fit and the craft would sit in `Unloading` for ever. **Both or
    neither**: one that does not fit reads `Unloading`, deposits nothing, keeps its room held and
    retries each tick, and calls `AllocateFree` per item at its own storage, because a return is an
    arrival. The wait is made unreachable on purpose, and **each part's room is reserved at its own
    destination from the launch on** (`RoomForDelivery`, `StorageMath.ReturningVolume`): a launch is
    refused unless the yield fits the pad's hold as it stands, and the bot leaves the hangar at the
    launch and so frees the room it comes back to, which the reservation then holds back. A feed into
    the pad therefore freezes visibly at its belt head rather than taking the yield's room, and a bot
    ordered while its brother is away is refused at the order when the brother's room is the last
    (`DraftIssueKind.HangarFull`), and would otherwise wait at the factory's belt head rather than
    take it.
  - **A mining site's work is a whole number of sorties, derived and never saved**
    (`docs/superpowers/specs/2026-12-12-space-mining-bot-design.md`). `SiteWork.Of(site, craftHold, bots = 1)`
    is the one answer: the amount is the least of the site's one yield and the pad's `craftHold`,
    the sorties are that amount over the sortie's `load`, rounded up, and **a crew flies them in rounds**:
    `Rounds` is the sorties over the bots rounded up, the work is rounds times the sortie's `ticks`, and the
    last round carries what is left (`SortiesIn`), so a spare bot sits it out. The amount is the same for
    any crew: a second bot saves time and mines nothing more. `RoundAt` and `RoundStart` are what
    `SortieAt` and `SlotStart` were (the round under way, and the least permille at which it is), and with
    one bot a round is a sortie, so they answer what those did. A timed site answers its `workTicks`
    and no sorties, for any crew, because one bot hidden in a corridor gains nothing from a second pair of
    hands. The engine, the return
    yield (`StorageMath.ReturnedYield`, beside `ReturnedBots` for the crew), the launch's room check, `MissionState.Work` on the snapshot
    and `TripClock` all read it, and a mission's pad is found for it in one place,
    `Resolver.WorkOf`, so nothing new is stored. The Rift is
    four sorties of 20 units in 40 ticks each, which keeps its 160 ticks of work and its 210-tick
    trip, so the checkpoints did not move; two bots fly it in two rounds, 80 ticks of work and a 130-tick
    trip. A world that launches one bot is byte-identical to step A (`tools/replay-diff.sh` 48 identical,
    and the demo's checkpoints are unchanged because the demo launches one bot). `Presentation/MissionSorties`
    reads the sortie under way off the working permille, which is the number the animation reads, so the
    pad card (`WORKING · SORTIE 2/4`) and the Missions feed never disagree; with a crew `Current` is the
    highest sortie under way (`min(Sorties, (round + 1) × Bots)`), `Mined` counts a round's loads once its
    slot has ended, and `SortieReading.Bots` carries the crew for the header's `· 2 BOTS`.
  - `StratumDefinition.EnergyCost` and `HazardPermille` are **unread on purpose**: a hazard would be
    a per-attempt roll, which a mission as a pure function of site and what was sent forbids, and
    the energy model has no stored energy to spend. `Mission.RngStream` stays `0`.
  - **Bots are items until robots are designed.** `extraction_bot` and `evidence_bot` are ordinary
    stored goods of the bot tier (above), living in the hangar, which ASSEMBLE delivers to;
    `Mission.Group` stays empty, and no `Robot` is created. What happens at the site
    (the demo's animations, the recording) is authored outside the kernel.
  - A mission naming a site, item, pad or storage that is gone is save drift, reported by path.
  - **Every mission is kept**; views show the ones under way plus the last finished per pad. The
    filter is the shell's, so the ledger is never trimmed.
- **A demo trip is timed for ×5, and the two sites are authored to it** (Plan 5). A trip is
  `LaunchPreparationTicks + 2 × transitTicks + workTicks` (`TripClock.TripLength`): 210 ticks to
  the Shallow Rift and 250 to the day behind, 42 s and 50 s at `MissionPace.DemoSpeed`.
  `EveryShippedTrip_PlaysInThirtyFiveToFiftyFiveSeconds_AtTheDemoSpeed` holds every site to 35 to
  55 s, so a retune of `strata.json` or of the speed changes both, and the checkpoints are then
  re-recorded. `DemoSpeed` must stay one of `SimulationDriver.Speeds`, which ShellModel cannot see.
  A timeline is laid out in permille of the work span, never in seconds, so a retune stretches the
  animation with the trip and the craft still lands as it ends.
