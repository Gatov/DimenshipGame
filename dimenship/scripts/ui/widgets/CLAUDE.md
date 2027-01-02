# Controls more than one view draws with

Loaded when working under `dimenship/scripts/ui/widgets/`. **Look here before writing a small control**, and move one here as a second
view comes to need it: a control left in the feature that made it first is one the next view does not find and writes again. A
control here is handed what it draws and knows no view. How a view uses one is in that view's notes.

- `IconSlot` is every flat icon, tinted from the palette, with its space kept whether or not the file is there. `SetGlyph` shows a mission
  glyph the same way, for a bot or the craft on a card of the base graph.
- `SvgRaster` is the only caller of Godot's SVG loader, which crashes on malformed text (`src/Dimenship.Shell/CLAUDE.md`, `SvgSource`).
- `FittingBox`, `PickerRow`, `LeaderLayer` and `LineArtThumb` draw a frame's sockets or a craft's bays: the box, a row
  of its picker, the lines that lead to it and the thumbnail.
- `CardVeil` is the dark over a card of a bot that cannot go, under its reason: the launch screen's hangar and the bay picker's rows.
- `ArtEntry` is what a library made of a drawing's sidecar, a frame's, the craft's or a scene's: the places, or the warnings that withhold them.
- `Ladder` and `LadderIndent` draw a program's nesting. A button that must not keep the focus is made by `Ladder.Button`, or wired through
  `Ladder.OnPress`, since Space pauses the game and would press a focused button too. A name typed again in its own place, a program's
  and a bot's, is `Ladder.WireRename`, `BeginRename` and `EndRename`.
- `ChoiceButtons` is a small button for each of a few choices, the one there now drawn pressed: a new bot's frame, and BLOCKS or WORDS beside a program.
- `EmptyPrompt` is the middle of a view with nothing in it yet: a note over the one command that fills it, a main command of the usual size (Robotics' NEW BOT, a program's
  + ADD RULE). The view hides its other one meanwhile, and both have the same words, which the hints and the autopilot name.
- `BusyChartView` draws sixty bars of ten seconds: the computer's `BusyChart`, on its card and in the inspector, and a facility's own work and changeovers on its card, handed as the kernel's `WorkBar`s. It is drawn again only when the bars moved.
