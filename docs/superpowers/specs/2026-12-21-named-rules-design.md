# A Program Is Named Rules, Run in Order, With Stop — Design

Date: 2026-12-21
Status: Draft.
Replaces the rule kinds of `2026-12-18-facility-programs-design.md` ("the facility programs spec", Decision 1) and of
`2026-12-20-mining-bot-programs-design.md` ("the mining bot programs spec", Decision 2), for facilities and bots at
once. Changes one sentence of `2026-12-21-target-picker-design.md` ("the target picker spec"): a pick that finds
nothing no longer ends the reading.

## Goal

A program is **an ordered list of rules the player names**. Every cycle the engine reads them top to bottom; each action
takes effect where it is reached, and the lines below read what it did; a new `stop` ends the reading. A rule has no
kind: what it decides is said by the actions in it.

```
GO HOME    IF this carries cargo
             RETURN to craft
FIND       IF this has no target
             TARGET = rock
               SORT BY distance low first
GIVE UP    IF this has no target
             RETURN to craft
             STOP
```

## Why

- **The kind is redundant** (the owner). Every action already says which question it answers (`ProgramCheck.RuleOf`):
  `job =` sets the job, `load` loads for it, `target =` picks a target, `return` sends a bot home. A heading that repeats
  it is one more thing to get wrong, and the editor has to police it (`This belongs in a JOB rule.`).
- **A fixed order of kinds hides what the program can say.** A bot's RETURN rules are always read before its TARGET
  rules, so "if the pick found nothing, go home" cannot be written: `no target` in a RETURN rule means "nothing held
  yet", and the pick's result is visible only next cycle. Today a bot whose pick matches nothing waits at the craft
  (`NO ROCK MATCHED`). With rules read in the player's order, GIVE UP above is that program.
- **Names split a program into readable pieces** (the owner): "this is achievable with an if statement, but might help
  split rules". A rule called HEAD HOME EARLY can be read, moved and talked about as one piece.
- **One model for both** (the owner): "if we do both at once we may end up with a simpler common design". A room's call
  is already "choose a job, then load for it", in that order (`RoomCall.Decide`); that is a program read top to bottom.

## Source material

- The owner, 2026-12-21, in conversation:
  - "Why do we need to specify what kind of rule is it?" — "It's also almost redundant for facilities."
  - "We could add untyped rules, name it and also have a keyword to stop processing rules on this cycle."
  - "With a stop we could make the bot return to craft if target is null after the rule targeting. Like 'return' and
    'stop', while if the target is present, we could have a 3rd rule."
  - "We should leave fly and gather as the bot equipment functions." The third rule's example, "if distance to the
    target > distance to the craft and cargo > 80%, still return", is "not necessarily now, but in general".
  - Both bots and facilities, at once. Approach A of three (below).
- The code: `ProgramRule(RuleKind Kind, Body)`, `RuleKind`, `RuleRunner.Run(program, kind, readings)`,
  `ProgramCheck.Rules/RuleOf/Fits`, `RoomCall.Decide` and `Unloads`, `SiteRun.Read`, `ProgramJson` (`"rule": "job"`),
  `RuleText.Word`, `ProgramEditor.New/AddRule/AddElseIf`, `ProgramBlocks` (`ProgramBlock.Kind`), `FacilityEditor.AddRules`
  (`+ ADD JOB RULE`), `PublisherDemo` (`+ ADD UNLOAD RULE` in two hints), `DemoPlaythrough` (`AddRule(RuleKind.Unload)`).

## Non-goals

- **New readings.** Distance to the target, distance to the craft and cargo as a percentage belong with #97's field and
  partial loads. HEAD HOME EARLY is the example that shows why names help, not something this builds.
