# Dimenship.ShellModel — the shell's interaction models

Loaded when working in `src/Dimenship.ShellModel/` (and, by import, `tests/Dimenship.ShellModel.Tests/`). The Godot views over these models are described in the nested `CLAUDE.md` files under `dimenship/scripts/ui/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

State a view holds across frames and edits, and the rules about it, where those need kernel
types and so cannot live in `Dimenship.Shell`. It references Core and Shell and never Godot
(`ShellModelAssemblyTests` checks it). `ComposerTargets` resolves the build and produce
lists from content once. **`OrderComposerModel` is the Operations composer**: it has no draft, undo,
locks, line picks or step edits; the player sets the quantity and a job's room (`SetRoom`, kept in the request's
`Rooms` through every refresh and a quantity change, forgotten with a new target), the plan is made again
from the request on every `Refresh` through `Planner` (the engine's `PlanOrder`), and `Approve` places it
once through `Placer` and locks; a kernel refusal is kept in `Refused`. **`Approve` plans again first**,
and when the fresh plan does not read the same as the one shown (jobs, runs, rooms, shortages, uses, overfill
and refusal; estimates ignored) it shows the fresh plan, sets `Replanned` and places nothing. `ToState()` /
`FromState(OrderComposerState)` park and restore the mode, the build slot (by facility), the produce target,
the quantity, the room picks and the approve lock across a view change (UX-01), and `RoomsFor(recipe,
snapshot)` is what a job's room picker offers: the built rooms of the recipe's kind. Only an order for stock
has a reactor's job to pick a room for, because no other plan holds one (reactor program spec, Decisions 1 and 5).
`ComposerTargets.Produce` offers a good a reactor can make from more than one thing **once per source and never without
one** (`Basic Metals from Matter Mix`, `from Hydrogen`, `from Scrap`), each with its `ProduceTarget.Recipe`, because a
stock order keeps its source to the end and is the player's to choose; a good with one source is its plain name. The demo's playthrough places orders (`PlaceOrder` of
`PlanOrder`, and `UnloadPad`), `FastForward` waits out an active, unheld order and leaves a room's own hauls
(`HaulPurpose` Call, Return, Delivery) out of the standing work it ignores (an order is the only way to
make work), and `EventNews` words `OrderCompleted`. `ConfirmGate` is the two-press arm-then-confirm of inspector BUILD, PREPARE SPACE and
Loadouts' ASSEMBLE. `SubjectGate<T>` is the same two presses armed **for a subject**: the hold's
EJECT arms for its item and amount, an order's CANCEL for its order and whether it would make Scrap, and `See` disarms
on any other subject, whoever changed it (the player, a refresh clamping the amount, a run starting), so a confirming
press never acts on a sentence the player did not read. `StoryArt.PathOf` turns a campaign intro paragraph's drawing name into the file the
demo's art library loads (`intro_1` is `demo/intro_1.svg`), one rule for both so a scenario's
campaign intro and the demo draw one picture per sentence. `Demo/` holds the director (publisher demo spec D5): `Beat` and `Objective` are data,
`DemoDirector` walks a beat list and ticks objectives off a `DemoState` (Briefing, then Tracking,
then Finished), and `PublisherDemo.Beats` is the demo's thirteen beats. `DemoState` is the snapshot
plus what only the shell knows: the `MissionProgram` as the Programs view has it, whether that view
is open, the trips already judged, and the tick the lead went to Mara (`LeadSubmittedAt`). An objective is therefore no longer a function of the
snapshot alone, because "program the bot" is done in a view and the world cannot see it until the
craft is sent. A beat's `Next` names the beat to go to after it (null, or a null result, means the
following one), which is how the demo loops through a fix without a second director, and
`OpensProgram` is a key the overlay opens in Programs on acknowledge, which the director never
reads. A `BeatKind.Debrief` beat judges the latest delivered, unjudged trip to the corridor as it is
entered, through a `DebriefSource` (the site, and the resolver handed in so the director stays
the durable part). **A trip is judged by the program it launched with**: `Observe` captures the
program on the first call that sees the mission, the next snapshot after the press that launched
it, and capturing at landing would credit a mid-flight fix to a trip that never flew it.
`DebriefHintAvailable` offers the fix hint only from the second failure, so a presenter who gets
it right in one or two trips is never nagged. `MissionProgram` is a neutral record of a mission
program (rules of conditions and actions or branches, with an `Other` kind for any block with no
meaning at a site), and `CorridorWatch.Resolve` reads it and never a Programs mock draft. It
is a stand-in the real program runtime replaces, said so in its doc comment: a pure function of
the program with no clock and no random source, answering Recorded, Spotted or Stalled with a rule
trace. It speaks the **general vocabulary** (`2026-12-15-general-mission-vocabulary-design.md`):
conditions read a subject (a selector over a class) or the bot's cargo against a comparison and a
number, verbs are TARGET, MOVE TOWARD, HOLD POSITION and RETURN TO CRAFT, and **every control the
mock shows is read here** (a lever that did nothing is the fault `MissionRule.Priority`'s doc comment
names). To honour them it holds a little authored truth and no site simulation: the corridor in whole
metres (landing 0, alcove 10 and corner 36 as COVER, lab door 58 as OBJECTIVE, the drone's watch 52 and
dock 80), the sensor's 30 m, the drone's 20 m sight and the recorder's 25 m reach. It reads the rules
at moments: quiet ones, one per metre of the drone's one **sweep** (which finds the bot at the first
place it stops at or past 30 m, the stand-in's one authored piece of timing), and the **pass**, once
after it, when the cleaner gives the recorder something to record. Verbs claim the bot's target or
movement channel by priority, list order breaking a tie; with movement free the Evidence Collector
works the target (walks into reach, then records an objective). The drone sees a bot within 20 m
that is not hidden (at cover and still). A walk ends when a quiet moment changes nothing, and takes
at most `MaxMoves` (12) moves. `DemoCheckpointFile` is version 3 for this shape. `CorridorWatch.Walk` is that walk
with the bot's steps recorded (`MissionWalk`), and `Resolve` is its outcome, so the debrief and the
animation read one walk. An objective latches, so a
checklist never un-ticks work the player did, and **an objective must also last once it holds, as a
rule for any new beat**: F8 stops on the tick one first holds, and a running clock may advance once
more before the shell hands the director a snapshot, so a condition true for a single tick is one the
director misses and the beat then stands still. **The two bot beats' objective is a bot aboard with no
order for it still under way** (`RecipeOrder.UnderWay`), not a whole bot anywhere: ASSEMBLE's order is
under way until the bot reaches the hangar, a beat that opened sooner let the next order plan a second bot
by the planner's hold-only supply rule, and a bot whole in the factory's buffer for one tick was an
objective F8 could stop on and the director then miss. The director observes only; it changes the world
through nothing but `Execute`. `Beat.Art` is the list of line-art paths a beat shows, relative to
`res://assets/` and in drawing order, and empty for the debrief; a plate pairs art `i` with sentence
`i`, so the intro's four sentences have four drawings, and `Directive` and `Plate` take it as a
parameter so a beat cannot be added without deciding what it shows. The director never reads a
path. The intro, lawyer, lead and reply plates carry the story's sentences, copied from
`docs/Story v0.1.md`, which is where a change to them starts (the lawyer's is `StoryPlates.Lawyer`, one copy that the demo's lawyer beat and the campaign's plate both draw, below); no placeholder ships, and
`EveryStoryPlate_SaysSomething_AndNoPlaceholderShips` holds that. The directive bodies, hints,
trace lines and outcome headlines are authored copy. A read projection thrown away after use still belongs in `Core/Presentation`;
this project is for state that persists across frames. Its tests drive a real engine on the shipped
vessel the way the view does, one control then one refresh.
Plan 4's presenter kit lives here too, as pure rules: `DirectorMemory` (the director's visit, index,
captured trips, judged trips and counts, which `DemoDirector.Remember` / `Restore` hand across),
`DemoCheckpoint` and `DemoCheckpointFile` (a checkpoint's demo half: beat, memory and program, in a
version-checked JSON file read the way a save is), `DemoPlaythrough` (plays the demo through on a
real engine by the commands the shell issues, deriving each move from the snapshot), `DemoCheckpoints`
(records one world and demo file per beat entered, both ending in `\n`), `FastForward` (runs a wait
to its end, capped), `PresenterCommand` (the four keys' names) and `CheckpointChoice` (which
checkpoint a jump lands on, by beat and whether the recording is made, never by visit alone).
Plan 7's rehearsal rules are in `Demo/Rehearsal/`: `DemoGlance` (what the overlay shows this frame,
read and never acted on), `RehearsalLog` (fed one glance per frame of frame time, with whether the
presenter is waiting on the game), `RehearsalReport` (the log judged against `RehearsalTargets.D1`, the
spec's eight beat-time rows summing to 9:45, under `RehearsalLimits.Spec`: under ten minutes, no still
screen over 3 s, and a briefing from its third appearance revealed in `GlassMotion.Total(GlassPace.Later,
hasArt: true)` plus 200 ms), `PresenterPace.Calm` (the autopilot's pauses) and `RehearsalArguments` (the
switch's parse). A report is Markdown in the invariant culture, and carries the exit code.
Plan 5's mission animation rules live here as well, in `Missions/` and `Demo/`. `TripClock.Of` turns
a mission, its site and a tick (plus the driver's sub-tick share, in permille) into a `TripMoment`:
how far through its phase and through the whole trip, both permille, from the kernel's stored phase
end and the site's authored lengths, and never from a clock of its own. `PacedSortie.Moment` is the one exception outside the demo, and it moves the drawn sortie, not the kernel's: a mined site's sortie drawn in real seconds (3 s out, a 4 s loop, 3 s back), whatever the trip's length, from the kernel's own clock and nothing the feed keeps (the Godot section's account of the featured feed has the rules). `TripOnScreen.Pick` is the
newest trip under way at a site with a scene, and `MissionPace.DemoSpeed` (×5) the speed the demo's
trips are timed for. A `MissionTimeline` is a bot's and a patrol's `TimelineEvent`s over the work
span in permille, and `StagePose.At` where the craft, the bot and the patrol stand at a moment.
`DemoTimelines.For` is the demo's two: the Rift's mining trip, and the corridor's bot laid
out from `CorridorWatch.Walk` beside one authored patrol that is the same for every program
(D2). **The corridor has a third walker, the cleaner** (`MissionTimeline.Cleaner`, a defaulted list,
and `StagePose.Cleaner`, which joins the hand-written equality): one walk from Varn's lab door
(`cleaner_in`) to the stairwell (`cleaner_out`) over `DemoTimelines.CleanerEnters` to `CleanerLeaves`
(670 to 850 permille), spanning the fixed program's recording with 40 to spare either side, the same
for every program, and standing only while she walks (`CleanerAt` is null outside it); the stage draws
her over the bot, and the bot's Record step draws a viewfinder (`MissionScene.RecordMark`: heavy corner brackets with a pulsing lamp and the word REC, closed on the cleaner and walking with her while she is in the corridor, and standing east of the bot when nobody is; a bot under 40 pixels, a card's, keeps the brackets and lamp alone). `StagePose.Recording` is that step, which the feed's header words `RECORDING`, and **`StagePose.PatrolInFocus` is the camera's glance at the patrol**: true for the first half (`PatrolGlancePermille`, 500) of a step in which the bot waits the patrol out or is caught by it, so the feed shows what the bot is waiting for and then comes back to the bot. Before it the patrol's watch stood at the feed's right edge or past it, and the alarm rang over a drone nobody could see. The bot's alarm, when it has one, sounds while the patrol is at its watch, and otherwise its first
hold ends **where the resolver let it go, on the patrol's way home** (`WalkStep.DroneReleasedAt`, the drone's
metres as the hold released during the sweep, mapped onto the patrol's move from `PatrolLeaves` 650 to
`PatrolHome` 850: the fix's < 25 m rule lets go at 61 m, so 714), never before the patrol leaves. It once ended
as the patrol turned to go, 16 m from the corner and inside its 20 m sight, and the fixed trip's recording
read as the same risk the first trip was caught taking. **A bot holding still at a place the timeline's
`Cover` names is drawn camouflaged** (`MissionTimeline.HiddenPermille`: a `Wait` at cover, easing in and out
over `CloakRampPermille` 80 of the hold; the corridor's cover is the resolver's own COVER places), which is
the resolver's hidden rule, so a recording bot, the first trip's, is never drawn hidden. The steps around that anchor are compressed to fit and never the
anchor moved (a walk's natural move length is 11 permille per metre walked, read from the metres
each `WalkStep` carries, so the preset's walk into
reach still reaches the corner at 396), because the patrol
is not scaled; a bot that stalls away from the landing stands idle and is recalled at `[800,1000]`,
so a stall holding the recording never reads as a homecoming. `DemoDirector.ProgramOf` answers the program a trip launched with, as the debrief judges it.
The Rift's trip is the kernel's sorties (`SiteWork`, below) and nothing authored per sortie:
`DemoTimelines.Rift(work)` lays each **round** in the kernel's own slot (`SiteWork.RoundStart`), so the
pad card, the header and the drone never name two rounds, and **a crew has a lane per bot that flies**
(`MissionTimeline.Lanes`: `Bot` first, then `FurtherLanes`, null for one bot so a one-bot timeline is the
record it was; `Lanes.Count` is `min(Bots, Sorties)`, not the crew, because a bot with no sortie to fly in any
round gets no lane). Lane `b` flies sortie `k = r × Bots + b` in round `r` while `k < Sorties`, so a short last
round leaves the further lanes aboard, and in its slot a lane flies `dock` → `stand_{k+1}` (`Fly`), cuts
(`Cut`), gathers (`Collect`), flies back (`Fly`) and unloads (`Unload`), the four kinds appended after
`Return`; lane 0 docks at `dock` and lane `b` at `dock_{b+1}`. Sortie `k` (from 0) visits `rock_{k+1}` from
`stand_{k+1}`, and the Rift places one worked rock for each of the most sorties a site may have
(`SiteWork.MaxSorties`, eight), all near the craft. `RockWear` is the worked rocks' stage at a moment,
whole, split, shards or gone, read from the round's work span (whole until the first cut ends, split to
the midpoint of what is left, shards to the turn for home), never going back, with earlier rounds'
rocks gone and later ones whole; a crew's round wears its rocks together, because every lane is on the
same step (`RockWear.Of(sortie)` reads the sortie's round, `sortie / Bots`), and `RockWear.Worked`
numbers the rocks across every lane. `PacedSortie.Frame` answers the drawn moment and the wear from one
reading of the round's time. `CraftShift` is the craft's presence at its station (absent, awaited,
shifting in, present, shifting out, departed): a shift lasts `ShiftMs` (1.2 s) of real time read from
the kernel's clock, or 300 permille of the transit with no real-time reading, which at ×5 is the same
1.2 s. `StagePose.Craft` carries it, and
`MissionTimeline.BotGlyph` is `"miner"` there and `"bot"` at the corridor, one glyph for every lane.
`MissionTimeline.LaneAt` says where a lane stands, and a further lane is **aboard (null) outside its
first and last event** unless its last runs to the end of the work, because standing such a miner at its
dock would draw it idling outside the craft through a round it never flew. `StagePose.Crew` is one
`CrewPose` per lane, the first from `Bot`, `Doing` and `BotFacing` so they cannot disagree, and
`StagePose` compares its `FurtherCrew` by sequence in a hand-written `Equals` that a new member must join,
or the same moment is two poses whenever a crew flies. The Rift scene places **`dock_2` starboard of
`dock`, a miner's side (24 units) below it** (Ruling TB3-1, re-placed for the 24-unit miner): a dock
mirrored to port sent lane 1's every flight through the craft's hull, and above `dock` a leg to `stand_3`
or `stand_7` crosses `rock_1`; `NoLegFromADock_CrossesAnotherRock` holds both docks to every stand-off.
Only two docks are placed, which the shipped limits need; a crew of three would fail
`EveryPlaceATimelineNames_IsPlacedInItsScene` until the scene places `dock_3`. A `Fly` is a flip and
burn (`FlightProfile`): turn from what the last event faced over the first 60 permille, burn
toward the target, flip between 470 and 530, burn to stop, and turn to face what it came for from
940, eased by `Distance` and never a straight lerp. Each place is looked at from the place
`Leg.Viewpoint` names (a leg's end from its other end), never from the bot's rounded position,
which made the flip swing both ways by turns; `MinerFacingTests` samples every permille of the
shipped trip for a jump. `MissionTimeline.Places` includes the places the bot only faces.
`StagePose.BotFacing` names the place the drone faces (and the one it is turning from) and never
an angle, because ShellModel holds no float; `Dimenship.Shell`'s `StageMarks` turns it into one,
a half turn always counter-clockwise, and works out the laser's end and the spall dots from the
moment alone. `TripHeader.Sortie` words the sortie under way, `SORTIE 2/4`, for the pad's card and
the Missions feed's header alike (`WORKING · SORTIE 2/4`), and past one bot `SORTIE 2/4 · 2 BOTS` (the
sortie is the highest under way, because a round flies `Bots` at once, so two bots read 2/4 and then 4/4), and the feed's cargo bar shows
what is mined.
The craft does not fly; it moves by dimensional shift, so it appears at its station (`landing`) and
leaves it in place, and no scene has an approach corridor or an `approach` place any more. Its glyph
is a hexagonal hull with no nose or tail, never rotated, on a 128-unit canvas (`MissionGlyphs.CraftSide`,
twice a walker's), split into the hull (`craft.svg`) and the drive (`craft_drive.svg`) so the drive can
turn. The Rift's miner is a 24-unit silhouette, a lit body under a full-strength edge, about a fifth of
the craft. The miner's `dock` is outside the craft's open starboard cradle.
`Launch/` holds the launch holoscreen's rules (launch holoscreen spec, Decisions 3 to 9, as built through
step B). `LaunchComposer` is the screen's model: the mission type, the site, the bays (`LaunchBay`, **one
per bay of the pad's craft**, `craftBays`; those past `OpenBays`, the least of the site's `botLimit` and
the craft's bays, are closed and say `CLOSED · SITE LIMIT {n}`, and at a site that needs no bot the first
says `NO BOT NEEDED` and the rest are closed at the kernel's limit of 1, so no closed bay promises a limit
the kernel does not hold), the hangar's bots as the pad sees them (`HangarBot`, free stock only, because a launch
takes free stock and a count that included a bot set aside for a delivery would offer one the kernel then
refuses), the `TripEstimate` from `SiteWork` and the phases the kernel will step, and the one
`LaunchExpedition` a LAUNCH press issues, carrying `Crew`, the bays that hold a bot. `TripEstimate` has the
rounds the crew flies and `OneBotTotal`, the same trip flown by one bot, so `Saving` is what the crew buys
(80 ticks for two at the Rift, which the screen draws as the ghost of the one-bot trip and as `2:10 −1:20`,
U+2212). **It adds no launch rule of its own**: `Command` is formed
whenever a bay holds the site's bot, and a refusal is the kernel's, worded by the kernel, because a
composer that re-derived the launch's checks would one day hide a launch the kernel takes or offer
one it refuses. It is **built afresh on each opening and never parked or saved**, because the bays' bots
are derived, so a rebuilt composer shows what a kept one would and a parked
one would be a second copy of the hangar that could go stale. **The screen opens with the crew last
sent** (Decision 9): the bots in the manifest of the latest mission of the chosen kind, from any pad and
in any phase (a trip called back while preparing still says what the player meant to send), clipped to the
hangar's free bots and both limits, and one the first time. The count is read off the snapshot's missions
and stored nowhere, because a count kept in the composer is lost on every opening and one kept in the world
is the count stored a second way. Each bay carries a private `BayChoice` (`Auto`, `Filled`, `Emptied`)
and **`Fill(int bay, ItemId?)`** is per bay, refusing a closed bay, a bot the site does not take and one
more bot than the hangar has free, so the screen cannot show bays the launch would not fly. Bots go to
bays in bay order, so a bot that leaves empties the last bay that held one. It keeps two kinds of empty
bay apart, per bay: one the player emptied with LEAVE EMPTY stays empty until they fill it, and one
empty because no bot was free (or its bot left) fills again on a later refresh, so a screen open while
ASSEMBLE finishes needs no hand to put the new bot in; choosing another kind or site forgets every
choice, which were about the old one. A bot that adds no round, because the work is as many rounds
with it as without (a third bot at the Rift), is noted `SAVES NO TIME`, counted by bots aboard and not by
bay number, so emptying bay 1 does not make bay 2's bot a second one. `LaunchPadChoice.For` is the pad `GO TO LAUNCH PAD` lands on: the first
built pad with no craft under way, else the first built pad, else the first pad, among the pads whose
space is ready (`MissionMonitorModel.ReadyPads`, which the Missions feeds read too), so a bare pad is
never chosen and the command answers nothing only when no ready pad exists (a button that did nothing on a new campaign would read as broken),
in the pads' declaration order, which the Missions feeds keep too.
`Story/` holds step C's two rules. `StoryPlates.Lawyer` is Mara Quell's plate (kicker `A MESSAGE FROM HOME`,
the `lawyer` drawing and the story's Beat 4 sentence), a `ScenarioIntro` so the campaign plays it on the
intro's glass, and the demo's lawyer beat is built from it through `PublisherDemo.Plate(string, ScenarioIntro)`:
the demo and the campaign cannot show two lawyers. `LawyerRequest` is the shell's side of a split the
kernel keeps: `Flag` (`lawyer_request`, the one the Native Strata a day behind's `unlock` names), `Due(snapshot)`
(locks on, the flag not yet recorded, and a Mining trip delivered, so it is never due in free play or the
demo, and a cancelled trip does not count), `Reason(flag)` (`Opens when the lawyer asks for evidence.` for
that flag, `Opens later in the story.` for any other) and `Awaiting` (`AWAITING A REQUEST`). **The kernel
never decides when a story beat happens**; it remembers that one did, and `Due` is the shell deciding.
`LaunchComposer` shows a closed site and refuses it, never hides it: `KindLock(kind)` is null while some
site of the kind is open, else the reason for the flag its first site waits for, `SiteLock(site)` the same
for one site, and both read `StoryLock.ClosedBy` over the snapshot, never a site's `Unlock`. `ChooseKind`
and `ChooseSite` return `bool` (false, and no change, for a locked choice; they still throw for a kind or
site that does not exist). A `Refresh` that finds the chosen site closed moves the choice to the first open
kind and its first open site, so a composer built before its first snapshot, which opens on the
first kind, lands somewhere that can launch once it reads the locks; when nothing is open anywhere
the choice stays and the kernel's refusal speaks. Flags only accumulate, so a later refresh can only open.
`Programs/` holds the Programs screen's rules (facility programs spec, Decisions 8 and 9). **`ProgramEditor`** is one
draft: it holds the kernel's immutable `ProgramRule`s and no form of its own, so undo is the list of earlier ones
(`MostUndos` 64), places are `ProgramPath`s, and `Faults` is `ProgramCheck`'s own. `Insert` and `Move` answer false and
change nothing where the rule's kind does not take the step; a `Move`'s index is the gap the player sees, counted with
the step still in place; taking out an `else if` keeps the choices after it, and `MoveChoiceUp`
swaps one with the choice above. `Revert` is an edit like any other. `Apply`
is the command, `AddProgram` or `ChangeProgram`, or null, and a rename is its own command outside the draft.
**`ProgramBlocks`** is what can be dropped for a type and the controls on a step (`Slots`, changed by `With`, both by
the one order `Uses` writes), offering products and sources of unlocked recipes only (`WorldSnapshot.UnlockedRecipes`)
but always what the program already names. **`ProgramScreen`** is the screen's state, kept by the shell across a view change:
the facility picked, the program shown (two choices, since showing a program changes no facility), and a draft per
program, with at most one new program per kind. `Edit` on a built-in program tries the change first, then sends
`CloneProgram` and makes it on the copy, so a drop that does not fit leaves no copy; `Apply` keeps the undo
(`ProgramEditor.Applied`); `JobStep` is null on a changed draft, whose lines the facility has not read. The view calls
`See` with every snapshot. **`ProgramTargets`** lists what runs a program, the Evidence Bot among them
(`Facility` null), and the programs of a type with who runs each, unbuilt slots included, since the kernel refuses to
delete a program for those too.
