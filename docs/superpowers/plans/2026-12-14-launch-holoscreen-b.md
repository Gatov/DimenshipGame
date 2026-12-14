# Launch holoscreen, step B: more bots per trip — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built

**Goal:** A Launch Pad sends up to `min(site's botLimit, craft's bays)` bots on one trip, a mining trip's
sorties are flown in rounds by that many miners at once, the holoscreen fills and draws that many bays, and
the Missions feed draws one miner per bot.

**Architecture:** Two content fields (`craftBays` on the mission dock archetype, `botLimit` on a site) bound
the count. The count rides on `LaunchExpedition` and lands in the mission's existing `Manifest`, and it is
read back from there and never stored a second way, so the save does not change. `SiteWork` gains the crew
and turns sorties into rounds, and every reader of the work (the phase, the snapshot, the feed, the
composer) gets the count from it. In ShellModel the composer gains a bay per craft bay, a pre-filled count
derived from the last mission of the kind, and the one-bot ghost. A timeline gains a lane per bot. A Shell
rule places more than two bays. Godot draws what those say.

**Tech Stack:** C# / .NET 8, Godot 4.7.1 .NET, NUnit 4.5.1.

**Spec:** `docs/superpowers/specs/2026-12-13-launch-holoscreen-design.md`. Step B is Decision 14's B, built
from Decisions 3, 5, 6, 7, 8 and 9. Its "Decided in building (Step A)" section binds this plan too.

**Branch:** `claude/launch-holoscreen`, on top of step A, which is not merged yet.

## Global Constraints

- Integers only in `Dimenship.Core`: no `float` or `double`, and ratios in permille.
- The count is read from `Mission.Manifest` and **never stored a second way**. Saves stay **version 5**, and
  nothing is added to `WorldState` or the save DTOs.
- **A world that launches one bot is byte-identical to step A.** With one bot, `SiteWork`, `MissionSorties`,
  `DemoTimelines.Rift`, `StagePose`, `PacedSortie` and the header answer exactly what they answer today.
  - `tools/replay-diff.sh <step A HEAD>` must be 48 identical.
  - The demo's checkpoints must not change: the demo launches one bot.
- Shipped values: the `mission_dock` archetype authors **`craftBays: 2`**. The Shallow Rift authors
  **`botLimit: 2`**, the Native Strata Archive **`botLimit: 1`**.
- A bay holds **one** bot of the site's `requires` item. `CheckCrew` stays: a site's `requires` is at most
  one entry, one whole bot.
- The count allowed is `1..min(botLimit, craftBays)`. A site that requires no bot launches with a count of 1
  and takes nothing.
- **Copy, verbatim:**
  - a closed bay: `CLOSED · SITE LIMIT {n}`;
  - a bot that adds no round: `SAVES NO TIME`;
  - the header past one bot: `SORTIE 3/4 · 2 BOTS`. One bot keeps `SORTIE 2/4`.
  - the TRIP readout's saving against the one-bot ghost: `2:10 −1:20`, with `−` as U+2212.

  Step A's `CLOSED · ONE BOT PER TRIP` goes.
- **Shipped arithmetic:**

  | Trip to the Rift | Rounds | Work      | Trip            |
  | :--------------- | -----: | --------: | :-------------- |
  | One bot          |      4 | 160 ticks | 210 ticks, 3:30 |
  | Two bots         |      2 |  80 ticks | 130 ticks, 2:10 |

- **Decision 9:** the screen opens with the bot count of the most recent mission of the same kind, from any
  pad, clipped to the hangar's free bots and both limits. The first time it is one bot if one is free.
- **Scarcity is content and not this plan** (spec Decision 14). No opening stock or recipe changes; the
  balance pass is the owner's.
- CLAUDE.md is LF; `docs/` files are CRLF. Preserve both.

## Review Focus

1. **A two-bot trip saved mid-flight and loaded** lands both bots in the hangar and the same yield, and the
   save is byte-identical to the run that never stopped. *(Task 2)*
