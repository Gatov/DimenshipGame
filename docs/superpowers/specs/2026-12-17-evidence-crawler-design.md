# The evidence mission is covert: a ceiling crawler, a ghost craft and no guard

Date: 2026-12-17

Status: Draft, for the project owner's approval.

## Goal

The corridor mission ("Native Strata · a day behind") is the ugliest thing in the demo, and it should be
the one a publisher remembers. Make it look like a covert operation: a machine climbs out of nothing
onto the ceiling of a real corridor, films a witness walking underneath it, and leaves no trace.

The owner's reasons, from the conversation of 2026-12-17: the bot does not look covert; its movement
looks unreal; the craft should not need a gate built for it, so that a site can be a realistic place;
and the security drone is uglier than the bot and can go, with the programming lesson it carried.

## This is the first of two projects

1. **This document**: the evidence mission, which succeeds on the first trip.
2. **The two miners** (not designed here): the programming lesson moves to a crew of two at the Shallow
   Rift. Both run the same real program, both go for the same rock, one fills up and the other flies on
   empty, and the player adds the rule that spreads them out. The program changes the trip's length, so
   that simulation belongs in `Dimenship.Core`. It takes over from the programming review
   (`docs/reviews/2026-12-15-programming-conditions-and-actions-review.md`, Stage 2).

**Between the two, the demo has no programming in it.** That is accepted, not overlooked. A demo that
must show programming before project two lands should be given from a build before this one.

## Goals, non-goals, anti-goals

**Goals**

- The bot reads as covert at a glance, in the mission feed and in Loadouts, and is one machine in both.
- Its movement has weight: it speeds up and slows down, its feet grip, its body follows, its camera looks.
- The site is an intact, ordinary corridor. Nothing in it was built for the player's craft.
- Camouflage has a visible reason: a person walks right under the bot.
- The player makes the bot covert by fitting the camouflage, and the first trip then always succeeds.

**Non-goals**

- No site simulation. The path is authored (Approaches, below).
- No change to `Dimenship.Core`, to the save format, to the site's times or to the economy.
- No change to the Rift, its miners or the way the craft stands there.
- No separate camera-view inset. The REC frame the scene already draws does that job.
- No alarm, guard or failure of any kind on this mission.

**Anti-goals** (failures even if everything works)

- Feet that slide along the ceiling.
- A bot that could be mistaken for a pest or a toy: too many legs, scuttling, bouncing.
- A craft so visible that the player asks why nobody in the corridor sees it.
- A cleaner who seems to be hunted. She is a witness and the bot is careful around her, no more.

## Approaches considered

| | What it is | Trade-off |
| --- | --- | --- |
| **1. Scripted path, simulated body (chosen by the owner)** | Stops, the freeze and the cleaner's walk are authored, as today. Code works out acceleration, sway, foot placement and where the camera looks. | Any moment can be drawn directly, so pause, speed changes, demo jumps and still cards all keep working. The bot does not truly react; the two are timed to match. |
| 2. A small simulation on the display side | The bot senses the cleaner and decides to freeze; the feed replays the result. | Looks almost the same with one behaviour and one cleaner, and would be thrown away when project two puts the real one in the kernel. |
| 3. A real simulation in the kernel now | Both missions run programs. | Nothing is thrown away, but it moves mining times and the economy, and this mission would wait for all of it. |

How the legs are drawn was a second choice. Drawn walk frames were rejected: the owner would draw six
or more full poses, and a frame cycle slides its feet whenever the speed changes. Separate pieces posed
by code need four drawings and cannot slide.

## The mission, as it plays

The site's work is 200 ticks, 40 seconds at the demo's ×5. Times below are permille of the work and are
a starting point, to be tuned by eye; their order and what overlaps what are the design.

