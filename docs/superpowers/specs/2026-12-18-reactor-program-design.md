# The Reactor Runs on Need: Every Facility Has a Program — Design

Date: 2026-12-18
Status: Built, 2026-12-18 (`docs/superpowers/plans/2026-12-18-reactor-program.md`). Approved by the owner,
2026-12-18. What came out differently is listed at the end.
Follows: `2026-12-16-room-programs-design.md` ("the room programs spec"), whose Decisions 1, 3, 6 and 10 this
document changes for reactors. Everything it does not mention stays as that document has it.

## Goal

Take the Matter Reactor out of the order's plan. An order plans **factory** work only. A reactor decides
for itself what to make, from what all orders together still need, by running a program the player can
read. Every facility the player can command has a program, a Launch Pad included.

## Why

- **One big plan fixes too early.** Today an order decides its reactor work when it is approved: how much
  metal, from which source, in which reactor. When another order takes the metal, nobody makes more
  (`NOBODY IS MAKING THEM`), and an order planned on hydrogen stays on hydrogen after a miner lands.
- **A reactor serves everyone.** Metal is not made for one order. Deciding it from the total is simpler to
  build and to explain.
- **The decision becomes readable, then editable.** What to make first, from which source, and how much at
  a time are lines in a program. Changing them is the game (Programming v0.1), and this is the step that
  puts them where a player can reach them.

## Source material

The owner, 2026-12-18, in conversation:

- Every facility has a basic program: a factory what it has now, a pad an empty one, a reactor one that takes
  fixed batches. "Instead of making one big plan including a reactor, reactor will act from the 'Total Need'."
- Built-in programs cannot be overwritten. Editing one makes a copy, `.v2` by default, which the player can rename.
- The pad's empty program is the programming tutorial: the player is offered "auto-unload to storage if storage
  is less than 80% full" and writes it.
- The reactor's program as a list: nothing needed, do nothing; metal needed, make metal; else technical
  materials. The source is chosen by what storage holds. "This also embeds priority as a part of a program."
- "Let's prioritize the most efficient source by default."
- "The planner now will have to plan just for factories, it can assess that currently available (maybe even
  without looking at other jobs) stock will be enough to complete this job."
- The player can still order a stock of metal, for example on a reactor they see is underused. Keeping a level
  of metal automatically is a later program, not a setting.
- A factory's basic program makes components "for NEED, not for stock. It's up to the player to add the idle
  'stock up' program."
- Approach A (below).

## The projects

1. **The reactor runs on need (this document).** Real program words, factory-only planning, stock orders, an
   empty program on every pad.
2. **Writing programs.** The editor, read-only built-ins, named copies, and saving them.
3. **The pad tutorial.** The pad's words (storage fill, unload) and the guided first program.

Later, as programs the player adds: a factory that stocks parts while idle or waiting, and a reactor that
keeps a level of metal. Each project gets its own design.

## Non-goals

- Any editor, copy, rename or player-written program (project 2).
- Any word for a pad, or a pad that unloads by itself (project 3).
- A stocking program for either kind of room, or a "keep in storage" setting.
- A second built-in program for reactors.
- Solving double-booked **factory parts**, or two factories waiting on each other. Both stay as they are.
- Changing prices, recipes, speeds, or the changeover.

## Anti-goals

- A program whose text leaves out something the kernel does. If priority or source is decided anywhere but in
  the lines shown, the project has failed even if the vessel runs well.
- A reactor that stands still, or leaves something needed unmade, without saying why.
- Words that only this one program could ever use.

## Approaches

| | What it is | Trade-off |
|---|---|---|
| **A. Real program words (chosen)** | The kernel learns `need`, a comparison of stock to a number, and `make ..., fill` or `batch(n)`, and runs the text shown | Most work now. The editor, the pad and the later stocking programs reuse the words |
| B. One word | The program is `make what is needed`; source and priority live in the kernel | Much smaller. The interesting part is hidden, and mostly redone for the editor |
| C. Automatic jobs | The kernel creates and resizes reactor jobs from the total need, and today's programs run them | Least change to rooms. The program shown is not the thing deciding |

