# Programs — a concept mock

Loaded when working under `dimenship/scripts/ui/focus/programs/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

- `ProgramsFocus` and everything under `scripts/ui/focus/programs/` is an explicitly labelled
  **concept mock**: it authors programs, nothing executes them, nothing persists. Its mutable model
  lives in the Godot assembly on purpose so it cannot break the tested kernel. Do not build the real
  program runtime on top of it — when that system ships, the model moves to `Dimenship.Core` and
  becomes records. It now speaks one bot's mission: a **Mission domain** of seven blocks
  (conditions *At Waypoint*, *Patrol In Range*, *Holding Recording*; actions *Move To*, *Wait Until
  Clear*, *Record*, *Return To Craft*), and **Corridor Watch**, first in the library, which
  is the evidence bot's preset program. `MissionDraftBridge` is the one place a draft and a
  `MissionProgram` are converted, and it refuses a program holding an `Other`, because that has no
  block to come back as. The player's edits survive a view change because the list is parked on
  `ShellContext.Programs` (`Zone.Show` frees the panel on every switch); `PendingProgramKey` is
  how the demo opens a program and `SelectedProgramKey` how the director learns which is showing.
  That is session-lifetime and nothing about it is saved. Still nothing executes a draft: the
  stand-in resolver in `ShellModel` reads the converted record. The preset never checks for the
  patrol, so the drone spots the bot on its first trip and nothing is recorded. The authored fix is a
  *Wait Until Clear* block ahead of *Record* in rule 3; a patrol rule that runs first also works, because the
  resolver fires the rule with the highest priority that holds (list position breaks a tie) and
  the canvas cannot reorder rules, so a rule added at the bottom needs a higher priority to go
  first. The Spotted trace says "before any rule waited for it" when the program mentions the
  patrol anywhere and "Nothing in the program checks for the patrol" when it does not.
