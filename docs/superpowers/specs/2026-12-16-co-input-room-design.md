# Room for a Run's Other Inputs — Design

Date: 2026-12-16
Status: Built, 2026-12-16 (Task 4 of `docs/superpowers/plans/2026-12-16-co-input-room.md`). What is still open is in `docs/reviews/2026-12-16-known-issues.md`.
Approved by the owner, 2026-12-16 (lines book room at loading); the other three questions are
settled below as the designer's calls, for the owner to overturn
Amended 2026-12-16 at plan review, by the designer: admission left the hold-back out while booking
counted it, so a buffer at the admission edge refused even a kit's own missing input, for good.
Decisions 2 and 3 now count one reserve everywhere, and the proof is rewritten to match.
Revised at Task 4 by the designer after measurement; owner accepted the two replenishment losses and
first-come room, 2026-12-16. The first build of Decisions 2 to 4 lost 200 ready demands across the 48
replays. Decisions 2, 3 and 4 and the proof are restated below for what was built instead: the
configured schematic keeps no floor, floors belong to an owner, a task with no run left to start
keeps no input kit, the head owner alone books past its floor, and work queued by hand counts the
plans' surplus. The measurements are in `docs/reviews/2026-12-16-co-input-room-replays.md`, section 2.
Revised in fix round 1 of Task 4, 2026-12-16, on the designer's ruling after review: the shell's
Cancel reached the step the proof had left open and ended in a wait for good. A plan covered by stock
it did not make now stops making the rest, a task with nothing left to deposit keeps no output floor,
and the steps the proof does not discharge are stated with their bounds (Decision 2).

**Superseded, 2026-12-18, by `2026-12-16-room-programs-design.md`:** rooms call whole kits from storage that always fit (its Decision 5), and the room budget, admission and claims this design built are deleted. Kept as history.

## Goal

**Any single order the planner accepts eventually completes, on any vessel, given its inputs exist.**
"Given its inputs exist" means the raw materials are in the hold or can be made aboard, the vessel has
the power to run the work, and the hold has room for the finished goods. "Eventually" means in a
finite number of ticks. Throughput is still allowed to vary: an order may finish some ticks later
than it does today, and a facility may still switch back and forth between stages. An order must
never wait for good.

Today the kernel breaks this. On Free play, one order for 3.8 or more bulkheads, or 2.5 or more
Robot Modules, never completes. A bigger buffer only moves the threshold
(`docs/reviews/2026-12-16-co-input-deadlock.md`, "the diagnosis" below). This spec fixes it in the
kernel, states the invariant the fix keeps, and says how to prove the fix is deadlock-free rather
than unlikely to deadlock.

With several orders, the promise is weaker. A plan may still wait behind priority, a hold, or stock
another plan holds. It may never wait in a cycle over room.

## Source material

- The diagnosis: the tick-by-tick trace, the thresholds, four reverted prototypes with their
  `replay-diff` counts, and the ablations. Its numbers are quoted here as "prototype" numbers.
- GDD §5.8: a workpiece "commits a particular facility's space until the finished product leaves".
  GDD §5.10: "A part in transit aboard the vessel is never lost". If the destination is not ready,
  "the transport holds it and retries until the destination frees".
