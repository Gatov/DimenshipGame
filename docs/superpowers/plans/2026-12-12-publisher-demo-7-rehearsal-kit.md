# Publisher Demo 7: the Rehearsal Kit Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built

**Goal:** The demo can be rehearsed by the build itself: an autopilot plays beats 0–8 as the presenter would, reports each beat's time against D1's targets along with every wait where nothing moved and every briefing that rose slowly, and records the run as the fallback video.

**Architecture:** The rules are pure and tested in `Dimenship.ShellModel/Demo/Rehearsal/`. `RehearsalLog` is fed one `DemoGlance` per frame (what the overlay shows) plus whether the presenter is waiting on the game, and `RehearsalReport` judges the log against `RehearsalTargets.D1` and `RehearsalLimits.Spec`. The Godot side has three parts:
- a `--rehearse` user switch on the start screen, which starts an `Autopilot` node on the tree's root;
- `PresenterHands`, which finds controls by their text and presses them with real input events;
- a read-only `DemoOverlay.Glance`.

All rehearsal time is frame time, so `--write-movie` (which runs on a fixed frame step, not on the wall clock) reports the same numbers as a live run. The fallback video is Godot's own Movie Maker recording that autopilot run from the exported build.

**Tech Stack:** Godot 4.7.1 .NET, C# / .NET 8, NUnit 4.5.1; Godot Movie Maker (`--write-movie`, MJPEG `.avi` in the release template).

**Spec:** `docs/superpowers/specs/2026-12-11-publisher-demo-design.md`. Binding sections:
- Goals: "under ten minutes, at a calm talking pace, without a fault".
- Anti-goals: a still screen "for more than a few seconds"; a briefing "slow by its third appearance"; a crash or a restart in the meeting.
- Workstreams: "Pace tuning, rehearsal, a recorded fallback video of a full run".
- Decision 1: the beat table and its target times.
- Decision 12: the fallback video is "captured from that build on that laptop".

## Why

Plans 1–6 built every beat. Nothing yet says whether they fit the meeting:
- whether the run is under ten minutes;
- whether a wait leaves the publisher watching nothing;
- whether the briefings are quick by the third one.

Today the only way to tell is to play the demo by hand and use a stopwatch, and nothing records the fallback video the spec asks for. A rehearsal the build performs on its own can be repeated after every change, run on the meeting laptop's GPU, and recorded frame by frame.

## Global Constraints

- Every rule in `CLAUDE.md`. `Dimenship.Core` and `content/` are not touched by Tasks 1–4 and 6–7. Task 5 may change the two sites' tick lengths in `strata.json`, and only under its own rules. The replay hashes stay identical.
- **The rehearsal exists only under `--rehearse`.** Without the switch:
  - no `Autopilot` node is created;
  - the layout is loaded and saved as before;
  - the game's behaviour is unchanged.
- **All rehearsal time is frame time**: process deltas summed, never `Time.GetTicksMsec`, so `--fixed-fps` and `--write-movie` runs report what a live run reports.
- **D1 targets, verbatim:**

  | Beat | Target |
  |---|---|
  | 0 Intro | 0:45 |
  | 1 Build the first Launch Pad | 1:15 |
  | 2 Assemble the extraction bot | 1:00 |
  | 3 Extraction mission | 1:15 |
  | 4 The lawyer | 0:30 |
  | 5 Assemble the evidence bot | 1:00 |
  | 6 Program it | 1:00 |
  | 7 Fail, debrief, fix, succeed | 3:00 |

  Beat 8 is "(in 7)", and the total is ≈ 9:45.
