# Central Computing's Micro-Cores: Implementation Plan

Status: Built, 2026-12-28. The kernel's Slow tests (Task 9, Step 4) are still to be run, before the merge.
Spec: `docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md`, approved by the owner on 2026-12-28. The plan
argues from the spec, and an executor reads both. Issue #141 is the design's ticket.

> **For agentic workers:** REQUIRED SUB-SKILL: use superpowers:subagent-driven-development or superpowers:executing-plans to
> implement this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the vessel's computer has a limited number of micro-cores that facilities, their programs and an open simulation share, it
draws power by how busy it is, and the player sees all of it on its card.

**Architecture:** a computer is a catalog entry, and the vessel's state names the one it has. `CoreUse`, an internal collaborator beside
`StorageMath`, is the one sum of what is in use, and the tick, the snapshot and the commands ask it. A room asks for its share as its batch's first run
would start, and waits in a line the batches themselves remember. The shell keeps the chart and tells the kernel when a simulation opens and closes.

**Tech stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1.

## Why

Central Computing is a card with two figures nothing reads. A simulation costs nothing, programs cost nothing, and the scans of #142 would
have nothing to compete for. The limit has to exist before anything can be spent against it.

## Global constraints

- No `float`, `double` or `decimal` in `Dimenship.Core`, in a signature or a body. No Godot there. Micro-cores are whole thousandths.
- Every command validates before it mutates. Saved and ranked enums are appended to. Declaration order is the determinism contract.
- `(catalog, state)` is sufficient: a save and load at any tick, with rooms waiting and a simulation open, changes nothing.
- The save goes from version 19 to 20 once, in Task 2. Tasks 3 and 4 add their fields to version 20.
- A vessel with no computer behaves exactly as today: nothing is counted, nothing waits, no draw is added.
- Unit words on a screen: `MICRO-CORES`. `PFLOPS` is left nowhere but in dated documents.
- Values: capacity 23,000; `powerDraw` 300; `powerPerCore` 20; `perProgramStep` 50; `simulation` 8,000; `research` 6,000; factory and reactor
  1,000 standing and 4,000 working; Launch Pad 500 standing; Emergency Dust Collector 500 and 500; `energyCapacity` 11,000.
- No number is tuned and no timing is measured. The sizing rule's two lines and *the demo's beats take no longer* must hold.
- Words and decisions go in `Dimenship.Core/Presentation` or `Dimenship.ShellModel`, where they have a test. A Godot script draws.
- Godot runs one at a time.

## Decided here, which the spec left to the builder

- **The tick a room began to ask is its batch's** (`Batch.AskedAtTick`), and not a field of the facility. A hold, a cancel or a scrapped batch then takes it
  away with no rule of its own, and a facility that is no room cannot have one.
- **A room is working while its batch has a run started** (`Batch.StartedLots > 0`). Its micro-cores come free on the tick after its last run is
  put down, since the batch is let go when the tick sends goods home.
- **A room behind another in the line says so.** `NEEDS 4, 5.0 FREE` would read as a fault, so when enough is free it reads
  `WAITING FOR MICRO-CORES: ANOTHER FACILITY IS FIRST`.
- **TIME's share reads `NO POWER OR MICRO-CORES`**, since the two waits are counted together. `WaitTextTests` holds that a share is named as its wait is; its
  `NoPower` case then asks that the share's words hold the wait's.
- **An unbuilt slot whose unit waits for micro-cores reads as one short of power does**: `WAITING`, with the reason. The reason is worded
  `NO MICRO-CORES FREE` where it was `WAITING FOR COMPUTE`, or the line would say waiting twice.
- **The Throttled tooltip and icon name both causes.** `StandingWords` speaks of power alone today; a room short of micro-cores says so there and has the computer's icon, chosen by its wait.
- **`coresWorking` must be 0 on a mission dock**, which is never working, and above 0 on every other type. Otherwise a number nobody reads could be authored.
- **A facility's inspector shows two decimals**, because one program step is 0.05 and one decimal would hide what a trimmed program saved. Everywhere else
  a reading has one, rounded down, and an authored figure drops a zero: `12.4 / 23`.
