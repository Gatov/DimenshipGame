# The Demo Wins Mara Over: Implementation Plan

Status: Built, 2026-12-19. The Windows export and the rehearsal wait for the owner's word.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** After the first mining trip the demo is about a lawyer who doubts the player and is won over by one recording, and no screen asks for a program for the evidence bot.

**Architecture:** First the program comes out: the beats `program`, `debrief` and `fix` go, every evidence trip flies one uploaded mission, and the director becomes a straight walk over beats that reads nothing but the snapshot. Then the bot's editor is deleted and two screens say `MISSION IS UPLOADED`. Then the chat goes in as data (`StoryChat`) timed by the plate's own sequence and drawn by the plate's own frame, so the demo and the Vessel menu show one copy. The words and documents come last.

**Tech Stack:** C#, .NET 8, NUnit 4.5.1, Godot 4.7.1 .NET for the shell.

**Spec:** `docs/superpowers/specs/2026-12-19-demo-wins-mara-over-design.md`. "Decision N" below means that document's.

## Why

Evidence missions are pre-coded (the owner, 2026-12-19), so the demo's lesson, a program the player fixes, teaches something the game no longer asks for. The demo needs another high point, and the story has one: Mara's trust.

## Global Constraints

- `Dimenship.Core` is not touched. No save format, site, recipe or economy changes.
- `Dimenship.Shell` and `Dimenship.ShellModel` never reference Godot. Nothing in the shell hard-codes a colour (`ShellPalette`, `ShellTheme`).
- The words are Decision 2's, letter for letter. They go into `docs/Story v0.1.md` and are copied from there.
- The screen text is `MISSION IS UPLOADED`, from one constant. The tag in the list is `UPLOADED`.
- Chat pace: 45 ms for each character, at least 1,200 ms.
- All reveal time is a sum of `FrameClock.StepMs`; never `Time.GetTicksMsec`.
- Checkpoints are recorded by the tool, never edited by hand.
- Doc comments explain why and name the failure they prevent. Each task updates the `CLAUDE.md` notes of what it changes.
- Commit straight to `master`. Do not push.
- **Tests are functional only**, with `--filter "TestCategory!=Slow"`. No export, rehearsal, replay-diff or Slow run: those wait for the owner's word.
- A test about a removed rule is deleted. Any other failing test is a finding: never loosen an assertion to make it pass.

**Rulings made while planning**

- `CorridorWatch`, `MissionProgram` and the program argument of `DemoTimelines.For` stay, with their tests, because #95 replaces all of it. Only what a *player's* program needed goes.
- With no `Next`, a beat is entered once and its visit always equals its index. `Visit` goes, and a checkpoint is named by index. The file names keep their form (`07-lead`).
- A chat beat is a `BeatKind` of its own, but the overlay shows it as a plate: the same view, the same key handling, the same reading time in the rehearsal.

## Review Focus

1. **A jump back to the lawyer after her request is recorded.** F5 to F7 must not record the flag twice, and a jump to `answer` or later must keep Mara's clock. (Task 1 keeps `FlagToRecord`; Task 3's checkpoint tests)
2. **The bay emptied after the note appeared.** The launch screen's note goes back to what it was. (Task 2)
3. **A key pressed on the fourth message.** It shows the whole chat and does not also continue. (Task 3, in the running game)
4. **The longest chat on a small window, and in the narrower glass of the Vessel menu.** Nothing is cut off at 1280 × 720. (Task 3)
5. **An evidence trip in Free play**, where there is no director: it flies the uploaded mission. (Task 1)

## File map

