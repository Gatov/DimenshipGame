# Publisher Demo — Design

Date: 2026-12-11
Status: Draft, for the project owner's approval
Target: a rehearsed, playable build about two months out (mid-February 2027)

## Goal

A 9–10 minute playable slice of Dimenship, played live by the project owner in a meeting with
potential publishers. It must leave them believing the **hook is real and playable**: a fugitive
who cannot act directly prepares machines, sends them where they cannot go, watches them fail,
understands why, fixes the preparation, and gets back a piece of the truth.

The meeting is the whole success criterion. The demo is not a vertical slice of the shipped game
and does not have to be a balanced one. It does have to be honest about what runs: what the
publisher sees working on the vessel really works.

## Source material

- The conversation of 2026-12-11 (this design), where the owner chose the arc, the look, the
  authored-failure beat and the build approach.
- `docs/reviews/2026-11-09-game-design-review.md`, especially issues 1, 2, 4 and 10 and proposals
  P1, P2 and P6. The demo takes P2 (a thin expedition as the economy's first source and sink) and
  P6 (a mission is a pure function of site, loadout and program) and puts them on screen.
- `docs/design/game-design.md` §1 (the premise).
- The mockup `.superpowers/brainstorm/demo-briefing-look-v2.html` (look A, perspective rise),
  which the owner chose. It is a reference for feel, not a spec for pixels.

## Decisions

### 1. The arc

The owner decided: a thin story hook carried by briefings, a few guided steps, an extraction
mission, two bots, one programming step, and an evidence mission requested by a lawyer contact
on the native strata, ending on an evidence fragment. Two in-mission animations the player cannot
intervene in. The programming step is allowed to fail, once, in an authored way (option B), and
the "tune a plan" beat was cut to make room.

| # | Beat | Where it plays | Target time |
|---|---|---|---|
| 0 | **Intro.** Framed for a murder, fled, "I can't go back, but my machines can." Black screen, line-art silhouettes drawn on in sequence, one sentence at a time. | Intro plate (new) | 0:45 |
| 1 | **Build the first Launch Pad.** Guided step by step: select the dark slot, open the build, approve, run until it commissions. | Glass briefing → base graph, inspector or Operations | 1:15 |
| 2 | **Assemble the extraction bot.** | Glass briefing → Loadouts view → a real factory order | 1:00 |
| 3 | **Extraction mission.** Load the bot onto the pad, launch, watch **animation 1**, Matter Mix comes back into the hold. | Glass briefing → launch control → animation → base graph | 1:15 |
| 4 | **The lawyer.** A message from a contact on the native strata: bring something real or the case is dropped. | Glass briefing with a line-art portrait | 0:30 |
| 5 | **Assemble the evidence bot.** | Loadouts view → factory order | 1:00 |
| 6 | **Program it.** The Programs view opens on an obvious, pre-filled plan: go to the archive, find the record, take a sample, return. | Programs view | 1:00 |
| 7 | **Fail, debrief, fix, succeed.** Launch; **animation 2a**: a patrol sweeps past, an alarm trips, the sample is scorched. The debrief rises with the rule trace: *"Rule 3 fired with the patrol in range. Nothing in the program checks for the patrol."* The player adds one card (wait until the patrol is out of range) and relaunches; **animation 2b** is the same world replayed, and the bot waits and takes the sample clean. | Animation → debrief panel → Programs → animation | 3:00 |
| 8 | **The evidence fragment.** One line-art image and one sentence that contradicts the case. End. | Evidence plate (new) | (in 7) |
| | | | **≈ 9:45** |

The intro, the lawyer's words and the fragment's sentence are the owner's to write. The builder
used placeholders; since 2026-12-12 the sentences are the story's, from `docs/design/story.md`.

### 2. The second run is the same world

Animation 2b replays the site of 2a exactly: same route, same patrol, same timing. Only the
program differs. This is what makes the player feel they fixed it rather than rolled better, and
it is the review's P6 made visible. The failure is authored: one card fixes it. A program changed
in some other way produces a different, also-explained failure (the builder authors at most one
generic "the bot did not reach the archive / did not take a sample" failure for that), and after
a second failed attempt the debrief offers the fix as a hint.

### 3. The look: rising glass, laser line art

**Built in Plan 6** (`docs/superpowers/plans/2026-12-12-publisher-demo-6-glass-and-story-art.md`): a briefing rises as tilted glass and swings upright, then its art traces itself and its text flickers on; the first panel takes about a second and later ones half that, and any key or click finishes the reveal (F5 to F8 still reach the presenter kit). The shell behind dims and frosts. Three calls were made in building it. **The tilt was kept**: the pane is a drawn stand-in that rises tilted back and swings upright, not a flat fade, and it is not the panel rendered into a viewport, which would starve the frost of the screen it samples. **No callouts were drawn**: the panel carries its line art, sentences and checklist, and the mockup's callouts on the art were left undrawn. **Art was reused where it already fit**: the briefings for the two bots show the Hauler and Surveyor frames and the two mission briefings show the sites' own scenes, and only the intro, the lawyer, the evidence, the launch pad and the program card were drawn new. The intro is four drawings, one per sentence, and the story plates draw them in sequence.

Look A from the mockup. A glass panel rises from the bottom of the shell, tilted back in
perspective and swinging upright as it rises; the shell behind it dims and frosts. Only once it
has settled does the line art draw itself like a laser trace, then the text, callouts and
objective list flicker on. The panel carries: a kicker (directive number, sim clock), a title,
a line-art schematic with callouts, two or three sentences, an objective checklist that ticks
itself from game state, and HINT / ACKNOWLEDGE.

- The colours are `ShellPalette.Projection` and `ProjectionGuide`; the glow is the existing
  projection shader's (the loadout editor's), so this extends a look the game already has rather
  than starting a second one.
