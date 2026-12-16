# Co-Input Room Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built through Task 4 and Task 6; Task 5 and the measurement not built (known issues, docs/reviews/2026-12-16-known-issues.md)

**Goal:** Any single order the planner accepts completes: lines book room when they load, every admitted schematic keeps room for one run's missing inputs and its output, and the unfinished vessel's stopgaps come out once that holds.

**Architecture:** The rounding fix lands first, alone. A new stateless collaborator, `RoomBudget`, holds the co-input rules (admission, the floors every rule counts alike, shares, bookable room) over `StorageMath`, which keeps stock, volume, belts aboard and runs pending. The engine derives each storage's admission once per tick, before transport, into never-saved scratch, and asks `RoomBudget` at every load, start and launch. Then the unfinished vessel's follow-ups: the inspector's PREPARE orders nothing, the batch limit goes, the replay policy waits for Pad 1, and the first choices are measured.

**Tech Stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1 (`dimenship/`), the replay harness (`tools/Dimenship.Replay`).

**Spec:** `docs/superpowers/specs/2026-12-16-co-input-room-design.md` (approved; "spec D2" below means its Decision 2). The follow-ups argue from `docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md` (Decision 3 as amended 2026-12-16). Read the diagnosis `docs/reviews/2026-12-16-co-input-deadlock.md` before Task 4: its numbers are the bounds below.

## Why

One order for 3.8 or more bulkheads, or 2.5 or more Robot Modules, never completes on Free play, and the unfinished vessel's cheapest slot costs six bulkheads, so no slot there can be finished and its first choices cannot be measured. The diagnosis traced it to two causes that only a kernel rule removes, and the spec chose that rule and argued it deadlock-free. This plan builds it in the order the spec fixes (the rounding defect first, with its own replay diff), keeps every task green with its own evidence, and then takes down what was built around the defect: the batch limit, the inspector's immediate order, the replay test's `[Ignore]`.

## Global Constraints

