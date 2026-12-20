Status: a record of the first measurements, taken 2026-12-17 at Tasks 8 and 9 of the room programs plan on
preliminary numbers. It is not measured again: tuning comes later, and the owner has asked for no measuring
until then. Section 1 compares the rooms with the old plans, which have since been deleted. More than one
kernel fault was found and fixed: a room with no job left that read `NO ORDERS` while its goods could not go
home (below), finding 8 (below), and, after this was written, a room reading `NO ORDERS` while its return
waited on a full storage (Stocked seed 605, fixed at Task 12). Findings 4 and 7 are resolved by the owner's decisions of 2026-12-17 (commits
`feat: a slot is never sent a construction unit it does not need`, c5f617e, and `feat: anything in storage
can be ejected`, 3bc795b). Finding 8 was a kernel fault against the spec and is fixed (a room counts goods
already on their way as help coming). Findings 1, 2, 3, 5 and 6 changed no rule, price, speed or timing:
the screens word each as a reading the player can act on, and the owner keeps 1, 3 and 5 as they stand (cancel
and order again; split a large order; cancel an order for Scrap). What stands is listed in
`docs/reviews/2026-12-16-known-issues.md`. Section 5, the unfinished vessel played by orders, was added at
Task 9 (2026-12-17): every slot finishes, first or not, in all sixteen runs.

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
random built rooms); cancel, hold, release or re-rank an order; eject (a raw material, or one time in four
any good with free stock); change a room's program or batch;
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
| Both decisions built, no give-ups: seeds 1 to 500 and every seed above 500 that ever failed (502, 526, 543, 584, 722, 730, 816, 911, 924, 984, 1054, 1060, 1273, 1330, 1382, 1488, 1598, 1661, 1680, 1731, 1741, 1793, 1914, 1944), on each vessel; Release, 15 and 27 minutes | 0 of 524 failed | 0 of 524 failed |
| Review fix round 1, the same set: a room is remedied only once the false-cause check accepts its reading, a refused re-order fails the session, a re-order keeps its recipe and rooms, the random part ejects any good one time in four | 39 of 524 failed (below) | not finished (stopped to correct the player) |
| The same set, with random play's two miscounts below corrected; Release, 14 and 25 minutes | 0 of 524 failed | 0 of 524 failed |
| Review fix round 2 (ruling R19: a recycling waits for Scrap on its way, is otherwise ordered again on an ordinary recipe, and only an order for Scrap is dropped), the same set; Release, 13 and 24 minutes | 0 of 524 failed | 0 of 524 failed |
| **Final code**, finding 8 fixed (a room counts goods on their way as help coming), seeds 1 to 100 on each vessel | 0 of 100 failed; 71 seeds finished at another tick (median 10 later), because random play's remedies read the reading | 0 of 100 failed; 80 at another tick (median 10 later), the same reason |

The full two thousand of each vessel run once more after Task 12 removes the old rules (the coordinator,
2026-12-17); the slow test still plays them. The final set is the explicit test
`RandomPlay_FirstFiveHundred_AndEverySeedThatEverFailed`.

The 39 of fix round 1 were random play's own, which the old `dropped` had hidden. In 25 (seeds 45, 48, 53, 105
and others) a recycling order whose Scrap had gone was ordered again with its recipe kept, planned a run short
of Scrap, which nothing makes, and was cancelled and ordered again until the session passed 500 re-orders.
Fix round 1 dropped such a re-order, which was itself a give-up: its goal, Basic Metals, is made by
separation and synthesis, and some were dropped while their Scrap was still in a room or on its way home.
Since fix round 2 (ruling R19) random play waits while Scrap is coming, and otherwise orders the remainder
again without the recycling recipe, an ordinary plan with the rooms kept where it can use them
(`reorder (other recipe)`), which must then finish like any order; only an order for Scrap itself is
dropped. In 14 (seed 71 first) a bot order was cancelled with
one of its bots on its way home, and ordered again for that bot too; the hangar refused it, rightly (`The
hangar has no place for another bot.`): the cancelled order's bot still lands. Random play now orders again
what the cancelled order will not bring, as it already did for a slot's deliveries. A player who made the same
mistake meets the same refusal and can answer it by ordering one fewer; nothing in the kernel was changed.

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
by `Unfinished911_...` until review fix round 1 moved the seed (finding 7 is now pinned on seed 171).

### The remedies used

