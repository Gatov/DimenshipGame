# The simplification round's ledger

Status: Sorted, 2026-12-30, in `2026-12-30-simplification-round-ledger-sorted.md`, which says where each open entry went. What a component's pass found and did not do, for step L1 of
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
  `TaskInstance.Job` (`Production/TaskInstance.cs:215`) throws an `InvalidOperationException` before any check has said so. Fix: the check of
  a batch asks `IsJob` first. Not done: a save that threw would be refused in words.
- **A line may be of any length.** `lengthTicks` is held to at least 1 and to no most, and `VesselState.SizeBelt` adds a slot a tick, so a
  line said to be 4,000,000,000 ticks long was still loading when the check gave up on it after three seconds. Fix: a most, which the content loader
  should then hold a route to as well. Not done: it refuses what loads, if slowly, today.

### Outside the save's files

- **The vessel cannot be asked for one of its own by id.** 11 checks of the save scan `Vessel.Facilities`, `Storages` or `Transports`, mostly
  as `All(f => f.Id != x)` (`WorldSave.Checks.cs:370`, `425`, `437`, `442`, `496`, `501`, `547`, `711`, `717`, `991`;
  `WorldSave.Restore.cs:242`), and so do `EngineOrderWorld.cs:172` and `203`. (`SimulationEngine.Orders.cs:58` asks `StorageMath.Find` since component 11.) Fix: `Storage(id)`,
  `Facility(id)` and `Transport(id)` on `VesselState`, null for none, as the catalog and the snapshot have. No fewer lines, and each
  condition reads as what it asks. Not done, by component 13 either: the checks want null for none, and the readers of a tick take the first or throw an
  `InvalidOperationException`, for a storage a save may lack today. One member that answers null would have those throw another exception, and one that
  throws is no use to a check. It is free once the load refuses a storage that is not aboard, which is the fault above. `StorageMath` and `Resolver` are no
  substitute: they need the engine's parts, and `Resolver` throws on a repeated id.
- *Done with component 8:* `CheckBuild` walked a build a second time to learn where it broke. `BotBuilds.Faults` gives each fault with its place.
- *Done with component 2:* every caller of `ProgramCheck.Faults` took the catalog apart for it.
- *Done with component 10:* "a room that does this type of work" was asked in two places, and `Resolver.IsReactor` was a third. It is
  `FacilityArchetype.IsRoomFor`, beside `IsRoom`.
- *Done with component 8:* "a dock that never authored bays has one" was written three times, and a fourth in `SimulationComposer`. It is
  `FacilityArchetype.BaysOf`. The fourth wrote no least of one and needed none: it takes the more of the bays and the open ones, and of those there is
  always one at a site the loader lets through.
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

- *Done with component 8:* a property looked up without its kind was written three times, and "the engine's properties, then the kind's" twice. They are
  `TargetProperties.Find` and `TargetProperties.Of`.
- *Done with component 18:* two files of the editor took a path's text apart, which only `ProgramPath` does. They ask `ProgramPath.IsStages`.
- *Done with component 18:* "every where above every sort" was a rule of the check and of the editor, and is `ProgramCheck.BelowSort`, beside `AfterExit`. The most an amount can be in whole units,
  written ten times, is `ProgramCheck.MostUnits`. `MostOf(property)` was not made: since `ProgramBlocks` says a where's bound once (`StageAmount`), the check and the editor each have it in one place, and the
  check's three cases differ in their words too.
- *Settled with component 18:* conditions of one shape have no shape in common. Each is one line of `ProgramBlocks.Walk` now, and records for the two shapes would save none of them.
- *Done with component 18:* the words of the nine facts were written again as the blocks' labels. A block with no controls takes its words from `ProgramBlocks.Plain`, which asks `RuleText`.
- *Done with step L2:* 21 `[JsonIgnore]` on `RuleStepDto` said what the save's context says for every DTO. The three test files that wrote programs with options of their own write them through
  `SavedRules`, by the save's options.
- *Done with step L2:* four of the kernel's tests passed the catalog's lists to `ProgramCheck.Faults`. They pass the catalog. `TargetStepTests` has kinds of its own and keeps the long form.

## 3. The tools

### Faults, which a pass may not mend

- **An empty entry in a script's list throws out of the parse.** `"demands": [null]` ends in a `NullReferenceException`, and the same goes for
  `commands`, `stock` and `assign` (`ReplayScript.cs:228`, `588`, `462`, `708`), where the parse promises every error by its path. `buildOrder` is
  guarded. Seen on the starting commit (`acb3546`): 352 of 75,537 broken scripts ended so, and none in any other throw. Fix: a null entry is
  reported at its path and left out, in the four loops. Not done: a script that threw would be refused in words.
- **A report depends on the machine it is written on, in two places**, and its own comment says it does not (`ReplayReport.cs:12`). The hash of the final
  state is taken of `WorldSave.Write`'s text (`Replay.cs:205`), which .NET 8 indents with the platform's line end, so Windows and Linux should give two hashes.
  That is read from the code and was not run on Linux; `DemoCheckpoints` replaces the line ends for the same reason. And `Program.cs` sets no output
  encoding, so each `—` goes through the console's own: here a report sent to a file had `-` for it. `replay-diff.sh` sees neither, since both its builds
  run on one machine. Fix: hash the text with `\n`, and write the report as UTF-8. Not done: both change bytes of a report.
- **A scripted demand may take the name of a controller's order.** Those are `{item}#{n}` (`Replay.cs:362`), and both are kept by name in one
  table (`Replay.cs:415`), so with a demand called `component#1` under `replenishment` the policy's first order takes the demand's entry: both rows of the
  report tell of the order, and a command on the demand acts on it. Seen on the starting commit. Fix: the parse refuses an id with a `#`. Not done:
  it refuses what runs today.
- **A program no room runs is accepted and reported.** `"program": "nearest_rock"` is a miner's. It sets nothing, and the report says "program
  nearest_rock where it runs". Seen on the starting commit. `programs` asks whom a program is for, and `program` does not (`ReplayScript.cs:298`). It also takes one for a dock,
  which `SetRooms` passes over because a dock is no room (`Replay.cs:247`); that shows only once a second pad program ships. Fix: `program` must be
  for a kind of room, and `SetRooms` sets a dock's as well. Not done: a script that runs would be refused.
- **A script file that is not there ends in a stack trace**, where a content folder that is not there is refused in a line with exit code 1
  (`Program.cs:41`). Fix: say so and return 1. Not done: it changes an exit code.

### Outside the tools' files

- *Done with component 14:* what is free of a stock was worked out in four places. It is `ItemStock.Free`, and the controllers' reading of it is still held to at least 0.
- *Done with component 8:* how much of an item a storage holds was written four times. It is `StorageArchetype.CapacityOf`. All four were the same sum, multiplied and then
  divided, and none is `checked`, so it wraps where it did.
- **"The events since I last looked" is worked out three times**: `Replay.cs:493`, `ShellModel/Missions/MissionMonitorModel.cs:522` and
  `dimenship/scripts/ui/SimulationDriver.cs:285`. Fix: one question on `WorldSnapshot`. A weak one, since each does something else when it
  has missed some. Looked at with component 14 and again with 16, and left: no line would be fewer.
- *Done with step L2:* four of the Replay test classes loaded the content for themselves, and `TripReportTests` was a fifth. They share `Harness`, which takes it from the kernel suite's `Shipped`.

### Inside them, and left

- **A controller is handed a scenario it does not need.** `UnfinishedPlay` alone reads it, for the first dock, its hold and its hangar
  (`UnfinishedPlay.cs:380`), and the snapshot has all three in the same order. Fix: read them there and drop `ControllerContext.Scenario`. About nine
  lines fewer. Not done: the exception for a vessel with no dock names the scenario, and would have to say it in other words.

## 4. Graph and drawing

### Faults, which a pass may not mend

Each was seen on the starting commit (`6e38026`), and no file the game ships has one.

- **A dashed line that is too long is never read to its end.** `d="M0 0 L1e300 0"` with a `stroke-dasharray` of 4 was still being read when the
  check gave up on it after five seconds, and so was one to `1e17`. `Dash` (`SvgStrokes.cs:728`) steps along the line a dash at a time, and at that size a step
  no longer moves it. A drawing with a slip in one number would hang the game where the reader promises a warning. Fix: a coordinate past
  some most is refused by name, in `Num`, the point lists and the path. Not done: it refuses what loads today, a solid line of that length among it.
- **A path that closes a single point and draws on is refused with the wrong words.** `M0 0 Z L10 10` is told that "the path starts with 'L', not a
  move" (`SvgStrokes.cs:489`). The test asks for "no subpath yet", and one of a single point is dropped as it closes. Fix: ask whether a move has been read.
  Not done: a drawing that is refused would be drawn.
- **A place given twice in a scene's file is not reported.** The last one counts, where a socket placed twice is refused
  (`SceneArtSerializer.cs:166`): the parser makes a dictionary of the places before anybody can look. Fix: read them as a list of pairs, or have the parser
  refuse a name given twice. Not done: it refuses what loads today.
- **Some layouts of cards divide by zero.** The pass drew random layouts, cards of any size at any place, and 1,354 of them threw in both builds. Nobody has
  traced which division it is, or whether a layout the loader accepts can reach it. No shipped layout does. Fix: find the division first.

### Outside the drawing's files

- *Done with component 22, the last of the three:* `CraftBayArt`, `FrameArtLibrary` and `MissionArtLibrary` each named the warnings, pushed them and withheld the art. That end is `ArtEntry<T>.Of`
  (`widgets/ArtEntry.cs`), and the one record of it stands for `FrameArtEntry` and `SceneArtEntry`. What comes before it stays apart, as component 21 found: a frame's drawing is named by `BotArt` and looked for even where the sidecar is missing, a scene is
  checked against its site's name, and the craft against its own. So does the sentence of `FrameArtSerializer.Check` that `CraftBayArt.cs:48` spells itself: the check also asks which sockets there are, and how many bays the craft has is `BayLayout`'s
  to ask. `FrameArtLoadResult`, `SceneArtLoadResult` and `RigLoadResult` are still the same record of three types. Not done: no caller names them, only `SceneArtSerializerTests.cs:173` does, and no line would go.
- *Done with component 5:* `BaseGraphFocus.Magnification` was `GraphCamera.View.Scale` written again.

### Inside them, and left

- **A posed rig looks its parts up by name on every draw.** `RigPose.Place` (`RigSerializer.cs:196`) searches the parts for each part's parent, and the pieces
  for the parent's piece, and the covert stage poses up to four rigs. Fix: the reader resolves both once, and `RigPart` holds them. Not done: it changes
  records that `CovertStage`, `RigView` and the tests make use of, to save work nobody has seen the cost of.
- **`StrokeTrace.At` measures the whole drawing each time it is asked.** The lengths never change, and `LaserArt` asks whenever the trace moves. Fix: `SvgDrawing`
  or `LaserArt` keeps them. Not done: more to read, and only worth it if a trace is ever seen to stutter.

## 5. The base graph

### Faults, which a pass may not mend

Both were read in the code of the starting commit (`8b67ed4`) and not seen in the running game.

- **A Launch Pad at rest calls itself a mission dock.** Its card's line is `MISSION DOCK · UNCONFIGURED`, because `ExecutorCard.Spaced`
  (`ExecutorCard.cs:356`) spells the enum's name, where the inspector says LAUNCH PAD (`CatalogWords.FacilityKind`, whose comment gives this very
  case as its reason). The other three kinds read the same either way. Fix: `CatalogWords.FacilityKind`, and `Spaced` goes, about 20 lines. Not done: a
  word on the card changes.
- **A storage that has left the snapshot reads ABSENT over its last contents.** `StorageCard.Refresh` (`StorageCard.cs:114`) returns with the meter, the
  cells and the tooltip as they were, and `ExecutorCard.Refresh` (`ExecutorCard.cs:101`) empties its gauge there and says why, but leaves its other rows. Nothing
  in play takes a storage or a facility away. Fix: empty the rest. Not done: what is drawn would change.

### Outside the graph's files

