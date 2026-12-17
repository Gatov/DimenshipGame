# Dimenship.Core — the kernel

Loaded when working in `src/Dimenship.Core/` (and, by import, `tests/Dimenship.Core.Tests/`). The loader's rules for the JSON format are in `dimenship/content/CLAUDE.md`; read it before changing `Content/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

## Namespaces

| Namespace | What lives there |
| :--- | :--- |
| `Content/` | The catalog and scenarios: `ContentCatalog`, `Scenario`, `Archetypes`, the JSON loader (`JsonContentSource`) and its file-system seam (`IContentFileSystem`), and where an item may be stored: `ItemAcceptance`, one question over `BotAcceptance` (it also asked `WorkpieceAcceptance` until the workpiece tier went, room programs spec Decision 8). `StoryLock` is the one question of whether the story has opened a site: `ClosedBy(site, storyLocks, flags)` answers the flag the site still waits for, or null, and `IsOpen` is that being null, so the kernel's launch and the launch composer cannot each decide it. |
| `Simulation/` | `SimulationEngine`, `WorldSnapshot`, `Ids`, `Quantities`, `Units`, `SimEvent`. The engine is one partial class across ten files by concern: `SimulationEngine.cs` (state, `Advance`, `Tick`, the forwards to its collaborators) and `.Commands`, `.Validation`, `.Production`, `.Transport`, `.Power`, `.Claims`, `.PlanCommands`, `.Explanations`, `.Expeditions`. A new member goes in the file of its concern; `Tick` stays the one place the phase order is written. Beside it are four internal, stateless collaborators, each built over the catalog and the state and never handed the engine, so none can read its per-tick scratch: `Resolver` (archetypes, rates, queues, effective priority), `StorageMath` (stock, free stock, room, volume, the writes; a write to a storage the vessel lacks throws), `SnapshotBuilder` (the snapshot, given the tick's deltas as an argument) and `EngineWorldView` (the planner's `IWorldView`, which the engine still implements by forwarding, with `AmendView` a decorator over it). Each has direct tests (`Collaborators.Over` builds them with no engine). |
| `Production/` | `SchematicDefinition`, `SchematicCatalog`, `ProductionTask`, `TransportTask`. |
| `Planning/` | `ProductionPlanner` (pure) over `IWorldView`; `Planning/Draft/` — immutable `PlanDraft` requirement graph, `PlanDraftEditor.Create` / `Adjust` / `Approve`, flattened to `ProductionPlan` on demand. |
| `Orders/` | The room programs' planning (spec `2026-12-16-room-programs-design.md`, built beside `Planning/` until it replaces it): `OrderPlanner.Plan` (pure) over `IOrderWorld` turns an `OrderRequest` into an `OrderPlan`, one job per recipe, makers first, each with its room. Items are visited users first, so an item's whole need is summed before its recipe is chosen once; a passively made item (hydrogen) is neither a job nor a shortage. A goal so large its runs would pass `int.MaxValue` is refused (runs are a quotient and a remainder, never `CeilDiv`, which wraps); a goal sent to a slot or an assembly target is not counted as staying in storage. The engine answers `IOrderWorld` through `Simulation/EngineOrderWorld` (rooms are built, commandable factories and reactors; `HangarPlacesLeft` counts bots inside, on their way in (a room's return by what it has aboard), away, made and still in a room, and still to be made by unfinished orders; `CountedOn` reads unfinished orders in rank order, held ones too) and plans with `SimulationEngine.PlanOrder`. Its refusals name items, rooms and recipes in the player's words through `IOrderWorld.LabelOf` / `NameOf` (a recipe is `Basic Metals from Matter Mix`, having no label of its own), because the composer shows them as they are. |
| `State/` | `State/Orders.cs`: `WorldState.Orders` is the `OrderBook` (every order in placing order, the 128 latest finished kept, and `Ranked`, the unfinished ones top first; a new order joins at the bottom, `RankOrder` moves one and keeps the rest in order), and each room's `Batch`. A job is a `TaskInstance` in the registry and in **no executor's queue**, which is what keeps the old rules from running it; it is never retired with the registry's window, only forgotten (`TaskRegistry.Forget`) when the book drops its finished order, so a long order never loses its first jobs. `PlaceOrder` checks the plan against the world now (rooms built and able, recipes unlocked, the hangar's places) and never replans it; a storage order with no jobs is complete at once only when the hold's free stock covers the whole goal at placing; one with no job because of a shortage or a passively made item (hydrogen) stays active and ranked. Every facility carries a `Program` (the catalog's first on seeding), `BatchRuns` (1 to `SimulationEngine.MostBatchRuns`, 99), a `Batch` and `PendingScrap`; a haul carries a `HaulPurpose` and the job and order it serves. **The rooms run them** (`SimulationEngine.Rooms.cs`, `.Hauls.cs`, `RoomReadings.cs`; Task 5): in a world with orders, a room with no old task queued runs its program. An empty room (no batch, no scrap) calls whole kits for its **first job** (`RoomList.Of`: the first unfinished job of a non-held order, by rank then place; it never skips one), cut to the runs left, to the whole kits **free** in the hold (`StorageMath.SetAside`: unloaded calls and deliveries out of it) and to the most that fit beside the room's stock and cargo with one output (`RoomReadings.Fits`); one `Call` haul per input per kit on the fastest built line, the changeover (60 ticks) starting on the call's tick. Rooms call by order rank, then declaration order. A run starts when its kit is in the room, and after every room has worked `SendHome` returns what the batch no longer needs (to the hangar for a bot), then lets go of a finished batch, and `CompleteOrders` completes an order whose jobs, batches and hauls are done (a bot's by `Delivered`, counted as its return lands). A haul writes no event and is **forgotten** on its last landing, never retired; a job writes `JobStarted` / `JobFinished`, an order `OrderCompleted`. `FacilityInstance.Wait` (`RoomWait`, with `Missing` and `SomebodyIsMakingIt`) names why a room is not working every tick, and its utilization is filled from it. `StorageFull` is named only when goods leaving the room cannot go home now for want of room there (`RoomForHaul` of their home is 0), at a refused call, in a room with no job left (where it was `NoOrders` until random play's seed 911), or mid-batch when the batch's own call also cannot load into the room; a kit free in storage that waits on goods leaving normally reads `GoodsLeaving` (appended last, counted as waiting for delivery). `SomebodyIsMakingIt` is whether help is coming (Decision 6), one definition in `SomebodyMakes`: a built passive source, a job left of an order not held in another room (a job in the waiting room itself sits behind the job that waits), or some of the item already made and on its way to storage (`OnItsWayToStorage`: Scrap waiting in a room, a `Return` or `Unload` to the hold not fully landed, a run of an order's job in hand or waiting to be put down, whatever its order); a delivery to a slot, goods set aside for or staying in another room and a pad's hold nobody unloads are not; any amount counts, and goods that cannot land for a full storage still count (finding 2). A reading only (random play's finding 8). The book keeps a finished order past its capacity while a haul, a batch or a changeover still names it. **Hold, release, cancel and eject** (Task 6; Decisions 2, 5 and 9) are commands: `HoldOrder` and `CancelOrder` share `LetGoOfBatches` (each batch's `Kits` drops to `Started`, each unfinished call is cut to what it loaded by `CutCalls`, and a call left with nothing on its way is finished and forgotten at once; set-aside stock is derived from calls, so it frees itself), and a batch with no run in hand is let go at once. A hold loses nothing; holding an order no room has called for is allowed (it is how a room waiting on material is passed over), holding a held one, releasing one not held, and any of the three on an unknown or finished order are refused. A cancel also scraps a **factory's** run being made (`ScrapRun`: `PendingScrap` += the inputs' `WeightOf`, the run stopped, its energy spent); a reactor's run, a run waiting to be put down, and any run on content with no Scrap item finish instead. Jobs with nothing in hand complete at once, one with a run in hand when `PutDown` lands it, and neither writes `JobFinished`, which means made in full. Scrap is put down in the room before anything else the room does, when it fits with cargo aboard, and goes home as an ordinary return; until then the room is not empty and reads `StorageFull` or `GoodsLeaving` by `GoodsCannotGoHome`. A hold or cancel mid-changeover lets the changeover go on; a call toward the same recipe takes it over (no second 60 ticks), toward `Configured`'s abandons it, toward a third restarts it (`SetUp`). `EjectStock` withdraws from the main hold only, any item (the owner, 2026-12-17; the `ejectable` mark that limited it to the raw materials is gone, random play's finding 7), at most its free stock (present less set aside less old-plan claims). **Deliveries and unloading** (Task 7; Decision 7): an order whose goods go to a slot (`Destination`, or its `AssemblyTarget`'s buffer, `StorageMath.DestinationOf`) makes, in the call phase right after its own rooms have called, at most one `Delivery` haul a tick of what is free in the hold, up to its goal less `Delivered` less what its deliveries carry, and up to `StorageMath.RoomToSend` (room with cargo aboard and every call and delivery still to load counted), on the fastest built line; it is set aside like a call. A held order, and a bot's (it goes to the hangar as the room's return), deliver nothing; one with no built line or no room waits. `Delivered` counts arrivals, and the order completes when its jobs are done and `Delivered` reaches the goal. Hold and cancel also cut the order's deliveries to what they loaded (`CutDeliveries`, beside `CutCalls` over one `CutHauls`): cargo aboard arrives and counts. `PlaceOrder` checks a slot order with `RequireDeliverable`: the destination takes the item, a line from the hold reaches it built or will be laid by preparation (a bare slot's supply line, a slot's lines not in `LinesLeftUnbuilt`), and the old `RefuseSurplus` with its own wording, so a slot is never ordered more bulkheads than `StorageMath.Owed`, which now also takes off what every unfinished order sending bulkheads there has still to send (old plans and orders alike, until Task 12). **Nor is an unbuilt slot sent a construction unit it does not need** (the owner, 2026-12-17; random play's finding 4): `RefuseSurplusUnits`, called from `RefuseSurplus` so orders and old plans are asked alike, refuses a unit of another facility's kind and more of its own than `StorageMath.UnitsOwed` (one whole unit less free units in the buffer and `OnItsWay`, the sum `Owed` reads too), in every space state until the slot is built, worded `'{slot}' needs 1 more {unit} and cannot be sent 3.` A construction unit for a slot not ready waits in its buffer and commissions when the space is ready, as before. `UnloadPad(pad)` makes one `Unload` haul per item of the pad hold's free stock on the fastest built line home, each loading only what storage takes (`DestinationFull` while full); refused for a non-pad, an unbuilt pad, an empty hold, no line home, or an unload already under way from it. A launch now asks `StorageMath.FitsBesideReturns` (stock, cargo aboard and yield beside the room held for expeditions away) instead of `RoomBudget.FitsBesideReservations`; a pad's hold has no floors, so the answer is the same. `tests/.../Orders/MaterialLedger` weighs every place material can be (storages, belts, runs in progress as their inputs, waiting scrap, bots on a trip) and checks each tick changes it only by runs finished, trips landed, a unit commissioned and bulkheads fitted. `tests/.../Orders/RandomPlayer` (Task 8) plays seeded random sessions over it with the player's remedies only; its eight findings (rooms waiting on each other, a full hold stopping the extractor, a large order planned whole on hydrogen, three units bricking a preparing slot (resolved: a slot is never sent a unit it does not need), an order for Scrap, an order to a bare slot waiting unnamed, a hold full of goods nothing ejects (resolved: anything in storage can be ejected), a room told nobody is making what is on its way home (resolved: goods on their way are help coming)) are in `docs/reviews/2026-12-16-room-programs-first-measurements.md` and pinned in `KnownStallTests`, unfixed pending the owner. The save refuses by path a batch size outside 1..99, kits or started below 0 or started above kits, negative scrap, scrap waiting on a facility that is not a room or under content that marks no scrap item (`CheckDrift`, since it reads the catalog), a goal not positive, delivered outside 0..goal, a job in a queue or the retired window, a purpose on a `Produce` task, a `missing` beside a wait that is not `MissingMaterial`, and `somebodyIsMakingIt` with nothing missing named; `MissingMaterial` with nothing named is still legal, because a room on the old rules reads its wait from its category and names nothing (tighten in Task 12). A world with no order runs the old rules everywhere. `WorldState` and its ledgers, `VesselState`, `ScenarioSeeder`, and `State/Save/` (the save DTOs and `WorldSave`). `WorldState.StoryLocks` and `StoryFlags` are the story's two facts the kernel keeps (the Gotchas have the rules). |
| `Presentation/` | `BaseGraphLayout` / `BaseGraphNodes` — grid cells, not pixels. `ConstructionProgress` — one unbuilt slot's phase, projected from a snapshot and thrown away. `WaitCause`, `StockLocations` (what is where for one item, and what is bound for one storage) and `ExecutorCondition` (a facility's standing: waiting, throttled, held or blocked) are projections of the same kind. So are U4's `BuildQuote` (a construction draft's maker, cost from the hold, shortages, warnings and blocks), `FacilityQueue` (a facility's unfinished work, current first, by plan) and `MoveOptions` (where a plan's stages could move). `ConstructionOrder` is the order that builds one slot (one whole unit into the slot's own buffer), which the inspector's BUILD and the build composer both draft. `RecipeOrder` is its counterpart for an item: the `OrderGoal` for one run of the one schematic that makes it, which the Loadouts mock's ASSEMBLE presses and shows the cost of. It takes the scenario and delivers a **bot to the hangar** of the first mission dock in declaration order (the scenario and not the snapshot, because a pad not yet built still names it, so ASSEMBLE on a new campaign has a place to put the bot), and anything else to the main hold; `RecipeOrder.Destination` is that choice alone, which the Operations composer's Produce reads too (Ruling F-2). It answers null when two schematics make the item, because a button that picked one would show one cost and spend another, and `UnderWay` is what turns ASSEMBLE into ASSEMBLING until the plan finishes, so a second press cannot order a second bot; it counts only a plan delivering where `For` orders, the main hold or a storage some executor names as its hangar (a hangar takes bots only, so a plan delivering there is a bot's), so a plan carrying a bot to a factory that works it is not read as assembling one (an unfinished **order** to the same places counts too, read beside the plans until Task 12, because the replay harness places orders already), and `Progress` is the plan's steps done of its whole, which ASSEMBLING shows (`ASSEMBLING · STEP 2 OF 3`). `RecipeSupply` reads that order's draft per input of the recipe: held, made (naming the chosen schematic's inputs, so the cost readouts say `FROM HYDROGEN`), or short (a `MaterialShortage` or `LockedSchematic` naming it or any row beneath the row that makes it; `NoExecutorOrLine` is not read, because hydrogen under a synthesis row always carries it while the passive extractor makes it). `ItemTiers` sorts the catalog's items into raw, processed and construction unit, derived from schematics and archetypes and never authored (Scrap is raw: only the recycling, by request, consumes it, and nothing makes it). `ItemTiers.Base` is the materials the vessel plans with (raw, or made from raw alone, less Scrap, which no plan spends), and `MadeGoods` the stored goods past that step. `PadMissions` (a Launch Pad's mission under way plus the last one finished, which is D13's "views show what is current" filter written once, so the pad card, the inspector and the demo cannot each filter differently) and `PadCargo` (`Unload`: what a trip brought home to the pad's hold, netting transfers already queued off it so a second press queues nothing twice, and keeping nothing back, because a launch crews from the hangar and a pad's hold never holds a bot; and beside it `UnloadCommand`, the room programs' `UnloadPad` for a built pad with free cargo and no transfer out of its hold unfinished, null otherwise, which the replay harness presses and the shell will at Task 10) are projections of the same kind. The base graph once drew a resource strip from these, a tile per base material above the graph; it was removed when Resource Storage became a wide card that lists the hold's contents itself, and the graph took the room. An item's capacity is read in the inspector when the storage is selected (`1,500 kg / 200,000 kg`, with a bar); its net rate is on the snapshot (`ResourceStock.NetRatePerTick`) and no surface shows it. `SpacePreparation` is one slot's space as the inspector reads it (state, price, fitted, the hold's free stock of the material (what plans hold there is not counted, since an order draws free stock only), the newest active plan for it ending at the slot's buffer, and the `OrderGoal` for everything still owed, null unless the space is preparing and owes something; `Owed` is already net of what plans still send, so a covered space offers nothing and a partly covered one offers what is left); it names no content id, taking the hold as an argument and the material from the snapshot. `DrawnGraph` says which lines and clamps the base graph draws on a vessel with unready hulls: a line with an end at an unready slot's buffer is left out, except a built one ending at a preparing slot's (its supply line). `ConstructionProgress.FindPlan` skips plans whose goal is the preparation material, so a finished preparation plan never reads as the slot's construction. **The projections read orders beside plans** (room programs plan, Task 10; the plan readings go in Task 12), and a slot or bot built by either is read once: `ConstructionProgress` attributes the newest order for the slot (by `AssemblyTarget` or destination, never the preparation material) before any plan, and reads its phase from its jobs and the waits of the rooms on them (`Order`, `ActiveOrder`); `ConstructionOrder.Request` and `RecipeOrder.Request` are the same orders as `OrderRequest`s, and `RecipeOrder.Progress` counts an order's jobs done; `SpacePreparation.Order` / `RemainderRequest`; `BuildQuote.For(OrderPlan, snapshot, catalog)` (with `Notes` from `WaitText.Warnings` and the plan's `Refusal`); `RecipeSupply.Of(OrderPlan, ...)`; `ExecutorCondition` stands a room on its program by its `RoomWait` in a world with orders; `StockLocations` lists a room's waiting Scrap (`StockPlace.Scrap`, appended). The snapshot's `ItemStock.Held` now counts stock set aside for unloaded calls and deliveries too, so free is `Amount − Held` everywhere; the snapshot also carries `Hold`, `Scrap`, `RoomState.PendingScrap` and each task's `Purpose`. New: `WaitText` (a room's wait in the player's words, sharpened over the snapshot to `ON THE WAY` (only a room's return or a pad's unloading into the main storage, or Scrap waiting to go home; a run in hand reads `BEING MADE`), rooms `WAITING ON EACH OTHER` (a room on a loop names its loop and itself last; a room behind one names the first loop it reaches and not itself; two loops are never merged; any help in hand, the kernel's `OnItsWayToStorage`, rules the reading out) and `STORAGE IS FULL`; a mined material nobody is bringing reads `MINING ONLY`, as the composer's warning does, under `ON THE WAY` and the loop; `WaitText.Time` names a time share by the wait it counts, so Throttled is `NO POWER` as in the plan's copy table), and an order plan's warnings, whose `NOTHING ABOARD MAKES` uses the room's test: no recipe in the catalog, locked or not, and no site), `RoomReport` (a room's program, batch, wait, time shares adding to 100, its jobs by rank, and `Choices`, every program worded at the room's batch with the current one marked) and `OrderList` (the ranked orders with names like `BULKHEADS #1`, statuses including `WAITING: PREPARE THIS SPACE FIRST`, and their jobs; `CancelScrapsARun` is the kernel's `ScrapRun` rule read off the snapshot (a factory's run of one of the order's jobs in hand with work left, and content with Scrap), and `ArmedCancel` words the armed CANCEL by it). `HeldStock` lists who holds what in one storage (a room's unloaded call `CALLED BY {room}`, an unloaded delivery `TO BE SENT TO {slot}`, an old plan's claim `HELD FOR PLAN #n`; a slot no facility owns is named by its storage's label, never its id), and per item it sums to `ItemStock.Held`, the figure the inspector shows beside the amount. `ExecutorCondition.For(snapshot, catalog, id)` sets `Cause` to `WaitText.For` for a room on its program that is not working, so the room's card and its inspector read one sentence; a room waiting for delivery or for goods leaving is `Waiting` with no postpone reason, and only `MissingMaterial` maps to `InsufficientInputMaterial`. `Orders/RecipeWords` words a recipe (`Basic Metals from Matter Mix`) for the planner's refusals, the engine's placing refusals and the shell alike. |

