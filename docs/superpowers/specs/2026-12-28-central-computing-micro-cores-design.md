# Central Computing Has a Limited Number of Micro-Cores: Design

Date: 2026-12-28
Status: Built, 2026-12-28, and approved by the owner the same day. The plan is `docs/superpowers/plans/2026-12-28-central-computing-micro-cores.md`, and its *As built* says what differs. Decisions marked **my call** were proposed by the session that wrote this.

## Goal

Central Computing (CC) becomes a machine with a limit. The vessel's facilities and their programs keep part of it busy, a
simulation or research needs a set part of it free, and it draws more power the busier it is. The player reads how busy it
is on its card, and has to choose what it is spent on.

## Source material

Issue #141, and the owner, 2026-12-28:

- "It should consume power per tick linear to units used (A+B*n where n is the number of units). Include units usage by from
  all facilities and their programs (programs should be small), usage is calculated as a float, not as integer (some cores
  can be partially busy)." Then: "you can use fixed point."
- "Giving it a task for research or simulate needs a specific number of units. Initial CC should be able to run all we need
  for demo +MAX (simulation, research ) +10%, but it shouldn't be able to run all + simulation + research."
- "It also needs indicator on card as a CPU busy chart for a moving period (or just current if chart is too complex)."
- "simulation doesn't need a game time, while simulation is active, CC is busy with it until player closes it."
- Of three ways to share the micro-cores: "Counted live."
- On two questions the design's review raised: the vessel's power goes from 10 to 11 MW, and SIMULATE stays off while its
  micro-cores are not free.
- 2026-12-27 (GDD §5.9): the unit is the micro-core, a facility takes some for its level and a little for its program, and a
  bigger computer takes more power.

It replaces Decisions 3 (a drawn figure is not a real draw), 8 (PFLOPS) and 9 (a figure and not a pool) of
`2026-12-26-central-computing-card-design.md`, and part of Decision 3 of `2026-12-27-trip-simulation-and-analysis-design.md`
(nothing of a simulation is a command).

## What exists

Read from `master` at `7f9fb1e`.

- `computing` in a scenario gives a cell and two figures, `compute` and `powerDraw`. `ComputingReport` words them. No tick
  reads them.
- Power is a pool of `EnergyLedger.Capacity`, 10,000 (10 MW). Standing draw is added first and unconditionally each tick,
  then each run's charge, which may be refused (`SimulationEngine.Tick`, `PowerRefused`).
- A room works a batch: material is called, and then its runs are made one after another (`StepRoom`). Nothing limits how
  many rooms work at once except power.
- A simulation is the shell's alone: a setup on the launch screen, then a replay parked in the Missions panel until it is
  closed.
- `PostponeReason.ComputeDeferred` is declared, worded and used by nothing.
- Research does not exist. Its button is a stub.

## Approaches

