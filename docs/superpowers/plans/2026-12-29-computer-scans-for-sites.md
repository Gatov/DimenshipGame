# Central Computing Scans for Sites: Implementation Plan

Status: Built, 2026-12-29. The kernel's and ShellModel's `Slow` and `Medium` tests, the random player at the Ship Wreck first, are still to run: the owner
parked them until mid-January. *As built*, at the end, says where it differs.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the player runs a scan on Central Computing, it finds the Ship Wreck, and that location is good for one trip and a limited time.

**Architecture:** the vessel's computer holds the scan under way and the last location found, both saved. `CoreUse` says whether the scan may
work on a tick, and `SiteLocation`, a pure function over the find and the mission ledger, says what a location is still good for. The launch and
every screen ask those two. Two more campaign beats open the scan and the fight.

**Tech Stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1.

**Spec:** `docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md`, approved by the owner on 2026-12-29. The plan argues from the
spec, and an executor reads both. Issue #142.

## Why

Nothing in the campaign leads to a fight, and the computer's Research is a number with nothing behind it.

## Global Constraints

- No `float`, `double` or `decimal` in `Dimenship.Core`, and no Godot there. Micro-cores are whole thousandths.
- Every command validates before it mutates. Saved enums, and `EventCode`, are appended to.
- `(catalog, state)` is sufficient: a save and load at any tick, with a scan half done or standing still, changes nothing.
- The save goes from version 20 to 21 once, and `contentVersion` from `0.8.0` to `0.9.0` once, both in Task 2.
- A scan never makes a room or a simulation wait for micro-cores.
- No screen of the publisher's demo changes. Until the flag `recon` is recorded, Research reads `NOT INSTALLED` in a campaign.
- No screen shows a danger, `99.7` or a precision. Only the time left, and `COORDINATES OBSOLETE`.
- Values, all placeholders: `goodForTicks` 14,400 for the Ship Wreck; a scan is 600 ticks of work; it uses the computer's `research`, 6,000.
- Words are decided in `Dimenship.Core/Presentation` or `Dimenship.ShellModel`, where they have a test. A Godot script draws.
- **No `Slow` or `Medium` tests and no `tools/replay-diff.sh`**: the owner parked them until mid-January. The check after every task is
  `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow&TestCategory!=Medium"`, called *the quick tests* below. Never report the others as passed.
- Godot runs one at a time.
- Comments in the house style: the rule and the failure it prevents. A nested `CLAUDE.md` changes in the task that changes its code.

## Decided here, which the spec left to the builder

- **The scan works on the reading the tick already takes for the computer's draw**, right after that draw is paid and before the expeditions.
- **A location's standing reads the mission ledger.** A mission to the site, not called back, that left on or after the tick of the find has taken
  it. Commands come after a tick's work, so a launch on the very tick of the find has that tick too.
- **`ComputerReading.Free` leaves the scan out.** Every reader of it (a waiting room, `SIMULATE`, the two commands) wants what it could have, and none
  then needs a rule of its own.
- **`KindLock` and `SiteLock` answer a tag and a reason together** (`LaunchLock`), since `AWAITING A REQUEST` is no longer the only tag.
- **The panel's `RESEARCH` row shows only once the scan is open**, or it would change the demo's panel.
- **The event log names the site with its article**, `Central Computing found the Ship Wreck`, as every line of `EventNews` does. A percentage has no space,
  `43%`, as the card's has none.
- **The replay harness gains no command**, since no script or policy flies to the Ship Wreck.

## Review Focus

1. **The coordinates expire, or the other pad takes them, while the launch screen is open with a crew aboard.** The button goes off and the reason
   shows; the crew stays in its bays. (Task 5)
2. **A launch is called back after its location's time has run out.** The location reads obsolete, not good and not used. (Task 3)
3. **A new find arrives while a craft is still away on the old one.** The new location is good, and the old trip's end does not use it up. (Task 3)
4. **SCAN is pressed twice.** The second is refused and the work done is kept. (Task 2)
5. **A computer that is over its capacity**, which one room may always make it. The scan stands still, and nothing reads a negative amount. (Task 2)

## File map

