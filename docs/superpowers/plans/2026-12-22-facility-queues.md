# Production Is Queued at the Facility: Implementation Plan

Status: Built, 2026-12-22 (not yet: the export and the rehearsal, which wait for the owner)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The player queues production from the facility that makes it, manages every order in the inspector, and the Operations tab goes.

**Architecture:** An engine-free `MakeHereModel` replaces `OrderComposerModel`: one facility, one recipe, whole runs. One new control, `OrderCards`, draws orders in three places: a facility's queue, a slot, and the inspector with nothing selected. New code is added beside Operations first (Tasks 1 to 5) and Operations is deleted last (Task 6), so every commit builds and plays.

**Tech Stack:** C# / .NET 8, Godot 4.7.1 (C#), NUnit 4.5.1, a throwaway GDScript smoke.

**Spec:** `docs/superpowers/specs/2026-12-22-facility-queues-design.md`

## Why

The owner sees Operations as a way to queue production, and asked for that to happen at the facility. The tab also repeats the inspector's BUILD, and it hides the vessel.

## Global Constraints

- The kernel's rules, the save format and content do not change. Only `OrderRow` and `AssemblyProgress` grow.
- Nothing in the inspector asks for more than 320 px: names are cut with a tooltip, sentences wrap.
- Controls are recycled by order id. A snapshot never rebuilds a control under the pointer or touches an open picker.
- One primary command at rest per panel: MAKE HERE or BUILD. Everything on an order card is `ApplyGlass` or secondary, except CONFIRM CANCEL.
- A card's head is not a `Button`. BUILD, CONFIRM BUILD, ASSEMBLE and CONFIRM ASSEMBLE keep their words, because `PresenterHands.Button` matches by prefix.
- Colours from `ShellPalette`, looks from `ShellTheme`, refusals from `Labels.Refusal`.
- An accepted command delivers a snapshot on the next frame, paused or not. Any other press (arming, BACK, opening a card, a refusal) redraws by itself.
- XML doc comments say why and name the failure they prevent. Comments moved with code are kept.
- Tests: `--filter "TestCategory!=Slow"` only. The export and the rehearsal wait for the owner's yes.
- Commit on `master`, `feat:` / `docs:` and a lowercase behaviour sentence, a prose body, and the session's attribution lines. Commit the `.uid` Godot writes for each new script.

## Review Focus

1. **The top order is cancelled or finishes while the pointer is on its card**: the next card slides up closed and unarmed, so a second click cancels nothing. Task 3 smoke.
2. **A snapshot arrives while a quantity is being typed**: the typed text stays. Task 4 smoke, with the game running.
3. **Enter in the quantity box, then Space**: the game pauses. The box must give up the focus. Task 4 smoke.
4. **The rehearsal clicks the label "Launch Pad 1"** and takes the first match in any case, so `FOR LAUNCH PAD 1` must not come before the graph's card. Task 3 smoke.
5. **A quantity of nothing, or of a run and a bit**: one run, and two runs. Task 2 test.

## The smoke

`dimenship/` has no test project, so its tests are GDScript smokes in the session scratchpad, not committed. Take the harness (`_initialize`, `frames`, `all_nodes`, `visible_labels`, `button`, `click`, `card`) from Task 7, Step 1 of `docs/superpowers/plans/2026-10-11-playable-inspector-and-move-control.md`, and `fill`, `check` and the run command from "The smoke" in `docs/superpowers/plans/2026-12-22-command-buttons.md`. Add:

```gdscript
# An order card's place, name and progress labels are direct children of its head.
func head(place):
	for l in visible_labels(place):
		if l.text == place:
			return l.get_parent()
	return null

func press_head(place):
	var ev = InputEventMouseButton.new()
	ev.button_index = MOUSE_BUTTON_LEFT
	ev.pressed = true
	head(place).emit_signal("gui_input", ev)
	await frames(3)

func press(text):
	button(text).emit_signal("pressed")
	await frames(3)
```

