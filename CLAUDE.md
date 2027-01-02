# CLAUDE.md

Guidance for AI assistants working in this repository.

## What this is

**Dimenship** — a deterministic, operational-time strategy game built in **Godot 4.7.1 with C#**.
The player supervises a dimensional vessel through a SCADA-style schematic: production facilities,
transport lines, storage, energy, and (eventually) autonomous missions, robots and a case board.

`docs/design/game-design.md` is the authoritative design document. When two documents disagree on
vocabulary or behaviour, the GDD wins — that rule is stated in the specs and is followed by the code
(`FacilityType`'s members, item ids and facility labels all come from GDD §5.8 / §5.9).

## Layout

```
DimenshipGame.sln            All ten projects
Directory.Build.props        Nullable enable, LangVersion latest — applies to every project
src/Dimenship.Core/          The simulation kernel. No Godot, no float.
src/Dimenship.Shell/         Engine-free shell types: panel ids, layout state, graph geometry.
src/Dimenship.ShellModel/    The shell's interaction models (what a facility is asked to make, launches, Robotics, the demo), over Core. No Godot.
dimenship/                   The Godot project (res:// root). References both src projects.
tests/Dimenship.Core.Tests/  NUnit tests for the kernel.
tests/Dimenship.Shell.Tests/ NUnit tests for the shell types.
tests/Dimenship.ShellModel.Tests/ NUnit tests for the shell models, against the shipped vessel.
tools/Dimenship.Replay/      Headless replay harness: a script of demands in, a metrics report out.
tests/Dimenship.Replay.Tests/ NUnit tests for the harness.
tools/Dimenship.DemoCheckpoints/ Plays the demo through and writes its checkpoints into dimenship/demo/checkpoints/.
tools/export-demo.sh         Exports the Windows build of the demo to build/windows/ (gitignored).
tools/rehearse.sh            Rehearses the exported build on its own (and, with --movie, records the fallback video).
docs/                        GDD, design specs, plans, reviews, and the presenter's one-page rehearsal sheet
                             (publisher-demo-rehearsal-sheet.md). README.md there is the index.
.claude/skills/              Repo-local skills: svg-icon-maker, and yolo (the /yolo autonomous driver).
```

### `dimenship/` — the Godot project

```
scenes/StartScreen.tscn      Main scene (project.godot points here)
scenes/Shell.tscn            The game shell; script is scripts/ui/ShellRoot.cs
scripts/ShellContent.cs      Loads the catalog once per process out of res://content
scripts/GodotContentFileSystem.cs   The one place in the repo that must name a Godot type to read content
scripts/ui/                  Shell chrome: ShellRoot, Zone, Rail, StatusBar, ShellActions, panels
scripts/ui/focus/            Centre views — BaseGraphFocus, cards, GraphCanvas
scripts/ui/focus/programs/   The programming view: the facilities' programs, the miners', and the story missions' uploaded one
scripts/ui/focus/robotics/   The Robotics screen: the roster, a bot's card with its sockets on its drawing, new bots and refits
scripts/ui/widgets/          Controls more than one view draws with: IconSlot, SvgRaster, Ladder, BusyChartView, and the box, picker row,
                             leader lines and thumbnail of a frame's drawing. Look here before writing one
scripts/ui/glass/            The projector glass every plate stands on: GlassScreen (a modal screen on it: the intro and the launch are the
                             two), GlassSlab (the rising pane), ProjectorGlass (the glass and its emitter, drawn), PlateFrame (a plate's
                             drawings and sentences), LaserArt (a drawing brought up by a row of light), DemoArtLibrary (the art a beat names)
scripts/ui/demo/             The publisher demo's screens: DemoOverlay, BriefingPanel, StoryPlate, ObjectiveTracker, ObjectiveChecklist,
                             DemoSession, DemoPorts, and PresenterKit (the presenter's four keys)
scripts/ui/intro/            CampaignIntro: a scenario's intro, and the lawyer's plate, each a story plate on the rising glass
scripts/ui/launch/           The launch holoscreen: LaunchHoloscreen (a pad's LAUNCH, on the projector glass),
                             FlightPlanStage (the craft, its bays and the route to the site), CraftBayArt (the craft's
                             drawing and where its bays sit), BotPicture (a bot's frame and drawing), TripBar (the trip's phases, to
                             scale), and FittingPicker (a bay's picker)
scripts/ui/missions/         The mission animation and the Mission Monitor: MissionScene (a site's scene with its actors,
                             drawn whole or as a window), MissionMonitorPanel (the console's Missions panel), MissionFeedView (its featured feed), MissionReplayView (a past trip, played again),
                             MissionCard (a feed as a square card), FieldBackdropLayer (a field's nebula, stars and dust), and MissionArtLibrary (a site's scene and the glyphs)
scripts/rehearsal/           The demo's autopilot (Plan 7): Autopilot, PresenterHands, RehearsalSession.
                             Present in every build, started only by `--rehearse`.
demo/checkpoints/            The recorded checkpoints: a world save and a director record per beat visit
export_presets.cfg           The Windows Desktop export preset (Dimenship.sln beside it is what the C# export requires)
content/                     The JSON content tree: manifest.json, catalog/, scenarios/
assets/icons/{facility,item,status,control}/   Flat SVG icons, tinted at runtime
assets/loadouts/{frames,tools,fittings}/   The bots' frames in line art, bare and as the lamp camouflage makes of them, + JSON sidecars that place their sockets, each tool as it is mounted on one, and a picture of each fitting that ships
assets/missions/scenes/      A site's scene line art + its JSON sidecar of named places, one pair per site
assets/missions/glyphs/      The craft (hull and drive), miner, surveyor, lamp (a bot in camouflage), hauler, turret, fighter and drone glyphs, the miner and the hauler drawn closer, a gun per weapon and the craft seen small, and the evidence bot and the cleaner in jointed
                             pieces with a file of joints each, that the mission animation stands on a scene
assets/missions/rocks/       The five pebbles a trip's rocks are drawn as, in line art on a 32-unit square
assets/demo/                 The demo's own line art (Plan 6, the intro redrawn to the story): four intro panels, the lawyer,
                             the corridor (the lead's recording) and the launch pad, each with a Keep File sidecar
```

## Where the detailed notes live

This file holds only what applies everywhere. The rest is in nested `CLAUDE.md` files, which Claude Code
loads when it reads files in their directory, so a session pays only for the notes of the code it
touches. **Before changing code in an area you have not opened yet, read its file** — a cross-reference
such as "the Gotchas" or "the content pipeline" means the section named here.

| Notes | What they cover |
| :--- | :--- |
| `src/Dimenship.Core/CLAUDE.md` | The kernel's namespaces; **orders and rooms** (planning, the order book, a room's program and waits, hold / cancel / eject, deliveries); **bots** (the roster, builds, new bots and refits); the **projections**; the **determinism contract** in full (tick phases, conveyor belts, `Built` / `Commandable` gates); the **save format**; the **Gotchas** (recipe choice, a slot's surplus, standing orders, commands); **expeditions** (the launch and the landing, the story's locks, a trip to a rock field, the swarm); the **designed-but-not-built** salvage and facility upgrades (`module` and `slot` already mean something else); and the bot tier. |
| `dimenship/content/CLAUDE.md` | The **content pipeline**: manifest, `basedOn`, story locks, sites and rock fields, frames, fittings and purposes, the hangar and bot tier, loader phases; route lengths; demo trip timing. |
| `src/Dimenship.Shell/CLAUDE.md` | Engine-free shell rules: `BayLayout`, `SvgStrokes`, `ScanReveal`, `GlassMotion`, `SvgSource.IsWellFormed` (Godot crashes on malformed SVG), `FrameClock.StepMs`. |
| `src/Dimenship.ShellModel/CLAUDE.md` | `MakeHereModel`, the demo director and beats, presenter kit and rehearsal rules, mission animation timelines, `LaunchComposer`, `RoboticsScreen`, the chats with Mara and `LawyerRequest`. |
| `tools/Dimenship.Replay/CLAUDE.md` | The replay harness: scripts, commands, controllers, `assign`. |
| `dimenship/scripts/ui/CLAUDE.md` | The Godot shell's chrome: snapshot delivery, panel ids, `ShellActions`, settings, audio, palette and type roles, icons, start screen, `GO TO LAUNCH PAD`, conditions, status bar, inspector, and the facilities' queues and orders. |
| `dimenship/scripts/ui/focus/CLAUDE.md` | The base graph: edge bands, belt cargo, camera, routing, unbuilt slots, hangar clamps and the selection halo. |
| `dimenship/scripts/ui/focus/{programs,robotics}/CLAUDE.md` | Programs (the facilities' own, the miners', and the story missions' uploaded one) and the Robotics screen. |
| `dimenship/scripts/ui/{intro,demo,launch,missions}/CLAUDE.md` | The campaign intro and lawyer's plate; the demo overlay, briefings and presenter kit; the launch holoscreen; the Mission Monitor and its animation. |
| `dimenship/scripts/ui/{glass,widgets}/CLAUDE.md` | The projector glass, how a drawing comes up off it and the traceable SVG subset; the controls more than one view draws with. |
| `dimenship/scripts/rehearsal/CLAUDE.md` | The `--rehearse` autopilot. |

Each `tests/*/CLAUDE.md` imports the notes of the project it tests.

**Keeping this file small.** A new note goes in the nested file nearest the code it describes (create
one beside the code if none exists, and add it to the table above). Only a rule that binds every
project belongs here.

A bullet in any of these files is **the invariant and a pointer** to the spec or the code that explains it. One that needs
more than a few sentences is a section of a spec. *Orders and rooms* in `src/Dimenship.Core/CLAUDE.md` is the worked example.

## The rules that are enforced, not just agreed

`tests/Dimenship.Core.Tests/Content/CoreAssemblyTests.cs` asserts three invariants by reflection.
Breaking any fails the build's tests, and all fail quietly if left to discipline:

1. **`Dimenship.Core` references neither Godot nor `Dimenship.Shell`.** The kernel is replaceable-UI
   by construction. Anything that must touch Godot goes behind a seam — `IContentFileSystem` is the
   worked example, implemented by `GodotContentFileSystem` in the game and by
   `MemoryContentFileSystem` / `DirectoryContentFileSystem` in tests.
2. **No `float` or `double` anywhere in `Dimenship.Core`** — not in a field, property, parameter or
   return type. Two machines replaying the same tick must reach the same number, and floating point
   does not promise that.
3. **Which part of the kernel may name which.** `Content` names nothing of `Trips`, and neither `Content` nor `Programs`
   anything of `Presentation`. A constant leaves no trace in what is compiled, so one read across is the reviewer's to catch.

Additional guards in the test suite: `NoStateType_HoldsAContentRecord` (state names content by id
only), `EveryValueTheSnapshotShows_ComesFromTheCatalogAndTheState`, and
`DeterminismSurvivesASave_WhichIsWhatCatchesAFieldLivingOnlyInTheEngine`.

## Numeric conventions

- **Integers only in the kernel, `decimal` included.** `Units.Format` is a quotient and a
  remainder (R7). The reflection guard reads signatures, so a cast inside a method body is the
  reviewer's to catch. Quantities are **milli-units** (`3600000` = 3,600 units), work is
  in milli-work, energy in the same milli-watt units as capacity and draw.
- **Ratios are permille**: `CapacityPermille`, `ThroughputPermille`, all `1000` =
  100%. Divide by `1000` (or `StorageArchetype.FullHold`) at the point of use.
- **One tick is one simulated second.** Scale through `Units.TicksPerMinute` / `TicksPerHour`; never
  hand-roll a `60`.
- The content loader **rejects a fractional literal outright** — there is no float in the JSON format.

## The four-tier data model

Specified in `docs/superpowers/specs/2026-08-10-static-content-and-world-state-design.md`. Sorting a
new piece of data into the right tier is the first question to ask on any kernel change.

1. **Catalog** (`ContentCatalog`) — the rulebook. Loaded **once per process**, immutable, shared by
   every world opened during that run. Never copied into a save; a save references it by
   `ContentVersion` and by ids, and by nothing else.
2. **Scenario** (`Scenario`) — one campaign's authored starting position and node placements.
   **Retained, not discarded**: it holds every node slot the campaign will ever show, including ones
   nothing has been built in yet. Placement stays in content and never reaches a save, so editing a
   layout reaches campaigns already in progress. A link the engine needs on every tick is therefore
   not placement: a Launch Pad's `hangar` is authored on the scenario facility beside `localStorage`,
   copied onto `FacilityInstance.Hangar` and saved, and a save whose dock names another is reported as
   drift (`CheckDrift`), because a dock loaded without its hangar would refuse every launch in silence.
3. **World State** (`WorldState`) — everything that changes during play. Mutable classes, not
   records: the engine mutates it hundreds of times per tick. **State stores ids and deltas, never
   definitions, and never a value the catalog can already answer** — a label copied onto an instance
   means a rename in content never reaches an existing save.
4. **Authored content** — what the player wrote (programs, `WorldState.Programs`, saved whole). Ids carry a `user:` prefix, which the
   catalog id pattern `^[a-z][a-z0-9_]*$` cannot represent, so the two id spaces are provably
   disjoint rather than disjoint by convention.

An **order plan** is none of the four: `SimulationEngine.PlanOrder` turns the player's `OrderRequest`
into an `OrderPlan` (one job in one facility, and what it takes: each input, how much of it unbooked stock covers, and whether
anybody makes the rest) that MAKE HERE and BUILD show and throw away on every refresh. It is never saved and never on the snapshot; only `PlaceOrder` turns an approved plan
into an order, which is state. See `docs/superpowers/specs/2026-12-25-tasks-book-their-material-design.md`. An
order is the player's only way to make work; a program's job line makes the other kind of task.

Name resolution goes through `WorldState.NameOf(catalog, instance)` and nowhere else, so no call
site can forget the archetype fallback.

## Kernel essentials

The full contract is in `src/Dimenship.Core/CLAUDE.md`; these are the rules any change can break.

- `SimulationEngine` holds **no wall-clock reference and constructs no random source**. Time enters
  only through `Advance(long ticks)`; randomness comes from `WorldState.Random`'s per-domain streams,
  and `RngDomain` is append-only. Pause, speed and catch-up live in `SimulationDriver`, outside it.
- **Declaration order is the determinism contract.** A helper that reorders content, executors or
  items is hiding a bug. Enums that are saved or ranked are **appended to, never inserted into**; `PostponeReason` alone is
  placed by its priority, since a save holds a reason by its name.
- **A tick does the computer's scan's work, then advances expeditions, then the rooms' calls, then transport, then the enrolling of bots, then commissioning, then production, then sending home**, and
  `SimulationEngine.Tick` is the one place that order is written.
- **`(catalog, state)` is sufficient**: advancing 500 ticks, saving, loading and advancing 500 more
  equals advancing 1,000, byte for byte. Saves are version 22; versions 1 to 21 are refused and nothing upgrades them.
- **Anything outside the kernel changes the world through `SimulationEngine.Execute(Command)`**
  (the shell through `ShellActions.Execute`). Every command validates before it mutates, so a
  refusal changes nothing.
- **Every room runs its program**, shipped or the player's: named rules run top to bottom once a cycle, a later action
  overwriting an earlier one and `exit` ending the run. Its job lines choose a job while it has none: the
  work orders have for it by rank, or a product of their own, which makes a task that lasts while the line is reached; its
  load lines load for the job that stands. Nothing reads a queue but a passive source (`commandable: false`), on its one
  standing order, and a scenario's standing hauls.
- **A run takes its machine's time and makes up to a full run**, worked out from energy by `RunShape` and written nowhere. The kernel counts
  **lots**, the least of a product made at once; the player reads pieces, kilograms and full runs, never lots.
- **An order is one job in one facility and plans no parts.** A part is the player's to queue or a program's to make. The
  shipped factory programs make none, so a factory stops at a part nobody makes: chosen, not a fault.
- **Every task books what it takes, from the top of the ranking down** (`Bookings`), and loads only what was set aside for it.
  What tasks lack, less what is coming, is **need** (`Needs`), which is what joins facilities. Both are worked out each time
  and never saved, so nothing has to be settled by a cancel, a hold, an eject or a load.
- **A bot is an individual**: the roster (`WorldState.Bots`) says who each whole bot of a hangar's free stock is, what is fitted
  in its sockets and which program it keeps, and the two always agree. What a bot can do is read off its build and never stored. A launch names the bots that fly.
- **The computer's micro-cores are a limit, counted live** (`CoreUse`): a room whose batch is ready waits in line for them, what has started is never stopped, and
  one room may always work.
- **The planner's supply is the main hold's free stock and nothing else** (present less what calls,
  deliveries and booked tasks have set aside). Do not reintroduce netting of buffers, belts or queued output.

## Building and testing

```bash
dotnet build DimenshipGame.sln
dotnet test tests/Dimenship.Core.Tests
dotnet test tests/Dimenship.Shell.Tests
dotnet test tests/Dimenship.ShellModel.Tests
dotnet test tests/Dimenship.Replay.Tests
dotnet test DimenshipGame.sln          # all four suites, the Slow tests included: hours

# Which filter, when. The same filters work on one suite's project.
# After every edit: the quick tests.
dotnet test DimenshipGame.sln --filter "TestCategory!=Slow&TestCategory!=Medium"
# Before a commit: the Medium tests too (random play at five seeds a vessel, two long replays). Release halves the wait.
dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"
# Before merging a change to orders, rooms or the save: the Slow tests of the suite it touches, by hand. CI never runs them.
# The kernel's are 2,000 seeds a vessel, which is hours.
dotnet test tests/Dimenship.Replay.Tests -c Release --filter "TestCategory=Slow"

# A replay: content root, then script. Prints a Markdown report to stdout.
dotnet run --project tools/Dimenship.Replay -- dimenship/content tools/Dimenship.Replay/scripts/smoke.json
# The same, under a reference controller: queue-order (default) or replenishment
# (attentive and relaxed are the unfinished vessel's, below).
dotnet run --project tools/Dimenship.Replay -- dimenship/content tools/Dimenship.Replay/scripts/e1-b-urgent.json replenishment

# A refactor's behaviour check: every script under every policy, and every shipped field's trips and fights, built at a
# base ref and in the working tree, reports diffed. Exit 0 only if all are identical. A few minutes.
tools/replay-diff.sh master
# Across a commit that adds a required content or script field, the base build refuses the working
# tree's content, so every run fails. --base-content gives the base its own content and scripts; a
# difference may then come from content as well as code, so it is never the check for a refactor.
tools/replay-diff.sh --base-content master
# Across a commit that moves the save version, every final-state hash differs; --ignore-hash drops that line.
tools/replay-diff.sh --base-content --ignore-hash master

# The unfinished vessel is played by policy, attentive or relaxed, through a script's buildOrder; the report
# gains a Facilities finished table. Every slot finishes, first or not, at batch 1 and 5
# (docs/reviews/2026-12-16-room-programs-first-measurements.md).
dotnet run --project tools/Dimenship.Replay -- dimenship/content tools/Dimenship.Replay/scripts/unfinished/first-reactor_b.json attentive

# The demo: re-record its checkpoints after a content or beat change, then export the Windows build
# and ask it whether its checkpoints load (thirteen `ok` lines, exit 0).
dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints
GODOT=<console exe> tools/export-demo.sh && build/windows/Dimenship.console.exe --headless -- --verify-checkpoints

# The rehearsal: the exported build plays the demo by itself and writes OUT_DIR/report.md (exit 0 clean,
# 1 findings, 2 could not finish). --movie also records OUT_DIR/dimenship-demo.avi, the fallback video.
tools/rehearse.sh build/rehearsal/run [--movie]
# On the meeting laptop, in PowerShell, from the build folder (the console exe, never Dimenship.exe):
#   .\Dimenship.console.exe -- --rehearse --rehearse-out C:\rehearsal
```

Notes:

- `dimenship/Dimenship.csproj` uses `Godot.NET.Sdk/4.7.1` and needs that SDK on the NuGet feed; the
  non-Godot projects build with a plain .NET 8 SDK. **If only the SDK for plain projects is
  available, build and test the `src/`, `tools/` and `tests/` projects directly rather than the whole
  solution** — the kernel and shell suites are where the behaviour lives.
- There is **no `dotnet` toolchain preinstalled in the cloud session container**, but Ubuntu's
  archive is reachable: `apt-get install -y dotnet-sdk-8.0` installs a .NET 8 SDK that builds and
  runs the `src/`, `tools/` and `tests/` projects, and `dotnet build dimenship/Dimenship.csproj`
  compiles the Godot assembly too, since `Godot.NET.Sdk` comes from nuget.org. Microsoft's own download hosts are blocked there.
  Where no toolchain can be had, verify by reading carefully, and do not claim tests passed if you
  could not run them.
- CI is `.github/workflows/ci.yml` and is **on-demand only** — `workflow_dispatch`, run from the
  Actions tab against a chosen ref. It builds and tests `src/`, `tools/` and `tests/` on .NET 8, one job
  a suite, side by side: the quick tests in the configuration asked for, and the `Medium` tests always in
  Release. **CI's tests may not take longer than two minutes**, so each test step is stopped at two and the
  `Slow` tests are never run there; a job that nears the limit is split, not given longer. It uploads the
  `.trx` results and writes a per-suite table to the run summary, and builds the Godot
  assembly as its own job (`Godot.NET.Sdk/4.7.1` resolves from nuget.org, so a stock runner is
  enough; the job is separate, and behind an input, so an SDK-availability failure is never
  mistaken for a failing suite). Nothing runs on push or on a pull request; a run happens because
  someone asked for one.
- **NUnit is held at 4.5.1 in both test projects, on purpose.** 4.6.0 added an
  `Assert.Throws<T>(Action)` overload beside the existing `TestDelegate` one; both are void-returning
  and take no arguments, so every lambda call site becomes `CS0121` ambiguous and the kernel suite
  stops compiling entirely. The pin carries that reason in a comment beside it. Raise it only once
  NUnit withdraws the overload.
- Every project targets `net8.0`. The GDD says .NET 10; the repository does not, and the specs
  record that discrepancy deliberately. Do not "fix" the target framework without being asked.
- Godot itself is only needed to run the game (`dimenship/project.godot`, main scene
  `res://scenes/StartScreen.tscn`).

## Code conventions

- **Nullable reference types are on everywhere**; `ImplicitUsings` is on in every project but the Godot one.
- Ids are `readonly record struct` wrappers over a `string` or `long`, one per concept, each with a
  `ToString()`. Do not pass bare strings where an id type exists — the whole point is that
  "Factory Alpha" (an `ExecutorId`) and "standard factory" (a `FacilityArchetypeId`) cannot be
  confused.
- Immutable data is `sealed record`; live mutable state is `sealed class` with `required` members.
- **XML doc comments explain *why*, and name the failure they prevent.** This is the house style and
  it is unusually consistent — see `ContentCatalog`, `WorldState`, `UtilizationWindow`,
  `EnergyState`. New public types are expected to carry the same kind of comment: what the thing is,
  what alternative was rejected, and what goes wrong if the rule is broken. Match the register of
  the surrounding file; do not add thin comments that restate the signature.
- **A comment states the rule as it is and the failure it prevents, not the story of how it was found.** The seed, the
  fix round, the task and what the code used to do go in the commit message, and in a dated review when they matter.
  A spec's decision number stays, since it points at a document that explains it. This applies to what a change touches:
  do not sweep old comments, which would change thousands of lines for no behaviour and bury the next year of `git blame`.
- Where something is deliberately absent (a fitting for a bot's sensor socket, a pad's queue of missions, mission systems), say
  so in the doc comment rather than leaving a gap.

## Tests

NUnit 4 (`Microsoft.NET.Test.Sdk` 18.8.1, `NUnit3TestAdapter` 6.2.0), mirroring the source folders.

- Test names read as sentences with underscores between clauses:
  `ARun_LastsTheMachinesTime_AndItsOutputLandsAtTheEnd`, `EveryStorage_IsEitherPlaced_OrOneFacilitysBuffer`,
  `PartialExecution_ProducesWhatItCan_Postpones_ThenResumes`.
- `WorldBuilder` builds a catalog and scenario for kernel tests without the JSON loader — loader
  rules are tested against the loader.
- `Shipped` loads the real content tree once for tests that want the actual vessel, and
  `DefaultVessel` beside it names that vessel's ids as constants. Both are test support: the kernel
  names no content tree (R7), and the two shell sites that name a shipped id (`PowerCard`'s sink,
  the programs mock's library) carry their own strings.
- `ContentTree` / `MemoryContentFileSystem` build a minimal valid tree; a loader test copies it and
  **breaks exactly one thing**, so the failure is about the rule under test.

## Documentation workflow

**A current document lives in `docs/design/`, and its name is lowercase words joined by hyphens**, with no date and no
`Dimenship` in it. Pictures go in `docs/art/`, and `docs/known-issues.md` is the standing list of faults in orders and
rooms. The name carries no version either (`game-design.md`, not `game-design-v0.9.md`), so a new version never breaks
the paths that cite it: its version is a line in its header, and its revision notes record each change. Dated specs,
plans and reviews are records of their day instead, and prose in them that cites a version ("Programming v0.1 §4.1")
means the version of its day and is left as written.

`docs/README.md` is the index: every current document, its status, and which one wins when two disagree. A new
undated document gets a row there. Design work lands in `docs/` before the code does:

- `docs/design/game-design.md` — the foundation GDD, and the tiebreaker on vocabulary.
- `docs/design/world-rules.md` — how the world works: the strata and their clocks, the shift, the craft's pull,
  gravity and matter, and what a sighting in another stratum is worth. It wins on those rules; the GDD and
  `docs/design/story.md` point to it rather than restating them. Written for the story's writer first, with the game's
  side kept to its last sections.
- `docs/design/programming.md` — programs as first-class objects.
- `docs/design/balance.md` — the economy's reasons. The JSON holds the values, and a retune edits both in one commit.
- `docs/design/mission-monitor.md` — the Mission Monitor: a docked, watch-only
  left-to-right rendering of a mission the simulation is already resolving. Its dock is being built
  as the console's Missions panel (`2026-12-13-mission-monitor-dock-design.md`); the wide scenes
  and the real-time motion are not yet.
- `docs/archive/` — documents the game has moved past, kept because dated specs cite them. Each opens with a note
  naming what replaced it. Never design from one.
- `docs/superpowers/specs/` — dated design specs (`YYYY-MM-DD-topic-design.md`), each with a Goal,
  Source material, and the decisions with their reasoning.
- `docs/superpowers/plans/` — dated implementation plans (`YYYY-MM-DD-topic.md`) with a `Status:`
  line (Draft / Built) and a `## Why`.
- `docs/reviews/` — dated reviews of a design with their adjudications, and the measurement and build reports of a change.

**Tickets are GitHub issues** on https://github.com/Gatov/DimenshipGame, this repository's own
remote: "create a ticket" means `gh issue create`, and an existing one is found with
`gh issue list --state all` / `gh issue view N`. There is no ticket folder under `docs/`. An issue's
title is a declarative sentence about the behaviour, and its body runs `## Why`, what exists today,
what should change (or the questions to settle), and `## Done when` (#87 and #93 are the model).

For anything larger than a small fix, read the relevant spec first; the code cites these documents
by filename in its comments, and the specs record decisions the code alone does not explain.

## Git conventions

- Work on `claude/<topic>` branches off `master`; merge via pull request.
- Commit subjects use a conventional prefix (`feat:`, `test:`, `docs:`, `refactor:`) followed by a
  **lowercase declarative sentence describing the behaviour**, not the files touched — e.g.
  `feat: a world can be put down and picked up`,
  `test: the in-memory content tree stops caring about line endings`.
- Commit bodies are prose paragraphs explaining what changed and why, including what was rejected.
  They are long by design in this repository; match that.
- The Godot project normalises line endings to LF (`dimenship/.gitattributes`).
- `.godot/`, `bin/`, `obj/`, `.superpowers/` and IDE folders are ignored.
- Godot `.uid` and `.import` sidecar files are committed alongside their assets — keep them in sync
  when adding or removing an asset or script.
