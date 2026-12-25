# Bots Are Individuals

Date: 2026-12-25
Status: Approved by the owner, 2026-12-25. Step 1 is built (`docs/reviews/2026-12-25-bots-are-individuals-build-report.md`). It is built in two steps of the owner's order of work: step 1 is everything here but
the Robotics roster screen (`docs/superpowers/plans/2026-12-25-bots-are-individuals.md`); the screen is step 3, built after its
layout is settled with the owner by mock-ups. Step 3 is built, with a bot's equipment (`docs/superpowers/specs/2026-12-25-bot-equipment-and-robotics-design.md`).

## Goal

Every bot becomes one machine with a name of its own and a program it keeps. A launch names the bots that fly, and Robotics
gains the screen where the player sees their bots, picks one and gives it another program.

This is the first of three projects (GDD §5.13). The second lets the player swap a bot's equipment at a factory, which is
where two miners of different build come from. The third gives a Launch Pad a queue of missions and a program that
launches by a past mission as its template. Each is designed after the one before is built, and nothing of the second or
third is built here.

## Why

The owner's example of where this leads, 2026-12-25: "have 2 different mining bots, one has a large cargo and a bit slower,
and programmed to take on large rocks, the other is speedy with smaller cargo that flies around and collects smaller
rocks." And of who makes them: "It's up to the player to make miners with different purposes."

Today that cannot begin. A bot is a count of one item in the hangar, so two miners are the same miner twice, and a program
belongs to a launch and not to a bot. This project gives the player the first half, two miners told apart and each on a
program of its own, and the roster that the equipment and the queue are then built on.

## Source material

- The owner, 2026-12-25, in order:
  - "No bot building from need. Let's limit Need for just storage. When user puts a mission, he selects specific bots."
  - "individual bots. Maybe we could even give them code names ... that has a first letter as purpose (from tool?) and then
    something to look cool". Then: "M3-K7 style names, and agreed on the order."
  - "the bot keeps its program. the program is named and two bots can share it."
  - On the two miner designs an earlier draft of this document shipped: "why have you already made two new miners? It's up
    to the player to make miners with different purposes. what i told you was just an example."
  - "a bot should have already a program assigned. We will need to redo robotics interface. Robotics interface will allow
    us to select and modify existing bot by changing the program or to swap equipment". Then, to the order of three
    projects: "that order is right."
- `docs/design/game-design.md` §5.13, which holds all of this as settled.
- `docs/superpowers/specs/2026-12-20-mining-bot-programs-design.md` (a bot's program, and Decision 7 for the launch
  default) and `2026-12-13-launch-holoscreen-design.md` (the bays and their picker).
- The tasks-book-their-material spec (`2026-12-25`), whose rule that need is about storage this keeps.

## What is there today

- **A bot is stock.** `extraction_bot` and `evidence_bot` are items flagged `bot`, 1,000 milli-units each. The hangar is a
  storage that holds six. A bot rides the Hangar Line at 500 a tick, so it arrives in two halves.
- **A launch takes a count.** `LaunchExpedition(Dock, Site, Bots = 1, Programs, Bays)` withdraws the site's `requires`
  times the count from the hangar. A `Mission` records a `Manifest` of item amounts, a `Crew` of whole program copies and
  the `Bays` flown. Nothing says which bot flew.
- **A program belongs to a launch.** `WorldState.LaunchPrograms` is one default per bot item, and each bay picks its
  program on the launch screen.