- *Done with component 26:* "show this icon, or empty the slot for none", written out four times in the inspector, is `IconSlot.SetIcon(StageIcon?)`.
- *Done with component 22:* the last four loops that emptied a container by hand, all in the launch screen, are `ShellTheme.Clear`. The demo's two, and a third in `glass/PlateFrame.cs` that this list had missed, went with component 25.
- *Done with component 22:* the last three dashed outlines worked out by hand, two in `FittingBox` and one in the launch screen, are `ShellTheme.DrawDashedBox`. The trip bar's ghost (`launch/TripBar.cs`) looks like one and is not: its left side is open.
- *Done with component 26:* a reading at a size of its own, put together by hand in six places under `panels/` and on two of the base graph's cards, is `ShellTheme.Reading`, as component 22 made its own five of it, the feed's and the replay's clock. A pad's two readings are the room's, at the smaller
  size. `NodeCard.RowText` and `StatusBar.cs:319`, which were
  on this list, were looked at and left: the one is a reading only for some of its callers, and the other takes its label from the bar's own `AddLabel`.
- *Done with component 20:* `ShellTheme.Tint` made a `StringName` for each question it put to the label. It keeps the name, and a card's headline and `IconRow` no longer keep their last colour beside it.
- **Two members of the graph's shell types are used by tests alone**: `GraphGeometry.CellRect` (`GraphGeometry.cs:30`) and `GraphGrid.ContentSize`
  (`GraphGrid.cs:52`). `BaseGraphFocus.Build` measures its own cards, because the grid's size leaves out one drawn in the unplaced strip. Fix: drop them with their tests, or leave
  them. Not done: component 4's files, and tests would go.

### Inside them, and left

- **A click on a card or an edge applies the selection twice.** `BaseGraphFocus.Select` (`BaseGraphFocus.cs:775`) sets it and draws it, and the
  `SelectionChanged` it then raises comes back through `ShellRoot` to `OnSelectionChanged`, which does both again. Fix: drop the two lines. Not done: the halo would be set after the
  inspector and the console are redrawn and not before, which only a look at the game can pass.
- **Three comments say what is no longer so.** `GraphCanvas.Rounded` (`GraphCanvas.cs:331`): a corner short of room does not keep its hard turn, its radius shrinks to half the shorter
  segment, and only a segment of no length turns hard. `GraphCode` (`GraphLegend.cs:53`): there are no labels along the edges, and the legend alone asks it.
  `ComputingCard.Refresh` (`ComputingCard.cs:61`): it does read the snapshot, as its first line says. Not done: a comment is edited where its code is, and none of this code changed.
- **The halo's soft pass is a bare `3f`** (`NodeCard.cs:371`), "as under a laser trace", and `LaserArt.HaloWidths` is that number, which the mission scene uses already. Fix: that
  constant. Not done: no line fewer, and the graph would name a file of the demo's until X1 gives the glass a folder of its own.

## 6. The shell's frame

### Faults, which a pass may not mend

Each was read in the code of the starting commit (`859ab2a`). The first was then seen in the running game, as was the second's bar, which reads
RUNNING ×30 over a fault. The other two were not looked for.

- **A volume or the interface scale jumps back when another setting on its tab is pressed.** The toggles and the dropdowns commit
  `graphics with { ... }` and `sound with { ... }` of the settings as they were when the tab was built (`SettingsOverlay.cs:271`, `325`), and a slider
  changes a setting without building the tab again. So with MUSIC VOLUME set to 30% and SOUND EFFECTS pressed after it, the music is back at its
  old level, on disk as well, and the interface scale goes the same way with NEBULA BACKDROP. Fix: each handler revises `Settings.Current`, as the sliders
  do. Not done: what a press does would change. The one here most worth an issue.
- **A vessel that has faulted can still be stepped.** `Step` (`SimulationDriver.cs:118`) does not ask for `FaultMessage`, and a fault leaves the driver paused, so `.` and the
  step button advance the engine that threw. Every other entry refuses, and the comment on `Execute` says that all do. Space makes the bar read RUNNING
  ×1 over a clock that stands. Fix: both ask first. Not done: what the keys do would change.
- **The layout is written to disk on every selection.** `LayoutController.OpenInspector` (`LayoutController.cs:138`) saves whether or not it changed anything, and it runs
  on each click on a card. `Focus` and `OpenConsoleOn` do the same. Fix: keep the state last saved and leave out an equal one, as `Settings.Persist` does. Not
  done: when a file is written would change.
- **The attention button builds the base graph again for a reason that is gone.** `OpenNextItem` (`StatusBar.cs:260`) always asks for the graph, which mounts it afresh, since the old card would
  stay lit otherwise. The graph has since come to be told of a selection made elsewhere (`ShellRoot`, `SelectionChanged`). Fix: show the graph first and only where another view is up,
  then select, as GO TO LAUNCH PAD does. Not done: the halo would pulse where it is now drawn settled.

### Outside the frame's files

- **What needs the player is decided in Godot code.** Which facilities, lines and alerts count, how they are summed up and which of the four words the health reads
  (`StatusBar.cs:153` to `184`, `210`, `281`) is a rule no test reaches, which the notes ask to be a projection's. Fix: a reading beside `ExecutorCondition` or in `Dimenship.ShellModel`, and the bar draws it. Not
  done: a new type with its tests, which is more to read and not less, so component 14 left it. It is a change of its own.
- **The driver's clock needs nothing of Godot but a `Node` and `PushError`.** The speeds, what PLAY returns to, the fraction of a tick and the reset when an order finishes (`SimulationDriver.cs`) have no
  test. Fix: a clock in `Dimenship.ShellModel` that the driver feeds with a frame's time. Not done: more to read, and a larger change than a pass makes.
- **A panel says its id and its title, and `ShellRoot.RegisterPanels` says both again.** The seven agree today and nothing checks it: the rail and the pickers show one and the zone's heading the other. Fix: the panel's title from its descriptor. Not
  done: the panels belong to components 5, 21, 24 and 26.
- *Done with component 26:* `dimenship/scripts/ui/panels/OverviewFocus.cs.uid`, which had no script beside it, is gone.
- **A note says what is not so.** The root `CLAUDE.md` has `ImplicitUsings` on in every project, and `Dimenship.csproj` does not set it. Not done: it does not speak of what this pass changed. (`ui/CLAUDE.md` named
  `Labels.Issue`, which is gone; so is the name, with component 20.)

### Inside them, and left

- **Nothing the game ships reaches the scenario's intro.** No scenario has one, so `ShellLaunch.TakeIntro`, `ShellRoot.OpenIntro`, `IntroRequested` and the Vessel menu's *Introduction* wait for content that adds one, as the notes
  say. `ShellRoot._introPending` is also `ShellLaunch`'s own flag kept a second time: the first frame with a size could take it there, about ten lines fewer. Not done: whether to keep the path is the
  owner's, and no look at the game can check a change to it.
- **`ClearParkedSession` keeps what is the session's and drops what is the world's** (`ShellRoot.cs:189`), so its name says the opposite. Fix: `ClearParkedWorld`. Not done: `MissionMonitorPanel` and the
  notes name it, and no line is saved.
- **PAUSE and STEP on the bar are bound to the driver and not to `ShellActions`** (`StatusBar.cs:77`), against the rule in the notes, and a speed button has no action to be bound to. The delegates are the
  same ones, so nothing differs. Not done: a line more.
- **The settings are applied three times before the first shell opens**, by the `MusicPlayer` autoload, the start screen and the shell, and the last two say the engine is still on `project.godot`'s values. Harmless, and a net should the
  autoload go. Not done: no gain.
