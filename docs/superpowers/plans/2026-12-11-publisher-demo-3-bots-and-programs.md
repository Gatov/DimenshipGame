# Publisher Demo, Plan 3: Bots and Programs in the Mocks — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Draft

**Goal:** Both bots are assembled from locked loadout presets whose ASSEMBLE places the real
factory order. The evidence bot runs a pre-filled mission program in the Programs mock. A
stand-in resolver decides whether the archive trip scorched the sample or took it clean, and a
debrief names the rule that fired. The demo loops through a fix until the sample comes home, then
shows the evidence plate.

**Architecture:**
- **Core/Presentation.** `RecipeOrder` is a read projection: the order that makes one whole unit
  of an item from its recipe, and whether one is already under way. The Loadouts mock's ASSEMBLE
  and the play-through test both press it. No kernel behaviour changes.
- **ShellModel/Demo.** `MissionProgram` is a neutral record of a mission program.
  `ArchiveRetrieval` holds the preset program, the waypoint vocabulary and the resolver. The
  resolver is a stand-in (spec D5, D8): a tiny deterministic walk over an authored archive, which
  answers *Recovered*, *Scorched* or *Stalled* with a rule trace. The director gains shell-side
  inputs (the program, whether it is on screen), a `Next` jump per beat, and a debrief beat kind
  that resolves the latest archive trip with the program it launched with.
- **Godot.** The Loadouts mock gets recipe-bound presets (locked, cost read from the recipe,
  ASSEMBLE). The Programs mock gets a Mission domain, the Archive Retrieval preset, and a program
  list parked on `ShellContext` so edits survive a view change. The overlay gets a debrief view
  and opens Programs on the program beat.

**Tech Stack:**
- C# / .NET 8, NUnit 4.5.1.
- `Dimenship.Core`, `Dimenship.ShellModel` and the Godot project (`Godot.NET.Sdk/4.7.1`).

**Spec:** `docs/superpowers/specs/2026-12-11-publisher-demo-design.md`. This plan implements
Decisions 2, 8 and 11, and beats 2, 5, 6 and 7 of Decision 1 without the animations. The mission
animations and timelines are Plan 5; the presenter kit is Plan 4. Plan 1
(`2026-12-11-publisher-demo-1-expeditions.md`) holds the roadmap.

## Global Constraints

- **No kernel behaviour changes.** `RecipeOrder` is a projection in `Core/Presentation`; nothing in
  `Simulation/` or `State/` is edited. `tools/replay-diff.sh` (or the own-content variant) reports
  every script identical.
- **Core rules apply** to `RecipeOrder`: no Godot, no `float`/`double`, integers only.
- **The mocks stay mocks** (CLAUDE.md, spec D8). `ProgramModel` and `LoadoutModel` stay in the Godot
  assembly. Nothing executes a `ProgramDraft`. The resolver reads a `MissionProgram`, never a
  draft, and its doc comment says it is a stand-in that the real program runtime replaces.
- **Enums are appended, never inserted:** `ConditionKind`, `ActionKind`, `SlotKind` (Godot mock) and
  `BeatKind` (ShellModel) gain members at the end.
- **Missions stay pure functions of site and what was sent** (P6). The outcome is a pure function
  of the program the craft launched with. No random number anywhere.
- **The director observes only.** It changes the world through nothing; ASSEMBLE, LOAD and LAUNCH
  are the presenter's presses through `ShellActions.Execute`.
- **Shell rules:**
  - No hard-coded colour, size or spacing: `ShellPalette` / `ShellTheme` only.
  - Labels use the named styles. A trace line is a reading (`ShellTheme.Value`).
  - Commands go through `ShellActions.Execute`. Refusals are worded by `Labels.Refusal`.
  - Controls are built once and refreshed per snapshot. Visibility is assigned only when it
    changes.
- **D10:** the director, beat list and story texts run only from the DEMO entry. The recipe
  presets, ASSEMBLE, the Mission domain and the Archive Retrieval program are mock content, live
  in every campaign (spec D11).
- **Owner's text:** only the three story plates are `[PLACEHOLDER]`. Directive bodies, hints,
  trace lines and outcome headlines are authored copy, given verbatim below.
- **Vocabulary:** *loadout template*, *socket*, *fitting* (never *module* or *part*); *program*,
  *rule*, *block*.

## Review Focus

1. **The program is edited while the craft is away.** The debrief must judge the program the craft
   launched with, not the one on screen when it lands. Pinned in Task 4
   (`TheDebrief_JudgesTheProgramTheCraftLaunchedWith`).
