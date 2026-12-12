# Space Mining Bot Implementation Plan

Status: Draft

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The extraction bot becomes a space miner: a mining site's work is a whole number of sorties the kernel derives, and the Rift trip shows the Funnel bot flying, cutting, collecting and unloading that many times among asteroids.

**Architecture:** One pure value, `SiteWork`, derived from a site and the launching pad's craft hold, is the single answer to "how long is the work, how many sorties, what lands". The engine, `StorageMath`, the snapshot (`MissionState.Work`) and the shell all read it; nothing new is saved. The shell lays the sorties out from the same value (`DemoTimelines.Rift(SiteWork)`), poses the bot with a flip-and-burn profile in integer permille, and `MissionAnimation` draws the rotation, plume, laser and spall.

**Tech Stack:** C# / .NET 8, NUnit 4.5.1, Godot 4.7.1 (.NET), hand-written SVG line art.

**Spec:** `docs/superpowers/specs/2026-12-12-space-mining-bot-design.md` (with the chosen frame draft beside it, `2026-12-12-space-mining-bot-funnel-draft.svg`).

## Why

The owner's bot is a space miner, and every piece of the current one reads as a ground rover. The
sorties are real so that the animation can never show a count or an amount the kernel would not.

## Global Constraints

- No `float` or `double` anywhere in `Dimenship.Core`; integers only, quantities in milli-units, ratios in permille.
- Nothing new in a save; `SiteWork` is a function of the catalog and the mission's pad. Saves stay version 4.
- A Rift trip stays exactly **210 ticks** (10 + 2 × 20 + 4 × 40); the recorded checkpoints must not change.
- Shipped values: Rift `sortie` = `{ "load": 20000, "ticks": 40 }`, yields `matter_mix` 80000; `mission_dock.craftHold` = `100000`; `MaxSorties` = 8.
- Enums are appended, never inserted (`TimelineEventKind` gains `Fly`, `Cut`, `Collect`, `Unload` after `Return`).
- All SVG stays inside the traceable subset (CLAUDE.md, DEMO bullet). A scene sidecar's `canvas` equals its SVG `viewBox`.
- No colour literal in the shell; every colour comes from `ShellPalette`.
- Commit subjects: `feat:` / `test:` / `docs:` / `refactor:` + a lowercase declarative sentence about behaviour; bodies are prose; end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Art quality bar: every new or redrawn SVG is rendered (cyan on dark, as the console projects it) and looked at before it is committed. The Funnel draft is the fidelity floor.

## Review Focus

- **A site that names both `workTicks` and `sortie`, or neither** — the loader must refuse it by name, never pick one. (Task 1 tests.)
- **A craft hold smaller than the site's amount** — the trip shortens to fewer sorties and lands only the hold's worth; the launch room check uses that amount, not the raw yield. (Task 1 test `ACraftHoldBelowTheAmount_...`.)
- **A sortie count that does not divide 1000** (3, 6, 7) — the header's sortie number and the animation's slot must change on the same moment. (Task 2 and Task 3 tests on `SiteWork.SlotStart` / `SortieAt`.)
- **A pause, F8 or speed change mid-flight** — the bot must stand exactly where the pose says; nothing in the pose may read a clock. (Task 3 test: `StagePose.At` is a pure function, same moment same pose.)
- **A test-built dock with no craft hold** (`WorldBuilder`) — the kernel treats a missing hold as uncapped, so every existing expedition test is unchanged. (Task 1 test.)

---

### Task 1: Sortie work in content and the kernel

