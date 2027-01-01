# A Crew Shares Its Targets, and an Analyzer Reads an Enemy: Design

Date: 2027-01-01
Status: **Designed, not built.** The idea and twenty-two rulings are the owner's, in conversation on 2027-01-01 (*The owner's rulings*, below). Every
decision not marked as one of those is its author's proposal. Every call that was put to the owner has been ruled on. No number in it is tuned.
Tickets: none yet. It touches #129 (the language is to get smaller), #130 (a text language, where formulas are left to), #145 (the fight's
numbers) and #158 (dents that are kept).
Adds to: `2026-12-27-bots-fight-a-drone-swarm-design.md` ("the fight spec") and `2026-12-29-fighter-programs-worth-writing-design.md` ("the
fighter programs spec"), and brings back three things from their *Later* lists.

## Summary

Three things, each of which is worth little without the next.

1. **A variable is a target the whole crew holds, under a name the player gives it.** One bot picks an enemy into `crew.priority_target`, and the
   others take it as their own target. It is written in the blocks a target already has, so the language gains no block.
2. **An analyzer reads what a gun alone cannot.** A bot with one in its sensor socket can pick by an enemy's firepower, its ranges, its shield, its
   armour and what it carries. The other bots cannot, which is why one bot picks for the crew. They read one number, `threat`, which mixes how
   tough an enemy is with how hard it hits.
3. **A shield comes back and armour does not, and a gun does not do the same to both.** Without that every drone of a swarm is the same, and an
   analyzer would have nothing to say.

None of it is there when the player first fights. It is found in the drones of a swarm that uses it, as a fighter's other words are.

## The owner's rulings, 2027-01-01

| | Asked or said | Ruling |
|---|---|---|
| 1 | The idea | Bots work in a common space of variables. A commander bot sets one, such as `priority_target`, and the others check it and go for that target. The player chooses the names. The commander may carry analysis equipment, and only a bot that has it can select by what it reads. |
| 2 | Is this for every player? | No. "This is advanced game mechanics, and not pushed on the player from the start." |
| 3 | What if two bots write the same name? | "Bug, player made it, player will suffer." No rule protects the player from it. |
| 4 | How long does a variable live? | "Variables don't carry over between missions." |
| 5 | What does a later bot read, this tick's value or the tick's first? | By slot number: bots decide in slot order and each reads what stands. "It will also solve lock number problem." |
| 6 | What does the equipment read? | "DPS, firing distance, toughness (shield/armour), has equipment (scanner, weapon, some buffing field device in the future maybe)." |
| 7 | How do shield and armour differ? | "Shield regenerates, armour doesn't; weapons differ against each." |
| 8 | How is a variable told from a word of the language? | By a prefix on the player's own names. Of a symbol and a word, the owner chose the word: `crew.` |
| 9 | Should a program say which variables it sets and reads? | Yes. "Keep the SETS / READS line." |
| 10 | Is a variable declared? | No. "No declaration is fine, keep it." |
| 11 | Is "variable" the word the player reads? | Yes. "Keep the word variable." |
| 12 | What does a set line do to a variable that holds something, and how long is a value kept? | It overwrites, every time the line is reached. The value is "kept until the run ends": until it is set again or the mission is over. |
| 13 | What is the fitting called? | "Analyser", of Threat Sensor, Scanner and Analyser. It is spelled Analyzer here, as the GDD spells its Forensic Analyzer and as the owner wrote it afterwards. |
| 14 | How is an enemy's DPS read? | As `firepower`, by the second, with a decimal. |
| 15 | Which of a gun's ranges is read? | The "optimal range", and with it a "'fall-off' range or similar word" in place of a fixed three times the optimal: "analyzer can read it too". The rule of a shot stays as it is. |
| 16 | Who reads an enemy's `strength` once there are shields? | "Replace it with 'threat' - combination of toughness and damage. So, simple programs may target tanky enemy until improved." |
| 17 | How does `threat` combine the two? | Toughness times firepower. One that cannot fire reads 0. |
| 18 | What of a bot whose program asks for equipment it does not have? | It flies, its picks find nothing and the replay says why. And: "for the bot without equipment required by a program, we could display a warning sign." |
| 19 | How does a shield come back? | After a rest without a hit, a number of ticks that each drone has. A rest of 0 is a steady trickle. |
| 20 | May the shipped guns differ against armour? | No. Both keep a whole share against armour and differ only against a shield. |
| 21 | Do bots get shields? | Not yet. Drones get them first. |
| 22 | What opens the analyzer? | The first property it reads that is found, and no story flag. |
| 23 | Does the analyzer read the total, and may a program add properties up? | "Let's live for now with armour, shield and 'toughness' as their sum." Formulas such as `shield * 2 + armour` are noted on #130: "we could push those into python, where player could develop his own keywords that are calculated in python language." |

## Goal

A crew can fight as one: the bot that knows most about the enemy chooses, and the rest follow it. Knowing more is bought with equipment, and it can
be shot off.

The player who never writes this loses nothing. The presets that ship today go on working as they do, on the sites that ship today.

## Source material

- The conversation of 2027-01-01, whose rulings are above.
- `docs/design/programming.md` §4.1, the row *Robot group*: "Formation priorities, shared retreat rules, evidence handling, hauler
  coordination". This is the first of it to be designed.
- The fighter programs spec. Decision 1 is what any new word is measured by: no one program is best against every swarm. Decisions 8, 9 and 22
  are the blocks this design reuses (`aims`, `if any`, `drop target`). Decision 20 is how a word is found. Its *Later* list names what this brings
  back: a swarm of two makes of drone, and a reason to tell them apart.
- The fight spec: Decision 4 (a fitting is whole or broken, and the order they break in), Decision 13 (the drones run a program of the same
  language), and its *Later*, "Sensors", for the socket that has nothing to fit.
- `2026-12-21-target-picker-design.md`: a target is a kind, `where` lines and `sort by` lines, and one pure function picks.
- `2026-12-25-bot-equipment-and-robotics-design.md`: both frames have a sensor socket, which reads `NOTHING TO FIT YET`.

## What exists today, as read on 2027-01-01

- **A crew already shares one thing, `locks`.** It is how many other bots of the crew hold a thing as their target, and the preset Focus Fire sorts by
  it to put two guns on one drone (`catalog/programs.json`). It says how many, and not who or why.
- **Bots decide one after another, in crew order, and a later bot reads what an earlier one just chose** (`FieldTrip`'s loop; `FieldTrip.Locks`
  counts the targets as they stand). Only the flying and the shots are worked out from where everybody was as the tick began. The drones decide
  after all the bots.
- **A program remembers one thing, the target its bot holds.** It is kept until the thing is gone or the program drops it, and a target line
  reached while one is held changes nothing. A tactic is said again on every tick and kept nowhere.
- **Every bot reads the same of an enemy**: `strength` (the damage it can still take), `distance`, `locks`, and `aims`, which is found
  (`catalog/targets.json`).
- **A drone is plain numbers**: an acceleration, a weapon, a strength and the scrap it leaves. All drones of a swarm are alike and run one program
  (`catalog/strata.json`).
- **A fight takes two bots.** Both fight sites have a `botLimit` of 2 and the pad's craft has two bays.
- **The sensor socket is empty on every bot.** Damage goes through a bot's parts in one order: armour, camouflage, tool, sensor, power, thruster
  (`BotDamage.Rank`).
- **A word is found or open, and content says which.** A property or a tactic marked `find` is closed until a crew brings home scrap of a drone whose
  program uses it. The loader refuses a `find` that no swarm's program uses, since nothing could ever open it (`ProgramFinds`).
- **A trip is worked out again whenever it is read** (`FieldRun`), from the site, the crew as it left and the seed. Nothing of a trip under way is
  saved.

## Non-goals

- A variable that holds a number or a yes and no. *Later* says what would bring one back.
- A third bay. The design works with two bots and says where a third would add to it.
- How far a bot sees. An analyzer reads more about an enemy. It does not decide which enemies there are to read.
- A shield on a bot. Drones get shields first (the owner's ruling 21; *Later*).
- A new rule for what a shot loses with distance. The owner spoke of a bell curve and set it aside (ruling 15).
- A device that strengthens the fliers near it. The owner named it as a possibility, and `has` (Decision 9) leaves room for it.
- Anything for miners. Decision 5 says why they are not kept out.

## Decisions

### Variables

#### 1. A variable is a target the whole crew holds

A bot has one target of its own. A crew may have more, each under a name. A variable holds one thing, which is a kind and a number as every target
is, or it holds nothing.

It is set and kept as a variable is anywhere (the owner's ruling 12):

- **A line that sets it picks every time it is reached, and overwrites what was there.** A pick that finds nothing leaves it empty.
- **What it holds is kept until it is set again or the mission ends.** No tick empties it, and a commander that is down sets it no more.
- It reads empty once its thing is gone: the drone is down, the heap is loaded, the rock is cut away.
- `drop` empties it by the program's choice.

**This is not the rule of a bot's own target**, whose line changes nothing while a target is held. A program that sets a variable on every tick
picks on every tick.

*Why a target and not any value:* a target is what the owner's example shares, and the language already has every block that handles one. A number
would need arithmetic and a comparison of two values, neither of which the language has, and #129 is to make it smaller.
*Why it overwrites:* it is what the word says. A line that reads `crew.priority_target = enemy` and now and then does nothing would have to be
explained to everybody who knows what a variable is.
*What it leaves to the player:* a commander that sorts by shield changes its mind as each shield comes back, and the crew chases it. To hold a
choice, the set line goes under an `if`, as in Decision 2. Both are then a program the player can write: a commander that thinks again on every
tick, and one that stays on what it chose.
*What was rejected:* a variable that a line sets only while it is empty, as a bot's own target is. It was this spec's first draft.
*What was rejected:* one fixed mark with no name. Decision 11 gives a reason for two the day guns differ: one target for the gun that breaks shields
and one for the gun that breaks armour.

#### 2. A variable is written and read in the blocks a target has

A name may stand in three lists that exist:

| Where | Today | With a variable |
|---|---|---|
| Left of a target line | `target = enemy` and its stages | `crew.priority_target = enemy` and its stages |
| The kind, in a target line and in `if any` | `enemy`, `scrap` | `target = crew.priority_target`, `if any crew.priority_target` |
| The `drop` line | `drop target` | `drop crew.priority_target` |

As a kind, a variable is a list of one thing or of none, so `where` lines under it work as they do under `enemy`: `target = crew.priority_target` with
`where distance < 120 m` takes it only when it is near.

A commander and a follower then read like this:

```
The commander                               The follower

MARK                                        FOLLOW
  if this has no target                       if any crew.priority_target
    crew.priority_target = enemy                drop target
      sort by shield low first                  target = crew.priority_target
      sort by distance low first            ALONE
    target = crew.priority_target             if this has no target
                                                target = enemy
                                                  sort by distance low first
```

The commander picks only when it has no target of its own, and takes what it picked, which it keeps as every bot keeps a target. So the variable
is set once for each drone and stays on it until that drone is down. Without the `if` the commander would pick again on every tick.

The follower drops and takes on every tick. That is one fight and one leg, by the fighter programs spec's Decision 22. The rule ALONE is what the
follower does when nobody marks.

*Why no new block:* the fighter's palette was counted at eleven blocks and then given five more. This gives it none.
*What was rejected:* a `set` and a `get` block. They would be a second way to say what a target line says.

#### 3. Each reads what stands, in slot order (the owner's rulings 3 and 5)

Nothing is held back to the end of a tick. A bot in a later slot reads what the bots before it wrote on this tick. A bot in an earlier slot reads
what was left on the tick before. So a commander belongs in the first slot, and nothing tells the player so.

Two bots that set one name are not an error. Each overwrites the other. Within a tick the bots between the two read the earlier one's pick and
the bots after both read the later one's, and on the next tick it is the same again. Either may drop it. What the crew then does is what the
player wrote.

Each crew has variables of its own. A bot's program cannot read a swarm's, and a drone's cannot read the crew's.

*Why this is safe:* it is the order `locks` has always been read in, so no rule of a tick changes. Shots are still worked out together and land
together.

#### 4. A variable lives for one trip (the owner's ruling 4)

Every variable is empty at the launch. It is part of the working out of the trip, as a bot's target is, and is never saved. A simulation starts
with them empty too, so it flies what the real trip would.

A name is part of a program's text and is saved with the program, as every step is.

#### 5. A name is the player's, it is written `crew.` and a name, and nothing declares it

**Every variable is printed with `crew.` before its name** (the owner's ruling 8): `crew.priority_target`. The player types the name and the editor
puts the prefix there. In a saved program the name stands in a field of its own, so the prefix is how a variable is printed and no part of what is
stored.

*Why a prefix:* a name can then never be mistaken for a word of the language, and no rule has to forbid `target` or the name of a kind. A word
the language gains later cannot collide with a name some player has saved. It is the reason an authored id carries `user:`, which no catalog id
can.
*Why on the player's names and not on the words:* the words are in every program, preset, test and document there is.
*Why a word and not a symbol:* `crew.` says whose the variable is, which is why another bot can read it. The language has no symbol of that kind
today, and says `this` for the bot itself, which leaves `this.` for a variable of a bot's own. It also reads as written in the text language of
#130.

**A variable is there from the first line that uses it** (the owner's ruling 10). Each of the three lists ends in `NEW NAME`, and offers every name that any program for
the same work uses. So the follower's editor offers what the commander's program sets, and a name is seldom typed twice. With the last line that
uses it, a name is gone.

*Why no declaration:* there is one kind of variable, so a declaration would say nothing but the name. The names have to agree across two programs,
each checked by itself, so a declaration in one helps nothing in the other. A list of names kept by the vessel would be new saved state, with ids,
renaming and a rule for deleting a name in use, and the presets' names would have to be declared in content.

**A program says what it sets and what it reads** (the owner's ruling 9), under its title, and the launch says the same for each bay:

```
COMMANDER      SETS crew.priority_target
FOLLOWER       READS crew.priority_target
```

It is worked out from the program's lines and kept nowhere. It is what a declaration would have been good for: the player sees whether two programs
fit each other. Nothing checks that they do, and a name nobody sets is always empty.

The limits are `ProgramCheck`'s, as every limit is:

- A name is 1 to 24 characters, as a rule's name is. Two names that differ only in capitals are one.
- A program may use at most 8.

Once found, variables are offered to every bot's program, a miner's too. A rule that kept them to fighters would be one more rule, and the picker is
the same. Nothing is promised about what a miner gains, and nothing is measured for it.

### The analyzer

#### 6. One analyzer ships, and it says what it reads

A fitting for the sensor socket, `analyzer_mk1`, *Analyzer Mk1* (the owner's ruling 13). Content lists the properties it reads, so a later one can
read more or fewer. It has a mass, a power draw, a cost and a strength as every fitting has, and all four are tuning's.

*Why not a scanner:* in this game a scan is what the vessel's computer does to find a site (GDD §5.9). The GDD's Forensic Analyzer is a system
of the vessel, and this is a fitting of a bot.
*Why the sensor socket:* the commander keeps its gun, so a crew of two is not cut to one gun. The analyzer costs mass and power, and a bot that
carries it flies slower or needs a bigger core.
*Why it can be lost:* the part in the sensor socket stands after the tool in the order parts break. A hurt commander goes blind before it stops
flying.

#### 7. Every bot reads `threat`, and a bot with a whole analyzer reads seven more things (the owner's rulings 6, 14 to 17 and 23)

They are properties of `enemy`, used in `where` and `sort by` lines.

**`threat` takes the place of `strength`** (ruling 16). It is the one thing every bot reads about how dangerous an enemy is, and it mixes two
things: how much the enemy can still take and how much it deals. A program that goes for the highest threat therefore goes for a drone that is
hard to bring down as readily as for one that hits hard, and cannot tell which it has. That is the owner's point: a simple program may shoot at
the tank, until the player fits an analyzer and writes a better one.

`threat` is an enemy's toughness times its firepower (ruling 17), both as the table below has them. It is roughly the damage it will
deal before it is down. A drone of the Ship Wreck that is whole reads 315 × 11.25, which is 3,543. One that cannot fire reads 0, so a program
that sorts by threat low first goes for a disarmed enemy.

*What was rejected:* a sum. It would need a weight for each half, which tuning would have to choose and nobody could explain to the player.

`strength` is then no property of `enemy`. What it measured is `toughness`, which takes an analyzer to read. The shipped programs that sort by
`strength`, the preset Focus Fire and the Ship Wreck drones' own, sort by `threat` instead. While all drones of a swarm are alike, that is the
same order.

What the analyzer reads:

| Property | What it is | Unit |
|---|---|---|
| `firepower` | What its weapon deals in a second of firing at its best range: the damage of a shot over the ticks between shots. A Pulse Gun reads 17.5 and a Rail Gun 13.3. 0 when it cannot fire. | count, with a decimal |
| `best range` | The furthest a whole shot of its weapon lands. 0 when it cannot fire. | m |
| `fall-off range` | Where a shot of its weapon has fallen off to nothing. 0 when it cannot fire. | m |
| `shield` | What is left of its shield now. 0 for one without a shield. | count |
| `armour` | The damage it can still take that will not come back: everything under its shield. | count |
| `toughness` | All it can still take: its shield as it stands and its armour. | count |
| `has` | What it carries that is whole: `weapon`, `analyzer`. Decision 9. | tag |

*Why `toughness` is a property:* a line names one property and cannot add two up (ruling 23), and the one nearest to down is what a crew most often
wants. Any other weighing of shield against armour waits for #130 (*Later*).
*Why firepower has a decimal:* a tick is a second, so this is the owner's DPS as every player knows it. It is kept in thousandths, as kilograms
are, so the kernel still holds no fraction.
*Why rated firepower and not what it is doing:* what a shot does depends on the range and on how fast the target crosses, and changes with every
tick. A pick by it would change as often.
*Why `best range`:* it is the owner's "optimal range" under the name the language already has, in `tactics = head on at 120 % of best range`.
*Why `fall-off range`:* it is the weapon's far range, which content already gives every gun and no screen has named yet. Each gun has its own, so
nothing assumes it is three times the best.

**The rule of a shot does not change** (ruling 15). A shot still loses damage in a straight line from the best range to the fall-off range
(`Gunnery`). The analyzer reads two numbers that every gun has today.

The replay and the report show every one of these for every flier, analyzer or no analyzer. An analyzer is about what a program may ask during
the fight. What the player may look at afterwards is not limited by it.

#### 8. Without a whole analyzer, a pick that asks for one finds nothing, and the bot wears a warning sign (the owner's ruling 18)

A target line or an `if any` with a stage that names a property an analyzer reads finds nothing when the bot has no whole analyzer that reads that
property. This is one rule for a bot that never had one and for one whose analyzer was broken a moment ago.

Such a bot is not refused at the launch. Its replay says why the pick found nothing.

**A bot that keeps a program it is not equipped for shows a warning sign**, in the warning colour, wherever the bot is listed before it flies:
its row and its card in Robotics, and its bay at the launch. Under the pointer the sign says what is missing, `PROGRAM ASKS FOR AN ANALYZER`,
or `ANALYZER IS BROKEN`. It stops nothing.

What a program asks for is worked out from its lines, as what it sets and reads is (Decision 5), and kept nowhere. The rule is of equipment and
not of the analyzer alone, so the next fitting that gives a program words gets the sign for nothing.

*Why a sign and not a refusal:* a bot that lacks an analyzer can still fight by the lines that ask for none, and a program with a fallback rule
is written for exactly that. A site refuses a bot without camouflage because that bot can do nothing there at all.
*What was rejected:* skipping the stage. A `sort by` left out picks another enemy, and the program would then do something it does not say.
*What was rejected:* refusing the launch. An analyzer can break in the fight, so the trip needs an answer anyway, and two answers would differ
one day.

#### 9. `has` is a tag that holds several values

A flier has a weapon and an analyzer at once, where `aims` has one value. So for `has`, `=` asks whether the value is among them and `!=` whether
it is not: `where has = analyzer` is how a program goes for the other side's commander first.

Only what is whole and working counts. A bot whose gun is broken reads `has != weapon`. A drone's equipment is whole until the drone is down.

A value is added with each kind of equipment that a program has a reason to ask about. The owner's field device would be the third.

### Shields

#### 10. A drone may have a shield, which comes back after a rest (the owner's rulings 7 and 19)

A drone's numbers may include a shield: how much it holds, how much it regains a tick, and how many ticks it must go without being hit before it
regains. A shot lands on the shield first. What the shield cannot take goes on to the drone's strength, which never comes back.

A shield regains at the end of a tick, after that tick's shots have landed. A rest of 0 is a shield that regains on every tick.

*Why a rest before it regains:* it gives two ways to beat a shield that the player can program. Keep hitting it, which is focus fire and a fast
gun. Or break it and finish before it returns. With a steady trickle there is only the first.

#### 11. A weapon says what share of its damage a shield takes, and what share armour takes

Two shares in permille, applied after the range's and the following's (`Gunnery.Shares`). A shot that breaks a shield spends what the shield took,
and the rest goes on at the armour's share.

**Both shipped guns keep a whole share against armour** (the owner's ruling 20). The drones of the Ship Wreck and the Lost Freighter have no shield, so neither fight
changes by one number. The campaign's seed was chosen from some 2,500 for the two fights it gives (`2026-12-31-three-drones-and-a-lower-line-design.md`,
Decision 4), and `FightNumbersTests` holds the rest.

The guns differ in their share against a shield. Which gun is the better against one, and by how much, is tuning's. The rest in Decision 10 already
favours the Pulse Gun, which fires every 2 ticks where the Rail Gun fires every 6.

### The enemy that teaches it

#### 12. A swarm may have two makes of drone, and a third site has one that is led

A swarm may list more than one make of drone, each with its numbers, how many of it there are and the program it runs. This is the fighter programs
spec's "sniper drones" under *Later*, brought back without its `make` tag: `has` tells a commander from the rest.

A third fight site is found after the Lost Freighter, as the freighter is found after the wreck. Its swarm has:

- a **lead drone** with an analyzer, whose program picks into a variable;
- **escorts** whose program takes that variable as their target, and some of which have shields.

The lead picks by what its analyzer reads of the bots, for example the one with the most firepower.

*What it asks of the player:* kill the lead first and the escorts fight each for itself. Break the shielded ones together or not at all. Neither
can be written without what this site teaches, which is the point of it.

The site's name, its place in the story and every number of its drones are open.

#### 13. Variables, the analyzer's properties and the analyzer are found there (the owner's rulings 2 and 22)

- **Variables** are a fifth word of the language's own in `ProgramFinds`, found as `if any` and `drop target` are.
- **The seven properties** are marked `find` in `catalog/targets.json`. The lead's and the escorts' programs use them, which the loader requires.
- **The analyzer** may be built once any property it reads has been found. One with nothing to read would be dead weight that the player could
  buy.

`threat` is not found. It is there from the first fight, as `strength` is today.

In Sandbox all of it is open, as every found word is.

The first fight at that site is flown without any of this, as the first fight at the wreck is flown without `aims`. It has to be winnable that
way, at a price.

### The player can find out

#### 14. The replay says who set what

- Setting and dropping a variable are causes in the trace, as a pick is. The sentence under a replay names the variable and the bot that set it:
  a follower "goes for drone 3, which HF-K2 put in `crew.priority_target`".
- A pick that found nothing for want of an analyzer says so.
- A shot says what the shield took and what went through, beside the two shares it shows today.
- A drone's shield is drawn with its strength.

#### 15. The words are explained where the others are

The WORDS column (`2026-12-31-program-words-design.md`) gains a sentence for a variable and one for each property. Its test already fails for a
word with no sentence.

A preset ships for each half, as the fighter programs spec's Decision 13 asks: one for the bot with the analyzer and one for the bot that follows.
Each is listed once everything it says is found.

## What it is measured by

These are `FightNumbersTests`, in the form of the fighter programs spec's Decision 1. Each is a count over many swarms of the site.

1. **The two shipped fights do not move** through steps 1 to 3. Step 4 puts `threat` where `strength` was in the shipped programs. Among drones
   that are all alike the order is the same, so the fights should stand, and `tools/replay-diff.sh` and this suite are what say whether they do.
   A bot that cannot fire reads a threat of 0, which is the one place a drone's pick could differ. If a fight moves, it is tuned back, and the
   campaign's seed is held to its two fights again.
2. **At the third site, a crew with an analyzer and a shared target beats the same two bots on the best preset without either.** By the bill of a
   trip, which counts what broke.
3. **At the wreck and the freighter, the analyzer does not pay.** Their drones are all alike, so there is nothing to read, and its mass and power
   have to cost more than it gives. Otherwise every bot carries one everywhere and it is not a choice.
4. **A swarm that loses its lead first does worse than one that loses it last.** Otherwise `has = analyzer` is a word with no use.
5. **A crew whose commander's analyzer breaks does worse than before, and better than a crew with no fallback rule.** Otherwise the rule ALONE in
   Decision 2 teaches nothing.

## The order it is built in

Each step has a plan of its own.

1. **Variables.** The kernel, `ProgramCheck`, the printed text, the three lists in the editor, and the trace.
2. **A swarm of two makes, and the third site.** Its lead marks by `strength`, which every flier reads until step 4. Steps 1 and 2 reach the player together,
   because a word that no swarm uses is open from the first fight.
3. **Shields on drones, and the guns' two shares.** Then tuning, measured as #145 was.
4. **`threat` in place of `strength`, and the analyzer and what it reads.** The lead drone gets an analyzer, and the presets ship.

## Calls to check

None is left. The calls this spec was written with were put to the owner one by one on 2027-01-01, and are rulings 11 to 23.

## Later, each with what would bring it back

- **A shield on a bot.** It would take the defense socket, so a bot carries a plate, a disguise or a shield. It needs a question of its own, since
  `if armour is < 30 %` reads 0 % with no plate and the shipped program would keep such a bot at the craft. Its generator would be a part that can
  break, after which the shield is gone for the trip. It comes back once shields on drones have been tuned.
- **A variable that is only set or not set**, for a crew's shared retreat (`docs/design/programming.md` §4.1). It comes back with the first shared
  rule that is not about a target.
- **A formula in a line**, such as `sort by shield * 2 + armour low first`, which for a gun that does half its damage to a shield is how long each
  enemy takes to bring down. A weighted sum is little work in the kernel and a new kind of block in the editor. The owner left it to #130
  (ruling 23): the player writes a keyword of their own in the text language, and it is worked out there. The fighter programs spec leaves the
  tactics a player writes to the same ticket.
- **A variable that holds a number**, and with it a comparison of two values. #130's text language is where it belongs. The block that sets a
  variable then says what kind it is, and a program that uses one name as two kinds is refused, so there is still nothing to declare.
- **A third bay.** With three bots the commander can stand off and mark for two, and a target for each kind of gun (Decision 1) has somebody to
  read each.
- **A second analyzer** that reads fewer things for less mass, or more. Content already says what one reads (Decision 6).
- **A fitting that decides how far a bot sees**, the fight spec's first idea for the sensor socket.
- **A shot that falls off as a bell curve**, with one range a gun. The owner's thought, set aside by ruling 15. Every fight would be tuned again.
- **The field device.** A flier that strengthens those near it, a third value of `has`, and the first rule by which a bot's place among its
  friends matters. The fighter programs spec's *Formations* waits for the same rule.
- **More about the target that is held**, its shield and its firepower, as a question. It is on the fighter programs spec's list already.

## Documents that change with the build

- `docs/design/programming.md`: a note for variables, one for `threat` and one for the analyzer's properties, and §4.1's *Robot group* row.
- `docs/design/game-design.md`: §5.13's sockets and the MVP table's "Not built: sensors", and the glossary.
- `docs/design/balance.md`, *Fights*: the shield, the two shares and the third site, with the numbers tuning arrives at.
- The fight spec and the fighter programs spec: a note at each decision this adds to, and at the *Later* items it brings back.
- `src/Dimenship.Core/CLAUDE.md` and `dimenship/content/CLAUDE.md`: the invariants, once there is code for them to point at.