- **Pace:** the first panel gets the full rise (about one second); later ones about half that.
  Any click or key finishes the animation at once. The presenter sees this panel six or more times
  in ten minutes; it must never feel slow.
- The same style draws the intro, the lawyer, the debrief, the evidence plate and both mission
  animations. Line art is the whole art budget: SVG line drawings, tinted and glowed at runtime,
  as the loadout frames already are (`assets/loadouts/frames/`).

### 4. The presenter drives

**Built in Plan 4** (`docs/superpowers/plans/2026-12-12-publisher-demo-4-presenter-kit.md`): F5 reset, F6 previous and F7 next each land on a recorded checkpoint, chosen by the beat on screen (and whether the sample has been recovered) rather than by visit alone; F8 fast-forwards and lands on none.

The owner plays it in the meeting. The demo therefore gets a hidden **presenter kit**:

- jump to the start of any beat;
- reset the current beat;
- fast-forward through any wait;
- a known-good state at the start of every beat, so a jump or reset always lands somewhere sane.

The briefings are still written to stand on their own, so the build could be sent to a publisher
afterwards, but nothing in this design is spent on recovering an untutored player's mistakes
beyond the hint in Decision 2.

### 5. Approach: real vessel, scripted missions

Three approaches were considered.

- **A. Build robots, missions and a program runtime for real, thinly, in the kernel.** Rejected
  for the demo: three systems with no design yet, built to this project's standard in two months,
  will not fit, and a half-built kernel feature is worse than a labelled stand-in.
- **B. Real vessel, scripted missions. Chosen.** Everything that exists stays real. A demo
  director sequences the beats over the real shell. The new parts are thin, and the stand-ins are
  fenced and labelled the way `ProgramsFocus` and `LoadoutsFocus` already are.
- **C. A separate, fully scripted demo scene.** Rejected: it discards the strongest real asset,
  a vessel that actually works, publishers who poke at it find a film set, and none of it carries
  into the game.

The owner chose B on the condition that it wastes little when A is built later. The table below
is that accounting, and every part marked *durable* is built to the repository's normal standard.

