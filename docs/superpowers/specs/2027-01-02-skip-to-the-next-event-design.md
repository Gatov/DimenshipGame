# Skip to the Next Event: Design

Date: 2027-01-02
Status: Approved by the owner, 2027-01-02 ("Approve, build it"), and built the same day: `docs/superpowers/plans/2027-01-02-skip-to-the-next-event.md`.
For: the status bar's clock controls, in every campaign.

## Goal

The status bar has a STEP button that advances one simulated second, and only while paused. Nothing a player waits for is a second away, so the
button is a developer's tool standing among the player's speeds. What a player does wait for is the next thing that is theirs to act on: a craft
home, an order finished, a site found. The fastest speed reaches it in minutes of watching.

**Goals:** a press, once the player has agreed to it, takes the clock to the next event; the button is lit only while there is one to reach; a
player who has read the question once can stop being asked, and can be asked again; STEP leaves the bar.

**Not goals:** a mode that runs fast across frames with a way to cancel it; a stop when a facility or a line becomes blocked, or when a location
goes out of date; a stop for a batch a program made by itself; any change to ×1, ×5 and ×30, to the presenter's F8, to the kernel, a save or the
content; moving `FastForward` out of `Demo/`.

**What would make it a failure although it works:** a press that runs past a beat of the story; a press that leaves the clock running at ×30
past the event it stopped for; a button lit with nothing to reach, which the dust collector's standing order would do; a question switched off
that nothing on any screen switches on again; a slip of the hand on `.` that costs an hour nobody can give back.

## Source material

The owner, 2027-01-02: "The 'step' button doesn't make any sense in speed menu", a skip "till event, where event is any mission return, any
production complete, scanning/research etc (Excluding dust collector)", at the right end; then "orders only, this button should be inactive if
there are no orders"; and of this design, "A press asks player consent with option to don't ask". `FastForward` and its tests (`src/Dimenship.ShellModel/Demo/FastForward.cs`), the presenter's F8, which already holds the
rule for what a wait is and where it ends. `SimulationDriver` (`CheckOrderCompleted`, `ResetToNormalSpeed`, `AdvanceTicks`), `StatusBar`,
`ShellActions`, `PresenterKit.FastForwardWait`, `DemoHost`. For the question: `SettingsState` and `SettingsSerializer`, which have no gameplay
group yet, `SettingsOverlay.BuildGameplay`, which is a stub that says so, and `FittingPicker`, a panel laid over the shell that is no `Window`.

## Approaches

1. **The button is the presenter's F8, for every player** (picked). F8 runs the clock through a wait at once and stops where it ends. Its rule
   is in the shell model, tested, and already leaves out the dust collector, a room's own hauls and a held order. The button takes the rule
   with one change (Decision 2). It is the smallest build and cannot disagree with F8 about what a wait is. The jump is worked out inside the
   press, so the screen shows no motion between the press and the event, and one press moves an hour at most.
2. **A mode of the clock.** The driver runs as fast as the machine computes, frame after frame, until an event of a list of its own, with the
   bar reading that it skips and any speed cancelling it. It shows the time passing and has no hour's limit, and it is a second rule for where
   a wait ends, a new state of the driver and a frame budget that no test reaches.
3. **×30 with more stops.** No new button: more events reset ×30 to ×1. It changes the speeds the demo and its rehearsal are timed on, days
   before the build is chosen, and a wait still takes minutes.

## Decisions

1. **STEP leaves the status bar and SKIP stands at the right end of the clock's controls**, after ×30: the `control/fast_forward` glyph alone,
   as PAUSE is, with `SKIP TO NEXT EVENT` as its tooltip.
2. **A press takes the clock to the end of the first wait to end.** A wait is what `FastForward.SomethingUnderWay` counts: a craft away, an
   order active and not held, a scan at work, a pad's unloading. It ends when the craft is home, lost or called back, the order is finished,
   the scan has found its site, or the unloading is done. F8 ignores an order or a scan ending while a craft is away, because a presenter
   presses it to see a trip through; the button does not, since the owner asked for any of them. That is one parameter of `FastForward.Run`
   and `WaitEnded`, and F8 keeps today's behaviour by its default.
3. **The button is lit only while something is under way**, by the same `SomethingUnderWay`, and is otherwise disabled with `NOTHING UNDER WAY`
   as its tooltip. Orders alone would leave it dark while a craft is away with no order placed, which is the wait it is most wanted for, so a
   craft away, a scan at work and a pad unloading light it too. A held order does not, nor the dust collector, nor anything a program makes by
   itself: none of them is an order.
4. **A press moves the clock an hour at most** (`FastForward.Cap`, as F8). An order that never finishes, such as a factory stopped at a part
   nobody makes, then hands the clock back an hour on, and a wait longer than an hour takes a second press. The number is the owner's to change.
5. **It lands as a finished order does**: at ×1 if the clock was running, and still paused if it was paused (`ResetToNormalSpeed`), so the
   clock never runs on at ×30 past what it stopped for, and never starts by itself.
6. **In a Campaign it also stops where the director would tick an objective, and runs to Mara's reply when nothing else is under way**, as F8
   does, so no beat is skipped past. The shell asks `DemoHost` for both and names no other demo type. The presenter's F8 and the rehearsal's
   route are unchanged: nothing in the rehearsal presses the button.
