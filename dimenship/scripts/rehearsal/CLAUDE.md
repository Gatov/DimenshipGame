# The rehearsal autopilot

Loaded when working under `dimenship/scripts/rehearsal/`. The report's rules are `src/Dimenship.ShellModel/Demo/Rehearsal/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

- **`--rehearse` is the only way the autopilot runs** (Plan 7, `docs/superpowers/plans/2026-12-12-publisher-demo-7-rehearsal-kit.md`).
  The start screen's `RehearsalArguments.Parse` over the user args (after the bare `--`) calls
  `RehearsalSession.Begin`, a static flag never cleared, because it is the life of the process and a
  spent one would let the shell's second read find the presenter's own layout and save over it. An
  `Autopilot` node on the tree's root then presses Campaign and plays every beat the way a presenter does,
  and without the switch no such node exists. **It never reads or writes `layout.json`**: `ShellRoot` uses
  its Defaults while `RehearsalSession.Active`, so a rehearsal on the meeting laptop moves nobody's
  panels and two reports of one build start from one layout. **All its time is frame time**, the sum of
  process deltas and never a wall clock, so a `--fixed-fps` or `--write-movie` run reports what a live
  one does. It judges the run against D1 through `RehearsalReport` and writes `report.md` into
  `--rehearse-out`; **its exit codes are 0 clean, 1 findings, 2 incomplete**, with a 120 s wait timeout
  and a 20-minute cap. **It reads at `PresenterPace.Calm`** unless `--rehearse-pace video` asks for `PresenterPace.Video` (14 s a
  briefing, 10 s a plate, 2 s a step), the pace for a recording watched with no presenter beside it; a run at that pace
  reports the beats over their targets, which are a presenter's, so it is never a rehearsal's verdict. That pace also
  **watches its waits** (`PresenterPace.WatchesWaits`): where a presenter presses F8 it presses the status bar's ×5 and
  sees the wait through, presses ×5 again whenever it is waiting on the game and the clock runs at anything else (an
  order finishing drops a Campaign to ×1), and gives a wait 360 s rather than 120 s, since it sees the evidence bot's assembly through, which F8 skips. **`--rehearse-pace talk` is the demo as it is presented** (`PresenterPace.Talk`): the lines of `PresenterLines`, which are the presenter's sheet's own, are said as
  subtitles into `subtitles.srt` beside the report, timed from the video's first frame. A move with a line, ENTER on a glass and a move that takes the picture away
  (`PresenterMove.Skips`, F8 above all) wait until the line before is said, and a line whose move was renamed stops the run rather than going unsaid.
  **A step it cannot take stops the run and names itself** (`could not press
  CONFIRM BUILD`), through `RehearsalLog.Stop`, so a beat added without a rehearsal for it is a report
  and never a silent wait. `PresenterHands` finds controls by their text and presses them with pushed
  motion, press and release, or with keys, so a button a card covers is not reached past the cover.
  **A click's hover, press and release are pushed with no frame between them** (`ClickAt`): the computer's own mouse is read between frames, and one that moved there took the press
  away, which stopped two rehearsals of 2026-12-31. A `rehearsal:` line says once a beat that that mouse moved; the recording of 2026-12-31 said it in every beat and lost nothing, so it is a hint and no proof of a hand. A drag needs its frames, so hands stay off the mouse in the pad's lesson.
  **A block is dragged the same way** (`PresenterHands.Drag`, for the pad lesson's `IF this carries cargo` and `UNLOAD this`). For the drop it puts the computer's own cursor there and back, since the engine reads the place on
  the block from that cursor and not from a pushed event. Its motions carry the held
  button and a `Relative`, because Godot starts a drag on accumulated relative motion and not on position. A bay's picker lists bots by name, so its row is found by the frame after the name (`HM-K8 · HAULER`,
  `PickInBayPicker`), and which of two alike it takes is the roster's order. **The bots are built on Robotics as a player builds them**: NEW BOT and a choice on the FRAME row, or for the second fighter its line in the roster (`RosterList.Entry`) and CREATE COPY, then
  the TOOL box and the side panel's FIT for the camera, the THRUSTER box's for the hover engine and the DEFENSE box's for the camouflage, and nothing for the copy; ASSEMBLE and CONFIRM ASSEMBLE stand under the card throughout. During the first
  Rift trip it visits the EVENTS card and comes back by the trip's card. **While Mara checks, the
  scan, the miner's launch and the second fighter are pressed one after another**, and F8 is pressed only once all three are under way. **The fighters' lesson is scan, why,
  change, try, fly** (`docs/superpowers/specs/2026-12-30-pgc-demo-fights-design.md`): SCAN FOR SITES first, since it takes a minute; the EVENTS card (or nothing where the
  log already stands in the main space, as after a jump), REPLAY on the line of the last trip home, the lane of the bot that left first where it turned back
  (`PublisherDemo.FirstToLeave`, which the playthrough presses too); 15 typed over the 30 of the IF (`PresenterHands.TypeOver`, whose keys carry the character a text box takes), and APPLY; SIMULATE, the
  twenty fights' totals, RUN SIMULATION and a look at it; a wait for the coordinates, and the launch. **A link in the log and a place on a lane are pressed where the control
  that draws them says they stand** (`EventLogPanel.LinkPlace`, `ReplayLanesView.PlaceOfRetreat`, with
  `PresenterHands.ClickAt`), never by code and never at a place the autopilot reckoned: the log's place is one its label
  has confirmed takes a link's click (`Control.GetCursorShape`), since the engine says where a line stands and not where a
  link does. The press on the lane is held to the lesson's step for it ticking, and RUN SIMULATION to its own, so a press that asked nothing and a simulation that tried nothing stop the run. **The simulation's setup is waited for
  by its own name**, `SimulationSetup`, which is the launch holoscreen under another name, so neither wait is answered
  by the other's screen. From `prepare` on nothing
  presses UNLOAD TO HOLD, since the pad's program does it: a craft is home when the pad's LAUNCH has gone and come back.
  The launch is pressed like any other control: LAUNCH, then **a wait for the holoscreen
  to settle** (`LaunchHoloscreen.Revealing`, the one read-only property it needed, because a click
  during the rise is consumed by the skip and an early press would be a press that did nothing), then
  the mission type and the site by their text, then `ConfirmLaunch`, **its own move**: it presses CONFIRM
  LAUNCH and takes the screen's closing as the launch's acceptance, and a launch the kernel refused leaves
  the screen up and the move fails there and says so, where a bare press would wait out the beat's whole
  timeout for a craft that never left. The site `OptionButton`'s `PickSite`, LOAD and the retry of LAUNCH
  after F8 are gone, because nothing waits now. A move answers its own reason when it fails, never a
  caller's guess. One workaround remains, and it prints a `rehearsal:` line when it acts, so a regression
  shows on the console and is not absorbed: it presses Space when the clock reads PAUSED (an order's completion resets the speed to ×1 and never pauses, `SimulationDriver.CheckOrderCompleted`, so that happens only after a jump or the presenter's own pause). It reads a demo overlay that has freed itself as the demo finishing
  only when the last beat was on screen, and one gone earlier stops the run (`the demo overlay closed
  in rift`), and it honours the engine's `--resolution WxH` itself, from `System.Environment.GetCommandLineArgs()`,
  because the settings applier overwrites the window size at startup. `tools/rehearse.sh OUT_DIR
  [--movie]` runs the exported build at 1920x1080 and prints the report's path, and `--movie` records
  the fallback video from the release template (MJPEG works there: 4:31 is 943 MiB at 1080p). The
  record is `docs/reviews/2026-12-12-publisher-demo-rehearsal.md`: at its HEAD the demo, then with its program and fix beats, rehearsed
  clean in 5:22 at 1920x1080 through Mara's reply (before the wait was added it was 4:30 at 1920x1080 and at 1280x720), and it lists what was open for the owner, among it that an order finishing during a demo
  trip paused the driver under the animation (settled since: a completion resets the speed to ×1 in every mode and
  never pauses). The presenter's own
  page is `docs/publisher-demo-rehearsal-sheet.md`.
