# Launch holoscreen, step C: the story lock — Implementation Plan

Status: Draft

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** In the Introduction campaign, Investigation stays locked until the lawyer asks for evidence: after the first mining trip lands, the lawyer's plate plays with `GO TO LAUNCH PAD`, and closing it records the story flag that opens the Native Strata Archive.

**Architecture:** Locks are content: a site's optional `unlock` names a story flag, and a scenario's `storyLocks` turns locks on. The kernel copies `storyLocks` into the world, keeps a sorted set of recorded flags, refuses a launch to a closed site and records a flag through a new command, `RecordStoryFlag`. One Core helper says whether a site is closed, and the kernel and the launch composer both call it. ShellModel holds the lawyer's plate (one copy, shared with the demo) and the pure rule for when it is due. The Godot shell plays it on the campaign intro's glass.

**Tech Stack:** C# / .NET 8, Godot 4.7.1 .NET, NUnit 4.5.1.

**Spec:** `docs/superpowers/specs/2026-12-13-launch-holoscreen-design.md`, Decisions 3 ("A briefing points at the pad"), 4, 10, 11 and 14 (step C). Steps A and B are built; read the spec's "Decided in building" sections.

## Why

The owner wants the evidence mission to wait for the story: "The lawyer plate unlocks investigation in campaign too." Steps A and B left Investigation open everywhere. Step C closes it in the Introduction until Mara Quell's message plays, and that plate is also the first briefing to carry `GO TO LAUNCH PAD`. That command is the second half of the owner's complaint, that it isn't obvious where a launch starts.

## Global Constraints

- **Integers only in Core**, with no float or double. Declaration order is kept.
- **Validate before mutate.** `RecordStoryFlag` and the launch's lock check run before anything changes, and an accepted command leaves a fresh snapshot.
- **The save stays version 5.** It gains `storyLocks` (bool) and `storyFlags` (array of strings, sorted, written even when empty). Both are required fields, read through `SaveFields`: a missing one is a reported error, as `EveryFieldTheSaveWrites_IsReportedWhenMissing_UnlessTheStateHoldsItAsOptional` holds. No released build wrote a v5 save, and the checkpoints are re-recorded (spec Decision 11; the owner does not need old saves).
- **Drift.** A save whose `storyLocks` differs from its scenario's is reported as drift, naming the scenario, never absorbed. A recorded flag that no site's `unlock` names is drift too.
- **Free play and the demo are unchanged.** The default vessel has no story locks, so with no locks every site is open, the plate never plays, and the replay reports and the demo's director behaviour are identical. The checkpoint files change only by the two new save fields (`"storyLocks": false`, `"storyFlags": []`).
- **Flag ids** match the catalog id pattern `^[a-z][a-z0-9_]*$`. The shipped flag is `lawyer_request`, authored as the Native Strata Archive's `unlock`.
- **Copy, verbatim:**
  - Holoscreen locked kind: tag `AWAITING A REQUEST`, reason `Opens when the lawyer asks for evidence.`
  - The reason for any other flag: `Opens later in the story.`
  - Kernel launch refusal: `{site label} is closed until the story reaches it.`
  - `RecordStoryFlag` refusals: `No site waits for '{flag}'.` and `'{flag}' is already recorded.`
  - Plate: kicker `A MESSAGE FROM HOME`, title `Mara Quell`, buttons `GO TO LAUNCH PAD` (`Labels.GoToLaunchPad`) and `CONTINUE`.
  - Vessel menu entry: `Lawyer's request`.
- **The lawyer's sentence is the story's**, from `docs/Story v0.1.md`, Beat 4, word for word. Its drawing is `lawyer` (`demo/lawyer.svg`).
- **The kernel never decides when a story beat happens** (Decision 10). It only remembers that one did.

## Review Focus

