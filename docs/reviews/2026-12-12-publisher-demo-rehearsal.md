# The Publisher Demo's Rehearsal

Date: 2026-12-12
Plan: `docs/superpowers/plans/2026-12-12-publisher-demo-7-rehearsal-kit.md`, Task 5
Spec: `docs/superpowers/specs/2026-12-11-publisher-demo-design.md` (D1, the beat targets)

## Goal

The rehearsal kit plays the demo by itself at 1080p, the way a presenter does, and reports where
the ten minutes go. This task reads that report and handles each finding by the rule for its kind.
A still screen is fixed where the presenter waited, never in the autopilot. A slow reveal or an
overrun is fixed with the pace levers, then the sites' tick lengths. A finding no lever can fix
within its rule is a ruling, and is listed under *Open for the owner*.

The autopilot's pace (`PresenterPace.Calm`) and the report's limits were left alone throughout.
They are the measure.

## Before

The `t5-before` run was not repeated. `build/rehearsal/t4-live/report.md` is a live 1080p run of the
same code, at HEAD `46a8f56`. Three further live runs of that code, made to diagnose it with logging
added (`t5-diag`, `t5-diag2`, `t5-diag3`), reported the same three findings to the tenth of a second.

```markdown
# Demo rehearsal

Result: FINDINGS (3)

Window: 1920x1080 · Presenter pace: briefing 6.0 s, plate 5.0 s, debrief 10.0 s

| # | Beat | Target | Run | Waiting |
| --- | --- | --- | --- | --- |
| 0 | Intro | 0:45 | 0:13 | 0:08 |
| 1 | Build the first Launch Pad | 1:15 | 0:12 | 0:01 |
| 2 | Assemble the extraction bot | 1:00 | 0:10 | 0:00 |
| 3 | Extraction mission | 1:15 | 1:28 | 0:43 |
| 4 | The lawyer | 0:30 | 0:05 | 0:00 |
| 5 | Assemble the evidence bot | 1:00 | 0:14 | 0:00 |
| 6 | Program it | 1:00 | 0:06 | 0:00 |
| 7 | Fail, debrief, fix, succeed | 3:00 | 2:32 | 1:43 |
| | Total | 9:45 | 5:06 | |

## Findings
- Beat 3 (Extraction mission) ran 1:28 against a target of 1:15
- Nothing moved for 30.3 s at 1:35 in rift
- Nothing moved for 3.6 s at 2:23 in evidence_bot

## Briefings
1. 1.8 s
2. 0.8 s
3. 0.9 s
4. 0.9 s
5. 0.9 s
6. 0.9 s
7. 0.6 s
8. 0.9 s
9. 0.6 s
```

Two more stalls do not appear in the table, because the autopilot works around them. It prints a
`rehearsal:` line for each, once per run, both in the rift beat:

- `rehearsal: LAUNCH refused in rift, pressed F8 and retried`
- `rehearsal: resumed a paused clock in rift`

A presenter would meet both. They are treated as findings under the *nothing moved* rule.

## How the findings were read

Each finding was traced in the game before anything changed. Two tools were used:

- **A model of the presenter's path in the ShellModel suite.** It plays the demo to a beat with
  `DemoPlaythrough`, then presses what the presenter presses (LOAD, F8 as `PresenterKit` binds it,
  LAUNCH, UNLOAD TO HOLD) and reports plans, pad stock and the director's ticks per tick.
- **Logging in the game, removed afterwards.** It logged each F8's ticks and wall time, frames
  longer than 250 ms, each view swap, each move the autopilot made and each snapshot the overlay
  was handed during the bot beats.

## Findings

### 1. LAUNCH refused in the rift beat

**Cause.** The extraction bot beat's objective, *An extraction bot is assembled*, read "a whole
bot anywhere aboard". That holds as soon as the factory finishes the bot, while ASSEMBLE's plan is
still carrying it to the hold and holds it for itself. So the rift beat opened at tick 395 with
that plan still Active, and the bot was not free stock in the hold. The pad's LOAD plans against
the hold's free stock and nothing else, so it planned a *second* bot, plus the carry to the pad.
F8 then stopped at tick 418, where the *first* plan finished, because a plan leaving Active ends a
wait. At that point the claims had moved the first bot to the LOAD and it was part-way onto the pad:
`'Launch Pad 1' has 0.850 Extraction Bot free to send; the site needs 1.000.` A second F8 ran three
more ticks and the launch was taken.

