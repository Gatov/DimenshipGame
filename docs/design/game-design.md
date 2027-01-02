# Dimenship

## Game Design Document Foundation

**Version 0.9.4 - PC / Steam - Operational Time + SCADA Vessel Schematic + Production Layer**

| | |
|---|---|
| **Document Purpose** | Updated foundation GDD. Reframes the vessel/base layer as a SCADA-like operational schematic: diagnostic, readable, and navigational; not a freeform base-builder and not the primary planning control. |
| **Target Platform** | PC first, Steam distribution. Mouse/keyboard primary. Controller support optional and not MVP-critical. |
| **Business Model** | Premium or Free Demo + Premium Unlock. No ads. No microtransactions. |
| **Core Mode** | Single-player deterministic strategy with autonomous missions, operational-time simulation, storyline-driven progression, and SCADA-style vessel supervision. |
| **Campaign Frame** | Fugitive investigation: reconstruct a fabricated murder case through autonomous strata operations, witness discovery, contradiction analysis, and final return to Native Strata. |
| **Technical Direction** | C# .NET 10 simulation core. UI/engine layer remains replaceable. Deterministic, serializable, testable simulation state. |
| **Version** | 0.9.4. The file name carries no version; §15 records each one, and a change that moves it updates this row. |
| **Last Updated** | 2027-01-02 |

> **Design shift in v0.9**  
> The production layer is named. The schematic shows only the facilities a player can meaningfully schedule, prioritize, automate, or optimize — Mission Docks, Resource Storage, Matter Reactors, Factories. Everything else the vessel runs, including the Power Core and the Stabilization Array, is a state card rather than a node. Missions recover Matter Mix rather than a dozen separate ores, and reactors separate it under selectable processing modes. See §5.8 and §5.9.

> **Design shift in v0.8**  
> Classical base-building remains out of scope. The vessel is shown through a blueprint / SCADA-like schematic that displays facility state, utilization, line load, transport capacity, energy pressure, bottlenecks, alerts, and quest-readiness dependencies. The schematic supports inspection and quick navigation to detailed management pages. It does not become a freeform facility-placement game or a graph-based planning editor.

## Contents

1. High Concept
2. v0.8 Design Decision
3. Preserved Identity
4. Core Gameplay Loop
5. Vessel SCADA Schematic (5.8 Production Facilities and Material Flow, 5.9 Passive Systems and Emergency Recovery, 5.10 Equipment, Salvage and Facility Upgrades, 5.11 The Unfinished Vessel, 5.12 The Craft and Its Pad, 5.13 Bots Are Individuals)
6. Base Layer Without Base-Building
7. Core Systems Impact
8. UX / UI Information Architecture
9. Quest and Readiness Integration
10. MVP Scope Update
11. Technical Foundation - C# .NET 10
12. Balancing and Telemetry Principles
13. Risks and Mitigations
14. Open Questions
15. Revision Notes
16. Appendix A - Glossary Updates

## 1. High Concept

Dimenship is a PC-first deterministic systems strategy game in which the player operates a dimensional vessel from a remote refuge stratum and dispatches autonomous robot teams into parallel dimensional strata. The player is a fugitive researcher framed for murder by fabricated physical evidence, manipulated records, and AI-processed administrative judgement. Direct action is impossible. Survival and vindication depend on planning, infrastructure, robot doctrines, resource logistics, equipment readiness, and analytical reconstruction. How the strata, their clocks and the craft's pull work is written in `docs/design/world-rules.md`, which wins on how the world works as this document wins on vocabulary.

The PC version uses operational time. Missions, production, refits, research, analysis, verification, and vessel processes advance while the simulation is running. The player can pause at 0x to analyze and configure, then run the vessel at 1x, 2x, or 4x to observe system behavior. The player still does not directly control robots in the field; the player designs systems that operate independently and return with logs, evidence, resources, and failure data.

v0.8 clarifies the vessel/base layer. Dimenship should not become a classical base-builder. The vessel is represented as a SCADA-like operational schematic: a readable blueprint display showing facility performance, transport lines, energy load, throughput, bottlenecks, blocked states, alerts, and quest-readiness dependencies. The schematic is primarily informational and diagnostic. Production is queued in the inspector beside the schematic, at the facility that makes it; other planning remains in dedicated screens such as Robotics, Energy, Storage, Research, Strata, Reports, and Case Board.

> **Positioning statement**  
> Dimenship on PC is an engineering control-room strategy game framed as a multidimensional murder investigation. It is not an idle clicker, action combat game, factory-placement game, or colony base-builder. It rewards readable systems, robust automation, and evidence reasoning.

> **What combat is here, and what it is not** (the owner, 2026-12-27)  
> A fight is a trip like any other: settled whole at its launch, flown by the bots' own programs, and read afterwards. It is won by what a bot is fitted with, by which bots fly together and by the programs they keep. The player never steers a bot, never pauses a fight to give an order, and never waits on a roll: a shot does the damage that is to be expected of it, so the same crew at the same place always ends the same way and loading a save changes nothing. A lost fight says what broke, when and to whom, and which rule our bot was following. §5.13 says how.

## 2. v0.8 Design Decision

The team considered whether to add a base-building aspect. The updated decision is to avoid a full base-building genre layer and instead present the vessel as a blueprint / SCADA-like graph. This graph shows how the vessel is performing. It is also a navigation hub into dedicated management screens.

| Question | v0.8 Direction | Reason |
|---|---|---|
| Should the player place rooms or facilities? | No for MVP and likely no for core game. | Room placement would add a second genre, require more assets, and shift attention away from planning, automation, and investigation. |
| Should the vessel be visible? | Yes, as a SCADA-like schematic. | PC players benefit from a strong operational overview and visual system presence. |
| Should the schematic be the main planning control? | No. | The schematic diagnoses and navigates. Detailed planning belongs in dedicated pages with enough room for queues, priorities, doctrines, tables, logs, and contradiction explanations. |
| Should the schematic support interaction? | Yes, lightly. | Click-to-inspect, click-through navigation, filters, pinned warnings, dependency highlighting, and alert acknowledgement are useful without making the graph a full editor. |
| Should the graph have gameplay value? | Yes, through telemetry. | It must show state, cause, bottlenecks, readiness blockers, and TimeFlow-relevant risks, not just decorative status lights. |

## 3. Preserved Identity

- Autonomous systems remain central: robots execute doctrines; the player does not manually pilot them.
- Operational time remains central: the player runs, pauses, accelerates, observes, and revises the simulation during an active PC session.
- Determinism remains central: identical inputs should produce identical outcomes, including mission events, production results, bottlenecks, and AI estimates.
- Failure remains informative: poor preparation costs energy, damage, operational time, missed opportunity, weak evidence, or a robot crew and the cargo it had loaded (§5.12), but produces actionable telemetry.
- Investigation remains systems play: truth is reconstructed from contradictions, leads, witness candidates, verification questions, and cross-stratum comparison.
- Optimization supports the story: optimization improves readiness, stability, autonomy, and evidence yield, but generic efficiency targets are not the quest spine.
- Control-room readability remains a pillar: dashboards, timeline lanes, logs, charts, inspectors, and the SCADA vessel schematic must expose state and cause.

## 4. Core Gameplay Loop

1. Pause at 0x and review the dashboard, SCADA schematic, current case objectives, blocked processes, robot damage, energy status, active missions, and alerts.
2. Read reports and drill into telemetry, contradiction notes, witness leads, process bottlenecks, combat hazards, or doctrine behavior.
3. Use the SCADA schematic to identify where the vessel is underperforming: low utilization, saturated lines, storage pressure, power limits, or blocked evidence flow.
4. Jump from schematic nodes or lines to detailed management screens. Revise production priorities, refits, doctrine rules, resource reservations, power budgets, research queues, or mission preparation.
5. Deploy autonomous missions or story operations by selecting stratum, mission template, robot group, doctrine preset, route, equipment package, and investigation focus.
6. Run operational time at 1x, 2x, or 4x. Watch telemetry, throughput, alerts, mission progress, process lanes, and case discoveries.
7. Respond only to meaningful interruptions: severe damage, anomaly detection, quest-critical findings, cascading system failure, or configured alert thresholds.
8. Pause again to revise systems and continue the story.

| TimeFlow | Player Experience | SCADA Behavior |
|---|---|---|
| 0x | Analysis pause. No simulation advancement. Full inspection and editing. | Full schematic detail, all overlays available, dependency tracing available, no live state changes. |
| 1x | Active monitoring with full telemetry. | Animated line flow, node utilization, live alerts, bottleneck changes, mission readiness changes. |
| 2x | Accelerated supervision with summarized events. | Minor state changes grouped. Warnings and trend changes remain visible. |
| 4x | Routine compression for trusted systems. | Only major alerts, anomalies, configured thresholds, and quest-critical changes interrupt the player. |

## 5. Vessel SCADA Schematic

The Vessel SCADA Schematic is a fixed or authored blueprint-like graph representing the operational state of the dimensional vessel. It is inspired by Supervisory Control and Data Acquisition displays, but it does not need to simulate industrial SCADA with strict realism. Its design purpose is readability: show what is running, what is blocked, what is overloaded, what is underperforming, and what matters to the current story operation.

### 5.1 Primary Purpose

- Provide an at-a-glance operational overview of the vessel.
- Expose bottlenecks and root causes without forcing the player to open every report.
- Make operational time visually legible through live utilization and line-load changes.
- Connect abstract systems to a concrete vessel representation.
- Serve as quick navigation to detailed management pages.
- Highlight systems relevant to current quest readiness and blocked story operations.

### 5.2 What the Schematic Shows

| Element | Examples | Displayed State |
|---|---|---|
| Facility node | Mission Dock, Resource Storage, Matter Reactor, Factory — the schedulable set of §5.8, and nothing else | Idle, active, blocked, degraded, overloaded, damaged, starved, waiting for input, blocked, under maintenance. |
| Transport line | Materials line, energy conduit, data/evidence channel, drone deployment path, stabilization link | Current load, capacity, congestion, interruptions, priority pressure, criticality, risk of overflow or degradation. |
| Performance metric | Factory utilization, reactor load, storage fullness, analysis queue, repair throughput | Percent utilization with reason: resource shortage, power cap, storage full, facility busy, compute deferred, safety lock. |
| Alert marker | Critical damage, line saturation, storage overflow, energy brownout, evidence degradation, quest blocker | Severity, affected systems, root cause, suggested detailed page. |
| Quest dependency highlight | Required module, drone group, evidence chain, stabilization route, verification channel | Ready, blocked, risky, unknown, missing prerequisite, needs survey, insufficient capacity. |

### 5.3 What the Schematic Does Not Do

- It does not provide freeform facility placement.
- It does not require the player to draw transport routes in MVP.
- It does not replace the scheduler, production queue, robotics editor, doctrine editor, research queue, storage screen, or case board.
- It does not become a programming surface for automation logic.
- It does not force the player to micromanage line routing during normal play.
- It does not introduce workers, room interiors, pathfinding, decoration, or base-defense gameplay.

### 5.4 Interaction Model

| Interaction | Allowed in MVP? | Purpose |
|---|---|---|
| Click facility node | Yes | Open inspector for selected system. |
| Double-click or button from inspector | Yes | Navigate to the detailed management page. |
| Click transport line | Yes | Inspect throughput, load, blocked cycles, recent interruptions, and affected queues. |
| Filter overlay | Yes | Switch between energy, materials, data/evidence, drones, and stabilization views. |
| Highlight dependency chain | Yes | Show why a selected quest, process, or facility is blocked. |
| Acknowledge or pin warning | Yes | Manage player attention without hiding unresolved problems. |
| Place, rank or hold orders directly on graph | No for MVP | Use the inspector beside it instead: a facility's queue, where its work is ordered, and the ORDERS list with nothing selected, one ranking for the vessel, where every order is ranked, held and cancelled. There are no production priorities; an order's rank decides what is made first. |
| Draw new lines or move facilities | No | Avoid graph-editor scope and layout complexity. |
| Edit robot doctrines on graph | No | Use Robotics / Doctrine page instead. |

### 5.5 Required Diagnostic Quality

The schematic must show cause, not only state. A weak version says “Factory 70%”. A useful version says “Factory 70% because refined alloy supply is intermittent; root cause: refinery output reserved by Stabilizer upgrade; affected: Breach Drone Refit and Guarded Archive Access.”

> **Design rule**  
> Every serious warning on the SCADA schematic should answer three questions: What is wrong? Why is it happening? Where can the player fix it?

