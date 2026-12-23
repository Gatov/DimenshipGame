# The evidence mission is covert: a hovering drone, a ghost craft and no guard

Date: 2026-12-17

Status: Approved by the project owner, 2026-12-17. Not built.

## Goal

The corridor mission ("Native Strata · a day behind") is the ugliest thing in the demo, and it should be
the one a publisher remembers. Make it look like a covert operation: a machine flies out of
nothing into a real corridor, clamps itself to the ceiling, takes on the look of what is behind it, films
a witness walking underneath, and leaves no trace.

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
- Its movement has weight: it tilts to speed up, swings back to stop, settles, and its camera looks.
- The site is an intact, ordinary corridor. Nothing in it was built for the player's craft.
- The camouflage is seen to happen, and has a visible reason: a person walks right under the bot.
- The player makes the bot covert by fitting the camouflage, and the first trip then always succeeds.

**Non-goals**

- No site simulation. The path is authored (Approaches, below).
- No change to `Dimenship.Core`, to the save format, to the site's times or to the economy.
- No change to the Rift, its miners or the way the craft stands there.
- No separate camera-view inset. The REC frame the scene already draws does that job.
- No alarm, guard or failure of any kind on this mission.

**Anti-goals** (failures even if everything works)

- A bot that glides: constant speed, body level, stopping dead.
- A bot that could be mistaken for a toy quadcopter or a pest.
- Camouflage that reads as the bot fading out or leaving. The viewer must always be able to find it.
- A craft so visible that the player asks why nobody in the corridor sees it.
- A cleaner who seems to be hunted. She is a witness and the bot is careful around her, no more.

## Approaches considered

| | What it is | Trade-off |
| --- | --- | --- |
| **1. Scripted path, simulated body (chosen by the owner)** | Stops, the freeze and the cleaner's walk are authored, as today. Code works out acceleration, tilt, settling, the colour change and where the camera looks. | Any moment can be drawn directly, so pause, speed changes, demo jumps and still cards all keep working. The bot does not truly react; the two are timed to match. |
| 2. A small simulation on the display side | The bot senses the cleaner and decides to freeze; the feed replays the result. | Looks almost the same with one behaviour and one cleaner, and would be thrown away when project two puts the real one in the kernel. |
| 3. A real simulation in the kernel now | Both missions run programs. | Nothing is thrown away, but it moves mining times and the economy, and this mission would wait for all of it. |

How the bot gets about was settled in two steps. A ceiling crawler on jointed legs was designed first and
the owner turned it down on 2026-12-17 for a bot that **hovers to its place, attaches to the ceiling and
waits there camouflaged**, then flies back to the craft once the cleaner has gone.

## The mission, as it plays

The site's work is 200 ticks, 40 seconds at the demo's ×5. Times below are permille of the work and are
a starting point, to be tuned by eye; their order and what overlaps what are the design.

| Permille | Bot | Cleaner | Craft |
| ---: | --- | --- | --- |
| before 0 | aboard | | The ghost fades up behind the wall as the craft arrives. |
| 0 to 60 | Flies out of the ripple, nose first. | | Ghost brightens while the ripple is open. |
| 60 to 300 | Flies east, low under the lamps, in two or three stretches. Between them it stops, hovers and looks about. | | Ghost, faint. |
| 300 to 340 | Slows under its perch, between two lamps and halfway from the stairwell to the lab door, and rises to the ceiling. | | |
| 340 to 360 | Its clamps open, touch and grip. The thrusters go dark. | | |
| 360 to 400 | The camouflage sweeps over it from nose to tail. The camera swings to the door. Recording starts. | | |
| 400 to 440 | Still and hidden. The door opens. | Not seen yet; she steps out of the lab with her cart at 440. | |
| 440 to 720 | Still and hidden. Only the camera moves, following her. | Walks west, passes right under the bot, stops for about two seconds just beneath it, walks on and leaves by the stairwell. | |
| 720 to 760 | Waits a moment after the door shuts. Recording ends, and the camouflage sweeps off. | gone | |
| 760 to 780 | Thrusters light, the clamps let go, and it drops a little before it catches itself. | | |
| 780 to 940 | Flies back in one go. | | |
| 940 to 1000 | Flies into the ripple, which closes behind it. | | Ghost brightens, then fades out on the trip home. |

The cleaner's stop is there so the viewer holds their breath once. Her hand goes to
the cart's handle and back, and she does not look up.

