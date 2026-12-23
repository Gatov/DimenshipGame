# The evidence mission is covert: a bot that passes for a ceiling light

Date: 2026-12-17, revised 2026-12-23

Status: Approved by the project owner, 2026-12-23, with the trip kept at its present 50 seconds. Not built. The version
approved on 2026-12-17 had a flat hovering drone that took on the wall's look; it is in this file's git history.

## Goal

The corridor mission ("Native Strata · a day behind") is the ugliest thing in the demo, and it should be the one a
publisher remembers. A machine flies out of nothing into an ordinary corridor, settles between two ceiling lights, lights
up as one more of them, films half an hour of a night, and leaves no trace.

## Source material

- Issue #95, the owner's concept of 2026-12-18: a covert recorder, no programming, half an hour filmed in about a minute,
  a camera the player fits.
- The owner's correction of 2026-12-23, which wins over the issue: **the bot is a flattened hemisphere and not a sphere, and
  it hides on the ceiling as one of the lights and not on the floor in the pillar's shadow.**
- `2026-12-19-demo-wins-mara-over-design.md`: the recording earns Mara's trust and proves nothing; the mission is uploaded
  and always succeeds. Built.
- `docs/design/story.md`, beats 6 and 7: Ruta Lind, her cart, her mop, 02:14.

## Goals, non-goals, anti-goals

**Goals**

- The disguise is understood at a glance: a row of lights, and one of them is ours.
- The bot's movement has weight: it tilts to speed up, swings back to stop, and settles against the ceiling.
- The site is an intact, ordinary corridor. Nothing in it was built for the player's craft.
- The player makes the bot fit for the job by giving it a camera, and the trip then always succeeds.

**Non-goals**

- No site simulation: the path is authored.
- No change to `Dimenship.Core`, the save format, the site's times or the economy.
- No change to the Rift, its miners or how the craft stands there.
- No failure, alarm or guard on this mission.

**Anti-goals** (failures even if everything works)

- A bot that glides: constant speed, body level, stopping dead.
- A disguise that reads as the bot fading out or leaving. The viewer must always be able to say which light it is.
- A cleaner who seems to be hunted. She is a witness.

## Decisions

### 1. An extra light, lit

The corridor's lights hang every 200 units, at x 400, 600, 800, 1000, 1200 and 1400. The bot clamps on at **x 700**, between
two of them, where the ceiling is plain, and becomes a seventh. It is **lit like the rest**.

An empty mount for it to fill was considered, because the finished row would then be regular. The owner chose the extra
light on 2026-12-23: nobody left a gap in that ceiling for it. It may change once seen, so the spot is the place `perch` in
the scene's sidecar and nothing else knows it; `under` and `cleaner_stop` share its x, and a test holds them together.

### 2. The bot's shape

A **flattened hemisphere**, flat back up and dome down, the whole time: it needs no second view. It is drawn the size of a
light, **48 × 14** scene units, against a cleaner 84 tall. In flight it carries things a light does not, and each folds flush
when it hides: two thrusters at the rim, a fin behind, an antenna, two clamps on its back. Its camera is an eye that slides
along the dome's edge.

Claude draws it, from the owner's description. The concept picture is not used: it shows a sphere.

| | Mission | Loadouts frame |
| --- | --- | --- |
| Files | White SVG pieces in `assets/missions/glyphs/` and a JSON sidecar of joints | `surveyor_frame.svg` and its sidecar, replaced |
| Style | A lit body at partial opacity under a full-strength edge, as the miner is | Strokes only, 1200 × 720, because the briefing's tracer refuses a fill |
| Pose | Posed by code | Fixed: in flight, everything unfolded, sockets readable |

### 3. The disguise

Today a hidden bot is the same picture at 30% strength, which reads as fading away. Instead:

- **In flight** it is near white (`ShellPalette.GlassRim`) and solid, so it hides the wall lines behind it.
- **Hiding**, over about a second and a half: thrusters, fin and antenna fold in, the body takes the lights' colour, and it
  warms up as a lamp does, throwing the same dashed cone they throw.
- **Hidden**, its outline is a light's outline. One thing gives it away to the viewer: the **lens**, a small bright point on
  the dome that follows her. The feed's header also says `DISGUISED`, so colour is never the only sign.
- **Leaving**, the same run back.

The shipped lights are drawn in the scene's art and the bot is an actor, so both take their dome and cone from one set of
numbers, held by a test. A disguised bot cannot move, and its sensors and recorder keep working; any later rule about
camouflage starts from this.

### 4. The trip, as it plays

The trip's length does not change (the owner, 2026-12-23): `workTicks` stays 200, 40 seconds at the demo's ×5, and the whole
trip 50. A minute of work, as the issue asked, was proposed and turned down. Times are permille of the work, a starting
point to tune by eye; their order and overlaps are the design.

