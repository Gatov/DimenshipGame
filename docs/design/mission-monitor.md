# Dimenship – Mission Visualization Proposal

Draft design proposal – v0.2
Scope: MVP-focused, PC / Steam, Operational Time
Technical direction: C# .NET 10 deterministic simulation core

## 1. Purpose

The Vessel SCADA screen should remain visually restrained. Stable systems should look stable; movement or warnings should attract attention only when something meaningful changes.

This creates a presentation gap during Operational Time. Missions are the natural place for continuous visible activity while the vessel itself remains calm.

The proposed solution is a **Mission Monitor**: an optional, watch-only panel that visualizes an autonomous mission already being resolved by the simulation.

Its purpose is to:

- make mission execution more satisfying to watch;
- make robot behavior and program-branch changes easier to understand;
- give missions visible activity without introducing direct control;
- provide more dynamic but still truthful material for screenshots, trailers, and videos.

The Mission Monitor must not become a tactical game or a second simulation.

## 2. Core Principle

The player prepares the mission, starts it, and then observes the result during Operational Time.

The Mission Monitor has no influence on mission execution. The simulation remains authoritative and deterministic; the monitor only presents its current state and events.

This preserves the existing Dimenship loop:

prepare -> launch -> observe -> review -> improve

## 3. Panel, Not Main View

The Mission Monitor should normally run as a docked panel inside the existing operational console, not replace the current SCADA, programming, or management screen.

The player should be able to keep an eye on an active mission while:

- supervising the vessel through SCADA;
- reviewing production or storage;
- working on robot programs and templates;
- reading logs or preparing later missions.

The panel can occupy a substantial strip at the side or bottom of the workspace, but the main game screen remains usable. A larger temporary view may be added only if it proves useful; it is not required for MVP.

## 4. Visual Direction

The Mission Monitor should use a flat left-to-right presentation, not a tactical map and not a true 2D battlefield simulation.

Bots visually advance through the mission from left to right. As mission events occur, they may:

- move or change relative formation;
- encounter resources, objectives, structures, or hostiles;
- scan or interact with a target;
- fire or receive fire;
- activate shields or show damage;
- stop, fall back, or retreat;
- reach extraction and leave the scene.

These positions are presentation positions only, with one exception below. The game does not simulate tactical coordinates, pathfinding, cover geometry, or player-directed movement. The visualization translates mission state into a readable staged scene.

**A rock field is the exception** (2026-12-23, `docs/superpowers/specs/2026-12-23-seeded-rock-field-design.md`). Its rocks and bots have real places in metres, which the simulation flies the trip by, and the Rift's scene draws them at one scale: a bot is where the simulation has it at every tick, and a rock shrinks as it is cut. The field is not seen, and the length of the trip not said, until the craft arrives. The monitor still only watches.

**A fight is drawn the same way** (2026-12-28, `docs/superpowers/specs/2026-12-27-bots-fight-a-drone-swarm-design.md`, Decision 16). The ship wreck lies in the middle of a dashed ring. Inside it the drones see everybody, and outside it only a bot that could shoot at one of them. Bots and drones fly where the simulation has them at every tick, each turned the way its thruster pushes it, with a bot's gun turned to its enemy and its engine's flame as long as the push, and drones with nobody to fight circle the ship. Each shot is a line from the one that fired to the one it hit, and it is there for the tick it was fired in. A fitting that breaks is an amber ring round its bot, and a flier that goes down is a red one and is drawn dim from then on, a drone with the scrap it left. No place, shot or break is worked out by the drawing. A trip that lost its crew reads `LOST` where another reads `LANDED`.

A simple logical sequence is enough:

Entry -> Travel -> Encounter -> Objective -> Extraction

Different missions can skip, repeat, or replace stages without requiring a physical level.

### Recommended art style

Use a sensor-reconstruction / telemetry aesthetic that matches the control-room interface while keeping asset requirements low.

- simple dark filled robot silhouettes with luminous line-art details;
- a few clear visual differences for frames, weapons, sensors, cargo, and defensive equipment;
- flat hostile silhouettes or simplified machine shapes;
- simple objective/resource props;
- terrain and structures mainly as dark foreground/background silhouettes;
- limited parallax and scrolling to create motion;
- reusable effects for scans, beams/projectiles, shields, impacts, collection, and extraction.

Pure wireframe should be avoided as the main style because multiple units and terrain elements would become difficult to read in a small panel. Full detailed cel-shaded characters and environments would create unnecessary asset and animation cost. The preferred style is therefore flat silhouettes plus restrained technical line art.

## 5. Interaction Model

The Mission Monitor is watch-only. The player cannot influence or change the running mission from the panel.

