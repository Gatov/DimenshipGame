Status: section 1 written (the rounding fix, Task 2); section 2 (Task 4) records a run that failed the bar and was stopped, not landed.
# Co-input room: what the replays say

The co-input room change (`docs/superpowers/specs/2026-12-16-co-input-room-design.md`) lands in
pieces, and each piece is replayed against the commit before it with `tools/replay-diff.sh`. This
review lists every run that differs and what happened to its demands, so no change in readiness is
left unexplained. The bar for each piece: a demand that was ready and is now unready stops the work.

## 1. The rounding fix (spec Decision 6)

`StorageMath.RunFits` replaces `RoomAfterConsuming`. A run is measured as one occupancy, each
holding floored once after the run's change, so a run whose output takes exactly its inputs' volume
starts in a completely full buffer. Master is the merge commit 724ee72, which differs from this
branch only by docs and a Godot panel change, so every difference below comes from this fix.

`tools/replay-diff.sh master`: **47 identical, 1 differ, 0 failed to run, 0 new.** No demand that
was ready became unready.

| Script | Policy | Demand | Ready before | Ready after | Why |
| :--- | :--- | :--- | ---: | ---: | :--- |
| situation-b-hold | replenishment | build_reactor_b | not ready | 5901 | The scripted demand. Factory Alpha's buffer no longer wedges on a run that fits it exactly, so the plans ahead of it clear and its construction unit is made and delivered. |
| situation-b-hold | replenishment | robot_frame#10 | not ready | 3726 | A controller-ordered frame demand; the frames run starts in a buffer full of modules. |
| situation-b-hold | replenishment | robot_frame#11 | not ready | 3886 | As above. |
| situation-b-hold | replenishment | robot_frame#13 | not ready | 4606 | As above. |
| situation-b-hold | replenishment | robot_frame#14 | not ready | 4766 | As above. |
| situation-b-hold | replenishment | robot_frame#15 | not ready | 5582 | As above. |
| situation-b-hold | replenishment | robot_frame#16 | not ready | 5742 | As above. |

The other scripted demands of the run are unchanged: build_factory_c ready at 180,
expedition_frames at 2930, and build_dock_a and upgrade_components not ready at 6000 in both.

The replenishment controller orders from the state, so once the run diverges its later demands are
not the same demands: the base ordered 40, the working tree 32 (interventions 41 and 33). Each
controller-ordered demand from `#19` on is therefore a different order, not a changed one, and is
compared as a set rather than by id:

- `component#19` is ready at 3900 in both, with a goal of 2950 before and 2150 after.
- The base's `#20` to `#34` (frame and component orders) are all not ready at 6000.
- The working tree's `component#20` to `component#26` are seven orders of 2,150, each ready at the
  tick it was committed, and `robot_frame#18` is not ready in either (goal 500 before, 400 after).

So the one differing run gains: seven previously unready scripted or frame demands finish, no ready
one is lost, and the end state moves with it (at the end, components in stock 24,600 to 15,400 and
robot frames 500 to 3,500; factory_a runs 10 changeovers instead of 3, reactor_a 3 instead of 6).
The `build_reactor_b` row's reason is read from the two reports' waiting rows, not traced: in the
base its two transfers wait on `InsufficientSourceMaterial` for ever, and in the working tree the
unit is made.

This is the run the spec's "How we know it works" section expected: a ready demand may only get
faster or slower, and none is slower here. The rounding case itself is pinned by
`StorageMathTests.RunFits_AtExactlyFull_WhenTheOutputTakesExactlyItsInputsVolume` and
`CoInputRoomTests.AssembleFrames_StartsInAFactoryBufferFullOfModules`.

Re-run after the deposit was made to ask the start check's question (`StorageMath.DepositFits`,
fix round 1): **47 identical, 1 differ, 0 failed to run, 0 new**, the same run, and its report is
byte-identical to the one above. No shipped run reaches the boundary where the two answers part, so
no row moved. The case is pinned by `StorageMathTests.DepositFits_WhereverRunFitsAdmitted_OnceTheInputsAreGone`
and `CoInputRoomTests.ABoundaryRun_StartsAndCompletes_WhenItsOutputFitsOnlyAsOneFlooredHolding`.