On the final code, the final set above (524 sessions of each vessel). A remedy used on an order is also
counted by the orders it was used on; an order cancelled and ordered again is a new order, so each
counts once. Since review fix round 1 each cancel and new order is counted under the reason it was made,
and only one: an order the player cancels and does not order again is counted under that reason and under
`dropped (nothing makes it)` as well, and one ordered again without its recipe is counted under
`reorder (other recipe)` instead of the reason that cancelled it.

| Remedy | Stocked: uses (orders) | Unfinished: uses (orders) |
| :--- | ---: | ---: |
| supply mined material | 34,987 | 54,857 |
| `reorder (double-booked)`: a room lacks what nobody makes, and the hold's free stock is short of the kit | 1,289 (1,289) | 2,343 (2,343) |
| `reorder (stock gone)`: an order with no job left waits for stock nobody makes | 605 (605) | 1,003 (1,003) |
| `reorder on mined material`: an order waiting on hydrogen, once mined material pays for a new plan | 712 (712) | 1,595 (1,595) |
| `reorder (kit free)`: the same, with the kit free in the hold but no built line from it to the room | 0 | 0 |
| eject | 1,668 | 3,102 |
| release | 586 (586) | 932 (932) |
| unload | 42 | 0 |
| `dropped (nothing makes it)`: not ordered again, an order for Scrap itself | 592 (592) | 991 (991) |
| `reorder (other recipe)`: a recycling with no Scrap coming, ordered again on an ordinary recipe | 52 (52) | 68 (68) |
| a new plan refused (fails the session) | 0 | 0 |
| `reorder in parts` (finding 3) | 248 (248) | 362 (362) |
| `cycle` (finding 1) | 8 (8) | 0 |
| `prepare` (finding 6) | 0 | 20 (20) |

`abandoned` and `abandoned, hold full` are gone with findings 4 and 7: random play gives up on no order.
The last order finished by tick 124,791 on the stocked vessel (median 23,014) and 156,540 on the unfinished
one (median 43,576), inside the 200,000 the brief allows. Before the owner's decisions, the second slow
run (2,000 of each) used `abandoned` 123 times and `abandoned, hold full` 9 times.

### Findings

Findings 1, 2, 3, 5 and 6 are open: each needs a decision of the owner's, and fixing any one in the kernel
would add a rule the spec does not have. Each is pinned in `KnownStallTests` as it stands, and random play
finishes it with the remedy named, which a player would have to find. Findings 4 and 7 were decided by the
owner on 2026-12-17 and are built; random play no longer gives up on any order. Finding 8 was a kernel
fault against the spec and is fixed.

