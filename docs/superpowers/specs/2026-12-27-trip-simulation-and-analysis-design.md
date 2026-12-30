# A Trip Can Be Simulated and Analysed: Design

Date: 2026-12-27
Status: Approved by the owner, 2026-12-27, after a brainstorm of issue #115 on 2026-12-26 and 2026-12-27. Step 1, the
Simulation (Decisions 1 to 12), is built: `docs/superpowers/plans/2026-12-27-trip-simulation.md`, *As built*. Step 2,
the lanes and marks (Decisions 13 to 15), is built: `docs/superpowers/plans/2026-12-27-replay-lanes-and-marks.md`, *As
built*. Step 3, the reasons (Decisions 16 and 17), is built: `docs/superpowers/plans/2026-12-27-replay-reasons.md`, *As
built*.
Decisions marked **my call** were proposed by the session that wrote this; the owner approved the spec with them in it.
**Changed in part, 2026-12-28**, by `docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md`, Decision 6: an open simulation holds
some of the computer's micro-cores, so opening and closing one each send the kernel a command, and SIMULATE is off while they are not free.

## Goal

The player can find out why a mining trip went as it did, and what another crew or another program would have done on
the same rocks, without sending anything.

It comes as two things on one base:

- **Analysis.** A replay shows where each bot's time went and names the rule behind what a bot is doing.
- **Simulation.** The vessel's computer flies virtual copies of the player's bots over a field a real trip found, and
  plays the result as a replay, set beside the trip as flown.

## Source material

Issue #115, *A mission's replay can be analysed: what each bot did, why, and what would have gone better*, and its six
questions.

The owner, in the conversation that brainstormed it:

- On who it is for: "The player first, built so the verbose level follows."
- "I think the best would be to use the site for 'Simulation'. Once the player has visited the site, he can simulate
  sending bots to the site, and replaying it quickly or slowly (without speeding up the game time, just simulation
  time). So, this is 'what would happen if I sent with that program'. Any bots that are constructed can be used for
  simulation, we 'make virtual copies' of those and run, even if the real bot is busy somewhere."
- On which field a simulation flies: "Past fields." A summary over many fields is set aside as issue #132, perhaps
  behind an upgrade of the computer.
