# Room for a Run's Other Inputs — Design

Date: 2026-12-16
Status: Approved by the owner, 2026-12-16 (lines book room at loading); the other three questions are
settled below as the designer's calls, for the owner to overturn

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
- A buffer keeps room for one run of each queued schematic's missing inputs. That removes Cause 1.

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
| **Aboard(S, X)** | Item X on the belts of every line whose destination is `S`. |
| **Pending(S, X)** | The outputs of item X from runs in progress at facilities working out of `S`. |
| **Queued work at S** | The unfinished `Produce` tasks on those facilities, held or not, at any priority, in task-id order. |
| **Admitted schematics A(S)** | The longest prefix of the queued work whose kits fit (Decision 2). |
| **Need(S, X)** | The most of X that one run of any admitted schematic takes. Zero if no admitted schematic takes X. |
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

### 2. Every admitted schematic keeps room for one run's missing inputs (the kit floor)

**The kit invariant**, which holds at every tick boundary for every facility buffer `S`:

```
  Σ over items X of  Vol_S( max( Stock(S,X) + Aboard(S,X) + Pending(S,X),  Need(S,X) ) )
      ≤  FullVolume − Returning(S)
```

In words: land everything aboard, finish every run in progress, and top up each admitted
schematic's inputs to one run. The buffer must still fit. `Returning` is today's room for
expeditions away, and it is zero at a factory buffer.

The three rules that keep it:

1. **A booking** of `q` of X into `S` is made only if the invariant still holds with `q` added to
   Aboard. It must also hold with each *idle* facility's hold-back (Decision 3) added to Pending.
   This rule replaces `RoomForDelivery`.
2. **A run** starts only if the invariant still holds with its inputs withdrawn and its output
   added to Pending. This replaces the room test in `CanStart`. A run in progress therefore always
   has room to deposit, and `RunAwaitingDeposit` becomes a defensive path.
3. **Admission.** `A(S)` is the longest prefix of the queued work, in task-id order, for which the
   invariant holds. A(S) is derived each tick and never saved.
   - The two rules above never take room an admitted kit needs. So the prefix never shrinks while
     its tasks are unfinished, and a test asserts it.
   - A held plan stays in the prefix. Dropping it and re-inserting it on release is exactly what
     could shrink the prefix and strand a later plan's half-delivered kit.

**Why one run and not all runs.** Prototype A reserved every queued run's missing inputs. That
over-reserved: 6 bulkheads still deadlocked behind frozen metals, and with pass-over it ping-ponged
112 times. One run per schematic is the least room that still lets every schematic make progress.

**Why every admitted schematic, and not only half-fed runs.** The half-fed variant was measured and
opened new deadlocks: "the half-fed lack vanishes whenever a run is momentarily fully fed".

**Why production is bound too.** The prototype limited deliveries only. Outputs that wait in a
buffer, such as Plate Blanks waiting for a full reactor, could then fill the room a co-input needs.
That makes the bulkhead cycle again, with the outputs in the blanks' place.

**Why rounding cannot break it.** Every term is the occupancy the buffer would read once the change
had happened. No separately rounded volume is ever subtracted, so a check that passes never leaves
the buffer over full. A check also never refuses something that fits (Decision 6).

### 3. A facility holds back room for the bulkiest output it may start next

The output reservation is kept, because without it a buffer full of input whose output is bulkier
deadlocks. That was the original Matter Mix case. It changes in one way:

- While a run is in progress, the held-back room is that run's output.
- While the facility is idle, it is the bulkiest one-run output among its configured schematic and
  its admitted queued ones. Today it is the configured schematic's output, or the first queued
  schematic's.

The liveness argument needs this. When an admitted schematic other than the configured one becomes
fully fed, its output must have room. Where the outputs are the same size, which is every shipped
case the diagnosis traced, this changes nothing.

### 4. At a buffer with two or more inputs, each input gets a share

This is for throughput, not liveness. Decision 2 alone is live but slow, because the bulk input
takes everything above the kits:

- The partner then arrives one run at a time, and the facility switches over on every run.
- The prototype variant closest to this took 14,422 ticks for 6 bulkheads.
- The owner has ruled out setup hysteresis, so the cure is allocation.

**The rule.** Where the admitted queued work at `S` has two or more distinct input items:

- A booking of X may not bring Stock + Aboard of X past X's share.
- The shares split the room left after Returning and the hold-backs, in proportion to one run's
  volume of each input.
