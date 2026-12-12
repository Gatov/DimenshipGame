# Publisher Demo 5: Mission Animations Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built

**Goal:** While a demo craft is away, a glass panel over the shell plays the trip in line art. At the
Shallow Rift the bot mines. At the Native Strata Archive the bot walks the program it launched
with: scorched under the patrol on the first trip, and waiting the patrol out on the fixed one. The
craft lands as the animation ends.

**Architecture:**
- **The rules are pure.** They live in `Dimenship.ShellModel` and are tested against the shipped
  vessel:
  - The resolver's walk records the bot's steps.
  - A timeline lays those steps out over the site's work span, beside an authored patrol that is
    the same for every program.
  - A trip clock turns a mission and a tick into a moment of the trip.
  - A stage pose turns that moment into where the craft, the bot and the patrol are.
- **The Godot layer only draws that pose.** The scene's line art is drawn through the existing
  projection glow, and places come from a JSON sidecar beside each scene SVG, as the loadout frames
  already do.
- **The animation is driven by simulation ticks, never by a clock of its own.** Pausing, changing
  speed, F8 and a jump therefore cannot put it out of step with the kernel. The craft lands as it
  ends, by construction.

**Tech Stack:** Godot 4.7.1 .NET, C#, .NET 8, NUnit 4.5.1, System.Text.Json, hand-written SVG.

**Spec:** `docs/superpowers/specs/2026-12-11-publisher-demo-design.md` (Decisions 2, 3, 5, 11, 12 and 13, and the workstream "Mission animation player, two scenes, three timelines").

## Why

The spec puts the demo's argument in beat 7. On the first trip the patrol sweeps past, the alarm
trips and the sample is scorched. After one card is added, the same world replays and the bot waits
the patrol out. That replay is what makes the fix read as understanding and not a reroll (D2).

Today a launch hands off to a countdown over a still base graph. The spec lists that as an
anti-goal ("the publisher watches a still screen for more than a few seconds"). This plan builds
the "mission animation player, two scenes, three timelines" workstream.

The spec's table of what survives approach A (D5) shapes the code:
- **Durable:** the player, the trip clock, the timeline and pose model, and the scene art.
- **Thrown away later:** only the authored layout of the Rift's work and of the archive's patrol.

Two calls are made here rather than left open:
- **The laser draw-on and the tilted rise are Plan 6's** (D3's polish, with the plates' art). Here
  the panel simply shows.
- **The bots keep the Hauler and Surveyor frames.** D11 left whether they earn frames of their own
  to this plan. The animation draws a small bot glyph, not the frame, so a new frame would buy
  nothing on screen.

The bot's archive moves are not authored. They come from the walk the debrief already judges, so
the animation and the trace cannot tell two stories. Three timelines still exist, as the spec asks:
the Rift, the preset's archive trip and the fixed archive trip. The archive pair is derived from
the walk.

## Global Constraints

- Godot 4.7.1 with C#, .NET 8, and every repository rule in `CLAUDE.md`.
- **`Dimenship.Core` gets no code change in this plan.** Only `dimenship/content/catalog/strata.json`
  changes, with its pins in `ShippedExpeditionTests`.
- **No hard-coded colours.** Everything comes from `ShellPalette`, and new controls are themed in
  `ShellTheme`.
- **Art is line art only, authored as SVG by Claude, "white strokes only, colour and glow left to
  the projection shader"** (D12). Use the register of `dimenship/assets/loadouts/frames/`:
  - `fill="none" stroke="#ffffff"`, round caps and joins.
  - A `1200x720` viewBox for scenes.
  - The import sidecar must be `importer="keep"`.
- **"The vessel keeps running during a mission animation"** and **"The animation never waits on a
  still vessel"** (D11).
- **The second archive run "replays the site of 2a exactly: same route, same patrol, same timing.
  Only the program differs."** (D2).
- **The resolver stays the stand-in it is.** It reads a `MissionProgram` and never a Programs mock
  draft (D5, D8).
- **What the animation shows is authored**, and is confined to the far side of the launch (D6).
- **A trip lasts 35 to 55 seconds of wall time at the demo speed** (×5). This is the beat budget
  in D1: beat 3 is 1:15 including the load and unload, and beat 7 is 3:00 for two trips plus the
  debrief and the fix.
- **Checkpoints are recorded, never hand-edited.** After the retune, regenerate them with
  `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`.
- **Formatting:**
  - Test names are sentences with underscores between clauses.
  - Doc comments explain why, and name the failure they prevent.
  - Commits use `feat:`, `test:`, `docs:` or `refactor:`, then a lowercase declarative sentence and
    a prose body, ending with these trailers:

    ```
    Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
    Claude-Session: https://claude.ai/code/session_018KVEmHKVAWPozVYzsgGhzK
    ```
- **Work on branch `claude/publisher-demo-5`, cut from `master`.**

## Review Focus

1. **The presenter presses Space mid-trip, then Space again.** The animation stands still while
   paused and resumes without jumping backward. Covered by Task 2's
   `TheMoment_NeverGoesBackward_AsTicksAndSubTicksAdvance` and Task 6's driven check.