**Files:**
- Create: `src/Dimenship.Core/Content/SiteWork.cs`
- Modify: `src/Dimenship.Core/Content/Archetypes.cs` (`StratumDefinition`, `FacilityArchetype`)
- Modify: `src/Dimenship.Core/Content/Json/ContentFiles.cs` (`StratumDto`, facility DTO, new `SortieDto`)
- Modify: `src/Dimenship.Core/Content/JsonContentSource.cs` (`LinkStrata`, facility linking ~425-466)
- Modify: `src/Dimenship.Core/Simulation/SimulationEngine.Expeditions.cs` (`RequireLaunchable`, `AdvanceExpeditions`)
- Modify: `src/Dimenship.Core/Simulation/StorageMath.cs` (`ReturnCargo`)
- Modify: `src/Dimenship.Core/Simulation/WorldSnapshot.cs` (`MissionState`), `SnapshotBuilder.cs` (~217)
- Modify: `src/Dimenship.ShellModel/Missions/TripClock.cs`, `dimenship/scripts/ui/missions/MissionAnimation.cs:374` (compile only)
- Modify: `dimenship/content/catalog/strata.json`, `dimenship/content/catalog/facilities.json` (and both files' `notes`)
- Modify: `tests/Dimenship.Core.Tests/WorldBuilder.cs`
- Test: `tests/Dimenship.Core.Tests/Content/SiteWorkTests.cs` (new), `Content/ContentLoaderTests.cs`, `Simulation/ExpeditionTests.cs`, `Simulation/ShippedExpeditionTests.cs`, `Simulation/SnapshotBuilderTests.cs`, `tests/Dimenship.ShellModel.Tests/TripClockTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record SortiePlan(long Load, long Ticks);`
  - `StratumDefinition(..., long? WorkTicks, long EnergyCost, long HazardPermille, SortiePlan? Sortie = null)` — `WorkTicks` is null exactly when `Sortie` is set. Making it nullable is deliberate: every reader that used it must now go through `SiteWork`.
  - `FacilityArchetype(..., string Purpose, long? CraftHold = null)`.
  - `public sealed record SiteWork(long WorkTicks, int Sorties, long SortieTicks, long Load, ItemId? Item, long Amount)` with
    - `public const int MaxSorties = 8;`
    - `public static SiteWork Of(StratumDefinition site, long? craftHold)` — a null hold is uncapped.
    - `public static IReadOnlyList<ItemAmount> YieldsOf(StratumDefinition site, long? craftHold)` — a timed site's `Yields`; a sortie site's one item at `Amount`.
    - `public int SortieAt(int workingPermille)` — 0-based, `min(Sorties - 1, p × Sorties / 1000)`; 0 for a timed site.
    - `public int SlotStart(int sortie)` — the least permille at which `SortieAt` answers `sortie`: `ceil(sortie × 1000 / Sorties)`; `SlotStart(Sorties)` is 1000.
    - All scalar members, so `SiteWork` compares by value (it rides on `MissionState`, which tests compare with `Is.EqualTo`).
  - `MissionState(..., StorageId Destination, SiteWork Work)` — appended.
  - `TripClock.TripLength(StratumDefinition site, SiteWork work)`; `TripClock.Of` reads `mission.Work.WorkTicks` for Working.

For a timed site `SiteWork.Of` answers `(site.WorkTicks, 0, 0, 0, null, 0)`. For a sortie site:

```
amount   = craftHold is { } hold ? min(yield.Quantity, hold) : yield.Quantity
sorties  = ceil(amount / load)
work     = sorties × sortie.Ticks
```

- [ ] **Step 1: Write the failing `SiteWork` tests** in `SiteWorkTests.cs`:
  - `ARiftSite_IsFourSortiesOfForty_AndLandsEighty`: site yields 80000 with `SortiePlan(20000, 40)`, hold 100000 → `WorkTicks == 160`, `Sorties == 4`, `Amount == 80000`, `YieldsOf` is `[matter_mix 80000]`.
  - `ACraftHoldBelowTheAmount_ShortensTheTrip_AndLandsOnlyTheHold`: hold 50000 → `Sorties == 3`, `WorkTicks == 120`, `Amount == 50000`.
  - `AMissingHold_IsUncapped`: hold null → same as the Rift case.
  - `ATimedSite_KeepsItsWorkTicks_AndItsYields`: `WorkTicks` 200, no sortie → `Sorties == 0`, `YieldsOf` is the site's list.
  - `SortieAt_AndSlotStart_Agree_ForEveryCount`: for `n` in 1..8 and every `p` in 0..1000, `SortieAt(p) == k` exactly when `SlotStart(k) <= p < SlotStart(k + 1)`; `SlotStart(0) == 0`, `SlotStart(n) == 1000`.
- [ ] **Step 2: Run, expect failure:** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~SiteWork"` → compile error, `SiteWork` not defined.
- [ ] **Step 3: Implement `SortiePlan`, `SiteWork` and the two record changes.** Doc comments in the house register: why the work is derived and not saved, and why `WorkTicks` became nullable.
- [ ] **Step 4: Write the failing loader tests** in `ContentLoaderTests.cs`, extending the `Site(...)` helper with a `string? sortie = null` argument that writes `"sortie": {...},` when given:
  - `ASortieSite_LoadsItsLoadAndTicks_AndHasNoWorkTicks`.
  - `ASiteWithBothWorkTicksAndSortie_IsRejected` (path `strata[0].sortie`).
  - `ASiteWithNeitherWorkTicksNorSortie_IsRejected` (path `strata[0].workTicks`, message naming both fields).
  - `ASortieWithoutALoad_OrWithZeroTicks_IsRejected` (paths `strata[0].sortie.load`, `strata[0].sortie.ticks`).
  - `ASortieSiteYieldingTwoItems_IsRejected` (path `strata[0].yields`).
  - `ASortieSiteOfMoreThanEightSorties_IsRejected`: yield 500 with load 20 → path `strata[0].sortie.load`, message containing `8`.
  - `ACraftHold_OnAMissionDock_Loads`, `AMissionDockWithoutACraftHold_IsRejected` (path `facilities[i].craftHold`), `ACraftHold_OnAFacilityThatIsNotADock_IsRejected`.
  - Update `AStratum_LoadsItsTransitTime_AndItsWorkTime` and the two `workTicks` tests to the new rule; they still pass for a timed site.
- [ ] **Step 5: Run, expect failure:** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~ContentLoaderTests"`.
- [ ] **Step 6: Implement the DTOs and linking.** `SortieDto` carries `[JsonUnmappedMemberHandling(Disallow)]`. Errors are collected, never thrown.
- [ ] **Step 7: Route every reader through `SiteWork`.** `AdvanceExpeditions` Outbound → Working uses `SiteWork.Of(stratum, Archetype(pad).CraftHold).WorkTicks` (pad from `_facilitiesById[mission.Dock]`). `RequireLaunchable`'s room check uses `SiteWork.YieldsOf(stratum, Archetype(pad).CraftHold)`. `StorageMath.ReturnCargo` finds the pad's archetype through `_resolve.Archetype(...)` for the facility whose id is `mission.Dock` and appends `YieldsOf`. `SnapshotBuilder` fills `MissionState.Work`. `TripClock` and `MissionAnimation.cs:374` take the work as above (`MissionAnimation` reads it off the mission it presents).
- [ ] **Step 8: Write the failing kernel tests** in `ExpeditionTests.cs` (built with `WorldBuilder`; add an optional `long? craftHold = null` to `WorldBuilder.Facility` and a `Stratum(...)` overload taking a `SortiePlan`):
  - `ASortieSite_WorksForItsSortiesTimesTheirTicks`: Working lasts exactly `sorties × ticks`.
  - `ACraftHoldBelowTheAmount_LandsOnlyTheHold_AndIsCheckedAtLaunch`: return lands the capped amount; a pad hold with room for the capped amount but not the raw yield still launches.
  - `ADockWithNoCraftHold_LandsTheWholeYield` (the Review Focus case).
  - In `ShippedExpeditionTests.cs`: `TheShippedRift_IsFourSorties_AndStillTwoHundredTenTicks`.
  - In `SnapshotBuilderTests.cs`: extend the existing `MissionState` expectation with its `Work`.
  - In `TripClockTests.cs`: `EveryShippedTrip_PlaysInThirtyFiveToFiftyFiveSeconds_AtTheDemoSpeed` computes the work with the shipped dock's `CraftHold`.
- [ ] **Step 9: Update content.** `strata.json`: the Rift drops `workTicks`, gains `"sortie": { "load": 20000, "ticks": 40 }`; the file's and the site's `notes` explain sorties (4 × 40 = 160, trip still 210 ticks, 42 s at ×5). `facilities.json`: `mission_dock` gains `"craftHold": 100000`, its `notes` say why it is the pad's.
- [ ] **Step 10: Run every suite:** `dotnet test DimenshipGame.sln` (or the four test projects directly if the Godot SDK is missing) → all pass, including `TheShippedCheckpoints_AreWhatRecordingGivesToday` with **no** re-recording.
- [ ] **Step 11: Commit** — `feat: a mining site's work is a whole number of sorties the kernel derives`.

### Task 2: The sortie reading

**Files:**
- Create: `src/Dimenship.Core/Presentation/MissionSorties.cs`
- Modify: `dimenship/scripts/ui/focus/ExecutorCard.cs`, `dimenship/scripts/ui/panels/PadControls.cs` (the pad's mission line)
- Test: `tests/Dimenship.Core.Tests/Presentation/MissionSortiesTests.cs`

**Interfaces:**
- Consumes: `SiteWork` (Task 1).
- Produces: `public sealed record SortieReading(int Current, int Count, long Mined, long Amount);` and `public static SortieReading? MissionSorties.Of(SiteWork work, MissionPhase phase, int workingPermille)` — null for a timed site (`work.Sorties == 0`) and for `Cancelled` / `Lost`. Preparing and Outbound: `(0, n, 0, amount)`. Working: `Current = SortieAt(p) + 1`, `Mined = min(amount, SortieAt(p) × load)` (a sortie's load counts once its slot has ended). Inbound, Unloading, Delivered: `(n, n, amount, amount)`.

- [ ] **Step 1: Write the failing tests:** `BeforeTheWork_NoSortieHasFlown`, `InTheFirstSlot_SortieOneIsUnderWay_AndNothingIsMined`, `AtEachSlotStart_TheCountAdvances_AndTheLastLoadIsCounted` (for n = 4 at `SlotStart(1..3)`: Current 2..4, Mined 20000/40000/60000), `ACappedTrip_CountsTheRemainderOnce` (hold 50000, load 20000: mined never exceeds 50000), `AfterTheWork_EverySortieIsHome`, `ATimedSite_HasNoSortieReading`.
- [ ] **Step 2: Run, expect failure:** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~MissionSorties"`.
- [ ] **Step 3: Implement `MissionSorties.Of`.**
- [ ] **Step 4: Run, expect pass.**
- [ ] **Step 5: Show it on the pad.** Where `ExecutorCard` and `PadControls` word a pad's mission under way, append `SORTIE {Current}/{Count}` while Working, the working permille from `TripClock.Of(mission, site, tick, 0)`. A `Value` reading (`ShellTheme.Value`), no new colour.
- [ ] **Step 6: Commit** — `feat: a pad says which sortie its craft is on and how much is mined`.

### Task 3: The Rift timeline and the flight pose

**Files:**
- Create: `src/Dimenship.ShellModel/Missions/FlightProfile.cs`
- Modify: `src/Dimenship.ShellModel/Missions/MissionTimeline.cs` (`TimelineEventKind`, `TimelineEvent`, `MissionTimeline`, `StagePose`)
- Modify: `src/Dimenship.ShellModel/Demo/DemoTimelines.cs` (`Rift`, `For`)
- Modify: `dimenship/scripts/ui/demo/DemoOverlay.cs:562` (pass the mission's `Work`)
- Test: `tests/Dimenship.ShellModel.Tests/FlightProfileTests.cs` (new), `DemoTimelinesTests.cs`, `SceneArtTests.cs:58`

**Interfaces:**
- Consumes: `SiteWork.SlotStart`, `SiteWork.Sorties` (Task 1).
- Produces:
  - `TimelineEventKind { Move, Hold, Wait, Sample, Alarm, Mine, Return, Fly, Cut, Collect, Unload }`.
  - `TimelineEvent(Kind, From, To, Start, End, string? Face = null)` — the place the bot faces at the end of a `Fly` and throughout `Cut`, `Collect`, `Unload`.
  - `MissionTimeline(Bot, Patrol, string BotGlyph = "bot")`; the Rift's is `"miner"`.
  - `public sealed record Facing(string Toward, string? TurningFrom, int TurnPermille, bool Burning);` — the stage turns the bot to face `Toward` from its current position; while `TurningFrom` is set it interpolates from the direction of `TurningFrom` to the direction of `Toward` by `TurnPermille`.
  - `StagePose(Craft, Bot, Doing, Patrol, Facing? BotFacing = null)`; `BotFacing` is non-null only during `Fly`, `Cut`, `Collect`, `Unload`.
  - `public static class FlightProfile { public const int FlipStart = 470, FlipEnd = 530, ArriveTurnStart = 940; public static int Distance(int p); public static Facing FacingAt(TimelineEvent fly, int p); }`
  - `public static MissionTimeline DemoTimelines.Rift(SiteWork work)`; `For(StratumId site, MissionProgram? program, SiteWork work)`.

Flight distance, in permille of the leg, for progress `p` through a `Fly` event:

```
p < 500:  2·p² / 1000
p ≥ 500:  1000 − 2·(1000 − p)² / 1000
```

`FacingAt`: `p < 470` toward `To`, burning; `470 ≤ p < 530` toward `From`, turning from `To`, not burning; `530 ≤ p < 940` toward `From`, burning; `940 ≤ p ≤ 1000` toward `Face`, turning from `From`, not burning. `MissionTimeline.Resolve` uses `Distance` for a `Fly` event's leg permille.

The Rift layout: rocks `rock_1`..`rock_6`, stand-offs `stand_1`..`stand_6`, the bot's unload point `dock`, the craft at `landing`. Sortie `k` (0-based) works rock `(k mod 6) + 1` and occupies `[SlotStart(k), SlotStart(k + 1))`. Within a slot of length `L`, cumulative shares of `L`: `Fly dock→stand (Face rock)` 300, `Cut` 200, `Collect` 200, `Fly stand→dock (Face landing)` 250, `Unload (Face landing)` 50; the last event ends exactly at the slot's end.

- [ ] **Step 1: Write the failing tests:**
  - `FlightProfileTests`: `Distance_IsZeroHalfAndWhole_AtStartMidAndEnd` (0, 500, 1000 → 0, 500, 1000), `Distance_NeverGoesBack` (monotonic over 0..1000), `TheBot_FacesItsTarget_ThenFlips_ThenBrakes_ThenTurnsToFace` (one assertion per window at p = 100, 500, 700, 970).
  - `DemoTimelinesTests`: replace the `Rift()` cases with `TheRift_TilesTheWork_WithOneSlotPerSortie` (for n = 1..8, events are contiguous, start at 0, end at 1000, `5 × n` events), `EachSortie_FliesOutCutsCollectsFliesHomeAndUnloads` (kinds in order), `SortieBoundaries_AreTheKernelsSlotStarts` (every slot's first event starts at `work.SlotStart(k)`), `TheBot_EndsTheWorkAtTheDock`, `TheRiftsBot_IsTheMiner`.
  - `StagePose` purity (Review Focus): `TheSameMoment_IsAlwaysTheSamePose` — two calls of `StagePose.At` with an equal `TripMoment` give equal poses.
  - `SceneArtTests.cs:58` builds the Rift timeline from the shipped Rift's `SiteWork`; it now also needs the sidecar's new places (Task 4 lands them — run this one after Task 4, or mark the expectation in this task and see it pass there).
- [ ] **Step 2: Run, expect failure:** `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~FlightProfile|FullyQualifiedName~DemoTimelines"`.
- [ ] **Step 3: Implement** `FlightProfile`, the timeline changes and `DemoTimelines.Rift(SiteWork)`. Doc comments say why the pose owns both turns, and why slot boundaries come from `SiteWork` rather than `1000 / n`.
- [ ] **Step 4: Run, expect pass** (all but the sidecar-place test, which waits for Task 4).
- [ ] **Step 5: Commit** — `feat: the rift's bot flies a flip-and-burn sortie per load the kernel counts`.

### Task 4: The asteroid scene and the miner glyph

**Files:**
- Modify: `dimenship/assets/missions/scenes/shallow_rift.svg`, `shallow_rift.json`
- Create: `dimenship/assets/missions/glyphs/miner.svg` (+ `.import` from the editor, as the other glyphs; Keep File like `bot.svg`)
- Test: existing guards — `EveryShippedLineArt_TracesWithNoWarnings`, `EveryShippedScene_HasASidecarCanvasEqualToItsSvgViewBox`, `SceneArtTests` (the Rift's places are all in its sidecar)

**Interfaces:**
- Produces: sidecar places `approach`, `landing` (the craft's station), `dock`, `rock_1`..`rock_6`, `stand_1`..`stand_6`; glyph name `miner`.

- [ ] **Step 1: Draw the scene** at 1200×720: five to six faceted asteroids of varied size (each a closed polygon with two or three facet lines and a crater or two) spread across the right two thirds, a sparse field of dust specks (short strokes or tiny circles), the approach corridor from the left edge with chevrons, and a faint station marker (a dashed ring) at the craft's station near the left third. No ground, pad or chasm. Header comment says what each named place is.
- [ ] **Step 2: Draw `miner.svg`** on the 64-unit canvas: the Funnel seen small, nose (the cone) along +x, about the centre (32, 32): hull, aft engine, two pods, cone with one electrode band. Stroke widths as `bot.svg`.
- [ ] **Step 3: Write the sidecar:** each `rock_k` at its rock's centre; each `stand_k` 40 to 60 units from its rock on the side facing the station, clear of the outline; `dock` 40 units to the right of `landing`.
- [ ] **Step 4: Render and look.** Render both, cyan on dark, with headless Edge (`msedge --headless=new --screenshot=… --window-size=1200,720 file:///…`) and look at the PNGs: the scene reads as space at a glance, the miner reads as the Funnel at 64 px. Fix what does not.
- [ ] **Step 5: Show the owner** the two rendered PNGs and wait for approval before committing. A rejected drawing is redrawn, not tuned.
- [ ] **Step 6: Run the guards and the Task 3 sidecar test:** `dotnet test tests/Dimenship.Shell.Tests tests/Dimenship.ShellModel.Tests` → pass.
- [ ] **Step 7: Commit** — `feat: the shallow rift is an asteroid cluster and its bot is a funnel drone`.

### Task 5: The Funnel frame and its fittings

**Files:**
- Modify: `dimenship/assets/loadouts/frames/hauler_frame.svg`, `hauler_frame.json`
- Create: `dimenship/assets/loadouts/fittings/mining_laser_mk1.svg`, `electrostatic_collector.svg` (+ editor `.import` sidecars)
- Delete: `dimenship/assets/loadouts/fittings/mining_head_mk1.svg` (+ `.import`)
- Modify: `dimenship/scripts/ui/focus/loadouts/LoadoutCatalog.cs`, `LoadoutLibrary.cs`

**Interfaces:**
- Produces: fitting ids `mining_laser_mk1` (Tool, the head's stats and cost, label "Mining Laser Mk1") and `electrostatic_collector` (Cargo, label "Electrostatic Collector", draw −120, cargo between the two pods', cost in the pods' range). `mining_head_mk1` no longer exists; every preset that named it names `mining_laser_mk1`. The Extraction Bot preset fits `electrostatic_collector` in its cargo socket and stays COMPLETE (+170).

- [ ] **Step 1: Replace `hauler_frame.svg`** with the draft from the spec folder: drop the dashed plumes, add the house header comment ("Hauler Frame, a space hull: … Port centres must match hauler_frame.json"), keep the five ringed ports.
- [ ] **Step 2: Move the sidecar's anchors** to the ports: tool (884, 370), cargo (830, 252), power (553, 377), defense (585, 470), sensor (684, 208). Place boxes clear of the art and each other (start: tool box (1060, 470), cargo (1030, 140), power (170, 600), defense (760, 620), sensor (170, 140)); the stage reports any collision.
- [ ] **Step 3: Draw the two fittings** on the 96-unit canvas in `mining_head_mk1.svg`'s style: the laser as barrel, cooling rings and emitter head with a short beam tick; the collector as a cone of two electrode bands with three converging field-line dashes.
- [ ] **Step 4: Edit `LoadoutCatalog` and `LoadoutLibrary`** as the Interfaces say; the Extraction Bot's doc comment says the new budget.
- [ ] **Step 5: Render and look** at the frame and both fittings as in Task 4.
- [ ] **Step 6: Run the art guards:** `dotnet test tests/Dimenship.Shell.Tests tests/Dimenship.ShellModel.Tests` → pass. Build the Godot assembly: `dotnet build dimenship/Dimenship.csproj` → 0 errors.
- [ ] **Step 7: Check in the game** (one Godot instance at a time): Loadouts → Extraction Bot shows the Funnel, five boxes on their ports, no collision note, verdict COMPLETE.
- [ ] **Step 8: Commit** — `feat: the hauler is a funnel hull with a mining laser and an electrostatic collector`.

### Task 6: The stage draws the sortie

**Files:**
- Modify: `dimenship/scripts/ui/missions/MissionAnimation.cs`
- Modify: `dimenship/scripts/ui/ShellPalette.cs` only if a needed colour has no name yet (the beam and spall reuse `Projection` / `ProjectionHalo`; the plume reuses `Projection` at reduced alpha via modulate)

**Interfaces:**
- Consumes: `StagePose.BotFacing`, `StagePose.Doing`, `MissionTimeline.BotGlyph` (Task 3); `MissionSorties.Of` (Task 2); places from Task 4.

- [ ] **Step 1: Glyph by name and rotation.** The bot actor rasterises `MissionArtLibrary.Glyph(timeline.BotGlyph)`; when `BotFacing` is set, its rotation is the angle from the bot's drawn position to `Toward`, or the interpolation from `TurningFrom`'s direction to `Toward`'s by `TurnPermille` (the shorter way; a flip of exactly 180° turns counter-clockwise). Rotate about the glyph's centre.
- [ ] **Step 2: Plume** while `Burning`: three dashed strokes trailing from the glyph's tail (engine) and one from each pod position, in the glyph's local frame, length about one glyph, drawn under the glyph.
- [ ] **Step 3: Laser** while `Doing == Cut`: a line from the glyph's nose to the rock's edge (`rock_k` minus 70% of the stand-off distance), in `Projection` over a three-times-wider `ProjectionHalo` pass; it flickers by `(moment.PhasePermille / 7) % 3 != 0`, a function of the moment only.
- [ ] **Step 4: Spall** while `Doing == Collect`: twelve dots, each on a straight path from a point on the rock's edge to the nose, at offset `(i × 83 + eventProgress) mod 1000` along it, so the stream repeats exactly for a given moment.
- [ ] **Step 5: Header reading:** when `MissionSorties.Of(mission.Work, moment.Phase, moment.PhasePermille)` is non-null, the phase label reads `{PHASE} · SORTIE {Current}/{Count} · {Units.Format(Mined)}/{Units.Format(Amount)}`; otherwise unchanged. `ALARM` still wins.
- [ ] **Step 6: Nothing until the trace is whole:** plume, beam and spall obey the same hidden-until-traced rule as the glyphs.
- [ ] **Step 7: Build and check in the game:** `dotnet build dimenship/Dimenship.csproj`; run the demo, F7 to the Rift beat, launch, and watch at ×5: four sorties to different rocks, the flip at mid-flight, plume only while burning, beam then spall, the header counting 20/40/60/80, the craft leaving with the bot aboard. Pause and F8 mid-flight: the bot stands still / jumps to the end cleanly.
- [ ] **Step 8: Commit** — `feat: the mission panel shows the miner's burns, laser and collection`.

### Task 7: Record and verify

**Files:**
- Modify: `CLAUDE.md` (the Rift and expedition bullets: sorties, `SiteWork`, `craftHold`, the miner glyph, `Fly`/`Cut`/`Collect`/`Unload`; the loadouts bullet: Mining Laser, Electrostatic Collector, the Funnel frame)
- Modify: `docs/superpowers/specs/2026-12-12-space-mining-bot-design.md` (`Status: Built`, with what was decided in building: the bot's `dock` place beside the craft, flights `dock → stand_k → dock`; six rocks; `MissionSorties` reading a working permille rather than a tick, so the header and the animation read one number)
- Modify: this plan (`Status: Built`)

- [ ] **Step 1: Regenerate the checkpoints and confirm nothing moved:** `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`, then `git status dimenship/demo/checkpoints` → no changes. If any changed, stop: the 210-tick promise is broken and Task 1 is wrong.
- [ ] **Step 2: Run everything:** `dotnet test DimenshipGame.sln` → all four suites pass. Run `tools/replay-diff.sh master` in the background (about five minutes) → exit 0.
- [ ] **Step 3: Update the docs** as listed.
- [ ] **Step 4: Commit** — `docs: the record names sorties, the funnel frame and the asteroid trip`.
