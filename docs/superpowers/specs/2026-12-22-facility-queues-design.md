# Production Is Queued at the Facility: Design

Date: 2026-12-22
Status: Built, 2026-12-22 (`docs/superpowers/plans/2026-12-22-facility-queues.md`). Approved by the owner the same day and
revised at the owner's word: a placed order turns its button to QUEUING for two seconds, in place of MAKE ANOTHER. What came
out differently is listed at the end.
Replaces the Operations view of `2026-12-16-room-programs-design.md` ("What the player sees"). Follows the button rules
of `2026-12-22-command-buttons-design.md`.

## Goal

The player queues production where it happens: select a factory or a reactor, say what to make and how much, and see
its queue. There is one way to build a facility, the inspector's BUILD, and one way to order a bot, Robotics' ASSEMBLE.
The Operations tab goes.

## Source material

The owner, 2026-12-22, in conversation:

- "do we need the operations page ? We have two ways of building facilities, click - build on side panel and
  double-click to use operation to 'approve' / 'discard'. Maybe we need to redesign that page for non-facilities"
- "i see operations as a way to queue up production. But maybe there is a better way to do it than a separate top tab
  page."
- "Maybe it would be better to allow queueing up the job straight from facility?"
- Chose "List all orders" for the side panel with nothing selected.
- "why can't i click assemble twice ?", and then "Yes, change the spec" to letting ASSEMBLE be pressed again and keeping
  bots in Robotics only.
- After approving: "we also should show on the page that there is a task queued, the button should become 'Queuing' and
  unclickable for 2 seconds or so, and then becomes available again. This will clearly indicate action and also prevent
  occasional double-clicking"

Everything below that is not in these quotes is the designer's call, and the last section lists the calls worth checking.

## What is there today

- **Operations** is a top tab: ORDERS on the left, NEW ORDER on the right, with MODE BUILD or PRODUCE.
- **BUILD mode places the same order as the inspector's BUILD.** Only a double-click on an unbuilt slot opens it there.
- **The inspector already lists a facility's ORDERED WORK**, by rank, read-only (`RoomReport.Ordered`).
- **The inspector says only `NO SELECTION`** when nothing is selected.
- **PRODUCE also offers bots and construction units.** Robotics' ASSEMBLE orders a bot too, but one at a time: it waits
  until that bot is done. BUILD orders a unit for its own slot.
- **The demo and the rehearsal never open Operations** and never double-click a slot. Beat 1 uses the inspector's BUILD
  and CONFIRM BUILD (`Autopilot.MovesFor`).

## Approaches