- **The log's SIMULATE link does not say the numbers.** They change every few ticks, and setting the log's text scrolls it to its end and drops the link
  under the pointer. While it is off it is the faint words `SIMULATE · COMPUTER BUSY`. The computer's panel and a replay's button give the numbers.
- **The shell closes a simulation by one rule, asked every frame:** the kernel has one open, no setup is up and none is playing. A closed setup, a closed trip, another
  feed featured, a demo jump and a loaded save all come to that, so none of them needs to remember to send the command.

## As built

Where Part 1 differs from the text of its tasks.

- **The first in line with enough free says `WAITING FOR MICRO-CORES` and no more.** The plan had `ANOTHER FACILITY IS FIRST` for every room with enough free, which is false for this one: it
  starts on the next tick, and is seen so on the tick another lets its batch go, or while paused after a hold. The kernel tells the two apart, in
  `RoomState.ForCores` (`CoreWait`: what it needs, what is free, whether another is first).
- **Who is first in line is `CoreUse.FirstInLine`**, and not the engine's, because the snapshot says it too and is never handed the engine.
- **A target's stages count nothing in a program's length.** The target is one action, whatever picks it. No facility's program has one today.
- **A save that names another computer than its scenario is not drift**, only one that has a computer where the scenario has none, or the other way about. An upgrade will change the id.
- **The Energy Budget panel lists the computer**, which no task named. It adds up who draws, and without the computer it fell short of the draw above it. What the tick charged is kept
  (`ComputerInstance.PowerDrawLastTick`, saved in version 20, and read as `ComputerReading.PowerDrawLastTick`), since `PowerDraw` is what the next tick will charge.
- **Until Part 2, Central Computing's card shows the draw to be on (0.3 MW) and the capacity**, neither of them live, so it reads less than the computer draws.
- **`ComputerId` is with the other content ids**, in `ContentIds.cs`. In the tests a dock is made by `ContentTree.WithDock`, since one may use nothing at work.
- **Random play closes an open simulation before its finishing part**, which is played with the remedies the room programs' design names and nothing else in the way.

- **A batch takes its place in the line only with material that stays in the room.** The first run of the Slow tests found it (seed 879, stocked): a batch asked with what a cancelled one had left,
  which went home as the tick ended, and held up the line with nothing to run.

Where Part 2 does.

- **`BusyChart` has a `Revision`**, which moves when the bars do. The plan asked for a view that draws only when told the bars changed, and nothing told it.
- **The report holds its services as two members, and makes the list from them.** Two reports then compare by value with no comparison written by hand.
- **`TripLog.CanSimulate` is asked with the snapshot**, because a vessel with no computer offers no simulation anywhere (Decision 2). No shipped vessel is without one.
- **A facility's inspector has one row**, `MICRO-CORES 5.25 · PROGRAM 0.25`, as the spec draws it, and not two. The Emergency Dust Collector's names no program, since it runs none.
- **The first tick a chart sees fills nothing**, and a bar still filling is the average of the ticks it has. A world loaded at tick 2,000 is no reason to draw 2,000 ticks.
- **The panel's `FACILITIES`, `PROGRAMS` and `SIMULATION` are rows of the inspector's model**, where a test reaches them. The percentage stands under the figure in use, and both take the warning colour over the capacity.
- **The shell hands the panels one more snapshot after a world is replaced.** The graph's card kept the old world's chart after a jump that landed paused.
- **The card's rows stand `SpaceXs` apart.** At the resting gap a header and four rows outgrew the cell by 8 px. They fit now, so the chart stays on the card and no `CardMeter` was needed.
- **`LaunchHoloscreen.IsSimulation` tells a simulation's setup from a launch's screen**, for the question whether a setup is up. `MissionMonitorPanel` and `MissionMonitorModel` needed no change.
- **The shell looks for a forgotten simulation before it reads the frame's snapshot**, so a save made with one open is right on its first frame.
- **`CLOSE SIMULATION` cannot be reached while the setup is up**, because the setup covers the whole shell. CANCEL and Esc close it there.
- **A figure over the capacity never reads under 101%**, so the colour is not alone in saying it, and the power is rounded to the nearest tenth and not down, as only micro-cores need.
- **The first computer goes over its capacity on no shipped vessel**, so the amber was looked at with the capacity lowered to 13 for the picture.