2. **ASSEMBLE pressed twice.** The second press must not order a second bot. Pinned in Task 1
   (`UnderWay_IsTrue_FromTheMomentTheOrderIsAccepted_UntilItsPlanEnds`).
3. **A program the resolver was not authored for:** empty, rules out of order, mock blocks from
   other domains, rules that send the bot back and forth. The resolver must end, never throw, and
   say in one sentence why there is no sample. Pinned in Task 3.
4. **A second archive trip launched before the first is debriefed, or the fix added before the
   first launch.** The debrief takes the latest trip and retires the earlier ones, and a first-time
   success goes straight to the evidence plate. Pinned in Tasks 4 and 5.
5. **The presenter leaves Programs mid-edit to press LAUNCH.** The edit must still be there, and it
   must be what the craft flies with. Godot-only; checked in Task 7's driven check.

---

## File Structure

| File | Responsibility |
|---|---|
| `src/Dimenship.Core/Presentation/RecipeOrder.cs` (new) | The order that makes one unit of an item from its single recipe; whether one is under way |
| `src/Dimenship.ShellModel/Demo/MissionProgram.cs` (new) | Neutral mission-program records |
| `src/Dimenship.ShellModel/Demo/ArchiveRetrieval.cs` (new) | Waypoints, the preset program, the stand-in resolver, `MissionOutcome` |
| `src/Dimenship.ShellModel/Demo/Beat.cs`, `DemoDirector.cs` | `DemoState`, `Next`, `BeatKind.Debrief`, `DebriefSource`, the debrief record |
| `src/Dimenship.ShellModel/Demo/PublisherDemo.cs` | The eleven beats and `CreateDirector()` |
| `dimenship/scripts/ui/focus/loadouts/*` | Recipe-bound presets, locked editing, recipe cost, ASSEMBLE |
| `dimenship/scripts/ui/focus/programs/*` | Mission domain, `ProgramDraft.Key`, Archive Retrieval, `MissionDraftBridge`, parked list |
| `dimenship/scripts/ui/ShellContext.cs` | `Programs`, `PendingProgramKey`, `SelectedProgramKey` |
| `dimenship/scripts/ui/demo/*`, `ShellRoot.cs` | Debrief view, `DemoPorts`, opening Programs on the program beat |
| Tests: `tests/Dimenship.Core.Tests/Presentation/RecipeOrderTests.cs`, `tests/Dimenship.ShellModel.Tests/ArchiveRetrievalTests.cs`, `DemoDirectorTests.cs`, `PublisherDemoTests.cs` | |

---

### Task 1: `RecipeOrder`, the order behind ASSEMBLE

**Files:**
- Create: `src/Dimenship.Core/Presentation/RecipeOrder.cs`
- Test: `tests/Dimenship.Core.Tests/Presentation/RecipeOrderTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  public sealed record RecipeOrder(SchematicDefinition Recipe, OrderGoal Order)
  {
      public static RecipeOrder? For(ContentCatalog catalog, ItemId item);
      public static bool UnderWay(WorldSnapshot snapshot, ItemId item);
  }
  ```
  - `For`: the one schematic whose output is `item`. Null when none or more than one makes it, because an
    ASSEMBLE that silently picked one of two recipes would show one cost and spend another.
    `Order = new OrderGoal(recipe.Output)`: one run's output, no destination (the main hold).
  - `UnderWay`: true while any `snapshot.Plans` entry is `PlanState.Active` with `Goal.Item == item`.

- [ ] **Step 1: Write the failing tests** (on `Shipped` / `Vessel`):
  - `For_TheExtractionBot_IsItsOneRecipe_OrderingOneWholeBotIntoTheHold`: recipe id
    `assemble_extraction_bot`, inputs exactly `[basic_metals 2000]`, `Order.Goal == (extraction_bot, 1000)`,
    `Order.Destination` null.
  - `For_TheEvidenceBot_CostsThreeThousandBasicMetals`: inputs exactly `[basic_metals 3000]`.
  - `For_AnItemNothingMakes_IsNull` (`matter_mix`), and `For_AnItemTwoRecipesMake_IsNull`, using
    `WorldBuilder` with two schematics sharing an output.
  - `UnderWay_IsTrue_FromTheMomentTheOrderIsAccepted_UntilItsPlanEnds`: false before; `Execute(order)`
    accepted; true on the snapshot it returns; advance until the hold holds one `extraction_bot`;
    false once the plan is `Complete`.