## Determinism contract

- `SimulationEngine` holds **no wall-clock reference and constructs no random source**. All time
  enters through `Advance(long ticks)`; randomness comes from `WorldState.Random`'s per-domain
  streams (`RngDomain` is append-only, and a shorter saved array is extended rather than rejected).
- Pause, speed multiplier and catch-up live in `SimulationDriver` (the Godot layer), deliberately
  outside the reproducible path.
- **Declaration order is the determinism contract.** Content order, executor order, item order — a
  helper that reorders anything is hiding a bug. `WorldBuilder` in the tests preserves it for this
  reason.
- **A tick advances expeditions, then the rooms' calls, then transport, then commissioning, then
  production (a room on its program takes its own step there), then sending home, in that
  order.** A mission steps one timed phase and, once docked, lands its cargo: a landing is an
  unload, and it comes first for the reason a belt unloads before it advances: cargo an
  expedition lands this tick can be picked up by a line leaving the pad this same tick (`ReturnedCargo_IsPickedUpByAnOutboundLine_TheTickItLands`). Commissioning is
  the phase between them: for each unbuilt facility whose archetype names a `ConstructionUnit` and
  whose local storage already holds a whole unit (1000 milli-units of it), the phase withdraws
  exactly that much, sets `Built = true`, and emits `FacilityBuilt`. The placement is the
  determinism contract itself — a unit a transport delivers this tick commissions this tick, and
  the facility's first production run is next tick, never the same one. Local storage is the
  interim stand-in for an upgrade socket
  (`docs/superpowers/specs/2026-08-20-recycling-refit-and-construction-design.md`); nothing here
  builds a line, which stays authored `Built` and only that.