### 5.6 Example Node Inspector

| Field | Example Value |
|---|---|
| Selected system | Fabricator Alpha |
| Status | Active, underperforming |
| Utilization | 70% |
| Primary bottleneck | Refined alloy shortage |
| Input wait time | 31% of recent operational window |
| Power throttling | 0% |
| Output blocked | 4% |
| Current job | Drone Armor Plate x3 |
| Affected operations | Breach Drone Refit; Quest Operation: Guarded Archive Access |
| Suggested page | The facility's queue in the inspector |

### 5.7 Visual Language

- Blueprint base style: thin lines, schematic silhouettes, grid or hull-outline background, subdued colors, high contrast alerts.
- Animated pulses show flow direction and approximate throughput during active TimeFlow.
- Line thickness, saturation, pulse rate, or segmented markers communicate load and capacity pressure.
- Nodes show utilization ring or bar, blocked-state icon, severity marker, and current task abbreviation.
- Layer toggles prevent visual spaghetti. The player should never be forced to read every line at once.
- The Case Board should use a different visual language from the Vessel Schematic to avoid confusing investigation nodes with vessel systems.

### 5.8 Production Facilities and Material Flow

> **Design rule**  
> The operational schematic shows only facilities the player can meaningfully schedule, prioritize, automate, or optimize. Passive vessel systems are shown as compact state cards instead of graph nodes.

| Facility | Purpose | Optimization / Automation | Scale |
|---|---|---|---|
| Mission Dock | Receives expedition cargo and stages outbound missions. | Dock queue; launch/recovery priority; storage-block handling. | 1-3 |
| Resource Storage | Single shared buffer for raw, refined and manufactured resources. Every input a room uses comes from it, and every output goes back to it, except bots, which go to the hangar. | Capacity; what to eject when it fills; which task the stock is set aside for. | 1 global |
| Matter Reactor | Separates/converts recovered Matter Mix into standardized resources, and recycles Scrap when asked. Distinct from the Power Core. | The program: what comes first, and from which source; stock the player orders in it; yield vs effort. | 1-3 |
| Factory | Builds components, robot frames/modules, bulkheads, construction units, equipment and facility upgrades. | The program: what it makes, how much at a time and what it loads; which factory an order goes to; order rank. | 1-4 |
| Emergency Dust Collector | Passive collection of void dust round the vessel. See §5.9. | None. It is not an automation node and cannot be disabled by player programs. | 1, passive |

The extractor is listed here so the vessel's material sources are readable in one place, and it is the one entry in this table that the player does not schedule. It appears on the schematic as a read-only source; every other passive system stays a state card.

**Resource model.** Expeditions recover **Matter Mix** with a composition profile determined by the site/stratum, rather than many individual ores. Matter Reactors use selectable processing modes to favor particular outputs; processing time, energy use and yield create the optimization tradeoff.

**MISSIONS -> DOCKS -> STORAGE -> MATTER REACTORS -> STORAGE -> FACTORIES -> STORAGE / MISSION LOADOUTS**

Standard reactor outputs:

- **Basic Metals** - frames/structure
- **Rare Metals** - advanced mechanisms/weapons
- **Technical Materials** - electronics, sensors and precision components
- **Chemical Feedstock** - polymers, batteries, coolants and consumables
- **Phase Materials** - dimensional and other high-tier technology

One shared Resource Storage sits between every stage. A room never draws from another room; docks connect to storage and to nothing else. Every good a recipe uses is an ordinary stored good, so a **Bulkhead** (`bulkhead`) is one Factory run of 800 kg of Basic Metals and four Components. The only goods storage never holds are bots, which live in the hangar.

**Facilities run programs.** The player gives **orders**, each one task in one facility. Each Factory, Matter Reactor and Launch Pad runs a short **program** the player can read, change and write, and each kind of facility has programs of its own. Factories and reactors, which make things, are also called *rooms*. The rules are in `docs/superpowers/specs/2026-12-16-room-programs-design.md`, `docs/superpowers/specs/2026-12-18-reactor-program-design.md`, `docs/superpowers/specs/2026-12-18-facility-programs-design.md`, which holds the words programs are written in, and `docs/superpowers/specs/2026-12-25-tasks-book-their-material-design.md`, which says what an order is and what a need is; in brief:

- **A program is a list of named rules** (`docs/superpowers/specs/2026-12-21-named-rules-design.md`). A rule has a name the player gives it and a small tree of `if` and `else`, and no kind: what it may hold is what the facility's type can do. A factory's or a reactor's lines choose what to make while the facility has no job (the next **queued work**, or a product and a number of batches) and load for that job; a pad's unload it. Every rule runs top to bottom once a cycle, like statements: **a later line that sets the job, the load or the target overwrites an earlier one**, and **`exit`** ends the run for that cycle, so the order of the lines is the priority and an `exit` is how a rule says "this, and nothing below". A job already started is never interrupted. `min(need, 10)` makes what is needed and no more than ten batches; a plain number makes that many whatever is needed, which is how a player keeps a stock. A program speaks only of the facility running it and never names another.
- **A facility has one job at a time, and it starts with its load.** Until then it is chosen again all the time. Once loaded, a job is finished.
- **A program's job line makes a task of its own.** `job = Components, min(need, 5)` gives the facility a task that books material and asks for what it lacks as the player's does. It lasts as long as the line still asks for it, so one made for a need goes when nothing needs it. A later line may set another job and leave it standing: that is how one factory holds the Modules it cannot start yet while it makes the Components for them. `job lacks material` is how a program notices that its job cannot start and turns to what is missing.
- **The player writes programs.** A shipped program is read but not changed. The player clones it, renames the clone, edits it and sets it on any facility of its kind; a change reaches every facility running it. A program with no rules does nothing, which is what a Launch Pad starts with: the player presses UNLOAD until they give it a rule that does.
- **Bots run programs too** (`docs/superpowers/specs/2026-12-20-mining-bot-programs-design.md`). A bot's program is for a tool's purpose, mining today, whatever frame the tool is on, and runs the same way: `if this carries cargo` / `return to craft` / `exit`, then `if this has no target` / `target = rock`, `sort by distance low first`. `return to craft` drops the target, a target line below picks again, and a pick that finds nothing leaves the bot where the lines above left it, so a rule below can send it home; **a held target holds** until its rock is gone or a return drops it. A bot can ask how full it is: `if cargo is >= 100 % full` in place of `if this carries cargo` keeps it out among the rocks until it has a whole load (`docs/superpowers/specs/2026-12-23-seeded-rock-field-design.md`). **A target is a kind and the stages that pick one** (`docs/superpowers/specs/2026-12-21-target-picker-design.md`): `target = rock` names the kind (rock today; enemy, friend, gas and salvage when the sites that have them come), then **where** stages filter (`where load > 1,000 kg`, `where locks < 1`) and **sort by** stages order (`sort by locks low first`), read top to bottom, each sort breaking only the ties of those above; the first thing left is the target, the lower number when keys are equal, and none when nothing is left. Every kind has **distance** from the bot and **locks**, the other bots that target the thing; a kind adds its own properties, numbers or tags. `sort by locks low first` above `sort by distance low first` sends a second bot to a free rock. Each bay of the craft flies the program its bot keeps, which the player changes on the bot's card in Robotics, from its bay on the launch screen, or for every bot of a purpose on the Programs screen. **Nearest Rock** ships. The program that spreads the crew out is not shipped: the campaign has the player write it. A trip flies the programs it launched with, even if the player edits them while it is away.
- **An order is one task**: an amount of one product, by one recipe, in one facility. The player asks for any whole number of pieces or kilograms and gets that amount. It plans no parts. MAKE HERE makes the whole amount in the facility shown; BUILD, ASSEMBLE and ORDER BULKHEADS count what storage has free of the goal first, and go to the factory expected to finish soonest. Before the press the screen lists what the task takes, and for each thing whether it is `IN STORAGE`, `BEING MADE` or `NOBODY IS MAKING THEM`. None of it stops the order.
- **Every task books what it takes the moment it appears.** Storage's stock is handed out from the top of the ranking down: what a task gets is **set aside** for it, and what it does not get is a **need**. Moving an order up gives it the stock of those below. A task that ends, is cancelled or is held frees what it had. A program's task gets its material just before the first task that lacks what it makes.
- **Need is what every task lacks, less what is being made or on its way.** A facility whose program answers a need makes it, though neither program knows of the other. Reactors run on it: **Basic Reactor**, the starting program, takes what is queued first and then makes Basic Metals and Technical Materials, in that order, at most ten batches at a time and never more than is needed, from Matter Mix while storage has a run of it and metals from Void Dust otherwise. The order of its lines is its priority. What it makes for a need belongs to nobody.
- **The starting programs stop at a task they cannot start, on purpose.** A factory on one makes what is queued and nothing else, so an order for Bulkheads with no Components aboard waits, and says that nobody is making them. The way out is the player's: queue the Components above the Bulkheads, or write a program that makes them. No shipped program does; how a player comes by one is still to be designed.
- **The player can order a stock.** An order for something a reactor makes means *make that much more*, from the source and in the reactor the player picks. It is a manual instruction: the order keeps its source and waits for it, where a program chooses for itself. Basic Reactor works on it before any need, and waits on it when its source is not aboard.
- **Orders have a rank.** Orders form one list; a new one joins at the bottom and the player moves them up and down. A facility's next queued work is the first unfinished order it has that is not held. It never skips one: a room whose first task lacks material **waits and says why**. The load in hand always finishes first, and changing recipe costs a 60-tick changeover.
- **A room calls its materials from storage, a load at a time.** A *load* is what a job brings before it starts, and a *kit* is the material of one of its runs. **Basic**, every factory's starting program, takes queued work one full run at a time; **Full Load** takes all of the queued work that fits. Kits travel one after another on the fastest built line, so the first run starts when the first kit is in. A room calls only what is set aside for its own task, so a load is never half another room's.
- **A run makes as much as it is asked for** (`docs/superpowers/specs/2026-12-27-batch-size-from-energy-design.md`). It takes a fixed time, 8 seconds in a factory and a reactor, and makes anything from one piece to a **full run**, which is worked out: the energy the machine delivers in a run over the energy one piece takes. So a full run is 16 Components, 4 Robot Modules, one Bulkhead or 50 kg of Basic Metals, and a thing that takes more than a run's energy is made one at a time and takes longer. A small run wastes time and nothing else: material and power are taken only for what is made. An order for 20 Components is a run of 16 and one of 4. Sizes in a program are pieces and kilograms, or full runs. A facility **waits** for the material of the run it was asked for, and never makes a smaller one by itself.
- **A room can never choke.** A call is never larger than fits beside what is in the room, what is on its way and one run's output, and whatever the load in hand does not need goes back to storage. Changing a room's program takes effect at its next job.
- **Storage can still fill, and then it blocks.** No space is kept back for anyone, and rooms, pads and the extractor wait and say `STORAGE FULL`. The player can **eject** any item in storage, Scrap included, in an amount they choose, with two presses; it is gone for good. Goods a room has called and its line has not loaded stay protected; stock a task has only booked can go, and is then needed again. Refining Matter Mix into Basic Metals in a free reactor also frees most of the space it took. Planning warns before approval when an order would overfill storage (`WILL OVERFILL STORAGE`).
- **Storage says whose its stock is.** Free is what is present less what is set aside, and the storage lists what is set aside and for which task (`BULKHEADS #2`, `BY PROGRAM · FACTORY ALPHA`). A room that comes up short says whether help is coming (`NEEDS 2 COMPONENTS · NOBODY IS MAKING THEM`, `· BEING MADE`, `· ON THE WAY`). Stock can sit booked for a task that waits for something else, and a task queued below it waits for that stock. No rule protects the player from poor planning.
- **Some orders end outside storage.** Bulkheads and construction units go to an unbuilt slot, a bot to the hangar. A slot is never sent more bulkheads than its space still needs. An order for more construction units than a slot still needs, or for a unit of another facility's kind, is refused when it is placed, and the refusal says which slot, what it still needs and what was asked. A bot is refused when the hangar has no place left once the bots away and the bots other orders will make are counted. A pad's hold is unloaded when the player presses UNLOAD, or when the pad's program says to.
- **An order is never edited.** Its quantity, rooms and recipes are fixed at approval, and a job cannot move to another room. The player cancels and orders again. **Holding** an order loses nothing: the run in hand finishes and the rest of its load goes back. **Cancelling** returns every unused material to storage and sends finished goods home, and the **factory run being made stops and becomes Scrap** of its inputs' weight. A reactor's run in progress finishes instead, since its product is a raw material storage always takes.
- **Scrap** is stored and has one use: a Matter Reactor recycles it into Basic Metals, 80 kg into 72 kg, so **90% comes back**. It is an ordinary order the player gives by name; planning never chooses that recipe by itself.
- **Every room says how its time goes**: the share of recent time it spent working, idle with nothing to do, waiting for delivery, changing over, missing material, blocked by full storage, without power, or with only held orders.

