# Room for a Run's Other Inputs — Design

Date: 2026-12-16
Status: Approved by the owner, 2026-12-16 (lines book room at loading); the other three questions are
settled below as the designer's calls, for the owner to overturn
Amended 2026-12-16 at plan review, by the designer: admission left the hold-back out while booking
counted it, so a buffer at the admission edge refused even a kit's own missing input, for good.
Decisions 2 and 3 now count one reserve everywhere, and the proof is rewritten to match.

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
| **Aboard(S, X)** | Item X on the belts of every line whose destination is `S`. |
| **Pending(S, X)** | The outputs of item X from runs in progress at facilities working out of `S`. |
| **Queued work at S** | The unfinished `Produce` tasks on those facilities, held or not, at any priority, in task-id order. |
| **Admitted schematics A(S)** | The longest prefix of the queued work whose floors fit (Decision 2). |
| **NeedIn(S, X)** | The most of X that one run of any admitted schematic takes. Zero if no admitted schematic takes X. |
| **NeedOut(S, X)** | Summed over the facilities working out of `S`, built or not: the most of X that one run makes of the facility's configured schematic or of an admitted task queued on it. Zero otherwise. A facility runs one run at a time, so `Pending(S, X) ≤ NeedOut(S, X)` always. On the shipped vessel one facility works out of each buffer, and the sum has one term. |
| **Floor(S, X)** | NeedIn(S, X) + NeedOut(S, X): one run's kit of X and one run's output of X. |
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

### 2. Every admitted schematic keeps room for one run's missing inputs and its output (the floor)

**The kit invariant**, which holds at every tick boundary for every facility buffer `S`:

```
  Σ over items X of  Vol_S( max( Stock(S,X) + Aboard(S,X) + Pending(S,X),  Floor(S,X) ) )
      ≤  FullVolume − Returning(S)
```

In words: land everything aboard, finish every run in progress, top up each admitted schematic's
inputs to one run, and keep room for one run's output of each admitted schematic (Decision 3). The
buffer must still fit. `Returning` is today's room for expeditions away, and it is zero at a factory
buffer. Admission, booking and the run rule all measure this one sum: there is no reserve that one
of them counts and another does not.

The three rules that keep it:

1. **A booking** of `q` of X into `S` is made only if:
   - X is an input of some admitted schematic at `S`, or of no unfinished queued work at `S` (a
     construction unit, the preparation material). An input that only unadmitted work takes waits
     at its source until that work is admitted, because arriving early it would fill the room that
     work's own floor will need; and
   - the invariant still holds with `q` added to Aboard.

   This rule replaces `RoomForDelivery`. A booking that tops X up to no more than `Floor(S, X)`
   leaves the left side unchanged, so **an admitted kit's missing inputs are always bookable**: the
   invariant holds (below), and filling a floor costs nothing above it.
2. **A run** starts only if its task is admitted and the invariant still holds with its inputs
   withdrawn and its output added to Pending. This replaces the room test in `CanStart`, so it also
   decides which tasks are ready to be a switch-over's target. A run's output lands inside its own
   floor unless an earlier output of the same item is still in the buffer, and then the run waits
   for that one to leave. A run in progress always has room to deposit, and `RunAwaitingDeposit`
   becomes a defensive path.
3. **Admission.** `A(S)` is the longest prefix of the queued work, in task-id order, for which the
   invariant holds, every facility's configured schematic counted in `NeedOut` at every prefix.
   A(S) is derived each tick and never saved.
   - A held plan stays in the prefix. Dropping it and re-inserting it on release is exactly what
     could shrink the prefix and strand a later plan's half-delivered kit.

**The prefix never loses an unfinished task.** Write `L` for the left side over the current prefix.
Every change to the world keeps `L ≤ FullVolume − Returning(S)`:

- A booking checks it, and so does a run's start.
- A landing moves cargo from Aboard to Stock, and a deposit moves an output from Pending to Stock,
  each within one item, so `L` is unchanged. **A run's completion therefore asks for no new room**,
  even as its facility goes idle: the output was counted in Pending from the run's start, inside its
  floor or above it, and nothing reappears when the run ends.
- A load out of `S`, commissioning, fitting a space and consuming a run's inputs only lower
  holdings. `NeedOut` counts a facility's configured schematic whether it is built or not (the
  seeder configures an unbuilt one), so commissioning adds no reserve either.
- A task finishing, a cancel (which finishes tasks by truncation), an amend or a move removes tasks,
  which can only lower `NeedIn` and `NeedOut`, or appends new ones after every existing task, which
  leaves the prefix before them alone.
- A hold, a release and a priority change move no task in or out of the queued work.
- A facility's configured schematic changes only at a switch-over's end, or at a run's start on a
  facility with no switch-over cost, and always to the schematic of a task that was admitted
  (rule 2), whose output `NeedOut` already counted. A target cancelled during its switch-over is
  finished in the same step that configures it, so its output stays counted, now through the
  configured schematic. The schematic configured before is dropped, which only lowers `NeedOut`.

So at the next derivation the old prefix, less its finished tasks, still satisfies the invariant,
and it is a prefix of the new queue because new tasks are appended. `L` grows with the prefix, so
the longest satisfying prefix contains it. A test asserts this on every tick.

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