| Permille | Bot | Cleaner | Craft |
| ---: | --- | --- | --- |
| before 0 | aboard | | The ghost fades up behind the wall as the craft arrives. |
| 0 to 60 | Crawls out of the ripple onto the ceiling, front legs first. | | Ghost brightens while the ripple is open. |
| 60 to 320 | Crawls east in four or five bursts, with a pause between each; in two of the pauses the camera looks about. | | Ghost, faint. |
| 320 to 370 | Settles flat at its perch, between two lamps and halfway from the stairwell to the lab door. | | |
| 370 to 400 | Camera swings to the door. Recording starts. | | |
| 400 to 440 | The door opens. The bot freezes and is fully cloaked by the end of this. | Not seen yet; she steps out of the lab with her cart at 440. | |
| 440 to 720 | Hidden and still. Only the camera moves, following her. | Walks west, passes right under the bot, stops for about two seconds just beneath it, walks on and leaves by the stairwell. | |
| 720 to 760 | Uncloaks. Recording ends once she has gone. | gone | |
| 760 to 940 | Crawls back, in fewer, longer bursts. | | |
| 940 to 1000 | Crawls into the ripple, which closes behind it. | | Ghost brightens, then fades out on the trip home. |

The cleaner's stop is there so the viewer holds their breath once. Her hand goes to
the cart's handle and back, and she does not look up.

**She really walks.** Today she is one fixed picture that slides. Under a bot whose feet grip, that would
be the worst thing left on screen. So she is drawn in pieces (head and body, arm, upper leg, lower leg,
cart), her legs are posed by the same code as the bot's, and the cart's wheels turn. Claude draws her.
Her walk must look unhurried: about 400 units in nine seconds at ×5, which is why the stairwell door
moves closer to the lab (The corridor, below).

**The trip is timed for ×5**, the demo's speed, as it is today. At other speeds everything in the
corridor plays faster or slower in step. The Rift's real-time pacing is not extended to this site here.

**Camouflage stops the legs and nothing else.** The owner's earlier answer was that camouflage freezes
the bot, and the programming review read that as pausing its fittings too. Here the camera has to keep
recording, or the cleaner is never filmed. So the rule is now: a cloaked bot cannot move, and its sensors
and recorder keep working. Project two and any later rule about camouflage start from this.

The feed's header reads `RECORDING` while the recorder runs and the bot is visible, and
`RECORDING · CLOAKED` while it is hidden. `ALARM` goes.

## The bot

### Drawing it

The owner draws it in raster. Claude redraws it as SVG over that raster by hand. Automatic tracing is
not used: it yields filled shapes, and the frame's drawing is also traced by the laser on the mission
briefing, which refuses a fill.

**What the owner delivers**, into `docs/art/evidence-crawler/`:

- Side view, hanging from a ceiling, body flat and close to it, legs folded wide.
- Four separate pieces: **body**, **camera**, **upper leg**, **lower leg**, plus one picture of the
  whole bot assembled, which is what settles how they join.
- Black on white, flat, no shading, at least 1024 pixels wide.
- A silhouette that reads with no inner detail, because the feed shows it small.

**Four legs.** Two near and two far, the far pair drawn dimmer. Each leg uses the same two drawings.

**Until the drawing arrives**, Claude draws a plain stand-in with the same four pieces and the same
joints, so the code is not blocked. Swapping the art must then be a change of files and joint
coordinates and of no code. The stand-in is not what ships: the project is done when the owner's bot is
in it.

### The two versions

| | Mission glyph | Loadouts frame |
| --- | --- | --- |
| Files | Four white SVG pieces in `assets/missions/glyphs/`, and a JSON sidecar of joints | `surveyor_frame.svg` and its sidecar, replaced |
| Style | Silhouette: lit body at partial opacity under a full-strength edge, as the miner is | Strokes only, 1200 × 720, as every frame is |
| Pose | Posed by code | Fixed: clinging to a ceiling line, legs folded |

**The crawler replaces the Surveyor frame's drawing; it is not a third frame.** The GDD's budget is two
frames. Every other template on the Surveyor becomes a crawler too, which is right: one frame, one
machine.

The Surveyor gains a fifth socket, **Defense**, so its ports are tool, sensor, power, investigation and
defense. The other Surveyor templates get an empty or filled Defense socket as suits what each is an
example of; a template meant to read `COMPLETE` must still do so.

## How it moves

- **Along the path**: each burst eases in and out; speed is never constant and never jumps.
- **Feet**: the ceiling has fixed footholds at even spacing, none on a lamp. A foot stays on its hold until the
  body has passed it by a set reach, then swings in a low arc to the next. Diagonal pairs swing together,
  so two feet always grip. Knees are bent by the usual two-piece leg solution.