1. **A save made after the flag is recorded.** It loads with the flag held: the Archive is open, the plate is not due, and *Lawyer's request* is in the Vessel menu. A save made before the flag loads with the plate still due.
2. **The plate falling due while the launch holoscreen, settings or the intro is open.** It waits until no modal holds the keys, then plays once. It never stacks on another overlay, and it never plays twice for one landing.
3. **The Vessel menu's *Lawyer's request*.** A replay records nothing: the kernel is never asked again, so no refusal is logged. Its `GO TO LAUNCH PAD` still works.
4. **Free play and the demo, run the whole way through.** No lock is drawn, no plate plays, and `RecordStoryFlag` is never sent. The demo's lawyer beat shows the same sentence and drawing as the campaign's plate.
5. **A holoscreen opened before the flag, then opened again after it.** The first shows Investigation locked with its reason, and the second shows it open. The composer is built afresh on each opening.

---

### Task 1: Locks are content

**Files:**
- Modify: `src/Dimenship.Core/Content/Archetypes.cs`: `StratumDefinition` gains `string? Unlock`.
- Modify: `src/Dimenship.Core/Content/Scenario.cs`: `Scenario` gains `bool StoryLocks`.
- Modify: `src/Dimenship.Core/Content/Json/ContentFiles.cs` and `JsonContentSource.cs`: parse and link both fields.
- Create: `src/Dimenship.Core/Content/StoryLock.cs`
- Modify: `dimenship/content/catalog/strata.json`: the archive gets `"unlock": "lawyer_request"`, and the file's notes are updated.
- Modify: `dimenship/content/scenarios/introduction.json`: `"storyLocks": true`, and its notes.
- Modify: `tests/Dimenship.Core.Tests/WorldBuilder.cs`: defaults are no unlock and no story locks.
- Test: `tests/Dimenship.Core.Tests/Content/` (loader tests that break one thing each), and `StoryLockTests.cs`.

**Interfaces:**
- Produces:
  - `StratumDefinition.Unlock` (`string?`, a flag id).
  - `Scenario.StoryLocks` (`bool`).
  - `public static class StoryLock`, with:
    - `public static string? ClosedBy(StratumDefinition site, bool storyLocks, IReadOnlyCollection<string> flags)`. It returns the flag a site waits for, or null when the site is open: null when `storyLocks` is false, when `site.Unlock` is null, or when `flags` holds it.
    - `public static bool IsOpen(...)`, the same test as a bool.

Steps:
- [ ] **Loader tests**, written first and failing:
  - `AnUnlock_MustMatchTheIdPattern`: `"unlock": "Lawyer Request"` is refused, naming the field.
  - `AnUnlock_IsOptional`.
  - `StoryLocks_IsAcceptedBesideBasedOn`, which also checks the linked scenario carries `StoryLocks == true` and the base vessel's facilities.
  - `StoryLocks_IsAcceptedOnAScenarioWithItsOwnVessel`.
  - `StoryLocks_DefaultsToFalse`.
  - `StoryLocks_RefusesAFractionalOrNonBoolean`: `"storyLocks": 1` is refused.
- [ ] **Fidelity tests** on shipped content:
  - `TheShippedArchive_WaitsForTheLawyersRequest`: the archive's `Unlock == "lawyer_request"` and the Rift's is null.
  - `OnlyTheIntroduction_HasStoryLocks`.
- [ ] **`StoryLockTests`:**
  - no locks gives null whatever the flags;
  - with locks, a site with no unlock gives null;
  - with locks, a site whose flag is not held gives the flag;
  - with locks, a site whose flag is held gives null.
- [ ] **Implement.** The basedOn linker today returns `vessel with { Id, Label, Intro }`; add `StoryLocks` to it, so `storyLocks` is allowed beside `basedOn`, as `intro` is. CLAUDE.md's list of the fields allowed beside basedOn is updated in Task 5.
- [ ] **Run the four suites.** The replay-diff cannot run against a base without these content fields (Ruling TB1-1 from step B): diff against a temporary copy that uses the base's own content, and expect 48 identical. The checkpoints must be unchanged, because content is not state.
- [ ] **Commit:** `feat: a site may wait for a story flag, and a scenario may turn story locks on`.

### Task 2: The world remembers story flags, and the launch obeys them