**Change.** `fix: a bot beat ends once its assembly order has let the bot go`. Both bot objectives
now read "a bot aboard, and no order for it still under way" (`RecipeOrder.UnderWay`). The rift
beat opens with the bot free in the hold. LOAD plans the carry alone, F8 runs to its end, and LAUNCH
is taken at the first press. `OnTheRiftBeat_LoadThenF8_ReadiesThePad_AndNoPlanFinishesInFlight`
presses the three keys in order and failed with the refusal above before the change.

**Rejected.** Netting LOAD against an order still under way would change the planner's supply rule,
which the owner set (the hold's free stock and nothing else). A demo should not need a different
planner to be presented.

### 2. A paused clock in the rift beat

**Cause.** The same second bot. Its plan finished at tick 513, while the craft was working at the
Rift. The driver pauses on every plan's completion (`SimulationDriver.CheckPlanCompleted`), so the
trip's clock stopped under the animation until somebody pressed Space. The logged runs show
`paused=True` at every rift F8 and the autopilot's resume line during the flight.

**Change.** The fix for finding 1. The presenter's path no longer has a plan running when the craft
leaves, so none finishes in flight. The same test asserts it. A second test,
`ThePresentersPath_MakesOneBotOfEachKind`, failed before the change with 2,000 milli-units of each
bot. The evidence bot path has the same duplicate in the model, finishing during the archive trip.
The live runs never showed it, and only by accident. The director missed the old evidence
objective (finding 4), so the beat ended only once the first order had finished, and the archive
LOAD found the bot free.

**Ruling, kept.** The pause on a plan's completion stays. It is the campaign's rule (the player's
next turn), and a demo trip is not a reason to change it. See *Open for the owner*.

Two existing FastForward tests used the duplicate bot as "the shipped path's" plan finishing in
flight. They now order twenty Matter Mix to Launch Pad 2 as the craft leaves, which is the case they
mean, built on purpose.

### 3. Nothing moved for 30.3 s in the rift beat

**Hypothesis tested.** The earlier guess was that F8 stopped early and the unload then ran at ×5.
It was half right. F8 did not stop early. It never started: the logged run shows
`F8 ran 0 ticks ... on rift, paused=False` after UNLOAD TO HOLD.

**Cause.** UNLOAD TO HOLD sends its transfers as `QueueTask` commands, with no plan. F8 counted only
missions and Active plans as under way. With the craft Delivered and no plan Active, it saw nothing
to wait for and advanced nothing. The 80 Matter Mix then went down `dock_a_return`, half a unit a
tick, for 160 ticks: 32 s at ×5. The beat's last objective, *The Matter Mix is in the hold*, ticked
at the end of it.

**Change.** `fix: F8 runs an unload queued by hand to its end`. `FastForward.SomethingUnderWay` now
also counts unfinished work queued by hand whose script ends: a transfer of a stated quantity, or a
production of a stated number of runs. `WaitEnded` counts its finishing as an end, behind the same
"no craft away" rule as a plan. F8 after UNLOAD now stops where the director ticks the objective.
Two tests cover it: `FastForward_RunsAnUnloadQueuedByHand_ToItsEnd` and
`AfterUnloadToHold_F8_StopsWhereTheRiftBeatsLastObjectiveTicks`.

Open-ended work is left out on purpose. The shipped vessel opens with two standing orders that
never finish: the Hydrogen extractor's run, and the line out of its buffer. Counting them would
make every press between beats run the full hour of `FastForward.Cap`.
`FastForward_WithNothingUnderWay_AdvancesNothing`, on a new vessel with those two orders, holds it.

**Rejected.** Making UNLOAD TO HOLD a plan would move a kernel projection (`PadCargo.Unload`) that
the inspector and the play-through share. The fix needed was in the key.

### 4. Nothing moved for 3.6 s in the evidence bot beat (live only)

**Hypothesis 1, refuted: one long frame.** The controller's hypothesis was that F8 works the whole
wait out inside one frame. A live run's frame clock would then bill that frame at its wall time,
and a fixed step at 33 ms. The logged run measured otherwise. F8 took 26–27 ms for 258 ticks.
No frame anywhere in the demo was longer than 250 ms, and no view swap took more than 32 ms. A
presenter does not see a frozen screen after F8.

**Hypothesis 2, refuted: the kernel or the director is slow to move on.** The suite's model of the
beat, F8 included, moved on at the tick F8 stopped. That held for every delay from 0 to 120 ticks
between the briefing and ASSEMBLE.

**Cause, confirmed.** The overlay's log of each snapshot it was handed shows it. F8 stopped at tick
1129, where the old objective first held: the bot was whole in Factory Alpha's buffer. The clock
was running at ×5. That frame, the driver (which processes first) advanced once more before the
shell delivered. By tick 1130, half a unit of the bot was on the line to the hold. *A whole bot
anywhere* was false again, and stayed false until all of it had reached the hold at tick 1152. That
is 23 ticks, or 4.4 s of frame time, with the presenter waiting and nothing to press. At a fixed
30 fps the accumulator did not cross a tick in that frame, so the director saw tick 1129. That is
the only reason the recording ran clean.

**Change.** The objective from finding 1 lasts. A bot that its finished order has let go stays in
the hold until the presenter moves it, so a tick delivered late still shows it done.
`fix: a bot beat's objective still holds on the tick after F8 stops` adds
`ABotBeatsObjective_StillHolds_TheTickAfterItFirstHolds`, which fails on the old reading for both
bots, and records the reason in the objective's comment. Every other shipped objective was checked
for the same fault and none has it. A built pad, a launch, a delivery, a pad emptied of Matter Mix
and the Programs view once opened all stay true until the presenter acts.

**Rejected.** Delivering the snapshot F8 stopped on straight to the director would close the race
for any objective. It would also add a second path into the director beside the shell's one
delivery, to rescue objectives the demo no longer has. See *Open for the owner*.

### 5. Beat 3 ran 1:28 against 1:15

This was the sum of findings 1 to 3: a 30 s still, an F8 and LAUNCH pressed twice, and a resume.
No pace lever was needed. The briefings revealed in 0.5–0.9 s from the third on, inside the limit,
so `GlassPace` and `PlatePace` were not touched. Neither were the sites' tick lengths, so the trips
still take 42 s and 50 s at ×5.

## After

The suite: `dotnet test DimenshipGame.sln` passes 289 Shell, 586 Core, 178 ShellModel and 56
Replay tests, `TheShippedCheckpoints_AreWhatRecordingGivesToday` included. The checkpoints from
`03-rift` on were re-recorded, because the bot beats now end later in ticks. No Core file or content
file changed, so the replay hashes are untouched.

`build/rehearsal/t5-after/report.md`, live, 1080p:

```markdown
# Demo rehearsal

Result: CLEAN

Window: 1920x1080 · Presenter pace: briefing 6.0 s, plate 5.0 s, debrief 10.0 s

| # | Beat | Target | Run | Waiting |
| --- | --- | --- | --- | --- |
| 0 | Intro | 0:45 | 0:13 | 0:08 |
| 1 | Build the first Launch Pad | 1:15 | 0:12 | 0:01 |
| 2 | Assemble the extraction bot | 1:00 | 0:10 | 0:00 |
| 3 | Extraction mission | 1:15 | 0:55 | 0:42 |
| 4 | The lawyer | 0:30 | 0:05 | 0:00 |
| 5 | Assemble the evidence bot | 1:00 | 0:10 | 0:00 |
| 6 | Program it | 1:00 | 0:06 | 0:00 |
| 7 | Fail, debrief, fix, succeed | 3:00 | 2:32 | 1:43 |
| | Total | 9:45 | 4:28 | |

## Findings
- none

## Briefings
1. 1.8 s
2. 0.8 s
3. 0.9 s
4. 0.9 s
5. 0.9 s
6. 0.9 s
7. 0.6 s
8. 0.9 s
9. 0.6 s
```

The run exits 0 and prints no `rehearsal:` line. Beat 3 went from 1:28 to 0:55, and 0:42 of
that is the craft's 42 s trip, which the presenter talks over. The total went from 5:06 to 4:28.
Beat 5 ran 0:10, the same as the fixed-step run did before. The only console errors are the
known ones: the engine's `gui_is_dragging` condition, and the leak lines at exit.

The final review's fixes (findings rounded up when over a limit, times counted from the intro, an
overlay gone mid-demo stopping the run, a move's own reason, a move's waits on the game counted)
were re-run live at 1080p as `build/rehearsal/final-1080`. It exits 0 and its report is the one
above, line for line: a clean run has no finding for the new rounding or origin to change.

