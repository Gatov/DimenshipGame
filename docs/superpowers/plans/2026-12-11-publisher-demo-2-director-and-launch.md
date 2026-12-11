# Publisher Demo, Plan 2: Mission Lifecycle, Launch Control and the Demo Director — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built

**Goal:** A mission prepares, flies out, works, flies home and unloads, and can be called back
while it prepares. A player can load, launch, cancel and unload a Launch Pad from the inspector. A
DEMO entry on the start screen runs the publisher demo's beats over the real vessel as flat glass
briefings whose objectives tick themselves from the snapshot.

**Architecture:**
- **Kernel.** The kernel replaces Plan 1's single span with the owner's lifecycle (spec D13). A
  site authors `transitTicks` and `workTicks`, and preparation is one kernel constant.
  - The saved `Mission.ArrivesAtTick` becomes "the tick the current timed phase ends", so the save
    stays version 4 with no new field.
  - A `CancelExpedition` command (C0) calls a craft back while it prepares.
- **Presentation.** Two read projections in `Core/Presentation` give the shell what a pad needs:
  its missions, under way and last finished, and the orders that load and unload it.
- **ShellModel.** The demo director is a model in `Dimenship.ShellModel`, tested against the
  shipped vessel. It holds beats, objectives as predicates over a snapshot, latched ticks, and the
  briefing, tracking and finished stages.
- **Godot.** The Godot layer adds the pad controls, the flat briefing surface (panel, plate,
  tracker) and the DEMO entry.

**Tech Stack:**
- C# / .NET 8, NUnit 4.5.1.
- `Dimenship.Core`, `Dimenship.ShellModel` and the Godot project (`Godot.NET.Sdk/4.7.1`).

**Spec:** `docs/superpowers/specs/2026-12-11-publisher-demo-design.md`. This plan implements
Decisions 1 (the beats, flat), 3 (flat: no tilt, no laser draw; those are Plan 6), 10 and 13. Plan 1
(`2026-12-11-publisher-demo-1-expeditions.md`) holds the roadmap.

## Global Constraints

- **Kernel rules apply.**
  - No Godot and no `float`/`double` in `Dimenship.Core`. Integers only; one tick is one second.
  - Every command validates before it mutates. A refusal is an `ArgumentException` whose message
    carries no parameter suffix (no `nameof` argument).
  - An accepted command rebuilds the snapshot.
  - Anything that leaves free stock beside a claim calls `AllocateFree`, and a cancel is an
    arrival.
- **Enums are appended, never inserted:** `MissionPhase` gains `Unloading` then `Cancelled` after
  `Lost`, and `EventCode` gains `ExpeditionCancelled`.
- **Save stays version 4.** No DTO field is added or renamed. No released build has written a
  mission, so the reinterpretation of `arrivesAtTick` needs no upgrader. Say so in the doc comment.
- **Missions are pure functions of site and what was sent** (P6). `RngStream` stays 0, and there
  is no damage or loss.
- **Every mission is kept;** nothing trims the ledger. Views show the mission under way plus the
  last finished one per pad (D13).
- **Shell rules:**
  - No hard-coded colour, size or spacing: everything comes from `ShellPalette`, and new controls
    are themed in `ShellTheme`.
  - Labels use the named styles (`ShellTheme.Text(text, style)`). A reading sets
    `ShellTheme.Value`, and a sentence sets `ShellTheme.Prose`.
  - Every command goes through `ShellActions.Execute`. A refusal is worded by `Labels.Refusal`.
  - Controls are built once and refreshed per snapshot. Whatever the kernel would refuse is left to
    its refusal, never re-derived to disable a button.
- **D10:** the director, beat list and texts run only from the DEMO entry, never in NEW CAMPAIGN.
- **Owner's text:** the intro, the lawyer's words and the fragment's sentence are the owner's to
  write. Every story string ships as a placeholder that starts `[PLACEHOLDER]`.
- **House style:**
  - Test names are sentences with underscores. Doc comments say *why* and name the failure they
    prevent.
  - Commit subjects start `feat:` / `test:` / `docs:` followed by a lowercase sentence, with a prose
    body. Every commit ends with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Work on branch `claude/publisher-demo-2`.

## Review Focus

1. **Cancel the tick the craft leaves.** Cancel is allowed only in `Preparing`. A craft launched
   at tick T leaves at the start of tick T + `LaunchPreparationTicks`. A cancel issued after
   `Advance(LaunchPreparationTicks - 1)` succeeds, and one issued after
   `Advance(LaunchPreparationTicks)` is refused. Both are pinned in Task 3.
2. **The cancel window at speed.** Preparation lasts 10 sim seconds, which is a third of a second
   at ×30. The controls must show CANCEL from the same snapshot that shows PREPARING; a separate
   timer would lag behind it. Task 7's control reads the phase from the snapshot alone.
