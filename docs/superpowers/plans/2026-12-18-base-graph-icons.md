# Base Graph Icons Implementation Plan

Status: Draft

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Base graph cards say what a facility is doing and what it makes, lacks and holds with a stage icon and item icons instead of words that get cut, and the inspector shows the same icons beside their words.

**Architecture:** Godot shell only. One table, `StageIcons`, maps every stage a card or the inspector shows to an icon; the cards and the inspector both read it. The factory card reads the snapshot's public `RoomState` (`Wait`, `Missing`, `PendingScrap`) for its headline and the schematic's inputs and output for a recipe in icons. Nothing in `Dimenship.Core`, `Dimenship.Shell`, `Dimenship.ShellModel` or content changes.

**Tech Stack:** Godot 4.7.1 .NET, C#, .NET 8, flat SVG icons tinted by `IconSlot`.

**Spec:** `docs/superpowers/specs/2026-12-18-base-graph-icons-design.md`. Read it with this plan. The warning mark is issue #94 and is not built here.

## Why

During play the factory card's headline carries the room's whole wait sentence at body size and its setup line a recipe in words, and the wide Resource Storage card cuts item names. The ellipsis hides exactly the words the player needs. The owner's fix is icons on the graph and icons with words in the inspector, so the player learns the icons where there is room to explain them.

## Global Constraints

