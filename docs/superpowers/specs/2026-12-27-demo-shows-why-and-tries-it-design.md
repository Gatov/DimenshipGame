# The demo asks the trip why, and tries the answer before it flies: Design

Date: 2026-12-27

Status: Approved by the owner, 2026-12-27. Built the same day by `docs/superpowers/plans/2026-12-27-demo-shows-why-and-tries-it.md`, whose *As built* says what differs. The owner kept the rows of Decision 7 as built (row 9 at 1:30, the intro at 0:30) on 2026-12-27.

## Goal

The publisher's demo, in its ninth beat (*Teach the miners*, `tune_miners`), shows the three things built since it was
last changed: a replay that says which rule sent a bot where it went, a Simulation that flies a changed program over the
same rocks, and the Central Computing card that offers it. The presenter stops telling the audience why the trip was slow
and what the fix is worth. The game says both, and then the real trip confirms it.

The beat becomes: **why** (the replay), **change** (the program, as now), **try** (the Simulation), **fly** (the trip, as
now).

## Source material

The owner, 2026-12-27: "how we should update our presentation for PGC ?", then "Design beat 9", then "Why, try, fly" out
of the three ways under *Approaches*.

- `2026-12-24-demo-teaches-the-miners-design.md`: the beat as it stands. Its Decision 3 is the lesson, Decision 4 the
  report's comparison, Decision 6 the rehearsal's rows. This document adds to Decision 3 and changes Decision 6's row for
  beat 9; where the two disagree about beat 9's steps or its row, this one wins.
- `2026-12-27-trip-simulation-and-analysis-design.md`: the Simulation (Decisions 4 to 12), a replay's lanes and marks
  (13 to 15) and its sentence (16 and 17). Nothing in them changes here.
- `docs/publisher-demo-rehearsal-sheet.md`: the presenter's page, which this changes.

## What exists today, as read on 2026-12-27

- **The trip to ask is the first trip with two bots**, mission 3 of the demo's playthrough: 12 rocks, home in 3:37. Its
  replay's first mark reads `HM-K8 AND HM-B3 SPLIT ROCK 1: 500 AND 200 KG`: both bots flew to the nearest rock, which
  held 700 kg, and a bot carries 1,600. Just left of that mark either bot's sentence reads
  `HM-K8 · CUTTING ROCK 1 · FIND: sort by distance low first, first of 12`.
- **A trip that is home is played again from its line in the log**, which carries `REPLAY`. A replay opens playing at
  the demo's speed, on its own time. A press on a mark moves the replay there, stops it and picks that lane's bot; a
  press on a lane moves it and picks that bot, and the replay runs or stands as it did.
- **A replay shows its report only at its end.** A simulation's replay opens playing at the demo's speed too, so its
  report's first line is 34 seconds away for a trip of 2:50.
- **`SIMULATE` on that replay opens the setup on the same field, with the same bots in the same bays**, and each copy
  flies the program its bot keeps now. So once the lesson's edit is applied, the setup needs nothing set.
