# A Busyness Chart on Each Building: Implementation Plan

Status: Built. Carried out inline by one session, at the owner's word ("Approve, build it").
Spec: `docs/superpowers/specs/2027-01-02-busyness-chart-on-buildings-design.md`

**Goal:** a reactor's, a factory's and the dust collector's card draws how much of each of the last sixty ten-second steps the building worked.

**Architecture:** the kernel's `UtilizationWindow` answers its buckets' worked shares, the snapshot carries them, a shell model says which facility
has a chart and what its row reads, and the card draws both with the control the computer's chart is drawn with.

## Global constraints

No state, save, save version, content or checkpoint changes. No card changes size and no route moves. No new colour: bars are `Accent` on the
meter's trough. Integers only in the kernel. Quick tests only; one Godot at a time.

## Review focus

- A young ring (fewer than sixty buckets hold ticks): only those are bars, and the newest is the share of the ticks it has.
- A ring that has wrapped: the oldest bar is the bucket after the head, not bucket 0.
- A Launch Pad, an unbuilt slot and a bare one: no chart, and the row reads what it reads today.
- A buffer the snapshot does not carry: `BUFFER ABSENT` is said and no chart is drawn.
- The computer's chart looks as it did: the same bars, gap and amber for more in use than there is.

## Tasks

1. **The bars.** `UtilizationWindow.WorkedPermille()` in `src/Dimenship.Core/State/VesselState.cs`: an `int[]`, oldest first, one entry per bucket
   that holds ticks, each `Working * 1000 / ticks in the bucket`. `ExecutorState.Worked` (`IReadOnlyList<int>`, an init property defaulting to
   empty, as `RoomState`'s lists are), filled in `SnapshotBuilder`. Tests in `tests/Dimenship.Core.Tests/State/UtilizationWindowTests.cs`, on a
   ring filled by `Record`: a full bucket, a part-filled newest one, a wrapped ring, a young one, and that the bars weighted by their ticks give
   `Total(Working) * 1000 / Measured`; and in `TelemetryTests`, that the snapshot's bars are the ring's.
2. **Who has a chart, and the row.** `src/Dimenship.ShellModel/WorkRow.cs`: `WorkRow(string Words, IReadOnlyList<int>? Bars)` and
   `WorkRow.Of(snapshot, executor, makes)`; `WorkRow.Bars` (60, the window over the bucket) is how many bars a full chart has. Bars are null for a
   Launch Pad, an unbuilt or bare slot and a missing buffer, whose words are today's (`{lead}BUF 12%`, `{lead}BUFFER ABSENT`); with bars the words
   are `4 ORDERED` or nothing. Tests in `tests/Dimenship.ShellModel.Tests/WorkRowTests.cs`, on the shipped vessel.
3. **The drawing.** `BusyChartView` takes bars as well as a `BusyChart` (`Show(IReadOnlyList<int> bars)`, drawn again only when they differ), an
   optional fixed width, and a gap its owner sets (none for a building's, whose bars are two units wide). `ExecutorCard`'s reading row becomes the words and the
   chart, 120 units wide at the row's right end, hidden when `Bars` is null.
4. **Checks and notes.** The quick suites, an export, the thirteen checkpoints, a rehearsal and stills beside today's recording;
   `dimenship/scripts/ui/focus/CLAUDE.md` and `widgets/CLAUDE.md`, the spec's and this plan's status.
