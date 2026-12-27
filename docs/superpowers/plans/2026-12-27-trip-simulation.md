# The Trip Simulation: Implementation Plan

Status: Built, 2026-12-27 (see *As built*, at the end)
Spec: `docs/superpowers/specs/2026-12-27-trip-simulation-and-analysis-design.md` (approved by the owner, 2026-12-27),
Decisions 1 to 12. The plan argues from it, and an executor reads both. Issue #134. Steps 2 and 3 of the spec (#135,
#136) have plans of their own later.

> **For agentic workers:** REQUIRED SUB-SKILL: use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** from Central Computing or a past field trip, the player sets a crew of virtual copies up on a launch screen
marked as a simulation, and the trip they would fly on that trip's field plays as a replay beside the trip as flown.

**Architecture:** the shell's models ask the kernel's own `FieldRun.Of` to fly copies of roster bots on the seed a
delivered mission keeps, and wrap the answer as a `MissionState` the kernel never sees, which the existing
`MissionReplay` plays. `LaunchHoloscreen` reads its model through an interface that the launch's composer and a new
simulation composer both implement. No command, state, snapshot or save changes.

**Tech stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1.

## Why

A player learns what a crew or a program does only by flying it, and two trips never meet the same rocks. The spec's
first step lets them ask "what would have happened" on rocks they have seen, and turns on the `SIMULATE` button the
Central Computing card already carries.

## Global constraints

- **No file under `src/Dimenship.Core` changes.** The save stays version 17 and `contentVersion` stays as it is, so the
  demo's thirteen checkpoints are not recorded again.
- **Nothing here calls `SimulationEngine.Execute` or reads `WorldState`**, except the one `SetBotProgram` a GIVE button
  sends through `ShellActions.Execute`.
- A decision is the shell model's and has a test; Godot code draws what it is handed.
- No colour, size or face is named outside `ShellPalette` and `ShellTheme`.
- New public types carry the house's doc comments: what the thing is, what was rejected, what goes wrong otherwise.
- **Every word a simulation shows is a constant of `SimulationWords`** (Task 2), so the owner's choice of variant in
  Task 0 is an edit to one file. The defaults below stand until then.
- One Godot process at a time on this machine, in the background.
- Quick tests after every task: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow&TestCategory!=Medium"`.

## The words, as Task 0 left them

The owner chose variant B, banner and chips, on 2026-12-27, and asked for another word than "copy" on the chip. The
chip reads `VIRTUAL`, which is the building session's call between the owner's two (`SIM`, `VIRTUAL`) and waits for
their eye. "Copy" stays in type names (`CopyCrew`, `SimulationWords.Copy`) and in the band's sentence. The rows under
the line were added while building, for the launch screen's words a simulation must not say.

| Constant | Text |
| :--- | :--- |
| `Title(site)` | `SIMULATION · SHALLOW RIFT` |
| `Run` | `RUN SIMULATION` |
| `NothingIsSent` | `Nothing is sent. Virtual copies of your bots fly a field a past trip found.` |
| `Virtual` | `VIRTUAL`, the chip beside a bot's name |
| `Copy(name)` | `HM-K8 (VIRTUAL)`, in running text, where no chip can stand |
| `Readout(sim, flown)` | `THIS FIELD 2:29 · AS FLOWN 3:37` |
| `Compared(...)` | `SIMULATED 2:29 · AS FLOWN 3:37 · LANDED 8,000 KG · AS FLOWN 8,000 KG` |
| `Source` | `SIMULATED · NO CRAFT WAS SENT` |
| `Mark` | `SIMULATION` |
| `ChangeCrew` | `CHANGE CREW` |
| `Give(program, bot)` | `GIVE BIG ROCKS FIRST TO HM-B3` |
| `IsAway(bot, place)` | `HM-B3 IS AWAY · PAD 1` |
| `Simulate` | `SIMULATE` |
| `NoFieldYet` / `NoFieldYetTip` | `NO FIELD YET` / `Fly a trip to a rock field first.` |
| | |
| `Headline` | `Try a crew on a field you have seen` |
| `YourBots` | `YOUR BOTS` |
| `AddAVirtualBot` | `ADD A VIRTUAL BOT` |
| `NoBotAboard` | `NO BOT ABOARD · FILL A BAY TO RUN` |
| `NoBotLeft` / `OneBotOneBay` | `NO BOT LEFT` / `ONE BOT FILLS ONE BAY` |
| `NoBotForTheField` | `NO BOT FOR THIS FIELD` |
| `Crew(n)` | `1 VIRTUAL BOT`, `2 VIRTUAL BOTS` |

## Review focus

What the spec implies and a task's first tests would not exercise, most likely to bite first. Each has its test in the
task that owns the code.

1. **A bot in a bay leaves the roster, or is refitted, while the setup is open.** The bay empties or the copy takes the
   new build on the next refresh, and nothing throws. Task 4.
2. **A program a copy was given is deleted or edited in the Programs view while the setup is open.** A deleted one
   falls back to the program the bot keeps; an edited one is flown as it now reads. A simulation already run keeps the
   copy it flew. Task 4.
3. **The world is replaced (a demo jump, a load) while a setup or a simulation is open.** Both go with the world, and
   no bay holds a bot id of the old one. Tasks 4 and 6.
4. **A crew in which every copy stays aboard** (no thruster, no tool power). It runs, lands nothing, replays without
   dividing by a work of 0 ticks, and its report says why each stayed. Task 2.
5. **The pad that flew a field's trip is no longer a pad the snapshot has.** The field is offered with an uncapped
   hold, as `Resolver.RunOf` flies it, and the as-flown run still equals the mission's. Task 1.

---

### Task 0: The owner chooses how a simulation is marked