| Part | What it is in the demo | When A is built |
|---|---|---|
| Glass briefing panel | The demo's briefing surface | **Durable.** Becomes the game's briefing and onboarding surface. |
| Demo director | Sequences beats, raises briefings, ticks objectives from the snapshot | **Durable.** Becomes the tutorial/campaign director; only the demo's beat list is demo-specific. |
| Presenter kit | Beat jump, reset, fast-forward | Mostly durable: checkpoints are ordinary saves (see Decision 7). |
| Expedition phase on the Launch Pad | Real kernel: a launch withdraws goods from the pad, they are away for a duration, and a return deposits cargo | **Durable.** This is the review's P2, the first step of A. |
| Sites in `strata.json` | The two demo sites, each with a duration and a return | **Durable**, the first entries the empty file has had. |
| Mission animation player | Plays a timeline of events (move, wait, sweep, alarm, sample, return) in line art. Built in Plan 5: a glass panel over the shell, drawn each frame from the kernel's ticks (`TripClock`), never from a clock of its own | **Durable.** The real mission simulation emits the same kind of timeline; only who writes it changes. |
| Mission timelines (3) | The Rift's work and the archive's patrol are hand-authored. The archive bot's moves, preset and fixed, are laid out from the resolver's walk (Plan 5), so the animation and the debrief cannot tell two stories | Thrown away (replaced by simulated ones). |
| Outcome resolver | Walks the program from the landing zone and records the bot's steps (`ArchiveRetrieval.Walk`); the outcome and the archive timeline are both read from that one walk, so nothing picks between 2a and 2b | Thrown away; it is the single thing A replaces most directly. |
| Debrief trace panel | Shows authored rule-firing lines matched to the timeline | **Durable** renderer; the trace becomes runtime output. |
| Mission vocabulary in the Programs mock | New condition and action blocks for a bot in the field | Informs the real language; the mock itself stays a mock. |
| Bots as whole items | Two items assembled by brief demo recipes | Likely replaced if robots become instances with sockets. Small. |
| Intro, lawyer, evidence plates, line art | Story content | Durable as content. |

Roughly four-fifths of the effort lands in durable parts.

### 6. What is real, precisely

- **Real:** the base graph, construction and commissioning of Launch Pad 1, the factory order
  that makes each bot, belts carrying the parts, the stock the loadout cost compares against, the
  launch withdrawing the bot from the pad's hold, the Matter Mix arriving in the hold on return,
  and the clock. Everything the publisher sees on the vessel is the kernel running.
- **Authored:** what happens on the far side of the launch (the animations), which of two
  timelines plays, the debrief's trace lines, and the evidence fragment. The evidence is a story
  plate, not an item; nothing about it enters the kernel.

### 7. Kernel work: the expedition, and nothing else

The only kernel change is a minimal expedition, following the review's P2:

- A launch is a command through `SimulationEngine.Execute` (C0), validated before it mutates. It
  names a pad and a site, withdraws the site's required goods from the pad's hold, and records an
  expedition in `WorldState`: pad, site, launch tick, return tick.