- **A transport line is a conveyor that holds cargo.** A line has an authored `LengthTicks` and a
  `Belt` of exactly that many slots, index `0` at the destination end. Its tick is **unload, then
  advance, then load**: unloading first is what keeps material reaching the head usable by
  production the same tick; advancing before loading is what makes a slot loaded now sit a full
  `LengthTicks` from being deliverable. One slot holds one item for one task, because a line
  services at most one task per tick — which is why **capacity is `ThroughputPerTick × LengthTicks`
  and is never authored**. **A line books room at its destination when it loads, and loads only
  what will land** (`docs/superpowers/specs/2026-12-16-co-input-room-design.md` Decision 1): cargo
  aboard counts against the destination's room from the tick it is loaded (`Room`, `Fits` with
  `countAboard`, the launch), the line loads the first transfer in its usual order whose destination
  `RoomBudget.Bookable` allows, no more than that, and nothing if none can book (no fallback). A
  transfer passed over for room, or left waiting, postpones `DestinationFull` on its own row while the
  line reads `NothingToCarry`; a transfer with nothing spendable at its source reports the source's
  reason instead. So material that will not fit **waits at its source**, not on the belt. A head that
  cannot be emptied still **freezes the belt in place** (nothing advances, nothing is picked up, the
  fill stays where it was), but that is now a defensive path play never reaches, and its tests write
  the cargo aboard by hand. The
  opposing direction of a two-way link is a separate `TransportInstance` with its own belt and
  `BlockReason`, and no code path lets one stop the other. **Blocked means cargo it cannot put
  down, and nothing else**: only a frozen belt sets `AllQueuedTasksBlocked` and a `BlockReason`, and
  the transport `Postpone` deliberately does not touch the line. Queued work that could not be
  picked up onto an empty belt is `ExecutorStatus.NothingToCarry` — transport-only, no reason, not a
  fault — because the shortage belongs to the storage upstream, which reports it already; the
  transfer still carries `InsufficientSourceMaterial` on its own row. A line still delivering with
  nothing left to pick up is `RunningTask`, because a belt draining after its source ran dry is
  working. Progress counts **deliveries**
  (`MovedQuantity`); pickup is counted separately (`LoadedQuantity`), and `Current` clears when a
  transfer is entirely aboard rather than when it completes, so the belt is never parked between two
  hauls. Conditions gate pickup only — cargo already travelling always arrives. This is the GDD's
  §5.10 promise (*a part in transit is never lost*) made real; before it, `TryMove` withdrew and
  deposited inside one tick and nothing was ever in transit. See
  `docs/superpowers/specs/2026-09-04-conveyor-belt-design.md`.
