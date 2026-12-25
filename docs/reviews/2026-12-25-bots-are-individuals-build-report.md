# Bots are individuals, step 1: build report

**Date:** 2026-12-25
**Spec:** `docs/superpowers/specs/2026-12-25-bots-are-individuals-design.md`
**Plan:** `docs/superpowers/plans/2026-12-25-bots-are-individuals.md`, all nine tasks and Task 8b, one commit each. The owner corrected two
things the same day. A bot's program changes only in the hangar: `b975077` (the documents) and `e835c93` (the code). A name is stored and
the player's to change: `3c8ffbc` (the documents), `52a7c9d` (the naming rule, built apart) and Task 8b, committed after Task 9
**Branch:** `claude/bots-are-individuals-1a8648`, cut at `ed16b3a`. Not pushed.

## The short of it

Every bot has a name and keeps a program, a launch names the bots that fly, and the screens there are name them. Nothing in the spec
turned out impossible to build as written. The quick and Medium tests pass in Release, 2,954 of them, with none skipped or ignored. No
checkpoint of the demo moved to another tick.

**The Robotics roster screen is not built.** It is step 3 of the owner's order, after its layout is settled by mock-ups. Until then a bot
is given another program from its bay on the launch screen, or together with every bot of its kind at home from the programs view.

**Nobody has seen the changed screens.** Godot was not started, so the launch screen's bays and rail, the hangar's card, the programs
view's rows and button and the trip reports are known only to compile and to be fed the right words.

## What was built