- **Comments that say what is no longer so.** `SettingsOverlay.cs:16` (the start screen has a theme), `370` (there is no ACTIVATE button) and `447` (the reason stands in `LayoutController` now). `SimulationDriver.cs:33` (`DemoHost`
  sets the speed) and `278` (a `cref` to an `Advance` the driver does not have). `Zone.cs:10` (there is no collapse control). `StatusBar.cs:335` (two buttons and not three, and a zone's picker is a glyph alone as well).
  `Settings.cs:12` (eleven values and not nine). Not done: a comment is edited where its code is, and none of this code changed.

## 7. The content loader

### Faults, which a pass may not mend

The first two were seen: some 80,000 trees made by breaking the shipped one in one to five places were loaded, and nothing else threw. The
others were read in the code. Shipped content has none of them.

- **An empty entry in a list throws out of the load.** `"items": [null]`, and the same in most lists of rows and in the manifest's `catalog`, ends in a
  `NullReferenceException` out of `Load`, whose promise is a list of errors. An amount and a target are guarded. Fix: `ContentFields.Each`, which every list of
  rows is read through since this pass, reports an entry that is null and leaves it out; the manifest's loop has none of it, and nor have the lists read off the file a second
  time (`CheckUnlocks`, `CheckFields`, `Tool`). Not done: a tree that threw would be refused in words. The save's section has the same entry.
- **A bot aboard whose frame was refused throws out of the load.** A frame that did not link leaves its item a bot with no `Frame`; a scenario's `bots` with
  `fittings` asks only whether the item is a bot, and `BotBuilds.Empty` (`JsonContentSource.Vessel.cs:701`) then throws an `ArgumentException`. No shipped
  scenario has `bots`, so a mistake in a frame is told in words until one has. Fix: leave such a bot out in silence, as `BasicSets` does, since its frame has had its error. Not
  done: as above.
- **Large numbers are summed in two ways, and neither is told.** The sinks' draws through a LINQ `Sum` (`JsonContentSource.Vessel.cs:470`), which throws an `OverflowException`, and
  the facilities', the lines' and the computer's beside them by `+=`, which wraps. `HoldCapacity * CapacityPermille` (`106`, `726`) wraps too, and could then say that a storage full to its brim
  holds nothing. Fix: a most for each number, as a field's have. Not done: it refuses what loads today.
- **A card's `span` has no most.** `Occupy` writes down every column a card covers, so one of 2,000,000,000 fills the memory, and a `column` near the largest int wraps. Fix: a
  most for both. Not done: as above.
- **A misspelled `type` of a facility brings errors that are not so.** It is read as no dock, so a dock's own craft hold is refused as `only a mission_dock has a craft hold` and its
  run as missing. In the same way a storage whose `placement` was refused is told as well that it has no cell. Fix: ask only where the type is known. Not done: fewer messages.
- **An index is that of the linked list, and is given as the file's**, in `CheckPieceWeights`, `CheckLots`, `CheckBots` and `CheckBareTransfers` (`JsonContentSource.cs`) and in
  `CheckStoragesHaveOnePlace`, `CheckReach` and `CheckAcceptance` (`.Vessel.cs`). Once a row before it was refused, the error names its neighbour. `CheckUnlocks` and `CheckFields` look the
  row up by its id (`Place`). Fix: the same there. Not done: what is reported would change.
- **Three more errors name the wrong place.** A scenario's own `id` is reported at `id.id` (`JsonContentSource.cs:1534`, `.Vessel.cs:35`), a clamp that misses its hangar at the first dock of that hangar
  (`.Vessel.cs:435`), and a site whose id is given twice has the faults of the first told again at the second. Not done: as above.
- **What is said twice is not told.** A field given twice in one object counts as the last, and so does a catalog file listed twice in the manifest. For the bots aboard this can hide a
  mistake: their `fittings` are an object by socket, so a socket filled twice loses the first without a word. Fix: refuse the second. Not done: it refuses what loads today.
- **A list left out is read as an empty one**, though the head of `ContentFiles.cs` says that absent is an error: a schematic's `inputs`, a storage's `initial`, a timed site's `yields`, a target kind's
  `properties`, and whole files' lists but for the programs'. Fix: `is required.`, as `cost` and `sockets` say. Not done: as above.
- **More bots than a hangar holds may pass.** `CheckHangarHolds` asks after each bot whether they are now one too many for a hangar of its frame, so frames of two hold capacities could step over the
  count. The two shipped have one. Fix: count by the space they take. Not done: as above.
- **An id may end in a line break.** `$` in `ContentCatalog.IdPattern` stands before a last `\n` as well. Fix: `\z`. Not done: the pattern is in the words of a refusal.

### Outside the loader's files

- *Done with component 8:* what a storage accepts was asked in three places by one projection of a scenario's facilities. `ItemAcceptance.For` takes them as they are. The engine and the
  save, which ask of a vessel's facilities, go on naming the type themselves: the engine must go on throwing its own `KeyNotFoundException` for an archetype the catalog has lost.
- *Done with component 8:* the comment on `ItemDefinition` said that some schematic must make a bot. None may.

### Inside them, and left

- **`Link` is handed the thirteen files one by one** and gives most of them on once. Fix: put it into `Load`. Not done: about thirty lines fewer, for one method that parses and links, which are two
  phases on purpose.
- **A frame and a fitting read six fields the same way** (`JsonContentSource.Bots.cs`). Not done: a reader of the six hands back six values, or a record for them, and is not less to read than
  the six lines twice.
- **Three lookups say `no item 'x'` for themselves** and not through `ContentFields.Known`: a facility's `constructionUnit`, a transfer's `item` and a storage's `initial`. Not done: the
  first may be left out, which `Known` calls missing, and the other two report in an order of their own.

## 8. The catalog

The pass found nothing in these files that plays wrongly. What stands under *Comments* says what is not so.

### Comments

Not done, each of them: a comment is edited where its code is, and none of this code changed.

- **A defense socket has something to go in it.** `SocketKind.Defense` (`BotParts.cs:19`) says that no fitting of the kind ships, and `armour_plate_mk1` does. Of `Sensor`, above it, the same words are true.
- **The engine does not read the first storage as the hold.** `Scenario.Hold` (`Scenario.cs:21`) gives that as its reason. Every reader asks `VesselState.Hold`, which the seeder takes from it.
- **`BotLack` is not in the order it is told** (`BotReading.cs:4`). It was until the three broken parts were appended. The order is that of the private `Lack` (`BotReading.cs:169`), where a broken tool comes before a bot
  that cannot fly.
- **The hold-star legs share two archetypes and not one**: `ScenarioRoute` (`Scenario.cs:231`) and `VesselState.LengthTicks` (`State/VesselState.cs:481`), where the content notes have it right.
- **An enemy and salvage are kinds of target already**, and `TargetKindId` (`ContentIds.cs:89`) has them come later.

### Outside the catalog's files

- **"An item's label, or its id when the catalog has lost it" is written five times**, and was nine until component 11 had `SimulationEngine.Orders.cs` ask `EngineOrderWorld.LabelOf` and component 12 found that a launch need not ask. Component 14 had `RecipeLoss` ask `WaitText.Name`, which is one of the five, and component 17 had `RoboticsScreen`
  ask `CatalogWords.Item`, which is another: `WaitText.cs:376`, `JobRecipe.cs:86`, `EngineOrderWorld.cs:200`, and `CatalogWords.cs:18` and `31`. Fix: `ContentCatalog.LabelOf(ItemId)`, as `WorldSnapshot.LabelOf` is for a facility. Few lines
  fewer, and five expressions with one name. Not done: the callers are of components 10, 13, 14 and 18, and no signature sends them there.
- *Done with component 12:* a power sink was looked up by hand in three places. It is `ContentCatalog.Sink`, and the loop inside a loop in `Resolver.Sinks` is gone.
- *Done with component 12:* `StorageMath` kept a set of the hangars beside the one it is handed, and an index of the pads. It asks `ItemAcceptance.IsHangar` and `Resolver.Facility`.
- **`RuleText.Amount` strips a sign that `ItemQuantity.Plain` never writes** (`RuleText.cs:259`). Fix: `Plain`. No line fewer. Not done: component 2's file, and nothing here changed its signature. The two differ for a negative amount with
  a fraction, which `ProgramCheck` refuses.

## 9. Trips

The pass found nothing in these files that flies wrongly. What stands under *Comments* says what is not so.

### Comments

Not done, each of them: a comment is edited where its code is, and none of this code changed.

- **`RunNoteKind.CameHomeBroken` is not all that is broken of a bot** (`Trips/RunNote.cs:40`). It is what this trip broke, each kind of part once, as `FieldTrip.NoteTheReturn` has it.
- **The drawing does not ask `Steering.Between`** (`Trips/Steering.cs:307`), nor `Flight.Place`, which it names beside it. Both are asked by `FieldRun`, and the drawing asks that.
- **A bot's width is more than the two gaps `FieldRules.BotWidth` names** (`Content/FieldRules.cs:156`). Drones are grown so far apart, and a bot stands so far from a heap of scrap.
- **A trace speaks of rocks where it may be a drone or scrap**: `TraceCause.Picked` and `FoundNothing` (`Trips/FieldTrace.cs:12`), and the comment on `TraceRecorder` (`157`).

### Outside the trips' files

- **A thousand milli-ticks to the tick is a private constant in five files**: `FieldRun.cs:109`, `Flight.cs:35`, `Steering.cs:58`, and in the shell's models `FightStage.cs:92` and `ReplayReasons.cs:34`. Fix: one, beside
  `Units.MilliPerUnit`. Four lines fewer. Not done: `Units` is of component 13 and three of the five are the kernel's, so component 16, which has the other two, could not make it either.

### Inside them, and left

- **`FieldRun.Of` is four overloads, two of them only to hand on a recorder** (`Trips/FieldRun.cs:211` to `243`). Fix: make `TraceRecorder` public with nothing public in it, so that each public one takes it as an optional argument. About
  fifteen lines fewer. Not done: a public method cannot name an internal type, and this would open to everybody the door that is `FieldTrace`'s.
- **Which rocks were ever targeted can be read off the legs** (`_targeted`, `Trips/FieldTrip.cs:60`), since a rock once picked is flown to. About five lines fewer. Not done: a thing written down as it happens becomes one that is concluded, and
  a program that may change its mind on the way would make it untrue.
- **`Steering.Circle` takes the speed of its target three times** (`Trips/Steering.cs:176`, `203`, `204`), a square root each. Fix: a local, after the range is checked, so that the refusals keep their order. Not done: no line fewer.

## 10. Orders and rooms

The pass found nothing in these files that plays wrongly.

### Outside these files

- *Done with component 11:* whether an order goes to storage was worked out once more where it is placed. It is `OrderPlanner.SentElsewhere` there too.
- **A storage of the vessel is looked for by hand in three more places**, each behind a closure and on the paths of a tick or a plan: `EngineOrderWorld.cs:250`, `RoomWaits.cs:144` and
  `SimulationEngine.Rooms.cs:632`. Fix: `VesselState.Storage(id)`. Not done, for the reason section 1 gives. `StorageMath.Find` is no substitute, since of two storages of one id, which a save may
  hold today, it gives the last and these take the first.
- *Done with step L2:* `RandomPlayer` asked `RoomList.Of` which job a room is on, so a fault there agreed with itself. It walks the ranking by itself, and the two agreed everywhere they were asked. With the kernel's
  walk broken on purpose, so that a room takes a job further down, the first session says within 426 ticks that a wait is not true, where before it said nothing.

### Inside them, and left

- **A plan hands the stock out again for each thing it asks of it.** `EngineOrderWorld.Unbooked` is a whole `Bookings.Walk`, and a plan asks it for its goal, for each input of each recipe it may choose and for each input
  of the one it has chosen (`OrderPlanner.cs:197`, `328`, `264`). Nothing changes in between. Fix: `IOrderWorld` gives one hand-out for a plan to ask. Not done: a wider interface and more to read, for work nobody has
  measured.
- **`RoomHelp.Decide` finds the first job of every room to learn that of one** (`RoomHelp.cs:415`), once for each room asked whether it would help. Fix: `RoomList` answers for one room. Not done: about ten lines more.
- **"What it looked for, or the one thing it lacks" is written four times**: `RoomWaits.cs:71` and `RoomHelp.cs:126`, `242` and `407`. Fix: a question on `RoomDecision`. Not done: it would make a list of one for each room that
  waits, on every tick.
- **A plan's estimate is its job's again** (`OrderPlan.EstimatedTicks`, `Orders/OrderPlan.cs:124`): it is the job's, or 0 with none, wherever a plan is made. Fix: a property worked out from `Job`. Not done: no line
  fewer, and `dimenship/scripts/ui/SimulationDriver.cs:196` and four tests write a plan out in full.

## 11. The engine's commands

The pass found nothing in these files that plays wrongly. What stands under *Comments* says what is not so.

### Comments

Not done, each of them: a comment is edited where its code is, and none of this code changed.

- **A program a bot keeps cannot be deleted either**: `Commands.DeleteProgram` (`Commands.cs:206`) names only a facility that runs it, and `DeleteProgram` (`SimulationEngine.Programs.cs:104`) refuses for both.
- **An order has one job at most, and is complete at once by the stock at placing and not by its plan**: `Commands.PlaceOrder` (`Commands.cs:154`) speaks of jobs and rooms, and of what the plan covers. The engine's own comment has both right.
- *Done with component 12:* the comment on `CommissionFacilities` said that nothing there builds a line, and its first step lays a ready slot's.
- **No command method is public**: `SimulationEngine.Space.cs:23` and `SimulationEngine.Expeditions.cs:49` and `260` say that theirs is. They are internal, for the kernel's own suite.
- **A bot is more than an item by now**: the comment on expeditions (`SimulationEngine.Expeditions.cs:25`) says no robot is created until robots are designed.
- *Done with component 13:* three comments in the state named what is gone: a priority that reorders a queue, a pad's program without instructions, and a plan's task or one queued by hand.

### Outside these files

- **A new bot's order is asked the same three questions in two places**: one unit of the design's frame, sent nowhere but home, and nothing wrong with the design, in `OrderPlanner.ForDesign` (`OrderPlanner.cs:223`) and again in
  `RequireBuildable` (`SimulationEngine.Orders.cs:182`). A refit's are `OrderPlanner.RefitFault`, which both ask. Fix: `DesignFault` takes the request and answers all three. About twelve lines fewer. Not done: `OrderPlanner` is of
  component 10, and no signature here sends a change there.
- **A run is begun alike by two methods of one name**, a room's (`SimulationEngine.Rooms.cs:487`) and a passive source's (`SimulationEngine.Production.cs:139`): the inputs withdrawn, the run in hand, its lots, the attempt recorded. Fix:
  one beginning for both. Not done: component 12 counted it, and it is no line fewer. Between the withdrawal and the run in hand a room also takes the bot a refit is for, and the events and the first start differ, so a third
  method would stand beside two that keep most of what they have.
- *Done with component 12:* `SimulationEngine.Production.cs` asked a few things twice: which run is in hand, whether the storage is there, and why a facility is passed over.
- *Done with component 12:* the refusal of a launch short of bots looked one item up twice. No `LabelOf` was wanted, since the refusal cannot be worded for an item the catalog has lost.

### Inside them, and left

- **"Refuse it if there is a fault" is an `if` and a `throw` in four places** (`SimulationEngine.Orders.cs:42`, `194` and `213`, `SimulationEngine.Programs.cs:180`) and a fifth in `.Hauls`. Fix: a method that throws what it is given
  unless that is null. About four lines fewer. Not done: a command's checks are read for where it can end, and there the `throw` would be out of sight.

## 12. The engine's phases and storage

### Faults, which a pass may not mend

- **A storage may be saved with one item in its stock twice, and is then read in two ways.** The load takes it (`State/Save/WorldSave.Restore.cs:503`). `StorageMath.Available` reads the first of the two entries and a deposit writes that
  one, while the room of the storage counts both, and what is aboard for the item with each (`StorageMath.OccupancyAfter`). No game writes such a save. Read in the code and not played. Fix: the load refuses it, with the ids of section 1.
  Not done: it refuses what loads today.

### Comments

Not done, both of them: a comment is edited where its code is, and none of this code changed.

- **A belt does not freeze before a hangar that keeps room for a bot away** (`SimulationEngine.Expeditions.cs:21`). The new bot waits in the factory, as `StorageMath.ReturningVolume` has it, since a line loads only what will land.
- **Bulkheads come by an order and not by a plan, and there is a rank and no priority** (`SimulationEngine.Space.cs:11`).

### Outside these files

- *Done with component 13:* what a transfer has still to load, and still to land, was worked out in five places of the engine. It is `TaskInstance.StillToLoad` and `StillToLand`. `HeldStock.cs:63` reads the snapshot's record of a
  task, which is another type, and keeps its own.
- *Done with component 13:* a task was finished in five places, by its state and its tick together. It is `TaskInstance.Finish`.
- **The engine keeps an index of the facilities that the resolver has too** (`SimulationEngine.cs:27`, `72`). Fix: `Resolver.Facility`, which is there since this pass. About four lines fewer. Not done: half of its readers are in `.Orders`
  and `.Programs`, of component 11.
- **Every tick makes a dictionary of what the vessel holds of each item** (`SimulationEngine.cs:147`), to say at its end what has changed (`252`). Fix: write the total taken off into `_lastDelta` at the start, and add the new one at the end.
  Three lines fewer. Not done: component 11's file, and a tick that throws would leave a delta that is none.

### Inside them, and left

- **What the runs in progress will put down is asked by tests alone** (`StorageMath.Pending`, `StorageMath.cs:163`), and with it go `RunsPendingAt`, `WorkingOutOf` and the index behind them. Its comment has the co-input rules keep room by
  it. A room's fit is `RoomFit`'s since the room programs, and a passive source asks `RunFits` when it starts. About sixty lines. Not done: two tests assert it (`StorageMathTests.cs:200`, `JobRecipeTests.cs:264`), and nothing that remains
  says what they say.

## 13. State and jobs

The pass found nothing in these files that plays wrongly, beyond what sections 1 and 12 say of the save. What stands under *Comments* says what is not so.

### Comments

Not done, each of them: a comment is edited where its code is, and none of this code changed.

- **Two sentences disagree on where a new `PostponeReason` goes**, and which is right is the owner's to say. The enum has it placed by its priority (`Simulation/Ids.cs:134`), and the notes have a ranked enum appended to, never inserted into.
- **There is no `TransportInstance.MovedLastTick`**, which the comment on a facility's draw names (`State/VesselState.cs:371`). There are `LoadedLastTick` and `DeliveredLastTick`.
- **`UtilizationWindow` throws as `CodeFor` does** (`State/VesselState.cs:199`), which is `PostponeReasons.EventCodeOf` now.
- **The seeder is not the only reader of a scenario** (`State/ScenarioSeeder.cs:8`). The snapshot, the save's checks and the shell read it too, as the next paragraph there says.
- **No plan is a list of scripts, and nothing commits one** (`Production/TaskScript.cs:8`). A plan is one job, and only a program's or an order's makes a task.
- **A job stands in no queue** (`Production/TaskInstance.cs:36` and `66`): "a queued request sitting on one executor" and "the executor whose queue this task was injected into" are true of a haul and of a standing order.
- **A mission dock has missions** (`Simulation/Ids.cs:69`), which has it idle because acquisition does not exist yet.

### Outside these files

- **How many lots a job has left is asked of `RoomList`, and read off the task alone** (`RoomFit.cs:145`, six callers). Fix: a property of `TaskInstance`, beside `StillToLoad`. No line fewer. Not done: component 10's file, and a
  name moved for nothing it saves.
- **`EngineOrderWorld.NameOf` looks a facility up by hand** (`EngineOrderWorld.cs:203`) where it has a `Resolver`. Fix: `resolve.Facility(room)`. No line fewer. Not done: component 10's file.

### Inside them, and left

- **A clock's speed is written by nobody and read by tests** (`OperationalClock.Flow`, `State/Ledgers.cs:24`). The shell's driver has its own. It is not saved either. Fix: it goes, and `TimeFlow` with it. Not done: two tests assert it
  (`ScenarioSeederTests.cs:208`, `WorldSaveTests.cs:1906`).
- **Two more are asked by tests alone**: `PostponeReasons.Priority` (`Simulation/Ids.cs:193`), whose test pins the order of the enum, and `AlertLedger.Mint`, since nothing raises an alert yet. Not done: the first waits for the
  owner's answer above, and the ledger is saved and waits for its alerts.
- **Six places compare a transfer's quantity with what it has loaded or moved, and do not ask what is left**: `RoomWaits.cs:170`, `RoomHelp.cs:462`, `StorageMath.cs:593`, `SimulationEngine.Hauls.cs:87` and `SimulationEngine.Transport.cs:106` and `268`.
  Fix: `StillToLoad` or `StillToLand` is 0. Not done: a save may hold any number there today, and at the ends of a `long` a comparison and a subtraction part.
- **Enrolling asks two questions behind closures for each storage and each kind of bot, on every tick** (`WorldState.EnrolArrivals`, `State/WorldState.cs:205` and `218`). Fix: loops. Not done: more to read, for work nobody has measured.

## 14. The snapshot and its readings

### Faults, which a pass may not mend

- **A facility's queue is not always in the order its tasks get material**, which is what it says it is (`RoomReport.Queue`, `Presentation/RoomReport.cs:163`). It puts a program's task above the first task *here* that *takes* what it makes, and
  last when none here does. `Bookings.Walk` puts it before the first task in *any* facility that *lacks* it (`Bookings.cs:209`). So one made for another factory's top order is listed last and served first, and one whose product the first order
  here has enough of is listed above it and served after it. Read in the code and not played. Fix: the kernel's own order, put on the snapshot beside `Lacked`. Not done: it changes what the inspector lists.
- **An order for a bot that names no destination reads `WAITING` while the bot is on its way home.** `OrderList.Status` (`Presentation/OrderList.cs:246`) asks whether the goods leave storage without the clause for a bot that `LeavesStorage`
  (`198`) has. No screen and no shipped script places such an order, since `BotOrder` names the hangar. Read in the code and not played. Fix: ask `LeavesStorage`. Not done: it changes a word a player reads.

### Comments

Not done, each of them: a comment is edited where its code is, and none of this code changed.

- **There is no `WaitCause`**, which the comment on `ExecutorCondition` names as its like (`Presentation/ExecutorCondition.cs:46`), and nothing is held for another plan (`22`): what a facility lacks may be booked by another task.
- **An order has one job**, so its jobs are not "makers first" (`Presentation/OrderList.cs:23`), and `WaitText.Warnings` names no order: `HeldStock` does, by `OrderList.NameOf` (`64`).
- **A facility's queue is `RoomReport.Queue`**, and not `OrderList.At` (`OrderList.cs:63`, `RoomReport.cs:224`), which holds the player's orders alone and is asked by the MAKE form.

### Outside these files

- *Done with component 17:* a bot was looked up by its id by hand in eight places of the shell's models, two of them only to ask whether it is there. They ask `WorldSnapshot.Bot`.
- *Done with component 24:* a mission was looked up by its id by hand in six places. Five ask `WorldSnapshot.Mission` now, beside the other finders. The sixth, `RoboticsRows.cs:48`, asks for the trip its bot is on with `First`, which throws where there is
  none, and stays so.
- *Done with component 17:* what a bot's order takes was looked up twice for each input. `RecipeSupply.Of` reads one line of the plan, the screen lists the plan's own lines, and the test that a recipe's inputs are all listed in its order holds
  a real plan to it.
- **An unbuilt slot's card words a whole quote to read its refusal and what it takes** (`ExecutorCard.cs:289`), on every refresh. Fix: `BuildVerdict.Of(OrderPlan)`. No line fewer. Not done: component 5's file, and nobody has measured it.
- **One order's status is found by making every order's row** (`ExecutorCard.cs:341`, `RoboticsScreen.cs:576`). Fix: `OrderList.Of(snapshot, catalog, id)`. A weak one: one more member for two callers. Not done: they are of components 5
  and 17, and the second runs only while the bot on the card has a refit ordered.
- **An order's place in the ranking is searched for by hand** (`SnapshotBuilder.cs:408`), because an `IReadOnlyList` has no `IndexOf`. Fix: the order book answers it. About twelve lines fewer. Not done: component 13's file.
- **"A, B and C" is put together in four places**: `WaitText.Join` (`Presentation/WaitText.cs:382`), `RunNoteText.List` (`Presentation/RunNoteText.cs:101`), `RecipeWords.cs:28` and `SimulationEngine.Programs.cs:101`. Not done: they differ in
  case, and for no word at all `Join` answers with nothing where `List` throws.

### Inside them, and left

- **`ItemTiers` is read by its tests alone, but for `Commissions`** (`Presentation/ItemTiers.cs`), since the materials strip went. The one caller left asks whether an item builds a facility (`MakeTargets.cs:62`). About 125 lines, and 90 of
  tests. Not done: the tests assert the sorting of the shipped items, and nothing that remains says it. The owner's to say whether a sorted list of the materials is coming back.
- **So is `RecipeOrder`, but for `Begun`** (`Presentation/RecipeOrder.cs`): `For`, `UnderWay`, `Progress` and `ActiveOrders`, from when a bot was a recipe of its own. `BotOrder.Progress` asks `Begun`, and could hold it. About 60 lines, and most
  of `RecipeOrderTests`. `AssemblyProgress.Orders` is then always 1. Not done: the tests assert that an item with two recipes has no order, which orders of an item count, and how many.
- **`BotOrder.Repair` has no caller but its tests** (`Presentation/BotOrder.cs:57`). The Robotics screen puts the whole parts into the plan itself (`RoboticsScreen.cs:240`). Not done: the tests place their repairs with it.
- **Members of the snapshot that only tests read**: `ResourceStock.Capacity` and `NetRatePerTick`, with `_holdCapacity`, the first argument of `Build` and the engine's `_lastDelta` behind them (`SnapshotBuilder.cs:84`,
  `SimulationEngine.cs:26`), and the four ticks of a `TaskInstanceState` (`WorldSnapshot.cs:455`); `BuildQuote.Slot` and `Unit`; and `BotState.Serial`, which nobody reads. Without the rate a tick would no longer sum every item before and
  after. Not done: tests assert all but the last, and a member fewer changes which two records are equal.
