# What a Trip Leaves: Implementation Plan

Status: Built, 2026-12-28, on a test site.
Spec: `docs/superpowers/specs/2026-12-27-bots-fight-a-drone-swarm-design.md`, step 4 of *What is built, in order*:
Decisions 6, 7 and 18. It stands on step 3, `docs/superpowers/plans/2026-12-28-the-fight.md`. The plan argues from the spec, and
an executor reads both. Issue #127 is the design's ticket.

> **For agentic workers:** REQUIRED SUB-SKILL: use superpowers:subagent-driven-development or superpowers:executing-plans
> to implement this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. It is executed by the session that
> wrote it, with one independent review of the whole branch at the end.

**Goal:** what a run says became of a crew is applied when its craft docks. A bot comes home with its broken sockets, a crew that
fell to the last bot is gone for good, and a refit mends what is broken. On a test site only.

**Architecture:** `SocketFitting` gains `Broken`, so a broken bot is a build like any other and is compared, replaced and saved as
one. `BotReading` reads a broken fitting as weight and space and nothing else, and says it as a new lack. `BotDamage` starts from the parts
still whole. `Unload` writes the run's outcomes onto the roster in the step that puts the bots back, or takes the lost off it.
`Mission` keeps names beside builds. Repair is `BotBuilds.Repaired` handed to the refit that exists.

**Tech stack:** C# on .NET 8, NUnit 4.5.1.

## Why

Step 3 ends at the run: it says who fell and what broke, and the craft then docks as if nothing had happened. A fight that costs
nothing is not one, and the screens of step 5 have nothing true to show until the roster and the save can hold a broken part and
a lost bot.

## Global constraints

- No `float`, `double` or `decimal` in `Dimenship.Core`, in a signature or a body. No Godot there. Nothing is drawn during a
  fight, and no draw of a seed moves.
- Every command validates before it mutates. Saved and ranked enums are appended to.
- `(catalog, state)` stays sufficient: a fight and a repair saved at any stage go on byte for byte.
- **No snapshot tells an outcome before the craft has docked** that a run shown on arrival does not already tell.
- Shipped content does not change, and no screen, button or story lock is added. What a new enum member forces on the shell is
  the least honest change, listed in *As built*.
- `tools/replay-diff.sh --ignore-hash master` reports every script identical: a mining trip comes out as it did.
- `Steering` is not changed. No timing is measured and no number tuned.
- House style: XML doc comments say why and name the failure prevented; test names are sentences with underscores.

## Decided here, which the spec left to the builder

**A broken socket**

- **`SocketFitting(Socket, Fitting, Broken = false)`.** `BotBuilds.With` always fits a whole part, so a broken one cannot be moved by
  a change to its socket. An empty socket that is broken is a fault.
- **Nobody orders a broken part.** A new bot's design must be whole. A refit's `To` may leave a socket broken only where `From` has
  that same broken part, and is otherwise refused in the player's words. So the refit of another socket leaves a broken one as it is,
  and costs nothing for it.
- **A broken part keeps its mass and its space, and neither supplies nor draws power.** A broken tool cuts nothing and keeps its
  purpose. A broken weapon still says its ranges, because a bot that carries one circles at them.
- **Three lacks, appended**: `BrokenTool`, `BrokenPowerCore`, `BrokenThruster`. One is told only where a whole part in its place would
  do, so a bot too heavy for its thruster is not sent for a repair that would change nothing. Words: `BROKEN TOOL`, or `BROKEN WEAPON` for a
  weapon; `BROKEN POWER CORE`; `BROKEN THRUSTER`.
- **At a swarm a broken weapon is no lack.** Such a bot leaves if its thruster is whole, moves it well enough to steer, and is fed, by
  the same sum that says whether a bot in a fight is down.

**A bot that leaves broken**

- **`BotDamage` counts through the parts still whole**, in the order they break. A part broken before takes no damage and is not
  broken again. Armour is read in percent of all that is fitted, so a bot that left with one plate of two broken reads half.
- **`BotOutcome.Broken` is what this trip broke**, and so are the report's breaks and `CAME HOME WITH`. What was broken before is
  in `Mission.Builds`, which stay as the bots left.
- **A tool broken before or during the trip cuts nothing.** In a field of rocks with a swarm such a bot is offered no rock, and rocks nobody
  can cut any more are not waited for. No mining field is touched by this.

**Docking**

- **The breaks go onto the roster in the step that lands the craft**, and not when the work ends or while it waits to unload. Until then the
  roster has the builds that left, which is what a save is held to.