2. **The presenter presses `]` to ×30, or F8, mid-trip.** The animation stays in step, and it is
   gone, not frozen, on the tick the craft lands. Covered by Task 2's
   `TheTrip_ReachesAThousand_OnTheTickItLands` and Task 6's driven check.
3. **A program edited into an odd shape** (many moves, no return, a sample taken away from the
   shelf, two waits). The animation still fits the work span, ends with the bot back at the landing
   and never contradicts the debrief. Covered by Task 3's timeline tests.
4. **A cancel while Preparing, or an F5/F6/F7 jump while a trip is on screen.** The panel
   disappears instead of standing over the shell with a trip that no longer exists. Covered by
   Task 2's `TripOnScreen` tests and Task 6's driven check.
5. **Scene art missing or broken in an export.** The trip still shows its site, phase, countdown
   and a progress meter, and a warning is logged. Never a crash and never blank glass. Covered by
   Task 4's serializer tests and Task 5's fallback.

---

### Task 1: The archive walk records what the bot did

**Files:**
- Modify: `src/Dimenship.ShellModel/Demo/ArchiveRetrieval.cs`
- Test: `tests/Dimenship.ShellModel.Tests/ArchiveRetrievalTests.cs` (exists; add to it)

**Interfaces:**
- Produces:
  - `public enum WalkStepKind { MoveTo, WaitForPatrol, TakeSample, Scorched, ReturnToCraft }`
    (append-only).
  - `public sealed record WalkStep(WalkStepKind Kind, string? Waypoint, int Rule)`. `Rule` is the
    rule's on-screen number (list position plus one). `Waypoint` is the bot's position after the
    step.
  - `public sealed record MissionWalk(MissionOutcome Outcome, IReadOnlyList<WalkStep> Steps)`.
  - `public static MissionWalk ArchiveRetrieval.Walk(MissionProgram program)`.
  - `Resolve(program)` becomes `Walk(program).Outcome`, and its outcomes are unchanged.

**Recording rule (decided here):** a step is recorded only when an action changes the bot or ends
the walk.
- A `MoveTo` with a waypoint is recorded. A `MoveTo` with a null waypoint is not.
- Every performed `WaitForPatrol` is recorded.
- A `TakeSample` is recorded only at the shelf: `TakeSample` when it succeeds, `Scorched` when it
  ends the walk. Away from the shelf, or with the sample already held, nothing is recorded.
- A `ReturnToCraft` is recorded.

`MissionOutcome`'s equality is untouched. `MissionWalk` holds a list, so its tests compare `Steps`
with `Is.EqualTo` (NUnit compares sequences) and never compare two walks with `==`.

- [x] **Step 1: Write the failing tests**

```csharp
[Test]
public void ThePresetsWalk_IsTwoMovesThenTheScorch()
{
    var walk = ArchiveRetrieval.Walk(ArchiveRetrieval.Preset);
    Assert.That(walk.Steps, Is.EqualTo(new[]
    {
        new WalkStep(WalkStepKind.MoveTo, ArchiveRetrieval.Archive, 1),
        new WalkStep(WalkStepKind.MoveTo, ArchiveRetrieval.Shelf, 2),
        new WalkStep(WalkStepKind.Scorched, ArchiveRetrieval.Shelf, 3),
    }));
    Assert.That(walk.Outcome, Is.EqualTo(ArchiveRetrieval.Resolve(ArchiveRetrieval.Preset)));
}

[Test]
public void TheFixesWalk_WaitsTakesTheSample_AndGoesHome()
{
    Assert.That(ArchiveRetrieval.Walk(DemoPlaythrough.AuthoredFix).Steps.Select(s => s.Kind), Is.EqualTo(new[]
    {
        WalkStepKind.MoveTo, WalkStepKind.MoveTo, WalkStepKind.WaitForPatrol,
        WalkStepKind.TakeSample, WalkStepKind.ReturnToCraft,
    }));
}

[Test]
public void ASampleTakenAwayFromTheShelf_IsNotAStep()  // a program whose rule 1 takes a sample at the landing, then moves on as the preset does
[Test]
public void AMoveWithNoWaypoint_IsNotAStep()
[Test]
public void AWalkThatNeverReachesTheShelf_HasNoSampleAndNoScorch()  // Outcome.Kind == Stalled
[Test]
public void EveryStepNamesTheRuleThatFiredIt()  // Preset: rules 1, 2, 3; AuthoredFix: rules 1, 2, 3, 3, 4
```

- [x] **Step 2: Run them and watch them fail.**
  Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~ArchiveRetrievalTests"`.
  Expected: a compile failure naming `Walk` / `WalkStep`.
- [x] **Step 3: Implement.** The private `Walk` class gains a `List<WalkStep>` that `Perform`
  appends to, following the rule above. Rename the class to `Walker` so the public `Walk` method
  can take the name.