The player may select a robot to access its setup and program/template information through the normal game UI.

A deployed robot cannot be reconfigured during the mission. Any program or setup changes are made to the template and affect later missions only after the robot returns and goes through the required upgrade/refit process.

The monitor should show a compact execution log. For MVP it is enough to report important mission events and changes of the active program branch, rather than individual rule evaluation. A bot is named in it by its own name, `HM-K8`, and never by its bay (GDD §5.13).

Example:

```text
00:18  Contact detected
00:18  SEARCH -> DEFENSIVE
00:22  Evidence secured
00:22  DEFENSIVE -> EXTRACTION
00:31  Group returned
```

This lets the player connect program design with visible behavior without requiring event-to-rule inspection tooling.

## 6. MVP Mission Presentation

The MVP should answer one question: after configuring a mission, is it interesting to watch the autonomous system execute it?

The first version should support only the initial mission types.

### Mining

Travel -> scan -> resource encountered -> extract -> cargo increases -> react to hazard if present -> return.

### Scavenging

Travel -> site/object encountered -> inspect -> collect salvage -> react to contact or capacity limit -> return.

### Investigation

Travel -> scan -> objective/evidence encountered -> approach -> secure or analyze -> react to danger -> extract.

### A failed mission

Added 2026-12-15 (GDD §5.12). The craft always returns, but a failed mission can lose its robots and the cargo already loaded. The monitor must therefore be able to end a scene without the crew: the craft leaves empty, and the log says what was lost and why.

### All three types

The same renderer should support all three. Mission-specific content should come mainly from simulation data and simple reusable scene elements.

### MVP visual components

- docked Mission Monitor panel;
- flat left-to-right scene;
- reusable robot silhouettes;
- simple movement and formation changes;
- basic terrain/structure silhouettes with limited parallax;
- scan effect;
- resource, objective, evidence, and hostile representations;
- simple weapon, shield, hit, and damage effects;
- extraction/return presentation;
- mission progress/status;
- compact event and active-branch log;
- robot selection with access to setup/program/template information.

No tactical movement or direct mission control is added.

## 7. Technical Model

The visualization consumes simulation state rather than owning mission logic.

```text
Mission Simulation
    -> Mission State + Telemetry Events
    -> Mission Visualization Model
    -> Docked Mission Monitor
```

Useful mission events may include:

```text
ContactDetected
ObjectiveDetected
ObjectiveSecured
FormationChanged
DamageReceived
WeaponFired
ProgramBranchChanged
ResourceCollected
ExtractionStarted
MissionCompleted
```

The visualization may interpolate cosmetic movement, scrolling, formation placement, and effects between deterministic simulation updates. These visual positions never feed results back into the simulation.

This keeps the C# .NET 10 simulation core deterministic, testable, and independent from the presentation layer.

## 8. Scope and Asset Strategy

The feature is worth adding only if the visual vocabulary remains small and reusable.

Prefer:

- a small number of robot frame silhouettes with module variations;
- simple animation states such as travel, idle/scan, attack, hit, interact, disabled, and retreat;
- reusable effects rather than bespoke combat animation;
- modular terrain and structure silhouettes rather than unique levels;
- presentation stages and scripted placement instead of tactical pathfinding;
- visual differences between strata created largely through background shapes, effects, and environment combinations.

The SCADA screen remains the calm diagnostic view. The Mission Monitor becomes the place where continuous motion is expected and where the consequences of planning are visible.

## 9. Later Enhancement

- **The picture holds everybody** (2026-12-31, `docs/superpowers/specs/2026-12-31-trip-camera-design.md`). On the way out it is about the craft's station. As the craft arrives it opens to the craft and all there is at the site, the rocks or the ship and its drones, and after that it only widens, gently, when a bot or a drone comes near its edge, up to twice its height. It never closes in again and never goes with one bot. It is worked out from what has happened and never from what will, so a replay is framed as the trip was seen and gives nothing away. The corridor has one bot, and its camera stays with it.
  - **A pad's card shows the same whole trip small**, with the bots as bright dots and the drones as red ones, a step every second and a half and never in motion.
  - **The craft is half there** (2026-12-31, `docs/superpowers/specs/2026-12-31-craft-half-there-design.md`; World Rules §4.2). At every open site it is one dimmed hull that stands still, with a faint echo drifting behind it. Its ring and corner lights stay bright, since they are where the bots cross. The corridor's craft shows less: two faint copies and no ring.
  - **The bots are drawn closer** (2027-01-01, `docs/superpowers/specs/2027-01-01-bots-drawn-closer-design.md`). From 32 pixels across, a miner and a fighter are line art over a dark solid body, and a fighter carries the gun that is fitted. Smaller, they are the plain silhouettes they were. A fighter's engine burns as hard as the simulation pushes it.
  - A rock's weight stays readable however wide the picture is; of two that want one place the heavier rock's stays.