- **On that field the taught program reads `SIMULATED 2:50 · AS FLOWN 3:37 · LANDED 8,000 KG · AS FLOWN 8,000 KG`**
  (flown with a throwaway test on today's content). The real trip that follows meets another field and is home in 2:29.
- **A replay and a Simulation send no command and change nothing of the world.** The vessel's clock runs on under them.
- **A checklist step may be `Suggested`**: it ticks like any other and never holds the beat back. No beat uses one now.
- **Mara's reply comes `ReplyLagTicks` (860) after the lead**, set so that a presenter who follows the hints has read the
  taught trip's report before the glass rises.
- **The autopilot plays the whole demo in 6:06 against targets that sum to 10:00** (the two clean rehearsals of
  2026-12-27): the targets leave the presenter room to talk. Row 9 runs 0:57 against 1:15. Rows 0, 2 and 4 each run about
  half a minute under theirs. Row 3 runs 1:06 against 1:15, and its visit to the log happens inside the trip's own wait,
  so it costs the row nothing.

## Approaches

1. **Why, try, fly.** Replay and pick, edit, Simulation, real trip. Shows all three new things and ends on a real gain.
   About half a minute longer, with more presses to rehearse. *The owner's choice.*
2. **Why only.** Replay and pick, then edit and fly as now. Ten to fifteen seconds, one new step; the Simulation is left
   for questions.
3. **The Simulation in place of the third trip.** No longer than today, but the gain is never shown for real, which is
   what the beat was made for (2026-12-24 spec, Goal).

## Decisions

Those marked **my call** were made by the session that wrote this, for the owner to overrule.

### 1. The beat's order, and what the presenter presses

| Part | Presses | What is read |
|---|---|---|
| Why | The EVENTS card in the console, then `REPLAY` on the line of the trip that has just come home. The first diamond on a lane, then the lane just left of it. | The mark's line, `SPLIT ROCK 1: 500 AND 200 KG`, and the sentence, `… CUTTING ROCK 1 · FIND: sort by distance low first, first of 12` |
| Change | As now: Programs, Mining rocks, WHERE above SORT BY, load, 1600, APPLY | The program |
| Try | `SIMULATE` in the replay's row, then RUN SIMULATION, and a few seconds of the copies flying | On the setup, `THIS FIELD 2:50 · AS FLOWN 3:37` |
| Fly | As now: Base Graph, Launch Pad 1, LAUNCH, MINING, SHALLOW RIFT, CONFIRM LAUNCH | The report: `HOME IN 2:29. LAST TRIP WITH 2 BOTS: 3:37` |

- The mark is pressed first because it stops the replay; a lane pressed while the replay runs gives a sentence that moves
  on at once.
- **The two times are read on the setup, and the simulation is not watched to its end.** Its report's first line says
  the same and comes half a minute later. The run is on screen long enough to be seen for what it is: the `SIMULATION`
  chip, the dashed edge, the bots marked `VIRTUAL`, and both copies passing the rock they split before. The autopilot
  rests on it as long as it rests on any reading.
- VERBOSE stays off. The rocks a pick weighed are for whoever asks.
- The real launch takes the Missions space from the simulation's replay, as a launch already takes it from any replay.

### 2. Two steps join the checklist, and neither holds the beat back (my call)

`tune_miners` has six steps, in this order:

| Step | Kind | Ticks when | Hint |
|---|---|---|---|
| See why the last trip was slow | Suggested, new | A bot has been picked, by a press on a mark, a lane or a name, on the replay of a real trip two or more bots flew to a rock field | `On EVENTS, press REPLAY on the trip's line. Then press a mark on a bot's lane, or the lane.` |
| Every miner keeps a program of yours | As now | | |
| It leaves rocks too small to fill a bot | As now | | |
| Try it on the same rocks | Suggested, new | A Simulation has been run in which every copy flies a program that leaves small rocks (`PublisherDemo.LeavesSmallRocks`) | `Press SIMULATE, under the replay or on Central Computing, then RUN SIMULATION. Nothing is sent.` |
| Two miners fly it and come home | As now | | |
| Mara's reply arrives | As now | | |

- **Suggested, because a tool is offered and a lesson is required.** A presenter short of time, or a player who already
  sees the fault, goes on without them, and a replay that will not open can never leave the demo standing still. Required
  steps were considered: they teach the campaign's player more firmly, and they turn one stuck press into a lost beat.
- **A suggested step never hides the hint of the step that must be done.** Today one hint stands, under the first open
  step (`Beat.HintedObjective`). The rule becomes: a hint stands under the first open step that is not suggested, and
  under each open suggested step that stands before it. So at the start the replay's hint and the program's both show,
  and after the edit the Simulation's and the launch's. A suggested step left open behind a ticked step has no hint.
- **Try's hint names Central Computing too**, whose SIMULATE opens the setup on the latest field, so the hint is true
  with no replay open.
- The first step ticks on a pick in the replay of a flown trip only; a pick on a simulation's lanes is no answer to why
  the real trip was slow. The steps tick on any such replay and any such Simulation, not on mission 3 alone: the
  campaign's player may ask a later trip.

### 3. The two facts are the shell's, kept for the world

Whether a bot was picked on a replay and whether a Simulation was run are not in the world: neither sends a command. They
reach the director as the fitted camera does, read by the caller and handed over with the snapshot (`DemoState`).

- **Each is remembered once true, for as long as its world is open**, so the step lasts once it holds, which the
  director requires of every step. A jump (F5, F6, F7) opens another world and forgets both.
- They are in no save and no checkpoint. A checkpoint is recorded as a beat is entered, when neither is yet true.
- The Simulation's fact is whether the trip that was run flew such programs, asked of the trip (`SimulatedTrip.Crew`),
  never of what the bots keep at the time the director looks.

### 4. The briefing stops giving the answer away (my call on the words)

Today's body names the fault before the replay can. The new body, for the owner to edit:

> Two miners should have been quicker than that. Play the trip again and ask a bot why it flew where it did. A bot carries
> 1,600 kg: teach them to leave any rock that holds less, and try it on the same rocks before you send them.

The briefing's HINT is every step's hint in the checklist's order, as it is now.

### 5. Beat 3 keeps its visit to the log

Dropping the visit (2026-12-24 spec, Decision 6) was proposed to the owner as what would pay for beat 9's new time. It
pays nothing: the visit is made while the first trip flies, inside a wait the beat has anyway. So beat 3 is unchanged,
the owner's request of 2026-12-24 stands, and beat 9 opens the log a second time, now to press `REPLAY`: the log seen in
beat 3 turns out to be the way into every past trip.

### 6. Mara answers later, by as much as the beat grew

The vessel's clock runs under a replay and a Simulation, so the new presses spend her wait. `PresenterTicks` and
`ReplyLagTicks` grow by the game time the two new parts take at the demo's speed, counted from the autopilot's run and
rounded as the constant's comment says. The rule it keeps is the one it has: the taught trip's report is read before the
glass rises. Nearly all of the wait is fast-forwarded, as now.

### 7. The playthrough, the checkpoints and the rehearsal

- **`DemoPlaythrough` plays both new parts through their models** (`MissionMonitorModel.Open` and `PickLane`; the
  `SimulationComposer` over the trip's field, and its trip), so a step a model refuses fails the run. One test holds the
  demo's own words, `SIMULATED 2:50 · AS FLOWN 3:37`, beside the two that hold 3:37 and 2:29; a content change moves all
  three by hand.
- **The checkpoints are recorded again and stay thirteen.** Only those entered after the longer wait should differ.
- **The autopilot plays the new presses with real clicks.** `REPLAY` is a link inside the log's text: if the autopilot
  cannot find where a link stands, the log gains a way to say so, and never a way to open the replay without the click.
  The simulation's setup is the node `SimulationSetup` and is not a launch screen to the autopilot, by the Simulation
  spec's own rule.
- **The rows.** Row 9's target grows to hold what the autopilot's run measures with the room for talk it has now (18
  seconds), and the same seconds come off the rows that run furthest under their targets: 0, 2 and 4. The total stays
  10:00 and the limit stays under ten minutes. The builder proposes the rows from two rehearsals and the owner confirms
  them.
- **If the beat is too long when played by hand**, give up in this order: the simulation is not watched at all (RUN
  SIMULATION, then straight to LAUNCH); then the mark is left out and only a lane is pressed.

### 8. The presenter's page

`docs/publisher-demo-rehearsal-sheet.md` changes with the build, in one commit with it:

- Row 9 gains the presses of Decision 1.
- The note on beats never played by hand names beat 9 too.
- *What to say*, beat 9, a draft for the owner's own words:
  - Before the replay, in the log: "Two bots, and it still took three and a half minutes. I do not have to guess why.
    Every trip in this log can be played again, and each bot says which rule sent it."
  - On the mark and the sentence: "Both went for the nearest rock. It held 700 kilos, for two bots that carry 1,600 each."
  - On the edit, as now: "So I tell them: leave anything under 1,600 kilos."
  - On the setup: "Before I spend a trip on it, the ship's computer flies it for me: the same rocks, the same two bots,
    only the program changed. Two fifty, against three thirty-seven."
  - On the report: "A new field, so not the same number, but the same gain. That is my doing, and it stays done for every
    trip after this one."
- A line for the card, since it is on screen in every beat: "That is the ship's computer. It runs the simulations.
  Research is not installed yet."
- *If you are asked what does not run yet* gains: Research is a card with nothing behind it.

## Non-goals

- Anything new in the replay, the lanes, the sentence or the Simulation. The demo uses them as built.
- A `REPLAY` button anywhere but the log. The log's link is the way in.
- The campaign's next lesson, `share_field`, which is unchanged.
- The fallback video, recorded again after the owner has played the beat.
- Slides. The repository holds no deck.

## Anti-goals

- **A step that can leave the demo standing still.** Neither new step may be required, and neither may tick on something
  true for one frame.
- **A number the presenter says that the screen does not show.** 2:50, 3:37 and 2:29 are held by tests against the
  demo's own trips.
- **An autopilot that opens the replay or the Simulation by code.** A rehearsal that skips the press proves nothing about
  the press.

## Before this is shown

- **One of three rehearsal runs on 2026-12-27 stopped in this beat's launch step** (`could not see the launch screen
  settle`), cause not found. This design puts new presses just before that step. The stop is run down in its own piece of
  work, which this build does not wait for and does not do.
- **This build never hides that stop.** Every rehearsal of the final build is counted and reported, none is run again to
  get a clean one, and a stop in the launch step is reported with its log beside the result.
- Beats 2, 6 and 8 have not been played by hand since their presses changed; beat 9 joins them.

## Left to the builder

- How the two facts reach the director: more parameters beside `cameraFitted`, or one small record of the shell's facts.
- Where the facts are remembered, so long as it is one place for the world's lifetime and both the overlay and the
  rehearsal read the same one.
- Whether the checklist needs room for six lines and two hints at 1920x1080 and at the smallest window the demo supports.
- The exact tick the autopilot presses on a lane, read from the lanes and never a number in the script.

## Done when

- The playthrough plays the replay, the pick and the Simulation, and its Simulation of the taught program on the first
  two-bot trip's field reads shorter than the trip as flown, in the words above.
- With neither new step done, the beat still ends when the taught crew is home and Mara has replied.
- Each new step ticks on its press and stays ticked when the replay is closed, and both are forgotten by a jump.
- The exported build verifies thirteen checkpoints. At least three rehearsals of the final build are made and all are
  reported; none stops or has a finding in a step this design adds or changes, and each that finishes is under ten
  minutes with every row inside its target. The lanes and the sentence are on screen at 1920x1080 in the presenter's
  layout.
- The presenter's page tells the beat as built, and the owner has played beat 9 by hand.
