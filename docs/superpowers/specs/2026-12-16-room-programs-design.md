# Room Programs: Simple Rules the Player Can Read and Improve — Design

Date: 2026-12-16
Status: Built, 2026-12-18 (`docs/superpowers/plans/2026-12-16-room-programs.md`, Tasks 1 to 13). Approved by
the owner, 2026-12-16; revised the same day for the kilogram economy (below). What came out differently is
listed at the end.

**2026-12-22:** its Operations view is replaced by `2026-12-22-facility-queues-design.md`: orders are placed at the
facility that makes them, and ranked, held and cancelled in the inspector. The rules about orders stand.

## Revision: after the kilogram economy

Master gained `2026-12-16-kilogram-economy-design.md` after this design was approved. What changed here:

- **Cancelling (the owner).** The two designs disagreed: that one lost nothing, this one scrapped half of the
  run being made. The owner chose Scrap with a smaller loss: recycling returns **90%** (Decision 9). This
  replaces that design's Decision 4.
- **No time limit on the first slot (the owner).** "There should be no hard requirement when the player will
  finish first slot." It is measured and reported, never failed.
- **Where progress should come from (the owner).** More mining bots matter more than a second facility, and a
  second facility has no clear benefit until the existing ones are kept busy and have had basic upgrades. Nothing here
  builds that. It is direction for later projects. Today a craft has 2 bays, so a third bot adds nothing.
