# Bots Drawn Closer: Design

Date: 2027-01-01
Status: Approved by the owner, 2027-01-01. Built the same day. The demo rehearsed to its end with it.
For: the mission animation (the Missions feed, its replays and its simulations), and with it the publisher demo, PGC London, 18 and 19 January 2027.
The owner chooses the build on 11 January.

## Goal

The bots are what an audience watches on a trip. They were drawn to be read at 12 pixels, and since the console stands at 56 % of the window
(`2027-01-01-rehearsal-polish-design.md`, Decision 1) a fighter in the demo is about 57. At that size its outline is crude, two fighters side by side
melt into one pale blob, and nothing shows that a fighter has an engine, although a miner does.

**Goals:** a fighter and a miner that look like machines at the size the demo shows them; two bots that overlap and are still two; a fighter's push seen as
a flame, since how it flies is what its tactic is.

**Not goals:** damage on the drawing; the craft; the drones; the ship wreck; any change to a flight, a fight, a number of the content or a save; drawing the
two fighters apart.

**What would make it a failure although it works:** a bot harder to find on a card or in a small console than today's; a drawing that says something the
simulation does not; a flame that hides a shot.

## Source material

The owner, 2027-01-01: "Can we enhance some art? Either the craft or bots on animation", then "Bots and engine flame". On 2026-12-31: "let's not do
visual changes for the sake of visuals". The recording of 2027-01-01, measured. The picture of this design: `docs/art/bots-drawn-closer.png`.

## Approaches

1. **New drawings and the flame** (picked): drawings, and one reading of the thrust the run already has.
2. **The same, with armour that breaks off**: shows why the fighters ran, and needs what is broken at every moment of a trip, a scrub backwards included.
   More to test before the build is chosen.
3. **The craft**: turned down. It was dimmed on 2026-12-31 so that the eye goes to the bots, and its line work holds at this size.

## Decisions

1. **A bot has two drawings, and its size on the screen chooses.** From 32 pixels across it is the new one. Under that it is today's silhouette, which
   reads better there: drawn side by side from 12 to 57 pixels, the new lines run together under about 30. The choice is made when the scene is laid out
   and not on every frame of a zoom, so a bot does not change while the camera moves. Cards and the Robotics roster keep today's.
2. **The fighter and the miner are one hull**, the Hauler's seen from above: a chamfered body, the engine's bell aft, and two pods on struts. The miner has
   the collector's cone on its nose, its mouth and its engine where they are today, so its laser, dust, load and flame stay as they are placed.
3. **The body is dark and solid, and the lines are lit**, which is what the Mission Monitor document asks of a bot ("simple dark filled robot silhouettes
   with luminous line-art details"). So a nearer bot covers a farther one. The miner is drawn through the projection shader, which paints everything one
   colour, so its dark body is a drawing of its own under the lines. The shader is not touched, because all the line art of the game goes through it.
4. **A gun is drawn as the one that is fitted**: the pulse gun's short twin barrels on a round mount, or the rail gun's two long rails on a square one,
   after their large drawings. It goes on turning to the bot's enemy by itself. A weapon with no drawing of its own gets today's turret. In the demo both
   fighters start with the pulse gun.
5. **A fighter's engine burns as hard as the fight pushes it.** The flame stands behind the hull, as long as the share of its full thrust in that tick, and
   there is none under a tenth, the same least push that turns the hull. None for a bot that is down or aboard. It is the miner's flame, with its flicker,
   which is the moment's: a pause holds it and a scrub draws it right both ways. It is drawn under the bots and under the shots.
6. **Drones get no flame.** *My call:* three red flames beside the red shots would hide who is firing.
7. **No armour is drawn.** The first sketch had plates on the hull. With damage left out they would stay on a bot whose armour is gone, and the picture would
   say what is not true. They come with approach 2, if it is wanted later.

## What changes

- New drawings in `dimenship/assets/missions/glyphs/`, on the bots' 24-unit square. No file of today's changes.
- `FightStage` says how hard each bot is pushed and which weapon it has. Both are read: the thrust off the run, the weapon off the crew the mission saved.
- `MissionScene` draws them.

No kernel code, content, save or checkpoint changes.

## Checks

- Tests: the new drawings are well formed and on the right square (Godot crashes on SVG that is not); every weapon that ships has a drawing; the flame is
  the run's thrust at a tick, none under a tenth, and none for a bot that is down or aboard; the same moment gives the same flame after a scrub.
- The quick tests of the four suites. The Medium and Slow tests stay parked until mid-January, by the owner's decision.
- Stills of the mining trip, both fights, a replay and a card, beside the recording of 2027-01-01.
- A fresh export of master with this on it, its `--verify-checkpoints`, and a recorded rehearsal. That run also covers the Programs word list, which no
  rehearsal has seen yet.
- The 31 December build stays as the fallback, untouched.
