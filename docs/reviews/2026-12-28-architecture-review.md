# Architecture review: the map, and what no single component can fix

Date: 2026-12-28. Scope: `src/`, `tools/` and `dimenship/scripts/` on `master` at `d1e95ab`: 89,020 lines of C# in six
projects, and 66,836 lines of tests. The review before this one is `2026-10-20-codebase-architecture-review.md`, whose plan is
built; what it settled is not reopened here.

This review proposes and changes no code. It maps the code, then lists only the findings that cross components. What is
inside one component is left to that component's own pass
(`docs/superpowers/plans/2026-12-28-simplification-round.md`).

**How it was measured.** A throwaway Roslyn program read every file as one compilation and counted references between types,
cycles, method lengths, repeated bodies and members nothing uses. It left 80 compile errors unresolved (generated JSON
code, and one ambiguous `FileAccess`), so its list of unused members is a list of candidates, not of facts. Every finding
below was then read in the code.

## The map

```mermaid
flowchart TD
    Godot["dimenship/scripts (Godot)<br/>32,955 lines"] --> Model["ShellModel<br/>12,736"]
    Godot --> Shell["Shell<br/>7,572"]
    Godot --> Core["Core (the kernel)<br/>32,978"]
    Model --> Shell
    Model --> Core
    Tools["tools: Replay, DemoCheckpoints<br/>2,779"] --> Core
    Tools --> Model
```

| Part | Lines | What it answers |
| :--- | ---: | :--- |
| Core `Content/` | 10,595 | The rulebook and its JSON loader, **and the simulation of a trip** (3,560 of these lines) |
| Core `Programs/` | 1,792 | The language facilities and bots are programmed in |
| Core `Orders/`, `Production/` | 1,440 | Planning an order; what a job takes and makes |
| Core `Simulation/` | 9,829 | The engine, its stateless helpers, and the snapshot |
| Core `State/`, `State/Save/` | 6,164 | The world as saved, and the save format |
| Core `Presentation/` | 3,148 | Readings of a snapshot, in the player's words |
| Shell | 7,572 | Geometry, drawings, motion and settings, with neither Godot nor the kernel |
| ShellModel | 12,736 | What each screen offers and says, testable without Godot |
| Godot | 32,955 | Controls, drawing, and wiring |

**What is sound, and should be left alone:**

- No project refers upward, and two of these rules are held by tests.
- The engine's helpers (`Resolver`, `StorageMath`, `Bookings`, `Needs`, `RoomCall`, `RoomHelp`, `RoomWaits`,
  `SnapshotBuilder`) are built over the catalog and the state and are never handed the engine.
- `SimulationEngine` is 3,840 lines, but it is twelve files by concern and `Tick` is the one place that orders them. It needs
  no further split.
- There is little copying. In 89,020 lines, 15 method bodies occur more than once, and most are one line long.
- The quick tests pass on this commit: Core 2,523, Shell 566, ShellModel 886, Replay 102.

## Findings that cross components

| # | Finding | Weight |
| :--- | :--- | :--- |
| B1 | The check a refactor is held to never flies a trip | High |
| B2 | The simulation of a trip lives in `Content/`, and ties the catalog into a cycle | Medium |
| B3 | `Content` and `Programs` reach up into `Presentation` for three types | Medium |
| B4 | Three screens build the same projector glass by hand | Medium |
| B5 | Shared controls live inside the feature that needed them first | Medium |
| B6 | The game's mission scenes belong to the demo, and Robotics and Launch need each other | Medium |
| B7 | `MissionScene` and `LaunchHoloscreen` each do several screens' work | Medium |
| B8 | The kernel's notes are 75 KB, and every agent that opens a kernel file loads them | Low, but paid every time |

### B1. The check a refactor is held to never flies a trip

`tools/replay-diff.sh` runs the scripts in `tools/Dimenship.Replay/scripts/` and leaves out `scripts/unfinished/`. Its comment
says those policies "decide nothing on any script without a build order". That is true of the scripts it runs, but the
only `LaunchExpedition` in the harness is in `UnfinishedPlay.cs:198`, which only the left-out scripts reach.

So no script the check compares launches anything. Plans have relied on it for exactly that: `2026-12-28-what-a-trip-leaves.md`
says of it "a mining trip comes out as it did". The trips' own tests are many and ask invariants of 200 seeds, but
an identical report says nothing about `FieldTrip`, `FieldRun`, `Steering` or the fight.

Running all ten scripts and the four unfinished ones under both their policies, six at a time, took 45 seconds. So the
check can cover trips and still take less than its present five minutes. No replay fights: the
policies fly to the mining site and never to the Lost Ship, so the fight needs a comparison of its own.

### B2. The simulation of a trip lives in `Content/`

`Content/` is described as the rulebook, immutable and loaded once. Fifteen of its files (3,560 lines) are something else:
`FieldTrip` (five files, 1,380 lines), `FieldRun`, `FieldTrace`, `Steering`, `Flight`, `BotDamage` and the rest fly bots, cut
rocks and fight drones tick by tick. They began as one derived value and became the second simulation in the kernel.