Passing means every line reads `SMOKE PASS` and there is no `ERROR`. **The shell saves the owner's layout.** Copy `$APPDATA/Godot/app_userdata/Dimenship/layout.json` and `settings.json` to the scratchpad before the first run and put them back after the last one. A smoke starts with no `layout.json` unless it says otherwise, and the game starts paused.

---

### Task 1: The readings the screens need

**Files:**
- Modify: `src/Dimenship.Core/Presentation/OrderList.cs`, `src/Dimenship.Core/Presentation/RecipeOrder.cs`
- Test: `tests/Dimenship.Core.Tests/Presentation/OrderProjectionsTests.cs`, `RoomReportTests.cs`, `RecipeOrderTests.cs`

**Interfaces:**
- Produces:

```csharp
// OrderRow gains, as an init property: the label of the unbuilt slot its goods go to, or null.
public string? Slot { get; init; }

// OrderList: the rows with an unfinished job in this room, in the order given.
public static IReadOnlyList<OrderRow> At(IReadOnlyList<OrderRow> rows, ExecutorId room);

// RecipeOrder.Progress reads the active order with the lowest Place; Orders counts them all.
public readonly record struct AssemblyProgress(int Done, int Total, int Orders)
{
    public string Words { get; }
}
```

- [ ] **Step 1: Write the failing tests.**

```csharp
// OrderProjectionsTests
AnOrderForASlot_NamesTheSlot_WhetherItBuildsItOrPreparesIt
    // Dock A's build order, then a prepared Reactor Beta's SpacePreparation.RemainderRequest, then 16 components
    Assert.That(OrderList.For(engine.Snapshot, Shipped.Catalog).Select(r => r.Slot),
        Is.EqualTo(new[] { "Launch Pad 1", "Reactor Beta", null }));

// RoomReportTests
OrdersAtARoom_AreThoseWithUnfinishedWorkThere_InRankOrder
    // a component order at Factory Alpha, a basic_metals order (recipe synthesize_basic) at Reactor Alpha, a second component order
    Assert.That(OrderList.At(rows, DefaultVessel.FactoryA).Select(r => r.Id), Is.EqualTo(new[] { first.Id, third.Id }));
    // advance until the first order's jobs are all made: it leaves the factory's list

// RecipeOrderTests
Progress_WithTwoOnOrder_CountsBoth_AndReadsTheOneRankedFirst
    // two robot_frame orders (three jobs each, where a bot has one); run until the first order's first job is made;
    // then rank the second order to place 0
    Assert.That(progress.Orders, Is.EqualTo(2));
    Assert.That(progress.Done, Is.EqualTo(0));   // the order now ranked first has made nothing

[TestCase(0, 2, 1, "ASSEMBLING · STEP 1 OF 2")]
[TestCase(2, 2, 1, "ASSEMBLING · STEP 2 OF 2")]
[TestCase(0, 2, 2, "2 ORDERED · STEP 1 OF 2")]
[TestCase(0, 0, 1, "ASSEMBLING")]
AssemblyProgress_SaysTheStep_AndHowManyAreOrdered(int done, int total, int orders, string words)
```

- [ ] **Step 2: Run them.** `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow"`. Expected: does not compile, `OrderRow` has no `Slot`.
- [ ] **Step 3: Implement.** `Slot` is `SlotOf(snapshot, order)?.Label`. `RecipeOrder.UnderWay` keeps its meaning. Move the step wording out of `LoadoutStrip.SetAssemble` into `Words` and call it there.
- [ ] **Step 4: Run them.** Expected: PASS, and `dotnet build dimenship/Dimenship.csproj` succeeds.
- [ ] **Step 5: Commit** `feat: an order says which slot it is for, and a bot's progress says how many are ordered`.

---

### Task 2: The engine-free models

