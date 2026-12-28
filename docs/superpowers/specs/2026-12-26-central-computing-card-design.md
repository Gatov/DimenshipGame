# The Vessel Has a Central Computing Card: Design

Date: 2026-12-26
Status: Built, 2026-12-26. Approved by the owner the same day, who chose variant B, Nameplate, from a mockup of three.
The plan is `docs/superpowers/plans/2026-12-26-central-computing-card.md`, and its *As built* says what differs. Four decisions below are marked **my call**:
they were proposed by the session that wrote this, and the owner approved the spec with them in it.
**Replaced in part, 2026-12-28**, by `docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md`: the computer's figures are live, its unit is the micro-core and not the PFLOPS, it draws from
the vessel's energy, its numbers are in the catalog, and its card has a chart. Where the two disagree, that one wins.

## Goal

The vessel has a computer the player can see and select: a card on the base graph that says what the machine is and
what it offers, and a side panel with its figures and one button a service. It is the home of the Simulation that
issue #115 is designing, and later of research. Today neither service exists, and the card and the panel say so.

## Source material

The owner, 2026-12-26, in the conversation that brainstorms issue #115:

- "a facility (like power) Central computing, that for now will allow Simulation. Also, we could add any 'research' if
  we need it in future to that facility."
- "Side panel will show its specs (can just show some FLOPS or whatever and some power consumption) and buttons on what
  it can do for us (Simulate and Research stubs). But it should make a few variants and show for approval before
  proceeding."
- It is there from the start, as power is, and nothing has to be built to get it.
- Chose **variant B** of three, shown as pictures.

In the repository:

- `docs/design/game-design.md` §5.9, *State-card systems*: the Power Core, the Stabilization Array, drives, research
  systems and similar support systems are state cards and not optimization nodes. §5.8's design rule says the same.
- `docs/superpowers/specs/2026-12-15-base-graph-bus-layout-design.md`: the grid. Row 0 holds the reactors (columns 0
  and 1), the collector (2) and power (4). Column 3 of row 0 is empty.
- `dimenship/scripts/ui/focus/PowerCard.cs` and `InspectorModel.Power`: the one state card the game has, which this
  one is built beside.
- `docs/art/central-computing/`: the three variants as pictures, the page they were taken from, and notes on each.
  `B-nameplate.png` and `cards.png` are what this spec builds.
- Issue #115 (the Simulation) and issue #132 (an upgrade that summarises a simulation over many fields).

## Approaches

Three variants were drawn (`docs/art/central-computing/notes.md`).

- **A, Instrument.** Power's twin: compute is a pool, and the card shows a load and a bar. The two commands stand side
  by side at the panel's foot and a press of a stub is answered in a sentence. It commits the game to work taking
  compute from a pool before anything is known to take any, and until then the bar stands at 0.
- **B, Nameplate.** The card says what the machine is and what it offers: the compute figure, the power, and a line a
  service with its state. The panel has the two figures large, a sentence on what the machine is for, and a box a
  service with its own button, which is off until the service exists. It assumes nothing about the Simulation.
- **C, Console.** The card says what the machine is doing (`IDLE`, `SIMULATING`) and carries SIMULATE itself. A press
  of a stub raises the projector glass with a plate. It commits the Simulation to opening on the glass and to a run
  having a state and a history, both of which are issue #115's to decide.

**The owner chose B.** It is the one that decides nothing on the Simulation's behalf, it has no control that can be
pressed to no effect, and a service added later is one more box and one more line.

## Decisions

### 1. Central Computing is a state card, there from the start

It is drawn on the base graph as the power core is: a card in a cell of the grid, with no lines to it, that is
selected like any other card and wears the same halo. Nothing builds it, it is never unbuilt or bare, and it has no
queue, no program, no storage and no order. The kernel's engine, state and save do not know it exists.

*Why:* GDD §5.9 lists research systems among the state cards, and the owner asked for "a facility (like power)". A
kernel facility would need an archetype, a slot, a construction unit and a place in the tick, for a machine that today
does nothing the simulation can observe.

### 2. Its cell and its figures are authored on the scenario

A scenario may carry `computing`:

```json
"computing": { "column": 3, "row": 0, "badge": "C", "compute": 64000, "powerDraw": 500 }
```

- `column`, `row` and `badge` are a placement, read and checked as `power`'s is: the cell must be free, and the entry
  is refused beside `basedOn`, as every field that authors a vessel is.
- `compute` and `powerDraw` are required inside it, whole, positive, and in milli-units as every quantity is:
  `64000` is 64 PFLOPS and `500` is 0.5 MW, the unit `energyCapacity` is in.
- The entry is **optional**. A scenario without it has no computer: no card is drawn and nothing can be selected.
  `default_vessel` authors it, and `campaign` takes it through `basedOn`.
- `Scenario` carries it as one nullable property, and `BaseGraphLayout` passes the placement on, as it does power's.
  The kernel reads neither figure. They are carried for the shell, as a scenario's `intro` is.