- **A lost trip docks as `MissionPhase.Lost`**, and reads `HasArrived` and `DockedAtTick` as a delivered one does. It writes
  `EventCode.ExpeditionLost` (appended) where a delivered one writes `ExpeditionReturned`.
- **The room kept in the hangar and the hold is the whole crew's and the whole yield's until the craft docks**, on a lost trip too. Freed
  earlier, a hangar place would tell the player the outcome. When it docks, everything is free at once.
- **An id and a serial are never given twice**, so a new bot of the same frame counts on. A name made for a new bot is never that of a
  lost one, for the serial's sake. The player may give a lost bot's name to another, by `RenameBot`.
- **`Mission.Names`, one a bot, is written at the launch, and a rename while the bot is away changes it too**, so a trip under way and the
  roster agree. A report calls a bot by the name it has on the roster, as today, and one that is gone by the name its last trip kept.
  One function answers it for every reader (`BotNames.Of`).

**Save 19**

- `broken` is required on every socket, `names` on every mission. A bot a mission names may be off the roster only if its id was given out and
  the newest trip that names it is `Lost`.
- A `Lost` mission is at a field with a swarm and names a bot that is gone. The save does not work the run out again to check who: a
  retune of content would then refuse a campaign.
- A finished refit's task may name a bot since lost. One not finished may not.

**Repair**

- **`BotBuilds.Repaired(build)`** is the build with every broken part whole, and `BotOrder.Repair(snapshot, bot)` the order for it, null when nothing
  is broken. No command, job or order of its own. A repair of one socket is a refit that `With`s the same fitting.

## Review focus

1. **A reader that meets a gone bot or `Lost`**, in the kernel, the shell models and the Godot project. Tasks 4 and 7.
2. **An outcome told too early**: the hangar's places, the roster, a build, a phase, or a name. Task 4.
3. **A bot that leaves broken**: what fells it, whether it fires, what the report says broke. Tasks 2 and 3.
4. **A save at the tick of the loss and at every stage of a repair**, and one a hand has edited. Task 5.
5. **A broken part whose repair is the same part**: paid for, scrapped, and no "already built so". Task 6.
6. **A witness that agrees with the kernel because it asked it.** Task 8.

---

### Task 1: A broken socket, and what it does to a reading

**Files:** `Content/BotBuild.cs`, `Content/BotReading.cs`, `Content/SiteWork.cs`, `Presentation/BotLackText.cs`, `Simulation/SimulationEngine.Bots.cs`; tests
`Content/BotBuildTests.cs`, `BotReadingTests.cs`, `Presentation/BotLackTextTests.cs`.

**Produces:** `SocketFitting.Broken`; `BotBuilds.Broken(build)`, `Broke(build, sockets)`, `Repaired(build)`; `BotLack.BrokenTool`, `BrokenPowerCore`,
`BrokenThruster`.

- [x] `TwoBuilds_AreNotEqual_WhereOneIsBroken`, `AFittingPutIn_IsWhole`, `AnEmptySocket_CannotBeBroken`, `BreakingASocket_LeavesTheBuildItCameFrom`.
- [x] `ABrokenFitting_WeighsAndFillsAsItDid_AndDoesNothing`, `ABrokenTool_IsStillThatTool`, `ABrokenPart_IsNamed_OnlyWhereAWholeOneWouldDo`,
  `ABrokenWeapon_IsNoLack_WhereItCanStillFly`, `EveryLack_HasItsWords`.
- [x] Commit.

### Task 2: A bot that leaves broken

**Files:** `Content/BotDamage.cs`, `FieldTrip*.cs`, `FieldRun.cs`, `BotOutcome.cs`; tests `BotDamageTests.cs`, `FightTests.cs`, `FightReportTests.cs`.

- [x] `APartBrokenBefore_IsPassedOver_WhereverItStandsInTheOrder`, `WhatFellsABot_IsWorkedOutFromWhatIsStillWhole`,
  `ABotThatLeftWithABrokenWeapon_CannotFire`, `ArmourIsReadAgainstAllThatIsFitted`.
- [x] `AnOldBreak_IsNotReportedAgain`, `ABotWithABrokenThruster_StaysAboard_AndTheReportNamesThePart`, `ABotWhoseToolBroke_IsOfferedNoRock`,
  `RocksNobodyCanCutAnyMore_AreNotWaitedFor`.
- [x] Commit.

### Task 3: Which bots may launch

