# Bots Are Individuals, Step 1: Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built, 2026-12-25 (`docs/reviews/2026-12-25-bots-are-individuals-build-report.md`)

**Goal:** Every bot is one machine with a name and a program it keeps, a launch names the bots that fly, and the screens that exist today show bots by name.

**Architecture:** `WorldState` gains a roster of bots beside the hangar's stock, kept equal to it by one rule that a save check and random play both hold. A bot's name is worked out from its kind's letter and its serial and is never stored. `LaunchExpedition` names bot ids, and a bay flies its bot's program.

**Tech Stack:** C# on .NET 8, NUnit 4.5.1, the kernel's integer-only rules. Godot 4.7.1 views are compiled, never started.

**Spec:** `docs/superpowers/specs/2026-12-25-bots-are-individuals-design.md`. It decides behaviour; where this plan and the spec disagree, the spec wins.

## Why

The owner wants two miners told apart, each on its own program, as the base for swappable equipment and for a pad's queue of missions (GDD §5.13). Today a bot is a count of an item and a program belongs to a launch.

**This plan is step 1 of the owner's order of work** (2026-12-25): everything in the spec **except the new Robotics screen** (the roster screen of the spec's Decision 5, first bullet). That screen is drawn with the owner as mock-ups and built afterwards, as step 3. Until then a player gives one bot its own program from its bay on the launch screen, and Robotics stays as it is.

## Global Constraints

- Read first, in full: the root `CLAUDE.md`, the spec, `src/Dimenship.Core/CLAUDE.md`, and the nested `CLAUDE.md` of each area before changing code in it.
- No `float`, `double` or `decimal` in `Dimenship.Core`. Declaration and enrolment order are the determinism contract: nothing sorts the roster. Enums that are saved are appended to.
- State stores ids. A bot's name and a program's label are never copied into state or a save.
- Saves become version 16 in Task 2; 15 and older are refused and nothing upgrades them.
- Do **not** build the Robotics roster screen, touch `dimenship/scripts/ui/focus/loadouts/`, add a bot kind, add a `tool` record, or untie a site or a program from the bot item it names.
- Commit per task on the branch your worktree is on, in the repository's style: a conventional prefix, a lowercase sentence about the behaviour, a prose body saying what changed, why, and what was rejected. Do not push and do not open a pull request.
- After every edit: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow&TestCategory!=Medium"`. Before every commit: `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"`. If the Godot SDK does not resolve, test the four `tests/` projects one by one and build `dimenship/Dimenship.csproj` by itself.
- Re-record the demo's checkpoints after any task that changes the save or what a room, a launch or the demo does: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`. Say in the commit whether any checkpoint's tick moved.
- Never run the `Slow` tests, `tools/export-demo.sh`, `tools/rehearse.sh` or Godot. Never tune a number or a time; a time that moves is reported.
- Test sketches give names and assertions. Fit them to the helpers that exist (`WorldBuilder`, `FieldVessel`, `Shipped`, `DefaultVessel`, `Vessel`, `Runs`, `Missions`). Where a sketch cannot be written as described, keep what it proves and say what changed in the commit body.
- If the spec cannot be built as written, or two of its rules contradict each other in a case a test can show, stop that task, write the case down and report it. Do not choose a rule.

## Review Focus

Each line has its test in the task named.

1. **A bot half way along the Hangar Line when the world is saved.** The loaded world enrols it on the same tick and under the same name as the world that was never saved (Task 2).
2. **Two bots reaching the hangar on one tick, and a world seeded with bots already in a hangar.** Each gets its own serial, in declaration order, and a seeded world needs no tick to have its roster (Task 2).
3. **A launch cancelled while preparing.** The same bots are home again, with the names and programs they left with (Task 2).
4. **A program edited, or its deletion or a change of the bot's program tried, while its only bot is away.** The trip under way is untouched, the deletion and the change are each refused and name the bot, and a program given once the bot is home flies on its next trip (Task 3).
5. **A kind no program is for, at a timed site.** An Evidence Bot is named, launched by id, keeps no program, and the mission's crew of programs stays empty (Tasks 3 and 4).

## File map

