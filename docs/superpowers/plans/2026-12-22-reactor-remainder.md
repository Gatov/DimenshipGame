# A reactor's run says what it loses — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built, 2026-12-22 (not yet seen in the running game)

**Goal:** A reactor's inspector names what each run loses, and the MAKE form names what an order will lose, both from
one calculation over the catalog.

**Architecture:** One projection in `Core/Presentation`, `RecipeLoss`, works out a recipe's loss and words both lines,
so the wording is tested on the shipped catalog like `WaitText`. The shell only places the lines: `RoomControls` under
JOB, from the room's `Recipe` on the snapshot, and `MakeControls`' TAKES, from the plan's jobs.

**Tech Stack:** C# (.NET 8), NUnit 4.5.1, Godot 4.7.1.

**Spec:** `docs/superpowers/specs/2026-12-22-reactor-remainder-design.md`

## Why

Issue #98: 200 of every 250 kg of Matter Mix a reactor takes in vanishes without a word, and the owner settled
(2026-12-22) that the game shows it as one figure, worded LOST.

## Global Constraints

- No change to the kernel's state, the save, events or content (spec, Done when).
- Integers only in `Dimenship.Core`; a weight is milli-kilograms, written by `ItemQuantity`.
- A loss is shown only when every input and the output are `ItemUnit.Kilogram` and the loss is above zero.
- The words are `EACH RUN {inputs} → {output} · {loss} LOST` and `{total} LOST`, every amount with every digit
  (`ItemQuantity.Format`), item labels in capitals, inputs joined by ` + `.

## Review Focus

1. A recipe with no inputs (`extract_hydrogen`): the loss would be negative, so null, never `-20 kg LOST`.
2. A factory recipe with a counted output (`press_components`): null, even though its weights could be subtracted.
3. A plan with jobs of both kinds: the total counts the reactor's jobs only, runs times loss.
4. A room with no recipe (no job, or a reactor whose source is not chosen): the inspector line is hidden, not blank.
5. A loss that is not whole kilograms (`separate_technical`, 248.75 kg): every digit kept, so the line adds up.

---

### Task 1: `RecipeLoss`, the calculation and its words

**Files:**
- Create: `src/Dimenship.Core/Presentation/RecipeLoss.cs`
- Modify: `src/Dimenship.Core/Presentation/ItemQuantity.cs` (a public `Kilograms(long milliKg)`, every digit, for a
  weight that is no one item's, sharing `Write`)
- Test: `tests/Dimenship.Core.Tests/Presentation/RecipeLossTests.cs`

**Interfaces:**
- Produces: `public static class RecipeLoss` with
  - `long? Of(SchematicDefinition recipe, ContentCatalog catalog)`: milli-kg lost a run, or null;
  - `string? EachRun(SchematicDefinition recipe, ContentCatalog catalog)`: the inspector's line, or null;
  - `string? Total(IEnumerable<PlannedJob> jobs, ContentCatalog catalog)`: the MAKE form's line, or null when nothing
    is lost.

- [ ] **Step 1: Write the failing tests**, on `Shipped.Catalog`:
  - `EveryShippedReactorRecipe_LosesItsInputsLessItsOutput`: `separate_basic` 200_000, `separate_technical` 248_750,
    `synthesize_basic` 80_000, `recycle_scrap` 8_000.
  - `ARecipeWithACountedItem_LosesNothingItCanSay`: `press_components` and `assemble_bulkheads` are null.
  - `ARecipeWithNoInputs_LosesNothing`: `extract_hydrogen` is null.
  - `ARecipeWhoseOutputWeighsWhatItsInputsDo_LosesNothing`: a hand-made 50 kg Matter Mix → 50 kg Basic Metals is null.
  - `EachRun_NamesTheInputsTheOutputAndTheLoss`: `separate_basic` reads
    `EACH RUN 250 kg MATTER MIX → 50 kg · 200 kg LOST`; `press_components` is null.
  - `Total_IsTheRunsTimesTheLoss_OfTheJobsThatLoseAnything`: 5 runs of `separate_basic` beside 2 of `press_components`
    read `1,000 kg LOST`; jobs of `press_components` alone are null.
  - `ALossThatIsNotWholeKilograms_KeepsEveryDigit_SoTheLineAddsUp`: `separate_technical` reads
    `EACH RUN 250 kg MATTER MIX → 1.25 kg · 248.75 kg LOST`; `Kilograms(500)` is `0.5 kg`, `Kilograms(1_200_400)` is `1,200.4 kg`.
- [ ] **Step 2: Run them and see them fail**: `dotnet test tests/Dimenship.Core.Tests --filter RecipeLossTests` fails
  to compile.
- [ ] **Step 3: Implement** `RecipeLoss` and `ItemQuantity.Kilograms`; the doc comment says why counted items are
  left out (a piece's authored weight is not a claim about where the metal went) and why nothing is stored.
- [ ] **Step 4: Run them and see them pass.**
- [ ] **Step 5: Commit** `feat: a recipe that turns kilograms into fewer kilograms says what it loses`.

### Task 2: the inspector's line and the MAKE form's total

**Files:**
- Modify: `dimenship/scripts/ui/panels/RoomControls.cs` (a row under JOB with no name, its reading
  `RecipeLoss.EachRun` of `executor.Room.Recipe`, hidden when null)
- Modify: `dimenship/scripts/ui/panels/MakeControls.cs` (`Takes` yields `(null, RecipeLoss.Total(plan.Jobs, …),
  ShellPalette.TextDim)` after the shortages, when not null)
- Modify: `dimenship/scripts/ui/CLAUDE.md` (the room's rows and the MAKE form's TAKES name the new lines)

**Interfaces:**
- Consumes: `RecipeLoss.EachRun`, `RecipeLoss.Total` (Task 1).

- [ ] **Step 1: Add the two lines.**
- [ ] **Step 2: Build**: `dotnet build DimenshipGame.sln` with 0 errors.
- [ ] **Step 3: Run the four suites** with `--filter "TestCategory!=Slow"`: all pass.
- [ ] **Step 4: Commit** `feat: a reactor's inspector and the make form say what its runs lose`.
