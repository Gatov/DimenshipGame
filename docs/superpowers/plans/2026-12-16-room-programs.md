# Room Programs Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built, 2026-12-18. What came out differently is at the end, and in the spec's own list.

**Goal:** Factories and reactors run a short program the player can read, calling small batches from storage, in place of plans that haul everything in advance and the hidden rules that keep those hauls apart.

**Architecture:** The new rules are built beside the old ones in `Dimenship.Core`, under new names (`Order`, not `Plan`), so every task leaves the repository building and green. Random play tests them before any screen uses them. Then the shell's models, the replay harness and the demo move over, then the Godot screens, and the old rules are deleted last.

**Tech Stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1 (`dimenship/`), JSON content under `dimenship/content/`.

**Spec:** `docs/superpowers/specs/2026-12-16-room-programs-design.md`. "Decision N" below means that document's. Prices: `docs/Dimenship Balance.md`.

## Why

The current rules stall in known cases (`docs/reviews/2026-12-16-known-issues.md`) and the player cannot see why. The owner chose simple, visibly wasteful rules that the player improves. Nothing in this plan has been tried in code yet: every expected time is worked out on paper, and Tasks 8 and 9 are where they are first measured.

## How a room works (the model every kernel task shares)

- A **job** is a `TaskInstance` whose action is `Produce` with a run count. Its `ExecutorId` is its room and never changes.
- A **haul** is a `TaskInstance` whose action is `Transfer`, created by the kernel. It has a purpose (`Call`, `Return`, `Delivery`, `Unload`) and is forgotten as soon as it finishes, so hauls never push jobs out of the retired window.
- A room has at most one **batch**: the job, the kits called, and the runs started. Room is empty means no batch and no scrap waiting to be put down.
- **Set aside:** storage stock that a `Call` or `Delivery` haul has not loaded yet. It is derived from the hauls, never stored. Free stock is the amount less what is set aside.
- **What a room sends home**, per item: `in room - already waiting to leave + on its way in - still needed by the batch`, at most what is in the room and not already waiting to leave. On its way in includes what is still to be loaded.

New tick order, which Task 5 writes into `SimulationEngine.Tick`:

1. Expeditions.
2. **Call:** for each order by rank, each room in declaration order whose first job is that order's runs its program; then that order's delivery.
3. Transport. 4. Commissioning. 5. Power grants.
6. **Rooms work:** put down output or scrap, finish a changeover, start or advance a run.
7. **Send home** what each room no longer needs.

## Global Constraints

- `Dimenship.Core` references neither Godot nor `Dimenship.Shell`, and holds no `float`, `double` or `decimal`.
- 1 tick is 1 game second. 1 kg and 1 piece are each 1,000 milli-units.
- Declaration order is the determinism contract. No hash-order iteration.
- `(catalog, state)` is sufficient: save, load and continue equals never having saved, byte for byte.
- Every command validates before it mutates. A refusal changes nothing.
- Saves become **version 7**. Versions 1 to 6 are refused with a message, and the upgraders are deleted.
- No price, effort, line speed or trip timing changes, except the bulkhead recipe and the new Scrap recipe.
- The kernel never repairs an order, moves a job, changes a quantity, or skips a room's first job. **Do not add a convenience rule that protects the player from poor planning.**
- Anything the kernel does to a room must be readable by the player.
- Say "slot" for an unfinished vessel's empty place. Never "bay".
- New public types carry the house's XML comment: why the thing exists and what breaks without it.
- Only one Godot process at a time. Work stays on `claude/room-programs`; no push or merge.
- Commits: conventional prefix, lowercase declarative sentence, prose body.

## Review Focus

Cases the spec implies and does not name, most likely first. Each has a test in the task shown.

1. **Saved in the middle of something:** a batch half delivered, a changeover, scrap not yet put down. Continues identically. (Tasks 5, 6)
2. **Cancel while storage is full,** with a finished run that cannot be put down. Nothing is lost; it leaves once there is space. (Task 6)
3. **The program or batch size changed mid-batch.** The batch in hand finishes as called. (Task 5)
4. **Two rooms call the last kit in one tick.** One gets all of it, the other names what is missing. Neither gets half. (Task 5)
5. **An order cancelled while its goods are on the line to a slot.** What is aboard arrives and counts; the slot is never sent too much. (Task 7)

---

### Task 1: Programs are content, and their text comes from the same tree

**Files:**
- Create: `src/Dimenship.Core/Programs/RoomProgram.cs`, `src/Dimenship.Core/Programs/ProgramText.cs`, `src/Dimenship.Core/Programs/ProgramRunner.cs`
- Modify: `dimenship/content/catalog/programs.json`, `src/Dimenship.Core/Content/Json/ContentFiles.cs` (`ProgramsFile`), `src/Dimenship.Core/Content/JsonContentSource.cs:238`, `src/Dimenship.Core/Content/ContentCatalog.cs`, `dimenship/content/CLAUDE.md`
- Test: `tests/Dimenship.Core.Tests/Programs/RoomProgramTests.cs`, `tests/Dimenship.Core.Tests/Content/ProgramLoaderTests.cs`

**Interfaces:**
- Produces:

```csharp
public enum ProgramReading { RoomIsEmpty, TotalNeededFitsRoom }
public abstract record ProgramStep;
public sealed record WhenStep(ProgramReading Reading, IReadOnlyList<ProgramStep> Do) : ProgramStep;
public sealed record IfStep(ProgramReading Reading, IReadOnlyList<ProgramStep> Then, IReadOnlyList<ProgramStep> Else) : ProgramStep;
public sealed record GetBatchStep : ProgramStep;
public sealed record GetTotalNeededStep : ProgramStep;
public sealed record RoomProgram(ProgramId Id, string Label, IReadOnlyList<ProgramStep> Body);

public interface IRoomReadings { bool RoomIsEmpty { get; } int TotalNeeded { get; } bool Fits(int kits); }
public static class ProgramRunner { public static int KitsToCall(RoomProgram program, int batch, IRoomReadings room); } // 0 = call nothing
public static class ProgramText { public static IReadOnlyList<string> Lines(RoomProgram program, int batch); }
```

  `ContentCatalog.Programs` is an `IReadOnlyList<RoomProgram>` in file order; `ContentCatalog.Program(ProgramId)` finds one. The first program is every room's starting program.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void Basic_ReadsAsTheDesignWritesIt() =>
    Assert.That(ProgramText.Lines(Shipped.Catalog.Program(new("basic")), 1),
        Is.EqualTo(new[] { "when room is empty", "  get batch(1)" }));

