# Unfinished Vessel Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built, except the first-choice measurement, which waits on the co-input deadlock fix (docs/reviews/2026-12-16-co-input-deadlock.md)

**Goal:** A new scenario, *Unfinished vessel*, opens with four facility slots as bare hull, which the player prepares with bulkheads, in any order, before building there.

**Architecture:** The kernel gains a space state per facility, one command (`PrepareSpace`) and a fitting step in the commissioning phase; the bulkheads themselves are an ordinary plan. Content gains two optional scenario fields. `Core/Presentation` answers what is drawn and what is ordered, so the Godot views and the replay harness share one set of rules.

**Tech Stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1 (`dimenship/`), JSON content under `dimenship/content/`.

**Spec:** `docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md`. Read it first; this plan argues from it, and "spec D4" below means its Decision 4.

## Why

The opening diagram is dense with facilities the player does not have, and the vessel has no long-term goal. The spec's Decisions 1 to 9 answer both. The order here is kernel, save, content, projections, harness, then the Godot views, and every task leaves all four suites green.

## Global Constraints

- `Dimenship.Core` holds no `float`, `double` or `decimal` and references neither Godot nor `Dimenship.Shell`. It names no shipped content id, `Core/Presentation` included.
- Quantities are milli-units: 6 bulkheads is `6000`. One tick is one second.
- Enums that are saved or ranked, and `EventCode`, are appended to, never inserted into.
- Every command validates before it mutates; a refusal is an `ArgumentException` that changed nothing.
- Prices 6, 10, 16, 24 bulkheads. Opening hold: 2.4 Basic Metals, 18 Hydrogen, 0 Matter Mix. `synthesize_basic` takes 1.5 Hydrogen a run.
- `contentVersion` stays `0.2.0`: raising it would refuse the version 5 saves this plan promises to load.
- Free play, Campaign, the demo and the existing replay scripts keep their behaviour. Existing reports may differ in the final-state hash line only.
- No card or line already on screen moves when a slot changes state. Nothing in the shell hard-codes a colour.
- Say **slot** or **space**, never "bay". New public types carry doc comments that explain why, in the register of their file.
- Commits: `feat:` / `test:` / `docs:` plus a lowercase declarative sentence about behaviour, a prose body, ending with `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`. Branch `claude/unfinished-vessel`. Do not push.
- Godot runs one instance at a time. Its console exe path is in the memory note `godot-console-exe-path.md`.

## Review Focus

1. A construction unit delivered early, to a slot still preparing, takes part of the buffer: bulkheads must still get through and the slot must still finish. (Task 3)
2. A bulkhead order cancelled with cargo on the belt, then reordered: nothing surplus arrives and the line never freezes. (Task 3)
3. Two spaces prepared at once, competing for one supply: both finish, at the first and second prices. (Task 3)
4. After preparation, the finished bulkhead plan still ends at the slot's buffer: BUILD must be offered, not the old plan's phase or VIEW PLAN. (Task 6)
5. EMERGENCY SYNTHESIS pressed twice, or with less Hydrogen than one run: no second plan is queued and no stalled plan is committed. (Task 7)

## File Structure

| File | Responsibility |
|---|---|
| `src/Dimenship.Core/State/SpaceState.cs` (new) | `SpaceState`, `FacilitySpace`, `VesselPreparation` |
| `src/Dimenship.Core/Simulation/SimulationEngine.Space.cs` (new) | Starting, fitting, readying, what is owed, the surplus refusal |
| `src/Dimenship.Core/Presentation/SpacePreparation.cs` (new) | One slot's preparation as the shell and harness read it, and its order |
| `src/Dimenship.Core/Presentation/DrawnGraph.cs` (new) | Which lines and clamps exist to be drawn |
| `src/Dimenship.Core/Presentation/EmergencySynthesis.cs` (new) | The fixed synthesis plan |
| `dimenship/content/scenarios/unfinished_vessel.json` (new) | The scenario |
| `tools/Dimenship.Replay/UnfinishedPlay.cs` (new) | The *attentive* and *relaxed* ways of playing |
| `tools/Dimenship.Replay/scripts/unfinished/*.json` (new) | One script per first choice, outside `replay-diff.sh`'s glob |
| `dimenship/scripts/ui/panels/FacilityInspectorPanel.Space.cs` (new) | The inspector's preparation and synthesis rows |

