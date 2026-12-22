# Operations

Loaded when working under `dimenship/scripts/ui/focus/operations/`. Its model is `OrderComposerModel` in `src/Dimenship.ShellModel/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

- `OperationsFocus` is **not** a concept mock, unlike `ProgramsFocus` and `LoadoutsFocus` beside it: it
  is the console's orders (room programs spec, "What the player sees"). **Left, ORDERS**: the
  ranked unfinished orders from `Presentation/OrderList` (name such as `BULKHEADS #1`, done of goal, status,
  and per job its recipe's output, room, made of runs and `← NOW`), each with UP, DOWN, HOLD or RELEASE and
  CANCEL ORDER, all through `ShellActions.Execute` (`RankOrder`, `HoldOrder`, `ReleaseOrder`, `CancelOrder`). CANCEL ORDER
  is two presses (`SubjectGate` over the order and `OrderList.CancelScrapsARun`), and the arming press replaces
  the order's buttons with BACK and CONFIRM CANCEL (`ConfirmRow`), over `OrderList.CancelCost`: `THE RUN BEING MADE
  BECOMES SCRAP` only when the kernel's cancel would scrap a factory run of the order's, else no line. It is never red, and
  keeps its second press even when free, because the next card slides up under the pointer. It disarms on BACK, when the order
  goes, when that answer changes, on UP, DOWN or HOLD, and on any touch of the composer. Cards are recycled by order id. A refusal is worded by
  `Labels.Refusal` above the list. There is **no** priority, amend, move, relinquish, reassign or line
  control, not even disabled: a job cannot move and a quantity cannot change; the player cancels and
  orders again. **Right,
  NEW ORDER**: `ShellModel/OrderComposerModel`, bound to `ShellContext.PlanOrder` (the engine's `PlanOrder`
  through `SimulationDriver`) and to placing through `ShellActions.Execute(new PlaceOrder(plan))`. MODE BUILD
  (the unbuilt slots) or PRODUCE (`ComposerTargets.Produce`: metal is offered once per source, `Basic Metals from
  Void Dust`, and `Labels.Job` words the placed order's job `FROM VOID DUST`), quantity, ORDERED WORK with a ROOM picker per job (`OrderComposerModel.RoomsFor`:
  the built rooms of the recipe's kind; a new order's rooms default to the planner's; only an order for stock has a reactor to pick), RAW MATERIALS
  (the plan's `Raws`, each with `WaitText.Raw` under it in the warning colour when it means mining; hidden with
  none), FROM STORAGE (the plan's `Uses` that have no raw material's line), WARNINGS (`WaitText.Warnings`), the plan's refusal, and APPROVE, disabled while locked or
  refused. APPROVE plans again first, and if the new plan differs from the one shown it shows the new one
  and places nothing (`Replanned`). The composer is parked on `ShellContext.OperationsComposer` as
  `OrderComposerState` when the view unmounts and restored on mount, so a view change keeps it. A
  `PendingOperationsTarget` opens the view on an order (highlighted, and scrolled into view once, one process frame after
  its card is made, because a card added this frame has no place until its containers sort and
  `EnsureControlVisible` on it scrolled nowhere; a later snapshot never scrolls the list back) or on the Build composer for a slot. The highlight clears when
  another card is pressed or the composer is touched. `RenderJobs` leaves the room pickers alone while one's list
  is open, or a snapshot would rebuild it under the player's pointer. A screen words nothing a model already words.
