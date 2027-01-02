# Dimenship art direction: a brief for the designer

2026-12-14

## About this brief

Dimenship's look is one decision applied everywhere: **glowing line art on dark glass, as if a control room projected it with a laser.** This brief tells you the world the art lives in, the style we chose and why, the rules an asset must obey to work in the game, and where we most want your help.

The art in the build today is placeholder. Most of it was written directly as SVG code, much of it AI-drafted, to prove the style works on screen. The style is settled; the drawings are not. Your job is to keep the first and raise the second.

Read the setting, the look and the three surfaces for the intent. Read the technical rules before you deliver a file, because the game refuses some SVG features outright.

## The setting

The player is a researcher framed for a murder he did not commit, hiding aboard his own dimensional vessel, the Dimenship. He cannot go home and cannot act in person. He works by building robots, programming them, sending them into parallel worlds called **strata**, and reading what they bring back.

**The opening.** Dozens of rival companies are racing to build a working dimensional vessel; he is still building his. A rival's engineer, once his friend, is found dead, and every record says he did it. His ship's AI warns him that enforcement arrives in four minutes. He **shifts**: the world folds around the ring, and he is in the void of a distant stratum where a day at home lasts a month.

**The vessel.** A ring: a plated outer ring with light slots around its inner band, spokes to a hub, a core unit to one side and a prow to the other, the core burning at the centre. It never flies and never lands. It shifts into a stratum's void and stays there; whatever reaches a surface is a machine it sends.

**The cast so far.**

- **The player.** Seen only at the console in the intro. A figure, not a portrait.
- **The ship's AI.** A voice and a screen, never a face.
- **Mara Quell, his lawyer.** She sends requests across the strata and judges the evidence. Drawn today as a figure, because her face is still the owner's to decide.
- **The machines.** Surveyor and Hauler robot frames, the small Rift miner, the craft that carries them, an evidence bot (a Surveyor that camouflage makes pass for a ceiling light), a cleaner (a witness).

**The places so far.** The vessel's control room; the native world at night (lab, hangar dome, enforcement drones); the void; the Shallow Rift, an asteroid belt the miners work; and a stratum one day behind home, where a bot rewatches the night of the murder from a corridor.

**The tone.** A quiet, procedural thriller. The player is an engineer under pressure, not a soldier. The game should feel like a night shift in a control room: calm instruments, sudden alarms, evidence assembled piece by piece. The game's own positioning: *an engineering control-room strategy game framed as a multidimensional murder investigation.*

## The look

Everything the player sees is something the vessel's instruments draw. There is no camera in the world and no rendered scene. There is a console, and on it, light.

- **Line art, not illustration.** Machines, places and people are drawn as thin, even strokes in one pale cyan, with no fill, no shading and no texture. They read like a blueprint or a sensor reconstruction.
- **Silhouettes where line art breaks down.** Anything drawn very small (a miner 12 to 30 pixels across) becomes one outline with a dim lit body inside and no inner detail.
- **Laser holo glass for the moments that matter.** Story plates, mission briefings, the launch screen and the start menu stand on a pane of transparent glass that rises off an emitter. Drawings come up off the emitter from the bottom to the top, as if a laser set each line in the glass: a line is brightest as it is drawn and then cools. Sentences flicker on after.
- **A restrained SCADA console underneath.** The everyday screen is an industrial control display: dark panels, hairline borders, small uppercase labels, flat icons and coloured state words. It is calm on purpose, so that anything that moves or turns red means something.
- **One sky behind the vessel, one for each field.** The console and the start screen share one: a dark nebula, very slow,
  with a rare ripple of a dimensional shift passing through it. Each rock field has its own, grown from the trip's seed
  and fixed to the view: a nebula in one of four colour pairs, stars, drifting dust, and now and then an ice streak or a
  far flash.

