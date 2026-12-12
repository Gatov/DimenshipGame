# Publisher Demo 6: The Glass Look and the Story Art Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Draft

**Goal:** A briefing rises from the bottom of the shell as tilted glass and swings upright. Its line
art then draws itself like a laser trace, and its text flickers on. The intro, lawyer and evidence
plates get their real line art, drawn on in sequence beside their sentences, and a mission scene
traces itself as its trip opens.

**Architecture:**
- **The rules are pure, in `Dimenship.Shell`, and tested without an engine:**
  - `SvgStrokes` reads a line-art SVG into strokes in document order: polylines in artwork units,
    with each stroke's width.
  - `StrokeTrace` answers how much of a drawing is drawn at a permille, and where the laser's head
    is.
  - `GlassMotion` is the briefing's reveal: the timing of rise, trace and flicker, the geometry of
    the rising slab, and which text row is lit.
  - `PlateSequence` is a plate's reveal: one art, then its sentence, then a hold, then the next.
- **The Godot layer draws what those answer.** `LaserArt` draws the partial strokes as vectors
  while tracing, then hands over to the same rasterised SVG through the projection glow that every
  other piece of line art uses, so a finished trace looks exactly like the art it traced. The
  rising slab is a drawn trapezoid of glass, not the panel itself: the spec has the panel's content
  appear only once it settles, so nothing but glass ever moves. No viewport, no 3D, and the frost
  shader keeps sampling the screen it was written for.
- **Reveal time is wall time, and presentation only.** No kernel reading or trip moment depends on
  it, and the mission animation still follows ticks.

**Tech Stack:** Godot 4.7.1 .NET, C#, .NET 8, NUnit 4.5.1, System.Xml.Linq, hand-written SVG.

**Spec:** `docs/superpowers/specs/2026-12-11-publisher-demo-design.md` (Decisions 1, 3 and 12, and
the workstreams "Glass briefing panel: rise, perspective, laser draw, objectives, skip" and
"Intro, lawyer and evidence plates").

## Why

Plan 2 built the briefings flat, and Plan 5 left the laser draw-on and the tilted rise here
(`BriefingPanel` and `StoryPlate` both say so). The demo plays end to end. What it lacks is the
first impression D3 is written around, "rising glass, laser line art", and the plates' art. A
plate today shows an empty frame reading `ART: intro silhouettes`.

**Calls made here, each open to the owner's correction:**
- **The perspective tilt is kept.** It is first on the spec's cut list, but five of six build plans
  are done with two months to the meeting.
- **No callouts.** D3 lists "a line-art schematic with callouts". A callout needs a placement
  sidecar per drawing and a leader layout, and the body text already names what a callout would
  point at. Cost if wrong: one sidecar format, which `FrameArtSerializer` shows the way to.
- **The art is reused where it already fits.** The bot beats show the Hauler and Surveyor frames,
  the Rift beat shows the Rift scene, and the archive beat shows the archive scene. Only two new
  briefing drawings are needed: the launch pad and the program card. The debrief has no art,
  because its rule trace is the picture.
- **The intro is four separate drawings on one shared canvas.** They are not one drawing split
  into parts. Each file draws its silhouette in its own region, so the four overlay as one
  composition, and a sentence pairs with a file by position.
- **Every new demo drawing uses a `1280x720` viewBox**, the plate frame's 16:9.

## Global Constraints

- Godot 4.7.1 with C#, .NET 8, and every repository rule in `CLAUDE.md`.
- **`Dimenship.Core` gets no change.** Neither does `dimenship/content/`.
- **The checkpoints are not expected to change.** Beat text and art are not in a checkpoint. If
  `TheShippedCheckpoints_AreWhatRecordingGivesToday` fails, re-record them with
  `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`
  and never edit one by hand.
- **No hard-coded colours.** Everything comes from `ShellPalette`, and a palette alias is declared
  below its source.
- **Art is "white strokes only, colour and glow left to the projection shader"** (D12), in the
  register of `dimenship/assets/loadouts/frames/`:
  - `fill="none" stroke="#ffffff"`, round caps and joins, no text.
  - Each SVG gets a `.svg.import` sidecar reading `[remap]` / `importer="keep"`, as
    `dimenship/assets/missions/glyphs/bot.svg.import` does.
- **The traceable subset**, which is what `SvgStrokes` reads and every shipped line art must stay
  inside:
  - Elements: `svg`, `g`, `path`, `line`, `polyline`, `polygon`, `rect` (with optional `rx`/`ry`),
    `circle` and `ellipse`. XML comments are allowed.
  - Path commands: `M L H V C S Q T A Z`, absolute and relative.
  - Attributes read: `viewBox` (on the root, `0 0 W H` with positive integers), `transform`
    (`translate`, `rotate`, `scale`, `matrix`), `stroke` (`none` skips a shape),
    `stroke-width` and `stroke-dasharray`, the last three inherited.
  - Anything else is refused by name, never skipped in silence.