## Review Focus

1. **A save made while a simulation is open**, then loaded: the micro-cores are free again within a frame, and nothing waits for a simulation nobody sees. (Task 8)
2. **A held or cancelled order while its room is first in line**: the next room in line starts, and nobody waits behind a batch that is gone. (Task 3)
3. **A program so long that the computer is over 100% with nothing working**: production still goes on, one room at a time. (Task 3)
4. **CHANGE CREW and SIMULATE while a simulation is open and nothing else is free**: they work, since the open one's micro-cores are its own to use. (Tasks 6 and 8)
5. **The game run at ×30 or caught up after a stall**: the chart has no gaps and no bar over its ten seconds. (Task 6)

## Files

| File | What it is responsible for |
| :--- | :--- |
| `dimenship/content/catalog/computers.json` (new) | The first computer's figures |
| `src/Dimenship.Core/Content/ComputerDefinition.cs` (new) | A computer as content |
| `src/Dimenship.Core/Simulation/CoreUse.cs` (new) | The one sum of what is in use, and what it draws |
| `src/Dimenship.Core/Simulation/SimulationEngine.Cores.cs` (new) | The line of rooms that wait, and the two commands |
| `src/Dimenship.Core/Presentation/CoreText.cs` (new) | Micro-cores as text |
| `src/Dimenship.ShellModel/Computing/SimulationGate.cs` (new) | Whether SIMULATE can be pressed, for every button |
| `src/Dimenship.ShellModel/Computing/BusyChart.cs` (new) | The chart's bars, parked with the world |
| `dimenship/scripts/ui/focus/BusyChartView.cs` (new) | Draws the bars, on the card and on the panel |

Everything else is a change to a file that exists, named in its task.

---

# Part 1: the kernel

### Task 1: a computer is content

**Files:** create `computers.json`, `ComputerDefinition.cs`. Modify `manifest.json` (the file, and `contentVersion` 0.7.0), `facilities.json`,
`default_vessel.json`, `Ids.cs`, `Archetypes.cs`, `ContentCatalog.cs`, `Scenario.cs`, `Json/ContentFiles.cs`, `JsonContentSource.cs`,
`JsonContentSource.Vessel.cs`, `ComputingReport.cs` (reads the catalog; its unit becomes `MICRO-CORES`). Tests: `Content/ComputingLoaderTests.cs`,
new `Content/ComputerCatalogTests.cs`, `Content/ContentTree.cs`, `WorldBuilder.cs`, `ComputingReportTests.cs`.

**Interfaces, produced:**

```csharp
public readonly record struct ComputerId(string Value);
public sealed record ComputerDefinition(ComputerId Id, string Label, long Capacity, long PowerDraw, long PowerPerCore, long PerProgramStep, long Simulation, long Research)
{ public long DrawAt(long inUse) => PowerDraw + PowerPerCore * inUse / 1000; }   // the one place it is rounded
// ContentCatalog: IReadOnlyList<ComputerDefinition> Computers { get; init; }; ComputerDefinition? Computer(ComputerId id)
// FacilityArchetype: long CoresStanding { get; init; }; long CoresWorking { get; init; }
public sealed record ScenarioComputing(NodePlacement Placement, ComputerId Model);
// WorldBuilder: Computer(long capacity, long powerDraw = 0, long powerPerCore = 0, long perProgramStep = 0, long simulation = 1000, long research = 1000)
//               Producer(..., long coresStanding = 0, long coresWorking = 0)
```