The owner's sketches are the closest thing to a mood board: `docs/art/console-overview-sketch.jpg` (the console), `docs/art/projection-panel-sketch.jpg` (the rising glass and a mission directive) and `docs/art/base-overview.png`.

## Why this style

We chose it for two reasons that point the same way: it feels like science fiction, and a small team can afford it.

**It is true to the fiction.** The player never stands anywhere. He sits at a console in a ship parked in a void and sees the strata only through his machines' sensors. So the art is what instruments would show: schematics, traces, reconstructions. Projected light on glass is the oldest shorthand for a starship bridge, and it needs no explanation.

**It is cheap to make, and the savings compound.**

- **One drawing does many jobs.** Every asset is a white SVG, tinted at runtime from the palette. The same file is a calm cyan on the glass, a dim guide line behind it and a red alert on the console, with no recolouring by hand.
- **Animation comes free.** The scan brings up any compliant drawing by itself. No frame-by-frame animation is drawn for a story plate.
- **One illustration per thing.** The Robotics screen's budget is the model: one fixed drawing per robot frame and one standalone drawing per fitting. No views from other angles, no fitted variants, no occlusion, no 3D.
- **Vector scales.** One file serves 1280x720 and 4K, a thumbnail and a full plate.
- **No base-building.** The design deliberately shows the vessel as a schematic of nodes and lines, not rooms the player places. Rooms would be a second genre and a large asset bill.

**It keeps the game readable.** A SCADA screen works because stable things look stable. A restrained base layer makes the few moving or red things impossible to miss, and the glass is kept for rare moments so it stays special.

**What we considered and turned down**

| Option | Why not |
| --- | --- |
| Isometric 3D facility icons, as in the first concept art | Costly per facility and per state; flat tinted vector icons carry the same information. |
| Glow and bloom on the console | Glow belongs to the projected art only. On the console it would compete with alerts. |
| Painted or rendered scenes and characters | Each needs its own art, colour pass and animation; nothing could be retinted or traced. |
| Rendering the rising glass in 3D with content on it | A blank pane rises, then content is projected onto it upright. Same effect, no 3D, no shimmer. |
| Tracing raster art into SVG automatically | Tracing yields filled shapes, which break the stroke-only laser look and the loader's rules. |
| Drawing the small miner in full detail | Below about 20 pixels it turns to mush. The silhouette reads at 12. |
| A solid-filled miner | Reads well at 12 pixels, but at 48 it is a flat blob, the only solid bright object in a world of lines. |
| Gradients and baked glow inside the files | They are colours outside the palette, and the shader already draws the glow. |

## The three surfaces

The art appears on three surfaces. Each has its own job and its own level of motion; a drawing made for one should look at home on the others.

| Surface | What it is | When the player sees it | Art on it | Motion |
| --- | --- | --- | --- | --- |
| **The console** | The SCADA screen: the vessel as a graph of facility cards joined by transport lines, with panels around it. | All the time. | Flat facility, item, status and control icons; robot frames and fittings on the Robotics screen. | Low. Lines pulse with flow; colour changes with state. |
| **The projector glass** | A transparent teal pane that swings up off a lit emitter bar, with scanlines, a sheen and a glowing rim. | Rarely: the start menu, story plates, mission briefings, the launch screen. | Story drawings (intro, lawyer, evidence), the craft with its cargo bays, site thumbnails, the program card. | High, briefly. The pane rises, drawings come up, sentences flicker on, then everything holds still. |
| **The mission scene** | A watch-only, left-to-right view of a mission the simulation is already running, in the console's Missions panel and on cards. | While a mission runs. | A site's scene (the Rift, the corridor stratum), with actors on it: the craft, miners, the evidence bot, a cleaner, rocks. | Medium. The scene traces on once; the actors move, mine and leave. |

The console is for working; it must stay legible at a glance for hours. The glass is for story and decisions; it can afford drama because it is rare. The mission scene sits between them: it is the one place the game shows activity continuously, and it must stay truthful to what the simulation is doing.

