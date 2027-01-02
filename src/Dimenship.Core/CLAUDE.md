# Dimenship.Core — the kernel

Loaded when working in `src/Dimenship.Core/` (and, by import, `tests/Dimenship.Core.Tests/`). The loader's rules for the JSON format are in `dimenship/content/CLAUDE.md`; read it before changing `Content/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

## Namespaces

| Namespace | What lives there |
| :--- | :--- |
| `Content/` | The catalog and scenarios: `ContentCatalog`, `Scenario`, `Archetypes`, the JSON loader (`JsonContentSource`, which reads every field and refuses every fault through a `ContentFields`, one a file) and its file-system seam (`IContentFileSystem`), and where an item may be stored: `ItemAcceptance`. `StoryLock` is the one question of whether the story has opened a thing: `ClosedBy` answers the flag a site, a computer's scan, a purpose, a fitting or a program still waits for, or null, so the kernel and a screen cannot each decide it. An amount in its item's own unit is `ItemQuantity`'s and an authored cell of the graph `NodePlacement`'s. Neither this nor `Programs/` names anything of `Presentation/` (`ContentAndPrograms_NameNothingInPresentation`). |
| `Trips/` | A trip flown whole: `FieldRun` (what everybody reads), `FieldTrip` (the ticks), `FieldTrace` (why), `Flight` and `Steering`, the fight (`Gunnery`, `BotDamage`), the report's lines (`RunNote`) and `SiteWork` (*Expeditions*, below). A trip reads the rulebook and **the rulebook never reads a trip** (`TheRulebook_NamesNothingOfATrip`): what a field is and is grown by (`FieldRules`, `SwarmRules`, `SeededSequence`), and any limit content is refused by, is `Content/`'s. |
| `Simulation/` | `SimulationEngine`, `WorldSnapshot`, `Ids`, `Quantities`, `Units`, `SimEvent`. The engine is one partial class across files by concern: `SimulationEngine.cs` (state, `Advance`, `Tick`, the forwards to its collaborators) and `.Commands`, `.Orders`, `.Rooms`, `.Hauls`, `.Production`, `.Transport`, `.Power`, `.Space`, `.Expeditions`, `.Bots`, `.Cores`, `.Scan` and `.Programs` (the commands that write the player's). A new member goes in the file of its concern; `Tick` stays the one place the phase order is written. Beside it are internal, stateless collaborators, each built over the catalog and the state and **never handed the engine**, so none can read its per-tick scratch: `Resolver` (archetypes, rates, queues, a mission's run), `StorageMath` (stock, free stock, room, the writes; a write to a storage the vessel lacks throws), `SnapshotBuilder` (given the tick's deltas as an argument) and `EngineOrderWorld` (the order planner's `IOrderWorld`), which `Collaborators.Over` builds in the tests with no engine. `CoreUse`, another, sums what is in use on the computer (*The computer*). Six more serve the programs: `RoomCall` (what a room's program comes to, changing nothing), `RoomWaits` (why a room is not working), `RoomHelp` (whether anybody will bring what it lacks, and who), `Bookings` (the one hand-out of storage from the top of the ranking down), `Needs` (what is still to be made of an item, and who asks) and `RoomFit` (how many batches fit). |
| `Production/` | `SchematicDefinition`, `SchematicCatalog`, `TaskInstance` and what a task does (`TaskAction`: `Produce`, `Assemble`, `Refit`, `Transfer`), `JobRecipe` and `RunShape`. |
| `Programs/` | The one language every facility's and every bot's program is written in. The rules are in `docs/superpowers/specs/2026-12-18-facility-programs-design.md`, `2026-12-21-named-rules-design.md` (what a cycle is, what overwrites what, `exit`), `2026-12-20-mining-bot-programs-design.md` and `2026-12-21-target-picker-design.md`. A `FacilityProgram` is `For` a `ProgramFor` (a facility type, or the purpose of a bot's tool) and holds named `ProgramRule`s, each a tree of steps, and that tree is the only form of a program there is. **It runs once a cycle like statements** (`RuleRunner.Run`): every rule in order, each action handed to the `IProgramCycle` as it is reached, so a later action overwrites an earlier one and a question reads what the actions above left. The runner names no program id. Each of these is decided in one place: what is wrong with a tree or a name, and every limit, in `ProgramCheck`, for the loader, the save, the commands and the editor alike; a step's address in `ProgramPath` (nothing else takes a path's text apart); the player's text in `RuleText`; what a comparison means in `RuleRunner.Compares`; a copy's name in `ProgramNames`; which thing a target's stages choose in `TargetPicker.Pick`, a pure function. A list left empty (`ProgramFault.IsEmptyList`) is unfinished and not wrong, which the editor draws in the warning colour. The JSON form is in the content notes. |
| `Orders/` | The order planner (*Orders and rooms*, below): `OrderPlanner.Plan` (pure) over `IOrderWorld`, the `OrderRequest` / `OrderPlan` records, and `RecipeWords`, which words a recipe (`Basic Metals from Matter Mix`) for the planner's refusals, the engine's placing refusals and the shell alike. |
| `State/` | `WorldState` and its ledgers, `VesselState`, `ScenarioSeeder`, `State/Orders.cs` (`OrderBook`, `Order`, `Batch`) and `State/Save/` (the save DTOs and `WorldSave`). `WorldState.StoryLocks` and `StoryFlags` are the story's two facts the kernel keeps (*Expeditions* has the rules). `WorldState.Bots` is the roster of the vessel's bots (*Bots*, below). |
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
- **A room** is a built, commandable factory or reactor (`FacilityArchetype.IsRoom`). `next queued work` is its first ordered job (`RoomList.Of`) and never skips one. A haul is forgotten when it lands, never retired, and writes no event.
- **What a wait means is one row of `RoomWaitTable`.** A new `RoomWait` is appended, and needs a row there and one in the shell model's `StageIcons`; a named test fails without either.
- **`RoomWaits` is the one place a wait is worked out**, and `SimulationEngine.Read` the one that writes it (wait spec, Decisions 1 to 3). It is a reading: no room calls, waits or hauls by it. It is saved, because what a room last said cannot always be worked out from the state (Decision 5).
- **Whether help is coming is `RoomHelp`'s alone** (wait spec, Decision 6; its doc comment lists what counts). A room that is stuck itself is no help, nor is an empty one whose program comes to nothing, whatever lines it has, nor one that waits for what only rooms waiting on it would make (#114). A plan asks by what each program would do with the order's lack added (`WouldBeMade`), and a reactor with nothing to load says what it needs. A new kind is a `HelpKind`, a line in `RoomHelp.Of` and a line in `WaitText`.
- **Hold, cancel and eject** (Decisions 2, 5 and 9). A hold loses nothing. A cancel scraps only a factory's run in hand, and only where the content has Scrap (`ScrapRun`). What is set aside is derived from calls and bookings, so cutting a call or ending a task frees it. A held order books nothing. A refit whose bot has left the hangar for it can be neither held nor cancelled (*Bots*). `EjectStock` takes any item but what a call or a delivery has taken; booked stock may go, and is then lacked.
- **Deliveries** (Decision 7) are decided right after their order's rooms have called, at most one an order a tick. An order to a storage no line will ever reach is refused at placing (`RequireDeliverable`). `Delivered` counts arrivals, and cargo already aboard at a hold or cancel still arrives and counts.
- **The save refuses, by path, whatever play could not have left** (`WorldSave.Restore.cs`, `WorldSave.Checks.cs`). A new field on a job, batch, haul or wait needs its check there.
- **The tests' witnesses work by their own sums**: `Orders/MaterialLedger` weighs all material every tick; `Orders/RoomWitness` holds
  the rooms' waits and batches to `Orders/RoomSums`, which never asks `Bookings`, `Needs`, `RoomCall` or `RoomList`; `Orders/BotWitness` says who every bot is and where by watching the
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
  be fitted, and `BotReading.Lack` says why a bot that may be built can do no work. Which size of frame a fitting goes on is `FrameDefinition.Takes` and
  nowhere else (`2027-01-02-frame-sizes-design.md`). What a bot is for is its tool's purpose, never its frame.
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
- **Repair is a refit and nothing more** (Decision 7): a `BotOrder.Refit` to the bot's build with every broken socket made whole (`BotBuilds.Repaired`). The same fitting put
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
  Material that goes home as the tick ends gives no place in it (`IsInRoom`, `staying`), or a batch with nothing to run would hold up the rest.
  The first is the one that asked earliest, then the one declared first, and nobody passes it. Only `MayStart` lets a batch begin, and only its first run is asked about.
- **One room may always work.** With none at work the first in line starts whatever is in use, and the computer reads over 100%. Do not make this a
  refusal: a long program or an open simulation could then stop all production.
- **A source no one commands never waits** and always counts as working: the way back from any loss depends on it.
- **A simulation is one fact, `ComputerInstance.SimulationOpen`** (Decision 6), set by `OpenSimulation` and `CloseSimulation`. Which trip and which crew is the shell's.
  Opening one is refused while its micro-cores are not free; it stands in no line and takes no game time.
- **The computer's draw is standing draw**, read as the tick begins and paid beside the sinks', so it is never refused and does not depend on which room starts first.
  A list of who draws takes `ComputerReading.PowerDrawLastTick`, what the tick charged; `PowerDraw` is what the next one will.
- **A scan uses only what nobody else needs** (`docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md`, Decision 3;
  `SimulationEngine.Scan.cs`). It works on a tick only while its share fits in what the facilities, their programs and an open simulation leave
  (`ComputerReading.Spare`), and stands still otherwise, keeping what it has done. Whether a room may start and what `Free` says leave it out, and
  `InUse` and the draw have it in: compare a need with `Free` or `Spare`, never with `Capacity - InUse`, or a scan holds up a factory.
- **A scan works on the reading the tick took as it began**, the one its draw was paid by, right after the standing draws and before the
  expeditions. It cannot be stopped and always finds `ContentCatalog.SiteToFind`, by no random number. `ComputerInstance.Found` is the last
  find: the next one replaces it, and nothing clears it.
- **What a location is worth is `SiteLocation.Of`'s alone** (Decisions 6 and 8): `Good`, `Taken`, `Used` or `Obsolete`, read off the mission ledger
  and the clock each time and never saved. A trip to the site, not called back, that left on the tick of the find or after has taken it, whatever its
  time; so a launch called back gives it back, and the end of a trip that left before the find uses nothing. `WorldSnapshot.Location` carries it,
  `SiteLocation.Refusal` words the launch's refusal for every screen, and `LocationObsolete` is told once, on the tick an untaken one runs out.
- **What a room waits for is `RoomState.ForCores`**, which says whether another is before it: enough may be free and the room still have to wait.
- `Orders/CoreWitness` holds random play to all of this by its own sum. It must never ask `CoreUse`.

## Projections

`Presentation/` holds projections of a snapshot, made and thrown away by the shell. Each type's doc comment has its rules, and the record above their exact cases.

**The shell never works out again what the kernel already says.** A projection words or filters a kernel reading (`RoomState.Help`, `OrderReading`, `RoomWaitTable`); one that worked it out from the snapshot named rooms the kernel knew to be no help.

- `DrawnGraph` (with `BaseGraphLayout` and `BaseGraphNodes`, in grid cells, not pixels) says which lines and clamps are drawn beside unready slots.
- `ConstructionProgress` is one unbuilt slot's phase, read from the newest order for it. It is not a ladder that only climbs: a hold, a release or an ejected unit takes it back.
- `ConstructionOrder` and `BotOrder` make the `OrderRequest`s behind BUILD, and a new bot or a refit. `BotOrder` sends every bot to the first dock's hangar, built or not, and names a refit by its bot (`RefitTitle`): its goal is a unit of the frame, as a new bot's is, so whoever words it by the goal says a bot was made that was not.
- `RunNoteText` words a line of a trip's report, which `RunNote` only states.
- `BotLackText` is why a bot cannot do its work, for every screen, a trip's report and the launch that is refused for it.
- `BuildQuote` is what a construction plan costs, and `BuildVerdict` the one line of it an unbuilt card shows. `Notes` never move the verdict.
- `ExecutorCondition` is how a facility stands. Its `Tone` is what it asks of the player and the only thing the shell colours by: the steps a healthy room goes through on every batch are `Routine`.
- `WaitText` is a wait in the player's words, and `WaitSubject` what the words are about, both chosen by the same branch. A room's card and its inspector read the one sentence. `WayOut` is the line for a factory stopped at a part nobody makes, and null for any other wait; it speaks of queueing only where the program takes queued work.
- `RoomReport` and `OrderList` are a room's and the orders' readings. `RoomReport.Queue` is a facility's tasks in the order they get material, its program's among its orders, off `WorldSnapshot.Lacked`; `OrderList` holds the player's orders only. An order reads `DELIVERING` only while the kernel says so (`OrderReading.Delivering`), and `CancelCost` words what a cancel would lose.
- `HangarBots` is who is in a hangar, who with a tool for a purpose is free to fly, in roster order, and how many places are taken (`Count`); `CrewNames` is a trip's bots by bay, for
  every view that says who did what (`RunNoteText.Of` takes it), and `BotNames` what one bot is called, on the roster or lost.
- `PadMissions` and `PadCargo` are a pad's current mission and its UNLOAD, written once so that no two views filter them differently.
- `StockLocations` and `HeldStock` say where an item is and who has set it aside, a task that booked it included (`WorldSnapshot.Booked`). What is free is `ItemStock.Free` everywhere.
- `SpacePreparation` is one slot's space. Its `Owed` is already net of what orders still send, so a covered space offers nothing.

## Determinism contract

- `SimulationEngine` holds **no wall-clock reference and constructs no random source**. All time
  enters through `Advance(long ticks)`; randomness comes from `WorldState.Random`'s per-domain
  streams. `RngDomain` is append-only: one inserted in the middle re-points every existing save. A shorter saved array
  is extended rather than rejected.
- Pause, speed multiplier and catch-up live in `SimulationDriver` (the Godot layer), deliberately
  outside the reproducible path.
- **Declaration order is the determinism contract.** Content order, executor order, item order — a
  helper that reorders anything is hiding a bug. `WorldBuilder` in the tests preserves it for this
  reason.
- **What stands is charged before anything moves**: the sinks, the computer at what is in use as the tick begins, then every built facility and line. The
  computer's scan then does its tick of work, before the first phase below.
- **A tick advances expeditions, then the rooms' calls, then transport, then the enrolling of bots, then commissioning, then
  production (a room on its program takes its own step there), then sending home, in that
  order.** A landing comes first for the reason a belt unloads before it advances: what it puts down can leave by a line
  the same tick (`ReturnedCargo_IsPickedUpByAnOutboundLine_TheTickItLands`). Commissioning first fits the spaces being
  prepared, which lays a ready slot's lines (`FitSpaces`), then takes exactly one whole construction unit out of the buffer
  of each unbuilt facility whose space is ready, and sets `Built`. So a unit a line delivers this tick commissions this
  tick, and the facility makes nothing until the next.
- **A transport line is a conveyor that holds cargo** (`docs/superpowers/specs/2026-09-04-conveyor-belt-design.md`;
  `SimulationEngine.Transport.cs`). Its `Belt` has exactly `LengthTicks` slots, index `0` at the destination end, and its tick
  is **unload, then advance, then load**. Capacity is `ThroughputPerTick × LengthTicks` and is never authored. The other
  direction of a two-way link is a separate `TransportInstance`, and no code path lets one stop the other.
- **A line books room at its destination when it loads, and loads only what will land**
  (`docs/superpowers/specs/2026-12-16-co-input-room-design.md`, Decision 1). Cargo aboard counts against that room from
  the tick it is loaded. The line loads the transfer in hand, or else the first in queue order that has room
  (`StorageMath.RoomForHaul`), and nothing if none has: there is no fallback load. So material that will not fit **waits
  at its source**, and a belt frozen by its head is a defensive path play never reaches. A room's haul loads from what
  is present; a standing haul (purpose `None`) only from free stock.
- **Blocked means cargo a line cannot put down, and nothing else** (conveyor spec, Decision 11). Only a frozen belt sets a
  `BlockReason`, and the transport `Postpone` deliberately does not touch the line. An empty belt whose queued work could not
  be picked up is `ExecutorStatus.NothingToCarry`, which is no fault: the transfer says why on its own row, its source's
  reason when nothing is there to take and `DestinationFull` when there is.
- **A transfer's progress counts deliveries** (`MovedQuantity`), and pickup is counted apart (`LoadedQuantity`). `Current`
  clears once a transfer is entirely aboard, so the belt is never parked between two hauls. Cargo already travelling always
  arrives.
- **A room keeps its own room.** A room calls only what `RunShape.Load` allows and fits beside its stock, its cargo
  aboard and one run's output (`RoomFit.MostThatFit`), so a run never waits for room to put its output
  down, and no room is kept back for anyone. A facility that is not a
  room (a passive source on its standing order) starts a run only when the output fits with the
  run's inputs withdrawn and every cargo bound there landed (`StorageMath.RunFits`).
- **`Built` gates an executor everywhere.** An unbuilt facility or transport line draws no standing
  power, is stepped by nothing, and is never offered by the order planner (a room no built line
  reaches is not a room it may choose). Its local storage still accepts a delivery, because holding back the room commissioning
  needs would be exactly what stops it from ever completing.
- **`Commandable` gates scheduling the same way.** A passive source (`commandable: false`, the
  Emergency Dust Collector, `hydrogen_extractor`) is never a room and never chosen by the planner; it runs the standing
  order the seeder gives it from its configured schematic, no program may target it, and an item it makes is never a
  job (`IOrderWorld.IsMadePassively`). This is a GDD rule.
- Declaration order of `PostponeReason` is root-cause priority (see `PostponeReasons.RootCause` in
  `Simulation/Ids.cs`). A new reason is placed where its priority is, and never merely appended: a save holds a reason by its name.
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
- Every DTO field is **nullable**, so a missing field is a reported error rather than a silent default.
  `SaveJsonContext` refuses a field no DTO has, for all of them at once. Restore reads every field through `SaveFields`, never
  through `??`, except a utilization window's `held`, appended after its version without a bump (absent loads as zeros).
  `EveryFieldTheSaveWrites_IsReportedWhenMissing_UnlessTheStateHoldsItAsOptional` walks a written save and removes each
  field in turn, so a new field read through a default fails it by name. Enums are read by exact declared name;
  `Enum.Parse` would throw out of the loader, and `TryParse` alone accepts `"42"`. A field the state itself holds as
  optional is not read through `SaveFields`: absent is its value.
- **Sets are written sorted** and ordered collections as arrays, so two saves of one world are
  byte-identical and a diff between saves means something.
- **Saves are version 22 (`WorldSave.CurrentVersion`). Every older one is refused, and nothing upgrades one** (the
  owner, 2026-12-16): `This save is version {n}. This build plays by new production rules and reads version 22 only.` A
  newer one is refused too, in words of its own, rather than half-read. There is no upgrader and no seam for one, since
  no released build wrote a player save and the demo's checkpoints are re-recorded by `tools/Dimenship.DemoCheckpoints`.
  What versions 5 to 19 each changed is in `docs/reviews/2026-12-28-kernel-notes-save-format-history.md`, a record of
  its day; version 20 is the micro-cores spec's, Decision 10, version 21 the scan's (`2026-12-29-computer-scans-for-sites-design.md`, Decision 12), and version 22 the
  finds' (`2026-12-29-fighter-programs-worth-writing-design.md`, Decision 20).
- **A save is refused, by path, for whatever play could not have left** (`WorldSave.Restore.cs`, `WorldSave.Checks.cs`; each
  check's comment has its cases). Every fault is listed and none is mended, clamped or dropped, because a world loaded with a
  guess in it is one nobody can trust. A new field needs its check there. The ones most easily broken from elsewhere:
  - **Orders**: the rank is exactly the unfinished orders once each and an order has at most one job (the orders' `Restore`),
    every batch and haul is for a job or an order that is there (`CheckBatches`, `CheckOwnedWork`), and a job's room can run it
    (`CheckOrders`, `CheckProgramBatches`). A facility's `programTasks` are its `Standing`, each of some batches and one a recipe.
  - **Runs**: a run is in hand while `runLots` is above 0. One above today's full run is accepted, since a machine changed in
    content finishes its run.
  - **Bots**: the roster, the hangars' stock, the trips and the refits agree (`CheckRoster`, `CheckHomebound`, `CheckRefits`), a
    build is one its frame takes (`CheckBuild`), and no broken part is on order (`CheckMadeWhole`).
  - **Missions**: programs, bays, builds and names are one a bot (`CheckMissions`, `CheckBuildsFlown`, `CheckNames`), a `fieldSeed`
    is there at a field and nowhere else, and a `Lost` trip lost somebody at a site with a swarm (`CheckLost`).
  - **The computer**: a batch's `askedAtTick` is there only before its first run, on a vessel with a computer, and from 0 to the save's
    tick (`CheckLine`). A scan's work is not below 0 and there is a site for it to find, and a location is at a site with a scan, found from 0 to the
    save's tick (`CheckScan`). More work done than a scan takes today is accepted, since that length is content: it ends on its next tick of work.
  - **Spaces**: no space is fitted past its price, ready short of it or built while not ready (`CheckSpaces`).
- **What content may change under a campaign, and what it may not.** Kept as saved and never compared with today's content, so
  that a retune refuses no campaign: the prices of a vessel's `preparation`, the letters of a bot's name (held to their form
  alone), and who a lost trip lost. Reported as drift: an id the catalog no longer has, **listing every reference**; a storage,
  facility or route the scenario has and the save lacks, never added in silence; a dock's `hangar`, a slot's `supplyLine` or
  bare start, or a `storyLocks` that is not the scenario's; a `computer` where the scenario has none, or none where it has one, though not
  which model it is, since an upgrade changes that; and a recorded story flag nothing waits for, at
  `storyFlags` by the flag and not by an index.
- **Do not declare state ahead of the system that uses it** (#108). Such a field is carried through the seeder, the save and the
  tests for nothing, and the version moves anyway when the real one arrives.
- Every load resumes paused. How fast time runs is the shell's driver's and is not in the state; `AutoPauseOnCriticalAlert` is saved, because it is a
  preference the player set.

## Gotchas

- **Recipes that go round in a loop are a job like any other**, since no part is planned; `Bookings.Walk` places each task once, so
  the walk ends (`RecipesThatGoRoundInALoop_EndTheWalk`).
- **No plan chooses a source for metal.** Matter Mix or void dust is the reactor's program's choice, each time it
  is empty, by what storage holds (reactor spec, Decision 3). The exception is a stock order for metal, whose one job keeps
  the recipe it was placed with, which MAKE HERE always names (`OrderRequest.Recipe`). A room is the player's choice per recipe
  (`OrderRequest.Rooms`). `OrderPlanner`'s comment says which recipe and which room it takes when neither is named.
- **A recipe a plan may never choose is `byRequestOnly`** (room programs spec, Decision 9). The order
  planner leaves it out, so no plan makes Basic Metals from Scrap behind the player's back; the player
  asks for it by name (`OrderRequest.Recipe`). Shipped, `recycle_scrap` is the one. It is not the refit
  spec's forbidden recycle schematic (below): it reverses no build, it turns one raw material into another.
- **Every input comes through the hold** (room programs spec, Decision 8): a bulkhead is one factory run
  of 800 kg of Basic Metals and four Components, and every shipped item a schematic consumes is stored. A bot goes to the hangar; a factory with no
  line to it is not a room for a new bot, and one without a line each way is not a room for a refit.
- **A room's haul rides the fastest built line** between its two storages, the first declared of equals
  (`EngineOrderWorld.FastestLine`, `RoomTests.ACall_RidesTheFastestBuiltLine_AndTheFirstDeclaredOfEquals`).
  By declaration order alone, a construction unit goes down the slower of the two lines that feed Factory Beta's buffer.
- `EnergyState.CapHits` and `StarvedTicks` are independent; reading either alone will mislead.
- **An order's place in `Ranked` is the one ranking**, and `HoldOrder` / `ReleaseOrder` / `CancelOrder`
  (above) the one hold and cancel. A job never moves and a goal never changes: a different goal is a cancel
  and a new order. There is no priority, per-task hold, claim or command that queues a task by hand, and a
  scenario authors no tasks.
- **A facility that is not a room holds at most its one standing order** (`StepProducer`, and the save's `CheckQueue`): one task
  of its `Configured` schematic, `Produce(configured, null)`, which the seeder gives a built passive source; it is never
  finished, never chosen among, and never changed over. The kernel's mechanics tests (runs, power, buffers, telemetry) stand
  on that standing order or on a room. A room holds no queue at all.
- **Power on a starved tick goes by task id, not facility order**, and to runs already in progress before any facility steps
  (`GrantPowerToRunsInProgress`). Do not restructure this into D3's literal select-all / grant / advance-all passes: that
  reorders the journal and moves deposits relative to selection, so a tick with enough power stops being identical.
- **A space is prepared by an ordinary order, and the kernel refuses a surplus at the order** (`SimulationEngine.Space.cs`;
  `docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md`, Decisions 2, 4 and 5). `PrepareSpace` fixes a bare slot's
  price and builds its supply line, and moves nothing; the bulkheads are an order delivering into the slot's buffer, and
  `FitSpaces` takes them up to the price. Nothing else there consumes one, so a surplus would sit in the buffer and stop the
  slot's construction unit from arriving: `RefuseSurplus` refuses it at `PlaceOrder`, never at the belt head, by what
  `StorageMath.Owed` says is still owed. **Nor is an unbuilt slot sent a construction unit it does not need** (the owner,
  2026-12-17; `RefuseSurplusUnits`, `StorageMath.UnitsOwed`): one of its own kind, in every space state until it is built, and
  none of another's. A built facility's buffer is never checked.
- **Anything outside the kernel changes the world through `SimulationEngine.Execute(Command)`**
  (C0; `docs/superpowers/specs/2026-10-09-kernel-command-surface-design.md`). The shell goes
  through `SimulationDriver.Execute` / `ShellActions.Execute`, and the harness and future
  controllers call it directly. The engine's command methods are internal, and only the kernel suite calls them directly.
  - An `ArgumentException` becomes `CommandRefused`; any other exception is a fault. That is honest
    only because **every command validates before it mutates**. A new command must keep that split, or a
    refusal will report "nothing happened" over a half-applied change.
  - **An accepted command leaves a fresh snapshot** (R7), **with every room read as it then is**, so a cancel while paused
    does not leave a room reading WORKING beside no jobs until the next tick. A command method ends with `AfterCommand`. The
    re-read changes readings and never a time share, and what a room reads while paused is what the next tick leaves it
    (`ReadRooms` has the cases). A refusal keeps the snapshot it had, reference and all.
  - Commands are inputs, like `Advance`: never logged in state, never saved.
- **The planner's supply is the main hold and nothing else**, and only its *free* stock: present less
  what unloaded calls and deliveries have set aside and what tasks have booked (`IOrderWorld.Unbooked`). Facility buffers, Launch Pad
  holds, belt cargo and the output of jobs are not supply, even when bound for the hold. Two orders placed
  back to back each make their own. Sequencing orders and avoiding
  over-production is the player's optimization, by the project owner's decision. **A delivery to a slot alone takes booked
  stock** (`DeliveryToSend` says why); no shipped recipe takes what a slot is sent. Do
  not reintroduce netting into the planner; see `docs/reviews/2026-10-09-scheduling-baseline.md`.
- A facility's `UtilizationWindow` is filled once per tick, after its step, through `UtilizationWindow.CategoryOf` and nowhere
  else: by its `RoomWait` for a room on its program, by its status and `BlockReason` for any other. Its categories sum to
  `Measured` exactly, and `Measured` is the divisor, not `WindowTicks`. A new `PostponeReason` must be placed in `CategoryOf`,
  or the tick that first reports it throws. `WorkedPermille` is the same window a bucket at a time, oldest first, and the snapshot carries it as `ExecutorState.Worked` for a card's chart.
- The `TaskRegistry` retires finished tasks into a bounded window (512), as does the journal. Do not
  make either unbounded.

## Expeditions

The rules and their reasons are in `docs/superpowers/specs/2026-12-11-publisher-demo-design.md` (Decision 13, the lifecycle),
`2026-12-13-launch-holoscreen-design.md` ("the holoscreen spec"), `2026-12-20-mining-bot-programs-design.md`,
`2026-12-23-seeded-rock-field-design.md` ("the field spec"), `2026-12-27-trip-simulation-and-analysis-design.md` ("the trip
spec") and the drone swarm spec (*Bots*). `SimulationEngine.Expeditions.cs` launches and lands; `Trips/FieldRun.cs` and
the `Trips/FieldTrip` files fly the trip.

**The launch and the landing**

- **A launch names the bots that fly, and is instant** (`LaunchExpedition(Dock, Site, Bots, Bays = null)`; bots spec, Decision
  4; holoscreen spec, Decision 7): one id a bay, none at a site that takes no bot. It takes one **free** whole unit of each
  bot's frame from the pad's **hangar** and records a `Mission`. What flies is a craft launched from the pad; the Dimenship
  never moves, so the other pad can launch while it is away.
- **Every check is made before anything is written** (`RequireLaunchable`, then `RequirePrograms` and `RequireBays`),
  **in the order the refusals should be told**: a closed site before one with no good location, both before a busy pad, and the size of the crew before the
  bots and the stock, or a player is sent to find bots no pad could carry. The yield has to fit the pad's hold at the
  launch.
- **A dock names its hangar** (`FacilityInstance.Hangar`, from the scenario's `hangar` beside `localStorage`). It is saved,
  because the engine is built from `(catalog, state)` alone.
- **The lifecycle is `Preparing`, `Outbound`, `Working`, `Inbound`, `Unloading`, `Delivered`**, with `Lost` in place of the last
  for a trip that lost its crew, and `Cancelled` for one called back. `AdvanceExpeditions` steps a mission one timed phase a
  tick at most. Ask `MissionPhases` what a phase means (`IsUnderWay`, `HasArrived`, `IsHome`), and never list phases again. No event
  is emitted per phase change, because the snapshot carries the phase on every tick.
- **`Mission.ArrivesAtTick` is the tick the current timed phase ends**, whatever its name says, and once docked the tick
  the craft came home. The snapshot reads it as `MissionState.PhaseEndsAtTick` in the four timed phases and as
  `DockedAtTick` from the docking on.
- **`CancelExpedition` works only while `Preparing`**, the one phase in which nothing has left the pad. The whole crew goes back
  to the hangar and always fits, since its room is kept from the launch on.
- **A return splits, and each part lands whole or not at all at its own destination**: the bots in the pad's hangar
  (`ReturnedBots`), because a pad's hold accepts no bot, and the yield in the pad's hold (`Resolver.YieldsOf`). **Both or neither**:
  one that does not fit reads `Unloading`, deposits nothing and is tried again each tick. **Each part's room is reserved at its
  own destination from the launch on** (`StorageMath.ReturningVolume`), so play never waits there, and a feed into the pad
  waits at its source instead. `Unload`'s comment says why the landing itself counts no reservation.
- **Every mission is kept**; views show the ones under way plus the last finished per pad. The filter is the shell's, so the
  ledger is never trimmed.

**The story's locks**

- **A site the story has not reached is closed, and the kernel says so** (holoscreen spec, step C). `StoryLock.ClosedBy` is the
  one question, for the launch and for every screen. `WorldState.StoryLocks` is **copied from the scenario when the world is
  seeded**, as a dock's hangar is, and saved. `WorldState.StoryFlags` is the world's one record of which beats happened;
  `ProgressLedger.Flags` is for one-shot tutorial marks only, and nothing story-shaped belongs there. A flag gets in only by the
  command `RecordStoryFlag`, which refuses one nothing waits for (`StoryLock.IsWaitedFor`: a site's `unlock` or a computer's scan's), or the next load would refuse the save. The kernel
  never decides when a story beat happens.
- **What bots are for and made of may wait for the story too** (drone swarm spec, Decision 20): a purpose and a fitting that is no
  tool name a flag as a site does, a tool is closed with its purpose and a program with the purpose it is for. A plan for a bot
  or a refit that names a closed fitting is refused (`EngineOrderWorld.FaultOf`), and so is every command about a closed
  purpose's programs (`RequireOpen`). The snapshot's `Programs` and `NewBotPrograms` leave them out, so a screen that lists
  either has nothing to remember. The save holds them all.
- **Some of a fighter's words and tactics are found** (`Programs/ProgramFinds.cs`; `2026-12-29-fighter-programs-worth-writing-design.md`, Decision 20).
  What a program needs is worked out from it by `ProgramFinds.UsedBy` and written nowhere, and what the vessel has is `WorldState.Finds`, each with the
  trip that brought it. The docking adds them, from a trip that is not lost and landed scrap, and logs nothing. **Only a scenario with story locks has
  any**: in every other all are open and none is recorded. `WorldSnapshot.Finds` is what may be used, so no screen asks for the locks too. A program that
  uses one not found is left out of the snapshot and refused by every command, and a save holding one written by the player is refused by path.
- **Scans find the sites that can be found in turn, in file order** (`SiteLocation.Next`), and a site with `scan.after` can be found, or launched at,
  once the vessel has learned anything from the drones of the site it names (`SiteLocation.IsFindable`).

**The trip to a rock field**

- **It is worked out whole at the launch, derived and never saved** (`FieldRun.Of`), a pure function of the site's rules, the
  seed, the room the launch kept, the crew and the catalog. **The seed is the mission's** (`Mission.FieldSeed`, one draw of
  `RngDomain.Mission`), drawn after every check has passed, so a refused launch takes no number; nothing else about a trip is
  random. The save holds the seed and not the field, so **changing the generator (`FieldRules.Grow`), the order of its draws or
  the Rift's numbers changes trips already under way**.
- **Everybody reads the one run**: `Resolver.RunOf` keeps it per mission, `SiteWork.Of` says how long any site's work is and what
  lands, `SiteWork.MostYields` what a launch keeps room for, `MissionProgress` the kilograms so far, and the run itself where
  everything is at any milli-tick (`Place`, `Carried`, `Left`, `LandedAt`). A screen that kept sums of its own would one day
  show a load the kernel does not have.
- **The crew's programs fly it** (field spec, Decisions 5 to 7, which replace the mining spec's Decision 3;
  `FieldTrip`'s comment is the order of a tick). A bot with nothing in hand runs its program once, in bay order. **A
  target is kept until its rock is gone or a return drops it**, so a target line reached while one is held changes
  nothing. Bots share a rock and never wait for one another. The craft recalls its bots for good once what is landed and
  carried fills the hold, nothing is left, or the work limit comes. The trip ends when they are home, so it can run past
  the limit.
- **A mission keeps its crew as it left**: `Mission.Crew` (a copy of the program each bot keeps, since a launch names
  none), `Builds`, and `Bays`, the bay each bot flew from, going up, within `SiteWork.MostBots`. A bot left alone in bay
  2 flies from bay 2. `Mission.Names` alone follows a rename until the craft docks, since a lost bot is told of by the
  last name it had.
- **The snapshot withholds a field trip's `Work` and `Run` until the craft arrives** (`MissionPhases.HasArrived`; field spec,
  Decision 9), and for good on a trip called back, or a launch could be cancelled and drawn again until a rich field came.
  `FieldSeed` is there from the launch for the background alone, and no surface may grow a field from it. A timed site's work is
  content and never withheld.
- **A line of the report about a moment keeps its tick** (`RunNote.At`; trip spec, Decision 14), and `RunNoteText.Of`, which words the
  line, never reads it. A wait's ticks from it are all standing ones, which a replay's lanes lean on.
- **Why a bot was told what it was told is written by the branches of `FieldTrip.Decide` and by nothing else**
  (`FieldTrace`; trip spec, Decision 16): nothing reads a program and a finished run to work a cause out, or a
  replay would one day name a rule that did not act. A trace's `Run` equals `FieldRun.Of`'s, by test, and it is on no run,
  snapshot or save.
- **What a site is for is `StratumDefinition.Brings` and never `Yields`**: a site of a swarm and no rocks names an item and yields 0
  of it. What a bot lacks is asked of the field: a screen asks `BotReading.Lack(site)`, or `BotReading.LackAtItsWork` with no site
  chosen, and never `Lack(atField: true)`, which would keep at home a bot the kernel sends out.
- `StratumDefinition.EnergyCost` and `HazardPermille` are **unread on purpose**: a hazard would be a roll during the trip, which a
  mission settled at its launch forbids, and the energy model has no stored energy to spend.

**A field with a swarm**

- **Every flight there is steered** (`FieldRules.Swarm`, `FieldTrip.Swarm.cs`; drone swarm spec, Decisions 1 and 9 to 12, and
  `docs/superpowers/plans/2026-12-28-second-crew.md`). A flier that steers is `Steering`'s alone, and `Flight` stays the way a
  rest-to-rest flight is flown. A target that flies is left half of the correction (`Steering.Meant`), or two that circle each
  other shake. **Every step of a tick is worked out from where all were as it began, and only then are any
  moved**, or the one declared later has a tick's advantage. The drones are the seed's by a sequence of their own, whose order of
  draws is part of the save format, and no rock moves for there being any. A steered flight cannot be worked out from its ends:
  ask `Place` and `DronePlace`. Which way a flier is pushed is read off its path (`FieldRun.BotThrust`, `DroneThrust`) and kept
  nowhere. A mining run is flown as it was.
- **An engaged flier (`LegKind.Engage`) is asked its program every tick**, and so is a drone with nobody to fight, which circles its
  ship as far out as it was grown (`LegKind.Patrol`), and a bot that retreats (`LegKind.Retreat`), since its program may call that off. Any other
  flight is flown to its end.
- **A tactic is read off this tick's run and kept nowhere** (`2026-12-29-fighter-programs-worth-writing-design.md`, "the fighter programs spec",
  Decisions 15 to 18): the last one reached is flown, none is `Maneuver.HeadOn`, and only an enemy is flown at by one. What was flown is
  `BotLeg.Flown`, so a change of it is a new leg of the same fight. It decides nothing of a shot.
- **The number on a tactic is a percent of the weapon's best range** (Decision 11; `SetTactics.RangePercent`, `BotLeg.RangePercent`), null where the line says
  none, and a change of it alone is a new leg too. The range flown is held to `FieldRules.LongestDistance` in `Unit.Range`, so no content can hand `Steering` one it refuses. Past the
  gun's far range the bot stays there and hits nothing: it is what its program says.
- **`drop target` is of the run it stands in** (Decision 22): the flier has no target from that line on, and one it picks below, the same one included, is
  what it goes on with, so a program that drops and picks the same enemy every tick is one fight and one leg. What was let go is the trace's
  (`TraceEntry.Dropped`).
- **`if any` weighs exactly what a target line of its kind could take** (Decision 9), by the one `TargetPicker`. `aims` reads the targets as they stand
  when it is asked: a bot is told the drones' of the tick before, and a drone, who decides after the bots, this tick's of theirs. On a drone `armour` is the share of its strength that is left.
- **A bot that docks from a retreat is off** (`Bot.IsOff`): it unloads and is asked nothing more. One off can carry nothing (`CanCarry`), or a craft
  would wait to its work limit for scrap nobody will fetch. `return to craft` puts nobody off, and a retreat in the same run wins over it.
- **A drone sees a bot in its ring, and one that could shoot at the swarm from outside it** (`FieldTrip.Sees`; Decision 2): its target a drone,
  in the gun's reach, and the gun able to fire. Out of all of that it is lost to the drone, which is how a bot breaks off.
- **Every shot of a tick is worked out before any lands, and lands at the tick's end** (`FieldTrip.Fight.cs`, `.Scrap.cs`; Decisions 3
  to 6 and 13 to 15, and `docs/superpowers/plans/2026-12-28-the-fight.md`), so no crew gains by being declared first and two may
  fell each other. `Gunnery.Hit` is what a shot does, by the two shares `Gunnery.Shares` leaves it, which the `Shot` keeps for the replay to say, and `BotDamage` what a bot has left. A felled drone leaves a heap numbered
  as it was, and any bot with a hold loads it, with no tool.
- **A target is a kind and a number**, since a rock and a drone may both be 2; a leg at a heap says `IsScrap`.
- **`HoldFull` is of the craft, never of the room a launch kept**: at a swarm that room is the scrap of the most drones
  (`FieldRun.MostLanded`), so taking the last of it is `Cleared` (`FieldTrip.IsRoomForAll`). What a report calls lost is asked of
  the parts (`BotDamage.IsBare`), never of `ArmourPercent`, which is rounded down for a program.
- **The run says what became of a crew** (`FieldRun.Outcomes`), **and the docking applies it** (*Bots*). A part broken before the
  trip is never reported again.

## Designed but not built

`docs/superpowers/specs/2026-08-20-recycling-refit-and-construction-design.md` specifies salvage and the upgrading of
facilities. **Neither exists**: nothing is run in reverse, and no facility has a socket. A bot's sockets are built, by other rules, which
are in *Bots* and win for bots. Read the draft before implementing either, because its
central decisions are ones an implementer would otherwise make differently and wrongly:

- **Two words in that spec already mean something else in this repo. Do not merge the meanings.**
  `module` is a shipped **bulk commodity** (`"id": "module"`, *Robot Module*, `holdCapacity`
  2500000), produced by `assemble_modules` and consumed by `assemble_frames` — an ordinary stored,
  fungible factory-chain ingredient. `slot` is an authored **facility node position**
  (`ScenarioFacility.BuiltAtStart` false), which is how the fixed layout reveals facilities as they are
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
  else** (holoscreen spec, Decision 2). `Content/ItemAcceptance` is the one question the engine, the order
  planner, the loader and the save's drift check all ask. A hangar accepts bots **and nothing else**, because it is a crew room
  and not overflow storage. `bot` is required on every item, because a default of false would let an author who forgot it leave
  a new bot in the main hold, where no launch could find it.
- **A bot's order goes to the hangar.** One that names storage, or no place, means the hangar, and one that names
  anywhere else is refused (`OrderPlanner.ToHangarOnly`), as is an order that sends anything else into a hangar: at the
  order, never at the belt head. **A bot the hangar has no place left for is refused at the order too** (Ruling F-1;
  `OrderPlanner.NoHangarPlace`), or it would be made and then freeze the hangar line at its head for good.
  `IOrderWorld.HangarPlacesLeft` counts who each bot is and not where its stock lies, so a bot away or being refitted
  keeps its place.
- **An *objective* is not an order.** The GDD uses *objective* for story objectives; the player's demand
  is an order (`OrderBook`).