- [ ] **Step 2: Run:** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~RecipeOrder"`.
  Expected: build errors.
- [ ] **Step 3: Implement.** The doc comment explains why: the Loadouts mock's ASSEMBLE and the
  demo test both press it, as `ConstructionOrder` serves BUILD. It also says why a planner order
  (`OrderGoal`) and not a raw production task: the planner routes the inputs.
- [ ] **Step 4: Run** the Core suite. Expected: all pass.
- [ ] **Step 5: Commit:** `feat: an item with one recipe has an order that makes one of it`

---

### Task 2: The Loadouts mock assembles the bots

**Files:**
- Modify: `dimenship/scripts/ui/focus/loadouts/LoadoutModel.cs`, `LoadoutLibrary.cs`,
  `LoadoutRollup.cs`, `LoadoutsFocus.cs` (and whichever of `FittingBox`, `FittingPicker`,
  `FrameChooser`, `TemplateList` must honour the lock)

**Interfaces:**
- Consumes: Task 1's `RecipeOrder`.
- Produces: `LoadoutDraft.Recipe` (`string?`, an item id; cloned by `Clone`). A template with a
  recipe is *recipe-bound*.

- [ ] **Step 1: Implement.**
  - **Presets.** `LoadoutLibrary.Create()` lists two recipe-bound templates first:
    - "Extraction Bot" on the Hauler frame, `Recipe = "extraction_bot"`.
    - "Evidence Bot" on the Surveyor frame, `Recipe = "evidence_bot"`.
    - Every socket is filled, with fittings chosen so the roll-up's `Verdict` is `Complete`. The
      choice is recorded in `LoadoutLibrary`'s doc comment.
    - Descriptions: "Mines the Shallow Rift. Built by the factory from its recipe." and "Recovers
      samples from the Native Strata Archive. Built by the factory from its recipe."
  - **Cost.** `LoadoutRollup.Of` uses `RecipeOrder.For(ShellContent.Catalog, item).Recipe.Inputs` as
    the cost of a recipe-bound draft (as `ItemCost(item, quantity)`), in place of the frame and
    fitting costs. Stats still come from the frame and fittings. This is what makes D11's "the cost
    you see is what the factory consumes" true by construction rather than by hand-summed numbers
    that drift when a recipe is rebalanced. A recipe-bound draft whose recipe resolves to null shows
    no cost, and its ASSEMBLE is hidden.
  - **Lock.** A recipe-bound template cannot change frame, fittings, name or be deleted. The
    picker and chooser do not open for it, and a caption reads `FACTORY RECIPE · LOCKED`. Undo has
    nothing to record for it.
  - **ASSEMBLE.** It is built once in the strip for a recipe-bound template, as a `ConfirmGate`
    (`ASSEMBLE`, then `CONFIRM ASSEMBLE`); any other selection disarms it. The second press calls
    `ShellActions.Execute(order.Order)` through the context the view now takes in `OnMount`. A
    refusal shows `Labels.Refusal` under the button. While `RecipeOrder.UnderWay` is true the button
    is replaced by the reading `ASSEMBLING`.
- [ ] **Step 2: Build:** `dotnet build dimenship/Dimenship.csproj`. Expected: 0 warnings, 0 errors.
- [ ] **Step 3: Driven check** (the real game, by the controller or the owner): NEW CAMPAIGN →
  Robotics → Evidence Bot.
  1. The cost reads 3.000 Basic Metals.
  2. Sockets and frame do not open.
  3. ASSEMBLE → CONFIRM ASSEMBLE shows ASSEMBLING.
  4. After running, one evidence bot is in the main hold and ASSEMBLE is back.
- [ ] **Step 4: Commit:** `feat: a bot's loadout preset assembles it through the factory at its recipe's cost`

---

### Task 3: The mission program and the stand-in resolver