[Test] public void FullLoad_ReadsAsTheDesignWritesIt_WithTheRoomsOwnBatch() =>
    Assert.That(ProgramText.Lines(Shipped.Catalog.Program(new("full_load")), 5), Is.EqualTo(new[]
    {
        "when room is empty", "  if total_needed fits room", "    get total_needed", "  else", "    get batch(5)",
    }));

[TestCase("basic", true, 20, 39, 5, 5)]       // program, empty, needed, most that fit, batch, called
[TestCase("basic", false, 20, 39, 5, 0)]
[TestCase("full_load", true, 20, 39, 1, 20)]
[TestCase("full_load", true, 120, 39, 1, 1)]
public void AProgram_CallsWhatItsTextSays(string id, bool empty, int needed, int fit, int batch, int called)
```

  Loader tests, each breaking one thing in a minimal tree and asserting the error names the path: `AnUnknownWord_IsRefused` (`"get": "everything"`), `AnUnknownReading_IsRefused` (`"when": "room_is_tidy"`), `AStepWithTwoVerbs_IsRefused`, `TwoProgramsWithOneId_AreRefused`, `NoPrograms_IsRefused`.

- [ ] **Step 2:** Run `dotnet test tests/Dimenship.Core.Tests --filter "RoomProgramTests|ProgramLoaderTests"`. Expected: does not compile.
- [ ] **Step 3: Implement.** `programs.json`:

```json
{ "programs": [
  { "id": "basic", "label": "Basic", "body": [
    { "when": "room_is_empty", "do": [ { "get": "batch" } ] } ] },
  { "id": "full_load", "label": "Full Load", "body": [
    { "when": "room_is_empty", "do": [
      { "if": "total_needed_fits_room", "then": [ { "get": "total_needed" } ], "else": [ { "get": "batch" } ] } ] } ] }
] }
```

  The runner walks the tree and stops at the first `get`. `TotalNeededFitsRoom` is `room.Fits(room.TotalNeeded)`. It never names a program id.
- [ ] **Step 4:** Run the filter again, then `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"`. Expected: all pass. Give `ContentTree` and `WorldBuilder` the two programs.
- [ ] **Step 5: Commit** `feat: room programs are content, and the text shown is the tree that runs`

---

### Task 2: A bulkhead is made in one step, and half-made work has an item

**Files:**
- Modify: `dimenship/content/catalog/{items,schematics,facilities,transports}.json`, `dimenship/content/scenarios/{default_vessel,unfinished_vessel}.json`, `src/Dimenship.Core/Content/Archetypes.cs` (`ItemDefinition`), `src/Dimenship.Core/Production/` (`SchematicDefinition`), `JsonContentSource.cs`, `ContentFiles.cs`, `ItemAcceptance.cs`, `docs/Dimenship Balance.md`
- Delete: `src/Dimenship.Core/Content/WorkpieceAcceptance.cs`, `tests/**/WorkpieceLoaderTests.cs`, `tests/**/WorkpieceTests.cs`, `tools/Dimenship.Replay/scripts/revisit.json`
- Test: `tests/Dimenship.Core.Tests/Content/ShippedBalanceTests.cs`, `ScrapContentTests.cs` (new)

**Interfaces:**
- Produces: `ItemDefinition(ItemId Id, string Label, long HoldCapacity, ItemUnit Unit, bool Bot = false, bool Ejectable = false, long? PieceWeight = null)`; `long ItemDefinition.WeightOf(long quantity)` in milli-kg; `SchematicDefinition.ByRequestOnly` (bool, init); `ContentCatalog.Scrap` (`ItemId?`), the item marked `"scrap": true`, at most one. (Built without `Ejectable`: the owner let the player eject anything in storage. See What came out differently.)

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void ABulkhead_IsOneFactoryRecipe_AndStillWeighsAbout820Kilograms()
{
    var recipe = Shipped.Catalog.Schematics.Get(new("assemble_bulkheads"));
    Assert.That(recipe.Inputs, Is.EqualTo(new[] { new ItemAmount(BasicMetals, 800_000), new ItemAmount(Component, 4_000) }));
    Assert.That(recipe.Inputs.Sum(i => Shipped.Catalog.Item(i.Item).WeightOf(i.Quantity)), Is.EqualTo(820_000));
}
[Test] public void Scrap_GivesBackNinetyPercent()          // recycle_scrap: 80_000 in, 72_000 basic_metals out
[Test] public void RecyclingScrap_IsByRequestOnly()
[Test] public void OnlyRawMaterials_MayBeEjected()          // exactly matter_mix, hydrogen, basic_metals
[Test] public void NothingShipped_NamesABlankOrATreatmentLine()
[Test] public void ACountedItemAFactoryUses_WithNoPieceWeight_IsRefused()
```

- [ ] **Step 2:** Run `dotnet test tests/Dimenship.Core.Tests --filter "ScrapContentTests|ShippedBalanceTests"`. Expected: fail.
- [ ] **Step 3: Implement content.** Remove `plate_blank`, `hardened_blank`, `form_blanks`, `harden_blanks`, the `treatment_line` archetype and its four routes in each scenario, and the `workpiece` field everywhere. `assemble_bulkheads` takes 800,000 `basic_metals` and 4,000 `component`; effort stays 800. Add item `scrap` (`"kg"`, hold capacity 500,000,000, `"scrap": true`) and `recycle_scrap` (matter reactor, effort 800, energy 2,400, unlocked in every scenario, `"byRequestOnly": true`). Piece weights: `component` 5,000; `module` 20,250. Correct the two facilities' `purpose` text that names blanks or treatment.
- [ ] **Step 4: Implement code.** Remove workpiece branches from the loader, planner, `StorageMath` and `ItemTiers`. The old `PlanDraftEditor` never picks a `ByRequestOnly` recipe.
- [ ] **Step 5:** Delete replay assertions and scripts that only exercise hardening. List each in the commit body. Re-record the demo's checkpoints:
  `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`
- [ ] **Step 6:** Run `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"`. Expected: all pass. A remaining failure in the old scheduler that this recipe causes is reported, not fixed by a price.
- [ ] **Step 7: Commit** `feat: a bulkhead is one factory run, and scrap recycles at ninety percent`

---

### Task 3: Planning turns a request into a list of jobs

