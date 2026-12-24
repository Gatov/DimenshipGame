# The Evidence Bot Passes for a Ceiling Light: Implementation Plan

Status: Approved 2026-12-23, being built: Tasks 0 to 9 are in. Left: the Windows build's
own rehearsal, on a Windows machine, and the owner's second look. Task 7a (the doors)
was added the same day, after the owner saw the trip in `build/trip-look/`. The owner's first look approved
the trip. The plan for the
hovering drone of 2026-12-17 is in this file's git history.

**Goal:** The corridor trip becomes covert: a flattened hemisphere flies out of a ripple, clamps to the ceiling between two
lights, lights up as one more, films half an hour in half a minute and flies home. The player fits its camera first.

**Architecture:** The path is authored. `DemoTimelines` (ShellModel, integers) says which event is on; pure math in
`Dimenship.Shell` (floats) turns that into position, tilt, clamps, eye and legs; Godot draws the answer in a new control,
`CovertStage`, which `MissionScene` hosts. The camera lock is one rule in ShellModel that ASSEMBLE and MAKE HERE both ask.

**Spec:** `docs/superpowers/specs/2026-12-17-evidence-drone-design.md`. "Decision N" is that document's.

## Why

The corridor trip is the ugliest thing in the demo and should be the one a publisher remembers. Math comes first, where
tests can hold it, then the drawing, then the demo's path.

## Global constraints

- `Dimenship.Core`'s code and the save format do not change. The Rift, its miners and its standing craft do not change.
- No `float` or `double` in `Dimenship.ShellModel`.
- The corridor is a function of the trip's moment. Frame time drives only the hover's drift and the ghost's flicker, and
  reduce motion stops both.
- The trip stays 50 s: `workTicks` is 200 and no site content changes. Timing is authored for ×5, where the work lasts 40 s;
  the math uses those 40 s at every speed.
- No asset carries a colour. Scenes, frames and `demo/` art are strokes only, inside `SvgStrokes`' subset. Malformed SVG
  crashes Godot. Every `.import` and `.uid` goes in with its file.
- Doc comments say why. A deleted type's comments and `CLAUDE.md` notes go in the same commit.
- An existing test that fails for another reason than a moved number or name is a finding: never loosen it.
- Work on `claude/evidence-bot-ceiling-light`. Do not push without being asked.

## Review focus

1. **The player takes the camera out after arming ASSEMBLE**, or undoes the fit: the press is dropped and the lock returns. (Task 7)
2. **The only evidence bot is away in a craft, or still being made, when a world loads**: it opens fitted. (Task 7)
3. **A pause, ×30 or a fast-forward lands on any moment**, first and last included: every reading is defined. (Tasks 1, 4)
4. **The console is dragged to another height, or the trip is on a card**: the bot still sits on the ceiling line. (Task 6)
5. **The perch moves later**: only the sidecar changes, and the tests say if it now meets a light. (Task 4)

## Building and testing here

This machine has no `dotnet` or `godot`, so both run in containers, as checked on 2026-12-23: 432 Shell and 485 ShellModel
quick tests pass, and the Godot project builds and imports. .NET needs the container's user to have a passwd entry, and
Fedora's SELinux needs `label=disable`.

```bash
printf 'root:x:0:0::/root:/bin/sh\ndev:x:%s:%s::/h:/bin/sh\n' "$(id -u)" "$(id -g)" > "$SCRATCH/passwd"
D="docker run --rm --security-opt label=disable --user $(id -u):$(id -g) -e HOME=/h
   -v $SCRATCH/passwd:/etc/passwd:ro -v $SCRATCH/home:/h -v $PWD:/w -w /w"
$D mcr.microsoft.com/dotnet/sdk:8.0 dotnet test tests/Dimenship.Shell.Tests --filter "TestCategory!=Slow&TestCategory!=Medium"
$D dimenship-godot:4.7.1 godot --headless --path dimenship --import
```

Build once, then run the suites side by side with `--no-build`, one container each. The display and the export templates are in
the local image `dimenship-godot-display:4.7.1` (Task 0), which runs all of the above too.

---

### Task 0: The containers can draw and export

- [x] Build a local image on `dimenship-godot:4.7.1` with Xvfb, Mesa's software renderer and the 4.7.1 .NET export
  templates. Keep its Dockerfile out of the repository unless the owner wants it.
