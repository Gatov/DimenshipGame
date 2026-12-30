# A Number on a Tactic Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

Status: Built, 2026-12-30.

**Goal:** a fighter's program can say how far off a tactic is flown, `tactics = head on at 120 % of best range`; a vessel finds the number in the Lost
Freighter's drones; and a preset that ships, Stand Off, shows what it is for.

**Architecture:** `SetTactics` gains an optional percent. The unit's range is its weapon's best range times it, and `Steering` is unchanged, since it takes any
range. Which tactics take a number and between what limits is content, on the tactic. The number is one more word of `ProgramFinds`.

**Tech Stack:** C# / .NET 8, NUnit 4.5.1, Godot 4.7.1.

**Spec:** `docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decisions 1, 11, 13, 15 to 17, 19 and 20. Ticket #149.

## Why

A bot holds its weapon's best range and its program cannot say otherwise, so a gun that reaches past the drones' is flown into theirs. The program can say
when to break away, by metres, but not where to stay.

## Global Constraints

- Whole numbers in the kernel and `Dimenship.ShellModel`. `Content` names nothing of a trip.
- A program without the number flies as it did, tick for tick. So does every mining trip.
- The save's version does not move: a program is saved in the form it is written in, and one that has no number is written as before.
- No number, added alone to Basic Fighter, is best against every shipped swarm, and a test holds it. Every test of `FightNumbersTests` stays true.
- The Ship Wreck's swarm says no number, or the first find would not be `circle` alone.
- The publisher's demo does not change; its thirteen checkpoints verify.
- Quick tests only: `Medium`, `Slow` and `tools/replay-diff.sh` are parked until mid-January 2027 and are owed. Godot runs one at a time.

## The ticket's questions, settled (my call)

1. **`head on` and `circle` take the number, between 50 and 120 percent.** They are the two that hold a distance; `break distance` and `retreat` hold none.
   The limits are content (`tactics.json`, `range`), because the upper one is a number of the fights and not of the language. Measured, 600 swarms a
   number: a pair with Rail Guns that holds 125 % of 60 m stands at the end of the freighter's guns (75 m) and wins two fights in three by that line
   alone, and one that holds 140 % wins nearly every fight at both sites. At 120 % it wins 50 %, and a program that says more beats it.
2. **A bot told to hold a range past its weapon's far range stays there and hits nothing.** No gun that ships has one inside 120 %. The alternative, holding it to the
   far range in silence, would be a rule that stands in no line of the program.
3. **The Lost Freighter's swarm uses it, and only its hurt drones do**: under half its strength a drone circles `at 110 % of best range`, 55 m of a gun that is
   best at 50. No other shipped swarm can: the first find has to be `circle`. Said for every drone, a number of 70 to 115 breaks the fourth rule of the
   spec's Decision 1, that a pair on one drone is behind at one site; said for the hurt ones it moves no tuned fight by more than a few kilograms.
4. **The editor draws a list after the tactic, `at best range` or `at`, and with `at` a number and `% of best range`.** A size of a job is drawn so. The list is there only
   for a tactic with limits and once the number is found.

## Decided here, which the ticket left open

- **The preset is Stand Off**: `head on at 120 % of best range`, `break distance` while an enemy that aims at it is within 40 m, and home under 15 % armour. The other
  rules are what makes it a program for one gun and not the number alone: with a Rail Gun it earns more at the freighter, 219 kg to 165, and with a Pulse
  Gun, whose best range is 25 m, it runs from its own fight.
- **A change of the number is another leg of the same fight**, as a change of tactic is, so the replay can say `HEAD ON AT 120 % BY HOLD` at the tick it began.
- **A drone's sentence names its tactic and no number.** The number is a line of its program, and that is not shown.
- **The block starts at the upper limit.** At 100 it would change nothing and read as broken.

## Review Focus

1. A tactic with a number changed to `break distance` in the editor: the number goes, and APPLY is not refused. (Task 3)
2. A program that swaps between `circle` and `circle at 110 %` tick by tick: one fight in the lanes, and each leg says its number. (Tasks 1 and 3)
3. The least and the greatest range content allows, times the number: `Steering` refuses neither, so no launch stops. (Task 1)
4. A story-locked vessel that has not found it: the block shows no list, Stand Off is not listed, a command that writes one is refused in words. (Tasks 2 and 3)
5. A file with a number on `break distance`, or past the limits, or a tactic whose limits are upside down: refused by path. (Task 2)

## File structure

| File | Change |
| :--- | :--- |
| `src/Dimenship.Core/Programs/{FacilityProgram,ProgramCheck,ProgramFinds,RuleText}.cs` | the percent on `SetTactics`, its limits, its find, its words |
| `src/Dimenship.Core/Content/{Tactics,JsonContentSource,JsonContentSource.Bots}.cs`, `Content/Json/{ContentFiles,ProgramJson}.cs` | `RangeLimits`, read and written |
| `src/Dimenship.Core/Trips/{FieldRun,FieldTrip,FieldTrip.Swarm,FieldTrip.Units}.cs` | the range flown, and the leg that says it |
| `src/Dimenship.ShellModel/Programs/ProgramBlocks.cs`, `Missions/{ReasonWords,ReplayReasons}.cs` | the controls, and the replay's words |
| `dimenship/content/{manifest.json,catalog/tactics.json,catalog/programs.json}` | the limits, the swarm's number, Stand Off |
| the documents Task 4 names | |

---

### Task 1: A bot holds the share of its best range its program says

**Produces:** `SetTactics(TacticId Tactic, int? RangePercent = null)`; `BotLeg.RangePercent` (`int?`); the JSON field `percent` on a `tactics` step.

- [x] Failing tests in `TacticTests`: `ANumberOnATactic_IsTheShareOfItsBestRangeItHolds` (head on and circle, at 50 and 120, settle within 2 % of
  `BestRange * n / 100`); `ATacticAtAHundredPercent_IsFlownAsWithNoNumber`; `AChangeOfTheNumberAlone_IsAnotherLegOfTheSameFight`;
  `ARangePastTheGunsReach_IsHeld_AndNothingIsHit`; `TheShortestAndTheLongestRange_AreFlownAtAnyShare`. In `TacticStepTests`: a step with a percent reads and
  writes as it stands, and one without writes no `percent`.
- [x] The kernel change, green, commit.

### Task 2: What may be said, and what has to be found

**Produces:** `RangeLimits(int Least, int Most)` on `TacticDefinition.Range`, null for a tactic that holds none; `ProgramFinds.TacticRange`
(`word:tactic_range`, `at % of best range`); `ProgramCheck.Faults(..., IReadOnlyList<TacticDefinition> tactics)`.

- [x] Failing tests: the loader reads the limits and refuses them on a maneuver that holds no range, below 1, and upside down; the check refuses a number on a
  tactic with none (`'break distance' holds no range.`) and one past the limits (`'head on' is flown at 50 to 120 % of best range, not 140.`); the text reads
  `tactics = circle at 110 % of best range`; a program with a number uses the find, and one without does not; the vessel finds it at the Lost Freighter and not at
  the Ship Wreck.
- [x] The rules, the content (limits, the swarm's 110, Stand Off, content 0.12.0), green.
- [x] `FightNumbersTests`: `StandOff_IsAheadOfBasicFighterWithARailGun_AndBehindItWithAPulseGun` at each site; `NoNumberAlone_IsBestAtBothSites` over
  both tactics at every tenth from 50 to 120 and both guns. Then every other test of the class. Commit.

### Task 3: The editor and the replay say it

**Produces:** `SlotUse.Range`; `ReasonWords.Flown(string tactic, int? percent)`.

- [x] Failing tests in `ProgramBlocksTests`, `FindsOnScreenTests` and `ReplayReasonsTests`: the list and the number; the number gone with `break distance` and kept
  between `head on` and `circle`; no list before the find; `NEW: AT % OF BEST RANGE` after it; `HEAD ON AT 120 % BY HOLD` for a bot and `CIRCLE` for a drone; one span in the lanes.
- [x] Green, commit.

### Task 4: The game and the documents

- [x] The thirteen checkpoints are recorded again, and verify in a copy of the game. One Godot run draws the block with its controls.
- [x] `docs/design/{programming,balance,game-design}.md`, Decision 11 of both specs, *What is built*, the ticket's *Left to the builder* line, the nested `CLAUDE.md` files.
- [x] All quick suites. One fresh review of the branch, one fix pass, failing test first.
