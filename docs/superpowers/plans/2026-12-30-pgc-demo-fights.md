# The PGC Demo's Fights Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built, 2026-12-31, but for the owner's run by hand (Task 13). What came of it: `docs/reviews/2026-12-31-pgc-demo-rehearsal.md`.

**Goal:** the ten-minute demo loses a fight, finds out why, fixes one line and wins; and a ten-minute video of it carries the presenter's words as subtitles.

**Architecture:** the `campaign` scenario gains two bots and a start seed, both content. The demo stays one list of `Beat`s with one playthrough, whose recorded
checkpoints and autopilot follow it. The video is the autopilot's own run at a talking pace: it writes a subtitle file as it plays, and a script burns that in.

**Tech Stack:** C# / .NET 8, NUnit 4.5.1, Godot 4.7.1; Python 3.12 with the installed `imageio_ffmpeg` for the video only.

**Spec:** `docs/superpowers/specs/2026-12-30-pgc-demo-fights-design.md`. The video is the owner's later request (2026-12-30): "then make a rehearsal 10 minutes
video with subtitles what should we say".

## Why

Today's demo shows no failure, and nothing of the fights is in it.

## Global Constraints

- Branch `claude/pgc-demo-combat`. Nothing is pushed or published without the owner's word.
- Kernel: whole numbers only; `Content` names nothing of `Trips`. The save version does not move.
- Conversion ratios, a trip's yield and the opening stock do not change. Sandbox opens as it did, apart from a scan of 300 ticks.
- Story words are written in `docs/design/story.md` §2 first and copied to the code.
- Quick tests only: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow&TestCategory!=Medium"` ("**the quick tests**" below). `Medium`, `Slow` and
  `tools/replay-diff.sh` are parked until mid-January 2027; the pull request says they are owed.
- One Godot at a time, in the background, and nobody touches the mouse while it rehearses. `GODOT` is the console exe of 4.7.1; set `MSBUILDDISABLENODEREUSE=1`.
- Every commit ends with `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.

## Review Focus

1. A player wins the first fight: the lesson must not finish by itself or say "they came home with nothing". (Tasks 5 and 7)
2. A player loses both fighters: the beat still ends, after building and scanning again. (Task 7)
3. A player changes 30 % to 10 % instead of deleting the line: the step ticks, since the bots no longer run early. (Task 6)
4. F5 or F6 into the lesson: the briefing has the right wording straight after the jump, before the first tick. (Task 7)
5. The coordinates run out before the launch: the beat asks for another scan instead of standing still. (Task 7)

---

### Task 1: Today's demo, kept

**Files:** none in the repository. Creates `build/kept/2026-12-30-miners/` (gitignored).

- [ ] **Step 1:** `git diff --stat master -- src dimenship tools tests` prints nothing, so this is `master`'s demo.
- [ ] **Step 2:** Export with `tools/export-demo.sh`, then `build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`. Expected: thirteen `ok` lines, exit 0.
- [ ] **Step 3:** `tools/rehearse.sh build/rehearsal/kept-miners --movie`, in the background. Expected: exit 0, or 1 with findings that are only reveal times. Exit 2 stops here.
- [ ] **Step 4:** Copy `build/windows` and the video into `build/kept/2026-12-30-miners/`. Start the copy once from there with `--verify-checkpoints`: thirteen `ok`.

### Task 2: A based scenario may give bots and a start seed

**Files:**
- Modify: `src/Dimenship.Core/Content/Json/ContentFiles.cs`, `JsonContentSource.cs`, `JsonContentSource.Vessel.cs`, `Scenario.cs`; `src/Dimenship.Core/State/ScenarioSeeder.cs`; `src/Dimenship.Core/Simulation/SimulationEngine.cs:93`; `dimenship/content/CLAUDE.md`
- Test: `tests/Dimenship.Core.Tests/Content/ScenarioBotLoaderTests.cs`, `tests/Dimenship.Core.Tests/State/ScenarioSeederTests.cs`

**Interfaces — produces:**
- `ScenarioFile.StartSeed` (`long?`, JSON `startSeed`, 1 or more, allowed with or without `basedOn`)
- `Scenario.StartSeed` (`ulong?`, init, null by default)
- `ScenarioSeeder.Seed(ContentCatalog, Scenario, ulong? seed = null)` and `SimulationEngine.NewGame(ContentCatalog, Scenario, ulong? seed = null)`: `seed ?? scenario.StartSeed ?? DefaultSeed`

- [ ] **Step 1: Failing tests.**
  - `BotsBesideBasedOn_AreAboardThatScenario_AndNotItsBase`: the based scenario's `Bots` has the one given, the base's is empty.
  - `ABasedScenarioWithNoBots_KeepsItsBases`.
  - `ABotBesideBasedOn_IsHeldToTheBasesHangar`: `"hangar": "hold"` is refused at `bots[0].hangar` with `'hold' is no dock's hangar`, reported in the based scenario's file; a fourth bot in the three-place hangar at `bots[3]`.
  - `AStartSeed_IsWhatANewGameStartsOn`: `Seed(catalog, scenario with { StartSeed = 91 }).Random` equals `Seed(catalog, scenario, 91).Random` and differs from `Seed(catalog, scenario).Random`; a seed passed wins over the scenario's.
  - `AStartSeedOfZeroOrLess_IsRefused` at `startSeed`.
