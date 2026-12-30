# A Fighter's Program Is Worth Writing: Design

Date: 2026-12-29
Status: **Draft, started 2026-12-29. Not approved; Decisions 4 and 5 are built** (2026-12-30, `docs/superpowers/plans/2026-12-30-fight-replay-and-bill.md`,
issue #146), **and nothing else of it is.** It was started at the owner's request
after a brainstorm on 2026-12-28 and 2026-12-29 and the review of it,
`docs/reviews/2026-12-29-combat-programs-review.md`. Every decision below is a proposal of the session that wrote this,
marked **my call**, until the owner rules on it. Four of them reverse a decision of
`2026-12-27-bots-fight-a-drone-swarm-design.md` and say so. The questions under *For the owner to settle* come first.

## Summary

**What this is for.** A fight is won today by what the bots carry and by how many drones the seed grew. The owner asked
what a fighter's program could look like so that writing one is useful and rewarding. This document says what has to
change for that to be true, and in what order.

**What the review found.** Four reviewers looked at the brainstorm's ideas for simplicity, for the player's interest, for
flexibility, and for whether a program can give a build or a crew a real advantage. Two of them flew fights through the
kernel. The finding that matters most is not about words at all:

- The best program today is the shipped Basic Fighter with one line deleted. As shipped it wins 38 fights of 50. Without
  its `armour is < 30 %` line it wins all 50, for nine broken parts.
- Two or three drones lose to any program. Six drones beat every program. The draw decides, and the player's rules do not.
- No crew was lost in about 700 fights, and a broken plate costs less metal than one drone's scrap brings. Caution never
  pays, so there is nothing for a retreat rule to weigh.
- One trick would win everything. In a reviewer's test copy of the kernel, a Rail Gun held 15 m beyond its best range
  took a tenth of the damage, and a bot just outside the drones' ring took none.
- The player cannot run an experiment. `SIMULATE` is closed for fights, and one trip against two, three or four drones
  proves nothing about a changed line.

**What is proposed, in order.**

1. **Make the fight worth a program.** Drones see whoever is fighting them, so nothing is shot from safety. The
   numbers are tuned until a retreat is sometimes right and sometimes wrong.
2. **Let the player find out.** A fight's replay shows what each shot lost to range and to the gun's turning, and whom
   each drone aimed at. The report ends with a bill: scrap landed against what the repair will cost. `SIMULATE` opens on
   a fought field and flies a crew against twenty swarms, not one.
3. **Add two words and a second enemy.** `aims` says whom a drone is aiming at. `if any enemy where ...` asks a question
   about the field. A bot flying home is asked its program on every tick, so it can turn back; no new verb is needed for
   "give ground and come back", which was the one tactic that measured as a gain for a crew. A second swarm, which
   hunts whoever shoots it, ships with them, because only an enemy that behaves differently makes a different program
   the right one.
4. **Add a range to hold**, as a line of the target pick. It is the one word measured to belong to a build: right for a
   Rail Gun, fatal on a Pulse Gun. It comes after step 1, or it is the trick above.

**What waits.** Sniper drones and bots, bait and tank, formations, and words for friends. They are sound ideas, and the
measurements say why they do not pay yet: with two bots, one plate each and one kind of drone, spreading damage beats
gathering it, and there is nobody to form up with. Each is listed under *Later* with what would bring it back.

**What success looks like.** No single program is best against every swarm that ships, and a program written for a
build beats Basic Fighter on that build by a margin the player can read in the bill.

**What needs the owner.** Seven questions, below. Four of them undo a decision already made: opening `SIMULATE` on
fights, letting a retreat be called off, letting drones see past their ring, and whether the shipped program should
keep a line that loses it fights. Until they are answered this is a draft and no ticket is opened.

## For the owner to settle

1. **What should a fight be able to cost?** Today nothing is lost. The choices are numbers alone (a plate that costs more
   than a drone's scrap, drones that hit harder), dents that are kept between trips (the fight spec's *Later*), or drones
   that can down a bot before its weapon breaks. Proposed: numbers first, and a new rule only if tuning cannot do it
   (Decision 3).
2. **Does Basic Fighter keep its `armour is < 30 %` line?** It loses twelve fights of fourteen against four drones. It is
   also the first thing a player would find and fix, which is a good first lesson if the tuning makes the line right
   somewhere. Proposed: keep it, and tune until it is right against the larger swarms.
3. **May `SIMULATE` open on a fought field now?** The fight spec's Decision 17 keeps it for a find. Proposed: open it,
   and keep the drones' reasons as the find (Decision 6).
4. **May a retreat be called off?** The fight spec's Decision 11 makes it a commitment. Proposed: a flight home is asked
   every tick at a swarm (Decision 10).
5. **May a drone see a bot outside its ring?** The fight spec's Decision 10 says it sees nothing there. Proposed: it sees
   any bot that is fighting a drone of its swarm (Decision 2).
6. **Where does the second swarm live?** A second site, or the lost ship growing either swarm by its seed. Proposed: a
   second site, since a site names one swarm and what the player learns about a site should stay true (Decision 12).
7. **Are the new words there from the start, or found?** Proposed: there from the start in a scenario without story
   locks, and opened by the fight's flag where there are locks, as the fight's other words are (Decision 14).

## Goal

A player who writes a program for a fighter gets something for it that the build alone would not give, can find out
what, and has a reason to write a different program for another build and another enemy.

It is reached in two parts. The fight is changed so that a program's choices have a price and a reward, and the player
is given the means to see both. Then the language gains the fewest words that buy a tactic the fight rewards, each with
the enemy that asks for it.

## Source material

The owner, in the conversation this came from:

- "Let's brainstorm what programs for combat bots may look like to make it useful and rewarding to work on programms."
- "We will probably need to introduce new keywords."
- "Potentially we could add sniper drones that stay on a long range and sacrifice mobility for range and precision, so,
  controlling flying pattern. Also, we could introduce bait/tank role, and make formations if it fits programming."
- On a sniper: "Not sure programming a sniper drones is challenging, it's pretty much stay far and pick target by
  priority."
- On whether that meant the player's sniper or the enemy's: "Both. But programming challenge is for player of course."
- On the review: perspectives "including simplicity, interesting for player, flexibility and ability to write programs
  that really give advantage to a specific build or group."

`docs/reviews/2026-12-29-combat-programs-review.md` holds the suggestions as they were reviewed, the measurements, the
four reviews and what was held. Its tables are cited here as Table A, B and C.

Related documents: `2026-12-27-bots-fight-a-drone-swarm-design.md` (the fight; Decisions 10, 11, 13 and 17, and its
*Later*), `2026-12-27-trip-simulation-and-analysis-design.md` (the Simulation, the lanes and the reasons),
`2026-12-28-central-computing-micro-cores-design.md` (what a simulation needs free), `2026-12-21-target-picker-design.md`
(stages), `2026-12-21-named-rules-design.md` (how rules run), `docs/design/programming.md` §1.2 and §3.3 (presets are
enough for a player who does not program). Issues #127 (the fight), #129 (the language reviewed as a whole after
combat) and #132 (a summary over many fields).