**Files:**
- Create: `src/Dimenship.ShellModel/Demo/MissionProgram.cs`, `src/Dimenship.ShellModel/Demo/ArchiveRetrieval.cs`
- Test: `tests/Dimenship.ShellModel.Tests/ArchiveRetrievalTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  public enum MissionConditionKind { AtWaypoint, PatrolInRange, HoldingSample, Other }
  public enum MissionActionKind { MoveTo, WaitForPatrol, TakeSample, ReturnToCraft, Other }
  public sealed record MissionCondition(MissionConditionKind Kind, string? Waypoint = null);
  public abstract record MissionStatement;
  public sealed record MissionAction(MissionActionKind Kind, string? Waypoint = null) : MissionStatement;
  public sealed record MissionArm(MissionCondition When, IReadOnlyList<MissionStatement> Then);
  public sealed record MissionBranch(IReadOnlyList<MissionArm> Arms, IReadOnlyList<MissionStatement>? Otherwise) : MissionStatement;
  public sealed record MissionRule(MissionCondition? When, IReadOnlyList<MissionStatement> Then);
  public sealed record MissionProgram(IReadOnlyList<MissionRule> Rules);

  public enum OutcomeKind { Recovered, Scorched, Stalled }
  public sealed record MissionOutcome(OutcomeKind Kind, string Headline, IReadOnlyList<string> Trace);

  public static class ArchiveRetrieval
  {
      public const string Key = "archive_retrieval";       // the program's key in the mock
      public const string Landing = "landing", Archive = "archive", Shelf = "record_shelf";
      public static IReadOnlyList<(string Id, string Label)> Waypoints { get; }   // in that order
      public static MissionProgram Preset { get; }
      public static MissionOutcome Resolve(MissionProgram program);
  }
  ```
  `Waypoints` labels: `Landing Zone`, `Archive Hall`, `Record Shelf`.

**The preset** (four rules):
1. `WHEN at Landing Zone` → `MOVE TO Archive Hall`
2. `WHEN at Archive Hall` → `MOVE TO Record Shelf`
3. `WHEN at Record Shelf` → `TAKE SAMPLE`
4. `WHEN holding a sample` → `RETURN TO CRAFT`

**The resolver's walk.** This is the algorithm, since nothing else determines it.
- **State:** `at = Landing`, `waited = false`, `sample = false`.
- **Conditions:**
  - `AtWaypoint(w)` holds when `at == w`.
  - `PatrolInRange` holds when `at == Shelf && !waited`; the patrol guards only the shelf.
  - `HoldingSample` holds when `sample`.
  - `Other` never holds, and a null `When` always holds.
- **Firing:** repeatedly fire the first rule, in program order, whose condition holds and which has
  not yet fired at the current `at`. Each rule fires at most once per waypoint, which is what makes
  every program end. For each firing, append the line `Rule {n} · {condition} → {actions}`.
- **Then, in order:**
  - `MoveTo(w)` sets `at = w`.
  - `WaitForPatrol` sets `waited = true`.
  - `TakeSample` does nothing away from the shelf, and nothing while already holding a sample. At
    the shelf with `!waited` the walk ends **Scorched**; otherwise it sets `sample = true`.
  - `ReturnToCraft` ends **Recovered** if `sample`, else **Stalled**.
  - A `MissionBranch` runs the first arm whose condition holds, else `Otherwise`.
  - `Other` does nothing.
- **When no rule can fire:** the walk ends **Stalled**.

**Copy, verbatim:**
- Condition words:
  - `at {waypoint label}`
  - `patrol in range`
  - `holding a sample`
  - `always` (a null `When`)
  - `(not a field condition)` (`Other`)
- Action words:
  - `move to {label}`
  - `wait until the patrol is out of range`
  - `take a sample`
  - `return to the craft`
  - `(does nothing in the field)`
- Several actions are joined with `, `. A waypoint id the vocabulary lacks is shown as `[{id}]`.
- Final trace line:
  - **Scorched:** `Rule {n} fired with the patrol in range. Nothing in the program checks for the patrol.`
  - **Recovered:** `Sample taken clean and carried home.`
  - **Stalled, home without a sample:** `Rule {n} sent the bot home without a sample.`
  - **Stalled, never at the shelf:** `The bot never reached the record shelf.`
  - **Stalled, at the shelf with no sample:** `The bot reached the record shelf and no rule took a sample.`
  - **Stalled, holding a sample:** `The bot held the sample and no rule brought it home.`
- Headlines:
  - Recovered: `Sample recovered`
  - Scorched: `Alarm: the sample was scorched`
  - Stalled: `No sample`

