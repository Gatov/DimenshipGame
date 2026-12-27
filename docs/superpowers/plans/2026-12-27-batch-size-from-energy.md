# A Run Makes as Much as Its Machine Has Power For: Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built, 2026-12-27, in nine commits: Task 8 went in with Task 6, because the game's assembly would not compile between them. What is left to the owner is at the end.

**Goal:** A run takes a fixed time and makes from one piece to a full run, which is worked out from the energy a piece takes and the energy the machine delivers. Sizes in programs and orders are pieces, kilograms or full runs.

**Architecture:** One small value, `RunShape`, answers everything about a run: how much is a full one, how many ticks a run of so much takes, what it has drawn by a tick, and how much of a job a load brings. The kernel stops counting runs and counts **lots**, the least of a product made at once, and asks `RunShape` for the rest. The shipped content keeps one lot a run until Task 5, so Tasks 2 to 4 can be held to the replays, and all the behaviour moves in one content commit.

**Tech Stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1 for the shell. No new dependency.

**Spec:** `docs/superpowers/specs/2026-12-27-batch-size-from-energy-design.md`. Read it whole before Task 1, and `src/Dimenship.Core/CLAUDE.md` (*Orders and rooms*, *Determinism contract*, *Save format*). "Decision N" below is the spec's.

## Why

A program's `Components, 1` makes 16, because a size counts runs while its questions count pieces, and a lack of 4 makes 16 too. The spec's rule makes both one unit, and turns a run's size into the first thing a player can improve.

## Global Constraints

- No `float`, `double` or `decimal` in `Dimenship.Core`, and no reference from it to Godot or `Dimenship.Shell`. Quantities are milli-units in `long`. Lots are `int` where a count of runs was, and are multiplied in `long`.
- **`RunShape` is the only place that divides energy or rounds a run.** A second copy of the full run, in a screen or a test helper, is a review finding.
- Declaration order is the determinism contract. The order of the tick, the call and the booking walk does not change in any task.
- A call is decided whole and then made. Nothing in `RoomCall`, `Bookings` or `RunShape` writes state.
- Every command validates before it mutates.
- An enum that is saved or ranked is appended to, never inserted into.
- Saves are version 18 from Task 2. Version 17 is refused with the existing sentence, and nothing upgrades it. The fields inside 18 go on changing until Task 4, which is safe because no build leaves this branch before the end.
- **Do not retune.** No price, yield, line rate or buffer changes, and no test range is widened to make a number fit. A time that moves is written down for Task 9.
- After any task that changes the save, a shipped program or what a room does, record the demo's checkpoints again and commit them with that task:
  `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`
- After every edit: the quick tests. Before every commit: the Medium tests too, in Release. Run the four suites side by side; the quick ones take about 20 seconds each that way.
- **Do not run** the `Slow` tests, `tools/export-demo.sh`, `tools/rehearse.sh` or Godot. Those wait for the owner.
- One commit a task, in the repository's style. XML comments say what a type is, what was rejected and what breaks without the rule, and not the story of this change.
- Words the player reads: `run`, `full run`, pieces and kilograms. Never `lot`, and never `batch`.

## Review Focus