- A tick phase returns due expeditions: it deposits the site's return cargo into the pad's hold
  (Plan 1 chose the pad's hold), and gives the bot back. If the return cargo does not fit, it
  waits, as a frozen belt does, and is never dropped (GDD §5.10, "a part in transit is never lost").
  Plan 1 also makes that wait unreachable in practice: a launch is refused unless the return would
  fit, and the pad's hold keeps room for an expedition away.
- Plan 1 built the trip as one span (`travelTicks`, the whole round trip). Decision 13 replaces
  it with the owner's lifecycle of preparation, transit, work, transit back and unloading; Plan 2
  built the split.
- The expedition is saved. **No save version bump** (corrected by Plan 1): the `Mission` ledger was
  already declared and written in save version 4, with every field read through `SaveFields`, so an
  expedition is new content in an existing field rather than a new field. What Plan 1 added is drift
  checking for a mission's site, pad, destination and manifest items. Determinism and save
  round-trip guards hold as for every other state.
- Sites go into `strata.json`, parsed and linked like any other catalog file (unknown fields
  refused, ids resolved, errors collected).
- The outcome is a pure function of the site and what was sent. For the evidence site the kernel
  returns no evidence; the fail/success distinction lives in the director, because the program
  that decides it lives in the shell mock (Decision 8).
- Placement of the phase in the tick order is the builder's to justify in the spec it adds, in the
  register of the existing phase-order rules.

The two bots and their recipes are content: two items and two brief factory schematics in the
style of `assemble_dock_unit` (one or two runs from the opening stock, so a bot is a whole item a
player can picture, not 0.025 of a frame). Existing items and schematics are not rebalanced.

### 8. The programming step stays a mock, with a mission vocabulary

*The vocabulary below was replaced by the general one in `2026-12-15-general-mission-vocabulary-design.md` (CONTACT, SELF, TARGET, MOVE TOWARD, HOLD POSITION, RETURN TO CRAFT); the fix is now a new rule, not a block in rule 3. The text is kept as the record of what Plan 3 built.*

**Built in Plan 3** (`docs/superpowers/plans/2026-12-11-publisher-demo-3-bots-and-programs.md`); the exact vocabulary and the resolver's walk are under "Left to the builder".

`ProgramsFocus` stays a labelled concept mock and its model stays in the Godot assembly; this
design does not start the program runtime. It adds:

- a **mission domain** to the vocabulary, beside Storage, Facility and Vessel: conditions such as
  *at waypoint*, *patrol in range*, *holding sample*; actions such as *move to*, *wait until*,
  *take sample*, *return*. The builder fixes the exact set, small enough that the fix is one card
  and the fixing card is findable in under thirty seconds;
- the evidence bot's **preset program** (the obvious plan, four rules);
- a **resolver** that reads the program and chooses timeline 2a, 2b or the generic failure. It
  is explicitly a stand-in and says so in its doc comment.

### 9. Checkpoints are saves

**Built in Plan 4** (`docs/superpowers/plans/2026-12-12-publisher-demo-4-presenter-kit.md`): `tools/Dimenship.DemoCheckpoints` records them by playing the demo through, and `TheShippedCheckpoints_AreWhatRecordingGivesToday` fails the build when they go stale.

The presenter kit's known-good states are kernel saves (the save format is built and tested and
has no UI yet) plus a small director record: the beat index and the demo's shell-side state (which
loadout, which program). Jumping to a beat loads its checkpoint. The checkpoints are produced by
playing the demo through, not hand-edited.

### 10. The demo is a separate entry, not the campaign

The start screen gets a demo entry that boots into the intro on the shipped vessel. NEW CAMPAIGN
stays as it is. The demo's director, beat list and texts do not run in an ordinary campaign.

### 11. Calls made after the builder check (Claude's, open to the owner's correction)

**Built in Plans 1 to 3.** The expedition and the sites came with Plans 1 and 2; the locked recipe presets and ASSEMBLE came with Plan 3. The two frame drawings were not needed: the Hauler and the Surveyor fit the extraction and evidence bots.

- **The Loadouts view shows a locked preset per bot.** Each demo bot is a loadout template whose
  rolled-up cost equals its recipe's inputs exactly; the player sees the frame, the sockets and the
  fittings in the projected art and presses ASSEMBLE, which places the real factory order. Fittings
  are not editable in the demo and do not affect any outcome: the fix is the program, and a second
  lever would blur beat 7. This keeps "the cost you see is what the factory consumes" true. Plan 3 reused the
  existing Hauler and Surveyor frames; whether the bots later earn frames of their own was Plan 5's
  call, made with the art, and Plan 5 kept them: the animation draws a small bot glyph, not the
  frame, so a frame of their own would buy nothing on screen.
- **The expedition, the sites and the bot recipes are live in an ordinary campaign.** They are
  durable (Decision 5) and the campaign's first source and sink; hiding them would be gating work
  that protects nothing. Only the director, the beat list, the presenter kit and the story texts
  are demo-only. Work merges to master in the usual small PRs.
- **The vessel keeps running during a mission animation.** The animation plays over the shell
  while the sim runs at the demo speed. The animation never waits on a still vessel. *As built in
  Plan 5:* the animation spans the whole trip and is drawn from the kernel's ticks, so the return
  lands as it ends by construction, and there is no remainder for anything to fast-forward. The
  overlay sets ×5 once per trip, on the frame the trip first comes on screen (which also unpauses
  a paused vessel), and never again: a presenter who pauses, picks another speed or presses F8
  keeps that choice, and the animation stays in step either way. Each site's timing is authored so
  a trip lasts 35 to 55 seconds at ×5.