**Files:**
- Create: `docs/art/trip-simulation/mockup.html`, `notes.md`, and one PNG a variant and view

Not a code task and not test-driven. It is first because Tasks 6 and 7 draw what is chosen here.

- [x] **Step 1: Draw three variants as pictures**, from an HTML page in the shell's palette, faces and icons, as
  `docs/art/central-computing/mockup.html` did. Each variant shows three views: the setup (the launch screen in its
  simulation form, with the field picker, two bays holding copies, a program picker open, the readout and the button);
  one bay and one picker row close up; and the result playing in the console at 1536 by 864 with its header, the scene
  line, the row of controls with `CHANGE CREW` and a GIVE button, and an empty band where Step 2's lanes will stand.
  The variants differ in how the simulation is told from a launch (frame, tint, title, a watermark) and how a copy is
  told from a bot (a word, a glyph, an outline), not in what the screen holds.
- [x] **Step 2: Show them to the owner side by side and ask which.** Stop until the owner answers.
- [x] **Step 3: Record the choice** in `notes.md` and in the table above, and commit:
  `docs: how a simulation is told from a launch, as the owner chose`.

### Task 1: The fields a simulation may fly

**Files:**
- Create: `src/Dimenship.ShellModel/Missions/PastFields.cs`
- Test: create `tests/Dimenship.ShellModel.Tests/PastFieldsTests.cs`

**Interfaces (produces):**

```csharp
namespace Dimenship.ShellModel.Missions;

/// A field a real trip found (spec Decision 4), named by that trip.
public sealed record PastField(MissionState Trip, StratumDefinition Site, FacilityArchetype? Dock, string PadName)
{
    public ulong Seed { get; }        // Trip.FieldSeed
    public FieldRun Flown { get; }    // Trip.Run: the trip as flown, worked out today
    public long FlownTicks { get; }   // TripClock.TripLength(Site, Trip.Work)
    public int Rocks { get; }
    public long Total { get; }        // milli-units, the rocks' loads summed
    public int OpenBays { get; }      // SiteWork.MostBots(Site, Dock)
    public string Words { get; }      // "T+00:06:43 · PAD 1 · 9 ROCKS · 14,200 KG · FLOWN IN 3:37"
}

public static class PastFields
{
    /// Every field on offer, the latest launch first.
    public static IReadOnlyList<PastField> Of(WorldSnapshot snapshot, ContentCatalog catalog);

    /// The field of one trip, or null when it offers none.
    public static PastField? Of(MissionId trip, WorldSnapshot snapshot, ContentCatalog catalog);
}
```

A trip offers its field when it is `MissionPhase.Delivered`, has a `Run`, a `Work` and a `FieldSeed`, and the catalog
has its site with a `Field`. `Dock` is the archetype of the snapshot's executor `Trip.Dock`, or null when the snapshot
has none, as `LaunchComposer` finds it. `PadName` is `MissionMonitorModel.PadName`, and `PAD ?` for a pad that is gone.

- [x] **Step 1: Write the failing tests**, over `new Vessel()` and `Missions.HomeFromTheRift`:
  - `NoFieldIsOffered_BeforeATripIsHome`: a new vessel's `Of` is empty.
  - `ATripHomeFromTheRift_OffersItsField`: one field, whose `Trip.Id` is the mission's, `Seed` its `FieldSeed`, `Flown`
    its `Run`, `Rocks` `Run.Rocks.Count`, and `OpenBays` 2.
  - `ATripStillWorking_OffersNone`: advanced to `MissionPhase.Working`, `Of` is empty though `Run` is not null.
  - `TheCorridorsTrip_OffersNone`: after `Vessel.LaunchToTheDayBehind()` is flown home, `Of` is empty.
  - `Fields_AreListedLatestFirst`: two Rift trips home; `Of[0].Trip.DepartedAtTick` is the greater.
  - `AFieldsWords_SayItsTripItsRocksAndHowLongItWasFlown`: `Words` equals the five parts joined by ` · `, built in the
    test from `Units.FormatSimTime`, `ItemQuantity.Digits` and `TripClock.Text`.
  - `AFieldWhosePadIsGone_IsOfferedWithNoCraft` (review focus 5): `Of` over a snapshot `with` its executors less the
    pad gives `Dock` null and `PadName` `PAD ?`, and does not throw.
- [x] **Step 2: Run them and see them fail:** `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~PastFieldsTests"`; expected: does not compile.
- [x] **Step 3: Implement** `PastField` and `PastFields`.
- [x] **Step 4: Run them and see them pass.**
- [x] **Step 5: Commit:** `feat: the fields past trips found can be listed, each by its trip`

### Task 2: A trip flown by copies

**Files:**
- Create: `src/Dimenship.ShellModel/Missions/SimulatedTrip.cs`, `src/Dimenship.ShellModel/Missions/SimulationWords.cs`
- Test: create `tests/Dimenship.ShellModel.Tests/SimulatedTripTests.cs`

**Interfaces:**
- Consumes: `PastField` (Task 1).
- Produces:

```csharp
/// One bay of a simulated crew: a copy of roster bot Bot as it was fitted, flying Program whole.
public sealed record CopyCrew(int Bay, BotId Bot, BotBuild Build, FacilityProgram Program);

public sealed class SimulatedTrip
{
    /// The id every simulated trip has. Real missions are numbered from 1 up, so none has it.
    public static readonly MissionId Id = new(-1);

    /// The trip the copies fly on the field. Crew in any order; it is flown in bay order. Never empty.
    public static SimulatedTrip Fly(PastField field, IReadOnlyList<CopyCrew> crew, ContentCatalog catalog);

    /// The crew the field's own trip flew: its bots, its builds and its programs as they left.
    public static IReadOnlyList<CopyCrew> AsFlown(PastField field);

    public PastField Field { get; }
    public IReadOnlyList<CopyCrew> Crew { get; }
    public FieldRun Run { get; }
    public MissionState Mission { get; }   // Delivered, DepartedAtTick 0, for MissionReplay and the feed
    public long Ticks { get; }             // launch to landing
    public string Compared { get; }
    public IReadOnlyList<string> Report(WorldSnapshot snapshot);   // Compared, then the run's notes over copies' names
}

public static class SimulationWords { /* the table above; Copy, Title, Readout, Compared, Give and IsAway are methods */ }
```

`Fly` calls `FieldRun.Of(field.Site, field.Dock, crew as CrewMember(Build, Program, Bay), catalog, field.Seed)` and
nothing else of the kernel. `Mission` takes its site, dock, kind and destination from `field.Trip`, its work from
`SiteWork.Of(site, run)`, and has `Bots`, `Builds`, `Bays` and `Crew` of the copies. `DepartedAtTick` is 0, so the
replay's clock reads the simulation's own time.

- [x] **Step 1: Write the failing tests:**
  - `TheCrewATripFlewWith_OnItsOwnField_FliesThatTripsRun`: `Fly(field, AsFlown(field), catalog).Run` equals
    `field.Flown`, for a one-bot and a two-bot trip.
  - `AnotherProgram_FliesAnotherTrip_OnTheSameRocks`: two copies on `Runs.SpreadOut`; `Run.Rocks` equals
    `field.Flown.Rocks` and `Run.Bots` does not equal `field.Flown.Bots`.
  - `ACrewGivenOutOfBayOrder_IsFlownInBayOrder`: bays `[2, 1]` give the run of `[1, 2]`.
  - `ASimulatedTrip_ReplaysToItsEnd`: `new MissionReplay(trip.Mission, field.Site)` stepped to `AtEnd` reads
    `MissionPhase.Delivered`, and its length is `trip.Ticks`.
  - `ItsId_IsNoRealMissions`: `SimulatedTrip.Id.Value` is below 0, and every mission of a vessel that has flown three
    trips has an id above 0.
  - `ItsReport_OpensWithTheComparison`: `Report(snapshot)[0]` equals `SimulationWords.Compared` of the two lengths and
    the two amounts landed.
  - `ItsReport_NamesCopies`: every later line that names a bot names it as `SimulationWords.Copy(name)`.
  - `ACrewThatAllStaysAboard_RunsAndReplays` (review focus 4): copies built with `Vessel.Bare(Runs.Miner)` land 0,
    replay to the end, and the report has one `STAYED ABOARD` line a bay.
- [x] **Step 2: Run them and see them fail** (`FullyQualifiedName~SimulatedTripTests`); expected: does not compile.
- [x] **Step 3: Implement.**
- [x] **Step 4: Run them and see them pass.**
- [x] **Step 5: Commit:** `feat: copies of a crew can be flown over a past trip's field, outside the world`

### Task 3: The launch screen reads its model through an interface

A refactor with no change in behaviour. It is its own task so a reviewer can hold it to exactly that.

**Files:**
- Create: `src/Dimenship.ShellModel/Launch/ILaunchSetup.cs`
- Modify: `src/Dimenship.ShellModel/Launch/LaunchComposer.cs`, `dimenship/scripts/ui/launch/LaunchHoloscreen.cs`,
  `dimenship/scripts/ui/ShellRoot.cs` (`OpenLaunch`)
- Test: add to `tests/Dimenship.ShellModel.Tests/LaunchComposerTests.cs`

**Interfaces (produces):**

```csharp
namespace Dimenship.ShellModel.Launch;

/// What LaunchHoloscreen draws and what a press on it asks. A launch and a simulation are both one.
public interface ILaunchSetup
{
    string Title { get; }
    string PadName { get; }
    FacilityArchetype? Dock { get; }
    IReadOnlyList<MissionKind> Kinds { get; }
    MissionKind Kind { get; }
    IReadOnlyList<StratumDefinition> Sites { get; }
    StratumDefinition Site { get; }
    string? KindLock(MissionKind kind);
    string? SiteLock(StratumId site);
    bool ChooseKind(MissionKind kind);
    bool ChooseSite(StratumId site);
    IReadOnlyList<LaunchBay> Bays { get; }
    int Crew { get; }
    IReadOnlyList<HangarBot> Stock { get; }
    IReadOnlyList<HangarBot> BotsFor(int bay);
    bool Fill(int bay, BotId? bot);
    IReadOnlyList<ProgramRow> ProgramsFor(int bay);
    /// A program picked for a bay. A launch answers the command to send at once; a simulation sets it and answers null.
    Command? ChooseProgram(int bay, ProgramId program);
    TripEstimate Estimate { get; }
    string? MissionNote { get; }
    /// Whether the confirm button would do anything.
    bool Ready { get; }
    LaunchWords Words { get; }
    void Refresh(WorldSnapshot snapshot);
}

/// The copy a setup gives the screen, so the screen holds none that speaks of launching.
public sealed record LaunchWords(
    string Confirm, Func<int, string> Consequence, string AddABot, string NoneToAdd, string NoBotFree);
```

`HangarBot` gains a last member, `string? Where = null`: where the bot is, which a launch leaves null.

`LaunchHoloscreen` takes an `ILaunchSetup` in its constructor in place of a snapshot and a pad, keeps `Closed`, and
gains `public event Action<SimulatedTrip>? Simulated`, unused until Task 6. At confirm it asks the setup's type: a
`LaunchComposer` gives its `Command` to execute as now.

