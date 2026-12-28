# The simplification round's ledger

Status: Open, 2026-12-28. What a component's pass found and did not do, for step L1 of
`docs/superpowers/plans/2026-12-28-simplification-round.md`.

One section a component. An entry says where it is, what it costs, the fix, and why it was not done in the pass. Lines are as the
pass left them.

## 1. The save

### Faults, which a pass may not mend

Each was seen on the starting commit (`f004dd6`), on the demo's last checkpoint or on a save out of random play, with one thing
changed. No game writes such a save: it takes an edit by hand or a damaged file.

- **An empty entry in a saved list throws out of the load.** `"tasks": [null]`, and the same in the storages, facilities, lines,
  orders, missions and alerts, ends in a `NullReferenceException` out of `WorldSave.Read`, whose promise is a list of errors. Only
  `storyFlags` is guarded. Fix: `SaveFields.Each` reports an entry that is null and leaves it out. All those lists are read
  through it since this pass, so it is one place for all but a
  program's rules: a null step, or a null rule, throws out of `ProgramJson.Read` (`Content/Json/ProgramJson.cs:225`, `282`), which the
  content loader reads through as well, and which wants the same said in its own `Steps`. Not done: a save that threw would be refused in words.
- **Two facilities of one id load, and the engine then throws.** `Resolver` (`Simulation/Resolver.cs:24`) makes a dictionary of them,
  so the `ArgumentException` comes when the engine is built, long after the load said yes. Two storages, lines, tasks, missions
  or alerts of one id load and play, and nobody has said which of the two is meant. Orders and bots are checked. Fix: one check of
  the ids of each list. Not done: it refuses what loads today.
- **A storage that is not aboard is not missed.** `vessel.hold`, a facility's `localStorage` and a line's `from` and `to` may name any
  storage at all: the save loads and plays on for 600 ticks. A `hangar`, a `destination` and a `supplyLine` are checked. Fix: the
  same check for the four. Not done: as above.
- **An older save nested past 64 levels is not told its version.** `PeekVersion` (`WorldSave.cs:107`) reads at the parser's own depth of
  64, and the save's reader at 256. An older save with a program that deep and a field since dropped is refused in the serializer's
  words. Fix: `MaxDepth = 256` there too. Not done: it changes the words of a refusal.

- **A room's job saved as a haul throws out of the load.** With the `kind` of the task a batch is for changed to `transfer`,
  `TaskInstance.Job` (`Production/TaskInstance.cs:191`) throws an `InvalidOperationException` before any check has said so. Fix: the check of
  a batch asks `IsJob` first. Not done: a save that threw would be refused in words.
- **A line may be of any length.** `lengthTicks` is held to at least 1 and to no most, and `VesselState.SizeBelt` adds a slot a tick, so a
  line said to be 4,000,000,000 ticks long was still loading when the check gave up on it after three seconds. Fix: a most, which the content loader
  should then hold a route to as well. Not done: it refuses what loads, if slowly, today.

### Outside the save's files

- **The vessel cannot be asked for one of its own by id.** 11 checks of the save scan `Vessel.Facilities`, `Storages` or `Transports`, mostly
  as `All(f => f.Id != x)` (`WorldSave.Checks.cs:370`, `425`, `437`, `442`, `496`, `501`, `547`, `711`, `717`, `991`;
  `WorldSave.Restore.cs:242`), and so do `EngineOrderWorld.cs:174` and `205` and `SimulationEngine.Orders.cs:58`. Fix: `Storage(id)`,
  `Facility(id)` and `Transport(id)` on `VesselState`, null for none, as the catalog and the snapshot have. No fewer lines, and each
  condition reads as what it asks. Not done: `VesselState` belongs to component 13. `StorageMath` and `Resolver` are no substitute: they need
  the engine's parts, and `Resolver` throws on a repeated id.
- **`CheckBuild` walks a build a second time to learn where it broke.** `WorldSave.Checks.cs:1107` to `1120` repeat the comparison of the
  sockets and the loop over them in `BotBuilds.Fault` (`Content/BotBuild.cs:126`), which answers in words and not where. Fix: a
  `BotBuilds.Faults` that gives each fault with its place in the build, `Fault` the first of them, and `SocketFault` private.
  About 18 lines fewer. Not done: `BotBuild.cs` belongs to component 8.
- **Every caller of `ProgramCheck.Faults` takes the catalog apart for it.** The save (`WorldSave.Checks.cs:62`),
  `SimulationEngine.Programs.cs:188` and `ProgramEditor.cs:321` each pass its items, recipes, kinds of target and purposes. Fix: an
  overload that takes the catalog, as `BotBuilds.Fault` has. The loader keeps the long form, for it has no catalog yet. Not done:
  `ProgramCheck` belongs to component 2.
- **"A room that does this type of work" is asked in two places.** `CanRun` (`WorldSave.Checks.cs:43`) and
  `SimulationEngine.Orders.cs:269`. Fix: one question beside `EngineOrderWorld.IsRoom`. Not done: that is component 10.
- **"A dock that never authored bays has one" is written three times**: `WorldSave.Checks.cs:748`, `Content/SiteWork.cs:60` and
  `ShellModel/Launch/LaunchComposer.cs:166`. Fix: the archetype answers it. Not done: `Archetypes.cs` belongs to component 8.
- **Checking old trips grows with the square of the campaign.** `WorldState.FlewLastOnALostTrip` (`State/WorldState.cs:278`) looks back
  through every mission, and `CheckMissions` asks it of each bot of a finished trip that is gone from the roster. Missions are
  never trimmed. The reviewer's estimate, not measured: tens of milliseconds at 2,400 trips, most of a second at 10,000, and only at a
  load. Fix: one pass that remembers whose last trip was a lost one. Not done: about six lines more, for a campaign nobody has
  played yet.