| Decision | What the game does now |
| :--- | :--- |
| 1 | `WorldState.Bots` is the roster. A bot is enrolled when a whole one stands in a hangar, and the log says `HM-K8 JOINED THE HANGAR`. A launch, a cancel and a landing move the stock and the roster together. |
| 2 | A name is made once, as the bot is enrolled, from the kind's `letters` (`HM`, `SE`) and two characters that rhyme, and it is saved. The first miner is `HM-K8`, the second `HM-B3`, the evidence bot `SE-K8`. The `RenameBot` command gives a bot the player's name, wherever it is. **No screen sends it yet.** |
| 3 | A bot keeps its program. It is changed only while the bot is in a hangar (the owner's correction). A program a bot keeps cannot be deleted. |
| 4 | `LaunchExpedition(Dock, Site, Bots, Bays)` names its bots, and each flies the program it keeps. A refusal names the bot. |
| 5 | The hangar's card and inspector, the launch screen's bays, picker and rail, the programs view and a trip's report name bots. The Robotics screen is not built. |
| 6 | Saves are version 16. Version 15 and older are refused. |
| 7 | The demo's lesson asks that every miner keeps a program of the player's. It costs the presses it had. |

## Readings of the spec

Where it left something open, this is what was chosen:

- **A site that takes no bot is launched with nobody named.** The spec gives a launch one bot a bay, and such a site has none. No shipped
  site is like that.
- **A bay remembers its bot by pad.** "The bot that last flew it" is the one that flew that bay of that pad to a site of that kind.
- **GIVE TO ALL is the programs view's RUN.** A line under it names each bot that is away and keeps another program:
  `HM-B3 IS AWAY AND KEEPS NEAREST ROCK`. It stands there before the press as well as after it.
- **DELETE is also off for the program new bots start on,** as it was for the launch default. The kernel would allow it and clear the setting.
- **The hangar's inspector lists the bots in place of the item counts,** so it no longer says 2 of 6. FILL still says how full it is.
- **Two miners on two programs of the player's pass the demo's lesson once both have learned it.**
- **The spec asks for a `CLAUDE.md` beside the Robotics screen.** There is no such screen yet, and none was written.

## The demo's sentences

They stand in both miners' lessons and in `docs/design/story.md`. The wording is for the owner to check.

| Was | Is |
| :--- | :--- |
| The Extraction Bot launches with a program of yours | Every miner keeps a program of yours |
| On Programs, pick Extraction Bot under BOTS and change a block: that makes your copy. | On Programs, pick Extraction Bot under BOTS and change a block: that makes your copy, and the miners in the hangar keep it. |
| LAUNCH with two bots. The bays start on your program. | LAUNCH with two bots. Each flies the program it keeps. |

Both miners are home when the lesson begins, so the player's copy reaches both.

**Checkpoints.** The thirteen were recorded again for the save version, for the new names of its fields, when launches began
to name bots, which left the last one's miner on the player's copy, and when a bot's name was saved. No tick moved at any of these.

## How we know it works

| | The spec's check | Proved by |
| :--- | :--- | :--- |
| 1 | Two names, kept by a save | `BotRosterTests.TwoBotsReachingTheHangarOnOneTick_GetTwoSerials`; the save tests' round trip and `ASaveWithABotHalfWayAlongTheLine_EnrolsItOnTheSameTick_UnderTheSameName` |
| 2 | Two miners in one crew, each on its own program, reported by name | `ALaunch_FliesTheBotsItNames_EachFromItsBay`, `AReportLine_NamesTheBot_WhereItSaidItsBay` |
| – | A name made once, the player's to change (Decision 2 as amended) | `BotNameTests`, `BotDesignationTests` and the save's drift cases |
| 3 | No change while away; changed at home it flies next trip; an edit leaves the trip under way alone | `BotProgramKeptTests` (`ABotThatIsAway_CannotBeGivenAnotherProgram_AndTheRefusalNamesIt`, `ATripUnderWay_FliesTheProgramItLeftWith_AndAProgramGivenAtHome_FliesOnTheNextTrip`) |
| 4 | A kept program is not deleted | `BotProgramKeptTests.AProgramABotKeeps_CannotBeDeleted_AndTheRefusalNamesTheBot` |
| 5 | A wrong or absent bot is refused and nothing changes | `ABotThatIsAway_IsRefused_ByName`, `ABotOfAnotherKind_IsRefused_ByName`, `ARefusedLaunch_ChangesNothing_AndDrawsNoSeed` |
| 6 | Random play, five seeds a vessel | `RandomPlay_NeverFindsTheRosterAndAHangarApart_NorAMinerWithoutAProgram` |
| 7 | Version 15 refused; thirteen checkpoints load | The save tests and the checkpoint tests |
| 8 | The demo plays through | `DemoPlaythroughTests.TheDemo_PlaysThrough_WithThePressesItHad`. **The rehearsal of the exported build was not run.** |

Random orders almost never launch a craft, and never finish a pad on the unfinished vessel. The sessions of check 6 therefore start with
Launch Pad 1 built and send bots out on purpose. The orders' own gate is left without either.

## Tests deleted or rewritten

No test is skipped or ignored. Each of these went because what it pinned is no longer so:

| Test | Why, and what stands in its place |
| :--- | :--- |
| `SetLaunchProgram_ChoosesWhatABayStartsOn`, `DeletingTheLaunchProgram_SendsTheNextBayBackToTheBuiltIn` | The setting no longer reaches bots aboard. `SettingTheNewBotsProgram_ChangesNoBotAlreadyAboard`, `DeletingTheNewBotsProgram_ClearsThatSetting` |
| `SetLaunchProgram_IsRefused_ForTheEvidenceBot_…`, `ALaunchProgram_NamingALostProgram_IsDrift`, `ALaunch_WithNoPrograms_FliesTheLaunchProgram_InEveryBay` | Rewritten for the new names: `SetNewBotProgram_IsRefused_…`, the save's drift tests, `ALaunch_WithNoPrograms_FliesWhatItsBotsKeep_InEveryBay` |
| `ALaunch_WithAProgramForAnotherType_…`, `ALaunch_WithAProgramCountThatIsNotTheCrew_…`, `ALaunchToTheEvidenceSite_TakesNoPrograms` | A launch names no programs. `SetBotProgram_IsRefused_…`, `AnEvidenceBot_IsLaunchedByName_AndTheCrewOfProgramsIsEmpty` |
| `AProgramChangedOrDeleted_AfterTheLaunch_…` | A kept program cannot be deleted. `AProgramChanged_AfterTheLaunch_ChangesNothingInFlight` |
| `ALaunch_IsRefused_WhenTheHangarHoldsTooFewFreeBots_…` | A launch names bots, so the refusals name the bot. The shortage is shown with a bot set aside |
| `ASiteThatRequiresNoBot_LaunchesOne_AndRefusesMore` | `ASiteThatRequiresNoBot_IsFlownToByNobody` |
| `ABay_StartsOnTheLaunchProgram`, `AChoice_IsForgotten_WhenItsBayIsEmptied`, `ChooseProgram_RefusesAProgramForAnotherType_…`, `TheCommand_CarriesEachBaysProgram_…`, `TheStock_ListsEveryBot_GreyingOnesTheSiteDoesNotTake` | The composer holds bots and no programs. Its tests of rows, bays and `ProgramChange` |
| `ABotProgram_IsRunBy_TheLaunchDefault_AndEachBayFlyingIt`, `ABotSentFromBay2_IsRunBy_Bay2` | A program's row lists keepers and no bays. `ABotProgramsRow_SaysWhoKeepsIt`, `TwoProgramsOfAKind_EachSayTheirOwnKeepers`, `CrewNamesTests` |
| `BotNamesTests` (all six) | It held the rule that worked a name out and stored nothing. `BotDesignationTests`, `BotNameTests` |
| `LaunchDefault_SetsWhatABayStartsOn` | `GivingAProgram_WithNoBotOfTheKind_SetsWhatANewBotStartsOn` |
| `TheReport_SaysWhatADefaultCrewLost_AfterItLands`, `ThreeBots_AreNamedInOneLine` | Rewritten with names: `AReportLine_NamesTheBot_WhereItSaidItsBay`, `TwoBotsSplittingARock_AreBothNamed_AndSoAreThree` |

## What was not run

- The `Slow` tests: two thousand seeds a vessel of random play, the sixteen unfinished vessel runs and the campaign played to its end.
  Random play now also gives bots programs, on random numbers of its own, so a recorded seed places the orders it did until a trip differs.
- The export, the rehearsal and Godot itself.

## What the last review found

A fresh reader went over the whole branch against the spec. All five points of the plan's Review Focus held. Fixed in the commit after
Task 8b:

- **A damaged save could load and then crash.** A trip whose named bot was of another kind than the trip took, and a count of bots below
  nothing, are now refused by path. Three new cases of `ARosterNoPlayCouldLeave_IsReportedByPath` failed first.
- **A full hangar could push CONFIRM LAUNCH off a small screen**, because the launch screen's rail had a card for each bot. It now shows two
  whole and half the next, and scrolls to the rest. This has no test and has not been seen; look at it with six bots at 150% scale.
- Six comments still said what the Programs screen or the journal no longer does.

Left for the owner to decide:

- **A miner that was away when the player made their copy keeps the old program when it lands**, so *Every miner keeps a program of yours*
  stays open. GIVE TO ALL settles it, and no sentence of the lesson says so. The demo is not affected: both miners are home then.
- **A scenario may author a haul out of a hangar, which the roster would not follow.** No shipped scenario does. The loader could refuse it
  until a bot's trip to a factory is designed.