- Mission replay is built: any trip that is home can be played again from its line in the event log (`docs/superpowers/specs/2026-12-23-mission-replay-design.md`). A trip can be simulated too (`docs/superpowers/specs/2026-12-27-trip-simulation-and-analysis-design.md`, step 1, built): the vessel's computer flies virtual copies of the player's bots over a field a past trip found, and the result plays here as a replay that says SIMULATION in its header and in its row of controls, with the trip as flown beside it in its report. A replay also names the rule behind a bot's move (step 3 of issue #115, built), below.
- **A replay has a lane for each bot** (the same spec, Decisions 13 to 15, step 2, built; `docs/art/trip-simulation/`, look A). Under the picture of a trip to a rock field, a flown one's replay and a simulation's alike, each bot of the trip has a flat bar to the scale of the scrub bar under it, so the moment on screen is one line down every lane.
  - **A lane says where the bot's time went**, in six kinds of span: flying, cutting, unloading, waiting, holding cargo and idle. The first three are the bot's moves as the trip flew them. A bot that stands is *waiting* while the report counts a wait for it (no rock matched its target), else *holding cargo* if it has any aboard, else *idle*; waiting is asked first, so a bot that waits with cargo aboard waits. A waiting span is exactly as long as the report's `WAITED n S` for it. `HELD CARGO n S` in the report is a sum over a bot's several stands and may include its waits, so no one span has that length. A lane covers the work only; the way out and the way home are one plain span across all lanes. A kind is told by its tone, the legend beside the lanes names the kinds that trip has, and a span's tooltip is its kind and length.
  - **A mark is a line of the report on the lane it is about**: a pip at its moment, on the lane of each bot the line names. Its tooltip is the line. A line about no one moment (`THE HOLD IS FULL`, a simulation's comparison) has no mark.
  - **A press moves the replay.** On a lane it goes to that place as the scrub bar would, playing or paused as it was. On a mark, or on a line of the report that is about a moment, which is drawn as a link, it goes to that moment exactly and pauses there.
  - **`REPLAYED UNDER NEWER RULES`** stands in the row of controls and in the picture's header when the replay comes out at another length than the trip really took. A replay is worked out again with the game's rules as they are today, so a trip flown before a site, a bot or a program's meaning was changed may replay as a trip that never happened; the mark says the lanes and the report are today's reading. It compares lengths only: a change that moves what a trip did and leaves its length alone is not caught. A simulation never wears it, since it docked nowhere.
  - The lanes are shown whole or not at all: where the console is too short for the picture to keep its room over them, none is shown and the replay looks as it did. A trip with no run, an investigation's, has none. A pad's live feed has none, and its report's lines are not links.
  - The lanes are not mining's alone: a later mode with other kinds of span draws on the same lanes.
  - **A fight is the first of them** (2026-12-28, drone swarm spec, Decision 16). It adds four kinds of span, fighting, loading scrap, down and a drone's patrolling, and a lane for each drone under the bots', `DRONE 1` and on. A break and a fall are marks at their moment; a drone's fall is marked on its own lane and on the lane of the bot that felled it. A drone's lane may be picked, and the drone is then marked in the picture.
- **A replay says what a bot is doing and which rule made it so** (the same spec, Decisions 16 and 17, step 3, built; `docs/art/trip-simulation/`, variant A, the owner's choice). Under the lanes stands one line, as wide as the view: the bot's name, what it is doing, and the cause, as in `HM-K8 · FLYING TO ROCK 5 · FIND: sort by distance low first, first of 8`. It is there for every moment of the work and empty in transit and at the end.
  - **The bot is the one the player pressed, and before any press the first one out.** A press on a lane or on a mark picks that lane's bot as it moves the replay; a press on a bot's name picks it and moves nothing, so another bot can be asked about at the moment on screen. The bot the sentence is about has its name lit behind a pointer, and a bot that was picked stands in four corner brackets in the picture. The camera does not go to it: everybody is in the frame already. A pick lasts until the replay is closed.
  - **The cause is the decision in force, named as the program names it.** A pick names its rule, the line that ordered the rocks and how many it chose among (`FIND: sort by distance low first, first of 12`), and stays the cause while the bot keeps that target. A pick that found nothing names the stage that refused the rocks left (`FIND: where locks < 1 refused all 4 rocks left`), which is why a bot waits. A flight home names the rule and the condition that sent it (`GO HOME: if this carries cargo`), or says the craft called the bot back and why (`THE CRAFT RECALLED IT: THE HOLD IS FULL`). A rule's line is printed in the words the program editor prints it in.
  - **Nothing is guessed.** The cause is recorded by the kernel as it flies the trip again for the replay, by the same code that decides, and the sentence is shown only when that flight is the very trip being played. A simulation's sentences are about its virtual bots and the programs they flew.
  - **At the log's VERBOSE level the rocks the pick weighed are listed** over the foot of the picture, where the report stands at a trip's end: when the decision was made, then one row for each rock with its distance, its locks, its load and what became of it, its place in the order or the stage that refused it. Where the picture is too short for every row, the last cell says how many rocks are left out.
  - **In a fight a number is called what it is** (2026-12-28): `HM-K8 · FIGHTING DRONE 2 · FIGHT: sort by distance low first, first of 3`, and a flight home names the question that sent it, `GO HOME: if armour is < 30 %`. A drone's sentence says what it does and never why, `DRONE 1 · FIGHTING HF-K8`, because the drones' program is something to be found later.
  - **A simulated fight is one of twenty** (2026-12-30, `docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decision 6): over the picture stand twenty numbered buttons, one a swarm, coloured by outcome (won, not won, the crew lost), then how the twenty came out beside the crew as flown. A press plays that fight. A console too short for both keeps the buttons and gives up the lanes.
  - **A fight says what a shot lost** (2026-12-30, `docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decision 4). While a bot or a drone fights, its sentence names its last shot at the target it has now, what the shot was for, and what took the rest: `HM-K8 · FIGHTING DRONE 2 · LAST SHOT FOR 20: RANGE TOOK 50 %, TURNING 50 % OF THE REST · FIGHT: sort by distance low first, first of 3`. To ask about a shot is to pick a lane and a moment. Nothing is added to the picture, where a shot that did nothing is already drawn thin.
  - **A fight names the tactic flown, and the rule behind it** (2026-12-30, the same document, Decisions 15 to 18). A bot's sentence says it after its enemy, `HM-K8 · FIGHTING DRONE 2 · CIRCLE BY DODGE · …`, or `HEAD ON, NO RULE SETS ONE`. Where the rule says how far off, so does the sentence: `HEAD ON AT 120 % BY FIGHT` (Decision 11). A drone's names the tactic alone, which anybody could see. A lane's fight stays one span whatever it is flown by. A retreat is a span of its own, `RETREATING FROM DRONE 2`, and its cause is the rule and the question that sent it, `LEAVE: if armour is < 70 %`. Once aboard the bot reads `IDLE AT THE CRAFT · IT RETREATED, AND ITS PROGRAM IS OFF`. The turret of a bot in flight points at the enemy it still has.
  - **A fight says when a bot let its target go** (Decision 22 of the same document). After the new pick's cause stands what it dropped and by which rule, `· DROPPED DRONE 2 BY LET GO`, for as long as that pick stands. At VERBOSE a drone's row says whom it aims at, `AIMS: FRIEND`, where the target asks it. A drone that lets go says nothing of it, as it says nothing of any reason.
  - **A fight that taught something says so** (Decision 20) at the end of its report and before its bill, `FOUND IN THE DRONES' PROGRAM: CIRCLE`. A simulation finds nothing.
  - **A fight's report ends with its bill** (Decision 5 of the same document). After the lines about the fight come what landed, `LANDED 450 KG OF SCRAP`, and what mending what broke will take, `REPAIRING WHAT BROKE TAKES 90 KG OF BASIC METALS`, or `NOTHING TO REPAIR`. A crew that is gone reads `LANDED NOTHING` and `LOST 2 BOTS`. The bill is of what that trip broke, so a bot that left with something broken already takes more to repair than its last trip's bill says. A report too long for its strip keeps its first line and its end and counts the rest, `3 MORE LINES`.
  - **A lane's fight is with one target.** The span ends where the bot or the drone turns to another, and its tooltip names the target: `FIGHTING HM-K8 · 12 S`.
  - The line goes with the lanes: a console too short for them has no sentence and no rows. A trip with no lanes, an investigation's, and a pad's live feed have none.
- Post-MVP: richer visual variety can be considered later if players actually use and enjoy the Mission Monitor.

## 10. Recommendation

Implement the Mission Monitor as a docked, watch-only, left-to-right visualization layer for MVP.

It should look like a remote sensor reconstruction rather than a literal battlefield. The simulation decides what happens; the monitor stages those events with simple silhouettes, movement, formation changes, targets, weapon effects, and branch-change logging.

This gives Dimenship a visually active counterpart to the deliberately calm SCADA interface without introducing tactical simulation, direct control, or a large environment/animation asset burden.