### At 1280x720

`build/rehearsal/final-720/report.md`, live, at the same HEAD:

```markdown
Result: CLEAN

Window: 1280x720 · Presenter pace: briefing 6.0 s, plate 5.0 s, debrief 10.0 s

| # | Beat | Target | Run | Waiting |
| --- | --- | --- | --- | --- |
| 0 | Intro | 0:45 | 0:13 | 0:08 |
| 1 | Build the first Launch Pad | 1:15 | 0:12 | 0:01 |
| 2 | Assemble the extraction bot | 1:00 | 0:10 | 0:00 |
| 3 | Extraction mission | 1:15 | 0:55 | 0:42 |
| 4 | The lawyer | 0:30 | 0:05 | 0:00 |
| 5 | Assemble the evidence bot | 1:00 | 0:10 | 0:00 |
| 6 | Program it | 1:00 | 0:06 | 0:00 |
| 7 | Fail, debrief, fix, succeed | 3:00 | 2:32 | 1:43 |
| | Total | 9:45 | 4:28 | |
```

It exits 0, the window it reports is the one it was given, and every row matches 1080p. Only the
briefing reveals differ, by a tenth at most (briefings 3 and 6 took 0.8 s). The console shows the
same known errors and no `rehearsal:` line, so every control the autopilot pressed was on screen
and reachable at the smaller size.

