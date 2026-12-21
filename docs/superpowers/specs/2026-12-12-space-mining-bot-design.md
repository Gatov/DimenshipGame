# The space mining bot: sorties, the Funnel frame and the asteroid trip

Status: Built (plan `docs/superpowers/plans/2026-12-12-space-mining-bot.md`). What building decided
is under *Decided in building*, at the end; where it differs from the design above, it wins.

> **Superseded in part, 2026-12-21.** The sorties, their even rounds and the `sortie` block of a site are gone:
> `docs/superpowers/specs/2026-12-20-mining-bot-programs-design.md` replaced them with a fixed field of scattered
> rocks that the bots fly by their programs, a trip ending when the craft's hold is full. What this document says
> of the Funnel frame, collection and the drawn trip stands; what it says of sorties is history.

## Goal

The extraction bot is a **space** mining bot. It leaves the craft on ion thrusters, cuts a small
asteroid apart with a mining laser, gathers the spall electrostatically, flies back to the craft to
unload, and goes again, until the mission's amount is mined or the craft's hold is full. Today every
piece of it reads as a ground rover: the Hauler Frame is a body on three wheels, the mission glyph
walks on four legs, the Mining Head is a drill, and the Shallow Rift is a chasm in plan view with a
landing pad and a seam the bot walks to. This change makes the bot, its fittings, the trip's
animation and the trip's numbers all say *space mining*.

The repeated sorties are **real**, not drawn: the kernel decides how many there are and how long the
work takes, and the animation plays what the kernel decided.

## Source material

- The owner's direction in conversation (2026-12-12): space mining bot, ion thrusters, mining laser,
  collection method open for proposal; physics-based flight to one rock, mine, return to unload,
  repeat until the ordered amount is mined or the craft's cargo is full; the amount is set by the
  mission for 3 to 5 trips; the math stays simple; more advanced simulation may come later.
- The owner chose frame option **A · Funnel** from three full-fidelity drafts. The chosen draft is
  committed beside this spec as `2026-12-12-space-mining-bot-funnel-draft.svg`.
- `2026-12-11-publisher-demo-design.md` (D6, D7, D13): expeditions, the site's authored lengths, the
  far side of a launch authored outside the kernel, and the ×5 demo pace.
- `2026-09-14-glass-console-loadout-editor-design.md`: frame line art, sidecar placement, the
  traceable subset.
- `2026-08-21-bot-composition-design.md`: *fitting*, *socket*, *loadout template*.

## Goals

- A mining site's work is a whole number of **sorties**, decided at the transition into Working from
  content alone, and the snapshot can say "sortie 2 of 4, 40 of 80 mined" at any tick.
- What comes home is the mission's amount, capped by the craft's hold.
- The Hauler Frame is redrawn as the Funnel: a chamfered hull, a gridded ion engine aft, two
  outrigger ion pods, a radiator, a sensor dish, and the electrostatic collector cone with the mining
  laser on its axis.
- The Shallow Rift's scene is an asteroid cluster with the craft holding station beside it.
- The bot flies like a spacecraft: burn toward the rock, flip, burn to stop; laser; spall streams
  into the funnel; fly back; unload; next rock.
- The demo plays exactly as long as it does today, and its recorded checkpoints stay valid.

## Non-goals

- **Simulated sorties.** The kernel does not step a sortie, keep a running cargo total, or credit
  cargo before the landing. That is approach B below, for when something can change a trip in flight
  (hazards, recalls). Nothing can today.
- **A player-chosen amount.** The site sets it. A launch takes no amount argument.
- **The evidence bot and the archive.** The Surveyor Frame, the archive scene, the patrol and the
  evidence bot's walking glyph are unchanged. So is `intro_4.svg`, which lowers the evidence bot.
- **The craft glyph.** It stays as drawn. It now holds station rather than landing; the owner may
  ask for a redraw separately. (The owner did, during building: see *Decided in building*.)
- **A robot.** The bot stays an item (`extraction_bot`); no robot, socket storage or refit exists.
- **Renaming the site's id.** `shallow_rift` is in the checkpoints and the demo's beats; only its
  label may change (see Open items).

## Anti-goals

