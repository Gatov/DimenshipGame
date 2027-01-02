# The docs folder

What each document is for, whether it is current, and which one to believe when two disagree.

## Current documents

These have no date in the name because they are kept up to date. Design documents live in `docs/design/`; names are
lowercase words joined by hyphens, without `Dimenship` in them.

| Document | What it holds | Status |
| :--- | :--- | :--- |
| `docs/design/game-design.md` | The foundation design of the whole game, and its vocabulary | Current |
| `docs/design/world-rules.md` | How the world works: the strata, their clocks, the shift, matter, what a sighting is worth | Current |
| `docs/design/story.md` | Who the people are, what they say, and the words the demo shows | Current; section 3 is a draft |
| `docs/design/balance.md` | Why things cost what they cost. The values are in `dimenship/content/` | Current |
| `docs/design/production-scheduling.md` | What makes production worth optimising | Core combination settled 2026-10-10; the rest is exploratory, and its section 2 describes the game before room programs |
| `docs/design/programming.md` | Programs as things a player owns, edits and finds | Partly built; its opening note says what has changed. Its examples predate GDD v0.9 |
| `docs/design/mission-monitor.md` | The Mission Monitor | Proposal; the dock is built, the wide scenes are not |
| `docs/design/art-direction.md` | The look, and the rules a drawing must obey to load | Current, for the artist |
| `docs/known-issues.md` | Known faults in orders and rooms, open and closed | Current |
| `docs/publisher-demo-rehearsal-sheet.md` | The presenter's page for the publisher demo, and the pitch said before it | Current |

## Which one wins

- **Vocabulary and game behaviour:** `docs/design/game-design.md`.
- **How the world works:** `docs/design/world-rules.md`.
- **Who the people are and what they say:** `docs/design/story.md`.
- **The number the game runs on:** the JSON in `dimenship/content/`. `docs/design/balance.md` holds the reason.

A disagreement between two of them is a bug in one of them. Fix it rather than working around it.

## Records

A date in the name means a record of that day. Its paths are kept working; its words are not brought up to date.

| Folder | What it holds |
| :--- | :--- |
| `docs/superpowers/specs/` | Design specs, one per change |
| `docs/superpowers/plans/` | The implementation plan for each spec |
| `docs/reviews/` | Reviews of a design with their adjudications, and measurement and build reports |
| `docs/archive/` | Documents the game has moved past. Each opens with a note naming what replaced it |

## Pictures

| Picture | What it shows |
| :--- | :--- |
| `docs/art/console-overview-sketch.jpg` | The owner's sketch of the console's overview |
| `docs/art/base-overview.png` | A concept picture of the vessel schematic |
| `docs/art/programming-view.png` | A concept picture of the programming view |
| `docs/art/projection-panel-sketch.jpg` | The owner's sketch of the rising glass and a mission directive |
| `docs/art/launch-holoscreen/` | Mockups of the launch screen, with notes |
| `docs/art/rock-field/mockup.html` | An animated mockup of a seeded rock field, opened in a browser (2026-12-23) |
| `docs/art/corridor-scene/` | The 3D scene the lead plate's drawing (`corridor.svg`) is made from: its scripts, and a `.glb` for Blender (2026-12-24) |
| `docs/art/pgc-demo/` | The first fight of the PGC demo as the game draws it: three drones down, one left, and the crew goes home (2026-12-30, before content 0.14.0 made the swarm three) |
| `docs/art/scan-reveal.png` | Four drawings as they come up off the projector, each half drawn and then whole: the intro's first, Mara, the corridor and the Rift (2027-01-02) |

They are where an idea came from. The running game and the specs have since moved on from their labels and numbers.

## Old names

Moved on 2026-12-23. GitHub issues and older commits still use the names on the left.

| Was | Is |
| :--- | :--- |
| `docs/Game Design.md` | `docs/design/game-design.md` |
| `docs/Dimenship World Rules.md` | `docs/design/world-rules.md` |
| `docs/Story.md` | `docs/design/story.md` |
| `docs/Dimenship Programming.md` | `docs/design/programming.md` |
| `docs/Dimenship Balance.md` | `docs/design/balance.md` |
| `docs/production scheduling and automation - gameplay design.md` | `docs/design/production-scheduling.md` |
| `docs/Dimenship Mission Visualization Proposal.md` | `docs/design/mission-monitor.md` |
| `docs/Dimenship Art Direction Brief.md` | `docs/design/art-direction.md` |
| `docs/reviews/2026-12-16-known-issues.md` | `docs/known-issues.md` |
| `docs/specs/` | `docs/archive/` |
| `docs/sketch_concept.jpg` | `docs/art/console-overview-sketch.jpg` |
| `docs/Dimenship Base Overview.png` | `docs/art/base-overview.png` |
| `docs/Dimenship programming.png` | `docs/art/programming-view.png` |
| `docs/Dimenship Projection Panel Sketch.jpg` | `docs/art/projection-panel-sketch.jpg` |
| `docs/mockups/launch-holoscreen/` | `docs/art/launch-holoscreen/` |
