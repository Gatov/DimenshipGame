# The Trip Camera Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built. The demo rehearsed clean with it, 2026-12-31. The Medium and Slow tests and `replay-diff.sh` are owed.

**Goal:** a trip's feed keeps every bot and drone in frame with a camera that opens on arrival and only ever widens, and a pad's card shows the whole trip.

**Architecture:** the frame is pure integer arithmetic in `Dimenship.Shell` (`TripFrame`). `TripCamera` in `Dimenship.ShellModel` says what it has to hold, tick by tick,
from the past alone. `FrameEase` moves the picture there on frame time. The Godot side only draws: `MissionScene` learns to scale without a layout, the feed eases to the
frame, and the card takes it whole.

**Tech Stack:** C# / .NET 8, NUnit 4.5.1, Godot 4.7.1.

**Spec:** `docs/superpowers/specs/2026-12-31-trip-camera-design.md`

## Why

The camera follows one bot in a window of one size, so miners are cropped, fights are tiny, and a card shows a slice of the craft.

## Global Constraints

- Branch `claude/trip-camera` off `master`. Nothing is pushed without the owner's word. Merged only if the demo is rehearsed cleanly by 11 January 2027, else after PGC.
- Nothing in `src/Dimenship.Core` changes. No tick after the one on screen is ever read (Decision 5).
- Numbers: margin on arrival **24** units; widen when nearer than **20** to an edge of the clear part, until **24** further in; at most **2×** the arrival height; clear part of a feed is all but
  **100‰** at the top and **100‰** at the bottom; ease half-life **320 ms** or **1.6 ticks**, the lesser; a jump is more than **5 ticks**; card redrawn every **1500 ms**; weights at least **9 px**.
- The corridor (`_art.Ghost`), its card, and the launch screen's pictures look as they do today.
- Quick tests only: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow&TestCategory!=Medium"` ("**the quick tests**"). `Medium`, `Slow` and `replay-diff.sh` are parked.
- One Godot at a time. `GODOT` is the console exe of 4.7.1. Build the game before running it: `dotnet build dimenship/Dimenship.csproj`.
- XML comments say why and name the failure they prevent. New `.cs` files under `dimenship/` are committed with their `.uid`.
- Every commit ends with `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.

## Review Focus

1. The console is dragged in the middle of a trip or of an ease: the picture has the new shape in the same frame, nothing is stretched, and the frame still holds what it held. (Tasks 3 and 6)
2. A replay is scrubbed back before arrival: the station frame returns, and nothing about the field shows in it. (Task 3)
3. A feed is opened in the middle of a trip, or the demo jumps: the picture is there at once, with no zoom from somewhere else. (Task 4)
4. The console is dragged to almost nothing, or a view has no size yet: no division by zero and no window of nothing. (Task 2)
5. The game is paused just as the craft arrives, or as the frame widens: the ease still finishes. (Task 4)

## Files

| File | Responsibility |
|---|---|
| `src/Dimenship.Shell/TripFrame.cs` (new) | `FrameBox`, `FrameShape`, and the two rules: the window that holds a box, and that window widened |
| `src/Dimenship.Shell/FrameEase.cs` (new) | `FrameView`, and the ease from one to the next |
| `src/Dimenship.Shell/SceneFit.cs` (new) | How scene units land in pixels, unrounded |
| `src/Dimenship.ShellModel/Missions/TripCamera.cs` (new) | What each tick asks to be held, and the frame at a tick |
| `dimenship/scripts/ui/missions/MissionScene*.cs` | Draws at any scale; owns the bound trip's `TripCamera`; the pick's brackets; a card's simple marks |
| `dimenship/scripts/ui/missions/MissionFeedView.cs` | Eases to the frame for a field's trip; keeps `Follow` / `Hold` for the corridor |
| `dimenship/scripts/ui/missions/MissionCard.cs` | Its frame, and when it is drawn again |
| `dimenship/scripts/rehearsal/TripStills.cs` | Stills of any site |

---

### Task 1: Stills of any site, and how trips look today

**Files:**
- Modify: `dimenship/scripts/rehearsal/TripStills.cs`, and the line on it in `dimenship/scripts/ui/missions/CLAUDE.md`
- Commit with it: this plan and the spec

**Interfaces — produces:** `--trip-stills DIR [SITE] [EVERY [FROM TO [HEIGHT]]]`. The word after `DIR` is a site if it is not a number; with none it is `native_day_behind`, as now.

- [ ] **Step 1:** `git switch -c claude/trip-camera`, then commit the spec and this plan: `docs: a trip's camera keeps everyone in frame, designed and planned`.
- [ ] **Step 2:** For a site with a field, fly it with two bots on seed 1: `FieldRun.Of(site, dock, crew, catalog, seed)`, the crew being the basic set of the site's purpose on `hauler` with the catalog's
  first program for that purpose, `dock` the archetype `mission_dock` (`Runs` and `Fights` in the ShellModel tests do the same). The `MissionState` carries `FieldSeed` always, and `Run` only from `Working` on, as the snapshot does.
  Its moments are the ones the corridor has, with `Outbound` 500 and 900 before the work.
