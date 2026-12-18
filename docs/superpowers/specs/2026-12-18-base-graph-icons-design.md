# The base graph reads in icons, the inspector teaches them

Status: Draft, awaiting the owner's approval (short design, a small change)

## Goal

Cards on the base graph cut their text short during play. A factory's headline carries the room's whole
wait sentence (`NEEDS 800 kg BASIC METALS · NOBODY IS MAKING IT`) at body size, its setup line carries a
recipe in words (`FACTORY · BASIC METALS FROM MATTER MIX`, longer still during a changeover), and the wide
Resource Storage card cuts names like `TECHNICAL MATERIALS`. The ellipsis hides exactly the words the
player needs.

The cards should say the same things with icons: a **stage icon** for what the facility is doing, **item
icons** with their amounts for what it makes and lacks. The inspector on the right shows the same icons
**with their words beside them**, so a player learns each icon there and can then read the graph by icons
alone. This is the project owner's idea and its reason (2026-12-18).

## Source material

- The project owner's request in conversation, 2026-12-18: icons instead of names on the base graph, an
  icon for the stage, the right panel showing icons and text so the player memorises them slowly.
- `dimenship/scripts/ui/focus/CLAUDE.md` (cards, unbuilt slots, the construction phase line) and
  `dimenship/scripts/ui/CLAUDE.md` (icons through `IconSlot`, palette, conditions, inspector width).
- Issue #94, which takes the warning mark out of this change (Decision 6).

## Goals, non-goals, anti-goals

- **Goals.** No card line on the base graph is cut in ordinary play at the resting zoom. Every stage a
  card can show has an icon. The inspector pairs each of those icons with its words.
- **Non-goals.** No change to the kernel or to `Presentation/`; no change to edges, belts or pips (the belt
  already draws item icons on the selected edge and above the resting step); no new colours.
- **Anti-goals.** An icon with no words anywhere (the player could never learn it). A card and an inspector
  that name one state two ways: the card shows the same reading in icons and the inspector shows that
  reading in icons and words. A colour outside `ShellPalette`, or an icon that carries its own colour.

## Approaches

1. **A structured wait reading in `Presentation/`** (`WaitReading`), which `WaitText` words and the card
   draws. Needed only for the help-is-coming mark, whose facts are private to `WaitText`. Moved, with that
   mark, to issue #94.
2. **The card reads the snapshot's public room fields** (`RoomState.Wait`, `RoomState.Missing`) and the
   standings and phases it already reads, and maps them to icons in the shell. **Chosen.** Without the
   warning mark nothing it needs is private, so nothing is copied out of `WaitText`.
3. **The card parses the wait sentence.** Rejected: the first rewording of `WaitText` breaks the icons in
   silence.

## Decisions

1. **The stage icon.** The card's headline gains a stage icon before its reading, tinted in the reading's
   colour (warn, fault, ok, dim, as today). Its name comes from one shell table beside `Conditions` (the
   glyph `Conditions.Standing` already returns and the card throws away today is the start of it), read by
   the card and the inspector alike:

   | Reading | Icon |
   | :--- | :--- |
   | Room working, non-room Working, unbuilt `ProducingUnit`, pad's craft under way | `status/active` |
   | `NoOrders`, non-room Idle, Not built | `status/idle` |
   | `OrdersHeld`, Held (standing or phase) | `control/pause` |
   | `ChangingOver` (wait or standing) | `status/time` |
   | `NoPower`, Throttled | `status/energy` |
   | `StorageFull` | `status/capacity` |
   | Blocked (standing or phase) | `status/blocked` |
   | `MissingMaterial`, non-room Waiting, `Queued`, construction `Waiting` | `status/queue` |
   | `WaitingForDelivery`, `InTransit` | `status/incoming` (new) |
   | `GoodsLeaving`, clearing scrap | `status/outgoing` (new) |
   | `Complete` (commissioning) | `status/commissioning` (new) |

   `status/alert` is deliberately unused here: issue #94 gives it to the warning mark.

2. **What the headline says beside the icon.** Whatever the icon already says may be dropped from the
   words; a reading (a count, an amount, ticks left) always stays. A room missing material reads
   `[queue] [item] 800 kg` (the item and quantity from `RoomState.Missing`, quantity through
   `Labels.ShortQuantity`). A changeover keeps its ticks (`[time] 42T`). Short words that fit may stay
   beside their icon; the builder trims each until no headline is cut at the resting zoom.

3. **The setup line is a recipe in icons.** The input items' icons, `→`, the output's icon:
   `[matter mix] → [basic metals]`; a two-input recipe shows both inputs. During a changeover:
   `current ⇒ next`, each a recipe in icons. The `FACTORY ·` prefix goes: the card's facility icon and
   title already say it. A facility set up for nothing reads `UNCONFIGURED` in words, since there is
   nothing to draw.

4. **An unbuilt slot's phase line** draws its phase icon (table above) and keeps the word where it fits.
   `DOUBLE-CLICK TO BUILD` stays words, because it is an instruction. `PREPARING 4/6` becomes
   `[bulkhead] 4/6`, the material from `snapshot.PreparationMaterial`, never a named id.

5. **Storage cells are an icon over an amount.** The wide card's cells draw the item icon over its amount,
   and the name leaves the cell; the narrow card's rows (the hangar's bots included) draw icon and amount.
   The names move to the card's tooltip, which lists every item shown with its name and amount.

6. **The warning mark is not in this change.** Whether help is coming for missing material is private to
   `WaitText`; making it public is issue #94's refactor. Until then the card shows what is missing and the
   tooltip and inspector say whether anyone is making it.

7. **The tooltip carries the sentence.** A card's tooltip keeps (or gains) the full words: the condition's
   `Explain` as today, which already includes the room's wait sentence.

8. **The inspector teaches.** STATUS and WAIT draw the stage icon beside their words; each job row draws its
   output item's icon; LOCAL STORAGE and a storage's item rows draw the item icon beside the name, where
   they do not already. The side zone's fixed width rule holds: an icon takes row height, and nothing asks
   for width.

9. **New art.** Four icons: `status/incoming`, `status/outgoing`, `status/commissioning` and `item/scrap`
   (Scrap, catalog id `scrap`, has none). Flat, single-colour, tinted at runtime like their siblings, made
   with the repository's `svg-icon-maker` skill, each with its `.import` sidecar from the editor at
   `svg/scale=2.0`.

## Left to the builder

- Where the stage icon sits in `NodeCard`'s header line, and how `Status` takes it (an overload or a
  parameter).
- The exact trimmed words per stage (Decision 2), judged on screen.
- Whether a recipe with many inputs needs a cap on icons shown.

## How it is checked

It is visual only: no kernel, `Presentation/` or content change, so no new tests.

- `dotnet build dimenship/Dimenship.csproj` compiles, and the four suites still pass (they should not
  move, since nothing they cover changes).
- The editor imports the four new SVGs. Godot crashes on a malformed SVG, so the run below is also their
  check.
- One play of the game, Unfinished vessel then Free play, reaching the common stages: working, waiting for
  delivery, a changeover, missing material, and an unbuilt slot from queued through commissioning. No card
  line is cut at the resting zoom, and the inspector shows each icon with its words. Stages hard to reach in
  one play (no power, storage full, goods leaving, blocked) are checked by reading the mapping table in code.
- The notes are updated: `dimenship/scripts/ui/focus/CLAUDE.md` (the card lines and storage cells) and
  `dimenship/scripts/ui/CLAUDE.md` (the stage icon table beside `Conditions`, the inspector's icons).
