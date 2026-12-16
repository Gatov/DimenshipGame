# Known issues after the co-input room change

Status: recorded 2026-12-16. Nothing here is being fixed in this branch.

The co-input room change (`docs/superpowers/specs/2026-12-16-co-input-room-design.md`) made a large
order complete, and the unfinished vessel's stopgaps came out with it (Task 6 of
`docs/superpowers/plans/2026-12-16-co-input-room.md`). The owner stopped hunting for cases at "the first
ten minutes of play are fine", which the first-ten-minutes check bears out (below), and asked for simpler
rules next. This file is the list of what is still open, so that none of it is rediscovered as a surprise.
Each section says what happens, how to see it, whether master has it too, and where any work in progress
lives.

## 1. The hold fills and blocks the third slot

**What happens.** Measured again after the kilogram economy (Task 6 of
`docs/superpowers/plans/2026-12-16-kilogram-economy.md`; content 0.3.0). Under the relaxed player every
first choice now finishes all four slots. Under the attentive player each builds its first two slots (by
about tick 7,100) and the third never is: its bulkhead order (`bulkhead#8`, 16 bulkheads) is committed and
stops one run short, with Resource Storage full (953 permille on average over the run, 1,000 at its peak) and
the returns into it (`reactor_b_return`) reading `DestinationFull`, while the feed out of it waits on the 60 kg
of metal it lacks. The attentive player relaunches the tick a pad is unloaded, 8,000 kg of Matter Mix every
226 ticks, and the bulkhead chain spends it more slowly than that (the treatment lines carry 11 kg a tick),
so the hold fills. This is not the co-input deadlock (`docs/reviews/2026-12-16-co-input-deadlock.md`). It may
be the replay policy's fault (it never stops mining) or the economy's; it was not investigated. Before the
kilogram economy the same stall came one slot earlier, at the second, in six of the eight runs.

| First choice | Policy | Facilities finished |
| :--- | :--- | :--- |
| reactor_b | attentive | reactor_b 3251, factory_b 6567; factory_c and dock_b not finished |
| reactor_b | relaxed | reactor_b 6639, factory_b 16359, factory_c 26864, dock_b 38736 |
| factory_b | attentive | factory_b 3567, reactor_b 7141; factory_c and dock_b not finished |
| factory_b | relaxed | factory_b 8097, reactor_b 15557, factory_c 26066, dock_b 37938 |
| factory_c | attentive | factory_c 3569, reactor_b 7145; factory_b and dock_b not finished |
| factory_c | relaxed | factory_c 8098, reactor_b 15559, factory_b 26067, dock_b 37938 |
| dock_b | attentive | dock_b 2929, reactor_b 6505; factory_b and factory_c not finished |
| dock_b | relaxed | dock_b 5748, reactor_b 13209, factory_b 23717, factory_c 37698 |

**Reproduce.** `dotnet run --project tools/Dimenship.Replay -- dimenship/content
tools/Dimenship.Replay/scripts/unfinished/first-reactor_b.json attentive`, and read `Facilities finished`
and `Unfinished work`. The four attentive cases are ignored by name in `UnfinishedPlayTests`, each citing this
file; the four that finish still run (`[Category("Slow")]`).

**Master.** Cannot be told apart: master stalls on the first order (the co-input deadlock), so it never
reaches a second slot.

**Work in progress.** None.

## 2. The first slot was slow

**What happens.** Before the kilogram economy six bulkheads took about 19,800 ticks (attentive) to 20,400
(relaxed) to arrive, so the first slot was built at 20,304 and 20,915, and the second miner queued behind them
at Factory Alpha until about 20,120. Measured again on content 0.3.0 (first choice reactor_b): the six
bulkheads arrive at 1,866 (attentive) and 2,736 (relaxed), Reactor Beta is built at 3,251 and 6,639, and the
attentive player's second miner, ordered at 1,174, is ready at 1,651. Pad 1 is built at 205, the first miner is
ready and flies at 282, and the second trip leaves at 508 (attentive). This section is kept for the record;
the pacing is now the balance document's (`docs/Dimenship Balance.md`).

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

Since the kilogram economy it costs more. In e1-b (situation B), the expedition's ten bulkheads ready in 1,858
ticks under queue order, in 1,686 with one priority on the expedition (`e1-b-manual.json`), and in 978 under the
improved controller, which holds the upgrade (988 on a quiet vessel, `e1-b-alone.json`). The upgrade's admitted
kits are 800 kg each and hold Factory Alpha's room ahead of the expedition, so the hold readies it and the
priority barely does. Before, one priority came within a minute of the improved controller.
`ExperimentTests.InSituationB_OnePriorityOnTheExpedition_ReadiesItSoonerThanQueueOrder_ButNoLongerMatchesTheImprovedController`
pins the new reading.

## 9. Task 5 was not built, and the first-choice price measurement was not taken

Neither the seeded property check nor the exhaustive sweep (Task 5 of the co-input plan) exist. The
first-choice table in `docs/reviews/2026-12-16-unfinished-vessel-first-choices.md` is therefore not filled
in, and no price was changed. Four of the eight runs (every first choice under the relaxed player) finish
all four slots since the kilogram economy, which is a data point and not the measurement.

## 10. A held plan's room keeps a large kit out for good

**What happens.** Two replays under the `improved` controller never finish, since the kilogram economy made a
construction unit's kit most of a facility buffer. Both belong to the simpler room rules.

- **e1-c-held-out.json.** The improved controller holds its own restock plans (`bulkhead#1`, `robot_frame#2`)
  while departing repairs want Factory Alpha, and a held plan keeps its kit's room (the Core notes' room rule).
  Factory Beta's construction unit needs 733 permille of Factory Alpha's buffer (10,000 kg of metal is 400, the
  unit itself 333), which never fits beside them. Admission is a task-id prefix, so every repair ordered after
  the unit (repair_3 to repair_7) waits behind it, the controller never releases its restock because the repairs
  still want the factory, and Factory Alpha's buffer stands empty from about tick 1,500 to the end. Queue order
  and replenishment finish everything. C is held out and is not tuned, so
  `ControllerTests.UnderTheImprovedController_EveryScriptedDemandOfTheExperiment_IsDelivered("e1-c-held-out.json")`
  is ignored by name, citing this entry.
- **situation-b-contested.json.** The expedition's ten frames, raised to High, reach Launch Pad Alpha's hold
  before its construction unit. A frame is 80 permille of a facility buffer, so the ten take 800, and the unit's
  333 never fits: `dock_a_supply` stops at 600 of 1,000 milli, `DestinationFull`, and Dock Alpha is never built.
  Under queue order and replenishment the unit lands first and Dock Alpha is built at 691. No test pins it.

**Reproduce.** `dotnet run --project tools/Dimenship.Replay -- dimenship/content
tools/Dimenship.Replay/scripts/e1-c-held-out.json improved` (and `situation-b-contested.json improved`), and
read `Unfinished work`.

**Master.** Not reachable before the kilogram economy: the units were a small part of a buffer.

**Work in progress.** None. Raising the scripts' stock does not help.

## Next step: simpler room rules

The current rule set (per-owner floors, the head owner, the cover trim) took four design rounds and still has
the open paths above. The owner has asked for simpler rules next.
