# One Glass for Every Directive, and Copies of a Bot: Design

Date: 2027-01-02
Status: Built, from the owner's answers of the same day.
For: the story's briefings, the Robotics screen and the Programs screen.

## Goal

Three things a player stumbled on. Each directive's glass came up at its own size and place. NEW BOT and + ADD RULE stood small at the foot of their
screens. And a directive asked for a copy of a bot, which could be made only from a row that appears after NEW BOT, by a name that does not say what
the bot is for.

## Source material

- The owner: "It is okay to have 2 possible formats - 1 for smaller images, 1 for wider images. The size and location of the popup should be the same
  for both formats"; the buttons as "a normal button on the right side"; the empty screen's "a little less obnoxious"; "give a 'create copy' option
  for every robot" and "a dropdown for copies, similar to the one for presets".
- `2026-12-25-bot-equipment-and-robotics-design.md`, Decision 10.

## Decisions

1. **A directive's glass is sized by the window alone** (`BriefingGlass.Size`): 16:9, at most 1200 wide, centred on the window. The centre view was
   its frame before, and changes with the console and the side column. Both layouts stay, a wide drawing across the glass and any other beside the
   orders. Words that need more room scroll, and the commands do not scroll with them. Plates, chats and the launch screen are left as they are.
2. **The commands that add stand at the top right of what they add to**: NEW BOT in the roster's head, + ADD RULE over the rules, + NEW PROGRAM over
   the programs. Outlined, at the usual size. On an empty view the one command is a main command of the usual size, no longer larger.
3. **CREATE COPY is on every bot's card**, wherever the bot is. It starts a new bot with the same frame, fittings and program. A second press is asked
   for only where it would lose a design the player has changed.
4. **COPY FROM stands beside AUTO FIT on every card.** On a draft it makes the draft a copy of any bot, frame, fittings and program, and replaces the
   row of COPY OF buttons, which did the same. On a bot it plans a refit to another's fittings. It plans and orders nothing, as AUTO FIT does, and leaves the program. A bot on
   the other frame is listed and cannot be chosen: a factory never changes a frame, and a partial copy would not be what was asked for. One with a
   part the story keeps back is not listed.
5. **A bot to copy is named with its purpose** (`HF-K8 · FIGHTING DRONES`), and the hints of the two directives that ask for a copy use CREATE COPY.
6. **A bot the launch screen cannot send, in its hangar list or a bay's picker, is under a dark veil, with the reason over it** (the owner: it looked "almost the same as the
   non-greyed out ones"). The reason is the brightest thing on its card, since it is what the player can act on.
