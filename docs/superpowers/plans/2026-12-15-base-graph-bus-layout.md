# Base Graph Bus Layout Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built

**Goal:** Redraw the shipped vessel's base graph with Resource Storage and the Hangar as wide cards, so every hub link is a short straight stub and a new facility is one content entry.

**Architecture:** A placement gains an authored column `span` (content, never saved). `Dimenship.Shell` gains a `GraphGrid` that turns spanning cells and per-row heights into rectangles, and `GraphRouting` learns three rules for cards wider than a cell. The router keeps working in grid space, where lanes outside column 0 and row 0 have negative coordinates; `BaseGraphFocus` translates everything by a lane margin when it draws.

**Tech Stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1 (`dimenship/`), JSON content under `dimenship/content/`.

**Spec:** `docs/superpowers/specs/2026-12-15-base-graph-bus-layout-design.md`. Read it first; this plan argues from it.

## Why

The owner finds the base graph cramped, wasteful of space, hard to extend, and above all messily wired. The cause is where the cards stand and that the hub is one 220 px card with nine edges, not the router. The spec's Decisions 1 to 7 are the answer; this plan builds them in an order where each task leaves every suite green.

## Global Constraints

- `Dimenship.Core` holds no `float`, `double` or `decimal` and references neither Godot nor `Dimenship.Shell`. `span` is an `int`.
- Placement stays in content and never reaches a save. No save DTO, `WorldState` type or snapshot type changes.
- No `lengthTicks` changes. The economy, demo checkpoints and replay hashes must not move.
- Facility cards stay `GraphGeometry.CellWidth` 220 by `CellHeight` 128; gutters stay 48 by 40.
- `GraphRouting` stays deterministic, integer, and a pure function of the edges in order and the cards.
- Every `GraphRoutingTests` and `GraphGeometryTests` test that does not name the shipped vessel passes **unedited**. If one changes result, the new rule is too broad: narrow the rule, do not edit the test.
- Nothing in the shell hard-codes a colour; use `ShellPalette` / `ShellTheme`.
- XML doc comments on new public types explain why and name the failure they prevent, in the register of the file they are in.
- Commits: `feat:` / `test:` / `docs:` / `refactor:` plus a lowercase declarative sentence about behaviour, a prose body, ending with `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`. Work on branch `claude/base-graph-bus-layout`.
- Godot runs one instance at a time on this machine. The console exe path is in the memory note `godot-console-exe-path.md`.

## Review Focus