| File | Responsibility |
| :--- | :--- |
| `src/Dimenship.ShellModel/Demo/CorridorWatch.cs` | `Uploaded`, the mission every evidence trip flies |
| `.../Demo/Beat.cs`, `DemoDirector.cs`, `DirectorMemory.cs` | Beats and the walk over them, without programs |
| `.../Demo/DemoCheckpoint.cs`, `DemoCheckpointFile.cs`, `DemoCheckpoints.cs`, `CheckpointChoice.cs` | Version 4: a beat, its index, Mara's clock |
| `.../Demo/DemoPlaythrough.cs`, `PublisherDemo.cs`, `Rehearsal/` | The path, the words, the targets |
| `.../Missions/EvidenceMission.cs` (new) | The one `MISSION IS UPLOADED` |
| `.../Story/StoryChats.cs` (new, replaces `StoryPlates.cs`) | The three chats |
| `src/Dimenship.Shell/PlateSequence.cs`, `GlassPlateMotion.cs` | A hold for each line; `ChatPace` |
| `dimenship/scripts/ui/focus/programs/UploadedMission.cs` (new) | What Programs shows for the Evidence Bot |
| `dimenship/scripts/ui/demo/PlateFrame.cs`, `StoryPlate.cs`, `ui/intro/CampaignIntro.cs` | The chat, drawn |

---

### Task 1: Every evidence trip flies the uploaded mission, and the demo asks for no program

**Files:**
- Modify: every `src/Dimenship.ShellModel/Demo/` file in the map; `Demo/DemoTimelines.cs`; `Demo/Rehearsal/DemoGlance.cs`, `RehearsalReport.cs`
- Modify: `dimenship/scripts/ui/ShellRoot.cs`, `ShellContext.cs`, `ui/demo/{DemoOverlay,DemoPorts,BriefingPanel,PresenterKit}.cs`, `ui/missions/{MissionMonitorPanel,MissionFeedView,MissionCard}.cs`, `dimenship/scripts/rehearsal/{Autopilot,PresenterHands}.cs`
- Delete: `dimenship/assets/demo/program_card.svg` and its `.import`
- Regenerate: `dimenship/demo/checkpoints/`
- Test: `tests/Dimenship.ShellModel.Tests/{PublisherDemo,DemoDirector,DemoPlaythrough,DemoCheckpoints,DemoCheckpointFile,CheckpointChoice,DemoTimelines,CorridorWatch,DemoArt,FastForward,Rehearsal}Tests.cs`
- Notes: `src/Dimenship.ShellModel/CLAUDE.md`, `dimenship/scripts/ui/demo/CLAUDE.md`, `dimenship/scripts/rehearsal/CLAUDE.md`

**Interfaces (produces):**

```csharp
// CorridorWatch: replaces DemoPlaythrough.AuthoredFix; Key is removed
public static MissionProgram Uploaded { get; }          // Preset's rules, then HoldWhileHostileNear

public sealed record DemoState(WorldSnapshot Snapshot, long? LeadSubmittedAt = null);
public enum BeatKind { Plate, Directive }
// Beat loses Next and OpensProgram. DebriefSource and DebriefRecord are removed.

public sealed class DemoDirector {                      // ctor (IReadOnlyList<Beat> beats)
    public bool Observe(WorldSnapshot snapshot);
    public bool WouldTick(WorldSnapshot snapshot);
    // removed: Visit, LastDebrief, DebriefHintAvailable, ProgramOf
}
public sealed record DirectorMemory(int Index, long? LeadSubmittedAt = null);
public sealed record DemoCheckpoint(string BeatId, DirectorMemory Director);   // StemOf(int index, string beatId)
public sealed record CheckpointEntry(int Index, string BeatId);
// CheckpointChoice.For(entries, beatId); Step(entries, from, delta). Recorded is removed.
public sealed record BeatEntered(int Index, string BeatId, SimulationEngine Engine, DemoDirector Director);
// DemoPlaythrough.Run(engine, catalog, scenario, director, entered = null, beforeObserve = null, takeSuggestions = true)
public sealed record PresenterPace(int ReadBriefingMs, int ReadPlateMs, int ActionMs);
// DemoPorts keeps RunTrip, TripFeatured, RaiseConsole, FeatureTrip, KeysHeldElsewhere, MakeWay, RecordStoryFlag.
// ShellContext loses TripProgram, WatchProgram, PendingProgramKey, SelectedProgramKey, Programs.
```

- [ ] **Step 1: Write the failing tests**

