# Publisher Demo, Plan 1: Expeditions and Bot Content — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built

**Goal:** A Launch Pad can send an expedition to a site and get it back: the launch takes the site's
requirements out of the pad's hold, and the return, a set number of ticks later, puts back what
went out plus what the site yields. Two bots and two sites ship as content.

**Architecture:** The kernel already declares and saves `Mission` / `MissionLedger` and
`StratumDefinition` without using them. This plan fills them in rather than adding state: a
`LaunchExpedition` command (C0, validates before it mutates), a return phase at the start of the
tick, missions on the snapshot, and two fields on a stratum (`kind`, `requires`). Because the
mission DTOs are already in save version 4, **no save version bump is needed**. That corrects
Decision 7 of the spec, which assumed one. Content adds two bot items, their factory recipes and
the first two entries in `strata.json`.

**Tech Stack:** C# / .NET 8, NUnit 4.5.1, `Dimenship.Core` only. No Godot change except that the
Godot assembly must still compile.

**Spec:** `docs/superpowers/specs/2026-12-11-publisher-demo-design.md` (Decisions 5, 6, 7).

## Roadmap: the six plans of the demo

Only Plan 1 is written in full here. Each later plan is written when the one before it lands, against
the code as it then stands. Weeks are from the spec's budget.

| Plan | Contents | Spec | Weeks |
|---|---|---|---|
| **1. Expeditions and bot content** (this) | Kernel expedition, sites, bot items and recipes | D5–7 | 1.5 + 0.25 |
| 2. Demo director, flat briefings, launch control | The mission lifecycle in the kernel (D13: preparing with cancel, outbound, working, inbound, unloading; per-site transit and work times), demo entry on the start screen, beat list, a flat glass panel with objectives ticked from the snapshot, a launch control on the pad with its cancel, the mission view's "under way plus last finished per pad" filter, the unload transfer, story plates with placeholder art | D1, D3 (flat), D10, D13 | 1.5 + 0.5 |
| 3. Bots and programs in the mocks | Loadout presets whose cost equals the recipe, ASSEMBLE places the real order; the mission domain in the Programs mock, the evidence bot's preset, the outcome resolver, the debrief trace panel | D8, D11 | 2.0 |
| 4. Presenter kit and export | Checkpoint saves shipped in the build and a load path, beat jump / reset / fast-forward through `ShellActions`, a Windows export run on the owner's laptop. **Week 4 gate: a rough end-to-end run on that laptop.** | D4, D9, D12 | 1.0 |
| 5. Mission animation player and art | The timeline player, two scenes, three timelines, all line art (intro, lawyer, evidence plate, bot frames), site durations tuned to the animations | D3, D12 | 2.5 |
| 6. Glass polish and rehearsal | Perspective rise, laser draw, pace (fast later panels, click to finish), rehearsal, the fallback video | D3, anti-goals | 1.0 |

The cut order in the spec applies across plans 5 and 6.

## Global Constraints

- **The kernel's rules apply.** No Godot and no `float`/`double` in `Dimenship.Core`; integers
  only; quantities in milli-units; one tick is one second.
- **Determinism.** Declaration order is the contract: missions are processed in ledger order, and
  a mission draws no random number (`RngStream` stays `0`, per the review's P6: a mission is a pure
  function of site and what was sent).
- **Every command validates before it mutates** and refuses with `ArgumentException` (which
  `Execute` turns into `CommandRefused`). An accepted command leaves a fresh snapshot.
- **Anything that can leave free stock beside an outstanding claim calls `AllocateFree`**: a
  return is an arrival.
- **A launch takes free stock only** (`SimulationEngine.Free`), as commissioning does.
- **Material is never dropped**: a return that does not fit waits whole (GDD §5.10).
- Enums are appended, never inserted (`EventCode`).
- Test names are sentences with underscores between clauses. Doc comments explain *why* and name
  the failure they prevent, in the register of the surrounding file.
- Commit subjects: `feat:` / `test:` / `docs:` plus a lowercase declarative sentence; prose bodies;
  end every commit with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Work on branch `claude/publisher-demo`.

## Review Focus

1. **A launch from a pad whose bot is still held for the plan that delivered it.** Expect a
   refusal that names the shortage, not a launch that takes claimed stock. *(Task 3 test
   `ALaunch_TakesFreeStockOnly_SoStockHeldForAPlanIsRefused`.)*