- [x] Prove it: one frame of the start screen saved under Xvfb, and `tools/export-demo.sh` writes the Windows build.
- [x] The Windows build cannot run here without Wine. `tools/rehearse.sh` also expects `Dimenship.console.exe` and
  `pwd -W`. Rehearse a Linux run of the project under Xvfb instead, and leave the Windows run to the owner's machine; say so in the report.

### Task 1: The bot's flight

**Files:** create `src/Dimenship.Shell/HoverFlight.cs`, `HoverEye.cs`; tests beside them in `tests/Dimenship.Shell.Tests`.

```csharp
public enum HoverAct { Fly, Look, Rise, Grip, Cling, Drop }
public sealed record HoverLeg(HoverAct Act, (int X, int Y) From, (int X, int Y) To, int Start, int End);   // permille of the work
public readonly record struct HoverPose(double X, double Y, double Tilt, double ThrusterTilt, double Heading, double Clamp, double Thrust);
public static class HoverFlight
{
    public const int NominalWorkMs = 40_000;
    public const double GripGap = 5, DropDip = 12, MaxTiltDegrees = 14, MaxOvershoot = 8;
    public static HoverPose At(IReadOnlyList<HoverLeg> legs, double permille);
    public static (double X, double Y) Drift(long idleMs, double airborne);
}
```

**The math**, which the tests do not determine:
- `S(u) = 6u⁵ − 15u⁴ + 10u³`, clamped to 0–1. `B(u) = 64u³(1−u)³`, zero outside 0–1.
- **Fly**: `S(u / 0.85) + o·B((u − 0.6) / 0.4)`, `o = min(0.04, MaxOvershoot / distance)`: one overshoot, then rest.
- **Rise**: `S(u)` to `GripGap` below `To`. **Grip**: `Clamp` 0→1 over u 0–0.35, the gap closed over 0.35–0.8 with one 1-unit
  settle, `Thrust` 1→0 over 0.8–1. **Cling**, **Look**: stand at `From`.
- **Drop**: `Thrust` 0→1 over u 0–0.3, `Clamp` 1→0 over 0.3–0.45, then down by `S` plus `DropDip·B`.
- **Tilt**: horizontal acceleration by central difference over ±80 ms, then `MaxTiltDegrees · tanh(a / 180)`; zero while
  `Clamp > 0`. `ThrusterTilt` is 1.8 × the tilt 80 ms later.
- **Heading** is the current or last Fly leg's direction; a reversing leg turns over its first 12% by `cos(π·S)`.
- Outside the legs, the nearest leg's end, at rest. `Drift` is two sines, 1.5 units at most; `idleMs` 0 gives (0, 0).
- **The eye** (`HoverEye.At`) turns toward its gaze (`East`, `West`, `Below`, `Door`, `Cleaner`) over 900 ms by `S`, blending
  from what the gazes before it answer now, so a moving target or an early change never makes it jump. Always the lower half.

- [x] Write the tests, see them fail, implement, see them pass:
  `NothingJumps_BetweenNeighbouringMoments` (3 units and 1.5° per 0.25 permille); `ItLeans_WheneverItSpeedsUpOrSlows`;
  `ItOvershootsOnce_AndEasesBack`; `TheThrustersLead_AndSwingFurther`; `FromTheGripToTheRelease_ItDoesNotMove`;
  `ThrustersLight_BeforeTheClampsLetGo`; `TheThrustersGoDark_OnlyOnceItIsHeld`; `GoingBack_ItTurnsRound`;
  `OutsideTheLegs_ItRests`; `TheDrift_IsStill_WhenHeldOrWithNoIdleTime`; `TheEye_NeverSnaps`;
  `TheEye_LooksStraightAtHer_OnceItHasTurned`. If a bound fails, change the curve's constants and not the bound.
- [x] Commit `feat: a bot's flight leans, overshoots once and holds still on a ceiling`

### Task 2: The cleaner's walk

**Files:** create `src/Dimenship.Shell/CleanerGait.cs` and its tests.