- [x] **Step 4: Run the whole ShellModel suite.** Expected: all green, and every existing resolver
  test unchanged.
- [x] **Step 5: Commit**, with the subject `feat: the archive walk records each step the bot took`.

---

### Task 2: A trip clock, a demo pace, and trips short enough to watch

**Files:**
- Create: `src/Dimenship.ShellModel/Missions/TripClock.cs` (holds `TripMoment`, `TripClock` and
  `TripOnScreen`)
- Create: `src/Dimenship.ShellModel/Missions/MissionPace.cs`
- Modify: `dimenship/content/catalog/strata.json`
- Modify: `tests/Dimenship.Core.Tests/Simulation/ShippedExpeditionTests.cs`
- Regenerate: `dimenship/demo/checkpoints/*.json` (24 files)
- Test: `tests/Dimenship.ShellModel.Tests/TripClockTests.cs`

**Interfaces:**
- Produces, in namespace `Dimenship.ShellModel.Missions`:
  - `public sealed record TripMoment(MissionPhase Phase, int PhasePermille, int TripPermille)`.
  - `public static TripMoment? TripClock.Of(MissionState mission, StratumDefinition site, long tick, int subTickPermille)`
    - It returns null for `Cancelled` and `Lost`.
    - `Unloading` and `Delivered` give `(phase, 1000, 1000)`.
    - Phase lengths are `SimulationEngine.LaunchPreparationTicks` for Preparing,
      `site.TransitTicks` for Outbound and Inbound, and `site.WorkTicks` for Working.
    - A phase's start is `PhaseEndsAtTick - length`.
    - `PhasePermille = clamp(((tick - start) * 1000 + subTickPermille) / length, 0, 1000)`.
    - `TripPermille` is the same formula over the whole trip, measured from
      `mission.DepartedAtTick` with total `LaunchPreparationTicks + 2 * TransitTicks + WorkTicks`.
    - Verify in the test that `DepartedAtTick` is the launch tick. If it is not, measure from the
      start of Preparing instead and say so in the doc comment.
  - `public static MissionState? TripOnScreen.Pick(WorldSnapshot snapshot, IReadOnlyCollection<StratumId> sites)`.
    It returns the under-way mission (`MissionPhases.IsUnderWay`) with the highest `Id` whose
    `Site` is in `sites`, or null.
  - `public static class MissionPace { public const int DemoSpeed = 5; }`. Its doc says the value
    must be one of `SimulationDriver.Speeds` (`{ 0, 1, 5, 30 }`), which this assembly cannot see.

**Retune (decided here):**
- `shallow_rift`: `transitTicks` 20, `workTicks` 160. That is 10 + 40 + 160 = 210 ticks, or 42 s at
  ×5.
- `native_archive`: `transitTicks` 20, `workTicks` 200. That is 250 ticks, or 50 s at ×5.
- Rewrite both sites' `notes` to say the values are tuned so the trip plays in under a minute at
  the demo speed (`MissionPace.DemoSpeed`), and that the animation spans the whole trip.

- [x] **Step 1: Write the failing tests** (`TripClockTests`, over a real engine on the shipped
  vessel, launching through the same helpers `DemoDirectorTests` uses; move them to `Vessel` if
  they are private)

```csharp
[Test]
public void TheTrip_ReachesAThousand_OnTheTickItLands()
// Launch to the archive. Step one tick at a time until the mission is Unloading or Delivered.
// On every tick before that, TripPermille < 1000. On the landing tick it is 1000.

[Test]
public void TheMoment_NeverGoesBackward_AsTicksAndSubTicksAdvance()
// Over the whole trip, for sub in {0, 250, 999} on each tick: (TripPermille) is non-decreasing,
// and PhasePermille is non-decreasing within one phase.

[Test]
public void APhase_StartsAtZero_AndEndsAtAThousand()
// On the first tick seen in Outbound, PhasePermille == 0 with sub 0.
// On the last tick before Working, PhasePermille >= 990 with sub 999.

[Test]
public void ACancelledTrip_HasNoMoment_AndIsNotOnScreen()
// Launch, then CancelExpedition while Preparing:
// TripClock.Of(...) is null and TripOnScreen.Pick(...) is null.

[Test]
public void ADeliveredTrip_IsNotOnScreen()

[Test]
public void OnScreen_IsTheNewestTripUnderWay_AtASiteWithAScene()
// Build the snapshot's Missions list by hand: two missions under way, ids 3 and 5, sites in the
// set; the result is id 5. Also a mission under way at a site outside the set: null.

[Test]
public void EveryShippedTrip_PlaysInThirtyFiveToFiftyFiveSeconds_AtTheDemoSpeed()
// For each site in Shipped.Catalog.Strata, (LaunchPreparationTicks + 2 * TransitTicks + WorkTicks)
// / MissionPace.DemoSpeed is in [35, 55].
```

- [x] **Step 2: Run them and watch them fail.** Expected: a compile failure. With the retune not
  yet made, the last test fails: the Rift reads 98 seconds.
