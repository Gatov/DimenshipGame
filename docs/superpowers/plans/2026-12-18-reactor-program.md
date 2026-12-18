# Reactor Program Implementation Plan

Status: Built, 2026-12-18. What came out differently is at the end of the spec.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Orders plan factory work only, and each reactor decides what to make from what all orders still need, by running a program the player can read.

**Architecture:** The program tree gains conditions with operands (`need`, `stock`) and `make` steps. A new collaborator, `Needs`, works out what is still to make from the orders and the storage, and is never saved. `ReactorCall` runs a reactor's program over it and answers one decision, which the engine's call, the paused reading and the snapshot all use. A reactor's batch for a need is an ordinary `Produce` task that belongs to no order and is forgotten with its batch, so hauls, power, changeover and the save's batch keep working as they are.

**Tech Stack:** C#, .NET 8, NUnit 4.5.1, Godot 4.7.1 .NET for the shell.

**Spec:** `docs/superpowers/specs/2026-12-18-reactor-program-design.md`. "Decision N" below means that document's. It amends `2026-12-16-room-programs-design.md`.

## Why

A plan fixes a reactor's work at approval: how much metal, from which source, in which reactor. Another order can then take the metal with nobody making more, and an order planned on hydrogen stays on hydrogen after a miner lands. Working from the total need ends both, and puts the decision in lines the player will later edit.

## Global Constraints

- `Dimenship.Core` references no Godot and no `Dimenship.Shell`; no `float`, `double` or `decimal` in it. Integers, milli-units, `1000` = 100%.
- Declaration order is the determinism contract. Saved enums are appended to, never inserted into.
- Every command validates before it mutates.
- Need is worked out from state each time it is asked and **never saved**.
- What the player reads is printed from the tree that runs. No kernel code names a program id.
- Saves are version 8. Version 7 and older are refused; nothing upgrades them.
- Numbers pinned by the spec: Matter Mix `>= 250 kg`, Hydrogen `>= 100 kg`, hydrogen metal `batch(10)`, ordered stock `batch(10)`, everything else `fill`.
- Doc comments explain why and name the failure they prevent (root `CLAUDE.md`).
- Commit straight to `master`. Do not push.
- **Tests are functional only.** Run with `--filter "TestCategory!=Slow"`. No 2,000-seed or explicit random play, no full first-choice set, no `replay-diff`, no export and no rehearsal. Those wait for the owner's word.

**Moving existing tests.** Many room tests use a reactor refining metal only as "a room with a job". From Task 4 that is a stock order on a fixed `batch(10)`. Where a test is about rooms in general (batch size, whole kits, hold, changeover, set-aside), move it to a factory pressing Components (`press_components`: 80 kg of Basic Metals makes 16 Components in 8 ticks). Where it is about planned reactor work, change it to the new rule or delete it if the rule is gone. Never loosen an assertion to make it pass.

## Review Focus

1. **Two reactors, one need.** The second must count what the first called in the same tick, and the paused reading must agree. (Task 4)
2. **A need smaller than one run.** Needing 1 kg of metal makes one run of 50 kg, not a full load and not nothing. (Task 4)
3. **Hold and release while a reactor is making for the order.** The goods under way are counted on release, so nothing is made twice. (Task 4)
4. **Matter Mix at exactly 250 kg, and one gram below.** The first makes a run; the second falls to hydrogen. (Task 4)
5. **A huge order.** The largest runs a job can hold must not overflow the need into a negative number. (Task 3)

## File map

| File | Responsibility |
| :--- | :--- |
| `src/Dimenship.Core/Programs/RoomProgram.cs`, `ProgramRunner.cs`, `ProgramText.cs` | The tree, what it decides, what it reads as |
| `src/Dimenship.Core/Content/JsonContentSource.cs`, `Json/ContentFiles.cs` | Loading the new words |
| `src/Dimenship.Core/Simulation/Needs.cs` (new) | What is still to make of an item |
| `src/Dimenship.Core/Simulation/ReactorCall.cs` (new) | One reactor's decision |
| `src/Dimenship.Core/Simulation/SimulationEngine.Rooms.cs` | Carrying the decision out |
| `src/Dimenship.Core/Orders/OrderPlanner.cs`, `OrderPlan.cs` | Factory jobs and the raw material check |
| `src/Dimenship.Core/Presentation/*` | The words and readings the screens show |

---

### Task 1: The program words

