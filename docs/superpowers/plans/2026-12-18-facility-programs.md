# Facility Programs Implementation Plan

Status: Built, 2026-12-19. Still to do: the demo's fix beat played by hand on the new screen, and the final review of the whole range.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The player picks a facility, reads and edits the program it runs, and that text is exactly what the kernel runs.

**Architecture:** A new program tree (rules holding `if` trees over conditions and actions) replaces today's `when / get / make`. One collaborator, `RoomCall`, runs it for factories and reactors alike and answers one decision, which the call, the paused reading and the snapshot all use. A facility's waiting job is saved state that `Needs` reads, so one facility's shortage is another's reason to work. Programs the player writes live in `WorldState.Programs` and are changed only by commands. The editor in `Dimenship.ShellModel` edits the kernel's own records, and the Godot screen draws it.

**Tech Stack:** C#, .NET 8, NUnit 4.5.1, Godot 4.7.1 .NET for the shell.

**Spec:** `docs/superpowers/specs/2026-12-18-facility-programs-design.md`. "Decision N" below means that document's.

## Why

A program cannot be edited today, and the screen that edits programs edits ones that never run. Making both the same thing puts priority, batch size and source where the player can change them, and lets facilities serve each other through NEED without naming each other.

## Global Constraints

- `Dimenship.Core` references no Godot and no `Dimenship.Shell`; no `float`, `double` or `decimal` in it. Integers, milli-units.
- Declaration order is the determinism contract. Saved enums are appended to, never inserted into.
- Every command validates before it mutates.
- NEED is worked out each time and **never saved**. A waiting job **is** saved.
- What the player reads is printed from the tree that runs. No kernel code names a program id.
- Saves are version 9. Version 8 and older are refused; nothing upgrades them.
- Numbers pinned by the spec: Basic `1` and `min(need, 5)`; Basic Reactor `min(need, 10)`, `min(need, 10)` and `10`; program names 1 to 24 characters.
- Bounds (builder's): a batch count 1 to 99, a percent 0 to 100, an amount 0 to 1,000,000,000 milli-units, 10 rules, 100 steps, 8 levels. Constants on `ProgramCheck`.
- Nothing in the shell hard-codes a colour; every command goes through `ShellActions`.
- Doc comments explain why and name the failure they prevent (root `CLAUDE.md`).
- Commit straight to `master`. Do not push.
- **Tests are functional only.** Run with `--filter "TestCategory!=Slow"`. No 2,000-seed random play, full first-choice set, `replay-diff`, export or rehearsal. Those wait for the owner's word.

**Moving existing tests.** A test that set a room's batch number gives the room a written program with that number instead (`OrderEngine.OrderedBatch`, Task 4). A test about `fill` or a hidden "never more than needed" moves to the new words, or goes if the rule is gone. Never loosen an assertion to make it pass.

**Rulings made while planning** (the spec leaves these open):
- Decision 5's order is kept within the reactors and then within the factories: those with ordered work by rank, then the rest in declaration order. Reactors go first because no factory recipe takes what a reactor loads, and a factory's wait then reads what the reactors are doing now.
- An *ordered* job short of a factory part reads `NOBODY IS MAKING THEM` even when another factory's program has a line for it. Decision 5 leaves ordered parts out of NEED, so that line would never answer, and Decision 10's words would promise help that does not come.
- A program of any type may have no rules (the owner, 2026-12-19). Its facility does nothing and says `NOTHING TO DO` or `NOTHING NEEDED`. Warnings and advice to the player about such a program come later.
- A waiting job is dropped and chosen again at each call, and kept in state between calls. A facility asked earlier in a tick sees the waiting jobs of the tick before.
- `else` with nothing in it is representable (null is no `else`), because the editor has to show one. `ProgramCheck` refuses it.

## Review Focus

1. **Parts an order already planned.** A factory making Components for another's program must not also make the ones an order's own jobs will make, nor count those as coming. (Task 3)
2. **A need far smaller than one batch.** Needing 4 Components makes one run of 16 and then stops; the next tick does not make 16 more while they travel home. (Task 4)
3. **One need, two sources, two batch sizes.** Needing 300 kg of metal is 6 batches from Matter Mix and 10 from Hydrogen (15 cut to 10). (Task 4)
4. **Editing a shared program while one facility runs a job, one waits and the game is paused.** The job finishes as set; the waiting one reads the new program at once. (Task 6)
5. **A clone's name that would not fit.** Cloning a 24-character name still gives a unique name of at most 24. (Task 6)

## File map

| File | Responsibility |
| :--- | :--- |
| `src/Dimenship.Core/Programs/FacilityProgram.cs` (new) | The tree: program, rules, steps, conditions, sizes |
| `.../Programs/RuleRunner.cs`, `RuleText.cs`, `ProgramCheck.cs`, `ProgramPath.cs` (new) | What it decides, reads as, refuses, and how a line is named |
| `.../Content/Json/ProgramJson.cs` (new) | The one JSON form, for content and saves |
| `.../Simulation/RoomCall.cs` (new, replaces `ReactorCall.cs`) | One room's decision |
| `.../Simulation/Needs.cs` | Orders' needs and programs' needs |
| `.../Simulation/SimulationEngine.Programs.cs` (new) | The player's programs: the five commands |
| `.../Presentation/RoomReport.cs`, `WaitText.cs` | Job, ordered work and waits in words |
| `src/Dimenship.ShellModel/Programs/*` (new) | The draft, its edits, the blocks and their slots |
| `dimenship/scripts/ui/focus/programs/*` | The screen: targets, facility editor, the Evidence Bot's editor |

`RoomProgram.cs`, `ProgramRunner.cs`, `ProgramText.cs` and `ReactorCall.cs` are deleted in Task 4. `Comparison.cs` stays.

---

# Step 1: the words

### Task 1: The language

**Files:**
- Create: `src/Dimenship.Core/Programs/FacilityProgram.cs`, `RuleRunner.cs`, `RuleText.cs`, `ProgramCheck.cs`, `ProgramPath.cs`
- Test: `tests/Dimenship.Core.Tests/Programs/FacilityProgramTests.cs`

**Interfaces:**
- Consumes: `Comparison`, `RecipeWords`, `ItemQuantity`, `ContentCatalog`.
- Produces:

```csharp
public enum RuleKind { Job, Load, Unload }
public sealed record FacilityProgram(ProgramId Id, string Label, FacilityType For, IReadOnlyList<ProgramRule> Rules);
public sealed record ProgramRule(RuleKind Kind, IReadOnlyList<RuleStep> Body);

public abstract record RuleStep;
public sealed record Branch(RuleCondition If, IReadOnlyList<RuleStep> Then, IReadOnlyList<RuleStep>? Else) : RuleStep;
public sealed record SetJob(ItemId Product, JobSize Size) : RuleStep;
public sealed record TakeOrderedWork(JobSize Size) : RuleStep;
public sealed record LoadJob(ItemId? Item) : RuleStep;          // null = what job needs
public sealed record UnloadThis : RuleStep;

public enum SizeKind { Batches, UpToNeed, All }
public readonly record struct JobSize(SizeKind Kind, int Batches);   // Batches is 0 for All

public enum Fact { HasNoJob, HasOrderedWork, JobNeedsMaterial, JobIsOrderedWork }
public abstract record RuleCondition;
public sealed record FactHolds(Fact Fact) : RuleCondition;
public sealed record NeedIs(ItemId Item, Comparison Compare, long Amount) : RuleCondition;
public sealed record StockIs(ItemId Item, Comparison Compare, long Amount) : RuleCondition;
public sealed record StockCovers(ItemId Item, int Batches) : RuleCondition;
public sealed record StorageFillIs(Comparison Compare, int Percent) : RuleCondition;

public interface IRuleReadings
{
    bool Holds(Fact fact);
    long Need(ItemId item);
    long Stock(ItemId item);
    int StoragePercentFull { get; }
    bool StockCovers(ItemId item, int batches);
}
/// Step is the first action reached in the rules of this kind, or null. Unmet is every StockCovers that read false on the way.
public sealed record RuleOutcome(RuleStep? Step, IReadOnlyList<StockCovers> Unmet);
public static RuleOutcome RuleRunner.Run(FacilityProgram program, RuleKind kind, IRuleReadings readings);

public sealed record ProgramLine(string Text, string Path);    // Path is empty for an else
public static IReadOnlyList<ProgramLine> RuleText.Lines(FacilityProgram program, ContentCatalog catalog);
public static string RuleText.Kind(FacilityType type);          // moved from ProgramText
/// The line that sets this job: the first SetJob of the product, or the first TakeOrderedWork when product is null.
public static int? RuleText.LineOfJob(FacilityProgram program, ContentCatalog catalog, ItemId? product);

/// "rules[0].body[1].then[0]" names a step, "rules[0].body[1].then" a list. Used by the loader, the checks and the editor.
public static IReadOnlyList<RuleStep>? ProgramPath.Body(IReadOnlyList<ProgramRule> rules, string path);
public static RuleStep? ProgramPath.Step(IReadOnlyList<ProgramRule> rules, string path);
public static IReadOnlyList<ProgramRule> ProgramPath.WithBody(IReadOnlyList<ProgramRule> rules, string path, IReadOnlyList<RuleStep> body);

public sealed record ProgramFault(string Path, string Message);
public static IReadOnlyList<ProgramFault> ProgramCheck.Faults(
    FacilityType type, IReadOnlyList<ProgramRule> rules, IReadOnlyList<ItemDefinition> items, IReadOnlyList<SchematicDefinition> recipes);
public static IReadOnlyList<ItemId> ProgramCheck.Products(FacilityType type, IReadOnlyList<ItemDefinition> items, IReadOnlyList<SchematicDefinition> recipes);
public static IReadOnlyList<ItemId> ProgramCheck.Inputs(FacilityType type, IReadOnlyList<SchematicDefinition> recipes);
```

- [ ] **Step 1: Write the failing tests.** Build the spec's Basic and Basic Reactor by hand (ids from `DefaultVessel`). Pin the text:

```csharp
Assert.That(RuleText.Lines(BasicReactor, Shipped.Catalog).Select(l => l.Text), Is.EqualTo(new[]
{
    "RULE 1: JOB",
    "if this has no job",
    "  if need Basic Metals > 0",
    "    job = Basic Metals, min(need, 10)",
    "  else if need Technical Materials > 0",
    "    job = Technical Materials, min(need, 10)",
    "  else if this has ordered work",
    "    job = next ordered work, 10",
    "RULE 2: LOAD",
    "if job needs material",
    "  if job is ordered work",
    "    load what job needs",
    "  else if storage has Matter Mix for 1 batch",
    "    load Matter Mix for job",
    "  else if storage has Hydrogen for 1 batch",
    "    load Hydrogen for job",
}));
```

  Also: `for 2 batches`, `storage has Bulkheads < 10`, `storage has Matter Mix >= 500 kg`, `storage is < 80 % full`, `unload this`, `job = next ordered work, all`, and `(no rules)` for a program with none. A counted item's amount has no `×`, and zero is `0` for both.

  `TheRunner_TakesTheFirstActionOfItsKind`: JOB rules never answer a load and the reverse; a true branch that reaches nothing does not try its `else`; two JOB rules, the first reaching nothing, take the second's; `Unmet` lists Matter Mix then Hydrogen when both read false.

  `ProgramCheck` accepts a program with no rules, for every type. It refuses, each changed alone in a valid program and named by its exact path: an empty rule body, `then` or `else`; an action of another kind in a rule; a rule kind the type does not have; a `Fact`, `NeedIs` or `StockCovers` in a pad's program; `StockCovers`, `JobNeedsMaterial` or `JobIsOrderedWork` in a JOB rule; a product the type cannot make, and a bot; a material no recipe of the type takes; `All` on a `SetJob`; `UpToNeed` on a `TakeOrderedWork`; each bound one past its end.
- [ ] **Step 2: Run to see them fail.** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~FacilityProgramTests"`. Expected: does not compile.
- [ ] **Step 3: Implement.** An `else` holding exactly one `Branch` prints as `else if`. Each line's path is its step's, so `LineOfJob` and the editor mark the same line. `ProgramPath` is the only code that parses or writes a path.
- [ ] **Step 4: Run the same tests.** Expected: PASS.
- [ ] **Step 5: Commit** `feat: a facility's program is rules that set its job and load for it`

### Task 2: Its JSON form

**Files:**
- Create: `src/Dimenship.Core/Content/Json/ProgramJson.cs`; add its DTOs to `ContentJsonContext.cs`
- Test: `tests/Dimenship.Core.Tests/Content/ProgramJsonTests.cs`

**Interfaces:**
- Consumes: Task 1's records.
- Produces:

```csharp
public sealed record RuleDto { string? Rule; IReadOnlyList<RuleStepDto>? Body; }
public sealed record RuleStepDto { string? If; string? Job; string? Load; string? Unload; string? Item; string? Compare; long? Amount;
                                   long? Batches; long? Percent; string? Size; IReadOnlyList<RuleStepDto>? Then; IReadOnlyList<RuleStepDto>? Else; }
/// Null when anything was refused; every refusal goes to report(path, message). It reads words only; ProgramCheck judges the program.
public static IReadOnlyList<ProgramRule>? ProgramJson.Read(IReadOnlyList<RuleDto>? rules, Action<string, string> report);
public static IReadOnlyList<RuleDto> ProgramJson.Write(IReadOnlyList<ProgramRule> rules);
```

```json
{ "rule": "job", "body": [
  { "if": "no_job", "then": [
    { "if": "need", "item": "basic_metals", "compare": ">", "amount": 0, "then": [
      { "job": "product", "item": "basic_metals", "size": "up_to_need", "batches": 10 } ], "else": [
      { "if": "ordered_work", "then": [ { "job": "ordered_work", "size": "batches", "batches": 10 } ] } ] } ] } ] }
{ "rule": "load", "body": [
  { "if": "job_needs_material", "then": [
    { "if": "job_is_ordered_work", "then": [ { "load": "job_needs" } ], "else": [
      { "if": "stock_for", "item": "matter_mix", "batches": 1, "then": [ { "load": "item", "item": "matter_mix" } ] } ] } ] } ] }
```

  The rest: `"if": "stock"` with `item`, `compare`, `amount`; `"if": "storage_fill"` with `compare`, `percent`; `"size": "all"`; `"rule": "unload"` with `{ "unload": "this" }`. Amounts are milli-units.

- [ ] **Step 1: Write the failing tests.** Every step and condition goes `Write` then `Read` and comes back equal. Refused by path: two verbs on one step, a field its verb does not take, an unknown word, a missing operand, and a `then` beside an action.
- [ ] **Step 2: Run to see them fail.** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~ProgramJsonTests"`. Expected: does not compile.
- [ ] **Step 3: Implement** in the style of `JsonContentSource.Step` (one flat record per step, so a step with two verbs is refused and not half read).
- [ ] **Step 4: Run the same tests.** Expected: PASS.
- [ ] **Step 5: Commit** `feat: a facility's program has one written form`

### Task 3: A waiting job is a need

**Files:**
- Modify: `src/Dimenship.Core/State/VesselState.cs` (`FacilityInstance`), `State/Orders.cs`, `Simulation/Needs.cs`, `Simulation/WorldSnapshot.cs:501`
- Test: `tests/Dimenship.Core.Tests/Orders/NeedsTests.cs`

**Interfaces:**
- Produces:

```csharp
/// State/Orders.cs. What a room's program chose and could not load: batches of one recipe, no order's. Saved from Task 4.
public sealed record WaitingJob(SchematicId Recipe, int Batches);
public WaitingJob? FacilityInstance.Waiting { get; set; }

public long Needs.StillToMake(ItemId item, ExecutorId? asking, long promised = 0);
public sealed record NeedReading(ItemId Item, long Needed, long Coming, int Orders, int Facilities);
```

- Rules: asked for = what ordered factory work takes, **for reactor goods only**, as today, plus `Batches × input` of every `Waiting` except `asking`'s own. Coming, for a reactor good, as today. Coming for anything else counts only what no order asked for: batches with no owning order, returns with no `ForOrder`, and goods leaving a room whose batch no order owns. `All()` lists reactor goods and then, in catalog item order, every other item asked for; `asking` is null there.

- [ ] **Step 1: Write the failing tests**, setting `Waiting` by hand through `Collaborators.Over`:
  - Factory Beta waiting on 2 batches of Bulkheads, 3 Components free: Factory Alpha reads a need of 5 Components and Beta reads 0.
  - The same with a batch of 16 unordered Components under way: 0. With that batch owned by an order: still 5.
  - An order's own Bulkheads job short of Components: need for Components is 0.
  - A waiting job's Basic Metals add to what an order's jobs take, and `NeedReading` counts 1 order and 1 facility.
- [ ] **Step 2: Run to see them fail.** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~NeedsTests"`. Expected: does not compile.
- [ ] **Step 3: Implement.** The engine and `ReactorCall` pass the asking reactor's id.
- [ ] **Step 4: Run the kernel suite.** `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow"`. Expected: PASS, since nothing sets `Waiting` yet.
- [ ] **Step 5: Commit** `feat: what a facility's own job lacks counts as a need`

### Task 4: The switch: every room runs the new program

The largest task: content, engine and save change together, because a room runs one language or the other.

**Files:**
- Create: `src/Dimenship.Core/Simulation/RoomCall.cs`
- Modify: `dimenship/content/catalog/programs.json`, `Content/JsonContentSource.cs` (`LinkPrograms`), `Content/ContentCatalog.cs`, `Content/Json/ContentFiles.cs`
- Modify: `Simulation/SimulationEngine.Rooms.cs`, `.Orders.cs:240`, `.Commands.cs:80`, `Commands.cs:111`, `RoomReadings.cs` (keeps `Fits` and `MostThatFit` as `RoomFit`, and `RoomList`), `SnapshotBuilder.cs`, `WorldSnapshot.cs`
- Modify: `State/VesselState.cs` (`BatchRuns` goes), `State/Ledgers.cs:345` (`ProgramLedger`), `State/WorldState.cs`, `State/StateIds.cs`, `State/Save/SaveFile.cs`, `State/Save/WorldSave.cs`
- Modify callers so the solution builds: `Presentation/RoomReport.cs`, `WaitText.cs`, `tools/Dimenship.Replay/Replay.cs`, `dimenship/scripts/ui/panels/RoomControls.cs`, `PadControls.cs`
- Delete: `Programs/RoomProgram.cs`, `ProgramRunner.cs`, `ProgramText.cs`, `Simulation/ReactorCall.cs` and their tests
- Modify tests: `WorldBuilder.cs`, `Orders/OrderEngine.cs`, `Orders/ReactorTests.cs`, `RoomTests.cs`, `State/WorldSaveTests.cs`, `Content/ProgramLoaderTests.cs`
- Test: `tests/Dimenship.Core.Tests/Orders/FacilityProgramPlayTests.cs`

**Interfaces:**
- Consumes: Tasks 1 to 3.
- Produces:

```csharp
internal enum CallRefusal { None, NothingToDo, Locked, NoLoadRule, SourceNotNamed, CannotCall }

/// What a room's program came to, changing nothing. Product is null when no job was chosen. Recipe is null while the source is unknown.
internal sealed record RoomDecision(
    ItemId? Product, SchematicDefinition? Recipe, int Batches, TaskInstance? Ordered,
    WaitingJob? Waiting, IReadOnlyList<StockCovers> Unmet, CallRefusal Refusal);

internal RoomDecision RoomCall.Decide(FacilityInstance room, TaskInstance? firstOrdered,
    IReadOnlyDictionary<ItemId, long>? spoken, IReadOnlyDictionary<ItemId, long>? promised);
/// Whether a JOB rule of the room's program sets a job making this item, by an unlocked recipe.
internal bool RoomCall.Answers(FacilityInstance room, ItemId item);

public sealed record SetRoomProgram(ExecutorId Room, ProgramId Program) : Command;
// RoomWait, appended: NoLoadRule, SourceNotNamed
// RoomState: Batch goes; Product (ItemId?), Made (int), Waiting (WaitingJob?) and AnsweredBy (ExecutorId?) are added; Kits stays.
// AnsweredBy is the first other built factory whose program answers what this room lacks, while it is busy with something else.

// The player's programs as state. Here, so that version 9 is settled once and tests can run a program of their own.
public IReadOnlyList<FacilityProgram> ProgramLedger.Written { get; }        // in the order written
public ProgramId ProgramLedger.MintWritten();                               // user:1, user:2, ...
public bool ProgramId.IsWritten { get; }                                    // starts with "user:"
public FacilityProgram? WorldState.ProgramOf(ContentCatalog catalog, ProgramId id);   // the one lookup; nothing else calls Catalog.Program

// tests: static ProgramId OrderEngine.OrderedBatch(SimulationEngine engine, ExecutorId room, int batches)
//        writes a copy of Basic whose ordered size is `batches` and runs it there
```

- The decision, in order:
  1. Run the JOB rules. No step: `NothingToDo`.
  2. `TakeOrderedWork`: the recipe is the order's; batches = the size, or all left, never more than is left. `SetJob`: the recipes of the room's type making that product, `byRequestOnly` left out; one is the recipe, several leave it unknown.
  3. Run the LOAD rules. No step: `CannotCall` when `Unmet` names something the job can be made from, else `NoLoadRule`.
  4. `LoadJob(null)` with no recipe known: `SourceNotNamed`. `LoadJob(item)` picks the recipe for the product taking that item, `byRequestOnly` included; an ordered job whose own recipe does not take it: `NoLoadRule`.
  5. A recipe not unlocked: `Locked`.
  6. `UpToNeed` becomes `min(n, ceil(need / output))`; 0 is `NothingToDo`.
  7. Cut to whole batches free in storage, then to what fits (`RoomFit.MostThatFit`). 0 is `CannotCall`.
  8. `Waiting` is set whenever nothing was called, no order asked, and a recipe is known.
- `StockCovers(item, n)` is false when no recipe for the job's product takes the item, or the ordered job's does not.

- [ ] **Step 1: Write the failing play tests** in `FacilityProgramPlayTests`, on `WorldBuilder` or the shipped vessel as each needs:
  - `AReactor_MakesOnlyTheBatchesNeeded`: needing 30 kg of metal calls 1 batch; needing 300 kg calls 6 from Matter Mix; with no Matter Mix, 10 from Hydrogen.
  - `AJob_IsCutToWhatItsLoadBrought`: needing 10 batches with Matter Mix for 8, the reactor makes 8 and then asks again.
  - `AReactor_TurnsToHydrogen_ForOneJob_AndGoesBack` when Matter Mix lands part way.
  - `AnOrderedSource_IsWaitedFor`: a stock order from Matter Mix with none aboard and Hydrogen free makes nothing, and the wait names Matter Mix.
  - `OneFactorysShortage_IsAnothersJob`: Beta runs `if storage has Bulkheads < 10 / job = Bulkheads, 2`, Alpha runs Basic. With metal and no Components, Alpha makes exactly one run of 16 and no second, Beta makes 2 Bulkheads, and it goes on until storage has 10.
  - `AnOrdersOwnParts_AreMadeOnce`: the same vessel with an order for 4 Bulkheads placed; the Components made are the order's and what Beta's job lacks, each rounded up to whole runs once.
  - `WithNoLineForIt_NobodyIsMakingThem`: Alpha's program has no Components line; Beta's wait is `MissingMaterial` with nobody making it. An *ordered* Bulkheads short of Components reads the same even though Alpha has the line, because ordered parts are not a need.
  - `AWaitingJob_IsChosenAgain`: an order cancelled before its load leaves the room with nothing to do at the next reading.
  - `AFactoryWithNoRules_DoesNothing`, with an order waiting in it, and reads that its program came to no job.
  - `AProgramWithNoLoadRule_SaysSo`, and `SourceNotNamed` for `job = Basic Metals` with `load what job needs`.
  - `SavingAWaitingJobAndAJobInHand_ChangesNothingAfter`: save, load and 500 ticks equals 500 ticks, byte for byte.
  - `SavingAWrittenProgram_KeepsIt`: the save loads to the same bytes. One naming an item the catalog lacks is reported at `programs[0].rules[0].body[0].item`; one whose id lacks `user:`, or that repeats an id or a name, is refused by path.
- [ ] **Step 2: Run to see them fail.** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~FacilityProgramPlayTests"`. Expected: does not compile.
- [ ] **Step 3: Content and loader.** `programs.json` holds the spec's five programs (Basic, Full Load, Basic Reactor, Empty), each `{ id, label, for, rules }`. `LinkPrograms` reads by `ProgramJson.Read`, then reports every `ProgramCheck` fault by path. `WorldBuilder.Programs` and `TheTestBuilder_CarriesTheShippedPrograms` follow.
- [ ] **Step 4: The engine.** `CallBatches` asks reactors with ordered work by rank, then the other reactors in declaration order, then factories with ordered work by rank (`InCallOrder`, deliveries in their place), then the other factories in declaration order. All go through one `CallRoom`: clear `Waiting`, decide, call or say why, set `Waiting`. An unordered factory batch is minted, sent home and forgotten exactly as a reactor's is (`CallReactor`, `SendHome`). `ForecastCall` walks the same four groups with the same tallies, so a paused reading matches the next tick.
- [ ] **Step 5: Help and waits.** `SomebodyMakes(waiting, item)` also answers true for a factory good when the waiting room's job is no order's and another built, unstuck factory `Answers` it. `IsStuck` covers factories and the two new waits. A factory whose program came to no job keeps `NoOrders`, also when ordered work waits that no rule takes; only its words change (Task 8).
- [ ] **Step 6: The save, version 9.** `waiting` (optional: `recipe`, `batches`) on a facility; `batchRuns` gone; `programs` at the top, read by `ProgramJson` and judged by `ProgramCheck`. Refused by path: batches outside 1 to 99, `waiting` beside a batch or on a facility that is no room. Drift: a recipe the room's type cannot run. The batch check that let only a reactor hold an unordered batch lets any room.
- [ ] **Step 7: Move the old tests** as the constraints say, and delete what tested the old words. In `RoomControls` the BATCH row goes; CHANGE stays until Task 12.
- [ ] **Step 8: Run everything but the slow.** `dotnet build DimenshipGame.sln` and `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow"`. Expected: 0 errors; PASS except `RandomPlayer` tests, which Task 7 moves; list any other failure.
- [ ] **Step 9: Commit** `feat: factories and reactors run rules that set a job and load for it`

### Task 5: A pad's program unloads it

**Files:**
- Modify: `Simulation/SimulationEngine.Hauls.cs:295` (split `UnloadPad` into a check and the hauls), `SimulationEngine.Rooms.cs` (call phase, last)
- Test: `tests/Dimenship.Core.Tests/Orders/PadProgramTests.cs`

**Interfaces:**
- Produces: `private string? WhyNotUnload(FacilityInstance pad)`, null when it can; the command throws its answer, the program acts only on null.

- [ ] **Step 1: Write the failing tests.** With `if storage is < 80 % full / unload this`: a landed craft's yield reaches storage with no command; at 80% nothing is sent, and it is sent after an eject takes storage below; a pad already unloading gets no second haul; with `Empty`, nothing moves until `UnloadPad`.
- [ ] **Step 2: Run to see them fail.** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~PadProgramTests"`. Expected: FAIL, nothing unloaded.
- [ ] **Step 3: Implement.** Pads are asked in declaration order after the rooms. `StoragePercentFull` is the main hold's occupancy rounded down, the number the screens show.
- [ ] **Step 4: Run the kernel suite** (not slow). Expected: PASS, `RandomPlayer` aside.
- [ ] **Step 5: Commit** `feat: a launch pad's program can unload it`

### Task 6: Programs the player writes

**Files:**
- Create: `src/Dimenship.Core/Simulation/SimulationEngine.Programs.cs`
- Create: `src/Dimenship.Core/Programs/ProgramNames.cs`
- Modify: `Simulation/Commands.cs`, `SimulationEngine.Commands.cs`, `WorldSnapshot.cs`, `SnapshotBuilder.cs`
- Test: `tests/Dimenship.Core.Tests/Programs/WrittenProgramTests.cs`

**Interfaces:**
- Produces:

```csharp
public sealed record AddProgram(FacilityType For, string Name, IReadOnlyList<ProgramRule> Rules) : Command;
public sealed record CloneProgram(ProgramId Source, ExecutorId? Target) : Command;     // Target runs the clone if it ran the source
public sealed record ChangeProgram(ProgramId Program, IReadOnlyList<ProgramRule> Rules) : Command;
public sealed record RenameProgram(ProgramId Program, string Name) : Command;
public sealed record DeleteProgram(ProgramId Program) : Command;

public IReadOnlyList<FacilityProgram> WorldSnapshot.Programs { get; }       // the catalog's, then the written
public ProgramId? CommandAccepted.Program { get; init; }                    // the program added or cloned
public static string ProgramNames.NextClone(string name, IEnumerable<string> taken);   // Core/Programs
```

- `NextClone` strips a trailing ` v<number>` and takes the first free number from 2, or from one past the source's own: `F.A` gives `F.A v2`, `F.A v2` gives `F.A v3`. A base too long is cut so the whole fits 24.
- Refusals: a built-in changed, renamed or deleted (`Basic is built in. Clone it to change it.`); a name empty, over 24, or taken for that type, ignoring case; a program some facility runs, deleted (naming the facilities); rules `ProgramCheck` faults (the first fault, with its path); a locked recipe is **not** refused.

- [ ] **Step 1: Write the failing tests.**
  - `TheOwnersSteps`: F.A runs on Alpha; set it on Beta, clone it with Beta as target, rename to F.B, change F.B. Beta runs F.B changed, Alpha runs F.A unchanged.
  - Cloning with a target that runs something else changes no facility.
  - Changing a shared program while paused: the facility with a job keeps its batch and its size; the waiting one's reading is the new program's in the snapshot the command leaves.
  - Each refusal above changes nothing (the save before and after is identical).
  - `NextClone` on a 24-character name.
  - `SwappedLines_MakeTechnicalMaterialsFirst`: a cloned Basic Reactor with its first two lines swapped, while both are needed.
- [ ] **Step 2: Run to see them fail.** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~WrittenProgramTests"`. Expected: does not compile.
- [ ] **Step 3: Implement.** `OrderEngine.OrderedBatch` now uses `AddProgram` and `SetRoomProgram`.
- [ ] **Step 4: Run the kernel suite** (not slow). Expected: PASS, `RandomPlayer` aside.
- [ ] **Step 5: Commit** `feat: the player can clone a program, change it and name it`

### Task 7: Random play on the new rules

**Files:**
- Modify: `tests/Dimenship.Core.Tests/Orders/RandomPlayer.cs`, `RandomPlayTests.cs`, `KnownStallTests.cs`

- [ ] **Step 1: Move the oracle.** It works out need and what a program answers by its own sums, not by calling `Needs` or `RoomCall`. Player moves gain: set a program, clone, change to one of four fixed programs (stock Bulkheads, Components first, the two reactor lines swapped, pad unload at 80%), delete. New checks: an unordered batch under `min(need, n)` is never more than the need then, rounded up; a waiting job is never beside a batch; every wait names a cause from Decision 10.
- [ ] **Step 2: Run the quick seeds.** `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow"`. Expected: PASS. Fix what it finds in the kernel with a small named test each. A stall that is the rules working as approved goes to `docs/reviews/2026-12-16-known-issues.md` and the final report, not into the oracle.
- [ ] **Step 3: Commit** `test: random play writes programs and lets facilities serve each other`

### Task 8: The words on the screens

**Files:**
- Modify: `Presentation/WaitText.cs`, `RoomReport.cs`, `OrderList.cs`; `dimenship/scripts/ui/panels/RoomControls.cs`, `PadControls.cs`; `focus/ExecutorCard.cs:174`; `focus/operations/OperationsFocus.cs:514`; `StageIcons`
- Test: `tests/Dimenship.Core.Tests/Presentation/RoomReportTests.cs`, `WaitTextTests.cs`

**Interfaces:**
- Produces:

```csharp
/// What the facility is doing now or waits to do. Order is null for a job its program chose.
public sealed record RoomJobNow(ItemId Product, int Made, int Batches, OrderId? Order, bool Waiting);
// RoomReport: Batch, UsesBatch and Notes go; Job (RoomJobNow?) is added; Jobs is renamed Ordered; Needs is filled for factories too
// RoomNeedRow gains Facilities (int)
```

- [ ] **Step 1: Write the failing tests.** Exact words: `NOTHING TO DO`; `NO RULE LOADS THIS JOB`; `NAME A SOURCE TO LOAD`; Beta short of parts reads `NEEDS 8 COMPONENTS · NOBODY IS MAKING THEM`, `· BEING MADE`, and, when Alpha has the line and is busy, `· FACTORY ALPHA WILL MAKE THEM`. The report's `Job` is Components, 2 made of 5, with no order; `CurrentLine` is the line that set it, for a factory too.
- [ ] **Step 2: Run to see them fail.** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~RoomReportTests|FullyQualifiedName~WaitTextTests"`. Expected: FAIL on the new words.
- [ ] **Step 3: Implement.** Player-facing `JOBS` becomes `ORDERED WORK` in the inspector and the composer, and a card reads `2 ORDERED`; a reactor's `STOCK ORDERED HERE` becomes `ORDERED WORK` too. The inspector gains a JOB row (`COMPONENTS 2 / 5`) over it. A need reads `for 1 order, 1 facility`.
- [ ] **Step 4: Run the three non-Godot suites** (not slow) and `dotnet build dimenship/Dimenship.csproj`. Expected: PASS; 0 errors.
- [ ] **Step 5: Look at it.** Run the game, Free play: select a factory, a reactor and a pad; place an order. Nothing is cut off, and the marked line matches the job.
- [ ] **Step 6: Commit** `feat: the screens say what a facility's job is and what work is ordered`

### Task 9: Replay, checkpoints and the first step's documents

**Files:**
- Modify: `tools/Dimenship.Replay/Replay.cs:247`, `ReplayScript.cs`, `ReplayReport.cs`; `dimenship/demo/checkpoints/*`; `docs/Game Design v0.9.md` §5.8 and glossary; the two earlier specs; the kernel's, content's, shell model's and replay's `CLAUDE.md`
- Test: `tests/Dimenship.Replay.Tests/ReplayTests.cs`, `UnfinishedPlayTests.cs`

- [ ] **Step 1: Replay.** A script's `batch` (1 to 99) now means every factory runs a written copy of its program with that number as its ordered size, added before the first tick. A `program` command drops its `batch`. Update the tests to that, and keep the 1 against 5 comparison.
- [ ] **Step 2: Run the replay and shell model suites** (not slow), as two commands at once. Expected: PASS. Pinned numbers that move because a reactor's batch is now at most 10 are re-pinned, each old and new value listed in the commit body.
- [ ] **Step 3: One first choice**, as the last program did: `dotnet run --project tools/Dimenship.Replay -- dimenship/content tools/Dimenship.Replay/scripts/unfinished/first-reactor_b.json attentive`. Expected: all four slots finish; the first miner flies within 600 ticks (`UnfinishedPlayTests`). If not, stop and report to the owner before tuning.
- [ ] **Step 4: Re-record the checkpoints.** `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`. Report every beat whose length changed.
- [ ] **Step 5: Documents.** The GDD and glossary say rules, job, ordered work and load. Each Decision of the two earlier specs that this changes gets a dated note. `CLAUDE.md` files describe the new types and drop the old.
- [ ] **Step 6: Commit** `docs: the documents, the replays and the demo follow programs made of rules`

---

# Step 2: the screen

### Task 10: The editor, without a screen

**Files:**
- Create: `src/Dimenship.ShellModel/Programs/ProgramEditor.cs`, `ProgramBlocks.cs`, `ProgramTargets.cs`
- Test: `tests/Dimenship.ShellModel.Tests/ProgramEditorTests.cs`, `ProgramBlocksTests.cs`, `ProgramTargetsTests.cs`

**Interfaces:**
- Consumes: `ProgramPath`, `ProgramCheck`, `WorldSnapshot.Programs`, Task 6's commands.
- Produces:

```csharp
/// One draft. Edits replace the kernel's immutable rules, so undo is the list of earlier ones (64 kept).
public sealed class ProgramEditor
{
    public static ProgramEditor For(FacilityProgram program);
    public static ProgramEditor New(FacilityType type, IEnumerable<string> taken);   // "Program 1", an empty JOB rule and load what job needs; a pad's is one empty UNLOAD rule
    public ProgramId? Id { get; }  public FacilityType Type { get; }  public string Name { get; set; }
    public IReadOnlyList<ProgramRule> Rules { get; }
    public bool Changed { get; }
    public bool Insert(string bodyPath, int index, RuleStep step);      // false when the rule's kind does not take it
    public bool Move(string stepPath, string bodyPath, int index);      // false into itself, or into a rule of another kind
    public void Remove(string path);
    public void Replace(string stepPath, RuleStep step);
    public void SetCondition(string branchPath, RuleCondition condition);
    public void AddElseIf(string branchPath);  public void AddElse(string branchPath);
    public void AddRule(RuleKind kind);  public void RemoveRule(int index);  public void MoveRule(int from, int to);
    public bool Undo();  public bool Redo();  public void Revert();
    public IReadOnlyList<ProgramFault> Faults(ContentCatalog catalog);
    public Command? Apply();                                            // AddProgram or ChangeProgram; null when nothing changed
}

public sealed record ProgramBlock(string Keyword, string Words, RuleKind? Kind, RuleCondition? Condition, RuleStep? Step);
public static IReadOnlyList<ProgramBlock> ProgramBlocks.For(FacilityType type, WorldSnapshot snapshot, ContentCatalog catalog);

public enum SlotUse { Item, Comparison, Amount, Batches, Percent, Size }
public sealed record SlotOption(string Id, string Label);
public sealed record BlockSlot(SlotUse Use, string Lead, string Trail, string Value, long Number, long Min, long Max, string? Unit, IReadOnlyList<SlotOption> Options);
public static IReadOnlyList<BlockSlot> ProgramBlocks.Slots(RuleStep step, FacilityType type, WorldSnapshot snapshot, ContentCatalog catalog);       // a Branch's are its condition's
public static RuleStep ProgramBlocks.With(RuleStep step, int slot, string? value, long number, ContentCatalog catalog);

public sealed record ProgramTarget(ExecutorId? Facility, string Name, ProgramId? Runs, bool Built);   // Facility null = the Evidence Bot
public sealed record TargetGroup(string Title, FacilityType? Type, IReadOnlyList<ProgramTarget> Targets);
public static IReadOnlyList<TargetGroup> ProgramTargets.Of(WorldSnapshot snapshot, ContentCatalog catalog);
public sealed record ProgramRow(ProgramId Id, string Name, bool BuiltIn, bool RunByTarget, IReadOnlyList<string> RunBy);
public static IReadOnlyList<ProgramRow> ProgramTargets.Programs(WorldSnapshot snapshot, ContentCatalog catalog, FacilityType type, ExecutorId? target);
```

- [ ] **Step 1: Write the failing tests.**
  - Built by edits alone from `New(Factory)`, the pad program from `New(MissionDock)` and Basic from an empty factory draft equal the kernel's records, and `Apply` is accepted by a real engine.
  - A LOAD action into a JOB rule is refused, an `if` into its own `then` is refused, and neither changes the draft. Moving a step down its own list lands where it was dropped.
  - Undo and redo walk every kind of edit; `Revert` returns to what `For` was given.
  - An empty `then` is a fault at that branch, and `Faults` is empty for every shipped program.
  - Every block offered for each type passes `ProgramCheck` when dropped in a fitting place, and `With` on every slot changes what `RuleText` prints. No bot and no locked product is offered; a reactor is offered Scrap to load.
  - Targets list factories, reactors, pads and bots in that order, no extractor, unbuilt ones marked. Program rows mark built-ins and who runs each.
- [ ] **Step 2: Run to see them fail.** `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~Program"`. Expected: does not compile.
- [ ] **Step 3: Implement.** Amounts in slots are whole units; the model converts to milli-units.
- [ ] **Step 4: Run the suite** (not slow). Expected: PASS.
- [ ] **Step 5: Commit** `feat: a program can be edited block by block, with undo`

### Task 11: The Programs screen

**Files:**
- Create in `dimenship/scripts/ui/focus/programs/`: `TargetList.cs`, `FacilityEditor.cs`, `FacilityCanvas.cs`, `FacilityPalette.cs`, `MissionEditor.cs`
- Modify: `ProgramsFocus.cs` (hosts the target list and one of the two editors), `BlockView.cs`, `SlotControl.cs`, `BlockDropStrip.cs`, `BlockDragData.cs` (a slot may carry its own options; a drag may carry a kernel block or path), `ShellContext.cs`, `ShellRoot.cs:563`
- Modify: `ProgramLibrary.cs`, `ProgramModel.cs`, `ProgramVocabulary.cs`, `MissionDraftBridge.cs` (the three vessel programs and all blocks outside the Mission domain go)
- Delete: `ProgramList.cs`

**Interfaces:**
- Consumes: Task 10.
- Produces: `ShellContext.ProgramDrafts` (`Dictionary<ProgramId, ProgramEditor>`, and one unapplied new draft per type), `ShellContext.ProgramTarget` (`ExecutorId?`, the last one picked). `PendingProgramKey` and `SelectedProgramKey` keep their meaning for Corridor Watch.

- [ ] **Step 1: Move the mock aside.** `MissionEditor` is today's header, `RuleCanvas` and `BlockPalette`, shown for the Evidence Bot and marked PREVIEW. Every caption the autopilot and the demo look for stays (`+ ADD NEW RULE`, `EVERY TICK`, `EMPTY`, `Contact Distance`, `Hold Position`). Opening by Corridor Watch's key picks the Evidence Bot.
- [ ] **Step 2: Build the facility side** as the spec's Decision 9 lays it out: target list, program list with `+ NEW PROGRAM`, header with RENAME, CLONE, DELETE (two presses) and `RUN BY`, `RUN ON {TARGET}`, the rule canvas, APPLY and REVERT, and the palette for the type. `+ ADD RULE` offers JOB or LOAD.
- [ ] **Step 3: Wire it.** Every change goes through `ShellActions.Execute` and a refusal is worded by `Labels.Refusal`. The first edit of a built-in clones it, with the target, and continues in the clone's draft. Faults mark their block and put the reason beside APPLY, which is disabled. The line of the target's present job is marked while the program shown is the one it runs and the draft is unchanged. The view redraws from a snapshot only when the programs, who runs them, or the marked line changed, so a tick never takes a slot's focus.
- [ ] **Step 4: Build and run the shell suites.** `dotnet build DimenshipGame.sln`; `dotnet test tests/Dimenship.Shell.Tests` and `tests/Dimenship.ShellModel.Tests`, not slow. Expected: 0 errors; PASS.
- [ ] **Step 5: Look at it** at 1920x1080 and 1280x720, in Free play: clone Basic on Factory Alpha by editing it, rename it, give it the Bulkheads stock line by dragging, APPLY, run time, and see Alpha do it. Swap two lines of a cloned Basic Reactor. Leave the screen mid-edit and come back to the draft.
- [ ] **Step 6: Commit** `feat: the Programs screen edits the programs the vessel runs`

### Task 12: The button on the facility

**Files:**
- Modify: `focus/ExecutorCard.cs`, `focus/NodeCard.cs`, `focus/BaseGraphFocus.cs`, `panels/RoomControls.cs` (CHANGE and its list go), `panels/PadControls.cs`, `ShellActions.cs`, `ShellRoot.cs`, `ShellContext.cs`; `Presentation/RoomReport.cs` (`Choices` and `ProgramChoice` go)

**Interfaces:**
- Produces: `ShellActions.ProgramRequested` (`Action<ExecutorId>`, required), `ShellContext.PendingProgramTarget` (`ExecutorId?`, consumed by `ProgramsFocus.OnMount`, before `PendingProgramKey`).

- [ ] **Step 1: The command.** It parks the facility and switches to Programs, which picks it and the program it runs. A program with an unapplied draft opens on the draft.
- [ ] **Step 2: The buttons.** `PROGRAM: {NAME}` on a built factory's, reactor's and pad's card, and in the inspector's PROGRAM row. The card's button takes the press, so it neither selects nor activates the card. A long name is cut with an ellipsis and a tooltip. Unbuilt cards have none. Cards do not grow past their grid cell, so no route moves (`OnTheShippedVessel_NoTwoEdgesCross` and the fit stay as they are).
- [ ] **Step 3: Build and run the shell suites** as in Task 11. Expected: 0 errors; PASS.
- [ ] **Step 4: Look at it**: press the button on Factory Alpha, Reactor Alpha and Launch Pad 1, on the card and in the inspector, at the resting zoom and the fitted zoom.
- [ ] **Step 5: Commit** `feat: a facility's card opens the program it runs`

### Task 13: The demo, the documents and a last look

**Files:**
- Modify: `src/Dimenship.ShellModel/Demo/PublisherDemo.cs:105` and `:132` (the hints name the Evidence Bot in the target list), `dimenship/scripts/rehearsal/Autopilot.cs:198` if a step must pick the target, `docs/publisher-demo-rehearsal-sheet.md`, `dimenship/scripts/ui/CLAUDE.md`, `focus/programs/CLAUDE.md`, `focus/CLAUDE.md`, `src/Dimenship.ShellModel/CLAUDE.md`, root `CLAUDE.md`, `docs/Dimenship Programming v0.1.md`, the spec's status and *What came out differently*

- [ ] **Step 1: Play the fix beat by hand** in a Campaign from its checkpoint (the presenter's keys): the briefing opens Corridor Watch, the one-rule fix drops in as before, and the trip succeeds.
- [ ] **Step 2: Documents.** Root `CLAUDE.md` no longer calls Programs a concept mock, apart from the Evidence Bot's editor. Say in the spec what differs from it.
- [ ] **Step 3: The final check.** `dotnet build DimenshipGame.sln`, then the four suites with `--filter "TestCategory!=Slow"`. Expected: 0 errors, 0 warnings; PASS.
- [ ] **Step 4: Commit** `docs: programs are written on the screen that runs them`

## Left for the owner to ask for

The 2,000-seed random play, the full first-choice set, an export, a rehearsal, and the push.