---

### Task 1: A facility has a space, and commissioning asks for it

**Files:**
- Create: `src/Dimenship.Core/State/SpaceState.cs`
- Modify: `src/Dimenship.Core/State/VesselState.cs` (`FacilityInstance`, `VesselState`), `src/Dimenship.Core/Content/Scenario.cs`, `src/Dimenship.Core/State/ScenarioSeeder.cs`, `src/Dimenship.Core/Simulation/SimulationEngine.Production.cs` (`CommissionFacilities`), `tests/Dimenship.Core.Tests/WorldBuilder.cs`
- Test: `tests/Dimenship.Core.Tests/Simulation/SpacePreparationTests.cs` (new), `tests/Dimenship.Core.Tests/State/ScenarioSeederTests.cs`

**Interfaces:**
- Produces, state:
  - `enum SpaceState { Ready, Bare, Preparing }`
  - `sealed class FacilitySpace { SpaceState State {get;set;} = Ready; long Price {get;set;}; long Fitted {get;set;}; ExecutorId? SupplyLine {get;init;} }`
  - `FacilityInstance.Space` (`FacilitySpace`, init, defaults to a new Ready one)
  - `sealed class VesselPreparation { required ItemId Material; required IReadOnlyList<long> Prices; required IReadOnlyList<ExecutorId> LinesLeftUnbuilt; int Started {get;set;} }` and `VesselState.Preparation` (`VesselPreparation?`, null on every vessel without bare slots)
- Produces, scenario: init property `Scenario.Unfinished` (`ScenarioUnfinished?`), with
  `record ScenarioUnfinished(ItemId Material, IReadOnlyList<long> Prices, IReadOnlyList<ExecutorId> LinesLeftUnbuilt, IReadOnlyList<BareSlot> Slots)` and `record BareSlot(ExecutorId Facility, ExecutorId SupplyLine, string History)`
- Produces, tests: `WorldBuilder Unfinished(ItemId material, long[] prices, BareSlot[] slots, params ExecutorId[] linesLeftUnbuilt)`

- [ ] **Step 1: Write the failing tests**
  - `ABareSlot_HoldingAWholeConstructionUnit_IsNotBuilt_AndKeepsTheUnit`: `Built` false and 1,000 of the unit still in the buffer after 10 ticks.
  - `AFacilityNobodyCalledBare_IsReady`: every facility of `Shipped.State()` is `Ready`, and `Vessel.Preparation` is null.
  - `ALineTouchingABareSlot_StartsUnbuilt`: routes authored `builtAtStart: true` into and out of a bare slot's buffer are seeded unbuilt; a route touching none keeps its authored value.
  - `TheSeederCopies_TheMaterialThePricesAndEachSupplyLine`: values equal the scenario's, `Started` is 0.
- [ ] **Step 2:** Run `dotnet test tests/Dimenship.Core.Tests --filter "SpacePreparationTests|ScenarioSeederTests"`. Expected: does not compile.
- [ ] **Step 3: Implement** the types, the seeder copy, the `WorldBuilder` helper, and `CommissionFacilities` skipping a facility whose `Space.State` is not `Ready`.
- [ ] **Step 4:** Run `dotnet test tests/Dimenship.Core.Tests`. Expected: all pass.
- [ ] **Step 5: Commit** `feat: a facility's space may be bare, and nothing is built in one that is`

### Task 2: A space is prepared

**Files:**
- Create: `src/Dimenship.Core/Simulation/SimulationEngine.Space.cs`
- Modify: `Commands.cs`, `SimulationEngine.Commands.cs` (`Dispatch`), `SimulationEngine.Production.cs`, `Ids.cs` (`EventCode`), `WorldSnapshot.cs`, `SnapshotBuilder.cs`, all in `src/Dimenship.Core/Simulation/`; `dimenship/scripts/ui/panels/EventLogPanel.cs:340-372`
- Test: `SpacePreparationTests.cs`