- [x] `AField_TakesABotThatCannotDoItsWork_AndItComesHomeAsItWas`, `ATimedSite_RefusesABrokenBot_NamingThePart`, `AFighterWithABrokenWeapon_Leaves`.
- [x] Commit.

### Task 4: The craft docks

**Files:** `Simulation/SimulationEngine.Expeditions.cs`, `.Bots.cs`, `Ids.cs`, `SnapshotBuilder.cs`, `WorldSnapshot.cs`, `State/Ledgers.cs`, `StateIds.cs`,
`Presentation/CrewNames.cs`, `PadMissions.cs`, `MissionProgress.cs`, `BotOrder.cs`; tests `SwarmExpeditionTests.cs`, `BotNameTests.cs`.

**Produces:** `Mission.Names`; `BotNames.Of`; `EventCode.ExpeditionLost`.

- [x] `BreaksGoOntoTheRoster_WhenTheCraftDocks_AndNotBefore`, `TheTripKeepsTheBuildsItLeftWith`, `ALostTrip_TakesItsBotsOffTheRoster_AndLandsNothing`
  (in place of `ALostTrip_ChangesNoRoster_UntilTheSaveCanSayIt`), `ABotThatStayedAboard_ComesHomeFromALostTrip`,
  `RosterAndHangar_AgreeOnEveryTickOfALoss`, `ALostBotsPlaceIsFree_OnlyOnceItsCraftDocks`.
- [x] `ALostTrip_StillSaysWhoFlew`, `AnIdAndASerial_AreNotGivenAgain`, `ANewBot_IsNotGivenALostBotsName`, `ThePlayer_MayGiveALostBotsNameToAnother`,
  `ARename_ReachesTheTripUnderWay`.
- [x] `WithEveryBotLost_ANewMinerCanBeOrdered_AndIsMade`.
- [x] Commit.

### Task 5: Save version 19

**Files:** `State/Save/*`; tests `State/WorldSaveTests.cs`, `SwarmExpeditionTests.cs`.

- [x] `AFightSaved_BeforeDuringAndAfter_GoesOnTheSame`, `ALossSaved_OnEveryTickRoundIt_GoesOnTheSame`, `ASaveOfVersion18_IsRefused`.
- [x] One test a check of *Save 19* above, by path.
- [x] Commit.

### Task 6: Repair is a refit

**Files:** `Orders/OrderPlanner.cs`, `SimulationEngine.Orders.cs`, `Presentation/BotOrder.cs`; tests `Orders/RefitTests.cs`, `Presentation/BotOrderTests.cs`.

- [x] `ABrokenPart_IsReplacedByTheSameOne_ForItsMaterial_AndLeavesItsScrap`, `ARefitOfAnotherSocket_LeavesABrokenOneBroken`,
  `NobodyOrdersABrokenPart`, `ARepair_IsTheRefitOfEveryBrokenSocketAtOnce`, `ABotWithNothingBroken_HasNoRepair`,
  `ARepairSaved_AtEveryStage_GoesOnTheSame`.
- [x] Commit.

### Task 7: Readers outside the kernel, and the checkpoints

- [x] Every reader of a mission's phase or bots in `Dimenship.ShellModel`, `dimenship/` and `tools/`: least honest change, with a test where the
  project has tests.
- [x] `tools/Dimenship.DemoCheckpoints` run again; the diff read and written down.
- [x] Commit.

### Task 8: Random play

**Files:** tests `Orders/RandomPlayer.cs`, `BotWitness.cs`, `MaterialLedger.cs`, `RandomPlayTests.cs`, `Simulation/Roster.cs`.

- [x] A vessel with a swarm, breaks, losses and repairs, its fights read from the shots by the witness's own sum; Medium size.
- [x] `RandomPlay_OnAVesselThatFights_...`: enough breaks, losses and repairs happened to have tried them.
- [x] Commit.

### Task 9: Review, notes and *As built*

- [x] One independent review of the whole branch; fix what it finds.
- [x] The nested notes, every place that says the save version, the spec's status line and where it turned out to differ, *As built* here.
- [x] Every check of the root `CLAUDE.md` this step owes, on the last commit. The kernel's Slow random play is not run here.

## Not in this plan

- The Robotics card's REPAIR button and broken parts, the launch screen, the drawing of a fight, the palette's new words, any shipped
  weapon, armour or site, the story lock. Step 5.
- Losing a bot any other way, wear that is kept, salvage.

## As built

Everything above, on `claude/what-a-trip-leaves-7ba869`. Several tests have other names than the list gives, or are parts of one another; each
behaviour listed has one. What differs from the plan, or was found on the way:

