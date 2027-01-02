# Skip to the Next Event: Implementation Plan

Status: Built, 2027-01-02, inline by one session at the owner's word ("Approve, build it"), in the worktree of `claude/skip-to-next-event`.
Where the build departs from the tasks below is the spec's *As built*: what a press does is `SkipPress` over a `SkipState` in the shell model and
not lines in `ShellRoot` (tasks 5 and 6), the Godot side is `SkipCommand` and `SkipAsk`, the question stands on `ShellTheme.Briefing()`, and no
button takes the keyboard's focus, so Enter is SKIP (task 6 and the last line of the review focus).
Spec: `docs/superpowers/specs/2027-01-02-skip-to-the-next-event-design.md`

**Goal:** the status bar's STEP gives way to SKIP, which asks once and then takes the clock to the end of the first wait to end.

**Architecture:** the presenter's `FastForward` already says what a wait is and where it ends; it gains one parameter for a press that stops at
the first end, and a count of the waits for the question to name. The settings gain a gameplay group of one flag. The driver runs the loop and
sets the speed, `ShellRoot` decides whether to ask, and a small panel over the shell asks.

## Why

A one-tick step is a developer's tool among the player's speeds, and the wait for a craft or an order is minutes of watching at ×30.

## Global constraints

No kernel, save, content or checkpoint changes. ×1, ×5 and ×30, the presenter's F8 and the rehearsal's route behave as they do: every new
parameter defaults to today's behaviour. No colour outside `ShellPalette`, no engine check box, no `Window`. A decision is the shell model's and
tested; Godot code draws what it is handed. Quick tests only; one Godot at a time.

## Review focus

- An order that never finishes (a factory stopped at a part nobody makes): a press hands the clock back after `FastForward.Cap`, not later.
- A press while the clock runs at ×30 lands at ×1; a press while paused lands paused and PLAY returns to ×1.
- A settings file written before this change: it loads with one warning, asks before skipping, and is not put aside as `.bad`.
- The question up while the last wait ends behind it, or while a briefing rises: it closes, and SKIP cannot be pressed on nothing.
- Space while the question is up pauses and does not press SKIP: the button that has the focus as it opens is BACK.

## Tasks

1. **The press's rule.** `src/Dimenship.ShellModel/Demo/FastForward.cs`: `WaitEnded(before, now, bool throughTrips = true)` and
   `Run(snapshot, advanceOneTick, objectiveReady, cap = Cap, storyPending = false, bool throughTrips = true)`. With `throughTrips: false` an order,
   a scan or other work ending counts while a craft is away. `FastForward.Count(WorldSnapshot)` answers a `WaitCount(int Crafts, int Orders,
   bool Scan, int Unloads, int Hauls)` by the same private rules `SomethingUnderWay` asks, and `SomethingUnderWay` is `Count(...).Any`.
   Tests in `tests/Dimenship.ShellModel.Tests/FastForwardTests.cs`: beside `FastForward_AnOrderFinishingWhileACraftIsAway_DoesNotEndTheWait`,
   the same fixture with `throughTrips: false` ends the wait, and a `Run` so stops with the craft still away; a scan ending while a craft is
   away ends it too; `Count` of the fixtures the file has (a craft away with an order running, a scan at work, a pad unloading, a held order,
   the opening vessel) and `Any` equal to `SomethingUnderWay` on each.
2. **The question's words.** `src/Dimenship.ShellModel/SkipWords.cs`: `Title` `SKIP TO NEXT EVENT`, `Sentence` `The clock jumps to the first
   of these to end, and an hour at most:`, `DontAsk` `DON'T ASK AGAIN`, `Skip` `SKIP`, `Back` `BACK`, `Nothing` `NOTHING UNDER WAY`, `Setting`
   `ASK BEFORE SKIPPING`, and `Waits(WaitCount, bool storyPending)`: the parts present, joined by ` · `, in the order `1 ORDER` / `2 ORDERS`,
   `1 CRAFT AWAY` / `2 CRAFT AWAY`, `SCAN`, `UNLOADING`, `1 HAUL` / `2 HAULS`, `A REPLY`. Tests in `SkipWordsTests.cs`: the line of each case,
   that nothing under way and no reply is the empty string, and that `FastForward.Cap` is `Units.TicksPerHour`, which the sentence says.