- [ ] **Step 3:** Draw the card with a real `MissionCard` at 180 square, through `SetSide` and `Show(new MonitorFeed(new FeedKey(dock), mission, FeedAttention.None), tick)`, in place of the bare `MissionScene`.
- [ ] **Step 4:** Save today's look, each into its own folder under `build/stills/before/`: `shallow_rift`, `ship_wreck`, `lost_freighter`, `native_day_behind`, with `50 0 1000 380`:
  `"$GODOT" --path dimenship -- --trip-stills C:/DEV/DimenshipGame/build/stills/before/shallow_rift shallow_rift 50 0 1000 380`. Expected: a line `N stills in …`, and pictures of a feed over a card.
- [ ] **Step 5:** Commit: `feat: the trip stills draw a mining trip and a fight`.

### Task 2: The window that holds a box, and widens

**Files:**
- Create: `src/Dimenship.Shell/TripFrame.cs`
- Test: `tests/Dimenship.Shell.Tests/TripFrameTests.cs`

**Interfaces — produces:**
```csharp
public readonly record struct FrameBox(int Left, int Top, int Right, int Bottom)
{
    public static FrameBox About((int X, int Y) at, int reach);
    public FrameBox Grown(int by);
    public FrameBox With(FrameBox other);          // the smallest box over both
}
/// The view's size in pixels, and how much of its height is covered at the top and the bottom, in permille.
public readonly record struct FrameShape(int Width, int Height, int CoveredTop, int CoveredBottom);

public static class TripFrame
{
    public const int Margin = 24, EdgeMargin = 20, Step = 24, MostTimes = 2;
    public static (int X, int Y, int Width, int Height) Holding(FrameBox held, FrameShape shape, (int Width, int Height) canvas);
    public static (int X, int Y, int Width, int Height) Widened(
        (int X, int Y, int Width, int Height) window, IReadOnlyList<(int X, int Y)> fliers, FrameShape shape, (int Width, int Height) canvas, int mostHeight);
    public static FrameBox Clear((int X, int Y, int Width, int Height) window, FrameShape shape);   // the part no strip covers
}
```

`Holding`: the least height whose clear part holds `held` in both directions, the width in the view's shape and rounded up. Up and down, `held` is centred in the clear part, and the window may leave the canvas. Sideways
the window is centred on `held`, then moved inside the canvas, or to the canvas's left edge (`X = 0`) when it is wider than the canvas; last, moved the least that makes it hold `held`. That last step wins.

`Widened`: a flier is its centre, as in the runs the spec's numbers were measured on. For each in order that is nearer than `EdgeMargin` to a side of `Clear(window)`, or past it, the window becomes `Holding(Clear(window).With(FrameBox.About(flier, EdgeMargin + Step)))`, unless that is taller than `mostHeight`, and then the flier is let go.

- [ ] **Step 1: Write the failing tests**

