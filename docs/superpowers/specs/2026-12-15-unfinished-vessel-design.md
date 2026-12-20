# The Unfinished Vessel: Space Preparation — Design

Date: 2026-12-15
Status: Built; first-choice measurement not taken (see docs/reviews/2026-12-16-known-issues.md). Approved by the owner, 2026-12-16.

## Goal

A vessel that starts visibly unfinished. Four of its facility slots are bare hull: drawn quietly,
with no wiring, and not ready to be built in. The player prepares each one with bulkheads made
aboard, in the order they choose, and only then builds the facility.

Two problems are solved together. The opening diagram is dense with things the player does not have
(five of eight facilities unbuilt, and 17 of 25 lines touching one of them), which distracts from
the few that matter. And the vessel has no long-term goal: every facility can be built in the first
minutes for 0.4 Basic Metals each.

## Source material

- The owner, 2026-12-15: the Dimenship left in an emergency, not fully built. Pad 1 is ready to be
  finished; the space for anything else has to be made, expensively. This lasts most of the
  campaign, and the player chooses by resources. The opening hold barely finishes Pad 1; everything
  else waits for mining and the reactor.
- `docs/Game Design v0.9.md` §5.11, which holds those rules and is authoritative over this document.
- `2026-09-13-vessel-construction-interface-design.md` and
  `2026-10-11-playable-inspector-and-move-control-design.md`: unbuilt slots, BUILD and its quote.
- `2026-12-15-base-graph-bus-layout-design.md`: the two hubs and the fixed places around them.

This is the first of three projects. The second is upgrades and power; the third is the craft, its
tether and the loss of crews.

## Non-goals

- Upgrades, sockets and Power Core growth (project 2).
- Pad and craft upgrades, the tether, losing bots or cargo (project 3).
- Changing the demo, the Campaign door, Free play's vessel or any replay script.
- A tutorial or new story beats, or mission rewards that shortcut the bulkhead cost.
- Choosing what a slot is for. Each slot's facility is authored, as GDD §5.3 requires.

## Anti-goals

- A slot that can be started but never finished, or an opening the player can lock themselves out of.
- Cards or lines that move when something is revealed.
- A preparation that happens in one click. The owner chose the version where the work is seen.

## Approaches

| | What it is | Trade-off |
|---|---|---|
| **A. Work on the vessel (chosen)** | PREPARE fixes the price and lays the slot's supply line; bulkheads travel and are fitted as they arrive | Progress is visible and competes for the factory and lines. Costs a command, a step in the tick and a save version |
| B. Pay at once | PREPARE takes the bulkheads out of storage and the slot is ready | Much simpler, but hours of work end in one click, and nothing else aboard moves that way |
| C. Dearer construction units | Bulkheads join the unit recipes | No new rules, but no stage of its own, no rising price, and the shared recipe makes the demo's Pad 1 cost bulkheads |

The owner picked A on 2026-12-15, because preparation is the long goal and should be seen.

## What the player sees

```
[REACTOR A]  ·  ·  ·   [EXTRACTOR]           [POWER]
[================ RESOURCE STORAGE ================]
[FACTORY A]  ·  ·  ·    ·  ·  ·   ┆ PAD 1 ┆  ·  ·  ·
[====================== HANGAR =====================]

BARE HULL  →  PREPARING 4/6  →  today's unbuilt slot  →  built
```

1. **Bare hull.** A faint plate in the slot's authored place: no name, badge, readings or lines. It
   can be selected. The inspector gives the facility's name and purpose, one line on why it is
   bare, and the price: `PREPARE SPACE · 6 BULKHEADS`, with how many are in storage.
2. **Preparing.** Pressing PREPARE, then CONFIRM PREPARE, starts it and orders nothing. The card
   takes its name and reads `PREPARING 0/6`, and its supply line appears. Pressing `ORDER BULKHEADS`
   sends them, and they ride it like any cargo (`PREPARING 4/6`).