**Files:**
- Create: `src/Dimenship.ShellModel/MakeTargets.cs`, `MakeHereModel.cs`, `QueuingHold.cs`, `OrderMoves.cs`
- Modify: `tests/Dimenship.ShellModel.Tests/Vessel.cs` (add `MakeHereModel MakeHere()`, bound as `OrderComposer()` is)
- Test: `tests/Dimenship.ShellModel.Tests/MakeHereModelTests.cs`, `QueuingHoldTests.cs`, `OrderMovesTests.cs`

**Interfaces:**
- Consumes: `OrderRow` (Task 1).
- Produces:

```csharp
/// PerRun is one run's output in milli-units.
public sealed record MakeTarget(SchematicId Recipe, ItemId Item, string Label, long PerRun);

public static class MakeTargets
{
    public static IReadOnlyList<MakeTarget> For(ContentCatalog catalog, Scenario scenario, FacilityType kind, Func<ItemId, string> label);
}

/// A button's two seconds of QUEUING after an order is placed.
public sealed class QueuingHold
{
    public const long HoldMs = 2_000;
    public OrderId? Order { get; }          // the order placed, while the hold lasts
    public bool Active { get; }
    public void Start(OrderId order);
    public bool Advance(long ms);           // true on the call that ends it
    public bool End();                      // true when it was active
}

public sealed class MakeHereModel
{
    public MakeHereModel(Func<FacilityType, IReadOnlyList<MakeTarget>> targets);
    public Func<OrderRequest, OrderPlan>? Planner { get; set; }
    public Func<OrderPlan, CommandResult>? Placer { get; set; }

    public ExecutorId? Facility { get; }
    public IReadOnlyList<MakeTarget> Targets { get; }   // the shown facility's
    public int Index { get; }
    public MakeTarget? Target { get; }
    public long Quantity { get; }                       // milli-units, always whole runs
    public OrderPlan? Plan { get; }
    public string? Refused { get; }                     // the kernel's words for the last placing
    public bool Replanned { get; }
    public QueuingHold Queuing { get; }

    public bool Show(ExecutorId facility, FacilityType kind);  // true when the facility changed
    public void Select(int index);                             // back to one run
    public void SetQuantity(long milliUnits);                  // up to a whole run, at least one
    public void Refresh();                                     // plans again
    public CommandResult? Place();                             // null when nothing was sent
}

public static class OrderMoves
{
    /// The place that moves `order` past its neighbour in `list`: up is -1, down is +1. Null at the end of the list.
    public static int? Past(IReadOnlyList<OrderRow> list, OrderId order, int by);
}
```

- [ ] **Step 1: Write the failing tests** on the shipped vessel. The label function is `item => item.Value`.

```csharp
AFactory_OffersItsRecipes_WithoutBotsOrConstructionUnits
    Assert.That(factory.Select(t => t.Item.Value), Is.EqualTo(new[] { "component", "module", "robot_frame", "bulkhead" }));
    Assert.That(factory[0].PerRun, Is.EqualTo(16_000));
AReactor_OffersEachSourceByName
    Assert.That(reactor.Select(t => t.Label), Is.EquivalentTo(new[] { "basic_metals from matter_mix",
        "basic_metals from hydrogen", "basic_metals from scrap", "technical_materials" }));

[TestCase(0, 16_000)] [TestCase(5_000, 16_000)] [TestCase(16_000, 16_000)] [TestCase(16_001, 32_000)]
AQuantity_IsRoundedUpToWholeRuns(long asked, long made)

AnOrder_NamesThisFacilityAndRecipe_AndMakesTheWholeAmount_WhateverStorageHolds
    // 20 components put in the main hold first; ask 16
    Assert.That(order.Jobs.Single().Room, Is.EqualTo(factoryA));   // and Runs is 1
WorkElsewhere_StaysInThePlan_WhileTheGoodItselfIsMadeHere
    // ReadyHull, Factory Beta commissioned and shown, 40 bulkheads: the bulkhead job's room is Factory Beta
ASecondPress_WhileQueuing_PlacesNothing_AndAfterTwoSecondsPlacesAnother
    // Place accepted; Place null, one order; Queuing.Advance(2_000) true; Refresh; Place accepted, two orders
ChangingTheQuantity_WhileQueuing_StillPlacesNothing
AChangedPlan_IsShown_AndPlacesNothing_AndDoesNotQueue
    // port OrderComposerModelTests.Approve_PlansAgainFirst...: Replanned true, Queuing.Active false
ARefusedPlan_IsNotSent_AndDoesNotQueue                         // Planner stubbed to return a Refusal
AnotherFacility_EndsQueuing_AndKeepsTheItemAndQuantityOfItsKind
    // bulkhead ×3 at factory_a, then reactor_a (its own first item, one run), then factory_b: bulkhead ×3

// QueuingHoldTests
TheHold_LastsTwoSeconds_AndEndsOnce     // Advance(1_999) false and Active; Advance(1) true; Advance(1) false; Order null

// OrderMovesTests: orders 0 and 2 at the factory, order 1 at the reactor
UpInAFacilitysQueue_PassesTheNeighbourShown_AndTheOrdersBetween
    // execute RankOrder(third.Id, Past(rows, third.Id, -1)!.Value); the ranking is third, first, second
DownInAFacilitysQueue_LandsUnderTheNeighbourShown              // first moves down: second, third, first
TheEndsOfTheList_HaveNowhereToGo                               // Past is null for the top up, the last down, an unknown id
```

