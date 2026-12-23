# Code structure review: is the design ready for many small changes

Date: 2026-12-23. Scope: `src/`, `tools/`, `dimenship/scripts/` and the test projects, at `71e9b0f`.
About 72,300 lines of production C# (Core 25,400, Shell 5,600, ShellModel 7,600, the Godot scripts
31,100, tools 2,500) and 40,300 of tests.

This review proposes; it changes no code. It follows `2026-10-20-codebase-architecture-review.md`,
whose findings were worked through and are closed in issue #65. The question this time is narrower:
the game is about to take many small engine and UI adjustments, so where does a small change cost
more than it should, and where will repeated small changes turn into tangle.

The fast suites were run in the session that wrote this (`--filter "TestCategory!=Slow"`): Core 1,335,
Shell 432, ShellModel 481 and Replay 83, all passing. The Godot assembly was not built and the game
was not run, so every claim about `dimenship/scripts/` comes from reading.

---

## Verdict

**The design holds, and nothing here asks for a restructure.** The layers are the right ones and are
enforced: the kernel knows no Godot and no float, the world changes through one door, the shell reads
an immutable snapshot, and the words a screen shows are projections with tests. The risk is in ten
places where one fact has several homes, or one class has become the place every new thing lands.

| # | Finding | Where a small change pays for it | Size of the fix | Issue |
| :--- | :--- | :--- | :--- | :--- |
| S1 | A room's wait is worked out three times | Every change to what a room does or says | Large, last | #103 |
| S2 | Six vocabularies say why something is not working | A new wait reason touches about ten switches | Small | #104 |
| S3 | One new state field is seven edits, two of them in 450 to 580-line methods | Every engine change that keeps something | Medium, mechanical | #108 |
| S4 | The snapshot lacks the archetype, so the shell reads the wrong scenario | Any scenario whose layout differs from the default vessel | Small | #102 |
| S5 | `ShellRoot` is where every overlay, demo hook and layout rule lands | Every new modal surface or demo feature | Medium | #105 |
| S6 | `ShellContext` is a parking lot cleared by hand | Every view that keeps state across a switch | Small | #106 |
| S7 | The inspector decides in Godot code, which has no unit tests | Every inspector row | Medium | #107 |
| S8 | The largest UI area is a concept mock | Every theme or shared-control change | A decision | #109 |
| S9 | The quick kernel suite takes 4m43s, 230 s of it two test cases | Every change, on every run | Trivial | #101 |
| S10 | History lives in comments and notes | Every change has a 300-word bullet to edit | A convention | #110 |

---

## What holds and should be kept

- **The four projects and their direction.** `Dimenship.Core` (no Godot, no float, by reflection test),
  `Dimenship.Shell` (engine-free geometry and motion), `Dimenship.ShellModel` (interaction models over
  Core) and the Godot scripts. A rule can be moved down a layer and gain a test.
- **One door.** The Godot scripts send a command from eight call sites, all through
  `ShellActions.Execute`; the command methods are internal since 71e9b0f.
- **The snapshot by reference.** `ShellRoot._Process` compares references and delivers on a change. No
  dirty flags, no per-field comparison.
- **Projections with the words in one place.** `Presentation/` takes `(snapshot, catalog)` and answers
  what a screen shows; `WaitText`, `OrderList`, `RoomReport`, `ExecutorCondition` are each read by the
  card, the inspector and the replay alike.
- **Shell models.** `MakeHereModel`, `ProgramEditor`, `LaunchComposer` and `MissionMonitorModel` hold a
  screen's decisions with no widget in sight, and are tested against the shipped vessel. This is the
  pattern the findings below ask for more of.
- **The engine's collaborators.** `Resolver`, `StorageMath`, `Needs`, `RoomCall`, `EngineOrderWorld` and
  `SnapshotBuilder` are stateless, are handed the catalog and the state and never the engine, and have
  direct tests.