3. **Ready.** At the last bulkhead the slot becomes the unbuilt slot of today, and BUILD works
   unchanged. Its other lines appear, idle and dimmed as an unbuilt facility's lines are.
4. **Built.** As today.

No card or line already on screen moves at any of these steps.

## Decisions

### 1. A slot has a space, beside `Built`

Each facility's space is `Ready`, `Bare` or `Preparing`. `Built` keeps its meaning, so every check
that reads it stays right. `Ready` is the default, and the only state in every existing scenario.
A space that is preparing also records its fixed price and how much has been fitted, in milli-units.

Commissioning asks for `Ready` as well as a whole construction unit, so a unit that reaches an
unprepared slot by any route waits in its buffer and is not lost.

### 2. Starting is one command, and the price is fixed then

`PrepareSpace(facility)` is refused unless the facility's space is `Bare`. It changes the space to
`Preparing`, fixes the price and builds the supply line. It moves no material.

The price comes from a list of 6, 10, 16 and 24 bulkheads, indexed by **how many spaces have already
been started**, whichever they were. Counting starts rather than completions means several
may be prepared at once without all taking the cheapest price. There is no undo: the price order
would otherwise be something to game, and nothing is spent until bulkheads arrive. Hence the second
press.

### 3. The work is an ordinary order for bulkheads

Starting orders nothing (amended by the owner, 2026-12-16). The player presses `ORDER BULKHEADS`
when they choose, and the shell then commits a normal plan: the bulkheads still owed, delivered into
the slot's own buffer. Production, hauling, shortages, priority, hold and cancel are the ones the
player already knows, and no new task type exists.

**Why the order is a second, separate press.** The first build ordered the bulkheads the moment
PREPARE was confirmed. Task 10's playtest showed the trap: a slot prepared before Pad 1 is built takes
the opening 2.4 Basic Metals into its bulkhead plan, waits for Matter Mix only a miner can bring, and
leaves EMERGENCY SYNTHESIS as the only way back. Fixing the price and spending material are now two
choices, and the second is made with the hold in view.

If the plan is cancelled or cannot be committed, the space stays `Preparing` with what was fitted,
and the inspector still offers `ORDER BULKHEADS` for the remainder. This is what makes a started slot
always finishable.

### 4. Bulkheads are fitted as they arrive

In the commissioning phase, before commissioning itself, each `Preparing` space takes the free
bulkheads in its buffer, up to what it still needs. This is also necessary: a buffer holds 2.5
bulkheads, so an order for 24 would freeze its line if nothing were consumed until the end.

When the last is fitted, in the same tick: the space becomes `Ready`, its lines are built, and an
event is emitted. Starting a space emits one too.

**A slot is never sent more bulkheads than it still needs.** Nothing else there consumes them, so a
surplus would fill the buffer and freeze the one line its construction unit must arrive on. Until
the facility is built, the kernel refuses a transfer of the material into its buffer beyond what is
still owed: the price, less what is fitted, in the buffer, on the line and already ordered. Amending
a preparation plan is refused outright, since cancelling and ordering the remainder does the same.
Cargo still on the line after a cancel counts as delivered, so the remainder never double-orders it.

### 5. Preparation lays the lines

A line touching a bare slot starts unbuilt, so it draws no power and the planner cannot see it.
When a space becomes ready, every line at its buffer is built **unless the other end is a slot
whose space is not ready**; that line is then built when the second one is.

Two lines are the exception: the factory interconnects `factory_link_ab` and `factory_link_bc` stay
unbuilt, as they do in every game today. The planner carries ordinary goods through Resource
Storage, so they would draw 400 of the power budget for nothing. The scenario lists them.

This gives Factory Beta and Gamma their hangar lines, which nothing in the game can build today.

### 6. The scenario is a new one, based on Free play's vessel

