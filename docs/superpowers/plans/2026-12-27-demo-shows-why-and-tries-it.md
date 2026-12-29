# The demo asks the trip why, and tries the answer before it flies: Implementation Plan

Status: Built, 2026-12-27, on `claude/demo-beat-9-c1289e`, and merged with what `master` and the simplification round brought since on 2026-12-29.
*As built*, at the end, says what differs and what is left.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Beat 9 of the publisher's demo (`tune_miners`) runs why, change, try, fly: the replay names the rule that made
the two-bot trip slow, and a Simulation of the taught program on the same rocks is read before the real trip flies.

**Architecture:** Nothing new is built in the replay, the lanes, the sentence or the Simulation. The Missions model
remembers two facts for its world (a bot was asked why, a Simulation was run), the demo's director is handed them beside
the fitted camera, and `tune_miners` gains two suggested steps that tick on them. The playthrough plays both through the
models, the autopilot through real clicks.

**Tech Stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1 for the shell and the rehearsal.

**Spec:** `docs/superpowers/specs/2026-12-27-demo-shows-why-and-tries-it-design.md`. Read it first; "Decision N" below is
one of its. Also read the root `CLAUDE.md` and the nested notes of every folder a task opens.

## Why

The demo was last changed before the Simulation, the lanes and the sentence existed, so a publisher sees none of them, and
the presenter explains by word of mouth what the game can now show. PGC is the occasion.

## Global constraints

- **`src/Dimenship.Core` is not touched**, nor `dimenship/content`, nor the save. `git diff --stat origin/master --
  src/Dimenship.Core dimenship/content` is empty at the end.
- **Nothing changes in what a replay, its lanes, its sentence or a Simulation do.** They gain only what a task names: two
  remembered facts on the model, and read-only places for the autopilot to press.
