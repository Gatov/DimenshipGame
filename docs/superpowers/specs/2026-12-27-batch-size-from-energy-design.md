# A Run Makes as Much as Its Machine Has Power For: Design

Date: 2026-12-27
Status: Approved by the owner and built, 2026-12-27; what moved is in `docs/reviews/2026-12-27-batch-size-measurements.md`. The rule, the wait and hydrogen's place in the rule are the owner's. Decisions marked
**my call** were proposed by the session that wrote this, and the owner asked for the plan with them in it. The plan is
`docs/superpowers/plans/2026-12-27-batch-size-from-energy.md`.

## Goal

A facility's run takes a fixed time and makes anything from one piece up to a maximum. The maximum is worked out from the
energy a piece takes and the energy the machine delivers in a run, and is written nowhere.

- **Sizes are in pieces and kilograms.** `need Components > 0` and `job = Components, min(need, 4)` count the same thing.
- **Nothing is made that nobody asked for.** Four Components can be made without making sixteen.
- **A small run wastes time and nothing else.** That is a waste the player can see, and can program away.
- **A small, delicate product has a small maximum for a reason the player can read**: it takes a lot of energy.

## Source material

The owner, 2026-12-27, in the conversation about what the central computer is for:

- "Why 1 component is 16?" A program's `1` means one run, and one run makes 16.
- "The batch size is the maximum the factory can produce in one run. The batch, be it 1 or max_batch_size, takes the same
  time, but different resources."
- "The max_batch depends on the product, it should be calculated. For example by power consumption or materials volume. Power
  consumption per item or kg could be easily justified by the production line and it will be easier to justify small maxbatch
  of tiny but very delicate/complex products"
- When a factory is asked for 16 and has material for 10: "yes, it should wait".
- "Don't make exceptions for hydrogen, we will have a round of tuning later"

In the repository:

- `dimenship/content/catalog/schematics.json`: a recipe states what one run takes and makes, its work and its energy.
- `docs/superpowers/specs/2026-12-18-facility-programs-design.md`: what a job's size means (`JobSize`), and that a load takes
  the whole task off the list.
- `docs/superpowers/specs/2026-12-25-tasks-book-their-material-design.md`: a task is so many runs of one recipe, and what it books.
- `docs/superpowers/specs/2026-12-25-bot-equipment-and-robotics-design.md`, Decisions 8 and 9: a bot's recipe is worked out from its parts.
- `docs/design/production-scheduling.md`, section 3, dropped a "separate variable-batch system", because fixed runs between
  costly changeovers already reward grouping work. **This spec reverses that row.** The reasons are under *Approaches*.

## What is there today

- **A run is whole or not at all.** `press_components` takes 80 kg of Basic Metals and makes 16 Components. An order for 20
  makes 32, and a lack of 4 makes 16.
- **A program's sizes are runs**, while its questions are pieces or kilograms. `min(need, 5)` is up to 80 Components.
- **A recipe has two costs**: work, which sets its time, and energy. They are independent on paper. In the shipped content
  **energy is three times the work** in every recipe, frame and fitting, with two exceptions: metal from void dust (six times)
  and the Emergency Dust Collector's own recipe.
- **So a factory or reactor at work draws 300 a tick whatever it makes**, but for metal from void dust, which draws 600. Every
  ordinary run is 2,400 energy over 8 ticks.

## Approaches

