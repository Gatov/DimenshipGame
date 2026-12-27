# The demo teaches the miners, and says what the picture is: Design

Date: 2026-12-24

Status: Asked for by the owner in chat and built, 2026-12-24. The owner's look at the result is due. Beat 9's steps and
its row of the rehearsal are now `2026-12-27-demo-shows-why-and-tries-it-design.md`'s, which wins where the two disagree.

## Goal

The publisher's demo shows a program being improved and the improvement paying off on the next trip. The first program, the
launch pad's, asks before it acts. And the demo says why a mission is a drawing and not a video.

## Source material

The owner's words, 2026-12-24:

- "We need to include into the rehearsal the moment when we update mining bots program and now they work more efficiently."
- "Also, in Pad, the program should have If, to check that the pad has something to unload, otherwise the program is too simple
  and in theory should result in a warning."
- "While mining bots are out, we could add switching to event log and back to mission."
- "Also, mission animation should is what we call 'reconstruction from logs', so, maybe we should somewhere mention it. This
  will explain not high-quality video stream but rather simplistic animation."

Related: `2026-12-20-first-program-lesson-design.md` (the pad's lesson, which Decision 1 changes),
`2026-12-23-seeded-rock-field-design.md` (the field), `2026-12-14-demo-watches-the-night-again-design.md` (the wait for Mara).

## Decisions

### 1. The pad asks whether it carries cargo

The lesson's program is `if this carries cargo` / `unload this`.

- **A launch pad can ask `this carries cargo`,** the question a bot already asks. It is true while something in the pad's own
  hold is free to unload, which is what the UNLOAD button moves.
- `if storage has Matter Mix` was proposed first and is wrong: `storage` is Resource Storage for every facility, so a pad asking
  it would hold its cargo for as long as Resource Storage had none.
- No save changes: the word is already in the format, and only which programs may use it is wider.
- The lesson's second step ticks on an `unload this` inside the *then* of an `if this carries cargo`, at any depth. Other
  questions may stand around it.

### 2. No warning for an unload that asks nothing

A pad's `unload this` with no `if` around it applies and runs as before, and the editor says nothing of it. A warning was
approved first and then dropped by the owner (2026-12-24: "no need to add warning to the lesson"): the lesson's own step asks for
the `if`, and an unload with nothing to do harms nothing.

### 3. The miners' lesson, DIRECTIVE 8, while Mara checks

A new directive, `tune_miners`, after `prepare`'s two-bot trip. The player adds `WHERE load >= 1600 kg` to the Extraction Bot's
target and sends the same two bots again.

| | Nearest Rock | with the where |
|---|---|---|
| Two bots, the middle of 200 fields | 188 s | 155 s, faster on 86% of them |
| The launch screen's typical trip | 2:43 to 4:08 | 2:19 to 3:02 |
| The demo's own two trips, whose fields never change | 3:37 | 2:29 |

- The lesson is its own step after a trip with the same crew. One edit before the only two-bot trip is shorter by a trip, but
  then the gain could be the second bot's.
- `load` and not `locks`, because a rock too small to fill a bot is a loss anyone can see. Sharing the field stays the campaign's
  next lesson (DIRECTIVE 9 now): with small rocks skipped, two miners still split a rock on 77% of fields.
- The step ticks on a target with a `where` on load that refuses every rock under a bot's 1,600 kg and lets larger ones through.
- `prepare`'s three lines are required now, and Mara's reply is waited for in `tune_miners`, whose own trip is required too. A
  reply that arrives mid-trip ticks its line and the glass stays down until the craft is home.

### 4. The trip's report compares

A landed trip's report starts `HOME IN 2:29. LAST TRIP WITH 2 BOTS: 3:37`: its length beside that of the latest earlier trip to
the same site with as many bots. It says nothing when there is no such trip. It gives both numbers and no verdict, because two
trips meet two fields.

### 5. The mission monitor says what it is

- The feed and the replay carry a small permanent line: `RECONSTRUCTED FROM BOT LOGS`.
- The first mining briefing (`rift`) gains: *No picture reaches me from out there, only the bots' logs. The monitor redraws the
  trip from them.*
- The world's rule: **logs cross while a machine is away, and a recording comes home with the craft.** That is why the evidence
  bot's camera is worth a mission, and why the corridor's still is a recording and its animation is not.

### 6. The rehearsal

- On the first mining trip the autopilot presses the EVENTS card, reads the log for four seconds, and presses the mission's card.
- It plays both lessons with real drags, and rests on the launch screen's new typical trip and on the report's comparison.
- The rows: 3 *Extraction mission* 1:15 and 8 *While Mara checks* 1:15, which already ran over; 9 *Teach the miners*
  1:15, new; 1, 5 and 6 0:30, which run well under. Mara's reply is row 10. The total is 10:00.

## Non-goals

A video or picture feed; warnings for a program that is merely useless; a comparison on the launch screen; the videos, which are recorded
again after the owner has seen this.

## Done when

- A pad's program can ask `this carries cargo`, and the lesson ticks only on an unload under that question.
- The playthrough's second two-bot trip is shorter than its first, on the program the hints lead to.
- The demo has thirteen beats and thirteen checkpoints, and the exported build verifies and rehearses them.