- [x] **Step 1: Write the failing tests** in `LaunchComposerTests`:
  - `ALaunchsWords_AreTheScreensOwn`: `Words.Confirm` is `CONFIRM LAUNCH`, `Words.Consequence(1)` and `(2)` are the two
    sentences `LaunchHoloscreen` holds today (line 714), `AddABot` `ADD A BOT`, `NoneToAdd`
    `LaunchComposer.AssembleOne`, `NoBotFree` `NO BOT FREE`.
  - `ChoosingAProgram_AnswersTheCommandThatGivesIt`: `ChooseProgram(1, id)` equals the old `ProgramChange(1, id)`.
  - `ALaunch_IsReady_WhenItHasACommand`: `Ready` equals `Command is not null` with a bay filled and with none.
  - `ALaunchsBots_SayNoPlace`: every `Stock` and `BotsFor` row has `Where` null.
- [x] **Step 2: Run them and see them fail** (`FullyQualifiedName~LaunchComposerTests`).
- [x] **Step 3: Implement.** `LaunchComposer : ILaunchSetup`; `ProgramChange` becomes `ChooseProgram`. In
  `LaunchHoloscreen` every `_composer` read goes through the interface, and each string that speaks of launching, the
  hangar or assembling comes from `Words` (lines 663, 714, 735 and 1034 today). `ShellRoot.OpenLaunch` builds the
  composer and hands it over.
- [x] **Step 4: Run all four suites' quick tests;** expected: all pass, with no test changed but the ones added.
- [x] **Step 5: Look at it.** Open the game in a new Sandbox, open a pad's LAUNCH, fill and empty a bay, pick a program
  and confirm. It reads and behaves as on `master`.
- [x] **Step 6: Commit:** `refactor: the launch screen draws a setup it is handed, and holds no words about launching`

### Task 4: The simulation's setup

**Files:**
- Create: `src/Dimenship.ShellModel/Launch/SimulationComposer.cs`
- Test: create `tests/Dimenship.ShellModel.Tests/SimulationComposerTests.cs`

**Interfaces:**
- Consumes: `PastFields`, `SimulatedTrip`, `CopyCrew`, `SimulationWords`, `ILaunchSetup`, `HangarBot.Where`,
  `BotPlace.Of` (`src/Dimenship.ShellModel/Robotics/RoboticsRows.cs`).
- Produces:

```csharp
/// What the player last set up, parked so CHANGE CREW and a switch of panel lose nothing. Goes with its world.
public sealed class SimulationSetup : IParked   // ParkedLifetime.World
{
    public MissionId? Field { get; set; }
    public Dictionary<int, BotId> Bots { get; }          // by bay, from 1
    public Dictionary<BotId, ProgramId> Programs { get; } // a copy's pick, where it differs from what the bot keeps
}

/// One GIVE button: the real change a simulation can lead to (spec Decision 10).
public sealed record ProgramGift(int Bay, string Label, SetBotProgram Command, string? Refused);

public sealed class SimulationComposer : ILaunchSetup
{
    /// Over the field of `field`, filled as that trip flew; with null, the parked setup if its field is still on
    /// offer, and else the latest field filled as flown. Throws when no field is on offer.
    public SimulationComposer(ContentCatalog catalog, WorldSnapshot snapshot, SimulationSetup setup, MissionId? field = null);

    public IReadOnlyList<PastField> Fields { get; }
    public PastField Field { get; }
    public bool ChooseField(MissionId trip);
    /// The crew in the bays flown on the field, or null with nobody aboard. Flown again only when what decides it changes.
    public SimulatedTrip? Trip { get; }
    public string? Readout { get; }
    public IReadOnlyList<ProgramGift> Gifts { get; }
}
```

The rules, each from the spec:

- **Filled as flown** (Decision 11): each bay the trip flew holds the bot that flew it, if the roster still has it and
  its tool is for the site's purpose, on the program the bot keeps now.
- **`Kinds` is the site's kind alone and `Sites` the site alone**; `ChooseKind` and `ChooseSite` answer true for them
  and change nothing; no lock is ever said.
- **`BotsFor(bay)`** (Decision 5) is every roster bot whose `Purpose` is the site's and that is in no other bay, in
  roster order, with `Where` from `BotPlace.Of`, `Refused` false, `Lack` as a launch words it, and `Name` unmarked. The
  view marks a copy (Task 6), so the model's names stay the roster's.
- **`Fill`** takes any bot `BotsFor` lists and null, for an open bay; open bays are `Field.OpenBays`.
- **`ChooseProgram`** (Decision 6) records the copy's pick in the setup and answers null. `ProgramsFor` is
  `ProgramTargets.Programs` for the bot's purpose. A bay's `LaunchBay.Program` is the pick, or the program the bot
  keeps.
- **`Estimate`** (Decision 8) is `Trip`'s phases exactly, `Typical` the one length three times, `Sampled` false.
  `Readout` is `SimulationWords.Readout(Trip.Ticks, Field.FlownTicks)`, and null with nobody aboard.
- **`Ready`** is `Crew > 0`. `Title` is `SimulationWords.Title`. `Words.Confirm` is `SimulationWords.Run`, and
  `Words.Consequence` answers `SimulationWords.NothingIsSent`.
- **`Gifts`** (Decision 10): one for each filled bay whose copy flies another program than its bot keeps. `Refused` is
  `SimulationWords.IsAway(name, BotPlace.Of(...))` while the bot has a `Mission` or a `Factory`, and else null.
- **`Refresh`** keeps every bay whose bot the roster still has and empties the rest.
- **`Trip` is cached** by what decides a flight, as `LaunchComposer` keys `_flown`, since the screen reads it on every
  snapshot.

