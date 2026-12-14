# Operations

Loaded when working under `dimenship/scripts/ui/focus/operations/`. Its model is `ComposerModel` in `src/Dimenship.ShellModel/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

- `OperationsFocus` and everything under `scripts/ui/focus/operations/` is **not** a concept mock,
  unlike `ProgramsFocus` and `LoadoutsFocus` beside it: it is the first surface in `dimenship/` that
  calls into the kernel rather than only reading a snapshot. Its composer state and rules are
  `ShellModel/ComposerModel` (R5); the view keeps the widgets, the build picker and the REPLANNED
  flash, and renders what the model says. The composer holds a `PlanDraft` from
  `ShellContext.ComposeDraft` (bound to `SimulationDriver.Draft`); edits go through
  `ShellContext.AdjustDraft` → `PlanDraftEditor.Adjust`; APPROVE is
  `ShellActions.PlanApproved` as `Func<PlanDraft, PlanApproval>` into `SimulationDriver.Approve`
  then `SimulationDriver.Execute(new CommitPlan(plan))` on success — a deliberate exception to the
  command-as-`Action` table, because a refusal must return on the same press. The draft is discarded on approve or discard, and on nothing
  else: `OnUnmount` parks the composer (mode, target by facility, draft, undo and redo, open plan)
  as `ComposerModel.ToState()` on `ShellContext.OperationsComposer` and `OnMount` restores it without firing the controls'
  change signals, so a view change keeps it and the first snapshot refreshes it against the world
  (UX-01). BACK and "+ NEW" resume it. Session-lifetime; nothing about it is saved. The row list shows the requirement graph (including a construction `ASSEMBLE` root);
  flatten-merge means two rows on one route still commit as one task. Build mode enumerates every
  scenario facility whose archetype names a construction unit, filtered per snapshot to whichever
  the snapshot still reports unbuilt — Reactor Beta, Factory Beta, Factory Gamma and both Launch
  Pads on a new campaign, since the opening build is only the Extractor, Reactor Alpha and Factory
  Alpha. The Alphas name a unit as well (it belongs to the archetype, not the slot) and drop out
  because they open built. Produce has no destination picker: a produce target's destination is
  `RecipeOrder.Destination`, the hangar for a bot and the main hold for the rest (Ruling F-2), so a
  bot ordered here is planned as ASSEMBLE plans it and not refused as a bot bound for the hold.
  Pressing APPROVE clears the draft and disables the button until
  the composer changes, which is what stops a second press from committing the same plan again.
  `Processes` was the last `PlaceholderPanel`; it is not one now. A committed plan's detail carries
  its controls (U1, `OperationsFocus.PlanControls.cs`): priority, hold/release, cancel with a
  confirming second press, and amend, each through `ShellActions.Execute`. They are built once and
  refreshed per snapshot, never rebuilt with the detail rows, and they leave what is allowed to the
  kernel's refusal rather than re-deriving it.
  See `docs/superpowers/specs/2026-09-03-launch-pad-design.md` Decision 8 and
  `docs/superpowers/specs/2026-09-16-editable-production-plans-design.md`.