- [x] **Step 3: Implement the three types. Retune `strata.json`.** In `ShippedExpeditionTests`,
  update the pins from 60/360 and 90/480 to 20/160 and 20/200.
- [x] **Step 4: Re-record the checkpoints.** Run
  `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`.
  Expected: all 24 files rewritten, with only tick-bearing content changing.
- [x] **Step 5: Run every suite.** `dotnet test DimenshipGame.sln` should be all green,
  `TheShippedCheckpoints_AreWhatRecordingGivesToday` included. Read the play-through's printed
  beat-change ticks in the `PublisherDemoTests` output and record them in the report: the old path
  finished at tick 2699, and the new one should be shorter.
- [x] **Step 6: Commit.** Subject: `feat: a trip has a clock the shell can draw by, and the demo's
  trips play in under a minute`.

---

### Task 3: Timelines and the stage pose

**Files:**
- Create: `src/Dimenship.ShellModel/Missions/MissionTimeline.cs` (holds `TimelineEventKind`,
  `TimelineEvent`, `Leg`, `MissionTimeline` and `StagePose`)
- Create: `src/Dimenship.ShellModel/Demo/DemoTimelines.cs`
- Modify: `src/Dimenship.ShellModel/Demo/DemoDirector.cs` (adds `ProgramOf`)
- Test: `tests/Dimenship.ShellModel.Tests/DemoTimelinesTests.cs`, and `DemoDirectorTests` for
  `ProgramOf`

**Interfaces:**
- Consumes: `ArchiveRetrieval.Walk` and `WalkStep` (Task 1), `TripMoment` (Task 2).
- Produces, in `Dimenship.ShellModel.Missions`:
  - `public enum TimelineEventKind { Move, Hold, Wait, Sample, Alarm, Mine, Return }`
    (append-only).
  - `public sealed record TimelineEvent(TimelineEventKind Kind, string From, string To, int Start, int End)`.
    `Start` and `End` are permille of the Working phase. `From == To` for an event that stands
    still.
  - `public sealed record Leg(string From, string To, int Permille)`: a point `Permille` of the way
    from one place to another.
  - `public sealed record MissionTimeline(IReadOnlyList<TimelineEvent> Bot, IReadOnlyList<TimelineEvent> Patrol)`,
    with `public (Leg Where, TimelineEventKind Doing) BotAt(int permille)` and
    `public Leg? PatrolAt(int permille)`:
    - Inside an event, the leg is `(From, To, (p - Start) * 1000 / (End - Start))` and the event's
      kind.
    - Between events, or after the last, the actor stands at the previous event's `To` and is doing
      `Hold`.
    - Before the first event, the actor stands at the first event's `From`.
    - `PatrolAt` is null when `Patrol` is empty.
  - `public sealed record StagePose(Leg Craft, Leg? Bot, TimelineEventKind? Doing, Leg? Patrol, bool Alarm)`
    with `public static StagePose At(TripMoment moment, MissionTimeline timeline)`:

    | Phase | Craft | Bot | Patrol | Alarm |
    |---|---|---|---|---|
    | Preparing | `("approach","approach",0)` | null (aboard) | `PatrolAt(0)` | false |
    | Outbound | `("approach","landing",PhasePermille)` | null | `PatrolAt(0)` | false |
    | Working | `("landing","landing",0)` | `BotAt(PhasePermille)` | `PatrolAt(PhasePermille)` | `Doing == Alarm` |
    | Inbound | `("landing","approach",PhasePermille)` | null | `PatrolAt(1000)` | false |
    | Unloading, Delivered | `("approach","approach",0)` | null | `PatrolAt(1000)` | false |

- Produces, in `Dimenship.ShellModel.Demo`:
  - `public static class DemoTimelines`, with:
    - `public static IReadOnlyCollection<StratumId> Sites` (`shallow_rift`, `native_archive`).
    - `public static MissionTimeline Rift()`.
    - `public static MissionTimeline Archive(MissionWalk walk)`.
    - `public static MissionTimeline? For(StratumId site, MissionProgram? program)`: null for any
      other site. The archive with a null program walks `ArchiveRetrieval.Preset`.
    - `public const int PatrolArrives = 350, PatrolLeaves = 650`.
  - `public MissionProgram? DemoDirector.ProgramOf(MissionId mission)`: the program captured for
    that trip, or null.