- [x] **Step 1: Write the failing tests.** A helper flies one two-bot Rift trip home and returns the vessel.
  - `ItOpensOnTheLatestField_FilledAsItWasFlown`: `Field` is the latest; the bays hold the trip's bots; `Trip.Run`
    equals `Field.Flown`; `Readout` reads the same length twice.
  - `OpenedOnATrip_ItTakesThatTripsField`: with two trips home, the constructor's `field` picks the older.
  - `EveryMiningBot_CanFillABay_WhereverItIs`: with one bot away on a new trip and one waiting for a refit,
    `BotsFor(1)` lists both with `Where` `AWAY · PAD 1` and `WAITING FOR REFIT`, neither `Refused`, and `Fill` takes each.
  - `ABotOfAnotherPurpose_IsNotOffered`: an evidence bot in the hangar is in no bay's list.
  - `OneBot_FillsOneBay`: the bot in bay 1 is not in `BotsFor(2)`.
  - `AProgramPickedForACopy_ChangesNothingAboard`: `ChooseProgram` answers null, the bay's `Program` is the pick, and the
    snapshot's bot still keeps its own.
  - `AnotherProgram_ChangesTheReadout`: after a pick of `Runs.SpreadOut` (applied to the vessel first), `Trip.Run`
    differs from `Field.Flown` and `Readout` reads two lengths.
  - `AGift_IsOfferedForEachCopyThatFliesAnotherProgram`: none at first; after the pick one, labelled
    `SimulationWords.Give`, whose `Command` is `new SetBotProgram(bot, id)` and whose `Refused` is null.
  - `AGiftForABotThatIsAway_SaysSo`: the same with the bot launched again; `Refused` is `HM-… IS AWAY · PAD 1`.
  - `WithNobodyAboard_ThereIsNothingToRun`: both bays emptied; `Ready` false, `Trip` and `Readout` null.
  - `ChoosingAnotherField_KeepsTheCrew`: bays and picks survive `ChooseField`.
  - `TheSetup_ComesBackAsItWasLeft`: a second composer over the same `SimulationSetup` with `field` null has the same
    field, bays and picks.
  - `ARefitSinceTheTrip_IsWhatTheCopyFlies` (review focus 1): over a snapshot whose bot has another build, the copy's
    `Build` is the new one.
  - `ABotGoneFromTheRoster_EmptiesItsBay` (review focus 1): `Refresh` over a snapshot `with` its bots less one.
  - `APickedProgramThatIsDeleted_FallsBackToTheBots` (review focus 2): `Refresh` over a snapshot `with` its programs
    less the pick; the bay's `Program` is the bot's, and no gift is offered.
  - `ARunSimulation_KeepsTheProgramItFlew` (review focus 2): a `SimulatedTrip` taken before that refresh still has the
    deleted program in its `Crew`.
  - `ASetupParkedForAWorld_GoesWithIt` (review focus 3): `SimulationSetup.Lifetime` is `ParkedLifetime.World`, and
    `ParkedState.DropWorld()` leaves `Find<SimulationSetup>()` null.
  - `AnyNumberOfSimulations_LeaveTheSaveAsItWas`: the vessel's save, written as `MissionReplayTests` writes one, is
    byte for byte the same before and after fifty fills, picks, field changes and reads of `Trip`.
- [x] **Step 2: Run them and see them fail** (`FullyQualifiedName~SimulationComposerTests`).
- [x] **Step 3: Implement.**
- [x] **Step 4: Run them and see them pass.**
- [x] **Step 5: Commit:** `feat: a simulation is set up as a launch is, from every mining bot the player has`

### Task 5: The monitor plays a simulation, the log offers one, and the computer says when it can

**Files:**
- Modify: `src/Dimenship.ShellModel/Missions/MissionMonitorModel.cs`, `src/Dimenship.ShellModel/Missions/TripLog.cs`,
  `src/Dimenship.ShellModel/Computing/ComputingServices.cs`, `src/Dimenship.ShellModel/Computing/ComputingReport.cs`,
  and the callers of `ComputingReport.For` (`InspectorModel`, `dimenship/scripts/ui/focus/ComputingCard.cs` or its
  caller in `BaseGraphFocus.cs`)
- Test: add to `MissionMonitorModelTests.cs`, `TripLogTests.cs`, `ComputingReportTests.cs`

**Interfaces (produces):**

```csharp
// MissionMonitorModel
public SimulatedTrip? Simulation { get; private set; }   // not null exactly while Replay is a simulation's
public void OpenSimulation(SimulatedTrip trip);

// TripLog
public sealed record TripRow(MissionId Id, long LaunchedAt, string Sentence, TripLink Link, bool Simulate);
public static bool CanSimulate(MissionState mission, WorldSnapshot snapshot, ContentCatalog catalog);

// ComputingServices.cs
public sealed record ServiceHold(string State, string Tip);
// ComputingService gains: ServiceHold? Hold = null;  bool CanPress => Installed && Hold is null;
// State is NotInstalled, else Hold.State, else Ready.

// ComputingReport
public static ComputingReport? For(Scenario scenario, WorldSnapshot snapshot, ContentCatalog catalog);
```