1. **Two rooms can wait on each other for good, and both say somebody is making what they lack**
   (`Seed6_TwoRoomsWaitOnEachOther_UntilTheirFirstOrderIsCancelledAndOrderedAgain`; Stocked seeds 6, 59 and
   72 in the first hundred, and 6, 50, 103, 151 and 208 on the final code). A room never skips its first job (`RoomList`). Factory Alpha's first job lacked
   Components that only a press job behind Factory Gamma's first job would make, and Gamma's first job lacked
   Components that only a press job behind Alpha's would make. Both read `MissingMaterial` with
   `SomebodyIsMakingIt` true, which is right by `SomebodyMakes`'s documented reading ("a job in another room
   is counted even when that room could be stuck") and false in play: nothing would ever move. Seen from the
   screen, the player is told to wait. Cancelling a waiting room's first order and ordering it again breaks
   it. The orders got there because two plans may count on the same free stock (the planner's supply rule):
   the components the first order planned on were taken by another. Random play's remedy waits ten game
   minutes after every room that could make the item is itself waiting, transitively.
2. **A full hold stops the extractor, and the reactor waiting on its hydrogen says somebody is making it**
   (`Seed150_AFullHoldStopsTheExtractor_WhileTheReactorReadsSomebodyIsMakingIt_UntilMatterMixIsEjected`; found on
   Stocked seed 24, pinned on seed 150 since review fix round 1). On seed 24, Matter
   Mix filled the hold to 999 permille; the extractor's 20 kg would not fit; Reactor Alpha's synthesis waited
   779 milli-units short of a kit, reading `MissingMaterial` with somebody making it, and every room behind it
   waited on the reactor. No room read `StorageFull`, which is what the player needed to hear: ejecting Matter
   Mix finishes it. Since finding 8's fix a room also counts goods on their way to storage as help coming
   even when storage is full and they cannot land, the same misreading in another place. Random play now ejects when the extractor or any line into the hold is stopped for room.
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
   Only a cancel makes Scrap. Random play cancels it and does not order it again (`dropped (nothing makes
   it)`, which counts orders for Scrap and nothing else; a recycling whose Scrap is gone is ordered again on
   an ordinary recipe, and a refused new plan fails the session).

6. **An order to a bare slot is accepted and waits, unnamed, until the player prepares the space**
   (`AnOrderToABareSlot_WaitsUnnamed_UntilItsSpaceIsPrepared`; 34 of the first slow run's 35 unfinished-vessel
   failures). `RequireDeliverable` accepts a bare slot because its supply line will be laid when its space
   is prepared; until then nothing is delivered, every room reads `NoOrders`, and the order sits with its
   goods made. Preparing the space delivers it, but preparing is not among the remedies the brief names,
   and nothing on the order says it is waiting for that. Random play prepares the space after 2,000 ticks
   (`prepare`).
7. **Resolved (3bc795b).** **The hold can fill with goods nothing removes, and then no remedy is left** (`Unfinished171_...`; found on Unfinished seed 911, pinned on seed 171, which ejects a bulkhead and two dock
units, since review fix round 1). Only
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
8. **Resolved.** **A room said nobody is making what it lacks while it was on its way home** (review fix
   round 2, ruling R19 point 4; `ARoomSaysSomebodyIsMakingIt_WhileWhatItLacksIsOnItsWayHome`, turned round
   by the fix). A cancel left a press run as 80 kg of Scrap waiting in Factory Alpha; a recycling that needs
   it read `MissingMaterial` with `SomebodyIsMakingIt` false the whole time the Scrap was put down and
   carried home, and then finished without the player. `SomebodyMakes` counted a passive source and a job
   with runs left, nothing else, so goods already made and coming home (Scrap, or a finished job's goods on
   their return) were not help coming. Both doc comments defined it that narrowly: the field's opened with
   "whether something will bring Missing without the player" but then named only the source and the jobs,
   so the first version of this entry overstated it. Spec Decision 6 says the room "says whether help is
   coming", and that is what binds. *Fixed: `SomebodyMakes` now also counts what is already made and on its
   way to storage (Scrap waiting in a room, a return or unloading to the hold not fully landed, a run of an
   order's job in hand or waiting to be put down, whatever its order), any amount; a delivery to a slot,
   goods set aside for or staying in another room, and a pad's hold nobody unloads are not. `RoomTests`
   pins each case. Goods that cannot land for a full storage still count, which is finding 2's misreading
   and stays open with it. A reading only: no room calls, waits, orders or hauls differently.*

What the remedies counted as ordinary, and not findings: cancelling and ordering again an order whose
planned stock another order took (`reorder (double-booked)`, counted so only when the hold's free stock is
short of the room's kit), which is the planner's documented supply rule, and supplying Matter Mix to rooms
waiting for it. The first version of this paragraph also called every other cancel and new order ordinary,
and it was not: random play remedied a room reading "missing, nobody makes it" on its second tick, before
the false-cause check (three ticks) could fail a reading that was false, so a room told nobody makes it
beside a full kit free and reachable in the hold would have been counted as an ordinary re-order and never
reported (the review's Important 1). Since review fix round 1 such a room is remedied only once the check
has held its reading three ticks and accepts it; a false one fails the session. On the final code none did
(`reorder (kit free)` is 0), and `cycle`'s re-orders (finding 1), the re-orders on mined material (finding
3's family) and the re-orders of an order whose stock went (`reorder (stock gone)`) are counted apart.

## 5. The unfinished vessel, played by orders (Task 9)

> **Measured again, 2026-12-20.** `unfinished_vessel` is deleted: its bare slots are the default vessel's, and
> the same scripts now play that vessel on its own opening hold (6,200 kg of Basic Metals and 1,500 kg of
> Matter Mix, where this section's had 6,300 kg and 1,500 kg of Hydrogen). Every slot finishes in all sixteen
> runs. Batch 1 and batch 5 finish on the same ticks, so each row below is both.
>
> | First choice | Policy | First slot finished | Second | Third | Fourth slot finished | t mined by then |
> | :--- | :--- | ---: | ---: | ---: | ---: | ---: |
> | reactor_b | attentive | 3,012 | 4,963 | 7,323 | 9,843 | 496 |
> | reactor_b | relaxed | 6,418 | 14,561 | 24,963 | 36,805 | 392 |
> | factory_b | attentive | 3,407 | 6,527 | 8,918 | 11,438 | 584 |
> | factory_b | relaxed | 7,723 | 14,627 | 24,963 | 36,805 | 392 |
> | factory_c | attentive | 3,408 | 6,530 | 8,921 | 11,443 | 584 |
> | factory_c | relaxed | 7,724 | 14,627 | 24,962 | 36,805 | 392 |
> | dock_b | attentive | 2,616 | 5,738 | 8,129 | 11,089 | 568 |
> | dock_b | relaxed | 5,577 | 13,014 | 23,404 | 36,838 | 392 |
>
> Nobody ejects before the fourth slot. The opening is not what made the attentive player faster: the old
> opening, played on this same build, finishes its reactor_b and dock_b runs within 6 ticks (attentive) and
> 127 ticks (relaxed) of these. The rest is the kernel's changes since the tables below were taken. Pad 1 is
> still built at 146 and the first miner still flies at 222. A misspent opening now takes 1,312 Components,
> and builds Pad 1 at 91,124 and the miner at 95,562, about 26 and a half hours. What follows is the
> first measurement, as it was written.

`UnfinishedPlayTests` plays `tools/Dimenship.Replay/scripts/unfinished/first-*.json`, one script per first
choice, under the two ways of playing (`attentive` relaunches the craft the tick its hold is unloaded,
`relaxed` rests ten minutes), with every room at batch 1 (its own) and at batch 5 (the script's `batch`):
sixteen runs, none ignored. Each slot's bulkheads are one order for what its space still owes, and each
construction unit an order into the slot's buffer, as BUILD sends it; the trips are unloaded with UNLOAD.
The player ejects 10,000 kg of Matter Mix, or all of it that is free, whenever the pad, or a room with goods
going home to the hold, says storage is full, and cancels an order whose room has said for a game minute that it lacks something nobody
is making (mined material excepted, because it is flying miners for it). Both moves are the player's own,
written in `UnfinishedPlay`; the kernel does nothing for it. No price, speed, program time, starting stock
or test bar was changed.

**The opening.** Pad 1's unit and the first miner are ordered at tick 0 from the opening hold, which pays for
both. Pad 1 is built at 146 and the miner is ready and flies at 222, under both ways of playing and both
batch sizes, inside the 600 ticks the spec allows (`Pad1IsBuilt_AndTheFirstMinerFlies_WithinThe600Ticks`).

| First choice | Policy | Batch | First slot finished | Second | Third | Fourth slot finished |
| :--- | :--- | ---: | ---: | ---: | ---: | ---: |
| reactor_b | attentive | 1 | 5,467 | 11,907 | 20,036 | 28,963 |
| reactor_b | attentive | 5 | 3,544 | 7,376 | 12,184 | 17,412 |
| reactor_b | relaxed | 1 | 6,902 | 15,335 | 26,021 | 37,908 |
| reactor_b | relaxed | 5 | 6,884 | 15,236 | 25,823 | 37,692 |
| factory_b | attentive | 1 | 6,188 | 11,908 | 20,037 | 28,964 |
| factory_b | attentive | 5 | 3,975 | 7,375 | 12,183 | 17,411 |
| factory_b | relaxed | 1 | 7,823 | 15,296 | 26,021 | 37,908 |
| factory_b | relaxed | 5 | 7,742 | 15,197 | 25,823 | 37,692 |
| factory_c | attentive | 1 | 6,189 | 11,911 | 20,040 | 28,969 |
| factory_c | attentive | 5 | 3,976 | 7,378 | 12,186 | 17,416 |
| factory_c | relaxed | 1 | 7,824 | 15,296 | 26,020 | 37,908 |
| factory_c | relaxed | 5 | 7,743 | 15,197 | 25,822 | 37,692 |
| dock_b | attentive | 1 | 4,747 | 10,469 | 18,598 | 28,967 |
| dock_b | attentive | 5 | 3,112 | 6,512 | 11,320 | 17,412 |
| dock_b | relaxed | 1 | 5,778 | 13,330 | 24,256 | 37,988 |
| dock_b | relaxed | 5 | 5,589 | 13,114 | 24,175 | 37,772 |

The slots after the first follow the build order each script names: the first choice, then the other three in
the order reactor_b, factory_b, factory_c, dock_b.

Every run finishes all four slots. A run goes on to its `endTick`, 100,000, and the player keeps mining and
ejecting after its last slot, so what finishing took is counted only up to the tick the fourth slot was built.
The report's `Facilities finished` section gives both, and the test prints the first (whole-run counts in
the last two columns, labelled so):

| First choice | Policy | Batch | Up to the fourth slot: ejects | t ejected | t mined | Whole run: ejects | t ejected | t mined |
| :--- | :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| reactor_b | attentive | 1 | 91 | 910 | 1,496 | 478 | 4,780 | 5,344 |
| reactor_b | attentive | 5 | 30 | 300 | 888 | 480 | 4,800 | 5,360 |
| reactor_b | relaxed | 1 | 0 | 0 | 400 | 51 | 510 | 1,072 |
| reactor_b | relaxed | 5 | 0 | 0 | 400 | 51 | 510 | 1,072 |
| factory_b | attentive | 1 | 91 | 910 | 1,496 | 478 | 4,780 | 5,344 |
| factory_b | attentive | 5 | 30 | 300 | 888 | 480 | 4,800 | 5,360 |
| factory_b | relaxed | 1 | 0 | 0 | 400 | 51 | 510 | 1,072 |
| factory_b | relaxed | 5 | 0 | 0 | 400 | 51 | 510 | 1,072 |
| factory_c | attentive | 1 | 91 | 910 | 1,496 | 478 | 4,780 | 5,344 |
| factory_c | attentive | 5 | 30 | 300 | 888 | 480 | 4,800 | 5,360 |
| factory_c | relaxed | 1 | 0 | 0 | 400 | 51 | 510 | 1,072 |
| factory_c | relaxed | 5 | 0 | 0 | 400 | 51 | 510 | 1,072 |
| dock_b | attentive | 1 | 91 | 910 | 1,496 | 478 | 4,780 | 5,344 |
| dock_b | attentive | 5 | 30 | 300 | 896 | 481 | 4,810 | 5,368 |
| dock_b | relaxed | 1 | 0 | 0 | 408 | 51 | 510 | 1,072 |
| dock_b | relaxed | 5 | 0 | 0 | 400 | 51 | 510 | 1,072 |

The relaxed player builds all four slots on about 400 t of Matter Mix and never ejects before its last slot;
all 51 of its ejects come after it, when the slots are done and it keeps flying. The attentive player mines 888 to 896 t (batch 5) and 1,496 t (batch 1) by its fourth slot, two to almost four
times what the same four slots took the relaxed one, and throws 300 to 910 t of it out again: it relaunches the
tick its hold is unloaded, so it fills the hold faster than the rooms spend it. Storage is not what is too
small, since the relaxed player finishes with the same hold and no eject; the attentive player mines several
times what it uses. Before the room programs the attentive player stalled at the third slot in all four of its
runs with the hold full (`docs/reviews/2026-12-16-known-issues.md`, section 1); ejecting as a person would is
what lets it finish now, first. No run cancelled anything: the double-booking remedy is written but was not needed on these build orders. A run
ends near 38,000 ticks for the relaxed player whatever the batch, because mining paces it, and near 29,000
(batch 1) or 17,400 (batch 5) for the attentive one, whose rooms are the limit, so the larger batch saves
two fifths of its time. The first slot alone is quickest on Launch Pad Beta (3,112 to 5,778 ticks across
the four ways), whose space costs least.

**A misspent opening** (`AVesselThatMisspentItsMetals_StillGetsAMiner`). 1,260 Components ordered at
tick 0 take the opening's metal, which Pad 1's and the miner's orders also counted on (Decision 6). The
player cancels Pad 1's order, whose room says nobody is making the metal it lacks. Ordered again it would
plan on Matter Mix: a miner is being made, and the kernel's fallback to hydrogen (kilogram economy,
Decision 5) counts a miner being made as a way to mine, even one waiting on the same metal and with no pad to
fly from. So the player reads the plan before placing it, and while Pad 1 is unbuilt orders the metal a plan
lacks by name from hydrogen (`synthesize_basic`), then Pad 1 once it is in storage. The miner is ready at
1,414 and Pad 1 is built at 90,524, about 25 operational hours, as before the room programs. Whether the
fallback should also ask for a pad to fly from is the owner's: it would be a new rule, so it is reported here
and not built.

**Two experiment runs stall by double-booking under policies that never cancel.** With the old scheduler
gone, `e1-b-urgent.json` under queue order and `e1-c-held-out.json` under replenishment leave an order waiting
for Components nobody is making: the expedition's bulkheads (B) or the scripted repairs (C) call Components
another order's own pressing put in storage for its modules. That is Decision 6 as written, and the remedy
is the player's; neither policy cancels. `ControllerTests.ADoubleBookedOrder_WaitsForWhatNobodyIsMaking_UnderAPolicyThatNeverCancels`
pins both.