**She really walks.** Today she is one fixed picture that slides. Under a bot that flies with weight, that
would be the worst thing left on screen. So she is drawn in pieces (head and body, arm, upper leg, lower leg,
cart), code poses her legs so that her standing foot does not slide, and the cart's wheels turn. Claude
draws her.
Her walk must look unhurried: about 400 units in nine seconds at ×5, which is why the stairwell door
moves closer to the lab (The corridor, below).

**The trip is timed for ×5**, the demo's speed, as it is today. At other speeds everything in the
corridor plays faster or slower in step. The Rift's real-time pacing is not extended to this site here.

**Camouflage stops the movement and nothing else.** The owner's earlier answer was that camouflage freezes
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

**What the owner delivers**, into `docs/art/evidence-drone/`:

- Side view, in level flight. The ceiling clamps are on its back, folded.
- Four separate pieces: **body**, **camera**, **thruster pod** and **clamp**, plus one picture of the whole
  bot assembled in flight, which is what settles how they join.
- Black on white, flat, no shading, at least 1024 pixels wide.
- A silhouette that reads with no inner detail, because the feed shows it small.

**One thruster drawing is used for every pod** and one clamp drawing for every clamp: two near pods, two far
ones drawn dimmer, and two clamps. Pods tilt; clamps unfold upward. The bot stays the same way up the whole
time, with its camera underneath, so it needs no second view.

**Until the drawing arrives**, Claude draws a plain stand-in with the same four pieces and the same
joints, so the code is not blocked. Swapping the art must then be a change of files and joint
coordinates and of no code. The stand-in is not what ships: the project is done when the owner's bot is
in it.

### The two versions

| | Mission glyph | Loadouts frame |
| --- | --- | --- |
| Files | Four white SVG pieces in `assets/missions/glyphs/`, and a JSON sidecar of joints | `surveyor_frame.svg` and its sidecar, replaced |
| Style | Silhouette: lit body at partial opacity under a full-strength edge, as the miner is | Strokes only, 1200 × 720, as every frame is |
| Pose | Posed by code | Fixed: level flight, clamps half open so they are seen |

**The drone replaces the Surveyor frame's drawing; it is not a third frame.** The GDD's budget is two
frames. Every other template on the Surveyor becomes a drone too, which is right: one frame, one
machine.

The Surveyor gains a fifth socket, **Defense**, so its ports are tool, sensor, power, investigation and
defense. The other Surveyor templates get an empty or filled Defense socket as suits what each is an
example of; a template meant to read `COMPLETE` must still do so.

## How it moves

- **Flight**: it tilts nose down to speed up, levels, and tilts back to stop. The thruster pods swing
  further than the body and slightly before it. Speed and tilt come from one curve, so it never moves
  without leaning.
- **Stopping**: it overshoots a little and eases back, once.
- **Hovering**: a slow, small drift. It is never quite still in the air, which is what makes it look so
  still on the ceiling.
- **Attaching**: the last rise is slow. The clamps open, touch, and the body is drawn up against the ceiling
  with one short settle. The thrusters go dark only once it is held.
- **Letting go**: thrusters light first, then the clamps open. It drops by about a third of its own height
  and catches itself.
- **Camera**: turns at a limited speed, toward where it flies, then about, then the door, then the cleaner.
- **In and out of the ripple**: the ripple stands upright. Whatever is past its line is drawn and the rest
  is not, so the bot is revealed nose first and never faded in whole.
- **Thrusters** are a dim glow and no plume. This is a quiet machine, not the miner.

**All of this is a function of the trip's moment and of nothing the view remembers.** Tilt and overshoot are
worked out from the flight curve, not from a running simulation. That is what lets a paused feed, a speed
change, a demo jump and a still card agree. The only motion on frame time is idle life: the hover's drift,
the ghost's flicker and the camouflage's slight shimmer. Reduce motion stops those three; the flight stays.

The flight math goes in `Dimenship.Shell`, beside `StageMarks`, where floats are allowed and tests need no
Godot. `Dimenship.ShellModel` says which event is happening and holds no float, as now.

## How it hides

Today a hidden bot is the same picture at 30% strength. That reads as fading away. This is a change of
surface instead, and it is seen to happen.

- **In flight** the bot is its own thing: near white (`ShellPalette.GlassRim`), and solid, so it hides the
  wall lines behind it.