The owner chose A.

## What the player sees

```
REACTOR ALPHA                                      program  BASIC REACTOR
 WORKING 81%   CHANGING OVER 6%   WAITING FOR DELIVERY 13%

 when room is empty
   if need Basic Metals
     if Matter Mix >= 250 kg
       make Basic Metals from Matter Mix, fill             <- last choice
     else if Hydrogen >= 100 kg
       make Basic Metals from Hydrogen, batch(10)
   else if need Technical Materials
     if Matter Mix >= 250 kg
       make Technical Materials from Matter Mix, fill
   else if stock is ordered
     make ordered stock, batch(10)

 NEEDED
  Basic Metals                 6,240 kg   for 2 orders   1,150 kg BEING MADE
  Technical Materials             35 kg   for 1 order    BEHIND BASIC METALS
 STOCK ORDERED HERE
  Basic Metals #4              1,000 kg                  WHEN NOTHING IS NEEDED
```

```
NEW ORDER   10 BULKHEADS
 1  Components    3 runs    Factory Alpha  [change]
 2  Bulkheads    10 runs    Factory Alpha  [change]

 RAW MATERIALS
  Basic Metals   8,240 kg   IN STORAGE 2,000 kg · REACTORS MUST MAKE 6,240 kg
  Matter Mix    31,250 kg   IN STORAGE 12,000 kg · MINE MORE, OR WAIT ON HYDROGEN
```

```
LAUNCH PAD ALPHA                                   program  EMPTY
   (no instructions: you press UNLOAD)
```

Matter Mix is counted in whole runs: 6,240 kg of metal is 125 runs of 50 kg, at 250 kg each.

## Decisions

### 1. An order plans factory work only

> *Changed 2026-12-25 by `2026-12-25-tasks-book-their-material-design.md`:* an order plans no parts and has no list of
> raw materials. It says what its own task takes (its Decisions 1 and 8), and a need is what any task lacks (its Decision 3).

Planning lists factory jobs as it does today: one per recipe, makers first, each with its room, netted once
against free storage. It stops at anything a reactor makes. Those items, and mined and passively made ones,
become a list of **raw materials**: how much the jobs take, how much storage has free, and how much is left to make.

The check reads storage as it stands and **ignores other orders**. For raw materials that is safe, because
Decision 2 counts every order together. So a plan no longer warns that other orders count on the same raw
material. **The warning stays for factory parts** (designer's call): two orders counting on the same twelve
Components still leaves one of them waiting for parts nobody makes.

What is left to make is translated once into Matter Mix, so the player sees whether to mine:

| What is left to make | Matter Mix in storage | The plan says |
|---|---|---|
| nothing | | `IN STORAGE` |
| metal or technical materials | enough for all of it | `REACTORS MUST MAKE n kg` |
| metal | not enough | the same, and `MINE MORE, OR WAIT ON HYDROGEN` |
| technical materials | not enough | the same, and `MINING ONLY` |

None of these stops the order being approved. The choice between Matter Mix and hydrogen at approval goes
away, and so does choosing a reactor for an order's job. Estimated times leave the reactors out (designer's call): a
number that pretended to know when a shared reactor gets round to it would be wrong most of the time.

### 2. What "need" means

> *Changed 2026-12-19 by `2026-12-18-facility-programs-design.md`:* what facilities wait to load for jobs their
> own programs chose is need too, of any item, and a facility's own is left out when it asks (its Decision 5).

`need X` is true when **X still to make** is more than zero:

```
  what unfinished orders' factory jobs still take of X, for runs not yet called
- X free in storage
- X already being made, or on its way to storage
```

- Every order not held counts, whatever its rank. A held order's need is not counted until it is released.
- The third line counts every reactor's batch under way, so two reactors never both make the same metal.
  Reactors are asked in declaration order, and the second sees what the first has just called.
- Nothing is stored. Need is worked out from the orders and the storage each time a reactor asks, so it can
  never disagree with them after a cancel or a load.
