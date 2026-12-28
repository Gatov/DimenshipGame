# The replay harness

Loaded when working in `tools/Dimenship.Replay/` (and, by import, `tests/Dimenship.Replay.Tests/`).

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

`tools/Dimenship.Replay` is the scheduling plan's M2: the measuring instrument every later
scheduling ticket reports against. It references `Dimenship.Core` only.

- A script (`scripts/*.json`) names a scenario, an `endTick` and a list of demands `(id, tick,
  item, quantity, destination?, assemble?, assign?)`, or `(id, tick, bot: { frame, purpose })` for a new bot with the purpose's basic set, which takes none
  of the others and goes to the hangar. It is parsed and linked like content: unknown fields
  and fractional numbers are refused (a demand's `priority` among them), and errors are collected rather
  than stopping at the first. It may also set, before tick 0, every room's `program` (where it is for the room's kind)
  and a `batch` (1 to 99), which is how many full runs of queued work a factory takes at a time: that is a number in a
  program, so each factory runs a written copy of its own with that number in it (`Replay.SetRooms`). `programs` sets single
  facilities over that, `{ "factory_a": "answers_needs" }`: a catalog program's id, or one of the two the tool holds
  (`ScriptPrograms`, equal to the kernel tests' `SpecPrograms`): `makes_its_parts`, and `answers_needs`, which also makes what other
  facilities lack. That is the vessel measured, like `stock`, so it is no intervention, and the report says so in a line.
- **A demand is one job, and nothing makes its parts but a program or another demand** (tasks book their material spec,
  Decisions 1 and 4). Every shipped script runs its three factories on `answers_needs`; one that leaves them on the
  vessel's own programs has to demand each part. Reports from before that spec cannot be compared with reports after it.
- **A demand is an order**: `SimulationEngine.PlanOrder`, then
  `Execute(PlaceOrder)`, which is the shell's ORDER path. A construction demand (`assemble`) with no
  destination delivers into the slot's own buffer, as BUILD does. Without that the unit lands in the hold,
  the order still completes, and the facility never builds. A plan the planner refuses, or a placing the
  kernel refuses, is reported `refused:` with its sentence and counts for nothing. Readiness runs from
  placing to `OrderCompleted`; the shortfall is what the plan lacked and nobody was making.
- The engine is stepped **one tick at a time** and events are drained against
  `TotalEventsEmitted` every tick, because the journal and task registry are bounded. A tick that
  emitted more than the journal holds throws instead of reporting from a partial record.
- The report is integers only, written in the invariant culture, ending every line in `\n`, with no
  path or clock in it. It ends with a SHA-256 of the final save. Two runs of one script are
  byte-identical, and `OneScript_RunTwice_GivesByteIdenticalReports` pins it.
- A script may carry `commands` (C0): `hold`, `release`, `cancel` and `rank` (with `place`, 0 the
  top) name a demand, never an order id; `eject` takes `item` and `quantity`; `program` takes `facility` and
  `program`. They follow the demands of the same tick and go through
  `SimulationEngine.Execute`. Accepted ones are interventions; a refused one is listed with the kernel's
  reason and counts for nothing, and the kernel, not the parser, judges a place or a program's kind. A field
  given to a kind that has no use for it is a parse error, and so is any other kind, `priority`, `amend`,
  `move`, `relinquish` and `reassign` among them.
- **A script may carry `stock`**, a list of `{ item, quantity }` (milli-units) that replaces the scenario's
  main hold's opening stock, and an item it leaves out opens at 0. `Replay.Run` applies it through
  `Scenario.WithHoldStock` before `SimulationEngine.NewGame`, and the hold is the scenario's own `Hold`, never a
  named id. It is for the scheduling scripts, which ask for far more material than the shipped vessel
  opens with; kernel tests that want a stocked vessel use `Shipped.StockedEngine()`. Each entry is held to
  what a storage's `initial` is in content: a known item, a positive quantity, each item once, accepted by the
  hold (so no bot), and fitting its capacity. An empty list opens the hold empty.
- **A controller (E2) is `IController`, called once per tick** after that tick's scripted demands
  and commands. It reads the snapshot and acts only through `ControllerContext.Execute` and
  `Order`, which is the plan-and-place path. Both are counted as interventions.
  It is C#, not a program, and must be deterministic: no clock, no random source, no hash-order
  iteration. `ControllerContext.FreeInHold` is the hold's free stock read off the snapshot (present
  less the snapshot's held part, which counts what unfinished calls and deliveries out of
  the hold have still to load and what tasks have booked, so set-aside stock is taken off once), so a policy never asks the
  kernel for a number the player cannot see. `Order` takes the same `assign` list a scripted demand does.
  The replay's third argument picks one of `Policies.Names`: `queue-order` (the default, which decides
  nothing), `replenishment`, and the unfinished vessel's `attentive` and `relaxed`. The E2 reference
  controllers' results are in `docs/reviews/2026-10-10-e2-reference-controllers.md`. Neither
  `queue-order` nor `replenishment` cancels anything, and
  neither has to: stock is set aside for one task, so B under queue-order and C under replenishment, which once stood
  for ever on stock two orders counted on, finish (`EveryScriptedDemandOfTheExperiment_IsDelivered`).