- [ ] **Step 2: Run them.** `dotnet test tests/Dimenship.ShellModel.Tests --filter "TestCategory!=Slow"`. Expected: does not compile.
- [ ] **Step 3: Implement.**
  - `MakeTargets.For` reads `scenario.UnlockedSchematics` in order, keeps those of `kind`, and drops an item that is a `Bot` or some catalog archetype's `ConstructionUnit`. It names a source by `RecipeWords.Of` under the rule `ComposerTargets.Produce` has today: a recipe by request only, or a reactor's good with more than one unlocked recipe.
  - The request is `new OrderRequest(new ItemAmount(item, Quantity), Recipe: recipe, Rooms: { [recipe] = Facility })`.
  - `Place` follows `OrderComposerModel.Approve`, `ReadsTheSame` included, with `Queuing.Active` where `ApproveLocked` was. An accepted order starts the hold with `CommandAccepted.Order`.
  - The item and quantity are kept per `FacilityType` inside the model.
- [ ] **Step 4: Run them.** Expected: PASS.
- [ ] **Step 5: Commit** `feat: a facility can be asked for whole runs of what it makes, once per press`.

---

### Task 3: One order card, for a slot and for nothing selected

**Files:**
- Create: `dimenship/scripts/ui/panels/OrderCards.cs`
- Modify: `dimenship/scripts/ui/panels/FacilityInspectorPanel.cs`, `FacilityInspectorPanel.Space.cs`, `dimenship/scripts/ui/ShellRoot.cs` (`Defaults`)

**Interfaces:**
- Consumes: `OrderRow.Slot`, `OrderList.At`, `OrderMoves.Past`, `SubjectGate`, `ConfirmRow`.
- Produces:

```csharp
/// What a card shows closed: this facility's unfinished jobs, or the order's status. AlwaysOpen has no closed state.
public enum OrderCardRest { Jobs, Status, AlwaysOpen }

public sealed partial class OrderCards : VBoxContainer
{
    public OrderCards(ShellContext context, OrderCardRest rest);

    /// `rows` are the cards. UP and DOWN trade places within `among`: `rows` itself, or the whole ranking for a slot.
    public void Refresh(WorldSnapshot snapshot, IReadOnlyList<OrderRow> rows, IReadOnlyList<OrderRow> among,
        ExecutorId? facility = null, OrderId? outlined = null);

    /// Closes the open card, disarms its cancel and forgets the refusal: another selection, or hidden.
    public void Reset();
}
```

- [ ] **Step 1: Write the smoke.** Paused, no `layout.json`.