- No order owns what is made. It goes to storage, and the first factory to call gets it, higher rank first, as
  the room programs spec has it (Decision 6).

This ends the double-booking of raw materials. If one order takes metal another counted on, the need is still
there and a reactor makes more.

### 3. The reactor's program

> *Changed 2026-12-19 by `2026-12-18-facility-programs-design.md`:* Basic Reactor does the same in rules, at
> most ten batches at a time where it once filled the room.

Every reactor starts on **Basic Reactor**, the program sketched above. Its behaviour, line by line:

- **The order of the lines is the priority.** Metal comes before Technical Materials. **The orders' rank does not
  reach the reactor** for needed material. While metal is needed, an evidence bot waits for its Technical Materials even from the top
  of the list. That is the starter program's visible weakness, and swapping two lines fixes it in project 2.
- **Matter Mix first, hydrogen second.** Per kilogram of metal, hydrogen takes five times the reactor time and ten
  times the energy.
- **The numbers are one run's input** (250 kg and 100 kg). A higher number for Matter Mix would strand stock
  that could be used. A higher one for hydrogen keeps a reserve, which is a choice for the player to make.
- **Hydrogen is used while a miner is away.** Today it is used only when the vessel cannot mine, or when it can
  pay for an order that Matter Mix cannot. `batch(10)` rather than `fill` is for this case: ten runs are 160 ticks, after which
  the reactor looks again and returns to Matter Mix. A full load would hold it for about 940 ticks.
- **Stock orders come last**, so they use a reactor nobody needs. They go ten runs at a time (designer's call; the
  conversation had `fill`), because a reactor full of hydrogen or Scrap would keep needed metal waiting for 900 to
  1,500 ticks.

`else if` is an `else` holding an `if`. When a line's reading is true and nothing under it can be made, the
lines after it are **not** tried; the reactor waits and says why (Decision 6).

### 4. The words

> *Changed 2026-12-19 by `2026-12-18-facility-programs-design.md`:* `when`, `make`, `fill` and `stock is
> ordered` are gone. Never making more than is needed is now the words `min(need, n)`.

| Word | Meaning |
|---|---|
| `need <item>` | Decision 2 |
| `<item> >= <n>` | That much of the item is free in storage |
| `stock is ordered` | This reactor has an unfinished stock order that is not held |
| `make <recipe>, fill` | As many runs as fit the room, **never more than needed** or than storage can pay for |
| `make <recipe>, batch(n)` | The same, and at most `n` |
| `make ordered stock, fill` or `batch(n)` | The recipe of this reactor's first stock order by rank, never more runs than it has left |

- "Never more than needed" is part of `fill` and `batch`, and the inspector says so where the word is explained.
  Without it, needing 50 kg of metal would spend 5,750 kg of Matter Mix. Needed kilograms are rounded up to whole runs.
- The kernel's own limits stay as they are: whole kits only, and never more than fits with one run's output.
- A number here belongs to the **program**. A room's own batch setting (`- +`) is shown only when the room's
  program uses it, which a reactor's does not.
- Programs stay data. The text the player reads is printed from the tree that runs. The loader refuses an unknown word, item or
  recipe, a fraction, a number below one, and a recipe the program's facility cannot run.
- A recipe the campaign has not unlocked is never made, and the reactor says so.

The words are general on purpose. "Nothing is needed and metal is below 2,000 kg" must be sayable later by
adding to them, and not by replacing them. `fill` outside a need will have to say what it fills up to; that is
project 2's to design.

### 5. Ordering a stock

The player can still order something a reactor makes. It means **make that much more**, whatever storage already
holds. The player picks the reactor and the recipe, so recycling Scrap into Basic Metals stays an ordinary
order, as today. Such an order:

- has one job, in the reactor chosen, which never moves;
- is worked when that reactor's program reaches `stock is ordered`, its stock orders by rank, none skipped;
- is complete when its runs are made and home. Factories may then use the metal, and the order stays complete;
- can be held, ranked and cancelled like any other (Decision 7).

