# A Program Is Named Rules, Run in Order, With Exit — Design

Date: 2026-12-21
Status: Built.
Replaces the rule kinds of `2026-12-18-facility-programs-design.md` ("the facility programs spec", Decision 1) and of
`2026-12-20-mining-bot-programs-design.md` ("the mining bot programs spec", Decision 2), for facilities and bots at
once. Changes one sentence of `2026-12-21-target-picker-design.md` ("the target picker spec"): a pick that finds
nothing no longer ends the reading.

## Goal

A program is **an ordered list of rules the player names**. Every cycle the engine runs them top to bottom like
statements: each action takes effect where it is reached, the lines below read what it did, and a later line that sets
the same thing again overwrites it. A new `exit` ends the run for this cycle. A rule has no kind: what it sets is said by
the actions in it.

```
GO HOME    IF this carries cargo
             RETURN to craft
             EXIT
FIND       IF this has no target
             TARGET = rock
               SORT BY distance low first
GIVE UP    IF this has no target
             RETURN to craft
```

## Why

- **The kind is redundant** (the owner). Every action already says what it sets (`ProgramCheck.RuleOf`): `job =` sets
  the job, `load` the load, `target =` the target, `return` sends a bot home. A heading that repeats it is one more thing
  to get wrong, and the editor has to police it (`This belongs in a JOB rule.`).
- **A fixed order of kinds hides what the program can say.** A bot's RETURN rules are always read before its TARGET
  rules, so "if the pick found nothing, go home" cannot be written: `no target` in a RETURN rule means "nothing held
  yet", and the pick's result is visible only next cycle. Today a bot whose pick matches nothing waits at the craft
  (`NO ROCK MATCHED`). With rules run in the player's order, GIVE UP above is that program.
- **Names split a program into readable pieces** (the owner): "this is achievable with an if statement, but might help
  split rules". A rule called HEAD HOME EARLY can be read, moved and talked about as one piece.
- **One model for both** (the owner): "if we do both at once we may end up with a simpler common design". A room's call
  is already "choose a job, then load for it", in that order (`RoomCall.Decide`); that is a program run top to bottom.

## Source material

- The owner, 2026-12-21, in conversation:
  - "Why do we need to specify what kind of rule is it?" — "It's also almost redundant for facilities."
  - "We could add untyped rules, name it and also have a keyword to stop processing rules on this cycle."
  - "With a stop we could make the bot return to craft if target is null after the rule targeting. Like 'return' and
    'stop', while if the target is present, we could have a 3rd rule."
  - "We should leave fly and gather as the bot equipment functions." The third rule's example, "if distance to the
    target > distance to the craft and cargo > 80%, still return", is "not necessarily now, but in general".
  - Both bots and facilities, at once. Approach A of three (below).
  - "If target object disappears (destroyed, mined), target becomes null."
  - Corrections to the first draft: "Stop — stops from running the rest of the program, call it exit if it makes more
    sense; if it's already started the job, the job continues." "Not sure about top row priority, top row just executes
    first. If next row reassigns something, this happens." "Target holds, it will resolve a lot of issues."
- The code: `ProgramRule(RuleKind Kind, Body)`, `RuleKind`, `RuleRunner.Run(program, kind, readings)`,
  `ProgramCheck.Rules/RuleOf/Fits`, `RoomCall.Decide` and `Unloads`, `SiteRun.Read`, `ProgramJson` (`"rule": "job"`),
  `RuleText.Word`, `ProgramEditor.New/AddRule/AddElseIf`, `ProgramBlocks` (`ProgramBlock.Kind`), `FacilityEditor.AddRules`
  (`+ ADD JOB RULE`), `PublisherDemo` (`+ ADD UNLOAD RULE` in two hints), `DemoPlaythrough` (`AddRule(RuleKind.Unload)`).

## Non-goals

- **New readings.** Distance to the target, distance to the craft and cargo as a percentage belong with #97's field and
  partial loads. HEAD HOME EARLY is the example that shows why names help, not something this builds.