- **Pace** (D3): "the first panel gets the full rise (about one second); later ones about half that.
  Any click or key finishes the animation at once." "It must never feel slow."
- **Reveal order** (D3): the panel rises, "only once it has settled does the line art draw itself
  like a laser trace, then the text, callouts and objective list flicker on."
- **"The shell behind it dims and frosts"** (D3).
- **The intro** (D1 beat 0): "line-art silhouettes drawn on in sequence, one sentence at a time".
- **Placeholder text stays placeholder.** The intro, the lawyer's words and the fragment are the
  owner's (D1). New intro lines start `[PLACEHOLDER]`.
- **Formatting:**
  - Test names are sentences with underscores between clauses.
  - Doc comments explain why, and name the failure they prevent.
  - Commits use `feat:`, `test:`, `docs:` or `refactor:`, then a lowercase declarative sentence and
    a prose body, ending with these trailers:

    ```
    Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
    Claude-Session: https://claude.ai/code/session_018KVEmHKVAWPozVYzsgGhzK
    ```
- **Work on branch `claude/publisher-demo-6`, cut from `master`.**

## Review Focus

1. **The presenter presses Enter or clicks during a rise.** The reveal finishes at once and the
   briefing is not acknowledged: the press is spent on the skip. Covered by Task 7's input rule and
   its driven check.
2. **The presenter presses F5–F8 or Space during a reveal.** F5–F8 still jump or fast-forward,
   and Space still pauses the vessel and also finishes the reveal. Covered by Task 7.
3. **The owner writes the intro with three or five sentences against four drawings.** The extra
   sentences show with no new art, and the extra drawings trace with no new sentence. Nothing
   throws, and CONTINUE comes once everything is shown. Covered by Task 3's `PlateSequence` tests.
4. **Art missing, outside the subset, or failing to rasterise in the export.**
   - A plate keeps its sentences and CONTINUE, and its frame names the problem.
   - A briefing shows without its art strip.
   - A drawing outside the subset still shows, faded in instead of traced.
   - Each problem is warned once, and nothing crashes.

   Covered by Task 1's parser tests, Task 6's fallbacks and Task 9's corrupt-file run.
5. **The window resized, or a split dragged, mid-rise; or a new beat arriving mid-reveal.** The
   slab lands on the panel's current rect. A new beat starts its own reveal from zero, and nothing
   of the old one stays hidden. Covered by Task 7.

---

### Task 1: Line-art SVG read into strokes

**Files:**
- Create: `src/Dimenship.Shell/SvgStrokes.cs`
- Modify: `tests/Dimenship.Shell.Tests/Dimenship.Shell.Tests.csproj`. Copy every line-art SVG
  beside the binary:
  `<None Include="..\..\dimenship\assets\**\*.svg" Exclude="..\..\dimenship\assets\icons\**" LinkBase="assets" CopyToOutputDirectory="PreserveNewest" />`.
  The icons are filled glyphs, not line art, and are never traced.
- Test: `tests/Dimenship.Shell.Tests/SvgStrokesTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record SvgStroke(IReadOnlyList<(float X, float Y)> Points, float Width)`: an
    open polyline in artwork units, at least two points. A closed shape repeats its first point
    last. `Width` is after transforms (the stroke width times the square root of the absolute
    determinant).
  - `public sealed record SvgDrawing((int Width, int Height) Canvas, IReadOnlyList<SvgStroke> Strokes)`,
    with strokes in document order.
  - `public sealed record SvgDrawingResult(SvgDrawing? Drawing, IReadOnlyList<string> Warnings)`.
    `Drawing` is null exactly when there are warnings, which is `SceneArtSerializer`'s contract.
  - `public static class SvgStrokes { public const float FlattenStep = 4f; public static SvgDrawingResult Parse(string? svg); }`

**Rules decided here:**
- **Curves and arcs are flattened** to `max(2, min(64, ceil(estimate / FlattenStep)))` segments.
  The estimate is the control polygon's length for a Bézier and the arc length for an arc.
- **An arc follows the SVG spec's endpoint-to-centre conversion**, with radii scaled up when too
  small.
- **A dashed stroke becomes one `SvgStroke` per dash.** Dashes are measured along the polyline, an
  odd-length array repeats once (per SVG), and a zero-length dash is dropped.
- **The canvas comes from `viewBox` only.** A missing or non-integer viewBox, or one not starting
  `0 0`, is a warning.