- [x] **Step 1: the failing tests**, each breaking one thing of a valid tree:
  - `TheShippedVessel_NamesTheFirstComputer`: the scenario's computing is `(3, 0, "C")` with `central_computing_mk1`, and the campaign's is equal.
  - `TheShippedComputer_HasTheSpecsFigures`: the values of the global constraints.
  - `AComputer_WithoutAFigure_IsRefused` for each of the seven, by path; a capacity, simulation or research below 1, and any other below 0, too.
  - `AnUnknownModel_IsRefused` at `computing.model`; `computing.compute` is an unknown field.
  - `ANeedNoComputerCouldMeet_IsRefused`: `simulation` or `research` above `capacity`.
  - `AFacility_WithoutItsCores_IsRefused` for both fields; `AMissionDock_ThatClaimsWorkingCores_IsRefused`; `AFactory_WithNoWorkingCores_IsRefused`.
  - `AFullComputer_CountsInTheStandingDraw`: a tree whose draw fits with `PowerDraw` alone and not with `DrawAt(Capacity)` is refused at `energyCapacity`.
  - `DrawAt_RoundsDown`: 300 + 20 at 12,449 is 548.
- [x] **Step 2:** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~Comput"` fails.
- [x] **Step 3: implement.** `CheckEnergy` adds `DrawAt(Capacity)` to both of its sums. The catalog's computers are linked before scenarios are.
- [x] **Step 4:** the same filter passes, then every quick test. Record the demo's checkpoints again, since a save from another `contentVersion` is refused:
  `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`. Only `contentVersion` and the energy capacity may differ.
- [x] **Step 5: commit** `feat: a vessel's computer is content, and is counted in micro-cores`.

### Task 2: what is in use is counted, drawn and saved

**Files:** create `CoreUse.cs`, `CoreText.cs`. Modify `VesselState.cs`, `ScenarioSeeder.cs`, `ProgramPath.cs`, `SimulationEngine.cs` (`Tick`), `SnapshotBuilder.cs`,
`WorldSnapshot.cs`, `State/Save/*`. Tests: new `Simulation/CoreUseTests.cs`, `Presentation/CoreTextTests.cs`; `ScenarioSeederTests.cs`, `WorldSaveTests.cs`, `Simulation/Collaborators.cs`.

**Interfaces.** Consumes Task 1's. Produces:

```csharp
public sealed class ComputerInstance { public required ComputerId Model { get; set; } public bool SimulationOpen { get; set; } }  // VesselState.Computer, null for none
public static int ProgramPath.Steps(FacilityProgram program);      // each condition and each action once; a name and an else are none
internal sealed class CoreUse(ContentCatalog catalog, WorldState state, Resolver resolve)
{
    public ComputerDefinition? Computer { get; }
    public bool IsWorking(FacilityInstance facility);
    public CoreShare Of(FacilityInstance facility);                 // zero for an unbuilt one
    public ComputerReading? Read();                                 // null with no computer
}
public readonly record struct CoreShare(long Facility, long Program) { public long Total => Facility + Program; }
public sealed record ComputerReading(ComputerId Model, long Capacity, long Facilities, long Programs, long Simulation, bool SimulationOpen,
    long SimulationNeeds, long ResearchNeeds, long PowerDraw)
{ public long InUse => Facilities + Programs + Simulation; public long Free => Math.Max(0, Capacity - InUse); }
// WorldSnapshot.Computer (ComputerReading?), ExecutorState.Cores (CoreShare?, null with no computer)
public static class CoreText { Reading(long) "12.4"; Fine(long) "0.25"; Figure(long) "23" or "4.5" }   // all rounded down
```