```csharp
private static readonly (int, int) Canvas = (1600, 300);
private static readonly FrameShape Demo = new(1395, 380, 100, 100), Console = new(957, 185, 100, 100), Card = new(180, 180, 110, 170);

[Test] public void TheStation_IsHeldWithNoRoomToSpare_AtTheDrawingsLeftEdge()
{
    var window = TripFrame.Holding(new FrameBox(62, 62, 238, 238), Demo, Canvas);
    Assert.That(window.Height, Is.InRange(220, 222));
    Assert.That(window.X, Is.Zero);
    Assert.That(Holds(TripFrame.Clear(window, Demo), new FrameBox(62, 62, 238, 238)));
}
[Test] public void WhatIsHeld_IsInTheClearPart_InEveryShape()          // Demo, Console, Card, (300, 900) x boxes at each corner of the canvas, some past it
[Test] public void AWindowWiderThanTheDrawing_KeepsTheDrawingsLeftEdge() // Console, box (62, -60, 600, 360): X == 0, Width > 1600
[Test] public void WhatStandsPastTheLeftEdge_IsHeldAllTheSame()          // box Left = -100: X <= -100
[Test] public void ACard_ReachesPastTheTopAndBottomOfTheDrawing()        // Card, box (62, 62, 564, 238): Y < 0, Y + Height > 300
[Test] public void AFlierWellInside_ChangesNothing()                     // Widened(...) returns the same window
[Test] public void AFlierNearAnEdge_IsHeldFortyFourUnitsIn_AndNothingIsLost()
    // for a flier 5 units inside each of the four edges of Clear: Holds(Clear(new), FrameBox.About(flier, 44)) and Holds(Clear(new), Clear(old))
[Test] public void AFlierPastTheLimit_IsLetGo_AndTheNextIsStillHeld()    // fliers { at (5000, 150), 5 units inside the top }, mostHeight = 2 x: the first ignored, the second held
[TestCase(0, 185)] [TestCase(957, 0)] [TestCase(0, 0)]
public void AViewWithNoSize_IsTheWholeDrawing(int width, int height)     // Holding and Widened answer (0, 0, 1600, 300)
[Test] public void GrowingPastTheDrawingsWidth_NeverMovesTheWindowSideways()
    // Console, held box (62, 150 - h, 600, 150 + h) for h from 100 to 200, which takes the width from 1294 past 1600: X == 0 at every h
```

- [ ] **Step 2:** `dotnet test tests/Dimenship.Shell.Tests --filter "FullyQualifiedName~TripFrameTests"`. Expected: does not compile, `TripFrame` is not defined.
- [ ] **Step 3:** Implement `TripFrame.cs` to the signatures and the two rules above. Integers only; ceilings where a floor could cut what is held.
- [ ] **Step 4:** Run the same command. Expected: PASS.
- [ ] **Step 5:** Commit: `feat: a window holds all it is asked to, and only widens`.

### Task 3: What a trip asks to be held, from the past alone

**Files:**
- Create: `src/Dimenship.ShellModel/Missions/TripCamera.cs`
- Modify: `src/Dimenship.ShellModel/Missions/SiteTimelines.cs` (`OnTheScene` becomes `internal`)
- Test: `tests/Dimenship.ShellModel.Tests/TripCameraTests.cs`

**Interfaces:**
- Consumes: Task 2's types; `FieldRun.LegAt`, `Place`, `Rocks`, `WorkTicks`; `FightStage.At`, `Ship`; `RockLook.Radius`; `MissionGlyphs.CraftSide`, `MinerSide`.
- Produces:
```csharp
public sealed class TripCamera
{
    /// fliers(tick): the centre of each bot that is out and each drone that flies at the start of that tick of the work, in scene units.
    public TripCamera((int Width, int Height) canvas, FrameBox station, FrameBox arrival, long workTicks, Func<long, IReadOnlyList<(int X, int Y)>> fliers);
    /// The camera of a bound trip; run null (a field still unseen) has the station alone.
    public static TripCamera Of(MissionTimeline timeline, FieldRun? run, IReadOnlyDictionary<string, (int X, int Y)> places, (int Width, int Height) canvas);
    /// The frame at a whole tick of the work, or before arrival with null. Past the end of the work it is the last.
    public (int X, int Y, int Width, int Height) At(long? tick, FrameShape shape);
}
```