**Interfaces:**
- Consumes: Task 1's state types.
- Produces:
  - `sealed record PrepareSpace(ExecutorId Facility) : Command`; engine method `public void PrepareSpace(ExecutorId facility)`
  - `private void FitSpaces()`, called at the head of `CommissionFacilities`
  - `EventCode.SpacePreparationStarted` (data `price`) and `EventCode.SpaceReady`, appended in that order, category `Production`, subject the facility
  - `public long Owed(ExecutorId facility)`: 0 unless `Preparing`; else price − fitted − bulkheads in the buffer − Σ(`Quantity` − `MovedQuantity`) over unfinished transfers of the material into that buffer, never below 0. That sum already holds the belt and what is ordered but not loaded.
  - `sealed record SpaceReading(SpaceState State, long Price, long Fitted, long Owed)` as init property `ExecutorState.Space` (default Ready with zeroes). For a `Bare` slot `Price` is the price it would take now, `Prices[Started]`.
  - init property `WorldSnapshot.PreparationMaterial` (`ItemId?`)

- [ ] **Step 1: Write the failing tests**, on a world with two bare slots, prices `{ 6_000, 10_000 }` and a hold of bulkheads:
  - `Preparing_FixesThePrice_BuildsTheSupplyLine_AndMovesNothing`: state `Preparing`, price 6,000, only the supply line built, all stock unchanged, one `SpacePreparationStarted`.
  - `TheSecondSpaceStarted_TakesTheSecondPrice_WhicheverItIs`: start the second slot first; it costs 6,000 and the first then costs 10,000. The unstarted slot's snapshot price moves from 6,000 to 10,000.
  - `PreparingIsRefused_AndChangesNothing`, cases: unknown facility, a `Ready` one, one already `Preparing`, a vessel with no `Preparation`. The save text before and after is equal.
  - `BulkheadsAreFitted_TheTickTheyArrive_UpToThePrice`: deliver 2,000 of 6,000; `Fitted` is 2,000 and the buffer is empty.
  - `TheLastBulkhead_ReadiesTheSpace_AndLaysItsLines_InOneTick`: state `Ready`, one `SpaceReady`, every line at the buffer built.
  - `ALineBetweenTwoBareSlots_WaitsForTheSecond`, and `ALineTheScenarioLeavesUnbuilt_StaysUnbuilt`.
  - `AUnitWaitingInTheBuffer_IsCommissioned_TheTickItsSpaceIsReady`.
- [ ] **Step 2:** Run the filter `SpacePreparationTests`. Expected: does not compile.
- [ ] **Step 3: Implement.** Facilities are visited in declaration order. On ready, build each unbuilt line with an end at the slot's buffer, skipping `LinesLeftUnbuilt` and any line whose other end is the buffer of a facility whose space is not `Ready`. Event log words: `("PREP ", TextPrimary)` and `("SPACE", StateOk)`.
- [ ] **Step 4:** Run `dotnet test tests/Dimenship.Core.Tests`. Expected: all pass.
- [ ] **Step 5: Commit** `feat: a bare space is prepared by the bulkheads that reach it`

### Task 3: A slot is never sent more than it is owed

**Files:**
- Modify: `SimulationEngine.Space.cs`, `SimulationEngine.Commands.cs` (`Enqueue`, `Commit`), `SimulationEngine.PlanCommands.cs` (`Amend`, `Move`)
- Test: `SpacePreparationTests.cs`

**Interfaces:**
- Consumes: `Owed(ExecutorId)`.
- Produces: `private void RefuseSurplus(IEnumerable<TaskScript> scripts)`. It sums the scripts' transfers of the material per unbuilt facility's buffer and throws when a sum exceeds `Owed`, or when such a transfer has no quantity. It does nothing when `Vessel.Preparation` is null. Refusal text: `'{facility}' is owed {Units.Format(owed)} more and cannot be sent {Units.Format(asked)}.` For a transfer with no quantity, the last words are `cannot be sent an open-ended supply.`