- [ ] **Step 1: Write the failing tests**

```csharp
private static SvgDrawing Drawn(string body, string root = "") =>
    SvgStrokes.Parse($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 100 50\" {root}>{body}</svg>").Drawing!;

[Test] public void ALine_IsOneStrokeOfTwoPoints()
{
    var d = Drawn("<line x1=\"0\" y1=\"0\" x2=\"10\" y2=\"0\" stroke-width=\"2\"/>");
    Assert.That(d.Canvas, Is.EqualTo((100, 50)));
    Assert.That(d.Strokes.Single().Points, Is.EqualTo(new[] { (0f, 0f), (10f, 0f) }));
    Assert.That(d.Strokes.Single().Width, Is.EqualTo(2f));
}
[Test] public void ARect_IsAClosedStrokeOfFiveCorners()               // (0,0)(10,0)(10,5)(0,5)(0,0) for x=0 y=0 width=10 height=5
[Test] public void ACircle_IsClosed_WithEveryPointOnItsRadius()      // within 0.01; first == last; >= 16 points
[Test] public void RelativeAndAbsoluteCommands_DrawTheSameShape()    // "M10 10 L20 10 V20 H10 Z" vs "M10 10 l10 0 v10 h-10 z"
[Test] public void ACubic_EndsOnItsEndPoint_AndStaysInsideItsHull()
[Test] public void AnArc_EndsOnItsEndPoint_AndKeepsItsRadius()       // "M0 50 A50 50 0 0 1 100 50": every point 50 ± 0.5 from (50,50), y <= 50.01
[Test] public void AGroupTransform_AppliesToItsChildren()            // <g transform="translate(10 5) rotate(90)"> line (0,0)-(10,0) -> (10,5)-(10,15)
[Test] public void AScale_ScalesTheWidth()                           // scale(2), stroke-width 3 -> Width 6
[Test] public void StrokeWidth_IsInherited_AndAChildOverridesIt()
[Test] public void ADashedLine_IsOneStrokePerDash()                  // line 0..10, dasharray "2 3" -> [0,2] and [5,7]; the dash at 10 has no length and is dropped
[Test] public void StrokeNone_DrawsNothing()
[Test] public void AnElementOutsideTheSubset_IsRefusedByName()       // <text> -> Drawing null, a warning containing "'text'"
[Test] public void NoViewBox_IsRefused()
[Test] public void NotXml_IsRefused()
[Test] public void Empty_IsRefused()

private static IEnumerable<string> ShippedLineArt() =>
    Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "assets"), "*.svg", SearchOption.AllDirectories)
        .Select(path => Path.GetRelativePath(AppContext.BaseDirectory, path));

[TestCaseSource(nameof(ShippedLineArt))]
public void EveryShippedLineArt_TracesWithNoWarnings(string file)
{
    var result = SvgStrokes.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file)));
    Assert.That(result.Warnings, Is.Empty, file);
    Assert.That(result.Drawing!.Strokes, Is.Not.Empty, file);
}
```

  Today that source is the two frames, the two scenes and the three glyphs: the scenes use `A`,
  `C`, a `rotate` and `stroke-dasharray`, and the patrol uses `A`.
- [ ] **Step 2: Run them and watch them fail.** Run
  `dotnet test tests/Dimenship.Shell.Tests --filter "FullyQualifiedName~SvgStrokesTests"`.
  Expected: a compile failure naming `SvgStrokes`.
- [ ] **Step 3: Implement `SvgStrokes.Parse`** with `XDocument.Parse`, walking elements
  recursively with an inherited state (a 3x2 matrix, the width, the dash array and stroke-none).
  The doc comment names the subset and why it is refused rather than skipped: a silently dropped
  shape traces a drawing the artist did not draw.
- [ ] **Step 4: Run the Shell suite.** Expected: all green, with seven shipped files in the
  `TestCaseSource`.
- [ ] **Step 5: Commit**, with the subject `feat: a line-art svg is read into the strokes a laser would trace`.

---

### Task 2: How much of a drawing is traced

**Files:**
- Create: `src/Dimenship.Shell/StrokeTrace.cs`
- Test: `tests/Dimenship.Shell.Tests/StrokeTraceTests.cs`

**Interfaces:**
- Consumes: `SvgDrawing` and `SvgStroke` (Task 1).
- Produces:
  - `public sealed record TraceFrame(IReadOnlyList<SvgStroke> Drawn, (float X, float Y)? Head)`.
  - `public static class StrokeTrace { public static float Length(SvgDrawing drawing); public static TraceFrame At(SvgDrawing drawing, int permille); }`
