# Kilogram Economy Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built, except Task 4 (deferred to the simpler room rules)

**Goal:** Put the economy of `docs/Dimenship Balance.md` into the game: kilogram prices, an opening stock that one pad and one miner nearly empty, and a hydrogen path the planner can order. Orders that give their material back when cancelled (Task 4) wait for the simpler room rules.

**Architecture:** The kernel gains two rules, each testable on today's content: a cancelled or amended order queues transfers that carry its unused material home, and the planner picks among an item's recipes by what the hold can pay for. Items gain a display unit that one formatter reads. The new numbers then land in one commit with the tests, replay scripts and demo checkpoints that depend on them.

**Tech Stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1 (`dimenship/`), JSON content under `dimenship/content/`.

**Spec:** `docs/superpowers/specs/2026-12-16-kilogram-economy-design.md`. Prices: `docs/Dimenship Balance.md`. Read both. Where this plan says "Decision N", it means the spec's.

## Why

A spike in a throwaway copy of the repository tried the two kernel rules before this plan was written:

- With both rules and **today's** content, every existing test passed (Core 741, ShellModel 403, Replay 56). Tasks 3 and 4 should therefore need no change to an existing test.
- On the new content, a 10,000 kg factory order was cancelled at every 7th tick from 0 to 900, with and without a miner aboard, with and without an amend first, and saved and loaded on the way home. Every kilogram came back, in at most 133 ticks, and no claim was left.
- The hydrogen rescue took 4,600 ticks (76.7 game minutes) from one order.
- Every replay script finished every demand at changeovers of 60 and 120, on the stock and quantities in Task 6.

Not tried: anything in the Godot project, and the display unit.

