# The projector glass and what comes up on it

Loaded when working under `dimenship/scripts/ui/glass/`. These controls are no one screen's: the start screen, the campaign intro, the
demo's overlay and the launch screen all draw with them, and `MissionScene` brings its scene up with `LaserArt`. When and why a screen reveals
itself is in that screen's own notes (`demo/`, `intro/`, `launch/`), and the timings are `GlassMotion`'s and `ScanReveal`'s, in
`src/Dimenship.Shell/CLAUDE.md`.

- **`ProjectorGlass` is the projection every plate, briefing, launch and start menu stands on.** It draws a
  transparent pane lit from an emitter at its foot (a fill brighter toward the bottom, a cone of light, scanlines, a
  sheen, a glowing edge, a bright top rim) and the emitter housing below the panel's rect, never frosted (the
  projection design's Decision 7: the frost samples the backdrop, and behind this glass is the dimmed shell).
- **`GlassSlab` is the glass as it rises.** It draws the same pane on the trapezoid `GlassMotion.Slab` answers,
  swinging up from the emitter onto the panel's rect, with the emitter under the rect throughout; the
  panel is transparent meanwhile, so the glass that rises is the glass that settles. The slab is a drawn stand-in and
  not the panel rendered into a viewport and tilted, because only glass moves until it settles and a Control cannot
  take a perspective transform.
- **`GlassScreen` is a modal screen on that glass, and `CampaignIntro` and `LaunchHoloscreen` are the two.** It owns the
  scrim with its frost, the slab, the panel and its placing, the reveal's clock (`FrameClock.StepMs`), and closing once,
  with `Closed` raised before the screen is freed. A screen gives `Fill`, `Fit`, `Reveal` and `Total`, and keeps its own
  `_Input`: the intro finishes its reveal on any key, and the launch screen lets F5 to F8 pass (`Skips`), swallows Space
  and has a picker for Esc to close first. **The launch screen is drawn and then placed, each frame, and the intro the
  other way about**, so the slab is aimed at the rect the intro has just been given and at the one the launch screen had.
  The demo's overlay is no `GlassScreen`: it outlives its briefings, and asks it for `Scrim`, `Room`, `Centre` and `Skips`, and
  its `BriefingPanel` for `Mission` and `Light`. The start screen shares only the slab and the drawing.
- **Every mission is on the same glass** (the owner, 2027-01-02): a directive's briefing, a launch and a simulation's setup take their size
  from `GlassScreen.Mission` (`MissionGlass` in `Dimenship.Shell`, 1280 by 800) and are centred over the same frame, and **content is fitted to
  the glass, never the glass to its content**. A panel grows to its minimum whatever it is told, so what may run long needs somewhere to give:
  a briefing's orders scroll, and the launch's hangar list shortens. A new row on either is checked with the longest mission. The intro and the lawyer's plate are
  stories and keep their own 16:9.
- **`LaserArt` brings a drawing up by a scan** (`ScanReveal`; `docs/superpowers/specs/2027-01-02-scan-reveal-design.md`). It has one
  rendering, the rasterised, projected texture of every other line art in the shell, and `projection.gdshader` cuts that at the row
  (`scan_row`) and heats it under it (`scan_heat`, `scan_tail`), in **canvas** pixels, so that a turned glyph is cut by the row its
  scene is. `ProjectionGlow.Scan` is the one way to set them, and null puts them away. The scan runs over the
  drawing's ink, or over `View` where a viewer shows a part of it. `_Draw` adds the light: a sheet from `Foot`, the emitter's lit bar
  (`ProjectorGlass.Foot`), or from straight under the drawing where no glass is, and the row with its glow under it and never over.
  Both are as wide as the ink, since the intro's four drawings share a frame. **After 1000 it cools by itself**, on its own sum of `FrameClock.StepMs`;
  a jump from nothing to 1000 is shown cold, which is how a finished plate and a card come. It switches processing off in
  `_Ready` and not in its constructor, because Godot switches it back on at READY for any node overriding `_Process`.