- [ ] **Step 2:** Run them; they fail to compile or on the refusal of `bots`.
- [ ] **Step 3: Implement.** Take `("bots", …)` out of `VesselFields`. Move `Bots()`, `BuildOf` and `CheckHangarHolds` out of `VesselLink` into one static `LinkBots(catalog, file.Bots, hangars, storages, read)` that `VesselLink` and `WithCampaign` both call: two copies would drift. `WithCampaign` applies bots, seed and `unfinished`. Bots given replace the base's.
- [ ] **Step 4:** The quick tests pass. Update the `basedOn` paragraph of `dimenship/content/CLAUDE.md` and the doc comment on `ScenarioFile.BasedOn`.
- [ ] **Step 5:** Commit `feat: a campaign may open with bots and a seed of its own`.

### Task 3: A bot the story keeps back cannot be refitted

**Files:** Modify `src/Dimenship.Core/Orders/OrderPlanner.cs` (`RefitFault`); test `tests/Dimenship.Core.Tests/Simulation/LockedFightTests.cs`, `tests/Dimenship.ShellModel.Tests/RoboticsScreenTests.cs`

- [ ] **Step 1: Failing tests.**
  - `AFighterAboardBeforeFightsOpen_IsNotRefitted`: with `Set(Fighting)` in the hangar, a refit to `Set(Mining)` is refused, planned and placed, with `Pulse Gun Mk1 is closed until the story reaches it.`; after `RecordStoryFlag("ship_wreck")` its refusal is null.
  - In `RoboticsScreenTests`, `AFighterTheStoryKeepsBack_IsOnTheRoster_AndItsCardOffersNothingOfAFight`: selecting it gives a card, no choice listed for any socket is a closed fitting, and `Press()` sends no command.
- [ ] **Step 2:** Run them; the first fails because the refit is planned.
- [ ] **Step 3:** In `RefitFault`, ask `world.FaultOf(refit.To) ?? world.FaultOf(bot.Build)`. Fix in the screen's model only what the second test finds.
- [ ] **Step 4:** Quick tests pass. Commit `feat: a bot the story keeps back is seen and not refitted`.

### Task 4: F8 waits for a scan

**Files:** Modify `src/Dimenship.ShellModel/Demo/FastForward.cs`; test `tests/Dimenship.ShellModel.Tests/FastForwardTests.cs`

- [ ] **Step 1: Failing tests.** `FastForward_RunsAScan_ToItsEnd`: with only a scan under way, `SomethingUnderWay` is true and `Run` returns on the tick `Snapshot.Computer!.Scan` becomes null. `AScanEndingWhileACraftIsAway_DoesNotEndTheWait`, as for an order. `AScanThatStandsStill_IsNotWaitedFor`: `ScanReading.Runs` false is nothing under way.
- [ ] **Step 2:** Run; they fail. **Step 3:** Implement beside `Running(...)`, after the check for a mission under way.
- [ ] **Step 4:** Quick tests pass. Commit `feat: fast-forward waits for a scan`.

### Task 5: A beat may record several flags and choose its words

**Files:** Modify `src/Dimenship.ShellModel/Demo/Beat.cs`, `PublisherDemo.cs`, `DemoPlaythrough.cs`; `dimenship/scripts/ui/demo/{DemoOverlay,BriefingPanel}.cs`; test `tests/Dimenship.ShellModel.Tests/{DemoDirectorTests,PublisherDemoTests}.cs`