- **The newest order for a slot is found by a loop in two places** (`ConstructionProgress.FindOrder`, `Presentation/ConstructionProgress.cs:189`, and `SpacePreparation.For`, `Presentation/SpacePreparation.cs:72`). Fix: `Where` and `MaxBy`.
  About 16 lines fewer. Not done: it allocates on every refresh for each unbuilt slot, and the last order in the list is not known to be the newest, since a save's ids need not ascend.
- **An order has one job at most, and its readings hold a list** (`OrderReading.Jobs`, `OrderRow.Jobs`). Fix: one job, or null. Not done: every reader and most of the order tests change with it, for a shape that costs a few words each.
- **`ConstructionOrder` is an `OrderRequest` under other names** (`Presentation/ConstructionOrder.cs`). Fix: `For` gives the request. About eight lines fewer. Not done: a dozen tests read its members.
- **`STILL TO BE GATHERED` looks out of reach** (`Presentation/WaitText.cs:231`): a source that makes something has a rate. Not done: a hand-built snapshot may have none, and the line is what keeps the sentence whole there.

## 15. Stage and motion

The pass found nothing in these files that draws or reads wrongly.

### Comments

Not done, but for the first: a comment is edited where its code is, and none of this code changed.

- *Done with component 26:* the notes of this project said that `Time.GetTicksMsec` appears nowhere in `scripts/ui`, and `ComputingSection` asks it, for how long ago a simulation was closed. The code is right, since a paused game must not stop that clock, so the
  sentence says now what it is for: no reveal asks it (`src/Dimenship.Shell/CLAUDE.md`).
- **The console's body text is 13 pixels and not 11** (`SettingsSerializer.cs:32`, `SettingsState.cs:33`). 11 is the smallest (`ShellPalette.FontMicro`).
- **Reduce motion reaches more than the campaign intro** (`SettingsState.cs:44`): the start screen, the launch holoscreen, a field's backdrop, the mission scene and the halo of a selected card too.
- **The viewfinder's reach is about the stairwell's door as well as the lab's** (`CovertActors.DoorReach`, `CovertActors.cs:23`).
- **The paragraph on `viewHeight` stands outside any tag** (`PointOfInterest.cs:25`), so no tool shows it.

### Outside these files

- *Done with X4:* four screens aimed the glass and lit its rows by the same lines. Three ask `GlassSlab.RiseOnto` and `GlassScreen.Light`. The start screen keeps its own rows, since they are single controls and its
  buttons take the mouse only once they are lit; it aims the glass by `RiseOnto` since component 25.
- **The glass is never dropped below its place.** `GlassMotion.Slab` (`GlassMotion.cs:100`) takes a `drop`, and its one caller gives 0. `GlassSlab.Place`, which took one too, went with component 25: every screen now asks `GlassSlab.RiseOnto`. Fix: it goes from
  `Slab` as well. Not done: `GlassMotionTests.cs:104` asserts that the bottom edge starts below its place, which only a drop makes so.
- **"How far through its span is this, eased" is written in the covert stage too** (`CovertStage.cs:311`), as `CleanerErrand.Ease` has it. Fix: an overload of `HoverFlight.Ease` for the two. The stage also spells the foot of the wall, 224, which is `DoorLeaf`'s
  (`CovertStage.cs:459`). Component 23 looked at both and left them: `CleanerErrand.Ease` and `DoorLeaf.Foot` are private, so each would make a member of `Dimenship.Shell` public to save no line.