## Palette, light and type

The palette is fixed in code (`ShellPalette.cs`), and no asset carries a colour of its own. You design in white; the game decides the colour. Propose palette changes as changes to this table, not inside a file.

| Role | Hex | Where it shows |
| --- | --- | --- |
| Projection | `#9CE6F2` | Every line drawing on the glass and in scenes; its glow is the same cyan at 25%. |
| Glass fill, top to bottom | `#0F2633` to `#16364A`, translucent | The projector pane, lighter near the emitter. |
| Glass rim | `#DCFAFF` | The lit top edge of the pane. |
| Console ground | `#0A0D0F` | Behind everything on the console. |
| Field nebula: cold, violet, ember, green | `#185C78` and `#264078`, `#463080` and `#1C5078`, `#783E22` and `#4A2656`, `#106054` and `#183C60`, at 55% | The clouds behind a rock field, one pair to a field. |
| Panel | `#12181C` | Boxes, cards, bar troughs. |
| Hairline | `#1E2A31` | 1 px borders and dividers. |
| Text: title / body / label | `#D6E4EC` / `#8FA3AD` / `#4A6270` | Three tiers of grey-blue text. |
| Accent | `#58A6D9` | Selection, active tab, normal flow. |
| OK / warning / fault | `#00E5C0` / `#FFB000` / `#FF4D4D` | Running, near capacity, blocked. Always beside a word that says the same. |

**Light.** Only projected art glows, and the glow comes from a shader, not from the file. The console never glows. Text is never blurred.

**Type.** IBM Plex Sans Condensed SemiBold for labels (uppercase, widely tracked), Plex Sans Condensed Regular for sentences, and IBM Plex Mono Medium for numbers and readings. Drawings contain **no text**; any words on screen are set by the game, so they can be translated and stay sharp.

**Colour never carries meaning alone.** Every state colour sits beside a word or code. Design so that a drawing still reads in a single colour.

## Technical rules for delivered files

Every asset is a hand-authored SVG. The game tests every shipped file, and a file that breaks these rules fails the build or, worse, crashes the engine. Check with a developer before you deliver anything outside them.

**Every file**

- Well-formed XML. Godot crashes on malformed SVG; this is not a warning.
- White only (`#ffffff`). The game tints it, so any other colour is at best ignored and, for a fill, refused.
- A root `viewBox` of `0 0 W H` in whole numbers, at the canvas size its kind needs (table below).
- No text, no embedded images, no gradients, no filters, no baked glow.

**Line art that the laser draws** (story drawings, frames, fittings, scenes, rocks)

- Strokes only: set `fill="none" stroke="#ffffff"` on the root. Any other `fill` is refused.
- Allowed elements: `svg`, `g`, `path`, `line`, `polyline`, `polygon`, `rect` (with `rx`/`ry`), `circle`, `ellipse`.
- Allowed path commands: `M L H V C S Q T A Z`, absolute and relative.
- Allowed attributes: `transform` (translate, rotate, scale, matrix), `stroke`, `stroke-width`, `stroke-dasharray`, `display="none"`. Round caps and joins are welcome.
- Refused by name: `style`, `opacity`, `stroke-opacity`, `stroke-dashoffset`, `pathLength`, `visibility`, `clip-path`, `mask`, markers, `filter`. Each would look unlike the rest of the set, and the loader could not tell what the drawing covers.
- **The order of strokes does not matter.** The laser climbs the whole drawing from its lowest line to its highest in 0.7 s, whatever the file lists first. What matters is that the picture reads from the ground up: a figure's feet come before its face.
- Write path data by hand or clean it up. Auto-traced files come out as filled shapes and are refused.

**Glyphs and icons** (exceptions to stroke-only)

- Mission glyphs (craft, miner, bots) are rasterised, never read as strokes. A silhouette's lit body may use a white fill at partial `fill-opacity` under a full-strength edge.
- Console icons are solid white filled shapes on a 40x40 canvas, tinted at runtime. They must read at 16 pixels.

