# Bot equipment and the Robotics screen: build report

**Date:** 2026-12-25
**Spec:** `docs/superpowers/specs/2026-12-25-bot-equipment-and-robotics-design.md`
**Plan:** `docs/superpowers/plans/2026-12-25-bot-equipment-and-robotics.md`, all fourteen tasks. Each of the first thirteen was reviewed before the next began
**Branch:** `claude/bot-equipment-design`, compared here with `master` at `bd070d0`. Not pushed.

## The short of it

A bot is a frame with fittings in its sockets. What it can do is worked out from them. The player builds one from an empty frame, copies
one, and sends one back to a factory to be changed, all from the Robotics screen, which replaces the Loadouts mock. A new bot and a refit
are each one order in one factory. All thirteen decisions are built.

The quick and Medium tests pass in Release, 3,285 of them, with none skipped or ignored. No checkpoint of the demo moved to another tick.

**The screen has been seen running, but not as it stands now.** One look in the game found six faults. They are fixed, and the fixes have
not been seen. The autopilot has since played the demo's new presses in the exported build, and nobody has played them by hand
(*After the merge*, below).

A review of the whole branch then found eighteen small things, six of them in what the game does. They are fixed (*The final fixes*, below).

## What was built

| Decision | What the game does now | Commits |
| :--- | :--- | :--- |
| 1 | Frames, sockets, fittings and purposes are content: `fittings.json`, `purposes.json`, and a `frame` on the `hauler` and `surveyor` items. | `1b61d74`, `87d1493` |
| 2 | `Bot.Build` is the bot's frame and one entry a socket, empty ones too. | `ee94f8a` |
| 3 | `BotReading.Of` is the one place that says what a build can do, and `BotLack` why it cannot work. Nothing stores the answer. | `87d1493`, `ee94f8a` |
| 4 | A site and a program are for a purpose. A crew may mix frames. | `b084047` |
| 5 | A name is made from the frame's letter and the first tool's purpose. RENAME is on the bot's card. | `b084047`, `68baada`, `afc6c9a` |
| 6 | A field takes a bot that cannot work, which stays aboard, and the report says why. A timed site refuses it. | `7b6f0d9` |
| 7 | A mission keeps each bot's build as it left. A trip, its report and its replay read that and never the roster. | `ee94f8a` |
| 8 | A new bot is one order for a design. Both bot recipes are gone, and a scenario names the bots it starts with. | `eadd349`, `4368750`, `c0ca7f8` |
| 9 | A refit is one order. The bot travels to the factory on the line, and what comes out leaves as Scrap. | `65c7e86`, `7847895`, `04159f8`, `36a7de6` |
| 10 | The Robotics screen, with its model in `src/Dimenship.ShellModel/Robotics/`. The mock and what only it used are deleted. | `617ddea`, `c4fa38c`, `afc6c9a`, `114e9e1`, `e660fb7` |
| 11 | The launch screen pictures a bay's own frame. Programs has one BOTS row a purpose. | `b084047`, `7b6f0d9`, `afc6c9a` |
| 12 | The demo's three bots are built by the new presses. Its numbers did not move. | `4368750`, `20f950e` |
| 13 | Saves are version 17. Version 16 and older are refused. | `ee94f8a`, `4368750`, `65c7e86` |

Random play and the replay tool order designs and refits too (`51fef55`). That commit also splits the kernel's Medium tests into three jobs
in `.github/workflows/ci.yml`, meant to keep each inside CI's limit of two minutes. The new workflow has not been run.

## Readings of the spec

What is not built word for word, and what was chosen where the spec was silent:

- **The refusal to hold or cancel is about the bot's newest refit.** An older order whose bot has already come home may still be held or
  cancelled, and nothing is lost. It can happen because units of a frame are alike and the first to land brings home the bot whose work was
  done first. The spec now says so (Decision 9), and `docs/known-issues.md` says what the player sees.
- **A bot's order that names a destination other than the hangar is refused** ("A bot can be sent to the hangar only."). One that names the
  main storage is accepted and goes to the hangar, as before.
- **The planner counts on ore only from a miner that can work.** One with no thruster no longer lets a plan expect Matter Mix. A new miner on
  order counts, and a bot whose refit is ordered counts as what the refit will make of it, on hold too.
- **A bot waiting for its refit stays in the launch screen's list,** greyed, with `WAITING FOR REFIT`.
- **A save checks a bot's saved letters by their form, not against today's catalog,** so a letter changed in content refuses no save.
- **A mission under way whose recorded build differs from its bot's is refused by the save.** A bot on a trip cannot be refitted, so no play
  leaves that.