- **EMERGENCY SYNTHESIS is gone.** The planner falls back to hydrogen by itself when the vessel cannot mine
  (that design's Decision 5), and planning here keeps that rule.
- **Material a room has called is set aside for it at once (designer's call).** The first draft let another room take it before the
  line loaded it. Two rooms could then each take part of one kit, return it, and repeat for ever.
- Every number below is restated in kilograms, with a changeover of 60 ticks.

## Goal

Replace the hidden rules that decide what a factory or reactor does with a short program the player
can read. The starting program is simple and visibly wasteful. Improving on it is the game.

"Room" here means a factory or a reactor. The kernel's word stays *facility*.

## Why

- **The current rules are clever where nobody can see them.** An order is broken up in advance, and
  its materials are hauled whole into small shared buffers. Reserved room, stock owned by orders and
  surplus trimming exist to stop those hauls choking each other. They took four design rounds and
  still stall in known cases (`docs/known-issues.md`).
- **A stall teaches the player nothing.** "Factory Alpha is waiting 58% of the time" does: it can be
  seen, understood and fixed.
- **It opens a progression.** Better programs, and the words inside them, become things to find.

## Source material

- The owner, 2026-12-16, in conversation:
  - Simple and suboptimal is fine to start with.
  - The first program orders a small batch, always from storage, and is blocked if there is nothing.
  - It is suboptimal because it orders only when the previous batch is finished, then waits for
    transport.
  - Planning looks at available resources and plans production in the reactor. It cannot plan mining.
  - The player improves by programming, or by finding better ready-made programs. A found program may
    unlock a word usable in other programs. Using either is optional, which allows gradual learning.
  - Resolving double-booked resources is part of planning, optimization and programming.
- `docs/design/programming.md`: presets, readable rules, found programs, reports.
- `docs/design/game-design.md` §5.8, which this design asks to amend (see "Documents this changes").

## The three projects

> *Changed 2026-12-19 by `2026-12-18-facility-programs-design.md`:* project 2, the player writing programs, is
> that document for facilities. Bots follow in its second stage.

1. **Rooms run programs (this document).** Two ready-made programs, readable, with a batch size.
2. **Writing programs.** The player edits and writes them with the words they own.
3. **Finding programs.** Missions and research grant programs and words.

Each gets its own design. This one must leave room for the other two: programs are data the kernel
interprets, never code written per program.

## Non-goals

- Editing a program beyond its batch size, saving player-written programs, or any editor.
- Finding, unlocking or owning programs and words. Both programs are available from the start here.
- Programs for pads, missions, storage or the Power Core.
- Automatic resolution of orders that compete for the same material.
- Splitting one job between two rooms.
- Changing prices, recipes (except the bulkhead's, Decision 8, and Scrap's, Decision 9), or machine and line speeds.

## Anti-goals

- A program that can ruin a campaign. A bad one wastes time and nothing else.
- A room that stands still without saying why.
- A hidden rule that quietly corrects the player. If the kernel does it, the player can read it.

## Approaches

| | What it is | Trade-off |
|---|---|---|
| **A. Room programs (chosen)** | Each room takes a job and calls small batches from storage | One room can be understood alone. Slower at first, by design |
| B. Whole-batch plans, then tuning | A plan fills a factory with a full batch; the player or a program tunes it | Closer to today, but the player must understand a whole plan to fix it, and big hauls are what choke rooms now |
| C. Repair today's rules | Finish the stopped fixes | Least change, but adds more rules nobody can see |

The owner raised A and B, and noted that B may be harder for players to understand. They accepted A
in the conversation that followed.

## What the player sees

```
ORDERS                                   FACTORY ALPHA
 1  Bulkheads       4   making           program  BASIC  [change]   batch 1 run  [- +]
 2  Robot Modules   1   waiting          WORKING 42%   WAITING FOR DELIVERY 58%
 [up] [down] [hold] [cancel]              1  Components     Bulkheads  12 / 80   <- now
                                          2  Bulkheads      Bulkheads   0 / 80
                                          3  Components     Modules     0 / 20
```

```
BASIC                              FULL LOAD
  when room is empty                 when room is empty
    get batch(1)                       if total_needed fits room
                                         get total_needed
                                       else
                                         get batch(1)
```

## Decisions

### 1. An order is a list of jobs

> *Changed 2026-12-25 by `2026-12-25-tasks-book-their-material-design.md`:* an order is one job in one facility and
> plans no parts (its Decision 1).

> *Changed 2026-12-18 by `2026-12-18-reactor-program-design.md`:* an order lists factory jobs only, and what
> reactors make or mining brings is its raw materials (its Decision 1).

The player asks for an item and a quantity. Planning lists the **jobs** that make it. A job is one
recipe, a number of runs, and one room. There is one job per recipe in an order, listed so that
whatever a job needs is made by a job above it.

Planning reads **storage as it stands now**. What storage has is not made again. What it lacks
becomes a job, down to reactor work on Matter Mix. What nothing aboard can make (mined material) is
shown as a shortage: `NEEDS 1,200 kg MATTER MIX: MINING ONLY`. The order can still be approved.

When several recipes make an item, planning chooses as the kilogram economy decided: the first one storage can
pay for in full; else, if the vessel has no way to mine, one fed by the hydrogen extractor; else the first. An
approved order never changes its recipe. The plan names each job's recipe.

An order fully covered by storage has no jobs. It is complete as soon as it is delivered, which for
goods bound for storage is at once.

### 2. Orders have a rank, and a room follows it

> *Changed 2026-12-19 by `2026-12-18-facility-programs-design.md`:* what this calls a job is *ordered work* on
> the screens, and a room takes it where its program says `next ordered work`.

> *Changed 2026-12-18 by `2026-12-18-reactor-program-design.md`:* true of factories, and of the stock orders
> in one reactor. What a reactor makes for a need follows its program's lines, not the orders' rank (its Decision 3).

Orders form one strict list. The player moves them up and down; a new order joins at the bottom. This
replaces priority levels.

A room works on the first unfinished job in its list, ordered by the order's rank and then by the
job's place in its order. It looks again at every call, so it stays on one job until that job is done
or something above it appears: a re-rank, or a hold being released. The batch in progress
always finishes first. Changing recipe costs 60 ticks, which is why a room does not rotate its jobs.

A room whose first job lacks material **waits and says so**. It does not skip to the next job. The
player can re-rank, hold the order or mine. Skipping is a word for a later program.

A held order is passed over. A run in progress finishes, and the rest of its batch goes back.

### 3. The room is chosen when planning, and is then fixed

> *Changed 2026-12-25 by `2026-12-25-tasks-book-their-material-design.md`:* still so for the one job an order has;
> there is no room to choose for a part (its Decision 1).

> *Changed 2026-12-18 by `2026-12-18-reactor-program-design.md`:* true of factories, and of a stock order's
> reactor, which the player picks. No other order names a reactor (its Decisions 1 and 5).

A job goes to the built room expected to finish it soonest, counting the work already listed, one
changeover if needed, and its slowest line to or from storage; then the first in declaration order.
This keeps today's rule (builder's call): counting work alone once sent pressing to Factory Gamma,
whose line home is the slowest aboard.

Before approval the player may pick another built room for any job (designer's call: today's picker
stays). **After approval a job never moves.** The owner, 2026-12-16: cancel and start again, because
poor planning is discouraged.

The player no longer chooses lines. A haul takes the fastest built line between its two ends, then
the first in declaration order.

### 4. A room calls its materials, a batch at a time

> *Changed 2026-12-19 by `2026-12-18-facility-programs-design.md`:* the words here are gone. A JOB rule chooses
> the job and how many batches, a LOAD rule loads for it, and the batch size is a number in the program, not the
> room's own (its Decisions 1 to 6).

> *Changed 2026-12-18 by `2026-12-18-reactor-program-design.md`:* a factory calls for its first job as below. A
> reactor calls what its program's `make` says, for what is needed, with the batch in the program (its Decisions 3 and 4).

Nothing is sent to a room unless its program calls for it. A **kit** is the input for one run; a
**batch** is a number of kits.

- `room is empty` is true when no batch is on its way, waiting or being made. Finished goods still
  leaving do not count.
- `get batch(n)` calls `n` kits, or fewer if the job needs fewer, storage has fewer, or fewer fit. It always calls whole kits.
- `total_needed` is the kits for everything left in the job.
- `fits room` is true when those inputs fit beside what is in the room and leave space for one run's
  output.

Inputs always come **from storage**, and outputs always go back to storage, except for what storage
never holds (bots, which go to the hangar). Kits travel one after another, so the first run starts as
soon as the first kit is complete rather than when the whole batch has arrived.

What a room calls is **set aside for it at once**, before the line loads it, so the first room to call gets it
and a batch always arrives whole (designer's call).

If storage cannot supply one whole kit, the room is blocked and names what is missing. It tries again
every tick.

### 5. A room can never choke

Two kernel rules hold whatever the program says:

1. **A call is never larger than fits**, counting what is in the room, what is on the way, and one
   run's output.
2. **Leftovers go back.** Anything in a room that its current batch does not need returns to storage,
   as happens after a cancel or a hold.

Together these replace reserved room, admission and claims.

**Storage itself can still fill, and then it blocks** (the owner, 2026-12-16). Mining can fill it, and
so can production, because factory goods take up more of it than their inputs did. No space is kept back for
anyone: rooms, pads and the extractor all wait and say `STORAGE FULL`. A pad's program may manage this
in a later project. Until then the player has two ways to deal with it:

- **Eject** a portion of anything in storage. The player picks the item and the amount and presses
  twice; it is gone for good. This is the way out that always works, since it needs no room. Only what
  is free can go: what a room has called, or a delivery will take, and its line has not loaded stays.
  (The owner, 2026-12-17. The designer's proposal marked Matter Mix, Hydrogen and Basic Metals alone as
  ejectable in content; random play then filled storage with made goods once those were gone, and the
  player had no way out, finding 7 of the first measurements. The mark is gone.)
- **Convert** resources in a reactor that is free, as an ordinary order. Refining Matter Mix into Basic Metals
  frees most of the space it took.

Planning warns before approval when an order would overfill storage: `WILL OVERFILL STORAGE`.

### 6. Storage belongs to everyone, and double-booking is the player's problem

> *Changed 2026-12-19 by `2026-12-18-facility-programs-design.md`:* what a job a program chose could not load is
> a need, and another factory's program may answer it. An order's own factory parts still are not (its Decision
> 5).

> *Changed 2026-12-18 by `2026-12-18-reactor-program-design.md`:* true of factory parts. Raw
> materials cannot be double-booked: the need is still there, and a reactor makes more (its Decision 2).

No order owns stock. The first room to call gets it. If two call in the same tick, the higher-ranked
order goes first, then declaration order of rooms.

Two orders may therefore count on the same stock. The game **shows this and does not fix it**:

- **Before approval**, the plan marks stock other unfinished orders also count on:
  `USES 2 COMPONENTS FROM STORAGE · BULKHEADS #1 NEEDS THEM TOO`.
- **When it bites**, the blocked room says whether help is coming: `NEEDS 2 COMPONENTS · NOBODY IS
  MAKING THEM`.
- **The remedy is to cancel and order again.** What was already made is in storage, so the new order
  plans from it and lists what is really missing. There is no press that repairs an order in place
  (designer's call, from the owner's rule that poor planning is discouraged).

Seeing it before approval is skilled planning. Handling it automatically is a later program.

### 7. Deliveries that are not to a room

> *Changed 2026-12-19 by `2026-12-18-facility-programs-design.md`:* a pad's program can unload it (its Decision
> 8). UNLOAD stays.

> *Changed 2026-12-18 by `2026-12-18-reactor-program-design.md`:* a pad has a program of its own, empty for
> now, and the player still presses UNLOAD (its Decision 8). Reactor goods can be ordered to storage only (its Decision 5).

Some orders end somewhere other than storage: a construction unit or bulkheads to an unfinished slot,
a bot to the hangar. A delivery moves goods from storage to that place as they become available and
as they fit, in rank order. A bot goes straight from the factory to the hangar, so only a factory with
a hangar line can be given that job.

A slot is still never sent more bulkheads than it needs, and the hangar still keeps room for bots that
are away. An order for a bot is refused if the hangar has no place left once bots that are away **and
bots other orders have still to make** are counted, so a finished bot never sits in a factory waiting
for one.

**Nor is a slot sent a construction unit it does not need** (the owner, 2026-12-17, after random play's
finding 4: three units in a preparing slot filled its buffer, so no bulkhead could arrive and the slot could
never be finished). An order for a construction unit to an unbuilt slot is refused at placing when it asks
for more than the slot still needs: one unit of its own kind, less the units in its buffer, the units
unfinished transfers have still to deliver (cargo aboard included, also cargo a cancel left aboard) and the
units other unfinished orders have still to send it, each counted once. A unit of another facility's kind
is refused for that slot. This holds whatever the space's state, bare, preparing or ready, until the slot is
built; a built room's buffer is ordinary storage. The refusal says which slot, what it still needs and what
was asked, and nothing is trimmed, repaired or reserved.

**UNLOAD** on a pad is still the player's press (designer's call), and the haul waits while storage is full.
Queueing a single task by hand goes away.