- **While the camera moves, the covert stage poses everybody twice a frame.** `MissionScene` stands the actors again when only the window's corner has moved, and `CovertStage.Show` works the bot, the cleaner and her errand out afresh for the same moment. Read in the code, and nobody
  has measured it. Fix: `Show` keeps its reading while the moment is the same. Component 23 found it true, and of the miners as well, and a live feed poses the bot a third time for its drift (`CovertStage.Idle`). Left: the fix is one more thing to remember and to forget
  in time, for a cost nobody has measured.

### Inside them, and left

- **The settings' reader says "on the same contract as `LayoutSerializer`" and writes it out again** (`LayoutSerializer.cs:46`, `SettingsSerializer.cs:89`): no text, text that is not JSON, and a null, some 20 lines each. The number out of range is said once since this pass. Fix: one loader for the two, and one
  result record. Not done: about a dozen lines fewer, for a file of its own with two type parameters and a delegate, which section 4 declined for the art's sidecars.
- **What comes every so often and lasts a while is worked out twice**: the start screen's ripple (`BackdropMotion.Ripple`) and a field's streaks and flashes (`FieldBackdrop.Passing`, `FieldBackdrop.cs:145`). Not done: one answers in permille and the other a share in float, and what they have in common is two
  lines.
- **Whether the craft has arrived is held beside a clock that says so** (`FieldReveal._arrived`, `FieldReveal.cs:31`): the milliseconds are 0 whenever it has not. Fix: drop it, three lines. Not done: `RingAlpha` would answer 0 and not 1 on the very frame of the arrival. Nobody reads it there, since the scene draws no
  ring at 0.
- **Posing the covert trip leaves garbage on every frame**: an enumerator for each question put to the flight (`HoverFlight.LegAt`, up to eight a pose), the filter and the array of holds in `CleanerErrand` (`DoorErrand.cs:228`, `210`), and her hips are worked out three times a pose (`CleanerGait.HipsAt`). Fix: plain
  loops, and the hips handed on. Not done: more to read, for work nobody has measured.
- **Three members are read by tests alone**: `VerboseRows.Shown` (`ReplayReasons.Shown` counts its cells itself), `RippleMoment.Index` and `MissionGlyphs.Side`. Not done: tests assert each, and the last holds the drawings to their squares.
- **Eighteen public names are used in their own file and nowhere else, tests included**: `ReplayLaneLayout.MostRoomyLanes` and `LegendGap`, `FieldReveal.DurationMs`, both numbers of `ChatPace`, `GlassMotion.TiltInsetPermille` and `ForeshortenPermille`, `HoverFlight.GripGap`, `DropDip`, `MaxOvershoot` and `LeanMs`,
  `HoverEye.TurnMs`, `NebulaPicture.HueCount`, `NebulaShelf.Kept`, `PlateShiftRipple.Rings`, `ScreenSizes.Ladder`, and `StageGeometry.LeaderStub` and `PopoverGap`. Fix: private. Not done: no line fewer.

## 17. Launch and Robotics models

### Faults, which a pass may not mend

- **A gift for a bot at a factory reads `HM-B3 IS AWAY · AT FACTORY`** (`ProgramGift.PlaceAway`, `Launch/SimulationComposer.cs:76`, worded by `SimulationWords.IsAway`, `Missions/SimulationWords.cs:154`), where Robotics and Programs say
  `HM-B3 IS AT FACTORY`. Read in the code and not played. Fix: the bot's name, `IS`, and `BotPlace.Of`, as those two have it, and `PlaceAway` goes with `BotPlace.Pad`'s second caller. Not done: it changes a word a player reads.

### Outside these files

- **`SimulationComposer.Readout` is read by tests alone** (`Launch/SimulationComposer.cs:328`): the screen puts the caption, the length and `AS FLOWN` in three labels of its own (`LaunchHoloscreen.RenderFlown`). Without it `SimulationWords.Readout` is a word only
  tests read. Not done: four assertions read it, one of them what the presenter sees in the demo's playthrough, and the word is component 16's file.

### Inside them, and left

- **A bot's build is read several times for one drawing of the launch screen** (`BotReading.Of`, `Launch/LaunchComposer.cs:326`, `329` and `593`): for its lack, for whether the site takes it, and for each bay's picker again. Fix: the reading kept by bot until the next snapshot.
  Not done: a cache is more to read, and nobody has measured the work.
- **The key of a simulated trip is worked out on every reading of `SimulationComposer.Trip`** (`Launch/SimulationComposer.cs:301`), several times a drawing, each with the text of every program aboard. Fix: a flag that says the setup has not changed since. Not done: one more
  state to keep right in each press.
- **A bot's record adds up all its trips on every snapshot** (`Robotics/BotRecord.cs`), and the trips are never forgotten. Fix: keep the sum by bot and by the number of trips home. Not done: as the first.
- **A length that is known is written as a range of three equal ones in three places** (`Launch/LaunchComposer.cs:344`, `Launch/SimulationComposer.cs:356`, `Launch/TripSamples.cs:58`). Not done: a maker of its own saves nothing but the repetition.
- **`LaunchComposer` and `SimulationComposer` look more alike than they are.** They share one contract (`ILaunchSetup`), the words of a shut bay, and since this pass the words of a lack. Their bays, `Fill`, `BotsFor` and `ProgramsFor` were read side by side and left apart: a launch's
  bay fills by itself and remembers a choice, takes a bot from the pad's hangar only, and gives a program by a command, and a copy's does none of it.

## 18. Programs, inspector and words

### Faults, which a pass may not mend

- **A step dragged down into an `if` that stands below it in the same list is judged by another list.** `ProgramEditor.CanMove` (`Programs/ProgramEditor.cs:114`) looks at the rules with the step moved, and asks them for the list by the
  path it had before. Taking the step out moves every step below it up by one, so that path is then one too far. Where nothing stands below that `if`, or a step that is no `if`, there is no such list and `Lands` throws a
  `NullReferenceException`: the game logs the error and the drop is refused. Where another `if` stands below it, that one's `then` is judged instead: a place under an `exit` is taken, which the check then refuses, and a good place is refused if that
  other list is itself at fault. Found by random play on the Programs screen; it came with `2b65e62` (2026-12-22). Fix: judge the list the step stands in once it is moved, found by the step being itself, as `Moved` finds its stand-in. The test
  it needs, in `ProgramEditorTests`: a body of a LOAD and an `if` below it with nothing after, where `CanMove` of the LOAD into the `if`'s `then` is true and `Move` puts it there; and the same body with an `exit` in that `then` and an empty `if`
  after, where a place under the `exit` is refused. Not done: it changes what a drop answers.
- **A full run is read off the content and not off the machine** (`ProgramBlocks.Walk.FullRunOf`, `Programs/ProgramBlocks.cs:395`): the first facility of the type in the catalog. `ExecutorState.Run` (`Simulation/WorldSnapshot.cs:148`) says a screen never does that, so that an
  upgrade reaches every one of them. Nothing upgrades a machine yet, so both say the same today. Fix: the run of the snapshot's facilities of the type, and an answer to which one when they differ, since a program is for all of them. Not done: that answer is the owner's.

### Comments

Each says what is no longer so, and none was touched, since the code beside it is as it was.

- `SubjectGate.cs:7` says EJECT and an order's CANCEL are "the two today", and `ConfirmGate.cs:7` names the same two. A program's DELETE is a third (`FacilityEditor.cs:19`).
- `CatalogWords.cs:82` gives a recipe as `BASIC METALS FROM MATTER MIX`. The word between is not a label and stays small: `BASIC METALS from MATTER MIX`.
- `ProgramEditor.cs:186` speaks of "the rule's kind". A rule has none since named rules; it is the program's type.

### Outside these files

- *Done with component 20:* what colour a tone has was two tables held "one for one" by a comment. `InspectorModel.ColourOf` is public, and `Conditions.Colour(Tone)` is its colour of that row colour.
- **`CategoryOf(ExecutorStatus.AllQueuedTasksBlocked, reason)` is written three times** (`StandingWords.cs:52`, `Presentation/ExecutorCondition.cs:189`, `Presentation/Tone.cs:45`), each to ask what a reason alone means. Fix: an overload of `UtilizationWindow.CategoryOf` that takes the
  reason. As many lines, and one question with one name. Not done: two of the three are component 14's.
- **The three stages all have a property and no stage has one** (`Core/Programs/TargetStages.cs`), so `ProgramCheck.Stage` and `ProgramEditor.Answers` take it out arm by arm. Fix: `TargetStage(string Property)`. Not done: it saves about four lines here for a change of three
  records that the save, the loader and the runner read.
- **The whole reading of a room is made for one path on every snapshot** (`ProgramScreen.JobStep`, asked by `FacilityEditor.MarkJob`): `RoomReport.For` words the room, its wait and its queue. Fix: the line alone from `RoomReport`. Not done: a second way into component 14's projection, for work nobody has measured.

### Inside them, and left

- **`TargetGroup.Type` is read by one test** (`Programs/ProgramTargets.cs:17`, `ProgramTargetsTests.cs:20`). Without it that test would have to look the type of each facility up to say as much.
- **`ComputingReport.SimulationOpen` is always `Simulating.Running`.** Not done: a property in its place is as long.
- **The inspector names five icons that `StageIcons` names too** (`Inspector/InspectorModel.cs:31` to `34`, `InspectorModel.Slot.cs:17`). They are a row's icons and not a stage's, and one list for both would tie the two.
- **`ProgramScreen.Edit` and `Clone` both copy a program, hand it to the bots and open the copy.** One helper for the two is longer than what they share.

## 20. Theme and small controls

### Faults, which a pass may not mend

Both were read in the code of the starting commit (`a0ff4ca`) and not seen in the running game.

- **A focused button, and a toggle that is pressed in, draw their words in Godot's own near-white and not in the palette's colours.** `ShellTheme.Build` (`ShellTheme.cs:220`) gives `Button` a colour at rest, hovered and
  disabled, and none for `font_focus_color`, `font_pressed_color` and `font_hover_pressed_color`, nor an icon's when focused or hovered while pressed; `ApplyGlass`, `ApplyGlassEntry` and `ApplyProjected` add none. Only `CommandText` does, and
  its comment says why. So the command that has the focus on the start screen is a little whiter than the ones under it, and a chosen mission type on the launch screen is whiter than `TextTitle`. Fix: the five in `Build`.
  Not done: what is drawn would change. What Godot falls back on is from memory and was not looked up.
- **The start screen's sky would stop listening to the settings once it left the tree and came back.** `SpaceBackdrop` joins `Settings.Changed` in `_Ready`, which runs once, and lets go of it in `_ExitTree`; `FrostPane._EnterTree` says why it does not do
  so. Nothing takes the sky out of the tree today. Fix: join in `_EnterTree`. Not done: nothing shows it, and the material is made in `_Ready`, after it.

### Outside these files

- *Done with X4:* the frost was hung behind a whole window by hand in three places, eleven lines each. It is `GlassScreen.Scrim`. Two more hang it behind a panel (`PanelBase.cs:38`, `demo/ObjectiveTracker.cs:30`) and stay: four lines each, at another
  radius and strength, and a helper for them with its comment would be as long.
- *Done with component 25:* `LaserArt` wrote `ProjectionGlow.Tint` out twice, through the material's tint or with no shader as the modulate. `RasterAlpha` and `LaserArt.Tint` are one and ask it.
- **Fourteen labels are given a colour of their own in the line after `ShellTheme.Text`**, the readings above not counted. Fix: an overload that takes the colour. Not done: a line saved at each, and four of them here would not pay for it.

### Inside them, and left

- **`ShellTheme` is 917 lines in one file**, two in five of them comments: the theme itself, the looks a button wears, and the box vocabulary with its marks and small labels. Fix: a file each. Not done: no line fewer, two scripts for which Godot has to write a `.uid`, and
  a file whose every part is found by its name.
- **A pad's card works a trip's cargo out twice** (`Labels.CardLine`, `Labels.cs:131`): once to learn whether the crew works a field, and again in `ShortPhase`. Fix: the line put together from the one reading. Not done: the words `phase · landed` would then
  be written in two places, and nobody has measured the work.
- **The start screen's sky makes the names of its shader's parameters anew on every frame** (`SpaceBackdrop.Drive`, three or four of them). Fix: keep the names, as `ProjectionGlow` does for its one. Not done: four lines more, on a screen that does nothing
  else.