| File | What it is for |
|---|---|
| `src/Dimenship.Core/Content/SiteScan.cs` (new) | `SiteScan` and `ComputerScan`, the two content records |
| `src/Dimenship.Core/Simulation/SimulationEngine.Scan.cs` (new) | the command, the tick's work, the two events |
| `src/Dimenship.Core/Simulation/SiteLocation.cs` (new) | what a location is good for, and the refusal in words |
| `src/Dimenship.ShellModel/Computing/ScanWords.cs` (new) | every word of a scan and a location |
| `src/Dimenship.ShellModel/Launch/LaunchLock.cs` (new) | a lock's tag and reason |
| `CoreUse.cs`, `SimulationEngine.Cores.cs`, `SnapshotBuilder.cs`, `WorldSnapshot.cs` | the scan's share, and the reading |
| `State/Save/*`, `State/VesselState.cs` | the two saved facts |
| `Computing/*`, `Launch/*`, `Missions/EventNews.cs`, `Inspector/InspectorModel.cs` | the shell's models |
| `ComputingSection.cs`, `LaunchHoloscreen.cs` | the two Godot screens |
| `Demo/PublisherDemo.cs`, `Demo/DemoPlaythrough.cs` | the two lessons |

---

### Task 1: The content says what a scan is and which site must be found

**Files:**
- Create: `src/Dimenship.Core/Content/SiteScan.cs`; Test: `tests/Dimenship.Core.Tests/Content/SiteScanTests.cs`
- Modify: `Content/Archetypes.cs` (`StratumDefinition`), `Content/ComputerDefinition.cs`, `Content/StoryLock.cs`, `Content/Json/ContentFiles.cs`,
  `Content/JsonContentSource.cs` (`LinkComputers`, the strata loop, near lines 867 and 1035), `SimulationEngine.Commands.cs` (`RecordStoryFlag`),
  `State/Save/WorldSave.Checks.cs` (`CheckStoryFlags`), `dimenship/content/catalog/{strata,computers}.json`, `dimenship/content/CLAUDE.md`
- Test support: `WorldBuilder.cs`, `ContentTree.WithComputer`, `ComputerCatalogTests.cs`

**Interfaces, produced:**
- `sealed record SiteScan(long GoodForTicks)`; `sealed record ComputerScan(long WorkTicks, string? Unlock = null)`
- `StratumDefinition(..., PatternId? Disguise = null, SiteScan? Scan = null)`; `ComputerDefinition(..., long Research, ComputerScan Scan)`
- `StratumDefinition? ContentCatalog.SiteToFind`, the one site with a `Scan`, or null
- `static string? StoryLock.ClosedBy(ComputerScan scan, bool storyLocks, IReadOnlyCollection<string> flags)`
- `static bool StoryLock.IsWaitedFor(string flag, ContentCatalog catalog)`: some site's or some computer's scan names it
- `WorldBuilder.Computer(..., long scanTicks = 600, string? scanUnlock = null)` and `WorldBuilder.Found(StratumId site, long goodForTicks)`, which gives a site
  already declared its `Scan`

- [ ] **Step 1: Write the failing tests** in `SiteScanTests.cs`, breaking one thing each on a `ContentTree`:

```csharp
TheShippedShipWreck_MustBeFound_AndIsGoodForFourHours()
    // Shipped.Catalog.SiteToFind!.Id is ship_wreck; .Scan is new SiteScan(14_400); the other two sites have none
TheShippedComputer_ScansForTenMinutes_AndWaitsForTheStory()   // Computers[0].Scan == new ComputerScan(600, "recon")
AComputerWithNoScan_IsRefused()        // error at computers[0].scan, "is required"
AScanOfNoLength_IsRefused()            // 0 at computers[0].scan.workTicks, and at strata[0].scan.goodForTicks
ASecondSiteToFind_IsRefused()          // error at strata[1].scan containing "only one site"
AScansFlag_IsOneTheStoryMayRecord()    // RecordStoryFlag("recon") accepted, "nothing" refused, on the shipped campaign
AFlagOfTheScan_LoadsFromASave()        // recorded, saved, loaded: succeeds
AScan_IsClosedOnlyWhereLocksAreOnAndTheFlagIsMissing()        // the three cases of ClosedBy
```

