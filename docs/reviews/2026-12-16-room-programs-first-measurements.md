Status: written at Task 8 of the room programs plan, 2026-12-17. One kernel fault was fixed (a room's
reading, below). Findings 4 and 7 are resolved by the owner's decisions of 2026-12-17 (commits
`feat: a slot is never sent a construction unit it does not need`, c5f617e, and `feat: anything in storage
can be ejected`, 3bc795b). Findings 1, 2, 3, 5 and 6 stay open for the owner; no rule, price, speed or
timing was changed for them.
# Room programs: the first measurements

The room programs (`docs/superpowers/specs/2026-12-16-room-programs-design.md`) are measured here before
any screen is built on them: what a tick costs, how long the large orders take, how a room's time divides,
and what random play found. A finding is something the rules do that a player would not expect; each is
pinned by a named test in `tests/Dimenship.Core.Tests/Orders/KnownStallTests.cs`.

## 1. What a tick costs

`tests/Dimenship.Core.Tests/Orders/TickCostMeasurement.cs` (explicit, run by hand in Release) keeps about
ten orders under way on the stocked default vessel (components, bulkheads, technical materials, modules,
frames and basic metals, each forced through its recipe) and times 4,000 ticks, best of five, against the
same goals placed as old plans (`PlanDraftEditor.Approve`, `CommitPlan`). The top-up that keeps ten orders
going runs outside the clock.

| Start | Rules | µs per tick | with a snapshot each tick | tasks in the registry |
| :--- | :--- | ---: | ---: | ---: |
| fresh | rooms | 37.5 to 40.1 | 79 to 81 | 47 (14.2 unfinished) |
| fresh | old plans | 57.6 to 58.3 | 108 to 111 | |
| after 60,000 ticks | rooms | 36.1 | 93.0 | 141 |
| after 60,000 ticks | old plans | 30.6 | 73.3 | (2 unfinished on average) |

The rooms are not materially slower: faster from a fresh start, about a fifth slower after 60,000 ticks,
when the old plans had only two unfinished tasks on average and the comparison is no longer like for like.
`StorageMath`'s set-aside, leaving and owed readings scan the task registry each time they are asked; at
these sizes that is not where the time goes, so the per-tick tally of unfinished hauls by storage and item
the brief allowed for was not built.

## 2. The large orders

`KnownStallTests.ALargeOrder_Finishes`, on the stocked default vessel, Reactor Alpha and Factory Alpha
both on Basic at the batch named. Ticks from the order to its completion; the limit is 200,000.

| Order | Batch 1 | Batch 5 |
| :--- | ---: | ---: |
| 4 bulkheads | 169 | 112 |
| 6 bulkheads | 231 | 160 |
| 10 bulkheads | 351 | 227 |
| 10 modules | 167 | 163 |

Every one finishes, far inside the limit. A batch of five saves a third of the time on bulkheads, where
the reactor's separation and the factory's assembly alternate with a changeover each, and almost nothing
on modules, whose time is the factory's own work.

## 3. A room's time (Task 5)

`RoomTimingTests`: on Basic at batch 1, a reactor worked 160 of 350 ticks, 457 permille (45.7%); the rest
is calls, changeovers and sending home. Full Load took 179 ticks (160 working) where Basic took 350: 511
permille of Basic's time, under the 600 the test allows.

## 4. Random play

