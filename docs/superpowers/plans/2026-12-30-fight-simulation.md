# Fight Simulation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built, 2026-12-30. *As built* says what differs from the tasks below.

**Goal:** a fight that came home offers `SIMULATE`, and the simulation flies the chosen crew against twenty swarms, says how the twenty came out beside
the crew as flown, and plays any one of them.

**Architecture:** `SimulatedFights` holds twenty `SimulatedTrip`s of one crew and the totals of the crew as flown over the same twenty. A
`SimulatedTrip` knows the fights it is one of, so the setup, the monitor and the replay are handed one trip, as they are for mining. The kernel is not touched.

**Tech Stack:** C# / .NET 8, NUnit 4.5.1, Godot 4.7.1.

**Spec:** `docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decision 6. Ticket #147.

## Why

Trying a fighter's program costs a real trip, which can cost the bots, and one result over two, three or four drones credits no changed line.

## Global Constraints

- No `float`, `double` or `decimal` in `Dimenship.ShellModel`, and no Godot. The kernel, the content and the save (version 21) do not change.
- A mining trip's simulation and the publisher's demo do not change.
- A drone's reasons and its program's text stay withheld. A simulation sends no command but a `ProgramGift` and finds nothing.
- Both numbers and no verdict, as `SimulationWords.Compared` has it.
- Words are decided in `Dimenship.ShellModel` and have a test. A bot is `VIRTUAL`; only the band's sentences may say "copies".
- Tests hold what a simulation does, never who wins. Quick tests only; `Medium`, `Slow` and `tools/replay-diff.sh` stay parked until mid-January 2027.
- Godot runs one at a time.

## The ticket's three questions, settled (my call)

1. **Twenty swarms are a thing of their own, beside #132, and nothing gates them.** #132 keeps the summary over many fields for a mining trip, and
   whether the computer has to be upgraded for it. A fight needs the twenty to say anything; a mining field does not.
2. **The twenty are the trip's own seed, then the first nineteen of the seeds 1, 2, 3 … that are not it.** So one crew meets the same twenty every time, and two past
   fights at one site differ in the first swarm alone.
3. **A launch says of a fight what it said.** Only the simulation's setup says how fights went, because its player asked for it.

## Decided here, which the spec left open

- **The comparison is with the crew as flown, over the same twenty.** Beside the one real trip, "14 of 20" would say nothing about the changed line.
- **A fighter's copy flies whole.** A bot that came home with a broken gun would be copied with it, and the program would be blamed for the gun. The band's sentence
  says that the copies are repaired. The crew as flown flies the builds it left with. A mining copy is still the bot as it is fitted now.
- **Won** is `ProgramRecord`'s rule: every drone down and the crew not lost. **Parts broken** counts all that the fights broke, the lost bots' parts included, or a crew that
  lost more bots would read as one that broke less.
- **A trip marked lost offers its field when a bot of it came home**: one that never left the craft. That is the owner's rule of 2026-12-29 taken at its word.
- **Another field for other work is filled as it was flown**, since no bot of the crew set up can fly it.
- **The setup shows the result before RUN SIMULATION**, as mining's does: twenty fights take about 12 ms.
- **The strip of twenty stands over the picture and goes last**, after the lanes, where the console is short: it is the only way to another fight.

## Review Focus

1. **The trip's seed is itself one of 1 to 19.** Twenty swarms still, and none twice. (Task 1)
2. **The bot came home broken.** With nothing changed, the simulation reads the same as the crew as flown. (Task 2)
3. **The fields on offer are a mining trip's and a fight's**, and the player goes from one to the other and back. (Tasks 2 and 4)
4. **The player steps through the fights with a lane picked and the speed changed.** The pick of a lane that is not there goes; the speed stays. (Task 3)
5. **Every bay is empty, or nobody of the crew can leave the craft.** No result is made up, and none of the twenty reads as won. (Tasks 1 and 2)

## File structure

| File | Change |
| :--- | :--- |
| `src/Dimenship.ShellModel/Missions/SimulatedFights.cs` | **New.** `FightTotals`, `SimulatedFights` |
| `src/Dimenship.ShellModel/Missions/SimulatedTrip.cs` | A seed of its own, the fights it is one of, the bill on its report |
| `src/Dimenship.ShellModel/Missions/PastFields.cs`, `FightBill.cs`, `SimulationWords.cs` | A fight on offer and its words; `IsWon` shared |
| `src/Dimenship.ShellModel/Launch/SimulationComposer.cs`, `LaunchComposer.cs` | The twenty flown, `Readout`, whole copies; the estimate of a fight shared |
| `src/Dimenship.ShellModel/Missions/MissionMonitorModel.cs`, `MissionReplay.cs` | `WatchFight`; the speed kept |
| `src/Dimenship.Shell/ReplayLaneLayout.cs` | The strip's height and when it goes |
| `dimenship/scripts/ui/launch/LaunchHoloscreen.cs` | The readout, the band and the kinds drawn from the setup |
| `dimenship/scripts/ui/missions/SwarmStrip.cs`, `MissionReplayView.cs`, `MissionMonitorPanel.cs` | **New** strip, placed and heard |

---

### Task 1: Twenty fights of one crew

**Files:** create `SimulatedFights.cs`; modify `SimulatedTrip.cs`, `FightBill.cs`, `ProgramRecord.cs`, `SimulationWords.cs`, `PastFields.cs`.
Tests: `SimulatedFightsTests.cs` (new), `PastFieldsTests.cs`, `SimulationWordsTests.cs`, `AftermathTests.cs`.

**Interfaces (produces):**

- `static bool FightBill.IsWon(FieldRun run)`
- `sealed record FightTotals(int Fights, int Won, int Broken, int BotsLost, long Landed)` with `static FightTotals Of(IReadOnlyList<FieldRun> runs)`
- `sealed class SimulatedFights`: `const int Count = 20`, `IReadOnlyList<SimulatedTrip> Trips`, `IReadOnlyList<FieldRun> AsFlown`, `FightTotals Totals`, `FightTotals Flown`,
  `string Words`, `static SimulatedFights Fly(PastField, IReadOnlyList<CopyCrew>, ContentCatalog)`, `static IReadOnlyList<ulong> SeedsOf(PastField)`
- `SimulatedTrip`: `ulong Seed`, `SimulatedFights? Fights`, `int Swarm` (from 0), `Lanes(WorldSnapshot, ContentCatalog)`; `Fly` flies a field with a swarm as the first of its twenty
- `PastField.Drones` (int), and `Found` reading `3 DRONES · WON · FLOWN IN 3:37` for a fight
- `SimulationWords`: `Won`, `NotWon`, `CrewLost`, `Outcome(FieldRun)`, `Totals(FightTotals, FightTotals)`, `ComparedFight(...)`, `DronesMet(int)`

Tests, each red first:

- [ ] `TheTwentySwarms_AreTheTripsOwn_AndTheSameNineteenEveryTime`; `ATripWhoseSeedIsOneOfTheSamples_StillMeetsTwentySwarms` (seed 7: twenty distinct, 7 first, 20 in)
- [ ] `TheCrewAsFlown_FliesTheTripsOwnFightFirst_AndTotalsAsTheCrewAsFlown`: `Trips[0].Run` equals `field.Flown`, `Totals` equals `Flown`
- [ ] `EachFight_IsTheKernelsOwnOnThatSeed`: every run equals `FieldRun.Of` on `SeedsOf(field)[i]`, and its `Mission.FieldSeed` is that seed
- [ ] `TheTotals_AddUpTheTwenty`, by the test's own sums over `Outcomes` and `LandedBy`
- [ ] `ACrewThatCannotLeaveTheCraft_WinsNothing`
- [ ] `AFightsReport_OpensWithWhichSwarmItIs_AndEndsWithItsBill`; `ADronesSentence_StillGivesNoReason`
- [ ] `AMiningTrip_IsOneFlight_AsBefore`: `Fights` is null
- [ ] `AFightThatCameHome_IsOffered`, `ALostCrew_BringsNoFieldHome`, `ALostTripWithABotKeptAboard_IsOffered`; `AFightsWords_SayItsDronesAndHowItCameOut`
- [ ] The words, letter by letter, and all of them in the COPY test
- [ ] Quick tests of the ShellModel suite; commit `feat: a fight can be flown again against twenty swarms`

### Task 2: The setup says how the twenty came out

**Files:** `SimulationComposer.cs`, `LaunchComposer.cs`, `SimulationWords.cs`. Tests: `FightSimulationTests.cs` (new).

**Interfaces (produces):** `sealed record SimulationReadout(string Caption, string Total, string? Beside, string Line, long? BesideTicks, bool Timed)`; `SimulationComposer.Readout`;
`static TripEstimate TripEstimate.ToTheLimit(StratumDefinition site, long limit)`. `SiteRocks` reads `3 DRONES MET, 19 MORE SWARMS` at a fight.

- [ ] `AFightsSetup_SaysHowManyOfTheTwentyWereWon_BesideTheCrewAsFlown`: caption `FIGHTS WON`, total `n OF 20`, beside `AS FLOWN n`, line of the totals
- [ ] `ABrokenBotsCopy_FliesWhole`: with nothing changed the totals are the crew as flown's, and no bay says it lacks anything
- [ ] `AnotherProgram_ChangesTheTwenty_AndNotTheCrewAsFlown`, on the shipped ship wreck, basic fighter against `ToTheEnd`
- [ ] `WithNobodyAboard_NoFightIsCounted`: `– OF 20`, no beside, not ready
- [ ] `TheWorkOfAFight_IsItsLimit_AsAtALaunch`: `ByLimit`
- [ ] `FromAMiningFieldToAFights_TheCrewIsTheOneThatFlewIt`, and back
- [ ] `TheTwenty_AreFlownOnce_UntilWhatDecidesThemChanges`
- [ ] `AnyNumberOfFights_LeaveTheSaveAsItWas`
- [ ] Mining's readout unchanged, asserted through `Readout`; quick tests; commit `feat: a fight's simulation says how its crew does against twenty swarms`