## Goals

- A presenter can play beats 0–8 in under ten minutes, at a calm talking pace, without a fault.
- Every beat can be jumped to and reset during the meeting.
- What runs on the vessel is real; what is authored is confined to the far side of the launch.
- Nothing about the demo weakens the kernel's rules: determinism, the save round-trip, the
  reflection guards and the replay hashes (`tools/replay-diff.sh master` reports identical, or
  any difference is explained in the PR, e.g. by new catalog entries).

## Non-goals

- A robot domain, robot instances, sockets, refit or salvage in the kernel.
- A program runtime, or any program that issues an engine command.
- A Case Board, research, missions beyond the two sites, strata as places.
- Balancing the production chain, or making the demo's numbers the game's numbers.
- Recovering an untutored player's arbitrary mistakes.
- Sound design beyond the existing music track.

## Anti-goals

The demo fails, even if it runs, if:

- the publisher watches a still screen for more than a few seconds (waits are skipped or covered);
- the fix in beat 7 feels like a guess or a reroll rather than understanding;
- a briefing feels slow by its third appearance;
- it crashes, or needs a restart, in the meeting;
- a stand-in leaks into the real game (a mock becomes the runtime, or demo recipes rebalance the
  campaign).

## Constraints

- Godot 4.7.1 with C#, .NET 8, all repository rules in `CLAUDE.md`. Kernel: integers only, no
  Godot, determinism, every command validates before it mutates.
- No hard-coded colours: everything from `ShellPalette`; new controls themed in `ShellTheme`.
- Art is line art only, authored as SVG by Claude (Decision 12).
- The meeting runs an exported Windows build on the owner's laptop (Decision 12).
- About two months, by the owner and Claude; the meeting date is assumed to be mid-February 2027.

## Workstreams and budget

Rough, in weeks, for planning and for choosing what to trim. About 9.75 weeks of work against
roughly 8.5 available, plus perhaps half a week for the line art now that Claude draws it
(Decision 12), so the cut order matters.

| Workstream | Weeks |
|---|---|
| Glass briefing panel: rise, perspective, laser draw, objectives, skip | 1.0 |
| Demo director, demo entry, presenter kit, checkpoints | 1.5 |
| Expedition phase in the kernel, `strata.json` sites, save drift, tests | 1.5 |
| Bot items and recipes; Loadouts mock issues a real order | 0.75 |
| Programs mock: mission domain, preset, resolver, debrief trace panel | 1.5 |
| Mission animation player, two scenes, three timelines | 2.0 |
| Intro, lawyer and evidence plates (art and text in parallel) | 0.5 |
| Pace tuning, rehearsal, a recorded fallback video of a full run | 1.0 |

Built in Plan 7: `--rehearse`, `tools/rehearse.sh`, the record in `docs/reviews/2026-12-12-publisher-demo-rehearsal.md`

**Sequence:** an ugly but complete end-to-end run (every beat present, placeholder art, flat
panels) by about week 4, then polish. A complete rough demo is worth more than a polished half.

**Cut order if behind:** (1) the perspective tilt becomes a flat rise; (2) animation 1 becomes a
short line-art progress strip; (3) the extraction bot is pre-assembled and only the evidence bot
is shown in the Loadouts view; (4) the generic failure in Decision 2 is dropped and any wrong fix
shows the hint at once. Beat 7 is never cut: it is the demo.

### 12. Art and the meeting machine (the owner's answers)