**Interfaces — produces:**
- `Beat.RecordsFlags` (`IReadOnlyList<string>`, empty by default) replaces `RecordsFlag`; `IReadOnlyList<string> FlagsToRecord(WorldSnapshot)` replaces `FlagToRecord`, in the order written, without those already recorded.
- `sealed record BodyWhen(Func<WorldSnapshot, bool> Holds, IReadOnlyList<string> Body)`; `Beat.OtherBodies` (`IReadOnlyList<BodyWhen>`, empty by default); `IReadOnlyList<string> Beat.BodyOn(WorldSnapshot)`: the first that holds, else `Body`.
- `BriefingPanel.Bind(Beat beat, IReadOnlyList<string> body)`.

- [ ] **Step 1: Failing tests.** `TwoFlagsOnOneBeat_AreRecordedInOrder_AndNeverTwice`; `ABodyIsChosenByTheWorld_AndTheFirstThatHoldsWins`. Extend the story-document test to read every `OtherBodies` body too.
- [ ] **Step 2:** Run; fail to compile. **Step 3:** Implement. The overlay chooses the body once, as the view is swapped, from the same snapshot it hands the director, so a briefing never changes while it is read.
- [ ] **Step 4:** Quick tests pass and `dotnet build dimenship/Dimenship.csproj` succeeds. Commit `feat: a beat records several flags and words itself by the world`.

### Task 6: What the lesson is ticked by

**Files:** Modify `src/Dimenship.ShellModel/Missions/MissionMonitorModel.cs`, `Demo/Beat.cs` (`ShellFacts`), `Demo/PublisherDemo.cs`; create `src/Dimenship.ShellModel/Demo/HurtFighter.cs`; test `MissionMonitorModelTests.cs`, `PublisherDemoTests.cs`, `DemoDirectorTests.cs`

**Interfaces — produces:**
- `MissionMonitorModel.AskedAFightWhy` beside `AskedACrewWhy`, which from now on is a mining crew's only. A fight is a trip whose `Run.Swarm` is not null.
- `ShellFacts` gains `bool AskedFightWhy`, `bool TriedFight`.
- `static bool HurtFighter.StaysInTheFight(FacilityProgram program)`
- `static IReadOnlyList<FacilityProgram> PublisherDemo.OwnFighterPrograms(WorldSnapshot)`, `static bool PublisherDemo.TriesTheFight(SimulatedTrip)`, `static IEnumerable<MissionState> PublisherDemo.TaughtFights(WorldSnapshot)`

- [ ] **Step 1: Failing tests.**
  - `APickOnAFightsReplay_AsksAFight_AndNoMiners`, and the other way round.
  - `StaysInTheFight`, by cases: Basic Fighter false; Basic Fighter less its first step true; with `< 10 %` true; with `< 16 %` false; `if armour >= 30 % then exit, else retreat` false; the shipped Stand Off, which goes home under 15 %, true; a program with a bare `retreat` false.
  - `ASimulationOfTheTaughtCrew_IsTheTry`: true for twenty fights whose every copy stays in the fight; false with one copy on the shipped program; false for a mining trip.
  - `ATaughtFight_IsOneThatLandedScrap_OnAProgramThatStays`: a delivered fight with `Run.LandedScrap` counts at the Ship Wreck and at the Lost Freighter; one flown on the shipped program does not count, even won.
- [ ] **Step 2:** Run; fail. **Step 3: Implement.** `HurtFighter` runs `RuleRunner` over an `IProgramCycle` stub with an enemy as target and every fact false, once for each `ArmourPercent` from 15 to 100. It is false when the last `SetTactics` reached at any of them is `retreat`. It asks what the program does and not how it is written. **15 and not 0 is my call**: Stand Off ships with a retreat under 15 % and wins, and a lesson that refused it would teach that it was wrong.
- [ ] **Step 4:** Quick tests pass. Commit `feat: the shell knows a fight was asked about, and a program that no longer runs`.

### Task 7: The new beats, end to end

