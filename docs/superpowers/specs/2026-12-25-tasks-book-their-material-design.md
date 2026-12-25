# A Task Books Its Material, and a Program Makes Tasks of Its Own — Design

Date: 2026-12-25
Status: Built, 2026-12-25 (`docs/superpowers/plans/2026-12-25-tasks-book-their-material.md`; the report is
`docs/reviews/2026-12-25-tasks-book-their-material-build-report.md`). What came out differently is listed at the end. No Slow test,
export, rehearsal or look at the screens has been run on it yet.
Follows: `2026-12-16-room-programs-design.md` ("the room programs spec"), `2026-12-18-reactor-program-design.md` ("the
reactor spec"), `2026-12-18-facility-programs-design.md` ("the facility spec"), `2026-12-21-named-rules-design.md` and
`2026-12-22-facility-queues-design.md` ("the queues spec"). It replaces how an order is planned and what counts as need.
Anything it does not mention stays as those documents have it.

This is the first of two projects. The second gives a Launch Pad a queue of missions and a program that launches, and is
designed after this one is built.

## Goal

What the player queues at a facility is one task and nothing more. A task books what it needs the moment it appears: what
storage has is set aside for it, and what storage lacks is the vessel's need. A program may answer a need with a task of
its own, which books and asks in the same way. The starting programs do not, so a task whose parts nobody makes stops and
says so, and the player's way out is to queue the parts by hand or to write a program that makes them.

## Why

- **The player's task should come first without the program having to remember it.** Today a factory takes ordered work
  because Basic has a line for it, and Basic Reactor takes it last.
- **The kernel plans too much behind the player's back.** An order for Bulkheads queues Components as well, in a room the
  kernel picked. That is clever where nobody can see it, which the room programs spec set out to end.
- **Planning has a dead end only the player can leave.** Two orders may count on the same parts, and one then waits for
  parts nobody is making (`docs/known-issues.md`). With parts made by need, need adds up across every task.
- **A stop the player can program away is the game.** "The starting program is simple and visibly wasteful. Improving on
  it is the game" (room programs spec, Goal).

## Source material

The owner, 2026-12-24 and 2026-12-25, in conversation:

- "I think the program of the facility should kick-in only if there is no task in a queue for it. This will allow a player
  to start production of something or a mission, even if there is a program that produces something (as needed or when
  idle)."
- "Player queues a bot production on a factory, bot need A and B ingredients that only factory can produce. He won't be
  able to automate the factory to post a need, and ignore the queue, but start with the next need, when it's done, again
  check queue etc."
- "it's ok to make default program block the production in the case i described, but the programming gives the player a
  way to offload it to the program."
- "the task books the amount it need the moment it appears (by a program or by player), the booked amount is assigned to
  the task (what exists, just 'set aside' what's not, added to the need), when something add the resource - at fills the
  topmost need. So, the facility can now if the task can be completed. If resource booked by a task is thrown away, it
  becomes 'needed'. If task deleted, all 'set aside' and 'needed' also gone, freeing resource."
- "if the factory is programmed, it takes the need for modules, converts it to its own task and that task.a posts a need.
  then the program detects that the task.a is impossible to complete and takes the next need."
- On the stop a new player meets at the first Bulkheads: "yes, keep the stop. Second program you can write and test, but
  we won't give it to the player for free. We may offer him to write the program or to send a mission to scavenge it (not
  yet implemented)."
- A program's task that has not started: "yes, it disappears once nothing needs its product."
- "factories and reactors first, then pads."

Everything below that is not in these quotes is the designer's call, and the section "Calls to check" lists the ones
worth the owner's eye.

## What is there today

- **An order is a chain of jobs.** `OrderPlanner.Plan` walks the recipes from the goal down, makes one job per factory
  recipe, picks a room for each, and stops at what reactors make (`OrderPlan.Raws`). `PlaceOrder` records the jobs.
- **A room takes `next ordered work`**, the first unfinished job orders have for it by rank, never skipping one.
- **Need is narrow.** Unfinished orders ask for reactor goods only, since their factory parts are planned jobs. A job a
  program chose and could not load (`FacilityInstance.Waiting`, one per room, chosen again at every call) asks for all
  its materials, but its own room does not see that need (facility spec, Decision 5).
- **Nothing is held for an order before a call.** Stock is set aside only when a room calls a kit or a delivery is
  decided (`StorageMath.SetAside`).
- **Basic** takes ordered work a batch at a time and otherwise makes Components some facility needs. **Basic Reactor**
  makes what is needed and takes ordered work last.

## Non-goals

- Launch Pads: a queue of missions, a `launch` line, booking bots. That is the second project.
- A shipped program that makes its own parts, and finding one on a mission.
- A program that skips its first queued task for a later one. `next queued work` is the first, as today.
- New recipes, prices, speeds, or any tuning of times. Times that move are reported, not tuned.
- Moving, holding or cancelling a program's task by hand.
- Issue #114 (two factories each saying the other makes a part). What the two say may change with this; fixing it does not
  belong here.

## Anti-goals

- A task that waits for something nobody will make, without saying so.
- A program's task that outlives its reason.
- An amount saved beside the tasks that a cancel, a hold, an eject or a load could leave wrong.
- A part made twice because two things answered one need.
- A rule about priority, amount or source that is not a line of the program.

## Approaches

| | What it is | Trade-off |
|---|---|---|
| A. A mark on the task | A program line `book` marks a task; what it holds and lacks is worked out each time by rank | Booking is one more thing a program must remember to do |
| B. A ledger of booked amounts | Each booking records how much of each item a task holds | Exact, but it is the claims ledger the room programs spec removed: every load, cancel, eject and landing must settle it |
| C. The task asks for its whole chain | A queued Robot Frame posts need for Modules and for the Components they take; a program's own jobs stay momentary | Deleting the task frees everything at once. The kernel keeps a walk down the recipes that the player never sees |
| **D. Every task books, and a program's job is a task (chosen, the owner's)** | Booking is what a task does by existing. A program answers a need with a task of its own, which books and asks in turn | Nothing but the tasks is saved, and no task looks past its own ingredients. A program's task needs a rule for when it goes |