- [ ] **Step 1: Write the failing tests.**
  - `ThePreset_IsScorched_AtRuleThree`: the trace is the three rule lines, then the Scorched line naming rule 3.
  - `ThePreset_WithAWaitBeforeTheSample_IsRecovered`: rule 3's Then is `[WaitForPatrol, TakeSample]`;
    its line reads `Rule 3 · at Record Shelf → wait until the patrol is out of range, take a sample`.
  - `APatrolRule_BeforeTheSample_Recovers_AndAfterIt_Scorches`: a rule `WHEN patrol in range →
    WAIT` inserted at index 2 recovers; appended last, the walk scorches.
  - `WithoutTheReturnRule_TheBotHoldsTheSampleAndStalls`, `WithoutTheFirstRule_TheBotNeverReachesTheShelf`,
    `AnEmptyProgram_Stalls`.
  - `RulesThatSendTheBotBackAndForth_End`: rules A→B, B→A stall, and do not loop.
  - `BlocksFromOtherDomains_DoNothing_AndNeverThrow`: `Other` conditions and actions in every
    position.
  - `ABranch_RunsItsFirstMatchingArm`: rule 3's Then is a branch `IF patrol in range → WAIT, TAKE
    SAMPLE · ELSE → TAKE SAMPLE`, which recovers.
  - `Resolve_IsAPureFunction`: the same program twice gives equal outcomes, compared by value
    (headline and trace sequence).
- [ ] **Step 2: Run:** `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~ArchiveRetrieval"`.
  Expected: build errors.
- [ ] **Step 3: Implement.** `ArchiveRetrieval`'s doc comment says three things:
  - it is the outcome resolver spec D5 throws away;
  - the real program runtime replaces it;
  - it reads a `MissionProgram` and never a mock draft, so the mock cannot become the runtime.
  `MissionOutcome` equality must compare the trace by sequence. Override `Equals`, or expose the
  trace as an immutable array and compare with `SequenceEqual` in the test.
- [ ] **Step 4: Run** the ShellModel suite. Expected: all pass.
- [ ] **Step 5: Commit:** `feat: a stand-in resolver walks the archive program and names the rule that tripped the alarm`

---

### Task 4: The director takes the program, jumps, and debriefs

**Files:**
- Modify: `src/Dimenship.ShellModel/Demo/Beat.cs`, `src/Dimenship.ShellModel/Demo/DemoDirector.cs`
- Modify: `src/Dimenship.ShellModel/Demo/PublisherDemo.cs` (only so it compiles: objectives read `d.Snapshot`)
- Test: `tests/Dimenship.ShellModel.Tests/DemoDirectorTests.cs`

**Interfaces:**
- Consumes: Task 3's `MissionProgram`, `MissionOutcome`, `OutcomeKind`.
- Produces:
  ```csharp
  public sealed record DemoState(
      WorldSnapshot Snapshot, MissionProgram Program, bool ProgramOpen,
      IReadOnlySet<MissionId> Debriefed, DebriefRecord? LastDebrief);
  public sealed record Objective(string Text, Func<DemoState, bool> Done);
  public enum BeatKind { Plate, Directive, Debrief }                // Debrief appended
  public sealed record Beat(..., string? ArtNote,
      Func<DemoState, string?>? Next = null,                       // next beat id; null = the following beat
      string? OpensProgram = null);                                // program key to open on acknowledge
  public sealed record DebriefSource(StratumId Site, Func<MissionProgram, MissionOutcome> Resolve);
  public sealed record DebriefRecord(MissionId Mission, MissionOutcome Outcome, int Attempt, int Failures);
  // DemoDirector:
  public DemoDirector(IReadOnlyList<Beat> beats, DebriefSource? debrief = null);
  public bool Observe(WorldSnapshot snapshot, MissionProgram program, bool programOpen);
  public DebriefRecord? LastDebrief { get; }
  public bool DebriefHintAvailable { get; }                        // LastDebrief.Failures >= 2 and not Recovered
  ```

- **Launch capture.** On every `Observe`, each mission at `debrief.Site` not seen before is
  recorded with the `program` passed in that call: the program it launched with.
- **Entering a Debrief beat.** On entering one (from `MoveOn`, including by `Next`), the director
  takes the latest captured mission that is `Delivered` and not yet debriefed (the highest
  `MissionId.Value`, since ids are issued in launch order). It resolves that mission's captured program and records a `DebriefRecord`:
  - `Attempt` counts debriefs from 1, and `Failures` counts non-Recovered outcomes so far.
  - Every captured mission up to and including it is added to `Debriefed`.
  - With none delivered, `LastDebrief` stays as it was.
- **`MoveOn`** uses `Current.Next?.Invoke(state)` when it returns an id; an unknown id throws
  `InvalidOperationException` naming it.
- **`OpensProgram`** is data for the overlay; the director does nothing with it.