7. **`.` is SKIP's key**, and does what the button does, the question included. One tick at a time moves to the Debug menu as `Advance 1 tick`,
   beside `Advance 1 hour`, in debug builds only, and `SimulationDriver.Step` goes. The presenter's kit has its own one-tick advance and is not
   touched.
8. **Where the rule is.** What is under way and where a wait ends stay `FastForward`'s, in the shell model, with a test for the new parameter:
   an order finishing while a craft is away ends the button's wait and not F8's. The driver only runs the loop and sets the speed. The status
   bar draws the button and is handed whether it is lit.
9. **A press asks first.** A jump cannot be taken back, and a press by mistake costs up to an hour of the vessel's time. The press raises a small
   panel over the shell, above the button, and moves nothing:

   ```
   ┌────────────────────────────────────────────┐
   │ SKIP TO NEXT EVENT                         │
   │ The clock jumps to the first of these to   │
   │ end, and an hour at most:                  │
   │ 2 ORDERS · 1 CRAFT AWAY · SCAN             │
   │                                            │
   │ [ ] DON'T ASK AGAIN                        │
   │                        [ BACK ]  [ SKIP ]  │
   └────────────────────────────────────────────┘
                                          [ ▶▶ ]
   ```

   SKIP jumps and BACK leaves, the way out left of the command; `Esc` and a press anywhere else are BACK. The line of what is under way is the
   shell model's, counted by the rule that lights the button, so the question never names a wait the jump would not end at. The panel is a
   `Control` over the shell and never a `Window`, as the settings menu and the fitting picker are, and it holds no keys: the clock is not
   stopped by a question, so it runs on behind it. It closes by itself when nothing is under way any more, and when a briefing, the launch
   screen or the settings come up. The jump is worked out from the moment SKIP is pressed.
10. **DON'T ASK AGAIN is a setting, the first of Gameplay.** Ticked, SKIP writes `AskBeforeSkip` false into `user://settings.json` through
    `Settings`, and from then on a press jumps at once. BACK writes nothing, ticked or not. The setting is a new gameplay group of
    `SettingsState`, true by default, and the Gameplay tab of the settings menu gets its first row, `ASK BEFORE SKIPPING`, which is where the
    question is switched on again; the tab's sentence about what is not offered yet stays under it. A settings file written before this has no
    gameplay group, which reads as a warning and the default, as a missing graphics or sound section does. It is kept in the settings and not
    for the session alone, because a player who ticked it would be asked again on every start, and not in a save, because it is about the
    player and not about a vessel.

## Left to the builder

The names of the new parameter and of the action in `ShellActions`; whether the status bar asks if the button is lit on every frame or on every
snapshot; the wording of `FastForward`'s doc comment, which today calls it the presenter's alone; the panel's size and which of its controls
has the focus as it opens; whether the settings menu still opens on Graphics now that Gameplay holds a row. The notes to change with the code:
`dimenship/scripts/ui/CLAUDE.md` (the bindings, the status bar, the settings, whose Gameplay tab is a stub no longer),
`dimenship/scripts/ui/demo/CLAUDE.md` and `src/Dimenship.ShellModel/CLAUDE.md` (what F8's rule now also serves), and the comments of
`SettingsState` and `SettingsOverlay.BuildGameplay`, which say there is no gameplay group.

## As built

What the builder settled, and where the build departs from the decisions above. Each is one line to change.

- **The button is also off while a modal surface is up** (a briefing, the launch screen, a plate, the settings) and on a fault, by mouse as by
  key. Decision 9 closes the question when one of them comes up, so a lit button there would open a question that closed at once. It keeps its
  name as its tooltip then, since `NOTHING UNDER WAY` would be false.
- **No button takes the keyboard's focus**: not the question's three, and no control of the clock on the bar (PAUSE, ×1, ×5, ×30 and SKIP;
  the speeds took it before this). A focused button takes Space as a press of itself, so ×30 pressed by the mouse was pressed again by the
  Space meant to pause, and the clock a skip had brought to ×1 ran on at ×30, against Decision 5. Each of them has a key. So the question is
  answered by key too: **Enter is SKIP**, Esc is BACK.
- **A press of SKIP, or of `.`, while the question is up does nothing**: the key pressed twice is not a confirmation.
- **DON'T ASK AGAIN is a two-state button reading ON or OFF** beside its words, and not the box the sketch draws, as the settings menu's
  switches are: the state is said in a word, and the engine's check box carries a colour the palette never chose.
- **The question stands left edge to left edge over the button**, kept inside the window: the button is near the bar's left end, and a panel
  hung from its right edge would leave the window.
- **Its line names the story's reply too, last** (`1 ORDER · A REPLY`), since in a Campaign that is a wait a press runs to.
- **The light, the tooltip, the question's line and what a press does are one tested rule**, `SkipState` and `SkipPress` in the shell model, and
  the Godot side (`SkipCommand`, `SkipAsk`) gathers its inputs and draws. The bar asks every frame; the waits are counted once a snapshot.
- The parameter is `throughTrips` (true for F8, false for the button), the action `ShellActions.SkipRequested`, and the settings menu still
  opens on Graphics.
