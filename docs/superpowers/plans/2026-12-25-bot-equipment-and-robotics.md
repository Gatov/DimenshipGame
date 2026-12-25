# Bot Equipment and the Robotics Screen: Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built, 2026-12-25 (`docs/reviews/2026-12-25-bot-equipment-and-robotics-build-report.md`).

**Goal:** A bot is a frame with a fitting in each socket. The player builds bots of their own design, changes one by sending it to a factory, and does both on a real Robotics screen.

**Architecture:** Frames, fittings and purposes become catalog content, a bot's build is a short list on its roster entry, and one pure reading says what a build can do. A new bot and a refit are two new kinds of job, each answered as a worked-out recipe by one function, so booking, need, power and progress work on them unchanged. The Robotics screen is a tested model in `Dimenship.ShellModel` that Godot views draw.

**Tech Stack:** C# on .NET 8, NUnit 4.5.1, the kernel's integer-only rules. Godot 4.7.1 views are compiled, never started.

**Spec:** `docs/superpowers/specs/2026-12-25-bot-equipment-and-robotics-design.md`. It decides behaviour; where this plan and the spec disagree, the spec wins. "Decision N" and "Call N" below are its.

## Why

The owner wants two miners of different build: one large and slow for large rocks, one quick with a small hold (GDD §5.13). Bots already have names and programs of their own. Every bot of a kind is still built alike, so two miners differ only in what they are told.

## What the owner settled

**A refit is held or cancelled only while its bot is in the hangar** (the owner, 2026-12-25, after the first draft of this plan; Decision 9 as amended). Once the factory has loaded the job, both are refused and the refit finishes. So no bot turns back, travels twice for one order, or stands in a factory whose job let go of it, and no refit's run is ever scrapped.

The 13 calls at the spec's end are planned as written.

## Global Constraints

- Read first, in full: the root `CLAUDE.md`, the spec, `src/Dimenship.Core/CLAUDE.md`, and the nested `CLAUDE.md` of each area before changing code in it.
- No `float`, `double` or `decimal` in `Dimenship.Core`. Nothing sorts the roster, sockets, fittings or orders. Saved enums are appended to.
- State stores ids. No cost, hold, speed or label of a build is ever stored.
- A socket is named, never numbered. No code asks what a bot is for by its frame or its item; it asks the tool's purpose.
- Saves become version 17 in Task 3 and stay 17 through this branch; 16 and older are refused and nothing upgrades them.
- Commit per task on a `claude/<topic>` branch, in the repository's style: a conventional prefix, a lowercase sentence about the behaviour, a prose body. Never push or open a pull request unless the owner asks.
- After every edit: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow&TestCategory!=Medium"`. Before every commit: `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"`. If the Godot SDK does not resolve, test the four `tests/` projects one by one and build `dimenship/Dimenship.csproj` by itself.
- Re-record the demo's checkpoints after any task that changes the save, the content, or what a room, a launch or the demo does: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`. Say in the commit whether any checkpoint's tick moved. A tick that moves is reported, never tuned away.
- Never run the `Slow` tests, `tools/export-demo.sh`, `tools/rehearse.sh` or Godot without the owner's word. Every number here is preliminary: test that rules hold, and measure or propose nothing.
- Test sketches give names and assertions. Fit them to the helpers that exist (`WorldBuilder`, `FieldVessel`, `Shipped`, `DefaultVessel`, `Launches`, `Roster`, `Vessel`, `Runs`, `Missions`). Where a sketch cannot be written as described, keep what it proves and say what changed in the commit body.
- If the spec cannot be built as written, or two of its rules contradict each other in a case a test can show, stop that task, write the case down and report it. Do not choose a rule.

## Review Focus

Each line has its test in the task named.

1. **A refit that only takes parts out.** It has no material and no work, and the energy charge divides by the work. It takes one tick at the factory and the bot comes home (Task 8).
2. **A refitted bot and a new one of the same frame, landing in the other order than they were finished.** Each ends with its own name, build and program (Task 8).
3. **A save taken with half a bot on a line, going either way.** The loaded world plays to the same bytes, and neither half is counted as a bot (Task 8).
4. **A design's program deleted while the bot is being built.** The bot starts on the program set for new bots of its purpose (Task 7).
5. **A bot seated on an open launch screen when its refit is ordered.** The bay lets it go, and the screen forms no launch that would be refused (Task 8).

## The planner's choices

**Units.** Volume and mass are milli-kg. Power is in thousandths of what the screen shows. Force is in kg·mm per tick², so acceleration is `force * 1000 / mass` rounded down, in mm per tick², which is what `thrust` is today. The loader caps volume and mass at 1,000,000,000 and force at 1,000,000,000,000, so no sum or product overflows a `long`.

**The numbers that ship.** Costs are in milli-kg; BM is `basic_metals`, TM `technical_materials`.

| Frame | Letter | Volume | Mass | Power | Cost | Work | Energy |
| :--- | :--- | ---: | ---: | ---: | :--- | ---: | ---: |
| `hauler`, Hauler | H | 2,400,000 | 1,400,000 | 0 | 160,000 BM | 700 | 2100 |
| `surveyor`, Surveyor | S | 1,200,000 | 800,000 | 200,000 | 65,000 BM, 15,000 TM | 1500 | 4500 |

| Fitting | Socket | Volume | Mass | Power | Cost | Work | Energy | Also |
| :--- | :--- | ---: | ---: | ---: | :--- | ---: | ---: | :--- |
| `mining_laser_mk1` | tool | 200,000 | 180,000 | −220,000 | 60,000 BM | 400 | 1200 | `mining`, cuts 200,000 |
| `high_res_evidence_camera` | tool | 100,000 | 80,000 | −150,000 | 20,000 TM | 900 | 2700 | `evidence`, cuts 0 |
| `compact_thruster` | thruster | 200,000 | 140,000 | −120,000 | 30,000 BM | 200 | 600 | force 10,000,000, turn 3 |
| `standard_thruster` | thruster | 400,000 | 270,000 | −210,000 | 50,000 BM | 300 | 900 | force 20,000,000, turn 4 |
| `heavy_thruster` | thruster | 800,000 | 500,000 | −340,000 | 110,000 BM | 600 | 1800 | force 44,000,000, turn 5 |
| `power_core_mk1` | power | 200,000 | 150,000 | +600,000 | 30,000 BM | 200 | 600 | |
| `power_core_mk2` | power | 300,000 | 210,000 | +1,100,000 | 40,000 BM, 8,000 TM | 400 | 1200 | |
| `endurance_cell` | power | 250,000 | 320,000 | +800,000 | 50,000 BM | 300 | 900 | |

