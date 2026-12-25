# Mining Bots Run the Programs the Player Writes — Design

Date: 2026-12-20
Status: Approved by the owner, 2026-12-20. Built, 2026-12-21 (plan `docs/superpowers/plans/2026-12-20-mining-bot-programs.md`).
Changed 2026-12-23 by `2026-12-23-seeded-rock-field-design.md`: a field is no longer eight fixed rocks on one axis but grown
from a seed for each trip, bots cut what they can carry and share rocks instead of waiting for one another, and flights have
real thrust. It replaces Decisions 1, 3 and 4 here and the waiting lines of Decision 6. The rest stands.
Changed 2026-12-25 by `2026-12-25-bots-are-individuals-design.md`: a bot keeps its program, and a launch names bots and no programs. The
launch default of Decision 7 is now what a new bot starts on, a bay flies its bot's program, and a report says `M4-B3` where it said `BOT 1`.
Ticket: #96 (facility programs, stage 2). Follows `2026-12-18-facility-programs-design.md` ("the facility
programs spec"), whose language, editor and save rules this document extends to bots, and
`2026-12-12-space-mining-bot-design.md` ("the mining bot spec"), whose sorties it replaces at the Rift.

## Goal

An Extraction Bot at the Shallow Rift flies by a program the player can read, change and write. The program
chooses which rock the bot works. The kernel works out the whole trip from the site, the crew and the programs
they launched with, and the animation plays what the kernel worked out.

## Why

- **Bots are still outside the language.** Stage 1 gave factories, reactors and pads programs that run. A bot
  program written today changes nothing in a mission.
- **A second bot should be worth programming.** By default each miner goes for the nearest rock, so two miners
  crowd the same rock and one waits. A better program sends the second miner elsewhere, and the trip lands sooner.
  The gain is time; the cargo is the same.
- **The story's next step is better mining bots** (`docs/design/story.md` §3.6, item 1). The owner has asked for this
  now, ahead of #95, which that section had put first.

## Source material

- The owner, 2026-12-20: "By default, the mining bots will find and target the nearest rock. The improved will
  target nearest and if something else targets it it will try next one." The owner chose to **work out the whole
  trip up front** over stepping the site live in the kernel.
- The owner, 2026-12-20, on the review's questions: the improved program is **written by the player, as part of a
  tutorial in the campaign**, and not shipped. A slower two-bot trip in the demo is acceptable, and "we should stop as
  soon as we fill the craft cargo (not when we collect the last rock, we should have more rocks than we need)".
- #96: a bot's program is chosen at launch, for each bay, with a default for its type; one language, words first;
  a fitting works the target the program names and never picks one; a bot with no target rule does nothing;
  evidence missions stay pre-coded.
- `docs/reviews/2026-12-15-programming-conditions-and-actions-review.md`, *The owner's answers*: one axis, metres,
  a thruster miner at 10 m/s, `locks` counts other crew and its filter form (`with locks < n`), the job belongs to
  the equipment, a SIMULATE button that runs the same code.
- The code: `SiteWork`, `Resolver.WorkOf`, `SimulationEngine.Expeditions`, `MissionSorties`, `DemoTimelines.Rift`,
  `RockWear`, `PacedSortie`, `TripClock`, `LaunchComposer`, `FacilityProgram`, `RuleRunner`, `ProgramCheck`,
  `RuleText`, `ProgramScreen`, `ProgramTargets`, `WorldSave`.

## Non-goals

- **Evidence missions.** Still one uploaded mission, `MISSION IS UPLOADED`, no choice at launch. The day-behind
  site keeps its timed work.
- **Hostiles, integrity, camouflage, `FOR` durations, `EXCLUDE`, `RELEASE`, `MOVE TOWARD`, `HOLD POSITION`.** Each
  arrives with a site that needs it.
- **A SIMULATE button.** This design makes it cheap (the run is a pure function) and leaves it to its own ticket.
- **Recalling or reprogramming a bot in flight.** A trip is flown by the programs it left with.
- **A second axis, or the Mission Monitor to scale.** The monitor stays a reconstruction.
- **Fittings that change a bot's numbers.** Loadouts is still a mock. A bot's speed and cut time are its type's.
- **Save upgrading.** Version 9 saves are refused, as older ones are now.
- **A random field.** The Rift's rocks are fixed and scattered by hand, the same on every trip (the owner, 2026-12-20).
  Rocks placed anew per trip would need GDD §5.12's "no dice" amended, the rocks chosen and saved before the launch
  estimate, a trip length that varies, and a scene that draws rocks where each trip puts them. A later change.

