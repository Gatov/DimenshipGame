# A Task Books Its Material Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built, 2026-12-25 (`docs/reviews/2026-12-25-tasks-book-their-material-build-report.md`)

**Goal:** An order is one task; every task books its ingredients from the top of the ranking down; need is what tasks lack; a program's job line makes a task that lasts while its line asks for it.

**Architecture:** A new stateless collaborator, `Bookings`, walks the tasks in the order they get material and answers what each is handed and lacks. `Needs` and `RoomCall` read it where they read orders' raw materials and free stock today. `FacilityInstance.Waiting` (one job) becomes `Standing` (a list), which the call replaces whole each time the room's program runs, so the drop rule needs no code of its own. `OrderPlanner` shrinks to one job and its ingredients.

**Tech Stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1 for the shell. No new dependency.

**Spec:** `docs/superpowers/specs/2026-12-25-tasks-book-their-material-design.md`. Read it whole before Task 1, and `src/Dimenship.Core/CLAUDE.md` (*Orders and rooms*, *Determinism contract*, *Save format*). "Decision N" below is the spec's.

## Why

The spec's *Why*. In one line: the kernel plans parts where the player cannot see it, and that planning has a dead end only the player can leave. Parts made by need, by a program the player can read, remove both.

## Global Constraints

- No `float`, `double` or `decimal` in `Dimenship.Core`, and no reference from it to Godot or `Dimenship.Shell`. Quantities are milli-units in `long`.
- Declaration order is the determinism contract. Every walk over facilities, items, orders or tasks is in declaration, catalog or rank order. A dictionary is for lookup only.
- An enum that is saved or ranked is appended to, never inserted into (`Fact`, `RoomWait`, `HelpKind`).
- Nothing about a booking is saved (Decision 2). The save gains only the list of a facility's standing tasks.
- A call is decided whole and then made (`DecideCall`, `CallTally`), and a reading while paused is that deciding with nothing made. Nothing in `RoomCall` or `Bookings` may write state.
- Every command validates before it mutates.
- Saves are version 15 after Task 1. Version 14 is refused with the existing sentence, and nothing upgrades it.
- After any task that changes the save, a shipped program or what a room does, re-record the demo's checkpoints and commit them with that task:
  `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`