1. **A pad added without lengthening the Hangar's span.** Expected: a collected loader error naming the route or clamp and the span, never a line drawn sideways. Pinned in Task 2.
2. **A wide card with two edges to the same facility (Factory Beta's two feeds).** Expected: two parallel vertical stubs `PortSpacing` apart, neither overprinting. Pinned in Task 4.
3. **A facility at column 0 routed round the left end of a wide card.** Expected: a route with negative x that the view still shows whole, and that `F` (fit) frames. Pinned in Task 4 (route) and checked on screen in Task 7.
4. **A scenario with no spanning card (every test tree, any future small vessel).** Expected: geometry and routes byte-identical to before. Pinned in Tasks 3 and 4.
5. **A storage with fewer items than the wide card has cells, or a hangar holding no bots.** Expected: empty cells draw nothing, the card keeps its height. Checked on screen in Task 7 (the Godot layer has no test project).

## File Structure

| File | Change | Responsibility |
| :--- | :--- | :--- |
| `src/Dimenship.Core/Presentation/BaseGraphLayout.cs` | modify | `NodePlacement` gains `Span` |
| `src/Dimenship.Core/Content/Json/ContentFiles.cs` | modify | `PlacementDto.Span` |
| `src/Dimenship.Core/Content/JsonContentSource.cs` | modify | parse `span`, overlap by span, the reach rule |
| `src/Dimenship.Shell/GraphGrid.cs` | create | spanning cells and per-row heights to rectangles |
| `src/Dimenship.Shell/GraphRouting.cs` | modify | stacked stubs, way round a wide card, left and top lanes |
| `dimenship/scripts/ui/focus/StorageCard.cs` | modify | the wide form |
| `dimenship/scripts/ui/focus/BaseGraphFocus.cs` | modify | rectangles from `GraphGrid`, lane margin |
| `dimenship/content/scenarios/default_vessel.json` | modify | the new placements and reworded notes |
| tests beside each, and four `CLAUDE.md` files | modify | see tasks |

---

### Task 1: A placement carries a span

**Files:**
- Modify: `src/Dimenship.Core/Presentation/BaseGraphLayout.cs`, `src/Dimenship.Core/Content/Json/ContentFiles.cs`, `src/Dimenship.Core/Content/JsonContentSource.cs` (`Placement`, `Occupy`)
- Test: `tests/Dimenship.Core.Tests/Content/ContentLoaderTests.cs`

**Interfaces:**
- Produces: `public sealed record NodePlacement(int Column, int Row, string Badge, int Span = 1);` and `PlacementDto.Span` (`int?`). A placement covers columns `Column .. Column + Span - 1` of `Row`.

- [ ] **Step 1: Write the failing tests** in `ContentLoaderTests`, each copying `ContentTree`'s minimal tree and breaking one thing, in that file's existing style:

  - `APlacementWithoutASpan_SpansOneColumn`: the minimal tree loads and every placement's `Span` is `1`.
  - `APlacementsSpan_IsCarriedOntoTheScenario`: a storage placed `{ "column": 0, "row": 1, "badge": "2", "span": 3 }` loads with `Placement.Span == 3`.
  - `ASpanBelowOne_IsRefused`: `"span": 0` gives one error at path `storages[i].placement.span` with message `a span is at least one column.`
  - `ASpanningCard_OverlapsACardInAnyColumnItCovers`: a storage at column 0 span 3 and a facility at column 2 of the same row gives the existing overlap error, worded `'{owner}' and '{taken}' both sit at column 2, row {row}.`

- [ ] **Step 2: Run** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~ContentLoaderTests"`. Expected: the four new tests fail (unknown field `span`, or no `Span` member).

- [ ] **Step 3: Implement.** Add `Span` to the record and the DTO. `Placement(...)` reads a null span as 1 and reports a span below 1. `Occupy` claims every cell the placement covers and names the colliding column in its message. Update `NodePlacement`'s doc comment: say what a span is for (a hub drawn as wide as the facilities that use it) and that it is authored, not derived, so a layout stays predictable content.

- [ ] **Step 4: Run** `dotnet test tests/Dimenship.Core.Tests`. Expected: all pass.

- [ ] **Step 5: Commit** `feat: a placement can span columns`.

---

### Task 2: The loader refuses a stub that would miss its wide card

**Files:**
- Modify: `src/Dimenship.Core/Content/JsonContentSource.cs` (scenario link phase, after placements are occupied)
- Test: `tests/Dimenship.Core.Tests/Content/ContentLoaderTests.cs`, `tests/Dimenship.Core.Tests/Presentation/BaseGraphLayoutTests.cs`

**Interfaces:**
- Consumes: `NodePlacement.Span` (Task 1).
- Produces: a link-phase rule, no new public member. A route's or clamp's *drawn end* is the placement of the storage itself, or of the facility whose `localStorage` it is (the rule `BaseGraphNodes.DrawnStorages` already states).

The rule (spec Decision 4): for every route, and for every facility that names a `hangar` (its clamp joins the facility's card to the hangar's), take the two drawn ends. If both are placed, their rows differ by exactly 1, and exactly one has `Span > 1`, the other's column must lie inside the span. Ends in the same row, two rows or more apart, or both of span 1 are not this rule's business.

- [ ] **Step 1: Write the failing tests** in `ContentLoaderTests`, on a small in-memory tree with a storage at column 0, row 1, span 2 and one facility whose buffer a route joins to it:

  - `AFacilityUnderASpanningCard_InsideItsSpan_Loads`: facility at column 1, row 2. No errors.
  - `AFacilityUnderASpanningCard_OutsideItsSpan_IsRefused`: facility at column 2, row 2. One error at `routes[i]`, message `'{route id}' joins '{facility id}' at column 2 to '{storage id}', which spans columns 0 to 1.`
  - `ADockWhoseHangarsSpanMissesIt_IsRefused`: a dock at column 3 naming a hangar placed at column 0, row + 1, span 2. One error at `facilities[i].hangar`, message `'{dock id}' at column 3 docks to '{hangar id}', which spans columns 0 to 1.` (Start from `HangarLoaderTests`' tree for a valid dock.)
  - `ARouteBetweenCardsTwoRowsApart_IsNotHeldToTheSpan`: facility at column 5, row 3, storage span 2 at row 1. No errors.

- [ ] **Step 2: Run** the filter from Task 1. Expected: the two refusals fail (no error raised).

- [ ] **Step 3: Implement** the rule where the scenario's routes and facilities are linked. Errors are collected, never thrown.

- [ ] **Step 4: Update** `BaseGraphLayoutTests.NoTwoNodes_ShareACell` to count every cell a span covers (it compares `(Column, Row)` today). Run `dotnet test tests/Dimenship.Core.Tests`. Expected: all pass.

- [ ] **Step 5: Commit** `feat: the loader refuses a stub that would miss the wide card it lands on`.

---

### Task 3: A grid with spanning cells and rows of their own height

**Files:**
- Create: `src/Dimenship.Shell/GraphGrid.cs`
- Test: create `tests/Dimenship.Shell.Tests/GraphGridTests.cs`

**Interfaces:**
- Produces:

```csharp
public sealed class GraphGrid
{
    /// <summary>The height of a row every card of which spans more than one column.</summary>
    public const int WideHeight = 72;

    /// <summary>Space kept left of column 0 and above row 0 for lanes that go round (spec Decision 6).</summary>
    public const int LaneMarginX = GraphGeometry.GutterX;   // 48
    public const int LaneMarginY = GraphGeometry.GutterY;   // 40

    public static GraphGrid For(IEnumerable<(int Column, int Row, int Span)> cells);
    public (int X, int Y, int W, int H) Rect(int column, int row, int span = 1);
    public (int W, int H) ContentSize { get; }
}
```

`Rect` answers in **grid space**: column 0 at x = 0, row 0 at y = 0, no margin. A row is `WideHeight` tall when it holds at least one cell and every cell in it has `Span > 1`; every other row, an empty one included, is `GraphGeometry.CellHeight`. A cell of span `n` is `n × CellWidth + (n − 1) × GutterX` wide. `ContentSize` is the right and bottom edge of the cells given, measured from the origin, as `GraphGeometry.ContentSize` is. Rows past the last one given (the unplaced strip) are `CellHeight`.

`WideHeight` is the spec's target. Task 5 may raise it, once, to what the wide card's minimum height turns out to need, up to 88; if it does, the expected numbers below move with it.

- [ ] **Step 1: Write the failing tests:**

```csharp
private static readonly GraphGrid Vessel = GraphGrid.For(new[]
{
    (0, 0, 1), (1, 0, 1), (2, 0, 1), (4, 0, 1),
    (0, 1, 5),
    (0, 2, 1), (1, 2, 1), (2, 2, 1), (3, 2, 1), (4, 2, 1),
    (0, 3, 5),
});

[Test] public void AGridOfSingleCells_PlacesThemWhereGraphGeometryDoes()
{
    var grid = GraphGrid.For(new[] { (0, 0, 1), (2, 3, 1) });
    Assert.That(grid.Rect(2, 3), Is.EqualTo(GraphGeometry.CellRect(2, 3)));
    Assert.That(grid.ContentSize, Is.EqualTo(GraphGeometry.ContentSize(new[] { (0, 0), (2, 3) })));
}

[Test] public void ASpanningCell_IsAsWideAsItsColumnsAndTheGuttersBetween() =>
    Assert.That(Vessel.Rect(0, 1, 5), Is.EqualTo((0, 168, 1292, 72)));

[Test] public void ARowOfSpanningCellsOnly_IsShorter_AndTheRowsBelowMoveUp() =>
    Assert.That(Vessel.Rect(3, 2), Is.EqualTo((804, 280, 220, 128)));

[Test] public void TheShippedVessel_IsNoWiderThanBefore_AndShorter() =>
    Assert.That(Vessel.ContentSize, Is.EqualTo((1292, 520)));

[Test] public void ARowMixingSpansAndSingleCells_KeepsTheFullHeight()
{
    var grid = GraphGrid.For(new[] { (0, 0, 3), (3, 0, 1) });
    Assert.That(grid.Rect(0, 0, 3).H, Is.EqualTo(GraphGeometry.CellHeight));
}

[Test] public void ARowBelowEveryCellGiven_HasTheFullHeight() =>
    Assert.That(Vessel.Rect(0, 5), Is.EqualTo((0, 520 + 40 + 128 + 40, 220, 128)));
```

- [ ] **Step 2: Run** `dotnet test tests/Dimenship.Shell.Tests --filter "FullyQualifiedName~GraphGridTests"`. Expected: fails to compile (no `GraphGrid`).

- [ ] **Step 3: Implement** `GraphGrid`. Doc comment: why rows have their own height (a hub laid across needs less than a facility card, and a uniform row would hand back the height the layout exists to save) and why it answers in grid space (the router counts gutters from the origin).

- [ ] **Step 4: Run** `dotnet test tests/Dimenship.Shell.Tests`. Expected: all pass, `GraphGeometryTests` unedited.

- [ ] **Step 5: Commit** `feat: a graph grid lays out spanning cells and rows of their own height`.

---

### Task 4: The router learns cards wider than a cell

**Files:**
- Modify: `src/Dimenship.Shell/GraphRouting.cs`
- Test: `tests/Dimenship.Shell.Tests/GraphRoutingTests.cs`

**Interfaces:**
- Consumes: `GraphGrid` (Task 3) in the test fixture only. `GraphRouting` still takes rectangles and must not reference `GraphGrid`.
- Produces: no signature change. `Route` and `Remembered` may now answer points with negative x (the lane left of column 0, centred on `-GutterX / 2`) and negative y (the lane above row 0, centred on `-GutterY / 2`).

Today the router decides everything by `from.X == to.X` and a card's centre. Three rules replace that, each written so a graph with no wide card routes as before (spec Decision 5):

1. **Stacked.** Two cards are *stacked* when one's x-range contains the other's and they are not side by side in one row. Where `from.X == to.X` is tested today (`Lay`, `Sides`, the detour skip in `Route`, the reach in `Ports`), test stacked instead. A stacked pair joins top to bottom. The port on the narrower card is spread as now; **the port on the wider card takes the narrower card's absolute port x**, so the stub is one vertical line. Two edges between one pair sit `PortSpacing` apart about the narrower card's centre.
2. **Blocked stacked pair goes round.** If a stacked pair's straight stub would run through another card (Factory Alpha under Reactor Alpha with Storage between), it is routed as an elbow that leaves and arrives by the same side, turning in the gutter beyond the blocking card's nearer end. Leftward, that gutter may now be the lane left of column 0.
3. **An elbow with no clear leg may arrive from above or below.** If every candidate leg of a facing-sides elbow runs through a card (Factory Alpha to Reactor Beta), offer a five-point route: leave by the side nearer the blocking card's end, turn in the lane beyond it, run along the lane above or below the target's row (`to.Y − GutterY / 2`, or `to.Y + to.H + GutterY / 2`), and enter the target's top or bottom at its port x. Extend the `Elbow` record with an optional tail so `ChooseLegs` and `SpreadLanes` treat it as any other elbow; of the two lanes, keep the one that crosses fewer routes, the upper on a tie.

`Detour`'s doc comment says a detour can never pass left of column 0; rewrite it to the new rule and say why the lane exists.

- [ ] **Step 1: Rewrite the shipped fixture** at the top of `GraphRoutingTests` to the new vessel. Cards come from a `GraphGrid` built as in Task 3's `Vessel`; `Storage = grid.Rect(0, 1, 5)`, `Hangar = grid.Rect(0, 3, 5)`, `ReactorAlpha (0,0)`, `ReactorBeta (1,0)`, `Extractor (2,0)`, power `(4,0)`, `FactoryAlpha (0,2)`, `FactoryBeta (1,2)`, `FactoryGamma (2,2)`, `PadOne (3,2)`, `PadTwo (4,2)`. `Edges` keeps its eighteen entries in their present order (route declaration order, then the two clamps). Update the fixture's two doc comments to describe four rows with two wide cards.

- [ ] **Step 2: Add the failing tests:**

```csharp
[Test]
public void OnTheShippedVessel_EveryLinkToAWideCard_IsOneVerticalLine()
{
    var routes = Vessel();
    for (var i = 0; i < Edges.Length; i++)
    {
        var (from, to) = Edges[i];
        var wide = from == Storage || from == Hangar ? from : to == Storage || to == Hangar ? to : default;
        var other = wide == from ? to : from;
        if (wide == default || Math.Abs(other.Y - wide.Y) > 200) continue;   // adjacent rows only
        Assert.That(routes[i].Select(p => p.X).Distinct().Count(), Is.EqualTo(1), $"edge {i} bends");
    }
}

[Test]
public void OnTheShippedVessel_FactoryBetasTwoFeeds_RunSideBySide()
{
    var routes = Vessel();
    var a = routes[4][0].X;   // storage to factory beta
    var b = routes[8][0].X;   // factory beta component feed
    Assert.That(Math.Abs(a - b), Is.EqualTo(GraphRouting.PortSpacing));
}

[Test]
public void OnTheShippedVessel_TheTreatmentLines_GoRoundTheLeftEndOfStorage()
{
    var routes = Vessel();
    Assert.That(routes[9].Min(p => p.X), Is.Negative, "reactor alpha's");
    Assert.That(routes[10].Min(p => p.X), Is.Negative, "reactor beta's");
    Assert.That(routes[9].Concat(routes[10]).Min(p => p.X), Is.GreaterThanOrEqualTo(-GraphGrid.LaneMarginX));
    Assert.That(routes[10].Min(p => p.Y), Is.GreaterThanOrEqualTo(-GraphGrid.LaneMarginY));
}

[Test]
public void OnTheShippedVessel_NoRouteRunsRightOfTheLastColumn() =>
    Assert.That(Vessel().SelectMany(r => r).Max(p => p.X), Is.LessThanOrEqualTo(Storage.X + Storage.W));
```

  Review Focus 4 (a graph with no wide card routes as before) needs no new test: the existing `ALoneSameColumnEdge_…`, `ALoneDiagonalEdge_…` and `TwoEdgesBetweenOnePair_…` tests pin it, which is why they must pass unedited.

  And change `OnTheShippedVessel_TheEdgesCrossAtMostAHandfulOfTimes` to assert **zero** crossings. `OnTheShippedVessel_SameRowRoutesStayStraight` now covers the factory chain (edges 5 and 6); adjust its edge list.

- [ ] **Step 3: Run** `dotnet test tests/Dimenship.Shell.Tests --filter "FullyQualifiedName~GraphRoutingTests"`. Expected: the shipped-vessel tests fail (today's router gives this layout 13 crossings and 30 runs through cards); every other test passes.

- [ ] **Step 4: Implement** rules 1 to 3. Work rule by rule, running the filter after each; rule 1 alone should clear every hub stub.

- [ ] **Step 5: Run** `dotnet test tests/Dimenship.Shell.Tests`. Expected: all pass, and no test outside the shipped-vessel group was edited. If zero crossings cannot be reached, take the spec's fallback (Decision 6): Reactor Beta's line along the gutter between rows 0 and 1, the bound set to 1, and the reason written in the test's comment and in the commit body.

- [ ] **Step 6: Commit** `feat: the router joins a wide card by straight stubs and goes round its end`.

---

### Task 5: Storage and the Hangar draw as wide cards on the new grid

**Files:**
- Modify: `dimenship/scripts/ui/focus/StorageCard.cs`, `dimenship/scripts/ui/focus/BaseGraphFocus.cs`; read `NodeCard.cs` first.
- No test project covers the Godot layer; this task is verified by the build here and on screen in Task 7.

**Interfaces:**
- Consumes: `NodePlacement.Span` (Task 1), `GraphGrid` (Task 3), negative route coordinates (Task 4).
- Produces: `StorageCard(StorageId id, string label, string badge, int span = 1)`.

- [ ] **Step 1: `StorageCard`'s wide form.** With `span > 1` the body lays out across: the card's header (icon, title, HOLD/HANGAR headline) and fill meter in a block one cell wide at the left, then the item rows as cells in a horizontal box, `(2 × span) − 2` of them (eight on the shipped vessel) where the narrow form has `VisibleItems` 3. Each cell is the existing `IconRow` reading, name over quantity. `Refresh` is unchanged in what it reads: the hangar still lists bots only, counted. A cell with no item draws nothing and keeps its width. Nothing in the wide form may make the card taller than `GraphGrid.WideHeight`; if the header cannot fit in 72, raise `WideHeight` (to at most 88) and Task 3's expected numbers with it, in this commit.

- [ ] **Step 2: `BaseGraphFocus` on `GraphGrid`.**
  - Build one `GraphGrid` in `Build` from every placed cell (producers, placed storages, power, each with its span) and use `grid.Rect(column, row, span)` wherever `GraphGeometry.CellRect` is called. Strays keep span 1.
  - Replace `_storageCells` (cells) with the storage's drawn **rectangle**, so `BuildEdges`, `Clamps` and `Routes` hand `GraphRouting.Remembered` rectangles directly. The `from == to` self-route check compares rectangles.
  - Pass the placement's span to `StorageCard`.
  - **Lane margin.** Cards and route points are translated by `(GraphGrid.LaneMarginX, GraphGrid.LaneMarginY)` when they are placed on the canvas: one private helper, applied to every card position and every polyline point, so `GraphCanvas`, `BeltLayer`, `SelectAt` and `ApplyPendingFrame` keep working in canvas coordinates and none of them changes. `_content` is the grid's `ContentSize` plus both margins, then grown for outer routes as today. Rectangles handed to the router stay in grid space.
- [ ] **Step 3: Build** `dotnet build dimenship/Dimenship.csproj`. Expected: 0 errors, no new warnings.

- [ ] **Step 4: Commit** `feat: a storage that spans columns draws its contents across`.

---

### Task 6: The shipped vessel moves to the new layout

**Files:**
- Modify: `dimenship/content/scenarios/default_vessel.json`
- Modify: `dimenship/scripts/ui/focus/CLAUDE.md`, `dimenship/content/CLAUDE.md`, `src/Dimenship.Shell/CLAUDE.md`, root `CLAUDE.md` (only if a line there names the layout)
- Test: `tests/Dimenship.Core.Tests/Presentation/BaseGraphLayoutTests.cs`

- [ ] **Step 1: Write the failing test** in `BaseGraphLayoutTests`, on `Shipped`:

```csharp
[Test]
public void OnTheShippedVessel_StorageAndTheHangar_SpanEveryFacilityThatUsesThem()
{
    var layout = BaseGraphLayout.For(Shipped.Scenario);   // use the file's existing accessor
    Assert.That(layout.Storages[new StorageId("resource_storage")], Is.EqualTo(new NodePlacement(0, 1, "2", 5)));
    Assert.That(layout.Storages[new StorageId("hangar")], Is.EqualTo(new NodePlacement(0, 3, "6", 5)));
}
```

- [ ] **Step 2: Run** it. Expected: fails (Storage is at column 2, span 1).

- [ ] **Step 3: Edit the placements** (badges unchanged):

| Node | Column | Row | Span |
| :--- | :-: | :-: | :-: |
| `reactor_a` | 0 | 0 | |
| `reactor_b` | 1 | 0 | |
| `extractor_01` | 2 | 0 | |
| `power` | 4 | 0 | |
| `resource_storage` | 0 | 1 | 5 |
| `factory_a` | 0 | 2 | |
| `factory_b` | 1 | 2 | |
| `factory_c` | 2 | 2 | |
| `dock_a` | 3 | 2 | |
| `dock_b` | 4 | 2 | |
| `hangar` | 0 | 3 | 5 |

  Reword the notes that describe where cards stand: the scenario's top-level `notes` (it says four rows of five with Storage in the middle), `hangar`, `extractor_01`, `reactor_a_treat_feed` ("stand at its opposite ends"), and the three `factory_*_hangar` routes. Each keeps saying that lengths are authored distance and were not redrawn. **No `lengthTicks` changes.**

- [ ] **Step 4: Run** `dotnet test DimenshipGame.sln`. Expected: all four suites pass. A test elsewhere that names an old cell is updated to the new one; a test that fails for any other reason is a finding, not something to edit round.

- [ ] **Step 5: Update the notes.** In `dimenship/scripts/ui/focus/CLAUDE.md` replace the "shipped vessel is four rows of five columns" passage with the new layout, the three router rules, the lane margin and the new crossing bound, and correct the `Detour` sentence about column 0. In `dimenship/content/CLAUDE.md` add `span` and the reach rule to the pipeline notes and correct "a placed `hangar` node under the Launch Pads and between them". In `src/Dimenship.Shell/CLAUDE.md` add `GraphGrid` to the type list. Set this plan's `Status:` to `Built` and the spec's to `Built`.

- [ ] **Step 6: Commit** `feat: the vessel's hub and hangar are wide cards its facilities stand against`.

---

### Task 7: Prove nothing moved, and show the owner

- [ ] **Step 1: Replay diff.** The loader refuses unknown fields, so the base build cannot read content with `span`: run `tools/replay-diff.sh --base-content master`. Expected: exit 0, every report identical. This form can also differ by content, so say in the final report that it was the `--base-content` form and why.

- [ ] **Step 2: Checkpoints, not re-recorded.** `GODOT=<console exe> tools/export-demo.sh && build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`. Expected: fourteen `ok` lines, exit 0. Do **not** run `Dimenship.DemoCheckpoints`; if a checkpoint fails to load, that is a finding.

- [ ] **Step 3: Look at it.** Run the game (one Godot at a time), start Free play, and capture the base graph at a 1920×1080 window in three states: fitted with the inspector closed, fitted with a card selected (inspector open), and under the demo's raised console. For each, record the zoom step it fits at. Check by eye: every hub stub straight, both treatment lines whole inside the view at the left edge, wide cards' contents not clipped, an empty hangar and a part-filled Storage both tidy, the selection halo and unbuilt dashes drawn on wide cards, belt pips riding the stubs.

- [ ] **Step 4: If the fit step at 1080p is lower than today's** (75% with the console at its default, 65% under the raised console), apply the spec's Decision 6 fallback in Task 4's code and tests, re-run the Shell suite, and capture again.

- [ ] **Step 5: Send the owner the three captures** with the zoom steps, and state plainly anything that does not match the mockup. No visual claim is made before the owner has seen them.