**Basic sets.** `mining` on the Hauler is laser, standard thruster, core Mk1. That sums to 300,000 BM, work 1600, energy 4800, hold 1,600,000, acceleration 10,000 and power +170,000: the Extraction Bot of today. `mining` on the Surveyor is laser, compact thruster, core Mk1. `evidence` on the Surveyor is the camera alone: 65,000 BM and 35,000 TM, work 2400, energy 7200, the Evidence Bot of today. `evidence` on the Hauler is the camera and core Mk1. Each frame's sockets, in order: `tool`, `thruster`, `power`, `sensor`, `defense`, each of the kind it is named for.

**A job that is no recipe.** `TaskAction` gains `Assemble(BotDesign)` and `Refit(BotId, From, To)`. One pure function, `JobRecipe.Of`, answers a `SchematicDefinition` for any job: the catalog's own for `Produce`, a worked-out one for the other two. Its id is `frame:hauler`; no catalog id can hold a colon, as with `user:`. That id is also a factory's setup, so `Configured`, the changeover and the save work as they do, and building and refitting one frame share a setup.

**A bot called from its hangar.** A refit's call makes one haul more than its material: the frame's whole unit from the hangar. The bot is never an input of the worked-out recipe, because `Bookings` hands out the main hold and the frame is not kept there. `RoomFit`, `KitInRoom`, `StartRun` and `StillNeeded` ask `JobRecipe.Bot(action)` for it instead.

**The roster and the stock while a bot travels.** A bot gets a third place, `Factory`, set in the step its haul is made. A hangar's roster bots then equal the whole units of its **free** stock, which is its stock less what unloaded calls will take, so half a bot leaving and half a bot arriving never add up to one. A bot's haul is never cut, since a refit cannot be held or cancelled once its bot has left (Decision 9).

**Who a landing unit is.** One saved list, `BotRoster.Homebound`, holds what each hangar is owed, in the order it fell due: a finished design, or a bot whose refit is done. When a whole free unit no roster bot accounts for stands in the hangar, the oldest entry for that frame is taken. Units of one frame are alike on a line, so nothing needs to say which is which.

## File map

| File | What changes |
| :--- | :--- |
| `dimenship/content/catalog/items.json`, `fittings.json` (new), `purposes.json` (new), `schematics.json`, `strata.json`, `programs.json`, `manifest.json`; `scenarios/default_vessel.json` | Frames, fittings, purposes; the two bot recipes go; three lines from the hangar |
| `src/Dimenship.Core/Content/BotParts.cs` (new), `BotBuild.cs` (new), `BotReading.cs` (new) | The content records, a build, what a build can do |
| `src/Dimenship.Core/Content/ContentCatalog.cs`, `Archetypes.cs`, `JsonContentSource*.cs`, `Scenario.cs`, `BotAcceptance.cs`, `FieldRun.cs`, `RunNote.cs`, `SiteWork.cs` | Loading, sites and trips by purpose and build |
| `src/Dimenship.Core/Production/JobRecipe.cs` (new) and the task records | The two new jobs and the one answer to what a job takes |
| `src/Dimenship.Core/Programs/ProgramFor.cs`, `ProgramCheck.cs` | A program for a purpose |
| `src/Dimenship.Core/Orders/*`, `Simulation/*`, `State/*`, `State/Save/*` | Orders for a design and a refit, travel, the roster, version 17 |
| `src/Dimenship.Core/Presentation/BotOrder.cs` (new), `RecipeOrder.cs` and the readers of a recipe | Bot orders and their words |
| `src/Dimenship.ShellModel/Robotics/*` (new); `Launch/`, `Programs/`, `Demo/`; `CameraFit.cs` deleted | The screen's model; the screens and the demo follow |
| `dimenship/scripts/ui/focus/robotics/*` (new); `ui/focus/loadouts/*` deleted; `ui/launch/`, `ui/focus/programs/`, `ui/demo/`, `rehearsal/Autopilot.cs` | The views |
| `dimenship/assets/loadouts/`, `dimenship/assets/missions/glyphs/surveyor.svg` (new) | Drawings |
| `tests/Dimenship.Core.Tests/Orders/RandomPlayer.cs`, `MaterialLedger.cs`, `Simulation/Roster.cs`; `tools/Dimenship.Replay/*` | The witnesses and the tool |

---

### Task 1: The two bot items are the Hauler and the Surveyor

A rename and nothing else.

**Files:** every file `git grep -lE 'extraction_bot|evidence_bot|ExtractionBot|EvidenceBot' -- . ':!docs'` lists, and the two icons `assets/icons/item/{extraction_bot,evidence_bot}.svg` with their `.import` files.

- [ ] **Step 1:** Rename the item ids: `extraction_bot` to `hauler`, `evidence_bot` to `surveyor`, and the C# constants to `Hauler` and `Surveyor`. **These are not item ids and stay:** the beat ids `extraction_bot` and `evidence_bot` with their checkpoint file names, the rig `evidence_bot.json` and `MissionArtLibrary.Rig("evidence_bot")`, the two recipe ids (they go in Task 7), and every label and sentence.
- [ ] **Step 2:** Run the quick tests. Expected: all pass with no assertion changed but an id. Re-record the checkpoints; expected: only ids differ.
- [ ] **Step 3: Commit** (`refactor: the two bot items are named for their frames`).

---

### Task 2: Frames, fittings and purposes are content, and one reading says what a build can do

Decisions 1 and 3. Nothing reads them yet but their tests.

**Files:**
- Create: `src/Dimenship.Core/Content/BotParts.cs`, `BotBuild.cs`, `BotReading.cs`; `dimenship/content/catalog/fittings.json`, `purposes.json`
- Modify: `items.json`, `manifest.json`, `Archetypes.cs`, `ContentCatalog.cs`, `JsonContentSource*.cs`; `ContentTree` and `WorldBuilder` in the tests
- Test: `tests/Dimenship.Core.Tests/Content/BotReadingTests.cs`, `BotPartsLoaderTests.cs`, `ShippedBotTests.cs` (all new)

**Interfaces (Produces):**

