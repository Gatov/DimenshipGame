# A Replay's Lanes and Marks: Implementation Plan

Status: Built, 2026-12-27. *As built*, at the end, says what differs. The owner asked for step 2 to be planned and built in one go.
Spec: `docs/superpowers/specs/2026-12-27-trip-simulation-and-analysis-design.md` (approved by the owner, 2026-12-27),
Decisions 13 to 15. The plan argues from it, and an executor reads both. Issue #135. Step 1 (#134) is built, and its
plan's *As built* section (`docs/superpowers/plans/2026-12-27-trip-simulation.md`) says what the code is today. Step 3
(#136) has a plan of its own later.

> **For agentic workers:** REQUIRED SUB-SKILL: use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** under a replay's scene each bot has a lane that shows where its time went, the report's lines about a moment
are marks on the lanes and links to that moment, and a replay worked out under newer rules than its trip flew says so.

**Architecture:** the kernel's report notes keep the tick they already know, and the snapshot carries the tick a trip
docked. A shell model reads a run's legs and notes into lanes, spans and marks in the trip's own ticks, and the replay
view draws them to the scale of its scrub bar. Nothing is saved, and no command is added.

**Tech stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1.

## Why

A replay shows a trip again and its report says in words who waited and what was split. Nothing shows where each bot's
time went, and a line of the report cannot be followed to the moment it speaks of, so the player scrubs and guesses.
This serves a flown trip and a simulation alike.

## Global constraints

- **The kernel changes in two places and no other:** `RunNote` gains the tick a note is about, and `MissionState` (the
  snapshot) gains the tick a trip docked. No rule by which a trip is flown changes, and no report line's words change.
- **The save stays version 17** and `contentVersion` stays as it is. Neither new value is saved: a note's tick is
  worked out with the run, and the docking tick is `Mission.ArrivesAtTick`, which a save already holds. The demo's
  thirteen checkpoints are not recorded again.
- No `float`, `double` or `decimal` in `Dimenship.Core`; ticks are `long`.
- A decision is the shell model's and has a test; Godot code draws what it is handed.
- No colour, size or face is named outside `ShellPalette` and `ShellTheme`.
- New public types carry the house's doc comments: what the thing is, what was rejected, what goes wrong otherwise.
- **Every word this step shows is a constant of `ReplayWords`** (Task 3), so the owner's choice in Task 0 is an edit to
  one file.
- One Godot process at a time on this machine, in the background.
- Quick tests after every task: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow&TestCategory!=Medium"`.
- No timing is measured and no number is tuned.

## The words, as Task 0 left them

| Constant | Text |
| :--- | :--- |
| `Flying` / `Cutting` / `Unloading` | `FLYING` / `CUTTING` / `UNLOADING` |
| `Waiting` / `Holding` / `Idle` | `WAITING` / `HOLDING CARGO` / `IDLE` |
| `Span(kind, ticks)` | `WAITING 12 S`, in the report's own unit |
| `Transit` | `IN TRANSIT` |
| `NewerRules` | `REPLAYED UNDER NEWER RULES` |
| `NewerRulesTip` | `The rules have changed since this trip flew. This is the trip as they fly it today.` |

**The owner chose look A, Tone, on 2026-12-27** (`docs/art/trip-simulation/notes.md`), and changed no word. A kind of
span is a colour of the palette, a mark is a white pip, the names stand left and the legend right. The owner added that
a combat mode, not yet designed, will use the lanes too, so Task 3 gives each kind a tone beside its word and Task 5's
view draws tones and lists in its legend only the kinds its lanes hold:

| Kind | Tone | Drawn as |
| :--- | :--- | :--- |
| `Flying` | `Travel` | dim cyan |
| `Cutting` | `Work` | bright cyan |
| `Unloading` | `Handover` | the accent blue |
| `Waiting` | `Lost` | amber |
| `Holding` | `Burdened` | dim amber |
| `Idle` | `Quiet` | an empty slot |

## Calls this plan makes where the spec left room

- **A span's kind is read by one rule**, the spec's, in this order: a standing tick inside a `NoRockMatched` note's
  span is *waiting*; any other standing tick of a bot that carries cargo is *holding*; any other standing tick is
  *idle*. A bot with a `NeverMatched` note waits for the whole work.
- **One waiting span a note.** Two waits are never merged, so each of the report's `WAITED n S` lines has a span of
  exactly `n` ticks. Other neighbouring spans of one kind are merged.
- **A press on a lane moves the replay and leaves it playing or paused as it was**, as the scrub bar does. **A press on
  a mark or on a report line moves it there and pauses it**, since a moment passed at ×30 is not read.
- **A mark's tooltip is its report line**, so the marks say what they are while the report is not on screen (the
  report stands only once the craft is home).
