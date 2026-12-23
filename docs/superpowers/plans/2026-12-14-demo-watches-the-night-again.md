# The Demo Watches the Night Again Implementation Plan

Status: Built

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Move the publisher demo from the archive story to the evidence loop: Corridor Watch at a
stratum a day behind, the lead submitted to Mara, a wait spent building up, and her reply.

**Architecture:** The beats, the program puzzle, the stand-in resolver and the story lock stay; their
words and names move (Task 1). The director gains two small mechanisms: objectives that are
suggested rather than required, and a reply that arrives a fixed number of ticks after the lead is
submitted, remembered in `DirectorMemory` (Task 2). The beats are rewritten over them (Task 4) once
the art exists (Task 3), and the playthrough, checkpoints, autopilot and documents follow (Tasks 5–7).

**Tech Stack:** C# / .NET 8, NUnit 4.5.1, Godot 4.7.1 .NET.

**Spec:** `docs/superpowers/specs/2026-12-14-demo-watches-the-night-again-design.md`

## Why

The story dropped the write-once archive. The demo still told it, and the new loop (submit a lead,
wait, reply) is the investigation's core and what a publisher should see.

## Global Constraints

- Site: id `native_day_behind`, label `Native Strata · a day behind`, kind `investigation`, no yield, `unlock: lawyer_request`, `botLimit` 1, `transitTicks` 20, `workTicks` 200 (a 250-tick trip).
- Program: key `corridor_watch`, title `Corridor Watch`; action `Record`; condition `Holding Recording`; waypoints `landing` (Landing Zone), `alcove` (Alcove), `corner` (Corridor Corner).
- Outcomes `Recorded`, `Spotted`, `Stalled`; walk steps `MoveTo`, `WaitForPatrol`, `Record`, `Spotted`, `ReturnToCraft`.
- Beat ids: `archive` → `watch`, `evidence` → `lead`; new `prepare` (DIRECTIVE 8) and `reply`.
- Lead plate button: `SUBMIT TO MARA`. Every other plate keeps `CONTINUE`.
- Story sentences live in `docs/design/story.md` first and are copied from there; no placeholder ships.
- Every objective must last once it holds (CLAUDE.md, the director's rule for any new beat).
- Checkpoints are recorded by `tools/Dimenship.DemoCheckpoints`, never hand-edited.
- Every shipped line art stays inside the traceable subset; a scene's sidecar `canvas` equals its SVG `viewBox` (1600×300).
- One Godot process at a time; preserve each file's line endings.
- D1 rows sum to 9:45; the run must stay under 10:00 with no still screen over 3 s.

## Review Focus

- **A jump (F5–F7) onto `prepare` or `reply`**: the reply clock is restored from the checkpoint, so the reply arrives at the same tick it would have, not anew from the jump. Test in Task 2 (`Restore_KeepsTheTickTheLeadWasSubmitted`) and Task 5 (`EveryCheckpointFrom_Lead_On_RemembersTheSubmitTick`).
- **F8 during the wait with no craft away and no plan running**: it must still run to Mara's reply, not refuse as "nothing under way". Test in Task 2 (`FastForward_RunsToTheReply_WhenNothingElseIsUnderWay`).
- **A presenter who ignores the suggestions**: the beat still ends on the reply and nothing asks for the unticked lines. Test in Task 2 (`ASuggestedObjective_NeverHoldsTheBeat`) and Task 5 (`ThePlaythrough_WithNoSuggestionsTaken_StillEndsOnTheReply`).
- **The first Rift trip counted as the crew trip**: its manifest holds one bot and it launched before the lead; neither may tick the "two bots" line. Test in Task 4 (`TheOneBotRiftTrip_NeverTicksTheCrewLine`).
- **A plan finishing during the wait pauses the driver** (the campaign's rule): the reply must still arrive, because ticks, not wall time, drive it. Covered by Task 5's playthrough, which advances by ticks; the rehearsal in Task 7 shows the real-time effect.

---

### Task 1: The archive's words and names become the corridor's

Mechanical rename, behaviour unchanged except words. The scene keeps its drawing until Task 3; only
its files and place names move.

**Files:**
- Modify: `dimenship/content/catalog/strata.json` (the site, and its `notes`)
- Rename: `dimenship/assets/missions/scenes/native_archive.{svg,json,svg.import}` → `native_day_behind.*` (in the `.json`, places `archive` → `alcove`, `record_shelf` → `corner`; notes follow; regenerate the `.import` with Godot `--headless --import`, never by hand)
- Rename: `src/Dimenship.ShellModel/Demo/ArchiveRetrieval.cs` → `CorridorWatch.cs`; `tests/Dimenship.ShellModel.Tests/ArchiveRetrievalTests.cs` → `CorridorWatchTests.cs`
- Modify: `MissionProgram.cs`, `DemoTimelines.cs`, `DemoPlaythrough.cs`, `DemoDirector.cs`, `CheckpointChoice.cs`, `DemoCheckpoints.cs`, `PublisherDemo.cs` (constant and beat ids only; copy is Task 4)
- Modify: `dimenship/scripts/ui/focus/programs/{ProgramModel,ProgramVocabulary,ProgramLibrary,MissionDraftBridge}.cs`, `dimenship/scripts/ui/{ShellContext,ShellRoot}.cs`, `dimenship/scripts/ui/demo/PresenterKit.cs`, `dimenship/scripts/rehearsal/Autopilot.cs` (site text `NATIVE STRATA · A DAY BEHIND`, beat ids, `drop Wait Until Clear before Record`)
- Modify: every test file the survey lists (`grep -rlE "native_archive|NativeArchive|ArchiveRetrieval|archive_retrieval|TakeSample|HoldingSample|Scorched|Recovered" src dimenship tests tools`), including `DefaultVessel` constants

**Interfaces:**
- Produces: `CorridorWatch` (`Key = "corridor_watch"`, `Landing`, `Alcove = "alcove"`, `Corner = "corner"`, `Waypoints`, `Preset`, `Resolve`, `Walk`); `OutcomeKind { Recorded, Spotted, Stalled }`; `WalkStepKind { MoveTo, WaitForPatrol, Record, Spotted, ReturnToCraft }`; `MissionConditionKind.HoldingRecording`; `MissionActionKind.Record`; `ConditionKind.HoldingRecording` / `ActionKind.Record` in the mock; `PublisherDemo.NativeDayBehind = "native_day_behind"`; `DemoTimelines.DayBehindSite`; `CheckpointChoice.Recorded(DirectorMemory)`.

- [ ] **Step 1: Write the failing test** in `CorridorWatchTests.cs`

```csharp
[Test]
public void ThePreset_IsSpotted_AndItsHeadlineSaysSo()
{
    var outcome = CorridorWatch.Resolve(CorridorWatch.Preset);
    Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Spotted));
    Assert.That(outcome.Headline, Is.EqualTo("Spotted: the drone saw the bot, and nothing was recorded"));
    Assert.That(outcome.Trace.Last(), Is.EqualTo("Rule 3 fired with the patrol in range. Nothing in the program checks for the patrol."));
}

[Test]
public void TheAuthoredFix_IsRecorded()
{
    var outcome = CorridorWatch.Resolve(DemoPlaythrough.AuthoredFix);
    Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Recorded));
    Assert.That(outcome.Headline, Is.EqualTo("Recording made"));
    Assert.That(outcome.Trace.Last(), Is.EqualTo("Recorded clean and carried home."));
}
```

- [ ] **Step 2: Run it to see it fail to compile**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter CorridorWatchTests`
Expected: build error, `CorridorWatch` does not exist.

- [ ] **Step 3: Rename across the tree**

Rename every type, member, constant, file, id and test named in Interfaces, by the table in the
spec's Decision 4. The other copy in `CorridorWatch`: stall traces `Rule {n} sent the bot home without a recording.`,
`The bot held the recording and no rule brought it home.`, `The bot reached the corridor corner and no rule recorded.`,
`The bot never reached the corridor corner.`; the describers `holding a recording` and `record`. The
patrol keeps its name in code and in the trace's two wordings. Doc comments that say archive, shelf
or sample now say corridor, corner or recording. Test names follow (`…Recovered…` → `…Recorded…`).

- [ ] **Step 4: Prove nothing names the archive**

Run: `grep -rniE "native_archive|archive_retrieval|ArchiveRetrieval|TakeSample|HoldingSample|Scorched|record_shelf" src dimenship tests tools --include=*.cs --include=*.json | grep -v "/obj/\|checkpoints/"`
Expected: no output.

- [ ] **Step 5: Run all suites**

Run: `dotnet build DimenshipGame.sln && dotnet test DimenshipGame.sln`
Expected: 0 errors, 0 warnings; every suite passes except `TheShippedCheckpoints_AreWhatRecordingGivesToday`, which Step 6 fixes.

- [ ] **Step 6: Re-record the checkpoints and run the suites again**

Run: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints && dotnet test DimenshipGame.sln`
Expected: twelve pairs rewritten (`07-watch` and `11-lead` replace `07-archive` and `11-evidence`; delete the old two pairs); all suites pass.

- [ ] **Step 7: Commit**

`refactor: the archive is a corridor a day behind, and its sample a recording`

---

### Task 2: Suggested objectives and a reply on Mara's own clock

**Files:**
- Modify: `src/Dimenship.ShellModel/Demo/Beat.cs`, `DemoDirector.cs`, `DirectorMemory.cs`, `DemoCheckpointFile.cs`, `FastForward.cs`
- Modify: `dimenship/scripts/ui/demo/PresenterKit.cs` (pass `director.ReplyPending` to `FastForward.Run`)
- Test: `tests/Dimenship.ShellModel.Tests/DemoDirectorTests.cs`, `DemoCheckpointFileTests.cs`, `FastForwardTests.cs`

**Interfaces:**
- Produces:
  - `Objective(string Text, Func<DemoState, bool> Done, bool Suggested = false)`
  - `Beat(..., string? RecordsFlag = null, string? CloseText = null, bool SubmitsLead = false)`
  - `DemoState(..., DebriefRecord? LastDebrief, long? LeadSubmittedAt = null)`
  - `DirectorMemory(..., long? LastDebrief, long? LeadSubmittedAt)`; checkpoint file `Version = 2`, field `leadSubmittedAt` (required to be stated, may be null)
  - `DemoDirector.LeadSubmittedAt` (`long?`) and `DemoDirector.ReplyPending` (`bool`: tracking, the lead submitted, and some required objective of the current beat still unticked; the only beat tracked after the lead is the wait, whose one required objective is the reply)
  - `FastForward.Run(snapshot, advanceOneTick, objectiveReady, long cap = Cap, bool storyPending = false)`: `storyPending` counts as something under way

- [ ] **Step 1: Write the failing tests** (in `DemoDirectorTests`, over a two-beat hand-built list as the file's other tests do)

```csharp
[Test] public void ASuggestedObjective_NeverHoldsTheBeat()
// A tracking beat with one required objective (true) and one suggested (false): Observe returns
// true and the director is on the next beat.

[Test] public void ASuggestedObjective_StillTicks()
// Both true: Ticks is [true, true] at the moment before moving on (observe a beat whose required
// objective is false; assert the suggested one's tick latched).

[Test] public void AcknowledgingABeatThatSubmitsTheLead_RemembersTheTick()
// Observe at tick 400, Acknowledge a plate with SubmitsLead: LeadSubmittedAt == 400, and
// Remember().LeadSubmittedAt == 400. A plate without it leaves LeadSubmittedAt null.

[Test] public void Restore_KeepsTheTickTheLeadWasSubmitted()
// Restore a memory with LeadSubmittedAt 400: the director's LeadSubmittedAt is 400 and the next
// Observe hands it to DemoState.
```

In `DemoCheckpointFileTests`: `AVersionOneFile_IsRefused` and `TheLeadTick_RoundTrips` (400 and null). In
`FastForwardTests`: `FastForward_RunsToTheReply_WhenNothingElseIsUnderWay` (no craft, no plan,
`storyPending: true`, `objectiveReady` true from tick 30 on: returns 30) and
`FastForward_StillRefusesWhenNothingIsPending` (as today with `storyPending: false`: returns 0).

- [ ] **Step 2: Run them to see them fail**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "DemoDirectorTests|DemoCheckpointFileTests|FastForwardTests"`
Expected: build errors on the new members.

- [ ] **Step 3: Implement**

The director moves on when every objective that is not `Suggested` is ticked; a beat whose
objectives are all suggested moves on at once when tracked. `Acknowledge` on a `SubmitsLead` beat
records the tick of the last snapshot observed. The file's version bump refuses version 1 by the
existing `VersionRefusal` path.

- [ ] **Step 4: Run all ShellModel tests**

Run: `dotnet test tests/Dimenship.ShellModel.Tests`
Expected: all pass, but the shipped-checkpoint tests fail on version 1; re-record as in Task 1 Step 6 and rerun: all pass.

- [ ] **Step 5: Commit**

`feat: a beat can suggest work it does not wait for, and remembers when the lead went to Mara`

---

### Task 3: The corridor, the cleaner and the lead's drawing

**Files:**
- Replace: `dimenship/assets/missions/scenes/native_day_behind.svg` and `.json` (the corridor outside Varn's lab at night: lab door, alcove, corridor corner, the craft's station at the left; places `landing`, `alcove`, `corner`, `patrol_post`, `patrol_watch`, `cleaner_in`, `cleaner_out`, walkers 22 units above the floor; top and bottom 40 units hold no place)
- Create: `dimenship/assets/missions/glyphs/cleaner.svg` (+ `.import`), a 64-unit walker filled only in white
- Create: `dimenship/assets/demo/corridor.svg` (+ `.import`, Keep File), the corridor at night with the cleaner walking it alone, inside the traceable subset
- Modify: `src/Dimenship.Shell/MissionGlyphs.cs` (`Side("cleaner") == 64`)
- Modify: `src/Dimenship.ShellModel/Missions/MissionTimeline.cs` (a fifth, defaulted member `IReadOnlyList<TimelineEvent>? Cleaner = null`; `StagePose` gains `Leg? Cleaner = null`, joined to its hand-written `Equals` and `GetHashCode`)
- Modify: `src/Dimenship.ShellModel/Demo/DemoTimelines.cs` (`DayBehind(MissionWalk walk)` adds the cleaner's one `Move` from `cleaner_in` to `cleaner_out` over constants `CleanerEnters`, `CleanerLeaves`)
- Modify: `dimenship/scripts/ui/missions/{MissionScene,MissionArtLibrary}.cs` (a cleaner actor drawn from her leg; a `Record` mark: a lit frame toward the corridor while the bot's `Doing` is the record step)
- Test: `tests/Dimenship.ShellModel.Tests/DemoTimelinesTests.cs`, `SceneArtTests.cs`, `MissionTimelineTests.cs` (or wherever `StagePose` equality is tested)

**Interfaces:**
- Consumes: Task 1's `CorridorWatch`, `WalkStepKind.Record`.
- Produces: `MissionTimeline.Cleaner`, `StagePose.Cleaner`, the art path `demo/corridor.svg`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void TheCleanerWalksPastTheCorner_WhileTheFixedProgramRecords()
// For DemoTimelines.For(DayBehindSite, DemoPlaythrough.AuthoredFix, work): the bot's Record
// event's span lies inside the cleaner's Move span.

[Test] public void TheCleanersWalk_IsTheSameForEveryProgram()
// The Cleaner list is equal (by sequence) for the Preset and the AuthoredFix.

[Test] public void ATimelineWithNoCleaner_PosesNoCleaner()
// The Rift's timeline: StagePose.At(...).Cleaner is null at every 50 permille.

[Test] public void TwoPosesDifferingOnlyInTheCleaner_AreNotEqual()
```

The existing guards then hold the art: `EveryPlaceATimelineNames_IsPlacedInItsScene`,
`EveryShippedScene_HasASidecarCanvasEqualToItsSvgViewBox`, `EveryShippedLineArt_TracesWithNoWarnings`
and `EveryGlyph_IsWellFormed_OnTheSquareItsActorStandsIn_AndFilledOnlyInWhite`.

- [ ] **Step 2: Run them to see them fail**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "DemoTimelinesTests|SceneArtTests|MissionTimeline"`
Expected: build errors on `Cleaner`.

- [ ] **Step 3: Draw the art and implement the timeline**

Choose `CleanerEnters` and `CleanerLeaves` from the fixed walk's Record span with at least 40
permille on either side.

- [ ] **Step 4: Run all suites and import**

Run: `dotnet test DimenshipGame.sln && "$GODOT" --headless --path dimenship --import`
Expected: all pass (re-record checkpoints first if only the shipped-checkpoint test fails); the import exits 0.

- [ ] **Step 5: Look at it**

Run a free-play game on the debug menu's route to the day-behind site, or a presenter Campaign jumped
by F7 to `watch`, launch, and take a screenshot of the Missions feed mid-trip and at the record.
Expected: the corridor traces on, the drone sweeps, the cleaner crosses while the fixed bot records.
Back up and restore `layout.json` around a free-play run.

- [ ] **Step 6: Commit**

`feat: the corridor a day behind is drawn, and the cleaner walks it`

---

### Task 4: The beats tell the evidence loop

**Files:**
- Modify: `docs/design/story.md` §2 (beat 8's sentence becomes the lead plate's; a beat 9, Mara's reply; the proposal paragraph goes)
- Modify: `src/Dimenship.ShellModel/Demo/PublisherDemo.cs`
- Modify: `dimenship/scripts/ui/demo/StoryPlate.cs` (the button reads `beat.CloseText ?? "CONTINUE"`), `ObjectiveChecklist.cs` (a suggested objective's text in `ShellPalette.TextFaint` with the prefix `Suggested · `, and its mark `○` until ticked)
- Test: `tests/Dimenship.ShellModel.Tests/PublisherDemoTests.cs`, `DemoArtTests.cs`

**Interfaces:**
- Consumes: Task 2's `Objective.Suggested`, `Beat.CloseText`, `Beat.SubmitsLead`, `DemoState.LeadSubmittedAt`; Task 3's `demo/corridor.svg`.
- Produces: `PublisherDemo.ReplyLagTicks` (`const long`, set in Task 5), `PublisherDemo.ReplyArrived(DemoState) : bool`, beats `lead` (plate, `CloseText "SUBMIT TO MARA"`, `SubmitsLead`, art `demo/corridor.svg`), `prepare` (DIRECTIVE 8, art `demo/launch_pad.svg`) and `reply` (plate, kicker `A MESSAGE FROM HOME`, art `demo/lawyer.svg`).

The copy is the spec's Decisions 5–7, verbatim: the lead sentence, the wait's body and hint, the
four objectives (`A second extraction bot is assembled`, `Two bots sent to the Shallow Rift`,
`The craft is home` suggested; `Mara's reply arrives` required), and Mara's reply. Beats 4–6 change
their words to the spec's table (the evidence bot "can watch unseen"; the program is Corridor Watch;
DIRECTIVE 6 is "Watch the night again" and names `INVESTIGATION`, `NATIVE STRATA · A DAY BEHIND` and
`CONFIRM LAUNCH`).

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void TheDemoEnds_OnMarasReply()
// Beats' ids end ..., "fix", "debrief", "lead", "prepare", "reply" (the debrief routing kept) and
// the last is a plate.

[Test] public void TheLeadPlate_SubmitsToMara()
// lead: CloseText == "SUBMIT TO MARA", SubmitsLead, Art == ["demo/corridor.svg"].

[Test] public void TheWait_OnlyWaitsForMara()
// prepare: exactly one objective is not Suggested, and its text is "Mara's reply arrives".

[Test] public void MarasReply_ArrivesReplyLagTicksAfterTheLead_AndStays()
// ReplyArrived false at LeadSubmittedAt + ReplyLagTicks - 1, true at + ReplyLagTicks and + 10000,
// false with LeadSubmittedAt null.

[Test] public void TheOneBotRiftTrip_NeverTicksTheCrewLine()
// A snapshot holding a delivered one-bot Rift mission departed before the lead tick: the "Two bots"
// objective is false; a two-bot Rift mission departed after it: true.
```

`EveryStoryPlate_SaysSomething_AndNoPlaceholderShips` and `EveryBeatsArt_IsShippedLineArtThatTraces`
then hold the new plates and art.

- [ ] **Step 2: Run them to see them fail**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "PublisherDemoTests|DemoArtTests"`
Expected: FAIL on the missing beats.

- [ ] **Step 3: Write the story sentences, then the beats**

`docs/design/story.md` first, then `PublisherDemo`. `ReplyLagTicks` starts at 600; Task 5 tunes it.
"A second extraction bot" holds while two whole extraction bots are aboard (hangar or a craft's
manifest) and no order for one is under way. "Two bots sent" holds for a Rift mission whose manifest
carries 2000 of `extraction_bot` and whose `DepartedAtTick >= LeadSubmittedAt`. "The craft is home"
holds when that mission is `Delivered`.

- [ ] **Step 4: Run all suites**

Run: `dotnet test DimenshipGame.sln`
Expected: all pass except the shipped-checkpoint test and any playthrough test that now times out on `prepare`; Task 5 fixes both.

- [ ] **Step 5: Commit**

`feat: the lead goes to Mara, the vessel builds up while she checks, and she replies`

---

### Task 5: The playthrough plays the wait, and the checkpoints follow

**Files:**
- Modify: `src/Dimenship.ShellModel/Demo/DemoPlaythrough.cs` (a `prepare` case: ASSEMBLE an extraction bot while fewer than two are aboard and none is under way; then launch the Rift with `Bots = 2` through the composer, `Fill(1, ExtractionBot)` before taking `Command`; then unload when delivered)
- Modify: `src/Dimenship.ShellModel/Demo/CheckpointChoice.cs` (`prepare` and `reply` resolve by beat with `Recorded` true)
- Modify: `src/Dimenship.ShellModel/Demo/PublisherDemo.cs` (`ReplyLagTicks`, tuned)
- Regenerate: `dimenship/demo/checkpoints/` (fourteen pairs: `12-prepare`, `13-reply` added)
- Test: `DemoPlaythroughTests.cs`, `CheckpointChoiceTests.cs`, `DemoCheckpointsTests.cs`

**Interfaces:**
- Consumes: Task 2's `ReplyPending`, Task 4's beats and `ReplyArrived`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void ThePlaythrough_BringsTheCrewTripHome_BeforeMarasReply()
// Play through: the two-bot Rift mission is Delivered at a tick at least 20 ticks before
// LeadSubmittedAt + ReplyLagTicks, and the director finishes on "reply".

[Test] public void ThePlaythrough_WithNoSuggestionsTaken_StillEndsOnTheReply()
// A playthrough flag that skips the prepare case: the director still finishes, at exactly
// LeadSubmittedAt + ReplyLagTicks.

[Test] public void EveryCheckpointFrom_Lead_On_RemembersTheSubmitTick()
// 12-prepare and 13-reply carry LeadSubmittedAt, equal to each other; every earlier one carries null.
```

`CheckpointChoiceTests`: `AJumpToPrepare_LandsOnItsCheckpoint` and `AJumpToReply_LandsOnItsCheckpoint`.

- [ ] **Step 2: Run them to see them fail**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "DemoPlaythroughTests|CheckpointChoiceTests|DemoCheckpointsTests"`
Expected: FAIL.

- [ ] **Step 3: Implement and tune the lag**

Set `ReplyLagTicks` to the ticks from the lead to the crew trip's delivery in the playthrough, plus
30, rounded up to a multiple of 10, and say so in its doc comment with the measured number.

- [ ] **Step 4: Re-record and run all suites**

Run: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints && dotnet test DimenshipGame.sln`
Expected: fourteen checkpoint pairs; all suites pass.

- [ ] **Step 5: Commit**

`feat: the demo is recorded through the wait to Mara's reply`

---

### Task 6: The autopilot plays the new demo, and D1 is rebalanced

**Files:**
- Modify: `dimenship/scripts/rehearsal/Autopilot.cs` (`prepare`: `Assemble("Extraction Bot")`, then `Launch("MINING", "SHALLOW RIFT")` with bay 2 filled through its picker, wait for landing, UNLOAD TO HOLD, then `FastForward()` until the beat changes; `reply` is a plate and needs no case)
- Modify: `src/Dimenship.ShellModel/Demo/Rehearsal/RehearsalReport.cs` (`RehearsalTargets.D1`, citing the spec's Decision 9)
- Test: `tests/Dimenship.ShellModel.Tests/RehearsalReportTests.cs` (or the file holding D1's tests)

**Interfaces:**
- Consumes: the beat ids, `SUBMIT TO MARA` (the autopilot's Enter acknowledges it as any plate), the holoscreen's `ADD A BOT` and its picker row.

- [ ] **Step 1: Write the failing test**

```csharp
[Test] public void D1_HasTenRows_SummingToNineFortyFive()
// Rows, in order (ms): Intro 45000 [intro]; Build the first Launch Pad 60000 [build_pad];
// Assemble the extraction bot 45000 [extraction_bot]; Extraction mission 60000 [rift];
// The lawyer 30000 [lawyer]; Assemble the evidence bot 45000 [evidence_bot]; Program it 45000
// [program]; Fail, debrief, fix, succeed 135000 [watch, debrief, fix, lead]; While Mara checks
// 90000 [prepare]; Mara's reply 30000 [reply]. Sum 585000.
```

- [ ] **Step 2: Run it to see it fail**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter D1_HasTenRows`
Expected: FAIL (eight rows).

- [ ] **Step 3: Implement D1 and the autopilot's moves**

A move that cannot find `ADD A BOT` or the picker row stops the run and names itself, as every move does.

- [ ] **Step 4: Run all suites, export and rehearse**

Run: `dotnet test DimenshipGame.sln && GODOT=<console exe> timeout 600 tools/export-demo.sh && timeout 1500 tools/rehearse.sh build/rehearsal/night`
Expected: tests pass; the report reaches `reply`, totals under 10:00 near 7:00, and has no still-screen finding. Report any briefing-reveal findings as they are, with the machine's load.

- [ ] **Step 5: Commit**

`feat: the rehearsal plays the wait for Mara, with a crew at the Rift`

---

### Task 7: The documents say what the demo is now

**Files:**
- Modify: `docs/publisher-demo-rehearsal-sheet.md` (the beats from `watch` on, SUBMIT TO MARA, the wait's two suggestions with bay 2, F8 to the reply)
- Modify: `CLAUDE.md` (the demo, Programs-mock, mission and checkpoint passages: the renames, fourteen checkpoints, suggested objectives, the reply clock, the cleaner)
- Modify: `docs/reviews/2026-12-12-publisher-demo-rehearsal.md` (the new run's times)
- Modify: this plan's `Status:` to `Built`

- [ ] **Step 1: Prove the documents name nothing gone**

Run: `grep -nE "Archive Retrieval|native_archive|Native Strata Archive|Take Sample|11-evidence|twelve .ok" CLAUDE.md docs/publisher-demo-rehearsal-sheet.md`
Expected: no output.

- [ ] **Step 2: Commit**

`docs: the demo's papers follow it to Mara's reply`