- `2026-09-04-conveyor-belt-design.md`:
  - Decision 5 is the rigid belt that freezes in place.
  - `CanLoad` deliberately leaves the destination out ("room is asked for at the far end of the
    belt").
- `2026-09-24-storage-topology-and-direct-routes-design.md`: the workpiece tier and the treatment
  loop F → R → F.
- `src/Dimenship.Core/CLAUDE.md`:
  - `RoomForDelivery` / `ReservedVolume`. The output reservation exists "to make the deadlock
    impossible instead of merely unlikely".
  - The hold-only supply rule.
  - The owner's choice of **no setup hysteresis** (`docs/reviews/2026-10-09-k2-priority.md`).
- `tools/Dimenship.Replay/CLAUDE.md` and `tools/replay-diff.sh`: 16 scripts under 3 policies, which
  is 48 runs.

## The defect

The deadlock is a circular wait over the room in one shared facility buffer. It needs both of two
causes:

- **Cause 1.** `RoomForDelivery` keeps room for one run's *output* and never for a run's *other
  inputs*. One input can take all the room.
- **Cause 2.** A line keeps its whole-plan transfer until all of it is aboard, and it loads that
  cargo without asking whether the far end has room. When the head cannot land, the belt freezes,
  and the partner input queued behind the transfer never gets aboard.

The bulkhead cycle runs like this. `assemble_bulkheads` waits for Components. The Components wait
behind Basic Metals on `factory_a_feed`. The metals wait for room in `factory_a_buffer`. That room
is held by Hardened Blanks, and only `assemble_bulkheads` consumes them.

## Approaches

### A. Kernel room rules (recommended)

Two rules in the kernel break both causes:

- A line books room at the far end when it loads, and loads only what will land. That removes
  Cause 2: no belt can freeze in front of a co-input.
- A buffer keeps room for one run of each admitted schematic's missing inputs and its output. That
  removes Cause 1.

A third rule, input shares, buys back the throughput the first two cost. Decisions 1 to 4 have the
details.

- **What changes:**
  - `StorageMath`: room, reservation and shares.
  - `SimulationEngine.Transport`: `Load` and `CanLoad`.
  - `SimulationEngine.Production`: `CanStart`.
  - The launch room check.
- **Cost, replay identity:** most replays change. The prototype of this direction changed 36 of
  48.
- **Cost, throughput:** mixed. 3 bulkheads go from 1,934 to 1,694 ticks, and e1-b-urgent's four
  orders from 1,921 to 2,161.
- **Cost, complexity:** moderate, and all of it inside `StorageMath` and the transport and
  production phases.
- **Cost, save format:** no change. Everything new is derived from stock, belts and queues.
- **Cost, the GDD's belt promise:** it is kept, but its wording moves. A part is still never lost,
  but it now waits at its source and not on the belt.
- **Cost, the conveyor spec:** it reverses the decision that `CanLoad` ignores the destination.
- **Provable:** yes. See "Why it is deadlock-free". The proof uses only the booking rule and the
  kit floor. The shares are a throughput device, and they are bounded so that they cannot break it.

### B. Plan shape: the planner emits legs in batches, interleaved

`PlanDraft.Flatten` stops merging a stage's inbound legs into one whole-plan transfer. It emits them
in rounds, each sized to the consumer's buffer: metals batch 1, components batch 1, metals batch 2,
and so on. A new condition operand gates batch *n + 1* of a leg on batch *n*'s runs having started.
The kernel is unchanged.

- **Cost, replay identity:** every plan with a multi-input stage changes. So does every draft row
  count the composer shows and the tests pin.
- **Cost, throughput:** batch boundaries idle the line.
- **Cost, complexity:** amend, move and cancel must all re-batch, and a new operand is needed.
- **Cost, the GDD's belt promise:** unchanged.
- **Not provable.** The batch size is a guess about the buffer's room at commit time. The proof
  holds only for one plan alone on an empty buffer:
  - A second plan, a hand-queued task or stranded stock breaks it.
  - Treatment returns arrive on a different line from the hold feed, so the interleaving needs
    cross-line gating.
  - The diagnosis rejected the same idea for the same reasons.

### C. Whole-unit commitment, the GDD sentence as a rule

A unit of the goal (one bulkhead's worth) is *admitted* when every buffer it will pass through can
hold that unit's footprint. Each buffer keeps the room until the finished product leaves.
Deliveries are limited to admitted units' needs, and lines book room as in A.

- **Provable:** yes, and it is the strongest of the three. It is the banker's argument, because
  each admitted unit holds all the room it will ever need.
- **Cost, new state:** admitted units, either saved or derived through a stage-to-stage run mapping
  that has to handle ratios such as 2 modules per frame and hand-queued work.
- **Cost, complexity:** amend, move and cancel must all release units.
- **Cost, throughput:** a cap on work in flight lowers throughput on long chains.
- **Cost, replay identity:** at least as large as A.
- **Not chosen now.** A gives the same liveness for a single order at a fraction of the
  machinery. Whether the GDD sentence should later become this rule is open question 3.

## Decisions

The terms below are used for one facility buffer `S`.

| Term | Meaning |
| :--- | :--- |
| **Owner** | A committed plan, or *none*: free stock and work queued by hand. A task's owner is its plan, read through `PlanRegistry.Owning`. |
| **Stock_o(S, X)** | For a plan, what it holds of X in `S` (`ClaimLedger`); for none, the free stock. |
| **Aboard_o(S, X)** | X on the belts of every line whose destination is `S`, in slots whose task `o` owns. |
| **Pending_o(S, X)** | The outputs of X of `o`'s runs in progress at facilities working out of `S`. |
| **base_o(S, X)** | `Stock_o + Aboard_o + Pending_o`. |
| **Queued work at S** | The unfinished `Produce` tasks on those facilities, held or not, at any priority, in task-id order. |
| **Admitted tasks A(S)** | The longest prefix of the queued work whose floors fit (Decision 2, rule 3). |
| **NeedIn_o(S, X)** | The most of X that one run of any of `o`'s admitted tasks takes, counting only tasks with a run still to start. Zero otherwise. |
| **NeedOut_o(S, X)** | Summed over the facilities working out of `S`: the most of X that one run of `o`'s admitted tasks queued on that facility makes. Zero otherwise. A facility runs one run at a time and its output is its task's owner's, so `Pending_o(S, X) ≤ NeedOut_o(S, X)` always. |
| **Floor_o(S, X)** | `NeedIn_o(S, X) + NeedOut_o(S, X)`: one run's kit of X and one run's output of X, for one owner. |
| **Surplus(S, X)** | Over the plans `p`: `Σ_p max(0, base_p(S, X) − Floor_p(S, X))`, the plans' stock above their own floors. |
| **Head H(S)** | The owner of the first task of A(S), in task-id order, that is not held; where every admitted task is held, the owner of the first. |
| **Vol_S(q of X)** | The volume `q` of X occupies in `S`, floored, exactly as `OccupiedVolume` floors one holding. |

### 1. A line books room when it loads, and loads only what will land

- **Booking.** Cargo aboard a line counts against its destination's room from the tick it is
  loaded. Every room question counts it: `Room`, `RoomForDelivery`, `RoomAfterConsuming`, and
  `Fits` for a launch. Nothing else can take room that cargo aboard is counting on.
- **Loading.** A line keeps its usual order: the priority tier first, then the transfer in hand,
  then queue order. It loads the first transfer in that order whose destination accepts a booking
  now, and no more than the booking allows.
  - **No fallback.** If no transfer can book room, the line loads nothing. The prototype's ablation
    shows that a fallback to today's pick deadlocks even 4 bulkheads.
  - A transfer passed over for room is postponed `DestinationFull`, naming its other party, as
    today.
- **Unloading.** A head always lands whole. `Freeze` stays as a defensive path, and Decision 7
  asserts that play never reaches it.

**Why.** Booking is the only rule that removes Cause 2 everywhere. A rule that lets a line pass over
a transfer with no room, but does not book, is not enough. The prototype measured it: "a metals
slot loaded while there was room froze when production took that room."

**The cost is latency.** A line no longer pre-fills toward a buffer that is full now, so when room
appears, the cargo is up to `LengthTicks` away. The shipped star legs are two or three ticks long.

**The GDD.** A part in transit is still never lost and never diverted. It now waits at its source
instead of on a frozen belt. §5.10's "the transport holds it and retries" needs one clause changed
(open question 1).

### 2. Every admitted task keeps room for one run's missing inputs and its output, per owner (the floor)

**The kit invariant**, which holds at every tick boundary for every facility buffer `S`:

```
  L  =  Σ over items X of  Vol_S( T(X) )   ≤   FullVolume − Returning(S)

  T(X)  =  Σ over plans p of  max( base_p(X), Floor_p(X) )
           + max( base_none(X) + Surplus(X), Floor_none(X) ) − Surplus(X)
        =  Σ over plans p of Floor_p(X)  +  max( base_none(X) + Surplus(X), Floor_none(X) )
```

In words: land everything aboard and finish every run in progress; top each owner's holding up to
that owner's floor; and keep the room. `Returning` is today's room for expeditions away, and it is
zero at a factory buffer. Admission, booking, the run rule and the launch all measure this one sum
(`RoomBudget.Sum`): there is no reserve that one of them counts and another does not.

**Why per owner.** Claims make one plan's holding unspendable to another. Kept per item over the
whole buffer, a floor read as met by stock its kit's owner could not withdraw. In the first build,
two plans at one buffer each held what the other's run lacked, and neither line booked, for good.
The held upgrade of e1-b under `improved` stalled the expedition the same way, through its 4,341
metals. A plan's floor is therefore met by its own stock, its own cargo and its own runs only.

**The hand-queued floor.** Work queued by hand spends free stock only. Its floor counts the plans'
stock above their own floors as already there, which is the `− Surplus` term. That term is what
makes the second form of `T(X)` hold. Without it, `AllocateFree` handing free stock that lay inside
a hand-queued kit to a plan raised `L` with no booking that checked it. Now moving stock from none
to a plan lowers `base_none` by what it raises `Surplus` at most, so `L` cannot rise. The cost is
that a hand-queued kit may wait for a plan to draw its surplus down. That is a wait on another
plan's claim, never on room. No shipped flow queues production by hand: the shell and the demo
queue it only through plans.

The three rules that keep the invariant:

1. **A booking** of `q` of X into `S` by owner `o`, the plan that owns the transfer, is made only if
   all of these hold:
   - **The licence.** X is an input of `o`'s own admitted work at `S`, or no unfinished queued work
     at `S` takes X (a construction unit, the preparation material). An input that only
     unadmitted work takes waits at its source until that work is admitted, because arriving early
     it would fill the room that work's own floor will need. **Another plan's admitted kit is no
     licence**: in the first build it was, and a later plan stocked up ahead of its own admission
     and claimed the stock where an earlier kit needed the room.
   - **The invariant** still holds with `q` added to `Aboard_o`.
   - **Who batches.** The head may book past its floor, up to its share (Decision 4). Every other
     owner books only to its own kit: `Stock_o + Aboard_o` of X up to `NeedIn_o(S, X)`.

   **An admitted kit's missing inputs are always bookable by its owner.** A booking that tops X up
   to no more than `Floor_o(S, X)` leaves `T(X)` unchanged, because `Pending_o ≤ NeedOut_o`. The
   invariant holds (below), so the booking fits whatever else fills the buffer, at the admission
   edge included. For work queued by hand, the bookable shortfall is less by `Surplus(X)`.
2. **A run** starts only if its task is admitted and the invariant still holds once the run has
   started:
   - its inputs are withdrawn from its plan's holding first, then from free stock;
   - its output is added to its owner's `Pending`.

   This replaces the room test in `CanStart`, so it also decides which tasks are ready to be a
   switch-over's target. A run's output lands inside its owner's floor, unless an earlier output of
   the same item is still in the buffer above it; then the run waits for that output to leave. A
   run in progress always has room to deposit, and `RunAwaitingDeposit` becomes a defensive path.
3. **Admission.** `A(S)` is the longest prefix of the queued work, in task-id order, for which the
   invariant holds. It is derived each tick and never saved.
   - **A facility's configured schematic keeps no floor.** The first build counted it at every
     prefix. Factory Alpha, set up for a reactor unit, then kept half its 1,000-permille buffer for
     one. A factory unit queued behind it needs 500 + 500 + its metals, so it was never admitted,
     and the set-up never changed. Every construction-unit loss under `queue-order` and
     `replenishment` came from this. An output in progress belongs to an unfinished task, which
     the prefix keeps, so nothing pending is left without its floor.
   - **A task with no run left to start keeps no input kit.** Its last run took its inputs at its
     start. Without this, a cancel that cuts a plan back to its run in progress lets the plan's
     holdings go free while the kit is still counted, and `L` rises by up to one kit.
   - **A task with nothing left to deposit keeps no output floor either** (fix round 1). That is a
     task with no run to start and none in progress or awaiting its deposit: a cut task that a
     switch-over is still loading toward, which the cut leaves unfinished until the countdown ends
     (D1, Decision 4). Its output floor held room for a deposit that never comes. When the cut plan
     had held that output item there, the release let it go free while the floor still counted it,
     and `L` rose by up to one output for the switch-over's length. A task with a run in progress
     keeps its output floor until that run deposits, because its output is pending.
   - **A held task stays in the prefix.** Dropping it and re-inserting it on release is exactly
     what could shrink the prefix and strand a later plan's half-delivered kit.
   - **Priority does not reorder the prefix: room is first come, first served** (the owner's
     decision, 2026-12-16). A newer, more urgent order waits behind older orders' kits. Priority
     still ranks selection among work that has room.

**The prefix never loses an unfinished task.** Every change to the world keeps
`L ≤ FullVolume − Returning(S)`:

- **A booking and a run's start** check the invariant.
- **A landing** moves cargo from `Aboard_o` to `Stock_o`: a plan's own delivery is held for it. **A
  deposit** moves an output from `Pending_o` to `Stock_o` in the same way. Each happens within one
  owner and one item, so `L` is unchanged. **A run's completion therefore asks for no new room**,
  even as its facility goes idle.
- **A load out of `S`, commissioning, fitting a space and consuming a run's inputs** only lower a
  base. A plan's lower base lowers `Surplus` by no more than its own term falls; free stock only
  lowers `base_none`. Either way `L` does not rise. Commissioning adds no reserve, because a
  facility's set-up has none, and an unbuilt facility has no tasks (`Enqueue` refuses it).
- **Free stock offered to a plan's claim** (`AllocateFree`, on arrival, commit, release, cancel,
  amend and completion) moves stock from none to a plan. `base_none` falls by `d` and `Surplus`
  rises by at most `d`, so the second form of `T(X)` does not rise.
- **A plan covered by stock it did not make stops making the rest** (fix round 1, the designer's
  ruling). A plan's run or leg withdraws its own holding first and then free stock (`Spendable`).
  Drawing free stock lowers the plan's need there without lowering what its own work will bring,
  so `held + inbound` passes the need, and its own later arrivals come in beyond need and go free.
  Freed while the plan's floor still counted them, they moved stock from inside an owner's floor
  to none, and `L` rose. The review found the shell's Cancel reaching it: bulkheads, modules and a
  frame ordered together, the bulkheads cancelled at tick 2,100, and the modules' and the frame's
  runs spending the 1,970 Component the cancel freed in Factory Alpha's buffer. Their own pressing
  then came home as free stock beside the press's output floor, the prefix lost the frame's tasks
  at tick 5,746, and the frame waited for good at a buffer 98% full. So the surplus is not made:
  - At the end of the transport phase and of the production phase, for every place where a plan's
    task drew free stock at a facility buffer in it, in (plan, storage, item) order
    (`SimulationEngine.SettleCover`), the plan's holding there is trimmed to its need, and what
    `held + inbound` still exceeds the need by is cut from the plan's own work. Its unstarted runs
    making the item there are cut first, by whole runs, last task first, through `ApplyCut`, as a
    cancel cuts them. Where it makes none there, its unloaded legs bringing the item are cut
    instead, and each leg's source is settled in turn, which carries the cut up a workpiece chain:
    hardened blanks covered in Factory Alpha's buffer cut the hardening leg, then the hardening
    runs in Reactor Alpha's, then the forming. Each cut run lowers the need for its inputs, so
    those are settled too: a holding beyond need goes back to allocation, as an amend's trim does,
    and an input's own feed is cut.
  - Less than one run's output may be left over. Where free stock beside it makes up the rest of
    one more run, that run is cut too and the plan claims the difference from free stock, which is
    exact. Otherwise the remainder is cut from the plan's leg bringing the item back from a storage
    that is no facility buffer, the hold: the press's last run then sends that much more home, as
    free stock in the hold, where no room is kept. Only where neither exists (a workpiece made in
    one buffer for another, with no hold leg) is the remainder still made, and the bounded steps
    below count it.
  - A cut only lowers floors (the bullet below), and the claim takes free stock to a plan (the
    bullet above). A trim releases only what is above the plan's need there. That is above the
    input part of its floor, since one kit is no more than the need of the runs still to start. It
    can reach into the output part only where the plan also makes the item at that buffer and its
    pending output is short of that floor, and then by at most one run's output, which the bounded
    steps below count. Otherwise `L` does not rise, and the plan finishes sooner, having used the
    released stock.
  - Cover is cut at facility buffers only, because room is kept there only. A plan's leg that loads
    free stock in the hold borrows it, and the plan's own work later brings that much back, free,
    as before. Cutting at the hold too is rejected below: it is not needed for room, and it would
    spend a finished order's goods in the hold for good.
  - A reallocation never covers a plan: `AllocateFree` and `ReassignStock` give a plan no more than
    `need − held − inbound`, so `held + inbound` never passes the need through them.
- **Removing tasks** (a task finishing, or a cancel, amend or move cutting tasks back) can only
  lower floors. When a plan's floor falls by `δ`, `Surplus` rises by at most `δ`, so `T(X)` does
  not rise. A cancel lets the plan's holdings go free in the same step. What it releases is above
  the plan's new floor, because the cut leaves only the run in progress, whose output is pending,
  and the refinement drops its input kit. So the release is a move of surplus, which does not
  raise `T`.
- **Appending tasks** (a commit, or new work from an amend or a move) puts them after every
  existing task, which leaves the prefix before them alone.
- **A move** (`MoveWork`, which the shell offers) cuts the old runs and legs and appends new ones.
  It moves no claim and no stock: only runs whose material has not left its source move, so at the
  old buffer the plan's need and inbound fall together, at the new buffer they rise together, and
  in the hold neither changes. No holding passes its need and none goes free. The cuts lower
  floors and the new tasks are appended, so a move is the two bullets above.
- **A hold, a release and a priority change** move no task in or out of the queued work. A
  release's allocation is covered above.
- **A switch-over** begins only toward an admitted task (rule 2). A target cut during its
  switch-over stays unfinished, and admitted, until the countdown ends and finishes it. It has
  nothing left to deposit, so it keeps no floor of either kind (rule 3), and the cut drops its
  floor at once. The configured schematic is no longer part of the sum, so the change of set-up
  needs no argument.

**The steps this argument bounds and does not discharge.** Stock can still leave a plan for none,
or for another plan, while the giver's own floor counts it: when the giver's base is at or below
its floor, `L` rises by up to the amount moved. Three paths remain, each bounded, and none
permanent:
- **`RelinquishStock` and `ReassignStock`**, kernel and harness commands that the shell does not
  offer. The rise is at most the quantity the command moves, once per command.
- **An arrival or a deposit beyond the plan's remaining need**, which the cover rule leaves only in
  two places: the remainder of a cover cut that neither free stock nor a hold leg could absorb, less
  than one run's output of the item, once per cover; and what was already aboard or in progress
  when an amend cut the plan's legs and runs, at most the plan's cargo aboard and pending there at
  the amend. A cover's trim reaching into an output floor, at most one run's output, is counted
  here too. A cancel adds nothing here: the cancelled plan's arrivals are all free, and its floor
  keeps only the outputs of its runs in progress, which its pending stock meets.
- **An amend's trim of a holding** that the plan's floor counts through an output it is not making:
  at most what the plan held there beyond its new need, once per amend.

Each rise lasts only while the giver's floor counts the item above the giver's own base. That floor
belongs to the giver's admitted tasks, which are earlier in the queue than anything the rise could
push out of the prefix. They stay admitted and finish (the deadlock-free argument below), and as
they finish the floor goes, which takes the rise with it: the moved stock is then counted exactly as
it would have been had it stayed with the giver, as surplus. A task the rise pushed out waits for
earlier tasks, which is the first-come wait of admission and never a cycle. What would make the wait
permanent is the precondition the kernel cannot supply: stranded stock too large for the first queued
kit. `RoomWatch` checks the invariant, and that the prefix never loses an unfinished task, on every
tick of the shipped orders, the held, stranded and saved orders, and the review's cancel sequence.

So at the next derivation the old prefix, less its finished tasks, still satisfies the invariant,
and it is a prefix of the new queue because new tasks are appended. `L` grows with the prefix, so
the longest satisfying prefix contains it. A test asserts this on every tick.

**Why one run and not all runs.** Prototype A reserved every queued run's missing inputs. That
over-reserved: 6 bulkheads still deadlocked behind frozen metals, and with pass-over it ping-ponged
112 times. One run per schematic is the least room that still lets every schematic make progress.

**Why every admitted task, and not only half-fed runs.** The half-fed variant was measured and
opened new deadlocks: "the half-fed lack vanishes whenever a run is momentarily fully fed".

**Why production is bound too.** The prototype limited deliveries only. Outputs that wait in a
buffer, such as Plate Blanks waiting for a full reactor, could then fill the room a co-input needs.
That makes the bulkhead cycle again, with the outputs in the blanks' place.

**Why rounding cannot break it.** Every term is the occupancy the buffer would read once the change
had happened, and each item is floored once. No separately rounded volume is ever subtracted, so a
check that passes never leaves the buffer over full. A check also never refuses something that fits
(Decision 6).

### 3. The output reservation becomes part of the floor

The output reservation is kept, because without it a buffer full of input whose output is bulkier
deadlocks. That was the original Matter Mix case. It changes from one hold-back per facility to
`NeedOut_o`: room for one run's output of each owner's admitted tasks, per facility and per item,
inside that owner's floor.

- **The same reserve in every rule.** The first version of this decision held back, per facility,
  the bulkiest output it might start next, and booking counted it while admission did not. A buffer
  filled to the admission edge, every admitted kit topped up, then had no room for an idle
  facility's hold-back, so every booking was refused, a kit's own missing input included. The
  facility waited for that input, nothing left the buffer, and it waited for good. In the floor, the
  reserve is counted by admission, booking and the run rule alike.
- **A run fills its own reserve.** A run's output is Pending from its start, inside its owner's
  floor, and stays inside it once deposited. A hold-back that reappeared when the facility went idle
  would make each completion ask for room the buffer may not have, and shrink the prefix. That is
  the shrink the monotonicity argument above rules out.
- **Every admitted output, not the bulkiest.** A reserve shared by a facility's schematics would have
  to be satisfied by whichever output is sitting in the buffer, and an output of one item cannot
  stand in for the room another needs. One floor per item is the reserve the arithmetic can keep.
- **The configured schematic keeps no floor** (Decision 2, rule 3). The price is a buffer filled to
  the brim with an input while nothing there was queued. A run queued afterwards finds no room for
  its output, as with stock stranded by a cancel. Only stock booked while no queued work there took
  the item can cause it: a hand-queued feed, or stock a cut left behind. That is the precondition
  the kernel cannot supply (below).

The cost is room. At Factory Alpha with all three stages queued for one owner, the outputs hold 60
permille (Plate Blanks, Components and Bulkheads, 20 each) where the bulkiest alone held 20. One
run's Components are both the bulkheads' kit and the pressing's output, and their floor is both, 40.
Two owners at one buffer keep a floor each, so plans stack: six repair plans and a construction unit
at Factory Alpha in e1-c keep seven kits.

### 4. The head owner gets the room above the floors, split between its co-inputs

This is for throughput, not liveness. Decision 2 alone is live but slow:

- Without shares the bulk input takes everything above the kits. The partner then arrives one run
  at a time, and the facility switches over on every run. The prototype variant closest to this
  took 14,422 ticks for 6 bulkheads.
- With the room above the floors split between every admitted owner, the running plan got one
  run's inputs at a time. Factory Alpha changed over 47 times in e1-c, where the base had 16, and
  all eight of e1-c's demands under `queue-order` went unready.
- The owner has ruled out setup hysteresis, so the cure is allocation.

**The rule.**
- **Only the head books past its floor.** Every other owner books to its own kit. Kits stay
  reserved for every owner, so this decides who batches, never who is fed.
- **A held plan is never the head**, so a hold never keeps the room from work that will run. Where
  every admitted task is held, the first admitted owner is head. Otherwise a feed into a held run's
  buffer would be refused for want of a head.
- **The head's inputs that arrive by line each get a share**, where there are two or more of them:
  - A booking of X by the head may not bring `Stock_H + Aboard_H` of X past X's share.
  - The shares split the room every other term of the sum leaves, in proportion to one run's volume
    of each such input.
  - A share is never smaller than `NeedIn_H(S, X)`, and the head's own kit shortfall is never
    refused, so a share can never block a kit.
- **An input the head also makes at `S`** (in its `NeedOut`) gets no share. It arrives by deposit,
  and weighting it shrank its partners' shares: with the robot module weighted beside the frames'
  components, Factory Alpha still changed over 31 times in e1-c. A head with fewer than two such
  inputs has no shares, and books up to the invariant.
- **When the head finishes**, the next owner becomes head. Nothing already booked or aboard is
  taken away: the sum only shrinks as the old head's stock leaves.

On Factory Alpha with all three bulkhead stages queued for one owner, the shares are about 408
permille for metals and 511 for Hardened Blanks. Components get no share: that owner presses them
there. In e1-c under `queue-order` all eight demands are ready, each faster than before this change,
with 13 changeovers against the base's 16.

**Shares shrink when work is queued, or the head changes.** An item above a smaller share is not
removed. It only takes no more until its runs consume it, and the kit floor keeps those runs fed.

### 5. Nothing is saved

Booking, kits, admission and shares are all read from stock, belts and queues. Saves stay at
version 6 with no upgrader. `DeterminismSurvivesASave_WhichIsWhatCatchesAFieldLivingOnlyInTheEngine`
covers the new rules unchanged.

### 6. The rounding defect, decided separately

`RoomIn` floors, and `RoomAfterConsuming` subtracts each input's floored volume. A run whose output
takes exactly its inputs' volume therefore cannot start in a completely full buffer.
`assemble_frames` is the example: 50 modules and 25 frames are each 16,666,666 / 10⁹.

**The fix.** `CanStart` computes the occupancy the buffer would read after the run, with each
holding floored as `OccupiedVolume` floors it, and compares that occupancy to `FullVolume`. It no
longer compares a quantity to a room. That gives the exact answer: a run that fits starts, and no
run leaves the buffer over full.

It is a separate ticket with its own `replay-diff`, and it **lands first**. Its replay changes are
then not mixed into this spec's, and Decision 2 builds on the same "measure the result" rule.

### 7. What the player sees

- A frozen belt becomes unreachable in play.
- A jam now shows as a full buffer, plus a transfer row reading `DestinationFull` that names the
  plan holding the room. The line reads `NothingToCarry`, or `RunningTask` while it drains.
- The shell's BLOCKED edge state stays wired but goes dark in practice.
- No new status or reason is added. `DestinationFull` at the source is a reason the transfer row
  already shows.

## Why it is deadlock-free

Take one order alone on the vessel, and assume its inputs exist. The order's plan is then the only
owner at every buffer it uses, and nothing is queued by hand, so the plan is every buffer's head.

1. **No belt freezes.** By Decision 1 every head lands, so every line's tail is free every tick.
   Every load books room, so a transfer with room is never stuck behind one without it.
2. **Every admitted kit can be fed.** Let X be an input that an admitted task of owner `o` is short
   of for one run: `Stock_o(S,X) + Aboard_o(S,X) < NeedIn_o(S,X)`.
   - The licence holds, because `o`'s own admitted work takes X.
   - Booking the shortfall raises `base_o(X)` to `NeedIn_o(S,X) + Pending_o(S,X) ≤ Floor_o(S,X)`.
     That leaves `T(X)` unchanged, so the invariant holds after the booking as it did before,
     whatever else fills the buffer, at the admission edge included.
   - The share side never refuses an owner its own kit shortfall, head or not (Decision 4).
   - So its legs can load as soon as material spendable to `o` is at their source. No other
     priority tier exists, and every other transfer on the line is finite or passed over.
   - The prefix never loses an unfinished task (Decision 2), so a kit half-fed today stays admitted,
     and therefore bookable, until its task finishes.
3. **Material reaches the source.** This follows by induction over the plan's schematic chain,
   which is acyclic and bounded by `MaxDepth`:
   - A hold input is there by assumption.
   - A made input is made by a live upstream stage. Its output is the plan's own, and its leg books
     room in the downstream kit by step 2.
   - The F → R → F loop is a cycle of storages but not of (storage, item) pairs. Each run changes
     the item, so waits for room run downstream and waits for material run upstream. Neither can
     close a cycle.
4. **A fed run starts, or waits on an output that exists.** Withdrawing its inputs and adding its
   output to `Pending_o` raises `L` only if `base_o` of the output item would pass `Floor_o` of it.
   That needs more of that item than the owner's floor already in the buffer, aboard or pending.
   - Its inputs stay in place: they are its plan's claim, and the plan's floor protects their room.
   - Selection always starts, or switches toward, a ready task.
   - A switch-over ends in finite ticks, and its target stays ready, since no other tier exists.
5. **That output leaves.** A run in progress finishes. The owner's stock beyond its floor is one of
   two things:
   - an input of its admitted work at the same buffer, which step 2 feeds and the run consumes;
   - or an output on one of its legs, which books room downstream, back to the hold, which has
     room by assumption.

   Step 4 waits only on such material, so step 5 always has an output to move.

So every task of the order finishes, and the plan reaches `PlanCompleted`.

**With several orders**, steps 1 and 2 still hold for every admitted kit, by its own owner. The
head rule changes only who books above the floors, never whose floor is kept. A plan can wait only
on one of four things:
- **priority**;
- **a hold**;
- **another plan's claim**, which includes a hand-queued kit waiting for a plan's surplus;
- **admission order** at a buffer.

Admission order is first come, first served. A task outside the prefix waits for earlier tasks to
finish, and the earliest unfinished task never waits for a later one. So none of these waits on
room in a cycle.

**The precondition the kernel cannot supply.** A buffer clogged with stranded stock may be unable
to hold one kit of the first queued task. Stranded stock is an item no queued work there takes, for
example stock left over from a cancelled plan or brought by a hand-queued feed. The kernel never
evicts it, because that is the "diverting" §5.10 forbids. The task then waits unadmitted, and its
rows say `DestinationFull` (open question 4). The steps Decision 2 bounds and does not discharge
can add to that stock, each by no more than the bound it states there.

## Rejected

| Alternative | Why |
| :--- | :--- |
| Content: larger buffers | Moves the threshold (6 bulkheads complete, 7 do not) and the whole economy. |
| Policy: batches of at most 3 | A race, not a bound. Kept only as the stopgap now going in. |
| The prototype as measured (shares, booking, pass-over) | Bounded deliveries only: outputs could still fill a partner's room. It had four undiagnosed regressions and no liveness argument. This design is that prototype plus the kit floor, the production bound and Decision 3. |
| Fallback load when nothing has room | Measured: 4 bulkheads deadlock. |
| One hold-back per facility, the bulkiest output it may start next, counted by booking and not by admission | Found at plan review: a buffer at the admission edge refused every booking, a kit's own missing input included, and the facility waited for that input for good. Counting it in admission too still let a run's completion shrink the prefix, as the idle facility reserved again. |
| Kits for every queued run (prototype A) | Over-reserves, ping-pongs, and still freezes without booking. |
| Kits for half-fed runs only | Measured: new deadlocks in e1-b-urgent and revisit. |
| Evicting stock above a shrunken share | It diverts material, which §5.10 forbids, and the kit floor makes it unnecessary. |
| An accumulating belt | The owner specified a rigid belt (conveyor Decision 5). It would not remove Cause 1 either. |
| Setup hysteresis against ping-pong | The owner's standing decision. Shares cure it by allocation instead. |
| The configured schematic's output in the floor, at every prefix (the first build) | Two construction units at one factory never admitted (500 + 500 + metals), so the set-up never changed: most of the first build's 200 lost demands. |
| Floors per item over the whole buffer (the first build) | Met by another plan's holding, which claims made unspendable: two plans each held what the other's run lacked, for good, and a held plan's stock stalled the expedition it was held for. |
| Shares over every admitted owner (Decision 4 as first written) | The running plan got one run's inputs at a time: 47 changeovers in e1-c against 16, and its eight demands unready. |
| The head uncapped, with no shares | Single orders broke their bounds (3.75 bulkheads at 3,495 ticks against 2,054), because the bulk input took everything above the kits. |
| A selection tie-break preferring the head's run | Offered for the two late `replenishment` orders. The owner declined it on 2026-12-16 and accepted the late orders. |
| Priority-aware admission | Declined by the owner on 2026-12-16: room is first come, first served. Reordering the prefix by priority is what could shrink it. |
| A plan draws free stock only up to its outstanding claim, `need − held − inbound` (fix round 1, alternative (i)) | Not built. A plan whose own work covers its need would never draw the stock a cancel frees in a buffer, so that stock would stay there, stranded, taking room no admitted work could use, and the modules beside the cancelled bulkheads would make their own Component around it. Cutting the plan's own work spends it instead. |
| Cutting cover at the hold as well as at facility buffers (fix round 1, first form) | Not needed for room, which is kept only at buffers: on the review's sequence the frame finished at tick 7,574 with it and 7,582 without. Its cost is in the hold. A plan's leg that loads free stock there, when its own holding is short, may be loading a finished order's goods; cut at the hold, the plan would stop making its own and those goods would be gone for good, where today they are borrowed and the plan's own work brings them back. The designer's ruling names every source of cover; this narrows it to the buffers, and is the designer's to overturn by dropping one guard (`IsFacilityBuffer` in `ConsumeHeld` and `CutCover`). |
| Cutting the remainder as one more whole run without the free stock to cover it | Leaves the plan short by the rest of that run, with nothing free to fill it: a wait for good of its own. |
| Cutting the remainder from the plan's own leg into the same buffer from another buffer | That leg is a workpiece's, which has no hold to send the extra to; cutting it would move the surplus upstream to a buffer, not off the buffers. |
| B and C | See Approaches. |

## How we know it works

**Kernel tests on `Shipped`, Free play.** Each order is committed alone through
`PlanDraftEditor.Create` / `Approve` / `CommitPlan`:

- These orders reach `PlanCompleted`: 3.75, 3.8, 4, 6 and 10 bulkheads; 2.5 and 10 modules; and 5
  robot frames.
- Each must finish within twice the prototype's tick count: 2,174, 3,374, 5,534, 1,055, 3,409 and
  6,169. The bound is there so that a slide back to trickle-feeding fails the test.
- Every tick of those runs asserts:
  - **The kit invariant** at every facility buffer.
  - **Booking.** `Occupied + Aboard ≤ FullVolume` at every storage, as the occupancy would read.
  - **No line is ever frozen.** No `BlockReason`, and `Freeze` is never called.
  - **No run is ever `RunAwaitingDeposit`.**
  - **A(S) never loses a task that is still unfinished.**
  - **An admitted kit's missing input is bookable** whenever its source holds it: the line may book
    at least the least of the shortfall and what the source holds.
  - `ClaimInvariantViolations` is empty.
- The same checks run on every tick of the review's cancel sequence (fix round 1): 4 bulkheads, 2.5
  modules and 1 frame ordered together, the bulkheads cancelled at tick 2,100 and 2 bulkheads
  ordered behind them. The modules and the frame complete. On the build before the cover rule the
  prefix lost the frame's tasks at tick 5,746 and the frame was still waiting at tick 22,100. A
  second sequence reorders 4 bulkheads after cancelling the first at tick 1,000, so that the reorder
  draws free blanks the cancel left in Reactor Alpha's and Factory Alpha's buffers: it runs 68 of
  its 80 planned hardening runs and completes with every check clean.

**Unit tests on the collaborators.** Each is built with `Collaborators.Over`:

- A line passes over a transfer with no room to load the one behind it, and it loads nothing when
  neither has room.
- A booking made before a reservation appeared still lands.
- A share is never below a kit.
- A booking within a kit is allowed at the admission edge, beside an idle facility's output floor:
  the case the first version of Decisions 2 and 3 refused for good.
- A(S) keeps every unfinished task across a run's start and its completion, on Factory Alpha with
  all three stages queued.
- A single-input buffer has no share.
- A task with nothing left to deposit stays in the prefix and keeps no output floor.
- The frames case of Decision 6 starts at exactly full.

**A property-style check.** A seeded generator over `WorldBuilder` vessels builds:

- a hold, one or two factories and a reactor with a treatment loop;
- schematics with one to three inputs;
- buffers holding one to five kits;
- lines one to four ticks long, at varied throughputs;
- single orders from one run to twenty buffers' worth.

A fixed list of seeds runs, a few hundred, with `System.Random` in the test and never in the kernel.
Each case asserts `PlanCompleted` within a horizon derived from the plan's work and belt lengths,
and the invariants on every tick.

A second pass adds pairs of orders with hold, release and cancel. It asserts the multi-order claim
instead: no plan waits without one of the four named reasons.

**An exhaustive sweep on `Shipped`.** Bulkheads from 0.05 to 10, modules from 0.05 to 10 and frames
from 0.05 to 5, in steps of 0.05. It is marked `[Explicit]` if it is too slow for every run, and run
before landing.

**Replays.** `tools/replay-diff.sh master` **will differ**. The prototype changed 36 of 48 runs:

- Four previously unready demands finished.
- Four demands became unready: e1-b-manual and e1-b-urgent under `improved`, revisit's
  `bulkheads_2`, and smoke's `frame` under `replenishment`.

Before landing:

- Run the Decision 6 change first, with its own diff.
- Run this change's diff.
- Re-record the reports the reviews cite.
- Write `docs/reviews/<date>-co-input-room-replays.md`, which lists every run that differs and its
  readiness change, and explains each one.
- **The bar:** no demand that is ready today becomes unready unless the review shows why and the
  owner accepts it.
- Run the four `unfinished/` policy runs and the demo checkpoints (`--verify-checkpoints`). Re-record
  the checkpoints with `tools/Dimenship.DemoCheckpoints` if the demo's world moves.

## Not built

- **Approach C**, the whole-unit commitment. See open question 3.
- **Shares or kits at the hold.** No facility works out of the hold. A full hold stops its inbound
  lines at the source, as booking stops any line.
- **Withdrawing the stopgap.** Once this lands, the unfinished vessel's sequential batches of 3 can
  go, and Task 11 can be measured again. That is a follow-up commit, not part of this one.

## Questions put to the owner, and how they were settled

1. **Answered yes by the owner (2026-12-16).** Lines book room at loading; §5.10's retry clause is
   reworded as below, and the new replay baseline is accepted under the bar in "How we know it works".
2. **Designer's call: yes.** It follows from 1: booking is what costs the latency, and the bar (no
   ready demand becomes unready without an explanation the owner accepts) is what limits it.