## What exists today, as read on 2026-12-29

At `64ee419`, content `0.7.0`.

- **A fighter can ask six things and do three.** `this has no target`, `carries cargo`, `at craft`, `this cannot fire`,
  `cargo is >= N % full`, `armour is < N %`; `target =` a kind with `where` and `sort by` stages, `return to craft`,
  `exit`. The kinds are `enemy` (`strength`) and `scrap` (`load`), with the engine's `distance` and `locks`.
- **One word shoots and flies.** A bot whose target is an enemy circles it at its weapon's best range, thrusters at
  full, and fires. `Steering.Circle` takes any range; nothing a program says reaches it.
- **A target is kept.** `target =` does not replace one that is held. A bot never loses a drone but by its going down. A
  drone drops a bot it no longer sees, and it sees only inside the ring.
- **A bot is asked while it is docked, hovering or engaged**, and not while it flies to a place or loads. So a bot that
  set off for home arrives before it is asked again, and then flies out again if a target line is reached.
- **A trip ends when every bot is docked with nothing aboard, or down**, or at the work limit.
- **A shot keeps its damage and not its two shares.** The replay names the rule behind what a bot of ours does, shows a
  drone's deeds and not its reasons, and has a lane for each.
- **`SIMULATE` is not offered on a field with a swarm**, and the launch screen promises nothing of a fight.
- **A swarm is one program, one ring and one drone**, authored on its site. One swarm ships, `guard`, which picks the
  weakest it sees and then the nearest. The lost ship takes two bots and grows two to four drones.