- [ ] **Step 2: Run them** (`dotnet test tests/Dimenship.Core.Tests --filter "Name~Scan"`). Expected: they do not compile.
- [ ] **Step 3: Write the records, the loader and the lock.** JSON: a computer's `"scan": { "workTicks": 600, "unlock": "recon" }`, required, `unlock`
  optional and held to the id pattern by the loader's `Flag`; a site's `"scan": { "goodForTicks": 14400 }`, optional. Both numbers go through
  `Positive`. The second site with a scan is refused: `only one site can be the one a scan finds, and '{first}' is.`
  `RecordStoryFlag` and `CheckStoryFlags` ask `IsWaitedFor` in place of their own searches, and keep their words but for `site` becoming `site or scan`.
- [ ] **Step 4: Author the shipped content** with those values. In each file's `notes`, replace what is no longer true: `strata.json`'s *which nothing
  records yet*, `computers.json`'s *research is a number only*.
- [ ] **Step 5: Run the quick tests.** Expected: all pass, `ComputerCatalogTests` with the scan in its expected records.
- [ ] **Step 6: Commit**, `feat: the content says which site a scan finds and how long the find is good`.

### Task 2: The computer scans with what nobody else needs

**Files:**
- Create: `SimulationEngine.Scan.cs`; Test: `tests/Dimenship.Core.Tests/Simulation/ScanTests.cs`
- Modify: `State/VesselState.cs` (`ComputerInstance`), `CoreUse.cs`, `SimulationEngine.cs` (`Tick`), `SimulationEngine.Cores.cs` (`MayStart`), `Commands.cs`,
  `SimulationEngine.Commands.cs`, `Ids.cs` (`EventCode`), `State/Save/{SaveFile,WorldSave,WorldSave.Capture,WorldSave.Restore,WorldSave.Checks}.cs`,
  `dimenship/content/manifest.json`, `dimenship/demo/checkpoints/*`, `src/Dimenship.Core/CLAUDE.md`, the root `CLAUDE.md` (save version)
- Test: `tests/Dimenship.Core.Tests/State/WorldSaveTests.cs`

**Interfaces:**
- Consumes: Task 1's `Scan`, `SiteToFind`, `StoryLock.ClosedBy(ComputerScan, ...)`, `WorldBuilder.Computer` and `.Found`.
- Produces: `sealed record StartScan : Command`; `EventCode.SiteFound`, appended, its subject the site's id
- `sealed record FoundSite(StratumId Site, long FoundAtTick)`; `ComputerInstance.ScanDone` (`long?`, null while none runs) and `.Found` (`FoundSite?`)
- `sealed record ScanReading(long Done, long WorkTicks, bool Runs)`; `ComputerReading.Scan` (`ScanReading?`, init) and `.Research` (`long`, init: what the scan
  uses now, 0 while it stands still)
- `ComputerReading.InUse` counts `Research`; `ComputerReading.Free` is `Math.Max(0, Capacity - (Facilities + Programs + Simulation))`

- [ ] **Step 1: Write the failing tests** in `ScanTests.cs`, on `CoreVessel`'s kind of world with a scan of 20 ticks and a share of 1,000:

```csharp
AScan_TakesItsWork_ThenTheSiteIsFound()
    // StartScan; Advance(19): Found null, Scan!.Done == 19; Advance(1): ScanDone null, Found == new FoundSite(site, tick), one SiteFound event
AScanStandsStill_WhileItsShareIsNotFree_AndGoesOnByItself()      // Runs false, Done unchanged, Research 0; then finishes
Production_IsTheSame_TickForTick_WithAScanRunning()
    // two engines, ample power, one scanning; for 500 ticks every executor's Status and Wait and every storage's contents are equal
ASimulation_OpensOverAScan_WhichThenStandsStill()
AScan_CountsAsInUse_AndDrawsPower_ButIsFreeToOthers()            // InUse and PowerDraw rise by the share; Free is unchanged
ASecondPress_IsRefused_AndKeepsTheWorkDone()                     // "A scan is already running."
OverItsCapacity_TheScanStandsStill_AndFreeIsZero()
AScan_IsRefused_WithNoComputer_WithNoSiteToFind_AndBeforeTheStoryOpensIt()
    // "This vessel has no computer." / "There is no site to scan for." / "Scanning for sites is closed until the story reaches it."
AScanMayStart_WhileALocationIsHeld_WhichStaysUntilTheNewOne()
SavedAndLoadedHalfDone_AndStandingStill_ItEndsOnTheSameTick()    // the final saves are equal, byte for byte
AScanDoneFurtherThanItNowTakes_Loads_AndEndsOnItsNextTick()
```

  and in `WorldSaveTests.cs`, one refusal each with its path: `vessel.computer.scanDone` below 0; `vessel.computer.found.foundAtTick` below 0 or after the
  save's tick; `vessel.computer.found.site` not in the catalog, or a site with no scan; a version 20 save.
