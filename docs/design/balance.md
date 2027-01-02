# Dimenship Balance

Status: Built, 2026-12-16, in content 0.3.0. The change that put it there is
`docs/superpowers/specs/2026-12-16-kilogram-economy-design.md` (Task 6 of
`docs/superpowers/plans/2026-12-16-kilogram-economy.md`). `ShippedBalanceTests` holds aims 1, 2 and 4 below, the
first slot's price and the buffer every schematic must fit, against the shipped content. The bulkhead's
recipe and Scrap are the room programs design's (`docs/superpowers/specs/2026-12-16-room-programs-design.md`,
Decisions 8 and 9), in the same content version.

This is the home of the economy's numbers: what things cost, what a trip brings, and why. Once the
change is built, the JSON under `dimenship/content/` holds the values the game runs on and this
document holds the reasons. A retune edits both in one commit.

## What the numbers are for

1. **The opening stock pays for one Launch Pad and one miner, and almost nothing is left.**
2. **The second bot, the evidence bot, needs a mining trip.** One trip brings a little more than it
   costs.
3. **After that, bots are cheap and facilities are the goals.** A facility costs several trips.
4. **Running out of metal is a setback, not a defeat.** Void dust pays for one miner in about 75 game
   minutes, which is 2.5 real minutes at ×30. Making the metal and the bot takes a few minutes more.
5. **Masses are believable.** A pad and its craft weigh tonnes, a bot weighs hundreds of kilograms at
   most, and a thing made of parts never costs less than the parts in it.

## Units

- **Bulk goods are in kilograms:** Matter Mix, Void Dust, Basic Metals, Technical Materials and
  Scrap.
- **Built things are counted:** components, modules, frames, bulkheads, construction units and bots.
- In content, 1 kg or 1 piece is 1,000 milli-units. One tick is one game second.
- **A counted part a factory uses has a weight per piece** (`pieceWeight`): a component is 5 kg and a
  robot module 20.25 kg. It is what a cancelled run's half-made work weighs when it becomes Scrap.

## What a tonne of rock is worth

The Matter Reactor refines Matter Mix one way or the other, never both at once.

| Mode | Out of 1,000 kg of Matter Mix | 1 kg costs |
|---|---|---|
| Basic Metals | 200 kg (20%) | 5 kg of rock |
| Technical Materials | 5 kg (0.5%) | 200 kg of rock |

Technical Materials are the rare part of the rock. That is what lets a 120 kg evidence bot cost
nearly a whole trip while a 300 kg miner does not.

## The opening

| | Cost | In Matter Mix |
|---|---|---|
| Launch Pad, with its craft | 6,000 kg metal | 30,000 kg |
| Miner: a Hauler with the mining set | 300 kg metal | 1,500 kg |
| **Opening stock** | 6,200 kg metal + 1,500 kg Matter Mix | **32,500 kg, 1,000 left over** |
| Evidence bot: a Surveyor with the camera, the hover engine and camouflage | 100 kg metal + 35 kg Technical Materials | 7,500 kg |
| **One Shallow Rift trip** | | **8,000 kg, 500 over** |

The pad takes 6,000 of the 6,200 kg of metal. The miner takes the last 200 kg and 100 kg refined from
500 kg of rock, so the first bot also shows the player the reactor working.

The 1,000 kg of rock left over, 3% of the stock, cannot make an evidence bot. It is there because,
with what the first trip leaves, it pays for a second miner. The demo asks for one at that point, and
with 500 kg less the second miner had to wait for another trip.

### Why a pad is 6 tonnes

A pad is sold with its craft.

- **The craft, about 4 t.** It carries up to six bots (1.8 t) and an 8 t load. That is light for its
  load, because it never lands under gravity. It ships with 2 bays; the mass leaves room for more.
- **The pad, about 2 t.** Clamps, fuelling and cargo handling.

## Facilities