```csharp
public sealed record WalkLeg((int X, int Y) From, (int X, int Y) To, int Start, int End);   // the same place twice is a stop
public readonly record struct LimbPose(double Upper, double Lower);
public readonly record struct WalkPose(double X, double Y, double Bob, LimbPose Near, LimbPose Far, double Arm, double Wheel);
public static class CleanerGait
{
    public const double Stride = 44, UpperLeg = 21, LowerLeg = 21, HipHeight = 39, WheelRadius = 4;
    public static WalkPose? At(IReadOnlyList<WalkLeg> legs, double permille);        // null outside the walk
    public static (double X, double Y) Foot(WalkPose pose, LimbPose leg, int direction);
}
```

Speed ramps over a leg's first and last 12%. The stride stretches so a leg is a whole number of half strides. A foot stands for
60% of its cycle, moving back relative to the hip exactly as far as she goes on, and swings by `S` with a lift of 5. Two-bone
IK gives the angles. At a stop both feet are flat.

- [x] Tests: `TheStandingFoot_DoesNotSlide`; `HerFeet_NeverGoThroughTheFloor`; `SheStandsOnBothFeet_WhenSheStops`;
  `SheIsInTheCorridor_OnlyWhileSheWalks`; `TheCartsWheels_TurnAsFarAsSheGoes`.
- [x] Commit `feat: a cleaner's feet stand still under her`

### Task 3: Actors drawn in jointed pieces

**Files:** create `src/Dimenship.Shell/RigSerializer.cs` (with `RigPose`), `glyphs/evidence_bot.json` with
`evidence_dome.svg`, `evidence_thruster.svg`, `evidence_fin.svg`, `evidence_antenna.svg`, `evidence_clamp.svg`, and
`glyphs/cleaner.json` with her body, arm, upper leg, lower leg, cart (the mop stands in it) and wheel.

- The loader follows `SceneArtSerializer`'s contract: every problem is a warning naming the part, and any problem yields no rig.
- `RigPose.Place(art, root, rootAngle, heading, angles)` gives each part's place and angle, parents first.
- The eye is a dot the stage draws on the dome's edge, so the sidecar gives the dome's arc and not an eye piece.

- [x] Tests: one good sidecar and one broken thing at a time; `AChild_FollowsItsParentsTurn`; `AMirroredRig_MirrorsItsJoints`;
  `EveryShippedRig_Loads_AndNamesThePartsTheStagePoses`; `TheBot_IsTheSizeOfALight` (48 × 14, clamps folded); `EveryRigPiece_IsWellFormed_AndWhite`.
- [x] Draw the pieces and look at each one, enlarged and at feed size. Import once so the `.import` files are written.
- [x] Commit `feat: an actor can be drawn in jointed pieces, and the bot and the cleaner are`

### Task 4: The covert trip and the redrawn corridor

**Files:** create `src/Dimenship.ShellModel/Missions/CovertTrip.cs`; modify `MissionTimeline.cs`, `DemoTimelines.cs`,
`SceneArtSerializer.cs`, `native_day_behind.{svg,json}`; delete
`CorridorWatch.cs`, `MissionProgram.cs`, `CorridorWatchTests.cs`, `patrol.svg`.

```csharp
// TimelineEventKind: append Hover, Look, Rise, Grip, Cling, Drop. Members are appended, never inserted; the dead ones go only if nothing saves them.
public sealed record Span(int Start, int End);
public sealed record CovertPose(bool Recording, int DisguisePermille, int TimecodeSeconds);
public sealed record CovertTrip(Span DisguiseOn, Span DisguiseOff, Span Recording, IReadOnlyList<Span> Ripples,
    IReadOnlyList<TimecodeKey> Timecode, IReadOnlyList<Gaze> Gazes) { public CovertPose At(int permille, int subPermille); }
public sealed record TimecodeKey(int Permille, int Seconds);
// MissionTimeline gains Covert and loses Patrol, Cover, HiddenPermille; StagePose gains Covert (in Equals and GetHashCode) and loses Alarm, PatrolInFocus.
// SceneArt loses PatrolSight and gains: "craft": "ghost" | "standing" (default), "focusY", "lights": { "width", "depth", "at": [x…] }.
```

**The trip**, in permille; `PhaseSubPermille` already reads finer than this, so no new clock is needed:

- Bot: Hover `behind`→`hover` 0–65, Look 65–80, Hover →`under` 80–145, Rise →`perch` 145–170, Grip 170–185, Cling 185–825,
  Drop →`under` 825–850, Hover →`behind` 850–1000.
- Disguise on 185–220, off 790–825. Recording 220–790. Ripples 0–50 and 920–1000 (950 in the draft, by which time the bot has reached the line).
- Cleaner: `cleaner_in`→`cleaner_stop` 305–550, stop 550–600, →`cleaner_out` 600–695. (Task 7b replaces this walk and its places.)
- Timecode: 220 = 01:59:00, 300 = 02:14:00, 700 = 02:14:16, 790 = 02:29:00, linear between.

**The places:** ceiling y 78, floor y 240. `landing` (165, 150), `ripple` (262, 130), `behind` (200, 130), `hover` (450, 130),
`under` (700, 130), `perch` (700, 85: the dome's middle), `cleaner_in` (1290, 240), `cleaner_stop` (700, 240), `cleaner_out`
(472, 240). `lights` 48 × 14 at 400…1400. `focusY` 160, `viewHeight` 240.

- [x] Tests in `CorridorTripTests`, on the shipped sidecar: `TheTrip_TilesTheWork`; `NothingJumps_OnTheShippedCorridor`;
  `ItIsNeverDisguised_WhileItFlies`; `TheDisguiseIsWhole_BeforeSheAppears_AndUntilSheHasGone`; `TheRecording_CoversHerWholeWalk`;
  `TheBot_HangsAsALightDoes_AndMeetsNone` (size, ceiling line, a clear gap to each light); `SheStopsJustBeneathIt`;
  `SheWalksUnhurried`; `TheTimecode_RunsFrom0159To0229_AndNeverBack`; `WhileSheIsThere_ASecondIsASecond`;
  `AtBothEnds_ItIsWhollyBehindTheRipple`; `TheLights_AreWhereTheDrawingDrawsThem`; `TheRift_IsAsItWas`.
- [x] Implement, then redraw the corridor and look at it at 1600 × 300 and at feed size.
- [x] Make the Godot side compile: the patrol, its sight, ring and glance leave `MissionScene`, the feed and the card. The
  old bot glyph flies the new path until Task 6.
- [x] Commit `feat: the corridor trip is covert and has no guard`

### Task 5: The ghost craft, the ripple, and stills to judge by

**Files:** create `dimenship/scripts/ui/missions/{CovertStage,GhostCraft,RippleGate}.cs`, `dimenship/scripts/rehearsal/TripStills.cs`.

- The ripple's reveal is a clipping container whose edge is the ripple's line. No shader is added.
- `--trip-stills DIR` saves the trip every 10 permille, started only by its switch. It needs a window, so it runs under Xvfb.
- [x] Build, run the stills, look at the arrival and the departure. Check the Rift is as before. (The rehearsal recorded here and
  on `master`: the Rift's trip is the same picture, pixel for pixel.)
- [x] Commit `feat: the craft ghosts beside the corridor and a ripple opens for the bot`

### Task 6: The bot, its disguise and the cleaner on the stage

**Files:** create `RigView.cs`, `LightCone.cs`; modify `CovertStage`, `MissionScene`, `MissionFeedView`, `MissionCard`,
`MissionArtLibrary`; delete `bot.svg`, `cleaner.svg`.

- In flight: `GlassRim` over a body filled with the panel's ground, so wall lines stop at it. Disguised: a light's colour,
  brightness and cone, from the sidecar's `lights`. `DisguisePermille` blends the two and folds thrusters, fin and antenna.
- The lens is drawn in every state. The header reads `RECORDING · DISGUISED · 02:14:07`.
- `focusY` fixes the window's height; the camera still follows along x. Below `LocatorPx` wide the locator stands in.
- [x] Look at the stills in order, at feed size and at a card's: can you say which light is ours, and only by the lens?
- [x] Check reduce motion, a paused feed and a dragged console. (Under reduce motion one moment is one picture, however it is
  reached. A console under about 190 pixels at 1536 wide crops the ceiling, and the bot with it; the default is 250.)
- [x] Commit `feat: the evidence bot hides as one of the corridor's lights`
- [x] **The owner's first look**, before Task 8: movement, size, the extra light, the timecode. Approved 2026-12-23, the lab's
  door aside (Task 7a); the perch stays.

### Task 7: Fitting the camera

**Files:** create `src/Dimenship.ShellModel/CameraFit.cs`; modify `MakeHereModel.cs`, `LoadoutCatalog`, `LoadoutLibrary`,
`LoadoutModel`, `LoadoutsFocus`, `LoadoutSidePanel`, `LoadoutStrip`, `MakeControls`, `ShellContext`, `ShellRoot`; replace
`surveyor_frame.{svg,json}`; add `fittings/{high_res_evidence_camera,active_camouflage}.svg`; delete `evidence_collector.svg`.

```csharp
public static class CameraFit
{
    public const string Fitting = "high_res_evidence_camera";
    public static bool Allows(ItemId item, string? tool);            // any item but the evidence bot always may
    public static string OpensWith(WorldSnapshot snapshot);          // the camera if an evidence bot is stored, aboard or on order
}
// MakeHereModel: a fourth delegate, Func<ItemId, bool> mayOrder; `Held` is true for a refused item, and Place() then sends nothing.
// ShellContext: string EvidenceTool, for the session.  LoadoutDraft: string? OpenSocket.  AssembleState: append NeedsCamera.
```

- `Locked` splits into the frame's lock and a socket's lock, and every way to edit a socket asks the second: take, clear,
  `Delete`, undo, redo. `NeedsCamera` ranks after QUEUING and HANGAR FULL, and entering it disarms the gate.
- The Investigation socket kind goes, and the templates and fittings change as Decision 8 says.
- [x] Tests: `AnEvidenceBot_CannotBeOrdered_WithoutItsCamera`; `AnyOtherItem_CanAlwaysBeOrdered`;
  `AFreshVessel_OpensWithTheGripper`; `AWorldWithAnEvidenceBot_OpensFitted_WhereverTheBotIs`;
  `NothingButAssemble_OrdersAnEvidenceBot`. (Built without `MakeHereModel`'s
  fourth delegate: neither MAKE HERE nor a program can make a bot, so ASSEMBLE alone asks.)
- [x] Look at Robotics at 1280 × 720 and at a factory's MAKE form, with the camera in and out.
- [x] Commit `feat: the evidence bot cannot be ordered until its camera is fitted`

### Task 7a: The doors match

The owner, 2026-12-23: the doors should look uniform. Today they are three designs in four places: the stairwell 56 × 100 with
a push bar, the offices 60 × 96 with one pane, the lab 80 × 114, double, with two.

**Files:** modify `native_day_behind.svg`, the `notes` of `native_day_behind.json`, `CorridorTripTests.cs`, and the spec's Decision 6.

- **One door, drawn four times**, at the centres it has now: 472 (stairwell), 650 (office), 1290 (lab), 1500 (office). For a
  centre `c`: jambs and head `c−30…c+30`, y 120 to 224; one pane 36 × 28 at (`c−18`, 134); one handle, a circle of 2 at
  (`c+22`, 176). The lab's second leaf and the stairwell's push bar go.
- **What a door is for is said beside it, never by its shape.** The lab and the stairwell get the same sign over the head,
  40 × 8 at (`c−20`, 106); the lab keeps its keypad, 10 × 18 at (1326, 160). The offices have neither.
- The rail and the skirting break at the new jambs, 442 to 502 and 1260 to 1320, and nowhere else: the keypad hangs below the rail.
- Each door is written out in full: no `<use>`, no transform, so it stays inside `SvgStrokes`' subset.
- No centre moves, so the cleaner's places, her pace and the timeline do not change, and the viewfinder's `DoorFrame` still holds
  the lab's door and its sign.
- [x] Write `EveryDoor_IsTheSameDoor` (at each centre the drawing holds the same frame, pane and handle, moved along x, and there
  are four frames) and `SheComesAndGoes_ByADoorsMiddle` (`cleaner_in` 1290, `cleaner_out` 472). See the first fail, redraw,
  see both pass.
- [x] Import, run the stills, and look at the feed and the card: do the four read as one door, and can the lab still be told
  from the offices while the viewfinder waits on it?
- [x] Say so in the spec's Decision 6, which keeps the doors' places but not their shapes.
- [x] Commit `feat: every door in the corridor is the same door`
- [x] **Changed at the owner's first look**: the lab is a double door again, in the same style and height. It is the same leaf
  twice, centred at 1260 and 1320, the second mirrored; its keypad moves to (1357, 164), the rail and skirting break at 1230 and
  1350, and the viewfinder's `DoorFrame` widens from 100 to 140. The test is now `EveryDoor_IsMadeOfTheSameLeaf`.

### Task 7b: She goes through the door

The owner, 2026-12-23, on seeing the demo played: the text has her open the door and go through it, and the picture had her try
it and walk past. Spec Decision 5 says what she does now.

- [x] `CleanerErrand` and `DoorLeaf` (`Dimenship.Shell`), `CovertTrip.Errand` and the lab door's two spans, the mop a piece of its own.
- [x] `CovertStage` draws both doors open over the artwork's shut ones, hides her past the jamb, and leaves the mop in place.
- [x] Tests: her hand is on the handle as it opens, the mop is in her hand until it is planted, and the door is open at the end.

## Task 7c: The review of her walk

- [x] She turns through a front view and never narrows away; her walk bobs and rocks; her arms are jointed.
- [x] The mop is lifted out head down, planted with both hands in front of the leaf, and drawn as a mop.
- [x] The wall clock runs, the time stands beside REC, and the empty stretches are shorter.
- [x] The viewfinder stops at the stairwell door, and nothing shows beneath its open leaf.

## Task 8: The demo's path

**Files:** modify `PublisherDemo`, `DemoPlaythrough`, `DemoDirector`, `Beat`, `DemoPorts`, `DemoOverlay`, `PresenterKit`,
`RehearsalReport`, `Autopilot`; redraw `demo/corridor.svg`; re-record `demo/checkpoints/*`.

- `docs/design/story.md` takes Decision 9's words first.
- `DemoState` gains `CameraFitted`; the presenter's fast-forward passes the same reading, or F8 would run past the first objective.
- The autopilot opens the Tool socket, takes the camera, then assembles.
- **The camera's objective comes first, so the bot's moves to index 1.** `DemoPlaythrough` orders the bot on
  `!director.Ticks[0]`; left alone it would find the camera ticked and never order. It must ask `Ticks[1]`.
- The beat's hint must name the fit: *Open Robotics, select Evidence Bot, click its Tool socket and take the High-Res Evidence
  Camera, then press ASSEMBLE.*
- `corridor.svg`'s doors follow Task 7a: the stairwell's is one leaf, standing ajar on the mop. The view
  looks west from the bot's own place, so the lab is behind it and not in the picture.
- `ReplyLagTicks` is measured again by its own rule. Targets: `evidence_bot` 0:45 → 1:00, total 9:30; `watch` keeps 1:45.
- [x] Tests: the beat holds until the camera is in; the playthrough flies one corridor trip; targets sum to 9:30. The recorded
  checkpoints match, which the existing test holds. `PublisherDemoTests` (the beat's body, its single objective, its hint) and
  `RehearsalTests` (the 9:15 total) pin the old words and numbers, and change with them.
- [x] Commit `feat: the demo gives its bot a camera before it sends it`

### Task 9: The rehearsal and the notes

- [x] Run every suite's quick and Medium tests, and `Dimenship.Replay.Tests`' and ShellModel's Slow ones, side by side.
- [x] Export, verify the checkpoints (twelve `ok` lines), rehearse, and fix what it finds. (Clean, 4:44, headless on Linux from
  the project. The checkpoints recorded again are the same files, since a fitting is in no world.)
- [ ] Rehearse the exported build on a Windows machine with `tools/rehearse.sh`.
- [x] Update the presenter's sheet (beat 6 gains the camera and 1:00, the total 9:30; the corridor trip's row and its *What to say*
  still have the drone and the pillar), `art-direction.md` (the glyph lists), and each `CLAUDE.md` that names what
  changed. `grep -rniE "corridorwatch|missionprogram|patrol|pillar's shadow"` then finds only records.
- [x] Commit `docs: the notes and the presenter's sheet say what the corridor trip is now`
- [ ] **The owner's second look**, in the running game. Then the spec's and this plan's Status become Built, and #95 is updated.