**Canvas sizes in use**

| Kind | Canvas (units) | Stroke width | Count today |
| --- | --- | --- | --- |
| Story drawing (intro, lawyer, evidence, launch pad, program card) | 1280 x 720 | 4 | 8 |
| Robot frame, bare and in camouflage | 1200 x 720, machine about 560 x 480 | 2 outline, 1 detail | 4 |
| Fitting | 96 x 96 | 2 outline, 1 detail | 8 |
| Mission scene | 1600 x 300, a wide thin strip | 2 | 2 |
| Craft glyph | 128 x 128 | as drawn | 2 (hull, drive) |
| Evidence bot and cleaner, in jointed pieces | per piece, in scene units | as drawn | 15 |
| Miner, Surveyor and lamp glyphs (silhouettes) | 24 x 24 | 1.5 | 3 |
| Rock (pebble) | 32 x 32 | 2.5 | 5 |
| Console icon | 40 x 40 | filled | 51 |

**Sidecars.** Some drawings have a JSON file beside them naming points in the drawing's own coordinates: a frame's socket ports, the craft's cargo bay hatches, a scene's landing ring and docks. If you move a port, hatch or landmark, the sidecar must move with it. Tell the developer which points changed, or edit the coordinates yourself.

**Every connector stays drawn.** A robot frame shows every socket as a ringed port whether or not anything is fitted. That is what lets one drawing serve every build. Camouflage is the exception, and the only one: it changes the whole outline, so each frame has a second drawing for it, with its ports at the same places.

## What exists today

About 100 drawings ship in the build, all under `dimenship/assets/` in the repository. Most line-art files start with a comment describing what they depict, which doubles as their brief.

| Folder | Files | What they are |
| --- | --- | --- |
| `demo/` | `intro_1` to `intro_4`, `lawyer`, `corridor`, `launch_pad` | The story plates: the control room alarm, enforcement drones at the hangar, the shift, the ring in the void, Mara with her tablet, the evidence clip, the launch pad. |
| `missions/scenes/` | `shallow_rift`, `native_day_behind` (+ JSON) | Mission sites: the asteroid belt, and the corridor outside the victim's lab. |
| `missions/glyphs/` | `craft`, `craft_drive`, `miner`, `surveyor`, `lamp`, `hauler`, `turret`, `fighter`, `drone`, `evidence_*`, `cleaner_*` (+ JSON) | The actors on a mission scene, and the small pictures for lists of the Surveyor and of a bot in camouflage. The evidence bot and the cleaner are pieces, and a file beside them says how they join. |
| `missions/rocks/` | `pebble_1` to `pebble_5` | Asteroids a miner works, shrinking as they are cut and ending in dust. |
| `loadouts/frames/` | `surveyor_frame`, `hauler_frame`, `surveyor_frame.camouflaged` (+ JSON) | The two robot chassis, with their ports, and the ceiling light the Surveyor becomes with camouflage fitted. The Surveyor is an open chassis: no armour, its works on show. |
| `loadouts/tools/` | `mining_laser_mk1`, `pulse_gun_mk1`, `rail_gun_mk1`, `high_res_evidence_camera` | Each tool as it sits on a chassis, drawn over its tool port. The dust collector's cone belongs to the mining laser. |
| `loadouts/fittings/` | 13: the mining laser, the camera, two guns, three thrusters, `hover_engine`, three power cores, the armour plate and the camouflage | What goes in a robot's sockets, one drawing for each that ships. |
| `icons/facility/` | 6 | Factory, extractor, matter reactor, mission dock, power, storage. |
| `icons/item/` | 12 | Materials and products: metals, void dust, matter mix, bot types and others. |
| `icons/status/` | 16 | Energy, alert, blocked, idle, queue, temperature and other states. |
| `icons/control/` | 17 | Play, pause, chevrons, lock, search and other buttons. |
| root | `shell_background.jpg` | The nebula behind the console and the start screen. The only raster image. |