Programs for bots in this language, words found on missions and rules that load while a facility works are later projects. A program is data the kernel reads, shipped or the player's, so what the player reads is what runs.

### 5.9 Passive Systems and Emergency Recovery

**State-card systems.** Power Core, Stabilization Array, drives, research systems and similar passive/support systems are not shown as optimization nodes. Their current state, capacity and warnings are exposed through bars/text and relevant dedicated screens.

**Central Computing.** The vessel's computer is one of these, with a card of its own on the schematic beside the Power Core. It is there from the start. Its card says how busy it is and what it offers, and its panel holds one command for each service: a Simulation of a trip, and Research, which scans for sites. **Simulation** (§5.12) can be pressed once a trip is home from a rock field or a fight, and until then it is disabled and says why. No line reaches the computer and no program can name it.

**The computer has a limit, counted in micro-cores** (`docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md`). A micro-core is an abstract unit, chosen so that a small program can matter. The numbers are placeholders, in `docs/design/balance.md`.

- **What uses them.** Every built facility takes a few to stand and more while it works. Its program takes a little for each step, whether it works or not, so a lean program is worth writing. An open simulation takes a set number, and so does a scan while it works. What is in use is counted as it is now, and nothing is reserved.
- **What waits.** A Factory or a Matter Reactor that has its material and not the micro-cores to start waits, and says so: `WAITING FOR MICRO-CORES`. They start in the order they began to wait. What has started is never stopped, and one of them may always work, so nothing can stop all production. The Emergency Dust Collector never waits.
- **A simulation holds its micro-cores from SIMULATE until the player closes it**, and takes no game time. SIMULATE is off while they are not free, and says how many it needs and how many are free. It does not queue.
- **Its power follows its use**: a little to be on, and more for each micro-core in use.
- **The card has a chart of the last ten minutes**, beside what is in use now, what the machine has and what it draws. The panel says how much goes to facilities, to programs, to a simulation and to research, and a facility's inspector says what it and its program take.

**Research is a scan for a site** (`docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md`). The player starts it on the computer's panel, SCAN FOR SITES, and it finds a place to go: the Ship Wreck, the first place to fight. One runs at a time, it always finds something, and it cannot be stopped.

- **It works only with micro-cores nobody else needs.** While a facility, a program or an open simulation has them it stands still, says so and keeps what it has done. So nothing ever waits for a scan.
- **What it finds is a Location, good for one trip and for a limited time**, which each site sets for itself. The launch takes it, and one called back while preparing gives it back. Out of date, it stops new launches and nothing else: a craft already launched flies its trip. The vessel holds one, and the next scan's takes its place.
- **The screens show how long it is still good for, and then that its coordinates are obsolete.** They show no danger and no precision, since no jump is ever made riskier. Why coordinates go stale is World Rules §4.4.
- **In a campaign the story opens it**, after the miners' lessons. Without story locks it is there from the start.

> **Direction, not designed (the owner, 2026-12-27)**  
> **Resource Storage is to have a program of its own**, which makes tasks out of need: it starts with one rule, for Components, one run at a time, and the player adds the rest. Whether the vessel then has one queue in place of a queue at each facility is still open, and so is any rule that assigns jobs. A bigger computer is to be a way to more micro-cores, and will take more power. Each needs a spec of its own.

**Emergency Dust Collector.** One passive collector continuously sweeps **void dust**, the fine matter that drifts between a stratum's fragments, at a very low rate. A Matter Reactor can separate Basic Metals out of it in an intentionally inefficient **emergency separation** to recreate enough low-tier material for a minimal expedition-capable robot. It separates what the dust holds and makes no element: until 2026-12-22 the source was hydrogen and the process synthesis, which a reactor could not do without nuclear fusion, so the words changed and the rule and its numbers did not (the content ids still say `hydrogen`, `hydrogen_extractor` and `synthesize_basic`, because saves name them). Rare and Phase resources remain expedition-dependent. The collector is not part of the automation graph and cannot be disabled by player programs.

> **Recovery invariant**  
> From any recoverable game state, operational time + energy + the void dust source must provide a path back to basic expedition capability.

How far that path reaches is a limit of the design, not an accident. Emergency separation leads back to one miner in about 75 to 90 game minutes: the collector gathers the dust, which is most of that time, and the reactor and the factory then make the metal and the bot. It does not lead back to a Launch Pad in any reasonable time, because a pad's metal would take about 25 game hours. A player who spent the opening metal before the first pad would have to restart, but there is little else to spend it on, because no other slot's space is prepared at the start. The owner judged that enough (2026-12-22), so the opening is not protected as a kit of the pad's parts, as the review of 2026-12-21 proposed; and early in the game a restart costs only the opening minutes. A reactor turns to the dust by itself whenever metal is needed and storage has no Matter Mix for a run, a miner away included, so there is no emergency button to press; the player orders the miner and the order finishes on its own.

### 5.10 Equipment, Salvage and Facility Upgrades

Progression is expressed through equipment, facility upgrades and the completion of an unfinished vessel (§5.11). All three use the production layer already described; none introduces a parallel system.

> **Design rule**  
> A fitted module is an item occupying a socket. A robot's loadout and a facility's upgrade sockets are storage locations, and a machine's effective work rate, capacity and capability come from what its sockets currently hold.

> **For bots, as built (2026-12-25)**  
> §5.13 wins for bots where it differs from this section, which still holds for facilities and for salvage, neither built. A bot's socket is a place in its build and not a storage, and a fitting is never an item on its own: a refit is one order in one factory, which takes the material of the new parts. **Scrap stands in for salvage**: a part taken out leaves as Scrap as heavy as the material it was built from, which a reactor recycles at a loss, so the conservation invariant below holds. A part broken in a fight is replaced by the same refit, and its remains are Scrap too; Scrap is also all a fight brings home for now.

The consequence is that fitting and removing equipment are material movements, not separate mechanics. A part is always somewhere the player can see — in a socket, in transit, in a buffer, or consumed — and a machine with an empty socket simply runs at its unequipped rating. Upgrade downtime is therefore visible rather than abstracted.

A part in transit aboard the vessel is never lost. (A failed expedition is the exception: what its craft was carrying is lost, §5.12.) If its destination is not ready — a reactor mid-run, a full buffer — the line holds it at its source until the destination has room, rather than dropping it or diverting it somewhere it does not belong.

**Fitted modules are not stockpiled.** In MVP such a module lives in a socket, in a facility buffer, or in transit between them, and never as a line in Resource Storage. There is no spare-parts inventory: equipment cannot be hoarded, cannot be built in advance of the refit that needs it, and a part once removed has nowhere to sit. Resource Storage stays a materials ledger rather than becoming an equipment manager, and upgrade downtime cannot be softened by preparation. Materials and components are ordinary stored goods and are unaffected by this; it restricts only the things that occupy sockets.

A robot's sockets are reachable only while it is docked at the facility performing the work. This is why a refit requires recall, and it is the reason a deployed robot cannot be reconfigured mid-mission.

**Salvage.** Recycling an obsolete component returns **the materials it was built from, reduced by a recovery fraction**. A part built from 12 Basic Metals, 6 Technical Materials and 2 Rare Metals returns half of each at a 50% recovery. It is the component's own recipe read backwards, so nothing is authored twice and rebalancing a recipe rebalances its salvage in the same edit.

The recovery fraction is per component, so high-tier parts can be made deliberately poor to recover. Small quantities round down and are simply lost, which is why salvaging a part containing a trace of something precious does not return that trace.

Two facilities share the work. The **Factory** that removed the part performs basic disassembly, and the **Matter Reactor** purifies the result into standardized resources. Each does the kind of work it already does: pulling an assembled part apart is factory work, and turning what comes out into clean resources is separation, which §5.8 makes the reactor's role. Because a removed module has nowhere to be stored, removal and recycling are a single flow rather than a choice.

> **Conservation invariant**  
> Recycling is never a source. Because salvage returns a fraction of what a part contained, no sequence of building and recycling can yield more of any resource than was spent, and expedition-exclusive resources come back only from parts already built with them. The build/recycle loop is strictly lossy and can never substitute for an expedition.

This keeps Rare and Phase resources expedition-dependent as §5.9 requires. It is arithmetic rather than balance: there is no exploit made unattractive by its numbers, because there is no exploit.

The material chain of §5.8 therefore has a second inflow, which rejoins it already separated rather than as bulk:

**ROBOT SLOT -> FACTORY (disassembly) -> MATTER REACTOR (purification) -> STORAGE**

**Facility upgrades.** A facility does not travel, so it is upgraded in place. The one part of a facility that does travel is a Mission Dock's craft, and it is upgraded as part of its dock (§5.12). A Factory builds a **specialized construction unit** for the target system, and commissioning that unit installs it into the target's upgrade socket. The cost of an upgrade is therefore Factory occupancy: it appears as node utilization with a named current job, competes against components and mission loadouts for the same rooms in the same ranked list of orders, and is subject to the same energy pressure. Upgrading the vessel means not building something else, which is the intended tension. Constructing a facility that does not yet exist works the same way against an authored empty slot, once that slot's space has been prepared (§5.11); the schematic layout stays fixed, and §5.3's exclusion of freeform placement is unaffected.

### 5.11 The Unfinished Vessel

The Dimenship left in an emergency, before it was finished. The player starts with a vessel that works but is incomplete, and completing it lasts most of the campaign.

- **One job was under way.** The first Launch Pad was being built when the vessel left, and its materials were aboard. The opening hold is barely enough to finish it.
- **Nothing else was started.** Every facility still missing waits for what mining brings back and what the Matter Reactor separates from it.
- **Space comes before construction.** A slot where work never started is not ready to be built in. Its space must be prepared first, and preparing it is expensive.
- **The player chooses the order.** Which space to prepare next depends on the resources at hand and on what the player wants the vessel to do. There is no fixed sequence.
- **Upgrades come first.** An upgrade to a facility the player already has is considerably cheaper than a new facility, and is meant to be the obvious first purchase.

The opening schematic is quieter for it: the player reads the few systems that work, and not the many that do not exist yet. The layout is still fixed, and no facility is placed freely.

> **Proposed, not decided (2026-12-15)**  
> The rules above are the direction. Everything from here to the end of §5.11 is a proposal with first-pass numbers, worked out from the shipped recipes and not yet simulated.

**Three slot states.** *Bare hull*: a faint, empty position with no readings and no lines, whose purpose and price the inspector gives. *Prepared*: today's unbuilt slot, ready for its construction unit. *Built*: a live node with its lines. Preparing a slot also installs the transport lines that serve it.

**Price.** Preparing a slot costs **Bulkheads**, which the opening facilities can make and nothing else consumes. The price rises with each slot prepared, whichever one it is, so the cost falls mainly on Factory time.

A bulkhead is a hull section of about 820 kg, made in one Factory run from 800 kg of Basic Metals and four Components. Matter Mix is counted in kilograms, and a Shallow Rift trip brings 8,000 kg of it, which refines to 1,600 kg of Basic Metals. The bulkhead, metal and expedition columns are the prices in `docs/design/balance.md` (Preparing a slot). The *Factory time, one factory* column is a first-pass figure from before the kilogram economy and has not been re-measured since; the balance document does not carry it.

| Slot prepared | Bulkheads | Metal | Expeditions (8,000 kg Matter Mix each) | Factory time, one factory |
|---|---|---|---|---|
| First | 6 | 4,920 kg | about 3 | 48 min |
| Second | 10 | 8,200 kg | about 5 | 1 h 20 min |
| Third | 16 | 13,120 kg | about 8 | 2 h 10 min |
| Fourth | 24 | 19,680 kg | about 12 | 3 h 10 min |

**Upgrades.** A factory or reactor has one upgrade socket, so its two upgrades are alternatives.

| Upgrade | Effect | Mk1 | Mk2 |
|---|---|---|---|
| Factory | +25% work rate, or half the changeover time | 2 Robot Modules | 5 Robot Modules |
| Matter Reactor | +25% work rate, or +20% yield | 2 Robot Modules | 5 Robot Modules |
| Power Core | +1,000 energy capacity | 2 Robot Modules, 2 Technical Materials | 5 Robot Modules, 2 Technical Materials |

