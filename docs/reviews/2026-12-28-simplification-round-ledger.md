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
- *Done with component 2:* every caller of `ProgramCheck.Faults` took the catalog apart for it.
- **"A room that does this type of work" is asked in two places.** `CanRun` (`WorldSave.Checks.cs:43`) and
  `SimulationEngine.Orders.cs:269`. Fix: one question beside `EngineOrderWorld.IsRoom`. Not done: that is component 10.
- **"A dock that never authored bays has one" is written three times**: `WorldSave.Checks.cs:748`, `Content/SiteWork.cs:60` and
  `ShellModel/Launch/LaunchComposer.cs:166`. Fix: the archetype answers it. Not done: `Archetypes.cs` belongs to component 8.
- **Checking old trips grows with the square of the campaign.** `WorldState.FlewLastOnALostTrip` (`State/WorldState.cs:278`) looks back
  through every mission, and `CheckMissions` asks it of each bot of a finished trip that is gone from the roster. Missions are
  never trimmed. The reviewer's estimate, not measured: tens of milliseconds at 2,400 trips, most of a second at 10,000, and only at a
  load. Fix: one pass that remembers whose last trip was a lost one. Not done: about six lines more, for a campaign nobody has
  played yet.

## 2. The program language

### Faults, which a pass may not mend

- **A saved program for an Extractor throws out of the load.** `ReadProgram` (`State/Save/WorldSave.Restore.cs:285`) takes any
  `FacilityType` for `for`. No action is a line of a program for an Extractor, and `ProgramCheck.Step` words the refusal by
  `RuleText.Kind`, which throws an `ArgumentOutOfRangeException` for a type that runs none. Seen on the starting commit (`8f270b6`) on
  the demo's last checkpoint, with the pad's program made one for an Extractor and with a third program added. With no rules, or an `exit`
  alone, it loads and nothing is said. Reading the code, a trip's `crew` goes the same way. Fix: the save asks `ProgramCheck.HasPrograms`
  where it reads `for`. Not done: a save that threw would be refused in words, and one that loads would be refused.
- **A step tells of one missing operand at a time.** `ProgramJson.Read` promises every refusal "and not the first", and
  `{"if": "need"}` is refused for its `item` and says nothing of `compare` and `amount` (`Content/Json/ProgramJson.cs:301`, `306`, `309`,
  and a stage's `where`). Fix: read each operand before asking whether all are there, as `Job` does, or say so in the comment. Not done: it adds lines
  to what a refused file or save is told.

### Outside the language's files

- **A property looked up without its kind is written three times.** `RuleText.Property` (`Programs/RuleText.cs:179`) and
  `ProgramBlocks.PropertyOf` (`ShellModel/Programs/ProgramBlocks.cs:251`) are one expression, and its second half is
  `TargetKind.Property`'s (`Content/TargetKinds.cs:59`). "The engine's properties, then the kind's" is written twice as well
  (`ProgramBlocks.cs:247`, `ShellModel/Missions/ReplayReasons.cs:267`). Fix: `TargetProperties.Find(kind, id)` and `TargetProperties.Of(kind)`, each taking a
  kind that may be null. About six lines fewer. Not done: `TargetKinds.cs` belongs to component 8, and the callers to 16 and 18.
- **Two files of the editor take a path's text apart**, which the notes say only `ProgramPath` does: `ProgramBlocks.cs:236` and
  `ProgramEditor.cs:393` both ask `EndsWith("." + ProgramPath.Stages)`. Fix: `ProgramPath.IsStages(list)` beside `IsElse`. No fewer lines. Not done: its
  only callers are component 18's.
- **The editor keeps two of the check's rules a second time.** "Every where above every sort, and at most six" is
  `ProgramCheck.Target` (`Programs/ProgramCheck.cs:356`) and `ProgramEditor.Ordered` (`ProgramEditor.cs:396`), and the most a where may compare with is
  `ProgramCheck.Stage` (`ProgramCheck.cs:415` to `431`) and `ProgramBlocks.cs:333` and `453`. Fix: questions the check answers for both, as `AfterExit` is, a
  stage's place and `MostOf(property)`. With them a constant for `MostAmount / Units.MilliPerUnit`, which the check writes four times and
  `ProgramBlocks` six. Not done: nothing is gained before the editor asks them, which is component 18.
- **Conditions of one shape have no shape in common.** `NeedIs` and `StockIs` hold the same three things, and `StorageFillIs`, `CargoFillIs`
  and `ArmourIs` the same two, so `ProgramBlocks.Slots` and `With` have an arm for each part of each. Fix: abstract records for the two shapes. Not
  done: here they take as many lines as they save, and the gain is component 18's.
- **The words of the nine facts are written again as the blocks' labels.** `ProgramBlocks.For` spells ten labels that
  `RuleText.Words` gives for the same `FactHolds`, and `ProgramBlocks.Plain` asks it for them already. Fix: the label from there. Not
  done: component 18.
- **21 `[JsonIgnore]` on `RuleStepDto` say what the save's context says for every DTO** (`ProgramJson.cs:34` to `95`;
  `DefaultIgnoreCondition` in `State/Save/WorldSave.cs`), and the content's context only reads. Fix: drop them, at least 21 lines fewer. Not
  done: three test files write programs with options of their own (`ProgramJsonTests.cs:17`, `NamedRuleTests.cs:17`,
  `BotProgramTests.cs:109` and `134`) and would have to change with no signature asking for it.
- **Four of the kernel's tests still pass the catalog's lists to `ProgramCheck.Faults`**: `BotProgramTests.cs:28`,
  `FacilityProgramTests.cs:270`, `NamedRuleTests.cs:60` and `RandomBotPrograms.cs:74`. Fix: pass the catalog. (`TargetStepTests.cs:36` has kinds
  of its own and needs the long form.) Not done: they compile as they are, and the tests' helpers are step L2.