- **Style boxes are made anew at each call, and stay so.** `ProgramButton`, `BlockView`, `ApplyGlassEntry`, `CardMarked` and `LaunchHoloscreen.cs:796` each change the box they are given, so one box for all would change every control that wears it. The
  callers make theirs once or when a state changes, and `NodeCard` and `MissionFeedView` keep them.

## 21. Programs and Robotics screens

### Faults, which a pass may not mend

All were read in the code of the starting commit (`944e61a`) and none was seen in the running game. The one of section 18, a step dragged down into an `if` below it, shows on this screen: the error is thrown while the drag is still over the
block, from `BlockView._CanDropData` or `BlockDropStrip._CanDropData`.

- **Tab leaves the stage from the box that was last when the frame was first shown.** `BotStage.Rebuild` (`robotics/BotStage.cs:138`) gives `TabbedOut` to the last box that fits, and `Show` rebuilds only for another frame or other
  sockets. Whether a box fits also follows what the story has put on offer (`SocketBoxes.Of`), so a socket that opens while the frame stays on the card changes which box is last and not which box Tab leaves from. Fix: give it on every `Show`, beside
  what the box holds. Not done: it changes where a key goes.
- **A number being typed while the canvas is made again is given in the middle of it.** `FacilityCanvas.Refresh` empties `_slots` and then frees the blocks, the number's box loses the focus and gives what was typed, and `Pick`
  (`programs/FacilityCanvas.cs:377`) has already changed the draft when it finds its block gone from `_slots` and throws a `KeyNotFoundException`. A press anywhere takes the focus first and is safe, so what is left is a recipe that unlocks while the player
  types (`ProgramsFocus.OnSnapshot`). The rest of the redraw then goes on from rules it did not start with. Fix: let go of the focus before anything is emptied. Not done: it changes when a number is given. That `SpinBox` gives its
  text as it leaves the tree is from memory and was not looked up.

### Outside these files

- **A label that wraps is set up by hand in some thirty places** in 15 files of components 5, 20, 22, 25 and 26, half of them under `panels/`. Fix: `ShellTheme.Wrapped`, which this pass made of the three copies in
  its own files. A line saved at each. The feed's went with component 24, the demo's and the plate's with component 25, the launch screen's two with component 22, and those under `panels/` with component 26. Not done: `ConfirmRow.cs:49` and `SettingsOverlay.cs:263` and `349`, all that is left.
- *Done with component 26:* a refusal put on its line by hand under `panels/`, in five places with a room's way out and a pad's, is `ShellTheme.Say`.
- *Done with component 22:* an entry carried its drawing's source, which only the craft's was asked for. The stage takes the craft from `MissionArtLibrary.GlyphTexture`, as a scene does, so the entry is the placement alone. `craft.json` still names its artwork, and is
  still refused where that file is missing, but the drawing is `craft.svg` whatever it names. `CraftBaysSidecarTests` holds the two to one name.
- **The space between a row's or a column's controls is set by its theme name in some 155 places.** Fix: two factories on `ShellTheme` that take the space, `FacilityEditor.Line` and `BotCardView.Line` being two already. Not done: it touches every screen, and is a step of its own if it is one.
  **Some forty of them say what the theme says already** (`SpaceMd` in an `HBoxContainer`, `SpaceSm` in a `VBoxContainer`, `ShellTheme.cs:280`), and there the line only goes, as it did at four rows of component 24's, three of component 25's, ten of component 22's and nine of component 26's.
- **An item's row, an icon beside words that wrap, is made in `robotics/CardStripView.cs:110` and in `panels/MakeControls.cs:239`.** The two differ in where the icon stands, at the words' first line or in the middle of them. Looked at with component 26 and left: which of the two is meant changes what is drawn.

### Inside them, and left

- **What the program editor says is put together in Godot code no test reaches** (`programs/FacilityEditor.cs:101` to `141`): whom a program is run by, RUN ON or GIVE TO ALL, why DELETE is held, the four sentences of the note, and the reason line with its
  colour. The notes of the Robotics screen ask for the opposite, and `RoboticsScreen` does it. Fix: readings on `ProgramScreen`, with their tests. Not done: more to read, and a change of its own.
- **A palette entry has a corner nobody writes in** (`programs/PaletteEntry.cs:44`): its one caller gives the empty string. Fix: the parameter and its label go. Not done: the label is a control in the tree.
- **`+ ADD RULE` is made again whenever the blocks on offer change** (`FacilityEditor.AddRules`), though nothing about it changes. Fix: make it once with the rest, about eight lines fewer with the row it stands in. Not done: a button that lives on keeps the focus the old one lost.
- **Four controls keep what they were made with in fields only to build themselves in `_Ready`** (`BlockView`, `BlockDropStrip`, `ListRow`, `PaletteEntry`). Fix: build in the constructor, as `ConfirmRow` does, about fifteen lines fewer. Not done: signals would be joined and children
  stand in the tree at another moment.
- **The stage is laid out whole on every snapshot, and a roster row makes its style box anew** (`BotStage.Show`, `robotics/RosterList.cs:171`). Fix: only when the size, the frame or what is picked has changed, and when the row's look has. Not done: nobody has measured either.
- **A rule's name is typed in a box of its own and not in `Ladder.WireRename`'s** (`FacilityCanvas.BeginRename`). It looks like a third copy and is not: the box is made for the one time and freed, leaving it gives the name where the other two drop it, and the name it had sends nothing.

## 22. The launch screen

The component waited for `claude/computer-scans-for-sites`, which is on `master` since 2026-12-29. One fault was met before it, when the move X4 was compared in the running game, and it is mended. Another was met as the component itself was compared, and stands.

### Faults, which a pass may not mend