```gdscript
check("a new layout opens on orders", visible_labels("NO ORDERS YET. SELECT A FACTORY OR A REACTOR").size() == 1)
await click(card("LAUNCH PAD 1")); await press("BUILD"); await press("CONFIRM BUILD")
check("the slot shows its order open", head("#1") != null and button("CANCEL ORDER") != null and button("VIEW ORDER") == null)
# Prepare Reactor Beta and ORDER BULKHEADS, then clear the selection: shell's graph empty press, or SelectionChanged(null)
check("orders name their slots", visible_labels("FOR LAUNCH PAD 1").size() == 1 and visible_labels("FOR REACTOR BETA").size() == 1)
check("closed cards have no buttons", button("UP") == null)
await press_head("#2"); check("a press opens one card", button("UP") != null and button("DOWN").disabled)
await press("UP");      check("up moves it, paused", head("#1").get_child(1).text == "BULKHEADS")
await press("HOLD");    check("held", button("RELEASE") != null)
await press("CANCEL ORDER"); check("armed", button("BACK") != null and button("UP") == null)
check("confirm is not red", fill(button("CONFIRM CANCEL")) == "58A6D9")
await press("BACK");    check("back", button("CANCEL ORDER") != null)
await press("CANCEL ORDER"); await press_head("#1"); await press_head("#1")
check("closing disarms", button("CONFIRM CANCEL") == null)
await press("CANCEL ORDER"); await press("CONFIRM CANCEL")
check("the next card slides up closed", head("#1") != null and head("#2") == null and button("CANCEL ORDER") == null)
check("the graph's card is found first", first_label_containing("launch pad 1") is under the graph's ExecutorCard)
```

Write the last check as `PresenterHands.Label` searches: the first visible label in `all_nodes` order whose lowered text contains the words, whose ancestors include a node with script `ExecutorCard.cs`.

- [ ] **Step 2: Run it.** Expected: FAIL from the first line.
- [ ] **Step 3: Implement `OrderCards`** from `OperationsFocus`'s `NewCard`, `Fill`, `FillJobs`, `StatusColour`, `PressCancel` and `Issue`, copied (Task 6 deletes the originals). What differs:
  - The head is an `HBoxContainer` with a pointing-hand cursor and `MouseFilter.Pass`, so the wheel still scrolls: the place (`#1`, `Value`), the name without its place (`Labels.Plural` in capitals; cut, whole in the tooltip), the progress, and `HELD` when held.
  - Under it, `FOR {SLOT}`. With `Status` at rest the status joins that line: `FOR LAUNCH PAD 1 · MAKING`, or the status alone.
  - A job line counts `1/2 RUNS`. Closed with `Jobs`, it lists only `facility`'s unfinished jobs, by `Labels.Recipe` for a reactor and `Labels.Makes` otherwise. Open, it lists every job with its facility.
  - Open adds the status, UP, DOWN, HOLD or RELEASE, and the cancel's `ConfirmRow` on a row of its own. All four in one row do not fit 320 px.
  - UP and DOWN send `RankOrder(id, OrderMoves.Past(among, id, ±1).Value)` and are disabled where it is null.
  - `outlined` is drawn with `ShellTheme.Block(..., highlighted: true)`.
- [ ] **Step 4: Use it in the inspector.** With nothing selected: `Head("ORDERS", "TOP GETS MATERIAL FIRST", null)`, the cards with `Status`, and with none the wrapped line `NO ORDERS YET. SELECT A FACTORY OR A REACTOR TO MAKE SOMETHING.` A slot with `ConstructionProgress.ActiveOrder` or `SpacePreparation.Order` shows that order with `AlwaysOpen` where VIEW ORDER was. Both instances are built once in `OnMount`, shown through a `_show…` flag as `_showPad` is, and `Reset` when the selection changes.
- [ ] **Step 5:** `ShellRoot.Defaults` names `FacilityInspectorId` where it named `EnergyBudgetId`.
- [ ] **Step 6: Run the smoke.** Expected: PASS on every line.
- [ ] **Step 7: Commit** `feat: the inspector lists every order, and a slot shows its own`.

---

### Task 4: MAKE HERE, and the facility's queue

