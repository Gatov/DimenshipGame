# UX review remainder: conveyor colour, wait buttons, unbuilt cards — Implementation Plan

Status: Built (2026-12-23; the owner's visual check is still to do)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Close issue #80. A busy conveyor stops wearing the waiting colour, a room's wait offers a button to what it names, and an unbuilt card keeps its name and phase readable and says whether BUILD would be accepted now.

**Architecture:** The readings are Core projections, tested there: `WaitText` gains `Reading`, a sentence together with the thing it names, and a new `BuildVerdict` boils a `BuildQuote` down to one word and an item. The Godot shell only draws them. It gets a button under the inspector's WAIT row, a verdict on the unbuilt card's phase line, and a partial fade. The colour change is palette-only.

**Tech Stack:** C# / .NET 8, NUnit 4.5.1, Godot 4.7.1 (`Godot.NET.Sdk`).

**Spec:** issue #80 (rewritten 2026-12-23), which cites sections C, D and I of `docs/superpowers/specs/2026-10-19-ux-review-adoption-design.md`. That spec predates orders and room programs, so read it for intent, not for names.

## Why

The 2026-10-19 review asked the console to say what the player can act on, in colours that keep their meaning. Part 1 fixed the vocabulary: `StateWarn` means *waiting*. Three gaps remain:

- A conveyor near capacity is drawn in that waiting colour.
- A wait names a storage, an order list or a facility but gives no way to reach it.
- An unbuilt slot fades its name with everything else, and says whether it can be built only after it is selected, at the stage of the unfinished vessel where choosing the next build is the player's main decision.

## Owner decisions this plan assumes (confirm before Task 1 and Task 4)

1. **`FlowHigh` becomes `#B8DCF2`, the accent lightened**: the same hue as the normal band, so "more of the same healthy flow". It is not `Projection` (`#9CE6F2`), which is the selection halo's colour.
2. **Power readings stop being amber.** DRAW becomes `TextPrimary` (the power card already reads it as a reading), its bar `Accent`, and RESERVE `TextPrimary`, turning `StateFault` at zero as the power card does. The inspector's `STATUS UNBUILT` becomes `TextDim`, matching the card's `Not built`. The title bar's `▮ DIMENSHIP` brand stays amber: it is identity, not state. Changeovers, PREPARING, shortages, notes and waits stay amber.
3. **The whole-card fade is reversed** (construction-interface spec, `2026-09-13-vessel-construction-interface-design.md`). An unbuilt card's header and phase line draw at full alpha; its queue, meters, gauge and badge stay at `UnbuiltModulate` (0.5). If this is declined, Task 4's dimming steps are dropped and its verdict steps still land.
4. **The verdict is re-quoted on every snapshot the graph is given**, but only for a buildable slot whose phase is `Unplanned` on a ready space. That is the same cost the inspector already pays for the selected slot, times the handful of unbuilt slots. A bare or preparing slot, and one with an order, shows no verdict.

## Global Constraints

- No `float` or `double` in `Dimenship.Core`, and Core names no Godot type (`CoreAssemblyTests`).
- Every colour comes from `ShellPalette`. A palette alias is declared **below** its source, or it initialises to transparent black.
- Test names read as sentences with underscores between clauses. XML doc comments explain *why* and name the failure they prevent.
- A button's first words must not collide with ones the rehearsal presses (`PresenterHands.Button`). `INSPECT` and `SHOW ORDERS` are unused today; `ALL ORDERS` is taken, so do not reuse it.
- Run only the fast suites: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"`. Never run the Slow category in this plan.
- Godot runs one at a time on this machine; never launch two game or rehearsal processes at once.
- Branch `claude/ux-review-remainder` off `master`. Commit subjects are a conventional prefix plus a lowercase declarative sentence about behaviour.

## Review Focus

1. **A wait whose subject changes between press and snapshot.** If the room starts working, the button hides on the next refresh, and a press uses the subject from the last refresh. Selecting a storage or facility that exists is always safe. Pinned in Task 2 by `AWaitOnlyItsProgramCanEnd_OrAnyOtherWait_NamesNothing` (a working room names nothing).
2. **A snapshot with no main hold** (test content). A full storage then names nothing, not a null id. Pinned by `AFullStorage_InAVesselWithNoHold_NamesNothing`.
3. **A refused build that is also short.** The refusal is what blocks, so the verdict must say refused. Pinned by `ARefusedQuote_IsRefused_EvenWhenItIsAlsoShort`.
4. **Raw materials the reactors simply make are not a shortage.** A quote whose raws are all `InStorage` or `Reactors` reads ready. Pinned by `AQuoteWhoseRawsTheReactorsMake_IsReady`.
5. **A long subject name in a 320-wide inspector.** `INSPECT MATTER REACTOR ALPHA` must not widen the side zone. The button clips with an ellipsis and carries the full caption as its tooltip (Task 3, Step 3); checked by eye in Task 3, Step 5.

---

### Task 1: A busy conveyor and the power readings stop wearing the waiting colour

**Files:**
- Modify: `dimenship/scripts/ui/ShellPalette.cs:211-235` (the flow band block and its doc comment)
- Modify: `dimenship/scripts/ui/panels/EnergyBudgetPanel.cs:35,45,56`, plus wherever it refreshes `_reserve`
- Modify: `dimenship/scripts/ui/panels/FacilityInspectorPanel.cs:386,748-758`
- Modify: `dimenship/scripts/ui/CLAUDE.md` (the status bar bullet's colour vocabulary), `dimenship/scripts/ui/focus/CLAUDE.md` (the edge colour band bullet)

**Interfaces:**
- Produces: `ShellPalette.FlowHigh`, now its own colour (`#B8DCF2`), declared below `Accent`.

There is no Godot test project, so verification here is a build plus a look.

- [ ] **Step 1: Confirm owner decisions 1 and 2.** Stop if either is changed and apply the owner's values instead.
- [ ] **Step 2: Give `FlowHigh` its own colour.** In `ShellPalette`, `FlowHigh = Color.FromHtml("B8DCF2")`. Rewrite the band comment: high load is the accent's band brightened, because `StateWarn` means waiting (UX-04), and a full conveyor drawn amber taught the player to stop reading amber.
- [ ] **Step 3: Recolour the power readings.** In the energy panel, the DRAW row is `TextPrimary` and its bar fill is `Accent`. RESERVE is `TextPrimary`, and `StateFault` when the reserve is 0, decided where the panel refreshes, as `PowerCard` does. Apply the same two rules to the inspector's power-core DRAW and RESERVE rows.
- [ ] **Step 4: Match the inspector's unbuilt status to the card.** Line 386: `Row("STATUS", "UNBUILT", ShellPalette.TextDim, …)`.
- [ ] **Step 5: Update the notes.** In `ui/CLAUDE.md`'s status bar bullet, add that a busy conveyor and the power readings are not amber, and that the brand is the one non-state amber. In `focus/CLAUDE.md`'s edge bullet, add that the high band is a brightened accent.
- [ ] **Step 6: Build the Godot assembly.**
  Run: `dotnet build dimenship/Dimenship.csproj -nologo -v q`
  Expected: `Build succeeded`, 0 warnings, 0 errors.
- [ ] **Step 7: Owner looks.** Run a Sandbox at ×4 until a feed is busy. Its band should be pale blue, and the energy panel should show no amber at rest.
- [ ] **Step 8: Commit.**
  `git commit -m "feat: a busy conveyor and the power readings stop wearing the waiting colour"`

### Task 2: A room's wait names the thing it waits on

**Files:**
- Create: `src/Dimenship.Core/Presentation/WaitSubject.cs`
- Modify: `src/Dimenship.Core/Presentation/WaitText.cs` (`For` overloads, `Missing`, `AnyOf`, `Help`, `ReactorHelp`, `Lacking`, `Loop`, `HelpReading`)
- Test: `tests/Dimenship.Core.Tests/Presentation/WaitTextTests.cs` (a new section, `// ---- What a wait names`)

**Interfaces:**
- Produces:
  - `public enum WaitSubjectKind { Storage, Facility, Orders, LaunchPad }`
  - `public sealed record WaitSubject(WaitSubjectKind Kind, StorageId? Storage = null, ExecutorId? Facility = null)`, with `static WaitSubject OfStorage(StorageId)`, `static WaitSubject OfFacility(ExecutorId)`, `static readonly WaitSubject Orders` and `static readonly WaitSubject LaunchPad`
  - `public sealed record WaitReading(string Text, WaitSubject? Subject)`
  - `public static WaitReading WaitText.Reading(WorldSnapshot snapshot, ContentCatalog catalog, ExecutorId room)`
  - `WaitText.For(snapshot, catalog, room)` becomes `Reading(...).Text`. `For(RoomState, catalog)` keeps returning a string.

**What names what** (the sentence decides; the subject is always the thing the sentence's last clause is about):

| Sentence | Subject |
|---|---|
| `STORAGE FULL`, `… · STORAGE IS FULL` (one source or any of several) | `OfStorage(snapshot.Hold)`, or null when `Hold` is null |
| `ORDERS HELD` | `Orders` |
| `…: MINING ONLY` | `LaunchPad` |
| `… · {FACTORY} WILL MAKE THEM` (`AnsweredBy`) | `OfFacility(maker)` |
| `… · {A} AND {B} ARE WAITING ON EACH OTHER` | `OfFacility(the loop's first room that is not the waiting one)` |
| `… · REACTORS ARE MAKING X FIRST` | `OfFacility(the first reactor in ReactorsFor with a batch)` |
| `… · REACTORS NEED X`, `… REACTORS ARE STOPPED BY A LOCKED RECIPE` | `OfFacility(the first reactor in ReactorsFor waiting MissingMaterial or RecipeLocked)` |
| every other wait | null |

`Loop` returns the rooms (`IReadOnlyList<ExecutorState>`), and the sentence takes their labels, so the subject and the words come from one list. `HelpReading` gains `ExecutorId? Subject`. The private helpers that build a sentence return a `WaitReading`, so the words and the subject cannot be chosen apart.

- [ ] **Step 1: Write the failing tests.** Each reuses the fixture of the existing test named in its comment.

```csharp
// ---- What a wait names ----------------------------------------------------------------------

private static WaitSubject? Subject(WorldSnapshot snapshot, ExecutorId room) =>
    WaitText.Reading(snapshot, Shipped.Catalog, room).Subject;

[Test]
public void AFullStorage_NamesTheMainHold()
{
    var snapshot = WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryA, Room(RoomWait.StorageFull)));
    Assert.That(WaitText.Reading(snapshot, Shipped.Catalog, DefaultVessel.FactoryA),
        Is.EqualTo(new WaitReading("STORAGE FULL", WaitSubject.OfStorage(DefaultVessel.ResourceStorage))));
}

[Test]
public void AFullStorage_InAVesselWithNoHold_NamesNothing()
{
    var snapshot = WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryA, Room(RoomWait.StorageFull))) with { Hold = null };
    Assert.That(Subject(snapshot, DefaultVessel.FactoryA), Is.Null);
}

[Test]
public void AMakerStoppedByAFullStorage_NamesTheMainHold()
{
    // Fixture: ARoomShortOfHydrogen_WhoseOnlyMakerIsStoppedByAFullStorage_SaysStorageIsFull, under WithFullHold.
    Assert.That(Subject(WithFullHold(snapshot), DefaultVessel.ReactorA), Is.EqualTo(WaitSubject.OfStorage(DefaultVessel.ResourceStorage)));
}

[Test]
public void HeldOrders_NameTheOrderList()
{
    var snapshot = WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryA, Room(RoomWait.OrdersHeld)));
    Assert.That(Subject(snapshot, DefaultVessel.FactoryA), Is.EqualTo(WaitSubject.Orders));
}

[Test]
public void AMinedMaterialNobodyBrings_NamesTheLaunchPad()
{
    // Fixture: AFactoryShortOfWhatNoReactorCanMakeNow_SaysWhatTheReactorsNeed (the reactor reads MINING ONLY).
    Assert.That(Subject(engine.Snapshot, DefaultVessel.ReactorA), Is.EqualTo(WaitSubject.LaunchPad));
}

[Test]
public void ABusyFactoryThatWillMakeTheParts_IsNamed()
{
    // Fixture: AFactoryShortOfParts_ABusyFactoryWillMake_NamesThatFactory, after one more tick.
    Assert.That(Subject(engine.Snapshot, DefaultVessel.FactoryB), Is.EqualTo(WaitSubject.OfFacility(DefaultVessel.FactoryA)));
}

[Test]
public void TwoRoomsWaitingOnEachOther_EachNamesTheOther()
{
    // Fixture: TwoRoomsWaitingOnEachOther_AreNamed.
    Assert.That(Subject(snapshot, DefaultVessel.ReactorA), Is.EqualTo(WaitSubject.OfFacility(DefaultVessel.FactoryA)));
    Assert.That(Subject(snapshot, DefaultVessel.FactoryA), Is.EqualTo(WaitSubject.OfFacility(DefaultVessel.ReactorA)));
}

[Test]
public void ReactorsMakingSomethingFirst_NameAReactorWithABatch()
{
    // Fixture: TechnicalMaterialsBehindMetal().
    var snapshot = TechnicalMaterialsBehindMetal().Snapshot;
    var named = Subject(snapshot, DefaultVessel.FactoryA)!;
    var reactor = snapshot.Executors.Single(e => e.Id == named.Facility);
    Assert.That(named.Kind, Is.EqualTo(WaitSubjectKind.Facility));
    Assert.That(reactor.Type, Is.EqualTo(FacilityType.MatterReactor));
    Assert.That(reactor.Room!.Kits, Is.GreaterThan(0));
}

[Test]
public void ReactorsNeedingASource_NameAReactorThatWaitsForIt()
{
    // Fixture: AFactoryShortOfWhatNoReactorCanMakeNow_SaysWhatTheReactorsNeed, after the tick.
    var named = Subject(engine.Snapshot, DefaultVessel.FactoryA)!;
    var reactor = engine.Snapshot.Executors.Single(e => e.Id == named.Facility);
    Assert.That(reactor.Type, Is.EqualTo(FacilityType.MatterReactor));
    Assert.That(reactor.Room!.Wait, Is.EqualTo(RoomWait.MissingMaterial));
}

[TestCase(RoomWait.NoLoadRule)]
[TestCase(RoomWait.SourceNotNamed)]
[TestCase(RoomWait.NoOrderedWorkRule)]
[TestCase(RoomWait.NoPower)]
[TestCase(RoomWait.WaitingForDelivery)]
[TestCase(RoomWait.ChangingOver)]
[TestCase(RoomWait.None)]
public void AWaitOnlyItsProgramCanEnd_OrAnyOtherWait_NamesNothing(RoomWait wait)
{
    var snapshot = WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryA, Room(wait)));
    Assert.That(Subject(snapshot, DefaultVessel.FactoryA), Is.Null);
}
```

- [ ] **Step 2: Run to see them fail.**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~WaitTextTests"`
  Expected: compile failure, because `WaitText.Reading`, `WaitReading` and `WaitSubject` are not defined.
- [ ] **Step 3: Add `WaitSubject.cs` and `WaitText.Reading`** per the Interfaces block and the table. The doc comment on `WaitSubject` says why the subject travels with the words: a second lookup of "what the wait meant" in the shell would be a second reading that drifts from the sentence (the class remarks' "one place for every sentence"). It also says why the program waits name nothing: the PROGRAM button is already above WAIT.
- [ ] **Step 4: Run the WaitText tests and then the whole Core suite.**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow"`
  Expected: all pass. The existing sentence tests prove that no wording moved.
- [ ] **Step 5: Add `WaitText.Reading` to the `WaitText` bullet** in `src/Dimenship.Core/CLAUDE.md` (*Projections*): it names its subject by the table's rule.
- [ ] **Step 6: Commit.**
  `git commit -m "feat: a room's wait names the storage, order list, launch pad or facility it is about"`

### Task 3: The inspector offers a button to what a wait names

**Files:**
- Modify: `src/Dimenship.Core/Presentation/RoomReport.cs:50-80`
- Modify: `dimenship/scripts/ui/panels/RoomControls.cs` (constructor and `Refresh`)
- Modify: `dimenship/scripts/ui/Labels.cs` (one caption method)
- Test: `tests/Dimenship.Core.Tests/Presentation/WaitTextTests.cs`

**Interfaces:**
- Consumes: `WaitText.Reading`, `WaitSubject` (Task 2).
- Produces: `RoomReport.WaitSubject { get; init; }` (`WaitSubject?`), and `Labels.WaitSubject(WaitSubject subject, WorldSnapshot snapshot) → string`.

- [ ] **Step 1: Write the failing test.**

```csharp
[Test]
public void ARoomsReport_CarriesWhatItsWaitNames()
{
    var snapshot = WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryA, Room(RoomWait.StorageFull)));
    var report = RoomReport.For(snapshot, Shipped.Catalog, DefaultVessel.FactoryA)!;
    Assert.That(report.Wait, Is.EqualTo("STORAGE FULL"));
    Assert.That(report.WaitSubject, Is.EqualTo(WaitSubject.OfStorage(DefaultVessel.ResourceStorage)));
}
```

- [ ] **Step 2: Run it to see it fail.** It fails to compile until `RoomReport.WaitSubject` exists.
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~ARoomsReport_CarriesWhatItsWaitNames"`
- [ ] **Step 3: Implement.**
  - `RoomReport.For` calls `WaitText.Reading` once and sets both `Wait` (its `Text`) and `WaitSubject`.
  - `Labels.WaitSubject` captions: Storage `INSPECT {storage label, upper}` (the label the inspector's storage head shows); Facility `INSPECT {snapshot.LabelOf(id), upper}`; Orders `SHOW ORDERS`; LaunchPad `Labels.GoToLaunchPad`.
  - `RoomControls` gains a `Button` directly under the WAIT row: `ShellTheme.ApplyGlass`, `FocusMode = None`, `TextOverrunBehavior = TrimEllipsis`, `ClipText = true`, and the caption as its `TooltipText`. It is hidden when `report.WaitSubject` is null.
  - A press dispatches on the subject held at the last `Refresh`: Storage `context.Actions.SelectionChanged(new GraphSelection(GraphNodeKind.Storage, id.Value))`; Facility the same with `GraphNodeKind.Executor`; Orders `SelectionChanged(null)`, which is ORDERS; LaunchPad `context.Actions.GoToLaunchPadRequested()`.
  - The class doc comment gains a sentence: the button is the wait's own subject (UX-05), never a second guess at it.
- [ ] **Step 4: Run the fast suites and build the Godot assembly.**
  Run: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"`, then `dotnet build dimenship/Dimenship.csproj -nologo -v q`
  Expected: all pass, then `Build succeeded` with 0 warnings.
- [ ] **Step 5: Owner looks.** In a Sandbox:
  - Hold an order: the room reads ORDERS HELD and SHOW ORDERS opens the list.
  - Order a bulkhead with no Matter Mix: the reactor reads MINING ONLY and GO TO LAUNCH PAD selects a pad.
  - Fill the hold (Debug → Advance 1 hour): STORAGE FULL offers INSPECT RESOURCE STORAGE, and the graph's halo moves to it.
  - The side zone does not widen at any of these.
- [ ] **Step 6: Note it in `dimenship/scripts/ui/CLAUDE.md`'s inspector bullet** (a room's STATUS … WAIT list): under WAIT, a button to `RoomReport.WaitSubject`.
- [ ] **Step 7: Commit.**
  `git commit -m "feat: a room's wait offers a button to the storage, orders, pad or facility it names"`

### Task 4: An unbuilt card stays readable and says whether BUILD would be accepted now

**Files:**
- Create: `src/Dimenship.Core/Presentation/BuildVerdict.cs`
- Test: `tests/Dimenship.Core.Tests/Presentation/BuildVerdictTests.cs`
- Modify: `dimenship/scripts/ui/focus/ExecutorCard.cs` (constructor, `BuildBody`, the `Unplanned` branch of `Refresh`)
- Modify: `dimenship/scripts/ui/focus/BaseGraphFocus.cs:306` (pass the planner)
- Modify: `dimenship/scripts/ui/focus/NodeCard.cs:195-290` (`ApplyDimming`, doc comments)
- Modify: `dimenship/scripts/ui/StageIcons.cs:79` (the comment naming `SELECT TO BUILD`)
- Modify: `dimenship/scripts/ui/focus/CLAUDE.md` (the unbuilt-card bullets), `src/Dimenship.Core/CLAUDE.md` (*Projections*, beside `BuildQuote`)

**Interfaces:**
- Consumes: `BuildQuote.For(OrderPlan, WorldSnapshot, ContentCatalog)`, `ConstructionOrder.For(FacilityArchetype, ExecutorId, StorageId)`, and `ShellContext.PlanOrder : Func<OrderRequest, OrderPlan>`.
- Produces:
  - `public enum BuildVerdictKind { Ready, Short, NeedsMining, Refused }`
  - `public sealed record BuildVerdict(BuildVerdictKind Kind, ItemId? Item)` with `public static BuildVerdict Of(BuildQuote quote)`.
  - The rules, first that holds: a non-null `Refusal` → `Refused`, no item; else the first of `Short` → `Short` with its item; else the first of `Raws` with `NeedsMining` → `NeedsMining` with its item; else `Ready`, no item. `Notes` do not move the verdict; the inspector shows them.
  - `protected void NodeCard.KeepLegible(Control control)`: a control that stays at full alpha when the card is unbuilt. The header is kept automatically.

- [ ] **Step 1: Confirm owner decisions 3 and 4.** If 3 is declined, skip Steps 7 and 8.
- [ ] **Step 2: Write the failing tests.** Build quotes positionally: `new BuildQuote(slot, unit, null, fromHold, shortList, 0) { Raws = …, Refusal = … }`, over `DefaultVessel` items.

```csharp
[Test] public void ARefusedQuote_IsRefused_EvenWhenItIsAlsoShort()
    // Short = [Component ×2], Refusal = "x" → new BuildVerdict(BuildVerdictKind.Refused, null)
[Test] public void AQuoteShortOfItems_NamesTheFirstShortage()
    // Short = [Component, TechnicalMaterials] → (Short, DefaultVessel.Component)
[TestCase(RawSource.MineOnly)] [TestCase(RawSource.MineOrWait)]
public void AQuoteWhoseRawNeedsMining_NamesIt(RawSource source)
    // Raws = [RawNeed(MatterMix, 250_000, 0, source)] → (NeedsMining, DefaultVessel.MatterMix)
[Test] public void AQuoteShortOfItems_SaysShort_BeforeMining()
    // Short = [Component] and a MineOnly raw → (Short, DefaultVessel.Component)
[Test] public void AQuoteWhoseRawsTheReactorsMake_IsReady()
    // Raws = [RawNeed(BasicMetals, 800_000, 0, RawSource.Reactors), RawNeed(Hydrogen, 1, 1, RawSource.InStorage)] → (Ready, null)
[Test] public void AQuoteWithOnlyNotes_IsReady()
    // Notes = ["WILL OVERFILL STORAGE"] → (Ready, null)
```

- [ ] **Step 3: Run them to see them fail.**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~BuildVerdictTests"`
  Expected: compile failure, because `BuildVerdict` is not defined.
- [ ] **Step 4: Implement `BuildVerdict.Of`** per the rules. Its doc comment says why it exists: comparing three slots took three selections. It also says why a shortage reads before mining: a shortage is what the order waits on, while mining is how the rest arrives.
- [ ] **Step 5: Run the Core suite.**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow"`
  Expected: all pass.
- [ ] **Step 6: Draw the verdict on the card.**
  - `ExecutorCard`'s constructor takes `Func<OrderRequest, OrderPlan> planOrder`, and `BaseGraphFocus` passes `_context.PlanOrder`. The constructor keeps the slot's `ConstructionOrder` (it already finds the archetype for `_buildable`).
  - The `Unplanned && _buildable` branch replaces `SELECT TO BUILD` with the verdict of `BuildQuote.For(planOrder(order.Request), snapshot, catalog)`:
    - `Ready`: no icon, `READY TO BUILD`, `StateOk`.
    - `Short`: the item's icon and `SHORT`, `StateWarn`.
    - `NeedsMining`: the item's icon and `MINING ONLY`, `StateWarn`.
    - `Refused`: `status/blocked` and `CANNOT BUILD`, `StateFault`, with the refusal as the card's tooltip.
  - Every other phase sets the row back to `TextDim`. If `IconRow` has no tint setter, add `SetTint(Color)` beside `Set`.
  - No new row: the unbuilt card has no program button, so the cell's height is unchanged.
- [ ] **Step 7: Fade all but the header and the phase line.** `NodeCard.ApplyDimming` modulates the badge and each child of the body's column and of `_body`, except the header and the controls passed to `KeepLegible`. `ExecutorCard.BuildBody` calls `KeepLegible(_detail)`. The frame stays unmodulated, as before.
- [ ] **Step 8: Record the reversal.** Rewrite `NodeCard.SetBuilt`'s and `ApplyDimming`'s comments and the `focus/CLAUDE.md` bullets ("applied to a card's contents at once", "SELECT TO BUILD"). The unbuilt card's name and phase line read at full strength (UX-07, the owner's decision of the date the plan ran), so a slot reads as unbuilt by its dashed outline, its faded readings and its phase word. Replace `SELECT TO BUILD` with the four verdict words in the notes and in `StageIcons`' comment. Add `BuildVerdict` to the Core notes' *Projections*, beside `BuildQuote`.
- [ ] **Step 9: Run the fast suites and build the Godot assembly.**
  Run: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"`, then `dotnet build dimenship/Dimenship.csproj -nologo -v q`
  Expected: all pass, then `Build succeeded` with 0 warnings.
- [ ] **Step 10: Owner looks.** Open a new Campaign and a Sandbox, at 100% and at the maximum interface scale, with the backdrop on and off. Each unbuilt slot's name and phase should read at a glance. A slot with what it needs reads READY TO BUILD, one without reads SHORT or MINING ONLY with the item's icon, and no card outgrows its cell. Then run the demo's first beats, with nothing else running, to see that its route still works.
- [ ] **Step 11: Commit.**
  `git commit -m "feat: an unbuilt card keeps its name and phase readable and says whether it can be built now"`

## Finish

- [ ] Run `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"` and `dotnet build dimenship/Dimenship.csproj -nologo -v q` once more on the branch tip. Expect all suites passing and the assembly building with no warnings.
- [ ] Set this plan's `Status:` to Built.
- [ ] With the owner's go-ahead, tick #80's **Done when** boxes and close it, quoting the four commits.
