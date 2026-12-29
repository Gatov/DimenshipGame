Status: recorded 2026-12-16 after the co-input room change; brought up to date 2026-12-18, when the room
programs were built (`docs/superpowers/specs/2026-12-16-room-programs-design.md`). Sections 1, 3, 4, 5, 6, 8
and 10 are **closed**, each marked with why; section 2 is kept for the record; section 7's reading has changed;
section 9 stands. What stands on the room programs is listed first, under "Standing", and was brought up to
date again after the final fix wave of 2026-12-18 (`.superpowers/sdd/2026-12-16-room-programs/final-findings.md`).

# Known issues

## Standing on the room programs

Each of these is the rules working as the owner chose, or a gap in what the screen says. None has a rule
change planned; the player's answer is given with each. The room programs' random-play findings are in
`docs/reviews/2026-12-16-room-programs-first-measurements.md`, pinned in `KnownStallTests`.

- **Two orders that need each other's output wait on each other** (finding 1). A room never skips its first
  job, so two rooms whose first jobs each wait for the other's later job stand still. The screen names the
  loop (`ARE WAITING ON EACH OTHER`). Cancel one and order it again, or move the order for the part to the top.
  Random play met it with three factories that waited on each other for Components (Stocked seed 888, 2026-12-26). The game
  named the loop and the simulated player did nothing about it for the 200,000 ticks a session has to finish in. With the
  Components order moved to the top, every order was finished about 1,200 ticks later.
- **Very large hydrogen-fed orders take days** (finding 3). **Closed 2026-12-18** (reactor program spec): no
  order is tied to hydrogen. A reactor uses it while storage has no Matter Mix and goes back to rock after at
  most ten runs. A vessel that cannot mine is still slow.
- **Two orders can count on the same factory parts**, and one then waits for parts nobody is making.
  **Closed 2026-12-25** (`docs/superpowers/specs/2026-12-25-tasks-book-their-material-design.md`): stock is set aside for one task, from the top of the
  ranking down, and what the other lacks is a need of its own.
