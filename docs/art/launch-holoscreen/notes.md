# LAUNCH holoscreen: mockup notes

> The HTML files named below were never committed. The four pictures beside this file are what is kept: direction C,
> which was built, and its variants. A and B survive only as the descriptions here.

Each HTML file stands alone: the fonts and backdrop are embedded, and the line art is inlined from
`dimenship/assets`. The stage is laid out in the game's 1920x1080 units and drawn at 0.8, the way
the 1536x864 window stretches it, so the type sizes are the ShellPalette sizes exactly. Every
colour is a ShellPalette token. Numbers: Shallow Rift, 4 sorties of 0:40, haul 80 MATTER MIX.
One bot makes the trip 3:30 (210 ticks); two bots make it 2:10 (130 ticks).

## A: Briefing glass (`A-briefing-glass.html`)
- **Idea:** the demo briefing's 16:9 pane, re-used as a form. The mission tabs run across the top.
  The site thumbnail sits in a gridded frame on the left, and the two bay cards and the trip
  estimate sit on the right. The hold and the commands run along the foot.
- **Borrows:** the same glass as the briefing (fill, cone, scanlines, sheen, rim, emitter). Kicker
  and clock, a headline over a rule, and the art in `DrawGrid`'s frame. Scrim strips over the art
  like the Missions feed. CONFIRM LAUNCH in corner brackets.
- The safest option, but the least new: it reads as a briefing with dropdowns.

## B: Mission cards (`B-mission-cards.html`)
- **Idea:** each mission type is a large card in a carousel. MINING shows the Rift with the craft
  in its station ring. INVESTIGATION is a dashed, locked card showing the archive with the reason
  on it. You page through sites inside a card (◂ SHALLOW RIFT ▸). Below the carousel, a craft tray
  holds the bays, and two trip bars compare 1 BOT 3:30 with 2 BOTS 2:10.
- **Borrows:** the glass, the bracket idiom for the selected card, and the dashed outline used for
  unbuilt slots. Has the clearest before-and-after of the bot-count effect.
- The weakness: with one site per type, the carousel is mostly chrome for now.

## C: Flight plan (`C-flight-plan.html`, second state `C2-flight-plan-picker.html`) — recommended
- **Idea:** the launch drawn as a schematic. The craft (`craft.svg`) is the hero. Its two bays are
  callout boxes on leader lines to the hull, as the loadout console's sockets are. A dotted route
  runs out and back to the site, drawn in a hex window. The site's sortie rounds form a segmented
  ring around it: 4 segments for one bot, 2 segments on two lanes (and two miners) for two. A rail
  on the left holds the mission type (INVESTIGATION locked, with its reason in a sentence), the
  site and the stock in the hold. The TRIP readout with its timeline sits along the foot.
- **Borrows:** the projector glass whole, and the glass console's fitting boxes, leader lines and
  picker beside the selected box. Mission-scene art, the miner and craft glyphs, and the
  Missions feed's phase vocabulary (PREP, OUT, WORK, BACK). The second state shows the picker
  open: bot thumbnails with stock counts, the Evidence Bot greyed at 0 IN HOLD, LEAVE EMPTY, and
  the estimate dropping to 2:10 (−1:20) against a ghost of 3:30.
- **Why recommended:** it is the most striking of the three and the only one that *shows* the rule
  the player must learn: more bots means fewer rounds, as a ring that splits and a bar that
  shrinks. It is also built almost entirely from idioms the game already ships. A bay beyond a
  site's limit (bay 2 at the archive) becomes a box drawn dashed and closed on its leader. Craft
  upgrades become more boxes on more hull faces.

## Building C in Godot
Build it as a `Control` over the shell, never a `Window`, so the scrim's `FrostPane` at
`ShellPalette.ScrimFrostModulate` still samples the backdrop. It holds `ShellActions.Suspended`
while up, as `CampaignIntro` does.
- **Glass and motion:** a `PanelContainer` on `ShellTheme.Projector()` drawing
  `ProjectorGlass.Draw` in `_Draw`, as `BriefingPanel` does. It rises on a `GlassSlab` with
  `GlassMotion` at `GlassPace.Later`.
- **Commands:** `ShellTheme.ApplyProjected` for CONFIRM LAUNCH, and `ApplyGlass` with
  `ApplyCommand` for CANCEL.
- **Art:** the craft, bays and leader lines reuse `LoadoutStage`, `FittingBox` and `FittingPicker`.
  Bay port positions go in a craft sidecar read by `FrameArtSerializer`, and collisions are
  reported by `StageGeometry.Problems`.