## 2. Booking, kits and shares (spec Decisions 1 to 4)

**Stopped: the bar is failed, and nothing in this section has landed.** The working tree of Task 4
(lines book at loading, the floors, admission, shares) against its base d0a1d07.

`tools/replay-diff.sh HEAD`: **2 identical, 46 differ, 0 failed to run, 0 new.** **200 demands that
were ready became unready**, 4 that were unready finished, 32 ready demands finished later and 7
sooner. Every one of the eight shipped single orders completes within its bound, and the demo's
checkpoints re-record byte-identical, so the losses are all in multi-order play.

| Run | Ready, now unready |
| :--- | ---: |
| e1-a-manual, e1-a-sustained (each policy) | 14 each: build_factory_b, build_factory_c and every expedition demand |
| situation-a, situation-a-priority (each policy) | 11 each: build_factory_b, build_factory_c and every later demand |
| situation-b, situation-b-priority | improved 5, queue-order 4, replenishment 3: build_reactor_b, build_dock_a, upgrade_components (and build_factory_c, expedition_frames) |
| situation-b-contested, situation-b-hold | improved 4, queue-order 3, replenishment 2 or 1 |
| e1-b-manual, e1-b-urgent (improved) | 3 each: every scripted demand |
| revisit (improved) | bulkheads_2 |
| smoke (replenishment) | frame |
| move (replenishment) | campaign_frames |

Gained: e1-b-manual/replenishment `upgrade_modules` (3209), e1-b-urgent/replenishment
`expedition_bulkheads` (2961), e1-c-held-out/replenishment `repair_2` (5322) and `build_factory_b` (5479).

**Cause 1, the bulk of it: two construction units at one factory never admit.** A facility buffer
holds two construction units (holdCapacity 80,000 at 25 permille), so one unit's output floor is
half the buffer. Factory Alpha configured for one unit's schematic keeps that floor (spec Decision 3
counts the configured schematic at every prefix), and the next queued unit of another kind asks for
the other half, plus its 400 Basic Metals kit: 1,032 permille. That task is never admitted, so no
switch-over may target it, so the configured schematic never changes, so it is never admitted.
Every task behind it in task-id order waits too. Reproduced on `Shipped` with the buffer emptied by
hand: `assemble_reactor_unit` then `assemble_factory_unit` queued on Factory Alpha, the first runs,
the second reads `DestinationFull` for good with nothing in the buffer. This is every loss in the
situation A and E1-A runs and the construction losses in the situation B runs. The spec's liveness
argument assumes the first queued kit fits beside the configured floor; it does not here, and the
cause is not stranded stock.

**Cause 2: a held plan's kit is admitted ahead of the plan the hold waits for** (e1-b-manual and
e1-b-urgent under `improved`). The controller holds the upgrade until the expedition is made. The
held upgrade stays in the prefix (Decision 3) with its delivered metals in Factory Alpha's buffer,
so the expedition's metals feed reads `DestinationFull` behind it and its forming reads
`MaterialClaimed`. The hold waits on the expedition and the expedition on the hold's room. The
prototype lost the same two runs.

**Cause 3, likely: a later plan's transfer books room meant for an earlier admitted kit.** Booking is
per item, so a transfer of a later, unadmitted plan carrying an item an admitted schematic also takes
may book it, and the stock that lands is held by that plan's claim. smoke/replenishment's `frame`,
move/replenishment's `campaign_frames` and revisit/improved's `bulkheads_2` each end with the admitted
plan's feeds `DestinationFull` or its run `MaterialClaimed` behind another plan. Not traced tick by tick.

The four runs the prototype left unready: e1-b-manual and e1-b-urgent under `improved` are unready
again (Cause 2); revisit's `bulkheads_2` under `improved` is unready again and smoke's `frame` under
`replenishment` is unready again (Cause 3, likely). None of them now finishes.
