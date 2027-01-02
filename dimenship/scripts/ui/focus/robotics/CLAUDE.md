# Robotics: the roster, a bot's card and its sockets

Loaded when working under `dimenship/scripts/ui/focus/robotics/`.

`docs/superpowers/specs/2026-12-25-bot-equipment-and-robotics-design.md`, Decision 10. The rules of the screen are engine-free
and tested in `src/Dimenship.ShellModel/Robotics/`; read their notes in `src/Dimenship.ShellModel/CLAUDE.md` before changing a press.

- **The view decides nothing.** Every word, refusal and button state is `RoboticsScreen`'s, parked with the world. A rule that
  is missing goes there or in `RoboticsRows.cs`, where a test reaches it.
- **Two debts to the model** (`RoboticsFocus`). A press that changed the world is followed at once by
  `See(ShellContext.Snapshot())` (`Send`), or the screen goes on offering what was just ordered. `OnUnmount` calls `Back()`,
  because a closed screen is shown no snapshots and an armed order would outlive a trip.
- **NEW BOT has the middle of the screen while there is nothing yet** (`RoboticsScreen.NothingYet`: no bot, no order, no draft; `EmptyPrompt`),
  and the right of the roster's head at any other time, never both.
- **CREATE COPY and COPY FROM are two things.** CREATE COPY makes the draft a new bot like the one on the card, and asks first where that loses a design the player changed (`RoboticsScreen.CreateCopy`). COPY FROM plans a refit of the bot on the card to another's fittings (`CopyFrom`), and lists a bot on the other frame switched off, since a refit never changes the frame. On a draft COPY FROM makes it a copy, frame and program too, and takes any bot.
- **Highlighting a fitting is not a press.** It is `SocketSidePanel`'s alone, since every press the model hears of disarms the
  order. For the same reason a box already picked is not picked again.
- **No control is freed in its own handler.** Rows are filled in place and remade only when their number changes
  (`ShellTheme.Rows`), and a take is deferred, because it remakes the list. A menu answers from what it offered as it
  opened, never from the list as it stands by then.
- **Space is the pause.** Whatever keeps the focus here leaves it alone (`LeavesSpace`), and buttons let go of the focus as
  they are pressed (`Ladder.Button`, `Ladder.OnPress`).
- **Boxes stand where the sidecar puts them and are never moved.** `BotArtTests` holds every frame's boxes clear of each other
  from `BotArt.SmallestStage` up, and the stage's minimum size is that same constant. No test measures a font, so `BotStage`
  logs a warning when a box stands taller than `StageGeometry.BoxHeight`.
- **A broken part is coloured by `SocketBox.Broken`, never by its words.** REPAIR stands beside the one button only while the strip says it can
  (`CanRepair`), and it plans, so it needs no second press.
- **A new frame needs** a drawing, and a second if it takes camouflage (below), a sidecar with every socket on an `r=10` port, and a glyph. `BotArt.Glyph` answers
  `<frame>.svg` by itself; the hauler's is by its tool, and a bot with camouflage is `lamp.svg` whatever its frame.
- **A frame is drawn bare, and one that takes camouflage as a lamp once that is in it**: `<frame>_frame.svg` has no plate on it and its works on show, and
  `<frame>_frame.camouflaged.svg` is the closed bowl it passes for. Two whole drawings, since line art hides nothing and the works would show through a
  shell laid over them, and **one sidecar for both**, so their ports are at the same places and no box moves as the camouflage goes in. Nothing of the
  disguise belongs in the bare one: a Surveyor drawn as the lamp from the start left the fitting nothing to change. `BotArt.Picture` chooses, off the build;
  the stage draws the path its card names (`BotCard.Picture`) and asks no fitting.
- **A tool is drawn apart from the frames**, in `assets/loadouts/tools/<fitting>.svg`, on 480x320 with its mount at (240, 160) and forward to the right, and
  `MountedArt` puts it on a frame's `tool` port. A new tool needs that file besides its box's picture. A frame draws nothing on its port, or every bot wears it.
  `BotArt.Picture` names a bot's drawing with its tool as one path, which the card, the launch screen and the demo's briefings all load.
- **The strip is pinned under the scrolled card, and its button hangs from the strip's foot** (`BotCardView`, `CardStripView`).
  In the scroll it would be out of sight at a large UI scale, and hung from the top it would move as the arming press takes a
  refusal away. The strip's notes wrap, so what an ordered refit changes is drawn whole, however many sockets it names.
- **The side panel is lent, never registered** (`ShellActions.SideLent` / `SideReclaimed`), so no saved layout names it.
