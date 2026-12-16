Status: section 1 (the rounding fix, Task 2) and section 2 (Task 4, as landed) written; the two losses in
section 2 accepted by the owner, 2026-12-16.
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

Lines book room at loading. Every admitted task keeps one run's kit and output room for its owner.
Only the head owner books past its floor, with its shares. Work queued by hand counts the plans'
surplus. This is Task 4 as landed, against its base d0a1d07, with spec Decisions 2 to 4 as revised
at Task 4.

`tools/replay-diff.sh` against the spec's revision commit, which differs from d0a1d07 by docs only:
**3 identical, 45 differ, 0 failed to run, 0 new.**
- **2 ready demands became unready.** Both are accepted by the owner, 2026-12-16.
- **1 unready demand finished.**
- **81 ready demands finished later and 54 sooner.**

The eight shipped single orders all complete within their bounds. The demo's checkpoints re-record
byte-identical.

### How it got here

The first build of this section failed the bar: 2 identical, 46 differ, 200 ready demands unready.
It was stopped, not landed. The designer measured three causes, and the spec's Decisions 2 to 4 were
revised for them:

1. **The configured schematic's output floor.** Factory Alpha, set up for one construction unit,
   kept half its buffer for one. A second unit of another kind (500 + 500 + 32 permille) was never
   admitted, so the set-up never changed. Dropping the configured floor alone brought the losses
   to 27.
2. **Per-item floors met by another plan's stock.** Claims made that stock unspendable, so two plans
   each held what the other's run lacked, for good. The held upgrade of e1-b under `improved` did
   the same to the expedition. Per-owner floors, with a plan booking only what its own admitted work
   takes, brought the losses to 9. With the refinement that a task with no run left to start keeps
   no input kit, the 9 losses were all throughput.
3. **Shares over every owner.** These left the running plan one run's inputs at a time. Factory Alpha
   changed over 47 times in e1-c against 16, and all eight of e1-c's `queue-order` demands went
   unready. The head-owner rule brought the losses to the two below.

The kept reports of every round are in the designer's scratchpad. The measurements are in the
Task 4 report, `.superpowers/sdd/2026-12-16-co-input-room/task-4-report.md`.

### One row per differing run

Columns:
- **Slower** and **Faster** count demands, controller orders included, that were ready in both and
  moved.
- **Lost** and **Gained** count demands whose readiness flipped.
- **Scripted moved** counts the scripted demands whose ready tick changed, out of all of them.

Under `replenishment` the controller orders from the state, so once a run diverges, an order with
the same `#n` id may be a different order.

