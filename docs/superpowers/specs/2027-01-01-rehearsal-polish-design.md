# Rehearsal Polish for the Publisher: Design

Date: 2027-01-01
Status: Approved by the owner, 2027-01-01 (set 1 of the review of the 31 December recording). Built on `claude/rehearsal-polish`, not merged.
For: the publisher demo, PGC London, 18 and 19 January 2027. The owner chooses the build on 11 January.

## Goal

The demo's story works, but its best moments were the smallest things on the screen and its win was never said. Make the trips and the replay
large, say how a fight came out, and mend what looks broken. Nothing in the simulation, the save, the content's numbers or the fights changes.

**Not goals:** a closing plate and slower fights (set 2, which waits for this set to rehearse clean), sound effects, new art, drawing the two fighters
apart, contrast.

## Source material

The recording of 2026-12-31 (`three-drones`), looked at in stills every three seconds and measured. The owner, 2027-01-01: "Do set 1. For the
report, instead of drones left, write damage in %".

## Approaches

The review offered two sets: small layout and wording changes alone (set 1), or those with a closing plate and slower fights (set 2). The second is
worth more to the ending but needs a new speed and a new plate days before the build is chosen. The owner picked the first.

## Decisions

1. **The console stands at 56 % of the window for a trip and for a replay, over the base graph.** It stood at 40 % for a trip and at its everyday
   height for a replay. Beside any other view it stays at 40 %, because the demo has the presenter build a bot on Robotics while the miner is away.
   A replay gives way to the Programs screen and the console goes down. A height the presenter dragged is kept, as before.
2. **A fight's report opens with how it came out**: `WON`, `NOT WON · 91 % DAMAGE DEALT` or `CREW LOST · 40 % DAMAGE DEALT`, a size larger and in
   the colours the twenty simulated fights have. The percent is of the strength of the whole swarm, each drone's share stopping at what it had, and
   is rounded down, so a fight with a drone left never reads 100. The live feed and the replay open with the same line. It is left out, as the bill is,
   for a trip that flies otherwise today.
3. **A fight is not compared with the last trip's length.** `HOME IN 2:20. LAST TRIP WITH 2 BOTS: 1:53` made the win read as slower than the loss.
   Mining trips keep the line.
4. **While Mara checks (directive 6) shows the armed Hauler**, which its text asks for, and not the launch pad for a third time.
5. **The launch screen's site row has room for its three lines**, and a rock field is shown as a pebble: its scene has no rocks before a trip
   brings its own, so the thumbnail was an empty box.
6. **The status bar is inset from the window's edges, and a name on a card or an order shrinks before it is cut**, down to the smallest type.
7. **The presenter's sheet** moves "The art and the music are placeholders" from the first flight to the talk after the demo, and uses the glass's
   own GO TO LAUNCH PAD.

## Checks

The quick tests, the exported build's `--verify-checkpoints`, a rehearsal, and stills of each change beside the old recording. The Medium and Slow
tests stay parked until mid-January, by the owner's decision.

At 1920x1080, in the demo's first fight, everything is drawn 1.36 times as large live (the craft's ring is 380 pixels across where it was 280), and about
2.9 times in its replay (328, was 112).
