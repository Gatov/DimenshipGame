# Dimenship.ShellModel — the shell's interaction models

Loaded when working in `src/Dimenship.ShellModel/` (and, by import, `tests/Dimenship.ShellModel.Tests/`). The Godot views over these models are described in the nested `CLAUDE.md` files under `dimenship/scripts/ui/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

State a view holds across frames and edits, and the rules about it, where those need kernel
types and so cannot live in `Dimenship.Shell`. It references Core and Shell and never Godot
(`ShellModelAssemblyTests` checks it). **`MakeHereModel` is the inspector's MAKE form**
(`2026-12-22-facility-queues-design.md`): the facility shown, a `MakeTarget` (a recipe, never only an item) and an amount in
lots, kept per kind of facility and starting at one full run. `Runs` says how it divides (`RunWords`, `16 + 4 · 2 RUNS · 16 s`), `Most` what limits a run, and `Step` is a full run, for the arrows. Its request names the facility and the recipe, so it makes the whole amount
whatever storage holds. The plan is made again from the request on every `Refresh` through `Planner` (the engine's
`PlanOrder`), and `Place` sends it through `Placer`. **`Place` plans again first**, and when the fresh plan does not read
the same as the one shown (the job, what it takes and where that comes from, overfill and refusal; the estimate ignored) it shows
the fresh plan, sets `Replanned` and places nothing; a kernel refusal is kept in `Refused` until the ask changes. An
order placed starts `Queuing` (`QueuingHold`, two real seconds, summed from frames), in which nothing is placed whatever
is asked; another facility ends it. `RoboticsScreen` holds a `QueuingHold` of its own, for a new bot and a refit alike. **`InspectorView.Queue` is a facility's tasks as lines** (`QueueLine`, off `RoomReport.Queue`) and `WayOut` the line
that gets a stopped factory going; `StandingWords.Explain` takes it too, or a card's tooltip would say that a wait only the player can end carries on by itself. `MakeTargets.For` offers a kind's recipes
unlocked in the snapshot, in catalog order, **without bots and construction units**, by what content says they are, and names the source of a good a reactor
can make from more than one thing (`Basic Metals from Matter Mix`, `from Void Dust`, `from Scrap`), because a stock order
keeps its source to the end and is the player's to choose. `OrderMoves.Past` is where UP and DOWN go: the neighbour's place
in the list shown, which may skip orders of other facilities. The demo's playthrough places orders (`PlaceOrder` of
`PlanOrder`, and `UnloadPad`), `FastForward` waits out an active, unheld order and leaves a room's own hauls
(`HaulPurpose` Call, Return, Delivery) out of the standing work it ignores (an order is the only way to
make work), and `EventNews` words `OrderCompleted`. `WorkRow` is the reading row of a facility's card: whether it has a chart of its work, and the words beside it. `StageIcons` names the icon of a
facility's stage, and of a room's wait with the card's short word (`DELIVERY`, `LEAVING`): a new `RoomWait` needs a row in it and one in
Core's `RoomWaitTable`. `ConfirmGate` is the two-press arm-then-confirm of inspector BUILD, PREPARE SPACE and
the Robotics screen's one button. `SubjectGate<T>` is the same two presses armed **for a subject**: the hold's
EJECT arms for its item and amount, an order's CANCEL for its order and whether it would make Scrap, and `See` disarms
on any other subject, whoever changed it (the player, a refresh clamping the amount, a run starting), so a confirming
press never acts on a sentence the player did not read. `StoryArt.PathOf` turns a campaign intro paragraph's drawing name into the file the
demo's art library loads (`intro_1` is `demo/intro_1.svg`), one rule for both so a scenario's
campaign intro and the demo draw one picture per sentence. `Demo/` holds the director (publisher demo spec D5): `Beat` and `Objective` are data,
`DemoDirector` walks a beat list and ticks objectives off a `DemoState` (Briefing, then Tracking,
then Finished), and `PublisherDemo.Beats` is the demo's thirteen beats (`2026-12-19-demo-wins-mara-over-design.md`, and since
`2026-12-30-pgc-demo-fights-design.md` two fights where the miners' lesson was; `automate_pad`, the first program a player writes, is from
`2026-12-20-first-program-lesson-design.md`: ticked by the program the
pad runs in the snapshot, and played by `DemoPlaythrough` through `ProgramScreen`, so a step the screen refuses fails the run).
**While Mara checks, three beats tell a fight lost and mended**: `prepare` (DIRECTIVE 6: the scan, a miner's trip and a second fighter, all at once),
`ship_wreck` (7: the fight they run from) and `fix_fighters` (8: every fighter keeps a program of the player's that no longer goes home at 30 % armour,
`PublisherDemo.StaysInTheFight`, and a crew on it comes home with scrap). What the first fight is, is the campaign's `startSeed` and the program the fighters
ship with, and `DemoFightsTests` holds it. The seed draws the rock fields too, so another one moves the mining trips and the miners' lessons. **A beat's body may depend on the world** (`Beat.OtherBodies`, read by `BodyOn(snapshot)`), since a player of the campaign may win that
fight, and `prepare` **records two story flags as its briefing closes** (`recon`, `ship_wreck`), as the lawyer's chat records its one.
After the demo come the campaign's lessons of the miners: `second_miner` (9, the slow trip of two), `tune_miners` (10, `2026-12-24-demo-teaches-the-miners-design.md`: the
bots' target leaves rocks under a bot's load, `LeavesSmallRocks`, and the same crew of two flies home in 2:51 where it took 3:15) and `share_field` (11, mining bot programs
spec, Decision 10: a target that skips a taken rock). The lessons ask a program of the roster (`OwnMinerPrograms`, `OwnFighterPrograms`) and not of what a new bot starts on.
**`fix_fighters` and `tune_miners` have two suggested steps each, which never hold them back**: a replay asked why, and a simulation that tries the lesson
(`2026-12-27-demo-shows-why-and-tries-it-design.md`, Decision 2); `DemoPlaythrough` plays both through their models unless told `tools: false`.
Steps ask for a location and never for a good one, and for a crew delivered, so a scan that has ended, a location used or run
out and a crew lost leave no beat standing still. All in a straight line: each
is entered once, so a beat's index is all a checkpoint needs to name it. **The publisher's demo ends at the reply**
(`PublisherDemo.DemoEnds`, `DemoBeatCount` thirteen, `DemoIsOver`): the overlay's glance reads finished there, so the
rehearsal's autopilot stops, the checkpoints are the thirteen, and `DemoPlaythrough.Run` stops there unless asked for the
campaign (`campaign: true`), which builds the second miner and plays both of the miners' lessons. A lost crew of fighters is
the same position as none, read off the snapshot, so it scans, mines and builds again (`ACrewLostAtTheShipWreck_IsBuiltAgain_AndTheLessonEnds`). `DemoState` is
the snapshot and what the kernel cannot say: the tick the lead went to Mara (`LeadSubmittedAt`) and the shell's facts, one
`ShellFacts` (`PublisherDemo.Facts`, handed to `Observe` and `WouldTick` by the caller): whether a camera is fitted, a hover engine and camouflage, since a bot
still on the Robotics screen is in no snapshot, and whether a crew's or a fight's replay was asked why and a simulation tried the lesson of either
(`MissionMonitorModel.AskedACrewWhy`, `AskedAFightWhy` and `Simulated`, asked of the trip that was run through `TriesTheLesson` and `TriesTheFight` and never of what the
bots keep now), since no snapshot says either. **A fact is remembered once true for as long as its world is open**, so the step
lasts as every step must; a jump opens another world and forgets it, and no save or checkpoint holds one. A new thing only the shell
knows is a member of `ShellFacts`, never another parameter. The camera is true of
the draft, of a bot ordered and of a bot on the roster: the draft ticks the line as the camera goes in, and the other two are for a director that starts or is restored with ASSEMBLE already pressed. The hover engine and the camouflage are read the same three ways, but of a roster bot only once it is back from the factory, since a refit may be what ends the beat. **Every
evidence trip is the one authored trip**, `SiteTimelines.DayBehind`: the bot hides as a ceiling light, records the cleaner and
comes home, every time, in a demo, a campaign and Sandbox alike. It is drawn hidden only when a build the mission saved has whole camouflage (`SiteTimelines.For(mission, catalog)`; else `DayBehindInTheOpen`, which no launch reaches). No screen asks for a program for that bot, and there is no
outcome to resolve; the mission programs, the corridor's walk and the patrol that once laid the trip out are gone. An objective latches, so a
checklist never un-ticks work the player did, and **an objective must also last once it holds, as a
rule for any new beat**: F8 stops on the tick one first holds, and a running clock may advance once
more before the shell hands the director a snapshot, so a condition true for a single tick is one the
director misses and the beat then stands still. **A bot beat's objective is a bot of that purpose on the
roster and at no factory**: a new bot joins the roster only whole and in its hangar, and one a refit has just made fit for the work is left out until it is home, so the
next beat cannot open on one the hangar cannot launch. One on a trip keeps its place, so the line lasts. It is asked by what the tool is for and never by the frame. **A step names the screen it is done on** (`Objective.Screen`: a Launch Pad, Robotics, a program or Central Computing; null for one only waited for). **The first directive that asks for a kind of bot says which it is in Robotics' own words** (`an extraction bot (a Hauler for Mining rocks)`), and later ones use the name alone. **A step may carry a hint of its own** (`Objective.Hint`), shown while
the beat is tracked, under the first open step that is not suggested and under each open suggested step straight before it
(`Beat.HintedObjectives`): a suggested step never hides the hint of the step that must be done, and one left open behind a
ticked step has no hint. `Beat.Hint` goes with the briefing. The director observes only; it changes the world
through nothing but `Execute`. `Beat.Art` is the list of line-art paths a beat shows, relative to
`res://assets/` and in drawing order; a plate pairs art `i` with sentence
`i`, so the intro's four sentences have four drawings, and `Directive` and `Plate` take it as a
parameter so a beat cannot be added without deciding what it shows. The director never reads a
path. The intro and lead plates carry the story's sentences, copied from
`docs/design/story.md`, which is where a change to them starts. **Mara is met in three `BeatKind.Chat` beats**
(`lawyer`, `answer` after the lead, `reply`), each a `StoryChat` from `StoryChats` (below) with an empty `Body`; the
director treats one as it does a plate. No placeholder ships, and
`EveryStoryPlate_SaysSomething_AndNoPlaceholderShips` holds that. The directive bodies and hints are authored copy. A read projection thrown away after use still belongs in `Core/Presentation`;
this project is for state that persists across frames. Its tests drive a real engine on the shipped
vessel the way the view does, one control then one refresh.
Plan 4's presenter kit lives here too, as pure rules: `DirectorMemory` (the beat's index and the tick
the lead went to Mara, which `DemoDirector.Remember` / `Restore` hand across),
`DemoCheckpoint` and `DemoCheckpointFile` (a checkpoint's demo half: beat and memory, version 4, in a
version-checked JSON file read the way a save is), `DemoPlaythrough` (builds its bots through `RoboticsScreen`, and plays the demo through on a
real engine by the commands the shell issues, deriving each move from the snapshot), `DemoCheckpoints`
(records one world and demo file per beat entered, both ending in `\n`), `FastForward` (runs a wait
to its end, capped), `PresenterCommand` (the four keys' names) and `CheckpointChoice` (which
checkpoint a jump lands on: the beat on screen names it).
**`FastForward` is the status bar's SKIP too** (`docs/superpowers/specs/2027-01-02-skip-to-the-next-event-design.md`), in every campaign: `Run` and
`WaitEnded` take `throughTrips`, true for the presenter (a craft away hides every other end) and false for the player (the first end of any
kind). `FastForward.Count` answers what is under way by kind, a `WaitCount`, and `SomethingUnderWay` is that count's `Any`, so the button is lit
by the sum the press runs on. `SkipState` is what the button stands on (the waits, the story's reply, a fault, a modal surface up): its `Lit`,
`Tip` and `Line`; `SkipPress.Of` is what a press does (nothing, ask, jump) and `Withdrawn` when an open question goes; `SkipWords` has every word,
and names what is under way without saying which ends first, since nothing aboard promises when an order is done.
Plan 7's rehearsal rules are in `Demo/Rehearsal/`: `DemoGlance` (what the overlay shows this frame,
read and never acted on), `RehearsalLog` (fed one glance per frame of frame time, with whether the
presenter is waiting on the game), `RehearsalReport` (the log judged against `RehearsalTargets.D1`, the
specs' eleven beat-time rows summing to 10:00, set from a rehearsal, under `RehearsalLimits.Spec`: under ten minutes, no still
screen over 3 s, and a briefing from its third appearance revealed in `GlassMotion.Total(GlassPace.Later,
hasArt: true)` plus 200 ms), `PresenterPace.Calm` (the autopilot's pauses; `Video`, slower, for a recording, by `--rehearse-pace video`; `Talk`, which speaks `PresenterLines` into a `SubtitleTrack`, by `talk`) and `RehearsalArguments` (the
switch's parse). A report is Markdown in the invariant culture, and carries the exit code.
Plan 5's mission animation rules live here as well, in `Missions/`, which names nothing of `Demo/`. `TripClock.Of` turns
a mission, its site and a tick (plus the driver's sub-tick share, in permille) into a `TripMoment`:
how far through its phase, through the whole trip and through the way out, all permille, from the kernel's stored phase
end and the site's authored lengths, and never from a clock of its own. **A field is unseen until the craft arrives**
(seeded rock field spec, Decision 9): until then the snapshot's `Work` and `Run` are null, so `TripPermille` is null, a bar
shows `BarPermille` (the way to the site, `OutPermille`), and `TripClock.Countdown` counts to the site (`TripCountdown`,
`Home` false; `TripHeader.Caption` words it `SITE IN`, then `HOME IN`), where a timed trip counts home from its launch.
`TripMoment.FieldSeen` is when a scene may draw rocks, asked of the phase, since a replay has its run from the start. A rock field's trip is drawn on that clock too, as its run flies it (mining bot programs spec, Decision 9); `PacedSortie`, which once drew a sortie in real seconds whatever the trip's length, went with the sorties. `TripOnScreen.Pick` is the
newest trip under way at a site with a scene, and `MissionPace.DemoSpeed` (×5) the speed the demo's
trips are timed for. A `MissionTimeline` is the bots' `TimelineEvent`s over the work
span in permille, and `StagePose.At` where the craft and the bots stand at a moment.
`SiteTimelines.For` is every site with a scene: the Rift's mining trip, every fight (`FightDocks` has its sites, each with where its scene has the dock; `FightStage`, below), and `DayBehind`, the corridor's
(`2026-12-17-evidence-drone-design.md`). **A trip that must not be seen carries a `CovertTrip`** (`MissionTimeline.Covert`,
null for every other): when the bot is disguised, when it records, what the recording's clock reads, when the ripple stands
open, where the eye looks and who walks through. `CovertTrip.At` answers the moment as a `CovertPose` on `StagePose.Covert`,
which joins the hand-written equality; its timecode is a whole second, so a pose changes when the numerals do and the feed's
header (`RECORDING · DISGUISED · 02:14:07`) follows. The project holds no float, so `CovertTrip.FlightOf` and `WalkOn` only
stand the events on the scene's places and `Dimenship.Shell`'s `CovertActors` works out the rest. **The spot on the ceiling is
the sidecar's**: move `perch` and `under` to one x and nothing else changes; `CorridorTripTests` holds the
trip's promises (a light's size and height, clear of every light, disguised before she appears and until she has gone, one
second a second while she is there, never through a shut ripple) against the shipped sidecar.
The Rift's trip is the kernel's run (`MissionState.Run`, a `FieldRun`) and nothing authored per trip:
`SiteTimelines.Rift(run)` lays **one lane per bot of the run** from its legs (`MissionTimeline.Lanes`: `Bot` first,
then `FurtherLanes`, null for one bot so a one-bot timeline is the record it was). **Its events are in the work's own
ticks** (`MissionTimeline.WorkTicks`; null means permille, as the corridor's are, and 0 is a work of no length), and `Into` reads the clock's
permille and thousandths back into the very milli-tick they were made from, so a miner is drawn where the kernel has it:
`ABotIsDrawn_WhereTheKernelHasIt` holds the two together at every half tick of twenty fields. `WorkAt(moment, sub)` is the
same reading for what a rock has left, and `MissionProgress.MilliTick` the one rounding both it and the header use. A `Fly` home faces `landing` and any other faces its rock; a `Hover` is a
`Hold` facing the rock; a `Cut` is one `Cut`; an `Unload` is at the dock; a `Docked` leg draws nothing.
**The trip places its own rocks and stands** (`MissionTimeline.Placed`, over the sidecar's through `PlacesOver`; seeded rock
field spec, Decision 10): rock `k` of the field is `rock_k` (`RockPlace`), a place a bot stands at is `stand_k_i`, and all are at 3
units to 2 metres from `RiftDock`, which `TheRiftsDocks_AreWhereItsFieldIsCountedFrom` holds to the sidecar.
A lane docks at its bot's bay (`FieldRun.Bays`): bay 1 at `dock`, bay `n` at `dock_n`. `SiteTimelines.For(site, run)` for
the Rift with no run is the craft's flight alone, with no miner, lane or rock (`Unseen`), and never null, which reads
`NO SCENE FOR`. A rock's size is no timeline's: the scene asks the run what is left of it (`FieldRun.Left`).
`CraftShift` is the craft's presence at its station (absent, awaited,
shifting in, present, shifting out, departed): a shift lasts `ShiftMs` (1.2 s) of real time read from
the kernel's clock, or 300 permille of the transit with no real-time reading, which at ×5 is the same
1.2 s. **A phase may have no length**: a crew that finds nothing to cut works 0 ticks, and the kernel still shows one tick
of `Working`. `TripClock` reads such a phase as finished (permille 1000), `MissionReplay` passes it over, and `CraftShift.At`
has the craft leaving from the moment the work ended; divide by a phase's length nowhere else (`IdleTripTests`).
`StagePose.Craft` carries it, and
every lane's bot is a miner; the corridor's is a rig, the stage's own.
`MissionTimeline.LaneAt` says where a lane stands. A lane with no events is a bot that never leaves, and is aboard, the first
included; `StagePose.LaneOn` is the first that is out, which a replay's sentence is about until a lane is picked. A further lane is **aboard (null) outside its
first and last event** unless its last runs to the end of the work, because standing such a miner at its
dock would draw it idling outside the craft for work it never did. `StagePose.Crew` is one
`CrewPose` per lane, the first from `Bot`, `Doing` and `BotFacing` so they cannot disagree, and
`StagePose` compares its `FurtherCrew` by sequence in a hand-written `Equals` that a new member must join,
or the same moment is two poses whenever a crew flies. The Rift scene places **`dock_2` starboard of
`dock`, a miner's side (24 units, 16 m) below it** (Ruling TB3-1, re-placed for the 24-unit miner): a dock
mirrored to port sent lane 1's every flight through the craft's hull. A leg may cross a rock and two bots may cross each
other: each bay flies at its own depth (seeded rock field spec, Decision 5). A `Fly` is a flip and
burn (`FlightProfile`), on the kernel's own stages and distance (`Flight.StageAt`, `Flight.Travelled`) and no numbers of
its own: turn from what the last event faced, burn
toward the target, flip at the midpoint, burn to stop, and turn to face what it came for, over the ticks the bot turns
on a flight (`TimelineEvent.TurnTicks`). Each place is looked at from the place
`Leg.Viewpoint` names (a leg's end from its other end), never from the bot's rounded position,
which made the flip swing both ways by turns; `MinerFacingTests` samples every hundredth of a tick over several
trips for a jump. `MissionTimeline.Places` includes the places the bot only faces.
`StagePose.BotFacing` names the place the drone faces (and the one it is turning from) and never
an angle, because ShellModel holds no float; `Dimenship.Shell`'s `StageMarks` turns it into one,
a half turn always counter-clockwise, and works out the laser's end and the collector's field from the
moment alone (the dust is `CuttingDust`). `SinceArrival` is `WorkAt` running on through the flight home, which a gone rock's
puff thins by, and `FieldRun.GoneAt` the tick it went at. `TripHeader.Progress` words a field trip's progress (`MissionProgress.Of(mission, permille)`, a
`RunProgress`) for the pad's card and the Missions feed's header alike: `LANDED 2,400 kg · ABOARD 800 kg`, what is in the craft
and what its bots carry; the feed's cargo bar shows
what has landed of the most the trip could land (`FieldRun.Hold`, the craft's hold at the Rift). `MissionMonitorModel.ReportOf(mission, snapshot)` is the run's report, one line a `RunNote`, its bots named by `CrewNames`
(`HM-K8 AND HM-B3 SPLIT ROCK 3: 350 KG EACH`, `HM-B3 FOUND ROCK 4 GONE: HM-K8 HAD CUT IT`, `THE HOLD IS FULL`), and only once the trip is home (`MissionPhases.IsHome`), its crew with it or lost.
The craft does not fly; it moves by dimensional shift, so it appears at its station (`landing`) and
leaves it in place, and no scene has an approach corridor or an `approach` place any more. Its glyph
is a hexagonal hull with no nose or tail, never rotated, on a 128-unit canvas (`MissionGlyphs.CraftSide`),
split into the hull (`craft.svg`) and the drive (`craft_drive.svg`) so the drive can
turn. The Rift's miner is a 24-unit silhouette, a lit body under a full-strength edge, about a fifth of
the craft. The miner's `dock` is outside the craft's open starboard cradle.
`Launch/` holds the launch holoscreen's rules (launch holoscreen spec, Decisions 3 to 9, as built through
step B). `LaunchComposer` is the screen's model: the mission type, the site, the bays (`LaunchBay`, **one
per bay of the pad's craft**, `craftBays`; those past `OpenBays`, the least of the site's `botLimit` and
the craft's bays, are closed and say `CLOSED · SITE LIMIT {n}`, and at a site that needs no bot the first
says `NO BOT NEEDED` and the rest are closed at the kernel's limit of 1, so no closed bay promises a limit
the kernel does not hold), the hangar's bots as the pad sees them (`Stock`, a `HangarBot` each: a bot whose refit is ordered is listed and says `WAITING FOR REFIT`, one that lacks something says
what, and one the site refuses is `Refused`, which the view greys), the `TripEstimate` and the phases the kernel will step, and the one `LaunchExpedition` a LAUNCH press
issues, naming the bots aboard and their bays. **Each bay holds one named bot and flies the program that bot keeps** (bots are
individuals spec, Decisions 4 and 5): `BotsFor(bay)` are the free ones with a tool for the site's purpose, those a timed site refuses among them so the player reads why (`Fill` will not take one), and `ChooseProgram(bay, id)` is the `SetBotProgram`
that gives its bot another of `ProgramsFor(bay)`, sent at once and remembered by the bot and not by the bay. A bay starts on the bot
that last flew from it to a site of this kind off this pad, when that bot is home, and else on the first free one in roster order;
the crew's size is the last trip's. **At a fight nothing is flown behind the glass and nothing is promised** (drone swarm spec, Decisions 1 and 17):
`TripWords` words the work by the site's limit, says `DANGEROUS` and the range the drones are drawn from (`3 TO 5 DRONES`, `ScanWords.Drones`), and names neither
how many this trip meets nor an amount of scrap, which is that
number in kilograms. No crew is measured against another there, since the quicker one is the one that wins. The command names the bays that hold a bot (`Bays`), so a bot left alone in bay 2 flies from bay 2, and the report's names and
the scene's dock are that bay's. At a field the estimate is the range the bays would make over twenty fixed sample fields (`TripSamples.Fly`, seeds 1
to 20, the kernel's own `FieldRun.Of` over each bot aboard on its bay's program; the 3rd, 11th and 18th length, seeded
rock field spec, Decision 9): the trip's own field is drawn at the launch, so its length is not known before and is not
promised. `Estimate.Typical` is the range, and `Work`, `Total`, `OneBotTotal`, `Saving` and `SAVES NO TIME` read the
middles. **A crew is flown once** (`_flown`, keyed by site, each bay's bot and number, and its bot's program's text, never a
snapshot's object), because the screen reads the estimate on every snapshot; a kept range is the same object, which is how the tests tell. A timed site's bots run no program. `OneBotTotal` is the same trip flown by the first bay's bot alone, or by the first that can work, so `Saving` is
what the crew buys (79 ticks for two on Nearest Rock between the middles, which the screen draws as the ghost of the one-bot
trip and as `3:02 −1:19`, U+2212). The estimate keeps no rounds: a run's bots keep no common step. **It adds no launch rule of its own**: it greys by the kernel's `SiteWork.Takes`, holds a site with no good location by the kernel's
`SiteLocation.Refusal`, `Command` is otherwise formed
whenever a bay holds a bot, and a refusal is the kernel's, worded by the kernel, because a
composer that re-derived the launch's checks would one day hide a launch the kernel takes or offer
one it refuses. It is **built afresh on each opening and never parked or saved**, because the bays' bots
are derived, so a rebuilt composer shows what a kept one would and a parked
one would be a second copy of the hangar that could go stale. **The screen opens with the crew last
sent** (Decision 9): one bot a bay (`MissionState.Bays`, which a trip called back keeps and its work never shows) of the latest mission of the chosen kind, from any pad and
in any phase (a trip called back while preparing still says what the player meant to send), clipped to the
hangar's free bots and both limits, and one the first time. It fills bays and never empties one: a bot aboard stays while it is free, or one bot sent from
the other pad would take the second out of a crew set up here. The count is read off the snapshot's missions
and stored nowhere, because a count kept in the composer is lost on every opening and one kept in the world
is the count stored a second way. Each bay carries a private `BayChoice` (`Auto`, `Filled`, `Emptied`)
and **`Fill(int bay, BotId?)`** is per bay, refusing a closed bay and a bot the site refuses or the hangar does not have free, so the screen cannot show bays the launch would not fly. Bots go to
bays in bay order, so a bot that leaves empties the last bay that held one. It keeps two kinds of empty
bay apart, per bay: one the player emptied with LEAVE EMPTY stays empty until they fill it, and one
empty because no bot was free (or its bot left) fills again on a later refresh, so a screen open while
a bot is finished needs no hand to put the new bot in; choosing another kind or site forgets every
choice, which were about the old one. A bot whose middle trip is no shorter than the one without it (one on
a program that goes for no rock the field has) is noted `SAVES NO TIME`, counted by bots aboard that can work and not by
bay number, so emptying bay 1 does not make bay 2's bot a second one. `LaunchPadChoice.For` is the pad `GO TO LAUNCH PAD` lands on: the first
built pad with no craft under way, else the first built pad, else the first pad, among the pads whose
space is ready (`LaunchPads.Ready`, which the Missions feeds read too), so a bare pad is
never chosen and the command answers nothing only when no ready pad exists (a button that did nothing on a new campaign would read as broken),
in the pads' declaration order, which the Missions feeds keep too.
`Story/` holds the chats with Mara and the rule for when hers is due. **`StoryChats`** has the three, `Lawyer`, `Answer`
and `Reply` (demo wins Mara over spec, Decisions 2 and 4): lines of who and words (no time: a home stamp could not agree with the ship at 1:30), copied from the story document
and held to it word for word by `StoryChatsTests`. `StoryChat.HoldsMs` is how long each stays (`ChatPace`, 45 ms a character
and at least 1.2 s). `Lawyer` is one copy for two places, the demo's beat and the glass a campaign with story locks opens, so
they cannot show two lawyers. `LawyerRequest` is the shell's side of a split the
kernel keeps: `Flag` (`lawyer_request`, the one the Native Strata a day behind's `unlock` names), `Due(snapshot)`
(locks on, the flag not yet recorded, and a Mining trip delivered, so it is never due in Sandbox or the
demo, and a cancelled trip does not count), `Reason(flag)` (`Opens when the lawyer asks for evidence.` for
that flag, `Opens later in the story.` for any other) and `Awaiting` (`AWAITING A REQUEST`). **The kernel
never decides when a story beat happens**; it remembers that one did, and `Due` is the shell deciding.
`LaunchComposer` shows a closed site and refuses it, and hides only one whose purpose is closed too (below): `KindLock(kind)` is null while some
site of the kind is open, else its first site's lock, `SiteLock(site)` is the lock of one site, and both read `StoryLock.ClosedBy` over the snapshot, never a
site's `Unlock`, and then `SiteLocation.Refusal`. **A `LaunchLock` is a tag and a reason together** (`AWAITING A REQUEST` and `LawyerRequest.Reason`, or
`NO COORDINATES` and the kernel's sentence), so no view chooses the tag. `ChooseKind`
and `ChooseSite` return `bool` (false, and no change, for a locked choice; they still throw for a kind or
site that does not exist). It is built over a snapshot and opens on the first open kind and its first open site; when
nothing is open anywhere it opens on the first of each and the kernel's refusal speaks. **A site whose purpose the story keeps back is not listed at
all**, nor a kind with no other: a dashed row would tell of a trade nobody has heard of (drone swarm spec, Decision 20). **A `Refresh` can close the site
chosen** (computer scans spec, Decision 10): its location goes out of date, or the other pad takes it. The site stays chosen with its crew, `Command` is null
and `SiteLock` says why, until a new find opens it with no press. `LaunchNote.Of(setup)` is the line beside CANCEL, the lock's reason before all else. A site the story closes keeps its command, for the kernel to refuse. `ExpiresIn(site)`
is the ticks a good location has left, null for every other site and in a simulation, which has no locks either.
`Programs/` holds the Programs screen's rules (facility programs spec, Decisions 8 and 9). **`ProgramEditor`** is one
draft: it holds the kernel's immutable `ProgramRule`s and no form of its own, so undo is the list of earlier ones
(`MostUndos` 64), places are `ProgramPath`s, and `Faults` is `ProgramCheck`'s own. `Insert` and `Move` answer false and
change nothing where the program's type does not take the step, or where a step would stand below an `exit` in its list (`CanInsert`, `CanMove` and `CanAsk` say so before a drop, so the
canvas judges nothing itself); a `Move`'s index is the gap the player sees, counted with
the step still in place; taking out an `else if` keeps the choices after it, and `MoveChoiceUp`
swaps one with the choice above. `Revert` is an edit like any other. `AddRule()` appends an empty `RULE n` (the first n free in any case) and
`RenameRule(index, name)` changes nothing for a name `ProgramCheck.RuleNameFault` refuses and answers its words, and null for one it takes; a rename is
an edit, undone like one, and enough to make the draft `Changed`. `Apply`
is the command, `AddProgram` or `ChangeProgram`, or null, and a rename is its own command outside the draft.
**A job's size has a number and a unit** (`SlotUse.Number`, `SlotUse.Unit`): one unit is turned into the other by what a full run makes, which cannot be said where the product has several recipes, and then
a change of unit starts at 1 and there is no hint.

**`ProgramBlocks`** is what can be dropped for a type (a `ProgramFor`: a facility type or the purpose of a bot's tool; a bot is offered
the questions of any bot, and `armour is [n] %` and `this cannot fire` only where its purpose's tools are weapons, `target = [kind]` (the kinds its purpose lists, `SlotUse.Kind`; a fresh one comes with `sort by
distance low first`), `tactics = [tactic]` where its purpose lists any (`TacticsFor`, `SlotUse.Tactic`; one that holds a range has a list more, `at best range` or `at`, and then the percent, `SlotUse.Range`, once the
number is found or the line says one; a pick of a tactic that holds none drops it, and one that does keeps it), `where [property] [cmp] [n]`, `sort by [property] [low|high] first`, `return to craft` and
`exit`, and nothing of a facility's; every type is offered `exit`; a stage's controls ask the kind of the target above it, `ProgramBlocks.Within`, passed to
`Slots` and `With`: distance and locks, then the kind's own, numbers only for a sort, locks 0 to 8, kg and m in whole
units, a tag by = and != over its values; a where switched to a tag becomes `= first value`, to a number `>= 0`, which lets everything through). The
editor puts a stage only in a target's stages and nothing else there, keeps every where above every sort and at most
six (`CanInsert`, `CanMove`), and `SetKind` changes a target's kind in one edit, dropping the stages the new kind cannot
answer. **An `if any`'s where lines are edited as a target's are** (`2026-12-29-fighter-programs-worth-writing-design.md`, Decision 9): the same paths, moves and `SetKind`, and no
sort. **What a vessel has yet to find is on no block and in no list** (Decision 20; by `WorldSnapshot.Finds`), and `ProgramBlock.New` marks what no program of the player's says
yet, worked out from the programs and remembered nowhere. The campaign's lesson step is `PublisherDemo.PrefersFreeRocks`: a first sort on locks low first, or a where on
locks that keeps only free rocks; the demo's is `LeavesSmallRocks`, a where on load that refuses less than a bot carries.
A pad's blocks begin with `if this carries cargo`, its own hold's answer (`Fact.CarriesCargo`), since `storage has` reads Resource
Storage and not the pad. Each block carrying the step it drops, and the controls on a step (`Slots`, changed by `With`, both
one walk of the step: a control is one call in `ProgramBlocks.Walk`, and a new one is written there alone), offering products and sources of unlocked recipes only (`WorldSnapshot.UnlockedRecipes`)
but always what the program already names. **`ProgramWords`** is what each word means (`docs/superpowers/specs/2026-12-31-program-words-design.md`): `For` is the WORDS list, read off
`ProgramBlocks` so that it holds what the player may say now and nothing to be found; `Means` is a step's sentence, or a choice's in a list, and `About` is a step's with one for each choice its controls show. **A new word, choice, tactic, kind or
property needs a sentence there**, or `ProgramWordsTests` fails; its example is a step printed by `RuleText` and held to `ProgramCheck`, never a string. **`ProgramScreen`** is the screen's state, kept by the shell across a view change:
the facility or the bots' purpose picked (`PickPurpose(purpose)`: one with programs is `Purpose`, and RUN, worded GIVE TO ALL, sends
`SetNewBotProgram` and a `SetBotProgram` for each bot of the purpose in a hangar that keeps another; `KeptAway` names the ones in none,
which are sent nothing, and says where each is by `BotPlace.Of`, as Robotics does; one with none, the story's missions, is `OnBot` with nothing to edit), the program shown (two
choices, since showing a program changes no facility), and a draft per program, with at most one new program per
kind; a new bot program starts with GO HOME, `if this carries cargo / return to craft / exit`, and an empty FIND; a
facility's with CHOOSE A JOB and LOAD FOR IT (`load what job needs`), a pad's with an empty UNLOAD. `Edit` on a
built-in program tries the change first, then sends `CloneProgram` and makes it on the copy, so a drop that does not
fit leaves no copy, and every bot at home that kept the original keeps the copy, as new bots do if they started on it (commands after the clone's, since
`CloneProgram` names a facility; CLONE does the same); a bot away stays on the original; `Apply` keeps the undo
(`ProgramEditor.Applied`); `JobStep` is null on a changed draft, whose lines the facility has not read. The view calls
`See` with every snapshot. **A fighter's program shows how its fights came out** (`ProgramRecord`, `RecordLines`;
`2026-12-29-fighter-programs-worth-writing-design.md`, Decision 5): of the program as applied and never of the draft, over every trip the vessel keeps whose
own copy of the program has the same id **and** the same rules, whatever they are called (`ProgramEditor.SameSteps`), and which flies today as it flew (`MissionReplay.FliesOtherwise`,
which `UnderNewerRules` asks too). What either leaves out is counted on a line of its own. A crew's two programs have each their own bots' share. `TacticsNote` says that a tactic lasts while a rule sets it and how a bot flies with none, since neither stands in a line. **`ProgramTargets`** lists what runs a program: the facilities, then under BOTS each purpose
some program is for, by its label (`Mining rocks`, `Purpose` set and `Runs` what a new bot of it starts on), then `Story missions` (`Runs`
null, only to say the mission is uploaded: `Missions/EvidenceMission`); and the programs of a type with who runs
each, unbuilt slots included, since the kernel refuses to delete a program for those too, and for a bot program
`NEW BOTS` and the name of every bot that keeps it, wherever it is.

`Robotics/` holds the Robotics screen's rules (`2026-12-25-bot-equipment-and-robotics-design.md`, Decision 10). **`RoboticsScreen`** is the screen's
state: the bot picked, one draft, the refits planned, the socket picked, and the button's `ConfirmGate`. The rows and words it answers with are in
`RoboticsRows.cs` (`BotPlace`, `BotFigures`, `FittingWords`, `CardWords`), `SocketBoxes` marks the boxes and `BotRecord` reads a bot's trips. `BotArt` names the drawings, by the frame's id, its tool and whether camouflage is in it.

- **Nothing but a second press of the button, a rename and a change of program changes the world.** A draft and a planned refit are the
  player's thoughts: kept for the session (`ParkedLifetime.World`), never saved, and free until ordered. A plan is kept while its bot is away.
- **What may be ordered, what it takes and why not are the kernel's plan and its answers**, planned again on the confirming press. A
  second opinion here would offer a press that does nothing.
- **Every press the model hears of disarms the button**, and `See` disarms it when what it would order can no longer be ordered. The model
  gets no snapshot while its screen is closed, so whoever closes it calls `Back()`, or the next single press would send a bot off.
- **A copy is of what a bot is, whole, and never of its planned refit.** `CopyOf` and `CreateCopy` take its program too; `CopyFrom`, a refit, takes its fittings alone, as AUTO FIT does. `CreateCopy` has a gate of its own (`SubjectGate`, by bot), taken back by every other press and by `Back()`.
- **REPAIR plans and orders nothing** (drone swarm spec, Decision 7): it makes every broken socket of the plan whole and keeps the rest of it, and the one button
  sends it. A broken part may also be chosen again in its own box, which mends that one. A damaged bot says so on its row (`CardWords.Damage`).
- **What the story keeps back is not on offer** (`OnOffer`, by `StoryLock`): no purpose, fitting or program of it, and a kind of socket with nothing else reads
  `NOTHING TO FIT YET`.
- **A part for the other size of frame is listed and refused, and never left out** (`2027-01-02-frame-sizes-design.md`, Decision 4), or the player would not learn
  where it goes. A socket for which all on offer is of the other size reads `NOTHING TO FIT YET` too (`SocketBoxes.IsAnythingFor`), and a draft moved to the other
  frame names what that frame does not take.
- **The roster lists the vessel's bots, then the unfinished orders for new ones, then the draft.** An order cancelled once its bot is made is over and its bot is not
  met yet, so that bot shows no row until it lands in the hangar.
- **An ordered refit says what it has still to change** (`SocketBoxes.Changes`), in the strip's notes, read off the order against the bot's
  build and not off the plan, which goes with the press. So it is there after a load, and gone once the factory has changed the bot, who is
  not home yet. The boxes stay what the bot carries.
- `EventNews` words a refit's end by its bot (`HM-K8 was refitted`), since the order's goal is a unit of the frame as a new bot's is.

**`MissionReplay`** (`Missions/`, `2026-12-23-mission-replay-design.md`) plays a delivered mission again: whole milli-ticks
from the launch, and `Mission`, the record as the snapshot carried it at that moment, which `TripClock` reads like a live
one. Nothing is recorded: `MissionState.Run` already holds the run the kernel works out from the saved crew and programs, so
**a replay is worked out with today's catalog**, and a retuned site replays an old trip differently (#115). A rock
field is grown again from the seed the mission saved (`Mission.FieldSeed`), so the rocks of a replay are the trip's. The open replay is
`MissionMonitorModel.Replay`: while there is one, nothing featured counts as seen. **A replay whose `Length` is not what the
trip took, or whose crew is lost where the trip's was not, says so** (`UnderNewerRules`, against `MissionState.DockedAtTick`; trip simulation spec, Decision 15), and a
simulation, which docked nowhere, never does. `SeekTick` goes to a tick exactly, for a moment the report names; `Seek`
is the scrub bar's, and a permille of a long trip is several ticks wide. `Hold` stops it there until PLAY, which is what
a press on a mark or on a line of the report asks; `TicksFromLaunch` is where it stands in `SeekTick`'s terms.

**`ReplayLanes`** (`Missions/`; trip simulation spec, Decisions 13 and 14) is a trip that is home read as a lane a bot:
spans of the work end to end, the report's lines about a moment as marks, and the report as `ReportLine`s that lead to
their tick. `ReplayWords` holds every word of it.

- **It reads the run's legs and the report's notes and keeps no trace**, so a lane cannot show a wait the report does
  not count. A standing tick is waiting inside a `NoRockMatched` note's span (`NothingMatched`, where a swarm flies), else holding with cargo aboard, else idle;
  a bot with a `NeverMatched` note waits for the whole work. One waiting span a note, of exactly its ticks.
- **`Of` answers null for a trip still away**, whose run holds what its bots have yet to do. A replay's `Mission` is the
  trip at the moment on screen, so the lanes are made once from the trip the replay was opened on: they are
  `MissionMonitorModel.Lanes`, set by `Open` and `OpenSimulation` and cleared with `Replay` (`EndReplay`), and a view
  is handed them.
- **What a pointer reads on a lane is the lanes' to say** (`Tip`: a transit outside the work, else the span the tick is
  in; `MarkTip`: every line that stands on a mark). A mark carries its tick, its line's number and its words, and
  nothing of the kernel's note.
- **A fight has a lane a drone too, under the bots'** (drone swarm spec, Decision 16): `Bots`, `Drones`, and `All`, which is the order a view draws and a
  picked lane is counted in. A fight's span is with one target, `LaneSpan.Whom`, and ends where the flier turns to another; the tooltip and the sentence
  both name it from there. A drone's fall is a mark on its lane and on the lane of the bot that felled it. A lane ends `Down` in `LaneTone.Fallen`.
- **A change of tactic, or of its number, does not cut a fight's span**, and a retreat is a span of its own (`LaneKind.Retreating`), with a `Whom` while the bot still has an enemy:
  one that calls it off goes on with the same fight.
- **The lanes are not mining's alone** (the owner, 2026-12-27: a combat mode is to use them). A `LaneKind` names a
  `LaneTone` (`LaneLook.ToneOf`) and a word, a view draws tones and knows no kind, and its legend is `Kinds`, the kinds
  the lanes hold. A new mode appends kinds and rows; it opens no view.
- **A replay's lanes are `MissionMonitorModel.LanesOf`, a simulation's `SimulatedTrip.Lanes`.** A replay's name their bots as
  `ReportOf` does, so the texts of the lanes' report are that report line for line. A simulation's are the only report it has,
  and its comparison leads there as a line about no moment.
- **What a fight taught stands before its bill** (`MissionMonitorModel.EndOf`; the spec below, Decision 20), off `MissionState.Finds`, in the feed's report and the lanes' alike. A
  simulation has none.
- **A fight's report opens with its verdict** (`FightBill.Verdict`; `2027-01-01-rehearsal-polish-design.md`, Decision 2): `WON`, or `NOT WON · 91 % DAMAGE DEALT`, in the feed's report and the lanes' alike, left out where the bill is. `ReportLine.Outcome` marks it for its colour. `Compared` has no line for a fight, whose win takes longer than its rout.
- **A fight's report ends with its bill** (`FightBill`; `2026-12-29-fighter-programs-worth-writing-design.md`, Decision 5): what landed, who is lost, and what
  mending what broke takes, as lines about no moment. The price is `JobRecipe`'s, as REPAIR's order is, and is of what this trip broke: a fitting that was
  broken as the bot left is on the bill of the trip that broke it. Only a trip that met a swarm has one, and only while it flies today as it flew.

**`ReplayReasons`** (`Missions/`; trip simulation spec, Decisions 16 and 17) is why each bot of a replay does what it
does, as one sentence, `{NAME} · {DOING} · {CAUSE}`, and at VERBOSE the rows of the rocks its pick weighed.

- **It works no cause out.** The doing is the lane's span and the run's leg under the tick; the cause is the entry of the
  kernel's `FieldTrace` in force there. Nothing here reads a program but for the line an entry's path points at.
- **A fighting flier's sentence says its last shot at the target it has now** (`2026-12-29-fighter-programs-worth-writing-design.md`, Decision 4), with what range
  and turning took of it, between the doing and the cause. It is *for* so much and never *did* it, since the target may have fallen first in that tick.
- **It names the tactic flown and what set it** (Decisions 11 and 15 to 18): `CIRCLE BY DODGE`, `HEAD ON AT 120 % BY FIGHT`, or `HEAD ON, NO RULE SETS ONE`. The rule is the trace's
  (`TraceEntry.FlownBy`), and never read off the program. A target let go is said after the pick that followed, for as long as that pick stands
  (`ReasonWords.LetGo`, off the pick's `Dropped`; Decision 22), and a row has a tag of its drone only where the target asks it. A drone's names the tactic alone. A retreat's cause is the action that set it.
- **A drone's sentence says what it does and never why** (drone swarm spec, Decision 16), and lists no rows: the swarm's program is a find of a later step.
  What a number is of, a rock, a drone or scrap, is `TargetNoun`'s to say, since a rock and a drone may both be 2.
- **`Of` answers null unless the run flown while tracing is the run handed in**, and for a trip with no lanes, so a
  sentence never explains a trip that did not happen. The words come from the crew's own copies of the programs.
- **Every word is in `ReasonWords`**, which takes no decision, and a rule's line is `RuleText`'s, never written again:
  a rock's reading is cut from the line `RuleText` prints for a where on that property.
- **`Listed` is the rows with what each is** (`ReasonRow`: its words and a `RowTone`, the heading, the rock chosen,
  one left behind it, one refused), so a view lights a row without reading its words. `Shown` is the cells a view draws of them as `ReplayLaneLayout.Verbose` stands them, the one that counts
  the rocks left out included.
- **Outside the work there is no sentence and no row**: the tick the work ends on is outside it. A row's ticks count
  from the launch, as the replay's clock and its marks do.
- **The reasons are `MissionMonitorModel.Reasons`**, made with `Lanes` in `Open` (from the crew the mission kept,
  `SimulatedTrip.AsFlown`) and `OpenSimulation` (`SimulatedTrip.Reasons`, the copies) and cleared in `EndReplay`.
  `PickedLane` is the lane the player pressed, null until a press and cleared there too; `PickLane` ignores a lane the
  trip has not. `LaneOn(lane)` names the lane the sentence is about: the pick, whatever its bot does, and before any the first bot out.
- **`TripCamera` says what a trip's picture has to hold at a tick** (`docs/superpowers/specs/2026-12-31-trip-camera-design.md`): on arrival the craft, the rocks or the ship and its drones, and whoever is out; after that it widens for a flier near
  the edge, tick by tick, from the ticks past alone. It never asks the run about a later tick, though the run has them all, or a replay would be framed by what has not happened yet. The arithmetic is `TripFrame`'s, in `Dimenship.Shell`.
- **`MissionMonitorModel.Said` is what stands under the lanes at a moment** (`ReplaySaid`): the bot is the pick, else
  the first lane out, which the view hands it; a pick is marked wherever the replay stands and any other bot only
  while the line is about it; rows are given at verbose only; and with the lanes given up nothing is said. A view
  decides none of it.

**`FightStage`** (`Missions/`; drone swarm spec, Decision 16) is what a fight looks like at a milli-tick: where the ship lies and how wide the ring is,
every flier's place, turn, aim and cargo, the shots, the breaks and falls, and the scrap left. A timeline carries it as `MissionTimeline.Fight`.

- **It reads the run and works nothing out**: places are `FieldRun.Place`'s, a shot is one of `FieldRun.Shots`, and a flash stands on the very note
  the report words, so a picture, a lane's mark and a line are one moment. A stage that asked who was in range would one day draw a hit nobody took.
- **A flier is turned by its thrust and its gun by its enemy** (`FlierNose`, `FlierPose.Aim`), on a retreat too. A push under a tenth of the full is rounding in a flight at top speed, and turns
  nobody and burns nothing (`FlierPose.PushPermille`, a bot's alone). `WeaponOf` is the one thing of a stage its run does not say: the builds the mission saved do.
- **It is a function of its moment**, so a pause holds it and a scrub draws it right both ways. `LaneOn` counts lanes as `ReplayLanes.All` does.
- **The Lost Freighter's drawing is three windows high**, because its drones give ground and lead a bot off a strip of one, and a frame reaches only as far as there is a
  drawing (`WhoeverFightsAtTheFreighter_IsOnItsDrawing_OnEveryShippedProgram`). A longer chase asks for a taller one.
- **A flight away from the fight leaves the picture**: with nothing picked, a replay's sentence is about a bot still in it (`LaneOn`).

**`MissionLog`** (`Missions/`) is what happened on one trip, in order: the craft's steps and every bot's legs, each at the
vessel's tick, for debugging and analysis (#115). It is worked out from the mission's record like a replay, so it is not
saved, and a trip still away lists only what has happened. No screen shows it yet. The event log says a trip once, as it
ends (`EventNews.IsNews`); what happens on the way belongs here and not there.

**The trip simulation** (`Missions/` and `Launch/`; `docs/superpowers/specs/2026-12-27-trip-simulation-and-analysis-design.md`,
Decisions 1 to 12) flies virtual copies of the player's bots over a field a past trip found.

- **A simulation is worked out outside the world and changes nothing.** `SimulatedTrip.Fly` calls the kernel's public
  `FieldRun.Of` with a delivered trip's `FieldSeed` and a `CopyCrew` a bay (the bot, its build and a program). It sends no
  command. That one is open, which keeps the computer busy, is the shell's to tell the kernel (*the computer*, below). Its `Mission` (id -1, launched at tick 0, delivered) is in no snapshot: it is
  made so `MissionReplay` and `TripClock` read it as they read a trip. The report of its `Lanes` opens with `Compared`, the trip as flown.
- **`PastFields.Of` lists the fields on offer**, those of the trips that are home, newest first, each a `PastField`. A lost trip's is on offer
  only where a bot of it never left the craft, and so came home. A replay's reasons ask for the field found and not for one on offer.
  `PastFields.Offers` is the one question behind the log's SIMULATE link, a replay's SIMULATE and the computer's hold
  (`TripLog.CanSimulate`, `ComputingReport.For`), so the three cannot disagree about a trip. The computer's SIMULATE
  opens on `ComputingReport.Field`, the latest (`PastFields.Latest`), filled as flown; only CHANGE CREW reopens the
  setup as it was left.
- **The launch screen draws an `ILaunchSetup`**, which `LaunchComposer` and `SimulationComposer` both are. A sentence
  both have and word differently is in its `LaunchWords`. What only a simulation shows (the field list, the readout
  beside the trip as flown, the chips) the screen draws only over a `SimulationComposer`, in `SimulationWords`' words.
- **`SimulationComposer` is built afresh on each opening, over a parked `SimulationSetup`** (the world's: the field, the
  bot in each bay, a program picked for a bot). Any roster bot of the site's purpose may be copied, wherever it is, as
  it is fitted now. `ChooseProgram` answers null, because a pick is the copy's alone. The estimate is the trip itself
  and no range, since the field is known.
- **A simulated fight is twenty** (`SimulatedFights`; `2026-12-29-fighter-programs-worth-writing-design.md`, Decision 6): the trip's own seed, then the first
  nineteen of 1, 2, 3 … that are not it (`SeedsOf`). One `SimulatedTrip` is handed about as for mining, and knows the `Fights` it is one of and its `Swarm`.
  - **It is compared with the crew as flown over the same twenty**, never with the one real fight, and says both numbers and no verdict. Won is
    `FightBill.IsWon`, the program's record's rule too.
  - **A fighter's copy flies repaired** (`SimulationComposer.BuildOf`), or a program would be blamed for a gun the last trip broke. A miner's is the bot as it is.
  - **`SimulationComposer.Readout` is what the screen draws**, of a rock field and of a fight, and its `Words` are the chosen field's, asked on every render.
  - `MissionMonitorModel.WatchFight` plays another of the twenty: no second simulation, so nothing is told to the kernel or remembered for the demo.
- **`ProgramGift.Of` is the only command a simulation leads to**: one `SetBotProgram` for each bot whose copy flew
  another program than it keeps, read off the vessel as it is now, with the reason the kernel would refuse it. The
  setup and the replay both ask it, so a gift given, one whose program is deleted, or one for a bot since refitted
  for other work is offered by neither.
- **One word names the thing.** `SimulationWords` holds every word of a simulation; a bot is `VIRTUAL` wherever it is
  named, and `SimulationWordsTests` fails on a word that says COPY outside the band's sentences.
- **`MissionMonitorModel.Simulation` is set and cleared with `Replay` in one place** (`EndReplay`), so a real trip's
  replay never plays under the word SIMULATION. One simulation is open and none is listed. **The model remembers that a
  crew's or a fight's replay was asked why and every simulation run** (`AskedACrewWhy`, `AskedAFightWhy`, `Simulated`), for the world and through
  `EndReplay`, because the demo's director asks both and a step must last once it holds; no view shows either.

**The computer** (`Computing/`; `docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md`, Decisions 6 and 9)
is words and one chart over the kernel's `ComputerReading`. Nothing here adds up micro-cores: that sum is `CoreUse`'s.

- **`SimulationGate` is the one answer to whether SIMULATE can be pressed**, for the panel, a replay and the log's link. It never holds while a
  simulation is open, whose micro-cores are its own to use. `IsForgotten` is the other half: one is open and nobody sees it.
- **`BusyChart` is the shell's memory and is parked with the world**, never saved. `Observe` is handed every snapshot, and a jump of many ticks fills every bar it passed.
  A bar is the average of its ticks, and the first tick seen fills nothing. `Revision` moves when the bars do, which is how a view knows to draw.
- **`ComputingReport` holds its services as members**, so two reports of an unchanged vessel are equal, and so are their services, which is how the panel leaves a button alone
  that a press is in progress on. A vessel with no
  computer has no report, and offers no simulation anywhere (`TripLog.CanSimulate`).
- **Research is the scan for a site** (`2026-12-29-computer-scans-for-sites-design.md`, Decisions 2, 7 and 9), and reads `NOT INSTALLED` until the story opens it, or
  where the content has no site to find. Its button is off only while a scan is under way: with too few micro-cores free it can be pressed, and the scan then waits by
  itself. `ScanWords` has every word of a scan and of a location, for this panel and the launch screen, and **none of them says a danger or a precision**. The panel's `RESEARCH`
  row shows once the scan is open (`ResearchShown`), so a campaign's panel before that is the demo's. A service is drawn lit by `IsLit`: it can be pressed or is at work.
