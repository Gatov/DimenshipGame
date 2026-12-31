# The Craft Is Never Wholly There: Design

Date: 2026-12-31
Status: Approved by the owner, 2026-12-31, and its look again from two films. Built on `claude/craft-half-there`, not merged. The demo rehearsed to its end with it, 2026-12-31.
For: the mission animation (the Mission Monitor's feed, its replays and simulations, and the pad cards) and the world rules.

## Goal

At every site the craft is drawn half in that place and half out of it, and the world rules say why. Today only the corridor's craft
is ghostly. At the Shallow Rift, the Ship Wreck and the Lost Freighter it stands there whole.

The look follows from a rule and is not decoration. The rule gives a reason for three things that are true already:

- **The craft is never lost.** The pull holds only the craft, because the craft is part of its pad (World Rules §4.2). It never wholly
  leaves the pad, so there is always something to pull it back by.
- **Drones do not shoot at it** (drone swarm spec, Decision 15, a ruling given without a reason). It is not there enough to hit.
- **A bot can be lost.** A bot goes all the way out, and the craft does not.

It also helps the picture. The craft is the largest and brightest thing in every trip and does nothing while the bots work. Dimmed, it
leaves the eye to the bots, the rocks and the drones.

**Not goals:** any change to a flight, a fight, a trip's length or what a site holds; new art; the craft on the launch screen; the corridor.

**What would make it a failure although it works:** a player who takes the craft for broken, switched off or a hologram; a craft that
cannot be found on a pad's card; a flicker that pulls the eye from the bots.

## Source material

The owner, 2026-12-31:

- "let's not do visual changes for the sake of visuals. What's more interesting, should we also show our craft as the one that is not
  completely in this dimension (same as in investigation mission) and make it default"
- "Half there", choosing between the two strengths below.

Documents: `docs/design/world-rules.md` §4.2 and §4.3; `2026-12-17-evidence-drone-design.md` Decision 7 (the corridor's craft), whose last
sentence, "the Rift keeps standing", is replaced here; `2026-12-14-rift-mining-animation-design.md` Decisions 7 and 8 (the shift, the drive).

## Approaches

Two strengths were drawn on the same trips and judged from stills, at the feed's size and on a card.

1. **As in the corridor**: two faint copies, neither one clear. One look everywhere, but the craft nearly disappears on a card, and
   tonnes of ore are unloaded into something that is hardly there.
2. **Half there** (picked): one clear hull, dimmed, with a faint echo drifting beside it. It still reads as the craft at every size.

## Decisions

### 1. The rule

World Rules §4.2 gains one rule: **The craft is never wholly there. Part of it stays with its pad, and how much of it shows depends on the
place.** *Settled (the owner, 2026-12-31).* Under it, as Draft:

- That is why the pull always has hold of it, and why nobody at a site shoots at it.
- **What leaves the craft is wholly there.** A bot, and the ore it cuts, are as solid as the place they are in.
- **They cross at the ring** round the craft's station. In a building the ring is the ripple the bot flies out of.
- Inside a watched building the craft shows least. (It first said "in a guarded place", which the wrecks are too, and there it shows as it always does.)

It does not answer why Ilan cannot ride a craft (§9, question 1), which stays open.

### 2. What is drawn

| Part | Now | Half there |
|---|---|---|
| Hull and drive | full strength | 62% strength, in the same place, standing still |
| Echo: a second hull and drive | none | 24% strength, just behind the hull, drifting up to 5 scene units, its drive turning the other way |
| Flicker | none | the echo's is the corridor's; the hull's is far slighter |
| The ring, its arc and ripple, and the six lights on the corners | as they are | unchanged: they are the doorway |
| Bots, rocks, drones, marks | full strength | unchanged |

The hull stands still because the lights, the docks and the bots' flights are placed by it. The two strengths are the ones the owner saw. The flicker
and the drift are ***my call***, to be set by eye in motion.

### 3. Arriving and leaving

The shift keeps its 1.2 seconds, its ripple and its order, the drive before the hull. The hull rises to its 62% and not to full, and the
echo comes and goes with it.

### 4. Where it applies

- **Every scene but the corridor**, in the live feed, a replay, a simulation and a card. It is the default: a scene's sidecar says nothing to
  get it, and `"craft": "ghost"` still means the corridor's fainter one. A new site is half there unless it says otherwise.
- **The launch screen keeps a whole craft.** There it is at its pad.
- **On a card, and with reduce motion on**, the echo stands apart and still, as the corridor's copies do.

### 5. What does not change

No rule of the simulation, no content number, no save, and so no recorded checkpoint. The presenter's lines stay.

## How it is checked

- The quick tests, with one added for whatever of the drift and strength is worked out without Godot.
- Stills of all four sites before and after at the demo's size, the console's default size and on a card. The corridor's must not change.
- **A short film at the demo's speed, for the owner to see before it is finished**: the arrival, bots unloading and the leaving. Only stills
  have been seen so far.
- The demo exported, rehearsed and filmed again. If that cannot be clean by 11 January 2027, the demo goes with the trip camera alone.

## Documents to change with it

World Rules §4.2, §10 (its row: `MissionScene`, `GhostCraft`) and §11; one line in GDD §5.12 pointing there; `docs/design/mission-monitor.md`; and the notes in
`dimenship/scripts/ui/missions/CLAUDE.md`.