`tests/Dimenship.Core.Tests/Orders/RandomPlayer.cs` plays one seed of one vessel: the stocked default
vessel, or the unfinished vessel with its slots prepared by `PrepareSpace` as play goes. For 6,000 ticks,
every 1 to 60 ticks, it does one thing a player can: order any item to storage, a bot to the hangar, a
construction unit or the bulkheads a slot still owes to a slot (one order in five with its jobs put in
random built rooms); cancel, hold, release or re-rank an order; eject; change a room's program or batch;
launch; unload a pad; recycle Scrap or prepare a slot. Refusals are logged and ignored. After every tick,
and around every accepted command, it checks three things: nothing appeared or vanished
(`MaterialLedger`, which counts storages, belts, runs in hand as their inputs, waiting Scrap and bots
away), no storage is over full (capacity, held volume, and held plus cargo aboard), and every room not
working names a true cause (checked against the state independently of `RoomReadings`, for three ticks
running, at once for `None`). Then it finishes with the player's remedies only, until every order has
finished or 200,000 ticks have passed: release, supply mined material (Matter Mix, 8 t at a time),
cancel and order again, eject, unload. One seed in ten is saved and loaded at a tick of its own and must
end its random part where its twin, never saved, does.

`RandomPlayTests` plays seeds 1 to 5 of each vessel in the quick suite (the fifth saved) and seeds 1 to
2,000 of each in the slow suite (one in ten saved). The brief asked for 100 in the quick suite; a hundred
of each took seven and a half minutes in Release on sixteen cores and ten of each two and a half minutes
in Debug, so the quick suite plays five, about seventy seconds in Debug, and the slow suite all of them.

### The runs

| Run | Stocked | Unfinished |
| :--- | :--- | :--- |
| First, seeds 1 to 100, remedies as briefed | 41 of 100 failed, every one with orders unfinished after 200,000 ticks | not finished (stopped to triage) |
| With finding 3's remedy (Debug) | 4 of 100 failed (finding 1 in seeds 6, 59 and 72, finding 2 in seed 24) | not finished (stopped to triage) |
| With findings 1 and 2's remedies (Release) | 0 of 100 failed | 4 of 100 failed (finding 4) |
| With finding 4's remedy, seeds 1 to 2,000 (slow, Release, about 54 and 100 minutes) | 1 of 2,000 failed (seed 730: random play's own remedy supplied a sliver of Matter Mix into a nearly full hold and ejected it again) | 35 of 2,000 failed (34 finding 6; seed 911 the room reading below, then finding 7) |
| With the room reading fixed and findings 6 and 7's remedies, seeds 1 to 2,000 (slow, about 54 and 105 minutes) | 0 of 2,000 failed | 1 of 2,000 failed (seed 10: random play ejected the hydrogen a reactor was waiting for each time the extractor brought it) |
| Random play never ejects what a room waits for, seeds 1 to 2,000 (slow) | 0 of 2,000 failed | stopped part way, superseded by the owner's decisions on findings 4 and 7 |
| **Final code** (both decisions built, no give-ups): seeds 1 to 500 and every seed above 500 that ever failed (502, 526, 543, 584, 722, 730, 816, 911, 924, 984, 1054, 1060, 1273, 1330, 1382, 1488, 1598, 1661, 1680, 1731, 1741, 1793, 1914, 1944), on each vessel; Release, 15 and 27 minutes | 0 of 524 failed | 0 of 524 failed |

The full two thousand of each vessel run once more after Task 12 removes the old rules (the coordinator,
2026-12-17); the slow test still plays them. The final set is the explicit test
`RandomPlay_FirstFiveHundred_AndEverySeedThatEverFailed`.

No session ever failed the material check, the full-storage check or a save's twin. One failed a room's
cause, once the check was held to the spec's "rooms, pads and the extractor all wait and say STORAGE
FULL": that is the kernel fault below. Every other failure was an order that never finished.

### The kernel fault fixed

**A room with no job left read `NO ORDERS` while its goods could not go home** (Unfinished seed 911; commit
`fix: a room with no job left says storage is full when its goods cannot go home`). Factory Alpha's last
modules waited in its buffer for room in a full hold, and the order they belonged to could not complete
until they landed. The call phase gave every empty room with no first job `NoOrders` without asking what
was still leaving it, though the kernel asks it for a refused call and mid-batch. It now says
`StorageFull` there. Pinned by `ARoomWithNoJobLeft_WhoseGoodsCannotGoHome_SaysStorageIsFull` and the seed
by `Unfinished911_...`.