The owner chose D, in two steps: first that every task books when it appears, with no line for it, and then that a
program's job is a task like the player's.

## Decisions

### 1. A task is so many runs of one recipe in one facility

- **The player's task is the order** as the screens have it: what to make, how much, where it goes, its place in the one
  ranking, HOLD and CANCEL. It has one job, in one facility, where today it has a chain of them.
- **A program's task** is one a program's line made (Decision 5).
- An order names its facility and its recipe. MAKE HERE names both already. BUILD, ASSEMBLE and ORDER BULKHEADS name
  neither, and the kernel picks the facility by the rule it has: the one of the recipe's kind that would finish first, the
  first declared of equals.
- **An order counts only unbooked stock of its own goal** (the owner, 2026-12-25). MAKE HERE makes the whole amount. An order
  with no facility named, which is what BUILD, ASSEMBLE and ORDER BULKHEADS place, first counts what storage has of the goal
  that no other task has booked, so a construction unit already aboard is delivered and not made again. One set aside for
  another task covers nothing: the order makes its own, and is not complete on the other's.
- Every refusal at placing that is not about planning parts stays: a locked recipe, a surplus to a slot, no place in the
  hangar, a storage no line reaches, an item the destination does not accept.
- `OrderPlanner`'s chain goes: no job for a part, no `Raws`, `Uses`, `Shortages` or `AlsoCountedOnBy`, no choice of a room
  for a part. What stays of a plan is small: the one task and what it takes (Decision 8).

### 2. Every task books what it needs

A task **asks** for the inputs of its runs that nothing has been loaded for yet. A held task asks for nothing.

Stock is handed out from the top of the ranking down. Each task in turn takes what it asks from Resource Storage, out of
what no call or delivery has already taken. What it gets is **set aside** for it. What it does not get is what it **lacks**.

