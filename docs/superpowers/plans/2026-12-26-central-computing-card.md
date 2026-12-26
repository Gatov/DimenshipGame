# The Central Computing Card: Implementation Plan

Status: Draft
Spec: `docs/superpowers/specs/2026-12-26-central-computing-card-design.md` (approved by the owner, 2026-12-26). The plan
argues from it, and an executor reads both. The pictures it builds are `docs/art/central-computing/cards.png` and
`B-nameplate.png`.

> **For agentic workers:** the tasks are worked in order in one session (superpowers:executing-plans), since each uses
> the names the one before it made. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the shipped vessel shows a Central Computing card at column 3 of row 0, and selecting it shows a panel with
its two figures and one disabled button a service.

**Architecture:** the card's cell and figures are one optional entry of the scenario, read by the content loader and
carried on `Scenario` for the shell alone. A table and a report in `Dimenship.ShellModel` decide every word; a
`NodeCard` and an `InspectorSection` in the Godot project draw them. The engine, the state, the snapshot and the save
are not touched.

**Tech stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1.

## Why

The owner wants a home for the Simulation that issue #115 is designing, and later for research: "a facility (like
power) Central computing". It has to exist before the Simulation's screen has anywhere to be opened from, and it is
small enough to land first, with both services off.

## Global constraints

- `Dimenship.Core` holds no `float`, `double` or `decimal`, and names neither Godot nor `Dimenship.Shell`.
- Nothing in the engine, `WorldState`, `WorldSnapshot` or the save changes. The save version stays 17 and
  `manifest.json`'s `contentVersion` stays `0.3.0`, so the recorded checkpoints still load.
- No colour, size or face is named outside `ShellPalette` and `ShellTheme`.
- A decision is the shell model's and has a test; Godot code draws what it is handed.
- New public types carry the house's doc comments: what the thing is, what was rejected, what goes wrong otherwise.
- The words, exactly: `CENTRAL COMPUTING`, `VESSEL COMPUTER`, `COMPUTE`, `PFLOPS`, `POWER`, `MW`, `SERVICES`,
  `NOT INSTALLED`, `READY`, `SIMULATE`, `RESEARCH`, the tooltip `Not installed yet.`, and the three sentences of the
  spec's Decisions 5 and 6.
- The figures, exactly: `"compute": 64000`, `"powerDraw": 500`, at `"column": 3, "row": 0, "badge": "C"`.
- One Godot process at a time on this machine, in the background.

## Review focus

What the spec implies and a task's first tests would not exercise, most likely to bite first. Each has its test in the
task that owns the code.

1. **A scenario with no computer and a selection that names one** (a parked selection carried to another world): the
   panel shows `NO LONGER PRESENT` and does not throw. Task 2.
2. **A `computing` entry in a cell another card spans**, not only one another card stands in: refused, as any two cards
   in a cell are. Task 1.
3. **A `span` on the entry**: refused as an unknown field, so the card is always one cell and its rows always fit.
   Task 1.
4. **A figure with no whole units** (`"powerDraw": 500`): shown as `0.5`, never `0` and never `0.500`. Task 2.
5. **A service marked installed with no command behind it**: a live button that does nothing. A test holds that none is
   installed, and says the change that installs one edits it. Task 2.

---

### Task 1: A scenario may author the computer

**Files:**
- Modify: `src/Dimenship.Core/Content/Scenario.cs`, `src/Dimenship.Core/Content/Json/ContentFiles.cs`,
  `src/Dimenship.Core/Content/JsonContentSource.Vessel.cs`, `src/Dimenship.Core/Content/JsonContentSource.cs`
  (`VesselFields`), `src/Dimenship.Core/Presentation/BaseGraphLayout.cs`
- Modify: `dimenship/content/scenarios/default_vessel.json` (the entry, and a sentence in its `notes`),
  `dimenship/content/CLAUDE.md`
