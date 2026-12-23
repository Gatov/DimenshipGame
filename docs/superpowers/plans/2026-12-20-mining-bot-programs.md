# Mining Bot Programs Implementation Plan

Status: Built

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** An Extraction Bot at the Shallow Rift flies by a program the player writes, chosen per bay at launch, and the kernel works out the whole trip up front from the site, the crew and their programs.

**Architecture:** The bot words join the facilities' program tree (`Dimenship.Core.Programs`), keyed by a new `ProgramFor` that names a facility type or a bot type. A new pure function, `SiteRun.Of`, steps a rock field tick by tick and returns the work's length, what lands, each bot's legs and the report; the kernel asks it at the move into Working and at the landing, and the shell lays the animation out from the same run. A mission saves each bay's program whole (save version 10).

**Tech Stack:** C# / .NET 8, NUnit 4.5.1 (pinned), Godot 4.7.1 .NET, JSON content.

**Spec:** `docs/superpowers/specs/2026-12-20-mining-bot-programs-design.md`. Read it with this plan; where this plan settles something the spec leaves to the builder, this plan says so.

## Why

#96: bots are the one thing outside the program language, and a second miner should be worth programming. The owner chose to work the trip out up front (spec, Approaches) and to teach the better program in the campaign (spec, Decision 10).

## Global Constraints

- No `float` or `double` in `Dimenship.Core` or `Dimenship.ShellModel`. Distances in the kernel are millimetres; JSON writes metres.
- `SiteRun.Of` reads no clock and draws no random number. It is a function of `(site, dock archetype, crew, catalog)` only.
- Enums that are saved or ranked are appended to, never inserted into: `RuleKind`, `Fact`, `TimelineEventKind`.
- Saves are version 10; version 9 is refused with no upgrader (`WorldSave.CurrentVersion = 10`).
- Shipped numbers (spec, Decision 1): rocks at **60, 85, 125, 160, 205, 215, 265, 300 m**, each **2,000 kg** (`2000000`); `cutTicks` **16**, `unloadTicks` **2**, `workLimit` **600**; `extraction_bot` `speed` **10000** (mm per tick); `mission_dock` `craftHold` **8000000**. Yields total **16,000 kg** (`16000000`).
- Pinned trip results with those numbers (worked out by a sketch of the rules below; the tests hold them):
  - 1 bot, either program: work **160** ticks, lands **8,000 kg**, trip **210**.
  - 2 bots on Nearest Rock: work **103**, lands 8,000 kg; bay 2 waits **16** ticks at Rock 1 while bay 1 cuts it.
  - 2 bots on Spread Out: work **86**, lands 8,000 kg, no wait.
  If a step of the rules below is read differently and a number moves, the rules here win only if the spec agrees; otherwise stop and report the number.
- The run's rules, as the spec's Decisions 2 to 5 and the owner's calls settle them:
  1. Each tick, every bot that is not mid-activity reads its program, **in bay order**, seeing the targets the bots before it set this tick. A flight, a cut and an unload, once begun, always finish; a bot mid-activity reads nothing.
  2. RETURN rules are read first. If a RETURN action is reached, the bot drops its target and TARGET rules are not read that tick. Otherwise TARGET rules are read; a TARGET action is the action reached even if it finds no rock (the bot then has no target).
  3. A bot with a target not where it stands flies to it (`ceil(|from − to| / speed)` ticks, at least 1). At its target it starts a cut if no bot is cutting that rock, it carries no cargo, and `landed + carried + loads being cut + this load ≤ craftHold`; otherwise it waits there.
  4. A cut takes `cutTicks`; at its end the rock is gone, the bot carries its load and has no target. A bot whose target is gone has no target at its next read.
  5. A returning bot flies to the craft and, carrying cargo, unloads for `unloadTicks`; at its end the cargo is landed.
  6. **Recall** holds from the first tick at which `landed + carried + loads being cut ≥ craftHold`, or no rock is left, or the tick reaches `workLimit`. A recalled bot ignores its program: it flies home and unloads.
  7. The work ends at the first tick on which every bot is at the craft, idle and empty, **after** the reads of that tick have started nothing. Its length is that tick.
- Copy rules: the screens' words are upper case as today; the program text is lower case as `RuleText` prints facility programs.
- Tests: names read as sentences with underscores between clauses; a loader test copies the minimal tree and breaks exactly one thing.
- Do not run the full solution, the Slow suites, `tools/replay-diff.sh`, an export or a rehearsal unless the owner says so. Run each project's suite with `--filter "TestCategory!=Slow"`.

## Review Focus

1. **A program that never returns** (no RETURN rule): the trip must end. Expected: recall at `workLimit` 600, the bot flies home and lands what it carries; report line `RECALLED AT THE WORK LIMIT`. Test in Task 2.
2. **A program with no TARGET rule**: no bot leaves, nothing lands, work 0, report names the missing rule. Test in Task 2.
3. **A program edited, renamed or deleted while its trip is away**: the trip lands as launched. Test in Task 3.
4. **A save mid-trip** (Working, two bots, one waiting): load and finish equals never saving, byte for byte. Test in Task 3.
5. **A bot carrying cargo reaching a free rock** (a program whose RETURN rule is missing or never true): it waits, it never cuts a second load over the first. Test in Task 2.