| File | What changes |
| :--- | :--- |
| `dimenship/content/catalog/items.json` | `letter` on the two bot items |
| `src/Dimenship.Core/Content/Archetypes.cs`, `JsonContentSource.cs` | `ItemDefinition.Letter`, its loader rules |
| `src/Dimenship.Core/Content/BotNames.cs` (new) | A serial to a name |
| `src/Dimenship.Core/State/StateIds.cs`, `Ledgers.cs`, `WorldState.cs` | `BotId`, `Bot`, `BotRoster`, `Mission.Bots`, `NewBotPrograms` |
| `src/Dimenship.Core/State/ScenarioSeeder.cs` | Enrolment at seeding |
| `src/Dimenship.Core/Simulation/SimulationEngine.Bots.cs` (new) | Enrolment, `SetBotProgram` |
| `src/Dimenship.Core/Simulation/SimulationEngine.cs`, `.Expeditions.cs`, `.Programs.cs`, `.Commands.cs`, `Commands.cs` | The tick's enrolment, launch, landing, cancel, the commands |
| `src/Dimenship.Core/Simulation/StorageMath.cs`, `Resolver.cs` | Returned bots, a crew read from its bots |
| `src/Dimenship.Core/Simulation/WorldSnapshot.cs`, `SnapshotBuilder.cs` | `BotState`, `MissionState.Bots`, `NewBotPrograms` |
| `src/Dimenship.Core/State/Save/*` | Version 16 |
| `src/Dimenship.Core/Content/RunNote.cs` | Lines name a bot |
| `src/Dimenship.ShellModel/Launch/LaunchComposer.cs`, `TripSamples.cs` | Bays hold bots |
| `src/Dimenship.ShellModel/Programs/ProgramTargets.cs`, `ProgramScreen.cs` | Who keeps a program, RUN, the copy |
| `src/Dimenship.ShellModel/Missions/*`, `Demo/*` | Names; the lesson's objectives and sentences |
| `dimenship/scripts/ui/launch/LaunchHoloscreen.cs`, `ui/focus/StorageCard.cs`, `ui/focus/programs/*`, `scripts/rehearsal/Autopilot.cs` | The views and the autopilot follow their models |
| `tools/Dimenship.Replay/UnfinishedPlay.cs`, `tests/Dimenship.Core.Tests/Orders/RandomPlayer.cs` | Launch by bot |

---

### Task 1: A bot kind has a letter, and a serial has a name

**Files:**
- Modify: `dimenship/content/catalog/items.json`, `src/Dimenship.Core/Content/Archetypes.cs`, `src/Dimenship.Core/Content/JsonContentSource.cs`, `dimenship/content/CLAUDE.md`
- Create: `src/Dimenship.Core/Content/BotNames.cs`
- Test: `tests/Dimenship.Core.Tests/Content/BotNamesTests.cs` (new), `tests/Dimenship.Core.Tests/Content/BotLetterLoaderTests.cs` (new)

**Interfaces:**
- Produces: `ItemDefinition.Letter` (`char?`, set exactly on a bot); `public static class BotNames { public const int ShortNames = 2160; public static string Of(char letter, long serial); }`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void TheFirstSerials_ReadAsDesignations()
{
    Assert.That(BotNames.Of('M', 1), Is.EqualTo("M4-B3"));
    Assert.That(BotNames.Of('M', 2), Is.EqualTo("M8-T0"));
    Assert.That(BotNames.Of('E', 1), Is.EqualTo("E4-B3"));
}
[Test] public void EverySerialOfAKind_HasItsOwnName()            // serials 1..5000: 5000 distinct names
[Test] public void NoName_UsesTheLettersOAndI()                   // after the kind's own letter
[Test] public void TheFirst2160_AreFiveCharacters_AndTheNext_GainALetter()
{
    Assert.That(BotNames.Of('M', 2160).Length, Is.EqualTo(5));
    Assert.That(BotNames.Of('M', 2161), Is.EqualTo("M4-B3A"));
}
[Test] public void ASerialBelowOne_IsRefused()                    // ArgumentOutOfRangeException
```

Loader tests, each a copy of the minimal tree with one thing broken: `ABot_WithNoLetter_IsRefused`, `ALetter_OnAnItemThatIsNoBot_IsRefused`, `ALetter_ThatIsNotOneCapitalAToZ_IsRefused` (cases `"m"`, `"MM"`, `"1"`, `""`), `TwoBots_WithOneLetter_AreRefused`, and `TheShippedBots_AreMAndE` against `Shipped`.

- [ ] **Step 2: Run them and see them fail** (`BotNames` does not exist).

- [ ] **Step 3: Implement**

`BotNames.Of`, integers only. The alphabet is `ABCDEFGHJKLMNPQRSTUVWXYZ` (24, no `I`, no `O`).

```
k      = ((serial - 1) mod 2160 * 1117 + 733) mod 2160
cycle  = (serial - 1) / 2160
name   = letter, digit (1 + k / 240), '-', alphabet[(k / 10) mod 24], digit (k mod 10)
         and, when cycle > 0, alphabet[(cycle - 1) mod 24] after it