- `Dimenship.Core` holds no `float`, `double` or `decimal`, references neither Godot nor `Dimenship.Shell`, and names no shipped content id (`Core/Presentation` included). Integers only; quantities in milli-units, volumes in `StorageArchetype.FullVolume` (10⁹) ths.
- Declaration order is the determinism contract. Nothing iterates a hash order; per-item tallies are lists in first-seen order.
- The tick order (expeditions, transport, commissioning, production) is written only in `SimulationEngine.Tick`. Deriving admissions is a step inside it, not a new phase.
- Every command validates before it mutates.
- Nothing new is saved (spec D5). Saves stay version 6 with no upgrader. `DeterminismSurvivesASave_WhichIsWhatCatchesAFieldLivingOnlyInTheEngine` passes unchanged.
- Enums are appended to, never inserted into. No new `ExecutorStatus`, `PostponeReason` or `EventCode` (spec D7).
- `tools/replay-diff.sh` will differ from Task 4 on. The bar is the spec's: **no demand ready before a task becomes unready after it unless the review explains why and the owner accepts it.** An implementer cannot accept for the owner: a newly unready demand is reported to the controller, never tuned around.
- The rounding fix (spec D6) is its own task and commit, with its own replay diff and review section, before booking.
- Prices are unchanged (6, 10, 16, 24 bulkheads). Content is unchanged.
- Say **slot** or **space**, never "bay", for a facility position.
- NUnit stays at 4.5.1. Test names read as sentences with underscores between clauses.
- New types carry XML doc comments that say why and name the failure they prevent, in the register of their file.
- Commits: `feat:` / `fix:` / `test:` / `docs:` plus a lowercase declarative sentence about behaviour, a prose body, ending `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Branch `claude/co-input-room`; do not switch, do not push, never bare `git stash`.
- Godot runs one process at a time. Console exe: `C:/Users/gmvov/AppData/Local/Programs/Godot/Godot_v4.7.1-stable_mono_win64/Godot_v4.7.1-stable_mono_win64_console.exe`.

## Review Focus

1. A plan held with its kit half delivered, then released, beside a second plan at the same buffer: both complete, and the held plan never leaves the admitted prefix. (Task 4)
2. A plan cancelled with stock left in a factory buffer that nothing queued there consumes, then a new order through that buffer: the new order waits at its source reading `DestinationFull`, no belt freezes, and nothing throws. (Task 4)
3. An expedition away while a feed fills its pad's hold, and a launch while cargo is aboard a line into the pad: the return lands on its tick, and the launch counts the cargo aboard. (Task 4)
4. A save taken mid-way through a large order, with cargo aboard and the queue partly admitted: loading it and continuing is byte-identical to never saving. (Task 4)
5. A standing (open-ended) feed into a buffer whose facility has two-input work queued: it stops at its share, and the partner input still arrives. (Task 4)

## Calls the plan makes

> **Amended 2026-12-16, at Task 4.** Task 4's measurements revised spec Decisions 2 to 4, and Calls
> 3, 4, 5 and 6 below are superseded where they differ:
> - the one sum is kept per owner;
> - a facility's configured schematic keeps no floor, so Call 6's "configured term" is gone;
> - a task with no run left to start keeps no input kit;
> - only the head owner books past its floor, and the shares are taken within its own inputs that
>   arrive by line;
> - work queued by hand counts the plans' surplus.
>
> The spec governs. The tasks below are left as written.

These are choices the spec leaves open; each is the plan's, with its reason, for the controller to check.

1. **Admission is derived once per tick and held for the tick** (`SimulationEngine._admitted`, scratch like `_powerGrants`, rebuilt from state after `AdvanceExpeditions` and before transport, never saved). The spec's "derived each tick". Deriving it at every room question costs a queue scan per load attempt per line per tick, which the 100,000-tick unfinished runs cannot afford. Holding it for the tick is safe: within a tick tasks only finish, so a stale prefix over-reserves a finished task's kit until the next tick, and a prefix that could grow grows one tick late. Between ticks (commands, the public `RoomForDelivery`, a launch's room check) the admission is derived live from state by the same method.
2. **The co-input rules live in a new collaborator, `RoomBudget`**, not in `StorageMath`. `StorageMath` keeps what a storage physically holds and what is aboard or pending; `RoomBudget` decides who may take room. `StorageMath` is already 550 lines, and the output floors need admissions, which would otherwise make `StorageMath` depend on queues twice over.
3. **Admission, booking, the run rule and the launch all measure one sum, `L = Σ_X Vol(max(base(X), Floor(X)))`, against `FullVolume − Returning(S)`** (spec D2 and D3 as amended at plan review). There is no reserve one of them counts and another does not, which is what makes an admitted kit's missing inputs always bookable and the admitted prefix never shrink; `RoomBudget` computes `L` in one private method that all four call, so the rules cannot drift apart in code either.
4. **`NeedIn(S, X)` is a per-item maximum over the admitted schematics, not a sum**, as the spec's table says. **`NeedOut(S, X)` is a per-item maximum per facility, summed over the facilities working out of `S`, built or not**, over each facility's configured schematic and its admitted tasks; `Floor = NeedIn + NeedOut`. `Admission` carries both lists, so `RoomWatch` and the tests can read them.
5. **A share's weight is `Vol_S(NeedIn(S, X))`**: "one run's volume of each input". The room shared is `R = FullVolume − Returning(S) − Σ_X Vol(NeedOut(S, X))`. `ShareVolume(X) = max(Vol(NeedIn X), R × w_X / Σ w)`, integer division; `R × w_X` ≤ 10¹⁸ fits a `long`. An item that is no admitted input has no share.
6. **A facility switching over counts both schematics**: its configured one through `NeedOut`'s configured term, and its target's through the target task, which is admitted (a switch-over is begun only toward a task `CanStart` passed, and `CanStart` refuses an unadmitted task). No special case for the target is written; the spec's monotonicity argument is what keeps the target admitted.
7. **`Unload` lands a head by the exact physical check alone** (`StorageMath.MostThatLands`: stock only, no bookings, no reservations), because the cargo landing *is* the booking; counting it, or a reservation made after it loaded, would refuse it its own room. `Freeze` stays as the defensive path.
8. **A production deposit and `Room` are exact and count cargo aboard**; `TryDeposit` asks `StorageMath.Fits(..., countAboard: true)` instead of comparing a quantity to a floored room, or the rounding defect of spec D6 would make `RunAwaitingDeposit` reachable.
9. **`StorageMath.Fits` gains `countAboard`, and the reservation-aware check moves to `RoomBudget.FitsBesideReservations`.** A launch counts cargo aboard (spec D1); `EngineWorldView.HangarHasRoom` does not, because it already adds every unfinished transfer's undelivered remainder, which includes what is aboard, and counting it twice would refuse a bot that fits. An expedition's landing stays physical (its room is held by `Returning`, which booking never takes).
10. **A transfer whose source has nothing spendable reports its source**, and `DestinationFull` only when the source has stock and the destination has no room; an empty line short of both reads `NothingToCarry`, as today.
11. **Bounds for 3.75 and 3.8 bulkheads** are the 4-bulkhead bound (4,348); the prototype has no count for them and they are smaller orders.
12. **The property check's horizon** is `2 × (Σ_runs (⌈effort ÷ workRate⌉ + switchOverTicks + L) + Σ_transfers ⌈quantity ÷ throughput⌉ + L)`, `L` the sum of every built line's `LengthTicks`: a serial schedule in which every run pays a switch-over and waits a full trip along every line, doubled. It is loose on purpose: it catches waiting for good, not slowness, which the shipped bounds catch.
13. **The slow tests are `[Category("Slow")]`**, run by default and skippable with `--filter "TestCategory!=Slow"`; the exhaustive sweep is also `[Explicit]`.
14. **The replay review is `docs/reviews/2026-12-16-co-input-room-replays.md`**, dated as the spec so the pair sort together. "Re-record the reports the reviews cite" is read as: the new review carries every changed number; older dated reviews are records of their day and are not edited.
15. **The inspector test lives in ShellModel.Tests and pins the player's sequence**, not the panel: the order lived only in Godot code, which no suite reaches. The panel half is the deletion of the one code path that ordered (Task 1 Step 4 greps for it).

## File Structure

| File | Responsibility |
| :--- | :--- |
| `src/Dimenship.Core/Simulation/Admission.cs` (new) | `Admission`: one storage's admitted prefix and its `NeedIn` and `NeedOut` |
| `src/Dimenship.Core/Simulation/RoomBudget.cs` (new) | Admission, the kit invariant over the floors, shares, bookable room, the reservation-aware fit |
| `src/Dimenship.Core/Simulation/StorageMath.cs` | Exact occupancy, `RunFits`, aboard, pending, `MostThatLands`, `MostWithin` |
| `src/Dimenship.Core/Simulation/SimulationEngine{,.Transport,.Production,.Expeditions}.cs`, `EngineWorldView.cs` | Wiring: per-tick admission, booking at load, exact landing and deposit |
| `tests/Dimenship.Core.Tests/Simulation/RoomWatch.cs` (new) | Per-tick invariants, re-derived from state independently of `RoomBudget` |
| `tests/Dimenship.Core.Tests/Simulation/CoInputRoomTests.cs` (new) | Shipped orders, frames at full, the Review Focus cases |
| `tests/Dimenship.Core.Tests/Simulation/RoomBudgetTests.cs` (new) | The collaborator's rules |
| `tests/Dimenship.Core.Tests/Simulation/CoInputPropertyTests.cs`, `RandomVessel.cs`, `PlanHorizon.cs` (new) | Seeded property check and the shipped sweep |
| `tests/Dimenship.ShellModel.Tests/PreparingFirstTests.cs` (new) | The prepare-then-Pad-1 sequence |
| `docs/reviews/2026-12-16-co-input-room-replays.md` (new) | Every replay that moved, and why |

---

### Task 1: Confirming a preparation orders nothing

**Files:**
- Modify: `dimenship/scripts/ui/panels/FacilityInspectorPanel.Space.cs` (field `_orderAfterPrepare` and its doc, lines 31-39; its use in `Preparing`, lines 119-130; its set in `OnPreparePressed`, line 178, and that method's doc, 152-156; the class summary's wording of ORDER), `dimenship/scripts/ui/panels/FacilityInspectorPanel.cs:191`
- Modify: `dimenship/scripts/ui/CLAUDE.md` (the inspector bullet: "the first batch ... is ordered on the **next snapshot**" and "CONFIRM PREPARE orders at once, so ..."), `docs/reviews/2026-12-16-unfinished-vessel-first-choices.md` (its last section: the owner chose the third option, built here)
- Test: `tests/Dimenship.ShellModel.Tests/PreparingFirstTests.cs` (new)

**Interfaces:**
- Consumes: `PrepareSpace`, `SpacePreparation.For`, `ConstructionOrder.For`, `OrderGoal`, the test `Vessel`.
- Produces: nothing new. After this task the inspector sends exactly one command from CONFIRM PREPARE (`PrepareSpace`), and `OrderRemainder` is reached only from the ORDER button's handler.

- [ ] **Step 1: Write the test.** `PreparingASlotBeforePadOne_KeepsTheOpeningMetalsFree_AndPadOneIsBuiltAsIfItWerent`, on two games of `new Vessel("unfinished_vessel")`. In the first, `Execute(new PrepareSpace(reactor_b))` is accepted, then one `Tick()` (the snapshot on which the panel used to order). Assert: `Engine.Snapshot.Plans` is empty; `Engine.Free(hold, basic_metals)` is 2,400; `SpacePreparation.For(...).State` is `Preparing` and its `Remainder` is not null (ORDER BULKHEADS is offered, not taken). Then in both games order Pad 1 at the same tick as `ShippedPads.Build` does (`ConstructionOrder.For` → `OrderGoal(order.Goal, order.Destination)`) and advance until `dock_a` is built, at most one operational hour. Assert both are built on the same tick.
- [ ] **Step 2:** Run `dotnet test tests/Dimenship.ShellModel.Tests --filter PreparingFirstTests`. Expected: PASS. The kernel never ordered; the order lived in the panel. The test pins the sequence the amendment protects, and Step 4 is the panel's half.
- [ ] **Step 3: Remove the order.** Delete `_orderAfterPrepare`, its branch in `Preparing` (with the early `return` that hid ORDER after a refused first batch), its set in `OnPreparePressed` and its clearing in `FacilityInspectorPanel.cs`. `OnPreparePressed` accepted now only clears the feedback line. Reword the doc comments: PREPARE fixes the price and lays the supply line and orders nothing; ORDER BULKHEADS is the player's second, separate press (unfinished vessel spec Decision 3, amended). The inspector then has no render path that sends a command.
- [ ] **Step 4: Check.** Run `dotnet build dimenship/Dimenship.csproj` (no warnings added) and Grep `_orderAfterPrepare` over `dimenship/` (no match) and `OrderRemainder(` over the same file (one call, in the ORDER handler). Update the two notes.
- [ ] **Step 5:** Run `dotnet test tests/Dimenship.ShellModel.Tests`. Expected: all pass.
- [ ] **Step 6: Commit** `fix: confirming a slot's preparation orders nothing, and the bulkheads are a second press`

### Task 2: A run whose output takes exactly its inputs' room starts in a full buffer (spec D6)

**Files:**
- Modify: `src/Dimenship.Core/Simulation/StorageMath.cs` (replace `RoomAfterConsuming`, lines 529-550), `src/Dimenship.Core/Simulation/SimulationEngine.Production.cs` (`CanStart`, lines 388-401, and its comment)
- Create: `docs/reviews/2026-12-16-co-input-room-replays.md`
- Test: `tests/Dimenship.Core.Tests/Simulation/StorageMathTests.cs`, `tests/Dimenship.Core.Tests/Simulation/CoInputRoomTests.cs` (new)

**Interfaces:**
- Produces:
  - `private long OccupancyAfter(StorageInstance storage, IReadOnlyList<(ItemId Item, long Delta)> change)`: the occupancy the storage would read after the signed change, each item's resulting holding floored once, exactly as `OccupiedVolume` floors a holding. Task 3 adds a `countAboard` parameter.
  - `public bool RunFits(StorageInstance storage, SchematicDefinition schematic)`: `OccupancyAfter(storage, [−each input, +output]) ≤ FullVolume`. `RoomAfterConsuming` is deleted (its only caller is `CanStart`).

- [ ] **Step 1: Write the failing tests.**
  - `StorageMathTests.RunFits_AtExactlyFull_WhenTheOutputTakesExactlyItsInputsVolume`: items M (`holdCapacity` 3,000) and F (1,500) in a full-hold buffer holding 3,000 M; schematic 50 M → 25 F. `RunFits` is true.
  - `StorageMathTests.RunFits_IsFalse_WhenTheRunWouldLeaveTheBufferOverFull`: the same with F at 1,000. False.
  - `CoInputRoomTests.AssembleFrames_StartsInAFactoryBufferFullOfModules`: `Shipped.State()` with `factory_a_buffer` holding exactly 3,000 `module` (1,000 permille) and nothing else, an engine over it, one run of `assemble_frames` queued on `factory_a` by `QueueTask`. Advance until the task's `FirstStartedAtTick` is set, at most `factory_a`'s switch-over ticks + 2. It starts, and `FillPermille(factory_a_buffer)` never exceeds 1,000.
- [ ] **Step 2:** Run `dotnet test tests/Dimenship.Core.Tests --filter "StorageMathTests|CoInputRoomTests"`. Expected: does not compile (no `RunFits`). Against today's `CanStart` the frames test would fail, `RoomAfterConsuming` answering 24 frames for a run of 25.
- [ ] **Step 3: Implement** `OccupancyAfter` and `RunFits`; `CanStart` reports `DestinationFull` when `!RunFits`.
- [ ] **Step 4:** Run `dotnet test DimenshipGame.sln`. Expected: all pass.
- [ ] **Step 5: Replay diff.** Run `tools/replay-diff.sh master`. Create the review with a Status line, a one-paragraph summary, and section `## 1. The rounding fix (spec Decision 6)`: the identical/differ count, then one row per differing run: script, policy, demand, ready tick before, after, and why. Apply the bar; a newly unready demand stops the task and goes to the controller.
- [ ] **Step 6: Commit** `fix: a run that fits its buffer exactly starts, and none leaves it over full`

### Task 3: The room budget (spec D1 to D4, arithmetic only)

Nothing calls the new members yet, so behaviour is unchanged; Task 4 wires them.

**Files:**
- Create: `src/Dimenship.Core/Simulation/Admission.cs`, `src/Dimenship.Core/Simulation/RoomBudget.cs`
- Modify: `src/Dimenship.Core/Simulation/StorageMath.cs`, `tests/Dimenship.Core.Tests/Simulation/Collaborators.cs`
- Test: `tests/Dimenship.Core.Tests/Simulation/RoomBudgetTests.cs` (new), `StorageMathTests.cs`

**Interfaces:**
- Consumes: Task 2's `OccupancyAfter`, `RunFits`.
- Produces, in `StorageMath` (all derived from state, nothing cached but a constructor index of lines by destination, `_linesInto`, in declaration order):
  - `long Aboard(StorageId storage, ItemId item)`: belt cargo of that item on every line whose `To` is `storage`.
  - `long Pending(StorageId storage, ItemId item)`: one run's output of that item for each built facility working out of `storage` whose current task is `RunActive` or `RunAwaitingDeposit`.
  - `OccupancyAfter(..., bool countAboard)`: with `countAboard`, each item's holding includes its `Aboard` before flooring.
  - `bool Fits(StorageId storage, IReadOnlyList<ItemAmount> amounts, bool countAboard = false)`: Task 4 removes `besideReservations` from it; this task adds the parameter beside it.
  - `long MostThatLands(StorageId storage, ItemId item)`: the most of `item` whose deposit keeps the exact occupancy (stock only) at or under `FullVolume`; 0 where `Room` answers 0.
  - `internal static long MostWithin(long capacity, long volume)`: the largest amount `T` with `⌊T × FullVolume ÷ capacity⌋ ≤ volume`, which is `⌊((volume + 1) × capacity − 1) ÷ FullVolume⌋`, and 0 for a negative volume or a capacity of 0.
  - `long VolumeOf(StorageId storage, ItemId item, long amount)` and `long ReturningVolume(StorageId storage)`, made reachable for `RoomBudget`.
- Produces, `Admission`: `internal sealed record Admission(IReadOnlyList<TaskId> Tasks, IReadOnlyList<ItemAmount> NeedIn, IReadOnlyList<ItemAmount> NeedOut)` with `long Floor(ItemId item)` (the two summed) and `static Admission None`.
- Produces, `internal sealed class RoomBudget(ContentCatalog catalog, WorldState state, Resolver resolve, StorageMath storage)`:
  - `Admission Admit(StorageId storage)`
  - `bool KitHolds(StorageId storage, Admission admitted)`
  - `long Bookable(StorageId storage, ItemId item, Admission admitted)`
  - `long? ShareVolume(StorageId storage, ItemId item, Admission admitted)`
  - `bool RunFits(StorageInstance storage, TaskInstance task, Admission admitted)`: false for a task not in `admitted.Tasks`.
  - `bool FitsBesideReservations(StorageId storage, IReadOnlyList<ItemAmount> amounts, bool countAboard)`: the kit invariant over `Admit(storage)` with the amounts added to the base (spec D1's launch check, reading the same sum as everything else).
- Produces, tests: `Collaborators` gains `RoomBudget Budget` and an overload `Over(ContentCatalog catalog, WorldState state)` for a world an engine has already moved.

The rules, for one storage `S` with the per-item tally `base(X) = Stock + Aboard + Pending` (the spec's terms), and one private sum every rule calls (Calls, 3):

```
L(base, floors) = Σ_X Vol_S(max(base(X), Floor(X)))      fits when  L ≤ FullVolume − Returning(S)
```

- **Admit.** The queued work is the unfinished `Produce` tasks on facilities working out of `S`, held or not, at any priority, merged across those facilities by task id. For the first `k` tasks, `NeedIn_k(X)` is the most of `X` one run of any of their schematics takes, and `NeedOut_k(X)` is the sum, over every facility working out of `S` (built or not), of the most of `X` one run makes of that facility's configured schematic or of one of those `k` tasks queued on it. `NeedOut_0` is the configured schematics alone. Stop at the first `k` for which `L(base, NeedIn_k + NeedOut_k)` does not fit. A storage no facility works out of (the hold, a pad's hold, a hangar) admits `None`, whose floors are empty.
- **KitHolds.** `L(base, Floor)` fits.
- **Bookable(X).**
  ```
  0 if X is taken by some unfinished queued work at S and by no admitted task (spec D2 rule 1)
  other   = Σ_{Y ≠ X} Vol(max(base(Y), Floor(Y)))
  byKit   = MostWithin(cap_X, FullVolume − Returning(S) − other) − base(X)
  byShare = ShareVolume(X) is { } v ? MostWithin(cap_X, v) − (Stock(X) + Aboard(X)) : unlimited
  Bookable = max(0, min(byKit, byShare)); 0 where Room answers 0 (unknown, not accepted)
  ```
  When `KitHolds`, `FullVolume − Returning(S) − other ≥ Vol(Floor(X))`, so `byKit ≥ Floor(X) − base(X) ≥ NeedIn(X) − Stock(X) − Aboard(X)` (because `Pending(X) ≤ NeedOut(X)`), and `byShare ≥ NeedIn(X) − Stock(X) − Aboard(X)` (because a share is at least `Vol(NeedIn X)`). That is the spec's "an admitted kit's missing inputs are always bookable", written as arithmetic; the doc comment on `Bookable` carries it.
- **ShareVolume(X)** as Calls 5; null unless `NeedIn` has two or more items and `X` is one of them.
- **RunFits(admitted).** The task is in `admitted.Tasks`, and `L` fits with `Stock(X) − in(X)` for each input and `Pending(output) + out`. A run whose output stays within its floor raises `L` by nothing.

- [ ] **Step 1: Write the failing tests** (`RoomBudgetTests`, through `Collaborators.Over`, unless named otherwise):
  - `StorageMathTests.MostWithin_IsTheLargestAmountWhoseFlooredVolumeFits`: `MostWithin(1_500, 16_666_666)` is 25, `MostWithin(1_500, 16_666_665)` is 24, `MostWithin(1_000, -1)` is 0.
  - `StorageMathTests.Aboard_CountsEveryBeltBoundForTheStorage_AndNothingElse`, `Pending_IsTheOutputOfRunsInProgressThere`.
  - `Admission_IsTheLongestPrefixWhoseKitsFit_InTaskIdOrder`: a buffer with room for two schematics' kits and a third whose kit does not fit, then a fourth tiny one: `Tasks` is the first two; the fourth is not admitted.
  - `AHeldTask_StaysInThePrefix`.
  - `NeedIn_IsTheMostOneRunOfAnyAdmittedSchematicTakes_NotTheSum`.
  - `NeedOut_CountsTheConfiguredSchematic_WithNothingQueued_AndOnAnUnbuiltFacility`, and `NeedOut_CountsEveryAdmittedOutput_NotOnlyTheBulkiest`.
  - `AnInputOnlyUnadmittedWorkTakes_IsNotBookable`, and `AnItemNoQueuedWorkTakes_IsBookableUpToTheRoom` (a construction unit into its unbuilt slot).
  - `ABooking_NeverTakesAnUnfilledKitsRoom`: one input fills to everything above the partner's kit and every output floor, and no further.
  - `ABookingWithinItsKit_IsAllowed_WhenTheBufferIsAtTheEdge`.
  - `ABookingWithinAKit_IsAllowed_WithAnIdleFacilitysHoldBack_AtTheAdmissionEdge`: the case the plan review found. A two-input schematic `P` (inputs A and B, output Q, `Vol(Q)` well above zero) on one idle facility whose configured schematic is a different one making R. Stock A to its whole kit, put no B, and fill the rest of the buffer with A beyond the kit until one more milli-unit of A would push `L` past `FullVolume` (the admission edge: `P` is admitted, `KitHolds` is true, and the idle facility's output floors for Q and R are both counted). `Bookable(B)` is at least B's kit, and booking exactly B's kit leaves `KitHolds` true. The test's comment names the plan review's finding (a reserve booking counted and admission did not, which refused B here for good), so a return to that rule is recognised.
  - `TheAdmittedPrefix_KeepsEveryUnfinishedTask_AcrossARunsStartAndCompletion`: on `Shipped.State()` with `factory_a` built and idle, queue by hand one run each of `form_blanks`, `press_components` and `assemble_bulkheads` on `factory_a`, and stock `factory_a_buffer` so that all three are admitted with `L` within one output's volume of `FullVolume − Returning`. Through `Collaborators.Over(catalog, state)`, record `Admit`; then mutate the state as the engine would, re-deriving `Admit` after each step: start `press_components`' run (inputs withdrawn, `RunActive`, the output now `Pending`); complete it (the output deposited into Stock, the task finished, `factory_a` idle); switch `factory_a`'s configured schematic to `assemble_bulkheads` (a switch-over's end); hold and release the bulkheads' task (`TaskInstance.Held`); and cut `form_blanks` to nothing (cancel by truncation). After every step, each task that was admitted and is still unfinished is still admitted, and `KitHolds` is true. The completion step is the one the first version failed, as the idle facility reserved its bulkiest output again.
  - `AShare_IsNeverBelowAKit`, and `ASingleInputBuffer_HasNoShare`.
  - `FactoryAlphasShares_Are268_335And335Permille`: on `Shipped.Engine()`, with one run each of `form_blanks`, `press_components` and `assemble_bulkheads` queued on `factory_a` by hand and `factory_a` idle, `ShareVolume ÷ 1_000_000` is 268 for `basic_metals`, 335 for `hardened_blank` and 335 for `component` (`R` = 1,000 − 3 × 20 output floors = 940 permille, split 16 : 20 : 20).
  - `RunFits_HoldsTheKitFloor`: a run whose inputs sit inside their kit frees no room for its output.
  - `RunFits_IsTrue_ForAFedAdmittedRun_WhoseOutputItemIsNotAlreadyInTheBuffer`, at the admission edge: no reserve but the floor is needed for a fed run to start. `RunFits_IsFalse_ForAnUnadmittedTask`.
  - `FitsBesideReservations_IsTheKitInvariant_WithTheAmountsAdded`: at a pad's hold (no floors), it is today's `Returning` check, so a launch reads as before.
- [ ] **Step 2:** Run `dotnet test tests/Dimenship.Core.Tests --filter "RoomBudgetTests|StorageMathTests"`. Expected: does not compile.
- [ ] **Step 3: Implement.** Doc comments cite spec D1 to D4 and say what each rule prevents.
- [ ] **Step 4:** Run `dotnet test DimenshipGame.sln`, then `tools/replay-diff.sh HEAD`. Expected: all pass; `48 identical, 0 differ, 0 failed`.
- [ ] **Step 5: Commit** `feat: the kernel can say what room a storage owes its admitted kits, and what a line may book`

### Task 4: Lines book room, and every admitted kit keeps its room (spec D1 to D5, D7)

**Files:**
- Modify: `src/Dimenship.Core/Simulation/SimulationEngine.cs` (`_budget`, built after `_storage` and handed to `_view`; `_admitted`; an `AdmitWork()` call in `Tick` after `AdvanceExpeditions`; `RoomForDelivery`), `tests/Dimenship.Core.Tests/Simulation/Collaborators.cs` (`View()` passes the budget), `SimulationEngine.Transport.cs` (`Unload`, `CanLoad`, comments on `StepHauler`, `Load`, `Freeze`), `SimulationEngine.Production.cs` (`CanStart`, `TryDeposit`), `SimulationEngine.Expeditions.cs:184` (launch), `EngineWorldView.cs:89`, `StorageMath.cs` (delete `RoomForDelivery`, the private `ReservedVolume`, `OutputOf`, the plain `RunFits`, and `Fits`'s `besideReservations`; `Room` becomes exact and counts aboard)
- Modify, notes: `src/Dimenship.Core/CLAUDE.md` (the conveyor bullet: loading asks the destination, a booked head always lands, freezing is defensive and unreachable in play; the `RoomForDelivery` sentences in the expedition bullets; the Gotchas' "A large order does not complete yet" sentence becomes the fix), `docs/reviews/2026-12-16-co-input-deadlock.md` (Status: fixed, naming this plan), `docs/superpowers/specs/2026-09-04-conveyor-belt-design.md` (a dated amendment note under its Status line: since 2026-12-16 `CanLoad` asks the destination and a line books room at loading, superseding the decision that loading ignores the destination; cite the co-input spec), `docs/Game Design v0.9.md:234` (below), `docs/superpowers/specs/2026-12-16-co-input-room-design.md` (Status: Built)
- Test: `tests/Dimenship.Core.Tests/Simulation/RoomWatch.cs` (new), `CoInputRoomTests.cs`, `tests/Dimenship.Core.Tests/Production/TransportTests.cs`; existing tests as Step 6 says
- Regenerate if moved: `dimenship/demo/checkpoints/`

**Interfaces:**
- Consumes: Task 3's `RoomBudget`, `Admission`, `StorageMath.MostThatLands`, `Fits(..., countAboard)`.
- Produces: `RoomWatch(SimulationEngine engine)` with `IReadOnlyList<string> AfterTick()` (an empty list when every rule held), used again by Task 5.

The engine's side, in one place each:
- `CanLoad`: `quantity = min(throughput, outstanding, spendable at source, Bookable(To, item, _admitted[To]))`; reason as Calls 10. `Load`'s selection order is unchanged, so passing over a transfer with no room to load the next is what `TryLoad` returning false already does; there is no fallback load.
- `Unload`: `min(head, MostThatLands(To, item))`; any remainder freezes (defensive).
- `CanStart`: `RoomBudget.RunFits(instance, task, _admitted[storage])`, which also makes an unadmitted task not ready, so no run starts and no switch-over begins toward one (spec D2 rule 2, Calls 6). Its reason is `DestinationFull`, the reason a transfer row already gives for an unadmitted kit (spec D7).
- `TryDeposit`: `Fits(storage, [output], countAboard: true)`.
- Launch: `FitsBesideReservations(pad hold, yield, countAboard: true)`; `HangarHasRoom`: `countAboard: false` (Calls 9), so `EngineWorldView` takes the `RoomBudget` in its constructor.
- A storage missing from `_admitted` reads `Admission.None`.

- [ ] **Step 1: Write `RoomWatch`.** It re-derives everything from `engine.State` and `engine.Catalog` without calling `RoomBudget` or the new `StorageMath` members, so a bug there cannot hide itself. After each tick it reports, by storage and tick: the kit invariant broken at a facility buffer (over its own derivation of the prefix, `NeedIn` and `NeedOut`); **an admitted kit's missing input that is not bookable while its source holds it**: for each admitted task's input X at its buffer with `Stock + Aboard < NeedIn(X)`, and each unfinished transfer of X into that buffer whose source has free stock, `engine.RoomForDelivery(buffer, X)` is at least the least of the shortfall and that free stock (the one place `RoomWatch` asks the engine, because bookability is the engine's answer to test); `Σ_X Vol(Stock + Aboard) > FullVolume` at any storage; any line with a `BlockReason` or `AllQueuedTasksBlocked`; any task `RunAwaitingDeposit`; a task in last tick's admitted prefix, still unfinished, missing from this tick's; and every line of `engine.ClaimInvariantViolations()`.
- [ ] **Step 2: Write the failing tests** in `CoInputRoomTests`, each order committed alone on `Shipped.Engine()` at tick 0 through `PlanDraftEditor.Create(goal, engine)`, `Approve` (a `PlanApprovalCommitted`) and `Execute(new CommitPlan(plan))`, stepped one tick at a time with `RoomWatch.AfterTick()` empty on every tick:
  - `OneOrderAlone_Completes_WithinTwiceThePrototype_AndKeepsEveryRoomRule(string item, long quantity, long bound)`, cases (item, milli-units, ticks): `bulkhead` 3,750 / 4,348; `bulkhead` 3,800 / 4,348; `bulkhead` 4,000 / 4,348; `bulkhead` 6,000 / 6,748; `bulkhead` 10,000 / 11,068; `module` 2,500 / 2,110; `module` 10,000 / 6,818; `robot_frame` 5,000 / 12,338. The plan is `Complete` by `bound`.
  - Review Focus 1: `AHeldPlansHalfKit_KeepsItsRoom_AndBothPlansComplete`: 4 bulkheads, then 2.5 modules; hold the first when its first Component lands in `factory_a_buffer`, release it 500 ticks later; both complete, watch clean.
  - Review Focus 2: `StockStrandedByACancel_LeavesTheNextOrderWaitingAtItsSource_NeverOnAFrozenBelt`: 4 bulkheads cancelled at tick 1,000, then 2.5 modules ordered; for 2,000 ticks no line freezes and nothing throws; if the modules' plan has not completed, its hold-to-buffer transfer's last reason is `DestinationFull`.
  - Review Focus 4: `SavingMidOrder_ContinuesIdentically`: 4 bulkheads, save at tick 1,000 (cargo aboard, prefix partial), load, run to 2,500; the save text equals an unsaved run's at 2,500.
  - In `TransportTests` on `WorldBuilder` vessels:
    - `ALine_PassesOverATransferWithNoRoom_ToLoadTheOneBehindIt`, and `ALine_LoadsNothing_WhenNoTransferHasRoom` (the line reads `NothingToCarry`, the waiting transfers `DestinationFull`).
    - `ACargoBookedBeforeAReservationAppeared_StillLands`: load toward a buffer, then queue work there whose floors would refuse that booking now; the head lands whole.
    - Review Focus 3: `AFeedIntoThePad_WaitsAtItsSource_AndTheReturnLandsOnItsTick` (replacing `ExpeditionTests.AFeedIntoThePad_LeavesRoomForAnExpeditionAway_SoTheReturnLandsOnItsTick`'s frozen head), and `ALaunch_CountsCargoAboardBoundForThePad`.
    - Review Focus 5: `AStandingFeed_StopsAtItsShare_AndThePartnerStillArrives`.
- [ ] **Step 3:** Run `dotnet test tests/Dimenship.Core.Tests --filter "CoInputRoomTests|TransportTests"`. Expected: the 3.8-and-up bulkheads, both module orders and the frames never complete; the line tests fail.
- [ ] **Step 4: Implement** the wiring above. `Room` is `MostWithin` over the exact occupancy counting aboard. `RoomForDelivery` (engine, public) is `Bookable(storage, item, Admit(storage))`, derived live. Comments that said "the destination does not appear here" or "freezes when the head cannot unload" are rewritten to the new rule, citing the co-input spec.
- [ ] **Step 5:** Run the Step 3 filter. Expected: PASS.
- [ ] **Step 6: Bring the existing suites to the new rule.** Run `dotnet test DimenshipGame.sln`. For each failure:
  - A test that pinned a belt freezing through play (`TransportTests` `AFrozenBelt_*`, `AFullDestination_FreezesTheBelt_*`, `ADestinationBlock_StopsTheWholeLine_*`, `SharedHoldVolumeTests.ATransportStops_*` / `AFeedLine_StopsShortOf_*`, and their like) keeps pinning the defensive path by writing the cargo onto the belt in state, and gains or is paired with a test of the booked behaviour.
  - A test that pinned a tick count is re-pinned only with the cause written in the commit body.
  - A test that pinned `RoomForDelivery`'s value is re-derived from the rules (spec D3 as amended: the reservation is now an output floor for the configured schematic and every admitted one, where it was one output per facility, so a value moves wherever a facility has queued work with another output).
  - A test whose ready demand or completed plan no longer completes is a stop: report it to the controller.
  - `DeterminismSurvivesASave_WhichIsWhatCatchesAFieldLivingOnlyInTheEngine` must pass unedited.
  Expected at the end: all four suites pass.
- [ ] **Step 7: Replay diff.** Run `tools/replay-diff.sh HEAD`. Add `## 2. Booking, kits and shares (spec Decisions 1 to 4)` to the review: counts, one row per differing run as in Task 2, and a paragraph each for the four runs the prototype left unready (e1-b-manual and e1-b-urgent under `improved`, revisit's `bulkheads_2`, smoke's `frame` under `replenishment`), saying whether they now finish. Apply the bar.
- [ ] **Step 8: Checkpoints.** Run `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`; if `git status` shows changes, run `dotnet test tests/Dimenship.ShellModel.Tests` again and say in the review which checkpoints moved and why. (The exported build verifies them in Task 7.)
- [ ] **Step 9: Notes.** Update the notes listed under Files. GDD §5.10's sentence becomes: *If its destination is not ready — a reactor mid-run, a full buffer — the line holds it at its source until the destination has room, rather than dropping it or diverting it somewhere it does not belong.* (Owner-approved wording; the first sentence of the paragraph is unchanged.)
- [ ] **Step 10: Commit** `feat: lines book room when they load, and every admitted schematic keeps room for one run`

### Task 5: The property check and the exhaustive sweep

**Files:**
- Create: `tests/Dimenship.Core.Tests/Simulation/RandomVessel.cs`, `PlanHorizon.cs`, `CoInputPropertyTests.cs`

**Interfaces:**
- Consumes: `RoomWatch`, `WorldBuilder`, `PlanDraftEditor`.
- Produces: `static class RandomVessel { WorldBuilder Build(int seed); IReadOnlyList<ItemAmount> Orders(int seed, ContentCatalog catalog) }`; `static class PlanHorizon { long Of(SimulationEngine engine, ProductionPlan plan) }` (Calls 12).

`RandomVessel` draws from `new System.Random(seed)` in the test only, never in the kernel. Each vessel has: a full hold stocked with every raw material the orders can need; one or two factories and one reactor, each with its own buffer; feed and return lines between the hold and every buffer; in half the seeds a treatment loop (a factory forms a workpiece, the reactor treats it, the factory finishes it with a co-input, with workpiece items flagged `workpiece: true` and treatment lines both ways); schematics with one to three inputs, acyclic, each made item made by exactly one schematic, at least one with two or more inputs; buffer sizes from one to five kits of their bulkiest schematic plus its output; lines one to four ticks long at throughputs 1 to 50; energy 0 per run, so power never starves. A draft that is not committable is a generator bug and fails the case.

- [ ] **Step 1: Write the tests.**
  - `ASingleOrder_Completes_WithinItsHorizon_KeepingEveryRoomRule(int seed)`, seeds 1 to 300: one order, from one run to twenty buffers' worth of the final product, committed alone; `RoomWatch` clean every tick; the plan `Complete` within `PlanHorizon.Of`.
  - `APairOfOrders_WithHoldReleaseAndCancel_NeverWaitsWithoutANamedReason(int seed)`, seeds 1 to 100: two orders, the seed choosing to hold one for a span and release it, cancel one, or both. At the horizon (both orders' horizons summed, plus the held span), every plan not cancelled is complete; except that where a buffer holds stranded stock (an item no unfinished queued work there consumes and no unfinished transfer carries away), each unfinished, uncancelled plan has a task whose last reason is `Outranked`, `SafetyLock`, `MaterialClaimed` or `DestinationFull`. `RoomWatch` clean throughout.
  - `EveryShippedOrder_Completes(string item, long quantity)`, `[Explicit]` and `[Category("Slow")]`: `bulkhead` 50 to 10,000, `module` 50 to 10,000, `robot_frame` 50 to 5,000, each in steps of 50, alone on `Shipped.Engine()`, within `PlanHorizon.Of`, `RoomWatch` clean.
- [ ] **Step 2:** Run `dotnet test tests/Dimenship.Core.Tests --filter CoInputPropertyTests`. Expected: PASS. If the two seeded tests take more than 60 seconds together, tag them `[Category("Slow")]` too and say so in the commit body.
- [ ] **Step 3:** Run the sweep: `dotnet test tests/Dimenship.Core.Tests --filter "Name~EveryShippedOrder_Completes"`. Expected: PASS.
- [ ] **Step 4: A failing seed** is a kernel finding, never a test to loosen. Shrink it to the smallest order and vessel that fails, add it to `CoInputRoomTests` as a named test, fix the kernel, rerun Task 4's Steps 6 and 7 (`tools/replay-diff.sh HEAD`), and add `## 3.` to the review. If the fix would change a spec decision, stop and report.
- [ ] **Step 5: Commit** `test: any single order on a generated vessel completes, and every shipped order up to ten bulkheads does`

### Task 6: The stopgap comes out, and the replay's first space waits for Pad 1

**Files:**
- Modify: `src/Dimenship.Core/Presentation/SpacePreparation.cs` (delete `BatchLimit`; `Remainder` is the order for all of `Owed` whenever the space is `Preparing` and `Owed > 0`; rewrite the type's doc paragraph on `Remainder`), `tools/Dimenship.Replay/UnfinishedPlay.cs` (`BuildNext`, the class's step 6 list item and the batch remark), `tests/Dimenship.Replay.Tests/UnfinishedPlayTests.cs`
- Modify, notes: `src/Dimenship.Core/CLAUDE.md` (the Presentation row's `SpacePreparation` sentence: drop "at most `SpacePreparation.BatchLimit` ... lands" and "and has no active plan"; the Gotchas' batches-of-three sentence), `tools/Dimenship.Replay/CLAUDE.md` (the unfinished bullet: whole remainder, the first space after Pad 1, the test no longer ignored and `Slow`), root `CLAUDE.md` (one line under Building and testing: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"` skips the long runs)
- Test: `tests/Dimenship.Core.Tests/Presentation/SpacePreparationViewTests.cs` (lines 100-125)

**Interfaces:**
- Consumes: `SpacePreparation.Remainder`, `SpaceReading.Owed`.
- Produces: `SpacePreparation` without `BatchLimit`; `UnfinishedPlay` whose step 6 does nothing until the scenario's first mission dock is built.

- [ ] **Step 1: Write the failing tests.**
  - Replace the `BatchLimit` assertions with `TheRemainder_IsEverythingStillOwed_InOneOrder`: on `Shipped.Unfinished` after `PrepareSpace(reactor_b)`, `Remainder.Goal.Quantity` is 6,000. Keep `WhileAPlanCoversIt_NoRemainderIsOffered` (now true through `Owed` alone) and add `APartlyCoveredSpace_OffersWhatIsLeft`: an order for 2,000 committed, then `Remainder` is 4,000.
  - `UnfinishedPlayTests.TheOpening_*`: the `Watch` also records the first tick `reactor_b`'s space reads `Preparing`; assert it is at or after `PadBuiltAt`.
  - Replace `[Ignore(...)]` on `EverySlot_CanBeFirst_AndAllFourAreFinished` with `[Category("Slow")]`.
- [ ] **Step 2:** Run `dotnet test tests/Dimenship.Core.Tests --filter SpacePreparationViewTests` and `dotnet test tests/Dimenship.Replay.Tests --filter "Name~TheOpening"`. Expected: FAIL.
- [ ] **Step 3: Implement.** In `BuildNext`, return before anything when the pad (`Rules.Pad`) is not built in the snapshot; the doc says why (the spec's players start the next space when the last facility is built, and Pad 1 is a facility; preparing first spent the opening metals' factory time).
- [ ] **Step 4:** Run `dotnet test tests/Dimenship.Replay.Tests` (about four minutes). Expected: all pass, including the eight first-choice runs. The opening test's pins (Pad 1 at 180, miner ready 298, trips leaving 298 and 668) hold, or are re-pinned with the reason in the test's comment and the commit body. Any of the eight runs failing is a stop: report its `Facilities finished` table to the controller; never re-ignore it.
- [ ] **Step 5:** Run `dotnet test DimenshipGame.sln`, then `tools/replay-diff.sh HEAD`. Expected: all pass; `48 identical` (no script among the 48 reads `SpacePreparation` or `UnfinishedPlay`).
- [ ] **Step 6: Commit** `feat: a slot's bulkheads are ordered whole, and the replay prepares its first space once Pad 1 is built`

### Task 7: Measure the first choices, and hand over

**Files:**
- Modify: `docs/reviews/2026-12-16-unfinished-vessel-first-choices.md` (Status, the table, the finding), `docs/superpowers/plans/2026-12-16-unfinished-vessel.md` and `docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md` (Status: Built), this plan (Status: Built)

- [ ] **Step 1: Measure.** For each of `first-reactor_b`, `first-factory_b`, `first-factory_c`, `first-dock_b` and each of `attentive`, `relaxed`, run `dotnet run --project tools/Dimenship.Replay -- dimenship/content tools/Dimenship.Replay/scripts/unfinished/<script>.json <policy>` and copy its `Facilities finished` ticks into the table, in build order, with the tick all four were built.
- [ ] **Step 2: Write the finding.** Under the table: whether any first choice finishes all four sooner under **both** policies, and by how many ticks (and operational minutes) over the next best; a price recommendation with its reason; and a sentence that no price was changed and prices are final only when the owner says so. Replace the "measurement is blocked" sections with what was measured; keep the earlier throwaway-limit paragraph as history, marked so.
- [ ] **Step 3: Statuses.** Set the three Status lines to Built (the unfinished vessel's plan and spec, and this plan), each naming the review.
- [ ] **Step 4: Verify.** Run `dotnet test DimenshipGame.sln`. Then, with no other Godot process running, `GODOT="C:/Users/gmvov/AppData/Local/Programs/Godot/Godot_v4.7.1-stable_mono_win64/Godot_v4.7.1-stable_mono_win64_console.exe" tools/export-demo.sh` and `build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`. Expected: all suites pass; fourteen `ok` lines and exit 0.
- [ ] **Step 5: Commit** `docs: the unfinished vessel's first choices are measured, and both designs are built`
- [ ] **Step 6:** Give the controller the table, the finding and the review's list of replays that moved, for the owner.