```csharp
public readonly record struct FittingId(string Value);
public readonly record struct PurposeId(string Value);
public enum SocketKind { Tool, Thruster, Power, Sensor, Defense }
public sealed record SocketDefinition(string Name, SocketKind Kind);
public sealed record FrameDefinition(char Letter, long Volume, long Mass, long Power,
    IReadOnlyList<ItemAmount> Cost, WorkAmount Work, EnergyAmount Energy, IReadOnlyList<SocketDefinition> Sockets);
public sealed record FittingDefinition(FittingId Id, string Label, SocketKind Kind, long Volume, long Mass, long Power,
    IReadOnlyList<ItemAmount> Cost, WorkAmount Work, EnergyAmount Energy, ToolPart? Tool, ThrusterPart? Thruster);
public sealed record ToolPart(PurposeId Purpose, long CutsPerTick);
public sealed record ThrusterPart(long Force, long TurnTicks);
public sealed record PurposeDefinition(PurposeId Id, string Label, char Letter, IReadOnlyList<TargetKindId> Targets,
    IReadOnlyList<BotBuild> BasicSets);                                     // at most one a frame
public sealed record BotBuild(ItemId Frame, IReadOnlyList<SocketFitting> Sockets);  // every socket the frame declares, in its order; equal by value
public sealed record SocketFitting(string Socket, FittingId? Fitting);

public enum BotLack { None, NoTool, ShortOfPower, CannotFly, NoHold }
public sealed record BotReading(long Volume, long Used, long Hold, long Mass, long Acceleration, long TurnTicks,
    long CutsPerTick, long Power, PurposeId? Purpose, bool HasThruster)
{
    public static BotReading Of(ContentCatalog catalog, BotBuild build);
    public BotLack Lack(bool atField);          // in the enum's order; CannotFly and NoHold only at a field
}
public static class BotBuilds
{
    public static BotBuild Empty(ContentCatalog catalog, ItemId frame);
    public static BotBuild With(this BotBuild build, string socket, FittingId? fitting);
    public static string? Fault(ContentCatalog catalog, BotBuild build);   // null when it may be built
}
```

`ItemDefinition.Frame` (`FrameDefinition?`, set exactly on a bot); `ContentCatalog.Fittings`, `Purposes`, `Fitting(id)`, `Purpose(id)`. Use the schematic's own work and energy types if they have other names than here.

- [ ] **Step 1: Write the failing tests**

```csharp
// BotReadingTests
[Test] public void TheHold_IsTheFramesVolume_LessEveryFittings()
[Test] public void Acceleration_IsTheForceOverTheMass_RoundedDown_AndTheLoadIsNotCounted()
[Test] public void Power_IsTheBaselineAndTheCores_LessWhatTheRestDraws()
[Test] public void WhatABotLacks_IsReadInOrder_NoTool_Power_ThenFlightAndHoldAtAFieldAlone()
[Test] public void AThrusterTooWeakToMoveTheMass_CannotFly()
[Test] public void FittingsLargerThanTheFrame_AreAFault_GivingBothNumbers()
    // "A Hauler has 2,400 kg of space, and these fittings take 2,600 kg."
[Test] public void AFittingInASocketOfAnotherKind_IsAFault()       // "Mining Laser Mk1 does not go in a thruster socket."
[Test] public void ABuildWithNoTool_IsNoFault()
// ShippedBotTests: compared with the recipes and the mining record, still in the content until Tasks 3 and 7
[Test] public void TheHaulersMiningSet_CostsAndFliesAsTheExtractionBotDoes()   // 300 kg, 1600, 4800, 1,600,000, 200,000, 10,000, 4
[Test] public void TheSurveyorsCameraAlone_CostsAsTheEvidenceBotDoes_AndHasPowerForIt()
[Test] public void EveryBasicSet_LacksNothing()
[Test] public void ALargeThruster_FliesFasterAndCarriesLess_ThanASmallOne()    // on the Hauler, all else the mining set
```

Loader tests, one thing broken at a time: a bot item with no `frame`, and a `frame` on another item; two frames or two purposes with one letter; a letter that is no capital; a repeated socket name; an unknown socket kind; a tool with no purpose or an unknown one; `tool` on a fitting that is no tool, and the same for `thruster`; a volume, mass, force or turn time below one, or over its cap; a cost naming a bot, an unknown item, or an item with no weight; a basic set naming an unknown frame, two sets for one frame, or a set `BotBuilds.Fault` faults; a purpose with no set; an unknown target kind; fittings in a catalog with no Scrap item.

- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement**, with the tables above as the content. `mining`, `letters` and `targets` stay on the items until Tasks 3 and 4 take them.
- [ ] **Step 4: Run the tests and see them pass.**
- [ ] **Step 5: Commit** (`feat: frames, fittings and purposes are content, and one reading says what a build can do`).

---

### Task 3: A bot has a build, and a mission keeps what its bots carried

Decisions 2 and 7, and version 17. What the player sees does not change.

**Files:**
- Modify: `State/Ledgers.cs`, `WorldState.cs`, `ScenarioSeeder.cs`; `Simulation/SimulationEngine.Bots.cs`, `.Expeditions.cs`, `Resolver.cs`, `WorldSnapshot.cs`, `SnapshotBuilder.cs`; `Content/FieldRun.cs`, `SiteWork.cs`; `State/Save/*`; `items.json` and its loader (`mining` goes); `ShellModel/Launch/LaunchComposer.cs`, `TripSamples.cs`
- Test: `tests/Dimenship.Core.Tests/Simulation/BotBuildTests.cs` (new), `Content/FieldRunTests.cs`, `State/WorldSaveTests.cs`

**Interfaces (Produces):** `Bot.Build` (`required BotBuild`, `Kind` becoming a reading of `Build.Frame`); `Mission.Builds` (`List<BotBuild>`, one a bot, parallel to `Bots`); `CrewMember(BotBuild Build, FacilityProgram Program, int Bay = 0)`; `BotState.Build`; `MissionState.Builds`; `WorldSave.CurrentVersion = 17`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void ABotIsEnrolled_WithEverySocketOfItsFrame_EmptyOnesToo()
[Test] public void ALaunch_CopiesEachBotsBuild_InBayOrder()
[Test] public void ATripUnderWay_AFinishedReport_AndAReplay_AreUnchanged_WhenTheBotsBuildIsChangedAfter()
    // write another build on the roster by hand; Work, Run and Report compare equal before and after