- [ ] **Step 1: Write the failing tests**
  - `MoreThanIsOwed_IsRefused`, cases: one order of 6,001 against 6,000; a second order of 1 while 6,000 is under way; an open-ended transfer; an order to a `Bare` slot; an order to a `Ready` slot not yet built. Each is a `CommandRefused` that leaves the save text equal.
  - `AmendingAPreparationPlan_IsRefused`: the plan's goal is the material and its destination an unbuilt slot's buffer. The message says to cancel it and order the remainder.
  - `ABuiltFacility_TakesBulkheadsAsAnyStorageDoes`.
  - `CancelledWithCargoAboard_TheRemainderIsWhatIsMissing`: cancel while 1,000 rides the belt, order `Owed`, run on. The space is `Ready`, total delivered is exactly 6,000, and the line is never `AllQueuedTasksBlocked`.
  - `AUnitDeliveredEarly_DoesNotStopTheBulkheads`: the unit is in a buffer that holds 2,500 bulkheads' worth; the slot still reaches `Ready` and is then built.
  - `TwoSpacesAtOnce_BothFinish`: prices 6,000 and 10,000, one supply of bulkheads.
  - `MovingTheBulkheadRuns_NeverOverships`: `MoveWork` mid-plan to a second factory; delivered total is exactly the price.
- [ ] **Step 2:** Run the filter `SpacePreparationTests`. Expected: the refusals fail because the orders are accepted.
- [ ] **Step 3: Implement.** Check before any task is queued. `Move` checks its new legs against `Owed` plus what its own cuts release.
- [ ] **Step 4:** Run `dotnet test tests/Dimenship.Core.Tests`. Expected: all pass.
- [ ] **Step 5: Commit** `feat: a slot is never sent more bulkheads than it still needs`

### Task 4: Save version 6

**Files:**
- Modify: `src/Dimenship.Core/State/Save/SaveFile.cs`, `src/Dimenship.Core/State/Save/WorldSave.cs`
- Test: `tests/Dimenship.Core.Tests/State/WorldSaveTests.cs`
- Regenerate: `dimenship/demo/checkpoints/`

**Interfaces:**
- Produces: `WorldSave.CurrentVersion = 6`; `FacilityDto.Space` (`SpaceDto { State, Price, Fitted, SupplyLine }`); `VesselDto.Preparation` (`PreparationDto { Material, Prices, LinesLeftUnbuilt, Started }`, null allowed); `internal sealed class EverySpaceWasReady : ISaveUpgrader { From => 5 }`.

- [ ] **Step 1: Write the failing tests**
  - `AVersionFiveSave_Loads_WithEverySpaceReady`: take a written save, remove `space` and `preparation`, set version 5. It loads, and writing it back gives the original text.
  - Change `AnOlderSave_IsRefused_SayingItPredatesTheHangar` for versions 1 to 4: `this save is version {version}, from before the hangar, and this build reads version 5 and later. Start a new game.`
  - `SavingMidPreparation_ContinuesIdentically`: 500 ticks, save, load, 500 more equals 1,000 ticks, byte for byte, with one space partly fitted at the save and one still bare.
  - `ARetunedPrice_LoadsAndKeepsTheOldOne`: load against a scenario with prices `{ 7_000, 11_000 }`; no errors, and the next space started costs the saved price.
  - `AChangedSupplyLineOrSlot_IsDrift`: each yields an error naming `vessel.facilities[i].space`.
  - `ASpaceThatCannotBe_IsRefused`, cases: fitted above price, `Preparing` with price 0, built but not `Ready`, `started` below the number of spaces `Preparing`.
- [ ] **Step 2:** Run the filter `WorldSaveTests`. Expected: the new tests fail.
- [ ] **Step 3: Implement.** Versions below 5 are refused before the chain; version 5 runs through it. `CheckDrift` resolves the material and the line ids. `CheckLayout` compares which facilities have a supply line, and which line, against `scenario.Unfinished`; it never compares prices. Correct the doc comments that call the chain unreachable.
- [ ] **Step 4:** Run `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`, then `dotnet test DimenshipGame.sln`. Expected: all pass, and `git diff --stat` shows only `.world.json` files among the checkpoints.
- [ ] **Step 5: Commit** `feat: a save carries each slot's space, and a version 5 save still loads`

### Task 5: The scenario

**Files:**
- Create: `dimenship/content/scenarios/unfinished_vessel.json`
- Modify: `src/Dimenship.Core/Content/Json/ContentFiles.cs` (`ScenarioFile`), `src/Dimenship.Core/Content/JsonContentSource.cs`, `dimenship/content/manifest.json`, `dimenship/content/catalog/schematics.json` (`synthesize_basic` input 6000 → 1500, and its notes)
- Test: `tests/Dimenship.Core.Tests/Content/UnfinishedLoaderTests.cs` (new), `ShippedScenarioTests.cs`, `Shipped.cs`