- **Rule:** the trace runs through the strokes in document order at a constant speed along their
  total length, so a long line takes longer than a short one, as a laser would. A partial stroke
  ends on an interpolated point, and `Head` is that point. `Head` is null at 0 and at 1000, and
  `permille` is clamped to 0..1000.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void AtZero_NothingIsDrawn_AndThereIsNoHead()
[Test] public void AtAThousand_EveryStrokeIsDrawnWhole_AndThereIsNoHead()   // Drawn equals Strokes, element by element, by sequence
[Test] public void APartialStroke_EndsOnItsHead_PartWayAlongItsSegment()    // one line (0,0)-(10,0) at 250 -> Drawn [(0,0),(2.5,0)], Head (2.5,0)
[Test] public void Halfway_OverTwoEqualStrokes_DrawsTheFirstWhole()
[Test] public void TheDrawnLength_NeverShrinks_AsThePermilleRises()        // a hand-built three-stroke drawing, 0..1000 step 7
[Test] public void OutOfRange_IsClamped()                                  // -5 behaves as 0, 1200 as 1000
```

- [ ] **Step 2: Run them and watch them fail** (a compile failure naming `StrokeTrace`).
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the Shell suite.** Expected: all green.
- [ ] **Step 5: Commit**, with the subject `feat: a drawing can be traced to any permille, with the laser's head where it stops`.

---

### Task 3: The timing of a briefing's reveal and a plate's sequence

**Files:**
- Create: `src/Dimenship.Shell/GlassMotion.cs` (holds `GlassStage`, `GlassPace`, `GlassMoment`
  and `GlassMotion`)
- Create: `src/Dimenship.Shell/PlateSequence.cs` (holds `PlatePace`, `PlateMoment` and
  `PlateSequence`)
- Test: `tests/Dimenship.Shell.Tests/GlassMotionTests.cs`,
  `tests/Dimenship.Shell.Tests/PlateSequenceTests.cs`

**Interfaces:**
- Produces:
  - `public enum GlassStage { Rising, Tracing, Flickering, Settled }` (append-only).
  - `public sealed record GlassPace(int RiseMs, int TraceMs, int FlickerMs)`, with
    `public static GlassPace First { get; } = new(1000, 600, 200)` and
    `public static GlassPace Later { get; } = new(500, 300, 120)`.
  - `public readonly record struct GlassMoment(GlassStage Stage, int RisePermille, int TracePermille, int FlickerPermille)`.
  - `GlassMotion`:
    - `public static long Total(GlassPace pace, bool hasArt)`.
    - `public static GlassMoment At(GlassPace pace, bool hasArt, long elapsedMs)`.
    - `public static (float X, float Y)[] Slab((float X, float Y, float W, float H) target, float drop, int risePermille)`
      gives the corners TL, TR, BR, BL.
    - `public static bool FlickerOn(int flickerPermille, int row, int rows)`.
    - `public const int TiltInsetPermille = 180, ForeshortenPermille = 450`.
  - `public sealed record PlatePace(int TraceMs, int FlickerMs, int HoldMs)`, with
    `public static PlatePace Default { get; } = new(700, 150, 1800)`.
  - `public readonly record struct PlateMoment(int Step, int TracePermille, int FlickerPermille, bool Done)`.
  - `PlateSequence`:
    - `public static long Total(PlatePace pace, int arts, int lines)`.
    - `public static PlateMoment At(PlatePace pace, int arts, int lines, long elapsedMs)`.

**Rules decided here:**
- **The stages run back to back:** rise, then trace, then flicker. With no art the trace takes no
  time. A negative elapsed reads as 0, and past the total is `Settled` with every permille at
  1000.
- **The slab.** `p = 1 - (1 - t)^3` with `t = risePermille / 1000`, which is ease-out.
  - The bottom edge sits at `target.Bottom + drop * (1 - p)`.
  - The height is `target.H * (1 - ForeshortenPermille/1000 * (1 - p))`, grown up from the bottom
    edge.
  - The bottom corners keep the target's x.
  - Each top corner is inset by `target.W * TiltInsetPermille/1000 * (1 - p)`: the far edge of a
    pane tilted back.
  - At 1000 the corners are the target rect exactly.
- **The flicker.** Row `r` of `n` starts at `s = r * 500 / n`. It is on in `[s, s+150)`, off in
  `[s+150, s+250)`, and on from `s+250`. At 1000 every row is on, and at 0 none is.
- **A plate's steps.** There are `max(arts, lines)` steps. Step `i` traces art `i` (if any) over
  `TraceMs`, then flickers line `i` (if any) over `FlickerMs`, then holds `HoldMs`, except after
  the last step. In step `i`, earlier arts are whole and earlier lines are on. `Done` is true at
  and past the total, and with no arts and no lines it is true at once.