| Permille | Bot | Cleaner | Timecode |
| ---: | --- | --- | --- |
| 0 to 65 | Flies out of the ripple, nose first, and east under the lights | | |
| 65 to 80 | Stops, hovers, looks about | | |
| 80 to 145 | Flies on and stops under its spot | | |
| 145 to 185 | Rises, clamps on, thrusters go dark | | |
| 185 to 220 | Becomes a light | | |
| 220 to 285 | Films an empty corridor | | 01:59 to 02:14, fast |
| 285 to 754 | Films her | 290 to 750: out of the lab, west beneath the bot without a pause, and at the stairwell door what Decision 5 says | 02:14, at real speed |
| 754 to 790 | Films an empty corridor | gone | 02:14 to 02:29, fast |
| 790 to 825 | Stops being a light | | |
| 825 to 850 | Lets go, drops a little, catches itself | | |
| 850 to 1000 | Flies back in one go, into the ripple | | |

**The half hour is shown by its timecode**, in the feed's header: `RECORDING · DISGUISED · 02:14:07`. It runs fast over
the empty corridor, about four minutes to the second, drops to real speed as she comes out, and runs fast again. The
corridor's lights and the bot's glow do not speed up with it; only the numerals do. "Real speed" is real at ×5, the speed
this trip is timed for; at other speeds everything plays in step.

**She walks the 718 units to her stop in about 10 seconds**, an ordinary walking pace, so neither door's place moves.

### 5. The cleaner

She has her **cart and her mop**, as the story says. She is drawn in pieces and walks on jointed legs whose standing foot
does not slide, because a fixed picture that slides would be the worst thing left on screen. She does not look up.

**The trip shows what the lead says** (the owner, 2026-12-23). It first had her pause for two seconds beneath the bot, beside the
office door, and then fade at a shut stairwell door, so she seemed to try one door and walk past another. Now the lab's two
leaves open for her and shut behind her, and she passes the office door without a pause. She leaves her cart short of the
stairwell door, lifts the mop out of it by its handle as she passes, opens the door with her other hand and plants the mop under
the leaf with both, then goes back for the cart and pushes it through. The door stands wedged through the trip home and after it, and the viewfinder stops at it as she goes through and stays on it while the bot
records. The stop beneath the bot is gone: there
was no time for both, and beside a door it said the wrong thing.

