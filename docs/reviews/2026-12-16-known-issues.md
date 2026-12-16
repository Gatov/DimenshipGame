# Known issues after the co-input room change

Status: recorded 2026-12-16. Nothing here is being fixed in this branch.

The co-input room change (`docs/superpowers/specs/2026-12-16-co-input-room-design.md`) made a large
order complete, and the unfinished vessel's stopgaps came out with it (Task 6 of
`docs/superpowers/plans/2026-12-16-co-input-room.md`). The owner stopped hunting for cases at "the first
ten minutes of play are fine", which the first-ten-minutes check bears out (below), and asked for simpler
rules next. This file is the list of what is still open, so that none of it is rediscovered as a surprise.
Each section says what happens, how to see it, whether master has it too, and where any work in progress
lives.

## 1. The hold fills with Basic Metals and blocks the second slot

**What happens.** In six of the eight first-choice runs of the unfinished vessel
(`EverySlot_CanBeFirst_AndAllFourAreFinished`, 100,000 ticks each) the first slot is built (about tick
20,300) and the second never is. Its order (`bulkhead#6`) is committed and never completes. At the end
Resource Storage is full (`basic_metals 77170/80000`), and the returns into it (`factory_a_return`,
`reactor_b_return`) read `DestinationFull`. The policy keeps mining into a nearly full hold. This is not the
co-input deadlock (`docs/reviews/2026-12-16-co-input-deadlock.md`), which the room change removed. It may be
the replay policy's fault (it never stops mining) or the economy's (nothing consumes metals while the
second slot waits); it was not investigated.

| First choice | Policy | Facilities finished |
| :--- | :--- | :--- |
| reactor_b | attentive | reactor_b 20304; the other three not finished |
| reactor_b | relaxed | reactor_b 20915, factory_b 27752, factory_c 36039, dock_b 50251 |
| factory_b | attentive | factory_b 20300; the other three not finished |
| factory_b | relaxed | factory_b 20911, reactor_b 27162, factory_c 35576, dock_b 49781 |
| factory_c | attentive | factory_c 20302; the other three not finished |
| factory_c | relaxed | factory_c 20913; the other three not finished |
| dock_b | attentive | dock_b 20302; the other three not finished |
| dock_b | relaxed | dock_b 20913; the other three not finished |

**Reproduce.** `dotnet run --project tools/Dimenship.Replay -- dimenship/content
tools/Dimenship.Replay/scripts/unfinished/first-reactor_b.json attentive`, and read `Facilities finished`
and `Unfinished work`. The six cases are ignored by name in `UnfinishedPlayTests`, each citing this file; the
two that finish still run (`[Category("Slow")]`).

**Master.** Cannot be told apart: master stalls on the first order (the co-input deadlock), so it never
reaches a second slot.

**Work in progress.** None.

## 2. The first slot is slow

**What happens.** Six bulkheads take about 19,800 ticks (attentive) to 20,400 (relaxed) to arrive, about 5.5
operational hours, so the first slot is built at 20,304 and 20,915. The second miner is ordered at tick 1,641
(attentive) or 3,441 (relaxed) and is not made until about 20,120 or 20,731, because it queues behind the
bulkheads at Factory Alpha (room is first come, first served). The first ten minutes themselves are fine:
Pad 1 is built at 180, the first miner is ready and flies at 298, and the second trip leaves at 668
(attentive). Nothing reads frozen or blocked in the first 3,600 ticks, but nothing is fitted either.

**Reproduce.** The replay above; `Controller orders` gives the ready ticks.

**Master.** Not comparable (master never completes the order).

**Work in progress.** None. This is pacing, for the owner's playtest.

## 3. Amend can leave surplus that waits forever

**What happens.** Amending a plan down does not net what the plan already holds in a buffer, so a surplus
stays there and the plan never completes.

**Reproduce.** Order 2.5 modules (p2) and 1 frame (p3); `Advance(600)`; `AmendPlan(p2, 1500)`; `Advance(200)`
or `Advance(400)`; `CancelPlan(p3)`. p2 never completes.

**Master.** Not checked.

**Work in progress.** The stopped fix is on branch `claude/co-input-room-round2-wip`.

## 4. A lone order waits forever beside free stock its own work would spend

**What happens.** An order whose work would draw free stock already at a buffer can wait for good beside it.

**Reproduce.** Order 5 modules, `Advance(1200)`, cancel, then order 1.5 modules.

**Master.** Yes, master has it too.

**Work in progress.** The same branch, `claude/co-input-room-round2-wip`.

## 5. Three liveness paths are bounded but not proven

`RelinquishStock` / `ReassignStock` (not offered by the shell), an arrival after a cut (a cover remainder no
hold leg absorbs, or cargo an amend's cut left aboard), and an amend's trim. Each is bounded by the stock it
moves and lasts only while the giver's floor counts it; the co-input spec's Decision 2 lists them.

## 6. A plan that needs no tasks never completes

Ordering what the hold already covers leaves the plan Active for ever. Pre-existing, not caused by the room
change.

## 7. Two late orders under the `replenishment` controller

Under `replenishment` the controller orders from the state, so once a run diverges its later orders move.
Two came out later and were accepted by the owner: the smoke script's `frame` and e1-c's `campaign_frames`
(`docs/reviews/2026-12-16-co-input-room-replays.md`).

## 8. Priority does not jump the room queue

Room at a buffer is first come, first served: a newer, more urgent order waits behind older kits, and priority
ranks selection only among work that has room. That is the owner's decision (2026-12-16).

## 9. Task 5 was not built, and the first-choice price measurement was not taken

Neither the seeded property check nor the exhaustive sweep (Task 5 of the co-input plan) exist. The
first-choice table in `docs/reviews/2026-12-16-unfinished-vessel-first-choices.md` is therefore not filled
in, and no price was changed. Two of the eight runs (reactor_b and factory_b under the relaxed player) do
finish all four slots, which is a data point and not the measurement.

## Next step: simpler room rules

The current rule set (per-owner floors, the head owner, the cover trim) took four design rounds and still has
the open paths above. The owner has asked for simpler rules next.
