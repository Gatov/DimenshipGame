Status: section 1 written (the rounding fix, Task 2); the room-booking sections follow with their tasks.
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