**Place ids (decided here; Task 4's sidecars must place every one):**
- Every scene: `approach`, `landing`.
- Rift: `seam`.
- Archive: `archive`, `record_shelf` (the `ArchiveRetrieval` waypoint ids), `patrol_post` and
  `patrol_watch`.

**Layout values (decided here):**
- **The Rift:**
  - `Move landing→seam [0,200]`
  - `Mine seam [200,800]`
  - `Return seam→landing [800,1000]`
  - No patrol.
- **Archive patrol** (the same list for every program, D2):
  - `Move patrol_post→patrol_watch [150,350]`
  - `Hold patrol_watch [350,650]`
  - `Move patrol_watch→patrol_post [650,850]`
- **Archive bot.** The walk's steps are laid out in order from 0, each starting where the last
  ended:
  - `MoveTo` is `Move` from the current place to the step's waypoint, 200 long.
  - `WaitForPatrol` is `Wait` in place until `PatrolLeaves` if it starts before that, otherwise
    50 long.
  - `TakeSample` is `Sample` in place, 100 long.
  - `Scorched` is `Alarm` in place, 150 long, followed by `Return` to `landing`, 200 long.
  - `ReturnToCraft` is `Return` to `landing`, 200 long.
  - If the last event does not end at `landing`, append a `Return` to `landing`, 200 long: the
    craft recalls the bot, because the kernel brings it home either way.
  - If the total exceeds 1000, scale every bot event's `Start` and `End` by `1000 / total`
    (integer, floor) and set the last `End` to 1000.

  **Amended by the final review's fixes** (the two rules above were built and then replaced, because
  scaling dragged the wait, the sample and the alarm off the patrol, which is not scaled, and a
  recall straight after a stalled walk drew a bot holding the sample walking it home under a debrief
  of "No sample"):
  - The first `Wait` or the `Alarm` is the anchor. A `Wait` ends at `PatrolLeaves`, and the steps
    before it fit in `[0, PatrolLeaves - 50]`. An `Alarm` starts at the later of where the steps
    before it end and `PatrolArrives`, with the bot standing (no event) at the shelf until then, and
    the steps before it fit in `[0, PatrolLeaves - 150]`. The steps after the anchor, or all of them
    when there is none, fit what is left of the span.
  - Steps that do not fit are compressed, never cut: each keeps at least 20, and the rest of the
    span is shared in proportion to what each had above that.
  - A recall is `Return` to `landing` at `[800,1000]`, and the walk is laid out to end by 750, so a
    stalled bot stands idle where it stopped. A walk whose own move reaches the landing is not
    recalled and keeps that move.
  - The preset's and the fix's lists below are unchanged by the amendment.

The preset's bot list is therefore:
- `Move landing→archive [0,200]`
- `Move archive→record_shelf [200,400]`
- `Alarm [400,550]`
- `Return record_shelf→landing [550,750]`

The alarm falls inside the patrol's `[350,650]`.

The fix's bot list is:
- `Move [0,200]`
- `Move [200,400]`
- `Wait [400,650]`
- `Sample [650,750]`
- `Return [750,950]`

The sample starts as the patrol leaves.

- [x] **Step 1: Write the failing tests**

```csharp
[Test] public void ThePresetsTrip_TripsTheAlarm_WhileThePatrolIsAtTheShelf()   // exact bot list above; Alarm.Start >= PatrolArrives && Alarm.End <= PatrolLeaves
[Test] public void TheFixesTrip_WaitsThePatrolOut_ThenSamples()                // exact bot list above; Sample.Start >= PatrolLeaves
[Test] public void ThePatrol_IsTheSameForEveryProgram()                         // Patrol lists of Preset, AuthoredFix, and a stalled program are equal
[Test] public void EveryArchiveTrip_EndsWithTheBotAtTheLanding_InsideTheWorkSpan()
    // for Preset, AuthoredFix, a program that never reaches the shelf, one that returns empty, and
    // one of 8 rules bouncing archive<->record_shelf (no sample): last bot event's To == "landing",
    // every End <= 1000, every Start < End, events non-overlapping and in order
[Test] public void TheAnimation_NeverContradictsTheDebrief()
    // for the same programs: Alarm present iff Outcome.Kind == Scorched; Sample present iff Recovered
    // (amended by the final review: Sample present iff the walk took one, and a stalled walk that
    // needs a recall ends in a Return at [800,1000] after the bot stands idle; the review's five
    // counter-examples joined the programs, and TheMomentsThatMeetThePatrol_StayOnIt_HoweverLongTheRoute
    // holds every recovered Sample at or after PatrolLeaves and every Alarm in [PatrolArrives, PatrolLeaves))
[Test] public void TheRiftTrip_GoesToTheSeam_Mines_AndComesBack()
[Test] public void ThePose_HasTheBotAboard_UntilTheCraftHasLanded()            // StagePose.At for each phase per the table
[Test] public void ThePose_RaisesTheAlarm_OnlyDuringTheAlarm()                  // preset at Working 475 → Alarm; at 300 and 600 → not
[Test] public void BetweenEvents_TheBotStandsWhereTheLastOneLeftIt()           // BotAt at a gap returns (To, To, 0) and Hold
[Test] public void ASiteWithNoScene_HasNoTimeline()                            // DemoTimelines.For(new StratumId("nowhere"), null) is null
[Test] public void TheDirector_KnowsTheProgramATripLaunchedWith()               // in DemoDirectorTests: after a launch is observed, ProgramOf(id) equals what was on screen; an unknown id is null
```

