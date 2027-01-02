# The Godot shell — chrome, theme, commands, inspector and status bar

Loaded when working anywhere under `dimenship/scripts/ui/`; each view's own notes are in the nested `CLAUDE.md` beside it (`focus/`, `focus/programs/`, `focus/robotics/`, `intro/`, `demo/`, `launch/`, `missions/`), and the autopilot's in `dimenship/scripts/rehearsal/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

- **`WorldSnapshot` is replaced wholesale, never mutated**, so `ShellRoot._Process` uses reference
  inequality as an exact change test — no dirty flags, no per-field comparison.
- **A panel reads the catalog and the scenario being played off its `ShellContext`** (`Catalog`, `Scenario`, issue #102),
  handed on to the cards and rows it builds, and never off `ShellContent` or `ShellLaunch`: those are the start screen's
  and `ShellRoot`'s, which fills the context once, and `SimulationDriver`'s and `PresenterKit`'s, which open worlds.
  `Labels` alone still reads `ShellContent.Catalog`, because the catalog is one per process and it words every surface.
  No view names the default vessel: three once did where they meant the scenario being played. What stands in a slot is
  the world's to say, `ExecutorState.Archetype`; where it is drawn is the scenario's. One entry of a snapshot is found
  with `Executor(id)`, `Storage(id)`, `Transport(id)`, `Order(id)`, `Bot(id)` or `Mission(id)`, each null for an id it does not carry.
- **A view that must remember something across a view change parks it** (`ShellContext.Parked`, a `ParkedState` keyed by
  type), because `Zone.Show` frees the view. A parked kind is an `IParked` beside the view that parks it and has to state
  its lifetime: the **world's**, which `ShellRoot.ClearParkedWorld` drops (`ParkedState.DropWorld`) when another world is put in play, or the
  **session's**. Never add a property to `ShellContext` for it: a world's ids kept past their world name other things.
- **Panel ids are persisted in `user://layout.json`** and must not be renamed casually. Two carry
  historical names on purpose: the centre view is `"overview"` although it draws the base graph, and the
  programming view is `"doctrine"` although it is titled Programs. (`"processes"` was the Operations view, gone since
  `2026-12-22-facility-queues-design.md`; a layout that names it opens the base graph.)
  Renaming either would silently reset every player's layout to gain nothing.
- Focus views are ordered by **title** (`PanelRegistry.OfKind`) for the `Ctrl+1..9` accelerators, so retitling a view
  moves its shortcut.
