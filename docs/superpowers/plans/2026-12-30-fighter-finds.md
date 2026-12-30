# Fighter Finds Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

Status: Built, 2026-12-30. `Medium`, `Slow` and `tools/replay-diff.sh` are owed: they are parked until mid-January 2027.

**Goal:** a fighter's program can ask whom the drones aim at, whether there is any of a thing, and how far its target is, and can let that target go; a
vessel finds these words, and two of the tactics, in the programs of swarms it beats; and a second swarm, which gives ground, is where most of them come from.

**Architecture:** two conditions and one action join the one tree, read by the one runner, checked by `ProgramCheck` and printed by `RuleText`. What has to
be found is worked out from a program by one function, `ProgramFinds`, and what a vessel has found is one list on `WorldState`, each entry with the trip that
brought it. The snapshot carries what may be used, so no screen decides it. A site a scan finds may wait for a find from another.

**Tech Stack:** C# / .NET 8, NUnit 4.5.1, Godot 4.7.1.

**Spec:** `docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decisions 8, 9, 12, 13, 20 and 22. Ticket #148.

## Why

A fighter can fly four tactics since #161, but its program cannot know when to: not that it is aimed at, nor that its target slipped away. And a word won from
a fight is worth more than one given.

## Global Constraints

- No `float`, `double` or `decimal` in the kernel or `Dimenship.ShellModel`. The rulebook names nothing of a trip.
- The save moves from version 21 to 22. Older saves are refused and nothing upgrades them. The demo's checkpoints are recorded again and must verify.
- `aims`, `if any`, `target distance`, `drop target` and `tactics =` are for a program of a purpose that lists tactics, and no other.
- Finds apply in a scenario with story locks. In any other everything may be used, and nothing is recorded.
- A swarm's program is never shown. A simulation finds nothing.
- Every new number is a placeholder. No test says who wins. Quick tests only: `Medium`, `Slow` and `tools/replay-diff.sh` are parked until mid-January 2027.
- The publisher's demo does not change, and the campaign's DIRECTIVES 10 and 11 still play through.
- Godot runs one at a time.

## The ticket's questions, settled (my call)

1. **`if any`'s where lines are a list of the `if` itself**, `stages`, beside its `then`, addressed as a target's are. The editor draws `IF any [enemy]` with
   the where lines under it a step in, then what is done when it holds. A `sort by` has no place there. With no where line it asks whether there is any at all. It
   weighs exactly what a `target =` line of that kind could take. `target distance` is an `IF` like `armour`'s, and `drop target` an action with no controls.
2. **On a drone `armour` reads the share of its strength that is left.** That is what it means to a program, a new word would be one more to find, and a drone's
   armour read 0 until now, which said nothing.
3. **The second site is the `Lost Freighter`**, one swarm, a bit stronger. A scan finds it, and in the campaign only once something has been found at the
   Ship Wreck (`scan.after`). With more than one site to find a scan takes the next in the file after the one last found, and round again, so
   both stay within reach and no random number is drawn. Until it can be found the launch screen does not list it. No directive asks for it.
4. **The number of `target distance` is held as a `where distance` is**: whole metres, from 0.
5. **The replay's sentence ends with what was let go**, `DROPPED DRONE 2 BY LET GO`, for as long as the pick that followed stands, or until there is one. A
   pair's to-and-fro is told by what step 1 built: each bot's tactic with the rule that set it, and the bot each drone is fighting.

## Decided here, which the spec left open

- **What has to be found is said where the thing is defined**: `"find": true` on a tactic (`tactics.json`) and on a kind's property (`targets.json`). The three
  words of the grammar are the kernel's own. The first program for a purpose may use none of them, or a new bot would start on a program nobody may write.
- **A find keeps the trip that brought it**, so the report can say so after any load, and nothing is written twice.
- **A word reads NEW until a program of the player's uses it.** That is read off the programs and kept nowhere.
- **A drone may break distance past its ring.** The ring is what it sees by and not a wall. With nobody to fight it goes back to its circle.
- **The second swarm's rules stand in another order than the sketch**: its picks come first and `GIVE GROUND` last, without an `exit`. A drone that let its target
  go and then gave ground to another would otherwise have no target and hang still.
- **Scrap landed** means a bot loaded scrap and docked with it, asked of the run, so a field with rocks beside its swarm would not find a word by its rocks.

## Review Focus

1. A first fight that comes home without scrap, or lost: nothing is found, and the Lost Freighter stays out of reach. (Tasks 3 and 4)
2. A bot whose program drops its target on every tick and picks it again: one fight, not a leg a tick. (Task 2)
3. A target dropped with nothing left to pick: the replay still says which rule dropped it on the next tick. (Task 2)
4. A story-locked save holding a program with a word nobody found, by hand or from a changed catalog: refused by path. (Task 3)
5. A drag of a `sort by` onto an `if any`, a change of its kind, an undo, and an `else if` made into one: no lost lines and no crash. (Task 5)

## File structure

| File | Change |
| :--- | :--- |
| `src/Dimenship.Core/Programs/{FacilityProgram,ProgramPath,RuleRunner,TargetPicker,ProgramCheck,RuleText}.cs`, `Content/Json/ProgramJson.cs` | The three words |
| `src/Dimenship.Core/Programs/ProgramFinds.cs` | **New.** What a program uses that has to be found, and its words |
| `src/Dimenship.Core/Trips/{FieldTrip.*,FieldTrace,FieldRun}.cs` | The readings, the drop, who dropped it, scrap landed |
| `src/Dimenship.Core/State/WorldState.cs`, `State/Save/*`, `Simulation/*` | `Finds`, the docking, the commands, the snapshot, the scan's next site |
| `src/Dimenship.Core/Content/*` | `find`, `scan.after`, `aims` carried |
| `dimenship/content/catalog/*`, `assets/missions/scenes/lost_freighter.*` | The site, its swarm, two presets, the scene |
| `src/Dimenship.ShellModel/{Programs,Missions,Launch,Computing}/*` | Blocks, editor, reasons, report line, the site's timeline and listing |
| `dimenship/scripts/ui/focus/programs/*` | The where lines under an `IF`, and NEW |

---

### Task 1: The words in the language

**Interfaces (produces):**

- `sealed record AnyMatches(TargetKindId Kind, IReadOnlyList<TargetStage> Where) : RuleCondition` (equal by sequence); `TargetDistanceIs(Comparison Compare, long Amount) : RuleCondition`; `DropTarget : RuleStep`
- `IRuleReadings`: `long? TargetDistance`, `bool Any(TargetKindId kind, IReadOnlyList<TargetStage> where)`; `static bool TargetPicker.Any(IReadOnlyList<TargetStage>, IReadOnlyList<TargetCandidate>)`
- JSON: `{"if":"any","kind":"enemy","stages":[…],"then":[…]}`, `{"if":"target_distance","compare":">","amount":90000,…}`, `{"drop":"target"}`

Tests, each red first (`FightWordTests.cs`, and the path, text, JSON and picker suites):

- [x] The path walks, reads and replaces a where line under an `if any`, in a `then` and in an `else if`
- [x] The text: `if any enemy`, its where lines a step further in than what is done, `if target distance is > 90 m`, `drop target`
- [x] The JSON form there and back; an unknown word, a sort under `if any` and a missing kind refused by path
- [x] The check: a sort, a seventh where, a kind the purpose does not list, a property the kind lacks; each of the three refused for mining, with words
- [x] The runner: `if any` by the readings; `target distance` false with no target
- [x] Commit `feat: a program can ask for any of a thing, and let its target go`

### Task 2: The words in a fight

**Interfaces (produces):** `aims` in `SwarmRules.Carried`, its values `SwarmRules.AimsValues` (`this`, `friend`, `nobody`); `TraceEntry.Dropped` (`DroppedTarget(TargetKindId Kind, int Number, string By)?`); `bool FieldRun.LandedScrap`.

- [x] `ADroneAims_AtThisAtAFriendOrAtNobody`, and to a drone the other way
- [x] `IfAny_IsTrueOfOneThatPassesEveryWhere`, of enemies and of scrap
- [x] `TargetDistance_IsFromTheFlier_AndFalseWithNoTarget`; `ATargetDropped_IsPickedAgainInTheSameCycle`; a drone drops one that got away and takes the nearer
- [x] `ABotThatDropsAndPicksTheSameDroneEveryTick_FliesOneFight`
- [x] `ADronesArmour_IsTheShareOfItsStrengthLeft`
- [x] The trace: a drop with a pick, a drop with nothing after it, and the trace's run equal to the run
- [x] `LandedScrap`: true with scrap docked, false for a crew that came home empty
- [x] The loader holds `aims` to a tag of the three values
- [x] Commit `feat: a fighter knows whom the drones aim at, and can let one go`

### Task 3: The finds

**Interfaces (produces):**

- `readonly record struct FindId(string Value)`; `static class ProgramFinds`: `All(catalog)`, `UsedBy(rules, catalog)`, `Lacking(rules, found, catalog)`, `Label(id, catalog)`, `Refusal(id, catalog)`
- `sealed record Find(FindId Id, MissionId Trip)`; `List<Find> WorldState.Finds`; `IReadOnlyList<FindId> WorldState.MayUse(catalog)`
- `WorldSnapshot.Finds` (what may be used, in `All`'s order), `MissionState.Finds` (what that trip brought); `RunNoteText.Found(...)`

- [x] What a program uses: each of the six, none for Basic Fighter; `find` read by the loader; the first program for a purpose may use none; a tactic or property to be found that no site's swarm uses is refused
- [x] The docking: a fight with scrap finds `circle` and keeps the trip; one without, one lost and one in Sandbox find nothing; a second finds nothing twice
- [x] Commands: add, change, clone, new-bot and a bot's own refused in the player's words, and nothing changed; allowed after the find
- [x] The snapshot lists no shipped program with a word not found
- [x] The save: version 22, there and back, by path for an unknown word, one twice, a trip that is not there or brought nothing home, any without story locks, and a program with a word not found
- [x] The checkpoints recorded again and verified; commit `feat: a vessel finds words and tactics in the drones it beats`

### Task 4: The second swarm

**Interfaces (produces):** `SiteScan(long GoodForTicks, StratumId? After)`; `ContentCatalog.SitesToFind`; `SiteLocation.Findable(state, catalog)`, `SiteLocation.Next(state, catalog)`; `WorldSnapshot.SitesToFind`.

- [x] The loader: `after` names another site with a scan whose swarm uses something to be found; one site to find waits for none
- [x] The scan: the first in the file, then the next, and round again; the freighter only after a find at the wreck; in Sandbox at once
- [x] A launch there before it can be found is refused as closed; the launch screen lists it only from then
- [x] The swarm: its drones give ground when hurt and drop a target past their limit, on the shipped site; beating it finds the other five
- [x] The two presets fly, and are listed once all they use is found
- [x] The scene, its timeline and `SceneArtTests`; `DemoPlaythrough` of the campaign
- [x] Commit `feat: a second swarm gives ground, at a site of its own`

### Task 5: The screens' models and views

- [x] `ProgramBlocks`: the three blocks where the purpose lists tactics and the snapshot has the word; `aims` and a tactic offered only once found; what a program names is always kept; `IsNew`
- [x] `ProgramEditor`: where lines dropped, moved and removed under an `if any`, no sort, `SetKind` drops what the new kind cannot answer, undo
- [x] `ReplayReasons`: `DROPPED DRONE 2 BY LET GO`; the report's `FOUND` line in the feed, the replay's lanes and never in a simulation
- [x] The canvas draws an `if any`'s list; the palette says NEW
- [x] The real game: the campaign's first find, the editor with an `if any`, a fight at the Lost Freighter; screenshots looked at
- [x] Commit `feat: the Programs screen offers what was found`

### Task 6: The documents and the review

- [x] Fight spec notes, `programming.md`, `game-design.md`, `mission-monitor.md`, `story.md` where a site is named, the nested notes, the spec's status, this plan's *As built*
- [x] The whole quick run; a fresh review of the branch; one pass of fixes, each with a test that failed first

## As built

Where the work went another way than the tasks above say:

- **Tasks 1 and 2 are one commit.** A word the runner knows and no fight can answer would have been a commit whose program does nothing.
- **A flier holds one target through a run.** `drop target` takes it for the lines below, and what is flown is settled at the run's end, so a drop and a pick of the
  same enemy leave the leg as it was.
- **One of the three words that no site's swarm uses is open from the start**, since nothing could ever open it. A tactic or a property marked `find` that none
  uses is refused by the loader, as planned.
- **A save's find is held to a delivered trip to a swarm, and not to the scrap that trip landed.** The scrap is worked out with today's content, so a retune would have refused a sound save.
- **`IsNew` is `ProgramBlock.New`, a word and no flag**: `NEW` on a block, and on a block with a list the names the list gained, `NEW: CIRCLE`.
- **A replay's rows say whom a drone aims at only where the target asks it.** Anywhere else the row would name a word the vessel may have yet to find.
- **`SiteTimelines.ShipWreck` became `Fight`**, for any site with a swarm and a scene. The freighter's drawing is three windows high: the check in the real game showed a
  fight off its first one, one window high, for 6 to 15 % of its ticks.
- **The finds are in no event of the log.** The report, the palette's NEW and the presets that appear say it.