- [x] **Step 2: Run them and watch them fail.** Expected: a compile failure.
- [x] **Step 3: Implement** to the values above.
- [x] **Step 4: Run the ShellModel suite.** Expected: all green.
- [x] **Step 5: Commit.** Subject: `feat: a trip's timeline comes from the walk the debrief judges,
  under one authored patrol`.

---

### Task 4: The two scenes, the glyphs, and their placement files

**Files:**
- Create the scenes:
  - `dimenship/assets/missions/scenes/shallow_rift.svg`, `.svg.import` and `.json`
  - `dimenship/assets/missions/scenes/native_archive.svg`, `.svg.import` and `.json`
- Create the glyphs: `dimenship/assets/missions/glyphs/craft.svg`, `bot.svg` and `patrol.svg`, each
  with its `.svg.import`.
- Create `src/Dimenship.Shell/SceneArtSerializer.cs`, holding `SceneArt`, `SceneArtLoadResult`,
  `SceneArtSerializer` and `ScenePoint`.
- Modify `tests/Dimenship.ShellModel.Tests/Dimenship.ShellModel.Tests.csproj` to copy
  `..\..\dimenship\assets\missions\scenes\*.json` with `LinkBase="scenes"`.
- Tests:
  - Create `tests/Dimenship.Shell.Tests/SceneArtSerializerTests.cs`.
  - Create `tests/Dimenship.ShellModel.Tests/SceneArtTests.cs`.

**Interfaces:**
- Produces, in `Dimenship.Shell`, on `FrameArtSerializer`'s contract (warnings rather than
  exceptions, every DTO field nullable, unknown fields refused, integer coordinates):
  - `public sealed record SceneArt(string Scene, string Artwork, (int Width, int Height) Canvas, IReadOnlyDictionary<string, (int X, int Y)> Places)`
  - `public sealed record SceneArtLoadResult(SceneArt? Art, IReadOnlyList<string> Warnings)`
  - `public static SceneArtLoadResult SceneArtSerializer.Load(string? json)`. Any warning means
    `Art` is null. It warns about:
    - a missing field;
    - a place id not matching `^[a-z][a-z0-9_]*$`;
    - a place outside the canvas;
    - a scene without `approach` and `landing`.
  - `public static (int X, int Y) ScenePoint.Lerp((int X, int Y) from, (int X, int Y) to, int permille)`,
    with permille clamped to 0–1000.
- The sidecar format:

  ```json
  {
    "notes": "...",
    "scene": "native_archive",
    "artwork": "native_archive.svg",
    "canvas": { "width": 1200, "height": 720 },
    "places": { "approach": { "x": 0, "y": 0 }, "landing": { "x": 0, "y": 0 } }
  }
  ```

  The real coordinates are the artist's.

**The art (D12; the owner reviews it and may redraw any of it):**
- **`native_archive.svg`:**
  - A plan view of a ruined hall.
  - A landing pad marked at `landing`.
  - An approach corridor from the frame edge (`approach`).
  - The hall's entrance at `archive`.
  - A shelf block with record slots at `record_shelf`.
  - A guard post at `patrol_post`.
  - A dashed sightline arc around `patrol_watch`, which stands near the shelf.
- **`shallow_rift.svg`:**
  - A chasm in plan view.
  - Strata contour lines.
  - A landing pad.
  - An approach.
  - A marked seam at `seam`.
- **Glyphs** (64x64 viewBox):
  - `craft`: a wedge with an engine bar.
  - `bot`: a small chassis on legs.
  - `patrol`: a sentinel with a sweep arc.
- **Every `.svg.import`** is the two lines `[remap]` and `importer="keep"`, exactly as
  `hauler_frame.svg.import`. Then run Godot once headless (`--headless --path dimenship --import`)
  and confirm it leaves them unchanged.

- [x] **Step 1: Write the failing tests.** In Shell.Tests, against literal JSON:

```csharp
[Test] public void AGoodSidecar_LoadsEveryPlace()
[Test] public void AMissingField_IsWarned_AndThereIsNoArt()
[Test] public void AnUnknownField_IsRefused()
[Test] public void AFractionalCoordinate_IsRefused()
[Test] public void APlaceOutsideTheCanvas_IsWarned()
[Test] public void ASceneWithoutAnApproachOrALanding_IsWarned()
[Test] public void Lerp_IsTheEndsAtZeroAndAThousand_AndClampsBeyond()
```

  In ShellModel.Tests, against the copied shipped sidecars:

```csharp
[Test] public void EveryShippedScene_Loads_WithNoWarnings()
[Test] public void EveryPlaceATimelineNames_IsPlacedInItsScene()
    // for Rift(), For(archive, Preset), For(archive, AuthoredFix): every From/To of Bot and Patrol,
    // plus "approach" and "landing", is a key of that scene's Places
```

- [x] **Step 2: Run them and watch them fail.**
- [x] **Step 3: Implement the serializer.** Draw the five SVGs, then write the sidecars with
  coordinates matched to the drawings. Each sidecar's `notes` says that the coordinates are SVG
  user units and must match the drawing, as `hauler_frame.json`'s does.
