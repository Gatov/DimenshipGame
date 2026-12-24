# Loadouts — a concept mock

Loaded when working under `dimenship/scripts/ui/focus/loadouts/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

- **The mock is frozen** (the owner, 2026-12-24, #109; the glass console spec, Decision 17). Nothing new is built on it
  or in it until robots are designed, and **shared code never changes for its sake**: a change to the theme, a control or
  `PanelBase` is made for the screens that are real, and what it breaks here is fixed here, down to giving the mock a
  copy of its own of what the live screen outgrew.
  - **Nothing outside this folder names a type in it but `ShellRoot`'s registration of `LoadoutsFocus`.** A screen that
    wants something from here takes it out first, as the launch holoscreen's pictures of bots were (`BotPicture`).
  - What the mock may use, and nothing else shared: the **theme** (`ShellTheme`, `ShellPalette`, `Labels`, `IconSlot`,
    `BoxSection`, `ConfirmRow`); **`PanelBase`** with its `ShellContext` and the side zone's loan (`ShellActions.SideLent` /
    `SideReclaimed`); the **order path** (`RecipeOrder`, `AssemblyProgress`, `RecipeSupply`, `PlanOrder` / `PlaceOrder`,
    `ConfirmGate`, `QueuingHold`, `CameraFit` with its parked `EvidenceSocket`); and the **drawing** it already shared with
    the launch holoscreen, which owns it: `FittingBox`, `PickerRow`, `LeaderLayer`, `LineArtThumb` and `FrameArtEntry` in
    `ui/launch/`, `ProjectionGlow` in `ui/`, `SvgRaster` in `ui/missions/`, and `Dimenship.Shell`'s `FrameArtSerializer`,
    `StageGeometry` and `FrameClock`.
- `LoadoutsFocus` and everything under `scripts/ui/focus/loadouts/` is the second labelled
  **concept mock**, on the same terms: it composes loadout templates, nothing persists, and no
  robot, socket storage or refit task exists anywhere in the kernel. Nothing builds a template
  except for two presets, which are **recipe-bound** (Extraction Bot on the Hauler frame, Evidence
  Bot on the Surveyor). The Hauler is a space hull, the **Funnel**: a pressure body with an aft ion
  engine and two outrigger pods, and forward the Electrostatic Collector's cone with the Mining
  Laser Mk1 on its axis. The Extraction Bot fits both (the laser has the old mining head's stats
  and cost; the collector draws 120 for its field), at +170 and COMPLETE. In both, `LoadoutDraft.Recipe` names the schematic that makes the bot, they
  are locked against every edit but one, the evidence bot's tool socket, and their cost is the recipe's inputs rather than a roll-up of
  frame and fittings, so the cost shown is what the factory consumes. **ASSEMBLE is the mock's one
  command**: two presses through `ConfirmGate` (ASSEMBLE, then CONFIRM ASSEMBLE beside BACK, a `ConfirmRow`) plan the
  recipe's `RecipeOrder.Request` through `ShellContext.PlanOrder` and place it through
  `ShellActions.Execute(new PlaceOrder(plan))`, an order and never a task queued by hand, and the bot is an item of the bot tier, delivered to the hangar, with no
  robot created. While the order's plan is refused with `OrderPlanner.NoHangarPlace` the button reads
  HANGAR FULL and is disabled rather than arming, read off the plan (`ShellContext.PlanOrder`)
  and never re-derived in the view. **The evidence bot cannot be ordered until its camera is in**
  (`2026-12-17-evidence-drone-design.md`, Decision 8): it arrives with the Precision Manipulator, and until the High-Res
  Evidence Camera is in its tool socket the button reads FIT CAMERA over *It has nothing to film with.* The rule is
  `ShellModel`'s `CameraFit`, asked here alone because ASSEMBLE is the one way to a bot. The socket is open because its
  template names it (`LoadoutDraft.OpenSocket`), and every way to change a socket asks `LoadoutDraft.CanFit`. What is fitted is
  kept on the parked `EvidenceSocket` while the world is played, never saved, and set by `CameraFit.OpensWith` as a world opens and after
  a demo jump: the camera if the world has an evidence bot anywhere. There is no Investigation socket: what investigates is a
  tool. **Orders under way stop nothing** (`2026-12-22-facility-queues-design.md`,
  Decision 8): their progress is a line above the button (`AssemblyProgress.Words`: `ASSEMBLING · STEP 1 OF 2`,
  `2 ORDERED · STEP 1 OF 2`), and an order placed turns the button to QUEUING for two real seconds (`QueuingHold`),
  ended by choosing another template and by a snapshot without that order. QUEUE BUILD is hidden for them because ASSEMBLE is the control
  that orders. Every other template is still
  only composed. Its live reading is the build cost, which compares against
  `WorldSnapshot.Resources` through one shared `VesselStock` rather than inventing stock. For the two
  bots, SHORT is the order's: the cost box and the strip read `Presentation/RecipeSupply` off the same
  plan HANGAR FULL reads (planned once per snapshot and recipe), so an input the planner makes from
  rock or void dust reads `FROM MATTER MIX` / `FROM VOID DUST` (`Labels.MadeFrom`) in the caption colour,
  and only an input the order plan is short of reads SHORT. The raw comparison read SHORT over three demo orders that then worked. Its vocabulary is fixed and deliberate — **loadout
  template**, **socket**, **fitting** — and *fitting* is not *module*, because `module` is the
  shipped bulk commodity; *fitting* is the word `2026-08-21-bot-composition-design.md` settled, and
  the mock's earlier placeholder *part* is gone. It is presented as a **glass console**
  (`docs/superpowers/specs/2026-09-14-glass-console-loadout-editor-design.md`): `LoadoutStage` draws
  the frame's line art from `assets/loadouts/frames/`, rasterised at runtime and tinted and glowed
  by `projection.gdshader` from `ShellPalette.Projection`, with one `FittingBox` per socket joined to
  its connector by a leader line. A box's click selects its socket and opens no popover. What a highlighted
  choice would do to the bot (the side panel's ON THIS BOT) rolls up a **copy** of the template, never
  the template, so it cannot reach the undo stack. Box placement
  lives in a JSON sidecar beside each frame SVG, read by `Dimenship.Shell`'s `FrameArtSerializer`;
  box positions are authored and **never moved automatically** — `StageGeometry.Problems` reports a
  collision instead — and a bad sidecar falls back for the whole frame to a plain column that names
  the problem. Frame SVGs import as Keep File because the stage reads their source; fitting images
  are found by convention at `assets/loadouts/fittings/{id}.svg`. There is no drag and drop. See
  both specs, including their *Not built* lists, before building anything on it.
- **The side zone shows the stage's selection, not the Facility Inspector** (issue #93; the glass
  console spec, Decision 16). While no socket is selected (`LoadoutsFocus._socket` is `NoSocket` on
  entry, after a template or frame change, after `Esc`, after a click on the bare stage and after
  `← OVERVIEW`) `LoadoutSidePanel` shows the overview: `LoadoutStrip` (power budget, six stat rows with POWER as SPARE POWER,
  a `CostBox`, ASSEMBLE, DETAILS; no preview) stacked vertically, then AVAILABLE FRAMES (drawing,
  socket count, `CarryOverLine`). With a socket selected the strip is hidden and the panel lists
  AVAILABLE FOR THIS SOCKET (`SocketChoices`, then `CLEAR SOCKET`). Either list is followed by the
  **highlighted choice's statistics**: the hovered or focused row (drawn `Card(selected)`), else the
  one last clicked or what the template has now (drawn `ShellTheme.CardMarked`, so the two never look
  alike; `PickerRow.SelectFirst`: a click highlights, a double-click or `Enter` takes). The panel
  lights the one row the statistics follow (`PickerRow.LitByOwner` / `SetLit`), so a focused row and
  a hovered one never both look hovered. A hover holds while the pointer is over the list; leaving it,
  a clicked row takes the statistics back (so crossing rows on the way to FIT cannot change what FIT
  takes), and with nothing clicked the hovered row holds until another is hovered or the pointer
  leaves the panel. The statistics are one box: picture and name (`EmptyHead`, a cross and EMPTY
  SOCKET, for CLEAR SOCKET, so every head in a list is one height), then a fixed-height
  action slot holding the take button (`FIT …`, `CLEAR SOCKET`, `USE THIS FRAME`;
  `ShellTheme.ApplyPrimary`, tooltip for a cut name) or, for what the template has, the words saying so
  and no button; the box title names only the kind, so the state is said once. A take from the
  keyboard refocuses the newly marked row (`TakeKeepingFocus`). Then ON THIS BOT, the bot's power
  budget, verdict and totals now → with the choice, rolled up from a copy (left out for the current
  frame, which the overview already reads);
  the part's own `Delta` or `Baseline` on one line (`StatFormat.Summary`); a frame's carry-over; a
  `CostBox` over the shared `VesselStock`; the note. A zero is `—` throughout (`StatFormat.Reading`),
  and a cost line names its item by `Labels.Item`. The scroll bar's width is reserved
  (`ScrollMode.Reserve`), so the panel never narrows as it appears. `Enter` on a box, or `Tab` on the last box (`FittingBox.TabbedOut`), moves the focus
  into the list (`FittingBox.KeyChosen` → `LoadoutSidePanel.FocusList`); `Esc` goes back to the box,
  and from the box to the overview. A locked socket's rows, and a recipe-bound bot's frames, are greyed (`PickerRow.Muted`) but can
  be highlighted and read under `FACTORY RECIPE · LOCKED`, with no action slot (the owner wants the
  alternatives readable). The panel is **lent, never registered**: `OnMount` calls
  `ShellActions.SideLent` and hands the panel the strip (`ShowSummary`; the strip is built in `_Ready`
  and is an orphan until then), `OnUnmount` calls `SideReclaimed`, which frees panel and strip
  (`RefreshReadouts` checks `IsInstanceValid(_strip)`), so the saved layout never names it and leaving
  Robotics puts back the player's panel. Taking a choice is deferred (`Later`), because it rebuilds
  the rows and a row removed inside its own input handler would misreport its hover. The rows are
  `PickerRow`, the launch bay picker's, so the two lists cannot drift; `FittingPicker` is the bay
  picker only, in `ui/launch/`. `LoadoutStage` lays out nothing at 0x0, where every box overlapped and warned.
