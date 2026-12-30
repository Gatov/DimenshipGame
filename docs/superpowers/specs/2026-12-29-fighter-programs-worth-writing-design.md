# A Fighter's Program Is Worth Writing: Design

Date: 2026-12-29, revised 2026-12-30
Status: **Approved by the owner, 2026-12-30. Decisions 4 and 5 are built** (2026-12-30,
`docs/superpowers/plans/2026-12-30-fight-replay-and-bill.md`, issue #146), **and so are Decisions 2 and 15 to 19, the
tactics** (2026-12-30, `docs/superpowers/plans/2026-12-30-fighter-tactics.md`, issue #161), **and so is Decision 6, the simulation of a fight** (2026-12-30,
`docs/superpowers/plans/2026-12-30-fight-simulation.md`, issue #147), **and so are Decisions 8, 9, 12, 13, 20 and 22, the questions, letting a target go, the finds and the second swarm** (2026-12-30,
`docs/superpowers/plans/2026-12-30-fighter-finds.md`, issue #148), **and so are Decisions 1 and 3, the tuning** (2026-12-30,
`docs/reviews/2026-12-30-fight-tuning.md`, issue #145), **and so is Decision 11, a number on a tactic** (2026-12-30,
`docs/superpowers/plans/2026-12-30-tactic-number.md`, issue #149). It was started
after a brainstorm on 2026-12-28 and 2026-12-29 and the review of it, `docs/reviews/2026-12-29-combat-programs-review.md`.
On 2026-12-30 the owner answered its seven questions and changed its language part: a fighter's program sets a
**tactic**, tactics and words are **found**, and the work is built with the tuning last. *The owner's rulings* lists
them. A decision marked **my call** was proposed by a session that wrote this, and *Calls to check* gathers the ones
made on 2026-12-30; the owner approved the document with them in it.

**Decision numbers are kept**, because code and tickets cite them. A decision that was replaced says by which, and the
new ones begin at 15.

## Summary

**What this is for.** A fight is won today by what the bots carry and by how many drones the seed grew. The owner asked
what a fighter's program could be so that writing one is interesting and rewarding. This document says what has to
change for that to be true, and in what order.

**What the review found.** Four reviewers looked at the first brainstorm's ideas, and two of them flew fights through
the kernel. The best program was the shipped Basic Fighter with one line deleted: 38 fights won of 50 as shipped, all 50
without `armour is < 30 %`. The number of drones decided a fight and the rules did not, nothing was at stake, one number
would have won every fight alone, and the player could not run an experiment.

**What is proposed.**

- **A fighter's program sets a tactic** beside its target: how the bot flies while it is out. Four ship: `head on`,
  `circle`, `break distance` and `retreat`. A tactic is said again on every tick and is never kept, so it lasts exactly
  as long as the lines that reach it.
- **`retreat` is a tactic too.** The bot flies home, and its program can call it off on the way. Once it is aboard, its
  program is switched off for the rest of the trip.
- **Two questions about the field:** `aims`, whom a drone is aiming at, and `if any enemy where ...`.
- **A program can let its target go**, by a distance it states: `target distance is > N m` and `drop target`.
- **Tactics and words are found.** The vessel begins with `head on` and `retreat` and wins the rest from the swarms
  that use them.
- **A second swarm, at a site of its own**, a bit stronger, whose drones break distance when hurt and come back.
- **A fought field can be simulated**, against twenty swarms and not one.
- **The numbers are tuned last**, once, against fliers that already behave as they will, and held by tests from then on.

**The order.** Tactics, then the simulation, then the questions, the finds and the second swarm, then the tuning pass,
then a number on a tactic. Everything before the tuning pass can be built now.

**What waits.** Tactics of the player's own writing, snipers, roles, formations and words for
friends, each under *Later* with what would bring it back.

**What success looks like.** No single program is best against every swarm that ships, and a program written for a
build or a pair beats Basic Fighter by a margin the player can read in the bill.

## The owner's rulings, 2026-12-30

The seven questions the draft of 2026-12-29 left, in its order, and what was added the same day.

| | Question | Ruling |
| :--- | :--- | :--- |
| 1 | What should a fight be able to cost? | **Numbers alone, for now.** Dents that are kept are ticket #158 and are not built until numbers have been tried. |
| 2 | Does Basic Fighter keep its `armour is < 30 %` line? | **It keeps it.** |
| 3 | May `SIMULATE` open on a fought field? | **Yes.** |
| 4 | May a retreat be called off? | **Yes, by the program, until the bot is aboard.** First ruled final; then: "let's make retreat a tactics. That would solve few problems and even allow 'cancelling' retreat. Once the bot is inside the craft, the program switches off." The player never steers by hand. |
| 5 | May a drone see a bot outside its ring? | **Yes.** |
| 6 | Where does the second swarm live? | **At a second site**, with one swarm: "second site still one swarm, just a bit stronger." |
| 7 | Are the new words there from the start, or found? | **Found**, after fights: the first after the first fight, later ones from a swarm that used them. |

Added the same day:

- **Tactics.** "Maybe we should introduce something like 'tactics'? This will give us a chance to hand-out tactics
  instead of or in addition to keywords. Then circling becomes a tactics, head-on (approach, and just keep the distance
  without extra flying) also a tactics - probably first one, 'break distance' also a tactics. It could continue while we
  are targeted and armor <50% for example in some program."
- **A tactic is a name only, for now.** A number on one comes later, as a find.
- **The order of building:** tactics first, the tuning last.
- **Tactics that should pay:** switching places, picking the most damaged, and focusing on one enemy.
- **How a flier gets away, and how a chase ends:** "The program should have a distance limit, not the tactics", and
  "The program should switch target to the closest one if the current one is beyond some limit for example."
- **The trip's end:** "Craft returns as soon as no our bots are out and still mobile."
- **The story of the first fight:** "We will make first combat mission a 'not expected fight', where weapons are put
  just in case, and come useful. And then player discovers, that faster stratas 'ship lost' is mostly down to rogue AI
  or pirate bots operations." It is not designed here (*Later*).
- **Later still:** "we could allow adding own tactics, for example in python, and this will bring some similarity to
  'C-bots'."

## Goal

A player who writes a program for a fighter gets something for it that the build alone would not give, can find out
what, and has a reason to write a different program for another build and another enemy.

It is reached in three parts. The language gains a second thing to set, a tactic, with the fewest questions that make
choosing one worth a rule. The player is given the means to try a program without risking a crew. Then the fight's
numbers are tuned so that a program's choices have a price and a reward.

## Source material

The owner, in the conversation of 2026-12-28 and 2026-12-29:

- "Let's brainstorm what programs for combat bots may look like to make it useful and rewarding to work on programms."
- "We will probably need to introduce new keywords."
- "Potentially we could add sniper drones that stay on a long range and sacrifice mobility for range and precision, so,
  controlling flying pattern. Also, we could introduce bait/tank role, and make formations if it fits programming."
- On a sniper: "Not sure programming a sniper drones is challenging, it's pretty much stay far and pick target by
  priority."
- On whether that meant the player's sniper or the enemy's: "Both. But programming challenge is for player of course."
- On the review: perspectives "including simplicity, interesting for player, flexibility and ability to write programs
  that really give advantage to a specific build or group."

The owner, 2026-12-30, beside what *The owner's rulings* quotes:

- "Our goal is to make programming interesting and rewarding."
- On a loose verb for giving ground: "just using words 'fall back' is a poor programming."
- "instead of retreat, we could just use gain distance or fall back. Let's treat retreat as a simple to use final
  command, but switching places should be a viable tactics. Another tactics that should have been useful is to target
  most damaged or focus on one enemy."
- On how words open: "We need to plan those, but open-up after combat missions (first word will be opened after first
  mission, then probably chance - either pure chance, or if the seed put a program with the keyword into enemy and it
  was salvaged)."

`docs/reviews/2026-12-29-combat-programs-review.md` holds the first brainstorm's suggestions as they were reviewed, the
measurements, the four reviews and what was held. Its tables are cited here as Table A, B and C. Its K1 is the `fly`
line, which this revision takes up as the tactic.

Related documents: `2026-12-27-bots-fight-a-drone-swarm-design.md` ("the fight spec"; Decisions 10, 11, 13, 17 and 20,
and its *Later*), `2026-12-27-trip-simulation-and-analysis-design.md` (the Simulation, the lanes and the reasons),
`2026-12-28-central-computing-micro-cores-design.md` (what a simulation needs free),
`2026-12-29-computer-scans-for-sites-design.md` (how the Ship Wreck is found, and the campaign's two lessons that lead
to it), `2026-12-21-target-picker-design.md` (stages), `2026-12-21-named-rules-design.md` (how rules run),
`docs/design/programming.md` §1.2 and §3.3 (presets are enough for a player who does not program). Issues #127 (the
fight), #129 (the language reviewed as a whole after combat), #130 (a Python-like language), #132 (a summary over many
fields), #145, #147, #148 and #149 (this document's steps as first ticketed), #153 (a crew against its own copy) and
#158 (dents that are kept).

