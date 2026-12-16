# The unfinished vessel's first choices

Status: the measurement was not taken. Everything but it is built. The co-input room fix landed and
the stopgaps are out, but six of the eight runs stall at the second slot, so the table below is still empty
and no price is recommended or changed. What was found, and the two runs that do finish all four, is in
`docs/reviews/2026-12-16-known-issues.md` (section 1).

## What was to be measured

The spec (`docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md`) asks which slot a player
should finish first: for each of reactor_b, factory_b, factory_c and dock_b as the first choice, play
the opening under the `attentive` and `relaxed` policies and record the tick each facility is
finished, then say whether any first choice gets all four built sooner under both, and by how much.
That is what tells us whether the prices in `unfinished_vessel.json` make the choice a real one.

## Why it cannot be taken yet

No slot is ever finished, in any of the eight runs (four first choices, two policies, 100,000 ticks
each). One order for 3.8 or more bulkheads never completes, because one input of a two-input run
fills the factory's shared buffer while its co-input waits behind a frozen belt
(`docs/reviews/2026-12-16-co-input-deadlock.md`). The cheapest preparation is six bulkheads. Ordering
them three at a time (`SpacePreparation.BatchLimit`) did not help: the first batch is committed into an
empty hold with matter still arriving, and it freezes the same way. The proper fix is drafted in
`docs/superpowers/specs/2026-12-16-co-input-room-design.md` (Status: Draft) and awaits the owner.

The measurement is a single run of `tools/Dimenship.Replay` per script and policy once that lands.
`EverySlot_CanBeFirst_AndAllFourAreFinished` is written and is `[Ignore]`d until then; removing the
attribute is the check that the fix reached the replay.

## What was measured

Identical in all eight runs, from the replay runs of Tasks 8 and 8b:

| What | Tick |
| :--- | ---: |
| Pad 1 built | 180 |
| First miner ready in the hangar | 298 |
| First trip leaves | 298 |
| First bulkhead batch stalls for good | about 1,500 |

With a throwaway batch limit of 1,000 bulkheads' worth (one run, `first-reactor_b` under `attentive`,
not committed) reactor_b was built at tick 6,694 and factory_b at 15,662, and factory_c stalled on the
11th of its 16 bulkheads (the order committed at tick 21,652 never completes). A limit of 2,000 got
reactor_b to tick 6,082 and factory_b to 14,395. So smaller batches get two slots through, and even
single bulkheads deadlock eventually. These numbers show the deadlock's shape and say nothing about
whether the prices are right, since a batch of one is not what a player would do.

## The table, to fill in

| First choice | Policy | 1st | 2nd | 3rd | 4th | All four built at |
| :--- | :--- | ---: | ---: | ---: | ---: | ---: |
| reactor_b | attentive | | | | | |
| reactor_b | relaxed | | | | | |
| factory_b | attentive | | | | | |
| factory_b | relaxed | | | | | |
| factory_c | attentive | | | | | |
| factory_c | relaxed | | | | | |
| dock_b | attentive | | | | | |
| dock_b | relaxed | | | | | |

When it is filled, this file should say whether any first choice finishes all four sooner under both
policies and by how much, and recommend prices. Until the owner says so, prices are not final.

## A design issue for the owner, found in Task 10's playtest

CONFIRM PREPARE ordered the first batch of bulkheads at once (spec Decision 3 as first written). On the opening hold that
took the 2.4 Basic Metals meant for Pad 1, then waited for Matter Mix the vessel does not have. A first-time
player who prepared a slot before building Pad 1 therefore stalled, and EMERGENCY SYNTHESIS on Reactor
Alpha was the only way back (seen in the Task 10 playtest). The spec asked for the immediate
order, so it was kept at the time. Options for the owner: leave it and say so on the bare plate, hold the order until
Pad 1 is built, or have PREPARE only start the preparation and leave ORDER BULKHEADS to a second press.

**Resolved 2026-12-16.** The owner chose the third option, and it is built: CONFIRM PREPARE fixes the price and
lays the supply line and orders nothing; ORDER BULKHEADS is a second, separate press (spec Decision 3, amended).
`PreparingFirstTests` pins that preparing first leaves the opening Basic Metals free and Pad 1 is built on the
same tick as it would have been.