## Anti-goals

- An animation that shows a different trip from the one the kernel flew.
- A bot that idles, waits or comes home empty without a line in the trip's report saying which rule, or which
  missing rule, is why.
- A trip that never ends, whatever the program.
- A random number anywhere in a trip.

## Approaches

| | What it is | Trade-off |
|---|---|---|
| A. Step the site live | The kernel moves each bot every tick and saves positions, targets and rocks | Something could later change a trip midway (a recall, a hostile). Much more saved state, and a save mid-trip must carry all of it |
| **B. Work out the whole trip up front (chosen)** | A pure function of the site, the crew and their programs gives every bot's moves, the trip's length and what lands. Only the programs are saved | Nothing can change a trip midway, which is also true today. SIMULATE becomes cheap later. Replaceable by A when recalls or hostiles need it |

The owner chose B. A third way, keeping the sortie formula and letting the program only decide whether two bots
share a rock, was dropped: every other edit to the program would be a lever that does nothing.

## The two programs

```
NEAREST ROCK  (built-in, the Extraction Bot's default)
RULE 1: RETURN
if this carries cargo
  return to craft
RULE 2: TARGET
if this has no target
  target = nearest rock

SPREAD OUT  (one a player can write)
RULE 1: RETURN
if this carries cargo
  return to craft
RULE 2: TARGET
if this has no target
  target = nearest rock with locks < 1
```

`locks` is how many **other** bots of the crew have that rock as their target.

## Decisions

### 1. The Rift is rocks on one axis

A sortie site's `sortie` (`load`, `ticks`) is replaced by a **field**: its rocks and how long a rock takes to cut.

```json
"field": {
  "rocks": [ { "distance": 60, "load": 2000000 },  { "distance": 85, "load": 2000000 },
             { "distance": 125, "load": 2000000 }, { "distance": 160, "load": 2000000 },
             { "distance": 205, "load": 2000000 }, { "distance": 215, "load": 2000000 },
             { "distance": 265, "load": 2000000 }, { "distance": 300, "load": 2000000 } ],
  "cutTicks": 16,
  "unloadTicks": 2,
  "workLimit": 600
}
```

- A rock is a distance from the craft in whole metres and a load in milli-units. Rocks are listed nearest first, and
  that order is each rock's number (Rock 1 is the nearest). Equal distances break by that order.
- A rock is one bot's load: cutting it gives the bot all of it, and the rock is gone.
- `cutTicks` is how long one bot takes to cut and collect a rock, `unloadTicks` how long it takes to hand the cargo
  over at the craft. `workLimit` is the longest the work may last (Decision 5).
- The site's `yields` stays, naming the item, and its quantity is the rocks' total. The loader checks they agree, so
  nothing reads two totals.
- **A field has more rock than the craft can carry**, as the owner asked: the trip ends when the craft's hold is full,
  not when the last rock is cut (Decision 4). The Rift's eight rocks are 16,000 kg.
- **The pad's `craftHold` goes from 10,000 kg to 8,000 kg** (Claude's call), so a full hold is the 8,000 kg a Rift trip
  lands today. 8,000 kg is the economy's measure (`docs/design/balance.md`): it pays for the evidence bot, and the
  demo's refining times are set by it. Keeping the hold at 10,000 kg would land a quarter more on every trip.
- A field has 1 to 8 rocks (`SiteWork.MaxSorties` stays the cap, as rocks), because the Rift's scene draws eight.
- The bot's **speed** is its item's: `extraction_bot` gains `"speed": 10000` (millimetres per tick, 10 m/s), required on
  a bot that goes to a field site. A flight of `d` metres takes `ceil(d × 1000 / speed)` ticks.

The shipped numbers keep the one-bot trip at **210 ticks**: a bot on the default cuts the four nearest rocks, at 60, 85,
125 and 160 m, which are flights of 6, 9, 13 and 16 ticks each way, and four sorties of `2 × flight + 16 + 2` are 160
ticks of work, as today's four of 40. The hold is then full. The four far rocks are there for programs that skip the
near ones, and for the scene.

### 2. What a bot's program says