```csharp
// CorridorWatchTests
public void TheUploadedMission_WaitsTheDroneOut_Records_AndGoesHome()
    // Walk(Uploaded).Outcome.Kind is Recorded; its steps' kinds are MoveTo, HoldPosition, Record, ReturnToCraft
    // (copy the exact steps from TheFixesWalk_Holds_Records_AndGoesHome_EachStepNamingItsRule)

// DemoTimelinesTests, replacing TheDayBehindWithNoProgram_IsThePresetsTrip
public void TheDayBehindWithNoProgram_IsTheUploadedMissionsTrip()

// PublisherDemoTests.TheDemo_HasItsTenBeats_InOrder
ids   == "intro","build_pad","extraction_bot","rift","lawyer","evidence_bot","watch","lead","prepare","reply"
directive kickers == "DIRECTIVE 1" .. "DIRECTIVE 6"

// DemoPlaythroughTests.ThePlaythrough_FliesOneCorridorTrip_AndEndsOnTheReply
missions to native_day_behind == 1, Delivered; director Finished; transitions[^1] ends "reply -> finished"
entered indexes == 0..9

// DemoCheckpointFileTests
AVersionThreeFile_IsRefused; a round trip with and without LeadSubmittedAt; a missing index is named by its path

// CheckpointChoiceTests
EveryBeat_ResetsToItsOwnCheckpoint; stepping either way; null past each end

// RehearsalTests.D1_HasNineRows_SummingToEightThirty
45_000, 60_000, 45_000, 60_000, 45_000, 45_000, 105_000, 60_000, 45_000; the seventh row is
"Watch the night again" over "watch", "lead"; Sum == 510_000
```

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "TestCategory!=Slow"`
Expected: does not compile, naming `CorridorWatch.Uploaded` first. Add the interface above with the old behaviour behind it, run again: the tests above fail on their assertions.

- [ ] **Step 3: Implement the model**

`watch`'s objectives read trips to `native_day_behind` with no "undebriefed" filter. `DemoTimelines.For` falls back to `Uploaded`. `DemoDirector.MoveOn` is the next index or Finished. `DemoCheckpointFile.Version` is 4 with `version`, `beat`, `director { index, leadSubmittedAt }`; the version refusal and the stated-null rule for `leadSubmittedAt` stay. Delete the tests of `Next`, the debrief, captured programs and the program's DTOs.

- [ ] **Step 4: Implement the shell**

The monitor, feed and card pass `null` to `DemoTimelines.For`, so a campaign, a demo and Free play draw one trip. Remove `BindDebrief`, `PlaceProgram`, the overlay's debrief and opens-program branches, the autopilot's `program` and `fix` moves with `DropOnto`, and `PresenterHands.Drop` and `Last`. The bot's editor still compiles and is reached until Task 2; it starts from `ProgramLibrary.Create()` held by `ProgramsFocus` itself.

- [ ] **Step 5: Record the checkpoints**

Run: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`
Expected: ten lines, `00-intro` to `09-reply`.

If `ThePlaythrough_BringsTheCrewTripHome_BeforeMarasReply` fails because one trip fewer changed the gap, set `ReplyLagTicks` by its own rule (the measured gap, plus `PresenterTicks`, plus 30, rounded up to ten), write the measurement into its comment, and record again.

