# The First Program Lesson: Implementation Plan

Status: Built, 2026-12-20. The Windows export and the rehearsal wait for the owner's word, so the autopilot's drag and the hint on the glass are compiled and not yet seen.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** After the first UNLOAD TO HOLD, Campaign asks the player to write the pad's unloading program, and shows how, step by step.

**Architecture:** An `Objective` may carry a hint, and `Beat` says which one to show; the tracker draws it. A new directive, `automate_pad`, goes between `rift` and `lawyer`, ticked by what program the pad runs in the snapshot. The playthrough writes the program through `ProgramScreen`, the model the real screen uses, and the autopilot does it with a real drag.

**Tech Stack:** C#, .NET 8, NUnit 4.5.1, Godot 4.7.1 .NET for the shell.

**Spec:** `docs/superpowers/specs/2026-12-20-first-program-lesson-design.md`. "Decision N" below means that document's.

## Why

Programs are the game's central idea and nothing teaches them. The facility programs spec left the pad tutorial for later. The player has just done by hand the one thing the shortest program does.

## Global Constraints

- `Dimenship.Core` is not touched. No save format, content or Programs screen change.
- `Dimenship.ShellModel` never references Godot. Nothing in the shell hard-codes a colour (`ShellPalette`, `ShellTheme`).
- The words are Decisions 1 and 4's, letter for letter. They go into `docs/design/story.md` first.
- Checkpoints are recorded by the tool, never edited by hand.
- Doc comments explain why and name the failure they prevent. Each task updates the `CLAUDE.md` notes of what it changes.
- Commit straight to `master`, with the session's attribution lines. Do not push.
- Tests run with `--filter "TestCategory!=Slow"`. The Windows export and the rehearsal wait for the owner's word.
- An existing test that fails for another reason than a moved number, name or sentence is a finding: never loosen it.

## Review Focus

1. The player automated the pad before the lesson opened: ACKNOWLEDGE passes it, with nothing left to do. (Task 2)
2. The player puts an `IF` around the unload: the lesson still ticks. (Task 2)
3. The player uses + NEW PROGRAM and APPLY and forgets RUN ON: the first step stays open, with its hint. (Task 2)
4. The player writes a program for a factory or for another pad: nothing ticks. (Task 2)
5. Steps ticked out of order, or a beat with no step hints: the tracker shows the first open step's hint or none, never a later one's. (Task 1)

---

### Task 1: A step's hint, shown while the player works

**Files:**
- Modify: `src/Dimenship.ShellModel/Demo/Beat.cs`
- Modify: `dimenship/scripts/ui/demo/ObjectiveChecklist.cs`, `dimenship/scripts/ui/demo/ObjectiveTracker.cs`
- Modify: `src/Dimenship.ShellModel/CLAUDE.md`, `dimenship/scripts/ui/demo/CLAUDE.md`
- Test: `tests/Dimenship.ShellModel.Tests/DemoDirectorTests.cs`

**Interfaces:**
- Produces: `Objective(string Text, Func<DemoState, bool> Done, bool Suggested = false, string? Hint = null)`
- Produces: `public int? HintedObjective(IReadOnlyList<bool> ticks)` on `Beat`: the index of the first unticked objective if it has a hint, otherwise null
- Produces: `ObjectiveChecklist(int? fontSize = null, bool hints = false)`

- [ ] **Step 1: Write the failing test** in `DemoDirectorTests`

```csharp
/// <summary>A hint for a step further on would send the player past the one they are on.</summary>
[Test]
public void OnlyTheFirstOpenStepsHint_IsShown()
{
    Objective Step(string? hint) => new("step", _ => false, Hint: hint);
    Beat Of(params Objective[] steps) =>
        new("b", BeatKind.Directive, "K", "T", new[] { "a" }, steps, null, Array.Empty<string>());

    var both = Of(Step("one"), Step("two"));
    Assert.That(both.HintedObjective(new[] { false, false }), Is.EqualTo(0));
    Assert.That(both.HintedObjective(new[] { true, false }), Is.EqualTo(1));
    Assert.That(both.HintedObjective(new[] { false, true }), Is.EqualTo(0));
    Assert.That(both.HintedObjective(new[] { true, true }), Is.Null);
    Assert.That(Of(Step(null), Step("two")).HintedObjective(new[] { false, false }), Is.Null, "the open step has no hint");
    Assert.That(Of().HintedObjective(Array.Empty<bool>()), Is.Null);
}
```

