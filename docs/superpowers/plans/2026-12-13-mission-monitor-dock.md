# Mission Monitor Dock Implementation Plan

Status: Draft

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Move the mission animation from the demo's centre panel into a docked bottom panel, the Mission Monitor. It shows one feed per Launch Pad plus the event log: the featured feed is a wide scene, and the others are calm square cards. It works in every campaign.

**Architecture:**
- Two pure rules are built first, each with its tests: `PointOfInterest` in `Dimenship.Shell` (a card's crop) and `MissionMonitorModel` in `Dimenship.ShellModel` (which feeds exist, which one is featured, which results have been seen).
- The Godot side splits today's `MissionAnimation` into a reusable `MissionScene` control. The featured feed and each card draw through it, and a new console panel, `MissionMonitorPanel`, hosts them with the event log.
- The wide scenes, the demo's move onto the monitor and the real-time pacing follow as separate tasks.

**Tech Stack:** Godot 4.7.1 .NET, C#, .NET 8, NUnit 4.5.1.

**Spec:** `docs/superpowers/specs/2026-12-13-mission-monitor-dock-design.md`

## Why

The animation lives in the demo alone. It sits over the base graph and is timed for a trip of under a minute. The owner wants it to be watchable entertainment, docked where the event log is, for every craft away, and later to carry the mining simulation. The spec settles the layout, the featuring rules and the pacing. This plan builds the dock with today's art first (Tasks 1–4), so each later task changes only what is drawn, not where.

## Global Constraints

- Panel id `mission_monitor`, title `Missions`, `ZoneKind.Panel`. It is the console zone's new default. `event_log` stays registered and unrenamed.
- Cards are squares whose side is the monitor's content height, **at most 180 px** and **at least 96 px**, in one row at the right edge with `ShellPalette.SpaceMd` between them. Below 96 px a card drops its still and keeps only its text.
- The featured scene **fills its feed and follows the action; it is never letterboxed**. The console defaults to **about 250 px** tall at 1536x864.
- The featured scene keeps **at least 80% of its area** unobscured. Its overlays are a header line across the top, at most one thin bar at the bottom left, and a one-line event ticker at the bottom right. Each sits on a scrim strip.
- Card attention colours are `TextPrimary` (news not seen), `StateWarn` (waiting) and `StateFault` (trouble). Every colour comes from `ShellPalette`, and every type role from `ShellTheme` (CLAUDE.md).
- Feeds are ordered by pad declaration order, with the events feed always last. A pad is a scenario facility whose archetype carries `CraftHold`.
- The monitor features a feed on its own only for a new mission, and only while the featured feed is the events feed and the player did not choose it.
- Wide scenes use `viewBox="0 0 1600 300"` (16:3, the featured feed's shape at the default console height), side-on, with the dock at the left. The place names are kept. The 16:9 scenes are removed.
- The demo raises the console split to **about 40% of the window** while a demo trip is featured, and restores it when the trip lands.
- Real-time pacing outside the demo: a fly-out of `OutboundMs = 3000`, a return and unload of `ReturnMs = 3000`, and a cut-and-collect loop of `WorkLoopMs = 4000`. Elapsed time is a sum of `FrameClock.StepMs` and only advances while the driver is running.
- All monitor state lives on `ShellContext` for the session and is never saved. `Zone.Show` frees the panel on every switch.
- No `float` in `Dimenship.ShellModel` (CLAUDE.md). Rules there take and return integers.
- Line art stays inside the traceable subset. `EveryShippedLineArt_TracesWithNoWarnings` and `EveryShippedScene_HasASidecarCanvasEqualToItsSvgViewBox` must pass.
- Commit subjects follow CLAUDE.md (`feat:` plus a lowercase sentence about behaviour), with prose bodies and the session's attribution lines.
- Only one Godot process may run at a time. Back up and restore `%APPDATA%/Godot/app_userdata/Dimenship/layout.json` around every manual run of a non-demo game.

## Review Focus

1. **A save loaded with old finished missions.** Missions already finished at the model's first observation count as seen, so a loaded game does not open with stale cards. The test is in Task 2.
2. **A pad's mission finishes while the player is watching it.** The feed must not vanish under the viewer. It stays featured until the player features something else. The test is in Task 2.
3. **The console collapsed or dragged very short.** The cards shrink to 96 px, then lose their stills. The featured scene is a thin full-width slice that still holds the drone, with no negative sizes. Task 1's slice tests cover the frame, and a manual check at a 120 px console is in Task 4.
4. **A pad selected on the base graph that has no feed.** Nothing changes, and in particular the featured feed is not cleared. The test is in Task 2.
5. **Speed ×30 or a fast-forward across several sorties at once.** The paced drawing jumps to the newest sortie and never plays a stale one, and a slot shorter than its fly-out plus return falls back to the kernel's tick-locked moment. The test is in Task 7.

---

### Task 1: `PointOfInterest`, the window of a scene a viewer shows

**Files:**
- Create: `src/Dimenship.Shell/PointOfInterest.cs`
- Test: `tests/Dimenship.Shell.Tests/PointOfInterestTests.cs`

**Interfaces:**
- Produces: `public static (int X, int Y, int Width, int Height) PointOfInterest.Frame((int Width, int Height) canvas, (int X, int Y) focus, (int Width, int Height) shape)` returns the window to show, in canvas units.

Rules (spec Decisions 3 and 5):
- The window is the largest rectangle with `shape`'s aspect that fits inside `canvas`. Use integer arithmetic: if `shape.Width * canvas.Height >= canvas.Width * shape.Height`, the width is `canvas.Width` and the height is `canvas.Width * shape.Height / shape.Width`; otherwise the height is `canvas.Height`. A zero `shape` dimension answers the whole canvas.
- The window is then centred on `focus` and moved inside the canvas.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void ASquare_IsTheSceneHeight_CentredOnTheFocus() =>
    Assert.That(PointOfInterest.Frame((1600, 400), (800, 200), (180, 180)), Is.EqualTo((600, 0, 400, 400)));
[Test] public void ASquareNearAnEdge_IsMovedInsideTheCanvas() =>
    Assert.That(PointOfInterest.Frame((1600, 400), (1590, 10), (96, 96)), Is.EqualTo((1200, 0, 400, 400)));
[Test] public void AShapeTallerThanTheScene_IsTheWholeHeight_AndPans() =>
    Assert.That(PointOfInterest.Frame((1600, 400), (300, 200), (870, 250)), Is.EqualTo((0, 0, 1392, 400)));
[Test] public void AShapeWiderThanTheScene_IsAFullWidthSlice_AroundTheFocus() =>
    Assert.That(PointOfInterest.Frame((1600, 400), (820, 178), (870, 110)), Is.EqualTo((0, 77, 1600, 202)));
[Test] public void ASliceNearTheBottom_IsMovedInsideTheCanvas() =>
    Assert.That(PointOfInterest.Frame((1600, 400), (820, 390), (870, 110)), Is.EqualTo((0, 198, 1600, 202)));
[Test] public void AnEmptyShape_IsTheWholeCanvas() =>
    Assert.That(PointOfInterest.Frame((1600, 400), (820, 178), (0, 110)), Is.EqualTo((0, 0, 1600, 400)));
```

- [ ] **Step 2: Run them and confirm they fail**

Run: `dotnet test tests/Dimenship.Shell.Tests --filter PointOfInterestTests`
Expected: a compile failure, because `PointOfInterest` does not exist.

- [ ] **Step 3: Implement `PointOfInterest.Frame`**

Give it a doc comment saying why it is a rule here and not in the view: a camera that jumps or slides off the canvas is a bug no screenshot catches (spec Decision 5). It also says why it never letterboxes: the owner's mock showed a fitted scene using a third of the feed.

- [ ] **Step 4: Run them and confirm they pass**

Run: `dotnet test tests/Dimenship.Shell.Tests`
Expected: all pass.

- [ ] **Step 5: Commit** with the subject `feat: a viewer frames the part of a scene where the action is`.

---

### Task 2: `MissionMonitorModel`: feeds, featuring and seen results

**Files:**
- Create: `src/Dimenship.ShellModel/Missions/MissionMonitorModel.cs`
- Test: `tests/Dimenship.ShellModel.Tests/MissionMonitorModelTests.cs`

**Interfaces:**
- Consumes: `PadMissions.For(WorldSnapshot, ExecutorId)` (Core), and `MissionState` with `Id`, `Dock` and `Phase`.
- Produces:
  - `public readonly record struct FeedKey(ExecutorId? Pad)` with `public static FeedKey Events => new(null)` and `public bool IsEvents => Pad is null`.
  - `public enum FeedAttention { None, News, Waiting, Trouble }`
  - `public sealed record MonitorFeed(FeedKey Key, MissionState? Mission, FeedAttention Attention)`. `Mission` is the one under way, else the last finished, and is null for the events feed.
  - `public sealed class MissionMonitorModel` with:
    - `MissionMonitorModel(IReadOnlyList<ExecutorId> pads)`
    - `static IReadOnlyList<ExecutorId> PadsOf(ContentCatalog catalog, Scenario scenario)`: the facilities whose archetype has `CraftHold`, in declaration order.
    - `void Observe(WorldSnapshot snapshot)`
    - `void Choose(FeedKey key)`: the player featured a card.
    - `void Select(ExecutorId pad)`: the player selected a pad elsewhere. It features that pad's feed as chosen if the pad has one, and otherwise does nothing.
    - `IReadOnlyList<MonitorFeed> Feeds` (pads, then events), `FeedKey Featured` and `bool FeaturedChosen`.

Rules (spec Decisions 2 and 6):
- A pad's feed exists while its `PadMissions` has a mission under way, or a last finished mission not yet seen, or **the feed is featured and has a last finished mission**.
- A finished mission is seen once it is observed while its pad is featured. A mission already finished at the first `Observe` counts as seen.
- A mission is new on the first `Observe` that sees its id under way. A new mission is featured (not chosen) only if `Featured.IsEvents && !FeaturedChosen`.
- If the featured pad's feed no longer exists, featuring falls back to `FeedKey.Events`, not chosen.
- Attention:
  - `Trouble` for `MissionPhase.Lost`;
  - `Waiting` for a mission seen in `Unloading` on two consecutive observations at different ticks (the return did not fit);
  - `News` for a finished mission not yet seen;
  - otherwise `None`.

  The featured feed's attention is always `None`.
- The model starts on `FeedKey.Events`, not chosen.

- [ ] **Step 1: Write the failing tests.** Each drives a real engine on the shipped vessel. Use `FastForwardTests`' route to a pad that is loaded and ready, factored into a shared helper `Missions.LaunchFromDockA(Vessel)`, so the launch is one call.
  - `OnANewVessel_ThereIsOnlyTheEventsFeed_AndItIsFeatured`: `Feeds` is `[Events]`, `Featured == FeedKey.Events` and `FeaturedChosen` is false.
  - `PadsOf_TheShippedVessel_IsDockAThenDockB`: the result equals `[dock_a, dock_b]`.
  - `ALaunch_AddsThePadsFeed_BeforeTheEventsFeed_AndFeaturesIt`: `Feeds.Select(f => f.Key)` equals `[Pad(dock_a), Events]` and `Featured == Pad(dock_a)`.
  - `ALaunch_DoesNotTakeTheMainSpace_FromAnEventsFeedThePlayerChose`: `Choose(Events)` before the launch leaves `Featured == Events`, and dock_a's feed has `Attention == None` while under way.
  - `ALaunch_NeverSwapsOutAWatchedMission`: dock_a is featured and chosen, a second launch from dock_b follows, and `Featured` is still dock_a.
  - `AMissionThatLandsWhileFeatured_KeepsItsFeed_UntilThePlayerMovesAway`: advance until `Delivered`. The feed exists. After `Choose(Events)` it is gone.
  - `AMissionThatLandsUnwatched_ShowsNews_UntilFeatured`: `Attention == News`, then after `Choose(Pad)` and one `Observe` it is `None`. After `Choose(Events)` the feed is gone.
  - `MissionsFinishedBeforeTheFirstObservation_AreSeen`: a fresh model on a world whose dock_a mission is already `Delivered` has only the events feed.
  - `SelectingAPadWithNoFeed_ChangesNothing`: `Featured` and `FeaturedChosen` are unchanged.
  - `SelectingAPadWithAFeed_FeaturesItAsChosen`.

- [ ] **Step 2: Run them and confirm they fail**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter MissionMonitorModelTests`
Expected: a compile failure.

- [ ] **Step 3: Implement the model.** Its doc comment must say:
  - it is session state that the panel parks on `ShellContext`, because `Zone.Show` frees the panel;
  - it observes only while the panel is mounted, which is enough, because "new" and "seen" are judged from what it sees on its next mount;
  - it has no clock.

- [ ] **Step 4: Run the suite**

Run: `dotnet test tests/Dimenship.ShellModel.Tests`
Expected: all pass.

- [ ] **Step 5: Commit** with the subject `feat: the mission monitor knows which feeds exist and which one the player is watching`.

---

### Task 3: `MissionScene`, one scene drawer for the feed and the cards

**Files:**
- Create: `dimenship/scripts/ui/missions/MissionScene.cs` (and its `.cs.uid`, from `--headless --import`)
- Modify: `dimenship/scripts/ui/missions/MissionAnimation.cs`. The stage, `LaserArt`, glyphs, `Marks`, `AlarmRing`, `Bind`, the trace in `_Process` and the actor placement in `Present` all move into `MissionScene`. `MissionAnimation` keeps its header and meter and hosts one `MissionScene`.

**Interfaces:**
- Produces: `public sealed partial class MissionScene : Control` with:
  - `void Bind(StratumDefinition site, MissionTimeline timeline)`: unchanged in meaning, restarting the 600 ms trace.
  - `void Present(MissionState mission, TripMoment moment)`: draws the actors at `StagePose.At(moment, timeline)`. The caller computes the moment, which is what lets Task 7 pass a paced one.
  - `(int X, int Y)? Focus { get; }`: the canvas position of the bot if it is on the scene, else the craft, else the place `dock`, else `landing`.
  - `(int X, int Y, int Width, int Height)? Crop { get; set; }`: the window shown, in canvas units, stretched to the control's rect (its aspect matches the control's, by `PointOfInterest.Frame`). Null means the whole canvas, which is today's demo panel, sized to the scene's aspect.
  - `bool Traced { get; set; } = true`: when false, `Bind` shows the scene whole at once, for cards.
  - `string? Problem { get; }` and `event Action? ProblemFound`, forwarded from `LaserArt`.
- `MissionAnimation.Present(mission, tick, permille)` keeps its signature. It computes `TripClock.Of(...)` and hands the moment to its scene.

- [ ] **Step 1: Do the refactor.** The demo must play exactly as before; no behaviour changes here.

- [ ] **Step 2: Build**

Run: `dotnet build dimenship/Dimenship.csproj`
Expected: 0 warnings and 0 errors.

- [ ] **Step 3: Rehearse the demo at 1920x1080** (see CLAUDE.md for the command).
Expected: exit 0 and CLEAN. The two trips show in the screenshots as before (play-harness `shot` on beat `rift`).

- [ ] **Step 4: Commit** with the subject `refactor: a mission scene is a control the animation hosts, so more than one can draw`.

---

### Task 4: The Missions panel in the console

**Files:**
- Create:
  - `dimenship/scripts/ui/missions/MissionMonitorPanel.cs` (a `PanelBase`)
  - `dimenship/scripts/ui/missions/MissionFeedView.cs` (the featured feed: a `MissionScene` plus overlays)
  - `dimenship/scripts/ui/missions/MissionCard.cs` (a square card)
  - their `.uid` files
- Modify:
  - `dimenship/scripts/ui/ShellRoot.cs`: register the panel and make `SelectionChanged` also `_console.Deliver(_lastSnapshot)`. In `Defaults`, set `ConsolePanel = MissionMonitorId` and change `ConsoleSplitOffset` so the console is about 250 px tall at 1536x864 (from about 140). Measure it in the screenshot in Step 3, because the offset's meaning comes from the `VSplitContainer` and not from this plan.
  - `dimenship/scripts/ui/ShellContext.cs`: add `MissionMonitorModel? MissionMonitor { get; set; }` and `Func<int> TickPhasePermille { get; init; }`, the latter bound to the same expression as `DemoPorts`.
  - `CLAUDE.md`: the `scripts/ui/missions/` layout line, plus a bullet under *The Godot shell* describing the monitor.

**Interfaces:**
- Consumes:
  - Task 2's `MissionMonitorModel`, `FeedKey`, `MonitorFeed` and `FeedAttention`.
  - Task 3's `MissionScene`.
  - Task 1's `PointOfInterest.Frame`.
  - `DemoTimelines.For(site, program, work)` for the timeline. The program comes from `ShellContext.Programs`' Archive Retrieval draft through `MissionDraftBridge.ToMission`, else `ArchiveRetrieval.Preset`, the rule `BuildDemoPorts` uses, moved into one `ShellContext` method `MissionProgram ArchiveProgram()` that both call.
  - `TripHeader.Word` and `TripHeader.Sortie`, and `MissionSorties.Of`.
- Produces:
  - `public static readonly PanelId MissionMonitorId = new("mission_monitor")` on `ShellRoot`.
  - `MissionMonitorPanel.FeaturedTrip`: a `bool` that is true while a pad feed with a mission under way is featured. Task 6 reads it.
  - `public event Action<FeedKey>? MissionMonitorPanel.FeaturedChanged`.

Layout and behaviour (spec Decisions 1, 3, 4 and 6):
- An `HBoxContainer`: the `MissionFeedView` with `ExpandFill`, then one `MissionCard` per non-featured feed.
- When the events feed is featured, the main space hosts an `EventLogPanel` (constructed directly, with `OnMount(context)` called). When it is a card, the card shows the count of events since it was last featured and the latest event's line, coloured by `Conditions.Colour`.
- The featured view's overlays sit on scrim strips (`ShellPalette.BgGlassDeep`):
  - header: `PAD 1 · SHALLOW RIFT · WORKING · SORTIE 2/4`, then the time until the craft is home as a `Value`;
  - bar: cargo landed of the site's amount, from `MissionState.Work`;
  - ticker: the latest event naming this pad.

  Their combined height is at most 20% of the view.
- Card size: `side = clamp(contentHeight, 96, 180)`. If the cards with their gaps would take more than 40% of the panel's width, `side` shrinks to fit, down to 96. Below 96 a card hides its scene and keeps its text.
- The featured scene fills the view with no letterbox. Its target is `PointOfInterest.Frame(canvas, scene.Focus, (viewWidth, viewHeight))`. The camera eases toward the target, closing 1 - 0.5^(StepMs / 120) of the gap per frame, using `FrameClock.StepMs`. It snaps on a new `Bind`.
- A card is a `MissionScene` with `Traced = false` and `Crop = PointOfInterest.Frame(canvas, scene.Focus, (side, side))`. It is presented only when its standing (mission id, phase, sortie and attention) differs from the last it drew. Under the still sit the phase word and a thin progress bar, with the attention mark in the corner.
- Clicking a card calls `model.Choose(key)`. For a pad it also calls `ShellActions.SelectionChanged(new GraphSelection(GraphNodeKind.Executor, pad.Value))`.
- `OnSnapshot`:
  1. If `context.CurrentSelection` changed since the last read and names a pad, call `model.Select`.
  2. Call `model.Observe(snapshot)`.
  3. Rebuild the card row only when the feed keys change.
- `_Process` presents the featured scene each frame with `TripClock.Of(mission, site, tick, context.TickPhasePermille())`.

- [ ] **Step 1: Build the panel and wire it.**

- [ ] **Step 2: Build**

Run: `dotnet build dimenship/Dimenship.csproj`
Expected: 0 warnings.

- [ ] **Step 3: Play a Free play campaign with the play harness at 1536x864.** Back up `layout.json` first. Build Launch Pad 1, then LOAD and LAUNCH.
Expected in screenshots:
  - the console is about 250 px tall on a fresh layout;
  - the Missions panel shows the Rift scene featured, filling its width with no letterbox, with the events feed as a card;
  - over one sortie, the camera pans with the drone;
  - clicking the card features the log, and the pad's card shows a still of the drone;
  - selecting Launch Pad 1 on the graph features it again;
  - after landing, the card marks News until featured.

  Drag the console down to 120 px: the cards shrink, and the scene becomes a full-width slice around the drone, with no error in the log. Then restore `layout.json`.

- [ ] **Step 4: Run all four suites**

Run: `dotnet test DimenshipGame.sln`
Expected: all pass.

- [ ] **Step 5: Commit** with the subject `feat: the console shows every craft away in a missions panel, featured or as a card`.

---

### Task 5: Wide scenes

**Files:**
- Modify:
  - `dimenship/assets/missions/scenes/shallow_rift.svg` and `.json`
  - `dimenship/assets/missions/scenes/native_archive.svg` and `.json`
  - `tests/Dimenship.ShellModel.Tests/SceneArtTests.cs`: in `EveryShippedScene_IsOnTheSharedCanvas`, `(1200, 720)` becomes `(1600, 300)`.
- Delete: nothing beyond the old drawings' contents. The files are redrawn in place.

What to draw (spec Decision 8). The strip is **wide and thin**, the owner's direction: everything happens in a band 300 units high, so the action reads left to right and not up and down.
- Each scene is side-on, with the dock at the left, `approach` above the left edge and `landing` at the craft's station. Leave the top 40 units and the bottom 40 units quiet (no place, no detail that matters): the feed's header and its bar and ticker sit over them.
- Check the actors' sizes against the thinner canvas. If the craft (`MissionScene.CraftCanvas`, 128 units) or the bot glyph would fill too much of a 300-unit height, scale them down in `MissionScene` by one named constant per actor. The glyph files stay on their squares, so `EveryGlyph_IsDrawnOnTheSquareItsActorStandsIn` still holds.
- **Rift:** six rocks spread along the strip to the right, each with its `stand_k` on the dock-facing side, and a straight leg from `dock` to each stand that crosses no other rock.
- **Archive:** `archive`, `record_shelf`, `patrol_post` and `patrol_watch` left to right, with the corridor along the bottom.
- Keep the place names and the root `fill="none" stroke="#ffffff"`. Stay inside the traceable subset.
- Update each sidecar's `notes` to describe the new placement.

- [ ] **Step 1: Change the canvas test, and confirm it fails**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter SceneArtTests`
Expected: FAIL on `EveryShippedScene_IsOnTheSharedCanvas`.

- [ ] **Step 2: Redraw both scenes and their sidecars.**

- [ ] **Step 3: Run the scene, tracing and facing tests**

Run: `dotnet test tests/Dimenship.ShellModel.Tests` and `dotnet test tests/Dimenship.Shell.Tests`
Expected: all pass. This includes `EveryPlaceATimelineNames_IsPlacedInItsScene`, `EveryShippedLineArt_TracesWithNoWarnings` and `MinerFacingTests`.

- [ ] **Step 4: Import, then shoot both scenes in the monitor** (a Free play launch to the Rift, and the demo's archive beat). Confirm by eye that the actors stand on the drawing, that at the default console height the whole strip shows, uncropped, edge to edge, and that the header and the bar sit over quiet parts of it.

- [ ] **Step 5: Commit** with the subject `feat: the mission scenes are drawn wide and side-on, dock at the left`.

---

### Task 6: The demo plays its trips in the monitor

**Files:**
- Modify:
  - `dimenship/scripts/ui/demo/DemoOverlay.cs`:
    - remove `_animation`, `PlaceTrip`, `TripMaxWidth` and `TripWidthPermille`, and the `Present` call in `_Process`;
    - keep `RunTrip` once per new mission id;
    - `Glance.TripShown` reads a new `DemoPorts.TripFeatured`.
  - `dimenship/scripts/ui/demo/DemoPorts.cs`: add `Func<bool> TripFeatured` and `Action<bool> RaiseConsole`.
  - `dimenship/scripts/ui/ShellRoot.cs`:
    - a demo shell opens with the console on the Missions panel (Defaults already do this);
    - bind `TripFeatured` to the mounted `MissionMonitorPanel.FeaturedTrip`;
    - `RaiseConsole(true)` sets `_consoleSplit.SplitOffset` so the console is 40% of the window, and `RaiseConsole(false)` restores the offset it replaced. It never persists, as a demo never saves the layout.
  - `dimenship/scripts/ui/missions/MissionAnimation.cs`: delete it if nothing references it after this task, along with its `.uid`.
  - `CLAUDE.md`: the bullets that describe the demo's `MissionAnimation` centre panel (*The DEMO entry…*, and the Plan 5 paragraphs) now describe the monitor and the raised console. Its campaign rule changes too: a campaign launch shows its trip.

**Interfaces:**
- Consumes: Task 4's `MissionMonitorPanel.FeaturedTrip` and `FeaturedChanged`.
- The overlay calls `RaiseConsole(true)` on the snapshot that first picks a new demo mission id, and `RaiseConsole(false)` when that mission leaves `IsUnderWay`, on a jump, and on `Finish`.

- [ ] **Step 1: Make the changes.**

- [ ] **Step 2: Build, then run the ShellModel suite** (the rehearsal rules read `TripShown`)

Run: `dotnet build dimenship/Dimenship.csproj && dotnet test tests/Dimenship.ShellModel.Tests`
Expected: 0 warnings, and all pass.

- [ ] **Step 3: Rehearse at 1920x1080, then at 1280x720.**
Expected: exit 0 and CLEAN at both sizes, with the total within 0:30 of 4:29. Only the known console lines appear (the `gui_is_dragging` error, and the RID leaks and resource line at exit).

- [ ] **Step 4: Play the demo to the Rift and archive beats, and take screenshots at 1536x864 and 1280x720.**
Expected: the console is raised during each trip with the scene large, the tracker does not cover the scene, and the console drops back on landing.

- [ ] **Step 5: Commit** with the subject `feat: the demo's trips play in the mission monitor, raised for the audience`.

---

### Task 7: Real-time pacing outside the demo

**Files:**
- Create:
  - `src/Dimenship.ShellModel/Missions/PacedSortie.cs`
  - `tests/Dimenship.ShellModel.Tests/PacedSortieTests.cs`
- Modify:
  - `dimenship/scripts/ui/missions/MissionFeedView.cs`: outside a demo, pass a paced moment.
  - `ShellContext`: `Func<int> MsPerTick`, which is `1000 / driver.Speed`, or 0 when paused.
  - `docs/superpowers/specs/2026-12-13-mission-monitor-dock-design.md`: set `Status: Built` and add a *Decided in building* section listing this plan's rulings.
  - This plan: set `Status: Built`.

**Interfaces:**
- Consumes: `SiteWork.SlotStart(int)`, `SiteWork.SortieAt(int)`, `MissionTimeline.Bot` and `TimelineEventKind`.
- Produces: `public static TripMoment PacedSortie.Moment(TripMoment kernel, SiteWork work, MissionTimeline timeline, long msInSortie, int msPerTick)`.
  - The caller resets `msInSortie` to 0 whenever `work.SortieAt(kernel.PhasePermille)` changes, and adds `FrameClock.StepMs` only while running.

Rules (spec Decision 7):
- A moment outside `Working`, a timed site (`work.Sorties == 0`) or `msPerTick == 0` returns `kernel` unchanged.
- **Ruling: the archive stays tick-locked everywhere.** Its walk is anchored to the patrol, and pacing it would break the alarm's timing.
- Let `k = work.SortieAt(kernel.PhasePermille)`, which is 0-based. Its slot is `[SlotStart(k), SlotStart(k+1))`, holding the slot's five bot events: Fly out, Cut, Collect, Fly back, Unload.
- Real milliseconds left in the slot are `remainingMs = (SlotStart(k+1) - kernel.PhasePermille) * work.WorkTicks * msPerTick / 1000`.
- If the slot's whole length in real ms is under `OutboundMs + ReturnMs`, return `kernel`.
- Otherwise:
  - while `msInSortie < OutboundMs`, draw the Fly-out span at `msInSortie / OutboundMs`;
  - else while `remainingMs < ReturnMs`, draw the span from Fly-back start to Unload end at `1 - remainingMs / ReturnMs`;
  - else draw within the span from Cut start to Collect end at `((msInSortie - OutboundMs) % WorkLoopMs) / WorkLoopMs`.
- The returned moment keeps the kernel's `Phase` and `TripPermille`. Only `PhasePermille` changes.
- **Ruling: the spec's beats are these spans.** The return and unload are the sortie's beat. The departure and the landing stay the kernel's `Preparing`, `Outbound` and `Inbound` moments, which already move the craft and do not crawl, since only the craft moves. The alarm is the archive's, which stays tick-locked. No beat is queued, so none can play stale.

- [ ] **Step 1: Write the failing tests** against `DemoTimelines.Rift(work)` for the shipped Rift (4 sorties of 40 ticks):
  - `OutsideWorking_TheKernelsMomentIsDrawn` (Outbound, Inbound, Preparing).
  - `AtTheArchive_TheKernelsMomentIsDrawn`.
  - `WhilePaused_TheKernelsMomentIsDrawn` (`msPerTick` 0).
  - `AtTheStartOfASortie_TheDroneFliesOut`: at ×1, the drawn moment falls inside sortie 0's Fly span at `msInSortie` 1500.
  - `MidSortie_TheDroneLoopsOverItsWork`: at ×1 and `msInSortie` 10000, the drawn moment is inside sortie 0's Cut-to-Collect span, and `msInSortie` 10000 and 14000 draw the same moment.
  - `InTheLastSecondsOfASortie_TheDroneReturnsAndUnloads`: with `remainingMs` 1500, the moment is inside the Fly-back-to-Unload span.
  - `AtThirtyTimes_ASortieTooShortToPace_IsTheKernelsMoment`: at `msPerTick` 33, a 40-tick slot is 1320 ms, under 6000, so `kernel` is returned.
  - `TheDrawnMoment_NeverLeavesTheKernelsSortie`: sample every kernel permille from 0 to 1000 at ×1 and ×5 with `msInSortie` from 0 to 60000 in steps of 500, and assert `work.SortieAt(drawn.PhasePermille) == work.SortieAt(kernel.PhasePermille)`.

- [ ] **Step 2: Run them and confirm they fail**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter PacedSortieTests`
Expected: a compile failure.

- [ ] **Step 3: Implement `PacedSortie.Moment`** with the constants `OutboundMs = 3000`, `ReturnMs = 3000` and `WorkLoopMs = 4000`. Integers only.

- [ ] **Step 4: Run them and confirm they pass, then run all suites**

Run: `dotnet test DimenshipGame.sln`
Expected: all pass.

- [ ] **Step 5: Wire it into `MissionFeedView`** (campaign trips only; a demo shell passes the kernel moment). Then play a Free play Rift trip at ×1, and watch one sortie in screenshots at 1 s, 8 s and 38 s into it.
Expected: flying out, cutting, then returning.

- [ ] **Step 6: Commit** with the subject `feat: a craft away in a campaign moves in real seconds, whatever its trip's length`, together with the spec and plan status changes.