3. **An objective that comes true and goes false again.** "The bot is on the pad" turns false the
   moment the bot launches. Ticks latch for the life of a beat, or the checklist unticks itself
   in front of the publisher. This is pinned in Task 5.
4. **A pad selected while its mission lands.** The pad controls refresh on every snapshot. The
   site picker keeps the player's choice across refreshes, and is never rebuilt from the
   catalog each time (a rebuilt `OptionButton` loses its selection). This is pinned by Task 7's
   manual check.
5. **UNLOAD while the bot is home.** Unload moves everything the selected site does not require,
   so the bot stays on the pad for a relaunch (beat 7). When nothing is left to move, UNLOAD
   orders nothing rather than queueing a transfer of zero, which the kernel refuses. This is
   pinned in Task 4.

---

### Task 1: A site authors its transit time and its work time

**Files:**
- Modify:
  - `src/Dimenship.Core/Content/Archetypes.cs` (`StratumDefinition`)
  - `src/Dimenship.Core/Content/Json/ContentFiles.cs` (`StratumDto`)
  - `src/Dimenship.Core/Content/JsonContentSource.cs` (`LinkStrata`)
  - `src/Dimenship.Core/Simulation/SimulationEngine.Expeditions.cs` (`Launch`)
  - `dimenship/content/catalog/strata.json`
- Test:
  - `tests/Dimenship.Core.Tests/Content/ContentLoaderTests.cs`
  - `tests/Dimenship.Core.Tests/Content/WorkpieceLoaderTests.cs` (fixture)
  - `tests/Dimenship.Core.Tests/WorldBuilder.cs`
  - `tests/Dimenship.Core.Tests/Simulation/ShippedExpeditionTests.cs`

**Interfaces:**
- Produces:
  - `StratumDefinition(StratumId Id, string Label, MissionKind Kind, IReadOnlyList<ItemAmount> Requires, IReadOnlyList<ItemAmount> Yields, long TransitTicks, long WorkTicks, long EnergyCost, long HazardPermille)`.
    `TravelTicks` is gone.
  - `WorldBuilder.Stratum(StratumId, MissionKind, IReadOnlyList<ItemAmount> requires, IReadOnlyList<ItemAmount> yields, long transitTicks, long workTicks)`.

- [ ] **Step 1: Write the failing tests.**
  - In `ContentLoaderTests`, the site template writes `transitTicks` and `workTicks` in place of
    `travelTicks`.
  - `AStratum_WithoutTransitTicks_IsRejected`: the error is at `strata[0].transitTicks`.
  - `AStratum_WithoutWorkTicks_IsRejected`: the same, for `workTicks`.
  - `AStratum_WithZeroWorkTicks_IsRejected`.
  - `AStratum_StillNamingTravelTicks_IsRejectedAsAnUnknownField`.
  - In `ShippedExpeditionTests`, the catalog tests assert:
    - The rift: `TransitTicks` 60, `WorkTicks` 360.
    - The archive: 90 and 480.
    - `TheWorkAtEachSite_IsTheTripsLongestPhase`: `WorkTicks > TransitTicks` for every stratum.

- [ ] **Step 2: Run and watch them fail**

  Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~Stratum|FullyQualifiedName~Shipped"`
  Expected: build errors on `TransitTicks`/`WorkTicks`.

- [ ] **Step 3: Implement.**
  - Both fields go through `Positive(...)`, as `travelTicks` did.
  - Rewrite the `StratumDefinition` doc to cover:
    - Transit is one leg and is flown both ways.
    - Work is the longest phase, by design and not by rule.
    - Preparation is the pad's, not the site's (Task 2).
  - Change the `strata.json` values to the ones above, and rewrite its `notes` to match.
  - `Launch` sets `ArrivesAtTick = now + 2 * TransitTicks + WorkTicks` until Task 2 replaces it.
    The single-span behaviour holds for one commit.
  - The full-loop test advances `2 * 60 + 360` in place of `600`.

- [ ] **Step 4: Run the kernel suite**

  Run: `dotnet test tests/Dimenship.Core.Tests`
  Expected: all pass.

- [ ] **Step 5: Commit:** `feat: a site authors how long the craft flies and how long it works`

### Task 2: A mission prepares, flies out, works, flies home and unloads

**Files:**
- Modify:
  - `src/Dimenship.Core/State/StateIds.cs` (`MissionPhase`: append `Unloading`; rewrite the docs
    to drop the interim meanings)
  - `src/Dimenship.Core/State/Ledgers.cs` (`Mission.ArrivesAtTick` doc; `IsAway` becomes
    `IsUnderWay`)
  - `src/Dimenship.Core/Simulation/SimulationEngine.Expeditions.cs`
  - `src/Dimenship.Core/Simulation/StorageMath.cs` (`ReturningVolume` reads `IsUnderWay`)
  - `src/Dimenship.Core/Simulation/SimulationEngine.cs` (the `Tick` call is renamed)
  - `src/Dimenship.Core/Simulation/WorldSnapshot.cs` and `SnapshotBuilder.cs` (`MissionState`)