- **Nothing about a booking is saved.** It is worked out from the tasks, the ranking and the stock each time it is asked,
  as need is today. So nothing has to be settled, and these four follow with no code of their own:
  - new stock goes to the topmost task that lacks it;
  - stock that is ejected is lacked again;
  - a task that ends, is cancelled or is held frees what it had and stops asking;
  - moving an order UP takes stock from the orders below it, which is what `TOP GETS MATERIAL FIRST` says.
- **A task loads only what is set aside for it.** So a task lower in the ranking cannot take what a higher one booked.
- **A program's task comes just before the first task in the ranking that lacks what it makes** (the makers of a maker
  before it, in turn). Otherwise the Bulkheads at #1 would book all the metal and leave none for the Components they wait
  for, or order #2 would take it. Its place is worked out in the same walk and never stored, so it follows its order UP
  and DOWN. A task whose product no task lacks, which is what a line that keeps a stock makes, comes after every order.
- **Booked stock is not locked against the player.** EJECT may take it, and it is then lacked. Stock a call or a delivery
  has already taken stays protected, as today.
- A reactor's task whose source no line has named yet asks for nothing, as a waiting job with no source does today. Its
  load, which names the source, takes from stock no task has booked.
- `storage has <item>` and `storage has <item> for <n> batches` read what the facility asking could be given: stock no
  other task has booked.

### 3. Need is what tasks lack

Need for an item is what every task lacks of it, less what is coming to storage, and never below zero.

- **Coming** is what it is today (runs called and not put down, goods going home, cargo landing), and also what a
  program's task that has not started will make. That is what stops a part being made twice: once a program's task for
  Modules exists, need for Modules is zero for everyone else.
- **An order's goods are coming only once its runs are loaded**, as today. Components the player queued under the
  Bulkheads that wait for them are never reached, since a facility does not skip its first task, and counted as coming
  they would stop every program from making any while the screen read `BEING MADE`.
- An order whose goods go to a slot or the hangar makes nothing that is coming for anyone else.
- **One exception.** A program reading `need` does not count its own unstarted task for that item as coming. Without it
  the line that made the task would read no need at the next cycle, the task would go, and the two would swap every cycle.
- The rule that orders ask for reactor goods only goes, and so does the rule that a facility does not see its own waiting
  job in need. Both existed because orders planned their parts and a waiting job did not last.

### 4. The starting programs stop at a task they cannot start

```
BASIC  (factory)                          BASIC REACTOR
CHOOSE A JOB                              CHOOSE A JOB
if this has no job                        if this has no job
  if this has queued work                   if this has queued work
    job = next queued work, 1                 job = next queued work, 10
                                            else if need Basic Metals > 0
LOAD FOR IT                                   job = Basic Metals, min(need, 10)
if job needs material                       else if need Technical Materials > 0
  load what job needs                         job = Technical Materials, min(need, 10)

FULL LOAD  (factory)                      LOAD FOR IT
As Basic, with                            (as today)
    job = next queued work, all
```

- **Basic and Full Load lose the line that makes Components for a need.** A factory on a starting program makes what is
  queued and nothing else.
- **Basic Reactor takes its queue first**, where it took it last, and still answers need when its queue is empty. A
  reactor must answer need, or nothing aboard would make metal.
- **A facility whose first queued task lacks something waits**, and says what: `NEEDS 4 COMPONENTS`, then `BEING MADE`
  or `NOBODY IS MAKING THEM`, as today. When nobody is, the inspector adds the two ways out in one line: queue them above
  this task, or run a program that makes them. Exact wording is the builder's.
- On a vessel with one factory, the first order for Bulkheads therefore stops for want of Components. **This stop is
  wanted.** The player queues Components and moves them above the Bulkheads, or writes a program.
- The screens say `queued work` where they said `ordered work`. `NO RULE TAKES ORDERED WORK` becomes
  `NO RULE TAKES QUEUED WORK`.

### 5. A program's job line makes a task

`job = <product>, <size>` is the line it was. What it makes now lasts.

- **Reached, it makes this facility a task** of that product and size, or keeps and resizes the one it made before. The
  task books and asks like any other (Decisions 2 and 3).
- **The job is still the last one a line set**, and the load lines load for it. A job line further down overwrites the job
  and leaves the earlier line's task standing. That is how a factory holds a Modules task that cannot start while it works
  on the Components for it.