- [ ] **Step 2: Run them.** Expected: they do not compile.
- [ ] **Step 3: Write the reading and the command.** The scan runs when `ScanDone` is not null and the computer's `Research` is at most `Capacity` less
  facilities, programs and simulation. `MayStart` compares with that same difference and never with `Capacity - InUse`. `DrawAt` takes `InUse`, so the draw
  has the scan in it. The refusals are checked in the order of the test above, the running scan last.
- [ ] **Step 4: Write the tick's work**, `AdvanceScan(ComputerReading? computer)`, called after the vessel's standing draws and before
  `AdvanceExpeditions`. With `Scan.Runs` it adds one; at or past `WorkTicks` it sets `Found` to the site and this tick, clears `ScanDone` and emits.
- [ ] **Step 5: Write the save**: `ComputerDto` gains `ScanDone` and `Found { Site, FoundAtTick }`, both optional; `CurrentVersion` is 21; `contentVersion` is
  `0.9.0`. Record the checkpoints again:
  `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`
- [ ] **Step 6: Run the quick tests.** Expected: all pass. The checkpoints differ from the old ones only in the two versions; read `git diff --stat` and one file.
- [ ] **Step 7: Commit**, `feat: the computer scans for a site with the micro-cores nobody else needs`.

### Task 3: A site that must be found takes one trip, while its location is good

**Files:**
- Create: `SiteLocation.cs`; Test: `tests/Dimenship.Core.Tests/Simulation/SiteLocationTests.cs`
- Modify: `SimulationEngine.Expeditions.cs` (`RequireLaunchable`, after the story lock), `SimulationEngine.Scan.cs`, `Ids.cs`, `WorldSnapshot.cs`,
  `SnapshotBuilder.cs`, `src/Dimenship.Core/CLAUDE.md`
- Test support: `ShipWreckTests.cs`, `LockedFightTests.cs`, `RandomPlayer.cs`, `AftermathTests.cs` (`AtTheShipWreck`)

**Interfaces:**
- Consumes: `ComputerInstance.Found`, `FoundSite`, `AdvanceScan`.
- Produces: `enum LocationStanding { Good, Taken, Used, Obsolete }`
- `sealed record LocationReading(StratumId Site, long FoundAtTick, long ExpiresAtTick, LocationStanding Standing)`; `WorldSnapshot.Location` (`LocationReading?`, init)
- `static class SiteLocation`: `LocationReading? Of(WorldState state, ContentCatalog catalog)`;
  `string? Refusal(StratumDefinition site, LocationReading? location)`, null for a site with no `Scan` and for a good location
- `EventCode.LocationObsolete`, appended, its subject the site's id

- [ ] **Step 1: Write the failing tests** in `SiteLocationTests.cs`:

```csharp
ASiteNobodyFound_IsRefused()        // "Ship Wreck has not been found. Scan for it on Central Computing."
ALaunch_TakesTheLocation_FromTheOtherPadToo()   // Taken; "A craft is already on its way to Ship Wreck."
ATripThatIsOver_HasUsedIt_HomeOrLost()          // Used; "The coordinates of Ship Wreck are used. Scan again."
ItIsGood_UntilItsLastTick_AndObsoleteOnTheNext()
    // found at F, good for G: Good at F+G-1, Obsolete at F+G; "The coordinates of Ship Wreck are obsolete. Scan again."
ALaunchCalledBack_GivesItBack()                 // Good again
ALaunchCalledBack_AfterItsTimeRanOut_LeavesItObsolete()
ACraftAlreadyLaunched_FliesItsTrip_ThoughTheTimeRunsOut()       // also one still Preparing at F+G
ANewFind_WhileACraftIsAway_IsGood_AndThatTripsEndDoesNotUseIt()
AnUnusedLocation_IsSaidToBeObsoleteOnce_AndAUsedOneNever()      // LocationObsolete events
ASiteWithNoScan_NeedsNoLocation()               // the Shallow Rift launches with none
AStoryLock_IsToldBeforeAMissingLocation()       // the campaign: "closed until the story reaches it"
```