- [x] **Step 1: the failing tests:**
  - `Steps_CountEachConditionAndEachAction_AndNoName`: shipped `basic` 5, `full_load` 5, `basic_reactor` 14, `empty` 0; a rule renamed or given an `else` line adds only the steps in it.
  - `AnIdleFacility_UsesItsStandingShareAndItsPrograms`; `ARoom_UsesItsWorkingShare_WhileItsBatchHasARunStarted`, not while its kit travels or it changes over, and between two
    runs of one batch it does; `APassiveSource_AlwaysCountsAsWorking`; `AnUnbuiltSlot_UsesNone`; `ALaunchPad_IsNeverWorking`.
  - `TheComputersDraw_IsStanding_AndIsWhatWasInUseAsTheTickBegan`: a tick in which a room starts draws by the use before it.
  - `AShortageOfPower_StopsRuns_AndNotTheComputer`.
  - `AVesselWithNoComputer_DrawsWhatItDid`, and its snapshot's `Computer` and `Cores` are null.
  - `TheComputersReading_StandsFor_TheUseNow`: `PowerDraw` is `DrawAt(InUse)`, so it is right straight after a command while paused.
  - Save: a round trip keeps the model and the open simulation; `computer` is optional; an unknown model, a computer where the scenario has none and the reverse are drift at
    `vessel.computer`; `This save is version 19. This build plays by new production rules and reads version 20 only.`
- [x] **Step 2:** they fail. **Step 3: implement.** `CurrentVersion = 20`. `Read()` is taken at the top of `Tick`, before anything moves, and its `PowerDraw` is added after the sinks.
- [x] **Step 4:** every quick test passes. A test of the shipped vessel that pinned a draw is changed only by the computer's own draw or the 11 MW, and each such change is read before it is made.
  Record the checkpoints again: every beat's `savedAtTick` is as it was.
- [x] **Step 5: commit** `feat: the computer's micro-cores are counted live, and it draws power by how busy it is`.

### Task 3: a batch waits for its micro-cores

**Files:** create `SimulationEngine.Cores.cs`. Modify `State/Orders.cs` (`Batch`), `SimulationEngine.Rooms.cs` (`StepRoom`, `StartRun`), `WorldSnapshot.cs` (`RoomWait`),
`RoomWaitTable.cs`, `RoomWaits.cs` (`Stood`), `WaitText.cs`, `StageIcons.cs`, `StandingWords.cs`, `State/Save/*`. Tests: new `Simulation/CoreLineTests.cs`;
`RoomWaitTableTests.cs`, `RoomWaitsTests.cs`, `WorldSaveTests.cs`, the wait text's tests.

**Interfaces, produced:** `Batch.AskedAtTick` (`long?`); `RoomWait.NoCores`, appended; `private bool MayStart(FacilityInstance room, Batch batch)`.

`MayStart`, the one algorithm here:

```
no computer, or batch.StartedLots > 0          -> yes
batch.AskedAtTick ??= now
the first in line is the built room whose batch has asked and not started, by (AskedAtTick, declaration order)
room is not the first in line                  -> no
working share fits in Capacity - InUse now     -> yes
no room is working                             -> yes, and the computer reads over 100%
otherwise                                      -> no
```

`StepRoom` asks it once `IsInRoom` holds and before `StartRun`; on a no it postpones the job with `PostponeReason.ComputeDeferred` and answers `NoCores`. `StartRun` clears `AskedAtTick`.

- [x] **Step 1: the failing tests**, on a `WorldBuilder` vessel of three factories and a computer that has room for two of them:
  - `ABatch_StartsOnlyWhenItsCoresAreFree`: the third waits, its material in the room, and starts the tick after one is let go.
  - `ARoom_KeepsItsCores_ForItsWholeBatch`, and `NoRunInHand_IsEverStoppedForCores` with a simulation set open in the state.
  - `WhoeverHasWaitedLongest_GoesFirst`: a facility declared earlier that asks later does not pass; two of one tick go in declaration order.
  - `OneRoom_MayAlwaysWork`: with a program longer than the computer, and with a simulation open over a small computer, orders still finish, one room at a time.
  - `ABatchLetGoWhileItWaits_LeavesTheLine`, by a hold and by a cancel: the next in line starts on the next tick.
  - `ThePassiveSource_NeverWaits`.
  - `ARoomThatWaits_SaysSo`: after a tick and after a command while paused, the wait is `NoCores`; its words are `WAITING FOR MICRO-CORES: NEEDS 4, 2.1 FREE`, with
    ` · A SIMULATION USES 8` while one is open, and `WAITING FOR MICRO-CORES: ANOTHER FACILITY IS FIRST` when enough is free.
  - `AWaitForCores_IsCountedAsThrottled`; TIME's words as decided above; an unbuilt slot whose unit's room waits reads `WAITING`, `NO MICRO-CORES FREE`.
  - Save: 500 ticks, a save, a load and 500 more equal 1,000, byte for byte, with a room waiting and a simulation open. `askedAtTick` is optional, and is refused by path on a
    batch with a run started, on a vessel with no computer, below 0 and past the save's tick.