**Files:**
- Create: `dimenship/scripts/ui/panels/MakeControls.cs`
- Modify: `dimenship/scripts/ui/panels/FacilityInspectorPanel.cs`, `RoomControls.cs` (its ORDERED WORK list goes), `dimenship/scripts/ui/ShellContext.cs`, `ShellRoot.cs` (`ClearParkedSession`)

**Interfaces:**
- Consumes: `MakeHereModel`, `QueuingHold` (Task 2), `OrderCards` (Task 3).
- Produces: `MakeControls(ShellContext context)` with `Refresh(WorldSnapshot snapshot, ExecutorState executor)` and `Reset()`; `ShellContext.MakeHere` (`MakeHereModel?`), kept there as `MissionMonitor` is, because the inspector is freed when the side panel changes. A jump sets it null.

- [ ] **Step 1: Write the smoke.** Paused, Factory Alpha selected.

```gdscript
check("a factory makes and queues", button("MAKE HERE") != null and visible_labels("QUEUE").size() == 1 and visible_labels("EMPTY").size() == 1)
check("one run at first", qty().value == 16 and qty().get_line_edit().text.begins_with("16"))
type_qty("20")                               # text_submitted on the line edit
check("a typed amount is a whole run", qty().value == 32)
check("the box gives up the focus", root.gui_get_focus_owner() == null)
await press("MAKE HERE")
check("queuing, paused", button("QUEUING") != null and button("QUEUING").disabled and head("#1") != null)
check("jobs count runs", visible_labels("0/2 RUNS").size() == 1)
await create_timer(2.3).timeout
check("make again", button("MAKE HERE") != null and not button("MAKE HERE").disabled)
await press("MAKE HERE"); check("a second order", head("#2") != null)
await click(card("REACTOR ALPHA")); check("another facility is not queuing", button("MAKE HERE") != null)
await click(card("FACTORY ALPHA")); check("the quantity is remembered", qty().value == 32)
await press("ALL ORDERS"); check("all orders", visible_labels("TOP GETS MATERIAL FIRST").size() == 1)
await click(card("HYDROGEN EXTRACTOR")); check("the extractor makes nothing to order", button("MAKE HERE") == null)
# Running: focus the line edit, set its text to "48", let 3 ticks pass: the text is still "48".
# Open the picker's popup, let 3 ticks pass: it is still visible.
```

`qty()` finds the visible `SpinBox`. Take the extractor card's title from the scenario.

- [ ] **Step 2: Run it.** Expected: FAIL from the first line.
- [ ] **Step 3: Implement `MakeControls`,** top to bottom: `MAKE` with an `OptionButton`, `QTY` with a `SpinBox`, the material lines, MAKE HERE, then the heading `QUEUE` with a small `ALL ORDERS` (`ApplyGlass`) at its right, and `OrderCards` with `Jobs`, or `EMPTY` in `Note`.
  - The `SpinBox` works in whole units: `MinValue` and `CustomArrowStep` are one run, `Step` is 1, or 0.01 when a run is not whole units (technical materials, 1.25 kg), `MaxValue` 1,000,000, suffix `Labels.UnitSuffix`, `UpdateOnTextChanged` false. `ValueChanged` sends `(long)Math.Round(value * 1000)` to `SetQuantity` and writes the model's answer back with `SetValueNoSignal`. It is written only when it differs and its line edit has no focus. A submitted text releases the focus.
  - Material lines: each `Plan.Raws` as quantity, item and `WaitText.Raw`, in `StateWarn` for the two mining sources; each `Uses` no raw covers; each `Shortages` as `WILL WAIT FOR …`, as `FacilityInspectorPanel.Quote` words it; `ALSO MAKES {Labels.Pieces} · {FACILITY}` for each job in another room; `WaitText.Warnings` in `StateWarn`; the plan's refusal and `Refused` in `StateFault`, as `REFUSED: …`. `Replanned` shows `THE VESSEL CHANGED SINCE THIS WAS SHOWN. PRESS AGAIN TO ORDER THIS.` in `StateWarn`. The lines are recycled as `RoomControls.Lines` does.
  - The button is `ApplyPrimary` and never takes the focus. It reads `QUEUING`, disabled, while the hold is active, and is disabled with no plan or a refused one.
  - `_Process` runs only while the hold is active, advances it by `FrameClock.StepMs(delta)`, and redraws the button and the outline on the call that ends it.