- **Flying, cutting and unloading as program lines.** They stay the bot's equipment (the owner).
- **Naming the deciding rule in reports.** A run note or a room's refusal could say `GIVE UP SENT IT HOME`; that is a
  later step, and this design only keeps it possible (a rule's name is stable and unique in its program).
- **Jumps, calls or loops between rules.** A rule is read once per cycle, in its place.

## Anti-goals

- **Any shipped program behaving differently.** Nearest Rock, Basic, Full Load and Basic Reactor are rewritten as named
  rules and must play exactly as they do today: the replay reports and the demo's checkpoints change only in their save
  version and the programs' text.
- **A program that half-reads an old file.** A program written with `"rule": "job"` is refused, by path, never read as a
  rule named "job".
- **An unconditional line that thrashes.** `target = rock / sort by distance high first` with no `if` must still keep its
  rock rather than pick again on each arrival (the mining bot programs spec, Decision 2).

## Approaches

- **A. Named rules, run in order, with `stop`** *(chosen by the owner)*. A program is a list of rules, each a name and
  the body of steps it has today. Keeps today's tree, editor, paths and drag targets; only the heading changes from a
  fixed kind to a name the player writes.
- **B. One flat list of steps, names as label lines.** The simplest data, but the rule stops being a unit to drag,
  collapse or name in a report, which is what the owner wants names for.
- **C. Keep the kinds, free their order, add names and `stop`.** The smallest change, and it keeps the redundancy the
  owner pointed at: a kind would still decide which actions a rule takes.

## Decisions

### 1. A program is a list of named rules

- `ProgramRule(string Name, IReadOnlyList<RuleStep> Body)`. `RuleKind` is removed with every use of it.
- A name is 1 to 24 characters after trimming, letters, digits, spaces and `- ' . , ! ?`, and unique in its program
  ignoring case. *(My call: short enough for the canvas's heading, plain enough to print in a report later, and unique so
  a report or the editor can point at one.)* The text shows it as written, in capitals, as headings are today.
- At most `MostRules` (10) rules, and every other limit (`MostSteps`, `MostDepth`, `MostStages`) unchanged.
- An empty rule is refused, as today (`This rule is empty.`). A program with no rules is allowed, as today.

### 2. A cycle reads every rule, top to bottom

- **A cycle** is the moment the engine asks today, unchanged: an empty room's call (`RoomCall.Decide`, also when only
  forecast), a launch pad's unload question each tick (`RoomCall.Unloads`), and a bot's decision point (`SiteRun.Read`,
  after the engine's own recall, which still overrides any program).
- The runner walks the rules in order, and within a rule its steps as today: an `if` reads its condition and walks
  `then` or `else`; a branch taken is never left for its `else`.
- **An action takes effect where it is reached**, and the conditions below read the new state: after `target =` picks a
  rock, `this has no target` is false; after `job =` sets a job, `this has no job` is false and `job needs material`
  reads that job.
- The runner no longer returns one step. It is given the cycle (`IProgramCycle`: the readings, plus `Do(action)` that
  applies an action and says whether it decided something) and reads until the end or a `stop`. A room's cycle applies
  to the decision it is working out, never to the world, so a forecast still changes nothing.

### 3. Each decision is made once a cycle; the first action that makes it wins

The decisions are the ones there are today:

| Program for | Decision | Its actions |
| :--- | :--- | :--- |
| factory, reactor | the job | `job = product, size`, `job = next ordered work, size` |
| factory, reactor | the load | `load item for job`, `load what job needs` |
| launch pad | unloading | `unload this` |
| bot | where to go | `target = kind / stages`, `return to craft` |

- **The first action that makes a decision wins.** A later action for a decision already made this cycle changes
  nothing and is passed over. *(My call: it keeps today's "the first action reached wins", so priorities are written
  first and fallbacks below, and the shipped programs mean what they mean now. The alternative, "the last action wins",
  would turn every shipped program's order upside down and make a fallback overwrite the choice above it.)*
- **An action that comes to nothing makes no decision, and the reading goes on**:
  - `target =` whose stages leave nothing. This is the one change in meaning the owner asked for: the line below can
    send the bot home (GIVE UP). The target picker spec said the reading stopped here; it no longer does.
  - `target =` while the bot holds a target: the target is kept (mining bot programs spec, Decision 2), which is how an
    unconditional pick still does not thrash, and nothing is decided.
  - `job = next ordered work` with no ordered work, and `job = product, up to need` while nothing is needed.
  - `load …` before any job is chosen this cycle.
- `return to craft` decides "go home" and drops a held target, as today.
- Where several decisions are made in one cycle, the engine uses them as it does today: a room calls the job with the
  load chosen for it; a bot goes home if it decided to, else to the target it holds.
- The facts that ask about the job (`job needs material`, `job is ordered work`, `stock for job`) read the job chosen
  this cycle, and are false while none is. `stock for job` read with no job adds nothing to what the room says it lacks.

### 4. `stop`

- `stop` is a step: an action of every program, at any depth, that ends the cycle. Decisions made before it stand;
  nothing below it, in its rule or any later one, is read.
- It is how a rule holds a program back without wrapping every other line in an `else`:
  `FULL  IF storage is more than 90% full / STOP` keeps a room from choosing a job; GIVE UP's `STOP` keeps any rule
  below from picking again.
- A step after a `stop` in the same list can never be read and is refused: `Nothing after a stop is read.` So is every
  rule after one whose body holds a `stop` outside any `if`, at that rule. *(My call: it is dead code the player cannot
  see is dead.)*
- **A room held by a `stop` calls nothing.** A cycle that reaches a `stop` before it has both a job and a load ends
  with no call, no waiting job and no need, whether or not it chose a job, and the room reads a new wait,
  `HELD BY STOP`, which is not stuck: the program releases it when its condition changes. *(My call: the player wrote `stop` to hold the room, as FULL does. Today's
  NO LOAD RULE would say something untrue, count as stuck, and keep its inputs being made for a job the program held
  back.)* A job reached with no load and no `stop` is today's NO LOAD RULE, unchanged.
- The scans that ask whether a program has a line at all, ignoring conditions (`RoomCall.Answers`,
  `FacilityProgram.TakesOrderedWork`, `RuleText.LineOfJob`), stay as they are. With unreachable lines refused, a `stop`
  is a condition's like any other, and those scans already ignore conditions. *(My call.)*

### 5. What the check refuses

`ProgramCheck` judges by the program's type, not a rule's kind:

- An action not of the type's (`job =` in a bot's program): `A bot's program does not set a job.`, worded per action.
- A condition not of the type's, as `Fits` does now per type: a bot's facts only in a bot's program; a pad's
  `stock` and `storage fill` only; a room everything but a bot's facts.
- A name that is empty, too long, of other characters, or taken: at `rules[i].name`.
- A step after a `stop`, as above. Everything else it refuses today, it still refuses.

A condition about the job written above every `job =` is allowed: it reads false, which the text makes plain. *(My
call: refusing it would need the check to follow every path, and a player who writes it sees it never fire.)*

### 6. What the bot does

- The cycle is `SiteRun.Read`'s, after `Targetable` drops a rock that is gone. The engine's recall (work limit, full
  hold, field cleared) still comes first and overrides the program.
- `KeptAtCraft`'s note `A RETURN RULE KEPT IT AT THE CRAFT` becomes `RETURN TO CRAFT KEPT IT AT THE CRAFT`;
  `NO RULE GAVE IT A TARGET` and `NO RULE RETURNS IT` stand, since a rule is still the player's word for a piece of
  program.
- A bot that a `return to craft` sends home is attributed to the return, whatever came before it: a bot GIVE UP keeps
  at the craft reads `RETURN TO CRAFT KEPT IT AT THE CRAFT`, and one it brings home from a rock gets no "waits at rock"
  note, since it did not wait. `NoMatch` is noted only for a cycle that ends with nothing decided. *(My call.)*

### 7. Text, JSON and save

- `RuleText` prints a rule's name where it printed `JOB`; `stop` prints as `STOP`.
- JSON: `{ "name": "Find", "body": [ … ] }`, and `stop` as `{ "stop": "here" }`. `"rule"` is no longer a field, so a
  file that still says `"rule": "job"` is refused by the strict reader at that path.
- Saves are **version 12**: a player's program is saved whole, and a version 11 program has kinds. Refused by version
  before anything else is read, as `WorldSave.Read` now does.
- `ProgramPath` is unchanged (`rules[i].body[j]…`); `rules[i]` gains `name` as a field for faults.

### 8. The shipped programs

Rewritten as named rules, each the old rule with the name of what it does, in the order they are read today:

| Program | Rules |
| :--- | :--- |
| Basic, Full Load | CHOOSE A JOB (the old JOB rule), LOAD FOR IT (the old LOAD rule) |
| Basic Reactor | CHOOSE A JOB, LOAD FOR IT |
| Empty (pad) | none |
| Nearest Rock | GO HOME (the old RETURN rule), FIND (the old TARGET rule) |

Every shipped `job =` and `target =` already stands under an `if` that keeps it from coming to nothing, so the change in
§3 leaves them as they are. The replay diff across this change (`tools/replay-diff.sh --base-content --ignore-hash
master`, run once with the owner's yes) must report no other difference.

### 9. The editor

- `+ ADD RULE` adds a rule named `RULE n` (the first number free) with an empty body, at the end. It replaces one button
  per kind.
- A rule's name is changed by `RenameRule(index, name)`, refused for a name §1 refuses, and undone like any edit. On the
  canvas the heading is the name; pressing it opens a line edit in place.
- The palette offers every block of the type to every rule, and `STOP` to every type. The editor no longer refuses a
  drop by kind; `CanInsert` and `CanMove` still refuse a stage outside `stages`, a step inside them, and a drop after a
  `stop`.
- A new program: a room's starts with CHOOSE A JOB (empty) and LOAD FOR IT (`load what job needs`); a bot's with GO HOME
  (`if this carries cargo / return to craft`) and FIND (empty); a pad's with UNLOAD (empty). The reasons in
  `ProgramEditor.New` stand.
- `AddElseIf` starts an `else if` with the type's first question, since a rule no longer has a kind to choose it from.

### 10. The campaign

- `OwnProgramHint` becomes "Press PROGRAM: EMPTY on the pad, then + ADD RULE." and `UnloadHint` "Drag the UNLOAD this
  block into the rule (+ ADD RULE makes one), then press APPLY." `DemoPlaythrough` adds a rule with `AddRule()`.
- No lesson changes in what it asks. The checkpoints are re-recorded and change only in their save version and the
  programs' text.

## Documents

- The GDD's §5.8 glossary: a rule is named, read in order, `stop` ends a cycle; RULE KIND removed.
- The facility programs spec at Decision 1, the mining bot programs spec at Decision 2 and the target picker spec at
  its "a TARGET action that finds nothing stops reading": a note pointing here, the decision kept as it was taken.
- `src/Dimenship.Core/CLAUDE.md` (programs, the runner, save version 12), `dimenship/content/CLAUDE.md` (the program
  JSON), `src/Dimenship.ShellModel/CLAUDE.md` and `dimenship/scripts/ui/focus/programs/CLAUDE.md` (the editor), the root
  `CLAUDE.md` (save version).

## How we know it works

- The runner: GIVE UP sends home a bot whose pick found nothing, in the same cycle; a held target is kept under an
  unconditional pick; the first `job =` wins over a later one; `stop` leaves the later rules unread and the decisions
  above it standing; `job needs material` reads a job set above it; a load above every job decides nothing.
- The check: an action or a condition of another type, a bad or taken name, and a step after `stop`, each refused at its
  path; a JSON `"rule"` refused.
- The site run: a field with more bots than rocks, run by a FIND that keeps only free rocks (`where locks < 1`, the
  DIRECTIVE 8 program) and GIVE UP below it, sends the bot that finds no free rock home in the same cycle, rather than
  waiting, and its note says a return kept it at the craft. Nearest Rock alone (a sort, no filter) still finds a taken
  rock, as today.
- The room: a conditional `stop` between CHOOSE A JOB and LOAD FOR IT holds the room as `HELD BY STOP`, with no
  waiting job and no need; the same program with the condition false calls as today.
- The editor: ADD RULE names the rule; RenameRule refuses a taken name and undoes; any block lands in any rule.
- The shipped programs: every suite green with the rewritten content; the replay diff identical but for the hash; the
  checkpoints re-recorded with only the version and the programs' text changed.

## Left to the builder

- Where `IProgramCycle` lives and how a room's and a bot's cycles are split from `RoomCall` and `SiteRun`.
- The wording of each "does not …" refusal in §5.
- `RandomPlayer` (the Core suite's independent player) is rebuilt on the new runner and writes named rules in today's
  shapes. Widening what it writes (`stop`, any order, fallbacks) is a later step: it may reopen known stall seeds, and
  its long runs need the owner's yes.
- The Godot line edit for a rule's name, and where `+ ADD RULE` stands.