```

1117 shares no factor with 2160, so the first 2,160 serials of a kind get 2,160 different names. A cycle past the 24th repeats a name; say so in the doc comment rather than guard it, since it needs 54,000 bots of one kind.

Loader: `letter` is required on an item whose `bot` is true and refused on any other; one capital `A` to `Z`; unique among bot items (two kinds with one letter would mint two bots with one name). `items.json`: `"letter": "M"` on `extraction_bot`, `"E"` on `evidence_bot`; extend the file's `notes` with the rule.

- [ ] **Step 4: Run the tests and see them pass.**
- [ ] **Step 5: Commit** (`feat: a bot kind has a letter, and a serial reads as a name`).

---

### Task 2: The world keeps a roster of its bots

Behaviour the player sees does not change: a launch still takes a count. The roster is enrolled, moved and saved.

**Files:**
- Modify: `src/Dimenship.Core/State/StateIds.cs`, `Ledgers.cs`, `WorldState.cs`, `ScenarioSeeder.cs`; `src/Dimenship.Core/Simulation/SimulationEngine.cs`, `SimulationEngine.Expeditions.cs`, `StorageMath.cs`, `SimEvent.cs`, `WorldSnapshot.cs`, `SnapshotBuilder.cs`; `src/Dimenship.Core/State/Save/SaveFile.cs`, `WorldSave.cs`, `WorldSave.Capture.cs`, `WorldSave.Restore.cs`, `WorldSave.Checks.cs`; the event log's wording in the shell model
- Create: `src/Dimenship.Core/Simulation/SimulationEngine.Bots.cs`
- Test: `tests/Dimenship.Core.Tests/Simulation/BotRosterTests.cs` (new), `tests/Dimenship.Core.Tests/State/WorldSaveTests.cs`

**Interfaces:**
- Produces:
  - `public readonly record struct BotId(long Value)`, with `ToString()`.
  - `public sealed class Bot { required BotId Id; required ItemId Kind; required long Serial; ProgramId? Program { get; set; } StorageId? Hangar { get; set; } MissionId? Mission { get; set; } }`. Exactly one of `Hangar` and `Mission` is set.
  - `public sealed class BotRoster { List<Bot> Bots; long NextBotId; Dictionary<ItemId, long> NextSerial; Bot Enrol(ItemId kind, StorageId hangar, ProgramId? program); Bot? Find(BotId id); }` as `WorldState.Bots`.
  - `Mission.Bots` (`List<BotId>`, one a bay flown, parallel to `Bays`).
  - `WorldSnapshot.Bots` (`IReadOnlyList<BotState>`), `BotState(BotId Id, ItemId Kind, long Serial, string Name, ProgramId? Program, StorageId? Hangar, MissionId? Mission)`; `MissionState.Bots` (`IReadOnlyList<BotId>`).
  - `EventCode.BotEnrolled`, appended last.
  - `WorldSave.CurrentVersion = 16`.

- [ ] **Step 1: Write the failing tests** (`BotRosterTests`)

```csharp
[Test] public void ABotReachingTheHangar_IsEnrolled_WithASerialAndTheKindsProgram()
[Test] public void HalfABotOnTheLine_IsNotEnrolled_UntilItIsWhole()
[Test] public void TwoBotsReachingTheHangarOnOneTick_GetTwoSerials()
[Test] public void AWorldSeededWithBotsInAHangar_HasItsRoster_BeforeAnyTick()
[Test] public void ALaunch_TakesTheFirstFreeBotsOfTheKind_InRosterOrder_AndTheMissionNamesThem()
[Test] public void ALanding_BringsTheSameBotsHome()
[Test] public void ACancelWhilePreparing_PutsTheSameBotsBack_WithTheirNamesAndPrograms()
[Test] public void AfterEveryTick_TheRostersBotsInAHangar_AreTheWholeBotsOfItsStock()   // a scripted play of builds, launches and landings
[Test] public void AnEvidenceBot_IsEnrolled_KeepingNoProgram()
[Test] public void AnEnrolment_IsAnEvent_NamingTheBot()
```

`WorldSaveTests`: `ASaveWithABotHalfWayAlongTheLine_EnrolsItOnTheSameTick_UnderTheSameName` (save at the half, load, advance both worlds, compare rosters and the bytes of a second save); `ASaveOfVersion15_IsRefused`; drift cases, each breaking one thing in a captured save: a roster bot in a hangar whose stock holds none, a whole bot in a hangar with no roster entry, a bot with both a hangar and a mission, a bot on a mission that does not name it, two bots with one serial of a kind, a bot of a kind that is no bot, a bot whose program is for another kind, a bot of a kind that has programs keeping none.

- [ ] **Step 2: Run them and see them fail.**

- [ ] **Step 3: Implement**

- **Enrolment** (`SimulationEngine.Bots.cs`, `EnrolBots()`): for each storage some facility names as its hangar, in declaration order, and each bot item in catalog order, while `stock / Units.MilliPerUnit` (whole bots, the half on its way not counted) is more than the roster's bots whose `Hangar` is that storage and `Kind` that item, call `BotRoster.Enrol` with `State.LaunchProgramOf(kind)` and emit `BotEnrolled`. Call it in `Tick` straight after the transport loop and before `CommissionFacilities`, and once from `ScenarioSeeder.Seed` (no event at seeding). Add the phase to the tick's one written order and to the kernel's `CLAUDE.md` sentence about it in Task 9.
- **Launch** (`Launch`): after every check has passed and the stock is withdrawn, take the first `bots` roster entries of the required kind in this hangar, in roster order, set `Mission` on each and clear `Hangar`, and add their ids to `mission.Bots` in bay order. A site that requires nothing takes none.
- **Landing and cancel** (`Unload`, `CancelExpedition`): where the manifest's bots are deposited in the hangar, set `Hangar` on each of the mission's bots and clear `Mission`, in the same step, so enrolment never mints a second bot for one that came home.
- **Snapshot:** `Name` is `BotNames.Of(catalog letter, serial)`; build `Bots` in roster order.
- **Save:** `BotDto { Id, Kind, Serial, Program, Hangar, Mission }`, `nextBotId`, `botSerials` (sorted by item id), `MissionDto.Bots`. Checks as the drift tests list, each a `SaveError` at its path, and: `Mission.Bots.Count` equals the bot count the manifest gives.
- The event log tags `BotEnrolled` and words it `{name} JOINED THE HANGAR`.

- [ ] **Step 4: Run the tests and see them pass.** Re-record the demo's checkpoints.
- [ ] **Step 5: Commit** (`feat: the world keeps a roster of its bots, and saves are version 16`).

---

### Task 3: A bot keeps its program

**Files:**
- Modify: `src/Dimenship.Core/Simulation/Commands.cs`, `SimulationEngine.Commands.cs`, `SimulationEngine.Programs.cs`, `SimulationEngine.Bots.cs`, `SimulationEngine.Expeditions.cs`; `src/Dimenship.Core/State/WorldState.cs`; the snapshot and the save for the rename; every caller of the renamed members in `src/`, `tools/`, `tests/` and `dimenship/scripts/`
- Test: `tests/Dimenship.Core.Tests/Simulation/BotProgramKeptTests.cs` (new), `tests/Dimenship.Core.Tests/Simulation/LaunchProgramTests.cs`

**Interfaces:**
- Produces: `public sealed record SetBotProgram(BotId Bot, ProgramId Program) : Command;`
- Renames, everywhere: `SetLaunchProgram` to `SetNewBotProgram`; `WorldState.LaunchPrograms` to `NewBotPrograms`; `LaunchProgramOf` to `NewBotProgramOf`; `WorldSnapshot.LaunchPrograms` to `NewBotPrograms`; the save's `launchPrograms` to `newBotPrograms`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void ANewBot_StartsOnTheProgramSetForNewBotsOfItsKind()
[Test] public void SettingTheNewBotsProgram_ChangesNoBotAlreadyAboard()
[Test] public void ABotInTheHangar_IsGivenAnotherProgram_AtOnce()
[Test] public void ABotThatIsAway_CannotBeGivenAnotherProgram_AndTheRefusalNamesIt()   // "M4-B3 is not in the hangar."; nothing changes
[Test] public void ATripUnderWay_FliesTheProgramItLeftWith_AndAProgramGivenAtHome_FliesOnTheNextTrip()
[Test] public void ALaunchNamingNoPrograms_FliesEachBotsOwnProgram()      // two bots on two programs, the crew's copies in bay order
[Test] public void AProgramABotKeeps_CannotBeDeleted_AndTheRefusalNamesTheBot()   // "'{label}' is kept by {name}."
[Test] public void DeletingTheNewBotsProgram_ClearsThatSetting()
[Test] public void SetBotProgram_IsRefused_ForAnUnknownBot_AProgramForAnotherKind_AndAnUnknownProgram()   // each changes nothing
[Test] public void EditingAProgram_ChangesItForEveryBotThatKeepsIt_FromItsNextLaunch()
```