[Test] public void TwoBuildsInOneCrew_FlyAndCarryByTheirOwn()
[Test] public void ABotAlone_FliesAsItDid()        // the shipped seeds ShippedExpeditionTests pins, not one tick moved
```

`WorldSaveTests`: `ASaveOfVersion16_IsRefused`; drift, one thing broken each: a fitting the catalog lost, a fitting in a socket of another kind, a socket the frame lacks, a socket missing, a build over its volume, a mission with fewer builds than bots.

- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.** `FieldRun` takes its carries, cuts, acceleration and turn from `BotReading.Of`, never from the item. `Resolver.RunOf` reads `mission.Builds` and never the roster. Until Task 7 gives designs, an arriving unit takes a basic set by a private stand-in, `WorldState.StandInPurpose` (hauler to mining, surveyor to evidence). It breaks the rule that no code reads a purpose from a frame, so mark it as deleted by Task 7.
- [ ] **Step 4: Run the tests and see them pass.** Re-record the checkpoints.
- [ ] **Step 5: Commit** (`feat: a bot has a build, a mission keeps what its bots carried, and saves are version 17`).

---

### Task 4: A site, a program and a name are for a purpose

Decisions 4 and 5.

**Files:**
- Modify: `Programs/ProgramFor.cs`, `ProgramCheck.cs`; `Content/Archetypes.cs` (`StratumDefinition`), `SiteWork.cs`, the loader; `strata.json`, `programs.json`, `items.json` (`letters`, `targets` go; the labels become `Hauler` and `Surveyor`); `State/WorldState.cs`, `Ledgers.cs`; `SimulationEngine.Expeditions.cs`, `.Bots.cs`, `.Programs.cs`, `Commands.cs`; the snapshot and the save; `ShellModel/Programs/*`, `Launch/LaunchComposer.cs`, `Demo/PublisherDemo.cs`; `Presentation/HangarBots.cs`; the views that no longer compile
- Test: `Simulation/BotPurposeTests.cs` (new), `BotNameTests.cs`, `Content/FieldSiteLoaderTests.cs`, `ProgramLoaderTests.cs`, `ShellModel.Tests/ProgramTargetsTests.cs`, `ProgramScreenTests.cs`

**Interfaces (Produces):** `StratumDefinition.Purpose` (`PurposeId?`, content `"purpose"`, replacing `requires`; `botLimit` stays as how many); `ProgramFor(FacilityType? Facility, PurposeId? Purpose)` with `ProgramFor.OfPurpose`; `SetNewBotProgram(PurposeId Purpose, ProgramId Program)`; `NewBotPrograms` keyed by `PurposeId`; `BotRoster.NextSerial` keyed by the letters (`string`); `BotState.Purpose` (`PurposeId?`); `HangarBots.Free(snapshot, hangar, PurposeId)`; `ProgramTarget.Purpose` where it had a bot item.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void ALaunch_RefusesABotWhoseToolHasAnotherPurpose_ByName()   // "{name} is not what {site} takes."
[Test] public void ALaunch_RefusesABotWithNoTool_ByName()                   // "{name} has no tool."
[Test] public void ACrew_MayMixFrames_AndEachUnitLeavesAndComesHomeAsItsOwn()
[Test] public void ABotWithNoTool_AndOneWithTheCamera_KeepNoProgram()
[Test] public void ANewBotOfAPurpose_StartsOnThatPurposesProgram_WhateverItsFrame()
[Test] public void AName_TakesTheFramesLetterAndTheFirstToolsPurposes_AndTheFramesAloneWithNoTool()  // HM-, SE-, SM-, H-
[Test] public void EachPairOfLetters_CountsItsOwnBots()
[Test] public void AProgramsTargets_AreCheckedAgainstItsPurposes()
[Test] public void TheProgramsView_HasOneRowAPurposeWithPrograms_AndTheEvidenceBotsMission()
[Test] public void GiveToAll_GivesAProgramToEveryBotOfThePurposeAtHome_OfEitherFrame()
```

- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.** The manifest is one unit of each named bot's frame, grouped by frame in the order the bots are named. A purpose's row on the programs view reads the purpose's label. Change any demo sentence that names the old row, so that what a hint names is on the screen; Task 13 rewrites the rest. Give the checks of `bots.serials`, `newBotPrograms` and `bots.bots[i].program` their new keys.
- [ ] **Step 4: Run the tests and see them pass.** Re-record the checkpoints.
- [ ] **Step 5: Commit** (`feat: a site, a program and a bot's name are for a purpose`).

---

### Task 5: A field takes a bot that cannot work, and a timed site refuses it

Decision 6.

**Files:**
- Modify: `Content/FieldRun.cs`, `RunNote.cs`; `SimulationEngine.Expeditions.cs`; `ShellModel/Launch/LaunchComposer.cs`; `dimenship/scripts/ui/launch/LaunchHoloscreen.cs`, `BotPicture.cs`
- Create: `src/Dimenship.Core/Presentation/BotLackText.cs`
- Test: `Content/FieldCrewTests.cs`, `Simulation/ExpeditionTests.cs`, `ShellModel.Tests/LaunchComposerTests.cs`

**Interfaces (Produces):** `RunNoteKind.StayedAboard` (appended) with the `BotLack` on its note; `BotLackText.Of(BotLack, BotReading)`: `NO TOOL`, `SHORT OF POWER`, `NO THRUSTER` (`TOO HEAVY FOR ITS THRUSTER` when it has one), `NO ROOM FOR CARGO`; `HangarBot.Lack` (`string?`) and `HangarBot.Refused` (`bool`).

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void ABotWithNoThruster_StaysInItsBay_AndTheReportSaysWhy()    // "HM-K8 STAYED ABOARD: NO THRUSTER"
[Test] public void ItsPartner_FliesAsItWouldAlone()                          // the same run, but for the bay and the note
[Test] public void ATripWhoseBotsAllStayAboard_IsItsTwoFlights_AndLandsNothing()
[Test] public void ATimedSite_RefusesABotShortOfPower_ByName()               // "SE-K8 is short of power."
[Test] public void ThePicker_ListsABotThatCannotWork_WithItsReason_AndGreysItAtATimedSite()
[Test] public void ABay_IsNotFilledByItself_WithABotTheSiteWouldRefuse()
[Test] public void TheEstimate_ReadsEachBaysOwnBuild()
```

- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.** A timed site draws the Evidence Bot's rig whatever the frame, as now. `BotPicture` chooses its drawing by the build's frame. Compile the views.
- [ ] **Step 4: Run the tests and see them pass.**
- [ ] **Step 5: Commit** (`feat: a field flies a bot that cannot work and says so, and a timed site refuses it`).

---

### Task 6: One function says what any job takes

Prepares Decisions 8 and 9. No order places the new jobs yet, so the game plays as before.

**Files:**
- Create: `src/Dimenship.Core/Production/JobRecipe.cs`; `tests/Dimenship.Core.Tests/Production/JobRecipeTests.cs`
- Modify: the task records; every place that reads `Schematics.Get(task.Produce.Schematic)` or resolves a room's setup id. Find them with `git grep -nE 'Produce\.Schematic|Schematics\.(Get|TryGet)|\.Configured' -- src dimenship/scripts tools`. In the kernel: `Bookings`, `EngineOrderWorld`, `Needs`, `RoomCall`, `RoomFit`, `RoomHelp`, `RoomWaits`, `SnapshotBuilder`, `StorageMath`, `SimulationEngine.{Hauls,Orders,Production,Rooms}`, `WorldSave.*`. In the readers: `RecipeLoss`, `RoomReport`, `WaitText`, `ExecutorCondition`, `OrderList`, `CatalogWords`, `InspectorModel.Facility`, `Labels`, `ExecutorCard`, `RecipeRow`, `RoomControls`.

**Interfaces (Produces):**

```csharp
public sealed record BotDesign(BotBuild Build, ProgramId? Program);
public sealed record Assemble(BotDesign Design) : TaskAction;
public sealed record Refit(BotId Bot, BotBuild From, BotBuild To) : TaskAction;

public static class JobRecipe
{
    public static SchematicDefinition Of(ContentCatalog catalog, TaskAction job);
    public static ItemId? Bot(TaskAction job);                          // the frame a refit takes; null for any other job
    public static SchematicId SetupOf(ItemId frame);                    // "frame:hauler"
    public static ItemId? FrameOf(SchematicId setup);
    public static string Label(ContentCatalog catalog, SchematicId id); // a recipe's label, or the frame's
    public static IReadOnlyList<FittingId> GoingIn(Refit refit);
    public static IReadOnlyList<FittingId> ComingOut(Refit refit);
}
// TaskInstance: IsJob (anything but a Transfer), Job (TaskAction), Runs (int?; 1 for a bot's job); JobState gains Work (TaskAction)
```

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void ARecipesJob_IsTheCatalogsOwnRecipe()
[Test] public void ADesigns_TakesTheFrameAndEveryFitting_SummedByItem()          // work and energy too; output one frame
[Test] public void ARefits_TakesOnlyWhatGoesIn_AndNamesTheBotApartFromItsInputs()
[Test] public void AFittingInBothBuilds_InTheSameSocket_NeitherGoesInNorComesOut()
[Test] public void ARefitThatOnlyTakesOut_HasNoInputs_AndOneUnitOfWork()          // RunCharge divides by the work
[Test] public void ADesignAndARefitOfOneFrame_ShareASetup_AndNoRecipeCanHaveItsId()
[Test] public void EveryReaderOfARoomsRecipe_ReadsAFramesSetup()                  // one case a reader named above; none throws
```

- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.** A reader that holds only a setup id may ask its label and nothing more. One that needs what a job takes reads `JobState.Work`.
- [ ] **Step 4: Run the tests and see them pass.** Then run `tools/replay-diff.sh HEAD`. Expected: every report identical. Checkpoints are not re-recorded.
- [ ] **Step 5: Commit** (`refactor: one function says what any job takes, a bot's included`).

---

### Task 7: A new bot is one order for a design

Decision 8.

**Files:**
- Create: `src/Dimenship.Core/Presentation/BotOrder.cs`; `tests/Dimenship.Core.Tests/Orders/DesignOrderTests.cs`
- Modify: `Orders/OrderPlanner.cs`, its records and `IOrderWorld`; `EngineOrderWorld.cs`; `SimulationEngine.{Orders,Rooms,Production,Bots}.cs`; `State/Ledgers.cs`, `WorldState.cs`, `ScenarioSeeder.cs`; `Content/BotAcceptance.cs`, `Scenario.cs`, the loader; `schematics.json`, `default_vessel.json`; `State/Save/*`; `Presentation/RecipeOrder.cs`; `UnfinishedPlay.cs`, `DemoPlaythrough.cs`; the mock's ASSEMBLE

**Interfaces (Produces):**
- `OrderRequest.Design` (`BotDesign?`). Its goal is one unit of the frame, its destination the hangar.
- `BotRoster.Homebound` (`List<Homebound>`); `Homebound(StorageId Hangar, ItemId Frame, BotDesign? Design, BotId? Bot)`, exactly one of the last two set.
- `BotOrder.New(WorldSnapshot, BotDesign) : OrderRequest`; `BotOrder.UnderWay(WorldSnapshot, ContentCatalog, PurposeId) : bool`; `BotOrder.Progress(WorldSnapshot, OrderId) : AssemblyProgress?`, with the words `RecipeOrder` has.
- Scenario field `bots`: a list of `{ "hangar", "frame", "purpose" }` or `{ "hangar", "frame", "fittings": { socket: fitting } }`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void ADesign_IsMadeInOneFactory_AndItsBotEnrolledWithThatBuildAndProgram()
[Test] public void ItBooksItsMaterial_AsAnyTaskDoes()
[Test] public void ItIsRefused_OverItsVolume_WithAFittingInTheWrongSocket_AndWithTheHangarFull()
[Test] public void ADesignThatCannotWork_IsAccepted()
[Test] public void TwoHaulerDesigns_ChangeNothingOver_AndASurveyorAfterThem_Does()
[Test] public void TwoDesignsOfOneFrame_AreEnrolled_InTheOrderTheyWereFinished()
[Test] public void ADesignWhoseProgramWasDeleted_OrIsForAnotherPurpose_StartsOnTheNewBotsProgram()
[Test] public void ACancelOnceTheUnitIsMade_StillEnrolsTheBotItWasMadeFor()
[Test] public void ACancelledDesign_IsScrappedAsAnyRunIs_AndNamesNoBot()
[Test] public void ABotMadeAndNotYetHome_KeepsItsHangarPlace()
[Test] public void ASaveAtAnyTickOfTheOrder_PlaysOnToTheSameBytes()
[Test] public void TheTwoDesignsTheDemoBuilds_TakeTheMaterialTimeAndPowerTheirRecipesDid()
    // write this first, with the figures read off the recipes before they are deleted
```

Loader: bot stock in a hangar's `initial` is refused; a scenario bot naming neither or both of `purpose` and `fittings`, a purpose with no set for the frame, a build with a fault, or no hangar is refused; a schematic that makes or takes a bot is refused. Save drift: a task whose build has a fault; a homebound entry with neither or both; units of a frame aboard that differ from the free units in hangars, the bots at factories not inside a run, and the designs owed.

- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement**
  - The entry is added where the run's unit is put down in the factory, so it outlives the order. `EnrolArrivals` takes the oldest entry of the frame, and with none it throws, because stock nobody ordered is a bug. `Roster.Put` in the tests names a design.
  - `HangarPlacesLeft` is the hangar's capacity in bots, less every roster bot whose home it is, less designs homebound, less unfinished jobs for a design. A trip and a factory both keep a place this way.
  - `BotAcceptance`: a hangar and every factory's buffer accept every frame.
  - `RecipeOrder.For` answers null for a bot. `UnfinishedPlay`, `DemoPlaythrough` and the mock's two presets order a basic set through `BotOrder.New`. This is the mock's last change.
  - Delete the two recipes, their unlocks, their loader special cases and `StandInPurpose`.
- [ ] **Step 4: Run the tests and see them pass.** Re-record the checkpoints.
- [ ] **Step 5: Commit** (`feat: a new bot is one order for a design`).

---

### Task 8: A refit is one order, and the bot travels

Decision 9, but for hold and cancel, which are Task 9's.

**Files:**
- Create: `tests/Dimenship.Core.Tests/Orders/RefitTests.cs`
- Modify: `default_vessel.json` (three lines); `Orders/*`; `EngineOrderWorld.cs`, `RoomCall.cs`, `RoomFit.cs`, `CallTally`, `StorageMath.cs`; `SimulationEngine.{Hauls,Orders,Rooms,Production,Bots,Expeditions}.cs`; `Presentation/BotOrder.cs`, `HangarBots.cs`; `ShellModel/Launch/LaunchComposer.cs`; `State/Save/*`; `tests/.../Simulation/Roster.cs`

**Interfaces (Produces):** `OrderRequest.Refit` (`BotRefit(BotId Bot, BotBuild To)`); `Bot.Factory` (`ExecutorId?`; exactly one of `Hangar`, `Mission`, `Factory`); `BotState.Factory` and `BotState.RefitOrder` (`OrderId?`), read off the unfinished orders and never stored; `BotOrder.Refit(WorldSnapshot, BotId, BotBuild) : OrderRequest`.

Lines, each beside its opposite and `hangar_link` like it: `hangar_factory_a` (6 ticks, built), `hangar_factory_b` (5) and `hangar_factory_c` (4), both unbuilt with their factories. Three more at 100 keep the built-out vessel under its 10,000 of energy; a test holds that sum.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void ARefitOfTwoChanges_IsOneJob_AndTheBotComesHomeWithBoth()
[Test] public void ItTakesTheMaterialOfWhatGoesIn_AndWhatComesOutLeavesAsScrap_ByItsMaterialsWeight()
[Test] public void ARefitThatOnlyTakesAPartOut_TakesOneTick_AndComesHome()
[Test] public void FromTheOrder_TheBotCannotBeLaunched_AndItsProgramCanStillBeChanged()   // "HM-K8 is waiting for its refit."
[Test] public void FromTheLoad_ItIsInNoHangar_KeepsItsPlace_AndIsRefusedAsABotOnATripIs()
[Test] public void ItIsRefused_AwayFromTheHangar_WithARefitOrdered_WithNothingToChange_OverItsVolume_AndWithNoLineBothWays()
    // "{name} is not in the hangar." / "{name} already has a refit ordered." / "{name} is already built so." /
    // the volume fault / "No factory can be reached from the hangar and send a bot back."
[Test] public void ARefitNamingAnotherFrame_IsRefused()                                   // "A bot's frame cannot be changed."
[Test] public void ARefitAndANewBotOfOneFrame_ShareTheSetup()
[Test] public void ARefittedBotAndANewOne_LandingInTheOtherOrder_KeepTheirOwnNamesAndBuilds()
[Test] public void ABotWhoseToolChangedPurpose_TakesThatPurposesProgram_AndOneWhoseDidNot_KeepsItsOwn()
[Test] public void ARefit_NeverRenamesABot()
[Test] public void HalfABotLeaving_AndHalfABotArriving_AreNotOne()
[Test] public void WithTheHangarFull_ABotAtTheFactoryStillHasItsPlace_AndANewBotIsRefused()
[Test] public void ASaveAtEveryTickOfARefit_PlaysOnToTheSameBytes()
[Test] public void ATripFlownBeforeTheRefit_ReadsTheSameAfterIt()
[Test] public void ABayHoldingABotWhoseRefitIsOrdered_LetsItGo()                          // LaunchComposerTests
```

Save drift: a bot at a factory with no refit under way and not homebound; a refit naming no bot, a bot with two, or a `From` that is not the bot's build; a factory the vessel lacks.

- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement**
  - The planner takes a factory with a built line each way, the one that would finish first, as it does for a recipe.
  - The call sets `Bot.Factory` and clears `Bot.Hangar` in the step it makes the haul. The bot of a refit not yet loaded always stands in the hangar, since the order set it aside there, so a factory never waits for one to come home and no new wait is needed. Throw if it is not there: that is a bug.
  - The start withdraws the frame's unit beside the inputs. The finish, in one step: puts the unit down, writes `Bot.Build = To`, settles the program (Decision 9), adds the removed fittings' material weight to `PendingScrap` by `WeightOf`, and adds the bot to `Homebound`.
  - A refit's order is done when its unit has landed in the hangar, by the rule a new bot's order has.
  - `EnrolArrivals`, `Roster.Fault` and the save's check compare the roster with a hangar's **free** whole units.
  - Do not add a bot at a factory to `ReturningVolume`. Its own haul home would then be refused the room held for it in a full hangar; `HangarPlacesLeft` already keeps the place.
- [ ] **Step 4: Run the tests and see them pass.** Re-record the checkpoints. The new line draws power from the start, so say plainly whether a tick moved.
- [ ] **Step 5: Commit** (`feat: a refit is one order, and the bot goes to the factory for it`).

---

### Task 9: A refit is held or cancelled only while its bot is in the hangar

The rest of Decision 9.

**Files:**
- Modify: `SimulationEngine.Orders.cs`, `WorldSnapshot.cs`, `SnapshotBuilder.cs`; `Presentation/OrderList.cs`, `CancelCost.cs`; `dimenship/scripts/ui/panels/OrderCards.cs`; `State/Save/WorldSave.Checks.cs`
- Test: `tests/Dimenship.Core.Tests/Orders/RefitTests.cs`, `Presentation/OrderProjectionsTests.cs`, `State/WorldSaveTests.cs`

**Interfaces (Produces):** `OrderReading.BotAway` (`BotId?`): the bot of an unfinished refit that has left the hangar, null for every other order. `OrderRow.Locked` (`string?`): why HOLD and CANCEL are off, or null.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void ACancelBeforeTheLoad_FreesTheBotAtOnce_AndCostsNothing()          // it launches on the same tick
[Test] public void AHeldRefit_KeepsItsBotSetAside_BooksNoMaterial_AndIsNotLoaded()
[Test] public void AHeldRefit_IsLoaded_OnceReleased_AndCanBeCancelledInstead()
[Test] public void OnceTheBotHasLeft_HoldAndCancelAreRefused_ByItsName_AndChangeNothing()
    // "HM-K8 has left for its refit, which can no longer be held." / "... cancelled."
    // tried on every tick from the load until the bot is home: on the way out, in the run, on the way back
[Test] public void ARefitWithNoPowerForItsRun_WaitsAtTheFactory_AndFinishesWhenThereIsSome()
[Test] public void ANewBotsOrder_IsHeldAndCancelledAsBefore()
[Test] public void TheOrdersRow_SaysWhyHoldAndCancelAreOff_WhileTheBotIsAway()
[Test] public void ASaveHoldingARefitWhoseBotHasLeft_IsDrift()
```

- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.** One check, asked by `HoldOrder` and `CancelOrder` before either changes anything: the order's refit names a bot whose `Factory` is set. The snapshot reads the same check, and the row reads the snapshot. Compile `OrderCards`. `CutCalls`, `CutHauls`, `LetGoOfBatches` and `ScrapRun` stay as they are: none is ever reached with a refit's bot away.
- [ ] **Step 4: Run the tests and see them pass.**
- [ ] **Step 5: Commit** (`feat: a refit can be held or cancelled until its bot leaves the hangar`).

---

### Task 10: The witnesses and the replay tool play by designs

**Files:** `tests/Dimenship.Core.Tests/Orders/RandomPlayer.cs`, `RandomPlayTests.cs`, `MaterialLedger.cs`, `Simulation/Roster.cs`; `tools/Dimenship.Replay/ReplayScript.cs`, `Replay.cs`, `UnfinishedPlay.cs`, the scripts that order a bot; `tests/Dimenship.Replay.Tests/*`

- [ ] **Step 1: Write the failing tests**

```csharp
[Test, Category("Medium")] public void RandomPlay_OrdersDesignsAndRefits_AndTheRosterStockAndLinesAgreeEveryTick()
[Test, Category("Medium")] public void RandomPlay_NeverMakesMaterial_OrLosesABot()
[Test, Category("Medium")] public void RandomPlay_TriesToHoldAndCancelRefits_AtEveryStage()   // refused exactly when the bot has left; BotMoves counts each stage above zero
[Test] public void AScript_OrdersABotByFrameAndPurpose()                             // {"bot": {"frame": "hauler", "purpose": "mining"}}
[Test] public void AScript_NamingAFrameWithNoSetForThePurpose_IsRefusedAtItsPath()
```

- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.** The witnesses do their own sums: the ledger adds up frame and fitting costs from the content itself and never calls `JobRecipe`; the player judges a refit's refusal by the trips, the orders and the content, never by the roster's own fields. It draws from `_botRandom`, so a seed keeps the orders it had.
- [ ] **Step 4: Run the tests and see them pass**, the `Medium` ones in Release.
- [ ] **Step 5: Commit** (`test: random play orders designs and refits, and the tools order a bot by purpose`).

---

### Task 11: The Robotics screen's model

Decision 10, all but the drawing.

**Files:**
- Create: `src/Dimenship.ShellModel/Robotics/RoboticsScreen.cs`, `RoboticsRows.cs`, `SocketBoxes.cs`, `BotRecord.cs`; `tests/Dimenship.ShellModel.Tests/RoboticsScreenTests.cs`, `BotRecordTests.cs`

**Interfaces (Produces):**

```csharp
public sealed class RoboticsScreen : IParked       // the world's lifetime, so the draft and the plans are the session's
{
    public RoboticsScreen(ContentCatalog catalog, Func<Command, CommandResult> execute, Func<OrderRequest, OrderPlan> plan);
    public void See(WorldSnapshot snapshot);
    public IReadOnlyList<RosterRow> Roster { get; }         // bots in roster order, then bots on order, then the draft
    public string HangarCount { get; }                      // "3 OF 6"
    public BotCard? Card { get; }                           // head, program, record, boxes, readings, strip
    public void Pick(BotId bot);  public void PickDraft();  public void PickSocket(string? socket);
    public IReadOnlyList<FittingChoice> Choices { get; }    // for the socket picked, with the readings now and with each
    public bool Take(FittingId? fitting);                   // changes the draft or the planned refit, never the world
    public IReadOnlyList<PurposeDefinition> AutoFits { get; }  public bool AutoFit(PurposeId purpose);
    public void NewBot();  public void UseFrame(ItemId frame);  public void CopyOf(BotId bot);  public void Discard();
    public void ClearPlan();
    public bool Press();                                    // arms, then places the order; true when it was placed
    public bool Rename(string name);  public bool GiveProgram(ProgramId program);  public CommandRefused? Refused { get; }
    public BotDesign? Draft { get; }  public IReadOnlyList<string> Dropped { get; }
}
```

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void TheRoster_ListsBotsThenThoseOnOrderThenTheDraft_AndSaysWhereEachIs()
    // IN HANGAR, AWAY · PAD 1, WAITING FOR REFIT, AT FACTORY, NEW · BEING BUILT
[Test] public void ABox_ReadsItsFitting_EMPTY_OrNOTHING_TO_FIT_YET_AndIsMarkedWhenItDiffers()  // PLANNED on a bot, CHANGED on a draft
[Test] public void TheChoices_ShowTheReadingsNowAndWith_AndHighlightingChangesNothing()
[Test] public void AFittingThatWouldNotFit_IsListedWithItsRefusal_AndCannotBeTaken()
[Test] public void AutoFit_OnAnEmptyHauler_GivesTheMiningSet_AndOffersOnlyPurposesWithASetForTheFrame()
[Test] public void AutoFit_OnABot_PlansOnlyTheSwapsItNeeds()
[Test] public void APlannedRefit_SaysItsChanges_ItsMaterial_WhatIsShort_AndThatPartsLeaveAsScrap()
[Test] public void SendToFactory_AsksASecondPress_AndPlacesOneRefitOrder()
[Test] public void ABotWhoseRefitIsOrdered_ShowsThatOrder_HeldOrCancelledThere_UntilItLeaves()
[Test] public void ABotThatIsAway_CannotBePlannedFor_AndTheStripSaysWhereItIs()
[Test] public void APlanForABotThatLeaves_IsKept_AndOfferedAgainWhenItIsHome()
[Test] public void ACopy_StartsOnTheBotsFrameFittingsAndProgram_WhereverTheBotIs()
[Test] public void ACopyMovedToTheOtherFrame_KeepsWhatHasASocketThere_AndNamesWhatItDropped()
[Test] public void ADraftThatCannotWork_ShowsItsReason_AndCanStillBeOrdered()
[Test] public void WithTheHangarFull_AssembleReadsSo_AndIsOff()
[Test] public void OneDraftIsKept_AndANewWorldHasNone()
[Test] public void Rename_AndProgramChange_ShowTheKernelsRefusal()
[Test] public void TheRecord_CountsATripsOwnShare_FromTheMissionsKept()     // two bots on one trip: each its own kilograms
```

- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.** Reuse `ConfirmGate`, `QueuingHold` and `RecipeSupply`. HANGAR FULL and every refusal are read off the plan or the command's answer, never worked out. A change to the draft or the plan disarms the gate. `BotRecord` reads each kept run's own bot and withholds a trip whose run the snapshot withholds.
- [ ] **Step 4: Run the tests and see them pass.**
- [ ] **Step 5: Commit** (`feat: the robotics screen has a model`).

---

### Task 12: The Robotics screen is drawn, and the mock goes

**Files:**
- Create: `dimenship/scripts/ui/focus/robotics/` (`RoboticsFocus`, `RosterList`, `BotCardView`, `BotStage`, `SocketSidePanel`, `ReadingsStrip`) with a `CLAUDE.md`; `assets/loadouts/fittings/{compact,standard,heavy}_thruster.svg`; `assets/missions/glyphs/surveyor.svg`
- Modify: `assets/loadouts/frames/{hauler,surveyor}_frame.{svg,json}`; `ShellRoot.cs`; `ui/launch/LineArtThumb.cs`, `BotPicture.cs`
- Delete: `dimenship/scripts/ui/focus/loadouts/`, and the pictures of fittings that do not ship
- Test: `tests/Dimenship.ShellModel.Tests/BotArtTests.cs` (new)

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void EveryFramesSidecar_PlacesEverySocketItsFrameDeclares_AndNoOther()   // FrameArtSerializer.Check over the catalog
[Test] public void EveryFittingThatShips_HasItsPicture_AndEveryFrameItsGlyph()
[Test] public void TheNewDrawings_AreWellFormed()                                      // SvgSource.IsWellFormed
[Test] public void TheBoxes_AreClearOfEachOther_AtTheSmallestWindow()                  // StageGeometry.Problems, both frames
```

- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.** The panel id and the rail's place stay; the label that calls it a concept preview goes. The side zone is lent as the mock lends it (`SideLent`, `SideReclaimed`). Take `FittingBox`, `PickerRow`, `LeaderLayer`, `LineArtThumb` and `ProjectionGlow` from where they live, and move what the mock alone held and this screen needs (the stage, the cost box, `StatFormat`) before deleting the folder. The Hauler loses its cargo connector, and both frames gain one for the thruster. Text goes on the views from the model only. Commit `.uid` and `.import` files with their assets.
- [ ] **Step 4:** Run the tests and `dotnet build dimenship/Dimenship.csproj`. Expected: pass, no warnings. `git grep -n "Loadout" -- dimenship/scripts src` finds nothing but asset paths. **Ask the owner before starting Godot to look at the screen**, and say in the commit whether anyone has seen it.
- [ ] **Step 5: Commit** (`feat: robotics shows every bot, builds a new one and plans a refit`).

---

### Task 13: The demo builds its bots on the Robotics screen

Decision 12.

**Files:** `ShellModel/Demo/{PublisherDemo,Beat,DemoDirector,DemoPlaythrough}.cs`, `Demo/Rehearsal/RehearsalReport.cs`; delete `CameraFit.cs` and its tests; `dimenship/scripts/ui/ShellContext.cs`, `ui/demo/{DemoHost,DemoOverlay,DemoPorts,PresenterKit}.cs`, `rehearsal/Autopilot.cs`; `dimenship/demo/checkpoints/*`; `tests/Dimenship.ShellModel.Tests/{PublisherDemoTests,DemoPlaythroughTests,RehearsalTests}.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void TheFirstMiner_IsBuiltBy_NewBot_Hauler_AutoFitMining_Assemble()
[Test] public void TheCameraObjective_ReadsTheDraft_ThenTheOrder_ThenTheBot()        // it never goes back to undone after ASSEMBLE
[Test] public void ASurveyorWithNoCamera_CanBeAssembled_AndTheObjectiveStaysOpen()
[Test] public void TheSecondMiner_IsACopyOfTheFirst()
[Test] public void TheObjectives_CountBotsByPurpose_WhateverTheirFrame()
[Test] public void TheDemo_PlaysThrough_WithNoCheckpointsTickMoved()                 // against the ticks on master
[Test] public void EveryHint_NamesOnlyWhatTheScreensShow()
```

- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.** `DemoPlaythrough` drives a `RoboticsScreen`, as it drives the launch and programs screens, and stops by name when a press is not taken. The autopilot makes the same presses. If a checkpoint's tick moves, leave the number alone, mark the test with what moved and why, and report it.
- [ ] **Step 4: Run the tests and see them pass.** Re-record the checkpoints.
- [ ] **Step 5: Commit** (`feat: the demo builds its bots from frames and fittings`).

---

### Task 14: Documents and the last check

**Files:** `docs/design/game-design.md` (§5.13, §5.10's note on Scrap, §10's row on robots, the glossary), `programming.md`, `balance.md` (the reasons for the new numbers); `docs/publisher-demo-rehearsal-sheet.md`; `docs/README.md`; the root `CLAUDE.md` (the layout, the notes table, the save version, "deliberately absent"); the nested `CLAUDE.md` of the kernel, content, shell model, `ui`, `ui/focus`, launch, programs, demo and rehearsal; a note at the head of the two August drafts (`2026-08-20-recycling-refit-and-construction-design.md`, `2026-08-21-bot-composition-design.md`); the `Status:` of this plan and its spec. Create `docs/reviews/2026-12-25-bot-equipment-and-robotics-build-report.md`.

- [ ] **Step 1:** Write the documents. A `CLAUDE.md` bullet is the invariant and a pointer. The kernel's *Designed but not built* section keeps only what is still not built.
- [ ] **Step 2:** Run `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"` and `dotnet build dimenship/Dimenship.csproj`. Record the final summary lines.
- [ ] **Step 3:** Write the build report: each decision and each of the spec's nine checks with the test that holds it; anything not built as written; tests deleted or rewritten and why; every checkpoint tick that moved; the demo's old and new sentences; and what was not run (the `Slow` tests, the export, the rehearsal, Godot), so what nobody has seen.
- [ ] **Step 4: Commit** (`docs: bot equipment and the robotics screen, as built`).