- **A drawing can let a layer go** (`SvgShiftLayer`, `PlateShift`, `PlateShiftRipple`): a `g` with `id="shift"` that
  is a direct child of the root is split off when the art library reads the file, and once the step's sentence is
  whole and `PlateShift.DelayMs` (250) more has passed, the plate hands its `LaserArt` a shift over `ShiftMs` (1200)
  of that step's hold. The settled raster then gives way to two, the rest and the layer, each its own projection
  material and at the whole drawing's fit, and the layer folds edge-on and fades about its largest ring's centre under
  three contracting rings and one ringing out, stroked as vectors (`LaserArt.GlowArc`). It is the craft's station shift told
  for a still, so the vessel leaves the intro the way the player then watches it arrive at every site. `intro_3.svg`'s
  vessel is the only shift layer shipped; the blueprint's frame, construction and callouts stay. A plate finished at a
  press ends with the layer gone (a finished plate's moment is `Done`). Two files named by the beat were rejected:
  five drawings for four sentences would mispair them.
- **The traceable subset is what every shipped line art must stay inside**: elements `svg`, `g`, `path`, `line`,
  `polyline`, `polygon`, `rect` (with `rx`/`ry`), `circle` and `ellipse`; path commands `M L H V C S Q T A Z`,
  absolute and relative; attributes `viewBox` (on the root, `0 0 W H` with positive integers), `transform`
  (`translate`, `rotate`, `scale`, `matrix`), `stroke`, `stroke-width` and `stroke-dasharray`, the last three
  inherited, and `display="none"`. SVG's default stroke is none, so a shape with no `stroke` on it or any ancestor is
  not read (every shipped file sets `fill="none" stroke="#ffffff"` on its root), and `stroke="none"` skips one.
  **Refused by name**: a `fill` other than `none`; `style`, `stroke-dashoffset` and `pathLength`, which put dashes
  where the finished picture does not; and `opacity`, `stroke-opacity`, `visibility`, `clip-path`, `mask`,
  `marker-start`, `marker-mid`, `marker-end` and `filter`, each of which changes the finished raster and not the
  strokes, so the ink a scan runs over, a rock or a shift layer would be of another picture than the one shown. **Ignored**, because they change
  nothing a stroke shows: `fill="none"`, `stroke-linecap`, `stroke-linejoin`, `width`, `height`, `id`, and any
  attribute not named here. A scene's sidecar `canvas` must equal its SVG's `viewBox` (the stage fits the viewBox, the
  actors fit the sidecar), which `EveryShippedScene_HasASidecarCanvasEqualToItsSvgViewBox` holds. It is enforced in
  two places and not by discipline: `EveryShippedLineArt_TracesWithNoWarnings` traces every SVG under
  `dimenship/assets` except the icons and the mission glyphs (34 files), and
  `EveryBeatsArt_IsShippedLineArtThatTraces` holds every path a beat names to a shipped file that traces with no
  warnings, so a typo or a drawing the reader refuses fails the build and does not draw an empty frame in front of an
  audience.
- **The mission glyphs are held to their own rule**: a glyph stands on a scene as a rasterised actor and is never
  read as strokes, so the miner's silhouette may fill in white, and
  `EveryGlyph_IsWellFormed_OnTheSquareItsActorStandsIn_AndFilledOnlyInWhite` holds each to well-formed XML, a viewBox
  of its `MissionGlyphs.Side` square and fills of none or white. Art outside the subset that reaches `LaserArt` anyway
  keeps its source and is scanned over its whole canvas.
- `DemoArtLibrary` reads each file once per process through `FileAccess` (an export packs `res://`), warns once, and a
  missing file is a problem the frame names (`ART UNAVAILABLE`) when every drawing has one, while one failing alone is
  left out of the stack.