**Files:**
- Create: `src/Dimenship.Core/Orders/OrderPlan.cs`, `src/Dimenship.Core/Orders/IOrderWorld.cs`, `src/Dimenship.Core/Orders/OrderPlanner.cs`
- Test: `tests/Dimenship.Core.Tests/Orders/OrderPlannerTests.cs`, `tests/Dimenship.Core.Tests/Orders/FakeOrderWorld.cs`

**Interfaces:**
- Produces:

```csharp
public readonly record struct OrderId(long Value);
/// Rooms: the player's own picks, by recipe. Recipe: run this recipe, whatever storage already holds of its product.
public sealed record OrderRequest(ItemAmount Goal, StorageId? Destination = null, ExecutorId? AssemblyTarget = null,
    SchematicId? Recipe = null, IReadOnlyDictionary<SchematicId, ExecutorId>? Rooms = null);
public sealed record PlannedJob(SchematicId Schematic, int Runs, ExecutorId Room, long EstimatedTicks);
public sealed record Shortage(ItemId Item, long Quantity);
public sealed record StockUse(ItemId Item, long Quantity, IReadOnlyList<OrderId> AlsoCountedOnBy);
public sealed record OrderPlan(OrderRequest Request, IReadOnlyList<PlannedJob> Jobs, IReadOnlyList<Shortage> Shortages,
    IReadOnlyList<StockUse> Uses, bool WillOverfillStorage, long EstimatedTicks, string? Refusal);
public sealed record RoomView(ExecutorId Id, FacilityType Type, long WorkRatePerTick, long ListedTicks,
    SchematicId? LastRecipe, long SwitchOverTicks);
public interface IOrderWorld
{
    SchematicCatalog Schematics { get; }
    StorageId Storage { get; }
    IReadOnlyList<RoomView> Rooms { get; }                 // built, commandable, declaration order
    long Free(ItemId item);                                // in storage and not set aside
    bool IsUnlocked(SchematicId schematic);
    bool CanMine { get; }
    bool IsMadePassively(ItemId item);
    long? FastestLine(StorageId from, StorageId to);       // milli-units a tick; null when no built line
    StorageId BufferOf(ExecutorId room);
    StorageId? HangarFor(ItemId item);                     // non-null for a bot
    long HangarPlacesLeft { get; }                         // after bots away and bots still to be made
    IReadOnlyList<(OrderId Order, long Quantity)> CountedOn(ItemId item);   // by unfinished orders, rank order
    long StorageVolumeAfter(IReadOnlyList<ItemAmount> takenOut, IReadOnlyList<ItemAmount> putIn);   // in permille of full
}
public static class OrderPlanner { public static OrderPlan Plan(IOrderWorld world, OrderRequest request); }
```

- [ ] **Step 1: Write the failing tests**, on `FakeOrderWorld` with the shipped recipes:

```csharp
[Test] public void ABulkheadOrder_ListsOneJobPerRecipe_MakersFirst()
{   // empty storage but Matter Mix; 4 bulkheads = 3,200 kg metal + 16 components (one run, 80 kg) = 3,280 kg = 66 runs
    var plan = OrderPlanner.Plan(World().With(MatterMix, 100_000_000), new(new(Bulkhead, 4_000)));
    Assert.That(plan.Jobs.Select(j => (j.Schematic.Value, j.Runs)), Is.EqualTo(new[]
        { ("separate_basic", 66), ("press_components", 1), ("assemble_bulkheads", 4) }));
}
[Test] public void WhatStorageHas_IsNotMadeAgain()                      // 16 components held: no press job, 64 refining runs
[Test] public void AnOrderStorageCovers_HasNoJobs()
[Test] public void WhatOnlyMiningBrings_IsAShortage_AndThePlanStands()   // nothing held, CanMine: Shortage(MatterMix, 16_500_000), Refusal null
[Test] public void AVesselThatCannotMine_PlansOnHydrogen()
[Test] public void TheFirstRecipeStorageCanPayFor_IsChosen()
[Test] public void Scrap_IsNeverRecycledUnasked()                       // 10,000 kg scrap held, no mix: still a shortage of mix
[Test] public void ARequestedRecipe_RunsWhateverStorageHolds()          // Recipe recycle_scrap, 72 kg, 5,000 kg metal held: one job, one run
[Test] public void AJob_GoesToTheRoomThatFinishesItSoonest()            // counts listed work, one changeover, slowest line
[Test] public void ATie_GoesToTheFirstDeclaredRoom()
[Test] public void ThePlayersRoom_IsUsed_AndARoomThatCannotRunIt_IsRefused()
[Test] public void ABot_GoesOnlyToAFactoryWithAHangarLine()
[Test] public void ABot_WithNoPlaceInTheHangar_IsRefused()              // Refusal "The hangar has no place for another bot."
[Test] public void StockTwoOrdersCountOn_IsNamed_OnlyWhenThereIsNotEnoughForBoth()
[Test] public void AnOrderThatOverfillsStorage_SaysSo()
```

- [ ] **Step 2:** Run `dotnet test tests/Dimenship.Core.Tests --filter OrderPlannerTests`. Expected: does not compile.
- [ ] **Step 3: Implement.** Visit items in an order where every user comes before its maker, starting at the goal, summing each item's whole need before choosing its recipe once. Jobs are listed in the reverse of that visit. Recipe choice is Decision 1's, always skipping `ByRequestOnly`. A room's finish time is `ListedTicks + changeover if LastRecipe differs + max(runs × work ticks, the longest time any one line needs for the whole job)`. Room choice counts this order's own earlier jobs as listed. A room that cannot be reached by a built line from storage, or has none home, is not offered.
- [ ] **Step 4:** Run the filter, then the full quick suite. Expected: pass.
- [ ] **Step 5: Commit** `feat: an order is planned as a list of jobs from storage as it stands`

---

### Task 4: Orders live in the world, ranked, and saves become version 7

**Files:**
- Create: `src/Dimenship.Core/State/Orders.cs`, `src/Dimenship.Core/Simulation/SimulationEngine.Orders.cs`, `src/Dimenship.Core/Simulation/EngineOrderWorld.cs`
- Modify: `src/Dimenship.Core/State/WorldState.cs`, `State/VesselState.cs` (`FacilityInstance`), `State/Ledgers.cs` (`TaskRegistry.Forget` becomes internal), `Production/TaskInstance.cs`, `State/ScenarioSeeder.cs`, `State/Save/{SaveFile,WorldSave}.cs`, `Simulation/Commands.cs`, `SimulationEngine.Commands.cs`
- Test: `tests/Dimenship.Core.Tests/Orders/OrderCommandTests.cs`, `tests/Dimenship.Core.Tests/State/WorldSaveTests.cs`