| Script | Policy | Slower | Faster | Lost | Gained | Scripted moved | Largest change |
| :--- | :--- | ---: | ---: | ---: | ---: | ---: | :--- |
| e1-a-manual | improved | 3 | 0 | 0 | 0 | 3/15 | build_factory_c 337→372 |
| e1-a-manual | queue-order | 2 | 0 | 0 | 0 | 2/15 | build_factory_c 337→372 |
| e1-a-manual | replenishment | 3 | 5 | 0 | 0 | 8/15 | expedition_2_modules 2863→2704 |
| e1-a-sustained | improved | 3 | 0 | 0 | 0 | 3/15 | expedition_3_modules 3904→3962 |
| e1-a-sustained | queue-order | 2 | 0 | 0 | 0 | 2/15 | build_factory_c 337→372 |
| e1-a-sustained | replenishment | 3 | 5 | 0 | 0 | 8/15 | expedition_2_modules 2863→2704 |
| e1-b-alone | replenishment | 0 | 1 | 0 | 0 | 1/1 | expedition_bulkheads 957→953 |
| e1-b-manual | improved | 2 | 0 | 0 | 0 | 2/4 | upgrade_modules 2042→2046 |
| e1-b-manual | queue-order | 3 | 0 | 0 | 0 | 3/4 | upgrade_modules 2041→2807 |
| e1-b-manual | replenishment | 2 | 0 | 0 | 0 | 2/4 | upgrade_technical 799→852 |
| e1-b-urgent | improved | 2 | 0 | 0 | 0 | 2/4 | upgrade_modules 2042→2046 |
| e1-b-urgent | queue-order | 1 | 2 | 0 | 0 | 3/4 | upgrade_modules 1438→1198 |
| e1-b-urgent | replenishment | 2 | 0 | 0 | 0 | 2/4 | upgrade_modules 1918→5110 |
| e1-c-held-out | improved | 8 | 0 | 0 | 0 | 8/9 | repair_6 3271→3901 |
| e1-c-held-out | queue-order | 1 | 7 | 0 | 0 | 8/9 | repair_4 3117→2589 |
| e1-c-held-out | replenishment | 0 | 1 | 1 | 0 | 2/9 | campaign_frames 1973→unready |
| move | improved | 1 | 0 | 0 | 0 | 1/2 | campaign_frames 1041→1289 |
| move | queue-order | 1 | 0 | 0 | 0 | 1/2 | campaign_frames 1041→1289 |
| move | replenishment | 0 | 1 | 0 | 0 | 1/2 | campaign_frames 1958→1177 |
| revisit | improved | 2 | 1 | 0 | 0 | 3/3 | bulkheads_2 1947→1694 |
| revisit | queue-order | 0 | 0 | 0 | 0 | 0/3 | no readiness moved; the end state differs |
| revisit | replenishment | 1 | 1 | 0 | 0 | 2/3 | bulkheads_2 2318→2799 |
| situation-a-priority | improved | 2 | 0 | 0 | 0 | 2/12 | build_factory_c 337→372 |
| situation-a-priority | queue-order | 2 | 0 | 0 | 0 | 2/12 | build_factory_c 337→372 |
| situation-a-priority | replenishment | 4 | 1 | 0 | 0 | 5/12 | component_reserve 3289→3175 |
| situation-a | improved | 2 | 0 | 0 | 0 | 2/12 | build_factory_c 337→372 |
| situation-a | queue-order | 2 | 0 | 0 | 0 | 2/12 | build_factory_c 337→372 |
| situation-a | replenishment | 4 | 1 | 0 | 0 | 5/12 | component_reserve 3289→3175 |
| situation-b-alone | improved | 0 | 0 | 0 | 0 | 0/1 | no readiness moved; the end state differs |
| situation-b-alone | replenishment | 0 | 0 | 0 | 0 | 0/1 | no readiness moved; the end state differs |
| situation-b-contested | improved | 1 | 3 | 0 | 0 | 4/5 | build_factory_c 1576→180 |
| situation-b-contested | queue-order | 1 | 2 | 0 | 0 | 3/5 | build_reactor_b 1237→337 |
| situation-b-contested | replenishment | 1 | 2 | 0 | 0 | 3/5 | build_reactor_b 5389→337 |
| situation-b-hold | improved | 1 | 3 | 0 | 0 | 4/5 | build_factory_c 1576→180 |
| situation-b-hold | queue-order | 1 | 2 | 0 | 0 | 3/5 | build_reactor_b 2475→337 |
| situation-b-hold | replenishment | 0 | 2 | 0 | 1 | 3/5 | build_dock_a unready→492 |
| situation-b-priority | improved | 2 | 3 | 0 | 0 | 5/5 | upgrade_components 338→888 |
| situation-b-priority | queue-order | 2 | 2 | 0 | 0 | 4/5 | build_reactor_b 1278→337 |
| situation-b-priority | replenishment | 2 | 2 | 0 | 0 | 4/5 | build_dock_a 3460→492 |
| situation-b | improved | 2 | 3 | 0 | 0 | 5/5 | upgrade_components 338→888 |
| situation-b | queue-order | 2 | 2 | 0 | 0 | 4/5 | build_dock_a 1452→492 |
| situation-b | replenishment | 1 | 2 | 0 | 0 | 3/5 | build_dock_a 2972→492 |
| smoke | improved | 3 | 0 | 0 | 0 | 3/3 | components 335→346 |
| smoke | queue-order | 3 | 0 | 0 | 0 | 3/3 | components 335→346 |
| smoke | replenishment | 1 | 0 | 1 | 0 | 2/3 | frame 1697→unready |

The three identical runs are e1-b-alone under `improved` and `queue-order`, and situation-b-alone
under `queue-order`. Three runs differ only in their end state: revisit/queue-order and
situation-b-alone under `improved` and `replenishment`.

**What moved, by cause:**

- **Construction units, faster.** In the situation B runs, build_reactor_b readies at 337 and
  build_dock_a at 492 under every policy, where they took 1,237 to 5,389 ticks. A unit's floor no
  longer waits behind the component upgrade's metals: the upgrade books past its kit only while it
  is head, and the units ahead of it in task-id order are admitted first.
