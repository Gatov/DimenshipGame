# Bot Equipment and the Robotics Screen

Date: 2026-12-25
Status: Built, 2026-12-25 (`docs/reviews/2026-12-25-bot-equipment-and-robotics-build-report.md`). The owner agreed its contents in conversation on 2026-12-25 ("nothing is wrong, write the design") and asked
for it to be planned. The calls its author made alone are listed at the end, for the owner to check. Decision 9 was amended
the same day, on the owner's word: a refit is held or cancelled only while its bot is in the hangar.

## Goal

A bot becomes a frame with sockets, each holding one fitting, and the player decides what goes in them. Robotics becomes
the screen where the player sees every bot, builds a new one from a frame or from a copy, and plans the swaps for one
visit to a factory.

This is the second of the three projects of GDD §5.13, and it takes in the Robotics screen the first left unbuilt. The
third, a Launch Pad's queue of missions, is designed after this is built.

## Why

The owner, 2026-12-25: "have 2 different mining bots, one has a large cargo and a bit slower, and programmed to take on
large rocks, the other is speedy with smaller cargo that flies around and collects smaller rocks." The first project gave
each bot a name and a program of its own. Every bot of a kind is still built alike, so the two miners differ only in what
they are told. This project gives them a different build.

And of what a frame is: "the frame is not necessarily a miner. We could potentially equip it with a different tool and
make it gas collector or space combat drone (in future)". So a bot's purpose comes from its tool, and nothing in the game
may go on assuming that a kind of bot is a kind of work.

## Source material

- The owner, 2026-12-25, in order:
  - Robotics lets the player "select and modify existing bot by changing the program or to swap equipment (old is
    scrapped and converted to matter mix for now, new is produced and put into the bot. The bot should be sent to the
    factory through the lines for the modifications and then back to hangar after this is done, so, it's more efficient to
    redo several parts at once".
  - The layout: the list with a detail card, with "a small icon (the one we use in mission animation)" on each row, and on
    the card "something like the design we have now, with slot boxes pointing to the bot's parts".
  - "new bot is using the same screen. We should be able to select the frame and fill it with equipment or make a copy of
    existing bot design and update it (or keep)". A copy starts on the original's program.
  - "The player won't be able to change the program if bot exists and is not in the hangar".
  - "Changing frame for an existing bot is not allowed, but you can copy design and change the frame for a new bot, this
    might result in dropping equipment (no such slot on a new frame) or empty slots or unfunctional bot. It's ok, we will
    add special player tools to simulate, tune and debug later."
  - "For the frame we use on miner we could also add a thrusters slot. Adding a volume to the frame, we could vary how much
    left for cargo and how fast it moves".
  - "add button 'Auto Fit' which asks the purpose and fits the equipment for this (one basic set for now, but we can change
    it to some other logic later). The supported purposes are mining rocks and the current story missions."
  - The demo keeps its camera fitted by hand.
  - After the plan was written: "Probably we shouldn't let refitting a bot that is not in a hangar. That would be easier for
    the moment, right?", and then yes to the rule that a refit is held or cancelled only while its bot is in the hangar.
- `docs/design/game-design.md` §5.13 (the direction), §5.10 (equipment and salvage; this project stands in for its
  salvage with Scrap, as §5.13 says).
- `docs/superpowers/specs/2026-12-25-bots-are-individuals-design.md`, built: the roster, the name, the program a bot
  keeps, a launch naming its bots.
- `docs/superpowers/specs/2026-08-21-bot-composition-design.md` and `2026-08-20-recycling-refit-and-construction-design.md`,
  both drafts never built. This document keeps their words (**frame**, **socket**, **fitting**), their rule that a robot
  **names a socket and never numbers it**, their power budget checked as one comparison, and their refusal to model energy
  in the field or wear on a part. It replaces them on three points, each the owner's: the bot travels to the factory and
  its sockets are not storages; an old part leaves as Scrap and not through a recipe run backwards; and a bot that cannot
  do its work is allowed to be built and launched.