- **The safety nets.** `MaterialLedger`, `RandomPlayer` and `tools/replay-diff.sh` can prove a refactor
  changed nothing. S1 and S3 lean on them.

---

## S1. A room's wait is worked out three times

Why a room is not working is the most-read fact in the game, and it has three producers.

1. **The tick sets it as a side effect and saves it.** `SetWait` is called from about two dozen places in
   `SimulationEngine.Rooms.cs`, in the call (`SayWhy`, line 164) and in the room's step (`StepRoom`, line
   736). `FacilityInstance.Wait`, `Missing` and `SomebodyIsMakingIt` are state
   (`State/VesselState.cs:413`) and are in the save. The reading is also an input: `StepRoom` line 788
   reads back the wait the call phase wrote to decide the wait the step leaves.
2. **After a command the engine imitates the next tick.** `ReadRooms` (line 272) walks the rooms twice
   through `ForecastCall` with a `CallTally` of what the rooms before would take, and writes the same
   fields. Its branches are the step's written again: line 294 and line 801 are the same expression,
   `CallCannotLoad(room, batch) && GoodsCannotGoHome(room) ? StorageFull : WaitingForDelivery`. The doc
   comment at line 255 says of the tally "it is not shared code", and names the one test that fails if
   the two drift.
3. **The words re-derive the help from the snapshot.** `Presentation/WaitText.cs` is 863 lines, and its
   private half (`Help`, `RoomsMaking`, `PassiveMakers`, `GoingHome`, `InHand`, `Loop`, `Reach`,
   `ReactorHelp`, `Lacking`, lines 398 to 716) mirrors the kernel's `SomebodyMakes` and
   `OnItsWayToStorage` (`Rooms.cs:607` and `679`) over snapshot records.

**What goes wrong.** The three drift, and each drift was fixed by exporting one more kernel answer to
the snapshot so the words stop guessing: `RoomState.SendingHome`, `AnsweredBy`, `Kits`, `AnyOf`,
`TaskInstanceState.GoingHome`, `OrderReading.Delivering` and `HelpComing`. Their doc comments each
cite the fix round that added them. A small change to what a room does (a new wait, a new way goods
leave, a new kind of help) has to be made in the step, in `ReadRooms` and in `WaitText`, and only
random play finds the one that was missed.

**The refactor.**

- One function answers a room's wait from the state and a tally, changing nothing. The tick calls it
  after it has acted; `ReadRooms` calls it with the forecast's tally. The step keeps its actions and
  loses its `SetWait` calls.
- The kernel answers help as one reading, a kind (`BeingMade`, `OnTheWay`, `Loop`, `StorageFull`,
  `Behind`, `Nobody`) and the facility or storage it names, beside the wait. `WaitText` words it, and
  its mirror of the kernel's predicates goes. The seven snapshot fields above fold into that reading
  where they exist only to feed the words.
- Whether `Wait` stays saved is then a separate, smaller question: it must stay if the utilization
  window is filled from it before the first tick after a load.

This is the largest lever and the riskiest change. It goes last, alone, behind the 2,000-seed random
play and `tools/replay-diff.sh`, and it wants a spec first.

## S2. Six vocabularies say why something is not working

`ExecutorStatus` and `PostponeReason` (`Simulation/Ids.cs:82` and `142`) still stand for a passive
source and a transport line. `RoomWait` (`Simulation/WorldSnapshot.cs:156`) stands for a room.
`UtilizationCategory` (`State/VesselState.cs:35`) counts time under either. `ExecutorStanding`
(`Presentation/ExecutorCondition.cs:8`) reconciles them for a card, and `ConstructionPhase`
(`Presentation/ConstructionProgress.cs:21`) reads a slot through the waits of the rooms on its order.
The shell then has `Conditions` and `StageIcons` over those.