- [ ] **Step 2: Run them.** Expected: they do not compile.
- [ ] **Step 3: Write `SiteLocation`.** `Of` looks for a mission with `Target` the site, `DepartedAtTick >= FoundAtTick` and a phase other than `Cancelled`:
  under way is `Taken`, over is `Used`. With none it is `Obsolete` from `FoundAtTick + GoodForTicks` on, else `Good`. The launch throws `Refusal`'s
  sentence. `AdvanceScan` emits `LocationObsolete` on exactly that tick if the standing is then `Obsolete`.
- [ ] **Step 4: Give the tests that fly to the Ship Wreck a location** by setting `state.Vessel.Computer!.Found` to the site and the clock's tick before the engine is
  made. The random player's `ShipWreck` vessel plays `Shipped.Catalog` with a scan of 20 ticks, and `SendBots` first presses `StartScan` when the
  site needs a location, none is good and no scan runs. `LockedFightTests.TheFlag_OpensThemAllTogether` gives a location, so that its miner is still refused as one.
- [ ] **Step 5: Run the quick tests.** Expected: all pass. The random player's Medium session is not run; it goes on the list in Task 7.
- [ ] **Step 6: Commit**, `feat: a site that must be found takes one trip and only while its location is good`.

### Task 4: The computer's card and the event log say it in words

**Files:**
- Create: `src/Dimenship.ShellModel/Computing/ScanWords.cs`; Test: `tests/Dimenship.ShellModel.Tests/ScanWordsTests.cs`
- Modify: `Computing/ComputingServices.cs`, `Computing/ComputingReport.cs`, `Inspector/InspectorModel.cs`, `Missions/EventNews.cs`,
  `src/Dimenship.ShellModel/CLAUDE.md`
- Test: `ComputingReportTests.cs`, and the tests of `EventNews` and of the inspector's computer rows

**Interfaces:**
- Consumes: `ComputerReading.Scan`, `.Research`, `.Free`; `WorldSnapshot.Location`; `StoryLock.ClosedBy(ComputerScan, ...)`.
- Produces: `ComputingServices.ResearchOf(WorldSnapshot snapshot, ComputerReading computer, ContentCatalog catalog)`
- `ComputingService` gains `string Progress`, `string Find` and `string FindState` (init, empty by default); no lists, so equal reports stay equal
- `ComputingReport.Research` (`string`, `6.0`) and `.ResearchShown` (`bool`, the scan is open)
- `ScanWords.TimeLeft(long ticks)`, `ScanWords.Site(StratumDefinition site)`, `ScanWords.Drones(SwarmRules swarm)`, `ScanWords.Expires(long ticks)`, `ScanWords.NoCoordinates`

- [ ] **Step 1: Write the failing tests**, on snapshots changed with `with`, as `Computers.With` does. The words, exactly:

| When | Chip | Button | `Progress` |
|---|---|---|---|
| The story keeps it back | `NOT INSTALLED` | `RESEARCH`, off; *Does* is `Nothing to research yet.` | none |
| No scan runs | `READY` | `SCAN FOR SITES`, on | none |
| 258 of 600 done, working | `SCANNING 43%` | off, tip `One scan runs at a time.` | `5:42 LEFT` |
| Standing still, 2.1 free | `WAITING` | off, same tip | `WAITING FOR MICRO-CORES: NEEDS 6, 2.1 FREE. HOLD AN ORDER TO FREE SOME.` |
| The same, a simulation open | `WAITING` | off, same tip | `WAITING FOR MICRO-CORES: NEEDS 6, 2.1 FREE · A SIMULATION USES 8` |

  Once open, *Does* is `Searches the news of a faster stratum for a ship that was lost.` The card's line is `RESEARCH · {chip}`.

  With a location, `Find` is `SHIP WRECK · COMBAT · 2 TO 4 DRONES` and `FindState` is `EXPIRES IN 2:50:00`, `A CRAFT IS ON ITS WAY`, `COORDINATES USED` or
  `COORDINATES OBSOLETE`. A swarm of 3 to 3 reads `3 DRONES`, and of 1 to 1 `1 DRONE`. `TimeLeft` is `H:MM:SS`, `0:00:09` for nine ticks; `5:42` in `Progress` is `TripClock.Text`.

  The event log: `Central Computing found the Ship Wreck`; `The coordinates of the Ship Wreck are obsolete`. Both are news. The inspector's row is
  `RESEARCH` under `SIMULATION`, absent while `ResearchShown` is false. One test looks through every word above for `99.7`, `DANGER` and `PRECIS` and finds none.
