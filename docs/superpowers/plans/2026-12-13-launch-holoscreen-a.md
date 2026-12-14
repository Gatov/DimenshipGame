# Launch Holoscreen, Step A Implementation Plan

Status: Built

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build Step A of the launch holoscreen design: a hangar under the Launch Pads where every bot lives, an instant launch from it, and a holoscreen that launches one bot per trip, opened from the pad, with the selection halo and the `GO TO LAUNCH PAD` command beside it.

**Architecture:**
- The kernel gains the hangar as an ordinary placed storage that each mission dock names, and a third item tier, the bot, whose acceptance is derived beside `WorkpieceAcceptance`. A launch withdraws the bot from the dock's hangar, and a return splits: the bot to the hangar, the yield to the pad's hold, each with its own room held back.
- `Dimenship.ShellModel` gains `LaunchComposer`, the screen's state and rules, tested on the shipped vessel as `ComposerModel` is, and `LaunchPadChoice`, the pad `GO TO LAUNCH PAD` lands on. `Dimenship.Shell` gains `SelectionHalo` and `GraphCamera.Centre`.
- The Godot side renders the composer as `LaunchHoloscreen` on the projector glass, draws the hangar's card with its docking clamps, and gives the selected card a halo. The demo and the rehearsal move onto the screen last.

**Tech Stack:** Godot 4.7.1 .NET, C#, .NET 8, NUnit 4.5.1.

**Spec:** `docs/superpowers/specs/2026-12-13-launch-holoscreen-design.md` (read all of it: its decisions bind Step A even where they describe B or C).

## Why

The owner could not tell how to get an assembled bot onto a pad and away: the path was select the pad, pick a site, LOAD, wait, LAUNCH. Step A fixes that complaint on its own (spec Decision 14). Bots go straight to a hangar both pads reach instantly, and LAUNCH opens a screen that says what will fly and how long it takes. The order below keeps the game, the demo and all four suites working after every task. The tier is built and tested on test vessels first (Tasks 1–3), and the shipped bots move into the hangar in one task with the demo that depends on them (Task 4). Then come the graph, the command, the composer and the screen. The demo moves onto the screen last (Task 9).

## Global Constraints