- **`BotBuilds` has `WithBroken`, `IsBroken`, `Repaired` and `BreaksAt`** in place of `Broken(build)` and `Broke(build, sockets)`: a break is
  applied a socket at a time, and nobody asked for a list of them.
- **A plan is refused if the bot was damaged since it was made**, and says so (`HF-K8 has been damaged since this was planned.`). The refit's
  price comes from the build it was planned from, as one refitted since was already refused.
- **A tool broken in the middle of a cut ends the cut there**, and what was cut is aboard.
- **`MissionPhases.IsHome`** is `Delivered` or `Lost`, and every view of a finished trip asks it. The comparison with the last trip of so many
  bots asks for `Delivered` still: a lost trip's length is not one to beat.
- **The checks of save 19 hold a `Lost` trip to a swarm and to somebody gone**, and a bot off the roster to a newest trip that is `Lost`. A
  finished refit may name a bot lost since. The run is not worked out again.

**Outside the kernel**, the least that tells the truth. No screen, button or lock was added.

- `MissionLog`, `ReportOf`, `ReplayLanes`, `MissionReplay`, `PastFields`, `BotRecord`, `TripLog` and `MissionReplayView` ask `IsHome`; `TripClock` and
  `MissionTimeline` give a lost trip the moment a delivered one has; `SimulatedTrip` is `Lost` where its run is.
- `EventCode.ExpeditionLost` is news (`Launch Pad 1's crew was lost at …`, `Crew lost at …` in the pad's own feed), opens its trip, ends a
  fast-forward, and has the tag `LOST` in the event log, in the fault colour.
- `RoboticsScreen` turns to the first bot aboard when the one on the card is lost, and drops its plan. **COPY of a damaged bot is a whole design.**
  `SocketBoxes` writes `, BROKEN` after a broken part's label and marks its repair as a change.
- The kernel suite's `ShippedFight` is linked into the shell models' suite, for which `SpecPrograms` moved to a file of its own.

**The demo's checkpoints** were recorded again. Their diff holds `saveVersion` 18 → 19 in all 13, `"broken": false` on each of 280 sockets, and `names`
on each of 17 missions. The director records did not change.

**For step 5:**

- The button: `BotOrder.Repair(snapshot, bot)` is the order, null when nothing is broken; `PlanOrder` prices it and `PlaceOrder` places it, as any refit.
  The choice list of a socket (`RoboticsScreen.Choices`) still calls the broken part `FITTED` and will not take the same one again, so
  one socket cannot be mended by hand until the screen offers it.
- `LaunchComposer.LackOf` and `Workers`, `SimulationComposer.LackOf` and `BotReading.LackAtItsWork` ask `Lack(atField: true)` and not
  `Lack(FieldRules)`: at a swarm they call a broken weapon, or no hold, a lack, though the bot leaves and fights.
- `PastFields.Offers` offers a fight's field to the simulation, a lost one's too. Decision 17 says it must not.
- `MissionFeedView` counts a lost trip home as `LANDED`, with the word `LOST` in its title and an empty hold. The scene draws nobody.
- A crew without a weapon at a swarm throws in `FieldRun.Of`. The rule of purposes keeps one from being launched; content must keep it so.
- `docs/design/world-rules.md` §4.2 and the glossary words of the spec's *Documents that change with the build* are still to be written.

**The review** read the whole branch, played two pads losing crews at once, repairs under fights, renames and reused names against the roster
and the stock on every tick, and broke the kernel by hand in two ways, which random play caught. It found nothing wrong in the docking, the loss or the
repair, and five things round them:

- The launch screen and the simulation kept the flights they had worked out by a key that left out what was broken, so a repaired bot went on
  showing its damaged trip. `TripSamples.KeyOf` is the one wording of a build now.
- A save with a trip still out whose bot a later trip had lost was accepted, and threw when the craft docked. It is refused by path.
- A bot fed as it stands was called short of power for what its broken thruster would draw, and refused by a timed site.
- One that flew with a lost bot and was given its name since made a report speak of one bot twice. Such a trip goes by the names it kept
  (`CrewNames`).
- The launch screens say of a fighter with a broken weapon that it stays aboard. That is the `Lack(atField: true)` above, and step 5's.

**Checked by** the quick tests of the four suites, the Medium tests in Release, the Slow tests of Replay and ShellModel,
`tools/replay-diff.sh --ignore-hash master`, a build of the whole solution with the Godot assembly, and an export of the demo whose checkpoints were
loaded headless, on the last commit; the results are in the hand-over. The kernel's Slow random play was not run.