### The remedies used

On the final code, the final set above (524 sessions of each vessel). A remedy used on an order is also
counted by the orders it was used on; an order cancelled and ordered again is a new order, so each
counts once.

| Remedy | Stocked: uses (orders) | Unfinished: uses (orders) |
| :--- | ---: | ---: |
| supply mined material | 35,417 | 54,410 |
| cancel and order again (`reorder`) | 2,494 (2,494) | 5,255 (5,255) |
| eject | 719 | 1,677 |
| release | 610 (610) | 952 (952) |
| unload | 46 | 0 |
| `dropped`: not ordered again (refused, or nothing aboard makes it) | 598 (598) | 1,008 (1,008) |
| `reorder in parts` (finding 3) | 216 (216) | 315 (315) |
| `cycle` (finding 1) | 11 (11) | 1 (1) |
| `prepare` (finding 6) | 0 | 35 (35) |

`abandoned` and `abandoned, hold full` are gone with findings 4 and 7: random play gives up on no order.
The last order finished by tick 119,630 on the stocked vessel (median 23,104) and 153,941 on the unfinished
one (median 42,892), inside the 200,000 the brief allows. Before the owner's decisions, the second slow
run (2,000 of each) used `abandoned` 123 times and `abandoned, hold full` 9 times.

### Findings

Findings 1, 2, 3, 5 and 6 are open: each needs a decision of the owner's, and fixing any one in the kernel
would add a rule the spec does not have. Each is pinned in `KnownStallTests` as it stands, and random play
finishes it with the remedy named, which a player would have to find. Findings 4 and 7 were decided by the
owner on 2026-12-17 and are built; random play no longer gives up on any order.