- [x] **Step 2:** they fail. **Step 3: implement.** The table's row: `Throttled`, stops no help, `WAITING FOR MICRO-CORES`, `ExecutorStanding.Throttled`, `ComputeDeferred`. The icon's: `("facility", "computing")`, short word `MICRO-CORES`.
- [x] **Step 4:** every quick test passes. Tests over the finished vessel (`Shipped.StockedEngine` and its kin) may now finish later, since three rooms work at once: a new figure is
  taken only after the waits that explain it were read, and no assertion is loosened.
- [x] **Step 5: commit** `feat: a facility waits its turn when the computer has no micro-cores free for its batch`.

### Task 4: a simulation is opened and closed by command

**Files:** modify `Commands.cs`, `SimulationEngine.Commands.cs`, `SimulationEngine.Cores.cs`. Tests: new `Simulation/SimulationCommandTests.cs`.

**Interfaces, produced:** `public sealed record OpenSimulation : Command;` `public sealed record CloseSimulation : Command;`

- [x] **Step 1: the failing tests:**
  - `OpeningASimulation_TakesItsCoresAtOnce`, while paused too: the accepted command's snapshot shows them, and the next tick draws for them.
  - Refusals, each changing nothing: `This vessel has no computer.`; `A simulation is already open.`; `A simulation needs 8 micro-cores and 3.1 are free.`; and to close, `No simulation is open.`
  - `AnOpenSimulation_TakesNoGameTime`: nothing about it moves over 1,000 ticks but the draw.
  - `ClosingASimulation_LetsTheNextInLineStart`.
- [x] **Step 2:** they fail. **Step 3: implement**, each command checking first and ending in `AfterCommand()`. **Step 4:** every quick test passes.
- [x] **Step 5: commit** `feat: an open simulation keeps part of the computer busy until it is closed`.

### Task 5: play proves it, and the kernel's notes say it

**Files:** create `tests/Dimenship.Core.Tests/Orders/CoreWitness.cs`, `tests/Dimenship.ShellModel.Tests/ComputerSizeTests.cs`. Modify `RandomPlayer.cs`, `RandomPlayTests.cs`,
`src/Dimenship.Core/CLAUDE.md`, `dimenship/content/CLAUDE.md`, `docs/design/balance.md`.

- [x] **Step 1: the witness.** After every tick of random play it sums the use from content and the save's own fields, never asking `CoreUse`, and answers a fault when a batch started over the capacity while another room was
  working, when a room that asked later started before one that still waits, or when a room has waited and no room works. Break each rule once by hand to see it caught.
- [x] **Step 2: the player opens and closes a simulation**, on a `Random` of its own, so that no recorded seed's other actions move. A refusal changes nothing, as for every command. The gate asserts that the sessions
  between them opened one, were refused one and had a room wait for cores.
- [x] **Step 3: the sizing rule**, `TheFirstComputer_IsSizedByItsRule`: from the demo's last checkpoint, `F` is every built facility's `Cores` with its working share. It is 12,550 today. Then
  `capacity * 10 >= (F + max) * 11`, `capacity * 10 < (F + max) * 11 + 10_000` and `capacity < F + simulation + research`, with a message that gives the capacities allowed (22,605 to 23,604).
