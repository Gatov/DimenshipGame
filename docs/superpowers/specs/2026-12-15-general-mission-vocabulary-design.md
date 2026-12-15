# The Mission domain speaks the general vocabulary — Design

Date: 2026-12-15

Status: Built on `claude/general-program-vocabulary`; the fix card (Decision 5) is the owner's to
confirm.

## Goal

The project owner asked that the programming surface stop using blocks written for one situation
("Patrol In Range", "wait until the patrol is out of range") and show the general vocabulary
instead: "update naming, visible controls etc". Development is on the presentation now, so this is
the presentation side of `docs/reviews/2026-12-15-programming-conditions-and-actions-review.md`:
the Programs mock's Mission domain, the neutral `MissionProgram` and the stand-in resolver that
reads it, the Corridor Watch preset and its fix, the debrief's words, the demo's directive and hint,
the autopilot's hands and the rehearsal sheet. It is not the review's Stage 1: no site is
simulated, nothing in `Dimenship.Core` changes, and `catalog/programs.json` stays empty.

## Source material

- The review above, with **its section "The owner's answers" taken over the proposals where they
  differ**: the admission rule (a condition reads an instrument, an action operates a capability,
  neither names an actor of the scenario or an outcome); the sentence shape `IF <subject> <reading>
  <comparison> <value> THEN <verb> <object> [FOR <duration>]`; subjects chosen by a selector over a
  closed list of classes; a fitting works the bot's target and never picks one, so `USE … ON TARGET`
  is withdrawn and *Record* goes with it; metres; one axis; *fitting* in a *socket*.
- The review's own warning, which this design has to answer rather than ignore: a slot the stand-in
  resolver ignored would be "a lever that does nothing", the fault `MissionRule.Priority`'s doc
  comment was written to prevent. The owner wants the reshaping anyway, so every control shown here
  is read and changes the outcome when it should, or it is not shown.
- `2026-12-11-publisher-demo-design.md` Decision 8 and *Left to the builder* (the fix is one card,
  findable in under thirty seconds); `2026-12-14-demo-watches-the-night-again-design.md` Decision 4
  (the precedent for renaming a mission block, and what it touched).
- The code: `ProgramVocabulary`, `ProgramModel`, `ProgramLibrary`, `MissionDraftBridge`,
  `MissionProgram`, `CorridorWatch`, `DemoTimelines`, `PublisherDemo`, `DemoPlaythrough`,
  `DemoCheckpointFile`, the autopilot and its hands, and the Evidence Bot's loadout in the Loadouts
  mock.

## Decisions

### 1. The blocks, old to new

| Was | Now | Slots |
| :--- | :--- | :--- |
| condition *At Waypoint* `at [waypoint]` | withdrawn; a place is reached by a class (`MOVE TOWARD NEAREST COVER`) or by the fitting closing on its target | — |
| condition *Patrol In Range* | **CONTACT** · *Contact Distance* | `[Nearest / Farthest] [Hostile / Resource / Objective / Cover / Crew] distance [comparison] [n] m` |
| condition *Holding Recording* | **SELF** · *Self Holds* | `holds [Recording] [comparison] [n]` |
| action *Move To* `move to [waypoint]` | **MOVE TOWARD** · *Move Toward* | `[selector] [class]` |
| action *Wait Until Clear* | **HOLD POSITION**, gated by a CONTACT condition | none |
| action *Record* | withdrawn: the Evidence Collector records whatever the bot targets | — |
| — | **TARGET** · *Target* | `[selector] [class]` |
| action *Return To Craft* | **RETURN TO CRAFT** | none |

Each block wears its verb or its subject as its keyword cap, as the vessel blocks do (`PRODUCE`,
`STORAGE`), where every Mission block used to wear `MISSION` and needed a sentence to be told apart.
The palette still files them under the Mission domain.

