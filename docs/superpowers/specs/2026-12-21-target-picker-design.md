# A Bot Picks Its Target by Kind, Filters and Sort Keys — Design

Date: 2026-12-21
Status: Built, 2026-12-21, by `docs/superpowers/plans/2026-12-21-target-picker.md`.
Follows `2026-12-20-mining-bot-programs-design.md` ("the mining bot programs spec"), whose TARGET action this
replaces, and sits beside #97 (a seeded 2D field), which changes the field this picks from but not how it picks.

## Goal

A bot's TARGET action is one universal picker: **a kind of thing, then filters, then sort keys, and the first that
remains**. The same block chooses a rock for a miner today, and an enemy, a friend, a gas cloud or a piece of salvage
for the bots that come later, built from the same drag-and-drop pieces on the Programs screen.

## Why

- **Today's action is mining-shaped.** `target = nearest|farthest rock [with locks <cmp> n]` names rocks in its
  words, has two fixed orders, and one filter. Combat needs focus fire, scavenging needs other kinds, and neither
  fits.
- **A filter leaves a bot with nothing; a sort does not.** "Join what the others are on, else take the nearest" cannot
  be written today: a TARGET action that finds nothing stops reading (mining bot programs spec, Decision 2), so the
  bot idles. (Since the named rules spec, a pick that finds nothing no longer stops the run: a rule below it can send the
  bot home.) Ordering by the same property instead keeps an answer while any candidate exists.
- **One property, two strategies.** Sorting by `locks` fewest first spreads miners; most first is focus fire. A
  leader's broadcast becomes a property any sort reads, and nothing marked falls through to the next key.
- **`farthest` means nothing in space** (the owner). It was a way to spread two bots on one axis; sorting by `locks`
  does that for any number of bots on any field.

## Source material

- The owner, 2026-12-21, in conversation:
  - "Farthest doesn't make sense for mining, we are in space."
  - Combat focus fire by a leader: "equip a leader with scanning/analysis to identify glass cannons or repair bots …
    each other bot will check if no common target was broadcasted/exists it will target nearest."
  - "Target could be enemy / friend / rock / gas and many more, for example for scavenging missions."
  - "If we could somehow iterate through targets, linq-like … `targets.OfType<rock>.SortBy(distance).SortBy(locks)`."
  - Chose approach A below.
- `docs/Dimenship Programming v0.1.md` §4: individual bot and robot group programming, combat as a hazard response,
  "resource selection" and "scan priority" as bot program targets.
- #97: the field becomes a seeded 2D map with rocks of random size and partial loads. This design must not depend on
  the field being 1D.
- The code: `SetTarget`, `RockSelector`, `LocksFilter` (`FacilityProgram.cs`), `SiteRun.Choose` and `Targetable`,
  `RuleText`, `ProgramCheck`, `ProgramJson`, `ProgramPath`, `ProgramBlocks`, `ProgramEditor`, `PublisherDemo`'s
  lesson, `DemoPlaythrough`, `WorldSave.CurrentVersion` (10).

## Non-goals

- **Combat, enemies, friends, gas, salvage.** The grammar is designed for them; only `rock` ships (see *What is built
  first*).
- **Broadcast and leaders.** Designed here so the grammar has room for them; built when a site has enemies.
- **Fittings that reveal properties.** Designed (a property may need a fitting to be seen); built when loadouts are
  more than a mock.
- **The 2D field, random rocks, partial loads.** #97.
- **Named, reusable pickers** (approach C). Can be added on top of this later without changing it.
- **Save upgrading.** Saves of the current version are refused, as older ones are now.

## Anti-goals

- **A query language.** Only kind, `where`, `sort` and take-the-first. No projections, joins, counts, `skip`, `take`
  or nesting of pickers. If a program needs more, it is a new property, not a new stage.
- **A picker that can answer differently on two machines**, or after a save and load.
- **Kind-specific words in the block.** Nothing in the picker's grammar says "rock"; the word comes from content.

## Approaches

| | What it is | Trade-off |
|---|---|---|
| **A. One block, stages as children (chosen)** | `SetTarget` is a kind and a list of stages; each stage is `where` or `sort`. In the editor the target block holds a child list, as an `IF` holds its steps; stages are palette blocks dropped only into a target | The editor and `ProgramPath` gain a second kind of nested list beside an `IF`'s. That is the bulk of the UI work |
| B. One line, fixed slots | `target = rock where [p][cmp][n] sort [p][dir] then [p][dir]`, all dropdowns on today's `SlotControl` | Cheapest, no new nesting. Capped at one filter and two keys; a long line; configured, not composed |
| C. Named pickers | A picker is its own authored object in a library, built from A's stages; a rule says `target = Free Rock` | Reuse across bots, and found pickers. A second library, a second `user:` id space, more screens: too much for one bot kind |

The owner chose A. C can be layered on A later.

## Decisions