- **Thumbnails:** bot thumbnails are the frame SVGs through `SvgRaster` and `projection.gdshader`.
  The site window is `MissionScene` drawn as a window with `Traced = false`, as `MissionCard`
  draws one, with art from `MissionArtLibrary`.
- **Model:** the selection, remembered per mission type, belongs in a new ShellModel composer
  parked on `ShellContext`, like `ComposerModel`. Stock comes from `WorldSnapshot.Resources`
  through `VesselStock`. The estimate comes from `SiteWork.Of` and `TripClock.TripLength`;
  both would have to take a bot count.
- **Confirm:** CONFIRM goes through `ShellActions.Execute`. The kernel needs a new command for
  "load these, then launch when aboard" (a `PadCargo.Load` transfer plus a pending launch).

## C4: four bays (`C4-flight-plan-4bays.html`, second state `C4-flight-plan-4bays-limit2.html`)
- **What it shows:** the same flight plan on a craft upgraded to four bays. *Deep Rift* is a
  placeholder for the brief's future site that takes four bots. It borrows the Shallow Rift's art
  and its numbers: 4 sorties of 0:40 and 80 Matter Mix. Bays 1–3 hold Extraction Bots and bay 4 is
  LEAVE EMPTY. Three bots make ceil(4/3) = 2 rounds, so work is 1:20 and the trip is 2:10 (130
  ticks), the same as two bots. The ring splits into three lanes. Lane 1 works both rounds, and
  lanes 2–3 work round 1 only, so R2 reads `2 IDLE`. The screen says plainly that the third bot buys nothing:
  bay 3 is flagged SAVES NO TIME, a chip under the ring reads `4 SORTIES · 2 ROUNDS WITH 2 BOTS OR 3`,
  the readout shows `±0:00 VS 2` with a `= 2 BOTS 2:10` tick on the bar, and the sentence says
  to leave bay 3 empty.
- **The second state** selects the Shallow Rift (limit 2). Bays 3–4 read CLOSED · SITE LIMIT 2: each
  is a dashed box with a lock, its leader stops short of the hull, and its hatch is a crossed
  plate. The hold reads ×3 · 2 IN BAYS · 1 STAYS. The trip is 2:10 (−1:20).
- No C4b. Four callouts fit without crowding once they are compact (232x108, the thumbnail beside
  the name, not above it) and the craft is drawn at 232 rather than 300. The route and the site
  keep the whole right of the stage.

### How it scales
- **1–2 bays (C):** a single column on the port side, with tall callouts (232x172).
- **3–4 bays (C4):** two columns of compact callouts, one row above the craft and one below. Bays
  1–2 stay in the port column, where C puts them, and the upgrade adds a starboard-side column for
  bays 3–4. Bay numbers stay the same across an upgrade, so bay 2 never moves to another hatch.
- **Past 4:** stop adding callouts. A fifth callout would have to stand on the port side, between the rows, and push the craft
  into the route. From 5 bays, switch to a strip of slot cards under the craft, in the C2 picker
  style, with the craft keeping numbered hatch markers only. A 1068-wide stage holds six cards of
  about 170 in one row. The switch is a layout rule on the bay count, not content.

### Where callouts go
- A callout sits on the side its hatch faces: upper-face hatches get the row above, lower-face
  hatches the row below, and its column is the hatch's side of the hull's centreline. The starboard
  face is the cradle and the start of the route, and never carries a callout, so the route is
  always clear.
- A leader leaves the callout's edge nearest the hull, drops 20 units, then runs straight to the
  hatch. Leaders never cross each other or the hull. The hatch marker draws over the hull art.
- A bay beyond the site's limit keeps its place and is drawn closed, never hidden, so changing the
  site changes what is open and never how many bays the craft has.
- The C2 picker opens beside the selected callout, on the side away from the craft.

### Does the craft art need per-bay anchors?
Yes, in a sidecar beside `craft.svg`, as each loadout frame has one that `FrameArtSerializer`
reads. Each entry gives a bay number, its anchor (the hatch centre in the SVG's viewBox units)
and the face it opens on (upper or lower, port or starboard side); that face is what the callout rule reads. The
callout boxes are then placed by the rule rather than authored. `StageGeometry.Problems` still
reports any collision rather than moving anything. `craft.svg` already draws five hatches: two
upper, two lower and one on the port face, plus the starboard cradle. One drawing can therefore serve
2 and 4 bays. The sidecar lists all five hatches in bay order (UL, LL, UR, LR, port), and an
upgrade opens the first N. A hull class with more bays than its drawing has hatches is a new
drawing with its own sidecar, not more anchors bolted onto this one. Nothing in the kernel has
bays today: bots ride as items in the pad's hold. The bay count would be a pad or craft upgrade,
which needs its own design.