- All commands route through `ShellActions`; accelerators and buttons never bind handlers directly.
  Every handler is a required init-only property, built once in `ShellRoot.WireActions`, so one
  left unwired is a compile error rather than a button that does nothing; `ShellContext.PlanOrder`
  (the engine's `PlanOrder` through `SimulationDriver`) is required the same way. A refusal is worded by
  `Labels.Refusal` and nowhere else.
  Current bindings: `Space` pause, `.` skip to the next event, `[` / `]` speed, `Esc` release focus, `Ctrl+I`
  inspector, `` Ctrl+` `` console, `Ctrl+1..9` focus views. `ShellActions.Suspended` holds all of
  them while a modal surface is up, and nothing sets it. **Space presses no control anywhere**: `project.godot` takes it
  out of the engine's `ui_accept`, which is Enter and the keypad's Enter, because a button keeps the keyboard after a click
  and Space then paused the vessel and pressed the button too. A control that gives the keyboard up after its press still may; a new one need not.
- **`ShellRoot` wires three classes and is none of them.** It opens the shell, delivers snapshots and holds the command
  table.
  - **`ShellActions.Modals`** (`ModalStack`, engine-free and tested) is which modal surfaces are up. A surface asks
    `MayOpen(layer)`, holds the keys with `Open(layer)` and disposes the hold on closing. It opens over the layers below
    its own (`ModalLayer`) and never names another surface, so a new one is a layer and its own open method. **While any
    is up, nothing of the shell's chrome can take the keyboard** (`ShellRoot.KeepTheKeysOffTheChrome`, on `ModalStack.Changed`):
    a scrim stops the mouse and no key, and Tab from CONFIRM LAUNCH once reached the rail behind it. A surface is added to
    `ShellRoot` and never under the chrome's column, or it would shut its own controls. One surface over another is not kept apart.
  - **`DemoHost`** (`demo/`) is the director, the overlay, the presenter's keys and the raised console. It is null outside
    a Campaign, and that is how the shell asks whether it is a demo shell. No other demo type is named in `ShellRoot`.
  - **`LayoutController`** is which panel each zone shows, what is collapsed or lent, where the splits stand, and the
    saving of it.
- **Settings are the second `user://` file**, `user://settings.json`, and follow the layout file's
  conventions exactly: `SettingsState` / `SettingsSerializer` in `Dimenship.Shell` (engine-free and
  unit-tested), `SettingsStore` in the Godot layer, degraded input producing warnings rather than an
  exception, and a bad file quarantined to `.bad` rather than deleted. Both stores read, put aside and write
  through `UserFile`, so a third file needs no conventions of its own. Every DTO field there is
  nullable, unlike the layout's — a missing volume must be reported, not deserialize to silence.
  `GraphicsSettings.ReduceMotion` turns decorative motion off (the campaign intro opens whole;
  the demo's glass ignores it, because a presenter shows that motion on purpose);
  the belt pips' glide is information and ignores it.
  `Settings` is the only way to change one, and `SettingsApplier` the only place one reaches
  `DisplayServer`, `AudioServer` or the root viewport. See
  `docs/superpowers/specs/2026-08-20-settings-design.md`.
- `SettingsOverlay` is a `Control` over the running scene, never a `Window`: the frost shader
  samples `SCREEN_UV`, and a second viewport would sample nothing. It carries its own theme, so it
  never depends on the scene it opens over having one. Its Gameplay tab holds one switch, `ASK BEFORE SKIPPING`
  (`GameplaySettings.AskBeforeSkip`), over a sentence saying what is not offered yet: a setting arrives with what reads it.
  **An overlay that fills the window from its own `_Ready` sets anchors and offsets both** (`SetAnchorsAndOffsetsPreset`): it is in the tree
  by then, and `SetAnchorsPreset` alone keeps its empty rect, so its scrim covers nothing and stops no click.
- **The audio buses are `Master`, `Music` and `SFX`; only Music has a source.**
  `default_bus_layout.tres` and `AudioBuses` give the Sound settings somewhere real to land.
  `MusicPlayer` is a Godot **autoload** — the only one in the project — looping
  `assets/audio/gravity_between_stars.mp3` into the Music bus for the life of the process, because
  the start screen and the shell are separate scenes and the track has to survive
  `ChangeSceneToFile`. Being the first node in the tree, it applies the settings before it plays,
  so the track never sounds for a frame at the engine's default volume. Disabling music **mutes
  the bus and leaves the track running**, which is why nothing in the audio path subscribes to
  `Settings.Changed`. Nothing plays into SFX yet, and the tab says so.
- **Nothing in the shell may hard-code a colour.** `ShellPalette` is the single source of truth for
  colours, spacing and type sizes; `ShellTheme` builds the Godot theme and supplies the box
  vocabulary (pane, box, card, chip, meter, divider) by name. A new control type is themed there,
  not at the call site — `HSlider` is the worked example, including the handle texture, which is
  generated from a palette colour because Godot draws it from a texture rather than a stylebox.
  `OptionButton` needs no entry: theme items resolve through the class chain, so it inherits
  `Button`'s.
- **The console has three type roles, and a site marks its role, never a font**
  (`docs/superpowers/specs/2026-10-20-console-typeface-design.md`, issue #3). Labels are IBM Plex
  Sans Condensed SemiBold and the theme's default font, so a caption needs nothing. A reading
  (clock, count, quantity, percentage) sets `ThemeTypeVariation = ShellTheme.Value` and draws in
  IBM Plex Mono Medium, whose fixed-width digits are the shell's tabular numerals. A sentence sets
  `ShellTheme.Prose` (Sans Condensed Regular), and those stay rare. A label's colour and size are
  one of six named styles set the same way (R6): `Caption` (dim, micro), `Note` (faint, micro),
  `Micro` (primary, micro), `Tag` (title, micro), `Strong` (title, body) and `Heading` (title,
  heading), built in `ShellTheme.Build`. `ShellTheme.Text(text, style)` is the label factory, `Wrapped` the
  same for a line that wraps, `Clipped` for one that is cut with an ellipsis, `FitType` shrinks a clipped name before it is cut, and `Say` puts words on a line that is hidden while it has none. A
  colour that changes with state stays an override set where the state is read, and an override
  wins over the style beneath it; a `font_size` of `FontBody` is the theme default and is never
  set by hand. A label can carry one variation, so a `Value` reading keeps its colour and size as
  overrides, which `Reading(size, colour)` sets. `RichTextLabel`, which is only
  the event log, draws in the Mono. The paths live in `ShellPalette` and only `ShellTheme.Build`
  loads them. A face that fails to load is a warning and Godot's own font, never fatal. The fonts
  ship unmodified with `assets/fonts/OFL.txt`, and their `.import` sidecars come from the editor,
  never by hand.
- **Commands wear one of three looks**, all in `ShellTheme` (`2026-12-22-command-buttons-design.md`): `ApplyPrimary`,
  filled with the accent, for the one thing a panel is for (BUILD, LAUNCH, APPROVE, APPLY, ASSEMBLE, SEND TO FACTORY), at most one
  at rest per panel; `ApplySecondary`, a visible outline, for what leaves, undoes or drops (BACK, DISCARD, REVERT,
  CANCEL ORDER); `ApplyDestructive`, red, for the confirming press of what is gone for good, which is CONFIRM EJECT
  and CONFIRM DELETE and nothing else: cancelling is not red. `ApplyGlass` is for small controls (tabs, filters,
  toggles, HOLD), never for a command. The way out stands left of the main command. **A two-press command is a
  `ConfirmRow`**: BACK and CONFIRM, and the cost under them when there is one (above, it pushed CONFIRM from under the pointer). It holds no gate, so its owner keeps the
  `ConfirmGate` or `SubjectGate`, and disarms it on `BackPressed`; the row draws BACK itself, and the owner
  draws the arming press at once (`SetArmed` or `Refresh`), because a paused game delivers no snapshot. The rehearsal finds buttons by their first words (`PresenterHands.Button`), so a command
  keeps them: BUILD, CONFIRM BUILD, ASSEMBLE, CONFIRM ASSEMBLE, `FIT …`, LAUNCH, CONFIRM LAUNCH, UNLOAD TO HOLD.
- **An item's quantity goes through `CatalogWords.Quantity` (every digit; a view asks `Labels.Amount` or `Labels.OutOf`, which are built on it)
  or `Labels.ShortQuantity` (the fraction dropped once there is a whole unit, for a card or a feed), never `Units.Format`.** They read the item's unit off the catalog
  through `ItemQuantity`: `8,000 kg` for a weighed material, `×2` for a counted one, so a bot and a tonne of ore are
  never both `1.000`. A count that is followed by its label keeps the order `×1 HAULER`
  (`CatalogWords.Pieces`). `Units.Format` stays for readings that are not an item's quantity: power (`MW`) and the event
  log's raw `key=value` view. A transport line can carry two items, so its IN FLIGHT / LOADED / DELIVERED rows use an
  item's unit only with exactly one item aboard and otherwise read a percentage and bare numbers. The quantity
  boxes of MAKE and EJECT (`AmountBox`, which gives the keyboard back on Enter, an arrow and the command's press, and whose `Commit` takes an amount typed without Enter) wear `Labels.UnitSuffix` (`kg`, or nothing for a count), set again whenever the item
  they are for changes.
- Icons go through `IconSlot`, which reserves its space whether or not a file is present and tints
  every glyph from the palette — an icon with a colour of its own would be a literal outside the
  palette. Domains: `facility`, `item`, `status`, `control` under `res://assets/icons`. They import
  at `svg/scale=2.0`, which is why button icons are capped at row size in the theme.
- **The start screen is projector glass over a slow sky**
  (`docs/superpowers/specs/2026-12-14-start-screen-design.md`, Decisions 3 and 4). `SpaceBackdrop` is
  one rect under `assets/space_backdrop.gdshader`: the shell's nebula panning over minutes, three
  depths of twinkling stars, and a dimensional-shift ripple every 24 s from one of five authored
  origins. The shader reads no clock: `Dimenship.Shell`'s `BackdropMotion` answers the pan and the
  ripple from the summed `FrameClock.StepMs`, reduce motion holds that sum at zero (the centred
  still frame), and the Backdrop setting off swaps the nebula for the flat floor. The menu takes the
  shell's theme and stands on `ProjectorGlass`, its commands `ShellTheme.ApplyProjected` in
  capitals, and rises as a briefing does (`GlassPace.First` once per process, `Later` after, whole
  under reduce motion); a press while it rises finishes it and is consumed. Along the foot of the sky, outside
  the glass and still from the first frame, `StartScreen.PrototypeNotice` says the game is a proof of
  concept whose art, music and voice are mostly AI-generated placeholders. **After Campaign it offers Sandbox**, the
  shipped default vessel with no story, and no other scenario.
- **`GO TO LAUNCH PAD` is a command, `ShellActions.GoToLaunchPadRequested`, used by the Debug menu, by
  the lawyer's plate and by the demo's directives** (`Labels.GoToLaunchPad`; the Debug menu exists in debug builds only, `OS.IsDebugBuild`,
  beside *Advance 1 hour*; the plate's button is the one above). A directive carries it beside
  ACKNOWLEDGE and never in its place, so the rehearsal's route is unchanged (`demo/CLAUDE.md`). It picks the pad by `LaunchPadChoice.For`, parks the node in
  a `PendingGraphFrame`, switches to the base graph, selects the pad **after** the focus
  change, so the mounted graph has built its cards and the halo pulses (a selection made before would
  draw settled, as a restored one does), clearing the selection first if the pad is already selected,
  because a card pulses only on a change, and opens the inspector. The graph centres the card one frame
  later with `GraphCamera.Centre`, once the inspector's narrowing has taken effect, so the card is centred
  in the view the player then sees. It never opens the holoscreen: it points at the pad, and LAUNCH is
  the player's to press. `GoToCentralComputingRequested` does the same for the computer's card, and starts no service; both go through
  `ShellRoot.PointAt`, the one place that keeps that order.
- **A production facility is blocked only by output it cannot put down** (U3), the same rule as a
  transport line. The card, the inspector and the status bar's alert count read
  `Presentation/ExecutorCondition`, never `ExecutorStatus.AllQueuedTasksBlocked` directly: that
  status also covers missing input (waiting), short energy (throttled) and holds (held), and
  only blocked takes the fault colour. A postpone reason is worded by `StandingWords.Describe` and
  nowhere else, and coloured by `Conditions.Colour` wherever it is shown alone (a task row, a log
  line), which reads the same `UtilizationWindow.CategoryOf` standing the card does.
- **The status bar keeps time and health apart, and shows the kernel's alerts** (UX-04,
  `docs/superpowers/specs/2026-10-19-ux-review-adoption-design.md`). Time is PAUSED or RUNNING ×N and the clock (the tick count and the stratum's code beside it are verbose-level readings, `ShellContext.Verbose`);
  health is NOMINAL, ATTENTION, BLOCKED, CRITICAL or the driver's fault. The attention summary
  counts blocked facilities and lines (U3) plus `WorldSnapshot.Alerts`, skipping an
  `ExecutorBlocked` alert the derived reading already covers, and each press opens the next item.
  The UX review spec named above
  also fixes the colour vocabulary: `Accent` for selection, `TextPrimary` for routine and held,
  `StateWarn` for a wait that may need the player, `StateFault` for output that cannot be put down. **A facility's
  waits split by whether they end by themselves** (the owner, 2026-12-23): a kit on its line, goods leaving and a
  changeover read in `TextPrimary`, because a healthy factory spends a third to a
  half of its time in them and amber that is always on says nothing; a missing material, no power and a program that
  leaves its room standing (`ExecutorStanding.ProgramStuck`) read in `StateWarn`; nothing to do reads in `TextDim`. Which
  is which is decided in the kernel's projections as a `Tone`, tested there, and `Conditions.Colour(Tone)` is the one
  way from a tone to a colour (through `InspectorModel.ColourOf`, the inspector's own table): the card, STATUS, WAIT, the order list, a task row and the log all use it. A view that
  shows a wait never picks a colour. The rail and zone
  headings no longer use `StateWarn`, nor do a busy conveyor (`FlowHigh`, the accent brightened) or the power readings (DRAW and RESERVE read in `TextPrimary` or the accent, RESERVE in `StateFault` at zero; issue #80); the title bar's `▮ DIMENSHIP` brand is the one amber that is identity and not state. A new Sandbox starts paused and a Campaign (the demo shell) at ×1. **In both, a finished order resets the speed
  to ×1 and never stops the clock** (`SimulationDriver.CheckOrderCompleted`, one rule with no mode flag); a clock
  already paused stays paused and resumes at ×1, so a jump still lands paused and the player's own PAUSE is unchanged.
- **SKIP, right of ×30, takes the clock to the end of the first wait to end** (`docs/superpowers/specs/2027-01-02-skip-to-the-next-event-design.md`;
  `.` is its key, and there is no one-tick step outside the Debug menu's `Advance 1 tick`). Where the clock stops is `FastForward`'s rule, the
  presenter's F8 with `throughTrips: false`, run by `SimulationDriver.Skip`, which lands as a finished order does. **What the button stands on
  is one `SkipState`, and what a press does is `SkipPress`'s** (`Dimenship.ShellModel`, tested): the bar is handed the state and lights the
  button by it, `SkipCommand` gathers it (the waits counted once a snapshot; the story's reply, the fault and `Suspended` every frame) and
  owns the question, and `ShellRoot` only wires `ShellActions.SkipRequested`. Off while nothing is under way (`NOTHING UNDER WAY`), on a
  fault and while a modal surface is up.
  - **The question (`SkipAsk`) holds no keys and stops no clock**, so no button of it takes the keyboard's focus, **nor any control of the
    clock on the bar** (`StatusBar.AddButton`): a focused one takes Space as a press of itself, and the Space meant to pause after a skip
    would press ×30 again. Enter is SKIP, Esc and a press elsewhere are BACK. It closes by itself when `SkipPress.Withdrawn` says so, asked
    every frame.
  - **DON'T ASK AGAIN is written only on SKIP**, through `Settings.Change`, and the Gameplay tab is where it is undone.
- **A decision goes in a projection or a shell model, and Godot code draws what it is handed.** Nothing under
  `dimenship/scripts/` is reached by a unit test, so a rule written there is checked by eye. What a fact means is the
  kernel's (`src/Dimenship.Core/Presentation`); which rows, words and commands a screen shows is `Dimenship.ShellModel`'s;
  a view picks fonts, spacing and the palette's colour for a role.
- **The inspector is a model and a section per subject.** `InspectorModel.For(snapshot, selection)` answers an
  `InspectorView`: heading, rows (`InspectorRow`: name, value, colour role, fill, icon), the subject, and a slot's one
  command. `FacilityInspectorPanel` shows the `InspectorSection` of that subject (`panels/inspector/`) and has no branch on
  what is selected. A new row is a line in the model with a test in `InspectorModelTests`; a new control goes in a section.
  Rows are reused by position, so nothing in one can be pressed. The graph's card does not read this model: it shows a few of
  the same projections as icons, and both take their words from `StandingWords`.
- **The computer's panel is `ComputingSection`, of the subject `Computing`**
  (`docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md`, Decision 9): two tiles, the chart, where the micro-cores go
  (rows of the inspector's model), a sentence and a box a service, all from `InspectorView.Computing`. **A service's state is the report's on every refresh, and its
  button is wired in the change that gives it a press**: while `ComputingService.CanPress` is false, or the box has no
  handler, it is disabled with `Tip` as its tooltip (`Not installed yet.`, or a hold's reason such as
  `Fly a trip to a rock field first.`) and out of the Tab order. SIMULATE is `ShellActions.SimulationRequested` of the report's `Field`, the latest, and
  while one is open the same button is CLOSE SIMULATION, `ShellActions.SimulationClosed`. RESEARCH's SCAN FOR SITES executes `StartScan` and then
  gives up the focus, as SIMULATE's closing press does. **What a service has under way and what it last found (`Progress`, `Find`, `FindState`) stand under
  its button, each hidden while empty**: above it they would push the button from under the pointer, and shown empty they would change the panel of the
  publisher's demo, where the service is not installed. A chip, and the card's line, are lit by `ComputingService.IsLit` and never by `CanPress`: a scan
  at work cannot be pressed and is not faint.
- **A simulation is opened by `ShellActions.SimulationRequested`**
  (`docs/superpowers/specs/2026-12-27-trip-simulation-and-analysis-design.md`, Decisions 7, 11 and 12): null opens the
  setup as the player left it (a simulation's CHANGE CREW), a trip's id opens it on that trip's field, filled as flown
  (a trip's SIMULATE, and the computer's, which names the latest). `ShellRoot.OpenSimulation` puts the launch holoscreen over a `SimulationComposer` on `ModalLayer.Launch`
  and holds it where a launch's screen is held, so whatever closes one with its world closes the other; what the player
  set is a parked `SimulationSetup`, the world's. RUN SIMULATION closes it and hands the trip to the Missions panel
  (`MissionMonitorPanel.OpenSimulation`). In the log's `missions` list a row whose `TripRow.Simulate` is true carries
  `SIMULATE` after `REPLAY`, its target the trip's number after `simulate:`, which a replay's bare number never is;
  while `TripRow.SimulateBusy` it is the faint `SIMULATE · COMPUTER BUSY`, with no numbers, because they would rewrite the log every few ticks.
  The log compares `SimulationGate` too before it skips a snapshot, since micro-cores come and go with no event.
- **`ShellRoot` tells the kernel when a simulation opens and closes** (`docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md`,
  Decision 6). `OpenSimulation` executes the command first and shows nothing on a refusal; one already open is used again. **`CloseForgottenSimulation` is the only place
  that closes one**: every frame, before the snapshot is read, it closes one that is neither being set up nor playing on the parked `MissionMonitorModel`.
  So a new way out of a simulation has nothing to send, and must not send it: it only has to stop showing it.
- **The inspector builds an unbuilt slot itself** (U4,
  `docs/superpowers/specs/2026-10-11-playable-inspector-and-move-control-design.md`, on orders). It plans `ConstructionOrder.Request` through `ShellContext.PlanOrder`, renders
  `BuildQuote.For(OrderPlan, ...)` (its `Notes` are `WaitText.Warnings`, its refusal the planner's), and on
  a second press (BUILD, then CONFIRM BUILD) plans again and places it through `ShellActions.Execute(new
  PlaceOrder(plan))`; then the slot shows the card of `ConstructionProgress.ActiveOrder`, always open, in the button's place. Any other
  selection disarms it. **A room** (a built facility with a `Room`) shows STATUS from
  `ExecutorCondition.For(snapshot, catalog, id)` (whose `Cause` is `WaitText.For`, so the card and the
  inspector read one sentence), then `RoomControls` over `RoomReport`: a `ProgramButton` (`PROGRAM: F.A`, on the
  facility's card too; it parks the facility as a `PendingProgram` through
  `ShellActions.ProgramRequested` (`BotProgramRequested` is the same for a purpose's bots) and opens Programs on it, the one place a program is chosen), the program's text with
  the line that set the job marked `← LAST CHOICE`, JOB (`COMPONENTS 2 / 5`,
  whoever it is for; the product alone while a reactor has found no source), under it what a full run of the room's
  `Recipe` loses (`RecipeLoss.FullRun`: `FULL RUN 250 kg MATTER MIX → 50 kg · 200 kg LOST`, issue #98; hidden with no
  recipe, and for every factory recipe, which turns kilograms into pieces), WAIT in the colour of the STATUS row above it (`RoomControls.Refresh` is handed it and chooses none) with, under it, a button to what the wait names (`RoomReport.WaitSubject`, captioned by `Labels.WaitSubject`: `INSPECT {storage or facility}` selects it, `SHOW ORDERS` clears the selection to ORDERS, `GO TO LAUNCH PAD` is that command; hidden when the wait names nothing; issue #80), and between the two, in `StateWarn`, how to get a factory going that waits for a part nobody makes (`InspectorView.WayOut`), TIME shares (named by
  `WaitText.Time`, so a share holds the words of the wait line, and the one that counts two waits names both: NO POWER OR MICRO-CORES), NEEDED from `RoomReport.Needs` (always
  for a reactor, for a factory only when something is needed of it), and
  LOCAL STORAGE under them. **A pad's MISSION line** ends in the feed's own countdown, `SITE IN 0:16` or `HOME IN 1:58`
  (`TripClock.Countdown`), and its graph card's line is `Labels.CardLine`, which drops the site and what is aboard while
  the crew works a field so the kilograms landed are never cut. A program's text is one wrapping label per line, indented by a margin, because one label
  of the whole text asked for its longest line's width; **a Launch Pad** shows its program from `PadControls`. A facility that is no room (the extractor) shows its RUN and OUTPUT and
  LOCAL STORAGE, and nothing else. **A storage** lists
  HELD from `Presentation/HeldStock` (who holds it: a room's call, a delivery to a slot), which per item sums to the HELD figure beside
  the amount, and **the main hold has EJECT** (`EjectControls`): an item picker over everything it holds,
  Scrap included, an amount, and two presses, the first showing `500 kg MATTER MIX: GONE FOR GOOD` under CONFIRM EJECT, armed for that item and
  amount (`SubjectGate`): a change of either, by the player or by a refresh clamping the amount to what is left,
  disarms, and so does any change of selection or the EJECT being hidden; the stepper's top and unit are set again
  on a change of item from the last hold delivered, since a paused game delivers no snapshot;
  goods called and not loaded stay protected by the kernel, whose refusal the panel shows. The inspector's
  column scrolls vertically, because a room's controls above its storage outgrow the window. **It also prepares a bare slot** (unfinished vessel
  spec Decision 3; `InspectorModel.Slot.cs`). A bare
  slot reads STATUS, PURPOSE, HISTORY, PRICE and IN STORAGE, and PREPARE SPACE then CONFIRM PREPARE executes
  `PrepareSpace` and **orders nothing** (Decision 3, amended 2026-12-16: the inspector has no render path that
  sends a command); a preparing slot then shows its order's card (`SpacePreparation.Order`), or ORDER BULKHEADS for
  `SpacePreparation.RemainderRequest`, which is the player's second, separate press. Nothing is named by id: the material's noun is `Labels.Plural` / `CatalogWords.Pieces`
  over `snapshot.PreparationMaterial`. Because CONFIRM PREPARE orders nothing, preparing a slot before building
  Pad 1 leaves the opening Basic Metals free (`PreparingFirstTests`; the owner's choice in
  `docs/reviews/2026-12-16-unfinished-vessel-first-choices.md`). A reactor has no EMERGENCY SYNTHESIS button
  (`2026-12-18-reactor-program-design.md`, Decision 3): a player with no metal and no miner orders
  a miner on Robotics, and the reactor makes its metal from void dust by itself. **The side zone is a fixed width**
  (`ShellRoot.InspectorWidth`, 320, as its minimum; it is a column, `SideColumn`, of the inspector zone over the demo tracker's slot, which has no height outside a demo), because it is as wide as its content's minimum
  and the inspector once set it: a pad with a craft away stood wider than a factory, so each
  selection moved the graph's edge. So nothing in the inspector may ask for width: a row's value
  takes the rest of the row and wraps, a row's name keeps its width up to `NameMaxWidth` and is then
  cut with an ellipsis and a tooltip, and the title and the pad's readings wrap. A Launch Pad's
  standing is `StandingWords.Standing(condition, underWay)`: `Preparing launch`, `Craft away` or
  `Unloading` while its craft is under way, where its condition alone read Idle beside a mission
  line reading WORKING; the card and the inspector both read it.
- **A centre view can lend the side zone a panel of its own** (`ShellActions.SideLent` / `SideReclaimed`,
  `Zone.Lend` / `Reclaim`; Robotics is the one that does, issue #93). The lent panel is in no registry, so the
  zone's picker never offers it (it is hidden while lent) and `user://layout.json` never names it. A
  `Zone.Show` while lent only records the panel to put back, because `LayoutController.Apply` shows the centre
  before the side zone. The side zone opens while lent even when collapsed; `Ctrl+I` then toggles it for that
  visit only (`LayoutController`'s), and the player's own collapse is back on reclaim. Nothing about a
  lend is persisted. The view lends in `OnMount` and reclaims in `OnUnmount`, which `Zone.Show` calls on every
  view switch.
- **Production is ordered and orders are managed in the inspector** (`2026-12-22-facility-queues-design.md`); there is no
  Operations view. **MAKE** (`MakeControls`, over a parked `MakeHereModel`, which a demo jump drops):
  a factory or reactor shows a picker, QTY in whole runs, what the plan takes (an `Ingredient` a line, `IN STORAGE` or what it needs and whether it is being made or what the reactors lack, by `WaitText.Takes`; what its runs lose (`RecipeLoss.Total`, `1,000 kg LOST`); warnings, refusal), MAKE HERE, and under it **QUEUE**, the facility's tasks in the
  order they get material (`InspectorView.Queue`): an order as its card, and a task its program made as two set-in lines, `BY PROGRAM · NEEDS …` or
  `· NOW`, with nothing to press and never a `Button`. It stands above `RoomControls`. An order placed turns the button to QUEUING, disabled, for two real seconds
  (`_Process` runs only then) and outlines the new card. The amount box is not written while the player types in it, and a press
  takes an amount typed and not submitted. The box gives up the focus on Enter, an arrow, MAKE HERE and a change of facility, or Space would not pause. **ORDERS** is the inspector with nothing selected: every unfinished order in the vessel's one
  ranking; `ALL ORDERS` on the QUEUE heading clears the selection to reach it, and a new layout opens on it.
  **One card draws an order everywhere**, `OrderCards` (`OrderCardRest`: a facility's jobs, the status, or a slot's always
  open): place, name, progress, the slot it is for (`OrderRow.Slot`), and once pressed every job with its facility, UP, DOWN, HOLD or
  RELEASE, and CANCEL ORDER. One is open at a time; cards are recycled by order id; its head is no `Button`, or the rehearsal would
  find an order by a command's words. UP and DOWN go past the neighbour in the list shown (`OrderMoves.Past`). CANCEL ORDER is two
  presses (`SubjectGate` over the order and `OrderList.CancelScrapsARun`, with `OrderList.CancelCost` under them only when a
  run becomes Scrap), never red, and keeps its second press even when free, because the next card slides up under the pointer; it
  disarms on BACK, on closing the card, on UP, DOWN or HOLD, on a change of selection and when its answer changes. **While a refit's bot is
  away for it, HOLD and CANCEL ORDER are off with the kernel's reason** (`OrderRow.Locked`), and an armed cancel disarms. A refit's card is named by its bot, `HM-K8 · REFIT`. There is no
  priority, amend, move or reassign control: the player cancels and orders again.
- **The base graph's camera**
  is parked as a `GraphView` for a trip to another view and back, since
  `Zone.Show` frees the panel on every view change — and `BaseGraphFocus.OnMount` takes the parked one
  **and then calls `ApplyTransform()` again**, which is easy to leave out and is the only thing that
  writes the canvas's `Position` and `Scale`; `_Ready` has already run by then, with the resting
  camera. Session-lifetime state, deliberately not in `user://layout.json`. Alongside it,
  `FacilityArchetype.purpose` is a required one-sentence player-facing string in the catalog, read by
  both the inspector's PURPOSE row and the construction preview's capability line — content, never
  derived from `FacilityType`, so a fifth facility kind is a content edit and not a code change. See
  `docs/superpowers/specs/2026-09-13-vessel-construction-interface-design.md`.
- **`StageIcons` is the one table of which icon a stage is drawn with**, in `Dimenship.ShellModel` so a test can ask that every
  `RoomWait` has a row (`docs/superpowers/specs/2026-12-18-base-graph-icons-design.md`,
  Decision 1): a built facility (a pad with its craft away is `active`; a room by its own `RoomWait`; anything else by its
  standing), an unbuilt slot's `ConstructionPhase` (null for unplanned), and a room's time share. The cards
  and the inspector's STATUS both take their icon from it, so the base graph's cards and the inspector cannot draw one stage two ways. The cards show
  these icons without words; **the inspector is where every one appears beside its words** (STATUS, SETUP's output,
  WAIT and the TIME rows), so a player learns them there. `status/alert` is kept out of the table for issue #94.