- [ ] **Step 1: Write the failing tests.**
  - The existing director tests are updated to the new `Observe` signature (`ArchiveRetrieval.Preset`, false).
  - `Next_JumpsToTheNamedBeat`, and `Next_ReturningNull_TakesTheFollowingBeat`.
  - `Next_NamingNoBeat_Throws`.
  - `TheDebrief_JudgesTheProgramTheCraftLaunchedWith`: launch with the preset, observe, then pass a fixed
    program until it is delivered. The debrief is Scorched.
  - `ADebrief_TakesTheLatestDeliveredTrip_AndRetiresTheEarlierOnes`: two trips delivered before the
    debrief. The latest is judged, and both are in `Debriefed`.
  - `TheFixHint_IsOfferedFromTheSecondFailure`: `DebriefHintAvailable` is false after one Scorched,
    true after a second failure, and false after a Recovered.
  - `AnObjective_SeesTheProgramAndWhetherItIsOpen`: an objective on `d.ProgramOpen` ticks only when
    `Observe` passes true.
  Missions are driven on a `WorldBuilder` world or `Vessel` with real `LaunchExpedition`; no fake snapshots.
- [ ] **Step 2: Run** the ShellModel suite. Expected: build errors.
- [ ] **Step 3: Implement.** Keep the latch and the Briefing → Tracking → Finished stages as they
  are. The doc comment adds that the director still changes nothing. It reads the program it is
  handed, and the resolver it is given is the demo's stand-in.
- [ ] **Step 4: Run** the ShellModel suite. Expected: all pass.
- [ ] **Step 5: Commit:** `feat: the director judges an archive trip by the program it launched with`

---

### Task 5: The demo's eleven beats

**Files:**
- Modify: `src/Dimenship.ShellModel/Demo/PublisherDemo.cs`
- Test: `tests/Dimenship.ShellModel.Tests/PublisherDemoTests.cs`

**Interfaces:**
- Consumes: Tasks 1, 3 and 4.
- Produces: `PublisherDemo.Beats` (eleven) and `public static DemoDirector CreateDirector()`, which
  is `new DemoDirector(Beats, new DebriefSource(native_archive, ArchiveRetrieval.Resolve))`.

Beat changes, by id. Beats not listed keep their Plan 2 text. "Undebriefed" means a mission at
`native_archive` whose id is not in `d.Debriefed`.

- **`extraction_bot`.** The objective is "An extraction bot is assembled", with the same test as
  before. Hint: `Open Robotics, select Extraction Bot and press ASSEMBLE.`
- **`evidence_bot`.** The objective is "An evidence bot is assembled". Hint:
  `Open Robotics, select Evidence Bot and press ASSEMBLE.`
- **`program`.**
  - Body: `The evidence bot runs Archive Retrieval: walk to the archive, find the record shelf, take a sample, come home.`
    and `Read it through before the bot goes.`
  - Objective: "Archive Retrieval is open in Programs" (`d.ProgramOpen`).
  - `OpensProgram = ArchiveRetrieval.Key`.
  - Hint: `Programs, then Archive Retrieval in the list.`
- **`archive`.** Objectives:
  - "The evidence bot is on Launch Pad 1"
  - "Launched to the Native Strata Archive": an undebriefed mission exists
  - "The craft is home": an undebriefed mission is `Delivered`
- **`debrief`** (new, Kind `Debrief`, after `archive`).
  - Title `Debrief`, no body, no objectives.
  - Hint: `In rule 3, add MISSION · WAIT UNTIL CLEAR before TAKE SAMPLE.`
  - `Next = d => d.LastDebrief?.Outcome.Kind == OutcomeKind.Recovered ? "evidence" : "fix"`.
- **`fix`** (new Directive, after `debrief`).
  - Title `Fix the program`.
  - Body: `The debrief names the rule that fired. Change the program so the bot accounts for it, then send the bot again.`
  - Objectives: "Relaunched to the archive" and "The craft is home", both as in `archive`.
  - Hint: `Programs, Archive Retrieval. Then LAUNCH on Launch Pad 1 with the Native Strata Archive selected.`
  - `Next = _ => "debrief"`.
- **`evidence`** stays last. The `[PLAN 3]` stub is gone.