**Interfaces:**
- Consumes: Task 1 `RoomProgram`; Task 3 types.
- Produces:

```csharp
public enum OrderState { Active, Complete, Cancelled }
public sealed class Order
{
    public required OrderId Id { get; init; }
    public required ItemAmount Goal { get; init; }
    public StorageId? Destination { get; init; }
    public ExecutorId? AssemblyTarget { get; init; }
    public required long PlacedAtTick { get; init; }
    public required IReadOnlyList<TaskId> Jobs { get; init; }
    public OrderState State { get; internal set; }
    public bool Held { get; internal set; }
    public long Delivered { get; internal set; }
}
public sealed class OrderBook      // WorldState.Orders
{
    public IReadOnlyList<Order> Ranked { get; }   // unfinished orders only, top first
    public IReadOnlyList<Order> All { get; }      // placing order; keeps the last 128 finished
    public Order? Find(OrderId id);
    public Order? Owning(TaskId job);
}
public enum HaulPurpose { None, Call, Return, Delivery, Unload }
// TaskInstance gains: HaulPurpose Purpose; TaskId? ForJob; OrderId? ForOrder
public sealed class Batch { public required TaskId Job; public required int Kits; public int Started; }
// FacilityInstance gains: ProgramId Program; int BatchRuns = 1; Batch? Batch; long PendingScrap

public sealed record PlaceOrder(OrderPlan Plan) : Command;
public sealed record RankOrder(OrderId Order, int Place) : Command;      // 0 is the top
public sealed record SetRoomProgram(ExecutorId Room, ProgramId Program, int Batch) : Command;   // batch 1 to 99
// SimulationEngine
public OrderPlan PlanOrder(OrderRequest request);
// CommandAccepted gains OrderId? Order
```

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void ANewOrder_JoinsAtTheBottom()
[Test] public void AnUnfinishedOrdersFinishedJob_IsNeverForgotten()      // 600 other jobs finish first
[Test] public void RankOrder_MovesOneOrder_AndKeepsTheRestInPlace()
[Test] public void PlacingAPlanWithARefusal_IsRefused_AndChangesNothing()
[Test] public void PlacingAJobInAnUnbuiltRoom_IsRefused()
[Test] public void AnOrderStorageAlreadyCovers_IsCompleteAtOnce()
[Test] public void EveryRoomStartsOnTheFirstProgram_WithABatchOfOne()
[TestCase(0)] [TestCase(100)] public void ABatchOutsideOneTo99_IsRefused(int batch)
[Test] public void AVersion6Save_IsRefused_WithAMessageThatSaysWhy()
[Test] public void OrdersRanksProgramsBatchesAndHauls_SurviveASave()
```

  The refusal reads: `This save is version 6. This build plays by new production rules and reads version 7 only.`
- [ ] **Step 2:** Run `dotnet test tests/Dimenship.Core.Tests --filter "OrderCommandTests|WorldSaveTests"`. Expected: does not compile.
- [ ] **Step 3: Implement.** Nothing works on orders yet. A job is retired only when its order is finished, so a long order never loses its first jobs. Delete the four upgraders, `ISaveUpgrader` and their tests. `EngineOrderWorld` answers `IOrderWorld` from the state: `ListedTicks` sums the remaining runs of the room's unfinished jobs, and `CountedOn` is each unfinished order's remaining input need plus undelivered goal, less what its own jobs will still make and what is already in or on its way to its rooms.
- [ ] **Step 4:** Re-record the checkpoints (Task 2's command) and run the quick suite. Expected: pass.
- [ ] **Step 5: Commit** `feat: orders are ranked in the world, and saves move to version 7`

---

### Task 5: A room calls a batch from storage, makes it and sends it home

**Files:**
- Create: `src/Dimenship.Core/Simulation/SimulationEngine.Rooms.cs`, `SimulationEngine.Hauls.cs`, `src/Dimenship.Core/Simulation/RoomReadings.cs`
- Modify: `SimulationEngine.cs` (`Tick`), `SimulationEngine.Transport.cs`, `SimulationEngine.Production.cs`, `StorageMath.cs`, `WorldSnapshot.cs`, `SnapshotBuilder.cs`, `State/VesselState.cs` (`UtilizationCategory`)
- Test: `tests/Dimenship.Core.Tests/Orders/RoomTests.cs`, `RoomTimingTests.cs`, `tests/Dimenship.Core.Tests/Orders/OrderEngine.cs` (helpers)

**Interfaces:**
- Consumes: `ProgramRunner.KitsToCall`, `IRoomReadings`, `Order`, `Batch`, `HaulPurpose`.
- Produces:

```csharp
public enum RoomWait { None, NoOrders, OrdersHeld, WaitingForDelivery, ChangingOver, MissingMaterial, StorageFull, NoPower }
public sealed record RoomState(ProgramId Program, int Batch, RoomWait Wait, ItemAmount? Missing, bool SomebodyIsMakingIt, TaskId? Job);
// ExecutorState gains: RoomState? Room (null for the extractor and pads)
public sealed record JobState(TaskId Id, SchematicId Schematic, ExecutorId Room, int Runs, int Made);
public sealed record OrderReading(OrderId Id, ItemAmount Goal, StorageId? Destination, ExecutorId? AssemblyTarget,
    int Place, OrderState State, bool Held, long Delivered, IReadOnlyList<JobState> Jobs);
