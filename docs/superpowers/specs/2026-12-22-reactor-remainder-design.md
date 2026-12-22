# A reactor's run says what it loses

**Date:** 2026-12-22. **Issue:** #98. **Size:** a small change, presentation only.

## Goal

A reactor separates what its input already holds, so most of what goes in does not come out: 250 kg of Matter Mix
gives 50 kg of Basic Metals. Today the other 200 kg vanishes without a word, and a player watching the hold sees a
trip's 8,000 kg of Matter Mix become 1,600 kg of metal with nothing to say where the rest went. The game should say
it, where the player reads a reactor.

## Source material

- Issue #98 and its two comments of 2026-12-22 (the owner's answers).
- `docs/Dimenship World Rules.md` §5: part of the input is burnt in the separation and part is left as waste nothing
  aboard can use; a better reactor wastes less (the yield upgrade, GDD §5.11). Whether the waste is radioactive, and
  where it goes, is open question 10.
- The physics and story review of 2026-12-21, "Recovery and waste".

## Decisions

1. **One figure, worded LOST** (the owner). Burnt and wasted are not shown apart, because nothing in the game treats
   them differently: both leave the vessel and neither comes back. The split waits for a mechanic that makes it
   matter (waste kept aboard, a hazard, a trace, an upgrade acting on one only). "Part burnt, part waste" stays as the
   World Rules' explanation.
2. **The figure is worked out from the recipe, never stored.** A recipe's loss is the weight of its inputs less the
   weight of its output, `ItemArchetype.WeightOf` over each, and it is shown only when **every input and the output
   are weighed items** (kilograms) and the loss is above zero. Shipped, that is the four reactor recipes:
   `separate_basic` 200 kg, `separate_technical` 248.75 kg (it makes 1.25 kg), `synthesize_basic` 80 kg, `recycle_scrap` 8 kg. A factory
   recipe turns kilograms into counted pieces, and a piece's authored weight is not a claim about where the rest of
   the metal went, so factories show nothing. No state, save, event or content field changes. When the yield upgrade
   exists, the figure must follow the run as made, not the recipe alone (issue #98's second comment); that is the
   upgrade's work, not this one.
3. **The reactor's inspector, under JOB, one line per run** (the owner picked it over an event-log line and a running
   total). While the reactor has a recipe in hand or chosen:
   ```
   JOB    BASIC METALS 2 / 5
          EACH RUN 250 kg MATTER MIX → 50 kg · 200 kg LOST
   ```
   Every amount on the line keeps every digit (`250 kg MATTER MIX → 1.25 kg · 248.75 kg LOST`), because the loss is
   the difference of the amounts beside it and a shortened figure would not add up.
   With no recipe yet (a job whose source is not chosen, or no job) the line is hidden. An event-log line was
   rejected because a room's run writes no event, and adding one would be a kernel change and a line a minute; a
   running total was rejected because it needs a saved counter.
4. **The MAKE form, a total for the order** (the owner). Where the plan has jobs whose recipes lose something, TAKES
   gains one line, the sum of each job's runs times its recipe's loss: `1,000 kg LOST`. It is dim, like the other
   TAKES lines, with no icon. Shipped, only an order at a reactor has such a job, because a plan stops at what a
   reactor makes.

## What is left to the builder

- Where the one calculation lives: a small projection in `Core/Presentation` (the recipe's loss, null when it is not
  all weighed or not above zero), which both the inspector and the MAKE form call, with its own tests on the shipped
  catalog and on a recipe with a counted item.
- How the inspector finds the recipe in hand (the room's `Recipe` on the snapshot, or a field added to `RoomReport`).
- The arrow (`→`, U+2192) must be in the console's fonts; if it is not, `TO` replaces it.

## Done when

- A reactor's inspector shows its run's loss while it has a recipe, and the MAKE form at a reactor shows the order's
  total, both from the one calculation.
- Tests cover the four shipped reactor recipes, a factory recipe showing nothing, and a recipe with no loss.
- The suites pass and the Godot assembly builds; nothing in the kernel's state, the save or the content changes.