- **Limits from the spec's wording:**
  - Total under ten minutes: 600 000 ms.
  - A still screen "for more than a few seconds": 3 000 ms (this plan's reading).
  - A briefing "slow by its third appearance": from the 3rd briefing panel on, a reveal may take no longer than `GlassMotion.Total(GlassPace.Later, hasArt: true)` + 200 ms.
- A report is Markdown, written in the invariant culture, every line ending `\n`, durations as `m:ss` and seconds as `0.0 s`.
- Exit codes:
  - 0: clean;
  - 1: the run finished with findings;
  - 2: the run could not finish.
- The fallback video and rehearsal output go under `build/` (gitignored) and are never committed.
- Do not touch `docs/design/game-design.md`.
- Commit subjects are a conventional prefix and a lowercase sentence about behaviour. Commit bodies are prose. Every commit ends with:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_018KVEmHKVAWPozVYzsgGhzK
  ```

## Review Focus

1. **A presenter move the autopilot cannot make** (a button renamed, a control hidden, a view moved). The run ends within that step's timeout with exit 2 and a report naming the step and the beat. It never hangs and never clicks something else. Covered by Task 1's `IncompleteLog_ExitsTwo_AndNamesTheStepAndBeat`, and Task 2's run that stops at `build_pad`.
2. **A rehearsal on the presenter's laptop leaves their files as it found them.** `user://layout.json` is neither read nor written under `--rehearse`, and settings are never written. Covered by Task 2's before/after hash check.
3. **A run on a fixed frame step** (`--fixed-fps`, `--write-movie`) reports the same beat times as a live run, and the laser art's crossfade does not finish early in the video. Covered by Task 4's fixed-fps comparison.
4. **A smaller window** (1280x720, the laptop's likely size). The autopilot presses each control at its on-screen centre and finishes. Covered by Task 3's second run.
5. **A normal launch.** No switch means no autopilot and a layout that still persists. A stray `--rehearse-out` without `--rehearse` does nothing. Covered by Task 1's `Parse_WithoutTheSwitch_IsNull_EvenWithAnOutDirectory`, and Task 2's plain-launch check.

---

## File Structure

| File | Responsibility |
|---|---|
| `src/Dimenship.ShellModel/Demo/Rehearsal/DemoGlance.cs` | What the overlay shows in one frame |
| `src/Dimenship.ShellModel/Demo/Rehearsal/RehearsalLog.cs` | Beat spans, waits, still runs, briefing reveal times |
| `src/Dimenship.ShellModel/Demo/Rehearsal/RehearsalReport.cs` | The judgement, the Markdown and the exit code; holds `RehearsalTargets`, `RehearsalLimits` and `PresenterPace` |
| `src/Dimenship.ShellModel/Demo/Rehearsal/RehearsalArguments.cs` | The switch and its output directory |
| `tests/Dimenship.ShellModel.Tests/Demo/RehearsalTests.cs` | All of Task 1's tests |
| `src/Dimenship.Shell/FrameClock.cs` + `tests/Dimenship.Shell.Tests/FrameClockTests.cs` | The one capped frame step (Task 4) |
| `dimenship/scripts/rehearsal/RehearsalSession.cs` | Whether this process is a rehearsal (static, like `DemoSession`) |
| `dimenship/scripts/rehearsal/Autopilot.cs` | The run: frame clock, reading, acknowledging, moves per beat, report, quit |
| `dimenship/scripts/rehearsal/PresenterHands.cs` | Find a control by text and press it with real input events |
| `tools/rehearse.sh` | Runs the exported build's rehearsal, optionally recording the video |
| `docs/reviews/2026-12-12-publisher-demo-rehearsal.md` | The tuned run's report and what was changed to get there |
| `docs/publisher-demo-rehearsal-sheet.md` | The presenter's one-page sheet |

Modified:
- `StartScreen.cs`, for the switch;
- `ShellRoot.cs`, for layout isolation;
- `DemoOverlay.cs`, for `Glance` and `FrameClock`;
- `MissionAnimation.cs` and `LaserArt.cs`, for `FrameClock`;
- `CLAUDE.md`, the spec, and this plan's status.

---

### Task 1: The rehearsal rules

**Files:**
- Create: `src/Dimenship.ShellModel/Demo/Rehearsal/DemoGlance.cs`, `RehearsalLog.cs`, `RehearsalReport.cs`, `RehearsalArguments.cs`
- Test: `tests/Dimenship.ShellModel.Tests/Demo/RehearsalTests.cs` (put it where the other `Demo` tests live if that folder differs)

**Interfaces:**
- Consumes: `GlassMotion.Total(GlassPace pace, bool hasArt) -> long` and `GlassPace.Later` (Shell).
- Produces (namespace `Dimenship.ShellModel.Demo`):
  ```csharp
  public sealed record DemoGlance(string BeatId, bool Finished, bool Briefing, bool Plate, bool Revealing, bool TripShown)
  { public bool AwaitsPresenter => (Briefing || Plate) && !Revealing; }

  public sealed record PresenterPace(int ReadBriefingMs, int ReadPlateMs, int ReadDebriefMs, int ActionMs)
  { public static readonly PresenterPace Calm = new(6_000, 5_000, 10_000, 800); }

  public sealed record RehearsalLimits(long TotalMs, long StillMs, int LateBriefingFrom, long LateBriefingSlackMs)
  { public static readonly RehearsalLimits Spec = new(600_000, 3_000, 3, 200); }

  public sealed record RehearsalTarget(int Number, string Name, IReadOnlyList<string> BeatIds, long TargetMs);
  public static class RehearsalTargets { public static IReadOnlyList<RehearsalTarget> D1 { get; } }

  public sealed record BeatSpan(string BeatId, long StartMs, long EndMs, long WaitingMs);
  public sealed record StillRun(string BeatId, long StartMs, long LengthMs);

  public sealed class RehearsalLog
  {
      public void Observe(long frameMs, DemoGlance glance, bool presenterWaiting);
      public void Stop(string step, string reason);            // the autopilot could not take a step
      public IReadOnlyList<BeatSpan> Beats { get; }
      public IReadOnlyList<long> BriefingRevealMs { get; }      // in the order shown, debriefs included
      public IReadOnlyList<StillRun> Stills { get; }            // every run, whatever its length
      public bool Finished { get; }
      public (string Step, string Reason, string BeatId, long AtMs)? Stopped { get; }
      public long EndMs { get; }
  }

  public sealed record RehearsalRow(int Number, string Name, long TargetMs, long RunMs, long WaitingMs);
  public sealed record RehearsalReport(IReadOnlyList<RehearsalRow> Rows, long TotalMs, IReadOnlyList<string> Findings,
      IReadOnlyList<long> BriefingRevealMs, string? Incomplete)
  {
      public static RehearsalReport Of(RehearsalLog log, IReadOnlyList<RehearsalTarget> targets, RehearsalLimits limits);
      public int ExitCode { get; }                               // 2 if Incomplete, else 1 if any Finding, else 0
      public string ToMarkdown(string resolution, PresenterPace pace);
  }

  public sealed record RehearsalArguments(string OutDir)
  {
      public const string Switch = "--rehearse";
      public const string OutSwitch = "--rehearse-out";
      public const string DefaultOut = "user://rehearsal";
      public static RehearsalArguments? Parse(IReadOnlyList<string> userArgs);
  }
  ```

**The rules the tests pin:**
- **Beat spans.** `Observe` gives the time since the previous call (the first call gives 0) to the beat the previous glance named. A new `BeatId` closes the open span and opens one. `WaitingMs` is the part of a span whose glance was `Revealing || TripShown`. The first glance with `Finished` closes the open span and sets `Finished`; any later calls are ignored.
- **Still runs.** A still run is consecutive time with `presenterWaiting && !Revealing && !TripShown`. It ends at the first frame without that, at `Stop`, or at `Finished`.
- **Briefing reveals.** A reveal starts when `Briefing && Revealing` begins, and its length is recorded when `Revealing` ends.
- **D1 targets.** In order:

  | # | Name | Beat ids | Target (ms) |
  |---|---|---|---|
  | 0 | Intro | `intro` | 45 000 |
  | 1 | Build the first Launch Pad | `build_pad` | 75 000 |
  | 2 | Assemble the extraction bot | `extraction_bot` | 60 000 |
  | 3 | Extraction mission | `rift` | 75 000 |
  | 4 | The lawyer | `lawyer` | 30 000 |
  | 5 | Assemble the evidence bot | `evidence_bot` | 60 000 |
  | 6 | Program it | `program` | 60 000 |
  | 7 | Fail, debrief, fix, succeed | `archive`, `debrief`, `fix`, `evidence` | 180 000 |

  A row sums every span whose `BeatId` is in its list.
- **Findings**, in this order and with exactly these words. Durations are `m:ss`, seconds are one decimal, invariant culture.
  - `Total {m:ss} is over {limit m:ss}`, when `TotalMs > limits.TotalMs`.
  - `Beat {n} ({name}) ran {run} against a target of {target}`, when `RunMs > TargetMs`.
  - `Beat {n} ({name}) spent {waiting} waiting on the game, more than its target of {target}`, when `WaitingMs > TargetMs`.
  - `Nothing moved for {s} s at {m:ss} in {beatId}`, for each still run of length ≥ `limits.StillMs`.
  - `Briefing {ordinal} took {s} s to reveal, over {budget s} s`, for each reveal with ordinal ≥ `LateBriefingFrom` (counted from 1) that is longer than `GlassMotion.Total(GlassPace.Later, true) + LateBriefingSlackMs`.
- **Incomplete.**
  - If `Stopped`: `could not {step} ({reason}) in {beatId} at {m:ss}`.
  - Otherwise, if not `Finished`: `the demo did not finish`.
  - Otherwise null.
- **Markdown**, in order:
  - `# Demo rehearsal`.
  - A result line: `Result: CLEAN`, `Result: FINDINGS ({count})` or `Result: INCOMPLETE — {Incomplete}`.
  - `Window: {resolution} · Presenter pace: briefing {s} s, plate {s} s, debrief {s} s`.
  - The table `| # | Beat | Target | Run | Waiting |`, one line per row, then `| | Total | 9:45 | {m:ss} | |`. The target total is the sum of the targets.
  - `## Findings`, with one `- ` line each or `- none`.
  - `## Briefings`, with `{ordinal}. {s} s` per reveal.
- **Arguments.** `Parse` is null without `--rehearse`. `OutDir` is the value after `--rehearse-out` when there is one and it does not start with `--`. Otherwise it is `DefaultOut`.

- [x] **Step 1: Write the failing tests** (names and assertions; build each log with literal `Observe` calls)

```csharp
[Test] public void TheD1Targets_AreTheSpecsTable_AndSumToNineFortyFive()
{   // numbers 0..7, names and beat ids as in the rules above
    Assert.That(RehearsalTargets.D1.Select(t => t.TargetMs),
        Is.EqualTo(new long[] { 45_000, 75_000, 60_000, 75_000, 30_000, 60_000, 60_000, 180_000 }));
    Assert.That(RehearsalTargets.D1.Sum(t => t.TargetMs), Is.EqualTo(585_000));
    Assert.That(RehearsalTargets.D1[7].BeatIds, Is.EqualTo(new[] { "archive", "debrief", "fix", "evidence" }));
}
[Test] public void EachFrame_IsCreditedToTheBeatOnScreenBeforeIt()
{   // Observe(0, intro), (1000, intro), (1500, build_pad), (4000, build_pad, Finished:true)
    // -> Beats == [ (intro, 0, 1500, 0), (build_pad, 1500, 4000, 0) ], Finished, EndMs == 4000
}
[Test] public void WaitingTime_IsRevealingOrATripOnScreen_AndNothingElse()
{   // a span with 400 ms revealing, 1000 ms TripShown, 600 ms neither -> WaitingMs == 1400
}
[Test] public void AStillRun_IsThePresenterWaiting_WithNothingRevealingAndNoTrip()
{   // presenterWaiting 0..3500 except a reveal 1000..1200 -> Stills == [(b,0,1000),(b,1200,2300)]
}
[Test] public void BriefingRevealTimes_AreRecordedInOrder_DebriefsIncluded()
{   // two briefing reveals of 1000 and 600 ms, one plate reveal (not counted) -> [1000, 600]
}
[Test] public void ACleanRun_ExitsZero_AndSaysClean()
{   // every beat under target, no still >= 3000, late reveals within budget
    Assert.That(report.ExitCode, Is.Zero);
    StringAssert.Contains("Result: CLEAN\n", report.ToMarkdown("1920x1080", PresenterPace.Calm));
}
[Test] public void ABeatOverItsTarget_IsAFinding_InTheSpecsWords()
{   // lawyer runs 31 s -> "Beat 4 (The lawyer) ran 0:31 against a target of 0:30"; ExitCode == 1
}
[Test] public void ATotalOverTenMinutes_IsAFinding()
{   // -> "Total 10:01 is over 10:00"
}
[Test] public void AStillRunOfThreeSeconds_IsAFinding_ButNotOfTwoPointNine()
{   // 3000 ms at 1:05 in rift -> "Nothing moved for 3.0 s at 1:05 in rift"; a 2900 ms run -> no finding
}
[Test] public void OnlyTheThirdBriefingOnward_IsHeldToTheLaterPace()
{   var budget = GlassMotion.Total(GlassPace.Later, true) + 200;
    // reveals [1000, 1000, budget + 1] -> exactly one finding: "Briefing 3 took {x} s to reveal, over {y} s"
}
[Test] public void IncompleteLog_ExitsTwo_AndNamesTheStepAndBeat()
{   // Observe...(build_pad at 0:50); Stop("press CONFIRM BUILD", "not on screen")
    Assert.That(report.Incomplete, Is.EqualTo("could not press CONFIRM BUILD (not on screen) in build_pad at 0:50"));
    Assert.That(report.ExitCode, Is.EqualTo(2));
}
[Test] public void ALogThatNeverFinished_IsIncomplete_EvenWithoutAStop()
{   Assert.That(report.Incomplete, Is.EqualTo("the demo did not finish")); }
[Test] public void TheMarkdown_IsTheTableAndSections_WithUnixLineEndings()
{   // contains "| # | Beat | Target | Run | Waiting |\n", "| | Total | 9:45 |", "## Findings\n- none\n", "## Briefings\n1. 1.0 s\n"; no "\r"
}
[Test] public void Parse_WithoutTheSwitch_IsNull_EvenWithAnOutDirectory()
{   Assert.That(RehearsalArguments.Parse(new[] { "--rehearse-out", "C:/x" }), Is.Null); }
[Test] public void Parse_TakesTheOutDirectory_OrFallsBackToUserData()
{   // ["--rehearse"] -> DefaultOut; ["--rehearse","--rehearse-out","C:/r"] -> "C:/r"; ["--rehearse","--rehearse-out","--x"] -> DefaultOut
}
```

- [x] **Step 2: Run them and watch them fail**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~Rehearsal"`
Expected: build fails because the types do not exist.

- [x] **Step 3: Implement the four files.** Each public type gets a doc comment that says why and names the failure it prevents. For example, `DemoGlance` is read and never acted on, and frame time is used so that a movie run agrees with a live one.

- [x] **Step 4: Run them and the suite**

Run: `dotnet test DimenshipGame.sln`
Expected: all four suites pass, with ShellModel up by the new count.

- [x] **Step 5: Commit**: `feat: a rehearsal is judged against the demo's own beat targets`

---

### Task 2: The rehearsal switch and the hands-free run

**Files:**
- Create: `dimenship/scripts/rehearsal/RehearsalSession.cs`, `Autopilot.cs` (each with its `.uid`, which the editor or build generates; commit them)
- Modify: `dimenship/scripts/StartScreen.cs`, `dimenship/scripts/ui/ShellRoot.cs`, `dimenship/scripts/ui/demo/DemoOverlay.cs`

**Interfaces:**
- Consumes: everything Task 1 produces.
- Produces:
  - `RehearsalSession.Active` (a static bool, set once by `Begin(RehearsalArguments)`).
  - `DemoOverlay.Glance` (a `DemoGlance`, read-only).
  - `Autopilot(RehearsalArguments)`, a `Node` with one seam that Task 3 fills in the same file: `private IReadOnlyList<PresenterMove> MovesFor(string beatId)` returns an empty list in this task. `PresenterMove` is `(string Step, Func<Task<bool>> Act)`, and the step's text is what the report names.

- [x] **Step 1: `DemoOverlay.Glance`**:
  - `BeatId` is the director's current beat id.
  - `Finished` is `Stage == DirectorStage.Finished`.
  - `Briefing` is the briefing view, which includes the debrief, because that is a view of the briefing panel.
  - `Plate` is the plate view.
  - `Revealing` is `_revealing`.
  - `TripShown` is the mission animation's visibility.

  It is a property read by nothing but the autopilot, and allocates only when read.
- [x] **Step 2: Isolation.**
  - `StartScreen._Ready`: when `RehearsalArguments.Parse(OS.GetCmdlineUserArgs())` is not null, call `RehearsalSession.Begin`, then add an `Autopilot` to `GetTree().Root` deferred, so it outlives the scene change. Then carry on with the screen as usual. The autopilot presses Demo itself.
  - `ShellRoot`: while `RehearsalSession.Active`, the layout is `Defaults` and is never loaded, and `Persist` returns without saving. The comment says why: a rehearsal on the meeting laptop must not move the presenter's panels, and every rehearsal must start from the same layout.
- [x] **Step 3: `Autopilot`.**
  - **Clock.** `_Process` adds the uncapped frame delta (`(long)Math.Round(delta * 1000)`) to a frame clock. Every frame it calls `log.Observe(clock, overlay.Glance, _presenterWaiting)`, once an overlay exists; it finds it by type under the root.
  - **Waiting.** Timers are `GetTree().CreateTimer(seconds)` awaited with `ToSignal`, so they run on game time. `_presenterWaiting` is true only while a move has been made and the autopilot is waiting for the game to answer. It is false during the autopilot's own reading pauses.
  - **The loop.** First press Demo through `PresenterHands`. In this task the press is the one direct `Button.EmitSignal(Pressed)` the run allows, and Task 3 replaces it with a real click. Then, until the glance is `Finished`:
    - If `AwaitsPresenter`, wait the read time and press Enter. The read time is `PresenterPace.Calm.ReadPlateMs` for a plate, `ReadDebriefMs` for the `debrief` beat, and otherwise `ReadBriefingMs`.
    - Otherwise run `MovesFor(beatId)` once per beat visit, then wait with `_presenterWaiting = true` until the beat changes or the presenter is awaited. Each wait has a 120 s frame-time timeout.
    - A beat with no moves waits the same way. In this task that is how the run stops: `log.Stop("act on {beatId}", "no presenter moves for this beat")`.
    - A move returning false stops with its own step text and `"not on screen"`.
    - The whole run is capped at 20 minutes of frame time: `Stop("finish the demo", "over 20 minutes")`.
  - **Ending.** Build `RehearsalReport.Of(log, RehearsalTargets.D1, RehearsalLimits.Spec)`. Write `report.md` into `OutDir`, globalised when it is `user://` and created if missing. Print the Markdown with `GD.Print`, then `GetTree().Quit(report.ExitCode)`.
- [x] **Step 4: Build**: `dotnet build dimenship/Dimenship.csproj --no-incremental`. Expected: 0 warnings, 0 errors.
- [x] **Step 5: Run it and check the stop and the isolation.** From `dimenship/`, with `G` the Godot 4.7.1 .NET console exe:
  ```bash
  L="$APPDATA/Godot/app_userdata/Dimenship/layout.json"; sha1sum "$L" 2>/dev/null || echo "no layout"
  "$G" --path . --resolution 1920x1080 -- --rehearse --rehearse-out "C:/DEV/DimenshipGame/build/rehearsal/t2"; echo "exit $?"
  sha1sum "$L" 2>/dev/null || echo "no layout"
  ```
  Expected:
  - exit 2;
  - `build/rehearsal/t2/report.md` has `Result: INCOMPLETE — could not act on build_pad (no presenter moves for this beat) in build_pad at …`;
  - row 0 (Intro) has a non-zero Run;
  - `## Briefings` lists at least one reveal;
  - the layout hash, or its absence, is the same before and after.
- [x] **Step 6: A plain launch is untouched.** Run `"$G" --path . --quit-after 600`. Expected: exit 0 and no `Demo rehearsal` in the output. Then delete `layout.json` if this run created it.
- [x] **Step 7: Commit**: `feat: the build can be asked to rehearse the demo on its own`

---

### Task 3: The presenter's moves

**Files:**
- Create: `dimenship/scripts/rehearsal/PresenterHands.cs` (+ `.uid`)
- Modify: `dimenship/scripts/rehearsal/Autopilot.cs` (`MovesFor`, and pressing Demo through the hands)

**Interfaces:**
- Consumes: `Autopilot.MovesFor` and `PresenterMove` from Task 2.
- Produces (`PresenterHands`, built over the autopilot's tree):
  - `Button? Button(string prefix)`: visible, enabled, and its text starts with `prefix`, case-insensitive. First in tree order.
  - `Control? Label(string text)`: a visible `Label` whose text contains `text`, case-insensitive.
  - `Task Click(Control c)`: pushes a mouse motion, then a left press, then a release at the control's on-screen centre through `GetViewport().PushInput(e, true)`, one frame apart.
  - `Task Key(Key k)`: a press, then a release, one frame apart.
  - `bool PickSite(string text)`: the visible `OptionButton` holding an item that contains `text`. It calls `Select` and emits `ItemSelected`, which is what a pick from its popup ends in.
  - `bool DropBefore(string paletteEntry, string blockText)`: takes the `BlockPalette` entry whose label contains `paletteEntry` (its ACTIONS tab opened first). Calls its `_GetDragData`, then the `_DropData` of the `BlockView` whose label contains `blockText`, at that block's top edge. **This is one of two moves not made with pushed input**: a pushed mouse drag does not start a Godot drag reliably, and these are the handlers a real drag ends in. The other is `PickSite`, which calls the `OptionButton`'s `Select` and emits `ItemSelected`, because its popup is a window of its own.

**The moves** (each a named step; Enter on briefings and plates is the loop's, not a move):

| Beat | Moves, in order |
|---|---|
| `build_pad` | press "Base Graph"; click the "Resource Storage" card (gives the graph focus); key F; click the "Launch Pad 1" card; press BUILD; press CONFIRM BUILD; key F8 |
| `extraction_bot` | press "Robotics"; click "Extraction Bot"; press ASSEMBLE; press CONFIRM ASSEMBLE; key F8 |
| `rift` | Base Graph, Resource Storage, F, Launch Pad 1 as above; pick site "Rift"; press LOAD and key F8 (only when a LOAD button shows); press LAUNCH; wait until "UNLOAD TO HOLD" shows (the trip plays at ×5, which the overlay sets); press UNLOAD TO HOLD; key F8 |
| `evidence_bot` | as `extraction_bot`, with "Evidence Bot" |
| `program` | none: acknowledging the briefing opens Programs on Archive Retrieval, which is the objective |
| `archive` | Base Graph, Resource Storage, F, Launch Pad 1; pick site "Archive"; LOAD and F8 when shown; press LAUNCH |
| `fix` | press "Programs"; drop "Wait Until Clear" before "take a sample"; then as `archive` |

After its last move a beat waits under Task 2's rule, with `_presenterWaiting` true. F8 runs a wait to its end, and Plans 2–5 made it stop where the director ticks an objective.

A move between UI presses waits `PresenterPace.Calm.ActionMs`. It looks its control up again after each wait and never holds a node across a view change, because `Zone.Show` frees panels.

- [x] **Step 1: Implement `PresenterHands` and `MovesFor`.** Replace Task 2's direct press of Demo with `Click(Button("Demo"))`.
- [x] **Step 2: Build**: 0 warnings, 0 errors.
- [x] **Step 3: A full run at 1080p**:
  ```bash
  "$G" --path . --resolution 1920x1080 -- --rehearse --rehearse-out "C:/DEV/DimenshipGame/build/rehearsal/t3"; echo "exit $?"
  ```
  Expected:
  - exit 0 or 1, never 2;
  - the report has eight rows, a total, and no `INCOMPLETE`;
  - `## Briefings` lists every briefing, both debriefs included (at least nine);
  - rows 3 and 7 show Waiting of at least the trip lengths (about 40 s and about 2 × 48 s).

  Keep this report: Task 4 compares against it.
- [x] **Step 4: The same at 1280x720**, `--resolution 1280x720`, out `t3-720`. Expected: exit 0 or 1, never 2, and the same eight rows.
- [x] **Step 5: The layout check from Task 2 Step 5 holds for both runs.**
- [x] **Step 6: Commit**: `feat: the rehearsal plays every beat the way the presenter does`

---

### Task 4: One frame clock for every reveal

**Files:**
- Create: `src/Dimenship.Shell/FrameClock.cs`, `tests/Dimenship.Shell.Tests/FrameClockTests.cs`
- Modify: `dimenship/scripts/ui/demo/DemoOverlay.cs` (`MaxRevealStepMs` goes), `dimenship/scripts/ui/missions/MissionAnimation.cs` (the scene trace), `dimenship/scripts/ui/demo/LaserArt.cs` (the crossfade)

**Interfaces:**
- Produces: `public static class FrameClock { public const long MaxStepMs = 100; public static long StepMs(double deltaSeconds); }`. It rounds to whole milliseconds and clamps to `0..MaxStepMs`.

Why: there are three clocks today.
- The overlay's is capped.
- The scene trace's is uncapped, so a load hitch can spend it unseen.
- `LaserArt`'s crossfade reads `Time.GetTicksMsec`. A `--write-movie` run renders slower than real time on a fixed step, so the fade ends in a frame or two of the video.

One capped frame clock makes all three agree with what is drawn.

- [x] **Step 1: Failing tests**:
  - `StepMs_IsTheDeltaInWholeMilliseconds`: 0.016 gives 16, 0.0334 gives 33.
  - `StepMs_CapsAHitchAtOneHundred`: 0.5 gives 100.
  - `StepMs_NeverRunsBackwards`: -0.01 gives 0.
- [x] **Step 2: Run them**: `dotnet test tests/Dimenship.Shell.Tests --filter FrameClock`. Expected: build fails because `FrameClock` does not exist.
- [x] **Step 3: Implement**, then use it in the three places:
  - the overlay's reveal step;
  - `MissionAnimation`'s `_traceMs`, which becomes a `long` summed from `StepMs`;
  - `LaserArt`'s fade, which becomes milliseconds summed in `_Process` from `StepMs` instead of a start tick.

  `Time.GetTicksMsec` must no longer appear under `dimenship/scripts/ui/`.
- [x] **Step 4: Run the suite**: `dotnet test DimenshipGame.sln`. Expected: all pass. Build the Godot project: 0 warnings.
- [x] **Step 5: A live run and a fixed-step run agree.**
  ```bash
  "$G" --path . --resolution 1920x1080 -- --rehearse --rehearse-out "C:/DEV/DimenshipGame/build/rehearsal/t4-live"
  "$G" --path . --resolution 1920x1080 --fixed-fps 30 -- --rehearse --rehearse-out "C:/DEV/DimenshipGame/build/rehearsal/t4-fixed"
  ```
  Expected:
  - both exit 0 or 1;
  - each row's Run in the two reports is within 5% or 2 s of the other, whichever is larger;
  - each briefing reveal is within 100 ms of the other;
  - the fixed-step run takes visibly less wall time, which shows it did not run on the wall clock.
- [x] **Step 6: Commit**: `fix: every reveal runs on the frame's own time, so a recording draws what a live run draws`

---

### Task 5: Tune the pace from the report

**Files:**
- Create: `docs/reviews/2026-12-12-publisher-demo-rehearsal.md`
- Modify (only as the findings require): `src/Dimenship.Shell/GlassMotion.cs` (`GlassPace`), `src/Dimenship.Shell/PlateSequence.cs` (`PlatePace`), `dimenship/scripts/ui/missions/MissionAnimation.cs` (`SceneTraceMs`), `dimenship/content/catalog/strata.json` (a site's `transitTicks` / `workTicks`)

This task is measurement and rulings, not a feature. Run the 1080p rehearsal and handle each finding by the rule for its kind:

| Finding | Lever | Never |
|---|---|---|
| Nothing moved for N s | Find what the presenter waited on (an F8 that stopped short of an objective, a beat that opens late) and fix that wait in the game | Hiding it in the autopilot |
| Briefing N took too long to reveal | `GlassPace.Later` | Changing the limit |
| A beat ran over its target, or the total over 10:00 | First `GlassPace` / `PlatePace`. Then a site's ticks in `strata.json`, keeping `EveryShippedTrip_PlaysInThirtyFiveToFiftyFiveSeconds_AtTheDemoSpeed` green and re-recording the checkpoints (`dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`) | `PresenterPace.Calm` (it is the measure), and `MissionPace.DemoSpeed` off `SimulationDriver.Speeds` |
| Waiting over a target | As the row above | — |

A finding no lever can fix within its rule is a `Ruling:` in the ledger and an "Open for the owner" line in the record.

- [x] **Step 1: Rehearse at 1080p** (Task 3 Step 3's command, out `t5-before`), and copy its report into the record under "Before".
- [x] **Step 2: Apply the levers.** One change per finding, each with its reason in the record.
- [x] **Step 3: Re-run the suite**: `dotnet test DimenshipGame.sln`. Expected: all pass, `TheShippedCheckpoints_AreWhatRecordingGivesToday` included. Then rehearse again, out `t5-after`.

  Expected: exit 0, or exit 1 with every remaining finding listed under "Open for the owner" with its reason. Copy the report into the record under "After". If Step 1 was already clean, the record says "no change", holds the one report, and Step 2 is skipped.
- [x] **Step 4: Commit**: `docs: the demo's rehearsal says where its ten minutes go` (with `fix:` changes committed first under their own subjects).

---

### Task 6: The rehearsal tool and the fallback video

**Files:**
- Create: `tools/rehearse.sh`

**Interfaces:**
- Produces: `tools/rehearse.sh OUT_DIR [--movie]`.
  - It runs `build/windows/Dimenship.console.exe --resolution 1920x1080 [--write-movie OUT_DIR/dimenship-demo.avi --fixed-fps 30] -- --rehearse --rehearse-out OUT_DIR`, with `OUT_DIR` converted to an absolute Windows path (`cd … && pwd -W`).
  - It prints the report's path and exits with the build's exit code.
  - If the export is missing, it fails at once with `run tools/export-demo.sh first`.
  - It is written in the style of `tools/export-demo.sh`, with `set -euo pipefail` and a header comment saying why.

- [x] **Step 1: Export and check**: `GODOT=<console exe> tools/export-demo.sh`, then `build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`. Expected: twelve `ok` lines, exit 0.
- [x] **Step 2: Can the release template record?**
  ```bash
  build/windows/Dimenship.console.exe --write-movie "$(cygpath -w "$PWD")\\build\\rehearsal\\probe.avi" --fixed-fps 30 --quit-after 90
  ```
  Expected: exit 0 and `build/rehearsal/probe.avi` larger than 100 KB. If the template refuses, record a `Ruling:` and record from the editor instead (`"$G" --path dimenship --write-movie <abs>.avi …`). The sheet then says so, because D12's "from that build" can no longer hold.
- [x] **Step 3: Write `tools/rehearse.sh`**, then `chmod +x`. Running `tools/rehearse.sh build/rehearsal/export` must exit 0 or 1 and leave its report.
- [x] **Step 4: Record the fallback video**: `tools/rehearse.sh build/rehearsal/video --movie`.

  Expected:
  - exit 0 or 1;
  - `build/rehearsal/video/dimenship-demo.avi` exists;
  - its report's rows are within 5% / 2 s of Step 3's export report.

  Note the file's size and the run's wall time in the commit body. Nothing under `build/` is committed.
- [x] **Step 5: Commit**: `feat: one command rehearses the meeting build and records the fallback video`

---

### Task 7: The rehearsal sheet and the record

**Files:**
- Create: `docs/publisher-demo-rehearsal-sheet.md`
- Modify: `CLAUDE.md`, `docs/superpowers/specs/2026-12-11-publisher-demo-design.md`, this plan

- [x] **Step 1: The sheet.** One printed page: at most 60 lines, no paragraph over three lines. In order:
  1. **Before the meeting, on the laptop**, in PowerShell from the build folder:
     - `.\Dimenship.console.exe --headless -- --verify-checkpoints` (twelve `ok`);
     - `.\Dimenship.console.exe -- --rehearse --rehearse-out C:\rehearsal` (read `report.md`; exit 0 is clean);
     - `.\Dimenship.console.exe --write-movie C:\rehearsal\dimenship-demo.avi --fixed-fps 30 -- --rehearse --rehearse-out C:\rehearsal`, the fallback video, recorded on that GPU (D12).
  2. **The keys**:
     - F5 resets the beat, F6 goes to the previous beat, F7 to the next, F8 fast-forwards a wait;
     - Space pauses;
     - Enter acknowledges;
     - any key or click finishes a reveal.
  3. **Beat by beat**, as a table: beat, the spec's target time, what you do, and where F8 saves the wait. These are the moves of Task 3's table, in a presenter's words. The fix beat says exactly what to drop and where: *Wait Until Clear* before *Take Sample* in rule 3.
  4. **If something goes wrong**:
     - a stuck wait: F8;
     - a wrong turn: F5, then the beat again;
     - lost: F7 to the next beat;
     - the build will not start: play the fallback video.
- [x] **Step 2: CLAUDE.md.**
  - Add `scripts/rehearsal/` and `tools/rehearse.sh` to the layout.
  - In Building and testing, add the rehearse command and `tools/rehearse.sh`.
  - Add a bullet beside the presenter kit:
    - **`--rehearse` is the only way the autopilot runs**;
    - it never reads or writes `layout.json`;
    - it judges frame time against D1 through `RehearsalReport`;
    - its exit codes are 0, 1 and 2;
    - a step it cannot take stops the run and names itself;
    - `DropBefore` is the one move made through handlers and not input, and why.
  - Name `FrameClock` in the Shell paragraph, saying that every reveal, the scene trace and the crossfade use it, and why.
  - Fix any line Plan 7 made false, such as "the overlay accumulates wall time" if it is worded that way.
- [x] **Step 3: The spec.**
  - In the Workstreams table, under "Pace tuning, rehearsal, a recorded fallback video", add: "Built in Plan 7: `--rehearse`, `tools/rehearse.sh`, the record in `docs/reviews/2026-12-12-publisher-demo-rehearsal.md`".
  - In D12, the fallback-video bullet gets the command and notes that it records the autopilot's run.
- [x] **Step 4: This plan**: `Status: Built`, every box ticked.
- [x] **Step 5: Run the suites** (`dotnet test DimenshipGame.sln`, all pass), then commit: `docs: the presenter has one page for the meeting and the record says how to rehearse`