2. **A return into a pad hold that filled up while the expedition was away.** Expect it to wait
   whole, read `Inbound`, and land the tick room appears, with nothing partially deposited.
   *(Task 4 test `AReturnThatDoesNotFit_WaitsInbound_AndLandsWhole_WhenRoomAppears`.)*
3. **A save taken mid-expedition.** Expect the load to resume it and return on the same tick as an
   unbroken run. *(Task 7 test `AnExpeditionAway_SurvivesASave_AndReturnsOnTheSameTick`.)*
4. **A save naming a site, pad or item the catalog lost.** Expect drift reported by path, never
   a mission silently dropped. *(Task 7 test `AMissionNamingASiteTheCatalogLost_IsReportedAsDrift`.)*
5. **A second launch from a pad already away, or launched again on its return tick.** Expect a
   refusal while away, and acceptance once `Delivered`. *(Task 3 test
   `ALaunch_IsRefused_WhileThePadHasAnExpeditionAway` and Task 4 test
   `APad_CanLaunchAgain_OnceItsExpeditionIsDelivered`.)*

---

### Task 1: A site declares its kind and what it needs

**Files:**
- Modify: `src/Dimenship.Core/Content/Archetypes.cs` (`StratumDefinition`, ~line 123)
- Modify: `src/Dimenship.Core/Content/Json/ContentFiles.cs` (`StratumDto`, ~line 244)
- Modify: `src/Dimenship.Core/Content/JsonContentSource.cs` (`LinkStrata`, ~line 557; add a `MissionKinds` table beside `FacilityTypes`, ~line 48)
- Modify: `src/Dimenship.Core/Content/ContentCatalog.cs` (add `Stratum(StratumId)` lookup)
- Modify: `tests/Dimenship.Core.Tests/WorldBuilder.cs` (add `Stratum(...)`; `Catalog()` passes the list)
- Modify: `tests/Dimenship.Core.Tests/Content/WorkpieceLoaderTests.cs:125` (fixture gains the two new fields, so it still breaks exactly one thing)
- Test: `tests/Dimenship.Core.Tests/Content/ContentLoaderTests.cs`

**Interfaces:**
- Produces:
  - `StratumDefinition(StratumId Id, string Label, MissionKind Kind, IReadOnlyList<ItemAmount> Requires, IReadOnlyList<ItemAmount> Yields, long TravelTicks, long EnergyCost, long HazardPermille)`. `MissionKind` is the existing `Dimenship.Core.State.MissionKind`.
  - `ContentCatalog.Stratum(StratumId id) : StratumDefinition?`
  - `WorldBuilder.Stratum(StratumId id, MissionKind kind, IReadOnlyList<ItemAmount> requires, IReadOnlyList<ItemAmount> yields, long travelTicks) : WorldBuilder` (energy and hazard 0)
  - JSON: `"kind"` is required, one of `"mining"`, `"scavenging"`, `"investigation"`. `"requires"` is a required array (it may be empty) of item amounts.

- [ ] **Step 1: Write the failing loader tests** in `ContentLoaderTests.cs`, each from `ContentTree.Valid()` with one stratum written and one thing broken:

```csharp
[Test]
public void AStratum_LoadsItsKind_AndWhatItRequires()
{
    var result = ContentTree.Valid().Write(ContentTree.Strata, Site("\"kind\": \"mining\"", Requires)).Load();
    Assert.That(result.Errors, Is.Empty, Report(result));
    var site = result.Catalog!.Stratum(new StratumId("shelf"))!;
    Assert.That(site.Kind, Is.EqualTo(MissionKind.Mining));
    Assert.That(site.Requires, Is.EqualTo(new[] { new ItemAmount(new ItemId("ore"), 1000) }));
}

[Test]
public void AStratumWithoutAKind_IsRejected() { /* "kind" omitted → an error at strata[0].kind */ }

[Test]
public void AStratumKindThatIsNotAMissionKind_IsRejected_NamingTheKnownOnes() { /* "kind": "raid" → message contains "mining, scavenging, investigation" */ }

[Test]
public void AStratumWithoutRequires_IsRejected() { /* "requires" omitted → an error at strata[0].requires */ }

[Test]
public void AStratumRequiringAWorkpiece_IsRejected() { /* requires a workpiece → message contains "is a workpiece" */ }
```