**The spike ran on `478e9d8`.** Master has since gained the unfinished vessel and the co-input room rules (`a9a3852`), and the owner decided on 2026-12-16 (the spec's revision section):

- A bulkhead is about 820 kg (800 kg of Hardened Blank and 4 components), so the unfinished vessel's slot prices of 6, 10, 16 and 24 bulkheads stay (Task 6).
- The planner fallback replaces EMERGENCY SYNTHESIS, which Task 3 removes.
- Task 4 waits for the simpler room rules, and is not built by this plan.

The spike's results for Tasks 3 and 6 were taken before the co-input room rules, so their "no existing test changes" and "every script finishes" are expectations to check, not facts. A difference is reported, not fixed by moving a price.

## Global Constraints

- `Dimenship.Core` references neither Godot nor `Dimenship.Shell`, and holds no `float`, `double` or `decimal`.
- 1 kg and 1 piece are each 1,000 milli-units. `Units.MilliPerUnit` does not change.
- Saves stay **version 6** (the unfinished vessel's). No save field is added.
- Every command validates before it mutates. A refusal changes nothing.
- Enums are appended to, never inserted into. Declaration order is the determinism contract.
- The planner's supply stays the main hold's free stock and nothing else.
- The kernel never uses an item's `unit` in a calculation.
- Screen text is `300 kg`, `0.25 kg`, `8,000 kg`, `×1`. Never tonnes. Power readings keep `Units.Format*`.
- `craftBays` stays 2. No energy, effort, route length, trip timing, demo beat, 440-tick lag or rehearsal target changes.
- New public types carry the house's XML comment: why the thing exists and what breaks without it.
- Commit straight to `master`, conventional prefix, lowercase declarative subject, prose body.

## Review Focus

Inputs the spec implies and does not name, most likely first. Each has a test in the task shown.

1. **A draft left open while the hold changes.** It must switch recipe without duplicate rows, and a row the player locked must not move. (Task 3)
2. **The unfinished vessel before its first miner.** A miner ordered with no metal and no Matter Mix plans on hydrogen and finishes by itself; ordering bulkheads before Pad 1 plans on what the hold covers and never strands Pad 1's metal behind Matter Mix that cannot come. (Task 3)
3. **A slot prepared at the new bulkhead weight.** The fourth price, 24 bulkheads, arrives through a slot buffer that holds 25, and its supply line never freezes. (Task 6)
4. **A game saved before the content change.** A version 6 save of the unfinished vessel keeps the prices it began with and loads without drift. (Task 6)

Task 4's own review focus (a held order, an amend to what the hold covers, an overfull bot amend, a save on the way home) moves with it.

---

### Task 1: Items say what they are measured in

**Files:**
- Create: `src/Dimenship.Core/Presentation/ItemQuantity.cs`
- Modify: `src/Dimenship.Core/Content/Archetypes.cs`, `Content/Json/ContentFiles.cs` (the item DTO), `Content/JsonContentSource.cs` (the item loader), `Presentation/WaitCause.cs`, `Presentation/FacilityQueue.cs`, `Simulation/SimulationEngine.Expeditions.cs` (the launch refusal), `Simulation/SimulationEngine.Space.cs` (the two surplus-bulkhead refusals), `src/Dimenship.ShellModel/Missions/EventNews.cs`. Line numbers moved with master; find each by `grep -n "Units.Format"`.
- Modify: `dimenship/content/catalog/items.json`, `dimenship/content/CLAUDE.md`
- Test: `tests/Dimenship.Core.Tests/Presentation/ItemQuantityTests.cs` (create), `Content/ContentTree.cs`, `Content/WorkpieceLoaderTests.cs`, `Content/HangarLoaderTests.cs`, `WorldBuilder.cs:67`, `Simulation/ExpeditionTests.cs:699`

**Interfaces:**
- Produces: `enum ItemUnit { Kilogram, Count }`; `ItemDefinition(ItemId Id, string Label, long HoldCapacity, ItemUnit Unit, bool Workpiece = false, bool Bot = false)`
- Produces: `static class ItemQuantity` with `string Format(ItemDefinition item, long milliUnits)` and `string Short(ItemDefinition item, long milliUnits)`
- Changes: `WaitCause.For(WorldSnapshot snapshot, ContentCatalog catalog, TaskId id)`; `FacilityQueue`'s entry point takes the catalog if it does not already

- [ ] **Step 1: Write the failing formatter tests**

| Call | Kilogram item | Count item |
|---|---|---|
| `Format(300_000)` | `300 kg` | `×300` |
| `Format(8_000_000)` | `8,000 kg` | `×8,000` |
| `Format(250)` | `0.25 kg` | `×0.25` |
| `Format(0)` | `0 kg` | `×0` |
| `Format(-300_000)` | `-300 kg` | `-×300` |
| `Short(6_199_600)` | `6,199 kg` | `×6,199` |
| `Short(250)` | `0.25 kg` | `×0.25` |

Test names: `Format_WritesTheItemsOwnUnit_WithoutTrailingZeros`, `Short_DropsTheFraction_OnceThereIsAWholeUnit`. Run one case under a `de-DE` current culture: the separators must not change.

- [ ] **Step 2: Write the failing loader tests**, in the existing loader-test style (copy the tree, break one thing): `AnItemWithNoUnit_IsReported_NotDefaulted` expects an error at `items[0].unit`; `AnItemWithAnUnknownUnit_IsReported` gives `"t"` and expects the message to name `"kg"` and `"count"`.

- [ ] **Step 3: Run them**

Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~ItemQuantity|FullyQualifiedName~Unit_Is"`
Expected: does not compile, `ItemQuantity` is missing.

- [ ] **Step 4: Implement.** `Format` is integer arithmetic and `CultureInfo.InvariantCulture`. `Short` truncates toward zero when the magnitude is at least one whole unit, and is `Format` otherwise. The loader accepts exactly `"kg"` and `"count"`. In `items.json`, `"kg"` for `matter_mix`, `hydrogen`, `basic_metals`, `technical_materials`, `plate_blank`, `hardened_blank`; `"count"` for every other item. Test trees and `WorldBuilder` use kilograms, except bots and construction units.

- [ ] **Step 5: Move the kernel's and `EventNews`' own sentences onto it.** `WaitCause`, the launch refusal and the surplus-bulkhead refusals use `Format`; `EventNews` uses `Short`. The refusal then reads `'hangar' has ×1 bot free to send; the site needs ×2.`; update `ExpeditionTests.cs:699` and any `EventNews` test to the new text.

- [ ] **Step 6: Note `unit` beside `workpiece` and `bot` in `dimenship/content/CLAUDE.md`,** then run `dotnet test tests/Dimenship.Core.Tests && dotnet test tests/Dimenship.ShellModel.Tests && dotnet test tests/Dimenship.Replay.Tests`. Expected: all pass.

- [ ] **Step 7: Commit** `feat: every item says whether it is weighed or counted`

---

### Task 2: The shell shows kilograms and counts

**Files:**
- Modify: `dimenship/scripts/ui/Labels.cs` and the sites below
- Modify: `dimenship/scripts/ui/CLAUDE.md`

**Interfaces:**
- Consumes: `ItemQuantity.Format` / `Short`, `ItemDefinition.Unit`
- Produces: `Labels.Quantity(ItemId item, long milliUnits)` and `Labels.ShortQuantity(ItemId item, long milliUnits)`, which look the item up in `ShellContent.Catalog` and fall back to `Units.FormatCompact` for an unknown id

- [ ] **Step 1: Add the two `Labels` methods.**

- [ ] **Step 2: Replace `Units.Format*` at every item quantity.** The line numbers below are from `478e9d8` and have moved; `grep -n "Units.Format" <file>` finds each. Master added three sites: `Labels.Pieces` (the `6 BULKHEADS` reading, which becomes `Labels.Quantity` plus the label), and the preparation rows in `panels/FacilityInspectorPanel.Space.cs` and the `PREPARING 4/6` readings in `focus/ExecutorCard.cs` / `focus/NodeCard.cs` if they format a quantity. The synthesis rows in `FacilityInspectorPanel.Space.cs` go in Task 3, not here.

| File (`dimenship/scripts/ui/`) | Lines today | Use |
|---|---|---|
| `focus/loadouts/CostBox.cs` | 85, 88, 96 | `Quantity` |
| `focus/loadouts/LoadoutStrip.cs` | 251, 252 | `Quantity`; a rise keeps its leading `+` |
| `focus/operations/OperationsFocus.cs` | 779, 896, 911, 912, 1062, 1159 | `Quantity` |
| `focus/operations/OperationsFocus.PlanEditor.cs` | 526, 827 | `Quantity` |
| `focus/StorageCard.cs` | 160-169 | `ShortQuantity`; its own `×` for bots goes |
| `launch/LaunchHoloscreen.cs` | 675, 881 | `ShortQuantity` |
| `missions/MissionFeedView.cs` | 348 | `ShortQuantity` |
| `panels/FacilityInspectorPanel.cs` | 291, 401, 465, 523, 524, 578, 664, 667, 696, 725, 758, 788, 794 | `Quantity` |

Where a count is followed by the item's label, keep the order `×1 EXTRACTION BOT`.

- [ ] **Step 3: Settle the transport line's three mixed readings** in `FacilityInspectorPanel`. A line can carry two items with different units, so a total has no unit. With exactly one item aboard, `IN FLIGHT`, `LOADED` and `DELIVERED` use that item's unit. Otherwise `IN FLIGHT` shows `Units.FormatPermille(line.CargoFillPermille)`, `LOADED` and `DELIVERED` show `Units.FormatCompact` with no unit, and line 466 reads `{n} ITEMS`.

- [ ] **Step 4: Put the unit on the four quantity boxes** (`OperationsFocus.cs:579`, `PlanControls.cs:98`, `PlanEditor.cs:129`, `PlanEditor.cs:572`): `Suffix = "kg"` for a weighed item and `""` for a counted one, set again when the chosen item changes. Step and limits stay.

- [ ] **Step 5: Leave these alone:** power readings (`PowerCard`, `EnergyBudgetPanel`, every `MW`), `EventLogPanel.Data` (the engineer's raw `key=value` view, whose values are mostly ids), and the replay report.

- [ ] **Step 6: Verify.** `dotnet build DimenshipGame.sln` gives 0 errors. `grep -rnE "Units\.Format(Compact)?\(" dimenship/scripts` lists only the exceptions in Steps 3 and 5. Run the game and look at the storage card, the inspector on a storage and on a line, Operations with a draft open, Loadouts and the launch screen. If Godot is not available, say so in the report.

- [ ] **Step 7: Note the rule in `dimenship/scripts/ui/CLAUDE.md`** (an item's quantity goes through `Labels.Quantity`, never `Units.Format`), and commit `feat: the shell reads material in kilograms and built things in pieces`

---

### Task 3: The planner picks a recipe the hold can pay for

**Files:**
- Modify: `src/Dimenship.Core/Planning/IWorldView.cs`, `Simulation/EngineWorldView.cs` (both views), `Simulation/SimulationEngine.cs` (the engine's own view), `Planning/Draft/PlanDraftEditor.cs` (`Require` and the expansion)
- Delete: `src/Dimenship.Core/Presentation/EmergencySynthesis.cs`, `tests/Dimenship.Core.Tests/Presentation/EmergencySynthesisTests.cs`
- Modify: `dimenship/scripts/ui/panels/FacilityInspectorPanel.Space.cs` (the `Synthesis` row), `tools/Dimenship.Replay/UnfinishedPlay.cs` (the `Synthesize` step), `tests/Dimenship.Core.Tests/Content/ShippedScenarioTests.cs` (`EmergencySynthesis_TakesOneAndAHalfHydrogenARun_…`)
- Modify: `src/Dimenship.Core/CLAUDE.md`, `dimenship/scripts/ui/CLAUDE.md`, `tools/Dimenship.Replay/CLAUDE.md`, `docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md` Decision 7
- Test: `tests/Dimenship.Core.Tests/Planning/RecipeChoiceTests.cs` (create), `Simulation/EngineWorldViewTests.cs`, `tests/Dimenship.Replay.Tests/UnfinishedPlayTests.cs`

**Interfaces:**
- Produces: `bool IWorldView.CanMine { get; }`
- Produces: `private SchematicDefinition ChooseRecipe(IReadOnlyList<SchematicDefinition> candidates, long deficit)` in `PlanDraftEditor.Expansion`

- [ ] **Step 1: Write the failing `CanMine` tests** in `EngineWorldViewTests`. A miner is a bot item some stratum with a yield `requires`. `CanMine` is true with a miner in a hangar, in a factory buffer, on a belt, in the manifest of a mission under way, or as the output of an unfinished production task; false with none of these; and false with only a bot that no yielding site takes.

- [ ] **Step 2: Write the failing recipe tests** on a `WorldBuilder` vessel: `metal` made by `separate` (250 rock to 50, declared first) and by `synthesize` (100 gas to 20), and a passive source set up for `gas`.

| Test | World | Expected schematic |
|---|---|---|
| `TheFirstRecipeTheHoldCovers_IsChosen` | rock and gas both cover | `separate` |
| `ALaterRecipe_IsChosen_WhenOnlyItIsCovered` | rock short by 1, gas covers | `synthesize` |
| `CoverIsForTheWholeShortfall_NotForOneRun` | rock for one run of two, miner aboard | `separate` |
| `WithNothingCovered_AndNoMiner_ThePassiveSourcesRecipe_IsChosen` | empty hold | `synthesize`, with a gas leg for the full need |
| `WithNothingCovered_AndAMiner_TheFirstRecipe_IsChosen` | empty hold, miner aboard | `separate` |
| `StockSpentByAnEarlierRow_IsNotCountedTwice` | one draft needs metal twice, rock covers one need only | first `separate`, second `synthesize` |
| `ADraftRefreshedAfterTheHoldChanged_ChoosesAgain_WithNoRowTwice` | create on an empty hold, add rock, `WorldRefresh` | `separate`; step keys unique |
| `ALockedRow_KeepsItsRecipe_OnRefresh` | as above with `SetLock` on the row | `synthesize` |
| `ACommittedOrder_NeverChangesItsRecipe` | commit on an empty hold, then add rock and advance | tasks unchanged |

Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~RecipeChoice|FullyQualifiedName~CanMine"`. Expected: does not compile, `CanMine` is missing.

- [ ] **Step 3: Implement the choice.** One candidate returns at once, so a single-recipe item plans as before. Then, in declaration order: the first whose every input is covered for `CeilDiv(deficit, output)` runs by **what this draft has left** (`_budget` where the item is in it, otherwise `InHold`); then, if `!CanMine`, the first whose every input is the output of a schematic in the `Setups` of a facility with `Commandable == false`; then `candidates[0]`.

- [ ] **Step 4: Let an open draft choose again.** In `Require`, a preserved production row with neither lock and with a shortfall takes the fresh path when `ChooseRecipe` names another schematic than its own. A row with the quantity or the facility locked keeps its recipe. Its step id is reused, because `Mint` looks the key up.

- [ ] **Step 5: Remove EMERGENCY SYNTHESIS.** Delete the projection and its tests, the inspector's `Synthesis` row, and `UnfinishedPlay.Synthesize`: the policy's `MakeMiners` already orders a miner, and with no miner and no Matter Mix that order now plans on hydrogen. Replace `EmergencySynthesis_TakesOneAndAHalfHydrogenARun_…` with `TheUnfinishedVessel_WithNoMetalAndNoMiner_AMinerOrder_PlansOnHydrogen`: on `Shipped.Unfinished`, spend the opening metals on something else, order one extraction bot, and assert the draft names `synthesize_basic` and the bot reaches the hangar. Add `UnfinishedPlayTests.AVesselThatMisspentItsMetals_StillGetsAMiner` if the existing misspent-metals test pressed the button. Rewrite the notes that describe the button in the three `CLAUDE.md` files, and mark the unfinished vessel spec's Decision 7 button paragraph superseded by this plan's spec.

- [ ] **Step 6: Run** the three suites as in Task 1 Step 6. Expected: all pass. Tests on the default vessel should not change (the spike's result); unfinished-vessel tests may, because before the first miner its hydrogen now pays for orders short of metal. Report each one that moves and why, before changing it.

- [ ] **Step 7: Add the rule to the planner notes in `src/Dimenship.Core/CLAUDE.md`** and commit `feat: the planner falls back to a recipe the hold can pay for, and the synthesis button goes`

---

### Task 4: A cancelled order sends its material home (deferred)

**Not built by this plan.** The owner chose, on 2026-12-16, to build it after the simpler room rules that follow the co-input change (`docs/reviews/2026-12-16-known-issues.md`). The co-input change rewrote `SimulationEngine.Claims.cs`, `StorageMath` and the transport phase, so this task's line references and the spike's result are from `478e9d8` and must be tried again on the rules then in force. It may also close known issues 3 and 4 (an amend or a lone order leaving material stranded). Its tests, including the cancel-at-any-tick balance test that was in Task 6, go with it. The later tasks below do not depend on it.

**Files:**
- Create: `src/Dimenship.Core/Simulation/SimulationEngine.Returns.cs`
- Modify: `Simulation/SimulationEngine.PlanCommands.cs:69-200`, `Simulation/SimulationEngine.Claims.cs:38`, `State/Save/WorldSave.cs:1288`, `src/Dimenship.Core/CLAUDE.md`
- Modify: `docs/superpowers/specs/2026-09-24-demand-objectives-and-material-claims-design.md`, Decision 7
- Test: `tests/Dimenship.Core.Tests/Production/CancelReturnsTests.cs` (create)

**Interfaces:**
- Consumes: `ClaimMath.Need` / `Inbound`, `LineChoice.Best`, `PlanRegistry.Append`, `Queue(TaskScript, ExecutorId)`
- Produces: `private void BringHome(CommittedPlan plan)`; `private void TrimHoldings(CommittedPlan plan)` (the trimming loop `Amend` already has, extracted)

**The rule.** After the cut, for each facility's buffer in declaration order and each item in catalog order:

```
surplus = held(plan, buffer, item) + inbound(plan, buffer, item) − need(plan, buffer, item)
```

If it is positive, queue one transfer of `surplus` from the buffer to the item's home, and append it to the plan. `inbound` already counts cargo on a belt and the output of the run in progress, so one leg queued at the cancel covers material that lands later, and nothing has to be recognised when it lands. The leg raises the plan's own need, so the plan keeps holding that stock until it loads and no other order can take it.

- **Home** is the main hold, or the plan's `Destination` for a bot.
- **Skipped:** the buffer that is the plan's own `Destination` (a pad's goods, and a construction unit on its way to its slot); an item its home does not accept (a workpiece); a buffer with no line home.
- The line is `LineChoice.Best` over `_view.TransportLines`, counting the legs already placed.

- [ ] **Step 1: Write the failing tests** on the vessel of `PlanCommandTests` (copy its builder; hold, refinery, buffer, feed, return), checking `ClaimInvariantViolations()` is empty after every tick:

```csharp
[Test] public void Cancel_AtAnyTick_SendsEveryUnusedUnitHome()          // ticks 0..40: Available(Hold, Ore) + 10 * Available(Hold, Alloy) == 60, the buffer empty, no claim left
[Test] public void Cancel_KeepsTheRunUnderWay_AndItsProductGoesToTheHold()
[Test] public void Cancel_OfAHeldOrder_StillSendsItsMaterialHome()
[Test] public void Cancel_LeavesAnotherOrdersStockInTheBuffer()
[Test] public void Amend_Down_SendsTheSurplusHome()
[Test] public void Amend_ToWhatTheHoldAlreadyCovers_StillSendsTheMaterialHome_AndCompletes()
[Test] public void Amend_OfABotOrder_IsRefused_WhenTheBotUnderWayAndTheNewGoalDoNotBothFitTheHangar()  // PlanApprovalRefused, DraftIssueKind.HangarFull, nothing changed
[Test] public void ASaveMadeOnTheWayHome_Loads_AndTheMaterialLands()
[Test] public void ACancelledBulkheadOrder_LeavesItsBlanksInTheBuffer()         // shipped vessel
[Test] public void ACancelledBuild_StillDeliversAUnitAlreadyOnItsWay_AndBuilds() // shipped vessel
```

Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~CancelReturns"`. Expected: FAIL, material left in the buffer.

- [ ] **Step 2: Implement `BringHome` and `TrimHoldings`.** `Cancel` becomes: mark `Abandoned`, `CutBack`, `Held = false`, `BringHome`, `FinishCutShort`, `TrimHoldings`. `Amend` calls `BringHome` after `Append` and **before** `FinishCutShort`: a plan with no new work completes inside `FinishCutShort`, and its holdings are released there.

- [ ] **Step 3: Let a cancelled plan hold what it is returning.** `AllocateArrival` accepts an owner in any state (a plan with no live task needs nothing, so it still holds nothing). `CheckClaims` in `WorldSave` refuses only a `Complete` plan's claim; its check of held against need stays.

- [ ] **Step 4: Refuse the overfull bot amend.** After the approval and before `ApplyCuts`: for a bot goal, count the plan's bots held outside the hangar plus the output of its runs in progress. If that is above zero and `afterCut.HangarHasRoom(destination, goal + those)` is false, return a `PlanApprovalRefused` with `HangarFull`.

- [ ] **Step 5: Run** the three suites. Expected: all pass, with no existing test changed.

- [ ] **Step 6: Update the notes.** In `src/Dimenship.Core/CLAUDE.md`, the cancel and amend gotchas gain the rule and why the order of calls matters. In the October spec's Decision 7, mark the sentences saying a cancel leaves material "in a buffer" as superseded by this design.

- [ ] **Step 7: Commit** `feat: a cancelled order sends its unused material back to the hold`

---

### Task 5: A replay script can bring its own stock

**Files:**
- Modify: `src/Dimenship.Core/Content/Scenario.cs`, `tools/Dimenship.Replay/ReplayScript.cs`, `tools/Dimenship.Replay/Replay.cs:152`, `tools/Dimenship.Replay/CLAUDE.md`
- Modify: `tests/Dimenship.Core.Tests/Content/Shipped.cs`
- Test: `tests/Dimenship.Replay.Tests/ReplayTests.cs`

**Interfaces:**
- Produces: `Scenario Scenario.WithHoldStock(IReadOnlyList<ItemAmount> stock)`, a copy whose `Hold` storage has `stock` as its `Initial`
- Produces: `ReplayScript.Stock`, an `IReadOnlyList<ItemAmount>?`, null when the script has no `stock`, the record's last parameter after master's `BuildOrder`. The loader's `openingStock` (scenario JSON) already replaces a base's stock; `WithHoldStock` is the code-level copy a script needs, and may share its helper.
- Produces: `Shipped.StockedVessel` (a `Scenario`) and `Shipped.StockedEngine()`, the default vessel with 100,000 kg of matter mix and 40,000 kg of basic metals

- [ ] **Step 1: Write the failing tests:** `AScriptsStock_ReplacesTheHoldsOpeningStock` (an item the list leaves out starts at 0); `AScriptWithNoStock_RunsOnTheScenariosOwn`; `ABadStockEntry_IsReportedByPath`, one case each for an unknown item, a missing or non-positive quantity, an item named twice, and a workpiece or bot (paths `stock[0].item`, `stock[0].quantity`). Run `dotnet test tests/Dimenship.Replay.Tests --filter "FullyQualifiedName~Stock"`; expected: does not compile.

- [ ] **Step 2: Implement.** Quantities are milli-units, as in the rest of a script. `Replay.Run` applies the stock before `SimulationEngine.NewGame`.

- [ ] **Step 3: Run** Core and Replay suites. Expected: pass. Then `tools/replay-diff.sh HEAD`; expected: all identical.

- [ ] **Step 4: Commit** `feat: a replay script can bring its own opening stock`

---

### Task 6: The new prices

One commit: content, tests, scripts and checkpoints cannot pass apart.

**Files:**
- Modify: `dimenship/content/manifest.json`, `catalog/{items,schematics,storages,facilities,transports,strata}.json`, `scenarios/default_vessel.json`, `scenarios/unfinished_vessel.json` (its `openingStock` and `notes`; the `prices` stay 6,000 / 10,000 / 16,000 / 24,000)
- Modify: every file in `tools/Dimenship.Replay/scripts/`, `dimenship/scripts/ui/focus/loadouts/LoadoutCatalog.cs`, `dimenship/demo/checkpoints/`
- Modify: `docs/Dimenship Balance.md`
- Test: `tests/Dimenship.Core.Tests/Content/ShippedBalanceTests.cs` (create), and the tests listed in Step 5

**Interfaces:**
- Consumes: everything Tasks 1 to 5 produce

- [ ] **Step 1: Write the failing balance tests** on `Shipped.Engine()`, the real opening. "Finished" means the item is in the hangar, or the pad is `Built`.

```csharp
[Test] public void TheOpeningStock_PaysForOnePadAndOneMiner_AndNotForAnEvidenceBot()
    // pad then miner finish; hold then has 0 metal and 1,000 kg of rock; an evidence bot ordered next is not made in 3,600 ticks
[Test] public void OneRiftTrip_PaysForTheEvidenceBot_AndNotForASecond()
    // launch, land, Unload, order two evidence bots one after the other: the first is made, the second is not in 3,600 ticks
[Test] public void TheUnfinishedOpening_PaysForOnePadAndOneMiner_AndNothingElse()
    // Shipped.Unfinished: pad then miner finish; the hold then has 0 metal, 0 rock and 1,500 kg of hydrogen or more
[Test] public void AFirstSpace_CostsAboutThreeRiftTrips()
    // the first price's bulkheads, priced by their recipes back to Matter Mix, over one Rift yield: between 2.5 and 3.5
[Test] public void WithAPadAndNothingElse_OneOrder_MakesAMiner_In75To90GameMinutes()
    // build the pad, clear the hold, order one extraction bot: in the hangar after 4,500 to 5,400 ticks (the spike measured 4,600)
[Test] public void EverySchematic_FitsTheBufferOfEveryFacilityThatRunsIt()
    // for each facility and each schematic of its type: the sum of inputs/holdCapacity plus output/holdCapacity, in permille rounded up, is at most the buffer's permille
```

- [ ] **Step 2: Write the numbers into the content** from the spec's Decision 2 (recipes, with the 800 kg blank and bulkhead runs of the revision) and Decision 3 (capacities, lines, sites, craft, opening stock, changeover), times 1,000. `synthesize_basic` becomes 100,000 hydrogen for 20,000 metal, replacing master's 1,500 for 200; rewrite its `notes`, which still describe the button. The unfinished vessel opens with 6,300,000 `basic_metals` and 1,500,000 `hydrogen` and nothing else. `contentVersion` is `0.3.0`. The buffer's 50 permille is written **twice**: `facility_buffer` in `storages.json`, and `bufferPermille` on every archetype in `facilities.json`. Rewrite each `notes` whose argument uses a changed number, and delete none.

- [ ] **Step 3: Run** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~ShippedBalance"`. Expected: PASS. A failure here is a wrong number or a kernel fault; do not adjust a price to make it pass without asking the owner.

- [ ] **Step 4: Give every replay script its stock and its new quantities.** `stock` is 100,000 kg of `matter_mix` and 40,000 kg of `basic_metals` in each. Ticks, destinations, priorities, assignments and commands do not change. Construction units stay at one. A bulkhead now costs about eight times the metal the spike used, so a script with bulkheads may no longer finish on that stock: raise its stock, never its quantities, and say so in the commit. The `scripts/unfinished/` scripts take no stock; the unfinished vessel brings its own.

| Scripts | Frames | Modules | Bulkheads | Components | Technical |
|---|---:|---:|---:|---:|---:|
| `e1-a-*` (each order) | 4 | 8 | 2 | | |
| `e1-b-*` | | 200 | 10 | | 37.5 kg |
| `e1-c-held-out` (each order) | 10 | | 2 | | |
| `situation-a`, `-priority` (each order) | 4 | 10 | | 128 | |
| `situation-b`, `-alone`, `-priority` | 10 | | | 640 | |
| `situation-b-contested`, `-hold` | 10 | | | 896 | |
| `move` | 10 | | | | |
| `revisit` (each order) | | | 10 | | |
| `smoke` | 10 | | | 640 | |

- [ ] **Step 5: Update the tests that pin old numbers.** Keep what each test claims; change only the stock it stands on or the value it names.

| Test | Change |
|---|---|
| `PlanCommandTests.TheInvariantHolds_…OnTheShippedVessel`, `CommandTests.EveryPlanCommand_ReachesItsPlan`, `ClaimTests.ClaimsSurviveASave_…` | `Shipped.StockedEngine()`, and 2 components becomes 320, so the plan is still running when commanded |
| `DefaultVesselPlanningTests.TwoFactoryBuildsOrderedTogether_…`, `TransportTests.DefaultWorld_HoldStarCanCarryFactoryOutput_…` | `StockedEngine()`; the second also orders enough components to be under way |
| `LaunchPadTests.EveryShippedUnbuiltSlot_…` | `StockedEngine()`. Estimates now differ by mass, so assert each slot's estimate less its metal feed (kilograms ÷ 50) is equal: the test is about the fast line |
| `LaunchPadTests.AWholeConstructionUnit_IsHalfAFacilityBuffer` | rename to `…IsAThirdOfAFacilityBuffer`, room 3,000 |
| `RecipeOrderTests` (two), `ShippedExpeditionTests.BothBots_…`, `BuildQuoteTests.FactoryBeta_…` | 300 kg metal; 65 kg metal and 35 kg technical (rename the evidence test to say so); 10,000 kg. The quote also gains a shortage at the real opening, so it runs on `StockedVessel` |
| `ShippedExpeditionTests`, `ExpeditionTests`, `WorldSaveTests` (two craft tests), `PadCargoTests` | yield 8,000,000; four sorties of 2,000,000; trip still 210 |
| `SimulationEngineTests.DefaultWorld_StayQuiet…`, `DefaultVesselTests.TheOpeningStock_…`, `ScenarioSeederTests.OpeningStock_…` | 6,200,000 metal, 1,500,000 rock |
| `WorkpieceTests.OnTheShippedVessel_ABulkheadOrder_…` | 1 whole bulkhead, on `StockedEngine()` |
| `WorldSaveTests.RoundTrip_…`, `EveryValueTheSnapshotShows_…` | advance to a tick at which no stock moved. The last tick's net rate is scratch and is not saved; do not change `Describe` |
| `TripClockTests.TheTripLength_OfASortieSite_…` | `craftHold: 4_000_000`, still 130 ticks |
| `ControllerTests.SimpleReplenishment_…` | raise the frame order until its first order is unfinished at two readings |
| `ReplayTests.AMoveCommand_…`, `AHeldPlansStock_…`, `ADemandStarvedForAnHour_…` | the fixture's order must outlast the command or the hour, so raise its quantity; the demands and reasons named stay |
| `ExperimentTests.InSituationA_AHardeningAssignment_…` | Reactor Beta now works without the assignment, so total working ticks no longer prove it. Assert that Beta, and not Alpha, ran the assigned hardening runs |
| Added by master, on the unfinished vessel: `ShippedScenarioTests`, `ScenarioSeederTests`, `SpacePreparationTests`, `SpacePreparationViewTests`, `DrawnGraphTests`, `PreparingFirstTests`, `ComposerModelTests`, `EventNewsTests`, `LaunchPadChoiceTests`, `MissionMonitorModelTests` | the opening hold's numbers and any wording of a quantity. Prices in bulkheads do not change |
| `UnfinishedPlayTests.EverySlot_CanBeFirst_AndAllFourAreFinished` (`Slow`) | run all eight first choices. Record which finish all four in `docs/reviews/2026-12-16-known-issues.md` issue 1, and ignore by name only those that stall, citing it. Do not tune a price to make one finish |

- [ ] **Step 6: Re-scale the Loadouts mock.** In `LoadoutCatalog.Fittings`, multiply every `BasicMetals` cost by 10 (the laser's 6,000 becomes 60,000, so 60 kg). Technical materials, components, modules and frames stay. The two demo presets read their recipes and need nothing.

- [ ] **Step 7: Re-record the checkpoints**

Run: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`
Expected: the playthrough finishes near tick 1,898. If a suggestion in the last beat is not met before Mara's reply, stop and report.

- [ ] **Step 8: Run `dotnet test DimenshipGame.sln`.** Expected: all pass.

- [ ] **Step 9: Update `docs/Dimenship Balance.md`:** Status `Built`; the slot table measured from the unfinished replays; the rescue measured at the value Step 1 gives; "Not measured" loses the hydrogen path. Grep `src/Dimenship.Core/CLAUDE.md`, `dimenship/content/CLAUDE.md` and `src/Dimenship.ShellModel/CLAUDE.md` for old numbers (`20 units`, `3600 / 6150`, `120000`, changeover 120) and correct them.

- [ ] **Step 10: Commit** `feat: the economy is priced in kilograms, and the opening buys one pad and one miner`

---

### Task 7: The changeover, measured again

**Files:**
- Create: `docs/reviews/2026-12-16-kilogram-economy-changeover.md`

- [ ] **Step 1: Run situations A and B at 60 and 120.** Copy `dimenship/content` to a scratch folder, set every `switchOverTicks` to 120 there, and run `e1-a-sustained`, `e1-a-manual`, `e1-b-alone` and `e1-b-urgent` under `queue-order` and `improved` against both trees. Do not tune on `e1-c-held-out`; report its result once.

- [ ] **Step 2: Write it up** in the form of `docs/reviews/2026-10-09-k1-changeover-rebalance.md`: each demand's ready time at both values, the changeovers paid, and one answer to "does badly ordered work still cost something at 60?". Say that the results do not compare with October's. End with a recommendation and the line that 60 ships unless the owner chooses otherwise.

- [ ] **Step 3: Commit** `docs: the changeover is measured again on the new recipes`

---

### Task 8: Documents, and the game itself

**Files:**
- Modify: `docs/Game Design v0.9.md` §5.9, §5.11 and its revision list, `docs/publisher-demo-rehearsal-sheet.md`, the design spec and this plan (Status `Built`)

- [ ] **Step 1: GDD §5.9 and §5.11.** After the recovery invariant, add: emergency synthesis leads back to one miner in about 75 to 90 game minutes; it does not lead back to a Launch Pad in any reasonable time; a player who spends the opening before the first pad restarts. In §5.11, put the slot table in kilograms (6 bulkheads of about 820 kg, about 3 trips of 8,000 kg Matter Mix, and so on), the opening hold and unit costs in kilograms, and replace the sentence on emergency synthesis's quarter of the hydrogen with the planner choosing it. Its "Proposed, not decided" note stays. Add a revision line.

- [ ] **Step 2: The rehearsal sheet.** Beat 5's wait is now about 81 seconds at ×5 without F8; say so beside its F8 entry. Targets stay.

- [ ] **Step 3: Export and check the demo.** `GODOT=<console exe> tools/export-demo.sh && build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`. Expected: fourteen `ok` lines, exit 0.

- [ ] **Step 4: Rehearse.** `tools/rehearse.sh build/rehearsal/kilogram`. Expected: exit 0. Report any finding rather than changing a target.

- [ ] **Step 5: Look at a new campaign and an unfinished vessel by hand:** the storage card and inspector, a pad built, a miner assembled, a slot's PREPARE SPACE reading 6 bulkheads and its preparation in kilograms of metal, a reactor with no synthesis button, and a draft's row naming `synthesize_basic` when there is no miner and no rock. If Godot is not available for Steps 3 to 5, say they were not done.

- [ ] **Step 6: Commit** `docs: the recovery path and the demo sheet follow the kilogram economy`