Defaults are per block (a `SlotSpec.DefaultId` beside the number's `Default`): CONTACT opens on
`Nearest Hostile distance Less Than 25 m`, SELF on `holds Recording At Least 1`, TARGET on `Nearest
Objective`, MOVE TOWARD on `Nearest Cover`. A block's default is the reading a player most often
wants from it, and for the demo it keeps the fix to drops and no typing (Decision 5).

The code follows the words: `MissionConditionKind { ContactDistance, SelfHolds, Other }`,
`MissionActionKind { Target, MoveToward, HoldPosition, ReturnToCraft, Other }`, a `MissionSubject`
(selector and class), the kernel's own `Dimenship.Core.Programs.Comparison` (one list,
`CorridorWatch.Comparisons`, words it for the trace and the mock's dropdown alike), and in the mock `ConditionKind.ContactDistance`,
`SelfHolds`, `ActionKind.Target`, `MoveToward`, `HoldPosition`, `ReturnToCraft`, appended after the
vessel members, and `SlotKind.Selector`, `ContactClass`, `Cargo` where `Waypoint` was.
`WalkStepKind.WaitForPatrol` becomes `HoldPosition` in place, keeping its number.

### 2. The corridor, in metres

The resolver gains the authored truth it needs to honour the controls, and no more. One axis, west
to east, in whole metres from the craft:

| Place | Metres | Class |
| :--- | ---: | :--- |
| Landing Zone (the craft) | 0 | — |
| Alcove | 10 | COVER |
| Corridor Corner (the pillar's shadow) | 36 | COVER |
| Lab Door | 58 | OBJECTIVE |
| Security Drone's watch | 52 | (where the HOSTILE holds) |
| Security Drone's dock | 80 | (where it rests) |

Ranges: the bot's Basic Sensor Array sees **30 m**, the drone sees **20 m**, the Evidence Collector
reaches **25 m**. These are the review's starting numbers where it had them (sensor 30, drone 20)
and the builder's where it did not: a recorder is a camera on a sightline, and 25 m is what lets it
take the door from the pillar's shadow. The drawing is not to scale (the Mission Monitor is a
reconstruction), but the order of the places is the drawing's; the sidecar gains a `lab_door` place
so a bot sent to the door can be drawn there.

There are no RESOURCE or CREW contacts at this site and no second bot, so those classes are always
absent here, which is a real answer (the review's admission check 3: an absent subject makes the
condition false and the verb do nothing, with a trace line). They are offered because a program
written with them means something at the next site.

### 3. What each control means to the resolver

The resolver stays a pure function of the program: no clock, no random source, no state outside
the walk. It reads the rules at **moments**:

- **Quiet moments**, with the drone at its dock.
- **The sweep**: the drone comes once, from its dock to its watch, holds, and goes back, read one
  metre of its travel at a time. Its timing is the one authored thing about it: it finds the bot at
  the first place the bot stops at or past 30 m. That is the stand-in's anchor, the same one
  `DemoTimelines` has always drawn (the patrol is not scaled), stated as a rule instead of hidden in
  a condition. Speeds (1 m/s, 1.5 m/s) do not enter, because nothing here has a clock.
- **The pass**: once, right after the sweep, the cleaner comes out of the lab. It is the only thing
  the recorder can record.

At each moment every rule whose condition holds offers its verbs, highest priority first and list
order breaking a tie. A verb claims a **channel**: TARGET the target, MOVE TOWARD, HOLD POSITION and
RETURN TO CRAFT the movement. The first claim on a channel wins and a loser is one trace line naming
the winner. So **priority** decides between a rule that holds the bot and one that sends it home.

| Control | What the resolver does with it |
| :--- | :--- |
| selector | NEAREST is the least distance from the bot, FARTHEST the most; a tie goes to the place listed first. |
| class | Places are on the site's map and always known; the drone is known only while it is within the sensor's 30 m. RESOURCE and CREW are absent. |
| distance comparison and metres | The subject's distance from the bot, compared exactly. Every comparison is read at every metre of the sweep, so `greater than 25 m` holds from 30 m down to 26 m and then lets go. |
| `holds Recording` comparison and count | The recordings the bot carries, 0 or 1. |
| TARGET | Takes the subject as the bot's target and keeps it until another TARGET wins (there is no RELEASE yet). A drone target is lost when the drone leaves sensor range. |
| the Evidence Collector, with no card | Works the target and never picks one. If the target is a place out of reach it walks the bot to the nearest place within 25 m of it; then it records. It records only an objective, and only when something passes it. |
| MOVE TOWARD | Walks to the subject; toward where it already stands it does nothing and leaves the channel free. Toward the drone it walks into its sight. |
| HOLD POSITION | The bot stands still and its fittings pause, for as long as its rule holds. |
| RETURN TO CRAFT | Walks home and ends the trip. |
| priority | As above: who wins a channel. |

**Spotted** is the one rule of the drone: at each metre of the sweep, after the bot has acted, the
drone sees the bot if it is within 20 m and the bot is not hidden. **Hidden** is standing at COVER and
still: not moving and no fitting running. So the preset, recording at the corner, is seen as the drone
comes within 20 m, and a rule that holds the bot still at the corner before then hides it. The
rule's number matters: `nearest hostile distance less than 25 m` holds at 24 m and hides the bot;
`less than 15 m` would wait for a drone that has already seen it at 20 m. That is the review's
warning time, `(our sense range − their sense range) / closing speed`, made something a player can
find by moving one number.

The walk still ends whatever the program is. Outside the sweep nothing moves but the bot, so a quiet
moment that changes nothing (no new target, no move, no hold begun or ended, no recording) ends the
walk, and a walk takes at most twelve moves (standing in for the trip's work span, and said in the
trace when it runs out).

### 4. The debrief, by instrument

The trace keeps its register (`Rule N · condition → verbs`, with the reading when the condition is
a distance) and adds what nothing on the canvas says: what the fitting did by itself, when the drone
was detected and when a hold let go. The preset's debrief now reads:

```text
Rule 1 · always → target nearest objective (Lab Door)
Evidence Collector closes on Lab Door: the bot walks to Corridor Corner.
Security Drone detected at 30 m.
Spotted by the Security Drone at 20 m, at Corridor Corner, while the Evidence Collector was recording. No rule fired on a hostile.
```

It says who saw the bot, from how far, where and doing what, and that nothing reacted, without
naming the answer. When a rule did fire on the drone and the bot was still seen, the last sentence is
left off and the trace above it already says when the hold began and let go. The headlines are
`Recording made`, `Spotted by the Security Drone: nothing recorded` and `Nothing recorded`.

### 5. The fix card: HOLD POSITION, not camouflage

```text
RULE 3  priority 0
IF    CONTACT  nearest hostile distance less than 25 m
THEN  HOLD POSITION
```

The owner's example was `IF NEAREST HOSTILE distance < X THEN SWITCH Static Camouflage ON FOR 10 s`.
It is not the fix, because **the Evidence Bot does not carry a camouflage fitting**: its loadout is
the Precision Manipulator, Basic Sensor Array, Power Core Mk1 and Evidence Collector, every socket
filled, and it is a locked, recipe-bound preset whose fittings are chosen to read COMPLETE. A card
naming a fitting the bot does not visibly carry would be a word that commands nothing. Making it
honest needs a fitting definition and art in the Loadouts mock, a socket emptied for it (which moves
the bot's budget and stats), and a `SWITCH … FOR` verb with a duration and a recharge the resolver
times, none of which this task may touch (no recipe, no kernel content). The general form needs no
fitting: holding still in the pillar's shadow hides the bot, which is the review's own second fix.

What the owner gives up: the camouflage card would also hide a bot in the open, so it travels to
sites with no cover, and it would teach loadout choice. What the owner gets: a fix that needs
nothing the bot lacks, and a lesson about distance against sight range that the camouflage card,
with its own threshold, would teach as well. If the owner wants the camouflage card, it is a
follow-on: a *Static Camouflage* fitting in the Loadouts mock and on the Evidence Bot's preset, the
`SWITCH` verb with `FOR` seconds, and a timed sweep for its ten seconds to be read against.

The card is one rule: **+ ADD NEW RULE**, CONTACT dropped on its `EVERY TICK`, HOLD POSITION dropped
in its empty body. Priority does not matter for it (the hold and the target are different
channels), so a rule added at the bottom at priority 0 works, and with the CONTACT block's defaults
nothing has to be typed. A HOLD POSITION dropped into rule 1 under an IF would also work. The hint,
offered from the second failure as before, says the card in full.

### 6. The preset

```text
RULE 1  priority 10   THEN  TARGET nearest objective
RULE 2  priority 50   IF SELF holds Recording at least 1  THEN  RETURN TO CRAFT
```

Two rules: what the bot is for, and when it comes home. The walk in through the alcove and on to the
corner goes, because the Evidence Collector walks the bot into reach of the door by itself, which
is the owner's "the job belongs to the equipment". The demo's fifth directive says so in its words.

### 7. What the change reaches

- **The checkpoint file** stores the program, so its shape changes and `DemoCheckpointFile.Version`
  goes from 2 to 3; a version-2 file is refused as any older save is. Kinds are written by name, so
  nothing stored them by number, and the withdrawn members are removed rather than kept as words
  that can be read and never authored. The checkpoints are re-recorded by the tool.
- **The animation** lays the bot out from the walk's steps, as before. A walk can now hold position
  and still be spotted (a hold that let go too early), so the alarm, when there is one, is the step
  anchored to the drone's watch, and a hold before it is drawn before it. A move's natural length is
  now 11 permille per metre walked, read from the metres each walk step carries (so the timeline
  needs no second copy of the corridor's map), where it was a flat 200 per move: the preset walks into reach in
  one move where it walked in two, and drawn at 200 it would have reached the corner twice as fast.
  At 11 it reaches the corner at 396 (it was 400), so the drone, the cleaner and the trip keep their
  timing.
- **The autopilot** makes the fix with three moves instead of one: press + ADD NEW RULE, drop CONTACT
  on the last `EVERY TICK`, drop HOLD POSITION into the empty body. Its hands learn to drop on any
  drop target and to take the last match, both through the same handlers as before. The added
  seconds are a press and two drops, inside the fix stretch's 2:45.
- **Words**: directives 5 and 7, the debrief hint, the rehearsal sheet, and the CLAUDE.md notes for
  the Programs mock, ShellModel and the rehearsal.

## Rejected

- **Keeping the old blocks and adding the new ones beside them.** Two vocabularies on one palette,
  one of which the review withdrew.
- **A per-tick site simulation in ShellModel** (positions every second, speeds, a sweep on a clock).
  It is the review's Stage 1, and the task forbids it here; the moments above honour every control
  without it.
- **Showing FOR seconds, RELEASE, EXCLUDE, MOVE AWAY FROM, `locks`, COUNT and the other readings.**
  Without a clock a duration is a lever that does nothing, and without a second bot `locks` and
  EXCLUDE have nothing to read. Each comes with the stage that can stand behind it.
- **A default of 15 m on CONTACT**, so the player has to learn the drone's sight. Truer to the lesson,
  but it costs the demo an edit of a number field mid-pitch and the autopilot a new hand; the debrief
  still teaches it to anyone who changes the number.
- **Named places as subjects** (`MOVE TOWARD Corridor Corner`). The review allows them and they bind
  a program to one site; with the classes there is nothing a place name says here that a class does
  not, so the dropdown is left out rather than offered.

## Left unverified

Godot is not available where this was built: the block layout with the new slots, the palette, the
debrief panel's longer lines and a full rehearsal run need the owner's eyes.