- [ ] **Step 2: Run them and see them fail.**

- [ ] **Step 3: Implement**

- `SetBotProgram` validates before it writes: the bot exists, the bot is in a hangar (the owner, 2026-12-25: a bot that is away keeps what it left with until it is home), the program exists, `program.For == ProgramFor.OfBot(bot.Kind)`.
- `RequirePrograms`: a launch that names no programs takes each launched bot's `Program`, in bay order, where it took the kind's default. A launch that names them still flies those; Task 4 removes the parameter.
- `DeleteProgram`: refused while any roster bot's `Program` is the id, before the existing checks that would remove a setting.
- A save check: a bot of a kind some program is for keeps one (Task 2 wrote the check; this task makes `SetBotProgram` and deletion unable to break it).

- [ ] **Step 4: Run the tests and see them pass.** Re-record the checkpoints (the save's field name changed).
- [ ] **Step 5: Commit** (`feat: a bot keeps its program, and a launch flies what its bots keep`).

---

### Task 4: A launch names its bots

**Files:**
- Modify: `src/Dimenship.Core/Simulation/Commands.cs`, `SimulationEngine.Commands.cs`, `SimulationEngine.Expeditions.cs`, `Resolver.cs`; `src/Dimenship.ShellModel/Launch/LaunchComposer.cs`, `TripSamples.cs`; `src/Dimenship.ShellModel/Demo/DemoPlaythrough.cs`; `dimenship/scripts/ui/launch/LaunchHoloscreen.cs`; `tools/Dimenship.Replay/UnfinishedPlay.cs`; `tests/Dimenship.Core.Tests/Orders/RandomPlayer.cs`; every test that launches
- Test: `tests/Dimenship.Core.Tests/Simulation/ExpeditionTests.cs`, `tests/Dimenship.ShellModel.Tests/LaunchComposerTests.cs`

**Interfaces:**
- Produces: `public sealed record LaunchExpedition(ExecutorId Dock, StratumId Site, IReadOnlyList<BotId> Bots, IReadOnlyList<int>? Bays = null) : Command`, equal by value over both lists. `FlownBays` is the bays named, or 1 up to `Bots.Count`.
- `LaunchComposer`: `LaunchBay(int Number, bool Open, BotId? Bot, string? Note, ProgramId? Program)`; `HangarBot(BotId Id, string Name, ItemId Kind, ProgramId? Program, bool Aboard)`, one row a bot; `Fill(int bay, BotId bot)`; `Command? ProgramChange(int bay, ProgramId program)`, the `SetBotProgram` the view sends at once.

- [ ] **Step 1: Write the failing tests**

Kernel:

```csharp
[Test] public void ALaunch_FliesTheBotsItNames_EachFromItsBay()
[Test] public void ABotThatIsAway_IsRefused_ByName()                 // "M4-B3 is not in the hangar."
[Test] public void ABotNamedTwice_IsRefused()
[Test] public void ABotOfAnotherKind_IsRefused_ByName()              // "{name} is not what {site} takes."
[Test] public void AnUnknownBot_IsRefused()
[Test] public void ARefusedLaunch_ChangesNothing_AndDrawsNoSeed()    // roster, stock and the Mission stream as they were
[Test] public void AnEvidenceBot_IsLaunchedByName_AndTheCrewOfProgramsIsEmpty()
[Test] public void TheCountAndBayRefusals_ReadAsTheyDid()            // the existing wording, from Bots.Count
```

Composer:

```csharp
[Test] public void ABaysPicker_ListsTheFreeBotsOfTheSitesKind_ByName()
[Test] public void ABay_StartsOnTheBotThatLastFlewItToThisKindOfSite_WhenItIsHome()
[Test] public void ABayWhoseRememberedBotIsAway_StartsOnTheFirstFreeBot_InRosterOrder()
[Test] public void TheFirstTripOfAKind_FillsOneBay_WithTheFirstFreeBot()      // the demo's rift and watch beats need no pick
[Test] public void ChoosingAProgramInABay_IsASetBotProgram_ForThatBaysBot()
[Test] public void TheCommand_NamesTheBotsInTheBays_AndNoPrograms()
[Test] public void ABotAlreadyInAnotherBay_IsNotOfferedTwice()
```

- [ ] **Step 2: Run them and see them fail.**

- [ ] **Step 3: Implement**

- `RequireLaunchable` takes the bots: unknown, named twice, not in this pad's hangar, not of the item the site requires, each refused before the stock check and naming the bot. The count checks read `Bots.Count`. `RequirePrograms` loses its parameter. The manifest is built as today from the count.
- `Resolver.RunOf` gives each `CrewMember` its own bot's kind, read through `mission.Bots`, and no longer the manifest's first bot item for every bay.
- `LaunchComposer`: bays hold bot ids; `Settle` keeps the remembered crew size and fills each bay with its remembered bot when home, else the first free one in roster order; the estimate (`Flown`, `Typical`, `TripSamples`) reads each bay's bot's kind and program. `ChooseProgram` goes; `ProgramChange` replaces it and the bay's `Program` is read off the snapshot's bot.
- `LaunchHoloscreen`: a picker row is a bot's name and kind (`M4-B3 · EXTRACTION BOT`); the program row sends `ProgramChange` through `ShellActions.Execute`. Compile it; do not start Godot.
- `UnfinishedPlay`, `RandomPlayer`, `DemoPlaythrough.Launch`: the first free bots of the site's kind, in roster order.

- [ ] **Step 4: Run the tests and see them pass.** Re-record the checkpoints.
- [ ] **Step 5: Commit** (`feat: a launch names the bots that fly`).

---

### Task 5: A trip speaks of its bots by name

**Files:**
- Modify: `src/Dimenship.Core/Content/RunNote.cs`; `src/Dimenship.ShellModel/Missions/MissionMonitorModel.cs`, `MissionLog.cs`, `MissionReplay.cs`, `TripLog.cs`; `src/Dimenship.ShellModel/Demo/DemoTimelines.cs`; the Missions views that print a bay's label
- Test: the matching test files in `tests/Dimenship.Core.Tests/Content/` and `tests/Dimenship.ShellModel.Tests/`

**Interfaces:**
- Consumes: `MissionState.Bots`, `WorldSnapshot.Bots`.
- Produces: `RunNote`'s line builders take the crew's names, one a bay, in bay order.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void AReportLine_NamesTheBot_WhereItSaidItsBay()        // "M4-B3 FOUND ITS ROCK GONE"
[Test] public void TwoBotsSplittingARock_AreBothNamed()               // "M4-B3 AND M8-T0 SPLIT ..."
[Test] public void ALogEntry_AndAReplaysLane_CarryTheBotsName()
[Test] public void ATripThatNamesNoBots_StillReads()                  // a site that takes none
```

- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.** Names come from the snapshot's bots by id; nothing is cached in a model across snapshots.
- [ ] **Step 4: Run the tests and see them pass.**
- [ ] **Step 5: Commit** (`feat: a trip's report, log and replay name its bots`).

---

### Task 6: The programs view says who keeps a program, and the hangar lists its bots

**Files:**
- Modify: `src/Dimenship.ShellModel/Programs/ProgramTargets.cs`, `ProgramScreen.cs`; `dimenship/scripts/ui/focus/programs/TargetList.cs`, `FacilityEditor.cs`; `dimenship/scripts/ui/focus/StorageCard.cs` and the inspector's storage model
- Test: `tests/Dimenship.ShellModel.Tests/ProgramTargetsTests.cs`, `ProgramScreenTests.cs`, and the storage model's tests

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void ABotProgramsRow_SaysWhoKeepsIt()                       // "NEW BOTS, M4-B3, M8-T0"; a bay under way is not listed
[Test] public void RunOnABotProgram_GivesItToEveryBotOfTheKindAtHome_AndToNewOnes()
[Test] public void ABotThatIsAway_KeepsItsProgram_WhenOneIsGivenToItsKind_AndTheScreenSaysSo()   // "M8-T0 IS AWAY AND KEEPS NEAREST ROCK"
[Test] public void EditingAShippedProgram_MovesEveryBotThatKeptIt_AndNewBots_ToTheCopy()
[Test] public void ABotOnAnotherProgram_IsNotMoved_ByThatEdit()
[Test] public void Delete_IsOff_ForAProgramABotKeeps()
[Test] public void TheHangar_ListsItsBotsByName_InRosterOrder()
```

- [ ] **Step 2: Run them and see them fail.**

- [ ] **Step 3: Implement**

- BOTS rows stay one a kind. `Run()` for a bot program sends `SetNewBotProgram(kind, shown)` and a `SetBotProgram` for every roster bot of the kind that is in a hangar and not already on it; a bot that is away is sent nothing and is named in a line under the button. The button reads `GIVE TO ALL` where it read `LAUNCH DEFAULT`.
- `Adopt`: a copy made by editing or cloning the shown program is given, by the same commands, to every bot at home that kept the original, and to new bots when the original was their program. A bot that is away stays on the original.
- The hangar's card and inspector read `snapshot.Bots` for the bots whose `Hangar` is this storage: a name and a kind a row. Compile the views.

- [ ] **Step 4: Run the tests and see them pass.**
- [ ] **Step 5: Commit** (`feat: the programs view gives a program to a kind's bots, and the hangar lists them by name`).

---

### Task 7: The demo's lesson speaks of the miners

**Files:**
- Modify: `src/Dimenship.ShellModel/Demo/PublisherDemo.cs`, `DemoPlaythrough.cs`, the beats' sentences; `dimenship/scripts/rehearsal/Autopilot.cs`; `dimenship/demo/checkpoints/*`
- Test: `tests/Dimenship.ShellModel.Tests/PublisherDemoTests.cs`, `DemoPlaythroughTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void TheMinersLesson_IsDone_WhenEveryMinerAboardKeepsAProgramThePlayerWrote()
[Test] public void OneMinerStillOnNearestRock_LeavesItOpen()
[Test] public void TheTripObjective_IsDone_WhenTwoBaysFlyThatProgram()
[Test] public void TheDemo_PlaysThrough_WithThePressesItHad()       // DemoPlaythrough's steps for tune_miners and share_field are unchanged
[Test] public void NoSentenceOnTheGlass_SpeaksOfALaunchDefault()
```

- [ ] **Step 2: Run them and see them fail.**

- [ ] **Step 3: Implement**

- `OwnMinerProgram` reads the roster: every Extraction Bot keeps a `user:` program, and it is the one the objective names. If the playthrough has a miner away at the lesson's beat, so that the copy cannot reach it, stop and report it; do not bend the rule. `TripsOn` reads the mission's crew copies as today.
- Reword the three sentences that speak of a launch default or of bays starting on a program ("The Extraction Bot launches with a program of yours", "On Programs, pick Extraction Bot under BOTS and change a block: that makes your copy", "LAUNCH with two bots. The bays start on your program."), in the demo's voice and to what is now true. List the old and the new wording in the build report for the owner.
- `Autopilot`: a bay's picker row now begins with a bot's name. Keep its moves answering their own reason when they fail.

- [ ] **Step 4: Run the tests and see them pass.** Re-record the checkpoints and say whether any tick moved.
- [ ] **Step 5: Commit** (`feat: the demo's lesson asks that the miners keep the player's program`).

---

### Task 8: The witnesses play by bots

**Files:**
- Modify: `tests/Dimenship.Core.Tests/Orders/RandomPlayer.cs`, `RandomPlayTests.cs`; `tools/Dimenship.Replay/UnfinishedPlay.cs`, `Replay.cs`; `tests/Dimenship.Replay.Tests/UnfinishedPlayTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
[Test, Category("Medium")] public void RandomPlay_NeverFindsTheRosterAndAHangarApart()      // five seeds a vessel, checked after every tick
[Test, Category("Medium")] public void RandomPlay_NeverLeavesAMinerWithoutAProgram()
[Test] public void TheUnfinishedVessel_LaunchesTheFirstFreeBots_InRosterOrder()
```

- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.** The random player also gives a random bot a random program of its kind now and then, which must be refused exactly when the bot is away, and tries to delete a kept program, which must be refused.
- [ ] **Step 4: Run the tests and see them pass**, the `Medium` ones in Release.
- [ ] **Step 5: Commit** (`test: random play holds the roster to the hangar, and the tools launch by bot`).

---

### Task 8b: A bot's name is made once, and the player may change it

Added on 2026-12-25 on the owner's word (the spec's Decision 2 as amended). It replaces Task 1's name rule and the name
worked out in the snapshot.

