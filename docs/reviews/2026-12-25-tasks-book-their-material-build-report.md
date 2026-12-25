# Tasks book their material: build report

**Date:** 2026-12-25
**Spec:** `docs/superpowers/specs/2026-12-25-tasks-book-their-material-design.md`
**Plan:** `docs/superpowers/plans/2026-12-25-tasks-book-their-material.md`, all eleven tasks, one commit each, a twelfth
commit for what the review of the whole branch found, and two more for what the owner settled after reading this report
**Branch:** `claude/tasks-book-their-material-a5a0d5`, cut at `70bbe6a`. Not pushed.

## The short of it

It is built as the spec has it. One sentence of Decision 6 that its own rules contradicted has been dropped (below). The quick and
Medium tests pass in Release, 2,819 of them, with none skipped or ignored. No time in the demo's playthrough moved.

**Nobody has seen the screens.** Godot was not started, so the queue's new rows, the way out under WAIT and the ingredient
lines in MAKE HERE and BUILD are only known to compile and to be fed the right words.

## What was built

| Decision | What the game does now |
| :--- | :--- |
| 1 | An order is one job in one facility. It plans no parts, and a part nobody makes does not stop it from being placed. |
| 2 | Storage's stock is handed to tasks from the top of the ranking down (`Bookings`). A task loads only what was set aside for it. Nothing of it is saved. |
| 3 | Need is what every task lacks, less what is coming, for every item alike. |
| 4 | Basic and Full Load make what is queued and nothing else. Basic Reactor takes its queue first and then answers need. A factory stops at a part nobody makes, and the inspector says the two ways out. |
| 5 | A program's job line makes a task that lasts while the line is reached. |
| 6 | Programs can ask `job lacks material`. With it a player can write a program that makes its own parts; the tests hold one and no shipped program does. |
| 7, 8 | A facility's QUEUE lists the tasks its program made. MAKE HERE and BUILD list each ingredient, and storage says which task its stock is set aside for. |
| 9 | Saves are version 15. Version 14 and older are refused. |

## What could not be built as written

**Decision 6 said that with two Frames queued, a factory makes the parts of one, that Frame, and then the parts of the
next.** Need counts what the whole of every task lacks (Decision 3), so it cannot. **Settled by the owner, 2026-12-25:** the
sentence is gone from the spec and Decision 3 stands. The line's size decides how many parts are made at once: with
`min(need, 5)` the parts of both Frames are pressed together, and with `min(need, 1)` those of one, the second Frame's being
begun while the first one's Modules travel home. The test plays both
(`MakesItsPartsTests.WithTwoFramesQueued_TheLineSaysHowManyPartsAreMadeAtOnce`).

Two smaller readings:

- **BUILD, ASSEMBLE and ORDER BULKHEADS counted storage's free stock of the goal even when another task had booked it**, so such an
  order could be complete with nothing made. **Settled by the owner, 2026-12-25:** they count only what no other task has booked, in the
  quote, at placing and when an order with no job is done. MAKE HERE always made the whole amount and did not change. A delivery to
  a slot still takes booked stock of its goal, which no shipped recipe can bring about; the spec's *What came out differently* says why
  that was left.
- **A program's task is listed above the one it is for.** Decision 7's picture draws it below; its sentence says the order they get
  material in, and that was built.

The spec's *What came out differently* lists the rest.

## What the review found, and what was fixed

A fresh reviewer read the whole branch. It found no loss of material, no stock loaded twice and nothing that depends on order, and three
faults in what the player is told. Each has a test that failed first (`PromisedHelpTests`).

1. **A facility could wait for good reading `BEING MADE`**, with the two ways out hidden, because another facility's program had a line for
   the part. The spec's own sample program does this to a second factory: it makes only its own parts. A facility that stands idle over
   the need no longer counts as help.
2. **MAKE HERE and BUILD said metal was `BEING MADE`, and the unbuilt card `READY TO BUILD`, when the reactors had nothing to make it
   from.** They now say `REACTORS NEED MATTER MIX OR VOID DUST`, and the card reads SHORT. The frozen Loadouts mock follows, so it reads
   SHORT until void dust is aboard. Its test was restated for that.
3. **After a command while paused, a program's task that was about to load was missing from the snapshot**, so its parts read as
   lacked and its metal as free until the next tick.

Left as they are, since no player can reach the first and the others are words:

- An order for more than about 10^18 units of need wraps when a program sizes its job from it. MAKE HERE stops at 1,000,000.
- `job lacks material` is false for a job whose source is not named, such as a reactor's `job = Basic Metals`, and nothing tells the
  player so.

## How we know it works

