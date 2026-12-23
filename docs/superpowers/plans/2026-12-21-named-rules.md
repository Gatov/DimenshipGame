# Named Rules, Run in Order, With Exit — Implementation Plan

Status: Built

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A program, a facility's or a bot's, is an ordered list of rules the player names; each cycle runs them top to bottom like statements, a later line that sets the same thing overwrites the earlier one, a held target is kept, and `exit` ends the run.

**Architecture:** `RuleKind` goes; `ProgramRule` becomes `(Name, Body)` and an `ExitProgram` step joins the tree. The runner stops returning one step: it walks the program once against an `IProgramCycle` that applies each action as it is reached. `RoomCall` and `SiteRun` each become a cycle. Task 1 changes the shape behind a transitional runner overload so behaviour is unchanged; Tasks 2 and 3 move rooms and bots onto the cycle and remove the overload.

**Tech Stack:** C# / .NET 8, NUnit 4.5.1, Godot 4.7.1 (C#), `System.Text.Json` with `JsonUnmappedMemberHandling.Disallow`.

**Spec:** `docs/superpowers/specs/2026-12-21-named-rules-design.md`

## Why

Rule kinds repeat what each action already says, and their fixed order (a bot's RETURN before its TARGET, a room's JOB before its LOAD) hides programs the player should be able to write: a bot that goes home when its pick finds nothing, a room held while its storage is full. Named rules run in the player's order, with `exit`, say both, for facilities and bots alike.

## Global Constraints

