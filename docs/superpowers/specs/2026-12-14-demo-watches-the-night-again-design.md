# The demo watches the night again — Design

Date: 2026-12-14

Status: Draft, for the project owner's approval.

## Goal

Move the publisher demo, which is Campaign's first ten minutes, from the archive story to the
evidence model of `2026-12-14-evidence-witnesses-and-hearings-design.md`. The evidence bot no longer
pulls a record from an archive: it watches the murder night again in a stratum a day behind home and
records the corridor outside Varn's lab. The recording names a witness, the player submits that lead
to Mara, and while she checks it at home the player builds up the base for a next request nobody
can see yet. The demo ends on her reply.

The why is the owner's: the story dropped the write-once archive, so the demo told a story the game
no longer has, and the new loop (submit a lead, wait, reply) is the investigation's core and should
be what a publisher sees.

## Source material

- `docs/superpowers/specs/2026-12-14-evidence-witnesses-and-hearings-design.md`, as amended the same
  day with the owner's answers (Decisions 3, 6, 8 and 9).
- The owner's decisions in the conversation of 2026-12-14:
  1. **No choice at the lead.** The player never guesses and never sends a guess to the lawyer: a
     lead is submitted only once the mission has made it certain, because the lawyer's goodwill is
     the last thing the player wants to spend. In the demo the certainty is the program fix: the
     first trip is spotted and records nothing, the fixed one records the corridor.
  2. **The wait is a directive**: collect more resources and build more bots for future missions.
  3. **The wait is a push toward planning.** Mara's next request is unknown, so the player develops
     the base for when the need arises. The price of not being ready is small at the start: a few
     minutes of home time while bots and resources are got ready, which slips the next lead's trust a
     little.
  4. Sampling several strata is for much later. The demo's crime is fresh and one stratum a day
     behind is trustworthy.