**Files:**
- Modify: `src/Dimenship.Core/State/WorldState.cs`: add `bool StoryLocks` and `SortedSet<string> StoryFlags`, both required, with doc comments in the house style.
- Modify: `src/Dimenship.Core/State/ScenarioSeeder.cs`: seed `StoryLocks` from the scenario, with no flags.
- Modify: `src/Dimenship.Core/Simulation/Commands.cs`: add `public sealed record RecordStoryFlag(string Flag) : Command;`.
- Modify: `src/Dimenship.Core/Simulation/SimulationEngine.Expeditions.cs` (`RequireLaunchable`, the lock check after the site check and before the hangar check), plus a new `RecordStoryFlag` method in the file of its concern (`.Commands`) and its dispatch.
- Modify: `src/Dimenship.Core/Simulation/SimEvent.cs`: append an event kind `StoryFlagRecorded`, last.
- Modify: `src/Dimenship.Core/Simulation/WorldSnapshot.cs` and `SnapshotBuilder`: add `bool StoryLocks` and `IReadOnlyList<string> StoryFlags` (sorted).
- Modify: `src/Dimenship.Core/State/Save/SaveFile.cs` and `WorldSave.cs`: add `storyLocks` and `storyFlags` (sorted array), required, plus the drift checks.
- Re-record: `dimenship/demo/checkpoints/`.
- Test: `tests/Dimenship.Core.Tests/Simulation/StoryFlagTests.cs` and `tests/Dimenship.Core.Tests/State/WorldSaveTests.cs`.

**Interfaces:**
- Consumes: `StoryLock.ClosedBy` and `Scenario.StoryLocks` from Task 1.
- Produces:
  - `RecordStoryFlag(string Flag)`.
  - `WorldSnapshot.StoryLocks` and `WorldSnapshot.StoryFlags`.
  - `SimEventKind.StoryFlagRecorded`, carrying the flag.

Steps:
- [ ] **Tests**, written first and failing, on a `WorldBuilder` vessel with locks on and a site with `unlock: "lawyer_request"`:
  - `ALaunchToAClosedSite_IsRefused_AndChangesNothing`. The refusal reads `{label} is closed until the story reaches it.`, and stock, missions and the snapshot reference are unchanged.
  - `RecordingTheFlag_OpensTheSite`: after `RecordStoryFlag("lawyer_request")` the same launch is accepted.
  - `AFlagNoSiteWaitsFor_IsRefused`: `No site waits for 'x'.`
  - `AFlagAlreadyRecorded_IsRefused`: `'lawyer_request' is already recorded.`, and nothing changes.
  - `RecordingAFlag_EmitsStoryFlagRecorded_AndShowsOnTheSnapshot`.
  - `WithoutStoryLocks_EverySiteIsOpen_AndTheFlagIsStillRecorded`. The command validates against the catalog, not the locks, so a scenario without locks may still record a flag; nothing in the shell sends one there.
- [ ] **Save tests:**
  - `StoryFlagsAndLocks_SurviveASave_ByteForByte`: the 500 + 500 versus 1,000 rule holds with a flag recorded at tick 100.
  - `ASaveWhoseStoryLocksDifferFromItsScenario_IsReportedAsDrift`.
  - `ASaveHoldingAFlagNoSiteWaitsFor_IsReportedAsDrift`.
  - The existing missing-field walker must name both new fields.