- [x] **Step 1: Write the failing tests:**
  - Monitor: `ASimulation_HoldsTheMainSpaceAsAReplayDoes` (`OpenSimulation` sets `Replay` over the trip's mission and
    `OnScreen` null); `FeaturingAFeed_ClosesASimulation`, `OpeningATripsReplay_ClosesASimulation` and
    `Close_ClosesASimulation` (each leaves `Simulation` null); `ARealReplay_IsNoSimulation`.
  - Log: `ATripHomeFromAField_CanBeSimulated`; `ATripAway_ACancelledOne_AndTheCorridors_Cannot`; `Of` sets `Simulate`
    by `CanSimulate`.
  - Computing: replace `NoServiceIsInstalled_UntilItsCommandExists` with `Research_IsNotInstalled_UntilItsCommandExists`
    (as before, for Research alone); add `Simulation_IsHeld_UntilATripIsHomeFromAField` (installed, `CanPress` false,
    `State` `NO FIELD YET`, `Hold.Tip` `Fly a trip to a rock field first.`, card line `SIMULATION · NO FIELD YET`) and
    `Simulation_IsReady_OnceOneIs` (`CanPress` true, `READY`).
- [x] **Step 2: Run them and see them fail.**
- [x] **Step 3: Implement.** One private method ends a replay and clears `Simulation`, and `Open`, `Choose`,
  `CloseReplay` and the model's reset all call it. The Simulation service is `Installed: true` in the table, and
  `ComputingReport.For` gives it its hold while `PastFields.Of` is empty.
- [x] **Step 4: Run the shell model's quick tests;** expected: all pass.
- [x] **Step 5: Commit:** `feat: the monitor can hold a simulation, and the computer says when there is a field to fly`

### Task 6: SIMULATE opens the setup

**Files:**
- Modify: `dimenship/scripts/ui/ShellActions.cs`, `dimenship/scripts/ui/ShellRoot.cs`,
  `dimenship/scripts/ui/launch/LaunchHoloscreen.cs`, `dimenship/scripts/ui/panels/inspector/ComputingSection.cs`,
  `dimenship/scripts/ui/focus/ComputingCard.cs`, `dimenship/scripts/ui/panels/EventLogPanel.cs`,
  `dimenship/scripts/ui/missions/MissionMonitorPanel.cs`
- Modify: `dimenship/scripts/ui/CLAUDE.md`, `dimenship/scripts/ui/launch/CLAUDE.md`

**Interfaces:**
- Consumes: Tasks 3 to 5, and the variant chosen in Task 0.
- Produces: `ShellActions.SimulationRequested` (`Action<MissionId?>`, null for the latest field);
  `MissionMonitorPanel.OpenSimulation(SimulatedTrip)`.

- [x] **Step 1: `ShellRoot.OpenSimulation(MissionId? trip)`**, beside `OpenLaunch`. It opens nothing when
  `Modals.MayOpen(ModalLayer.Launch)` is false or no field is on offer. It builds a `SimulationComposer` over
  `_context.Parked.Get<SimulationSetup>()` and a `LaunchHoloscreen` over it, **named `SimulationSetup` and not
  `LaunchHoloscreen`**, because the rehearsal's autopilot finds the launch screen by that name. On `Simulated` it closes
  the screen, opens the console on the Missions panel as `MissionRequested` does, and calls the panel's
  `OpenSimulation`. A world replaced while it is up closes it with the world (review focus 3).
- [x] **Step 2: The screen in its simulation form**, drawn only when the setup is a `SimulationComposer`: the marks of
  the chosen variant; the field picker where the site's detail stands, listing `Fields` by `Words`; every bot named
  through `SimulationWords.Copy`, with `Where` under it on the rail and in a picker row; `Readout` where the typical
  trip stands; one button a `ProgramGift`, disabled with `Refused` as its tooltip, sending `Command` through
  `ShellActions.Execute` and showing a refusal in the kernel's words; and confirm raising `Simulated` with `Trip`.
- [x] **Step 3: The doors.** `ComputingSection` refreshes each service's button, tooltip and chip from the view's
  report (they were built once from the table) and SIMULATE calls `SimulationRequested(null)`; `ComputingCard` draws
  the service's line from the same report. `EventLogPanel` adds a `SIMULATE` link after `REPLAY` on a row whose
  `Simulate` is true, with a link target the handler can tell from a replay's.
- [x] **Step 4: Build:** `dotnet build dimenship/Dimenship.csproj`; expected: no errors.
- [x] **Step 5: Look at it**, in a new Sandbox at 1536 by 864, and save a picture of each to `docs/art/trip-simulation/`:
  1. Before any trip: SIMULATE is disabled, its chip reads `NO FIELD YET` and its tooltip the reason.
  2. With one Rift trip home: SIMULATE opens the setup on that field, filled as flown, and the readout reads the same
     length twice.
  3. Launch the two bots again. The setup still offers both, each marked a copy and `AWAY · PAD 1`.
  4. Pick another program for a copy. The readout changes, Robotics still shows the bot's own program, and a GIVE
     button appears, disabled while the bot is away.
  5. The log's `missions` filter shows `REPLAY` and `SIMULATE` on the trip that is home, and neither on one away.
  6. A real pad's LAUNCH still opens the launch screen, which nothing marks as a simulation.
- [x] **Step 6: Note it** in the two `CLAUDE.md` files: one bullet each, the invariant and a pointer to the spec.
- [x] **Step 7: Commit:** `feat: SIMULATE opens a launch screen that sends nothing, from the computer and from a trip`

### Task 7: A simulation plays, and says what it is

**Files:**
- Modify: `dimenship/scripts/ui/missions/MissionReplayView.cs`, `MissionFeedView.cs`, `MissionMonitorPanel.cs`
- Modify: `dimenship/scripts/ui/missions/CLAUDE.md`

**Interfaces:**
- Consumes: `MissionMonitorModel.Simulation`, `SimulatedTrip.Report`, `SimulationWords`, `ProgramGift`,
  `ShellActions.SimulationRequested`.

- [x] **Step 1: `MissionFeedView.Show` takes the scene line's text** in place of always showing `Source`, and
  `MissionReplayView.Show` takes the `SimulatedTrip?` beside the replay.