A full run is worked out from energy (§5.8), so a facility has two numbers for an upgrade to move: more energy a run makes bigger runs of small parts and does nothing for a Bulkhead, and a shorter run makes everything faster (`docs/superpowers/specs/2026-12-27-batch-size-from-energy-design.md`, Decision 9). The table's work rate is from before that, and whoever designs the first upgrade reads it again. A faster facility needs faster lines, because its lines are sized to its present rate. The completed vessel leaves less spare energy than one reactor run draws, so Power Core upgrades are needed before the end.

**Opening hold and basic costs.**

| Item | Cost |
|---|---|
| Opening hold | 6,200 kg Basic Metals, 1,500 kg Matter Mix, no Void Dust |
| Mission Dock unit | 6,000 kg Basic Metals |
| Mining bot (a Hauler with the mining set) | 300 kg Basic Metals |
| Evidence bot (a Surveyor with the camera, the hover engine and camouflage) | 100 kg Basic Metals and 35 kg Technical Materials |
| Factory unit | 10,000 kg Basic Metals |
| Matter Reactor unit | 8,000 kg Basic Metals |

The pad takes 6,000 kg of the metal. The first mining bot takes the last 200 kg and 100 kg the reactor separates from 500 kg of the Matter Mix, so the first bot also shows the player the reactor working. The 1,000 kg of Matter Mix left over pays, with what the first trip brings, for a second miner (`docs/design/balance.md`, The opening). A player who misspends all of it is not stranded: the Emergency Dust Collector gathers void dust by itself, and a reactor turns to it by itself when metal is needed and storage has no Matter Mix for a run (§5.9). The evidence bot needs Technical Materials, which only mining makes, so it always needs a trip. Completing and upgrading the vessel on these numbers takes about 44 expeditions and 11 hours of operational Factory time (first-pass figures, not re-measured since the kilogram economy).

### 5.12 The Craft and Its Pad

A Mission Dock and its craft are one facility. The craft is the part of the pad that is shifted into another stratum, and a pull back to the pad returns it to the pad itself, wherever the vessel has moved since. It does not fly there or back. The physics of the pull, and what it can and cannot bring back, are in `docs/design/world-rules.md`, §4.2; this section holds what the game does with them.

- **A pad upgrade is a craft upgrade.** What the craft can carry, and how many robots, are properties of its pad.
- **The craft always returns.** An expedition can fail, but the player never loses the craft or the pad. It is never wholly at a site (World Rules §4.2), and every trip on screen draws it so.
- **Robots can be lost.** A failed expedition can cost its whole crew.
- **Loaded cargo is lost with them.** On a failed expedition, cargo that has already reached the craft is lost too, and the craft comes back empty.

- **A mining trip is its crew's programs at work.** Every trip finds a new field: rocks of many sizes, scattered in a plane around where the craft holds station. Each bot flies to the rock its program targets, with real thrust, and cuts it into dust until the bot is full or the rock is gone. Several bots may cut one rock, and one bot may fill up from several. The trip ends the moment the craft's hold is full, and the field always holds more than one trip needs. So the work lasts as long as the programs make it, and a program can keep getting better at fields it has not seen. **A trip's field is settled the moment it is launched, and nothing during a trip is left to chance.** The player sees the field, and learns how long the trip will take, only when the craft arrives. The report on landing says what the programs made the bots do: which rock they split and how much each took, who found a rock already gone, and why the trip ended.
- **A trip can be simulated.** Once a trip is home from a rock field or a fight, the vessel's computer can fly that trip's field again with virtual copies of the player's bots (`docs/superpowers/specs/2026-12-27-trip-simulation-and-analysis-design.md`, step 1). A virtual bot is any bot of the site's work the player has, wherever the real one is, fitted as it is now, on the program it keeps or on another picked for the simulation alone. The player sets the crew up on the launch screen, in a form that says SIMULATION across the glass and marks every bot VIRTUAL, and the trip they would fly plays in the Missions panel as a replay does, marked the same way, beside the length and the haul of the trip as flown. The same crew on the same programs flies the trip as it was flown, since nothing in a trip is left to chance. **A simulation lands nothing and changes nothing**: no craft leaves, no bot moves, nothing is used and the vessel's clock does not run for it; it keeps some of the computer's micro-cores busy until the player closes it (§5.9); one is kept at a time, and it is not saved. **A fight is simulated against twenty swarms** (`docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decision 6, built): the one the trip met and nineteen more of the same site, since one fight tells little about a program. The screen says how many of the twenty the crew won, how many parts broke and what it landed, each beside the crew as flown over the same twenty, and any of the twenty can be watched. The copies of fighters fly repaired. The one thing a simulation leads to is a press of the player's own, which gives a real bot the program its virtual copy flew: the change Robotics makes, refused in the same way while the bot is away.
- **A replay shows where each bot's time went.** Under a replay's picture, a flown trip's and a simulation's alike, every bot has a lane to the scale of the replay's scrub bar: its flying, cutting and unloading, and its standing as waiting (the report counts a wait for it), holding cargo, or idle, in that order of asking (`docs/superpowers/specs/2026-12-27-trip-simulation-and-analysis-design.md`, step 2; `docs/design/mission-monitor.md`, §9). The report's lines about a moment are marks on the lanes and links, and a press on either takes the replay to that moment. The lanes are read from the same run the report is, so a waiting span is as long as the report says the wait was. A replay is worked out with today's rules; one that comes out at another length than its trip took says `REPLAYED UNDER NEWER RULES`.
- **A replay says what a bot is doing and which rule made it so.** Under the lanes one line names the bot the player pressed (before any press, the bot the picture follows), what it is doing and the cause: the rule and line of its program that picked its rock, the stage that refused every rock left when it waits, the rule that sent it home, or the craft's recall (the same spec, step 3; `docs/design/mission-monitor.md`, §9). The cause is recorded by the code that decides and is never worked out from the program afterwards, and a rule's line reads as the program editor prints it. At the log's VERBOSE level the rocks the pick weighed are listed with their readings and what became of each.

> **Proposed, not decided (2026-12-15)**  
> The rest of §5.12 is a proposal that gives these rules a mechanism.

- **Two returns, and the tether.** The pull's two returns (an ordinary one that brings the crew and cargo home, an emergency one that holds only the craft) and its energy draw, more the further the stratum, are proposed in `docs/design/world-rules.md`, §4.2 and §6.
- **Pad upgrades.** *Tether*, which reaches harder strata, has its own socket. *Hold* (100 to 160 units) and *Bays* (two robots to three) compete for a second. Prices as for a facility, and all of them installed only while the craft is home.
- **No dice.** A trip's field is settled the moment it is launched, and nothing during a trip is left to chance. The same field, crew and programs always end the same way (§3), a loss included; the report says why, and no reload changes it.
- **The Shallow Rift is safe.** The first mining site never costs a robot, so it is where a player learns and recovers.

> **Recovery after a loss**  
> Losing the last mining bot must not break the recovery invariant of §5.9. Proposed: separating a replacement's metal from void dust alone should take about one operational hour. With the shipped emergency separation recipe and its kilogram prices it takes 75 to 90 game minutes, measured from a pad and an empty hold (`ShippedBalanceTests.WithAPadAndNothingElse_OneOrder_MakesAMiner_In75To90GameMinutes`, which holds that range; `docs/design/balance.md`, Void dust, the way back).

### 5.13 Bots Are Individuals

Settled by the owner on 2026-12-25. The work comes in three parts, in this order: bots become individuals; then equipment that can be swapped, with Robotics as the place a bot is looked after; then a pad's queue of missions and a program that launches. **The first two parts are built** (`docs/superpowers/specs/2026-12-25-bots-are-individuals-design.md`, `docs/superpowers/specs/2026-12-25-bot-equipment-and-robotics-design.md`). The third is not built or designed: the queued missions, Waiting and Grounded, and the program that launches, below.

- **Every bot is one machine with a name.** A new bot's name reads `HM-K8`: the letter of its frame, the letter of the tool it was first built with, and two characters that rhyme when read aloud. It is made once and never changes by itself, whatever is fitted later, and the player may rename a bot to anything (`Kitty`). No two bots share a name. A bot first built with no tool has its frame's letter alone (`H-K8`).
- **A bot keeps its program.** A program is a named object, and several bots may keep the same one. Changing a program changes how every bot that keeps it flies from its next launch; a trip under way flies the copy it left with. A program some bot keeps cannot be deleted. A bot has its program from the moment it joins the hangar: a new bot starts on the program its design names, or else on the one set for new bots of its purpose. A bot with no tool, or with a camera, has none: the story's missions are uploaded. Giving a bot another program is instant and takes no trip, but only while the bot is in the hangar: a bot that is away keeps the program it left with until it is home.
- **Robotics is where a bot is looked after.** A list of every bot the player has stands beside the card of the one picked: its name, which can be typed over, its program, its record, and a drawing of its frame with a box for each socket joined to the part it sits in. The player changes its program there, plans its equipment, and builds a new bot on the same card.
- **A bot is a frame and what is fitted to it.** A frame has sockets, each for one kind of fitting: a tool, a thruster, a power core, a sensor and a defense. Nothing fits a sensor socket yet, and a defense socket takes armour or camouflage. The frame is the bot's for life. **A frame is small or large, and a part may be made for one size**: the Surveyor is small, is built for places with gravity, and takes the camera, the camouflage and the hover engine; the Hauler is large, is built for the void, and takes the mining laser, every weapon, every other thruster and the bigger power sources; the smallest power core and the armour plate go on either. **Only a Hauler fights.** **A place with gravity refuses a bot with no hover engine**, since nothing would hold it up: the corridor is the one there is. **The tool gives a bot its purpose**: a frame is not a miner, and the same frame with another tool does other work. A site takes the bots whose tool does its work, and a program is written for a tool's purpose.
- **Camouflage is a fitting, and the place says what it must look like.** A bot sent where it must not be seen has to pass for something that belongs there, and the site names the pattern: in the corridor a day behind, a ceiling light. Nothing is chosen at the launch while there is one pattern. Camouflage is no armour and stands in its socket, so a bot is hidden or protected and not both. Until it is fitted the bot looks like the bare frame it is, and from then on like what it passes for. A site that asks for a disguise refuses a bot with none, or with a broken one.
- **A frame has a volume, and the hold is what the fittings leave.** A larger thruster or power core costs hold. A bot flies as fast as its thruster's force against the mass of its frame and fittings allows. This is where two miners of different build come from: a small thruster and a large hold, or a large thruster and a small one. Fittings that need more volume than the frame has cannot be fitted, nor can a part made for the other size, and those are the hard limits: a bot short of power, or with no thruster or no tool, may still be built. One with the right tool that cannot use it may be sent to a field, where it stays aboard and the trip's report says why. A story mission refuses it.
- **A new bot is a frame the player fills, or a copy.** Its boxes start empty. AUTO FIT asks what the bot is for, mining rocks, the story's missions or fighting drones, and fits one basic set for it; any box can be changed after. A copy of a bot starts with that bot's fittings and program, and may be moved to another frame, losing what that frame does not take.
- **Equipment is swapped at a factory.** The player plans a bot's swaps on its card and sends it once: all of them are one order on a factory, which books the material of the new parts as any task does. The bot is set aside from the order on, so no launch takes it. It travels there through the lines when the factory loads the job, and back to the hangar when the work is done. The order may be held or cancelled only until the bot has left; after that the bot comes home changed. The old part comes out as Scrap, which a reactor recycles; this stands in, for now, for the salvage of §5.10. Changing several parts in one visit costs one trip, so it pays to plan a bot's changes together.
- **A mission names its bots.** The player chooses the very bots that fly, bay by bay. A mission that needs a variety of bots, such as scavenging, which may include combat, is composed this way.
- **A bot with a weapon fights, by its program** (`docs/superpowers/specs/2026-12-27-bots-fight-a-drone-swarm-design.md`, built). The first place to fight is a small ship wreck that rogue drones guard. The program says how the bot flies at its target, by one of four **tactics** (`docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decisions 15 to 19, built): *head on*, straight to the distance its weapon is best at and there; *circle*, round the target at that distance; *break distance*, straight away; and *retreat*, home to the craft, where the bot stays with its program off. The first two take a number, how much of the weapon's best range to stay at (the same document, Decision 11, built). A retreat can be called off by the program until the bot is aboard. A shot does less the farther the target is and the faster it crosses the gun's sight. So a gun that reaches far wants its bot to stand off, and a short, quick one wants it close. The program says when to go for a drone, when to gather what a downed one left, when to change the tactic and when to fly home: how much armour is left and whether the weapon still works are questions it may ask. **Some tactics and words are found** (the same document, Decisions 12 and 20, built): in a campaign a fighter's program begins with *head on* and *retreat*, and a crew that comes home with scrap of a downed drone brings every tactic and word that swarm's program used. The ship wreck's drones circle. A second place, the Lost Freighter, can be found after that: its drones shoot from further off and may be more, give ground when hurt and let a far target go, and beating them opens the words to answer it with. The place has to be found by a scan first (§5.9), and each find is good for one trip. The launch screen says that it is dangerous and between how many drones wait, `3 TO 5 DRONES`, and not how many this trip meets. A fight that a bot came home from can be simulated (§5.12), which is how a changed program is tried without risking a bot. In a campaign a lesson leads to the first one.
- **Damage breaks fittings, armour first.** Armour takes every hit until it is gone, then the other fittings break one by one, and a bot is down when it can no longer fly. A broken fitting does nothing, still weighs what it weighs and stays in its socket. **If one bot that went out is still flying at the end, every bot comes home**, the fallen with what broke in them. If none is, all that went out are lost for good, and the craft comes home empty.
- **Repair is a refit.** Robotics shows what is broken, and REPAIR plans a new part of the same make for every broken socket at once, to be sent as any refit is; one part alone can be replaced as well. No fight leaves a vessel without a way to a new miner (§5.9).
- **A fight waits for the story.** In a campaign the place, the weapons, the armour, the purpose and the fighter's program all open together, by one flag, and until then no screen speaks of them. Outside a campaign they are open from the start.
- **A queued mission waits for its own bots.** A pad keeps a queue of missions. One whose bot is out on another trip, or in repair, is **Waiting**, and flies when the bot is free. One whose bot is gone, scrapped or destroyed, is **Grounded**: it cannot fly until the player changes its crew or cancels it.
- **A program launches by a past mission.** A pad's program names a past mission as its template: the same site, and the same bots in the same bays, flown again as a new mission. The bots fly the programs they keep now, not the ones that mission flew with, so a program made better makes every repeat better. Such a launch waits for its bots as a queued mission does, Waiting or Grounded. The craft reaches a stratum like the one before and not the same one, so what it finds is set out a little differently (World Rules §2.6).
- **Need is about storage only.** A mission short of a bot asks nobody for one, and nothing builds a bot unless the player orders it (§5.8).
- **A bot's purpose is the player's to give**, within what its frame takes, and so is what makes two miners different: what they are fitted with and the programs they keep. The game ships frames, fittings and one basic set a purpose for each frame, and no ready-made variants of a bot.
- **What this is for, in the end.** Two mining bots that are not alike. One has a large hold and is slower, and its program takes the large rocks. The other is light and fast with a small hold, and its program flies around collecting the small ones. They may carry the same tool; the rest of their build differs, and each keeps its own program.