`Site(...)` is a small local helper that writes one stratum `shelf` with travel 10, energy 0 and
hazard 0, using an item id the minimal tree already declares. Use that item in place of `ore` if
the tree names it differently.

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~ContentLoaderTests.AStratum"`
Expected: FAIL to compile (`Kind` / `Requires` / `Stratum` not defined).

- [ ] **Step 3: Implement.** Add `Kind` and `Requires` to the DTO and the record, and
  `MissionKindOf(...)` mirroring `FacilityTypeOf`. Link `requires` as `yields` is linked, and
  apply the workpiece check the yields already get (~line 328) to `Requires` too. In the doc
  comment on `StratumDefinition`, replace "shipped empty" with what the demo uses it for. Say
  that `TravelTicks` is the whole round trip, and that `EnergyCost` and `HazardPermille` are
  **deliberately unread**: P6 forbids per-attempt rolls, and the energy model has no stored
  energy to spend. Update `WorldBuilder.Catalog()` to pass the strata list, and add the two
  fields to the workpiece fixture.

- [ ] **Step 4: Run the content suites**

Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~Content"`
Expected: PASS, including `ShippedCatalogTests` (the shipped `strata.json` is still empty).

- [ ] **Step 5: Commit** — `feat: a site says what kind of mission it is and what it must be sent`

---

### Task 2: A storage can say whether several amounts fit at once

**Files:**
- Modify: `src/Dimenship.Core/Simulation/StorageMath.cs`
- Test: `tests/Dimenship.Core.Tests/Simulation/StorageMathTests.cs`

**Interfaces:**
- Produces: `StorageMath.Fits(StorageId storage, IReadOnlyList<ItemAmount> amounts) : bool`.
  It is true only if every item is accepted there (`_acceptance.Accepts`), the storage is known,
  and occupied volume plus the sum of `VolumeOf` for each amount is no more than
  `StorageArchetype.FullVolume`. Amounts of the same item are summed before volume is taken, so
  rounding matches one deposit of the total.

- [ ] **Step 1: Write the failing tests** (via `Collaborators.Over(world)`):
  - `Fits_IsTrue_WhenTheAmountsTogetherFillTheStorageExactly`. Two items, each half the volume of
    an empty storage, return `true`.
  - `Fits_IsFalse_WhenEachFitsAloneButNotTogether`. Each amount alone has `Room`, but together
    they are over. Returns `false`, and `Room` for each is still positive.
  - `Fits_IsFalse_ForAWorkpieceTheStorageDoesNotAccept`.
  - `Fits_IsFalse_ForAStorageTheVesselDoesNotHave`.
- [ ] **Step 2: Run and see them fail.** Run `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~StorageMathTests.Fits"`. Expected: compile failure.
- [ ] **Step 3: Implement `Fits`**, with a doc comment naming the failure it prevents: depositing
  the part of a return that fits and losing the rest.
- [ ] **Step 4: Run the same command.** Expected: PASS.
- [ ] **Step 5: Commit** — `feat: storage math can tell whether a whole return fits`

---

### Task 3: A pad launches an expedition

**Files:**
- Create: `src/Dimenship.Core/Simulation/SimulationEngine.Expeditions.cs` (the tenth partial, by concern)
- Modify: `src/Dimenship.Core/Simulation/Commands.cs` (add the record)
- Modify: `src/Dimenship.Core/Simulation/SimulationEngine.Commands.cs` (`Dispatch` case)
- Modify: `src/Dimenship.Core/Simulation/Ids.cs` (append `EventCode.ExpeditionLaunched`, `EventCode.ExpeditionReturned`)
- Test: create `tests/Dimenship.Core.Tests/Simulation/ExpeditionTests.cs`