- A share is never smaller than Need(S, X), so a share can never block a kit.
- A buffer with one input has no partner to starve and no share. That leaves every single-input
  chain as it is apart from booking.

On Factory Alpha with all three stages queued, the shares are about 280 permille for metals, 350
for blanks and 350 for components. The facility then switches over once per batch, not once per
run: the prototype paid 240 to 720 switch-over ticks per order.

**Shares shrink when work is queued.** An item above a smaller share is not removed. It only takes
no more until its runs consume it, and the kit floor keeps those runs fed. This is the question the
prototype left open. Its four regressions were suspected to come from exactly this, and the kit
floor is what now makes it safe.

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

Take one order alone on the vessel, and assume its inputs exist.

1. **No belt freezes.** By Decision 1 every head lands, so every line's tail is free every tick.
   Every load books room, so a transfer with room is never stuck behind one without it.
2. **Every admitted schematic can be fed.** By the kit invariant, an admitted schematic's missing
   inputs for one run have room that no booking or run can take. Its legs can therefore load as
   soon as material is at their source. No other priority tier exists, and every other transfer on
   the line is finite or passed over.
3. **Material reaches the source.** This follows by induction over the plan's schematic chain,
   which is acyclic and bounded by `MaxDepth`:
   - A hold input is there by assumption.
   - A made input is made by a live upstream stage, and its leg books room in the downstream kit.
   - The F → R → F loop is a cycle of storages but not of (storage, item) pairs. Each run changes
     the item, so waits for room run downstream and waits for material run upstream. Neither can
     close a cycle.
4. **A fed run starts.** Decision 3's hold-back covers its output. Its inputs stay in place,
   because they are its plan's claim and the kit floor protects them. Selection always starts or
   switches toward a ready task. A switch-over ends in finite ticks. Its target stays ready, since
   no other tier exists.
5. **Its output leaves.** The output goes either to the next stage at the same buffer, or onto a
   leg that books room downstream. That holds back to the hold, which has room by assumption.

So every task of the order finishes, and the plan reaches `PlanCompleted`.

With several orders, steps 1 and 2 still hold. A plan can wait only on priority, a hold, another
plan's claim, or admission order, and none of those waits on room in a cycle.

**The precondition the kernel cannot supply.** A buffer clogged with stranded stock may be unable
to hold one kit of the first queued schematic. Stranded stock is an item no queued work there
touches, for example left over from a cancelled plan. The kernel never evicts it, because that is
the "diverting" §5.10 forbids. The schematic then waits unadmitted, and its rows say
`DestinationFull` (open question 4).

## Rejected

| Alternative | Why |
| :--- | :--- |
| Content: larger buffers | Moves the threshold (6 bulkheads complete, 7 do not) and the whole economy. |
| Policy: batches of at most 3 | A race, not a bound. Kept only as the stopgap now going in. |
| The prototype as measured (shares, booking, pass-over) | Bounded deliveries only: outputs could still fill a partner's room. It had four undiagnosed regressions and no liveness argument. This design is that prototype plus the kit floor, the production bound and Decision 3. |
| Fallback load when nothing has room | Measured: 4 bulkheads deadlock. |
| Kits for every queued run (prototype A) | Over-reserves, ping-pongs, and still freezes without booking. |
| Kits for half-fed runs only | Measured: new deadlocks in e1-b-urgent and revisit. |
| Evicting stock above a shrunken share | It diverts material, which §5.10 forbids, and the kit floor makes it unnecessary. |
| An accumulating belt | The owner specified a rigid belt (conveyor Decision 5). It would not remove Cause 1 either. |
| Setup hysteresis against ping-pong | The owner's standing decision. Shares cure it by allocation instead. |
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
  - `ClaimInvariantViolations` is empty.

**Unit tests on the collaborators.** Each is built with `Collaborators.Over`:

- A line passes over a transfer with no room to load the one behind it, and it loads nothing when
  neither has room.
- A booking made before a reservation appeared still lands.
- A share is never below a kit.
- A single-input buffer has no share.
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
3. **Should the GDD's "commits a facility's space until the finished product leaves" become a
   kernel rule (Approach C)?** Or should it stay a description of what workpieces cost? This spec
   does not need it, but a longer workpiece chain might.
4. **When stranded stock leaves a buffer no room for a kit, should the draft warn at the order?**
   The warning would be non-structural, like `MaterialShortage`. The other option is to leave it to
   the transfer row's `DestinationFull`.