**Files:**
- Modify: `src/Dimenship.Core/Programs/RoomProgram.cs`, `ProgramRunner.cs`, `ProgramText.cs`
- Modify: `src/Dimenship.Core/Content/Json/ContentFiles.cs:280` (`ProgramStepDto`), `src/Dimenship.Core/Content/JsonContentSource.cs` (`LinkPrograms`, `Steps`, `Step`)
- Modify callers: `src/Dimenship.Core/Simulation/RoomReadings.cs`, `SimulationEngine.Rooms.cs:155`, `Presentation/RoomReport.cs`
- Test: `tests/Dimenship.Core.Tests/Programs/RoomProgramTests.cs`, `tests/Dimenship.Core.Tests/Content/ProgramLoaderTests.cs`

**Interfaces:**
- Produces:

```csharp
public enum ProgramReading { RoomIsEmpty, TotalNeededFitsRoom, StockIsOrdered }   // appended

public abstract record ProgramCondition;
public sealed record ReadingHolds(ProgramReading Reading) : ProgramCondition;
public sealed record ItemNeeded(ItemId Item) : ProgramCondition;
public sealed record StockAtLeast(ItemId Item, long Quantity) : ProgramCondition;

public sealed record WhenStep(ProgramCondition Condition, IReadOnlyList<ProgramStep> Do) : ProgramStep;
public sealed record IfStep(ProgramCondition Condition, IReadOnlyList<ProgramStep> Then, IReadOnlyList<ProgramStep> Else) : ProgramStep;  // Else may be empty
public sealed record MakeStep(SchematicId Recipe, int? Runs) : ProgramStep;        // null = fill
public sealed record MakeOrderedStockStep(int? Runs) : ProgramStep;

// IRoomReadings gains:
long Needed(ItemId item);   long Stock(ItemId item);   bool StockIsOrdered { get; }

/// Step is the first get or make reached, or null. Unmet is every StockAtLeast that read false on the way, in order.
public sealed record ProgramOutcome(ProgramStep? Step, IReadOnlyList<StockAtLeast> Unmet);
public static ProgramOutcome ProgramRunner.Run(RoomProgram program, IRoomReadings room);
public static int ProgramRunner.KitsToCall(RoomProgram program, int batch, IRoomReadings room);  // unchanged signature, over Run

public static IReadOnlyList<string> ProgramText.Lines(RoomProgram program, int batch, ContentCatalog catalog);
public static IReadOnlyList<string> ProgramText.Notes(RoomProgram program);
public static bool ProgramText.UsesRoomBatch(RoomProgram program);   // true when a GetBatchStep is in the tree
```

JSON, in the existing one-record-per-step style (`ProgramStepDto` gains `Item`, `AtLeast`, `Make`, `Recipe`, `Amount`, `Runs`):

```json
{ "if": "need", "item": "basic_metals", "then": [], "else": [] }
{ "if": "stock", "item": "matter_mix", "atLeast": 250000, "then": [] }
{ "if": "stock_is_ordered", "then": [] }
{ "make": "recipe", "recipe": "separate_basic", "amount": "fill" }
{ "make": "recipe", "recipe": "synthesize_basic", "amount": "batch", "runs": 10 }
{ "make": "ordered_stock", "amount": "batch", "runs": 10 }
```

- [ ] **Step 1: Write the failing tests.** In `RoomProgramTests`, build the spec's reactor program as a `RoomProgram` by hand (static `BasicReactor`, ids from `DefaultVessel`) and pin its text exactly, at any batch:

```csharp
Assert.That(ProgramText.Lines(BasicReactor, 1, Shipped.Catalog), Is.EqualTo(new[]
{
    "when room is empty",
    "  if need Basic Metals",
    "    if Matter Mix >= 250 kg",
    "      make Basic Metals from Matter Mix, fill",
    "    else if Hydrogen >= 100 kg",
    "      make Basic Metals from Hydrogen, batch(10)",
    "  else if need Technical Materials",
    "    if Matter Mix >= 250 kg",
    "      make Technical Materials from Matter Mix, fill",
    "  else if stock is ordered",
    "    make ordered stock, batch(10)",
}));
```

  and what it decides, as `TheReactorsProgram_MakesWhatItsTextSays` with a hand-written `IRoomReadings`:

| Metal needed | Tech needed | Matter Mix | Hydrogen | Stock ordered | Step | Unmet items |
|---|---|---|---|---|---|---|
| 1 kg | 35 kg | 250 kg | 100 kg | yes | `MakeStep(separate_basic, null)` | none |
| 1 kg | 35 kg | 249.999 kg | 100 kg | yes | `MakeStep(synthesize_basic, 10)` | Matter Mix |
| 1 kg | 35 kg | 0 | 0 | yes | null | Matter Mix, Hydrogen |
| 0 | 35 kg | 250 kg | 0 | yes | `MakeStep(separate_technical, null)` | none |
| 0 | 0 | 0 | 0 | yes | `MakeOrderedStockStep(10)` | none |
| 0 | 0 | 0 | 0 | no | null | none |

  In `ProgramLoaderTests`: the JSON above loads to that same tree; and each of these, changed alone, is refused by path: unknown item, unknown recipe, `atLeast` 0, `runs` 0, `amount: "batch"` with no `runs`, `amount: "fill"` with `runs`, `item` beside a reading that takes none, `make` with `then`.
