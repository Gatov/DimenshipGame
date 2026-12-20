# Start screen: Campaign first, and the presenter's tools behind a switch

Date: 2026-12-14

Status: Built.

## Goal

Make the start screen offer what a player should choose between, in the order they should see it,
and give it a backdrop worth the music already playing under it.

## Source material

- The conversation of 2026-12-14, where the owner asked why the Introduction exists, put the demo
  first under the name Campaign, and asked for start-screen graphics.
- `2026-12-12-projection-panel-and-campaign-intro-design.md`, Decisions 16 and 17, which this
  revises.
- `2026-12-11-publisher-demo-design.md`, D4, D5, D9 and D10.

## Decisions

### Decision 1. Campaign, then Free play; the Introduction goes

The start screen reads **Campaign**, **Free play**, Settings, Quit. Campaign takes focus, so a new
player pressing Enter lands in the story.

- **Campaign is the director** (`PublisherDemo.Beats` over the shipped vessel), which the start
  screen called Demo. The demo was always the story's opening played out: the intro plate, the
  directives and objectives, the failure at the archive, the fix and the evidence. That is the
  guided start the Introduction scenario was waiting for, and already built.
- **The Introduction is removed.** It was `basedOn: default_vessel` plus the story's four intro
  sentences, the same four Campaign's first plate shows. Its reason to exist (projection design,
  Decision 16) was the briefing's first steps, which were never built. Without them it differed from
  Free play by one skippable plate, put a choice in front of a new player that they could not make
  well, and kept the story's opening in two places held together by a test.
- `basedOn`, `intro` and `CampaignIntro` stay, unused by shipped content and tested over in-memory
  trees, for a guided scenario a later design may want.
- The code keeps the demo's names (`DemoSession`, `DemoOverlay`, `PublisherDemo`). Renaming them
  touches every file of the demo two months before the meeting and gains a player nothing.
- **Rejected: "Scenario" as the label.** In this repository a scenario is the content tier, a
  vessel's authored starting position, of which Free play is one. Campaign is the story mode beside
  a sandbox, and is already the word for a game in progress ("campaign intro").

> **Amended, 2026-12-20**, by the owner: Free play is called **Sandbox**, and the screen offers it and
> Campaign alone, by name rather than one button per scenario in the manifest. The vessel opens with four
> bare slots in both (`2026-12-15-unfinished-vessel-design.md`, Decision 6 as amended).

### Decision 2. The presenter's tools are behind `--presenter`

What belongs to the meeting and not to the story is set by a user switch, for the life of the
process (`DemoSession.Presenting`). `--rehearse` sets it too, because its autopilot presses F8.

- **The presenter kit (F5 to F8) exists only in a presenter's Campaign.** A player who could jump
  beats and fast-forward past the story's waits would be playing the presenter's tool, not the game.
- **A presenter's Campaign neither reads nor saves `user://layout.json`**, as before, so the meeting
  opens as it was rehearsed and moves nobody's panels.
- **A player's Campaign reads and saves the player's layout**, as Free play does, with its focus set
  to the base graph, which the first hint names: reading the file alone once opened the demo on
  Robotics, with the hint naming a view not on screen.
- The meeting starts `Dimenship.exe -- --presenter` (the rehearsal sheet says so).

**Open:** a player's Campaign cannot be saved and resumed mid-story. The director's memory is not in
`WorldState`; only the checkpoints carry it. The shell has no load of a save yet either, so nothing
is lost today, but a Campaign save must carry `DirectorMemory` beside the world, as a checkpoint
does.

### Decision 3. A slow sky behind the menu

The owner offered two ideas, a particle-collision simulation and semi-animated scenery, and chose
the scenery with a shift ripple added. The stratum is where "time runs slow", so the sky is nearly
still on purpose.

- **One shader, one rect** (`assets/space_backdrop.gdshader` under `SpaceBackdrop`). The shell's
  nebula (`shell_background.jpg`, the same image behind the console) under the shell's scrim, drawn
  12% larger than covering so it has an overhang to pan across; three depths of procedural stars
  over it, the nearer ones moving a little more with the pan; and the ripple. It is the whole sky in
  one draw, so the meeting laptop pays nothing it would notice.
- **The pan takes minutes**: a sine on each axis, 150 s side to side and 210 s up and down, so it
  starts centred, eases at each end and traces a figure the eye does not learn. A frame moves it at
  most three permille of its overhang.
- **Stars breathe, and a few flicker.** Most stars swell and fade gently at their own rate; one in
  twelve flickers sharply. About a quarter lean to the projection's cyan
  (`ShellPalette.BackdropStarTint`) and the rest are the screen's own white (`BackdropStar`), so the
  sky and the glass read as lit by one light. No pure white: it would outshine the menu.
- **A shift ripple every 24 s, the first at 6 s, each 3.6 s long**: a ring from an authored origin,
  out past the far corner, bending the nebula and the stars at its front as a lens would and catching
  a little projection light, weakening as it spreads. The origins are a fixed list of five, none
  under the menu, taken in turn, so every run looks the same and a rehearsal video matches a live one.
- **The timing is `Dimenship.Shell`'s `BackdropMotion`**, pure functions of elapsed frame time with
  their tests beside them. The view sums `FrameClock.StepMs` and hands the shader what they answer;
  the shader reads no clock. Reduce motion holds elapsed at zero, which is the centred still frame
  with no ripple, and the Backdrop setting off swaps the nebula for the shell's flat floor and keeps
  the stars. Both are read again on `Settings.Changed`, because the start screen's own Settings
  button changes them under it.
- **Rejected: the particle simulation.** It is CPU work every frame for a screen that should be
  calm, it competes with the menu, and nothing in the story is a particle field.

### Decision 4. The menu stands on projector glass

The start screen had no theme: Godot's grey buttons under a title in Godot's font. It now takes
the shell's theme and stands on the briefing's glass.

- `ProjectorGlass` draws the pane and its emitter beneath the column, as a briefing's does. The
  title is the game's name in capitals at `ShellPalette.FontTitle`, in the glass's rim colour, over a
  rule; the commands are `ShellTheme.ApplyProjected`, lit glass in corner brackets, at
  `StartCommandWidth` by `StartCommandHeight`, their captions in capitals as a briefing's are; the
  version is a note at the foot.
- **The glass rises as a briefing's does** (`GlassMotion` with no art, then the rows flicker on top
  to bottom): `GlassPace.First` the first time the process shows the menu, `Later` on a return from
  the shell, and whole under reduce motion. A key or click while it rises finishes it and is
  consumed, so it never also starts a game. Campaign has the focus throughout, and the commands let
  clicks through until they are lit. The autopilot waits for that before it clicks Campaign.