| Approach | For | Against |
| :--- | :--- | :--- |
| **Queue at the facility (chosen, the owner's idea)** | The room is chosen by clicking it. The vessel stays in view. The list is already there | The player can no longer pick the rooms of an order's earlier jobs |
| All production in the empty side panel | One place for everything | Hidden whenever anything is selected, and the room is a picker again |
| An Orders panel in the bottom console | Wide, and stays visible beside a selection | The console shows one panel at a time, so it hides the missions |
| Keep the tab, redesigned | Most room, least work, keeps every picker | The player still leaves the vessel to queue anything |

## Decisions

### 1. A facility makes what it is told to, from its own panel

> *Changed 2026-12-25 by `2026-12-25-tasks-book-their-material-design.md`:* an order makes no parts
> elsewhere, and QUEUE lists the tasks a program made too (its Decisions 1 and 7).

A built factory or reactor shows this, under STATUS and SETUP and above the program:

```
MAKE   [ Component            v ]
QTY    [ 16 ]
       80 kg Basic Metals · IN STORAGE
[            MAKE HERE             ]
```

- **The picker** offers what this kind of facility makes from unlocked recipes. A reactor names the source, as today:
  `Basic Metals from Matter Mix`, `from Void Dust`, `from Scrap`.
- **Bots and construction units are not offered**: ASSEMBLE is the one way to a bot (Decision 8), and BUILD to a
  facility. The rule is read from content (an item that is a bot, or some archetype's construction unit), not from a
  list of ids.
- **On the shipped vessel** a factory therefore offers Component, Robot Module, Robot Frame and Bulkhead.
- **QTY moves in whole runs**: 16, 32, 48 for components, 1, 2, 3 for bulkheads. A typed amount is rounded up to a run.
  Today 5 components are ordered and 16 are made, and nothing says so.
- **The order names this facility and this recipe** (`OrderRequest.Rooms` and `OrderRequest.Recipe`). So it makes the
  whole amount whatever storage holds. Today PRODUCE names no recipe for a factory good, and an order for 16 with 20 in
  storage makes nothing, which would read as a dead button under the words MAKE HERE.
- **Parts the order needs first** are planned as today: the kernel takes them from storage or picks their rooms.
- The extractor and a Launch Pad show no MAKE: the extractor takes no orders, and a pad makes nothing.

### 2. The form says what the order takes

> *Changed 2026-12-25 by `2026-12-25-tasks-book-their-material-design.md`:* the form lists the task's own
> ingredients, `IN STORAGE` or lacked and who makes them. `ALSO MAKES`, `Raws` and `Uses` are gone (its Decision 8).

Between the quantity and the button, from the same plan the button places, and planned again on each snapshot:

- one line per material: the plan's `Raws` in `WaitText.Raw`'s words, then its `Uses` that no raw line covers, then its
  `Shortages`, as the inspector's BUILD quote lists them. A reactor's order has no `Raws`, so its rock or void dust is
  one of the other two;
- one line per job another facility gets, `ALSO MAKES 16 COMPONENTS · FACTORY BETA`, since the player no longer picks it;
- the warnings (`WaitText.Warnings`), in the warning colour, a program that takes no ordered work among them;
- the refusal, in the fault colour and the kernel's words, with MAKE HERE disabled.

MAKE HERE is the panel's main command and takes one press, as APPROVE does. It plans again first. If the new plan reads
differently from the one shown, it shows the new one and places nothing, as APPROVE does (`Replanned`).

**A placed order turns the button to `QUEUING`, disabled, for two seconds**, and then it is MAKE HERE again. The order
itself is placed at once, and its card appears in QUEUE below at once, outlined for the same two seconds. So the player
sees that the press did something and where the work went, a double-click places one order, and the same thing can be
queued again without touching the form.

- The two seconds are real time, so they pass while the game is paused.
- A press that places nothing (a refusal, or a plan that changed) shows no QUEUING.
- Selecting another facility ends it, because the button is then for another room.

The item and quantity are remembered per kind of facility for the session, so stepping from one factory to the next
keeps them. A demo jump clears them, as it clears the parked composer today.

### 3. The facility's queue is live

ORDERED WORK becomes QUEUE, directly under MAKE HERE. It holds one card per order that still has work here, in rank
order. `QUEUE` stays with `EMPTY` under it when there is none, because the form fills it.

```
QUEUE
#1  BULKHEADS                 0 / 6
    FOR REACTOR BETA
    Component          1/2 RUNS  ← NOW
    Bulkhead           0/6 RUNS
#3  ROBOT MODULES       0 / 8  HELD
    Robot Module       0/2 RUNS
```

- **At rest** a card shows the order's place, name and progress, the slot it is for, and its unfinished jobs here.
- **The place comes first**, in a label of its own, because a long name is cut at its end and the place is what an UP
  changes. Everywhere else an order is still named as `OrderList.NameOf` words it.
- **`FOR REACTOR BETA`** stands on every order for a slot, a build's or a preparation's bulkheads. Without it two Launch
  Pads' orders are both `MISSION DOCK CONSTRUCTION UNIT`. `OrderRow` gains the slot's label, null for any other order.
- **A job counts runs, and says so.** Its order's progress beside it counts goods, and sixteen components are one run.
- **Pressed**, it opens: the order's status, all its jobs with their facilities, then UP, DOWN, HOLD or RELEASE, and
  CANCEL ORDER. One card is open at a time. Pressing its head closes it.
- **UP and DOWN move the order past its neighbour in this list**, by giving it that neighbour's rank. There is one
  ranking for the vessel (`OrderBook.Ranked`), so this can pass orders of other facilities too. The `#` in every name
  is that ranking's place, so the player sees it change.
- **HOLD and CANCEL ORDER act on the whole order**, including its jobs elsewhere. The open card lists those jobs.
- CANCEL ORDER keeps every rule it has: two presses, BACK beside CONFIRM CANCEL, the Scrap line only when a run is lost,
  never red, and the same things disarm it. Closing the card or changing the selection disarms it too.

### 4. Nothing selected shows every order

The inspector's empty state becomes ORDERS: every unfinished order in rank order, on the same card.

```
ORDERS                    TOP GETS MATERIAL FIRST
#1  MISSION DOCK CONSTR...    0 / 1
    FOR LAUNCH PAD 1 · MAKING
#2  BULKHEADS                 2 / 6
    FOR REACTOR BETA · WAITING
```

- At rest a card shows the place, name, progress, slot and status. Pressed, it opens as in Decision 3.
- UP and DOWN move an order one place in the whole ranking.
- With no orders it says `NO ORDERS YET. SELECT A FACTORY OR A REACTOR TO MAKE SOMETHING.`
- **The way there** is a press on the graph's empty space, as deselecting is today, or a small `ALL ORDERS` button on
  the QUEUE heading, which clears the selection and opens the inspector if it is not showing. Without the button
  nothing on screen would say the list exists.
- **A new layout's side panel is the Facility Inspector**, not Energy Budget, so a new player sees ORDERS and its hint
  first. The demo and the rehearsal start from the same defaults, so they open on it too. A saved layout keeps the
  panel its player chose, and pressing empty space never changes it. Energy Budget stays in the side panel's picker.

This list is why the ranking stays visible: it decides who gets scarce material first, across facilities.

### 5. An unbuilt slot shows its own order

- Before an order, nothing changes: BUILD, then CONFIRM BUILD, or PREPARE SPACE and ORDER BULKHEADS.
- **While an order is under way, VIEW ORDER goes, and the slot shows that order's card**, always open, with UP, DOWN,
  HOLD and CANCEL ORDER. UP and DOWN here move it one place in the whole ranking.
- An order whose goods are made and on their way has no work left in any facility. The slot's card and ORDERS are where
  it is seen.

### 6. A double-click on a slot only selects it

- Selecting a slot already opens the inspector on BUILD, so a second gesture that opens the same thing has nothing to
  add. It must not place the order itself: the player would not have seen the cost.
- The card's `DOUBLE-CLICK TO BUILD` becomes `SELECT TO BUILD`.
- The event log's first hint becomes "On the base graph, click a dashed slot to build it".
- The slot's tooltip (`Conditions.Explain`) drops its "Double-click, or".
- A double-click on a Launch Pad still opens the launch holoscreen.

### 7. The Operations tab goes

- `OperationsFocus`, its panel id `processes`, `ShellActions.OperationsRequested` and `PendingOperationsTarget` are
  removed.
- **Programs moves to `Ctrl+2` and Robotics to `Ctrl+3`**, because the numbers follow the tabs' titles.
- A saved layout that was last on Operations opens on the Base Graph, which `LayoutSerializer.Resolve` already does with
  a warning. No layout file is rewritten or quarantined.
- The tooltip of a slot whose unit was taken or ejected says "Cancel the order and press BUILD again", where it says the
  order waits until the player orders a unit, which nothing offers any more.
- "Release the order in Operations" in two tooltips becomes "Release the order in its queue" for a facility and
  "Release the order here" for a slot.

### 8. ASSEMBLE can be pressed again

Today Robotics replaces ASSEMBLE with `ASSEMBLING · STEP 1 OF 2` until the bot is done. That is the screen's own guard
against ordering a second bot by accident, which CONFIRM ASSEMBLE prevents too. The kernel takes a second order.
With Operations gone the guard would leave no way to queue the two bots a crew needs.

- **ASSEMBLE stays while orders for the bot are under way**, with its two presses, and places one bot's order each time.
- **The progress stands on a line of its own above it**: `ASSEMBLING · STEP 1 OF 2` for one order, and
  `2 ORDERED · STEP 1 OF 2` for more, the step being that of the order highest in the ranking.
- **HANGAR FULL replaces the button** when the planner refuses for want of a hangar place, as today. That rule already
  counts bots away and bots on order. The progress line stays above it.
- **An order placed turns the button to `QUEUING` for two seconds**, as MAKE HERE's does (Decision 2), and then it rests
  as ASSEMBLE, so each bot takes its own two presses. Choosing another bot ends it.
- **The demo's checks do not change.** A bot beat still ends when a bot is aboard and none is on order, so a presenter
  who orders a second bot waits for it too. `DemoPlaythrough` asks for itself whether an order is under way before it
  places one, and the rehearsal presses ASSEMBLE once per beat.

## Where the code goes

- `OrderComposerModel` loses BUILD mode, the slot list and the room picker, and gains the facility it is for. Its rules
  about planning, placing once and `Replanned` stay. `ComposerTargets.Build` and `BuildTarget` go.
  `ComposerTargets.Produce` takes a facility type and leaves out bots and construction units.
- The order card becomes a control of its own in `scripts/ui/panels/`, used in three places: a facility's queue, a
  slot and ORDERS. The rule for which order an UP or DOWN trades places with is engine-free and tested, not in the view.
- Reading which orders have work at a facility comes from `OrderList` and `RoomReport.OrderedFor`. No new state.
- **The kernel's rules, the save format and content do not change**; only two readings change: `OrderRow`
  gains the slot's label, and `RecipeOrder.Progress` says how many orders are under way.
  `PlanOrder`, `PlaceOrder`, `RankOrder`, `HoldOrder`, `ReleaseOrder` and `CancelOrder` are used as they are.
- Names of classes and files, and how the work is split, are the builder's.

## Constraints

- Nothing in the inspector may ask for more than its 320 px: names are cut with a tooltip, sentences wrap.
- Cards and pickers are kept across snapshots, by order id. A snapshot never rebuilds a control under the pointer, and
  never touches a picker while its list is open.
- One main command at rest per panel: MAKE HERE, or BUILD. Everything on an order card is small or secondary, except
  CONFIRM CANCEL.
- **`PresenterHands.Button` finds a button by how its text starts**, so a card's head must not be a `Button` with text:
  an order's name would one day answer for a command that starts with the same word. BUILD and
  CONFIRM BUILD keep their words.
- Colours from `ShellPalette`, looks from `ShellTheme`, refusals from `Labels.Refusal`. A paused game delivers no
  snapshot, so every press redraws at once.

## Documents to change with it

- **GDD v0.9**: §5.4 "Place, rank or hold orders directly on graph" (still no: on the inspector beside it), the example
  alert's suggested page, §7.1, the navigation and screen tables, the two "suggested pages" rows and the closing rule all
  name an Operations page. Each names the facility's queue or the ORDERS list instead.
- The nested notes: `focus/operations/CLAUDE.md` goes with its folder; `scripts/ui`, `scripts/ui/focus` and
  `Dimenship.ShellModel` are brought up to date, and the root file's table.
- `2026-12-16-room-programs-design.md` gets a dated line saying this replaces its Operations view.

## Not in this change

- What the vessel or the kernel does: planning, ranking, programs, needs.
- A quantity for ASSEMBLE. A bot's order appears in its factory's queue and in ORDERS like any other.
- Counting a job in goods rather than runs.
- Picking the rooms of an order's earlier jobs. If it is missed, the `ALSO MAKES` line is where a picker would go.
- Finished orders, repeating orders, and dragging cards to reorder.
- Jumping from an order to the facility working on it.

## Done when

- A player can make components at a chosen factory, reorder and hold them, and cancel them, without leaving the graph.
- Every unfinished order can be held, moved and cancelled from ORDERS, and from the facility or slot it concerns.
- Two bots can be ordered one after the other from Robotics while the first is still being made.
- MAKE HERE makes the full amount with stock already in storage, and one double-click places one order.
- A placed order shows at once, paused or not: QUEUING on the button, and its card in the queue.
- No text in the game mentions Operations or double-clicking a slot.
- The non-slow tests pass. The rehearsal of the exported build waits for the owner's yes.
- The owner has seen a factory with several orders, a reactor, a slot being built and ORDERS, at 1920x1080 and 1280x720.

## Calls to check

1. A factory's MAKE leaves out construction units, so none can be made for stock.
2. MAKE HERE always makes the whole amount, even when storage has some.
3. The new order's card is outlined while the button reads QUEUING, and ASSEMBLE does the same as MAKE HERE. BUILD does not:
   the slot's order card takes its place.
4. A double-click on a slot does nothing more than a click.
5. `ALL ORDERS` on a facility's queue is the visible way to the whole list.
6. A new layout opens the side panel on the inspector, where it opened on Energy Budget.
7. QTY moves in whole runs.

## What came out differently

- **An amount typed and not submitted is ordered by the press.** 48 typed over 16 and then MAKE HERE orders 48 at once. The
  alternative, showing the new plan first and placing nothing, would make a typed amount take two presses.
- **The amount box gives up the keyboard** on Enter, an arrow, MAKE HERE and a change of facility, because Space is pause.
- **MAKE offers what the running scenario has unlocked**, as ASSEMBLE does, not what the Sandbox vessel has.
- The slots read their full names, so a card says `FOR MATTER REACTOR BETA`.