2. **A bot leaves the hangar while the screen shows two filled bays** (the other pad launches). The second
   bay empties and `Command` drops to one bot. The screen never offers a launch the kernel refuses. *(Task 4)*
3. **Sorties that do not divide by the crew** (3 sorties, 2 bots).
   - The last round's idle bot stays aboard, so no glyph is drawn for it.
   - The header never passes `3/3`, and what is mined never passes the amount.

   *(Tasks 2 and 3)*
4. **Switching from the Rift (2 open bays, both filled) to the Archive (1 open)** closes bay 2 with
   `CLOSED · SITE LIMIT 1`, and `Command` carries one bot. *(Task 4)*
5. **Two bots at a paced speed and at ×30.** Both lanes are drawn inside the kernel's round slot and never in
   the next round. At ×30, or paused, the kernel's moment is drawn. *(Task 3)*

---

### Task 1: The two limits are content

**Files:**
- Modify: `src/Dimenship.Core/Content/Archetypes.cs`
  - `FacilityArchetype` gains `int? CraftBays`, beside `CraftHold`.
  - `StratumDefinition` gains `int BotLimit`.
- Modify: `src/Dimenship.Core/Content/Json/ContentFiles.cs`, the DTO fields `craftBays` and `botLimit`.
- Modify: `src/Dimenship.Core/Content/JsonContentSource.cs`.
  - `craftBays` follows `craftHold`'s rule: required and positive on a `mission_dock`, refused on any other
    archetype.
  - `botLimit` is required and positive on every site.
