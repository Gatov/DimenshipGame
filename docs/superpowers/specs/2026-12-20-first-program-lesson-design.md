# The first program is the pad's: Design

Date: 2026-12-20

Status: Approach and design approved by the owner, and built, 2026-12-20. Not rehearsed, so the time in Decision 5 is an estimate.

## Goal

Campaign teaches the player to write a program, and the first one is the smallest useful one there is: a Launch Pad that
unloads itself. The lesson comes right after the player has pressed UNLOAD TO HOLD for the first time, when the press is
fresh and the wish to be rid of it is the player's own.

## Source material

The owner's words, 2026-12-20:

- "I want this to be the first program we show how to make to the user."
- "I think this should be a lesson right after the first manual 'Unload', like 'Well, do I have to do this every time?
  Maybe I should automate it.' with the goal to make a program, and hints how it should be done."

Related: `2026-12-18-facility-programs-design.md`, which left "the guided pad tutorial" as a non-goal and whose Decisions 6,
8 and 9 this lesson uses as they stand; `2026-12-19-demo-wins-mara-over-design.md`, whose beats and times this adds to.

## What exists

- A pad starts on the built-in program `Empty`, which has no rules. `unload this` does what the UNLOAD button does, and
  it may stand in an UNLOAD rule with no `IF` around it.
- The first edit of a built-in program copies it, and the facility that ran the original runs the copy at once. So on the
  pad, **+ ADD UNLOAD RULE**, one block and **APPLY** is the whole job. RUN ON is not needed.
- A directive's hint is on its briefing only. ACKNOWLEDGE closes the briefing and nothing opens it again, so a hint is gone
  before the player reaches the Programs screen.

## Goals, non-goals, anti-goals

**Goals**

- A player who has never opened Programs finishes the lesson from the words on screen alone.
- The steps stay readable while the player is doing them.
- The program pays off within the same Campaign: the two-bot trip in "While Mara checks" unloads with no press.

**Non-goals**

- A lesson about `IF`, about a factory's or a reactor's program, or in Sandbox.
- Highlighting or pointing at controls.
- Step hints for the other directives. The checklist can show them; only this lesson has any.
- Any change to `Dimenship.Core`, the save format, the programs, or the Programs screen.

**Anti-goals**

- A step ticked by a press and not by the vessel. A checklist that disagrees with the vessel is worse than none.
- A lesson that refuses a right answer because it is not the one the hint describes.

## Approaches

| | What it is | Trade-off |
|---|---|---|
| **A. The hint stands under the step, in the checklist (chosen)** | While the player works, the tracker at the foot of the side column shows the open step's hint under it | A small addition to one control, and useful to any later lesson. It says where to press and does not point |
| B. The briefing's hint only | What every directive has today | No work, but the hint is gone before it is needed |
| C. Highlight the control to press | The next button or block pulses | The clearest, but a new system across several screens for one lesson |

The owner approved A on 2026-12-20.

## Decisions

### 1. The beat

A directive, id `automate_pad`, between `rift` and `lawyer`. It opens when `rift` ends, which is when the pad's hold is
empty. It is required: Mara's first chat waits for it. It is DIRECTIVE 4, and the directives after it move up by one, so
`evidence_bot`, `watch` and `prepare` are 5, 6 and 7. Its drawing is `demo/launch_pad.svg`.

**Teach the pad to unload itself**

> Do I have to do this every time? Maybe I should automate it. The pad can run a program.

| Step | Ticks when | Hint under the step |
|---|---|---|
| Launch Pad 1 runs a program of yours | the program it runs is one the player wrote | Press PROGRAM: EMPTY on the pad, then + ADD UNLOAD RULE. |
| The program unloads the pad | that program has `unload this` somewhere in it | Drag the UNLOAD this block into the UNLOAD rule (+ ADD UNLOAD RULE makes one), then press APPLY. |

The briefing's own hint, behind its HINT button as on every directive, is both sentences together. *(Claude's call.)*

The second hint says where a rule comes from, because the first step ticks on a program with no rule in it, such as one made
with CLONE. *(From the review, 2026-12-20.)*

### 2. What counts

Both steps read the snapshot. `unload this` inside an `IF` counts, and so does a program made with + NEW PROGRAM and put
on the pad with RUN ON. A program that was applied and is not on the pad does not count, and neither does one on another
facility. A player who automated the pad before the lesson opened passes it on ACKNOWLEDGE.

### 3. The step's hint

A step may carry a hint. The tracker shows the hint of the first step not yet ticked, under that step, and no other. When
that step has none it shows none. The briefing's checklist never shows step hints, since its HINT button gives them.

### 4. The payoff

`prepare`'s briefing gains one last sentence: *The pad unloads itself now.* Its trip's cargo goes to the hold with no press.

### 5. The presenter's demo

The same beats are the publisher's demo, so it gains the lesson too. Its row in the times is 0:45, and the total goes from
8:30 to **9:15**, under the limit of ten minutes. The times are estimates until a rehearsal. The autopilot plays the
lesson with a real drag, and in `prepare` it waits for the craft and does not press UNLOAD TO HOLD. Twelve checkpoints are
recorded in place of eleven. Mara's reply keeps its 460 ticks: the lesson comes before the lead, which her clock starts on.

### 6. The words

They go into `docs/design/story.md` first, as a beat of its own between the first mining trip and the lawyer, and are copied
from there.

## Left to the builder

How the hint is styled in the tracker, within `ShellTheme` and `ShellPalette`, and how the autopilot finds the block to drag.
