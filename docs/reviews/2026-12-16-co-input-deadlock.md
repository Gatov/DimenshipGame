Status: fixed, 2026-12-16, by `docs/superpowers/plans/2026-12-16-co-input-room.md` (Task 4) under
`docs/superpowers/specs/2026-12-16-co-input-room-design.md`: lines book room when they load, and every
admitted task keeps room for one run per owner. Found while building the unfinished vessel's replay
policy (Task 8).
# Deadlock diagnosis: one order for 4 or more bulkheads never completes

Four kernel prototypes were built in the working tree behind environment variables, measured with
the tracer and `tools/replay-diff.sh HEAD`, and then reverted. The tracer is a scratch console
project outside the repository (scratch, not kept).

## Summary

- **The cause is in the kernel, and bulkheads are only one case of it.** The defect is a circular wait
  over the room in one shared facility buffer, and it has two parts.
  1. `StorageMath.RoomForDelivery` holds back room for one run's **output** and never for a run's
     **other inputs**. One input of a multi-input run can therefore take all the room the run needs for
     its partner.
  2. A line keeps loading its current whole-plan transfer whatever room is left at the far end
     (`CanLoad`, by design), and it freezes when the head cannot unload. The partner input queued
     behind that transfer on the same line never gets aboard.
- **The bulkhead case.** Hardened Blanks returning from Reactor Alpha fill `factory_a_buffer`. The
  Components that `assemble_bulkheads` also needs are stuck behind 32,000 Basic Metals on
  `factory_a_feed`.
- **The same defect without a workpiece.** One order for **2.5 Robot Modules** deadlocks the same way:
  5,000 Components fill the buffer, and Technical Materials wait behind them.
- **The smallest failing orders on Free play** (one order, queue order):
  - Bulkheads fail at **3.80** (76 runs) and complete at 3.75. This threshold is a timing race.
  - Modules fail at **2.50** and complete at 2.40. This threshold is a capacity limit.
- **It is not a content problem.** At double the facility buffer size, 6 bulkheads complete and 7 do
  not. Capacity moves the threshold and cannot remove it.
- **No small local rule keeps `replay-diff` at 48 identical and is correct.** Three narrow prototypes
  each either regressed replays or opened a new deadlock (section 5).
- **The proposed fix is a design-level kernel rule: input slices plus room booked at loading.**
  - It removes every failing case: 4, 6 and 10 bulkheads, 2.5 and 10 modules, and 5 frames. It also
    runs them at linear speed.
  - It finishes demands that are "not ready" in today's replays (e1-b-manual, e1-b-urgent and
    situation-b-hold under replenishment).
  - It changes 36 of 48 replays and leaves four runs newly unready. So it is a direction for a spec,
    not a patch to land.

## 1. Reproduction

### How the tracer runs

The tracer references `Dimenship.Core` and nothing else.

1. It loads the shipped content and starts `SimulationEngine.NewGame` on `default_vessel`, with the
   full opening hold.
2. It commits one order through the composer's path: `PlanDraftEditor.Create(goal, engine, null, null)`,
   then `Approve`, then `Execute(CommitPlan)`.
3. It steps one tick at a time.
4. At an interval it prints both buffers, the four lines touching Factory Alpha, both facilities and
   every unfinished task.

Usage:

```
dotnet trace.dll <content> 4000 25 1650                  # 4 bulkheads
ITEM=module dotnet trace.dll <content> 2500 50 1200      # 2.5 modules
ORDERS="0:module:2500;300:bulkhead:500:dock_a_hold" ...   # several orders (item:qty:dest:assemble)
```

A replay script reproduces it too (scratch, not kept; `default_vessel`, one demand of 4,000
bulkhead at tick 0). Its Unfinished table ends with:

- `form_blanks` at 77/80 runs.
- `harden_blanks` at 77/80 runs.
- `assemble_bulkheads` at 0/80 runs.
- The Component feed at 0/8000, `DestinationFull`.

### Thresholds (Free play, one order at tick 0, queue order)

| Order (milli) | Result | Order (milli) | Result |
| ---: | :--- | ---: | :--- |
| bulkhead 3000 | ready at 1,934 | module 2000 | ready at 910 |
| bulkhead 3500 | ready at 2,174 | module 2400 | ready at 1,067 |
| bulkhead 3750 | ready at 2,339 | **module 2500** | **never** |
| **bulkhead 3800** | **never** | module 5000 / 10000 | never |
| bulkhead 4000 / 6000 / 10000 | never | robot_frame 5000 | never (the module defect inside it) |