**Files:**
- Take in: `src/Dimenship.Core/Content/BotDesignation.cs` and `tests/Dimenship.Core.Tests/Content/BotDesignationTests.cs`, by `git cherry-pick 1c320d5` (branch `claude/bot-designation`; built and tested apart, two new files, nothing calls it yet). Read its doc comments: they say what the caller owes it.
- Delete: `src/Dimenship.Core/Content/BotNames.cs` and its tests.
- Modify: `dimenship/content/catalog/items.json`, `src/Dimenship.Core/Content/Archetypes.cs`, `JsonContentSource.cs`; `src/Dimenship.Core/State/Ledgers.cs`; `src/Dimenship.Core/Simulation/SimulationEngine.Bots.cs`, `Commands.cs`, `SimulationEngine.Commands.cs`, `SnapshotBuilder.cs`; `src/Dimenship.Core/State/Save/*`; every test and sentence that pins a name of the old rule.

**Interfaces:**
- Produces: `ItemDefinition.Letters` (`string?`, set exactly on a bot: one or two capitals, the frame's then the tool's) where Task 1 made `Letter`; content field `letters`, `"HM"` on `extraction_bot` and `"SE"` on `evidence_bot`, unique among bot items.
- `Bot.Name` (`required string`, set at enrolment, changed only by `RenameBot`). `BotState.Name` reads it.
- `public sealed record RenameBot(BotId Bot, string Name) : Command;`

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void ANewBot_IsNamedFromItsKindsLettersAndARhymingPair()     // first miner HM-K8, second HM-B3; first Evidence Bot SE-K8
[Test] public void ABotsName_IsKeptAcrossASaveAndALoad()
[Test] public void RenameBot_GivesTheBotThePlayersName_Tidied_EvenWhileItIsAway()   // "  Kitty  " is kept as "Kitty"
[Test] public void RenameBot_IsRefused_ForAnEmptyName_ALongOne_AStrangeCharacter_AndAnotherBotsName()   // "kitty" while another is "Kitty"; each changes nothing
[Test] public void ANewBot_PassesOverANameThePlayerGaveAnotherBot()        // a miner renamed "hm-b3": the second miner is HM-Q2
[Test] public void ARenamedBot_IsCalledSo_InARefusalAndInATripsReport()
[Test] public void ASaveWithTwoBotsOfOneName_OrANameTheRulesFault_IsDrift()
```

Loader: Task 1's letter tests reworded for `letters` (`"HM"` and `"H"` accepted; `"hm"`, `"HMX"`, `"H1"`, `""` refused; two bots with one `letters` refused).

- [ ] **Step 2: Run them and see them fail.**

- [ ] **Step 3: Implement**

- Enrolment: `BotDesignation.For(frame, tool, serial, name => some roster bot's name is Same as it)`, the serial being the kind's own count that never goes back.
- `RenameBot` validates before it writes: the bot exists; `BotDesignation.Check` finds nothing (`A bot's name cannot be empty.`, `A bot's name is 16 characters at most.`, `A bot's name takes letters, digits, spaces and hyphens.`); no other bot has it (`'Kitty' is another bot's name.`). It stores `BotDesignation.Tidy(name)`. Giving a bot the name it has is accepted and changes nothing.
- The save gains the name on a bot and stays version 16: no save of this branch has left it. Re-record the checkpoints.
- Every name pinned by a test, a refusal's example or a demo sentence under the old rule (`M4-B3`, `M8-T0`, `E4-B3`) becomes the new one. Nothing on a screen sends `RenameBot` yet: its control is the Robotics screen's.

- [ ] **Step 4: Run the tests and see them pass.**
- [ ] **Step 5: Commit** (`feat: a bot's name is made once, kept, and the player's to change`).

---

### Task 9: Documents and the last check

**Files:**
- Modify: `docs/design/game-design.md` (§5.13's opening line and the glossary's Bot row: what of the first part is built, and that the Robotics roster screen is not); `docs/design/programming.md`; `docs/design/mission-monitor.md` where it says `BOT n`; `docs/publisher-demo-rehearsal-sheet.md`; the nested `CLAUDE.md` of the kernel (the roster, enrolment in the tick's order, `SetBotProgram`, the launch, the save version, and the stale line that `Mission.Group` stays empty), the content, the shell model, the launch screen, the programs view, the demo and the rehearsal; a dated note at the head of `docs/superpowers/specs/2026-12-20-mining-bot-programs-design.md` that its launch default is now what a new bot starts on; this plan's `Status:` to Built; the spec's `Status:`.
- Create: `docs/reviews/2026-12-25-bots-are-individuals-build-report.md`

- [ ] **Step 1:** Write the documents. A `CLAUDE.md` bullet is the invariant and a pointer.
- [ ] **Step 2:** Run `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"` and `dotnet build dimenship/Dimenship.csproj`. Record the final summary lines.
- [ ] **Step 3:** Write the build report: what was built, decision by decision; anything in the spec that could not be built as written; every test deleted or rewritten and why; whether any checkpoint tick moved; the demo's old and new sentences; what was not run (the Slow tests, the export, the rehearsal, Godot, so the changed views are unseen); and that the Robotics roster screen is step 3 and not built.
- [ ] **Step 4: Commit** (`docs: bots are individuals, as built`).