- `dimenship/scripts/ui/focus/loadouts/` (the frozen mock): its two frames, its drawings and sidecars, and the numbers in
  `LoadoutCatalog.cs`, which the game has never read.

## What is there today

- A bot is a roster entry (`Bot`: id, kind, serial, name, program, and a hangar or a mission) beside one unit of its item
  in the hangar's stock. Its kind is an item, `extraction_bot` or `evidence_bot`, and the item carries everything the bot
  can do: `mining` (carries, cuts per tick, thrust, turn ticks), `targets` and `letters`.
- A site requires a bot item, a program is `for` a bot item, and a launch refuses a bot whose item the site does not take.
- A new bot is one run of a recipe (`assemble_extraction_bot`, `assemble_evidence_bot`). The finished unit is sent home to
  the hangar as stock and enrolled there. Nothing can move a bot out of a hangar but a launch: every hangar line runs from
  a factory to the hangar.
- Robotics is a concept mock. Its fittings and their numbers live in the Godot assembly, and the only thing it does to
  the world is place the recipe's order (ASSEMBLE). One rule of it reaches play: the Evidence Bot cannot be ordered until
  its camera is in (`CameraFit`).
- A trip is worked out from the bot's kind read off the roster as it is now, and not as it was when the trip left.

## Non-goals

- Sensor and defense fittings. Their sockets stay on the frames and read `NOTHING TO FIT YET`.
- Any purpose but mining rocks and the story's evidence trip. No gas, salvage or combat tool, site or program.
- Damage, wear, repair, and scrapping a whole bot.
- Saved designs. A design exists only as a bot, or as the draft on the screen.
- A Launch Pad's queue, and the Waiting and Grounded states of a mission (the third project). Until then a launch that
  names a bot at a factory is refused as one that names a bot on a trip is.
- Tools for the player to simulate, tune or debug a design (the owner: later).
- Tuning. Every number here is preliminary. The plan tests that the rules hold, and measures and proposes nothing.

## Anti-goals

- **A second engine.** No socket storages, no part moving on a line by itself, no energy worked out tick by tick in the
  field, no state on one part. A bot's build is a short list of ids on its roster entry.
- **A purpose hidden in a frame.** No code may ask what a bot is for by its frame or its item. It asks the tool.
- **Ready-made variants.** The game ships frames, fittings and one basic set a purpose. It ships no second miner.
- **A demo that plays differently.** The two bots the demo builds cost what they cost today, take as long, and fly as
  they fly today (Decision 12).
- **A history that changes.** A trip already flown reads the same after its bot is refitted (Decision 7).

## Approaches

1. **Each bot's roster entry lists what is in each socket, and a refit is one order at a factory.** Chosen. It builds on
   the roster, keeps a bot one unit of stock on the lines as today, and adds one new kind of job.
2. **Each socket is a small storage and each part an item that moves on the lines** (the August drafts). The player would
   see a part in transit. It needs a storage for every socket of every bot, makes a part into stock that can pile up, which
   GDD §5.10 forbids, and has the parts travel to the bot where the owner has the bot travel to the factory.
3. **Every design is its own bot item with its own recipe**, as the two kinds are today. It works for a few designs
   written in content and cannot express one the player composes.

## Decisions

### 1. Frames, sockets, fittings and purposes are content

- A **frame** is what a bot item is. The two bot items become the two frames, the **Hauler** and the **Surveyor**, and
  their ids say so (`hauler`, `surveyor`; the plan chooses the exact ids and renames in a task of its own). A frame has a
  label, a letter for names (`H`, `S`), a **volume**, a **mass**, a baseline **power**, what it costs and the work and
  the energy it takes to build, and an ordered list of **sockets**, each a name and a kind. Every frame takes one place in
  a hangar.
- Socket kinds are tool, thruster, power, sensor and defense. The Hauler has one of each. The Surveyor has the same five.
  There is no cargo socket: the hold is what the fittings leave (Decision 3).