`unfinished_vessel`, labelled *Unfinished vessel*, is listed after Free play, so the start screen
gives it a button with no new code. Free play, Campaign and the demo keep today's vessel. When the
demo no longer needs it, Campaign can move here; that is a later decision.

> **Amended, 2026-12-20**, by the owner: this is the default design. The four bare slots and their prices
> are `default_vessel`'s own, Sandbox (which was Free play) and Campaign both open with them on that
> vessel's opening stock, and a scenario based on it inherits them. `unfinished_vessel` is
> deleted, and with it the thin opening hold of Decision 7; the replays play the default vessel's own
> opening. The `openingStock` field below, which nothing else used, is removed from the loader too. The demo's
> beats build only Launch Pad 1, which is not one of the four. The power limit below ("this scenario
> should not become Campaign before then") does not hold it back: the finished vessel already drew
> what this one does.

It is `basedOn: default_vessel`, so a layout edit reaches both. Two new optional fields are allowed
beside `basedOn`, and in any scenario:

- **`openingStock`** replaces all the base's opening stock.
- **`unfinished`** gives the material, the price list, the lines that stay unbuilt, and each bare
  slot with its supply line and its one line of history.

| Slot | Supply line | History |
|---|---|---|
| Matter Reactor Beta | `reactor_b_feed` | Shielding never installed. |
| Factory Beta | `factory_b_feed_components` | Deck plating never laid. |
| Factory Gamma | `factory_c_feed_modules` | Frame open to the outer hull. |
| Launch Pad 2 | `dock_b_supply` | Cradle mounts never fitted. |

Factory Beta's other feed is seven times slower, which is why the supply line is named and not
inferred. The loader checks that: a bare slot is unbuilt and has a construction unit; its supply
line runs from the main hold to its buffer; there is one price per bare slot, each a positive whole
number of units and never lower than the one before; and the material is accepted in the buffer.

### 7. The opening hold

| Item | Amount | Why |
|---|---|---|
| Basic Metals | 2.4 | Exactly Pad 1's unit (0.4) and one extraction bot (2) |
| Hydrogen | 18 | Synthesizes 2.4 more if the metals are misspent |
| Matter Mix | 0 | Everything else waits for mining |

Recipes are shared by every scenario, so unit and bot prices stay as they are. One recipe changes:
`synthesize_basic` takes 1.5 Hydrogen a run instead of 6. A lost miner can then be replaced from the
extractor alone in 3,806 ticks, about an hour, where it took over four. (The extractor's runs alone
are 3,750; the hydrogen also has to travel the extractor's output line and belt.) It is still a poor source
beside a 210-tick trip that brings home 16 Basic Metals' worth. The demo never uses it.

**The player needs a way to order it, and has none today.** The planner always takes the first
recipe that makes an item, so every order short of metals waits for Matter Mix, and no control
chooses another recipe. Without one, misspending the opening metals ends the game. A built reactor's
inspector therefore gains **EMERGENCY SYNTHESIS**, shown only while the hold has no Matter Mix: it
commits a fixed plan that carries the hold's Hydrogen to the reactor, up to one miner's worth,
synthesizes, and returns the metals. A planner fallback was rejected because it would change plans
and replays everywhere; a general recipe picker is more than this needs.

> **Superseded, 2026-12-16** by `2026-12-16-kilogram-economy-design.md` (its revision section and
> Decision 5). The owner chose the planner fallback after all: an item with several recipes is made
> by the first the hold can pay for, or, on a vessel with no miner, by the first a passive source
> feeds. A miner ordered with no metal and no Matter Mix therefore plans on hydrogen by itself, and
> the EMERGENCY SYNTHESIS button, its projection and the replay policy's step that pressed it were
> removed. The default vessel's plans and replays did not move. The opening hold and the cheaper
> synthesis above stand until that spec's later tasks rescale them.

### 8. The graph lays out everything and draws what exists

Routes are worked out once for every authored line, as now, and lines or clamps that touch an
unprepared slot are simply not drawn, except the supply line of a space being prepared. Routing only
the visible ones would move lines as slots open.

A bare slot is also left out of lists of things the player can use: the Build composer's slots and
the Mission Monitor's pads. Its plate uses the existing palette, with no new colour.

> **Amended, 2026-12-20**, by the owner: the plate shows the facility's icon, faint and centred, and
> still no name. An empty plate did not say what the place was for.

### 9. Saves

The engine reads its state and the catalog, never the scenario, so a new game copies what it needs:
the price list, the material, each slot's supply line and the lines that stay unbuilt, as a pad's
hangar is copied today. **Prices follow the opening stock's rule**: an edit reaches new games, and a
game in progress keeps the prices it began with, without being reported as drift. Prices are expected
to be retuned, and a retune must not refuse a save. A changed supply line or slot is drift.

These, the number of spaces started, and each space with its fixed price and fitted amount are saved,
as save version 6. A version 5 save is
upgraded by giving every facility a `Ready` space, which is exactly what it had. Versions 1 to 4
stay refused. The demo's checkpoints are re-recorded.

## What the numbers come to

One bulkhead is 8 Basic Metals, or 40 Matter Mix, with 480 ticks of factory work and 320 of reactor
work. A trip brings home 80 Matter Mix.

| Space started | Bulkheads | Trips | Work at one factory |
|---|---|---|---|
| 1st | 6 | 3 | 48 min |
| 2nd | 10 | 5 | 1 h 20 min |
| 3rd | 16 | 8 | 2 h 10 min |
| 4th | 24 | 12 | 3 h 10 min |

**Power.** Standing draw opens at 6,350 of 10,000 and reaches 9,400 with everything built, leaving
600, or two ordinary runs at once. The last facilities will therefore be starved until project 2
adds Power Core upgrades. This is accepted here, because it is the pressure project 2 relieves, but
this scenario should not become Campaign before then.

**Order.** Only Factory Alpha can form and finish bulkheads, so Factory Beta saves at most a third of
their work. Whether one first choice still dominates is measured, not assumed (below).

## How we know it works

- The new scenario opens with 8 working lines drawn, plus Pad 1's, and no crossings.
- From the opening hold alone, a test builds Pad 1, makes a miner, flies it, and prepares and builds
  a first slot. A second test spends the metals on something else and still recovers.
- Each of the four slots can be prepared first, and all four can be completed in one game.
- A plan cancelled halfway keeps what was fitted, and the remainder can be ordered.
- Two spaces started together take the first and second prices.
- Saving and loading mid-preparation continues identically, and a version 5 save loads.
- The misspent-metals test goes through EMERGENCY SYNTHESIS's own plan, never a task queued by hand.
- A slot cannot be sent surplus bulkheads by an amend, a second order or a cancel with cargo aboard.
- Existing replay reports are unchanged **except the final save's hash**, which a new save version
  always moves. The comparison script gains a way to ignore that one line.
- The replay harness can prepare, build, launch, unload and synthesize. Today it can do none of the
  mining, and this vessel opens with nothing to make a bulkhead from.
- One script per first choice reports when each facility is finished, under two fixed ways of
  playing: *attentive* (the craft relaunches as soon as it is unloaded) and *relaxed* (ten minutes
  between trips). Both send one miner until a second is affordable, then two, and start the next
  space when the last facility is built. The results go to the owner before prices are called final.
- The owner plays the opening in the real game.

## Calls made while writing

Claude's, after a reviewer checked this design against the code, for the owner to correct: the
EMERGENCY SYNTHESIS button, the refusal of surplus bulkheads, games in progress keeping their prices,
and the two ways of playing the replays measure.

## Left to the builder

Type, field and event names; the exact drawing of the bare plate; button and refusal wording in the
house style; how the remainder is composed into a draft; and how the work is split into steps.

## Open, and not blocking

- The four history lines are Claude's drafts for the owner to change.
- Prices are first-pass numbers until the replay results are in.