**Files:**
- Modify: `dimenship/content/scenarios/campaign.json`, `catalog/computers.json`, `manifest.json`; `docs/design/story.md` §2; `src/Dimenship.ShellModel/Demo/{PublisherDemo,DemoPlaythrough}.cs`; `docs/design/balance.md:171`
- Re-record: `dimenship/demo/checkpoints/`
- Test: `PublisherDemoTests`, `DemoPlaythroughTests`, `DemoCheckpointsTests`, `DemoCheckpointFileTests`, `DemoArtTests`, `ScanWordsTests` (all in `tests/Dimenship.ShellModel.Tests`); `ShippedScenarioTests`, `SiteScanTests`, `LostFreighterTests`, `ShipWreckTests` (kernel)

**Content:** `campaign.json` gains `"startSeed": 91` and two bots in `hangar`, frame `hauler`, purposes `mining` then `combat`. `scan.workTicks` 600 → 300. `contentVersion` 0.12.0 → 0.13.0.

**The beats, in order** (demo: the first thirteen, `DemoEnds` stays `reply`; the campaign's three follow):
`intro`, `build_pad` (1), `rift` (2), `automate_pad` (3), `lawyer`, `evidence_bot` (4), `watch` (5), `lead`, `answer`, `prepare` (6), `ship_wreck` (7), `fix_fighters` (8), `reply`, `second_miner` (9), `tune_miners` (10), `share_field` (11). `extraction_bot` and `scan` go.

| Beat | Steps | Reads |
|---|---|---|
| `prepare`, records `recon`, `ship_wreck` | Central Computing is scanning · The miner is sent out again · Two bots carry a weapon · A ship wreck is found · The craft is home | scan or location; a Rift trip launched at or after the lead; `Fighters >= 2`; location; that trip delivered |
| `ship_wreck` | The fighters are sent to the ship wreck · The craft is home | any trip there; one delivered |
| `fix_fighters` | 1 Central Computing scans for another place to fight · 2 See why they came home (*Suggested*) · 3 Every fighter keeps a program of yours · 4 It no longer runs at 30 % armour · 5 Try it on twenty swarms (*Suggested*) · 6 A crew comes home with scrap · 7 Mara's reply arrives (*Awaited*) | 1: a scan under way, or a location `Good` or `Taken`; 2 to 6: Task 6 |
| `second_miner` | today's `prepare`, unchanged | `Miners >= 2`, `CrewTrips` |
| `tune_miners` | today's, less *Mara's reply arrives* | |

`public const bool SecondFightRequired = true;` steps 1 and 6 are `Suggested: !SecondFightRequired` (spec, Decision 12).

**The words:** spec Decision 7, copied to `story.md` first. Variants of `fix_fighters`, by the last delivered fight, first that holds: won (`FightBill.IsWon`) → the spec's second wording; exactly one drone left and nothing landed → the default body; nothing landed → *They came home with nothing.* and the rest; otherwise → *They came home early.* and the rest (my call: scrap may land from a fight that was left). `second_miner`'s briefing (my draft): *Mara has the case, and the hearing is a month away out here. Metal is what I can make of a month. Build a second miner and send both to the Rift.*

**Hints:**
- scan: `Click Central Computing and press SCAN FOR SITES.` · miner: `LAUNCH on Launch Pad 1: MINING, the Shallow Rift, one bot.` · fighter: `Open Robotics and press NEW BOT. Beside COPY OF, press your fighter's name, then ASSEMBLE and CONFIRM ASSEMBLE.`
- fight: `LAUNCH to COMBAT with both. If the coordinates have run out, scan again.`
- lesson: `On EVENTS, press REPLAY on the fight's line. Then press the lane of the bot that left first, where it turns back.` · `On Programs, pick Fighting drones under BOTS and change a block: that makes your copy, and the fighters in the hangar keep it.` · `Press REMOVE on IF armour is < 30 %, then APPLY.` · `Press SIMULATE, then RUN SIMULATION. Nothing is sent.` · `LAUNCH to COMBAT with both. If nobody comes home, build again and scan again.`

- [ ] **Step 1: Failing tests.** Update the beat list, numbers, titles, steps and checkpoint stems (`00-intro`, `01-build_pad`, `02-rift`, `03-automate_pad`, `04-lawyer`, `05-evidence_bot`, `06-watch`, `07-lead`, `08-answer`, `09-prepare`, `10-ship_wreck`, `11-fix_fighters`, `12-reply`). `Campaign_IsTheDefaultVessel…` also asserts the two bots and that Sandbox has none and no seed. The test that played the demo in Sandbox runs on `Campaign with { StoryLocks = false }`, since Sandbox has no miner and no director. New:
  - `TheWait_Scans_Mines_AndBuilds_AtOnce`: after the first tick of `prepare` a scan, a Rift trip with one bot and a combat order are all under way.
  - `TheSecondFighter_IsACopyOfTheFirst`.
  - `ACrewThatWonTheFirstFight_StillHasTheLesson_InOtherWords`: the won wording rises, and the beat does not end until a crew flew the changed program home with scrap.
  - `ACrewLostAtTheShipWreck_IsBuiltAgain_AndTheLessonEnds`, from today's `ACrewLost…`.
  - `CoordinatesThatRanOut_AreScannedForAgain`: on `ship_wreck` with an obsolete location, the playthrough scans and the beat ends.
  - `TheLessonsCheckpoint_OpensOnTheDemosWords`: `BodyOn` of the snapshot loaded from `11-fix_fighters`, before any tick, says *One drone was left*.
- [ ] **Step 2:** Run; they fail.
- [ ] **Step 3: Story and beats.** `story.md`, then content, then `PublisherDemo`, class comment included.
- [ ] **Step 4: Playthrough.** `prepare`: `StartScan`, launch, copy of the fighter, in that order as each is possible. `ship_wreck`: launch both; scan or build again when it must. `fix_fighters`: `StartScan`, then ask why, teach (`ProgramEditor.Remove` on Basic Fighter's first step), simulate, then launch both. A recovery keeps the moves today's `ship_wreck` has. `second_miner` takes today's `prepare` moves.
- [ ] **Step 5:** Record: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`. Expected: thirteen lines.
- [ ] **Step 6:** Quick tests pass. A kernel test that broke only on 600 ticks or on an empty campaign hangar takes the new value; any other failure is looked into and not adjusted. Commit `feat: the demo loses a fight and fixes the reason`.

### Task 8: The seed keeps its promise, and Mara's clock

**Files:** Create `tests/Dimenship.ShellModel.Tests/DemoFightsTests.cs`; modify `PublisherDemo.cs` (`ReplyLagTicks`, `PresenterTicks` and their comments), `campaign.json` if the seed moves

- [ ] **Step 1: Write the test** `TheDemosFights_AreTheOnesItTells`, on one demo playthrough, with this message on every assertion: `the campaign's startSeed no longer gives the demo its fights; try another (513 of 3,000 did on content 0.12.0)`. Whether a fight was won is read through `FightTotals.Of(...).Won`, which is public. Fight 1: not won, `Lost` false, no outcome broken, two or more drones down, `Landed == 0`. The same field and crew with the first step removed: won. Twenty swarms: more won taught than as flown, and more broken. Fight 2: won, `LandedScrap`, and it found `circle`.
- [ ] **Step 2:** Run it. If it fails on the seed, search 1 to 3,000 in a throwaway program outside the repository, and take the lowest that passes.
- [ ] **Step 3: The clock.** `ReplyLagTicks` = fight 2's landing less the lead's tick, plus `PresenterTicks`, plus 30, rounded up to ten. Keep `PresenterTicks` at 320 until Task 11 measures it. Rename the test `ThePlaythrough_BringsTheTaughtCrewHome_BeforeMarasReply` only if its crew is no longer named so.
- [ ] **Step 4:** Record the checkpoints again, quick tests pass, commit `test: the demo's seed is held to the two fights it is for`.

### Task 9: The autopilot plays it

**Files:** Modify `dimenship/scripts/rehearsal/Autopilot.cs`, `dimenship/scripts/rehearsal/CLAUDE.md`, `src/Dimenship.ShellModel/Demo/Rehearsal/RehearsalReport.cs`; test `RehearsalTests.cs`

- [ ] **Step 1: Failing test.** `D1` is eleven rows, 0 to 10, summing to 600,000 ms, every demo beat in exactly one: intro 30 s; build_pad 30; rift 75; automate_pad 45; lawyer 30; evidence_bot 30; watch+lead+answer 105; prepare 60; ship_wreck 45; fix_fighters 105; reply 45.
- [ ] **Step 2:** Implement `D1`; the test passes.
- [ ] **Step 3: The moves.** Drop `extraction_bot`. `prepare`: Central Computing, SCAN FOR SITES; the launch with one bot; NEW BOT, COPY OF the fighter by name, ASSEMBLE, CONFIRM; F8 until the beat ends. `ship_wreck`: COMBAT, SHIP WRECK, both bays, CONFIRM; watch it. `fix_fighters`: scan; EVENTS, REPLAY, the lane of the first bot to leave at its last mark; Programs, Fighting drones under BOTS, REMOVE on the armour's IF, APPLY; SIMULATE, read, RUN SIMULATION; COMBAT with both; F8 to the reply. A press is held to the step it must tick, as the miners' presses are, and waits on the beat's own id, not `MinersLesson`.
- [ ] **Step 4:** `dotnet build dimenship/Dimenship.csproj` and the quick tests pass. Commit `feat: the autopilot rehearses the fights`.

### Task 10: The words to say, and subtitles written as it plays

**Files:** Create `src/Dimenship.ShellModel/Demo/Rehearsal/{PresenterLines,SubtitleTrack}.cs`, `tests/Dimenship.ShellModel.Tests/PresenterLinesTests.cs`; modify `DemoGlance.cs` (`PresenterPace`), `RehearsalArguments.cs`, `Autopilot.cs`, `docs/publisher-demo-rehearsal-sheet.md`

**Interfaces — produces:**
- `sealed record PresenterLine(string BeatId, string? Step, string Words)`; `Step` is the start of an autopilot move's words, null for as the beat's glass has settled. `long Ms` = words × 400 (150 words a minute), at least 1,500.
- `PresenterLines.All`, in the order said.
- `sealed class SubtitleTrack`: `void Say(PresenterLine line, long atMs)`, `long BusyUntilMs`, `string ToSrt()` (UTF-8, `\n`, a line split into cues of at most two rows of 48 characters by sentence, then by comma).
- `PresenterPace.Talk = new(9_000, 6_000, 1_500, Speaks: true)`, chosen by `--rehearse-pace talk`.

**The lines** (drafts, the owner's to change; the sheet's *What to say* holds the same words):

| Beat | When | Words |
|---|---|---|
| build_pad | glass | He left with the ship half built. At home every section needed cranes and weeks. Here it weighs nothing, and the machines aboard can finish it. |
| build_pad | press BUILD | I place an order. The factory makes the parts and a line carries them across. I supervise. I do not place each piece. |
| rift | glass | This is the loop the game stands on. I send a machine somewhere I cannot go, and what it brings back pays for the next one. |
| rift | watch the trip | I cannot steer it once it leaves. What you see is the simulation, not an animation played over it. |
| rift | read the event log | And it is not a camera. Only the bots' logs come back, and the monitor redraws the trip from them. The art and the music are placeholders. |
| automate_pad | glass | I have just done that by hand, and I do not want to do it again. So I tell the pad: if you carry cargo, unload it. |
| automate_pad | press APPLY | That is a program, two lines of it. What you read there is what runs. |
| evidence_bot | glass | She has a clip of me in that corridor, and I have my word. But in a stratum that runs a day behind, that night has not happened yet. |
| evidence_bot | press the TOOL box | It needs a camera. And the next part makes it pass for a ceiling light. |
| watch | press CONFIRM LAUNCH | It was never going to fight anything. Its whole job is not to be seen. Count the lights: one of them is mine. |
| lead | glass | She is alone. In the clip they have at home, I am walking beside her. |
| answer | glass | It is not proof. Every record can be forged; that is how I was framed. What a person saw cannot be. So the bot brings back who to ask. |
| prepare | glass | Her answer takes an hour at home and more than a day here, and that time is mine. |
| prepare | press CONFIRM ASSEMBLE | The computer looks for a wreck, the miner flies, the factory copies my fighter. Three orders, and the ship works by itself. |
| ship_wreck | glass | Now something that fights back. |
| ship_wreck | watch the fight | I gave my orders before they left. From here I can only watch. |
| fix_fighters | glass | Three drones down, one left, and they came home with nothing. I was not there, so I ask. |
| fix_fighters | press the lane | Go home if armour is under thirty percent. They were not beaten. I told them to run. |
| fix_fighters | press REMOVE | So I take that line out. |
| fix_fighters | read the simulation | Before I risk them again, the computer flies twenty swarms. Twelve wins of twenty as they were. Twenty of twenty now. And ten broken parts where there were none: it has a price, and I see it before I pay it. |
| fix_fighters | press CONFIRM LAUNCH | The same bots, the same guns, one line less. |
| fix_fighters | read the report | They won. And they bring back more than metal: the way the drones fly. My fighters can learn it. |

Nothing is said over the intro, the lawyer's messages or Mara's reply.

- [ ] **Step 1: Failing tests.** `EveryLine_IsOfABeatOfTheDemo`; `TheLinesOfARow_FitItsTarget` (sum of `Ms` for each `D1` row within the row's target); `EveryLine_IsInThePresentersSheet`; `TheNumbersSaid_AreTheSimulations` (12, 20 and 10 against `SimulatedFights` of the playthrough's first fight); `TwoLines_NeverOverlap`; `ASubtitleFile_IsNumbered_AndTimedInItsOwnForm` against `1\n00:00:01,000 --> 00:00:03,400\n…\n\n`.
- [ ] **Step 2:** Run; fail. **Step 3:** Implement the types, and the sheet: the new beat table, these lines, the F5 warning about an extra mining trip, and the cuts of the spec's Decision 12.
- [ ] **Step 4: The autopilot.** Only at a pace that speaks: before a move with a line it waits until `BusyUntilMs`, then calls `Say`; before ENTER closes a glass it waits the same. It writes `subtitles.srt` beside `report.md`. Times are the movie's own, from the process's first frame (`Engine.GetProcessFrames()`), and not the log's, which starts at the intro.
- [ ] **Step 5:** The Godot project builds, quick tests pass, commit `feat: a rehearsal can speak the presenter's words as subtitles`.

### Task 11: Export, rehearse, correct

- [ ] **Step 1:** Export; `--verify-checkpoints`: thirteen `ok`, exit 0.
- [ ] **Step 2:** `tools/rehearse.sh build/rehearsal/pgc-1` in the background. Expected: total at or under 10:00, no row over its target, exit 0. Reveal-time findings alone are reported and not chased.
- [ ] **Step 3:** Look at a still of each new beat for text cut off or covered.
- [ ] **Step 4:** Set `PresenterTicks` from the run, by its comment's own rule. If it moves, repeat Task 8's Step 4 and this task.
- [ ] **Step 5:** Press F5, F6, F7 and F8 once in each of `prepare`, `ship_wreck` and `fix_fighters`, by the test or the console that already does so for today's beats.
- [ ] **Step 6:** Write `docs/reviews/2026-12-30-pgc-demo-rehearsal.md` (dated the day of the run): the table, the findings, what is owed. Commit.

### Task 12: The ten-minute video with subtitles

**Files:** Create `tools/subtitle-video.py`; modify `tools/rehearse.sh` (`--talk` adds `--rehearse-pace talk`), `docs/publisher-demo-rehearsal-sheet.md`

**Interface:** `python tools/subtitle-video.py RUN_DIR` reads `RUN_DIR/dimenship-demo.avi` and `RUN_DIR/subtitles.srt`, and writes `RUN_DIR/dimenship-demo-subtitled.mp4` with ffmpeg from `imageio_ffmpeg` (H.264, CRF 20, AAC). It runs ffmpeg inside `RUN_DIR` with bare file names, because the subtitles filter misreads a drive letter's colon. A missing file is named and the exit is 2.

- [ ] **Step 1:** Write the script. Try it on ten seconds: a short clip cut from Task 1's video with a two-cue file. A still at the first cue shows its words.
- [ ] **Step 2:** `tools/rehearse.sh build/rehearsal/pgc-video --movie --talk` in the background. At 1920x1080 ten minutes are about 2.1 GB of AVI, and the disk has 530 GB free. If the file is unreadable past 2 GB, record at 1280x720.
- [ ] **Step 3:** The length is 9:30 to 10:00. Only the three numbers of `PresenterPace.Talk` are moved to get there, and the run repeated.
- [ ] **Step 4:** Burn the subtitles in. Take a still inside every cue and read them: the words are whole, cover no control the presenter presses, and are said over the right picture.
- [ ] **Step 5:** Commit the script and the sheet's line on it. The video stays in `build/`, and the owner gets the MP4 and the `.srt`, which can be edited and burned in again without a new recording.

### Task 13: The branch's review and the owner's run

- [ ] **Step 1:** One review of the whole branch; fix what is real.
- [ ] **Step 2:** Quick tests, `--verify-checkpoints` and one last clean rehearsal on the final commit. Mark the spec and this plan `Built`, and say in both what is owed.
- [ ] **Step 3:** The owner plays it by hand with the sheet, and corrects the words and targets. **11 January: the owner chooses the build.**