> **Since 2026-12-21:** `target = nearest|farthest rock [with locks cmp n]` is replaced by a kind and its stages
> (`docs/superpowers/specs/2026-12-21-target-picker-design.md`): `target = rock`, then `where` filters and `sort by`
> keys. Nearest Rock is `target = rock / sort by distance low first`; what follows is the decision as it was taken.
>
> **Since 2026-12-21, later:** RETURN and TARGET are no longer kinds of rule, and RETURN is not read first
> (`docs/superpowers/specs/2026-12-21-named-rules-design.md`). A bot's rules run top to bottom once a cycle; `return to
> craft` drops the target and a target line below picks again, so Nearest Rock's Go home ends in `exit`. A held target
> still holds.

A bot's program is a `FacilityProgram`-shaped list of rules **for a bot type**, in the same tree, text, runner, check
and editor as a facility's. Its rule kinds are **TARGET** and **RETURN**. Every rule is read every tick of the work,
RETURN rules first; within a kind the first action reached wins, as for facilities.

| Condition | True when |
|---|---|
| `this has no target` | the bot has no rock as its target |
| `this carries cargo` | the bot holds a cut rock's load |
| `this is at the craft` | the bot is docked |

| Action | Kind | Meaning |
|---|---|---|
| `target = nearest rock` | TARGET | the rock not yet cut that is nearest the bot now |
| `target = farthest rock` | TARGET | the one farthest from it |
| `target = <selector> rock with locks <compare> <n>` | TARGET | the same, among rocks whose `locks` compare true |
| `return to craft` | RETURN | fly home, and unload if carrying cargo; the bot's target is dropped |

- **A target is kept until its rock is gone**, or a RETURN action drops it. A bot flies to its target, cuts it if no
  other bot is cutting it, and otherwise waits beside it (Decision 3). The fitting does the cutting; no line says
  "cut", as the owner decided.
- **A bot with no target and nothing to return for does nothing** that tick, and the report says why (Decision 6).
- **A cut or an unload, once begun, always finishes** (Claude's call). A bot that is cutting or unloading reads no
  rules until it is done, so no rock is ever half cut and the run keeps no partial state.
- **A TARGET action that finds no rock is still the action reached** (Claude's call). The bot has no target that
  tick, and reading does not go on to the lines below, exactly as a facility's `job =` for something it cannot make
  stops there. One language means one rule for this. So `target = nearest rock with locks < 1` with every rock taken
  leaves the bot waiting for a rock to come free, which is the owner's "try the next one" read literally. A player who
  wants a fallback writes it as a condition above the action, when a condition for it exists.
- Nothing is typed but a program's name. Numbers are bounded: `n` is 0 to 8.

A program is for one bot type. This stage has one: the Extraction Bot. A bot type has programs when some site it
goes to is a field site; the Evidence Bot therefore has none and keeps its uploaded mission.

### 3. How a trip is worked out

`SiteRun.Of(site, dock, crew)` (name the builder's) is a pure function, in the register of `SiteWork.Of`. The crew is
each bay's bot type and program, in bay order. It steps the work one tick at a time, from the craft's arrival:

1. Every bot, **in bay order**, reads its program against the field as the bots before it have left it this tick.
   So bay 1 chooses first, and bay 2 sees bay 1's new target when it counts `locks`.
2. Every bot then acts: flies one tick toward its target or the craft, cuts, unloads, or waits.
3. **One bot cuts a rock at a time.** The first to arrive cuts it; a tie goes to the lower bay. Another bot whose
   target it is waits beside it. When the rock is gone, the waiting bot has no target, and its program chooses again
   from where it is.
4. **When the hold is full (Decision 4), or no rock is left, the craft recalls its bots**: each bot still in the field
   flies home with what it carries and unloads. This is the craft's rule, not a program's. A full hold is the
   ordinary end of a trip (the owner). It is also what brings home a bot whose rock another bot has just taken.
5. **The work ends** when every bot is at the craft and none will leave again: after a recall, or when the programs
   choose nothing more. Or at `workLimit` (Decision 5).

It returns the work's length in ticks, what lands, each bot's moves (for the animation) and the report's lines. It
draws no random number and reads no clock, so the same site, crew and programs always give the same trip.

The kernel asks it at the move into Working for the phase's length, and at the landing for what lands. It is never
saved; only its inputs are (Decision 7).

With the shipped numbers, by hand: two bots on Nearest Rock work about 102 ticks (a trip of about 152), and on
Spread Out about 86 (about 136). One bot works 160 on either (210), as today. Two bots today work 80 (130). On
Nearest Rock the last 8 ticks are bay 1 flying home empty: it was heading for the rock bay 2 cut to fill the hold.
The builder's tests fix the exact numbers.

### 4. A full hold ends the trip

What lands is never more than the pad's `craftHold`, and reaching it is how a trip ends. The hold counts as full when
what is aboard, what bots carry and what is being cut reach it. A bot starts a cut only while the craft has room for
the rock's load beside those; otherwise the rock counts as gone for it. The launch's room check
keeps asking for the most that could land, `min(rocks' total, craftHold)`, which is never less than a run lands, so
the room held for a return stays enough.

### 5. A trip always ends

At `workLimit` ticks of work the craft recalls its bots: each flies home with what it carries, which lands. The report
says `RECALLED AT THE WORK LIMIT`. With the Rift's 600 a bot whose program never returns comes home after ten
minutes instead of never.

### 6. Every reason is said

The run keeps a short report, one line per thing a player would ask about, in the trace register the evidence
mission used. Exact words are the builder's:

| Case | It says |
|---|---|
| A bot never left | `BOT 2 NEVER LEFT: NO RULE GAVE IT A TARGET` |
| A bot waited | `BOT 2 WAITED 16 S AT ROCK 1: BOT 1 WAS CUTTING IT` |
| A bot sat in the field full | `BOT 1 HELD CARGO 40 S: NO RULE RETURNS IT` |
| The hold came home short, with rocks left | `4,000 KG SHORT: NO BOT TARGETED ROCKS 5 TO 8` |
| The hold filled | `THE HOLD IS FULL` |
| The work limit | `RECALLED AT THE WORK LIMIT` |

The Missions panel shows the trip's report once it has landed. Where it sits on the panel is the builder's.

### 7. Choosing a program, and what a trip keeps

- **The launch screen** shows each filled bay's program under the bot, as a picker of the programs for that bot type.
  A bay starts on the type's **launch default**. An evidence bay shows `MISSION IS UPLOADED` and no picker, as now.
  Changing a bay's program changes the trip estimate at once, since the estimate is the same run.
- **The launch default** is set on the Programs screen, where a facility's program is set: the bot type is a target,
  and its button reads **LAUNCH DEFAULT** where a facility's reads RUN ON. It starts as the type's first built-in.
- **`LaunchExpedition` gains each bay's program id**, in bay order. The kernel refuses a program that is not for the
  bay's bot type, or that does not exist, before it changes anything.
- **A mission saves each bay's program whole**, rules and all, beside its manifest. A trip is flown by what it left
  with: an edit, an APPLY, a rename or a delete after the launch changes nothing in flight, and a deleted program's
  trip still lands. This is a copy of a definition in state, which the data model normally forbids. It is allowed
  here because the copy is the record of what was launched, as a manifest is, and nothing in the catalog can answer
  it once the original is edited.
- **The launch default is saved** with the world (a bot type to a program id), and a saved one naming a lost program
  is reported as drift, as a facility's is.
- Saves move to **version 10**; version 9 is refused, with no upgrader. The demo's checkpoints are re-recorded.

### 8. The Programs screen

- Under BOTS: **Extraction Bot**, with the facilities' editor (clone, rename, delete, APPLY, REVERT, undo), the
  programs for the type, and `+ NEW PROGRAM`, which starts with an empty TARGET rule and the RETURN rule
  `if this carries cargo / return to craft`. Its RUN BY reads `LAUNCH DEFAULT` for the default and the bays of trips
  away for others, or nothing.
- **Evidence Bot** stays as it is: `UPLOADED`, nothing to edit.
- The palette offers only the bot words to a bot program, and only a rule's own kind's actions, as for facilities.

### 9. The animation plays the run

- The Rift's timeline is laid out from the run's moves, one lane per bot, in permille of the work. A wait is drawn as
  the bot holding at its stand-off, facing the rock. Rounds, `RoundStart` and `SortiesIn` go.
- **Rock k of the field is the scene's `rock_k`.** The sidecar's rocks are already numbered nearest the dock first.
  The scene is not to scale; a flight's drawn length is the run's ticks, not the drawing's distance.
- A rock's wear follows the run: it splits and shards while it is cut and is gone when its cut ends, whichever bot
  cut it and when.
- The header counts rocks and cargo landed so far (`ON SITE · 2/4 ROCKS · 4,000/8,000`), read from the run at the
  same permille the lanes use, so the count and the drawing change on the same frame.
- Outside the demo a trip is paced in real time today (`PacedSortie`, a round looped once for the crew). That pacing
  assumed every lane on the same step. It is redone from the run's moves, or dropped for the run's own timing,
  whichever the builder finds keeps the feed calm; the owner sees the result.

### 10. The campaign teaches Spread Out

The improved program is not shipped. The player writes it in a lesson, built as the pad's lesson is
(`2026-12-20-first-program-lesson-design.md`: a directive whose steps tick from the snapshot, each with its hint under
it in the tracker). *(Placement and words are Claude's proposal.)*

- **When.** A directive after `reply`, opening once the two-bot trip from "While Mara checks" has landed, so the player
  has just watched bay 2 wait at the first rock. It is the first step of the month before the first hearing
  (`docs/design/story.md` §3.6, item 1), so the publisher's demo, which ends at Mara's reply, does not reach it.
- **Words**, to go into `docs/design/story.md` first and be copied from there:

  **Teach the miners to share the field**

  > The second miner sat at the first rock while the first one cut it. They both go for the nearest rock. One should
  > look for a rock nobody has taken.

  | Step | Ticks when | Hint under the step |
  |---|---|---|
  | The Extraction Bot launches with a program of yours | its launch default is a program the player wrote | On Programs, pick Extraction Bot under BOTS and change a block: that makes your copy. |
  | It skips a rock another bot has taken | that program's TARGET action has a `locks` filter that is true only at 0 | Change `target = nearest rock` to `nearest rock with locks < 1`, then press APPLY. |
  | Two miners fly it | a trip of two Extraction Bots, both on that program, has landed | LAUNCH with two bots. The bays start on your program. |

- **The payoff** is the report: the first trip says `BOT 2 WAITED 16 S AT ROCK 1: BOT 1 WAS CUTTING IT`, the next one
  has no wait and lands sooner.
- The rehearsal's autopilot does not play it, since the demo has ended. A playthrough test does.

## What changes for the demo

- The demo's Rift beat launches **two bots on the default**. Its trip goes from 130 ticks to about 152, and the
  second bot is seen waiting at the first rock. The beat's timing, the checkpoints and the rehearsal's measured
  stretches move with it.
- Nothing in the publisher's demo asks the player to write a bot program: the lesson (Decision 10) comes after Mara's
  reply, where the demo ends.

## Documents

- GDD §5.8: bots run programs too, chosen at launch for each bay; the glossary gains Target and Locks.
- `2026-12-18-facility-programs-design.md` and `2026-12-12-space-mining-bot-design.md` get a note at the parts this
  replaces (stage 2; sorties).
- `dimenship/content/CLAUDE.md` (fields), `src/Dimenship.Core/CLAUDE.md`, `src/Dimenship.ShellModel/CLAUDE.md`, and the
  launch, missions and programs notes follow the code.

## How we know it works

1. One bot, either built-in program, works the Rift in 160 ticks and lands 8,000 kg, as today.
2. Two bots on Nearest Rock: bay 2 waits at Rock 1, and the report says so. Two on Spread Out: no wait, and the work
   is shorter. Both land 8,000 kg, a full hold, and leave rocks behind.
3. A program with no TARGET rule: no bot leaves, nothing lands, the trip ends, and the report names the missing rule.
4. A program with no RETURN rule: the trip ends at the work limit and what the bots carry lands.
5. A small hold: no more than `craftHold` lands, whatever the crew.
6. Editing, renaming or deleting a program after a launch changes nothing about that trip.
7. A world saved mid-trip and loaded finishes byte for byte as one never saved. A version 9 save is refused.
8. The launch screen's estimate equals the trip flown, for every program in every bay.
9. The animation's lanes end each bot at its dock and visit only rocks the run cut, and the header's count matches.
10. The demo plays to its end; its checkpoints load.
11. The campaign's lesson ticks each step from the snapshot, and a playthrough writes Spread Out and flies it.

Long runs (random play, the full replay set, an export and a rehearsal) only when the owner says so.

## Left to the builder

- Names of types, files, commands and JSON words; how a program's `for` names a bot type beside a facility type.
- Where the report sits on the Missions panel; exact wording of every line.
- How a launch default is held in state, and the editor's layout for a bot target.
- Whether the run is cached per mission or worked out again when asked; it must give the same answer either way.
- Pacing outside the demo (Decision 9, last point).