---

### Task 1: Bot words in the program language

**Files:**
- Create: `src/Dimenship.Core/Programs/ProgramFor.cs`
- Modify: `src/Dimenship.Core/Programs/FacilityProgram.cs`, `RuleRunner.cs` (only if a new condition needs it), `RuleText.cs`, `ProgramCheck.cs`, `ProgramPath.cs` (walks the new steps), `src/Dimenship.Core/Content/Json/ProgramJson.cs`, `src/Dimenship.Core/Content/JsonContentSource.cs` (program `for`), `src/Dimenship.Core/Simulation/Commands.cs` (`AddProgram.For` becomes `ProgramFor`), every compile site in `src/` and `tests/` that passed a `FacilityType` as a program's kind
- Modify: `dimenship/content/catalog/programs.json` (add `nearest_rock`; extend `notes`)
- Test: `tests/Dimenship.Core.Tests/Programs/BotProgramTests.cs`, `tests/Dimenship.Core.Tests/Content/ContentLoaderTests.cs`

**Interfaces:**
- Produces:
  - `public readonly record struct ProgramFor(FacilityType? Facility, ItemId? Bot)` with `static ProgramFor Of(FacilityType)`, `static ProgramFor OfBot(ItemId)`, `bool IsBot`, an implicit conversion from `FacilityType`, and `ToString()` giving the JSON word (`factory`, `matter_reactor`, `mission_dock`, or the bot's item id).
  - `FacilityProgram(ProgramId Id, string Label, ProgramFor For, IReadOnlyList<ProgramRule> Rules)` (the record keeps its name).
  - `RuleKind.Target`, `RuleKind.Return` (appended). `Fact.HasNoTarget`, `Fact.CarriesCargo`, `Fact.AtCraft` (appended).
  - `public enum RockSelector { Nearest, Farthest }`; `public readonly record struct LocksFilter(Comparison Compare, int Count)`.
  - Steps: `public sealed record SetTarget(RockSelector Selector, LocksFilter? Locks) : RuleStep;` `public sealed record ReturnToCraft : RuleStep;`
  - `ProgramCheck.Rules(ProgramFor)`: bot → `{ Return, Target }`. `ProgramCheck` refuses `SetTarget` outside TARGET, `ReturnToCraft` outside RETURN, a bot fact in a facility program, a facility fact or a `need`/`stock`/`storage` condition in a bot program, and `LocksFilter.Count` outside 0..8.
  - JSON words: rules `"target"`, `"return"`; steps `{ "target": "nearest" | "farthest" }`, with optional `"compare"` and `"locks"`; `{ "return": "craft" }`; conditions `no_target`, `carries_cargo`, `at_craft`. A program's `"for"` is a facility type word or the id of an item with `"bot": true`; anything else is a load error naming the path.
  - `RuleText` prints `TARGET` / `RETURN` rule heads, `target = nearest rock`, `target = farthest rock with locks < 1`, `return to craft`, `this has no target`, `this carries cargo`, `this is at the craft`, and `RuleText.Kind(ProgramFor)` gives `an extraction bot` from the item's label.

- [ ] **Step 1: Write the failing tests** in `BotProgramTests.cs`:
  - `NearestRock_Ships_ForTheExtractionBot_AndPrintsAsTheSpecShowsIt`: `Shipped` catalog's program `nearest_rock` has `For == ProgramFor.OfBot(new ItemId("extraction_bot"))` and `RuleText` of it equals, line for line,
    `RULE 1: RETURN` / `if this carries cargo` / `  return to craft` / `RULE 2: TARGET` / `if this has no target` / `  target = nearest rock`.
  - `TheLocksFilter_RoundTripsThroughJson`: a program with `new SetTarget(RockSelector.Nearest, new LocksFilter(Comparison.LessThan, 1))` written by `ProgramJson` and read back is equal, and prints `target = nearest rock with locks < 1`.
  - `ATargetStep_IsRefused_InAFactoryProgram` and `ANeedCondition_IsRefused_InABotProgram`: `ProgramCheck` returns a problem naming the step.
  - `TheRunner_ReachesTheReturn_BeforeTheTarget_WhenCarrying`: `RuleRunner.Run(nearest_rock, RuleKind.Return, readings)` with `CarriesCargo` true returns `ReturnToCraft`; with it false returns a null step.
- [ ] **Step 2: Write the failing loader tests** in `ContentLoaderTests.cs`: `AProgramFor_AnItemThatIsNoBot_IsRefused` (`"for": "basic_metals"`), `AProgramFor_AnUnknownWord_IsRefused`, `ATargetRule_IsRefused_OnAFactoryProgram`.
- [ ] **Step 3: Run** `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow&(FullyQualifiedName~BotProgram|FullyQualifiedName~ContentLoader)"`. Expected: the new tests fail to compile or fail.
- [ ] **Step 4: Implement** the interfaces above, then add `nearest_rock` (label `Nearest Rock`, `"for": "extraction_bot"`) to `programs.json` with the two rules, and extend the file's `notes` with the new words.
- [ ] **Step 5: Run** `dotnet build DimenshipGame.sln` is not required; run `dotnet build src/Dimenship.ShellModel` and `dotnet build dimenship/Dimenship.csproj` (fix compile sites only: a `FacilityType` passed where a `ProgramFor` is wanted converts implicitly; switches on a program's kind take `ProgramFor`). Then the Core, ShellModel and Replay suites with `--filter "TestCategory!=Slow"`. Expected: all pass.
- [ ] **Step 6: Commit** `feat: a bot's program can choose a rock and send it home`.

### Task 2: The rock field and the run

**Files:**
- Create: `src/Dimenship.Core/Content/SiteRun.cs` (the run, its records and its report lines)
- Modify: `src/Dimenship.Core/Content/Archetypes.cs` (`RockField`, `Rock`, `StratumDefinition.Field`, `ItemDefinition.Speed`), `src/Dimenship.Core/Content/Json/ContentFiles.cs` (DTOs), `src/Dimenship.Core/Content/JsonContentSource.cs` (load and check), `tests/Dimenship.Core.Tests/WorldBuilder.cs` (build a field site and a bot with speed)
- Test: `tests/Dimenship.Core.Tests/Content/SiteRunTests.cs`, `ContentLoaderTests.cs`

**Interfaces:**
- Consumes: Task 1's `FacilityProgram`, `SetTarget`, `ReturnToCraft`, `Fact`, `RuleRunner`.
- Produces:
  - `public sealed record Rock(long DistanceMm, long Load);`
  - `public sealed record RockField(IReadOnlyList<Rock> Rocks, long CutTicks, long UnloadTicks, long WorkLimit);`
  - `StratumDefinition` gains `RockField? Field = null` beside `SortiePlan? Sortie` (both stay until Task 3 removes `Sortie`). A site authors exactly one of `workTicks`, `sortie`, `field`.
  - `ItemDefinition` gains `long? Speed = null` (mm per tick).
  - `public sealed record CrewMember(ItemId Bot, FacilityProgram Program);`
  - `public enum LegKind { Docked, Fly, Wait, Cut, Unload }`
  - `public sealed record BotLeg(LegKind Kind, long Start, long End, int From, int To, long Cargo);` — `From`/`To` are places: `0` the craft, `k` Rock k (1-based, the field's order). `End` is exclusive. Legs of one bot tile `[0, WorkTicks)` with no gap.
  - `public sealed record RunNote(RunNoteKind Kind, int Bay, int Rock, int OtherBay, long Ticks, long Amount);` with `public enum RunNoteKind { NeverLeft, Waited, HeldCargo, Short, HoldFull, WorkLimit }` and `public static string Text(RunNote note, ContentCatalog catalog)` giving the spec's Decision 6 lines (`BOT 2 WAITED 16 S AT ROCK 1: BOT 1 WAS CUTTING IT`, `BOT 2 NEVER LEFT: NO RULE GAVE IT A TARGET`, `BOT 1 HELD CARGO 40 S: NO RULE RETURNS IT`, `4,000 KG SHORT: NO BOT TARGETED ROCKS 5 TO 8`, `THE HOLD IS FULL`, `RECALLED AT THE WORK LIMIT`). One `Waited` note per wait (merged ticks), one `HeldCargo` per stretch longer than the bot's flight home.
  - `public sealed record SiteRun(long WorkTicks, ItemId Item, long Landed, IReadOnlyList<IReadOnlyList<BotLeg>> Bots, IReadOnlyList<int> CutOrder, IReadOnlyList<RunNote> Report)` — `CutOrder[i]` is the rock cut i-th (for wear); `Bots[b]` is bay `b + 1`'s legs.
  - `public static SiteRun SiteRun.Of(StratumDefinition site, FacilityArchetype? dock, IReadOnlyList<CrewMember> crew, ContentCatalog catalog)` — requires `site.Field`; a null dock or hold is uncapped; an empty crew runs as no bot (work 0). The bot's readings implement `IRuleReadings` (`Need`, `Stock`, `StockCovers` and `StoragePercentFull` answer 0/false; a bot program cannot reach them after Task 1's check).
  - `public static long SiteRun.MostLanded(StratumDefinition site, FacilityArchetype? dock)` = `min(sum of loads, craftHold)`: what the launch's room check reserves.
- Loader rules: `field.rocks` 1 to `SiteWork.MaxSorties` (8) entries, each `distance` (metres, ≥ 1) and `load` positive; listed nearest first (strictly increasing distance is not required, non-decreasing is); `cutTicks`, `unloadTicks`, `workLimit` positive; the site yields exactly one item whose quantity equals the loads' total; every bot the site `requires` authors a positive `speed`. Each refusal names its path.

- [ ] **Step 1: Write the failing tests** in `SiteRunTests.cs`, on a `WorldBuilder` site with the Global Constraints' numbers and an 8,000 kg hold:
  - `OneBot_OnNearestRock_Works160Ticks_AndFillsTheHold`: `WorkTicks == 160`, `Landed == 8000000`, `CutOrder` is `[1, 2, 3, 4]`, report holds one `HoldFull` and nothing else.
  - `TwoBots_OnNearestRock_Work103Ticks_AndBay2WaitsAtRock1`: `WorkTicks == 103`, `Landed == 8000000`, report holds `new RunNote(RunNoteKind.Waited, 2, 1, 1, 16, 0)`; bay 2's legs begin `Fly 0→1 [0,6)`, `Wait 1→1 [6,22)`.
  - `TwoBots_OnSpreadOut_Work86Ticks_AndNeverWait`: Spread Out is `nearest_rock` with `LocksFilter(LessThan, 1)`; `WorkTicks == 86`, no `Waited` note, bay 2's first leg is `Fly 0→2`.
  - `NoTargetRule_NobodyLeaves_AndTheReportSaysWhy`: a program with only the RETURN rule; `WorkTicks == 0`, `Landed == 0`, a `NeverLeft` note for bay 1.
  - `NoReturnRule_IsRecalledAtTheWorkLimit_AndLandsWhatItCarries`: a program with only the TARGET rule; `Landed == 2000000`, `WorkTicks > 600`, a `WorkLimit` note and a `HeldCargo` note; no leg of `Cut` starts while the bot carries cargo (Review Focus 5).
  - `ASmallHold_CapsWhatLands`: hold 3,000 kg, one bot: `Landed == 2000000`, report `HoldFull`; no cut starts that would pass the hold.
  - `EveryBotsLegs_TileTheWork_AndEndDocked`: for each of the runs above, each bay's legs are contiguous from 0 to `WorkTicks` and the last is at place 0.
  - `TheSameInputs_GiveTheSameRun`: two calls compare equal member by member (`SequenceEqual` on the lists).
  - `MostLanded_IsTheLeastOfTheRocksAndTheHold`: 8,000,000 on the shipped numbers.
- [ ] **Step 2: Write the failing loader tests**: `AFieldSite_WithMoreThanEightRocks_IsRefused`, `AFieldSite_WhoseYieldIsNotItsRocksTotal_IsRefused`, `AFieldSite_WhoseBotHasNoSpeed_IsRefused`, `ASite_AuthoringFieldAndWorkTicks_IsRefused`.
- [ ] **Step 3: Run** `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow&(FullyQualifiedName~SiteRun|FullyQualifiedName~ContentLoader)"`. Expected: fail.
- [ ] **Step 4: Implement** the records, the loader and `SiteRun.Of` by the seven rules in Global Constraints. Keep the per-tick state in locals of `Of`; nothing is static or cached.
- [ ] **Step 5: Run** the Core suite with `--filter "TestCategory!=Slow"`. Expected: all pass, the shipped content still on `sortie`.
- [ ] **Step 6: Commit** `feat: a rock field's trip is worked out from the crew's programs`.

### Task 3: The kernel flies the run

**Files:**
- Modify: `src/Dimenship.Core/Simulation/Commands.cs` (`LaunchExpedition`, `SetLaunchProgram`), `SimulationEngine.Expeditions.cs`, `SimulationEngine.Commands.cs`, `SimulationEngine.Programs.cs` (delete refuses nothing new: a deleted program's trip keeps its copy), `Resolver.cs`, `StorageMath.cs`, `SnapshotBuilder.cs`, `WorldSnapshot.cs` (`MissionState`, `LaunchPrograms`), `src/Dimenship.Core/State/Ledgers.cs` (`Mission.Crew`), `WorldState.cs` (`LaunchPrograms`), `src/Dimenship.Core/State/Save/WorldSave.cs` (+ `SaveFile.cs`/`SaveFields.cs` as needed), `src/Dimenship.Core/Content/SiteWork.cs`, `Archetypes.cs` and `JsonContentSource.cs` (remove `SortiePlan` and `sortie`), `src/Dimenship.Core/Presentation/MissionSorties.cs` (becomes `MissionProgress`), `dimenship/content/catalog/strata.json`, `items.json` (`speed`), `facilities.json` (`craftHold`), `tools/Dimenship.Replay/Replay.cs`
- Test: `tests/Dimenship.Core.Tests/Simulation/ExpeditionTests.cs`, `ShippedExpeditionTests.cs`, `SnapshotBuilderTests.cs`, `Presentation/MissionProgressTests.cs` (renamed from `MissionSortiesTests.cs`), `State/SaveTests` (wherever version and round-trip tests live), `Content/SiteWorkTests.cs`

**Interfaces:**
- Consumes: Task 2's `SiteRun`, `CrewMember`, `SiteRun.MostLanded`; Task 1's `ProgramFor`.
- Produces:
  - `LaunchExpedition(ExecutorId Dock, StratumId Site, int Bots = 1, IReadOnlyList<ProgramId>? Programs = null)`. Null gives every bay its bot type's launch program. Given, its count must equal `Bots` and each must exist and be for the site's bot type; otherwise refused before any change, worded `'{program}' is no program for an Extraction Bot.` At a site whose bot has no programs (the evidence site), `Programs` must be null or empty.
  - `SetLaunchProgram(ItemId Bot, ProgramId Program) : Command` — refused for an item that is no bot or has no programs, or a program not for it.
  - `Mission.Crew : List<FacilityProgram>` — bay order, a whole copy of each program at launch; empty at a site without a field. `Mission.Manifest` is unchanged.
  - `WorldState.LaunchPrograms : Dictionary<ItemId, ProgramId>` holding only what the player set; `WorldState.LaunchProgramOf(ContentCatalog, ItemId) : ProgramId?` answers the set one, or the first built-in for the bot, or null.
  - `WorldSnapshot.LaunchPrograms : IReadOnlyDictionary<ItemId, ProgramId>` (every bot with programs, resolved).
  - `SiteWork` slims to `SiteWork(long WorkTicks, ItemId? Item, long Amount, int Bots = 1)`; `Sorties`, `Load`, `Rounds`, `RoundAt`, `RoundStart`, `SortiesIn`, `SortiesFor` and `YieldsOf`'s sortie branch go. `MaxSorties` stays (the rock cap). A field site's `SiteWork` is the run's `WorkTicks`, `Item`, `Landed`.
  - `Resolver.RunOf(Mission) : SiteRun?` (null unless a field site); `Resolver.WorkOf` reads it.
  - `MissionState` gains `SiteRun? Run` after `Work`.
  - `MissionProgress.Of(MissionState, int workingPermille) : RunProgress?` with `public sealed record RunProgress(int RocksCut, int Rocks, long Landed, long Hold)` — `Rocks` is the run's cut count, `RocksCut` the cuts ended by that permille of the work (a cut ends at `Start + CutTicks` ticks, compared as `tick × 1000 ≤ permille × WorkTicks`), `Landed` the unloads ended by then, `Hold` the run's `Landed`. Before Working 0; after it, all.
  - Save version 10: a mission writes `crew` as an array of programs in `ProgramJson`'s form plus each program's `id`, `label` and `for`; `launchPrograms` as `{ bot, program }` pairs. A saved launch program naming a program that does not exist is drift, worded as a facility's is.
- Content switch: `shallow_rift` loses `sortie`, gains the spec's `field` with the Global Constraints' numbers, and its yield becomes 16,000 kg; its and the file's `notes` are rewritten to the new rules (keep the trip-length explanation: 10 + 2 × 20 + 160 = 210). `mission_dock.craftHold` becomes `8000000` and its note says why (spec, Decision 1). `extraction_bot` gains `"speed": 10000`.

- [ ] **Step 1: Write the failing tests:**
  - `ShippedExpeditionTests.OneBot_ToTheRift_LandsInTwoHundredTenTicks_WithEightThousandKilograms`.
  - `ShippedExpeditionTests.TwoBots_OnTheDefault_LandIn153Ticks` and `TwoBots_OnSpreadOut_LandIn136Ticks` (Spread Out added with `AddProgram`, sent with `Programs: [id, id]`).
  - `ExpeditionTests.ALaunch_WithAProgramForAnotherType_IsRefused_AndChangesNothing`.
  - `ExpeditionTests.AProgramChanged_AfterTheLaunch_ChangesNothingInFlight` and `…Deleted_AfterTheLaunch…` (Review Focus 3): launch on a written program, `ChangeProgram` to remove its TARGET rule, advance to landing: 8,000 kg land at the same tick as an unedited twin world.
  - `SetLaunchProgram_ChoosesWhatABayStartsOn` and `…_IsRefused_ForTheEvidenceBot`.
  - Save tests: `AWorld_SavedMidRun_FinishesAsOneNeverSaved` (two bots on the default, saved at Working + 10 while bay 2 waits; compare final hashes, Review Focus 4), `AVersion9Save_IsRefused`, `ALaunchProgram_NamingALostProgram_IsDrift`.
  - `MissionProgressTests`: at permille 0 of Working `RocksCut == 0`; for one bot at the permille of tick 22 `RocksCut == 1` and `Landed == 0`; at tick 30 `Landed == 2000000`; after Working `RocksCut == 4`, `Landed == 8000000`.
- [ ] **Step 2: Run** the Core suite filtered to those classes. Expected: fail.
- [ ] **Step 3: Implement.** The launch copies `state.ProgramOf(catalog, id)` for each bay into `Mission.Crew`; `Resolver.RunOf` builds the crew as `CrewMember(manifest bot, Crew[b])` and calls `SiteRun.Of`. `RequireLaunchable`'s room check uses `SiteRun.MostLanded` for a field site; `StorageMath.ReturnedYield` lands the run's `Landed` (an item amount of `Item`) and `ReturningVolume` keeps reserving `MostLanded`. Remove every `SortiePlan`/`sortie` reader; delete loader tests and `SiteWorkTests` cases that only tested sorties, and rewrite those that tested the timed path against the slim record.
- [ ] **Step 4: Run** Core, Replay suites with `--filter "TestCategory!=Slow"`; build `src/Dimenship.ShellModel` and `dimenship/Dimenship.csproj`. Fix shell compile sites only by the narrowest change that keeps them building (Tasks 4 to 7 replace them properly; a shell test that pins rounds may be marked `[Ignore("Task 5: the timeline is laid out from the run")]` with that exact reason, and Task 5 removes every such mark). Expected: Core and Replay pass; both shell projects build.
- [ ] **Step 5: Commit** `feat: a mining trip is flown by the programs its bots launched with`.

### Task 4: The launch screen picks a program per bay

**Files:**
- Modify: `src/Dimenship.ShellModel/Launch/LaunchComposer.cs`, `dimenship/scripts/ui/launch/LaunchHoloscreen.cs`, `TripBar.cs`, `FlightPlanStage.cs`
- Test: `tests/Dimenship.ShellModel.Tests/LaunchComposerTests.cs`

**Interfaces:**
- Consumes: Task 3's `LaunchExpedition.Programs`, `WorldSnapshot.LaunchPrograms`, `SiteRun.Of`, `SiteWork`.
- Produces:
  - `LaunchBay` gains `ProgramId? Program` (null for an empty bay and for a bot without programs).
  - `LaunchComposer.ProgramsFor(int bay) : IReadOnlyList<ProgramRow>` (the bot type's programs, built-ins first, as `ProgramTargets.Programs` lists them) and `bool ChooseProgram(int bay, ProgramId program)`; a choice survives refreshes until the bay is emptied or refilled with another type.
  - A bay starts on `WorldSnapshot.LaunchPrograms[bot]`.
  - `TripEstimate` keeps its shape; `Work` and `OneBotTotal` come from `SiteRun.Of` with the bays' programs (one bot on the first bay's program for `OneBotTotal`). `Rounds` goes; `TripBar` draws one segment per bot's sortie from the run (or drops the round ring; the builder's call within the launch notes' style).
  - `SavesNoTime` is kept only when the run with the bay is not shorter than without it.
  - `Command` carries `Programs` in bay order whenever any bay has one.

- [ ] **Step 1: Write the failing tests:** `ABay_StartsOnTheLaunchProgram`, `ChoosingSpreadOut_InBothBays_EstimatesWork86`, `TheDefault_InBothBays_EstimatesWork103`, `TheCommand_CarriesEachBaysProgram_InBayOrder`, `AnEvidenceBay_HasNoProgram_AndNoChoice`, `TheEstimate_EqualsTheTripFlown` (launch the command on an engine, advance to Delivered, compare `TripEstimate.Total` with the landing tick minus the launch tick).
- [ ] **Step 2: Run** `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~LaunchComposer"`. Expected: fail.
- [ ] **Step 3: Implement** the composer; in `LaunchHoloscreen`, each filled bay with a program shows `PROGRAM: NEAREST ROCK` under the bot as a button that opens a picker titled `BAY 2 · CHOOSE A PROGRAM`, built like the bot picker.
- [ ] **Step 4: Run** the ShellModel suite (`TestCategory!=Slow`) and build `dimenship/Dimenship.csproj`. Expected: pass and build.
- [ ] **Step 5: Commit** `feat: each bay on the launch screen flies a program the player picks`.

### Task 5: The animation plays the run

**Files:**
- Modify: `src/Dimenship.ShellModel/Demo/DemoTimelines.cs`, `src/Dimenship.ShellModel/Missions/RockWear.cs`, `PacedSortie.cs`, `TripClock.cs`, `TripHeader.cs`, `MissionTimeline.cs` (only if a lane needs a field), `dimenship/scripts/ui/Labels.cs`, `dimenship/scripts/ui/missions/MissionScene.cs`, `MissionFeedView.cs`, `MissionCard.cs`
- Test: `tests/Dimenship.ShellModel.Tests/DemoTimelinesTests.cs`, `RockWearTests.cs`, `PacedSortieTests.cs`, `TripClockTests.cs`, `TripHeaderTests.cs`, `MinerFacingTests.cs`, `SceneArtTests.cs`

**Interfaces:**
- Consumes: `MissionState.Run`, `SiteRun`, `BotLeg`, `MissionProgress`, `RunProgress`.
- Produces:
  - `DemoTimelines.Rift(SiteRun run) : MissionTimeline` — one lane per bot. Each leg becomes events in permille of the work (`tick × 1000 / WorkTicks`, the last leg ending at 1000 exactly): `Docked` → `Unload`-free rest at the lane's dock (no event, as a lane with nothing to do today); `Fly 0→k` → `Fly dock → stand_k` facing `rock_k`; `Fly k→0` → `Fly stand_k → dock` facing `landing`; `Fly j→k` → `Fly stand_j → stand_k` facing `rock_k`; `Wait` → `Hold` at `stand_k` facing `rock_k`; `Cut` → `Cut` for its first half and `Collect` for its second, at `stand_k`; `Unload` → `Unload` at the dock. Lane `b` uses `dock` for bay 1 and `dock_{b+1}` past it, as today.
  - `RockWear.Of(SiteRun run, int workingPermille)` — rock k is whole until its cut starts, `Split` for the first half of the cut, `Shards` for the second, `Gone` after; rocks never cut stay whole all trip.
  - `TripHeader.Progress(RunProgress p)` → `ON SITE · 2/4 ROCKS · 4,000/8,000` (quantities through `Units.FormatCompact`, as today's header).
  - `TripClock.TripLength(StratumDefinition site, SiteWork work)` keeps its signature (work already carries the run's ticks).
  - `PacedSortie`: outside the demo, a field trip is drawn on the kernel's clock (`TripClock`) and the paced loop is used only for timed sites; delete what only the round loop needed. *(Builder's call taken here: the spec leaves pacing open and the owner will see the feed; drawing the run as it is flown is the one way that cannot show a different trip.)*

- [ ] **Step 1: Write the failing tests:** `Rift_LaysOneLanePerBot_FromTheRun` (two bots on the default: lane 2 has a `Hold` at `stand_1` from permille `6×1000/103` to `22×1000/103`), `Rift_LanesTileTheWork_AndEndAtTheirDocks` (for runs of 1 and 2 bots on both programs), `Rift_VisitsOnlyRocksTheRunCut`, `RockWear_FollowsTheRunsCuts` (rock 1 `Split` at the permille of tick 6, `Gone` at tick 22; rock 5 `Whole` throughout), `TripHeader_CountsRocksAndCargo`. Remove every `[Ignore("Task 5: …")]` left by Task 3 and rewrite those tests against the run, or delete those that only held rounds.
- [ ] **Step 2: Run** `dotnet test tests/Dimenship.ShellModel.Tests --filter "TestCategory!=Slow"`. Expected: the new tests fail.
- [ ] **Step 3: Implement**, then make `MissionScene`, `MissionFeedView`, `MissionCard` and `Labels` read the run (`mission.Run`) where they read rounds or sorties.
- [ ] **Step 4: Run** the ShellModel suite and build `dimenship/Dimenship.csproj`. Expected: pass and build. The scene's look is the owner's to check in the game.
- [ ] **Step 5: Commit** `feat: the Rift's animation plays the trip the kernel worked out`.

### Task 6: The trip's report on the Missions panel

**Files:**
- Modify: `src/Dimenship.ShellModel/Missions/MissionMonitorModel.cs`, `dimenship/scripts/ui/missions/MissionMonitorPanel.cs` (or `MissionFeedView.cs`, where the featured feed is laid out)
- Test: `tests/Dimenship.ShellModel.Tests/MissionMonitorModelTests.cs` (create if absent)

**Interfaces:**
- Consumes: `SiteRun.Report`, `RunNote.Text`.
- Produces: `MissionMonitorModel.ReportOf(MissionState mission, ContentCatalog catalog) : IReadOnlyList<string>` — empty until the mission is `Delivered`, then the run's notes as text in report order.

- [ ] **Step 1: Write the failing tests:** `TheReport_IsEmpty_WhileTheCraftIsAway`, `TheReport_SaysBay2Waited_AfterADefaultCrewLands` (`BOT 2 WAITED 16 S AT ROCK 1: BOT 1 WAS CUTTING IT`, then `THE HOLD IS FULL`).
- [ ] **Step 2: Run** them. Expected: fail.
- [ ] **Step 3: Implement;** the featured feed shows the lines under its scene once the craft is home, in the feed's body type role, until the next trip of that pad launches.
- [ ] **Step 4: Run** the ShellModel suite; build `dimenship/Dimenship.csproj`.
- [ ] **Step 5: Commit** `feat: a landed mining trip says why it took as long as it did`.

### Task 7: The Programs screen edits the Extraction Bot's programs

**Files:**
- Modify: `src/Dimenship.ShellModel/Programs/ProgramTargets.cs`, `ProgramScreen.cs`, `ProgramEditor.cs`, `ProgramBlocks.cs`, `dimenship/scripts/ui/focus/programs/` (the target list, `FacilityEditor` and palette only where they assume a facility)
- Test: `tests/Dimenship.ShellModel.Tests/ProgramScreenTests.cs`, `ProgramTargetsTests.cs`, `ProgramBlocksTests.cs`

**Interfaces:**
- Consumes: `ProgramFor`, `SetLaunchProgram`, `WorldSnapshot.LaunchPrograms`.
- Produces:
  - `ProgramTarget` gains `ItemId? Bot`; the BOTS group lists **Extraction Bot** (runs its launch program) above **Evidence Bot** (unchanged, `UPLOADED`).
  - `TargetGroup.Type` and `ProgramTargets.Programs(snapshot, …)` take `ProgramFor`.
  - `ProgramScreen.PickBot(ItemId bot)` replaces `PickBot()`; for the Evidence Bot it behaves as today. `ProgramScreen.Run()` on a bot target issues `SetLaunchProgram`; the view's button reads `LAUNCH DEFAULT` on a bot target where a facility's reads `RUN ON …`.
  - `ProgramRow.RunBy` for a bot program: `LAUNCH DEFAULT` when it is the launch program, and `PAD 1 · BAY 2` for each bay of a trip under way flying it.
  - `ProgramEditor.New(ProgramFor)`: a bot program starts with an empty TARGET rule and the RETURN rule `if this carries cargo / return to craft`. `+ ADD TARGET RULE` and `+ ADD RETURN RULE`.
  - `ProgramBlocks.For(ProgramFor …)` offers a bot only `this has no target`, `this carries cargo`, `this is at the craft`, `target = [nearest|farthest] rock [with locks [cmp] [n]]` and `return to craft`; the locks filter is a toggle on the target block, `n` bounded 0..8.

- [ ] **Step 1: Write the failing tests:** `TheBotsGroup_ListsTheExtractionBot_RunningNearestRock`, `EditingNearestRock_MakesACopy_AndLaunchesWithIt` (the owner's steps: pick the bot, add the filter, APPLY → `LaunchPrograms[extraction_bot]` is the copy), `LaunchDefault_SetsWhatABayStartsOn`, `ABotProgram_IsOfferedOnlyBotBlocks`, `TheEvidenceBot_StillHasNothingToEdit`.
- [ ] **Step 2: Run** them. Expected: fail.
- [ ] **Step 3: Implement.** A built-in edited on a bot target is cloned and the clone becomes the launch program, as a facility runs its clone.
- [ ] **Step 4: Run** the ShellModel suite; build `dimenship/Dimenship.csproj`.
- [ ] **Step 5: Commit** `feat: the extraction bot's programs are written on the Programs screen`.

### Task 8: The demo flies the default, and the campaign teaches Spread Out

**Files:**
- Modify: `docs/design/story.md` (the lesson's words, §3.6 item 1, first), `src/Dimenship.ShellModel/Demo/PublisherDemo.cs`, `DemoPlaythrough.cs`, `src/Dimenship.ShellModel/Demo/Rehearsal/` and `dimenship/scripts/rehearsal/` (the autopilot stops at `reply`), `dimenship/demo/checkpoints/` (re-recorded), `docs/publisher-demo-rehearsal-sheet.md`
- Test: `tests/Dimenship.ShellModel.Tests/PublisherDemoTests.cs`

**Interfaces:**
- Consumes: everything above; `ProgramScreen` for the playthrough's hands.
- Produces:
  - A directive `share_field`, DIRECTIVE 8, after `reply`, opening when `reply` ends and a two-bot Rift trip is `Delivered`. Title `Teach the miners to share the field`; body, steps and hints exactly as spec Decision 10 gives them. Objective predicates: `LaunchProgramIsWritten(snapshot)`; `SkipsTakenRocks(snapshot)` = the launch program has a `SetTarget` whose `LocksFilter` is true at 0 and false at 1 or more; `FlownByTwo(snapshot)` = a Rift mission launched after the directive opened with two bots, both on that program, is `Delivered`.
  - The publisher's demo still ends at `reply`: the autopilot and the rehearsal report end there and never play `share_field`; the rehearsal sheet adds one line after beat 9, "Campaign continues with DIRECTIVE 8; the demo does not".
  - `DemoPlaythrough` plays `share_field` through `ProgramScreen` (edit the target block, APPLY) and the launch screen, after `reply`, when asked to play the campaign to its end.

- [ ] **Step 1: Write the words** into `docs/design/story.md` §3.6 item 1 as the spec gives them, and copy them from there into the directive.
- [ ] **Step 2: Write the failing tests:** `TheCampaign_TeachesSpreadOut_AfterMarasReply` (playthrough to the end: the three objectives tick in order, and the second trip's run has no `Waited` note), `TheRehearsal_EndsAtTheReply`, `TheTwoBotTrip_StillLandsBeforeMarasReply`.
- [ ] **Step 3: Run** `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~PublisherDemo"`. Expected: fail.
- [ ] **Step 4: Implement.** If `TheTwoBotTrip_StillLandsBeforeMarasReply` fails because the trip is 23 ticks longer, raise Mara's reply delay by the smallest amount that passes and record the old and new values in the commit body for the owner (spec: timings are reported, not tuned silently).
- [ ] **Step 5: Re-record** the checkpoints: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`; run the ShellModel suite with `--filter "TestCategory!=Slow"`. Expected: pass, including `TheShippedCheckpoints_AreWhatRecordingGivesToday`.
- [ ] **Step 6: Commit** `feat: the campaign teaches the miners to share the field`.

### Task 9: The documents follow the code

**Files:**
- Modify: `docs/design/game-design.md` (§5.8 and §5.12, the glossary's Target and Locks, a v0.9.4 change line), `docs/superpowers/specs/2026-12-18-facility-programs-design.md` (a note at Stages and Non-goals: stage 2 is built), `docs/superpowers/specs/2026-12-12-space-mining-bot-design.md` (a note at Decision 1/2: sorties replaced by the rock field), `dimenship/content/CLAUDE.md`, `src/Dimenship.Core/CLAUDE.md`, `src/Dimenship.ShellModel/CLAUDE.md`, `dimenship/scripts/ui/{launch,missions}/CLAUDE.md`, `dimenship/scripts/ui/focus/programs/CLAUDE.md`, this plan's `Status:` line, the spec's `Status:` line

- [ ] **Step 1: Update** each note where it describes sorties, rounds, `SiteWork`'s removed members, bots without programs, or save version 9.
- [ ] **Step 2: Check** `grep -rn "Sortie\|RoundAt\|SortiesIn\|save version 9\|CurrentVersion = 9" src tools dimenship/scripts --include=*.cs --include=*.md` returns only deliberate historical mentions.
- [ ] **Step 3: Commit** `docs: the documents describe bots that fly their programs`, then comment on #96 with what was built and what the owner should look at in the game (the Rift with two bots, the launch picker, the Programs screen, the report, the lesson).