3. **The setting.** `src/Dimenship.Shell/SettingsState.cs`: `GameplaySettings(bool AskBeforeSkip)`, a third member of `SettingsState`, true in
   `Defaults`. `SettingsSerializer`: a `GameplayDto(bool? AskBeforeSkip)`, written, and read by `ReadGameplay`, whose missing group warns
   `settings file has no gameplay section; using defaults for all of it` and whose missing flag warns as `Flag` does. Tests in
   `tests/Dimenship.Shell.Tests/SettingsSerializerTests.cs`: the round trip carries it false; a file with no gameplay section loads the other
   two groups as written, asks, warns once and is not `UsedDefault`.
4. **The driver and the demo's answers.** `SimulationDriver.Skip(Func<WorldSnapshot, bool> objectiveReady, bool storyPending)`: nothing on a
   fault, else `FastForward.Run` over `Snapshot` and `AdvanceTicks(1)` with `throughTrips: false`, then `ResetToNormalSpeed()` when it
   advanced; it answers the ticks. `Step()` goes. `DemoHost.WouldTick(WorldSnapshot)` (the director's, with `Facts()`) and `StoryPending`
   (`ReplyPending`).
5. **The button, the key and the Debug menu.** `ShellActions.StepRequested` becomes `SkipRequested`, still on `.`. `StatusBar` takes a
   `Func<bool> canSkip`, drops STEP, and adds the `control/fast_forward` button after ×30: disabled with `SkipWords.Nothing` as its tooltip
   while `canSkip` is false, `SkipWords.Title` otherwise; it answers the button as `SkipButton`. `ShellRoot`: `CanSkip()` (no fault, and
   something under way in the driver's snapshot, asked once a snapshot, or the demo's story pending), `RequestSkip()` (nothing while
   `Suspended`, while `CanSkip` is false or while the question is up; the question when `Settings.Current.Gameplay.AskBeforeSkip`; else the
   jump), and the Debug menu's `Advance 1 tick`.
6. **The question.** `dimenship/scripts/ui/SkipAsk.cs`, a `PanelContainer` on `ShellTheme.GlassPopover()` laid over the shell above
   `StatusBar.SkipButton` and kept inside the window: the title, the sentence, the waits' line, a row of `SkipWords.DontAsk` with a two-state
   ON/OFF button (the settings menu's look, no check box), and BACK (`ApplySecondary`) left of SKIP (`ApplyPrimary`). BACK has the focus as it
   opens. `Esc` and a press outside close it, the press not consumed. `ShellRoot` hands it the waits' line on every snapshot and closes it when
   `CanSkip` is false or `Suspended` is true. SKIP closes it, writes `AskBeforeSkip` false through `Settings.Change` when the button reads ON,
   and jumps.
7. **The settings menu.** `SettingsOverlay.BuildGameplay`: the row `SkipWords.Setting` with `Toggle`, committed through a `CommitGameplay`
   beside `CommitGraphics`, and the sentence about what is not offered yet under it as a note.
8. **The notes and the check.** `dimenship/scripts/ui/CLAUDE.md` (bindings, status bar, settings), `dimenship/scripts/ui/demo/CLAUDE.md` and
   `src/Dimenship.ShellModel/CLAUDE.md` (what `FastForward` also serves), the comments of `SettingsState`, `BuildGameplay`, `FastForward` and
   `StatusBar.AddIconButton`. Quick tests of the three suites touched, `dotnet build dimenship/Dimenship.csproj`, then the game in Sandbox: the
   button dark on opening, lit with an order placed, the question, BACK, SKIP at ×30 landing at ×1, DON'T ASK AGAIN and the Gameplay row.