- [ ] **Step 1: Write the failing tests**

```csharp
// GlassMotionTests
[Test] public void TheStages_RunRiseThenTraceThenFlicker_AtTheFirstPace()   // 0 Rising/0; 1000 Tracing/0; 1600 Flickering/0; 1800 Settled
[Test] public void WithNoArt_TheTraceTakesNoTime()                          // Total(First, false) == 1200; At(First,false,1000).Stage == Flickering
[Test] public void TheLaterPace_IsAboutHalfTheFirst()                       // Total(Later, true) * 2 <= Total(First, true) + 100
[Test] public void PastTheTotal_ItIsSettled_WithEverythingAtAThousand()
[Test] public void TheSlab_LandsExactlyOnItsTarget()                        // Slab(target, 300, 1000) == target's four corners
[Test] public void TheSlab_StartsBelowItsTarget_TiltedBack()               // at 0: bottom > target bottom; top edge narrower than bottom edge; height < target.H
[Test] public void TheSlab_OnlyEverRisesAndOpens_AsTheRiseGoesOn()          // bottom y never increases, top width never shrinks, 0..1000 step 10
[Test] public void EveryRow_IsLitAtTheEndOfTheFlicker_AndNoneAtItsStart()   // rows 1..8
[Test] public void AnEarlierRow_LightsBeforeALaterOne()

// PlateSequenceTests
[Test] public void TheIntro_TracesArtOne_ThenItsSentence_ThenHolds_ThenArtTwo()  // arts 4, lines 4: 0 -> Step 0 trace 0; 700 -> Step 0 trace 1000 flicker 0; 850 -> flicker 1000; 2650 -> Step 1 trace 0
[Test] public void TheLastStep_HasNoHold()                                      // Total(Default, 4, 4) == 4 * 850 + 3 * 1800
[Test] public void MoreLinesThanArts_ShowTheExtraLinesWithNoTrace()             // arts 1, lines 2: step 1 has TracePermille 1000 from its start
[Test] public void MoreArtsThanLines_TraceTheExtraArtsWithNoNewLine()           // arts 3, lines 1
[Test] public void NoArtAndNoLines_IsDoneAtOnce()
[Test] public void AtTheTotal_ItIsDone()
```

- [ ] **Step 2: Run them and watch them fail** (a compile failure naming `GlassMotion` and
  `PlateSequence`).
- [ ] **Step 3: Implement both.** The doc comments say the paces are tuned on the meeting laptop
  (D12), and that the numbers live here so the tuning is a one-line edit with its tests beside it.
- [ ] **Step 4: Run the Shell suite.** Expected: all green.
- [ ] **Step 5: Commit**, with the subject `feat: a briefing's rise, trace and flicker, and a plate's sequence, are timed in one place`.

---

### Task 4: The eight new drawings

**Files:**
- Create, each with a `.svg.import` keep sidecar, under `dimenship/assets/demo/`, every one with
  `viewBox="0 0 1280 720"`:
  - **`intro_1.svg` … `intro_4.svg`.** Four silhouettes for the premise, "framed for a murder,
    fled, 'I can't go back, but my machines can'". (1) A courtroom: a judge's bench and a gavel
    over an accused figure. (2) A figure running toward a torn seam in space. (3) The Dimenship, a
    vessel adrift in a strange stratum. (4) A craft descending with a small bot beneath it. Each
    file draws only inside its own quarter of the canvas, left to right (x 0–320, 320–640, 640–960
    and 960–1280), so the four overlay as one strip and none crosses another's strokes.
  - **`lawyer.svg`.** A head-and-shoulders portrait, three-quarter view, holding a message tablet.
    Restrained, about 40–80 strokes.
  - **`evidence.svg`.** A broken record shard with a scorched edge and a seal half visible on it.
  - **`launch_pad.svg`.** The pad seen from above: landing ring, clamps, a fuel line and the hold
    hatch, as a schematic.
  - **`program_card.svg`.** A rule card: a condition block joined by an arrow to an action
    block, with a second card behind it, as abstract blocks with no text.
- Test: covered by Task 1's `EveryShippedLineArt_TracesWithNoWarnings`, which picks up every new
  file.

**Interfaces:**
- Produces: the eight files at the paths above. Task 5 names them by path relative to
  `res://assets/`, for example `demo/intro_1.svg`.

- [ ] **Step 1: Author the eight SVGs** in the register (Global Constraints). Strokes 2–6 wide at
  this canvas, and every shape inside the traceable subset.
- [ ] **Step 2: Run the Shell suite.** Expected: `EveryShippedLineArt_TracesWithNoWarnings` now
  runs 15 cases, all green.
