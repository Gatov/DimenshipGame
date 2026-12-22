# Command Buttons Look Like Commands: Implementation Plan

Status: Built, 2026-12-22; the rehearsal of the exported build (Task 5 Step 4) waits for the owner's yes

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every panel shows its one main command filled, everything else outlined, and a way back from every two-press command.

**Architecture:** `ShellTheme` gains three looks and loses `ApplyTake`. One new control, `ConfirmRow`, draws BACK, CONFIRM and a cost line for every two-press command; the gates that decide when a press counts (`ConfirmGate`, `SubjectGate`) stay with their owners, unchanged. The only kernel change is wording: `OrderList.ArmedCancel` becomes `CancelCost`.

**Tech Stack:** C# / .NET 8, Godot 4.7.1 (C#), NUnit 4.5.1, a throwaway GDScript smoke.

**Spec:** `docs/superpowers/specs/2026-12-22-command-buttons-design.md`

## Why

The owner could not find BUILD, LAUNCH and ASSEMBLE. They are drawn with a transparent fill and a 1.2:1 border, and main actions wear five treatments.

## Global Constraints

- Colours only from `ShellPalette`; looks only in `ShellTheme`.
- These texts keep their first words, because `PresenterHands.Button` matches by prefix and the demo's hints name them: BUILD, CONFIRM BUILD, ASSEMBLE, CONFIRM ASSEMBLE, LAUNCH, CONFIRM LAUNCH, UNLOAD TO HOLD.
- No resting button is red. `ApplyDestructive` is used only for CONFIRM EJECT and CONFIRM DELETE.
- At most one resting main button shows in a panel. An armed CONFIRM CANCEL may stand filled beside APPROVE until it is pressed or backed out of.
- Nothing in the inspector may ask for more than 320 px (`ShellRoot.InspectorWidth`).
- The projector glass keeps `ApplyProjected`; small controls (rail, tabs, toggles, RENAME, CLONE, UP, DOWN, HOLD) keep `ApplyGlass`.
- XML doc comments say why and name the failure they prevent.
- Tests: `--filter "TestCategory!=Slow"` only. The export and the rehearsal run only after the owner says yes.
- Commits: on `master`, `feat:` / `docs:` + a lowercase behaviour sentence, prose body, the session's attribution lines.

## Review Focus

1. **BACK pressed while the game is paused** redraws the resting button at once. No snapshot comes while paused, so a row that waited for one would stay armed on screen. Smoke, Tasks 2 to 4.
2. **Two quick clicks on the middle of a full-width button** confirm and never land on BACK, as today. Smoke, Task 2.
3. **An order's run starts while its CANCEL is armed for free**: the row disarms, because the cost it showed was wrong. Existing `_cancelGate.See`, kept in Task 4.
4. **A disabled main button** (BUILD refused, HANGAR FULL, APPLY with nothing changed) is not filled. Smoke, Tasks 1 and 3.
5. **Keyboard focus on a filled button** (APPROVE, CONTINUE) still shows: an `Accent` border on an `Accent` fill would vanish. Pinned in Task 1.

## The smoke

`dimenship/` has no test project, so each task's test is a GDScript smoke in the session scratchpad, not committed. Take the harness (`_initialize`, `frames`, `all_nodes`, `button`, `click`, `card`) from Task 7, Step 1 of `docs/superpowers/plans/2026-10-11-playable-inspector-and-move-control.md` and add:

```gdscript
func fill(b, state = "normal"):
	return b.get_theme_stylebox(state).bg_color.to_html(false).to_upper()

func check(name, ok):
	print("SMOKE ", "PASS " if ok else "FAIL ", name)
```

Run from the repository root:

```bash
dotnet build dimenship/Dimenship.csproj -v q && \
  /c/Tools/Godot/Godot_v4.7.1-stable_mono_win64_console.exe --headless --path dimenship --script "$SCRATCH/buttons.gd" 2>&1 | grep -E "SMOKE|ERROR"
```

Passing means every line reads `SMOKE PASS` and there is no `ERROR`. **The shell saves the owner's layout.** Copy `$APPDATA/Godot/app_userdata/Dimenship/layout.json` and `settings.json` to the scratchpad before the first run and put them back after the last one.

---

### Task 1: Three looks, and every one-press command wears one