- [ ] **Step 1: Update the tests.**
  - `TheDemo_HasTheSpecsElevenBeats_InOrder`: intro, build_pad, extraction_bot, rift, lawyer,
    evidence_bot, program, archive, debrief, fix, evidence.
  - `TheDemo_PlaysThroughOnTheShippedVessel` follows the presenter's path. Bots come from
    `RecipeOrder.For(...).Order`, then `PadCargo.Load`. `Observe` passes `programOpen: true` once the
    program beat is reached.
    - The first archive trip flies the preset and is debriefed Scorched.
    - On `fix`, the test switches to the fixed program and relaunches without an unload. That trip
      is debriefed Recovered, and the director finishes.
    - Assert the debrief sequence `[Scorched, Recovered]` and Finished within `Units.TicksPerHour * 2`.
  - `AFixBeforeTheFirstLaunch_GoesStraightToTheEvidence`: launch with the fixed program; `fix` is
    never current.
  - `EveryStoryString_IsMarkedAPlaceholder_UntilTheOwnerWritesIt` stays (plates only).
- [ ] **Step 2: Run:** `dotnet test tests/Dimenship.ShellModel.Tests`. Expected: the new tests fail.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the ShellModel suite. Expected: all pass. The test logs the tick of each
  beat change to `TestContext.Out`, for Plan 5's pacing.
- [ ] **Step 5: Commit:** `feat: the demo fails the archive once, debriefs it, and plays through the fix`

---

### Task 6: The Programs mock's mission domain and Archive Retrieval

**Files:**
- Modify: `dimenship/scripts/ui/focus/programs/ProgramModel.cs`, `ProgramVocabulary.cs`,
  `ProgramLibrary.cs`, `ProgramsFocus.cs`, and `BlockView` / `SlotControl` if a block with no slots
  needs it
- Create: `dimenship/scripts/ui/focus/programs/MissionDraftBridge.cs`
- Modify: `dimenship/scripts/ui/ShellContext.cs`

**Interfaces:**
- Consumes: Task 3's records and `ArchiveRetrieval` constants.
- Produces:
  - `ProgramDraft.Key` (`string?`, cloned).
  - `ShellContext.Programs` (`List<ProgramDraft>?`, created on first use by `ProgramLibrary.Create()`).
  - `ShellContext.PendingProgramKey` (`string?`, consumed by `ProgramsFocus.OnMount`).
  - `ShellContext.SelectedProgramKey` (`string?`, written by `ProgramsFocus` on every selection).
  - `public static class MissionDraftBridge { ProgramDraft ToDraft(MissionProgram, ...); MissionProgram ToMission(ProgramDraft); }`.

- [ ] **Step 1: Implement.**
  - **Enums, appended.**
    - `ConditionKind`: `AtWaypoint`, `PatrolInRange`, `HoldingSample`.
    - `ActionKind`: `MoveTo`, `WaitForPatrol`, `TakeSample`, `ReturnToCraft`.
    - `SlotKind`: `Waypoint`.
  - **Vocabulary.**
    - `DomainMission = "Mission"` sits in `Domains` after Vessel.
    - Each new block has keyword `MISSION`. Summaries:
      - `Mission : At Waypoint`
      - `Mission : Patrol In Range`
      - `Mission : Holding Sample`
      - `Mission : Move To`
      - `Mission : Wait Until Clear`
      - `Mission : Take Sample`
      - `Mission : Return To Craft`
    - `Waypoint` options come from `ArchiveRetrieval.Waypoints`. The three slotless blocks render
      their words (`patrol in range`, `holding a sample`, `wait until the patrol is out of range`,
      `take a sample`, `return to the craft`) as the block's text.
  - **Archive Retrieval.**
    - `ProgramLibrary.Create()` lists it first. It is built by
      `MissionDraftBridge.ToDraft(ArchiveRetrieval.Preset)`.
    - Name `Archive Retrieval`, Key `ArchiveRetrieval.Key`.
    - Description `The evidence bot's plan for the Native Strata Archive.`
    - Scope `Evidence Bot`, Tier `Basic`, Reliability `Untested`, Version `v1.0`.
  - **Bridge.** `ToMission` maps each mock kind to its mission kind, and every non-mission kind to
    `Other`. It maps branches arm by arm.
  - **Parked list.** `ProgramsFocus` uses `context.Programs ??= ProgramLibrary.Create()` instead of
    its own field, so an edit survives a view change. On mount it selects the program whose `Key`
    equals `PendingProgramKey`, then clears it. Undo stays per view, as now.
- [ ] **Step 2: Build:** `dotnet build dimenship/Dimenship.csproj`. Expected: 0 warnings, 0 errors.
- [ ] **Step 3: Driven check.**
  1. Programs lists Archive Retrieval first, with its four rules.
  2. The Mission domain filter shows seven blocks.
  3. WAIT UNTIL CLEAR can be dropped into rule 3 before TAKE SAMPLE.
  4. Switching to Base Graph and back keeps the edit.