1. **A short run in hand across a save.** The run's own lots are saved, so 500 ticks, a save and 500 more equal 1,000 with a run of 4 in progress. Test in Task 3.
2. **A run cancelled in the middle.** Scrap is the weight of that run's lots and not of a full run. Test in Task 3.
3. **A job whose recipe is not known until it loads** (a reactor's `Basic Metals`). Ten full runs are 500 kg from Matter Mix and 50 kg from Void Dust, so nothing may work out lots before the source is named. Test in Task 4.
4. **The last load of a job.** Asked for 40 with material for 35, a load brings 32, and never 35. Asked for 4 with material for 3, it brings nothing. Test in Tasks 1 and 3.
5. **A very large order.** An order for a million kilograms is a million lots and thousands of runs. Nothing may loop over its lots, and no product may wrap. Test in Task 3.
6. **A job that takes no energy** (a refit that only takes parts out). Nothing divides by it. Test in Task 1.

## The base, measured 2026-12-27 at `d61214b`

Quick tests in Release: 2,018 in the kernel's suite, 776 in the shell model's and 102 in the replay's, all passing. The Godot assembly builds.

---

## File map

| File | Responsibility after this plan |
| :--- | :--- |
| `src/Dimenship.Core/Production/RunShape.cs` (new) | A run's size, ticks and energy, and how much of a job a load brings |
| `src/Dimenship.Core/Production/JobRecipe.cs`, `SchematicDefinition.cs` | A recipe is one lot's; `JobRecipe.ShapeOf` is where a job meets its machine |
| `src/Dimenship.Core/Production/TaskScript.cs`, `TaskInstance.cs` | `Produce.Lots`; a task's lots done, and its run in hand: lots and ticks |
| `src/Dimenship.Core/Content/Archetypes.cs`, `BotParts.cs`, `JsonContentSource*.cs`, `Json/ContentFiles.cs` | `runTicks` and `runEnergy`; work is gone |
| `src/Dimenship.Core/State/Orders.cs`, `VesselState.cs` | `ProgramTask` and `Batch` in lots; `WorkRatePermille` is gone |
| `src/Dimenship.Core/State/Save/*` | Version 18 |
| `src/Dimenship.Core/Simulation/RoomCall.cs`, `RoomFit.cs`, `Bookings.cs`, `Needs.cs` | Deciding, fitting, booking and need in lots |
| `src/Dimenship.Core/Simulation/SimulationEngine.Rooms.cs`, `.Production.cs`, `.Orders.cs` | A call sends a haul an input a run; a run has its own size |
| `src/Dimenship.Core/Programs/FacilityProgram.cs`, `ProgramCheck.cs`, `RuleRunner.cs`, `RuleText.cs`, `Content/Json/ProgramJson.cs` | Sizes in amounts and full runs |
| `src/Dimenship.Core/Orders/OrderPlanner.cs`, `OrderPlan.cs`, `IOrderWorld.cs`, `Simulation/EngineOrderWorld.cs` | A planned job in lots; estimates by `RunShape` |
| `src/Dimenship.Core/Presentation/RunWords.cs` (new), `RoomReport.cs`, `OrderList.cs`, `RecipeLoss.cs`, `WaitText.cs`, `ConstructionProgress.cs` | What the screens read, in pieces, kilograms and runs |
| `src/Dimenship.ShellModel/MakeHereModel.cs`, `MakeTargets.cs`, `Programs/ProgramBlocks.cs`, `Inspector/InspectorModel.Facility.cs` | MAKE HERE's amount, the size block and its unit |
| `dimenship/scripts/ui/panels/MakeControls.cs`, `OrderCards.cs`, `RoomControls.cs`, `ui/focus/programs/*` | The views |
| `dimenship/content/catalog/*.json`, `manifest.json` | Decision 2's table |
| `tests/Dimenship.Core.Tests/WorldBuilder.cs`, `Programs/SpecPrograms.cs`, `Orders/OrderEngine.cs`, `MaterialLedger.cs`, `RandomPlayer.cs`, `tools/Dimenship.Replay/*` | The test support and the witnesses |

---

### Task 1: A run's size, time and energy are worked out in one place

Nothing reads it yet.

**Files:** Create `src/Dimenship.Core/Production/RunShape.cs`; test `tests/Dimenship.Core.Tests/Production/RunShapeTests.cs`.

- [ ] **Step 1: Write the failing tests**

```csharp
[TestCase(150, 16)]    // a Component
[TestCase(600, 4)]     // a Robot Module
[TestCase(2_400, 1)]   // a Frame, a Bulkhead
[TestCase(4_800, 1)]   // a construction unit: more than a run, and still one
[TestCase(48, 50)]     // a kilogram of metal
[TestCase(700, 3)]     // rounded down: a machine never delivers more than it has
[TestCase(0, 1)]       // a refit that only takes parts out
public void AFullRun_IsWhatTheMachinesEnergyMakes(long energy, int lots) =>
    Assert.That(new RunShape(energy, 8, 2_400).FullRun, Is.EqualTo(lots));

[TestCase(150, 1, 8)]
[TestCase(150, 16, 8)]
[TestCase(4_800, 1, 16)]
[TestCase(7_200, 1, 24)]  // the demo's evidence bot
[TestCase(2_500, 1, 9)]   // rounded up
[TestCase(0, 1, 8)]
public void ARun_TakesTheMachinesTime_AndLongerOnlyForOneThingTooBig(long energy, int lots, long ticks) =>
    Assert.That(new RunShape(energy, 8, 2_400).TicksOf(lots), Is.EqualTo(ticks));

[Test]
public void AFinishedRun_HasDrawnExactlyItsEnergy_HoweverTheTicksDivideIt()
{
    var shape = new RunShape(150, 8, 2_400);
    Assert.That(shape.ChargedBy(3, shape.TicksOf(3)), Is.EqualTo(450));
}

[TestCase(16, 10, 99, 0)]   // asked for 16 with material for 10: it waits (Decision 6)
[TestCase(40, 35, 99, 32)]  // whole runs only, while the job is not all there
[TestCase(40, 40, 99, 40)]  // all of it, the short run with it
[TestCase(4, 3, 99, 0)]
[TestCase(4, 9, 99, 4)]
[TestCase(40, 40, 20, 16)]  // what fits counts as what is there does
public void ALoad_BringsAllOfAJob_OrWholeRunsOfIt(int asked, long covered, int fits, int brings) =>
    Assert.That(new RunShape(150, 8, 2_400).Load(asked, covered, fits), Is.EqualTo(brings));

[Test]
public void ManyRuns_TakeTheTimeOfEach_TheShortOneIncluded() =>
    Assert.That(new RunShape(150, 8, 2_400).TicksFor(20), Is.EqualTo(16));
```

- [ ] **Step 2: Write it**

```csharp
public readonly record struct RunShape(long LotEnergy, long RunTicks, long RunEnergy)
{
    /// <summary>The most lots one run makes. One for a job that takes no energy, which nothing may divide by.</summary>
    public int FullRun => LotEnergy <= 0 ? 1 : (int)Math.Clamp(RunEnergy / LotEnergy, 1, int.MaxValue);

    public int NextRun(long left) => (int)Math.Min(FullRun, left);

    public long EnergyOf(int lots) => lots * LotEnergy;

    public long TicksOf(int lots) =>
        EnergyOf(lots) <= RunEnergy ? RunTicks : IntMath.CeilDiv(EnergyOf(lots) * RunTicks, RunEnergy);

    public long ChargedBy(int lots, long ticksDone) => EnergyOf(lots) * ticksDone / TicksOf(lots);

    public long TicksFor(long lots) =>
        lots / FullRun * TicksOf(FullRun) + (lots % FullRun is > 0 and var rest ? TicksOf((int)rest) : 0);

    public int Load(int asked, long covered, int fits)
    {
        var can = Math.Min(covered, fits);
        return can >= asked ? asked : (int)(can / FullRun * FullRun);
    }
}
```

The type's comment says why energy and nothing else sets the size (Decision 3), and what a second copy of this arithmetic would do: a screen promising 16 where the kernel makes 15.

- [ ] **Step 3:** Quick tests, then commit: `feat: how much a run makes follows from the energy its machine delivers`.

---

### Task 2: Energy sets how long a job takes, and work is gone

A recipe still says what one run makes, so a full run is one lot everywhere. Two things may move: metal from Void Dust (16 ticks at 600 a tick becomes 32 at 300, for the same 20 kg) and refits of less than 2,400 energy (8 ticks).

**Files:** `Archetypes.cs:133`, `BotParts.cs:48,69`, `JsonContentSource.cs:651-691,713`, `JsonContentSource.Bots.cs:68-76,152-164`, `Json/ContentFiles.cs`, `SchematicDefinition.cs`, `JobRecipe.cs` (`WorkedOut`), `Quantities.cs` (`WorkAmount` goes), `VesselState.cs:348`, `Resolver.cs:110`, `SimulationEngine.Production.cs` (`RunCharge`, `Work`, `AdvanceRun`), `SimulationEngine.Rooms.cs` (`WorkRun`), `SnapshotBuilder.cs:505-540`, `EngineOrderWorld.cs:290-303`, `OrderPlanner.cs:420`, `IOrderWorld.cs`, `WaitText.cs:313-321`, `State/Save/*`, the four content files, `WorldBuilder.cs`, and the test content trees.

**Interfaces**
- `FacilityArchetype(…, long? RunTicks, long? RunEnergy, …)` in place of `WorkRatePerTick`. Null only on a mission dock.
- `SchematicDefinition.Energy` (`EnergyAmount`, one lot's) in place of `EffortPerRun` and `EnergyPerRun`. JSON: `energy`.
- `JobRecipe.ShapeOf(FacilityArchetype machine, SchematicDefinition recipe) : RunShape`.
- `TaskInstance.TicksDoneThisRun` in place of `WorkDoneThisRun`. Save: `ticksDoneThisRun`. `workRatePermille` leaves the save. `WorldSave.CurrentVersion == 18`.
- `RoomView` carries `RunTicks` and `RunEnergy` in place of `WorkRatePerTick`.

- [ ] **Step 1: Failing tests.** Loader: `AMachineWithoutARun_IsRefused` (cases `runTicks`, `runEnergy`: missing, zero), `ADockWithARun_IsRefused`, `ARecipe_AFrameOrAFitting_WithoutEnergy_IsRefused` (zero is refused now), `Work_IsAFieldNobodyKnows` (`effortPerRun`, `work`, `workRatePerTick`). Save: `ASaveOfVersion17_IsRefused`. Kernel, on the shipped vessel: `TheJobsThatShip_TakeTheTicksTheyDid`, with a construction unit at 16, the first miner at 16, the evidence bot at 24 and every other factory recipe at 8.
- [ ] **Step 2: Content.** Factory and reactor: `"runTicks": 8, "runEnergy": 2400`. Collector: `60` and `3650`. Recipes: `energyPerRun` becomes `energy` with its value kept, and `effortPerRun` goes. Frames and fittings lose `work`. `contentVersion` becomes `0.4.0`. Correct the `notes` that mention work.
- [ ] **Step 3: Kernel.** `RunCharge` becomes `shape.ChargedBy(lots, done + 1) - EnergyChargedThisRun` with `lots` at 1, a run is done when `TicksDoneThisRun == shape.TicksOf(lots)`, and a refused tick adds nothing to either.
- [ ] **Step 4: Test support.** `WorldBuilder.Producer` takes `runTicks` (default 1) and `runEnergy`. Left out, `runEnergy` is the most energy any recipe of its facility type takes, and at least 1, so a full run stays one lot and tests about something else do not change. `Schematic` loses `effort`; `effort: 300` becomes `runTicks: 3` on its producer. About 30 call sites in 11 files. `EnergyTests` is rewritten around run energy, and keeps every case.
- [ ] **Step 5: Check.** All suites, checkpoints recorded again, then `tools/replay-diff.sh --base-content --ignore-hash master`. **Only runs in which a reactor uses Void Dust or a bot is refitted may differ.** List them in the commit body. Any other difference is a bug.
- [ ] **Step 6:** Commit: `feat: energy alone says how long a job takes`.

---

### Task 3: The kernel counts lots, and a run may be short

A program's `batches` now means full runs. Shipped content still has one lot in a full run, so nothing shipped changes.

**Files:** `TaskScript.cs`, `TaskInstance.cs`, `State/Orders.cs` (`ProgramTask`, `Batch`), `OrderPlan.cs`, `OrderPlanner.cs`, `RoomCall.cs`, `RoomFit.cs`, `Bookings.cs`, `Needs.cs`, `RoomHelp.cs`, `SimulationEngine.Rooms.cs`, `.Production.cs`, `.Orders.cs`, `.Hauls.cs`, `SnapshotBuilder.cs`, `WorldSnapshot.cs`, `State/Save/*`, and every reader the compiler names.

**Interfaces**
- `Produce(SchematicId Schematic, int? Lots)`; `TaskInstance.Lots`, `.LotsDone` (was `CompletedRuns`), `.RunLots` (the run in hand, 0 for none).
- `ProgramTask(SchematicId Recipe, int Lots)`; `Batch { Job, Lots, StartedLots }`; `PlannedJob(…, int Lots, …)`; `JobState` and `RoomState` likewise.
- `RoomDecision.Lots`, and `RoomDecision.Shape` so that whoever makes the call divides it as the decision did.
- `TaskBooking.LotsCovered`; `RoomList.LotsLeft`, `RoomList.LotsCalledNotStarted`.
- Save: `lots`, `lotsDone`, `runLots`, `startedLots`. A `runLots` above a full run, or set with no run in hand, is refused by path.

- [ ] **Step 1: Failing tests,** in a new `Orders/ShortRunTests.cs`, on a `WorldBuilder` factory of 8 ticks and 2,400 energy making a part of 150 energy from 5 units of ore:
  - `AnOrderFor20_IsARunOf16AndARunOf4_AndMakes20`: 100 units of ore, 16 ticks of work, 3,000 energy, nothing left over.
  - `AskedFor16WithMaterialFor10_ItWaits_AndSaysWhatIsMissing`, and once the ore lands it makes 16.
  - `AskedFor40WithMaterialFor35_ItLoads32First`, and 8 after.
  - `AShortRun_GoesOnUnderAPowerLimitThatRefusesAFullOne`.
  - `ACancelledShortRun_IsScrapOfItsOwnWeight`.
  - `AShortRunInHand_SurvivesASave`: 500 + save + load + 500 equals 1,000, byte for byte, with a run of 4 in hand at the save.
  - `AVeryLargeOrder_IsPlacedAndCalled_WithoutAHaulForEveryLot`.
- [ ] **Step 2: Decide.** In `RoomCall.Decide`, `asked` is the job's lots, `covered` what is handed divided by one lot's inputs, and what is called is `shape.Load(asked, covered, fits)`. `RoomFit.Fits` keeps room for the output of `shape.NextRun(lots)` and not of one lot. `JobLacksMaterial` is `LotsCovered < shape.NextRun(asked)`. `FirstShort` reckons a run of queued work as `NextRun(asked)`.
- [ ] **Step 3: Call and run.** `Call` walks the runs of the load (`NextRun` of what is left) and makes one haul an input a run. `KitInRoom`, `StartRun`, `PutDown` and `ScrapRun` multiply by the run's lots. `LetGoOfBatches` cuts a batch to its started lots.
- [ ] **Step 4: Sums.** `Bookings.NotCalled`, `Needs.Coming` and the snapshot's `inRuns` use lots, and the run in hand counts `RunLots` where they counted 1.
- [ ] **Step 5: Check.** All suites, checkpoints, then `tools/replay-diff.sh --ignore-hash <Task 2's commit>`. **Every report must be identical.** A difference is a place that still counts runs.
- [ ] **Step 6:** Commit: `feat: a run may be short, and a facility waits for the one it was asked for`.

---

### Task 4: A program's size is an amount or a number of full runs

**Files:** `FacilityProgram.cs` (`JobSize`, `StockCovers`), `RuleRunner.cs`, `RoomCall.cs` (`Chosen.Wanted`, `Readings.StockCovers`, the unmet sources), `ProgramCheck.cs`, `RuleText.cs`, `Content/Json/ProgramJson.cs`, `ContentFiles.cs`, `RoomReport.cs:165-187`, `content/catalog/programs.json`, `SpecPrograms.cs`, `OrderEngine.cs`, the program tests, `tools/Dimenship.Replay/Replay.cs:320`, `ScriptPrograms.cs`.

**Interfaces**

```csharp
public enum SizeKind { Exactly, UpToNeed, All }      // Exactly was Batches; saved by its word, not its number
public enum SizeUnit { FullRuns, Amount }
public readonly record struct JobSize(SizeKind Kind, SizeUnit Unit, long Number);
public sealed record StockCovers(ItemId Item, int Runs) : RuleCondition;
```

| JSON | Text |
| :--- | :--- |
| `"size": "exactly", "fullRuns": 1` | `1 full run` |
| `"size": "exactly", "amount": 4000` | `4`, or `4 kg` for a product in kilograms |
| `"size": "up_to_need", "fullRuns": 10` | `min(need, 10 full runs)` |
| `"size": "all"` | `all` |
| `"if": "stock_for", "item": "matter_mix", "runs": 1` | `storage has Matter Mix for 1 run` |

- [ ] **Step 1: Failing tests.** `ASize_IsWrittenAndReadBack` (each row above); `ASizeWithBothUnits_OrNeither_IsRefused`; `ASizeThatStillSaysBatches_IsRefusedByPath`; `QueuedWork_IsNeverSizedInPieces`; `MinNeed_MakesWhatIsNeeded_AndNoMore` (a need of 60 kg makes 60 kg); `TenFullRuns_FromVoidDust_AreFewerKilogramsThanFromRock` (on a builder catalog with two recipes for one product); `StorageHasItForARun_AsksAboutAJobSmallerThanARun` (10 kg of metal needs 50 kg of rock and not 250).
- [ ] **Step 2: Wanted lots,** by the recipe the load named, in one method that the call, the unmet sources and the report share:

```csharp
long number = size.Unit == SizeUnit.FullRuns ? size.Number * shape.FullRun : LotsFor(size.Number, recipe);
lots = size.Kind switch { All => left, UpToNeed => Math.Min(number, LotsFor(need, recipe)), _ => ordered ? Math.Min(number, left) : number };
```

  `LotsFor` rounds up by quotient and remainder, as `OrderPlanner.RunsFor` does, since `CeilDiv` wraps on a very large amount. The planner calls the same one.
- [ ] **Step 3: Checks.** Full runs are 1 to 99 and amounts 1 unit to `MostAmount`, whole units only. A saved `programTasks` entry is checked against `MostAmount` beside the catalog, since lots alone have no bound.
- [ ] **Step 4: Shipped programs** as Decision 7 prints them, with a test that compares the printed text with the spec's.
- [ ] **Step 5: Check.** All suites, checkpoints, `tools/replay-diff.sh --base-content --ignore-hash <Task 3's commit>`: identical.
- [ ] **Step 6:** Commit: `feat: a program sizes a job in pieces, kilograms or full runs`.

---

### Task 5: The shipped recipes are written for one lot

This is where the game changes. Content only, but for tests.

**Files:** `dimenship/content/catalog/schematics.json`, `manifest.json` (`0.5.0`), `ShippedBalanceTests.cs`, `DesignOrderTests.cs`, and the tests whose numbers follow.

- [ ] **Step 1: Failing test,** `EveryFullRunThatShips_IsTheTableInTheSpec`: Decision 2's table, each row's full run, ticks and what it takes, worked out by `RunShape` from the loaded catalog. A second, `EveryPriceAndYield_IsWhatItWas`, holds inputs and energy per kilogram or piece against literals of today's.
- [ ] **Step 2: Restate the recipes.**

| Recipe | `output` | `inputs` | `energy` |
| :--- | ---: | :--- | ---: |
| `press_components` | 1000 | `basic_metals` 5000 | 150 |
| `assemble_modules` | 1000 | `component` 4000, `technical_materials` 250 | 600 |
| `separate_basic` | 1000 | `matter_mix` 5000 | 48 |
| `separate_technical` | 25 | `matter_mix` 5000 | 48 |
| `synthesize_basic` | 1000 | `hydrogen` 5000 | 480 |
| `recycle_scrap` | 900 | `scrap` 1000 | 30 |

  Frames, Bulkheads, construction units and the collector's recipe stay as they are.
- [ ] **Step 3: Loader rule.** A product counted in pieces has a lot of whole pieces, or the recipe is refused by path. `EverySchematic_FitsTheBufferOfEveryFacilityThatRunsIt` asks about a full run.
- [ ] **Step 4: Go through the failing tests one at a time.** Three kinds are expected: an amount that was rounded up to a run and is exact now; a time that moved because a load was cut elsewhere; and Void Dust. Any other is a finding, not a number to update. `WithAPadAndNothingElse_OneOrder_MakesAMiner_In75To90GameMinutes` keeps its range; if it fails, stop and report the measured time.
- [ ] **Step 5:** Checkpoints, and compare the demo's beat ticks with the committed ones. Write both down for Task 9.
- [ ] **Step 6:** Commit: `feat: a facility makes the amount it was asked for`.

---

### Task 6: The screens say pieces, kilograms and runs

**Files:** `Presentation/RunWords.cs` (new), `RoomReport.cs`, `OrderList.cs`, `RecipeLoss.cs`, `ConstructionProgress.cs`, `MakeHereModel.cs`, `MakeTargets.cs`, `Inspector/InspectorModel.Facility.cs`; tests beside each.

- [ ] **Step 1: Failing tests** for `RunWords`:

| Asked | Says |
| :--- | :--- |
| 16 Components | `1 RUN · 8 s` |
| 20 | `16 + 4 · 2 RUNS · 16 s` |
| 100 | `6 x 16 + 4 · 7 RUNS · 56 s` |
| 2 construction units | `2 x 1 · 2 RUNS · 32 s` |
| the most, for Components | `UP TO 16 A RUN · 150 kJ EACH` |
| the most, for Basic Metals from Matter Mix | `UP TO 50 kg A RUN · 48 kJ A KG` |

- [ ] **Step 2: `MakeHereModel`** starts at one full run, takes any amount, rounds up to a lot, and answers `Step`, a full run, for the arrows. `Runs` and `Most` are the two lines above. Its comment about five Components being sixteen goes, with the rule it explained.
- [ ] **Step 3: Progress.** `RoomJobNow`, `QueueRow` and `OrderJobRow` carry amounts of the product where they carried runs. `RecipeLoss.EachRun` and `.Total` reckon by a full run and by the job's lots.
- [ ] **Step 4:** Commit: `feat: a facility says how its amount divides into runs, and why a run is no bigger`.

---

### Task 7: The size block has a unit

**Files:** `src/Dimenship.ShellModel/Programs/ProgramBlocks.cs`, `dimenship/scripts/ui/focus/programs/FacilityCanvas.cs` (the case at line 414), `SlotControl.cs`, `NumberBox.cs`; tests `ProgramBlocksTests.cs`, `ProgramEditorTests.cs`, `ProgramScreenTests.cs`.

- [ ] **Step 1: Failing tests.** `SlotUse.Unit` is appended, and a `SetJob`'s controls are item, size, number, unit. The unit offers `full runs` and the product's own: `kg`, or the product's name for a thing counted in pieces. Changing the unit keeps what is meant where the recipe is known (2 full runs of Components become 32) and starts at 1 where it is not. Changing the product keeps full runs, and turns an amount into 1 full run, since 48 Components are 48 Bulkheads only by accident. Queued work offers no unit. A new `job` block starts at `min(need, 1 full run)`.
- [ ] **Step 2:** Build it, and the hint beside the block, `2 full runs = 32`, which is absent when the product has more than one recipe.
- [ ] **Step 3:** Commit: `feat: a job's size is picked in pieces, kilograms or full runs`.

---

### Task 8: The Godot views

**Files:** `MakeControls.cs:200-225` and the lines under the amount, `OrderCards.cs:442`, `RoomControls.cs:187`.

- [ ] **Step 1:** MAKE HERE's box steps by the model's `Step`, takes any whole amount, and shows the model's two lines. `20` stays 20.
- [ ] **Step 2:** `{job.Made}/{job.Runs} RUNS` becomes the amount made of the amount asked, in the product's unit.
- [ ] **Step 3:** `dotnet build dimenship/Dimenship.csproj`. The rehearsal finds buttons by their words, so grep `dimenship/scripts/rehearsal/` for every string this task changed.
- [ ] **Step 4:** Commit: `feat: MAKE HERE takes any amount`. The commit body says that nobody has seen the screens.

---

### Task 9: The witnesses play short runs, and what moved is measured

**Files:** `RandomPlayer.cs`, `MaterialLedger.cs`, `RandomPlayTests.cs`, `tools/Dimenship.Replay/ReplayScript.cs:303-307`, `ReplayReport.cs:39`, new `docs/reviews/2026-12-27-batch-size-measurements.md` (the date of the day it is measured).

- [ ] **Step 1:** The random player places amounts that are not whole runs and writes programs sized in pieces, 1 among them. The ledger balances by lots, and checks that no run is larger than a full one and that a run smaller than one was the last of its load.
- [ ] **Step 2:** The Medium tests, timed before and after this task. If a seed takes more than twice as long, find out what grows before going on: many small jobs mean many hauls.
- [ ] **Step 3:** The replay's `batch` is full runs, and its messages say so.
- [ ] **Step 4: Measure** every replay script under every policy at `master` and here, side by side. Report finishing ticks, changeovers, runs, spare Basic Metals at the end, recovery from Void Dust and the demo's beats. Add one table the owner will want for tuning: six Bulkheads' Components made by a player's program at sizes 1, 4 and `1 full run`, in ticks from the order to the last Component in storage.
- [ ] **Step 5:** Commit: `docs: what moved when a run could be short`.

---

### Task 10: The documents say it is built

- [ ] `game-design.md`: §5.8's *Decided, not built* paragraph becomes the rule, and the bullets above it are rewritten where they say batch and kit; the glossary's Full Run, Order, and Kit and Batch rows; §5.11's sentence; a revision note.
- [ ] `balance.md`: *Energy and full runs* loses its *(decided, not built)*, *Void dust, the way back* gets the measured times, and the price tables stay.
- [ ] `production-scheduling.md` and `programming.md`: the notes of 2026-12-27 say built.
- [ ] The notes in `src/Dimenship.Core/CLAUDE.md` (*Orders and rooms*, *Save format*), `dimenship/content/CLAUDE.md`, `src/Dimenship.ShellModel/CLAUDE.md`, `tools/Dimenship.Replay/CLAUDE.md`, and the save version in the root `CLAUDE.md`.
- [ ] The spec's status and its *What came out differently*, if anything did. This plan's status.
- [ ] Commit: `docs: a run makes as much as its machine has power for is built`.

## Left to the owner

- The `Slow` tests of the kernel's suite, before merging.
- `tools/export-demo.sh`, its checkpoint check, and one rehearsal.
- A look at MAKE HERE, an order card and the size block in the running game.
- Issue #131, whose program says `min(need, 1)` and means 16 Components. It needs rewording once this is built.
- The round of tuning, from Task 9's measurements.