**Files:**
- Modify: `dimenship/scripts/ui/ShellTheme.cs` (beside `ApplyCommand`; delete `ApplyTake`)
- Modify: `dimenship/scripts/ui/ShellPalette.cs` (comments on `Accent`, `ActionButtonHeight`)
- Modify: `focus/loadouts/LoadoutSidePanel.cs`, `panels/PadControls.cs`, `focus/operations/OperationsFocus.cs`, `focus/programs/FacilityEditor.cs`, `demo/StoryPlate.cs`, `demo/BriefingPanel.cs`, `launch/LaunchHoloscreen.cs`, `SettingsOverlay.cs` (all under `dimenship/scripts/ui/`)

**Interfaces:**
- Produces: `public static void ApplyPrimary(Button button)`, `ApplySecondary(Button button)`, `ApplyDestructive(Button button)` on `ShellTheme`. Each sets every property the others set, because `ConfirmRow` swaps looks on one live button.

| | Primary | Secondary | Destructive |
| :--- | :--- | :--- | :--- |
| normal | fill and border `Accent` | transparent, border `TextFaint` | fill and border `StateFault` |
| hover | `TextTitle` | `BgGlassHover`, border `TextDim` | `TextTitle` |
| pressed | `Projection` | `BgGlassPressed`, border `TextDim` | `Projection` |
| disabled | transparent, border `Border`, text `TextFaint` | same | same |
| focus | transparent, border `TextTitle` | transparent, border `Accent` | transparent, border `TextTitle` |
| text | `BgBase` in every live state | `TextPrimary`, hover and pressed `TextTitle` | `BgBase` in every live state |
| least size | `ActionButtonWidth` x `ActionButtonHeight` | 0 x `ActionButtonHeight` | as Primary |

All three use `FontHeading`.

- [ ] **Step 1: Write the smoke.** Open Operations and Programs through the rail, and Launch Pad 1's card.

```gdscript
check("approve disabled is not filled", button("APPROVE").disabled and fill(button("APPROVE"), "disabled") != "58A6D9")
check("approve is filled", fill(button("APPROVE")) == "58A6D9")
check("approve focus shows", button("APPROVE").get_theme_stylebox("focus").border_color == Color.html("D6E4EC"))
check("discard is outlined", button("DISCARD").get_theme_stylebox("normal").border_color == Color.html("4F6B78"))
check("apply is right of revert", button("APPLY").global_position.x > button("REVERT").global_position.x)
```

Choose an order the opening hold can make before the `disabled` check, or read `APPROVE` before the first snapshot, when it is disabled by construction.

- [ ] **Step 2: Run it.** Expected: FAIL on every line.
- [ ] **Step 3: Implement the three looks** from the table, and delete `ApplyTake`.
- [ ] **Step 4: Apply them.**

| Site | Change |
| :--- | :--- |
| `LoadoutSidePanel.Action` | `ApplyTake` becomes `ApplyPrimary` |
| `PadControls` | LAUNCH primary; UNLOAD TO HOLD secondary; CANCEL secondary and reads `CANCEL MISSION`. The `HFlowContainer` becomes a `VBoxContainer`, each button `ExpandFill` |
| `OperationsFocus.ApproveRow` | APPROVE primary, DISCARD secondary |
| `FacilityEditor.Footer` | order becomes reason, REVERT (secondary), APPLY (primary) |
| `StoryPlate` | CONTINUE primary |
| `BriefingPanel` | HINT secondary |
| `LaunchHoloscreen` | CANCEL secondary |
| `SettingsOverlay.BuildFooter` | RESTORE DEFAULTS and BACK secondary |

`FacilityEditor.Command` stays `ApplyGlass` for RENAME, CLONE and + ADD RULE; APPLY and REVERT keep `Ladder.OnPress`, which releases the focus so Space cannot press them again.

- [ ] **Step 5: Run the smoke.** Expected: PASS on every line.
- [ ] **Step 6: Commit** `feat: a panel's main command is filled, and everything beside it is outlined`.

---

### Task 2: A two-press command has a way back

**Files:**
- Create: `dimenship/scripts/ui/ConfirmRow.cs` (and the `.uid` Godot writes on import)
- Modify: `dimenship/scripts/ui/panels/FacilityInspectorPanel.cs`, `FacilityInspectorPanel.Space.cs`, `EjectControls.cs`

**Interfaces:**
- Consumes: Task 1's three looks.
- Produces:

