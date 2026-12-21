# Named Rules, Run in Order, With Stop — Implementation Plan

Status: Draft

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A program, a facility's or a bot's, is an ordered list of rules the player names; each cycle reads them top to bottom, actions take effect where reached, the first action that makes a decision wins, and `stop` ends the cycle.

**Architecture:** `RuleKind` goes; `ProgramRule` becomes `(Name, Body)` and a `StopHere` step joins the tree. The runner stops returning one step: it walks the program once against an `IProgramCycle` that applies each action and says whether it decided something, skipping actions for a decision already made. `RoomCall` and `SiteRun` each become a cycle. Task 1 changes the shape behind a transitional runner overload so behaviour is unchanged; Tasks 2 and 3 move rooms and bots onto the cycle and remove the overload.

**Tech Stack:** C# / .NET 8, NUnit 4.5.1, Godot 4.7.1 (C#), `System.Text.Json` with `JsonUnmappedMemberHandling.Disallow`.

**Spec:** `docs/superpowers/specs/2026-12-21-named-rules-design.md`

## Why

Rule kinds repeat what each action already says, and their fixed order (a bot's RETURN before its TARGET, a room's JOB before its LOAD) hides programs the player should be able to write: a bot that goes home when its pick finds nothing, a room held while its storage is full. Named rules read in the player's order, with `stop`, say both, for facilities and bots alike.

## Global Constraints