- **A program's task that has not started lasts as long as its line still asks for it.** Each time the program runs, a
  task whose line was not reached is dropped. For a line under `if need Modules > 0` that is the owner's rule: it goes
  once nothing needs its product. A line that keeps a stock (`if storage has Bulkheads < 5`) loses its task when the stock
  is there. The program does not run while the facility works, so nothing is dropped in the middle of a job.
- **A load cuts a program's task to what it brought**, as it cuts a job today (facility spec, Decision 2). A task of five
  runs that loads two is a task of two, and what the other three would have made is need again. An order keeps the runs
  it has not loaded, as today.
- **A task that has started is finished**, as a loaded job is today, and its goods go to storage.
- **A task whose reason goes while its facility works stands until that batch is done.** The program is what drops a
  task, and it runs only while the facility has no job.
- A program's task writes no `JobStarted` or `JobFinished` and belongs to no order, as a program's batch does today.
- When a facility is given another program, the tasks the old one made are dropped at the next cycle unless a line of the
  new one keeps them.
- Several facilities may have a line for the same need. They are asked in the order they are today, and each sees the
  tasks the ones before it made, so the need is answered once.

### 6. One new question: `job lacks material`

True when a job has been set this cycle and what is set aside for its task is less than one whole run. It is the
program's way to "detect that the task is impossible to complete and take the next need".

It asks about one run, not the whole task, because one run is what a load needs to start: with the Modules of one Frame
aboard and two Frames queued, that Frame is made before any more parts.

How many parts are made at once is the line's to say, not this question's. Need counts what the whole of every task lacks
(Decision 3), so with two Frames queued `min(need, 5)` presses the parts of both together, and `min(need, 1)` presses those of
one and begins the second Frame's while the first one's Modules travel home.

A program the player can write, and the one the tests run (no shipped program holds these lines):

```
MAKES ITS PARTS  (factory)
QUEUE
if this has no job
  if this has queued work
    job = next queued work, 1
MODULES
if job lacks material
  if need Robot Modules > 0
    job = Robot Modules, min(need, 5)
COMPONENTS
if job lacks material
  if need Components > 0
    job = Components, min(need, 5)
LOAD
if job needs material
  load what job needs
```

With a Robot Frame queued on a lone factory and only metal and Technical Materials aboard:

1. The Frame lacks Modules. The MODULES rule makes a Modules task, which lacks Components. The COMPONENTS rule makes a
   Components task, which has its metal. The factory loads and runs it.
2. The Components land and are set aside for the Modules task. The Frame still lacks Modules, the MODULES rule keeps its
   task, and that task now lacks nothing, so the COMPONENTS rule is not reached. The factory runs Modules.
3. The Modules land and are set aside for the Frame. The factory runs the Frame.

Every word this program uses is in the editor from the start. No word is found or unlocked.

### 7. The queue shows a program's tasks

```
QUEUE
#1  ROBOT FRAME       0 / 1     NEEDS 4 ROBOT MODULES · BEING MADE
     ↳ ROBOT MODULE ×4     BY PROGRAM · NEEDS 16 COMPONENTS
     ↳ COMPONENT ×16       BY PROGRAM · NOW
#2  BULKHEADS         0 / 6
```

- A facility's QUEUE lists its tasks in the order they get material. A program's task is a row with no buttons, marked
  `BY PROGRAM`, saying what it lacks or that it is the job in hand.
- A program's task in another facility shows in that facility's queue. ORDERS, with nothing selected, lists the player's
  orders only.
- An order's card lists one job where it listed several.

### 8. MAKE HERE and BUILD quote the task's own ingredients

- One line per input of the task: how much, and `IN STORAGE` when what a new order at the bottom of the ranking would be
  handed covers it, else what is lacked and `BEING MADE` or `NOBODY IS MAKING THEM`.
- The `ALSO MAKES 16 COMPONENTS · FACTORY BETA` line goes, since no other facility is given work.
- A plan never refuses for a missing part. It warns, and the order may be placed and will wait.
- The press still plans again first and places nothing if what it would show has changed (`Replanned`).
- Stock readings say what is set aside and for which task, where they say what a call has set aside (`HeldStock`,
  `StockLocations`). Free is still what is present less what is held.

