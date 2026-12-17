# Evidence Drone Implementation Plan

Status: Draft

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The evidence mission becomes a covert one: a hovering drone flies out of a ripple, clamps to the ceiling, takes on the wall's look, films the cleaner walking beneath it and flies back, and it succeeds on the first trip because the player fitted its camouflage.

**Architecture:**
- The path stays authored. `DemoTimelines` (ShellModel, integers) says which event is on; pure math in `Dimenship.Shell` (floats) turns that into position, tilt, pods, clamps, camera and the cleaner's legs; Godot only draws the answer.
- A new control, `CovertStage`, draws everything the corridor needs (ghost craft, ripple, doors, drone, cleaner, recording frame). `MissionScene` hosts it and loses its patrol, sight and alarm.
- One rule in `Dimenship.ShellModel` (`CamouflageFit`) locks the evidence bot for ASSEMBLE, Operations and the demo alike. The demo drops to ten beats and `CorridorWatch` goes.

**Tech Stack:** Godot 4.7.1 .NET, C#, .NET 8, NUnit 4.5.1 (pinned), SVG line art, one new `canvas_item` shader.

**Spec:** `docs/superpowers/specs/2026-12-17-evidence-drone-design.md`. Read it with this plan.

## Why

The corridor trip is the ugliest thing in the demo and should be the one a publisher remembers. The bot slides as a fixed picture, the craft lands in a hole in a wall, and the security drone exists to carry a programming lesson that is moving to the two miners. The spec settles what replaces it. This plan builds the math first, where tests can hold it, then the drawing, then the demo's path.

## Global Constraints

- `Dimenship.Core`, the save format, the site's times and the economy do not change. The Rift, its miners and its standing craft do not change.
- No `float` or `double` in `Dimenship.ShellModel`. All flight, gait and camera math lives in `Dimenship.Shell`.
- The corridor's drawing is a function of the trip's moment only. Frame time drives three things: the hover's drift, the ghost's flicker and the camouflage's shimmer. Reduce motion stops those three; the flight stays.
- Timing is authored for ×5, where the 200-tick work lasts 40 s. The math uses that nominal 40 s at every speed, so the corridor plays faster or slower in step and leans the same.
- The bot is never drawn faded out: in flight it is `ShellPalette.GlassRim` and solid, hidden it is an outline in `ShellPalette.Projection` with the wall showing through and the lens lit. No asset carries a colour.
- The drone is about 1.5 times as wide as the cleaner is tall, and a third of that deep. Below `MissionScene.LocatorPx` (12 px) it gives way to the locator.
- The mission text never mentions the cleaner before the `lead` plate.
- Swapping the stand-in art for the owner's is a change of files and joint coordinates, and of no code.
- Line art is white. Scenes, frames and `demo/` art are strokes only, inside `SvgStrokes`' subset; glyph pieces may also use white fills at partial `fill-opacity`. Malformed SVG crashes Godot. Commit every `.import` and `.uid` sidecar with its file.
- XML doc comments say why and name the failure they prevent (CLAUDE.md). When a type or rule is deleted, its comments elsewhere and its nested `CLAUDE.md` note go in the same commit.
- Only one Godot process runs at a time. Back up and restore `%APPDATA%/Godot/app_userdata/Dimenship/layout.json` around any manual run of a non-demo game.
- Work on `master`, do not push. Commit subjects are `feat:`, `test:`, `docs:` or `refactor:` and a lowercase sentence about behaviour, with a prose body and the session's attribution line.

## Review Focus

1. **The player swaps the camouflage for another Defense fitting** (or undoes the fitting) after arming ASSEMBLE. The order must lock again and the armed press must be dropped. Test in Task 8.
2. **The only evidence bot is away in a craft, or still on the factory's line, when a save or checkpoint loads.** The socket must open fitted. Test in Task 8.
3. **The console is dragged to another height mid-flight, or the trip is on a small card.** The sweep and the ripple's edge must stay on the same point of the drone. Test in Task 6 (`HalfPlane` at two scales).
4. **A pause, a ×30 clock or a fast-forward lands on any moment, including the first and the last.** Every reading is defined there, and the drone is wholly behind the ripple at both ends. Test in Task 5.
5. **Reduce motion is on.** The drone still flies, and nothing drifts, flickers or shimmers. Test in Task 1 (drift) and a check in Task 7.

## File structure

| File | Responsibility |
| --- | --- |
| `src/Dimenship.Shell/HoverFlight.cs` (new) | Where the drone is and how it leans, from its legs and the moment |
| `src/Dimenship.Shell/HoverCamera.cs` (new) | Where its camera points |
| `src/Dimenship.Shell/CleanerGait.cs` (new) | Her position, legs, arm and cart wheels |
| `src/Dimenship.Shell/RigSerializer.cs` (new) | An actor drawn in jointed pieces, read from a sidecar |
| `src/Dimenship.Shell/HalfPlane.cs` (new) | An edge on the stage, expressed in one piece's texture |
| `src/Dimenship.ShellModel/Missions/CovertTrip.cs` (new) | The windows of a covert trip: cloak, recording, ripple, doors, gazes |
| `src/Dimenship.ShellModel/CamouflageFit.cs` (new) | The lock, once |
| `src/Dimenship.ShellModel/Demo/MissionVocabulary.cs`, `MissionOutcome.cs` (new) | What outlives `CorridorWatch.cs` |
| `dimenship/scripts/ui/missions/CovertStage.cs` (new) | Composes the corridor's actors for one moment |
| `dimenship/scripts/ui/missions/{RigView,GhostCraft,RippleGate,SceneDoors,RecordMark}.cs` (new) | One drawing each; `RecordMark` moves out of `MissionScene` |
| `dimenship/scripts/rehearsal/TripStills.cs` (new) | `--trip-stills DIR`: the trip as PNGs, since the machine has no video tool |
| `dimenship/assets/covert.gdshader` (new) | Solid in flight, outline when hidden, cut at the ripple |

---

### Task 1: The drone's flight

**Files:**
- Create: `src/Dimenship.Shell/HoverFlight.cs`
- Test: `tests/Dimenship.Shell.Tests/HoverFlightTests.cs`

**Interfaces (produces):**

```csharp
public enum HoverAct { Fly, Look, Rise, Grip, Cling, Drop }

/// Start and End are permille of the work; From and To are scene units.
public sealed record HoverLeg(HoverAct Act, (int X, int Y) From, (int X, int Y) To, int Start, int End);

/// Tilt and PodTilt are radians, positive clockwise on the screen. Heading runs 1 (nose east) to -1 (nose west).
/// Clamp and Thrust run 0 to 1. Airborne is 1 - Clamp: the weight of the idle drift.
public readonly record struct HoverPose(double X, double Y, double Tilt, double PodTilt, double Heading, double Clamp, double Thrust, double Airborne);

public static class HoverFlight
{
    public const int NominalWorkMs = 40_000;
    public const double GripGap = 6, DropDip = 14, MaxTiltDegrees = 14, MaxOvershoot = 8;
    public static HoverPose At(IReadOnlyList<HoverLeg> legs, double permille);
    public static (double X, double Y) Drift(long idleMs, double airborne);
}
```

