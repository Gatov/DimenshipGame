# Fighter Tactics Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built, 2026-12-30. What differed from the tasks below: Tasks 3 and 5 and the shipped programs of Task 4 are one commit, since the
replay throws on a leg or a cause it has no words for; a retreat with an enemy reads `RETREATING FROM DRONE 2` and says its last shot, as a
fight does; the demo's checkpoints came out byte for byte as they were, so none was re-recorded. The `Medium` tests, the `Slow` tests and
`tools/replay-diff.sh` are owed: they are parked until mid-January 2027.

**Goal:** A fighter's program sets a tactic (`head on`, `circle`, `break distance`, `retreat`), the bot flies it, and a drone sees whoever shoots at its swarm.

**Architecture:** A tactic is content: an id, a label and the `Maneuver` the kernel has for it, listed by a purpose. `SetTactics` is one more step of the one program tree. `FieldTrip`'s cycle keeps the last tactic a run reached and nothing longer; `Steering` flies it. What was flown is on the leg, and which action set it is on the trace, each beside what is already there.

**Tech Stack:** C# / .NET 8, NUnit 4.5.1, Godot 4.7.1.

**Spec:** `docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, step 1: Decisions 2, 15, 16, 17, 18 and 19. Ticket #161.

## Why

A fighter's program could pick a target and go home, and nothing else, so every fighter fought alike. This gives it a
choice about how it flies, which is the first thing worth writing in it, and takes away the place outside the ring from
which a bot shot at drones that could not see it.

## Global Constraints

- Whole numbers in the kernel, no `float` or `double`. Every division in `Steering` rounds toward zero.
- `Content/` names nothing of `Trips/`. Saved and ranked enums are appended to, never inserted into.
- A tactic is never kept from one tick to the next. With none said, the bot flies `head on`.
- A tactic changes nothing about shooting.
- `tactics =` is accepted only from a program of a purpose that lists that tactic.
- The save version stays 21. All four tactics are open in every scenario. No tuning: no number of a gun, a plate or a drone moves.
- Mining trips and the publisher's demo do not change.
- Tests hold what a tactic does, never who wins. Quick tests only: the Medium and Slow tests and `tools/replay-diff.sh` are parked until mid-January 2027, and the pull request says they are owed.

## Settled here, which the spec left to the builder

- **Content.** `catalog/tactics.json`, a required file: `{ "id", "label", "maneuver" }`, the maneuver one of `head_on`, `circle`, `break_distance`, `retreat`, and no two tactics the same one. A purpose may have `tactics`, a list of ids; it is optional, and refused where a tool of the purpose is no weapon. Where a purpose lists any, some tactic flies `head_on`, since that is what a bot flies with nothing said and a replay has to name it.
- **The written form** is a verb of its own, `{ "tactics": "circle" }`, in the file and the save alike.
- **`head on`** pushes only along the line to the target. It wants to close at the speed from which it can still stop at its range (`Reach`'s own root), makes up what the drag takes along the line, and leaves half of the rest to a target that flies, for `Meant`'s reason: two that each made the whole correction would shake. What it had across the line dies with the drag.
- **`break distance`** is a full push straight away from where the target is, with the drag.
- **The edge of the field:** there is none to a tactic. A bot told to break distance for good flies until the work limit. Stopping it somewhere would be a rule no program states, and the distance is step 3's to say.
- **A retreat is a leg of its own,** `LegKind.Retreat`: to the bot's dock, `Rock` the drone it still has as its target or 0, asked on every tick as an engagement is. A change of tactic in a fight ends one `Engage` leg and begins another, and each has the `Maneuver` it was flown by (`BotLeg.Flown`).
- **To a drone, which has no craft, `retreat` is `return to craft`:** it drops its target and circles its ship.
- **Where no swarm flies,** flights are planned whole and not asked on the way, so there a retreat is decided as it begins.
- **The trace** has `Flown` and `FlownBy` (the action's path, null with nothing said) on the entry of the course, and not entries of their own, so a target kept through a retreat still finds its pick. A retreat with no target has the cause `Retreated`, and a bot aboard with its program off `SwitchedOff`.

## Review Focus

1. A retreat called off while the bot holds a target it picked long before: it goes on with that target, and the replay still shows that pick. (Task 3)
2. Every drone falls while a bot retreats with cargo, and another bot is out: the trip still ends, and the cargo lands. (Task 3)
3. A bot aboard with its program off and scrap left that only it could carry: the craft leaves, and does not wait to the work limit. (Task 3)
4. A program that says `break distance` with no `if`: the trip ends, and no sum overflows, at the longest work a site may have. (Task 2)
5. A miner's program, or a facility's, that has a `tactics` line in the file or the save: refused by path, and never offered in the editor. (Tasks 1 and 4)

---

### Task 1: Tactics as content and as a step of a program

**Files:**
- Create: `src/Dimenship.Core/Content/Tactics.cs`, `dimenship/content/catalog/tactics.json`
- Modify: `Content/{ContentIds,ContentCatalog,BotParts}.cs`, `Content/JsonContentSource{,.Bots}.cs`, `Content/Json/{ContentFiles,ContentJsonContext,ProgramJson}.cs`, `Programs/{FacilityProgram,ProgramCheck,RuleText}.cs`, `dimenship/content/{manifest,catalog/purposes,catalog/programs}.json`
- Test: `tests/Dimenship.Core.Tests/Content/{ContentTree,TacticLoaderTests}.cs`, `Programs/TacticStepTests.cs`, `WorldBuilder.cs`

**Interfaces:**
- Produces: `TacticId(string Value)`; `enum Maneuver { HeadOn, Circle, BreakDistance, Retreat }`; `TacticDefinition(TacticId Id, string Label, Maneuver Maneuver)`; `ContentCatalog.Tactics`, `Tactic(TacticId)` and `Tactic(Maneuver)`; `PurposeDefinition.Tactics` (init, empty by default); `SetTactics(TacticId Tactic) : RuleStep`; `Sets.Tactics`.

- [ ] Write the loader's tests: an unknown maneuver, two tactics of one maneuver, a purpose listing an unknown tactic, one listing any while a tool of it is no weapon, one listing any with no `head_on`, and each refused by path; a good file links in file order.
- [ ] Write the step's tests: `{ "tactics": "circle" }` reads and writes back; a `tactics` beside another verb is refused; it reads `tactics = circle`; a miner's, a factory's and a pad's program with one is refused at the step; a tactic the purpose does not list is refused at `.tactics`.
- [ ] Run them red, implement, run them green, commit.

### Task 2: `Steering.HeadOn` and `Steering.Away`

**Files:** Modify `src/Dimenship.Core/Trips/Steering.cs`; test `tests/Dimenship.Core.Tests/Trips/TacticSteeringTests.cs`

**Interfaces:**
- Produces: `Flier HeadOn(Flier, FieldPoint target, FieldVelocity targetVelocity, long range, long acceleration, long topSpeed)` and `Flier Away(Flier, FieldPoint target, long acceleration, long topSpeed)`. Both have the drag, so `Thrust(..., circles: true)` reads them back.

- [ ] Tests: from rest it comes to its range of a standing target and stays there, from outside and from inside; its thrust is never across the line (`Thrust` read back, across part at most rounding); what it had across dies out; two head on settle at the range and stop; it keeps its range behind a target that runs straight, slower than it; `Away` grows the distance every tick once it has turned, and reaches the top speed; both on top of their target do something and throw nothing; `Away` for `FieldRules.LongestWork` ticks at `FastestSpeed` overflows nothing.
- [ ] Red, implement, green, commit.

### Task 3: The trip flies tactics

**Files:**
- Modify: `src/Dimenship.Core/Trips/{FieldTrip,FieldTrip.Units,FieldTrip.Swarm,FieldTrip.Fight,FieldRun,FieldTrace,RunNote}.cs`, `Presentation/RunNoteText.cs`
- Test: `tests/Dimenship.Core.Tests/Trips/TacticTests.cs`, `Simulation/SwarmVessel.cs`, and the fight tests whose fliers must now say `circle` to fly as they did

**Interfaces:**
- Produces: `LegKind.Retreat`; `BotLeg.Flown` (`Maneuver?`, on an `Engage` leg only); `TraceEntry.Flown`, `FlownBy`; `TraceCause.Retreated`, `SwitchedOff`; `RunNoteKind.KeptByRetreat`, worded `{bot} NEVER LEFT: RETREAT KEPT IT AT THE CRAFT`.

- [ ] Tests of each tactic in a fight: nothing said flies `HeadOn`; the last `tactics =` reached is flown; a change of tactic with one target is two legs; a tactic is not read on the way to scrap or home by `return to craft`; a bot that breaks distance fires while in reach and not beyond.
- [ ] Tests of a retreat: it docks, unloads and never leaves again though its program would send it; it is called off on the way and goes on with the target it had (Review Focus 1); it fires on the way; `retreat` wins over `return to craft`, whichever stands first; one that says it aboard never leaves, and the report says why; `return to craft` with scrap goes out again; Review Focus 2 and 3.
- [ ] Tests of sight: a bot outside the ring with a drone in its reach is seen; out of reach, or with a gun that cannot fire, it is not; one that broke distance out of both is dropped, and the drone goes back to its ship.
- [ ] Tests of the trace: the path of the action behind each tactic, null with none said, `SwitchedOff` aboard; and the traced run equals the run.
- [ ] Red, implement, green, commit.

### Task 4: The shipped programs and the editor

**Files:**
- Modify: `dimenship/content/catalog/programs.json` (Basic Fighter's two `Go home` returns become `tactics = retreat`; `guard` gains a rule `Fly` with `tactics = circle`), `src/Dimenship.ShellModel/Programs/{ProgramBlocks,ProgramScreen}.cs`, `dimenship/scripts/ui/focus/programs/FacilityEditor.cs`
- Test: `tests/Dimenship.ShellModel.Tests/{ProgramBlocksTests,ProgramScreenTests}.cs`

**Interfaces:**
- Produces: the block `TACTICS = [tactic]`, `SlotUse.Tactic`, offering the purpose's tactics in its order; `ProgramScreen.TacticsNote`, `With no tactic set, a bot flies head on.` for a purpose that lists any, else empty.

- [ ] Tests: a fighter is offered the block and a miner is not; its control changes the step; every tactic offered passes the check; the note is there for a fighter's program alone.
- [ ] Red, implement, green, commit.

### Task 5: The monitor and the replay

**Files:**
- Modify: `src/Dimenship.ShellModel/Missions/{ReplayLanes,ReplayWords,ReasonWords,ReplayReasons,FightStage}.cs`
- Test: `tests/Dimenship.ShellModel.Tests/{ReplayLanesTests,ReplayReasonsTests,FightStageTests}.cs`

**Interfaces:**
- Produces: `LaneKind.Retreating` (`RETREATING`, `LaneTone.Travel`), with `Whom` where it has a target. A fight's sentence names the tactic and the rule after whom it is with: `FIGHTING DRONE 2 · CIRCLE BY FIGHT`, `HEAD ON, NO RULE SETS ONE`; a retreat's cause is its rule and its `if`; a bot switched off reads `IT RETREATED, AND ITS PROGRAM IS OFF`. A drone's names the tactic and no rule.

- [ ] Tests for each of those sentences, for a lane whose fight changes tactic staying one span, and for a retreating bot whose gun points at its target.
- [ ] Red, implement, green, commit.

### Task 6: Checkpoints, notes and the check in the game

- [ ] Verify the demo's checkpoints load and the campaign playthrough passes; re-record only if they do not.
- [ ] Notes: Core, content, ShellModel, programs and missions `CLAUDE.md`; `programming.md`, `game-design.md`, `mission-monitor.md`; a note at the fight spec's Decisions 10, 11, 13 and 17.
- [ ] Quick tests of the whole solution, the Godot assembly, a review of the branch, and the game itself: write a tactic, fly it, read its replay.
- [ ] This plan's status to Built, with what differed.