- **Two rules of the loader the spec does not name:** a tool whose purpose has targets must cut at least 1, and no thruster may fly a bare
  frame past the largest acceleration a trip is worked out for.
- **The build's types stand with the content** (`Dimenship.Core.Content`), though a state holds them. The guard that keeps content records
  out of state names the two as exceptions, and `ABuild_HoldsIdsAndNamesOnly` holds them to ids and names.
- **CONFIRM ASSEMBLE and CONFIRM SEND plan once more and place that plan,** where MAKE HERE stops if the plan has changed. BUILD in the
  inspector does the same. The design placed is always the one on the card.
- **An order cancelled after its bot was made shows no row in the roster until the bot lands.** The bot still comes home and is enrolled.
- **With two factories, a new bot's row may be doubled or missing for a tick** as it lands. Accepted.
- **`HAUL 8,000 kg` still stands on the launch screen's trip line for a crew that will all stay aboard,** as it does for an idle program.

One fault of the kernel was found by random play and fixed on the way: a room short of Scrap was told nothing was coming while a refit was
about to leave some (`36a7de6`, now `RefitTests.FromTheBotsLeavingForARefitThatTakesAPartOut_ARoomShortOfScrap_SaysSomeIsComing`).

## The demo's sentences

The briefing and the miners' hint stand in `docs/design/story.md` too. The wording is for the owner to check.

| Where | Was | Is |
| :--- | :--- | :--- |
| Beat 6, the briefing | The bot can pass for a ceiling light, but it comes with a gripper and no camera. Fit the camera, then have the factory make it. | The bot can pass for a ceiling light, but it comes with no camera. Fit the camera, then have the factory make it. |
| Beat 2, the hint | Open Robotics, select Extraction Bot and press ASSEMBLE. | Open Robotics and press NEW BOT, then HAULER. Press AUTO FIT and choose Mining rocks, then press ASSEMBLE and CONFIRM ASSEMBLE. |
| Beat 6, the hint | Open Robotics, select Evidence Bot, click its Tool socket and fit the High-Res Evidence Camera. Then go back with OVERVIEW and press ASSEMBLE. | Open Robotics and press NEW BOT, then SURVEYOR. Press the TOOL box and fit the High-Res Evidence Camera, then press ASSEMBLE and CONFIRM ASSEMBLE. |
| Beat 8, the hint | Robotics: ASSEMBLE an Extraction Bot. Then LAUNCH on Launch Pad 1: MINING, the Shallow Rift, put a bot in bay 2, CONFIRM LAUNCH. | Open Robotics and press NEW BOT. Beside COPY OF, press your miner's name, then press ASSEMBLE and CONFIRM ASSEMBLE. Then LAUNCH on Launch Pad 1: MINING, the Shallow Rift, put a bot in bay 2, CONFIRM LAUNCH. |
| The miners' lesson, the hint | On Programs, pick Extraction Bot under BOTS and change a block: that makes your copy, and the miners in the hangar keep it. | On Programs, pick Mining rocks under BOTS and change a block: that makes your copy, and the miners in the hangar keep it. |

The bots' items are now called Hauler and Surveyor, where they were Extraction Bot and Evidence Bot. The rows under BOTS are `Mining rocks`
and `Story missions`. The story still calls the camera bot its evidence bot.