- [x] **Step 4: Run the Shell and ShellModel suites.** Expected: all green. Then view each SVG
  rasterised. A quick way: open it in the Godot editor's FileSystem preview, or render it with
  `Image.LoadSvgFromString` in a scratch scene. Check that the strokes are white on transparent
  and that every place sits on the feature it names.
- [x] **Step 5: Commit.** Subject: `feat: the rift and the archive are drawn, with their places in
  a sidecar`.

---

### Task 5: The player draws a pose in line art

**Files:**
- Create: `dimenship/scripts/ui/missions/SvgRaster.cs`. It takes the rasterise-and-cache half out
  of `FrameArtLibrary`, keyed by a string, with the quarter-step cache.
- Modify: `dimenship/scripts/ui/focus/loadouts/FrameArtLibrary.cs`, so that it calls `SvgRaster`.
- Create: `dimenship/scripts/ui/missions/MissionArtLibrary.cs`
- Create: `dimenship/scripts/ui/missions/MissionAnimation.cs`
- Create: the `.uid` sidecar for each new script, generated by
  `--headless --path dimenship --import` and never by hand.

**Interfaces:**
- Consumes: `SceneArtSerializer` (Task 4), `StagePose`, `MissionTimeline` and `TripMoment`
  (Tasks 2–3), `ProjectionGlow.Create()`, `ShellTheme.Briefing()`, `ShellTheme.Text`, and the
  `ShellPalette` colours (`Projection`, `StateFault`).
- Produces:
  - `public static ImageTexture? SvgRaster.Rasterise(string key, string svg, int scalePermille)`.
  - `public static SceneArtEntry MissionArtLibrary.Scene(StratumId site)` and
    `public static string? MissionArtLibrary.Glyph(string name)`, with
    `public sealed record SceneArtEntry(SceneArt? Art, string? Svg, IReadOnlyList<string> Warnings)`.
    They read `res://assets/missions/scenes/{site}.json` and `.svg`, and
    `res://assets/missions/glyphs/{name}.svg`, through `FileAccess` (an export packs `res://`).
    Each problem is warned once per process.
  - `public sealed partial class MissionAnimation : PanelContainer`, with:
    - `public void Bind(StratumDefinition site, MissionTimeline timeline)`, called once per trip.
    - `public void Present(TripMoment moment)`, called per frame while shown.

**What it draws (decided here):**
- **The panel** is glass, with the same stylebox as the briefing panel (`ShellTheme.Briefing()`).
  Its header row holds three readings:
  - `MISSION · {SITE LABEL}` in `Caption`.
  - The phase word in `Value`: `PREPARING`, `OUTBOUND`, `ON SITE`, `INBOUND` or `UNLOADING`.
  - The trip time left as `mm:ss` of simulated time, in `Value`.
- **The stage** below the header:
  - The scene texture, rasterised at the stage's scale, drawn through a `ProjectionGlow` material,
    letterboxed to the canvas aspect.
  - The glyphs at their poses: each `Leg` resolves to `ScenePoint.Lerp(Places[From], Places[To], Permille)`,
    mapped from canvas units to stage pixels.
  - The bot glyph, drawn only while `Bot` is not null.
  - While `Alarm` is true: a ring in `ShellPalette.StateFault` around the bot, and the phase word
    replaced by `ALARM`.