- **A factory on a starting program stops at a part nobody makes** (the same spec, Decision 4: chosen, "yes, keep the
  stop"). A vessel's first order for Bulkheads waits for Components. The inspector says the two ways out: queue the part
  above what waits for it, or run a program that makes it. No shipped program does
  (`StartingProgramTests.OnAVesselWithOneFactory_BulkheadsStopForWantOfComponents`, `.ComponentsQueuedAboveThem_GetThemGoing`).
- **What booking costs, knowingly** (the same spec, Decision 10):
  - Booked stock can sit: Bulkheads at #1 hold their metal while they wait for Components.
  - A task queued below one that booked the same material waits for it, so Components queued *under* the Bulkheads that
    need them get no metal until they are moved up or more is made.
  - A queued task a reactor cannot start stops that reactor, and with one reactor no metal is made for anything. Hold or
    cancel it (`StartingProgramTests.AQueuedTaskAReactorCannotStart_StopsIt`).
  - A part queued by hand beside a program that makes it may be made twice: the order does not count as coming until it is
    loaded.
  - A program's task whose reason has gone holds its stock until its facility's batch is done.
- **A program's task that never starts stops others from making the same.** A program that sets a job for Modules and then
  overwrites it with the Frame that waits for them holds a Modules task it never begins. The task counts as coming, so a
  factory that would make them sees no need. The Frame says that nobody is making them and gives the two ways out
  (`PromisedHelpTests.AFactoryKeptIdleByATaskThatNeverStarts_IsNoHelp`). Put the line for the parts below the one for the
  Frame, or queue the Modules.
- **Two orders for a slot may count on the same finished goods**, placed while paused: an order books what its job takes and not its
  goal. The one that gets none then says `WAITING: NONE IN STORAGE · NOBODY IS MAKING THEM`, as before. BUILD and ORDER
  BULKHEADS place such orders. What another *task* has booked they do not count (since 2026-12-25). MAKE HERE always makes the whole
  amount.
- **Two bots of one frame on their way home may change places on the line** (bot equipment spec, Decision 9). Units of a frame are alike, and the
  first to land brings home the bot whose work was done first. So a bot can stand in the hangar while its refit's order still waits for the
  other unit, for as long as that one takes. The bot is free and has its new parts, and the order finishes by itself. It takes two factories
  (`RefitTests.AnEarlierRefitOfTheSameBot_WaitingForItsUnit_CanStillBeHeld_AndSaved`).
- **What the vessel needs of Scrap leaves out the Scrap already on its way from a room.** `Needs.Coming` counts neither what a refit
  under way will leave nor what a cancelled run left waiting in its room, so a program that reads `need Scrap` may ask for some that is
  coming. Nothing is made twice for it, since no recipe makes Scrap, and a room short of Scrap does say that some is coming
  (`RoomHelp`).
- **A delivery to a slot takes booked stock of its goal.** The task that booked it lacks it until the order's own goods are made. It
  needs a recipe that takes a Bulkhead or a construction unit, and none does today (booking spec, *What came out differently*).
- **Two factories can each wait for a part only the other has a line for** (#114). It takes programs the player wrote, whose
  last line overwrites the line for the part and which never ask `job lacks material`. Neither makes any, and that is the
  programs working as written. **What they say was closed 2026-12-26**: each said `BEING MADE`, and now both say
  `NOBODY IS MAKING THEM` (`PromisedHelpTests.TwoFactoriesWaitingForTheSamePart_AreNoHelpToEachOther`, and
  `.TwoFactoriesWaitingForEachOthersParts_AreNoHelpToEachOther` for a longer round). Give one factory a program that makes the
  part, or have both ask what their job lacks.
- **A stock order for metal keeps the source it was placed with** (found by the review of 2026-12-18). Ordered
  with no Matter Mix aboard it is planned on hydrogen, and stays on hydrogen after a trip lands rock. Cancel it and
  order again. **Closed 2026-12-18** (the owner): the composer offers each source by name and the order keeps the one
  the player chose, as a manual instruction. It still waits for that source rather than turning to another.
- **Technical Materials wait while any metal is needed, whatever the orders' rank** (reactor program spec,
  Decision 3, known and chosen; still so under the booking spec, Decision 10). With orders that keep coming they can wait for
  good. The screens name it (`REACTORS ARE MAKING BASIC METALS FIRST`). Hold the orders that take metal, order the Technical
  Materials at the reactor (since 2026-12-25 a reactor takes its queue before any need), or give the reactor a program of your
  own with the two lines swapped
  (`KnownStallTests.AReactorThatAsksForMetalFirst_KeepsTechnicalMaterialsWaiting_UntilItsProgramAsksForThemFirst`).
  Random play met it in eleven of its 4,000 sessions on the rules before booking, each with open orders that took more metal than
  storage can hold, and all eleven finished once the player wrote such a program (2026-12-24, #116). Those sessions have not been
  played again on the new rules.
- **A reactor that makes needed metal before its queue can wait for material its queue has booked** (Stocked seed 348,
  2026-12-26). On a program of the player's with that order of lines, the queued orders have the Matter Mix and the hydrogen
  set aside, so the metal line finds neither, and the queue below it is not reached. Storage was nearly full of construction
  units, and the simulated player kept ejecting hydrogen, so no more came to help. Give the reactor a program that takes its
  queue first: every order was then finished about 4,600 ticks later.
- **A reactor on its shipped program loses a third of its time when Matter Mix comes late** (Unfinished seeds 1641 and 1855,
  2026-12-28). Each time the mix runs out it changes over to Void Dust and back, 60 ticks each way, and in between makes only a
  little metal. In these two sessions, whose orders take about 680 t of metal, that was more than 400 times, and they finished
  5,199 and 17,087 ticks after the 200,000 a random-play session is given. Bring the mix before it runs out, or give the reactor
  a program that loads Void Dust only when storage is nearly full. The simulated player does the second in these two sessions
  (`RandomPlayer.PlayedOnOptimizedPrograms`), and both finish with more than 50,000 ticks to spare.
- **A program that never loads Void Dust can go round and round beside a nearly full storage** (Unfinished seed 1855, 2026-12-28).
  The collector fills the last of the room with dust. The simulated player threw out Technical Materials to make room, and a
  reactor told to make those first spent nearly all its Matter Mix on making them again, for the last 110,000 ticks it was given.
  Let the program burn Void Dust when storage is nearly full, or eject something no order needs.
- **A program that keeps a stock takes material from the orders beside it** (Stocked seed 1849). **Closed 2026-12-25**: its
  task books after every order. It gets nothing while the orders above it lack the same material.
- **An order for Scrap that nothing makes waits** (finding 5). Only a cancel makes Scrap. The plan says
  `NOTHING ABOARD MAKES SCRAP`; cancel the order.
- **An order to a bare slot waits until its space is prepared** (finding 6). The order list says
  `WAITING: PREPARE THIS SPACE FIRST`. No screen control places such an order.
- **A full hold stops the extractor** (finding 2): a reactor waiting on hydrogen reads that help is coming
  while the hydrogen cannot land. Ejecting from the hold frees it.
- **After a misspent opening Pad 1 takes about a day of hydrogen.** With the opening metal pressed into
  components, the reactor makes the rest from hydrogen by itself and Pad 1 is built at tick 86,024, about 24 game hours
  (`UnfinishedPlayTests.AVesselThatMisspentItsMetals_StillGetsAMiner`). A player who does this restarts.
- **A plan does not say how long what it lacks will take.** It says `BEING MADE` and no time, and its estimate is the job's
  own, as if everything it takes were in storage.
- **Power draw fell with the treatment lines**: 9,800 to 9,000 on the vessel built out, 6,350 to 5,950 at the
  unfinished opening. Nothing was retuned for it.
- **The base graph's flow-band label is drawn over its percentage** on some routes. Older than the room
  programs.
- **An unbuilt room's card reads `0 JOBS`.**
- **Text is small at 1024x768.**
- **Godot prints an ObjectDB leak warning at exit** (and "1 resources still in use"), on every run, the
  checkpoint check included. Older than the room programs.
- **VIEW ORDER may not scroll the order list to the order on a real mouse press** (unconfirmed). One process
  frame may fall before the list's container has sorted its cards (`OperationsFocus`), so the scroll would aim
  at a card not yet placed. The capture tour, which presses the button from code, saw it scroll; nobody has seen
  a press by hand miss. To be hardened if the owner's play sees it.
- **An order may name an already built room as its delivery place, and its goods then go straight home.**
  The kernel does not refuse one at placing (the owner's to decide). No screen can place one: the composer and
  the inspector send goods to storage or to an unbuilt slot. Were one placed, the call would also read what its
  delivery makes the room send home a tick late, since `CallTally` does not count it.
- **The content version is still 0.3.0 though the content changed** with the room programs (the owner's to
  decide). A save names its content by that version, so a save from before reads as the same content.
- **An armed CANCEL disarms in the tick between two runs.** The armed CANCEL says what the second press costs,
  the Scrap warning while a run would become Scrap and a plain confirmation otherwise (`OrderList.ArmedCancel`);
  in the tick between two runs that changes, the card disarms, and the player presses twice again.
- **The export command wrote the build and then did not exit.** On the room programs' last export
  (`tools/export-demo.sh` at 4e51f38) Godot wrote the whole build and then stayed running until its 15-minute
  limit ended it; the build was complete and its fourteen checkpoints loaded. Seen again on 2026-12-26, waiting on idle
  MSBuild processes. With `MSBUILDDISABLENODEREUSE=1` set, the next export ended by itself in 11 seconds.
- **`schematics.json` still says "a priority" in a note**, though there is no priority. Content is not edited in
  this wave; the note is the owner's to reword with the next content change.
- **Formulas written twice, which can drift apart.** Each is right today and is checked by tests, but each lives
  in two places with nothing making them one: a job's runs left (`RoomList.RunsLeft`, and the save's batch check
  and the projections that count runs), the gate on what a room sends home (`StorageMath.SendingHome` and the
  rooms' own step), and what fits in a room (`StorageMath.RoomToSend` and the call's own reading). A change to one
  without the other would make a screen say something the kernel does not do.

## Before the room programs

The co-input room change (`docs/superpowers/specs/2026-12-16-co-input-room-design.md`) made a large
order complete, and the unfinished vessel's stopgaps came out with it (Task 6 of
`docs/superpowers/plans/2026-12-16-co-input-room.md`). The owner stopped hunting for cases at "the first
ten minutes of play are fine", which the first-ten-minutes check bears out (below), and asked for simpler
rules next. This file is the list of what is still open, so that none of it is rediscovered as a surprise.
Each section says what happens, how to see it, whether master has it too, and where any work in progress
lives.

## 1. The hold fills and blocks the third slot

**Closed (room programs, Task 9).** Every first choice finishes all four slots under both players, at batch 1
and at batch 5. The attentive player ejects Matter Mix when the hold is full, as a person would (room programs
spec, Decision 5); that is what it lacked here. It still mines several times what it uses (888 to 1,496 t by its
fourth slot, against about 400 t for the relaxed player, which never ejects before its last slot), so the hold
fills because it never stops mining, not because storage is too small. The new table is beside the old one below,
and all sixteen runs are in the measurements review, section 5.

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

On the room programs, batch 1 (every room's own), the same eight runs:

| First choice | Policy | Facilities finished |
| :--- | :--- | :--- |
| reactor_b | attentive | reactor_b 5467, factory_b 11907, factory_c 20036, dock_b 28963 |
| reactor_b | relaxed | reactor_b 6902, factory_b 15335, factory_c 26021, dock_b 37908 |
| factory_b | attentive | factory_b 6188, reactor_b 11908, factory_c 20037, dock_b 28964 |
| factory_b | relaxed | factory_b 7823, reactor_b 15296, factory_c 26021, dock_b 37908 |
| factory_c | attentive | factory_c 6189, reactor_b 11911, factory_b 20040, dock_b 28969 |
| factory_c | relaxed | factory_c 7824, reactor_b 15296, factory_b 26020, dock_b 37908 |
| dock_b | attentive | dock_b 4747, reactor_b 10469, factory_b 18598, factory_c 28967 |
| dock_b | relaxed | dock_b 5778, reactor_b 13330, factory_b 24256, factory_c 37988 |

**Reproduce.** `dotnet run --project tools/Dimenship.Replay -- dimenship/content
tools/Dimenship.Replay/scripts/unfinished/first-reactor_b.json attentive`, and read `Facilities finished`
and `Controller commands`. No case is ignored any more: `UnfinishedPlayTests.EverySlot_CanBeFirst_AndAllFourAreFinished`
runs all sixteen (`[Category("Slow")]`).

**Master.** Cannot be told apart: master stalls on the first order (the co-input deadlock), so it never
reaches a second slot.

**Work in progress.** None.

## 2. The first slot was slow

*Kept for the record.* On the room programs Pad 1 is built at 146 and the first miner flies at 222, under both
players (`UnfinishedPlayTests.Pad1IsBuilt_AndTheFirstMinerFlies_WithinThe600Ticks`).

**What happens.** Before the kilogram economy six bulkheads took about 19,800 ticks (attentive) to 20,400
(relaxed) to arrive, so the first slot was built at 20,304 and 20,915, and the second miner queued behind them
at Factory Alpha until about 20,120. Measured again on content 0.3.0 (first choice reactor_b): the six
bulkheads arrive at 1,866 (attentive) and 2,736 (relaxed), Reactor Beta is built at 3,251 and 6,639, and the
attentive player's second miner, ordered at 1,174, is ready at 1,651. Pad 1 is built at 205, the first miner is
ready and flies at 282, and the second trip leaves at 508 (attentive). This section is kept for the record;
the pacing is now the balance document's (`docs/design/balance.md`).

**Reproduce.** The replay above; `Controller orders` gives the ready ticks.

**Master.** Not comparable (master never completes the order).

**Work in progress.** None. This is pacing, for the owner's playtest.

## 3. Amend can leave surplus that waits forever

**Closed (room programs).** There is no amend: an order is cancelled and placed again (spec, "What goes away").

**What happens.** Amending a plan down does not net what the plan already holds in a buffer, so a surplus
stays there and the plan never completes.

**Reproduce.** Order 2.5 modules (p2) and 1 frame (p3); `Advance(600)`; `AmendPlan(p2, 1500)`; `Advance(200)`
or `Advance(400)`; `CancelPlan(p3)`. p2 never completes.

**Master.** Not checked.

**Work in progress.** The stopped fix is on branch `claude/co-input-room-round2-wip`.

## 4. A lone order waits forever beside free stock its own work would spend

**Closed (room programs).** Stock no longer waits at a buffer for an order: a room calls whole kits from
storage, and what a cancel leaves goes home (spec, Decisions 4 and 9). The sequence below names old plans and
cannot be played on orders.

**What happens.** An order whose work would draw free stock already at a buffer can wait for good beside it.

**Reproduce.** Order 5 modules, `Advance(1200)`, cancel, then order 1.5 modules.

**Master.** Yes, master has it too.

**Work in progress.** The same branch, `claude/co-input-room-round2-wip`.

## 5. Three liveness paths are bounded but not proven

**Closed (room programs).** All three went with the old plans: relinquish, reassign and amend are no longer
commands, and a cut call or delivery is cut to what it loaded.

`RelinquishStock` / `ReassignStock` (not offered by the shell), an arrival after a cut (a cover remainder no
hold leg absorbs, or cargo an amend's cut left aboard), and an amend's trim. Each is bounded by the stock it
moves and lasts only while the giver's floor counts it; the co-input spec's Decision 2 lists them.

## 6. A plan that needs no tasks never completes

**Closed (room programs).** An order to storage the hold's free stock already covers completes when it is
placed.

Ordering what the hold already covers leaves the plan Active for ever. Pre-existing, not caused by the room
change.

## 7. Two late orders under the `replenishment` controller

**Closed 2026-12-25** (`docs/superpowers/specs/2026-12-25-tasks-book-their-material-design.md`): stock is set aside for one task, so both runs below finish
(`ControllerTests.EveryScriptedDemandOfTheExperiment_IsDelivered`), and the test that pinned them is gone.

*Changed (room programs, Task 9).* On orders, replenishment's first frame restock in e1-c (`robot_frame#2`)
waits for Components nobody is making, and every order behind it in Factory Alpha waits too: another order
called the Components it counted on (spec, Decision 6), and replenishment never cancels. Queue order does
the same to e1-b's upgrade modules. Both were pinned by
`ControllerTests.ADoubleBookedOrder_WaitsForWhatNobodyIsMaking_UnderAPolicyThatNeverCancels`. The old reading:

Under `replenishment` the controller orders from the state, so once a run diverges its later orders move.
Two came out later and were accepted by the owner: the smoke script's `frame` and e1-c's `campaign_frames`
(`docs/reviews/2026-12-16-co-input-room-replays.md`).

## 8. Priority does not jump the room queue

**Closed (room programs).** Priority levels are gone; orders are ranked, and a room follows the rank (spec,
Decision 2). The test that pinned the reading below went with `e1-b-manual.json` and the improved controller.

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

*Stands.* The seeded check is now the room programs' random play (`RandomPlayTests`), which plays every
command on both vessels. The price measurement stays untaken: the numbers are preliminary, and the owner has
asked for no measuring until tuning starts.

Neither the seeded property check nor the exhaustive sweep (Task 5 of the co-input plan) exist. The
first-choice table in `docs/reviews/2026-12-16-unfinished-vessel-first-choices.md` is therefore not filled
in, and no price was changed. Four of the eight runs (every first choice under the relaxed player) finish
all four slots since the kilogram economy, which is a data point and not the measurement.

## 10. A held plan's room keeps a large kit out for good

**Closed (room programs).** The improved controller is gone, and a held order keeps no room: a hold lets its
batches go and cuts its calls to what they loaded (spec, Decision 2). `situation-b-contested.json` now ranks
the frames to the top instead of raising them, and Dock Alpha is built.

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

*Done.* The rule set this file was written against (per-owner floors, the head owner, the cover trim) took four
design rounds and still had the open paths above. The owner asked for simpler rules, and the room programs
replaced it; what stands on them is at the top of this file.