- Modify: `dimenship/content/catalog/facilities.json` (`craftBays: 2`, plus a sentence in the dock's notes).
- Modify: `dimenship/content/catalog/strata.json`: Rift 2, Archive 1, and the file's notes say what
  `botLimit` is.
- Modify: the test content builders: `tests/Dimenship.Core.Tests` `ContentTree` / `MemoryContentFileSystem`
  and `WorldBuilder`, so every minimal tree and built catalog stays valid.
- Test: `tests/Dimenship.Core.Tests/Content/` loader tests, each breaking exactly one thing.

**Interfaces:**
- Produces: `FacilityArchetype.CraftBays` (non-null on every mission dock) and `StratumDefinition.BotLimit`.

- [ ] **Step 1: Write the failing loader tests.**
  - `ADockWithoutCraftBays_IsRefused_NamingTheArchetype`
  - `CraftBaysOnAnArchetypeThatIsNotADock_IsRefused`
  - `ASiteWithoutABotLimit_IsRefused_NamingTheSite`
  - `ABotLimitOfZero_IsRefused`
  - `TheShippedVessel_AuthorsTwoBaysAndTheSitesLimits`: the dock has 2; `shallow_rift` has 2 and
    `native_archive` has 1.
- [ ] **Step 2: Run them.** Run `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~Loader"`.
  Expected: the new tests fail to compile or fail.
- [ ] **Step 3: Add the fields, the loader rules, the content and the test builders' values.**
- [ ] **Step 4: Run all four suites.** Run `dotnet test DimenshipGame.sln`. Expected: all pass.
- [ ] **Step 5: Re-record the checkpoints, and replay.**
  - Re-record with `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`
    and read `git status`. Expected: no change, or only the content version. Say which.
  - Run `tools/replay-diff.sh <BASE>`. Expected: 48 identical.
- [ ] **Step 6: Commit** `feat: a launch pad's bays and a site's bot limit are content`.

### Task 2: A launch takes a crew, and the crew flies the sorties in rounds

**Files:**
- Modify: `src/Dimenship.Core/Simulation/Commands.cs`. `LaunchExpedition(ExecutorId Dock, StratumId Site, int Bots = 1)`:
  the default keeps every existing call site and the demo playthrough unchanged.
- Modify: `src/Dimenship.Core/Simulation/SimulationEngine.Commands.cs`, which passes `Bots`.
- Modify: `src/Dimenship.Core/Simulation/SimulationEngine.Expeditions.cs`.
  - `Launch(dock, site, bots = 1)`. `RequireLaunchable` checks the count before stock.
  - The manifest is the site's `requires` scaled by the count.
- Modify: `src/Dimenship.Core/Content/SiteWork.cs`:
  - add `int Bots` (the crew, 1 at least, with a default of 1 so a one-bot work compares equal to today's);
  - `Rounds`;
  - `RoundAt(int workingPermille)` and `RoundStart(int round)`, renamed from `SortieAt` / `SlotStart` and
    meaning the round;
  - `SortiesIn(int round)`.

  Then `Of(site, craftHold, bots = 1)`.
- Modify: `src/Dimenship.Core/Simulation/Resolver.cs`. `WorkOf` reads the crew from the mission's manifest:
  the sum of its bot items' quantities over `Units.MilliPerUnit`, and 1 when the manifest holds none.
- Modify: `src/Dimenship.Core/Presentation/MissionSorties.cs`. `SortieReading` gains `int Bots`:
  - `Current` while working is the highest sortie under way, `min(Sorties, (round + 1) × Bots)`;
  - `Mined` is `min(Amount, round × Bots × Load)`.
- Modify: the five call sites of `SortieAt` and `SlotStart`: `DemoTimelines`, `PacedSortie`, `MissionSorties`
  and their tests.
- Test: `tests/Dimenship.Core.Tests/Simulation/ExpeditionTests.cs`, `.../Content/SiteWorkTests.cs` (or
  wherever `SiteWork` is tested now), `.../State/WorldSaveTests.cs` and `.../Presentation/` for `MissionSorties`.

**Interfaces:**
- Consumes: `CraftBays` and `BotLimit` (Task 1).
- Produces:
  - `LaunchExpedition.Bots`;
  - `SiteWork.Bots`, `Rounds`, `RoundAt`, `RoundStart` and `SortiesIn`;
  - `SortieReading.Bots`.

  Later tasks read the crew from `MissionState.Work.Bots` and nowhere else.

**The refusals, worded by the kernel**, in this order, after the pad, site, under-way and hangar checks:
- a count below 1 or above `min(botLimit, craftBays)`: `'{pad}' can send 1 to {n} bots to {site}.`;
- a count above 1 to a site that requires no bot: the same sentence with `n` = 1;
- too few free: the existing shortage sentence, for the total.

- [ ] **Step 1: Write the failing tests.**
  - `TwoBotsToTheRift_WorkEightyTicks_AndTheTripIsOneHundredThirty`: `SiteWork.Of(rift, 100000, 2)` is
    `WorkTicks` 80, `Rounds` 2, `Sorties` 4 and `Amount` 80000. `TripClock.TripLength` is 130; assert this in
    ShellModel's `TripClockTests` if `TripClock` is ShellModel's.
  - `OneBot_IsTheSameWorkAsBefore`: `SiteWork.Of(rift, 100000)` equals `SiteWork.Of(rift, 100000, 1)`, and its
    `WorkTicks` is 160.
  - `ThreeSortiesTwoBots_TheLastRoundCarriesOne`: `SortiesIn(0)` is 2 and `SortiesIn(1)` is 1.
  - `ATimedSite_IgnoresTheCrew`: the archive's `WorkTicks` is the same for 1 and 2.
  - `LaunchingTwo_TakesTwoFromTheHangar_AndBothComeHome`: two extraction bots in the hangar
    (`Vessel.PutInHangar`). After the launch the hangar holds 0 and the manifest holds 2000. The trip lands
    2000 in the hangar and 80000 in the pad's hold at tick launch + 130.
  - `LaunchingThreeToTheRift_IsRefused_NamingTheLimit`
  - `LaunchingTwoToTheArchive_IsRefused`
  - `LaunchingTwo_WithOneFree_IsRefused_ForTheTotal`
  - `LaunchingZero_IsRefused`
  - `CancellingATwoBotLaunch_PutsBothBack`
  - `ASaveMadeWithTwoBotsAway_LandsBothInTheHangar_AfterLoading`: advance into `Working`, save, load, run to
    `Delivered`. The save is byte-identical to the run that never stopped.
  - `MissionSorties_TwoBots`: in round 2 of 2 at the Rift the reading is `Current` 4, `Count` 4, `Mined` 40000
    and `Bots` 2. With 3 sorties and 2 bots in round 2, `Current` is 3 and never 4.
- [ ] **Step 2: Run them.** Expected: they fail.
- [ ] **Step 3: Implement.** Validate everything before the first withdrawal (the command rule). Keep
  `RoomForDelivery` and `ReturningVolume` reading the manifest; they already scale with it.
- [ ] **Step 4: Run all four suites.** Run `dotnet test DimenshipGame.sln`. Expected: all pass, with the
  existing one-bot tests unchanged.
- [ ] **Step 5: Re-record and replay.** Run `tools/replay-diff.sh <BASE>`: expected 48 identical. Re-record the
  checkpoints: expected no change.
- [ ] **Step 6: Commit** `feat: a launch sends a crew, and two miners fly the rift's sorties in half the rounds`.

### Task 3: A timeline has a lane per bot

**Files:**
- Modify: `src/Dimenship.ShellModel/Missions/MissionTimeline.cs`.
  - `MissionTimeline` gains `Lanes` (`IReadOnlyList<IReadOnlyList<TimelineEvent>>`). `Lanes[0]` is `Bot`, and
    `Lanes.Count` is the crew.
  - `LaneAt(int lane, int permille)` answers `(Leg Where, TimelineEventKind Doing, Facing? Facing)?`, null
    while that lane is aboard (a round it flies no sortie in).
  - `StagePose` gains `IReadOnlyList<CrewPose?> Crew`, with `CrewPose(Leg Where, TimelineEventKind Doing, Facing? Facing)`,
    one entry per lane, null while aboard. `Crew[0]` agrees with `Bot`, `Doing` and `BotFacing`.
  - `Places` includes every lane's places.
- Modify: `src/Dimenship.ShellModel/Demo/DemoTimelines.cs`. In `Rift(work)`, round `r` occupies
  `[RoundStart(r), RoundStart(r + 1))`.
  - Lane `b` flies sortie `k = r × Bots + b` while `k < Sorties`, to `stand_{k mod 6 + 1}` facing
    `rock_{k mod 6 + 1}`, by the existing five shares.
  - It leaves from and unloads at its own dock: `dock` for lane 0, `dock_{b + 1}` past it.
  - The archive has one lane.
- Modify: `dimenship/assets/missions/scenes/shallow_rift.json`. Add `dock_2` outside the craft's other
  cradle: the craft glyph's open side, mirrored, which you verify against `craft.svg`.
- Modify: `src/Dimenship.ShellModel/Missions/PacedSortie.cs`, which paces the round. Every lane shares the
  round's shares, so one drawn permille moves them all.
- Modify: `src/Dimenship.ShellModel/Missions/TripHeader.cs`, which reads `SORTIE 3/4 · 2 BOTS` past one bot.
- Test: `tests/Dimenship.ShellModel.Tests/DemoTimelinesTests.cs`, `MinerFacingTests.cs`,
  `PacedSortieTests.cs`, `TripHeaderTests.cs` and `SceneArtTests.cs`.

**Interfaces:**
- Consumes: `SiteWork.Bots`, `RoundStart` and `SortiesIn` (Task 2).
- Produces: `MissionTimeline.Lanes`, `LaneAt`, `StagePose.Crew` and `CrewPose`. Task 6 draws them.

- [ ] **Step 1: Write the failing tests.**
  - `OneBotsRift_IsTheTimelineItWasBefore`: equal event for event to the step A layout. Keep or extend
    today's test.
  - `TwoBotsRift_FliesTwoLanes_EachToItsOwnRock`: round 0 has lane 0 at `stand_1` and lane 1 at `stand_2`;
    round 1 has `stand_3` and `stand_4`. Lane 1 leaves from `dock_2`.
  - `ThreeSortiesTwoBots_TheSecondLaneIsAboardInTheLastRound`: `LaneAt(1, p)` is null across round 1.
  - `EveryLane_TilesItsRoundsWithNoGapAndNoOverlap`
  - In `MinerFacingTests`, a two-bot case: every permille of every lane has no facing jump.
  - `PacedTwoBots_StayInTheirRoundSlot`, at a paced speed and at ×30.
  - `TheHeader_NamesTheCrew_PastOneBot`
  - `TheRiftScene_PlacesASecondDock`
- [ ] **Step 2: Run them.** Run `dotnet test tests/Dimenship.ShellModel.Tests`. Expected: the new tests fail.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run all four suites.** Expected: all pass. Re-record the checkpoints: expected no change.
- [ ] **Step 5: Commit** `feat: a crew's miners each fly their own lane of the rift`.

### Task 4: The composer fills a bay per bot and remembers the crew

**Files:**
- Modify: `src/Dimenship.ShellModel/Launch/LaunchComposer.cs`.
- Test: `tests/Dimenship.ShellModel.Tests/LaunchComposerTests.cs`, against the shipped vessel as today.

**Interfaces:**
- Consumes: `CraftBays`, `BotLimit` and `LaunchExpedition.Bots` (Tasks 1 and 2).
- Produces:
  - `Bays`: one `LaunchBay` per craft bay. Bays past `OpenBays` are closed with `CLOSED · SITE LIMIT {n}`. A
    site needing no bot has bay 1 `NO BOT NEEDED` and the rest closed the same way.
  - `int OpenBays`, which is `min(BotLimit, CraftBays)`.
  - `bool Fill(int bay, ItemId? bot)`, replacing `Fill(ItemId?)`. It refuses a closed bay, a bot the site
    does not take, and filling past the hangar's free count.
  - `int Crew`: the bays holding a bot.
  - `Command`: `new LaunchExpedition(Pad, Site.Id, Crew)`, or `Bots: 1` for a site needing none. Null when a
    site needing a bot has none aboard.
  - `TripEstimate`, which gains `long OneBotTotal` and `long Saving` (`OneBotTotal - Total`), with `Rounds`
    from the work.
  - `LaunchBay.Note` reads `SAVES NO TIME` on a filled bay `b ≥ 2` whose bot leaves the rounds as they were
    with `b - 1`.
  - `const string SavesNoTime` and `static string ClosedSiteLimit(int n)`. `DrawnBays` and
    `ClosedOneBotPerTrip` go.

**The pre-fill (Decision 9).** On each `Refresh`, every open bay the player has not emptied fills, in bay
order, up to the **remembered count**, clipped to the free bots and `OpenBays`.
- The remembered count is the manifest's bot count of the most recent mission of the composer's kind on the
  snapshot, from any pad: the greatest `DepartedAtTick`, then the greatest id.
- The first time, with no such mission, it is 1.
- A bay the player emptied stays empty (Ruling P10, now per bay). A choice of kind or site clears that.
- A bay emptied because its bot left fills again when one is free.

- [ ] **Step 1: Write the failing tests.**
  - `TheFirstLaunch_FillsOneBay_EvenWithTwoFree`
  - `AfterATwoBotRiftTrip_TheScreenOpensWithTwo`: launch 2 through the composer's own command, run to
    `Delivered`, then open a new composer.
  - `TheRemembered_IsClippedToTheFreeBots`
  - `TheArchive_ClosesBayTwo_WithItsLimit`: `CLOSED · SITE LIMIT 1`.
  - `FillingBayTwo_SendsTwo_AndSavesEightyTicks`: `Command.Bots` is 2; `Estimate.Total` is 130, `OneBotTotal`
    210 and `Saving` 80.
  - `BayTwo_CannotTakeABotThatIsNotFree`
  - `ABayThePlayerEmptied_StaysEmpty_PerBay`
  - `ABotLeavingWhileTwoAreAboard_EmptiesTheSecondBay_AndTheCommandSendsOne`
  - `SwitchingFromTheRiftWithTwo_ToTheArchive_SendsOne`
  - `AThirdBotThatAddsNoRound_SavesNoTime`: on a catalog built for the test with `botLimit` 3 and
    `craftBays` 3 over the Rift's four sorties.
  - `TheCommand_IsAcceptedByTheKernel_WithTwo`
- [ ] **Step 2: Run them.** Expected: they fail.
- [ ] **Step 3: Implement.** Add no launch rule of the composer's own beyond the limits the content states. A
  refusal stays the kernel's.
- [ ] **Step 4: Run all four suites.** Expected: all pass. The holoscreen must still compile; update
  `LaunchHoloscreen` and `CraftBayArt` only as far as the renamed members require, since Task 5 draws the bays.
- [ ] **Step 5: Commit** `feat: the launch composer fills a bay per bot and opens with the crew last sent`.

### Task 5: More bays are placed by rule, and the holoscreen draws the crew

**Files:**
- Create: `src/Dimenship.Shell/BayLayout.cs`, beside `StageGeometry`.
- Test: `tests/Dimenship.Shell.Tests/BayLayoutTests.cs`.
- Modify: `dimenship/scripts/ui/launch/FlightPlanStage.cs`, `LaunchHoloscreen.cs`, `CraftBayArt.cs` and
  `TripBar.cs`.

**Interfaces:**
- Consumes: the composer's `Bays`, `OpenBays`, `Fill(bay, bot)`, `Crew` and `Estimate` (Task 4).
- Produces: `BayLayout.Place(FrameArt craft, int bays, int boxWidth, int boxHeight, int gap)`, answering
  `BayPlan`:
  - a list of `BayPlacement(int Bay, ScenePoint? Box, ScenePoint? Anchor, int? Slot)`;
  - `IReadOnlyList<StageProblem> Problems`.

**The rule (spec Decision 6):**
- Bays 1 and 2 keep the sidecar's authored boxes.
- Bays 3 and 4 form a second column one `boxWidth + gap` further to the craft's port side than bays 1 and 2,
  at their heights. Each is joined to the sidecar's anchor for that bay, and no box stands on the starboard
  side, where the route leaves.
- Past 4 bays, every bay is a slot card in a strip under the craft (`Slot` 0..n-1, no box and no leader).
- A bay with no anchor in the sidecar is a problem naming the bay.
- Collisions come from `StageGeometry.Problems`, and nothing is moved.

- [ ] **Step 1: Write the failing Shell tests.**
  - `TwoBays_AreTheAuthoredBoxes`
  - `ThreeAndFour_StandInASecondColumnToPort`
  - `FiveBays_AreAStripOfSlots`
  - `ABayWithNoAnchor_IsAProblem`
  - `NoBox_StandsStarboardOfTheCraft`
- [ ] **Step 2: Run them.** Run `dotnet test tests/Dimenship.Shell.Tests`. Expected: they fail.
- [ ] **Step 3: Implement `BayLayout`, then draw in Godot.**
  - `FlightPlanStage` places `composer.Bays` through `BayLayout`.
  - Each open bay opens its own picker and calls `Fill(bay, bot)`.
  - A closed bay is dashed glass with its note.
  - The ring has one segment per **round**, each split into a lane per bot (spec Decision 3).
  - The trip line reads `{n} BOTS · {r} ROUNDS OF SORTIES · HAUL …` past one bot, and `TripBar` draws the
    rounds.
  - The TRIP readout shows the saving against the one-bot ghost, `2:10 −1:20`, when `Saving > 0`.
  - A bay noted `SAVES NO TIME` says so.

  Keep every step A rule: glass, the reveal, the key handling, colours only from `ShellPalette`, and no
  `Time.GetTicksMsec`.
- [ ] **Step 4: Run all four suites and the Godot build.** Run `dotnet test DimenshipGame.sln` and
  `dotnet build dimenship/Dimenship.csproj`. Expected: all pass, 0 warnings.
- [ ] **Step 5: Look at it.** Follow the workspace's `godot-runs.md`: one Godot process, and back up and
  restore `layout.json`. Put two extraction bots in the hangar (ASSEMBLE twice, Debug *Advance 1 hour*), open
  LAUNCH at 1536x864 and at 1280x720, and take these shots:
  - the Rift with one bay filled;
  - the Rift with two filled, with `2:10 −1:20` and the ring in two rounds of two lanes;
  - the Archive with bay 2 `CLOSED · SITE LIMIT 1`.

  Compare against `docs/mockups/launch-holoscreen/` (the 4-bay mockups show the lanes).
- [ ] **Step 6: Rehearse at 1920x1080.** Run `tools/rehearse.sh`. Expected: exit 0, CLEAN; the demo still
  launches one bot.
- [ ] **Step 7: Commit** `feat: the holoscreen crews every open bay and shows what a second miner saves`.

### Task 6: The Missions feed draws one miner per bot

**Files:**
- Modify: `dimenship/scripts/ui/missions/MissionScene.cs`. It draws one glyph per lane of `StagePose.Crew`,
  with each lane's laser and spall marks, and hides a lane that is aboard.
- Modify: `MissionCard.cs` and `MissionFeedView.cs`, only if they hold the bot glyph themselves.
- Modify: `dimenship/scripts/ui/Labels.cs`, only if the pad card's wording needs the crew. `TripHeader` already
  carries it.

**Interfaces:**
- Consumes: `StagePose.Crew` and `MissionTimeline.Lanes` (Task 3).

- [ ] **Step 1: Implement.** With one lane, every node and frame is as in step A.
- [ ] **Step 2: Run all four suites and the Godot build.** Expected: all pass, 0 warnings.
- [ ] **Step 3: Look at it.** In free play, launch two bots to the Rift through the holoscreen, at ×1 and ×5.
  Take these shots:
  - the feed in round 1 with two miners at two rocks, with the header `SORTIE 2/4 · 2 BOTS`;
  - the feed in round 2;
  - a Missions card mid-trip;
  - the landing, with both bots back in the hangar card as `EXTRACTION BOT ×2`.
- [ ] **Step 4: Rehearse at 1280x720.** Expected: exit 0, CLEAN.
- [ ] **Step 5: Commit** `feat: the missions feed draws a miner for every bot aboard`.

### Task 7: The record

**Files:**
- Modify: `CLAUDE.md` (LF):
  - `craftBays` and `botLimit` in the content pipeline bullet;
  - the crew on `LaunchExpedition`, read from the manifest;
  - `SiteWork`'s rounds (`RoundAt`, `RoundStart` and `SortiesIn` in place of `SortieAt` and `SlotStart`,
    everywhere they are named);
  - the expedition bullets;
  - the composer's bays, pre-fill and ghost;
  - `BayLayout`;
  - lanes and `StagePose.Crew`;
  - the feed's one miner per bot.

  Remove `CLOSED · ONE BOT PER TRIP`.
- Modify: the spec (CRLF). Set `Status: Steps A and B built`, and add a "Decided in building (Step B)" section
  from the ledger's rulings.
- Modify: this plan, `Status: Built`.

- [ ] **Step 1: Edit.** Grep CLAUDE.md for `SortieAt`, `SlotStart`, `ONE BOT PER TRIP`, `DrawnBays` and "every
  trip takes one bot". Each is gone, or kept only as history that is labelled as such.
- [ ] **Step 2: Run all four suites.** Expected: all pass.
- [ ] **Step 3: Commit** `docs: more bots per trip is recorded as built for step B`.