- `docs/superpowers/specs/2026-12-11-publisher-demo-design.md` (the arc, D1's times, D2's same world
  for every program, D5's director), and the launch holoscreen spec's step C (the story lock).

## Decisions

### 1. Approach: rework the archive beats in place

The beats, the program puzzle and the story lock stay; what they are about changes. Rejected: a
lagging stratum added beside the archive, because the story dropped the archive and a second site
would contradict it, and the demo would carry two evidence missions for one beat.

### 2. The beats

| # | Id | Kind | Was | Now |
|---|---|---|---|---|
| 0–3 | intro … rift | as today | | unchanged |
| – | lawyer | plate | | unchanged; it still records `lawyer_request` |
| 4 | evidence_bot | directive | assemble a bot for the archive | assemble a bot that can watch unseen |
| 5 | program | directive | Archive Retrieval | **Corridor Watch** (Decision 4) |
| 6 | **watch** (was `archive`) | directive | recover the evidence | watch the night again: launch INVESTIGATION to **Native Strata · a day behind** |
| – / 7 | debrief / fix | debrief, directive | scorched sample | **spotted**; the fix is WAIT UNTIL CLEAR before RECORD |
| – | **lead** (was `evidence`) | plate | the door log | the recording; its button is **SUBMIT TO MARA** (Decision 5) |
| 8 | **prepare** (new) | directive | | **While Mara checks** (Decision 6) |
| – | **reply** (new) | plate | | Mara's reply; the demo ends (Decision 7) |

Beat ids are renamed where the old one names the archive (`archive` → `watch`, `evidence` → `lead`),
because checkpoint files and the presenter's jumps are named by them.

### 3. The site: a day behind home

`native_archive` becomes **`native_day_behind`**, labelled **Native Strata · a day behind**, kind
`investigation`, still yielding no item, still `unlock: lawyer_request`, `botLimit` 1, and the same
trip lengths (10 + 2 × 20 + 200 = 250 ticks, 50 s at ×5), so the demo's pacing holds. The id changes
rather than only the label, because an id that names an archive the story no longer has would mislead
every later reader; the checkpoints are re-recorded anyway. Its scene files are renamed with it.

### 4. The program: Corridor Watch

*Its blocks were later renamed to the general vocabulary by `2026-12-15-general-mission-vocabulary-design.md`, which replaces the table below for the block names, the preset and the fix; the story, the site and the outcomes are unchanged.*

The same puzzle in new words. The bot enters the corridor in the lagging stratum from where the craft
holds station, moves to a hiding place and then to the corner that sees the corridor, records, and
returns. A **security drone** sweeps the corridor (the patrol, unchanged in timing): a bot that
records while the drone is in range is **spotted** and comes home with nothing.

| Was | Now |
|---|---|
| program *Archive Retrieval* (`archive_retrieval`) | *Corridor Watch* (`corridor_watch`) |
| action *Take Sample* | *Record* |
| condition *Holding Sample* | *Holding Recording* |
| condition *Patrol In Range*, actions *Move To*, *Wait Until Clear*, *Return To Craft* | unchanged |
| outcome *Recovered* / *Scorched* / *Stalled* | *Recorded* / *Spotted* / *Stalled* |
| waypoints entrance, stacks, shelf | landing, alcove, corner (Claude's names) |

The resolver, the walk, the debrief's rule trace and its two wordings ("before any rule waited for
it" / "Nothing in the program checks for the patrol") keep their logic; only the words change. The
code's names follow the words (`CorridorWatch`, `OutcomeKind.Recorded`, `MissionActionKind.Record`,
`MissionConditionKind.HoldingRecording`, and so on), for the same reason as the site's id. The
demo's other names (`DemoSession`, `PublisherDemo`) stay, as CLAUDE.md already records.

### 5. The lead plate, and SUBMIT TO MARA

The plate that was the evidence fragment shows the recording: a new line drawing,
`demo/corridor.svg`, the corridor at night with the cleaner walking it alone. Its sentence
(Claude's draft, from the story's proposed beat 8, the owner's to rewrite):

> *In a stratum a day behind home, my bot watched that night again: the cleaner in the clip walked
> the corridor at 02:14, alone. Mara can ask her what she saw.*

The plate's close button reads **SUBMIT TO MARA** instead of CONTINUE. There is no choice and no
list of names (the owner's decision 1): the button confirms what the mission made certain.
`Beat` gains an optional close label for it, which `StoryPlate` shows; every other plate keeps
CONTINUE.

### 6. While Mara checks

A directive, numbered 8. Body (Claude's draft):

> *Mara is putting the lead to the cleaner, at home. When she answers she will need something new,
> and nothing says what yet. Build up while you wait: mine, and assemble bots.*

Objectives:

- *A second extraction bot is assembled* — **suggested**
- *Two bots sent to the Shallow Rift* — **suggested** (a launch made after the lead was submitted, so the first beat's one-bot trip never counts)
- *The craft is home* — **suggested**
- *Mara's reply arrives* — **required**

**A suggested objective ticks off like any other but does not hold the beat back.** `Objective`
gains a flag for it, and the director advances when every required objective holds. The checklist
draws a suggested objective in its own quieter way (the builder's call within the palette's
vocabulary), so a presenter reads which line the beat waits for.

**Mara replies on her own schedule:** a fixed number of ticks after SUBMIT TO MARA is pressed,
whatever the player has done. The director remembers the tick the lead was submitted
(`DirectorMemory`, so a checkpoint carries it and a jump restores it; the demo checkpoint file's
version moves). The lag is tuned so a presenter who follows the suggestions brings the two-bot trip
home a little before she answers (the autopilot is the measure), and F8 fast-forwards to it as it
does to any objective. If her reply comes while a craft is still away, the plate rises over the trip
and the trip goes on.

Hint (Claude's draft): *Robotics: ASSEMBLE an Extraction Bot. Then LAUNCH on Launch Pad 1: MINING,
the Shallow Rift, put a bot in bay 2, CONFIRM LAUNCH.*

This is where the demo shows a crew: the launch screen opens with one bot (the crew last sent), and
the player fills bay 2. The hold has enough: a second extraction bot costs 2 units of basic metals,
and at the end of today's demo the hold has 34.

**Not in the demo:** the cost of not being ready (the owner's decision 3). The demo ends on Mara's
request, so there is nothing yet to be late for. The evidence spec carries it for the campaign.

### 7. Mara's reply

A plate, the demo's last, drawn with `demo/lawyer.svg` (her drawing, reused: the reply is hers).
Sentence (Claude's draft, the owner's to rewrite):

> *Mara: "The cleaner remembers that corridor, and she was alone in it. The clip is out, and the
> Arbiter can't close at dawn. Now find me who sent the courier."*

The first half confirms the lead; the second is her next request, unknown until now, which is what
the wait was for. The demo ends on it.

### 8. The animation

The archive's scene is redrawn as **the corridor outside Varn's lab, at night, a day behind home**:
a long side-on corridor in the same wide strip (1600 × 300, the scene contract), the lab door, an
alcove and a corner where the bot can see the corridor, and the craft's station at one end. The
walker and the patrol glyphs stay (the patrol is now read as the security drone). **One new actor:
the cleaner**, a 64-unit walker glyph (`cleaner.svg`), on an authored timeline beside the patrol's:
she walks the corridor once, at the moment the fixed program records. Like the patrol, her walk is
the same for every program (publisher demo D2: the second run is the same world), so on the spotted
trip she walks past a bot that is already fleeing. `MissionTimeline` gains her events as a third,
defaulted list, so every timeline without her is the record it was.

The bot's **Record** step draws as a recording mark (the builder's call: a lit frame or a pulsing
lens toward the corridor) in place of the sample's take.

### 9. The rehearsal

- **The autopilot** plays the new beats: the renamed site and program, SUBMIT TO MARA, and the wait
  beat's suggestions: ASSEMBLE an extraction bot, LAUNCH with bay 2 filled through its picker,
  CONFIRM LAUNCH, UNLOAD TO HOLD, and then waiting (or F8, as a presenter would) for her reply.
- **D1's targets are rebalanced** to keep the spec's 9:45 total with the two new rows. Claude's
  numbers, set from the last rehearsal's actual times (4:52 in all): intro 0:45, build the pad 1:00,
  extraction bot 0:45, extraction mission 1:00, the lawyer 0:30, evidence bot 0:45, program it 0:45,
  fail/debrief/fix/succeed with the lead plate 2:15, while Mara checks 1:30, Mara's reply 0:30.
  The run is expected near 7 minutes, under the 10-minute limit. *(Built: the first rehearsal ran the
  fail/debrief/fix/succeed stretch in 2:34 and the wait in 0:42, so 30 s moved from the wait to the
  stretch, 2:45 and 1:00, the total unchanged; the run took 5:22.)*
- **The checkpoints** are re-recorded by the tool, with one more visit for `prepare` and one for
  `reply`, and `CheckpointChoice` learns the two beats.
- **The presenter's sheet** (`docs/publisher-demo-rehearsal-sheet.md`) is rewritten for the new
  beats.

### 10. Words and documents

- `docs/design/story.md` §2: beat 8's sentence becomes the lead plate's, and a beat 9 (Mara's reply) is
  added; the proposal paragraph goes.
- The evidence spec records the owner's two rules from this conversation (no lead is a guess; the
  wait is for preparing for an unknown request).
- CLAUDE.md's demo, Programs-mock and mission sections follow the renames.

## Goals

- The demo tells the evidence model's story from the lawyer's plate to her reply, with no archive
  left in it.
- The program puzzle teaches exactly what it teaches today.
- The wait shows a publisher why time matters, and shows a two-bot crew.
- The rehearsal plays it through clean, under ten minutes.

## Non-goals

- Sampling several strata, trust readings, or lag as energy (evidence spec Decisions 4 and 5).
- A wrong lead, a rejection, branches or parallel leads.
- The cost of not being ready when the next request comes.
- A Case Board, or a lead the player assembles by hand.
- A real program runtime: Corridor Watch is still the mock's stand-in resolver.

## Anti-goals

- **A guess.** Nothing in the demo asks the player to pick a name or send an uncertain lead.
- **Dead air.** The wait must never be a still screen the presenter talks over; the rehearsal's
  3-second still-screen rule holds through it.
- **A wait that blocks on the player.** Mara's reply never waits for the suggestions to be done; a
  directive that did would make the wait a checklist and lose the point that her timing is her own.

## Constraints

- Every rule that holds today holds: an objective lasts once it holds; the kernel is changed only
  through commands; the debrief judges a trip by the program it launched with; the scene contract
  (canvas equals viewBox, the traceable SVG subset, every place a timeline names is placed).
- The checkpoints are recorded by playing the demo through, never hand-edited.
- The story lock is untouched: Investigation stays closed until the lawyer's plate is acknowledged.

## Left to the builder

- The drawings (the corridor scene and its sidecar, `corridor.svg`, `cleaner.svg`), within the
  traceable subset and the scene contract.
- How a suggested objective looks, and the Record mark.
- The lag in ticks, tuned by rehearsal as above.
- The plan's order of work.