- The animation must never show a sortie count, a mined amount or a trip length the kernel would
  not. An authored layout that drifted from the kernel's numbers is the failure this design exists
  to avoid.
- The bot must not read as a ground machine anywhere in the extraction bot's path: the loadout
  stage, the briefing art, the mission panel.
- No float in `Dimenship.Core`, and no wall clock or random source in any pose.

## Constraints

- Every value in `Dimenship.Core` is an integer; quantities are milli-units; ratios are permille.
- **State stores nothing the catalog can answer.** Sortie count, sortie length and the capped
  amount are all functions of the site and the pad's archetype, so none of them is saved.
- A mission reads its site only at a phase transition (`AdvanceExpeditions`); the stored
  `ArrivesAtTick` stays the one truth about the phase in flight.
- The launch's room check, the return's room reservation (`StorageMath.ReturningVolume`) and the
  landing (`StorageMath.ReturnCargo`) must agree about the cargo, so they keep reading one
  definition.
- All art stays inside the traceable subset; `EveryShippedLineArt_TracesWithNoWarnings` and
  `EveryBeatsArt_IsShippedLineArtThatTraces` hold it. A scene's sidecar `canvas` equals its SVG's
  `viewBox`.
- `EveryShippedTrip_PlaysInThirtyFiveToFiftyFiveSeconds_AtTheDemoSpeed` holds every trip to 35 to
  55 s at ×5, and `TheShippedCheckpoints_AreWhatRecordingGivesToday` holds the checkpoints.

## Approaches

**A. Derive the sorties at the transition into Working (chosen).** The site authors the amount
(its `yields`), the load per sortie and the time per sortie; the pad's archetype authors the
craft's hold. The kernel computes the sortie count and the work length from those, nothing new is
saved, and a mid-trip reading ("sortie 2 of 4") is a projection of the tick. Cheap, real in every
way the player can see, and replaceable by B without the animation noticing. Its trade-off: a
sortie is not a step the kernel takes, so nothing can interrupt one, and cargo is credited at the
landing as today.