- **Out of scope (Steps B and C):** `craftBays`, `botLimit`, a bot count on `LaunchExpedition`, rounds of sorties, a miner drawn per bot, the bay placement rule for more than two bays, `unlock`, `storyLocks`, `RecordStoryFlag`, story flags in the save, and the lawyer plate in the campaign. Add none of them.
- **The hangar:** storage archetype `hangar`, `capacityPermille` **30**. A bot's `holdCapacity` of 200000 gives **6 bots** of room. There is one node, `hangar`, placed under the two Launch Pads and between them, and it exists from the start (storages have no build state).
- **The dock's link:** each mission dock in a scenario authors `"hangar": "hangar"`. It is required on a mission dock and refused on any other facility (Question 1).
- **Lines from the factories:** there is one authored line to the hangar from each factory buffer that can run a bot schematic. Factory Alpha's is built at the start, and Factory Beta's and Factory Gamma's are unbuilt, as their links are. A line's `lengthTicks` is the Manhattan distance between the two cards. There is **no line between the hangar and a pad**.
- **The bot tier:** `bot` is required on every item in `items.json`, beside `workpiece`, and the two are exclusive. `extraction_bot` and `evidence_bot` are bots. A bot is accepted by a hangar and by the buffer of a facility whose type has a schematic producing or consuming it, **never by the main hold or a pad's hold**. The rule is derived, never authored per storage.
- **The launch command:** `LaunchExpedition(ExecutorId Dock, StratumId Site)` keeps its signature in A. It withdraws the site's bot from the dock's hangar's **free** stock and records the mission in `Preparing`.
- **The return** lands the bot in the hangar and the yield in the pad's hold, **whole or not at all**. Each part's room is held back at its own destination from the launch on.
- **The save:** `WorldSave.CurrentVersion` = **5**. Any older save is **refused**, with a message saying it predates the hangar, and `WorldSave.Upgraders` gains no step (Question 2).
- **Fixed copy:**
  - `LAUNCH · PAD 1` (and `PAD 2`, numbered by the pads' declaration order);
  - `ASSEMBLE ONE IN ROBOTICS`;
  - `CLOSED · ONE BOT PER TRIP` (bay 2 in A, at every site; see Task 7);
  - `NOT FOR MINING` / `NOT FOR INVESTIGATION`;
  - `LEAVE EMPTY`, `CANCEL`, `CONFIRM LAUNCH` and `GO TO LAUNCH PAD`.
- **The holoscreen:** a `Control` over the shell, never a `Window`. It holds `ShellActions.Suspended` while up. It rises on a `GlassSlab` at `GlassPace.Later` and a press during the rise finishes it. Esc and CANCEL close it. It draws `ProjectorGlass`. Under `GraphicsSettings.ReduceMotion` it opens whole, as the campaign intro does.
- **The docking clamp** is a short solid line drawn in its own style and **never as a belt**: no band colour, no pips, no fill reading, no arrowheads.
- **The selection halo** is in `ShellPalette.Projection`, around the selected card's frame. It **pulses once on selection, then stays steady**, and an unbuilt card keeps its dashed outline inside it.
- **Rules from CLAUDE.md that bind every task:**
  - No colour literal anywhere: colours, spacing and type sizes come from `ShellPalette`, and type roles from `ShellTheme`.
  - No `float` or `double` in `Dimenship.Core` or `Dimenship.ShellModel`.
  - Content order is the determinism contract.
  - Enums are appended, never inserted.
- The demo's checkpoints are **re-recorded, never hand-edited**, in every task that changes the world: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`.
- **Godot runs:** before the first Godot task, copy `.superpowers/sdd/2026-12-13-mission-monitor-dock/godot-runs.md` to `.superpowers/sdd/2026-12-13-launch-holoscreen-a/godot-runs.md` and set its `WS` to the new folder. Then follow it:
  - one Godot process at a time;
  - back up and restore `layout.json` around every non-demo run;
  - use the play harness for screenshots;
  - the rehearsal command is in the copied file.
- **Commits:** subjects are `feat:` / `refactor:` / `docs:` / `test:` plus a lowercase sentence about behaviour, with prose bodies and the session's attribution lines.

## Review Focus

1. **A save made while a craft is away.** After loading it, the bot lands in the hangar and the yield in the pad's hold, on the same tick and byte for byte as a run that never saved. The test is in Task 4.
2. **A bot assembled while another is away takes the hangar's last room.** The factory's line freezes at its head as `DestinationFull`, and the return still lands on its tick. The test is in Task 4.
3. **A bot ordered from Operations' Produce mode, whose destination is the main hold.** The draft carries a structural `BotNotAccepted` issue and approval refuses, so no belt ever carries a bot toward the hold. The test is in Task 3.
4. **A bot leaves the hangar while the holoscreen is open,** because the other pad launched it. The bay empties and there is no command, so CONFIRM cannot launch a stale crew. The test is in Task 7.
5. **`GO TO LAUNCH PAD` when no pad is both idle and built** (a new campaign, or both craft away). It lands on the first built pad, else on the first pad's slot, and lands nowhere only when the vessel has no pad at all. The test is in Task 6.

## Decided while planning

The planner raised four points the spec leaves open or gets wrong about today's code. The controller accepted each recommendation as written below; they are rulings, built by this plan, and the owner can reverse any of them.

1. **Where a pad's hangar is recorded.**
   - *The problem:* Decision 1 says the dock's "scenario placement names its hangar". But a scenario's `placement` is the card's cell, and CLAUDE.md says placement never reaches a save. The engine is built from `(catalog, state)` alone, so it cannot read the scenario at launch time.
   - *Why it matters:* the launch and the return need the link on every tick, and after a load.
   - *Recommended, and what this plan builds:* author `"hangar"` on the scenario facility beside `localStorage`, not inside `placement`. The seeder copies it onto `FacilityInstance.Hangar`, and the save writes it as it writes `localStorage`. That is also what makes Decision 11's version 5 necessary.
2. **The save's upgrader.**
   - *The problem:* Decision 15 lists "save version 5 and its upgrader", but Decision 11 says version 4 is refused and `Upgraders` gains no step. Separately, versions 1–3 can only upgrade as far as 4, which is now refused. So the three existing steps can no longer run, and four tests that load a version 1 or version 3 save through `WorldSave.Read` will fail.
   - *Why it matters:* a reviewer will otherwise read either the dead steps or a missing step as an oversight.
   - *Recommended, and what this plan builds:* follow Decision 11. Refuse every version below 5 before the chain runs. Keep the three steps, unreachable and documented as such, so the seam stays. Turn the four load tests into refusal tests. The alternative is to delete the three steps and their tests.
3. **The demo's copy.**
   - *The problem:* Decision 13 says the directives "keep their copy". But the rift and archive hints tell the presenter to press LOAD and to set SITE, and A removes both. The rift body also says "Put the bot on the pad".
   - *Why it matters:* a hint naming a button that is not there is a stall on stage.
   - *Recommended, and what this plan builds:* change only the sentences that name a removed control. Task 4 gives the new copy while SITE still exists, and Task 9 gives it once the holoscreen is the way to launch.
4. **Whether the hangar takes anything but bots.**
   - *The problem:* the spec says where a bot may be, but not what a hangar may hold.
   - *Why it matters:* a transfer queued by hand down Factory Alpha's hangar line could fill the hangar with Matter Mix and leave a returning bot no room.
   - *Recommended, and what this plan builds:* a hangar accepts bots and nothing else. It is one rule and one test in Task 3, and both come out cleanly if the owner says no.

---

### Task 1: The hangar in content, and the loader's new fields

**Files:**
- Modify:
  - `dimenship/content/catalog/storages.json`: add `{ "id": "hangar", "label": "Hangar", "capacityPermille": 30 }` with notes giving the 6-bot arithmetic.
  - `dimenship/content/catalog/transports.json`: add `hangar_link`, labelled "Hangar Line", with `throughputPerTick` 500 (a bot in two ticks) and `standingPowerDraw` 200.
  - `dimenship/content/catalog/items.json`: add `"bot": false` to every item, and update `notes`. **The two bots stay `false` until Task 4,** which moves them into the hangar together with the demo that depends on them.
  - `dimenship/content/scenarios/default_vessel.json`:
    - the storage `hangar`, with archetype `hangar`, `nameOverride` "Hangar", empty `initial`, and placement under the pads and between them (start from column 2, row 5);
    - `"hangar": "hangar"` on `dock_a` and `dock_b`;
    - the routes `factory_a_hangar` (built), `factory_b_hangar` and `factory_c_hangar` (unbuilt), each from that factory's buffer to `hangar` on `hangar_link`, with `lengthTicks` the Manhattan distance between the cards.

    The introduction takes the vessel whole by `basedOn` and needs no edit.
  - `src/Dimenship.Core/Content/Archetypes.cs`: `ItemDefinition` gains `bool Bot = false` after `Workpiece`. Its doc comment names the tier and why the flag is required, not defaulted.
  - `src/Dimenship.Core/Content/Scenario.cs`: `ScenarioFacility` gains `public StorageId? Hangar { get; init; }`, as `Scenario.Intro` is an init property.
  - `src/Dimenship.Core/Content/Json/ContentFiles.cs`: `ItemDto.Bot` and `ScenarioFacilityDto.Hangar`.
  - `src/Dimenship.Core/Content/JsonContentSource.cs`: read and link the new fields, and add `CheckBots` beside `CheckWorkpieces`.
  - `tests/Dimenship.Core.Tests/Content/ContentTree.cs`: give its items `"bot": false`.
  - `tests/Dimenship.Core.Tests/WorldBuilder.cs`: `Item(..., bool bot = false)` and `Producer(..., StorageId? hangar = null)`.
  - `tests/Dimenship.Core.Tests/Content/DefaultVessel.cs`: the constants `Hangar`, `FactoryAHangar`, `FactoryBHangar` and `FactoryCHangar`.
- Create:
  - `tests/Dimenship.Core.Tests/Content/BotLoaderTests.cs`
  - `tests/Dimenship.Core.Tests/Content/HangarLoaderTests.cs`

**Interfaces:**
- Produces:
  - `ItemDefinition.Bot`;
  - `ScenarioFacility.Hangar`;
  - the shipped ids `hangar` (storage and storage archetype), `hangar_link`, and `factory_a_hangar`, `factory_b_hangar` and `factory_c_hangar`.

Loader rules. Each is a collected `ContentError` naming the field, never a throw.
- **Items:**
  - `bot` is required (`items[i].bot`, "is required").
  - A bot that is also a workpiece is refused.
  - A bot no schematic produces is refused, because it could never exist.
  - A bot named as a construction unit is refused.
  - A bot named as a site's yield is refused, because a mission lands its yield in a pad's hold, which takes none.
- **Scenario facilities:**
  - `hangar` is required on a facility whose archetype is a `mission_dock`, and refused on any other.
  - It must name a storage in the same scenario.
  - That storage must be neither the scenario's `hold` nor any facility's `localStorage`.

- [ ] **Step 1: Write the failing tests.** Each loader test copies `ContentTree` and breaks exactly one thing (CLAUDE.md). Where a dock is needed, build the smallest tree that has one.
  - `BotLoaderTests`:
    - `AnItemWithoutABotFlag_IsRejected` (path `items[0].bot`)
    - `AnItemThatIsBothABotAndAWorkpiece_IsRejected`
    - `ABotNoSchematicMakes_IsRejected`
    - `ABotAsAConstructionUnit_IsRejected`
    - `ABotAsASiteYield_IsRejected`
  - `HangarLoaderTests`:
    - `AMissionDockWithoutAHangar_IsRejected` (path `facilities[i].hangar`)
    - `AHangarOnAFacilityThatIsNotAMissionDock_IsRejected`
    - `AHangarNamingNoStorageInTheScenario_IsRejected`
    - `AHangarThatIsTheHold_OrAFacilitysLocalStorage_IsRejected` (two cases)
    - `TheShippedVessel_HasOneHangar_ThatBothPadsName_WithRoomForSixBots`. On `Shipped`, both docks' `Hangar` is `hangar`, and `200000 * Catalog.Storage(hangar).CapacityPermille / 1000 == 6000`.
    - `TheShippedHangarLines_RunFromEachFactoryToTheHangar_AndOnlyAlphasIsBuilt`. The three routes have `From` `factory_a_buffer`, `factory_b_buffer` and `factory_c_buffer`, and `To == hangar`; `BuiltAtStart` is `[true, false, false]`.

- [ ] **Step 2: Run them and confirm they fail**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "BotLoaderTests|HangarLoaderTests"`
  Expected: a compile failure (`ItemDefinition.Bot`, `ScenarioFacility.Hangar`).

- [ ] **Step 3: Implement the fields, the rules and the content.** `CheckBots` carries a doc comment that names each rule's failure, in the register of `CheckWorkpieces`.

- [ ] **Step 4: Run all four suites, and fix the base graph test's copy of the vessel**
  Run: `dotnet test DimenshipGame.sln`
  Expected: all pass except `TheShippedCheckpoints_AreWhatRecordingGivesToday`, because the world has a new storage, a new line and its standing draw.
  - The hand-copied vessel in `GraphRoutingTests` is untouched until Task 5.
  - If a replay or experiment expectation moves, it can only be the new line's 200 standing draw. **Stop and report it rather than retune anything.**

- [ ] **Step 5: Re-record the checkpoints, then run the ShellModel suite**
  Run: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints` then `dotnet test tests/Dimenship.ShellModel.Tests`
  Expected: all pass.

- [ ] **Step 6: Commit** with the subject `feat: the vessel has a hangar under its launch pads, and content can say which items are bots`.

---

### Task 2: Save version 5 carries each pad's hangar

**Files:**
- Modify:
  - `src/Dimenship.Core/State/VesselState.cs`: `FacilityInstance` gains `public StorageId? Hangar { get; init; }`. Its doc comment says it is the dock's, structural like `LocalStorage`, and null for every other facility.
  - `src/Dimenship.Core/State/ScenarioSeeder.cs`: copy `Hangar` from the scenario facility.
  - `src/Dimenship.Core/State/Save/SaveFile.cs`: add `FacilityDto.Hangar`.
  - `src/Dimenship.Core/State/Save/WorldSave.cs`:
    - set `CurrentVersion = 5`;
    - write and read `hangar`;
    - add a drift check: a facility whose `hangar` names no storage the vessel has is reported at `vessel.facilities[i].hangar`;
    - make `Read` refuse every version below 5 **before** the upgrader chain runs.
  - `src/Dimenship.Core/Simulation/WorldSnapshot.cs` and `SnapshotBuilder.cs`: `ExecutorState` gains `public StorageId? Hangar { get; init; }`.
  - `tests/Dimenship.Core.Tests/State/WorldSaveTests.cs` and `tests/Dimenship.Core.Tests/Production/PlanCommandTests.cs`:
    - add `"state.vessel.facilities[].hangar"` to `OptionalFields`;
    - make the version-upgrade tests refusal tests (Question 2).
  - `dimenship/demo/checkpoints/*`: re-recorded.

**Interfaces:**
- Consumes: Task 1's `ScenarioFacility.Hangar`.
- Produces:
  - `FacilityInstance.Hangar` and `ExecutorState.Hangar`, both `StorageId?`;
  - `WorldSave.CurrentVersion == 5`;
  - the refusal sentence: `this save is version {v}, from before the hangar, and this build reads version 5 only. Start a new game.`, at path `saveVersion`.

- [ ] **Step 1: Write the failing tests**
  - `ADock_KeepsItsHangar_AcrossASave`: on `Shipped.State()`, write and read; `dock_a`'s `Hangar` is `hangar`, and the second write equals the first.
  - `[TestCase(1)] [TestCase(3)] [TestCase(4)] AnOlderSave_IsRefused_SayingItPredatesTheHangar(int version)`: the result has `Succeeded` false and a single error whose message contains `"from before the hangar"`.
  - `ADockWhoseHangarNamesNoStorage_IsReportedAsDrift`: an error at `vessel.facilities[i].hangar`.
  - `TheUpgraderChain_StopsAtFour_BecauseFourIsRefused`: `Upgraders.Select(u => u.From)` is `[1, 2, 3]`. This replaces `TheUpgraderChain_CoversEveryOlderVersion`.
  - In `SnapshotBuilderTests`, `TheSnapshot_NamesEachPadsHangar_AndNoOtherFacilitysOne`.
  - `AVersionOneSave_MovesItsTasksPriorityOntoThePlan`, `ASaveFromBeforeK8_...` (the version 1 half) and the version 3 half of the `PlanCommandTests` held-flag test now assert the refusal, and are renamed to say so.

- [ ] **Step 2: Run them and confirm they fail**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "WorldSaveTests|SnapshotBuilderTests|PlanCommandTests"`
  Expected: a compile failure, then failures on the version tests.

- [ ] **Step 3: Implement the field, the version and the refusal.**
  - The doc comment on `CurrentVersion` records the exception to "an older save is upgraded": no released build wrote a player save, and the checkpoints are re-recorded.
  - The three upgrader steps keep their doc comments and gain one line each saying they are unreachable since version 5.
  - `DeterminismSurvivesASave_WhichIsWhatCatchesAFieldLivingOnlyInTheEngine` and `EveryFieldTheSaveWrites_IsReportedWhenMissing_UnlessTheStateHoldsItAsOptional` cover the new field without edits.

- [ ] **Step 4: Re-record the checkpoints** (they were version 4 and are now refused), then run all four suites.
  Run: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints` and `dotnet test DimenshipGame.sln`
  Expected: all pass.

- [ ] **Step 5: Commit** with the subject `feat: a save is version 5 and carries each pad's hangar, and an older save is refused`.

---

### Task 3: Bots are accepted only by a hangar or a factory that works them, and the planner routes them there

**Files:**
- Create:
  - `src/Dimenship.Core/Content/BotAcceptance.cs`
  - `src/Dimenship.Core/Content/ItemAcceptance.cs`
  - `tests/Dimenship.Core.Tests/Simulation/BotAcceptanceTests.cs`
  - `tests/Dimenship.Core.Tests/Planning/BotPlanningTests.cs`
- Modify:
  - `SimulationEngine.cs`: `Acceptance` becomes an `ItemAcceptance`.
  - `StorageMath.cs`, `EngineWorldView.cs` (and `AmendView`), `SimulationEngine.Validation.cs`, `WorldSave.cs` (`CheckWorkpieces` becomes `CheckAcceptance`) and `JsonContentSource.cs` (the scenario check): take `ItemAcceptance` wherever they took `WorkpieceAcceptance`. Each refusal sentence comes from `ItemAcceptance.Refusal`.
  - `src/Dimenship.Core/Planning/IWorldView.cs`: add `bool IsBot(ItemId item)`. Implement it in `EngineWorldView`, `AmendView` and the engine's forwarding.
  - `src/Dimenship.Core/Planning/Draft/PlanDraft.cs`: append `BotNotAccepted` **last** in `DraftIssueKind`, and make it structural in `IsStructural`.
  - `src/Dimenship.Core/Planning/Draft/PlanDraftEditor.cs`:
    - `Create` and `Adjust`: when a destination is given and the hold refuses the goal's item, pass the destination as the goal's `deliverTo`. `Finish` then emits no hold-to-destination `MoveFinal`.
    - `MarkUnacceptedWorkpieces` becomes `MarkUnaccepted` and marks `BotNotAccepted` for a bot and `WorkpieceNotAccepted` otherwise.
  - `dimenship/scripts/ui/Labels.cs`: `DraftIssueKind.BotNotAccepted => "BOTS GO TO THE HANGAR"`.
  - `tests/Dimenship.Core.Tests/Simulation/Collaborators.cs`: build an `ItemAcceptance`.

**Interfaces:**
- Consumes: Task 2's `FacilityInstance.Hangar`, and Task 1's `ItemDefinition.Bot` and `ScenarioFacility.Hangar`.
- Produces:
  - `public sealed class BotAcceptance`:
    - `BotAcceptance(ContentCatalog catalog, IEnumerable<(StorageId Buffer, FacilityType Type)> buffers, IEnumerable<StorageId> hangars)`;
    - `bool IsBot(ItemId item)`, `bool IsHangar(StorageId storage)` and `bool Accepts(StorageId storage, ItemId item)`;
    - `static string Refusal(ItemId item, StorageId storage)`.
  - `public sealed class ItemAcceptance`:
    - `ItemAcceptance(WorkpieceAcceptance workpieces, BotAcceptance bots)`;
    - `static ItemAcceptance For(ContentCatalog catalog, IEnumerable<(StorageId Buffer, FacilityType Type, StorageId? Hangar)> facilities)`;
    - `bool Accepts(StorageId, ItemId)`, `bool IsWorkpiece(ItemId)`, `bool IsBot(ItemId)` and `bool IsHangar(StorageId)`;
    - `string Refusal(ItemId item, StorageId storage)`, which gives the bot sentence for a bot or at a hangar, and `WorkpieceAcceptance.Refusal` otherwise.
  - `IWorldView.IsBot`.
  - `DraftIssueKind.BotNotAccepted`.

Rules (spec Decision 2):
- A bot is accepted by a hangar (a storage some facility names as its `Hangar`), and by the buffer of a facility whose type has a schematic in the catalog producing or consuming that bot. It is accepted nowhere else.
- A hangar accepts bots only (Question 4).
- Every other item is accepted where it was. A catalog with no bot and a vessel with no hangar are byte-identical to before.
- The planner's supply stays the hold's free stock. Bots are never in the hold, so a bot goal always plans its production. No netting is added.
- A bot leg runs from the factory buffer straight to the hangar, as K5b-w routes a workpiece leg. `ReachesWorkpieces`' existing check (a line from the facility's buffer to `deliverTo`) skips a factory with no built line to the hangar.