### 9. The save

- Saves move to version 15, and version 14 is refused with no upgrader, as every version before it was.
- An order has one job. A facility's `waiting` goes, and the tasks its program made are saved, since another facility's
  next choice depends on them. How they are kept is the builder's.
- The save still refuses, by path, whatever play could not have left: a program's task for a product the facility cannot
  make, of no runs, or in a facility that runs no program.

### 10. What stays, knowingly

- **Booked stock can sit.** Bulkheads at #1 hold their metal while they wait for Components. That is what booking is for.
- **A task queued below one that booked the same material waits for it.** Components queued under the Bulkheads that
  need them get no metal until they are moved up or more metal is made.
- **Technical Materials still wait while metal is needed** under Basic Reactor.
- **A queued task a reactor cannot start stops that reactor**, as it stops a factory. A stock order for metal from Matter
  Mix, with none aboard, holds the reactor until Matter Mix lands or the player holds or cancels it.
- **A program that keeps a stock gets its material after every order** (Decision 2), where today it takes from the orders
  beside it.
- **A part queued by hand beside a program that makes it may be made twice** (Decision 3): the order makes its whole
  amount, and the program does not count it until it is loaded.
- **A program's task whose reason has gone holds its stock until its facility's batch is done** (Decision 5).

## Tests and tools

- **The witnesses keep their own sums.** `MaterialLedger` and `RandomPlayer` never ask the kernel what is booked or
  needed. The random player plays the new rules: it queues parts by hand as a player at the stop would, and in some
  sessions sets a facility on the tests' program.
- **The unfinished vessel is still finished by hand on the starting programs.** Its policies queue the Components their
  Bulkheads take, above them. That the vessel can be completed without writing a program is a thing to prove.
- **The replay tool** places one task per demand. A script may set a facility's program to one the tests hold, so the long
  replays can run with parts made by program. Reports from before this change cannot be compared with reports after it.
- **The demo** orders nothing that takes a factory part, so no beat meets the stop. Its checkpoints are recorded again,
  and any time that moves is reported.

## Documents

- GDD §5.8 and its glossary: Order, Ordered Work (now queued work), Need, Set Aside, and a new entry for booking.
- `docs/known-issues.md`: "Two orders can count on the same factory parts" is closed. The stop is added as chosen.
- A dated note at each Decision this replaces: room programs spec Decisions 1 and 3, reactor spec Decision 1, facility
  spec Decisions 2 and 5, queues spec Decisions 1 and 2.
- The nested `CLAUDE.md` files follow the code, and the root file's "order plan" paragraph and kernel essentials.

## How we know it works

1. On a vessel with one factory on Basic, an order for Bulkheads stops, reads that nobody is making Components, and runs
   once Components are queued above it.
2. On the tests' program, a lone factory makes a Robot Frame from metal and Technical Materials alone, in the three steps
   of Decision 6.
3. Cancelling that Frame part way: the program's tasks that have not started are gone the next time the factory has no
   job, and what they held is free; one that is running finishes and its goods land in storage.
4. Two factories whose programs each have a line for the same need make the parts for one order once. This takes a second
   program in the tests, with a need line under `if this has no job`, since MAKES ITS PARTS answers only its own queue.
5. Moving an order UP gives it the stock the orders below held. Ejecting booked stock makes it needed, and a reactor makes
   it again.
6. A held order holds nothing, and the tasks made for it go the next time their facility has no job.
7. A save and a load in the middle of all of this changes nothing that follows.
8. Random play passes on both vessels: no material appears or vanishes, nothing is over full, and everything standing
   still names a cause.
9. The unfinished vessel finishes all four slots, played by hand on the starting programs.
10. The demo plays through to its end.

The long runs (2,000-seed random play, the full first-choice set, an export and a rehearsal) are started only when the
owner says so.

## Left to the builder