- Every word on screen is the spec's, copied: the two steps' texts and hints (Decision 2), the briefing's body (Decision 4).
- **The autopilot opens nothing by code** (the spec's anti-goal). Every new move is a pushed press on a control or a place.
- **No rehearsal is run again to get a clean one.** Every run of the final build is kept and reported.
- One Godot process at a time on this machine. The Godot console exe is named in the memory file
  `godot-console-exe-path.md`; it is not on PATH.
- No measurement or retune of the economy. The only numbers this plan moves are the demo's own: `PresenterTicks`,
  `ReplyLagTicks` and the rehearsal's rows.
- Commits follow the root `CLAUDE.md`: a prefix, a lowercase sentence about behaviour, a prose body, and
  `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`. Commit on the branch; push and open a pull request only when
  the owner says so.
- After every edit: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow&TestCategory!=Medium"` for the suites
  touched. Before the last commit: `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"`.

## Review focus

Each has a test or a look-at-it check in the task named.

1. **A step ticked while the vessel is paused.** A pick and a Simulation send no command, so no snapshot follows them. The
   checklist must tick at once, as it does for the camera (Task 4).
2. **A Simulation that does not try the lesson.** One copy on the taught program and one on the shipped one, or a crew on
   the shipped program, must not tick *Try it on the same rocks*; nor may a pick on a simulation's lanes or on a one-bot
   trip's replay tick *See why* (Tasks 1 and 3).
3. **Both suggested steps skipped.** The hints of the steps that must be done show, and the beat ends (Tasks 2 and 3).
4. **A jump.** F5, F6 or F7 opens another world: both facts are forgotten, and a replay open before the jump is gone
   (Task 4, in the built game).
5. **Six lines and two hints in the checklist** at 1920x1080 and at the smallest window the demo supports, beside the
   inspector (Task 4, in the built game).

---

### Task 1: The Missions model remembers that a crew was asked why, and every Simulation run

**Files:**
- Modify: `src/Dimenship.ShellModel/Missions/MissionMonitorModel.cs`
- Test: `tests/Dimenship.ShellModel.Tests/MissionMonitorModelTests.cs`

**Interfaces, produced:**

```csharp
/// True once a bot was picked on the replay of a flown trip of two bots or more that has lanes. Kept for the world.
public bool AskedACrewWhy { get; private set; }

/// Every trip OpenSimulation was handed, in order, kept after its replay closes. Kept for the world.
public IReadOnlyList<SimulatedTrip> Simulated { get; }
```

`PickLane` sets the first when the pick is accepted, `Simulation` is null and the replay's mission flew two bots or more.
`OpenSimulation` adds to the second. `EndReplay` clears neither. Doc comments say why they outlast the replay: the
demo's director asks after the press, and a step must last once it holds.

- [x] **Step 1: Write the failing tests.** `APickOnAFlownCrewsReplay_IsRemembered_AfterTheReplayCloses`,
  `APickOnAOneBotTripsReplay_IsNotAskingACrew`, `APickOnASimulationsLanes_IsNotAskingACrew`,
  `APickThatNamesNoLane_IsNotRemembered`, `EverySimulationRun_IsKept_InTheOrderRun`,
  `ASimulationRun_IsKept_AfterAnotherReplayOpens`. Use the file's own helpers for a two-bot trip home and a simulated
  trip (`MissionMonitorModelTests.cs` near line 626).
- [x] **Step 2:** Run them; they fail to compile.
- [x] **Step 3:** Implement.
- [x] **Step 4:** Quick tests of `Dimenship.ShellModel.Tests` pass.
- [x] **Step 5:** Commit: `feat: the missions model remembers a crew asked why and every simulation run`.

### Task 2: The director takes the shell's facts, and a suggested step never hides a hint

**Files:**
- Modify: `src/Dimenship.ShellModel/Demo/Beat.cs`, `DemoDirector.cs`, `DemoPlaythrough.cs` (its two calls)
- Test: `tests/Dimenship.ShellModel.Tests/DemoDirectorTests.cs`, `PublisherDemoTests.cs` (its seven uses of `cameraFitted`)

**Interfaces, produced:**

```csharp
/// What only the shell can say of the player's doings (Decision 3). default is nothing done.
public readonly record struct ShellFacts(bool CameraFitted = false, bool AskedWhy = false, bool TriedLesson = false);

public sealed record DemoState(WorldSnapshot Snapshot, long? LeadSubmittedAt = null, ShellFacts Facts = default)
{
    public bool CameraFitted => Facts.CameraFitted;   // so the evidence beat's objective reads as it does
}

// DemoDirector
public bool Observe(WorldSnapshot snapshot, ShellFacts facts = default);
public bool WouldTick(WorldSnapshot snapshot, ShellFacts facts = default);

// Beat, in place of HintedObjective
/// The steps whose hints stand: the first open step that is not suggested, if it has a hint, and before it every open
/// suggested step that has one. In checklist order. Empty when every step that must be done is ticked.
public IReadOnlyList<int> HintedObjectives(IReadOnlyList<bool> ticks);
```

`HintedObjective` is removed, not kept beside the new one. A step with no hint still shows none, and no later step's hint
stands in for it, as its comment says today.

- [x] **Step 1: Write the failing tests** in `DemoDirectorTests`, over beats built in the test:
  `ASuggestedStepBeforeARequiredOne_ShowsBothHints`, `ASuggestedStepLeftOpenBehindATickedStep_ShowsNoHint`,
  `ARequiredStepWithNoHint_ShowsNone_AndNoLaterHintStandsIn`, `ABeatWithNoSuggestedStep_HintsItsFirstOpenStep` (today's
  behaviour, for every shipped beat), `WithEveryRequiredStepTicked_NoHintStands`,
  `AnObjectiveOnAShellFact_TicksWhenTheFactIsHanded_AndStaysTicked`, `WouldTick_ReadsTheFacts_AndLatchesNothing`.
- [x] **Step 2:** Run them; they fail to compile.
- [x] **Step 3:** Implement, and move every caller in `src/` and `tests/` to `ShellFacts`. The Godot project is Task 4's.
- [x] **Step 4:** Quick tests of `Dimenship.ShellModel.Tests` pass.
- [x] **Step 5:** Commit: `refactor: the demo's director is handed the shell's facts as one, and hints several steps`.

### Task 3: `tune_miners` asks why and tries it, and the playthrough plays both

**Files:**
- Modify: `src/Dimenship.ShellModel/Demo/PublisherDemo.cs`, `DemoPlaythrough.cs`
- Test: `tests/Dimenship.ShellModel.Tests/PublisherDemoTests.cs`, `DemoPlaythroughTests.cs`

**Interfaces, consumed:** Task 1's two members, Task 2's `ShellFacts`.

**Interfaces, produced:**

```csharp
// PublisherDemo
/// The shell's facts for the director, read off the Missions model (null before the panel first opens) and the draft.
public static ShellFacts Facts(ContentCatalog catalog, WorldSnapshot snapshot, BotDesign? draft, MissionMonitorModel? missions);

/// Whether a simulated trip tried the miners' lesson: it has a crew and every copy flew a program that LeavesSmallRocks.
public static bool TriesTheLesson(SimulatedTrip trip);
```

`Facts` is `new(CameraFitted(catalog, snapshot, draft), missions?.AskedACrewWhy == true,
missions?.Simulated.Any(TriesTheLesson) == true)`.

The beat, exactly (Decision 2; the two new hints are new constants beside the others):

| # | Text | Done | Kind | Hint |
|---|---|---|---|---|
| 0 | `See why the last trip was slow` | `d.Facts.AskedWhy` | `Suggested: true` | `On EVENTS, press REPLAY on the trip's line. Then press a mark on a bot's lane, or the lane.` |
| 1 | `Every miner keeps a program of yours` | as now | | `OwnMinerHint` |
| 2 | `It leaves rocks too small to fill a bot` | as now | | `LoadHint` |
| 3 | `Try it on the same rocks` | `d.Facts.TriedLesson` | `Suggested: true` | `Press SIMULATE, under the replay or on Central Computing, then RUN SIMULATION. Nothing is sent.` |
| 4 | `Two miners fly it and come home` | as now | | `TwoMinersHint` |
| 5 | `Mara's reply arrives` | as now | `Awaited: true` | |

The body is Decision 4's paragraph, word for word. The briefing's hint is the five hints in that order, joined by a space.
`DemoPlaythrough` reads `director.Ticks[1]` for "the lesson is not taught yet": that index is now 2.

**The playthrough** keeps one `MissionMonitorModel` for the run (over the vessel's docks, as the panel makes it) and hands
`PublisherDemo.Facts` to every `Observe` and `beforeObserve`. In `tune_miners`:

- before the edit, while step 0 is open: `Open` the latest delivered two-bot Rift trip, then `PickLane(0)`. Reported
  through `pressed` as `REPLAY` and `PICK`.
- after the edit, while step 3 is open: a `SimulationComposer` over a fresh `SimulationSetup` on that trip's id, its trip
  run and handed to `OpenSimulation`. Reported as `SIMULATE` and `RUN SIMULATION`. A composer that offers no trip to run
  throws `InvalidOperationException` with its reason, as a refused command does.
- a new optional parameter `bool tools = true`; false skips both, for the test that the beat ends without them.

- [x] **Step 1: Write the failing tests.**
  - `PublisherDemoTests`: `TuneMiners_HasSixSteps_TwoOfThemSuggested`, `ASimulationOfTheTaughtCrew_TriesTheLesson`,
    `ASimulationWithOneCopyOnTheShippedProgram_DoesNot`, `ASimulationOfTheCrewAsFlown_DoesNot`,
    `TheBriefingsHint_IsEveryStepsHint_InOrder`.
  - `DemoPlaythroughTests`: `ThePlaythrough_AsksTheTwoBotTripWhy_AndTriesTheLessonOnItsField` (both steps tick, in the
    order why, own, leaves, try, fly); `TheSimulationOnTheTwoBotTripsField_ReadsShorterThanFlown`, which asserts the
    trip's `Compared` is exactly `SIMULATED 2:50 · AS FLOWN 3:37 · LANDED 8,000 KG · AS FLOWN 8,000 KG` and the replay's
    first mark is `HM-K8 AND HM-B3 SPLIT ROCK 1: 500 AND 200 KG`; `WithNeitherToolUsed_TheBeatStillEnds` (`tools: false`,
    the last transition is still `reply -> share_field`); `TheToolsChangeNoTick` (the world's tick at every transition
    is the same with `tools` true and false).
- [x] **Step 2:** Run them; they fail.
- [x] **Step 3:** Implement. Every existing test of the playthrough's ticks (`1221`, `1635`, `1799`,
  `ThePlaythrough_BringsTheTaughtCrewHome_BeforeMarasReply`) must pass unchanged: the tools take no game time here.
- [x] **Step 4:** Quick tests pass; then `dotnet test tests/Dimenship.ShellModel.Tests -c Release --filter "TestCategory!=Slow"`.
- [x] **Step 5:** Commit: `feat: the miners' lesson offers the trip's replay and a simulation, and the playthrough plays both`.

### Task 4: The shell hands the facts over, and the checklist draws every hint that stands

**Files:**
- Modify: `dimenship/scripts/ui/demo/DemoPorts.cs`, `DemoHost.cs`, `DemoOverlay.cs`, `PresenterKit.cs`,
  `ObjectiveChecklist.cs`, and `dimenship/scripts/ui/demo/CLAUDE.md`

**Interfaces, consumed:** `PublisherDemo.Facts`, `Beat.HintedObjectives`.

- `DemoPorts.CameraFitted` (`Func<bool>`) becomes `Facts` (`Func<ShellFacts>`). `DemoHost` reads the draft as now and the
  model with `_context.Parked.Find<MissionMonitorModel>()`, never `Get`: asking must not make one.
- `DemoOverlay` keeps the last `ShellFacts` and delivers the snapshot again on any frame they differ, as it does today for
  the camera alone (review focus 1). `PresenterKit` hands `WouldTick` the same reading.
- `ObjectiveChecklist` draws a hint under every step `HintedObjectives` names.

- [x] **Step 1:** Implement. `dotnet build dimenship/Dimenship.csproj` is clean.
- [x] **Step 2: Look at it in the built game** (Campaign with `--presenter`, F7 to beat 9), one Godot at a time, and keep a
  picture of each in `docs/art/trip-simulation/` as `beat9-built-*.png`:
  1. Beat 9's checklist at its start: six lines, the replay's hint and the program's hint both standing.
  2. With the vessel paused: REPLAY from the log, a press on a mark. The first line ticks at once.
  3. The lanes and the sentence are on screen at 1920x1080 in the presenter's layout.
  4. After the edit: the Simulation's hint and the launch's. SIMULATE, the setup reads two times, RUN SIMULATION, the
     fourth line ticks.
  5. A launch takes the space from the simulation's replay; the report's first line reads its two times when home.
  6. Skipping both tools: the hints of the steps that must be done show, and the glass rises when the beat's work is done.
  7. F5 in the beat: both lines are open again and no replay is up.
  8. The checklist at the smallest window the demo supports: nothing is cut or covers the inspector.
  If 3 or 8 fails, stop and report with the picture; do not change the replay's or the checklist's layout rules alone.
- [x] **Step 3:** Add the invariant to `dimenship/scripts/ui/demo/CLAUDE.md` in two sentences with a pointer to the spec.
- [x] **Step 4:** Commit: `feat: the demo's checklist ticks on a replay asked why and a simulation run`.

### Task 5: The autopilot plays the new presses

**Files:**
- Modify: `dimenship/scripts/rehearsal/Autopilot.cs`, `PresenterHands.cs`, `dimenship/scripts/rehearsal/CLAUDE.md`
- Modify, read-only places for it to press: `dimenship/scripts/ui/panels/EventLogPanel.cs`,
  `dimenship/scripts/ui/missions/ReplayLanesView.cs`

**Interfaces, produced:**

```csharp
// PresenterHands: a pushed press and release at a place inside a control, in the control's own coordinates.
public async Task ClickAt(Control control, Vector2 at);

// EventLogPanel: where the link to a trip stands in the log as drawn, in the output's own coordinates, or null
// while it is not on screen.
public (Control Output, Vector2 At)? LinkPlace(MissionId trip);

// ReplayLanesView: where a tick of a lane and a mark of a lane stand, in the view's own coordinates, from
// ReplayLaneLayout and never from numbers of the view's own. Null with no lanes shown.
public Vector2? PlaceOf(int lane, long tick);
public Vector2? PlaceOfMark(int lane, int mark);
```

- [x] **Step 1: Find out how Godot 4.7.1 says where a `[url]` stands in a `RichTextLabel`** (its documentation first).
  If it cannot, stop and report to the owner with what you found: the spec forbids opening the replay by code, and a
  `REPLAY` button elsewhere is a non-goal, so the choice is theirs.
- [x] **Step 2:** Implement the three read-only members and `ClickAt`.
- [x] **Step 3:** `tune_miners`'s moves become, in order (new ones marked):
  1. new: click the EVENTS card (`Card(events: true)`, as beat 3 does).
  2. new: click `REPLAY` on the line of the latest trip home (`LinkPlace`, `ClickAt`). Wait until a `ReplayLanesView` is
     visible with lanes.
  3. new: press the first mark of lane 0 (`PlaceOfMark(0, 0)`), then the lane two ticks before that mark's tick
     (`PlaceOf`). `ReadAndGoOn`.
  4. as now: Programs, Mining rocks, the drag, load, 1600, APPLY.
  5. new: `Press("press SIMULATE", "SIMULATE")`, wait for the node named `SimulationSetup` to stand and settle,
     `ReadAndGoOn` on its two times, `Press("press RUN SIMULATION", "RUN SIMULATION")`, wait for the setup to close,
     `ReadAndGoOn` on the simulation.
  6. as now: the launch, the wait for the craft, the report's two times, F8 to Mara's reply.
  A move that cannot be made stops the run and names itself, as every move does.
- [x] **Step 4:** `dotnet build dimenship/Dimenship.csproj` is clean. Export (`tools/export-demo.sh`) and run
  `tools/rehearse.sh build/rehearsal/beat9-a`. Read `report.md`. Row 9 will be over its target: that is Task 6's.
- [x] **Step 5:** Update `dimenship/scripts/rehearsal/CLAUDE.md`: the new moves, and that the simulation's setup is waited
  for by its own name.
- [x] **Step 6:** Commit: `feat: the rehearsal opens the trip's replay, asks a bot why and runs the simulation`.

### Task 6: Mara's wait and the rows, the checkpoints, the presenter's page, and the checks of the whole

**Files:**
- Modify: `src/Dimenship.ShellModel/Demo/PublisherDemo.cs` (`PresenterTicks`, `ReplyLagTicks` and their comment),
  `src/Dimenship.ShellModel/Demo/Rehearsal/RehearsalReport.cs` (`RehearsalTargets.D1`),
  `dimenship/demo/checkpoints/` (recorded), `docs/publisher-demo-rehearsal-sheet.md`,
  `src/Dimenship.ShellModel/CLAUDE.md`, both specs' `Status` lines, this plan
- Test: `tests/Dimenship.ShellModel.Tests/RehearsalTests.cs`, `DemoPlaythroughTests.cs`, `DemoCheckpointsTests.cs`

- [x] **Step 1: The wait (Decision 6).** The time the new moves take is row 9's run in `beat9-a`'s report less its run
  before this plan (0:57, in both clean reports of 2026-12-27), in milliseconds. `PresenterTicks` grows by that time
  × 5 / 1000, rounded up to ten, and `ReplyLagTicks` by the same. Rewrite the constant's comment to the new sum. Tests that name the reply's tick move with it.
- [x] **Step 2: The rows (Decision 7).** Row 9's target is its measured run plus 18 seconds, rounded up to 15 seconds.
  The same seconds come off rows 0, 2 and 4 in equal parts of 15 seconds, taking from row 0 first when they do not divide.
  The sum stays 600,000 ms (`D1` has a test of it). Write the proposed rows in the hand-over for the owner to confirm.
- [x] **Step 3: The checkpoints.** `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content
  dimenship/demo/checkpoints`. `git diff --stat dimenship/demo/checkpoints` should name only the checkpoints entered after
  the reply's new tick; say in the commit which moved, and stop and report if an earlier one did.
- [x] **Step 4: The presenter's page (Decision 8),** each item of the spec's list: row 9's presses, the note on beats not
  played by hand, the five lines of *What to say*, the card's line, and Research under *what does not run yet*. Row 9's
  target is Step 2's. The sentence on four trips and their seconds stays as it is. *If something goes wrong* gains the
  two things to give up when the beat runs long, in the spec's order (Decision 7): do not watch the simulation, then
  press only a lane.
- [x] **Step 5: The notes.** `src/Dimenship.ShellModel/CLAUDE.md`: `tune_miners`'s two suggested steps, `ShellFacts` in
  place of the camera's flag, and the hints rule, each an invariant and a pointer. The 2026-12-24 spec's `Status` gains
  one sentence pointing here for beat 9's steps and row.
- [x] **Step 6: The checks.**
  - `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"`: all pass.
  - `git diff --stat origin/master -- src/Dimenship.Core dimenship/content`: empty.
  - Export, then `build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`: thirteen `ok`, exit 0.
  - `tools/rehearse.sh` three times, one at a time, into `build/rehearsal/beat9-1` to `-3`. Report each result as it
    came. Done needs: none stops or has a finding in a move Task 5 added or in row 9, and each that finishes is under ten
    minutes with every row inside its target. A stop in the launch step (`could not see the launch screen settle`) is
    reported with its log and is not this plan's to fix.
- [x] **Step 7: A fresh reviewer** reads the branch against the spec and this plan, review focus first. Fix what it finds
  that is wrong; record what you leave and why.
- [x] **Step 8:** Write *As built* below: what differs from this plan, the three rehearsals' results, the rows proposed,
  what was not run (the Slow suites, CI), and what is left for later. Set both `Status` lines. Commit:
  `feat: the demo's ninth beat asks the trip why and tries the answer before it flies`, then a `docs:` commit for the
  plan if it is separate.

## Left for the owner

- ~~Confirm the rows of Task 6, Step 2.~~ Settled 2026-12-27: asked whether row 9 stays at 1:30 or takes 1:45, the
  owner kept 1:30, and with it the intro's 0:30 and the wait as built.
- Play beat 9 by hand, with beats 2, 6 and 8.
- The briefing's body and the presenter's lines are drafts: change the words in `PublisherDemo.cs` and the sheet.
- The unexplained stop in this beat's launch step is another piece of work, not started.
- The fallback video, after the beat has been played by hand.

## As built

Built 2026-12-27 on `claude/demo-beat-9-c1289e`, in six commits, one a task, and two more for the cleanup passes the
owner asked for afterwards (*The cleanup pass*, below). Nothing is pushed.

### The gate of Task 5

Godot 4.7.1's `RichTextLabel` has no member that says where a link stands. It says where a line stands
(`GetCharacterLine`, `GetLineRange`, `GetLineOffset`, `GetLineHeight`, its scroll bar, its stylebox), and
`Control.GetCursorShape` answers a place with the hit test a click uses. `EventLogPanel.LinkPlace` reckons the place
along the line and answers it only where the label says a pointer is over a link. The builder judged that the gate
passed: the click is real, the replay is opened by the log's own `MetaClicked`, and no `REPLAY` stands anywhere else.
The owner was not asked. It was proven in the built game before the autopilot used it.

### What differs from this plan

- **`docs/design/story.md` was edited** (beat 9's body and hint, and the intro's "about 0:30"). It is not in a task's
  file list, and `TheMinersLesson_IsTheStorysWords_AndHoldsMarasReply` holds the briefing to it word for word.
- **Older tests moved with the beat**: four in Task 3 that counted the lesson's steps, and two of `RehearsalTests` whose
  made-up intro ran 0:40 against the old 0:45.
- **"Two bots or more" is the lanes' count** (`Lanes.Bots.Count >= 2`), and **the hints rule is read as** the open
  suggested steps that stand unbroken straight before the first open step that must be done.
- **`ReplayLanesView.ShowsLanes` and `PlaceBeforeMark`** are read-only members beyond Task 5's interface, and `PlaceOf`
  is private: the autopilot asks the view where to press and reads no lanes. **The lane's press is the nearest tick
  before the mark that the lanes take for no mark**, by the view's own test of a press, where the plan said two ticks
  before: two ticks are under a mark's reach in a window narrower than about
  1,450 pixels, and the press would have been a second press on the mark (the reviewer's finding).
- **The autopilot clicks no EVENTS card where the log already stands** in the main space, which is how a jump leaves
  the Missions panel, and **reads the driver's snapshot to name the last trip home**, since it cannot read a line.
- **RUN SIMULATION is held to *Try it on the same rocks* ticking**, as the mark's press is held to the first step. The
  plan asked for neither hold on the simulation; without it a setup that tried nothing reports CLEAN.
- **Task 5's places and `ClickAt` were written before Task 4's pictures**, so the pictures were taken with real
  clicks. They were taken by a throwaway driver in the game run from source, never committed, and not from the export.
  After a jump the game is paused with the pad's hold full, so the driver ran the clock before it launched.
- **The smallest window was taken to be 1280x720**, the size the layouts are drawn for. Pictures 1 and 7 are the same
  bytes: a jump to the beat's checkpoint lands paused on the screen the beat opened on.
- **Three documents said a simulation keeps no history** (the model's comment, the ShellModel notes, and the trip
  simulation spec's Decision 12). The first two now say one is shown, none is listed, and each run is remembered for
  the director. The spec is a record of its day and was left.

### The numbers

`beat9-a`, the one rehearsal before the numbers moved, ran row 9 in 1:10 where it ran 0:57. By Step 1 that is 13 s, 65
ticks, 70 rounded up: `PresenterTicks` 250 to 320, `ReplyLagTicks` 860 to 930 (186 s at ×5). By Step 2 the row is 1:10
and 18 s, 1:30 rounded up, and the 15 s came off row 0. Only `12-reply.world.json` moved among the checkpoints (its
tick 2081 to 2151).

**The rows, as the owner kept them on 2026-12-27:** 0 Intro **0:30** (was 0:45), 1 0:30, 2 0:45, 3 1:15, 4 0:45, 5 0:30,
6 0:30, 7 1:45, 8 1:15, 9 Teach the miners **1:30** (was 1:15), 10 0:45. Sum 10:00.

**What the owner weighed.** The final build ran row 9 in 1:14 in all three rehearsals, 4 s over `beat9-a`, with the same
0:30 of waiting. The cause was not traced. The builder's guess: in `beat9-a` Mara's reply came as the taught crew
landed, so the glass rose before the autopilot's pause on the report, and the longer wait now leaves that pause in the
beat, which is what Decision 6 asks for. At 1:14 the row has 16 s of room and not the 18 the spec names. The same rules
on 1:14 give a wait 90 ticks longer in place of 70 and a row of 1:45, with rows 0 and 2 at 0:30. The spec says the rows
come from two rehearsals; these come from one, as Step 1 names it, with the three after it as the check. Asked which,
the owner kept 1:30: the row stands with 16 s of room, and `PresenterTicks` and `ReplyLagTicks` stay at 320 and 930.

### What was run

- `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"`: 560 Shell, 842 ShellModel, 104 Replay and
  2,064 Core tests passed, none failed.
- `git diff --stat origin/master -- src/Dimenship.Core dimenship/content`: empty.
- The export, then `--verify-checkpoints`: thirteen `ok`, exit 0.
- Three rehearsals of the final build at 1920x1080, one at a time, none run again, into `build/rehearsal/beat9-1` to
  `-3` (not committed): each **CLEAN**, 6:23, no finding, every row inside its target, row 9 at 1:14 against 1:30.
  The launch step's stop (`could not see the launch screen settle`) did not come in these three or in `beat9-a`.
- A fresh reviewer read the branch. Fixed from it: the lane's press, the hold on RUN SIMULATION, the stale comments and
  notes, the story's "about 0:45".

**Not run:** the Slow suites, CI, a rehearsal at any window but 1920x1080 (so the lane's press in a narrow window is
read and not seen), a rehearsal with `--movie`, and the beat by hand.

### The cleanup pass

After the six tasks the owner asked for a cleanup of the branch's code (`/simplify`). Four reviewers read
`git diff origin/master...HEAD`, one angle each: reuse, simplification, efficiency, and whether each rule sits at the
right depth. It was a quality pass: no behaviour, no word on screen, no tick of the playthrough and no checkpoint
moved. The fixes are one commit, `refactor: the ninth beat's new code says each rule once`.

**Fixed:**

- The place before a mark is the lanes' own answer (`ReplayLanesView.PlaceBeforeMark`, over the view's own test of a
  press), where the autopilot applied `ReplayLaneLayout.MarkAt` itself. The view hands out no lanes (`ShowsLanes`),
  spells its "lanes are drawn" guard once (`Shown`) and a pip's place once (`Pip`).
- The autopilot finds a beat's step and asks whether it has ticked in one place each (`ObjectiveOf`, `Ticked`), shared
  with `WaitForObjective` and looked up once before a wait; a launch's screen and the simulation's setup are one lookup
  and one wait (`Holoscreen`, `WaitToSettle`); the EVENTS card is clicked by `ClickWhen`.
- `PresenterHands.Click` is `ClickAt` at the control's middle after the scroll.
- `EventLogPanel` writes how a link opens and closes once (`Opens`, `Closes`, `Target`), and `LinkPlace` looks for that.
- `Beat.HintedObjectives` is one pass. `PublisherDemo.Facts` asks whether a simulation tried the lesson newest first
  with no enumerator, since the overlay asks every frame. The playthrough's crew trip home is `CrewTrip`'s, and a press
  is recorded through one local. `ObjectiveChecklist` asks the hinted list whether it holds a step.
- Two test fixtures reuse what stood beside them (`BeatOf` over `Tracked`, `TaughtRules`).

**Skipped, and why:**

- *Move the search before a mark into `ReplayLaneLayout`, with unit tests.* Outside the branch's files
  (`src/Dimenship.Shell`). The view's own test of a press now answers, so the rule is no longer held twice; it is still
  not reached by a unit test.
- *Move `LinkPlace`'s string reckoning into `Dimenship.Shell`.* A new type and test file outside the diff. A wrong
  reckoning is already no place, by `GetCursorShape`.
- *Give the lesson's steps numbered names in `PublisherDemo`.* The autopilot names every step by its first words, and
  one lookup now serves all three callers; a reworded step stops the run at that press either way.
- *Name the trip to replay by the model's crew-trip rule.* `PublisherDemo.CrewTrips` needs the tick the lead went to
  Mara, which is the director's and not the autopilot's to read. The autopilot presses the last trip home's line.
- *Keep the trips asked why as a list and judge "a crew" in `PublisherDemo`.* `AskedACrewWhy` is Task 1's interface,
  the spec's wording and three tests'.
- *Remove `DemoState.CameraFitted`.* Task 2 keeps it on purpose.
- *Store less of each simulation, or bound the list.* `Simulated` is Task 1's interface and its tests ask for the
  trips themselves. A few records a session.
- *Call the checklist's hints only when a tick changed.* A few small objects a snapshot, beside a new snapshot.
- *One "press and see it close" for CONFIRM LAUNCH and RUN SIMULATION.* The two answer a screen that stays open
  differently, and the launch's is the kernel's refusal.
- *Lift the two-miner trip fixture into shared test support.* Four private copies in four test files, three of them
  outside the diff.
- *Read the log's link place once in `PressReplay`.* Two reads on one press, in the rehearsal only.

**Checked again on the result,** every run reported: the Release suites without the Slow tests (560 Shell, 842
ShellModel, 104 Replay, 2,064 Core, none failed); the kernel and content untouched; the export verifying thirteen
checkpoints; and three more rehearsals at 1920x1080, one at a time, into `build/rehearsal/beat9-4` to `-6`: each
**CLEAN**, 6:23, no finding, row 9 at 1:14 against 1:30. That is seven rehearsals in all on this branch, none stopped
and none run again for a better result.

**A second pass, the same day.** The owner ran `/simplify` again, on the branch as the first pass left it, with the
reviewers told what was fixed and what was declined. Efficiency and depth found nothing to change. Reuse and
simplification found leftovers, fixed in `refactor: the ninth beat's leftovers after its cleanup are said once too`:

- `ReplayLanesView.MidLane` is a pip's place and half a lane down, where `PlaceOf` spelt the lane's top again and
  answered null for cases its one caller had ruled out. The log's SIMULATE link takes its trip's number from `Target`.
- `PublisherDemo.TriedTheLesson` is an `Any` behind a count: with none run nothing is made to ask, and newest first
  saved little, since judging a trip walks its crew's programs either way. The playthrough uses each tool when tools are
  played, without also asking whether the tool's step is open, which had one answer.
- In `PublisherDemoTests` the lesson's six texts are listed once, one `BeatOf` serves the file's edited lines, the
  evidence beat is read through `PublisherDemo.Facts`, and `TaughtRules` names the shipped program itself.

Skipped in the second pass:

- *Ask the log for its last REPLAY line, so the autopilot reads no snapshot.* A line found by its trip does not depend
  on the log's filter or its order, and the press is already held to the lesson's step ticking. The cost of leaving it
  is the precedent: `Autopilot.Vessel()` is the rehearsal's one reading of the world.
- *A memo of whether a simulation tried the lesson.* A second reading of a fact beside `PublisherDemo.Facts`, the one
  place the overlay, the fast-forward and the playthrough read it, for a saving nobody could measure.
- *Shared fields for beats two tests build alike, and a helper for a taught crew.* Reading length only.

Checked again on that result, every run reported: the same Release suites (560, 842, 104 and 2,064, none failed), the
kernel and content untouched, thirteen checkpoints verified, and rehearsals `beat9-7` to `-9`, each **CLEAN**, 6:23,
no finding, row 9 at 1:14 against 1:30. Ten rehearsals in all on this branch.

### Left as it is, and why

- **`PressReplay` reads the link's place and clicks two frames later.** A news line landing between the two moves the
  log a line and the click misses. That is a named stop and never a false pass; it did not happen in four runs.
- **`MissionMonitorModel.Simulated` has no bound.** The plan asked for the list; it is a few records a session.
- **`PresenterTicks`' comment says how its 70 was counted.** The comment already carried its sum, which is the rule
  the next change of the number follows.

### The merge of 2026-12-29

Merged with `claude/simplify-wave-1-rest`, which holds `master` at `f1034c6`: the drone swarm, the computer's micro-cores and the first wave of
the simplification round. Eight files conflicted.

- **A simulation now holds micro-cores while it is open**, and the kernel refuses one it has no room for. The playthrough sends
  `OpenSimulation` and `CloseSimulation` as the shell does, so a demo with no room for one at this beat fails its tests. None is refused, and
  no facility waits for micro-cores in the demo (`ComputerSizeTests`).
- **The ticks**: the crew is home at 1640, as on `master`, and Mara answers at 2151, as this branch had it. `PresenterTicks` and `ReplyLagTicks` did
  not move. The checkpoints were recorded again, and only `12-reply.world.json` differs from the other branch's.
- **Run**: the Release suites without the Slow tests (578 Shell, 947 ShellModel, 108 Replay, 2,654 Core; one ShellModel test failed first, on its
  pinned tick 2081, and passes at 2151); the export, with thirteen checkpoints `ok`; and one rehearsal at 1920x1080, **CLEAN**, 6:23, row 9 at
  1:14 against 1:30.
- **Not run**: the Slow suites, CI, a rehearsal with `--movie` or in another window, and the beat by hand.
