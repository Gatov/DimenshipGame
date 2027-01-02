# A Drawing Comes Up Off the Projector: Design

Date: 2027-01-02
Status: Approved by the owner from a moving mock-up, 2027-01-02. Built the same day. Decisions 1 and 2 amended the same day: quicker, and a wider band of heat.
For: every drawing that used to draw itself: the scene of a trip in the Missions feed, the briefings, and the story's plates, and with them the publisher
demo, PGC London, 18 and 19 January 2027. The owner chooses the build on 11 January.
Replaces: the stroke-by-stroke trace of publisher demo plan 6 (`docs/superpowers/plans/2026-12-12-publisher-demo-6-glass-and-story-art.md`), and the
fade of the rocks over its last 150 ms (`2026-12-14-rift-mining-animation-design.md`, Decision 4).

## Goal

A drawing was traced one line after another, in the order its file lists them, as a pen would. The glass it stands on is lit from below by an emitter, and
nothing in the trace came from there. Since the traces were halved on 2026-12-22 it also had a third of a second, and in that time it was not seen to be
drawn: halfway through the corridor there were four long lines and no corridor.

**Goals:** a drawing that visibly comes from the projector under it; a line that is brighter as it is drawn, and settles; a picture that reads at every
moment of its reveal; one picture of a drawing, half drawn or whole.

**Not goals:** how the glass rises and the words flicker on; the small mission cards, the launch screen and the Robotics drawings, which show whole at once as
before; any drawing; any change to the kernel, the content or a save.

**What would make it a failure although it works:** a demo that feels slower; a flash that pulls the eye from the words; a craft or a bot seen before the light
that draws it; the disguised bot given away by a light that behaves unlike the others.

## Source material

The owner, 2027-01-02: "What if we change how we display current missions and vector graphics, not to draw primitives one by one, but, for example, if some
projection appears from below and makes it draw it from the bottom to the top? The currently drawn line is a little bit brighter, as if it was embedded by
laser." Then, of a mock-up with the corridor, the Rift, the lawyer and the intro, the old reveal beside the new, and its length, cooling and heat to set:
"yes, write the spec and build it with those values".

![Four surfaces, each half drawn and then whole](../../art/scan-reveal.png)

## Approaches

1. **A row of light climbs the finished picture** (picked). What the row has passed is there, hot at the row and cooling under it. One shader does it to the
   picture the game already shows at rest.
2. **Keep the strokes and sort them from the bottom up.** A long upright is drawn whole at once or cut anyway, a level line comes as a dot running along it,
   and the vectors still have to be faded into the picture at the end.
3. **A wipe with no light.** Cheap, and it is a curtain: nothing says a projector draws it.

## Decisions

1. **The scan takes 700 ms, a line cools in 450, and the heat is 50 %** (`ScanReveal`). Under about half a second the climb is not seen as one. At half heat a
   line on the row is the glass's own brightest colour, and more only throws more light round it, so that a long level line, crossed whole in one frame,
   flashes.
2. **A later briefing takes half, 350 ms.** The publisher demo's rule that a later briefing is revealed in about half the first's time stands
   (publisher demo spec, D3), and its test holds it. A plate keeps the whole 700 a drawing, since it is watched and not waited for: the
   intro's four drawings are 1.4 s longer together.
   **Amended the same day, after the owner played it:** "The animation of laser projection is way too slow. It shouldn't be the focus of attention. Maybe we
   can make glow to stay a bit longer, so, about 20-30% of the image is glowing (fading)", and then "speeding up 1.5-2x should do better". So the scan
   takes **400 ms**, 1.75 times as fast, a later briefing **200**, and a plate 400 a drawing. Stills of a half-drawn briefing showed why the glow was
   not seen: the heat fell with the square of the distance under the row and stopped at half, so a line a third of the way down the tail could not be told
   from one at rest, and only the row read as hot. The heat now falls evenly, a line on the row is at **full heat**, and it cools in **160 ms**, which makes
   the tail two fifths of the drawing's height and what is seen to glow about a quarter of it. A long level line does light up as the row crosses it, for
   those 160 ms; Decision 1 feared that at 700.
