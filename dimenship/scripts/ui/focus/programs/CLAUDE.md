# Programs — the facilities' programs, the miners', and the story missions' uploaded one

Loaded when working under `dimenship/scripts/ui/focus/programs/`.

`docs/superpowers/specs/2026-12-18-facility-programs-design.md`, Decisions 8 and 9. The rules of the screen are engine-free
and tested in `src/Dimenship.ShellModel/Programs/` (`ProgramScreen`, `ProgramEditor`, `ProgramBlocks`,
`ProgramTargets`); read their notes in `src/Dimenship.ShellModel/CLAUDE.md` before changing a press.

- **`ProgramsFocus` is a list and an editor.** `TargetList` has the targets and, under them, the programs of
  the kind picked. `FacilityEditor` (with `FacilityCanvas` and `FacilityPalette`) edits a program **the vessel runs**,
  drawn with `Ladder`, `BlockView`, `BlockDropStrip`, `SlotControl` and `PaletteEntry`, which know no model: the canvas
  hands a block its controls and answers what may be dropped on it (`BlockView.Drops`, a `BlockDrop` with its hint and
  its action). Whether a drop fits is the draft's to say (`ProgramEditor.CanInsert`, `CanMove`, `CanAsk`), never the
  canvas's, so the hint and the drop cannot differ.
- **The miners' programs are edited here, and this view speaks of what bots are for and never of one bot** (bots are individuals spec, Decision 5; bot
  equipment spec, Decision 11). Under BOTS stands each purpose some program is for (`Mining rocks`), whatever frames its bots have, beside the program a new one starts on; picked
  (`ProgramScreen.PickPurpose`), the editor shows that
  program with a bot's blocks only (`ProgramBlocks.For` over a `ProgramFor`). A program's row says who keeps it
  (`NEW BOTS, HM-K8, HM-B3`), and DELETE is off while anybody does (`ProgramScreen.Held`). RUN reads `GIVE TO ALL`: new bots and
  every bot in a hangar. **A bot that is away is sent nothing**, since the kernel would refuse it, and the line under the button says
  so, by where Robotics says it is (`KeptAway`: `HM-B3 IS AWAY · PAD 1 AND KEEPS NEAREST ROCK`). One bot alone is given another program on its card on Robotics or from its bay on the launch
  screen.
- **`Story missions` is in the list and has nothing to edit** (`docs/superpowers/specs/2026-12-19-demo-wins-mara-over-design.md`,
  Decision 1): its row says UPLOADED, it has no second list, and `UploadedMission` stands where the editor would, with
  the purpose's label and `EvidenceMission.Uploaded`, the sentence the launch screen shows too. Delete, Ctrl+Z and Ctrl+Y do
  nothing there.
- **Everything picked and every draft is the parked `ProgramScreen`'s**, because `Zone.Show` frees the view on every
  switch. It is parked for the world's lifetime, so it goes with the world it speaks of.
- **The facility canvas holds no program.** Each control and drop is one change through `ProgramScreen.Edit`, found by
  `ProgramPath`, and the canvas draws the rules that come back. It draws again only when the rules are others than the
  ones on screen, and not for a number, whose box already shows it: drawing again would take the box from under the
  hand on its arrow. `ProgramsFocus.OnSnapshot` redraws only when the programs, who runs them or the open recipes have
  changed, so a tick never takes the focus; otherwise it only moves the job's mark and sets the record's words.
- **`RECORD` under `RUN BY` is how a fighter's program has done** (`ProgramScreen.RecordLines`, words and all; hidden for a program no fight flew).
  `FacilityEditor.MarkRecord` sets it on every snapshot and never through `Redraw`, since a trip comes home while a number is being typed.