- A **fitting** goes in one kind of socket. It has a label, a volume, a mass, a power figure (a core supplies, anything
  else draws), a cost, and the work and the energy it takes to fit. The energy is a figure of its own, as a recipe's is,
  and is not worked out from the work. A **tool** also names its purpose and how fast it cuts. A **thruster**
  also has its force and its turn time.
- A **purpose** is the work a tool does: `mining` (label `Mining rocks`, letter `M`) and `evidence` (label
  `Story missions`, letter `E`). A purpose carries what a bot item carries today for its work: the targets its programs
  may name. For each frame it can be built on, it has one **basic set**: a fitting for each socket it fills.
- The fittings that ship are the ones that do something: the Mining Laser Mk1 and the High-Res Evidence Camera, three
  thrusters of different size, and the three power cores of the mock. No sensor or defense fitting ships.
- All of it is loaded by the content loader, in the catalog. Nothing of it stays in the Godot assembly.

*Why a frame is the bot item:* stock on a line and in a hangar is counted by item, and the roster is held to that count.
Keeping one item a frame keeps that rule as it is.

### 2. A bot's build is on its roster entry

A bot records its frame and, for every socket its frame declares, the fitting in it or nothing. Sockets are named, never
numbered. The build is saved. It changes only when a refit finishes (Decision 9).

### 3. What a bot can do is worked out from its build

One pure reading in the kernel answers, for a frame and what is fitted, everything a bot can do. Nothing stores the
answers.

- **Hold:** the frame's volume less the volume of every fitting. Volume is counted in the load it would hold, so the
  hold is that remainder with no factor.
- **Mass:** the frame's and every fitting's. The load is not counted (Call 1).
- **Acceleration:** the thruster's force over the mass, a quotient rounded down. No thruster, or a quotient of nothing,
  and the bot cannot fly.
- **Turn time:** the thruster's own.
- **Cutting:** the tool's.
- **Power:** the frame's baseline and the cores' supply, less what the other fittings draw. Less than nothing is short.
- **Purpose:** the tool's, or none.

**The one hard limit is volume.** Fittings whose volumes come to more than the frame's cannot be fitted, in a new bot or
a refit, and the refusal gives both numbers. A fitting can also go only in a socket of its kind.

**A bot that cannot do its work is allowed to be built** (the owner). The reading says why, in this order: no tool,
short of power, and at a field also no thruster and no hold. Robotics shows it, and an order for it asks a second press
under that reason (Decision 8). What a launch does with such a bot is Decision 6: a bot with no tool for the site is
never taken, and one that has the tool and cannot use it is taken by a field.

### 4. A site and a program are for a purpose

- A site names the purpose it takes and how many bots, where it required a bot item. A launch refuses a bot whose tool
  has another purpose, or no tool, naming the bot. The bots a mission withdraws from the hangar are one unit of each
  named bot's own frame, so a crew may mix frames.
- A program is `for` a purpose where it was for a bot item, and its targets are checked against the purpose's.
  `nearest_rock` is for `mining`. The program a new bot starts on is set for each purpose.
- A bot whose purpose has programs always keeps one of them. A bot with no tool, or with the camera, keeps none.

### 5. A name is made from the frame and the first tool

As built, with the letters now read off the bot: `BotDesignation.For` takes the frame's letter and the letter of the
purpose of the tool the bot is first built with, or the frame's letter alone when it is built without a tool. The count
that never goes back is kept for each pair of letters. A refit never renames a bot.

Robotics gains the control the first project left out: the name on a bot's card can be typed over, which sends
`RenameBot`, and a refusal is shown beside it.

### 6. A launch, and a bot that cannot work

- The launch screen's picker lists the free bots whose tool has the site's purpose, by name. A bot with no tool, or a
  tool of another purpose, is not listed, and a launch that names one is refused (Decision 4).