| | What it is | Trade-off |
|---|---|---|
| A. Say `1 run` in the text | The words change and nothing else | Cheapest. A lack of 4 still makes 16, and the player still has to know what a run makes |
| B. A maximum written on each recipe | Content says 16, 4 and 1 | Any number can be chosen, so none has a reason, and an upgrade has to know every recipe |
| C. The maximum from volume | A run is what fits in the machine | Storage already limits what a facility can load. Two limits of one kind make "why is it 16?" hard to answer |
| **D. The maximum from energy (chosen, the owner's)** | A piece takes energy, and a machine delivers so much in a run | One number a recipe, one a machine. Recipes, bots and refits follow one rule |

**Why the dropped row is worth reversing.** Changeovers do reward grouping, but the waste they cause is hard to see from
inside a program. Here the waste is one number on one line, and changing it is the first improvement a player can make.
Small runs also have a use of their own: they draw less power (Decision 5), so they fit when a full run does not.

## Non-goals

- **One queue for the vessel, and storage that asks for parts.** That is the next project, and its rules are written in this one's units.
- **Micro-cores**, the central computer's load, which comes after it.
- **Upgrades.** Decision 9 says only which numbers they will have to move.
- **Balance.** Recipes are restated and not retuned. Times that move are reported. The owner tunes later, in one round.
- **New recipes, or a program that ships with a small size.** No shipped factory program makes parts today.
- **A limit on run size for queued work**, such as "make this order in runs of 4".

## Anti-goals

- A run shorter than its program asked for that the player cannot explain.
- A maximum the player reads in one place and the kernel works out in another.
- Leftovers from rounding that nobody asked for, beyond one lot (Decision 2).
- Two units for one amount in one program.

## Decisions

### 1. A machine has a run: how long it takes and how much energy it delivers

A producing facility archetype states two numbers in place of `workRatePerTick`:

| Facility | `runTicks` | `runEnergy` | Draw at a full run |
|---|---:|---:|---:|
| Factory | 8 | 2,400 | 300 a tick |
| Matter Reactor | 8 | 2,400 | 300 a tick |
| Emergency Dust Collector | 60 | 3,650 | about 61 a tick, as today |

- Both are required, whole and positive on an extractor, a reactor and a factory. Both are refused on a mission dock, which
  makes nothing, as `craftHold` is refused everywhere else.
- **Work goes.** `effortPerRun` leaves the recipes and `work` leaves frames and fittings, since energy alone now says how long
  a job takes. `WorkAmount`, `workRatePerTick` and `WorkRatePermille` go with it (**my call** for the last: nothing has ever
  moved it, and state is not declared ahead of what uses it).

### 2. A recipe is written for one lot

A **lot** is the least of a product that can be made at once. A recipe's `output`, `inputs` and energy (`energy`, which was
`energyPerRun`) are one lot's.

| Recipe | One lot | From | Energy | Full run | Today's run |
|---|---|---|---:|---|---|
| Component | 1 | 5 kg Basic Metals | 150 | 16 | 16 |
| Robot Module | 1 | 4 Components, 0.25 kg Technical Materials | 600 | 4 | 4 |
| Robot Frame | 1 | 4 Robot Modules | 2,400 | 1 | 1 |
| Bulkhead | 1 | 800 kg Basic Metals, 4 Components | 2,400 | 1 | 1 |
| Construction unit | 1 | as today | 4,800 | 1, in 16 ticks | 1, in 16 ticks |
| Basic Metals from Matter Mix | 1 kg | 5 kg Matter Mix | 48 | 50 kg | 50 kg |
| Technical Materials from Matter Mix | 25 g | 5 kg Matter Mix | 48 | 1.25 kg | 1.25 kg |
| Basic Metals from Scrap | 0.9 kg | 1 kg Scrap | 30 | 72 kg | 72 kg |
| Basic Metals from Void Dust | 1 kg | 5 kg Void Dust | 480 | **5 kg** in 8 ticks | 20 kg in 16 ticks |
| Void Dust (the collector) | 20 kg | nothing | 3,650 | 20 kg | 20 kg |

- **Every price, yield and energy per kilogram or piece is what it was.** Only void dust's time and draw change (Decision 8).
- **Why a lot and not always one unit:** 80 kg of Scrap makes 72 kg, so one kilogram of metal would take a fraction of a gram
  of Scrap, and the kernel has no fractions. A lot is the smallest amount whose numbers are whole.
- **An amount is rounded up to whole lots.** For anything counted in pieces a lot is one piece, so nothing is left over.
- **The player never reads the word.** It is the code's and the content's. Screens say pieces, kilograms and runs.
- A countable product's lot is a whole number of pieces, and the loader refuses any other.

### 3. The full run is worked out, in one place