- **The kernel has no robot.** `Robot`, `RobotLedger` and their ids were removed on 2026-12-24 (#108), since nothing read
  them.
- **Robotics is a frozen concept mock** (#109): a loadout composer with two recipe-bound presets and one command,
  ASSEMBLE. The demo's Evidence Bot beat fits a camera in it before assembling.

## Non-goals

- Equipment, swapping it, the trip to a factory, Scrap from an old part. The second project.
- A pad's queue of missions, a `launch` line, a past mission as a template, Waiting and Grounded. The third project.
- New kinds or designs of bot. The game ships no ready-made variants.
- Untying a site or a program from the bot item it names. Equipment decides what a tool is.
- Replacing the composer a new bot is ordered from. It stays as it is until equipment is real.
- Losing, damaging, repairing or scrapping a bot. Every bot lives for the rest of the campaign.
- Renaming a bot, grouping bots, and any wear a bot gathers.

## Anti-goals

It has failed, even if it runs, when:

- The roster and the hangar's stock disagree about how many bots are home.
- A bot's name changes during a campaign without a content edit, or two bots share one.
- A bot of a kind that has programs is ever without one.
- Editing a program changes a trip already under way.
- The demo no longer plays through, or its rehearsal is no longer clean.

## Approaches

1. **A roster beside the hangar's count** (chosen). The hangar stays a storage that counts bots, so the Hangar Line, the
   six places, the room held for bots coming home and the planner's hangar check all work as built. The world gains a
   roster of bots. The cost is two records that must agree, held by a check on load and a test.
2. **The roster replaces the count.** The hangar stops being a storage. One source of truth, but the line that carries a
   bot in, capacity, reservations, the launch checks, the planner's check and the hangar card are all rewritten, and a bot
   sent to a factory for new equipment, as the second project has it, travels the lines as stock anyway.
3. **Every bot its own item.** Rejected: storage holds interchangeable goods, and the refit design refused per-instance
   stock.

The owner discussed the first and did not pick another; it is listed under *Calls to check*.

## Decisions

### 1. The roster

`WorldState` gains the roster: for every bot an id, its kind (the item), its serial within the kind, the program it keeps,
and where it is, in a named hangar or on a named mission.

- **A bot is enrolled when a whole one stands in a hangar**: after transport in the tick, for each hangar and each kind in
  declaration order, while the hangar's whole bots of the kind outnumber the roster's there. On the factory floor and the
  line a bot is still unnamed stock. A world seeded with bots in a hangar enrols them at seeding.
- **A launch and a landing move the stock and the roster together.** A cancel puts the same bots back.
- **The rule that holds it:** for every hangar and kind, the roster's bots there are the whole bots of its stock. A save
  that breaks it is refused as drift, and random play checks it after every tick.
- Enrolment order is the roster's order, and ids come from a counter. Nothing sorts it.

An `EventCode` is appended for an enrolment, with the bot as its subject, so the log can say `M3-K7 JOINED THE HANGAR`.

### 2. A name is made once, and the player may change it

*The owner, 2026-12-25, after the approval. The draft worked a name out from the kind's letter and a serial every time it
was shown, and stored nothing; names written `M3-K7` elsewhere in this document are of that draft and read as examples.*

A new bot's name is the letter of its frame, the letter of its tool as first built, a dash, and two characters that rhyme
when read aloud: `HM-K8`, then `HM-B3`, `HM-Q2`. `BotDesignation` (`src/Dimenship.Core/Content/BotDesignation.cs`) holds the
rule and its reasons: sixteen rhyming pairs first, then every other pair of a letter and a digit, then longer names, with
`I` and `O` used like any other letter. Until frames and tools exist in the game the two letters are written in content
beside the bot item: `HM` for the Extraction Bot, `SE` for the Evidence Bot.

The name is given when the bot is enrolled, from the kind's serial, passing over a name some bot already has. It is kept on
the bot and saved, and it never changes by itself, whatever is fitted later. `RenameBot(bot, name)` gives a bot the name the
player typed, at any time and wherever the bot is, since a name is no part of the machine. It is refused, changing nothing,
for a name `BotDesignation.Check` faults and for one another bot has (`BotDesignation.Same`, which ignores capitals),
because a refusal and a report name a bot. Nothing on a screen sends it until the Robotics screen is built.

*Why stored:* a name the player may type is theirs, as a program's label is, and a name worked out again from the
equipment would change under the player at every refit.

### 3. A bot keeps its program

- **A bot always has one.** At enrolment it takes the program set for new bots of its kind, which is today's launch
  default under a truer name. A kind no program is for, the Evidence Bot, keeps none and flies its uploaded mission.
- `SetBotProgram(bot, program)` gives a bot another program for its kind. It is instant and takes no trip, and it is
  refused unless the bot is in a hangar (`M3-K7 is not in the hangar.`): a bot that is away keeps what it left with until
  it is home (the owner, 2026-12-25, after the approval; the draft said wherever the bot is). Giving a program to every
  bot of a kind reaches the bots at home and new ones, and a bot that is away keeps its own, which the screen says.
- A program some bot keeps cannot be deleted; the refusal names a bot. Deleting the new-bots program clears that setting,
  as deleting a launch default does today.
- A launch copies each bot's program into the mission, as today, so a trip under way flies what it left with.

### 4. A launch names its bots

`LaunchExpedition(Dock, Site, Bots, Bays)`, where `Bots` is one bot id for each bay flown. `Programs` is gone: a bay flies
its bot's program.

It is refused, before anything changes, when a bot is not in this pad's hangar, is named twice, or is not of the kind the
site asks for; and as today for the count, the bays, a closed site, a busy pad and the hold's room. A refusal names the
bot: `M3-K7 is not in the hangar.`

A `Mission` records its bots, one a bay.

### 5. What the player sees

- **Robotics.** A new screen, the roster. It lists the bots by name with where each is, and the one picked shows its card:

  ```
  ROBOTICS                                              [+ NEW BOT]
  M3-K7   Extraction Bot   IN HANGAR         ┌ M3-K7 · EXTRACTION BOT ────────────┐
  M1-B4   Extraction Bot   AWAY · PAD 1      │ IN HANGAR                          │
  E2-T9   Evidence Bot     IN HANGAR         │ PROGRAM  Skip Taken Rocks [CHANGE] │
                                             │ 12 TRIPS · 28,400 kg LANDED        │
                                             └────────────────────────────────────┘
  ```

  CHANGE lists the programs for the bot's kind. `+ NEW BOT` opens the composer that is Robotics today, unchanged, and a
  bot ordered there appears in the roster when it reaches the hangar. The card's last line is worked out in the shell model
  from the trips the world keeps, when a card is shown. Nothing is saved for it.
- **The hangar.** Its card lists bots by name.
- **The launch screen.** A bay's picker lists the free bots of the site's kind by name. The bay's subline shows the bot's
  program, and choosing another there gives it to the bot at once. A bay starts on the bot that last flew it to a site of
  this kind, when that bot is home, and otherwise on the first free one in roster order; the crew's size is remembered as
  today.
- **The programs view** speaks of a kind, and Robotics of one bot. Under BOTS the rows stay one a kind. A program's row
  says who keeps it (`NEW BOTS, M3-K7, M1-B4`). RUN on a bot program gives it to every bot of the kind and to new ones. A
  shipped program edited there is copied, as today, and every bot that kept the original, and new bots, take the copy.
- **Trips.** The Missions panel, the replay, a trip's report and the event log name a bot (`M3-K7 FOUND ITS ROCK GONE`)
  where they said `BOT 2`.

### 6. The save

Version 16; 15 and older are refused. It gains the roster and the serial counters, and a mission's bots. The launch
defaults are saved as the new-bots programs. The demo's checkpoints are recorded again.

### 7. The demo

Every beat keeps its presses: the miners lesson still edits the Extraction Bot's program on the programs view, and both
miners take the copy by Decision 5. What changes:

- The lesson's objectives ask that every miner aboard keeps a program the player wrote, and that a trip flies two bays on
  it, where they asked about the launch default.
- Three sentences on the glass are reworded to speak of the miners keeping a program and not of a launch default. The
  wording is the builder's, in the demo's voice, and is listed for the owner in the build report.

## Tests and tools

- The replay tool's unfinished vessel launches the first free bots of the site's kind, in roster order.
- `RandomPlayer` launches by bot, and random play checks the roster against the hangar after every tick.

## Documents

GDD §5.13 and its glossary (the first part built); `docs/design/programming.md`; `docs/design/mission-monitor.md` where it
says `BOT n`; `docs/publisher-demo-rehearsal-sheet.md`; the nested `CLAUDE.md` of the kernel, the shell model, the launch
screen, the programs view, the demo and the rehearsal, and a new one beside the Robotics screen; and a dated note on the
mining bot programs spec that its launch default is now what a new bot starts on.

## How we know it works

1. Two Extraction Bots built one after the other get two names, and a save and load keeps both.
2. Two miners go to the Rift in one crew, each on its own program, and the report says what each did by name.
3. A bot's program cannot be changed while it is away. Changed at home, its next trip flies the new one, and editing a
   program that a bot away keeps changes nothing of the trip under way.
4. A program a bot keeps cannot be deleted, and the refusal names the bot.
5. A launch naming a bot that is away, or one of the wrong kind, is refused and changes nothing.
6. Random play at five seeds a vessel never finds the roster and the hangar apart, nor a miner without a program.
7. A version 15 save is refused, and the demo's thirteen checkpoints load.
8. The demo plays through, and the rehearsal of the exported build is clean.

## Left to the builder

- The fixed rule from a serial to its three characters, and the form of a name once a kind's short names run out.
- Whether a `Mission` keeps its `Manifest` beside its bots or works it out; if kept, a save check holds them equal.
- Nothing of the Robotics screen's layout: the sketch in Decision 5 is a placeholder, and the owner settles the layout by
  mock-ups before the screen is built.
- The reworded sentences of the demo.

## Calls to check

Mine, not the owner's words:

1. The roster beside the hangar's count (*Approaches*).
2. The letter is written beside each kind of bot for now, and all of `3-K7` comes from the serial. *Replaced by the owner, 2026-12-25: Decision 2
   as it now stands.*
3. A bot is named when it reaches the hangar, not when the factory finishes it.
4. Giving a bot another program is instant and needs no trip. *Corrected by the owner, 2026-12-25: only while the bot is
   in the hangar.*
5. **The composer stays as the way to order a new bot.** I said the frozen mock would go in this project. It stays, because
   the demo fits the Evidence Bot's camera in it, and replacing it means designing equipment, which is the second project.
6. The programs view speaks of a kind and Robotics of one bot; RUN on the programs view gives a program to every bot of
   the kind.
7. A shipped program edited on the programs view moves every bot that kept it to the copy, so the demo's lesson keeps its
   presses.
8. The service record (trips, kilograms landed) on a bot's card.
9. A bay starts on the bot that last flew it, else the first free one.
10. Deleting the new-bots program clears the setting, while a program a bot keeps cannot be deleted.