- [x] **Step 2: A simulation's replay** reads `SimulationWords.Mark` in its header where a replay reads `REPLAY`, shows
  `SimulationWords.Source` as the scene line, takes its report from `SimulatedTrip.Report`, names every bot the scene
  reads out through `SimulationWords.Copy`, and wears the chosen variant's marks. **`SimulationWords.Mark` also stands
  in the row of controls**, which no size of view drops (spec Decision 9).
- [x] **Step 3: The row's buttons.** On a simulation: `CHANGE CREW`, which calls `SimulationRequested(null)` so the
  parked setup comes back, and the trip's gifts as on the setup. On a real replay of a trip `TripLog.CanSimulate`
  allows: `SIMULATE`, which calls `SimulationRequested(trip)`.
- [x] **Step 4: Build, then look at it** at 1536 by 864 and with the console dragged to its shortest and the window
  narrowed under 640 pixels of feed, saving pictures:
  1. RUN SIMULATION closes the glass and the trip plays in the Missions panel while the game is paused.
  2. At every size, something on screen says `SIMULATION`.
  3. PLAY, the speeds and the scrub work, and the vessel's clock in the status bar does not move with them.
  4. At the end the report opens with the comparison, and its bots are copies.
  5. `CHANGE CREW` reopens the setup with the same field, bays and picks.
  6. A real launch made while a simulation plays waits as a card, as it does over a replay.
  7. With the bot home, GIVE gives the program: Robotics shows it, and the button is gone on the next setup.
- [x] **Step 5: Note it** in `dimenship/scripts/ui/missions/CLAUDE.md`.
- [x] **Step 6: Commit:** `feat: a simulation plays as a replay that cannot be taken for a trip`

### Task 8: The documents, and the whole thing checked

**Files:**
- Modify: `docs/design/game-design.md` (§5.12, §5.9, glossary, version line and revision note),
  `docs/design/mission-monitor.md` (§9), `src/Dimenship.ShellModel/CLAUDE.md`, the spec's and this plan's `Status:`

- [x] **Step 1: Write the documents.** §5.12: what a simulation is, that it flies a field a past trip found with copies
  of the player's bots, and that it lands nothing and changes nothing. §5.9: Central Computing's first service is real.
  Glossary: *Simulation*, *Virtual copy*. `src/Dimenship.ShellModel/CLAUDE.md`: `PastFields`, `SimulatedTrip`,
  `SimulationComposer` and `ILaunchSetup`, each as an invariant and a pointer.
- [x] **Step 2: The suites, in Release, the Medium tests included:**
  `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"`; expected: all pass.
- [x] **Step 3: No kernel change:** `git diff --stat master -- src/Dimenship.Core` prints nothing, and
  `tools/replay-diff.sh master` exits 0.
- [x] **Step 4: The demo:** `GODOT=<console exe> tools/export-demo.sh`, then
  `build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`; expected: thirteen `ok` lines, exit 0, with
  no checkpoint recorded again. Then `tools/rehearse.sh build/rehearsal/run`; expected: exit 0.
- [x] **Step 5: Add an *As built* section** to this plan with what differs, set both `Status:` lines, and commit:
  `docs: the trip simulation is built, and its plan says how it was checked`.

---

## As built

Built in the nine tasks on 2026-12-27, on the branch `claude/trip-simulation-cc474a`. No file under
`src/Dimenship.Core` changed, the save is still version 17, no command was added and no checkpoint was recorded again.
What differs from the plan, or goes beyond the spec:

**The owner's choice (Task 0).** Variant B, banner and chips. The owner asked for another word than "copy" on the
chip and left it between SIM and VIRTUAL; the chip reads `VIRTUAL`, which was the choice of the session that started
the build and waits for the owner's eye. It is one constant, `SimulationWords.Virtual`.

- **One word names the thing wherever the player reads it.** `ADD A VIRTUAL BOT`, `2 VIRTUAL BOTS`,
  `HM-K8 (VIRTUAL)`, `NO BOT ABOARD · FILL A BAY TO RUN`, `NO BOT FOR THIS FIELD`. "Copy" is left in one sentence, the
  band's ("Virtual copies of your bots fly a field a past trip found."), in the computer's service sentence, which says
  the same, and in type names. `SimulationWordsTests` fails on any other word that says COPY.
- **The glossary's term is *Virtual Bot***, where the spec and this plan said *Virtual copy*, for the same reason.

**The models (Tasks 1 to 5).**

- **`LaunchComposer` keeps `ProgramChange`** and gained `ChooseProgram` beside it, forwarding to it: eight tests call
  the first for its command, and the plan asked that no test change.
- **`LaunchWords` has nine members, not five.** The screen also said `Send the craft to the …`, `IN HANGAR`,
  `NO BOT IN THE HANGAR` and `NO BOT ABOARD · FILL BAY 1 TO LAUNCH`, none of which a simulation may say.
- **The rail of a simulation lists every roster bot of the site's work, wherever it is, and no other bot.** The plan
  left `Stock` open; a greyed row for a bot that can never be flown there would only be noise under `YOUR BOTS`.
- **A gift is refused while the bot's `Hangar` is null**, the kernel's own test in `SetBotProgram`, and names the pad
  (`HM-K8 IS AWAY · PAD 1`), since `BotPlace.Of` already says AWAY.
- **`Ready` is "a trip can be flown"**, not "a bay is filled": a bot that keeps no program cannot be flown.
- **A simulation draws no one-bot ghost.** `Estimate.OneBotTotal` is the trip's own total; what a simulation is
  compared with is the trip as flown.
- **Opening on a trip clears the parked bays and picks** and fills them as that trip flew. A pick is kept by bot, so it
  follows its bot from bay to bay.