## 6. Base Layer Without Base-Building

Dimenship still has a base layer: the dimensional vessel. The updated design removes placement routine and room-construction gameplay while preserving infrastructure progression, logistics, facility upgrades, capacity problems, and operational readiness. The player should feel that the vessel is becoming more capable, but the expression of that growth is through systems and telemetry rather than spatial decoration.

| Classical Base-Builder Feature | Dimenship Replacement | Reason |
|---|---|---|
| Room placement | Space preparation, construction and upgrades in authored schematic locations (§5.11) | Avoids building-placement scope while preserving progression. |
| Corridor/path layout | Transport line load and capacity telemetry | Shows logistics pressure without pathfinding or construction editing. |
| Workers walking between buildings | Process queues and transport throughput | Keeps focus on deterministic systems and scheduling. |
| Adjacency bonuses | Facility modules, power budget, queue priority, capacity, and readiness dependencies | Supports planning without forcing spatial optimization. |
| Decorative expansion | New schematic nodes, active overlays, upgraded system states, player unlocks | Provides PC visual feedback with lower asset cost. |
| Base attack | Operational stress events: energy brownout, line saturation, anomaly, sabotage trace, damaged drone recovery | Maintains systems pressure without changing genre. |

## 7. Core Systems Impact

### 7.1 Operations and Scheduler

Production, refit, research, analysis, verification, repair, and mission preparation remain expressed as high-level orders. The facilities' queues and the ORDERS list in the inspector are the main planning surfaces. The SCADA schematic visualizes the result of those decisions: which facilities are busy, which lines are saturated, which queues are blocked, and which processes are starved by missing inputs, power caps, compute deferral, storage limits, route safety, or quest prerequisites.

### 7.2 Resources, Storage, and Transport

Resource movement should be legible through the schematic. The player should see when Matter Mix, standardized reactor outputs, components, evidence packets, or data outputs cannot reach their destination efficiently. Transport line display is informational in MVP: it reports load, capacity, queue pressure, blocked cycles, and affected systems. Fine-grained routing changes, if any, should occur in a dedicated logistics screen.

### 7.3 Energy and Phase Stability

Energy is the global constraint. The schematic should make energy attribution readable: reactor load, subsystem draw, emergency spikes, starved systems, and stabilization risk. Operations in far strata can create temporary high-energy windows that appear as visible stress on the power and stabilization layers. What makes a stratum far, and why distance costs energy, is in `docs/design/world-rules.md`, §6.

### 7.4 Robots, Groups, and Loadouts

The schematic should show robot readiness only at a summary level: Robotics Bay queue, repair pressure, Mission Dock availability, deployment route status, and blocked refit reasons. What a bot is fitted with is shown and changed in the Robotics screen, and its program is given there and written in the Programs screen. A robot is an individual with a name and a program of its own (§5.13), so readiness is said of bots by name wherever a mission waits for one.

### 7.5 Reports and Logs

Reports remain primary gameplay surfaces. The schematic should link to relevant reports rather than replacing them. Selecting a node or line should expose recent telemetry and provide shortcuts to mission reports, process reports, readiness reports, energy breakdowns, doctrine analytics, or case reports when relevant.

## 8. UX / UI Information Architecture

The PC UI should feel like an operational console. The SCADA vessel schematic becomes the default central overview for many sessions, but it is not the only screen. It works best when paired with a right inspector, bottom timeline/log, top TimeFlow bar, and left navigation rail.

| Area | Function |
|---|---|
| Top Bar | TimeFlow controls, operational timestamp, energy reserve, alert severity, pause state, save indicator. |
| Left Navigation | Dashboard, Vessel Schematic, Strata, Robotics, Case Board, Reports, Research. |
| Central Work Area | Selected screen. On Vessel Schematic, this shows the SCADA blueprint graph with overlays. |
| Right Inspector | Selected node, line, quest blocker, process, robot group, or case item details; a selected facility's production and queue; with nothing selected, every order in rank order. |
| Bottom Timeline / Log | Operational events, active missions, process lanes, alerts, filters, recent bottleneck changes. |
| Context Jump Buttons | Open detailed management page for selected system, such as Energy, Production, Storage, Robotics, or Reports. |

### 8.1 Primary Screens - Updated

| Screen | Purpose |
|---|---|
| Dashboard | Current status, active story objectives, blocked processes, major alerts, readiness warnings, next useful actions. |
| Vessel Schematic | SCADA-like blueprint overview of facility state, line load, utilization, bottlenecks, alerts, and quest dependencies. |
| Strata | Strata map/list, target details, hazards, energy cost, information reliability, mission deployment. |
| Robotics | Every bot by name, and the card of one: its name, program, record and readings, its sockets on its drawing, a planned refit, and the design of a new bot (§5.13). |
| Case Board | Investigation graph, quest nodes, leads, contradictions, witnesses, verification questions, reconstruction packet. |
| Reports | Mission reports, process reports, logs, TimeFlow summaries, AI estimates, charts. |
| Research | Schematics, technology requirements, equipment unlocks, research queue, story relevance. |

### 8.2 Screen Separation Rule

> **SCADA rule**  
> The Vessel Schematic answers “What is happening and why?” Dedicated management pages answer “What do I change?” This separation keeps the overview readable and prevents the schematic from becoming an overloaded planning editor.

## 9. Quest and Readiness Integration

Quests remain storyline objects. Technical, firepower, equipment, energy, stabilization, compute, or logistics requirements exist to enable story operations, not to become generic optimization targets. The SCADA schematic improves quest readability by showing where a story operation is blocked inside the vessel.

| Quest Example | SCADA Highlight | Detailed Fix Page |
|---|---|---|
| Recover Witness Trace | Stabilization Array insufficient; Evidence Channel at 95% load; Forensic Analyzer ready. | Energy / Stabilization, the facility's queue, Storage |
| Guarded Archive Access | Breach Drone Refit delayed by Fabricator underperformance; Robotics Bay waiting for armor plates. | The facility's queue, Robotics |
| Verify Native Contradiction | Case Graph AI ready; Archive Decoder blocked by compute reservation; Evidence Vault near capacity. | Research / Analysis, Storage |
| Recover Phase-Safe Object | Mission Dock ready; Hauler group available; phase-safe containment route missing. | Robotics, Storage, the facility's queue |
| Final Reconstruction Packet | Witness chain complete; two verification questions unresolved; analysis queue power-throttled. | Case Board, Reports, Energy |

### 9.1 Readiness Display Pattern

When a quest is selected, the schematic should be able to highlight all vessel systems that contribute to its readiness. This includes facilities, transport lines, evidence channels, drone preparation, storage, energy, stabilization, compute, and analysis queues.

> **Example readiness message**  
> Quest Operation: Recover Witness Trace. Readiness: Blocked. Blocking systems: Stabilization Array output insufficient; Evidence Transport Line at 95% load; Forensic Analyzer ready; Investigator Drone Group ready. Suggested next: Energy / Stabilization, and the facility's queue.

## 10. MVP Scope Update

The MVP should validate that operational time, autonomous missions, process scheduling, reports, quest readiness, and the SCADA schematic work together. The schematic should be fixed-layout and diagnostic-only in the first playable.

| MVP Feature | Scope |
|---|---|
| Operational Time v1 | 0x pause, 1x run, 2x fast run, auto-pause for critical alerts. 4x can be deferred if needed. |
| SCADA Vessel Schematic v1 | Fixed blueprint layout. 7-9 nodes. Energy/material/data overlays. Animated line load. Node utilization. Click-to-inspect. Click-through to detailed pages. Quest dependency highlight. |
| Facility nodes v1 | Resource Storage, Matter Reactors, Factories, Mission Docks, and the Emergency Dust Collector as a read-only source. Power Core, Stabilization Array, Robotics Bay, Research / Analysis Lab, Forensic Analyzer and Case Graph AI are state cards, not nodes (§5.8). |
| Line types v1 | Energy, materials, data/evidence. Drone deployment and stabilization links can be visualized but simplified. |
| Mission types | Mining, Scavenging, Investigation, Combat. |
| Quest operations | One operation requiring a specific investigation module and producing the first contradiction lead. One capability-gated story operation requiring improved sensors, stabilization, or basic drone defense. |
| Production chain | Matter Mix -> standardized resources -> components -> robot frames/modules. |
| Robots and fittings | Two frames (Hauler, large; Surveyor, small) with sockets for a tool, a thruster, a power core, a sensor and a defense. Built: a mining laser, an evidence camera, four thrusters, one of which hovers, three power cores, two weapons, an armour plate, and camouflage, which takes the armour's socket. There is no cargo fitting, since a bot's hold is what its fittings leave. Not built: sensors. |

### 10.1 Explicit MVP Exclusions

- No room placement.
- No freeform facility graph editing.
- No player-drawn logistics lines.
- No worker pathfinding or animated crew simulation.
- No interior base art requirement beyond schematic presentation.
- No schematic-based doctrine editor.
- No direct production queue editing inside the schematic, except possible shortcut buttons to dedicated screens.
- No base-defense mode.

## 11. Technical Foundation - C# .NET 10

The simulation core should remain a pure C# .NET 10 library independent from the presentation layer. The SCADA schematic should read deterministic simulation state and telemetry rather than becoming a separate simulation. UI state may be engine-specific, but vessel state, process state, facility metrics, line metrics, quest readiness, and telemetry should come from the core model.