- [ ] **Step 2: Run them.** Expected: they do not compile. `Research_IsNotInstalled_UntilItsCommandExists` becomes a test on the campaign's vessel.
- [ ] **Step 3: Write the words and the report.**
- [ ] **Step 4: Run the quick tests.** Expected: all pass.
- [ ] **Step 5: Commit**, `feat: the computer's report says what a scan is doing and what it found`.

### Task 5: The launch screen's model knows a site can close

**Files:**
- Create: `src/Dimenship.ShellModel/Launch/LaunchLock.cs`
- Modify: `Launch/ILaunchSetup.cs`, `Launch/LaunchComposer.cs`, `Launch/SimulationComposer.cs`, `Launch/TripWords.cs`, `src/Dimenship.ShellModel/CLAUDE.md`, and the calls in
  `dimenship/scripts/ui/launch/LaunchHoloscreen.cs` so that it compiles
- Test: `LaunchComposerTests.cs`, `SimulationComposerTests.cs`

**Interfaces:**
- Consumes: `SiteLocation.Refusal`, `WorldSnapshot.Location`, `ScanWords`.
- Produces: `sealed record LaunchLock(string Tag, string Reason)`; `LaunchLock? KindLock(MissionKind)`, `LaunchLock? SiteLock(StratumId)`
- `long? ILaunchSetup.ExpiresIn(StratumId site)`: the ticks a good location has left, else null; null in a simulation
- `TripWords.FightDetail(SwarmRules swarm, string item, long? expiresIn)`; `TripWords.FightLine(string crew, TripEstimate trip, SwarmRules swarm, string item)`

- [ ] **Step 1: Write the failing tests:**

```csharp
ASiteNobodyFound_IsListed_AndCannotBeChosen_AndSaysWhy()
    // KindLock(Combat) == new LaunchLock("NO COORDINATES", "Ship Wreck has not been found. Scan for it on Central Computing.")
ASiteTheStoryHoldsBack_KeepsItsTagAndReason()    // "AWAITING A REQUEST", the lawyer's reason
AFoundSite_CanBeChosen_AndSaysHowLongItIsGood()  // ExpiresIn == ExpiresAtTick - Tick
WhenTheCoordinatesExpire_WithTheScreenOpen_TheCrewStays_AndNothingCanBeSent()
    // choose and fill, Refresh past the expiry: Site and Bays unchanged, Command null, Ready false, SiteLock not null
WhenTheOtherPadTakesIt_TheSameHolds()
WhenANewLocationIsFound_TheScreenCanSendAgain_WithNoPress()
ASimulation_HasNoLocks()
AFight_IsNamedByItsRangeOfDrones_AndNoAmountOfScrap()
    // FightLine: "1 BOT · DANGEROUS · 2 TO 4 DRONES · RECALLED AFTER 10:00 · HAUL WHAT SCRAP IT CAN"
    // FightDetail: "2 TO 4 DRONES\nEXPIRES IN 2:50:00", and with null "2 TO 4 DRONES\nHAULS SCRAP"
```

  The last replaces `AFight_IsSaidToBeDangerous_AndNoNumberOfItsDronesOrScrapIsGiven`. The composer tests at the Ship Wreck get their location from a real
  scan: `StartScan`, then `Advance(600)`.