| | The spec's check | Proved by |
| :--- | :--- | :--- |
| 1 | Bulkheads stop, say why, and run once Components are queued above them | `StartingProgramTests.OnAVesselWithOneFactory_BulkheadsStopForWantOfComponents`, `.ComponentsQueuedAboveThem_GetThemGoing` |
| 2 | A lone factory makes a Frame from metal and Technical Materials | `MakesItsPartsTests.ALoneFactory_MakesAFrameFromMetalAndTechnicalMaterials` |
| 3 | Cancelling it part way | `MakesItsPartsTests.CancellingTheFrame_DropsWhatHasNotStarted_AndFinishesWhatHas` |
| 4 | Two factories make the parts once | `MakesItsPartsTests.TwoFactoriesAnsweringOneNeed_MakeThePartsOnce` |
| 5 | UP moves the stock; ejected stock is made again | `BookingPlayTests.AnOrderMovedUp_TakesTheStockOfTheOnesBelow`, `.EjectedStock_IsNeededAgain_AtOnce`, `.ReactorsMakeWhatTasksLack` |
| 6 | A held order holds nothing | `BookingPlayTests.AHeldOrder_AsksForNothing_AtOnce`, `MakesItsPartsTests.AHeldOrder_LosesTheTasksMadeForIt` |
| 7 | A save in the middle changes nothing | `ProgramTaskTests.ASaveInTheMiddle_ChangesNothingThatFollows` |
| 8 | Random play | `RandomPlayTests.RandomPlay_LosesNothing_AndEveryOrderFinishes`, **five seeds a vessel only**. Seeds 6 to 20 were also played once, by hand, on the final code, and passed. The 2,000-seed run was not. |
| 9 | The unfinished vessel finishes all four slots | One build order of four (`first-reactor_b`), by hand with the replay tool, under both players. The full set is a Slow test and was not run. |
| 10 | The demo plays through | `DemoPlaythroughTests`, in the shell models and not in an exported build |

## Times

- **The demo:** the thirteen checkpoints of `70bbe6a` and of this branch are saved at the same ticks (0, 0, 146, 265, 548, 548,
  548, 971, 1221, 1221, 1221, 1635, 2081). **Nothing moved.** Only the save's version and form did.
- **The unfinished vessel**, `first-reactor_b`: the same ticks before and after, 3,096, 5,047, 7,858 and 10,881 under the attentive
  player and 7,004, 15,600, 26,840 and 39,430 under the relaxed one.
- **The scheduling replays cannot be compared with older reports.** A demand is one job now, and the scripts run their factories
  on a program that answers needs. In script A, for instance, the frames' readiness reads 285 ticks where it read 141, and the
  modules' 164 where it read 46. Every scripted demand still finishes under both policies.
- **After the owner's second ruling** (orders count only unbooked stock of their goal), four of the twenty replay reports moved, all under
  the replenishment policy, which orders by item and so counted booked stock. Every scripted demand still finishes, and
  the demo's checkpoints are the same files. In script A the policy now places 48 commands where it placed 34. Those are not more goods:
  it orders what is short of its target and names no recipe, so the stock already there covers the order and nothing is made. It
  did so before as well. The policy should name a recipe, as MAKE HERE does; it was left as it is.

Nothing was tuned.

## Tests deleted

Each held a behaviour the spec removes.

| Tests | Why |
| :--- | :--- |
| `OrderPlannerTests`: `ABulkheadOrder_ListsOneJobPerRecipe_MakersFirst`, `TenBulkheads_PlanFactoryJobsOnly`, `ThisOrdersOwnEarlierJobs_CountAsListed`, `AnItemsWholeNeed_IsSummedBeforeItsRunsAreRounded`, `StockAnEarlierItemSpends_IsNotCountedAgain_WhenALaterItemChoosesItsRecipe`, `WhatStorageHas_IsNotMadeAgain` | An order has one job, so there is no chain to plan |
| `OrderPlannerTests`: `EnoughInStorage_NeedsNoReactor`, `TechnicalMaterials_WithTooLittleMatterMix_AreMiningOnly` | A plan has no list of raw materials |
| `OrderPlannerTests`: `StockTwoOrdersCountOn_IsNamed_OnlyWhenThereIsNotEnoughForBoth`, `AnotherOrdersCountOnMetal_IsNotNamed_ButOnComponentsItIs`; `WaitTextTests.APlanUsingStockAnotherOrderCountsOn_NamesThatOrder` | Two orders no longer count on one stock, so there is nothing to warn of |
| `RoomReportTests.AnOrderStoppedInOneRoom_AsksForThePlayer_ThoughAnotherOfItsRoomsWorksForAnotherOrder` | An order has one room |
| `BuildQuoteTests` (2), `BuildVerdictTests` (6) and `WaitTextTests` (5) on raw materials and mining, `RecipeSupplyTests` (10) on what an input is made from | The verdicts and lines they read are gone. New tests in the same files hold what replaced them |
| `ControllerTests.AStockOrder_WaitsBehindEveryNeed_WhileAPolicyKeepsOrdering` | Decision 4 turns this order round (`StartingProgramTests.BasicReactor_TakesItsQueueFirst`) |
| `ControllerTests.ADoubleBookedOrder_WaitsForWhatNobodyIsMaking_UnderAPolicyThatNeverCancels` (2 cases) | The stall it pinned cannot happen. Both runs finish, and are cases of `EveryScriptedDemandOfTheExperiment_IsDelivered` |

Others were rewritten under a new name because their rule changed: four in `NeedsTests`; the recipe loop, locked recipe, by-request, mining and
storage-covers cases of `OrderPlannerTests`; the progress cases of `RecipeOrderTests`; one each in `RecipeLossTests` and `MakeHereModelTests`; two in
`FacilityProgramPlayTests`; `ReactorTests.AStockOrder_WaitsForNeeds`, now `AStockOrder_IsMadeBeforeNeeds`; and the batch check of `RandomPlayTests`.

**One assertion was loosened.** Situation A asked that all three factories work and that changeovers stay under half of E1's 39. It
now asks for more than one factory and fewer than 39: two work, with 33 changeovers, since a factory making parts as they are
needed changes over for each.

## Not run

- The `Slow` tests: 2,000-seed random play, and every first choice of the unfinished vessel.
- `tools/export-demo.sh`, `tools/rehearse.sh`, and Godot itself. `dotnet build dimenship/Dimenship.csproj` builds with no warning.
