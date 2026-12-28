# The Player's Side of a Fight: Implementation Plan

Status: Draft, 2026-12-28.
Spec: `docs/superpowers/specs/2026-12-27-bots-fight-a-drone-swarm-design.md`, step 5 of *What is built, in order*, the last:
Decisions 16, 17 and 20, and the content of Decisions 1, 8, 9, 10 and 13. It stands on step 4,
`docs/superpowers/plans/2026-12-28-what-a-trip-leaves.md`. The plan argues from the spec, and an executor reads both.
Issue #127 is the design's ticket.

> **For agentic workers:** REQUIRED SUB-SKILL: use superpowers:executing-plans to implement this plan task by task. Steps use
> checkbox (`- [ ]`) syntax for tracking. It is executed by the session that wrote it, with one independent review of the whole
> branch at the end.

**Goal:** on the default vessel a player builds a fighter, launches it at the lost ship, watches the fight, reads what broke, and
mends or replaces what it cost. In a campaign nothing of it shows until the story records one flag.

**Architecture:** the content ships in the catalog, locked by an `unlock` on the site, the purpose and the armour that all name one flag;
`StoryLock` answers for each, and the kernel's commands, the snapshot's lists and the shell's models all ask it. What a fight looks
like at a moment is `FightStage` in `Dimenship.ShellModel`, read off the run alone, and a Godot layer strokes what it is handed.

**Tech stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1.

## Why

Steps 1 to 4 built a fight nobody can start or see: no weapon ships, the launch screen promises a haul that counts the drones,
Robotics shows a broken part and cannot mend it, and the Missions panel draws no drone. A fight the player cannot read is the spec's
first anti-goal, and a fight that shows in the publisher's demo its first constraint.

## Global constraints

- No `float`, `double` or `decimal` in `Dimenship.Core`, in a signature or a body. No Godot there. Nothing is drawn during a
  fight, and no draw of a seed moves.
- Every command validates before it mutates. Saved and ranked enums are appended to.
- **The save stays at version 19.** Nothing here is state: a lock is content and a flag, and a drawing is the run's.
- The demo's screens and beats do not change. Its checkpoints are recorded again for the content's version and still verify.
- `tools/replay-diff.sh` reports every mining script identical.
- `Steering` is not changed. No timing is measured and no number tuned: every shipped number of a fight is a placeholder.
- A decision goes in `Dimenship.Core/Presentation` or `Dimenship.ShellModel`, where it has a test; a Godot script draws.

## Decided here, which the spec left to the builder

**The lock**

- **`unlock` on a purpose, and on a fitting that is no tool, as on a site.** A tool is closed with its purpose and a program with the
  purpose it is for, so neither can name a flag of its own and disagree. `StoryLock.ClosedBy` answers for all four.
- **The loader holds the flag together.** A flag a purpose or a fitting waits for must be one a site waits for, since `RecordStoryFlag`
  takes no other and nothing could open it. A site whose purpose waits must wait for the same flag. A basic set of a purpose that is
  open may not hold a fitting that waits, or Robotics would offer a set nobody may order.
- **A site is not even named while its purpose is closed.** Investigation is drawn dashed with its reason in the campaign, because the demo
  points at it; a dashed *Combat* beside it would tell of a fight. The rule is derived: `LaunchComposer` leaves out a site whose purpose is closed, and
  a kind with no site left. Evidence has no lock on its purpose, so Investigation stays as it is.
- **The snapshot lists what is open.** `Programs` and `NewBotPrograms` leave out what the story holds back, so no screen has to remember to. The save is not touched.
- **The kernel refuses, in the player's words:** an order for a new bot or a refit that names a closed fitting, and `AddProgram`, `CloneProgram`, `ChangeProgram`,
  `SetBotProgram` and `SetNewBotProgram` for a closed purpose. A launch there is refused already. A refit is refused whole, though the fitting was there before: no
  bot of a locked campaign can have one.

**The content** (all placeholders)

- The site is `lost_ship`, *Lost Ship*, of the kind `combat`, appended to `MissionKind`; the flag is `lost_ship`. The purpose is `combat`, *Fighting drones*, letter F.
- Two weapons: one that reaches far, hits hard and turns slowly, and one that is short and quick and follows. One armour plate.
- The fighter's program is the spec's example, named *Basic Fighter*. The swarm's is `guard`, in `swarmPrograms`.
- Every fitting but the laser and the camera gains a `strength`, which the loader asks for once a swarm ships.
- **A crew without a weapon is never sent**: a site takes bots of its purpose, and the loader refuses a tool of that purpose that is no weapon.

**The launch screen**

- **It promises no length of a fight.** Twenty sample fights flown behind the glass are twenty simulations: a longer or shorter typical trip would tell which
  weapon wins, which Decision 17 keeps for a find. The work is said by its limit, `WORK AT MOST 10:00`, no crew is measured against one bot, and no bay is said to save no time.
