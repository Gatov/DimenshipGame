# Combat programs, reviewed from four sides: the fight has to pay before the language grows

**Date:** 2026-12-29. **Scope:** a brainstorm with the owner, on 2026-12-28 and 2026-12-29, of what a fighter's program
could be, read against the fight as built (`docs/superpowers/specs/2026-12-27-bots-fight-a-drone-swarm-design.md`) at
`64ee419`, content `0.7.0`. **The spec that follows from it:**
`docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`.

This review proposes and changes no code and no content. Every number of a fight in it is a placeholder's: the shipped
weapons, armour and drones were never tuned, so what is measured here is where the tuning starts, not a verdict on the
design of the fight.

## The short of it

- **The best program today is the shipped one with a line deleted.** Basic Fighter wins 38 fights of 50. Without
  `armour is < 30 %` it wins 50 of 50, for 9 broken parts.
- **The number of drones decides a fight, and the program does not.** Two or three drones lose to every program with
  nothing broken. Five lose 28 fights of 30, six lose none of 20.
- **Nothing is at stake.** No crew was lost in about 700 fights flown by any program that kept `this cannot fire`.
  Against four drones the plates broken cost a mean of 54 kg of metal a trip (0.60 plates at 90 kg), and such a trip
  lands 600 kg of scrap.
- **One number would end the fight.** A Rail Gun held at 75 m and not at its best range of 60 m took about a tenth of the
  damage, and a bot hovering a metre outside the ring took none.
- **So the order is: the fight's numbers and its feedback first, then two words and a second swarm, then a range to
  hold.** Snipers, bait, tank and formations are sound ideas that do not pay with two bots, one plate each and one kind
  of drone, and wait for a site that has more.
- **Six claims made during the brainstorm were checked.** Two were false, two were true only in part.

## How it was done

The owner asked for a review of the brainstorm's suggestions from four sides: simplicity, interest for the player,
flexibility, and whether a program can give a specific build or group a real advantage. One brief put the suggestions
down as a numbered list, with the claims nobody had run marked as unverified. Four reviewers, each a separate session
with one question and no sight of the others, read the brief, the fight spec, the shipped content and the kernel, and
returned a verdict on every item, three risks, three changes and what the brief got wrong.

**What was run, and by whom.** This matters for how far each number can be leaned on.

- **Run through the shipped kernel, and run again for this review:** `Dimenship.Replay trips` over copies of the content
  tree, 50 seeds for each crew, the crew being two Haulers on the basic set (Pulse Gun Mk1, standard thruster, Power Core
  Mk1, Armour Plate Mk1). The variants change one line of `programs.json` or two numbers of `strata.json`. Table A.
- **Run by one reviewer in a scratch copy of the kernel, and not run again:** seeds 1 to 300 for each row, with the
  suggested keywords emulated by C# hooks in that copy and not by the language. With the hooks off the copy gave the
  shipped results. The hooks are that reviewer's reading of what each word would do, so Tables B and C say what is
  worth building and are no measurement of it.
- **Read in the code, by a reviewer and again for this review:** every `file:line` below.
- **Inferred:** said so where it stands.

## What was reviewed

**Keywords**

| | Suggestion |
| :--- | :--- |
| K1 | A `fly` line, splitting what a bot shoots from how it flies: `fly = circle target at 15 m`, `fly = circle friend at 60 m` |
| K2 | `aims`, a tag on `enemy`: `this`, `friend`, `nobody` |
| K3 | `count of <kind> where ...`, a question that reuses a target's stages |
| K4 | `withdraw`: leave the ring and hover, asked again every tick |
| K5 | `drop target`, so a bot can pick again in a fight |
| K6 | `hit`, the share of my shot that would land on this enemy now, and `threat`, the share of its shot on me |
| K7 | `friend`, a kind, with `armour` and `distance` |
| K8 | `make`, a tag on `enemy`, once a swarm has more than one kind of drone |
| K9 | `keep distance = best`, `far` or metres |

**Enemies and roles**

| | Suggestion |
| :--- | :--- |
| E1 | Sniper drones and sniper bots: a long reach, a heavy slow shot, a slow turret, little thrust |
| E2 | Swarms that think differently: one picks the nearest, one hunts whoever shoots it, one drops a target it cannot hit |
| E3 | Bait and tank as roles with no `role` word: a role is a build and the program that bot keeps |
| E4 | Formations that come out of each bot's own rules, and no authored shapes; splash or a screen fitting to make place among friends matter |

**The loop of trying**

| | Suggestion |
| :--- | :--- |
| F1 | `SIMULATE` on a fight's field early, where today it waits for a find |
| F2 | A bill in metal: scrap landed against what REPAIR will cost, a trip and a program |
| F3 | Words as finds: a captured program or a sensor fitting brings a word |

