# What a Trip Leaves: Implementation Plan

Status: Draft, 2026-12-28.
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

- [ ] `TwoBuilds_AreNotEqual_WhereOneIsBroken`, `AFittingPutIn_IsWhole`, `AnEmptySocket_CannotBeBroken`, `BreakingASocket_LeavesTheBuildItCameFrom`.
- [ ] `ABrokenFitting_WeighsAndFillsAsItDid_AndDoesNothing`, `ABrokenTool_IsStillThatTool`, `ABrokenPart_IsNamed_OnlyWhereAWholeOneWouldDo`,
  `ABrokenWeapon_IsNoLack_WhereItCanStillFly`, `EveryLack_HasItsWords`.
- [ ] Commit.

### Task 2: A bot that leaves broken

**Files:** `Content/BotDamage.cs`, `FieldTrip*.cs`, `FieldRun.cs`, `BotOutcome.cs`; tests `BotDamageTests.cs`, `FightTests.cs`, `FightReportTests.cs`.

- [ ] `APartBrokenBefore_IsPassedOver_WhereverItStandsInTheOrder`, `WhatFellsABot_IsWorkedOutFromWhatIsStillWhole`,
  `ABotThatLeftWithABrokenWeapon_CannotFire`, `ArmourIsReadAgainstAllThatIsFitted`.
- [ ] `AnOldBreak_IsNotReportedAgain`, `ABotWithABrokenThruster_StaysAboard_AndTheReportNamesThePart`, `ABotWhoseToolBroke_IsOfferedNoRock`,
  `RocksNobodyCanCutAnyMore_AreNotWaitedFor`.
- [ ] Commit.

### Task 3: Which bots may launch

- [ ] `AField_TakesABotThatCannotDoItsWork_AndItComesHomeAsItWas`, `ATimedSite_RefusesABrokenBot_NamingThePart`, `AFighterWithABrokenWeapon_Leaves`.
- [ ] Commit.

### Task 4: The craft docks

**Files:** `Simulation/SimulationEngine.Expeditions.cs`, `.Bots.cs`, `Ids.cs`, `SnapshotBuilder.cs`, `WorldSnapshot.cs`, `State/Ledgers.cs`, `StateIds.cs`,
`Presentation/CrewNames.cs`, `PadMissions.cs`, `MissionProgress.cs`, `BotOrder.cs`; tests `SwarmExpeditionTests.cs`, `BotNameTests.cs`.

**Produces:** `Mission.Names`; `BotNames.Of`; `EventCode.ExpeditionLost`.

- [ ] `BreaksGoOntoTheRoster_WhenTheCraftDocks_AndNotBefore`, `TheTripKeepsTheBuildsItLeftWith`, `ALostTrip_TakesItsBotsOffTheRoster_AndLandsNothing`
  (in place of `ALostTrip_ChangesNoRoster_UntilTheSaveCanSayIt`), `ABotThatStayedAboard_ComesHomeFromALostTrip`,
  `RosterAndHangar_AgreeOnEveryTickOfALoss`, `ALostBotsPlaceIsFree_OnlyOnceItsCraftDocks`.
- [ ] `ALostTrip_StillSaysWhoFlew`, `AnIdAndASerial_AreNotGivenAgain`, `ANewBot_IsNotGivenALostBotsName`, `ThePlayer_MayGiveALostBotsNameToAnother`,
  `ARename_ReachesTheTripUnderWay`.
- [ ] `WithEveryBotLost_ANewMinerCanBeOrdered_AndIsMade`.
- [ ] Commit.

### Task 5: Save version 19

**Files:** `State/Save/*`; tests `State/WorldSaveTests.cs`, `SwarmExpeditionTests.cs`.

- [ ] `AFightSaved_BeforeDuringAndAfter_GoesOnTheSame`, `ALossSaved_OnEveryTickRoundIt_GoesOnTheSame`, `ASaveOfVersion18_IsRefused`.
- [ ] One test a check of *Save 19* above, by path.
- [ ] Commit.

### Task 6: Repair is a refit

**Files:** `Orders/OrderPlanner.cs`, `SimulationEngine.Orders.cs`, `Presentation/BotOrder.cs`; tests `Orders/RefitTests.cs`, `Presentation/BotOrderTests.cs`.

- [ ] `ABrokenPart_IsReplacedByTheSameOne_ForItsMaterial_AndLeavesItsScrap`, `ARefitOfAnotherSocket_LeavesABrokenOneBroken`,
  `NobodyOrdersABrokenPart`, `ARepair_IsTheRefitOfEveryBrokenSocketAtOnce`, `ABotWithNothingBroken_HasNoRepair`,
  `ARepairSaved_AtEveryStage_GoesOnTheSame`.
- [ ] Commit.

### Task 7: Readers outside the kernel, and the checkpoints

- [ ] Every reader of a mission's phase or bots in `Dimenship.ShellModel`, `dimenship/` and `tools/`: least honest change, with a test where the
  project has tests.
- [ ] `tools/Dimenship.DemoCheckpoints` run again; the diff read and written down.
- [ ] Commit.

### Task 8: Random play

**Files:** tests `Orders/RandomPlayer.cs`, `BotWitness.cs`, `MaterialLedger.cs`, `RandomPlayTests.cs`, `Simulation/Roster.cs`.

- [ ] A vessel with a swarm, breaks, losses and repairs, its fights read from the shots by the witness's own sum; Medium size.
- [ ] `RandomPlay_OnAVesselThatFights_...`: enough breaks, losses and repairs happened to have tried them.
- [ ] Commit.

### Task 9: Review, notes and *As built*

- [ ] One independent review of the whole branch; fix what it finds.
- [ ] The nested notes, every place that says the save version, the spec's status line and where it turned out to differ, *As built* here.
- [ ] Every check of the root `CLAUDE.md` this step owes, on the last commit. The kernel's Slow random play is not run here.

## Not in this plan

- The Robotics card's REPAIR button and broken parts, the launch screen, the drawing of a fight, the palette's new words, any shipped
  weapon, armour or site, the story lock. Step 5.
- Losing a bot any other way, wear that is kept, salvage.
