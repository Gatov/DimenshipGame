# The replay harness

Loaded when working in `tools/Dimenship.Replay/` (and, by import, `tests/Dimenship.Replay.Tests/`).

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

`tools/Dimenship.Replay` is the scheduling plan's M2: the measuring instrument every later
scheduling ticket reports against. It references `Dimenship.Core` only.

- A script (`scripts/*.json`) names a scenario, an `endTick` and a list of demands `(id, tick,
  item, quantity, destination?, assemble?)`. It is parsed and linked like content: unknown fields
  and fractional numbers are refused, and errors are collected rather than stopping at the first.
- A demand goes through `PlanDraftEditor.Create` → `Approve` → `Execute(CommitPlan)`, which is
  the composer's APPROVE path, because `SimulationDriver.Draft` and `Approve` are thin wrappers
  over the first two. A construction demand (`assemble`) with no destination delivers into the
  slot's own buffer, as build mode does. Without that the unit lands in the hold, the plan still
  reads ready, and the facility never builds.
- The engine is stepped **one tick at a time** and events are drained against
  `TotalEventsEmitted` every tick, because the journal and task registry are bounded. A tick that
  emitted more than the journal holds throws instead of reporting from a partial record.
- The report is integers only, written in the invariant culture, ending every line in `\n`, with no
  path or clock in it. It ends with a SHA-256 of the final save. Two runs of one script are
  byte-identical, and `OneScript_RunTwice_GivesByteIdenticalReports` pins it.
- A script may carry `commands` (C0): priority, hold, release, cancel, amend, relinquish,
  reassign and move, each at a tick and naming a demand, never a plan id. `reassign` moves held
  stock between plans. `move` (K6d) moves work to a facility, and takes a `schematic` and a
  `facility`, linked as `assign` is. They follow the demands of the
  same tick and go through `SimulationEngine.Execute`. Accepted ones are interventions; a refused
  one is listed with the kernel's reason and counts for nothing. A field given to a kind that has
  no use for it is a parse error.
- **A script may carry `stock`**, a list of `{ item, quantity }` (milli-units) that replaces the scenario's
  main hold's opening stock, and an item it leaves out opens at 0. `Replay.Run` applies it through
  `Scenario.WithHoldStock` before `SimulationEngine.NewGame`, and the hold is the scenario's own `Hold`, never a
  named id. It is for the scheduling scripts, which ask for far more material than the shipped vessel
  opens with; kernel tests that want a stocked vessel use `Shipped.StockedEngine()`. Each entry is held to
  what a storage's `initial` is in content: a known item, a positive quantity, each item once, accepted by the
  hold (so no bot), and fitting its capacity. An empty list opens the hold empty.
- **A controller (E2) is `IController`, called once per tick** after that tick's scripted demands
  and commands. It reads the snapshot and acts only through `ControllerContext.Execute` and
  `Order`, which is the draft, approve and commit path. Both are counted as interventions.
  It is C#, not a program, and must be deterministic: no clock, no random source, no hash-order
  iteration. `Order` takes the same `assign` list a scripted demand does (E4). Each move counts
  as an intervention, and an assignment the draft cannot honour makes approval refuse the order. The replay's third argument picks one of `Policies.Names`: `queue-order` (the
  default, which decides nothing, so every pre-E2 hash still holds), `replenishment` or
  `improved`. Results are in `docs/reviews/2026-10-10-e2-reference-controllers.md`.
- The experiment's fixtures are the `e1-*.json` scripts (E1): A, B with its `-alone` control, and
  C. **C is held out**: no controller is tuned on it, or it stops measuring whether a policy
  carries. The `situation-*.json` scripts are the M3–K5b record, and predate the chain.
- **A demand may carry `assign`** (E3), a list of `{ schematic, facility }` pairs. Before
  approval, each pair moves the draft's steps to that facility by `SetExecutor`, the composer
  picker's edit. Each move counts as an intervention. A facility that cannot run the schematic is
  a parse error, because the picker never offers one. `e1-b-manual.json` is the design's
  manual-scheduling policy on B; `e1-a-manual.json`, A's, assigned the hardening of blanks to Reactor
  Beta and went with it (room programs spec, Decision 8). The go/no-go is
  `docs/reviews/2026-10-10-e3-experiment-report.md`.
- **The unfinished vessel is played by policy, not by script** (unfinished vessel spec, "How we
  know it works"). A script may carry `buildOrder`, bare slots of its scenario, each once; the
  `scripts/unfinished/first-*.json` scripts give one per first choice. The policies `attentive`
  and `relaxed` (`UnfinishedPlay`, rest 0 and 600 ticks between an unloaded pad and the next trip)
  build Pad 1, make miners, fly, unload, and, once Pad 1 is built,
  prepare and build the first unbuilt slot of the order (its bulkheads in one order for the whole remainder, which
  `SpacePreparation.Remainder` offers and withdraws while a plan covers it), each move through a shell projection.
  The first space waits for Pad 1 because preparing first spent the opening metals' factory time. They no
  longer press EMERGENCY SYNTHESIS when the metals are gone: their miner order then plans on hydrogen by
  itself (`2026-12-16-kilogram-economy-design.md`, Decision 5; `AVesselThatMisspentItsMetals_StillGetsAMiner`). With no build order
  they decide nothing. The report then gains a `Facilities finished` table. Neither policy nor the
  `unfinished/` folder is in `tools/replay-diff.sh`'s 42 runs (48 until `revisit.json` and `e1-a-manual.json` went with the hardening of blanks), which keeps its own three policies
  and its non-recursive glob. `EverySlot_CanBeFirst_AndAllFourAreFinished` is `[Category("Slow")]` (`--filter "TestCategory!=Slow"` skips it). Four of its
  eight first choices finish all four slots (every one under `relaxed`, since the kilogram economy); the four under `attentive`
  build two slots, stall at the third and are ignored by name, each citing `docs/reviews/2026-12-16-known-issues.md`.
  `AVesselThatMisspentItsMetals_StillGetsAMiner` is `Slow` too: a true misspend leaves Pad 1 to hydrogen, about 25 operational hours. `--ignore-hash` drops the final-state hash line for a commit that
  moves the save version.