### The plan the planner emits for 4 bulkheads

| Task | Line or facility | Quantity |
| :--- | :--- | :--- |
| #3 Basic Metals, hold → `factory_a_buffer` | `factory_a_feed` (26 a tick, length 3) | 32,000 |
| #4 Plate Blank, factory → reactor buffer | treatment line | 8,000 |
| #5 Hardened Blank, reactor → factory buffer | treatment line | 8,000 |
| #6 Component, factory buffer → hold | `factory_a_return` | 8,000 |
| #7 Component, hold → factory buffer | `factory_a_feed`, behind #3 | 8,000 |
| #8 Bulkhead, factory buffer → hold | `factory_a_return` | 4,000 |
| #9 `form_blanks` | Factory Alpha | 80 runs |
| #10 `harden_blanks` | Reactor Alpha | 80 runs |
| #11 `press_components` | Factory Alpha | 80 runs |
| #12 `assemble_bulkheads` | Factory Alpha | 80 runs |

Factory Alpha presses first, because it is set up for that. The components round-trip through the
hold, by the hold-only supply rule.

### Buffer capacities that matter

`facility_buffer` is 25 permille of each item's `holdCapacity`.

| Item | Capacity in the buffer | Amount | Volume in permille |
| :--- | ---: | :--- | ---: |
| Basic Metals | 12,500 | 200, one form run's input | 16 |
| Plate Blank | 5,000 | 100, one form run's output | 20 |
| Hardened Blank | 5,000 | 100, one finishing run's input | 20 |
| Component | 5,000 | 100, one finishing run's input | 20 |
| Bulkhead | 2,500 | 50, one finishing run's output | 20 |

Four bulkheads move 8,000 hardened blanks through a buffer that holds 5,000 of them on its own. So
finishing runs must consume blanks while blanks are still coming back.

## 2. Evidence: 4 bulkheads, ticks 1,000 to 1,650

- **F** is `factory_a_buffer`, its fill in permille.
- **R** is `reactor_a_buffer`.
- **M / P / H / C** are metals, plate blank, hardened blank and component, in milli-units.
- **f / h / a** are completed runs of form / harden / assemble.

| Tick | F fill | F: M / P / H / C | R fill | R: P / H | `factory_a_feed` | Head | Metals loaded | C loaded | Factory Alpha | f / h / a |
| ---: | ---: | :--- | ---: | :--- | :--- | :--- | ---: | ---: | :--- | :--- |
| 1000 | 527 | 4122 / 22 / 965 / 0 | 317 | 1513 / 74 | running | metals 26 | 26,000 | 0 | forming | 28 / 11 / 0 |
| 1100 | 787 | 4122 / 74 / 2213 / 0 | 317 | 1565 / 22 | running | metals 26 | 28,600 | 0 | forming | 41 / 23 / 0 |
| 1150 | 915 | 4222 / 48 / 2839 / 0 | 338 | 1591 / 100 | running | metals 26 | 29,900 | 0 | forming | 47 / 30 / 0 |
| 1200 | 979 | 3827 / 48 / 3321 / 0 | 342 | 1500 / 214 | **frozen, DestinationFull** | metals 1 | 30,680 | 0 | forming | 53 / 36 / 0 |
| 1300 | 980 | 2040 / 35 / 4049 / 0 | 417 | 1400 / 686 | frozen | metals 4 | 31,096 | 0 | forming | 64 / 48 / 0 |
| 1400 | 979 | 252 / 22 / 4777 / 0 | 494 | 1213 / 1258 | frozen | metals 8 | 31,512 | 0 | forming | 75 / 61 / 0 |
| 1450 | 980 | 90 / 0 / 4864 / 0 | 536 | 900 / 1780 | frozen | metals 22 | 31,564 | 0 | blocked | 77 / 67 / 0 |
| 1550 to the end | 980 | 90 / 0 / 4864 / 0 | 556 | 0 / 2780 | frozen | metals 22 | 31,564 | 0 | blocked | 77 / 77 / 0 |

### The steady state