- **Two weapons and one armour ship**, all with placeholder numbers. The basic fighter is a Hauler with the Pulse Gun.

## Approaches

1. **Words first.** Add the brainstorm's nine keywords and let tuning follow. The review measured what that buys on
   today's numbers: one of them wins every fight alone, most change nothing, and the player still cannot tell.
2. **The fight first, then few words, each with its enemy.** Tune and show before the language grows, and add a word
   only where a shipped enemy makes it the right one. *Proposed.*
3. **Leave the language, and make fights a matter of builds.** It is the least to build, and it gives up what the owner
   asked for.

## Decisions

All **my call**, proposed.

### What the work is measured by

#### 1. No one program is best against every shipped swarm, and a program for a build beats Basic Fighter on it

Three things are held by tests over the shipped content, each flown over many seeds:

- Basic Fighter on the basic set wins some fights at every site with a swarm, and not all of them.
- For each weapon that ships, a preset that ships (Decision 13) does better on a build with that weapon than Basic
  Fighter does on the same build, by the bill of Decision 5.
- The preset that is best at one site with a swarm is not the best at every other.

*Why:* this is what "useful and rewarding" means when it is written as something a build can fail. Without it a retune
can quietly bring back a single answer, which is what the review found today.
*What it costs:* these are Medium tests, and they bind the tuning, so a number of a weapon can no longer move alone.

### The fight is made worth a program

#### 2. A drone sees a bot inside its ring, and any bot that is fighting a drone of its swarm

A bot whose target is a drone is seen by every drone of that swarm, wherever it is. A bot with no such target is seen
only inside the ring, as today. So `return to craft`, which drops the target, still ends the chase at the ring's edge.

**It reverses part of the fight spec's Decision 10**, "a swarm guards a ring around its ship, and sees nothing outside
it".

*Why:* the ring equals the Rail Gun's far range, and a bot outside it is shot at by nobody (review, C2 and Table C). A
ring made wider than every weapon mends the shipped numbers and breaks again with the next weapon. A rule about who is
seen holds for any number.
*What was rejected:* a drone that sees only the bot that targets it. The swarm is one mind, and a rule for each drone
would let two bots trade the swarm's sight between them.
*What breaks otherwise:* Decision 11's range becomes the only word a player needs.

#### 3. Tuning has three targets, and the numbers are the owner's

The shipped numbers are placeholders. They are tuned until:

- **A retreat is sometimes right.** Against some swarm that ships, a crew that leaves in time ends ahead on the bill of
  one that stays, and against another it ends behind.
- **The draw does not decide.** Within one site, the smallest swarm a seed grows is not free and the largest is not
  hopeless for a good program.
- **A crew can be lost, rarely.** A program that never leaves loses a crew at the largest swarm of a site often enough
  that the player has seen it happen.

The tuning uses numbers alone: what a plate costs, how hard a drone hits, how many a site grows. If no numbers reach the
three targets, damage that is kept between trips is the next thing to design, and it is not designed here.

*Why:* a rule that weighs armour against scrap needs both to weigh something. Today a plate is 90 kg of metal and a
drone leaves 150 kg of scrap, so the rule has one answer.
*Where it is written:* `docs/design/balance.md` gets the reasons, in the commit that moves the JSON.

### The player can find out

#### 4. A fight's replay shows each shot's two shares, and whom each drone aimed at

