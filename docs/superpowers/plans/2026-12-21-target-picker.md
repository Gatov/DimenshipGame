# A Bot Picks Its Target by Kind, Filters and Sort Keys — Implementation Plan

Status: Built

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace `target = nearest|farthest rock [with locks …]` with one picker, `target = <kind>` with `where` and `sort by` stages, whose kinds and properties come from content.

**Architecture:** Kinds live in a new catalog file. A pure `TargetPicker` filters and orders candidates; `SiteRun` builds the candidates for a rock field and asks it. Stages are `RuleStep`s held in a `stages` list under `SetTarget`, so `ProgramPath`, the editor's insert/move/remove and the canvas's nested drawing reuse what an `IF` body already has.

**Tech Stack:** C# / .NET 8, NUnit 4.5.1, Godot 4.7.1 (C#) for the canvas only.

**Spec:** `docs/superpowers/specs/2026-12-21-target-picker-design.md`

## Why

The owner approved the spec on 2026-12-21. Combat focus fire, scavenging and a leader's broadcast need a picker that is not mining-shaped; only the mining slice is built now.

## Global Constraints

- No `float` or `double` in `Dimenship.Core` (`CoreAssemblyTests`). Property values are `long` or a tag id `string`.
- A number property in a kernel unit of milli (`kg`, `m`) holds milli-units; `count` holds plain counts. JSON `amount` is in those kernel units.
- Enums appended, never inserted. `SortOrder` is new: `Low`, `High`. `SlotUse` is never saved, so its three target members are removed.
- `WorldSave.CurrentVersion` goes 10 → 11; a version 10 save is refused with the existing wording.
- Engine-derived properties: `distance` (unit `m`), `locks` (unit `count`, 0 to `ProgramCheck.MostLocks` 8). `broadcast` is not built.
- `ProgramCheck.MostStages` = 6. `where` stages before `sort` stages. A tag compares only with `=` / `!=` and is never sorted.
- The engine's last tiebreak is the candidate's number (rock 1 before rock 2).
- The run report's `NO ROCK MATCHED ITS TARGET` wording stays: `rock` is the only field kind (spec Decision 2's generalisation waits for a second kind).
- Tests: names read as sentences with underscores; run `--filter "TestCategory!=Slow"` only; no full replay set, export or rehearsal unless the owner says so.
- Commits: on `master`, `feat:`/`test:`/`docs:` + lowercase behaviour sentence, prose body, the session's attribution lines.
- XML doc comments say why and name the failure they prevent; match the surrounding register.

## Review Focus

1. **A program written before this build** (a v10 save, or `"target": "nearest"` in a file) is refused by path, never half-read. Pinned in Task 3.
2. **A bot told to target a kind its item does not list** is refused by `ProgramCheck` at the loader, the save and APPLY alike. Pinned in Task 3.
3. **Equal sort keys** pick the lower-numbered candidate whatever order the candidates arrive in. Pinned in Task 2.
4. **A draft edited and edited back** reads unchanged (APPLY disabled) although `SetTarget` holds a list. Pinned in Task 4.
5. **A stage dragged into a rule's body, or a step dragged into `stages`, or a `where` dropped under a `sort`** is refused before the drop. Pinned in Task 4.

---

### Task 1: Target kinds are content

**Files:**
- Modify: `src/Dimenship.Core/Simulation/Ids.cs` (add `TargetKindId`)
- Create: `src/Dimenship.Core/Content/TargetKinds.cs`
- Modify: `src/Dimenship.Core/Content/Archetypes.cs` (`ItemDefinition.Targets`, `RockField.Kind`)
- Modify: `src/Dimenship.Core/Content/ContentCatalog.cs`, `Content/Json/ContentFiles.cs`, `Content/Json/ContentJsonContext.cs`, `Content/JsonContentSource.cs`
- Create: `dimenship/content/catalog/targets.json`; Modify: `dimenship/content/manifest.json`, `catalog/items.json`, `catalog/strata.json`
- Modify: `tests/Dimenship.Core.Tests/Content/ContentTree.cs`, `tests/Dimenship.Core.Tests/WorldBuilder.cs`
- Test: `tests/Dimenship.Core.Tests/Content/TargetKindLoaderTests.cs`