- **Body**: hangs a little lower at speed and presses flat when still, leans into acceleration, and lags
  its feet slightly. At the perch it settles flat over about half a second.
- **Camera**: turns at a limited speed, toward the way it crawls, then about, then the door, then the
  cleaner.
- **Lamps**: it dips its body to pass under one.
- **In and out of the ripple**: the ripple stands upright, its top against the ceiling, and the bot crawls
  out of it sideways in its ordinary walk. Whatever is past the ripple's line is drawn and the rest is not,
  so it is revealed front first and never faded in whole. Its hidden feet grip footholds that continue
  behind the line, so the walk has no special case at either end.

**All of this is a function of the trip's moment and of nothing the view remembers**: foot placement comes
from the distance crawled, not from a running simulation. That is what lets a paused feed, a speed change,
a demo jump and a still card agree. Under reduce motion the body's sway and the cloak's shimmer stop and
the crawl stays. The only motion on frame time is idle life: the shimmer, the ghost's flicker and a slight
breathing at rest.

The leg and body math goes in `Dimenship.Shell`, beside `StageMarks`, where floats are allowed and tests
need no Godot. `Dimenship.ShellModel` says which event is happening and holds no float, as now.

**Size.** The bot is about one and a half times as wide as the cleaner is tall, and about a third of that
deep. Below `MissionScene.LocatorPx` it gives way to the locator, as the miner does.

## The corridor

`native_day_behind.svg` and its sidecar are redrawn on the same 1600 × 300 canvas.

- **Moved**: the stairwell door, to about 400 units west of the lab door, with the perch between the two
  and the ripple west of the stairwell, about 600 units from the perch. The bot crawls over that door on
  its way.
- **Removed**: the broken west wall, the sunken pad with its brackets, the drone's dock, its watch ring
  and sightline, and the alcove, which was only cover from it.
- **Kept**: the stairwell door, the office door, the noticeboard, Varn's lab with its double door, the
  ceiling lamps, the skirting and rail. The corridor now runs off both ends of the canvas.
- **The pillar** becomes a shallow pilaster against the back wall, so the bot can pass in front of it.
- **More like a real place**: a few ordinary things, such as a bench, a fire extinguisher, a vent and a
  wall clock with no numerals. Enough to feel used, not enough to hide the bot's outline on the ceiling.
- The lab's doors can stand shut or open, because one opens when she comes out.

Places in the sidecar: `landing` (required of every scene; here the centre of the ghost), `ripple` on the
ceiling before it, `perch`, `cleaner_in`, `cleaner_stop`, `cleaner_out`, and whatever crawl stops the
timeline names. `patrolSight` and the drone's places go.

## The craft that is almost there

At this site the craft never arrives. It stays in the stratum next door, close enough to pass a bot
through and to pull it back.

- It is drawn **behind** the corridor's lines, at about a quarter strength, as two copies of itself a few
  units apart that drift and flicker slowly. It never becomes solid.
- It has no ring, no station arc and no floor mark here.
- The **ripple** is the only thing that enters the corridor: the contracting ring of the dimensional shift,
  seen nearly edge-on, upright under the ceiling. While it is open the ghost brightens to about half strength.
- Whether a craft stands at a site or ghosts beside it is the scene's to say, in its sidecar, with standing
  as the default. The Rift is open space and keeps the craft as it is. Claude's call: the owner asked for
  this about the corridor, and the docking cradle the miners fly to needs a craft that is there.

## Fitting the camouflage

- A new Defense fitting, **Active Camouflage**: about −180 power, so the evidence bot still reads
  `COMPLETE` with it, and its own image.
- The **Evidence Bot** template arrives with its Defense socket empty. That one socket can be edited;
  every other socket, the frame and the name stay locked, as does the whole Extraction Bot.
- The picker offers every Defense fitting, as it does anywhere. Only Active Camouflage satisfies the
  request.
- Until it is fitted, ASSEMBLE is disabled and reads **FIT CAMOUFLAGE**. A press armed before the fitting
  was taken out is disarmed.
- **The fit is kept on `ShellContext`**, because loadout edits are otherwise lost on leaving the view.
  It lasts the session and is not saved. A demo jump sets it from the world it lands in: fitted if any
  evidence bot exists there or is being made, empty if not. Free play starts by the same rule.