**Interfaces:**
- Consumes: `ScenarioUnfinished`, `BareSlot`.
- Produces: JSON fields `openingStock` (list of `{ storage, initial: [ { item, quantity } ] }`) and `unfinished` (`{ material, prices, linesLeftUnbuilt, slots: [ { facility, supplyLine, history } ] }`), both optional and both allowed beside `basedOn`; test helper `Shipped.Unfinished` (`Scenario`).

- [ ] **Step 1: Write the failing tests.** Loader tests each break one thing in a valid tree and assert the field named:
  - `OpeningStock_ReplacesAllOfTheBases`: a storage not listed opens empty.
  - Refused: a slot that is built at start; one with no construction unit; a supply line that does not run from the main hold to the slot's buffer; a price count different from the slot count; a price that is zero, not a whole number of units, or lower than the one before; a material the buffer does not accept; an unknown storage, facility, line or item; a slot listed twice; an empty history.
  - In `ShippedScenarioTests`: the scenario list is now `("default_vessel", "Free play")`, `("unfinished_vessel", "Unfinished vessel")`, `("campaign", "Campaign")`; `TheUnfinishedVessel_OpensAsTheSpecSays` asserts stock 2,400 Basic Metals and 18,000 Hydrogen and nothing else aboard, prices 6,000 / 10,000 / 16,000 / 24,000, a standing draw of 6,350, and exactly 10 built lines.
- [ ] **Step 2:** Run the filter `UnfinishedLoaderTests|ShippedScenarioTests`. Expected: FAIL.
- [ ] **Step 3: Implement and author.** Slots, supply lines and history lines are the spec's D6 table verbatim, in the order `reactor_b`, `factory_b`, `factory_c`, `dock_b`. `material` is `bulkhead`; `linesLeftUnbuilt` is `factory_link_ab`, `factory_link_bc`. The file carries a `notes` field saying that prices are first-pass and that an edit reaches new games only.
- [ ] **Step 4:** Run `dotnet test DimenshipGame.sln`. Expected: all pass. A test that listed every scenario may need the new one added; no test of Free play's behaviour may change.
- [ ] **Step 5: Commit** `feat: a scenario may open with bare slots and its own stock, and the unfinished vessel does`

### Task 6: What the shell reads

**Files:**
- Create: `src/Dimenship.Core/Presentation/SpacePreparation.cs`, `src/Dimenship.Core/Presentation/DrawnGraph.cs`
- Modify: `src/Dimenship.Core/Presentation/ConstructionProgress.cs` (`FindPlan`), `src/Dimenship.ShellModel/ComposerModel.cs:327`
- Test: `SpacePreparationViewTests.cs` and `DrawnGraphTests.cs` (both new) and `ConstructionProgressTests.cs` in `tests/Dimenship.Core.Tests/Presentation/`; `tests/Dimenship.ShellModel.Tests/ComposerModelTests.cs`

**Interfaces:**
- Consumes: `SpaceReading`, `WorldSnapshot.PreparationMaterial`.
- Produces:
  - `sealed record SpacePreparation(SpaceState State, ItemId Material, long Price, long Fitted, long InHold, PlanId? Plan, OrderGoal? Remainder)` with `static SpacePreparation? For(WorldSnapshot snapshot, ExecutorId slot, StorageId hold)`. Null when the vessel has no preparation. `Plan` is the newest active plan for the material ending at the slot's buffer. `Remainder` is the order for `Owed` into that buffer, or null when nothing is owed or the space is not `Preparing`.
  - `static class DrawnGraph` with `IReadOnlySet<ExecutorId> Lines(WorldSnapshot snapshot)` and `bool Clamp(ExecutorState dock)`. A line is drawn when neither end is the buffer of a facility whose space is not `Ready`, or when it is built and ends at the buffer of one that is `Preparing` (which is only ever its supply line). A clamp is drawn when its dock's space is `Ready`.