```
lots in a full run = runEnergy / energy of one lot, rounded down, and never less than 1

ticks of a run     = runTicks, for a run whose energy is runEnergy or less
                   = its energy x runTicks / runEnergy, rounded up, for one lot that takes more
```

- **A product too big for one run takes longer.** A construction unit takes 4,800, which is twice a run's energy, so it takes 16
  ticks, as today. It is still one run: one start, one output, one line in the log.
- **Bots follow the same rule**, with the energies they have. The first miner is 4,800 and takes 16 ticks, and the evidence bot is 7,200 and
  takes 24, as today. One bot is one lot, a job is for one bot, and its full run is 1 however little energy it takes. A refit that only
  takes parts out takes none, so nothing may divide by a bot's energy. A recipe's, a frame's and a fitting's must be positive.
- **A run is never shorter than `runTicks`.** So a refit that only changes a light part takes 8 ticks where it took 2 to 6, or
  1 for a refit that only takes parts out. This is the one time that gets longer besides void dust's, and it follows from
  "takes the same time".
- `JobRecipe` answers both questions, from a job and an archetype, and nothing else does. The kernel, the planner's estimate, the wait's
  text and the screens all ask it.

### 4. A job's size is an amount, or a number of full runs

A size in a program is one of these:

| Written | Means |
|---|---|
| `job = Components, 4` | 4 Components |
| `job = Components, min(need, 4)` | What is needed, and at most 4 |
| `job = Components, 2 full runs` | 32 today, and more after an upgrade that makes the run bigger |
| `job = Basic Metals, min(need, 10 full runs)` | What is needed, and at most 500 kg |
| `job = next queued work, 1 full run` | Of the first queued task, one full run or what is left of it |
| `job = next queued work, all` | All that is left of it |

- **A job bigger than a full run is made in several**: 20 Components are a run of 16 and a run of 4. The short run comes last.
- **Queued work takes only full runs or `all`.** The program does not know what the queue will hold, and "4" of a Bulkhead and
  of Basic Metals are different things.
- **`full runs` is there for two reasons.** A reactor's program does not know its source until it loads, so ten full runs is 500 kg from
  Matter Mix and 50 kg from Void Dust, and the reactor looks for rock again after ten runs, as today. And a program
  written in full runs grows with the machine, while one written in pieces has to be edited. That difference is wanted.
- **The bounds** are 1 to 99 full runs, as today, and 1 to 1,000,000 pieces or kilograms, which is what a question about an amount may hold already.
- `1 full run` is the default size of a new `job` block. The block's unit is a choice beside its number (**my call**).

### 5. Time is fixed, and material and energy follow the amount

- A run of 4 Components takes 8 ticks, 20 kg of Basic Metals and 600 energy, and draws 75 a tick where a full run draws 300.
- The charge is still cumulative over the run's ticks, so a finished run has drawn exactly its energy and no remainder is lost.
- **So a small run can go on where a full one cannot.** Power is still granted or refused whole, each tick. A facility never makes
  its run smaller by itself: that would be a rule no line of the program says.
- The standing draw does not change.

**What a size of 1 costs.** The first slot's six Bulkheads take 24 Components. One factory makes them in 2 runs or in 24: 16
ticks of work or 192. The real difference is larger, because a job is loaded for on its own and the program does not run while the
facility works, so 24 jobs are also 24 trips from storage.

### 6. A run waits for all the material it was asked for

A facility asked for 16 Components, with metal for 10, waits. It starts a run smaller than a full one only when a smaller amount was
asked for, or when it is the last of a job.

Precisely, with a job of an amount `A` and `F` lots in a full run:

1. The **first run** is `A` or `F`, whichever is less. If what is set aside for the task does not cover it, nothing is loaded.
2. If all of `A` is covered and fits, all of it is loaded.
3. Otherwise as many full runs as are covered and fit are loaded, and the short run at the end is left for later.

- **This is the rule today, read in the new sizes.** Today a run is whole or does not start.
- **What it says** is what is missing, as today: for queued work what the first run lacks, `NEEDS 30 kg BASIC METALS · BEING MADE`, and for a job
  its program chose what all of it lacks, since that is what its task books.
