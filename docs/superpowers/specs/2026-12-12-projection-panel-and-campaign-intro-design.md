# Projection Panel and Campaign Intro — Design

Date: 2026-12-12
Status: Part 2 built on the publisher demo's glass (2026-12-13), and **Part 1 superseded** by it.
Read *As built on the demo's glass* below before anything in Part 1. Built: the reduce-motion
setting (Decision 9), the Introduction scenario with `intro` and `basedOn` (Decisions 11, 16), the
start screen's scenarios (Decision 17), and the campaign intro (Decisions 13 to 15), seen running
in Godot 4.7.1 under a virtual display at 1920x1080 and 1280x720. Not built: Part 1's projection
panel, its geometry and its timeline, which master's glass made redundant, and step 7, which waits
for the briefing. The project owner's decisions were taken on 2026-12-12 and are recorded under
*Owner decisions*; the Introduction scenario (Decisions 16 and 17) follows from the second of
them.

## As built on the demo's glass (2026-12-13)

While this design was being built on a branch, the publisher demo landed on master with its own
rising glass (`GlassSlab`, `GlassMotion`, demo spec D3) and its own story plates, which trace line
art as a laser and flicker sentences on (`LaserArt`, `PlateSequence`, D12). It also landed
`docs/Story v0.1.md`, which settles the opening this intro tells and the vessel it shows. Two
rising panels in one shell, with different timings and looks, and an intro contradicting the
settled story, were not worth merging, so the intro was rebuilt on master's parts. What that
changed:

- **Part 1 is not built.** `ProjectionGeometry`, `ProjectionTimeline`, `ProjectionPanel`,
  `ProjectionPlate` and the scrim shader stay unbuilt, and the decisions about them (1 to 8, 10)
  record a design that was overtaken rather than rejected on its merits. The demo's slab is a
  pane tilted back that swings upright off the bottom edge rather than out of an origin strip,
  and there is no fold or emitter; nothing here asks for either badly enough to fork the glass.
- **The intro is a story plate on rising glass** (`CampaignIntro`, `dimenship/scripts/ui/intro/`).
  The shell dims and frosts under the demo's scrim, a `GlassSlab` rises onto the panel's place,
  the heading flickers on, and then the paragraphs play exactly as the demo's intro plate plays
  them: drawing `i` traced, then sentence `i` lit, in turn. BEGIN appears at the end and closes
  it; Esc does too, once it is whole. Any press while it reveals finishes the reveal and is spent
  there, the demo's rule. The timing is `GlassPlateMotion` in `Dimenship.Shell`, which composes
  `GlassMotion` (with no art strip) and `PlateSequence` rather than writing a third timing, so a
  pace tuned for the demo reaches the intro. The first opening uses `GlassPace.First` and the
  Vessel menu's uses `GlassPace.Later`, in place of this design's Full and Short variants.
- **The plate's body is shared.** `PlateFrame` (stacked `LaserArt` drawings and their sentences,
  drawn at one `PlateMoment`) was taken out of the demo's `StoryPlate`, which now draws with it,
  and the intro draws with it too. Its drawings are fitted to the centre view, between 158 and 315
  pixels tall, so the four sentences still fit on the glass at 1280x720.
