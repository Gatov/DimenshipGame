# Loadouts — a concept mock

Loaded when working under `dimenship/scripts/ui/focus/loadouts/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

- `LoadoutsFocus` and everything under `scripts/ui/focus/loadouts/` is the second labelled
  **concept mock**, on the same terms: it composes loadout templates, nothing persists, and no
  robot, socket storage or refit task exists anywhere in the kernel. Nothing builds a template
  except for two presets, which are **recipe-bound** (Extraction Bot on the Hauler frame, Evidence
  Bot on the Surveyor). The Hauler is a space hull, the **Funnel**: a pressure body with an aft ion
  engine and two outrigger pods, and forward the Electrostatic Collector's cone with the Mining
  Laser Mk1 on its axis. The Extraction Bot fits both (the laser has the old mining head's stats
  and cost; the collector draws 120 for its field), at +170 and COMPLETE. In both, `LoadoutDraft.Recipe` names the schematic that makes the bot, they
  are locked against every edit, and their cost is the recipe's inputs rather than a roll-up of
  frame and fittings, so the cost shown is what the factory consumes. **ASSEMBLE is the mock's one
  command**: two presses through `ConfirmGate` (ASSEMBLE, then CONFIRM ASSEMBLE) plan the
  recipe's `RecipeOrder.Request` through `ShellContext.PlanOrder` and place it through
  `ShellActions.Execute(new PlaceOrder(plan))`, an order and never a task queued by hand, and the bot is an item of the bot tier, delivered to the hangar, with no
  robot created. While the order's plan is refused with `OrderPlanner.NoHangarPlace` the button reads
  HANGAR FULL and is disabled rather than arming, read off the plan (`ShellContext.PlanOrder`)
  and never re-derived in the view. QUEUE BUILD is hidden for them because ASSEMBLE is the control
  that orders. Every other template is still
  only composed. Its live reading is the build cost, which compares against
  `WorldSnapshot.Resources` through one shared `VesselStock` rather than inventing stock. For the two
  bots, SHORT is the order's: the cost box and the strip read `Presentation/RecipeSupply` off the same
  plan HANGAR FULL reads (planned once per snapshot and recipe), so an input the planner makes from
  rock or hydrogen reads `FROM MATTER MIX` / `FROM HYDROGEN` (`Labels.MadeFrom`) in the caption colour,
  and only an input the order plan is short of reads SHORT. The raw comparison read SHORT over three demo orders that then worked. Its vocabulary is fixed and deliberate — **loadout
  template**, **socket**, **fitting** — and *fitting* is not *module*, because `module` is the
  shipped bulk commodity; *fitting* is the word `2026-08-21-bot-composition-design.md` settled, and
  the mock's earlier placeholder *part* is gone. It is presented as a **glass console**
  (`docs/superpowers/specs/2026-09-14-glass-console-loadout-editor-design.md`): `LoadoutStage` draws
  the frame's line art from `assets/loadouts/frames/`, rasterised at runtime and tinted and glowed
  by `projection.gdshader` from `ShellPalette.Projection`, with one `FittingBox` per socket joined to
  its connector by a leader line. A box's click selects its socket and opens no popover. A preview rolls up a
  **copy** of the template, never the template, so it cannot reach the undo stack. Box placement
  lives in a JSON sidecar beside each frame SVG, read by `Dimenship.Shell`'s `FrameArtSerializer`;
  box positions are authored and **never moved automatically** — `StageGeometry.Problems` reports a
  collision instead — and a bad sidecar falls back for the whole frame to a plain column that names
  the problem. Frame SVGs import as Keep File because the stage reads their source; fitting images
  are found by convention at `assets/loadouts/fittings/{id}.svg`. There is no drag and drop. See
  both specs, including their *Not built* lists, before building anything on it.
- **The side zone shows the stage's selection, not the Facility Inspector** (issue #93; the glass
  console spec, Decision 16). While no socket is selected (`LoadoutsFocus._socket` is `NoSocket` on
  entry, after a template or frame change, after `Esc`, after a click on the bare stage and after
  `← OVERVIEW`) `LoadoutSidePanel` shows the overview: `LoadoutStrip` (power budget, stats, build
  cost, ASSEMBLE, DETAILS) stacked vertically, then AVAILABLE FRAMES (drawing, socket count,
  `CarryOverLine`). With a socket selected the strip is hidden and the panel lists AVAILABLE FOR THIS
  SOCKET (`SocketChoices`, then `CLEAR SOCKET`). Either list is followed by the **highlighted
  choice's statistics**: the hovered or focused row, else the one last clicked (`PickerRow.SelectFirst`:
  a click highlights, a double-click or `Enter` takes), else what the template has now. They are a
  frame's `Baseline` or a fitting's `Delta`, the change against what the template has now
  (`StatFormat.Change`), a `CostBox` over the shared `VesselStock`, the note, and FIT / USE THIS
  FRAME, which goes through the view's `Choose` / `SwapFrame`. They stand under the list so a hover
  never moves the row under the pointer. There is no strip under the stage, no CHANGE FRAME, no
  popover on the stage, no preview on the strip (the statistics' change line replaced it), and no
  list of the fitted fittings, which the stage's boxes already show. A recipe-bound bot's rows are greyed
  (`PickerRow.Muted`) but can be highlighted and read under `FACTORY RECIPE · LOCKED`, and its FIT and USE THIS FRAME are disabled
  (the owner wants the alternatives readable). The panel is **lent, never registered**: `OnMount`
  calls `ShellActions.SideLent` and hands the panel the strip (`ShowSummary`; the strip is built in
  `_Ready` and is an orphan until then), `OnUnmount` calls `SideReclaimed`, which frees panel and
  strip (`RefreshReadouts` checks `IsInstanceValid(_strip)`), so the saved layout never names it and
  leaving Robotics puts back the player's panel. Taking a choice is deferred (`Later`), because it
  rebuilds the rows and a row removed inside its own input handler would misreport its hover. The
  rows are `PickerRow`, the launch bay picker's, so the two lists cannot drift; `FittingPicker` is now
  the bay picker only.