### 3. The output reservation becomes part of the floor

The output reservation is kept, because without it a buffer full of input whose output is bulkier
deadlocks. That was the original Matter Mix case. It changes from one hold-back per facility to
`NeedOut`: room for one run's output of every admitted schematic and of each facility's configured
one, per item, inside the floor.

- **The same reserve in every rule.** The first version of this decision held back, per facility,
  the bulkiest output it might start next, and booking counted it while admission did not. A buffer
  filled to the admission edge, every admitted kit topped up, then had no room for an idle
  facility's hold-back, so every booking was refused, a kit's own missing input included. The
  facility waited for that input, nothing left the buffer, and it waited for good. In the floor, the
  reserve is counted by admission, booking and the run rule alike.
- **A run fills its own reserve.** A run's output is Pending from its start, inside its floor, and
  stays inside it once deposited. A hold-back that reappeared when the facility went idle would make
  each completion ask for room the buffer may not have, and shrink the prefix. That is the shrink
  the monotonicity argument above rules out.
- **Every admitted output, not the bulkiest.** A reserve shared by a facility's schematics would have
  to be satisfied by whichever output is sitting in the buffer, and an output of one item cannot
  stand in for the room another needs. One floor per item is the reserve the arithmetic can keep.
- **The configured schematic counts**, as the old reservation's did, so a standing feed into a
  buffer whose facility has nothing queued still stops short of the room that facility's output
  needs.

The cost is room. At Factory Alpha with all three stages queued, the outputs hold 60 permille
(Plate Blanks, Components and Bulkheads, 20 each) where the bulkiest alone held 20. One run's
Components are both the bulkheads' kit and the pressing's output, and their floor is both, 40.

### 4. At a buffer with two or more inputs, each input gets a share

This is for throughput, not liveness. Decision 2 alone is live but slow, because the bulk input
takes everything above the kits:

- The partner then arrives one run at a time, and the facility switches over on every run.
- The prototype variant closest to this took 14,422 ticks for 6 bulkheads.
- The owner has ruled out setup hysteresis, so the cure is allocation.

**The rule.** Where the admitted queued work at `S` has two or more distinct input items:

- A booking of X may not bring Stock + Aboard of X past X's share.
- The shares split the room left after Returning and the output floors (`NeedOut`, Decision 3), in
  proportion to one run's volume of each input.
- A share is never smaller than NeedIn(S, X), so a share can never block a kit.
- A buffer with one input has no partner to starve and no share. That leaves every single-input
  chain as it is apart from booking.

On Factory Alpha with all three stages queued, the shares are about 268 permille for metals, 335
for blanks and 335 for components (280, 350 and 350 before the output floors replaced the single
hold-back). The facility then switches over once per batch, not once per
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
2. **Every admitted schematic can be fed.** Let X be an input an admitted schematic is short of
   for one run: `Stock(S,X) + Aboard(S,X) < NeedIn(S,X)`. Booking the shortfall raises X's base to
   `NeedIn(S,X) + Pending(S,X) ≤ Floor(S,X)`, which leaves the left side of the invariant
   unchanged. The invariant holds before the booking, so it holds after, whatever else fills the
   buffer, at the admission edge included. X's share is at least NeedIn(S,X) (Decision 4), so the
   share does not refuse it either. Its legs can therefore load as soon as material is at their
   source. No other priority tier exists, and every other transfer on the line is finite or passed
   over.
   - The prefix never loses an unfinished task (Decision 2), so a kit half-fed today is admitted,
     and therefore bookable, until its task finishes.
3. **Material reaches the source.** This follows by induction over the plan's schematic chain,
   which is acyclic and bounded by `MaxDepth`:
   - A hold input is there by assumption.
   - A made input is made by a live upstream stage, and its leg books room in the downstream kit.
   - The F → R → F loop is a cycle of storages but not of (storage, item) pairs. Each run changes
     the item, so waits for room run downstream and waits for material run upstream. Neither can
     close a cycle.
4. **A fed run starts, or waits on an output that exists.** Withdrawing its inputs and adding its
   output to Pending raises the left side only if the output item's base would pass its floor,
   that is, only if more of that item than its kits need is already in the buffer, aboard or
   pending. Its inputs stay in place, because they are its plan's claim and the kit floor protects
   them. Selection always starts or switches toward a ready task. A switch-over ends in finite
   ticks. Its target stays ready, since no other tier exists.
5. **That output leaves.** A run in progress finishes. Material in Stock beyond the kits is either
   an input of an admitted schematic at the same buffer, which is fed by step 2 and consumes it,
   or an output on a leg that books room downstream. That holds back to the hold, which has room by
   assumption. Step 4 waits only on such material, so step 5 always has an output to move: the
   wait the first version of this proof could not discharge was on a reserve with nothing in it.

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
| One hold-back per facility, the bulkiest output it may start next, counted by booking and not by admission | Found at plan review: a buffer at the admission edge refused every booking, a kit's own missing input included, and the facility waited for that input for good. Counting it in admission too still let a run's completion shrink the prefix, as the idle facility reserved again. |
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
  - **An admitted kit's missing input is bookable** whenever its source holds it: the line may book
    at least the least of the shortfall and what the source holds.
  - `ClaimInvariantViolations` is empty.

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