- **A field takes a bot that has the tool and cannot work.** The picker lists it with its reason under its name. It
  stays in its bay for the whole trip, and the report says so by name and reason (`HM-K8 STAYED ABOARD: NO THRUSTER`).
  A trip whose bots all stay aboard is its two flights and no work, as a crew that never leaves its bays is today.
- **A timed site refuses a bot that cannot work**, by name and reason (`SE-K8 is short of power.`), and the picker shows
  it greyed with that reason. A timed site has no report to say it in, its feed is one authored recording, and the
  story's next plate rises when the trip is home: a trip that filmed nothing must not be able to happen (Call 11).
- A timed site's recording shows the Evidence Bot's rig whatever frame carries the camera.
- The estimate on the launch screen reads each bay's own bot.

### 7. A mission keeps what its bots carried

A mission records, for each bot it flies, the bot's frame and fittings as it left, beside the copy of its program. A trip
under way, a finished trip's report and a replay are worked out from that record and never from the roster. Without it, a
refit would change what a past trip is said to have done, because a trip's run is worked out again whenever it is read.

### 8. A new bot is one order for a design

- A **design** is a frame, a fitting or nothing for each of its sockets, and a program or none. The order for a new bot
  names a design. It is one job in one factory, ranked, held and cancelled as any order is, and it books its material as
  any task does.
- What the job takes is worked out from the catalog each time it is asked: the frame's cost and every fitting's, and the
  sums of their work and of their energy. The order stores the design and no cost.
- **A factory is set up for a frame.** Building a bot of a frame and refitting one share that setup, so two Hauler jobs
  in a row change nothing over, and a job of another frame, or a recipe, after it is a changeover, as each new kind of
  bot is today. Nothing is made as a part first: GDD §5.10 allows no spare
  parts, and "an order plans no parts" is kept by there being none.
- It is refused for a design that breaks the hard limit, for a fitting in the wrong kind of socket, and, as today, when
  the hangar has no place.
- When the job is done the unit is sent home as today. When a whole unit of that frame stands in the hangar, the bot is
  enrolled with the design of the oldest finished order still owed one there, and named then (Decision 5). Its program
  is the design's when that program still exists and is for the bot's purpose, and otherwise the one set for new bots of
  its purpose.
- The two bot recipes go. `RecipeOrder` no longer answers for a bot.
- **A bot a scenario starts with** names its frame and either a purpose, whose basic set it takes, or its fittings. A
  hangar seeded with bot stock that names no design is refused by the loader.

### 9. A refit is one order, and the bot travels

- The order names a bot and the build it is to have. It is accepted only while the bot is in a hangar and has no other
  refit ordered, only for a build that differs from the bot's and keeps the hard limit, and only where a built line runs
  from the bot's hangar to a factory that can also send it home. Its frame is the bot's: the frame of a bot that exists
  never changes.
- It is one job in one factory. It takes the bot and the material of the fittings that go in, and the work of fitting
  them. A socket that is emptied and not filled costs nothing but the visit.
- **From the order until its load, the bot is set aside.** It stays in the hangar and cannot be launched
  (`HM-K8 is waiting for its refit.`). Cancelling the order frees it at once. Its program can still be changed, since it is
  in the hangar. *Why not leave it free until the factory calls:* a room never skips its first job, so a refit whose bot
  had flown away would stop the whole factory.
- **When the factory loads the job, the bot leaves its hangar** with the material, as one unit of its frame on the line.
  Each hangar line gains its opposite direction for this. From then until it is home the bot is **at the factory**: in no
  hangar, on no mission, still holding its hangar place, and refused by a launch as a bot on a trip is.
- **When the job is done** the bot has its new build, at once and whole. Each fitting that came out leaves as Scrap, as
  heavy as the material it was built from, by the way a cancelled run's Scrap leaves today. The unit goes home on the
  line, and the bot is in its hangar again when a whole unit stands there.
- **A bot whose tool changed purpose** keeps its program if the program is for the new purpose, and otherwise takes the
  program set for new bots of that purpose, or none.