## What exists today, as read on 2026-12-30

At `9680074`, save version 21.

- **A fighter can ask six things and do three.** `this has no target`, `carries cargo`, `at craft`, `this cannot fire`,
  `cargo is >= N % full`, `armour is < N %`; `target =` a kind with `where` and `sort by` stages, `return to craft`,
  `exit`. The kinds are `enemy` (`strength`) and `scrap` (`load`), with the engine's `distance` and `locks`
  (`programs.json`, `targets.json`).
- **One word shoots and flies.** A flier whose target is an enemy circles it at its weapon's best range, thrusters at
  full, and fires (`FieldTrip.Next`, `Steering.Circle`). `Steering.Circle` takes any range, and `Steering.Reach` flies
  to a place. Nothing a program says reaches either.
- **A target is kept.** `target =` does not replace one that is held. A bot never loses a drone but by its going down. A
  drone drops a bot it no longer sees (`FieldTrip.Decide(Drone)`), and it sees only inside the ring (`FieldTrip.Sees`,
  `SwarmRules.Guards`).
- **A flier is asked its program while it is docked, hovering, engaged or patrolling** (`Unit.IsFree`), and not while it
  flies to a place or loads. A bot that set off for home arrives before it is asked again, and then flies out again if a
  target line is reached.
- **A trip ends when every bot is down, or docked with nothing aboard and nothing it was told to do**
  (`FieldTrip.Fly`), or after a recall: every bot down, the hold full, the field cleared, or the work limit.
- **The replay says what range and turning took from a shot, and the report ends with a bill** (Decisions 4 and 5,
  built). A program's row says how its fights came out.
- **`SIMULATE` is not offered on a field with a swarm** (`PastFields.Offers`).
- **A swarm is one program, one ring and one drone**, authored on its site (`SwarmRules`). One swarm ships, `guard`,
  which picks the weakest it sees and then the nearest. The Ship Wreck takes two bots and grows two to four drones, with
  a ring of 110 m.
- **Two weapons and one armour plate ship**, all with placeholder numbers: the Pulse Gun (best range 25 m, far 50 m)
  and the Rail Gun (60 m and 110 m). The basic fighter is a Hauler or a Surveyor with the Pulse Gun and the plate.
- **Everything of a fight waits for the story flag `ship_wreck`** in a scenario with story locks. The campaign's
  DIRECTIVE 10 opens the computer's scan and DIRECTIVE 11 the Ship Wreck with everything of a fight, both after the
  publisher's demo ends. In Sandbox all of it is there from the start.
- **Nothing a program may use is opened by play.** A purpose, a fitting and a site wait for a story flag, and the kernel
  never decides when a flag is recorded.