- **Claude authors all the line art as hand-written SVG**, in the register of
  `assets/loadouts/frames/`: white strokes only, colour and glow left to the projection shader.
  The list: intro silhouettes (three or four), the lawyer's portrait, the evidence plate, two
  mission scenes (each a site plan plus actor and patrol glyphs the animation player moves), and
  two bot frames if the hauler and surveyor frames do not suit. Art is therefore work in the plan,
  not a parallel input: each drawing lands in the workstream that uses it, placeholder first, final
  before the polish phase. The owner reviews the drawings and may redraw any of them.
  **Drawn in Plans 3, 5 and 6.** The two frames were not needed (the existing Hauler and Surveyor frames fit), the two mission scenes and their craft, bot and patrol glyphs came with Plan 5, and Plan 6 drew the rest under `dimenship/assets/demo/`: four intro panels, redrawn on 2026-12-12 to the owner's opening in `docs/design/story.md` (the control room as the AI breaks in; drones closing on the lab with the countdown; the Dimenship, a ring vessel, shifting off its cradle; the ring in the void of a distant stratum, its craft leaving for the strata), the lawyer, the evidence, the launch pad and the program card. The lawyer is a figure and not a likeness, because the face is the owner's to decide. The owner may still redraw any of them: a redrawn file only has to stay inside the traceable subset, which a test enforces.
- **The meeting runs an exported Windows build on the owner's laptop.** Consequences:
  - Checkpoints ship inside the export as read-only files and are loaded through a load path the
    shell does not have yet (it is part of the presenter-kit workstream). Nothing in the demo
    writes to `res://`.
  - The export is made and run on the laptop **by week 4**, with the rough end-to-end run, so
    the glow and the perspective rise are tuned on that GPU at that screen's resolution rather
    than discovered at the rehearsal.
  - The recorded fallback video is captured from that build on that laptop.
  - **The fallback video has its command** (Plan 7): on the laptop, from the build folder, `.\Dimenship.console.exe --write-movie C:\rehearsal\dimenship-demo.avi --fixed-fps 30 -- --rehearse --rehearse-out C:\rehearsal`, or `tools/rehearse.sh OUT_DIR --movie` from the repository. It records the autopilot's run of the whole demo, so the video is a clean full pass and a presenter's hands are not in it; the rehearsal's own times are frame time, so a movie run reports what a live one does.
  - **The export preset exists** (Plan 4): `dimenship/export_presets.cfg` and `tools/export-demo.sh` make `build/windows/Dimenship.exe`, and `Dimenship.console.exe --headless -- --verify-checkpoints` says whether the checkpoints inside it load (the console exe, which the preset ships beside the game: the GUI exe returns at once in PowerShell or cmd with no output and no exit code). The run on the laptop, and the tuning on that GPU, are the owner's.

### 13. The mission lifecycle (the owner's answers, 2026-12-11)

**Built in Plan 2** (`docs/superpowers/plans/2026-12-11-publisher-demo-2-director-and-launch.md`). The table
below is what the kernel now does; the interim meanings Plan 1 gave `Outbound` and `Inbound` are gone.

**What flies is a craft launched from the pad, and the Dimenship is the base it returns to.** The
Dimenship does not move: while a craft is away its pad stands empty, the other pad can launch in
parallel, and the factory keeps running. A mission has five phases, which are exactly the
`MissionPhase` members the kernel declared before any mission existed, plus `Unloading`, appended (and `Cancelled` after it, for a launch called back; see "Left to the builder"):

| Phase | What happens | Length | Cancel |
|---|---|---|---|
| `Preparing` | Charging and loading. The bots have left the pad's hold and are aboard the craft. | A few seconds | Yes |
| `Outbound` | The craft in transit to the site. | Medium | No |
| `Working` | The bots out at the site doing the job: mining, gathering evidence, hacking or retrieving schematics, salvage, or whatever a mission kind is decided to be. | **The longest** | No |
| `Inbound` | The bots back aboard, the craft in transit home. | Medium | No |
| `Unloading` *(appended)* | Docked at the pad; the cargo is unloaded into the pad's hold, whole, and waits whole if there is no room. | Until it fits | No |
| `Delivered` | Done. Damaged bots go for repair. | — | — |

- **Cancel exists only while preparing.** It puts the bots back in the pad's hold, nothing is
  lost, and the pad is free again. Once the craft has left, the trip runs to its end.