- **The sweep**: a soft bright edge passes over it from nose to tail in about a second and a half. Behind
  that edge the bot has the corridor's cyan at the corridor's own strength, and the lines behind it show
  through its body as though printed on it.
- **Hidden**, only a thin outline and a faint shimmer give it away. The camera's lens stays a small lit
  point, so the viewer never loses it and sees it follow her.
- **Uncloaking** is the same sweep run back, tail to nose.

The colours are the palette's; no asset carries one. Colour is not the only sign: the header says `CLOAKED`,
and the lines showing through are a change of shape as well.

**Size.** The bot is about one and a half times as wide as the cleaner is tall, and about a third of that
deep, small enough to sit between two lamps. Below `MissionScene.LocatorPx` it gives way to the locator, as the miner does.

## The corridor

`native_day_behind.svg` and its sidecar are redrawn on the same 1600 × 300 canvas.

- **Moved**: the stairwell door, to about 400 units west of the lab door, with the perch between the two
  and the ripple west of the stairwell, about 600 units from the perch. The bot flies past that door on
  its way.
- **Removed**: the broken west wall, the sunken pad with its brackets, the security drone's dock, its watch ring
  and sightline, and the alcove, which was only cover from it.
- **Kept**: the stairwell door, the office door, the noticeboard, Varn's lab with its double door, the
  ceiling lamps, the skirting and rail. The corridor now runs off both ends of the canvas.
- **The pillar** becomes a shallow pilaster against the back wall, so the bot can pass in front of it.
- **More like a real place**: a few ordinary things, such as a bench, a fire extinguisher, a vent and a
  wall clock with no numerals. Enough to feel used, not enough to lose the bot in flight. The wall behind
  the perch keeps a few clear lines, such as a panel joint and a conduit, because they are what the hidden
  bot shows through itself.
- The lab's doors can stand shut or open, because one opens when she comes out.

Places in the sidecar: `landing` (required of every scene; here the centre of the ghost), `ripple`
in front of it, `perch` on the ceiling, `cleaner_in`, `cleaner_stop`, `cleaner_out`, and whatever hover
stops the timeline names. `patrolSight` and the security drone's places go.

## The craft that is almost there

At this site the craft never arrives. It stays in the stratum next door, close enough to pass a bot
through and to pull it back.

- It is drawn **behind** the corridor's lines, at about a quarter strength, as two copies of itself a few
  units apart that drift and flicker slowly. It never becomes solid.
- It has no ring, no station arc and no floor mark here.
- The **ripple** is the only thing that enters the corridor: the contracting ring of the dimensional shift,
  seen nearly edge-on and upright, at the height the bot flies. While it is open the ghost brightens to about half strength.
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
  her. `docs/design/story.md` describes that drawing and is changed first, as its rule is.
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

- Tests, without Godot: position, tilt and camera never jump between neighbouring moments; the bot leans
  whenever it speeds up or slows down; from the grip to the release it does not move at all; the camouflage is
  complete before the cleaner appears and until she has gone; it is never on while the bot flies; recording
  covers her whole walk; the bot clears every lamp; her standing foot does not slide.
- Tests for the lock: ASSEMBLE and Operations both refuse until the camouflage is in, and a jump lands with
  the right fit.
- The playthrough finishes the demo with one corridor trip.
- The rehearsal plays the exported build clean at 1920 × 1080.
- **The owner watches the trip in the running game and says it looks right.** No test stands in for that.
  Two looks are planned: once with the stand-in, for movement, timing and the ghost, and once with the
  owner's art.

## Calls made here that the owner has not ruled on

1. The bot is near white in flight and takes the corridor's cyan when it hides, with the wall's lines
   showing through it and its lens still lit.
2. The cleaner walks on jointed legs, drawn by Claude, and stops for a moment under the bot.
3. The drone replaces the Surveyor for every template, and the frame gains a Defense socket.
4. The ghost craft is for the corridor only.
5. The recording is shown by the existing REC frame and not by a separate inset.
6. The Corridor Watch program leaves the Programs view.
7. The evidence bot's cost already includes the camouflage.
8. Operations obeys the camouflage lock.
9. The bot flies out of an upright ripple, and flies back in one go without stopping to look.
10. The stairwell door moves closer to the lab, so her walk is unhurried.
11. The mission text does not mention the cleaner before the recording finds her.
12. The corridor stays timed for ×5 and plays faster or slower with the clock.
