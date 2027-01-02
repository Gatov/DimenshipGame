# Changeovers on the Busyness Chart: Design

Date: 2027-01-02
Status: Built. The owner asked for it ("a distinct changeover ticks" on the facility cards' charts) and left the design to the session
("Think of a good design"). The look is the owner's to confirm, and has not been seen in the running game yet (*How it is checked*).
For: the base graph. It amends `2027-01-02-busyness-chart-on-buildings-design.md`, Decision 2: a bar is no longer of work alone.

## Goal

A facility's chart draws the time it worked and leaves every other second as the same empty floor. A changeover is not like the others: it
is a minute the player chose to spend by asking for another product, and grouping the work is how they get it back. In the demo's own
recordings Factory Alpha works 16 seconds and changes over for 60, and its chart showed a factory that stood idle.

**Goals:** see on the card when a facility changed over and for how long, without selecting it; tell a changeover from work and from
standing still at the demo's 65 % zoom, and without telling blue from another hue.

**Not goals:** why a facility waited, which the inspector's TIME rows say; a mark on the computer's chart, which changes over to nothing; any
change to a save, a card's size or the routes.

**What would make it a failure although it works:** a chart where a changeover is louder than work, so that a factory that only changes over
looks the busiest on the graph; a colour that asks the player to act.

## Source material

`docs/art/changeovers-on-the-busyness-chart.png`: before and after, on windows the demo's checkpoints save. `UtilizationWindow`, which
already counts a tick of changing over apart from every other stop. The colour vocabulary in `dimenship/scripts/ui/CLAUDE.md`: a changeover
ends by itself and is routine.

## Approaches

1. **A dark body under a bright cap** (picked). Distinct by brightness: the work stays the largest bright mass, and the cap marks every
   changeover, the shortest included.
2. **One flat colour.** The text's grey is as bright as the work and the two run together at 65 %; white and the art's cyan are louder than
   the work; a dim grey is quiet and is easily taken for a shadow of the work.
3. **A new hue, violet.** Clear to most, and close to the accent for a player who does not see red from green.
4. **Amber.** Turned down twice already: it means a wait that may need the player, and a healthy factory would wear it all day.
5. **A mark at the start of each changeover, and no length.** Smaller, and hides what it cost: the share of the ten minutes is the point.

## Decisions

1. **The kernel answers both shares of a bucket as one value**, `WorkBar(Worked, ChangingOver)`, in permille of the ticks it holds and each
   rounded down, so the two never pass the whole. The bars are still the window's the inspector's TIME rows sum, so CHANGING OVER there and
   the chart cannot disagree. No state, save, save version, content or checkpoint changes.
2. **Work stands on the floor and the changeover on it.** All work is then measured from one line, and a bar's whole height is the time the
   facility was taken up. What is left is time it stood, for any cause.
3. **The body is the faint text's colour at 60 % over the trough, and the cap is the titles' colour, two units tall.** One unit is under a
   pixel at 65 % and would be drawn on some cards and not on others. A changeover of one tick is all cap.
4. **The colours are the chart's own in the palette** (`ChartChangeover`, `ChartChangeoverCap`), named there and not at the drawing.
5. **Nothing else on the card changes.** While a facility changes over, its headline reads `Changeover · 42T` and its recipe row shows what it
   is going to, as the new bars grow at the chart's right edge, and that is what teaches the mark. No key is added to the graph's legend, which
   is of the lines' colours.

## Known, and accepted

Only a changeover a batch waits for is counted, here as in the inspector. One that a cancel or a hold left running stops nothing, and those
ticks are counted under whatever the facility itself says it stands for (`RoomWaits.Stood`), so they are floor.

## How it is checked

Tests first: a bucket of both, a tick of every other category marking nothing, the two shares never past the whole for any split of ten ticks,
the bars adding up to the WORKING and CHANGING OVER totals of a wrapped ring, and a real reactor's 60-tick changeover as six full bars. The
quick tests of the four suites, and a build of the Godot project.

**Not done:** the drawing has not been looked at in the engine, which could not be run where this was built. The picture above is drawn from
the same arithmetic and says so. The next export and rehearsal should look at a card during a changeover, at rest and at 65 %. The Medium and
Slow tests and `tools/replay-diff.sh` are parked until mid-January 2027, and are owed.