- **The fallback:** when the scene has warnings, the stage is replaced by one `Note` line naming
  the first warning and a meter (`ShellTheme`'s meter) filled to `TripPermille`. The panel still
  shows, so a broken file costs the art and not the trip.
- **No colour literals.** The glyphs are tinted through the same glow material.

- [x] **Step 1: Build `SvgRaster`.** Move `FrameArtLibrary`'s rasterise-and-cache code into it and
  make `FrameArtLibrary` call it. Run `dotnet build dimenship/Dimenship.csproj`: 0 warnings. Then
  open Robotics in the game and confirm the Hauler frame still draws.
- [x] **Step 2: Implement `MissionArtLibrary` and `MissionAnimation`.**
- [x] **Step 3: Verify in the engine.** Run a throwaway scene or script, kept in the scratchpad and
  never committed, that adds a `MissionAnimation` bound to `DemoTimelines.For(native_archive, Preset)`.
  Present it at Working 475 (the alarm), at Outbound 500, and at Working 700 with the fix's
  timeline, and screenshot each. Expected:
  - At Working 475: the bot is at the shelf, the patrol is at its watch, and the alarm ring is on.
  - At Outbound 500: the craft is halfway in and there is no bot.
  - At Working 700 with the fix: the bot is sampling and the patrol is walking away.
  - Then rename `native_archive.json` in a scratch copy and confirm the fallback line and meter
    show, with one warning logged.
- [x] **Step 4: Run every suite, and rebuild Godot.** Expected: green, and 0 warnings.
- [x] **Step 5: Commit.** Subject: `feat: a mission's pose is drawn as projected line art over
  glass`.

---

### Task 6: The demo plays the trip, and the record says so

**Files:**
- Modify: `dimenship/scripts/ui/demo/DemoOverlay.cs`
- Modify: `dimenship/scripts/ui/demo/DemoPorts.cs`
- Modify: `dimenship/scripts/ui/ShellRoot.cs` (`BuildDemoPorts`)
- Modify the docs:
  - `CLAUDE.md`: the layout tree, the ShellModel paragraph, the demo bullet, and a Gotchas line on
    trip timing.
  - The spec: the D5 table rows for the player, timelines and resolver, D11's third bullet, and
    D13's note on the work time.
  - This plan's `Status: Built`.

**Interfaces:**
- Consumes: everything above.
- `DemoPorts` gains two delegates:
  - `Func<int> TickPhasePermille`: `SimulationDriver.TickPhase * 1000`, rounded down. It is zero
    while paused.
  - `Action RunTrip`: `_driver.SetSpeed(MissionPace.DemoSpeed)`.

  Its doc comment widens from "the Programs mock" to "what the overlay may read or change outside
  itself".

**Overlay rules (decided here):**
- **The mission layer is a fourth child of the overlay, beside the tracker, and not a `View`.**
  The tracker stays up during a trip, so its "The craft is home" ticks in sight.
- **It is shown exactly while** the director's stage is `Tracking` **and**
  `TripOnScreen.Pick(snapshot, DemoTimelines.Sites)` is not null. Anything else hides it in the
  same `Present`: a briefing, a plate, a landed or cancelled trip, or the overlay finishing.
- **On the first snapshot showing a new mission id:**
  - Bind the panel to `DemoTimelines.For(site, _director.ProgramOf(id) ?? _ports.Program())`.
  - Call `_ports.RunTrip()` once for that id (D11: "the animation never waits on a still
    vessel"). The overlay never changes the speed again. A presenter who pauses or changes speed
    mid-trip keeps that choice, and the animation follows the ticks either way.
- **`_Process` presents per frame while the layer is shown**, using
  `TripClock.Of(mission, site, _snapshot.Tick, _ports.TickPhasePermille())`.
- **It never sets `ShellActions.Suspended` and never counts in `HoldsInput`.** Space, the speed
  keys and F8 stay live during a trip, which is when F8 is wanted.
- **Placement:** placed like `PlaceTracker`, on the same events.
  - Width: the smaller of 60% of the centre frame's width and 960 px.
  - Height: the canvas aspect, plus the header.
  - Anchored to the frame's bottom centre, inset `ShellPalette.Space2Xl`.
- **Mouse filter `Stop`** on the panel, so a click on the glass never selects a node hidden under
  it.

- [x] **Step 1: Implement the overlay changes and the ports.**
- [x] **Step 2: Run every suite, and rebuild Godot.** Expected: green, and 0 warnings.
- [x] **Step 3: Driven check in the real game** (the controller's throwaway driver, or by hand),
  with a screenshot at each `→`.
  1. DEMO, then F7 to the rift briefing. Acknowledge, LOAD, then LAUNCH while paused.
     - → The panel rises and the status bar reads RUNNING ×5.
     - → Mid-trip: the bot is at the seam, mining.
  2. Press Space.
     - → The bot stands still for 2 seconds of wall time.
  3. Press Space again, then `]` to ×30.
     - → The panel closes on the landing tick, and the tracker ticks "The craft is home".
  4. F7 to the archive briefing. Acknowledge, launch the preset.
     - → The alarm ring shows at the shelf, with the patrol at its watch.
     - → The panel is gone when the debrief rises, and the debrief reads Scorched.
  5. Acknowledge the fix beat and drag WAIT UNTIL CLEAR in front of TAKE SAMPLE. LOAD is not
     needed. LAUNCH.
     - → The bot waits at the shelf while the patrol holds.
     - → It samples as the patrol walks away.
     - → The debrief reads Sample recovered.
  6. Launch an archive trip, then press F8 under it.
     - → The panel is gone and the debrief is up.
  7. Launch an archive trip, then press F5 mid-trip.
     - → The reset lands on the archive briefing with no panel.

  Expected throughout: the console shows nothing beyond Godot's exit-leak lines and the known
  missing-icon warnings.
- [x] **Step 4: Export and verify.** Run `GODOT=<console exe> tools/export-demo.sh`, then from
  PowerShell `build/windows/Dimenship.console.exe --headless -- --verify-checkpoints`. Expected:
  twelve `ok` lines and exit 0.
- [x] **Step 5: Write the docs.** In `CLAUDE.md`, the demo bullet says:
  - the animation follows ticks;
  - it is shown only while tracking, with a trip under way at a site with a scene;
  - the overlay sets ×5 once per trip;
  - the bot's archive moves are derived from the same walk the debrief judges, and only the
    patrol and the Rift's work are authored;
  - a campaign launch shows no animation, because the player lives in the demo overlay.

  Then mark this plan Built.
- [x] **Step 6: Commit.** Two commits:
  - `feat: a demo trip plays in line art over the shell until the craft lands`
  - `docs: the record says the mission animations are built`