### 1. The shape of a picker

```
target = <kind>
  where <property> <cmp> <value>      zero or more
  sort by <property> <low|high> first  zero or more, read top to bottom
```

- **Candidates** are the things of that kind in the field that the engine still allows: today, a rock not yet cut
  whose load would fit what is left of the hold, or a rock another bot is already cutting (`SiteRun.Targetable`, kept
  as an implicit rule, not a stage).
- **`where` stages all filter**, and their order does not matter. **`sort` stages order**, the first the primary key,
  each later one breaking the ties of those above (`OrderBy`, then `ThenBy`). *(Claude's call: the owner's example
  `SortBy(distance).SortBy(locks)` meant locks to win, which LINQ's last-wins reading gives; top-to-bottom is how every
  other list in a program reads.)*
- **The engine always ends with its own tiebreak, by the thing's number** (rock 1 before rock 2), so equal keys never
  depend on enumeration order.
- **The first that remains is the target.** None remain: the action is still the one reached, the bot has no target,
  and reading stops, as today (mining bot programs spec, Decision 2). Sorting makes this rare; a `where` can still
  cause it.
- **A kept target is kept**: the rule that a target holds until its thing is gone or a RETURN drops it is unchanged.
- **`where` stages come before `sort` stages** in the list, and the editor keeps them so. *(Claude's call: since order
  matters only among sorts, mixing them would suggest a meaning they do not have.)*