## What was measured

### Table A: the shipped fight, by the replay tool

Two basic Haulers, 50 seeds, of which 18 grow two drones, 18 three and 14 four.

| Variant | Fights won | Of the 14 against four drones | Parts broken | Crews lost | Scrap landed, 50 trips |
| :--- | ---: | ---: | ---: | ---: | ---: |
| Basic Fighter as shipped | 38 of 50 | 2 | 0 | 0 | 14,100 kg |
| The `armour is < 30 %` line deleted | 50 of 50 | 14 | 9 | 0 | 21,900 kg |
| The same, and the site grows five or six drones | 28 of 30 against five, 0 of 20 against six | | 143 | 0 | 21,000 kg |

Two rows of the reviewer's were not run again: sorting by `strength` before `distance` won the same 38 of 50, and with
the whole Go home rule deleted against six drones a crew won 2 of 20, broke 115 parts and was lost 18 times.

**What it says.** The shipped program's caution costs it twelve fights of fourteen against four drones, and buys nothing,
since a plate that broke would have cost 90 kg of metal against 150 kg of scrap a drone. Between four drones and six the
fight goes from always won to never won, whatever the program. And the only way to lose a crew is to delete the line
that sends a bot home when its weapon breaks: the tool breaks before the thruster (fight spec, Decision 4), so a beaten
bot can always leave.

### Table B: what a build does on its circle

By the reviewer's scratch copy. Each is a Hauler with the plate. *Lands* is the share of a full shot that landed, over
the fights flown.

| Build | Mass | Acceleration, top speed | On its own circle | Its shot lands | A drone's shot lands on it |
| :--- | ---: | :--- | :--- | ---: | ---: |
| Pulse Gun, standard thruster | 2,330 kg | 8.6 m/t², 25.7 m/t | 14.7 m/t, 0.56 rad/t | 39% | 29% |
| Pulse Gun, heavy thruster | 2,620 kg | 16.8 m/t², 50.4 m/t | 21.6 m/t, 0.78 rad/t | 39% | 28% |
| Rail Gun, standard thruster | 2,430 kg | 8.2 m/t², 24.7 m/t | about 20 m/t, 0.33 rad/t | 23% | 24% |
| Rail Gun, heavy thruster | 2,720 kg | 16.2 m/t², 48.5 m/t | 31 m/t, 0.50 rad/t | 14% | 15% |

**What it says.** A bot's own circling is what spoils its aim: the Rail Gun turns at 0.09 rad a tick and its bot crosses
at 0.33 to 0.50. More thrust makes a Rail Gun worse, 23% to 14%, and does nothing for a Pulse Gun. The mass of the plate
costs nothing that could be measured. The shots were fired nearer than the best range: a Pulse Gun's at a mean of 21 m
and not 25, the drones' at 24 m and not 30.

### Table C: what a word would be worth

By the reviewer's scratch copy, with the words emulated. Two bots of one build unless said. The bracket is the fights
against four drones.

| Program | Fights won | Plates broken a trip | Damage taken a trip |
| :--- | ---: | ---: | ---: |
| Pulse Gun, Basic Fighter | 74% (17%) | 0.00 | 278 |
| Pulse Gun, armour line deleted | 100% | 0.19 (0.60) | 257 |
| Pulse Gun, leaves while aimed at and armour under 30% | 100% | 0.04 (0.13) | 273 |
| The same, under 50% | 97% | 0.33 (1.03) | 331 |
| Rail Gun at 60 m, its best range | 99% | 0.51 | 347 |
| Rail Gun held at 75 m | 100% | 0.00 | 36 |
| One Rail Gun hovering 1 m outside the ring | 100% | 0 | 0 |
| Pulse Gun and a Rail Gun at 75 m | 100% | 0.37 (1.00) | 267, all of it on the Pulse Gun's bot |
| A wingman that waits for its leader | 100% | 0.49 (1.00) | 334 |

Other rows the reviewer reported: a Pulse Gun at 8 m lands 47% and takes 202; a Pulse Gun at 75 m wins nothing; a Rail
Gun at 8 m wins 73% and breaks 0.88 plates; a Rail Gun with the heavy thruster at 100 m wins 68%; picking again every
tick by the best `hit` lands 43% and breaks 0.24 plates, more than not picking again.

**What it says.**

- **Leaving while aimed at, and coming back, is the one gain a crew makes together.** It keeps every win and breaks a
  fifth of the plates. The threshold matters: 50% is worse than never leaving.