- [ ] **Step 3: Render a preview** of each through Godot (`Image.LoadSvgFromString` to PNG from a
  scratch headless script, never committed), look at every one, and fix what reads badly. Put the
  preview paths in the report for the reviewer.
- [ ] **Step 4: Commit**, with the subject `feat: the intro, the lawyer, the evidence and two briefings have their line art`.

---

### Task 5: A beat names its art

**Files:**
- Modify: `src/Dimenship.ShellModel/Demo/Beat.cs`
- Modify: `src/Dimenship.ShellModel/Demo/PublisherDemo.cs`
- Modify: `dimenship/scripts/ui/demo/StoryPlate.cs`. Only its one `ArtNote` read, which shows
  `ART: {string.Join(", ", beat.Art)}` until Task 6 replaces it.
- Modify: `tests/Dimenship.ShellModel.Tests/Dimenship.ShellModel.Tests.csproj` (the same `assets`
  copy as Task 1)
- Test: `tests/Dimenship.ShellModel.Tests/DemoArtTests.cs`

**Interfaces:**
- Consumes: the files from Task 4, and `SvgStrokes.Parse` (Task 1).
- Produces: `Beat`'s `string? ArtNote` becomes `IReadOnlyList<string> Art`, in the same position:
  paths relative to `res://assets/`, empty for none. The doc comment says it is drawn in order, and
  that a plate pairs art `i` with sentence `i`.
- **The assignment:**

  | Beat | Art |
  |---|---|
  | intro | `demo/intro_1.svg` … `demo/intro_4.svg` |
  | build_pad | `demo/launch_pad.svg` |
  | extraction_bot | `loadouts/frames/hauler_frame.svg` |
  | rift | `missions/scenes/shallow_rift.svg` |
  | lawyer | `demo/lawyer.svg` |
  | evidence_bot | `loadouts/frames/surveyor_frame.svg` |
  | program | `demo/program_card.svg` |
  | archive | `missions/scenes/native_archive.svg` |
  | debrief | none |
  | fix | `demo/program_card.svg` |
  | evidence | `demo/evidence.svg` |

- **The intro's body becomes four lines**, one per drawing, each starting `[PLACEHOLDER]`. The
  existing first line's premise is spread across them.

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void EveryBeatsArt_IsShippedLineArtThatTraces()     // each path exists under the copied assets and SvgStrokes.Parse has no warnings
[Test] public void EveryPlateAndDirective_HasArt_AndTheDebriefHasNone()
[Test] public void TheIntro_HasOneDrawingForEachSentence()        // Art.Count == Body.Count == 4
[Test] public void EveryNewIntroLine_IsStillMarkedPlaceholder()
```

- [ ] **Step 2: Run them and watch them fail** (a compile failure naming `Beat.Art`).
- [ ] **Step 3: Implement.** `Directive` and `Plate` take the art, and `ArtNote` is gone from the
  code. Build `dimenship/Dimenship.csproj` too.
- [ ] **Step 4: Run every suite** (`dotnet test DimenshipGame.sln`). Expected: all green,
  `TheShippedCheckpoints_AreWhatRecordingGivesToday` included.
- [ ] **Step 5: Commit**, with the subject `feat: every demo beat names the line art it shows`.

---

### Task 6: Laser art, and the plates drawn on in sequence

**Files:**
- Create: `dimenship/scripts/ui/demo/DemoArtLibrary.cs` (+ `.uid`)
- Create: `dimenship/scripts/ui/demo/LaserArt.cs` (+ `.uid`)
- Modify: `dimenship/scripts/ui/ShellPalette.cs`. Add
  `ProjectionHalo = new(Projection, 0.25f)`, declared below `Projection`, as the trace's glow
  pass.
- Modify: `dimenship/scripts/ui/demo/StoryPlate.cs`

**Interfaces:**
- Consumes: `SvgStrokes`, `StrokeTrace`, `StageGeometry.Fit`, `PlateSequence`, `GlassMotion.FlickerOn`,
  `SvgRaster.Rasterise(key, svg, scalePermille)`, `ProjectionGlow.Apply` / `Create`, `Beat.Art`.
- Produces:
  - `public sealed record DemoArtEntry(string Path, string? Svg, SvgDrawing? Drawing, string? Problem)`
    and `public static DemoArtEntry DemoArtLibrary.Load(string path)`, cached per path for the
    process.
    - A missing file: `Svg` null, `Problem` names the path, warned once.
    - Outside the subset: `Svg` kept, `Drawing` null. The first parse warning is warned once, and
      the art is faded in rather than traced.
  - `public sealed partial class LaserArt : Control`:
    - `void Bind(DemoArtEntry entry)`, `void Trace(int permille)`, `string? Problem { get; }`.
    - `Problem` is the entry's, or "would not rasterise", set at the first layout with a size.
    - While `permille < 1000` it draws `StrokeTrace.At` as vectors: each stroke at its width
      times the fit scale in `ShellPalette.Projection`, under a pass three times as wide in
      `ProjectionHalo`, and a dot of twice the width at `Head`.
    - At 1000 it shows the raster (`SvgRaster` key `demo:{path}`, through `ProjectionGlow`) and
      crossfades the vectors out over `CrossfadeMs = 150` of wall time.
    - With no `Drawing` it shows the raster at alpha `permille / 1000`.
  - `StoryPlate`:
    - `void Bind(Beat beat)` builds one `LaserArt` per entry of `beat.Art`, stacked in one
      `720x405` frame, and the lines.
    - `void Advance(long elapsedMs)` applies `PlateSequence.At(PlatePace.Default, arts, lines, elapsedMs)`
      to the arts' `Trace`, and the lines' visibility via `FlickerOn(f, 0, 1)` for the current one.
    - `bool Done { get; }`; `void Finish()`.
    - CONTINUE is transparent and ignores the mouse until `Done`, but keeps the focus.
    - When every art has a `Problem`, the frame shows one line, `ART UNAVAILABLE — {first problem}`
      in the `Note` style. Art that fails alone is left out of the stack.

- [ ] **Step 1: Implement `DemoArtLibrary` and `LaserArt`.** Doc comments: why the trace is
  vectors and the finish is the raster (a finished trace must look like the art everywhere else),
  and why nothing here names a colour but the palette's.
- [ ] **Step 2: Implement the plate.** The overlay does not drive it yet, so add a temporary call
  of `Finish()` in `Bind` and remove it in Task 7. The class comment drops "a placeholder until
  Plan 6".
- [ ] **Step 3: Build** `dimenship/Dimenship.csproj`. Expected: 0 warnings, 0 errors.
- [ ] **Step 4: Preview.** Run the game to the intro plate, lawyer plate and evidence plate, and
  screenshot each settled. Rename one file, check the frame names the problem, and restore it.
  Delete `%APPDATA%/Godot/app_userdata/Dimenship/layout.json` after each run.
- [ ] **Step 5: Commit**, with the subject `feat: a plate's line art is drawn on as a laser trace`.

