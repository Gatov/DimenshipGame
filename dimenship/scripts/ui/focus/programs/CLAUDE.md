# Programs — a concept mock

Loaded when working under `dimenship/scripts/ui/focus/programs/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

- `ProgramsFocus` and everything under `scripts/ui/focus/programs/` is an explicitly labelled
  **concept mock**: it authors programs, nothing executes them, nothing persists. Its mutable model
  lives in the Godot assembly on purpose so it cannot break the tested kernel. Do not build the real
  program runtime on top of it — when that system ships, the model moves to `Dimenship.Core` and
  becomes records. It now speaks one bot's mission in the **general vocabulary**
  (`docs/superpowers/specs/2026-12-15-general-mission-vocabulary-design.md`, from the programming
  review's admission rule: a condition reads an instrument, an action operates a capability, neither
  names an actor of the scenario): a **Mission domain** of six blocks, each capped with its subject or
  verb as the vessel blocks are, conditions *CONTACT* (`[Nearest/Farthest] [Hostile/Resource/Objective/Cover/Crew]
  distance [comparison] [n] m`) and *SELF* (`holds [Recording] [comparison] [n]`), actions *TARGET* and
  *MOVE TOWARD* (selector and class), *HOLD POSITION* (still, fittings paused, while its rule holds) and
  *RETURN TO CRAFT*. There is no *Record*: the Evidence Collector records whatever the bot targets, because
  a fitting works the bot's target and never picks one. **Every slot shown is read by `CorridorWatch` and
  changes the outcome when it should**; a slot it did not read would be a lever that does nothing, so a
  verb or reading the stand-in cannot honour (FOR seconds, RELEASE, EXCLUDE, `locks`) is not offered.
  `SlotSpec.DefaultId` gives each block its own defaults (CONTACT opens on nearest hostile less than 25 m,
  TARGET on nearest objective), and the selector, class and cargo options come from `CorridorWatch`'s
  lists, their ids the neutral enums' names. **Corridor Watch**, first in the library, is the evidence
  bot's preset: `TARGET nearest objective` (priority 10) and `IF SELF holds Recording at least 1 THEN
  RETURN TO CRAFT` (priority 50). `MissionDraftBridge` is the one place a draft and a `MissionProgram`
  are converted, finding each slot by the kind the block's spec declares and never by position (so
  rewording a block cannot swap what the resolver reads), and it refuses a program holding an `Other`, because that has no
  block to come back as. The player's edits survive a view change because the list is parked on
  `ShellContext.Programs` (`Zone.Show` frees the panel on every switch); `PendingProgramKey` is
  how the demo opens a program and `SelectedProgramKey` how the director learns which is showing.
  That is session-lifetime and nothing about it is saved. Still nothing executes a draft: the
  stand-in resolver in `ShellModel` reads the converted record. The preset reads no hostile, so the
  drone spots the bot recording at the corner on its first trip. The authored fix is one new rule,
  `IF CONTACT nearest hostile distance less than 25 m THEN HOLD POSITION` (+ ADD NEW RULE, CONTACT on
  its EVERY TICK, HOLD POSITION in its body, every slot at its default); its priority does not matter,
  because the hold and the target are different channels. It is not the owner's camouflage card,
  because the Evidence Bot carries no camouflage fitting (the spec's Decision 5). The Spotted trace
  says who saw the bot, from how far, where and doing what, and adds "No rule fired on a hostile."
  only when no rule's hostile reading held.