- [ ] **Step 2: Run to see them fail.** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~RoomProgramTests|FullyQualifiedName~ProgramLoaderTests"`. Expected: does not compile.
- [ ] **Step 3: Implement the tree, runner and text.** `Run` walks as `Walk` does today and returns at the first `get` or `make`. An `else` holding exactly one `IfStep` prints as `else if`. Recipes are worded by `RecipeWords.Of`, quantities by `ItemQuantity.Short`. `Notes` returns, for each word the program uses: `fill: as many runs as fit the room, never more than needed or than storage can pay for.` and, when a `make` has a number, `batch(n): the same, and at most n runs.` `RoomReadings` (a factory's) throws `InvalidOperationException` for the three new readings until a factory word needs them; Task 2's loader rule keeps play from reaching it.
- [ ] **Step 4: Implement the loader.** `LinkPrograms` takes the linked items and schematics. `else` becomes optional on an `if`; an `else` that is present and empty is still refused.
- [ ] **Step 5: Run the kernel suite.** `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow"`. Expected: PASS.
- [ ] **Step 6: Commit** `feat: a room program can say what is needed, what storage holds and what to make`

### Task 2: Every commandable facility has a program of its own kind

**Files:**
- Modify: `RoomProgram.cs`, `ContentFiles.cs:263` (`ProgramDto.For`), `JsonContentSource.cs`, `ContentCatalog.cs:119`
- Modify: `src/Dimenship.Core/State/VesselState.cs:391`, `State/ScenarioSeeder.cs:74`, `State/Save/SaveFile.cs:257`, `State/Save/WorldSave.cs`
- Modify: `SimulationEngine.Orders.cs:235` (`SetRoomProgram`), `WorldSnapshot.cs` (`ExecutorState`), `SnapshotBuilder.cs`, `Presentation/RoomReport.cs`
- Modify: `tools/Dimenship.Replay/Replay.cs:269-281`
- Modify: `dimenship/content/catalog/programs.json`, `tests/.../Content/ContentTree.cs`, `tests/.../WorldBuilder.cs:253`
- Test: `ProgramLoaderTests.cs`, `OrderCommandTests.cs`, `WorldSaveTests.cs`

**Interfaces:**
- Produces:
  - `RoomProgram(ProgramId Id, string Label, FacilityType For, IReadOnlyList<ProgramStep> Body)`
  - `ContentCatalog.FirstProgramFor(FacilityType type) : RoomProgram?`
  - `FacilityInstance.Program` and the save's `program` become nullable: null exactly when the facility is not commandable (the extractor)
  - `ExecutorState.Program { get; init; } : ProgramId?`, set for every commandable facility, pads included

- [ ] **Step 1: Write the failing tests.**
  - `EveryFacility_StartsOnTheFirstProgramOfItsKind`: on the shipped vessel, factories are on `basic`, reactors on `basic_reactor`, pads on `empty`, the extractor on null.
  - `AProgramOfAnotherKind_IsRefused`: `SetRoomProgram(ReactorA, full_load, 1)` is refused with `Full Load is for a factory, not for Reactor Alpha.` and leaves the snapshot reference unchanged.
  - Loader: a program with no `for` is refused; a `get` in a reactor program, a `make` in a factory program, and any step in a pad program are refused by path; an empty body is refused except on a pad program; a catalog whose commandable factory, reactor or dock has no program of its kind is refused.
- [ ] **Step 2: Run to see them fail.**
- [ ] **Step 3: Implement.** Words by kind: factory takes `room_is_empty`, `total_needed_fits_room`, `get`; reactor takes `room_is_empty`, `need`, `stock`, `stock_is_ordered`, `make`; pad takes none. `make` recipes must run in the program's kind of facility. In **this** task the shipped `basic_reactor` keeps the old body, so allow `get` for reactors until Task 4 removes it (the loader test for `get` in a reactor program is added in Task 4, not here).

```json
"programs": [
  { "id": "basic", "label": "Basic", "for": "factory", "body": [ ... unchanged ... ] },
  { "id": "full_load", "label": "Full Load", "for": "factory", "body": [ ... unchanged ... ] },
  { "id": "basic_reactor", "label": "Basic Reactor", "for": "matter_reactor", "body": [ { "when": "room_is_empty", "do": [ { "get": "batch" } ] } ] },
  { "id": "empty", "label": "Empty", "for": "mission_dock", "body": [] }
]
```

  `ProgramText.Lines` of an empty body is the one line `(no instructions)`. `RoomReport.Choices` lists the room's kind only. The replay's "every room" program is applied only to rooms of its kind; its batch to all rooms. A saved program of another kind is drift, by path.
- [ ] **Step 4: Move tests** that put Full Load on a reactor to a factory.
- [ ] **Step 5: Run** the kernel and replay suites with the non-slow filter. Expected: PASS.
- [ ] **Step 6: Commit** `feat: factories, reactors and pads each start on a program of their own kind`

### Task 3: What is still to make

**Files:**
- Create: `src/Dimenship.Core/Simulation/Needs.cs`
- Modify: `EngineOrderWorld.cs` (share `UnfinishedJobs`, `RunsLeft`, `KitsCalledNotStarted` as `internal`), `WorldSnapshot.cs`, `SnapshotBuilder.cs`, `SimulationEngine.cs` (build the collaborator), `tests/.../Collaborators.cs`
- Test: `tests/Dimenship.Core.Tests/Orders/NeedsTests.cs`

**Interfaces:**
- Produces:

```csharp
internal sealed class Needs(ContentCatalog catalog, WorldState state, StorageMath storages)
{
    /// Items some non-ByRequestOnly reactor recipe makes, in the catalog's item order.
    public IReadOnlyList<ItemId> ReactorGoods { get; }
    public long Taken(ItemId item);        // unheld orders' factory jobs, runs not yet called
    public long Coming(ItemId item);       // being made, or on its way to storage
    /// max(0, Taken - free in storage - Coming - promised)
    public long StillToMake(ItemId item, long promised = 0);
    public IReadOnlyList<NeedReading> All();
}
public sealed record NeedReading(ItemId Item, long Needed, long Coming, int Orders);  // Needed = max(0, Taken - free)
// WorldSnapshot.Needs : IReadOnlyList<NeedReading>, only items with Needed or Coming above 0
```

- [ ] **Step 1: Write the failing tests**, on `OrderEngine.WithHold(500 kg Basic Metals)`, no tick advanced:
  - `WhatOrdersTake_LessStorage_IsStillToMake`: an order for 2 bulkheads (one press run of 80 kg, two bulkhead runs of 800 kg) leaves `StillToMake(BasicMetals) == 1_180_000`; a second identical order raises it by `1_680_000`.
  - `AHeldOrder_NeedsNothing`, and needs the same again when released.
  - `ACalledKit_IsNotNeededTwice`: with 2,000 kg in storage and 4 Components, order one bulkhead; `StillToMake` is 0 before the factory's call, after it, and while the kit is aboard.
  - `TheLargestJob_DoesNotOverflow`: a job of `int.MaxValue` bulkhead runs gives a positive need.
- [ ] **Step 2: Run to see them fail.**
- [ ] **Step 3: Implement.** Only jobs whose recipe runs in a factory count in `Taken`, at `RunsLeft - (RunActive ? 1 : 0) - KitsCalledNotStarted` runs each. `Coming` is the sum of: each reactor batch's runs not yet put down times its output (`Kits - Started`, plus one for a run in hand), whoever it is for; unfinished `Return` and `Unload` hauls to the hold, less what has landed; every room's `StorageMath.SendingHome`; and `StorageMath.GoingHomeOnLanding`. Each place counts goods once: check the sum against those methods' own comments.
- [ ] **Step 4: Run** the kernel suite, non-slow. Expected: PASS.
- [ ] **Step 5: Commit** `feat: the kernel works out what every order together still needs made`

### Task 4: The switch: orders plan factory work, reactors run on need

One commit, because either half alone leaves metal unmade or made twice.

**Files:**
- Create: `src/Dimenship.Core/Simulation/ReactorCall.cs`
- Modify: `OrderPlanner.cs`, `OrderPlan.cs`, `SimulationEngine.Rooms.cs`, `SimulationEngine.Orders.cs` (`PlaceOrder`), `SimulationEngine.Production.cs:377`, `WorldSnapshot.cs` (`RoomWait`, `RoomState`), `SnapshotBuilder.cs`, `State/VesselState.cs:195` (`UtilizationWindow.CategoryOf(RoomWait)`), `WorldSave.cs`
- Modify: `programs.json`, `ContentTree.cs`, `WorldBuilder.cs` (the reactor's real program), `JsonContentSource.cs` (refuse `get` for reactors)
- Modify: `Presentation/RecipeSupply.cs`, `BuildQuote.cs`, `WaitText.cs` (`Warnings`), `src/Dimenship.ShellModel/OrderComposerModel.cs` (`ReadsTheSame`)
- Test: `tests/Dimenship.Core.Tests/Orders/ReactorTests.cs` (new), `OrderPlannerTests.cs`, and the moved room tests

**Interfaces:**
- Consumes: Tasks 1 to 3.
- Produces:

```csharp
public enum RawSource { InStorage, Reactors, MineOrWait, MineOnly }
public sealed record RawNeed(ItemId Item, long Needed, long InStorage, RawSource Source);
// OrderPlan gains:  IReadOnlyList<RawNeed> Raws { get; init; } = Array.Empty<RawNeed>();

internal sealed record ReactorDecision(
    SchematicDefinition? Recipe, int Kits, TaskInstance? StockJob, IReadOnlyList<StockAtLeast> Unmet);
internal sealed class ReactorCall   // built over catalog, state, StorageMath, Needs
{
    /// spoken: inputs, promised: outputs, of reactors asked before this one when forecasting; null in the call itself.
    public ReactorDecision Decide(FacilityInstance reactor, TaskInstance? stockJob,
        IReadOnlyDictionary<ItemId, long>? spoken, IReadOnlyDictionary<ItemId, long>? promised);
    /// Whether the reactor's program has a make step for the item, by a recipe the campaign has unlocked.
    public bool CanMake(FacilityInstance reactor, ItemId item);
}

public enum RoomWait { ..., NothingNeeded, RecipeLocked }   // appended in this order; both read NoTasksQueued and count as Idle
// RoomState gains:  SchematicId? Recipe { get; init; }  (the batch's, else the decision's)
//                   IReadOnlyList<ItemId> AnyOf { get; init; }  (Unmet's items while MissingMaterial, else empty)
```

**Planner rules** (Decision 1)
- An item is a *reactor good* when its first candidate recipe runs in a reactor. Visiting one that is not the goal nets free storage, records a `StockUse` with an empty `AlsoCountedOnBy`, records a `RawNeed`, and goes no deeper.
- `InStorage` when storage covers it, else `Reactors`. Then what each reactor good lacks is turned into whole runs of its first recipe, and those runs' inputs summed per item into one more `RawNeed` each (Matter Mix): `InStorage` when free stock covers it; else `MineOnly` if any lacking good has no recipe fed only by passive sources; else `MineOrWait`.
- A lacking reactor good or its Matter Mix is **not** a `Shortage`. Those runs still count in `WillOverfill`. Estimates leave reactors out.
- A goal that is itself a reactor good is a **stock order**: one job for the whole quantity, storage not netted, by the requested recipe or `ChooseRecipe`. Its own inputs are visited as today. With a destination other than storage it is refused, in the plan and in `PlaceOrder`: `Basic Metals can be ordered to storage only.`

**Engine rules** (Decisions 2 to 5 and 7)
- In the call phase, reactors are called **before** `InCallOrder`, in declaration order, so a factory's wait this tick reads what the reactors are doing. `InCallOrder` passes over reactors.
- `Decide` runs the program. For `MakeStep` the runs are the least of: the step's number, `StillToMake(output)` in whole runs rounded up, the whole kits free, `RoomReadings.MostThatFit`. For `MakeOrderedStockStep`: the step's number, the stock job's runs left, kits free, what fits. Clamp as `long` before casting. A locked recipe makes 0, and the lines after it are not tried.
- A `MakeStep` with kits mints a `Produce(recipe, kits)` task in the registry, in no queue and no order, and sets `Batch` to it. Its calls carry `ForJob` and no `ForOrder`; its returns carry neither, because they outlive it. When `SendHome` lets go of the batch, a job no order owns is forgotten.
- A need batch writes no `JobStarted`, `JobFinished` or postpone event. `OnItsWayToStorage` counts its run in hand.
- No kits: `Recipe` set and locked means `RecipeLocked`; `Recipe` set otherwise means `Refused(reactor, recipe)`; else `Unmet` not empty means `MissingMaterial` with the first unmet item and what it lacks, `SomebodyIsMakingIt` true if somebody makes **any** unmet item; else `OrdersHeld` when its only stock orders are held; else `NothingNeeded`. Goods that cannot go home still read `StorageFull`.
- `SomebodyMakes(item)` for a reactor good is also true when a built reactor that `CanMake` it is not itself stuck, stuck being `MissingMaterial` with `SomebodyIsMakingIt` false.
- `ReadRooms` forecasts reactors with `Decide` and the two tallies, in the same order as the call.
- Hold and cancel touch only batches an order owns, so a need batch is finished.

**Save:** `CurrentVersion = 8`. A batch may name a job no order owns when the room is a reactor and the job's runs equal the batch's kits; a call may name that job. A `Produce` job that no order, batch or queue names is reported by path.

- [ ] **Step 1: Write the failing planner tests**, replacing those that expect reactor jobs (`FakeOrderWorld`, 2,000 kg metal and 12,000 kg Matter Mix free):
  - `TenBulkheads_PlanFactoryJobsOnly`: jobs `(press_components, 3)`, `(assemble_bulkheads, 10)`; raws `(Basic Metals, 8,240 kg, 2,000 kg, Reactors)`, `(Matter Mix, 31,250 kg, 12,000 kg, MineOrWait)`; no shortage.
  - `TechnicalMaterials_WithTooLittleMatterMix_AreMiningOnly`; `EnoughInStorage_NeedsNoReactor` (one raw, `InStorage`, no Matter Mix row).
  - `AnotherOrdersCountOnMetal_IsNotNamed_ButOnComponentsItIs`.
  - `AStockOrder_MakesTheWholeQuantity_WhateverStorageHolds`; `AReactorGood_ToASlot_IsRefused`.
- [ ] **Step 2: Write the failing engine tests** in `ReactorTests`, on the shipped catalog through `OrderEngine`, advancing under `MaterialLedger` so any lost material fails them:
  - `TwoOrdersCountingOnTheSameMetal_BothFinish`: hold 800 kg metal, 8 Components, 10,000 kg Matter Mix; two orders of one bulkhead, placed back to back; both complete with no other command.
  - `TwoReactors_NeverMakeMoreThanIsNeeded`: `WithReactorBeta`, 8 Components, 20,000 kg Matter Mix, an order of 2 bulkheads (1,600 kg, 32 runs): after one tick the batches are 23 and 9 kits.
  - `ANeedSmallerThanARun_MakesOneRun`: storage 1 kg short of the order's metal gives a batch of 1 kit.
  - `WithNoMatterMix_HydrogenIsUsedTenRunsAtATime_UntilAMinerLands`: 5,000 kg hydrogen, 4 Components, one bulkhead: the first batch is 10 runs of `synthesize_basic`; deposit 10,000 kg Matter Mix; the next batch is `separate_basic` with 12 kits.
  - `ExactlyOneRunOfMatterMix_IsUsed` at 250 kg, and at 249.999 kg the batch is hydrogen.
  - `TechnicalMaterials_WaitForMetal_ThenAreMade`: an evidence bot from an empty hold with 20,000 kg Matter Mix: recipes called are `separate_basic` (2), then `separate_technical` (23, 5).
  - `AStockOrder_WaitsForNeeds_ThenMakesItsFullAmount`: 2,000 kg metal, 20,000 kg Matter Mix, an order for 1,000 kg is not complete at placing, is worked in batches of 10, and leaves 3,000 kg; placed beside an order that needs metal, its first run starts after that need is met.
  - `CancellingAFactoryOrder_LetsTheReactorFinish`: the batch in hand completes, its metal reaches storage, and no task of it stays in the registry.
  - `HeldAndReleased_NothingIsMadeTwice`: hold the order while the reactor is making for it, release it, finish: metal made is within one run of metal needed.
  - `ALockedRecipe_IsNotMade_AndTheReactorSaysSo`: `separate_basic` left out of the unlocked recipes, 10,000 kg Matter Mix, one bulkhead short of metal: no batch is called and the reactor waits on `RecipeLocked` with `Recipe` `separate_basic`.
  - `SavedInTheMiddleOfANeedBatch_ContinuesIdentically`: save, load, advance 500; byte-for-byte equal to not saving.
  - Add a two-reactor world to `ChangingYourMindTests.ACommandWhilePaused_ReadsEveryRoomAsTheNextTickWill_UnlessTheTickMovesItOn`.
- [ ] **Step 3: Run to see them fail.**
- [ ] **Step 4: Put the real program in content:** the spec's Basic Reactor, in Task 1's JSON, in `programs.json`, `ContentTree` and `WorldBuilder` (whose test items differ: there, one `need` per reactor-made item, in declaration order, each made with `fill`, then ordered stock). Add the loader test that refuses `get` in a reactor program.
- [ ] **Step 5: Implement the planner.**
- [ ] **Step 6: Implement `ReactorCall` and the engine rules.**
- [ ] **Step 7: Implement the save rules.** Update the version test to 8 and its message.
- [ ] **Step 8: Keep the projections true.** `BuildQuote` gains `Raws`, copied from the plan. `RecipeSupply`: a reactor-good input is `Held` when `InStorage`; `Short` when its source row is `MineOnly`; else `Made`, from Matter Mix when that is covered and from the passive-fed recipe's input when not. `Warnings` says for an uncovered source row `NEEDS 19,250 kg MORE MATTER MIX: MINE, OR WAIT ON HYDROGEN` or `NEEDS 2,500 kg MORE MATTER MIX: MINING ONLY`. `ReadsTheSame` compares `Raws` too.
- [ ] **Step 9: Move or retire existing tests** by the rule in Global Constraints. In `KnownStallTests`, delete the test of finding 3 (`Unfinished1_...`) and any pinned random seed whose session no longer reaches its case; keep every hand-built world.
- [ ] **Step 10: Run** the kernel suite, leaving random play to Task 5: `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow&FullyQualifiedName!~RandomPlay"`. Expected: PASS.
- [ ] **Step 11: Commit** `feat: an order plans factory work and a reactor makes what every order needs`

### Task 5: Quick random play on the new rules

The gate before the screens, at the quick suite's five seeds a vessel and no more.

**Files:**
- Modify: `tests/Dimenship.Core.Tests/Orders/RandomPlayer.cs`, `RandomPlayTests.cs`

- [ ] **Step 1: Teach the player the new causes.** `FalseCause` re-derives, without calling `Needs` or `ReactorCall`: `NothingNeeded` is false while a reactor good its program makes is still to be made by the test's own sum, or it has an unheld stock job; a reactor's `MissingMaterial` is false when any item in `AnyOf` has one run's input free. `SomebodyMakes` takes the reactor rule of Task 4. Program changes pick a program of the room's kind.
- [ ] **Step 2: Cut the remedies that are gone.** Cancel-and-order-again for a reactor good, and `reorder in parts`. A factory waiting on metal must never need a cancel; supplying mined material stays.
- [ ] **Step 3: Run** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~RandomPlayTests&TestCategory!=Slow"`. Expected: PASS for both vessels. A failure is a kernel fault until shown otherwise: pin it as a named test in `ReactorTests`, then fix it.
- [ ] **Step 4: Commit** `test: random play holds a reactor to what every order needs`

### Task 6: The words

**Files:**
- Modify: `src/Dimenship.Core/Presentation/WaitText.cs`, `RoomReport.cs`, `OrderList.cs`, `ConstructionProgress.cs`
- Test: `WaitTextTests.cs`, `RoomReportTests.cs`, `OrderProjectionsTests.cs`, `ConstructionProgressTests.cs`

**Interfaces:**
- Produces:

```csharp
public sealed record RoomNeedRow(ItemId Item, long Needed, long Coming, int Orders, ItemId? Behind);
// RoomReport gains:
public IReadOnlyList<RoomNeedRow> Needs { get; init; }   // a reactor's; empty for a factory
public IReadOnlyList<string> Notes { get; init; }        // ProgramText.Notes
public bool UsesBatch { get; init; }                     // ProgramText.UsesRoomBatch
public int? CurrentLine { get; init; }                   // index in ProgramLines of the make the batch is for; null with no batch
public static string WaitText.Raw(RawNeed raw, OrderPlan plan, ContentCatalog catalog);
```

- [ ] **Step 1: Write the failing tests**, one per row, each from a world the engine reached:

| World | Text |
|---|---|
| Factory short of metal, a reactor making it | `NEEDS 300 kg BASIC METALS · BEING MADE` |
| Evidence bot first, 65 kg metal in storage, a bulkhead order below it | `NEEDS 35 kg TECHNICAL MATERIALS · REACTORS ARE MAKING BASIC METALS FIRST` |
| Factory short of Technical Materials, no Matter Mix | `NEEDS 35 kg TECHNICAL MATERIALS · REACTORS NEED MATTER MIX` |
| Reactor needing metal, no Matter Mix, no hydrogen | `NEEDS MATTER MIX OR HYDROGEN` |
| Reactor needing only Technical Materials, no Matter Mix | `NEEDS 250 kg MATTER MIX: MINING ONLY` |
| Reactor whose line asks for a locked recipe | `BASIC METALS FROM MATTER MIX IS NOT UNLOCKED YET` |
| Reactor, nothing to do | `NOTHING NEEDED` |
| Stock order while needs are being made (`OrderList` status) | `WAITING: ORDERS NEED THE REACTOR FIRST` |

  `WaitText.Raw` for the spec's plan: `IN STORAGE 2,000 kg · REACTORS MUST MAKE 6,240 kg` and `IN STORAGE 12,000 kg · MINE MORE, OR WAIT ON HYDROGEN`; a covered row is `IN STORAGE`; `MineOnly` ends `· MINING ONLY`.
  `RoomReport` of the reactor in the second world: rows for metal with its `Coming`, and Technical Materials with `Behind` Basic Metals; `CurrentLine` is 3; `UsesBatch` false.
- [ ] **Step 2: Run to see them fail.**
- [ ] **Step 3: Implement.** `Behind` is the item of the reactors' running batches when the row's own `Coming` is 0. A construction order waiting on metal keeps the phase its factory job gives it: `Queued` until a kit is called.
- [ ] **Step 4: Run** the kernel suite, non-slow. Expected: PASS.
- [ ] **Step 5: Commit** `feat: a factory and a reactor say what is being made first and what is missing`

### Task 7: The screens

**Files:**
- Modify: `dimenship/scripts/ui/panels/RoomControls.cs`, `PadControls.cs`, `FacilityInspectorPanel.cs` (the build quote), `dimenship/scripts/ui/StageIcons.cs`, `Conditions.cs`, `Labels` (wherever a `RoomWait` is switched on)
- Modify: `dimenship/scripts/ui/focus/operations/OperationsFocus.cs` (composer), `dimenship/scripts/ui/focus/loadouts/LoadoutsFocus.cs` if its readouts name a reactor job
- Test: `tests/Dimenship.ShellModel.Tests/OrderComposerModelTests.cs`

- [ ] **Step 1: The reactor's inspector.** Program text with `← LAST CHOICE` at the end of `CurrentLine`, and `Notes` as the text's tooltip. The BATCH row and the `· BATCH n` in the program's name show only when `UsesBatch`. A NEEDED section above JOBS from `Needs` (`6,240 kg · 2 ORDERS`, then `1,150 kg BEING MADE` or `BEHIND BASIC METALS`), hidden for a factory. JOBS is headed STOCK ORDERED HERE on a reactor and hidden when empty.
- [ ] **Step 2: The pad's inspector.** PROGRAM `EMPTY` and `(no instructions: you press UNLOAD)`. No CHANGE button while its kind has one program, for any facility.
- [ ] **Step 3: The composer.** A RAW MATERIALS section after JOBS, one row per `Raws` worded by `WaitText.Raw`. FROM STORAGE leaves out items with a raw row. A source row is not repeated in WARNINGS.
- [ ] **Step 4: Update the composer model tests** that expected reactor jobs, and add `AReactorJobsRoom_IsPickedOnlyForAStockOrder`.
- [ ] **Step 5: Build and test.** `dotnet build dimenship/Dimenship.csproj` and `dotnet test tests/Dimenship.ShellModel.Tests --filter "TestCategory!=Slow"`. Expected: no error or new warning; PASS, except the demo checkpoint tests, which Task 8 re-records.
- [ ] **Step 6: One short look in the game.** Free play: order 2 bulkheads, select Reactor Alpha and Launch Pad Alpha, open Operations. The sections read as the spec's three sketches and nothing is cut off.
- [ ] **Step 7: Commit** `feat: the inspector shows what a reactor is needed for and the composer what it must make`

### Task 8: Replay, demo checkpoints and documents

**Files:**
- Modify: `tools/Dimenship.Replay/UnfinishedPlay.cs`, `ReplayReport.cs`; `tests/Dimenship.Replay.Tests/*`
- Regenerate: `dimenship/demo/checkpoints/*`
- Modify: `docs/Game Design v0.9.md` (§5.8 and the change log), `docs/superpowers/specs/2026-12-16-room-programs-design.md`, `docs/reviews/2026-12-16-known-issues.md`, `docs/Dimenship Balance.md`, the root `CLAUDE.md` (save version, Kernel essentials) and the `CLAUDE.md` files of Core, content, ShellModel, Replay, `scripts/ui` and Operations

- [ ] **Step 1: Simplify the replay player.** `OrderUnlessItWaitsForNothing` goes; `Build` and `MakeMiners` call `context.Order` directly, since a reactor falls back to hydrogen by itself. `Unblock` passes over reactor goods.
- [ ] **Step 2: Run** `dotnet test tests/Dimenship.Replay.Tests --filter "TestCategory!=Slow"`. Update expectations that named reactor jobs. `Pad1IsBuilt_AndTheFirstMinerFlies_WithinThe600Ticks` must pass unchanged; if it cannot, stop and tell the owner.
- [ ] **Step 3: Play one first choice through**, as the functional check that the vessel still finishes: the replay of `unfinished/first-reactor_b.json attentive`. Expected: four rows in `Facilities finished`.
- [ ] **Step 4: Re-record the checkpoints:** `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`, then the ShellModel suite, non-slow. Expected: PASS. Note the evidence bot beat's ticks beside the old 709 for the owner; tune nothing.
- [ ] **Step 5: Documents.** GDD §5.8: orders plan factory work, reactors run on need, stock orders, programs per kind. Room programs spec: a dated line at Decisions 1, 3, 4, 6, 7 and 10 pointing to the new spec. Known issues: close finding 3 and narrow double-booking to factory parts. Set the new spec and this plan to `Built` and list what came out differently.
- [ ] **Step 6: Run all four suites once:** `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"`. Expected: PASS.
- [ ] **Step 7: Commit** `docs: the documents and the demo follow reactors that run on need`

## Left for the owner to ask for

The 2,000-seed random play, the full first-choice set, an export and a rehearsal.