- [ ] **Step 2: Run it and see it fail to compile**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~OnlyTheFirstOpenStepsHint"`
Expected: build error, `Objective` has no `Hint`.

- [ ] **Step 3: Add `Objective.Hint` and `Beat.HintedObjective`** with the signatures above. The doc comment says why the briefing's `Beat.Hint` is not enough: it goes with the briefing.

- [ ] **Step 4: Run the test.** Expected: PASS.

- [ ] **Step 5: Draw it.** With `hints` true, `ObjectiveChecklist.Bind` builds a wrapped `ShellTheme.Prose` label in `ShellPalette.Projection` (the briefing hint's colour) under each objective that has a hint, indented to the objective's text, `MouseFilter` Ignore, hidden. `Refresh` shows the one at `beat.HintedObjective(ticks)` and hides the rest, writing `Visible` only when it changes. `Refresh` returns early today on rows that did not change, so the hint is set outside that loop, and `Bind` sets it once for a beat with nothing ticked. `ObjectiveTracker` passes `hints: true`; `BriefingPanel` is not changed. The tracker already places itself again on `MinimumSizeChanged`.

- [ ] **Step 6: Build the shell.**

Run: `dotnet build dimenship/Dimenship.csproj`
Expected: 0 errors, no new warnings.

- [ ] **Step 7: Note it** in both `CLAUDE.md` files in one or two sentences each: the rule in the model's, the drawing in the overlay's.

- [ ] **Step 8: Commit** as `feat: a directive's step can say how it is done while the player does it`

---

### Task 2: The lesson

**Files:**
- Modify: `docs/design/story.md`
- Modify: `src/Dimenship.ShellModel/Demo/PublisherDemo.cs`, `DemoPlaythrough.cs`, `Rehearsal/RehearsalReport.cs` (all under `Demo/`)
- Modify: `dimenship/demo/checkpoints/*` (recorded)
- Modify: `CLAUDE.md`, `src/Dimenship.ShellModel/CLAUDE.md`, `dimenship/scripts/ui/demo/CLAUDE.md`
- Test: `PublisherDemoTests.cs`, `DemoPlaythroughTests.cs`, `RehearsalTests.cs`, `DemoCheckpointsTests.cs`, `DemoArtTests.cs` in `tests/Dimenship.ShellModel.Tests/`

**Interfaces:**
- Consumes: `Objective.Hint` (Task 1); `ProgramId.IsWritten`, `ProgramPath.Any(rules, step => ...)`, `WorldSnapshot.Program(id)`, `ExecutorState.Program` (kernel); `ProgramScreen` (`See`, `Pick`, `Edit`, `Apply`, `Draft`, `Refused`) and `ProgramEditor` (`AddRule`, `Insert`)
- Produces: beat id `automate_pad` at index 4

- [ ] **Step 1: Write the words** into `docs/design/story.md`: a section `### Beat 4 — Teach the pad to unload itself (the briefing)` before the lawyer's, with Decision 1's sentence. Renumber the section 2 beat headings after it (4, 5, 6, 6, 8 become 5, 6, 7, 7, 9). Add *The pad unloads itself now.* to the sentence about the directive between Mara's two chats. Add a dated line to the document's history. The history's old beat numbers stay.

- [ ] **Step 2: Write the failing tests** in `PublisherDemoTests`

```csharp
private static readonly ExecutorId LessonPad = new("dock_a");

private static bool[] LessonTicks(Vessel vessel)
{
    var state = new DemoState(vessel.Engine.Snapshot);
    return PublisherDemo.Beats.Single(b => b.Id == "automate_pad").Objectives.Select(o => o.Done(state)).ToArray();
}

private static ProgramRule UnloadRule(params RuleStep[] body) => new(RuleKind.Unload, body);

private static ProgramId Written(Vessel vessel, FacilityType type, params ProgramRule[] rules) =>
    ((CommandAccepted)vessel.Engine.Execute(new AddProgram(type, "Mine", rules))).Program!.Value;

/// <summary>The way the hints tell it: the copy ticks the first step, and the applied unload the second.</summary>
[Test]
public void TheLesson_TicksAsThePadsProgramIsWritten()
{
    var vessel = new Vessel();
    vessel.Commission(LessonPad);
    vessel.Tick();
    var empty = vessel.Engine.Snapshot.Executors.Single(e => e.Id == LessonPad).Program!.Value;
    Assert.That(LessonTicks(vessel), Is.EqualTo(new[] { false, false }));

    var copy = ((CommandAccepted)vessel.Engine.Execute(new CloneProgram(empty, LessonPad))).Program!.Value;
    Assert.That(LessonTicks(vessel), Is.EqualTo(new[] { true, false }));

    vessel.Engine.Execute(new ChangeProgram(copy, new[] { UnloadRule(new UnloadThis()) }));
    Assert.That(LessonTicks(vessel), Is.EqualTo(new[] { true, true }));
}

/// <summary>The hint's way is not the only right one. A program the pad does not run unloads nothing.</summary>
[Test]
public void TheLesson_TakesAnyProgramThatUnloadsThePad_AndNoneItDoesNotRun()
{
    var vessel = new Vessel();
    vessel.Commission(LessonPad);
    vessel.Tick();
    var inIf = Written(vessel, FacilityType.MissionDock,
        UnloadRule(new Branch(new StorageFillIs(Comparison.LessThan, 80), new RuleStep[] { new UnloadThis() }, null)));
    Assert.That(LessonTicks(vessel), Is.EqualTo(new[] { false, false }), "written, and not on the pad");

    vessel.Engine.Execute(new SetRoomProgram(LessonPad, inIf));
    Assert.That(LessonTicks(vessel), Is.EqualTo(new[] { true, true }), "inside an if");
}

[Test]
public void TheLesson_IsNotTickedByAnotherFacilitysProgram()
{
    var vessel = new Vessel(Vessel.ReadyHull);
    var other = new ExecutorId("dock_b");
    vessel.Commission(LessonPad);
    vessel.Commission(other);
    vessel.Tick();
    vessel.Engine.Execute(new SetRoomProgram(other, Written(vessel, FacilityType.MissionDock, UnloadRule(new UnloadThis()))));
    var factory = vessel.Engine.Snapshot.Executors.First(e => e is { Built: true, Type: FacilityType.Factory });
    vessel.Engine.Execute(new CloneProgram(factory.Program!.Value, factory.Id));

    Assert.That(LessonTicks(vessel), Is.EqualTo(new[] { false, false }));
}

/// <summary>A player who found Programs alone must not be asked to do again what is done.</summary>
[Test]
public void APadAlreadyAutomated_PassesTheLesson_OnAcknowledge()
{
    var vessel = new Vessel();
    vessel.Commission(LessonPad);
    vessel.Tick();
    vessel.Engine.Execute(new SetRoomProgram(LessonPad, Written(vessel, FacilityType.MissionDock, UnloadRule(new UnloadThis()))));
    var director = PublisherDemo.CreateDirector();
    director.Restore(new DirectorMemory(4));

    Assert.That(director.Current.Id, Is.EqualTo("automate_pad"));
    Assert.That(director.Observe(vessel.Engine.Snapshot), Is.False, "its briefing is still read");
    director.Acknowledge();
    director.Observe(vessel.Engine.Snapshot);
    Assert.That(director.Current.Id, Is.EqualTo("lawyer"));
}
```

and in `DemoPlaythroughTests`

```csharp
/// <summary>What the lesson is for: the second Rift trip's cargo goes home with nobody pressing UNLOAD.</summary>
[Test]
public void AfterTheLesson_TheCrewsCargoGoesToTheHold_ByItself()
{
    var engine = new Vessel(Vessel.Campaign).Engine;
    DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, PublisherDemo.CreateDirector());

    Assert.That(engine.Snapshot.Missions.Where(m => m.Site.Value == "shallow_rift").Select(m => m.Phase),
        Is.EqualTo(new[] { MissionPhase.Delivered, MissionPhase.Delivered }));
    Assert.That(engine.Snapshot.Storages.Single(s => s.Id.Value == "dock_a_hold").Items.Where(i => i.Id.Value == "matter_mix").Sum(i => i.Amount), Is.Zero);
}
```

- [ ] **Step 3: Move the pinned lists.**
  - `PublisherDemoTests`: the beat list is twelve with `"automate_pad"` after `"rift"`, a `BeatKind.Directive`, objective count 2; rename `TheDemo_HasItsElevenBeats_InOrder` to `TheDemo_HasItsTwelveBeats_InOrder`; kickers go to `DIRECTIVE 7`; `prepare`'s is `DIRECTIVE 7` and its body ends ` The pad unloads itself now.`
  - `DemoArtTests`: `Art("automate_pad")` is `demo/launch_pad.svg`.
  - `RehearsalTests`: a row `"Teach the pad to unload itself"`, 45,000 ms, `{ "automate_pad" }`, after `"Extraction mission"`; sum 555,000; Markdown total `9:15`. Any other row number a test pins after 3 moves by one.
  - `DemoCheckpointsTests`: stems `04-automate_pad`, `05-lawyer`, `06-evidence_bot`, `07-watch`, `08-lead`, `09-answer`, `10-prepare`, `11-reply`; the submit tick is remembered from `09-answer` on; the lawyer's flag from stem `06` on.

- [ ] **Step 4: Run the suite and see these fail.**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "TestCategory!=Slow"`
Expected: the new and moved tests FAIL (no `automate_pad` beat); the rest pass.

- [ ] **Step 5: Add the beat** to `PublisherDemo.Beats` after `rift`, as `Directive(4, "automate_pad", "Teach the pad to unload itself", ...)` with Decision 1's words, the two objectives with their hints, the two hints joined by a space as `Beat.Hint`, and `"demo/launch_pad.svg"`. Two private predicates read the pad's program from the snapshot: it is written (`IsWritten`), and it is written and `ProgramPath.Any(rules, step => step is UnloadThis)`. Renumber the later directives to 5, 6 and 7 and end `prepare`'s body with ` The pad unloads itself now.` Say in the class comment where the lesson stands and why it is there.

- [ ] **Step 6: Play it** in `DemoPlaythrough`: a case `"automate_pad"`, taken while the pad's program does not unload, that makes a `ProgramScreen` whose execute is `engine.Execute`, then `See(snapshot)`, `Pick(Pad)`, `Edit(e => e.AddRule(RuleKind.Unload))` if the draft has no rule, `Edit(e => e.Insert("rules[0].body", 0, new UnloadThis()))`, `Apply()`, then `Settle()`. An `Edit` or `Apply` that answers false throws `InvalidOperationException` naming the beat, the tick and `Refused?.Reason`, as `Press` does. `See` again after the first edit, so the screen knows the copy. Remove `prepare`'s `Unload` case, so the playthrough shows the program doing it, and correct the two comments that say the run unloads there.

- [ ] **Step 7: Add the rehearsal row** to `RehearsalTargets.D1` as number 4, renumber the rest to 5 through 9, and correct its comment (ten rows, 9:15, this spec).

- [ ] **Step 8: Record the checkpoints.** The tool deletes the old ones. Test output keeps stale copies, so clear those too.

```bash
dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints
rm -rf tests/Dimenship.ShellModel.Tests/bin/Debug/net8.0/checkpoints
```

Expected: twelve lines, `00-intro` to `11-reply`. `10-prepare.world.json` is still at tick 1163 and `11-reply.world.json` at 1623: the lesson takes no tick in the playthrough. If either moved, find out why before going on, because `ReplyLagTicks` is tuned on them.

- [ ] **Step 9: Run the suite.**

Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "TestCategory!=Slow"`
Expected: all pass.

- [ ] **Step 10: Correct the notes.** Root `CLAUDE.md`: "eleven `ok` lines" is twelve. `src/Dimenship.ShellModel/CLAUDE.md`: twelve beats, ten rows summing to 9:15, and a sentence on the lesson and that its playthrough goes through `ProgramScreen`. `dimenship/scripts/ui/demo/CLAUDE.md`: `prepare` is DIRECTIVE 7.

- [ ] **Step 11: Commit** as `feat: the first program a player writes is the pad that unloads itself`

---

### Task 3: The autopilot and the presenter's page

**Files:**
- Modify: `dimenship/scripts/rehearsal/PresenterHands.cs`, `dimenship/scripts/rehearsal/Autopilot.cs`, `dimenship/scripts/rehearsal/CLAUDE.md`
- Modify: `docs/publisher-demo-rehearsal-sheet.md`
- Modify: this plan's and the spec's `Status:`

**Interfaces:**
- Consumes: beat id `automate_pad` (Task 2)
- Produces: `public async Task Drag(Control from, Control to)` on `PresenterHands`

- [ ] **Step 1: Give the hands a drag.** `Drag` pushes real input like `Click`: hover and press at the centre of `from`, a motion of 20 px, a motion to the centre of `to`, one more motion there, a release, one frame apart. Every motion between press and release carries `ButtonMask = MouseButtonMask.Left` and a non-zero `Relative` where it moves, because Godot starts a drag on the accumulated `Relative` and not on the position. Move `Click`'s scroll-into-view loop into a private method both use.

- [ ] **Step 2: Teach the autopilot the lesson.** `MovesFor("automate_pad")`: `SelectPad()`; press `PROGRAM: EMPTY`; press `+ ADD UNLOAD RULE`; drag the `PaletteEntry` holding a label whose text is exactly `this` onto the visible label `EMPTY — DROP A BLOCK HERE`; press `APPLY`. The drag is a move of its own that answers which of the two controls was not on screen, so a failed step names itself. Look the entry up by type as `PickInBayPicker` does.

- [ ] **Step 3: Stop pressing UNLOAD in `prepare`.** Replace its `LandAndUnload()` with a wait for the craft: the pad's `LAUNCH` button goes (within `UiWaitMs`) and then comes back (within `WaitTimeoutMs`). Both halves are needed, because straight after CONFIRM LAUNCH the old button can still be there for a frame. Share the second half's loop with `WaitForLanding` by giving that method the button text to wait for; the failure text names it. `rift` keeps `LandAndUnload()`, and the comments that say both Rift trips end there are corrected.

- [ ] **Step 4: Build the shell.**

Run: `dotnet build dimenship/Dimenship.csproj`
Expected: 0 errors, no new warnings.

- [ ] **Step 5: Update the presenter's page.** A row 4, `Teach the pad to unload itself`, DIRECTIVE 4, 0:45: *Enter. Click Launch Pad 1, press PROGRAM: EMPTY, + ADD UNLOAD RULE, drag UNLOAD this into the rule, APPLY. The checklist says each step*; nothing to wait for. Later rows, directive numbers and the "(beat N)" references in *What to say* move by one. Directives count 1 to 7; the total is 9:15; twelve `ok` lines. `While Mara checks` no longer says to press UNLOAD TO HOLD: the cargo goes by itself, and F8 is for after the craft lands. Add a short talking point for the lesson, marked as a draft like the others.

- [ ] **Step 6: Run all non-Slow tests.**

Run: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"`
Expected: all pass.

- [ ] **Step 7: Ask the owner** whether to export and rehearse now. Only on a yes:

```bash
GODOT=/c/Tools/Godot/Godot_v4.7.1-stable_mono_win64_console.exe tools/export-demo.sh
build/windows/Dimenship.console.exe --headless -- --verify-checkpoints
tools/rehearse.sh build/rehearsal/first-program
```

Expected: twelve `ok` lines; `report.md` with no `INCOMPLETE` and a total under 10:00. Only this run shows that the drag, the hint in the tracker and the two-bot trip's own unloading work on the glass. Without it, the status says so.

- [ ] **Step 8: Set both `Status:` lines** to what was built and what was not rehearsed, note the drag in the rehearsal `CLAUDE.md`, and commit as `feat: the rehearsal writes the pad's program by hand`