**Interfaces:**
- Consumes: `ContentCatalog.Stratum`, `WorldBuilder.Stratum` (Task 1).
- Produces:
  - `public sealed record LaunchExpedition(ExecutorId Dock, StratumId Site) : Command;`
  - `public MissionId SimulationEngine.Launch(ExecutorId dock, StratumId site)`. It is public,
    like the other command methods, for the kernel suite. It rebuilds the snapshot.
  - `Dispatch` returns `CommandAccepted(command, null, [])`. The mission is read off the snapshot
    (Task 5) or `State.Missions`.
  - The mission recorded: `Id` minted, `Target = site`, `Kind = site.Kind`,
    `Phase = MissionPhase.Outbound`, `Dock = dock`, `Group` empty (bots are items until robots are
    designed), `DepartedAtTick = now`, `ArrivesAtTick = now + site.TravelTicks`,
    `Manifest = site.Requires`, `Destination = the dock's LocalStorage`, `ForPlan = null`,
    `RngStream = 0`.
  - Event: `ExpeditionLaunched`, category `Logistics`, subject the dock id, data `{ "mission": id }`.

Refusals, checked in this order, every one before anything changes. The sentences are fixed, and
names go through `WorldState.NameOf`:

| Condition | Sentence |
|---|---|
| no facility with that id | `No facility '{dock}' aboard.` |
| its archetype's type is not `FacilityType.MissionDock` | `'{name}' is not a launch pad.` |
| not `Built` | `'{name}' is not built yet.` |
| no such site in the catalog | `No site '{site}' in the catalog.` |
| a mission on this dock is `Outbound` or `Inbound` | `'{name}' already has an expedition away.` |
| for the first requirement short of `Free(local storage, item)` | `'{name}' has {Units.Format(free)} {item label} free to send; the site needs {Units.Format(need)}.` |

- [ ] **Step 1: Write the failing tests** in `ExpeditionTests.cs`. The fixture is a `WorldBuilder`
  with item `bot` (hold capacity 1,000,000) and `ore`; storages `hold` and `pad_hold` (full hold,
  with `bot` 1000 in it); `Producer(Pad, FacilityType.MissionDock, null, storage: PadHold)`; and
  `Stratum(Rift, MissionKind.Mining, requires: [bot 1000], yields: [ore 500], travelTicks: 10)`.
  - `ALaunch_TakesTheSitesRequirementsFromThePadsHold_AndRecordsAnOutboundMission`. After
    `Execute(new LaunchExpedition(Pad, Rift))`: accepted; `Available(PadHold, bot) == 0`; one
    mission with `Phase == Outbound`, `ArrivesAtTick == tick + 10`, `Manifest == [bot 1000]`,
    `Destination == PadHold`; an `ExpeditionLaunched` event with subject `pad`.
  - `ALaunch_IsRefused_AndChangesNothing_WhenThePadIsNotBuilt`
  - `ALaunch_IsRefused_ForAFacilityThatIsNotALaunchPad`
  - `ALaunch_IsRefused_ForASiteTheCatalogDoesNotHave`
  - `ALaunch_IsRefused_WhenThePadHoldsTooLittle_NamingTheShortage`. The message contains the
    item label and both quantities.
  - `ALaunch_IsRefused_WhileThePadHasAnExpeditionAway`
  - `ALaunch_TakesFreeStockOnly_SoStockHeldForAPlanIsRefused`. Seed a holding with
    `State.Claims.Change(plan, PadHold, bot, 1000)` on a recorded plan. Refused, and the stock is
    untouched.

  Every refusal test asserts `result is CommandRefused`, the exact sentence, that
  `State.Missions.Missions` is empty, that the pad stock is unchanged, and that the snapshot is the
  same reference as before.
- [ ] **Step 2: Run and see them fail.** Run `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~ExpeditionTests"`. Expected: compile failure.
- [ ] **Step 3: Implement** `RequireLaunchable(dock, site)` (validation only), then `Launch`.
  `Launch` calls it, withdraws each requirement, records the mission, emits the event and rebuilds
  the snapshot. Add the `Dispatch` case. The file's leading doc comment says what an expedition is
  for the demo and that the far side of a launch (what happens at the site) is deliberately
  authored outside the kernel (spec D6).
- [ ] **Step 4: Run the same filter.** Expected: PASS.
- [ ] **Step 5: Commit** — `feat: a launch pad sends an expedition, taking what the site needs from its hold`

---

### Task 4: An expedition comes back

**Files:**
- Modify: `src/Dimenship.Core/Simulation/SimulationEngine.Expeditions.cs`
- Modify: `src/Dimenship.Core/Simulation/SimulationEngine.cs` (`Tick`: one call, and a comment on why it is placed there)
- Test: `tests/Dimenship.Core.Tests/Simulation/ExpeditionTests.cs`