- [ ] **Step 2: Run them.** Expected: they do not compile.
- [ ] **Step 3: Implement.** A lock is the story's first, then the location's. `Command` is null while the chosen site has a missing location. A site the *story*
  closes keeps today's rule that the kernel's refusal speaks. Correct the class remarks that say a refresh can only open a site.
- [ ] **Step 4: Run the quick tests**, and `dotnet build dimenship/Dimenship.csproj`. Expected: all pass, no warning.
- [ ] **Step 5: Commit**, `feat: the launch screen holds a site with no good coordinates, and says how many drones guard one`.

### Task 6: The two screens show it

**Files:**
- Modify: `dimenship/scripts/ui/panels/inspector/ComputingSection.cs`, `dimenship/scripts/ui/launch/LaunchHoloscreen.cs`, `dimenship/scripts/ui/CLAUDE.md`,
  `dimenship/scripts/ui/launch/CLAUDE.md`

**Interfaces:** consumes `ComputingService.Progress`, `.Find`, `.FindState` and `.Does`; `LaunchLock`; `ILaunchSetup.ExpiresIn`.

- [ ] **Step 1: The panel.** The Research box's press sends `context.Actions.Execute(new StartScan())` and then releases the focus, as the Simulation box does. A box
  shows *Does* from the report on every refresh (today it is set once), and `Progress`, `Find` and `FindState` as three labels under *Needs*, each hidden
  while empty. All of them wrap: the side zone is as wide as its content's minimum.
- [ ] **Step 2: The launch screen.** A locked type and a locked site show their lock's own `Tag` over its `Reason`. The site's two lines and the trip's line take the
  new `TripWords`, rendered on every snapshot so that the time runs down.
- [ ] **Step 3: Build**, then look at it in Sandbox, one Godot at a time (the console exe's path is in the project memory `godot-console-exe-path`). Capture: the
  panel ready, scanning, and with a find; the launch screen with no coordinates, and with good ones. Expected: nothing clipped at 1920x1080, the time running
  down, the launch accepted once, and the site held again after it.
- [ ] **Step 4: Run the quick tests and commit**, `feat: the computer's panel starts a scan and the launch screen shows how long a find is good`.

### Task 7: The campaign leads to the first fight, and the documents say so

**Files:**
- Modify: `Demo/PublisherDemo.cs`, `Demo/DemoPlaythrough.cs`, `src/Dimenship.ShellModel/CLAUDE.md`, and the documents listed in the spec's *Documents that change with the build*
- Test: `PublisherDemoTests.cs`, `DemoPlaythroughTests.cs`

**Interfaces:** consumes `StartScan`, `WorldSnapshot.Location`, `ComputerReading.Scan`, `Beat.RecordsFlag`. Produces the beats `scan` and `ship_wreck`, after `share_field`.

- [ ] **Step 1: Write the failing tests:**

```csharp
TheCampaign_GoesOnToAScan_AndTheShipWreck()
    // the ids after "share_field" are "scan", "ship_wreck"; their RecordsFlag "recon" and "ship_wreck" are ones IsWaitedFor knows
TheDemo_StillEndsAtMarasReply()                  // DemoBeatCount 13; every later beat is over
TheScansSteps_LastOnceTheyHold()                 // after a scan ends, and after its find is used or obsolete, both are still done
FromMarasReply_TheCampaignPlaysToTheShipWreck_AndEnds()
    // starts from the recorded checkpoint of `reply`, campaign: true; the last transition is "ship_wreck -> finished"
```

- [ ] **Step 2: Run them.** Expected: the ids fail.
- [ ] **Step 3: Write the two beats**, `Directive(10, "scan", ...)` and `Directive(11, "ship_wreck", ...)`, with the titles, bodies, steps and hints of the spec's
  Decision 11 word for word, both drawn with `missions/scenes/ship_wreck.svg`. The steps ask:
  - *Central Computing is scanning*: `Computer.Scan` or `Location` is not null. *A ship wreck is found*: `Location` is not null.
  - *Two bots carry a weapon*: two bots on the roster with purpose `combat`, at no factory. *A crew comes home from the ship wreck*: a mission there is `Delivered`.
- [ ] **Step 4: Teach the playthrough**, each move read off the snapshot:
  - `scan`: with no scan and no location, press `StartScan`.
  - `ship_wreck`: with no trip there under way, no scan running and no good location, press `StartScan`; with fewer than two fighters and none on order, assemble
    one by `UseFrame(Hauler)` and `AutoFit(combat)`; while the hold is short of what that bot takes, fly two miners to the Rift as `share_field` does; with
    two fighters, a good location and an idle pad, launch both. A lost crew brings it back here with nothing remembered.
- [ ] **Step 5: Run the quick tests.** Expected: all pass. If the last test above takes more than ten seconds it becomes `Slow`, after passing once by its own name, and the
  final report says so. `TheCampaign_TeachesSpreadOut_AfterMarasReply` is `Slow` and names the old last beat: correct it, and list it as not run.
- [ ] **Step 6: Write the documents** the spec lists, with a note at the fight spec's Decision 16 and the micro-cores spec's Decision 7. Set the statuses of the spec and
  this plan, add *As built* here, and add their rows to `docs/README.md` if it lists dated documents of this kind.
- [ ] **Step 7: Check the demo**: export it, then `build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`. Expected: thirteen `ok`, exit 0. Then one
  `tools/rehearse.sh build/rehearsal/run`. Expected: exit 0, no findings.
- [ ] **Step 8: Open the two tickets** of the spec's *Later*, 2 (a team against its own copy) and 3 (what the drones' AI leads to), in the form of #87 and #93, and note
  on #147 the owner's answer to its first question.