- **F is at 980 permille:** 972.8 hardened blanks and 7.2 metals.
  - The last 20 permille is `ReservedVolume`, held for one `form_blanks` output, because Factory Alpha
    is configured for `form_blanks`.
  - So `RoomForDelivery(F, anything)` is 0.
- **`factory_a_feed` is frozen.**
  - It carries 22, 26 and 26 metals. The metals transfer has 31,564 of 32,000 loaded.
  - The Component transfer #7 has **never loaded a unit**. The line takes its current transfer first,
    and #7 is behind it in queue order.
- **`reactor_a_treat_return` is frozen** with 2,780 hardened blanks still in R.
- **Factory Alpha is `AllQueuedTasksBlocked`.**
  - `form_blanks` has 90 of the 200 metals it needs.
  - `assemble_bulkheads` has blanks but no components.
- **Reactor Alpha is blocked**, with no plates left to treat.

### The cycle

1. `assemble_bulkheads` waits for **Components**.
2. Components wait behind **metals** on the line.
3. Metals wait for **room in F**.
4. The room is held by **Hardened Blanks**, which only `assemble_bulkheads` consumes.

### Why 3 bulkheads escape

- The 24,000 metals transfer is entirely loaded at about tick 950, so the components start loading at
  once.
- At tick 1,000, F is at 980 permille with 1,113 components already in. `form_blanks` cannot place its
  output, so Factory Alpha switches to `assemble_bulkheads`, and the buffer drains.
- That is about 50 ticks of margin. The bulkhead threshold is a race between the last metals getting
  aboard and the returning blanks filling F. It is not a capacity bound.

### The module case (2.5 modules, from tick 600)

- F is at 980 permille: 4,900 components, plus the 20-permille output reserve of `press_components`.
- `factory_a_feed` is frozen with components at its head (4,966 loaded, 4,900 delivered).
- Technical Materials #8 has loaded nothing.
- `assemble_modules` is at 0/50 runs.

The pattern is the same as the bulkhead case: one input of a two-input run fills the shared buffer,
and its partner is stuck behind it on the same line.

## 3. Root cause

The deadlock needs both of these conditions.

### Cause 1: no room is kept for a run's other inputs

- `RoomForDelivery` = free volume − `ReservedVolume`.
- `ReservedVolume` reserves one run's **output** per facility, at its configured or first queued
  schematic.
- That rule was added because a standing feed filled a buffer to the brim and its facility could never
  place its output. Its comment says the stronger number "makes the deadlock impossible instead of
  merely unlikely".
- **Nothing does the same for a run's inputs.** A run whose partner input cannot get in never starts,
  so nothing frees the room. This is the input-side version of the deadlock the output reservation
  closed.

### Cause 2: a co-input cannot pass a transfer that has no room

- `Load` prefers the transfer in hand, then queue order.
- `CanLoad` ignores the destination: "room is asked for at the far end of the belt".
- `Unload` freezes the whole belt when the head cannot be emptied (GDD §5.10).
- The planner emits each leg as **one whole-plan transfer**. It routes every hold input of Factory
  Alpha's stages down its one feed line.
- So when the first transfer into the buffer is bigger than the buffer can absorb before its consumer
  runs, it fills the belt. Everything queued behind it is stuck, including the co-input the consumer
  needs.

Prototype A below shows that Cause 1 alone does not explain it. With room held for the components, 4
bulkheads complete, but 6 still freeze: F holds 158 metals, 100 plates and 4,720 hardened blanks, and
the components' reserved room sits unused behind a frozen metals belt.

### Why it was not seen before

Existing scripts order at most 0.5 bulkhead, which is 20% of the buffer's capacity for blanks. They
order at most 1 frame, whose 2 modules need 4,000 components, 80% of the buffer's capacity for them.
The unfinished vessel's cheapest preparation is 6 bulkheads in one plan, and the shell's ORDER
BULKHEADS orders the whole remainder as one plan.

### What it is not

| Suspect | Why it is ruled out |
| :--- | :--- |
| Matter Mix scarcity | The Free play hold has everything, and `Unplannable` is empty. |
| The replay policy | One order with no controller reproduces it. |
| A missing reservation for the workpiece's return | Reserving F's room for blanks on their way back freezes the metals sooner. The components stay stuck behind them. |
| The workpiece tier | The module case has no workpiece in it. |