A shot records what range took from it and what following took, beside its damage. The replay shows them when a shot is
picked, and a drone's lane says which bot it is aiming at. A drone's reasons stay withheld: whom it aims at is what it
did.

*Why:* `hit` and `threat` were asked for as words. As words they are numbers that swing on every tick and matter only at
a pick, and sorting by `hit` measured worse than not (Table C). As something the player reads they are the explanation
of every weak shot, which is the fight spec's anti-goal, "a fight the player cannot read".

**Built 2026-12-30.** A shot is picked by picking a lane and a moment: the sentence under the lanes says the flier's last shot at the
target it has now, what it was for, and what range and turning took of it. Nothing is added to the picture, and shots have no marks on
the lanes, where a gun that fires every two ticks would bury the breaks and falls. A lane's fight is with one target: the span ends where the bot
or the drone turns to another, and its tooltip names it.

#### 5. A trip's report ends with a bill

After a fight the report says what landed, in kilograms of Scrap, and what the REPAIR of what broke will take, in its
items. The Programs view says, for a program, how its trips came out. Nothing new is saved for it: it is read off the
trips the log keeps. Whether the log keeps enough is the plan's to find, and if it does not, the bill is of a trip only.

*Why:* a fitting is whole or broken, so parts are the only thing a fight costs, and the bill is the only score.

**Built 2026-12-30.** The log keeps enough, so a program's record reaches back over the whole campaign and nothing new is saved. A fight
counts for a program when the copy that flew it has the same id and the same rules, and while it flies today as it flew; what is left out is
counted on a line of its own. The bill charges what that trip broke, so a bot that left with a broken part has it on the bill of the trip that broke it. A
bot that is gone is counted and not priced.

#### 6. `SIMULATE` opens on a fought field, and flies twenty swarms

A fight that came home offers `SIMULATE`, as a mining trip does. The simulation flies the crew chosen against the field
the trip met and against nineteen more grown from the same site, and says fights won, parts broken and scrap landed over
the twenty, with any one of them to watch. The drones fly their program. Their reasons, and the program's text, are
still a find.

**It reverses the fight spec's Decision 17**, "a fight cannot be simulated yet".

*Why:* a real trip can cost the bots, and a site grows two, three or four drones, so one result credits no change. The
review's reviewers each put this before any word.
*What it must agree with:* a simulation needs its micro-cores free
(`2026-12-28-central-computing-micro-cores-design.md`), and twenty fights are one simulation for that count.
*What was rejected:* one field, as mining has. Against a swarm it would tell the player how that one seed went.

### The words

#### 7. A fight adds one tag, one question and one line, and nothing else yet

Decisions 8, 9 and 11. Every other word of the brainstorm is under *Later*, with what would bring it back.

*Why so few:* #129 is to make the language smaller, and comes after this. The simplicity review counted a fighter's
palette at eleven blocks; this adds three.

#### 8. `aims` is a tag of `enemy`: `this`, `friend` or `nobody`

To a bot, a drone aims at it, at another of its crew, or at nobody. To a drone the same word reads the other way, so a
swarm's program can use it.

*Why:* it is the fact behind the one crew tactic that measured as a gain. It is a tag, and tag stages are already built
and drawn.
*What it cannot say:* which friend. With two bots there is one. A third bot is the day that is designed (*Later*).

#### 9. `if any <kind>`, with `where` lines, is a question

```
if any enemy
    where aims = this
```

It is true when at least one thing of the kind passes every `where`. It has no count, no comparison and no `sort by`.

*Why:* without it each fact about the field is a new word (`this is aimed at`, `a friend is engaged`, `scrap is
left`). With it they are one block, in the form a target already has.
*What was rejected:* `count of ... is >= N`. With a count the answer to a site is "leave above N drones", written once.
A count comes back when something needs it.

#### 10. At a site with a swarm, a bot flying to a place is asked its program on every tick

A flight home, and a flight to scrap, are asked as an engaged bot is. `return to craft` reached again changes nothing;
a target line reached while flying home turns the bot round.