| Concept | Responsibility |
|---|---|
| VesselGraphDefinition | Static content definition of facility nodes, visual grouping, line definitions, overlay categories, and navigation targets. |
| FacilityState | Runtime state for each node: active job, utilization, power draw, blocked reason, damage/degradation, queue pressure. |
| TransportLineState | Runtime state for each line: current load, capacity, saturation, blocked cycles, carried category, affected systems. |
| OperationalClock | Tracks simulation time and TimeFlow state. |
| ProcessQueue | Holds production, refit, repair, research, verification, analysis, and logistics jobs. |
| QuestNode | Storyline node with case, capability, equipment, access, and operation prerequisites. |
| ReadinessEvaluator | Deterministic evaluator that maps current state to quest readiness, blockers, risk reasons, and highlight targets. |
| TelemetryEvent | Atomic explanation of what happened and why. |
| Report | Player-facing summary generated from telemetry, including schematic inspector excerpts. |
| SchematicViewModel | Presentation-layer projection of simulation state for the UI: node badges, line load, alerts, overlays, selected item inspector data. |

### 11.1 Data Flow

1. Simulation core advances operational time deterministically.
2. Processes consume resources, power, compute, storage, facility time, and transport capacity.
3. Subsystems emit `TelemetryEvents` with causes and affected entities.
4. Reports aggregate telemetry into player-facing summaries.
5. `ReadinessEvaluator` checks selected quests and story operations against current state.
6. `SchematicViewModel` exposes visual state to the UI without owning simulation authority.
7. The UI renders facility nodes, line load, alerts, dependency highlights, and navigation targets.

### 11.2 Testing Requirements

- Facility utilization must be deterministic for identical process queues and resource states.
- Line saturation must be derived from simulation state and reproducible after save/load.
- Blocked reasons must be stable, explainable, and prioritized consistently.
- Quest readiness highlights must match actual readiness evaluation.
- Fast-forward event grouping must not hide critical schematic alerts.
- Save files must preserve active process queues, facility state, line state, mission state, case graph state, alert state, random seeds if any, and operational timestamp.

## 12. Balancing and Telemetry Principles

- Operational time should create pacing pressure inside the simulation, not pressure on the player in real life.
- The schematic should help the player supervise complexity without turning into an alarm flood.
- A good system should earn longer stable runs at higher TimeFlow by producing fewer interruptions, fewer bottlenecks, and lower Attention Load.
- A bad system at high TimeFlow should fail faster, waste energy faster, and generate clearer telemetry, not simply become optimal through speed.
- Facility utilization percentages must always be paired with cause categories. A percent without explanation is not enough.
- Line capacity must be readable in operational terms: what is delayed, what is blocked, and which story or production objective is affected.
- Quest blockers should appear early enough for planning. The player should not discover a missing vessel dependency only after a long operation fails.
- Avoid click-speed actions. The player should pause, inspect, reprioritize, refit, research, redeploy, or change doctrine.

## 13. Risks and Mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| The SCADA graph becomes decorative only. | Players ignore it after novelty fades. | Require root-cause explanations, quest dependency highlights, click-through navigation, and useful inspectors. |
| The graph becomes overloaded. | Unreadable spaghetti undermines control-room clarity. | Use overlay filters, authored layout, grouping, severity tiers, and context-dependent highlights. |
| Players expect full base-building. | Steam store positioning and screenshots may mislead. | Avoid marketing language like base-builder. Use vessel operations, schematic, control room, automation strategy. |
| Two graphs confuse players: Vessel Schematic and Case Board. | Players mix system nodes with investigation nodes. | Use distinct visual language, labels, icon families, and screen purposes. |
| Informational graph feels non-interactive. | PC users may see it as passive. | Support selection, inspector, dependency tracing, pinned alerts, filters, timeline correlation, and navigation. |
| Root-cause analysis is hard to implement. | Warnings become vague or misleading. | Start with explicit blocked-reason categories from scheduler and simple deterministic priority rules. |
| Performance metrics create false precision. | Players may distrust estimates if numbers are opaque. | Explain calculation windows and reasons: recent 10 operational minutes, input wait, power cap, output block. |
| MVP scope creeps into graph editor. | UI and simulation complexity expand quickly. | Explicitly exclude line drawing, facility movement, and direct queue editing from MVP. |

## 14. Open Questions

- Should the Vessel Schematic be the default landing screen after the dashboard, or should the dashboard remain primary?
- How many overlay layers are required for MVP: energy/material/data only, or also drones and stabilization?
- Should line capacity be a real simulation constraint in MVP, or initially a derived diagnostic metric from process delays?
- How precise should utilization metrics be: exact percentages, qualitative bands, or both?
- Should the player be able to set alert thresholds from the schematic inspector, or only from a dedicated Alerts settings page?
- Should quest readiness highlighting originate from the Case Board and project onto the schematic, or from the schematic selection and project back to quests?
- How much animation is needed for PC feel without reducing readability?
- Should damaged or degraded facilities be represented mechanically in MVP, or only later?
- Should the static schematic layout be hand-authored per campaign stage, or generated from data definitions?
- What is the minimum visual fidelity required for Steam screenshots to communicate control-room fantasy without promising a base-builder?
- How is an unprepared slot shown, and what does preparing it cost? §5.11 proposes bare hull and a rising price in Bulkheads.
- Is one Factory always the best first slot to prepare, and if so, what makes the others worth choosing?
- Are a facility's upgrades alternatives that share one socket (§5.11), or can a facility hold all of them in time?
- How long is the campaign, measured in expeditions? §5.11's first-pass numbers give about 44.
- What ends an expedition in a loss, and what does holding a craft in another stratum cost in energy? §5.12 proposes a tether and no chance rolls (World Rules §9, question 7).
- How quickly must the vessel recover when its last mining bot is lost?

## 15. Revision Notes

- v0.9.4: §5.13, §10 and the glossary: **a frame has a size, and a part may be made for one size** (the owner, 2027-01-02; `docs/superpowers/specs/2027-01-02-frame-sizes-design.md`, content 0.18.0). Any part that fitted in the space could go on either frame, so a Surveyor could be a miner with the largest core, and the two differed in little but their hold. The Hauler alone now takes the mining laser, both weapons, the three thrusters and the two bigger power sources, and the Surveyor alone the camera, the camouflage and a new part, the Hover Engine, which the corridor refuses a bot without. So only a Hauler fights. The Surveyor is built for places with gravity and the Hauler for the void (World Rules §5).
- v0.9.4: §5.13: **a bot is drawn as the bare frame it is until camouflage is fitted** (the owner, 2027-01-02). The Surveyor was drawn as the corridor's lamp from the start, so the fitting that makes it one changed nothing on screen. Its frame is now open, with no armour and its works on show, and it is drawn as the lamp once camouflage is in it.
- v0.9.4: §5.12: **the craft is never wholly there** (`docs/superpowers/specs/2026-12-31-craft-half-there-design.md`, 2026-12-31). The rule and its reasons are in World Rules §4.2; here every trip on screen draws the craft half out of the place it is in.
- v0.9.4: §5.12 and §7.3: **distance costs energy, and a stratum's lag is most of its distance** (the owner, 2026-12-31; `docs/design/world-rules.md`, §6). The tether draws more the further its stratum, where it was proposed to draw more near home, and §7.3's high-energy windows are far operations' and no longer near-native ones. Words only: every site's energy cost is still 0 and unread.
- v0.9.4: §5.13 and the glossary: **a tactic takes a number** (`docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decision 11, 2026-12-30, built, content 0.12.0). Head on and circle can be flown at 50 to 120 % of the weapon's best range. In a campaign the number is found in the Lost Freighter's drones, whose hurt ones fly by one. A preset uses it, Stand Off, for a Rail Gun. Glossary: Tactic and Find changed.
- v0.9.4: §5.13: **the fights are tuned** (`docs/design/balance.md`, *Fights*, 2026-12-30, content 0.11.0). With Pulse Guns, Take Turns is the best program that ships at the Ship Wreck and Focus Fire at the Lost Freighter; leaving a fight is sometimes right, and a crew that never leaves can be lost. The wreck has three or four drones and the freighter three to five.
- v0.9.4: §5.13: **the first fight is lost by one drone, and one number wins it** (`docs/superpowers/specs/2026-12-31-three-drones-and-a-lower-line-design.md`, 2026-12-31, content 0.14.0). The Ship Wreck is guarded by three drones, always, each stronger and quicker to fire than before. Basic Fighter as it ships loses more often than not, and wins nine fights in ten once its armour line is lowered from 30 % to 15 %.
- v0.9.4: §5.13 and the glossary: **tactics and words are found, and there is a second swarm** (`docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decisions 8, 9, 12, 13, 20 and 22, 2026-12-30, built). A fighter's program can ask whom a drone aims at, whether there is any of a thing and how far its target is, and can let that target go. In a campaign these and two of the tactics are won from the swarms that use them. The Lost Freighter is the second place to fight. The numbers are placeholders. Glossary: added Find.
- v0.9.4: §5.12, §5.13 and the glossary: **a fight can be simulated** (`docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decision 6, 2026-12-30, built). The computer flies a crew against twenty swarms of a site, the one a past trip met among them, and says fights won, parts broken and scrap landed beside the crew as flown. Any of the twenty can be watched. The enemy's program stays unknown. Glossary: Simulation changed.
- v0.9.4: §5.13 and the glossary: **a fighter's program sets a tactic** (`docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decisions 2 and 15 to 19, 2026-12-30, built). There are four: head on, circle, break distance and retreat. A bot no rule tells flies head on. One that retreats stays aboard, and its program may call the retreat off on the way. A drone sees a bot that shoots at its swarm from outside the ring. Nothing about shooting changed. The simulation of a fight, new questions, finds, a second swarm and the tuning are not built. Glossary: added Tactic.