- **`trips <content-root>` plays no script** (`TripReport`): it flies every shipped site with a field, over 50 seeds, by one bot and by
  a full crew of each basic set of the site's purpose on its first shipped program, and writes down each leg, reason, shot, break and
  line of the report. `tools/replay-diff.sh` compares it as one more report, because no script fights and a script's report has only a
  trip's tonnage. A new field site is in it by being shipped. A steered flight's path is there as a hash: legs and shots beside
  it say what changed.
- The experiment's fixtures are the `e1-*.json` scripts (E1): A, B with its `-alone` control, and
  C. **C is held out**: no controller is tuned on it, or it stops measuring whether a policy
  carries. The `situation-*.json` scripts are a baseline for the rules, not a comparison of
  schedulers.
- **A demand may carry `assign`** (E3), a list of `{ schematic, facility }` pairs: the planner's room
  picks (`OrderRequest.Rooms`), the picker's edit before approval. A pick that moves a job off the room the
  planner would have chosen counts as an intervention, one a job. A facility that cannot run the
  schematic is a parse error, because the picker never offers one; an unbuilt one is refused by planning.
  E3's go/no-go is `docs/reviews/2026-10-10-e3-experiment-report.md`.
- **The unfinished vessel is played by policy, not by script** (unfinished vessel spec, "How we
  know it works"). A script may carry `buildOrder`, bare slots of its scenario, each once; the
  `scripts/unfinished/first-*.json` scripts give one per first choice. The policies `attentive`
  and `relaxed` (`UnfinishedPlay`, rest 0 and 600 ticks between an unloaded pad and the next trip)
  build Pad 1, make miners, fly, UNLOAD (`PadCargo.UnloadCommand`), and, once Pad 1 is built, prepare and
  build the first unbuilt slot of the order (the Components its bulkheads take, and then the bulkheads in one order for the whole remainder, which
  `SpacePreparation.Remainder` offers and withdraws while an order sends it), each move through a shell
  projection. The first space waits for Pad 1 because preparing first spent the opening metals' factory
  time. Two moves are a sensible player's answers to the rules' two visible stops, in the policy's own
  code and never the kernel's: the pad, or a room with goods going home to the hold, saying storage is full
  ejects 10,000 kg of Matter Mix (or all that is free; never for a full hangar, which an eject cannot help), and a room that has said for a minute that it lacks something nobody is making,
  mined material and what reactors make excepted (they make what every order needs), has that part ordered, all its order lacks, and moved above it, which is the way out the screen names. It never cancels. With no build
  order they decide nothing. The report then gains a `Facilities finished` table, with the ejects and the
  mining counted up to the last facility built and over the whole run (`ReplayResult.Ejected`, `.Mined`):
  a run goes on to its `endTick`, so whole-run counts are not what finishing took. `tools/replay-diff.sh` runs the
  `unfinished/` scripts under these two policies and the others under the other two.
  `EverySlot_CanBeFirst_AndAllFourAreFinished` is `[Category("Slow")]`, run by hand and not by CI: four first choices, two policies and batch 1 and 5, sixteen runs, none
  ignored, no finishing tick asserted, and a run not finished by `endTick` fails only if it built nothing
  in its last 20,000 ticks (otherwise it runs further). The times are in
  `docs/reviews/2026-12-16-room-programs-first-measurements.md`. `Pad1IsBuilt_AndTheFirstMinerFlies_WithinThe600Ticks`
  is quick. `OneBuildOrder_RunTwice_GivesByteIdenticalReports` and `AVesselThatMisspentItsMetals_StillGetsAMiner`
  (26 operational hours) are `[Category("Medium")]`, being three quarters of this suite's time between them.
  In the second, nobody orders metal, because the reactor makes what Pad 1 and the miner need
  from void dust by itself (reactor program spec, Decision 3). `--ignore-hash` drops the
  final-state hash line for a commit that moves the save version.