**The demo's screen still says "extraction bot".** The second directive is titled `Assemble an extraction bot`, its briefing says "Have the
factory make an extraction bot", and its line and one of beat 8's read `An extraction bot is assembled` and `A second extraction bot is
assembled`. No item has that name now, and the player presses HAULER. The words were left as they are, for the owner.

**Checkpoints.** The thirteen were recorded again for the save version, for the items' ids and the bot recipes that went, and for the new
presses. **No tick moved against `master`:** 0, 0, 146, 265, 548, 548, 548, 971, 1221, 1221, 1221, 1635 and 2081. With the new presses one
value changed: in `11-tune_miners` and `12-reply` the second miner's order names `nearest_rock`, where it named no program, because a copy
starts on the program of the bot it copies.

## How we know it works

| | The spec's check | Proved by |
| :--- | :--- | :--- |
| 1 | Two miners from one frame; the large thruster flies faster and carries less; each on its own program and told apart | `ShippedBotTests.ALargeThruster_FliesFasterAndCarriesLess_ThanASmallOne`, `BotBuildTests.TwoBuildsInOneCrew_FlyAndCarryByTheirOwn`, `DesignOrderTests.TwoDesignsOfOneFrame_AreEnrolled_InTheOrderTheyWereFinished`, and a trip's report tells them apart by name: `MissionMonitorModelTests.AReportLine_NamesTheBot_WhereItSaidItsBay` |
| 2 | AUTO FIT on an empty Hauler gives the demo's miner, which flies as before | `RoboticsScreenTests.AutoFit_OnAnEmptyHauler_GivesTheMiningSet_AndOffersOnlyPurposesWithASetForTheFrame`, `ShippedBotTests.TheHaulersMiningSet_CostsAndFliesAsTheExtractionBotDoes`, `DesignOrderTests.TheTwoDesignsTheDemoBuilds_TakeTheMaterialTimeAndPowerTheirRecipesDid` |
| 3 | A copy keeps fittings and program; on the other frame it names what it lost | `RoboticsScreenTests.ACopy_StartsOnTheBotsFrameFittingsAndProgram_WhereverTheBotIs`, `RoboticsScreenTests.ACopyMovedToTheOtherFrame_KeepsWhatHasASocketThere_AndNamesWhatItDropped` |
| 4 | Two changes are one order; the bot is set aside, leaves at the load, comes home changed; Scrap | `RefitTests.ARefitOfTwoChanges_IsOneJob_AndTheBotComesHomeWithBoth`, `RefitTests.FromTheOrder_TheBotCannotBeLaunched_AndItsProgramCanStillBeChanged`, `RefitTests.ItTakesTheMaterialOfWhatGoesIn_AndWhatComesOutLeavesAsScrap_ByItsMaterialsWeight` |
| 5 | Cancel frees the bot at once; later a hold and a cancel are refused; no bot is lost | `RefitTests.ACancelBeforeTheLoad_FreesTheBotAtOnce_AndCostsNothing`, `RefitTests.OnceTheBotHasLeft_HoldAndCancelAreRefused_ByItsName_AndChangeNothing`, `RandomPlayTests.RandomPlay_TriesToHoldAndCancelRefits_AtEveryStage`, `RandomPlayTests.RandomPlay_OrdersDesignsAndRefits_AndTheRosterStockAndLinesAgreeEveryTick` |
| 6 | An old trip reads the same after a refit | `BotBuildTests.ATripUnderWay_AFinishedReport_AndAReplay_AreUnchanged_WhenTheBotsBuildIsChangedAfter` |
| 7 | Too large is refused; no thruster stays aboard and says why; the corridor refuses a bot short of power | `BotReadingTests.FittingsLargerThanTheFrame_AreAFault_GivingBothNumbers`, `DesignOrderTests.ADesignThatCannotWork_IsAccepted`, `FieldCrewTests.ABotThatCannotWork_StaysInItsBay_AndTheReportSaysWhy`, `ExpeditionTests.TheCorridor_RefusesAnEvidenceBotShortOfPower_ByName` |
| 8 | A save at any moment of a refit plays on to the same bytes | `RefitTests.ASaveAtEveryTickOfARefit_PlaysOnToTheSameBytes`, `RefitTests.HalfABotLeaving_AndHalfABotArriving_AreNotOne`, `WorldSaveTests.ARefitNoPlayCouldLeave_IsReportedByPath` |
| 9 | The demo plays through by its new presses, no tick moved | `DemoPlaythroughTests.TheDemo_PlaysThrough_WithNoCheckpointsTickMoved`, and by the new presses `DemoPlaythroughTests.TheFirstMiner_IsBuiltBy_NewBot_Hauler_AutoFitMining_Assemble`, `DemoPlaythroughTests.TheEvidenceBot_IsASurveyor_WithTheCameraFittedByHand` and `DemoPlaythroughTests.TheSecondMiner_IsACopyOfTheFirst`. It is played through the models, and since the merge by the autopilot in the exported build (*After the merge*). |

`tests/Dimenship.Core.Tests/Orders/BotWitness.cs` keeps its own account of where every bot is during random play and never asks the roster,
so a fault in the roster cannot hide itself. The loader's rules are in `BotPartsLoaderTests` and `ScenarioBotLoaderTests`, and the drawings'
sockets in `BotArtTests`. Its test that a frame's drawing fits the stage proves little, because the boxes are clamped to the stage before
they are compared. The warning `BotStage` writes to the log is the real guard.

**The runs,** after the final fixes.

```
dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow"
Passed!  - Failed:     0, Passed:   538, Skipped:     0, Total:   538 - Dimenship.Shell.Tests.dll (net8.0)
Passed!  - Failed:     0, Passed:   648, Skipped:     0, Total:   648 - Dimenship.ShellModel.Tests.dll (net8.0)
Passed!  - Failed:     0, Passed:   104, Skipped:     0, Total:   104 - Dimenship.Replay.Tests.dll (net8.0)
Passed!  - Failed:     0, Passed:  1995, Skipped:     0, Total:  1995 - Dimenship.Core.Tests.dll (net8.0)