- [ ] **Step 1: Write the failing tests.** All use `WorldBuilder` vessels with a factory, a hangar named by a dock, a main hold, a pad hold, and a bot made from ore.
  - `BotAcceptanceTests`:
    - `ABot_IsAcceptedByAHangar_AndByTheBufferOfAFacilityTypeThatWorksIt_AndNowhereElse`: true for the hangar and the factory buffer; false for the main hold, the pad's hold and a reactor buffer.
    - `AHangar_TakesBotsOnly`: `Accepts(hangar, ore)` is false.
    - `WithNoBotInTheCatalog_EveryOrdinaryItemIsAcceptedWhereItWas`: everywhere except a hangar.
    - `ATransferOfABotIntoTheMainHold_IsRefusedAtEnqueue_NamingTheHangar`: the refusal's text contains `"hangar"`.
    - `ATransferOfABotIntoAPadsHold_IsRefusedAtEnqueue`.
  - `BotPlanningTests`:
    - `ABotGoalToTheHangar_IsMadeInTheFactory_AndCarriedStraightThere`. Create the draft with `destination: hangar`. It is committable; its one move of the bot runs factory buffer → hangar on the hangar line; no step moves the bot to or from the hold.
    - `ABotGoalToTheHold_IsAStructuralIssue_AndApprovalRefuses` (Review Focus 3). The issues hold one `BotNotAccepted` for the bot, and `Approve` returns `PlanApprovalRefused`.
    - `AFactoryWithNoLineToTheHangar_IsSkipped_NotRankedLast`. With two factories and only the second linked to the hangar, the produce step is on the second even while it is busier.
    - `AnOrdinaryGoalWithADestination_StillGoesByTheHold`. A non-bot goal to a pad hold flattens to the same plan as before (hold → pad leg present).