*Why the scenario:* where a card is drawn is the scenario's, and `energyCapacity`, the vessel's other capacity, is
already a scenario field. A cell hard-coded in the shell would be the one node nobody can move, which is the reason
`Scenario.Power` gives for being authored.

*Why optional:* power is required because every vessel has an energy pool the engine reads. Nothing reads the
computer, so a test tree or a later scenario without one is a valid vessel, and no existing test tree has to change.

*Rejected:* a record of its own in the catalog (one more required file for one record, and the vessel's capacities are
the scenario's); constants in the shell (the owner tunes numbers in content); a sink in `sinks.json` that no scenario
names, read by the card for its figure (a sink that draws nothing would give "sink" a second meaning).

### 3. The power figure is shown and not drawn (my call)

`powerDraw` is a figure on the card and the panel. The vessel's energy does not pay it: Power's `DRAW` does not include
it, and nothing in the energy balance, the demo's checkpoints or a replay's hash changes.

*Why:* the figure is a placeholder the owner will tune. Making it real is a content edit and no engine code (a sink in
`sinks.json` that the scenario names, as it names the Stabilization Array), but it changes the world for a placeholder:
the vessel built out draws 9,300 of its 10,000 at rest, so the loader refuses any sink over 700, working rooms draw
more than their standing figure, the thirteen checkpoints are recorded again and every replay hash moves.

*What it costs:* two cards in one row disagree. Central Computing says 0.5 MW and Power's total does not count it.

*When it becomes real:* `powerDraw` leaves the `computing` entry, a sink named by the scenario replaces it, and the
card reads its figure from `WorldSnapshot.Sinks`, as the power card reads the Stabilization Array's. That is a ticket
of its own.

### 4. The card

As drawn in `docs/art/central-computing/cards.png`, variant B. It is a `NodeCard` in an ordinary 220 by 128 cell.

| Part | Reads | Drawn as |
| :--- | :--- | :--- |
| Badge | `C` | The scenario's `badge` |
| Icon | A chip with three pins a side | `facility/computing.svg`, new, one white path on the 40-unit square as every facility icon is; its path is in `docs/art/central-computing/mockup.html` |
| Title | `CENTRAL COMPUTING` | The card's name |
| Headline | `COMPUTE` `64 PFLOPS` | Caption and value, the value in `TextTitle` |
| Row | `POWER 0.5 MW` | A reading, `TextDim` |
| A row a service | `SIMULATION · NOT INSTALLED` | The service's icon and words: `TextFaint` while not installed, `TextPrimary` once it reads `READY` |

- Both figures go through `Units.FormatCompact`, as the power card's do.
- The card has no meter, no gauge and no button. With two services it uses three rows under its header and fits its
  cell; a third service still fits, and a fourth does not, which is then a design question and not a smaller font.
- It never fades, because it is never unbuilt.

### 5. The side panel

As drawn in `docs/art/central-computing/B-nameplate.png`. Selecting the card shows, top to bottom:

1. The heading: the chip icon, `CENTRAL COMPUTING`, and `VESSEL COMPUTER` under it.
2. Two tiles side by side: `COMPUTE`, `64`, `PFLOPS` and `POWER`, `0.5`, `MW`. The number is `FontNumeric` in the
   Value face, `TextTitle`; the caption and the unit are `Caption`. The picture's `0.50` is `0.5`, as
   `Units.FormatCompact` writes it on the card.
3. One sentence on what the machine is for, in the Prose face: *Does the vessel's heavy calculation: simulations of a
   trip, and research when there is some.*
4. `SERVICES`, as a heading row.
5. A box a service: its icon and name, its state as a chip at the right, one sentence on what it does, and its button
   across the box's width.

The panel keeps the inspector's rules: nothing in it asks for width, so a sentence wraps and the two tiles share the
column equally.

*Why tiles and not rows:* the owner chose the variant that reads the two figures at a glance, and the machine has only
two. They are controls of this subject's section, since `RowList` draws a name and a value and nothing larger.

### 6. A service is a record in the shell model, and both are not installed

`Dimenship.ShellModel` holds the vessel computer's services in one table, in the order they are shown:

| Service | Icon | What it does (the box's sentence) | Button | Today |
| :--- | :--- | :--- | :--- | :--- |
| Simulation | `status/active` | Fly a copy of your crew over a field a past trip found. Nothing aboard changes. | `SIMULATE` | Not installed |
| Research | `control/search` | Nothing to research yet. | `RESEARCH` | Not installed |

A service is **installed** or not. Installed, its chip reads `READY` in the accent's fill, its card row reads
`SIMULATION · READY`, and its button is live. Not installed, the chip and the row read `NOT INSTALLED` and the button
is disabled.

- Whether a service is installed is a fact of the build: the table says so, and it becomes true in the change that
  builds the service. It is not content and not state, since no player action installs one today. If research is later
  unlocked in play, that is a state the kernel owns and a design of its own.
- `InspectorModel.For` answers a view of a new subject for the card's selection, from the scenario's figures and this
  table, and a model test holds its words. The Godot section draws what it is handed and decides nothing.

*Why a table in the shell model:* which rows, words and commands a screen shows is `Dimenship.ShellModel`'s, and nothing
under `dimenship/scripts/` is reached by a unit test.

### 7. A stub is a disabled button, and no command exists for it yet

A service that is not installed has its button disabled, in the look a disabled main command has (no fill, the
hairline border, `TextFaint` text), and its tooltip says `Not installed yet.`. It cannot be pressed, so nothing has to
answer a press.

No handler is added to `ShellActions` for either service. Every handler there is required so that one left unwired is
a compile error, and a handler that does nothing would defeat that. **Issue #115 adds `SimulateRequested` with the
screen it opens**, marks Simulation installed, and the button then wears `ApplyPrimary` as the panel's main command.

*Why not a press that answers:* the owner chose B, whose stub this is. A button that can be pressed to be told it does
nothing teaches the player to stop pressing it, and the box already says the same in words.

*At most one main command:* while Simulation is the only installed service its button is the panel's one filled
button. When a second is installed the two cannot both be the main command, and that panel is redrawn then.

### 8. The words and the unit (my call)

- The name is **Central Computing**, the owner's words, on the card and the panel.
- The compute unit is **PFLOPS**, written whole everywhere. The owner asked for "some FLOPS or whatever", and a
  figure with a real unit reads as a specification where an invented one would need explaining.
- `NOT INSTALLED` and `READY` are the two states. `SIMULATE` and `RESEARCH` are the buttons' first words, and neither
  collides with a word the rehearsal finds a button by (BUILD, ASSEMBLE, `FIT …`, LAUNCH, UNLOAD TO HOLD).
- The numbers, 64 PFLOPS and 0.5 MW, are placeholders. Nothing is balanced against them.

### 9. Compute is a figure and not a pool (my call)

The compute figure is a specification the panel states. Nothing takes from it, the card shows no load, and no order,
program or service is refused for want of it.

*Why:* nothing uses compute yet. `docs/design/programming.md` §7.2 proposes a compute cost for advanced logic, and issue
#132 asks whether a summary over many fields should cost any; both are open, and a pool with nothing drawing on it is a
bar that stands at 0. When one of them is settled the figure becomes a capacity, and the card can gain variant A's bar
then.

## Non-goals

- **The Simulation itself**: its screen, what it flies and what it reports are issue #115's. This spec gives it a box,
  a button and a card row to turn on.
- **Research**: what is researched, and how a service comes to be installed in play.
- **Upgrading the computer** (issue #132).
- **A real power draw** (Decision 3), and compute as something work takes (Decision 9).
- **A layout that gives cards with no lines a row or column of their own.** The card takes the one empty cell of row 0.
- **Any change to the engine, the state, the snapshot or the save.** The save version stays 17 and the manifest's
  `contentVersion` is not moved, so the recorded checkpoints still load.

## What is left to the builder

- The names of the new types, and whether the scenario's entry is one record or a placement and two figures.
- How the section draws its tiles and boxes (`ShellTheme.Tile` and `ShellTheme.Box` exist), and where the service's
  sentence wraps.
- The chip's exact fill for `READY`. The picture uses `ShellTheme.Chip(active: true)`.
- The notes that go with the change: `dimenship/content/CLAUDE.md` for the scenario field, `dimenship/scripts/ui/focus/CLAUDE.md`
  for the card, `dimenship/scripts/ui/CLAUDE.md` for the inspector's new subject, and the scenario's own `notes`.

## Done when

- A new Sandbox and a new Campaign open with the Central Computing card at column 3 of row 0, between the Emergency
  Dust Collector and Power, with no lines to it, reading `COMPUTE 64 PFLOPS`, `POWER 0.5 MW` and a row for each of the
  two services.
- Selecting the card shows the panel of Decision 5, with both buttons disabled and both boxes reading `NOT INSTALLED`.
  Tab reaches the card and Enter selects it, as for every card.
- The loader reads `computing`, refuses it in a taken cell, beside `basedOn`, and with a missing, fractional or
  non-positive figure, each as a collected error naming its field; a scenario without it loads and draws no card.
  Loader tests hold each.
- A shell model test holds the panel's words and the services' states, and one that every service has an icon.
- `OnTheShippedVessel_NoTwoEdgesCross` still holds, and no route of the shipped vessel moves.
- The quick and Medium suites pass, and `tools/replay-diff.sh --base-content master` reports no difference, final-state
  hashes included (the base build refuses a scenario with a field it does not know, so it is given its own content).
- The exported build's `--verify-checkpoints` still prints thirteen `ok` lines without a re-recording.
- The game was run once and the card and the panel were looked at, at 1920 by 1080 and at 1536 by 864.