```csharp
public enum CommandLook { Primary, Secondary, Destructive }

public sealed partial class ConfirmRow : VBoxContainer
{
    public event Action? Pressed;      // the action button, resting or armed; the owner's gate decides
    public event Action? BackPressed;  // the owner disarms its gate and calls SetArmed(false)

    /// A two-press command: `resting` look until armed, then `confirming`.
    public void Refresh(string text, string confirm, bool armed, string? cost = null, bool disabled = false,
        CommandLook resting = CommandLook.Primary, CommandLook confirming = CommandLook.Primary);

    /// A one-press command in the same place (VIEW ORDER, ORDER BULKHEADS).
    public void RefreshPlain(string text, CommandLook look, bool disabled = false);

    /// Redraws now from the last Refresh, without waiting for a snapshot.
    public void SetArmed(bool armed, string? cost = null);
}
```

It holds no gate. The cost line is a wrapping `Prose` label in `TextTitle`, hidden when null, above an `HBoxContainer` of BACK (secondary, shrink) then the action button (`ExpandFill`, ellipsis, tooltip with the whole text). The action button is one node for its whole life, so a press is never lost to a rebuild. Both take `FocusMode.None`. Looks and texts are assigned only when they change.

- [ ] **Step 1: Write the smoke.** Pause, then select the unbuilt Launch Pad 1.

```gdscript
var b = button("BUILD")
var centre = b.global_position + b.size / 2
check("build is filled", fill(b) == "58A6D9")
b.emit_signal("pressed")
await frames(3)
check("back beside confirm", button("BACK") != null and button("BACK").global_position.x < button("CONFIRM BUILD").global_position.x)
check("same spot confirms", button("CONFIRM BUILD").get_global_rect().has_point(centre))
button("BACK").emit_signal("pressed")
await frames(3)
check("back disarms while paused", button("BUILD") != null and button("CONFIRM BUILD") == null)
button("BUILD").emit_signal("pressed")
await frames(3)
button("CONFIRM BUILD").emit_signal("pressed")
await frames(8)
check("ordered, view order is outlined", fill(button("VIEW ORDER")) != "58A6D9" and button("BACK") == null)
```

Then select Resource Storage: the `EJECT …` button is outlined; pressed once, `CONFIRM EJECT` has fill `FF4D4D` and a visible label ends `GONE FOR GOOD`; BACK restores it and the hold's amount is unchanged. Also check the inspector zone is still 320 px wide while armed.

- [ ] **Step 2: Run it.** Expected: FAIL, first on `back beside confirm`.
- [ ] **Step 3: Implement `ConfirmRow`.**
- [ ] **Step 4: Use it in the inspector** in place of `_actionButton`, keeping `_pendingActionCommand` and both gates' rules. BUILD / CONFIRM BUILD and `PREPARE SPACE · {price}` / CONFIRM PREPARE are two-press; ORDER BULKHEADS is plain primary; both VIEW ORDER sites are plain secondary. BACK disarms both gates.
- [ ] **Step 5: Use it in `EjectControls`.** Resting text `EJECT {quantity} {item}`, secondary. Armed `CONFIRM EJECT`, destructive, with the cost `{quantity} {item}: GONE FOR GOOD`. Remove the red font override.
- [ ] **Step 6: Run the smoke.** Expected: PASS on every line.
- [ ] **Step 7: Commit** `feat: an armed command in the inspector shows its cost and a way back`.

---

### Task 3: ASSEMBLE and a program's DELETE use the same row

**Files:**
- Modify: `dimenship/scripts/ui/focus/loadouts/LoadoutStrip.cs`, `LoadoutsFocus.cs`
- Modify: `dimenship/scripts/ui/focus/programs/FacilityEditor.cs`

**Interfaces:**
- Consumes: `ConfirmRow` from Task 2.
- Produces: `public Action? AssembleBackPressed { get; set; }` on `LoadoutStrip`, beside `AssemblePressed`. `LoadoutsFocus` answers it by disarming `_assembleGate` and calling `RefreshAssemble()`.