**It reverses the last part of the fight spec's Decision 11**, "a bot that has set off for home is not asked again until
it arrives, so a retreat is a commitment".

*Why:* with `aims` and `if any` this gives "leave while aimed at and hurt, come back when they have turned away" with
no new verb. It kept every win and broke a fifth of the plates (Table C). `withdraw` was the brainstorm's word for it,
and stood on a wrong reading: `return to craft` never ended a bot's part in a trip.
*What it must not change:* Basic Fighter's trips. Its reasons to go home do not clear in a trip, so it should fly as it
does; the plan shows that by `tools/replay-diff.sh` before anything else is built on it.
*The fault it invites:* a retreat on a fact that clears undoes itself. A bot that leaves because it is aimed at is no
longer aimed at once it is outside the ring. With armour beside it that is the tactic. Alone it is a bot going in and
out to no purpose, and the replay's sentence has to say which rule sent it each way.

#### 11. A range to hold is a line of the pick

```
target = enemy
  sort by distance low first
  at 125 % of best range
```

The bot circles its target at that share of its weapon's best range. It is kept with the target and dropped with it. A
pick with no such line holds the best range, as today.

*Why a percent:* one program then serves a gun whose best range is 25 m and one whose best is 60 m, and reads as
`armour is < 30 %` does.
*Why on the pick:* it adds nothing new to keep. A separate `fly` line under `if this has no target`, where a player
would put it, would last one tick or become a second kept thing.
*Why it belongs to a build:* a Rail Gun at 75 m took a tenth of the damage of one at 60 m, and a Pulse Gun at 75 m won
nothing (Table C).
*It is built after Decisions 2 and 3,* or it is the whole answer to every fight.
*What was rejected:* a second slot, `fly =`, beside `target =`. It is the more even form and the first thing to look at
when a bot has something other than its target to fly round (*Later*).

### The enemies

#### 12. A second swarm ships with the words, and it hunts whoever shoots it

```
HUNT
  if this has no target
    target = enemy
      where aims = this
      sort by distance low first
GUARD
  if this has no target
    target = enemy
      sort by distance low first
HOME
  if this has no target
    return to craft
```

It is written in the player's language with the player's words, as `guard` is. It ships at a site of its own.

*Why:* only an enemy that behaves differently makes a different program the right one. Against `guard` the weakest bot
is picked whatever it does; against this one, who fires first is who is chased.
*The rule it is held to:* Decision 1's third test. If the program best against `guard` is best against this too, it
does not ship as it is.

#### 13. Each word ships in a preset that uses it

Beside Basic Fighter, a preset for a pair that gives ground and one for a gun that stands off, each with one number a
player can change.

*Why:* `docs/design/programming.md` §1.2 and §3.3: a player who does not program plays with presets, and a player who
does learns a word from a program that works.

#### 14. The new words wait for the story as the fight's do

In a scenario with story locks they are offered when the fight's flag is recorded, and in every other scenario from the
start. A word never waits for a fitting.

*Why not a fitting:* a program is for a purpose and not for a build, and a stage that asks a property a candidate lacks
leaves the candidate out. A bot without the fitting would pick nothing and stay aboard.

## What is built, in order

Each step becomes a ticket, with a plan of its own, once this is approved.

1. **Who is seen, and the tuning.** Decisions 2 and 3, and the tests of Decision 1 that need no new word.
2. **What a fight shows.** Decisions 4 and 5.
3. **The simulation of a fight.** Decision 6.
4. **The words and the second swarm.** Decisions 8, 9, 10, 12, 13 and 14.
5. **A range to hold.** Decision 11, with its preset.

## Later, each with what would bring it back

- **Sniper drones and bots.** A swarm of two makes needs a program for each make, or a question only a drone asks, and
  `make` as a tag of `enemy`. On today's numbers a sniper is degenerate. It comes back with the first site whose swarm
  has two kinds of drone. The owner's view stands: a sniper's own program is plain, and what it is for is to make the
  rest of the crew's programs harder.
