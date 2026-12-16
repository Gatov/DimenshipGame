# Kilogram Economy — Design

Date: 2026-12-16
Status: Built, except Task 4 (deferred to the simpler room rules)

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

## After the unfinished vessel (revision, 2026-12-16)

While this design was in review, master gained the unfinished vessel
(`2026-12-15-unfinished-vessel-design.md`) and the co-input room rules
(`2026-12-16-co-input-room-design.md`). The owner decided, on 2026-12-16:

- **A bulkhead weighs about 820 kg:** 800 kg of Hardened Blank and 4 components. The unfinished
  vessel's prices of 6, 10, 16 and 24 bulkheads therefore stay, and keep meaning about 3, 5, 8 and
  12 Rift trips and the factory times GDD §5.11 gives. With the 100 kg bulkhead first drafted here,
  a first space would cost under half a trip and stop being a long goal. Decision 2's blank and
  bulkhead recipes are rescaled; nothing else in it moves.
- **The planner fallback (Decision 5) replaces EMERGENCY SYNTHESIS.** The reactor's button, its
  projection and the replay policy's step that pressed it are removed, superseding the unfinished
  vessel spec's Decision 7 on that point. The miner order the replay policy already places then
  plans on hydrogen by itself.
- **Decision 4 waits for the simpler room rules** the owner asked for after the co-input change
  (`docs/reviews/2026-12-16-known-issues.md`, issues 3, 4 and the closing note), so that it is
  written once. Until then a cancel leaves material where it lies, as today, and a player who spends
  the opening before the first pad restarts.

*(Claude's call)* The unfinished vessel's opening hold becomes 6,300 kg of Basic Metals and 1,500 kg
of Hydrogen, with no Matter Mix: exactly one pad and one miner, as its 2.4 Basic Metals were, and
hydrogen for one miner, which is all synthesis is for in this economy. Free play and Campaign keep
Decision 3's opening. Synthesis is Decision 2's 100 kg of hydrogen for 20 kg of metal, not master's
1.5 for 0.2. Saves are version 6 since the unfinished vessel; this change still adds no save field.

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

- A player with a pad stranded with no sensible way back. Before the first pad, a restart is the way
  back.
- Material lost by cancelling.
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
shorter changeover; that a cancelled order's material comes back; and that a player who wastes the
opening restarts. Decisions marked *(Claude's call)* are open to correction.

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
| `form_blanks` | 800 kg basic metals | 800 kg plate blank |
| `harden_blanks` | 800 kg plate blank | 800 kg hardened blank |
| `assemble_bulkheads` | 800 kg hardened blank, 4 components | 1 bulkhead |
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
| `reactor_return_basic` | 7 | `factory_return_frames` | 50 |
| `reactor_return_technical` | 7 | `treatment_line` | 11 |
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

### 4. A cancelled order gives its material back

**Superseded, 2026-12-16,** by Decision 9 of `2026-12-16-room-programs-design.md`. The owner chose: unused
material comes back whole, and the run being made becomes Scrap, which recycles at 90%. The text below is history.

**Waits for the simpler room rules** (revision above). The rule below is approved and not yet built.

Today a cancel frees what the order had claimed, but leaves it where it lies. Metal already carried
into a factory's buffer stays there, and the planner counts only the main hold, so cancelling a
10,000 kg factory order would lose the whole opening stock. From now on it comes home.

- **Unused material goes back to the hold, all of it.** The cancel queues ordinary transfers from each
  facility buffer the order had stocked, over the lines that already join it to the hold. What was
  still on a belt at the cancel finishes its trip and is then sent back too.
- **A run under way finishes, as now, and its product is kept:** a bot goes to the hangar, anything
  else the hold accepts goes to the hold. A construction unit kept this way is used by the next order
  for one.
- **Amending an order down** returns the surplus the same way.
- **Stock another order holds is never touched.**
- **Workpieces stay in the buffer,** because the hold does not accept them. A later bulkhead order does
  not count them, as now.
- A construction unit already on its way to its slot still arrives and builds it, as now.
- `factory_return_frames` and `reactor_return_technical` are faster than their own goods need, so that Factory Gamma and Reactor Beta can send tonnes back in a sensible time.

Nothing is lost because nothing was made from it yet. Taking apart a finished thing at a loss is
salvage (GDD §5.10), which stays a separate piece of work.

**A player can still spend the opening stock badly before the first pad, and then restarts.** The owner
decided this: so early in the game a restart costs only minutes. An earlier draft of this design
refused every order but the first pad's; it was dropped as more restriction than the problem is worth.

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

The scheduling scripts run on `default_vessel` and need far more stock than
it now opens with. A script gains an optional `stock` list that replaces the main hold's opening
stock. *(Claude's call: this replaces the separate stocked scenario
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
- A factory ordered from the opening stock and then cancelled, at any tick, gives every kilogram back
  to the hold: the metal, the rock not yet refined, and the metal refined from the rest. The pad can
  then be built.
- A vessel with a pad, no bot, no metal, no rock and no hydrogen gets a miner from one order placed at
  once, in 75 to 90 game minutes.
- Every schematic's inputs, with its output's reserved room, fit the buffer of every facility that
  runs it. This guards against the next price that silently cannot be fed.

## Documents that move with it

- The GDD §5.9 gains what the rescue does and does not cover.
- `docs/superpowers/specs/2026-09-24-demand-objectives-and-material-claims-design.md`, Decision 7, which
  says a cancel only frees what it held.
- `dimenship/content/CLAUDE.md`, `src/Dimenship.Core/CLAUDE.md` and
  `src/Dimenship.ShellModel/CLAUDE.md` where they quote old numbers, plus the new rules.
- `docs/publisher-demo-rehearsal-sheet.md`.

## Left to the builder

- The formatter's name and place, and how cards with little room shorten a quantity.
- How material still on a belt at the cancel is recognised when it lands.
- How existing tests that lean on the shipped vessel's old stock get theirs: a seeded stock helper is
  the expected answer.
- The order of work, provided the content and the code it needs land together.

## Evidence

The numbers in Decisions 2 and 3 were loaded as a scratch copy of the content and played through by
`DemoPlaythrough`, unchanged, at changeovers of 60 and 120. Both loaded without errors and finished;
the timings are in the balance document. At 60, every suggestion in the last beat was met 102 ticks
before Mara's reply. Decisions 1, 4, 5 and 7 have not been tried.