**The math** (the tests do not determine it, so it is fixed here):
- `S(u) = 6u⁵ − 15u⁴ + 10u³`, clamped to 0–1. `B(u) = 64u³(1−u)³`, zero outside 0–1. Both have no jump in speed or acceleration, which is what keeps the tilt smooth.
- **Fly**: `s = S(u / 0.85) + o·B((u − 0.6) / 0.4)`, with `o = min(0.04, MaxOvershoot / distance)`. One overshoot, then rest.
- **Look**, **Cling**: stands at `From`.
- **Rise**: `S(u)` from `From` to `GripGap` below `To`.
- **Grip**: `Clamp` 0→1 over u 0–0.35; the body is drawn up the gap over 0.35–0.8 by `S`, with a 1.5-unit settle `B((u − 0.6) / 0.4)` downward; `Thrust` 1→0 over 0.8–1.
- **Drop**: `Thrust` 0→1 over u 0–0.3; `Clamp` 1→0 over 0.3–0.45; with `v = (u − 0.45) / 0.55`, `y` goes `From`→`To` by `S(v / 0.6)` plus `DropDip·B((v − 0.35) / 0.65)`.
- **Tilt**: horizontal acceleration by central difference over ±80 ms of nominal time (shorter, and the settle's short sharp pull shows as a twitch), in units/s², then `MaxTiltDegrees · tanh(a / 180)`. Zero whenever `Clamp > 0`. **PodTilt** is 1.8 × the tilt worked out 80 ms later.
- **Heading** is the sign of the current or last Fly leg's direction. A Fly leg that reverses it turns over its first 12% by `cos(π·S)`.
- Before the first leg and after the last, the pose is that leg's end, at rest.
- **Drift**: two sines of different periods (3.1 s and 4.3 s), 1.5 units at most, times `airborne`. `idleMs` 0 is (0, 0), which is what reduce motion and a card pass.

- [ ] **Step 1: Write the failing tests** over one path that uses every act

```csharp
private static readonly HoverLeg[] Path =
{
    new(HoverAct.Fly, (375, 140), (600, 140), 0, 130), new(HoverAct.Look, (600, 140), (600, 140), 130, 165),
    new(HoverAct.Fly, (600, 140), (1050, 140), 165, 305), new(HoverAct.Rise, (1050, 140), (1050, 107), 305, 340),
    new(HoverAct.Grip, (1050, 107), (1050, 107), 340, 360), new(HoverAct.Cling, (1050, 107), (1050, 107), 360, 760),
    new(HoverAct.Drop, (1050, 107), (1050, 140), 760, 795), new(HoverAct.Fly, (1050, 140), (375, 140), 795, 1000),
};
```

| Test | Asserts |
| --- | --- |
| `NothingJumps_BetweenNeighbouringMoments` | Over 0–1000 in steps of 0.25: X and Y move at most 3 units, Tilt at most 1.5°, PodTilt at most 3°, Clamp and Thrust at most 0.1 |
| `ItLeans_WheneverItSpeedsUpOrSlows` | In every Fly leg, where the acceleration, measured over the same ±80 ms, exceeds 40 units/s², `Tilt` has its sign and is at least 2°; the largest is at most 14° |
| `ItOvershootsOnce_AndEasesBack` | In the first Fly leg, X passes 600 by 1 to 8 units, never falls until its peak, never rises after it, and ends on 600 ± 0.01 |
| `ThePodsLead_AndSwingFurther` | The PodTilt peak of the first leg is earlier than the Tilt peak and at least 1.5 times as large |
| `FromTheGripToTheRelease_ItDoesNotMove` | Every 0.25 from 360 to 760 gives the same pose, with Tilt 0, Thrust 0, Clamp 1, Airborne 0 |
| `ThrustersLight_BeforeTheClampsLetGo_AndItDropsAndCatchesItself` | Thrust reaches 1 while Clamp is still 1; the lowest point of the Drop is 148 to 155 in Y; it ends on 140 ± 0.01 |
| `TheThrustersGoDark_OnlyOnceItIsHeld` | While Thrust < 1 in the Grip, Clamp is 1 and Y is within 2 units of 107 |
| `GoingBack_ItTurnsRound` | Heading is 1 until 795, −1 by 825, and never outside −1 to 1 |
| `BeforeTheFirstLegAndAfterTheLast_ItRests` | `At(Path, -5) == At(Path, 0)` and `At(Path, 1200) == At(Path, 1000)` |
| `TheDrift_IsStill_WhenHeldOrWithNoIdleTime` | `Drift(5000, 0)` and `Drift(0, 1)` are (0, 0); 60 s of `Drift(t, 1)` stays within 1.5 units |

- [ ] **Step 2: Run** `dotnet test tests/Dimenship.Shell.Tests --filter HoverFlight`. Expected: does not compile, `HoverFlight` is not defined.
- [ ] **Step 3: Implement** `HoverFlight` as above.
- [ ] **Step 4: Run** the same command. Expected: PASS. If a bound fails, change the curve's constants and not the bound.
- [ ] **Step 5: Commit** `feat: a drone's flight leans, overshoots once and holds still on a ceiling`

---

### Task 2: The drone's camera and the cleaner's walk

**Files:**
- Create: `src/Dimenship.Shell/HoverCamera.cs`, `src/Dimenship.Shell/CleanerGait.cs`
- Test: `tests/Dimenship.Shell.Tests/HoverCameraTests.cs`, `tests/Dimenship.Shell.Tests/CleanerGaitTests.cs`

**Interfaces:**
- Consumes: `HoverFlight.NominalWorkMs`.
- Produces:

```csharp
public enum GazeAt { East, Below, West, Door, Cleaner }   // of the corridor and not of the nose, so turning round does not swing the camera
public sealed record Gaze(GazeAt At, int Start);          // permille of the work

public static class HoverCamera
{
    public const int TurnMs = 900;
    /// Radians on the screen, 0 east, π/2 down, π west: always the lower half, because the camera hangs underneath.
    public static double At(IReadOnlyList<Gaze> gazes, double permille,
        (double X, double Y) lens, (double X, double Y) door, (double X, double Y)? cleaner);
}

public sealed record WalkLeg((int X, int Y) From, (int X, int Y) To, int Start, int End);   // the same place twice is a stop
public readonly record struct LimbPose(double Upper, double Lower);                           // radians from straight down, positive toward where she walks
public readonly record struct WalkPose(double X, double Y, double Bob, LimbPose Near, LimbPose Far, double Arm, double Wheel, double Lean);

public static class CleanerGait
{
    public const double Stride = 44, UpperLeg = 21, LowerLeg = 21, HipHeight = 40, WheelRadius = 4;
    /// Null outside the walk: she is not in the corridor.
    public static WalkPose? At(IReadOnlyList<WalkLeg> legs, double permille);
    /// Where a foot is in scene units, from the pose alone, so the test measures what is drawn.
    public static (double X, double Y) Foot(WalkPose pose, LimbPose leg, int direction);
}
```

**The math:**
- **Camera.** `East` and `West` are 20° below level that way, `Below` is straight down; `Door` and `Cleaner` are the angle to that point, clamped to 0–π. With no cleaner, `Cleaner` reads as `Door`. A gaze blends over `TurnMs` by `S(u)` from what the gazes before it answer **now**, worked out the same way, to its own angle now. So a moving target is followed with no jump, and neither is there one when a gaze starts before the last turn has ended.
- **Walk.** Each moving leg covers its distance by a speed that ramps up over its first 12% and down over its last 12%. The stride is stretched so a leg is a whole number of half strides: `2·distance / round(2·distance / Stride)`. A foot's phase is `(distance / stride + 0.3 + 0.5·i) mod 1`; below 0.6 it stands, and its place relative to the hip moves back exactly as far as she moves on. Above 0.6 it swings forward by `S` with a lift of 5 units times `min(1, 4 × speed / cruise)`. Mid-stance is 0.3 and mid-swing 0.8, so at every stop both feet are flat and under her. Two-bone IK gives the angles, knee forward.
- **At the stop** `Arm` goes to the handle and back once over the stop's middle 60%. `Lean` is 4° while walking, 0 at rest. `Wheel` is distance / `WheelRadius`.

- [ ] **Step 1: Write the failing tests**, with the walk `(1250, 240)→(1050, 240)` 440–555, a stop 555–605, `(1050, 240)→(850, 240)` 605–720

| Test | Asserts |
| --- | --- |
| `TheCamera_NeverSnaps` | Over the trip in steps of 0.25 with gazes East 0, Below 130, West 142, East 160, Door 360, Cleaner 440, West 730 and a cleaner walking at 45 units/s: no step over 4° |
| `TheCamera_LooksStraightAtHer_OnceItHasTurned` | At 600, the angle equals the angle from the lens to her, within 0.1° |
| `WithNobodyThere_ACleanerGaze_IsTheDoor` | Passing null gives the Door's angle |
| `TheStandingFoot_DoesNotSlide` | Over both legs in steps of 0.1: a foot lower than the other by 0.3 units or more moves at most 0.15 units per step for as long as it is |
| `HerFeet_NeverGoThroughTheFloor` | Each foot's Y is at most 240.5 always, and one of them is at least 239 |
| `SheStandsOnBothFeet_WhenSheStops` | At 580 both feet are within 1 unit of the floor and of each other's X ± 3 |
| `SheIsInTheCorridor_OnlyWhileSheWalks` | Null at 439.9 and at 720; X is 1250 at 440 and 1050 at 580 |
| `TheCartsWheels_TurnAsFarAsSheGoes` | Wheel's change over a leg × 4 equals the distance, within 0.1 |

- [ ] **Step 2: Run** `dotnet test tests/Dimenship.Shell.Tests --filter "HoverCamera|CleanerGait"`. Expected: does not compile.
- [ ] **Step 3: Implement** both files.
- [ ] **Step 4: Run** the same command. Expected: PASS.
- [ ] **Step 5: Commit** `feat: a cleaner's feet stand still under her, and a camera follows without snapping`

---

### Task 3: Actors drawn in jointed pieces, with the stand-in drone and the cleaner

**Files:**
- Create: `src/Dimenship.Shell/RigSerializer.cs`
- Create: `dimenship/assets/missions/glyphs/evidence_bot.json`, `evidence_body.svg`, `evidence_camera.svg`, `evidence_pod.svg`, `evidence_clamp.svg`
- Create: `dimenship/assets/missions/glyphs/cleaner.json`, `cleaner_body.svg`, `cleaner_arm.svg`, `cleaner_upper_leg.svg`, `cleaner_lower_leg.svg`, `cleaner_cart.svg`, `cleaner_wheel.svg` (`cleaner.svg` stays until Task 7)
- Create: `docs/art/evidence-drone/README.md`
- Test: `tests/Dimenship.Shell.Tests/RigSerializerTests.cs`; modify `tests/Dimenship.Shell.Tests/SvgStrokesTests.cs:505`

**Interfaces (produces):**

```csharp
public sealed record RigPiece(string Id, string Artwork, (int Width, int Height) Canvas, (int X, int Y) Pivot);
/// At is the joint on the parent's own canvas. Far parts are drawn first and dimmer.
public sealed record RigPart(string Id, string Piece, string? Parent, (int X, int Y) At, bool Far);
public sealed record RigArt(string Rig, int ScalePermille, IReadOnlyList<RigPiece> Pieces, IReadOnlyList<RigPart> Parts, (int X, int Y) Lens);
public sealed record RigLoadResult(RigArt? Art, IReadOnlyList<string> Warnings);
public static class RigSerializer { public static RigLoadResult Load(string? json); }
public static class RigPose
{
    /// Each part's place and angle in scene units, parents before children. Angles are the parts' own, by id; none named is 0.
    public static IReadOnlyList<(RigPart Part, double X, double Y, double Angle)> Place(
        RigArt art, (double X, double Y) root, double rootAngle, double heading, IReadOnlyDictionary<string, double> angles);
}
```

`ScalePermille` is scene units per artwork unit, so the owner may draw at any size. The loader follows `SceneArtSerializer`'s contract: every problem is a warning, and a problem yields no rig. The first part is the root, with no parent.

Part ids the code will pose, and which the owner's art must therefore keep: `body`, `camera`, `pod_near_fore`, `pod_near_aft`, `pod_far_fore`, `pod_far_aft`, `clamp_fore`, `clamp_aft`; and for the cleaner `body`, `arm`, `near_upper`, `near_lower`, `far_upper`, `far_lower`, `cart`, `wheel_fore`, `wheel_aft`. `Lens` is the point of light on `camera` (unused for the cleaner, `0, 0`).

The stand-in is a flat, wedge-nosed body with no rotors showing, pods tucked against its flanks, and folded clamps on its back. It must not read as a quadcopter (spec, anti-goals). Body about 126 × 42 scene units with pods; the cleaner is 84 tall from the sole to the crown, her cart beside her, drawn walking **west**.

- [ ] **Step 1: Write the failing tests**
  - One good JSON string, then one broken thing at a time: an unknown field, a part naming no piece, a part whose parent comes after it, two parts with one id, a pivot off its canvas, a joint off its parent's canvas, a scale of 0, a second part with no parent. Each gives `Art` null and a warning naming the part.
  - `AChild_FollowsItsParentsTurn`: a root at (100, 100) turned 90° with a joint 10 units right of its pivot puts the child at (100, 110).
  - `AMirroredRig_MirrorsItsJoints`: with heading −1 the same untilted joint is at (90, 100).
  - `EveryShippedRig_Loads_AndNamesThePartsTheStagePoses`: both files load with no warning and hold exactly the ids above; every artwork exists and its viewBox equals the piece's canvas.
  - `TheDrone_IsAboutOneAndAHalfTimesAsWideAsTheCleanerIsTall`: the body's width × scale is 1.35 to 1.65 times the cleaner's height (body plus legs, from the rig's joints), and its depth 0.28 to 0.40 of that width.
  - In `SvgStrokesTests`, `EveryGlyph_…_OnTheSquareItsActorStandsIn` skips artwork a rig sidecar names, and those pieces get a test of their own: well-formed, and filled and stroked only in white.
- [ ] **Step 2: Run** `dotnet test tests/Dimenship.Shell.Tests --filter "Rig|Svg"`. Expected: does not compile.
- [ ] **Step 3: Implement** the serializer and `RigPose`, then draw the pieces and write the two sidecars. Open each SVG in the built-in browser beside the others before moving on.
- [ ] **Step 4: Write the art brief** in `docs/art/evidence-drone/README.md`: the owner's delivery list from the spec's "Drawing it", word for word, plus the part ids and a picture of the stand-in's joints.
- [ ] **Step 5: Run** the tests again. Expected: PASS. Open the project once in Godot (`--headless --import`) so the `.import` files are written.
- [ ] **Step 6: Commit** `feat: an actor can be drawn in jointed pieces, and the drone and the cleaner are`

---

### Task 4: A clock fine enough to fly by

At ×5 one permille of the work is 40 ms, so a drone placed by `TripMoment.PhasePermille` would move 25 times a second and judder. The kernel's clock is already finer than that; only the rounding loses it.

**Files:**
- Modify: `src/Dimenship.ShellModel/Missions/TripClock.cs`
- Test: `tests/Dimenship.ShellModel.Tests/TripClockTests.cs`

**Interfaces (produces):** `public static int TripClock.WorkPpm(MissionState mission, StratumDefinition site, long tick, int subTickPermille)`: millionths of the Working phase, 0 before it and 1,000,000 after it. `TripMoment` does not change, so the Rift redraws no more often than it does now.

- [ ] **Step 1: Write the failing tests**: `TheWork_IsReadInMillionths` (a 200-tick work at tick 50, sub-tick 500 gives 252,500); `WorkPpm_AgreesWithThePermille` (`WorkPpm / 1000 == PhasePermille` across the phase); `BeforeTheWorkItIsZero_AndAfterItAMillion` (Preparing, Outbound; Inbound, Unloading, Delivered).
- [ ] **Step 2: Run** `dotnet test tests/Dimenship.ShellModel.Tests --filter TripClock`. Expected: does not compile.
- [ ] **Step 3: Implement** it on `Elapsed`, in `long`.
- [ ] **Step 4: Run** again. Expected: PASS.
- [ ] **Step 5: Commit** `feat: a trip's work can be read finely enough to fly by`

---

### Task 5: The covert trip, the redrawn corridor, and no guard

This task swaps what the corridor's timeline says and where it happens. Until Task 7 the game draws the old bot glyph along the new path. Until Task 9 the demo's beats still debrief a failure the scene no longer shows.

**Files:**
- Create: `src/Dimenship.ShellModel/Missions/CovertTrip.cs`
- Modify: `src/Dimenship.ShellModel/Missions/MissionTimeline.cs`, `src/Dimenship.ShellModel/Demo/DemoTimelines.cs`, `src/Dimenship.Shell/SceneArtSerializer.cs`
- Modify: `dimenship/assets/missions/scenes/native_day_behind.svg` and `.json` (redrawn)
- Modify: `dimenship/scripts/ui/missions/{MissionScene,MissionFeedView,MissionCard,MissionMonitorPanel}.cs`, `dimenship/scripts/ui/{ShellContext,ShellRoot}.cs`
- Delete: `dimenship/assets/missions/glyphs/patrol.svg` (+ `.import`)
- Test: create `tests/Dimenship.ShellModel.Tests/CorridorTripTests.cs`; modify `DemoTimelinesTests`, `SceneArtTests`, `PacedSortieTests`, `RockWearTests`, `SceneArtSerializerTests`

**Interfaces:**
- Consumes: `HoverFlight`, `HoverLeg`, `HoverAct`, `Gaze`, `GazeAt`, `HoverCamera`, `WalkLeg`, `CleanerGait` (Tasks 1, 2); `TripClock.WorkPpm` (Task 4).
- Produces:

```csharp
// TimelineEventKind: append Hover, Look, Rise, Grip, Cling, Drop. Remove Alarm, Record, Wait and Return, which nothing names any more.

public sealed record Span(int Start, int End);                          // permille of the work
public sealed record DoorSwing(string Door, int Start, int End);        // from shut to shut
public sealed record CovertPose(bool Recording, int CloakPermille);     // Cloaked => CloakPermille >= 500

public sealed record CovertTrip(Span CloakOn, Span CloakOff, Span Recording, IReadOnlyList<Span> Ripples,
    IReadOnlyList<DoorSwing> Doors, IReadOnlyList<Gaze> Gazes, string DoorWatched)
{
    public int CloakAt(int workPpm);              // 0 in flight to 1000 hidden; how far the sweep has gone
    public int RippleAt(int workPpm);             // 0 shut, 1000 open; opens and shuts over 12 permille at each end of a span
    public int DoorAt(string door, int workPpm);  // 0 shut, 1000 open; swings over 15 permille at each end
    public CovertPose At(int workPpm);
}

public static class CovertStaging
{
    public static IReadOnlyList<HoverLeg> Flight(MissionTimeline t, IReadOnlyDictionary<string, (int X, int Y)> places);
    public static IReadOnlyList<WalkLeg> Walk(MissionTimeline t, IReadOnlyDictionary<string, (int X, int Y)> places);
}

public sealed record MissionTimeline(IReadOnlyList<TimelineEvent> Bot, string BotGlyph = "bot",
    IReadOnlyList<IReadOnlyList<TimelineEvent>>? FurtherLanes = null, IReadOnlyList<TimelineEvent>? Cleaner = null, CovertTrip? Covert = null);
public sealed record StagePose(CraftShift Craft, Leg? Bot, TimelineEventKind? Doing, Facing? BotFacing = null,
    IReadOnlyList<CrewPose?>? FurtherCrew = null, Leg? Cleaner = null, CovertPose? Covert = null);   // Covert joins Equals and GetHashCode

public static MissionTimeline? DemoTimelines.For(StratumId site, SiteWork work);   // the program argument goes
public static MissionTimeline DemoTimelines.Corridor { get; }

// SceneArt: PatrolSight goes; these arrive.
public enum CraftStand { Standing, Ghost }                                          // "craft": "ghost"; absent is Standing
public sealed record SceneDoor(string Place, int X, int Y, int Width, int Height, int Leaves);   // "doors": [...]
```

Gone with the patrol: `MissionTimeline.Patrol`, `PatrolAt`, `Cover`, `HiddenPermille`, `CloakRampPermille`; `StagePose.Patrol`, `Alarm`, `PatrolInFocus`, `PatrolGlancePermille`; `StagePose.Recording` becomes `Covert is { Recording: true }`. In the scene: `_patrol`, `_ring`, `_sight`, `See`, `Cloak`, `AlarmRing`, `Sight`, and `Interest` (its caller uses `Focus`). `ShellContext.TripProgram` and the `Func<MissionId, MissionProgram>` the panel, feed and card take go too, because no timeline reads a program. `ShellRoot.TripProgram` goes; `DemoDirector.ProgramOf` stays for project two.

**The authored trip.** The numbers were tried against Task 1's curve while this plan was written: the drone's tail clears the ripple at 62, and on the way back it crosses from 912 to 944. Tune by eye later; the tests hold the order.

| Bot event | Places | Permille |
| --- | --- | --- |
| Hover | `behind` → `hover_1` | 0–130 |
| Look | `hover_1` | 130–160 |
| Hover | `hover_1` → `hover_2` | 160–225 |
| Look | `hover_2` | 225–240 |
| Hover | `hover_2` → `under` | 240–305 |
| Rise | `under` → `perch` | 305–340 |
| Grip | `perch` | 340–360 |
| Cling | `perch` | 360–760 |
| Drop | `perch` → `under` | 760–795 |
| Hover | `under` → `behind` | 795–1000 |

Cleaner: Move `cleaner_in` → `cleaner_stop` 440–555, Hold 555–605, Move `cleaner_stop` → `cleaner_out` 605–720. Cloak on 360–400, off 722–760. Recording 380–722. Ripples 0–80 and 895–960. Doors: `lab_door` 425–480, `stairwell` 695–735. Gazes: East 0, Below 130, West 142, East 160, Below 225, East 240, Door 360, Cleaner 440, West 730. `DoorWatched` is `lab_door`.

**The corridor's places** on 1600 × 300, with the ceiling at y 80 and the floor at y 240: `landing` (330, 150), `ripple` (450, 140), `behind` (375, 140), `hover_1` (600, 140), `hover_2` (815, 140), `under` (1050, 140), `perch` (1050, 107), `cleaner_in` (1250, 240), `cleaner_stop` (1050, 240), `cleaner_out` (850, 240), `lab_door` (1250, 190), `stairwell` (850, 190). Lamps hang from the ceiling to y 94, and none within 80 units of x 1050. Draw it to the spec's "The corridor": no leaf is drawn in either door's frame, because the stage draws leaves.

- [ ] **Step 1: Write the failing tests** in `CorridorTripTests`, reading the shipped sidecar as `SceneArtTests` does

| Test | Asserts |
| --- | --- |
| `TheTrip_TilesTheWork` | Bot events run 0 to 1000 with no gap or overlap, each starting where the last ended |
| `NothingJumps_OnTheShippedCorridor` | Over the trip by 250 ppm: drone at most 3 units and 1.5° of tilt, camera at most 4° |
| `ItIsNeverCamouflaged_WhileItFlies` | `CloakAt` is 0 in every Hover, Look, Rise, Grip and Drop event, ends included |
| `TheCamouflageIsWhole_BeforeSheAppears_AndUntilSheHasGone` | `CloakAt` is 1000 from 430 to 721 |
| `TheRecording_CoversHerWholeWalk` | The Recording span contains 440 to 720 |
| `TheLabDoor_StandsOpen_AsSheComesOut_AndTheStairwell_AsSheLeaves` | `DoorAt` is 1000 at 440 and at 719 for its door; both are 0 at 300 and 760 |
| `SheStopsJustBeneathIt` | `cleaner_stop` and `perch` share an X, and the stop lasts 45 to 55 permille (about 2 s) |
| `SheWalksUnhurried` | Her 400 units take 8.5 to 9.5 s of nominal time, the stop left out |
| `TheDrone_ClearsEveryLamp` | Lamps as constants in the test, each asserted present in the SVG by its path text; the drone's box (126 × 42, turned by its tilt) never meets one, over the whole trip |
| `TheDrone_ClearsHer` | While she walks, its underside is at least 15 units above her crown |
| `AtBothEnds_ItIsWhollyBehindTheRipple` | At 0 and 1,000,000 ppm, X + 63 < `ripple`.X; and whenever `RippleAt` is 0 the drone's box does not cross the ripple's line |
| `ItComesOutNoseFirst_AndGoesInNoseFirst` | Heading is 1 as the box first crosses the line, −1 as it last does |
| `EveryPlace_StandsClearOfTheFeedsStrips` | Every place has y 40 to 260 |
| `TwoPosesDifferingOnlyInTheCovertPose_AreNotEqual` | Guards the hand-written `Equals` |
| `TheRift_HasNoCovertTrip` | `Rift(work).Covert` is null, and its poses equal what they were |

  In `SceneArtSerializerTests`: `craft` reads `ghost` and `standing`, defaults to Standing, and refuses another word; a door off the canvas, with leaves other than 1 or 2, or at a place the scene does not name is refused; `patrolSight` is now an unknown field and refused.
- [ ] **Step 2: Run** `dotnet test tests/Dimenship.ShellModel.Tests --filter CorridorTrip`. Expected: does not compile.
- [ ] **Step 3: Implement the model**, the sidecar fields and the timeline. `Corridor` is a constant. Delete `DayBehind`, the patrol and the fitting of a walk (`Steps`, `Fit`, `Released`, `Unplaced`).
- [ ] **Step 4: Redraw the corridor** and its sidecar, and rewrite the sidecar's `notes`. Look at it in the built-in browser at 1600 × 300 before going on.
- [ ] **Step 5: Delete the tests of what went** (the patrol, the alarm, walks by program, the glance, `patrolSight`) and move the rest to `Corridor`. Keep every Rift test as it is.
- [ ] **Step 6: Make the Godot side compile**: remove what the list above names from the scene, feed, card, panel and shell. The feed's header reads `RECORDING · CLOAKED` when `Pose.Covert` is cloaked and recording, `RECORDING` when only recording, and the phase otherwise.
- [ ] **Step 7: Run** `dotnet build DimenshipGame.sln` and `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"`. Expected: 0 errors, PASS. `TheShippedCheckpoints_AreWhatRecordingGivesToday` must still pass: no world changed.
- [ ] **Step 8: Commit** `feat: the corridor trip is covert and nobody guards the corridor`

---

### Task 6: The ghost craft, the ripple, the doors, and stills to look at them

**Files:**
- Create: `dimenship/scripts/ui/missions/{CovertStage,GhostCraft,RippleGate,SceneDoors}.cs`, `dimenship/scripts/rehearsal/TripStills.cs`
- Create: `src/Dimenship.Shell/HalfPlane.cs`; Test: `tests/Dimenship.Shell.Tests/HalfPlaneTests.cs`
- Modify: `dimenship/scripts/ui/missions/{MissionScene,MissionFeedView,MissionCard}.cs`; `dimenship/scripts/StartScreen.cs` (the switch, beside `--rehearse` and `--verify-checkpoints`)

**Interfaces:**
- Consumes: Task 5's `CovertTrip`, `CovertStaging`, `SceneArt.Craft`, `SceneArt.Doors`; `TripClock.WorkPpm`.
- Produces:

```csharp
/// An edge on the stage in one texture's UV: positive where A·u + B·v + C > 0, in scene units, so a soft edge is as wide on every piece.
public readonly record struct HalfPlane(double A, double B, double C)
{
    /// Through point, positive toward normal. origin is the texture's top left on the stage, across and down its two sides, all in scene units.
    public static HalfPlane On((double X, double Y) point, (double X, double Y) normal,
        (double X, double Y) origin, (double X, double Y) across, (double X, double Y) down);
}

public sealed partial class CovertStage : Control      // dimenship, namespace Dimenship.Ui
{
    public Control Behind { get; }                     // the ghost: MissionScene adds it under the scene's art
    public void Bind(SceneArt art, MissionTimeline timeline);
    public void Fit(StageFit fit);
    public void Present(CraftShift craft, int workPpm, bool working);
    public void Idle(long idleMs);                     // 0 on a card and with reduce motion
    public (int X, int Y)? Focus { get; }              // the drone while it is out, else the ghost
}
```

`MissionScene.Present(TripMoment, RockWear, CraftShift, int workPpm)` gains the last argument, and `_presented`'s early return compares it too when the timeline is covert. The feed passes `TripClock.WorkPpm(_mission, _site, tick, subTickPermille)` and includes it in `_shownScene` for a covert timeline only; the card passes it with a sub-tick of 0. A scene whose `Craft` is `Ghost` never shows `_craft`, `_drive` or `_station`.

- `GhostCraft` draws the hull and drive twice, 3 units apart, under the scene's art: `Projection` at 250 permille of its strength, 500 while the ripple is open (eased by `RippleAt`), fading in with `ShiftingIn` and out with `ShiftingOut`. `Idle` drifts the two copies by up to 2 units and flickers them by up to 60 permille.
- `RippleGate` is an upright ring 110 units tall and 18 wide at `ripple`, contracting onto its size as it opens, with one inner ring following it; colours as `MissionScene.Station`'s ripple.
- `SceneDoors` draws each door's leaves as outlines that narrow toward their hinges as `DoorAt` rises, and a soft `GlassCone` spill on the floor of the lab's.
- `TripStills`: `Dimenship.console.exe -- --trip-stills DIR` binds a `MissionScene` (untraced) to the corridor at 1600 × 300 scaled by 1.2, presents the last 30% of the outbound, the work every 10 permille and the first 30% of the inbound, saves `DIR/0000.png` and on, then quits with 0. It needs a window, so never `--headless`. It is started only by its switch, as the autopilot is.

- [ ] **Step 1: Write the failing tests** for `HalfPlane`: a vertical edge through x 450 is zero at the UV of x 450 and positive east of it; the same on a texture turned 90° and on a mirrored one; **the same scene edge on a texture drawn at two stage scales gives the same UV line** (Review Focus 3).
- [ ] **Step 2: Run** `dotnet test tests/Dimenship.Shell.Tests --filter HalfPlane`. Expected: does not compile. **Implement**; run again. Expected: PASS.
- [ ] **Step 3: Build** the four controls, host `CovertStage` in `MissionScene`, and add `TripStills`.
- [ ] **Step 4: Run** `dotnet build DimenshipGame.sln`, export with `tools/export-demo.sh`, then run the stills to `build/stills/ghost`. Look at the frames around the arrival, 0–80, 425–480, 695–735, 895–960 and the departure. Expected: the ghost is behind the wall's lines and never solid, brightens with each ripple, and no ring, arc or floor mark is drawn; each door opens and shuts.
- [ ] **Step 5: Check the Rift** with one run of the game to a mining trip. Expected: as before.
- [ ] **Step 6: Commit** `feat: the craft ghosts beside the corridor and a ripple opens for the bot`

---

### Task 7: The drone and the cleaner on the stage

**Files:**
- Create: `dimenship/scripts/ui/missions/{RigView,RecordMark}.cs`, `dimenship/assets/covert.gdshader`
- Modify: `dimenship/scripts/ui/missions/{CovertStage,MissionScene,MissionArtLibrary}.cs`
- Delete: `dimenship/assets/missions/glyphs/bot.svg`, `cleaner.svg` (+ `.import`); `MissionGlyphs.WalkerSide` and its default if nothing else uses them
- Test: `tests/Dimenship.ShellModel.Tests/SceneArtTests.cs` (a timeline's glyph or rig exists)

**Interfaces:**
- Consumes: `HoverFlight.At/Drift`, `HoverCamera.At`, `CleanerGait.At`, `RigPose.Place`, `HalfPlane.On`, `CovertTrip`.
- Produces: `MissionArtLibrary.Rig(string name) → RigArt?` (cached, warned once; a missing rig costs that actor and not the scene). `RigView.Pose(IReadOnlyList<(RigPart, double X, double Y, double Angle)>, StageFit, double heading)`.

**The shader** runs on each piece, which is drawn as its own quad. Uniforms: `ground` (the panel's background), `flight` (`GlassRim`), `wall` (`Projection`), `sweep` and `reveal` (each a `vec3` `HalfPlane`), `far_dim`, `shimmer`. With `a` the texture's alpha:
- **In flight** (behind the sweep's edge): alpha is 1 wherever `a > 0.02`, and the colour is `mix(ground, flight, a)`. That makes it solid, so the wall's lines stop at it.
- **Hidden**: only the edge is drawn, `smoothstep(0.75, 0.95, a)` in `wall`, at 550 permille plus the shimmer. Far pods are not drawn at all.
- The sweep is an edge 10 units soft with a `flight` highlight on it, crossing the drone's own length from nose to tail as `CloakAt` goes 0 to 1000, and tail to nose as it comes back.
- `reveal` drops everything west of the ripple's line. It is on only within 100 units of the ripple.

The lens is a dot at `RigArt.Lens`, drawn over the body in `flight` in every state, so the viewer never loses the drone. Thrusters are a soft `GlassGlow` disc under each pod, at `Thrust`, and no plume. The drone is drawn over the cleaner's layer, and both over the doors. The cleaner is drawn in `Projection`, coming out of the doorway's shade over her first 12 permille and going into it over her last 12. Below `LocatorPx` wide the locator stands in for the drone.

`RecordMark` moves to its own file unchanged in look. It frames the lab door until she appears, then her; its lamp pulses once a second of nominal time.

- [ ] **Step 1: Write the failing test** `EveryTimelinesBot_HasArtToDrawItWith`: for each site, `BotGlyph` is either a file in `glyphs/` or a rig sidecar there. Set the corridor's `BotGlyph` to `evidence_bot`. Run it: FAIL until the old square-glyph lookup accepts a rig.
- [ ] **Step 2: Build** `RigView`, the shader and the two actors in `CovertStage`; remove the old bot and cleaner actors' use for a covert timeline from `MissionScene`.
- [ ] **Step 3: Run** `dotnet build DimenshipGame.sln` and the fast suites. Expected: PASS.
- [ ] **Step 4: Look**. Export, run the stills to `build/stills/drone`, and read the frames in order. Check each against the spec: it leans with every change of speed; it hides the wall's lines in flight; the sweep passes nose to tail; hidden, it can still be found; its camera follows her; her feet do not slide; the REC frame holds her; nothing pokes out west of the ripple.
- [ ] **Step 5: Check reduce motion** (Review Focus 5) in Settings on a running trip: the drone flies, and nothing drifts, flickers or shimmers. Check a card and a dragged console.
- [ ] **Step 6: Commit** `feat: the evidence bot flies with weight, and hides by taking on the wall`
- [ ] **Step 7: The owner's first look.** Tell the owner how to see it: run the demo, jump to the `watch` beat with the presenter keys, press Space and LAUNCH. Ask about movement, timing, the ghost and the hiding. Tune the constants of Tasks 1, 2 and 5 to their answer, with every test still passing. Do not start Task 8 over an unanswered objection to how it moves.

---

### Task 8: Fitting the camouflage

**Files:**
- Create: `src/Dimenship.ShellModel/CamouflageFit.cs`; Test: `tests/Dimenship.ShellModel.Tests/CamouflageFitTests.cs`
- Modify: `src/Dimenship.ShellModel/ComposerModel.cs`; Test: `tests/Dimenship.ShellModel.Tests/ComposerModelTests.cs`
- Modify: `dimenship/scripts/ui/focus/loadouts/{LoadoutCatalog,LoadoutLibrary,LoadoutModel,LoadoutsFocus,LoadoutStrip}.cs`, `dimenship/scripts/ui/focus/operations/OperationsFocus.cs`, `dimenship/scripts/ui/{ShellContext,ShellRoot}.cs`
- Create: `dimenship/assets/loadouts/fittings/active_camouflage.svg`; replace `dimenship/assets/loadouts/frames/surveyor_frame.svg` and `.json`

**Interfaces (produces):**

```csharp
public static class CamouflageFit
{
    public const string Fitting = "active_camouflage";
    public static readonly ItemId Bot = new("evidence_bot");
    /// Whether item may be ordered with this in the bot's Defense socket. Any other item always may.
    public static bool Allows(ItemId item, string? defenseFitting);
    /// What the socket holds in a world just opened: Fitting if any evidence bot is stored, aboard a craft or on order, else null.
    public static string? OpensWith(WorldSnapshot snapshot);
}

// ComposerModel
public Func<ItemId, bool>? MayOrder { get; set; }   // unbound allows everything
public bool OrderAllowed { get; }                   // false only in Produce mode for an item MayOrder refuses; Approve() then sends nothing and answers null

// ShellContext
public string? EvidenceDefense { get; set; }        // the Evidence Bot's Defense socket, for the session

// LoadoutDraft
public string? OpenSocket { get; init; }            // the one socket of a recipe-bound template that may be edited; Clone copies it
```

- `LoadoutCatalog`: `active_camouflage`, "Active Camouflage", Defense, `StatBlock(60, -180, 0, 0, 0, 0)`, "Takes on the look of whatever is behind it. The bot cannot move while it is hidden." The Surveyor gains `new SocketDef("defense", SocketKind.Defense)` last, and its sentence says five sockets.
- `LoadoutLibrary`: Evidence Bot gets a null Defense and `OpenSocket = "defense"`; Survey Pattern A gets `ablative_plating` (still `COMPLETE`); Deep Prospector gets `countermeasure_pod` (still over budget).
- `LoadoutsFocus`: `Locked` splits into `FrameLocked` (a recipe-bound template) and `SocketLocked(int)` (recipe-bound and not its `OpenSocket`). Every entry point that edits a socket asks the second: picker, preview, choose, `Delete`, and undo and redo. After any change to the Evidence Bot the view writes `EvidenceDefense`; on mount it reads it into the template.
- `AssembleState.NeedsCamouflage` (appended): the button is visible, disabled and reads **FIT CAMOUFLAGE**. `RefreshAssemble` disarms the gate on entering it. It ranks after ASSEMBLING and HANGAR FULL.
- `OperationsFocus` binds `MayOrder` to `item => CamouflageFit.Allows(item, context.EvidenceDefense)`. When `OrderAllowed` is false, APPROVE is disabled and reads **FIT CAMOUFLAGE**.
- `ShellRoot` sets `EvidenceDefense = CamouflageFit.OpensWith(snapshot)` when the shell opens a world and in `RestartDemo`.
- The frame drawing: the drone in level flight on 1200 × 720, strokes only, clamps half open, using the stand-in's outline. The sidecar gains the `defense` socket, anchored on the clamps.

- [ ] **Step 1: Write the failing tests**
  - `AnEvidenceBot_CannotBeOrdered_WithoutItsCamouflage`: `Allows` is false for null, for `countermeasure_pod` and for `ablative_plating`, true for `active_camouflage` (Review Focus 1).
  - `AnyOtherItem_CanAlwaysBeOrdered`: `extraction_bot` with null is true.
  - `AFreshVessel_OpensWithTheSocketEmpty`.
  - `AWorldWithAnEvidenceBot_OpensFitted_WhereverTheBotIs`: one case each for a bot in the hangar, only in an away craft's manifest, and only an order under way (Review Focus 2).
  - `OperationsCannotApprove_AnItemItMayNotOrder`: `OrderAllowed` false, `Approve()` null, and the bound `Approver` was never called; after `MayOrder` turns true it commits.
  - `ABuildOrder_IsNeverHeldByTheLock`, and an unbound `MayOrder` behaves as today.
- [ ] **Step 2: Run** `dotnet test tests/Dimenship.ShellModel.Tests --filter "CamouflageFit|ComposerModel"`. Expected: does not compile.
- [ ] **Step 3: Implement** the rule and the model. Run again. Expected: PASS.
- [ ] **Step 4: Build the views and the art.** Run `dotnet test tests/Dimenship.Shell.Tests --filter Svg`. Expected: PASS (the frame traces with no warning).
- [ ] **Step 5: Check in the running game**: the Evidence Bot reads FIT CAMOUFLAGE; only its Defense box opens a picker; fitting it turns the verdict to `COMPLETE` with +90; arming, then removing the fitting or pressing Ctrl+Z, drops back to FIT CAMOUFLAGE; leaving the view and returning keeps the fit; Operations is held and released in step; the cost is the same before and after; the other templates read as they did; the five boxes do not collide at 1280 × 720.
- [ ] **Step 6: Commit** `feat: the evidence bot cannot be ordered until its camouflage is fitted`

---

### Task 9: Ten beats, and no Corridor Watch

**Files:**
- Modify: `src/Dimenship.ShellModel/Demo/{PublisherDemo,DemoPlaythrough,DemoDirector,Beat,DemoCheckpoints,MissionProgram}.cs`
- Create: `src/Dimenship.ShellModel/Demo/MissionVocabulary.cs`, `MissionOutcome.cs`; Delete: `CorridorWatch.cs`
- Modify: `dimenship/scripts/ui/{ShellContext,ShellRoot}.cs`, `dimenship/scripts/ui/demo/{DemoPorts,DemoOverlay,PresenterKit}.cs`, `dimenship/scripts/ui/focus/programs/{ProgramLibrary,ProgramVocabulary,ProgramModel,MissionDraftBridge}.cs`
- Modify: `docs/Story v0.1.md` first, then `dimenship/assets/demo/corridor.svg`; delete `dimenship/assets/demo/program_card.svg` (+ `.import`)
- Replace: `dimenship/demo/checkpoints/*`
- Test: delete `CorridorWatchTests`; create `tests/Dimenship.ShellModel.Tests/MadeUpPrograms.cs`; modify every test the old names appear in

**Interfaces:**
- Consumes: `CamouflageFit` (Task 8).
- Produces:
  - `DemoState` gains a last member `bool CamouflageFitted = false`. `DemoDirector.Observe` and `WouldTick` gain a last parameter `bool camouflageFitted = false`.
  - `DemoPorts` gains `Func<bool> CamouflageFitted`. `ProgramOpen` becomes "the Programs view shows the program the current beat opens", so it stays general. `Program` answers that program, or `MissionProgram.Empty` when the beat opens none.
  - `MissionProgram.Empty`.
  - `PresenterKit`'s fast-forward passes the same camouflage reading to `WouldTick`, or F8 would run past the first objective.
  - `MissionVocabulary.Selectors`, `Classes`, `Comparisons`, `Cargo`: `CorridorWatch`'s lists, moved as they are.
  - `DemoPlaythrough.Run(engine, catalog, scenario, director, entered?, beforeObserve?, takeSuggestions = true)`: the two programs go.
  - The checkpoint file keeps its format and version, and holds `MissionProgram.Empty`. Project two needs the field back, and a format change now would be undone then.

**The beats.** Delete `program`, `debrief`, `fix`. `CreateDirector()` is `new(Beats)` with no debrief source. `prepare` becomes DIRECTIVE 6. `Undebriefed` becomes the corridor's missions. The two that change:

```csharp
Directive(4, "evidence_bot", "Assemble an evidence bot",
    "Nobody who walks that corridor may know it is being watched. The evidence bot comes with one socket empty. Fit its camouflage, then have the factory make it.",
    new[]
    {
        new Objective("Active Camouflage is fitted", d => d.CamouflageFitted),
        new Objective("An evidence bot is assembled", d => Assembled(d.Snapshot, EvidenceBot)),
    },
    "Open Robotics, select Evidence Bot and click its empty Defense socket. Choose Active Camouflage, then press ASSEMBLE.",
    "loadouts/frames/surveyor_frame.svg"),
```

`watch` keeps its words and becomes `Directive(5, …)`, going on to `lead` by order.

**The playthrough** reads the camouflage as fitted from the moment `evidence_bot` is tracked and on every beat after, worked out from the director's place and not from a flag, so a run resumed from a checkpoint agrees.

- [ ] **Step 1: Change the story.** In `docs/Story v0.1.md`, beat 8's drawing is the recording as the drone saw it from the ceiling: the corridor outside Varn's lab looking down along it, the cleaner with her cart just beneath, inside the viewfinder's brackets. The sentence does not change. Beat numbers in the headings follow the ten.
- [ ] **Step 2: Write the failing tests**
  - `TheDemo_HasItsTenBeats_InOrder`: `intro, build_pad, extraction_bot, rift, lawyer, evidence_bot, watch, lead, prepare, reply`, and the directives number 1 to 6.
  - `NoBeatBeforeTheLead_MentionsTheCleaner`: no title, body, objective or hint of beats 0 to 6 contains "cleaner".
  - `TheEvidenceBeat_AsksForTheCamouflageFirst`: with a bot assembled and `CamouflageFitted` false, only the second objective is done and the beat holds.
  - `ThePlaythrough_FromANewGame_EntersTenBeats_AndFliesOneCorridorTrip`.
  - `Recording_GivesOneCheckpointPerBeatEntered`: ten.
  - `MadeUpPrograms` holds two small programs, a resolver that calls one `Spotted` and the other `Recorded`, and a beat list that loops through a debrief. Move the director, checkpoint-file, checkpoint-choice and fast-forward tests of debriefing, looping and opening a program onto it, keeping their names and assertions.
- [ ] **Step 3: Run** `dotnet test tests/Dimenship.ShellModel.Tests`. Expected: does not compile.
- [ ] **Step 4: Implement**, then delete `CorridorWatch.cs`, the Corridor Watch library entry, `PlaceProgram` and `ShellContext.WatchProgram`. The Programs view opens on its first remaining entry. `grep -rn CorridorWatch src dimenship tests tools` must find nothing.
- [ ] **Step 5: Redraw `demo/corridor.svg`** inside the traceable subset, and look at it in the browser.
- [ ] **Step 6: Re-record** with `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`. Expected: ten pairs, `00-intro` to `09-reply`.
- [ ] **Step 7: Measure `ReplyLagTicks` again**: print the tick of `lead -> prepare` and of the crew's landing from the playthrough. Keep the rule (the gap, plus `PresenterTicks`, plus 30, rounded up to ten), change the constant only if the rule gives another number, and rewrite its comment with the new ticks either way.
- [ ] **Step 8: Run** `dotnet build DimenshipGame.sln` and `dotnet test DimenshipGame.sln`. Expected: PASS, the slow ones included.
- [ ] **Step 9: Commit** `feat: the demo fits its bot for the night and gets it right the first time`

---

### Task 10: The rehearsal, the presenter's sheet and the notes

**Files:**
- Modify: `src/Dimenship.ShellModel/Demo/Rehearsal/RehearsalReport.cs`, `dimenship/scripts/rehearsal/Autopilot.cs`; Test: `tests/Dimenship.ShellModel.Tests/RehearsalTests.cs`
- Modify: `docs/publisher-demo-rehearsal-sheet.md`, `docs/Dimenship Art Direction Brief.md`, `CLAUDE.md`, and the nested `CLAUDE.md` of `src/Dimenship.Shell`, `src/Dimenship.ShellModel`, `src/Dimenship.Core` and `dimenship/scripts/{rehearsal,ui,ui/demo,ui/missions,ui/focus/programs,ui/focus/loadouts,ui/focus/operations}` wherever each names what changed

**Interfaces (produces):** `RehearsalTargets.D1` has nine rows, 0 to 8, summing to 480,000 ms (8:00):

| # | Row | Beats | ms |
| --- | --- | --- | ---: |
| 0–4 | unchanged | | 240,000 |
| 5 | Fit and assemble the evidence bot | `evidence_bot` | 60,000 |
| 6 | Watch the night again | `watch`, `lead` | 90,000 |
| 7 | While Mara checks | `prepare` | 60,000 |
| 8 | Mara's reply | `reply` | 30,000 |

- [ ] **Step 1: Write the failing tests**: `D1_HasNineRows_SummingToEightMinutes` with the names, beats and times above; `D1_CountsEveryBeatOnce` stays as it is. Run `dotnet test tests/Dimenship.ShellModel.Tests --filter Rehearsal`. Expected: FAIL.
- [ ] **Step 2: Change the targets.** Run again. Expected: PASS.
- [ ] **Step 3: Teach the autopilot** the new `evidence_bot`: open Robotics, pick Evidence Bot, click the Defense box, pick Active Camouflage, ASSEMBLE, CONFIRM ASSEMBLE, fast-forward. Remove the `program` and `fix` cases and the program dragging helpers nothing else uses.
- [ ] **Step 4: Export and verify**: `tools/export-demo.sh`, then `build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`. Expected: ten `ok` lines, exit 0.
- [ ] **Step 5: Rehearse**: `tools/rehearse.sh build/rehearsal/evidence`. Expected: exit 0, "clean". Fix what it finds; change a target only for a beat whose real length the table misjudged, and say so in its comment.
- [ ] **Step 6: Rewrite the sheet**: ten `ok` lines; rows 5 to 8; three trips and not four; the talking points for one corridor trip that works (the craft never arrives, the camouflage needs the bot to hold still, she walks right under it) in place of the failed trip, the debrief and the second trip; and under "what does not run yet", that the corridor's trip is authored, and that programming returns with the two miners. Take the rehearsal's measured times.
- [ ] **Step 7: Update the notes** named above: the root file's "fourteen `ok` lines", its layout table's glyph, `demo/` and `rehearsal` rows; the missions notes for `CovertStage` and the covert trip; the Programs notes for the missing entry; the art brief's asset list. Record the camouflage rule ("a cloaked bot cannot move, and its sensors and recorder keep working") in `src/Dimenship.ShellModel/CLAUDE.md`, because project two starts from it. Then `grep -rniE "corridor.?watch|patrol|security drone|alarm ring" --include=CLAUDE.md . docs/publisher-demo-rehearsal-sheet.md` and fix what is stale.
- [ ] **Step 8: Run** `dotnet test DimenshipGame.sln`. Expected: PASS. Set this plan's Status to `Built with the stand-in art` and the spec's to match.
- [ ] **Step 9: Commit** `feat: the rehearsal plays the covert demo through`

---

### Task 11: The owner's drone

Waits for the owner's raster in `docs/art/evidence-drone/`. Tasks 1 to 10 do not.

**Files:** Replace the four `evidence_*.svg` pieces, `evidence_bot.json`, `surveyor_frame.svg` and `surveyor_frame.json`. No `.cs` file changes; if one must, the split in Task 3 was wrong and that is fixed first.

- [ ] **Step 1: Redraw** each piece by hand over the raster: white silhouette under a full-strength edge for the mission, strokes only at 1200 × 720 for the frame. No automatic tracing.
- [ ] **Step 2: Set the joints** from the assembled picture, and `scalePermille` so the size test passes.
- [ ] **Step 3: Run** `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"`. Expected: PASS.
- [ ] **Step 4: Export**, run the stills, and compare them with the stand-in's and with the owner's assembled picture.
- [ ] **Step 5: The owner's second look**, at the trip in the running game, at Loadouts and at the briefing that traces the frame. The project is done when they say it looks right, and not before.
- [ ] **Step 6: Commit** `feat: the evidence bot is the one its owner drew`, with this plan's and the spec's Status set to `Built`.