| | How it shares | For | Against |
|---|---|---|---|
| **A. Counted live (chosen, the owner's)** | A facility uses a little when built and more while it works. Work starts only if its micro-cores are free | The chart moves with the vessel, and production and the computer affect each other | A crowded computer makes facilities wait, so the reason has to be plain |
| B. Reserved up front | A facility and its program book their full share as they are set | Nothing ever waits | An almost flat chart, and idle facilities block a simulation |
| C. Everything slows down | An overloaded computer makes all work slower | Like a real computer | Every time shown would shift, and the cause is hard to see |

## Decisions

### 1. The unit is the micro-core, counted in thousandths

Usage is a whole number of thousandths of a micro-core, as the kernel's other quantities are, and is shown with one decimal:
`12.4`. PFLOPS goes from the card, the panel, the content and the code. A screen says `MICRO-CORES`.

### 2. A computer is content, and the vessel names the one it has

A new catalog file, `computers.json`, holds one computer today, `central_computing_mk1`:

| Field | What it is |
|---|---|
| `capacity` | Its micro-cores |
| `powerDraw` | `A`, what it draws to be on |
| `powerPerCore` | `B`, what each micro-core in use adds |
| `perProgramStep` | What one step of a facility's program uses |
| `simulation`, `research` | What each of the two needs |

A scenario's `computing` keeps its cell and badge and gains `model`, in place of its two figures. The vessel's state holds
the model's id, seeded from the scenario, since the engine is built from the catalog and the state alone. *Why a file and not
figures in the scenario:* a bigger computer is then another entry, and an upgrade changes one id (my call).

A facility archetype gains two required fields, `coresStanding` and `coresWorking`. The first is used from the moment it is
built, and the second is added while it works.

**A vessel may have no computer.** Then nothing is counted, nothing waits for it, and no simulation is offered.

### 3. What is in use is worked out, never stored

In use = for every built facility, `coresStanding`, plus `perProgramStep` for each step of the program it runs, plus
`coresWorking` while it works; plus `simulation` while one is open.

- **A room works from the start of a batch's first run until its last run is put down.** Loading and changing over are not work.
  It holds its micro-cores for the whole batch and not run by run, or the facility declared first would take them back
  every time and the ones behind it would never start (my call).
- **A program costs by its steps**: each condition and each action, once. A rule's name and an `else` cost nothing, or the player would
  save micro-cores by leaving rules unnamed. An empty program costs nothing (my call).
- **The Emergency Dust Collector always counts as working and never waits.** The way back from any loss depends on it (GDD
  §5.9, the recovery invariant).
- **A Launch Pad** uses its standing share and its program's, and is never working.
- **Lines, storage and bots use none.** A bot's program runs on the bot.

One function answers it, and the tick, the snapshot and the two commands of Decision 6 all ask it.

### 4. A batch starts only when its micro-cores are free

When a room has all it needs for a batch's first run, it asks for `coresWorking`. If that much is not free, it waits and asks
again on the next tick. What has started is never stopped: no run is refused for want of micro-cores.

- **Whoever has waited longest goes first**, and nobody passes it. Each room keeps the tick it began to ask, which is saved; two that began
  on one tick go in declaration order. Declaration order alone could leave the last factory waiting for ever (my call).
- **One room may always work.** If no room is working, the first in line starts even when the micro-cores do not suffice, and
  the computer then reads more than 100% busy. Otherwise a long program, or an open simulation, could stop all
  production, and the player might not find out why (my call).
- **The wait has a name.** `RoomWait.NoCores`, appended, reads as `NO POWER` does: throttled, and counted as such. Its sentence is
  `WAITING FOR MICRO-CORES: NEEDS 4, 2.1 FREE`, and while a simulation is open it adds `· A SIMULATION USES 8`.
- **The order planner does not reckon with it.** Which factory would finish first is still judged by work and changeovers.

### 5. The computer's draw is real, and is paid first

Each tick CC draws `A + B × n`, where `n` is what is in use as the tick begins, rounded down to a whole unit of power. It is
standing draw, added beside the Stabilization Array's and never refused, so a shortage of power stops factories before
the computer (my call). It counts in the vessel's draw and reserve like any other.

**The vessel's power goes from 10 to 11 MW** (the owner), which is `energyCapacity`. At 10 MW the finished vessel runs three factories or
reactors at full load today and would run only one beside the computer. At 11 MW it runs three again, at about 10.6 MW, and
micro-cores are what stops the fourth.

**The loader counts a full computer**, `A + B × capacity`, in its check that a scenario's standing draw fits its power.
That check promises that no campaign authors more than it can power, and an idle computer would let one through (my call).

### 6. An open simulation keeps the computer busy

- **It is open from the press of SIMULATE until the player closes it.** That covers the setup, the trip playing, and going
  back with CHANGE CREW. Closing the setup with nothing playing closes the simulation; closing it over a trip still
  playing goes back to that trip. Featuring another feed closes the trip today, and so closes the simulation.
- **It takes no game time**, and still works while the game is paused.
- **It needs its micro-cores free at the press.** Until then every SIMULATE button is off and says why and what helps:
  `NEEDS 8 MICRO-CORES, 3.1 FREE. HOLD AN ORDER TO FREE SOME.` The player makes the room; a simulation does not wait in
  line and stops no production (the owner).
- **While one is open, SIMULATE on another trip and CHANGE CREW still work.** The new one takes the open one's place and its
  micro-cores, as opening one replaces the other today. No command is needed, since a simulation stays open.
- **The kernel is told, by two commands**, `OpenSimulation` and `CloseSimulation`, since usage changes the power draw. The state
  holds one fact, that a simulation is open. Which trip and crew stays the shell's, unsaved as today.
- **It can be closed from the computer's panel too.** While one is open that button reads `CLOSE SIMULATION`, because
  the trip may be parked behind another panel (my call).
- **A loaded save opens with none.** The save records what was true, so the kernel goes on exactly as it would have, and the
  shell sends `CloseSimulation` as it opens such a world, since it has no trip to show (my call).

### 7. Research gets its number here, and its work with #142

The computer's `research` figure is content, shown on the panel, and used by the sizing rule. Nothing runs: no state, no
command and no save field is added for a task that does not exist. For #142 this settles two rules: research needs its number
free to start, and when a room is waiting for micro-cores that research holds, research pauses and goes on later. Production
never waits for research.

*Changed, 2026-12-29*, by `docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md`, Decisions 2 and 3: research is a scan for a site, with a state, a
command and a save field. It may be started with too few micro-cores free, and then waits by itself. It uses only what nobody else needs, an open
simulation included, so it never holds what a room waits for. Production still never waits for research.

### 8. The first computer is sized by a rule, and a test holds it

With `F` for all the facilities of the demo's last checkpoint, working at once on the programs they have there:

- `capacity` is at least `(F + max(simulation, research)) × 1.1`, and less than one micro-core above it;
- `capacity` is less than `F + simulation + research`.

`F` is taken as if all worked at once, whether or not play ever does it, so a demo played differently still fits.

Placeholder numbers, for the owner to tune later:

| | Micro-cores |
|---|---|
| Factory, reactor | 1 standing, 4 working |
| Launch Pad | 0.5 standing |
| Emergency Dust Collector | 0.5 standing, 0.5 working |
| A program step | 0.05 |
| Simulation / research | 8 / 6 |
| Capacity | from the rule, about 23 |

`A` is 0.3 MW and `B` is 0.02 MW, so a full computer draws about 0.8 MW.

### 9. The card shows a busy chart

```
CENTRAL COMPUTING
IN USE  12.4 / 23
▂▂▃▅▅▃▂▂▆▆█▆▅▃▂      53%
POWER 0.5 MW
SIMULATION · READY
RESEARCH · NOT INSTALLED
```

- **The chart covers ten game minutes in 60 bars of ten seconds**, the window a facility's utilization already uses. A bar is the
  average over its ten seconds, and full height is the capacity. A bar over it is drawn full, in the warning colour.
- **It is the shell's own memory.** It starts empty with each world and is not saved. The kernel gains nothing for it.
- **It stands still while the game is paused**, and the figure beside it does not: opening a simulation while paused shows at once.
- **If it does not fit the card, a bar of the current usage takes its place**, as the owner allowed, and the chart stays on the panel.

The panel shows the same figures large, the chart, and where the micro-cores go: `FACILITIES 10.0`, `PROGRAMS 1.8`,
`SIMULATION 8.0`. Each service says what it needs. A facility's inspector gains one row, `MICRO-CORES 5.4`, with `PROGRAM 0.4`
beside it, so that a player who trims a program sees what it saved (my call).

### 10. The save moves to version 20

It gains the vessel's `computer` (its model, and whether a simulation is open; absent on a vessel with none) and each room's
tick since it waits, optional. Version 19 is refused, as each version before it was. A model the catalog lost is
drift, and so is a save that has a computer where its scenario has none, or the reverse. A wait on a facility that is not a room, or begun after
the save's tick, is refused by path. The demo's checkpoints are recorded again.

## What the player will notice

- **In the demo, only the figures and the draw.** Everything fits at once, so no room ever waits for micro-cores there. The demo's vessel
  peaks near 6.8 MW, gains about 0.6, and has 11.
- **On the finished vessel, three of the five factories and reactors work at once**, as many as power allows today. All five
  would need about 29 micro-cores of 23. The rest wait, and their cards say for what. A bigger computer is the way out once there is one, and
  it will want more power too.
- **There, a simulation needs a quiet moment.** Its 8 micro-cores are free only while at most one room is working.

## Constraints

- No `float` or `double` in the kernel, no Godot there, and declaration order stays the determinism contract.
- `(catalog, state)` is sufficient: a save and load at any tick, with rooms waiting and a simulation open, changes nothing.
- The demo plays through, and no beat takes longer because of the computer.
- Every slot of the unfinished vessel can still be built and finished, which the replay scripts in `scripts/unfinished/` check.
- No tuning, and no timing measured for its own sake. Only Decision 8's two lines must hold.

## Non-goals

- What research is, and scanning for sites (#142).
- A bigger computer, or upgrading this one (#132 asks about one kind).
- A program for Resource Storage, and one queue for the vessel (GDD §5.9).
- A limit on how long a program may be. Its cost is the only pressure.
- Priorities between facilities that the player sets.

## Build order

1. **The kernel**: the content, what is in use, the waits, the draw, the two commands, the save, and the rule's test.
2. **The screens**: the card, its chart, the panel, the inspector's row, the SIMULATE buttons, and the simulation's opening and closing.

Another branch, `claude/simplify-wave-1`, is reworking parts of the kernel. Whichever is merged second takes on the other.

## Documents that change with the build

`docs/design/game-design.md` (§5.9: the direction becomes the rule, and "nothing schedules the computer" goes; §5.12; the glossary and a
revision note), `docs/design/programming.md` (§7.2, the compute cost), `docs/design/balance.md` (the computer's numbers, and 11 MW), the two specs named
above, issue #15 (its *Compute* part is done by this), and the nested `CLAUDE.md` files of the code each step touches.