- No `float` or `double` in `Dimenship.Core`; saved enums are appended to, never inserted into.
- Saves are **version 12**; version 11 and older refused by version before anything else is read (`WorldSave.Read`'s peek).
- A rule's name: 1 to `ProgramCheck.MostName` (24) characters after trimming, of letters, digits, spaces and `- ' . , ! ?`, unique in its program ignoring case. Printed in capitals as the rule's heading.
- JSON: a rule is `{ "name": "...", "body": [ ... ] }`; `exit` is `{ "exit": "here" }`; `"rule"` is an unknown field and refused.
- **A later action that sets the same thing overwrites the earlier one**; what stands at the end of the cycle is used. An action sets what it comes to, nothing included (a `job =` of nothing sets no job). Exceptions, both the owner's: **a held target is kept** (`target =` changes nothing while the bot holds one), and **a target that disappears (mined, destroyed) becomes none** before the cycle runs.
- `exit` ends the program's run for this cycle and never touches work in progress.
- Shipped programs keep their behaviour exactly: Basic, Full Load, Basic Reactor → `Choose a job`, `Load for it`; Nearest Rock → `Go home` (`if carries cargo / return to craft / exit`), `Find`; Empty → no rules.
- Words: refusal `Nothing after an exit is run.`; `There is no {VERB} line for {a bot|a factory|a reactor|a launch pad}.`; a bot kept by a return `BOT {n} NEVER LEFT: RETURN TO CRAFT KEPT IT AT THE CRAFT`.
- Commits on master, conventional prefix + lowercase declarative sentence, prose body, ending with the session's attribution lines. No long runs (Slow, full sln unfiltered, `replay-diff`) without the owner's yes; the default suite command is `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"`.

## Review Focus

1. **The shipped programs play exactly as before**, Nearest Rock's added `EXIT` included. Pinned by the re-recorded checkpoints (Tasks 1 and 4 change only version and program text) and the replay diff in Task 7.
2. **An old program is never half-read.** `"rule": "job"` in a file is refused at `rules[0].rule`; a version 11 save is refused for its version. Pinned in Task 1.
3. **An unconditional pick keeps its target, and a mined rock frees the bot.** `target = rock / sort by distance high first` with no `if` does not re-pick on arrival; once that rock is mined the next cycle picks again. Pinned in Task 3.
4. **A forecast changes nothing.** `RoomCall.Decide` with a tally, run through the cycle, leaves the world byte-identical. Pinned in Task 2.
5. **A name that differs only by case is taken.** Refused by the check and by `RenameRule`, and an accepted rename undoes. Pinned in Tasks 1 and 4.

---

### Task 1: A program is named rules, with exit

**Files:**
- Modify: `src/Dimenship.Core/Programs/FacilityProgram.cs`, `RuleRunner.cs`, `ProgramCheck.cs`, `ProgramPath.cs`, `RuleText.cs`
- Modify: `src/Dimenship.Core/Content/Json/ProgramJson.cs`, `src/Dimenship.Core/State/Save/WorldSave.cs`
- Modify: `src/Dimenship.Core/Simulation/RoomCall.cs`, `src/Dimenship.Core/Content/SiteRun.cs`, `src/Dimenship.Core/Presentation/RoomReport.cs` (callers, mechanically)
- Modify: `src/Dimenship.ShellModel/**` (only to compile: `ProgramBlock` drops `Kind`, `ProgramEditor` keeps its behaviour with names; the editor's own work is Task 4)
- Modify: `dimenship/content/catalog/programs.json` (names, Nearest Rock's `exit`, notes), `dimenship/scripts/ui/focus/programs/*.cs` (only to compile)
- Modify: every test file that names `RuleKind`, `new ProgramRule(` or `"rule":`, and `tests/Dimenship.Core.Tests/Content/ContentTree.cs`
- Create: `tests/Dimenship.Core.Tests/Programs/NamedRuleTests.cs`
- Re-record: `dimenship/demo/checkpoints/`

**Interfaces:**
- Produces:
  - `public enum Sets { Job, Load, Unload, Course }` — what an action sets; not saved; `RuleKind` is removed.
  - `public sealed record ProgramRule(string Name, IReadOnlyList<RuleStep> Body)`.
  - `public sealed record ExitProgram : RuleStep;`
  - `IRuleReadings.StockCovers(ItemId, int)` returns `bool?`: null when there is no job to cover (reads false, adds nothing to unmet).
  - `public interface IProgramCycle : IRuleReadings { void Do(RuleStep action); }` — `action` is never a `Branch` or `ExitProgram`.
  - `public sealed record RunEnd(bool Exited, IReadOnlyList<StockCovers> Unmet)`; `RuleRunner.Run(FacilityProgram program, IProgramCycle cycle) : RunEnd`.
  - Transitional, removed in Task 3: `RuleRunner.First(FacilityProgram program, Func<RuleStep, bool> asks, IRuleReadings readings) : RuleOutcome` — the first action `asks` takes, reading every rule in order and passing over other actions; an `exit` reached ends it with null.
  - `ProgramCheck`: `MostName = 24`; `Sets(ProgramFor) : IReadOnlyList<Sets>`, `Sets(FacilityType)`; `HasPrograms(FacilityType)`; `SetsOf(RuleStep) : Sets?` (null for `Branch` and `ExitProgram`; replaces `RuleOf`); `Fits(RuleCondition, ProgramFor)`; `NameFault(string name, IEnumerable<string> others) : string?`.
  - `ProgramPath.Name = "name"`; `ProgramPath.All(rules) : IEnumerable<(string Path, RuleStep Step)>`.
  - `RuleText.Verb(RuleStep action) : string` (`JOB`, `LOAD`, `UNLOAD`, `TARGET`, `RETURN`, `EXIT`); a rule's heading line is `rule.Name.ToUpperInvariant()`.
  - `WorldSave.CurrentVersion = 12`.

- [ ] **Step 1: Write the failing tests** in `NamedRuleTests.cs`, with a fake cycle that records each `Do` and can flip facts:
  - `Run_DoesEveryActionReached_InOrder`: rules `A: job = component ×1`, `B: job = metals ×1`, `C: load what job needs` → `Do` sees component's job, metals' job, the load, in that order.
  - `Exit_EndsTheRun_AndWhatWasDoneStands`: `A: job = component; B: exit; C: load` → `RunEnd.Exited` true, one `Do`.
  - `AConditionReadsWhatAnActionAboveDid`: the fake's `Do(job)` makes `HasNoJob` false; `B: if no job → job = metals` is not done.
  - `StockForWithNoJob_AddsNothingUnmet`: readings answer null → `RunEnd.Unmet` empty.
  - Check: `ARuleName_IsRequired_Short_Plain_AndItsOwn` (`""`, 25 characters, `"a/b"`, `"Find"` beside `"FIND"` → faults at `rules[i].name`); `AStepAfterAnExit_IsRefused` (`rules[0].body[1]`, `Nothing after an exit is run.`); `ARuleAfterAnUnconditionalExit_IsRefused` (at `rules[1]`); `AJobInABotsProgram_IsRefused` (`There is no JOB line for a bot.`); `AJobQuestionAboveEveryJob_IsAllowed`.
  - JSON: `ARuleWrittenWithAKind_IsRefused_AtItsRule` (`"rule": "job"` → error at `rules[0].rule`); `NameAndExit_RoundTrip` (`{ "name": "Hold", "body": [ { "exit": "here" } ] }` reads and writes back identical).
  - Text: `ARulesHeading_IsItsNameInCapitals`, `Exit_PrintsAsEXIT`.

- [ ] **Step 2: Run to verify they fail**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~NamedRuleTests"`
  Expected: build fails (CS0246 `IProgramCycle`, `ExitProgram`; `ProgramRule` takes `RuleKind`).

- [ ] **Step 3: Implement the model, runner, check, path, text and JSON.**
  - `Run(program, cycle)`: walk rules in order, steps as today (branch → `then`/`else`, never left for its `else`); an action → `cycle.Do(action)`; `ExitProgram` → return `Exited: true`; a `StockCovers` reading `false` is added to unmet, `null` is not.
  - `ProgramCheck.Sets(type)`: factory and reactor `Job, Load`; launch pad `Unload`; bot `Course`. An action whose `SetsOf` the type lacks: `There is no {Verb} line for {Kind(type)}.` A condition that does not fit: `{Kind(type)} cannot ask this.`, capitalised. `Fits(condition, type)`: a bot's facts only in a bot's program; a pad `stock` and `storage fill` only; a room everything but a bot's facts. Unreachable: a step after `ExitProgram` in its list; every rule after one whose `Body` holds an `ExitProgram` directly.
  - `ProgramJson`: `RuleDto { Name, Body }`; `RuleStepDto.Exit` (`"here"`, else refused at `.exit`); `exit` joins the verb list and its messages; `Only(dto, at, "exit")`.
  - `WorldSave.CurrentVersion = 12`, its doc saying why.
  - Callers onto `RuleRunner.First`: room JOB `s is SetJob or TakeOrderedWork`, LOAD `s is LoadJob`, pad `s is UnloadThis`, bot RETURN `s is ReturnToCraft`, TARGET `s is SetTarget`. `RoomCall.Readings.StockCovers` returns null without a job.

- [ ] **Step 4: Rename the shipped programs and translate the fixtures.**
  - `programs.json`: `"rule": "job"` → `"name": "Choose a job"`, `"load"` → `"Load for it"`, `"return"` → `"Go home"` with `{ "exit": "here" }` after its `return`, `"target"` → `"Find"`; notes rewritten for names, order, overwriting, a held target and `exit`. Under `First`, Go home's `exit` sits in the branch only a laden bot takes, where RETURN already wins, so behaviour is unchanged.
  - Tests: `SpecPrograms.Job/Load` build `new ProgramRule("Choose a job", …)` / `("Load for it", …)`; every `RuleKind.X` rule a name; `RuleRunner.Run(p, RuleKind.Job, r).Step` → `RuleRunner.First(p, s => s is SetJob or TakeOrderedWork, r).Step`; `ContentTree` programs named; `WorldSaveTests` expect `reads version 12 only.` and add `TestCase(11)`; `AnOlderSave_WithAFieldNoLongerKnown_IsRefusedForItsVersion` uses version 11.
  - ShellModel and Godot: compile only. `ProgramBlock(string Words, RuleStep Step)`; `ProgramEditor.AddRule(RuleKind)` → `AddRule(string name)`; `New` names `Choose a job` / `Load for it`, `Go home` (with its `exit`) / `Find`, `Unload`; `KindAt`/`Takes` judge by `Type` with `SetsOf` and `Fits(condition, Type)`; `FacilityEditor.AddRules` keeps its buttons; the canvas heading shows `rule.Name`.

- [ ] **Step 5: Run the tests**
  Run: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"` and `dotnet build dimenship/Dimenship.csproj`
  Expected: all four suites pass; Godot builds with 0 warnings.

- [ ] **Step 6: Re-record the checkpoints**
  Run: `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`
  Expected: exit 0; the changed lines are only `saveVersion`, rules' `name`/`rule`, and Nearest Rock's `exit` (`git diff -U0 dimenship/demo/checkpoints | grep '^[-+] ' | grep -v 'saveVersion\|"name"\|"rule"\|"exit"'` is empty).

- [ ] **Step 7: Commit** — `feat: a program is a list of named rules, and exit ends its run`

### Task 2: A room's program runs as one cycle

**Files:**
- Modify: `src/Dimenship.Core/Simulation/RoomCall.cs`
- Modify: `tests/Dimenship.Core.Tests/Orders/RandomPlayer.cs`
- Create: `tests/Dimenship.Core.Tests/Simulation/RoomCycleTests.cs`

**Interfaces:**
- Consumes: Task 1's `IProgramCycle`, `RuleRunner.Run`, `RunEnd`.

- [ ] **Step 1: Write the failing tests** in `RoomCycleTests.cs` (engine over `Shipped`, programs written with `AddProgram`/`SetRoomProgram` as `WrittenProgramTests` does):
  - `ALaterJob_OverwritesTheEarlier`: `A: job = component ×1`, `B: job = component ×3`, `Load for it` → the batch is 3 kits.
  - `AJobOfNothing_LeavesNoJob_EvenAfterOneAbove`: `A: job = component ×1`, `B: job = component up to need` with nothing needed → no batch, the room reads `NoOrders`.
  - `AnExitAboveEveryJob_LeavesNothingToDo`: `Full: if storage fill > 0% → exit`, then Basic's rules → no batch, `NoOrders`; with `> 100%` it calls.
  - `ALoadAboveTheJob_LoadsForTheJobThatStands`: `Load for it` first, `Choose a job` second → calls as Basic does.
  - `JobNeedsMaterial_ReadsTheJobSetAbove`.
  - `AForecast_ThroughTheCycle_ChangesNothing`: `WorldSave.Write` before and after taking `engine.Snapshot` of a room running an overwriting program are equal.

- [ ] **Step 2: Run to verify they fail**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~RoomCycleTests"`
  Expected: `ALaterJob_OverwritesTheEarlier`, `AJobOfNothing…`, `AnExitAboveEveryJob…` and `ALoadAboveTheJob…` fail (`First` takes the first job, ignores the exit, and reads a load only after the job).

- [ ] **Step 3: Implement** a room cycle in `RoomCall`: `Do(SetJob|TakeOrderedWork)` runs today's job choice for that one step and sets `readings.Job` to it, null included; `Do(LoadJob)` records the source, overwriting; `Readings.Holds(HasNoJob)` is false once `Job` is set this cycle. After `Run`: no job → `Nothing`; a job and no load → today's `NoLoadRule`/`CannotCall` from `RunEnd.Unmet`; else today's call with the recorded source (a source no input of the job → `NoLoadRule`, as today). `Unloads(pad)` runs a cycle whose `Do(UnloadThis)` sets unloading. `RandomPlayer.JobOf/LoadOf` run its own cycle the same way, writing today's shapes with names.

- [ ] **Step 4: Run the tests**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow"`
  Expected: PASS.

- [ ] **Step 5: Commit** — `feat: a room runs its rules once a cycle, and a later job overwrites an earlier one`

### Task 3: A bot's program runs as one cycle

**Files:**
- Modify: `src/Dimenship.Core/Content/SiteRun.cs`, `src/Dimenship.Core/Programs/RuleRunner.cs` (remove `First`)
- Modify: `tests/Dimenship.Core.Tests/Content/SiteRunTests.cs`, `tests/Dimenship.Core.Tests/Programs/BotProgramTests.cs`, `FacilityProgramTests.cs` (from `First` to fake cycles)

**Interfaces:**
- Consumes: Task 1's runner; `FieldVessel.SpreadOut`.

- [ ] **Step 1: Write the failing tests** in `SiteRunTests.cs`:
  - `GiveUp_SendsHomeTheBotWhosePickFoundNothing_InTheSameCycle`: three bots, two rocks, program `Go home`, `Find` (`if no target → target = rock / where locks < 1 / sort by distance low first`), `Give up` (`if no target → return to craft`) → bay 3 never leaves, its note `BOT 3 NEVER LEFT: RETURN TO CRAFT KEPT IT AT THE CRAFT`, and no `NoRockMatched` note for it.
  - `WithoutGiveUp_TheSameField_StillWaits` (bay 3 `NeverMatched`, as today).
  - `AnUnconditionalPick_KeepsItsTarget_UntilTheRockIsMined`: `Find` = `target = rock / sort by distance high first` with no `if` → every bot lands its first rock, and goes on to pick again after it is mined (landed load equals the run with `if no target`).
  - `ATargetBelowAReturn_SendsTheBotToTheRock`: rules `Back: return to craft`, `Find` (unconditional) → the bot flies to a rock.
  - `NearestRock_WithoutItsExit_SendsALadenBotBackToARock`: Nearest Rock with Go home's `exit` removed → a laden bot heads for a rock instead of the craft; with it, the shipped run.

- [ ] **Step 2: Run to verify they fail**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~SiteRunTests"`
  Expected: `GiveUp…`, `ATargetBelowAReturn…` and `NearestRock_WithoutItsExit…` fail (RETURN is read first, and a pick ends the reading).

- [ ] **Step 3: Implement** a bot cycle in `SiteRun.Read`, after `Targetable` clears a target that is gone or no longer fits: `Do(ReturnToCraft)` → go-home set, target dropped; `Do(SetTarget)` → nothing while a target is held; else `Choose` → the target set and go-home cleared, or a note that a pick found nothing (go-home as it was). After `Run`: recall or go-home → today's home path, `Stay.ReturnRule`; a target → go for it; none → `Stay.NoMatch` when a pick this cycle found nothing, else `Stay.NoTargetRule`. `KeptAtCraft` words as in Global Constraints. Remove `RuleRunner.First`; tests that used it run a fake cycle.

- [ ] **Step 4: Run the tests**
  Run: `dotnet test tests/Dimenship.Core.Tests --filter "TestCategory!=Slow"` and `dotnet test tests/Dimenship.ShellModel.Tests --filter "TestCategory!=Slow"`
  Expected: PASS.

- [ ] **Step 5: Commit** — `feat: a bot runs its rules once a cycle, so a pick that finds nothing can send it home`

### Task 4: The editor writes named rules and exit

**Files:**
- Modify: `src/Dimenship.ShellModel/Programs/ProgramBlocks.cs`, `ProgramEditor.cs`, `src/Dimenship.ShellModel/Demo/PublisherDemo.cs`, `DemoPlaythrough.cs`
- Modify: `tests/Dimenship.ShellModel.Tests/ProgramEditorTests.cs`, `ProgramBlocksTests.cs`, `PublisherDemoTests.cs`
- Re-record: `dimenship/demo/checkpoints/`

**Interfaces:**
- Produces: `ProgramEditor.AddRule()` (named `RULE n`, first free n, empty body, at the end); `ProgramEditor.RenameRule(int index, string name) : bool` (false, nothing changed, when `ProgramCheck.NameFault` says no); an `EXIT` block (`new ExitProgram()`) in every palette.

- [ ] **Step 1: Write the failing tests:**
  - `AddRule_NamesItRuleN_TheFirstFree`: rules `RULE 1`, `RULE 3` → adds `RULE 2`.
  - `RenameRule_RefusesATakenNameInAnyCase_AndUndoes`: `RenameRule(1, "choose a job")` false; `RenameRule(1, "Hold")` true, `Undo()` restores.
  - `AnyBlockOfTheType_LandsInAnyRule`: `job =` dropped into `Load for it` is accepted; `job =` is not offered to a bot's program.
  - `NothingLandsAfterAnExit`: `CanInsert` below an exit false; `CanMove` of a step to below an exit false.
  - `ExitIsOffered_ToEveryType`.
  - `ANewBotProgram_GoesHomeLaden_AndExits`.
  - `AddElseIf_StartsWithTheTypesFirstQuestion`.
  - `PublisherDemoTests`: the hints read `+ ADD RULE`.

- [ ] **Step 2: Run to verify they fail**
  Run: `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~ProgramEditor|FullyQualifiedName~ProgramBlocks|FullyQualifiedName~PublisherDemo"`
  Expected: build fails (`AddRule()` / `RenameRule` / the `EXIT` block).

- [ ] **Step 3: Implement.** `OwnProgramHint` "Press PROGRAM: EMPTY on the pad, then + ADD RULE."; `UnloadHint` "Drag the UNLOAD this block into the rule (+ ADD RULE makes one), then press APPLY."; `DemoPlaythrough` `AddRule()`. `Same` compares names too, so a rename enables APPLY.

- [ ] **Step 4: Run tests and re-record**
  Run: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"`; the Slow test `TheCampaign_TeachesSpreadOut_AfterMarasReply` by name; `dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints`
  Expected: PASS; checkpoints differ from Task 1's only in the pad's rule name (`RULE 1`).

- [ ] **Step 5: Commit** — `feat: the Programs screen adds, names and exits rules of any kind`

### Task 5: The canvas names its rules

**Files:**
- Modify: `dimenship/scripts/ui/focus/programs/FacilityEditor.cs`, `FacilityCanvas.cs`, `dimenship/scripts/ui/focus/programs/CLAUDE.md`

- [ ] **Step 1: Implement.** One `+ ADD RULE` button (`AddRule()`). The rule heading shows the name; pressing it swaps in a `LineEdit` holding the name, Enter or focus loss calls `RenameRule`, a refused name keeps the old one and shows `ProgramCheck.NameFault`'s words in the editor's reason line; Escape cancels. The `EXIT` block draws as an action.

- [ ] **Step 2: Build**
  Run: `dotnet build dimenship/Dimenship.csproj`
  Expected: 0 warnings, 0 errors. The hand check (rename a rule, drop EXIT, try a block below it) is the owner's.

- [ ] **Step 3: Commit** — `feat: the Programs canvas renames a rule in place and adds one with + ADD RULE`

### Task 6: The documents describe named rules

**Files:**
- Modify: `docs/design/game-design.md` (§5.8), `docs/superpowers/specs/2026-12-18-facility-programs-design.md` (Decision 1 note), `2026-12-20-mining-bot-programs-design.md` (Decision 2 note), `2026-12-21-target-picker-design.md` (note at "a TARGET action that finds nothing stops reading"), `2026-12-21-named-rules-design.md` (Status: Built), this plan (Status: Built), `src/Dimenship.Core/CLAUDE.md`, `dimenship/content/CLAUDE.md`, `src/Dimenship.ShellModel/CLAUDE.md`, `CLAUDE.md` (version 12)

- [ ] **Step 1: Edit**, then check: `grep -rn "RuleKind\|JOB rule\|LOAD rule\|TARGET rule\|RETURN rule\|UNLOAD rule\|version 11" src tools tests dimenship CLAUDE.md --include=*.cs --include=*.md` finds only history.
- [ ] **Step 2: Commit** — `docs: the documents describe a program as named rules run in order`

### Task 7: The replay diff proves the shipped programs unchanged

- [ ] **Step 1: Ask the owner** for the long run (about five minutes).
- [ ] **Step 2: Run** `tools/replay-diff.sh --base-content --ignore-hash <the commit before Task 1> > .superpowers/sdd/2026-12-21-named-rules/replay-diff.txt 2>&1`
  Expected: exit 0, every report identical.
- [ ] **Step 3:** Ledger the result. No commit unless it finds a difference, which is a bug to fix test-first.
