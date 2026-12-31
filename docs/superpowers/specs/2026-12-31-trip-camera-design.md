# The Trip Camera Keeps Everyone in Frame: Design

Date: 2026-12-31
Status: Approved by the owner, 2026-12-31. Built on `claude/trip-camera`, not merged. The owner has seen the stills, and the demo rehearsed clean with it.
For: the Mission Monitor's featured feed, its replays, and the pad cards (thumbnails).

## Goal

A player who watches a trip with several bots out should see all of them at once, and a pad's card should show what its trip is doing.

Today neither happens:

- **The camera never zooms.** Each site has one fixed window height (`viewHeight` in its scene's sidecar), and the camera only slides.
  In the Rift the window is 125 units high and the craft is 128, so the craft fills it and the rocks are cut off at the edges. In a
  fight the window is 300 units high, and the fliers are a small knot in a mostly empty picture.
- **It follows one bot**, the first that is out. The others are in view by luck, or while they cut the same rock.
- **A card's still is taken at the wrong moment.** It is drawn again only when the trip's phase or its landed kilograms change. Cargo
  lands as a bot unloads, so the still nearly always shows a bot at the craft, in a square 125 units wide: a slice of the craft and one
  bot. In a fight nothing lands until the end, so the card keeps the moment of arrival.

**Not goals:** a camera the player moves or zooms by hand, a close-up of single shots, new art, any change to the simulation.

**What would make it a failure although it works:** a frame that gives away what has not happened yet; a camera that pulses or never
stands still; bots too small to tell from the background.

## Source material

The owner, 2026-12-31:

- "The tracking and zoom we have doesn't look good, especially for multiple drones."
- "The thumbnail of mission animation looks bad, it mostly shows portion of craft with one bot out."
- "keep everyone in frame and zoom gently"
- "Planned shot will be a spoiler. [...] taking a shot from something that didn't happen yet is not a good idea. Unless you think we
  should only allow replay after the mission finished, we should probably take a snapshot with everything on the screen the moment we
  show what's on the site (our bots out, objects enemies visible)."

Documents: `2026-12-13-mission-monitor-dock-design.md` (its Decisions 4 and 5, on the card's still and the point of interest, are
replaced here for trips to a field), `2026-12-14-rift-mining-animation-design.md` (its Decision 2, the close window, is replaced),
`2026-12-23-seeded-rock-field-design.md` (Decision 9: a field is unseen until the craft arrives).

## Approaches

1. **One fixed frame per trip**, wide enough for all of it. The calmest, but it has to know the whole trip.
2. **A live fit** that always resizes to whoever is out. In a fight the size needed can change by 20% or more in a tick, so it pulses, or it lags and
   loses somebody.
3. **Planned shots**, looked up ahead of time, since a trip is worked out when its craft arrives. Refused by the owner: it is a spoiler.
4. **A frame taken on arrival, which only ever widens** (picked; the owner's idea, with the widening added). It uses only what has
   already been seen, and it stands still most of the time.

**The live feed stays.** Showing a trip only as a replay was considered, because it would allow planned shots. It would cost the live
countdown and cargo, the cards, the craft's shift and the scan of the field as they happen, and leave the demo's trips as waits with
nothing to watch. The picked approach needs no look ahead, so there is nothing to gain by it.

## What was checked before writing

The rule below was run by a throwaway program over the shipped sites: 100 seeds a row, frame by frame at 60 a second, at ×5, for two sizes
of the feed. The game's own view has not drawn it yet.

| Trip | Bot on screen today | With this rule | Somebody outside the picture | The camera never moved after arrival |
|---|---|---|---|---|
| Rift, 1 miner | 73 px | 34 px | never | 100% of trips |
| Rift, 2 miners | 73 px | 33 px | never | 55% |
| Ship wreck, 2 fighters | 30 px | 41 px | never | 48% |
| Lost freighter, 2 fighters | 30 px | 38 px | never | 17% |
| Lost freighter, 1 fighter | 30 px | 39 px | 0.5% of the time | 5% |

These are middle values for a feed of 1395 by 380 pixels, the demo's at 1920x1080. The camera moved at most 6 times in any trip above. **At the
console's default height (957 by 185 at 1536x864) everything is about half that**: miners go from 35 px to 17, fighters from 15 to 20.
A miner is still drawn there and not replaced by a dot, which happens under 12 px.

Closing in again when everybody bunches up was tried as well. The usual size stayed the same and the camera moved more, so it is left out.

## Decisions

### 1. Which trips

Trips to a field: rocks or a swarm. The corridor (a scene with `craft: "ghost"`) keeps the camera it has. The launch screen's thumbnail
and hexagon keep theirs (`WindowAtRest`).

### 2. Before arrival, the frame is the craft's station

The window holds the craft's glyph with the margin of Decision 3, moved inside the drawing. It is chosen without the run, in a replay too, so it
cannot hint at the field.

### 3. On arrival, the frame is taken

The smallest window of the view's shape that holds, with a margin of 24 units round it all:

- the craft;
- at a rock field, every rock at the size it has on arrival;
- at a swarm, the ship and every drone;
- any bot already out.

"Holds" means inside the clear part of the picture: all of it but a tenth of its height at the top and a tenth at the bottom, where the header and
footer strips stand. In a feed that part is fixed and not measured, because a strip that comes and goes would move the camera (Decision 5). The camera eases to it as the scan ring
spreads, so the field is found and the view opens in one movement. The dashed ring round the ship is not one of the things held:
holding it would need today's fight window, and it runs a little off the top and bottom instead.

### 4. After that, it only widens

At each whole tick, a bot that is out or a drone that still flies may be nearer an edge of the clear part than 20 units. The frame then grows, keeping
all it held, until that flier is 24 units further inside than that. It never narrows and never lets go of what it held until the trip ends.
The way home keeps the last frame. Fallen bots and drones ask for nothing.

**It stops at twice the height it had on arrival.** A bot can fly off and not come back (`Maneuver.BreakDistance`), and a camera that
kept it would shrink the fight to dots. A flier past that is let go, and the lanes of a replay still show it.

### 5. The frame is worked out from the past alone, and the same everywhere

The frame at a tick is a function of the run, the view's shape and the ticks from arrival up to that one. It never reads a later tick,
although the run has them. So a replay frames a trip as the live feed did in a view of the same shape, a scrub back returns to the earlier frame, a panel
opened in the middle of a trip shows what an open one shows, and a resize works the frame out again for the new shape.

### 6. The movement is an ease

Position and size ease together on frame time, with a half-life of 320 ms or 1.6 ticks at the present speed, whichever is less, so that at
×30 the camera is not left behind. The speed is the one the game runs at, in the demo too, where the tick length the feed is handed for
the craft's shift is 0 on purpose. A paused game finishes its ease. These cut instead: a newly shown trip, a resize, reduce motion, and a
moment more than 5 ticks from the last one drawn (the rule `FieldReveal` has for a jump).

### 7. The scene scales without being laid out again

Today a window of a new size lays the whole scene out and may rasterise its artwork (`MissionScene.Crop`, `SvgRaster`). During an ease
the scene, the glyphs, the rocks and the marks are scaled as they stand. A sharper raster is taken at most once per ease and never per frame. The zoom
must look smooth: actors and artwork may not slip against each other or step by whole pixels.

### 8. The window may go past the drawing's top and bottom

A square card or a tall console needs more height than the 300 units of the Rift's and the wreck's drawings. In these sites what lies beyond is the nebula, which fills
the view anyway. Sideways it stays inside the drawing where it can, and what it holds comes first: a flier to port of the craft may take
it past the left edge. **A window wider than the drawing keeps its left edge at the drawing's**, unless something it holds stands further left, so
the picture never lurches as it grows past the drawing's width. At the console's default height that is any window over about 309 units.

### 9. The rocks' weights stay readable

A weight is written at 9 pixels at the least while the miners are drawn as miners, where today it scales away with the picture and is then left off. The
rule that leaves out a weight with no clear place stands, and now covers another weight as well, or neighbours would be written over each other at that
height: the heavier rock keeps its number. A bot's cargo bar scales with it.

### 10. A picked bot is marked, not followed

In a replay the camera goes to the bot whose lane was pressed. With everybody in frame it has no need to, and it would break Decision 5. The
picked bot gets four corner brackets in the picture instead, for as long as it is picked, a drone too. Before any press nothing is
marked. The sentence under the lanes is about the same bot as today.

### 11. A card shows the whole trip, a little behind

- **Its frame** is the same rule for the card's square. The band it holds things in is the height its own two strips leave.
- **It is drawn again** when its standing changes, as today, and otherwise once every 1.5 seconds of real time while the trip's clock
  runs. Between those it is still. A card stays calm: it steps, and never plays.
- **Its marks are simple.** Bots are bright dots and drones red ones, with no corner brackets, plumes, lasers, dust, weights or numbers. The craft, the
  ship and the rocks keep their outlines. At 180 pixels a bot would otherwise be about 8 pixels of line art.
- Below 96 pixels it keeps its words only, as today. The corridor's card is unchanged.

## Testing

- The frame rule is integer arithmetic with no engine in it (`Dimenship.Shell`, beside `PointOfInterest`), and what it is asked to hold is
  `Dimenship.ShellModel`'s. Tests cover: everything of Decision 3 is held on arrival; the frame never narrows; over many seeds no flier is out
  of the settled frame below the limit; **a run cut short at a tick gives the same frame up to it** (no look ahead); a scrub back gives
  the earlier frame.
- `SharedRockCameraTests` and the rule it tests (`KeptInView`) go. `PointOfInterest.Hold` and `Follow` stay for the corridor.
- `--trip-stills` learns a site, so a mining trip and a fight can be looked at as pictures, feed and card. The owner looks at those, and at the
  running game, before it is merged.
- Quick tests only. The Slow and Medium suites are parked until PGC London (the owner's word).

## The demo

The change shows in the demo's trips. PGC London is on 18 and 19 January, and the demo has to be rehearsed cleanly by 11 January.
**It is merged only if the rehearsal is clean by then**, or it waits until after. The fallback video and its stills are recorded again with it. The
kept build of 2026-12-31 (`build/kept/2026-12-31-fights`) stays as the fallback. No words of the presenter's change.

## Documents to change with it

`docs/design/mission-monitor.md`, `dimenship/scripts/ui/missions/CLAUDE.md`, a note at the head of the two older specs above where they are replaced,
and a line in the scene sidecars' notes that name `viewHeight` or the window.

## Left to the builder

Names and where the types sit; how the frame per tick is kept so that a frame costs little; how the scene is scaled; whether the Rift's `viewHeight`, which nothing would
read any more, stays in its sidecar (the ship sites' and the corridor's are still read); the look of the brackets; the numbers above within reason, once seen on screen.