- [ ] **Step 6: Run the suite and build the shell**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "TestCategory!=Slow"` and `dotnet build dimenship/Dimenship.csproj`
Expected: all pass; 0 errors, 0 warnings. `grep -rnE "Debrief|OpensProgram|AuthoredFix|program_card" src dimenship/scripts tools tests --include=*.cs` finds nothing.

- [ ] **Step 7: Commit** `feat: the evidence mission is uploaded, and the demo asks for no program`

---

### Task 2: Programs and the launch say MISSION IS UPLOADED, and the bot's editor is gone

**Files:**
- Create: `src/Dimenship.ShellModel/Missions/EvidenceMission.cs`, `dimenship/scripts/ui/focus/programs/UploadedMission.cs` (+ `.uid`)
- Modify: `src/Dimenship.ShellModel/Launch/LaunchComposer.cs`; `dimenship/scripts/ui/launch/LaunchHoloscreen.cs`; `dimenship/scripts/ui/focus/programs/{ProgramsFocus,TargetList,SlotControl,BlockDragData,BlockView,BlockDropStrip,PaletteEntry}.cs`
- Delete, with their `.uid`: `MissionEditor.cs`, `RuleCanvas.cs`, `BlockPalette.cs`, `ProgramModel.cs`, `ProgramVocabulary.cs`, `ProgramLibrary.cs`, `MissionDraftBridge.cs`
- Test: `tests/Dimenship.ShellModel.Tests/LaunchComposerTests.cs`
- Notes: `dimenship/scripts/ui/focus/programs/CLAUDE.md` (the preview's section goes), `dimenship/scripts/ui/launch/CLAUDE.md`, `src/Dimenship.ShellModel/CLAUDE.md`, root `CLAUDE.md` (the two lines that name the preview)

**Interfaces (produces):**

```csharp
public static class EvidenceMission { public const string Uploaded = "MISSION IS UPLOADED"; }
// LaunchComposer
public string? MissionNote { get; }   // EvidenceMission.Uploaded while the kind is Investigation and Crew > 0, else null
```

- [ ] **Step 1: Write the failing test**

```csharp
public void AnEvidenceLaunch_SaysItsMissionIsUploaded_WhileABotIsAboard()
    // Free play with an evidence bot in the hangar, Investigation chosen: MissionNote == "MISSION IS UPLOADED",
    // and Command is not null. Fill(1, null): MissionNote is null. Fill(1, evidence_bot): it is back.
public void AMiningLaunch_HasNoMissionNote()
```

- [ ] **Step 2: Run it and see it fail**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~LaunchComposerTests"`
Expected: the first fails with `Expected: "MISSION IS UPLOADED" But was: null`.

- [ ] **Step 3: Implement the note**

The holoscreen's note is `_composer.MissionNote ?? Note(_composer.Crew)`. CONFIRM LAUNCH does not read it.

- [ ] **Step 4: Replace the editor**

`UploadedMission` is a panel with the bot's name and the constant, centred where an editor stands, with no button. `TargetList` tags the bot `UPLOADED` and draws nothing under the divider while the bot is picked. `ProgramsFocus` holds a facility editor or an `UploadedMission`; Delete, Ctrl+Z and Ctrl+Y do nothing on the latter. What remains of the drag and slot types loses the members only the preview filled (`Statement`, `Body`, `Condition`, `Action` and their methods; `SlotControl.Build(SlotSpec, …)`).

- [ ] **Step 5: Build and look**

Run: `timeout 90 /c/Tools/Godot/Godot_v4.7.1-stable_mono_win64_console.exe --headless --path dimenship --import`, then `dotnet build dimenship/Dimenship.csproj`
Expected: 0 errors, 0 warnings; only the one new `.uid`.

Photograph in the running game at 1280 × 720 and 1920 × 1080: Programs on the Evidence Bot; back to Factory Alpha, where an edit and an undo still work; the launch screen with an evidence bot aboard and with its bay emptied.

- [ ] **Step 6: Run the suite**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "TestCategory!=Slow"`
Expected: all pass.

- [ ] **Step 7: Commit** `feat: an evidence bot's mission is uploaded, and its preview editor is gone`

---

### Task 3: Mara is met in a chat that plays by itself

**Files:**
- Create: `src/Dimenship.ShellModel/Story/StoryChats.cs`; delete `StoryPlates.cs`
- Modify: `src/Dimenship.Shell/{PlateSequence,GlassPlateMotion}.cs`; `src/Dimenship.ShellModel/Demo/{Beat,PublisherDemo,DemoPlaythrough}.cs`, `Demo/Rehearsal/RehearsalReport.cs`; `dimenship/scripts/ui/demo/{PlateFrame,StoryPlate,DemoOverlay}.cs`; `dimenship/scripts/ui/intro/CampaignIntro.cs`; `dimenship/scripts/ui/ShellRoot.cs`
- Regenerate: `dimenship/demo/checkpoints/`
- Test: `tests/Dimenship.Shell.Tests/{PlateSequence,GlassPlateMotion}Tests.cs`; `tests/Dimenship.ShellModel.Tests/{StoryChats (new),LawyerStory,PublisherDemo,DemoPlaythrough,DemoArt,Rehearsal}Tests.cs`
- Notes: `src/Dimenship.Shell/CLAUDE.md`, `src/Dimenship.ShellModel/CLAUDE.md`, `dimenship/scripts/ui/demo/CLAUDE.md`, `dimenship/scripts/ui/intro/CLAUDE.md`