- [ ] **Step 1: Write the failing tests**, on `Shipped.Unfinished`:
  - `TheUnfinishedVessel_OpensWithTenLines`: eight plus Pad 1's two. After `PrepareSpace(reactor_b)` there are eleven, the new one `reactor_b_feed`.
  - `FreePlay_DrawsEveryLine`.
  - `APreparationCancelled_OffersTheRemainder`, and `WhileAPlanCoversIt_NoRemainderIsOffered`.
  - `AfterPreparation_TheSlotIsUnplanned_AndHasNoActivePlan`: `ConstructionProgress.For` reads `Unplanned` although the bulkhead plan ended at the same buffer. `FindPlan` skips plans whose goal is `PreparationMaterial`.
  - `AnUnreadySlot_IsNotOfferedByBuild`: the composer's `VisibleBuildTargets` holds only `dock_a`, and gains `reactor_b` when its space is ready.
- [ ] **Step 2:** Run `dotnet test DimenshipGame.sln`. Expected: does not compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4:** Run `dotnet test DimenshipGame.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `feat: the shell can ask what is drawn and what a space still needs`

### Task 7: Emergency synthesis

**Files:**
- Create: `src/Dimenship.Core/Presentation/EmergencySynthesis.cs`
- Test: `tests/Dimenship.Core.Tests/Presentation/EmergencySynthesisTests.cs`

**Interfaces:**
- Produces: `sealed record EmergencySynthesis(ItemAmount Takes, ItemAmount Makes, CommitPlan? Order, bool UnderWay)` with `static EmergencySynthesis? For(ContentCatalog catalog, Scenario scenario, WorldSnapshot snapshot, ExecutorId reactor)`.

It names no shipped id, so it finds its recipe by rule. The *mined* items are the yields of the catalog's mining sites. The synthesis is the first unlocked reactor schematic that uses no mined item and makes something another unlocked reactor schematic makes from one. The target is how much of that product the first mining site's bot costs (its recipe's input), which is ten runs, cut to what the hold's free Hydrogen covers.

The result is null unless the reactor is built, the hold has none of the mined items, and such a schematic exists. `Order` is null when the free Hydrogen is short of one run, a needed line is unbuilt, or one is already under way (any active plan that spawned a run of that schematic).

The order's tasks, in order: carry the input from hold to buffer, run the schematic, carry the product back. `Goal` is the product, `Destination` null.

- [ ] **Step 1: Write the failing tests** on `Shipped.Unfinished`:
  - `TheOpeningHold_OffersOneMinersWorth`: takes 15,000 Hydrogen, makes 2,000 Basic Metals.
  - `MisspentMetals_AreRecovered_ThroughTheButtonAlone`: spend all 2,400 by ordering components, commit the order whenever one is offered, and reach a built Pad 1 and a free miner with no task queued by hand.
  - `PressedTwice_OrdersOnce`; `ShortOfOneRun_OffersNoOrder` at 1,499 Hydrogen; `WithMatterMixAboard_ThereIsNoButton`; `AnUnbuiltReactor_HasNoButton`.
  - `AMinerCanBeRemade_FromTheExtractorAlone`: with the hold emptied, 15,000 Hydrogen is in it within 3,800 ticks.
- [ ] **Step 2:** Run the filter `EmergencySynthesisTests`. Expected: does not compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4:** Run `dotnet test tests/Dimenship.Core.Tests`. Expected: all pass.
- [ ] **Step 5: Commit** `feat: a vessel with no matter mix can synthesize a miner's metals`

### Task 8: The harness plays the unfinished vessel

**Files:**
- Create: `tools/Dimenship.Replay/UnfinishedPlay.cs`; `tools/Dimenship.Replay/scripts/unfinished/first-{reactor_b,factory_b,factory_c,dock_b}.json`
- Modify: `ReplayScript.cs`, `Replay.cs`, `ReplayReport.cs`, `Controllers.cs` (`ControllerContext`, `Policies`), all in `tools/Dimenship.Replay/`; `tools/replay-diff.sh`
- Test: `tests/Dimenship.Replay.Tests/UnfinishedPlayTests.cs` (new)

**Interfaces:**
- Consumes: `SpacePreparation`, `ConstructionOrder`, `RecipeOrder`, `PadCargo`, `PadMissions`, `EmergencySynthesis`.
- Produces: optional script field `buildOrder` (facility ids, each a bare slot of the scenario, no repeats) as `ReplayScript.BuildOrder`; `ControllerContext.Catalog`, `.Scenario`, `.BuildOrder`; `sealed class UnfinishedPlay(string name, long restTicks) : IController`; policies `attentive` (rest 0) and `relaxed` (rest 600), appended to `Policies.Names`; `ReplayResult.Built` (`IReadOnlyList<(ExecutorId Facility, long? Tick)>`); switch `tools/replay-diff.sh --ignore-hash`.