**B. Step each sortie in the kernel.** A sortie counter on the mission, a running cargo total on
the craft, each sortie a timed sub-phase, cargo deposited into the craft as each one unloads. More
saved state, a save version bump with an upgrader, more tests and re-recorded checkpoints, all
paying off only once something can change a trip mid-flight. Deferred, by the owner ("we may do
more advanced simulation later").

The owner picked **A**.

For the frame, three full-fidelity drafts were shown: **A · Funnel** (the laser fires through the
collector), **B · Tug** (truss spine, twin engines, hopper and cone below) and **C · Ring** (long
keel, solar wings, collector ring). The owner picked **A · Funnel**: it has the strongest silhouette
at glyph size, and cutting and collecting through one mouth is what makes the electrostatic story
read on screen.

## Collection: electrostatic

The owner asked for a proposal. The laser ablates the rock; the spall leaves it charged (laser
ablation in vacuum makes plasma and charged fines), and the collector cone's electrode bands, held
at the opposite charge, draw it in. It is chosen over a **magnet**, which would take only the iron
in Matter Mix, and over a **net or bag**, which does nothing a picture of a bag cannot already say.
On screen it is field lines and particles converging on the funnel's mouth, the same mouth the beam
leaves from.

## The design

### 1. Content: sorties and the craft's hold

`strata.json` — a mining site may author `sortie` instead of `workTicks`:

```json
{
  "id": "shallow_rift",
  "yields": [ { "item": "matter_mix", "quantity": 80000 } ],
  "transitTicks": 20,
  "sortie": { "load": 20000, "ticks": 40 }
}
```

- **Exactly one of `workTicks` and `sortie`** per site. Both, or neither, is a link error naming
  the site.
- `sortie.load` and `sortie.ticks` are required and positive. A `sortie` site yields **exactly one
  item**, because a load per sortie of a mixed cargo is a question this design does not answer.
- The loader checks that the trip is between 1 and `MaxSorties` (8) sorties, so a content slip
  (load 20 instead of 20000) is an error and not a 4,000-sortie trip.
- `kind` is not tied to `sortie`: a scavenging site may use it later. The archive keeps
  `workTicks`.

`facilities.json` — the `mission_dock` archetype gains **`craftHold`**, a quantity in milli-units:
the most a craft brings back from a sortie site. Required on a `mission_dock` archetype and refused
on any other. The shipped value is `100000` (100 units), so the Rift's 80 is the binding limit and
the hold is a real rule that a future, greedier site meets. (A home on the pad, not the site,
because the craft is the pad's, as `LaunchPreparationTicks` is.) Every reader that needs it finds
the pad's archetype through the mission's `Dock` (`MissionState.Dock` on the snapshot), so
`TripClock`, `MissionSorties` and the trip-length guard take the pad as well as the site.

The 1 to 8 sortie cap is checked by the loader from the yield alone: `craftHold` can only lower the
count, so a site within the cap stays within it on any pad.

`StratumDefinition` gains `SortiePlan? Sortie` (`Load`, `Ticks`) beside a `WorkTicks` that stays
authored for timed sites. `FacilityArchetype` gains `long? CraftHold`.

### 2. Kernel: one definition of the trip

A new stateless helper, `Simulation/Sorties` (or `Content/SortieMath`, builder's call), answers
from the catalog alone:

```
amount   = min(site.Yields[0].Quantity, pad.CraftHold)
sorties  = ceil(amount / site.Sortie.Load)
work     = sorties × site.Sortie.Ticks
carried  = amount                 // what lands
```

and, for a timed site, `work = site.WorkTicks` and the site's yields unchanged. It is read in
exactly these places, which today read `WorkTicks` or `Yields` directly:

- `AdvanceExpeditions`, Outbound → Working: the phase length.
- `RequireLaunchable`: the room check uses the carried amount, not the raw yields.
- `StorageMath.ReturnCargo`: what lands, and therefore `ReturningVolume`.
- `TripClock.TripLength` and its Working phase length in `Dimenship.ShellModel`.

A Rift trip is still 10 + 2 × 20 + 4 × 40 = **210 ticks**, so the trip, the save and every
checkpoint are byte-identical to today.

**`Presentation/MissionSorties`** (a projection, thrown away after use) answers for a mission at a
tick: the sortie count, the current sortie (1-based), and the amount mined so far, counted as each
sortie's load *at its unload*, with the last sortie carrying the remainder. Outside Working it
answers 0 of N before and N of N after. The mission panel's header and the inspector's pad card read
it; nothing in the kernel does.

### 3. The frame and its fittings (the loadout mock)

- `hauler_frame.svg` is replaced by the Funnel drawing (the committed draft), cleaned to the house
  conventions (header comment, the five ports as ringed circles). **The draft's dashed engine plumes
  come out**: a plume is the stage's to draw while the bot burns, not part of the frame. Then `hauler_frame.json`'s anchors move to the
  new ports: tool on the laser's emitter head, cargo on the collector boss, power on the hull hatch,
  defense under the armour skirt, sensor above the dish. Boxes keep the stage's collision rules.
  The frame keeps its id, label and stats.
- **Mining Head Mk1 becomes Mining Laser Mk1** (`mining_laser_mk1`, same Tool socket and stats),
  with a new `fittings/mining_laser_mk1.svg`; every template that named the head names the laser.
  A drill has no place on a frame that only flies.
- **Electrostatic Collector** (`electrostatic_collector`) is a new Cargo fitting with its own
  drawing. The Extraction Bot preset fits it in place of the Standard Cargo Pod, which stays in the
  catalog for other templates. The preset's cost is still its recipe's inputs. Its power draw is
  set so the preset still reads COMPLETE: the preset has 290 of headroom today, so the collector
  draws at most that (the builder's call within it; about 120 reads as a pump and a field).
- The demo's briefing for the extraction bot already shows `hauler_frame.svg`, so it shows the
  Funnel with no beat change.

### 4. The scene: an asteroid cluster

`shallow_rift.svg` is redrawn: a loose cluster of five to seven small, faceted asteroids across the
right two thirds of the canvas, a sparse field of dust specks, and the approach corridor from the
left edge to the craft's station. No ground, no pad, no chasm. Its sidecar keeps the scene contract
(`approach` and `landing` are required) and adds one place per rock:

- `approach` — the corridor's mouth at the left edge, as now.
- `landing` — **the craft's station point**: where it holds position. The name is the
  `SceneArtSerializer` contract and is kept; the doc comment says it means a station here.
- `rock_1` … `rock_N` — each rock's centre.
- `stand_1` … `stand_N` — where the bot stops to work rock *k*: a stand-off point on the side of
  the rock facing the craft, clear of the rock's outline, so the funnel's mouth is near the rock and
  not inside it. Flights go landing → `stand_k` → landing.

The **rocks are drawn in the scene** and stay drawn: the scene is one traced picture and nothing in
it changes. A mined rock is shown by the work at it, not by the rock disappearing. (Drawing rocks as
glyphs that crack or shrink is a possible later polish; see Left to the builder.)

### 5. The glyph: a funnel drone

A new glyph, `missions/glyphs/miner.svg`, on the 64-unit canvas: the Funnel seen small (hull,
engine, two pods, the cone), its axis along +x so the stage can rotate it. The archive keeps
`bot.svg`. Which glyph a site's bot uses is the site's timeline's to say (a field on
`MissionTimeline` or on the scene's sidecar, builder's call), so `MissionArtLibrary` stays a lookup.

### 6. The timeline: N sorties, laid out from the kernel's count

`DemoTimelines.Rift(int sorties)` replaces `Rift()`. The work span (1000 permille) divides into
`sorties` slots, and each slot is the same five events, in permille of the slot. **Slot boundaries
are the kernel's sortie boundaries**: slot *k* starts at `k × sortie.Ticks / work` of the span,
computed in ticks and converted once, never as `1000 / N` rounded per slot, so the header's sortie
number and the animation's loop change on the same frame whatever N is.

| Event | Share | What is on screen |
| :--- | :--- | :--- |
| `Fly` landing → rock | 300 | burn toward the rock, flip at the midpoint, burn to stop |
| `Cut` at the rock | 200 | the laser beam, flickering, from the emitter to the rock |
| `Collect` at the rock | 200 | spall particles converging on the funnel's mouth |
| `Fly` rock → landing | 250 | burn, flip, burn, home to the craft |
| `Unload` at the landing | 50 | a short transfer into the craft |

`Fly`, `Cut`, `Collect` and `Unload` are **appended** to `TimelineEventKind` (members are appended,
never inserted). `Mine` stays for the archive's history and is no longer used by the Rift.

The rock for sortie *k* is `rock_((k × 3) mod N) + 1` or any fixed, deterministic order the builder
prefers, so consecutive sorties visit rocks spread across the field. The slot count comes from
`MissionSorties` (via the same helper the kernel uses), so the animation's loop and the kernel's
count are one number.

### 7. Physics: worked out from the moment

A `Fly` event's position is not linear. It is the flip-and-burn profile of a craft with constant
thrust: accelerate for the first half, flip, decelerate for the second. For progress *p* through the
event (permille), the share of the distance covered is

```
p < 500:   s = 2p² / 1000
p ≥ 500:   s = 1000 − 2(1000 − p)² / 1000
```

in integer permille, in `Dimenship.ShellModel` (`StagePose`), so it is a pure function of the
moment like every pose there: a pause stands it still, a speed change or F8 keeps it in step. The
pose also says the bot's **attitude**: facing the target while accelerating, a turn of 180° across a
short window around the midpoint (about 60 permille of the event), facing back along the path while
braking, and the **burn** state (burning, turning, coasting) so the stage knows when to draw the
plume. The stage turns attitude into a rotation (Godot's float trig lives in the Godot layer only).

During `Cut` and `Collect` the bot faces the rock, and during `Unload` the craft. A flight ends
braking with its tail to the target, so the last 60 permille of each `Fly` is a second turn that
brings the nose round to face the rock (before `Cut`) or the craft (before `Unload`); the bot
coasts at rest through it. The pose, not the stage, owns both turns.

### 8. The stage

`MissionAnimation` draws, over the traced scene:

- the **miner glyph**, rotated to the pose's attitude;
- the **ion plume**: a short fan of dashed strokes off the engine and both pods, in the projection
  colour, only while burning;
- the **laser beam** during `Cut`: a line from the emitter (the glyph's nose) to the rock's edge,
  flickering by a deterministic function of the moment;
- the **spall** during `Collect`: a dozen dots on paths from the rock to the funnel's mouth, each a
  fixed phase offset along its path, drawn from the moment so they repeat exactly;
- a **header reading** from `MissionSorties`: `SORTIE 2/4 · 40/80`, beside the phase word.

All of it is drawn, not rasterised, in `ShellPalette` colours, and hidden until the scene's trace is
whole, as the glyphs are today.

## Left to the builder

- Where the sortie helper lives (`Simulation/` beside `StorageMath`, or `Content/`) and its name.
- The exact share of each event in a slot, within reason: the table above is a starting point.
- The rock visiting order, as long as it is deterministic and spreads the sorties.
- Whether rocks become glyphs that show wear. Out of scope unless it is cheap.
- Whether the miner glyph's name lives on the timeline or the sidecar.
- The mining laser's and the electrostatic collector's drawings, in the house fitting style
  (96-unit canvas, as `mining_head_mk1.svg`).

## Open items for the owner

- **The site's label.** "Shallow Rift" still suggests ground. A label such as *Shallow Belt* or
  *Rift Belt* would match the new scene; the id stays `shallow_rift` either way. Unchanged unless
  the owner names one.
- ~~**The craft glyph** holds station in a scene that no longer has a pad. It may want a redraw.~~
  Redrawn at the owner's request; see *Decided in building*.

## Verification

- Kernel: a sortie site's work length, carried amount and room check; the craft's hold capping the
  amount; the loader refusing both or neither of `workTicks`/`sortie`, a mixed-yield sortie site, a
  sortie count above the cap, and `craftHold` on a non-dock archetype.
- `MissionSorties` at every phase boundary and across each sortie's unload.
- `DemoTimelines.Rift(n)` for n = 1 to 8: slots tile the span, every place named is in the sidecar,
  the bot ends at the landing.
- The flip-and-burn profile: 0 at 0, 500 at 500, 1000 at 1000, monotonic.
- The two art guards, the scene-canvas guard, the trip-length guard, and the checkpoint guard,
  unchanged and passing.
- In the game: the Loadouts view on the Extraction Bot, and a Rift trip in the demo at ×5.

## Decided in building

- **The bot's own place, `dock`.** The bot leaves from and unloads at a `dock` beside the craft's
  starboard cradle, not at `landing`, which is the craft's centre: flights are `dock` → `stand_k` →
  `dock`, and the arrival turn faces `landing`.
- **Six rocks**, numbered in visiting order; sortie `k` visits rock `k mod 6 + 1`. Every straight
  flight from the dock to a stand-off was checked clear of the other rocks.
- **`MissionSorties` reads a working permille, not a tick**: the same permille `TripClock` hands the
  animation, so the pad card, the panel's header and the drone read one number and never name two
  sorties.
- **The sortie helper** is `Content/SiteWork`, and the miner's glyph is named on the timeline
  (`MissionTimeline.BotGlyph`).
- **The craft glyph was redrawn**, twice, at the owner's request. A first redraw as a bot tender
  drawn nose up flew backwards down the corridor, and the craft does not fly: it moves by
  dimensional shift. It is now a hexagonal hull about the shift drive (rings and an iris at its
  heart, an emitter on each corner) with no nose and no tail, so it reads the same whichever way it
  moves and is never rotated. Six bays sit one on each face, and the starboard one stands open with
  its cradle out: the bot's `dock` is just outside it. It is on a 128-unit canvas, twice a bot's,
  because at a bot's size it read smaller than the miner; the stage sizes each actor from its own
  canvas. The Rift's approach corridor comes down from the top edge, as the archive's does.
- **The stage's geometry is tested** in `Dimenship.Shell` (`StageMarks`): headings, the turn (a half
  turn always counter-clockwise), the laser's end and the spall dots. ShellModel holds no float, so
  the timeline names places and never angles. The laser ends at the rock's face, found as the
  sidecar's 50-unit stand-off from the stand toward the rock.
- **The header** reads `ON SITE · SORTIE 2/4 · 20/80` (`TripHeader`), counting what the finished
  sorties have mined, with quantities in `Units.FormatCompact`.
- **Left open:** rocks showing wear, and the site's label (still *Shallow Rift*).