- [ ] **Step 4: Place it.** In the column it stands between the rows and `RoomControls`, so STATUS, SETUP, POWER and RUN are above it and the program below. Shown for a built executor with a `Room` whose kind has targets. `ALL ORDERS` calls `SelectionChanged(null)`, then `InspectRequested()`.
- [ ] **Step 5: Run the smoke.** Expected: PASS on every line.
- [ ] **Step 6: Commit** `feat: production is queued at the facility that makes it, and the button says so`.

---

### Task 5: ASSEMBLE can be pressed again

**Files:**
- Modify: `dimenship/scripts/ui/focus/loadouts/LoadoutsFocus.cs`, `LoadoutStrip.cs`

**Interfaces:**
- Consumes: `QueuingHold`, `AssemblyProgress.Words`.
- Produces: `AssembleState` is `Hidden, Ready, Armed, Queuing, HangarFull` (`Assembling` goes). `SetAssemble(AssembleState, string?, AssemblyProgress?)` keeps its signature, and the progress line stands above the button in every state but `Hidden`, whenever there is a progress.

- [ ] **Step 1: Write the smoke.** Paused, Robotics, Extraction Bot.

```gdscript
await press("ASSEMBLE"); await press("CONFIRM ASSEMBLE")
check("queuing", button("QUEUING") != null and button("QUEUING").disabled)
check("one under way", visible_labels("ASSEMBLING · STEP 1").size() == 1)
await create_timer(2.3).timeout
check("rests unarmed", button("ASSEMBLE") != null and button("CONFIRM ASSEMBLE") == null)
await press("ASSEMBLE"); await press("CONFIRM ASSEMBLE")
check("two ordered", visible_labels("2 ORDERED · STEP 1").size() == 1)
# Choose the Evidence Bot at once: ASSEMBLE, not QUEUING, and no progress line.
# Back on the Extraction Bot, order four more: HANGAR FULL, disabled, under "6 ORDERED · STEP 1".
```

- [ ] **Step 2: Run it.** Expected: FAIL on `queuing`.
- [ ] **Step 3: Implement.** `RefreshAssemble` always passes the progress. The state is `Queuing` while the hold is active, else `HangarFull` (which disarms the gate), else `Armed` or `Ready`. An order under way no longer disarms. A placed order starts the hold. Choosing another template, and a jump, end it. `LoadoutsFocus._Process` advances it as `MakeControls` does.
- [ ] **Step 4: Run the smoke, then the demo's tests:** `dotnet test tests/Dimenship.ShellModel.Tests --filter "TestCategory!=Slow"`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: a second bot can be ordered while the first is being made`.

---

### Task 6: The Operations tab goes

**Files:**
- Delete: `dimenship/scripts/ui/focus/operations/` (the view, its `.uid` and `CLAUDE.md`), `src/Dimenship.ShellModel/OrderComposerModel.cs`, `ComposerTargets.cs`, `tests/Dimenship.ShellModel.Tests/OrderComposerModelTests.cs`, `Vessel.OrderComposer()`
- Modify: `ShellRoot.cs`, `ShellActions.cs`, `ShellContext.cs`, `focus/BaseGraphFocus.cs`, `focus/ExecutorCard.cs`, `Conditions.cs`, `panels/EventLogPanel.cs` (all under `dimenship/scripts/ui/`), `tests/Dimenship.ShellModel.Tests/ShellModelAssemblyTests.cs`
- Modify: every comment and document Step 5 finds

**Interfaces:**
- Consumes: everything above. Removes `ProcessesId`, `OperationsRequested`, `PendingOperationsTarget`, `OperationsComposer`.