This changes one thing: ordering 1,000 kg of metal with 2,000 kg in storage completes at once today, and will
make 1,000 kg (designer's call). Nobody orders metal to be told they have some.

Reactor goods can be ordered to storage only; an order sending them anywhere else is refused (designer's call). No
screen offers one today.

> *Built 2026-12-18, the same day (the owner):* **the player names the source**. As first built the composer offered
> only Scrap by name, and a plain `Basic Metals` left the source to planning, which chose once by what storage held
> and never again. The PRODUCE list now offers `Basic Metals from Matter Mix`, `from Hydrogen` and `from Scrap` and
> no plain `Basic Metals`. The order keeps that source to the end, waiting for it if it must: it is a manual
> instruction, where the reactor's program chooses for itself what it makes for a need. A good with one source keeps
> its plain name. The order list and `STOCK ORDERED HERE` show the source.

### 6. Every reason is said

> *Changed 2026-12-19 by `2026-12-18-facility-programs-design.md`:* its Decision 10 adds the waits a program can
> bring: `NOTHING TO DO`, `NO RULE LOADS THIS JOB`, `NAME A SOURCE TO LOAD`, and the factory that will make a
> missing part.

| Where | What it says |
|---|---|
| A factory short of metal a reactor is making | `NEEDS 300 kg BASIC METALS · BEING MADE` |
| A factory short of something a reactor will get to | `NEEDS 35 kg TECHNICAL MATERIALS · REACTORS ARE MAKING BASIC METALS FIRST` |
| A factory short of something no reactor can make now | `NEEDS 300 kg BASIC METALS · REACTORS NEED MATTER MIX` |
| A reactor with a need and no source | `NEEDS 250 kg MATTER MIX: MINING ONLY`, with `OR HYDROGEN` when a line would use it |
| A reactor with a stock order, busy with needs | on the order: `WAITING: ORDERS NEED THE REACTOR FIRST` |
| A reactor with nothing to do | `NOTHING NEEDED` |

Exact wording is the builder's, in the existing style. What each must tell the player is not. A reactor never
reads `NO ORDERS`, because it does not work for orders.

### 7. A batch under way is finished

Cancelling or holding a factory order changes the need at once, and a reactor sees it at its next empty moment.
The batch it has called for a need is **finished**, and its goods go to storage, where the next order finds them
(designer's call). Sending it back would save little: the material is raw and what it becomes is always usable.
Basic Reactor's longest batch for a need is 184 ticks.

A **stock order** owns its batch, so holding or cancelling it works as today: the run in progress finishes and the
rest of the material goes back.

Changing a reactor's program takes effect when it is next empty, as today.

### 8. Every commandable facility has a program, of its own kind

> *Changed 2026-12-19 by `2026-12-18-facility-programs-design.md`:* the player clones, renames and writes
> programs of each kind, and any may have no rules.

- Content says which kind of facility a program is for: factory, reactor or pad. The first for each kind is what
  that kind starts on. A facility can only be given a program of its kind.
- **Factories** keep Basic and Full Load, unchanged. Basic makes what its orders' jobs need and nothing for
  stock. Their jobs, ranks, batch setting and waits are as they are today.
- **Reactors** have Basic Reactor. Full Load is no longer offered to them, because `fill` does its work.
- **Pads** have Empty. It has no steps and no words yet. The player presses UNLOAD, as today. The inspector shows
  it so that the place a program goes is already there for the tutorial.
- **The hydrogen extractor has none.** The GDD's rule that no program may touch it stands.

## What goes away

- Reactor jobs in an order's plan, the reactor picker on them, and the choice of source at approval.
- The double-booking warning for raw materials.
- The reactor's batch setting, and Full Load on reactors.
- Known issue "Very large hydrogen-fed orders take days" (finding 3), in the form it has: no order is tied to
  hydrogen any more. A vessel that cannot mine is still slow.

## What stays, knowingly

- Two orders counting on the same factory parts, and two factories waiting on each other (finding 1). A reactor
  uses nothing a factory makes to order, so it is never part of such a loop.
- A full storage stops reactors as it stops everything (finding 2).
- The room programs spec's remedy for those: cancel and order again.

## Documents, saves and the demo

- **GDD §5.8** is amended: orders plan factory work, reactors run on need, and stock orders.
- The room programs spec gets a note at each Decision this one changes. The nested `CLAUDE.md` files for the
  kernel, content, shell model, replay and Operations are updated with the code.
- **Saves move to version 8**, and version 7 is refused, with no upgrader. No released build has written a player save.
- **The demo's checkpoints are re-recorded.** Its production times will change, mostly the evidence bot's beat,
  whose reactor today calls one kit at a time. The times are reported to the owner, not tuned.
- **The replay experiments** are history, as before. Scripts that order reactor goods keep working as stock orders.

## How we know it works

1. **Random play** passes on both vessels: at every tick no material appears or vanishes, nothing is over full,
   and everything standing still names a cause from this document. It needs no cancel-and-reorder for raw materials.
2. **Two orders counting on the same metal** both finish with no help from the player. This is a named test,
   and so is each of these:
3. An order placed with no Matter Mix and no miner is made from hydrogen; when Matter Mix lands part way, the
   reactor returns to it after the batch in hand.
4. Two reactors with one need never make more than it, beyond rounding to whole runs.
5. Technical Materials wait while metal is needed and are made as soon as it is not, and the factory waiting
   for them says which comes first.
6. A stock order waits for needs, then completes, and makes its full amount whatever storage holds.
7. Saving and loading in the middle of a reactor's batch changes nothing that follows.
8. **The unfinished vessel** still builds Pad 1 and flies its first miner within 600 ticks, and finishes all four
   slots in every first-choice run.
9. **The owner plays ten minutes** and can say why the reactor is making what it is making.

If 8 fails, the result goes to the owner before any tuning. The long runs (2,000-seed random play, the full
first-choice set, a rehearsal) are started only when the owner says so.

## Left to the builder

- Names of types, files and commands.
- How a reactor's batch is represented without an order's job behind it. Whatever it is must be saved, belong
  to no order, and leave the material ledger and the hauls working as they do.
- How need is kept fast enough, provided it is worked out from state and never saved.
- The JSON form of the new words, in the style of `programs.json`.
- How `WILL OVERFILL STORAGE` counts the reactor's share.
- Exact layout and wording, within the existing style.
- The order of the work, except that random play on the new kernel comes before any screen, as last time.

## What came out differently

The decisions above are what was built, with these additions. They are the build's rulings, not the owner's.

- **A reactor stopped at a locked recipe says so and counts as stuck**: a factory waiting for it reads
  `REACTORS ARE STOPPED BY A LOCKED RECIPE`. The lines after the locked one are not tried.
- **More is said than Decision 6 lists.** A reactor with no source adds `ON THE WAY` or `STORAGE IS FULL`, a raw
  material with nothing in storage reads `NONE IN STORAGE`, and goods going home to a full storage read
  `STORAGE IS FULL` for every item.
- **Raw materials are left out of a plan's warnings**, since each has a line of its own, and the inspector's build
  quote lists them in full where COST showed only storage's share.
- **The NEEDED list shows every order's needs on every reactor**, because need is shared.
- **A reactor's card** on the base graph reads `1 STOCK ORDER`, or nothing, where a factory's reads its jobs.
- **A policy that never stops ordering starves Technical Materials and stock orders.** Decision 3 chose metal
  first; the replay of `e1-b-urgent.json` under `replenishment` shows how far it goes
  (`docs/known-issues.md`).
- **The demo's evidence bot beat is 413 ticks**, from 709. Nothing was tuned.
- **Three pinned random-play sessions were removed**: seeds 6, 150 and 171 no longer reach the cases they pinned.
- Not run, and the owner's to ask for: the 2,000-seed random play, the full first-choice set, an export and a
  rehearsal. One first choice (reactor_b, attentive) was played and finished all four slots by tick 9,703.