- **`TripLog.CanSimulate(mission, catalog)` takes no snapshot.** Its answer is `PastFields.Offers`, which reads none.
- **A report's services are one of two lists made once** (`ComputingServices.All`, `BeforeAnyField`): a report is a
  record the inspector compares, and a list made per report would make every report unequal to the last.
  `ComputingService.Tip` is the button's tooltip.
- **More tests than the plan named**: an eighth for `PastFields`, a crew of nobody for `SimulatedTrip`, 30 for
  `SimulationComposer` where the plan had 18, and `SimulationWordsTests`.

**The setup (Task 6).**

- **The kilograms stand in the line over the trip bar**, `2 VIRTUAL BOTS · 1:52 AMONG THE ROCKS · LANDS 8,000 KG · AS
  FLOWN 8,000 KG`, as the mockup drew them, and the readout is the two lengths. The words table gave `Readout` no
  kilograms and Decision 8 asks for them on the setup.
- **The bar's dashed stretch is the trip as flown only where that was the longer.** A flown trip that was shorter has
  no length left to draw; its number stands beside the bar either way.
- **The site's window draws no rocks**, though the mockup drew the field's: the scene draws a field only for a trip at
  a moment, and a moment of the flown trip would draw its craft and bots too. Left for later.
- **The screen names its own node** (`SimulationSetup` over a `SimulationComposer`), where the plan had `ShellRoot`
  name it, so no caller can open a simulation under the launch's name.
- **A field whose craft has another number of bays rebuilds the stage.** `PastField` gained `Name` and `Found`, the two
  lines of a rail entry, and the composer `Line` and `SiteTitle`.
- **The computer's boxes are shown again from the report on every refresh**, and a box nothing answers stays disabled
  whatever the report says, so RESEARCH cannot become a live button that does nothing.
- **Words added to the table**: `ThisField`, `AsFlown`, `Line`, `Fields(n)` (`FIELD · 2 PAST TRIPS`),
  `RocksAsFound(n)`, `FieldOf` (`SHALLOW RIFT · THE FIELD OF T+04:00:00`), `FlewIt` (`AS PAD 1 FLEW IT`),
  `ProgramPickerTitle`, `Keeps` (`HM-K8 KEEPS THIS`) and `VirtualBotFlies`.

**The replay (Task 7).**

- **The replay's gifts are `ProgramGift.Of(crew, snapshot)`**, new, which the composer's `Gifts` now are too. They are
  read off the vessel as it is now: a gift given, or one whose program was deleted, is offered no more, and a program
  edited since the flight is given as it reads now.
- **The header opens with a filled `SIMULATION` chip and a dashed edge stands round the picture** (variant B). The word
  is not in the title's text, where a replay reads `REPLAY ·`.
- **The only bot names a replay shows are its report's**, so those are what read `(VIRTUAL)`.
- **A GIVE button on the row clips its words** and shares the row's spare width with the scrub, with its full words, or
  the reason it is disabled, as its tooltip. A refusal of a press there is shown nowhere: the button is disabled
  whenever the model says the kernel would refuse.
- **Selecting a pad closes a simulation, as it closes a replay.** A launch waits as a card when it is made without a
  new selection, from an inspector that already shows the pad.

**The review of the whole branch.** A fresh reviewer read the branch and found no critical fault and two to fix, and
two of its smaller ones were fixed with them, each by a test that failed first:

- **The site entry's rock count is the chosen field's** (`SimulationComposer.SiteRocks`), written on every render. It
  was written once, so another field of the same site stood under the first field's count.
- **The computer's SIMULATE opens on the latest field, filled as flown**, as Decision 11 says, by naming that trip
  (`ComputingReport.Field`, `PastFields.Latest`). This plan's constructor contract had it reopen the setup the player
  left, so after a second trip it opened on the older field. Only CHANGE CREW reopens the setup as left (Decision 12).
- **A trip names the program picked even when it reads like the one flown before.** The key a flight is kept under
  left the program's id out, so an unedited copy of a program was offered as a gift on the setup and not on the replay.
- **No gift is offered for a bot since refitted for other work**, which the kernel refuses and the replay's row could
  not say.

What the review found and was left: CHANGE CREW can open another trip's crew after the setup was opened on a second
trip and cancelled; the screen still asks whether it holds a simulation for six wordings; a simulation's clock on
the replay row reads `T+00:00:37`, the vessel's form; a field whose pad is gone opens with one bay; and smaller notes
on tests and names. A gift for a program edited since the flight gives it as it reads now, by choice.

**How it was checked.**

Every check below was run again after the review's fixes; the numbers are of that last run.

- **The suites, in Release with the Medium tests**, `dotnet test DimenshipGame.sln -c Release --filter
  "TestCategory!=Slow"`: Core 2,016, Shell 539, ShellModel 733 and Replay 104 passed, none failed. The Slow tests were
  not run.
- **No kernel change.** `git diff --stat` against the branch's base, for `src/Dimenship.Core`, prints nothing. Step 3
  says `master`; the base used is `origin/master` (5ebe03e), where the branch was cut, because the local `master` was
  behind it. `tools/replay-diff.sh origin/master`: 20 identical, 0 differ, 0 failed to run, exit 0.
- **The demo.** The exported build's `--verify-checkpoints` printed thirteen `ok` lines and exited 0, and no file under
  `dimenship/demo/checkpoints` changed. `tools/rehearse.sh build/rehearsal/run` exited 0.
- **By eye, in the running game**, at 1536 by 864 and at 940 by 660 with the console at its shortest: the pictures
  named `built-*` and `sim-*` in `docs/art/trip-simulation/`, each with a line in `notes.md` on what it shows.
- No timing was measured and no number was tuned.