Boxes, before `TripFrame.Margin` is added (`At` adds it to `station` and `arrival`): the craft is `landing` ± 64; a rock is its place ± its radius at arrival, rounded up; the ship is −50 to +60 across and −40 to +30 down from
`FightStage.Ship`, which holds both ship sites' drawings; a bot at arrival is ± 12, a drone ± 10. "Out" for a miner is any leg but `LegKind.Docked`, and for a flier of a fight any `FlierDoing` but `Aboard` and `Down`. `arrival` is the craft, the
rocks or the ship and drones, and whoever is out at tick 0.

`At(tick)` is `Holding(arrival)` widened by the fliers of tick 0, 1, … up to `tick`, with `mostHeight` twice the arrival window's height. The fliers of a tick are kept once worked out, apart from any shape, and the windows of one shape in a list by tick, so that a frame costs a lookup, and a drag of the console reruns
only the arithmetic.

- [ ] **Step 1: Write the failing tests** (`Runs.Of`, `Fights.Fly`, `SceneArtTests.Scene` give the trips; `Demo`, `Console` and `Card` as in Task 2)

```csharp
[Test] public void NoTickAfterTheOneAsked_IsEverRead()
{
    long latest = -1;
    var camera = new TripCamera((1600, 300), Craft, Craft, 500, tick => { latest = Math.Max(latest, tick); return Array.Empty<(int X, int Y)>(); });
    camera.At(null, Demo);
    Assert.That(latest, Is.EqualTo(-1));
    camera.At(40, Demo);
    Assert.That(latest, Is.EqualTo(40));
    camera.At(7, Console);
    Assert.That(latest, Is.EqualTo(40));
}
[Test] public void BeforeArrival_TheFrameIsTheStation_WhateverTheFieldIs()       // Of(...) with run null, and At(null) of 20 seeds' runs, are all equal
[Test] public void OnArrival_EverythingThatIsThere_IsHeld()                      // 100 seeds, Rift with 1 and 2 bots and both ship sites: craft, each rock or ship and drones, grown by 24, inside Clear(At(0))
[Test] public void TheFrame_NeverNarrows_AndNeverLetsGo()                        // tick by tick: Clear(At(t + 1)) holds Clear(At(t))
[Test] public void NobodyWhoIsOut_IsOutsideTheSettledFrame_BelowTheLimit()       // 100 seeds, each shape: every flier 20 units or more inside Clear(At(t)), unless holding it needs more than twice the arrival height
[Test] public void AFrame_IsTheSame_ReachedOrJumpedTo_AndAfterAScrubBack()       // walked 0..t; asked at t at once; asked at end, then t: equal, for t = 0, 1, half, end
[Test] public void AnotherShape_IsWorkedOutAfresh_AndTheFirstComesBackAsItWas()  // At(t, Demo), At(t, Console), At(t, Demo)
[Test] public void ABotThatFliesOffForGood_StopsTheFrameAtTwiceItsHeight()       // Fights.Leaving.Pair: Height <= 2 x At(0).Height at every tick
[Test] public void AfterTheWork_TheLastFrameStands()                             // At(WorkTicks), At(WorkTicks + 1000) equal At(WorkTicks - 1)
[Test] public void ATripNobodyLeavesTheCraftOn_KeepsItsArrivalFrame()            // fliers always empty: At(end) == At(0)
```
`FightNumbersTests` shows how to fly the lost freighter with `FieldRun.Of`.

