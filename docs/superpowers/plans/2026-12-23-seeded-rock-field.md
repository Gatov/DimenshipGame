# A Rock Field Is Grown From a Seed and Flown With Real Motion: Implementation Plan

Status: Built, 2026-12-24. The owner's look at it is still due.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every trip to the Shallow Rift finds a new field of rocks of many sizes, which the bots fly with thrust, cut until they are full, and share.

**Architecture:** The kernel gains four small pieces: a seeded number sequence, a field grower, flight arithmetic, and `FieldRun`, which replaces `SiteRun` and answers where everything is at any moment. The first four tasks add these beside today's code; Task 5 switches the vessel over in one commit. After that the snapshot withholds a run until arrival, and the shell draws what the run answers.

**Tech Stack:** C# / .NET 8, Godot 4.7.1 (C#), NUnit 4.5.1.

**Spec:** `docs/superpowers/specs/2026-12-23-seeded-rock-field-design.md` ("Decision N" below is that document's). Look: `docs/art/rock-field/mockup.html`.

## Why

Eight equal rocks give a program one question: which comes next. Rocks of many sizes add whether a rock is worth the flight, when to go home and what to do with half a hold.

## Global Constraints

- `Dimenship.Core` and `Dimenship.ShellModel` hold no `float`, `double` or `decimal`; `Dimenship.Core` names no Godot type. Float is allowed in `Dimenship.Shell`.
- Quantities are milli-units (1 kg = `1000`), distances millimetres, one tick is one second. A trip is its work plus 50 ticks.
- **The Rift:** sizes 530, 700, 920, 1,210, 1,600, 2,110, 2,780, 3,660, 4,800 kg; at least 16,000 kg; 6 to 16 rocks; area 40 to 300 m out and 55 m either side; gap 34 m; stand 20 m; `unloadTicks` 2; `workLimit` 600; hold 8,000 kg.
- **The Extraction Bot:** carries 1,600 kg, cuts 200 kg a tick, turns 4 ticks a flight, thrust **10 m** per tick every tick. The spec proposed 8; an integer model of these rules puts Nearest Rock's middle trip at 257 ticks (51 s at ×5) with one bot and 185 (37 s) with two at 10, over 1,000 fields.
- Saves become version 13. Version 12 is refused and nothing upgrades it.
- Colours come from `ShellPalette`, looks from `ShellTheme`, words from `Labels` and the kernel's own texts. Story words go into `docs/design/story.md` before code.
- Decorative motion runs on `FrameClock.StepMs` and holds still under `ReduceMotion`.
- Tests: after an edit `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow&TestCategory!=Medium"`; before a commit the same with `-c Release --filter "TestCategory!=Slow"`. **Slow suites, replay sets, an export and a rehearsal only on the owner's yes.** `tools/replay-diff.sh` is not a check for this change.
- Commit on `master`; do not push. Subjects as given; bodies say why; end with the attribution line.
- Every pinned number below comes from a throwaway model of the rules as written here. When the code gives another number, find which rule differs before changing either; if the plan's rule is wrong, say so in the commit.

## Review Focus

1. **The unseen field leaks before arrival** through a surface nobody thought of (reserved room, a tooltip, a card's bar). Expected: two launches that differ only in seed have the same snapshot until arrival. Task 7.
2. **A program that never fills, never returns, or hovers loaded.** Expected: every trip ends at the work limit plus the way home, with what was cut brought home. Task 3.
3. **Two bots choose the same spot, or a spot inside a neighbouring rock.** Expected: at least 16 m apart in every trip of many fields. Task 3.
4. **A feed scrubbed backwards, or opened in the middle of a trip.** Expected: rocks grow back, dust runs with the moment, and no scan ring plays for an arrival that was not watched. Task 8.
5. **The launch screen left open while the game runs.** Expected: no sample is flown again on a tick, so the frame rate holds. Task 6.

## Files

| File | What it is for |
|---|---|
| `src/Dimenship.Core/Content/SeededSequence.cs` (new) | The generator |
| `src/Dimenship.Core/Content/FieldRules.cs` (new) | `FieldPoint`, `FieldRock`, `FieldRules` and `Grow` |
| `src/Dimenship.Core/Content/Flight.cs` (new) | A flight's length, place and stage |
| `src/Dimenship.Core/Content/FieldRun.cs`, `RunNote.cs` (new) | The trip and its report; replace `SiteRun.cs`, deleted in Task 5 |
| `src/Dimenship.ShellModel/Launch/TripSamples.cs` (new) | The launch screen's 20 sample trips |
| `src/Dimenship.Shell/CuttingDust.cs`, `ThrusterPuffs.cs`, `FieldReveal.cs`, `FieldBackdrop.cs`, `NebulaPicture.cs` (new) | Engine-free drawing maths |
| `dimenship/scripts/ui/missions/FieldBackdropLayer.cs` (new) | Draws the background |

`RockPieces`, `RockWear` and their tests go in Task 5.

---

### Task 1: A field grows from a seed

**Files:** Create `Content/SeededSequence.cs`, `Content/FieldRules.cs`; modify `src/Dimenship.Core/State/Ledgers.cs` (`RandomState`); test `tests/Dimenship.Core.Tests/Content/SeededSequenceTests.cs`, `FieldRulesTests.cs`.

**Produces:**
- `sealed class SeededSequence(ulong seed)`: `ulong Next()`, `long Below(long count)`; `static ulong Step(ref ulong state)`.
- `RandomState.Next(RngDomain domain) : ulong`, which is `Step` on that domain's stream.
- `readonly record struct FieldPoint(long X, long Y)` with `long DistanceTo(FieldPoint other)` (floor of the root).
- `sealed record FieldRock(FieldPoint At, long Load)`. Dock 1 is `(0, 0)`, `X` is away from the craft.
- `sealed record FieldRules(TargetKindId Kind, IReadOnlyList<long> Sizes, long LeastTotal, int Fewest, int Most, long Near, long Far, long Side, long Gap, long Stand, long UnloadTicks, long WorkLimit)` with `IReadOnlyList<FieldRock> Grow(ulong seed)`.

`Step` adds `0xD1342543DE82EF95`, then applies SplitMix64's finaliser (shifts 30, 27, 31; multipliers `0xBF58476D1CE4E5B9`, `0x94D049BB133111EB`). The increment is not SplitMix64's own on purpose: `RandomState.FromSeed` spaces the domains by that one, so each domain would be the next one's sequence, one number late. `Below` is the high 64 bits of `Next() × count`.

`Grow` draws in this order, which is part of the format, since a change moves every saved trip:
1. Loads, until the total and the fewest are both reached: `pair = Below(Sizes.Count - 1)`, then `lo + Below(hi - lo + 1)` in whole kilograms; then raise it to at least `LeastTotal - total so far - (Most - rocks so far - 1) × largest size`.
2. A place for each load in turn: up to 64 tries of `X = Near + Below(Far - Near + 1)`, `Y = -Side + Below(2 × Side + 1)`; the first at least `Gap` from all placed, else the try with the widest gap, the earlier of equals.
3. Sort by distance from dock 1, a stable sort.

- [ ] **Step 1: Write the failing tests**
  - `TheFirstNumbersOfASeed_AreThese`: seed 0 gives `0xAD53D5472392EDEC, 0xBDBDF2EC8090B8F0, 0x71AB18368E1B2F07, 0xD2447A17DF434C09`; seed 7 `Below(100)` gives `50, 45, 25, 34, 93, 22, 48, 41`.
  - `ADomainsNextNumber_MovesOnlyItsOwnStream`.
  - `TheDomainsSequences_AreNotEachOtherShifted`: 100 numbers of each domain from `DefaultSeed` share none.
  - `SeedSeven_GrowsThisField` (X mm, Y mm, kg): `(44896,-8429,1835) (58275,38437,3261) (106622,50138,1019) (121075,-5070,2993) (178275,7429,3912) (176059,-49637,580) (208391,-27492,1823) (218246,30661,1371)`.
  - `EveryField_HoldsWhatTheSiteSays`, seeds 1 to 2,000: total ≥ 16,000 kg, 6 to 16 rocks, loads 530 to 4,800 kg in whole kilograms, inside the area, numbered nearest first, no two within 34,000 mm.
  - `AFieldTooCrowdedForItsGap_StillEnds_AtTheWidestGapTried`: 16 rocks in 10 by 10 m.
- [ ] **Step 2:** Run `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~SeededSequence|FullyQualifiedName~FieldRules"`. Expected: does not compile.
- [ ] **Step 3:** Implement. `Below` throws for a count under 1.
- [ ] **Step 4:** Run the same filter: green. Then the quick filter: green, `CoreAssemblyTests` included.
- [ ] **Step 5:** Commit `feat: a rock field can be grown from a seed`.

### Task 2: A flight burns, flips and brakes

**Files:** Create `Content/Flight.cs`; test `tests/Dimenship.Core.Tests/Content/FlightTests.cs`.

**Produces:**
- `enum FlightStage { TurnOut, Burn, Flip, Brake, TurnIn }`
- `static class Flight`: `long Ticks(long distance, long thrust, long turnTicks)`; `long Travelled(long distance, long ticks, long turnTicks, long milliTick)`; `(FlightStage Stage, int Permille) StageAt(long ticks, long turnTicks, long milliTick)`; `FieldPoint Place(FieldPoint from, FieldPoint to, long ticks, long turnTicks, long milliTick)`.

Decision 4's turning ticks are split in three: `f = turnTicks × 1000 / 3` milli-ticks turning out, `f` flipping (coasting at the top speed), the rest turning in. With `h` half the thrust time and `s = h + f`, travelled is `d·u²/(2hs)` in the burn, `d·(h + 2(u - h))/(2s)` in the flip, and the burn's mirror in the brake. `Ticks` is at least 1.

- [ ] **Step 1: Write the failing tests**
  - `AFlightsLength_IsItsTurning_AndTheLeastWholeTimeThrustAllows`: at thrust 10,000 and turning 4, distances 0, 1, 16,000, 40,000, 100,000, 250,000, 300,000 mm take 4, 5, 7, 8, 11, 14, 15 ticks.
  - `EightyMetres_IsFlownLikeThis`: 10 ticks, and at each whole tick 0 to 10: `0, 0, 1368, 8551, 21887, 40009, 58129, 71460, 78636, 80000, 80000`.
  - `ABot_NeverGoesBackwards_AndArrivesExactly`: every 100 milli-ticks over distances 1 to 300,000 (step 7,919).
  - `TheStages_FollowInOrder_AndMeet`.
- [ ] **Step 2:** Run `--filter "FullyQualifiedName~FlightTests"`. Expected: does not compile.
- [ ] **Step 3:** Implement. **Step 4:** Green, then the quick filter.
- [ ] **Step 5:** Commit `feat: a flight has a length and a place at every moment`.

### Task 3: A crew works a field

**Files:** Create `Content/FieldRun.cs`, `Content/RunNote.cs` (types named so as not to clash with `SiteRun.cs` until Task 5: put both in namespace `Dimenship.Core.Content.Fields`, moved to `Dimenship.Core.Content` when `SiteRun.cs` goes); modify `Content/Archetypes.cs`; test `tests/Dimenship.Core.Tests/Content/FieldRunTests.cs`.

**Consumes:** Tasks 1 and 2; `CrewMember`, `RuleRunner.Run`, `TargetPicker.Pick`, `IProgramCycle` as `SiteRun.cs` uses them.

**Produces:**
- `sealed record BotMining(long Carries, long CutsPerTick, long Thrust, long TurnTicks)`; `ItemDefinition.Mining : BotMining?`, appended, null for an item that does not mine.
- `enum LegKind { Docked, Fly, Hover, Cut, Unload }`; `sealed record BotLeg(LegKind Kind, long Start, long End, int Rock, FieldPoint From, FieldPoint To, long CargoBefore, long CargoAfter)`; `Rock` is 0 at the craft, else the rock flown to or stood at.
- `sealed class FieldRun` (compares by value): `long WorkTicks`, `ItemId? Item`, `long Landed`, `long Hold`, `IReadOnlyList<FieldRock> Rocks`, `IReadOnlyList<IReadOnlyList<BotLeg>> Bots`, `IReadOnlyList<int> Bays`, `IReadOnlyList<RunNote> Report`.
- Its answers at a moment, clamped to the run, linear inside a tick: `FieldPoint Place(int bot, long milliTick)`, `long Carried(int bot, long milliTick)`, `long Left(int rock, long milliTick)`, `long LandedAt(long milliTick)`, `BotLeg LegAt(int bot, long milliTick)`. A cut takes the full rate on every tick but its last, so these need no per-tick record.
- `static FieldRun Of(FieldRules rules, IReadOnlyList<FieldRock> rocks, ItemId item, long hold, IReadOnlyList<CrewMember> crew, ContentCatalog catalog)`.
- `RunNoteKind { NeverLeft, HeldCargo, Short, HoldFull, WorkLimit, KeptAtCraft, NeverMatched, NoRockMatched, Split, FoundGone }`; `RunNote.Shares : IReadOnlyList<BotShare>?` with `readonly record struct BotShare(int Bay, long Amount)`.

One tick, in this order:

```text
1 recall   not yet recalled, and landed + carried >= hold, or no rock has anything left, or tick >= WorkLimit:
           recalled for good; every cut ends
2 decide   each bot with nothing in hand, in bay order:
             its target is dropped if that rock is gone
             recalled: it goes home; else its program runs once (as SiteRun does it)
             going home: fly to its own dock if away; else unload if it carries; else nothing
             a target: fly to a place at it if not there; else cut if it has room; else nothing
3 end      every bot has nothing in hand, is docked and is empty: the run is over
4 step     cuts, in bay order: take min(rate, room in the bot, left in the rock, hold - landed - all carried)
           flights and unloads count down; one that ends arrives, or lands its cargo
5 close    a cut ends when its bot is full, its rock is gone, or landed + carried reaches hold
```

- A place at a rock: eight, at angle 0 (away from the craft) and every 45°, `Stand` from the centre, a diagonal's offset `Stand × 70711 / 100000`. Take the nearest to the bot (the lower number of equals) that is ≥ 16,000 mm from every other bot's place or destination and ≥ 18,000 mm from the centre of every other rock still there; else the nearest no other bot has. Bay `n` docks at `(0, 16000 × (n - 1))`.
- A pick reads `distance` from the bot to the rock's centre, `load` as what is left, `locks` as the other bots targeting it.
- A tick with nothing in hand is `Docked` at the craft and `Hover` elsewhere. `HeldCargo` counts only a loaded bot's `Hover` and `Docked` ticks.
- Reports: `Split` when two or more bots were cutting a rock on the tick it ran out and at least one left not full; each share is what that bot took in that cut. Words: `BOTS 1 AND 2 SPLIT ROCK 3: 350 KG EACH`, `BOTS 1 AND 2 SPLIT ROCK 3: 350 AND 410 KG`. `FoundGone` when a bot arrives at a rock with nothing left: `BOT 1 FOUND ROCK 6 GONE: BOT 2 HAD CUT IT`, naming the other bot whose cut ended last. The other kinds keep `SiteRun`'s words and order.

- [ ] **Step 1: Write the failing tests.** Hold 8,000 kg, bot as in Global Constraints; "Fill" is Nearest Rock with its go-home rule asking for a full bot (write it with a test-only cycle fact until Task 5 adds the words), "Free" sorts by locks first.
  - Hand-checked trips, rocks on `Y = 0`, by (rocks, crew): one 1,600 kg at 100 m, one bot 30 ticks, two bots 28 and `800 KG EACH`; one 700 kg at 100 m, two bots 26 and `400 AND 300 KG`; one 4,800 kg at 100 m, one bot 90, two bots 59; two of 800 kg at 60 and 100 m, one bot 48 on Nearest and 36 on Fill.
  - `SeedSeven_IsWorkedIn`: Nearest 211 with one bot and 116 with two; Fill 172 and 115; Free with two 112. Seed 1: 215 and 131; 184 and 115; Free 108.
  - `EveryField_FillsTheHold_BeforeTheLimit`: seeds 1 to 200, one and two bots on Nearest: landed 8,000 kg, work under 600.
  - `NoBotTakesMoreThanItMay_AndNothingIsLost`: at every tick of those trips each `Carried` ≤ 1,600 kg, landed + carried ≤ 8,000 kg, and what the rocks have lost equals landed + carried.
  - `TwoBots_AreNeverPlacedCloserThanABot`: in the same trips, whenever neither bot flies, 16,000 mm or more apart (Review Focus 3).
  - `AProgramThatSkipsSmallRocks_NeverTargetsOne_WhileABiggerIsLeft`.
  - `ATripAlwaysEnds`: programs with no return rule, no target rule, a target no rock matches, and one that returns only at more cargo than it can hold; each ends within `WorkLimit` + 40 ticks (a flight in hand, the flight home and the unload) and lands all that was carried (Review Focus 2).
  - `ABotWhoseRockIsGone_ArrivesFirst_AndChoosesThere`, `ABotRecalledInFlight_FinishesIt_ThenComesHome`, with the reports.
  - `ALoadedBotOnItsWayToAnotherRock_HeldNothing`.
  - `TheAnswersAtAMoment_AreTheLegs`: at each whole tick `Place` equals the leg's end points where a leg starts or ends.
- [ ] **Step 2:** Run `--filter "FullyQualifiedName~FieldRunTests"`. Expected: does not compile.
- [ ] **Step 3:** Implement. Move `SiteRun`'s program reading across, not a second version of its rules.
- [ ] **Step 4:** Green, then the quick filter.
- [ ] **Step 5:** Commit `feat: a crew can work a field of rocks it shares and leaves half cut`.

### Task 4: A scene's places can be a trip's own

**Files:** Modify `dimenship/scripts/ui/missions/MissionScene.cs`, `MissionFeedView.cs`, `MissionCard.cs`, `launch/FlightPlanStage.cs`, `src/Dimenship.ShellModel/Missions/MissionTimeline.cs`, `Demo/DemoTimelines.cs`; test `DemoTimelinesTests.cs`.

**Produces:** `MissionTimeline.Placed : IReadOnlyDictionary<string, (int X, int Y)>?`, a trip's own named places, null when it has none. `MissionScene` reads every place through one private lookup, the timeline's first and the sidecar's after, replacing each `_art.Places[...]`. No look changes.

- [ ] **Step 1:** Failing test `ATimelinesOwnPlaces_AreAmongThoseItNames`: a timeline whose legs name only its own places reports none missing against an empty sidecar.
- [ ] **Step 2:** Run it, see it fail. **Step 3:** Implement. `MissingPlace` checks both sets.
- [ ] **Step 4:** Quick filter green; `dotnet build dimenship/Dimenship.csproj` clean; no `_art.Places` left outside the lookup (`grep`).
- [ ] **Step 5:** Commit `refactor: a mission scene reads its places through one lookup, a trip's own first`.

### Task 5: The Rift is flown on seeded fields

The switch, in one commit, because content, save and screen must agree. Do the kernel, then `ShellModel`, then Godot.

**Files:**
- Kernel: `Content/{Archetypes,SiteWork}.cs`, the loader's `ContentFiles.cs`, `JsonContentSource.cs` and `Json/ProgramJson.cs`; `State/Ledgers.cs` (`Mission`); `State/Save/{SaveFile,WorldSave}.cs`; `Simulation/{SimulationEngine.Expeditions,Resolver,SnapshotBuilder,WorldSnapshot,RoomCall}.cs`; `Presentation/MissionProgress.cs`; `Programs/{FacilityProgram,RuleRunner,RuleText,ProgramCheck}.cs`; delete `Content/SiteRun.cs`, its `CrewMember` moving to `FieldRun.cs`. Also `tools/Dimenship.Replay/Replay.cs` where it reads a run.
- Content: `dimenship/content/catalog/{strata,items}.json`; `dimenship/demo/checkpoints/` (re-recorded); `dimenship/assets/missions/scenes/shallow_rift.json`.
- ShellModel: `Demo/DemoTimelines.cs`, `Missions/{TripClock,TripHeader,FlightProfile,MissionReplay}.cs`, `Programs/{ProgramBlocks,ProgramEditor,ProgramTargets}.cs`, `Launch/LaunchComposer.cs`; delete `Missions/RockWear.cs` and `src/Dimenship.Shell/RockPieces.cs`.
- Godot: `MissionScene.cs`, `MissionFeedView.cs`, `MissionCard.cs`, `launch/LaunchHoloscreen.cs`, `focus/programs/FacilityCanvas.cs`.
- Tests: those that use `SiteRun`, the fixed field, `speed` or save version 12, `FieldVessel.cs` and `Runs.cs` first.

**Produces:**
- `StratumDefinition.Field : FieldRules?`; `ItemDefinition.Speed` goes. JSON, on the bot: `"mining": { "carries": 1600000, "cutsPerTick": 200000, "thrust": 10000, "turnTicks": 4 }`; on the site: `"field": { "kind", "sizes": [], "leastTotal", "fewest", "most", "near", "far", "side", "gap", "stand", "unloadTicks", "workLimit" }`, every one required.
- `FieldRun.Of(StratumDefinition site, FacilityArchetype? dock, IReadOnlyList<CrewMember> crew, ContentCatalog catalog, ulong seed)`; `FieldRun.MostLanded(site, dock)` = `min(LeastTotal, craftHold)`.
- `Mission.FieldSeed : ulong?` (null at a timed site) for `RngStream`; save field `fieldSeed`, optional; a field trip without one, or a timed trip with one, is refused by path.
- `MissionState.Run : FieldRun?`, and `MissionState.FieldSeed : ulong?` appended.
- `CargoFillIs(Comparison Compare, int Percent)`; `IRuleReadings.CargoPercentFull : int` (0 for any facility), rounded down; JSON `{ "if": "cargo_fill", "compare": …, "percent": 100 }`, beside `storage_fill` in `ProgramJson.cs`; words `cargo is >= 100 % full`.
- `RunProgress(long Landed, long Carried, long Hold)`.
- `DemoTimelines.Rift(FieldRun run)` with `Placed` for `rock_{k}` and each leg's ends, at 3 scene units per 2 m from dock 1.

- [ ] **Step 1: Kernel tests, failing**
  - Loader, one break each, naming the field: one size; sizes not rising; `leastTotal` equal to the only pad's `craftHold`; `most` × largest size under `leastTotal`; `fewest` over `most`; an area whose grid of `gap` cells, `((far - near) / gap + 1) × (2 × side / gap + 1)`, is under `most`; a `botLimit` of 9; a `yields` quantity that is not `leastTotal`; a bot required by a field site with no `mining`; each `mining` number under 1 (`turnTicks` under 0).
  - `ALaunchToAField_TakesOneNumber_AndATimedSiteNone`; `ACancelledLaunch_HasUsedItsNumber`; `ARefusedLaunch_HasNot`.
  - `TheDefaultSeedsFirstField_IsThis`: seed `0x6DD26AF430766FD6`; loads in order 1619, 995, 935, 2264, 1443, 1750, 1788, 888, 4222, 770 kg.
  - `ATripSavedMidway_EndsAsOneNeverSaved`, byte for byte, saved in each phase, two bots; `AVersion12Save_IsRefused`: `This save is version 12. This build plays by new production rules and reads version 13 only.`
  - `TheWordsOfAFullBot`: JSON to tree to text and back; percent outside 0 to 100, and either fill condition in the wrong kind of program, refused; at 1,599 kg `≥ 100` is false, at 800 kg `≥ 50` is true. Rewrite Task 3's Fill with it.
- [ ] **Step 2:** See them fail; implement the kernel and content; retire the tests of rules that are gone (waiting at a rock, a rock too heavy, flight by speed) and re-aim the rest. `dotnet test tests/Dimenship.Core.Tests` quick filter green.
- [ ] **Step 3: ShellModel tests, failing**
  - `ABotIsDrawn_WhereTheKernelHasIt`: at every tick of seeds 1 to 20 with two bots, the timeline's pose is `FieldRun.Place` at that scale, within one scene unit. `FlightProfile` takes its stages and distance from `Flight` and keeps no numbers of its own.
  - `ATripReplayed_IsTheTripFlown`, after a save, a load and a later trip.
  - `TheTypicalTrip_PlaysInThirtyFiveToFiftyFiveSeconds`: the middle of seeds 1 to 200 on Nearest Rock, one bot and two; replaces the per-site check for a field.
  - `TheDemosOwnTrips_Play…`: the default seed's first field with one bot 267 ticks; its second with two, 217 on Nearest and 192 on Free, all inside the window.
  - `TheBlockForAFullBot`: a bot's block list offers it, a facility's does not, and its slots edit.
- [ ] **Step 4:** Implement. `LaunchComposer.Estimate` may use seed 1 until Task 6. Quick filter green in `Dimenship.ShellModel.Tests` and `Dimenship.Shell.Tests`.
- [ ] **Step 5: The scene, plainly.** Remove `rock_k`, `stand_k` and `field_*` from the sidecar. A rock is one pebble `7 × ∛(kg left / 533)` scene units in radius, its shape and `RockSpin` index from `FieldSeed` and its number, gone at 0. No halves or shards. Header words: `LANDED 2,400 kg · ABOARD 800 kg`. Bots draw and turn as today. The launch picture draws the artwork and no rocks, its site detail `6 TO 16 ROCKS`. `dotnet build dimenship/Dimenship.csproj` clean.
- [ ] **Step 6:** Re-record checkpoints: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`; the checkpoint tests pass.
- [ ] **Step 7:** Documents: GDD §5.8, §5.12, glossary; `world-rules.md` §2.6, its table and "No dice", in Decision 13's words; `balance.md` (the bot's numbers, thrust 10 and why not 8, middle trips 257 and 185); `mission-monitor.md` §4; notes on the two specs this replaces parts of; `CLAUDE.md` in Core, content, ShellModel, Shell and `missions/`.
- [ ] **Step 8:** The before-commit filter over the solution, green. Run the game, launch once, look at the feed. Commit `feat: every trip to the rift finds a new field, and bots cut what they can carry`.

### Task 6: The launch screen shows a typical trip

**Files:** Create `src/Dimenship.ShellModel/Launch/TripSamples.cs`; modify `LaunchComposer.cs`, `launch/{LaunchHoloscreen,TripBar,FlightPlanStage}.cs`; test `TripSamplesTests.cs`, `LaunchComposerTests.cs`.

**Produces:** `sealed record TripRange(long Shortest, long Middle, long Longest)`; `static TripRange TripSamples.Fly(StratumDefinition site, FacilityArchetype? dock, IReadOnlyList<CrewMember> crew, ContentCatalog catalog)`: total ticks over field seeds 1 to 20, sorted, the 3rd, 11th and 18th; a timed site is one value three times. `TripEstimate` gains `TripRange Typical`; its `Work`, `Total`, `OneBotTotal` and `Saving` are the middles.

- [ ] **Step 1: Failing tests**
  - `TheRiftsTypicalTrip`: Nearest Rock, one bot 236, 261, 317; two bots 163, 182, 248; Fill, one bot 219, 239, 273.
  - `ATickOnTheClock_FliesNoSampleAgain`: `LaunchComposer.SamplesFlown` (a count) is unchanged over 100 `Refresh` calls with only the tick moved, and rises on a change of bay, program, site, or the text of a program in a bay (Review Focus 5).
  - `TheSamples_TakeNothingFromTheWorld`: the saved world is byte-equal before and after.
- [ ] **Step 2:** See them fail. **Step 3:** Implement. The screen reads `TYPICAL TRIP 3:56 TO 5:17`, through `TripBar.Clock`; a timed site keeps its exact line. Ghost, saving and `SAVES NO TIME` read the middles; the work label reads `TYPICALLY`.
- [ ] **Step 4:** Quick filter green, Godot builds. Update `launch/CLAUDE.md`.
- [ ] **Step 5:** Commit `feat: the launch screen says how long a trip like this one usually is`.

### Task 7: Nothing gives the field away before arrival

**Files:** Modify `SnapshotBuilder.cs`, `WorldSnapshot.cs`, `TripClock.cs`, `TripHeader.cs`, `MissionReplay.cs`, `MissionFeedView.cs`, `MissionCard.cs`, `Labels.cs`, `panels/PadControls.cs`, `focus/ExecutorCard.cs`; test `SnapshotBuilderTests.cs`, `TripClockTests.cs`, `MissionReplayTests.cs`.

**Produces:**
- `MissionState.Work : SiteWork?` and `Run` are null at a field site while Preparing or Outbound, and for a trip cancelled there. The kernel withholds them, so no surface can leak them.
- `TripMoment(MissionPhase Phase, int PhasePermille, int? TripPermille, int OutPermille)`: `TripPermille` null while the work is unseen, `OutPermille` the way through preparing and the flight out.
- `readonly record struct TripCountdown(bool Home, long Ticks)`; `TripClock.Countdown(MissionState mission, StratumDefinition site, long tick) : TripCountdown?`.

- [ ] **Step 1: Failing tests**
  - `TwoLaunchesThatDifferOnlyInSeed_LookAlikeUntilArrival`: two worlds with different seeds, the same launch; at every tick before Working their snapshots serialise alike with `FieldSeed` blanked, and differ at arrival (Review Focus 1). The pad's reserved room is already the most a trip can land (`SiteWork.MostYields`), so it should not differ.
  - `BeforeArrival_TheCountdownIsToTheSite_AndAfterItHome`: 30 ticks at launch, 0 to site at arrival, then exact to home; a timed site counts home from the launch.
  - `AReplay_KnowsItsLengthFromTheStart`.
- [ ] **Step 2:** See them fail. **Step 3:** Implement. Words: `SITE IN 0:24`, then `HOME IN 3:20`. The feed's and card's bar shows `OutPermille` until arrival, then today's reading.
- [ ] **Step 4:** The scene draws no rock while the phase is before Working, by phase and not by a null run, since a replay has its run. Quick filter green, Godot builds.
- [ ] **Step 5:** Commit `feat: a field is unseen until the craft arrives`.

### Task 8: Rocks, dust and flight look like the mockup

**Files:** Create `src/Dimenship.Shell/{CuttingDust,ThrusterPuffs,FieldReveal}.cs`; modify `MissionScene.cs`, `MissionFeedView.cs`, `shallow_rift.json`, `src/Dimenship.Shell/StageMarks.cs`; test one file each in `tests/Dimenship.Shell.Tests`.

**Produces** (float allowed; `Speck(float X, float Y, float Radius, float Alpha)`):
- `CuttingDust.At(int index, int bot, float ticksIntoCut, …rock centre, rock radius, mouth) : Speck?` and `CuttingDust.Puff(int index, float ticksSinceGone, …)`, functions of their arguments only. 44 specks a cut, lives of 4 to 8 ticks, 14% lost outward, the rest curving to the mouth; a puff is 18 specks over 14 ticks.
- `ThrusterPuffs.At(FlightStage stage, int permille, int index) : Speck?`, only in the three turning stages.
- `sealed class FieldReveal`: `Bind(bool arrived)`, `Step(bool arrived, long ms, bool still)`, `int Permille`: 0 to 1000 over 1,000 ms of frame time when an arrival is watched; 1000 at once when bound after arrival, when a scrub jumps past it, or under reduce motion; 0 when scrubbed back before it.

- [ ] **Step 1: Failing tests**: the same moment gives the same specks in any order of asking; no speck before its cut began; every kept speck ends at the mouth; each `FieldReveal` case above (Review Focus 4).
- [ ] **Step 2:** See them fail. **Step 3:** Implement the three.
- [ ] **Step 4: The scene**, each from the mockup's `draw`: laser and hot spot; four static-field curves; dust; the puff; plume in Burn and Brake only; thruster puffs. Bay 2's miner at 0.82 size and 0.72 strength, drawn behind. Kilograms left under each rock (`Labels.ShortQuantity`) and a cargo bar over each bot, on the feed only. The scan ring at `FieldReveal`, rocks fading in as it passes. `viewHeight` 125. The spall and pieces code that nothing calls goes.
- [ ] **Step 5:** Quick filter green, Godot builds. Run the game: watch a one-bot and a two-bot trip, pause in a cut, scrub a replay both ways, reduce motion on. Screenshots at the default and raised console and a card.
- [ ] **Step 6:** Update `missions/CLAUDE.md` and the Shell's. Commit `feat: bots cut dust off a rock and it shrinks as they do`.

### Task 9: A nebula behind each field

**Files:** Create `src/Dimenship.Shell/{NebulaPicture,FieldBackdrop}.cs`, `dimenship/scripts/ui/missions/FieldBackdropLayer.cs` (and `.uid`); modify `ShellPalette.cs`, `MissionScene.cs`, `MissionFeedView.cs`, `MissionCard.cs`; test `NebulaPictureTests.cs`, `FieldBackdropTests.cs`.

**Produces:**
- `NebulaPicture.Hue(ulong seed) : int` (0 to 3); `NebulaPicture.Render(ulong seed, (byte R, byte G, byte B) first, (byte R, byte G, byte B) second) : byte[]`, RGB, 420 by 130, the mockup's `backdrop()` noise.
- `FieldBackdrop.Of(ulong seed)`: 170 stars, 15% twinkling; dust layers of 70, 45 and 14 at depths 0.25, 0.55 and 1.5, the last in front; `Streak(long ms)`, every 13 s for 1.1 s; `Flash(long ms)`, every 19 s for 1.8 s, first at 13 s.
- `ShellPalette.NebulaHues`: cold `185C78` `264078`, violet `463080` `1C5078`, ember `783E22` `4A2656`, green `106054` `183C60`; `NebulaStrength` 0.55.

Decided: a picture made once, not a shader, because the mockup's warped noise costs too much per pixel per frame. It is rendered on a worker thread, faded in over 300 ms, and the last four are kept by seed, so a feed and its card share one.

- [ ] **Step 1: Failing tests**: the same seed gives the same bytes; all four hues occur in seeds 1 to 40; no channel over 200, so a rock's line stays the brightest thing; streaks and flashes at the times given and none between.
- [ ] **Step 2:** See them fail. **Step 3:** Implement both, then the layer: nebula and stars fixed to the view, dust moving by the camera's place times its depth, the front layer over the actors. Reduce motion holds frame time and hides streaks and flashes. A card draws nebula and stars only. The corridor has no layer. A bind to another trip drops a picture still being made.
- [ ] **Step 4:** Quick filter green, Godot builds. Run the game: background before arrival, camera moving, all four hues (replays of several trips), a card. Header and scrims stay readable.
- [ ] **Step 5:** Update `missions/CLAUDE.md`. Commit `feat: each field has its own nebula, stars and drifting dust`.

### Task 10: The lesson, the demo and the owner's look

**Files:** `docs/design/story.md` §3.6; `src/Dimenship.ShellModel/Demo/PublisherDemo.cs:196`; `PublisherDemoTests.cs`, `DemoPlaythroughTests.cs`; checkpoints; `docs/README.md` if a status there moved; this plan and the spec.

- [ ] **Step 1:** Put the briefing in `story.md`, then the test, then the code: `Both miners go for the nearest rock. When it is a small one they split it, and each has to fly on nearly empty. One should look for a rock nobody has taken.` Steps and what ticks them stay.
- [ ] **Step 2:** Test `TheLessonPaysOff`: on the field its crew trip meets in the play-through, Nearest Rock reports at least one `Split` and the taught program none. If it fails, or `ThePlaythrough_BringsTheCrewTripHome_BeforeMarasReply` does, change `ScenarioSeeder.DefaultSeed` to the next value that passes both and Task 5's window, re-pin that task's default-seed tests, and re-record.
- [ ] **Step 3:** Re-record checkpoints; run the before-commit filter over the solution, green.
- [ ] **Step 4:** Commit `feat: the shared-field lesson says what goes wrong on a small rock`.
- [ ] **Step 5:** Ask the owner to look at the feed at the default and raised heights and at a card, and whether to run the Slow suites, an export and a rehearsal. Then set both statuses to Built, comment on #97 if they say so, and commit.