- [x] **Step 4: `NoBeatOfTheDemo_WaitsForCores`**: played through as the checkpoint tool plays it, no room ever reads `NoCores`, and the last checkpoint's tick is the one recorded before Task 1.
- [x] **Step 5: the unfinished vessel.** Every script in `tools/Dimenship.Replay/scripts/unfinished/` finishes its slot, under `attentive` and `relaxed`, run side by side.
- [x] **Step 6: the Medium tests**, in Release: `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"`.
- [x] **Step 7: the notes.** In the kernel's: a section *The computer* (`CoreUse` is the one sum, the line is the batches', one room may always work, a simulation is one fact), version 20 in *Save format*, the draw's place in the tick.
  In the content's: `computers.json`, `computing.model`, the two fields of a facility. In `balance.md`: the figures, their rule, and 11 MW.
- [x] **Step 8: commit** `test: random play holds the computer to its limit, and a rule sizes the first one`.

---

# Part 2: the screens

### Task 6: what the computer says

**Files:** create `SimulationGate.cs`, `BusyChart.cs`. Modify `ComputingReport.cs`, `ComputingServices.cs`, `SimulationWords.cs`, `TripLog.cs`, `InspectorModel.Facility.cs`. Tests: new
`SimulationGateTests.cs`, `BusyChartTests.cs`; `ComputingReportTests.cs`, `InspectorModelTests.cs`, the log's tests.

**Interfaces, produced:**

```csharp
public static class SimulationGate { public static ServiceHold? Hold(WorldSnapshot snapshot); }   // null: it may be pressed. An open simulation never holds another
public sealed class BusyChart : IParked       // the world's; whole numbers only
{
    public const int Bars = 60; public const long TicksPerBar = 10;
    public void Observe(long tick, long inUse, long capacity);     // what was in use since the last tick seen fills the ticks between
    public IReadOnlyList<int> Heights { get; }                     // permille of the capacity, oldest first, never over 1000
    public bool IsOver(int bar);
}
// ComputingReport: InUse "12.4", Capacity "23", CardUse "12.4 / 23", Percent, IsOver, Power "0.5", Facilities, Programs, Simulation, SimulationOpen, Services
// TripRow: bool SimulateBusy
```

- [x] **Step 1: the failing tests:**
  - The gate: held with `NEEDS 8, 3.1 FREE` and the tip `NEEDS 8 MICRO-CORES, 3.1 FREE. HOLD AN ORDER TO FREE SOME.`; null when free, and null while one is open though nothing is free.
  - The services: before any trip, `NO FIELD YET` comes before the micro-cores; while one is open Simulation reads `RUNNING` and its command is `CLOSE SIMULATION`; each says its need
    (`NEEDS 8 MICRO-CORES`), and Research stays `NOT INSTALLED`.
  - The report: `IN USE`, `12.4 / 23`, 53%; over capacity it says so and reads 104%; two reports of an unchanged vessel are equal, now by what their services hold.
  - The chart: a bar is the average of its ten ticks; a jump of 95 ticks leaves no gap; a paused tick seen again changes nothing; an earlier tick starts it afresh; it keeps 60 bars; no bar passes 1000, and `IsOver` says which would have.
  - The inspector: a built facility has `MICRO-CORES 5.25` and `PROGRAM 0.25`, a line none, and neither shows on a vessel with no computer.
  - The log: a row that offers a simulation is `SimulateBusy` while the gate holds.
- [x] **Step 2:** they fail. **Step 3: implement.** **Step 4:** every quick test passes, and a search of `src`, `tests` and `dimenship/scripts` for `PFLOPS` finds nothing.
- [x] **Step 5: commit** `feat: the computer says how busy it is, on what, and what a simulation still needs`.

### Task 7: the card, the panel and the chart

**Files:** create `BusyChartView.cs`. Modify `ComputingCard.cs`, `ComputingSection.cs`, `BaseGraphFocus.cs`, `ShellRoot.cs`.