- **Timing is per site, and symmetric.** A site authors its transit time and its work time; the
  trip home takes as long as the trip out. Preparation is a short constant for a pad, not per
  site. This replaces Plan 1's single `travelTicks`. The demo's animations (Decision 11) span the
  trip. Plan 5 tuned both lengths so a trip is short enough to watch (the Shallow Rift 20 out, 160
  at work; the archive 20 and 200; 42 s and 50 s at ×5), and the return lands as an animation ends
  by construction, because the animation is drawn from the trip's own ticks rather than timed to
  match them.
- **`Unloading` takes over "back but no room".** Plan 1 used `Inbound` for that and `Outbound` for
  the whole round trip, because it had only a launch and a return. Each name now means what it
  says. `Unloading` is appended to the enum, not inserted, by the house rule for saved enums.
- **Damage and repair are designed, not built.** Bots coming home damaged and going for repair is
  part of the lifecycle, but no repair system exists, and the review's P6 forbids a per-attempt
  roll: damage, when it is built, is a pure function of the site and what was sent. It is out of
  the demo unless the owner asks for it on stage. `Lost` stays declared and unreachable for the
  same reason.
- **Every mission is kept; views show what is current.** The ledger keeps every mission ever
  launched. The views show the missions still under way plus the last finished one per pad; a
  "completed" filter or view may come later. The filter belongs to the shell, so nothing is ever
  thrown away and the history is there when that view is built.

## Left to the builder

- Which existing surface beat 1's build uses (inspector BUILD or the Operations composer) and how
  the director points at it.
- The exact mission vocabulary, the scene layouts, and the timeline format. (The vocabulary is
  settled by Plan 3: seven blocks in the Programs mock's Mission domain, three conditions, *At
  Waypoint* (a waypoint slot), *Patrol In Range* and *Holding Sample*, and four actions, *Move To*
  (a waypoint slot), *Wait Until Clear*, *Take Sample* and *Return To Craft*, over three
  waypoints: Landing Zone, Archive Hall and Record Shelf. `ArchiveRetrieval.Resolve` walks a
  neutral `MissionProgram` from the landing zone. Each step picks the rule with the highest
  priority (list position breaking a tie) whose condition holds and which has not already fired at
  this waypoint, records it in the trace by its on-screen number, and
  runs its actions; a rule fires at most once per (rule, waypoint), so the walk ends whatever the
  program is. *Patrol In Range* holds at the shelf until the bot has waited, and *Take Sample*
  at the shelf before waiting ends the walk **Scorched**, while after waiting it holds the sample.
  *Return To Craft* with the sample ends it **Recovered**, without one **Stalled**, and no rule
  left to fire is **Stalled** as well; the trace names the rule or the stage that ended it. The
  preset is four rules and never checks for the patrol, so the first trip scorches the sample. The
  authored fix is a *Wait Until Clear* block ahead of *Take Sample* in rule 3. A patrol rule
  (*Patrol In Range* then *Wait Until Clear*) that runs first also works, and since the canvas
  cannot reorder rules and adds a new one at the bottom, it runs first only by a higher priority.
  The Scorched trace ends "before any rule waited for it" when the program mentions the patrol
  anywhere and "Nothing in the program checks for the patrol" when it does not. The outcome is a pure
  function of the program the craft launched with. The scene layouts and timeline format are
  still open.)
- Whether returns land in the pad's hold or the main hold, and the expedition's tick placement.
  (Settled by Plan 1: the pad's hold, and returns before transport.)
- The preparation constant, and whether a phase change emits an event of its own. (Settled by
  Plan 2: the constant is `SimulationEngine.LaunchPreparationTicks`, 10 ticks. No event is emitted
  per phase change, since the snapshot carries every mission's phase and `PhaseEndsAtTick` on every
  tick; a cancel does emit `ExpeditionCancelled`. `Cancelled` is a phase, appended after `Lost` and
  `Unloading` rather than a deleted mission, so the ledger still keeps every mission.)
- The presenter kit's key bindings, routed through `ShellActions` like every other binding.
- How the director observes objectives (snapshot reads are expected; it must not add a second
  path that changes the world outside `Execute`).
