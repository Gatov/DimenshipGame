# The projector glass and what is traced on it

Loaded when working under `dimenship/scripts/ui/glass/`. These controls are no one screen's: the start screen, the campaign intro, the
demo's overlay and the launch screen all draw with them, and `MissionScene` traces with `LaserArt`. When and why a screen reveals
itself is in that screen's own notes (`demo/`, `intro/`, `launch/`), and the timings are `GlassMotion`'s and `StrokeTrace`'s, in
`src/Dimenship.Shell/CLAUDE.md`.

- **`ProjectorGlass` is the projection every plate, briefing, launch and start menu stands on.** It draws a
  transparent pane lit from an emitter at its foot (a fill brighter toward the bottom, a cone of light, scanlines, a
  sheen, a glowing edge, a bright top rim) and the emitter housing below the panel's rect, never frosted (the
  projection design's Decision 7: the frost samples the backdrop, and behind this glass is the dimmed shell).
- **`GlassSlab` is the glass as it rises.** It draws the same pane on the trapezoid `GlassMotion.Slab` answers,
  swinging up from the emitter (a drop of 0) onto the panel's rect, with the emitter under the rect throughout; the
  panel is transparent meanwhile, so the glass that rises is the glass that settles. The slab is a drawn stand-in and
  not the panel rendered into a viewport and tilted, because only glass moves until it settles and a Control cannot
  take a perspective transform.
- **`GlassScreen` is a modal screen on that glass, and `CampaignIntro` and `LaunchHoloscreen` are the two.** It owns the
  scrim with its frost, the slab, the panel and its placing, the reveal's clock (`FrameClock.StepMs`), and closing once,
  with `Closed` raised before the screen is freed. A screen gives `Fill`, `Fit`, `Reveal` and `Total`, and keeps its own
  `_Input`: the intro finishes its reveal on any key, and the launch screen lets F5 to F8 pass (`Skips`), swallows Space
  and has a picker for Esc to close first. **The launch screen is drawn and then placed, each frame, and the intro the
  other way about**, so the slab is aimed at the rect the intro has just been given and at the one the launch screen had.
  The demo's overlay is no `GlassScreen`: it outlives its briefings, and asks it for `Scrim`, `Centre` and `Skips`, and
  its `BriefingPanel` for `Light`. The start screen shares only the slab and the drawing.
- **`LaserArt` draws a trace as vectors from `StrokeTrace.At`** (each stroke in the projection colour over a pass
  three times as wide in `ProjectionHalo`, a dot at the head), and at 1000 shows the same rasterised, projected
  texture as every other line art in the shell, crossfading the vectors off it over 150 ms. Keeping the vectors as the
  finished picture was rejected: a second rendering of the art, near but never the projection, would make the lawyer
  look different on the plate and in a briefing. It switches processing off in `_Ready` and not in its constructor,
  because Godot switches it back on at READY for any node overriding `_Process`, and that one stray call cleared the
  trace's vectors halfway through a reveal.
- **A drawing can let a layer go** (`SvgShiftLayer`, `PlateShift`, `PlateShiftRipple`): a `g` with `id="shift"` that
  is a direct child of the root is split off when the art library reads the file, and once the step's sentence is
  whole and `PlateShift.DelayMs` (250) more has passed, the plate hands its `LaserArt` a shift over `ShiftMs` (1200)
  of that step's hold. The settled raster then gives way to two, the rest and the layer, each its own projection
  material and at the whole drawing's fit, and the layer folds edge-on and fades about its largest ring's centre under
  three contracting rings and one ringing out, drawn as vectors as a trace is. It is the craft's station shift told
  for a still, so the vessel leaves the intro the way the player then watches it arrive at every site. `intro_3.svg`'s
  vessel is the only shift layer shipped; the blueprint's frame, construction and callouts stay. A plate finished at a
  press ends with the layer gone (a finished plate's moment is `Done`). Two files named by the beat were rejected:
  five drawings for four sentences would mispair them.
- **The traceable subset is what every shipped line art must stay inside**: elements `svg`, `g`, `path`, `line`,
  `polyline`, `polygon`, `rect` (with `rx`/`ry`), `circle` and `ellipse`; path commands `M L H V C S Q T A Z`,
  absolute and relative; attributes `viewBox` (on the root, `0 0 W H` with positive integers), `transform`
  (`translate`, `rotate`, `scale`, `matrix`), `stroke`, `stroke-width` and `stroke-dasharray`, the last three
  inherited, and `display="none"`. SVG's default stroke is none, so a shape with no `stroke` on it or any ancestor is
  not traced (every shipped file sets `fill="none" stroke="#ffffff"` on its root), and `stroke="none"` skips one.
  **Refused by name**: a `fill` other than `none`; `style`, `stroke-dashoffset` and `pathLength`, which put dashes
  where the finished picture does not; and `opacity`, `stroke-opacity`, `visibility`, `clip-path`, `mask`,
  `marker-start`, `marker-mid`, `marker-end` and `filter`, each of which changes the finished raster and not the
  trace, so the trace would draw one picture and the crossfade pop in another. **Ignored**, because they change
  nothing a stroke shows: `fill="none"`, `stroke-linecap`, `stroke-linejoin`, `width`, `height`, `id`, and any
  attribute not named here. A scene's sidecar `canvas` must equal its SVG's `viewBox` (the stage fits the viewBox, the
  actors fit the sidecar), which `EveryShippedScene_HasASidecarCanvasEqualToItsSvgViewBox` holds. It is enforced in
  two places and not by discipline: `EveryShippedLineArt_TracesWithNoWarnings` traces every SVG under
  `dimenship/assets` except the icons and the mission glyphs (34 files), and
  `EveryBeatsArt_IsShippedLineArtThatTraces` holds every path a beat names to a shipped file that traces with no
  warnings, so a typo or a drawing the tracer refuses fails the build and does not draw an empty frame in front of an
  audience.
- **The mission glyphs are held to their own rule**: a glyph stands on a scene as a rasterised actor and is never
  traced, so the miner's silhouette may fill in white, and
  `EveryGlyph_IsWellFormed_OnTheSquareItsActorStandsIn_AndFilledOnlyInWhite` holds each to well-formed XML, a viewBox
  of its `MissionGlyphs.Side` square and fills of none or white. Art outside the subset that reaches `LaserArt` anyway
  keeps its source and fades in rather than being traced.
- `DemoArtLibrary` reads each file once per process through `FileAccess` (an export packs `res://`), warns once, and a
  missing file is a problem the frame names (`ART UNAVAILABLE`) when every drawing has one, while one failing alone is
  left out of the stack.