dotnet build dimenship/Dimenship.csproj --no-incremental
    0 Warning(s)
    0 Error(s)
```

## Tests deleted or rewritten

No test is skipped or ignored. Each of these went because what it pinned is no longer so:

| Test | Why, and what stands in its place |
| :--- | :--- |
| `BotLetterLoaderTests`, all of it | An item has no letters. `BotPartsLoaderTests.ALetter_ThatIsNoCapital_IsRefused`, `BotPartsLoaderTests.TwoFrames_WithOneLetter_AreRefused`, `ShippedBotTests.TheFramesLetters_AreHAndS` |
| `CameraFitTests`, all of it | `CameraFit` is gone and the camera is a fitting like any other. `PublisherDemoTests.TheCameraObjective_ReadsTheDraft_ThenTheOrder_ThenTheBot`, `PublisherDemoTests.ASurveyorWithNoCamera_CanBeAssembled_AndTheObjectiveStaysOpen` |
| `NothingButAssemble_OrdersAnEvidenceBot`, one of them | No schematic can make a bot (`BotLoaderTests.ASchematicThatMakesOrTakesABot_IsRejected`), so no program line can (`FacilityProgramTests.AReactorCanLoadScrap_AndAFactoryCanMakeNoBot`) and MAKE HERE offers none (`MakeHereModelTests.AFactory_OffersItsRecipes_WithoutBotsOrConstructionUnits`) |
| `ABotsNumbers_AreRequired_AndWithinTheirBounds`, `ABotThatNeedsNoTurns_Loads`, `Mining_OnAnItemThatIsNoBot_IsRefused` | The item's `mining` is gone and its numbers are the fittings'. `BotPartsLoaderTests`, `FieldSiteLoaderTests.ABotsNumbers_OnItsItem_AreRefused`. A turn of no ticks used to load and is now refused |
| `Targets_NamingAnUnknownKind_IsRefused`, `Targets_OnAnItemThatIsNoBot_IsRefused`, `AFieldSite_WhoseBotCannotTargetItsKind_IsRefused`, `AFieldSite_WhoseBotDoesNotMine_IsRefused` | Targets are a purpose's. `BotPartsLoaderTests.APurpose_TargetingAnUnknownKind_OrNotSayingWhatItTargets_IsRefused`, `FieldSiteLoaderTests.AFieldSite_WhosePurposeTargetsNoRock_IsRefused` |
| `ASiteThatRequiresTwoEntries_OrANonBot_OrAPartBot_IsRejected`, `AStratumWithoutRequires_IsRejected`, `EachShippedSite_RequiresOneBot` | A site names a purpose. `BotLoaderTests.ASiteThatNamesAnItem_IsRejected`, `EachShippedSite_TakesBotsOfOnePurpose_ThatEitherFrameCanBeFittedFor` |
| `ABotNoSchematicMakes_IsRejected`, `ABotSomeSchematicMakes_AndASiteRequires_Loads` | The rule is turned about: a schematic that makes or takes a bot is refused |
| `ACrewThatCannotFly_IsRefused` | `FieldRunTests.ACrewNoLaunchCouldSend_IsRefused`. A bot with no thruster flies now and stays aboard (check 7) |
| `AScenarioOpeningWithABotInTheHold_IsRejected` | Any bot in opening stock is refused, in a hangar too: `ScenarioBotLoaderTests` |
| `BothBots_AreOneFactoryRun_AndUnlockedOnANewCampaign`, `For_TheEvidenceBot_Costs65KgOfBasicMetals_And35KgOfTechnicalMaterials`, `ABotsOrder_DeliversToTheHangar_BeforeAnyPadIsBuilt` | They read the recipes. `EveryBasicSet_IsOneFactoryRun_ThatANewCampaignMayOrder_AndNoRecipeMakesABot`, `ShippedBotTests.TheSurveyorsCameraAlone_CostsAsTheEvidenceBotDoes_AndHasPowerForIt`, `BotOrderTests.New_IsOneOfTheFrame_ForTheHangar_BeforeAnyPadIsBuilt` |
| Three tests of an order for several bots, now of one bot an order | `ABot_WithNoPlaceInTheHangar…`, `APlanMadeBeforeAnotherBotOrder…` and `AFinishedBot_GoesToTheHangar_AfterACancel…`. An order makes one bot |
| `CanMine_IsTrue_WithAMinerInAFactoryBuffer`, `CanMine_IsTrue_WithAMinerOnABelt` | One case now: `EngineOrderWorldTests.CanMine_IsTrue_WithAMinerMadeAndNotYetHome` |
| `ANewBot_IsNamedFromItsKindsLettersAndARhymingPair`, `TheShippedBots_AreHMAndSE` | A name is made from two letters of two things: `AName_TakesTheFramesLetterAndTheFirstToolsPurposes_AndTheFramesAloneWithNoTool`. The names themselves did not change |
| `TheVessel_OpensWithEightLines` | The hangar line that is built has a line back: `DrawnGraphTests.TheVessel_OpensWithNineLines` |
| `BotBuildTests.ATripUnderWay_…` (check 6) | Loads its save first and changes the builds after, because a bot away with another build is now refused. It asserts the same |
| Demo tests: the presenter's path, the beat after each bot, the opening's and the bots' sentences | They count bots by purpose on the roster, read the new sentences, and press the new screen |
| Tests named for a bot's *kind* | Renamed for its purpose, their rules unchanged, such as `ANewBot_StartsOnTheProgramSetForNewBotsOfItsPurpose` |

Random play that sends bots out on the unfinished vessel now opens with two miners aboard. Few of its sessions make a bot that can fly a trip,
and the roster test failed for want of trips. The gate of plain random play is as it was.

Thirteen pictures of fittings that do not ship were deleted with the mock, so the Shell suite, which reads every drawing, has fewer cases.

## The final fixes

From the review of the whole branch, on 2026-12-25. Six change what the game does:

- **An ordered refit says what it changes,** on the bot's card: `THRUSTER: STANDARD THRUSTER → COMPACT THRUSTER · POWER: POWER CORE MK1 →
  EMPTY`. The spec did not ask for it. Once ordered, nothing on the screen said what had been. The boxes still show what the bot carries.
  The line goes when the factory has changed the bot, which is before the bot is home.
- **A plan reads a bot with an ordered refit as what the refit will make of it.** The only miner, ordered to lose its thruster, still had metal
  planned from Matter Mix that no trip would bring.
- **The storage inspector names stock held for a refit by the refit,** `HM-K8 · REFIT`. It named it as if a bot were being made.
- **Programs says where a bot is as Robotics does.** One in a factory was said to be away.
- **A refit's Scrap is on its way from the bot's leaving the hangar,** not from the run, and a part that cost nothing promises none.
- **The demo's bot beats wait for a refitted bot to be home.** A Surveyor made with no camera and then refitted ended the beat while still at
  the factory, where the launch it leads to would have been refused.

No tick of the demo moved and no checkpoint was recorded again. Three tests change with their rules:
`ABotWhoseRefitIsOrdered_ShowsThatOrder_HeldOrCancelledThere_UntilItLeaves` asks for the new line,
`ABotThatIsAway_KeepsItsProgram_WhenOneIsGivenToItsPurpose_AndTheScreenSaysSo` for `IS AWAY · PAD 1`, and the test of help coming with Scrap
starts at the bot's leaving. Random play is now saved and loaded at every stage of a refit, where nothing said one was under way.

One weakness was seen and left. Beat 8's `A second extraction bot is assembled` counts a miner that is still at a factory, as the bot beats
did. It takes a player who refits a camera bot into the second miner, and the beat waits for the trip all the same.

## After the merge: the rehearsal and the Slow tests

Run on 2026-12-26 on `master` at `713f42b`, the merge of this branch.

**The rehearsal.** The build was exported and its thirteen checkpoints loaded. The autopilot played the demo to its end twice, in 6:31 each
time, with every beat inside its target. Every new press worked, AUTO FIT's menu among them, and the log had no errors. Each run ended with
three findings, all of one kind: a briefing took 1.1 s to appear, over the 0.9 s limit. The build of 24 December (`77252bf`), which was
clean then, had the same findings that night, so they are the computer's that night and not this change's. What slowed it was not found.

**The Slow tests.** ShellModel's one and Replay's sixteen passed. Both of the kernel's failed:

| Vessel | Sessions | Failed | Seeds |
| :--- | :--- | :--- | :--- |
| Stocked | 2,000 | 19 | 45, 117, 348, 381, 389, 395, 615, 647, 791, 888, 1240, 1257, 1265, 1466, 1515, 1551, 1665, 1740, 1813 |
| Unfinished | 2,000 | 10 | 386, 540, 823, 855, 882, 1185, 1393, 1428, 1821, 1855 |

- **Twenty-six were the test's mistake.** They reported material that appeared or vanished, and none had. The book keeps 128 finished orders and then
  drops the oldest, whose job goes with it, and `MaterialLedger` took any job that had gone to have made every run it had left. A cancelled
  one had not. The mistake is older than this change: at `bd070d0`, six of the same twenty-nine seeds give the same false alarm. It is
  corrected (`MaterialLedgerTests.ACancelledOrderTheBookDrops_MadeNothingInThatTick`), and all twenty-six then finish.
- **Three had orders left after 200,000 ticks**: Stocked 348 and 888, and Unfinished 1855. Each finishes with one press the player has, or
  with a little more time (`docs/known-issues.md`). They finished at `bd070d0`, but a seed plays another game there, so that does not say
  whether this change made such games likelier. They still fail.

The 2,000 seeds have not been played again with the corrected check, which takes about seven hours. The twenty-nine can be replayed with
`RandomPlaySession.PlayThese`.

## What was not run

- **The CI workflow,** which runs only when somebody asks for it.
- **A Slow test of sessions that build and refit bots.** There is none; the Medium tests play them.

## What has been seen

Robotics was looked at in the running game at commit `114e9e1`, in Sandbox, in a window, at 1920x1080, at 1280x720 and at 150% interface
scale. A temporary script sent the input, not a hand. Seen to work: building a new bot, AUTO FIT, fitting a part, the two-press order while
paused, the armed button back at rest after leaving the screen, a refit out and home, hold and release, both greyed once the bot has left,
renaming, COPY OF, a change of frame, the keyboard, the launch screen, a mining trip, a bot shown as away, and its record. The log had no
errors.

**Not seen:**

- The fixes of the six faults that look found (`e660fb7`): a clipped edge under the DEFENSE box, CLEAR standing lower than its neighbour, a
  planned part called fitted, a narrow rename field, an empty card's wrong hint, and an acceleration with three decimals.
- Anything of the demo's change (`20f950e`), by eye. The autopilot has played it since.
- The line that says what an ordered refit changes. It is one of the strip's notes, which wrap.
- PROGRAM's CHANGE and its list, a refused name, HANGAR FULL, 125% interface scale, a saved layout that had Robotics open, and a refit's
  title in a factory's queue in the inspector.

## Left for the owner to decide

- **The spec's thirteen *Calls to check*** are built as written there. Each is still the owner's to change:
  1. The load does not slow a bot: its mass is the frame and the fittings.
  2. Turn time is the thruster's, and mass does not enter it.
  3. The Surveyor has a thruster socket, so either frame can be made into a miner.
  4. A refit's bot is set aside from the order, not from when the factory is ready.
  5. Scrap from a part is as heavy as the material it was built from.
  6. Every bot at a field is drawn with the miner's glyph.
  7. The demo's second miner is built as a copy of the first.
  8. Nothing stops ASSEMBLE for a bot that cannot work. It asks its second press under the reason.
  9. A scenario's starting bot names a purpose or its fittings, and bare bot stock in a hangar is refused.
  10. Only one draft of a new bot is kept, and it is lost with the session.
  11. A timed site refuses a bot that cannot work, where a field takes it.
  12. A held refit keeps its bot set aside. A cancel gives it back.
  13. A factory is set up for a frame, so the demo's three bots each pay a changeover.
- **Do facility upgrades follow the August draft or the bots' rules?** In `2026-08-20-recycling-refit-and-construction-design.md` a facility's
  socket is a storage and its module an item in one. A bot's sockets are a list of ids, and no fitting is an item. Neither is built for
  facilities.
- **The trip line promises `HAUL 8,000 kg` when the whole crew will stay aboard.** The bay says why its bot stays; the line does not.
- **Every number of a fitting is preliminary,** as `docs/design/balance.md` says. Nothing was tuned.