- **A picker has at most 6 stages.** *(Claude's call; bounded as every other count in `ProgramCheck`.)*

### 2. Kinds and properties come from content

- **The catalog declares target kinds** (a new catalog file beside `strata.json`): an id, a label, and the properties
  the kind carries. A property has an id, a label, a type and a unit.
- **Two types.** A **number** is compared with `<`, `<=`, `=`, `!=`, `>=`, `>` and sorted low or high first. A **tag**
  is a property whose values are ids the kind lists (`role`: `repair`, `cannon`, …), compared with `=` and `!=` and not
  sorted. Both are integers or ids: no float (R7).
- **The engine works out three properties for every kind**, which content never declares:
  - `distance`: from the bot, where it stands when it picks, in the field's length unit (metres today).
  - `locks`: how many **other** bots of the crew have this thing as their target. Unchanged from today.
  - `broadcast` *(not built first)*: 1 if the crew's broadcast names this thing, else 0.
- **A bot type declares the kinds it may target** (on its item, beside `speed`): the Extraction Bot targets `rock`.
  The palette offers only those. A program targeting a kind the site has none of finds nothing, and the run's report
  says so (today's `NO ROCK MATCHED ITS TARGET`, worded from the kind's label).
- **A property may name a fitting it needs** *(not built first)*. Without that fitting fitted, the palette does not
  offer the property. A scanner is what makes `role` visible on an enemy.

The first catalog declares one kind:

| Kind | Property | Type | From |
|---|---|---|---|
| `rock` | `load` | number, the item's unit (kg) | the field's rock `load` |
| any | `distance` | number, metres | the engine |
| any | `locks` | number, 0 to 8 | the engine |

### 3. The broadcast *(designed, not built first)*

- **A crew has at most one broadcast**: a thing in the field, or none. *(Claude's call: the simplest that carries the
  owner's leader.)*
- **A leader sets it with its own picker**: a second action, `broadcast = <kind> …`, the same block with another
  keyword, whose answer becomes the crew's broadcast. Any bot may run it; a leader is just the bot whose program does.
- **The others read it as a property.** `target = enemy / sort by broadcast high first / sort by distance low first`
  is the owner's "if no common target was broadcast, target nearest" with no condition at all.
- Ordering of who broadcasts first in a tick follows bay order, as every per-bot rule does today.

### 4. What the shipped program and the lesson say

- **Nearest Rock**, the launch default, becomes:

  ```
  RETURN
    if this carries cargo
      return to craft
  TARGET
    if this has no target
      target = rock
        sort by distance low first
  ```

  It flies exactly as today's `target = nearest rock`.
- **A fresh target block from the palette** comes with `sort by distance low first` already in it, so a block
  dropped as it is runs (as every block today is "filled in with values that can run").
- **The campaign lesson "Teach the miners to share the field"** (mining bot programs spec, Decision 10) changes its
  second step to teaching the sort:

  | Step | Ticks when | Hint under the step |
  |---|---|---|
  | It prefers a rock nobody has taken | that program's picker's first sort is `locks` low first, or it has a `where locks` true only at 0 | Drag SORT BY into the target above distance, set it to locks, low first, then press APPLY. |

  *(Claude's wording; to go into `docs/Story v0.1.md` first.)* Its payoff is unchanged: the next trip has no wait.
  With the sort, a third bot (or a full field) still finds a rock rather than idling, which the filter could not do.
- **`farthest`, `RockSelector` and `LocksFilter` are removed.** Nothing shipped uses `farthest`.

### 5. The program's text, JSON and save

- **Text** (`RuleText`), indented under the action:

  ```
  target = rock
    where load > 1,000 kg
    sort by locks low first
    sort by distance low first
  ```

- **JSON** (`ProgramJson`), one step with a `stages` list:

  ```json
  { "target": "rock", "stages": [
      { "where": "load", "compare": ">", "amount": 1000000 },
      { "sort": "locks", "order": "low" },
      { "sort": "distance", "order": "low" } ] }
  ```

  The loader refuses an unknown kind, a property the kind does not have, a tag value the property does not list, a
  sort on a tag, a `where` after a `sort`, more than 6 stages, and the old `"target": "nearest"` form, each by path.
- **Paths**: `rules[1].body[0].then[0].stages[1]`. `ProgramPath` gains `stages` as a list name.
- **The save** carries the new form; `WorldSave.CurrentVersion` goes from 10 to 11 and 10 is refused. The demo's
  checkpoints are re-recorded.

### 6. The editor

- **The target block holds a child list**, drawn and dropped on as an `IF`'s body is: a landing strip while dragging,
  REMOVE and MOVE UP while a stage is selected.
- **The palette gains WHERE and SORT BY** for bot programs only. `ProgramEditor.CanInsert` accepts them only inside a
  target's stages, and only in order (wheres above sorts); the hint says why when it refuses.
- **Slots**: on the target, the kind (a dropdown of the bot type's kinds). On a WHERE, the property, the comparison,
  and the value: a number box in the property's unit, or a dropdown of a tag's values. On a SORT BY, the property
  (numbers only) and LOW FIRST / HIGH FIRST.
- **Changing the kind** removes, in the same undoable edit, any stage whose property the new kind does not have.
- Whether stages are `RuleStep`s (reusing `ProgramPath.Steps`, `Insert` and `Move` whole, with `ProgramCheck`
  refusing a stage outside a target and a step inside one) or a type of their own is the builder's call; the first
  reuses more.

## What is built first

The whole grammar is specified so nothing built now has to be undone. The first build is the mining slice:

- Target kinds in content, with `rock` and its `load` property; `distance` and `locks` worked out by the engine.
- `target = <kind>` with `where` and `sort by` stages, in the kernel (`SiteRun`), text, JSON, check, save and editor.
- Nearest Rock rewritten; `farthest`, `RockSelector` and `LocksFilter` removed.
- The lesson's step rewritten for the sort.
- Tag properties: the type, loader, check and editor support, tested with a test catalog kind, since `rock` has none.
  *(Claude's call: building the tag type now keeps the grammar whole; dropping it would leave the combat half of the
  design untested until combat lands.)*

Not built first: the broadcast, `broadcast =`, fittings gating properties, any kind but `rock`.

## Documents

- GDD §5.8's glossary: Target gains *kind*, *where* and *sort by*; Locks stays.
- The mining bot programs spec gets a note at Decision 2 that this replaces its TARGET action.
- `docs/Story v0.1.md`: the lesson's step.
- `dimenship/content/CLAUDE.md` (target kinds, the bot's kinds), `src/Dimenship.Core/CLAUDE.md` (the picker,
  save version 11), `src/Dimenship.ShellModel/CLAUDE.md` and the programs notes follow the code. The root `CLAUDE.md`
  says saves are version 9; it is corrected to the new version.

## How we know it works

1. Nearest Rock, one bot and two, flies the same run as today's `target = nearest rock`: same legs, work and landed.
2. `sort by locks low first / sort by distance low first`, two bots: no wait, as today's `with locks < 1`. Three bots
   on a field with two free rocks: the third goes to a taken rock and waits, rather than idling with no target.
3. `sort by locks high first / sort by distance low first`, two bots: both go to the same rock (focus).
4. A `where` no rock meets: no target, reading stops, and the report says no rock matched.
5. Equal keys pick the lower-numbered rock, whatever order the field lists them in.
6. The loader and the check refuse each malformed picker in Decision 5's list, by path.
7. A tag property on a test kind filters by `=` and `!=`, and a sort on it is refused.
8. Text, JSON and the tree round-trip; a version 11 save mid-trip finishes byte for byte; a version 10 save is
   refused.
9. The editor: stages drop only inside a target and only in order; changing the kind removes stages it cannot hold,
   and undo puts them back.
10. The campaign lesson ticks its step for the sort and for the `where` form, and a playthrough writes it and flies it.
11. The demo plays to its end; its re-recorded checkpoints load.

Long runs only when the owner says so.

## Left to the builder

- Names of types, files and JSON words beyond those shown; the catalog file's name.
- Whether stages are `RuleStep`s (Decision 6).
- The exact layout of the stage rows and the words of every hint and refusal.
- How a property's unit is shown in its number box, as long as it matches how the same quantity is shown elsewhere.