### Content or kernel?

**It is the kernel.** Capacity only moves the threshold:

- With `facility_buffer` at 50 permille instead of 25, 4 and 6 bulkheads complete (at 2,430 and 3,374
  ticks), and 7, 8 and 10 never do.
- The module threshold is exactly "the first input's whole order fills the buffer".

A content change could lift the unfinished vessel's 6-bulkhead preparation under the threshold, and
so unblock Task 11's measurement. It would leave the defect one larger order away, on any vessel.

## 4. Proposed fix: input slices plus booking at loading (kernel)

### The three rules

1. **Each input of the queued work gets a slice of the buffer (`StorageMath.RoomForDelivery`).**
   - Some buffers have **two or more** distinct items among the inputs of the unfinished `Produce`
     tasks queued on the facilities that work out of them. In those buffers, each input X gets a slice:
     (full volume − `ReservedVolume`) × (one run's volume of X ÷ the sum of one run's volume of every
     input).
   - A delivery of X may not bring X's stock **plus X already aboard lines bound there** past its slice.
   - A buffer whose queued work has a single input has no slice, as it has no partner to starve. That
     covers every single-input chain.
   - On Factory Alpha with all three stages queued, the slices are about: metals 280, blanks 350 and
     components 350 permille.
2. **Room is booked when cargo is loaded, not when it lands (`RoomForDelivery`, `Room`,
   `RoomAfterConsuming`, `Unload`).**
   - Cargo aboard any line bound for a storage counts against that storage's room, for deliveries and
     for production alike.
   - A head unloads against the plain room left after everyone else's bookings. It does not unload
     against reservations that appeared after it was loaded, because its room was taken at loading.
   - Without this, production or another inflow takes room that cargo already aboard was counting on,
     and that cargo freezes in front of the co-input.
3. **A line loads only what will land (`Load`).**
   - Taking the candidates in the line's usual order, the line loads the first transfer whose
     `RoomForDelivery` at the far end is above zero.
   - It loads no more than that room.
   - If no transfer has room, the line loads nothing. It does not fall back to today's pick, because
     that pick recreates a frozen head.
   - Every load-time check `CanLoad` deliberately left out is now made, so this reverses a decision of
     the conveyor design.

Nothing is saved. Saves are unchanged, because the rules read stock, queues and belts and store
nothing.

### Prototype results

All three rules on, Free play, one order:

| Order | Today | With the fix | Factory Alpha switch-over ticks |
| :--- | :--- | :--- | ---: |
| 3 bulkheads | 1,934 | 1,694 | 240 |
| 4 bulkheads | never | 2,174 | 240 |
| 6 bulkheads | never | 3,374 | 480 |
| 10 bulkheads | never | 5,534 | 720 |
| 2.5 modules | never | 1,055 | 120 |
| 10 modules | never | 3,409 | 120 |
| 5 robot frames | never | 6,169 | 1,200 |
| e1-b-urgent's four orders (tracer) | 1,921 | 2,161 | n/a |

The ablations show each rule is needed:

| Variant | Outcome |
| :--- | :--- |
| Rules 1 and 3, no booking | 4 bulkheads complete. 10 bulkheads, 2.5 modules, 5 frames and e1-b-urgent all deadlock. |
| Rules 1 and 2, with the fallback load | Even 4 bulkheads deadlock. |
| Rules 1 and 3, no booking, with the fallback load | 4 bulkheads complete. 10 bulkheads, 2.5 modules, 5 frames and e1-b-urgent all deadlock. |

### Effect on existing replays (`DIAG_S=1 tools/replay-diff.sh HEAD`)

**12 identical, 36 differ.** Most changes are earlier or later readiness by tens to hundreds of ticks.

Previously unready demands that now finish (these are pre-existing stalls of this class in the shipped
scripts):

- e1-b-manual (replenishment): `upgrade_modules`.
- e1-b-urgent (replenishment): `expedition_bulkheads`.
- situation-b-hold (replenishment): `build_dock_a` and `build_reactor_b`.

Newly unready:

- e1-b-manual (improved): all three demands.
- e1-b-urgent (improved): all three demands.
- revisit (improved): `bulkheads_2`.
- smoke (replenishment): `frame`.