- [ ] **Implement.** The lock check calls `StoryLock.ClosedBy(site, State.StoryLocks, State.StoryFlags)`. `RecordStoryFlag` validates first (flag matches the pattern, some site's `Unlock` names it, not already held), then adds the flag, emits the event and rebuilds the snapshot.
- [ ] **Run** the four suites and the replay-diff against a base that has Task 1's content. Expect 48 identical: the reports carry no save bytes except the final SHA. If the SHA lines move, the save gained fields, which is expected. Record the before and after SHA difference as explained by the two fields, and check it on one script by hand.
- [ ] **Re-record the checkpoints** (`dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`). The diff must be only the two new fields in each `.world.json`.
- [ ] **Commit:** `feat: the world remembers the story's flags, and a launch waits for the one its site needs`.

### Task 3: The lawyer's plate and the locked screen, in ShellModel

**Files:**
- Create: `src/Dimenship.ShellModel/Story/StoryPlates.cs`, with `public static class StoryPlates { public static ScenarioIntro Lawyer { get; } }`. The value is kicker `A MESSAGE FROM HOME`, title `Mara Quell`, and one paragraph, the lawyer's sentence with art `lawyer`.
- Create: `src/Dimenship.ShellModel/Story/LawyerRequest.cs`, with:
  - `public const string Flag = "lawyer_request";`
  - `public static bool Due(WorldSnapshot snapshot)`: true when `snapshot.StoryLocks`, the flag is not held, and some mission of `MissionKind.Mining` is `Delivered`.
  - `public static string Reason(string flag)`: `Opens when the lawyer asks for evidence.` for `Flag`, otherwise `Opens later in the story.`
  - `public const string Awaiting = "AWAITING A REQUEST";`
- Modify: `src/Dimenship.ShellModel/Demo/PublisherDemo.cs`: the `lawyer` plate's body and art are built from `StoryPlates.Lawyer` (`StoryArt.PathOf`), and the copied sentence is removed.
- Modify: `src/Dimenship.ShellModel/Launch/LaunchComposer.cs`:
  - `public string? KindLock(MissionKind kind)`: null while some site of the kind is open, otherwise `LawyerRequest.Reason` of the flag the kind's first site waits for.
  - `public string? SiteLock(StratumId site)`.
  - `ChooseKind` and `ChooseSite` refuse a locked choice (return false, changing nothing).
  - The opening kind and site are the first open ones in declaration order.
  - All of it reads `StoryLock.ClosedBy` over the latest snapshot's `StoryLocks` and `StoryFlags`. That is the kernel's own test, so the screen and the kernel cannot disagree (CLAUDE.md: the composer adds no launch rule of its own). Before the first refresh nothing is locked, which is the current behaviour.
- Test:
  - `tests/Dimenship.ShellModel.Tests/LawyerStoryTests.cs` (new).
  - `LaunchComposerTests.cs`, with new cases on the Introduction scenario.
  - `PublisherDemoTests.cs`: the plate is unchanged.

**Interfaces:**
- Consumes: `WorldSnapshot.StoryLocks`/`StoryFlags`, `RecordStoryFlag` and `StoryLock`.
- Produces: `StoryPlates.Lawyer`, `LawyerRequest.Flag`/`Due`/`Reason`/`Awaiting`, and `LaunchComposer.KindLock`/`SiteLock`.

Steps:
- [ ] **Tests**, written first and failing:
  - `TheDemosLawyerPlate_IsTheCampaignsPlate`: the beat's body equals `StoryPlates.Lawyer`'s texts, and its art equals the `StoryArt.PathOf` of each.
  - `TheLawyersSentence_IsTheStorys`: the exact string from `docs/Story v0.1.md`, Beat 4, asserted as a literal in the test with a comment naming the source line, as `IntroductionStoryTests` does.
  - `TheFlagTheShellRecords_IsTheOneTheArchiveWaitsFor`: `LawyerRequest.Flag` equals the shipped archive's `Unlock`.
  - `Due_IsFalse_InFreePlay_EvenAfterAMiningTripLands`.
  - `Due_IsTrue_InTheIntroduction_OnceAMiningTripIsDelivered_AndNotBefore`.
  - `Due_IsFalse_OnceTheFlagIsRecorded`.
  - `Due_IgnoresACancelledMiningTrip`.
  - `InTheIntroduction_InvestigationIsLocked_WithTheLawyersReason_AndCannotBeChosen`.
  - `InTheIntroduction_AfterTheFlag_ANewComposerOpensInvestigation`.
  - `InFreePlay_NothingIsLocked`.
  Drive a real engine on the shipped content, as the existing composer tests do.
- [ ] **Implement.**
- [ ] **Run** the four suites. The checkpoints must be unchanged, because the demo's plate text is byte-identical.
- [ ] **Commit:** `feat: the lawyer's plate is one copy, and the launch screen shows what the story still holds back`.

### Task 4: The shell plays the plate, and the screen draws the lock

**Files:**
- Modify: `dimenship/scripts/ui/intro/CampaignIntro.cs`. The constructor gains `string closeText = "BEGIN"` and an optional `string? commandText`. A command button, when given, raises `event Action? Commanded` and then closes as the close button does. Everything else is unchanged: the glass, the pace, reduce motion, skip on press, and Esc when whole.
- Modify: `dimenship/scripts/ui/ShellRoot.cs` (and partials):
  - **The plate.** On each new snapshot, when `LawyerRequest.Due(snapshot)` is true, this is not a demo shell, and nothing holds the keys (`KeysHeld()` false, so no intro, settings, holoscreen or other overlay), open the lawyer's plate. Use `CampaignIntro` over the centre view with `StoryPlates.Lawyer`, `GlassPace.First`, `closeText: "CONTINUE"` and `commandText: Labels.GoToLaunchPad`. Pause the vessel and hold the keys, as `OpenIntro` does.
  - **On either close**, first issue `RecordStoryFlag(LawyerRequest.Flag)` through `ShellActions.Execute`, then release the keys through `KeysHeld()`. On `Commanded`, also call `_actions.GoToLaunchPadRequested()` after the close.
  - **Guard against reopening** while the plate is up (`_intro` non-null already blocks it).
  - **The Vessel menu** gains `Lawyer's request` while the latest snapshot holds the flag. Rebuild the popup's items in `AboutToPopup`, so an item that appears mid-campaign shows. It replays the plate at `GlassPace.Later`, records nothing, and keeps `GO TO LAUNCH PAD`.
- Modify: `dimenship/scripts/ui/launch/LaunchHoloscreen.cs`. A locked kind or site is drawn dashed and disabled, with `LawyerRequest.Awaiting` as its tag and the composer's reason beneath it, as mockup `docs/mockups/launch-holoscreen/C-flight-plan.png` draws Investigation. Pressing it does nothing.
- Modify: `dimenship/scripts/ui/Labels.cs`, only if a new label belongs there.

**Interfaces:**
- Consumes: everything from Task 3, `ShellActions.Execute`, `GoToLaunchPadRequested` and `KeysHeld()`.

Steps:
- [ ] **Implement.** The Godot assembly has no test project; the pure rules were tested in Task 3.
- [ ] **Godot build**: 0 warnings.
- [ ] **Play the Introduction** with the play harness (`godot-runs.md`), backing up and restoring `layout.json`:
  1. New game, Introduction. Close the intro. Build what is needed, or use the Debug menu's *Advance 1 hour*. ASSEMBLE an extraction bot.
  2. LAUNCH. Screenshot the holoscreen with Investigation locked.
  3. Launch to the Rift and let it land. Screenshot the lawyer's plate over the vessel.
  4. Press `GO TO LAUNCH PAD`. Screenshot the pad selected with its halo and the inspector open.
  5. LAUNCH. Screenshot Investigation open.
  6. Open the Vessel menu. Screenshot *Lawyer's request*, open it, and close it. Check the log holds no refusal.
- [ ] **Free play**, briefly: LAUNCH shows Investigation open, and no plate plays after a Rift landing.
- [ ] **Run the 1920x1080 rehearsal** (`tools/rehearse.sh`, exported build): it must be CLEAN. The demo's lawyer beat must still show its sentence.
- [ ] **Commit:** `feat: the lawyer asks for evidence after the first trip home, and the archive opens`.

### Task 5: Docs

**Files:**
- Modify: `CLAUDE.md` (LF). Cover:
  - the story lock in the content pipeline (`unlock`, `storyLocks` beside `basedOn`);
  - `StoryLock` (one test, kernel and composer);
  - `WorldState.StoryLocks`/`StoryFlags` and the save's two fields and drift;
  - `RecordStoryFlag` in the command list;
  - `StoryPlates` and `LawyerRequest` in the ShellModel section;
  - the lawyer's plate in the Godot section, beside the campaign intro;
  - the Vessel menu entry;
  - `GO TO LAUNCH PAD` now on a plate as well as in the Debug menu.

  Correct anything step A or B wrote that step C makes false. One known case: "Investigation opens everywhere", and every "step C is not built".
- Modify: the spec (CRLF). Set the status to `Steps A, B and C built`, add a "Decided in building (Step C)" section from the ledger's rulings, and amend "Step C is not built".
- Modify: this plan, `Status: Built`.

Steps:
- [ ] **Write**, checking every claim against the code at HEAD.
- [ ] **Run** the four suites. `git status` must show no checkpoint change, and the line endings must be preserved.
- [ ] **Commit:** `docs: the story lock is recorded as built for step C`.