- **The copy and the drawings are the story's** (Decision 12 superseded). The intro's four
  paragraphs are `docs/Story v0.1.md` section 2's four sentences, and each names the story's
  drawing for it (`intro_1` to `intro_4`, the demo's own `assets/demo/intro_*.svg`).
  `ShellModel.StoryArt.PathOf` is the one rule from a name to a file, and
  `IntroductionStoryTests` holds the scenario and `PublisherDemo`'s intro plate to the same
  sentences and drawings. An intro may now have four paragraphs. The title, *Four minutes*, is this
  panel's, not the story's.
- **The start screen** offers Introduction, Free play, Demo, Settings, Quit. The Demo records a
  new game of the default vessel, so it never opens the campaign intro over its own intro plate.
- **The glass is the sketch's after all** (2026-12-13, after a playtest called the demo's frosted
  strip neither large enough nor glass). `ProjectorGlass` draws Decision 7's transparent glass and
  the sketch's emitter (a housing under the bottom edge with a lit bar, and a cone of light up
  through the pane), plus scanlines, a sheen, a glowing edge and a lit top rim, for both the demo's
  briefing and this intro; the rising `GlassSlab` draws the same pane and swings up from the
  emitter rather than off the window's foot. The briefing takes the sketch's layout, a drawing
  beside its orders, at 16:9 and up to 1100 pixels over the centre view, and its command is
  corner-bracketed as the sketch's INITIATE MISSION is. This intro is 16:9 as well: stacked, its
  four drawings over four sentences made a portrait pane, so the sentences now stand beside the
  drawings in a column of 300 to 440 pixels (Decision 13's measure, as built, superseded). There is still no fold back and no origin strip.
- **Reduce motion** opens the intro whole. The demo's glass does not read it: a presenter shows
  that motion on purpose.

## Goal

Give the shell one way to show a **rare, important message**: a glass panel that rises out of the
console as a blank plate and then has its content projected onto it. The panel is a reusable
component. This design specifies it in general, and then its first use, the **campaign intro**:
the panel a new game of the **Introduction** scenario opens with, which says who the player is,
what the vessel is, and what to do first.

The component is presentation only. It reads content and the snapshot and changes the world
through nothing but `ShellActions`, the way every other surface does. The intro adds one optional
field to the scenario, and a second shipped scenario, the Introduction, carries it. Nothing is
saved.

Why build it now, before missions exist: a briefing panel for missions would present a system that
has no design yet (`docs/reviews/2026-11-09-game-design-review.md`, *Missions and strata: No*).
The campaign intro needs no mission system, answers the review's *No objective of any kind in the
running game* together with the UX briefing, and proves the look on something real. The mission
use comes later and is sketched at the end, so the component is not designed into a corner.

## Source material

- **`docs/Dimenship Projection Panel Sketch.jpg`** — the project owner's sketch, *Dimenship —
  In-game UI design sketches: Intro / Mission glass panel*. A three-frame storyboard shows a glass
  panel on an emitter base at 0° (flat on the surface, a deep trapezoid), 45° (rising) and 90°
  (upright, front-facing). Below it, the deployed panel at 90° over the dimmed SCADA, at about 65%
  of the screen area, titled *MISSION DIRECTIVE // OP_RECOVER_WITNESS_TRACE*, with a contour map of
  terrain, a drone in line art, three numbered objectives, an *AUTONOMOUS DOCTRINE:
  RECONNAISSANCE V2 // READY* box and an *INITIATE MISSION* button in corner brackets. Its notes:
  the panel pivots 90° from flat to the vertical viewing plane; it is a strictly 2D in-game
  element inside the screen with no external housing; a 2D emitter at the bottom edge simulates
  projection light on the glass; the far edge widens from a trapezoid at 0° to 1:1 at 90°; and the
  background SCADA is dimmed to about 25% contrast during interaction and is fully accessible
  after dismissal.
- **The conversation of 2026-12-12** in which the sketch was reviewed. Its conclusions are the
  decisions below: raise a blank plate and project onto it, so no content is ever drawn in
  perspective and no 3D is needed; rise from the place the panel belongs to; spend effort on the
  panel's link to the schematic, not on the hinge; and use it first for the campaign intro.
- **`docs/superpowers/specs/2026-10-19-ux-review-adoption-design.md`**, Part 2 B (the *briefing*:
  a scenario-authored list of steps), E (the overview's attention line) and F (the notice line).
  The intro is designed to sit in front of those, not to replace them. Part 2 B also owns the word
  *briefing* (see Vocabulary).
- **`docs/superpowers/specs/2026-09-14-glass-console-loadout-editor-design.md`** — the projected
  line-art look (`projection.gdshader`, `ShellPalette.Projection`) this panel shares, and its
  asset-budget discipline.
- **`docs/Dimenship Mission Visualization Proposal.md`** §1: *stable systems should look stable;
  movement or warnings should attract attention only when something meaningful changes.* This is
  the rule that licenses the motion here and limits where it may be used.
- **`docs/Game Design v0.9.md`** §1 (the premise the intro's copy comes from) and the quest
  operation readiness example (*Recover Witness Trace*), which the mission use would present.
- CLAUDE.md, *The Godot shell* — binding without restatement: no hard-coded colour, `ShellPalette`
  and `ShellTheme` as the sources of colour, spacing, type and boxes, the three type roles, every
  command through `ShellActions`, and `SettingsOverlay` as the precedent for a modal surface.

## Vocabulary

- **Projection panel** — the component: a plate that rises, is projected onto, and folds away.
  Not *glass panel*, because the shell already has glass panes (`BgGlass`, `FrostPane`) and every
  pane would then be one; not *modal*, because that names a behaviour, not the thing.
- **Plate** — the panel's surface while it is blank: what rises and what folds.
- **Emitter** — the bar the plate is hinged on, which the light comes from.
- **Origin** — the place on screen the panel rises from and folds back into.
- **Clear mark** — a rectangle of the real shell the dimming leaves undimmed, so the panel can
  point at something on the screen behind it.
- **Campaign intro** — the projection panel a new game opens with when its scenario has an
  `intro`. The shipped one is on the Introduction.
- **Introduction** — the shipped scenario that opens with the intro, and later with the briefing
  (Decision 16). **Free play** is the label `default_vessel` takes beside it: the same vessel,
  with no guidance.
- **Briefing is not used here.** The UX adoption design already took it for the scenario-authored
  step list. The intro *shows* the briefing's steps when the briefing exists, and is not itself
  one. The future mission use is called a **mission directive**, the word on the owner's sketch,
  for the same reason.

---

## Part 1 — The component

*Superseded: see* As built on the demo's glass *above. Kept as the record of what was weighed.*

### Decision 1. A blank plate rises; content is projected onto it once it is upright

The sketch shows the panel rising with its content already on it. Drawing a `Control` tree in
perspective needs either a 3D quad behind a `SubViewport` or a projective texture shader, and in
both the text shimmers while foreshortened, input has to be forwarded through a transform, and
the shell's theme has to be handed to a second viewport.

None of that is needed if the plate is **blank** while it moves. A blank plate is a four-point
polygon with a flat fill, a border and an emitter. Moving its corners from a trapezoid to a
rectangle is a plain `Polygon2D` in the main viewport, and nothing on it can shimmer. Once it is
upright, the real content appears on it in place, in 2D, already at its final position and
pixel-exact.

- **Rejected: a 3D quad for the transition, swapped for the `Control` at 90°.** It works and is the
  standard recipe, but it adds the project's first 3D scene and a second viewport to draw a shape
  that has no texture on it.
- **Rejected: the panel's content drawn through a projective shader during the rise.** It is the
  sketch as drawn, and it is the costliest option for the part of the motion the eye spends least
  time on.
- **What this costs:** the content is not seen rising. This is deliberate. The moment that is
  worth the player's attention is the content arriving, not the hinge.

### Decision 2. The perspective is one projection, fitted to the sketch

The sketch's three frames are consistent: at 0° and at 45° the top edge is narrower than the
bottom one, because it is farther away, and the keystone eases off as the plate rises. The plate's
corners come from one rule that reproduces those frames, so every frame between them is
consistent too, rather than being interpolated between three drawings.

**The rule.** The plate is the final rectangle `(X, Y, W, H)`, hinged on its bottom edge and
tilted back by an angle `θ`, from `0°` (lying flat, top edge away from the viewer) to `90°`
(upright, in the screen plane). It is seen by a pinhole camera in front of the screen, at a
distance `D` and an elevation `E` above the hinge. A point on the top edge sits `H·sin θ` above
the hinge and `H·cos θ` behind the screen plane, so its scale is `s = D / (D + H·cos θ)` and its
height on screen above the hinge is `E + (H·sin θ − E)·s`. The top edge is centred and `W·s`
wide. The bottom edge never moves.

**Fitted to the sketch.** Measured off the sketch, relative to each frame's own bottom width and
the upright panel's proportions, the flat frame is about 37% of the upright height with a top edge
about 74% of the bottom, and the 45° frame about 85% and 85%. **`D = 3·H` and `E = 1.5·H`** come
close to both:

| θ | 0° | 15° | 30° | 45° | 60° | 75° | 90° |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| height / H | 0.38 | 0.56 | 0.72 | 0.86 | 0.96 | 1.01 | 1.00 |
| top width / W | 0.75 | 0.76 | 0.78 | 0.81 | 0.86 | 0.92 | 1.00 |
| the sketch | 0.37, 0.74 | | | 0.85, 0.85 | | | 1, 1 |

- **The camera is above the upright plate's top edge** (`E > H`), which is what the sketch's
  steep 0° frame implies: the viewer looks down on the console. A consequence is real and is kept:
  just before upright, a plate still leaning back slightly reads about 1% taller than it ends,
  and settles. A camera at or below the top edge would make the height strictly increasing, but
  it cannot give the sketch's flat frame without a much sharper keystone than the sketch draws.
- The rule lives in `Dimenship.Shell` as `ProjectionGeometry.Corners(rect, tiltPermille)`,
  engine-free and tested, like `StageGeometry` and `GraphCamera`. The tests are the invariants
  that the eye catches when broken: at full tilt the corners equal the rectangle exactly; the
  bottom edge is fixed at every tilt; the top width never decreases as tilt increases; the top
  edge is never wider than the bottom one; and the height never exceeds its final value by more
  than 2%.
- The angle is eased (ease-out cubic), with **no overshoot** in the angle itself. A plate that
  bounces past upright is a toy, and the shell is a console.

### Decision 3. The panel rises from where it belongs, and folds back there

A plate rising from a generic emitter at the bottom of the screen says nothing about where the
message came from, and once dismissed it is gone with no hint of how to find it again.

- Every projection panel is opened with an **origin**: a rectangle on screen, given by the caller.
  A mission directive's would be its Mission Dock's card; the campaign intro's is in Part 2.
- **Lift**: the flat plate (`θ = 0`) grows from the origin's rectangle to its final footprint. Its
  four corners are interpolated from the origin's corners to `Corners(final, 0)`.
- **Rise**: the plate tilts from `0°` to `90°` in place.
- **Fold** on dismissal is the reverse, faster, back into the origin. The player sees where the
  panel went, which is where they will find it again.
- An origin that is off screen or empty (the view it belongs to is not mounted) falls back to the
  bottom centre of the centre zone. The panel never waits for a view to mount before opening.

### Decision 4. The reveal: emitter, sweep, then text

Once the plate is upright:

1. **Emitter flash.** The emitter's line brightens and settles. It is the one moment of emphasis.
2. **Sweep.** The content is revealed from the bottom edge upward, as if the light reaches up the
   glass. This is a clip: the content sits in a container at its final position from the first
   frame, and the container's visible height grows from the bottom. Line art inside it draws
   through `projection.gdshader`, as the loadout frames do.
3. **Text.** Text fades in last, over the end of the sweep. The buttons accept input only once
   the text is fully in, so nothing can be pressed half-seen.

**Rejected: a flicker, glitch or scanline-noise effect on arrival.** It reads as a fault, and in a
SCADA shell a fault look must mean a fault.

### Decision 5. The timing is short, skippable, and shorter after the first time

The timeline is a pure function in `Dimenship.Shell`, `ProjectionTimeline`, from milliseconds
since opening to the state of each part (lift and rise progress, emitter, sweep height, text
alpha, input enabled). It is tested like the geometry: every part but the emitter's flash is
monotone, skipping reaches exactly the final state, and the final state is the same whichever
variant was played.

| Variant | When | Lift | Rise | Emitter | Sweep | Text | Ready |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | ---: |
| **Full** | the first opening of a given panel | 0–180 | 180–540 | 540–600 | 600–860 | 780–940 | 940 ms |
| **Short** | re-opening a panel already seen this session | — | — | 0–60 | 0–200 | 140–260 | 260 ms |
| **Reduced** | the *reduce motion* setting (Decision 9) | — | — | — | — | 0–120 | 120 ms |
| **Fold** | dismissal | rise reversed 0–200, lift reversed 200–320 | | | | content off at 0 | 320 ms |
| **Reduced fold** | dismissal under reduce motion | — | — | — | — | content off at 0, plate fades | 120 ms |

- Under one second for the full variant. It plays once per campaign for the intro, so the length
  is paid once. Anything shown more often uses the short variant.
- **Any press skips to Ready**: a click, Enter, Space or Esc during the animation completes it.
  It does *not* dismiss. A player clicking to hurry the panel along must not close it unread.
- The scrim fades in over the lift and out over the fold.

### Decision 6. It dims the shell and blocks it, like the settings menu

The projection panel is a modal `Control` laid over the shell, on `SettingsOverlay`'s pattern and
for the same reasons:

- It is a `Control` in the main viewport, never a `Window`.
- `MouseFilter.Stop`, so a click that misses the panel never selects a card the player cannot see
  properly.
- `ShellActions.Suspended` is set while it is up and cleared when it closes. Esc is handled in
  `_Input` and marked handled, so it never also releases focus.
- It carries the shell's theme.

Two things differ:

- **The scrim is deeper**: a new `ShellPalette.BgScrimDeep`, `BgBase` at about 75% alpha, which
  leaves the shell at about the sketch's 25% contrast. `BgScrim` (65%) stays the settings menu's.
  The settings menu is an aside; a projection panel is the thing to read now. As an alias, it is
  declared below `BgBase`.
- **Opening one pauses the simulation**, through a new explicit `SimulationDriver.Pause()` (the
  same "ask for paused, not toggle" rule as `PauseForCompletion`). Closing does **not** resume.
  A panel worth stopping the screen for is worth stopping time for, and resuming on close would
  start the clock the moment the player stops reading. A new campaign opens paused already, so for
  the intro this changes nothing.
- **Fold releases input at its start**, not its end. The scrim stops catching the mouse as soon as
  the fold begins, so a player who dismissed the panel is not held for a third of a second.

### Decision 7. The plate is transparent glass, not frosted glass

The shell's panes frost through `frosted_glass.gdshader`, which samples the **backdrop texture**,
not the screen, on the stated basis that the backdrop is the only thing behind a pane. That is not
true here: behind the plate is the dimmed shell. Frosting it would show the nebula through a panel
that sits over the schematic.

The plate is therefore a plain translucent fill, `BgGlassDeep`, through which the dimmed
schematic shows faintly. That is what the sketch draws, and it is what a projection on glass would
look like.

- **Rejected: a screen-texture blur.** It needs a `BackBufferCopy` and screen-texture mipmaps,
  which the frost shader's own notes say the Mobile renderer does not guarantee.
- The plate's border is `Projection` at reduced alpha, and its top edge carries a thin highlight
  in `Projection`, so the plate reads as a lit edge rather than a box.
- **The emitter** is a short bar in `BgPanel` under the hinge, with a line in `Projection`. Its
  light cone is a vertex-coloured polygon from a new `ShellPalette.ProjectionCone` (`Projection`
  at low alpha, declared below it) to transparent. No image asset is needed.
- The sketch's corner-bracketed button is ordinary decoration and may be added to `ShellTheme` as
  a named button style if wanted. It is not required.

### Decision 8. Clear marks point at the real shell

The value of the panel is that it can talk about the schematic behind it. A projection panel may
be given **clear marks**: up to eight screen rectangles that the scrim leaves undimmed, each with
a thin outline.

- The scrim is a `ColorRect` with a small shader (`assets/projection_scrim.gdshader`) that takes
  the rectangles as a uniform array and leaves them clear, with a soft edge. Colour arrives from
  the palette as a uniform, like the other shaders.
- The outline is `ShellPalette.Highlight`, `Accent` at reduced alpha. This is the same colour the
  UX adoption design's plan highlight (Part 2 C) needs, distinct from selection. Whichever of the
  two is built first declares it; the other uses it.
- The caller provides the rectangles as a function, read when the panel opens and again on a
  window resize. Nothing else can move them, because the panel blocks the input that would pan or
  zoom the graph.
- A mark is never a hole for input. It is for looking, and the panel stays modal.

### Decision 9. A reduce-motion setting, the Gameplay tab's first real entry

Motion that cannot be turned off is an accessibility failure, and this is the first decorative
motion in the shell (the belt pips' glide is information, not decoration, and is out of scope).

- `SettingsState` gains `ReduceMotion` (a `bool`) in `GraphicsSettings`. Its DTO field is nullable
  and reported when missing, as every settings field is. The default is `false`.
- It appears on the **Graphics** tab, not Gameplay, because it is about how things are drawn. The
  Gameplay tab stays a stub.
- When it is on, every projection panel plays the *Reduced* variant. *As built*, the campaign
  intro opens whole; the demo's glass does not read it.

### Decision 10. Where the code goes

| Piece | Where | Tested |
| :--- | :--- | :--- |
| `ProjectionGeometry` (corners at a tilt, lift interpolation) | `src/Dimenship.Shell/` | yes, Shell suite |
| `ProjectionTimeline` (variants, skip, part states at a time) | `src/Dimenship.Shell/` | yes, Shell suite |
| `ReduceMotion` in `SettingsState` and `SettingsSerializer` | `src/Dimenship.Shell/` | yes, Shell suite |
| `ProjectionPanel` (the overlay: scrim, plate, emitter, content host, input) | `dimenship/scripts/ui/projection/` | by eye |
| `ProjectionPlate` (a `Node2D` drawing the plate and emitter from the geometry) | `dimenship/scripts/ui/projection/` | by eye |
| `projection_scrim.gdshader` | `dimenship/assets/` | by eye |
| `BgScrimDeep`, `ProjectionCone`, `Highlight` | `ShellPalette` | — |

`ProjectionPanel.Open(host, content, origin, marks, variant)` mirrors `SettingsOverlay.Open`. The
caller builds the content as an ordinary `Control` with `ShellTheme`'s styles, and receives
`Closed` when the fold finishes. The panel knows nothing about campaigns or missions.

---

## Part 2 — The campaign intro

### Decision 11. The intro copy is content, on the scenario

Who the player is and what the vessel is belong to a campaign, and the vessel is content. So the
copy goes in the scenario JSON, parsed and linked like everything else, not into C#.

```json
"intro": {
  "kicker": "REFUGE STRATUM",
  "title": "You cannot go back. The vessel can.",
  "body": [
    { "text": "…", "art": "intro_1" },
    { "text": "…", "art": "intro_2" }
  ]
}
```

- `Scenario` gains an optional `Intro` (a `ScenarioIntro` record: `Kicker`, `Title`, `Body`).
  A scenario without one opens with no intro.
- *As built*, each paragraph is an `IntroParagraph`: its `text` and optionally the `art` drawn
  for it. `art` is a name in the id pattern, never a path, and the loader refuses a path with a
  sentence saying so. The shell turns it into a file through `StoryArt.PathOf`.
- **Lengths are content rules, checked by the loader with collected errors**: kicker at most 48
  characters, title at most 72, body one to four paragraphs (three in the first draft; four since
  the story's intro is four) of at most 280 characters each, none
  empty, no markup. The panel is a fixed size, and copy that does not fit must fail at load with
  the field named, not clip on screen.
- The kernel never reads it. The scenario is retained in content and never reaches a save, so an
  edited intro reaches every campaign, including ones in progress. This is the scenario tier's
  rule working as intended, not an exception to it.
- Loader tests break one thing each, on the `ContentTree` pattern. The fidelity test reads the
  shipped intro.
- Only the Introduction carries one (Decision 16). `default_vessel.json` does not.

### Decision 12. What the intro says

*Superseded* by `docs/Story v0.1.md`, which settled the opening after this was approved; the
intro now tells that document's four sentences (see *As built on the demo's glass*). Kept as the
record.

From the GDD's premise and the vessel as it actually ships. Approved by the owner on 2026-12-12.

> **REFUGE STRATUM**
>
> **You cannot go back. The vessel can.**
>
> You stand accused of a murder you did not commit: the physical evidence fabricated, the records
> altered, and the judgement processed by machine. You cannot act in person. Everything you do
> from here, the vessel does for you.
>
> It wakes thin: one extractor, one reactor, one factory, and a hold of Matter Mix. Before it can
> send anything into the strata, it has to make what it needs.
>
> Time is stopped. Look around, and start it when you are ready.

- The second paragraph is true of `default_vessel.json`, which the Introduction is based on
  (Extractor, Reactor Alpha, Factory Alpha, and the stock that stands in for missions). The copy
  and the vessel are now in two files, so a test holds the claim:
  `TheIntroductionsCopy_DescribesTheVesselItIsBasedOn` checks that the base opens with exactly
  three built facilities, one each of the `hydrogen_extractor`, `matter_reactor` and `factory`
  archetypes. A change to the opening build fails it
  by name, and whoever makes that change rewrites the paragraph.
- It promises nothing that does not exist. It does not say the vessel *will* send missions, only
  what it must do first.
- The last line teaches the one control a new player needs first, since a new campaign opens
  paused (UX-03).

### Decision 13. Layout

*As built on the demo's glass*: the briefing's glass and stylebox, centred on the centre view,
holding the kicker (`Caption`), the title (`Heading`), a divider, the plate (drawings above,
sentences centred beneath at the story plate's 560-pixel measure), and a footer with a `Note`
saying the Vessel menu shows it again and BEGIN. The intro has art after all, because the story
drew it. What follows is the first draft.

The intro is mostly text, so it is narrower than the sketch's 65% of the screen. That size suits
a panel with an illustration, not three paragraphs, whose lines would become too long to read.

- The width is a `ShellPalette` constant sized for a comfortable line of prose at the body size,
  clamped to 80% of the window (which is the sketch's 65% of the area). The height is the
  content's.
- From top to bottom:
  - the kicker (`Tag`);
  - the title (`Heading`);
  - a divider;
  - the body, in `ShellTheme.Prose`;
  - while the briefing exists (Decision 15), a `FIRST STEPS` caption and the briefing's steps,
    numbered, each a title (`Strong`) with its sentence of why (`Note`) — the sketch's numbered
    list;
  - a footer with a single primary button, right-aligned.
- **No illustration in this version.** The intro has no art to show, and inventing a piece would
  break the one-image-per-thing budget for decoration. The schematic behind it, through the clear
  mark, is its picture. The component still supports an illustration region for the mission
  directive, which has one.

### Decision 14. When it opens, and how to see it again

- **It opens when the shell starts a new game of a scenario that has an intro.** The start screen
  records the scenario the player chose in a process-lifetime `ShellLaunch` value before it
  changes scene (Decision 17), and `SimulationDriver` starts from `ShellContent.NewGame(scenario)`
  instead of always from the default vessel. When load reaches the shell, `ShellLaunch` records a
  load instead, and a load never opens the intro.
- It opens over the base graph. If the restored layout's centre view is another view, the shell
  shows the overview first through `FocusRequested`, so the clear mark has a card to point at.
- It plays the **Full** variant.
- It can be reopened from the Vessel menu (*Introduction*), with the **Short** variant. The entry
  is there only while the running scenario, read through `WorldState.ScenarioId`, has an intro.
  Nothing records that it was seen: whether to show it is decided by *new game or not*, which is
  not state.
- **Origin:** the overview's attention line (UX adoption E) once that exists, since that is where
  the briefing then lives and where the player will look for it again. Until then, the bottom
  centre of the centre zone, which is the sketch's emitter position.

### Decision 15. With and without the briefing

The intro is buildable before the UX adoption design's briefing, and better after it.

- **Before the briefing:** the intro shows the premise only. Its button is **BEGIN**, which folds
  the panel. There are no clear marks.
- **After the briefing:** the intro also lists the steps. Its button is **BEGIN: {first step's
  action}**, for example *BEGIN: SELECT FACTORY BETA*, which folds the panel and then performs the
  first step's action through `ShellActions`, as the attention line's button would. The first
  step's target facility gets a clear mark, so the player sees the card they are being sent to
  before the panel goes. Esc closes without acting.
- The intro never shows which steps are done. That is the attention line's job, and a panel that
  opens once per campaign would only ever show none done.

### Decision 16. The Introduction is its own scenario, based on the shipped vessel

*Superseded 2026-12-14* by `2026-12-14-start-screen-design.md`, Decision 1: the Introduction was
removed, because the briefing it waited for was never built and Campaign tells the same opening.

The intro and the briefing belong to a guided start, not to every game. A player who has done it
once chooses Free play, and a player who wants it again chooses the Introduction. So they live on
a scenario of their own, which also answers the UX adoption design's open question about where
the briefing lives.

- **`scenarios/introduction.json`**, id `introduction`, label `Introduction`, listed **first** in
  the manifest.
- **It names its vessel instead of copying it**: `"basedOn": "default_vessel"`. A scenario with
  `basedOn` carries only `id`, `label`, `notes`, `basedOn` and `intro` (and `briefing` when that
  exists). Every other scenario field beside `basedOn` is a content error naming the field.
- **One level only.** The base must exist and must not itself have a `basedOn`, so there are no
  chains and no cycles to detect. Errors are collected, like every other link error.
- **The linker resolves it completely.** The result is an ordinary `Scenario` record with the
  base's vessel and its own `Id`, `Label` and `Intro`. Nothing downstream, the seeder, the engine,
  the save or the replay harness, knows it was based on anything. A game of the Introduction saves
  `scenarioId: "introduction"` and loads through the same lookup as any other scenario.
- **Rejected: copying `default_vessel.json`.** It is 392 lines, and two copies of one vessel drift:
  a layout edit reaches one and not the other, and the symptom is an introduction that teaches a
  vessel the player then does not get. It is the same reason a recycle schematic is never authored
  beside its build schematic.
- **Rejected: the intro on `default_vessel` with a skip preference.** It would put the briefing's
  steps into every game, and the owner chose a separate start.
- **If the Introduction should later become a smaller teaching vessel,** its author replaces
  `basedOn` with a full vessel. Nothing else changes.
- Test support (`Shipped`, `DefaultVessel`, the ShellModel `Vessel`) already selects
  `default_vessel` by id, so a second scenario breaks none of it. The replay scripts name their
  scenario and are unaffected.

### Decision 17. The start screen offers the scenarios

*Superseded 2026-12-14*: the start screen now reads Campaign, Free play, Settings, Quit
(`2026-12-14-start-screen-design.md`).

- **PLAY is replaced by one button per scenario**, in manifest order, captioned by the scenario's
  label: **Introduction**, then **Free play**. The first takes focus, so a new player pressing
  Enter lands in the Introduction. *As built*, the captions keep the label's case, because every
  other button on the screen is in title case, and the demo's **Demo** follows the scenarios.
- **`default_vessel`'s label changes from "Dimenship" to "Free play".** The label is read nowhere
  in code today, and a save stores the scenario's id, not its label, so this renames nothing a
  save depends on.
- SETTINGS and QUIT are unchanged.
- **Rejected: a separate scenario-selection screen.** Two entries do not need a screen of their
  own, and a third step between the title and the game is a step every player pays for.

---

## The mission directive, later

Not part of this design's build. Recorded so the component's shape is checked against it.

- **Origin:** the Mission Dock card the operation launches from.
- **Clear marks:** the facilities and lines named by the operation's readiness blockers (the GDD's
  *Stabilization Array insufficient; Evidence Transport Line at 95% load*). This is the GDD's open
  question about whether quest readiness projects onto the schematic, answered by the component.
- **Illustration:** one image per operation or per stratum, through `projection.gdshader`. A
  robot is drawn with its loadout template's existing frame art, so robots cost no new art.
- **Launch** is armed and confirmed with two presses (`ConfirmGate`), as BUILD is, and while the
  operation is blocked it is disabled, with the refusal worded by `Labels.Refusal`.
- **On-screen vocabulary,** fixing the sketch: *PROGRAM*, not *AUTONOMOUS DOCTRINE*, because the
  shell's word is Program; and the operation's display name, not its id
  (`OP_RECOVER_WITNESS_TRACE`), so a rename in content reaches the screen.
- It is the *prepare → launch* step only. The *observe* step is the docked, watch-only Mission
  Monitor of the visualization proposal, which is not modal.

## Departures from the sketch

| The sketch | This design | Why |
| :--- | :--- | :--- |
| The panel rises with its content on it | A blank plate rises; content is projected once upright | No 3D, no text in perspective (Decision 1) |
| Three keyframes | One projection rule fitted to them | Every frame between them is consistent (Decision 2) |
| A generic emitter at the bottom centre | As built: an emitter at the glass's foot, which the pane swings up from; no origin strip and no fold | Decision 3's origin was not built; the emitter was, once a playtest asked for glass that looks like the sketch |
| Frosted glass | Transparent glass | The frost samples the backdrop, not the shell behind (Decision 7) |
| About 65% of the screen | 16:9 glass up to 1100 pixels, centred on the centre view | The sketch's shape; the sentences beside the drawings keep a reading measure |
| *Autonomous doctrine*, an id as the title | *Program*, the display name | The shell's vocabulary and content renames (mission directive) |

## Not built, and not designed here

- The mission directive and everything it presents: missions, readiness, strata art.
- Sound. An emitter hum would be the first thing played into the `SFX` bus, which has no source
  yet. It is worth doing with the first SFX, not as part of this.
- A *don't show again* preference for the intro. Free play is the way not to see it, and one
  press skips it.
- Animated motion anywhere else in the shell. Decision 9's setting is written to cover future
  decorative motion; nothing else is changed to use it now.

## Owner decisions

Taken on 2026-12-12.

1. **The copy** (Decision 12): approved as drafted.
2. **Where the intro lives**: in a separate introductory scenario, not in `default_vessel.json`.
   Decisions 16 and 17 design it. The briefing goes there too, which closes the same question in
   the UX adoption design.
3. **Reduce motion on the Graphics tab** (Decision 9): to be tried there.
4. **Build order**: the intro before the briefing, premise first and the steps added when the
   briefing ships.

## Build order

*As built on the demo's glass*, steps 1 and 3 are not built (Part 1 is superseded) and step 6 is
the glass plate described at the top. The record of the first order follows.

1. `ProjectionGeometry` and `ProjectionTimeline` with their Shell tests.
2. `ReduceMotion` in settings, with serializer tests, and its row on the Graphics tab.
3. `ProjectionPanel`, `ProjectionPlate`, the scrim shader and the palette entries, checked by eye
   with a placeholder content.
4. `ScenarioIntro` and `basedOn` in the loader, with loader tests; `introduction.json` with the
   shipped copy, its manifest entry, the Free play label, and the copy guard test.
5. The start screen's scenario buttons, `ShellLaunch` and `ShellContent.NewGame(scenario)`.
6. The campaign intro: opening on a new game of the Introduction, the Vessel menu entry, BEGIN.
7. When the briefing ships: the steps, BEGIN's action and the clear mark.

Steps 2 and 4 are covered by the test suites. Steps 5 and 6 are verified by running the game,
and should not be reported as checked without that. The cloud container can run it: the Godot
4.7.1 mono build from its GitHub release runs under Xvfb with `--rendering-driver opengl3`, after
`dotnet build dimenship/Dimenship.csproj` and one `--headless --import`.