The four regressions were **not diagnosed**. Likely suspects:

- Slices are computed over held or outranked plans' tasks too, so a held plan still claims a share.
- A slice is recomputed as tasks finish, and booked cargo can briefly exceed a shrunken slice.

**So this is a direction to spec and then land with tests. It is not a ready patch, and it cannot
keep `replay-diff` at 48 identical**, because rule 3 changes how every line feeding a near-full buffer
loads. The diff is justified only if the spec accepts that the conveyor now books room.

### What it would need before landing

- A spec deciding:
  - booking at loading, against the conveyor spec's "the destination does not appear here";
  - which tasks count toward a slice (held plans, hand-queued work, priority);
  - how a slice shrinks.
- Kernel tests on `Shipped`:
  - 4 and 10 bulkheads reach `PlanCompleted`;
  - 2.5 modules reach `PlanCompleted`;
  - a belt's head always unloads (no freeze without a reason outside the rule);
  - a single-input chain's deliveries are unchanged.
- The four regressions fixed, and the replay baseline re-recorded. The demo checkpoints re-verified
  with `--verify-checkpoints`.

### Stopgap that unblocks Task 11 today (policy, not kernel)

- Order bulkheads in sequential plans of **at most 3**, committing the next one when the last
  completes.
- On a quiet Free play, 3 completes with about 50 ticks of margin.
- This is not a guarantee. The margin shrinks if anything else uses `factory_a_feed` at the same time.
- Batches of 2 are safer.

## 5. Rejected alternatives (each measured unless noted)

| Alternative | Result |
| :--- | :--- |
| **Content: double the facility buffer** | 6 bulkheads complete and 7 do not. It moves the economy and every replay, and fixes nothing. |
| **Shell or policy batches orders of 3 or fewer** | A workaround. The safe size is a race, it does not cover modules or frames, and a hand-built order still deadlocks. Kept only as the stopgap. |
| **Reserve F's room for workpieces coming back** (like `ReturningVolume`) | Reasoned, not built. It freezes the metals sooner, and the components stay stuck. |
| **Gate `form_blanks` on room for the whole revisit** (GDD: "commits a facility's space until the finished product leaves") | Reasoned. Metals then fill the buffer and the components still cannot arrive. It does nothing for modules. |
| **A: hold back each queued run's missing inputs (all runs) in `RoomForDelivery`** | 4 bulkheads complete. 6 still deadlock behind frozen metals, and 2.5 modules deadlock. |
| **A + B: also pass over a transfer with no room, capped at that room** | Completes every order, but 15 identical / 33 differ. Revisit (replenishment) leaves `bulkheads_2` unready, and 6 bulkheads ping-pong for 112 switch-overs (16,356 ticks). |
| **Narrow A + B: only for half-fed runs** | 29 identical / 19 differ, and it **creates new deadlocks**. e1-b-urgent leaves its modules and bulkheads unready, and revisit (replenishment) leaves `bulkheads_2` unready. A metals slot loaded while there was room froze when production took that room. |
| **Booking + half-fed lack (no slices)** | Bulkheads complete but slowly (6 bulkheads at 14,422 ticks). e1-b-urgent still deadlocks: the half-fed lack vanishes whenever a run is momentarily fully fed, and components take the technical materials' room. |
| **Planner keeps Factory Alpha's components in its buffer** | Reasoned. It breaks the hold-only supply rule, and 8,000 components fill the buffer themselves. |
| **Planner splits big legs into batches** | Reasoned. The plan's rows change shape. "Finishing beats starting" and the preference for the configured schematic do not interleave batches as needed. It is not provably safe. |

## 6. Found on the way: a separate defect

- **`RoomIn` floors, so a run whose output takes exactly the volume of its inputs cannot start in a
  completely full buffer.**
  - `assemble_frames`: 50 modules and 25 frames are both 16,666,666 / 10⁹ of volume.
  - At 1000 permille of modules, `RoomAfterConsuming` gives 24 frames, one short of 25.
- It appeared in the half-fed prototype on 5 frames.
- It is a one-line fix: compare volumes in `CanStart`. It needs its own ticket and its own replay-diff.

## Not verified

- The full NUnit suites under any prototype.
- The four `unfinished/` scripts under any prototype.
- The cause of the slice prototype's four regressions.
- The demo checkpoints.