3. **Designer's call: no.** The sentence stays a description of what a workpiece costs; Approach C is
   not built, because this spec is live without it.
4. **Designer's call: no warning yet.** The transfer row's `DestinationFull`, naming the plan holding
   the room, is the answer, as Ruling R5 of the unfinished vessel left an over-order to Commit's
   refusal. Stranded stock comes only from a cancel, and a warning can be added in ShellModel later.

Two further decisions, put after the first build's measurements and decided by the owner on
2026-12-16:

5. **The two late orders under `replenishment` are accepted.** smoke's `frame` and e1-c's
   `campaign_frames` finish late, at 4,073 and 9,072 ticks against 1,697 and 1,973, and are not
   stuck. The replenishment controller commits a small plan every few hundred ticks, and each
   one's kit is reserved. Selection then interleaves those ready runs with the head's. No selection
   tie-break is built.
6. **Room is first come, first served, and priority does not jump the room queue.** Priority still
   ranks selection among work that has room. A newer, more urgent order waits behind older orders'
   kits. In e1-b the prioritised expedition is ready in 550 ticks, against 1,381 under `queue-order`.

The questions as they were put:

1. **Do lines book room at loading, so that a part waits at its source and not on a frozen belt?**
   - This reverses the conveyor design's decision that loading ignores the destination.
   - The BLOCKED belt all but disappears from play.
   - §5.10's "the transport holds it and retries" would read "the line holds it at its source until
     the destination has room".
   - It also means accepting a new replay baseline, roughly 36 of 48 runs by the prototype.

   Everything else in this spec depends on this answer.
2. **Is throughput a fair price for liveness?**
   - Some orders finish later: e1-b-urgent's four orders were 12% slower in the prototype.
   - Held plans keep one kit of room idle, because that is what keeps admission monotone.
   - A newer, higher-priority plan waits behind older kits for admission at a buffer.

   (Decided as question 6 above.)
3. **Should the GDD's "commits a facility's space until the finished product leaves" become a
   kernel rule (Approach C)?** Or should it stay a description of what workpieces cost? This spec
   does not need it, but a longer workpiece chain might.
4. **When stranded stock leaves a buffer no room for a kit, should the draft warn at the order?**
   The warning would be non-structural, like `MaterialShortage`. The other option is to leave it to
   the transfer row's `DestinationFull`.
