# Kilogram Economy — Design

Date: 2026-12-16
Status: Draft

## Goal

Put the economy of `docs/Dimenship Balance.md` into the game: costs in believable kilograms, an
opening stock that one pad and one miner nearly empty, an evidence bot that needs a mining trip, and
a hydrogen path that rescues a player who ran out of metal.

The owner's words: "keep it semi-realistic but tune costs to make a balanced gameplay and smooth
progression."

**The balance document owns the prices and the reasons for them. This one says how to build them.**

## Source material

- `docs/Dimenship Balance.md`: every price, yield and rate, and the measured timings.
- `docs/Game Design v0.9.md` §5.8 to §5.10: the resource model, and the recovery invariant, which
  promises a path back to "a minimal expedition-capable robot".
- `docs/superpowers/specs/2026-12-13-launch-holoscreen-design.md`: "Scarcity is content, not this
  design", which left this pass to be done.
- `docs/reviews/2026-10-09-k1-changeover-rebalance.md`: why a changeover is 120 ticks today.

## What is wrong today

- The opening stock is worth about 760 units of metal; the pad and first miner cost 2.4.
- A Rift trip brings metal for five evidence bots.
- A Robot Frame costs six miners, and a pad costs a fifth of one.
- **The hydrogen rescue cannot be ordered.** `PlanDraftEditor` always takes the first unlocked
  recipe for an item (`candidates[0]`), which for Basic Metals is `separate_basic`. Nothing ever
  plans `synthesize_basic`, so the GDD's recovery invariant does not hold.

## Goals

- The five aims at the top of the balance document hold on the shipped vessel, and tests pin the
  first, second and fourth.
- The player reads `300 kg` and `×1`, never `300.000`.
- The demo still plays end to end, with its checkpoints re-recorded.

## Non-goals

- Upgrades, salvage, equipment sockets, and bots assembled from parts. The balance document gives
  target prices for upgrades only.
- A richer craft. `craftBays` stays 2.
- Energy costs. Every `energyPerRun` and power draw stays as it is.
- Route lengths and trip timings.

## Anti-goals

- A player stranded with no sensible way back, in any order of clicks.
- Two sources for a price. The shell reads costs from the catalog, as it does now.

## Approaches

1. **Shrink the stock and the yield, keep the recipes.** The smallest change. Rejected: a pad would
   still cost less than half a unit of metal, and a frame six miners.
2. **Re-price everything around one Rift trip, in kilograms. Chosen by the owner.** Every price
   moves, and buffers and lines are resized to carry tonnes.
3. **Build bots from frames, modules and components.** The most realistic. Rejected for the opening:
   each extra stage on the one factory adds a changeover before the first bot. It suits later bots.

## Decisions