**Interfaces (produces):**

```csharp
// Dimenship.Shell
public static class ChatPace { public const int PerCharacterMs = 45, LeastMs = 1_200; public static int HoldMs(int characters); }
// PlateSequence.Total / At and GlassPlateMotion.Total / At each take a last optional
// IReadOnlyList<int>? holdsMs = null: the hold after step i, else the pace's own. None after the last step.

// Dimenship.ShellModel.Story
public sealed record ChatLine(string Who, string Words, string HomeTime);
public sealed record StoryChat(string Kicker, string Title, string Art, IReadOnlyList<ChatLine> Lines)
{ public IReadOnlyList<int> HoldsMs { get; } }          // ChatPace over each line's words
public static class StoryChats { Lawyer, Answer, Reply; const string Me = "ME", Mara = "MARA"; }
// Kicker "A MESSAGE FROM HOME", Title "MARA QUELL · HOME", Art "lawyer" for all three

public enum BeatKind { Plate, Directive, Chat }         // Beat gains StoryChat? Chat = null; Body is empty on a chat

// Dimenship.Ui
PlateFrame.BindChat(IReadOnlyList<string> art, IReadOnlyList<ChatLine> lines);
new CampaignIntro(ScenarioIntro intro, …, StoryChat? chat = null);   // the chat in place of the intro's body
```

- [ ] **Step 1: Write the failing timing tests**

```csharp
// PlateSequenceTests
public void AChatsLine_StaysAsLongAsItTakesToRead()
    // HoldMs(1) == 1_200; HoldMs(26) == 1_200; HoldMs(27) == 1_215; HoldMs(80) == 3_600
public void EachLine_HoldsItsOwnTime_AndTheLastHoldsNone()
    // PlatePace.Default, 1 drawing, 3 lines, holds { 1_200, 3_600, 9_999 }:
    // Total == 700 + 3 * 150 + 1_200 + 3_600; at 700 + 150 + 1_199 the step is 0, one ms later it is 1
public void WithNoHoldsGiven_ThePlateIsTimedAsBefore()
// GlassPlateMotionTests
public void AChatOnGlass_PlaysTheSameHolds_AfterTheRise()
```

- [ ] **Step 2: Run, see them fail, implement, see them pass**

Run: `dotnet test tests/Dimenship.Shell.Tests`
Expected: does not compile on `ChatPace`; with a `ChatPace` that answers 0 and ignored holds, the new ones fail; after the implementation all pass.

- [ ] **Step 3: Write the failing story tests**

```csharp
// StoryChatsTests: every line of each chat as (Who, Words, HomeTime), from Decision 2's tables and Decision 4's times:
//   Lawyer  22:10, 22:11, 22:12, 22:13, 22:14, 22:15
//   Answer  22:40, 22:41
//   Reply   23:50, 23:51, 23:52
public void TheLawyer_EndsByAskingWhySheShouldTrustHim()      // last line: MARA, "Why should I trust you?"
// PublisherDemoTests
TheDemo_HasItsElevenBeats_InOrder: "answer" between "lead" and "prepare"; kinds of lawyer, answer, reply are Chat
EveryChatBeat_CarriesItsChat_AndItsDrawing: Chat is StoryChats.X, Art == { "demo/lawyer.svg" }, Body empty
TheLawyersChat_RecordsHerRequest (RecordsFlag as today); only "lead" SubmitsLead
// RehearsalTests: "answer" joins the seventh row; the sum stays 510_000
```

- [ ] **Step 4: Run, see them fail, implement the beats, see them pass**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~StoryChats|FullyQualifiedName~PublisherDemo|FullyQualifiedName~Rehearsal"`
Expected: fail, then pass.

- [ ] **Step 5: Tune the wait**

