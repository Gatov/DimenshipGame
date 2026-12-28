# The Save Format's History in the Kernel Notes, as of 2026-12-28

Status: record. The rules in force are the short ones in `src/Dimenship.Core/CLAUDE.md` (*Save format*), the checks in
`src/Dimenship.Core/State/Save/` and their comments; where this record differs from any of them, it loses.

## Why this exists

The kernel notes told what every save version from 5 to 19 changed, in one bullet of some 6,500 characters that grew with
each version. A session that reads the notes plays version 19 and no other: every older save is refused, and nothing
upgrades one. So the notes now say what binds the version in force, and the history is kept here as it stood on the day,
with a heading for each bullet and no other change. It is not kept up to date: what a later version changes goes in its
own spec and in the comment on `WorldSave.CurrentVersion`.

Many of the checks an older version brought are still made. The notes name the methods that make them, and each method's
comment has its cases. The specs are named here as the notes named them: "the drone swarm spec" is
`docs/superpowers/specs/2026-12-27-bots-fight-a-drone-swarm-design.md`, "the bot equipment spec"
`2026-12-25-bot-equipment-and-robotics-design.md`, "the bots spec" `2026-12-25-bots-are-individuals-design.md`, "the
booking spec" `2026-12-25-tasks-book-their-material-design.md`, "the batch size spec"
`2026-12-27-batch-size-from-energy-design.md`, and "step C" a step of `2026-12-13-launch-holoscreen-design.md`.

## What each version changed

- Saves are **version 19**, in which each socket of a build says whether its fitting is `broken`, and each mission keeps its bots' `names`, one a bot (the
  drone swarm spec, Decision 18). By path are refused: a broken empty socket, a broken part ordered of a factory, names that are not one a bot, are no name or are not the roster's
  while the trip is under way, a mission whose bot is off the roster unless the newest that names it is `Lost`, and a `Lost` one with nobody
  gone or no swarm at its site (`CheckNames`, `CheckLost`, `CheckMadeWhole`). Who fell is not worked out again, or a retuned weapon would refuse a campaign. Version 18 counts lots (`lots`, `lotsDone`, `runLots`, `startedLots`; batch size spec) and has `ticksDoneThisRun` where version 17 had work done, and no `runActive`
  or `energyChargedThisRun`: a run is in hand while `runLots` is above 0, and its draw follows from its ticks. A `runLots` below 0, 0 with a run
  waiting to be put down, or on a job no facility is on is refused by path; one above a full run is not, since a machine changed in content finishes its run. In version 17 each bot has its `build` (`frame`, and `sockets` in the frame's order, an empty one without its `fitting`) where
  version 16 had `kind`, its `letters`, and a `factory` where it may be instead of a hangar or a mission; serials are counted by `letters`; `newBotPrograms` name a `purpose`, and a
  bot's program is `for` one. `bots.homebound` holds the units on their way to a hangar, and an order's job may be an `assemble` (its `design`) or a `refit` (`bot`, `fromBuild`, `toBuild`).
  Letters are held to their form and never to the catalog's of today, so a letter changed in content refuses no campaign. A homebound unit with no
  bot or a bot with no unit, a refit whose bot is not where its factory says, and a held refit whose bot has left are refused by path (`CheckHomebound`,
  `CheckRefits`). Each mission has its `builds`, one a bot. A lost fitting, one in a socket of another kind, sockets that are not the
  frame's, a build over its volume, builds that are not one a bot and a build on another frame than its bot's are refused by path
  (`CheckBuild`, `CheckMissions`). Version 16 added the roster, `bots` (each bot's id, serial, name, program, and a hangar or a mission; and the
  counters), each mission's `bots`, and `newBotPrograms` where version 10 to 15 had `launchPrograms`. A bot in no place or in two,
  an id or serial given twice or never given out, a name no command would have left or two bots share, a hangar whose bots are not its stock, and a trip whose bots are
  not on it, or not the kinds its manifest took, are refused by path (`CheckRoster`). In version 15 an order has exactly one job, and each facility writes `programTasks` (its `Standing`: a recipe and batches, empty when it has none) where it wrote `waiting`; a task of no batches, of more than a program can ask for, a second of one recipe, or one its facility cannot run is refused by path. Version 14 dropped what nothing in the kernel used (#108): the compute budget, reservations, robots,
  the mission's robot group, and a facility's efficiency, integrity and installed programs. **Do not declare state ahead of
  the system that uses it**: each such field is carried through the seeder, the save and the tests for nothing, and the
  version moves anyway when the real one arrives. Version 13 is where a mission to a rock field carries its `fieldSeed` (seeded rock field spec, Decision 1), required
  at a field and refused at a timed site, and a bot's program may hold `CargoFillIs`. Version 12 has trips over a fixed field
  this build cannot fly, so it is refused. In version 12 a rule became a name and a body, and `exit` is a step (named rules spec), so a program of version
  11, whose rules have kinds (`"rule": "job"`), is refused. Version 11 made a target a kind and its stages (target picker
  spec), so a crew or player program of version 10, written `nearest rock with locks`, is refused. Version 10 added each mission's `crew` (the programs its bots launched with, copied whole, in bay order, as
  `WrittenProgramDto`, so editing or deleting a program never changes a trip under way), its `bays` (the bay each bot
  flew from, one per bot, going up, within the pad's craft; anything else is drift at `.bays`) and the world's
  `launchPrograms` (each bot type's launch default the player set). A crew whose count is not the trip's bots, a crew
  program `ProgramCheck` faults or whose `for` is not what the bot flying it was for, and a launch default naming a lost purpose or
  program are drift, by path. Version 9 added the player's `programs` (id, label, kind and rules in the content's own form, `RuleDto`; a chain of else ifs nests two JSON levels to a choice, so the save and the content reader allow 256), each facility's `waiting` (optional), and no `batchRuns`. Version 8 made a facility's `program` optional (the extractor has none; a commandable one without, or with one of another kind, is drift) and let a room's batch name a task no order owns. Version 7 added the room programs: `orders` (every order the book keeps and the rank
  as its own list of ids), each facility's `program`, `batch` (optional), `pendingScrap`,
  `wait`, `missing` (optional) and `somebodyIsMakingIt`; the utilization arrays are `waitingForDelivery`,
  `missingMaterial` and `storageFull` where they were `waitingInput` and `waitingOutput`,
  and each task's `purpose` (required) with `forJob` / `forOrder` (optional). It carries no plan, claim,
  task condition, priority or per-task hold: a field outside the DTOs is refused as unknown, never
  half-read. A rank
  that is not exactly the unfinished orders once each, a job that is no facility's work (a production with a run
  count, a new bot or a refit) or is another order's, a batch for no order's job in that room, and a haul
  naming an order or job that is gone are reported by path; a program the catalog lost is drift.
  Version 6 added each facility's `space` and the vessel's `preparation` (unfinished vessel spec
  Decision 9); `preparation` is optional (null on a whole vessel) and a space's `supplyLine` is too; its
  prices are restored from the save and never compared with the scenario's, so a retune is not drift,
  while a changed supply line or bare slot is, at `vessel.facilities[i].space`. A space no play could
  leave (fitted past its price, ready short of it, built while not ready, starts fewer than spaces
  started) is reported by path.