### 8. Bulkheads lose their hardening step

The owner, 2026-12-16: drop the hardening of blanks. A bulkhead becomes one factory recipe:

```
before   Basic Metals -> Plate Blank -> (reactor) Hardened Blank + Component -> Bulkhead
after    Basic Metals + Component -> Bulkhead
```

One run takes 800 kg of Basic Metals and 4 Components and makes 1 Bulkhead, which still weighs about 820 kg and
costs the same metal. Only the forming and hardening time goes.

**Plate Blanks go too (designer's call).** Without hardening, a blank would only be made in a factory
and used in a factory, adding a stage and a changeover with no decision in it.

So nothing is left that storage may not hold except bots, and "always from storage" has no exception to
learn. The workpiece tier, its routing and the four treatment lines are removed from every scenario.

### 9. Changing your mind costs something

The owner, 2026-12-16: an order is never edited. Its quantity, rooms and recipe are fixed at approval.
The player cancels it and orders again, and pays for the poor planning. A cancel does this:

| What | Where it goes |
|---|---|
| Materials not yet used, in the room or on a line | Back to storage, all of it |
| Finished goods | To storage, or to the order's destination if storage does not take them (a bot to the hangar) |
| **The run being made** | It stops, and its materials become **Scrap** |

Scrap is what half-made work leaves. It is stored, has no other use, and a reactor recycles it into
Basic Metals, as an ordinary order the player gives: 80 kg of Scrap makes 72 kg, so **90% comes back** (the
owner). Planning never picks that recipe by itself. Cancelling a factory's construction run, the dearest, loses
1,000 kg of 10,000. A pad cancelled during its 16-tick run leaves slightly too little metal for another pad,
and a player that early restarts.

Designer's calls, for the owner to check:

- Scrap travels through storage, because factories have no line of their own to a reactor.
- Its amount is the weight of the run's inputs: 820 kg for a bulkhead run, 300 kg for a mining bot. Counted parts
  need a weight for this, so content gives each one (a Component 5 kg, a Robot Module 20.25 kg).
- Technical Materials in a cancelled run come back as Basic Metals, so cancelling an evidence bot's run costs more than it looks.
- A **reactor's** run in progress finishes instead. Its product is a raw material that storage always
  takes, so there is nothing half-made to recycle.

**Holding** an order loses nothing: the run in progress finishes and the rest of its batch goes back.
**Changing a room's program or batch size** takes effect at its next call.

### 10. Programs are content, read by the kernel

> *Changed 2026-12-19 by `2026-12-18-facility-programs-design.md`:* programs are also written by the player and
> kept in the save, in the same form as content. The words are its Decision 6, and a room has no batch size.

> *Changed 2026-12-18 by `2026-12-18-reactor-program-design.md`:* a program is for one kind of facility, the
> first of a kind is what that kind starts on, and the words now include `need`, `stock` and `make` (its Decisions 4 and 8).

Programs live in `programs.json`, which is empty today, as a small tree: `when`, `if`/`else`, `get`,
and the readings above. The loader refuses an unknown word. The text the player reads is produced from
that tree, so what is shown is what runs. A room's saved state is its program's id and batch size. The
batch size replaces the number in `batch(1)` in either program.

Every room starts on Basic with a batch of 1.

### 11. Every room says how its time goes

Each room shows the share of recent time it spent working, waiting for delivery, changing over,
blocked for material, and blocked by full storage. The same record already exists for utilization;
only its categories change.

## Why it cannot stall by itself

Take the highest-ranked order not held, and its first unfinished job. Every room that could be asked
for that job has it at the top of its list, because rank is the same everywhere. What the job needs
was either made by a job above it, which is finished, or counted in storage. So it runs, unless:

- another order used the stock: shown, and cancelling and ordering again fixes it;
- it needs mined material: shown, and a mission fixes it;
- storage is full: shown, and ejecting fixes it, since anything in storage can be ejected (the owner,
  2026-12-17; before, only raw materials could be, and storage full of made goods had no way out).

Each exception is visible and has an action the player can take.

## What it should feel like, in numbers

Worked out on paper from today's speeds, for refining Basic Metals at Reactor Alpha. The build must measure them.

| Program | Expected | Reactor working |
|---|---|---|
| Basic, batch 1 | 9 ticks waiting, 8 refining, repeating | about 47% |
| Basic, batch 10 | 9 waiting, 80 refining | about 90% |
| Full Load, 1,000 kg of metal (20 runs) | one wait, then 160 ticks of work | about 170 ticks, against 340 on Basic |

Full Load only helps while the whole job fits: Reactor Alpha's room holds 39 refining kits, and a pad's metal needs 120.
Larger jobs fall back to the batch size.

**A large batch has a cost:** its materials leave storage, so other rooms cannot use them, and the
room answers a re-rank only when the batch ends. If play shows 10 is simply always right, the batch
setting is removed and the number is changed in the program text, in project 2.

## What goes away

- `RoomBudget`, `Admission`, the claims ledger and everything that settles claims.
- Whole-order hauls, line choice, and choosing a room for each step before approval.
- `workpiece` as a property of items.
- Priority levels; relinquishing and reassigning stock; amending an order or moving its work.
- The workpiece tier: both blanks, the forming and hardening recipes, and the treatment lines. The bot tier stays.
- The `waiting behind another plan's stock` explanation and its alert, replaced by Decision 6's text.

## Documents, saves and the demo

- **GDD §5.8** changes: its workpiece and treatment passage is withdrawn, as its own scope note allows,
  the bulkhead recipe is restated, and rooms call from storage. §5.10's mention of workpieces goes too. The co-input room, claims and workpiece-routing specs are marked superseded.
- **Saves** move to version 7. Older saves are refused with a message, and the code that upgrades them
  is removed (the owner, 2026-12-16: scrap those for now).
- **The publisher demo** plays on these same rules, so its production times move. The work stays on
  its branch until the demo's checkpoints are re-recorded and a rehearsal runs clean. Master, and the
  demo on it, stay as they are until the owner chooses to merge.
- **The replay experiments** (E1 to E3 and the situations) measured the old scheduler. Their reports
  stay as history. Scripts that only exercise removed commands are removed; the rest become the
  baseline for the new rules.

## How we know it works

1. **Random play, built with the kernel and before any screen.** Seeded sequences of orders, cancels,
   holds, re-ranks, ejects and program changes. At every tick: no material appears or
   vanishes (an eject and the loss in recycling excepted), no room is over full, and a room standing still names a cause from this document. Once
   mined material is supplied, blocked orders are cancelled and ordered again and a full storage is ejected from, every
   order finishes.
2. **The known stalls** (cancel beside two orders, two orders cancelled in turn, reorder after a cancel) are named
   tests, and finish.
3. **Large orders** of 4, 6 and 10 bulkheads and of 10 Robot Modules finish on Free play.
4. **The unfinished vessel:** Pad 1 built and the first miner flying within the first 600 ticks, and all four slots
   finished in all eight first-choice runs, with **no limit on when**. The finishing times are reported for batch 1 and
   batch 5. The replay player ejects Matter Mix when storage is full, as a person would.
5. **The improvement can be felt:** 1,000 kg of Basic Metals on Full Load takes at most 60% of Basic's time at
   batch 1.
6. **The owner plays the first ten minutes**, and can say why a room is waiting without being told.

If item 3, 4 or 5 fails, the result goes to the owner before any tuning.

## Left to the builder

- Names of types, files and commands, and how the kernel's partial classes are rearranged.
- Whether the existing `Programs/Condition` and `Operand` types are extended or replaced.
- Exact layout of the room inspector and order list, within the existing visual style.
- The order of the work, except that random play comes before the screens.

## What came out differently

The decisions above are what was built, with these changes. The owner's decisions are dated; the rulings
are the build's, recorded in its ledger.

- **Anything in storage can be ejected** (the owner, 2026-12-17; random play's finding 7). Decision 5 first
  marked Matter Mix, Hydrogen and Basic Metals alone as ejectable. The mark is gone, and the content loader
  refuses an `ejectable` field. Goods set aside for a room's call or a delivery stay protected.
- **An order for construction units a slot does not need, or of the wrong kind, is refused at placing**
  (the owner, 2026-12-17; finding 4), with the reason. Decision 7 has the rule.
- **A job cannot move and a quantity cannot change; cancel and order again.** Cancel turns a factory's run
  in hand into Scrap, 90% back, and a reactor's run finishes (Decision 9, as designed). Rooms start on
  Basic, batch 1. Double-booking is shown, never fixed, and no rule protects the player from poor planning.
- **Numbers are preliminary; tuning comes later** (the owner, 2026-12-17). Task 10 reported the demo's beat
  lengths, read off its re-recorded checkpoints; after the owner's decision of 2026-12-17 nothing was timed: no
  timing comparison, tick-cost run or finishing-time table. The first measurements, taken at
  Tasks 5, 8 and 9, are in `docs/reviews/2026-12-16-room-programs-first-measurements.md`. The demo plays at
  batch 1 only, and its evidence-bot beat is 709 ticks where it was 406 (about 142 s at ×5).
- **A passively made good is neither a job nor a shortage in a plan.** "Mining only" would be false for
  hydrogen, which the extractor makes. A plan is therefore silent about the wait for it; a room waiting on
  it names it and says it is being made.
- **A ninth wait, `GoodsLeaving`** (`FINISHED GOODS ARE LEAVING`), for a kit free in storage that waits only
  for goods already on their way out of the room, counted as waiting for delivery. None of the eight
  planned waits was true there.
- **"Whether help is coming" (Decision 6) counts goods already made and on their way to storage**, read
  `ON THE WAY`, beside a job in another room (`BEING MADE`) and the extractor. A room short of a mined
  material reads `NEEDS 250 kg MATTER MIX: MINING ONLY`, as the plan's warning does.
- **Random play's open findings are worded, not fixed.** Two rooms waiting on each other read `ARE WAITING ON
  EACH OTHER`; an order for Scrap reads `NOTHING ABOARD MAKES SCRAP`; an order to a bare slot reads `WAITING:
  PREPARE THIS SPACE FIRST`. The owner keeps findings 1, 3 and 5 as they stand
  (`docs/known-issues.md`).
- **An order to a storage no built or planned line will ever reach is refused at placing**, since it could
  never finish. Holding an order no room has called for is allowed, which is how a waiting room is passed
  over.
- **A bot order counts as delivered when the bot lands in the hangar**, carried there as the factory's
  return.
- **A facility that is not a room keeps one standing order and nothing else.** The extractor's standing run
  and a scenario's standing hauls are the only work outside orders; hand-queued tasks, task conditions,
  priorities, the per-task hold and scenario `initialTasks` are deleted, not kept as a second path.
- **A command given while paused reads every room as the next tick will leave it**, so a cancel at pause
  does not leave a room reading WORKING beside no jobs.
- **A changeover under way when a call comes**: a call toward the same recipe takes it over, one back to the
  recipe the room is set up for abandons it, and one toward a third restarts it.
- The composer is `OrderComposerModel`. Refusals name items, rooms and recipes in the player's words.
- **An order sending goods to a slot reads DELIVERING only while its goods are moving** (final fix wave, item 1):
  a delivery of it under way, or free stock in storage for it by the call's own order. Otherwise it reads
  `WAITING: NONE IN STORAGE` with `NOBODY IS MAKING IT`, `ON THE WAY` or `BEING MADE`, by the kernel's own answer of
  whether help is coming, and the slot's card reads the same words. It read DELIVERING for ever when another
  delivery had taken the stock or the player had ejected it. Nothing is repaired: the order waits.
- **A held construction order reads HELD on its slot** (ruling R33; final fix wave, item 2), as the order list
  reads it; the card read QUEUED or PRODUCING. A construction order's phase is not a ladder that only climbs:
  a hold, a release whose rooms let go of their batches, and a unit taken or ejected each move it back.
- **The checks on the final code.** The 2,000-seed random play (both vessels) and the exported build's
  rehearsal both ran clean on 4e51f38, the code the final review read (rehearsal exit 0, no findings). Ruling
  R35 repeats both once more after the final fix wave, which changed kernel files.
