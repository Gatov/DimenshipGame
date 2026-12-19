# Programs — the facilities' programs, and the Evidence Bot's preview

Loaded when working under `dimenship/scripts/ui/focus/programs/`.

`docs/superpowers/specs/2026-12-18-facility-programs-design.md`, Decisions 8 and 9. The rules of the screen are engine-free
and tested in `src/Dimenship.ShellModel/Programs/` (`ProgramScreen`, `ProgramEditor`, `ProgramBlocks`,
`ProgramTargets`); read their notes in `src/Dimenship.ShellModel/CLAUDE.md` before changing a press.

- **`ProgramsFocus` is a list and one of two editors.** `TargetList` has the targets and, under them, the programs of
  the kind picked. `FacilityEditor` (with `FacilityCanvas` and `FacilityPalette`) edits a program **the vessel runs**;
  `MissionEditor` (with `RuleCanvas` and `BlockPalette`) is the Evidence Bot's preview. Both are drawn with `Ladder`,
  `BlockView`, `BlockDropStrip`, `SlotControl` and `PaletteEntry`, which know neither model: a canvas hands a block its
  controls and answers what may be dropped on it (`BlockView.Drops`, a `BlockDrop` with its hint and its action).
- **Everything picked and every draft is `ShellContext.ProgramScreen`'s**, because `Zone.Show` frees the view on every
  switch. `ShellRoot.ClearParkedSession` drops it with the world it speaks of.
- **The facility canvas holds no program.** Each control and drop is one change through `ProgramScreen.Edit`, found by
  `ProgramPath`, and the canvas draws the rules that come back. It draws again only when the rules are others than the
  ones on screen, and not for a number, whose box already shows it: drawing again would take the box from under the
  hand on its arrow. `ProgramsFocus.OnSnapshot` redraws only when the programs, who runs them or the open recipes have
  changed, so a tick never takes the focus; otherwise it only moves the job's mark.
- **Where a drop lands on an `IF`:** a question dropped in the middle takes the place of the one there, near the top it
  goes before the `IF`, and near the bottom first under it. A step goes before it (top half) or first under it. `ELSE IF`
  and `ELSE` take a step first under them. A block shows REMOVE, and an `IF` its `+ ELSE IF` and `+ ELSE`, while
  selected; an `ELSE IF` and a rule show MOVE UP.
- A filled list's landing strip is drawn only while something is dragged; an empty one always says it is empty.
- **APPLY is enabled while a number is being typed** (`SlotControl`'s `typing`), because the box gives its number when
  it loses the focus, which is the press on APPLY itself: a disabled button would swallow the first press.
- **A button here is wired through `Ladder.OnPress`**, which lets go of the focus as it is pressed. Space pauses the game
  everywhere, and a button that kept the focus took it as a second press (another copy, or a confirmed DELETE). It still
  takes the focus first, which APPLY needs.
- **Ctrl+Z and Ctrl+Y are the program's while a number's box has nothing typed in it** (`NumberBox.Typing`), because
  pressing an arrow leaves the focus in the box and a text box keeps both keys.
- **The selection belongs to one draft.** Another program on the canvas starts with none, or DELETE would take out what
  nobody picked; the copy a first change to a built-in program makes keeps it.

## The Evidence Bot's preview

The kernel does not know this program. The bot's trip to the corridor is judged by it (`CorridorWatch` in ShellModel),
nothing else reads it and nothing about it is saved. Its mutable model (`ProgramModel`) stays in the Godot assembly on
purpose: bots get programs the kernel runs in stage 2, and they must not be built on this. It speaks the **general
mission vocabulary** (`docs/superpowers/specs/2026-12-15-general-mission-vocabulary-design.md`: a condition reads an
instrument, an action operates a capability, neither names an actor of the scenario) in six blocks: conditions *CONTACT*
(`[Nearest/Farthest] [Hostile/Resource/Objective/Cover/Crew] distance [comparison] [n] m`) and *SELF* (`holds
[Recording] [comparison] [n]`), actions *TARGET* and *MOVE TOWARD* (selector and class), *HOLD POSITION* (still, fittings
paused, while its rule holds) and *RETURN TO CRAFT*. There is no *Record*: the Evidence Collector records whatever the
bot targets. **Every slot shown is read by `CorridorWatch` and changes the outcome when it should**, so a verb or reading
it cannot honour (FOR seconds, RELEASE, EXCLUDE, `locks`) is not offered. `SlotSpec.DefaultId` gives each block its own
defaults, and the options come from `CorridorWatch`'s lists, their ids the neutral enums' names.

**Corridor Watch** is the bot's one program: `TARGET nearest objective` (priority 10) and `IF SELF holds Recording at
least 1 THEN RETURN TO CRAFT` (priority 50). `MissionDraftBridge` is the one place a draft and a `MissionProgram` are
converted, finding each slot by the kind the block's spec declares and never by position, and it refuses a program
holding an `Other`, because that has no block to come back as. The player's edits are parked on `ShellContext.Programs`.
`PendingProgramKey` is how the demo opens it, which picks the Evidence Bot, and `SelectedProgramKey` is its key exactly
while the bot is picked, which is how the director learns it is open; a presenter's jump sets it, so the view opens on
the program the jump placed.

The preset reads no hostile, so the drone spots the bot recording at the corner on its first trip. The authored fix is
one new rule, `IF CONTACT nearest hostile distance less than 25 m THEN HOLD POSITION` (+ ADD NEW RULE, CONTACT on its
EVERY TICK, HOLD POSITION in its body, every slot at its default); its priority does not matter, because the hold and the
target are different channels. It is not the owner's camouflage card, because the Evidence Bot carries no camouflage
fitting (the vocabulary spec's Decision 5). The Spotted trace says who saw the bot, from how far, where and doing what,
and adds "No rule fired on a hostile." only when no rule's hostile reading held. **The autopilot finds its controls by
these captions** (`dimenship/scripts/rehearsal/`): `+ ADD NEW RULE`, `EVERY TICK`, `EMPTY`, `CONDITIONS`, `ACTIONS`,
`Contact Distance`, `Hold Position`.