- No `float` or `double` in `Dimenship.Core`; enums that are saved are appended to, never inserted into (`RoomWait.HeldByStop`, `CallRefusal.Stopped` go last).
- Saves are **version 12**; version 11 and older refused by version before anything else is read (`WorldSave.Read`'s peek).
- A rule's name: 1 to `ProgramCheck.MostName` (24) characters after trimming, of letters, digits, spaces and `- ' . , ! ?`, unique in its program ignoring case. Printed in capitals as the rule's heading.
- JSON: a rule is `{ "name": "...", "body": [ ... ] }`; `stop` is `{ "stop": "here" }`; `"rule"` is an unknown field and refused.
- The first action that makes a decision wins; a later action for the same decision is passed over. An action that comes to nothing decides nothing and the reading goes on.
- Shipped programs keep their behaviour exactly: Basic, Full Load, Basic Reactor → CHOOSE A JOB, LOAD FOR IT; Nearest Rock → GO HOME, FIND; Empty → no rules.
- Words: wait `HELD BY STOP`; refusal `Nothing after a stop is read.`; a bot kept by a return `BOT {n} NEVER LEFT: RETURN TO CRAFT KEPT IT AT THE CRAFT`.
- Commits on master, conventional prefix + lowercase declarative sentence, prose body, ending with the session's attribution lines. No long runs (Slow, full sln unfiltered, `replay-diff`) without the owner's yes; the default suite command is `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"`.

## Review Focus

1. **The shipped programs play exactly as before.** Pinned by the re-recorded checkpoints (Task 1 and Task 4 change only version and program text) and the replay diff in Task 7.
2. **An old program is never half-read.** `"rule": "job"` in a file is refused at `rules[0].rule`; a version 11 save is refused for its version. Pinned in Task 1.
3. **An unconditional pick with a target held keeps it.** `target = rock / sort by distance high first` with no `if` does not re-pick on each arrival. Pinned in Task 3.
4. **A forecast changes nothing.** `RoomCall.Decide` with a tally, run through the cycle, leaves the world byte-identical. Pinned in Task 2.
5. **A name that differs only by case is taken.** Refused by the check and by `RenameRule`, and an accepted rename undoes. Pinned in Tasks 1 and 4.

---

### Task 1: A program is named rules, with stop

**Files:**
- Modify: `src/Dimenship.Core/Programs/FacilityProgram.cs`, `RuleRunner.cs`, `ProgramCheck.cs`, `ProgramPath.cs`, `RuleText.cs`
- Modify: `src/Dimenship.Core/Content/Json/ProgramJson.cs`, `src/Dimenship.Core/State/Save/WorldSave.cs`
- Modify: `src/Dimenship.Core/Simulation/RoomCall.cs`, `src/Dimenship.Core/Content/SiteRun.cs`, `src/Dimenship.Core/Presentation/RoomReport.cs` (callers, mechanically)
- Modify: `src/Dimenship.ShellModel/**` (only to compile: `ProgramBlock` drops `Kind`, `ProgramEditor` keeps behaviour with names; full editor work is Task 4)
- Modify: `dimenship/content/catalog/programs.json` (names, notes), `dimenship/scripts/ui/focus/programs/*.cs` (only to compile)
- Modify: every test file the earlier grep lists (`RuleKind`, `new ProgramRule(`, `"rule":`), `tests/Dimenship.Core.Tests/Content/ContentTree.cs`
- Create: `tests/Dimenship.Core.Tests/Programs/NamedRuleTests.cs`
- Re-record: `dimenship/demo/checkpoints/`

**Interfaces:**
- Produces:
  - `public enum Decision { Job, Load, Unload, Course }` — not saved; replaces `RuleKind` (removed).
  - `public sealed record ProgramRule(string Name, IReadOnlyList<RuleStep> Body)`.
  - `public sealed record StopHere : RuleStep;`
  - `IRuleReadings.StockCovers(ItemId, int)` returns `bool?`: null when there is no job to cover (reads false, adds nothing to unmet).
  - `public interface IProgramCycle : IRuleReadings { bool Do(RuleStep action); }` — `action` is never a `Branch` or `StopHere`; true when it made its decision.
  - `public sealed record RunEnd(bool Stopped, IReadOnlyList<StockCovers> Unmet)`; `RuleRunner.Run(FacilityProgram program, IProgramCycle cycle) : RunEnd`.
  - Transitional, removed in Task 3: `RuleRunner.First(FacilityProgram program, Func<RuleStep, bool> asks, IRuleReadings readings) : RuleOutcome` — the first action `asks` takes, reading every rule in order, passing over other actions, ending at a `stop`.
  - `ProgramCheck`: `MostName = 24`; `Decisions(ProgramFor)`, `Decisions(FacilityType)`; `HasPrograms(FacilityType)`; `DecisionOf(RuleStep) : Decision?` (null for `Branch` and `StopHere`; replaces `RuleOf`); `Fits(RuleCondition, ProgramFor)`; `NameFault(string name, IEnumerable<string> others) : string?`.
  - `ProgramPath.Name = "name"`; `ProgramPath.All(rules) : IEnumerable<(string Path, RuleStep Step)>`.
  - `RuleText.Verb(RuleStep action) : string` (`JOB`, `LOAD`, `UNLOAD`, `TARGET`, `RETURN`, `STOP`); a rule's heading line is `rule.Name.ToUpperInvariant()`.
  - `WorldSave.CurrentVersion = 12`.

- [ ] **Step 1: Write the failing tests** in `NamedRuleTests.cs`:
  - `Run_ReadsRulesInOrder_AndTheFirstActionOfADecisionWins`: a fake cycle recording `Do` calls; rules `A: job = component ×1`, `B: job = metals ×1`, `C: load what job needs` → `Do` called with component's job then the load, never metals'.
  - `AnActionThatComesToNothing_LetsTheReadingGoOn`: fake cycle returns false for the first `job =` → the second is done.
  - `Stop_EndsTheCycle_AndWhatWasDecidedStands`: `A: job = component; B: stop; C: load` → `RunEnd.Stopped` true, `Do` called once.
  - `AConditionReadsWhatAnActionAboveDid`: fake cycle whose `Do(job)` makes `HasNoJob` false; `B: if no job → job = metals` is not reached.
  - Check: `ARuleName_IsRequired_Short_Plain_AndItsOwn` (`""`, 25 chars, `"a/b"`, `"Find"` beside `"FIND"` → faults at `rules[i].name`); `AStepAfterAStop_IsRefused` (`rules[0].body[1]`, `Nothing after a stop is read.`); `ARuleAfterAnUnconditionalStop_IsRefused` (at `rules[1]`); `AJobInABotsProgram_IsRefused` (`There is no JOB line for a bot.`); `AJobQuestionAboveEveryJob_IsAllowed`.
  - JSON: `ARuleWrittenWithAKind_IsRefused_AtItsRule` (`"rule": "job"` → error at `rules[0].rule`); `NameAndStop_RoundTrip` (`{ "name": "Hold", "body": [ { "stop": "here" } ] }` reads and writes back identical).
  - Text: `ARulesHeading_IsItsNameInCapitals`, `Stop_PrintsAsSTOP`.

- [ ] **Step 2: Run to verify they fail**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~NamedRuleTests"`
  Expected: build fails (CS0246 `IProgramCycle`, `StopHere`; `ProgramRule` takes `RuleKind`).

- [ ] **Step 3: Implement the model, runner, check, path, text and JSON.**
  - `Run(program, cycle)`: walk rules in order, steps as today (branch → `then`/`else`, never left for its `else`); for an action, `DecisionOf` decided this cycle → pass over; else `cycle.Do(action)` and mark decided when true; `StopHere` → return `Stopped: true`; a `StockCovers` reading `false` is added to unmet, `null` is not.
  - `ProgramCheck.Decisions`: factory and reactor `Job, Load`; launch pad `Unload`; bot `Course`. An action whose decision the type lacks: `There is no {Verb} line for {Kind(type)}.` A condition that does not fit the type: `{Kind(type)} cannot ask this.` (capitalised). `Fits(condition, type)`: a bot's facts only in a bot's program; a pad `stock` and `storage fill` only; a room everything but a bot's facts. Unreachable: a step after `StopHere` in its list; every rule after one whose `Body` holds a `StopHere` directly.
  - `ProgramJson`: `RuleDto { Name, Body }`; `RuleStepDto.Stop` (`"here"`, else refused at `.stop`); `stop` joins the verb list and its messages; `Only(dto, at, "stop")`.
  - `WorldSave.CurrentVersion = 12`; its doc says why.
  - Callers onto `RuleRunner.First`: room JOB `s is SetJob or TakeOrderedWork`, LOAD `s is LoadJob`, pad `s is UnloadThis`, bot RETURN `s is ReturnToCraft`, TARGET `s is SetTarget`. `RoomCall.Readings.StockCovers` returns null without a job.

- [ ] **Step 4: Rename the shipped programs and translate the fixtures.**
  - `programs.json`: `"rule": "job"` → `"name": "Choose a job"`, `"load"` → `"Load for it"`, `"return"` → `"Go home"`, `"target"` → `"Find"`; notes rewritten for names, order and stop.
  - Tests: `SpecPrograms.Job/Load` build `new ProgramRule("Choose a job", …)` / `("Load for it", …)`; every `RuleKind.X` rule a name; `RuleRunner.Run(p, RuleKind.Job, r).Step` → `RuleRunner.First(p, s => s is SetJob or TakeOrderedWork, r).Step`; `ContentTree` programs named; `WorldSaveTests` expect `reads version 12 only.` and add `TestCase(11)`; `AnOlderSave_WithAFieldNoLongerKnown_IsRefusedForItsVersion` uses version 11.
  - ShellModel and Godot: compile only. `ProgramBlock(string Words, RuleStep Step)`; `ProgramEditor.AddRule(RuleKind)` → `AddRule(string name)`; `New` names CHOOSE A JOB / LOAD FOR IT, GO HOME / FIND, UNLOAD; `KindAt`/`Takes` judge by `Type` with `DecisionOf` and `Fits(condition, Type)`; `FacilityEditor.AddRules` keeps its buttons with names; the canvas heading shows `rule.Name`.

- [ ] **Step 5: Run the tests**
  Run: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"` and `dotnet build dimenship/Dimenship.csproj`
  Expected: all four suites pass; Godot builds with 0 warnings.

- [ ] **Step 6: Re-record the checkpoints**
  Run: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`
  Expected: exit 0; `git diff --stat dimenship/demo/checkpoints` shows only `saveVersion` and programs' `name` lines changed (`git diff -U0 | grep '^[-+] ' | grep -v 'saveVersion\|"name"\|"rule"'` is empty).

- [ ] **Step 7: Commit** — `feat: a program is a list of named rules, and stop ends its reading`

### Task 2: A room's program runs as one cycle

**Files:**
- Modify: `src/Dimenship.Core/Simulation/RoomCall.cs`, `SimulationEngine.Rooms.cs`, `WorldSnapshot.cs` (`RoomWait.HeldByStop` last), `src/Dimenship.Core/State/VesselState.cs`, `src/Dimenship.Core/Presentation/ExecutorCondition.cs`, `WaitText.cs`
- Modify: `tests/Dimenship.Core.Tests/Orders/RandomPlayer.cs`
- Create: `tests/Dimenship.Core.Tests/Simulation/RoomCycleTests.cs`

**Interfaces:**
- Consumes: Task 1's `IProgramCycle`, `RuleRunner.Run`, `RunEnd`.
- Produces: `CallRefusal.Stopped` (last); `RoomWait.HeldByStop` (last, words `HELD BY STOP`, idle in every switch, never `IsStuck`).

- [ ] **Step 1: Write the failing tests** in `RoomCycleTests.cs` (engine over `Shipped`, programs written with `AddProgram`/`SetRoomProgram` as `WrittenProgramTests` does):
  - `AStopBetweenJobAndLoad_HoldsTheRoom_WithNoWaitingJobAndNoNeed`: rules `Choose a job` (Basic's), `Full: if storage fill > 0% → stop`, `Load for it` → after `Advance(1)` the room's `Wait` is `HeldByStop`, `room.Waiting` null, no batch, and `Needs` asks nothing of its inputs; the same program with `> 100%` calls a batch.
  - `AStopBeforeAnyJob_HoldsTheRoomToo`.
  - `AJobOfNothing_FallsThroughToTheNextJobLine`: `job = component up to need` (nothing needed) then `job = component ×1` → calls 1 batch.
  - `ALoadAboveEveryJob_DecidesNothing_AndTheLoadBelowLoads`.
  - `JobNeedsMaterial_ReadsTheJobChosenAbove`.
  - `AForecast_ThroughTheCycle_ChangesNothing`: `WorldSave.Write` before and after taking `engine.Snapshot` of a room with a `stop` program are equal.
  - `HeldByStop_IsIdle_AndNotStuck`: the room's standing reads idle, `WaitText` `HELD BY STOP`, and another room short of what it makes still counts it as help.

- [ ] **Step 2: Run to verify they fail**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~RoomCycleTests"`
  Expected: build fails (`RoomWait.HeldByStop`), then once added, the stop tests fail (today's First ignores stop's hold).

- [ ] **Step 3: Implement** a room cycle in `RoomCall`: `Do(SetJob|TakeOrderedWork)` runs today's `Job` choice for that one step (null → false; else `readings.Job`); `Do(LoadJob)` → false without a job, else keeps it; `Readings.Holds(HasNoJob)` is also false once `Job` is set. After `Run`: no job → `Stopped` if stopped, else `Nothing`; a job, no load → `Stopped` if stopped, else today's `NoLoadRule`/`CannotCall` from `RunEnd.Unmet`; a `Stopped` decision has `Waiting` null and no unmet. `Unloads(pad)` runs a cycle whose `Do(UnloadThis)` is true. `SayWhy` and every switch over `CallRefusal`/`RoomWait` handle the new members. `RandomPlayer.JobOf/LoadOf` run its own cycle the same way, writing today's shapes with names.

- [ ] **Step 4: Run the tests**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow"`
  Expected: PASS.

- [ ] **Step 5: Commit** — `feat: a room reads its rules once a cycle, and a stop holds it`

### Task 3: A bot's program runs as one cycle

**Files:**
- Modify: `src/Dimenship.Core/Content/SiteRun.cs`, `src/Dimenship.Core/Programs/RuleRunner.cs` (remove `First`)
- Modify: `tests/Dimenship.Core.Tests/Content/SiteRunTests.cs`, `tests/Dimenship.Core.Tests/Programs/BotProgramTests.cs`, `FacilityProgramTests.cs` (from `First` to fake cycles)

**Interfaces:**
- Consumes: Task 1's runner; `FieldVessel.SpreadOut`.

- [ ] **Step 1: Write the failing tests** in `SiteRunTests.cs`:
  - `GiveUp_SendsHomeTheBotWhosePickFoundNothing_InTheSameCycle`: three bots, two rocks, program `Go home` (cargo → return), `Find` (`if no target → target = rock / where locks < 1 / sort by distance low first`), `Give up` (`if no target → return to craft / stop`) → bay 3 never leaves, its note `BOT 3 NEVER LEFT: RETURN TO CRAFT KEPT IT AT THE CRAFT`, and no `NoRockMatched` note for it.
  - `WithoutGiveUp_TheSameField_StillWaits` (bay 3 `NeverMatched`, as today).
  - `AnUnconditionalPick_KeepsItsTarget`: `Find` = `target = rock / sort by distance high first` with no `if` → every bot lands its first rock (landed load equals the run with `if no target`).
  - `AReturnAboveAPick_WinsTheCycle`: rules `Find` then `Go home` with the bot carrying cargo → it still goes home.

- [ ] **Step 2: Run to verify they fail**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~SiteRunTests"`
  Expected: GiveUp and AReturnAbove fail (RETURN read first, pick ends the reading).

- [ ] **Step 3: Implement** a bot cycle in `SiteRun.Read`: `Do(ReturnToCraft)` → go-home flag, target dropped, true; `Do(SetTarget)` → false while a target is held; else `Choose` → set and `_targeted` true, or note that a pick came to nothing and false. After `Run`: recall or go-home → today's home path, `Stay.ReturnRule`; no target → `Stay.NoMatch` only when a pick came to nothing and nothing was decided, else `Stay.NoTargetRule`. `KeptAtCraft` words as in Global Constraints. Remove `RuleRunner.First`; tests that used it run a fake cycle.

- [ ] **Step 4: Run the tests**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow"` and `dotnet test tests/Dimenship.ShellModel.Tests --filter "TestCategory!=Slow"`
  Expected: PASS.

- [ ] **Step 5: Commit** — `feat: a bot reads its rules once a cycle, so a pick that finds nothing can send it home`

### Task 4: The editor writes named rules and stop

**Files:**
- Modify: `src/Dimenship.ShellModel/Programs/ProgramBlocks.cs`, `ProgramEditor.cs`, `src/Dimenship.ShellModel/Demo/PublisherDemo.cs`, `DemoPlaythrough.cs`
- Modify: `tests/Dimenship.ShellModel.Tests/ProgramEditorTests.cs`, `ProgramBlocksTests.cs`, `PublisherDemoTests.cs`
- Re-record: `dimenship/demo/checkpoints/`

**Interfaces:**
- Produces: `ProgramEditor.AddRule()` (named `RULE n`, first free n, empty body, at the end); `ProgramEditor.RenameRule(int index, string name) : bool` (false, nothing changed, when `ProgramCheck.NameFault` says no); a `STOP` block (`new StopHere()`) in every palette.

- [ ] **Step 1: Write the failing tests:**
  - `AddRule_NamesItRuleN_TheFirstFree`: rules `RULE 1`, `RULE 3` → adds `RULE 2`.
  - `RenameRule_RefusesATakenNameInAnyCase_AndUndoes`: `RenameRule(1, "choose a job")` false; `RenameRule(1, "Hold")` true, `Undo()` restores.
  - `AnyBlockOfTheType_LandsInAnyRule`: `job =` dropped into `LOAD FOR IT` is accepted; `job =` into a bot's program is not offered.
  - `NothingLandsAfterAStop`: `CanInsert(body, indexAfterStop, …)` false; `CanMove` of a step to below a stop false.
  - `StopIsOffered_ToEveryType`.
  - `AddElseIf_StartsWithTheTypesFirstQuestion`.
  - `PublisherDemoTests`: the hints read `+ ADD RULE`.

- [ ] **Step 2: Run to verify they fail**
  Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~ProgramEditor|FullyQualifiedName~ProgramBlocks|FullyQualifiedName~PublisherDemo"`
  Expected: build fails (`AddRule()` / `RenameRule` / `StopHere` block).

- [ ] **Step 3: Implement.** `OwnProgramHint` "Press PROGRAM: EMPTY on the pad, then + ADD RULE."; `UnloadHint` "Drag the UNLOAD this block into the rule (+ ADD RULE makes one), then press APPLY."; `DemoPlaythrough` `AddRule()`. `Same` compares names too, so a rename enables APPLY.

- [ ] **Step 4: Run tests and re-record**
  Run: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"`; the Slow test `TheCampaign_TeachesSpreadOut_AfterMarasReply` by name; `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`
  Expected: PASS; checkpoints differ from Task 1's only in the pad's rule name (`RULE 1`).

- [ ] **Step 5: Commit** — `feat: the Programs screen adds, names and stops rules of any kind`

### Task 5: The canvas names its rules

**Files:**
- Modify: `dimenship/scripts/ui/focus/programs/FacilityEditor.cs`, `FacilityCanvas.cs`, `dimenship/scripts/ui/focus/programs/CLAUDE.md`

- [ ] **Step 1: Implement.** One `+ ADD RULE` button (`AddRule()`). The rule heading shows the name; pressing it swaps in a `LineEdit` holding the name, Enter or focus loss calls `RenameRule`, a refused name leaves the old one and shows `ProgramCheck.NameFault`'s words in the editor's reason line; Escape cancels. The `STOP` block draws as an action.

- [ ] **Step 2: Build**
  Run: `dotnet build dimenship/Dimenship.csproj`
  Expected: 0 warnings, 0 errors. The hand check (rename a rule, drop STOP, try a block below it) is the owner's.

- [ ] **Step 3: Commit** — `feat: the Programs canvas renames a rule in place and adds one with + ADD RULE`

### Task 6: The documents describe named rules

**Files:**
- Modify: `docs/Game Design v0.9.md` (§5.8), `docs/superpowers/specs/2026-12-18-facility-programs-design.md` (Decision 1 note), `2026-12-20-mining-bot-programs-design.md` (Decision 2 note), `2026-12-21-target-picker-design.md` (note at "a TARGET action that finds nothing stops reading"), `2026-12-21-named-rules-design.md` (Status: Built), this plan (Status: Built), `src/Dimenship.Core/CLAUDE.md`, `dimenship/content/CLAUDE.md`, `src/Dimenship.ShellModel/CLAUDE.md`, `CLAUDE.md` (version 12)

- [ ] **Step 1: Edit**, then check: `grep -rn "RuleKind\|JOB rule\|LOAD rule\|TARGET rule\|RETURN rule\|UNLOAD rule\|version 11" src tools tests dimenship CLAUDE.md --include=*.cs --include=*.md` finds only history.
- [ ] **Step 2: Commit** — `docs: the documents describe a program as named rules read in order`

### Task 7: The replay diff proves the shipped programs unchanged

- [ ] **Step 1: Ask the owner** for the long run (about five minutes).
- [ ] **Step 2: Run** `tools/replay-diff.sh --base-content --ignore-hash 6777b50 > .superpowers/sdd/2026-12-21-named-rules/replay-diff.txt 2>&1`
  Expected: exit 0, every report identical.
- [ ] **Step 3:** Ledger the result. No commit unless it finds a difference, which is a bug to fix test-first.