| | Metal | In Matter Mix | Rift trips |
|---|---|---|---|
| Launch Pad 2, with its craft | 6,000 kg | 30,000 kg | just under 4 |
| Matter Reactor | 8,000 kg | 40,000 kg | 5 |
| Factory | 10,000 kg | 50,000 kg | just over 6 |

## Parts and bulkheads

| | Made from | Mass | In Matter Mix |
|---|---|---|---|
| Component | 5 kg metal | 5 kg | 25 kg |
| Robot Module | 4 components + 0.25 kg Technical Materials | about 20 kg | 150 kg |
| Robot Frame | 4 modules | about 81 kg | 600 kg |
| Bulkhead | 800 kg metal + 4 components, one factory run | about 820 kg | 4,100 kg |

A frame now costs less than half of a miner. Before, it cost six miners.

A bulkhead is a hull section, so it is the heaviest part: it carries the unfinished vessel's slot
prices (below) at the trip counts GDD §5.11 was written for. It is one factory run of 8 s (room
programs design, Decision 8). It was three steps, the metal formed into a Plate Blank, hardened at a
reactor and finished; the four treatment lines went with the hardening, and with them their standing
draw of 200 each: the vessel built out drew 9,000 where it had drawn 9,800, and the unfinished vessel's
opening 5,950 where it had drawn 6,350. The line from the hangar to each factory, by which a bot goes to
its refit, has since added 100 each: 9,300 built out, and 6,050 at the opening, before the computer (below).

## Scrap

A factory run that is cancelled while it is being made becomes Scrap, by the weight of its inputs (room
programs design, Decision 9), and so does what a refit takes out of a bot, by the weight of the material it was built from (*Frames and fittings*). A reactor recycles 80 kg of Scrap into 72 kg of Basic
Metals in 8 s, ninety percent back, and only when the player asks: no plan ever chooses the recycling
itself. Anything free in storage may be ejected, Scrap included; goods a room has called and its line has
not loaded may not.

## Preparing a slot

The vessel opens with four slots as bare hull. Each is prepared with bulkheads before its
facility can be built, and the price rises with each slot started, whichever it is. A Rift trip
brings 8,000 kg of Matter Mix, which refines to 1,600 kg of metal.

| Slot started | Bulkheads | Metal | In Matter Mix | Rift trips |
|---|---:|---:|---:|---:|
| First | 6 | 4,920 kg | 24,600 kg | about 3 |
| Second | 10 | 8,200 kg | 41,000 kg | about 5 |
| Third | 16 | 13,120 kg | 65,600 kg | about 8 |
| Fourth | 24 | 19,680 kg | 98,400 kg | about 12 |

`ShippedBalanceTests.AFirstSpace_CostsAboutThreeRiftTrips` walks the first slot's price back to rock and
finds 3.075 trips. The ticks at which each slot's facility is built in the replays
(`tools/Dimenship.Replay/scripts/unfinished/first-*.json`, all four first choices, under the `relaxed` and
`attentive` players, at batch 1 and 5) are in `docs/reviews/2026-12-16-room-programs-first-measurements.md`,
section 5: every slot is finished in all sixteen runs. They are first measurements on preliminary numbers.

The facility's own construction unit comes on top. The opening hold is the one above (*The opening*).

A bot has no price of its own. It costs what its frame and its fittings cost together, so the two the
demo builds must go on adding up to the prices above, or the opening breaks
(`DesignOrderTests.TheTwoDesignsTheDemoBuilds_TakeTheMaterialTimeAndPowerTheirRecipesDid`).

## Energy and full runs

A recipe says what one piece or kilogram costs in material and energy, and the most a run makes is worked out from it
(`docs/superpowers/specs/2026-12-27-batch-size-from-energy-design.md`): **2,400 energy a run, in 8 seconds**, for a factory and a reactor. A run may make
less, and takes as long. What moved when this was built is in `docs/reviews/2026-12-27-batch-size-measurements.md`.