The cost is a cycle of twelve types that includes `ContentCatalog`, `StratumDefinition` and `FieldTrip`, so the rulebook
cannot be read without the flight. **Fix:** a `Trips/` namespace beside `Simulation/`. The site's authored rules (`FieldRules`,
`SwarmRules`) and the sequence that grows a field from them stay in `Content/`. Moving files alone would not break the cycle:
three limits (`Steering.LeastAcceleration`, `FieldRun.BotWidth`, `FieldRun.PlacesAtARock`) and the hit sums on `WeaponPart` point back,
and have to move first.

### B3. `Content` and `Programs` reach up into `Presentation`

Three types cause all of it:

- `NodePlacement` is authored content (`Scenario`, the loader) declared in `Presentation/BaseGraphLayout.cs:21`.
- `ItemQuantity` words an amount of an item. `BotBuild`, `RunNote`, `RuleText` and the engine's refusals all use it.
- `RunNote.Text` is a trip report's wording, and needs `BotLackText`.

**Fix:** move the first two to `Content/`, beside `Scenario` and `ItemDefinition`, and the third to `Presentation/`. A test then
holds the rule by reflection, as `CoreAssemblyTests` holds the others. `Simulation` may go on reading `ExecutorStanding`,
`WaitSubjectKind` and `BotLackText`: the wait table and the refusals are words the kernel owns by design.

### B4. Three screens build the same projector glass by hand

The scrim, its frost, the slab, the glass panel, the centring above the emitter, the press that finishes a reveal, and the
closing guard are written in `CampaignIntro.cs:174`, `LaunchHoloscreen.cs:221` and `DemoOverlay.cs:197`. The first two are the same
text for sixteen lines, comments apart. `Skips` is the same text in the launch screen and the demo.

**Fix:** one control that owns the frame and calls its screen to fill it. `StartScreen` shares only the slab and the glass
drawing, and stays as it is.

### B5. Shared controls live inside the feature that needed them first

| Control | Lives in | Also used by |
| :--- | :--- | :--- |
| `IconSlot` | `focus/` | the shell's chrome, robotics, launch, missions, panels, inspector |
| `SvgRaster` | `missions/` | demo, launch, robotics |
| `FittingBox`, `PickerRow`, `LeaderLayer`, `LineArtThumb` | `launch/` | robotics |
| `Ladder` | `focus/programs/` | robotics |
| `GlassSlab`, `ProjectorGlass`, `PlateFrame`, `LaserArt`, `DemoArtLibrary` | `demo/` | start screen, intro, launch, missions |

Every view's namespace is `Dimenship.Ui`, so moving them changes no code. What it changes is whether the next view finds the
control or writes another. **Fix:** `ui/widgets/` and `ui/glass/`, each `.uid` file moved with its script.

### B6. The game's mission scenes belong to the demo, and Robotics and Launch need each other

`DemoTimelines` maps a site to its scene's timeline. The Mission Monitor's card and feed, the scene and `TripLog` all read
it, in an ordinary campaign too. So `Missions` depends on `Demo`, which depends on `Missions`. **Fix:** move it to `Missions/` under a
name that says what it is (`SiteTimelines`).

`BotPlace` in `Robotics` reads one constant, `LaunchComposer.WaitingForRefit`, while `Launch` reads `BotPlace`. **Fix:** the
constant moves to `BotPlace`, which is where the words for a bot's place are.

### B7. `MissionScene` and `LaunchHoloscreen` each do several screens' work

| Type | Lines | Fields | What it mixes |
| :--- | ---: | ---: | :--- |
| `MissionScene` | 2,436 | 65 | Loading a scene, fitting a window, the crew's actors, rocks, dust and lasers, the fight, the craft's shift, two clocks |
| `LaunchHoloscreen` | 1,571 | 59 | The reveal, the header, bays, the site list, stock, past fields, gifts, the simulation's variant |

`JsonContentSource` (3,672) and `WorldSave` (2,861) are longer and are not the same fault: each is a list of independent
functions, one a section. These two are one object whose parts share fields. The fight has just added a
third file to `MissionScene`, with a layer of its own nested in it. **Fix:** in their own passes, take out the parts that share no
field with the rest.

### B8. The kernel's notes are 75 KB

All notes together are 327 KB, and `src/Dimenship.Core/CLAUDE.md` is 75 KB of it, near 19,000 tokens. The root file asks for "the
invariant and a pointer". The save-format section also tells what versions 5 to 18 changed, which no reader of version
19 needs. **Fix:** move the history to a dated record, as the exact cases of orders and rooms were on 2026-12-24.

## Considered and not proposed

- **Putting the ids and amounts in a namespace of their own.** `Content` refers to `Simulation` 275 times, and all of it is
  ids, amounts, units and `FacilityType`. The name misleads a little, and the fix would touch every file for no behaviour.
- **One shared reader for content and saves.** Declined in October, for reasons that still hold.
- **Breaking up the 20-type cycle in the engine.** Its links are static questions such as `EngineOrderWorld.IsRoom`, inside one
  assembly. The pass over orders and rooms may move that one.
- **Folders inside `Dimenship.Shell`.** Its 52 files in one folder are found by name well enough.