// WorldSnapshot gains: IReadOnlyList<OrderReading> Orders
// StorageMath gains: long SetAside(StorageId storage, ItemId item)
```

  `OrderEngine` helpers: `Order(engine, item, quantity, ...)`, `RunUntilComplete(engine, OrderId, long limit)`, `Program(engine, room, id, batch)`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void ARoomCallsOnlyWhenItIsEmpty()
[Test] public void ABatch_IsWholeKits_AndStopsAtWhatTheJobNeeds()       // batch 10, 3 runs left: 3 kits
[Test] public void ABatch_ShrinksToTheWholeKitsStorageHas()             // batch 5, stock for 2.5 kits: 2 kits
[Test] public void KitsTravelOneAfterAnother_SoTheFirstRunStartsBeforeTheBatchIsIn()
[Test] public void ACallNeverExceedsWhatFits_WithOneRunsOutput()
[Test] public void WhatARoomCalled_AnotherRoomCannotTake()
[Test] public void TwoRoomsCallingTheLastKit_TheHigherOrderGetsAllOfIt_AndTheOtherNamesWhatIsMissing()
[Test] public void ARoomWithNothingToCall_WaitsOnItsFirstJob_AndDoesNotSkip()
[Test] public void ARerank_TakesEffectAfterTheBatchInHand()
[Test] public void ChangingTheProgramMidBatch_WaitsForTheNextCall()
[Test] public void AChangeover_StartsWhenTheBatchIsCalled_AndCosts60Ticks()
[Test] public void GoodsGoHomeToStorage_AndABotToTheHangar()
[Test] public void AFullStorage_StopsTheRoom_AndItSaysSo()
[Test] public void TheExtractor_StillFillsStorageWithHydrogen()
[Test] public void SavingAtEveryTickOfAnOrder_ContinuesIdentically()     // a 4-bulkhead order, StockedEngine, saved at every 7th tick

// RoomTimingTests, StockedEngine, Reactor Alpha. Record the measured number in the assertion's message.
[Test] public void OnBasic_AReactorWorksAboutHalfItsTime()              // refining, batch 1, Working share 40% to 55%
[Test] public void FullLoad_TakesAtMost60PercentOfBasicsTime()           // 1,000 kg Basic Metals from Matter Mix, by Recipe separate_basic
```

- [ ] **Step 2:** Run `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~Orders"`. Expected: fail.
- [ ] **Step 3: Implement the model above.**
  - A room with an old queued task is left to the old rules, and the other way round. A world never uses both; Task 12 removes the old path.
  - A call makes one haul per input per kit, in kit order, each on the fastest built line from storage, ties to the first declared.
  - Calling changes nothing unless at least one whole kit is free in storage and fits. Otherwise the wait is `StorageFull` when the kit would fit the room but for goods that cannot leave it because storage is full, else `MissingMaterial`, naming the first short input.
  - A haul loads only what its destination can take, counting what is aboard.
  - A run starts when its kit is in the room. Its output is put down when it fits; until then the room waits on `StorageFull`.
  - `UtilizationCategory` becomes `Working, Idle, WaitingForDelivery, MissingMaterial, StorageFull, Throttled, SwitchingOver, Held`. The old engine maps `WaitingInput` to `MissingMaterial` and `WaitingOutput` to `StorageFull`.
  - Journal: a job started, a job finished, and an order complete. A call or a return writes no event.
- [ ] **Step 4:** Run the filter, then the quick suite. Expected: pass. If `FullLoad_...` or the working share fails, stop and report the numbers; do not tune.
- [ ] **Step 5: Commit** `feat: a room runs its program, calling batches from storage and sending the goods home`

---

### Task 6: Hold, cancel with Scrap, and eject

**Files:**
- Modify: `Simulation/Commands.cs`, `SimulationEngine.Orders.cs`, `SimulationEngine.Rooms.cs`, `SimulationEngine.Hauls.cs`
- Test: `tests/Dimenship.Core.Tests/Orders/ChangingYourMindTests.cs`, `EjectTests.cs`, `Orders/MaterialLedger.cs`

**Interfaces:**
- Produces: commands `HoldOrder(OrderId)`, `ReleaseOrder(OrderId)`, `CancelOrder(OrderId)`, `EjectStock(ItemId Item, long Quantity)`. Test helper `MaterialLedger.Weigh(engine)`: the vessel's mass per item across storages, rooms, belts, runs in progress and waiting scrap.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void Holding_FinishesTheRun_AndSendsTheRestOfTheBatchBack_LosingNothing()
[Test] public void Releasing_CallsAgain()
[Test] public void AHeldOrder_IsPassedOver_AndTheRoomTakesTheNextOrdersJob()
[Test] public void Cancelling_ReturnsEverythingUnused()                          // cancelled at every 7th tick of a 2-bulkhead order
[Test] public void CancellingABulkheadRun_LeavesExactly820KilogramsOfScrap()
[Test] public void CancellingAMinerRun_LeavesExactly300KilogramsOfScrap()
[Test] public void AReactorsRun_FinishesAfterACancel()
[Test] public void AFinishedBot_GoesToTheHangar_AfterACancel()
[Test] public void CancelWithStorageFull_KeepsTheFinishedRunAndTheScrap_UntilThereIsSpace()
[Test] public void SavedWithScrapWaiting_ContinuesIdentically()
[Test] public void CancellingTwice_IsRefused()
[Test] public void Scrap_RecyclesToNinetyPercent_WhenOrdered()                   // 800 kg in, 720 kg of Basic Metals out
[Test] public void Ejecting_RemovesExactlyThatMuch_ForGood()
[TestCase("component")] [TestCase("scrap")] public void OnlyMarkedItems_AreEjected(string item)
[Test] public void EjectingMoreThanIsFree_IsRefused()                           // stock set aside for a room is not free
```

- [ ] **Step 2:** Run the filter `ChangingYourMindTests|EjectTests`. Expected: fail.
- [ ] **Step 3: Implement.** Hold and cancel share one routine: the batch's `Kits` drops to `Started`, and each unfinished call is cut to what it has loaded. Cancel also ends a factory's run in progress and adds the weight of its inputs to `PendingScrap`; a run waiting to be put down counts as finished goods, not as in progress. Scrap is put down before the room calls again.
- [ ] **Step 4:** Run the filter and the quick suite. Expected: pass.
- [ ] **Step 5: Commit** `feat: cancelling scraps only the run being made, and storage can be ejected`

---

### Task 7: Goods reach slots and the hangar, and pads unload

**Files:**
- Modify: `SimulationEngine.Orders.cs`, `SimulationEngine.Hauls.cs`, `SimulationEngine.Space.cs`, `SimulationEngine.Expeditions.cs`, `StorageMath.cs` (`Owed`), `EngineOrderWorld.cs`, `Simulation/Commands.cs`
- Test: `tests/Dimenship.Core.Tests/Orders/DeliveryTests.cs`

**Interfaces:**
- Produces: command `UnloadPad(ExecutorId Pad)`: hauls home everything in the pad's hold, refused when it is empty, not built, or already being unloaded.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void AConstructionUnit_IsDeliveredToItsSlot_AndTheSlotIsBuilt()
[Test] public void Bulkheads_LeaveForTheSlotAsTheyAreMade_InRankOrder()
[Test] public void ASlot_IsNeverSentMoreThanItOwes()                        // an order beyond the remainder is refused
[Test] public void CancelledWithBulkheadsOnTheLine_TheyArriveAndCount()     // and a new order for the remainder completes the price
[Test] public void ABotsPlace_IsKeptForBotsAwayAndBotsStillToBeMade()       // 6-place hangar: 2 away, 3 on order, 1 inside: refused
[Test] public void AHeldOrder_DeliversNothing()
[Test] public void Unloading_WaitsWhileStorageIsFull_AndResumes()
[Test] public void ALaunch_IsRefused_WhenThePadsHoldCannotTakeTheReturn()   // the old rule, without the old budget
```