- Test:
  - `tests/Dimenship.Core.Tests/Simulation/ExpeditionTests.cs`
  - `SnapshotBuilderTests.cs`
  - `tests/Dimenship.Core.Tests/State/WorldSaveTests.cs`
  - `ShippedExpeditionTests.cs`

**Interfaces:**
- Consumes: Task 1's `TransitTicks`, `WorkTicks`.
- Produces:
  - `public const long LaunchPreparationTicks = 10;` on `SimulationEngine`.
  - `MissionPhase` order: `Preparing, Outbound, Working, Inbound, Delivered, Lost, Unloading`.
  - `Mission.IsUnderWay => Phase is Preparing or Outbound or Working or Inbound or Unloading`.
  - `MissionState(MissionId Id, StratumId Site, ExecutorId Dock, MissionKind Kind, MissionPhase Phase, long DepartedAtTick, long? PhaseEndsAtTick, IReadOnlyList<ItemAmount> Manifest, StorageId Destination)`.
    `PhaseEndsAtTick` is null in `Unloading`, `Delivered`, `Lost` and (after Task 3) `Cancelled`.

- [ ] **Step 1: Write the failing tests.** These go in `ExpeditionTests`, on a WorldBuilder site
  with transit 10 and work 30, and P = `LaunchPreparationTicks`:
  - `ALaunch_StartsPreparing_AndEndsPreparationAfterTheConstant`. After the launch, the phase is
    `Preparing` and `ArrivesAtTick == launchTick + P`.
  - `AMission_PassesThroughEveryTimedPhase_OnItsTick`. The phase is:
    - after `Advance(P)`: `Outbound`;
    - after a further 10: `Working`;
    - after a further 30: `Inbound`;
    - after a further 10: `Delivered`, with the cargo landed.
    - Assert `ArrivesAtTick` at each step: `+10`, `+30`, `+10`.
  - `AReturnWithNoRoom_WaitsInUnloading_NotInbound`. This is the existing no-room test,
    re-expected.
  - `APad_WithAMissionPreparingOrWorking_RefusesASecondLaunch`.
  - `SnapshotBuilderTests`: `PhaseEndsAtTick` equals `ArrivesAtTick` while timed, and is null once
    `Delivered`.
  - `WorldSaveTests`: `AnExpeditionAway_SurvivesASave_AndReturnsOnTheSameTick`. Save mid-`Working`,
    and the reload reaches `Delivered` on the same tick as the unbroken run.
  - `ShippedExpeditionTests`: the full loop advances `P + 2*60 + 360`.

- [ ] **Step 2: Run and watch them fail**

  Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~Expedition|FullyQualifiedName~SnapshotBuilder|FullyQualifiedName~WorldSave"`
  Expected: failures, or build errors on `IsUnderWay`/`PhaseEndsAtTick`.