- **Operations obeys the same lock.** It can order an evidence bot too, and a bot ordered round the lock
  would cloak with a fitting it never had. Both views ask one rule in `Dimenship.ShellModel`.
- **The cost does not change.** The recipe's price is for the complete bot, camouflage included, so the
  figure is the same before and after. Fittings are still not items in the kernel.

## The demo's path

Beats `program`, `debrief` and `fix` go. Ten remain:

`intro` → `build_pad` → `extraction_bot` → `rift` → `lawyer` → `evidence_bot` → `watch` → `lead` →
`prepare` → `reply`

- **`evidence_bot` (DIRECTIVE 4)** has two objectives: *Active Camouflage is fitted*, then *An evidence bot
  is assembled*. Its words say what the player is doing: nobody who walks that corridor may
  know it is being watched, the bot has an empty socket, fit the camouflage, then assemble. **They do not
  mention the cleaner.** She is what the recording finds, and the `lead` plate is where the player first
  hears of her.
- **`watch` (DIRECTIVE 5)** goes straight to `lead` when the craft is home.
- **`prepare`** becomes DIRECTIVE 6. Its content does not change here; project two will rebuild it.
- `lead`, `reply` and their sentences do not change. She still walks the corridor alone at 02:14.
- The lead plate's drawing, `corridor.svg`, is redrawn: it shows what the bot saw, and the bot is now above
  her. `docs/Story v0.1.md` describes that drawing and is changed first, as its rule is.
- The briefing for `evidence_bot` already draws the Surveyor frame, so it shows the new bot by itself.

With it change the checkpoints (ten, re-recorded), the playthrough, the autopilot (it fits the camouflage;
it no longer edits a program), the rehearsal's target times and the presenter's sheet, whose talking
points about the failed trip are rewritten. `PublisherDemo.ReplyLagTicks` is measured again.

## What goes, and what stays for project two

**Goes**: the corridor resolver (`CorridorWatch`'s walk, its trace, its places and its preset), the
Corridor Watch entry in the Programs library, the patrol in timelines, poses and the scene with its sight,
alarm ring and camera glance, and `patrol.svg` and `bot.svg`.

**Stays**: the Programs view and its Mission blocks, the neutral `MissionProgram` records, and the
director's general ability to debrief a trip, loop and open a program. Project two uses each of them. The
lists of selectors, classes and comparisons the blocks read now live in `CorridorWatch` and move to a home
of their own. Where a kept piece has only corridor tests, they are rewritten on a made-up beat or program.

**Left to the builder**: whether a checkpoint file still carries a program; the split of types and files;
how the ghost's two copies are drawn.

## How we know it is right

- Tests, without Godot: a planted foot does not move while planted, sampled over the whole trip; at least
  two feet always grip, the hidden ones in the ripple counted; the cleaner's standing foot does not slide; body and camera never jump between neighbouring moments; no foothold is on a lamp;
  the bot is still for every moment it is cloaked; it is cloaked for every moment the cleaner is in the
  corridor; recording covers her whole walk.
- Tests for the lock: ASSEMBLE and Operations both refuse until the camouflage is in, and a jump lands with
  the right fit.
- The playthrough finishes the demo with one corridor trip.
- The rehearsal plays the exported build clean at 1920 × 1080.
- **The owner watches the trip in the running game and says it looks right.** No test stands in for that.
  Two looks are planned: once with the stand-in, for movement, timing and the ghost, and once with the
  owner's art.

## Calls made here that the owner has not ruled on

1. Four legs.
2. The cleaner walks on jointed legs, drawn by Claude, and stops for a moment under the bot.
3. The crawler replaces the Surveyor for every template, and the frame gains a Defense socket.
4. The ghost craft is for the corridor only.
5. The recording is shown by the existing REC frame and not by a separate inset.
6. The Corridor Watch program leaves the Programs view.
7. The evidence bot's cost already includes the camouflage.
8. Operations obeys the camouflage lock.
9. The bot comes out of an upright ripple sideways, and does not drop through the ceiling.
10. The stairwell door moves closer to the lab, so her walk is unhurried.
11. The mission text does not mention the cleaner before the recording finds her.
12. The corridor stays timed for ×5 and plays faster or slower with the clock.