## Why every older save is refused

- **Every save before version 19 is refused, and nothing upgrades one** (the owner, 2026-12-16; version 10 by the mining
  bot programs spec, 2026-12-20; version 11 by the target picker spec and version 12 by the named rules spec, 2026-12-21; version 13 by the seeded rock
  field spec, 2026-12-23; version 14 by #108, 2026-12-24; version 15 by the booking spec, version 16 by the bots spec,
  version 17 by the bot equipment spec, 2026-12-25, version 18 by the batch size spec, 2026-12-27, and version 19 by the drone swarm spec, 2026-12-28):
  `This save is version {n}. This build plays by new production rules and reads version 19 only.` A version 6 world is
  plans, claims and queues, and no order, rank or batch can be made from them without guessing, so there
  is no upgrader and no upgrader seam. No released build wrote a player save, and the demo's checkpoints
  are re-recorded by `tools/Dimenship.DemoCheckpoints`. A holding the world cannot back is reported, never clamped.

## The story's two facts

- **The save carries the story's two facts, `storyLocks` and `storyFlags`, and they came in version 5** (step C): no
  released build wrote a v5 save, so adding them needed no bump, and the demo's checkpoints
  were re-recorded with them (`"storyLocks": false`, `"storyFlags": []`, and nothing else moved). Both are
  required and read through `SaveFields`, so a save missing one is a reported error. The flags are written
  sorted by an explicit ordinal sort, as `progress.flags` is, and written even when empty. Two drifts are
  reported and never absorbed: a save whose `storyLocks` differs from its scenario's (the report names the
  scenario), and a recorded flag no site's `unlock` names (at path `storyFlags`, the flag named, not
  indexed, because the world holds a sorted set and an index would not match a hand-edited save).