- **The site's window flashes solid white as the launch screen opens.** For about three frames of every opening with motion on, a tenth of a second at 30 frames a second, a white hexagon stands where the site's scene should be; a simulation's setup does the same. It was seen in
  the game before X4 (`cd8366c`) and after it. **Mended on `master` (#155).** The row's veil was a clip and so is the window, and the engine runs one at a time: inside another it draws the inner one's white mask. The veil is gone, since it hid nothing: a row is lit or fully transparent, and what is fully transparent is not drawn.
- **The keyboard's focus leaves the launch screen for what stands behind it.** Seen as this component was compared in the running game: Tab and Down go the same way before it (`2696e83`) and after, and Enter was tried after it alone. Tab goes from CONFIRM LAUNCH to the shell's `Base Graph` and `Programs`, and Enter there opens Programs
  behind the open screen; Space does nothing, since the screen swallows it. With a bay's picker open on its first row, Down goes to a storage card of the base graph, and the next Down comes back to the picker's second row. The screen stops the mouse and nothing holds the keys: no control in
  `dimenship/scripts` names a focus neighbour. The intro and the other modal surfaces were not tried. Fix: a modal screen keeps the focus among its own controls, once for all of them, in `GlassScreen` or with `ModalStack`. Not done: what a key does is behaviour. Issue #159.

Reading the pass's files found no other. What follows was read in the code as this component leaves it. No test reaches these files; the screen was compared in the running game, before and after, over 22 scripts.

### Outside these files

- **What a closed entry of the glass looks like is put together on the launch screen** (`LaunchHoloscreen.SiteEntry`): a `disabled` stylebox with the entry's own margins, and the dashed outline drawn from the button's `Draw`. The button's other looks are
  `ShellTheme.ApplyGlassEntry`'s, which works out the same margins. Fix: the closed one there too, about six lines fewer. Not done: it gives a past trip's entry a look that it has no use for, and `ShellTheme` was open to this component only for what the ledger had promised.

### Inside them, and left

- **`LaunchHoloscreen` is still 1,405 lines and some fifty fields**, which is what this component was listed for. A class of its own for the rail's lists or for the readout would be handed `Mark`, `RailButton`, `RowNote`, `ListHeight` and `Send`, and come out longer. The readout, the line and the
  captions cannot go to the setups either: they are worded with `Labels`, which is in the Godot project.
- **The kind last listed is kept beside the sites it listed** (`_shownKind`). Another kind has always other sites, so the ids tell alone. Fix: the field goes, three lines. Not done: a reader would have to know that, and what the four lists of the screen are built again for was to stay as it is.
- **`Pick` ends by drawing the screen that `Closed` has just drawn** (`LaunchHoloscreen.Pick`). Fix: only when there is no picker to close. Not done: it is harmless, and what a press does in which order is behaviour.
- **A bay the setup has none of is drawn closed** (`FlightPlanStage.Show`, `new BayFace(null, null, null, false)`). It looks dead and is not: a press on another field closes the picker, which draws the stage of the old craft with the bays of the new one, before the stage is
  built again.
- **`FittingBox` keeps the nine things it was last told in fields**, because it is told before it is in the tree and builds itself in `_Ready`, as four controls of component 21 do. `PickerRow` keeps its choice for the same reason. Fix: build in the constructor. Not done, for the reason given there: signals
  would be joined and children stand in the tree at another moment.

## 23. The mission scene

### Faults, which a pass may not mend

Both were read in the code of the starting commit (`ef98374`) and then seen where the scene ran against stand-ins for Godot's classes. Neither was seen in the running game.

- **On a live feed too low to read the evidence bot in, the bot is drawn over its own locator.** Under about 60 pixels of height `MissionScene.PlaceCovert` hides the bot and stands the locator in its place. On the same frame `Alive` asks `CovertStage.Idle` for the bot's
  drift (`CovertStage.cs:155`), and `DrawBot` shows it again. A card, which has no drift, and reduce motion are right. Fix: only `Show` makes the bot visible, and `Idle` does not. Not done: it changes what is drawn.
- **A corridor whose artwork will not rasterise throws instead of saying so.** `_scene.Bind` finds it out at once where the control has a size already, `FallBack` drops `_art`, and the next line of `MissionScene.Bind` hands the covert stage a scene that is gone (`MissionScene.cs:553`):
  a `NullReferenceException` where the feed should read SCENE UNAVAILABLE. No shipped file does it. Fix: leave `Bind` when the art is gone, as `Layout` does. Not done: it changes what a broken file does.

### Outside these files

- **What a further lane's bot does is asked for in two ways.** `StagePose.Crew` puts the first bot and the others in one list and makes the list anew on every read, and `StagePose.Lane`, which answers one lane and makes nothing, is private. So `MissionScene.Place` takes the first bot from three members and the others from
  `FurtherCrew`. Fix: `Lane` is public, answers nothing for a lane the pose has not, and `Place` asks it: four lines fewer. Not done, with component 16 either: every line it saves is in `MissionScene`, which that component
  might not edit.

### Inside them, and left

- **A point of the scene is turned into pixels by three sums**: `MissionScene.Stage` (`x * permille / 1000f`), `Marks.OnStage` (`x * (permille / 1000f)`) and `CovertStage.StageIn` (in double). They differ in the last digit of a float, so one for the three would move a mark. Not done: every pixel is behaviour here.
- **The fight has a cargo bar and a dot of its own beside the field's `Readings` and `Locator`** (`MissionScene.Fight.cs`). They look like copies and are not: another size, another place, and no ring round the dot. Not done: it changes what is drawn.
- **Posing the evidence bot and the cleaner makes two or three dictionaries and as many arrays on every frame** (`CovertStage.DrawBot`, `DrawCleaner`). Fix: keep them and fill them again. Not done: more to read, for work nobody has measured.
- **Several fields of `MissionScene` hold what was last shown** (`_rockShown`, `_wornMilliTick`, `_presented` and `_presentedSub`, `_sinceArrival`). Each keeps a paused feed or a moving camera from doing the frame's work over, and each was looked at: none can be worked out from another. The hull's and the drive's went to `Actor.Strength`.

## 24. The Mission Monitor

No fault was found in these files. Everything here was read in the code of the starting commit (`4d7db32`).

### Outside these files

- *Done with component 16:* two rules of the Missions panel stood in Godot code no test reaches: which event a pad's ticker shows, the latest that is about the pad, and that the comparison with the trip before leads the report of a
  live feed and of no replay. They are `MissionMonitorModel.LatestNaming` and `LiveReportOf`, with a test each.
- **A pad is named `PAD 1` by two rules**, `MissionMonitorPanel.PadWord` and `MissionMonitorModel.PadName`. They are not the same: a pad that is not there reads its id in capitals in the one and `PAD 0` in the other, and the second lists the vessel's
  facilities on each call. Fix: one, over the list of pads, with one answer for a pad that is not there. Not done, with component 16 either: one of the two answers changes, and a save can ask for it. Loading holds a mission's dock to be a facility
  of the vessel and not to be a launch pad (`WorldSave.Checks.cs:809`).
- **A landed trip's report and its comparison are worded again on every snapshot** while its feed stays in the main space (`MissionMonitorPanel.cs:238`), and the feed then finds them the same as before. Fix: keep them for the trip and its phase. Not done: more to read, for work
  nobody has measured.
- *Done with component 26:* the two labels cut with an ellipsis by hand under `panels/` are `ShellTheme.Clipped`. A service's name, a tile's number and a row's name are not, and stay by hand: they trim without `ClipText`, so each still asks for its width.
- **A command that is off with its reason as its tooltip, and out of the Tab order with it, is written out in five places**: `missions/MissionReplayView.cs` at `365` and `391`, `panels/inspector/ComputingSection.cs:281`, `launch/LaunchHoloscreen.cs:1093` and
  `widgets/FittingBox.cs:207`. Fix: `ShellTheme.Hold(Button, string? reason)`. Looked at with component 22 and left: a box is no `Button` and has no reason, and the replay's gift has a tooltip while it is on. That leaves the launch screen's gift and the replay's
  SIMULATE, for which it saves nothing with its own comment counted. Component 26 has the third, and it was not made there either: the three together would save some eight lines, against a method of ten with its comment and two finished files opened again.
- *Done with component 22:* the feed's `Reading` and the replay's clock are `ShellTheme.Reading`, which sets no colour where none is given.

### Inside them, and left

- **The feed and the card bind a trip to its scene in much the same words** (`MissionFeedView.Bind`, `MissionCard.Bind`), which is what this component was listed for. What the two share is the question to `SiteTimelines.For`, the call of `MissionScene.Bind` and a flag for whether there is a scene. The feed then clears its readings and
  its camera and words a problem, and the card hides its still. One piece for both would take the site, the trip, the scene and what to do without one, which is more to read than the two.
- **A card is two kinds of card in one class**, a pad's and the events', with several fields that only one of the two has. Fix: a class each over a common one. Not done: a script more, and the heading, the press and the square are the same.
- **The feed keeps the last moment it showed, the last readings it wrote and the last event it worded** (`_shown`, `_readings`, `_lastEvent`). None can be worked out from another: the first saves the work of a paused frame, the second the writing of a reading that has not changed, and the third the wording of an event.
- **The panel asks whether a pad is ready, and so does the model** (`MissionMonitorPanel.OnSelectionChanged`, `MissionMonitorModel.Choose`). Without the panel's question a click on any other facility would draw the panel once more. Not done.
- **The replay keeps the simulation it plays beside the model that has it** (`MissionReplayView._simulation`). It looks like the lanes, which are now read off the model. But CLOSE SIMULATION clears the model and leaves the view up until the
  shell's next step, and a simulation shown in between without its chip would pass for a trip that was flown. Nothing draws in between today. The field says so whatever the order of a frame's steps, so it stays.

## 25. The demo's glass and the intro

### Faults, which a pass may not mend

It was read in the code of the starting commit (`eb69aca`) and not seen in the running game.

- **A second wide drawing in a row stands under its orders.** `BriefingPanel.PlaceArtFrame` (`demo/BriefingPanel.cs:358`) puts the frame of a wide drawing where the orders' row stands, `MoveChild(_artFrame, _columns.GetIndex())`. That is above the orders when the frame has just come into the column
  behind them. When the frame stands there already, taking it out moves the orders up by one, and the same index is the place after them: the drawing goes to the foot of the glass, below the orders and ACKNOWLEDGE. It needs two briefings running with a wide drawing. DIRECTIVES 8 and 9 of the Campaign (`tune_miners`
  and `share_field`) are the only ones, both with `shallow_rift.svg` and only a chat between them, which is a plate and leaves the panel alone. The publisher's demo ends at that chat, so neither the meeting nor a rehearsal reaches it, and a presenter's jump builds a new panel and is right. **Mended on `master` (`ee1d3e2`)**: the frame is moved only when it has changed its parent.

### Comments

None of these is beside a line the pass changed.

- **The tracker is said to stay up "in the centre view's corner"** (`demo/DemoOverlay.cs:43`). It stands under the inspector, in the slot of the side zone (`PlaceTracker`).
- **The briefing is said to be frosted** (`demo/DemoOverlay.cs:18`). The scrim behind it and the tracker are; the briefing is projector glass, which never is.
- **`ShellRoot` is said to build the presenter's kit and to own the restart** (`demo/PresenterKit.cs:13` and `27`). `DemoHost` does both.

### Outside these files

- **The shell's facts are worked out on every frame of every beat.** `DemoOverlay._Process` compares `DemoHost.Facts` with the last it handed over, and `PublisherDemo.Facts` (`PublisherDemo.cs:344`) reads every bot's build twice, for a camera and for camouflage. Only DIRECTIVES 5 and 8 ask for a fact. Fix: a beat says
  whether it reads them. Not done: `PublisherDemo.cs` is being changed on another branch, and nobody has measured the work. **Looked at with component 19 and left**: a fact
  that turns in any beat has the overlay deliver the snapshot again (`DemoOverlay.cs:339`), and a beat that did not read the facts would end that. Nobody has measured the work yet.
- *Done with component 22:* the faint line under the title of the briefing, of the start screen and of the launch screen is `ShellTheme.Divider`, which takes the colour.

### Inside them, and left

- **`BriefingPanel`'s constructor is some 120 lines**, which is what this component was listed for. It is one flat list of controls in the order they stand on the glass, with no branch in it. Cut into methods it would be the same lines with their names between them, and every field it sets could no longer be `readonly`.
- **A message's name stands alone in a row made for two** (`glass/PlateFrame.cs:259`): the time at home once stood at the row's other end. Fix: the name goes straight into the message's column, three lines fewer. By reading, nothing would be drawn differently. Not done: a control fewer in every chat, which no
  test and only a picture could vouch for, to save three lines.
- **The briefing's checklist asks for hints it never shows** (`ObjectiveChecklist.ShowHint`): the model makes a small list on every snapshot, and with `hints: false` there is no line to show it on. Fix: leave early. Not done: a branch more, for work nobody has measured.
- **The largest 16:9 pane that fits a frame is worked out in two places**, with the same margins and the same room for the emitter: `BriefingPanel.Fit` (`demo/BriefingPanel.cs:244`), and `GlassScreen.Place` with `CampaignIntro.Fit`. Fix: the overlay hands its briefing the room `GlassScreen` takes off. Not done: each is two
  expressions, and a name for the room with its comment would be as long.

## 16. Mission models

No fault was found in these files. The lines named here are those of the code as this component leaves it.

### Comments

- **The short `StagePose.At` is said to be "a card's, or the demo's"** (`Missions/MissionTimeline.cs:451`), and a card is said to leave the sub-permille 0 (`462`). Only tests call the short one, and a card hands on what `TripClock.PhaseSubPermille` tells it
  (`MissionCard.cs:183` and `210`).

### Outside these files

- **The vessel's launch pads are asked for of the monitor's model.** `PadsOf`, `PadName` and `ReadyPads` stand on `MissionMonitorModel`, and `LaunchComposer`, `LaunchPadChoice`, `RoboticsRows`, `DemoPlaythrough`, `ShellRoot` and `PastFields` ask them without having a monitor. It is also the one real circle among the three classes this
  component was listed for: the model asks `PastFields` for a trip's field, and the field asks the model for its pad's name. Fix: a small `Pads` beside `TripClock`. Not done: no line fewer, and the callers are of three other components.

### Inside them, and left

- **`StagePose.Followed` is `FollowedOn(null)`** (`Missions/MissionTimeline.cs:374`), and only tests read it. Not done: the notes and `MissionScene` explain the camera by its name, and a dozen assertions read better with it.
- **`TripOnScreen.Pick` is `MaxBy` written out** (`Missions/TripClock.cs:230`). Not done: the demo's overlay asks it over and over, and the loop makes nothing.
- **That a fight's lanes are the bots first and the drones after is counted in three places**: `FightStage`, `ReplayLanes.All` and `ReplayReasons.IsDrone`. Fix: one type for a lane's number. Not done: each needs it in a line or two, and the type would be longer than the three.
- **The Rift's first dock and the ship wreck's are the same two numbers** (`Missions/SiteTimelines.cs:34` and `46`). They are read off two drawings, and either may be drawn again without the other. Not done.
- **The long methods were each looked at for a part that reads alone.** `MissionMonitorModel.Observe` and `ReplayLanes.SpansOf` came out shorter where they stand. `ReplayReasons.Cause`, `SiteTimelines.Legs` and `ReplayLanes.Of` are one list each, in the order of what they tell, and cut up they would hand all their locals on.

## 19. The demo and its autopilot

No fault in what these files do was found. The lines named here are those of the code as this component leaves it. The files of `rehearsal/` were changed by reading alone: no test reaches them, and the rehearsal waits for the owner.

### Comments

- **The beats are said to run "only from the DEMO entry (D10), never in a new campaign"** (`Demo/PublisherDemo.cs:15`), so that a player who starts a real game is not walked through a script. There is no such entry: the start screen's Campaign opens the
  director for a player and a presenter alike (`StartScreen.cs:113`), as `dimenship/scripts/ui/demo/CLAUDE.md` says. The pass changed nothing beside it.

### Outside these files

- **An `unload this` under a list of steps is looked for in a rule made up for it.** `PublisherDemo.Unloads` (`Demo/PublisherDemo.cs:517`) wraps the steps in a nameless `ProgramRule`, since `ProgramPath.Any` takes rules (`Core/Programs/ProgramPath.cs:152`). Fix: a `ProgramPath.Any` over steps.
  Not done: the kernel's file, and one line here.

### Inside them, and left

- **`DemoPlaythrough.Run` is still one method of some 270 lines** (`Demo/DemoPlaythrough.cs:113`), which is what this component was listed for. As a private class it would be the same functions, with a constructor and a dozen fields more, and the switch over the beats, which is the part to be read, would
  not be shorter. The two functions called once now stand in their beat, the two that built a Hauler are one, and where a run stopped is said in one place.
- **A key's press and release are written three times** (`rehearsal/PresenterHands.cs:160`, `173` and `181`). Fix: one method that is handed the event to send, eight lines fewer. By .NET's rule for a finished task it would take no frame more, as `Click` through `ClickAt` takes none. Not done: it is one `await` more
  under every key of the rehearsal, and nobody could run it here.
- **`WaitForOverlay` reads like `Hands.Until` and is not it** (`rehearsal/Autopilot.cs:1106`): `Until` adds up the frames' own lengths, and the wait reads the autopilot's clock, which rounds each to a millisecond. `WaitForChange` (`1039`) is not `WaitOnTheGame` either, since it has the run's cap to look at and stops
  the log itself. Not done.
- **`DemoBeatCount` makes a list of the beats' ids each time it is read** (`Demo/PublisherDemo.cs:133`), and a rehearsal reads it with every glance. Fix: keep the number, under `Beats`, which it counts and has to come after. Not done: no line fewer, and a game that is not rehearsed never takes a glance.
- **`TripsOn` works out the miners' programs again for every bot of every trip** (`Demo/PublisherDemo.cs:484`). Fix: once, before the trips. Not done: a line more, as `MinersTaught` would have to be written out in it, and nobody has measured the work.
- **`DemoState.CameraFitted` hands on `Facts.CameraFitted`** (`Demo/Beat.cs:37`), where the camouflage's line beside it reads `Facts` itself. Not done: it was kept on purpose when the facts became one value (`docs/superpowers/plans/2026-12-27-demo-shows-why-and-tries-it.md`).
- **`RehearsalLog.EndMs` is read by two tests and nothing else** (`Demo/Rehearsal/RehearsalLog.cs:78`). Not done: two lines, and both assertions would have to ask the last span instead.
- **The hint behind five briefings is its steps' hints joined by hand** (`Demo/PublisherDemo.cs:196`, `256`, `270`, `281` and `291`). Not done: `TheBriefingsHint_IsEveryStepsHint_InOrder` holds all five, and a hint made from the steps would leave it nothing to hold.

## 26. The panels and the inspector

No test reaches these files and the rehearsal waits for the owner, so they were changed by reading alone. The log's markup is the exception: the old lines and the new were written side by side in a program of its own, for every event code and category, and are the same letter for letter.

### Faults, which a pass may not mend

Each was in the starting commit (`411f832`). All but the tooltip of a cut name were seen in the running game afterwards, with presses sent by a script. All five are issue #159, with the launch screen's of section 22.

- **An amount cannot be typed after a click in its box.** MAKE's and EJECT's box takes the keyboard as the button goes down and gives it back as it comes up, so what is typed next goes to the shell. Typed while the button is held, it is taken. `AmountBox` gives the focus up on any release of the left button that
  reaches it, meant for its arrows, and says that a click in the text never comes there (`AmountBox.cs:23`); it does, since the box's text passes on what it does not use. Seen with presses sent by a script, not with a hand on the mouse. Fix: give it up only for a release over the arrows, outside `GetLineEdit()`'s rectangle. Not done: what a click
  does would change.
- **The full name of a cut one never shows in TIME and NEEDED.** `RoomControls.Lines` gives the label a tooltip (`RoomControls.cs:289`), and a `Label` ignores the mouse unless it is told to pass it on, as `OrderCards` and `RowList` tell theirs. Fix: `MouseFilter = Pass`. Not done: a tooltip shows where none did.
- **CAP HITS is red at nought in the Energy Budget** (`EnergyBudgetPanel.cs:49`), where STARVED under it is faint so that a zero does not read as a live alarm, and where the inspector shows both faint (`InspectorModel.Power`). Fix: the same `Tint` as STARVED's. Not done: a colour changes.
- **MAKE's item picker keeps the focus after a choice** (`MakeControls.cs:54`), so Space, which the player means for the pause, pauses and opens its list again. EJECT's takes no focus. The log's filters and its VERBOSE keep it too (`EventLogPanel.cs:116`, `129`), as buttons of the shell do on purpose, for the Tab key (`ShellRoot`, `FocusReleased`), and
  Escape gives the keys back. Fix: decide which of these take it. Not done: what a key does would change.
- **VERBOSE can disagree with the log beside it.** With two logs up and the vessel paused, the level is changed in the one and a filter is pressed in the other: its text is written at the new level, and its button follows only when the text would change again (`EventLogPanel.OnSnapshot`). Fix: set the button wherever the text is written. Not done:
  what is drawn would change.

### Outside these files

- **A list that changes its length is made again whole by `ShellTheme.Rows`, and grown or cut at its end by three others**: `RoomControls.Fill`, `RowList.Show` and the program's lines of `OrderCards.Redraw`. Fix: `Rows` itself does what the three do, and they call it, some twenty lines fewer. Not done: the rows of its callers, four of them under `robotics/`, would live on where they are made again
  today, and a row that lives on keeps the focus and a press in progress, which is behaviour. `EnergyBudgetPanel`'s fourth copy is `Rows` since this pass: a world has as many consumers all its life, so they are made once either way.
- **A bar of a share, from 0 to 1 over its trough, is made in three files**: `EnergyBudgetPanel.Bar`, `inspector/RowList.cs:91` and `NodeCard.CardMeter` (`focus/NodeCard.cs:755`). `ShellTheme.PermilleMeter` is not it: its step and its way with the mouse are others. Fix: a factory beside that one, about twelve lines fewer. Not done:
  `ShellTheme` was closed to this component.
- **A note names a method that has another name.** `dimenship/scripts/ui/CLAUDE.md` says `RecipeLoss.EachRun`, which is `RecipeLoss.FullRun` since batches are reckoned from energy, and writes its line EACH RUN. Not done: the notes are edited where they name what a pass moved.
- **What the Energy Budget lists, and in which order, is decided in Godot code** (`EnergyBudgetPanel.Consumers`): that it is every consumer in the order the engine grants them is a rule no test reaches. Fix: a reading in `Core/Presentation` with a test that it adds up to the draw. Not done: more to read, and a change of its own.

### Inside them, and left

- **`OrderCards.Redraw` is still some 90 lines and `Fill` has its branches**, which is what this component was listed for. The branches are the rule: what a card shows by whether it is open, by the kind of its list and by whether its order is held or a refit. Worked out in one place and drawn in another it would be a record of a dozen members, made for each card on every
  snapshot, with the same branches in it. `Redraw` is one pass over one list, and cut into parts each would be called once.
- **MAKE's and EJECT's pickers are both filled again when what is offered changed** (`MakeControls.cs:193`, `EjectControls.cs:87`). They share five lines and differ in the rest: the one is told by its model when to and what is chosen, the other compares the items and finds its own choice again among them. Not done: a common one takes two functions and saves nothing.
- **When a panel's refusal goes is a rule of each panel**: a pad's with the trip it was about, the main hold's and a slot's with the selection, a card list's with its last order. Only the two lines that show it are shared. Not done: it is behaviour.
- **A pad's program is worded again on every snapshot** (`PadControls.cs:146`), where a room's comes from its report. The labels find it the same as before. Fix: keep it for the program. Not done: more to read, for work nobody has measured.

## The moves X1 to X3

- *Done with component 26:* `dimenship/scripts/ui/panels/OverviewFocus.cs.uid`, which belonged to no script, is gone.
- *Done with step L2:* some tests imported a namespace that they did not use. The two of the kernel, `SimulationEngine.Expeditions.cs` and `.Space.cs`, went with component 12.

## 27. The tests' own helpers (L2)

No fault of the kernel was met. Paths are under `tests/`, and `Core.Tests` is short for `Dimenship.Core.Tests`.

### What a witness still takes from the kernel

- **Random play's sums ask the kernel what is free in the main hold** (`Core.Tests/Orders/RoomSums.cs:55`): `FreeInHold` takes off what `StorageMath.SetAside` says, and the bookings, the need and every program's `storage has` of the sums are reckoned from it. A kernel that sets aside too much or too little
  is therefore wrong on both sides, and only what follows from it can be caught, by the ledger or by a call made for too much. Fix: add up from the transfers what the calls and deliveries out of the hold have still to load, some eight lines. Not done: it is a new check and not a shorter one, and
  a session of `RandomPlayTests` at its `Medium` seeds is what would say whether it agrees everywhere, which is parked.
- **They ask it for room as well**: how full a storage is (`RoomSums.cs:360`), whether a good has room at home (`480`), what a slot is still owed (`Core.Tests/Orders/FinishingPlayer.cs:845`) and what a storage can hold (`Core.Tests/Orders/WatchedVessel.cs:108`). Each
  has tests of its own, and random play takes the answer as it is. Fix: as above, one sum at a time. Not done: the same reason, and room is the longest of the kernel's sums, so a second one is as much to read again.

### Written more than once, in the tests

- **A command that has to be accepted is still run and asked about by hand in 68 places of 33 test files**, `LaunchComposerTests` (eight) and `WorldSaveTests` (eight) first. `Commands.Accept` (`Core.Tests/Simulation/Commands.cs`) is that line, and has replaced the helpers and each class's own copy. Not done: these stand in
  the tests' own bodies, and this step changes a test only where its helper moved. Nor do all of them say the same: some take any answer that is no refusal.
- **Stock is still changed by hand in seven places**: `KnownStallTests.cs:282`, `478` and `517`, `OrderProjectionsTests.cs:433`, `RoomTests.cs:1083` and `1101`, and `RandomPlayTests.cs:700`, all in `Core.Tests`. `Stocks.Add` is each of them in one line, some forty lines fewer. Not done: the same reason.
- **Two draws of a bot's program from a seed**: `RandomBotPrograms` (`Core.Tests/Simulation/RandomBotPrograms.cs`) and `ReplayReasonsTests.Drawn` (`Dimenship.ShellModel.Tests/ReplayReasonsTests.cs:320`), which has the same stages and rules, asks nothing about armour, and draws an `else if`. Fix: link the first and give it the `else if`,
  some fifty lines fewer. Not done: every seed of the replays' test would be another program, and the `else if` would change the trips of `RandomBotPrograms`, on whose seeds other tests are written.
- **`bulkhead` is written as an id in thirteen files**, where `SpecPrograms.Bulkhead`, `OrderEngine.Bulkhead` and most other goods of the vessel have a name (`DefaultVessel`). Fix: one `DefaultVessel.Bulkhead`. Not done: the two names beside it would go with it, and with them a line of every file that uses one.

### Looked at, and left

- **`RandomPlayer` still draws and tells its session in one class of 893 lines** (`Core.Tests/Orders/RandomPlayer.cs`), and `FinishingPlayer` has 856. What is left in each is one job, an act or a remedy a method, and none of them share a state that a part of its own could hold.
- **The vessels that tests build are four and not one**: `CoreVessel`, `FieldVessel`, `SwarmVessel` and `ShippedFight` differ in what they are for, and each is a page. One builder would take their differences as arguments.
- **Five methods advance until something happens** (`OrderEngine.Until`, `CoreVessel.Until`, `ShippedPads.AdvanceUntil`, `FieldVessel.UntilDelivered` and `Missions.AdvanceUntilAllHome`). One has no limit, the others each their own and words of their own for it, and one looks at the roster on every tick.

## 28. What came in behind the passes (L3)

No new fault was met. The code read is what the micro-cores, the scan and the first fight, the camouflage, a fight's replay and the user friendliness work added to components after their pass. Nearly all of it uses the one place that a pass had made for a thing.

### Outside these lines

- **A site's disguise is looked up beside the reader that looks things up.** `JsonContentSource.Disguise` (`Core/Content/JsonContentSource.cs:1070`) writes `no pattern 'x' in patterns.json.` for itself, where a reactor's fuel, a facility's archetype and a vessel's computer go through `ContentFields.Known`. Fix: `read.Known(word, "pattern", at, ..., " in patterns.json")`,
  three lines fewer. Not done: an empty word would be refused as required and no longer as a pattern that is not there, so what is said of a broken file would change. It can go with issue #167.
- **A world put down and another taken up is handed to every zone twice** (`ShellRoot.OnWorldReplaced`, `dimenship/scripts/ui/ShellRoot.cs:163`), the second time so that the computer's card drops the old world's chart, which is still parked at the first. Fix: drop that chart by itself before the first. Not done: what is parked is dropped after the
  focus has changed on purpose, since a view parks what it holds as it goes, and when the zones are drawn again would change.

### Inside them, and left

- **What a shot does, asked by where the two are, is asked by tests alone** (`Gunnery.Hit(shooter, target)`, `Core/Trips/Gunnery.cs:25`). The fight has worked the two shares out by themselves since it writes them on the shot. Fix: `gun.Hit(gun.Shares(shooter, target))` in the seventeen places of `WeaponTests` and
  `FightTests`, six lines fewer here. Not done: `WeaponTests` would write the same line as a helper of its own, and the rule they hold is that sentence.
- **"This vessel has no computer." is written for the simulation and for the scan** (`Core/Simulation/SimulationEngine.Cores.cs:45` and `SimulationEngine.Scan.cs:21`). Fix: one method that hands the computer over or refuses. Not done: it is as long as the two, which each want something else of the computer, and each command reads for where it can end (as 11.11).
- **A reading of the computer is made up to three times to be made once** (`Core/Simulation/CoreUse.cs:161`): without the scan, with it, and with the draw. Each is reckoned from the one before. Fix: the sums as locals and one record. Not done: what is in use and what is spare would be written a second time beside the record's own, and nobody has
  measured the work.
- **`ComputingReport.ScanWorks` is always `Researching.Works`** (`ShellModel/Computing/ComputingReport.cs:42`), as `SimulationOpen` is `Simulating.Running` (18.11, declined). Not done: the same reason.
- **A trip that is home and met a swarm is looked for in two places** (`ShellModel/Missions/FightBill.cs:33`, `ShellModel/Programs/ProgramRecord.cs:46`), **and so is one whose site is gone or that flies otherwise today** (`ProgramRecord.cs:62`, `MissionMonitorModel.cs:132`). Fix: a question of its own for each. Not done: each is one condition, and
  the first hands on the run that it finds, so it would be a method with an `out` for two lines.
- **That something lacks micro-cores is worded in three places**: `WaitText.LacksCores` for a room and the scan, `SimulationWords.NoCoresFree` for a button that is off, and the refusal of `OpenSimulation`. Looked at, since they came in with one feature: they are a state, a tip and a sentence, and share two numbers and no words.