- **A refit can be held or cancelled only while its bot is in the hangar.** Once the factory has loaded the job, a hold and a
  cancel are each refused (`HM-K8 has left for its refit, which can no longer be cancelled.`), the refit finishes, and the
  bot comes home changed. *Why:* the owner chose the simpler rule for now. No bot turns back
  half way, travels twice for one order, or stands in a factory whose job has let go of it. The material is loaded with
  the bot, so what can still delay it is power. Turning a bot back can be added later.
  As built, the refusal is about the bot's newest refit. Units of a frame are alike, so an older order may still wait for its own
  after another has brought its bot home; that order may be held or cancelled, and nothing is lost.
- **Hold** before the load keeps the bot set aside, and only a cancel frees it. A held order books no material, as any held
  order; the bot is the one thing it keeps, because a refit released while its bot was away would stop the factory.
- **Cancel** before the load frees the bot at once and costs nothing.

*Why Scrap, and why by what the part was built from:* the owner chose Scrap for now, and Scrap recycles at a loss, so a
part made and taken out again never gives back more than went in (GDD §5.10's conservation rule).

### 10. The Robotics screen

It replaces the mock. Its panel id and its place on the rail stay as they are, and the folder
`dimenship/scripts/ui/focus/loadouts/` is retired with what only it used. What every row, word and command is comes from
a model in `Dimenship.ShellModel`, tested there; the Godot views draw what they are handed.

```
┌ ROBOTICS ────────────┬──────────────────────────────────────────────┐
│ ▸ HM-K8   IN HANGAR  │ HM-K8   HAULER · MINING ROCKS      IN HANGAR │
│   HM-B3   AWAY PAD 1 │ PROGRAM  Skip taken rocks  [CHANGE]          │
│   SE-K8   IN HANGAR  │ RECORD   12 TRIPS · 28,400 kg                │
│   NEW     BEING BUILT│                                              │
│                      │  [POWER  Core Mk1]──╮      ╭──[TOOL  Laser]  │
│ 3 OF 6   [NEW BOT]   │                  (frame drawing)             │
│                      │  [THRUSTER Std]──╯    │    ╰──[SENSOR  —  ]  │
│                      │               [DEFENSE  —  ]                 │
│                      │ SPACE 800 / 2,400 · HOLD 1,600 kg · POWER +170│
│                      │ PLANNED REFIT · 1 CHANGE   [CLEAR] [SEND …]  │
└──────────────────────┴──────────────────────────────────────────────┘
```

- **The roster**, on the left, lists every bot in roster order: a small glyph of its frame (the mission animation's),
  its name, and where it is: `IN HANGAR`, `AWAY · PAD 1`, `WAITING FOR REFIT`, `AT FACTORY`. Under them come the bots on
  order, which have no name yet: `NEW · BEING BUILT`, with the order's own progress words. At the foot are the hangar's
  count and NEW BOT.
- **The card**, on the right, is the bot picked. Its head is the name (which can be typed over, Decision 5), the frame,
  the purpose, and where it is. Then its program with CHANGE, which is offered only while the bot is in a hangar and
  says why otherwise, and its record: trips flown and kilograms landed, worked out from the trips the world keeps.
- **The frame's drawing** takes the middle of the card, with a box for each socket joined by a line to the part it sits
  in: the stage, boxes and leader lines the mock and the launch screen draw with today, placed by the sidecar beside
  each frame's drawing. A box shows its socket's kind and its fitting, or `EMPTY`, or `NOTHING TO FIT YET` for a kind
  with no fitting. A box whose content differs from the bot's own is marked `PLANNED` (or `CHANGED` on a new bot).
  **The drawing shows the tool that is in its box** (the owner, 2026-12-28): the collector's cone is part of the mining
  laser and not of the Hauler, so a bot refitted with a gun is drawn with the gun. Other fittings show in their boxes only.
- **Pressing a box** picks its socket. The side zone, lent as today, then lists the fittings that go there, and for the
  one highlighted what it would do to this bot: the readings below, now and with it. Taking one changes the draft and
  nothing in the world.
- **The readings** under the drawing: space used and the frame's volume, the hold that leaves, power, mass, and what
  the bot does with them (carries, cuts, acceleration). A reason the bot cannot work is shown here in the warning colour.
- **AUTO FIT** asks the purpose, offering the ones with a basic set for this frame, and puts that set in the boxes. On a
  bot that exists it plans the swaps that would bring the bot to the set. Any box can be changed after it.
- **A bot that exists** gathers its changes as a planned refit. The strip names how many, what they take, what is short,
  and that the parts taken out leave as Scrap. SEND TO FACTORY, then CONFIRM SEND, places the order; CLEAR drops the
  plan. Nothing can be planned for a bot that is not in a hangar, and the strip says where it is. A bot whose refit is
  ordered shows the order's card, where it is held or cancelled until the bot leaves the hangar.
- **NEW BOT** adds a draft at the foot of the roster and opens it on the card. Its first row is the frames and, under
  them, `COPY OF` with every bot the player has, wherever it is. A frame starts with every box empty. A copy starts with
  the bot's frame, fittings and program. Choosing another frame for a copy keeps each fitting whose socket the new frame
  also has by that name and kind, drops the rest, and the strip names what was dropped. The strip shows the cost and what
  is short as the mock's does today, then ASSEMBLE and CONFIRM ASSEMBLE, or HANGAR FULL. A draft of a bot that cannot
  work shows its reason under CONFIRM ASSEMBLE and can still be ordered. DISCARD drops the draft. One draft is kept at
  a time, and it is the session's, not the save's.

### 11. The other screens

- **The launch screen:** Decision 6. A bay's picture is its bot's frame.
- **The programs view:** its BOTS rows are one a purpose that has programs, and the Evidence Bot's uploaded mission as
  today. GIVE TO ALL gives a program to every bot of that purpose at home.
- **The hangar's card** and the Missions panel are unchanged: they show names.
- **A field's scene** draws every bot with the miner's glyph, whatever its frame (Call 6).

### 12. The demo

- **Its numbers do not move.** The Hauler with the mining basic set costs, in material, work and energy, what
  `assemble_extraction_bot` does today, holds 1,600 kg, cuts 200 kg a tick, accelerates at what the Extraction Bot's
  thrust is today and turns in 4 ticks. The Surveyor with the camera alone costs what `assemble_evidence_bot` does, and
  the Surveyor's baseline power runs the camera with no core, so the demo's Evidence Bot is one fitting by hand. The
  content is written to these sums, and a named test holds each. A checkpoint whose tick still moves is reported, not
  tuned.
- **Its presses change, in three beats.** The first miner: NEW BOT, the Hauler, AUTO FIT, Mining rocks, ASSEMBLE. The
  Evidence Bot: NEW BOT, the Surveyor, the tool box, the High-Res Evidence Camera, ASSEMBLE; its objective *The camera
  is fitted* reads the draft and then the bot. The second miner: NEW BOT, COPY OF the first, ASSEMBLE (Call 7).
- `CameraFit` and its parked socket go. Nothing blocks ASSEMBLE for want of a camera; the objective keeps the beat.
- Objectives that counted a bot item in the hangar read the roster by purpose.
- The hints, the rehearsal sheet, the autopilot and the checkpoints follow.

### 13. The save

Version 17; 16 and older are refused. It gains each bot's frame and fittings, a bot's refit, each mission's record of
what its bots carried, and what an unfinished order for a design or a refit names. It refuses, by path, whatever play
could not have left: a fitting in a socket of another kind or one the frame lacks, a frame that is not the bot's item, a
build over its volume, a bot at a factory with no refit under way, a held refit whose bot is not in the hangar, a refit naming no bot of the roster, and a hangar
whose units and bots owed do not agree with the orders that owe them.

## Tests and tools

- The kernel's witnesses keep working by their own sums: random play also orders designs and refits, holds and cancels
  them at every stage, which must be refused exactly when a refit's bot has left the hangar, and checks after every tick that the roster, the hangars' stock and the units on the lines agree, and that
  no material appears.
- The replay tool's unfinished vessel and its scripts order a bot by frame and purpose.
- Every loader rule has its test against the loader, one thing broken at a time.

## Documents

GDD §5.13 (amended with this document), §5.10's note that Scrap stands in for salvage, §10's row on robots, and the
glossary; `docs/design/programming.md` (a program is for a purpose); the kernel's, the content's, the shell model's and
the shell's `CLAUDE.md` files, with a new one beside the Robotics views and the loadouts one removed; the two August
drafts each gain a note at their head naming what replaced them; `docs/publisher-demo-rehearsal-sheet.md`.

## How we know it works

1. From one frame the player builds two miners, one with a large thruster and one with a small, and the first flies
   faster and carries less. Each keeps its own program, and a trip's report tells them apart.
2. AUTO FIT, Mining rocks, on an empty Hauler gives the miner the demo builds, and it flies as the Extraction Bot does
   today.
3. A copy of a bot is built with that bot's fittings and starts on its program. Moved to the other frame, it keeps what
   has a socket there and the screen names what it lost.
4. A planned refit of two changes is one order. The bot leaves the hangar when the factory loads, cannot be launched
   from the order on, comes home with both changes, and the parts taken out arrive in storage as Scrap.
5. A refit cancelled while its bot is in the hangar frees the bot at once, unchanged. After that a hold and a cancel are
   refused by the bot's name, and the bot comes home with its new build. No bot is ever lost.
6. A trip flown before a refit reads the same after it.
7. Fittings larger than the frame are refused. A bot with no thruster is built, launched to a field, and stays aboard
   with a line that says why. A camera bot short of power is refused by the corridor, by name.
8. A save taken at any moment of a refit loads and plays on to the same bytes as a world never saved.
9. The demo plays through by its new presses with no checkpoint's tick moved, or with each one that moved reported.

## Left to the planner

- The ids and file layout of the new content, and the units of volume, mass, force and power.
- The numbers of every fitting but the sums Decision 12 fixes.
- How a job that is no recipe is stored and booked, and how a room's load calls a bot from a hangar.
- The order of work. A suggestion: content and the reading of Decision 3 with every bot on its basic set and behaviour
  as today; then the mission's record; then the design order; then the refit; then the screen; then the demo.
- The drawings: a connector for the thruster on each frame's drawing and sidecar, the Hauler's cargo connector removed,
  three thruster pictures in the style of the fittings there are, and a small glyph for the Surveyor.
- The words of each refusal, in the player's terms, where this document gives none.

## Calls to check

The author's own, each cheap to change before the plan is built.

1. **The load does not slow a bot.** Mass is the frame and the fittings. Counting the load would be truer, and would
   change the time of every mining trip, the demo's included.
2. **Turn time is the thruster's**, and mass does not enter it.
3. **The Surveyor has a thruster socket too**, so either frame can be made into a miner.
4. **A refit's bot is set aside from the moment of the order**, not from the moment the factory is ready for it.
5. **Scrap from a part is as heavy as the material it was built from**, components included by their piece weight.
6. **Every bot at a field is drawn with the miner's glyph.**
7. **The demo's second miner is built as a copy of the first**, to show the copy.
8. **Nothing stops ASSEMBLE for a bot that cannot work**, the Evidence Bot without its camera included. It asks its
   second press under the reason.
9. **A scenario's starting bot names a purpose or its fittings**, and bare bot stock in a hangar is refused.
10. **Only one draft of a new bot is kept**, and it is lost with the session.
11. **A timed site refuses a bot that cannot work**, where a field takes it. The owner allowed a bot that does not work
    to be built; this keeps the story's trip from being flown by one.
12. **A held refit keeps its bot set aside.** The player gets the bot back by cancelling, which a held refit always allows,
    since its bot has not left.
13. **A factory is set up for a frame**, so the demo's three bots each pay the changeover they pay today.