- No change under `src/`, `tools/`, `tests/` or `dimenship/content/`. The four suites must pass unchanged.
- No colour literal: every tint comes from `ShellPalette`; no SVG carries a colour of its own (`fill`/`stroke` are `currentColor` or white, as the existing `status/*.svg` are).
- Icons go through `IconSlot` and nothing else. A missing file is an empty slot plus a warning, so a misspelt icon name fails silently: names must match the files exactly.
- No tooltip carries a live reading (count, amount, ticks): Godot does not redraw a tooltip already showing (`Conditions.Explain`'s doc comment). A storage card's tooltip lists names only.
- The inspector's side zone is a fixed width (`ShellRoot.InspectorWidth`, 320): nothing added there may ask for width.
- `status/alert` is reserved for issue #94 and is not used.
- Doc comments explain why and name the failure they prevent (root `CLAUDE.md`, Code conventions).
- Commit straight to `master` (the owner's rule for this prototype). `dimenship/scripts/ui/ShellRoot.cs` and `dimenship/scripts/ui/demo/CLAUDE.md` carry the owner's uncommitted work: never stage them.
- New `.cs` and `.svg` files get their Godot sidecars (`.uid`, `.import`) from the editor, committed beside them.

## Review Focus

There is no test project for the Godot layer, and the owner chose one play of the game as this change's check. Each line below is checked in Task 6's play or, where a play cannot reach it, by reading the code.

1. **Bulkhead's two inputs** (`[basic metals] [components] → [bulkhead]`): the recipe row must fit a card at the resting zoom without cutting the output icon. Read on Factory Beta building bulkheads.
2. **First setup ever**, a changeover with `Setup` null and `SwitchingTo` set: the row shows the next recipe alone, never `UNCONFIGURED »`. Read in a new Free play's first order.
3. **A facility that is no room** (the extractor, a pad) has `Room == null`: it takes its icon from its standing, and the pad's craft-away readings stay `status/active`.
4. **Clearing scrap**: `PendingScrap > 0` with `Wait` `GoodsLeaving` reads `[outgoing] [scrap] {amount}`, not plain goods leaving. Reached by cancelling an order mid-run in a factory.
5. **An unbuilt card dims its new icons too**: the stage icon and recipe icons sit inside what `NodeCard.SetBuilt` modulates, so an unbuilt slot's icons are not drawn at full strength beside dimmed text.

---

### Task 1: The four new icons

**Files:**
- Create: `dimenship/assets/icons/status/incoming.svg`, `outgoing.svg`, `commissioning.svg`
- Create: `dimenship/assets/icons/item/scrap.svg`
- Create: each one's `.import` sidecar, from the editor

**Interfaces:**
- Produces: icon names `status/incoming`, `status/outgoing`, `status/commissioning`, `item/scrap` (the item's catalog id is `scrap`).

- [ ] **Step 1: Make the four SVGs** with the `svg-icon-maker` skill, matching the existing `status/*.svg` and `item/*.svg` in viewBox, stroke weight and single-colour style (open two siblings first and copy their root element). Meanings: incoming is goods arriving (an arrow into a tray), outgoing is goods leaving (an arrow out of a tray), commissioning is a slot being brought online (a wrench or a plug), scrap is broken pieces.
- [ ] **Step 2: Import them.** Open the project in the Godot editor (or run it headless with `--import`). Expected: four `.svg.import` files appear, each with `svg/scale=2.0` like `status/active.svg.import`; no import error in the output.
- [ ] **Step 3: Commit**

```bash
git add dimenship/assets/icons/status/incoming.svg* dimenship/assets/icons/status/outgoing.svg* dimenship/assets/icons/status/commissioning.svg* dimenship/assets/icons/item/scrap.svg*
git commit -m "feat: the shell has icons for goods arriving, goods leaving, commissioning and scrap"
```

### Task 2: One table of stage icons

**Files:**
- Create: `dimenship/scripts/ui/StageIcons.cs` (+ `.uid`)
- Modify: `dimenship/scripts/ui/Conditions.cs` (the `Glyph` member of `Standing`'s tuple becomes a `StageIcon`)
- Modify: `dimenship/scripts/ui/panels/FacilityInspectorPanel.cs:419-420` (the one other reader of that tuple)

**Interfaces:**
- Consumes: Task 1's icon names.
- Produces, in namespace `Dimenship.Ui`:
  - `public readonly record struct StageIcon(string Domain, string Name)`
  - `public static class StageIcons` with
    - `StageIcon For(ExecutorCondition condition, MissionState? underWay, RoomState? room)`
    - `StageIcon? For(ConstructionPhase phase)` (null for `Unplanned`: that line is an instruction in words)
    - `StageIcon For(UtilizationCategory category)`
  - `Conditions.Standing(...)` returns `(string Text, Color Color, StageIcon Icon)`.

- [ ] **Step 1: Write `StageIcons`** with the spec's Decision 1 table. Precedence in `For(condition, underWay, room)`: a pad with a craft under way is `status/active`; then a room (`room` not null) by `room.Wait`, with `PendingScrap > 0` and `Wait == GoodsLeaving` as `status/outgoing`; then the standing. Rows:

| Input | Icon |
| :--- | :--- |
| `RoomWait.None`, `ExecutorStanding.Working`, `ConstructionPhase.ProducingUnit`, `UtilizationCategory.Working` | `status/active` |
| `RoomWait.NoOrders`, `Idle`, `Unbuilt`, `UtilizationCategory.Idle` | `status/idle` |
| `RoomWait.OrdersHeld`, standing `Held`, phase `Held`, category `Held` | `control/pause` |
| `RoomWait.ChangingOver`, `ChangingOver`, category `SwitchingOver` | `status/time` |
| `RoomWait.NoPower`, `Throttled`, category `Throttled` | `status/energy` |
| `RoomWait.StorageFull`, category `StorageFull` | `status/capacity` |
| standing `Blocked`, phase `Blocked` | `status/blocked` |
| `RoomWait.MissingMaterial`, standing `Waiting`, phase `Queued`, phase `Waiting`, category `MissingMaterial` | `status/queue` |
| `RoomWait.WaitingForDelivery`, phase `InTransit`, category `WaitingForDelivery` | `status/incoming` |
| `RoomWait.GoodsLeaving` | `status/outgoing` |
| phase `Complete` | `status/commissioning` |

  Every switch ends in a default arm (`status/idle`, or null for the phase) so a member appended later draws something rather than throwing out of a render, matching `ExecutorCard.Phase`'s defence.
- [ ] **Step 2: Change `Conditions.Standing`'s tuple** to carry `StageIcon` (`new("status", "queue")` and so on, same choices as today), and update `FacilityInspectorPanel`'s STATUS row to take `StageIcons.For(condition, underWay, executor.Room)` for its icon (`new IconRef(icon.Domain, icon.Name)`), so a room reads its finer wait icon there.
- [ ] **Step 3: Build.** Run: `dotnet build dimenship/Dimenship.csproj`. Expected: 0 errors. (`ExecutorCard` discards the third member, so it still compiles.)
- [ ] **Step 4: Commit** `feat: every stage a card or the inspector shows has one icon, read from one table`.

### Task 3: The factory card's headline is a stage icon and a reading

**Files:**
- Modify: `dimenship/scripts/ui/focus/NodeCard.cs` (`Header()` around line 545, `Status` at line 455)
- Modify: `dimenship/scripts/ui/focus/ExecutorCard.cs` (`Refresh`, the `Status` call at line 105)

**Interfaces:**
- Consumes: `StageIcons.For(condition, underWay, room)`, `StageIcon`.
- Produces: `protected void Status(string caption, string value, Color color, StageIcon? stage, ItemId? item = null)` on `NodeCard`. The existing three-argument `Status` stays and clears both slots, so `StorageCard` and `PowerCard` are untouched.

- [ ] **Step 1: Add two slots to the header's reading line**, before `_value`: a stage `IconSlot` and an item `IconSlot`, both `IconSlot.RowSize`, hidden while unset. The stage slot is tinted the reading's colour (`SetTint`), the item slot `ShellPalette.TextPrimary`. They live inside the node `SetBuilt` modulates (Review Focus 5).
- [ ] **Step 2: Word the headline in `ExecutorCard`** through a private `static (string Text, ItemId? Item) Headline(ExecutorCondition condition, RoomState? room, string standing)`. The icon says the rest, so the words are:

| Room reading | Text | Item |
| :--- | :--- | :--- |
| `MissingMaterial` | `Labels.ShortQuantity(missing.Item, missing.Quantity)` | `missing.Item` |
| `PendingScrap > 0` and `GoodsLeaving` | `Labels.ShortQuantity(scrap, room.PendingScrap)` | `snapshot.Scrap` (an `ItemId?`, the catalog's scrap item, never the literal id; with none, the plain `LEAVING` row) |
| `WaitingForDelivery` | `DELIVERY` | — |
| `GoodsLeaving` | `LEAVING` | — |
| any other wait, and every non-room | the standing's text as today (`NO ORDERS`, `STORAGE FULL`, `Changeover · 42T`, `Production`…) | — |

  These words are the starting point; Task 6 trims any that still cut at the resting zoom.
- [ ] **Step 3: Build** (`dotnet build dimenship/Dimenship.csproj`, 0 errors) and **commit** `feat: a factory card's headline is its stage icon and what it lacks, in place of the wait sentence`. The tooltip is unchanged: `Conditions.Explain` already carries the whole sentence.

### Task 4: The setup line is a recipe in icons, the phase line an icon and a word

**Files:**
- Create: `dimenship/scripts/ui/focus/RecipeRow.cs` (+ `.uid`)
- Modify: `dimenship/scripts/ui/focus/NodeCard.cs` (`IconRow` gains a `Set` overload)
- Modify: `dimenship/scripts/ui/focus/ExecutorCard.cs` (`BuildBody`, the `_detail` block in `Refresh`, `Preparing`; `Spaced` is deleted)

**Interfaces:**
- Consumes: `StageIcons.For(ConstructionPhase)`, `ShellContent.Catalog.Schematics`.
- Produces:
  - `public sealed partial class RecipeRow : HBoxContainer` with `void Set(SchematicId? current, SchematicId? next)`: the inputs' `item` icons in declaration order, `→`, the output's icon; with `next` set, ` » ` and the next recipe the same way; with `current` null and `next` set, the next recipe alone (Review Focus 2); both null, the word `UNCONFIGURED`. Icons `IconSlot.RowSize` in `ShellPalette.TextDim`, slots reused across refreshes (no node churn per snapshot). `»` and not the spec's `⇒`: `»` is Latin-1 and certainly in IBM Plex, `⇒` may not be.
  - `IconRow.Set(StageIcon? icon, string text)`, so one row can show a status, control or item icon.

- [ ] **Step 1: Write `RecipeRow`** as above. Bulkhead's two inputs must fit (Review Focus 1); if they do not at the resting zoom, drop the arrow's spaces before anything else.
- [ ] **Step 2: Split the detail line in `ExecutorCard`.** `_detail` becomes an `IconRow` beside a `_recipe` `RecipeRow`; exactly one is visible.
  - Built, not a pad under way: `_recipe.Set(condition.Setup, condition.SwitchingTo)`. The `FACTORY ·` prefix goes, and `Spaced` with it.
  - Pad under way: `_detail.Set(null, "{SITE} · {PHASE}")` as today.
  - Preparing: `_detail.Set(new StageIcon("item", material.Value), "4/6")` where `material` is `snapshot.PreparationMaterial` (an `ItemId?`; with none, no icon), the numbers as `Preparing` computes them today.
  - Unbuilt, unplanned and buildable: `_detail.Set(null, "DOUBLE-CLICK TO BUILD")`.
  - Other unbuilt phases: `_detail.Set(StageIcons.For(progress.Phase), Phase(progress, snapshot))`, the words as today.
- [ ] **Step 3: Build** (0 errors) and **commit** `feat: a facility card shows its recipe in item icons and its construction phase with an icon`.

### Task 5: Storage cells are an icon over an amount

**Files:**
- Modify: `dimenship/scripts/ui/focus/StorageCard.cs` (`BuildBody` lines 66-103, `Refresh` lines 135-168)

**Interfaces:**
- Consumes: `IconSlot`, `Labels.ShortQuantity`, `LabelOf`.

- [ ] **Step 1: Wide card:** each cell's name row becomes a centred `IconSlot` (`RowSize`, `ShellPalette.TextDim`) over the amount label, which centres too. Empty cells clear both.
- [ ] **Step 2: Narrow card (the hangar's bots included):** each row is `Set(item.Id.Value, Labels.ShortQuantity(...))`, icon and amount, no name.
- [ ] **Step 3: Tooltip:** `TooltipText` lists the shown items' names in cell order, one per line, from `LabelOf`, and no amounts (Global Constraints). Set it only when the list changes.
- [ ] **Step 4: Build** (0 errors) and **commit** `feat: a storage card shows each item as its icon over its amount, its names in the tooltip`.

### Task 6: The inspector pairs the icons with their words, then the play

**Files:**
- Modify: `dimenship/scripts/ui/panels/FacilityInspectorPanel.cs:440` (SETUP)
- Modify: `dimenship/scripts/ui/panels/RoomControls.cs` (WAIT row line 86, `Refresh` lines 134-145, `Lines` line 216)
- Modify: `dimenship/scripts/ui/focus/CLAUDE.md`, `dimenship/scripts/ui/CLAUDE.md`

**Interfaces:**
- Consumes: `StageIcons.For(...)` (all three overloads), `StageIcon`.

- [ ] **Step 1: SETUP** carries the setup's output item icon (`new IconRef("item", output)`) beside the recipe in words; none when unconfigured.
- [ ] **Step 2: RoomControls.** The WAIT row gains a stage `IconSlot` before `_wait`, from `StageIcons.For(condition, null, room)`. `Lines` takes an optional `StageIcon?` per line and draws it in a `RowSize` slot before the name, reused like the labels: TIME rows take `StageIcons.For(t.Category)`, JOBS rows the job's output item (`("item", output)`), NO JOBS / NOT MEASURED YET none. Every slot keeps its width when empty, so the names stay aligned.
- [ ] **Step 3: Notes.** In `focus/CLAUDE.md`: the card's headline is a stage icon and its reading, the setup line a `RecipeRow`, the phase line an icon and a word, storage cells an icon over an amount with names in the tooltip, and the warning mark is #94. In `ui/CLAUDE.md`: `StageIcons` is the one table of stage icons, read by the cards and the inspector, and the inspector is where every icon appears with its words.
- [ ] **Step 4: Verify the build and the suites.**
  Run: `dotnet build dimenship/Dimenship.csproj` then `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"`. Expected: 0 errors; every suite passes, with the same counts as before this plan.
- [ ] **Step 5: One play.** Run the game. In **Unfinished vessel**, build a slot and watch its card through queued, producing, in transit and commissioning; then put a factory to work on an order and see working, waiting for delivery, a changeover and missing material. In **Free play**, order bulkheads (Review Focus 1, 2) and cancel one mid-run (Review Focus 4). Check: no card line ends in an ellipsis at the resting zoom (trim Task 3's words where one does); every icon is drawn (an empty slot means a misspelt name: read the Godot output for `Icon '…' is missing`); unbuilt cards' icons are dimmed (Review Focus 5); selecting each card shows the same icons with words in the inspector. Read `StageIcons` against the spec's table for the stages the play did not reach (no power, storage full, blocked).
- [ ] **Step 6: Commit** `feat: the inspector shows each stage and item icon beside its words`, then set this plan's `Status:` to Built and the spec's to Built in a `docs:` commit.