- **Waiting does not stop the vessel.** What a task lacks is need, so a reactor makes the missing metal. Material goes to the
  top of the ranking first, so two tasks never hold half a run each while both wait for the same item.
- **A program that wants to start small says so**, for instance with `min(need, 4)`.
- `job lacks material` is true when what is set aside is less than the first run.
- `storage has Matter Mix for 1 batch` becomes `storage has Matter Mix for 1 run`, and asks about this job: enough for `n`
  full runs of it, or for all of it when it is smaller. So a need of 10 kg of metal is met from 50 kg of Matter Mix, where
  today it asks for 250.
- A program's task that loads part of what it asked for still goes whole, and the rest is need again, as today.

### 7. The shipped programs do what they did

```
BASIC                                        BASIC REACTOR
CHOOSE A JOB                                 CHOOSE A JOB
if this has no job                           if this has no job
  if this has queued work                      if this has queued work
    job = next queued work, 1 full run           job = next queued work, 10 full runs
                                               else if need Basic Metals > 0
LOAD FOR IT                                      job = Basic Metals, min(need, 10 full runs)
if job needs material                          else if need Technical Materials > 0
  load what job needs                            job = Technical Materials, min(need, 10 full runs)

FULL LOAD                                    LOAD FOR IT
As Basic, with                               if job needs material
    job = next queued work, all                if job is queued work
                                                 load what job needs
                                               else if storage has Matter Mix for 1 run
                                                 load Matter Mix for job
                                               else if storage has Void Dust for 1 run
                                                 load Void Dust for job
```

**One thing they do differently:** a reactor makes the metal that is needed and not the next 50 kg up. Storage therefore ends with less
spare metal, and a reactor may be called more often for less. The replays measure whether that costs anything (*Done when*).

### 8. Void dust follows the rule (the owner)

Metal from void dust takes ten times the energy of metal from rock, so a run makes a tenth as much: 5 kg in 8 ticks. Today it is 20
kg in 16, at double the draw. **It becomes half as fast and draws 300 where it drew 600.** Its energy per kilogram does not change.

- **Recovery should barely move.** The collector gathers 20 kg of void dust a minute, which is 4 kg of metal, and the reactor
  makes 5 kg in one run of 8 seconds. Gathering is the bottleneck, and was before.
- **A stockpile is where it shows**: 1,000 kg of void dust takes about 5 minutes and 20 seconds of reactor time, where it took
  2 minutes 40.
- `ShippedBalanceTests` holds recovery at 75 to 90 game minutes. If the measured time leaves that range, the range is reported to the owner
  and not silently widened.

### 9. What an upgrade will move

Nothing is built here. A facility has two numbers, and they favour different work:

- **More energy a run** makes bigger runs of small things. At 3,000, a factory makes 20 Components or 5 Modules, and still one Bulkhead.
- **A shorter run** makes everything faster, Bulkheads too.

Both draw more, so both lean on the Power Core. GDD §5.11 proposes "+25% work rate, or half the changeover time" for a factory, and that table
should be looked at again when upgrades are designed.

### 10. What the player sees (my call)

- **MAKE HERE** takes any amount. The amount starts at one full run, and the step buttons move it by one. Under the amount: the material, as today, and
  the runs, `16 + 4 · 2 RUNS · 16 s`. For a job of many runs: `6 x 16 + 4 · 7 RUNS`.
- **The reason for the maximum** is on the same recipe: `UP TO 16 A RUN · 150 kJ EACH`, or `48 kJ A KG`. Power
  is shown in MW and a tick is a second, so content's unit of energy is a kilojoule and needs no conversion.
- **Progress is pieces and kilograms, not runs**: an order card's `1/2 RUNS` becomes `16/20`.
- `RecipeLoss`'s `EACH RUN …` line is a full run's.
- The program editor's size block has a number and a unit, `Components` or `kg` or `full runs`, and shows what a number of full
  runs comes to beside it where the recipe is known: `2 full runs = 32`.

### 11. The kernel and the save