- **Every room rule at a facility buffer reads one sum** (`RoomBudget`, co-input spec Decisions 2
  to 4 as revised at Task 4; the measurements are `docs/reviews/2026-12-16-co-input-room-replays.md`). Per item, summed over the
  *owners* (each plan, and "no plan" for free stock and work queued by hand): the most of what that owner
  holds there plus its cargo aboard plus its run outputs pending, and its *floor*: one run's kit of each
  input of its admitted tasks that have a run still to start, plus one run's output of each of its admitted
  tasks, per facility. **A plan's floor is met by its own stock only**, because claims make another plan's
  holding unspendable to it. **A facility's configured schematic keeps no floor**: a set-up for work nobody
  ordered held half of Factory Alpha's buffer for a construction unit and kept a different unit's kit out
  for good. The sum must fit the buffer, less what expeditions away will bring back. **Admission** is the
  longest task-id prefix of the unfinished `Produce` tasks working out of the buffer, held or not, whose
  floors fit; it is derived once per tick in `Tick` (`AdmitWork`, after expeditions and before transport, a
  step and not a phase), never saved. A booking (by the transfer's plan), a run's start
  (`RoomBudget.RunFits`) and the launch all measure that sum, and nothing else holds room back. An input
  the booking plan's admitted work does not take, and some queued work there does, books nothing. Only the
  *head* (the owner of the first admitted task not held) books above its own floor, each of its inputs that
  arrive by line capped at its share of what is left (Decision 4 taken within the head); every other owner
  books to its floor. Work queued by hand is the residual owner: its floor counts every plan's stock above
  that plan's floor, so free stock a claim takes never raises the sum. **Room is first come, first served**
  (the owner, 2026-12-16): priority never reorders admission, so a newer, more urgent order waits behind older
  kits, and priority ranks selection among work that has room. Consequences that read oddly: a buffer
  brim-full of a run's own input admits no run, because its output floor has no room, which a feed into a
  buffer with nothing queued can cause; a run whose earlier output still sits in the buffer above the floor
  waits for it to leave; and a held plan keeps its kit's room, so work queued behind it may wait for the
  release (`ReplayTests.AHeldPlansStock_IsNamedBehindTheRunsItBlocks`). **A plan covered by stock it did
  not make stops making the rest** (fix round 1): a run or leg that draws free stock at a facility buffer
  lowers its plan's need without lowering its inbound, so at the end of the transport and production
  phases `SettleCover` cuts the plan's unstarted runs making that item there (whole runs, through
  `ApplyCut`), or its legs bringing it where it makes none, settles their inputs and sources in turn, and
  takes a sub-run remainder from free stock or off the hold leg. Without it the surplus came home free
  beside the press's output floor and a cancel beside two orders left a frame waiting for good. Cover in
  the hold is not cut (no room is kept there, and it would spend a finished order's goods). A task with
  nothing left to deposit (a cut switch-over target) keeps no output floor. The steps the spec's proof
  bounds and does not discharge are `RelinquishStock` / `ReassignStock` (not offered by the shell), an
  arrival beyond need (a cover remainder no hold leg absorbs, or cargo an amend's cut left aboard) and an
  amend's trim; each is bounded by the stock it moves and lasts only while the giver's floor counts it
  (spec, Decision 2). `RoomWatch` (tests) re-derives the sum independently and checks it every tick of the
  shipped orders.
- **`Built` gates an executor everywhere.** An unbuilt facility or transport line draws no standing
  power, is stepped by nothing, is invisible to `ProductionPlanner`, and is refused by
  `SimulationEngine.Enqueue` — the two old task entry points and today's one collapsed into a single
  check. Its local storage still accepts a delivery, because holding back the room commissioning
  needs would be exactly what stops it from ever completing.
- **`Commandable` gates scheduling the same way.** A passive source (`commandable: false`, the
  Emergency Hydrogen Extractor) is listed by `IWorldView.Facilities` flagged `Commandable = false`,
  never chosen by the planner, and refused by `EnqueueProduce`
  with the content loader's sentence. The planner therefore cannot quietly pick it; Hydrogen on the
  shipped vessel is honestly `NoExecutorOrLine`.
- `PostponeReason.ConditionNotMet` is **appended last**, deliberately: declaration order is
  root-cause priority (see `PostponeReasons.RootCause` in `Simulation/Ids.cs`), and a task script
  whose start condition is false must still report a missing input or a full destination over the
  condition, so a factory short of ore is never told it is gated rather than starved.
- Dictionaries built in the engine constructor are **indexes rebuilt from state, never saved**.
- The save contract is that `(catalog, state)` is sufficient: advance 500 ticks, save, load, advance
  500 more must equal advancing 1,000 in one go, byte-for-byte.

## Save format

`src/Dimenship.Core/State/Save/` — `SaveFile.cs` holds one DTO per state type, mirroring the tree
rather than reusing it, and `WorldSave.cs` maps between them.

- `SaveEnvelope` carries `saveVersion`, `contentVersion`, `savedAtTick` around the world. Versions
  live on the file, not inside the world.
- A line's belt is written **sparsely, sorted by position** — the occupied slots only, never an
  array with a null per empty one. A saved position the belt no longer has is reported as content
  drift, not clamped or dropped: both would be a vessel silently changing how much material it owns
  across a load.
- Every DTO field is **nullable**, so a missing field is a reported error rather than a silent
  default. `[JsonUnmappedMemberHandling(Disallow)]` rejects unknown fields. Restore reads every
  field through `SaveFields`, never through `??`, except the two appended after their version
  without a bump: a utilization window's `held` (absent loads as zeros) and a plan's
  `lastProgressAtTick` (absent reads as its commit tick, which every save before K8 relies on). `EveryFieldTheSaveWrites_IsReportedWhenMissing_UnlessTheStateHoldsItAsOptional`
  walks a written save and removes each field in turn, so a new field read through a default
  fails it by name. Enums are read by exact declared name; `Enum.Parse` would throw out of the
  loader, and `TryParse` alone accepts `"42"`.
- **Sets are written sorted** and ordered collections as arrays, so two saves of one world are
  byte-identical and a diff between saves means something.
- Saves are **version 7**, which added the room programs: `orders` (every order the book keeps and the rank
  as its own list of ids), each facility's `program`, `batchRuns`, `batch` (optional), `pendingScrap`,
  `wait`, `missing` (optional) and `somebodyIsMakingIt`; the utilization arrays are `waitingForDelivery`,
  `missingMaterial` and `storageFull` where they were `waitingInput` and `waitingOutput`,
  and each task's `purpose` (required) with `forJob` / `forOrder` (optional). A task's own `priority` and
  `held` are written only for a task **queued by hand**: no plan's task, no order's job, no haul. A rank
  that is not exactly the unfinished orders once each, a job that names no production task with a run
  count (or a plan's task, or another order's job), a batch for no order's job in that room, and a haul
  naming an order or job that is gone are reported by path; a program the catalog lost is drift.
  Version 6 added each facility's `space` and the vessel's `preparation` (unfinished vessel spec
  Decision 9); `preparation` is optional (null on a whole vessel) and a space's `supplyLine` is too; its
  prices are restored from the save and never compared with the scenario's, so a retune is not drift,
  while a changed supply line or bare slot is, at `vessel.facilities[i].space`. A space no play could
  leave (fitted past its price, ready short of it, built while not ready, starts fewer than spaces
  started) is reported by path.
- **Every save before version 7 is refused, and nothing upgrades one** (the owner, 2026-12-16): `This save
  is version {n}. This build plays by new production rules and reads version 7 only.` A version 6 world is
  plans, claims and queues, and no order, rank or batch can be made from them without guessing. The four
  upgraders (`PriorityMovesOntoThePlan`, `ClaimsStartEmpty`, `NothingQueuedByHandWasHeld`,
  `EverySpaceWasReady`), `ISaveUpgrader` and `WorldSave.Upgraders` are deleted, not kept as a seam. No
  released build wrote a player save, and the demo's checkpoints are re-recorded by
  `tools/Dimenship.DemoCheckpoints`. A holding the world cannot back is reported, never clamped.
- **The save carries the story's two facts, `storyLocks` and `storyFlags`, and they came in version 5** (step C): no
  released build wrote a v5 save, so adding them needed no bump, and the demo's checkpoints
  were re-recorded with them (`"storyLocks": false`, `"storyFlags": []`, and nothing else moved). Both are
  required and read through `SaveFields`, so a save missing one is a reported error. The flags are written
  sorted by an explicit ordinal sort, as `progress.flags` is, and written even when empty. Two drifts are
  reported and never absorbed: a save whose `storyLocks` differs from its scenario's (the report names the
  scenario), and a recorded flag no site's `unlock` names (at path `storyFlags`, the flag named, not
  indexed, because the world holds a sorted set and an index would not match a hand-edited save).