- Test: create `tests/Dimenship.Core.Tests/Content/ComputingLoaderTests.cs`; modify
  `tests/Dimenship.Core.Tests/Presentation/BaseGraphLayoutTests.cs` (`Placements` gains the computer's cell)

**Interfaces (produces):**

```csharp
// Scenario.cs
public sealed record ScenarioComputing(NodePlacement Placement, long Compute, long PowerDraw);
// on Scenario, an init property as Intro is:
public ScenarioComputing? Computing { get; init; }

// BaseGraphLayout.cs, an init property set by For(scenario):
public NodePlacement? Computing { get; init; }

// ContentFiles.cs, unmapped members disallowed as on every DTO:
public sealed record ComputingDto { int? Column; int? Row; string? Badge; long? Compute; long? PowerDraw; string? Notes; }
// on ScenarioFile:
public ComputingDto? Computing { get; init; }
```

- [ ] **Step 1: Write the failing tests** in `ComputingLoaderTests`, over `Shipped` for the first two and over
  `ContentTree.Valid()` with one edit each for the rest (insert the entry before `"sinks"` in `ContentTree.Scenario`):

  - `TheShippedVessel_HasItsComputer_BetweenTheCollectorAndPower`: `Shipped.DefaultVessel.Computing` equals
    `new ScenarioComputing(new NodePlacement(3, 0, "C"), 64000, 500)`.
  - `ACampaign_TakesItsBasesComputer`: the `campaign` scenario's `Computing` equals the default vessel's.
  - `AScenarioWithNoComputer_LoadsWithNone`: `ContentTree.Valid()` loads and its scenario's `Computing` is null.
  - `AComputerInATakenCell_IsRefused`: the entry at the valid tree's power cell (`"column": 2, "row": 0`) gives an error
    whose message contains `both sit at column 2, row 0`.
  - `AComputerUnderASpanningCard_IsRefused`: with a storage placement given a span that covers the entry's cell, the
    same error.
  - `AComputerWithoutAFigure_IsRefused` (cases `compute`, `powerDraw`): omitted, an error at `computing.compute` or
    `computing.powerDraw`.
  - `AFigureThatIsNotPositive_IsRefused` (cases `0`, `-1`, for each figure): an error at that field.
  - `ASpanOnTheComputer_IsRefused`: `"span": 2` in the entry is a load error (an unknown field).
  - `AComputerBesideBasedOn_IsRefused`: a based scenario that gives `computing` is refused naming `computing`.

- [ ] **Step 2: Run them and see them fail.** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~ComputingLoaderTests"`; expected: they do not compile (`ScenarioComputing` is not defined).

- [ ] **Step 3: Implement.** In `JsonContentSource.Vessel.cs`, a `Computing()` beside `Power()` that returns null for
  an absent entry, reads the placement through the existing `Placement` helper's rules (no span) and the two figures
  through `Positive`, and `CheckCells` occupies its cell under the name `computing`. `Link()` sets `Computing` on the
  scenario it returns. `VesselFields` gains `("computing", file.Computing is not null)`. `BaseGraphLayout.For` passes
  `scenario.Computing?.Placement`.

- [ ] **Step 4: Author it.** In `default_vessel.json`, after `"power"`:
  `"computing": { "column": 3, "row": 0, "badge": "C", "compute": 64000, "powerDraw": 500 },` and in the scenario's
  `notes` one sentence: the computer's figures are shown and not drawn from the vessel's energy, and are placeholders.
  `BaseGraphLayoutTests.Placements` appends `Layout.Computing` when it is not null, so the shipped grid's own tests
  (no two cards in a cell, every cell in the grid) cover it.

- [ ] **Step 5: Run the kernel's quick tests.** `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow&TestCategory!=Medium"`; expected: all pass.

- [ ] **Step 6: Note it** in `dimenship/content/CLAUDE.md`: one bullet on `computing` (optional, a vessel field, one
  cell, two positive figures the kernel never reads, pointing to the spec).

- [ ] **Step 7: Commit.** `feat: a scenario can say where the vessel's computer stands and what it is`

### Task 2: The shell model words the computer

**Files:**
- Modify: `src/Dimenship.Shell/GraphSelection.cs` (`GraphNodeKind.Computing`, appended)
- Create: `src/Dimenship.ShellModel/Computing/ComputingServices.cs`, `src/Dimenship.ShellModel/Computing/ComputingReport.cs`
- Modify: `src/Dimenship.ShellModel/Inspector/InspectorView.cs`, `src/Dimenship.ShellModel/Inspector/InspectorModel.cs`
- Modify: `tests/Dimenship.ShellModel.Tests/Dimenship.ShellModel.Tests.csproj` (copy `dimenship/assets/icons/**/*.svg`
  beside the binary under `assets/icons`)
- Test: create `tests/Dimenship.ShellModel.Tests/ComputingReportTests.cs`; add to `InspectorModelTests.cs`

**Interfaces:**
- Consumes: `Scenario.Computing` (Task 1).
- Produces:

```csharp
namespace Dimenship.ShellModel.Computing;

public sealed record ComputingService(string Label, StageIcon Icon, string Does, string Command, bool Installed)
{
    public string State { get; }      // "READY" or "NOT INSTALLED"
    public string CardLine { get; }   // "SIMULATION · NOT INSTALLED"
}

public static class ComputingServices
{
    public const string NodeId = "computing";                    // the card's selection id
    public static readonly StageIcon Icon = new("facility", "computing");
    public static IReadOnlyList<ComputingService> All { get; }   // Simulation, then Research
}

public sealed record ComputingReport(
    string Compute, string ComputeUnit, string Power, string PowerUnit, string Purpose,
    IReadOnlyList<ComputingService> Services)
{
    public static ComputingReport? For(Scenario scenario);       // null when the scenario has no computer
    public string CardCompute { get; }                           // "64 PFLOPS"
    public string CardPower { get; }                             // "POWER 0.5 MW"
}

// InspectorView.cs
InspectorSubject.Computing                                       // appended
public ComputingReport? Computing { get; init; }                 // on InspectorView
```

  `InspectorModel.For` answers, for `GraphNodeKind.Computing` on a scenario that has a computer, a view of subject
  `Computing`, title `Central Computing`, subtitle `VESSEL COMPUTER`, icon `ComputingServices.Icon`, no rows, and the
  report. On a scenario with none it falls to `Gone`, as any selection of something absent does.

- [ ] **Step 1: Write the failing tests.**

  `ComputingReportTests`:
  - `TheShippedComputer_ReadsItsTwoFigures`: `Compute` `"64"`, `ComputeUnit` `"PFLOPS"`, `Power` `"0.5"`, `PowerUnit`
    `"MW"`, `CardCompute` `"64 PFLOPS"`, `CardPower` `"POWER 0.5 MW"`.
  - `ItSaysWhatTheMachineIsFor`: `Purpose` is the spec's sentence.
  - `AScenarioWithNoComputer_HasNoReport`: `For(scenario with { Computing = null })` is null.
  - `TheServices_AreSimulationThenResearch_InTheSpecsWords`: labels, sentences, commands and icons of Decision 6.
  - `NoServiceIsInstalled_UntilItsCommandExists`: every service's `Installed` is false, `State` is `NOT INSTALLED` and
    `CardLine` ends `· NOT INSTALLED`. Its comment says the change that installs a service wires its command in the
    inspector's section and moves that service out of this test.
  - `AnInstalledService_ReadsReady`: `ComputingServices.All[0] with { Installed = true }` has `State` `"READY"` and
    `CardLine` `"SIMULATION · READY"`.
  - `EveryIcon_IsAShippedFile`: `assets/icons/{domain}/{name}.svg` exists beside the binary for
    `ComputingServices.Icon` and for each service's icon.

  `InspectorModelTests`:
  - `TheComputer_ShowsItsReport_AndNoRows`: subject, title, subtitle, icon, empty rows, and the report equal to
    `ComputingReport.For(Vessel.Scenario)`.
  - `AComputerTheVesselDoesNotHave_IsNoLongerPresent`: a model built on `Vessel.Scenario with { Computing = null }`
    answers a view whose one row reads `NO LONGER PRESENT`.

- [ ] **Step 2: Run them and see them fail.** `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~Computing|FullyQualifiedName~TheComputer|FullyQualifiedName~AComputerTheVessel"`; expected: they do not compile.

- [ ] **Step 3: Implement** the two files and the model's case. Figures go through `Units.FormatCompact`.
  `EveryIcon_IsAShippedFile` stays red until Task 3 adds `computing.svg`; add the file now (its path is the `computing`
  entry of `docs/art/central-computing/mockup.html`, on the 40-unit square, white, `fill-rule="evenodd"`), and leave
  its `.import` sidecar to Task 3.

- [ ] **Step 4: Run the shell suites' quick tests.** `dotnet test tests/Dimenship.Shell.Tests` and
  `dotnet test tests/Dimenship.ShellModel.Tests --filter "TestCategory!=Slow&TestCategory!=Medium"`; expected: all pass.

- [ ] **Step 5: Commit.** `feat: the inspector has words for the vessel's computer and its two services`

### Task 3: The card and the panel are drawn

**Files:**
- Create: `dimenship/scripts/ui/focus/ComputingCard.cs`, `dimenship/scripts/ui/panels/inspector/ComputingSection.cs`,
  `dimenship/assets/icons/facility/computing.svg.import`, and the `.uid` sidecars Godot writes for the two scripts
- Modify: `dimenship/scripts/ui/focus/BaseGraphFocus.cs` (`Build`), `dimenship/scripts/ui/panels/FacilityInspectorPanel.cs`
  (the section of the new subject)
- Modify: `dimenship/scripts/ui/focus/CLAUDE.md`, `dimenship/scripts/ui/CLAUDE.md`

**Interfaces (consumes):** `ComputingReport`, `ComputingServices`, `InspectorSubject.Computing`,
`InspectorView.Computing`, `GraphNodeKind.Computing`, `BaseGraphLayout.Computing` (Tasks 1 and 2).

- [ ] **Step 1: The icon's sidecar.** Copy `power.svg.import` to `computing.svg.import` with its `source_file` changed
  and its `uid`, `path` and `dest_files` lines removed, keeping `svg/scale=2.0`. Run the editor's import once, headless
  (`"$GODOT" --headless --path dimenship --import`), which writes the three lines back and the scripts' `.uid` files
  after Step 3. Check `svg/scale` is still `2.0`.

- [ ] **Step 2: `ComputingCard : NodeCard`**, built from a `ComputingReport` and the placement's badge. Selection
  `new GraphSelection(GraphNodeKind.Computing, ComputingServices.NodeId)`, title `Central Computing`, icon `computing`.
  Headline `Status("COMPUTE", report.CardCompute, ShellPalette.TextTitle)`; one reading row `report.CardPower` in
  `TextDim`; one `IconRow` a service, set from its `Icon` and `CardLine`, tinted `TextPrimary` when installed and
  `TextFaint` when not. Everything is set once in `BuildBody`, and `Refresh` does nothing, since no reading of it is in
  a snapshot; the doc comment says so.

- [ ] **Step 3: `BaseGraphFocus.Build`.** When `_placements.Computing` is a placement and
  `ComputingReport.For(context.Scenario)` a report: its cell joins `placed` (so the grid and `maxRow` count it), and
  the card is placed after the power card with the same `Place`. Its rectangle joins `_cardRects` through `Place`, so
  the router keeps clear of it as of any card.

- [ ] **Step 4: `ComputingSection : InspectorSection`**, registered in `FacilityInspectorPanel` for
  `InspectorSubject.Computing`. Built once from `ComputingServices.All`; `Refresh` reads `view.Computing`. Top to
  bottom: two tiles in a row sharing the width (`ShellTheme.Tile`: a `Caption` with its `IconSlot`, the number in
  `ShellTheme.Value` at `FontNumeric` in `TextTitle`, the unit in `Caption`; icons `status/rate` for compute and
  `status/energy` for power); the purpose sentence (`ShellTheme.Prose`, wrapping); `SERVICES` (`ShellTheme.Note`); a
  `ShellTheme.Box` a service holding its icon and label (`Strong`), its state as a chip at the right
  (`ShellTheme.Chip(active: installed)`), its sentence (`Prose`, wrapping) and its button across the box
  (`ShellTheme.ApplyPrimary`, `Disabled = !installed`, tooltip `Not installed yet.` while disabled). No press is wired:
  none can happen.

- [ ] **Step 5: Build the Godot assembly.** `dotnet build dimenship/Dimenship.csproj`; expected: no warning the change
  added, no error.

- [ ] **Step 6: Note it**: `focus/CLAUDE.md` (the computer's card: a state card beside power's, set once, three rows
  at most under its header) and `ui/CLAUDE.md` (the inspector's `Computing` subject; a service's button is wired in the
  change that installs it).

- [ ] **Step 7: Commit.** `feat: the vessel's computer is a card on the base graph with a panel of its own`

### Task 4: It is checked whole and recorded

**Files:**
- Modify: `docs/design/game-design.md` (§5.9 names Central Computing among the state cards, with a revision note),
  `docs/superpowers/specs/2026-12-26-central-computing-card-design.md` and this plan (`Status:` Built)

- [ ] **Step 1: The quick and Medium suites.** `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"`;
  expected: all pass. Run in the background; it is longer than two minutes.
- [ ] **Step 2: The replays.** `tools/replay-diff.sh --base-content master`; expected: exit 0, every report identical,
  hashes included.
- [ ] **Step 3: The checkpoints.** `MSBUILDDISABLENODEREUSE=1 GODOT=<console exe> tools/export-demo.sh`, then
  `build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`; expected: thirteen `ok` lines, exit 0,
  with no checkpoint recorded again.
- [ ] **Step 4: Look at it.** Run the exported build, open a Sandbox, and look at the card at rest and selected with
  its panel, at 1920 by 1080 and at 1536 by 864, against `cards.png` and `B-nameplate.png`. Check that Tab reaches the
  card and Enter selects it, that no route moved, and that a fitted camera still shows both Launch Pads.
- [ ] **Step 5: Record it.** The GDD sentence and its revision note; `Status: Built` with the date on the spec and
  this plan, and under this plan a short *As built* section naming anything that differs from the spec.
- [ ] **Step 6: Commit.** `docs: central computing is built, and the design document names it`