1. **Two rooms can wait on each other for good, and both say somebody is making what they lack**
   (`Seed72_TwoRoomsWaitOnEachOther_UntilTheirFirstOrderIsCancelledAndOrderedAgain`; Stocked seeds 6, 59 and
   72 in the first hundred). A room never skips its first job (`RoomList`). Factory Alpha's first job lacked
   Components that only a press job behind Factory Gamma's first job would make, and Gamma's first job lacked
   Components that only a press job behind Alpha's would make. Both read `MissingMaterial` with
   `SomebodyIsMakingIt` true, which is right by `SomebodyMakes`'s documented reading ("a job in another room
   is counted even when that room could be stuck") and false in play: nothing would ever move. Seen from the
   screen, the player is told to wait. Cancelling a waiting room's first order and ordering it again breaks
   it. The orders got there because two plans may count on the same free stock (the planner's supply rule):
   the components the first order planned on were taken by another. Random play's remedy waits ten game
   minutes after every room that could make the item is itself waiting, transitively.
2. **A full hold stops the extractor, and the reactor waiting on its hydrogen says somebody is making it**
   (`Seed24_AFullHoldStopsTheExtractor_WhileTheReactorReadsSomebodyIsMakingIt_UntilMatterMixIsEjected`). Matter
   Mix filled the hold to 999 permille; the extractor's 20 kg would not fit; Reactor Alpha's synthesis waited
   779 milli-units short of a kit, reading `MissingMaterial` with somebody making it, and every room behind it
   waited on the reactor. No room read `StorageFull`, which is what the player needed to hear: ejecting Matter
   Mix finishes it. Random play now ejects when the extractor or any line into the hold is stopped for room.
3. **An order too large for the hold's Matter Mix plans its whole metal on hydrogen** (`Unfinished1_...`;
   Unfinished seed 1, Stocked seed 2). Seven Launch Pad units on a vessel that cannot mine plan 2,095
   syntheses: 210 t of hydrogen at the extractor's third of a kilogram a tick, some 630,000 ticks. Supplying
   mined Matter Mix does not help, because a new plan of the whole order needs 210 t of it by separation,
   more than the hold takes, so the recipe choice (whole shortfall's cover, `ChooseRecipe`) picks hydrogen
   again. Ordering the same goods again in parts the hold can pay for finishes it. A screen should say why a
   large order chose synthesis, or the order should be split for the player; either is a rule.
4. **Resolved (c5f617e).** **Three construction units in a preparing slot make it unfinishable** (pinned
   by `ThreeUnitsInAPreparingSlot_FillItsBuffer_SoNoBulkheadCanEverArrive` until it was resolved;
   Unfinished seeds 4, 35, 45 and 52). An order may send a slot as many units as the player asks. A unit
   waits in the buffer until the space is ready, and a unit is 60,000 kg of hold, so three fill a buffer of
   50 permille. Then no bulkhead can arrive, the space is never ready, no unit commissions, and nothing can
   take a unit out of a facility's buffer: the slot is lost, its units with it, and an order still sending
   it anything waits while every room reads `NoOrders`. Of the seven this is the one that loses material: the kernel
   refuses a surplus of bulkheads at the order for exactly this reason (`RefuseSurplus`) and has no such
   rule for units. The fix the pattern suggests is to refuse, at the order, units beyond the one a slot
   still needs (counting its buffer, cargo aboard and unfinished orders), as `Owed` does for bulkheads; it
   is left to the owner because it is a new refusal a player meets. Random play cancelled such an order after
   2,000 ticks without room and did not order it again (`abandoned`). *The owner decided on 2026-12-17 that
   an order for more units than a slot still needs, or for another facility's unit, is refused at placing,
   in every space state until the slot is built; `DeliveryTests` pins the refusal, the stall test is gone,
   and so is `abandoned`.*
5. **An order for Scrap is accepted and waits for what nothing makes** (`AnOrderForScrap_IsAccepted_AndWaitsForWhatNothingMakes`;
   three in Stocked seed 1 alone). The plan has no job and a bare shortage of Scrap, the same shape as a
   shortage of mined Matter Mix, so a screen cannot tell "mine it" from "nothing makes it" by the plan.
   Only a cancel makes Scrap. Random play cancels it and does not order it again (`dropped`, which also
   counts re-orders refused or with nothing to make them).

6. **An order to a bare slot is accepted and waits, unnamed, until the player prepares the space**
   (`AnOrderToABareSlot_WaitsUnnamed_UntilItsSpaceIsPrepared`; 34 of the first slow run's 35 unfinished-vessel
   failures). `RequireDeliverable` accepts a bare slot because its supply line will be laid when its space
   is prepared; until then nothing is delivered, every room reads `NoOrders`, and the order sits with its
   goods made. Preparing the space delivers it, but preparing is not among the remedies the brief names,
   and nothing on the order says it is waiting for that. Random play prepares the space after 2,000 ticks
   (`prepare`).
7. **Resolved (3bc795b).** **The hold can fill with goods nothing removes, and then no remedy is left** (`Unfinished911_...`). Only
   Matter Mix, Hydrogen and Basic Metals are ejectable. Seed 911 filled the hold to 999 permille with
   components, modules, frames and construction units ordered to storage; with the ejectable stock gone,
   no mined material could come in and a room's last goods could not go home. The spec's two ways out
   (eject; convert in a reactor) both need something ejectable or convertible in the hold. Random play
   gives up the top order after 2,000 ticks of full storage with nothing ejectable left, or a room's
   first order after 2,000 tries to supply it (`abandoned, hold full`); what those orders left in a room
   stays there. *The owner decided on 2026-12-17 that anything in storage can be ejected, with the
   free-stock rule unchanged; the `ejectable` mark is gone. Random play now ejects as a person would (raw
   materials, then Scrap, then goods no order counts on, then any good, never what a waiting room needs),
   and `abandoned, hold full` is gone. Seed 911 finishes by ejecting.*

What the remedies counted as ordinary, and not findings: cancelling and ordering again an order whose
planned stock another order took (`reorder`), which is the planner's documented supply rule, and
supplying Matter Mix to rooms waiting for it.
