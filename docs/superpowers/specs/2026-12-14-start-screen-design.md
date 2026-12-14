# Start screen: Campaign first, and the presenter's tools behind a switch

Date: 2026-12-14

Status: Decisions 1 and 2 built. The backdrop (Decision 3) is proposed and waits on the owner.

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

### Decision 3. The backdrop (proposed)

To be decided by the owner; see the conversation of 2026-12-14. Whatever is chosen must honour
`GraphicsSettings.ReduceMotion` (a still frame), cost the meeting laptop nothing it would notice
(a shader, not per-particle CPU work), and stay behind the menu, not compete with it.