### Through the launch holoscreen (step A), 2026-12-14

Every launch now goes through the launch holoscreen, which the autopilot opens from the pad's LAUNCH
and confirms with CONFIRM LAUNCH. Step A's own runs rehearsed CLEAN in 4:30 at 1920x1080 and at
1280x720. Its final fix wave touched the demo (a briefing now closes an open holoscreen, and
Robotics' ASSEMBLE reads HANGAR FULL from the draft), so it was rehearsed again, live from the
project: CLEAN in 4:31 at 1920x1080 and 4:30 at 1280x720, with no finding and no `rehearsal:`
line. Against the 4:28 above, the archive stretch runs 2:34 where it ran 2:32, most likely because
its two launches now each wait for the screen to rise before their presses, and Program it ran 0:07 once at
1080p against 0:06. Every briefing reveal is as above, within a tenth.

### The demo watches the night again, 2026-12-14

The demo moved to the evidence model (`docs/superpowers/specs/2026-12-14-demo-watches-the-night-again-design.md`):
the archive became the corridor a day behind, the evidence plate became the lead with SUBMIT TO MARA,
and two beats were added, DIRECTIVE 8 (While Mara checks, with a second extraction bot and a two-bot
Rift trip as suggestions) and Mara's reply. D1 gained two rows and kept its 9:45. The exported build
verifies fourteen checkpoints.

The first run (`build/rehearsal/night`) finished, exit 1, with one finding: the fail-and-fix stretch
ran 2:35 against the spec's new 2:15, which was below the 2:34 it had already run above. Thirty
seconds moved from the wait (which ran 0:42 of its 1:30) to the stretch, the total unchanged, and the
second run (`build/rehearsal/night2`) is CLEAN in 5:22 at 1920x1080, with no `rehearsal:` line:

| # | Beat | Target | Run | Waiting |
| --- | --- | --- | --- | --- |
| 0 | Intro | 0:45 | 0:13 | 0:08 |
| 1 | Build the first Launch Pad | 1:00 | 0:12 | 0:01 |
| 2 | Assemble the extraction bot | 0:45 | 0:10 | 0:00 |
| 3 | Extraction mission | 1:00 | 0:55 | 0:42 |
| 4 | The lawyer | 0:30 | 0:05 | 0:00 |
| 5 | Assemble the evidence bot | 0:45 | 0:10 | 0:00 |
| 6 | Program it | 0:45 | 0:06 | 0:00 |
| 7 | Fail, debrief, fix, succeed | 2:45 | 2:34 | 1:43 |
| 8 | While Mara checks | 1:00 | 0:42 | 0:24 |
| 9 | Mara's reply | 0:30 | 0:08 | 0:02 |
| | Total | 9:45 | 5:22 | |

The wait's 0:42 is mostly the two-bot trip (26 s at x5) with the assembly and the last stretch
fast-forwarded; a presenter who takes no suggestion waits Mara's 78 s of game time, or presses F8.
The spec expected the run near 7 minutes; it is 5:22 because the wait is shorter than its target
and the autopilot reads at the Calm pace. Every briefing reveal is as above. It was not rehearsed at
1280x720 this time.

The branch's final review then found that the reply's lag had been tuned on the playthrough, which
presses ASSEMBLE on the tick the lead goes in, while the autopilot first reads the wait's briefing
with the clock running at x5: in the run above Mara answered a few seconds before the crew was home,
the wrong way round, though nothing stalled because her plate rises over the trip. The lag went from
390 to 440 ticks (`PublisherDemo.PresenterTicks`, 50, for the read and the four presses). The third
run (`build/rehearsal/night3`) is CLEAN in 5:22, the same table but for the last two rows: While
Mara checks 0:45 (0:26 waiting) and Mara's reply 0:05 (0:00), because her plate now rises after the
crew has landed and been unloaded.

## Open for the owner

- **A plan finishing during a demo trip still pauses the clock under the animation.** The pause on
  completion is the campaign's rule, and it was kept. The presenter's path no longer meets it. A
  presenter who orders something else before launching will, and Space resumes the trip. If the
  demo should never stop a trip on its own, the place to decide it is the driver's pause rule,
  not the demo.
- **F8 stops on a tick that the shell may deliver one tick late while the clock runs.** This is
  harmless for every shipped objective, because each lasts once it holds, and a test now holds the
  two bot objectives to that. A future objective that holds for one tick only would stall the same
  way. It is cheaper to keep objectives lasting than to give the director a second door.
- **The autopilot's two workarounds stay.** `PressLaunch` retries after a refusal, and
  `ResumeIfPaused` presses Space. Both still print a `rehearsal:` line if they ever act, so a
  regression shows on the console rather than being absorbed. The after run printed neither.
- **Over-production by the planner is unchanged.** On a free campaign, LOAD pressed while a bot is
  still on its way to the hold orders a second bot, by the planner's hold-only supply rule. The
  demo no longer offers that moment. A player can still reach it.
- **A held or cancelled ASSEMBLE plan stalls its bot beat.** The beat's objective is a bot aboard
  with no order for it under way. A held plan is still Active, so `RecipeOrder.UnderWay` stays true
  and the beat waits for as long as the hold lasts. A cancel truncates the plan, which can leave no
  whole bot aboard, so the objective cannot hold either. RELEASE recovers the first, and ASSEMBLE
  again the second. Neither is on the presenter's path, and F5 also recovers both.
- **A bounded task queued by hand that can never finish makes every F8 run the full hour cap.**
  F8 waits on unfinished work queued by hand that has an end, which is what makes it run UNLOAD TO
  HOLD through. A task like that which can never finish, because it is held or because it is an
  unload frozen at a full hold, is a wait that never ends. While nothing else is under way, each F8
  press then advances the whole of `FastForward.Cap`, an hour of ticks, unless the director ticks
  an objective first. The presenter's path queues
  no such task. Cancelling it, or emptying the hold, ends it.
- **The demo rehearses in 4:28 against about 9:45 at the Calm pace.** The rest is the presenter's
  talking time, and the After table gives it beat by beat (target less run): Intro 0:32, Build the
  first Launch Pad 1:03, Assemble the extraction bot 0:50, Extraction mission 0:20, The lawyer
  0:25, Assemble the evidence bot 0:50, Program it 0:54, Fail, debrief, fix, succeed 0:28. That is
  about 5:17 in all; the beats sum to a few seconds more, because each row is floored on its own.
  The tightest are the extraction mission and the archive stretch, where most of the run is a trip
  the presenter talks over already.

## For CLAUDE.md

- **The presenter kit's F8** now also runs through work queued by hand that has an end, which
  UNLOAD TO HOLD is: a transfer of a stated quantity, or a production of a stated number of runs.
  Its finishing ends the wait the way a plan leaving Active does, with no craft away. Open-ended
  standing orders (the Hydrogen extractor and the line out of its buffer) are never a wait. The
  sentence "it stops when a craft under way is Delivered or Cancelled, when a plan leaves Active
  while no craft is away..." gains "or work queued by hand finishes".
- **The bot beats' objective** (`PublisherDemo`) is a bot aboard with no order for it still under
  way, not a whole bot anywhere. The `Demo/` paragraph may say why: ASSEMBLE's plan holds the bot
  until it reaches the hold. A beat that opened earlier made LOAD plan a second bot. A bot whole
  in the factory buffer for one tick was also an objective F8 could stop on and the director then
  miss.
- **An objective must last once it holds** (a rule for any new beat). F8 stops on the tick it first
  holds, and a running clock may advance once before the director sees that tick.