- **It names no amount of scrap.** The most a trip can land is the most drones times what each leaves. It says `HAUL: WHAT SCRAP IT CAN`.
- **It says the site is dangerous**, under the site's name and in the trip's line.
- What keeps a bot aboard is the kernel's question for the field, `Lack(FieldRules)`, in both composers and in `LackAtItsWork`, which looks its site up.

**Robotics**

- **REPAIR plans, it does not order.** It makes the plan whole, keeping any other change in it, and SEND TO FACTORY sends it, as every refit is sent. It shows while a socket of the plan is broken.
- **A broken part can be chosen again in its own socket**, which mends that one. The row says `REPLACE THE BROKEN ONE`.
- A box says it is broken by a flag, and a view colours by it, not by the word.

**The programs view**

- `armour is [n] %` and `this cannot fire` are offered to a purpose whose tools are weapons. The kinds were already the purpose's.

**The drawing**

- **A fight has a stage of its own**, as the covert trip has: a steered flight goes between no two places, so a lane of legs could only draw it wrong. `MissionTimeline.Fight`
  holds a `FightStage`, which answers a `FightPose` for a moment: every bot's and drone's place, the way it goes, what it does, the shots in the air, the breaks and falls just gone, and what
  scrap is left. All of it is `FieldRun`'s.
- **A shot is drawn as a line for the tick it is fired in**, from where the shooter was to where its target is, and a break and a fall as a ring for three ticks after.
- **The ship and the ring** stand where the site's rules put them. The scene's artwork draws the ship; a test holds it to the site.
- **A break is drawn when the report says it was**, off the run's notes, so the picture and the line are one moment.
- **A lane more a drone**: under the bots' lanes, `DRONE 3`, with what it did and no sentence. `LaneKind` gains `Fighting`, `Loading` and `Down`; `LaneTone` gains `Fallen`. A drone's own fall is a mark on its lane.
- A pick of a drone's lane says what it is doing and nothing of why, and the picture goes on following a bot.

**A trip that is lost** reads `LOST` where one that is home reads `LANDED`, in the feed, the card and the header.

## Tasks

Each is one commit or more, test first, the quick suites green before it.

- [ ] **1. The lock.** `StoryLock` for purposes, fittings and programs; the loader's rules; the refusals; the snapshot's lists. Tests: `StoryLockTests`
  (`AToolIsClosedWithItsPurpose`, `AProgramIsClosedWithItsPurpose`, `NothingIsClosed_WithoutStoryLocks`), `UnlockLoaderTests` (one break each),
  `LockedFightTests` (`AnOrderThatNamesALockedFitting_IsRefusedInThePlayersWords`, the same for a refit and the five program commands, `TheFlag_OpensThemAllTogether`,
  `ALockedProgram_IsNotOnTheSnapshot`).
- [ ] **2. The content.** Tests: `ShippedFightTests` in the kernel suite (`TheLostShip_TakesOnlyBotsWithAWeapon`, `TheSwarmsProgram_IsNotInTheLibrary`,
  `NoCrewALaunchAccepts_MakesTheRunThrow`, `NoFightStrandsAVessel`, `ALostFight_SaysWhatBrokeWhenAndToWhom`, `TheCampaign_HasNothingOfAFight`), Medium random play over shipped content.
- [ ] **3. The launch screen.** Tests in `LaunchComposerTests` and `SimulationComposerTests`.
- [ ] **4. Robotics.** Tests in `RoboticsScreenTests` and `SocketBoxesTests`.
- [ ] **5. The programs view.** Tests in `ProgramBlocksTests` and `ProgramTargetsTests`.
- [ ] **6. The replay's words**: lanes, marks, sentences, no SIMULATE, a lost trip. Tests in `ReplayLanesTests`, `ReplayReasonsTests`, `PastFieldsTests`, `TripHeaderTests`.
- [ ] **7. The stage**: `FightStage` and its tests (`EveryPlace_IsTheRunsOwn`, `AShot_IsSeenInItsTick`, `ABreak_IsDrawnAtTheTickOfItsLine`), the art with its guards, the Godot layer.
- [ ] **8. The documents**, the nested notes and the spec's status.
- [ ] **9. One independent review** of the whole branch, its findings fixed, *As built* written.
- [ ] **10. The checks** of the task's brief on the final commit, the game looked at on the default vessel and on the campaign.

## Review focus

- Anything of a fight a campaign without the flag can show, list, order or launch, on any screen or by any command.
- A number on the launch screen from which the drones can be counted or a fight foretold.
- A place, a shot or a break the drawing works out for itself.
- A mining trip, a demo beat or a mining program's palette that changed.