- **A task, an order's job and a call are counted in lots.** `Produce.Runs`, `ProgramTask.Batches`, `Batch.Kits` and
  `Batch.Started` become lots, and a task keeps how many lots its run in hand has. How a load divides into runs is worked out at
  each start (the lesser of a full run and what is left of the load) and not saved with it.
- **Everything that multiplied by runs multiplies by lots**: bookings, need, what is coming, the room fit, the scrap of a cancelled run. A cancelled
  run of 4 Components becomes 20 kg of Scrap.
- **A load still travels run by run**: one haul for each input of each run, as a kit does today, so the first run starts when its own
  material is in. A haul for each lot would put hundreds on a line.
- **`Batch` keeps its name** and stays what a room has called. The owner's "batch" is what this spec calls a run, because the
  code already uses the other word (**my call**).
- **Content.** A size in `programs.json` is `amount` or `fullRuns` with its number, or `all`; `up_to_need` takes either. A size that
  still says `batches` is refused by path. `contentVersion` moves.
- **The save is version 18, and 17 is refused**, as every version before it: a run of 80 kg cannot be told from one lot without
  guessing. The demo's checkpoints are recorded again.
- **Determinism** is untouched: the order of the tick, of the calls and of the handing out does not change.

## Risks

- **A player who writes `1` everywhere and does not see why it is slow.** MAKE HERE's line and the size block say what a full run is. The utilization
  bar will not show it, since a facility making one Component at a time is always working. If play shows this is missed, a card could show how full a run is.
- **Bigger is better, nearly always.** The counterweights are thin today: waiting for material, stock held by a big task, and power. This is
  accepted. The size is a first lesson and not the deepest one.
- **More small jobs mean more loads and more events.** Random play at size 1 has to be timed, not only checked.

## Docs that change with the build

- `docs/design/balance.md`: a section on energy and full runs, Void Dust's numbers, and the note that work is gone.
- `docs/design/production-scheduling.md`, section 3: the dropped row points here.
- `docs/design/game-design.md`: the glossary's run and batch, a revision note, and a pointer from §5.11's upgrade table to Decision 9.
- `docs/design/programming.md`: the sizes.
- The notes in `src/Dimenship.Core/CLAUDE.md`, `dimenship/content/CLAUDE.md` and `src/Dimenship.ShellModel/CLAUDE.md`, and the save version in the root
  `CLAUDE.md`.
- Issue #131, whose program says `min(need, 1)` and means 16.

## Calls to check

The owner asked for the plan without changing any of these, so they stand until one is changed.

1. Work and `WorkRatePermille` go entirely (Decision 1).
2. A refit takes at least 8 ticks (Decision 3).
3. Queued work is sized in full runs or `all`, and never in pieces (Decision 4).
4. The words `full run` for the maximum, and `run` for what is made at once (Decisions 4 and 11).
5. What MAKE HERE says (Decision 10).

## Done when

- No recipe, frame or fitting states work, and no content states a maximum. A test works out every shipped full run and finds the
  table in Decision 2.
- An order for 20 Components makes 20, in a run of 16 and one of 4, from 100 kg of Basic Metals, in 16 ticks of work.
- A run of 4 Components takes 8 ticks and exactly 600 energy, and goes on under a power limit that refuses a full run.
- A factory asked for 16 with metal for 10 loads nothing and says it needs 30 kg more. The metal arrives and it makes 16. Asked for 40 with
  metal for 35, it makes 32 first.
- Construction units, both demo bots and every full run of the shipped recipes but Void Dust's take the ticks and the energy they
  took before. A test holds each.
- `min(need, 10 full runs)` with a need of 60 kg makes 60 kg, and from Void Dust at most 50 kg before the reactor looks for rock again.
- Advancing 500 ticks, saving, loading and advancing 500 more equals advancing 1,000, with a short run in hand at the save.
- Random play passes at the Medium seeds, with programs whose sizes include 1 piece. Its time is reported against today's.
- The replay scripts run before and after, and with the harness's `batch` read as full runs, and a review in `docs/reviews/` reports what moved: finishing times, changeovers, spare metal
  and recovery from Void Dust. Nothing is retuned to make a number come back.
- The demo plays through on new checkpoints, and the exported build loads them.