- [ ] **Step 9: Commit**, `feat: the campaign goes on to a scan and the first fight`, and add to the project memory
  `long-tests-parked-until-mid-january`: this change's `Slow` and `Medium` tests of the kernel and of ShellModel, the random player at the Ship Wreck first.

## As built

Everything above. What differs from it:

- **The Lost Ship is the Ship Wreck** (the owner, before Task 1), its id and its story flag `ship_wreck` included.
- **The content is 0.9.0 and the save version 21**, each moved once, and the checkpoints were recorded again then. The last task records them the same.
- **The kernel's four sentences about a location name the site with its article**, `The coordinates of the Ship Wreck are obsolete. Scan again.`, since the new name reads
  wrongly without it.
- **A save with a scan under way on content with no site to find is refused** at `vessel.computer.scanDone`. Its last tick would throw.
- **A launch called back after its location's time has run out leaves the location obsolete with no line in the log.** The panel and the launch screen say it.
- **The progress and the find stand under SCAN FOR SITES**, and not between it and what the scan needs: above it, a press would move the button from under the pointer.
- **A service at work is lit** (`ComputingService.IsLit`), on the card and on the panel, or a scan would be drawn faint like something that cannot be used.
- **What the line beside CANCEL says is chosen in the model** (`LaunchNote`): the chosen site's lock first, then the mission's note, then what the launch would do.
- **The launch screen's two pictures frame the scene's own `ship` place** where it has one. They framed the middle of the drawing, where the wreck is not, and were empty.
- **A bay keeps its bot when the other pad launches.** The latest crew sent only fills bays now: one bot sent from Pad 2 took the second out of a crew set up on Pad 1.
- **The playthrough asks the plan ASSEMBLE shows whether the hold is short**: something a fighter lacks and nobody aboard would make. A rule of its own over the hold's
  metal and rock would have been a second planner.
- **The playthrough needed no larger limit.** From Mara's reply to the crew's return is 1,140 ticks, with one scan and no bot lost. A second test starts it on a vessel whose
  first crew is lost and whose hold is empty (`ACrewLostAtTheShipWreck_IsBuiltAgain_AndSentToTheNextOne`), since the shipped fighters do not lose.
- **The two lessons carry a button to each step's screen**, which every directive gained on master meanwhile. Central Computing became a screen a step can
  name: the button selects and frames its card and opens its panel, by the same path as `GO TO LAUNCH PAD` (`ShellRoot.PointAt`).
- **No row in `docs/README.md`**, which lists no dated document.

**Known limits, left as they are**

- A launch screen shows a site's name tight on the first of its two lines, as it did before.
- **Not run**: every `Slow` and `Medium` test, `TheCampaign_TeachesSpreadOut_AfterMarasReply` among them, which was corrected for the two new beats, and
  `tools/replay-diff.sh`.
