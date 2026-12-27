# A Replay Names the Rule Behind What a Bot Does: Implementation Plan

Status: Built, 2026-12-27. *As built*, at the end, says what differs. The owner asked for step 3 to be planned and built in one go.
Spec: `docs/superpowers/specs/2026-12-27-trip-simulation-and-analysis-design.md` (approved by the owner, 2026-12-27),
Decisions 16 and 17, with 1 to 3 as common ground. The plan argues from it, and an executor reads both. Issue #136.
Steps 1 (#134) and 2 (#135) are built, and the *As built* sections of their plans
(`2026-12-27-trip-simulation.md`, `2026-12-27-replay-lanes-and-marks.md`) say what the code is today.

> **For agentic workers:** REQUIRED SUB-SKILL: use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** with a bot picked on a replay, one sentence says what it is doing and which rule of its program made it so,
at every moment of the work, and at the log's VERBOSE level the rocks its pick weighed.

**Architecture:** the kernel flies a trip a second time on request with a recorder in the code that flies it, and
answers a trace: for each bot, each time what it is told to do or why changes, the tick and the cause. The picker
gains a reading that says what it did with every rock, and the rule runner can say where each action it reaches
stands in the program. A shell model words a trace entry and the lane's span into one sentence from one table, and
the replay view shows it for the bot picked. Nothing is saved, nothing is added to the snapshot, and no command is
added.

**Tech stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1.

## Why

A lane shows that a bot waited forty seconds. It does not say which rule of its program made it wait, which is what
the player has to know to change the program. This is the half of #115 the issue was opened for.

## Global constraints

- **The kernel changes in four places and no other:** `TargetPicker` gains `Weigh`; `RuleRunner` gains a run that is
  watched; `FieldTrip` takes a recorder; and a new `Content/FieldTrace.cs` holds the trace and its recorder.
  `FieldRun.Of` may gain an internal door for the recorder. `FieldRun`'s members, `RunNote`, the snapshot, the save,
  the commands and the content do not change.
- **No rule by which a trip is flown changes.** `tools/replay-diff.sh origin/master` shows no difference, and the
  demo's thirteen checkpoints verify without being recorded again. The save stays version 17.
- **The trace is made by the code that flies the trip** (Decision 16). Nothing outside `FieldTrip` reads a program to
  find a cause, in the kernel or the shell (spec, Anti-goals).
- No `float`, `double` or `decimal` in `Dimenship.Core`; ticks and amounts are `long`.
- A decision is the shell model's and has a test; Godot code draws what it is handed.
- No colour, size or face is named outside `ShellPalette` and `ShellTheme`.
- **Every word this step shows is in `ReasonWords`** (Task 4), one table, so the owner's choice in Task 0 is an edit
  to one file. A rule's line is `RuleText`'s words and is never written a second time.
- New public types carry the house's doc comments: what the thing is, what was rejected, what goes wrong otherwise.
- One Godot process at a time on this machine, in the background.
- Quick tests after every task: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow&TestCategory!=Medium"`.
- No timing is measured and no number is tuned.

## Calls made where the spec left room

Each is the plan's, not the owner's, and the report to the owner lists them.

- **An entry is added when the decision differs from the bot's last**: another cause, rock or action, another recall,
  or a pick whose rocks are refused by other stages than before. The same decision made again adds none, so a bot
  that waits forty ticks has one entry and not forty. A rock's distance and load move every tick and are not compared.
- **A wait names the last target line reached that found nothing.** A cycle may reach several; the last is the one
  after which the bot had no target.
- **A target kept reads as the pick that chose it.** The bot cuts rock 5 because it picked rock 5, so the sentence is
  the pick's. The verbose reading adds the tick it was picked, and its rows are the rocks as that pick weighed them.
- **A press on a lane picks its bot and still moves the replay**, as it does today. A press on a mark picks its
  lane's bot too. The pick lasts until the replay closes.
- **The camera follows the bot picked**, since the default pick is the bot the camera follows and a sentence about a
  bot off the picture explains nothing. If that needs more than `MissionTimeline` taking the lane to follow and the
  feed view handing it over, leave the camera as it is and record it under *Left for later* in *As built*.
- **A trace that does not agree with the trip's run shows nothing.** `ReplayReasons.Of` answers null when the run
  flown while tracing is not the mission's run; a sentence then would explain a trip that did not happen.
- **Outside the work there is no sentence**: the craft is in transit and no program runs.

## The words, to be confirmed in Task 0

**Confirmed on 2026-12-27.** The owner chose variant A of `docs/art/trip-simulation/notes.md` (the sentence in a line under
the lanes, a pointer before the picked bot's name, the VERBOSE rows over the picture's foot) and changed no word of
this table.

`ReasonWords` builds `{NAME} · {DOING} · {CAUSE}`. `{NAME}` is the lane's name, so a copy reads `HM-K8 (VIRTUAL)`.

| Doing, by the lane's span and the leg under it | Text |
| :--- | :--- |
| Flying, to a rock / to the craft | `FLYING TO ROCK 5` / `FLYING HOME` |
| Cutting | `CUTTING ROCK 5` |
| Unloading | `UNLOADING` |
| Waiting, holding, idle: at a rock / at the craft | `WAITING AT ROCK 3` / `HOLDING CARGO AT THE CRAFT` / `IDLE AT THE CRAFT` |

| Cause | Text |
| :--- | :--- |
| Picked, a sort among the stages | `{RULE}: {the first sort's words}, first of {n}` |
| Picked, no sort | `{RULE}: target = rock, first of {n}` |
| Found nothing, one stage refused every rock | `{RULE}: {that stage's words} refused all {n} rocks left` |
| Found nothing, several stages | `{RULE}: its filters refused all {n} rocks left` |
| Found nothing, a kind the field has none of | `{RULE}: {target = kind} matches nothing here` |
| Kept | the words of the pick that chose it |
| Returned, under an `if` | `{RULE}: if {condition}` |
| Returned, under an `else` | `{RULE}: else, after if {condition}` |
| Returned, under neither | `{RULE}: return to craft` |
| No target line reached | `NO RULE GAVE IT A TARGET` |
| Recalled | `THE CRAFT RECALLED IT: THE HOLD IS FULL` / `THE FIELD IS CLEARED` / `THE WORK LIMIT IS REACHED` |
| Cannot work the field | `IT CANNOT WORK THE FIELD: {BotLackText}` |

`{RULE}` is the rule's name in capitals, as `RuleText.Lines` heads it. `{n}` counts the rocks no `where` refused.
One rock reads `the only rock left` in place of `all 1 rocks left`.

**At VERBOSE** the sentence is followed by rows:

```
TICK 142 · DECIDED AT TICK 118            (a kept target adds: · PICKED AT TICK 96)
ROCK 3 · 120 M · 1 LOCK · 1,400 KG · REFUSED BY where locks < 1
ROCK 5 · 40 M · 0 LOCKS · 800 KG · 1ST
```

One row a rock the pick weighed, in number order, its numbers in the order and units the target kind declares them
(`RuleText` writes a stage's amount; expose that and do not write a second), then the stage that refused it or its
place among those left. A cause with no pick has the first row alone.

## Review focus

- **Two actions that read alike** (a `return to craft` in each of two rules): the sentence names the one that set
  the course. Causes are told apart by path, never by a step's value.
- **A bot that waits while the field changes round it**: the trace gains an entry when a refusal changes and not one
  a tick.
- **The ticks at the edges**: the tick a decision is made, the first tick of the work and its last. The entry in
  force is the latest at or before the tick, and the work's end is outside it.
- **A program edited or deleted since the trip**: the sentence reads the crew's copy the mission kept, and a
  simulation's reads the copy's program.
- **Sixteen rocks at VERBOSE in the shortest console and a narrow window**: the rows take nothing from the lanes or
  the row of controls, and a long sentence is cut short and never wrapped.

---

### Task 0: The owner chooses where the sentence and the verbose rows stand

**Files:** `docs/art/trip-simulation/mockup.html`, `notes.md`, pictures `reasons-*.png` beside them.

- [x] **Step 1:** Extend the mockup with three variants, each drawn at the console's usual size, at the shortest
  console and in a narrow window, with one bot and with eight, at the plain level and at VERBOSE with sixteen rocks.
  Each shows where the sentence stands, how the picked bot's lane is told from the others, and where the verbose rows
  go. One variant puts the sentence in a line under the lanes, as the spec says; the others may differ where they
  have a reason, which `notes.md` states with what each costs in picture height.
- [x] **Step 2:** Show the owner the pictures side by side with the words table above, and wait. Tasks 1 to 5 do not
  wait for the answer; Task 6 does.
- [x] **Step 3:** Write the choice, and any word the owner changed, into `notes.md` and this plan's words table.
  Commit: `docs: where a replay's sentence stands, as the owner chose`.

### Task 1: The picker says what it did with every rock

**Files:** modify `src/Dimenship.Core/Programs/TargetPicker.cs`; test `tests/Dimenship.Core.Tests/Programs/TargetPickerTests.cs`.

**Produces:**

```csharp
/// One candidate as a pick left it: the stage that left it out, by its place in the stages, or its place among
/// those left, from 1. Exactly one of the two is set.
public sealed record Weighed(int Number, IReadOnlyDictionary<string, long> Numbers, int? RefusedBy, int? Place);

/// A pick with its working shown: what was chosen, and every candidate in number order.
public sealed record Weighing(int? Chosen, IReadOnlyList<Weighed> Candidates);

public static Weighing Weigh(IReadOnlyList<TargetStage> stages, IReadOnlyList<TargetCandidate> candidates);
```

A candidate is refused by the first stage that leaves it out: a `where` that reads false or names a property it
lacks, or a `sort` by a property it lacks. `Pick` stays as it is.

- [ ] **Step 1: Write the failing tests.**
  - `Weigh_ChoosesWhatPickChooses`: over every stage list and candidate list the file already tests, and over 500
    seeded random ones (up to 6 stages of the three kinds over three number properties, up to 16 candidates, some
    lacking a property), `Weigh(s, c).Chosen == Pick(s, c)`.
  - `ACandidateAWhereRefuses_NamesThatStage`, `ACandidateLackingASortsProperty_IsRefusedByThatSort`.
  - `ThoseLeft_ArePlacedAsTheSortsOrderThem_AndTiesByTheLowerNumber`: places are 1 to the count left, and place 1 is
    `Chosen`.
  - `WithNoStages_EveryCandidateIsPlacedByItsNumber`, `WithNoCandidates_NothingIsChosenOrWeighed`.
- [ ] **Step 2:** Run them; they fail to compile.
- [ ] **Step 3:** Implement `Weigh`.
- [ ] **Step 4:** Quick tests pass.
- [ ] **Step 5:** Commit: `feat: the target picker can say what it did with every candidate`.

### Task 2: The rule runner says where each action it reaches stands

**Files:** modify `src/Dimenship.Core/Programs/RuleRunner.cs`; test `tests/Dimenship.Core.Tests/Programs/NamedRuleTests.cs`.

**Produces:**

```csharp
/// Told the path of each action just before the cycle is handed it.
public interface IRunWatch { void Reaching(string path); }

public static RunEnd Run(FacilityProgram program, IProgramCycle cycle, IRunWatch? watch);
```

`Run(program, cycle)` is `Run(program, cycle, null)`. Paths are `ProgramPath`'s and are built only while watched, so
a room's call and an untraced trip make none.

- [ ] **Step 1: Write the failing tests.**
  - `AWatch_IsToldThePathOfEveryActionReached_InTheOrderReached`, over a program with a branch taken, a branch not
    taken, an `else`, an `else if` and an `exit`.
  - `EveryPathTold_IsThePathTheTextPrintsThatStepAt`: `ProgramPath.Step(rules, path)` is the very step handed to the
    cycle (`Is.SameAs`), for every shipped program.
  - `AnActionNotReached_IsNeverTold`, `NothingIsToldAfterAnExit`.
  - `AWatchedRun_EndsAsTheUnwatchedOneDoes`: equal `RunEnd`, and the cycle handed the same actions.
- [ ] **Step 2:** Run them; they fail.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Quick tests pass.
- [ ] **Step 5:** Commit: `feat: a run of a program can be watched, action by action, by where each stands`.

### Task 3: The kernel gives a trace of one trip

**Files:** create `src/Dimenship.Core/Content/FieldTrace.cs`; modify `FieldTrip.cs`, `FieldRun.cs` (an internal door
only), `src/Dimenship.Core/CLAUDE.md`; create `tests/Dimenship.Core.Tests/Content/FieldTraceTests.cs` and a seeded
generator of bot programs beside `FieldVessel` (`RandomBotPrograms.Of(ulong seed)`: one to four rules over the bot's
three facts, `cargo is … % full`, `target` with up to six stages over distance, locks and load, `return to craft` and
`exit`, kept only when `ProgramCheck` finds no fault).

**Consumes:** `TargetPicker.Weigh`, `RuleRunner.Run(program, cycle, watch)`.

**Produces:**

```csharp
public enum TraceCause { Picked, FoundNothing, Kept, Returned, NoTargetLine, Recalled, CannotWork }

public enum RecallCause { HoldFull, Cleared, WorkLimit }

/// One change in what a bot is told to do, or in why. At: the tick of the work, from 0.
/// Rock: Picked, Kept. Action: the path of the action that set it; Picked, FoundNothing, Returned.
/// Weighed: Picked, FoundNothing; null where the target's kind is not the field's. PickedAt: Kept.
/// Recall: Recalled. Lack: CannotWork, else BotLack.None.
public sealed record TraceEntry(
    long At, TraceCause Cause, int? Rock = null, string? Action = null, Weighing? Weighed = null,
    long? PickedAt = null, RecallCause? Recall = null, BotLack Lack = BotLack.None);

public sealed class FieldTrace
{
    public static FieldTrace Of(
        StratumDefinition site, FacilityArchetype? dock, IReadOnlyList<CrewMember> crew, ContentCatalog catalog, ulong seed);
    public static FieldTrace Of(
        FieldRules rules, IReadOnlyList<FieldRock> rocks, ItemId item, long hold, IReadOnlyList<CrewMember> crew, ContentCatalog catalog);

    public FieldRun Run { get; }                                    // the run flown while tracing
    public IReadOnlyList<IReadOnlyList<TraceEntry>> Bots { get; }   // as Run.Bots: by place in the crew, not by bay
    public TraceEntry At(int bot, long tick);                       // the latest entry at or before the tick
}
```

What `FieldTrip.Decide` records, by the branch it takes and nothing else:

| Branch of `Decide` | Entry |
| :--- | :--- |
| The bot lacks something | `CannotWork`, its lack |
| The recall stands | `Recalled`, which |
| The cycle ends going home | `Returned`, the `return to craft` that set it and no later pick overwrote |
| A target set this cycle | `Picked`, the `target` action, its rock and its weighing |
| A target held from before | `Kept`, its rock and the tick of the pick that chose it |
| No target, a target line reached | `FoundNothing`, the last such line and its weighing |
| No target, none reached | `NoTargetLine` |

A traced flight asks `Weigh` and takes its `Chosen`; an untraced one asks `Pick` as today. With no recorder
`FieldTrip` does no new work.

- [ ] **Step 1: Write the failing tests.**
  - `TheRunFlownWhileTracing_IsTheRunFlownWithout`: `FieldTrace.Of(...).Run` equals `FieldRun.Of(...)` for every
    shipped mining program and every program of `FieldRunTests`' own, crews of one to the Rift's most bots, 25
    seeds; and for 50 generated programs on 5 seeds each. A `Medium` twin runs more of both, as many as leave the kernel's
    Medium tests inside CI's two minutes.
  - `EveryBot_HasACauseFromTheFirstTick_AndNeverTwoAtOneTick`.
  - `APick_NamesItsAction_ItsRock_AndEveryRockLeft`: the action's path resolves to the `SetTarget` reached, the
    weighing holds every rock with anything left, and place 1 is the rock.
  - `ATargetKept_NamesItsRock_AndTheTickItWasPicked`.
  - `ATargetLineReachedWhileOneIsHeld_IsNoCause`.
  - `APickThatFindsNothing_LeavesAnEarlierReturnTheCause`, `AReturnThatAPickBelowOverwrites_IsNotTheCause`.
  - `OfTwoReturnsThatReadAlike_TheOneThatSetTheCourseIsNamed`.
  - `AWait_NamesTheLastTargetLineThatFoundNothing`, `ATargetOfAKindTheFieldLacks_FoundNothing_AndWeighedNothing`.
  - `AProgramThatReachesNoTargetLine_SaysSo`.
  - `FromTheRecallOn_TheCauseIsTheRecall` (three cases, one a recall).
  - `ABotThatCannotWork_HasTheOneEntry_ItsLack`.
  - `TheSameDecisionMadeAgain_IsNotASecondEntry`, `AWaitWhoseRefusalsChange_IsANewEntry`.
  - `At_AnswersTheEntryInForce_AtTheTickADecisionIsMade_AndBeforeTheNext`.
  - `ACrewOfNobody_HasNoBots`.
- [ ] **Step 2:** Run them; they fail to compile.
- [ ] **Step 3:** Implement. The cycle keeps, beside what it sets, the path that set it; the recorder compares with
  the bot's last entry and adds or does not.
- [ ] **Step 4:** Quick tests pass, `CoreAssemblyTests` included. `git diff --stat origin/master -- src/Dimenship.Core`
  names only `TargetPicker.cs`, `RuleRunner.cs`, `FieldTrip.cs`, `FieldRun.cs`, `FieldTrace.cs` and `CLAUDE.md`.
- [ ] **Step 5:** Add to the kernel's `CLAUDE.md`, under the rock field's trip: the invariant in two sentences and a
  pointer to Decision 16.
- [ ] **Step 6:** Commit: `feat: the kernel can say, for one trip, what each bot was told to do and why`.

### Task 4: A trace and a lane's span make one sentence

**Files:** create `src/Dimenship.ShellModel/Missions/ReplayReasons.cs`, `ReasonWords.cs`; test
`tests/Dimenship.ShellModel.Tests/ReplayReasonsTests.cs`; a line in `src/Dimenship.ShellModel/CLAUDE.md`.

**Consumes:** `FieldTrace`, `ReplayLanes` (its spans, names, `WorkStart`, `WorkEnd`), `RuleText`, `ProgramPath`,
`BotLackText`.

**Produces:**

```csharp
public sealed class ReplayReasons
{
    /// Null for a trip with no lanes, and where the run flown while tracing is not the trip's own.
    public static ReplayReasons? Of(
        ReplayLanes lanes, FieldRun run, StratumDefinition site, FacilityArchetype? dock,
        IReadOnlyList<CrewMember> crew, ContentCatalog catalog, ulong seed);

    public string Sentence(int lane, long ticksFromLaunch);              // "" outside the work
    public IReadOnlyList<string> Rows(int lane, long ticksFromLaunch);   // the verbose rows; none outside the work
}
```

`crew` is in bay order, each with the program the mission kept or the copy flew.

- [ ] **Step 1: Write the failing tests**, on trips flown through the kernel (`Runs`, `Missions`):
  - One test a row of the words table, each on a program built to bring it about, asserting the whole sentence.
    Among them the spec's four, in today's words: a wait refused by `where locks < 1`, a flight to the nearest of
    several, a flight home under `if cargo is >= 100 % full`, and a flight home on the recall.
  - `ThereIsASentence_AtEveryTickOfTheWork_ForEveryBot`, on a shipped trip and on a crew with a bot that stays aboard.
  - `OutsideTheWork_ThereIsNone`.
  - `TheDoing_IsTheWordOfTheLanesSpan`: every sentence's doing begins with `ReplayWords.Of` of the span under it.
  - `AKeptTarget_ReadsAsThePickThatChoseIt`.
  - `TheRows_HoldEveryRockThePickWeighed_ItsNumbers_AndWhatRefusedItOrItsPlace`, and `ACauseWithNoPick_HasTheOneRow`.
  - `TheSentence_ReadsTheProgramTheTripFlew`: a crew program whose rule is named unlike any the catalog holds.
  - `ARunThatIsNotTheTraces_HasNoReasons`: `Of` handed another seed's run answers null.
- [ ] **Step 2:** Run them; they fail to compile.
- [ ] **Step 3:** Implement. `ReasonWords` holds every word and takes no decision; `ReplayReasons` finds the span, the
  leg and the entry.
- [ ] **Step 4:** Quick tests pass.
- [ ] **Step 5:** Commit: `feat: what a bot is doing on a replay, and the rule behind it, read as one sentence`.

### Task 5: The Missions model keeps the reasons and the bot picked

**Files:** modify `src/Dimenship.ShellModel/Missions/MissionMonitorModel.cs`, `SimulatedTrip.cs`, and
`MissionTimeline.cs` if the camera is to follow the pick; tests in `MissionMonitorModelTests.cs`, `SimulatedTripTests.cs`.

**Produces:**

```csharp
// MissionMonitorModel
public ReplayReasons? Reasons { get; private set; }   // made with Lanes in Open and OpenSimulation, cleared in EndReplay
public int? PickedLane { get; private set; }          // null until a press; cleared in EndReplay
public void PickLane(int lane);                       // ignored when no lanes or out of range
// SimulatedTrip
public ReplayReasons? Reasons(ReplayLanes lanes, ContentCatalog catalog);
```

`Open` makes a flown trip's from `PastFields.Of(mission.Id, snapshot, catalog)` and `SimulatedTrip.AsFlown`, so the
crew is the mission's own. `OpenSimulation` takes the catalog too.

- [ ] **Step 1: Write the failing tests.** `AReplayOfAFieldTrip_HasReasons`, `ASimulation_HasReasons_ThatNameItsCopies`,
  `TheCorridorsReplay_HasNone`, `ClosingAReplay_ForgetsItsReasonsAndItsPick`, `OpeningAnotherReplay_ForgetsThePick`,
  `APickOutsideTheLanes_IsIgnored`. If the camera follows the pick: `TheViewerFollowsTheLanePicked_WhateverItsBotDoes`
  and `WithNoPick_TheViewerFollowsAsBefore` in the timeline's tests.
- [ ] **Step 2:** Run them; they fail.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Quick tests pass.
- [ ] **Step 5:** Commit: `feat: a replay keeps the reasons of its trip and the bot the player picked`.

### Task 6: The replay shows the sentence for the bot picked

Waits for Task 0. **Files:** `dimenship/scripts/ui/missions/MissionReplayView.cs`, `ReplayLanesView.cs`,
`MissionFeedView.cs` where the chosen look needs it, `src/Dimenship.Shell/ReplayLaneLayout.cs` and its tests for any
new rule of where things stand, `ShellPalette` / `ShellTheme`, `dimenship/scripts/ui/missions/CLAUDE.md`.

**Consumes:** `MissionMonitorModel.Reasons`, `PickedLane`, `PickLane`; `ShellContext.Verbose`.

- [x] **Step 1:** `ReplayLanesView` raises the lane pressed beside the tick; the replay view calls `PickLane`. The
  lane shown is `PickedLane`, else the lane the feed's viewer follows. Its name on its lane is told from the others
  as Task 0 chose.
- [x] **Step 2:** The sentence is set each frame the tick or the lane changes, from `Reasons.Sentence`, cut short and
  never wrapped. With no reasons, or outside the work, its place stays and is empty, so nothing moves when it comes.
- [x] **Step 3:** At `ShellContext.Verbose`, read each frame, the rows stand where Task 0 chose. They take no height
  from the lanes or the row of controls.
- [x] **Step 4: Look at it, in the built game**, one Godot at a time, and keep a picture of each as
  `docs/art/trip-simulation/reasons-built-*.png`:
  1. A two-bot replay mid-work before any press: the sentence is the followed bot's.
  2. After a press on the other lane: its name is marked, the sentence is its, and the replay moved.
  3. A wait: the sentence names the stage that refused the rocks.
  4. A flight home under a rule, and one after the recall.
  5. A simulation: the sentence names a copy as `(VIRTUAL)`.
  6. VERBOSE on, at a pick and at a kept target.
  7. The shortest console and a narrow window, plain and VERBOSE.
  8. In transit and at the replay's end: no sentence, and the report as before.
  9. The corridor's replay and a pad's live feed: unchanged.
- [x] **Step 5:** Add the invariant and a pointer to the missions view's `CLAUDE.md`.
- [x] **Step 6:** Commit: `feat: a replay says what the bot picked is doing, and which rule made it so`.

### Task 7: The documents, and the checks of the whole

- [x] **Step 1:** `docs/design/mission-monitor.md` §9 and `docs/design/game-design.md` §5.12 say what a replay now
  tells, with a revision note; the spec's `Status:` says step 3 is built.
- [x] **Step 2:** `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"`: all pass.
- [x] **Step 3:** `tools/replay-diff.sh origin/master`: exit 0.
- [x] **Step 4:** Export, then `--verify-checkpoints`: thirteen `ok`, exit 0, nothing recorded again. Then
  `tools/rehearse.sh`: clean.
- [x] **Step 5:** One fresh reviewer reads the whole branch against the spec and this plan, the review focus first.
  Fix what matters; list the rest.
- [x] **Step 6:** Add an *As built* section here with what differs and what is left for later, set this plan's
  `Status:`, and commit: `docs: a replay's reasons are built, and their plan says how they were checked`.

## As built

Built in the seven tasks on 2026-12-27, on the branch `claude/replay-reasons-682062`. Under `src/Dimenship.Core` only
`Programs/TargetPicker.cs`, `Programs/RuleRunner.cs`, `Content/FieldTrip.cs`, `Content/FieldRun.cs`, the new
`Content/FieldTrace.cs` and `CLAUDE.md` changed. The save is still version 17, nothing was added to the snapshot, no
command was added, no content changed and no checkpoint was recorded again. What differs from the plan, or goes beyond
the spec:

**The owner's choice (Task 0).** Variant A: the sentence is a line of its own under the lanes. The owner asked for a
page that sets the three variants beside one another before choosing (`mockup.html`, `?reasons=side`). With A came its
mark for the bot picked, a pointer before its lit name, and its place for the verbose rows, in columns over the
picture's foot. No word of the table was changed.

**The kernel (Tasks 1 to 3).**

- **A trace entry may stand at the tick the work ends on.** The recorder writes what `Decide`'s branches did and trims
  nothing; a bot that never leaves has its one entry at tick 0 of a work of no length. The shell treats the work's end
  as outside the work.
- **A target kept names the tick of the trace's entry for its pick** (`PickedAt`). A pick made again the same way is
  not written twice, so that tick is the earlier entry's. Two picks are the same when they choose the same rock and
  refuse the same rocks at the same stages; the order of the other rocks is not compared. The recorder finds the pick
  itself (`TraceRecorder.Keep`, from the bot's last entry), so the trip's `Bot` holds nothing of the trace.
- **`FieldTrace.At` throws** for a negative tick and for a bot outside the crew. The plan did not say.
- **An untraced trip builds no trace entry**: the branches record through `_trace?.Record(...)`. The first build
  handed a new entry to a helper that dropped it, which the review caught against this plan's own words.
- Tests beyond the plan's lists: two returns reached in one cycle, every pick's rocks against the run, every target
  kept against its pick, drawn programs flown three together, and a Medium twin of the run-equality test (60 seeds, 200
  drawn programs on 6 fields) sized to keep the kernel's Medium run under CI's two minutes.

**The words (Task 4).**

- **`RuleText`'s amount was not exposed.** The words table asks for it and the global constraints leave `RuleText.cs`
  out of what this step may change. A rock's reading is cut from the line `RuleText.Words` prints for a where on that
  property, so there is still no second formatter. A public `RuleText.Amount` would be the plain way and is the
  owner's to allow.
- **`THE FIELD IS CLEARED` cannot be flown at a site**: a field holds at least what a trip may land, and the full hold
  is asked first. That row is held by a test of `ReasonWords` alone.
- **A row's ticks count from the launch**, as the replay's clock, its marks and `SeekTick` do. The plan did not say.
  The reviewer leans the other way: at VERBOSE the status bar shows the vessel's tick beside them.
- **A pick among one rock reads `first of 1`**, as the table has it.
- **A return under an `else if` names that `if`'s own condition** (`{RULE}: if {condition}`). The table has no row
  for it.
- **Each row has a tone** (`RowTone`: the heading, the rock chosen, one left behind it, one refused), beside the
  plan's `Rows`. `ReplayReasons.Listed` gives the rows as one list of words and tone (`ReasonRow`), which is what a
  view is handed, and `Rows` and `Tones` are its halves. Variant A's picture lights the rows by what became of each
  rock, and a view that found the chosen one by reading `1ST` would decide what words mean.
- **`ReasonWords.More`** (`+ 9 MORE ROCKS`) is a word the table did not hold. Variant A's picture shows it where the
  rows do not all fit. Which cell it stands in is `ReplayReasons.Shown`'s to say, with a test.

**The model (Task 5).**

- **The camera follows the pick through `StagePose`** (`FollowedOn(lane)`, `KeptInView(beside, lane)`, `LaneOn(lane)`),
  which lives in `MissionTimeline.cs`, and `MissionScene` carries the lane (`Picked`), one property more than the plan
  named.
- **`PickLane` for a lane the trip has not leaves an earlier pick as it was.**
- **`MissionMonitorModel.Said` answers what stands under the lanes** (`ReplaySaid`: the lane, the sentence, the rows
  with a tone each, the name to light). The plan had the view read `Reasons` and `PickedLane`; the review found the
  view deciding four things no test reached, and they moved here with a test each.

**The view (Task 6).**

- **A press on a bot's name picks it and moves nothing.** The plan's only pick moves the replay, so asking about the
  other bot at the moment on screen meant hitting the current tick on its lane.
- **A pick is marked wherever the replay stands; the bot the picture follows only while the line is about it.** The
  plan said "the lane shown". In transit before any press no name is lit.
- **The line stands wherever the lanes stand and goes with them**, with or without reasons, and with the lanes given
  up neither the sentence nor the rows are shown. `ReplayLaneLayout.HeightIn` keeps the line's 20 units free as well,
  so the lanes are given up 20 units sooner than step 2 built them, which is variant A's stated cost.
- **Where not even the heading and a count fit, no row is shown.**
- **The dots between the sentence's parts are not dimmed** as the drawing has them: the sentence is one label.
- `MissionReplayView.Show` takes the model in place of the three things it read off it.
- The pictures `reasons-built-*` were taken by a driver inside the game that was never committed, as step 2's were.
  The wait is a simulation on a program made for the picture (free rocks of no more than 600 kg), since no shipped
  program waits on that field.

**The review.** One fresh reviewer read the whole branch against the spec and this plan, the review focus first. It
found no way for tracing to change a trip and nothing critical. Fixed from it: the view's rules moved to the model,
an untraced trip builds no entry, forty drawn programs and an `else if` joined the sentence's tests (both passed as
written), and three wrong pointers in comments.

**The cleanup.** After the review the branch was read four more times, for what it wrote twice, what could be
simpler, what it wastes and what stands at the wrong depth. Nothing a trip does or a replay shows changed:

- The rows and their tones are one list from the model to the view, where they were two carried side by side and the
  weighing was worded twice a tick. The count cell moved from the view to `ReplayReasons.Shown`.
- The feed is laid out again only when the rows' strip changes height. The heading's tick changes with every tick of
  a playing replay, and each change laid the whole feed out.
- `ReplayLanes.SpanAt` is the one reading of the span under a tick, for a pointer's tip and the sentence.
- A rock's reading cut from a line with no comparison in it is refused, where it was taken from wherever it fell.
- In the kernel, `TargetPicker.Pick` and `Weigh` ask one question of a stage and order by one rule, where each wrote
  both out; the trip's private recall states are `RecallCause`, which mirrored them; and a kept target's pick is the
  recorder's to find.
- Test fixtures written out twice in one project are one.

Left as they are: the drawn-program generator stands in both test projects, which share no code and draw
differently; `MissionReplayView` still asks `Said` once a tick behind a key of its own, and still reckons where the
line stands from `HeightIn`; a cycle's recorder fields stay on `BotCycle`, six references a decision on a trip
nobody traces; and the wording of a row is not kept between ticks.

**How it was checked**, on the final code:

- `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"`: Core 2064, Shell 560, ShellModel 820,
  Replay 104 passed, none failed.
- `tools/replay-diff.sh origin/master`: 20 identical, 0 differ, exit 0.
- `git diff --stat origin/master -- src/Dimenship.Core` names the six files above and no other.
- The exported build's `--verify-checkpoints`: thirteen `ok`, exit 0, with nothing recorded again.
- `tools/rehearse.sh`: CLEAN in 6:06. Of the four runs across this step, one stopped INCOMPLETE: the first of two on
  the build before the cleanup, in `tune_miners` at 5:15 (`could not see the launch screen settle (not on screen)`),
  with no finding and no exception from the code this step changed. The second run of that same build was CLEAN.
  Why the one stopped was not found. The replay is not opened by the rehearsal.
- The verbose rows were looked at again in the built game after the cleanup, at a pick, at a kept target, at the
  shortest console and in a narrow window, and stand as in the kept pictures.
- The Slow suites were not run.

**Left for later, or for the owner.**

- Whether a row's ticks should be the work's own, or worded so they cannot be taken for the vessel's tick.
- Whether a pick among one rock should read `the only rock left`.
- Whether `RuleText` may gain a public amount.
- A bot the report counts as waiting for the whole work reads `WAITING AT THE CRAFT · THE CRAFT RECALLED IT: …` once
  the craft recalls it. Both parts are true and the sentence reads oddly.
- `PointerWide`, `PointerGap` and `SentenceLead` are layout numbers kept in the views.
- A bot's name shows it can be pressed by the cursor alone.
- No test flies a program edited with `ChangeProgram` since the trip; the mechanism is the one the test of a program
  given since the trip holds.
- The rehearsal that stopped also logged `Invalid polygon data, triangulation failed` once from
  `CovertStage.Under._Draw`, the evidence trip's stage, which this step did not touch. No clean run logged it.