- **The live feed of a pad is unchanged.** Lanes and links belong to a replay; a landed trip's feed shows its report as
  plain lines, as today.
- **`REPLAYED UNDER NEWER RULES` stands in the row of controls**, which no size of view drops, and replaces the scene's
  source line (`RECONSTRUCTED FROM BOT LOGS`) where that is shown. A simulation never reads it.

## Review focus

What the spec implies and a task's first tests would not exercise, most likely to bite first. Each has its test in the
task that owns the code.

1. **A crew in which a bot never left** (stayed aboard, kept at the craft, never matched). Its lane is one span for the
   whole work, idle or waiting, and it has no mark. Task 3.
2. **A trip whose work is 0 ticks, or whose crew all stayed aboard.** The lanes are made without dividing by nothing,
   and the transit still draws. Task 3.
3. **A wait or a hold that runs to the recall.** Its span ends with the work and never runs into the trip home. Task 3.
4. **Eight bots in a console at its shortest.** The lanes are dropped whole before the scene is, and never half drawn
   over the row of controls. Task 5.
5. **A replay opened on a save from before a content change.** It reads `REPLAYED UNDER NEWER RULES`; the same trip
   under unchanged content does not; a simulation never does. Task 2.

---

### Task 0: The owner chooses how the lanes look

**Files:**
- Modify: `docs/art/trip-simulation/mockup.html`, `docs/art/trip-simulation/notes.md`
- Create: one PNG a variant and view, named `lanes-*`, in `docs/art/trip-simulation/`

Not a code task and not test-driven. Tasks 1 to 4 do not wait for it; Task 5 does.