- [ ] **Step 2:** `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~TripCameraTests"`. Expected: does not compile, `TripCamera` is not defined.
- [ ] **Step 3:** Implement `TripCamera`, and make `OnTheScene` internal.
- [ ] **Step 4:** Run the same command. Expected: PASS, in seconds (a tick's fliers are worked out once a trip).
- [ ] **Step 5:** Commit: `feat: a trip's frame is taken on arrival and never knows what comes next`.

### Task 4: The ease

**Files:**
- Create: `src/Dimenship.Shell/FrameEase.cs`
- Modify: `src/Dimenship.Shell/FieldReveal.cs` (`WatchedMilliTicks` public, and `public static bool IsJump(long fromMilliTick, long toMilliTick)`, which `Present` uses)
- Test: `tests/Dimenship.Shell.Tests/FrameEaseTests.cs`

**Interfaces — produces:**
```csharp
public readonly record struct FrameView(double X, double Y, double Width, double Height);

public sealed class FrameEase
{
    public const int HalfLifeMs = 320;
    public static double HalfLife(int msPerTick);                 // Math.Min(320, 1.6 * msPerTick); 320 for 0 or less
    public FrameView? At { get; }                                 // null until the first Cut
    public bool Settled { get; }
    public void Cut((int X, int Y, int Width, int Height) goal);  // there at once
    public void Step((int X, int Y, int Width, int Height) goal, long stepMs, int msPerTick);  // the first is a Cut
}
```
The centre and the height ease by `1 - 0.5^(stepMs / HalfLife)`; the width is always the height in the goal's shape. Within a quarter of a unit in all three it takes the goal exactly and is `Settled`.

- [ ] **Step 1: Write the failing tests**

```csharp
[TestCase(1000, 320)] [TestCase(200, 320)] [TestCase(33, 52.8)] [TestCase(0, 320)]
public void TheHalfLife_IsTheLesserOfItsOwnAndOnePointSixTicks(int msPerTick, double ms) => Assert.That(FrameEase.HalfLife(msPerTick), Is.EqualTo(ms).Within(0.01));
[Test] public void AfterOneHalfLife_ItIsHalfWayThere_InPlaceAndInSize()  // (0,0,800,200) to (100,-50,1200,300), one step of 320: height 250, centre half way
[Test] public void OneLongStep_AndManyShortOnes_ComeToTheSamePlace()     // 320 ms at once and 20 x 16 ms, within 0.01
[Test] public void ItArrivesExactly_AndSettles()                         // 5 s of 16 ms steps: At equals the goal exactly, Settled true
[Test] public void TheFirstStep_AndACut_AreThereAtOnce()
[Test] public void ItFinishes_WhateverTheTicksDo()                       // stepped with msPerTick 1000 toward one goal: settles in under 5 s of frame time
[TestCase(0, 5_000, false)] [TestCase(0, 5_001, true)] [TestCase(9_000, 3_000, true)]
public void AMomentMoreThanFiveTicksOff_IsAJump(long from, long to, bool jump) => Assert.That(FieldReveal.IsJump(from, to), Is.EqualTo(jump));
```
- [ ] **Step 2:** `dotnet test tests/Dimenship.Shell.Tests --filter "FullyQualifiedName~FrameEaseTests"`. Expected: does not compile.
- [ ] **Step 3:** Implement both. `FieldRevealTests` must pass unchanged.
- [ ] **Step 4:** `dotnet test tests/Dimenship.Shell.Tests`. Expected: PASS.
- [ ] **Step 5:** Commit: `feat: a frame is eased to on frame time, and never slower than the trip`.

### Task 5: The scene is drawn at any scale without a layout

Nothing looks different after this task.

**Files:**
- Create: `src/Dimenship.Shell/SceneFit.cs`; Test: `tests/Dimenship.Shell.Tests/SceneFitTests.cs`
- Modify: `dimenship/scripts/ui/missions/MissionScene.cs`, `MissionScene.Field.cs`, `MissionScene.Fight.cs`, `CovertStage.cs`, `GhostCraft.cs`, `RigView.cs`

**Interfaces — produces:**
```csharp
public readonly record struct SceneFit(float Scale, float OffsetX, float OffsetY)
{
    public int RasterPermille { get; }                           // the scale to ask a texture at, rounded up
    public (float X, float Y) Stage(float x, float y);
    public static SceneFit Of(FrameView window, float width);    // Scale = width / window.Width, unrounded; offsets put the window's corner at 0, 0
    public static SceneFit Whole((int Width, int Height) canvas, (int Width, int Height) view);   // letterboxed and centred
}
// MissionScene
public void Look(FrameView window, bool settled);
```
`Look` moves and scales what stands: `_fit`, the artwork by `_scene.Position` and `_scene.Scale`, each glyph's `Rect.Size` with the texture it has, the rocks, the marks, the backdrop. With `settled` true, at a scale other than the one last laid out at, it runs
`Layout` once, which takes textures at the new scale and puts `_scene.Scale` back to 1. A `Crop` or `SetShape` after a `Look` lays out as ever.

- [ ] **Step 1: Write the failing tests** for `SceneFit`: a window's four corners land on the view's four corners within 0.01 px, for windows with negative and fractional corners; `Whole((1600, 300), (800, 400))` has scale 0.5 and offset (0, 125); `RasterPermille` of 1.2345 is 1235.
- [ ] **Step 2:** `dotnet test tests/Dimenship.Shell.Tests --filter "FullyQualifiedName~SceneFitTests"`. Expected: does not compile.
- [ ] **Step 3:** Implement `SceneFit` and replace `StageFit` with it as the fit of a **mission scene** in the six files (`StageGeometry` and `FlightPlanStage` keep `StageFit`). `Slide` and `Layout` both go through it, so a slide steps by no whole pixel either.
- [ ] **Step 4:** Implement `Look`.
- [ ] **Step 5:** `dotnet build dimenship/Dimenship.csproj`, then the quick tests. Expected: no error, PASS.
- [ ] **Step 6:** Take Task 1's stills again into `build/stills/fit/`. Expected, beside `before/`: the same pictures, but for a pixel's shift of an edge. Any actor off its place in the artwork is a bug here.
- [ ] **Step 7:** Commit: `refactor: a mission scene is drawn at any scale, unrounded`.

### Task 6: The feed takes the frame

**Files:**
- Modify: `dimenship/scripts/ui/missions/MissionScene.cs`, `MissionScene.Fight.cs`, `MissionFeedView.cs`, `MissionMonitorPanel.cs`, `MissionReplayView.cs`; `dimenship/scripts/ui/ShellContext.cs`, `ShellRoot.cs`; `dimenship/scripts/rehearsal/TripStills.cs`
- Modify: `src/Dimenship.ShellModel/Missions/MissionTimeline.cs`, `FightStage.cs`
- Delete: `tests/Dimenship.ShellModel.Tests/SharedRockCameraTests.cs`; Modify: `IdleTripTests.cs`, `FightStageTests.cs`

**Interfaces:**
- Consumes: `TripCamera.Of` / `At`, `FrameEase`, `MissionScene.Look`, `FieldReveal.IsJump`.
- Produces:
```csharp
// MissionScene: the frame for the moment presented, or null for the corridor and for a scene bound with no trip
public (int X, int Y, int Width, int Height)? FrameFor(FrameShape shape);
// MissionFeedView
public void Frame(double delta, long tick, int subTickPermille, int msPerTick, int runningMsPerTick);
// ShellContext: 1000 / the speed the game runs at, in a demo shell too, where MsPerTick is 0 on purpose
public required Func<int> RunningMsPerTick { get; init; }
```

- [ ] **Step 1:** `MissionScene.Take` makes the `TripCamera` (at `Bind` and again at `Reveal`), for a scene with a mission and no ghost craft. `FrameFor` asks it with a null tick while `_presented` is not `FieldSeen`, and with `_workMilliTick / 1000` after. A replay carries its run from the
  launch, so it is `FieldSeen` and never the run that decides.
- [ ] **Step 2:** `MissionFeedView.Camera`: when `FrameFor(new FrameShape(w, h, 100, 100))` answers, step a `FrameEase` to it and `Look`. Cut and not step on a new trip, in `Relayout`, under reduce motion, and when `FieldReveal.IsJump` says so of the scene's time since arrival at this frame and the last.
  Otherwise the code there today, for the corridor.
- [ ] **Step 3:** Hand `RunningMsPerTick` through from `ShellRoot` (`1000 / _driver.RunningSpeed`); a replay hands its own `MsPerTick` for both, and `TripStills` 0. `TripStills` gives each moment 60 frames and not 12, or its pictures would be of an ease under way.
- [ ] **Step 4:** Remove what nothing calls any more: `StagePose.KeptInView`, `Followed` and `FollowedOn`, `FightStage.LookAt`, `MissionScene.KeptInView`, `FightFocus`, and the bots' share of `Focus`, with their tests. `LaneOn` stays on both, and its tests: the sentence under a replay is about that bot. `FlightPlanStage` still reads `Focus` for a scene with nobody
  on it, so the dock and the landing stay in it.
- [ ] **Step 5:** `dotnet build dimenship/Dimenship.csproj` and the quick tests. Expected: no error, PASS.
- [ ] **Step 6:** Stills into `build/stills/feed/`, the three field sites and the corridor, at 380 high and again at 185 (`… 50 0 1000 185`). Look at every one. Expected: craft and all rocks, or ship and drones, in frame on every still from arrival; nobody under a strip; the corridor as before.
- [ ] **Step 7:** Run the game and watch a two-bot mining trip and a fight at ×1, ×5 and ×30. Expected: one smooth opening at arrival, no hop between artwork and actors, no visible hitch. Pause as it arrives: the zoom finishes. Drag the console's edge during the trip: nothing stretches. If the settling layout shows as a hitch, ask for its texture one
  frame earlier than it is shown, and measure again.
- [ ] **Step 8:** Commit: `feat: the feed opens on arrival to everyone there, and widens to keep them`.

### Task 7: Weights that can be read

**Files:**
- Modify: `src/Dimenship.Shell/StageMarks.cs`, `dimenship/scripts/ui/missions/MissionScene.Field.cs`
- Test: `tests/Dimenship.Shell.Tests/StageMarksTests.cs`

**Interfaces — produces:** `public static void PlaceWeights(IReadOnlyList<(long Left, StageBox[] Places)> rocks, ReadOnlySpan<StageBox> taken, StageBox room, Span<int> placed)`: the heaviest first, and the first in the list of two alike, each at its first place that `FirstClear` finds among `taken` and the weights already placed; -1 for one with none.

- [ ] **Step 1: Write the failing tests**
```csharp
[Test] public void OfTwoWeightsForOnePlace_TheHeavierRockKeepsItsNumber()   // rocks (100, [A]) and (900, [A]): placed == { -1, 0 }
[Test] public void ALighterRock_TakesItsNextPlace_BeforeItGoesWithout()     // (100, [A, B]) and (900, [A]): placed == { 1, 0 }
[Test] public void TwoAlike_AreTakenInTheirOrder()                          // (500, [A]) and (500, [A]): placed == { 0, -1 }
[Test] public void AWeight_KeepsClearOfABotAndInsideTheRoom()               // A touches a taken box, B is half outside the room, C is clear: placed == { 2 }
```
- [ ] **Step 2:** `dotnet test tests/Dimenship.Shell.Tests --filter "FullyQualifiedName~StageMarksTests"`. Expected: does not compile.
- [ ] **Step 3:** Implement it, and have `Read` use it. Letters are `Math.Clamp(round(6.5 * scale), 9, MostWeightPx)`, and the readings are left off when a miner is under `LocatorPx`, not when the letters are small.
- [ ] **Step 4:** Run the same command. Expected: PASS. Then stills of `shallow_rift` at 185 high. Expected: weights at 9 px, none over another.
- [ ] **Step 5:** Commit: `feat: a rock's weight stays readable in a wide frame, and none is written over another`.

### Task 8: The picked bot is marked

**Files:** Modify `dimenship/scripts/ui/missions/MissionScene.cs`, `MissionScene.Fight.cs`

- [ ] **Step 1:** A layer over the actors draws four corner brackets round the flier of `Picked`, a drone's lane too, as large as 1.4 times its side on screen and at least 16 px, in the flier's own colour (`Projection`, `Drone`, or `Wreck` for one that fell). Nothing while `Picked` is null or its bot is aboard. `Picked` moves no camera.
- [ ] **Step 2:** `dotnet build dimenship/Dimenship.csproj`. In the game, replay a fight: press a bot's lane, a drone's, and a name while paused. Expected: the brackets go to that flier at once, the frame does not move, and the sentence is about the same flier. A live feed never shows brackets.
- [ ] **Step 3:** Commit: `feat: a replay marks the bot that was picked and does not chase it`.

### Task 9: The card shows the whole trip

**Files:**
- Modify: `dimenship/scripts/ui/missions/MissionCard.cs`, `MissionScene.cs`, `MissionScene.Fight.cs`

**Interfaces — produces:** `MissionScene.Simple` (`bool`, set before `Bind`; a card's): each bot out is a bright dot and each drone a red one, whatever the scale, with no brackets, marks, shots, flashes, turrets, numbers or readings. The craft, the ship, the rocks and what has fallen are drawn as ever. The corridor ignores it.

- [ ] **Step 1:** `Simple`, as above.
- [ ] **Step 2:** The card's crop is `FrameFor` with the heights of its own two strips as permille of its side, taken whole, or `WindowFor` where that answers null.
- [ ] **Step 3:** `Show` presents again when the standing changed, as now, or when 1500 ms of frame time (`FrameClock.StepMs`, summed in `_Process`) have gone since the last and the tick has moved. A paused game moves no tick, so the card stands still.
- [ ] **Step 4:** `dotnet build dimenship/Dimenship.csproj`, then stills of all four sites into `build/stills/card/`. Expected: the card has the craft and the whole field in it, bots as dots away from the craft on most stills, drones red; the corridor's card as in `before/`.
- [ ] **Step 5:** In the game, with a trip under way and the log featured: the card steps about every second and a half, stands still while paused, and at a side under 96 px has its words only.
- [ ] **Step 6:** Commit: `feat: a pad's card shows its whole trip, a little behind`.

### Task 10: Documents, and the owner's look

**Files:**
- Modify: `docs/design/mission-monitor.md`; `dimenship/scripts/ui/missions/CLAUDE.md`; `src/Dimenship.ShellModel/CLAUDE.md` (the bullet on `FollowedOn` and `KeptInView`); the heads of `2026-12-13-mission-monitor-dock-design.md` (Decisions 4 and 5) and `2026-12-14-rift-mining-animation-design.md` (Decision 2);
  the notes and, in the Rift's, the unread `viewHeight` of `dimenship/assets/missions/scenes/{shallow_rift,ship_wreck,lost_freighter}.json`; the spec's and this plan's `Status`

- [ ] **Step 1:** Rewrite each passage that describes the old camera, the followed bot, the kept rock or the card's still. A bullet is the rule and a pointer to the spec.
- [ ] **Step 2:** `grep -rn "KeptInView\|FollowedOn\|LookAt(" src dimenship/scripts tests docs/design --include=*.cs --include=*.md` finds nothing. The quick tests pass.
- [ ] **Step 3:** Commit: `docs: the trip camera is described as it is built`.
- [ ] **Step 4:** Send the owner before and after stills of a mining trip, a fight and a card, at both heights. **Stop here for the owner's word**, on the look and on the 17-pixel miner at the default height above all. Tune the spec's numbers if they ask.

### Task 11: The demo with it

- [ ] **Step 1:** `tools/export-demo.sh`, then `build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`. Expected: thirteen `ok`, exit 0. Nothing saved has changed, so no checkpoint is recorded again.
- [ ] **Step 2:** `tools/rehearse.sh build/rehearsal/trip-camera`, in the background, nobody at the mouse. Expected: exit 0. Any finding is fixed or reported before going on.
- [ ] **Step 3:** With a clean rehearsal by 11 January: record the video (`tools/rehearse.sh build/rehearsal/trip-camera-video --movie --talk`, then `python tools/subtitle-video.py build/rehearsal/trip-camera-video`), read the stills of beats 2, 6, 7, 8 and 9, and keep the build and the video under
  `build/kept/`, beside `2026-12-31-fights`, which stays. Without one, the branch waits until after PGC.
- [ ] **Step 4:** Ask the owner whether to push and open the pull request. It says that Medium, Slow and `replay-diff.sh` are owed.