**References in `docs/`.** The owner's sketches (`console-overview-sketch.jpg`, `projection-panel-sketch.jpg`, `base-overview.png`), the launch screen mockups (`docs/art/launch-holoscreen/`), and the miner silhouette study (`docs/superpowers/specs/2026-12-14-rift-miner-silhouettes.png`). The owner's reference for the vessel itself, `WIP_Icon_full.png` (half blueprint, half hull), is kept outside the repository; ask for it.

**The story and its drawings** are written down in `docs/design/story.md`, which gives each plate's sentence beside the drawing it needs.

## Where we want your help

The briefs below are a starting order for discussion with the project owner, most visible first. Every one keeps the style and the technical rules above; what we want is better drawing, not a different look.

| # | Brief | Why it matters |
| --- | --- | --- |
| 1 | **A drawing guide for the line art.** Stroke weights per size, how much detail at each size, how we draw people, perspective rules for story plates versus flat side views for scenes. | Today's files were drawn one at a time and do not quite agree. A guide lets everyone, including developers, add art that matches. |
| 2 | **The Dimenship ring, definitive.** One line drawing from the owner's reference, in the views the story uses: face-on, lifting, in the void. | It is the hero of the game and appears in the intro, the start screen and any key art. |
| 3 | **The four intro plates, the lawyer and the evidence clip.** | They are the first 45 seconds of the demo and the publisher's first impression. Mara's face is still the owner's to decide. |
| 4 | **Machines as one family.** The craft, the Surveyor and Hauler frames, their 17 fittings and the mission glyphs. | The Rift miner is the Hauler's funnel seen small; frames, fittings and glyphs should read as the same engineering at every scale. |
| 5 | **Mission scenes.** The Shallow Rift and the corridor stratum, then a pattern for future sites. | The one place the game moves continuously, and the best source of screenshots and trailer footage. |
| 6 | **Console icons.** 51 flat icons on one grid. | Seen constantly; they must read at 16 pixels and agree in weight. |
| 7 | **Key art and a store capsule.** | The design document asks what minimum fidelity a Steam screenshot needs to sell the control-room fantasy without promising a base-builder. |
| 8 | **The Case Board's visual language** (not designed yet). | The investigation board must look clearly different from the vessel schematic so evidence is never confused with machinery. |

**Open questions for the owner:** Mara's face; whether the player is ever shown more than as a figure; whether the nebula backdrop stays a painted image or becomes line art too.

## Do and don't

| Do | Don't |
| --- | --- |
| Draw in white strokes; let the game colour and glow them. | Bake colour, gradients or glow into a file. |
| Draw outline first, detail after, in the order it should appear. | Leave stroke order to an export tool. |
| Keep one drawing per thing, reused everywhere it appears. | Draw variants per angle, per state or per fitting combination. |
| Use a lit silhouette for anything drawn under about 30 pixels. | Shrink a detailed drawing and hope it reads. |
| Keep the console calm; save motion and drama for the glass. | Add animation or glow to the everyday console. |
| Draw people as figures with posture and props. | Draw faces the owner has not decided. |
| Pair every state colour with a word. | Rely on red versus green alone. |
| Check the result at 1280x720 and at the smallest size it is drawn. | Judge a drawing only at full size in a vector editor. |
| Leave all words to the game. | Put labels or sentences inside a drawing. A figure that is part of the scene, like the intro's countdown, is drawn as strokes, never as a text element. |

**Sources:** `docs/design/game-design.md` (§1, §5.7), `docs/design/story.md`, and the design specs under `docs/superpowers/specs/`: visual style system (2026-08-02), glass console loadout editor (2026-09-14), projection panel and campaign intro (2026-12-12), launch holoscreen (2026-12-13), Rift mining animation (2026-12-14) and start screen (2026-12-14).