- After every edit: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow&TestCategory!=Medium"`. Before every commit: `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"`. If the Godot SDK is not on the feed, test the four `tests/` projects one by one and build `dimenship/Dimenship.csproj` by itself.
- **Do not run** the `Slow` tests, `tools/export-demo.sh`, `tools/rehearse.sh` or Godot itself. Those wait for the owner. Do not tune any number or time; report times that move.
- Commit per task, on the branch your worktree is on (it is cut from `claude/tasks-book-their-material-design`, which
  holds the spec and this plan), with the repository's style: a conventional prefix, a lowercase sentence about the behaviour, and a prose body saying what changed, why, and what was rejected. Do not push.
- XML doc comments on every new public or internal type say what it is, what was rejected and what breaks without the rule. They state the rule, not the story of this change.
- Player-facing words: `queued work` where the screens said `ordered work`; the player's task is still an *order*.

## Review Focus

1. **Recipes that go round in a loop.** The booking walk places a maker before the task that lacks its product, recursively. With `WorldBuilder` content where A takes B and B takes A, the walk must end and hand out no stock twice. Test in Task 2.
2. **A very large order.** `Runs × Quantity` over a goal of `long.MaxValue / 2` must not wrap. Asked amounts are computed with `checked` or capped at `long.MaxValue`. Test in Task 2.
3. **A job line for a product with several recipes and no source named** (a reactor's `job = Basic Metals`). It makes no standing task, asks for nothing, and loads as today. Test in Task 5.
4. **An eject, a hold or an UP while the game is paused.** The snapshot the command leaves reads the new lack at once, with no tick. Test in Task 4.
5. **A program changed while its facility works.** The tasks the old program made must not survive into a cycle of the new one unless one of its lines keeps them. Test in Task 5.

---

## File map

| File | Responsibility after this plan |
| :--- | :--- |
| `src/Dimenship.Core/Simulation/Bookings.cs` (new) | The booking walk: who gets which stock, and what each task lacks |
| `src/Dimenship.Core/State/Orders.cs` | `ProgramTask` replaces `WaitingJob`; `Order.Jobs` holds at most one |
| `src/Dimenship.Core/State/VesselState.cs` | `FacilityInstance.Standing` replaces `Waiting` |
| `src/Dimenship.Core/Simulation/Needs.cs` | Need is what tasks lack, less what is coming |
| `src/Dimenship.Core/Simulation/RoomCall.cs` | A job line keeps a standing task; a load takes what is handed; `job lacks material` |
| `src/Dimenship.Core/Orders/OrderPlanner.cs`, `OrderPlan.cs`, `IOrderWorld.cs` | One job and its ingredients |
| `src/Dimenship.Core/Simulation/SimulationEngine.Rooms.cs`, `.Orders.cs` | The call writes `Standing`; an order is placed with one job |
| `src/Dimenship.Core/Programs/FacilityProgram.cs`, `RuleText.cs`, `ProgramCheck.cs`, `Content/Json/ProgramJson.cs` | The new fact and the new words |
| `src/Dimenship.Core/State/Save/*` | Version 15: `programTasks` for `waiting`, an order's one job |
| `src/Dimenship.Core/Simulation/WorldSnapshot.cs`, `SnapshotBuilder.cs`, `Presentation/RoomReport.cs`, `HeldStock.cs`, `WaitText.cs` | What the screens read |
| `dimenship/content/catalog/programs.json` | The starting programs of Decision 4 |
| `src/Dimenship.ShellModel/MakeHereModel.cs`, `Programs/ProgramBlocks.cs`, `dimenship/scripts/ui/panels/*` | MAKE HERE's lines, the editor's new block, the queue's program rows |
| `tests/Dimenship.Core.Tests/Orders/RandomPlayer.cs`, `tools/Dimenship.Replay/*` | The witnesses and the tool play the new rules |

---

### Task 1: A facility keeps a list of standing tasks, and the save is version 15

Behaviour does not change: the list holds one entry wherever `Waiting` held a job. This task exists so the save moves once and every later task changes rules only.

**Files:**
- Modify: `src/Dimenship.Core/State/Orders.cs` (`WaitingJob`), `State/VesselState.cs:374`, `State/Save/SaveFile.cs:262-279`, `WorldSave.cs:68`, `WorldSave.Capture.cs:145`, `WorldSave.Restore.cs:361-381,552-555`, `WorldSave.Checks.cs:361-366`, `Simulation/RoomCall.cs` (`RoomDecision.Waiting`), `Needs.cs` (`TakenByFacilities`), `SimulationEngine.Rooms.cs` (`Call`), `SnapshotBuilder.cs:324`, `WorldSnapshot.cs` (`RoomState`), `RoomHelp.cs:305,390`, and every other reader the compiler names
- Test: `tests/Dimenship.Core.Tests/State/WorldSaveTests.cs`

**Interfaces:**
- Produces: `public sealed record ProgramTask(SchematicId Recipe, int Batches)` in `State/Orders.cs`, replacing `WaitingJob`.
- Produces: `public List<ProgramTask> Standing { get; } = new();` on `FacilityInstance`, replacing `Waiting`. At most one entry per recipe.
- Produces: `RoomDecision.Standing` (`IReadOnlyList<ProgramTask>`), replacing `RoomDecision.Waiting`.
- Produces: `RoomState.Standing` (`IReadOnlyList<ProgramTask>`) on the snapshot, replacing its `Waiting`.
- Produces: save field `programTasks` (array of `{ "recipe", "batches" }`, required, written empty) replacing `waiting`. `WorldSave.CurrentVersion == 15`.

- [ ] **Step 1: Write the failing tests** in `WorldSaveTests.cs`:

```csharp
[Test]
public void ASaveOfVersion14_IsRefused()
{
    var json = WorldSave.Write(Shipped.Catalog, Shipped.ReadyState()).Replace("\"saveVersion\": 15", "\"saveVersion\": 14");
    var result = WorldSave.Read(Shipped.Catalog, Shipped.ReadyHull, json);
    Assert.That(result.Errors.Single().Message, Does.Contain("reads version 15 only"));
}

[Test]
public void AFacilitysStandingTasks_SurviveASave()
{
    var state = Shipped.ReadyState();
    var factory = state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryA);
    factory.Standing.Add(new ProgramTask(DefaultVessel.AssembleModules, 2));
    factory.Standing.Add(new ProgramTask(DefaultVessel.PressComponents, 1));
    var loaded = WorldSave.Read(Shipped.Catalog, Shipped.ReadyHull, WorldSave.Write(Shipped.Catalog, state)).State!;
    Assert.That(loaded.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryA).Standing,
        Is.EqualTo(new[] { new ProgramTask(DefaultVessel.AssembleModules, 2), new ProgramTask(DefaultVessel.PressComponents, 1) }));
}

[Test]
public void TwoStandingTasksOfOneRecipe_AreRefusedByPath()
{
    // Write a save with the same recipe twice in vessel.facilities[i].programTasks and expect one SaveError at
    // "vessel.facilities[{i}].programTasks[1]".
}
```

Fit the read and write calls to the helpers `WorldSaveTests` already uses; the assertions stand as written.

- [ ] **Step 2: Run them and see them fail** (`dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~WorldSaveTests"`): they do not compile, since `Standing` and `ProgramTask` do not exist.
- [ ] **Step 3: Make the change.** Rename the record, replace the property with the list, and carry every reader across mechanically: a reader of `Waiting is { } w` reads `Standing` entries; the call writes `room.Standing.Clear(); room.Standing.AddRange(decision.Standing)`. The restore checks that were on `waiting` apply to each entry (batches 1 to `ProgramCheck.MostBatches`, a recipe the facility's type can run, none beside a batch **is dropped**: standing tasks may now stand beside a batch, which Task 5 relies on), and a repeated recipe is an error at `…programTasks[i]`.
- [ ] **Step 4: Run the quick tests.** All pass; `EveryFieldTheSaveWrites_IsReportedWhenMissing_UnlessTheStateHoldsItAsOptional` names `programTasks` as required.
- [ ] **Step 5: Re-record the checkpoints**, run the Medium tests in Release, and commit: `refactor: a facility keeps a list of standing tasks, and saves are version 15`.

---

### Task 2: The booking walk

**Files:**
- Create: `src/Dimenship.Core/Simulation/Bookings.cs`
- Modify: `tests/Dimenship.Core.Tests/Simulation/Collaborators.cs` (add `public Bookings Bookings()`)
- Test: `tests/Dimenship.Core.Tests/Simulation/BookingsTests.cs` (new)

**Interfaces:**
- Consumes: `FacilityInstance.Standing`, `OrderBook.Ranked`, `RoomList.UnfinishedJobs`, `RoomList.RunsLeft`, `RoomList.KitsCalledNotStarted`, `StorageMath.Free`, `CallTally.Taken`.
- Produces, all `internal`:

```csharp
/// One task as the walk met it. Order and Job are null for a task a program made.
internal sealed record TaskBooking(
    ExecutorId Room, SchematicDefinition Recipe, long Runs, Order? Order, TaskInstance? Job,
    IReadOnlyList<ItemAmount> Handed)            // one entry per recipe input, in the recipe's order
{
    public bool ByProgram => Order is null;
    public long Lacks(ItemId item);              // Runs × the input's quantity, less what was handed; 0 for an item it does not take
    public long RunsCovered { get; }             // whole runs every input's handed amount covers
}

internal sealed class Bookings(ContentCatalog catalog, WorldState state, StorageMath storages)
{
    /// Every task that asks for something, in the order they get material.
    /// `standing` replaces one room's standing tasks for this walk (what its program has kept so far this cycle).
    public IReadOnlyList<TaskBooking> Walk(CallTally? tally = null, (ExecutorId Room, IReadOnlyList<ProgramTask> Tasks)? standing = null);
    public long Lacked(ItemId item, CallTally? tally = null);     // the sum of every task's Lacks(item)
    public long Unbooked(ItemId item, CallTally? tally = null);   // stock the walk handed to nobody
}
```

- `CallTally` gains `public IReadOnlyList<ProgramTask>? StandingOf(ExecutorId room)`, null for a room not asked yet, filled by `CallTally.Call` from `RoomDecision.Standing`. The walk reads a room's standing tasks from the tally when it has them and from state otherwise.

**The algorithm**, which the signatures do not determine:

```
stock[item] = storages.Free(hold, item) − tally.Taken(item)     // present, less what calls and deliveries took
runs asked by an order's job = RunsLeft(job) − (a run in hand ? 1 : 0) − KitsCalledNotStarted(job)
                               − (batches the tally says its room is about to call for it)
runs asked by a standing task = its Batches

place(task):   for each input in recipe order: handed = min(asked, stock[item]); stock[item] −= handed
visit(task, path):
    for each input in recipe order, when asked > stock[input.Item]:
        for each standing task P not yet placed whose recipe's output is input.Item,
            facilities in declaration order, then the order they stand in:
                if P is not in path: visit(P, path + task)
    place(task)

for each order in Ranked that is not held: for its unfinished job, if it asks for any run: visit(job, [])
for each standing task still unplaced, facilities in declaration order: visit(it, [])
```

A held order's job is not visited. A room that is not built has no standing tasks. Asked amounts are `checked`; an overflow is capped at `long.MaxValue`.

- [ ] **Step 1: Write the failing tests** in `BookingsTests.cs`, over the shipped `ReadyState` with hold stock set by hand and orders added through `OrderEngine.Order`. Until Task 3 an order for Bulkheads still has a Components job, so these tests place orders whose plan is one job: Components (`press_components`, 80 kg metal a run), a dock unit (`assemble_dock_unit`, 6,000 kg), and Bulkheads with Components already in the hold.

```csharp
[Test] public void StockGoesToTheTopOrderFirst()
// Hold 100 kg metal. Order A: 16 Components (1 run, 80 kg), order B: 16 Components. Walk: A handed 80_000, B handed 20_000;
// B.Lacks(BasicMetals) == 60_000; Lacked(BasicMetals) == 60_000; Unbooked(BasicMetals) == 0.

[Test] public void AnOrderMovedUp_TakesTheStockOfThoseBelow()
// As above, then engine.Execute(new RankOrder(B.Id, 0)): B handed 80_000, A handed 20_000.

[Test] public void AHeldOrder_BooksNothing()
// Hold A: A is absent from Walk(), B handed 80_000, Unbooked == 20_000.

[Test] public void AStandingTask_ComesJustBeforeTheFirstTaskThatLacksItsProduct()
// Hold 880 kg metal and no Components. One order whose only job is assemble_bulkheads × 1 (written into the state by hand,
// since until Task 3 the planner would add a Components job), and Factory A's Standing = [press_components × 1], also by hand.
// Walk order is [press_components (ByProgram), assemble_bulkheads]; the Components task is handed 80_000 metal, the Bulkheads 800_000.

[Test] public void AStandingTaskNobodyLacks_ComesAfterEveryOrder()
// Standing = [assemble_bulkheads × 2] with no order for bulkheads: it is last in Walk().

[Test] public void RecipesThatGoRoundInALoop_EndTheWalk()          // Review Focus 1, WorldBuilder content
[Test] public void AnAmountTooLargeToMultiply_IsCapped_NotWrapped() // Review Focus 2: no negative Lacks anywhere
[Test] public void TheWalk_ChangesNothing()                          // WorldSave.Write before == after
```

- [ ] **Step 2: Run and see them fail**: `Bookings` does not exist.
- [ ] **Step 3: Implement `Bookings`** as above. It is built over the catalog, the state and the storage math and never handed the engine, like `Needs`.
- [ ] **Step 4: Run the quick tests.** All pass.
- [ ] **Step 5: Commit**: `feat: stock is handed to tasks from the top of the ranking down`.

---

### Task 3: An order is one task

**Files:**
- Modify: `src/Dimenship.Core/Orders/OrderPlan.cs`, `OrderPlanner.cs`, `IOrderWorld.cs`, `Simulation/EngineOrderWorld.cs`, `SimulationEngine.Orders.cs` (`PlaceOrder`, `RequirePlaceable`), `State/Save/WorldSave.Restore.cs` and `.Checks.cs` (an order's jobs), `Presentation/BuildQuote.cs`, `BuildVerdict.cs`, `RecipeOrder.cs`, `ConstructionProgress.cs`, `OrderList.cs`, `WaitText.cs` (`Raw`, `Warnings`), `src/Dimenship.ShellModel/MakeHereModel.cs`, `tools/Dimenship.Replay/Replay.cs`, and what the compiler names in `dimenship/scripts/ui/`
- Test: `tests/Dimenship.Core.Tests/Orders/OrderPlannerTests.cs`, `FakeOrderWorld.cs`, `OrderCommandTests.cs`, and every test this breaks

**Interfaces:**
- Produces:

```csharp
/// One input of the task: how much it takes, how much of that a new order at the bottom of the ranking would be handed,
/// and whether anybody makes the rest.
public sealed record Ingredient(ItemId Item, long Asked, long InStorage, bool BeingMade)
{
    public long Lacked => Asked - InStorage;
}

public sealed record OrderPlan(
    OrderRequest Request, PlannedJob? Job, IReadOnlyList<Ingredient> Takes,
    bool WillOverfillStorage, long EstimatedTicks, string? Refusal);
```

- `PlannedJob`, `OrderRequest` and `OrderId` are unchanged. `Shortage`, `StockUse`, `RawSource`, `RawNeed`, `OrderPlan.Jobs`, `Raws`, `Uses` and `Shortages` are deleted.
- `IOrderWorld` loses `CountedOn`, `CanMine` if nothing else reads it, and gains `long Unbooked(ItemId item)` and `bool SomebodyMakes(ItemId item)`. `EngineOrderWorld` answers the first from `Bookings.Unbooked` and the second from `RoomHelp` (the question its `SomebodyMakes(room, item)` asks, with no room asking).
- `Order.Jobs` stays an `IReadOnlyList<TaskId>` and holds **at most one**. `PlaceOrder` writes one, or none for an order storage covers at once, and the save refuses an order with more at `orders[i].jobs`.

**Rules the planner keeps** (Decision 1): the goal's recipe is `Request.Recipe` or the one unlocked recipe that is not `byRequestOnly`; the room is `Request.Rooms[recipe]` or the room of the recipe's kind that would finish first, preferring one whose program takes queued work, the first declared of equals; runs are a quotient and a remainder; with no room named, storage's free stock of the goal counts first (`Job` is null when it covers the goal); with a room named the whole amount is made. Every refusal that is not about a part stays, in the words it has. A missing ingredient is never a refusal.

- [ ] **Step 1: Write the failing tests** in `OrderPlannerTests.cs` (replace the tests of chains, raws, shortages and counted-on stock; keep those of room choice, refusals and runs):

```csharp
[Test] public void AnOrderForBulkheads_IsOneJob_AndPlansNoComponents()
// Plan 2 Bulkheads over a FakeOrderWorld with 2,000 kg metal unbooked and no Components:
// plan.Job is assemble_bulkheads × 2; plan.Takes == [ (BasicMetals, 1_600_000, 1_600_000, false), (Component, 8_000, 0, false) ];
// plan.Refusal is null.

[Test] public void WhatIsInStorage_IsWhatIsNotBooked()
// world.Unbooked(BasicMetals) == 500_000 → the metal Ingredient has InStorage 500_000, Lacked 1_100_000.

[Test] public void ALackSomebodyMakes_SaysSo()
// world.SomebodyMakes(Component) == true → the Component Ingredient has BeingMade true.

[Test] public void WithARoomNamed_TheWholeAmountIsMade_WhateverStorageHolds()      // kept, re-asserted on plan.Job
[Test] public void WithNoRoomNamed_StorageCoversTheGoalFirst()                     // plan.Job is null
```

and in `OrderCommandTests.cs`:

```csharp
[Test] public void APlacedOrder_HasOneJob()
// OrderEngine.Order(engine, Bulkhead, 2_000).Jobs.Count == 1, and no task in the registry runs press_components.
```

- [ ] **Step 2: Run and see them fail.**
- [ ] **Step 3: Shrink the planner and the plan**, and carry every reader across. `MakeHereModel` and `BuildQuote` list `plan.Takes`, one line an ingredient: `IN STORAGE` when `Lacked == 0`, else the lack and `BEING MADE` or `NOBODY IS MAKING THEM`. The `ALSO MAKES` line goes. `RecipeOrder.Progress` and `ConstructionProgress` read the one job.
- [ ] **Step 4: Mend the tests this breaks.** A test that proved a chain was planned is deleted with a line in the commit body naming it. A test that needs parts made queues them by hand, above the order that takes them. The long witnesses cannot pass until Task 9: mark `RandomPlayTests`, `KnownStallTests`, `UnfinishedPlayTests`, the replay suite's script runs and `PublisherDemoTests`' playthrough `[Ignore("Plays the old rules until Task 9 of docs/superpowers/plans/2026-12-25-tasks-book-their-material.md")]`, only where they fail, and list each in the commit body.
- [ ] **Step 5: Run the quick tests, re-record the checkpoints if `DemoCheckpointFileTests` asks, run Medium in Release, commit**: `feat: an order is one task, and plans no parts`.

---

### Task 4: A task loads what it is handed, and need is what tasks lack

**Files:**
- Modify: `src/Dimenship.Core/Simulation/Needs.cs`, `RoomCall.cs` (`Decide`, `Readings.Stock`, `FirstShort`), `SimulationEngine.cs` (construct `Bookings`, hand it to `Needs` and `RoomCall`), `SimulationEngine.Orders.cs` (`EjectStock` stays on `StorageMath.Free`), `tests/.../Simulation/Collaborators.cs`
- Test: `tests/Dimenship.Core.Tests/Orders/BookingPlayTests.cs` (new), `NeedsTests.cs`

**Interfaces:**
- Consumes: `Bookings.Walk`, `Lacked`, `Unbooked` (Task 2).
- Produces: `Needs.StillToMake(ItemId item, ExecutorId? asking, CallTally? tally = null)` keeps its signature and now answers `max(0, Bookings.Lacked(item, tally) − Coming(item, asking, tally))`.
- Produces: `Needs.Coming(ItemId item, ExecutorId? asking = null, CallTally? tally = null)`. It counts, for every item alike: a room's batch at its runs not put down, **unless its job is an order's whose goods leave storage** (`DeliversTo(order)` is not null); goods going home; unloadings; and, from Task 5, standing tasks. `TakenByOrders`, `TakenByFacilities` and the reactor-goods-only rule are deleted. `ReactorGoods` stays for its other readers.
- Produces: in `RoomCall.Decide`, the batches a job may call are capped by `TaskBooking.RunsCovered` of **its** task, where they were capped by free stock. `Readings.Stock(item)` is `Bookings.Unbooked(item, tally)` plus what this job's own task was handed.

- [ ] **Step 1: Write the failing tests** in `BookingPlayTests.cs`:

```csharp
[Test] public void ALowerOrder_CannotLoadWhatAHigherOneBooked()
// WithFactoryBeta, hold 80 kg metal. #1: 16 Components at Factory A, held back from loading by giving Factory A a program with
// no load rule (SpecPrograms.NeverLoads). #2: 16 Components at Factory B on Basic. Advance 50: Factory B has no batch and reads
// MissingMaterial with Missing == (BasicMetals, 80_000).

[Test] public void StockThatLands_GoesToTheTopmostTaskThatLacksIt()
// Two Components orders, #1 at A and #2 at B, no metal. Deposit 80 kg. Advance: A calls a kit, B does not.

[Test] public void EjectedStock_IsNeededAgain_AtOnce()               // Review Focus 4
// One Components order, 80 kg metal, paused (no Advance). Needs for BasicMetals in the snapshot is 0. Execute EjectStock(BasicMetals, 80_000):
// accepted, and the snapshot it leaves reads Needed == 80_000 for BasicMetals and the factory MissingMaterial.

[Test] public void AHeldOrder_AsksForNothing_AtOnce()
// Same world with no metal: Needed 80_000. HoldOrder: the snapshot reads no need for BasicMetals. ReleaseOrder: 80_000 again.

[Test] public void ACancelledOrder_FreesWhatItHeld()
// #1 and #2 as in the first test; cancel #1; advance: B calls its kit.

[Test] public void ReactorsMakeWhatTasksLack()
// One order: 1 Bulkhead with 4 Components in the hold and no metal, Matter Mix aboard. Advance until complete: the reactor ran
// separate_basic, and no more runs than ceil(800 / 50) = 16.
```

- [ ] **Step 2: Run and see them fail.**
- [ ] **Step 3: Rewrite `Needs` over `Bookings`** and cap `RoomCall`'s batches by the task's booking. `FirstShort` reads the first input the task's booking is short of for one run.
- [ ] **Step 4: Mend `NeedsTests`, `ReactorTests`, `RoomTests`, `DeliveryTests` and `EjectTests`** where their expectations were the old sums. A changed expectation is justified by a Decision of the spec in the test's comment or it is not changed.
- [ ] **Step 5: Quick tests, checkpoints, Medium, commit**: `feat: a task loads only what is set aside for it, and need is what tasks lack`.

---

### Task 5: A job line makes a task that lasts

**Files:**
- Modify: `src/Dimenship.Core/Simulation/RoomCall.cs` (`Readings`, `Decide`, `Refuse`), `Needs.cs` (`Coming`), `SimulationEngine.Rooms.cs` (`Call`), `SimulationEngine.Orders.cs` (`SetRoomProgram`), `RoomHelp.cs`, `RoomWaits.cs`
- Test: `tests/Dimenship.Core.Tests/Orders/ProgramTaskTests.cs` (new), `FacilityProgramPlayTests.cs`

**Interfaces:**
- Consumes: `FacilityInstance.Standing`, `RoomDecision.Standing`, `CallTally.StandingOf`, `Bookings.Walk(tally, standing)`.
- Produces, as behaviour of `RoomCall.Decide`:
  - Each `SetJob` reached whose recipe is known (one recipe that is not `byRequestOnly`) **keeps** a `ProgramTask(recipe, batches)` for this cycle, replacing one of the same recipe kept above it. Batches are `Wanted(recipe)` as today. A `SetJob` whose job comes to nothing keeps none.
  - `Readings.Need(item)` does not count this room's own standing tasks for `item` as coming (Decision 3's exception): `Needs.StillToMake(item, asking: room.Id, tally)` leaves out `asking`'s standing tasks, those in state and those kept so far.
  - `RoomDecision.Standing` is every task kept this cycle, **less the one the room loads**. A task that loads fewer batches than it had is removed too: the rest is need again (Decision 5).
  - A program-chosen job loads against the booking of its kept task, found in `Bookings.Walk(tally, (room.Id, keptSoFar))`.
- Produces: `Needs.Coming` also counts every standing task's `Batches × Output.Quantity`, except `asking`'s own.
- `SimulationEngine.Call` already replaces `room.Standing` whole (Task 1). That is the drop rule: a task whose line was not reached is not in the decision. A room that is not empty is not asked, so its standing tasks stand until its batch is done.
- `SetRoomProgram` clears `Standing` where it cleared `Waiting`.
- An order's goods still count as coming only for a batch, never for an unloaded job (Decision 3).

- [ ] **Step 1: Write the failing tests** in `ProgramTaskTests.cs`. Programs are built with `SpecPrograms` and set with `OrderEngine.Run`:

```csharp
// A factory program with two ungated need lines, deepest last, and LoadWhatJobNeeds:
//   if this has no job / if need Robot Modules > 0 / job = Robot Modules, min(need, 5)
//   if need Components > 0 / job = Components, min(need, 5)            (overwrites the job)
private static ProgramRule[] ModulesThenComponents => …;

[Test] public void AJobLineOverwritten_LeavesItsTaskStanding()
// Hold: 80 kg metal, 1 kg Technical Materials, no Components. Factory B (Basic) has an order for 1 Robot Frame.
// Factory A runs ModulesThenComponents. Advance 1: Factory A's batch is press_components × 1 and its Standing is
// [ProgramTask(AssembleModules, 1)].

[Test] public void AStandingTask_StopsAnotherFacilityMakingTheSame()
// Factory A and Factory C (built by hand) both run ModulesThenComponents; one Frame ordered at B. After 1 tick exactly one of
// them has a Modules task standing: the first declared.

[Test] public void AStandingTask_IsNotSwappedEveryCycle()
// No metal aboard (so Components cannot load). Advance 20, reading Factory A's Standing each tick: it is
// [AssembleModules × 1, PressComponents × 1] on every tick after the first, and the need for BasicMetals is 80_000 on each.

[Test] public void ATaskWhoseLineIsNoLongerReached_IsDropped()
// As above, then cancel the Frame. After 1 tick Factory A's Standing is empty and nothing is needed.

[Test] public void ATaskWhoseReasonGoesWhileItsFacilityWorks_StandsUntilTheBatchIsDone()
// Metal aboard. Advance until Factory A's batch is press_components. Cancel the Frame. Standing still holds AssembleModules.
// Advance until the batch is gone and one tick more: Standing is empty, and the Components landed in storage.

[Test] public void ALoadCutsAProgramsTask_ToWhatItBrought()
// Need 32 Components (two Bulkhead runs' worth queued at B), metal for one run only. Factory A's batch is 1 kit, its Standing holds
// no press_components entry, and the need for Components is 16_000 less.

[Test] public void AJobWithSeveralSourcesAndNoneNamed_MakesNoStandingTask()   // Review Focus 3
// Reactor A on Basic Reactor, metal needed, no Matter Mix and no Hydrogen: its Standing is empty and it reads as it does today.

[Test] public void AProgramChangedWhileItsFacilityWorks_KeepsNoTaskOfTheOldOne() // Review Focus 5
// While Factory A works on Components with AssembleModules standing, SetRoomProgram(FactoryA, Basic): Standing is empty at once.

[Test] public void ASaveInTheMiddle_ChangesNothingThatFollows()
// The first test's world: advance 40, save, load, advance 400 == advance 440 in one go, byte for byte (as
// DeterminismSurvivesASave does it).
```

- [ ] **Step 2: Run and see them fail.**
- [ ] **Step 3: Implement.** `Readings` keeps a `List<ProgramTask>` beside `Job`. `Refuse` no longer builds a single waiting job: the decision carries the kept list either way.
- [ ] **Step 4: Mend `FacilityProgramPlayTests`.** `AWaitingJob_IsChosenAgain` and `AProgramChangedWhilePaused_DropsTheWaitingJob` are restated over `Standing`. `OneFactorysShortage_IsAnothersJob` keeps its meaning: Beta's standing Bulkheads task lacks Components and Alpha's need line answers it.
- [ ] **Step 5: Quick tests, checkpoints, Medium, commit**: `feat: a program's job line makes a task that lasts while its line asks for it`.

---

### Task 6: `job lacks material`, and the program that makes its parts

**Files:**
- Modify: `src/Dimenship.Core/Programs/FacilityProgram.cs` (`Fact`, appended last), `RuleText.cs`, `ProgramCheck.cs` (`Fits`: a factory's and a reactor's, no pad's and no bot's), `Content/Json/ProgramJson.cs:109` (`"job_lacks_material"`), `Simulation/RoomCall.cs` (`Readings.Holds`), `src/Dimenship.ShellModel/Programs/ProgramBlocks.cs:148` (`Ask("job lacks material", …)`), `tests/Dimenship.Core.Tests/Orders/RandomPlayer.cs:886` (its own `Holds`, so it compiles; its rules are Task 9's)
- Modify: `tests/Dimenship.Core.Tests/Programs/FacilityProgramTests.cs` (`SpecPrograms`)
- Test: `tests/Dimenship.Core.Tests/Orders/MakesItsPartsTests.cs` (new), `Content/ProgramJsonTests.cs`, `Programs/NamedRuleTests.cs`

**Interfaces:**
- Produces: `Fact.JobLacksMaterial`. True when a job is set this cycle and the booking of its task covers less than one run (`TaskBooking.RunsCovered == 0`), the walk taken with the tasks kept so far. False with no job, and false for a job whose recipe is not known yet.
- Produces: `RuleText` prints it `job lacks material`.
- Produces in `SpecPrograms`:

```csharp
/// The spec's MAKES ITS PARTS (Decision 6): QUEUE, MODULES, COMPONENTS, LOAD. In the tests only; no shipped program holds it.
public static ProgramRule[] MakesItsParts { get; }
/// A second program for "made once": as MakesItsParts, with its two need lines also reached under `if this has no job`.
public static ProgramRule[] AnswersNeeds { get; }
```

- [ ] **Step 1: Write the failing tests** in `MakesItsPartsTests.cs`:

```csharp
[Test] public void ALoneFactory_MakesAFrameFromMetalAndTechnicalMaterials()
// ReadyHull (one factory built), hold 80 kg metal + 1 kg Technical Materials. Factory A runs MakesItsParts.
// Order 1 Robot Frame at Factory A. Recording each batch Factory A calls until the order completes (limit 2_000 ticks):
// exactly [press_components × 1, assemble_modules × 1, assemble_frames × 1], in that order. Hold ends with no Components, no Modules.

[Test] public void WithTwoFramesQueued_PartsAreMadeARunAtATime()
// Order 2 Frames (2 runs): batches are [press, modules, frames, press, modules, frames].

[Test] public void CancellingTheFrame_DropsWhatHasNotStarted_AndFinishesWhatHas()   // How we know 3

[Test] public void TwoFactoriesAnsweringOneNeed_MakeThePartsOnce()                   // How we know 4
// Factory A and B on AnswersNeeds, one Frame ordered at A: across both, press_components ran 1 time and assemble_modules 1 time.

[Test] public void AHeldOrder_LosesTheTasksMadeForIt()                               // How we know 6

[Test] public void OnBasic_TheSameOrderStops_AndSaysNobodyIsMakingThem()
// Factory A on Basic as it will ship (SpecPrograms.Basic after Task 7; until then a program of QUEUE and LOAD only):
// after 5 ticks it reads MissingMaterial, Missing == (Module, 4_000), SomebodyIsMakingIt == false.
```

and one line each in `ProgramJsonTests` (round trip of `"if": "job_lacks_material"`), `NamedRuleTests` (`ProgramCheck` refuses it in a pad's and a bot's program by path), and a `RuleText` assertion.

- [ ] **Step 2: Run and see them fail.**
- [ ] **Step 3: Implement the fact and the two programs.**
- [ ] **Step 4: Quick tests. Step 5: checkpoints, Medium, commit**: `feat: a program can ask whether its job lacks material`.

---

### Task 7: The starting programs stop at a task they cannot start

**Files:**
- Modify: `dimenship/content/catalog/programs.json` (`basic`, `full_load`, `basic_reactor`, and the `notes`), `tests/.../Programs/FacilityProgramTests.cs` (`SpecPrograms.Basic`, `FullLoad`, `BasicReactor`, `FactoryRules`), `src/Dimenship.Core/Programs/RuleText.cs`, `Simulation/RoomWaitTable.cs:83`, `src/Dimenship.ShellModel/Programs/ProgramBlocks.cs`
- Test: `tests/Dimenship.Core.Tests/Orders/StartingProgramTests.cs` (new), `Content/ProgramLoaderTests.cs`, `KnownStallTests.cs`

**Interfaces:**
- Produces: the three programs exactly as Decision 4 prints them. `basic` and `full_load`: `Choose a job` is `if no_job` / `if ordered_work` / `job ordered_work` with no `else`. `basic_reactor`: `if ordered_work` first, then `need basic_metals`, then `need technical_materials`. The JSON keys do not change.
- Produces: the words. `RuleText`: `this has queued work`, `job = next queued work`, `job is queued work`. `RoomWaitTable`: `NO RULE TAKES QUEUED WORK`. The editor's blocks read the same. A search of `src/`, `dimenship/scripts/` and `dimenship/content/` for `ordered work` (any case) finds only code identifiers and dated comments afterwards.

- [ ] **Step 1: Write the failing tests** in `StartingProgramTests.cs`:

```csharp
[Test] public void OnAVesselWithOneFactory_BulkheadsStopForWantOfComponents()        // How we know 1
// ReadyHull, 2,000 kg metal. Order 2 Bulkheads. After 5 ticks Factory A reads MissingMaterial, Missing == (Component, 4_000)
// (one run's), SomebodyIsMakingIt == false. After 500 ticks nothing has changed and no Components exist.

[Test] public void ComponentsQueuedAboveThem_GetThemGoing()
// Then order 16 Components at Factory A and RankOrder it to place 0: both orders complete within 2_000 ticks.

[Test] public void ASecondFactoryOnBasic_DoesNotHelp()
// WithFactoryBeta: the same stop, and Factory B reads NoOrders.

[Test] public void BasicReactor_TakesItsQueueFirst()
// Metal needed by a Components order and a stock order for Technical Materials queued at Reactor A, Matter Mix aboard:
// the reactor's first batch is separate_technical.

[Test] public void AQueuedTaskAReactorCannotStart_StopsIt()                          // Decision 10
// A stock order for Basic Metals from Matter Mix with none aboard, Hydrogen aboard, metal needed: after 200 ticks the reactor
// has made nothing and reads MissingMaterial for Matter Mix. Cancel the order: it makes metal from Hydrogen.
```

- [ ] **Step 2: Run and see them fail.**
- [ ] **Step 3: Change the content, `SpecPrograms` and the words.**
- [ ] **Step 4: Mend `KnownStallTests`.** The stall "two orders can count on the same factory parts" no longer exists: delete its test and say so in the commit body. `AStockOrder_WaitsBehindEveryNeed_WhileAPolicyKeepsOrdering` is inverted by Decision 4 and is restated or deleted with a line saying which.
- [ ] **Step 5: Quick tests, checkpoints, Medium, commit**: `feat: the starting programs make what is queued and stop at what they cannot start`.

---

### Task 8: The readings the screens need

**Files:**
- Modify: `src/Dimenship.Core/Simulation/WorldSnapshot.cs`, `SnapshotBuilder.cs`, `Presentation/RoomReport.cs`, `HeldStock.cs`, `StockLocations.cs`, `WaitText.cs`
- Test: `tests/Dimenship.Core.Tests/Simulation/SnapshotBuilderTests.cs`, `tests/Dimenship.Core.Tests/Presentation/` (the files beside those types)

**Interfaces:**
- Produces on the snapshot:

```csharp
/// What one task was handed of one item: Order is null for a program's task.
public sealed record BookedReading(ItemId Item, long Amount, ExecutorId Room, SchematicId Recipe, OrderId? Order);
// WorldSnapshot.Booked : IReadOnlyList<BookedReading>, in the walk's order, entries of Amount > 0 only.
```

- `NeedReading(Item, Needed, Coming, Orders, Facilities)` keeps its shape: `Orders` counts orders whose task lacks the item, `Facilities` the facilities with a standing task that lacks it. `Needs.All()` lists every item some task lacks or that is coming, reactor goods first.
- Produces in `RoomReport`:

```csharp
/// One row of a facility's QUEUE, in the order its tasks get material (Decision 7).
public sealed record QueueRow(OrderId? Order, SchematicId Recipe, int Runs, int Made, bool ByProgram, bool InHand, ItemAmount? Lacks);
public static IReadOnlyList<QueueRow> Queue(WorldSnapshot snapshot, ContentCatalog catalog, ExecutorId room);
```

  The rows are the orders with a job here and the facility's standing tasks, each standing task just above the first row that takes what it makes, else last. `InHand` is the task the room's batch is for (a program's batch in hand is a row too, `ByProgram`). `Lacks` is the first input its booking is short of.
- Produces: `HeldStock` and `StockLocations` count `Booked` as held, naming the order or `BY PROGRAM · {facility}`. Free stays `Amount − Held`.
- Produces: `public static string? WayOut(WorldSnapshot snapshot, ContentCatalog catalog, ExecutorId room)` in `WaitText`: for a room that reads `MissingMaterial` with nobody making it, of an item some unlocked factory recipe makes, `QUEUE {ITEM} ABOVE THIS, OR RUN A PROGRAM THAT MAKES IT`; null otherwise.

- [ ] **Step 1: Write the failing tests**: the queue of Decision 7's picture (a Frame ordered at Factory A on `MakesItsParts`, read after one tick: rows are Components `ByProgram InHand`, Modules `ByProgram` lacking 16 Components, the Frame lacking 4 Modules); `Booked` after the first test of Task 4; `HeldStock` naming the order; `WayOut` for the stop of Task 7 and null for a reactor short of Matter Mix.
- [ ] **Step 2: Run and see them fail. Step 3: Implement. Step 4: Quick tests.**
- [ ] **Step 5: Commit**: `feat: the snapshot says what each task holds, and a queue lists the tasks a program made`.

---

### Task 9: The witnesses and the tools play the new rules

**Files:**
- Modify: `tests/Dimenship.Core.Tests/Orders/RandomPlayer.cs`, `MaterialLedger.cs`, `RandomPlayTests.cs`, `KnownStallTests.cs`, `tools/Dimenship.Replay/Replay.cs`, `ReplayScript.cs`, `Controllers.cs`, `UnfinishedPlay.cs`, `tools/Dimenship.Replay/scripts/**`, `tools/Dimenship.Replay/CLAUDE.md`, `tests/Dimenship.Replay.Tests/*`, `tests/Dimenship.ShellModel.Tests/*` (the demo's playthrough)

**Rules:**
- `RandomPlayer` keeps its own sums. It must not call `Bookings`, `Needs` or `RoomCall`. Its model of a program run gains the kept tasks and `job lacks material`, written again from the spec, and its own hand-out of stock by rank.
- The random player plays as a person would: when a room it reads says nobody is making a part, it orders that part at a factory and ranks it above the waiting order. In a share of its sessions, by its seed, it sets a factory on `SpecPrograms.MakesItsParts` or `AnswersNeeds`.
- `UnfinishedPlay`'s `attentive` and `relaxed` order the Components their Bulkheads take, in whole runs, ranked above them, before each ORDER BULKHEADS.
- A replay script may set programs: a top-level `"programs": { "<facility id>": "<program id or one of: makes_its_parts, answers_needs>" }`, the two names answered by programs the tool holds as records equal to the tests'. Unknown ids are refused by path, as the script's other fields are.

- [ ] **Step 1: Remove every `[Ignore]` this plan added** and run the quick and Medium tests: write down which fail.
- [ ] **Step 2: Rework `RandomPlayer` and `MaterialLedger`** until `RandomPlayTests`' Medium seeds pass on both vessels: no material appears or vanishes, nothing is over full, and everything standing still names a cause.
- [ ] **Step 3: Rework the unfinished policies** until `UnfinishedPlayTests`' quick and Medium cases pass. The `Slow` set is not run.
- [ ] **Step 4: Add `programs` to the replay script**, with a test in `ReplayTests` that a script naming `makes_its_parts` for `factory_a` completes a Frame demand, and one that an unknown program is refused by path. Update the shipped scripts so each still completes its demands, by queuing parts as demands above or by naming a program; say which in the script's `notes`.
- [ ] **Step 5: Run `grep -rn "2026-12-25-tasks-book-their-material" tests tools --include=*.cs`**: no `[Ignore]` remains. Quick tests, checkpoints, Medium, commit: `test: the witnesses and the replay tool play by bookings and standing tasks`.

---

### Task 10: The shell

**Files:**
- Modify: `src/Dimenship.ShellModel/MakeHereModel.cs`, `Inspector/InspectorModel.Facility.cs`, `InspectorModel.Slot.cs`, `StandingWords.cs`, `dimenship/scripts/ui/panels/RoomControls.cs`, `OrderCards.cs`, `MakeControls.cs`, `panels/inspector/*`, and any text in `dimenship/scripts/ui/` that says `ordered work` or `ALSO MAKES`
- Test: `tests/Dimenship.ShellModel.Tests/` (the tests beside `MakeHereModel` and `InspectorModel`)

**Interfaces:**
- Consumes: `OrderPlan.Takes`, `RoomReport.Queue`, `WaitText.WayOut`, `QueueRow`.
- A facility's QUEUE renders `RoomReport.Queue`: an order's row is its card as today; a program's row is indented, reads `{ITEM} ×{amount}   BY PROGRAM · NEEDS {lack}` or `· NOW`, and has no buttons. It is a label, never a `Button` with text (`PresenterHands.Button` finds buttons by how their text starts).
- The inspector shows `WayOut` as one wrapped line under the wait line, in the warning colour.
- MAKE HERE and BUILD list `plan.Takes`. Nothing in the inspector asks for more than its 320 px.

- [ ] **Step 1: Write the failing ShellModel tests**: `MakeHereModel` over a world with no Components lists `4 COMPONENTS · NOBODY IS MAKING THEM` for one Bulkhead and still allows the press; the facility's inspector model carries the way-out line for the stop and the three queue rows of Task 8's picture.
- [ ] **Step 2: Run and see them fail. Step 3: Implement the models, then the Godot views.**
- [ ] **Step 4: `dotnet build dimenship/Dimenship.csproj`** builds with no warning this change added. Quick tests pass.
- [ ] **Step 5: Commit**: `feat: a queue shows the tasks a program made, and a waiting task says how to get it going`. Godot is not started; say in the commit body that the views are unseen.

---

### Task 11: Documents and the last check

**Files:**
- Modify: `docs/design/game-design.md` (§5.8 and the glossary: Order, Ordered Work → queued work, Need, Set Aside, a new *Booking*; a revision note), `docs/known-issues.md`, `docs/README.md` if it lists anything this replaces, `CLAUDE.md` (the "order plan" paragraph and *Kernel essentials*), `src/Dimenship.Core/CLAUDE.md` (*Namespaces*: `Bookings`; *Orders and rooms*; *Save format*: version 15; *Gotchas*), `dimenship/content/CLAUDE.md`, `src/Dimenship.ShellModel/CLAUDE.md`, `dimenship/scripts/ui/CLAUDE.md`, `tools/Dimenship.Replay/CLAUDE.md`
- Modify: a dated line at the head of each Decision this replaces: `2026-12-16-room-programs-design.md` Decisions 1 and 3, `2026-12-18-reactor-program-design.md` Decision 1, `2026-12-18-facility-programs-design.md` Decisions 2 and 5, `2026-12-22-facility-queues-design.md` Decisions 1 and 2
- Modify: the spec (`Status: Built, 2026-MM-DD`, and a closing section *What came out differently*), and this plan (`Status: Built`)

- [ ] **Step 1: Write the documents.** `known-issues.md`: close "Two orders can count on the same factory parts"; add the stop as chosen, with its two ways out; add Decision 10's five as standing. Every bullet in a `CLAUDE.md` is the invariant and a pointer, not the story.
- [ ] **Step 2: Re-record the checkpoints** and run `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"`. Everything passes.
- [ ] **Step 3: Check the spec's *How we know it works*, 1 to 10**, naming for each the test that proves it. 8 and 9 are proved at Medium only, and 10 by the playthrough test, not by an export: say so.
- [ ] **Step 4: Write the report for the owner** in `docs/reviews/2026-12-25-tasks-book-their-material-build-report.md`: what was built, every test deleted and why, every time in the demo's playthrough that moved (before and after, not tuned), what was not run (Slow tests, export, rehearsal, Godot), and anything in the spec that could not be built as written.
- [ ] **Step 5: Commit**: `docs: a task books its material, and a program makes tasks of its own`.

---

## Self-review notes

- Spec coverage: Decision 1 → Task 3; 2 → Tasks 2 and 4; 3 → Tasks 4 and 5; 4 → Task 7; 5 → Tasks 1 and 5; 6 → Task 6; 7 and 8 → Tasks 3, 8 and 10; 9 → Tasks 1 and 3; 10 → tests in Tasks 4, 5 and 7; Tests and tools → Task 9; Documents → Task 11.
- The suite is not whole between Task 3 and Task 9: the long witnesses are ignored by name in Task 3 and restored in Task 9. No other task leaves a test ignored.
