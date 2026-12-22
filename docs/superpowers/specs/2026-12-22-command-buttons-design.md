# Command Buttons Look Like Commands: Design

Date: 2026-12-22
Status: Built, 2026-12-22. Approved by the owner the same day; the plan is
`docs/superpowers/plans/2026-12-22-command-buttons.md`.
Replaces the Primary button of `2026-08-02-visual-style-system-design.md` (accent at 20%), which was never built.

## Goal

A player sees at once which button acts, which one only leaves, and what a cancel costs. Every panel follows the
same rules for look, order and confirmation.

## Source material

The owner, 2026-12-22, in conversation:

- "I find our action buttons, like launch, assemble, build, not really too noticeable."
- "Design should be consistent for buttons (action and cancellation design and placement)."
- Chose look A, the solid fill, from a mockup of two.
- "Red cancel probably too much. It's not irreversible operation, it's just dropping planned and not started action."

## What is wrong today

- BUILD and LAUNCH call `ShellTheme.ApplyCommand` for size and then `ApplyGlass`, which makes the fill transparent.
  What is left is the `Border` hairline, at 1.2:1 against the panel.
- The main actions wear five treatments: BUILD and LAUNCH (large, transparent), ASSEMBLE (small, transparent),
  APPROVE (the theme's default), FIT (`ApplyTake`, solid) and CONFIRM LAUNCH (`ApplyProjected`).
- VIEW ORDER, which only navigates, is the same button as BUILD.
- An armed BUILD, PREPARE or ASSEMBLE changes its text and nothing else, and no control backs out of it.
- An armed order CANCEL and EJECT turn their text red. One of them usually loses nothing.

## The rules

### 1. Three looks on the console

| Look | Method | Drawn as | For |
| :--- | :--- | :--- | :--- |
| Main | `ApplyPrimary` | `Accent` fill, `BgBase` text, 34 px, heading size | The one thing the panel is for |
| Secondary | `ApplySecondary` | No fill, `TextFaint` border, `TextPrimary` text, 34 px | Navigation, leaving, cancelling |
| Destructive | `ApplyDestructive` | `StateFault` fill, `BgBase` text, 34 px | Only the confirming press of something gone for good |

- `ApplyPrimary` replaces `ApplyTake`, which it is, generalised.
- `ApplyGlass` stays for small controls: the rail, tabs, toggles, RENAME, UP and DOWN.
- A disabled main button has no fill, the hairline border and `TextFaint` text, so it cannot pass for a live one.
- The projector glass (briefings, the intro, the launch holoscreen, the start screen) keeps `ApplyProjected`.
- `Accent` still means selection as a hairline. As a solid fill it means a command. FIT already uses it so.

### 2. One main button per panel

| Panel | Main | Secondary |
| :--- | :--- | :--- |
| Inspector, empty slot | BUILD, PREPARE SPACE, ORDER BULKHEADS | VIEW ORDER |
| Inspector, Launch Pad | LAUNCH | UNLOAD TO HOLD, CANCEL MISSION |
| Inspector, main hold | none | EJECT |
| Robotics | ASSEMBLE, or FIT / CLEAR SOCKET / USE THIS FRAME | none (DETAILS stays a small toggle) |
| Operations | APPROVE | DISCARD, an order's CANCEL ORDER |
| Programs | APPLY | REVERT, DELETE |
| Story plate | CONTINUE | none |
| Settings | none | RESTORE DEFAULTS, BACK |
| Launch holoscreen | CONFIRM LAUNCH (projected) | CANCEL |

ASSEMBLE and FIT never show together: ASSEMBLE is offered only for the recipe-bound bots, whose sockets are locked.

### 3. Placement

- In a row, the main button is last, on the right. What leaves or undoes sits to its left.
- In the 320 px side zone a button on its own takes the full width.
- So Programs' footer becomes REVERT, APPLY, and in Robotics ASSEMBLE stands under DETAILS at the panel's full width
  (the first draft put them in one row, which BACK, CONFIRM ASSEMBLE and DETAILS do not fit).

### 4. Two-press commands share one control

BUILD, PREPARE SPACE, ASSEMBLE, EJECT, DELETE and CANCEL ORDER use one `ConfirmRow`: the resting button, which on its
first press becomes `BACK` and `CONFIRM …`, with a line under them for what it costs when it costs something
(the first draft put it above, where it pushed the confirming press from under the pointer). BACK disarms.
The existing `ConfirmGate` and `SubjectGate` keep every rule they have about what else disarms. BACK is narrow and on
the left, so a second press in the middle of the button still confirms, as it does now.

### 5. Red is for what cannot be got back

| Command | Presses | Cost line | Confirm look |
| :--- | :--- | :--- | :--- |
| CANCEL MISSION | 1 | none: only a craft still preparing can be called back, and its bots return to the hangar | n/a |
| CANCEL ORDER, no run in progress | 2 | none | Main |
| CANCEL ORDER, a factory run in progress | 2 | THE RUN BEING MADE BECOMES SCRAP | Main |
| EJECT | 2 | GONE FOR GOOD | Destructive |
| DELETE a program | 2 | none | Destructive |

- No resting button is ever red.
- An order's cancel is usually free, as the owner says. The exception is the kernel's: a factory run already being
  made becomes Scrap (`SimulationEngine.CancelOrder`). It is said in words and not in red, because Scrap can be
  recycled.
- CANCEL ORDER keeps its second press even when free. A cancelled order's card leaves the list and the next one
  slides up under the pointer, so with one press a double-click would cancel two orders.
- `OrderList.ArmedCancel` becomes the cost line, null when there is none, and its tests follow.

## Approaches

- **A, solid fill (chosen).** 6.7:1 against the panel, and FIT already proves it on the console. It costs `Accent` a
  second meaning.
- **B, the holoscreen's lit glass everywhere.** One look for the whole game, but its bright edge is close to a
  selected card's, and it reads well mainly because the holoscreen dims everything behind it.
- **Only undo the transparent fill.** One line per site, but it leaves five treatments and no way back from an armed
  button.

## Not in this change

- Operations' content: removing BUILD mode, the wider queue and MAKE FOR STOCK. That is the next design. Here the page
  only takes the new looks.
- What double-click does on the base graph.
- New sounds, icons on buttons, or keyboard shortcuts.

## Constraints

- Colours only from `ShellPalette`; looks only in `ShellTheme`.
- `PresenterHands.Button` finds buttons by how their text starts, so BUILD, CONFIRM BUILD, ASSEMBLE, CONFIRM ASSEMBLE,
  LAUNCH, CONFIRM LAUNCH and UNLOAD TO HOLD keep their words. The demo's hints name them too.
- Nothing in the inspector may ask for more than its 320 px.

## Done when

- Each panel in the table shows its main button filled, and at most one of them at rest.
- Every two-press command shows BACK, and BACK disarms it without sending a command.
- Red appears only on CONFIRM for EJECT and DELETE.
- The non-slow tests pass, and the demo rehearsal still plays to the end.
- The owner has seen the inspector, Robotics, Operations and Programs at 1920x1080 and 1280x720.