**Interfaces:**
- Consumes: `StorageMath.Fits` (Task 2), `Launch` (Task 3).
- Produces: `private void ReturnExpeditions()`, called in `Tick` **after the standing-draw loops
  and before the transport loop**. Placement rule, to write into the comment and into CLAUDE.md
  (Task 8): *a return is an unload, and unloading comes first, for the reason a belt unloads before
  it advances. Cargo landing this tick can be picked up by an outbound line this same tick.*
  - For each mission in ledger order whose phase is `Outbound` or `Inbound` and whose
    `ArrivesAtTick <= now`: compute the cargo as `Manifest` followed by the site's `Yields`. If
    `Fits(Destination, cargo)`, deposit every amount, set `Delivered`, emit `ExpeditionReturned`
    (category `Logistics`, subject the dock, data `{ "mission": id }`), and call
    `AllocateFree(Destination, item)` for each item. Otherwise set `Inbound` and deposit nothing.
  - A site the catalog no longer has cannot occur here: load reports it as drift (Task 7).

- [ ] **Step 1: Write the failing tests:**
  - `AnExpedition_Returns_OnItsArrivalTick_WithWhatItTookAndWhatTheSiteYields`. Launch at tick
    `t`, then `Advance(9)`: still `Outbound`, and the pad holds no `ore`. `Advance(1)`: `Delivered`;
    `Available(PadHold, bot) == 1000`, `Available(PadHold, ore) == 500`; one `ExpeditionReturned`.
  - `AReturnThatDoesNotFit_WaitsInbound_AndLandsWhole_WhenRoomAppears`. Give the pad hold a
    capacity where `ore 500` plus `bot 1000` does not fit while a filler item is present. At
    arrival the phase is `Inbound`, nothing was deposited and no event fired. Withdraw the filler
    through a line or a direct `Withdraw` in the fixture, advance 1, and the cargo is `Delivered`
    whole.
  - `ReturnedCargo_IsPickedUpByAnOutboundLine_TheTickItLands`. A transport `pad_out` from
    `pad_hold` to `hold` has a queued transfer of `ore`. On the arrival tick,
    `TransportExecutorState.Parcels` for `pad_out` is non-empty.
  - `AReturn_LeavesNoClaimShortWhileFreeStockSitsBesideIt`. Record a plan that holds a claim for
    `ore` at the pad hold. After the return, `engine.ClaimInvariantViolations()` is empty.
  - `APad_CanLaunchAgain_OnceItsExpeditionIsDelivered`. On the return tick, a second
    `LaunchExpedition` is accepted.
- [ ] **Step 2: Run and see them fail.** Run `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~ExpeditionTests"`. Expected: the new tests FAIL; the Task 3 tests still pass.
- [ ] **Step 3: Implement `ReturnExpeditions`** and the `Tick` call.
- [ ] **Step 4: Run the whole kernel suite.** Run `dotnet test tests/Dimenship.Core.Tests`.
  Expected: PASS. No existing world has a mission, so every existing test is untouched.
- [ ] **Step 5: Commit** — `feat: an expedition returns on its tick with its cargo, and waits whole if the pad is full`

---

### Task 5: The snapshot shows missions

