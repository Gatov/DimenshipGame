# A Round of Simplification: Implementation Plan

Status: Built, 2026-12-30. What it came to is measured at the end (*The map again*).
Still owed: the long tests, which are parked until mid-January 2027 (*The net's commands*), and the faults it found, in issues #159 and #163 to #170.
Review: `docs/reviews/2026-12-28-architecture-review.md` (findings B1 to B8).

> **For agentic workers:** this plan is run one component at a time. The controller starts one fresh subagent for a component
> with the brief in *The runner's brief*, checks what it returns, and only then starts the next. Tick a box in the
> commit that does the work.

**Goal:** every production file is read once by the `simplify` skill, in 26 components small enough to be read whole, and
nothing the game does changes.

**Architecture:** preparation first (P), then the components no move and no unmerged branch reaches (wave 1), then the moves that
cross components (X), then the rest. What waits for `claude/demo-beat-9-c1289e` comes last (wave 3). A pass fixes what is
inside its own files. What it finds outside them goes to a ledger, which is worked off at the end.

**Tech stack:** C# on .NET 8, Godot 4.7.1, NUnit 4.5.1.

## Why

`simplify` reviews a change, and skips what lies "well outside the reviewed diff". Pointed at the whole repository it would have
no scope to respect, and pointed at a component it would leave out everything between components. So the components
are listed here, and what lies between them was reviewed first and is done as tasks of its own.

## Global constraints

- **Behaviour does not change.** Not a report, a save, a wording, a number, nor the order of anything iterated. A finding that
  would change one goes to the ledger.
- **Declaration order is the determinism contract.** Enums that are saved or ranked are appended to, and an unused member of one
  (`RngDomain`, `EventCode`, `AlertCode`) stays.
- **The save stays at version 19**, and the content files are not touched.
- **`Dimenship.Core` has no `float` or `double`** and refers to neither Godot nor `Dimenship.Shell`.
- **Comments keep their reasons.** A comment is edited only where its code is. No sweep of old comments (root `CLAUDE.md`).
- **A test changes only because a signature did.** No assertion is loosened, and the witnesses in `Orders/` (`MaterialLedger`,
  `RandomPlayer`, `BotWitness`) go on working by their own sums.
- **Settled in October and not reopened** (`2026-10-20-codebase-refactoring.md`): the content loader and the save each keep a
  reader, a facility's and a line's `Postpone` stay apart, and the commands go on rebuilding their own snapshot.
- Commits follow the root `CLAUDE.md`. A move is a commit of its own.

## Review focus

What a pass is most likely to break without a test failing:

1. A trip or a fight that ends differently. No replay flies one until P1.
2. A LINQ rewrite that changes the order of a tie. Replays catch it for orders, and nothing does for the screens.
3. A Godot view that compiles and draws wrongly. Only a look at the running game shows it.
4. A member removed as unused that Godot calls by name, or a scene (`.tscn`) refers to.
5. A `.uid` file left behind by a moved script.

---

## Preparation

### P1: The check flies trips (B1)

**Files:** `tools/replay-diff.sh`, `tools/Dimenship.Replay/Program.cs`, a new `tools/Dimenship.Replay/TripReport.cs`,
`tests/Dimenship.Replay.Tests/TripReportTests.cs`, `tools/Dimenship.Replay/CLAUDE.md`.

- [x] `replay-diff.sh` also runs `scripts/unfinished/*.json` under `attentive` and `relaxed`, and runs replays six at a time. Its
      output stays in one order. The comment that explains leaving them out goes.
- [x] `Dimenship.Replay trips <content root>` prints, for every shipped site with a field and seeds 1 to 50, the run of one bot and of a
      full crew, in each basic set of the site's purpose (`basicSets` in `purposes.json`) and on that purpose's shipped program: each leg,
      each cut, the reasons, what landed, the notes, and for a fight every shot, every part it broke and a hash of each path. Today
      that is the Shallow Rift and the Lost Ship. `replay-diff.sh` compares it as one more report.
- [x] Test: two runs of `trips` are the same text, every shipped field site is in it, and the Lost Ship's part holds at least one hit.
- [x] Prove it on purpose: change one number in `Steering`, then one in `FieldTrip.Fight.cs`, and see the check fail both times. Put
      them back.

**Done when:** the check passes against its own base, fails on the change made on purpose, and takes no longer than today's
five minutes.

### P2: The kernel's notes say the rule and point to the rest (B8)

**Files:** `src/Dimenship.Core/CLAUDE.md`, a new `docs/reviews/2026-12-28-kernel-notes-save-format-history.md`. Nothing unmerged
edits these notes. Best done before wave 1, whose agents then load less, though nothing in wave 1 depends on it.

- [x] The history of save versions 5 to 18 moves to the record, word for word. The notes keep what binds version 19, which
      includes the checks an older version brought and this one still makes.
- [x] Every other bullet longer than a few sentences is cut to its invariant and a pointer, if the spec or doc comment it points to
      already says the rest. Where neither does, it stays.

**Done when:** the notes describe no save version before 19, and no rule is lost (read the diff against the record and the
specs). The history is at most 7 KB of the 75, so most of the gain has to come from the second step.

---

## The components

Sizes of the components done are of `master` at `d1e95ab`, and of components 3 and 4 at `98b0449`. Those of the components to come are of the merge
with `master` at `8796eda` (2026-12-29), which brought the computer's micro-cores. *Net* is what proves a pass changed nothing:

- **K**, the kernel: the quick and the Medium tests of all four suites, and `tools/replay-diff.sh`.
- **M**, models and shell types: the quick tests of all four suites.
- **G**, Godot: as M, a build of the whole solution, and a look at the running game at the end of the wave.

### Wave 1: waits for no move and no branch

| | # | Component | Lines | Net | Look here first |
| :-- | --: | :--- | --: | :-- | :--- |
| [x] | 1 | **The save** (the pilot) | 3,816 | K | `CheckMissions` and `CheckRoster` are over 110 lines each, with 35 branches or more; the checks repeat one shape of path and error |
| [x] | 2 | **The program language** | 2,329 | K | `RuleText.Property` is repeated in `ProgramBlocks` (ledger) |
| [x] | 3 | **The tools** | 2,937 | K | `ReplayReport.Format` is 229 lines, `ReplayScript.Parse` 146; the number format is written twice |
| [x] | 4 | **Graph and drawing** (Shell) | 3,913 | M | `SvgStrokes.ReadPath` is 200 lines; `GraphRouting.Ports` 123; three serializers for sidecars, each with its own reading and refusals |
| [x] | 5 | **The base graph** (Godot) | 3,571 | G | `ExecutorCard.Refresh` is 150 lines, `BaseGraphFocus.BuildEdges` 131; loops that empty a container by hand, which `ShellTheme.Clear` does |
| [x] | 6 | **The shell's frame** (Godot) | 4,024 | G | `ShellRoot` is the file changed most often since 12 December; `WireActions` 113 lines, `BuildMenuBar` 98 |

**After component 1, stop and look:** what it found, what it cost, and whether four reviewers earned their tokens. A
subagent started inside a subagent used about 66,000 tokens before doing any work, and a pass starts five agents. If
the pilot finds little, the rest can run with one agent taking the four angles in turn.

**What the pilot came to (2026-12-28).** 178 lines fewer of 3,816, the two longest checks a third and more shorter, and nothing said
differently. It cost about 1.4 million tokens and half an hour, a million of them the four reviewers'. Most of what was applied was
found by two reviewers or more. The best of it, an entry and its path from one call, was found by one alone (altitude). What
proved it best was asking both builds about the same broken saves, which the tests do for few and the replays for none:
70,000 of them by the controller, and more by the pass. Component 7, the content loader, makes the same promise of exact
errors and wants the same check. The rest get one reviewer who takes the four angles in turn (the owner, 2026-12-28).

**What components 2 to 6 came to (2026-12-29).** 828 lines of production code fewer: 60, 215, 243, 145 and 165. One reviewer was enough: the last pass cost
about 350,000 tokens, and nothing any of them changed had to be put back. The tests reach none of the Godot code, so components 5 and 6 were proved by playing a
copy of the game from a script, once as it was and once as it became, and comparing each picture, each listing of the controls and each file it wrote: 201 of them for
component 5 and 307 for component 6, all the same. A script finds only what it reaches. The first ones never showed the status bar an alarm, which component 6 had
rewritten, and it took a vessel with a full hold to do it. A Godot component of wave 2 or 3 wants the same: list what the pass touched, then make a script reach it.

**The end of wave 1 (2026-12-29).** Checked with `master` at `8796eda` merged in. All 17 Slow tests of Replay and ShellModel pass, as do the quick and the
Medium tests of all four suites, and every replay is identical to `master`'s. The game was looked at in pictures taken as a script played it: the start screen and settings,
the graph, orders and construction, the three centre views, a launch, a trip under way and its unloading, a simulation, the demo's beats, a small window and a stopped
simulation. Nothing looked wrong, and each picture is `master`'s own. Nobody played it by hand, and the kernel's Slow tests, the Windows export and the rehearsal were not run.

### The moves between components

These three wait for nothing. X2 and X3 change `using` lines in `MissionMonitorModel.cs` and three test files that
`claude/demo-beat-9-c1289e` also edits, so whichever is merged second may have a small conflict there.

- [x] **X1: shared controls get a place (B5).** `ui/widgets/`: `IconSlot`, `BusyChartView` (new from `master` since the review), `SvgRaster`, `FittingBox`, `PickerRow`, `LeaderLayer`,
      `LineArtThumb`, `FrameArtEntry`, `Ladder`, `LadderIndent`. `ui/glass/`: `GlassSlab`, `ProjectorGlass`, `PlateFrame`,
      `LaserArt`, `DemoArtLibrary`. Moves only, with their `.uid` files. The notes and the layout in the root `CLAUDE.md` follow.
- [x] **X2: trips leave `Content/` (B2).** Component 9's files and `BotOutcome` move to `src/Dimenship.Core/Trips/`, namespace
      `Dimenship.Core.Trips`, and their tests to a folder of the same name. `FieldRules`, `SwarmRules` and `SeededSequence`, which grow a
      field from its authored rules, stay. What points back goes first, or the cycle only gets a new name: the limits
      `Steering.LeastAcceleration`, `FieldRun.BotWidth` and `FieldRun.PlacesAtARock` move to `FieldRules`, and a weapon's
      `Reaches` and `Hit` to the fight. New test in `CoreAssemblyTests`: `TheRulebook_NamesNothingOfATrip`. In two commits, the links
      and then the move.
- [x] **X3: `Content` and `Programs` stop reaching up (B3).** `NodePlacement` and `ItemQuantity` move to `Content/`; `RunNote.Text` becomes
      `Presentation/RunNoteText.Of`. New test in `CoreAssemblyTests`:
      `ContentAndPrograms_NameNothingInPresentation`.

**What X1 to X3 came to (2026-12-29).** Nothing plays differently: the quick and the Medium tests pass, 29 replay and trip reports and the demo's 26 checkpoint files are
identical, and so are 332 pictures, control listings and files of eleven scripted sessions of the game, played on a copy Godot had imported from nothing. X1 took `BusyChartView` too, which
`master` had brought after the review, and the glass's notes went with the glass. X2 gave a shot's sums to a new `Gunnery`. The direction between the namespaces is held by two tests that read method bodies as
well as signatures (`NamesInCode`); a constant leaves no trace there. `claude/demo-beat-9-c1289e`, which conflicted with `master` in seven files already, conflicts in one more, `PublisherDemoTests.cs`.

These two edit `DemoOverlay`, so they waited for `claude/demo-beat-9-c1289e`, which is on `master` since 2026-12-29. They open wave 3:

- [x] **X4: one projector screen (B4).** A `GlassScreen` control in `ui/glass/` owns the scrim, frost, slab, panel, placing, the press
      that finishes a reveal, and closing once. `CampaignIntro`, `LaunchHoloscreen` and `DemoOverlay` fill it. The demo's
      non-blocking views stay the overlay's own. Done 2026-12-29: the intro and the launch screen are the two that fill it, and the
      overlay, which outlives its briefings, shares the scrim, the centring and the press.
- [x] **X5: mission scenes are the game's (B6).** `DemoTimelines` becomes `Missions/SiteTimelines`. Done 2026-12-29: neither `Missions` nor a view of a trip names anything of `ShellModel.Demo` any more.

### Wave 2: after X1, X2 and X3

| | # | Component | Lines | Net | Look here first |
| :-- | --: | :--- | --: | :-- | :--- |
| [x] | 7 | **The content loader** | 4,742 | K | Every section repeats one loop (`dto`, `at`, `before`, `Id`, `Label`); a frame and a fitting read six fields the same way |
| [x] | 8 | **The catalog** | 1,936 | K | Small types, mostly sound; `StoryLock.IsOpen` is used only by tests |
| [x] | 9 | **Trips** | 3,633 | K | Needs P1. `FieldTrip` is five files over 18 shared fields; `FieldRun.Of` is four overloads, two of them only to pass a trace |
| [x] | 10 | **Orders and rooms** | 3,162 | K | `RoomHelp` has three methods of 19 branches; `IsEmpty` is written here and in the engine; `IsRoom` is asked upward by `Resolver` |
| [x] | 11 | **The engine's commands** | 2,446 | K | `Dispatch` 89 lines, `PlaceOrder` 96 |
| [x] | 12 | **The engine's phases and storage** | 3,423 | K | `Room` and `RoomForHaul` are one sum with one term between them; `Knows` and `SlotsBoundFor` look unused |
| [x] | 13 | **State and jobs** | 3,575 | K | `ScenarioSeeder.Seed` is 180 lines; `RuleId` is unused |
| [x] | 14 | **The snapshot and its readings** | 4,550 | K | `SnapshotBuilder.Build` is 166 lines; members of `RecipeOrder` and `ItemTiers` look used only by tests |
| [x] | 15 | **Stage and motion** (Shell) | 3,742 | M | Mostly small and sound; `CleanerErrand` and `CovertActors` need each other |
| [x] | 17 | **Launch and Robotics models** | 2,643 | M | `LaunchComposer` and `SimulationComposer` share a contract and some text; B6: `WaitingForRefit` belongs in `BotPlace` |
| [x] | 18 | **Programs, inspector and words** (models) | 3,829 | M | `ProgramBlocks.Slots` and `.With` branch over the same steps; `StandingWords.Category` repeats `ExecutorCondition`'s |
| [x] | 20 | **Theme and small controls** (Godot) | 2,407 | G | `Tile` and `Panel` are one body; unused: `VerticalDivider`, and three words in `Labels` |
| [x] | 21 | **Programs and Robotics screens** (Godot) | 3,870 | G | The rename field is written in `FacilityEditor` and in `BotCardView` |
| [x] | 23 | **The mission scene** (Godot) | 3,976 | G | B7: `MissionScene`, 65 fields; the fight's nested `FightLayer` is new |

**What 7 to 14 came to (2026-12-29).** The kernel is 1,242 lines of production code shorter, a third of it in the loader, and nothing plays differently. Each pass was compared with the kernel
the wave began on: 33,511 broken content trees and what each is told, 30 random sessions of 3,000 ticks with every snapshot, save and reading a screen asks for, 149,850 commands and
the words of each refusal, 4,000 trips, 180 worlds in odd states and 100,805 broken saves. One thing differs, and no game can reach it: a scenario with one facility twice, which the
loader refuses and no engine starts on, gives both their work where it gave it all to the first. The quick tests pass, the demo's 26 checkpoint files are byte for byte the same, and so are the 146
pictures and control listings of three of the eleven scripted sessions of the game. The Medium tests and `tools/replay-diff.sh` ran for 7 to 12 and not for 13, 14 and the whole, since
the owner had parked them. Nobody played it by hand. The faults met are in the ledger, sections 7, 12 and 14, and none is mended.

**What 15, 17, 18, 20, 21 and 23 came to (2026-12-29).** 793 lines of production code fewer: 62, 81, 79, 206, 183 and 182. What was written in several screens is now made in one place: a name typed
in its place, a button that lets the focus go, a line hidden while it is empty, a container emptied, the walk behind a program's controls, and a scene's miners, which are one list where they were six
fields and a list. The models were compared with the ones the half began on by what they answer: 8,411 readings of screens driven at random and 5,500 of programs edited so, all the same. The views were
compared by playing scripts on copies of the game as it was before the half and after 18, 20 and 21, by picture, by listing of the controls and by file written. One or two pictures a run differ by a pixel, and do so
between two runs of one build. **23's own run was void**: its copy held an older commit, which showed only when the demo's texts differed. So 23 is compared in the merged game alone, below, and a copy is now checked against its commit before it is played. The faults met are in the ledger, sections 17, 18, 20, 21 and 23, and none is mended. Nobody played it by hand.

**How wave 2 met `master` (2026-12-29).** Camouflage came in as a fitting (#124) while it was finished, and three files of the loader conflicted. The merged kernel answers as `master`'s does: 33,632
broken content trees and what each is told, 30 random sessions with 150,900 commands, 4,000 trips and 180 worlds in odd states. The facility given twice, above, is the one difference here too.
The quick tests pass and the demo's 26 checkpoint files are `master`'s byte for byte. The same 26 scripts were played on `master`'s game and on the merged one; what came of it is in the pull request.

### Wave 3: after X4 and X5

`claude/demo-beat-9-c1289e` and `claude/computer-scans-for-sites`, which this wave waited for, are both on `master` since 2026-12-29. The second edits `EventNews.cs` (16), `PublisherDemo.cs` and `DemoPlaythrough.cs` (19),
`LaunchHoloscreen.cs` (22) and `ComputingSection.cs` (26), so 24 and 25 went first, and those four are read with its code in them.

| | # | Component | Lines | Net | Look here first |
| :-- | --: | :--- | --: | :-- | :--- |
| [x] | 16 | **Mission models** | 4,078 | M | `MissionMonitorModel`, `PastFields` and `TripLog` need each other; `FightStage` is new |
| [x] | 19 | **The demo and its autopilot** | 3,900 | G | `DemoPlaythrough.Run` is one method of 286 lines and 51 branches, the largest in the code |
| [x] | 22 | **The launch screen** (Godot) | 3,800 | G | After X4. B7: `LaunchHoloscreen`, 59 fields; four loops that empty a container by hand |
| [x] | 24 | **The Mission Monitor** (Godot) | 2,673 | G | `MissionFeedView`, 40 fields; the feed and the card bind a timeline the same way |
| [x] | 25 | **The demo's glass and the intro** (Godot) | 3,988 | G | After X4; `BriefingPanel`'s constructor is 112 lines |
| [x] | 26 | **Panels and inspector** (Godot) | 3,387 | G | `OrderCards.Redraw` 90 lines and `Fill` with 20 branches |

**What wave 3 came to (2026-12-30).** 1,127 lines of production code fewer: 6 and 46 for the moves X5 and X4, and 134, 114, 315, 84, 150 and 282 for components 16, 19, 22, 24, 25 and 26. The intro and the launch screen are one kind of glass, a
fact that a view kept beside its owner is asked of the owner, and what the ledger had kept for the panels is made in the theme. After each Godot component the game before and after it was played by script and compared by picture and by listing of the controls. For
component 26 that is 39 scripts and 2,050 files, nine random walks among them. One walk differed once, while its window stood 126 pixels taller for some twenty steps, and was the same on both when it was played again. The demo's 26 checkpoint files
are `master`'s byte for byte. The exported game loads every checkpoint. Of its three rehearsals two are clean, in 6:26, and the first stopped at NEW BOT in the evidence bot's beat, whose press did nothing. Pressed 42 times more in real time, at that very step, it never failed; with the mouse moved between the press and its release it fails each time, in the same way. So a hand on the mouse is the likely cause, and it was not seen. Nothing of the wave touches that step. The faults met are in the ledger, sections 22 and 26, and in issue #159; none is mended but the launch screen's white flash, which went to `master` by itself (#155).

### After the components

- [x] **L1: the ledger.** Sort it into: done as one more commit, a GitHub issue, or declined with a line saying why. The owner
      sees the sorting before anything is built from it. Done on 2026-12-30: 67 entries in three commits, 51 in issues #163 to #170, and 102
      declined, each in `docs/reviews/2026-12-30-simplification-round-ledger-sorted.md`.
- [x] **L2: the tests' own helpers.** `RandomPlayer` (3,099 lines), `WorldBuilder` and the ledgers beside them, by the same brief. The
      other tests are left out on purpose: 60,000 lines of them guard this round, and a guard is not rewritten while it is on
      duty. Done on 2026-12-30: 3,111 lines in and 3,459 out, of which 22 fewer are the kernel's, and the player is five classes with a state each.
      A guard was held to what it caught before. 96 sessions of random play say the same as they did, action for action and save for save, and of 23
      worlds broken on purpose, 21 by a fault in the kernel and two by a hold too small for its stock, it catches the 20 it caught, in the same words, and the three it was blind to. The recorded seeds of the `Medium` and
      `Slow` tests have not been played with it, since those are parked.
- [x] **L3: what came in behind the passes.** A component is read once, and `master` goes on. The micro-cores added about 310 lines to components 1, 2, 5
      and 6 after their pass, `BusyChartView.cs` whole among them. Read what every later merge added to a component that was done, by the same brief, in one go.
      Done on 2026-12-30: 1,824 lines in 85 files, and four new files, from five features: the micro-cores, the scan and the first fight, the camouflage,
      a fight's replay, and the friendlier screens. 29 lines of code in and 76 out, and eight entries in the ledger's section 28, no fault among them. Little was
      found because the features had used what the passes had put in one place. Both kernels say the same of 33,822 altered content files and 60,590 altered
      saves, and play alike tick for tick over 30 sessions of random play and 4,000 trips. The models answer the same over some 230 worlds, asked of the scan,
      a fight's bill and a program's record too. The demo's 26 checkpoint files are the same, and so are 29 scripts of the running game, picture for
      picture. The `Medium` and `Slow` tests and `tools/replay-diff.sh` are parked and were not run.
- [x] **L4: the map again.** Measure what the review measured, and write what changed at the end of this plan. Done on 2026-12-30: *The map again*, below. The
      program that measured the review was a throwaway outside the repository. It was found again, so nothing had to be written anew.

---

## Scopes

One line a component. Together they hold every production file once, `src/Dimenship.Core/GameInfo.cs` apart. After a move (X), a
file is followed to its new place.

```scopes
1 src/Dimenship.Core/State/Save/*.cs
2 src/Dimenship.Core/Programs/*.cs src/Dimenship.Core/Content/Json/ProgramJson.cs
3 tools/*/*.cs
4 src/Dimenship.Shell/{Graph*,Svg*,StrokeTrace,BayLayout,FlowBands,SelectionHalo,ArtSidecar,FrameArtSerializer,SceneArtSerializer,RigSerializer,MountedArt}.cs
5 dimenship/scripts/ui/focus/*.cs dimenship/scripts/ui/widgets/{IconSlot,BusyChartView}.cs
6 dimenship/scripts/*.cs dimenship/scripts/ui/{AudioBuses,LayoutController,LayoutStore,MusicPlayer,PanelBase,PanelRegistry,Rail,Settings,SettingsApplier,SettingsOverlay,SettingsStore,ShellActions,ShellContext,ShellRoot,SimulationDriver,StatusBar,UserFile,Zone}.cs
7 src/Dimenship.Core/Content/JsonContentSource*.cs src/Dimenship.Core/Content/Json/{ContentFiles,ContentJsonContext}.cs src/Dimenship.Core/Content/{ContentFields,ContentLoad,DirectoryContentFileSystem}.cs
8 src/Dimenship.Core/Content/{Archetypes,BotBuild,BotDesignation,BotParts,BotReading,ComputerDefinition,ContentCatalog,ContentIds,ItemAcceptance,ItemQuantity,NodePlacement,Scenario,SiteScan,StoryLock,TargetKinds,WeaponPart}.cs
9 src/Dimenship.Core/Trips/*.cs src/Dimenship.Core/Content/{FieldRules,SwarmRules,SeededSequence}.cs
10 src/Dimenship.Core/Orders/*.cs src/Dimenship.Core/Simulation/{Bookings,Needs,RoomCall,RoomFit,RoomHelp,HelpReading,RoomWaits,RoomWaitTable,WaitingLoop,EngineOrderWorld}.cs
11 src/Dimenship.Core/Simulation/{SimulationEngine,SimulationEngine.Commands,SimulationEngine.Orders,SimulationEngine.Rooms,SimulationEngine.Programs,SimulationEngine.Bots,Commands}.cs
12 src/Dimenship.Core/Simulation/{SimulationEngine.Production,SimulationEngine.Transport,SimulationEngine.Hauls,SimulationEngine.Power,SimulationEngine.Space,SimulationEngine.Expeditions,SimulationEngine.Cores,SimulationEngine.Scan,CoreUse,SiteLocation,StorageMath,Resolver,IntMath}.cs
13 src/Dimenship.Core/State/*.cs src/Dimenship.Core/Production/*.cs src/Dimenship.Core/Simulation/{Ids,Quantities,Units,SimEvent}.cs
14 src/Dimenship.Core/Presentation/*.cs src/Dimenship.Core/Simulation/{WorldSnapshot,SnapshotBuilder}.cs
15 src/Dimenship.Shell/{BackdropMotion,CleanerGait,CovertActors,CuttingDust,DomeShape,DoorErrand,FieldBackdrop,FieldReveal,FrameClock,Glass*,Hover*,Layout*,MissionGlyphs,ModalStack,Nebula*,Panel*,ParkedState,Plate*,PointOfInterest,ReplayLaneLayout,Rock*,ScreenSizes,Settings*,ShellMath,Stage*,ThrusterPuffs,ZoneKind}.cs
16 src/Dimenship.ShellModel/Missions/*.cs
17 src/Dimenship.ShellModel/{Launch,Robotics}/*.cs
18 src/Dimenship.ShellModel/*.cs src/Dimenship.ShellModel/{Programs,Inspector,Computing,Story}/*.cs
19 src/Dimenship.ShellModel/Demo/*.cs src/Dimenship.ShellModel/Demo/Rehearsal/*.cs dimenship/scripts/rehearsal/*.cs
20 dimenship/scripts/ui/{ShellTheme,ShellPalette,Labels,Conditions,ConfirmRow,BoxSection,FrostPane,ProgramButton,ProjectionGlow,ShellBackdrop,SpaceBackdrop}.cs
21 dimenship/scripts/ui/focus/{programs,robotics}/*.cs dimenship/scripts/ui/widgets/{EmptyPrompt,Ladder,LadderIndent}.cs
22 dimenship/scripts/ui/launch/*.cs dimenship/scripts/ui/widgets/{FittingBox,PickerRow,LeaderLayer,LineArtThumb,ArtEntry}.cs
23 dimenship/scripts/ui/missions/{MissionScene*,CovertStage,FieldBackdropLayer,GhostCraft,MissionArtLibrary,RigView}.cs dimenship/scripts/ui/widgets/SvgRaster.cs
24 dimenship/scripts/ui/missions/{MissionCard,MissionFeedView,MissionMonitorPanel,MissionReplayView,RecordMark,ReplayLanesView}.cs
25 dimenship/scripts/ui/{demo,intro,glass}/*.cs
26 dimenship/scripts/ui/panels/*.cs dimenship/scripts/ui/panels/inspector/*.cs
```

## The runner's brief

The controller fills in the parts in angle brackets and gives this to one fresh `general-purpose` subagent.

```text
You run one component of the simplification round in <worktree path>, on branch <branch>.
Component <number>: <name>. Its files: <the scope line, expanded to a list>.

Read first: the root CLAUDE.md, the nested CLAUDE.md nearest these files, and
docs/superpowers/plans/2026-12-28-simplification-round.md from Why to Review focus. Those
constraints bind you, and they win over the skill.

1. Check that the tree is clean and note the commit you start from.
2. Call the `simplify` skill with the file list as its target. There is no diff: the files as they
   stand are the scope. Where the skill starts four reviewers, start one, who takes the four
   angles in turn (the owner's decision). Tell it the constraints, and what to look at first:
   <the component's note from the table>. The note is a hint to check and not a finding.
3. Apply a finding only if it stays inside these files (and the callers and tests a changed
   signature forces), changes no behaviour, and leaves less to read. Before removing a member as
   unused, search src, dimenship (.cs and .tscn), tools and tests for its name.
4. Put every other finding worth keeping in
   docs/reviews/2026-12-28-simplification-round-ledger.md: file and line, what it costs, the fix,
   and why it was not done here.
5. Run the net for this component: <commands>. Run suites side by side, and a build before them.
   If something fails, find out why; never loosen a test. A change you cannot make pass is undone.
6. Update the notes where they name something you moved or renamed. Tick the component's box.
7. Commit on this branch. Do not push, and touch no other branch or worktree.

Finding little is a good result: say so and do not invent work.

Return: the commits; lines added and removed, production and tests apart; what reads more clearly
and what is now reused, the two or three that matter most; what was fixed, one line each; what
went to the ledger; each command of the net with its result; anything you could not check.
```

**The net's commands.** Kernel components run all of it, the others the first two lines.

```bash
dotnet build DimenshipGame.sln -c Release
dotnet test DimenshipGame.sln -c Release --no-build --filter "TestCategory!=Slow&TestCategory!=Medium"
dotnet test DimenshipGame.sln -c Release --no-build --filter "TestCategory=Medium"
tools/replay-diff.sh <the commit the pass started from>
```

**The last two lines are parked until mid-January 2027, and every Slow test with them** (the owner, 2026-12-29): a pass runs the first two and says that the others are parked. Owed then:
the Medium tests of Core and Replay, `tools/replay-diff.sh a4f1ffe` over components 7 to 14, the Slow tests of Replay and ShellModel, and the kernel's own. Wave 3 owes the same, but for the comparison: it left the rules of the kernel alone.

## What the controller does

- One worktree and one branch a wave, off `master`: `claude/simplify-prepare`, `claude/simplify-wave-1`, `claude/simplify-moves`,
  `claude/simplify-wave-2`, `claude/simplify-wave-3`. One component at a time, since a changed signature reaches into other
  components.
- Before each wave: list the branches with `git branch --no-merged master`, and compare what each living one changes
  (`git diff --name-only master...<branch>`) with the wave's scopes. A component a branch touches waits for it, and sizes and hints are
  read again if `master` has moved. On 2026-12-28 the only one counted is `claude/demo-beat-9-c1289e`. Four more
  (`bot-designation`, `bots-are-individuals-plan` and two `co-input-room` ones) hold a commit or two each from 16 and 25 December and
  are taken for parked, which is the owner's to correct.
- After each: read the diff, not only the report. Run the net again for the kernel. A pass that changed behaviour is reverted
  whole.
- After each step, a component, a move or a preparation: a short summary to the owner of the lines added and removed, and of what is
  significantly clearer or reused (the owner, 2026-12-28). "Nothing significant" is an answer.
- At the end of a wave: the Slow tests of Replay and ShellModel, and after the moves and wave 2 the kernel's Slow tests, which
  take hours and are the owner's to start. Then a look at the running game, one instance at a time.
- The Windows export and the rehearsal wait for the owner's word, as always.

## The map again (2026-12-30)

Measured on `master` at `cb45f870`, by the program that measured the review. For the review's own commit, `d1e95ab`, it still gives every table it gave then, so the two
columns can be compared. As then, its lists of circles and of unused members are candidates, and what is said of one below was read in the code.

**The round took out 4,531 lines of production code, and the code is 606 lines shorter.** Those are 65 commits in seven pull requests, and of the lines 3,981 are code, 506 are blank and
44 are comments. The features and fixes that reached `master` in the same three days put in 3,934: the computer's micro-cores, the scan and the first fight, the demo's
ninth beat, camouflage, and a fight's replay and bill. (The nine lines missing from the sum are what merges settled.)

| | The review | Now |
| :--- | ---: | ---: |
| Production code, in lines | 89,020 | 88,414 |
| Core | 32,978 | 32,494 |
| Shell | 7,572 | 7,343 |
| ShellModel | 12,736 | 13,779 |
| Godot | 32,955 | 32,085 |
| Tools | 2,779 | 2,713 |
| Tests, in lines | 66,836 | 71,718 |
| Methods of 100 lines or more | 22 | 15 |
| Methods of 60 lines or more | 101 | 72 |
| Methods with 30 branches or more | 10 | 3 |
| Methods with 20 branches or more | 40 | 28 |
| Method bodies written more than once | 15 | 5 |
| Runs of three statements written more than once | 11 | 3 |
| Circles of three types or more | 7 | 5 |
| The kernel's notes, in bytes | 74,482 | 59,238 |
| All notes, in bytes | 325,801 | 333,135 |

The five bodies left are of one statement each, such as an id's `ToString`. The three runs are one place, the fields a frame and a fitting share in the loader.

### The review's findings

| # | Now |
| :--- | :--- |
| B1 | **Settled.** `replay-diff.sh` plays the unfinished vessel and compares a report of trips and fights. |
| B2 | **Settled.** Trips are `Core/Trips/`, `Content/` is 7,430 lines where it was 10,595, and the circle of twelve types is gone. `TheRulebook_NamesNothingOfATrip` holds it. |
| B3 | **Settled**, and held by `ContentAndPrograms_NameNothingInPresentation`. |
| B4 | **Settled.** `GlassScreen` is the frame of the intro and of the launch screen, and the demo's overlay shares its parts. |
| B5 | **Settled for what it listed**, which is in `ui/widgets/` and `ui/glass/`. Three smaller ties are left (below). |
| B6 | **Settled.** `Missions` names nothing of `Demo`, and `Robotics` nothing of `Launch`. |
| B7 | **Eased, not settled.** `MissionScene` has 53 fields where it had 65 and `LaunchHoloscreen` 48 where it had 59. They are 2,322 and 1,391 lines, and still the two views with the most of both. |
| B8 | **Settled for the kernel.** Its notes fell to 52,920 bytes and have grown by 6 KB since, most of it for the new features. The other notes have grown by 22 KB, so all together are longer than before. |

### What grew, and what is left

- **`DemoPlaythrough.Run` is still the largest method, and has grown**: 366 lines and 70 branches, from 286 and 51. The round took ten lines out, and the
  features put some ninety in, most of them for the ninth beat, the scan and the first fight. The ledger declined to split it at 270 lines (19.3). It grows with every beat, so that is worth asking again when the next one is written.
- **`JsonContentSource.LinkStrata` grows with every rule about a site**: 47 branches, from 40. It is the second, and only `ReplayScript.Parse` has 30 beside these two.
- **ShellModel is the one part of the game that is longer.** What the new features say and offer went there, which is where a test reaches it.
- **Two widgets name a type that lives with a feature.** `PickerRow` draws a `PickerChoice`, which is declared in `launch/FittingPicker.cs`, and `LineArtThumb` asks
  `missions/MissionArtLibrary`. The first is a move of one record. And Robotics draws its orders with `OrderCards`, which lives in `panels/`.
- **`ContentCatalog.Reactor` has no reader** since component 13, and can go.
- **The engine's circle has 21 types, from 20.** `BotAcceptance` left it, and the computer's `CoreUse` and the scan's `SiteLocation` came in. The review chose to leave it, and nothing here speaks against that.

L3 is the best sign of how long this lasts: five features had written 1,824 lines into components already done, and there were 47 to take out of them.