The spec asks that the harness can prepare, build, launch, unload and synthesize. Those moves are the policy's, not new scripted commands, because "as soon as the craft is unloaded" is not a tick an author can write down.

With no `buildOrder` the policy decides nothing. Otherwise, each tick, it does what applies, in this order, through `Execute` and `Order` only:
1. Pad 1 (the first mission dock) unbuilt with no active build: order it.
2. No miner anywhere, and the hold has no Matter Mix or free metals for one: commit `EmergencySynthesis`.
3. Fewer miners than wanted, none being made: order one. Wanted is 1 until the hold has 10 units of free Matter Mix, then 2 for good.
4. A delivered mission's cargo in the pad's hold: unload it.
5. Pad idle, and its hold empty for `restTicks` since it emptied: launch to the mining site with `min(2, free miners)`.
6. The first facility in `buildOrder` not yet built: `PrepareSpace` if bare, its `Remainder` if one is offered, its `ConstructionOrder` if ready with no active plan.

- [ ] **Step 1: Write the failing tests**
  - `EverySlot_CanBeFirst_AndAllFourAreFinished` (four scripts × two policies): every `Built` tick is non-null and the first in `buildOrder` is the earliest of the four.
  - `OneBuildOrder_RunTwice_GivesByteIdenticalReports` for `first-reactor_b.json` under `attentive`.
  - `ABuildOrder_NamingSomethingElse_IsAParseError`: an unknown id, `dock_a`, a repeat.
  - `AScriptWithNoBuildOrder_ReportsNoFacilitiesSection`.
- [ ] **Step 2:** Run `dotnet test tests/Dimenship.Replay.Tests`. Expected: the new tests fail.
- [ ] **Step 3: Implement.** Each script's `buildOrder` is its first choice, then the rest in the spec's table order; `demands` is `[]` and `endTick` is 100000. The report gains a `Facilities finished` table only when a build order was given. `--ignore-hash` drops the `Final state SHA-256` line from both reports before comparing.
- [ ] **Step 4:** Run `dotnet test tests/Dimenship.Replay.Tests`, then `tools/replay-diff.sh --base-content --ignore-hash master`. Expected: all pass, and `48 identical, 0 differ, 0 failed`. It must be `--base-content`, because master's loader refuses the new scenario fields.
- [ ] **Step 5: Commit** `feat: the replay harness can play the unfinished vessel through`

### Task 9: The graph draws what exists

**Files:**
- Modify: `dimenship/scripts/ui/focus/BaseGraphFocus.cs` (`BuildEdges`, `Clamps`, `Activate`), `ExecutorCard.cs`, `NodeCard.cs`, `dimenship/scripts/ui/missions/MissionMonitorPanel.cs`, `src/Dimenship.ShellModel/Missions/MissionMonitorModel.cs`, `src/Dimenship.ShellModel/Launch/LaunchPadChoice.cs`
- Test: `tests/Dimenship.ShellModel.Tests/MissionMonitorModelTests.cs`, `LaunchPadChoiceTests.cs`

**Interfaces:**
- Consumes: `DrawnGraph`, `SpaceReading`.
- Produces: `static IReadOnlyList<ExecutorId> MissionMonitorModel.ReadyPads(IReadOnlyList<ExecutorId> pads, WorldSnapshot snapshot)`; `NodeCard.SetBare(bool bare)`.

- [ ] **Step 1: Write the failing tests** `APadWithNoSpace_HasNoFeed_UntilItsSpaceIsReady`, and `GoToLaunchPad_NeverChoosesABarePad` (given only a bare pad, the answer is null).
- [ ] **Step 2:** Run `dotnet test tests/Dimenship.ShellModel.Tests`. Expected: FAIL.
- [ ] **Step 3: Implement.**
  - Routing is still asked for every line and clamp, so `GraphRouting`'s input is the same at every stage. `DrawnGraph` filters only when the `GraphCanvas.Edge` is made, which also removes the hit area.
  - An opposing pair with one drawn half becomes a one-way edge. When the drawn half is the pair's second line, its polyline is the pair's reversed.
  - `SetBare(true)` hides the card's body, badge and dashed outline and leaves a `BgSlot` plate with a hairline in an existing palette colour, still selectable with the halo.
  - A `Preparing` card shows its name, and `PREPARING 4/6` on its detail line, with fitted counted in whole units rounded down. It keeps the dashed unbuilt outline.
  - Double-clicking a bare slot only selects it. Double-clicking a preparing one opens its active plan, if any.