- **Flying, cutting and unloading as program lines.** They stay the bot's equipment (the owner).
- **Naming the deciding rule in reports.** A run note or a room's wait could say `GIVE UP SENT IT HOME`; that is a later
  step, and this design only keeps it possible (a rule's name is stable and unique in its program).
- **Jumps, calls or loops between rules.** A rule is run once per cycle, in its place.

## Anti-goals

- **Any shipped program behaving differently.** Nearest Rock, Basic, Full Load and Basic Reactor are rewritten as named
  rules and must play exactly as they do today: the replay reports and the demo's checkpoints change only in their save
  version and the programs' text.
- **A program that half-reads an old file.** A program written with `"rule": "job"` is refused, by path, never read as a
  rule named "job".
- **An unconditional pick that thrashes.** `target = rock / sort by distance high first` with no `if` must keep the rock
  it flew to rather than pick again on arrival (the mining bot programs spec, Decision 2).
- **`exit` interrupting work.** It ends the program's run, never a job in progress, a flight or a cut.

## Approaches

- **A. Named rules, run in order, with `exit`** *(chosen by the owner)*. A program is a list of rules, each a name and
  the body of steps it has today. Keeps today's tree, editor, paths and drag targets; only the heading changes from a
  fixed kind to a name the player writes.
- **B. One flat list of steps, names as label lines.** The simplest data, but the rule stops being a unit to drag,
  collapse or name in a report, which is what the owner wants names for.
- **C. Keep the kinds, free their order, add names and `exit`.** The smallest change, and it keeps the redundancy the
  owner pointed at: a kind would still decide which actions a rule takes.

## Decisions

### 1. A program is a list of named rules

- `ProgramRule(string Name, IReadOnlyList<RuleStep> Body)`. `RuleKind` is removed with every use of it.
- A name is 1 to 24 characters after trimming, letters, digits, spaces and `- ' . , ! ?`, and unique in its program
  ignoring case. *(My call: short enough for the canvas's heading, plain enough to print in a report later, and unique so
  a report or the editor can point at one.)* The heading prints it in capitals.
- At most `MostRules` (10) rules, and every other limit (`MostSteps`, `MostDepth`, `MostStages`) unchanged.
- An empty rule is refused, as today (`This rule is empty.`). A program with no rules is allowed, as today.

### 2. A cycle runs every rule, top to bottom

- **A cycle** is the moment the engine asks today, unchanged: an empty room's call (`RoomCall.Decide`, also when only
  forecast), a launch pad's unload question each tick (`RoomCall.Unloads`), and a bot's decision point (`SiteRun.Read`,
  between flights and cuts, after the engine's own recall, which still overrides any program). A room with work in
  progress and a bot flying or cutting do not run their programs, so nothing a program says interrupts them.
- The runner walks the rules in order, and within a rule its steps as today: an `if` reads its condition and walks
  `then` or `else`; a branch taken is never left for its `else`.
- **An action takes effect where it is reached**, and the conditions below read the new state: after `target =` picks a
  rock, `this has no target` is false; after `job =` sets a job, `this has no job` is false and `job needs material`
  reads that job.
- The runner no longer returns one step. It is given the cycle (`IProgramCycle`: the readings, plus `Do(action)` that
  applies an action) and runs until the end or an `exit`. A room's cycle applies to the call it is working out, never to
  the world, so a forecast still changes nothing.

### 3. What each action sets; a later one overwrites

| Program for | What is set | Its actions |
| :--- | :--- | :--- |
| factory, reactor | the job | `job = product, size`, `job = next ordered work, size` |
| factory, reactor | the load | `load item for job`, `load what job needs` |
| launch pad | unloading | `unload this` |
| bot | where it goes | `target = kind / stages`, `return to craft` |

- **A later action that sets the same thing overwrites the earlier one** (the owner: "top row just executes first; if
  next row reassigns something, this happens"). What stands at the end of the cycle is what the engine uses.
- An action sets what it comes to, nothing included:
  - `job = next ordered work` with no ordered work, and `job = product, up to need` while nothing is needed, set no job.
  - `target =` whose stages leave nothing sets no target and goes on, so a line below can send the bot home (GIVE UP).
    The target picker spec said the reading stopped here; it no longer does.
- **A target the bot holds is kept** (the owner: "target holds"). `target =` changes nothing while the bot holds one,
  whether from this cycle or an earlier one, which is how a pick with no `if` still cuts the rock it flew to (mining bot
  programs spec, Decision 2). **When the thing targeted disappears (mined, destroyed), the target becomes none** (the
  owner), before the cycle runs, so `this has no target` reads true and a `target =` picks again. A `return to craft`
  also drops it. Today's other release stands: a rock nobody is cutting whose load no longer fits the hold is dropped
  the same way (`SiteRun.Targetable`).
- `return to craft` sets "go home" and drops a held target. A `target =` below it picks again and sets the bot going for
  that rock instead, as any later line overwrites; a `return` below a pick sends it home.
- `load …` records its source. It loads for the job that stands at the end of the cycle; with no job there it does
  nothing, and a source that is no input of that job is today's NO RULE LOADS THIS JOB.
- The facts that ask about the job (`job needs material`, `job is ordered work`, `stock for job`) read the job set so far
  this cycle, and are false while there is none. `stock for job` read with no job adds nothing to what the room says it
  lacks.

### 4. `exit`

- `exit` is a step: an action of every program, at any depth, that ends the run for this cycle. What was set before it
  stands; nothing below it, in its rule or any later one, is run. It never touches work in progress (§2).
  *(Named `exit` rather than `stop`, the owner's offer: "stop" reads as halting the room or the bot.)*
- It is how a rule keeps the rules below from overwriting it: GO HOME's `EXIT` keeps FIND from sending a laden bot back
  to a rock. And how a room is held: `FULL  IF storage is more than 90% full / EXIT` above every job keeps it from
  choosing one, and the room reads NOTHING TO DO, as a room whose program came to no job does today.
- A step after an `exit` in the same list can never be run and is refused: `Nothing after an exit is run.` So is every
  rule after one whose body holds an `exit` outside any `if`, at that rule. *(My call: it is dead code the player cannot
  see is dead.)*
- The scans that ask whether a program has a line at all, ignoring conditions (`RoomCall.Answers`,
  `FacilityProgram.TakesOrderedWork`, `RuleText.LineOfJob`), stay as they are. With unreachable lines refused, an `exit`
  is a condition's like any other, and those scans already ignore conditions. *(My call.)*

### 5. What the check refuses

`ProgramCheck` judges by the program's type, not a rule's kind:

- An action not of the type's (`job =` in a bot's program): `There is no JOB line for a bot.`
- A condition not of the type's, as `Fits` does now per kind: a bot's facts only in a bot's program; a pad's `stock` and
  `storage fill` only; a room everything but a bot's facts.
- A name that is empty, too long, of other characters, or taken: at `rules[i].name`.
- A step or a rule after an `exit`, as above. Everything else it refuses today, it still refuses.

A condition about the job written above every `job =` is allowed: it reads false, which the text makes plain. *(My
call: refusing it would need the check to follow every path, and a player who writes it sees it never fire.)*

### 6. What the bot does

- The cycle is `SiteRun.Read`'s, after `Targetable` drops a rock that is gone. The engine's recall (work limit, full
  hold, field cleared) still comes first and overrides the program.
- A bot whose cycle ends set to go home goes home, and is attributed to the return whatever came before it: one GIVE UP
  keeps at the craft reads `RETURN TO CRAFT KEPT IT AT THE CRAFT` (today `A RETURN RULE KEPT IT AT THE CRAFT`), and one it
  brings home from a rock gets no "waits at rock" note. *(My call.)*
- A bot whose cycle ends with no target and not going home waits, as today: `NoMatch` when a pick this cycle found
  nothing, else `NO RULE GAVE IT A TARGET`. `NO RULE RETURNS IT` stands, since a rule is still the player's word for a
  piece of program.

### 7. Text, JSON and save

- `RuleText` prints a rule's name in capitals where it printed `RULE 1: JOB`; `exit` prints as `EXIT`.
- JSON: `{ "name": "Find", "body": [ … ] }`, and `exit` as `{ "exit": "here" }`. `"rule"` is no longer a field, so a
  file that still says `"rule": "job"` is refused by the strict reader at that path.
- Saves are **version 12**: a player's program is saved whole, and a version 11 program has kinds. Refused by version
  before anything else is read, as `WorldSave.Read` now does.
- `ProgramPath` is unchanged (`rules[i].body[j]…`); `rules[i]` gains `name` as a field for faults.

### 8. The shipped programs

Rewritten as named rules, each the old rule with the name of what it does, in the order they are read today:

| Program | Rules |
| :--- | :--- |
| Basic, Full Load, Basic Reactor | CHOOSE A JOB (the old JOB rule), LOAD FOR IT (the old LOAD rule) |
| Empty (pad) | none |
| Nearest Rock | GO HOME (the old RETURN rule, with `EXIT` after its `return to craft`), FIND (the old TARGET rule) |

- The facility programs set at most one job and one load a cycle (each `job =` stands in its own branch of one
  `if`/`else` chain, each `load` likewise), and every `job =` stands under an `if` that keeps it from coming to nothing,
  so overwriting never happens in them.
- Nearest Rock needs its `EXIT`: without it a laden bot's `return` drops its target, and FIND's `if this has no target`
  would then pick a rock and overwrite the return.
- The replay diff across this change (`tools/replay-diff.sh --base-content --ignore-hash`, run once with the owner's
  yes) must report no other difference.

### 9. The editor

- `+ ADD RULE` adds a rule named `RULE n` (the first number free) with an empty body, at the end. It replaces one button
  per kind.
- A rule's name is changed by `RenameRule(index, name)`, refused for a name §1 refuses, and undone like any edit. On the
  canvas the heading is the name; pressing it opens a line edit in place.
- The palette offers every block of the type to every rule, and `EXIT` to every type. The editor no longer refuses a
  drop by kind; `CanInsert` and `CanMove` still refuse a stage outside `stages`, a step inside them, and a drop after an
  `exit`.
- A new program: a room's starts with CHOOSE A JOB (empty) and LOAD FOR IT (`load what job needs`); a bot's with GO HOME
  (`if this carries cargo / return to craft / exit`) and FIND (empty); a pad's with UNLOAD (empty). The reasons in
  `ProgramEditor.New` stand.
- `AddElseIf` starts an `else if` with the type's first question, since a rule no longer has a kind to choose it from.

### 10. The campaign

- `OwnProgramHint` becomes "Press PROGRAM: EMPTY on the pad, then + ADD RULE." and `UnloadHint` "Drag the UNLOAD this
  block into the rule (+ ADD RULE makes one), then press APPLY." `DemoPlaythrough` adds a rule with `AddRule()`.
- No lesson changes in what it asks. The checkpoints are re-recorded and change only in their save version and the
  programs' text.

## Documents

- The GDD's §5.8 glossary: a rule is named, rules run in order, a later line overwrites, `exit` ends a cycle; RULE KIND
  removed.
- The facility programs spec at Decision 1, the mining bot programs spec at Decision 2 and the target picker spec at
  its "a TARGET action that finds nothing stops reading": a note pointing here, the decision kept as it was taken.
- `src/Dimenship.Core/CLAUDE.md` (programs, the runner, save version 12), `dimenship/content/CLAUDE.md` (the program
  JSON), `src/Dimenship.ShellModel/CLAUDE.md` and `dimenship/scripts/ui/focus/programs/CLAUDE.md` (the editor), the root
  `CLAUDE.md` (save version).

## How we know it works

- The runner: a later `job =` overwrites an earlier one; GIVE UP sends home a bot whose pick found nothing, in the same
  cycle; a `target =` below a `return` sets the bot going for the rock; a held target is kept under an unconditional
  pick; `exit` leaves the later rules unrun and what was set above it standing; `job needs material` reads a job set
  above it; a load with no job at the end does nothing.
- The check: an action or a condition of another type, a bad or taken name, and a step or rule after `exit`, each refused
  at its path; a JSON `"rule"` refused.
- The site run: a field with more bots than rocks, run by a FIND that keeps only free rocks (`where locks < 1`, the
  DIRECTIVE 8 program) and GIVE UP below it, sends the bot that finds no free rock home in the same cycle, rather than
  waiting, and its note says a return kept it at the craft. Nearest Rock without its `EXIT` sends a laden bot back to a
  rock, and with it brings the bot home.
- The room: an `exit` above every job leaves the room with nothing to do; the same program with its condition false
  calls as today. A forecast run through the cycle changes nothing.
- The editor: ADD RULE names the rule; RenameRule refuses a taken name and undoes; any block lands in any rule.
- The shipped programs: every suite green with the rewritten content; the replay diff identical but for the hash; the
  checkpoints re-recorded with only the version and the programs' text changed.

## Left to the builder

- Where `IProgramCycle` lives and how a room's and a bot's cycles are split from `RoomCall` and `SiteRun`.
- The Godot line edit for a rule's name, and where `+ ADD RULE` stands.
- `RandomPlayer` (the Core suite's independent player) is rebuilt on the new runner and writes named rules in today's
  shapes. Widening what it writes (`exit`, any order, overwrites) is a later step: it may reopen known stall seeds, and
  its long runs need the owner's yes.