### Task 3: Any one of them to watch

**Files:** `MissionMonitorModel.cs`, `MissionReplay.cs`, `ReplayLaneLayout.cs`. Tests: `MissionMonitorModelTests.cs`, `FightSimulationTests.cs`, `ReplayLaneLayoutTests.cs`.

**Interfaces (produces):** `void MissionMonitorModel.WatchFight(int swarm, WorldSnapshot, ContentCatalog)`; `void MissionReplay.KeepSpeedOf(MissionReplay other)`;
`const int ReplayLaneLayout.SwarmLine = 24`, `static int SwarmLineIn(int bodyHeight)`.

- [ ] `AnotherOfTheTwenty_PlaysFromItsLaunch_WithItsOwnLanesAndReasons_AtTheSpeedChosen`, and the pick is cleared
- [ ] `WatchingAnother_IsNoSecondSimulation`: `Simulated` still holds one
- [ ] `WatchFight_DoesNothing_OutsideTheTwenty_OrOverAnotherReplay`
- [ ] `TheStrip_GoesLast`: with room for the strip and not the lanes, the strip stands
- [ ] Commit `feat: any of a simulation's twenty fights can be watched`

### Task 4: The screens

- [ ] `LaunchHoloscreen`: `RenderFlown` draws `Readout`; the band's sentence is written on every render; the kinds are rebuilt when they change; a fight's site says `SiteRocks`
- [ ] `SwarmStrip`: the twenty as small numbered buttons, coloured by outcome, each with its `Compared` as tooltip, the one playing pressed; then `Words`, clipped, whole in its tooltip
- [ ] `MissionReplayView.Place` stands it over the picture; the panel hears the press and calls `WatchFight`
- [ ] Build; the game run with a fight home: setup, another program, run, another swarm, the narrow and the short console; screenshots looked at
- [ ] Commit `feat: the screens show a fight's twenty swarms`

### Task 5: The documents

- [ ] The spec's status and *What is built* 2; the fight spec's Decision 17; the trip simulation spec, a dated note at Decision 4; the GDD (§5.12, §5.13, glossary, revision note); `mission-monitor.md`; the nested notes; this plan's status
- [ ] Commit `docs: a fight can be simulated, and what is owed`

## As built

- The site's line in the rail is `20 SWARMS · 3 DRONES MET`. The first wording was longer than the rail and was cut in its last word.
- The bots' broken parts read `12 BOT PARTS BROKEN`. `BROKE 12 PARTS` read as what the crew did to the drones, which turned the number round.
- Checked in the game on a throwaway copy, with fighters added to the scenario: a real fight's SIMULATE, another program, a mining trip's field and back,
  RUN, another swarm, its report, a console dragged short, and a window of 1280 by 720. Taking the shipped fighter's first rule out moved the twenty.

## Owed at the end

The `Medium` and `Slow` tests and `tools/replay-diff.sh`, parked until mid-January 2027. A comment on #132 that says what this leaves it, on the owner's word.