- [ ] **Step 2: Run them and confirm they fail**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "BotAcceptanceTests|BotPlanningTests"`
  Expected: a compile failure.

- [ ] **Step 3: Implement the acceptance, the issue and the goal's direct delivery.** Doc comments:
  - `BotAcceptance` is derived and never authored, as `WorkpieceAcceptance` is.
  - `ItemAcceptance` exists so the engine, the save and the loader ask one question and cannot forget a tier.
  - The goal's direct delivery is K5b-w's rule applied to the goal itself, and an ordinary draft is untouched.

- [ ] **Step 4: Run all four suites, and the checkpoint test in particular**
  Run: `dotnet test DimenshipGame.sln`
  Expected: all pass with **no re-recording**: no shipped item is a bot yet. A checkpoint that moves means this task changed shipped behaviour, so find out why.

- [ ] **Step 5: Commit** with the subject `feat: a bot is accepted only by a hangar or a factory that works it, and is planned straight to the hangar`.

---

### Task 4: Bots live in the hangar: a launch takes its bot from there, and the return splits

**Files:**
- Modify:
  - **The kernel:**
    - `src/Dimenship.Core/Simulation/SimulationEngine.Expeditions.cs` (`Launch`, `RequireLaunchable`, `CancelExpedition`, `RequireCancellable`, `Unload`, and the file's doc comment);
    - `src/Dimenship.Core/Simulation/StorageMath.cs` (the split reservation and cargo);
    - `src/Dimenship.Core/Simulation/Commands.cs` (the doc comments of `LaunchExpedition` and `CancelExpedition`).
  - **Content:**
    - `dimenship/content/catalog/items.json`: `extraction_bot` and `evidence_bot` become `"bot": true`.
    - `dimenship/content/catalog/strata.json`: update `notes`, because the bot comes from the hangar and the return splits.
    - `JsonContentSource.LinkStrata`: a site's `requires` holds at most one entry, and that entry is a bot at 1000 milli-units. An empty `requires` still loads.
  - **Presentation:**
    - `src/Dimenship.Core/Presentation/RecipeOrder.cs`: `For` takes the scenario, and `UnderWay` and `Progress` count a plan delivering to a hangar.
    - `src/Dimenship.Core/Presentation/PadCargo.cs`: `Shortfall`, `Load` and the keep rule are removed. `Unload(WorldSnapshot snapshot, Scenario scenario, StorageId padHold)` sends all the pad's free stock to the main hold.
  - **ShellModel:**
    - `src/Dimenship.ShellModel/Demo/PublisherDemo.cs` (the objectives and copy below);
    - `src/Dimenship.ShellModel/Demo/DemoPlaythrough.cs`: launch directly once the site's bot is free in the hangar, and remove `Ready` and `LoadOrLaunch`.
  - **Godot:**
    - `dimenship/scripts/ui/panels/PadControls.cs`: remove LOAD and its orders; the call to `PadCargo.Unload` drops the site.
    - `dimenship/scripts/ui/focus/loadouts/LoadoutsFocus.cs` and `LoadoutRollup.cs`: update the `RecipeOrder.For` calls, passing `ShellLaunch.Scenario ?? ShellContent.DefaultVessel`.
  - **Tests:**
    - `ExpeditionTests.cs`: its `WorldBuilder` vessels gain a hangar named by the pad, and the bots start there.
    - `ShippedExpeditionTests.cs`, `PadCargoTests.cs`, `RecipeOrderTests.cs`, `ClaimTests.cs`, `LaunchPadTests.cs`, `PadMissionsTests.cs` and `WorldSaveTests.cs`, wherever they read a bot in a pad's hold.
    - The ShellModel helpers `Missions.LaunchFromDockA`, `Missions.LaunchFromDockB` and `Vessel.LaunchToTheArchive` put their bot in the hangar.
    - `PublisherDemoTests.cs`.
  - `dimenship/demo/checkpoints/*`: re-recorded.

**Interfaces:**
- Consumes: Task 2's `FacilityInstance.Hangar` and `ExecutorState.Hangar`, and Task 3's `ItemAcceptance`.
- Produces:
  - `public static RecipeOrder? RecipeOrder.For(ContentCatalog catalog, Scenario scenario, ItemId item)`. For a bot, `Order.Destination` is the hangar of the scenario's first mission dock in declaration order; for anything else it is null (the main hold).
  - `RecipeOrder.UnderWay(WorldSnapshot, ItemId)` and `RecipeOrder.Progress(WorldSnapshot, ItemId)` keep their signatures. They count an active plan whose goal is the item and whose destination is null or a storage some executor's `Hangar` names.
  - `PadCargo.Unload(WorldSnapshot snapshot, Scenario scenario, StorageId padHold)`.
  - The `StorageMath` methods:
    - `IReadOnlyList<ItemAmount> ReturnedBots(Mission mission)`, the manifest;
    - `IReadOnlyList<ItemAmount> ReturnedYield(Mission mission)`, which replaces `ReturnCargo`;
    - `StorageId? HangarOf(Mission mission)`, the dock's hangar.

Rules (spec Decisions 2, 7 and 12):
- **`RequireLaunchable` keeps its order, and makes these changes:**
  - A pad with no `Hangar` is refused (`'{pad}' has no hangar to launch from.`), which is reachable only from test content.
  - Too few free bots are refused naming the hangar: `'{hangar}' has {free} {item} free to send; the site needs {need}.`
  - The room check asks only whether the site's yields fit the pad's hold beside its reservations.
- **`Launch`** withdraws the bot from the hangar. `Mission.Destination` stays the pad's hold, where the yield lands.
- **`Unload`** lands both parts or neither. The bots must fit the hangar and the yield must fit the pad's hold, each checked without its own reservation. Then both are deposited and `AllocateFree` is called per item at its own storage.
- **`CancelExpedition`** puts the bots back in the hangar.
- **`ReturningVolume(storage)`:**
  - for a pad's hold, it is the yield of every under-way mission whose `Destination` is that hold;
  - for a hangar, it is the manifest of every under-way mission whose dock's `Hangar` is that hangar;
  - for anything else, it is 0.

  The hangar set is an index rebuilt from state, like `_padHolds`.
- **Demo copy** (Question 3; SITE still exists in this task):
  - rift objective 1: `"The bot is in the hangar"`, read as `Stock(snapshot, "hangar", ExtractionBot) >= 1_000`;
  - archive objective 1: `"The evidence bot is in the hangar"`;
  - rift body: `"Launch the bot to the Shallow Rift and bring the Matter Mix into the hold."`;
  - rift hint: `"Select Launch Pad 1. In the inspector, with SITE on Shallow Rift, press LAUNCH. When the craft is home press UNLOAD TO HOLD."`;
  - archive hint: `"Select Launch Pad 1. In the inspector, set SITE to Native Strata Archive, press LAUNCH, and wait for the craft to come home."`.

  Every other objective, body and hint is unchanged.

- [ ] **Step 1: Write the failing tests** (in `ExpeditionTests` unless named).
  - `ALaunch_TakesTheBotFromThePadsHangar_AndRecordsAMission`. This replaces `ALaunch_TakesTheSitesRequirementsFromThePadsHold_AndRecordsAMission`: the hangar is down 1000, and the pad's hold is unchanged.
  - `ALaunch_IsRefused_WhenTheHangarHoldsTooFewFreeBots_NamingTheHangar`.
  - `ALaunch_IsRefused_ForAPadWithNoHangar`.
  - `AReturn_PutsTheBotInTheHangar_AndTheYieldInThePadsHold_OnItsTick`.
  - `AReturnWhoseBotCannotFitTheHangar_WaitsInUnloading_AndLandsNeitherPart`. Force it by writing stock into the hangar past the reservation, as `AReturnWithNoRoom_WaitsInUnloading_NotInbound` does into the hold.
  - `ABotAssembledWhileAnotherIsAway_WaitsAtTheBeltHead_AndTheReturnLands` (Review Focus 2). Use a hangar with room for one bot, that bot away, and a second bot on the factory's hangar line. The line becomes `AllQueuedTasksBlocked` with `BlockReason == DestinationFull`, the return lands on its tick, and the hangar then holds one bot.
  - `ACancel_WhilePreparing_PutsTheBotBackInTheHangar`.
  - In `WorldSaveTests`, `ASaveMadeWithACraftAway_LandsTheBotInTheHangar_AfterLoading` (Review Focus 1). On the shipped vessel, take a pad built and a bot in the hangar, launch, advance to `Working`, then save and load. Advancing both copies to `Delivered` gives byte-identical saves, and the loaded copy's hangar holds the bot.
  - In `ShippedExpeditionTests`, `FromANewCampaign_TheFirstPadABotAndTheShallowRift_BringMatterMixHome` now runs ASSEMBLE (`RecipeOrder.For(...).Order`) into the hangar. The bot ends in `hangar` and 80000 Matter Mix ends in `dock_a_hold`.
  - In `ShippedExpeditionTests`, `EachShippedSite_RequiresOneBot`.
  - In `RecipeOrderTests`:
    - `ABotsOrder_DeliversToTheHangar`;
    - `UnderWay_CountsAPlanDeliveringTheBotToTheHangar`;
    - `AFullHangar_HoldsTheNextBotAtTheFactorysBeltHead_AsAFullDestination` (the spec's call). With six bots in the hangar, ASSEMBLE's line freezes at its head with `DestinationFull`.
  - In `PadCargoTests`, `Unload_SendsEverythingFreeInThePadsHold_KeepingNothingBack`. Delete the `Load` and `Shortfall` tests.
  - In `BotLoaderTests`, `ASiteThatRequiresTwoEntries_OrANonBot_OrAPartBot_IsRejected` (three cases).
  - In `PublisherDemoTests`, the objective texts above.

- [ ] **Step 2: Run them and confirm they fail**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "ExpeditionTests|RecipeOrderTests|PadCargoTests|BotLoaderTests|WorldSaveTests"`
  Expected: failures and compile errors on the removed `PadCargo` members.

- [ ] **Step 3: Implement the kernel, the content flip and the presentation changes.** Then update the playthrough, the demo copy and the test helpers. Rewrite the doc comments that said "the pad's hold" for the bots (`Launch`, `Unload`, `ReturnCargo`'s successor, `Commands.cs`). Each names the failure the split prevents: without it, a bot assembled while its brother is away takes the room the returning one needs.

- [ ] **Step 4: Re-record the checkpoints, then run all four suites**
  Run: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints` and `dotnet test DimenshipGame.sln`
  Expected: all pass.

- [ ] **Step 5: Build the Godot assembly, then rehearse at 1920x1080** (`godot-runs.md`, *Rehearsal*).
  Run: `dotnet build dimenship/Dimenship.csproj`
  Expected:
  - 0 warnings;
  - the rehearsal exits 0 and reads CLEAN;
  - `LoadIfShown` finds no LOAD and does nothing;
  - the console shows no `rehearsal: LAUNCH refused` line.

- [ ] **Step 6: Commit** with the subject `feat: bots live in the hangar, launch from it and come home to it, and ASSEMBLE delivers there`.

---

### Task 5: The base graph: the hangar card, the docking clamps and the selection halo

**Files:**
- Create:
  - `src/Dimenship.Shell/SelectionHalo.cs`
  - `tests/Dimenship.Shell.Tests/SelectionHaloTests.cs`
- Modify:
  - `tests/Dimenship.Shell.Tests/GraphRoutingTests.cs`. `Cards` gains the hangar's cell. `Edges` gains the three hangar lines and the two clamps (pad → hangar), in route declaration order with the clamps after the routes. `MaxCrossings` stays **5**.
  - If the crossing bound fails, move the hangar's cell in `default_vessel.json`, and its lines' `lengthTicks` with it. The cell is the builder's (spec, *left to the builder*); **the bound is not**. If no cell under the pads holds it, stop and report.
  - `dimenship/scripts/ui/focus/BaseGraphFocus.cs`:
    - build one clamp edge per scenario facility with a `Hangar`, routed with the belts by `GraphRouting.Route`;
    - leave clamp edges out of `SelectAt`'s candidates;
    - override `OnSelectionChanged` so the halo follows a selection made anywhere (the spec lists the graph, a Missions card, a briefing's command and the attention summary).
  - `dimenship/scripts/ui/focus/GraphCanvas.cs`: `Edge` gains `bool Clamp`. A clamp is drawn as a solid stroke at `ShellPalette.ClampWidth` in `ShellPalette.ClampLine`: no band, no fill text, no arrowheads, no `IDLE` word.
  - `dimenship/scripts/ui/focus/BeltLayer.cs`: skip clamp edges.
  - `dimenship/scripts/ui/focus/NodeCard.cs`: the halo is drawn outside the frame in `_Draw`, in `ShellPalette.Projection` at `SelectionHalo.StrengthPermille`. Elapsed time is summed from `FrameClock.StepMs` and processing runs only while it is under `SelectionHalo.PulseMs`. Under `ReduceMotion` the halo starts steady.
  - `dimenship/scripts/ui/focus/StorageCard.cs`: for a hangar (`ExecutorState.Hangar` names it), the status word is `HANGAR` instead of `HOLD`, and the rows read whole bots (`EXTRACTION BOT ×2`).
  - `dimenship/scripts/ui/ShellRoot.cs`: `SelectionChanged` also calls `_centre.Current?.OnSelectionChanged(selection)`.
  - `dimenship/scripts/ui/ShellPalette.cs`: add `ClampLine` (an alias declared below its source), `ClampWidth`, and `HaloWidth`.

**Interfaces:**
- Produces:
  - `public static class SelectionHalo` with `public const int PulseMs = 600`, `public const int SteadyPermille = 600` and `public static int StrengthPermille(long sinceSelectedMs)`. Both numbers are tuned on screen, and their test reads the constants.
  - `GraphCanvas.Edge.Clamp`.

Rule: `StrengthPermille` is 1000 at 0 ms and falls linearly to `SteadyPermille` at `PulseMs`. It holds `SteadyPermille` after that, and a negative input reads as 0 ms. This is one pulse, then steady.

- [ ] **Step 1: Write the failing tests**
  - `SelectionHaloTests`:
    - `AtTheMomentOfSelection_TheHaloIsAtFullStrength` (== 1000);
    - `AtTheEndOfThePulse_ItIsSteady` (== `SteadyPermille`);
    - `LongAfter_ItStaysSteady` (at 60_000);
    - `ThePulse_NeverRisesAgain` (non-increasing over 0..`PulseMs` in steps of 10);
    - `ANegativeTime_IsTheMomentOfSelection`.
  - `GraphRoutingTests.OnTheShippedVessel_TheEdgesCrossAtMostAHandfulOfTimes` with the new cards and edges, and `NoEdgeCrossesACard` (or the file's existing equivalent) over them.

- [ ] **Step 2: Run them and confirm they fail**
  Run: `dotnet test tests/Dimenship.Shell.Tests --filter "SelectionHaloTests|GraphRoutingTests"`
  Expected: a compile failure on `SelectionHalo`. The routing tests pass or fail on the bound.

- [ ] **Step 3: Implement `SelectionHalo`, and settle the hangar's cell against the bound.** Run: `dotnet test tests/Dimenship.Shell.Tests`. Expected: all pass. If the cell moved, re-record the checkpoints and run `dotnet test DimenshipGame.sln`.

- [ ] **Step 4: Build the Godot side**
  Run: `dotnet build dimenship/Dimenship.csproj`. Expected: 0 warnings. Import first if a `.cs` file is new.

- [ ] **Step 5: Shoot it with the play harness at 1536x864** (Free play; back up `layout.json`).
  Expected in screenshots:
  - the hangar card under the pads, with two solid clamps that carry no pips or band colour;
  - Factory Alpha's line to the hangar drawn as a belt;
  - a selected card's halo bright in a shot taken right after the click, and steady a second later;
  - an unbuilt pad selected, with its dashed outline inside the halo;
  - a click on a clamp selecting nothing and logging no error;
  - a Missions card click moving the halo onto the pad (launch a craft by Debug → Advance 1 hour after building the pad and ASSEMBLE).

  Restore `layout.json`.

- [ ] **Step 6: Commit** with the subject `feat: the base graph draws the hangar docked to the pads, and the selected card glows`.

---

### Task 6: `GO TO LAUNCH PAD`

**Files:**
- Create:
  - `src/Dimenship.ShellModel/Launch/LaunchPadChoice.cs`
  - `tests/Dimenship.ShellModel.Tests/LaunchPadChoiceTests.cs`
- Modify:
  - `src/Dimenship.Shell/GraphCamera.cs` (`Centre`) and `tests/Dimenship.Shell.Tests/GraphCameraTests.cs`.
  - `dimenship/scripts/ui/ShellActions.cs`: `required Action GoToLaunchPadRequested`.
  - `dimenship/scripts/ui/ShellContext.cs`: `GraphSelection? PendingGraphFrame { get; set; }`.
  - `dimenship/scripts/ui/ShellRoot.cs`:
    - wire the action;
    - add a Debug menu entry `Go to launch pad`, in debug builds only.
  - `dimenship/scripts/ui/focus/BaseGraphFocus.cs`: consume `PendingGraphFrame` once the layout and viewport are measured (on mount, or on the next selection or snapshot while mounted), by `Look(GraphCamera.Centre(...))`.
  - `dimenship/scripts/ui/Labels.cs`: `public const string GoToLaunchPad = "GO TO LAUNCH PAD"`, the words C's lawyer plate will carry.

**Interfaces:**
- Consumes: `MissionMonitorModel.PadsOf(ContentCatalog, Scenario)` and `PadMissions.For(WorldSnapshot, ExecutorId)`.
- Produces:
  - `public static ExecutorId? LaunchPadChoice.For(WorldSnapshot snapshot, IReadOnlyList<ExecutorId> pads)`;
  - `public static GraphCamera.View GraphCamera.Centre(GraphCamera.View view, (int X, int Y, int W, int H) card, float viewW, float viewH)`, which keeps the step and pans so the card's centre is at the view's centre;
  - `ShellActions.GoToLaunchPadRequested`.

Rules (spec Decision 3):
- **The choice:**
  - the first pad that is built and has no mission under way;
  - else the first built pad;
  - else the first pad;
  - and null only when there is none (Review Focus 5).
- **The action:**
  1. Choose the pad.
  2. Focus the base graph if it is not focused.
  3. `SelectionChanged` to the pad, then `InspectRequested`, as a Missions card does.
  4. Park `PendingGraphFrame` so the graph centres the card.

  It never opens the holoscreen.
- **Where it is used in A:** only the Debug menu entry, in debug builds, so the command can be exercised and screenshotted. No campaign plate carries it until C. The demo's directives keep their ACKNOWLEDGE (spec Decision 3), because adding the command would change the rehearsal's route.

- [ ] **Step 1: Write the failing tests**
  - `LaunchPadChoiceTests`, on the shipped vessel (the `Vessel` helper):
    - `OnANewCampaign_ItIsTheFirstPadsSlot` (`dock_a`, unbuilt);
    - `WithTheFirstPadBuiltAndIdle_ItIsTheFirstPad`;
    - `WithTheFirstPadsCraftAway_ItIsTheSecondPad_WhenThatIsBuilt`;
    - `WithBothCraftAway_ItIsTheFirstBuiltPad`;
    - `WithNoPads_ItIsNone`.
  - `GraphCameraTests`:
    - `Centre_KeepsTheStep_AndPutsTheCardsCentreAtTheViewsCentre`: `Centre(new View(2, 0, 0), (100, 200, 180, 120), 800, 600)` is `new View(2, 210, 40)`;
    - `Centre_ScalesTheCardByTheStep`: at step 3, `(115, -90)`.

- [ ] **Step 2: Run them and confirm they fail**
  Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter LaunchPadChoiceTests` and `dotnet test tests/Dimenship.Shell.Tests --filter GraphCameraTests`
  Expected: compile failures.

- [ ] **Step 3: Implement the choice, `Centre` and the action.** `LaunchPadChoice`'s doc comment says why a press must always land somewhere while a pad exists: a briefing button that does nothing reads as broken.

- [ ] **Step 4: Run the suites and build**
  Run: `dotnet test DimenshipGame.sln` and `dotnet build dimenship/Dimenship.csproj`
  Expected: all pass, and 0 warnings.

- [ ] **Step 5: Shoot it.** In Free play, open Operations, then Debug → Go to launch pad.
  Expected: the base graph shows the Launch Pad 1 slot centred and selected with its halo, and the inspector open on it.

- [ ] **Step 6: Commit** with the subject `feat: one command takes the player to the launch pad to use, selected, framed and inspected`.

---

### Task 7: `LaunchComposer`, the holoscreen's state and rules

**Files:**
- Create:
  - `src/Dimenship.ShellModel/Launch/LaunchComposer.cs`
  - `tests/Dimenship.ShellModel.Tests/LaunchComposerTests.cs`
- Modify: `tests/Dimenship.ShellModel.Tests/Vessel.cs`, to add `PutInHangar(ItemId bot, int count)`, which writes state as `Commission` does.

**Interfaces:**
- Consumes:
  - `SiteWork.Of(StratumDefinition, long?)` and `TripClock.TripLength(StratumDefinition, SiteWork)`;
  - `SimulationEngine.LaunchPreparationTicks`;
  - `MissionMonitorModel.PadsOf`, which numbers the pad;
  - `ScenarioFacility.Hangar`;
  - `ItemDefinition.Bot`.
- Produces (namespace `Dimenship.ShellModel.Launch`):
  - `public sealed record LaunchBay(int Number, bool Open, ItemId? Bot, string? Note)`;
  - `public sealed record HangarBot(ItemId Item, int Free, bool Taken, string? Note)`, where `Free` is whole bots: free milli-units over 1000, held stock excluded;
  - `public readonly record struct TripEstimate(long Prep, long Out, long Work, long Back, int Rounds)` with `public long Total`;
  - `public sealed class LaunchComposer` with:
    - `const int DrawnBays = 2`;
    - `const string ClosedOneBotPerTrip = "CLOSED · ONE BOT PER TRIP"`;
    - `const string AssembleOne = "ASSEMBLE ONE IN ROBOTICS"`;
    - `static string NotFor(MissionKind kind)`, which gives `"NOT FOR MINING"`;
    - `LaunchComposer(ContentCatalog catalog, Scenario scenario, ExecutorId pad)`;
    - `ExecutorId Pad`, `StorageId Hangar` and `string Title`, e.g. `"LAUNCH · PAD 1"`;
    - `IReadOnlyList<MissionKind> Kinds` and `MissionKind Kind`;
    - `IReadOnlyList<StratumDefinition> Sites` and `StratumDefinition Site`;
    - `IReadOnlyList<LaunchBay> Bays` and `IReadOnlyList<HangarBot> Stock`;
    - `TripEstimate Estimate`;
    - `LaunchExpedition? Command`;
    - `void ChooseKind(MissionKind kind)` and `void ChooseSite(StratumId site)`;
    - `bool Fill(ItemId? bot)` (bay 1; null is LEAVE EMPTY);
    - `void Refresh(WorldSnapshot snapshot)`.

Rules (spec Decisions 3, 4, 5, 9 and 14 at A's scope):
- **Types and sites:**
  - `Kinds` are the `MissionKind` values that some catalog site has, in enum order. A type shows only if a site of that kind exists.
  - The composer opens on the first kind and its first site in catalog order.
  - `Sites` are that kind's sites in catalog order.
  - In A there are no locks.
- **Bays:**
  - Two are drawn.
  - Bay 1 is open.
  - **Bay 2 is closed at every site, with `ClosedOneBotPerTrip`.** The wording stays true in A, where every trip takes one bot. B replaces it with `CLOSED · SITE LIMIT n` where a site's limit closes it.
  - A site that requires no bot leaves bay 1 closed with the note `"NO BOT NEEDED"`, and `Command` is still formed.
- **Stock:**
  - one row per catalog bot in declaration order, with its free count in the pad's hangar;
  - `Taken` is true when the site's `requires` names it;
  - otherwise the row's `Note` is `NotFor(Site.Kind)`.
- **Filling bay 1:**
  - On the first `Refresh` and after each `ChooseKind` or `ChooseSite`, bay 1 holds the site's bot if at least one is free, or is empty with the note `AssembleOne`. This is Decision 9 at one bot: "one bot if one is free".
  - `Fill` refuses (returns false, changes nothing) a bot the site does not take or that has none free.
  - A `Refresh` that finds the filled bot no longer free empties the bay with `AssembleOne` (Review Focus 4).
  - A `Refresh` never refills a bay the player emptied.
- **Estimate:**
  - `Prep` is `LaunchPreparationTicks`, `Out` and `Back` are the site's `TransitTicks`, and `Work` is `SiteWork.Of(site, craftHold).WorkTicks`.
  - `Rounds` is `work.Sorties` at a sortie site and 1 at a timed one.
  - `Total` equals `TripClock.TripLength`.
- **Command:** `new LaunchExpedition(Pad, Site.Id)` while bay 1 holds the site's bot, else null. The composer adds no other launch rule; a refusal is the kernel's (spec anti-goal).
- The composer holds no float, no clock and nothing saved. "What I sent last time" is derived, and in A it reduces to the rule above.

- [ ] **Step 1: Write the failing tests.** All run on the shipped vessel; commission `dock_a` where needed.
  - `TheTitle_NamesThePadByItsPlaceAmongThePads`: `dock_a` → `"LAUNCH · PAD 1"`, and `dock_b` → `"LAUNCH · PAD 2"`.
  - `TheTypes_AreTheKindsTheCatalogHasSitesFor`: `[Mining, Investigation]`.
  - `ItOpensOnMining_AtTheShallowRift`, and `ChoosingInvestigation_ChoosesTheArchive`.
  - `TwoBaysAreDrawn_AndTheSecondIsClosed_OneBotPerTrip_AtEverySite`: `Bays.Count == 2`, `!Bays[1].Open` and `Bays[1].Note == "CLOSED · ONE BOT PER TRIP"`, at both sites.
  - `WithAFreeBotInTheHangar_TheFirstBayIsFilled_AndTheCommandIsTheLaunch`: `Bays[0].Bot == extraction_bot` and `Command == new LaunchExpedition(dock_a, shallow_rift)`.
  - `WithNoneOfTheSitesBot_TheBayAsksForOne_AndThereIsNoCommand`: `Bays[0].Note == "ASSEMBLE ONE IN ROBOTICS"` and `Command` is null.
  - `TheStock_ListsEveryBot_GreyingOnesTheSiteDoesNotTake`: at the Rift with one extraction bot, `Stock` is `[(extraction_bot, 1, true, null), (evidence_bot, 0, false, "NOT FOR MINING")]`.
  - `LeavingTheBayEmpty_LeavesNoCommand_AndARefreshDoesNotRefillIt`.
  - `ABotTheSiteDoesNotTake_CannotFillTheBay`: `Fill(evidence_bot)` at the Rift is false and changes nothing.
  - `ABotThatLeavesTheHangarWhileOpen_EmptiesItsBay` (Review Focus 4): remove the bot from the hangar's state, then `Refresh`; `Bays[0].Bot` and `Command` are null.
  - `TheEstimate_IsTheTripTheKernelWillFly`: the Rift is `(10, 20, 160, 20, 4)` with `Total == 210`, and the archive is `(10, 20, 200, 20, 1)` with `Total == 250`; each `Total` equals `TripClock.TripLength`.
  - `TheCommand_IsAcceptedByTheKernel`: `Execute(Command!)` is `CommandAccepted`, and the hangar is down one bot.

- [ ] **Step 2: Run them and confirm they fail**
  Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter LaunchComposerTests`
  Expected: a compile failure.

- [ ] **Step 3: Implement `LaunchComposer`.** Its doc comment says:
  - it is the screen's model, rendered as `OperationsFocus` renders `ComposerModel`;
  - it is built afresh on each opening, because the selection is derived (Decision 9) and nothing needs parking;
  - B adds the count.

- [ ] **Step 4: Run the suite.** Run: `dotnet test tests/Dimenship.ShellModel.Tests`. Expected: all pass, including `ShellModelAssemblyTests`.

- [ ] **Step 5: Commit** with the subject `feat: a launch composer knows the mission, the site, the bay and the trip a pad would fly`.

---

### Task 8: `LaunchHoloscreen`, opened by double-clicking a built pad

**Files:**
- Create:
  - `dimenship/scripts/ui/launch/LaunchHoloscreen.cs`: the overlay, with its scrim and frost, `GlassSlab`, the glass panel, and its three areas, in the files the builder chooses under `scripts/ui/launch/`. Add the `.uid` files from `--headless --import`.
  - The craft's bay placement: a `FrameArtSerializer` sidecar with sockets `bay_1` and `bay_2` in bay order, beside the SVG it places. Whether the anchors go on `missions/glyphs/craft.svg` or on a dedicated screen drawing is the builder's (spec). A new drawing stays inside the traceable subset, imports as Keep File, and is held by `EveryShippedLineArt_TracesWithNoWarnings`.
  - `tests/Dimenship.Shell.Tests/CraftBaysSidecarTests.cs`: `TheCraftsBaySidecar_LoadsWithNoWarnings_AndPlacesBayOneThenBayTwo`. Copy the sidecar into the test output in `Dimenship.Shell.Tests.csproj`.
- Modify:
  - `dimenship/scripts/ui/focus/loadouts/FittingBox.cs` and `FittingPicker.cs`. Each gains a constructor and refresh that take what it draws: a title, a name, a subline, an art path, enabled, and the row's note and chip. The mock's `SocketDef` and `FittingDef` overloads forward to them, so a bay box and a fitting box are one look and not two copies.
  - `dimenship/scripts/ui/ShellActions.cs`: `required Action<ExecutorId> LaunchRequested`.
  - `dimenship/scripts/ui/ShellRoot.cs`:
    - wire `LaunchRequested` to `OpenLaunch(pad)`, which does nothing while settings, the intro or a screen is up, or while the pad has a mission under way;
    - add one `KeysHeld()` predicate (settings, intro, demo overlay, holoscreen) that every close uses to restore `Suspended`;
    - close an open screen on a presenter jump.
  - `dimenship/scripts/ui/demo/DemoOverlay.cs` and `DemoPorts.cs`: the overlay's `Suspend(false)` writes `Suspended = _ports.KeysHeldElsewhere()` instead of `false`, through a new `Func<bool> KeysHeldElsewhere` port. A briefing acknowledged under an open screen must not hand Space back.
  - `dimenship/scripts/ui/focus/BaseGraphFocus.cs`: `Activate` on a built mission dock with no mission under way calls `LaunchRequested`.

**Interfaces:**
- Consumes:
  - Task 7's `LaunchComposer` and its records;
  - `ProjectorGlass.Draw`, `GlassSlab.Place`, `GlassMotion.At(GlassPace.Later, ...)` and `FrameClock.StepMs`;
  - `MissionScene` (`Traced = false`, `Crop`) and `MissionArtLibrary`;
  - `SvgRaster` with `projection.gdshader` for the bot thumbnails, from the bots' frame art (`hauler_frame`, `surveyor_frame`);
  - `ShellTheme.ApplyProjected`, `ApplyGlass` and `ApplyCommand`;
  - `Labels.Refusal`.
- Produces:
  - `ShellActions.LaunchRequested`;
  - `public LaunchHoloscreen(ShellContext context, ExecutorId pad, Control frame, bool whole)` and `event Action? Closed`.

What it draws (spec Decision 3, mockup `C-flight-plan.png`; proportions and the hex crop are the builder's):
- **Title and headline:**
  - the composer's `Title`;
  - a headline naming the site (builder's copy);
  - the clock, as a `ShellTheme.Value`.
- **The left rail:**
  - one `Button` per kind, whose `Text` starts with the kind in capitals (`MINING`);
  - one `Button` per site of that kind, whose `Text` starts with the site's label in capitals (`SHALLOW RIFT`);
  - the IN HANGAR rows from `Stock`.

  The type and site entries are plain `Button`s so the rehearsal's hands find them as they find every command.
- **The centre:**
  - the craft;
  - two bay boxes on leader lines;
  - the picker beside bay 1 when pressed, listing `Stock` with greyed rows and their notes, and `LEAVE EMPTY`;
  - bay 2 drawn dashed and closed with its note.

  Box collisions are reported by `StageGeometry.Problems` and never moved; a bad sidecar falls back as `LoadoutStage` does, and names the problem.
- **The site:**
  - a dotted route out and back, labelled with `Out` and `Back` as m:ss;
  - the site in a hex window (a `MissionScene` with `Traced = false` and no actors);
  - a ring of `Estimate.Rounds` segments around it.
- **The foot:**
  - the TRIP readout: `Total` as m:ss in `ShellTheme.Value`, the time at `MissionPace.DemoSpeed`, and a bar split PREP · OUT · WORK · BACK in proportion;
  - CANCEL (`ApplyGlass` + `ApplyCommand`) and CONFIRM LAUNCH (`ApplyProjected`), the latter disabled while `Command` is null;
  - a refusal line in `StateFault`, worded by `Labels.Refusal`.

  Accepted, the screen closes.
- **Behaviour:**
  - The screen refreshes the composer on every snapshot.
  - It does not pause the vessel; the spec asks only that it hold the keys.
  - A press during the rise finishes it.
  - Esc and CANCEL close it.
  - It fits inside the centre view at 1280x720.

- [ ] **Step 1: Write the sidecar test and confirm it fails**
  Run: `dotnet test tests/Dimenship.Shell.Tests --filter CraftBaysSidecarTests`
  Expected: FAIL, because no sidecar exists yet.

- [ ] **Step 2: Build the art, the screen, the neutral box and picker, and the wiring.** Then import, and build.
  Run: `dotnet test tests/Dimenship.Shell.Tests` and `dotnet build dimenship/Dimenship.csproj`
  Expected: all pass, and 0 warnings.

- [ ] **Step 3: Shoot it with the play harness, at 1536x864 and then at 1280x720** (Free play; back up `layout.json`). Build Launch Pad 1, ASSEMBLE an extraction bot in Robotics, and use Debug → Advance 1 hour.
  Expected in screenshots:
  - double-clicking the pad's card raises the screen on the glass, and a click during the rise completes it;
  - the title is `LAUNCH · PAD 1`, bay 1 holds the Extraction Bot, and bay 2 reads `CLOSED · ONE BOT PER TRIP`;
  - the picker shows the Evidence Bot greyed `NOT FOR MINING`, and `LEAVE EMPTY` disables CONFIRM;
  - INVESTIGATION shows the archive with `ASSEMBLE ONE IN ROBOTICS`;
  - Space does nothing while the screen is up, and Esc closes it;
  - CONFIRM LAUNCH closes the screen, and the craft prepares in the Missions panel;
  - at 1280x720 nothing is clipped.

  Restore `layout.json`.

- [ ] **Step 4: Rehearse at 1920x1080.** Expected: exit 0 and CLEAN. The pad's LAUNCH is still the direct command in this task, so the demo's route is unchanged.

- [ ] **Step 5: Commit** with the subject `feat: a launch is planned on a holoscreen that shows the crew, the site and the trip`.

---

### Task 9: The pad's LAUNCH opens the holoscreen, and the demo launches through it

**Files:**
- Modify:
  - `dimenship/scripts/ui/panels/PadControls.cs`:
    - the SITE row leaves;
    - LAUNCH, shown while the pad has no mission under way, calls `_context.Actions.LaunchRequested(_dock)`;
    - CANCEL stays for `Preparing`, and UNLOAD TO HOLD stays;
    - update the class's doc comment (spec Decision 12).
  - `src/Dimenship.ShellModel/Demo/DemoPlaythrough.cs`: the rift, archive and fix moves build a `LaunchComposer(catalog, scenario, Pad)`, then `Refresh`, `ChooseKind`, `ChooseSite`, and `Press(composer.Command!)`. **The playthrough issues the screen's command.**
  - `src/Dimenship.ShellModel/Demo/PublisherDemo.cs` (Question 3):
    - rift hint: `"Select Launch Pad 1 and press LAUNCH. On the screen choose MINING and the Shallow Rift, then CONFIRM LAUNCH. When the craft is home press UNLOAD TO HOLD."`;
    - archive body: `"Send the evidence bot to the Native Strata Archive and bring the craft home."`;
    - archive hint: `"Select Launch Pad 1 and press LAUNCH. On the screen choose INVESTIGATION and the Native Strata Archive, then CONFIRM LAUNCH."`;
    - fix hint: `"Programs, Archive Retrieval. Then LAUNCH on Launch Pad 1: INVESTIGATION, the Native Strata Archive, CONFIRM LAUNCH."`.
  - `tests/Dimenship.ShellModel.Tests/PublisherDemoTests.cs`: the copy above.
  - `dimenship/scripts/rehearsal/Autopilot.cs`:
    - `Launch(kind, site)` is `SelectPad()`, then `Press("press LAUNCH", "LAUNCH")`, `Press(kind)`, `Press(site)` and `Press("press CONFIRM LAUNCH", "CONFIRM LAUNCH")`;
    - remove `LoadIfShown`, `PressLaunch` with its retry, `LaunchTries` and the F8-retry workaround, and the `PickSite` move.
  - `dimenship/scripts/rehearsal/PresenterHands.cs`: remove `PickSite`, which no longer has a caller.
  - `dimenship/demo/checkpoints/*`: re-recorded.

**Interfaces:**
- Consumes: Task 7's `LaunchComposer`, and Task 8's `ShellActions.LaunchRequested` and the screen's button texts.

- [ ] **Step 1: Change the copy test, and confirm it fails**
  Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter PublisherDemoTests`
  Expected: FAIL on the hints.

- [ ] **Step 2: Make the changes.** Then re-record the checkpoints, and run all four suites.
  Run: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints` and `dotnet test DimenshipGame.sln`
  Expected: all pass. The checkpoints' diff is empty, or limited to what the composer's command changed; explain any non-empty diff in the commit body.

- [ ] **Step 3: Build, then rehearse at 1920x1080 and at 1280x720** (`godot-runs.md`, *Rehearsal*, one at a time).
  Expected at both sizes:
  - exit 0 and CLEAN, with the total within 0:30 of the 4:28 on record;
  - no `rehearsal:` workaround line but the known ones;
  - only the known console lines.

- [ ] **Step 4: Export and verify the checkpoints**
  Run: `GODOT=<console exe> tools/export-demo.sh && build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`
  Expected: one `ok` line per checkpoint, and exit 0.

- [ ] **Step 5: Play the demo to the rift and archive beats with the play harness at 1536x864.**
  Expected:
  - the screen opens from LAUNCH over the demo's dimmed shell;
  - the tracker ticks "The bot is in the hangar";
  - after CONFIRM, the trip plays in the raised Missions panel as before.

- [ ] **Step 6: Commit** with the subject `feat: the pad's launch opens the holoscreen, and the demo and its rehearsal launch through it`.

---

### Task 10: The record

**Files:**
- Modify:
  - `CLAUDE.md`:
    - **Layout:** add `scripts/ui/launch/`.
    - **`Presentation/`:** `RecipeOrder` delivers a bot to the hangar, and `PadCargo` is now `Unload` only.
    - **ShellModel:** `LaunchComposer` and `LaunchPadChoice`.
    - **Shell:** `SelectionHalo` and `GraphCamera.Centre`.
    - **The four-tier and content pipeline notes:**
      - the hangar archetype and node;
      - `bot` beside `workpiece`;
      - the dock's `hangar`;
      - a site requires at most one bot.
    - **Save format:** version 5, and the refusal of every older save, recorded **beside** the upgrade rule as the deliberate exception (spec Decision 11).
    - **The Godot shell:**
      - the holoscreen;
      - the hangar card and its clamps;
      - the halo;
      - `GO TO LAUNCH PAD`;
      - `PadControls` without LOAD and SITE;
      - the one `KeysHeld()` predicate.
    - **Designed but not built:** add a bot-tier bullet beside the workpiece one.
    - **Gotchas:**
      - the expedition bullets: launch from the hangar, the split return and reservation, and cancel to the hangar;
      - the rehearsal bullet: LOAD and the F8 retry are gone.
  - `docs/superpowers/specs/2026-12-13-launch-holoscreen-design.md`:
    - `Status: Draft` becomes `Status: Step A built`;
    - add a *Decided in building (Step A)* section listing this plan's rulings: the four questions as answered, `CLOSED · ONE BOT PER TRIP`, the Debug-only use of `GO TO LAUNCH PAD`, the screen not pausing, and the halo's two constants.
  - This plan: `Status: Built`.

- [ ] **Step 1: Make the edits.** Keep CRLF in the docs that have it.

- [ ] **Step 2: Run all four suites once more.** Run: `dotnet test DimenshipGame.sln`. Expected: all pass.

- [ ] **Step 3: Commit** with the subject `docs: the hangar, the bot tier and the launch holoscreen are recorded as built for step A`.

---

## Self-review

- **Spec coverage, Step A as Decision 14 lists it:**

  | What A must do | Task |
  | :-- | :-- |
  | The hangar, its clamp and its card | 1, 5 |
  | Bots only in the hangar or a factory | 3, 4 |
  | The instant launch from the hangar and the split return | 4 |
  | The holoscreen launching one bot, with two bays and bay 2 closed | 7, 8 |
  | The pad's controls | 4 (LOAD), 9 (SITE, and LAUNCH opens the screen) |
  | The briefing command | 6 |
  | The selection halo | 5 |
  | Save version 5 with the hangar | 2 |
  | The demo through the screen, with re-recorded checkpoints and the rehearsal at both sizes | 4, 9 |

  - Decision 15's "Shell: the bay placement rule" is B's and is left out.
  - Decision 9 at one bot reduces to "one bot if one is free" (Task 7).
  - Decision 10's lawyer plate is C's.
- **Step scan:**
  - Every code step names its file and signature, and every test step names its test and its assertions with the spec's values.
  - The Godot tasks name their checks: a 0-warning build, play-harness screenshots, and rehearsal exit codes.
  - What the spec leaves to the builder (copy, proportions, the hex crop, the hangar's cell, the craft art) is left there, bounded by a test or a check.
- **Type consistency:**
  - `ItemAcceptance`, `BotAcceptance`, `FacilityInstance.Hangar` and `ExecutorState.Hangar` are named once and used throughout.
  - So are `LaunchComposer`, `LaunchBay`, `HangarBot`, `TripEstimate`, `LaunchPadChoice.For`, `GraphCamera.Centre`, `SelectionHalo.StrengthPermille`, `ShellActions.LaunchRequested`, `ShellActions.GoToLaunchPadRequested` and `ShellContext.PendingGraphFrame`.
  - `RecipeOrder.For` takes the scenario from Task 4 on, and every caller is listed there.
- **Review Focus:** each of the five lines has its test in its owning task (Tasks 4, 4, 3, 7 and 6). The 1280x720 fit, the clamp click and the key lock under a demo briefing are checked by screenshot in Tasks 5 and 8.
- **Proportion:** the plan gives signatures, rules and test assertions. Its code is limited to copy the spec or this plan fixes.