`PresenterTicks` gains the answer chat: its reveal (its `PlateSequence.Total`) and `PresenterPace.Calm.ReadPlateMs`, in ticks at `MissionPace.DemoSpeed`, rounded up to ten. `ReplyLagTicks` is then the measured gap, plus `PresenterTicks`, plus 30, rounded up to ten. Write both measurements into the comments. Then record the checkpoints (eleven lines, `00-intro` to `10-reply`).

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "TestCategory!=Slow"`
Expected: all pass, `ThePlaythrough_BringsTheCrewTripHome_BeforeMarasReply` and `EveryCheckpoint_Restores_AndPlaysOnToTheSameFinish` among them.

- [ ] **Step 6: Draw it**

`PlateFrame`'s row for a message is the name and, at the right edge, `HOME 22:10` over the wrapped words; `ME` and `MARA` take two different palette colours; a row not yet on is transparent, so nothing moves as one arrives. Its type size and height follow `FontSize` and `TextHeight` as a sentence's do. `StoryPlate` holds a second frame with `beside: true` under the chat's title, and fits it: drawing and messages share the width, and the drawing gives way before a message or CONTINUE leaves the screen. The overlay maps `BeatKind.Chat` to `View.Plate`. `ShellRoot.OpenLawyerPlate` hands `StoryChats.Lawyer` to the glass; its footer note and GO TO LAUNCH PAD stay.

- [ ] **Step 7: Look**

`dotnet build dimenship/Dimenship.csproj`: 0 errors, 0 warnings. Photograph at 1280 × 720 and 1920 × 1080: the lawyer's chat half played and whole, the answer, the reply, and Vessel menu › Lawyer's request. Nothing is cut off. Press a key on the fourth message: the chat completes and CONTINUE has not been pressed.

- [ ] **Step 8: Commit** `feat: mara is met in a chat, and has to be won over`

---

### Task 4: The opening says why, and the documents agree

**Files:**
- Modify: `docs/Story v0.1.md`, `src/Dimenship.ShellModel/Demo/PublisherDemo.cs`, `docs/publisher-demo-rehearsal-sheet.md`, `docs/Dimenship Art Direction Brief.md` (its list of `demo/` drawings), the spec and this plan (Status), root `CLAUDE.md` (the `assets/demo/` line)
- Test: `tests/Dimenship.ShellModel.Tests/PublisherDemoTests.cs`, and its `.csproj` (copies the story document beside the tests, as it does the content tree)

- [ ] **Step 1: Write the failing tests**

```csharp
public void TheOpening_SaysWhyTheShipIsUnfinished_AndWhatComesFirst()
    // build_pad's Body is Decision 2's two paragraphs; evidence_bot's Body is its two
public void EveryStorySentence_IsInTheStoryDocument()
    // each sentence of the intro and the lead, and each chat line's words, is in docs/Story v0.1.md,
    // with the document's whitespace collapsed and its asterisks taken out
```

- [ ] **Step 2: Run and see them fail**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~PublisherDemoTests"`
Expected: the first fails on today's body, the second names the first chat line.

- [ ] **Step 3: Write the story document, then copy the words**

Section 1, section 2 and section 3 as Decision 9 says, with the follow-up (*Later*) as a part of its own, marked not to be built. Section 4 item 5 (the time rate) becomes settled at 1:30, with a difficulty able to change it. A dated revision note. Its sentence about `introduction.json` is out of date and goes. Then the intro's sentences 1 and 3 and the two briefings in `PublisherDemo`.

- [ ] **Step 4: Rewrite the presenter's sheet**

Eleven beats, six directives, the 8:30 targets, three trips, and what to say without a program: the drone passing while the bot hides, the recording as something Mara can check, the witness, the hearing. Mark that the times are estimates until a rehearsal.

- [ ] **Step 5: Run everything quick**

Run together: `dotnet test` with `--filter "TestCategory!=Slow"` for the Shell and ShellModel suites, and `dotnet build dimenship/Dimenship.csproj`.
Expected: all pass, 0 warnings.

- [ ] **Step 6: Play it once**

In the running game, Campaign with `--presenter`: step with F7 through all eleven beats and photograph the intro's end, directives 1 and 4, and the last message.

- [ ] **Step 7: Commit** `docs: the story says what the demo shows`, then, once the owner has seen the result, update #95 and #96 as the spec's *Done when* says.

---

## Left for the owner's word

The Windows export and the rehearsal, whose times replace the 8:30 estimate.