- [ ] **Step 1: Write the smoke.** In Robotics on Extraction Bot: ASSEMBLE has fill `58A6D9` and stands right of DETAILS; armed, BACK shows; BACK restores ASSEMBLE while paused and no order exists. In Programs, press CLONE on a built-in program: DELETE is outlined; armed, `CONFIRM DELETE` has fill `FF4D4D`; BACK keeps the program in the list.
- [ ] **Step 2: Run it.** Expected: FAIL on every line.
- [ ] **Step 3: ASSEMBLE.** The strip's action row becomes DETAILS, then the `ConfirmRow`, `ExpandFill`; drop the spacer. `AssembleState.HangarFull` is `HANGAR FULL`, primary, disabled. The refusal and the ASSEMBLING reading keep their places.
- [ ] **Step 4: DELETE.** Resting secondary, confirming destructive, no cost line, still disabled with its tooltip while a facility runs the program. BACK disarms `_delete` and redraws.
- [ ] **Step 5: Run the smoke.** Expected: PASS on every line.
- [ ] **Step 6: Commit** `feat: assembling a bot and deleting a program can be backed out of`.

---

### Task 4: An order's cancel says what it costs, and only when it costs something

**Files:**
- Modify: `src/Dimenship.Core/Presentation/OrderList.cs:91-96`
- Modify: `dimenship/scripts/ui/focus/operations/OperationsFocus.cs` (`OrderCard`, `NewCard`, `Fill`, `PressCancel`)
- Test: `tests/Dimenship.Core.Tests/Presentation/OrderProjectionsTests.cs`

**Interfaces:**
- Consumes: `ConfirmRow` from Task 2.
- Produces: `public static string? CancelCost(WorldSnapshot snapshot, ContentCatalog catalog, OrderId order)`, replacing `ArmedCancel`.

- [ ] **Step 1: Change the six `ArmedCancel` assertions**, renaming nothing else:

```csharp
Assert.That(OrderList.CancelCost(engine.Snapshot, Shipped.Catalog, order.Id), Is.EqualTo("THE RUN BEING MADE BECOMES SCRAP")); // lines 339, 426
Assert.That(OrderList.CancelCost(engine.Snapshot, Shipped.Catalog, order.Id), Is.Null);                                      // lines 349, 360, 410, 439
```

- [ ] **Step 2: Run them.** `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~OrderProjectionsTests"`. Expected: does not compile, `CancelCost` is not defined.
- [ ] **Step 3: Implement `CancelCost`** over `CancelScrapsARun`, and delete `ArmedCancel`.
- [ ] **Step 4: Run them again.** Expected: PASS.
- [ ] **Step 5: Write the smoke.** With two orders placed and the game paused: CANCEL ORDER is outlined; armed, BACK and CONFIRM CANCEL show on that card only, UP, DOWN and HOLD hide there, and CONFIRM CANCEL has fill `58A6D9`, not `FF4D4D`; BACK restores the card with both orders still listed; CONFIRM CANCEL removes one order and leaves the other's card resting.
- [ ] **Step 6: Run it.** Expected: FAIL on every line.
- [ ] **Step 7: Put a `ConfirmRow` in the card** for `CANCEL ORDER` / `CONFIRM CANCEL`, resting secondary, confirming primary, cost from `CancelCost`. `_cancelGate` and what disarms it stay as they are. Remove the red font override.
- [ ] **Step 8: Run the smoke.** Expected: PASS on every line.
- [ ] **Step 9: Commit** `feat: cancelling an order warns only when a run is lost, and never in red`.

---

### Task 5: The notes, the eye and the demo

**Files:**
- Modify: `dimenship/scripts/ui/CLAUDE.md` (the button rules, once; EJECT's words), `focus/operations/CLAUDE.md` (`CancelCost`), `focus/loadouts/CLAUDE.md` (`ApplyPrimary`, BACK)
- Modify: the spec (`Status: Built`) and this plan (`Status: Built`)

- [ ] **Step 1: Update the notes.** `grep -rn "ApplyTake\|ArmedCancel" src dimenship tests` answers nothing.
- [ ] **Step 2: Run the suites.** `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow"`. Expected: all pass.
- [ ] **Step 3: Look at it.** Run the game with a window at 1920x1080 and at 1280x720 and save a picture of the inspector (BUILD resting and armed, a pad with LAUNCH), Robotics, Operations with an armed cancel, and Programs. No text is cut, nothing overlaps, one resting main button per panel. Show the owner the pictures.
- [ ] **Step 4: Ask the owner before the rehearsal.** On a yes: `GODOT=<console exe> tools/export-demo.sh`, then `tools/rehearse.sh build/rehearsal/buttons`. Expected: `report.md` is not `INCOMPLETE`. Findings about beat times are not this change's.
- [ ] **Step 5: Put back** `layout.json` and `settings.json`.
- [ ] **Step 6: Commit** `docs: the console's button rules are written down where they apply`.