| | Energy each | Full run |
|---|---|---|
| Component | 150 | 16 |
| Robot Module | 600 | 4 |
| Robot Frame, Bulkhead | 2,400 | 1 |
| Construction unit | 4,800 | 1, in 16 seconds |
| Basic Metals from Matter Mix | 48 a kg | 50 kg |
| Technical Materials | 1,920 a kg | 1.25 kg |
| Basic Metals from Void Dust | 480 a kg | 5 kg |

- **2,400 is what a run took before**, so all but Void Dust's are the runs the game had. Void Dust's was 20 kg in 16 seconds
  at double the draw. It is half as fast now, at the ordinary draw. The owner wants no exception, and tunes later.
- **Energy is the reason for a small run.** A tiny, delicate product gets a high energy, and its full run follows.
- **There is no work beside energy.** It was a third of the energy everywhere but for Void Dust and its collector, so it said nothing of its own.

## The computer

Every figure is a placeholder (content 0.7.0, `docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md`). Only the reasons for them are settled.

| | Micro-cores |
|---|---:|
| Factory, Matter Reactor | 1 standing, 4 more at work |
| Launch Pad | 0.5 standing |
| Emergency Dust Collector | 0.5 standing, 0.5 more at work, which is always |
| A step of a facility's program | 0.05 |
| A simulation | 8 |
| A scan for a site, while it works | 6 |
| **The first computer has** | **23** |

- **The capacity is worked out and not chosen.** Everything the demo leaves built, at work at once, uses 12.55. The larger of a simulation and research fits beside that with a
  tenth to spare, and both together do not. That allows 22.605 to 23.604, and `ComputerSizeTests` fails when a change to any of these leaves it.
- **It draws 0.3 MW to be on and 0.02 MW for each micro-core in use**, so 0.76 MW when full.
- **The vessel has 11 MW, where it had 10**, to pay for the computer. At 10 MW a finished vessel would run one factory or reactor beside it at full load, where it ran three. At 11 MW it
  runs three, and micro-cores are what stops the fourth.
- **A scan is 300 ticks of work, five minutes, and the Ship Wreck's location is good for 14,400, four hours aboard** (content 0.9.0,
  `docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md`, Decision 5; it was 600 until content 0.13.0, when
  the demo came to fly two fights and each needs one, `docs/superpowers/specs/2026-12-30-pgc-demo-fights-design.md`, Decision 4). Both are placeholders. What is settled is the reason for the second: a first
  location stays good long enough to build two armed bots without haste. Each site sets its own.
- **How strong the Ship Wreck and the Lost Freighter are is under *Fights* below.**

## Fights