3. **How far a line has cooled is its distance under the row, and no time is kept for it.** The tail is the share of the height that a scan climbs in 450 of its 700 ms.
   So a scan at half the length has the same picture at the same permille. Once the drawing is whole the row goes on up out of sight until the last line is cold.
4. **A plate or a briefing is scanned over its ink, and a trip's scene over its window.** The lawyer stands in the middle of her canvas, and a scan from its
   foot would begin on empty glass. A scene is seen through a window that may hold a tenth of it, and a scan of the whole would be out of sight for most of
   its time.
5. **Everything on a scene comes up by the same row.** The craft, the bots, the rocks, the drones and the marks used to wait, hidden, for the scene to be
   whole. Now one clip holds them all, and each is there as the light reaches it. What is drawn through the projection shader (the craft and its echo, the miners, the
   evidence bot, the cleaner) is heated with the lines round it; the rocks, the fight and the marks are strokes and colours of their own, and are
   only cut. **The evidence bot has to be heated**: it is disguised as one light of a row, and the one that stayed cold would be the one that is not a
   light. The rocks' weights, the cargo bars and the brackets round a picked bot are readings, and wait for the whole scene as they did. The sky behind a field is no part of the projection and is there from the start.
6. **The light comes from the glass's own emitter.** A faint sheet reaches from the lit bar at the foot of the glass up to the row, and a thin bright line stands
   on the row. Both are as wide as the drawing and no wider, because the intro's four drawings share one frame, each in its own quarter, and a row across all of it scanned three
   places where nothing came. A surface with no emitter, the demo's opaque page or the Missions feed, is lit from straight under what comes up.
7. **Reduce motion shows a trip's scene whole at once.** It used to trace all the same. The demo's glass goes on ignoring the setting, because a presenter shows that
   motion on purpose.
8. **The vectors are gone** (`StrokeTrace`), and with them the crossfade from them into the finished picture. `SvgStrokes` stays: it says what a drawing's ink
   covers, it reads the rocks, and it splits a shift layer. **So does the rule for what a drawing may hold**, though its first reason is gone: a drawing it refuses
   has no ink to measure, and a style, an opacity or a mask of its own would look unlike the rest of the set.
9. **The order of strokes in a file no longer matters**, and the artist's brief says so (`docs/design/art-direction.md`).
10. **The code goes on calling it a trace** where it means how much of a drawing is shown (`LaserArt.Trace`, `TracePermille`, `MissionScene.Traced`). The word is
    in the paces, the rehearsal and a dozen callers, and renaming it would hide this change in its own diff.

## What changes

- `ScanReveal` in `Dimenship.Shell`: where the row is, how long its tail is, whether the light is on, and when a drawing is cold. `GlassPace` and `PlatePace` take
  their length from it.
- `projection.gdshader` cuts what it draws at a row and heats it under the row, both in canvas pixels, so that a turned bot is cut by the same row as the
  wall behind it. At rest it draws what it drew.
- `LaserArt` shows the one picture and draws the light. `MissionScene` clips its stage at the row.
- `TripStills` waits until the scene is cold before its first picture.

## Checks

- Tests: the row at the foot, halfway and at the top; the tail at any length; the cooling after the scan, and that it ends; the ink of a drawing and of an empty one; the
  paces still inside the demo's rule.
- The quick tests of the four suites.
- Stills from the engine, in the middle of a scan and after it: the lawyer's chat, a briefing, a story plate, the corridor with the cleaner and with the
  bot in flight, the Rift and the ship wreck; at 1280x720 and at 1920x1080, where the shell is drawn one and a half times as large.
- The shipped checkpoints load, and the demo is rehearsed to its end.