## Approaches

Two things were chosen: the form of the language, and the order of building.

### The form

1. **Loose words.** `aims`, `if any`, a `fall back` verb or a flight home that is asked on every tick, and a range as a
   line of the pick. It is the fewest blocks. Each new way of flying would be another verb with rules of its own about
   what is kept, and nothing would gather them. The owner: "just using words 'fall back' is a poor programming."
2. **A tactic, as a second thing a program sets.** One slot beside `target =`, with a growing list of values that
   content names and the kernel flies. Circling, holding a distance and breaking off are values of it, a range is later
   a number on one, and each can be handed out as a find. It is a new form of sentence for a fighter. *The owner's
   choice.* The review's flexibility reviewer asked for the same slot as `fly =`, and it was set aside for want of a
   reason, which handing tactics out now gives.
3. **Leave the language, and make fights a matter of builds.** The least to build, and it gives up the goal.

### The order

1. **Tune first**, as the draft of 2026-12-29 had it. Every word lands on a fight that already pays. But tuning is
   parked by the owner until a pass of its own, so nothing could start, and numbers tuned for bots that all circle
   would be tuned again once bots fly head on and break distance.
2. **Tactics first, tuning last.** Tactics, the simulation, then the questions, the finds and the second swarm, then
   the tuning pass, then a number on a tactic. Everything before the tuning can be built now, and the numbers are tuned
   once, with the simulation as the instrument. The cost: until the tuning pass the new tactics exist in a fight that
   pays nothing. *The owner's choice.*
3. **The simulation first.** Order 2 with its first two steps swapped. The instrument comes soonest, but it would be
   built for circling bots, and tactics are the larger change to the kernel.

## Decisions

### What the work is measured by

#### 1. No one program is best against every shipped swarm, and a program for a build or a pair beats Basic Fighter

Four things are held by tests over the shipped content, each flown over many seeds. **They are written with the tuning
pass (step 4) and not before**, since nothing holds them until then.

- Basic Fighter on the basic set wins some fights at every site with a swarm, and not all of them.
- For each weapon that ships, a preset that ships (Decision 13) does better on a build with that weapon than Basic
  Fighter does on the same build, by the bill of Decision 5.
- The preset that is best at one site with a swarm is not the best at every other.
- At one shipped swarm a pair that focuses on one drone ends ahead of a pair that spreads, and at another it does not.
  ***My call, 2026-12-30**, from the owner's "target most damaged or focus on one enemy".*

*Why:* this is what "interesting and rewarding" means when it is written as something a build can fail. Without it a
retune can quietly bring back a single answer.
*What it costs:* these are Medium tests, and they bind the tuning, so a number of a weapon can no longer move alone.
*As built:* `FightNumbersTests`. They are quick tests and run on every edit. A fifth came with Decision 11: no number on a tactic, added alone to Basic
Fighter, is best at both sites.

### The fight

#### 2. A drone sees a bot inside its ring, and any bot that has one of its swarm in reach of its gun

A bot is seen by every drone of a swarm, wherever it is, while its target is a drone of that swarm, the target is
within its weapon's far range, and its weapon can fire. Any other bot is seen only inside the ring, as today.

**It reverses part of the fight spec's Decision 10**, "a swarm guards a ring around its ship, and sees nothing outside
it". *The owner's ruling 5.*

*Revised 2026-12-30, **my call**:* the draft had "a bot whose target is a drone". With tactics a bot keeps its target
while it breaks distance, so by that wording it could never be let go, and two bots could not switch places. By this
one a bot is let go once it is out of the ring and its target is out of its gun's reach. Where its target is the
drone that chases it, that takes a bot faster than the drone, or a program that drops the target (Decision 22).
*Why not "a bot that fired":* a gun that fires every sixth tick would be seen and lost and seen again. What is asked
needs no memory of an earlier tick.
*Why at all:* the ring equals the Rail Gun's far range, and a bot outside it is shot at by nobody (review, C2 and Table
C). A ring made wider than every weapon mends the shipped numbers and breaks again with the next weapon.

#### 3. Tuning has four targets, uses numbers alone, and is the owner's to start

The shipped numbers are placeholders. In a pass the owner starts, they are tuned until:

- **A retreat is sometimes right.** Against some swarm that ships, a crew that leaves in time ends ahead on the bill of
  one that stays, and against another it ends behind.
- **The draw does not decide.** Within one site, the smallest swarm a seed grows is not free and the largest is not
  hopeless for a good program.
- **A crew can be lost, rarely.** A program that never leaves loses a crew at the largest swarm of a site often enough
  that the player has seen it happen.
- **The first fight is won with nothing written.** Two bots on the basic set and Basic Fighter come home from the
  smallest swarm the Ship Wreck grows. ***My call**, from the owner's first fight that is not expected, with weapons
  "put just in case".*

The tuning uses numbers alone: what a plate costs, how hard a drone hits, how many a site grows. *The owner's ruling
1.* If no numbers reach the targets, #158 is the next thing to design.

*Why:* a rule that weighs armour against scrap needs both to weigh something. Today a plate is 90 kg of metal and a
drone leaves 150 kg of scrap, so the rule has one answer.
*Where it is written:* `docs/design/balance.md` gets the reasons, in the commit that moves the JSON.
*As built:* all four are reached by numbers, so #158 is not needed for them. The numbers that moved are more than the three named above: the drones' guns
and acceleration too, one gun of the player's, and the distance Take Turns breaks away at, 80 m to 70 m. A plate costs what it did. *What the numbers do not reach:*
a crew that circles and never leaves by its armour wins every fight with Pulse Guns, so for a player who has found that program a retreat is never right. #158, or a third swarm, is
what would change it (`docs/reviews/2026-12-30-fight-tuning.md`, *What it leaves*).

### The player can find out

#### 4. A fight's replay shows each shot's two shares, and whom each drone aimed at