**What goes wrong.** `RoomWait` members are named in twelve files. Adding one means a row in each of:
the enum, `UtilizationWindow.CategoryOf`, `IsStuck`, `SayWhy` or `StepRoom`, `ReadRooms`,
`WaitText.For`, `WaitText.Reading`, `ExecutorCondition`, `ConstructionProgress`, `StageIcons`, the
card's headline, and `UnfinishedPlay` in the replay. Most of those switches throw or fall through for
a member they do not name, so a missed one is found at run time.

**The refactor.** One descriptor per `RoomWait` in Core: its utilization category, whether only the
player can end it (`IsStuck`), its plain words, its standing and the subject it names. The switches in
`CategoryOf`, `IsStuck`, `WaitText.For` and `ExecutorCondition` become reads of it. The shell keeps one
table from wait to icon and colour (`StageIcons` already is that). One test in each project asserts
every member has a row. It is mechanical, changes no behaviour, and `replay-diff` proves it.

## S3. One new state field is seven edits

A value the engine starts keeping goes into: the state class, the save DTO (`State/Save/SaveFile.cs`),
the capture and the restore in `WorldSave.cs`, the seeder, `SnapshotBuilder`, the snapshot record, and
then the tests' builders. Two of those stops are single methods too long to edit safely:

- `WorldSave.Restore(WorldStateDto, …)` runs from line 949 to 1397, about 450 lines.
- `JsonContentSource.LinkScenario` runs from line 1636 to 2217, about 580 lines.

Issue #65 lists both files as large and says neither should be split without a ticket of its own.

**The refactor.** Split each method along the sections it already has (vessel, storages, facilities,
lines, tasks, orders, missions, programs for the save; storages, facilities, routes, placements,
unfinished, intro for the scenario), one private method per section with the same error list. No
format changes, no version bump, and the save round-trip tests and `replay-diff` guard it.

**Separately, a decision for the owner.** `ComputeLedger`, `ReservationLedger`, `RobotLedger` and
`CaseLedger` are each declared, seeded, saved and restored, and nothing in the engine reads or writes
one. `AlertLedger` is read by the snapshot and nothing raises an alert. `FacilityInstance.Programs`,
`EnergyEfficiencyPermille` and `IntegrityPermille` say "nothing does yet". They are the GDD's future,
and each is carried through four files today. Removing them moves the save version and re-records the
demo's checkpoints, so it is a choice and not a cleanup.

## S4. The snapshot lacks the archetype, so the shell reads the wrong scenario

`ExecutorState` carries a facility's type and no archetype id. Three sites in the shell need the
archetype or the layout and get it from `ShellContent.DefaultVessel`, not from the scenario being
played:

- `dimenship/scripts/ui/focus/ExecutorCard.cs:68`
- `dimenship/scripts/ui/panels/FacilityInspectorPanel.cs:375` (its comment says why: "ExecutorState
  carries no FacilityArchetypeId of its own")
- `dimenship/scripts/ui/focus/BaseGraphFocus.cs:38` (the base graph's placements)

**What goes wrong.** Nothing today, because `campaign.json` is based on the default vessel and shares
its facilities and layout. The first scenario that differs draws the wrong graph and quotes the wrong
build. The same class of fault already happened once: `ShellLaunch.cs:30` records that MAKE "once read
the default vessel's and offered recipes a Campaign has not unlocked", which is why
`ShellLaunch.Playing` exists. Thirteen sites use `Playing`; these three were missed.

Around it, two smaller things of the same shape:

- **Statics.** `ShellContent.Catalog` is read 65 times in 25 files and `ShellLaunch.Playing` 13 times
  in 8. Loading a save (#87) has to change what "the scenario being played" means, and
  `ShellRoot.cs:897` already says so.
- **Lookups.** The shell and the projections find a snapshot's executor, storage, line or order by a
  linear `FirstOrDefault` about 55 times. It costs nothing on twelve facilities; it is noise at every
  call site, and each writes its own answer to "what if it is not there".

**The refactor.** Put `Archetype` on `ExecutorState`. Give the snapshot `Executor(id)`, `Storage(id)`,
`Transport(id)` and `Order(id)` beside the `LabelOf` and `Program` it already has. Hand the catalog and
the scenario to panels on `ShellContext` (a `Session` of the two), and keep the statics for the start
screen alone.

## S5. `ShellRoot` is where every new thing lands

`dimenship/scripts/ui/ShellRoot.cs` is 1,159 lines and holds eight jobs: panel registration, the
action table (`WireActions`, 165 lines of lambdas), layout state and persistence, zone visibility and
the lent side panel, four modal surfaces (settings, the intro, the lawyer's plate, the launch
holoscreen), the demo (director, overlay, presenter kit, ports, `RestartDemo`, the console raise), the
menu bar and the backdrop.

**What goes wrong.** The modal rule is kept by hand. Each surface sets `Suspended = true` on opening
and `Suspended = KeysHeld()` on closing (nine writes: lines 697, 706, 923, 929, 958, 978, 1014, 1020,
and `DemoOverlay.cs:725`), each open guards against the others by naming them
(`_settings is not null || _intro is not null || _launch is not null`), and `KeysHeld` and
`KeysHeldElsewhere` list the surfaces again. A fifth surface is five edits in this file, and missing
one hands the keyboard to a vessel the player cannot see. Demo knowledge is spread through the same
class: `_director is not null` decides the trip's pacing (line 463) and whether the lawyer's plate is
offered (line 506).

**The refactor.** Three classes out of one, each small:

- **A modal stack.** It owns what is open, answers "may this open now" from one rule, and `Suspended`
  is derived from "anything is open" instead of written by each close.
- **A demo host.** The director, the overlay, the presenter kit, `DemoPorts`, `RestartDemo` and
  `RaiseConsole`. `ShellRoot` asks it two questions (is this a demo shell, does the demo hold the keys).
- **A layout controller.** `_layout`, `Persist`, `ApplyLayout`, zone visibility, the lend.

`ShellRoot` keeps `_Ready`, `_Process` and the wiring.

## S6. `ShellContext` is a parking lot cleared by hand

`Zone.Show` frees a panel on every view change, so anything a view must remember is parked on
`ShellContext`: `GraphZoom`, `GraphPan`, `GraphFramed`, `GraphFitted`, `PendingGraphFrame`,
`ProgramScreen`, `PendingProgramTarget`, `MissionMonitor`, `MakeHere` and `Verbose`. Its own summary
still says "Deliberately tiny".

**What goes wrong.** When the world is replaced (a demo jump today, a load with #87),
`ShellRoot.ClearParkedSession` (line 318) nulls four of them by name and clears the selection. A new
parked field that speaks of the world and is not added there carries the old world's ids into the new
one. The comment on that method describes exactly this fault for the Missions panel.

**The refactor.** Parked state goes in one bag keyed by type, with two lifetimes said at the point of
parking: the world's (dropped whole when the world is replaced) and the session's (the camera, the
verbose switch). `ClearParkedSession` then clears a lifetime and names nothing.

## S7. The inspector decides in Godot code

`FacilityInspectorPanel` is 1,219 lines plus 150 in its `.Space` part. `Executor()` (line 351) is 195
lines branching over a bare slot, a preparing slot, an unbuilt slot with and without an order, a pad, a
room and a passive facility; `ExecutorCard.Refresh` is 152 lines over the same cases. The 31,100 lines
under `dimenship/scripts/` have no unit tests: the rehearsal is their one automatic check, and it
plays one route.

**What goes wrong.** The panel already keeps two mechanisms side by side, recycled rows (`_lines`) and
persistent controls shown by set (`_persistent`, `_shown`, `_splitAt`, `_tail`), and each new row has
to know which it is and where in the order it falls. Which rows a selection shows is a decision, and
today it can only be checked by eye.

**The refactor.**

- **A section per subject.** Slot, pad, room, passive facility, storage, line, power, and the order
  list with nothing selected. Each is a control with `Refresh(snapshot)` that says whether it shows.
  The panel picks sections and holds none of their state. `PadControls`, `RoomControls`,
  `MakeControls`, `EjectControls` and `OrderCards` are already this shape.
- **The rows as a model.** What a selection shows (name, value, colour role, fill, icon) is a list a
  `ShellModel` type answers from `(snapshot, catalog, selection)`, tested against the shipped vessel.
  The Godot section draws the list.
- **The rule for new work**, to put in `dimenship/scripts/ui/CLAUDE.md`: a decision goes in a
  projection or a shell model, and Godot code draws what it is handed.

`MissionScene` (1,973 lines) and `LaunchHoloscreen` (1,261) are the next two by size. They were not
read closely enough here to propose a split.

## S8. The largest UI area is a concept mock

`dimenship/scripts/ui/focus/loadouts/` is 4,863 lines in 22 files, more than the panels or the base
graph, and is labelled on screen as a concept preview. It keeps its own catalog and library with
shipped ids as strings (`LoadoutCatalog.cs:226`, `LoadoutLibrary.cs:65` and `85`).

**What goes wrong.** Every change to the theme, to a shared control or to `PanelBase` has to keep a
fifth of the shell's code compiling and looking right for a view nothing builds from.

**The decision.** Either it is frozen (it may depend on the theme and `PanelBase` and on nothing else
shared, and shared code never changes for its sake), or the part of it the game will keep is named and
the rest is cut. Robots are not designed yet, so freezing is the cheaper answer until they are.

## S9. The quick kernel suite takes almost five minutes

In this session `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow"` ran 4m43s.
Per-test timings from the `.trx`: 260 s of test time, of which

| Test | Seconds |
| :--- | ---: |
| `RandomPlay_LosesNothing_AndEveryOrderFinishes(Unfinished)` | 128.6 |
| `RandomPlay_LosesNothing_AndEveryOrderFinishes(Stocked)` | 101.0 |
| the other 1,358 cases together | 30 |

The Replay suite took 4m30s on the same filter. `RandomPlayTests`' own comment says the quick suite
"can spare" a minute; five seeds a vessel no longer fit in it. The container is slower than a
developer's machine, but the share is the point: two cases are 88% of the run.

**The fix.** A middle category for the five-seed play (or one seed a vessel in the quick suite), so the
loop for a small kernel change is about half a minute, and a note in the root `CLAUDE.md` of which
filter is for which moment. The Replay suite wants the same look.

## S10. History lives in comments and notes

About 570 places in the production code cite a fix round, a task number, a ruling or an issue, and
many doc comments tell what the code used to do ("it read CHANGING OVER here and the tick then read
WAITING FOR DELIVERY", "until the old plans went"). The nested `CLAUDE.md` files are 42,500 words; the
kernel's is 11,700, in bullets of 300 words and more.

Issue #65 item 12 closed "the Gotchas are a changelog" by splitting the notes into nested files. The
split worked; the bullets inside them have since grown the same way.

**What goes wrong.** The house rule, a comment says why and names the failure it prevents, is good and
is not the problem. The cost is that a small change has a paragraph of history to edit in the code and
another in the notes, and a reader has to separate the present rule from the story of how it was
found.

**The convention.** A comment states the rule as it is and the failure it prevents. How it was found
(the seed, the fix round, what it read before) goes in the commit message and, when it matters, in a
dated review. A notes bullet is the invariant and a pointer to the spec. No sweep is proposed: apply it
to what a change touches.

---

## Suggested order

1. **No behaviour change, small.** S9 (#101; minutes of work, and every later step runs the suite), S4
   (#102), S2 (#104).
2. **Shell structure.** S5 (#105), S6 (#106), S7 (#107). Each stands alone; S6 before #87, which needs it.
3. **Mechanical splits.** S3 (#108), under the save round-trip tests and `replay-diff`.
4. **S1 (#103), alone,** with a spec first, then the 2,000-seed play and `replay-diff` on every step.

S8 (#109) and S10 (#110) are a decision and a convention, to settle whenever the owner chooses.