- **A range to hold belongs to a build.** 75 m is right for a Rail Gun and loses every fight on a Pulse Gun. That is the
  quality the owner asked for. It is also, on these numbers, the whole answer, which is the fault below.
- **Roles did not pay.** Tank, bait and entry order each measured worse than both bots fighting alike. With one plate
  each and a fitting that is whole or broken, damage spread over two plates breaks neither, and damage gathered on one
  breaks it.
- **Sorting targets changed nothing**, by `strength` or by `hit`: the drones of a swarm are alike.

## The claims that were checked

| | The claim, as made in the brainstorm | Found |
| :--- | :--- | :--- |
| C1 | The first bot across the ring takes the whole swarm and holds it, so the faster build tanks by accident | **False.** The drones all opened on one bot in 20 fights of 50 and split in 30. A bot 3 to 5 ticks ahead took 58% and 41% of the damage. A drone does keep its target while it sees it (`FieldTrip.Swarm.cs:29`), and why the hold lapses is inferred: two that circle each other drift out of the ring |
| C2 | With a word for distance, a Rail Gun could shoot from where no drone sees it | **True, and worse.** The ring and the Rail Gun's far range are both 110 m (`strata.json:58`, `fittings.json:108`), and a drone sees only the ring (`FieldTrip.Swarm.cs:57`) |
| C3 | The angle a gun must follow grows as a circle shrinks, though a tighter circle is slower | **True**, run: 0.22 rad a tick at 100 m, 0.56 at 25 m, 0.87 at 8 m |
| C4 | The long gun lands about 20% at 100 m | **True of the range share alone**, (110 − 100) / (110 − 60). What lands is 22% with the standard thruster and 5% with the heavy one. The gun is the Rail Gun Mk1; the brainstorm called it a lance, and no such weapon ships |
| C5 | Against `guard` a player's sniper is never in danger | **False inside the ring.** `guard` picks the weakest it sees. A Rail Gun alone took 387, and beside a Pulse Gun it took 32% of the damage |
| C6 | A pair where one leaves at low armour and the other leaves when aimed at stalls | **True.** Against four drones it runs to the work limit, wins nothing and breaks 1.09 plates |

## The four reviews

**Simplicity.** A fighter's palette is eleven blocks, two kinds and four properties. K1 to K9 together about double it.
The reviewer's set adds two lines, one question and one property: `aims`; `if any <kind>` with `where` lines and no
count; `drop target`; and a range written as a line of the pick, in percent of the best range, kept and dropped with the
target. It cut the `fly` line as a third form of sentence that needs a second thing kept, cut `withdraw`, `hit`,
`threat` and `friend`, and would unlock words for a vessel and never for a fitting. Its first risk: the language is not
stateless, since the engine keeps a held target and a flight begun, so each new verb must say whether it is kept.

**Interest.** This reviewer ran Table A. A thing is worth programming, it held, when the best action changes during the
fight, the bot can read why, and the player can see afterwards that the change made the difference. Today none of the
three is so. It put F1 and F2 before any word, asked for each shot's two shares and each drone's aim in the replay, and
for a simulation flown over many swarms, since a trip meets two, three or four drones and one result credits no line.
It would ship each word with the enemy that asks for it, by one test: no one program is best against every shipped
swarm. It found the tank, the bait and the wingman as plain as the owner found the sniper: the pair is the unit worth
programming, not the role.

**Flexibility.** This reviewer tried ten tactics in the suggested words. Focus and spread are written today with
`locks`. A leash, a bait that does not shoot and "retreat when we are outnumbered" were written only by a trick, and
"shoot whoever aims at my weakest friend" and a wingman among three were not written at all, since no word names one
friend. It would keep `fly` and widen it into a second slot beside `target`, with `return`, `withdraw` and a range as
its values, and give a rule a way to read the target it holds. It warned that three words are tied to this site: the
ring, a circle in open space, and distance in a straight line. A station has walls.

**Advantage.** This reviewer ran Tables B and C. Its verdict is the review's: gear and the number of drones decide, the
one crew gain is leaving while aimed at, and a range to hold is decisive for one build and a trap on another. It would
retune before any range word, raise the stakes, and leave roles and formations until a site takes three bots or a swarm
has two kinds of drone.

## Where they disagreed, and what is held