Tuned in content 0.11.0, to the targets of `docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decisions 1 and 3. The measurements
are in `docs/reviews/2026-12-30-fight-tuning.md`, and `FightNumbersTests` holds the targets on every build. Content 0.12.0 added the number on a tactic (Decision 11) and moved no other number.
Content 0.14.0 made the wreck three drones, each stronger and quicker to fire (`docs/superpowers/specs/2026-12-31-three-drones-and-a-lower-line-design.md`), and moved nothing at the freighter. **No number here moves alone**: the drones' turning
speed decides whether circling is worth anything, and the metal of a plate whether leaving is. Change one and run those tests.

| | Ship Wreck | Lost Freighter |
|---|---:|---:|
| Drones | 3 | 3 to 5 |
| Strength of one | 315 | 250 |
| A shot | 45 every 4 ticks | 55 every 6 ticks |
| Full damage to, none from | 20 m, 70 m | 50 m, 75 m |
| Its gun turns, a tick | 14° | 7° |
| Scrap in one | 120 kg | 120 kg |

- **A fight is judged by metal.** What landed counts as the metal a recycler makes of it, less what REPAIR takes, less what a lost bot takes to build again.
  A plate is 90 kg of metal, a drone's Scrap comes to 108 kg, and a Hauler on the basic set is 390 kg.
- **The two sites are opposites, so with Pulse Guns the best preset of one is not the best of the other.** The wreck's drones hit hard only from near and turn their guns fast, so what
  helps is to be out of their reach while the partner fights: Take Turns. The freighter's hit hard from afar and turn slowly, so distance is no cover, and
  what helps is to put them down one at a time while circling: Focus Fire.
- **A drone's shot is heavy and rare**, 45 or 55 where it was 20, so a crew that stays breaks parts, and one that never leaves is
  sometimes lost. With light shots nobody was ever lost
  and leaving was never right.
- **Drones are slow**, gaining 4 m a tick every tick where they gained 7, so a bot that breaks distance gets away and a wounded drone can be caught.
- **Basic Fighter goes home under 30 % of armour, and that line is right at the freighter's five drones and wrong at the wreck's three.** Leaving five saves about 70 kg over
  staying until the gun breaks and about 330 kg over never leaving. Leaving three at the wreck gives away about 175 kg. **It is a gamble**, since nobody aboard counts the
  drones: over every size of swarm the line costs about 80 kg a trip at the freighter too. Take Turns' own, at 20 %, is worth its place at the freighter. This is by the
  bill, which does not count the Scrap a replaced part comes back as; with it counted, leaving only once the gun breaks is the better line against the five.
- **The first fight is lost by one drone, and one number wins it.** Two bots on Basic Fighter win 39 % against the wreck's three, and nearly every fight they lose they leave with one drone still
  flying. With the armour line lowered from 30 % to 15 % they win 90 %, and break something in half the fights where it was one in fourteen. With no line they win them all and break something in
  three of four, which by metal comes to the same: 224 kg a fight at 15 %, 239 with none, 64 as it ships. Nobody is lost in any of them.
- **The wreck is guarded by three, always.** Two are beaten without a scratch by any program, and four of these by no preset at all. That the number varies is the freighter's.
- **A drone of either site leaves the same Scrap.** The freighter pays with more drones and with what they teach. The more each holds, the
  less a broken plate matters: at 150 kg, leaving the freighter's five hardly paid.
- **The Pulse Gun does 35 at up to 25 m, and nothing from 70 m**, where it did 25 and nothing from 50 m, because the drones are stronger and it should still reach one that gives ground.
- **The Rail Gun is as it was, and is the gun for a player who writes.** It costs 80 kg where the Pulse Gun costs 60. With the best preset it earns a quarter more at the wreck and
  a quarter less at the freighter, and with Basic Fighter it loses metal there. A program written for it wins nearly every fight at either site.
- **A tactic is flown at 50 to 120 % of the weapon's best range, and the 120 is the tightest number here.** The freighter's guns end at 75 m, and 125 % of a Rail Gun's 60 m
  is exactly that: by that line alone a pair wins two fights in three there, and at 140 % nearly every one at both sites. At 120 % it wins 50 % and earns 165 kg, where
  Stand Off earns 219. A swarm that reached further would allow more. Stand Off is for the Rail Gun alone:

  | A pair, metal a fight | Lost Freighter | Ship Wreck |
  |---|---:|---:|
  | Rail Gun, Basic Fighter | -22 kg | 258 kg |
  | Rail Gun, Stand Off | 219 kg | 317 kg |
  | Pulse Gun, Basic Fighter | 76 kg | 64 kg |
  | Pulse Gun, Stand Off | -68 kg | -17 kg |

- **Only the freighter's hurt drones fly by a number**, 110 % once under half their strength, which is where the vessel finds it. Flown by every drone, any number from 70 to 115
  puts a pair on one drone ahead of a pair that spreads there, or level with it, and the two sites have to differ in that.
- **Take Turns breaks away from a drone nearer than 70 m**, which is as far as the wreck's drones and the Pulse Gun reach. At 80 m one bot alone with a Rail Gun, which reaches 110 m, won 98 % of its
  fights or more at both sites and landed more than two: it was never where a drone could hit it. A crew has to be two. A player may still write that line with 80 m in it, and
  only another swarm, or faster drones, would answer it.
- **What a player can write beats every preset.** Basic Fighter that circles and has no armour line wins every fight with Pulse Guns, and lands within a tenth of the best program found at the
  wreck and the most of any at the freighter. No number tried stops it without making the five drones hopeless for the presets. One line alone does not do it: circling, or
  leaving out the armour line, is behind a preset at one site at least. The number adds one more such pair of changes: with Rail Guns, head on at 120 % and no armour line wins 94 % at
  the freighter and all at the wreck.
- **The number on Take Turns is the strongest single edit for the Rail Gun.** With `circle at 120 %` a pair wins 92 % at the freighter and earns 390 kg, where Stand Off earns 219, and at
  the wreck one bot does as well as two. It is of a kind with breaking away at 80 m, which is one number in the same preset too and wins 94 % with one bot at the freighter. A lower limit
  does not close it: at 110 % the pair still earns 204 kg, and `head on at 120 %` in the same place 268. With Pulse Guns it earns less than the preset does at the freighter. Only a swarm that
  reaches further, or drones that are faster, would answer it.
- **A broken plate has to be repaired before the next fight.** A pair on any preset, with one bot sent out with its plate broken, wins next to nothing at either site: that bot turns for home at once.
- **The plate, the other presets and the wreck's drones' program are as they were.** They were placeholders until this pass, and it found no reason to move them.
- **What is said above of one bot alone at the wreck, and of `circle at 120 %` there, was measured on content 0.12.0** and not again since the wreck's drones were made stronger.

## Upgrades (planned, not built)

No upgrade exists in the game. These are targets for whoever builds the first ones. An upgrade costs
about a quarter of its facility in metal, plus Technical Materials, so it is worth one to two trips.

| | Metal | Technical Materials | In Matter Mix |
|---|---|---|---|
| Reactor, first upgrade | 2,000 kg | 20 kg | 14,000 kg |
| Factory, first upgrade | 2,500 kg | 20 kg | 16,500 kg |
| Craft, two more bays | 1,500 kg | 10 kg | 9,500 kg |

## Void dust, the way back

Until 2026-12-22 this was hydrogen and synthesis. The words changed and nothing else: the content ids still say
`hydrogen` and `synthesize_basic`, and every number below stands.

| | Value |
|---|---|
| Collector | 20 kg a minute, always on |
| Emergency separation | 5 kg of void dust makes 1 kg of metal, 5 kg of metal a run: 300 kg is 480 ticks of a reactor's time, where rock's is 48 |
| One miner, from nothing | 1,500 kg of void dust: 75 game minutes to gather, a few more to make the metal and the bot. With a pad and nothing else in the hold or the collector's buffer, one order for the miner finishes in 75 to 90 game minutes (`ShippedBalanceTests.WithAPadAndNothingElse_OneOrder_MakesAMiner_In75To90GameMinutes`) |
| The same metal by mining | one trip, about 4.5 game minutes with one miner, with 1,300 kg of metal to spare |

- **It is a way back to a bot, not to a pad.** A pad's metal would take about 25 game hours. With
  the whole opening hold pressed into components first, the reactor makes Pad 1's
  metal from void dust by itself, and the pad is built at 91,111
  (`UnfinishedPlayTests.AVesselThatMisspentItsMetals_StillGetsAMiner`). A player who spends the opening
  metal before the first pad restarts: nothing but the opening minutes is lost. Cancelling an order
  before its metal is spent gives the unused material back, so a mistake caught early costs less.
- **It is not only for a miner.** A reactor uses void dust whenever metal is needed and storage has no
  Matter Mix for a run, whoever needs it and even while a miner is away
  (`docs/superpowers/specs/2026-12-18-reactor-program-design.md`, Decision 3). It goes ten runs at a time
  and then looks again, so it returns to Matter Mix soon after a trip lands. The metal goes to storage, and the
  first factory to call gets it, higher rank first: on a vessel that cannot mine, rank the miner above a large order.
- **It does not compete with mining.** An hour of void dust is 240 kg of metal. An hour of trips is
  more than 20 tonnes.
- **It makes no Technical Materials,** so an evidence bot always needs a trip.

## Frames and fittings

A bot is a frame and what is fitted to it (`docs/superpowers/specs/2026-12-25-bot-equipment-and-robotics-design.md`, Decisions 1, 3 and
12). `items.json` holds the two frames' numbers and `fittings.json` the fittings'. All of them are preliminary. They stand on these reasons:

- **The sums of two builds are fixed, and the parts are shared out within them.** The Hauler with the laser, the standard thruster and the
  core Mk1 costs, carries and flies what the Extraction Bot did, and the Surveyor with the camera alone costs what the Evidence Bot did. Camouflage
  adds 20 kg of metal to that and the hover engine 15, which is the same two reactor runs, so
  the opening and the demo stand on the numbers they had. `ShippedBotTests` and `DesignOrderTests` hold both.
- **A frame's size keeps the two apart** (`docs/superpowers/specs/2027-01-02-frame-sizes-design.md`, Decision 3). Space alone did not: the laser, a
  thruster and the largest core fitted in a Surveyor, which was then a Hauler with less hold. The heavy parts and the weapons are now the Hauler's alone and the
  camera, the camouflage and the hover engine the Surveyor's. No part's numbers changed, and no shipped build comes near its frame's space: 600 of 1,200 kg and 1,550
  of 2,400 at the most.
- **The hold is the volume left over.** Every fitting takes the place of the load it could have carried, kilogram for kilogram, so each
  gain has one price the player can read. The Hauler has twice the Surveyor's volume, and that is what the frame is for.
- **The three thrusters are one trade.** More force costs more volume, more power and a slower turn, so a faster bot
  always carries less. On a Hauler with the laser and the core Mk1:

| Thruster | Carries | Thrust | Turns | Power left |
|---|---:|---:|---:|---:|
| Compact | 1,800 kg | 5.3 m a tick, every tick | 3 ticks a flight | 260 |
| Standard | 1,600 kg | 10 m | 4 ticks | 170 |
| Heavy | 1,200 kg | 19.7 m | 5 ticks | 40 |

- **Thrust is force over mass**, the frame's and the fittings' and not the load's, so a heavy core slows any bot. The hover engine's
  force is a placeholder: no field there is takes a Surveyor.
- **What a weapon does and what a plate takes is under *Fights* above.** The strengths of the other fittings are still first guesses (content 0.6.0,
  `docs/superpowers/specs/2026-12-27-bots-fight-a-drone-swarm-design.md`): the fights were tuned with them as they are, so they are part of what *Fights* rests on.
- **The three power cores differ in what they cost the bot.** The Mk1 is the light, plain one, and runs any miner that can be built with one tool and
  one thruster. The Mk2 supplies the most and takes Technical Materials, which only mining makes. The Endurance Cell stands between them
  and needs none, and pays in mass. Nothing that ships needs more than the Mk1 yet: the other two are room for sensors and defense, on a
  Hauler alone.
- **The Surveyor has 300 of power of its own**: 150 for the camera, 50 for the camouflage and 100 for the hover engine, so it runs all three with no core
  and nothing to spare. The demo's evidence bot has the three, fitted by hand. The engine's 15 kg of metal bring the bot to 7,500 kg of rock, still
  within the 8,000 one trip brings.
- **Camouflage takes 50 of power**, a third of the camera's. Its 20 kg of metal keep the bot within the rock one trip brings. Its strength is a
  first guess, like that of every fitting that fights nobody.
- **A part taken out is Scrap, as heavy as what it was built from.** Scrap recycles at ninety percent and into metal only, so changing a bot's
  mind always loses material, and the Technical Materials in a camera do not come back.

## The miner and its trip

These are the Hauler with the mining set, which the demo builds and the fields were sized by.

| | Value |
|---|---|
| Carries | 1,600 kg |
| Cuts | 200 kg a tick, so a load is 8 ticks |
| Turns | 4 ticks a flight |
| Thrust | 10 m a tick, every tick |
| Puts a load down | 2 ticks |

- **Five loads fill the craft.** The hold is 8,000 kg, and what a program wins or loses is what it does between them.
- **A trip is timed by its middle field, not by each one.** Every trip finds new rocks, so its length varies. On Nearest
  Rock the middle trip is **257 ticks with one bot and 185 with two**, 51 and 37 seconds at the demo's ×5, inside the 35
  to 55 a watched trip should last (`TripClockTests.TheTypicalTrip_PlaysInThirtyFiveToFiftyFiveSeconds`).
- **Thrust is 10 and not the 8 first proposed.** At 8 the middle trip of a lone bot is about 268 ticks, 54 seconds, at the
  very top of the window, and four trips in ten run past it. At 10 about one in four does.
- **A new game's first field takes one bot 267 ticks,** and its second takes two bots 217 on Nearest Rock and 192 on a
  program that prefers a free rock. The demo flies the first two, so they are held to the same window.
- **A trip always brings 8,000 kg.** A field holds 16,000 kg or more, so no price in this document moves with the seed.

## Changeover

**60 ticks on every facility, down from 120.** Each new kind of bot makes the factory change over,
and an evidence bot makes the reactor change over twice. At ×5, a changeover is now 12 real seconds.

120 was the smallest value at which the October scheduling experiment showed badly ordered work
costing anything (`docs/reviews/2026-10-09-k1-changeover-rebalance.md`). The new recipes change that
experiment, so it is measured again at 60 and 120 before 60 is final.

## Measured

The demo's scripted playthrough, run on a scratch copy of the content with these numbers. Times are
ticks; divide by 5 for seconds at the demo's ×5.

| Step | Today | Draft, changeover 120 | Draft, changeover 60 |
|---|---:|---:|---:|
| Build the pad | 180 | 265 | **205** |
| Make the miner | 223 | 181 | **121** |
| First Rift trip, unloaded | 370 | 226 | **226** |
| Make the evidence bot | 270 | 526 | **406** |
| Whole demo | 1,983 | 2,138 | **1,898** |

- The evidence bot takes 81 seconds at ×5, against 54 today. Most of it is the reactor refining 7.5 t
  of rock and changing over twice. A presenter skips the wait with F8, as today.
- At 60, the second miner and the two-bot trip finish 102 ticks before Mara replies. At 120, the trip
  is still out when she does. Those are this measurement's, taken before the seeded field and on a shorter wait: today
  the play-through's first two-bot trip is home at tick 1642 and its second, on the program that leaves small rocks, at
  1806, 347 ticks before her reply (lead at tick 1223, reply 930 after it).
- A second pad, once its rock is in the hold, takes 1,059 ticks, nearly all of it refining. One
  reactor is the bottleneck by then, which is the reason to build a second.

This table was measured under the production rules that came before the room programs, and has not been
measured again. The demo's checkpoints have since been re-recorded on the room programs, where the
evidence bot's beat is 425 ticks, about 85 s at ×5, since reactors run on need and fill their room (it was
709 ticks, about 142 s, while a reactor called one kit at a time).
Numbers are preliminary, and tuning comes later.

**Not measured:** upgrades, which do not exist; parts outside the bulkhead chain; and the October
scheduling experiment at changeover 60 against 120 (above). The second pad was timed with 500 kg less
opening rock, which does not change the refining time. The void dust path is held by a test (above), and
the slots' finishing ticks are in the room programs' first measurements (above).