A shot records what range took from it and what following took, beside its damage. The replay shows them when a shot is
picked, and a drone's lane says which bot it is aiming at. A drone's reasons stay withheld: whom it aims at is what it
did.

**Built 2026-12-30.** A shot is picked by picking a lane and a moment: the sentence under the lanes says the flier's
last shot at the target it has now, what it was for, and what range and turning took of it. Nothing is added to the
picture, and shots have no marks on the lanes, where a gun that fires every two ticks would bury the breaks and falls.
A lane's fight is with one target: the span ends where the bot or the drone turns to another, and its tooltip names it.

#### 5. A trip's report ends with a bill

After a fight the report says what landed, in kilograms of Scrap, and what the REPAIR of what broke will take, in its
items. The Programs view says, for a program, how its trips came out.

**Built 2026-12-30.** The log keeps enough, so a program's record reaches back over the whole campaign and nothing new
is saved. A fight counts for a program when the copy that flew it has the same id and the same rules, and while it
flies today as it flew; what is left out is counted on a line of its own. The bill charges what that trip broke, so a
bot that left with a broken part has it on the bill of the trip that broke it. A bot that is gone is counted and not
priced.

#### 6. `SIMULATE` opens on a fought field, and flies twenty swarms

A fight that came home offers `SIMULATE`, as a mining trip does. The simulation flies the crew chosen against the field
the trip met and against nineteen more grown from the same site, and says fights won, parts broken and scrap landed over
the twenty, with any one of them to watch. The drones fly their program. Their reasons stay withheld.

**It reverses the fight spec's Decision 17**, "a fight cannot be simulated yet". *The owner's ruling 3.*

*Why:* a real trip can cost the bots, and a site grows two, three or four drones, so one result credits no change.
*What it must agree with:* a simulation needs its micro-cores free, and twenty fights are one simulation for that count.
*What a simulated crew may use:* only the tactics and words the vessel has (Decision 20). A simulation finds nothing.
*Which swarm the twenty are:* the site's own, as the trip met it. The twenty differ in how many drones there are and
where they stand.
*What was rejected:* one field, as mining has. Against a swarm it would tell the player how that one seed went.

*As built, 2026-12-30*, by calls of the plan's: the crew as flown is flown over the same twenty, and every number stands beside its own. The copies of
fighters are repaired. The nineteen are the same for every trip to a site, and nothing gates the twenty.

### What a fighter's program says

#### 7. A fight adds one thing to set, one tag, two questions and one action

Decisions 8, 9, 15 and 22. Every other word of the first brainstorm is under *Later*.

*Revised 2026-12-30:* it was "one tag, one question and one line". The line, a range on the pick, became Decision 11's
number on a tactic. The rest are new, and all of them are the owner's of that day but the tag and the first question.

*Why so few:* #129 is to make the language smaller, and comes after this. The simplicity review counted a fighter's
palette at eleven blocks; this adds five.

#### 8. `aims` is a tag of `enemy`: `this`, `friend` or `nobody`

To a bot, a drone aims at it, at another of its crew, or at nobody. To a drone the same word reads the other way, so a
swarm's program can use it. A flier aims at the target it holds.

*Why:* it is the fact behind switching places. It is a tag, and tag stages are already built and drawn.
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

#### 10. Replaced by Decision 18: a retreat that can be called off is a tactic

The draft asked a bot its program on every tick of a flight home, so that a retreat could be called off. `retreat` is
now a tactic, which is said on every tick as every tactic is. A bot sent home by `return to craft`, or bound for scrap,
is not asked until it arrives, as today.

#### 11. A range to hold is a number on a tactic

The draft wrote a range as a line of the pick, `at 125 % of best range`. With tactics it is a number on one, such as
`circle at 125 % of best range`. **The owner ruled on 2026-12-30 that a tactic is a name only for now**, and that the
number comes later, as a find. It is step 5, after the tuning: the review measured a Rail Gun held 15 m past its best
range as taking a tenth of the damage, so on untuned numbers one value of it wins every fight alone.

*As built, 2026-12-30; each is **my call**:*

- `tactics = head on at 120 % of best range`. `head on` and `circle` take a number, since they hold a distance, and `break distance` and `retreat` take
  none. With no number a bot flies at its best range, as it did.
- **The limits are content**, `range` on the tactic, 50 to 120 percent. The review's warning held on the tuned numbers too: at 125 % a pair with Rail Guns
  wins two fights in three at the Lost Freighter by that line alone, and at 140 % nearly every one at both sites.
- A bot told to stay past its gun's reach stays there and hits nothing. Bringing it nearer in silence would be a rule that stands in no line.
- It is found in the Lost Freighter's drones, with that swarm's other words. Only a drone under half its strength flies by one, `circle at 110 % of best range`: said
  for every drone, it broke Decision 1's fourth test.
- A replay says a bot's number, `HEAD ON AT 120 % BY FIGHT`. Of a drone it names the tactic alone.

#### 15. `tactics =` is a second thing a fighter's program sets

```
tactics = circle
```

A tactic is how a bot flies while it is out of the craft and fighting. It is an action, as `target =` is: it may stand
anywhere a step may, and a later one in the same cycle overwrites an earlier one. *The owner's, 2026-12-30.*

It changes nothing about shooting. A bot fires at its target whenever the target is inside its weapon's far range and
its weapon can fire, whatever its tactic. There is still no word for attacking.

`head on`, `circle` and `break distance` are flown round an enemy, so they are read only while the bot's target is
one. `retreat` needs no target. A bot bound for scrap, or sent home by `return to craft`, is not asked its program
until it arrives, as today, so no tactic reaches it on the way.

*Why a second slot and not more verbs:* what a bot shoots and how it flies are two choices, and a build wants them made
apart. A slot with named values is also something a find can add to without a new form of sentence each time.
*What breaks otherwise:* each way of flying arrives as a verb with rules of its own, and #129 inherits them one by one.