- [ ] **Step 4:** Run `dotnet test DimenshipGame.sln` and `dotnet build dimenship/Dimenship.csproj`. Expected: all pass, no warnings added.
- [ ] **Step 5: Commit** `feat: bare hull is a quiet plate, and a line is drawn once it exists`

### Task 10: The inspector prepares, orders and synthesizes

**Files:**
- Create: `dimenship/scripts/ui/panels/FacilityInspectorPanel.Space.cs` and its `.uid` (written by the editor, never by hand)
- Modify: `FacilityInspectorPanel.cs` (`Executor`), `dimenship/scripts/ui/Labels.cs`

**Interfaces:**
- Consumes: `SpacePreparation`, `EmergencySynthesis`, `PrepareSpace`, `ConfirmGate`, `ShellContext.ComposeDraft`, `ShellActions.PlanApproved` and `.Execute`. The history line is `BareSlot.History`, from `ShellLaunch.Scenario ?? ShellContent.DefaultVessel`.

- [ ] **Step 1: Implement the bare slot.** Rows: `STATUS` `BARE HULL`, `PURPOSE`, `HISTORY`, `PRICE` `6 BULKHEADS`, `IN STORAGE`. Button `PREPARE SPACE · 6 BULKHEADS`, then `CONFIRM PREPARE`. The second press executes `PrepareSpace`; if accepted, it composes the `Remainder` through `ComposeDraft` with no slot and approves it. Any other selection disarms. A refusal shows in the existing feedback label.
- [ ] **Step 2: Implement the preparing slot.** `STATUS` `PREPARING`, `FITTED` `4 / 6` with its meter, then `VIEW PLAN` while `Plan` is set, else `ORDER BULKHEADS`. Neither needs a second press. A ready slot falls through to today's BUILD, unchanged.
- [ ] **Step 3: Implement the reactor's button** `EMERGENCY SYNTHESIS`, with a row reading `15 HYDROGEN → 2 BASIC METALS`. It is hidden when `For` is null, disabled when `Order` is null, and reads `SYNTHESIZING` while `UnderWay`.
- [ ] **Step 4:** Run `dotnet build dimenship/Dimenship.csproj`. Expected: builds with no added warnings.
- [ ] **Step 5: See it run.** Start *Unfinished vessel* and take a screenshot at each stage: opening, inspector on a bare slot, preparing, ready, built, and Reactor Alpha with EMERGENCY SYNTHESIS. Compare the opening and ready shots: no card or line that is in both has moved, and the opening has no crossings. Start Free play once and check it looks as it did.
- [ ] **Step 6: Commit** `feat: the inspector prepares a space, and orders what is left`

### Task 11: Measure, document, hand over

**Files:**
- Create: `docs/reviews/2026-12-16-unfinished-vessel-first-choices.md`
- Modify: the nested `CLAUDE.md` files of `src/Dimenship.Core`, `dimenship/content`, `dimenship/scripts/ui`, `dimenship/scripts/ui/focus`, `src/Dimenship.ShellModel` and `tools/Dimenship.Replay`; the root `CLAUDE.md` (save version 6, the harness commands); the Status lines of this plan and the spec (Built)

- [ ] **Step 1:** Run the four scripts under `attentive` and `relaxed`, and put the tick each facility finished into one table. State whether any first choice finishes all four sooner under both, and by how much. Recommend prices; change none.
- [ ] **Step 2:** Update the notes where they are now wrong: saves are version 5, only Free play has a button, the fields allowed beside `basedOn`, every unbuilt slot and line is drawn.
- [ ] **Step 3:** Run `dotnet test DimenshipGame.sln`; then export with `tools/export-demo.sh` and run `build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`. Expected: all suites pass, fourteen `ok` lines, exit 0.
- [ ] **Step 4: Commit** `docs: the unfinished vessel is built, and its first choices are measured`
- [ ] **Step 5:** Give the owner the table and ask them to play the opening. Prices are final only when they say so.