- [ ] **Step 3: Implement.**
  - `Launch` records `Phase = Preparing` and `ArrivesAtTick = now + LaunchPreparationTicks`, and
    still withdraws at launch: the bots are aboard the craft.
  - `ReturnExpeditions` becomes `AdvanceExpeditions`, at the same tick placement. Each mission that
    is under way and whose `ArrivesAtTick <= now` steps one phase:
    - `Preparing` becomes `Outbound`, with `ArrivesAtTick += TransitTicks`.
    - `Outbound` becomes `Working`, with `+= WorkTicks`.
    - `Working` becomes `Inbound`, with `+= TransitTicks`.
    - `Inbound` becomes `Unloading`, and the landing is attempted the same tick.
    - `Unloading` keeps the Plan 1 landing: whole or not at all, `AllocateFree`, `Delivered`,
      `ExpeditionReturned`.
  - Read the stratum only at a transition, so the stored tick is the one truth. A content edit
    reaches a mission in flight at its next phase.
  - Rewrite the doc comments of `MissionPhase`, `Mission.ArrivesAtTick` ("the tick the current
    timed phase ends; the saved name predates the lifecycle") and `IsUnderWay`. The reservation and
    the "already has an expedition away" guard now cover `Preparing` and `Unloading` too, which is
    what makes the cancel in Task 3 always fit.
  - No per-phase event. The snapshot carries the phase, and the journal stays at two lines per
    trip. This is ruled in the spec's builder list.

- [ ] **Step 4: Run all four suites**

  Run: `dotnet test DimenshipGame.sln`
  Expected: all pass. `dotnet build dimenship/Dimenship.csproj` must also build with 0 errors.

- [ ] **Step 5: Commit:** `feat: a mission prepares, flies out, works, flies home and unloads`

### Task 3: A launch can be called back while it prepares

**Files:**
- Modify:
  - `src/Dimenship.Core/Simulation/Commands.cs`
  - `SimulationEngine.Commands.cs` (`Dispatch`)
  - `SimulationEngine.Expeditions.cs`
  - `src/Dimenship.Core/Simulation/Ids.cs` (`EventCode.ExpeditionCancelled`, appended)
  - `StateIds.cs` (`MissionPhase.Cancelled`, appended)
  - `dimenship/scripts/ui/panels/EventLogPanel.cs` (tag)
- Test: `tests/Dimenship.Core.Tests/Simulation/ExpeditionTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record CancelExpedition(MissionId Mission) : Command;`
  - `public void CancelExpedition(MissionId mission)` on the engine.
  - `MissionPhase.Cancelled`.
  - `EventCode.ExpeditionCancelled`: category Logistics, data `{mission}`.

- [ ] **Step 1: Write the failing tests.**
  - `ACancel_WhilePreparing_PutsTheBotsBackInThePadsHold_AndFreesThePad`. The manifest is back as
    free stock, the phase is `Cancelled`, a relaunch is accepted, `ExpeditionCancelled` was emitted,
    and `ClaimInvariantViolations()` is empty.
  - `ACancel_OnTheLastTickOfPreparation_IsAccepted`: cancel after `Advance(P - 1)`.
  - `ACancel_OnceTheCraftHasLeft_IsRefused_AndNothingChanges`: cancel after `Advance(P)`. The reason
    is `"The craft to {site label} has left; only a craft still preparing can be called back."`,
    and the mission count and phase are unchanged.
  - `ACancel_OfNoSuchMission_IsRefused`: reason `"No mission {id}."`.
  - `ACancel_OfAFinishedMission_IsRefused`: the same reason as one that has left.
  - `ACancelledMission_IsKept_AndHoldsNoRoom`: it is still in the ledger, and `ReturningVolume`
    no longer counts it.
  - `ACancel_OffersTheBotsToOutstandingClaims`: a plan waiting on the bot item at the pad's hold
    receives it.

- [ ] **Step 2: Run and watch them fail**

  Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~ExpeditionTests"`
  Expected: build errors on `CancelExpedition`.

- [ ] **Step 3: Implement** `RequireCancellable` (every check first), then the mutation:
  1. Deposit the manifest into `Destination`.
  2. Set `Cancelled`.
  3. Emit the event.
  4. Call `AllocateFree` per item.
  5. Rebuild the snapshot.

  The cancel also checks `StorageMath.Fits(Destination, Manifest)` and refuses with
  `"'{pad}' has no room to take the bots back."`. Task 2's reservation makes that unreachable;
  the check is the net. In `EventLogPanel`, the tag is `CANCL` in `ShellPalette.TextPrimary`.

- [ ] **Step 4: Run all four suites and the Godot build**

  Run: `dotnet test DimenshipGame.sln` then `dotnet build dimenship/Dimenship.csproj`
  Expected: all pass; 0 errors.

- [ ] **Step 5: Commit:** `feat: a launch can be called back while the craft prepares`

### Task 4: A pad's missions and cargo, read for the shell

**Files:**
- Create:
  - `src/Dimenship.Core/Presentation/PadMissions.cs`
  - `src/Dimenship.Core/Presentation/PadCargo.cs`
- Test:
  - `tests/Dimenship.Core.Tests/Presentation/PadMissionsTests.cs`
  - `tests/Dimenship.Core.Tests/Presentation/PadCargoTests.cs`

**Interfaces:**
- Consumes: `MissionState` (Task 2).
- Produces:
  - `public sealed record PadMissions(MissionState? UnderWay, MissionState? LastFinished)` with
    `static PadMissions For(WorldSnapshot snapshot, ExecutorId dock)`.
    - `UnderWay` is the pad's one mission under way.
    - `LastFinished` is its latest `Delivered` or `Cancelled` mission, by ledger order.
    - The projection holds D13's filter, so no view writes it twice.
  - `public static class PadCargo`:
    - `static IReadOnlyList<ItemAmount> Shortfall(WorldSnapshot snapshot, StratumDefinition site, StorageId padHold)`:
      for each summed requirement, what the pad's free stock (`Amount - Held`) lacks, omitting
      zeros.
    - `static IReadOnlyList<OrderGoal> Load(WorldSnapshot snapshot, StratumDefinition site, StorageId padHold)`:
      one `OrderGoal(shortfall, padHold)` per shortfall item. A plan makes what the hold lacks and
      carries the rest, through the planner's own rules.
    - `static IReadOnlyList<QueueTask> Unload(WorldSnapshot snapshot, Scenario scenario, StorageId padHold, StratumDefinition? keepFor)`:
      one hand-queued `Transfer(item, free, padHold, scenario.Hold)` per item with free stock
      greater than 0 that `keepFor` does not require. It runs on the first built scenario route
      from `padHold` to `scenario.Hold`. With no such route, or nothing to move, it returns an
      empty list.

- [ ] **Step 1: Write the failing tests.** These run on `Shipped.Engine()`, driven to the state
  under test through `Execute`:
  - `ANewCampaignsPad_HasNoMissions`.
  - `APadsMissionUnderWay_IsListed_AndAFinishedOneIsLast`: launch, deliver, relaunch. `UnderWay`
    is the second mission and `LastFinished` is the first.
  - `ACancelledMission_CountsAsFinished`.
  - `TheOtherPadsMissions_AreNotListed`.
  - `Load_OnAnEmptyPad_OrdersTheSitesBotToThePadsHold`: one goal, extraction_bot 1000, destination
    `dock_a_hold`.
  - `Load_WithTheBotAlreadyFreeOnThePad_OrdersNothing`.
  - `Unload_AfterTheRiftReturns_MovesTheMatterMix_AndKeepsTheBotForTheSite`: one task on
    `dock_a_return`, `matter_mix` 80000, from `dock_a_hold` to `resource_storage`. It is accepted
    by `Execute`, and after advancing, the hold has gained 80000.
  - `Unload_WithNothingToMove_QueuesNothing`.

- [ ] **Step 2: Run and watch them fail**

  Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~Pad"`
  Expected: build errors.

- [ ] **Step 3: Implement** both classes, with doc comments in the register of
  `ConstructionOrder` / `StockLocations`. Each says why it is a projection thrown away and not
  state, and why the unload keeps the site's requirements: beat 7 relaunches without a reload.

- [ ] **Step 4: Run the kernel suite**

  Run: `dotnet test tests/Dimenship.Core.Tests`
  Expected: all pass.

- [ ] **Step 5: Commit:** `feat: the shell can read a pad's missions and the orders that load and unload it`

### Task 5: A director walks beats whose objectives tick themselves

**Files:**
- Create:
  - `src/Dimenship.ShellModel/Demo/Beat.cs`
  - `src/Dimenship.ShellModel/Demo/DemoDirector.cs`
- Test: `tests/Dimenship.ShellModel.Tests/DemoDirectorTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record Objective(string Text, Func<WorldSnapshot, bool> Done);`
  - `public enum BeatKind { Plate, Directive }`
  - `public sealed record Beat(string Id, BeatKind Kind, string Kicker, string Title, IReadOnlyList<string> Body, IReadOnlyList<Objective> Objectives, string? Hint, string? ArtNote);`
  - `public enum DirectorStage { Briefing, Tracking, Finished }`
  - `public sealed class DemoDirector`, constructed as `DemoDirector(IReadOnlyList<Beat> beats)`.
    Its members:
    - `int Index`, `Beat Current`, `DirectorStage Stage`, `bool HintShown`.
    - `IReadOnlyList<bool> Ticks`: latched, one per objective of `Current`.
    - `void Acknowledge()`, `void ShowHint()`.
    - `bool Observe(WorldSnapshot snapshot)`: true when it advanced a beat.

- [ ] **Step 1: Write the failing tests.** These use a three-beat list (a plate, a directive with
  two objectives over a flag the test flips, a plate) and a snapshot from any shipped engine. The
  predicates read a captured variable, not the snapshot.
  - `ADirector_OpensOnTheFirstBeat_Briefing`.
  - `AcknowledgingAPlate_MovesToTheNextBeatsBriefing`.
  - `AcknowledgingADirective_StartsTrackingIt_AndDoesNotAdvance`.
  - `ObjectivesMet_WhileBriefing_DoNotAdvance_UntilAcknowledged`.
  - `AnObjective_OnceSeenDone_StaysTicked_EvenWhenItTurnsFalse`: the latch.
  - `TheLastObjectiveTicking_AdvancesToTheNextBeat_AndClearsTheTicksAndTheHint`.
  - `AcknowledgingTheLastBeat_Finishes_AndFurtherCallsChangeNothing`.
  - `AnEmptyBeatList_IsRefusedAtConstruction`: `ArgumentException`.

- [ ] **Step 2: Run and watch them fail**

  Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~DemoDirector"`
  Expected: build errors.

- [ ] **Step 3: Implement.** `Observe` latches every objective of `Current` in every stage, but
  advances only from `Tracking`. A briefing is read before anything is counted done, which is what
  keeps a beat from vanishing as it opens. The doc comment says the director is durable (D5): it
  becomes the tutorial and campaign director, and only the beat list is the demo's.

- [ ] **Step 4: Run the ShellModel suite**

  Run: `dotnet test tests/Dimenship.ShellModel.Tests`
  Expected: all pass, `ShellModelAssemblyTests` included (no Godot reference).

- [ ] **Step 5: Commit:** `feat: a director walks beats whose objectives tick themselves from the snapshot`

### Task 6: The publisher demo's beats, playable on the shipped vessel

**Files:**
- Create: `src/Dimenship.ShellModel/Demo/PublisherDemo.cs`
- Test: `tests/Dimenship.ShellModel.Tests/PublisherDemoTests.cs`

**Interfaces:**
- Consumes: Task 5's types, Task 4's `PadMissions`.
- Produces: `public static class PublisherDemo { public static IReadOnlyList<Beat> Beats { get; } }`.
  The ids it names are strings carried here, as `PowerCard`'s are: `dock_a`, `dock_a_hold`,
  `extraction_bot`, `evidence_bot`, `shallow_rift`, `native_archive` and `matter_mix`.

The beats, by id, kind and objectives. Body text is one or two plain sentences, and the hints name
the control to use.

| Id | Kind | Title | Objectives (done when) |
|---|---|---|---|
| `intro` | Plate | — | none. Body is `[PLACEHOLDER]` intro lines; ArtNote "intro silhouettes" |
| `build_pad` | Directive | Build the first Launch Pad | "Launch Pad 1 is built": `dock_a` `Built` |
| `extraction_bot` | Directive | Assemble an extraction bot | "An extraction bot is aboard": any storage's `extraction_bot` Amount ≥ 1000, or any mission's manifest carries one |
| `rift` | Directive | Send it to the Shallow Rift | "The bot is on Launch Pad 1": `dock_a_hold` holds ≥ 1000 · "Launched to the Shallow Rift": a mission at `shallow_rift` exists · "The craft is home": that mission is `Delivered` · "The Matter Mix is in the hold": a delivered rift mission and `dock_a_hold` `matter_mix` Amount 0 |
| `lawyer` | Plate | — | none. `[PLACEHOLDER]`; ArtNote "the lawyer's portrait" |
| `evidence_bot` | Directive | Assemble an evidence bot | "An evidence bot is aboard" (as for the extraction bot) |
| `program` | Directive | Program it | none. Body `[PLAN 3] The Programs view opens on the evidence bot's plan.` |
| `archive` | Directive | Recover the evidence | "The evidence bot is on Launch Pad 1" · "Launched to the Native Strata Archive" · "The craft is home" |
| `evidence` | Plate | — | none. `[PLACEHOLDER]` fragment; ArtNote "the evidence plate" |

Kickers read `DIRECTIVE {n}` for directives, numbered from 1, and are empty for plates.

- [ ] **Step 1: Write the failing tests.**
  - `TheDemo_HasTheSpecsNineBeats_InOrder`: the ids above.
  - `EveryStoryString_IsMarkedAPlaceholder_UntilTheOwnerWritesIt`: every plate's body line starts
    with `[PLACEHOLDER]`.
  - `TheDemo_PlaysThroughOnTheShippedVessel`. This drives a `Vessel` engine with only the
    commands the shell can issue (`Execute` of a `ConstructionOrder` goal, `PadCargo.Load`,
    `LaunchExpedition`, `PadCargo.Unload`), advancing between them. It calls `Observe` after every
    command and every advance, and `Acknowledge` whenever `Stage == Briefing`. The test asserts the
    director reaches `Finished` within `Units.TicksPerHour * 2` ticks, and that each directive
    advanced only after its last objective ticked.

- [ ] **Step 2: Run and watch them fail**

  Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~PublisherDemo"`
  Expected: build errors.

- [ ] **Step 3: Implement** `PublisherDemo.Beats`. The doc comment says it is the one
  demo-specific part of the director (D5, D10), and that Plan 3 adds the program and the debrief to
  `program` and `archive`.

- [ ] **Step 4: Run the ShellModel suite**

  Run: `dotnet test tests/Dimenship.ShellModel.Tests`
  Expected: all pass.

- [ ] **Step 5: Commit:** `feat: the publisher demo's beats play through on the shipped vessel`

### Task 7: A Launch Pad is loaded, launched, called back and unloaded from the inspector

**Files:**
- Create: `dimenship/scripts/ui/panels/PadControls.cs`. Its `.uid` sidecar is written by the
  Godot editor when the project is next opened (the manual check opens it). Commit it then, and
  never write one by hand.
- Modify:
  - `dimenship/scripts/ui/panels/FacilityInspectorPanel.cs` (mount the controls for a built
    `MissionDock`)
  - `dimenship/scripts/ui/focus/ExecutorCard.cs` (the pad's detail line)
  - `dimenship/scripts/ui/Labels.cs` (`Labels.Phase(MissionPhase)`)

**Interfaces:**
- Consumes: `PadMissions`, `PadCargo` (Task 4), `CancelExpedition` (Task 3), `LaunchExpedition`.
- Produces:
  - `public static string Phase(MissionPhase phase)` in `Labels`: `PREPARING`, `OUTBOUND`,
    `WORKING`, `INBOUND`, `UNLOADING`, `DELIVERED`, `CANCELLED`, `LOST`.
  - `PadControls : VBoxContainer`, built once:
    - `PadControls(ShellContext context)`.
    - `void Refresh(WorldSnapshot snapshot, ExecutorId dock, StorageId padHold)`.

The control layout:

```
MISSION   SHALLOW RIFT · WORKING · 4:12 LEFT        (or NONE)
LAST      SHALLOW RIFT · DELIVERED                  (hidden if none)
SITE      [Shallow Rift ▾]
[LOAD EXTRACTION BOT]  [LAUNCH]  [CANCEL]  [UNLOAD TO HOLD]
<refusal sentence, StateFault, Prose>
```

- [ ] **Step 1: Implement `Labels.Phase`.**

- [ ] **Step 2: Implement `PadControls`.**
  - **Site picker.** The picker lists the catalog's strata in declaration order and is filled
    once. The selection is kept across refreshes.
  - **Which buttons show.**
    - `LOAD {bot label}` shows while there is no mission under way and `PadCargo.Shortfall` is
      not empty.
    - `LAUNCH` shows while there is no mission under way.
    - `CANCEL` shows only while `UnderWay.Phase == Preparing`.
    - `UNLOAD TO HOLD` shows while there is no mission under way and `PadCargo.Unload` is not
      empty, with `keepFor` set to the selected site.
  - **Button actions.**
    - LOAD executes each `OrderGoal`.
    - LAUNCH executes `LaunchExpedition(dock, site)`.
    - CANCEL executes `CancelExpedition(UnderWay.Id)`.
    - UNLOAD executes each `QueueTask`.
  - **Refusals.** A `CommandRefused` writes `Labels.Refusal(refused)` under the buttons. The
    sentence clears when the selection or the snapshot's mission changes.
  - **Time left.** It is `PhaseEndsAtTick - snapshot.Tick`, shown in m:ss.
  - **Styles.** Rows use the inspector's `Row` look: caption style, with readings in
    `ShellTheme.Value`.

- [ ] **Step 3: Wire the inspector and the card.**
  - **Inspector.** In `FacilityInspectorPanel.Executor`, a built facility of type `MissionDock`
    shows the `PadControls` instance below the rows. It is a child built in `_Ready`, hidden
    otherwise, and never rebuilt.
  - **Card.** In `ExecutorCard`, a built `MissionDock` with a mission under way writes
    `{SITE} · {PHASE}` on its detail line in place of `MISSION DOCK · {setup}`.

- [ ] **Step 4: Build.**

  Run: `dotnet build dimenship/Dimenship.csproj` then `dotnet test DimenshipGame.sln`
  Expected: 0 warnings, 0 errors; all suites pass.

- [ ] **Step 5: Manual check (owner, in Godot).** On NEW CAMPAIGN:
  1. Build Launch Pad 1.
  2. Select it.
  3. LOAD EXTRACTION BOT. A plan appears, and the bot arrives on the pad.
  4. LAUNCH. The card reads `SHALLOW RIFT · PREPARING`, and CANCEL shows at ×1.
  5. Let it run home.
  6. UNLOAD TO HOLD. Matter Mix rides `dock_a_return` into the hold.
  7. Launch again, then CANCEL inside 10 s at ×1. The bot is back.
  8. A second LAUNCH while away is not offered.

  Throughout, the site picker keeps its choice.

- [ ] **Step 6: Commit:** `feat: a launch pad is loaded, launched, called back and unloaded from the inspector`

### Task 8: The flat briefing surface

**Files:**
- Create, in `dimenship/scripts/ui/demo/`, each with its `.uid` once the editor writes it (as in
  Task 7):
  - `DemoOverlay.cs`
  - `BriefingPanel.cs`
  - `StoryPlate.cs`
  - `ObjectiveTracker.cs`
- Modify: `dimenship/scripts/ui/ShellTheme.cs`, adding a `Briefing` pane style from the existing
  glass vocabulary, if no existing one fits.

**Interfaces:**
- Consumes: `DemoDirector`, `Beat`, `DirectorStage` (Task 5), `PublisherDemo.Beats` (Task 6).
- Produces: `public sealed partial class DemoOverlay : Control`, constructed as
  `DemoOverlay(ShellActions actions, IReadOnlyList<Beat> beats)`, with
  `void Deliver(WorldSnapshot snapshot)`.

- [ ] **Step 1: Implement the three views and the overlay.**
  - **Briefing.** `Briefing` with a `Directive` beat shows `BriefingPanel`:
    - It is flat glass, bottom-centre, about 40% of the shell's width, over a dimming scrim.
    - It shows the kicker with the sim clock (`DIRECTIVE 2 · T+00:07:30`), the title, the body
      (Prose) and the objective checklist (✓ or ○ per `Ticks`).
    - It has a HINT button, which reveals the hint, and an ACKNOWLEDGE button.
  - **Plate.** `Briefing` with a `Plate` beat shows `StoryPlate`:
    - The shell is covered by a full-rect backdrop in an existing deep background colour.
    - It shows the body lines centred, a framed box reading `ART: {ArtNote}` as the placeholder,
      and CONTINUE.
  - **Tracker.** `Tracking` shows `ObjectiveTracker`, a compact top-right glass box with the title
    and checklist. It takes no input, and the shell stays fully usable.
  - **Finished.** `Finished` frees the overlay.
  - **Accelerators.** `ShellActions.Suspended` is true while a panel or plate is up, and false
    while tracking.
  - **Deliver.** `Deliver` calls `Observe`. When the stage or the beat changed, it swaps the view;
    otherwise it only refreshes the ticks and the clock.
  - **Colours.** All of them come from `ShellPalette` (`Projection` for the art placeholder
    frame), and fonts come from the named styles.

- [ ] **Step 2: Build**

  Run: `dotnet build dimenship/Dimenship.csproj`
  Expected: 0 warnings, 0 errors.

- [ ] **Step 3: Commit:** `feat: a demo beat is briefed on flat glass and tracked in the corner`

### Task 9: The DEMO entry boots the director over the real vessel

**Files:**
- Create: `dimenship/scripts/ui/demo/DemoSession.cs`, plus its `.uid` once the editor writes it.
- Modify: `dimenship/scripts/StartScreen.cs`, `dimenship/scripts/ui/ShellRoot.cs`.

**Interfaces:**
- Consumes: `DemoOverlay` (Task 8).
- Produces: `public static class DemoSession`, with `static void Request()` and
  `static bool TakeRequest()`. `TakeRequest` reads the flag and clears it, so NEW CAMPAIGN after a
  demo is an ordinary campaign.

- [ ] **Step 1: Implement.**
  - **Start screen.** `StartScreen._Ready` adds a `DEMO` button after Play, in code, matching
    Play's size flags. Pressing it calls `DemoSession.Request()` and changes to `Shell.tscn`, as
    Play does.
  - **Shell.** `ShellRoot._Ready`, after `ApplyLayout()`, calls
    `if (DemoSession.TakeRequest()) AddChild(_demo = new DemoOverlay(_actions, PublisherDemo.Beats))`.
    `_Process` passes each new snapshot to `_demo?.Deliver(snapshot)` beside the zones.
  - **Speed.** The demo opens paused like any campaign, and the presenter starts time (Plan 4 adds
    the fast-forward).

- [ ] **Step 2: Build and test**

  Run: `dotnet build dimenship/Dimenship.csproj` then `dotnet test DimenshipGame.sln`
  Expected: 0 errors; all suites pass.

- [ ] **Step 3: Manual check (owner, in Godot).**
  1. DEMO plays the nine beats end to end with the inspector controls.
  2. Each directive's checklist ticks itself, and none unticks.
  3. Accelerators are dead under a panel and live while tracking.
  4. Back on the start screen, PLAY opens a campaign with no overlay.

- [ ] **Step 4: Commit:** `feat: the start screen's demo entry plays the beats over the real vessel`

### Task 10: The record is straight

**Files:**
- Modify:
  - `CLAUDE.md`
  - `docs/superpowers/specs/2026-12-11-publisher-demo-design.md`
  - this plan

- [ ] **Step 1: Update CLAUDE.md.**
  - Replace the expedition Gotchas' "interim meaning" paragraph with the built lifecycle:
    - the phases, with `Unloading` and `Cancelled` appended;
    - `LaunchPreparationTicks`;
    - `ArrivesAtTick` as the end of the current timed phase;
    - cancel only while preparing, always fitting because of the reservation;
    - `IsUnderWay`.
  - Add `PadMissions` and `PadCargo` to the `Presentation/` row.
  - Add the `Demo/` director to the ShellModel paragraph, and `scripts/ui/demo/` to the Godot
    layout.
  - Add a one-line note on the DEMO entry and D10.
  - Update the `strata.json` note to `transitTicks` / `workTicks`.
- [ ] **Step 2: Update the spec.** In D13, mark the lifecycle as built. In the builder list, record:
  - the preparation constant is 10;
  - no per-phase event is emitted;
  - `Cancelled` is a phase.
- [ ] **Step 3: Set this plan's** `Status: Built`.
- [ ] **Step 4: Run every check:** `dotnet test DimenshipGame.sln`, the Godot build, and the
  own-content replay against master, where each build reads its own content
  (`C:/Users/gmvov/AppData/Local/Temp/claude/s/909556268590/scratchpad/replay-own-content.sh`; if the
  scratchpad was cleared, rebuild it from `tools/replay-diff.sh` with each worktree's own
  `dimenship/content`). The code-only variant cannot run here: master's `strata.json` still names
  `travelTicks`, which this branch's loader refuses.
  Expected: all suites pass; 0 errors; every script identical, or differing only in the final
  save hash, with the cause named in the PR. No script launches a mission.
- [ ] **Step 5: Commit:** `docs: the record says how a mission flies and how the demo is directed`