- [ ] **Step 2:** Run the filter `DeliveryTests`. Expected: fail.
- [ ] **Step 3: Implement.** An order with a destination other than storage or the hangar sends what is free, up to what is undelivered and fits, once a tick. `Delivered` counts arrivals. The order completes when its jobs are done and `Delivered` reaches the goal; a storage order completes when its last job's goods are home. `Owed` counts undelivered quantities of unfinished orders to that slot.
- [ ] **Step 4:** Run the filter and the quick suite. Expected: pass.
- [ ] **Step 5: Commit** `feat: orders deliver to slots and the hangar, and a pad unloads on request`

---

### Task 8: Random play, the known stalls and large orders

This is the gate. Nothing after it starts until it is green.

**Files:**
- Create: `tests/Dimenship.Core.Tests/Orders/RandomPlayTests.cs`, `tests/Dimenship.Core.Tests/Orders/KnownStallTests.cs`, `docs/reviews/2026-12-16-room-programs-first-measurements.md`

**Interfaces:**
- Consumes: every command of Tasks 4 to 7, `MaterialLedger.Weigh`.

- [ ] **Step 1: Write random play.** A seeded `System.Random` in the test, never in the kernel. 100 seeds in the quick suite and 2,000 in `[Category("Slow")]`, 6,000 ticks each, on the stocked default vessel and the unfinished vessel. Every 1 to 60 ticks it does one of: place an order (any shipped item, 1 to 10), cancel, hold, release, re-rank, eject, change a program or batch, launch, unload, recycle Scrap. Refusals are expected and ignored.

```csharp
// after every tick
AssertNothingAppearedOrVanished(engine);   // recipes' own conversions, ejects, scrap and mined yields accounted for
AssertNoStorageIsOverFull(engine);
AssertEveryIdleRoomNamesACause(engine);    // Wait is None only while working
// then: release every order, deposit mined material when mining is the only shortage,
// cancel and order again what is blocked, eject Matter Mix when storage is full
AssertEveryOrderFinishesWithin(engine, ticks: 200_000);
```

  A failure prints its seed, tick and action list. One seed in ten is saved and loaded at a random tick and must match its twin.
- [ ] **Step 2: Write the known cases.**

```csharp
[Test] public void CancellingBesideTwoOrders_BothFinish()
[Test] public void TwoOrdersCancelledInTurn_TheThirdFinishes()
[Test] public void ReorderingAfterACancel_UsesWhatWasMade_AndFinishes()
[TestCase("bulkhead", 4)] [TestCase("bulkhead", 6)] [TestCase("bulkhead", 10)] [TestCase("module", 10)]
public void ALargeOrder_Finishes(string item, int pieces)               // StockedEngine; batch 1 and batch 5
```

- [ ] **Step 3:** Run `dotnet test tests/Dimenship.Core.Tests --filter "RandomPlayTests|KnownStallTests"`, Slow included. Fix kernel faults with superpowers:systematic-debugging, adding each failing seed as a named test in `KnownStallTests`. A fix that would add a hidden rule is not a fix: stop and report it.
- [ ] **Step 4:** Write the measurements: each large order's ticks at batch 1 and 5, and the two room timings from Task 5. If a large order does not finish, the result goes to the owner before any tuning.
- [ ] **Step 5: Commit** `test: random play finishes every order and loses nothing`

---

### Task 9: The replay harness plays by orders

**Files:**
- Modify: `tools/Dimenship.Replay/{Replay,ReplayScript,ReplayReport,Controllers,UnfinishedPlay}.cs`, `tools/replay-diff.sh`, `tools/Dimenship.Replay/CLAUDE.md`, scripts
- Delete: `ImprovedController.cs`; `move.json`, `e1-a-manual.json`, `e1-b-manual.json`, `situation-a-priority.json`, `situation-b-priority.json`
- Test: `tests/Dimenship.Replay.Tests/*.cs`