---

### Task 7: The briefing rises, traces and flickers on

**Files:**
- Create: `dimenship/scripts/ui/demo/GlassSlab.cs` (+ `.uid`)
- Modify: `dimenship/scripts/ui/demo/BriefingPanel.cs`
- Modify: `dimenship/scripts/ui/demo/DemoOverlay.cs`
- Modify: `dimenship/scripts/ui/demo/StoryPlate.cs` (remove Task 6's temporary `Finish()`)

**Interfaces:**
- Consumes: `GlassMotion`, `GlassPace`, `LaserArt`, `DemoArtLibrary`, `StoryPlate.Advance` /
  `Done` / `Finish`.
- Produces:
  - **`BriefingPanel`:**
    - An art strip (`LaserArt`, `ArtStripHeight = 180`) under the title, hidden when the beat has
      no art or the art has a `Problem`.
    - `bool HasArt { get; }`.
    - `void Reveal(GlassMoment moment)`:
      - `Rising`: the panel's `Modulate.A` is 0.
      - `Tracing`: the panel is shown, the art traces, and the rows are transparent.
      - `Flickering`: the rows by `FlickerOn(f, row, rows)` over five rows (kicker row, title,
        body, divider with checklist, buttons and hint).
      - `Settled`: everything is on.
  - **`GlassSlab : Control`** (full rect, ignores the mouse): `void Draw(Rect2 target, float drop, int risePermille)`
    draws `GlassMotion.Slab`'s trapezoid.
    - Fill: `ShellPalette.BgPanel`; outline: `ProjectionGuide`, 2 px.
    - Frosted by `ShellBackdrop.CreateFrostMaterial()` when the asset exists.
    - Hidden outside `Rising`.
  - **`DemoOverlay`:**
    - It holds `_revealMs` and `_revealing`, and counts briefings shown: `GlassPace.First` for the
      first of this overlay, `Later` after.
    - `Swap` to a briefing or a plate starts a reveal at 0, and a swap mid-reveal starts the new
      one from 0.
    - `_Process` adds the frame's wall delta and drives the reveal.
      - For a briefing: `_panel.Reveal(GlassMotion.At(...))`, then `_slab.Draw(_panel.GetGlobalRect() - GlobalPosition, drop, rise)`
        with `drop = panel height + Space2Xl`, read each frame so a resize mid-rise lands
        correctly.
      - The scrim's `Modulate.A = rise / 1000`. The scrim gains a frost pane under its dim colour,
        so the shell behind both dims and frosts.
      - For a plate: `_plate.Advance(...)` until `Done`.
    - **Skip rule, in `_Input`, while revealing:**
      - F5–F8 pass through untouched.
      - Any other key press (not an echo) or mouse button press finishes the reveal (`Total` for a
        briefing, `Finish()` for a plate) and is consumed, so Enter or a click on the rising glass
        never also acknowledges.
      - Space also pauses, as it does under any briefing today.
      - Outside a reveal the existing Space rule is unchanged.

- [ ] **Step 1: Implement `GlassSlab` and the panel's `Reveal` and art strip.** The class comment
  replaces "This is the flat version" with what the reveal is and why the slab is a drawn
  stand-in: the content appears only once the glass settles (D3), so only glass moves, and a
  viewport would starve the frost of the screen it samples.
- [ ] **Step 2: Drive it from the overlay, with the skip rule.**
- [ ] **Step 3: Build.** Expected: 0 warnings, 0 errors.
- [ ] **Step 4: Driven check** (the controller's, after the task review). Each with screenshots,
  deleting `layout.json` after each run:
  - The first briefing rises in about a second, and a mid-rise frame shows the trapezoid. The
    second rises in about half that.
  - Enter during a rise finishes it, and the same briefing is still up afterwards.
  - F7 during a rise jumps.
  - Space during a rise pauses.
  - The intro draws four silhouettes with four sentences, then CONTINUE.
  - A window resize mid-rise lands the panel where it belongs.
- [ ] **Step 5: Commit**, with the subject `feat: a briefing rises as tilted glass and its art traces itself before its text flickers on`.

---

### Task 8: A mission scene traces itself as its trip opens

**Files:**
- Modify: `dimenship/scripts/ui/missions/MissionAnimation.cs`

**Interfaces:**
- Consumes: `LaserArt`, `DemoArtLibrary.Load($"missions/scenes/{art.Artwork}")`.
- Produces:
  - The scene's `TextureRect` becomes a `LaserArt` at the same rect.
  - `Bind` restarts a wall-time trace of `SceneTraceMs = 600`, and the actors stay hidden until
    it is whole.
  - A `LaserArt.Problem` after layout falls back exactly as an unrasterisable scene does now.
    That replaces `Layout`'s own rasterise check and its `UnrasterisedScenes` set, so a scene that
    will not draw is found in one place.
  - The trip's moment, the meter and the header still follow ticks.

- [ ] **Step 1: Implement.** Keep the class comment's "it draws and decides nothing"; the trace is
  how it appears, not where anyone stands.
- [ ] **Step 2: Build.** Expected: 0 warnings, 0 errors.
- [ ] **Step 3: Driven check** (the controller's): the Rift scene traces as the trip opens, the
  craft appears after it, and the trip's timing is unchanged (about 42 s at ×5).
- [ ] **Step 4: Commit**, with the subject `feat: a mission scene is traced on as its trip opens`.

---

### Task 9: The record, the full run and the export

**Files:**
- Modify: `CLAUDE.md` (the demo bullets): the reveal, the skip rule, `Beat.Art`, the traceable
  subset, and the `Shell` rule types `SvgStrokes`, `StrokeTrace`, `GlassMotion` and
  `PlateSequence` in its `Dimenship.Shell` paragraph.
- Modify: `docs/superpowers/specs/2026-12-11-publisher-demo-design.md`:
  - D3 gains a "Built in Plan 6" line naming the calls (tilt kept, no callouts, art reused).
  - D12's art list is marked drawn.
- Modify: this plan, setting `Status: Built` and ticking the steps.

- [ ] **Step 1: Update the docs.**
- [ ] **Step 2: Run every suite.** Expected: all green.
- [ ] **Step 3: A full demo play-through** in the game (the controller's driver), from the intro to
  the evidence plate, watching:
  - every reveal;
  - the timings of both archive trips (unchanged from Plan 5);
  - the debriefs (scorched, then recovered);
  - a console with nothing new but the known warnings.
- [ ] **Step 4: A corrupt-art run.** Temporarily break `demo/lawyer.svg`, play to the lawyer
  plate, and check its sentence, CONTINUE and the frame's problem line. Restore the file from a
  copy, and confirm with `git status`.
- [ ] **Step 5: Export and verify.** Run `GODOT=<console exe> tools/export-demo.sh`, then
  `build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`. Expected: twelve `ok`
  lines and exit 0. Also confirm the eight new SVGs are in `Dimenship.pck` (`grep -a`).
- [ ] **Step 6: Commit**, with the subject `docs: the record says the glass rises and the story art is drawn`.