- [x] **Step 1:** `ShellRoot._Process` gives `Parked.Get<BusyChart>()` each new snapshot, before the zones are handed it, so the chart fills whatever is on screen.
- [x] **Step 2:** `BusyChartView : Control` draws `Heights` as bars in the accent, one over capacity in `ShellPalette.StateWarn`, over the meters' trough, in no more than a row's height on the card. It redraws only when told the bars changed.
- [x] **Step 3: the card:** headline `IN USE`, then the chart with its percentage, `POWER`, and the two services. That is a header and four rows, which is all a cell has. If it outgrows the cell on screen, a `CardMeter` takes the chart's place, as the owner allowed.
- [x] **Step 4: the panel:** the tiles IN USE and POWER, the chart at 48 px, the rows `FACILITIES`, `PROGRAMS`, `SIMULATION`, then the services with their needs.
- [x] **Step 5:** `dotnet build dimenship/Dimenship.csproj`, then see it in the game: a new Sandbox, ×30 for ten game minutes, the card at three zooms, the panel, and paused.
- [x] **Step 6: commit** `feat: central computing shows how busy it is, over the last ten minutes`.

### Task 8: a simulation opens and closes the computer's work

**Files:** modify `ShellRoot.cs`, `ShellActions.cs`, `ComputingSection.cs`, `MissionReplayView.cs`, `MissionMonitorPanel.cs`, `EventLogPanel.cs`, `MissionMonitorModel.cs`. Tests: `MissionMonitorModelTests.cs`, `SimulationGateTests.cs`.

**Interfaces, produced:** `public static bool SimulationGate.IsForgotten(WorldSnapshot snapshot, bool setupOpen, bool playing)`: open in the kernel, and neither on screen nor parked. `ShellActions.SimulationClosed` (`Action`).

- [x] **Step 1: the failing test** `ASimulationNobodyShows_IsForgotten`: true only when the kernel has one open, no setup is up and none is playing.
- [x] **Step 2:** `OpenSimulation(MissionId?)` in `ShellRoot`, after its present checks, sends `new OpenSimulation()` unless one is open, and opens nothing on a refusal.
- [x] **Step 3:** `ShellRoot._Process` sends `new CloseSimulation()` when `IsForgotten`. Playing is the parked `MissionMonitorModel.Simulation`, which outlives its panel. No other place sends it.
- [x] **Step 4:** the panel's CLOSE SIMULATION is `SimulationClosed`: it closes the setup if one is up and calls `CloseReplay` on the parked model, and the panel redraws. The rule of Step 3 does the rest.
- [x] **Step 5:** the replay's SIMULATE is disabled while the gate holds, with its tip; CHANGE CREW never is. The log's link is the faint `SIMULATE · COMPUTER BUSY`, and a press on a link gone stale does nothing.
- [x] **Step 6: see it in the game**, on a vessel with a trip home: simulate, run, change crew, close by each of the four ways, simulate while paused, and jump a demo beat with one playing. After each, the card's figure is back.
  A save made with one open is loaded: it is closed within a frame.
- [x] **Step 7: commit** `feat: a simulation keeps the computer busy from SIMULATE until the player closes it`.

### Task 9: the documents, and the last checks

- [x] **Step 1:** `docs/design/game-design.md` (§5.9, §5.12, the glossary, a revision note), `docs/design/programming.md` (§7.2 and its note), the header notes of the two specs this one replaces parts of, and the shell's and the shell model's `CLAUDE.md`.
  `docs/README.md` if a status changes. This plan's status, with an *As built*.
- [x] **Step 2:** every quick and Medium test, the Godot assembly, and `git diff --exit-code dimenship/demo/checkpoints` after recording them once more.
- [x] **Step 3:** the exported build's `--verify-checkpoints`, and one rehearsal, which reports no finding.
- [ ] **Step 4:** the Slow tests of the kernel, in the background, before the merge: the change touches rooms and the save.
- [x] **Step 5:** one independent review of the whole branch against the spec, its findings fixed.
- [x] **Step 6: commit** `docs: the design documents and the notes say what the computer is and what it costs`. Issues #141 and #15 are commented on when the work is merged, with the owner's word.

Another branch, `claude/simplify-wave-1`, reworks parts of the kernel. Whichever is merged second takes on the other.