- **The line under `RUN BY` ends with the model's `TacticsNote`** for a fighter's program, after whatever else it says; a refusal alone stands there without it.
- **The right column shows BLOCKS or WORDS** (`FacilityPalette`; `docs/superpowers/specs/2026-12-31-program-words-design.md`), which one
  being `ProgramScreen.ShowsWords`. `WordList` draws `ProgramWords.For` and is never dragged from. A palette entry and a placed block say what they
  mean under the pointer (`BlockView.Means`, after the block's fault if it has one), wrapped by `ShellTheme.Tip`, since the engine's tooltip never wraps. A list says what is
  picked in it itself (`SlotList`): it stops the mouse, and the engine asks nothing behind it.
- **A target's stages are its own list, drawn under it a step in** (`docs/superpowers/specs/2026-12-21-target-picker-design.md`).
  `EmitAction` follows a `TARGET` row with `EmitBody` over `ProgramPath.Stages`, so a `WHERE` or `SORT BY` row drags,
  drops, selects and shows REMOVE as any step does, and an empty list keeps its strip. A stage lands only in a target's
  stages and nothing else lands there; every where stays above every sort, and a seventh is refused: `CanInsert` and
  `CanMove` say so, so a stage dragged into a rule's own body shows no landing. A stage's controls ask the kind of the
  target above it (`ProgramBlocks.Within`, passed to `Slots` and `With`), and picking another kind on a `TARGET` goes
  through `ProgramEditor.SetKind`, which drops the stages the new kind cannot answer in the same edit.
- **An `IF any`'s where lines stand a step further in than what it does** (`2026-12-29-fighter-programs-worth-writing-design.md`, Decision 9), and are drawn by the same
  `EmitBody`. Its kind is picked through `SetKind` too.
- **The palette is drawn again when a find or a program changes what is `NEW`** (`ProgramsFocus.SameWords`), and the canvas with it, since its lists offer the
  new words too. A number being typed as that trip lands is lost with its box, as one is when a recipe opens.
- **Where a drop lands on an `IF`:** a question dropped in the middle takes the place of the one there, near the top it
  goes before the `IF`, and near the bottom first under it. A step goes before it (top half) or first under it. `ELSE IF`
  and `ELSE` take a step first under them. A block shows REMOVE, and an `IF` its `+ ELSE IF` and `+ ELSE`, while
  selected; an `ELSE IF` and a rule show MOVE UP.
- **A rule is a name and a body** (`docs/superpowers/specs/2026-12-21-named-rules-design.md`). Its heading is its name in
  capitals; the first press selects the rule (MOVE UP, REMOVE RULE), a press on it selected lays a `LineEdit` over the
  heading (`FacilityCanvas.BeginRename`). Enter or leaving the box renames it through `ProgramEditor.RenameRule`; a name
  `ProgramCheck.RuleNameFault` refuses keeps the old one and is said in the reason line (`FacilityCanvas.Said`, cleared
  by the next change), and Escape keeps it silently. One `+ ADD RULE` adds `RULE n` at the end (`ProgramEditor.AddRule`).
  Any block of the type lands in any rule; the `EXIT` block draws as an action with no controls, and nothing lands
  below it (`CanInsert` / `CanMove`).
- **A drop on a list or a number in a block is the block's** (`BlockView.TakeDropsFrom`, by `SetDragForwarding`): those
  controls stop the mouse, so without it a stage let go on the middle of SORT BY landed nowhere.
- A filled list's landing strip is drawn only while something is dragged; an empty one always says it is empty.
- **A program with no rules shows + ADD RULE in the middle of the canvas** (`EmptyPrompt`), and the one at the right over the rules is hidden meanwhile. That one scrolls to the rule it made (`FacilityCanvas.ShowLast`), which goes to the end.
- **A list left empty is unfinished, not wrong** (`ProgramFault.IsEmptyList`): its block is outlined in `StateWarn` and the line beside APPLY reads in it, as NOT APPLIED does, while a fault written wrong is `StateFault` and is named first. APPLY waits for both. A rule outlined in red the moment + ADD RULE made it read as a mistake on the presenter's path.
- **APPLY is enabled while a number is being typed** (`SlotControl`'s `typing`), because the box gives its number when
  it loses the focus, which is the press on APPLY itself: a disabled button would swallow the first press.
- **A button here is made by `Ladder.Button`**, which lets go of the focus as it is pressed (`Ladder.OnPress`). Space pauses the game
  everywhere, and a button that kept the focus took it as a second press (another copy, or a confirmed DELETE). It still
  takes the focus first, which APPLY needs.
- **Ctrl+Z and Ctrl+Y are the program's while a number's box has nothing typed in it** (`NumberBox.Typing`), because
  pressing an arrow leaves the focus in the box and a text box keeps both keys.
- **The selection belongs to one draft.** Another program on the canvas starts with none, or DELETE would take out what
  nobody picked; the copy a first change to a built-in program makes keeps it.