| Item | Simplicity | Interest | Flexibility | Advantage | Held |
| :--- | :--- | :--- | :--- | :--- | :--- |
| K1, K9: a range, or a `fly` line | Range as a line of the pick; cut `fly` | One word | A second slot, widened | One word, after a retune | **Range on the pick, after the retune.** The gain measured is all in the distance to the target. A second slot waits for something to fly round |
| K2 `aims` | Keep | After the replay shows it | Change: cannot say which friend | Keep, with K3 and K4 | **Keep.** Which friend waits for a third bot |
| K3 a question over a kind | `if any`, no count | Keep the count | Count against a count | Keep | **`if any` first.** A count is the "decline at N" answer, which solves a site once |
| K4 `withdraw` | Cut: ask the flight home every tick | Change: it flaps | A value of `fly` | Keep | **No word.** The flight home is asked every tick at a swarm, which gives the gain measured |
| K5 `drop target` | Keep | Only with unlike enemies | Keep, and read the held target | Cut: measured worse | **Not yet.** Nothing shipped rewards picking again |
| K6 `hit`, `threat` | Cut | In the replay first | Keep, the most portable | Cut | **In the replay, not the language** |
| K7 `friend`, E3, E4 | Cut for now | The pair is the unit | Change: needs a name for one friend | Cut for now | **Later**, with a third bot |
| K8 `make`, E1 snipers | Keep, with the second drone | Keep, first | A swarm has one program and one drone | Cut until retuned | **Later.** A swarm of two makes needs a program for each (`SwarmRules.cs:37`) |
| E2 unlike swarms | Keep | Keep, first | Keep | Keep | **Keep, first** |
| F1, F2 | Keep | Before any word | No view | Keep | **First** |
| F3 words as finds | A vessel's, never a fitting's | A sensor's, yes | Unreadable after a refit | No view | **A vessel's**, if at all |

Two disagreements are worth more than their row.

**The `fly` line.** Flexibility is right that one slot for shooting and one for flying is the even form, and that a
range, a retreat and a station would all be its values. Simplicity is right that it is a third sentence form and a
second kept thing, in a language #129 is about to make smaller. What decides it is the measurement: the only flying that
paid was a distance to the target. So the range goes on the pick now, and the second slot is the first thing to look at
when a bot has something other than its target to fly round, which is the day a site takes three bots or has walls.

**Whether `aims` undoes the unlike swarms.** Interest warned that one program that reacts to who is aimed at fits every
swarm, which is the opposite of what E2 is for. Advantage measured `aims` as the only crew gain. Both stand, and the
test settles it: a second swarm ships only if the program best against `guard` is not best against it.

## What the brief got wrong

- **`return to craft` does not end a bot's part in a trip.** A docked bot is free and is asked every tick
  (`FieldTrip.Units.cs:77`, `FieldTrip.cs:107`), and flies out again when a target line is reached. What is a
  commitment is the flight: a bot in a `Fly` leg is not asked until it arrives. The case made for `withdraw` stood on
  the first reading.
- **The language is not stateless.** `target =` does not replace a target that is held (`FieldTrip.Units.cs:303`), and
  the engine keeps a flight begun. Rules have no memory of their own, which is a different thing.
- **A retreat on a fact that clears is a retreat that undoes itself.** A drone drops a bot it no longer sees
  (`FieldTrip.Swarm.cs:29`), so a bot that leaves because it is aimed at stops being aimed at, and goes back in. Only a
  fact that does not recover in a trip, such as armour or cargo, holds. This is what makes the measured form, "aimed at
  and armour under 30%", a to-and-fro that sheds the swarm's aim, and what makes the same rule on armour alone a bot
  that hovers until the work limit, since a trip ends only when every bot is docked or down (`FieldTrip.cs:114`).
- **A stage that asks a property a candidate lacks leaves the candidate out** (`TargetPicker.cs:36`), and a program is
  for a purpose and not for a build. A word that a sensor fitting brought would, on a bot without the sensor, pick
  nothing and keep the bot aboard.
- **A flight to scrap and a load are never asked** (`FieldTrip.Units.cs:77`), so "gather only while nobody aims at me"
  cannot be written with any of the words suggested.
- **A shot is fired only by a bot that is engaged** (`FieldTrip.Fight.cs:31`), and a shot records its damage and not its
  two shares (`BotOutcome.cs:27`), so the replay cannot yet say why a shot did little.
- **The Simulation refuses a field with a swarm** (`PastFields.cs:109`), by Decision 17 of the fight spec. F1 reverses a
  decision, and is not a small addition.

## What follows

The spec named at the head of this document takes the rulings above and puts them in order: what a fight must cost and
show first, then `aims`, `if any`, the flight home asked every tick and a second swarm, then a range on the pick. It
lists what waits, and what would bring each thing back. Every decision in it that reverses one of the fight spec's is
marked, and is the owner's to make.

**Not looked at here:** the station and the wreck beyond what the flexibility reviewer said of them, any tuning, the
block editor's drawing of a new question, and the story. Nothing was seen in the running game.