- A newer `saveVersion` is refused rather than half-read. Content drift (a save naming an id the
  catalog no longer has) is **reported, listing every reference**, never absorbed. So is the
  reverse: a storage, facility or route the scenario has and the save lacks (K4's treatment lines
  were the first) is named per node, never added to the loaded world in silence.
- Restore records each plan through `PlanRegistry.Record`, as a commit does, and nothing else can
  add one: `Plans` is read-only (R7), because a plan added past `Record` leaves its tasks reading
  as queued by hand.
- Every load resumes paused. `TimeFlow` is not saved; `AutoPauseOnCriticalAlert` is, because it is a
  preference the player set.

## Gotchas

- Adding a `RngDomain` is append-only. Inserting one in the middle re-points every existing save.
- Facilities with `commandable: false` (the Emergency Hydrogen Extractor) must stay unschedulable —
  no scenario may queue a task on one, and no program may target one. This is a GDD rule, stated
  three times.
- `ProductionPlanner.MaxDepth` (32) turns a cyclic schematic chain into a diagnosable shortage
  rather than a stack overflow.
- **A recipe is chosen by what can pay for it** (`2026-12-16-kilogram-economy-design.md`, Decision 5;
  `PlanDraftEditor.ChooseRecipe`). Among an item's unlocked schematics, in declaration order: the first
  whose every input what the draft has left covers for the whole shortfall's runs (the `_budget` once an
  earlier row spent the item, the hold's free stock before; one run's cover is not cover); else, if
  `IWorldView.CanMine` is false, the first whose every input a passive source is set up to make
  (`PlannerFacility.Setups` of a facility with `Commandable` false); else the first. An item with one recipe
  returns at once and plans as before. `CanMine` is true while a bot some site with a yield requires is in
  any storage, on any belt, crewing a trip under way, or the output of an unfinished production task. So
  Basic Metals come from Matter Mix when there is enough or a trip could fetch more, and from hydrogen when
  neither: a miner ordered with no metal and no miner plans on the extractor's hydrogen and finishes by
  itself. This replaced `candidates[0]` and the reactor's EMERGENCY SYNTHESIS button. **An open draft
  chooses again** on every refresh and at approval: a preserved production row with neither lock and a
  shortfall takes the fresh path when another recipe is chosen, keeping its step id (`Mint` looks the key
  up) and leaving its old executor behind; a row with either lock keeps its recipe. A re-chosen unlocked row
  silently drops the lock of any locked row beneath it, because that row belonged to the recipe no longer
  chosen, the same class as a row vanishing when its deficit reaches 0. A committed order never
  changes its recipe.
- **A facility is chosen by estimated finish** (K5b, narrow): unoccupied first, then the least of
  queued ticks ahead plus the longer of the stage's work and its slowest hold line plus belt
  lengths, then declaration order. Only routes count, never stock outside the hold. Least run count
  sent situation B's pressing to Factory Gamma and its 4-a-tick line home.
- **The estimate charges one switch-over** (K5c) when the facility is not set up for the stage.
  Set up means its configured schematic, the one a switch-over is loading, any unfinished queued
  task's, or one this draft already placed there (`PlannerFacility.Setups`). A facility never set
  up pays nothing, as in selection. Only the switch in is charged. The switch back belongs to work
  nobody has ordered yet. Without it, situation A sent everything to Reactor Alpha, which switched
  eight times while Reactor Beta stood idle.
- **A recipe a plan may never choose is `byRequestOnly`** (room programs spec, Decision 9).
  `PlanDraftEditor.Candidates` leaves it out, so no draft makes Basic Metals from Scrap behind the player's
  back, and an item it alone makes is not read as `LockedSchematic`. Shipped, `recycle_scrap` is the one.
  It is not the refit spec's forbidden recycle schematic (below): it reverses no build, it turns one
  raw material into another.
- **The workpiece tier and its leg rule (K5b-w) are gone** (room programs spec, Decision 8): a bulkhead is
  one factory run of 800 kg of Basic Metals and four Components, every shipped item a schematic consumes is
  stored, and an input is always required through the hold. A goal's `deliverTo` is now only a bot's, to
  the hangar; a facility with no line to it is skipped, not ranked last.
- When several lines run one leg, the planner picks by **least load, then highest throughput, then
  declaration order**. Throughput sits ahead of declaration order because two lines feed Factory
  Beta's buffer from the hold, the Technical Materials feed at 1 kg a tick and the factory feed at
  50, and declaration order alone sent a whole construction unit down the slow one.
  `EveryShippedUnbuiltSlot_CommissionsFromAQuietVessel_AsFastAsTheFirstLaunchPad` pins it on shipped
  content by asserting the unit's leg rides the fastest built line into each slot's buffer. A unit
  is 1,000 milli-units, so it crosses either line in one tick and the plan's estimate no longer
  tells them apart; that is why the line, not the estimate, is asserted.