- [ ] **Step 1: Check that no rule loses its test.** Every test in `OrderComposerModelTests` is either about BUILD mode, room picks or park and restore, which go, or has its counterpart in `MakeHereModelTests`. `RecyclingScrap_IsPlannedWithNoScrapAboard_AndSaysSo` and `AStockOrder_IsMadeFromTheSourceThePlayerChose_WhateverStorageHolds` are ported here.
- [ ] **Step 2: Write the smoke.** Start with a `layout.json` whose active focus is `processes` (take the file's shape from a saved one).

```gdscript
check("a layout left on Operations opens the graph", card("LAUNCH PAD 1") != null)
check("no Operations tab", button("Operations") == null)
check("the slot says select", visible_labels("SELECT TO BUILD").size() > 0 and visible_labels("DOUBLE-CLICK").size() == 0)
# A double-click event on Launch Pad 1's card: the graph is still shown, BUILD shows, and there is no order.
# Ctrl+2 opens Programs and Ctrl+3 Robotics.
```

- [ ] **Step 3: Run it.** Expected: FAIL.
- [ ] **Step 4: Delete and reword.** `BaseGraphFocus.Activate` keeps only the built Launch Pad's branch.

| Where | New text |
| :--- | :--- |
| `ExecutorCard` | `SELECT TO BUILD` |
| `EventLogPanel` | `On the base graph, click a dashed slot to build it, and press F …` |
| `Conditions`, unplanned | `Not built. Select it and press BUILD in the inspector.` |
| `Conditions`, facility held | `Held: its order is on hold. Release the order in its queue to carry on.` |
| `Conditions`, slot held | `Its order is held. Release the order here to build this slot.` |
| `Conditions`, waiting | `No construction unit is in storage to send here now. The line says whether one is coming; when nobody is making one, cancel the order and press BUILD again.` |

- [ ] **Step 5: Bring the words up to date.**
  - `grep -rnE "Operations|VIEW ORDER|DOUBLE-CLICK|OrderComposer|ORDERED WORK" src dimenship tests tools CLAUDE.md` finds the comments and notes. Each is reworded or removed. What may remain is history that says it is history.
  - Nested notes: `scripts/ui/CLAUDE.md` (panel ids, quantity boxes, the inspector, `OperationsRequested`), `scripts/ui/focus/CLAUDE.md` (double-click, slot text), `Dimenship.ShellModel/CLAUDE.md`, `Dimenship.Core/CLAUDE.md`, and the root file's layout line and table. The notes about order cards move from the deleted file to `scripts/ui/CLAUDE.md`.
  - `docs/Game Design v0.9.md`: the lines the spec lists under "Documents to change with it".
  - `docs/superpowers/specs/2026-12-16-room-programs-design.md`: a dated line saying `2026-12-22-facility-queues-design.md` replaces its Operations view.
- [ ] **Step 6: Verify.** The smokes of Tasks 3 to 6 pass, `dotnet build DimenshipGame.sln` has no new warning, and `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"` passes.
- [ ] **Step 7: Commit** `feat: the operations tab goes, and a slot is built from the inspector alone`.

---

### Task 7: The owner looks

- [ ] **Step 1: Put the owner's `layout.json` and `settings.json` back.**
- [ ] **Step 2: Take screenshots** at 1920x1080 and 1280x720 of: Factory Alpha with three orders and one card open, Reactor Alpha, Launch Pad 1 being built, and ORDERS. Check that nothing is cut without a tooltip and that the side panel is still 320 px wide. Show them to the owner, saying that their saved layout keeps the side panel they chose.
- [ ] **Step 3: Ask before the rehearsal.** On a yes: `GODOT=<console exe> tools/export-demo.sh`, then `tools/rehearse.sh build/rehearsal/facility-queues`. Expected: `report.md` is not `INCOMPLETE`.
- [ ] **Step 4: Mark the spec and this plan Built,** with what came out differently, and commit `docs: the facility queues are built`.
