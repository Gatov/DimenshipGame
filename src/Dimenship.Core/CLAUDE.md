# Dimenship.Core — the kernel

Loaded when working in `src/Dimenship.Core/` (and, by import, `tests/Dimenship.Core.Tests/`). The loader's rules for the JSON format are in `dimenship/content/CLAUDE.md`; read it before changing `Content/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

## Namespaces

| Namespace | What lives there |
| :--- | :--- |
| `Content/` | The catalog and scenarios: `ContentCatalog`, `Scenario`, `Archetypes`, the JSON loader (`JsonContentSource`) and its file-system seam (`IContentFileSystem`), and where an item may be stored: `ItemAcceptance`, one question over `BotAcceptance`. `StoryLock` is the one question of whether the story has opened a site: `ClosedBy(site, storyLocks, flags)` answers the flag the site still waits for, or null, and `IsOpen` is that being null, so the kernel's launch and the launch composer cannot each decide it. |
| `Simulation/` | `SimulationEngine`, `WorldSnapshot`, `Ids`, `Quantities`, `Units`, `SimEvent`. The engine is one partial class across files by concern: `SimulationEngine.cs` (state, `Advance`, `Tick`, the forwards to its collaborators) and `.Commands`, `.Orders`, `.Rooms`, `.Hauls`, `.Production`, `.Transport`, `.Power`, `.Space`, `.Expeditions`. A new member goes in the file of its concern; `Tick` stays the one place the phase order is written. Beside it are four internal, stateless collaborators, each built over the catalog and the state and never handed the engine, so none can read its per-tick scratch: `Resolver` (archetypes, rates, queues), `StorageMath` (stock, free stock, room, volume, the writes; a write to a storage the vessel lacks throws), `SnapshotBuilder` (the snapshot, given the tick's deltas as an argument) and `EngineOrderWorld` (the order planner's `IOrderWorld`). Each has direct tests (`Collaborators.Over` builds them with no engine). Three more serve the programs: `Needs` (what is still to be made of an item, and who asks), `RoomCall` (what a room's program comes to, changing nothing) and `RoomFit` (how many batches fit). `.Programs` holds the commands that write, clone, change, rename and delete the player's programs. |
| `Production/` | `SchematicDefinition`, `SchematicCatalog`, `ProductionTask`, `TransportTask`. |
| `Programs/` | The one language every facility's program is written in (`docs/superpowers/specs/2026-12-18-facility-programs-design.md`): `FacilityProgram` (`For` one `FacilityType`, a list of named `ProgramRule`s, each a `Name` and a tree of steps, with no kind: `docs/superpowers/specs/2026-12-21-named-rules-design.md`), the steps (`Branch`, whose `Else` is null for none; `SetJob`, `TakeOrderedWork`, `LoadJob`, `UnloadThis`, and `ExitProgram`), the conditions (`FactHolds`, `NeedIs`, `StockIs`, `StockCovers`, `StorageFillIs`, and a bot's `CargoFillIs`) and `JobSize`. **A program runs once a cycle like statements**: `RuleRunner.Run(program, cycle)` walks every rule in order and hands each action reached to the `IProgramCycle`, which sets what it sets (`Sets`: Job, Load, Unload, Course), so **a later action overwrites an earlier one**, a job of nothing sets no job, and a question reads what the actions above left; `exit` ends the run, and `RunEnd` says so and lists the `StockCovers` that were false on the way (`StockCovers` answers null with no job, which adds none); it names no program id. What a rule may hold is the type's alone (`ProgramCheck.SetsFor`, `SetsOf`, `Fits(condition, ProgramFor)`): nothing may follow an exit in its list, no rule may follow one whose body holds an exit directly, and a rule's name is 1 to `LongestRuleName` (24) letters, digits, spaces and `- ' . , ! ?`, unique in any case (`RuleNameFault`); its heading prints in capitals. `ProgramPath` addresses a step (nothing else takes a path's text apart) and `ProgramPath.Any` walks the steps without writing paths, for what the kernel asks each tick, `RuleText` prints the player's text from the same tree (`LineOfJob` finds, in the lines printed, the one that set a job), `ProgramCheck` says what is wrong with a tree or a name (`MostBatches` 99, `LongestName` 24) for the loader, the save, the commands and the editor alike, and `ProgramNames.ForCopy` names a clone (`F.A` then `F.A v2`, by `NextClone`), except that a copy of a program with no rules is named as a new one (`Program 1`), since the pad's first program, copied from `Empty`, read `EMPTY V2` beside its unload rule. `ProgramFault.IsEmptyList` is a body, then or else left empty: unfinished, not wrong, which the editor draws in the warning colour. The JSON form is in the content notes. `Comparison` is shared with the demo's mission programs, and `RuleRunner.Compares` is its one meaning. A program is `For` a `ProgramFor`: a facility type, or a bot type by its item id (mining bot programs spec), whose actions are `SetTarget(TargetKindId Kind, IReadOnlyList<TargetStage> Stages)` and `ReturnToCraft`, and facts `HasNoTarget`, `CarriesCargo` and `AtCraft`; `ProgramCheck` refuses a facility's words in a bot's program and the reverse. A target's stages (`docs/superpowers/specs/2026-12-21-target-picker-design.md`) are `WhereNumber`, `WhereTag` and `SortBy`, steps of their own at `…stages[i]` (`ProgramPath.Stages`); `TargetPicker.Pick(stages, candidates)` filters, sorts top to bottom, breaks ties by the lower number and answers the first or null, a pure function the field run calls; `ProgramCheck.Faults` takes the catalog's `TargetKinds` and refuses an unknown kind, one the bot's item does not list, a property the kind lacks, a tag sorted or compared by order, a where after a sort, more than `MostStages` (6), and locks outside 0 to `MostLocks` (8). |
| `Orders/` | The order planner (*Orders and rooms*, below): `OrderPlanner.Plan` (pure) over `IOrderWorld`, the `OrderRequest` / `OrderPlan` records, and `RecipeWords`, which words a recipe (`Basic Metals from Matter Mix`) for the planner's refusals, the engine's placing refusals and the shell alike. |
| `State/` | `WorldState` and its ledgers, `VesselState`, `ScenarioSeeder`, `State/Orders.cs` (`OrderBook`, `Order`, `Batch`) and `State/Save/` (the save DTOs and `WorldSave`). `WorldState.StoryLocks` and `StoryFlags` are the story's two facts the kernel keeps (the Gotchas have the rules). |
| `Presentation/` | Projections of a snapshot, made and thrown away by the shell (*Projections*, below). |

## Orders and rooms

The rules are `docs/superpowers/specs/2026-12-16-room-programs-design.md`; "Decision N" means that document's. For reactors they are `docs/superpowers/specs/2026-12-18-reactor-program-design.md` ("the reactor spec"), and for programs `docs/superpowers/specs/2026-12-18-facility-programs-design.md` ("the facility spec"), which replaces the words of both.

- **Every facility runs its program, and need is what joins them** (facility spec, Decisions 2 to 5). `Needs.StillToMake(item, asking, tally)` is what asks less what answers. Two things ask: unfinished, unheld orders' factory jobs, for runs not yet called and for **reactor goods only** (an order plans its factory parts itself, so a program answering them too would make them twice), every order in full whatever its rank; and the jobs facilities chose for themselves and could not load (`FacilityInstance.Waiting`), for all their inputs, the asking facility's own left out, or a lone factory would swap between a product and its parts every tick. What answers is free stock and `Coming`, which leaves out what belongs to an order unless the item is a reactor good. It is **worked out each time and never saved**, so no cancel, hold, eject or load can leave it wrong. `RoomCall.Decide` runs a room's program over it and answers a `RoomDecision` (product, recipe, batches, or why not: `CallRefusal`); the call, the reading after a command (`ForecastCall`, with a `CallTally` of what the rooms asked before would take and make) and the snapshot all ask that one question. Rooms are asked **reactors first, then factories; in each group those with ordered work by rank, then declaration order** (`InCallOrder`). A branch taken is never left for its `else`, so a need with no source waits rather than trying the next. The kernel's own limits are whole batches storage can pay for and that fit; **never more than is needed is the words `min(need, n)`** and no hidden rule, so `job = Bulkheads, 2` stocks. **A batch a program chose is an ordinary `Produce` task no order owns**: in no queue and no order's jobs, kept only by the room's batch (a load refuses one nothing names), forgotten with it, writing no `JobStarted` / `JobFinished`, and never cut by a hold or a cancel. A **stock order** (a goal a reactor makes) is one ordered job, reached where the program says `next ordered work`, and held and cancelled as a factory's is.
- **A room's job starts with its load.** Until it loads it is only `Waiting`, dropped and chosen again at every call, and after a command, so a met need or a cancelled order never leaves it stale; it is kept between calls because others read it as need. Ordered work waiting is the order's and is not in `Waiting`. The waits the programs brought: `NothingNeeded` (a reactor with no job; a factory's is `NoOrders`, worded `NOTHING TO DO`), `RecipeLocked`, `NoLoadRule` and `SourceNotNamed` (`load what job needs` for a product made from several things), each of which only the player can end, so they count as stuck and no help (`IsStuck`). `MissingMaterial` names the first source looked for and `RoomState.AnyOf` every one: one batch for ordered work, the whole job for one a program chose. The snapshot reads a reactor whose source landed after it was asked, the same tick, as its call will leave it (`RoomReading.OnceCalled`). `RoomState.Product`, `Made`, `Kits`, `Recipe` and `Job` are the batch's, or the job the program has come to; `AnsweredBy` is the busy factory whose program has a line for what a waiting job lacks. `WorldSnapshot.Needs` is the needs as the screens read them, `WorldSnapshot.Programs` the shipped programs and then the player's.
- **The player's programs** are `WorldState.Programs.Written`, ids `user:1` up (`NextProgramInstanceId`, never used again). `AddProgram`, `CloneProgram` (which can set the clone running on a facility of the kind in the same press), `ChangeProgram`, `RenameProgram` and `DeleteProgram` check with `ProgramCheck` before they write; a shipped program is never changed, only cloned; one a facility runs cannot be deleted, and the refusal names the facility. `SetRoomProgram(facility, program)` takes a program of the facility's kind. **A program of any kind may have no rules**: that facility does nothing (the owner, 2026-12-19). A **Launch Pad's** program is read each tick in the call phase (`RoomCall.Unloads`), and `unload this` is the very unloading UNLOAD presses (`WhyNotUnload`, `Unload`); one that cannot unload now does nothing and says nothing.
- **Planning.** `OrderPlanner.Plan` turns an `OrderRequest` into an `OrderPlan`: one job per recipe, makers first, each with its room. It **stops at what a reactor makes**: those items, mined ones and passively made ones are `OrderPlan.Raws` (`RawNeed`: needed, in storage, and the `RawSource` that brings the rest), with Matter Mix in whole runs for what is left to make, and they are never jobs, shortages or a choice of recipe; only a goal that is itself a reactor good plans a reactor job. `EstimatedTicks` leaves the reactors out. Items are visited users first, so an item's whole need is summed before its recipe is chosen once; a passively made item (void dust) is neither a job nor a shortage. A goal so large its runs would pass `int.MaxValue` is refused (runs are a quotient and a remainder, never `CeilDiv`, which wraps); a goal sent to a slot or an assembly target is not counted as staying in storage. The engine answers `IOrderWorld` through `EngineOrderWorld` (rooms are built, commandable factories and reactors; `HangarPlacesLeft` counts bots inside, on their way in (a room's return by what it has aboard), away, made and still in a room, and still to be made by unfinished orders; `CountedOn` reads unfinished orders in rank order, held ones too) and plans with `SimulationEngine.PlanOrder`. Refusals name items, rooms and recipes in the player's words through `IOrderWorld.LabelOf` / `NameOf`, because the shell shows them as they are.
- **The book.** `WorldState.Orders` is the `OrderBook`: every order in placing order, the 128 latest finished kept, and `Ranked`, the unfinished ones top first. A new order joins at the bottom; `RankOrder` moves one and keeps the rest in order. A job is a `TaskInstance` in the registry and in **no executor's queue**; it is never retired with the registry's window, only forgotten (`TaskRegistry.Forget`) when the book drops its finished order, so a long order never loses its first jobs. The book keeps a finished order past its capacity while a haul, a batch or a changeover still names it. `PlaceOrder` checks the plan against the world now (rooms built and able, recipes unlocked, the hangar's places) and never replans it; a storage order with no jobs is complete at once only when the hold's free stock covers the whole goal at placing, and one with no job because of a shortage or a passively made item stays active and ranked.
- **A room** is a built, commandable factory or reactor (`EngineOrderWorld.IsRoom`). Every commandable facility carries a `Program` (the catalog's first for its kind on seeding; a Launch Pad's is `empty`; the extractor has none), a `Batch` and `PendingScrap`; a haul carries a `HaulPurpose` (`Call`, `Return`, `Delivery`, `Unload`) and the job and order it serves. A room runs its program, always (`SimulationEngine.Rooms.cs`, `.Hauls.cs`, `RoomCall.cs`). An empty room (no batch, no scrap) calls whole kits for the job its program came to; `next ordered work` is its **first ordered job** (`RoomList.Of`: the first unfinished job of a non-held order, by rank then place; it never skips one). The call is cut to the runs left, to the whole kits **free** in the hold (`StorageMath.SetAside`: unloaded calls and deliveries out of it) and to the most that fit beside the room's stock and cargo with one output (`RoomFit.Fits`); one `Call` haul per input per kit on the fastest built line, the changeover (60 ticks) starting on the call's tick. A run starts when its kit is in the room, and after every room has worked `SendHome` returns what the batch no longer needs (to the hangar for a bot), then lets go of a finished batch, and `CompleteOrders` completes an order whose jobs, batches and hauls are done (a bot's by `Delivered`, counted as its return lands). A haul writes no event and is **forgotten** on its last landing, never retired; a job writes `JobStarted` / `JobFinished`, an order `OrderCompleted`.
- **Why a room is not working.** `FacilityInstance.Wait` (`RoomWait`, with `Missing` and `SomebodyIsMakingIt`) names it every tick, and the room's utilization is filled from it. `StorageFull` is named only when goods leaving the room cannot go home now for want of room there (`RoomForHaul` of their home is 0): at a refused call, in a room with no job left, read again after transport (room the call saw can be taken by a line declared earlier the same tick), or mid-batch when the batch's own call also cannot load into the room. A kit free in storage that waits on goods leaving reads `GoodsLeaving` (appended last, counted as waiting for delivery). `SomebodyIsMakingIt` is whether help is coming (Decision 6), one definition in `SomebodyMakes`: a built passive source, a batch of it no order owns in any room, another built room whose program has a line making and loading it (`RoomCall.Answers`) and that is not stuck (`IsStuck`: missing material nobody brings, or a wait only the player can end), a factory's line counting only for a job a program chose since ordered parts are no need; a job left of an order not held, in another room whose program takes ordered work (a job in the waiting room itself sits behind the job that waits), or some of the item already made and on its way to storage (`OnItsWayToStorage`: Scrap waiting in a room, a `Return` or `Unload` to the hold not fully landed, a run of an order's job in hand or waiting to be put down, whatever its order, cargo aboard a call that its room will send home as it lands, more than its batch still needs, as after a hold or cancel cut the call short, or goods in a room that it will send home at the end of this tick, which no return carries yet, as when a hold or cancel lets a batch go with its kit in the room). The cargo aboard is `StorageMath.GoingHomeOnLanding`, `SendHome`'s own formula looking ahead (`StillNeeded`, shared with `SendHome`), so a hold, release and the same job called again still counts the first call's cargo; it is on the snapshot as `TaskInstanceState.GoingHome` (`CallGoingHome`). The goods in a room are `StorageMath.SendingHome` over `ToSendHome`, the very amount `SendHome` sends, on a built line to the hold and never a bot; they are on the snapshot as `RoomState.SendingHome`. Without them a room was told for one tick, at the call or after the command, that nobody was making what was about to go home (seven seeds of the 2,000-seed run on 198231e). `WaitText` reads both as ON THE WAY. A delivery to a slot, goods set aside for or staying in another room and a pad's hold nobody unloads are not help coming; any amount counts, and goods that cannot land for a full storage still count. It is a reading only: no room calls, waits or hauls by it. **A room with ordered work and a program that has no line for any** (`FacilityProgram.TakesOrderedWork`) reads `NoOrderedWorkRule`; the order reads `WAITING: FACTORY BETA'S PROGRAM TAKES NO ORDERED WORK`, and a plan that puts a job there warns with the same words (`WaitText.TakesNoOrderedWork`). The planner passes such a room over unless every other is the same or the player picked it.
- **Hold, release, cancel and eject** (Decisions 2, 5 and 9) are commands. `HoldOrder` and `CancelOrder` share `LetGoOfBatches`: each batch's `Kits` drops to `Started`, each unfinished call is cut to what it loaded by `CutCalls`, and a call left with nothing on its way is finished and forgotten at once; set-aside stock is derived from calls, so it frees itself. A batch with no run in hand is let go at once. A hold loses nothing; holding an order no room has called for is allowed (it is how a room waiting on material is passed over); holding a held one, releasing one not held, and any of the three on an unknown or finished order are refused. A cancel also scraps a **factory's** run being made (`ScrapRun`: `PendingScrap` += the inputs' `WeightOf`, the run stopped, its energy spent); a reactor's run, a run waiting to be put down, and any run on content with no Scrap item finish instead. Jobs with nothing in hand complete at once, one with a run in hand when `PutDown` lands it, and neither writes `JobFinished`, which means made in full. Scrap is put down in the room before anything else the room does, when it fits with cargo aboard, and goes home as an ordinary return; until then the room is not empty and reads `StorageFull` or `GoodsLeaving` by `GoodsCannotGoHome`. A hold or cancel mid-changeover lets the changeover go on; a call toward the same recipe takes it over (no second 60 ticks), toward `Configured`'s abandons it, toward a third restarts it (`SetUp`). `EjectStock` withdraws from the main hold only, **any item**, at most its free stock (present less set aside); the content has no ejectable mark.
- **Deliveries and unloading** (Decision 7). An order whose goods go to a slot (`Destination`, or its `AssemblyTarget`'s buffer, `StorageMath.DestinationOf`) makes, in the call phase right after its own rooms have called, at most one `Delivery` haul a tick of what is free in the hold, up to its goal less `Delivered` less what its deliveries carry, and up to `StorageMath.RoomToSend` (room with cargo aboard and every call and delivery still to load counted), on the fastest built line; it is set aside like a call. A held order, and a bot's (it goes to the hangar as the room's return), deliver nothing; one with no built line or no room waits. `Delivered` counts arrivals, and the order completes when its jobs are done and `Delivered` reaches the goal. Hold and cancel also cut the order's deliveries to what they loaded (`CutDeliveries`, beside `CutCalls` over one `CutHauls`): cargo aboard arrives and counts. `PlaceOrder` checks a slot order with `RequireDeliverable`: the destination takes the item, and a line from the hold reaches it built or will be laid by preparation (a bare slot's supply line, a slot's lines not in `LinesLeftUnbuilt`); an order to a storage no line will ever reach is refused. `RefuseSurplus` then holds a slot to what it still needs (the Gotchas). `UnloadPad(pad)` makes one `Unload` haul per item of the pad hold's free stock on the fastest built line home, each loading only what storage takes (`DestinationFull` while full); refused for a non-pad, an unbuilt pad, an empty hold, no line home, or an unload already under way from it. A launch asks `StorageMath.FitsBesideReturns` (stock, cargo aboard and yield beside the room held for expeditions away).
- **The save** refuses by path a program `ProgramCheck` finds a fault in, a waiting job beside a batch or of no batches, kits or started below 0 or started above kits, negative scrap, scrap waiting on a facility that is not a room or under content that marks no scrap item (`CheckDrift`, since it reads the catalog), a goal not positive, delivered outside 0..goal, a job in a queue or the retired window, a purpose on a `Produce` task, a `missing` beside a wait that is not `MissingMaterial`, a `MissingMaterial` wait that names nothing missing, `somebodyIsMakingIt` with nothing missing named, a haul (a purpose) on anything but a line, a job in a facility that is no room or a room of the wrong kind for its recipe (`CheckDrift`), and a batch whose kits unstarted or in the run in hand exceed its job's runs left (kits alone are not the measure: they never shrink as runs finish). A world with no order has every room waiting `NoOrders`.
- **The tests' witnesses.** `tests/.../Orders/MaterialLedger` weighs every place material can be (storages, belts, runs in progress as their inputs, waiting scrap, bots on a trip) and checks each tick changes it only by runs finished, trips landed, a unit commissioned and bulkheads fitted. `tests/.../Orders/RandomPlayer` plays seeded random sessions over it with the player's remedies only, and besides its derived checks holds one outcome: an item a room said nobody was making must not then reach storage, with no move by the player between, in more than was made since (`NothingSaidMissingArrives`, `WatchArrivals` for a test; what leaves storage after is not counted), forgetting what was said only at a hold, a cancel, an unloading or a supply, and keeping it over a save. It writes, sets, clones, changes and deletes programs, half its stocked sessions open with Factory Beta built so factories can serve each other, and it works out need and what a program comes to by its own sums, never by `Needs` or `RoomCall`; a batch under `min(need, n)` is held to the need and no job waits beside a batch. Its remedies reorder no raw material. Unfinished seed 8 stalls by the rules as chosen (metal asked for first, and never enough of it) and is in the known issues. Its findings (rooms waiting on each other, a full hold stopping the extractor, an order for Scrap, an order to a bare slot waiting; a large order planned whole on void dust is closed) are in `docs/reviews/2026-12-16-room-programs-first-measurements.md`, pinned in `KnownStallTests` where a short session still reaches them (seeds 6, 150 and 171 no longer do and went), and stand by the owner's choice; the screens word them (*Projections*).

## Projections

`Presentation/` holds projections of a snapshot, made and thrown away by the shell.

- `BaseGraphLayout` / `BaseGraphNodes`: grid cells, not pixels. `DrawnGraph` says which lines and clamps the base graph draws on a vessel with unready hulls: a line with an end at an unready slot's buffer is left out, except a built one ending at a preparing slot's (its supply line).
- `ConstructionProgress` is one unbuilt slot's phase. It attributes the newest order for the slot (by `AssemblyTarget` or destination, never the preparation material, so a finished preparation order never reads as the slot's construction) and reads its phase from its jobs and the waits of the rooms on them (`Order`, `ActiveOrder`). It reads a slot's order as begun only once a kit is called for one of that order's own jobs (`TaskInstanceState.ForOrder`; another order's call cut short into the same room is not), a room holds a batch for one (`RoomState.Kits`, so a kit that lands mid-changeover does not read QUEUED again), or a room works one. Once every job is made it reads `InTransit` only while the order is `Delivering` and `Waiting` (appended) otherwise, which the card words in the order list's own status. A held order reads `Held` (appended; ruling R33) before anything else but built or cancelled, worded HELD as the order list words it. The phase is not a ladder that only climbs: a hold reads held at once, a released order whose rooms let go of its batches with no run made reads QUEUED until a room calls again, and a unit taken by another delivery or ejected reads `Waiting` after `InTransit`.
- `ConstructionOrder` is the order that builds one slot (one whole unit into the slot's own buffer), which the inspector's BUILD places. `RecipeOrder` is its counterpart for an item: the `OrderRequest` for one run of the one schematic that makes it, which the Loadouts mock's ASSEMBLE presses and shows the cost of. It takes the scenario and delivers a **bot to the hangar** of the first mission dock in declaration order (the scenario and not the snapshot, because a pad not yet built still names it, so ASSEMBLE on a new campaign has a place to put the bot), and anything else to the main hold. It answers null when two schematics make the item, because a button that picked one would show one cost and spend another, and `UnderWay` is whether such an order is unfinished, which the demo asks before it places one and ASSEMBLE does not (a second bot may be ordered); it counts only an unfinished order delivering where `For` orders, the main hold or a storage some executor names as its hangar, so an order carrying a bot to a factory that works it is not read as assembling one, and `Progress` is how many such orders there are and the jobs done of the one ranked highest, in `Words` (`ASSEMBLING · STEP 2 OF 3`, `2 ORDERED · STEP 2 OF 3`). `RecipeSupply.Of(OrderPlan, ...)` reads that order's plan per input of the recipe: held, made (naming the chosen schematic's inputs, so the cost readouts say `FROM VOID DUST`), or short.
- `BuildQuote.For(OrderPlan, snapshot, catalog)` is a construction order plan's maker, cost from the hold, raw materials (`Raws`, worded in `RawWords`), shortages and `Notes` (from `WaitText.Warnings`, and the plan's `Refusal`). `BuildVerdict.Of(quote)` boils one down to what an unbuilt card shows (issue #80): `Refused` if there is a refusal, else `Short` with the first shortage, else `NeedsMining` with the first `MineOnly` raw, else `MineOrWait` with the first `MineOrWait` raw (the inspector says MINE MORE, OR WAIT for it), else `Ready`; `Notes` never move it.
- `StockLocations` (what is where for one item, a room's waiting Scrap as `StockPlace.Scrap` included, and what is bound for one storage) and `ExecutorCondition` (a facility's standing: waiting, throttled, held, blocked or stuck on its program; every room stood by its `RoomWait`). `ProgramStuck` is `NoLoadRule`, `SourceNotNamed`, `NoOrderedWorkRule` and `RecipeLocked`, which only the player ends; `Idle` is `NoOrders` and `NothingNeeded` alone. Its `Tone` (`Presentation/Tone`: Quiet, Routine, Good, Attention, Fault) is what it asks of the player, and the shell colours by nothing else: a changeover, a kit on its line and goods leaving, the steps a healthy room goes through on every batch, are Routine. `OrderRow.Tone` is an order's, chosen by the branch that chose its status and taken from its rooms for a plain wait, and `Tones.Of(reason)` a postponement's. `ExecutorCondition.For(snapshot, catalog, id)` sets `Cause` to `WaitText.For` for a room that is not working, so the room's card and its inspector read one sentence; a room waiting for delivery or for goods leaving is `Waiting` with no postpone reason, and only `MissingMaterial` maps to `InsufficientInputMaterial`; the kernel's own `BlockReason` for those two waits, saved and on the snapshot, is null too (`SetWait`; it read `InsufficientInputMaterial` until the final fix wave).
- `ItemTiers` sorts the catalog's items into raw, processed and construction unit, derived from schematics and archetypes and never authored (Scrap is raw: only the recycling, by request, consumes it, and nothing makes it). `ItemTiers.Base` is the materials the vessel plans with (raw, or made from raw alone, less Scrap, which no plan spends), and `MadeGoods` the stored goods past that step.
- `PadMissions` (a Launch Pad's mission under way plus the last one finished, D13's "views show what is current" filter written once, so the pad card, the inspector and the demo cannot each filter differently) and `PadCargo` (`UnloadCommand`: `UnloadPad` for a built pad with free cargo and no transfer out of its hold unfinished, null otherwise, which the replay harness and the shell press).
- `SpacePreparation` is one slot's space as the inspector reads it: state, price, fitted, the hold's free stock of the material, the newest active order for it ending at the slot's buffer (`Order`), and the `OrderRequest` for everything still owed (`Remainder`), null unless the space is preparing and owes something. `Owed` is already net of what orders still send, so a covered space offers nothing and a partly covered one offers what is left. It names no content id, taking the hold as an argument and the material from the snapshot.
- An item's capacity is read in the inspector when the storage is selected (`1,500 kg / 200,000 kg`, with a bar); its net rate is on the snapshot (`ResourceStock.NetRatePerTick`) and no surface shows it. The snapshot's `ItemStock.Held` counts stock set aside for unloaded calls and deliveries, so free is `Amount − Held` everywhere; the snapshot also carries `Hold`, `Scrap`, `RoomState.PendingScrap` and each task's `Purpose`. `HeldStock` lists who holds what in one storage (a room's unloaded call `CALLED BY {room}`, an unloaded delivery `TO BE SENT TO {slot}`; a slot no facility owns is named by its storage's label, never its id), and per item it sums to `ItemStock.Held`, the figure the inspector shows beside the amount.
- `WaitText` is a room's wait in the player's words, sharpened over the snapshot: `ON THE WAY` (only a room's return or a pad's unloading into the main storage, a cut call's cargo going back, goods a room sends home this tick (`RoomState.SendingHome`), or Scrap waiting to go home; a run in hand reads `BEING MADE`); rooms `WAITING ON EACH OTHER` (a room on a loop names its loop and itself last; a room behind one names the first loop it reaches and not itself; two loops are never merged; any help in hand, the kernel's `OnItsWayToStorage`, rules the reading out, and a run in hand counts only when it is a job of an order, as the kernel counts it); `STORAGE IS FULL`; and a mined material nobody is bringing reads `MINING ONLY`, as an order plan's warning does, under `ON THE WAY` and the loop. `WaitText.Time` names a time share by the wait it counts, so Throttled is `NO POWER`. A factory short of a reactor good reads the reactor's side of it (`REACTORS ARE MAKING X FIRST`, `REACTORS NEED X`, `REACTORS ARE STOPPED BY A LOCKED RECIPE`), and one whose own job lacks a part a busy factory's program will make names it (`FACTORY ALPHA WILL MAKE THEM`, from `RoomState.AnsweredBy`). `WaitText.Reading` is the sentence with its `WaitSubject`, chosen by the branch that chose the words (issue #80): `STORAGE FULL` and `· STORAGE IS FULL` name the main hold (none when the snapshot has no `Hold`), `ORDERS HELD` the order list, `MINING ONLY` a launch pad, and `WILL MAKE`, a loop and the reactors' readings the facility the sentence names first (a loop's first room that is not the waiting one; the first reactor with a batch, or the first waiting for material or on a locked recipe); every other wait, the program's included, names nothing, and `For` is its text. `WaitText.Raw` is a raw material's line, and `WaitText.Warnings` never repeats it: they are an order plan's other warnings, whose `NOTHING ABOARD MAKES` uses the room's test: no recipe in the catalog, locked or not, and no site.
- `RoomReport` is a room's program, its `Job` (`RoomJobNow`: the batch in hand, or the job waiting to load, whoever it is for; `Batches` 0 while no source is chosen) with `CurrentLine`, the line that set it, its wait, time shares adding to 100, and `Needs` of what its kind makes with the orders and facilities asking. `RoomReport.OrderedFor` counts the work orders have in a room, and `OrderList.At` is that work as its queue. `OrderList` is the ranked orders with statuses including `WAITING: PREPARE THIS SPACE FIRST`, and their jobs; an order for a slot whose jobs are made reads `DELIVERING` only while the kernel says so (`OrderReading.Delivering`: a delivery of it unfinished, or free stock in the hold for it by the call's own order, `SimulationEngine.DeliveryReadings` over `ForecastCall`, the walk `ReadRooms` reads rooms by) and otherwise `WaitText.Undelivered`, `WAITING: NONE IN STORAGE · NOBODY IS MAKING THEM` or `· ON THE WAY` / `· BEING MADE` by the kernel's `OrderReading.HelpComing` (`SomebodyMakes` with no room passed over); a bot's reads `DELIVERING`, since it goes to its hangar as its room's return; `CancelScrapsARun` is the kernel's `ScrapRun` rule read off the snapshot (a factory's run of one of the order's jobs in hand with work left, and content with Scrap), and `CancelCost` words what an armed cancel would lose by it, null when nothing.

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
  `countAboard`, the launch), the line loads the first transfer in queue order whose destination has room for it
  (`StorageMath.RoomForHaul`), no more than that, and nothing if none can book (no fallback). A
  room's haul loads from what is present; a standing haul (purpose `None`) only from free stock. A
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
  hauls. Cargo already travelling always arrives. This is the GDD's
  §5.10 promise (*a part in transit is never lost*) made real; before it, `TryMove` withdrew and
  deposited inside one tick and nothing was ever in transit. See
  `docs/superpowers/specs/2026-09-04-conveyor-belt-design.md`.
- **A room keeps its own room.** A room calls only whole kits that fit beside its stock, its cargo
  aboard and one run's output (`RoomFit.Fits`), so a run never waits for room to put its output
  down, and no room is kept back for anyone. A facility that is not a
  room (a passive source on its standing order) starts a run only when the output fits with the
  run's inputs withdrawn and every cargo bound there landed (`StorageMath.RunFits`).
- **`Built` gates an executor everywhere.** An unbuilt facility or transport line draws no standing
  power, is stepped by nothing, and is never offered by the order planner (a room no built line
  reaches is not a room it may choose). Its local storage still accepts a delivery, because holding back the room commissioning
  needs would be exactly what stops it from ever completing.
- **`Commandable` gates scheduling the same way.** A passive source (`commandable: false`, the
  Emergency Dust Collector, `hydrogen_extractor`) is never a room and never chosen by the planner; it runs the standing
  order the seeder gives it from its configured schematic, and an item it makes is neither a job nor a
  shortage (`IOrderWorld.IsMadePassively`).
- Declaration order of `PostponeReason` is root-cause priority (see `PostponeReasons.RootCause` in
  `Simulation/Ids.cs`). A reason is appended, never inserted.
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
  field through `SaveFields`, never through `??`, except a utilization window's `held`, appended
  after its version without a bump (absent loads as zeros). `EveryFieldTheSaveWrites_IsReportedWhenMissing_UnlessTheStateHoldsItAsOptional`
  walks a written save and removes each field in turn, so a new field read through a default
  fails it by name. Enums are read by exact declared name; `Enum.Parse` would throw out of the
  loader, and `TryParse` alone accepts `"42"`.
- **Sets are written sorted** and ordered collections as arrays, so two saves of one world are
  byte-identical and a diff between saves means something.
- Saves are **version 13**: a mission to a rock field carries its `fieldSeed` (seeded rock field spec, Decision 1), required
  at a field and refused at a timed site, and a bot's program may hold `CargoFillIs`. Version 12 has trips over a fixed field
  this build cannot fly, so it is refused. In version 12 a rule became a name and a body, and `exit` is a step (named rules spec), so a program of version
  11, whose rules have kinds (`"rule": "job"`), is refused. Version 11 made a target a kind and its stages (target picker
  spec), so a crew or player program of version 10, written `nearest rock with locks`, is refused. Version 10 added each mission's `crew` (the programs its bots launched with, copied whole, in bay order, as
  `WrittenProgramDto`, so editing or deleting a program never changes a trip under way), its `bays` (the bay each bot
  flew from, one per bot, going up, within the pad's craft; anything else is drift at `.bays`) and the world's
  `launchPrograms` (each bot type's launch default the player set). A crew whose count is not the trip's bots, a crew
  program `ProgramCheck` faults or whose `for` is not the bot it flies, and a launch default naming a lost bot or
  program are drift, by path. Version 9 added the player's `programs` (id, label, kind and rules in the content's own form, `RuleDto`; a chain of else ifs nests two JSON levels to a choice, so the save and the content reader allow 256), each facility's `waiting` (optional), and no `batchRuns`. Version 8 made a facility's `program` optional (the extractor has none; a commandable one without, or with one of another kind, is drift) and let a room's batch name a task no order owns. Version 7 added the room programs: `orders` (every order the book keeps and the rank
  as its own list of ids), each facility's `program`, `batch` (optional), `pendingScrap`,
  `wait`, `missing` (optional) and `somebodyIsMakingIt`; the utilization arrays are `waitingForDelivery`,
  `missingMaterial` and `storageFull` where they were `waitingInput` and `waitingOutput`,
  and each task's `purpose` (required) with `forJob` / `forOrder` (optional). It carries no plan, claim,
  task condition, priority or per-task hold: a field outside the DTOs is refused as unknown, never
  half-read. A rank
  that is not exactly the unfinished orders once each, a job that names no production task with a run
  count (or another order's job), a batch for no order's job in that room, and a haul
  naming an order or job that is gone are reported by path; a program the catalog lost is drift.
  Version 6 added each facility's `space` and the vessel's `preparation` (unfinished vessel spec
  Decision 9); `preparation` is optional (null on a whole vessel) and a space's `supplyLine` is too; its
  prices are restored from the save and never compared with the scenario's, so a retune is not drift,
  while a changed supply line or bare slot is, at `vessel.facilities[i].space`. A space no play could
  leave (fitted past its price, ready short of it, built while not ready, starts fewer than spaces
  started) is reported by path.
- **Every save before version 13 is refused, and nothing upgrades one** (the owner, 2026-12-16; version 10 by the mining
  bot programs spec, 2026-12-20; version 11 by the target picker spec and version 12 by the named rules spec, 2026-12-21; version 13 by the seeded rock
  field spec, 2026-12-23):
  `This save is version {n}. This build plays by new production rules and reads version 13 only.` A version 6 world is
  plans, claims and queues, and no order, rank or batch can be made from them without guessing, so there
  is no upgrader and no upgrader seam. No released build wrote a player save, and the demo's checkpoints
  are re-recorded by `tools/Dimenship.DemoCheckpoints`. A holding the world cannot back is reported, never clamped.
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
  reverse: a storage, facility or route the scenario has and the save lacks is named per node, never added to the loaded world in silence.
- Every load resumes paused. `TimeFlow` is not saved; `AutoPauseOnCriticalAlert` is, because it is a
  preference the player set.

## Gotchas

- Adding a `RngDomain` is append-only. Inserting one in the middle re-points every existing save.
- Facilities with `commandable: false` (the Emergency Dust Collector, `hydrogen_extractor`) must stay unschedulable —
  their one task is the standing order the seeder gives them from their configuration, no order's job
  runs in one (only a room takes a job, and `EngineOrderWorld.IsRoom` asks `Commandable`), and no
  program may target one. This is a GDD rule, stated three times. (Scenarios queue no tasks since
  rooms run programs, so the old "no scenario may queue a task on one" has nothing left to forbid.)
- The order planner refuses recipes that go round in a loop (`The recipes that make {item} go round in
  a loop.`) rather than recursing; it is a walk over items, users first, and never a depth-first descent.
- **No plan chooses a source for metal.** Matter Mix or void dust is the reactor's program's choice, each time it
  is empty, by what storage holds (reactor spec, Decision 3). The exception is a stock order for metal, whose one job keeps
  the recipe it was placed with, which MAKE HERE always names (`OrderRequest.Recipe`); a plan's `Raws` only say whether the rock is there
  (`MINE MORE, OR WAIT ON VOID DUST`). A factory good with two recipes would still go through
  `OrderPlanner.ChooseRecipe`, as a stock order's does; no factory good has two today. A room is the player's choice per recipe
  (`OrderRequest.Rooms`); left unchosen, the planner takes the room of the recipe's kind that would finish it
  first (work already listed there, plus a changeover when its last recipe differs), the first declared of equals.
- **A recipe a plan may never choose is `byRequestOnly`** (room programs spec, Decision 9). The order
  planner leaves it out, so no plan makes Basic Metals from Scrap behind the player's back; the player
  asks for it by name (`OrderRequest.Recipe`). Shipped, `recycle_scrap` is the one. It is not the refit
  spec's forbidden recycle schematic (below): it reverses no build, it turns one raw material into another.
- **Every input comes through the hold** (room programs spec, Decision 8): a bulkhead is one factory run
  of 800 kg of Basic Metals and four Components, and every shipped item a schematic consumes is stored. A bot goes to the hangar; a factory with no
  line to it is not a room for a bot.
- **A room's haul rides the fastest built line** between its two storages, the first declared of equals
  (`EngineOrderWorld.FastestLine`, `RoomTests.ACall_RidesTheFastestBuiltLine_AndTheFirstDeclaredOfEquals`).
  Two lines feed Factory Beta's buffer from the hold, the Technical Materials feed at 1 kg a tick and the
  factory feed at 50; declaration order alone once sent a whole construction unit down the slow one.
- `EnergyState.CapHits` and `StarvedTicks` are independent; reading either alone will mislead.
- **An order's place in `Ranked` is the one ranking**, and `HoldOrder` / `ReleaseOrder` / `CancelOrder`
  (above) the one hold and cancel. A job never moves and a goal never changes: a different goal is a cancel
  and a new order. There is no priority, per-task hold, claim or command that queues a task by hand, and a
  scenario authors no tasks.
- **A facility that is not a room holds at most its one standing order**: one task of its `Configured`
  schematic, `Produce(configured, null)`, which the seeder gives a built passive source; it is never
  finished, never chosen among, and never changed over (`StepProducer`: put down a held run, work a run,
  else start the standing order's next run or read blocked). The kernel's mechanics tests (effort, power,
  buffers, telemetry) stand on that standing order or on a room. A save is refused by path for a room with
  any queue, or a non-room with more than its standing order or a changeover under way (`CheckQueue`).
- **Power on a starved tick goes by task id, not facility order.** Runs already in progress are granted
  before any facility steps (`GrantPowerToRunsInProgress`). A run starting this tick draws on what is
  left, in visit order, for that one tick. Do not restructure this into D3's literal select-all / grant /
  advance-all passes: that reorders the journal and moves deposits relative to selection, so a tick with
  enough power stops being identical.
- **A space is prepared by an ordinary order, and the kernel refuses a surplus at the order** (unfinished
  vessel spec Decisions 2, 4 and 5; `SimulationEngine.Space.cs`). `PrepareSpace` fixes a bare slot's
  price at `Prices[Started]` and builds its supply line, and moves nothing; the bulkheads are an order
  delivering into the slot's buffer, and `FitSpaces` (the head of commissioning) takes the free ones up to
  the price. **`RefuseSurplus` refuses an order of the preparation material into an unbuilt facility's
  buffer beyond what `StorageMath.Owed` says is still owed** (a bare or ready-but-unbuilt space is owed
  nothing; `Owed` counts unfinished orders' undelivered bulkheads), at `PlaceOrder` and never at the belt
  head: nothing in an unbuilt buffer consumes a bulkhead but the fitting, so a surplus would sit there.
  `Owed` also takes off what every unfinished order sending bulkheads there has still to send. **Nor is an
  unbuilt slot sent a construction unit it does not need** (the owner, 2026-12-17): `RefuseSurplusUnits`,
  called from `RefuseSurplus`, refuses a unit of another facility's kind and more of its own than
  `StorageMath.UnitsOwed` (one whole unit less free units in the buffer and `OnItsWay`, the sum `Owed`
  reads too), in every space state until the slot is built, worded `'{slot}' needs 1 more {unit} and
  cannot be sent 3.` A construction unit for a slot not ready waits in its buffer and commissions when the
  space is ready. A built facility's buffer is never checked.
- **Anything outside the kernel changes the world through `SimulationEngine.Execute(Command)`**
  (C0; `docs/superpowers/specs/2026-10-09-kernel-command-surface-design.md`). The shell goes
  through `SimulationDriver.Execute` / `ShellActions.Execute`, and the harness and future
  controllers call it directly. The engine's command methods are internal: outside the kernel nothing can call
  one and get an exception where it should get a refusal (issue #65, item 2). The kernel suite calls them directly.
  - An `ArgumentException` becomes `CommandRefused`; any other exception is a fault. That is honest
    only because **every command validates before it mutates**. `PlaceOrder` checks the whole plan
    before it records anything. A new command must keep that split, or a
    refusal will report "nothing happened" over a half-applied change.
  - **An accepted command leaves a fresh snapshot** (R7), **with every room read as it then is**
    (`AfterCommand`, `ReadRooms`), so a cancel while paused does not leave a room reading WORKING beside
    no jobs and its Scrap until the next tick. The re-read changes readings only, never a time
    share (each tick sets every reading again before it counts one); a room given a job is read in the
    call's own order, walked by the call's own code (`InCallOrder`, above, each order's
    delivery after its rooms) with a tally of the free stock those before it would take, by the
    call's own arithmetic (`RoomCall.Decide`, `DeliveryToSend`, each given the tally), so of two
    rooms wanting the last kit the lower reads what it lacks at once, as the next tick leaves it. A room
    the call serves reads what `SetUp` will leave it, so a call back to the recipe a room is still set up
    for reads the abandoned changeover as WAITING FOR DELIVERY, not CHANGING OVER. The tally's sum is not shared code;
    `ChangingYourMindTests.ACommandWhilePaused_ReadsEveryRoomAsTheNextTickWill_UnlessTheTickMovesItOn`
    is what fails when it drifts from what the call sets aside. `ConstructionProgress` reads the
    snapshot this leaves (*Projections*). Every command method rebuilds its own,
    because the kernel suite calls them directly, and `Execute` rebuilds after a dispatch whose
    method did not, as the net for a new command that forgets. A refusal
    keeps the snapshot it had, reference and all.
  - Commands are inputs, like `Advance`: never logged in state, never saved.
- **The planner's supply is the main hold and nothing else**, and only its *free* stock: present less
  what unloaded calls and deliveries have set aside (`IOrderWorld.Free`). Facility buffers, Launch Pad
  holds, belt cargo and the output of jobs are not supply, even when bound for the hold. Two orders placed
  back to back each make their own, and two orders that read the same hold stock may both count on it
  (`CountedOn` warns, `AlsoCountedOnBy`); only a call sets stock aside. Sequencing orders and avoiding
  over-production is the player's optimization, by the project owner's decision. A raw material nothing
  aboard makes is still planned around in full and reported as a shortage, which never blocks placing. Do
  not reintroduce netting into the planner; see `docs/reviews/2026-10-09-scheduling-baseline.md`.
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
  Decisions 2, 7 and 12; step B). `LaunchExpedition(Dock, Site, Bots = 1, Programs = null)` is a C0 command: it takes a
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
    on.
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
  - A launch takes **free stock only**, of the hangar, as commissioning takes the buffer's. A bot set
    aside for a delivery is refused, naming the shortage and the hangar.
  - **A return splits, and each part lands whole or not at all at its own destination**
    (`StorageMath.Fits`): the bot to the pad's hangar (`ReturnedBots`, the mission's manifest) and the
    yield to the pad's hold (`ReturnedYield`). The split is forced, because a pad's hold accepts no bot, so
    a bot landed there could never fit and the craft would sit in `Unloading` for ever. **Both or
    neither**: one that does not fit reads `Unloading`, deposits nothing, keeps its room held and
    retries each tick. The wait is made unreachable on purpose, and **each part's room is reserved at its own
    destination from the launch on** (`StorageMath.ReturningVolume`): a launch is
    refused unless the yield fits the pad's hold as it stands, and the bot leaves the hangar at the
    launch and so frees the room it comes back to, which the reservation then holds back. A feed into
    the pad therefore waits at its source, its transfer reading `DestinationFull`, rather than taking the
    yield's room (the launch's own check counts cargo already aboard for the pad), and a bot
    ordered while its brother is away is refused at the order when the brother's room is the last
    (`OrderPlanner.NoHangarPlace`), and would otherwise wait in the factory's room rather than
    take it.
  - **A rock field's trip is flown by the programs its bots launched with, over a field grown from a seed, and worked out
    whole at the launch, derived and never saved** (`docs/superpowers/specs/2026-12-20-mining-bot-programs-design.md` for
    the programs, `2026-12-23-seeded-rock-field-design.md` for the field, the flights and the cutting). **The seed is the
    mission's** (`Mission.FieldSeed`, one draw of `RngDomain.Mission`): `LaunchExpedition` draws it **after every check has
    passed**, so a refused launch takes no number and changes nothing, a timed site takes none, and nothing else about a
    trip is random. The field itself is never saved: `FieldRules.Grow(seed)` answers the same rocks each time, and the save
    holds the seed, so changing the generator or the Rift's numbers changes trips already under way. `FieldRun.Of(site,
    dock, crew, catalog, seed)` is the one answer: every bot, in bay order, runs its
    program once each tick it is free, as one cycle (`RuleRunner.Run` over the bot's facts `HasNoTarget`, `CarriesCargo`,
    `AtCraft` and the question `CargoFillIs`; `return to craft` sets it going home and drops its target, so a target line
    below picks again and
    overwrites it, which is why Nearest Rock's Go home ends in `exit`; a pick that finds nothing sets no target and
    leaves going home as it was; **a target is kept until its rock is gone or a return drops it**, so a
    target line reached while one is held changes nothing, and an unconditional `target = rock / sort by distance high
    first` does not flip on each arrival), flies to a place of its own beside its target (`Flight`: turn, burn, flip,
    brake, turn, in whole ticks), cuts dust until it is full, the rock is gone or the craft's room is spoken for, and flies
    home and unloads. **Bots share a rock and never wait for one another**, and never touch: each bay flies at its own
    depth. What a rock has left is divided as it is cut, so what the rocks lose is what lands. **The trip
    stops the tick the craft's hold (`craftHold`) is full**, or at the limit. Locks are the other bots targeting a rock,
    so `where locks < 1` skips a taken one and `sort by locks low first` prefers a free one. A rock is picked by
    `TargetPicker` over the rocks with anything left, each with its `distance` from the bot in mm, its `locks` and its
    `load`, what is left of it; a target of another kind than the field's (`FieldRules.Kind`) matches nothing. It answers
    each bot's legs (`BotLeg`: Docked, Fly, Hover, Cut, Unload), its place, its cargo, each rock's rest and what has
    landed at any milli-tick (`Place`, `Carried`, `Left`, `LandedAt`), which the drawing reads and never works out again,
    the work, the most it could land (`Hold`), the bay each bot flew from (`Bays`, which number the report's
    bots), and a `Report` of `RunNote`s worded by `RunNote.Text` (`BOTS 1 AND 2 SPLIT ROCK 3: 350 KG EACH`, `BOT 2 FOUND
    ROCK 4 GONE: BOT 1 HAD CUT IT`, `THE HOLD IS FULL`, a short trip, the work limit; a bot that never left says what kept
    it: no target line, `RETURN TO CRAFT KEPT IT AT THE CRAFT`, or a target no rock answered (only when a pick that cycle
    found nothing and nothing else decided it); a bot with no rock to answer its TARGET waits
    `AT ROCK k` or `AT THE CRAFT`, and is reported; and any tick a loaded bot has nothing in hand is `HELD
    CARGO`). A run compares by value, its lists by what they hold. `SiteWork.Of(site, run, bots)` is the work and amount for any site (a timed site answers its
    `workTicks`; 0 when no bot leaves, and the craft is then `Working` for the one tick), `SiteWork.MostYields(site, dock)` the most a trip could land, which the launch's room check holds
    back. A mission keeps its crew's programs as copies
    (`Mission.Crew`) and `Resolver.RunOf` caches the run per mission; `WorkOf` and `YieldsOf` read it, so the engine,
    the return yield, the snapshot (`MissionState.Work`, `Run` and `Crew`, the crew's program copies in bay order, rules and all) and `TripClock`
    never disagree. **The snapshot withholds a field trip's `Work` and `Run` until the craft arrives** (`MissionPhases.HasArrived`;
    seeded rock field spec, Decision 9), and for good on a trip called back, though the engine knows both from the launch: no
    surface can then give the field or the trip's length away. A timed site's work is content and never withheld. The bays
    are on the mission itself (`MissionState.Bays`), known from the launch, and `FieldSeed` stays on it for the
    background alone. `LaunchExpedition(Dock, Site, Bots, Programs, Bays)` names one program per bot, each for that bot
    (refused otherwise, and for a site that is no field), and the bay each flies from, going up, within
    `SiteWork.MostBots` (none named is bays 1 up; the launch screen names the bays that hold a bot, so a bot left alone in
    bay 2 is bay 2 in the report and on the Programs screen; `Mission.Bays`, saved); none named flies every bay on the bot's launch default,
    `WorldState.LaunchProgramOf(catalog, bot)`: the one `SetLaunchProgram` set, else the bot's first shipped program
    (`nearest_rock`). The shipped Rift grows 6 to 16 rocks of 530 to 4,800 kg, 40 to 300 m out, for a craft hold of 8,000 kg: the
    middle trip on Nearest Rock is 257 ticks with one bot and 185 with two, and a new game's first is 267
    (`docs/design/balance.md`). `Presentation/MissionProgress` reads the kilograms a trip has landed and has aboard
    at a moment (`RunProgress`, measured against the run's `Hold`, so a short trip reads short), for the pad card and the
    Missions feed alike.
  - `StratumDefinition.EnergyCost` and `HazardPermille` are **unread on purpose**: a hazard would be
    a roll during the trip, which a mission settled at its launch forbids, and
    the energy model has no stored energy to spend.
  - **Bots are items until robots are designed.** `extraction_bot` and `evidence_bot` are ordinary
    stored goods of the bot tier (above), living in the hangar, which ASSEMBLE delivers to;
    `Mission.Group` stays empty, and no `Robot` is created. What happens at the site
    (the demo's animations, the recording) is authored outside the kernel.
  - A mission naming a site, item, pad or storage that is gone is save drift, reported by path.
  - **Every mission is kept**; views show the ones under way plus the last finished per pad. The
    filter is the shell's, so the ledger is never trimmed.

## Designed but not built

`docs/superpowers/specs/2026-08-20-recycling-refit-and-construction-design.md` specifies equipment
refit, salvage and facility construction. Construction exists (a construction unit commissions a slot,
above); **equipment refit and salvage do not** — there are no equipment sockets and no reverse runs.
Read it before implementing either, because its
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
  machine — a refit is a set of ordinary tasks, and every intermediate state is "a part is in a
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
- **A *bot* is a tier of its own, accepted by the hangar and by the factories that work it, and by nothing
  else** (launch holoscreen spec Decision 2; built in step A). `bot` is required on every item, because
  a default of false would let an author who forgot it leave a new bot
  in the main hold, where no launch could find it. `Content/ItemAcceptance` is the one question the
  engine, the order planner and the save's drift check all ask, over `BotAcceptance`:
  a bot is accepted by a **hangar** (a storage some facility names as its `Hangar`) and by the buffer of
  a facility whose *type* has a schematic making or consuming it, and the main hold refuses it; a hangar
  accepts bots **and nothing else**, because it is a crew room and not overflow storage. It reads the
  whole catalog and never the unlocked schematics, so acceptance never changes mid-campaign, and a vessel
  with no bot and no hangar accepts everything everywhere. A bot order always goes to the hangar; an
  order that sends anything else into a hangar, or a bot anywhere that refuses it, is refused at the
  order in the item's words, never at the belt head, and a save holding one is drift. **A bot the hangar
  has no place left for is refused at the order too** (Ruling F-1; `OrderPlanner.NoHangarPlace`):
  `IOrderWorld.HangarPlacesLeft` counts bots inside, on their way in, away, made and still in a room, and
  still to be made by unfinished orders. A hangar has no way out but a launch, which holds its own
  return's room, so a seventh bot ordered on the shipped vessel used to be made and then freeze the
  hangar line at its head for good. A return deposits past any order, so the expedition's split return
  (the Gotchas) leans on `StorageMath.Fits` alone.
- **An *objective* is not an order.** The GDD uses *objective* for story objectives; the player's demand
  is an order (`OrderBook`).
- **Multi-amount deposit is for the reverse direction only.** A reverse run deposits several
  `ItemAmount`s and must hold all of them until all fit; depositing what fits and dropping the rest
  destroys material. `SchematicDefinition` is unchanged and a forward run still has one output.