**Interfaces:**
- Produces: script commands `hold`, `release`, `cancel`, `rank` (with `place`), `eject` (`item`, `quantity`), `program` (`facility`, `program`, `batch`); optional script fields `program` and `batch` for every room. `ControllerContext.Order(...)` uses `PlanOrder` then `PlaceOrder`. `assign` sets `OrderRequest.Rooms`. Policies: `queue-order`, `replenishment`, `attentive`, `relaxed`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void EveryScriptCommand_GoesThroughTheKernel_AndARefusalCountsForNothing()
[Test] public void ARemovedCommand_IsAParseError()                     // priority, amend, move, relinquish, reassign
[Test] public void Pad1IsBuilt_AndTheFirstMinerFlies_WithinThe600Ticks()
[Test, Category("Slow")] public void EverySlot_CanBeFirst_AndAllFourAreFinished(file, policy, batch)  // 4 x 2 x {1, 5}; none ignored
[Test] public void AVesselThatMisspentItsMetals_StillGetsAMiner()
[Test] public void OneScript_RunTwice_GivesByteIdenticalReports()
```

- [ ] **Step 2:** Run `dotnet test tests/Dimenship.Replay.Tests`. Expected: fail.
- [ ] **Step 3: Implement.** The report's per-facility table uses the new time categories. The unfinished player, when a room or pad reports `StorageFull`, ejects 10,000 kg of Matter Mix, or all of it if less. It asserts no finishing time; a run that has not finished by its script's `endTick` fails only if nothing was built in its last 20,000 ticks, and otherwise `endTick` is raised.
- [ ] **Step 4:** Run the suite with Slow. Add all 16 runs' finishing times to the measurements review, beside the old table in `2026-12-16-known-issues.md`, and mark that file's closed items. If Pad 1 and the first miner miss 600 ticks, or a slot never finishes, report it to the owner before any tuning.
- [ ] **Step 5: Commit** `feat: the replay harness plays by orders, and all four slots finish`

---

### Task 10: The shell's models and the demo use orders

**Files:**
- Create: `src/Dimenship.Core/Presentation/{RoomReport,OrderList,WaitText}.cs`
- Modify: `src/Dimenship.Core/Presentation/{BuildQuote,ConstructionProgress,RecipeOrder,SpacePreparation,PadCargo,RecipeSupply,ExecutorCondition,StockLocations}.cs`, `src/Dimenship.ShellModel/{ComposerModel,ComposerTargets}.cs`, `ShellModel/Demo/{DemoPlaythrough,FastForward,PublisherDemo,DemoCheckpointFile}.cs`, `ShellModel/Missions/EventNews.cs`, `dimenship/demo/checkpoints/*`
- Test: the matching test files, `tests/Dimenship.Core.Tests/Presentation/{RoomReport,WaitText}Tests.cs`

**Interfaces:**
- Produces:

```csharp
public sealed record RoomJobRow(OrderId Order, int Place, SchematicId Schematic, int Made, int Runs, bool Now, bool Held);
public sealed record RoomReport(string Program, IReadOnlyList<string> ProgramLines, int Batch, string Wait,
    IReadOnlyList<(UtilizationCategory Category, int Percent)> Time, IReadOnlyList<RoomJobRow> Jobs)
{ public static RoomReport? For(WorldSnapshot snapshot, ContentCatalog catalog, ExecutorId room); }
public static class WaitText { public static string For(RoomState room, ContentCatalog catalog);
    public static IReadOnlyList<string> Warnings(OrderPlan plan, WorldSnapshot snapshot, ContentCatalog catalog); }
// ComposerModel: OrderPlan? Plan; void SetQuantity(long); void SetRoom(SchematicId, ExecutorId); CommandResult? Approve(); void Discard(); bool Refresh(...)
```

- [ ] **Step 1: Write the failing tests.** Exact copy:

| Case | Text |
|---|---|
| waiting on its batch | `WAITING FOR DELIVERY` |
| short, nobody making it | `NEEDS 2 COMPONENTS · NOBODY IS MAKING THEM` |
| short, being made | `NEEDS 2 COMPONENTS · BEING MADE` |
| storage full | `STORAGE FULL` |
| changeover | `CHANGING OVER` |
| only held orders / none | `ORDERS HELD` / `NO ORDERS` |
| no power | `NO POWER` |
| plan: mined material | `NEEDS 1,200 kg MATTER MIX: MINING ONLY` |
| plan: shared stock | `USES 2 COMPONENTS FROM STORAGE · BULKHEADS #1 NEEDS THEM TOO` |
| plan: overfill | `WILL OVERFILL STORAGE` |

  Plus `TheTimeShares_AddUpTo100`, `TheComposer_KeepsThePlayersRoomPicks_WhenStorageChanges`, `TheComposer_OffersScrapRecyclingAsARecipe`, and the existing demo suites, which must pass on orders.
- [ ] **Step 2:** Run `dotnet test tests/Dimenship.Core.Tests --filter Presentation` and `dotnet test tests/Dimenship.ShellModel.Tests`. Expected: fail.
- [ ] **Step 3: Implement.** The composer loses undo, locks, line picks and step edits: before approval the player changes only the quantity and a job's room. The plan is made again on every refresh. Approving never edits an order already placed. Demo beats that place or count plans place and count orders; no beat's text, aim or trip timing changes.
- [ ] **Step 4:** `dimenship/` must still compile: keep the old entry points it calls until Task 11. Re-record checkpoints. Run the quick suite and `dotnet build dimenship/Dimenship.csproj`. Expected: pass, with fourteen checkpoints. If a demo beat can no longer be completed in its time, report it.
- [ ] **Step 5: Commit** `feat: the composer, the projections and the demo speak in orders`

---

### Task 11: The screens

**Files:**
- Modify: `dimenship/scripts/ui/focus/operations/OperationsFocus{,.PlanControls,.PlanEditor}.cs`, `panels/FacilityInspectorPanel{,.Space}.cs`, `panels/PadControls.cs`, `panels/EventLogPanel.cs`, `focus/ExecutorCard.cs`, `focus/StorageCard.cs`, `Labels.cs`, `Conditions.cs`, `SimulationDriver.cs`, `ShellActions.cs`, `ShellContext.cs`, `focus/loadouts/*.cs`, the nearest `CLAUDE.md` files
- Test: by running the game; logic stays in Task 10's models

**Interfaces:**
- Consumes: `RoomReport`, `OrderList`, `WaitText`, `ComposerModel`, and the commands of Tasks 4 to 7 through `ShellActions.Execute`.

- [ ] **Step 1: Operations.** The order list in rank order, each with `[up] [down] [hold] [cancel]`, its jobs and how many are made. The composer shows the job list, each job with a room picker, the warnings, and APPROVE. Cancel is a two-press button reading `CANCEL: THE RUN BEING MADE BECOMES SCRAP`.
- [ ] **Step 2: Room inspector**, as the spec's "What the player sees": program name with its text, `[change]` listing the catalog's programs with their text, the batch stepper (1 to 99), the wait line, the time shares and the job list with the current one marked.
- [ ] **Step 3: Storage inspector.** Scrap appears with the other stock. Every item in storage gets an amount stepper and a two-press `EJECT` (as built; the plan first said ejectable items only) reading `EJECT 500 kg MATTER MIX: GONE FOR GOOD`.
- [ ] **Step 4:** `PadControls` sends `UnloadPad`. Remove priority, amend, move, relinquish, reassign and line pickers from every panel.
- [ ] **Step 5:** `dotnet build dimenship/Dimenship.csproj`, then run the game and take screenshots of: a room waiting, a room short of material, both programs, a storage eject, an order with each warning. Check text fits at the smallest supported window size. Send the screenshots to the owner.
- [ ] **Step 6: Commit** `feat: the console shows orders by rank, and each room's program and time`

---

### Task 12: The old rules go

**Files:**
- Delete: `src/Dimenship.Core/Simulation/{RoomBudget,Admission,EngineWorldView,SimulationEngine.Claims,SimulationEngine.PlanCommands,SimulationEngine.Explanations}.cs`, `State/ClaimLedger.cs`, all of `src/Dimenship.Core/Planning/`, `Presentation/{MoveOptions,FacilityQueue,WaitCause}.cs`, and their tests
- Modify: `SimulationEngine*.cs`, `Commands.cs`, `Ledgers.cs`, `WorldSnapshot.cs`, `WorldSave.cs`, `TaskInstance.cs`, `JsonContentSource.cs` (`initialTasks` goes; both shipped lists are empty), `WorldBuilder.cs`, every suite that uses plans
- Test: whole solution

- [ ] **Step 1: Write the failing test** `NothingLeft_KnowsPlansClaimsOrPriorities` in `CoreAssemblyTests`: no type in the assembly is named `ProductionPlan`, `CommittedPlan`, `ClaimLedger`, `RoomBudget`, `Admission`, `PlanDraft` or `Priority`.
- [ ] **Step 2: Delete**, following the compiler. `TaskScript.Conditions`, `SetTaskPriority`, `QueueTask` and the per-task hold go too. Keep `Programs/{Condition,Operand,ConditionEvaluator}` only if something still calls them; the demo's `CorridorWatch` and `MissionProgram` are separate and stay. The extractor keeps its standing run and `initialTransfers` its standing haul, now as `HaulPurpose.None` tasks the rooms never touch; `TheExtractor_StillFillsStorageWithHydrogen` guards both.
- [ ] **Step 3: Sort each deleted test** into one of three groups and list the counts in the commit body: the rule is gone; already covered by a test in `Orders/` (name it); still true and not covered (move it to orders). The third group must end empty.
- [ ] **Step 4:** Re-record checkpoints. Run `dotnet test DimenshipGame.sln`, Slow included, and `dotnet build dimenship/Dimenship.csproj`. Expected: all pass, none ignored.
- [ ] **Step 5: Commit** `refactor: plans, claims and room budgets are gone`

---

### Task 13: Documents, rehearsal and the owner's play

**Files:**
- Modify: `docs/Game Design v0.9.md` (§5.8, §5.10, §5.11's bulkhead text, glossary, changelog entry v0.9.4), `docs/Dimenship Balance.md`, `CLAUDE.md` and the nested ones for Core, content, ShellModel, operations and Replay, `docs/publisher-demo-rehearsal-sheet.md`
- Mark superseded, with a pointer to the room-programs design: the co-input room, editable production plans, demand objectives and material claims, moving committed work, and storage topology (its workpiece part) specs

- [ ] **Step 1:** Edit the documents. GDD §5.8 says rooms call from storage, a bulkhead is one factory recipe, and Scrap recycles at 90%. Set this plan's and the spec's `Status: Built`, with anything that came out differently.
- [ ] **Step 2:** Export and check: `GODOT=<console exe> tools/export-demo.sh && build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`. Expected: fourteen `ok` lines, exit 0.
- [ ] **Step 3:** `tools/rehearse.sh build/rehearsal/room-programs`. Expected: exit 0, no findings. Update the rehearsal sheet's times from its report.
- [ ] **Step 4: Commit** `docs: the design documents describe rooms that run programs`
- [ ] **Step 5: Hand to the owner** for the first ten minutes of play (the spec's last check), with the measurements review. Do not push or merge.

---

## What came out differently

The rules that came out differently from the spec are listed at the end of
`docs/superpowers/specs/2026-12-16-room-programs-design.md`. These are the steps of this plan that changed,
from the owner's decisions and the build's rulings:

- **Eject (Tasks 2, 6, 11).** `OnlyRawMaterials_MayBeEjected` and `OnlyMarkedItems_AreEjected` were turned
  round when the owner let the player eject anything in storage (2026-12-17): `ItemDefinition` has no
  `Ejectable`, the loader refuses the field, and the storage inspector offers EJECT for every item.
- **Construction units (Tasks 7, 8).** The owner's decision of 2026-12-17 added a refusal at placing for units
  a slot does not need or of another facility's kind; Task 7 had accepted any item to a slot's buffer.
- **Saves (Tasks 4 to 12).** Version 7 throughout. Each task that changed the save's shape or the content
  re-recorded the demo's checkpoints rather than moving the version, since nobody holds a version 7 save; Task
  12 removed the old plans' fields still at version 7. Task 4's save test built hauls by hand, before Task 5
  could make them.
- **Measuring (Tasks 5, 8, 9 against 10 to 13).** Tasks 5, 8 and 9 measured, and their numbers are in
  `docs/reviews/2026-12-16-room-programs-first-measurements.md`. On 2026-12-17 the owner stopped all timing:
  numbers are preliminary and tuning comes later. Task 12 did not re-run the tick-cost measurement, Task 11 took
  no real-time timings, and Task 13 did not update the rehearsal sheet's times from a rehearsal report; it
  changed only the evidence-bot wait (about 142 s at ×5) the re-recorded checkpoints give. The demo plays at
  batch 1 only.
- **Random play (Tasks 8, 12).** Task 8's final run was seeds 1 to 500 a vessel plus earlier failing seeds;
  the full run of 2,000 a vessel is run on the final code, after Task 12; it passed on 4e51f38, as did the
  rehearsal (exit 0, no findings), and ruling R35 repeats both after the final fix wave. Every quick-suite run filters
  `TestCategory!=Slow`, because a name filter alone pulled the 2,000-seed runs in.
- **The composer (Tasks 10, 11).** Task 10 built `OrderComposerModel` beside the old `ComposerModel`, so the
  Godot project kept compiling; Task 11 moved the screen onto it and deleted the old one.
- **The old rules (Task 12).** The queue executor shrank to a non-room's one standing order, and the mechanics
  tests that stood on hand-queued work moved onto rooms or onto that standing order. Of 293 deleted tests, each
  was sorted as a rule gone, covered by an order test, or moved.
- **Task 9's player.** The improved controller went with priority levels; the unfinished players eject
  Matter Mix when storage is full and cancel an order a room has said for a minute nobody is making.
- **Task 13.** The rehearsal (Step 3) is run by the controller after its own long test run, not in this task.
- **The final fix wave (after Task 13).** An order for a slot reads DELIVERING, and its slot IN TRANSIT, only
  while its goods are moving; otherwise it waits in the rooms' words (`OrderReading.Delivering` and `HelpComing`,
  `ConstructionPhase.Waiting`, appended). A held construction order reads HELD on its slot (`ConstructionPhase.Held`,
  appended; ruling R33). Both are in the spec's list.
