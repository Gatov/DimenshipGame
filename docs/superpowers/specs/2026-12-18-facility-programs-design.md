# A Program Belongs to Its Facility, and the Player Can Write It — Design

Date: 2026-12-18
Status: Approved by the owner, 2026-12-18. Built for facilities (stage 1), 2026-12-19. Built for mining bots (stage 2),
2026-12-21, by `2026-12-20-mining-bot-programs-design.md`.
Follows: `2026-12-18-reactor-program-design.md` ("the reactor spec") and `2026-12-16-room-programs-design.md`
("the room programs spec"). This document replaces the words of both, and is the first spec's project 2,
"Writing programs". Anything it does not mention stays as those documents have it.

## Goal

The player picks a facility, sees the programs that fit it, and edits the one it runs. A program speaks about
the facility running it, called `this`, and about nothing else it could command. What the player reads is what runs.

## Why

- **One place governs a facility.** Today the Programs screen is one mixed list of mock programs whose blocks may
  command any facility, and none of them runs. The programs that do run cannot be edited.
- **The batch size, the priority and the source belong in the text.** Some are still settings or hidden limits.
- **Programs can work together without naming each other.** One facility's shortage becomes NEED, and whoever's
  program answers that need fills it.

## Source material

The owner, 2026-12-18, in conversation:

- "We should be able to select the target, and it will show us programs that are applicable." `this` is the
  instance, as Factory Alpha is an instance of the class Factory. "All actions should be targeting this facility."
- A request for material counts as a NEED until it is fulfilled.
- Programs are named and shared. "If user wants to run program F.A on Factory B, he sets the program and makes a
  clone (getting F.A v2), then he can rename it to F.B."
- A program's request for something a factory makes is answered by "any factory whose program answers need".
- "If NEED Metals > 0 then Product = Metal, Batch = MIN(NEED Metal, 10)." The factory converts kilograms to batches.
- Two rules: the first sets this facility's job and "decides how much we will do"; the second loads for it and
  is skipped when the job needs nothing. "Load is the request."
- Later, "with discovered verbs or technique", an advanced program loads while the factory works and adds to the batch.
- The screen: the target list on the left. A button on the facility card opens "the exact facility and the program".
- A bot's program is chosen at launch, for each bay, with a default for its type. "We will tune up the bots
  programs other time."
- One language, words first, in two stages: facilities, then bots.

## Stages

1. **Facilities (this document).** Two steps, each working by itself:
   1. *The words.* The kernel runs the new language, the built-in programs are written in it, and the inspector shows it.
   2. *The screen.* Targets, editing, clone, rename, the card button, and saving what the player wrote.
2. **Bots.** A design of its own. Until then the Evidence Bot keeps the editor it has (Decision 9).
   *Built for the Extraction Bot, 2026-12-21* (`2026-12-20-mining-bot-programs-design.md`): its programs are written on
   this screen in the same language, with RETURN and TARGET rules, and each bay flies the one picked at launch. The
   Evidence Bot keeps its uploaded mission.

## Non-goals

- A bot program that runs on a mission, and choosing one at launch (stage 2; built since, by
  `2026-12-20-mining-bot-programs-design.md`).
- Loading while the facility works, a second job waiting behind the first, or adding to a job. These are for the
  advanced program above. The job's size must be able to grow later without changing what exists.