The owner decided: kilograms; the setback-level rescue; a pad priced in tonnes with its craft; a
shorter changeover; and the pad-first rule. Decisions marked *(Claude's call)* are open to
correction.

### 1. Kilograms and counts

`items.json` gains a required `unit` on every item, `"kg"` or `"count"`. It is required rather than
defaulted for the reason `workpiece` and `bot` are: a new item must not be shown wrongly because its
author forgot it. The kernel never reads it in a calculation. 1 kg and 1 piece are each 1,000
milli-units, so `Units.MilliPerUnit` and the whole-unit rules for bots and construction units do not
change.

Every place the shell shows an item's quantity goes through one formatter that knows the item:
`300 kg`, `0.25 kg`, `8,000 kg`, `×1`. Kilograms are not turned into tonnes on screen *(Claude's
call: one unit is easier to compare)*. Power readings keep their present formatter.

### 2. Recipes

Quantities are kilograms or pieces for one run. Effort and energy per run do not change.

| Schematic | Inputs | Output |
|---|---|---|
| `extract_hydrogen` | none | 20 kg hydrogen |
| `separate_basic` | 250 kg matter mix | 50 kg basic metals |
| `separate_technical` | 250 kg matter mix | 1.25 kg technical materials |
| `synthesize_basic` | 100 kg hydrogen | 20 kg basic metals |
| `press_components` | 80 kg basic metals | 16 components |
| `assemble_modules` | 16 components, 1 kg technical materials | 4 modules |
| `assemble_frames` | 4 modules | 1 frame |
| `form_blanks` | 80 kg basic metals | 80 kg plate blank |
| `harden_blanks` | 80 kg plate blank | 80 kg hardened blank |
| `assemble_bulkheads` | 80 kg hardened blank, 4 components | 1 bulkhead |
| `assemble_dock_unit` | 6,000 kg basic metals | 1 unit |
| `assemble_reactor_unit` | 8,000 kg basic metals | 1 unit |
| `assemble_factory_unit` | 10,000 kg basic metals | 1 unit |
| `assemble_extraction_bot` | 300 kg basic metals | 1 bot |
| `assemble_evidence_bot` | 65 kg basic metals, 35 kg technical materials | 1 bot |

The chain stays balanced link for link: one run of each stage feeds one run of the next.

### 3. Storage, lines and sites

**Hold capacity** (`holdCapacity`, one full hold of the item): 200,000 kg for matter mix, hydrogen
and technical materials; 500,000 kg for basic metals and both blanks; 20,000 components; 2,500
modules; 250 frames; 500 bulkheads; 60 of each construction unit. Bots stay at 200, so the hangar
still holds six. Hydrogen is far denser here than it really is: at a true density the extractor
would fill the shared hold within hours and shut out cargo.

**`facility_buffer` goes from 25 to 50 permille.** A buffer must hold one run's inputs beside the
room kept for its output. The tightest case is the factory unit: 10,000 kg of metal is 40% of the
buffer and the finished unit 33%. A pad's hold takes 10,000 kg of Matter Mix, so an 8,000 kg yield
fits an emptied pad and two do not, as today.

**Lines** (`throughputPerTick`, kg or pieces a tick):

| Line | Rate | Line | Rate |
|---|---|---|---|
| `extractor_output` | 0.4 | `factory_link_components` | 2.1 |
| `reactor_feed` | 33 | `factory_link_modules` | 0.55 |
| `reactor_return_basic` | 7 | `factory_return_frames` | 0.15 |
| `reactor_return_technical` | 1 | `treatment_line` | 11 |
| `factory_feed_metals` | 50 | `factory_feed`, `factory_return` | 50 |
| `factory_feed_technical` | 1 | `dock_link` | 500 |

`hangar_link` carries bots and stays at half a bot a tick.

**Sites and the craft.** The Shallow Rift yields 8,000 kg in sorties of 2,000 kg, so it is still four
sorties and a 210-tick trip. `craftHold` is 10,000 kg.

**Opening stock:** 6,200 kg of basic metals and 1,500 kg of matter mix, in `default_vessel`. Free
play and Campaign share it.

**`switchOverTicks` is 60** on every archetype, subject to Decision 7.

The manifest's `contentVersion` moves to `0.3.0`. Each file's `notes` that argue from an old number
are rewritten with it.

### 4. The first Launch Pad comes first

Until a mission dock is built, the vessel accepts exactly one order: one whole construction unit,
delivered into an unbuilt dock's own buffer, planned as the planner plans it. The kernel plans that
goal itself and refuses a plan that differs, so an edited draft that feeds too little metal, or five
units ordered to the hold, cannot take the opening stock and lock the campaign. Only one such order
is accepted at a time. That order cannot be cancelled, amended or moved, because metal
already carried into the factory's buffer is out of the planner's reach and a second pad order would
then be short for good. Hold and release still work.

- A scenario carries an optional `padFirst: true`, copied onto the world when it is seeded and saved,
  as `storyLocks` is. `default_vessel` sets it and `campaign` inherits it through `basedOn`. A
  scenario without it, which is every test vessel, behaves as today.
- The kernel refuses with one sentence, and the draft shows the same reason before approval, so the
  composer, ASSEMBLE and the inspector's BUILD all explain themselves.
- It lifts for good when any dock is built, read from the state and not recorded separately.
- It covers work queued by hand as well as plans. The extractor is unaffected.

*(Claude's call)* Rejected: shipping the first pad already built, which removes the demo's first
beat; and pricing alone, because an order the stock cannot cover is still accepted and still takes
the metal.

### 5. The planner falls back to a recipe that can be paid for

When an item has several unlocked recipes, the planner takes the first that fits, in this order:

1. The first recipe, in declaration order, whose direct inputs the hold's free stock covers for the
   whole shortfall.
2. If none is covered and **the vessel cannot mine**, the first recipe whose inputs all come from a
   passive source aboard, which is the Hydrogen extractor. The vessel cannot mine when it has no bot
   that a site with a yield takes: none in a hangar, none away on a trip and none being made.
3. Otherwise the first recipe, as now.

So metal comes from Matter Mix whenever there is enough, or whenever a trip could fetch more. A player
with no miner presses ASSEMBLE once, at any time, and the order waits for hydrogen and finishes by
itself. Without step 2, an order placed too early would commit to Matter Mix that can never arrive and
hold the last metal while it waited, with nothing to say the player should cancel and order again.

- An open draft chooses again each time it is refreshed, and at approval, for every row the player has
  not locked. Today a draft keeps the recipe it was made with.
- A committed order never changes its recipe.
- The draft's row names its recipe, which is how the player sees that hydrogen is being used.
- An item with one recipe plans exactly as before.

*(Claude's call)* Rejected: a recipe picker in the composer. It is more control than a rescue needs,
and can be added later.

### 6. The demo

- **The beats, their order and Mara's 440-tick reply do not change.** The opening stock was set so the
  second miner can still be made while Mara checks.
- **The rehearsal targets do not change.** The evidence bot takes longer, but the presenter and the
  autopilot skip that wait with F8. The next rehearsal confirms it.
- **Loadouts** read each demo bot's cost from its recipe, so both re-price themselves and the evidence
  bot's gains a Technical Materials line. The mock's other templates carry hand-written costs, which
  are re-scaled to kilograms.
- The checkpoints are re-recorded.

### 7. The replay scripts keep a stocked vessel

The scheduling scripts run on `default_vessel` and need thousands of units of stock and no pad-first
rule. A script gains an optional `stock` list that replaces the main hold's opening stock, and
setting it also turns `padFirst` off. *(Claude's call: this replaces the separate stocked scenario
proposed in conversation, because every scenario in the manifest is offered on the start screen.)*

Each script keeps its orders, their ticks and their destinations. Quantities are set anew so that
everything one pad receives in a script fits its hold, which takes 12 frames, 125 modules or 25
bulkheads at the new capacities; converting by factory time would ask one pad for 40 frames. The new
scripts are therefore compared with each other and not with the October results. Replay hashes all
change once. Situations A and B are then run at changeovers of 60 and 120, written up in
`docs/reviews/`, and the owner picks. If nothing else is decided, 60 ships.

## Tests that pin the balance

On the shipped content:

- From a new game, the pad and one miner can be ordered and finished, and an evidence bot cannot be
  finished from what is left.
- One Rift trip then pays for the evidence bot, and what is left does not pay for a second.
- Before a pad is built, every other order is refused and nothing changes.
- A vessel with a pad, no bot, no metal, no rock and no hydrogen gets a miner from one order placed at
  once, in 75 to 90 game minutes.
- An order that edits the first pad's plan, or asks for more than one unit, is refused.
- Every schematic's inputs, with its output's reserved room, fit the buffer of every facility that
  runs it. This guards against the next price that silently cannot be fed.

## Documents that move with it

- The GDD §5.9 gains the pad-first rule and what the rescue does and does not cover.
- `dimenship/content/CLAUDE.md`, `src/Dimenship.Core/CLAUDE.md` and
  `src/Dimenship.ShellModel/CLAUDE.md` where they quote old numbers, plus the new rules.
- `docs/publisher-demo-rehearsal-sheet.md`.

## Left to the builder

- The formatter's name and place, and how cards with little room shorten a quantity.
- The wording of the pad-first refusal.
- How existing tests that lean on the shipped vessel's old stock get theirs: a seeded stock helper is
  the expected answer.
- The order of work, provided the content and the code it needs land together.

## Evidence

The numbers in Decisions 2 and 3 were loaded as a scratch copy of the content and played through by
`DemoPlaythrough`, unchanged, at changeovers of 60 and 120. Both loaded without errors and finished;
the timings are in the balance document. At 60, every suggestion in the last beat was met 102 ticks
before Mara's reply. Decisions 1, 4, 5 and 7 have not been tried.