- "Maybe we should add a facility (like power) Central computing, that for now will allow Simulation." It is there
  from the start, as power is. It was designed and built on the same day
  (`2026-12-26-central-computing-card-design.md`, pull request #133), with `SIMULATE` on its panel, disabled.
- On what analysis shows, of three choices (lanes and a sentence; the program lit line by line; the rocks a pick
  weighed): "go for 1."
- "the player uses the UI similar (or the same) lunch pad to send multiple bots, picking from the full list, the UI
  should have clear mark SIMULATION. We should allow changing program for non-story bots from that screen."
- "yes, the pick is for the copy. We should make it obvious that this is a virtual copy and the whole thing is
  simulation."
- On how it is built and in what order: "yes, approach 1 in that order."

Related specs: `2026-12-23-mission-replay-design.md` (the replay this stands on, and its known limit on content
changes), `2026-12-23-seeded-rock-field-design.md` (the field and its report), `2026-12-20-mining-bot-programs-design.md`
and `2026-12-21-named-rules-design.md` (how a bot's program decides), `2026-12-21-target-picker-design.md` (how a target
is picked), `2026-12-13-launch-holoscreen-design.md` (the launch screen), `2026-12-25-bots-are-individuals-design.md`
and `2026-12-25-bot-equipment-and-robotics-design.md` (the roster and a bot's build).

## What exists

Read from `master` at `5ebe03e`, 2026-12-27.

- **A field trip is a pure function.** `FieldRun.Of(site, dock, crew, catalog, seed)` works out every bot's legs, what
  lands and the report from the site's rules, the craft's hold, each bot's build and program, and the seed the field is
  grown from. It reads no clock, no random stream and no world state. It is public, and the launch screen already calls
  it twenty times for its typical trip (`TripSamples`).
- **A mission keeps everything that function needs**, for the life of the campaign: its site, its pad, its seed, and
  for each bay the bot, its build as it left and a whole copy of its program. The snapshot carries all of it
  (`MissionState.FieldSeed`, `Bays`, `Bots`, `Builds`, `Crew`) and the run itself (`MissionState.Run`).
- **A replay is a reading of that run** (`MissionReplay`): its own clock in milli-ticks, three speeds, a scrub, drawn by
  a `MissionFeedView` of its own in the Missions panel. It changes nothing in the world and runs while the game is paused.
- **The run explains part of itself.** Its report (`RunNote`) says who waited and where, who found a rock gone, which
  rock was split, what came home short and why the trip ended. `FieldTrip` knows the tick of every note while it flies
  and drops it when the report is made.
- **A leg says what a bot did, not why.** `BotLeg` is a kind, a span of ticks, two places and a cargo. `FieldTrip.Decide`
  runs the bot's program through `RuleRunner` and keeps nothing of which action won or which rocks a pick weighed.
- **`MissionLog` lists every leg of a trip** in order, for this issue, and no screen shows it.
- **The roster is on the snapshot** (`WorldSnapshot.Bots`): every bot's build, name, purpose, the program it keeps and
  where it is (a hangar, a mission, a factory, a refit ordered).
- **The launch screen is `LaunchHoloscreen` over `LaunchComposer`.** A bay is filled from a picker of the free bots of
  the pad's hangar, and a second picker gives the bay's bot another program **at once, for real** (`SetBotProgram`). It
  opens only for a built pad whose craft is home.
- **Central Computing's `SIMULATE` is a disabled button** (`ComputingServices`, `Installed: false`), and
  `NoServiceIsInstalled_UntilItsCommandExists` holds that it stays so until a change wires it.
- **The corridor has no run.** Its walk is the uploaded mission's and the same every trip.

## Approaches

1. **Everything is a trip worked out again, outside the world.** Chosen by the owner. The simulation lives in the
   shell's models: it asks the kernel's own `FieldRun.Of` to fly the copies on the past field, wraps the answer as a
   trip that never left, and hands it to the replay. The reasons come from the kernel on request, as a second reading of
   the same flight, made only for the trip being looked at. The launch screen is one view over two models. There is no
   command, no state and no save change, so "nothing aboard changes" is true by construction.
2. **The trip always carries its reasons.** Every run would hold its decisions, on the snapshot, for every mission of
   the campaign. Rejected: every trip pays for a record only one is ever asked for, and `FieldRun`, which the scene
   draws from and the tests compare whole, changes shape.
3. **The simulation is a thing in the world.** A command starts it and state holds it, so it could cost time or compute
   and be saved. Rejected for now: it changes the save and the demo's checkpoints for something that by the owner's rule
   changes nothing. Issue #132 may come back to it when compute is something to spend.

## Decisions

### Common ground

#### 1. The player comes first, and the kernel's terms are the verbose level

Everything here speaks in the words the game already uses with the player: a bot's name, a rock's number, kilograms,
seconds, and a rule as the Programs view prints it (`RuleText`). The shell's one switch for a developer's readings is
the log's VERBOSE level (`LogLevel`). At that level the analysis adds the kernel's terms: ticks, and the rocks a pick
weighed with their numbers (Decision 17).

*Why:* the owner's answer to the issue's first question. The text shown is the text that runs, so one body of data
serves both readers and only the wording differs.

#### 2. Only a rock field's trip is analysed or simulated

A timed site has no bots deciding anything, and the corridor's mission is uploaded and the same every trip. Neither
has lanes, a sentence or a simulation, and a story bot is never offered as a copy.

#### 3. Nothing here is saved, and nothing here is a command

A simulation, the reasons behind a trip and the lanes are worked out from the catalog and what the snapshot already
carries, and are thrown away with the world they speak of. The save stays as it is. The only command this design issues
is the existing `SetBotProgram`, when the player presses the button that gives a program to a real bot (Decision 10).

*What breaks otherwise:* a simulation that reached `SimulationEngine.Execute`, drew from `WorldState.Random` or wrote
to state would make looking at a screen change the vessel, and two machines replaying the same commands would differ by
what their players looked at.

### Step 1: the Simulation

#### 4. A simulation flies a field that a real trip found

The fields on offer are those of the trips that are home (`MissionPhase.Delivered`) from a rock field, every one of the
campaign, the latest first. A trip still away offers none: its field is seen from the arrival, but a simulation on it
would tell how the trip ends. A cancelled trip never met a field.

A field is named by its trip, since it has no name of its own: the launch time, the pad, the number of rocks, their
total, and how long the trip took as flown.

> *Added, 2026-12-30*, by `docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decision 6: a fought field is on offer too, from a trip
> that a bot came home from, a lost one included. A simulation of it is twenty fights, the field met and nineteen more swarms of the site, compared with the
> crew as flown over the same twenty, and its fighters are copied repaired. A rock field is simulated as it was.

*Why past fields:* the owner's choice of three. The bots' logs recorded that field, so the vessel can redraw it; the
first real trip stays the only way to meet a field; and the comparison with the trip as flown is on the same rocks.

*Rejected:* a new field each time (unlimited free fields, and no result can be repeated); a summary over many (#132).

#### 5. The crew is virtual copies of any bots the player has

- **Every bot on the roster whose tool is for the site's work can be picked**, wherever it is: in a hangar, away on a
  trip, on its way to or from a factory, or waiting for a refit. Its row says where it is (`AWAY · PAD 1`,
  `IN REFIT`), which is information and never a refusal.
- **A copy is the bot as it is fitted now** (`BotState.Build`). A refit that is planned or ordered is not simulated
  (my call; a later ticket).
- **A bot that cannot work a field may still be picked.** It stays aboard and the report says why, as on a real trip.
- **One bot fills one bay.** The copies are of the player's bots, not bots without limit.
- **The craft is the pad's that flew the field's trip**: its bays and its hold. The open bays are the least of the
  site's limit and the craft's bays, as at a launch (my call).

*Why the real roster and not free builds:* the owner's words, "any bots that are constructed". It answers the question
the player has, which is what the bots they own would do.

#### 6. A program picked for a copy is the copy's alone

Each bay's second picker lists the programs of the bot's purpose, built in first, with the one the real bot keeps
marked. A pick changes what the copy flies and nothing else. Only applied programs are listed; a draft still in the
editor is not (my call).

*Why:* the owner's answer. On the real launch screen a pick is a `SetBotProgram` sent at once, which the kernel refuses
for a bot that is away, so a bot out on a trip could not be tried with another program at all. And trying before
deciding is the point.

#### 7. The player sets a simulation up on the launch screen, marked as a simulation

The screen is the launch holoscreen: the glass, the craft's drawing with its bays, a picker on each bay and a second
one for the program. The player learns one screen.

What differs:

| | A launch | A simulation |
| :--- | :--- | :--- |
| Opens for | A built pad whose craft is home | Any field on offer; no pad or craft is needed |
| Mission type and site | Chosen | Fixed by the field's trip |
| The site's detail | `6 TO 16 ROCKS`, unseen | A field picker: the past trips, the latest first |
| A bay's bots | The free ones of the pad's hangar | Every bot of the purpose, with where it is |
| A program pick | Given to the real bot at once | The copy's alone |
| The trip's readout | `TYPICAL TRIP 3:56 TO 5:17` | Exact, and beside the trip as flown (Decision 8) |
| The button | `CONFIRM LAUNCH` | `RUN SIMULATION` |

**It must be impossible to take one for the other.** The owner asked for a clear mark and for the copies to read as
virtual. So, at the least: the title reads `SIMULATION`, the frame is dashed (the shell's sign for what is not real,
as the ghost trip and a locked mission type already are), every bot in a bay or a picker reads as a copy, and a line
says that nothing will be sent. The same holds for the result (Decision 9).

**How the marks look is shown to the owner as picture variants before it is built**, as the Central Computing card
was: the setup screen, a bay holding a copy, and the result playing.

*One view, two models:* `LaunchHoloscreen` draws what a composer says. The simulation has a composer of its own with
the same reading surface, so the two screens cannot drift apart, and no launch rule is bent to fit a simulation.
Whether that is an interface over two classes or one class with two sources is the builder's.

*Rejected:* a second screen built for the simulation (two screens to keep alike, and a second thing to learn); the real
launch screen with a `SIMULATE` button beside `CONFIRM LAUNCH` (it opens only for a pad whose craft is home, and a
simulation must not wait for a craft).

#### 8. The setup's readout is the trip itself

A launch shows a range because nobody has seen the field. Here the field is known and a trip costs one call, so the
screen works the crew's trip out again on every change to a bay and shows it exactly: `THIS FIELD 2:29 · AS FLOWN 3:37`,
with the kilograms landed beside those the flown trip landed, and the trip bar drawn from the real phase lengths. `RUN
SIMULATION` then plays that trip.

**"As flown" is the flown trip worked out today**, from the builds and programs it left with. It is the same number the
trip's replay shows, and it stays a fair comparison after a retune, because both sides are worked out under the same
rules.

#### 9. A simulation plays as a replay, and says what it is

`RUN SIMULATION` closes the glass, opens the console on the Missions panel and plays the trip in the replay's view,
with the same PLAY and PAUSE, speeds, scrub and CLOSE. It runs on the replay's own clock, so the vessel's time is not
sped up or held, and it plays while the game is paused.

- **The header names it:** `SIMULATION` where a replay reads `REPLAY`, and the field's trip.
- **The scene says so:** the line that reads `RECONSTRUCTED FROM BOT LOGS` on a trip reads that this was simulated and
  no craft was sent.
- **One mark stands at every size.** The feed hides that line under 640 pixels of width and drops its header when the
  view is short, so neither can be the only mark. The word `SIMULATION` also stands in the replay's row of controls,
  which is never dropped (my call).
- **The copies are marked** wherever a bot is named: the scene's readings, the lanes and the report.
- **The report compares.** Its first line sets the simulation beside the trip as flown, in time home and kilograms
  landed, where a real trip's first line compares it with the last real trip.
- **The lanes, marks and sentence of Steps 2 and 3 are drawn for it as for any replay.**

A simulated trip is a `MissionState` the shell makes and the kernel never sees: delivered, with its run and work. Its
id must be one no real mission has or will have, since views tell trips apart by id.

It holds the Missions panel's main space as a replay does (replay spec, Decision 6): featuring a feed closes it, and
CLOSE goes back to what was featured.

#### 10. From the result, the player goes back to the crew or gives a program to the real bot

- `CHANGE CREW` reopens the setup as the player left it.
- For each bay whose copy flew a program other than the one its real bot keeps, a button gives that program to the real
  bot: `GIVE BIG ROCKS FIRST TO HM-B3`. It is the existing `SetBotProgram` through `ShellActions.Execute`, the one real
  change this design makes. While the bot is away it is disabled and says so (`HM-B3 IS AWAY`), since the kernel would
  refuse it. The same buttons stand on the setup screen (my call).

#### 11. Where a simulation starts

- **`SIMULATE` on Central Computing's panel.** It opens the setup on the latest field, with the bots that flew that
  trip in their bays, each on the program it keeps now.
- **`SIMULATE` on a trip:** on its line in the log's `missions` list, beside `REPLAY`, and in its replay's row of
  controls. It opens the setup on that trip's field, filled the same way.

A bay whose bot the player no longer has opens empty. If nothing has changed since the trip, the setup's readout equals
the trip as flown, which is the player's proof that the simulation and the world agree.

**Until a trip has come home from a rock field there is nothing to simulate.** The service is then installed and its
button is disabled with the reason, in the card spec's own way (no control can be pressed to no effect). The card and
the panel read the snapshot for this, which they did not before.

#### 12. What is kept, and for how long

One simulation at a time is parked on the monitor's model, as a replay is, and the setup's choices are parked beside
it, so `CHANGE CREW` and a switch of console panel lose nothing. Both go with the world: a demo jump or a load clears
them. Nothing is listed, numbered or kept as history (my call).

### Step 2: lanes and marks

#### 13. Under a replay's scene, each bot has a lane

A lane is the bot's work at the site as spans, to the scale of the scrub bar: flying, cutting, unloading, and standing
with nothing in hand. Standing is told apart by why, because that is what the player is looking for. A span has one
kind, the first of these that fits:

- **waiting**, where its target matched no rock, loaded or not;
- **holding**, where it stood loaded for any other reason, such as full at its rock with no rule sending it home;
- **idle**, any other standing, such as after the recall.

Waiting comes before holding because it is the cause: a loaded bot whose target matches nothing stands for want of a
rock, and its cargo is what that costs.

The lanes cover the work only; the transits before and after are the craft's and are drawn as one plain span. The moment
on screen is a line across all lanes, and pressing a lane moves the replay there.

A crew is at most eight (`FieldRun.PlacesAtARock`) and two today. The console opens about 250 pixels tall, so lanes are
thin, and the view drops them before it drops the scene, as the feed already drops its strips. The look is part of the
variants shown to the owner (Decision 7).

**The lanes are read from the run's legs and the report's notes, and the report's lines stay as they are** (my call).
A lane needs no trace, so Step 2 does not wait for Step 3. A waiting span is a `NoRockMatched` note's span, so the two
agree on a wait's length. A bot that never left because nothing matched (`NeverMatched`) has no such notes, and its
lane is one waiting span for the whole work.

**A lane and the report do not agree line for line about held cargo, and this design leaves that alone.** The report's
`HELD CARGO n S` is a sum: it counts every tick a bot stood loaded until it next set off for home, across several
stands, and it counts the ticks a loaded bot waited for a match, which the report also gives as a wait. So one line may
cover several holding spans and some waiting ones, and its mark stands at the first. Making the report say one line a
stand, and a tick once, changes lines the player reads on every landed trip and the runs the tests compare, and is a
ticket of its own.

#### 14. The report's lines are marks on the lanes, and pressing one goes there

A line about a moment (a rock found gone, a rock split, a wait, cargo held) is a mark on its bot's lane at its tick, and
the line in the report is a link to it. A line about the whole trip (short, the hold full, the work limit, a bot that
never left) has no moment and no mark.

For this a report line carries the tick it is about, which `FieldTrip` has and drops today. It is a reading and is not
saved.

#### 15. A replay worked out under newer rules says so

A replay is worked out with today's catalog (replay spec, Known limits). A mission keeps the tick its craft docked
(`Mission.ArrivesAtTick`), and a craft that has left cannot be called back, so that tick is the launch plus the trip's
phases as they were. The snapshot carries it for a trip that is home, and a replay whose length today differs reads
`REPLAYED UNDER NEWER RULES`.

*What this does not catch:* a change that keeps the length and alters the rest. Accepted. Catching every change means
saving the run or a hash of it, which the replay spec rejected and no reader needs yet. Debugging a trip exactly as it
was flown is not built.

*Why it is enough for a simulation:* a simulation and its flown trip are both worked out today (Decision 8).

### Step 3: the reasons

#### 16. The kernel can say why, for one trip, on request

Beside the run, the kernel gives a **trace** of the same flight: for each bot, each time what it is told to do changes,
the moment and the cause.

| Cause | What it carries |
| :--- | :--- |
| **A rule decided** | The rule, and the action in it that set what the bot does. For a target that was picked: the rock, and for each rock left, the stage that refused it or the values it was sorted by. For a target that matched nothing: the same, with no rock. |
| **A target kept** | The rock, and the moment it was picked. A bot holds its target until the rock is gone or a return drops it, so most moments are this. |
| **No rule gave a target** | Nothing reached a `target` action. |
| **The craft's recall** | Which: the hold is full, the field is cleared, or the work limit. The program is not run from the recall on. |
| **The bot cannot work the field** | What it lacks. Its program is never asked. |

- **It records what an action set, not which action was reached last.** The two differ (named rules spec, Decision 5):
  a `target` line reached while a target is held changes nothing, and one that finds no rock leaves an earlier
  `return to craft` standing.
- **It is made by the code that flies the trip**, with a recorder, and not by a second reading of the rules. A test
  holds that the run flown while tracing equals `FieldRun.Of`'s for the same launch. A trace worked out by the shell
  from the legs would be a second engine, and the day it disagreed with the first it would explain a trip that did not
  happen.
- **It is not on the snapshot and not in `FieldRun`.** It is asked for the one trip being looked at, flown or
  simulated, and thrown away.
- **It is whole numbers**, as everything in the kernel is.

Its exact shape, and whether `TargetPicker` grows an explaining reading or the recorder wraps it, are the builder's.

#### 17. The bot picked has one sentence for the moment on screen

Pressing a lane picks its bot; before any press it is the bot the camera follows. Under the lanes stands what that bot
is doing and why, in the program's printed words:

```
HM-B3 · WAITING AT ROCK 3 · TARGET: where locks < 1 refused all 4 rocks left
HM-K8 · FLYING TO ROCK 5 · TARGET: sort by distance, nearest of 7
HM-K8 · FLYING HOME · RETURN: if cargo >= 100%
HM-B3 · FLYING HOME · THE CRAFT RECALLED IT: THE HOLD IS FULL
```

The rule is named by its heading and the line is `RuleText`'s, so the sentence reads as the Programs view does. The
wording above is a sketch; the builder words each cause once, in one table.

**At the VERBOSE level** the sentence is followed by what the pick weighed: each rock left, with its distance, locks
and load, and the stage that refused it. This is the debugging reading, and it is all that this design builds for us
as developers.

## Answers to the issue's questions

1. **Who is it for first?** The player, with the kernel's terms at the verbose level (Decision 1).
2. **What does analysis show?** A lane per bot, the report's lines as marks, and one sentence for the bot picked
   (Decisions 13, 14, 17). Two trips are compared by simulating on one field (Decisions 8, 9).
3. **Does a replay name the rule?** Yes, from a trace the kernel gives on request (Decisions 16, 17).
4. **Can the player try a changed program on a past trip?** Yes, and other bots too: the Simulation (Decisions 4 to 12).
5. **What is a replay after the content changes?** Worked out under today's rules, and it says so where its length
   shows it (Decision 15).
6. **How does it carry over to the seeded field?** It is built on it. The field is a seed the mission keeps, which is
   what makes a past field something to simulate on.

## What is built, in order

Each step is a ticket, with a plan of its own in `docs/superpowers/plans/`.

1. **The Simulation** (Decisions 4 to 12). No kernel change. It turns `SIMULATE` on, which means editing
   `NoServiceIsInstalled_UntilItsCommandExists`. Its picture variants go to the owner first.
2. **Lanes and marks** (Decisions 13 to 15), for flown and simulated trips. The kernel's report lines gain their tick,
   and the snapshot the tick a trip docked.
3. **The reasons** (Decisions 16 and 17). The kernel's trace, the sentence, and the verbose reading.

Later, each a ticket and none designed here:

- The program lit line by line beside a replay.
- The rocks a pick weighed, drawn on the scene.
- A door from the Programs view that tries the program being edited, a draft included.
- A copy with a planned refit, to try a build before paying for it.
- A summary over many fields (#132).
- A row or column of their own for the cards with no lines, when a third one arrives.
- The report says held cargo one line a stand, and counts no tick as both a wait and a hold (Decision 13).

## Documents that change with the build

- `docs/design/game-design.md`: §5.12 says what a simulation is and that it lands nothing; §5.9's paragraph on Central
  Computing says its first service is real; the glossary gains *Simulation* and *Virtual copy*; a revision note.
- `docs/design/mission-monitor.md`: §9's line on replay and #115.
- The nested `CLAUDE.md` files of the code each step touches, as an invariant and a pointer to this spec.

## Non-goals

- A simulation of a story mission, a timed site, or a field no trip has found.
- A simulation that costs time, energy or compute, or that is saved.
- Bots the player does not have, or builds the player has not made.
- Saving a run as it was flown, and debugging a trip under the rules of its day.
- A change to the publisher demo's script. The demo gains a button that works and is not asked to press it.
- Any tuning. The numbers in the examples are taken from earlier specs and promise nothing.

## Anti-goals

- **A simulation mistaken for a launch, or a copy for a bot.** If a player can believe cargo is coming, or that a bot
  was sent, the feature has failed whatever else it does.
- **A simulation that changes the vessel**, the save or a replay's hash.
- **A reason the kernel did not give.** No screen works out why a bot did something by its own reading of the program.

## Done when

- **Step 1.** From Central Computing or a past field trip, the player opens a setup that cannot be mistaken for a
  launch, fills its bays from every mining bot they have, picks a program for a copy without the real bot changing, and
  reads the exact trip beside the trip as flown. `RUN SIMULATION` plays it as a replay that says it is a simulation.
  The crew a trip flew with, simulated on its own field, gives that trip's run exactly. A world saved before and after
  any number of simulations is the same save. A program can be given to the real bot from the result, and is refused
  with a reason while the bot is away.
- **Step 2.** A replay shows a lane per bot and the report's moments as marks, a press on either moves the replay, and
  a waiting span on a lane is as long as the report's line for it. A replay whose length no longer matches its docking says so.
- **Step 3.** With a bot picked, a replay names what it is doing and the rule behind it at every moment of the work,
  and at the verbose level the rocks its pick weighed. The run flown while tracing equals the run flown without.
- Every step passes the four suites' quick and Medium tests, `tools/replay-diff.sh` shows no difference where no
  behaviour changed, and the demo's thirteen checkpoints still verify without being recorded again.