#### 16. Four tactics ship: `head on`, `circle`, `break distance` and `retreat`

- **`head on`.** The bot closes to its weapon's best range from its target and holds that distance. It puts no thrust
  across the line to its target, so it goes round nothing. Its target may still circle it.
- **`circle`.** What every flier does today (the fight spec's Decision 11): it holds the best range and thrusts across
  the line, so it goes round its target and is harder to follow, and so is its own aim.
- **`break distance`.** The bot thrusts straight away from its target, at full, for as long as the tactic is said. It
  keeps its target, and its gun fires while the target is still in reach.
- **`retreat`.** The bot flies to the craft (Decision 18).

*The owner named the four, and that head on is probably the first.* What each does exactly is ***my call***.

*What they are for:* head on and circle trade being hit against hitting, by the following share of a shot (the fight
spec's Decision 3). Break distance is how a hurt bot gets out from under a swarm's aim without ending its fight. Once
it is out of the ring and has no drone in reach of its gun, the drones no longer see it (Decision 2), they turn to its
partner, and when its program stops saying `break distance` it flies back in.

**A tactic has no distance of its own.** How near an enemy must be for a bot to break away, and so how far it goes, is
a number the program states, in a `where distance` line. *The owner's:* "the program should have a distance limit, not
the tactics." Nothing stops a gun for it either: a bot that breaks distance fires while its target is in reach.

Switching places, written with them:

```
SWAP OUT
  if armour is < 50 %
    if any enemy
        where aims = this
        where distance < 80 m
      tactics = break distance
      exit
GO HOME
  if armour is < 20 %
    tactics = retreat
    exit
FIGHT
  tactics = circle
  if this has no target
    target = enemy
      sort by locks high first
```

*What a build has to do with it:* a drone that chases a bot stays as near as its own gun wants. A bot gets away from
it by being the faster, so the thruster is part of this tactic, or by dropping it as a target (Decision 22) and leaving
the ring.

*The fault it invites:* a bot that breaks distance on a fact that clears comes straight back. A bot that leaves because
it is aimed at is no longer aimed at once it is let go. With armour beside it that is the tactic. Two bots that both
break distance at once leave nobody fighting, and the trip runs to its work limit (review, C6). The replay has to say
which rule set each tactic, so that the player can read it.

#### 17. A tactic is never kept: the program says it on every tick, and with none said the bot flies head on

A fighter whose target is an enemy runs its program on every tick (the fight spec's Decision 12). The last `tactics =`
that run reaches is how the bot flies on that tick. A run that reaches none flies `head on`. ***My call.***

*Why:* the owner's "it could continue while we are targeted and armor <50%" is then what the rules already say, with
nothing to cancel and nothing to remember. The simplicity review's first risk was that each new verb has to say whether
what it sets is kept. A target is kept and a flight begun is finished; a tactic is neither.
*Why head on is the one with nothing said:* every vessel has it from the start (Decision 20), so a program that names
no tactic can always be flown, and it is the plain way to fight. The editor says so beside a fighter's rules.
*What it changes:* Basic Fighter names no tactic, so it flies head on from this step, and every fight it flies comes
out differently. Mining trips do not change.

#### 18. `retreat` is a tactic: the bot flies home, and once it is aboard its program is switched off

```
GO HOME
  if armour is < 30 %
    tactics = retreat
    exit
```

While its program says `tactics = retreat`, a bot flies to the craft. It is asked on every tick of the way, as it is in
a fight, so a run that no longer reaches the line calls the retreat off, and the bot flies whatever tactic that run
says. **When it docks, it unloads what it carries, and its program is switched off**: it stays aboard until the craft
leaves, and comes home with the craft whatever becomes of the others. A bot that is aboard when its program first says
`retreat` never leaves.

*The owner's, 2026-12-30:* "let's make retreat a tactics. That would solve few problems and even allow 'cancelling'
retreat. Once the bot is inside the craft, the program switches off." The owner had first ruled a retreat final, as a
command of its own. As a tactic it is final where that matters, at the dock, and needs no word outside the slot.

***My calls:***

- **A retreating bot keeps its target, and fires while the target is in reach**, as with any tactic. So it is seen
  while it has a drone in reach (Decision 2), and a retreat that is called off goes on with the fight it left.
- **`retreat` wins over `return to craft`** when one run reaches both: each goes home, and the one that ends the bot's
  part is the stronger.
- **`return to craft` keeps its meaning**: fly home, unload, and be asked again, since it is how scrap is hauled. That
  flight is not asked on the way and cannot be called off.

The two lines of Basic Fighter's `Go home` rule become `tactics = retreat`, and its `armour is < 30 %` line stays (*the
owner's ruling 2*). The line of its `Gather` rule that sends a full bot home stays `return to craft`, since that bot
unloads and goes out again.

**What ends a trip does not change in meaning.** The craft leaves when every bot is down, aboard after a retreat, or
docked with nothing aboard and nothing its program sends it out for. That is the owner's "as soon as no our bots are
out and still mobile", with the docked bot that is about to fly out again counted as out. The test in `FieldTrip.Fly`
gains the case of a bot whose program is switched off.

*What it solves:* there is one way to leave a fight and it is in the slot, a program can change its mind while the
reason for leaving no longer holds, and nothing has to say what a second command does to a tactic.
*The fault it invites:* a retreat on a fact that clears is called off as soon as it clears, and the bot turns round.
Armour does not come back in a trip, so Basic Fighter's retreat always ends aboard. The replay names the rule that set
the tactic on each tick it changed.

**These five are a fighter's.** `tactics =`, `aims`, `if any`, `target distance` and `drop target` are offered to, and
accepted from, a program of a purpose that lists tactics, and no other. ***My call.*** A miner's and a facility's
programs are as they were. Whether `if any` belongs to every program is #129's to weigh.

#### 19. Tactics are content, and the kernel flies each

A tactic has an id and a label in the catalog, and names the way of flying the kernel has for it. A purpose lists the
tactics its programs may set, as it lists the kinds they may target, and only a purpose whose tools are weapons lists
any. A program that sets a tactic its purpose does not list is refused, by path, as any other fault is. ***My call.***

A swarm's program sets tactics by the same words. `guard` gains `tactics = circle`, so a drone flies as it does today.

*Why content:* a tactic then waits, opens and is listed by the rules content already has, and a new one is a way of
flying in the kernel and a line of JSON, with no change to the language.
*What it is not:* a tactic is not written by the player. One that is, is under *Later*.

#### 22. A program can let its target go, by a distance it states

```
LET GO
  if target distance is > 120 m
    drop target
FIGHT
  if this has no target
    target = enemy
      sort by distance low first
```

- **`target distance is > N m`** is a question, in the form `armour is < N %` has: how far the target this flier holds
  is from it. With no target it is false.
- **`drop target`** is an action. From that line on the flier has no target, so a pick below it in the same cycle picks
  again.

*The owner's, 2026-12-30:* "The program should switch target to the closest one if the current one is beyond some limit
for example." That it is a question and an action, and not one word that switches, is ***my call***: the pick the
program already has then chooses what comes next, by any `where` and `sort by` and not only the closest.

A bot's program may use them, and so may a swarm's. Nothing else about a target changes: one that is held is kept until
it is down, the program drops it, or, for a drone, it is no longer seen.

*Why:* it is how a chase ends, said by the program and by no rule of a tactic. A drone whose program has the limit
turns from a bot that got far enough away to the nearest one. A bot whose program has it leaves a drone that slipped
away and takes another, which is what lets the drone come back to be picked as the most damaged.
*Where it was before:* the review set `drop target` aside, since picking again measured worse against drones that are
all alike and all stay. A swarm whose drones break distance is what brings it back (Decision 12).
*As built:* a flier holds one target through a whole run, so a pick below the line in the same run replaces what was dropped, and a run that
drops and picks the same thing again goes on with the same fight.
*The fault it invites:* a limit shorter than the weapon's reach drops a target the bot could still hit, and a pick that
takes the same drone again changes nothing. The replay names the rule that dropped a target, as it names the rule that
picked it.

### What a vessel has to write with

#### 20. Tactics and words are found, and the vessel begins with `head on` and `retreat`

**Replaces Decision 14**, "the new words wait for the story as the fight's do". *The owner's ruling 7.*

- **What can be found:** `circle` and `break distance`, the tag `aims`, the questions `if any` and `target distance`,
  the action `drop target`, and the number on a tactic (Decision 11). Everything a fighter can say today stays as it is, opened with the fight, and with it
  come `tactics =`, `head on` and `retreat`, which Basic Fighter needs.
- **How one is found.** When a craft comes home from a fight that was not lost, having landed scrap of a downed drone,
  the vessel gains every tactic and word that swarm's program used and the vessel lacks. Until salvaging is designed,
  landed scrap is what "salvaged" means. ***My call**, from the owner's second form:* "if the seed put a program with
  the keyword into enemy and it was salvaged". The player then sees the drones do the new thing before the vessel can.
  Chance has no part in it yet, since each shipped site has one swarm (Decision 21).
- **The first find is `circle`.** The Ship Wreck's swarm circles, so the first fight brought home opens it. This is the
  owner's "first word will be opened after first mission".
- **What is found is the vessel's, and saved.** It is world state: a set of ids. The save moves a version, and the
  demo's checkpoints are recorded again. A find is never lost, and a refit, a new bot or a lost crew does not change it.
- **The kernel decides it, at the docking**, from the run, as it applies what a trip broke. It is no story flag and no
  screen records it.
- **What is not found is not offered and not accepted.** The Programs view leaves it out, a shipped program that uses
  it is not listed, and a command that writes a program using it is refused in the player's words. Nothing found is
  ever closed again, so no bot can keep a program that has become unwritable.
- **The report says what was found**, as a line of its own, and the Programs view marks what is new.
- **Where it applies.** In a scenario with story locks. In Sandbox everything is found from the start, as every site is
  open there. ***My call.***

*As built:* the second swarm's site waits for the first one's finds, by `scan.after` in the content. A trip that taught nothing
new says nothing of it in its report. A block in the Programs view reads `NEW` until a program of the player's says the word.

*Why found and not given:* a new tactic is then a reward of a fight won, and the enemy that used it has already shown
what it is for.
*Why the vessel's and never a fitting's:* a program is for a purpose and not for a build. A word that a fitting
brought would, on a bot without it, pick nothing and keep the bot aboard.

#### 21. Withdrawn: a site's swarm flies one program

A revision of 2026-12-30 let a site's swarm name a list of programs, with the trip's seed picking one, so that a find
could come by chance. **The owner ruled the same day that the second site has one swarm**, so no shipped site would use
a list, and it is not built. It is under *Later*.

### The enemies

#### 12. A second swarm ships at a site of its own: a bit stronger, and its drones give ground when hurt

```
LET GO
  if target distance is > 90 m
    drop target
GIVE GROUND
  if this is hurt
    if any enemy
        where aims = this
        where distance < 60 m
      tactics = break distance
      exit
HUNT
  tactics = circle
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

The text above is a sketch. It is written in the player's language with the player's words and tactics, as `guard` is,
and its exact rules are the builder's, held to the tests below. **`this is hurt` is no word of the language**: a drone
has one strength and no armour, so `armour is < N %` reads 0 on it, and what the line asks in its place is the
builder's to settle. *Settled, 2026-12-30:* on a drone `armour` reads the share of its strength that is left, and the line is `armour is < 50 %`. Without it a drone would run from the first shot.

*The owner's ruling 6:* it ships at a second site, which has this one swarm, "just a bit stronger" than the Ship
Wreck's. How much stronger is a placeholder until the tuning pass.

*Revised 2026-12-30, **my call**:* the draft's second swarm hunted whoever shot it. This one also gives ground, and lets
a far target go. Against drones that slip away when hurt, two bots on one drone down it before it gets away, and a bot
that picks the most damaged finishes the one that came back. That is what makes the owner's "target most damaged or
focus on one enemy" pay because of how the enemy behaves, and not only because of its numbers. If the owner meant the
second swarm to be `guard` with stronger drones and nothing more, this decision shrinks to that, and the finds of
Decision 20 need another swarm to come from.
*Why a second enemy at all:* only an enemy that behaves differently makes a different program the right one.
*What it gives when beaten:* `break distance`, `aims`, `if any`, `target distance`, `drop target` and the number on a tactic, by
Decision 20, all at once.
*The rule it is held to:* Decision 1's third and fourth tests. If the program best against `guard` is best against this
too, it does not ship as it is.

#### 13. Each tactic and each word ships in a preset that uses it

Beside Basic Fighter, a preset for a pair that switches places, one that focuses, and one that stands off (Decision 11). A preset is
listed once everything it uses has been found.

*Why:* `docs/design/programming.md` §1.2 and §3.3: a player who does not program plays with presets, and a player who
does learns a word from a program that works.

#### 14. Replaced by Decision 20

The draft opened the new words with the fight's story flag.

## Calls to check

Made on 2026-12-30 by the session that wrote this revision. The owner approved the document with them in it, and none
was ruled on one by one.

1. A drone sees a bot outside the ring only while that bot has a drone **in reach of its gun** (Decision 2).
2. `break distance` flies **away from the bot's own target**, and the bot keeps the target and keeps firing while in
   reach (Decision 16).
3. With no tactic said, a bot flies **head on** (Decision 17), so Basic Fighter's fights change in step 1.
4. A retreating bot **keeps its target and fires while in reach**, `retreat` **wins over** `return to craft`, and
   `return to craft` stays the flight that unloads and is asked again (Decision 18).
5. Letting a target go is **a question and an action**, `target distance is > N m` and `drop target`, and the pick the
   program already has chooses the next one (Decision 22).
6. A find is **every tactic and word the beaten swarm's program used**, on a fight not lost that landed scrap
   (Decision 20).
7. Finds are held **in a scenario with story locks**, and Sandbox has everything from the start (Decision 20).
8. The second swarm **gives ground and lets a far target go**, and is not only stronger, so that focus and most damaged
   pay and the finds have a swarm to come from (Decision 12).
9. The new words are **a fighter's alone** for now (Decision 18).
10. A fourth test: **focus wins at one swarm and not at another** (Decision 1).
11. A fourth tuning target: **the first fight is won with nothing written** (Decision 3).

## What is built, in order

Each step is a ticket with a plan of its own. The owner chose this order on 2026-12-30.

1. **Tactics.** *Built, 2026-12-30 (issue #161).* `tactics =`, the four tactics, and who a drone sees (Decisions 2, 15, 16, 17, 18 and 19). Held by
   tests of what each does, and by none of who wins. A new ticket, which takes Decision 2 from #145.
2. **The simulation of a fight.** *Built, 2026-12-30 (issue #147).* Decision 6.
3. **The questions, letting a target go, the finds and the second swarm.** *Built, 2026-12-30 (issue #148).* Decisions 8, 9, 12, 13, 20 and 22. Ticket
   #148, rewritten.
4. **The tuning pass, and its tests.** *Built, 2026-12-30 (issue #145).* Decisions 1 and 3. The reasons are in `docs/design/balance.md`, *Fights*.
5. **A number on a tactic.** *Built, 2026-12-30 (issue #149).* Decision 11, as a find.

**Until mid-January 2027 the Medium tests, the Slow tests and `tools/replay-diff.sh` are parked**, by the owner. Steps 1
to 3 change the fight's code in the kernel. What each merges without those runs is owed, and its pull request says so.

## Later, each with what would bring it back

- **Tactics the player writes.** The owner, 2026-12-30: "we could allow adding own tactics, for example in python, and
  this will bring some similarity to 'C-bots'." A tactic would then be a small program that says where the thrusters
  point on each tick, in a text language (#130), flown by the kernel under the rules every tactic is: whole numbers, no
  clock and no chance. It comes back with #130.
- **The story of the first fight.** The owner's fight that is not expected, with weapons carried just in case, and the
  discovery that ships lost in faster strata are mostly the work of rogue AI or pirate bots. The campaign's DIRECTIVE
  11 sends the player to a wreck that is known to be guarded, so that lesson would change. It needs a site that is not
  a fight by its name, and a crew that is not all fighters, which the fight spec's Decision 19 rules out today. It is a
  design of its own, with `docs/design/story.md`.
- **Dents that are kept.** Ticket #158, if numbers alone cannot make a retreat a real choice.
- **An enemy that can strand a bot**, by breaking its thruster first. A trait of one enemy, and not a rule of every
  fight.
- **Sniper drones and bots.** A swarm of two makes needs a program for each make, and `make` as a tag of `enemy`. It
  comes back with the first site whose swarm has two kinds of drone. The owner's view stands: a sniper's own program is
  plain, and what it is for is to make the rest of the crew's programs harder.
- **Bait and tank.** They measured worse than two bots fighting alike, because each bot has one plate and a plate is
  whole or broken. They come back with armour that differs between bots, with #158, or with a third bot.
- **Formations.** A site takes two bots, so a formation is a pair, and nothing in a fight depends on where a bot is
  among its friends. They come back with a site for three or four, as tactics that fly round a friend, and with a rule
  that makes place matter: splash on a heavy shot, or a screen fitting in the defense socket.
- **`friend` as a kind, and a name for one friend.** The question for a crew of three.
- **More about the target that is held** than how far it is: its strength, and whom it aims at.
- **A find that comes by chance.** A site whose swarm flies one of several programs, picked by the trip's seed, so that
  what a fight can teach differs from trip to trip with no roll during one. The owner's "probably chance". It comes
  back with a site that has two kinds of swarm.
- **A count, and a count against a count.** "More of them than of us."
- **A bot that holds its fire, and a place to hold by** (the ship, the craft). The owner ruled on 2026-12-30 that a
  tactic stops no gun.
- **The swarm's program as a find**, to read and to copy, and the drones' reasons in a replay.
- **A crew against its own copy** (#153), which needs a bot as an enemy.
- **The station and the wreck.** A circle, a ring and a distance in a straight line are open space's. What a tactic
  means behind a wall is theirs to settle.

## Documents that change with the build

- `2026-12-27-bots-fight-a-drone-swarm-design.md`: a note at its Decisions 10, 11, 13 and 17 naming what replaced or
  added to each.
- `docs/design/programming.md`: the tactic, the tag, the two questions and `drop target`, and that tactics and words are
  found.
- `docs/design/game-design.md`: what a tactic is and that the vessel finds them, in §5.13 and the glossary (*Tactic*,
  *Find*); a revision note.
- `docs/design/balance.md`: the tuned numbers and the targets they were tuned to, with step 4.
- `docs/design/mission-monitor.md`: how each tactic is drawn, and the line of a find in a report.
- The nested `CLAUDE.md` files of the code each step touches, as an invariant and a pointer here.
- Issues #129, #132, #145, #147, #148, #149 and #153, with what this leaves each, once this is approved.

## Constraints

- **The kernel keeps its rules.** Whole numbers, no Godot, declaration order. Each tactic rounds down where it rounds
  and says so.
- **A fight is still a pure function** of the site, the crew, the builds, the programs and the seed, worked out at the
  launch and never saved. What a trip found is applied at the docking and not before, as what it broke is, or a find
  would tell the player how a fight ends.
- **Mining trips come out the same**, by `tools/replay-diff.sh`, when it is run again. Fights do not, from step 1.
- **The save moves a version in step 3**, for what the vessel has found, and in no other step. A program is saved in
  the form it is written in.
- **The publisher's demo does not change.** Everything here waits behind the fight's flag in the campaign, and the
  demo ends before it is recorded.
- **The campaign's lessons 10 and 11 still play through** with Basic Fighter flying head on. The second asks for a crew
  home from the Ship Wreck, and `DemoPlaythrough` plays it.

## Non-goals

- Tactics the player writes, snipers, roles, formations, friends, or any word under *Later*.
- A third bot at a fight, a swarm of two makes, a station or a wreck.
- Damage kept between trips (#158).
- The story of the first fight.
- The whole-language review of #129. This adds what a fight needs and leaves the rest for it.
- A fight steered by hand, paused to give orders, or decided by a roll.

## Anti-goals

- **A tactic or a word that wins alone.** If one line added to Basic Fighter is best everywhere, the feature has failed
  whatever else it does.
- **Two programs nobody can read together.** A pair's to-and-fro has to be told in the replay as plainly as one bot's.
- **A player who must program to fight.** Presets are enough to play.
- **A tactic that is a hidden rule.** What a bot flies is what its program last said, or head on, and the replay names
  the rule.
- **A mining trip, or the demo, that changed.**

## Left to the builder

- The exact sums of `head on` and `break distance` in `Steering`, beside `Circle` and `Reach`, and how a change of
  tactic within one fight is kept on the run, so that the monitor and the replay can say which tactic a flier flew at
  any tick and which rule set it.
- The saved and authored form of `tactics =`, of `retreat` and of `if any`, how `if any` hangs its `where` lines in
  the tree, since a stage hangs only under a target today, and what block the editor draws for each.
- What a bot that breaks distance does at the edge of the field, and whether a drone may break distance past its ring.
- What `retreat` is to a drone, which has no craft. No shipped swarm says it.
- What "hurt" reads on a drone, for the second swarm, and the limits of the number in `target distance`.
- How the nineteen other swarms of a simulation are seeded, so that the same choice of crew meets the same twenty.
- The second site's place, numbers and name, as placeholders, and how it is opened in the campaign. It must not be
  reachable before the Ship Wreck has been fought, or the first find is not `circle`. Today a site waits for a story
  flag, and only one site may be found by the scan.
- Which swarm's program uses a number on a tactic, so that step 5's find has somewhere to come from. *Settled: the Lost Freighter's hurt drones (Decision 11).*
- The wording of the report's line for a find, and of a refusal, in the house style.
- Whether a load of scrap is asked on every tick, and what that costs a run.

## Done when

- **Step 1.** On the default vessel, a fighter's program sets a tactic in the Programs view, and the Mission Monitor
  shows the bot fly head on, circle and break distance as its rules say. A bot that retreats stays aboard with its
  program off, a retreat its program stops saying is called off on the way, and a bot that returns with scrap flies
  out again. A bot that shoots from outside the ring is seen, and one that broke distance, is
  out of the ring and has no drone in reach is not. The replay names the rule behind each tactic.
- **Step 2.** A player changes one line of a fighter's program, simulates it against twenty swarms, and reads that it
  did better or worse. The same crew meets the same twenty every time.
- **Step 3.** In the campaign, a vessel that has fought nothing is offered `head on` and `retreat` alone. The first fight brought
  home opens `circle`, and the report says so. A second site's swarm gives ground, and beating it opens what it used.
  A pair on the switching program is let go in turn by drones whose program has a limit, and a bot whose program has
  one leaves a drone that slipped away and picks again. The replay names the rule behind each. The finds survive a save
  and a load.
- **Step 4.** The four tests of Decision 1 pass over the shipped content, and `docs/design/balance.md` says what the
  numbers were tuned to.
- **Step 5.** A tactic takes a number, and no number added alone to Basic Fighter is best against every shipped swarm.
- The quick tests pass at every step, the demo's checkpoints verify, and each pull request says which long runs it owes.
- Each step under *What is built* has a ticket.
