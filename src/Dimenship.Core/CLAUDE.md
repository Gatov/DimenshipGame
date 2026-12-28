# Dimenship.Core — the kernel

Loaded when working in `src/Dimenship.Core/` (and, by import, `tests/Dimenship.Core.Tests/`). The loader's rules for the JSON format are in `dimenship/content/CLAUDE.md`; read it before changing `Content/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

## Namespaces

| Namespace | What lives there |
| :--- | :--- |
| `Content/` | The catalog and scenarios: `ContentCatalog`, `Scenario`, `Archetypes`, the JSON loader (`JsonContentSource`) and its file-system seam (`IContentFileSystem`), and where an item may be stored: `ItemAcceptance`, one question over `BotAcceptance`. `StoryLock` is the one question of whether the story has opened a thing: `ClosedBy` answers the flag a site, a purpose, a fitting or a program still waits for, or null, so the kernel and a screen cannot each decide it. |
| `Simulation/` | `SimulationEngine`, `WorldSnapshot`, `Ids`, `Quantities`, `Units`, `SimEvent`. The engine is one partial class across files by concern: `SimulationEngine.cs` (state, `Advance`, `Tick`, the forwards to its collaborators) and `.Commands`, `.Orders`, `.Rooms`, `.Hauls`, `.Production`, `.Transport`, `.Power`, `.Space`, `.Expeditions`, `.Bots`, `.Cores`. A new member goes in the file of its concern; `Tick` stays the one place the phase order is written. Beside it are four internal, stateless collaborators, each built over the catalog and the state and never handed the engine, so none can read its per-tick scratch: `Resolver` (archetypes, rates, queues), `StorageMath` (stock, free stock, room, volume, the writes; a write to a storage the vessel lacks throws), `SnapshotBuilder` (the snapshot, given the tick's deltas as an argument) and `EngineOrderWorld` (the order planner's `IOrderWorld`). A fifth, `CoreUse`, sums what is in use on the computer (*The computer*). Each has direct tests (`Collaborators.Over` builds them with no engine). Six more serve the programs: `RoomWaits` (why a room is not working), `RoomHelp` (whether anybody will bring what it lacks, and for the snapshot who and how, as a `HelpReading`, with `WaitingLoop` for the rooms that wait on each other), `Bookings` (the one hand-out of storage from the top of the ranking down: what each task was handed and lacks, and what nobody booked), `Needs` (what is still to be made of an item, and who asks), `RoomCall` (what a room's program comes to, changing nothing) and `RoomFit` (how many batches fit). `.Programs` holds the commands that write, clone, change, rename and delete the player's programs. |
| `Production/` | `SchematicDefinition`, `SchematicCatalog`, `ProductionTask`, `TransportTask`. |
| `Programs/` | The one language every facility's program is written in (`docs/superpowers/specs/2026-12-18-facility-programs-design.md`): `FacilityProgram` (`For` one `FacilityType`, a list of named `ProgramRule`s, each a `Name` and a tree of steps, with no kind: `docs/superpowers/specs/2026-12-21-named-rules-design.md`), the steps (`Branch`, whose `Else` is null for none; `SetJob`, `TakeOrderedWork`, `LoadJob`, `UnloadThis`, and `ExitProgram`), the conditions (`FactHolds`, `NeedIs`, `StockIs`, `StockCovers`, `StorageFillIs`, and a bot's `CargoFillIs` and `ArmourIs`) and `JobSize` (full runs, or an amount of the product; queued work never by amount). **A program runs once a cycle like statements**: `RuleRunner.Run(program, cycle)` walks every rule in order and hands each action reached to the `IProgramCycle`, which sets what it sets (`Sets`: Job, Load, Unload, Course), so **a later action overwrites an earlier one**, a job of nothing sets no job, and a question reads what the actions above left; `exit` ends the run, and `RunEnd` says so and lists the `StockCovers` that were false on the way (`StockCovers` answers null with no job, which adds none); it names no program id. What a rule may hold is the type's alone (`ProgramCheck.SetsFor`, `SetsOf`, `Fits(condition, ProgramFor)`): nothing may follow an exit in its list, no rule may follow one whose body holds an exit directly, and a rule's name is 1 to `LongestRuleName` (24) letters, digits, spaces and `- ' . , ! ?`, unique in any case (`RuleNameFault`); its heading prints in capitals. `ProgramPath` addresses a step (nothing else takes a path's text apart) and `ProgramPath.Any` walks the steps without writing paths, for what the kernel asks each tick, `RuleText` prints the player's text from the same tree (`LineOfJob` finds, in the lines printed, the one that set a job), `ProgramCheck` says what is wrong with a tree or a name (`MostRuns` 99, `LongestName` 24) for the loader, the save, the commands and the editor alike, and `ProgramNames.ForCopy` names a clone (`F.A` then `F.A v2`, by `NextClone`), except that a copy of a program with no rules is named as a new one (`Program 1`), since the pad's first program, copied from `Empty`, read `EMPTY V2` beside its unload rule. `ProgramFault.IsEmptyList` is a body, then or else left empty: unfinished, not wrong, which the editor draws in the warning colour. The JSON form is in the content notes. `RuleRunner.Compares` is `Comparison`'s one meaning. A program is `For` a `ProgramFor`: a facility type, or the purpose of a bot's tool by its id (`ProgramFor.OfPurpose`; mining bot programs spec, and bot equipment spec, Decision 4), whose actions are `SetTarget(TargetKindId Kind, IReadOnlyList<TargetStage> Stages)` and `ReturnToCraft`, and facts `HasNoTarget`, `CarriesCargo`, `AtCraft` and `CannotFire`; `ProgramCheck` refuses a facility's words in a bot's program and the reverse. A target's stages (`docs/superpowers/specs/2026-12-21-target-picker-design.md`) are `WhereNumber`, `WhereTag` and `SortBy`, steps of their own at `…stages[i]` (`ProgramPath.Stages`); `TargetPicker.Pick(stages, candidates)` filters, sorts top to bottom, breaks ties by the lower number and answers the first or null, a pure function the field run calls; `ProgramCheck.Faults` takes the catalog's `TargetKinds` and refuses an unknown kind, one the purpose does not list, a property the kind lacks, a tag sorted or compared by order, a where after a sort, more than `MostStages` (6), and locks outside 0 to `MostLocks` (8). |
| `Orders/` | The order planner (*Orders and rooms*, below): `OrderPlanner.Plan` (pure) over `IOrderWorld`, the `OrderRequest` / `OrderPlan` records, and `RecipeWords`, which words a recipe (`Basic Metals from Matter Mix`) for the planner's refusals, the engine's placing refusals and the shell alike. |
| `State/` | `WorldState` and its ledgers, `VesselState`, `ScenarioSeeder`, `State/Orders.cs` (`OrderBook`, `Order`, `Batch`) and `State/Save/` (the save DTOs and `WorldSave`). `WorldState.StoryLocks` and `StoryFlags` are the story's two facts the kernel keeps (the Gotchas have the rules). `WorldState.Bots` is the roster of the vessel's bots (*Bots*, below). |
| `Presentation/` | Projections of a snapshot, made and thrown away by the shell (*Projections*, below). |

## Orders and rooms

Five specs hold the rules and their reasons: `docs/superpowers/specs/2026-12-16-room-programs-design.md` ("Decision N" is one of its), `2026-12-25-tasks-book-their-material-design.md` ("the booking spec", which replaces how an order is planned and what counts as need), `2026-12-18-reactor-program-design.md` ("the reactor spec"), `2026-12-18-facility-programs-design.md` ("the facility spec", which replaces the words of both) and `2026-12-23-one-reading-of-a-rooms-wait-design.md` ("the wait spec"). The exact cases behind the bullets below are in `docs/reviews/2026-12-24-kernel-notes-orders-rooms-and-projections.md`, a record of its day.

- **How much a run makes, how long it takes and what it draws is `RunShape`'s alone** (`docs/superpowers/specs/2026-12-27-batch-size-from-energy-design.md`, "the batch
  size spec"). `MachineRun.Of(recipe)` gives it for a facility, `FullRun` is the energy of a run over the energy of a lot, and nothing states a maximum. A second copy of
  the sum would let a screen promise 16 where the kernel makes 15.
- **The kernel counts lots, the least of a product made at once** (`Produce.Lots`, `TaskInstance.LotsDone`, `Batch.Lots`): a recipe is one lot's. A run in hand has
  `RunLots`, saved, since a run may be short and a cancel scraps that much. Runs are never counted and stored; `RunShape` divides lots into them.
- **A load brings all of a job or whole full runs of it** (`RunShape.Load`; batch size spec, Decision 6), so only a load's last run is short. A facility asked for
  16 with material for 10 waits.
- **A task is so many lots of one recipe in one facility** (booking spec, Decisions 1 and 5). An order has one job. A program's
  are `FacilityInstance.Standing`, the tasks its job lines made and it has not begun; the call replaces the list whole each time
  the program runs, so a task whose line was not reached is gone with no rule to drop it. The program does not run while the
  facility works, so such a task stands until the batch is done.
- **Every task books by one walk** (`Bookings.Walk`; booking spec, Decision 2): orders by rank, each program task just before the first
  that lacks its product, or after them all. A load takes what its own task was handed and what nobody booked, never another's.
  Nothing of it is saved. A room deciding is walked with the tasks it is choosing, not the ones it had.
- **Need joins the facilities** (`Needs`; booking spec, Decision 3): what every task lacks, less what is coming. An order's goods are
  coming only once loaded, or parts queued under what waits for them would stop every program from making any; and a
  facility reading need does not count its own unbegun task, or its line would lose its reason by answering it.
- **A call is decided whole, then made** (`RoomCall.Decide`, `DecideCall`; wait spec, Decision 4). Reactors are asked first, then factories; in each group rooms with queued work by rank, then declaration order. Whatever a call changes that a later room or delivery reads must come from the `CallTally`, since no haul exists yet. The tally keeps decisions, never a sum `Needs` could work out.
- **No hidden rule in a program.** A branch taken is never left for its `else`, and never more than is needed is the words `min(need, n)`. The kernel's own limits are whole runs that storage can pay for and that fit (`RoomFit`).
- **A batch a program chose belongs to no order**: only the room's `Batch` names its task, no hold or cancel cuts it, and it writes no `JobStarted` or `JobFinished`. A stock order (a goal a reactor makes) is an ordered job like a factory's.
- **A room's job starts with its load**, and is chosen again at every call and after a command until then. A load takes the whole task off the list however little it brought: what the rest would have made is need again.
- **What a job takes, makes and costs is `JobRecipe.Of`'s to say, whatever the job is** (bot equipment spec, Decisions 8 and 9): the
  catalog's recipe for a `Produce`, and one worked out from the frame and fittings for an `Assemble` or a `Refit`. Reading the
  catalog for a job throws on the first bot. A factory set up for a frame has a setup id no recipe can have (`frame:hauler`),
  which names no material: two bots of one frame take different parts.
- **The player's programs** are `WorldState.Programs.Written`, checked by `ProgramCheck` before every write. A shipped program is only ever cloned, one a facility runs cannot be deleted, and a program with no rules is allowed: that facility does nothing. A Launch Pad's program unloads by the same code as UNLOAD (`WhyNotUnload`, `Unload`).
- **`OrderPlanner.Plan` is pure and plans no parts** (booking spec, Decisions 1 and 8): a `Job`, and `Takes`, an `Ingredient` an input with what unbooked stock covers and whether anybody makes the rest (`RoomHelp.WouldBeMade`). A lack is never a refusal. An order naming neither facility nor recipe first counts the stock of its goal that no task has booked; one naming either makes the whole amount. Lots are a quotient and a remainder, never `CeilDiv`, which wraps on a very large goal. Refusals use the player's words, because the shell shows them as they are.
- **The book** (`OrderBook`) keeps every order in placing order and the unfinished by rank. A job is in the task registry and in **no executor's queue**, and leaves the registry only with its order, so a long order never loses its first jobs. `PlaceOrder` checks a plan against the world as it is now and never replans it.
- **A room** is a built, commandable factory or reactor (`EngineOrderWorld.IsRoom`). `next queued work` is its first ordered job (`RoomList.Of`) and never skips one. A haul is forgotten when it lands, never retired, and writes no event.
- **What a wait means is one row of `RoomWaitTable`.** A new `RoomWait` is appended, and needs a row there and one in the shell model's `StageIcons`; a named test fails without either.
- **`RoomWaits` is the one place a wait is worked out**, and `SimulationEngine.Read` the one that writes it (wait spec, Decisions 1 to 3). It is a reading: no room calls, waits or hauls by it. It is saved, because what a room last said cannot always be worked out from the state (Decision 5).
- **Whether help is coming is `RoomHelp`'s alone** (wait spec, Decision 6; its doc comment lists what counts). A room that is stuck itself is no help, nor is an empty one whose program comes to nothing, whatever lines it has, nor one that waits for what only rooms waiting on it would make (#114). A plan asks by what each program would do with the order's lack added (`WouldBeMade`), and a reactor with nothing to load says what it needs. A new kind is a `HelpKind`, a line in `RoomHelp.Of` and a line in `WaitText`.
- **Hold, cancel and eject** (Decisions 2, 5 and 9). A hold loses nothing. A cancel scraps only a factory's run in hand, and only where the content has Scrap (`ScrapRun`). What is set aside is derived from calls and bookings, so cutting a call or ending a task frees it. A held order books nothing. A refit whose bot has left the hangar for it can be neither held nor cancelled (*Bots*). `EjectStock` takes any item but what a call or a delivery has taken; booked stock may go, and is then lacked.
- **Deliveries** (Decision 7) are decided right after their order's rooms have called, at most one an order a tick. An order to a storage no line will ever reach is refused at placing (`RequireDeliverable`). `Delivered` counts arrivals, and cargo already aboard at a hold or cancel still arrives and counts.
- **The save refuses, by path, whatever play could not have left** (`WorldSave.Restore.cs`, `WorldSave.Checks.cs`). A new field on a job, batch, haul or wait needs its check there.
- **The tests' witnesses work by their own sums**: `Orders/MaterialLedger` weighs all material every tick, and `Orders/RandomPlayer` plays seeded sessions over it without ever asking `Bookings`, `Needs` or `RoomCall`; `Orders/BotWitness` says who every bot is and where by watching the
  lines, the factories and the hangar, and `Orders/FightSums` adds up from a fight's shots what broke and who is lost, without asking the run. None of them asks `JobRecipe` either. Keep it so, or a fault agrees with itself. Stalls the owner chose to keep are in `docs/known-issues.md` and `KnownStallTests`.

## Bots

Two specs hold the rules and their reasons: `docs/superpowers/specs/2026-12-25-bots-are-individuals-design.md` ("the bots spec")
and `2026-12-25-bot-equipment-and-robotics-design.md` ("the equipment spec").

- **The roster and the hangar's stock are two records of one thing, and must agree** (bots spec, Decision 1): for every hangar and
  frame, the bots of `WorldState.Bots` there are the whole bots of its **free** stock (`WorldState.FreeWholeUnitsOf`), since a bot
  leaves by name the tick its unit is set aside for a factory. Whatever writes one writes the other in the same step: `Board` at
  a launch, `Disembark` at a landing or a cancel (`SimulationEngine.Bots.cs`), and `Send` as a factory loads a refit
  (`.Rooms.cs`). A save that breaks it is drift, and random play checks it after every tick (`Roster.Fault` in the tests).
- **A bot is in a hangar, on a mission or at a factory**, and in exactly one of them (`Bot.Hangar`, `Mission`, `Factory`). `Factory`
  covers the way there and the way back.
- **A whole free unit in a hangar that the roster does not name is met once a tick, after transport** (`WorldState.EnrolArrivals`). A
  line carries a frame in halves and as stock, so who a unit will be is written as its factory puts it down
  (`BotRoster.Homebound`, a new bot's design or the bot it is), and the oldest entry of a frame takes the first whole unit. A
  unit nobody is owed throws, since named anyway it would be a stranger in the hangar. The seeder enrols a scenario's `bots`
  itself. Roster order is enrolment order, and nothing sorts it.
- **A name is made once, at enrolment, and saved** (bots spec, Decision 2; equipment spec, Decision 5): `BotDesignation.For` the frame's letter,
  then the letter of what its first tool was for, or the frame's alone, and a serial counted for those letters. `Bot.Letters` is
  kept, because a refit changes what the bot is for and not its name. Only `RenameBot` changes a name, wherever the bot is. No two bots
  have the `Same` name, so a refusal or a report may name a bot by it alone.
- **A bot whose tool is for a purpose some program is for always keeps one** (bots spec, Decision 3; equipment spec, Decision 4). `ProgramToKeep` is the one rule, at
  enrolment and after a refit: the program wanted while it exists and is for that purpose, else `NewBotProgramOf`. A bot with no
  tool, or with a camera, keeps none. `SetBotProgram` changes it, only while the bot is in a hangar; `SetNewBotProgram` changes what the next one starts on and no bot
  aboard. A program a bot keeps cannot be deleted.
- **What a build can do is `BotReading.Of`'s to say, and nothing stores it** (equipment spec, Decisions 1 to 3). `BotBuild` is a
  frame and every socket it declares, named and never numbered, compared by value; `BotBuilds.Fault` refuses only what cannot
  be fitted, and `BotReading.Lack` says why a bot that may be built can do no work. What a bot is for is its tool's purpose, never its frame.
- **A new bot is one job in one factory, made to a design** (equipment spec, Decision 8): `Assemble(BotDesign)`. No recipe makes a bot, so
  a bot ordered as goods is refused, and no program can make one.
- **A refit is one job in one factory too** (equipment spec, Decision 9; `OrderPlanner.RefitFault` lists what is refused). It takes the new parts from storage
  and the bot from the hangar, so its factory needs a built line each way (`CanGoAndReturn`). The bot is set aside from the order on
  (`WorldState.RefitOf`) and no launch takes it, and a plan that asks whether the vessel can mine reads it as what the refit will make of it
  (`CanMine`), held or not. What comes out leaves as Scrap, by the weight of its material (`JobRecipe.ScrapOf`), and help is coming from the
  bot's leaving on (`RoomHelp`), since nothing stops the refit after that.
- **Once the bot has left for its refit, the order can be neither held nor cancelled** (`WorldState.BotAwayFor`, which both commands, the
  snapshot and the save ask), or the bot would be left half way down a line. It speaks of the bot's **newest** refit only: units of a
  frame are alike, so an older order may still wait for its own after another has brought the bot home, and stopping that one strands nobody.
- **A mission keeps what its bots carried** (equipment spec, Decision 7): `Board` copies each `Bot.Build` into `Mission.Builds`, one a
  bot. `Resolver.RunOf` flies a trip from those and never asks the roster, so a trip under way, a report and a replay read the
  same after a bot is changed. A build is replaced and never edited in place.
- **A socket says whether its fitting is broken** (`SocketFitting.Broken`; `2026-12-27-bots-fight-a-drone-swarm-design.md`, "the drone swarm
  spec", Decisions 4 and 7, and `docs/superpowers/plans/2026-12-28-what-a-trip-leaves.md`). A broken part does nothing and still weighs, and a
  broken tool is still that tool, so purpose, name and program stand. `BotReading.Lack` names it only where a whole one in its place would do. Nobody
  orders a broken part: a new bot's design is whole, and a refit may leave a socket broken only where the bot has that same broken part.
- **What a trip broke goes onto the roster in the step its craft docks, and not before** (`Disembark`; Decision 18). Till then the roster, the
  stock and every count the snapshot shows are the crew's as it left, on a lost trip too, or a hangar place come free would tell the player how the
  fight ends. `Mission.Builds` stay as the bots left, so what this trip broke (`FieldRun.Outcomes`) is told from what was broken before.
- **A bot is lost only with everybody that left** (Decision 6): the mission docks as `Lost`, lands nothing, and those bots leave the roster and the
  stock for good; one that stayed aboard comes home. **An id and a serial are never given again**, since a mission and a finished refit name a bot by
  id, and a made name is never a lost bot's (`WorldState.WasLost`), though the player may give it. So a bot a mission or an order names
  may be gone: ask `BotNames.Of` what it is called, never the roster.
- **Repair is a refit and nothing more** (Decision 7): `BotOrder.Repair` is the one for every broken socket, null when none is. The same fitting put
  in a broken one's place is a change, paid for and scrapped (`BotBuilds.BreaksAt`).
- **Which bots a site takes is `SiteWork.Takes`** (equipment spec, Decision 6): those whose tool is for the site's purpose, and at a timed site only one that
  can do its work. A field takes one that cannot, which stays aboard and is told of in the report. The launch and the launch screen both ask it.

## The computer

`docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md` holds the rules and their reasons. Amounts are in thousandths of a micro-core.

- **`CoreUse` is the one sum of what is in use** (Decision 3), and the tick, the snapshot, the line of rooms and the two commands ask it. It is worked out from the
  state each time and never stored, so no hold, cancel or changed program has anything to give back. A vessel with no computer counts nothing, and nothing waits there.
- **A room works from its batch's first run until the last is put down** (`Batch.StartedLots > 0`), and its micro-cores come free on the tick after.
  A program costs by `ProgramPath.Steps`: each condition and each action, and never a name or an `else`.
- **The line is the batches'** (Decision 4): `Batch.AskedAtTick`, the tick it had all its first run takes, so a hold or a cancel leaves the line with no rule of its own.
  The first is the one that asked earliest, then the one declared first, and nobody passes it. Only `MayStart` lets a batch begin, and only its first run is asked about.
- **One room may always work.** With none at work the first in line starts whatever is in use, and the computer reads over 100%. Do not make this a
  refusal: a long program or an open simulation could then stop all production.
- **A source no one commands never waits** and always counts as working: the way back from any loss depends on it.
- **A simulation is one fact, `ComputerInstance.SimulationOpen`** (Decision 6), set by `OpenSimulation` and `CloseSimulation`. Which trip and which crew is the shell's.
  Opening one is refused while its micro-cores are not free; it stands in no line and takes no game time.
- **The computer's draw is standing draw**, read as the tick begins and paid beside the sinks', so it is never refused and does not depend on which room starts first.
  A list of who draws takes `ComputerReading.PowerDrawLastTick`, what the tick charged; `PowerDraw` is what the next one will.
- **What a room waits for is `RoomState.ForCores`**, which says whether another is before it: enough may be free and the room still have to wait.
- `Orders/CoreWitness` holds random play to all of this by its own sum. It must never ask `CoreUse`.

## Projections

`Presentation/` holds projections of a snapshot, made and thrown away by the shell. Each type's doc comment has its rules, and the record above their exact cases.

**The shell never works out again what the kernel already says.** A projection words or filters a kernel reading (`RoomState.Help`, `OrderReading`, `RoomWaitTable`); one that worked it out from the snapshot named rooms the kernel knew to be no help.

- `DrawnGraph` (with `BaseGraphLayout` and `BaseGraphNodes`, in grid cells, not pixels) says which lines and clamps are drawn beside unready slots.
- `ConstructionProgress` is one unbuilt slot's phase, read from the newest order for it. It is not a ladder that only climbs: a hold, a release or an ejected unit takes it back.
- `ConstructionOrder`, `BotOrder` and `RecipeOrder` make the `OrderRequest`s behind BUILD, a new bot or a refit, and one run of an item. `RecipeOrder.For` is null when two recipes make the item, since a button that picked one would show one cost and spend another, and for a bot, which no recipe makes. `BotOrder` sends every bot to the first dock's hangar, built or not, and names a refit by its bot (`RefitTitle`): its goal is a unit of the frame, as a new bot's is, so whoever words it by the goal says a bot was made that was not.
- `BotLackText` is why a bot cannot do its work, for every screen, a trip's report and the launch that is refused for it.
- `BuildQuote` is what a construction plan costs, and `BuildVerdict` the one line of it an unbuilt card shows. `Notes` never move the verdict.
- `ExecutorCondition` is how a facility stands. Its `Tone` is what it asks of the player and the only thing the shell colours by: the steps a healthy room goes through on every batch are `Routine`.
- `WaitText` is a wait in the player's words, and `WaitSubject` what the words are about, both chosen by the same branch. A room's card and its inspector read the one sentence. `WayOut` is the line for a factory stopped at a part nobody makes, and null for any other wait; it speaks of queueing only where the program takes queued work.
- `RoomReport` and `OrderList` are a room's and the orders' readings. `RoomReport.Queue` is a facility's tasks in the order they get material, its program's among its orders, off `WorldSnapshot.Lacked`; `OrderList` holds the player's orders only. An order reads `DELIVERING` only while the kernel says so (`OrderReading.Delivering`), and `CancelCost` words what a cancel would lose.
- `ItemTiers` sorts items by what makes and uses them, and is never authored.
- `HangarBots` is who is in a hangar, who with a tool for a purpose is free to fly, in roster order, and how many places are taken (`Count`); `CrewNames` is a trip's bots by bay, for
  every view that says who did what (`RunNote.Text` takes it), and `BotNames` what one bot is called, on the roster or lost.
- `PadMissions` and `PadCargo` are a pad's current mission and its UNLOAD, written once so that no two views filter them differently.
- `StockLocations` and `HeldStock` say where an item is and who has set it aside, a task that booked it included (`WorldSnapshot.Booked`). Free is `Amount − Held` everywhere.
- `SpacePreparation` is one slot's space. Its `Owed` is already net of what orders still send, so a covered space offers nothing.

## Determinism contract

- `SimulationEngine` holds **no wall-clock reference and constructs no random source**. All time
  enters through `Advance(long ticks)`; randomness comes from `WorldState.Random`'s per-domain
  streams (`RngDomain` is append-only, and a shorter saved array is extended rather than rejected).
- Pause, speed multiplier and catch-up live in `SimulationDriver` (the Godot layer), deliberately
  outside the reproducible path.
- **Declaration order is the determinism contract.** Content order, executor order, item order — a
  helper that reorders anything is hiding a bug. `WorldBuilder` in the tests preserves it for this
  reason.
- **What stands is charged before anything moves**: the sinks, the computer at what is in use as the tick begins, then every built facility and line.
- **A tick advances expeditions, then the rooms' calls, then transport, then the enrolling of bots, then commissioning, then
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
- **A room keeps its own room.** A room calls only what `RunShape.Load` allows and fits beside its stock, its cargo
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
  order the seeder gives it from its configured schematic, and an item it makes is never a
  job (`IOrderWorld.IsMadePassively`).
- Declaration order of `PostponeReason` is root-cause priority (see `PostponeReasons.RootCause` in
  `Simulation/Ids.cs`). A reason is appended, never inserted.
- Dictionaries built in the engine constructor are **indexes rebuilt from state, never saved**.
- The save contract is that `(catalog, state)` is sufficient: advance 500 ticks, save, load, advance
  500 more must equal advancing 1,000 in one go, byte-for-byte.

## Save format

`src/Dimenship.Core/State/Save/` — `SaveFile.cs` holds one DTO per state type, mirroring the tree
rather than reusing it, and `WorldSave` maps between them, one method per part of the state: `.Capture.cs` out, `.Restore.cs` back, and `.Checks.cs` holds the restored world to the content and the scenario.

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
- Saves are **version 20**, in which the vessel has its `computer` (optional: the `model` it is, whether a `simulationOpen`, and its `powerDrawLastTick`) and a batch the tick it asked for
  micro-cores (`askedAtTick`, optional). Refused by path are a computer the catalog lacks, one the scenario has and the save does not or the other way
  about, and an `askedAtTick` on a batch with a run started, on a vessel with no computer, below 0 or past the save (`CheckComputer`, `CheckLine`).
  In version 19 each socket of a build says whether its fitting is `broken`, and each mission keeps its bots' `names`, one a bot (the
  drone swarm spec, Decision 18). By path are refused: a broken empty socket, a broken part ordered of a factory, names that are not one a bot, are no name or are not the roster's
  while the trip is under way, a mission whose bot is off the roster unless the newest that names it is `Lost`, and a `Lost` one with nobody
  gone or no swarm at its site (`CheckNames`, `CheckLost`, `CheckMadeWhole`). Who fell is not worked out again, or a retuned weapon would refuse a campaign. Version 18 counts lots (`lots`, `lotsDone`, `runLots`, `startedLots`; batch size spec) and has `ticksDoneThisRun` where version 17 had work done, and no `runActive`
  or `energyChargedThisRun`: a run is in hand while `runLots` is above 0, and its draw follows from its ticks. A `runLots` below 0, 0 with a run
  waiting to be put down, or on a job no facility is on is refused by path; one above a full run is not, since a machine changed in content finishes its run. In version 17 each bot has its `build` (`frame`, and `sockets` in the frame's order, an empty one without its `fitting`) where
  version 16 had `kind`, its `letters`, and a `factory` where it may be instead of a hangar or a mission; serials are counted by `letters`; `newBotPrograms` name a `purpose`, and a
  bot's program is `for` one. `bots.homebound` holds the units on their way to a hangar, and an order's job may be an `assemble` (its `design`) or a `refit` (`bot`, `fromBuild`, `toBuild`).
  Letters are held to their form and never to the catalog's of today, so a letter changed in content refuses no campaign. A homebound unit with no
  bot or a bot with no unit, a refit whose bot is not where its factory says, and a held refit whose bot has left are refused by path (`CheckHomebound`,
  `CheckRefits`). Each mission has its `builds`, one a bot. A lost fitting, one in a socket of another kind, sockets that are not the
  frame's, a build over its volume, builds that are not one a bot and a build on another frame than its bot's are refused by path
  (`CheckBuild`, `CheckMissions`). Version 16 added the roster, `bots` (each bot's id, serial, name, program, and a hangar or a mission; and the
  counters), each mission's `bots`, and `newBotPrograms` where version 10 to 15 had `launchPrograms`. A bot in no place or in two,
  an id or serial given twice or never given out, a name no command would have left or two bots share, a hangar whose bots are not its stock, and a trip whose bots are
  not on it, or not the kinds its manifest took, are refused by path (`CheckRoster`). In version 15 an order has exactly one job, and each facility writes `programTasks` (its `Standing`: a recipe and batches, empty when it has none) where it wrote `waiting`; a task of no batches, of more than a program can ask for, a second of one recipe, or one its facility cannot run is refused by path. Version 14 dropped what nothing in the kernel used (#108): the compute budget, reservations, robots,
  the mission's robot group, and a facility's efficiency, integrity and installed programs. **Do not declare state ahead of
  the system that uses it**: each such field is carried through the seeder, the save and the tests for nothing, and the
  version moves anyway when the real one arrives. Version 13 is where a mission to a rock field carries its `fieldSeed` (seeded rock field spec, Decision 1), required
  at a field and refused at a timed site, and a bot's program may hold `CargoFillIs`. Version 12 has trips over a fixed field
  this build cannot fly, so it is refused. In version 12 a rule became a name and a body, and `exit` is a step (named rules spec), so a program of version
  11, whose rules have kinds (`"rule": "job"`), is refused. Version 11 made a target a kind and its stages (target picker
  spec), so a crew or player program of version 10, written `nearest rock with locks`, is refused. Version 10 added each mission's `crew` (the programs its bots launched with, copied whole, in bay order, as
  `WrittenProgramDto`, so editing or deleting a program never changes a trip under way), its `bays` (the bay each bot
  flew from, one per bot, going up, within the pad's craft; anything else is drift at `.bays`) and the world's
  `launchPrograms` (each bot type's launch default the player set). A crew whose count is not the trip's bots, a crew
  program `ProgramCheck` faults or whose `for` is not what the bot flying it was for, and a launch default naming a lost purpose or
  program are drift, by path. Version 9 added the player's `programs` (id, label, kind and rules in the content's own form, `RuleDto`; a chain of else ifs nests two JSON levels to a choice, so the save and the content reader allow 256), each facility's `waiting` (optional), and no `batchRuns`. Version 8 made a facility's `program` optional (the extractor has none; a commandable one without, or with one of another kind, is drift) and let a room's batch name a task no order owns. Version 7 added the room programs: `orders` (every order the book keeps and the rank
  as its own list of ids), each facility's `program`, `batch` (optional), `pendingScrap`,
  `wait`, `missing` (optional) and `somebodyIsMakingIt`; the utilization arrays are `waitingForDelivery`,
  `missingMaterial` and `storageFull` where they were `waitingInput` and `waitingOutput`,
  and each task's `purpose` (required) with `forJob` / `forOrder` (optional). It carries no plan, claim,
  task condition, priority or per-task hold: a field outside the DTOs is refused as unknown, never
  half-read. A rank
  that is not exactly the unfinished orders once each, a job that is no facility's work (a production with a run
  count, a new bot or a refit) or is another order's, a batch for no order's job in that room, and a haul
  naming an order or job that is gone are reported by path; a program the catalog lost is drift.
  Version 6 added each facility's `space` and the vessel's `preparation` (unfinished vessel spec
  Decision 9); `preparation` is optional (null on a whole vessel) and a space's `supplyLine` is too; its
  prices are restored from the save and never compared with the scenario's, so a retune is not drift,
  while a changed supply line or bare slot is, at `vessel.facilities[i].space`. A space no play could
  leave (fitted past its price, ready short of it, built while not ready, starts fewer than spaces
  started) is reported by path.
- **Every save before version 20 is refused, and nothing upgrades one** (the owner, 2026-12-16; version 10 by the mining
  bot programs spec, 2026-12-20; version 11 by the target picker spec and version 12 by the named rules spec, 2026-12-21; version 13 by the seeded rock
  field spec, 2026-12-23; version 14 by #108, 2026-12-24; version 15 by the booking spec, version 16 by the bots spec,
  version 17 by the bot equipment spec, 2026-12-25, version 18 by the batch size spec, 2026-12-27, version 19 by the drone swarm spec and version 20 by the micro-cores spec, 2026-12-28):
  `This save is version {n}. This build plays by new production rules and reads version 20 only.` A version 6 world is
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
- **Recipes that go round in a loop are a job like any other**, since no part is planned; `Bookings.Walk` places each task once, so
  the walk ends (`RecipesThatGoRoundInALoop_EndTheWalk`).
- **No plan chooses a source for metal.** Matter Mix or void dust is the reactor's program's choice, each time it
  is empty, by what storage holds (reactor spec, Decision 3). The exception is a stock order for metal, whose one job keeps
  the recipe it was placed with, which MAKE HERE always names (`OrderRequest.Recipe`). A factory good with two recipes would still go through
  `OrderPlanner.ChooseRecipe`, as a stock order's does; no factory good has two today. A room is the player's choice per recipe
  (`OrderRequest.Rooms`); left unchosen, the planner takes the room of the recipe's kind that would finish it
  first (work already listed there, plus a changeover when its last recipe differs), the first declared of equals.
- **A recipe a plan may never choose is `byRequestOnly`** (room programs spec, Decision 9). The order
  planner leaves it out, so no plan makes Basic Metals from Scrap behind the player's back; the player
  asks for it by name (`OrderRequest.Recipe`). Shipped, `recycle_scrap` is the one. It is not the refit
  spec's forbidden recycle schematic (below): it reverses no build, it turns one raw material into another.
- **Every input comes through the hold** (room programs spec, Decision 8): a bulkhead is one factory run
  of 800 kg of Basic Metals and four Components, and every shipped item a schematic consumes is stored. A bot goes to the hangar; a factory with no
  line to it is not a room for a new bot, and one without a line each way is not a room for a refit.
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
  else start the standing order's next run or read blocked). The kernel's mechanics tests (runs, power,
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
    share (each tick sets every reading again before it counts one). It takes the tick's two moments in the tick's
    order: every empty room as the next call asks it, decided and not made (`DecideCall`), then every room the call
    would not serve as having stood, so what a room reads while paused is what the next tick leaves it
    (`ReadRooms` has the cases). `ConstructionProgress` reads the
    snapshot this leaves (*Projections*). Every command method rebuilds its own,
    because the kernel suite calls them directly, and `Execute` rebuilds after a dispatch whose
    method did not, as the net for a new command that forgets. A refusal
    keeps the snapshot it had, reference and all.
  - Commands are inputs, like `Advance`: never logged in state, never saved.
- **The planner's supply is the main hold and nothing else**, and only its *free* stock: present less
  what unloaded calls and deliveries have set aside and what tasks have booked (`IOrderWorld.Unbooked`). Facility buffers, Launch Pad
  holds, belt cargo and the output of jobs are not supply, even when bound for the hold. Two orders placed
  back to back each make their own. Sequencing orders and avoiding
  over-production is the player's optimization, by the project owner's decision. **A delivery to a slot alone takes booked
  stock** (`DeliveryToSend` says why); no shipped recipe takes what a slot is sent. Do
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
  Decisions 2, 7 and 12; step B). `LaunchExpedition(Dock, Site, Bots, Bays = null)` is a C0 command that **names the bots
  that fly**, one id a bay (bots spec, Decision 4; none at a site that takes no bot). A bot not in this pad's hangar, named
  twice, waiting for its refit or not one the site takes (`SiteWork.Takes`) is refused by its name (`RequireBots`), before anything changes. It takes
  one whole unit of each named bot's frame from the pad's **hangar** and records a `Mission`, whose manifest is those units grouped by frame in the order the
  bots are named. A count outside `1..min(botLimit, craftBays)` is refused, **before the stock is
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
  - **The lifecycle is `Preparing`, `Outbound`, `Working`, `Inbound`, `Unloading`, `Delivered`**, or `Lost` in place of the last for a trip
    that lost its crew (`MissionPhases.IsHome` is either, and what a view of a finished trip asks),
    with `Unloading` and then `Cancelled` appended after `Lost` (enums are appended, never
    inserted). A launch prepares for `SimulationEngine.LaunchPreparationTicks` (10, a constant of
    the pad and not per site); a site then authors `transitTicks` (one leg, and the trip home takes
    as long) and its work. `AdvanceExpeditions` (renamed from `ReturnExpeditions`, in the same
    place in the tick, so a landing is still picked up by a line leaving the pad that tick) steps
    each mission one timed phase per tick. A landing moves `Inbound` to `Unloading` and deposits in
    the same tick.
  - **`Mission.ArrivesAtTick` is the tick the current timed phase ends**, and the snapshot reads it
    as `MissionState.PhaseEndsAtTick` (null outside the four timed phases). A docked mission keeps it, so the
    snapshot reads the same field as `MissionState.DockedAtTick` in `Unloading`, `Delivered` and `Lost`: the tick the craft came
    home, which is all a save holds of how long a trip took (trip simulation spec, Decision 15). The saved name predates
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
  - **What bots are for and made of may wait for the story too** (drone swarm spec, Decision 20): a purpose and a fitting that is no tool name
    a flag as a site does, a tool is closed with its purpose and a program with the purpose it is for. A plan for a bot or a refit that names a
    closed fitting is refused (`EngineOrderWorld.FaultOf`), and so is every command about a closed purpose's programs (`RequireOpen`). The
    snapshot's `Programs` and `NewBotPrograms` leave them out, so a screen that lists either has nothing to remember. The save holds them all.
  - A launch takes **free stock only**, of the hangar, as commissioning takes the buffer's. A bot set
    aside for a delivery is refused, naming the shortage and the hangar.
  - **A return splits, and each part lands whole or not at all at its own destination**
    (`StorageMath.Fits`): the bots to the pad's hangar (`ReturnedBots`, the mission's manifest less a lost trip's fallen) and the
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
    bots), and a `Report` of `RunNote`s worded by `RunNote.Text` (`HM-K8 AND HM-B3 SPLIT ROCK 3: 350 KG EACH`, `HM-B3 FOUND
    ROCK 4 GONE: HM-K8 HAD CUT IT`, `THE HOLD IS FULL`, a short trip, the work limit; a bot that never left says what kept
    it: no target line, `RETURN TO CRAFT KEPT IT AT THE CRAFT`, or a target no rock answered (only when a pick that cycle
    found nothing and nothing else decided it), and one that cannot do the work never runs its program and says what it lacks (`HM-K8 STAYED ABOARD: NO THRUSTER`); a bot with no rock to answer its TARGET waits
    `AT ROCK k` or `AT THE CRAFT`, and is reported; and any tick a loaded bot has nothing in hand is `HELD
    CARGO`). A run compares by value, its lists by what they hold. `SiteWork.Of(site, run)` is the work and amount for any site (a timed site answers its
    `workTicks`; 0 when no bot leaves, and the craft is then `Working` for the one tick), `SiteWork.MostYields(site, dock)` the most a trip could land, which the launch's room check holds
    back. A mission keeps its crew's programs as copies
    (`Mission.Crew`) and `Resolver.RunOf` caches the run per mission; `WorkOf` and `YieldsOf` read it, so the engine,
    the return yield, the snapshot (`MissionState.Work`, `Run` and `Crew`, the crew's program copies in bay order, rules and all) and `TripClock`
    never disagree. **The snapshot withholds a field trip's `Work` and `Run` until the craft arrives** (`MissionPhases.HasArrived`;
    seeded rock field spec, Decision 9), and for good on a trip called back, though the engine knows both from the launch: no
    surface can then give the field or the trip's length away. A timed site's work is content and never withheld. The bays
    are on the mission itself (`MissionState.Bays`), known from the launch, and `FieldSeed` stays on it for the
    background alone. A launch names no program: each bay flies a copy of the one its bot keeps (*Bots*). It names the
    bay each bot flies from, going up, within `SiteWork.MostBots` (none named is bays 1 up; the launch screen names the bays
    that hold a bot, so a bot left alone in bay 2 flies from bay 2; `Mission.Bays`, saved). The shipped Rift grows 6 to 16 rocks of 530 to 4,800 kg, 40 to 300 m out, for a craft hold of 8,000 kg: the
    middle trip on Nearest Rock is 257 ticks with one bot and 185 with two, and a new game's first is 267
    (`docs/design/balance.md`). `Presentation/MissionProgress` reads the kilograms a trip has landed and has aboard
    at a moment (`RunProgress`, measured against the run's `Hold`, so a short trip reads short), for the pad card and the
    Missions feed alike.
  - **A line of the report about a moment keeps its tick** (`RunNote.At`; trip simulation spec, Decision 14): the tick of the
    work a wait or held cargo began, a rock was found gone, or a split's last cut ended, and null for a line about the whole
    trip. It is the tick the report is ordered by, part of a note's equality and never of its words, and is worked out with
    the run and not saved. A wait's ticks from it are all standing ones, which a replay's lanes lean on.
  - **Why a bot was told what it was told is written by the branches of `FieldTrip.Decide` and by nothing else**
    (`FieldTrace`; trip simulation spec, Decision 16): nothing reads a program and a finished run to work a cause out, or a
    replay would one day name a rule that did not act. A trace flies the trip again through `FieldRun`'s internal door and
    its `Run` equals `FieldRun.Of`'s, by test; it is on no run, snapshot or save, and an untraced trip writes none of it.
  - **A flier that steers is `Steering`'s alone** (`docs/superpowers/specs/2026-12-27-bots-fight-a-drone-swarm-design.md`,
    Decision 11, which has the model): round a target at a range (`Circle`), or to a place where it comes to rest (`Reach`), a
    tick at a time, and `Between` is its place between two ticks for the drawing. Step every flier of a tick from the places
    and velocities at its start, or the one declared later has a tick's advantage. Every sum is checked, so a number too
    large throws and never wraps. A target that flies is left half of the correction (`Steering.Meant`), or two that circle each other shake. Which way
    a flier is pushed is read off its path (`FieldRun.BotThrust`, `DroneThrust`) and kept nowhere. `Flight` stays the way a rest-to-rest flight is flown.
  - **A field may hold a swarm, and then every flight there is steered** (`FieldRules.Swarm`, `FieldTrip.Swarm.cs`; the same
    spec, Decisions 1 and 9 to 12, and `docs/superpowers/plans/2026-12-28-second-crew.md`). A bot and a drone are both a `Unit`,
    run their programs through one cycle, and are `enemy` to each other. **Every step of a tick is worked out from where all
    were as it began, and only then are any moved.** An engaged flier (`LegKind.Engage`) and a drone with nobody to fight, which
    circles its ship as far out as it was grown (`LegKind.Patrol`), are asked their program every tick, and a flight is flown to its end. The drones are the seed's by a sequence of their own, whose order of draws is part of the save
    format; no rock moves for there being any. The run keeps a `Flier` a tick (`BotPath`, `DronePath`), since a steered
    flight cannot be worked out from its ends: ask `Place` and `DronePlace`. A mining run keeps none and is flown as it was.
  - **Two crews shoot, break and fall, and nothing of it is drawn** (`FieldTrip.Fight.cs`, `.Scrap.cs`; the same spec, Decisions 3 to 6
    and 13 to 15, and `docs/superpowers/plans/2026-12-28-the-fight.md`). `WeaponPart.Hit` is what a shot does and `BotDamage` what a bot has
    left. **Every shot of a tick is worked out before any lands, and lands at the tick's end**, so no crew gains by being declared
    first, two may fell each other, and whoever falls is down from the next tick. A fitting that is broken still weighs. A felled
    drone leaves a heap numbered as it was, so a leg at one says `IsScrap`; any bot with a hold loads it, with no tool.
  - **`HoldFull` is of the craft, never of the room a launch kept**: at a swarm that room is the scrap of the most drones, so taking the last
    of it is `Cleared` (`FieldTrip.IsRoomForAll`).
  - **What a report calls lost is asked of the parts** (`BotDamage.IsBare`), never of `ArmourPercent`, which is rounded down for a program.
  - **The run says what became of a crew** (`FieldRun.Outcomes`: left, down since, what this trip broke by socket; `Lost`, `ComesHome`), **and the docking applies
    it** (*Bots*). A bot flies as its build left: `BotDamage` starts from the parts still whole, and a part broken before is never reported again.
  - **A target is a kind and a number**, since a rock and a drone may both be 2. **What a site brings home is `StratumDefinition.Brings`
    and never `Yields`**: a site of a swarm and no rocks names an item and yields 0 of it. The scrap a fight may land is in the room
    a launch keeps (`FieldRun.MostLanded`), reckoned on the most drones the site may have, and not in `Brings`. What a bot lacks is asked of the field
    (`BotReading.Lack(FieldRules)`), since a fighter needs no hold and more thrust than none; a screen asks `SiteWork.LackAt`, or
    `BotReading.LackAtItsWork` with no site chosen, and never `Lack(atField: true)`, which would keep at home a bot the kernel sends out.
  - `StratumDefinition.EnergyCost` and `HazardPermille` are **unread on purpose**: a hazard would be
    a roll during the trip, which a mission settled at its launch forbids, and
    the energy model has no stored energy to spend.
  - **A bot is stock and an individual at once** (*Bots*). The two frames, `hauler` and `surveyor`, are ordinary
    stored goods of the bot tier (below), living in the hangar, which every new bot's order delivers to, and the roster says who they are and what each carries.
    `Mission.Bots` keeps who flew after the trip is over, for its report. What happens at the site
    (the demo's animations, the recording) is authored outside the kernel.
  - A mission naming a site, item, pad or storage that is gone is save drift, reported by path.
  - **Every mission is kept**; views show the ones under way plus the last finished per pad. The
    filter is the shell's, so the ledger is never trimmed.

## Designed but not built

`docs/superpowers/specs/2026-08-20-recycling-refit-and-construction-design.md` specifies salvage and the upgrading of
facilities. **Neither exists**: nothing is run in reverse, and no facility has a socket. A bot's sockets are built, by other rules, which
are in *Bots* and win for bots. Read the draft before implementing either, because its
central decisions are ones an implementer would otherwise make differently and wrongly:

- **Two words in that spec already mean something else in this repo. Do not merge the meanings.**
  `module` is a shipped **bulk commodity** (`"id": "module"`, *Robot Module*, `holdCapacity`
  2500000), produced by `assemble_modules` and consumed by `assemble_frames` — an ordinary stored,
  fungible factory-chain ingredient. `slot` is an authored **facility node position**
  (`FacilityState.BuiltAtStart` false), which is how the fixed layout reveals facilities as they are
  built. The spec's *module* is a fitted piece of equipment and its *slot* is the socket holding
  one; neither is the shipped concept. For bots the words are *fitting* and *socket*. A change that quietly makes the
  shipped `module` item unstorable would break the factory chain.
- **A facility's equipment socket is a storage** in that draft, and its fitted module an item in one, never in Resource Storage. A bot's is not: its build is a list
  of ids (`BotBuild`), no fitting is an item, and a refit is one job. Whether a facility's upgrades follow the draft or the bots is the owner's to settle.
- **Salvage reverses the build schematic; never author a recycle schematic.** A recycle names the
  build schematic and a direction, and returns its inputs scaled by a permille recovery fraction.
  Authoring a separate recycle recipe duplicates the inputs into a record that can drift from them,
  and the symptom of that drift is an economy exploit: rebalance a recipe, forget its twin, and the
  vessel becomes a material source. Until it exists, what a refit takes out of a bot becomes Scrap, as a cancelled run's work does.
- **Multi-amount deposit is for the reverse direction only.** A reverse run deposits several
  `ItemAmount`s and must hold all of them until all fit; depositing what fits and dropping the rest
  destroys material. `SchematicDefinition` is unchanged and a forward run still has one output.
- **A bot is never scrapped or worn**: a fitting is whole or broken, and only a fight breaks one or loses a bot. Its `sensor` socket has nothing to go in it.

## The bot tier

- **A *bot* is a tier of its own, accepted by the hangar and by the factories, and by nothing
  else** (launch holoscreen spec Decision 2). `bot` is required on every item, because
  a default of false would let an author who forgot it leave a new bot
  in the main hold, where no launch could find it. `Content/ItemAcceptance` is the one question the
  engine, the order planner and the save's drift check all ask, over `BotAcceptance`:
  a bot is accepted by a **hangar** (a storage some facility names as its `Hangar`) and by the buffer of
  a facility whose *type* builds bots (`JobRecipe.MadeIn`), and the main hold refuses it; a hangar
  accepts bots **and nothing else**, because it is a crew room and not overflow storage. A vessel
  with no bot and no hangar accepts everything everywhere. A bot's order goes to the hangar: one that names storage, or no place, means it, and one
  that names anywhere else is refused (`OrderPlanner.ToHangarOnly`). An
  order that sends anything else into a hangar is refused in the item's words, never at the belt head, and a save holding one is drift. **A bot the hangar
  has no place left for is refused at the order too** (Ruling F-1; `OrderPlanner.NoHangarPlace`):
  `IOrderWorld.HangarPlacesLeft` counts the roster's bots in the hangar, away and at a factory, the new ones on their way in, and the designs unfinished jobs still have to
  build. A bot away or being refitted keeps its place, so no launch and no refit makes one, and one bot too many would be made and then freeze the
  hangar line at its head for good. A return deposits past any order, so the expedition's split return
  (the Gotchas) leans on `StorageMath.Fits` alone.
- **An *objective* is not an order.** The GDD uses *objective* for story objectives; the player's demand
  is an order (`OrderBook`).