- [x] **Step 1: Draw three variants as pictures**, in the band the result view of step 1's mockup left empty, over the
  replay as it is built today (variant B's marks). Each shows two views at 1536 by 864, a two-bot replay mid-work and a
  finished one with its report, and one view of eight lanes with the console at its shortest. Every variant holds the
  same things: a lane per bot with its name, the six kinds of span, the plain transit before and after, the line of the
  moment on screen, marks for a split, a rock found gone, a wait and held cargo, and the `REPLAYED UNDER NEWER RULES`
  mark. They differ in how kinds are told apart (tone, hatching, height), what a mark looks like, and where the bots'
  names and the legend go.
- [x] **Step 2: Show them to the owner side by side and ask which.** Carry on with Tasks 1 to 4 while waiting, and
  stop before Task 5 until the owner answers.
- [x] **Step 3: Record the choice** in `notes.md` and in the table above, and commit:
  `docs: how a replay's lanes look, as the owner chose`.

### Task 1: A report's note keeps the tick it is about

**Files:**
- Modify: `src/Dimenship.Core/Content/RunNote.cs`, `src/Dimenship.Core/Content/FieldTrip.cs` (lines 366, 373, 424,
  448 and `Finish`), `src/Dimenship.Core/CLAUDE.md`
- Test: `tests/Dimenship.Core.Tests/Content/FieldRunTests.cs`, and the notes built by hand in
  `tests/Dimenship.Core.Tests/Content/FieldCrewTests.cs`

**Interfaces (produces):**

```csharp
public sealed record RunNote(
    RunNoteKind Kind, int Bay = 0, int Rock = 0, int OtherBay = 0, long Ticks = 0, long Amount = 0,
    IReadOnlyList<int>? Untargeted = null, IReadOnlyList<BotShare>? Shares = null, BotLack Lack = BotLack.None,
    BotReading? Reading = null,
    long? At = null);   // the work's tick the note is about, from 0; null for a note about the whole trip
```

`At` is the tick `FieldTrip` already keeps beside the note in `_notes`: a wait's first tick, held cargo's first tick,
the tick after a split's last cut, the tick a rock was found gone. `NeverLeft`, `KeptAtCraft`, `NeverMatched`,
`StayedAboard`, `WorkLimit`, `HoldFull` and `Short` have none. `At` is part of a note's equality, so two runs that are
equal have the same moments. `RunNote.Text` does not read it.

- [x] **Step 1: Write the failing tests** in `FieldRunTests`:
  - `ANoteAboutAMoment_CarriesItsTick`: on the runs the existing tests fly for a rock found gone, a split, a wait at
    the craft and held cargo, each note's `At` is the tick the test can read off the legs (a wait's `At` is the `Start`
    of the standing leg it began in or a tick inside it; a found-gone note's `At` is the `End` of the flight that
    reached the rock; a split's is the `End` of the last cut of that rock).
  - `ANoteAboutTheWholeTrip_CarriesNone`: `Short`, `HoldFull`, `WorkLimit`, `NeverLeft`, `KeptAtCraft`, `NeverMatched`
    and `StayedAboard` notes have `At` null.
  - `AWait_StartsAtItsTick_AndLastsItsTicks_AllOfThemStanding`: for every `NoRockMatched` note of a run, every tick of
    `[At, At + Ticks)` lies in a `Docked` or `Hover` leg of that bay. Run it over `Runs`' programs at ten seeds.
  - `TheReportsWords_DoNotChange`: `RunNote.Text(note with { At = 5 }, crew)` equals `RunNote.Text(note, crew)` for one
    note of each kind.
  - `TwoNotesThatDifferOnlyInTheirTick_AreNotEqual`.
- [x] **Step 2: Run them and see them fail** (`--filter "FullyQualifiedName~FieldRunTests"`).
- [x] **Step 3: Implement.** Each `_notes.Add` hands its tick to the note as well. Give the notes built by hand in the
  two test files the tick they now carry; no other test changes.
- [x] **Step 4: Run the kernel's quick tests;** expected: all pass.
- [x] **Step 5: Note it** in `src/Dimenship.Core/CLAUDE.md`, one bullet, and commit:
  `feat: a line of a trip's report knows the moment it is about`

### Task 2: The snapshot carries the tick a trip docked, and a replay says when the rules have moved

**Files:**
- Modify: `src/Dimenship.Core/Simulation/WorldSnapshot.cs` (`MissionState`),
  `src/Dimenship.Core/Simulation/SnapshotBuilder.cs` (`Reading(Mission)`),
  `src/Dimenship.ShellModel/Missions/MissionReplay.cs`
- Test: the kernel's snapshot tests beside `MissionState`'s existing ones, and
  `tests/Dimenship.ShellModel.Tests/MissionReplayTests.cs`

**Interfaces (produces):**

```csharp
// MissionState, beside Bots and Builds
/// The tick the craft docked, once it has (Unloading, Delivered); null before, and for a trip called back or lost.
public long? DockedAtTick { get; init; }

// MissionReplay
public long Length { get; }                 // launch to landing, in ticks
public bool UnderNewerRules { get; }        // DockedAtTick is known and DockedAtTick - DepartedAtTick != Length
public void SeekTick(long ticksFromLaunch); // exact, clamped; Seek(permille) stays for the scrub bar
```

- [x] **Step 1: Write the failing tests:**
  - Kernel: `ATripThatIsHome_SaysWhenItDocked` (the snapshot's `DockedAtTick` is the tick the mission turned
    `Unloading`, and is the same once `Delivered`); `ATripStillOut_SaysNoDockingTick` (null in `Preparing` through
    `Inbound`); `ACancelledTrip_SaysNone`.
  - Kernel: `TheDockingTick_SurvivesASave`: saved, loaded and read again, it is the same, with the save still version 17.
  - Replay: `AReplayOfATripFlownUnderTodaysRules_SaysNothing`; `AReplayWhoseLengthDiffersFromItsDocking_SaysSo`
    (review focus 5: the mission `with { DockedAtTick = docked + 7 }`); `ASimulation_NeverSaysSo`
    (`SimulatedTrip.Mission.DockedAtTick` is null); `SeekTick_GoesToThatTickExactly` (`Tick` equals
    `DepartedAtTick + n` and `SubTickPermille` is 0) and `SeekTick_IsClampedToTheTrip`.
- [x] **Step 2: Run them and see them fail.**
- [x] **Step 3: Implement.** `SnapshotBuilder` sets `DockedAtTick` from `mission.ArrivesAtTick` in `Unloading` and
  `Delivered` only. If a snapshot guard test lists `MissionState`'s members, add the new one to it.
- [x] **Step 4: Run the quick tests of all four suites;** expected: all pass.
- [x] **Step 5: Commit:** `feat: a replay knows when its trip was flown under other rules than today's`

### Task 3: A run read as lanes, spans and marks

**Files:**
- Create: `src/Dimenship.ShellModel/Missions/ReplayLanes.cs`, `src/Dimenship.ShellModel/Missions/ReplayWords.cs`
- Test: create `tests/Dimenship.ShellModel.Tests/ReplayLanesTests.cs`

**Interfaces:**
- Consumes: `RunNote.At` (Task 1), `TripClock.LengthOf` and `TripClock.TimedPhases`, `FieldRun.Bots`, `.Bays`,
  `.Report`, `.WorkTicks`.
- Produces:

```csharp
namespace Dimenship.ShellModel.Missions;

public enum LaneKind { Flying, Cutting, Unloading, Waiting, Holding, Idle }

/// One stretch of one bot's work, in ticks from the launch, End exclusive.
public sealed record LaneSpan(LaneKind Kind, long Start, long End);

/// A report line about a moment, on its bot's lane. Line is the index of its line in the report it came from.
public sealed record LaneMark(long At, RunNoteKind Kind, int Line, string Text);

public sealed record BotLane(int Bay, string Name, IReadOnlyList<LaneSpan> Spans, IReadOnlyList<LaneMark> Marks);

/// A report line as the replay shows it: its words, and the tick from the launch it leads to, or null.
public sealed record ReportLine(string Text, long? At);

public sealed class ReplayLanes
{
    /// The lanes of a trip that has a run, or null for one that has none (the corridor's, a trip called back).
    /// names: a bay's bot as the report names it. leading: lines the caller puts before the run's (a simulation's
    /// comparison), which have no moment.
    public static ReplayLanes? Of(
        MissionState mission, StratumDefinition site, IReadOnlyDictionary<int, string> names,
        IReadOnlyList<string>? leading = null);

    public long Length { get; }       // launch to landing
    public long WorkStart { get; }    // preparation and the way out
    public long WorkEnd { get; }      // WorkStart + the run's WorkTicks
    public IReadOnlyList<BotLane> Bots { get; }      // in bay order
    public IReadOnlyList<ReportLine> Report { get; } // leading, then one a note, in the report's order
}

public static class ReplayWords { /* the table above; Span is a method */ }
```

A split's mark stands on the lane of every bot that shared the rock. A found-gone, a wait and held cargo stand on their
own bot's lane. A mark's `At` and a report line's `At` are `WorkStart + note.At`.

- [x] **Step 1: Write the failing tests**, over `Runs` (`Of(bots, program, seed)`) wrapped as a delivered mission the
  way `SimulatedTrip` wraps one, and over `Missions.HomeFromTheRift`:
  - `ALanesSpans_TileTheWork`: for every bot, the spans run from `WorkStart` to `WorkEnd` with no gap and no overlap.
  - `FlyingCuttingAndUnloading_AreTheLegsOfThoseKinds`: the ticks of each kind on a lane equal the ticks of the run's
    legs of that kind.
  - `AWaitingSpan_IsAsLongAsTheReportsLineForIt`: for each `NoRockMatched` note there is one `Waiting` span of that
    bay with `Start == WorkStart + At` and `End - Start == Ticks` (the spec's done-when).
  - `ALoadedBotThatWaits_IsWaitingAndNotHolding`: a program that keeps a loaded bot standing for want of a match gives
    `Waiting` there.
  - `ALoadedBotStandingForAnyOtherReason_IsHolding`, and `AnEmptyBotStanding_IsIdle` (after the recall).
  - `ABotThatNeverMatched_WaitsForTheWholeWork` and `ABotThatStayedAboard_IsIdleForTheWholeWork`, each with no mark
    (review focus 1).
  - `ACrewThatAllStayedAboard_StillHasLanes` (review focus 2): no throw, one span a bot, `Length > 0`.
  - `AStandThatRunsToTheRecall_EndsWithTheWork` (review focus 3): no span's `End` exceeds `WorkEnd`.
  - `AMomentsLine_IsAMarkOnItsBotsLane_AtItsTick`: a found-gone, a wait and held cargo each give one mark, whose `Text`
    is the report's line and whose `Line` indexes it in `Report`.
  - `ASplit_IsMarkedOnEveryLaneThatSharedIt`.
  - `ALineAboutTheWholeTrip_HasNoMarkAndNoMoment`: `Short`, `HoldFull` and `WorkLimit` lines have `At` null.
  - `LeadingLines_ComeFirst_AndLeadNowhere`, and marks' `Line` still index the right lines after them.
  - `ATripWithNoRun_HasNoLanes`: the corridor's delivered trip gives null.
  - `ASpansWords_SayItsKindAndItsLength`: `ReplayWords.Span(LaneKind.Waiting, 12)` is `WAITING 12 S`.
- [x] **Step 2: Run them and see them fail** (`FullyQualifiedName~ReplayLanesTests`).
- [x] **Step 3: Implement.**
- [x] **Step 4: Run them and see them pass.**
- [x] **Step 5: Commit:** `feat: a trip's run can be read as a lane for each bot, with the report's moments on it`

### Task 4: The replay's models hand the view its lanes

**Files:**
- Modify: `src/Dimenship.ShellModel/Missions/MissionMonitorModel.cs`,
  `src/Dimenship.ShellModel/Missions/SimulatedTrip.cs`, `src/Dimenship.ShellModel/CLAUDE.md`
- Test: add to `MissionMonitorModelTests.cs` and `SimulatedTripTests.cs`

**Interfaces (produces):**

```csharp
// MissionMonitorModel, beside ReportOf
public static ReplayLanes? LanesOf(MissionState mission, StratumDefinition site, WorldSnapshot snapshot);

// SimulatedTrip, beside Report
public ReplayLanes Lanes(WorldSnapshot snapshot);
```

`LanesOf` names bots as `ReportOf` does (`CrewNames.Of`). `SimulatedTrip.Lanes` names them as `Report` does, virtual,
with `Compared` as its one leading line. `ReportOf` and `Report` stay, and each equals the texts of its lanes' report.

- [x] **Step 1: Write the failing tests:** `AReplaysLanes_SayWhatItsReportSays` (the texts of
  `LanesOf(...).Report` equal `ReportOf(...)`); `ASimulationsLanes_OpenWithTheComparison_AndNameVirtualBots` (the texts
  equal `Report(snapshot)`, and line 0 has no moment); `ATripThatIsNotHome_HasNoLanesToReplay`.
- [x] **Step 2: Run them and see them fail.**
- [x] **Step 3: Implement.**
- [x] **Step 4: Run the shell model's quick tests;** expected: all pass.
- [x] **Step 5: Note it** in `src/Dimenship.ShellModel/CLAUDE.md` (`ReplayLanes`, as an invariant and a pointer), and
  commit: `feat: a replay and a simulation each have lanes that agree with their report`

### Task 5: The lanes under the scene

**Files:**
- Create: `dimenship/scripts/ui/missions/ReplayLanesView.cs` (and its `.uid`)
- Modify: `dimenship/scripts/ui/missions/MissionReplayView.cs`, `dimenship/scripts/ui/missions/MissionFeedView.cs`,
  `dimenship/scripts/ui/missions/CLAUDE.md`

**Interfaces:**
- Consumes: Tasks 2 to 4, and the variant chosen in Task 0.
- Produces: `ReplayLanesView` with `Show(ReplayLanes lanes)`, `Moment(long tick, int subTickPermille)` and
  `event Action<long, bool> Pressed` (the tick from the launch, and whether a mark was pressed).

- [x] **Step 1: `ReplayLanesView`** draws what it is handed and decides nothing: a lane a bot with its name, spans by
  kind in the chosen variant's look, the transit before `WorkStart` and after `WorkEnd` as one plain span across all
  lanes, the marks, and the line of the moment on screen. **Its ticks are to the scale of the scrub bar**: tick 0 is
  under the scrub's left end and `Length` under its right, at every width. A span's tooltip is `ReplayWords.Span`, and a
  mark's is its line.
- [x] **Step 2: `MissionReplayView`** stands the lanes between the scene and the row of controls, hands them
  `LanesOf` or the simulation's `Lanes`, moves them with the replay each frame, and answers a press: `SeekTick`, and
  a pause when it was a mark. A trip with no lanes shows none and keeps its height for the scene.
- [x] **Step 3: The report's lines are links.** In a replay, `MissionFeedView` takes its report as `ReportLine`s and a
  line with a moment is pressable, drawn as the event log draws a link, and raises the same seek and pause. A pad's live
  feed hands it lines with no moment and looks as it does today.
- [x] **Step 4: Room** (review focus 4). The lanes take the height their bots need and no more; where the view is too
  short for the scene's least height, the row and the lanes, the lanes are hidden whole, before any strip of the scene
  is. Nothing is drawn over the row.
- [x] **Step 5: `REPLAYED UNDER NEWER RULES`** stands in the row of controls with its tooltip when
  `MissionReplay.UnderNewerRules`, where a simulation's `SIMULATION` stands, and is the scene's source line then.
- [x] **Step 6: Build**, `dotnet build dimenship/Dimenship.csproj`, then **look at it** in a new Sandbox at 1536 by
  864, saving a picture of each to `docs/art/trip-simulation/` as `lanes-built-*`:
  1. A two-bot Rift trip replayed: two lanes, the line of the moment moving with the scrub, the transits plain.
  2. A press on a lane moves the replay there, playing or paused as it was.
  3. A program that makes a bot wait (give one bot a target no rock answers): the lane shows the wait, its span as long
     as the report's `WAITED n S`, and a mark at its start whose tooltip is that line.
  4. At the end, a press on a report line about a moment moves the replay to it and pauses; the scene shows that moment.
  5. A simulation of the same field shows lanes too, with virtual names, under its `SIMULATION` marks.
  6. With the console at its shortest and the window at 940 by 660: the lanes go before the scene does, and the row of
     controls is whole.
  7. A replay of the corridor's trip shows no lanes and looks as it did.
  8. A pad's live feed of a landed trip looks as it did.
- [x] **Step 7: Note it** in `dimenship/scripts/ui/missions/CLAUDE.md`, and commit:
  `feat: a replay shows a lane for each bot, and its report leads to the moments it speaks of`

### Task 6: The documents, and the whole thing checked

**Files:**
- Modify: `docs/design/mission-monitor.md` (§9), `docs/design/game-design.md` (§5.12, version line and revision
  note), the spec's and this plan's `Status:`

- [x] **Step 1: Write the documents:** what a lane is, its six kinds of span and the order that decides one, what a
  mark is, and what `REPLAYED UNDER NEWER RULES` means and does not catch.
- [x] **Step 2: The suites, in Release, the Medium tests included:**
  `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"`; expected: all pass.
- [x] **Step 3: No rule changed:** `git diff --stat origin/master -- src/Dimenship.Core` names `RunNote.cs`,
  `FieldTrip.cs`, `WorldSnapshot.cs`, `SnapshotBuilder.cs` and `CLAUDE.md` and no other file, and
  `tools/replay-diff.sh origin/master` exits 0 with every report identical.
- [x] **Step 4: The demo:** `GODOT=<console exe> tools/export-demo.sh`, then
  `build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`; expected: thirteen `ok` lines, exit 0, with
  no file under `dimenship/demo/checkpoints` changed. Then `tools/rehearse.sh build/rehearsal/run`; expected: exit 0.
  The demo replays a trip, so its replay now has lanes: look at that beat's picture in the rehearsal's output and say
  what it shows.
- [x] **Step 5: A fresh reviewer reads the whole branch** against the spec and this plan; fix what it finds that is a
  fault, each with a test that fails first, and run Steps 2 to 4 again.
- [x] **Step 6: Add an *As built* section** to this plan with what differs, set both `Status:` lines, and commit:
  `docs: a replay's lanes and marks are built, and their plan says how they were checked`.

## As built

Built in the seven tasks on 2026-12-27, on the branch `claude/replay-lanes-3ecaca`. Under `src/Dimenship.Core` only
`RunNote.cs`, `FieldTrip.cs`, `WorldSnapshot.cs`, `SnapshotBuilder.cs` and `CLAUDE.md` changed. The save is still version
17, no command was added, no report line's words changed and no checkpoint was recorded again. What differs from the
plan, or goes beyond the spec:

**The owner's choice (Task 0).** Look A, Tone, and no word changed. The owner added that a combat mode, not yet
designed, is to use the lanes. So a `LaneKind` names a `LaneTone` and a word in one table (`LaneLook.ToneOf`,
`ReplayWords.Of`), the view draws tones and knows no kind, the legend lists the kinds the lanes hold (`ReplayLanes.Kinds`),
and a mark is one pip whatever its line is about.

**The lanes (Tasks 3 and 4).**

- **`ReplayLanes.Of` answers null unless the trip is `Delivered`**, where the plan said a trip that has a run. A trip
  still away has a run that holds what its bots have yet to do, and a replay's `Mission` is the trip at the moment on
  screen. The lanes are made from the trip the replay was opened on, by the Missions model (the cleanup pass, below).
- **Two waits of one bay cannot touch as the kernel flies today**: a wait ends on a tick the bot does not wait. No
  fixture shows "two waits are never merged"; the code keeps each piece's wait apart as the plan decided, and the tests
  hold it only by counting one waiting span a line.
- A `where` on load compares milli-units, so the tests' programs read the bot's hold as it is. Tests only.

**The view (Task 5).**

- **Where things stand is a rule with tests, `Dimenship.Shell`'s `ReplayLaneLayout`**, which the plan left to the view:
  a lane's height and gap, the height the lanes take or give up whole (`HeightIn`, the scene keeps 96 units), a tick's
  place between the scrub's two ends, what a pointer is on, and the legend. `ReplayLanesView` gained `Between(left,
  right)` beside the plan's `Show`, `Moment` and `Pressed`: the replay view hands it the scrub's ends each frame.
- **`MissionReplay` gained `Hold()` and `TicksFromLaunch`**, each with a test. `TogglePlay` on a mark's press
  would start a paused replay.
- **The picture and the lanes share a plain `Control` the replay view lays out**, and are not children of its box. In a
  box the lanes' height was a minimum of the console's, and they could never be given up.
- **The feed's two strip limits are reckoned over the picture and the lanes together** (`MissionFeedView.Beside`).
  Found by looking: at the console's usual height the lanes left the picture 195 units, the cargo strip went and the
  report with it, and a replay had no line to press. The cost is that at a replay's end the strips cover 100 of 195
  units of picture where they covered 100 of 231. The mockups drew a strip at 18 units; it is 20.
- **`MissionFeedView.Show` takes `ReportLine`s from every caller.** A pad's live feed and `TripStills` hand lines with
  no moment, so no overload can make a live feed's line a link.
- **The lanes are made once as a replay opens.** A bot renamed while its replay stands keeps its old name in the lanes
  and the report until the replay is opened again.
- **Names beside thin lanes are drawn at 9** (`ShellPalette.FontLaneCompact`), the one text under the micro size.
- **A legend that does not all fit is not drawn.** See the review, below, for what that cost before its fix.
- **The look at it was taken by a driver inside the game**, at the demo's `tune_miners` checkpoint in a presenter's
  Campaign, pressing with pushed pointer events and reading the view's state, and not by hand in a new Sandbox, which
  has no bot and no trip until both are built and flown. The driver was never committed. The pictures are
  `docs/art/trip-simulation/lanes-built-*`, described in `notes.md` there; they carry the demo's tracker in the side
  column. A wait was seen in a simulation (a virtual bot on a program that takes only free rocks it can carry whole),
  since no flown trip of that save waits. `REPLAYED UNDER NEWER RULES` was seen by retuning the Rift's transit from 20
  ticks to 24 for one run and putting it back. **Eight bots were not seen in the game**: the craft has two bays, and
  thin lanes stand on `ReplayLaneLayoutTests` alone.

**The demo (Task 6, Step 4).** The step says the demo replays a trip, so its replay would show lanes in the
rehearsal's picture. It does not: no beat and no step of the autopilot opens a replay, which only the log's `REPLAY`
link does, and a rehearsal saves no picture without `--movie`. The rehearsal's clean run says that the demo and its
live feed are as they were. The lanes in a demo shell are in the pictures above.

**The review.** One fresh reviewer read the whole branch against the spec and this plan. It found no fault in the
kernel's change, the lanes' reading of a run or the five points of the review focus, and one fault that mattered:

- **The legend was missing on most replays.** Its room was the width of the row's clock and buttons, since the scrub is
  the one control of the row that stretches. A two-bot trip with three kinds fitted by a few units; a flown trip with a
  wait, and every one-bot replay, had no legend at any size of window. Task 5 had recorded this as the cost of "a
  narrow view with many buttons", which was backwards. Fixed: the scrub gives up what the legend lacks
  (`ReplayLaneLayout.LegendWidth`, `LegendSpare`; an empty control after the scrub), down to 240 units of scrub. A
  one-bot replay at 1536 by 864 gives 153 of 1,012 units (`lanes-built-10`).
- Two tests were short. No test flew a bot its own `return to craft` kept home, which the review focus names; it is now
  a case of the bot that never left. The test of a stand that runs to the recall could not fail for its own reason; it
  now holds each recalled bot's last stand to the tick its flight home begins and each such wait to its line's length,
  and was seen to fail with the wait's end moved a tick.
- Smaller points fixed with it: a report line's press is accepted before it is raised; the comment on the feed's
  strip limit; three sentences that told a look's history.

**Left for later**, each small and named by the review:

- A press held still on a lane of a playing replay lets time run on, where the scrub bar holds it.
- A mark is pressed anywhere on its lane's height within 5 units of its place, so on a lane thick with marks a press
  meant to scrub can pause. The pip's drawn reach is a number beside `ReplayLaneLayout.MarkReach`.
- A release while the lanes have no width could leave a scrub armed.
- `CrewNames.Of` reads a bot by `Single` and is now also called as a replay opens. It predates this change and throws
  once bots can be scrapped.

**The cleanup pass.** Four readers went over the branch's code for what it repeats, what it could say more simply,
what it does too often and what sits at the wrong depth, and found no large fault. What changed:

- **The Missions model owns a replay's lanes** (`MissionMonitorModel.Lanes`; `Open` and `OpenSimulation` take the
  snapshot that names the bots). The view chose between two makers, looked the site up and kept the result, with no
  test; it is now handed them. `MissionReplay.Trip`, which only that lookup read, is gone, and so is the view's second
  source of a report, which could not yield a line: a trip with no lanes has no run and so no report.
- **A mark is `LaneMark(At, Line, Text)`**, where this plan wrote a `RunNoteKind` on it. Nothing drew by it, and it was
  a kind of mining note on the one record another mode's lanes must share.
- **What a pointer reads is said in tested code**: `ReplayLanes.Tip` and `MarkTip` for the words,
  `ReplayLaneLayout.TickUnder` and `InBand` for the place. The view had its own sum from x to a tick, unrounded where
  a press rounds, and five rules checked by eye.
- **The moment's line is a control of its own**, moved and not drawn again, and **the legend is measured once** for
  the lanes shown. A playing replay had drawn every span, name and mark again each frame to move a line a fraction
  of a pixel, and asked the font for the legend's widths every frame, paused or not.
- Smaller: the legend's columns are walked by one rule (`Chunk`) in `Legend` and `LegendWidth`; a line that leads
  nowhere is `ReportLine.Plain` in the three places that made one; the trip's length is `TripClock.TripLength`.

Left as it is, on purpose: a report line's look as a link stays in `MissionFeedView` until a second link wants it in
`ShellTheme`; the scrub's room for the legend stays a spacer reckoned each frame, which settles over a few frames
while a GIVE button shares the row's spare width; the tests' programs and crews are not folded into `Runs`; and
`FieldTrip` still writes a note's tick twice at each of its four sites, since a helper there is a change to the kernel
for no behaviour.

**Checked**, on the branch with the review's fix and the cleanup pass in it:

- `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"`: Shell 555, ShellModel 776, Replay 104 and
  Core 2,025 passed, none failed.
- `git diff --stat origin/master -- src/Dimenship.Core` names the five files above and no other.
- `tools/replay-diff.sh origin/master`: exit 0, 20 reports identical, none differ. Run before the cleanup pass, which
  changed nothing under `src/Dimenship.Core` or `tools/`.
- The exported build's `--verify-checkpoints`: thirteen `ok` lines, exit 0, and no file under `dimenship/demo/checkpoints` changed.
- `tools/rehearse.sh build/rehearsal/run`: exit 0, `Result: CLEAN`, the demo played through in 6:06.
- After the cleanup pass the in-game driver was run again: the two-bot replay, a press on a lane, on a mark and on a
  line of the report, the tooltips of a span, a transit and a mark, a simulation, the narrow window, the corridor and
  a pad's live feed are as in the pictures, and the moment's line stands where its tick does and moves as it plays.
- The Slow suites were not run.