- **Bait and tank.** They measured worse than two bots fighting alike, because each bot has one plate and a plate is
  whole or broken. They come back with armour that differs between bots, with damage that is kept, or with a third bot.
- **Formations.** A site takes two bots, so a formation is a pair, and nothing in a fight depends on where a bot is
  among its friends. They come back with a site for three or four, and with a rule that makes place matter: splash on a
  heavy shot, or a screen fitting in the defense socket.
- **`friend` as a kind, and a name for one friend.** `sort by armour high first` loses the tank once it is hurt. A tag
  for the program a friend keeps, or one named pick a rule can refer to, is the question for a crew of three.
- **A second slot, `fly =`.** With `return`, a range and a place to hold as its values.
- **`drop target`, and reading the target that is held.** Picking again measured worse against drones that are alike.
- **A count, and a count against a count.** "More of them than of us."
- **A bot that holds its fire, and a place to hold by** (the ship, the craft).
- **The station and the wreck.** A circle, a ring and a distance in a straight line are open space's. What the words
  mean behind a wall is theirs to settle.
- **Words as finds**, and the swarm's program as one.

## Documents that change with the build

- `2026-12-27-bots-fight-a-drone-swarm-design.md`: a note at its Decisions 10, 11 and 17 naming what replaced each.
- `docs/design/programming.md`: the tag, the question and the line.
- `docs/design/balance.md`: the tuned numbers and the three targets they were tuned to.
- `docs/design/mission-monitor.md`: a shot's shares and a drone's aim in the replay.
- `docs/design/game-design.md`: what a fight can cost, when Decision 3 is settled; a revision note.
- The nested `CLAUDE.md` files of the code each step touches, as an invariant and a pointer here.
- Issues #127, #129 and #132, with what this leaves them.

## Constraints

- **The kernel keeps its rules.** Whole numbers, no Godot, declaration order. A range in percent rounds down and says so.
- **A fight is still a pure function** of the site, the crew, the builds, the programs and the seed, worked out at the
  launch and never saved.
- **Mining trips come out the same**, by `tools/replay-diff.sh`, and so does Basic Fighter after Decision 10 and before
  any retune.
- **The save is not expected to move.** A program is saved in the form it is written in, a shot is part of a run that is
  never saved, and the bill is read off the log. The plan confirms it.
- **The publisher's demo does not change.** Everything here waits behind the fight's flag in the campaign.

## Non-goals

- Snipers, roles, formations, friends, a second slot, or any word under *Later*.
- A third bot at a fight, a swarm of two makes, a station or a wreck.
- Damage kept between trips, unless Decision 3's tuning fails.
- The whole-language review of #129. This adds what a fight needs and leaves the rest for it.
- A fight steered by hand, paused to give orders, or decided by a roll.

## Anti-goals

- **A word that wins alone.** If one line added to Basic Fighter is best everywhere, the feature has failed whatever
  else it does.
- **Two programs nobody can read together.** A pair's to-and-fro has to be told in the replay as plainly as one bot's.
- **A player who must program to fight.** Presets are enough to play.
- **A mining trip, or the demo, that changed.**

## Left to the builder

- The limits of a range in percent, and what a bot does when the range asked is past its weapon's far range.
- How `if any` hangs its `where` lines in the tree, since a stage hangs only under a target today.
- Whether a load of scrap is asked every tick too, and what that costs a run.
- How the nineteen other swarms of a simulation are seeded, so that the same choice of crew meets the same twenty.
- What the log keeps of a trip's program, and so how far back the bill of a program can reach.
- The second site's place, numbers and name, as placeholders.

## Done when

- The seven questions under *For the owner to settle* are answered here, and the status says approved.
- The three tests of Decision 1 pass over the shipped content.
- On the default vessel, a player changes one number of a preset, simulates it against twenty swarms, and reads in the
  bill that it did better or worse.
- A replay of a lost fight says, for a shot that did little, whether range or turning took it.
- `tools/replay-diff.sh master` reports every mining trip identical, the quick and Medium tests pass, and the demo's
  checkpoints verify.
- Each step under *What is built* has a ticket.