- The guided pad tutorial, and found, corrupted or limited programs.
- A program that commands another facility, a line, or an order.
- Priority numbers, cooldowns, AND and OR. The order of the lines is the priority, and an `if` inside an `if` is AND.
- A save button. The save format carries programs (Decision 8), but the game still has no way to save (#87).
- New recipes, prices or speeds.

## Anti-goals

- A program whose text leaves out something the kernel does.
- A facility that stands still without saying which line, or which missing line, is the reason.
- A half-finished edit that runs.

## Approaches

| | What it is | Trade-off |
|---|---|---|
| **A. One language, words first (chosen)** | The kernel learns the new words and runs the built-in programs in them. The screen then edits those same programs | Nothing can be edited until the second step |
| B. Editor first, on today's words | Clone and edit `when / get / make`, change the words later | Soonest to edit. The blocks are built twice, and programs written in between need converting |
| C. Connect the mock | The screen keeps its blocks and translates them for the kernel | Reuses most screen code. Two forms of every program, which can drift apart |

The owner chose A.

## The built-in programs

```
BASIC  (factory)                             BASIC REACTOR
RULE 1: JOB                                  RULE 1: JOB
if this has no job                           if this has no job
  if this has ordered work                     if need Basic Metals > 0
    job = next ordered work, 1                   job = Basic Metals, min(need, 10)
  else if need Components > 0                  else if need Technical Materials > 0
    job = Components, min(need, 5)               job = Technical Materials, min(need, 10)
                                               else if this has ordered work
RULE 2: LOAD                                     job = next ordered work, 10
if job needs material
  load what job needs                        RULE 2: LOAD
                                             if job needs material
FULL LOAD  (factory)                           if job is ordered work
As Basic, with                                   load what job needs
    job = next ordered work, all               else if storage has Matter Mix for 1 batch
                                                 load Matter Mix for job
EMPTY  (launch pad)                            else if storage has Hydrogen for 1 batch
(no rules: you press UNLOAD)                     load Hydrogen for job
```

A pad program the player can write:

```
RULE 1: UNLOAD
if storage is < 80 % full
  unload this
```

## Decisions

### 1. A program is a list of rules for one type of facility

> **Since 2026-12-21:** a rule has no kind (`docs/superpowers/specs/2026-12-21-named-rules-design.md`). It is a name and a
> body; what a rule may hold is the program's type's, every rule runs top to bottom once a cycle like statements, a later
> action overwrites an earlier one, and `exit` ends the run. What follows is the decision as it was taken.

- Types are factory, reactor and launch pad. A facility can run only a program of its type.
- A rule is of one kind: **JOB** or **LOAD** for a factory or a reactor, **UNLOAD** for a pad. A rule takes only its
  kind's actions, and is a small tree of `if`, `else if` and `else`.
- Every rule is read every tick, JOB rules first. Within a kind, rules are read in the order listed and the first
  action reached wins; the rest of that kind are not read that tick.
- A condition that is true and leads to nothing possible is not left for its `else`, as today.
- `this` is the facility running the program. A program never names a facility.

### 2. A job is what the facility is doing now

> *Changed 2026-12-25 by `2026-12-25-tasks-book-their-material-design.md`:* what a job line sets is a task that lasts
> while its line is reached, and books its material before it loads (its Decisions 2 and 5).

A job is a product and a number of batches. One batch is one run of a recipe.

- A job **starts with its load**. Until something is loaded for it, it is only *waiting*, and the JOB rules choose
  again every tick. So a waiting job never goes stale when an order is cancelled or a need is met.
- Once loaded, a job is never swapped, cut or added to by the program. It ends when its batches are made and put down.
- **A load happens once for a job**, and cuts the job to what it brought. Asked for 10 batches with material for 8,
  the facility does 8, and the rest is still a need. A job never waits half done for material.
- The kernel's own limits stay: whole batches only, and never more than fits beside one batch's output.

**"Job" changes meaning.** Today it is one line of an order (`COMPONENTS, 3 RUNS`). The screens call that **ordered
work** from now on, so a facility does not have jobs and a job at once. Names in the code are the builder's.

### 3. How much: kilograms become batches

`min(need, 10)` is the product's need turned into batches and rounded up, or 10 if that is less. Needing 30 kg of metal is
1 batch of 50 kg. Where a product has several sources, a batch of each makes a different amount (50 kg from Matter
Mix, 20 kg from Hydrogen), so the number is worked out when the source is known, at the load.

Today's hidden rule, "never more than needed", goes away: it is the word `min(need, n)`. `job = Bulkheads, 2` makes
two whatever is needed, which is how a player stocks up.

### 4. The source is what is loaded

`load what job needs` works when there is one way to make the product, or when an order has fixed the source. For a
product with several sources a LOAD rule names the material: `load Matter Mix for job`. That fixes the recipe for the
whole job, and the next job chooses again. Naming Scrap is allowed, since the player asks for it by name.

**An order's own source stays a manual instruction.** Basic Reactor therefore loads ordered work by
`load what job needs`, before it looks at what storage holds. If that source is missing, the order waits for it.

### 5. What counts as NEED

> *Changed 2026-12-25 by `2026-12-25-tasks-book-their-material-design.md`:* orders ask for factory parts as for anything
> else, and a facility sees what its own tasks lack (its Decision 3).

NEED for an item is what is asked for, less what is free in storage, less what is already being made or on its way
to storage. It is worked out each time and never saved. Asked for are:

- **What ordered work takes, for things reactors make.** As today: every order not held, in full.
- **What a waiting job lacks, when no order asked for that job.** All its batches' materials, whatever makes them. This is new.
  A waiting job whose source is not chosen yet asks for nothing, because what it would take is not known.

Ordered work's *factory parts* are not counted, because the order already planned them. Making them for need as well
would make them twice. For the same reason, parts being made for an order are not counted as on their way for a need.

**A facility does not see its own waiting job in NEED.** A lone factory stocking Bulkheads must say itself that it
makes Components first, with a line above: `if storage has Components < 8`. Without this rule it would choose
Components because Bulkheads lack them, then lose the reason for Components, and swap between the two every tick.

Facilities with ordered work choose and load first, by the orders' rank, and the others follow in the vessel's fixed
order. Each sees what the ones before it have taken and started, so two reactors never both make the same metal.

### 6. The words

| Condition | True when | For |
|---|---|---|
| `this has no job` | nothing is loaded, being made or waiting to be put down | factory, reactor |
| `this has ordered work` | an order not held has unfinished work here | factory, reactor |
| `need <item> <compare> <n>` | Decision 5 | factory, reactor |
| `job needs material` | there is a job and nothing has been loaded for it | factory, reactor |
| `job is ordered work` | the job came from an order | factory, reactor |
| `storage has <item> for <n> batches` | enough is free for n batches of the job, made from that item. Never true if the job cannot be made from it | factory, reactor |
| `storage has <item> <compare> <n>` | that much is free in Resource Storage | all |
| `storage is <compare> <n> % full` | Resource Storage's fill | all |

| Action | Meaning | For |
|---|---|---|
| `job = <product>, <size>` | size is `n` or `min(need, n)` | factory, reactor |
| `job = next ordered work, <size>` | the first by rank, never skipped. Size is `n` or `all`, never more than is left | factory, reactor |
| `load what job needs` | Decision 4 | factory, reactor |
| `load <item> for job` | Decision 4 | factory, reactor |
| `unload this` | what the UNLOAD button does, and nothing while the pad is empty or already unloading | pad |

- Compare is one of `<`, `<=`, `=`, `!=`, `>=`, `>`. Amounts are in the item's own unit, whole numbers only.
- Every value is picked from a list or is a bounded number. Nothing is typed as free text but a program's name.
- A product is anything the type can make that goes to Resource Storage. **Bots are left out**: a bot needs a place in
  the hangar, which only an order reserves.
- A locked recipe's product is not offered. A program that reaches one makes nothing and says so, as today.
- The words `when`, `get`, `make`, `fill`, `total_needed` and `stock is ordered` are gone.

### 7. The batch setting goes away

The inspector's batch `- +` setting is removed, because the number is now in the text. Two factories that should
differ run two programs. Between the two steps of this stage the player can only choose Basic or Full Load.

### 8. The player's programs

- **Built-ins are locked.** Editing one makes a clone and edits that.
- **A program is shared.** Editing it changes it for everyone running it, and the screen shows `RUN BY` with their names.
- **CLONE** copies the program under the next free number: `F.A` gives `F.A v2`, and `F.A v2` gives `F.A v3`. If the target runs
  the program being cloned, it runs the clone from then on. Others keep the original.
- **RENAME** works on the player's own programs. A name is 1 to 24 characters and unique within its type.
- **DELETE** works on the player's own programs that nobody runs, with two presses, as EJECT does.
- **Edits are a draft until APPLY.** A draft that is incomplete cannot be applied, and the block at fault is marked
  with the reason. REVERT drops the draft. A draft survives leaving the screen.
- **A change takes effect when the facility next has no job.** The job in hand finishes as it was set.
- The player's programs are saved with the campaign, as the fourth tier of the data model has it: their own ids with the
  `user:` prefix, checked on load as content is. A saved program naming something the catalog has lost is reported, as
  other drift is. Saves move to version 9 and version 8 is refused, with no upgrader.

### 9. The screen

```
TARGET                        F.A  [RENAME] [CLONE] [DELETE]   RUN BY: FACTORY ALPHA     BLOCKS FOR A FACTORY
 FACTORIES                    ------------------------------------------------------      this has no job
  [Factory Alpha      F.A]    RULE 1  JOB                                                 this has ordered work
   Factory Beta       F.B      IF this has no job                                         need [item]
 REACTORS                        IF this has ordered work                                 storage has [item]
   Matter Reactor A   Basic        JOB = next ordered work, [1]                           ...
 LAUNCH PADS                     ELSE IF need [Components] [>] [0]                        JOB = [product], [size]
   Launch Pad Alpha   Empty        JOB = [Components], min(need, [5])                     LOAD what job needs
 BOTS                         RULE 2  LOAD                                                ...
   Evidence Bot               IF job needs material
PROGRAMS FOR A FACTORY             LOAD what job needs
   Basic          BUILT-IN    [+ ADD RULE]
  [F.A             RUNNING]
   F.B        FACTORY BETA    [APPLY]  [REVERT]
 [+ NEW PROGRAM]
```

- Picking a target selects the program it runs. Picking a program only shows it; **RUN ON FACTORY ALPHA** sets it.
- Only blocks for the target's type are offered, and a rule accepts only its own kind's actions.
- The line the present job came from is marked while the target runs the program shown, as the inspector marks it today.
- An unbuilt facility is listed dim as `NOT BUILT` and cannot be picked. The Hydrogen Extractor is not listed.
- A new program starts with an empty JOB rule and a LOAD rule holding `load what job needs`; a pad's with an empty UNLOAD rule.
- **The button.** A built facility's card on the Base Graph and its inspector both have a button naming its program
  (`PROGRAM: F.A`). It opens this screen with that facility and that program selected. In the inspector it replaces
  CHANGE, so a program is chosen in one place. The inspector still shows the program's text.
- **The Evidence Bot** is a target with the editor, blocks and Corridor Watch program it has today, marked as a preview.
  The demo's lesson, its hints and the autopilot work as before. The Extraction Bot joins the list in stage 2, since it has
  nothing to show yet.
- The mock's other three programs, which could command any facility, are removed with their blocks.

### 10. Every reason is said

The waits of the reactor spec's Decision 6 stay. Added, with exact wording left to the builder:

| Case | It says |
|---|---|
| A factory's program came to no job | `NOTHING TO DO` (a reactor keeps `NOTHING NEEDED`) |
| A job, and no LOAD rule reached for it | `NO RULE LOADS THIS JOB` |
| `load what job needs` for a product with several sources | `NAME A SOURCE TO LOAD` |
| A waiting job short of a factory part | `NEEDS 8 COMPONENTS`, and `NOBODY IS MAKING THEM` or `BEING MADE` |

`NOBODY IS MAKING THEM` is for a part that is neither being made nor answered by a line in any other built factory's
program. If a line would answer it and that factory is busy, the wait names the factory that will get to it.

### 11. What stays, knowingly

- Two orders can still count on the same factory parts, and one then waits.
- Storage belongs to everyone, so a program can take parts an order counted on.
- Technical Materials still wait while metal is needed under Basic Reactor. The player can now swap the two lines.
- A program can stock without limit and fill storage. That is the player's program doing what it says.

## Documents, saves and the demo

- GDD §5.8 and its glossary are amended: rules, job, ordered work, load, and who may write programs.
- `programming.md` gets a note: one program governs one facility; array-wide controllers are set aside.
- The two earlier specs get a note at each Decision this one changes, and the nested `CLAUDE.md` files follow the code.
- The demo's checkpoints are re-recorded. A reactor's Matter Mix batches are now at most 10 where they filled the room, so
  production times may move. They are reported to the owner, not tuned.
- The replay tool must still be able to play at a batch of 1 and of 5, which its measurements compare.

## How we know it works

1. Random play passes on both vessels: no material appears or vanishes, nothing is over full, and everything standing
   still names a cause.
2. With only built-in programs, orders finish as they do today. The unfinished vessel still flies its first miner within 600
   ticks and finishes all four slots.
3. A factory whose program stocks Bulkheads lacks Components, another factory makes them for that need, and neither
   makes more than was asked beyond rounding to whole batches. With no such line anywhere, it says nobody is making them.
4. Components for an order are never made twice.
5. A reactor short of Matter Mix uses Hydrogen for one job and goes back when Matter Mix lands.
6. Swapping two lines of a cloned Basic Reactor makes Technical Materials first.
7. The owner's own steps: set F.A on Factory Beta, clone it, rename it to F.B, edit it. Factory Alpha still runs F.A unchanged.
8. The pad program above unloads a landed craft with no press.
9. A save and load in the middle of a job and of a waiting job changes nothing that follows, and keeps the player's programs.
10. The button on a card opens that facility and its running program.
11. The demo plays through to its end, with the Corridor Watch lesson unchanged.

The long runs (2,000-seed random play, the full first-choice set, an export and a rehearsal) are started only when the owner says so.

## Left to the builder

- Names of types, files and commands, and the JSON form of the words.
- How a waiting job is kept. It must be in the save, since another facility's next choice depends on it.
- How the mock's editor code is reused for rules the kernel runs. The kernel's records are the only form of a program.
- How the card's button stays easy to press when the graph is zoomed out.
- The least and greatest value of each number, and how many rules and lines one program may hold.
- Exact layout, wording and colours, within the existing style.

## What came out differently

- **+ ADD RULE** is one button per kind of rule, `+ ADD JOB RULE` and `+ ADD LOAD RULE`, or `+ ADD UNLOAD RULE` for a pad.
- An `ELSE IF` has **MOVE UP**, which changes places with the choice above it. Swapping a reactor's two materials had no
  single gesture without it.
- Undo still works after APPLY.
- The Evidence Bot has Corridor Watch and no + NEW PROGRAM, since nothing would read a second one.
- The card's button is one text row tall, because a full-size one made the card outgrow its cell. The inspector's is
  full size, and stands in place of the PROGRAM row.
- The demo's evidence bot beat takes 422 ticks where it took 413.
- An order avoids a facility whose program takes no ordered work, unless the player picks it. That facility says
  `NO RULE TAKES ORDERED WORK`, and the order and the plan name it. Decision 10 had no words for it, and the order
  waited beside a facility that read NOTHING TO DO.