- **The opening construction, slower.** In the situation A and E1-A runs, build_factory_b went from
  316 to 335 and build_factory_c from 337 to 372.
  - Two units at Factory Alpha (500 + 500 permille, plus the second's metals) do not fit together,
    so the second is admitted only once the first unit has left the buffer.
  - Its metals therefore load after the first unit's run, not during it. The buffer peaks at 500
    permille where it reached 600 (situation-a / queue-order, read from the reports).
- **The component upgrade in situation B, slower** (338 → 888 under `improved`). Its tasks come after
  the three construction units' in task-id order, so its kit is admitted behind theirs and it
  becomes head only once they finish (read from the order of the script's demands; not traced tick
  by tick).
- **e1-b's upgrades, slower.** upgrade_modules went 1,918 → 5,110 under `replenishment` and
  2,041 → 2,807 under manual `queue-order`. In the manual run Factory Alpha changed over 33 times
  against 9. Under `replenishment` it changed over 32 times against 38, so the changeover count does
  not explain that run. Neither was traced tick by tick. The expedition is faster or level everywhere
  except e1-b-manual. There it readies at 850 against 804 under `queue-order`, and at 849 against
  804 under `replenishment`. e1-b-urgent / `replenishment` leaves it unready in both.
- **e1-c under `queue-order`, faster:** all eight demands, with 13 changeovers against 16. Under
  `improved` it is slower, by 3–19%. The cause was not traced.

### The two losses, accepted by the owner, 2026-12-16

- **smoke / replenishment, `frame`** (1,697 → not ready within 3,600; ready at 4,073 on a long run).
- **e1-c-held-out / replenishment, `campaign_frames`** (1,973 → not ready within 7,000; ready at
  9,072 on a long run).

Neither is stuck. The replenishment controller commits a small plan every few hundred ticks, and
every one is admitted with its kit reserved. Selection, within a priority tier, takes the current
task, then `Configured`, then queue order, so it interleaves those plans' ready runs with the
head's. Factory Alpha then changes over between their schematics: 16 times against 14 in smoke, and
46 against 40 in e1-c.

The head's booking is not what stalls. Its feeds wait `DestinationFull` only behind other owners'
floors, which liveness needs. The cure would be in selection: a tie-break preferring the head plan's
run within a tier. The owner declined it and accepted the late orders.

### The gain

situation-b-hold / replenishment, `build_dock_a`, not ready → 492. The held upgrade no longer holds
the room the unit's kit needs.

### The four runs the prototype left unready

- **e1-b-manual and e1-b-urgent under `improved`:** all three scripted demands of each are ready, at
  the base's ticks within 4 (expedition 797, upgrade_modules 2,046, upgrade_technical 948). The
  first build lost them to the held upgrade's metals. Per-owner floors cured that: the expedition's
  kit is met by its own stock only.
- **revisit / improved, `bulkheads_2`:** ready, at 1,694 against the base's 1,947.
- **smoke / replenishment, `frame`:** still unready within the script's 3,600 ticks. It is one of
  the two accepted losses above.

### Priority does not jump the room queue

The owner decided this on 2026-12-16. Admission at a buffer is task-id order, whatever the
priority. Priority ranks selection among work that has room.

In e1-b-manual, the expedition given priority is ready in 550 ticks:
- against 1,381 under `queue-order`, where the base had 1,621;
- against 497 under `improved`, the same as the base.

Before this change it took 504, about a third of `queue-order`'s time. It is now under half. The
replay test that pinned "under a third" now pins "under half", and still pins "within a minute of
the improved controller"
(`ExperimentTests.InSituationB_OnePriorityOnTheExpedition_ReadiesItAboutAsFastAsTheImprovedController`).

### Replay tests re-fixtured

`ReplayTests.AHeldPlansStock_IsNamedBehindTheRunsItBlocks` and
`ADemandStarvedForAnHour_RaisesAWaitingAlert_NamingTheDemandItWaitsBehind` ran on situation-b-hold
with its release dropped. There the held component upgrade's cargo filled Factory Alpha's buffer.

Under the revised rules that script blocks nothing:
- the construction units are admitted ahead of the upgrade;
- a held plan is never head, so it books only to its floors.

A held plan's kit still keeps its room, and both tests now stage that:
- a factory unit ordered at tick 0 and held at tick 20, once its metals have landed;
- a reactor unit ordered beside it, whose floors do not fit and which waits for the release.

The reactor unit's feed reads `DestinationFull` behind build_factory_c, its run reads
`MaterialClaimed` behind it, and an hour later the waiting alert is raised.