- [ ] **Step 4: Commit:** `feat: the programs mock speaks a bot's mission and keeps its edits across views`

---

### Task 7: The debrief on screen, and the overlay wired to Programs

**Files:**
- Create: `dimenship/scripts/ui/demo/DemoPorts.cs`
- Modify: `dimenship/scripts/ui/demo/DemoOverlay.cs`, `BriefingPanel.cs`, `dimenship/scripts/ui/ShellRoot.cs`

**Interfaces:**
- Consumes: Tasks 4–6.
- Produces:
  ```csharp
  public sealed record DemoPorts(
      Func<MissionProgram> Program,        // Archive Retrieval from ShellContext.Programs via ToMission; the preset if absent
      Func<bool> ProgramOpen,              // active focus is DoctrineId and SelectedProgramKey == ArchiveRetrieval.Key
      Action<string> OpenProgram);         // sets PendingProgramKey, then FocusRequested(DoctrineId)
  public DemoOverlay(ShellActions actions, DemoDirector director, Control frame, DemoPorts ports);
  ```

- [ ] **Step 1: Implement.**
  - **Shell.** `ShellRoot` builds the ports and passes `PublisherDemo.CreateDirector()`. `Deliver`
    calls `Observe(snapshot, ports.Program(), ports.ProgramOpen())`.
  - **Acknowledge.** Acknowledging a beat with `OpensProgram` calls `ports.OpenProgram(key)`.
  - **Debrief view.** It reuses `BriefingPanel` through
    `BindDebrief(Beat beat, DebriefRecord? record)`, which lays out:
    - Kicker: `DEBRIEF · ATTEMPT {n}`.
    - Title: the outcome's `Headline`.
    - Body: one `ShellTheme.Value` label per trace line, the last in `Prose`.
    - HINT: shown only while `DebriefHintAvailable`.
    - With no record, the title is `Debrief` and there is no body.
  - **Input.** The debrief holds input like any panel (scrim, `Suspended`, Space pauses, Enter
    acknowledges).
- [ ] **Step 2: Build and test:** `dotnet build dimenship/Dimenship.csproj` and `dotnet test DimenshipGame.sln`.
  Expected: 0 errors, all suites pass.
- [ ] **Step 3: Driven check** (DEMO, played through):
  1. Beats 2 and 5 assemble from Robotics.
  2. Acknowledging *Program it* opens Programs on Archive Retrieval and ticks its objective.
  3. The first archive trip debriefs `Alarm: the sample was scorched`, naming rule 3.
  4. The fix is added and the program view left before LAUNCH. The second trip debriefs
     `Sample recovered`, and the evidence plate follows.
  5. A second failure shows HINT on the debrief.
  6. PLAY afterwards has no overlay.
- [ ] **Step 4: Commit:** `feat: the demo debriefs the archive trip and opens the program it runs`

---

### Task 8: Docs and final checks

**Files:**
- Modify: `CLAUDE.md`, `docs/superpowers/specs/2026-12-11-publisher-demo-design.md`, this plan

- [ ] **Step 1: Update CLAUDE.md.**
  - **Presentation row:** `RecipeOrder`.
  - **ShellModel paragraph:**
    - the resolver, a stand-in that reads `MissionProgram` and never a draft;
    - `DemoState`, `Next`, the debrief and its launch-time capture;
    - the eleven beats.
  - **Loadouts mock bullet:**
    - recipe-bound presets are locked, and their cost is the recipe's;
    - ASSEMBLE is the mock's one command, an `OrderGoal`;
    - "nothing builds them" no longer holds for the two presets.
  - **Programs mock bullet:** the Mission domain, Archive Retrieval, and the list parked on
    `ShellContext` (session-lifetime, not saved).
- [ ] **Step 2: Update the spec.**
  - Mark D8 and D11 built.
  - Under "Left to the builder", record the exact mission vocabulary (the seven blocks) and the
    resolver's walk in one paragraph.
- [ ] **Step 3: Set this plan's `Status: Built`.**
- [ ] **Step 4: Run the checks.**
  - `dotnet test DimenshipGame.sln`: all pass.
  - `dotnet build dimenship/Dimenship.csproj`: 0 warnings.
  - The replay diff against master: all identical. A catalog-only difference would be explained,
    but none is expected.
- [ ] **Step 5: Commit:** `docs: the record says how a bot is assembled, programmed and debriefed`
