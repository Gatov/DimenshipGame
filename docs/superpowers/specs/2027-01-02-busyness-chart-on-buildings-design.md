# A Busyness Chart on Each Building: Design

Date: 2027-01-02
Status: Built. Approved by the owner on 2027-01-02 ("Approve, build it"). Decision 2 was amended the same day: a changeover is marked on its bar
(`2027-01-02-changeovers-on-the-busyness-chart-design.md`).
For: the base graph, and with it the publisher demo, PGC London, 18 and 19 January 2027. The owner chooses the build on 11 January.

## Goal

A building's card says what it does now: `Idle`, `Production`, a wait. It does not say how the last minutes went, so a reactor that works one
run in four and one that never stops read the same whenever both happen to be idle. Central Computing's card already answers that for the
computer, with sixty bars of ten seconds. The other buildings get the same chart, of their own work.

**Goals:** how much each building worked over the last ten minutes, seen across the graph without selecting anything; one chart, read the same way on
every card and on the computer's.

**Not goals:** why a building stood (the owner chose one colour; the inspector's TIME rows say why); a chart on a pad, a storage or Power; any new
thing for the kernel to remember; any change to a save, a card's size or the routes.

**What would make it a failure although it works:** a chart whose width changes as orders come and go, which reads as a changed history; a chart
that disagrees with the inspector's WORKING share; a card that outgrows its cell.

## Source material

The owner, 2027-01-02: "We could add business chart on each building, to show usage", then "Busynesd", and of the two versions shown, "A" (one
colour). The picture of this design: `docs/art/busyness-chart-on-buildings.png` (as built: stills of the rehearsal, at rest, at the demo's 65 % and enlarged). `UtilizationWindow`
(`src/Dimenship.Core/State/VesselState.cs`); `BusyChart` and `BusyChartView`, and `2026-12-28-central-computing-micro-cores-design.md`, Decision 9;
`ExecutorCard`; the colour vocabulary in `dimenship/scripts/ui/CLAUDE.md`.

## Approaches

Of what the chart shows: **one colour, the share worked** (picked by the owner), or the same with amber and red bars for a stop that needs the
player. The second was the recommendation and was turned down.

Of where the bars come from:

1. **The kernel's own window** (picked). Every facility already keeps its last ten minutes in sixty buckets of ten ticks, by cause, and saves it.
   The snapshot carries only the sums today; it would carry the worked share of each bucket too. The chart is then right after a load, after a
   presenter's jump to a checkpoint and at any speed, and its average is the inspector's WORKING share, because both read one ring.
2. **The shell's own memory, as the computer's chart is.** No kernel change. Turned down: it starts empty after every jump and load, at ×30 it
   sees one tick in thirty and fills the rest by guessing, and it is a second count beside the kernel's that the TIME rows could contradict.
3. **A number and no chart** (`WORKED 34%`). Cheapest, and shows no pattern, which is what was asked for.

## Decisions

1. **Reactors, factories and the dust collector have a chart; a Launch Pad has none.** A pad's usage is its trips, and its window reads idle for
   ever. Storage and Power have their own bars, and the computer its own chart. An unbuilt or bare slot has none. Which facility has one is
   answered by a shell model and tested there, not by the card.
2. **A bar is the share of its ten seconds the building worked**, oldest at the left, newest at the right edge, in `Accent`, on the trough the
   computer's chart stands on. Worked is a run in progress; a changeover and every wait are not. The newest bar is the share of the ticks it has
   so far, as the computer's is. A building younger than ten minutes has fewer bars, and they grow from the right.
3. **The chart is on the row that reads `BUF 0%` today, at a fixed width** of 120 units of the card's 220 (two a bar), at the row's right end, so
   the charts stand in a column down the graph and no chart is ever rescaled.
4. **That row keeps the count of orders and gives up the rest.** Beside a chart of that width there is room for `4 ORDERED` and not for
   `4 ORDERED · BUF 100%`. The buffer's percent goes, because the gauge down the card's right edge shows the same reading and the inspector has
   the number; the count of orders stays, because the card is the only place on the graph that shows it. The dust collector's `MAKES VOID DUST`
   goes too: the recipe icons on the row above say it. `BUFFER ABSENT`, which is a fault, is still said, in the chart's place.
   *This is the one thing the first picture did not show, and it is the owner's to overrule.*
5. **The snapshot carries the bars and the card draws them.** The kernel answers each bucket's worked share in permille, whole numbers, oldest
   first, for the buckets that hold ticks. The state, the save and its version are untouched, so no checkpoint is recorded again.
6. **One drawing for both charts.** The computer's view and a building's are the same control, handed its bars, so the two cannot come to look
   like different things. The computer's amber bar for more in use than there is stays the computer's.
7. **Nothing else on the card changes:** five rows, the same height, the run's meter, the program's button and the gauge where they are.

## Left to the builder

How the bars reach the snapshot without breaking a record's equality (a list compares by reference). How narrow bars are drawn: at the demo's
65 % a bar is 1.3 pixels, and the computer's gap of 0.75 would leave half of it, so the gap goes under some width. When the chart is drawn
again (only when its bars moved, as now).

As built: the bars are a type of their own on the snapshot, `WorkHistory`, equal by its shares, because a kernel test holds two snapshots of one
world equal. A building's bars touch, with no gap: the first rehearsal drew them with a quarter of a bar between and they came out a barcode at
half the colour, at rest as well as at 65 %. The computer's chart keeps its gap, since its bars are wider.

## Known, and accepted

In the demo the reactor and the factory work in short bursts and stand idle most of the time, so their charts are a few bars on an empty floor,
and the collector's is full. That is what happened. No number is tuned to make a chart look busier.

## How it is checked

Tests first: the kernel's bars against a ring filled by hand (a full bucket, a part-filled newest one, a ring that has wrapped, a young one), and
that their weighted average is the WORKING share; the shell model's answer for each kind of facility. The quick tests of the four suites. Then an
export, its thirteen checkpoints, and a rehearsal, with stills of the base graph at 65 % set beside today's recording: no card changed size, no
route moved, the chart readable. The Medium and Slow tests and `replay-diff` are parked until mid-January and will not be run.