- Names of types, files and commands, the JSON form of the new question, and the save's form of a program's task.
- How the booking walk is kept cheap, given that every empty facility and every reading asks it on a tick.
- How a call is still decided whole and then made (`CallTally`), now that a call makes and drops tasks.
- What is left of `OrderPlan` and `PlanOrder`, and how MAKE HERE, BUILD and ASSEMBLE read it.
- How `ConstructionProgress`, `RecipeOrder.Progress` and the order card read an order with one job.
- Exact wording, layout and colours, within the existing style.

## Calls to check

1. **Words.** The player's task stays an *order* on the screens, and `ordered work` becomes `queued work`.
2. **Basic Reactor takes its queue first and waits on it** (Decisions 4 and 10), so a stock order it cannot start stops
   metal for the whole vessel until the player acts.
3. **Basic loses its Components line**, so a second factory on Basic does not help the first.
4. **A program's task lasts as long as its line asks for it** (Decision 5). This is the owner's rule widened to lines that
   keep a stock, which no need would ever keep alive.
5. **A program's task gets material just before the first task that lacks its product**, and after every order when
   none does (Decision 2).
6. **EJECT may take booked stock** (Decision 2).
7. **A held order books nothing** (Decision 2).
8. **A program's tasks show in their facility's queue only**, with no buttons (Decision 7).
9. **The new question is `job lacks material`, and it asks about one run** (Decision 6).
10. **An order's goods do not count as coming until they are loaded** (Decision 3), so a part queued by hand beside a
    program that makes it may be made twice. The other way a queued part could stall a program for good.
11. **A program's task whose reason has gone stands until its facility's batch is done** (Decision 5). The owner's rule
    was that deleting a task frees everything at once. Freeing it at once would mean running the program while the
    facility works, which today it never does.

## What came out differently

- **Decision 6 once said that with two Frames queued a factory makes the parts for one, that Frame, and then the parts for the
  next.** Decision 3 never allowed it, and the owner dropped the sentence on 2026-12-25. Decision 6 now says what happens: the
  line's size decides how many parts are made at once (`MakesItsPartsTests.WithTwoFramesQueued_TheLineSaysHowManyPartsAreMadeAtOnce`).
- **A program's task is listed above the one it is for.** Decision 7's picture draws it below, and its sentence says the order
  tasks get material in. The sentence is built: the Frame drawn above its own parts would read as served first.
- **An order's card in the queue says what it lacks and not `BEING MADE`.** One amount may be coming and two orders lack it. The
  maker's own row stands beside it, and WAIT says it for the task in hand.
- **Decision 1 once left what an order finds of its own goal "as today"**, so an order naming no recipe could be complete on stock
  another task had booked, with nothing made. The owner changed it on 2026-12-25, and Decision 1 says so now
  (`BookingPlayTests.AGoalInStorageThatAHigherTaskBooked_IsMade`, `.AGoalInStorageThatNoTaskBooked_CoversTheOrder`).
- **A delivery to a slot still takes whatever is free of its goal, booked or not.** Decision 2 has a task load only what is set
  aside for it, and does not speak of deliveries. The order makes its own amount all the same, and that goes to the task whose
  stock left. Held to the bookings, a delivery could wait for ever: what its order made would land in storage and go to the topmost
  task lacking it, as Decision 2 has it, with nobody left making the order's. No shipped recipe takes anything a slot is sent, so
  it cannot happen today. It is a question for the first recipe that does.
- **A job line for a product with several sources makes no standing task.** Decision 2 has such a task ask for nothing, and there
  is then nothing to keep.
- **Asked whether somebody makes what a new order would lack, the kernel asks each program what it would do once the order is
  placed.** Otherwise every order for something of metal reads that nobody is making metal, a moment before the reactor starts.
- **There is a third answer beside `BEING MADE` and `NOBODY IS MAKING THEM`:** `REACTORS NEED MATTER MIX OR VOID DUST`, in the words the
  facility waits in, when reactors would make it and have nothing to make it from. The unbuilt card then reads SHORT.
- **Choosing between two recipes for a goal still asks whether the vessel can mine.** The spec is silent on it.
- **The graph card's tooltip gives the two ways out as well**, where it said that the wait ends by itself.