- v0.9.4: §5.9, §5.13 and the glossary: **the computer scans for sites** (`docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md`, 2026-12-29, built). Research is a scan the player starts and that uses only micro-cores nobody else needs. It finds the Ship Wreck, whose location is good for one trip and a limited time. The launch screen gives the range of drones. The campaign gains two lessons, the scan and the first fight, and they record the story flag every part of a fight waited for. The numbers are placeholders. Glossary: added Scan and Location; Micro-Core changed.
- v0.9.4: §5.11, §5.13 and §10: **camouflage is equipment** (`docs/superpowers/specs/2026-12-29-camouflage-design.md`, 2026-12-29, built). The evidence bot is an ordinary Surveyor with a camera and a Camouflage fitting, which lets it pass for a ceiling light, and costs 20 kg of Basic Metals more for it. The corridor refuses a bot without it. A second pattern, a choice of one at the launch and patterns the player has to find are not built.
- v0.9.4: §5.9, §5.12 and the glossary: **the vessel's computer has a limited number of micro-cores** (`docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md`, 2026-12-28, built). Facilities, their programs and an open simulation share them, a Factory or a Matter Reactor without enough waits its turn, and the computer draws power by how busy it is. Its card has a chart of the last ten minutes. It replaces the direction of 2026-12-27; the program for Resource Storage stays a direction. The numbers are placeholders. Glossary: added Micro-Core; Simulation changed.
- v0.9.4: §3, §5.10, §5.13, §10 and the glossary: **bots fight a drone swarm** (`docs/superpowers/specs/2026-12-27-bots-fight-a-drone-swarm-design.md`, 2026-12-28). A fight is a trip settled at its launch, won by equipment, crews and programs, and never steered. Damage breaks fittings, armour first; one survivor brings the crew home and none loses it; REPAIR is a refit. In a campaign all of it waits for one story flag, which nothing records yet. The numbers are placeholders. New glossary words: Fight, Swarm, Down, Repair.
- v0.9.4: §5.8, §5.9, §5.11 and the glossary: **a run makes as much as its machine has power for** (`docs/superpowers/specs/2026-12-27-batch-size-from-energy-design.md`, 2026-12-27). The most a run makes is worked out from energy and written nowhere, a smaller run takes as long, and orders and programs are sized in pieces and kilograms or in full runs. §5.9 records the owner's direction for the computer's load in micro-cores and for a program of Resource Storage that makes tasks out of need, neither designed. Glossary: added Full Run; Kit, Batch became Load, Kit.
- v0.9.4: §5.12: **a replay says what a bot is doing and which rule made it so** (`docs/superpowers/specs/2026-12-27-trip-simulation-and-analysis-design.md`, 2026-12-27; step 3 of issue #115, built). Under a replay's lanes one sentence names the bot picked, what it is doing and the rule, the stage or the recall behind it, and at VERBOSE the rocks its pick weighed. The kernel records the cause as it flies the trip again for the replay; nothing is saved for it, and no rule of a trip changed.
- v0.9.4: §5.12: **a replay has a lane for each bot** (`docs/superpowers/specs/2026-12-27-trip-simulation-and-analysis-design.md`, 2026-12-27; step 2 of issue #115, built). Under a replay's picture each bot's time is read as spans of flying, cutting, unloading, waiting, holding cargo and idle; the report's lines about a moment are marks on the lanes and links to that moment; and a replay whose length differs from the trip's own says it was replayed under newer rules. Nothing is saved for it, and no rule of a trip changed.
- v0.9.4: §5.9, §5.12 and the glossary: **a trip can be simulated** (`docs/superpowers/specs/2026-12-27-trip-simulation-and-analysis-design.md`, 2026-12-27; step 1 of issue #115, built). Central Computing's Simulation works once a trip is home from a rock field: virtual copies of the player's bots fly that trip's field, set up on the launch screen in a form marked SIMULATION and played in the Missions panel beside the trip as flown. It lands nothing and changes nothing; the one press it leads to gives a bot the program its virtual copy flew. Research still cannot be pressed. Glossary: added Simulation and Virtual Bot.
- v0.9.4: §5.9: **Central Computing is a state card** (`docs/superpowers/specs/2026-12-26-central-computing-card-design.md`, 2026-12-26). The vessel's computer stands on the schematic beside the Power Core and offers Simulation and research, neither of which exists yet: both commands are shown and cannot be pressed. Its power figure is shown and not drawn from the vessel's energy.
- v0.9.4: §5.8, §5.10, §5.11, §5.13, §7.4, §8, §10 and the glossary: **bot equipment and the Robotics screen are built** (`docs/superpowers/specs/2026-12-25-bot-equipment-and-robotics-design.md`, 2026-12-25). The Extraction Bot and the Evidence Bot are no longer kinds of bot: they are a Hauler with the mining set and a Surveyor with a camera, and either frame may carry either tool. A refit can be held or cancelled only until its bot has left. For bots, Scrap stands in for salvage and a socket is no storage; §5.10 keeps both rules for facilities, which have no sockets yet. Glossary: added Frame, Fitting, Purpose and Design; Bot, Socket, Fitted Module, Refit, Salvage, Scrap, and Program changed.
- v0.9.4: §5.13 gains the second part's direction (the owner, 2026-12-25; not built): a bot is a frame with sockets and fittings, the tool gives its purpose, the hold is what the fittings leave of the frame's volume, a new bot is a frame filled by hand or by AUTO FIT or a copy, and Robotics is a list of bots beside the card of one.
- v0.9.4: new §5.13, §7.4, §14 and the glossary: **bots are individuals** (the owner, 2026-12-25; the first of its three parts built the same day, but for the Robotics screen). Every bot has a name of its own (`HM-K8`, made once from its frame, its first tool and two characters that rhyme, and the player's to change) and keeps one named program, which bots may share. A mission names the bots that fly it; a queued mission whose bot is out is Waiting, and one whose bot is gone is Grounded. Need stays about storage, so nothing builds a bot unasked. A pad's program launches by naming a past mission as its template, and its bots fly the programs they keep now. A bot's purpose is the player's to give: by its program now, and by its equipment in the second of three parts, swapped at a factory in one order a visit, the old part leaving as Scrap; the game ships no ready-made variants. Robotics is rebuilt as the place a bot is looked after, and giving a bot another program takes no trip. Glossary: added Bot, Designation, and Waiting and Grounded.
- v0.9.4: §5.8 and the glossary: **a task books its material** (`docs/superpowers/specs/2026-12-25-tasks-book-their-material-design.md`, 2026-12-25). An order is one task in one facility and plans no parts; storage's stock is handed to tasks from the top of the ranking down, and what they lack is need; a program's job line makes a task that lasts while the line asks for it. The starting factory programs make only what is queued, so a factory stops at a part nobody makes until the player queues it or writes a program. Two orders no longer count on one stock. Glossary: Order, Job, Need, Rank and Set Aside changed; Ordered Work is Queued Work; added Booking.
- v0.9.4: §5.8, §5.12 and the glossary: **every trip to a rock field finds a new one** (`docs/superpowers/specs/2026-12-23-seeded-rock-field-design.md`, 2026-12-23). A field is grown from a seed the launch draws; bots fly with real thrust, cut dust until they are full or the rock is gone, share rocks, and can ask how full they are. "No dice" says exactly what is settled, and when. Glossary: added Field; Target and Locks.
- v0.9.4: §1, §5.12, §7.3, §14 and the glossary: **how the world works moved to `docs/design/world-rules.md`** (2026-12-22). §5.12 keeps what the game does with the craft; the pull's physics, its two returns and the tether's energy are there, with why nearness to home costs energy. The glossary's Craft is pulled back to its own pad, no longer to the place it left.
- v0.9.4: §5.8, §5.9, §5.11 and the glossary: **hydrogen is void dust**. The Emergency Hydrogen Extractor is the Emergency Dust Collector, and emergency synthesis is emergency separation: a reactor cannot make metal of hydrogen without fusion, and it can separate it out of dust. Words only; every rule, rate and recipe stays, and so do the content ids.
- v0.9.4: §5.8: **a program is named rules run in order** (`docs/superpowers/specs/2026-12-21-named-rules-design.md`). Rules have names and no kind; every rule runs top to bottom once a cycle, a later line overwrites an earlier one, and `exit` ends the run. Bots and facilities share the model. Glossary: Program, Rule.

- v0.9.4: §5.8 and §5.12: **bots fly programs** (`docs/superpowers/specs/2026-12-20-mining-bot-programs-design.md`). A mining bot's program has RETURN and TARGET rules over a fixed field of rocks; each bay flies the program the player picks, a trip ends when the craft's hold is full, and its report says why it took as long as it did. Sorties and rounds are gone. Glossary: added Target and Locks.
- v0.9.4: §5.8: **the player writes the programs facilities run** (`docs/superpowers/specs/2026-12-18-facility-programs-design.md`). A program is a list of JOB, LOAD and UNLOAD rules for one kind of facility. A facility has one job at a time, which starts with its load; what a waiting job lacks is a need another facility's program may answer. Batch size is a number in the program and no setting of the room. A Launch Pad's program can unload it.
- v0.9.4: §5.8: **reactors run on need** (`docs/superpowers/specs/2026-12-18-reactor-program-design.md`). An order plans factory work only, and lists its raw materials; a reactor's own program decides what to make, and from what, out of what every order together still needs. Ordering something a reactor makes means make that much more. Programs belong to a kind of facility, and a Launch Pad has an empty one. §5.9: synthesis is used whenever storage has no Matter Mix, and not only when the vessel cannot mine.
- v0.9.4: §5.8: **rooms run programs** (`docs/superpowers/specs/2026-12-16-room-programs-design.md`). The player gives orders, ranked in one list; each is a list of jobs, one per recipe, each fixed to one room at approval. A Factory or Matter Reactor runs a readable program (Basic or Full Load, batch 1 to start) that calls whole kits from Resource Storage, which is set aside for it at once. Double-booked stock is shown and never fixed. An order is never edited: it is held, or cancelled and ordered again.
- v0.9.4: §5.8: the workpiece passage is withdrawn, as its scope note allowed: Plate Blank, Hardened Blank and the treatment lines are gone, and a **bulkhead is one Factory recipe** of 800 kg of Basic Metals and four Components. Every good a recipe uses is stored, bots excepted. §5.10's and §5.11's mentions of workpieces and the glossary's three entries go with it.
- v0.9.4: §5.8: cancelling turns the factory run being made into **Scrap**, which a reactor recycles into Basic Metals at **90%**, by the player's order only. Anything free in storage can be ejected. An order for construction units a slot does not need is refused when placed.
- v0.9.4: Glossary: added Room, Order, Job, Rank, Room Program, Kit and Batch, Set Aside, Eject and Scrap.
- v0.9.4: §5.9 and §5.11 are priced in kilograms (`docs/superpowers/specs/2026-12-16-kilogram-economy-design.md`, numbers in `docs/design/balance.md`). A bulkhead is about 820 kg, so the slot prices of 6, 10, 16 and 24 bulkheads stay and mean about 3, 5, 8 and 12 trips of 8,000 kg of Matter Mix; the opening hold and every unit cost are in kilograms. Emergency synthesis is the planner's choice and no longer a reactor button, and §5.9 states what it reaches: one miner in about 75 to 90 game minutes, and not a Launch Pad in any reasonable time. A player who spends the opening before the first pad restarts.
- v0.9.3: Added §5.11, **the unfinished vessel**. The emergency departure left one Launch Pad nearly finished and nothing else started. A slot's space must be prepared, expensively, before a facility is built in it; the player chooses the order; upgrades are considerably cheaper and come first; and the opening hold barely finishes the first pad.
- v0.9.3: Added §5.12, **the craft and its pad**. The craft is part of its Mission Dock, so a pad upgrade is a craft upgrade. The craft always returns. A failed expedition can lose its robots, and the cargo already loaded with them.
- v0.9.3: Reworded §3 and §5.10 to match: failure can cost a crew, completing the vessel is progression beside upgrades, an empty slot is prepared before it is built, and "never lost" speaks of transport aboard the vessel and not of expeditions.
- v0.9.3: The slot states, prices, upgrade tables, tether, emergency return and recovery target in §5.11 and §5.12 are proposals with first-pass numbers, marked there and listed in §14.
- v0.9.2: Added **workpieces** to §5.8: intermediates that are never held in Resource Storage and live only in the buffers of facilities that work them, or on the lines between. Resource Storage no longer sits between every stage; it sits between every stage except a workpiece's.
- v0.9.2: A storage accepts a workpiece only if it is the buffer of a facility whose type has a recipe consuming or producing it. Read from the recipes, never authored per storage. Every other item is accepted wherever there is room, as before.
- v0.9.2: Added **treatment lines** between a factory and a reactor, and the first revisit chain: Plate Blank and Hardened Blank (workpieces) and Bulkhead (stored). The Matter Reactor's role widens from separation to separation and treatment.
- v0.9.2: Stated in §5.10 that a workpiece is not a fitted module. Both are kept out of Resource Storage, for different reasons and under separate rules.
- v0.9.2: Marked the workpiece passage as belonging to the production-scheduling experiment, to be withdrawn with its ids if that experiment's go/no-go rejects the direction.
- v0.9.1: Added §5.10: equipment, salvage and facility upgrades. A fitted module is an item occupying a socket, so fitting and removing equipment are material movements rather than separate mechanics.
- v0.9.1: Added **salvage** as a second inflow to the material chain. Recycling returns the materials a component was built from, each reduced by a recovery fraction — the component's own recipe read backwards, so salvage is never authored separately from the recipe it mirrors.
- v0.9.1: Added the **conservation invariant**. Because salvage returns a fraction of what a part contained, expedition-exclusive resources come back only from parts already built with them and the build/recycle loop is strictly lossy. The guarantee is arithmetic, not balance.
- v0.9.1: Stated that **fitted modules are not stockpiled** in MVP — such a module is in a socket, a buffer, or in transit, never in Resource Storage. There is no spare-parts inventory, and removal and recycling are one flow rather than a choice.
- v0.9.1: Adopted **socket** for the equipment holder, since *slot* already names an authored facility position on the schematic. Flagged that **Fitted Module** and the shipped bulk *Robot Module* commodity still share a name and need separating before implementation.
- v0.9.1: Split salvage across both production facilities: the Factory disassembles, the Matter Reactor purifies.
- v0.9.1: Stated that facilities are upgraded in place by a Factory-built **specialized construction unit**, making Factory occupancy the cost of an upgrade. §5.3's exclusion of freeform placement is unaffected.
- v0.9: Added the production layer: the four schedulable facility kinds on the schematic, and the rule that passive systems are state cards rather than nodes.
- v0.9: Replaced per-ore raw materials with **Matter Mix** and the five standardized reactor outputs.
- v0.9: Named the **Matter Reactor** as the separating tier and stated that it is not the Power Core. It supersedes the refineries of Appendix 1.
- v0.9: Added the **Emergency Hydrogen Extractor**, the emergency-synthesis path, and the recovery invariant.
- v0.9: Updated the facility-node lists in §5.2 and §10 and the production chain in the MVP table to match.
- v0.8: Added SCADA-like Vessel Schematic as a core PC presentation and diagnostic layer.
- v0.8: Explicitly rejected classical base-building as an MVP/core direction.
- v0.8: Clarified that the schematic is informational, diagnostic, and navigational, not the primary planning control.
- v0.8: Added node/line status, utilization, line capacity, bottleneck explanation, root-cause display, and quest-readiness highlighting.
- v0.8: Updated UX information architecture to include Vessel Schematic as a primary screen.
- v0.8: Updated MVP scope and exclusions to prevent graph-editor and room-placement scope creep.
- v0.8: Added technical concepts for VesselGraphDefinition, FacilityState, TransportLineState, ReadinessEvaluator, and SchematicViewModel.
- v0.8: Preserved operational time, storyline-driven quests, deterministic systems, failure-as-telemetry, autonomous missions, and C# .NET 10 simulation-core direction from v0.7.

## Appendix A - Glossary Updates

| Term | Meaning | Used For |
|---|---|---|
| Vessel SCADA Schematic | Blueprint-like operational display inspired by SCADA systems. Shows vessel state, line load, utilization, bottlenecks, alerts, and quest dependencies. | PC control-room overview. |
| Facility Node | A schematic node representing a vessel system such as reactor, fabricator, storage, robotics bay, forensic analyzer, or stabilization array. | Status display and navigation target. |
| Transport Line | A schematic edge representing flow of energy, materials, data/evidence, drones, or stabilization support. | Throughput and capacity visualization. |
| Utilization | Recent operational percentage showing how much of a facility or line capacity was actually used. | Performance diagnosis. |
| Blocked Reason | Explicit reason a process or system did not advance: missing input, facility busy, power cap, compute deferred, storage full, safety lock, route unsafe, or prerequisite missing. | Player feedback and root-cause analysis. |
| Root Cause | Highest-priority explanation for an observed underperformance or blocked state. | SCADA inspector and reports. |
| Dependency Highlight | Temporary visual trace showing which vessel systems affect a selected quest, process, facility, or alert. | Readiness diagnosis. |
| Navigation Hub | A UI surface that lets the player jump from a summary problem to the screen where it can be fixed. | Schematic interaction model. |
| Attention Load | Report metric describing how much supervision a system requires. High load means more interruptions, alerts, manual intervention, and unresolved bottlenecks. | TimeFlow and automation quality feedback. |
| Matter Mix | Bulk material recovered by expeditions, carrying a composition profile determined by the site or stratum. | The single raw input to the production chain. |
| Matter Reactor | Facility that separates Matter Mix into standardized resources under a selectable processing mode. Not the Power Core. | Production node and optimization decision. |
| Processing Mode | The selected conversion a Matter Reactor runs, trading processing time, energy and yield against which output is favored. | Reactor optimization. |
| Mission Dock | Facility that receives expedition cargo and stages outbound missions. Connected to Resource Storage only. Shown to the player as a Launch Pad. | Production node; mission staging. |
| Craft | The part of a Mission Dock that is shifted into another stratum and pulled back to its own pad, wherever the vessel has moved (World Rules §4.2). Upgraded with its dock, and never lost. | Expeditions. |
| Stratum, Refuge, Lagging Stratum, Shift | The worlds beyond home, the clocks they keep, and how the vessel reaches them. Defined in `docs/design/world-rules.md`, §2 to §4. | The setting of every mission. |
| Space Preparation | The expensive work that makes a never-started slot ready for a facility to be built in it. | Completing the vessel. |
| State-Card System | A passive or support system shown as a compact status card rather than a schematic node: Power Core, Stabilization Array, drives, research systems. | Keeps the schematic to what can be optimized. |
| Emergency Dust Collector | Passive collector sweeping void dust at a very low rate, outside the automation graph. | The recovery floor. |
| Emergency Separation | Intentionally inefficient reactor process separating low-tier material out of void dust. | Path back to expedition capability. |
| Socket | A named place on a bot's frame for one kind of fitting: tool, thruster, power, sensor or defense. A facility's upgrade socket, which §5.10 makes a storage location, is not built. Not to be confused with a facility *slot*, which is an authored position on the schematic awaiting construction. | Equipment, refit and upgrade. |
| Frame | What a bot is built on for life: the Hauler or the Surveyor. It gives the bot its first letter, its size, its volume, its mass and its sockets. Its size says which fittings it takes, and its tool, not the frame, what the bot is for. | Bots. |
| Fitting | What goes in a bot's socket, such as a laser, a thruster or a power core. It is no item and is never stocked: a factory makes it as part of the job that fits it. | Bots. |
| Purpose | The work a tool does: mining rocks, the story's missions or fighting drones. A site takes bots of one purpose, and a bot's program is written for one. | Missions; bot programs. |
| Design | What a new bot is to be: a frame, what goes in each socket, and a program. The player's to fill by hand, by AUTO FIT or as a copy, and free until it is ordered. | Robotics. |
| Fitted Module | A facility's upgrade in its socket (§5.10), not built. For a bot the word is Fitting. **Distinct from the bulk Robot Module commodity of the factory chain**, which is stored normally. | Facility upgrades. |
| Refit | One order in one factory that changes any number of a bot's fittings in one visit. The bot leaves the hangar when the factory loads the job and comes home changed (§5.13). | Changing what a bot can do. |
| Salvage | Recycling an obsolete component into the materials it was built from, each reduced by a recovery fraction. The component's own recipe, read backwards. Not built: a part taken out of a bot becomes Scrap. | Returning spent equipment to the material chain. |
| Room | A Factory or a Matter Reactor: a facility that makes things, by its program. | Production. |
| Order | The player's task: an amount of one product, by one recipe, in one facility, and where the goods go. It plans no parts. Never edited: it is held, cancelled or ordered again. | Production. |
| Job | What a facility is making now, or waits to load for: a product and an amount of it. It starts with its load and, once loaded, is finished. | Production. |
| Queued Work | What orders ask of a facility, by rank. A program takes it, all of it or some full runs at a time, as the facility's job. Until 2026-12-25, *ordered work*. | Production. |
| Bot | One machine with a name of its own, a tool that gives its purpose, and the program it keeps. Held in the hangar, sent on missions by name, and never interchangeable with another of its frame (§5.13). | Missions; the hangar. |
| Designation | The name a new bot is given, such as `HM-K8`: the letter of its frame, the letter of its tool as first built, and two characters that rhyme. It never changes by itself, and the player may give the bot another. | Telling bots apart. |
| Waiting, Grounded | The two states of a queued mission that cannot fly yet. Waiting: one of its bots is out or in repair, and it flies when the bot is free. Grounded: one of its bots is gone, and it needs a new crew or a cancel. | A pad's queue of missions. |
| Fight | What a trip to a place with a swarm is. Settled at the launch like any trip, flown by the bots' programs and read afterwards (§3, §5.13). | Missions; bots. |
| Tactic | How a bot flies at its enemy, which its program sets: head on, circle, break distance or retreat, the first two with how far off if the program says it. It says nothing of when the bot shoots, which it does whenever it can. | Programs of bots that fight. |
| Find | A tactic, a word or the number on a tactic, of a fighter's program that the vessel learned from a swarm it beat: one that swarm's own program used. Found once, it is never lost. | Programs of bots that fight. |
| Swarm | The drones that guard a place, which all run one short program of their own. How many there are and where they stand is new for every trip; what they are is the place's and stays. | Missions with a fight. |
| Down | A bot or a drone that can no longer fly. A drone that is down leaves Scrap. A bot that is down comes home if one of its crew still flies, and is lost with the whole crew if none does. | Fights; the roster. |
| Repair | A refit that puts a new part of the same make in every broken socket. It costs what the parts cost, and the broken ones leave as Scrap. | Robotics. |
| Simulation | A trip the vessel's computer works out and no craft flies: virtual copies of the player's bots over a field a past trip found, or, for a fight, against twenty swarms of its site. It lands nothing and changes nothing, and is not saved (§5.12). It uses the computer's micro-cores while it is open (§5.9). | Trying a crew or a program before it is sent. |
| Micro-Core | The unit the vessel's computer is measured in. Facilities, their programs, an open simulation and a scan use some. A facility without enough waits, and a scan stands still for all of them (§5.9). | Central Computing; production. |
| Scan | A search the vessel's computer runs for a place to go, in the news of a faster stratum. No craft flies. It works only with micro-cores nobody else needs, and always finds one (§5.9). | Central Computing; finding sites. |
| Location | Where a scan found a site: its coordinates, good for one trip and for a limited time, and then used or obsolete. The vessel holds one. Not the site itself: two finds of one site are two locations (§5.9). | Launches to a found site. |
| Virtual Bot | A bot as a simulation flies it: a copy of the real bot's build as it is now, on its program or on one picked for the simulation alone. Every screen marks it VIRTUAL. The real bot is not touched, wherever it is. | Simulation. |
| Booking | What a task does by existing: it takes what it needs of storage's stock, after the tasks above it. Worked out each time and never kept, so it is always as the ranking and the storage stand. | Storage; order rank. |
| Full Run | The most a facility makes of a product in one run: the energy it delivers in a run over the energy one piece takes (§5.8). A run may make less, and takes as long. | Production; sizes in programs. |
| Need | What every task lacks of an item once storage is handed out, less what is being made or on its way. | How facilities serve each other. |
| Load | Calling a job's materials from Resource Storage, once for a job. It cuts the job to what it brought. | Programs. |
| Rank | An order's place in the one list of orders. A facility's next queued work is its highest-ranked order not held, and storage's stock is handed out in the same order. | Choosing what is made first, and what gets material. |
| Program, Rule | A program is a list of named rules for one kind of facility or one purpose of bot, run top to bottom once a cycle; a rule's lines choose a job, load for it, unload a pad, pick a target or send a bot home, a later line overwriting an earlier one, and `exit` ending the run. The kernel reads the same rules the player does. Shipped programs are cloned, not changed. | Making a facility's choices visible and the player's own. |
| Field | The rocks one mining trip finds: how many, where and how large. It is grown from a number drawn at the launch and kept with the trip, so it is new for every trip and the same however often that trip is loaded or replayed. | Mining trips. |
| Target | The rock a bot's program has chosen to fly to and cut. A bot with no target stays aboard. | Bot programs. |
| Locks | How many other bots of the same crew target a rock. A program that targets rocks with fewer than one leaves a taken rock alone; two bots at one rock share it. | Bot programs. |
| Load, Kit | A load is the material a job brings before it starts, and a kit is that of one of its runs. A program says how much a job is for, in pieces, kilograms or full runs. Until 2026-12-27, *batch*. | Room programs. |
| Set Aside | Stock a task has booked, a room has called or a delivery will take. No other task can take it. What is only booked can be ejected, and is then needed again; what is called and not loaded yet cannot. | Storage. |
| Eject | Throwing a chosen amount of any free stock out of Resource Storage, for good. The way out that always works when storage is full. | Storage. |
| Scrap | What a cancelled factory run leaves, and what a part taken out of a bot becomes: the weight of the material that went in, stored. A reactor recycles it into Basic Metals at 90% when the player orders it. | The cost of changing your mind. |
| Recovery Fraction | The proportion of each build material a recycled component returns. Always below 100%, and per component. | Making the conservation invariant arithmetic rather than balance. |
| Specialized Construction Unit | A Factory-built item that installs into a target facility's upgrade socket to build or upgrade it in place. | Vessel progression without freeform placement. |

> **Final design recommendation**  
> Build the SCADA vessel schematic as a diagnostic and navigational overview first. Let it reveal the health of the system, not become the system editor. The planning depth should remain in the scheduler, doctrine editor, the ranked orders in the inspector, robotics screen, research queue, storage management, and Case Board.

## Appendix 1

> **Superseded in part by §5.8.** The list below is the original post-document review. Its Resource Storage, factory array, dock and fixed-layout decisions all stand. Its *Array of Refineries* is now the **Matter Reactor** array, and its *Power Core* is a state card rather than a node — the Power Core and the Matter Reactor are different systems.

**Post-document review:**  
I think this graph should look a bit different. Maybe we should have a fixed layout (revealing lines and facilities as they are built), only facilities involved in production should be on the graph. I have in mind the following list: Resource Storage (1, global, makes sense to put in center), Interconnected array of factories (I believe 3 or 4 should be the limit), Array of Refineries (2-3, connected), Array of Mission Docks (only connected to Storage), Power Core (probably will need refined materials as a fuel). We will assume simplified power delivery ignoring lines (assuming enough capacity and instant delivery).

## Appendix 2