**She has to be easy to read** (the same day's review). She turns through a view of her from the front, because one drawing
flipped over narrowed to nothing. Her hips rise and fall and her knees straighten, her body rocks a little, and her arms are
jointed and swing when they hold nothing. The mop stands head down in the bucket, so it is never swung over across her, and she
plants it in front of the leaf and not behind it.

**The half hour is seen to pass.** The wall clock's hands stand at the recording's time and sweep through the half hour, the time
is said again beside REC, and the empty corridor lasts about two seconds before the lab's door opens and a second and a half
after she has gone.

### 6. The corridor

`native_day_behind.svg` and its sidecar are redrawn on the same 1600 × 300 canvas.

- **Changed**: the lights, from flat boxes to shallow domes. The pillar becomes a shallow pilaster, so the bot passes before it.
- **Removed**: the broken west wall, the sunken pad and its brackets, the alcove, the security drone's dock, watch ring and
  sightline. The corridor runs off both ends.
- **Kept**: the doors' places, the noticeboard, the skirting and the rail.
- **Made uniform** (the owner, 2026-12-23): every door is made of one leaf, 60 × 104, with one pane and one handle. The lab has
  two, the second mirrored, and is as high as the rest. It and the stairwell have the same sign over the head, and it keeps its keypad.
- **Added**: a few ordinary things, such as a fire extinguisher, a vent and a wall clock with no numerals. None on the
  ceiling between x 600 and 800, which must read as plain.

A light-sized bot is small, so the feed frames the scene closer: `viewHeight` **240**, not the Rift's 200, because ceiling
(y 78) and floor (y 240) must both clear the feed's strips. The window is centred on the bot, which sits at the very top, so
the sidecar gains an optional `focusY` (160 here) that fixes the window's height on the wall and lets it follow along x only.

**While the bot records, the camera holds both the bot and what it films** (the owner, 2026-12-23): it pans east to the lab's
door over the first three seconds, stands there as Ruta comes out, and goes west with her. The demo's own feed is too narrow to
show the door otherwise, and she walked in from the edge of it. Where both do not fit, it keeps to the bot.

### 7. The craft that is almost there

At this site the craft stays in the stratum next door. It is drawn behind the corridor's lines as two faint copies that
drift and flicker, never solid, with no ring, arc or floor mark. The **ripple** is all that enters the corridor: an upright
ring at the height the bot flies. What is past the ripple's line is drawn and the rest is not. Whether a craft stands or
ghosts is the scene's to say, in its sidecar; the Rift keeps standing.

### 8. Fitting the camera

The Surveyor's sockets become **Tool, Sensor, Power and Defense**.

| Socket | The Evidence Bot arrives with | Power |
| --- | --- | ---: |
| Tool | Precision Manipulator, to be swapped for the new **High-Res Evidence Camera** | −120, then −150 |
| Sensor | Basic Sensor Array | −90 |
| Power | Power Core Mk1 | +600 |
| Defense | the new **Active Camouflage** | −180 |

- **Only the Tool socket can be edited.** The other sockets, the frame and the name stay locked, as does all of the
  Extraction Bot. The picker offers every tool, and only the camera satisfies the lock.
- Until it is in, ASSEMBLE is disabled and reads **FIT CAMERA**, and one line says why: *It has nothing to film with.* The
  verdict reads `COMPLETE` either way, so the button has to give the hint. A press armed before the camera came out is disarmed.
- **ASSEMBLE is the only button that asks.** The approved draft had MAKE HERE obey the rule too, and let a factory's program make
  a bot without the camera. Building it showed that neither can make a bot at all: MAKE HERE leaves bots out, and a program
  that names one is refused. A test holds both, so a second way to a bot cannot go round the camera unnoticed. The issue's
  Operations view no longer exists.
- The fit is kept on `ShellContext` for the session and is not saved. A world opens fitted if an evidence bot exists in it or
  is being made, and unfitted if not.
- The bot's cost does not change: the recipe's price is for the complete bot, camera included.

**The Investigation socket goes, since no frame has one left.** Its three fittings would then fit nothing. The Evidence
Collector becomes the High-Res Evidence Camera; the Forensic Sampler and Contradiction Logger become tools. Survey Pattern A
takes Ablative Plating and still reads `COMPLETE`; Deep Prospector takes the Countermeasure Pod and is still over budget.

### 9. The demo's path

The beats stay, and so do their numbers. Two change:

- **`evidence_bot`** has two objectives, *The camera is fitted* and *An evidence bot is assembled*. Its briefing keeps its first
  paragraph and its second becomes: *The bot can pass for a ceiling light, but it comes with a gripper and no camera. Fit the
  camera, then have the factory make it.*
- **`watch`** ends its briefing: *The bot will hang there as one more ceiling light from 01:59 to 02:29.*

The lead's plate, `corridor.svg`, is redrawn: **one view, from the ceiling**, of Ruta walking alone toward the stairwell
door with her mop wedged in it. The issue's two frames side by side were turned down (the owner, 2026-12-23). Its sentence
does not change.

### 10. What goes

`CorridorWatch`, `MissionProgram` and the walk they lay out; the patrol, its sight, its alarm and its glance; `patrolSight`;
`patrol.svg`, `bot.svg` and `cleaner.svg`; and their tests. Bots have real programs now (`2026-12-20-mining-bot-programs-design.md`),
so nothing waits for these.

## How it moves

- **Flight**: it tilts nose down to speed up, levels, and tilts back to stop. The thrusters swing further than the body and
  slightly before it.
- **Stopping**: it overshoots a little and eases back, once.
- **Attaching**: the last rise is slow. The clamps touch, the body is drawn up, and it settles once. Thrusters go dark only
  once it is held.
- **Letting go**: thrusters first, then the clamps. It drops by about its own depth and catches itself.
- **The eye** turns at a limited speed: where it flies, then about, then the lab door, then her.

**All of it is a function of the trip's moment and of nothing the view remembers**, so a paused feed, a speed change, a demo
jump and a still card agree. Frame time drives only the hover's drift and the ghost's flicker, and reduce motion stops both.

The flight and gait math goes in `Dimenship.Shell`, where floats are allowed and tests need no Godot. `Dimenship.ShellModel`
says which event is happening and holds no float.

## How we know it is right

- Tests, without Godot: nothing jumps between neighbouring moments; the bot leans when it speeds up or slows; from clamp to
  release it does not move; the disguise is whole before she appears and until she has gone, and never on in flight;
  recording covers her whole walk; a disguised bot has a real light's size and height, and overlaps none; her standing foot
  does not slide; the timecode runs from 01:59 to 02:29, never backwards, and at one second a second while she is there.
- Tests for the lock: the bot is refused until the camera is in, nothing but ASSEMBLE orders one, and a world opens with the
  right fit.
- The playthrough finishes the demo, and the checkpoints are recorded again.
- The exported build rehearses clean at 1920 × 1080.
- **The owner watches the trip in the running game and says it looks right.**

## Calls made here, approved with the design on 2026-12-23

1. The Investigation socket is removed, and its fittings become tools (Decision 8).
2. The issue's *Wide-Range Sonar & Basic Optical Array* and *Micro Power Core Mk1* are the Basic Sensor Array and Power Core
   Mk1 the game already has.
3. The ghost craft and its ripple survive from the approved design.
4. The filmed half hour is 01:59 to 02:29.
5. The cleaner stops for about two seconds beneath the bot.
6. The words of Decision 9.