**Files:**
- Modify: `src/Dimenship.Core/Simulation/WorldSnapshot.cs`
- Modify: `src/Dimenship.Core/Simulation/SnapshotBuilder.cs` (~line 196)
- Test: `tests/Dimenship.Core.Tests/Simulation/SnapshotBuilderTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record MissionState(MissionId Id, StratumId Site, ExecutorId Dock, MissionKind Kind, MissionPhase Phase, long DepartedAtTick, long ArrivesAtTick, IReadOnlyList<ItemAmount> Manifest, StorageId Destination);`
  - `WorldSnapshot` gains `IReadOnlyList<MissionState> Missions` as its **last** parameter, in
    ledger order, delivered missions included (the shell's director reads "delivered" off it).

- [ ] **Step 1: Write the failing test** `TheSnapshot_ListsEveryMission_InLedgerOrder_WithItsPhase`.
  Launch, advance to the return, and assert `Snapshot.Missions` has one entry whose `Phase` goes
  from `Outbound` to `Delivered`, and whose fields match `State.Missions.Missions[0]`.
- [ ] **Step 2: Run and see it fail.** Run `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~SnapshotBuilderTests"`. Expected: compile failure.
- [ ] **Step 3: Implement.** `SnapshotBuilder` is the only place a `WorldSnapshot` is constructed.
- [ ] **Step 4: Run all four suites and build the Godot assembly.**
  Run: `dotnet test DimenshipGame.sln` (or the four `tests/` projects if the Godot SDK is unavailable), then `dotnet build dimenship/Dimenship.csproj`.
  Expected: PASS, including `EveryValueTheSnapshotShows_ComesFromTheCatalogAndTheState`, and the
  Godot assembly compiles.
- [ ] **Step 5: Commit** — `feat: the snapshot shows every expedition and where it stands`

---

### Task 6: Two bots and two sites ship

**Files:**
- Modify: `dimenship/content/catalog/items.json`, `schematics.json`, `strata.json` (and its `notes`)
- Modify: `dimenship/content/scenarios/default_vessel.json` (`unlockedSchematics`)
- Modify: `tests/Dimenship.Core.Tests/Content/DefaultVessel.cs` (constants)
- Test: create `tests/Dimenship.Core.Tests/Simulation/ShippedExpeditionTests.cs`

**Interfaces:**
- Produces (content ids the later plans name):

| Kind | Id | Values |
|---|---|---|
| item | `extraction_bot` | label "Extraction Bot", `holdCapacity` 200000, `workpiece` false |
| item | `evidence_bot` | label "Evidence Bot", `holdCapacity` 200000, `workpiece` false |
| schematic | `assemble_extraction_bot` | output `extraction_bot` 1000; inputs `basic_metals` 2000; effort 1600; energy 4800; `factory` |
| schematic | `assemble_evidence_bot` | output `evidence_bot` 1000; inputs `basic_metals` 3000; effort 2400; energy 7200; `factory` |
| stratum | `shallow_rift` | "Shallow Rift", `mining`, requires `extraction_bot` 1000, yields `matter_mix` 80000, `travelTicks` 600, energy 0, hazard 0 |
| stratum | `native_archive` | "Native Strata Archive", `investigation`, requires `evidence_bot` 1000, yields `[]`, `travelTicks` 900, energy 0, hazard 0 |

  - Volume check, to keep in the content notes: in a 25-permille dock buffer, one bot is 20% of
    the volume and 80,000 Matter Mix is 64%. A whole return therefore fits an otherwise empty pad
    hold.
  - The inputs are Basic Metals only, as `assemble_dock_unit`'s are, so a bot is one factory run
    from the opening stock and never a recursive expansion of the chain. The travel ticks are
    placeholders that Plan 5 retunes to the animations.
  - `DefaultVessel` gains `ExtractionBot`, `EvidenceBot`, `AssembleExtractionBot`,
    `AssembleEvidenceBot`, `ShallowRift`, `NativeArchive`.

- [ ] **Step 1: Write the failing shipped test**
  `FromANewCampaign_TheFirstPadABotAndTheShallowRift_BringMatterMixHome`. On `Shipped.Engine()`:
  1. Execute the dock's `ConstructionOrder.For(...)` as an `OrderGoal`. Advance one tick at a time
     until `dock_a` is `Built`.
  2. Execute `OrderGoal(new ItemAmount(ExtractionBot, 1000), DockAHold)`. Advance until
     `Free(DockAHold, ExtractionBot) == 1000`.
  3. Execute `LaunchExpedition(DockA, ShallowRift)` and assert it is accepted.
  4. Advance 600 ticks and assert the mission is `Delivered`, the pad holds the bot, and the
     pad's Matter Mix has risen by 80,000.

  Bound the whole thing at 3,600 ticks (one operational hour), and write the tick counts of steps
  1 and 2 to `TestContext.Out`, because Plan 5 tunes pace from them.
  Add `TheArchiveSite_NeedsTheEvidenceBot_AndYieldsNothing`, which loads only and asserts the
  catalog values.
- [ ] **Step 2: Run and see them fail.** Run `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~ShippedExpeditionTests"`. Expected: FAIL (unknown ids).
- [ ] **Step 3: Edit the content** as tabled. Give each new entry a `notes` that says why. Rewrite
  `strata.json`'s file-level `notes` so it no longer says the file is empty.
- [ ] **Step 4: Run every suite.** Run `dotnet test tests/Dimenship.Core.Tests`, `tests/Dimenship.ShellModel.Tests` and `tests/Dimenship.Replay.Tests`.
  Expected: PASS. A shipped test that counts items, schematics or the build list (for example
  `ItemTiersTests`, `ComposerTargets`) may need its expected list extended. Extend it, and say so
  in the commit body. Never loosen an assertion to make it pass.
- [ ] **Step 5: Commit** — `feat: two bots and two sites ship, so the first pad has somewhere to go`

---

### Task 7: Expeditions survive a save, and drift is reported

**Files:**
- Modify: `src/Dimenship.Core/State/Save/WorldSave.cs` (`CheckDrift`, ~line 1373)
- Test: `tests/Dimenship.Core.Tests/State/WorldSaveTests.cs` (incl. `Populated()`, ~line 983)

**Interfaces:**
- Consumes: shipped ids (Task 6), `Launch` (Task 3).
- Produces: drift errors at `missions.missions[{i}].target` (`no site '{x}' in the catalog loaded.`), `.dock` (no such facility), `.destination` (no such storage), and `.manifest[{j}].item` (no such item), in the wording of the neighbouring checks.

- [ ] **Step 1: Write the failing tests:**
  - `AnExpeditionAway_SurvivesASave_AndReturnsOnTheSameTick`. Build a shipped engine that has
    launched to `shallow_rift` (reuse a helper that builds the pad and the bot the way Task 6 does,
    or seed the pad's `Built` flag and stock in state directly, as `Populated()` does for its
    robot). Save at 300 ticks after launch, load, advance 300; it must equal advancing 600
    straight, by `Describe` and by `WorldSave.Write` bytes.
  - `AMissionNamingASiteTheCatalogLost_IsReportedAsDrift`. Rewrite the saved target to
    `"gone_site"`. `Read` reports `missions.missions[0].target`.
  - In `Populated()`, add one `Mission` to the state, as it already adds a robot and an alert, and
    add the guard `Assert.That(shapes, Has.Member("state.missions.missions[].manifest[].item"), "the fixture has no mission");` to `EveryFieldTheSaveWrites_IsReportedWhenMissing_UnlessTheStateHoldsItAsOptional`.
- [ ] **Step 2: Run and see them fail.** Run `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~WorldSaveTests"`. Expected: the drift test FAILS (nothing reports), and the field walk may now name mission fields. Each of those must already be read through `SaveFields`; the restore at ~line 1044 does so. If one is not, fix the read, not the test.
- [ ] **Step 3: Implement the four drift checks.**
- [ ] **Step 4: Run the same filter, then the whole suite.** Expected: PASS.
- [ ] **Step 5: Commit** — `feat: an expedition away survives a save, and a lost site is reported as drift`

---

### Task 8: The record is straight

**Files:**
- Modify: `CLAUDE.md`
- Modify: `docs/superpowers/specs/2026-12-11-publisher-demo-design.md` (Decision 7)
- Modify: this plan's `Status:` line

- [ ] **Step 1: Run the behaviour check**

Run: `tools/replay-diff.sh master` (about five minutes).
Expected: exit 0. If reports differ, the cause must be the new catalog entries (for example a
resource table that lists every item). Confirm that by reading the diff, and record it in the
commit body. A difference in any tick count or hash of a pre-existing script is a regression, so
stop and fix it.

- [ ] **Step 2: Update CLAUDE.md.**
  - The Simulation row of the layout table: ten partial files, `.Expeditions` among them.
  - The determinism contract: the tick order becomes *returns, transport, commissioning,
    production*, with the reason from Task 4.
  - A Gotchas entry: an expedition takes free stock only; a return waits whole; `EnergyCost` and
    `HazardPermille` are unread on purpose; `RngStream` stays 0; bots are items until robots are
    designed.
  - "Designed but not built": `strata.json` is no longer empty.
- [ ] **Step 3: Correct the spec.** Decision 7 no longer bumps the save version. Say why: the
  mission ledger was already in version 4.
- [ ] **Step 4: Set `Status: Built`** on this plan.
- [ ] **Step 5: Commit** — `docs: the record says how an expedition fits the tick and the save`