**Interfaces:**
- Produces:
  - `public readonly record struct TargetKindId(string Value)` with `ToString()`.
  - `public enum PropertyType { Number, Tag }`
  - `public sealed record TargetProperty(string Id, string Label, PropertyType Type, string? Unit, IReadOnlyList<string> Values)` with `bool Milli => Unit is "kg" or "m"`.
  - `public sealed record TargetKind(TargetKindId Id, string Label, IReadOnlyList<TargetProperty> Properties)` with `TargetProperty? Property(string id)` that answers the kind's own, then `TargetProperties.Derived`.
  - `public static class TargetProperties { Distance, Locks; IReadOnlyList<TargetProperty> Derived }` (`distance`/`m`, `locks`/`count`).
  - `ItemDefinition(..., long? Speed = null, IReadOnlyList<TargetKindId>? Targets = null)`.
  - `RockField(TargetKindId Kind, IReadOnlyList<Rock> Rocks, long CutTicks, long UnloadTicks, long WorkLimit)`.
  - `ContentCatalog.TargetKinds { get; init; }` (empty by default) and `TargetKind? TargetKind(TargetKindId id)`.
  - `Rock.Number(string property)`: `long?`, `Load` for `"load"`, else null (the field's format word, as `"load"` is in `strata.json`).
  - `WorldBuilder.TargetKind(TargetKind kind)` and `Item(..., IReadOnlyList<TargetKindId>? targets = null)`.

- [ ] **Step 1: Write the failing loader tests** in `TargetKindLoaderTests` against `ContentTree` (copy the tree, break one thing):
  - `TheShippedCatalog_DeclaresRock_WithLoad`: `Shipped.Catalog.TargetKind(new("rock"))!.Properties.Select(p => p.Id)` is `["load"]`, `load` is `Number`, unit `kg`.
  - `TheExtractionBot_TargetsRock`: `Shipped.Catalog.Item(new("extraction_bot"))!.Targets` is `[rock]`.
  - `TheRift_IsAFieldOfRock`: the Shallow Rift's `Field!.Kind` is `rock`.
  - Refusals, each by path: a kind declaring `distance` or `locks` (`targetKinds[0].properties[0].id`); a number property with no `unit` or a unit outside `kg`, `m`, `count`; a tag with no `values` or with a `unit`; `targets` on an item that is no bot (`items[i].targets`); `targets` naming an unknown kind; a field with no `kind` or an unknown one (`strata[i].field.kind`); a field kind declaring a property other than `load` (field rocks carry only `load`); a field site whose `requires` bot does not list the field's kind.
- [ ] **Step 2: Run** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~TargetKindLoaderTests"` — expect compile failure.
- [ ] **Step 3: Implement** the types, the `TargetKindsFile`/`TargetKindDto`/`TargetPropertyDto` DTOs (`[JsonUnmappedMemberHandling(Disallow)]`, every field nullable), `ItemDto.Targets`, `RockFieldDto.Kind`, `"targets.json"` in `RequiredCatalogFiles` and the manifest, `LinkTargetKinds` run before `LinkItems`, and the checks above. Ship:

  ```json
  { "notes": "…", "targetKinds": [
      { "id": "rock", "label": "Rock", "properties": [ { "id": "load", "label": "load", "type": "number", "unit": "kg" } ] } ] }
  ```

  `extraction_bot` gains `"targets": ["rock"]`; the Rift's field gains `"kind": "rock"`. Notes in each file say what the new words mean. `ContentTree` gains the file and the bot/field words; `WorldBuilder` registers a `rock` kind with `load` by default so existing field tests build.
- [ ] **Step 4: Run** `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow"` — all pass.
- [ ] **Step 5: Commit** `feat: the kinds of thing a bot can target are declared in content`.

---

### Task 2: A pure picker filters, then orders, then takes the first

**Files:**
- Create: `src/Dimenship.Core/Programs/TargetStages.cs`, `src/Dimenship.Core/Programs/TargetPicker.cs`
- Modify: `src/Dimenship.Core/Programs/ProgramCheck.cs` (`RuleOf`: a `TargetStage` belongs in `RuleKind.Target`)
- Test: `tests/Dimenship.Core.Tests/Programs/TargetPickerTests.cs`

**Interfaces:**
- Produces:
  - `public abstract record TargetStage : RuleStep;`
  - `public sealed record WhereNumber(string Property, Comparison Compare, long Amount) : TargetStage;`
  - `public sealed record WhereTag(string Property, Comparison Compare, string Value) : TargetStage;`
  - `public sealed record SortBy(string Property, SortOrder Order) : TargetStage;`
  - `public enum SortOrder { Low, High }`
  - `public sealed record TargetCandidate(int Number, IReadOnlyDictionary<string, long> Numbers, IReadOnlyDictionary<string, string> Tags);`
  - `public static class TargetPicker { public static int? Pick(IReadOnlyList<TargetStage> stages, IReadOnlyList<TargetCandidate> candidates); }`

- [ ] **Step 1: Write the failing tests**:
  - `NoStages_TakesTheLowestNumber`.
  - `SortLowFirst_TakesTheLeast`, `SortHighFirst_TakesTheMost`.
  - `ALaterSort_OnlyBreaksTheTiesOfTheOneAbove`: locks low then distance low over `{1: locks 1, d 10}, {2: locks 0, d 50}, {3: locks 0, d 20}` → 3.
  - `EqualKeys_TakeTheLowerNumber_WhateverOrderTheyCameIn` (candidates given as 3, 1, 2 with equal keys → 1).
  - `WhereNumber_KeepsOnlyThoseThatCompareTrue`, using `RuleRunner.Compares`.
  - `WhereTag_EqualAndNotEqual` on a `role` tag (`repair`, `cannon`).
  - `NothingLeft_IsNull`, and an empty candidate list is null.
  - `ACandidateWithoutTheProperty_IsLeftOut` (a `where` or `sort` naming a property it lacks drops it, never throws).
- [ ] **Step 2: Run** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~TargetPickerTests"` — compile failure.
- [ ] **Step 3: Implement.** Filter by every `where`; order with `OrderBy`/`ThenBy` over the sorts in list order, then by `Number`; first or null. No LINQ-to-float.
- [ ] **Step 4: Run** the filter above, then the non-Slow Core suite — pass.
- [ ] **Step 5: Commit** `feat: a bot's target is the first thing left after its filters and sort keys`.

---

### Task 3: A program's TARGET action is a kind and its stages

**Files:**
- Modify: `src/Dimenship.Core/Programs/FacilityProgram.cs` (`SetTarget`; delete `RockSelector`, `LocksFilter`)
- Modify: `src/Dimenship.Core/Programs/ProgramPath.cs`, `ProgramCheck.cs`, `RuleText.cs`
- Modify: `src/Dimenship.Core/Content/Json/ProgramJson.cs`, `Content/JsonContentSource.cs` (pass kinds to the check)
- Modify: `src/Dimenship.Core/Content/SiteRun.cs` (`Choose`)
- Modify: `src/Dimenship.Core/Simulation/SimulationEngine.Programs.cs`, `State/Save/WorldSave.cs` (`CurrentVersion = 11`; pass kinds to the check)
- Modify: `dimenship/content/catalog/programs.json` (`nearest_rock`, notes)
- Modify (compile only, behaviour in Tasks 4 and 6): `src/Dimenship.ShellModel/Programs/ProgramBlocks.cs`, `ProgramEditor.cs`, `Demo/PublisherDemo.cs`, `Demo/DemoPlaythrough.cs`
- Modify fixtures: `tests/Dimenship.Core.Tests/Programs/FacilityProgramTests.cs` (`SpecPrograms.NearestRock`), `Content/SiteRunTests.cs`, `Simulation/FieldVessel.cs`, `Programs/BotProgramTests.cs`, `Content/ProgramLoaderTests.cs`, `tests/Dimenship.ShellModel.Tests/{ProgramBlocksTests,ProgramScreenTests,PublisherDemoTests,Runs}.cs`, and any test asserting save version 10
- Test: `tests/Dimenship.Core.Tests/Programs/TargetStepTests.cs`

**Interfaces:**
- Consumes: Task 1's kinds, Task 2's stages and `TargetPicker.Pick`.
- Produces:
  - `public sealed record SetTarget(TargetKindId Kind, IReadOnlyList<TargetStage> Stages) : RuleStep`, with `Equals`/`GetHashCode` comparing `Stages` by sequence.
  - `ProgramPath.Stages = "stages"`; `Steps`, `WithBody`, `All`, `Any` reach a target's stages (`rules[1].body[0].then[0].stages[1]`). `WithBody` on a stages list takes `RuleStep`s that must all be `TargetStage` (throws otherwise).
  - `ProgramCheck.Faults(ProgramFor type, IReadOnlyList<ProgramRule> rules, IReadOnlyList<ItemDefinition> items, IReadOnlyList<SchematicDefinition> recipes, IReadOnlyList<TargetKind> kinds)`; `ProgramCheck.MostStages = 6`.
  - `RuleText.Words(TargetStage stage, TargetKind? kind)`; target text `target = rock`, stage lines indented one level under it.

Translation for every old test fixture, behaviour-preserving: `nearest` → `SortBy("distance", Low)`; `farthest` → `SortBy("distance", High)`; `with locks c n` → `WhereNumber("locks", c, n)` before that sort. Expected runs, ticks and reports do not change.

- [ ] **Step 1: Write the failing tests** in `TargetStepTests` (shipped catalog unless said):
  - `NearestRock_ReadsAsTheSpecWritesIt`: `RuleText.Lines` of the shipped `nearest_rock` ends `"  target = rock"`, `"    sort by distance low first"`.
  - `AWhere_PrintsInThePropertysUnit`: `where load > 1,000 kg`, `where locks < 1`, `where distance <= 50 m`.
  - `TheJson_RoundTrips` for a target with a `where` and two sorts, the shape of spec Decision 5.
  - Refused by `ProgramCheck`, each at its path and field: an unknown kind (`.target`); a kind the bot's item does not list; a property neither the kind's nor derived; a tag compared with `<`; a sort on a tag; a tag value the property does not list; a `where` after a `sort`; a 7th stage; a stage outside a target's stages; a non-stage inside them; `locks` outside 0..8; a milli amount not in whole units or above `MostAmount`.
  - `TheOldForm_IsRefused`: the JSON `{ "target": "nearest", "compare": "<", "locks": 1 }` fails to load (unknown member `locks`), and `{ "target": "nearest" }` is refused as no kind of target.
  - `ASaveOfVersion10_IsRefused` with the existing wording, now naming version 11.
  - In `SiteRunTests`: `SortByLocks_ThenDistance_SpreadsTwoBots_AsTheLocksFilterDid` (86 ticks of work, no wait note); `ThreeBots_OnTheSort_TheThirdWaitsAtATakenRock_RatherThanIdling` on a two-rock field; `SortByLocksHighFirst_SendsTwoBotsToOneRock`; `ATargetOfAnotherKind_MatchesNoRock` (report `NO ROCK MATCHED`).
- [ ] **Step 2: Run** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~TargetStepTests|FullyQualifiedName~SiteRunTests"` — compile failure.
- [ ] **Step 3: Implement the kernel side.** `ProgramJson`: `target` and `stages` on a target; a stage is a step with exactly one verb `where` (with `compare` and `amount`, or `compare` and `tag`) or `sort` (with `order`: `low`/`high`); `RuleStepDto` loses `Locks` and gains `Stages`, `Where`, `Sort`, `Order`, `Tag`; absent `stages` reads as empty, and `stages` is always written. `SiteRun.Choose`: no candidates when `target.Kind != _field.Kind`; otherwise each `Targetable` rock `k` is `TargetCandidate(k, { distance: |Position(k) − Position(bot.At)|, locks: other bots targeting k, load: rock.Load }, {})`, and `TargetPicker.Pick(target.Stages, …)`. Drop the comment's `farthest` example in favour of `sort by distance high first`. `programs.json`: `nearest_rock`'s target is `{ "target": "rock", "stages": [ { "sort": "distance", "order": "low" } ] }`.
- [ ] **Step 4: Keep ShellModel compiling with today's behaviour.** `ProgramBlocks`: the bot's TARGET block drops `new SetTarget(<first kind the bot targets>, [SortBy("distance", Low)])`; `Uses(SetTarget)` is `[SlotUse.Kind]` (append `Kind`; remove `Rock`, `Filter`, `Locks`); `ProgramEditor.Faults` passes `catalog.TargetKinds`, and `Own` maps a `SetTarget` to its `Kind` (its stages are listed by their own paths). `PublisherDemo.SkipsTakenRocks` and `DemoPlaythrough` use the translation above (Task 6 rewrites the lesson).
- [ ] **Step 5: Run** `dotnet build DimenshipGame.sln` (the Godot project may be skipped if its SDK is absent), then `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"` — pass.
- [ ] **Step 6: Re-record the demo checkpoints**, since the save version moved: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`; then the non-Slow ShellModel suite again.
- [ ] **Step 7: Commit** `feat: a bot's program names a kind of target and the stages that pick one` (checkpoints in the same commit).

---

### Task 4: The editor composes a target's stages

**Files:**
- Modify: `src/Dimenship.ShellModel/Programs/ProgramBlocks.cs`, `ProgramEditor.cs`
- Test: `tests/Dimenship.ShellModel.Tests/ProgramBlocksTests.cs`, `tests/Dimenship.ShellModel.Tests/ProgramEditorStagesTests.cs`

**Interfaces:**
- Consumes: Task 3's `SetTarget`, `ProgramPath.Stages`, `ProgramCheck.MostStages`.
- Produces:
  - `SlotUse` appended: `Property`, `Order`, `Tag` (after Task 3's `Kind`).
  - `ProgramBlocks.Keyword`: `WHERE` for a `WhereNumber`/`WhereTag`, `SORT BY` for a `SortBy`.
  - `ProgramBlocks.Within(IReadOnlyList<ProgramRule> rules, string stagePath, ContentCatalog catalog)`: the `TargetKind` of the target owning a stage, or null.
  - `ProgramBlocks.Slots(RuleStep step, ProgramFor program, WorldSnapshot snapshot, ContentCatalog catalog, TargetKind? within = null)` and `ProgramBlocks.With(RuleStep step, int slot, string? value, long number, TargetKind? within = null)`.
  - `ProgramEditor.SetKind(string targetPath, TargetKindId kind, ContentCatalog catalog)`.

Slots: a target is `[Kind]` (options: the bot item's `Targets`, labels lower-cased). A `WhereNumber` is `[Property, Comparison, Amount]` (properties: `distance`, `locks`, then the kind's; the box in whole units for a milli property, `0..MostLocks` for `locks`). A `WhereTag` is `[Property, Comparison (= and != only), Tag]`. A `SortBy` is `[Property (numbers only), Order]` with options `low first` / `high first`. Changing a `where`'s property to a tag makes a `WhereTag(property, Equal, first value)`; to a number makes `WhereNumber(property, LessThan, 0)`.

- [ ] **Step 1: Write the failing tests**:
  - `ABotIsOffered_Where_AndSortBy`: `ProgramBlocks.For(ProgramFor.OfBot(ExtractionBot), …)` holds a `WHERE` block (`WhereNumber("locks", LessThan, 1)`) and a `SORT BY` block (`SortBy("locks", Low)`), both `RuleKind.Target`; every offered block passes `ProgramCheck.Faults` inside a target.
  - `AStage_GoesOnlyIntoAStagesList`: `CanInsert` is false for a `SortBy` into a TARGET body and for a `ReturnToCraft` into `…stages`; true for a `SortBy` into `…stages`.
  - `AWhere_IsRefusedUnderASort`, and `ASeventhStage_IsRefused`.
  - `MovingAStage_WithinItsList_ChangesTheOrder` (a sort moved above another); a stage cannot be moved into a body.
  - `EditedAndEditedBack_ReadsUnchanged` (`Changed` false after change and undo of a stage's property).
  - `AWhere_SwitchedToATagProperty_BecomesAWhereTag` on a `WorldBuilder` catalog with a `scrap_pile` kind carrying a `size` tag (`small`, `large`).
  - `SetKind_DropsStagesTheNewKindCannotHold_AndUndoPutsThemBack` on the same test catalog.
  - `DistanceAndLocks_AreOfferedForEveryKind`.
- [ ] **Step 2: Run** `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~ProgramBlocksTests|FullyQualifiedName~ProgramEditorStagesTests"` — failures.
- [ ] **Step 3: Implement.** `CanInsert`/`CanMove` add: the list is `stages` exactly when the step is a `TargetStage`; the list after the change keeps wheres before sorts and at most `MostStages`. `SetKind` is one `Edit`.
- [ ] **Step 4: Run** the non-Slow ShellModel suite — pass.
- [ ] **Step 5: Commit** `feat: a target's where and sort stages are dropped, reordered and set on the Programs screen`.

---

### Task 5: The canvas draws a target's stages under it

**Files:**
- Modify: `dimenship/scripts/ui/focus/programs/FacilityCanvas.cs` (and `FacilityPalette.cs` only if the new blocks need a `BlockKind`)
- Modify: `dimenship/scripts/ui/focus/programs/CLAUDE.md`

**Interfaces:**
- Consumes: Task 4's `Within`, `Slots`/`With` with `within`, `CanInsert`/`CanMove`.

- [ ] **Step 1: Implement.** In `EmitAction`, after a `SetTarget`'s row, `EmitBody(ProgramPath.List(path, ProgramPath.Stages), guides.Append(BlockView.Fill(BlockKind.Action)).ToList())`, so a stage row drags, drops, selects and shows REMOVE as any step does and an empty list shows its strip. Every `ProgramBlocks.Slots`/`With` call passes `ProgramBlocks.Within(_drawn!, path, catalog)`. The palette shows WHERE and SORT BY from `ProgramBlocks.For` unchanged.
- [ ] **Step 2: Build** `dotnet build dimenship/Dimenship.csproj` — succeeds with no new warnings.
- [ ] **Step 3: Hand check by the owner** (no harness reaches the canvas): open Programs, pick Extraction Bot, change a block to make a copy, drag SORT BY into the target above `distance`, set it to `locks`, APPLY; a stage dragged onto the RETURN rule shows no landing.
- [ ] **Step 4: Note** in the programs `CLAUDE.md` where a stage drops and that stages are drawn as a target's own list.
- [ ] **Step 5: Commit** `feat: the Programs canvas draws a target's stages as its own list`.

---

### Task 6: The campaign lesson teaches the sort

**Files:**
- Modify: `docs/design/story.md` (the lesson's step, first)
- Modify: `src/Dimenship.ShellModel/Demo/PublisherDemo.cs`, `Demo/DemoPlaythrough.cs`
- Test: `tests/Dimenship.ShellModel.Tests/PublisherDemoTests.cs`

**Interfaces:**
- Consumes: Task 4's `ProgramEditor.Insert` on a stages path.

- [ ] **Step 1: Write the story words** into `docs/design/story.md`: step `It prefers a rock nobody has taken`, hint `Drag SORT BY into the target above distance, set it to locks, low first, then press APPLY.`
- [ ] **Step 2: Write the failing tests**: the beat's objectives and hints equal the story's words; `PrefersFreeRocks` is true for a target whose first sort is `locks` low first, true for a `WhereNumber("locks")` true at 0 and false at 1..8, false for `nearest_rock` and for `locks` high first; the campaign playthrough (`DemoPlaythrough.Run(campaign: true)`) ticks the step.
- [ ] **Step 3: Run** `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~PublisherDemoTests"` — failures.
- [ ] **Step 4: Implement.** Rename `SkipsTakenRocks` to `PrefersFreeRocks` with the rule above; `DemoPlaythrough` inserts `SortBy("locks", SortOrder.Low)` at index 0 of the target's stages through `ProgramScreen.Edit`, so a press the screen refuses fails the run.
- [ ] **Step 5: Run** the non-Slow ShellModel suite — pass.
- [ ] **Step 6: Commit** `feat: the campaign teaches the miners to prefer a rock nobody has taken`.

---

### Task 7: The documents describe the picker

**Files:**
- Modify: `docs/design/game-design.md` (§5.8 glossary: Target gains kind, where, sort by)
- Modify: `docs/superpowers/specs/2026-12-20-mining-bot-programs-design.md` (a note at Decision 2)
- Modify: `docs/superpowers/specs/2026-12-21-target-picker-design.md` (Status: Built, with this plan's path)
- Modify: `src/Dimenship.Core/CLAUDE.md` (the picker, `SetTarget`, save version 11), `dimenship/content/CLAUDE.md` (target kinds, a bot's `targets`, a field's `kind`), `src/Dimenship.ShellModel/CLAUDE.md` (the bot's blocks and stages), `CLAUDE.md` (saves are version 11)
- Modify: this plan's `Status:` to Built

- [ ] **Step 1: Edit** each file; replace every mention of `nearest|farthest rock` and `with locks` with the new form.
- [ ] **Step 2: Check** `grep -rn "RockSelector\|LocksFilter\|farthest rock\|with locks" src tools tests dimenship docs/superpowers/specs/2026-12-21-target-picker-design.md CLAUDE.md` finds nothing but history in older specs.
- [ ] **Step 3: Commit** `docs: the documents describe a target as a kind, filters and sort keys`.