- `EnergyState.CapHits` and `StarvedTicks` are independent; reading either alone will mislead.
- **Priority ranks first in selection, and only among tasks that can start** (K2, D1 Decisions
  2–4). Within the top tier, the old order holds: current task, then `Configured`, then queue
  order.
  - A run in progress is never displaced. A switch-over yields only to a strictly higher priority,
    by retarget, cancel or restart.
  - **Priority does not jump the room queue** (the owner, 2026-12-16): admission at a buffer is
    task-id order, whatever the priority, because reordering it is what could shrink the prefix.
  - `PostponeReason.Outranked` is recorded **only for a strictly higher priority**, never at equal
    priority. That is what keeps a world where nobody set a priority byte-identical to one from
    before K2. Do not "complete" it to equal priority without deciding the setup-preference
    explanation K8 left out.
  - **A plan task's priority is its plan's, read live** (K6a; D3 Decision 1). It goes through
    `SimulationEngine.PriorityOf` and nowhere else. `SetPriority(TaskId)` refuses a plan task and
    names the plan. Only a task queued by hand carries its own `TaskInstance.Priority`, and only
    that one is saved on the task.
  - **`CommittedPlan.Held`** stops a plan's unstarted work. Its tasks between runs, and its
    transfers not yet loaded, are not ready and postpone with `SafetyLock`. Runs in progress,
    switch-overs toward it and cargo aboard all finish.
  - **Hold, release, cancel and amend** are engine commands (K6c; D3 Decisions 6–7). `Hold`,
    `Release` and `Cancel` take a `PlanId`, or a `TaskId` for a task queued by hand; a plan's
    task is refused and the refusal names the plan, and so is a task on a passive source.
    A hand-queued task's `TaskInstance.Held` is saved on the task, like its priority.
  - **Cancel is truncation.** `CutBack` rewrites each task's script to the work already
    started (completed runs plus the one in progress; what a transfer has loaded), and the task
    finishes by the ordinary completion path. No task state was added. The plan becomes
    `Abandoned` *before* its tasks finish, or the last one would mark it complete. Every cut,
    cancel's, amend's and move's, goes through `ApplyCut`, which holds the one extra rule: a line
    lets go of a transfer the cut leaves entirely aboard.
  - **A task a facility is switching over toward is never finished by a cut.** The switch-over
    completes (D1 Decision 4), and `AdvanceSwitchOver` or `TryAbandonSwitchOver` finishes the
    target then. Finishing it at once would leave the countdown with no target to load.
  - **Amend replans the new goal like a fresh order**, against the hold's free stock plus what the
    plan itself holds there (`AmendView`). It plans against the cut without applying it
    (`CutPlan`, `EngineWorldView.AfterCut`) and checks every new task first, so a refusal changes
    nothing and there is no undo. It appends tasks to the same plan, which keeps its id,
    priority and held flag, then trims holdings to the new need. Work already finished or in
    flight is not netted, by the hold-only rule.
  - **A space is prepared by an ordinary plan, and the kernel refuses a surplus at the order** (unfinished
    vessel spec Decisions 2, 4 and 5; `SimulationEngine.Space.cs`). `PrepareSpace` fixes a bare slot's
    price at `Prices[Started]` and builds its supply line, and moves nothing; the bulkheads are a plan
    delivering into the slot's buffer, and `FitSpaces` (the head of commissioning) takes the free ones up to
    the price. **`RefuseSurplus` refuses any transfer of the preparation material into an unbuilt
    facility's buffer beyond what `StorageMath.Owed` says is still owed** (a bare or ready-but-unbuilt
    space is owed nothing), summed per buffer across the batch, in `Enqueue`, `Commit`, `Move` and an order's
    `PlaceOrder` (`Owed` counts unfinished orders' undelivered bulkheads too), and never
    at the belt head: nothing in an unbuilt buffer consumes a bulkhead but the fitting, so a surplus would
    sit there and freeze the line the construction unit comes in on. **An amend of a preparation plan is
    refused** (`RefuseAmendingPreparation`), because an amend replans against the hold and nets nothing
    already fitted or on the line; cancel it and order the remainder. A built facility's buffer is never
    checked. **A large order completes**: one input of a two-input run used to fill the shared factory buffer
    while its co-input waited behind a frozen belt (`docs/reviews/2026-12-16-co-input-deadlock.md`). Lines
    now book room when they load, and every admitted schematic keeps room for one run's missing inputs and
    its output (`RoomBudget`; `docs/superpowers/specs/2026-12-16-co-input-room-design.md`), so one order of
    any size on Free play finishes (`CoInputRoomTests.OneOrderAlone_Completes_...`).
  - **Move (K6d, `MoveWork`) sends a plan's unstarted runs of one schematic to another
    facility.** Only runs whose material has not left its source move: the least of unstarted runs
    and each leg's unloaded remainder per run. A run in progress stays, and so does input already
    loaded. Old tasks are cut, and new runs and legs are appended, on lines picked by the planner's
    route rule. A route with no built line refuses the move, which is what kept the revisit
    chain's forming and finishing on Factory Alpha until the chain went (a bulkhead is one run). Claims are not settled afterwards. This is
    deliberate: need and inbound move together at every buffer. See
    `docs/superpowers/specs/2026-10-10-moving-committed-work-design.md`.
  - **Power on a starved tick goes by (priority, task id), not facility order.** Runs already in
    progress are granted before any facility steps (`GrantPowerToRunsInProgress`). A run starting
    this tick draws on what is left, in visit order, for that one tick. Do not restructure this
    into D3's literal select-all / grant / advance-all passes: that reorders the journal and moves
    deposits relative to selection, so a tick with enough power stops being identical.
  - A trickle-fed urgent task makes its facility ping-pong between it and the work it outranks,
    paying a full changeover each way (`docs/reviews/2026-10-09-k2-priority.md`). That is
    measured, specified behaviour, and the project owner chose to keep it (no setup hysteresis).
    Do not "fix" it in selection; the cure is allocation (K6b, K6c).
- **Anything outside the kernel changes the world through `SimulationEngine.Execute(Command)`**
  (C0; `docs/superpowers/specs/2026-10-09-kernel-command-surface-design.md`). The shell goes
  through `SimulationDriver.Execute` / `ShellActions.Execute`, and the harness and future
  controllers call it directly. The engine's command methods stay public for the kernel suite.
  - An `ArgumentException` becomes `CommandRefused`; any other exception is a fault. That is honest
    only because **every command validates before it mutates**. `Commit` checks every task
    (`RequireQueueable`) before queueing any (`Queue`). A new command must keep that split, or a
    refusal will report "nothing happened" over a half-applied change.
  - **An accepted command leaves a fresh snapshot** (R7). Every command method rebuilds its own,
    because the kernel suite calls them directly, and `Execute` rebuilds after a dispatch whose
    method did not, as the net for a new command that forgets (`Enqueue` once did). A refusal
    keeps the snapshot it had, reference and all.
  - Commands are inputs, like `Advance`: never logged in state, never saved.
- **Committed plans own stock** (K6b, `ClaimLedger`; D3 Decision 5). The ledger stores only
  `held(plan, storage, item)`. Need and inbound are derived from the plan's tasks by `ClaimMath`,
  which the engine and the save validation share.
  - A plan's task withdraws its own holding, then free stock; free stock drawn at a facility buffer
    cuts the plan's own making of that item there (`SettleCover`, above). A plan-less task, and
    commissioning, take free stock only (`SimulationEngine.Free`). Present-but-held stock
    postpones with `MaterialClaimed`.
  - A plan's own delivery is held for it. Free stock is offered to outstanding claims by priority,
    then plan id, skipping held plans.
  - `Available` still means physically present: fill, room and the snapshot read it.
  - Anything that can leave free stock beside an outstanding claim must call `AllocateFree`:
    arrival, commit, relinquish, release, cancel, amend and a completed plan.
    `ClaimInvariantViolations` is how a test checks it.
- **A postponement names its other party** (K8), on `TaskAttempt.ByTask` / `ByPlan`. `Outranked`
  names the chosen task, `MaterialClaimed` the plan holding the stock, and `DestinationFull` the
  other plan holding most in the storage with no room. The names are resolved in `PostponeTask`
  and nowhere else. The snapshot's `WaitingOnTask` / `WaitingOnPlan` read the last attempt, and
  `Presentation/WaitCause` words it once for the shell and the replay.
  - The cause is part of the de-duplication. Waiting behind a different plan is a new attempt
    row and a new event.
  - `AlertCode.PlanWaiting` is the kernel's first alert (`ReviewWaitingPlans`, end of the tick).
    It is raised after `WaitingPlanAlertTicks` without progress
    (`CommittedPlan.LastProgressAtTick`) while waiting behind another plan, skips held plans, and
    clears with its condition. It corrects nothing: aging was rejected.
- **The planner's supply is the main hold and nothing else** (`IWorldView.InHold`), and only the
  hold's *free* stock: what no plan holds. Facility
  buffers, Launch Pad holds, belt cargo and the output of queued work are not supply, even when
  bound for the hold. Two plans ordered back to back each order their own production, and two
  plans that read the same hold stock may both count on it. Sequencing orders and avoiding
  over-production is the player's optimization, by the project owner's decision. A raw material
  nothing aboard makes is still planned around in full and reported as
  `DraftIssueKind.MaterialShortage`, which never blocks approval. `InHold` replaced the
  vessel-wide `Uncommitted`, under which a second order read the first order's output as its own
  and stalled for good. Do not reintroduce netting into the planner; see
  `docs/reviews/2026-10-09-scheduling-baseline.md`.
- A facility's `UtilizationWindow` is filled once per tick, after its step, through
  `UtilizationWindow.CategoryOf(Status, BlockReason)` and nowhere else, except a room on its program,
  which is filled from its `RoomWait` through `CategoryOf(RoomWait)`; the categories are Working, Idle,
  WaitingForDelivery, MissingMaterial, StorageFull, Throttled, SwitchingOver and Held, and no save names one by number. Its categories sum to
  `Measured` exactly, and `Measured` is the divisor, not `WindowTicks`. `Held` was appended last,
  and a save without it loads as zeros. A new `PostponeReason` must be placed in `CategoryOf`, or
  the tick that first reports it throws.
- The `TaskRegistry` retires finished tasks into a bounded window (512), as does the journal. Do not
  make either unbounded.
- **An expedition is a launch, four timed phases and an unloading** (publisher demo, Plans 1 and 2;
  `docs/superpowers/specs/2026-12-11-publisher-demo-design.md` D6–D7 and D13; launch holoscreen spec
  Decisions 2, 7 and 12; step B). `LaunchExpedition(Dock, Site, Bots = 1)` is a C0 command: it takes a
  site's `requires`, one whole bot, **times the crew**, from the pad's **hangar** and records a `Mission`,
  which the save already carried. **The crew is the manifest**: it is the bot items' quantity in
  `Mission.Manifest` over a unit, and one when it holds none, read by `Resolver.WorkOf`, so no count is
  stored, nothing was added to `WorldState` or the save DTOs, and no save changed: it was written in version 5, before version 6 added the spaces. The manifest is the
  site's `requires` grouped by item and summed (Ruling TB2-1), which for the shipped one-entry sites is
  what it always was. A count outside `1..min(botLimit, craftBays)` is refused, **before the stock is
  checked** so a crew no pad could carry is told the limit and not sent to find bots it could never launch,
  `'{pad}' can send 1 to {n} bots to {site}.` and, at a limit of one, `can send only 1 bot to {site}.`
  (Ruling TB2-2: "1 to 1 bots" reads as a typo); the stock check is then for the whole crew. A cancel
  puts the whole manifest back. **The launch is
  instant**: the bots are in the hangar both pads reach, so nothing is loaded onto the pad and no line is
  waited on, and the craft is crewed the moment the command is accepted. What flies is a craft launched
  from the pad; the Dimenship never moves, so the pad stands empty while it is away and the other pad
  can launch. **A dock names its hangar** (`FacilityInstance.Hangar`, from the scenario's `hangar` beside
  `localStorage`, saved: placement never reaches a save and the engine is built from `(catalog, state)`
  alone), a launch from a dock with none is refused (only test content can reach it), and the launch
  is refused if the yield would not fit the pad's hold or the hangar holds no free bot.
  - **The lifecycle is `Preparing`, `Outbound`, `Working`, `Inbound`, `Unloading`, `Delivered`**,
    with `Unloading` and then `Cancelled` appended after `Lost` (enums are appended, never
    inserted). A launch prepares for `SimulationEngine.LaunchPreparationTicks` (10, a constant of
    the pad and not per site); a site then authors `transitTicks` (one leg, and the trip home takes
    as long) and its work. `AdvanceExpeditions` (renamed from `ReturnExpeditions`, in the same
    place in the tick, so a landing is still picked up by a line leaving the pad that tick) steps
    each mission one timed phase per tick. A landing moves `Inbound` to `Unloading` and deposits in
    the same tick.
  - **`Mission.ArrivesAtTick` is the tick the current timed phase ends**, and the snapshot reads it
    as `MissionState.PhaseEndsAtTick` (null outside the four timed phases). The saved name predates
    the lifecycle and was kept: no released build wrote a mission, so reinterpreting it needs no
    upgrader. No event is emitted per phase change, because the snapshot already carries the phase
    on every tick.
  - **`CancelExpedition` works only while `Preparing`**, the one phase in which nothing has left the
    pad. It puts the bot back in the pad's **hangar** and makes the mission `Cancelled`, and emits
    `ExpeditionCancelled`. It always fits, because the reservation covers every under-way mission
    (`MissionPhases.IsUnderWay` / `Mission.IsUnderWay`, Preparing through Unloading) from the launch
    on. A cancel is an arrival, so it calls `AllocateFree` per item, at the hangar.
  - **A site the story has not reached is closed, and the kernel says so first** (step C). The check
    in `RequireLaunchable` is `StoryLock.ClosedBy(site, State.StoryLocks, State.StoryFlags)`, run straight
    after the site is resolved and before the under-way, hangar and hold checks, so a closed site on a busy
    pad still reads as closed: `{site label} is closed until the story reaches it.` It refuses before it
    changes anything, as every command does. `WorldState.StoryLocks` is **copied from the scenario when the
    world is seeded**, as a dock's hangar is, and saved, because the engine is built from `(catalog, state)`
    alone and a scenario's flag read at launch would be a second source that a save could disagree with
    (that is the drift above). `WorldState.StoryFlags` is a `SortedSet<string>` with the ordinal comparer,
    the world's one record of which beats happened; `ProgressLedger.Flags` is a separate set for one-shot
    tutorial marks only, and nothing story-shaped belongs there. The one way a flag gets in is the C0
    command `RecordStoryFlag(flag)`, checked before it writes: a flag outside the id pattern (null
    included) or one no site's `unlock` names is refused `No site waits for '{flag}'.`, and one already held
    `'{flag}' is already recorded.`, and a refusal changes nothing and emits nothing. The check reads
    the catalog and not `StoryLocks`, so the game can only save what the next load will accept.
    Accepted, it emits `EventCode.StoryFlagRecorded` (appended last; category Planning, the flag as its
    subject, because an event's data is numbers only; the event log tags it `STORY`) and the snapshot
    carries `StoryLocks` and `StoryFlags` (sorted) as its last two fields, so the shell reads them off the
    snapshot like everything else. The kernel never decides when a story beat happens.
  - A launch takes **free stock only**, of the hangar, as commissioning takes the buffer's. A bot held
    for the plan that made it is refused, naming the shortage and the hangar, never launched out from
    under the claim.
  - **A return splits, and each part lands whole or not at all at its own destination**
    (`StorageMath.Fits`): the bot to the pad's hangar (`ReturnedBots`, the mission's manifest) and the
    yield to the pad's hold (`ReturnedYield`). The split is forced, because a pad's hold accepts no bot, so
    a bot landed there could never fit and the craft would sit in `Unloading` for ever. **Both or
    neither**: one that does not fit reads `Unloading`, deposits nothing, keeps its room held and
    retries each tick, and calls `AllocateFree` per item at its own storage, because a return is an
    arrival. The wait is made unreachable on purpose, and **each part's room is reserved at its own
    destination from the launch on** (`RoomBudget`, `StorageMath.ReturningVolume`): a launch is
    refused unless the yield fits the pad's hold as it stands, and the bot leaves the hangar at the
    launch and so frees the room it comes back to, which the reservation then holds back. A feed into
    the pad therefore waits at its source, its transfer reading `DestinationFull`, rather than taking the
    yield's room (the launch's own check counts cargo already aboard for the pad), and a bot
    ordered while its brother is away is refused at the order when the brother's room is the last
    (`DraftIssueKind.HangarFull`), and would otherwise wait in the factory's buffer rather than
    take it.
  - **A mining site's work is a whole number of sorties, derived and never saved**
    (`docs/superpowers/specs/2026-12-12-space-mining-bot-design.md`). `SiteWork.Of(site, craftHold, bots = 1)`
    is the one answer: the amount is the least of the site's one yield and the pad's `craftHold`,
    the sorties are that amount over the sortie's `load`, rounded up, and **a crew flies them in rounds**:
    `Rounds` is the sorties over the bots rounded up, the work is rounds times the sortie's `ticks`, and the
    last round carries what is left (`SortiesIn`), so a spare bot sits it out. The amount is the same for
    any crew: a second bot saves time and mines nothing more. `RoundAt` and `RoundStart` are what
    `SortieAt` and `SlotStart` were (the round under way, and the least permille at which it is), and with
    one bot a round is a sortie, so they answer what those did. A timed site answers its `workTicks`
    and no sorties, for any crew, because one bot hidden in a corridor gains nothing from a second pair of
    hands. The engine, the return
    yield (`StorageMath.ReturnedYield`, beside `ReturnedBots` for the crew), the launch's room check, `MissionState.Work` on the snapshot
    and `TripClock` all read it, and a mission's pad is found for it in one place,
    `Resolver.WorkOf`, so nothing new is stored. The Rift is
    four sorties of 2,000 kg in 40 ticks each (its yield of 8,000 kg, which the pad's `craftHold` of
    10,000 kg carries whole), which keeps its 160 ticks of work and its 210-tick
    trip, so the checkpoints did not move; two bots fly it in two rounds, 80 ticks of work and a 130-tick
    trip. A world that launches one bot is byte-identical to step A (`tools/replay-diff.sh` 48 identical,
    and the demo's checkpoints are unchanged because the demo launches one bot). `Presentation/MissionSorties`
    reads the sortie under way off the working permille, which is the number the animation reads, so the
    pad card (`WORKING · SORTIE 2/4`) and the Missions feed never disagree; with a crew `Current` is the
    highest sortie under way (`min(Sorties, (round + 1) × Bots)`), `Mined` counts a round's loads once its
    slot has ended, and `SortieReading.Bots` carries the crew for the header's `· 2 BOTS`.
  - `StratumDefinition.EnergyCost` and `HazardPermille` are **unread on purpose**: a hazard would be
    a per-attempt roll, which a mission as a pure function of site and what was sent forbids, and
    the energy model has no stored energy to spend. `Mission.RngStream` stays `0`.
  - **Bots are items until robots are designed.** `extraction_bot` and `evidence_bot` are ordinary
    stored goods of the bot tier (above), living in the hangar, which ASSEMBLE delivers to;
    `Mission.Group` stays empty, and no `Robot` is created. What happens at the site
    (the demo's animations, the recording) is authored outside the kernel.
  - A mission naming a site, item, pad or storage that is gone is save drift, reported by path.
  - **Every mission is kept**; views show the ones under way plus the last finished per pad. The
    filter is the shell's, so the ledger is never trimmed.

## Designed but not built

`docs/superpowers/specs/2026-08-20-recycling-refit-and-construction-design.md` specifies equipment
refit, salvage and facility construction, and **none of it exists in code** — there are no slots, no
reverse runs and no construction units today. Read it before implementing any of them, because its
central decisions are ones an implementer would otherwise make differently and wrongly:

- **Two words in that spec already mean something else in this repo. Do not merge the meanings.**
  `module` is a shipped **bulk commodity** (`"id": "module"`, *Robot Module*, `holdCapacity`
  2500000), produced by `assemble_modules` and consumed by `assemble_frames` — an ordinary stored,
  fungible factory-chain ingredient. `slot` is an authored **facility node position**
  (`FacilityState.BuiltAtStart` false), which is how the fixed layout reveals facilities as they are
  built. The spec's *module* is a fitted piece of equipment and its *slot* is the socket holding
  one; neither is the shipped concept. Whether the new concepts get different words is an open
  vocabulary question for the GDD — see the spec's open items — but a change that quietly makes the
  shipped `module` item unstorable would break the factory chain.
- **An equipment socket is a storage.** A fitted module is an item occupying one, so equipping and
  removing are `TransportTask`s. There is no `RefitOrder`, no `UpgradeTask` and no refit state
  machine — a refit is a plan of ordinary tasks, and every intermediate state is "a part is in a
  storage".
- **Salvage reverses the build schematic; never author a recycle schematic.** A recycle names the
  build schematic and a direction, and returns its inputs scaled by a permille recovery fraction.
  Authoring a separate recycle recipe duplicates the inputs into a record that can drift from them,
  and the symptom of that drift is an economy exploit: rebalance a recipe, forget its twin, and the
  vessel becomes a material source.
- **Fitted equipment is never in Resource Storage** — only in a socket, a facility buffer, or a
  transport in flight. *A transport in flight is now a literal place*: cargo sits on a belt slot,
  and a line whose destination is not ready freezes holding it. Storage is `ItemId → long` and
  holds quantities of interchangeable goods; a stockpiled part with wear would need per-instance
  identity. A transport whose destination is not ready holds its part and retries. There is no
  fallback line and no timeout. **This restricts only the equipment tier**; materials and components, including the shipped `module` commodity, are
  stored normally.
- **A *workpiece* was a tier, and is gone.**
  `docs/superpowers/specs/2026-09-24-storage-topology-and-direct-routes-design.md` (GDD v0.9.2,
  §5.8) added workpieces (K3, K4, K5b-w): `plate_blank` and `hardened_blank`, never in Resource
  Storage, carried between Factory Alpha and both reactors on four treatment lines. The room programs
  spec (Decision 8) removed the chain, the tier, the lines and `ItemDefinition.Workpiece`: a bulkhead is
  one factory run, and half-made work now has an item of its own, Scrap (Decision 9; nothing makes it
  until a cancel does). Every shipped item but the bots is storable.
- **A *bot* is a third tier, accepted by the hangar and by the factories that work it, and by nothing
  else** (launch holoscreen spec Decision 2; built in step A). `bot` is required on every item, because
  a default of false would let an author who forgot it leave a new bot
  in the main hold, where no launch could find it. `Content/ItemAcceptance` is the one question the
  engine, the draft and the save's drift check all ask, over `BotAcceptance`:
  a bot is accepted by a **hangar** (a storage some facility names as its `Hangar`) and by the buffer of
  a facility whose *type* has a schematic making or consuming it, and the main hold refuses it; a hangar
  accepts bots **and nothing else**, because it is a crew room and not overflow storage, and ore a hand-
  queued transfer sent there would fill it and leave a returning bot no room. It reads the whole catalog
  and never the unlocked schematics, so acceptance never changes mid-campaign, and a vessel with no bot
  and no hangar accepts everything everywhere, which keeps one from before bots byte-identical. A bot
  goal is planned factory to hangar through `deliverTo` (`PlanDraftEditor`, gated on `IWorldView.IsBot`,
  so any other draft stays byte-identical); a factory with no line to the hangar is **skipped, not
  ranked last**; and a draft that sends anything else into a hangar, or a bot anywhere that refuses it, says
  `DraftIssueKind.BotNotAccepted`. A misplaced bot is refused at `Enqueue` and
  in the draft, never at the belt head, and a save holding one is drift. **A bot the hangar has no room
  left for is refused at the order too** (Ruling F-1): a bot goal bound for a hangar is marked
  `DraftIssueKind.HangarFull`, structural, when `IWorldView.HangarHasRoom` says its stock, the bots of
  every expedition away and what every unfinished transfer into it has still to deliver leave less than
  the goal. A hangar has no way out but a launch, which holds its own return's room, so a seventh bot
  ordered on the shipped vessel used to be made and then freeze `factory_a_hangar` at its head for good
  (cargo aboard always arrives, so a cancel could not clear it), holding every later bot of either kind
  behind it. An amend reads its own old delivery as cut (`EngineWorldView.AfterCut` takes a transfer's cut
  as well as a run's), so it is not told its own bot has taken its room. A return deposits past `Enqueue`,
  so the expedition's split return (the Gotchas) leans on `StorageMath.Fits` alone.
- **An *objective* is a committed plan, and a *claim* is not a *reservation*.**
  `docs/superpowers/specs/2026-09-24-demand-objectives-and-material-claims-design.md` gives
  `CommittedPlan` a priority and a held flag, and adds no `Objective` type, because the GDD uses
  that word for story objectives. A claim is material held for one plan's withdrawals.
  `RoomBudget`'s reservation (the floors, and what `RoomForDelivery` answers) is buffer *room*, and keeps that name. It is built through K6c
  (see the Gotchas). Two rules are easy to get wrong. Priority never moves stock that is already held; only a command
  does. A held plan still counts as coverage, or every pause reads as a shortage and a
  replenishment loop orders a duplicate.
- **Multi-amount deposit is for the reverse direction only.** A reverse run deposits several
  `ItemAmount`s and must hold all of them until all fit; depositing what fits and dropping the rest
  destroys material. `SchematicDefinition` is unchanged and a forward run still has one output.
