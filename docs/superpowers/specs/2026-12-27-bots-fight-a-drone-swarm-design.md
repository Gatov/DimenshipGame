# Bots Fight a Drone Swarm: Design

Date: 2026-12-27
Status: Built, 2026-12-28; approved by the owner, 2026-12-27, after a brainstorm of issue #127 on the same day. All five steps of
*What is built, in order* are built, and the first fight ships, locked in a campaign until the story opens it, with placeholder numbers. Where the spec
was silent, the plans say what was chosen: `docs/superpowers/plans/2026-12-28-second-crew.md`, `2026-12-28-the-fight.md`,
`2026-12-28-what-a-trip-leaves.md` and `2026-12-28-the-players-side.md`, under *Decided here*. The last also says, under *As built*, where the build came
out other than this document has it.
Decisions marked **my call** were proposed by the session that wrote this; the owner approved the spec with them in it.

## Goal

The player sends armed bots to a small lost ship that a swarm of rogue drones guards, and the bots fight by the
programs they keep. A bot can come home damaged, and a whole crew can be lost. The player can read why a fight went as
it did, and answers with other equipment, another mix of bots and a better program.

This is the first of several kinds of fight. It is built in full. The others are written down here only far enough
that this one does not block them.

## Source material

Issue #127, *Bots scavenge dangerous places and defend themselves there by their own programs*, and its eight
questions.

The owner, in the conversation that brainstormed it:

- On what a lost fight costs: "Broken fittings, armour first. If all bots destroyed, then all is gone. If someone is
  able to retreat or survive, then other bots are damaged, otherwise lost for good."
- On the kinds of fight: "There will be few types of combat, swarm of rogue drones controlled by AI in space/zero
  gravity hijacked stations, and mobile bots + fixed turrets on low-gravity wrecks."
- On the order: "Let's start with rogue ai swarm in space, and other will be just in documents for now."
- On the place: "a small ship (maybe either destroyed by drones or AI took over the ship, or something like this that
  does not invoke any moral dilemmas)."
- On how the swarm thinks, of three choices: one short program shared by every drone, in the game's own language.
- On what a ship can give, in the end: "1. Metals, composites, scraps (matter mix) 2. Program it had 3. Full data
  about this enemy (can be used now in simulation) 4. New hull design (in advanced missions)."
- On the first build: "Let's start with just a combat. We will add a salvaging tool later ... as an option to use one
  of the slots for salvaging equipment on combat bot (probably even better, having 2 slots in some frames for weapon
  but forcing the player to sacrifice one for salvaging. And if he only does it on one bot, then salvaging will be
  slow)."
- On what a won fight brings home: "Let's by default just 'haul' scraps, so, materials."
- On how it is built, of three ways: growing the field we have.
- On the flying: "I like the idea of 'Eve online - like fights', the bots are trying to circle the opponent on the
  preferred distance (most efficient weapon distance)."
- On hits: "drop the probability part. settle with 'expected average damage per fire at this target'", and "faster the
  target moves (angle speed) the less damage."

Related documents: `docs/design/game-design.md` §3 (not an action combat game), §5.10 (Scrap stands in for salvage),
§5.12 and §5.13; `docs/design/world-rules.md` §2.6 (nothing during a trip is left to chance), §4.2 (the two returns)
and §5 (the void has no gravity); `docs/design/story.md` §3.4 and §3.6; `docs/design/programming.md`
(combat-as-hazard); `2026-12-23-seeded-rock-field-design.md` (the field and the flights),
`2026-12-20-mining-bot-programs-design.md` and `2026-12-21-target-picker-design.md` (how a bot decides),
`2026-12-25-bot-equipment-and-robotics-design.md` (builds, sockets and refits),
`2026-12-27-trip-simulation-and-analysis-design.md` (the replay, its reasons and the Simulation). Issues #99 (the way
back after losing bots), #124 (camouflage in the defense socket), #128 (new resources) and #129 (the language reviewed
after combat).

## What exists today, as read on 2026-12-27

- **A field trip is worked out whole at the launch, from a seed, with no dice.** `FieldRun.Of(site, dock, crew,
  catalog, seed)` steps the trip a tick at a time inside `FieldTrip`, is cached per mission, and is never saved. The
  snapshot withholds it until the craft arrives.
- **A bot decides only when it has nothing in hand.** `FieldTrip.Decide` runs the bot's program once on each tick it is
  free. A flight or a cut, once begun, is finished without asking the program again.
- **A flight is from rest to rest** (`Flight`): turn, burn, flip, brake, turn, in whole ticks, on a straight line. It
  suits a rock, which does not move.
- **Nothing in a field acts.** Rocks are grown by `FieldRules.Grow` and only lose load. Bots share a rock, never wait
  for one another and never touch, since each bay flies at its own depth.
- **A target is a kind and the stages that pick one.** Kinds are content (`targets.json`), each with its properties,
  and the engine adds `distance` and `locks`. Only `rock` ships. A purpose lists the kinds its programs may target.
- **What a bot can do is read off its build** (`BotReading.Of`): hold, mass, acceleration (thrust over mass), power and
  purpose. Nothing stores it.
- **Both frames have a `sensor` and a `defense` socket, and nothing fits either.**
- **A refit is one job in one factory.** It takes the new parts from storage, and each part taken out leaves as Scrap
  by the weight of its material. `recycle_scrap` turns Scrap into Basic Metals at a loss, on request only.
- **No bot is lost, damaged or worn.** `MissionPhase.Lost` exists and nothing reaches it.
- **A replay names the rule behind what a bot does** (`FieldTrace`), and the Simulation flies changed programs over a
  field a past trip found.
- **A site is open or closed by a story flag** (`unlock`), in a scenario with `storyLocks`. The campaign has them and
  the default vessel does not.
- **Saves are version 17.**

## Approaches

1. **Grow the field we have.** A fight is a field with a second crew. The seed grows the ship and its drones as it
   grows rocks, and each drone runs the swarm's program through the runner our bots use. The replay, its lanes and
   reasons, the Mission Monitor and later the Simulation work on a fight nearly as they stand, and salvaging under fire
   later is the same machinery. Its cost is that the mining trip's code is opened up. *The owner's choice.*
2. **A separate fight beside the field.** Mining is untouched, but the replay, the monitor and the Simulation each need
   a second version, and salvaging under fire would force the two together anyway.
3. **A fight worked out in rounds, without places.** By far the least to build. It has no distance, no range and no
   flying home under fire, so retreat means little and the monitor has nothing to draw, which works against the
   ticket's reason.

## Decisions

### What a fight is

#### 1. The first fight is a swarm of drones around a small lost ship, in open space

The ship is uncrewed and always was. It drifts in the void, silent: it does not move, shoot or answer. Its drones
guard it. *The owner's choice of place; that nobody was aboard and that an AI took the ship over are **my call**, the
second because it is the ticket's theme in one picture and leads to the hijacked station.*

The site is a field site of a new purpose, `combat`. Its field holds the ship and its drones and, in this first site,
no rocks.

Every trip meets a new swarm of the same make. A trip sent again reaches a stratum like the last one and not the same
one (World Rules §2.6), so the number of drones and where they stand come from the trip's own seed, as a field's rocks
do, and nothing about a site is saved between trips. What the player learns carries over because the drone and its
program are the site's and do not change. The site never runs out, as the Rift does not.

*Why:* the owner asked for a first fight that raises no moral question. No crew means no dead and nobody to rescue.

#### 2. Nothing in a fight is left to chance

A fight is part of the trip's run. The same seed, crew, builds and programs always end the same way, and the run is
worked out at the launch and never saved, as a mining trip's is. No number is drawn during a fight.

*What breaks otherwise:* World Rules §8, rule 9, and with it the replay and the Simulation, which fly a trip again and
must reach the same end.

#### 3. A hit is the expected damage of a shot, with no roll

A weapon fires once every so many ticks at its bot's target, while the target is inside its far range. A shot does the
weapon's damage, reduced by two shares, each in permille and each rounded down:

- **Range.** The whole shot lands up to the weapon's best range. From there it falls evenly to nothing at the far
  range.
- **Following.** What counts is how fast the target crosses the gun's line of sight: its speed across that line,
  relative to the shooter, divided by the distance between them. Up to the speed the gun can turn, the whole shot
  lands. Past it, the share is the gun's turning speed over the crossing speed.

The crossing speed is relative, so a bot's own circling spoils its own aim as well as its enemy's.

*Why:* the owner's "expected average damage per fire at this target" and "faster the target moves (angle speed) the
less damage". A small fast bot that circles close gets under a heavy gun, as in EVE Online, and every number in a
replay can be explained.

#### 4. Damage breaks fittings, armour first

Each fitting has a **strength**, authored in content. Damage goes to the armour until it is used up, and the armour is
then broken. After that it goes to the other fittings one at a time, each breaking when damage equal to its strength
has reached it, in this order: tool, sensor, power, thruster. *Armour first is the owner's; the rest of the order is
**my call**: a bot loses its use before its legs, so a beaten bot can still run.*

A broken fitting does nothing and still weighs what it weighed. The frame never breaks.

A fitting is whole or broken, and nothing in between is kept after the trip. Armour that came home dented and not
broken is whole on the next trip. ***My call.*** *Why:* the owner's rule speaks of broken fittings, a flag per socket is
all the save then needs, and a retreat made in time is rewarded in full. The cost is that a perfect retreat line makes
armour free. Wear that is kept is a later question, listed under *Later*.

#### 5. A bot that cannot fly is down

A bot is down when its thruster is broken, or when a broken power core leaves it short of the power its thruster
needs. A bot that is down stays where it fell, is nobody's target, and takes no further damage. ***My call.***

A bot whose weapon is broken but which can fly is not down. It can still go home, and it can still haul.

#### 6. One survivor brings everybody home, and no survivor means everything is lost

When the trip ends with at least one bot of the crew not down, the craft makes its ordinary return: every bot comes
home, the fallen with their broken fittings, and the cargo aboard lands. When every bot that left the craft is down,
the craft makes its emergency return: it comes home empty, the bots are gone from the roster for good, and the cargo
aboard is gone with them. A bot that never left the craft comes home with it either way. *The owner's rule; that the
craft gathers the fallen by itself, with no bot towing another, and that a bot which stayed aboard is safe, are **my
call**.*

*Why:* these are the two returns World Rules §4.2 already drafts. `MissionPhase.Lost` exists for the second.

#### 7. A broken fitting is repaired by a refit

A bot with a broken fitting is a build like any other, with that socket marked broken. A refit that puts a whole
fitting in its place is an ordinary refit: one job in one factory, the material of the new part, the broken one out as
Scrap by its weight. The Robotics card offers REPAIR, which plans that refit for every broken socket at once. ***My
call.***

A broken tool is still that tool: the bot keeps its purpose, its name and the program it keeps. What it cannot do is
read from its build as it stands, as a new lack beside the ones a bot has today, and the screens and the report name
the broken part. A launch follows today's rule: a field takes a bot that cannot do its work, which stays aboard and is
told of in the report, and a timed site refuses it. A fighter with a broken weapon that can still fly leaves the craft,
and its program decides what it does there.

*Why:* damage then needs no repair system of its own, and the cost of a fight is paid in the economy the player
already runs.

### Who fights

#### 8. A weapon is a tool, and armour goes in the defense socket

A weapon fits the tool socket and gives its bot the purpose `combat`. Armour fits the defense socket of either frame.
Both frames that ship can carry both. Two weapons ship, so that range against following is a choice from the first
build, and one armour. ***My call**, with every number a placeholder for the owner to tune.*

A weapon has its damage, the ticks between shots, its best and far range, and the speed it can turn. Armour has its
strength. Both weigh, and mass is what costs speed, which is the trade armour asks for.

The sensor socket still has nothing to fit. Camouflage (#124) is to take the defense socket, so a bot will carry
armour or a disguise.

#### 9. A drone is authored on its site as plain numbers

A site's `swarm` says how many drones a field grows, where they stand around the ship, and what a drone is: its
strength, its acceleration, its weapon, and how much scrap it leaves. It has no turning of its own, as a bot there has
none: a flier that is steered spends no ticks on it. A drone is not a build of the
catalog's frames and fittings. ***My call.***

A drone has one strength and is down when it is used up. It then leaves its scrap where it fell.

*Why:* a drone the player cannot build, store or refit does not belong in the bot tier, where every rule about hangars
and orders would have to learn to ignore it. A drone's frame becomes a real one when the hull design is found (*Later*).

#### 10. The swarm runs one program, in the language our bots run

> *Note, 2026-12-30 (`docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decisions 2 and 19, built):* the ring is no longer all a
> drone sees. It also sees a bot outside it whose target is a drone of its swarm, in reach of a gun that can fire. And the shipped
> program has a third rule, `tactics = circle`, since a flier no rule tells how to fly flies head on.
>
> *Second note, 2026-12-30 (the same document, Decisions 8, 9, 12 and 22, built):* a second swarm, at the Lost Freighter, runs a second program,
> `skirmisher`, which lets a far target go and gives ground when hurt. To a drone `armour` is now the share of its strength that is left.

Every drone of a swarm runs the same shipped program, written for the purpose `combat`, through `RuleRunner`. To a
drone, `enemy` is one of our bots and `return to craft` means guarding the ship: it circles it, thrusters at full, as far
out as the field grew it, and is asked again on every tick, so it turns on whoever enters the ring. It is never at
rest. ***Settled by the owner, 2026-12-28:*** "even if they try to stay near the ship, they still should
fly, not stand still." Until then a drone flew back to the spot it was grown at and stood there. The site names the
program.

The first swarm's program picks on the weakest:

```
GUARD
  if this has no target
    target = enemy
      sort by strength low first
      sort by distance low first
HOME
  if this has no target
    return to craft
```

**A swarm guards a ring around its ship, and sees nothing outside it.** The site authors the ring's radius. To a
drone an `enemy` is one of our bots inside the ring, and a target that leaves the ring is lost to it, as one that goes
down is. The craft holds station outside the ring. So a retreat is won by getting out of the ring, and the monitor
draws the ring. ***My call.*** *Why:* the language cannot say "distance from my ship", and without a ring a drone
follows a retreating bot to the craft and waits where bots undock, which would make every retreat a matter of speed
alone. The ring is what a drone can see and no rule of its program, so the program still says everything the drone
decides.

The program is not listed in the player's library, and a fight's replay shows what a drone did and not why. ***My
call**, following the owner's list of finds:* the program and the enemy's full data are things a later trip brings
home, and the reasons are what they buy.

*Why one program:* the AI wrote it and the drones only follow it. It is as readable as our own once found, and the
theme holds: the swarm can talk round another AI and cannot talk round a list of rules written by hand.

### How they move and decide

#### 11. A fighter circles its target at its weapon's best range

> *Note, 2026-12-30 (`docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decisions 15 to 17, built):* circling is now one tactic of
> four, and a program sets it. A fighter whose program sets none flies head on. How a circle is flown is still what this says. In a scenario with story locks
> it is not there from the start: the vessel finds it in the Ship Wreck's drones (Decision 20, built). A program may also set the distance, as a percent of the
> best range (its Decision 11, built).

A bot or drone whose target is an enemy steers every tick. It holds the distance of its weapon's best range and moves
across the line to its target, so it goes round it. The target, if it fights back, does the same.

This is a second way of flying beside `Flight`, in whole numbers:

- A flier has a place and a velocity. Each tick it turns its velocity toward the one it wants, by no more than its
  acceleration, and moves.
- Round a target the thrusters are at full on every tick, and all that is chosen is where they point: across the line to
  the target, plus a part toward or away that puts it on the circle at the best range. "Across" is the line to the
  target turned a quarter, so no angle is ever worked out.
- A drag takes a share of the velocity each tick, and that is what sets the top speed, which follows from the
  acceleration by one number of the site. A heavier bot is slower to turn and slower flat out.
- On a circle part of the thrust goes into turning, less is left to push against the drag, and the flier slows by
  itself. **A tighter circle is a slower one**, and nothing chooses a speed for it.
- The circle is reckoned as the target sees it, by the target's place and velocity at the start of the tick, so a flier goes
  round a target that runs as it does round one that stands. The drag alone is against the flier's own velocity, so a
  target faster than its top speed is lost.
- **Two that circle each other share the work.** Round a target that stands a flier corrects its distance whole. Round
  one that flies it corrects half and gives only its share of the turn, since the target does the rest. ***My call,
  2026-12-28:*** when each made the whole correction the two made it twice and undid it on the next tick, so their thrust
  turned right round every second. It costs some precision: of two that want different distances the faster still gets
  nearer its own, but not as near, and behind a target that runs straight a flier swings in and out.
- **It does not brake for its range.** It flies itself into the circle with the thrusters on, so a flier whose top speed is
  many times its acceleration comes inside the range as it arrives, before it settles.
- One exception: round a circle smaller than a single tick's thrust, a flier thrusts no harder than the circle takes, or it
  would jump through its target every tick.

The weapon sets the distance, and the thrusters are always at full. The program sets neither, in this build.

At a site with a swarm every flight is steered, the flight home and the flight to scrap included: the flier wants a
velocity toward the place, slowing so as to come to rest there. A bot that turns for home keeps the velocity it has and
bends it toward the craft, so the two ways of flying never have to be joined in mid-flight. A mining field has no swarm
and keeps its rest-to-rest flights untouched. A bot that has set off for home is not asked again until it arrives, so a
retreat is a commitment. ***My call.***

*Why:* the owner's "circle the opponent on the preferred distance". With Decision 3 the circling matters from the
first build, and range and speed decide a duel: a faster bot with a longer weapon stays outside the other's reach.
The thrust and the drag are the owner's too, ruled on 2026-12-27 while steering was built: "thrusters produce some force,
when you circle, the smaller circle will cause the speed to drop because of the physics. So, bot tries to use full power
of thrusters (unless the program is different) to circle the target on a preferred distance", and "instead of braking, it
tries to enter the circling orbit without dropping thrusters". That this means a drag is ***my call***: without one, a
flier that never brakes could never slow down.

#### 12. A fighter that is engaged runs its program every tick

A bot steering round a target is asked its program on every tick, where a miner is asked only between two things. A
target is still kept until it is down or a `return to craft` drops it, so a target line reached while one is held
changes nothing.

*Why:* the line that sends a bot home when its armour is low has to be reached during the fight, or it is never
reached in time.

#### 13. The words a fight adds are two kinds, two questions and no action

> *Note, 2026-12-30 (`docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decisions 15 and 18, built):* there is an action now,
> `tactics =`, and `tactics = retreat` is the retreat: the bot stays aboard, its program off. `return to craft` unloads a bot and lets
> it go out again. The shipped Basic Fighter goes home by a retreat.
>
> *Second note, 2026-12-30 (the same document, Decisions 8, 9 and 22, built):* `enemy` has a tag, `aims`; there are two more questions, `if any` and
> `target distance`; and one more action, `drop target`.

- **`enemy`**, a kind: the other side's fliers that are not down. Its properties are `strength`, what it can still
  take, with the engine's `distance` and `locks`.
- **`scrap`**, a kind: what a downed drone left. Its property is `load`, as a rock's.
- **`armour is < 30 %`**, a question, in the form `cargo is >= 100 % full` already has. A bot with no armour fitted
  reads 0 %. The shipped program therefore keeps a bot without armour at the craft, and the report says which line
  kept it, as it does for a miner today. The basic set carries armour, and flying bare takes a program of the player's
  own. ***My call.***
- **`this cannot fire`**, a fact: the weapon is broken, or the bot is short of the power for it.

There is no word for attacking. A bot whose target is an enemy fights it, as a bot whose target is a rock cuts it, and
`return to craft` is the retreat.

A fighter's program reads, for example:

```
GO HOME
  if armour is < 30 %
    return to craft
    exit
  if this cannot fire
    return to craft
    exit
FIGHT
  if this has no target
    target = enemy
      sort by distance low first
GATHER
  if this has no target
    target = scrap
      sort by distance low first
  if cargo is >= 100 % full
    return to craft
```

One fighter program ships, and it is deliberately plain, as Nearest Rock is.

*Why so few:* #129 reviews the language as a whole after this, so a fight adds only what it cannot do without.

#### 14. Scrap is hauled by any bot, with no tool

A bot whose target is scrap flies to it, loads it at a rate the site authors, and flies home and unloads, as a miner
does with dust. What lands is the item Scrap, which the reactor already recycles into Basic Metals. *The owner's
"by default just haul scraps"; that it is a line of the program and needs no tool is **my call**.*

A fighter's hold is what its fittings leave, so a heavily armed bot carries little. One with no hold left still
fights, and hauls nothing.

#### 15. The craft is safe, and a trip always ends

A bot docked at the craft is nobody's target and takes no damage. Drones do not shoot the craft. ***My call.***

A trip ends when the craft's hold is full, when every drone is down and no scrap is left, when every bot not down is
at the craft with nothing to do, when every bot that left is down, or at the site's work limit. At the limit the bots
are recalled and fly home under whatever fire still reaches them.

### What the player sees

#### 16. A fight is watched and replayed as a trip is, and its report says what broke

The Mission Monitor draws the ship, the drones, each shot and each break, from the run. **A flier is turned the way its
thruster pushes it**, and a bot's gun is on a turret that points at its enemy, whichever way the hull is turned.
***Settled by the owner, 2026-12-28:*** "it's more natural that thruster is actually giving them acceleration, so, they
oriented by the vector of the force. And turret fires any direction." This is how a fight looks and no rule of it: nothing
is spent on turning a hull, and the gun's own turning is Decision 3's. The trip's report gains
lines for a fight, each with its tick, for example `HF-K2 LOST ITS ARMOUR`, `HF-K2 IS DOWN: THRUSTER BROKEN`,
`DRONE 3 IS DOWN: HF-B7`, `HF-B7 CAME HOME WITH A BROKEN WEAPON` and `EVERY BOT IS DOWN: THE CRAFT CAME HOME EMPTY`.
A replay's lanes and marks show them, and the sentence for one of our bots names its rule as it does for a miner.

Every trip is blind as to its field. The launch screen says the site is dangerous and not how many drones wait, since
the field is withheld until the craft arrives, as a rock field is.

*Changed, 2026-12-29*, by `docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md`, Decision 10: the launch screen gives the range the site's
drones are drawn from, `2 TO 4 DRONES`, and still not how many this trip meets. The site is now called the Ship Wreck, and a scan has to find it before each trip.

#### 17. A fight cannot be simulated yet

> *Reversed, 2026-12-30*, by `docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decision 6 (issue #147, built): a fight that came
> home offers `SIMULATE`, which flies a crew against twenty swarms of the site. The drones' reasons stay withheld.

`SIMULATE` is not offered on a fight's replay. ***My call.*** The enemy's full data is a find (*Later*), and flying a
changed program against a swarm before risking a bot is what it buys.

### What a trip leaves behind

#### 18. The save records a broken socket, and moves to version 19

A socket of a build gains whether its fitting is broken. A mission's builds are the ones its bots left with, and the
breaks are written to the roster when the craft docks. A lost bot leaves the roster and frees its hangar place. A
mission keeps the names its bots flew under, as it keeps their builds, so the report and the replay of a lost trip
still say who did what. *As built:* a bot has one name in every trip it flew, the roster's while it is there and after that the one it was
lost under, so a rename reaches a trip under way. Every
save before version 19 is refused, as each version before it was (18 went to the batch size work), and the demo's checkpoints are recorded again.

#### 19. Only fighters fly to a fight, so #99 keeps its own ticket

A combat site takes bots whose tool is a weapon. A miner is therefore never lost in a fight, and a lost fighter frees
its place, so this build makes none of #99's dead ends. It does make loss real for the first time, so #99's cases of
repeated loss and of a recovery interrupted can now be tested, and its ticket says so.

### Where it shows

#### 20. In a campaign, everything of a fight waits for the story

The weapons, the armour, the `combat` purpose and the fighter's program wait for a story flag, as the site does. In a
scenario with `storyLocks` they are not offered, listed or orderable until the flag is recorded, and a defense socket
still reads `NOTHING TO FIT YET`. In a scenario without them, the default vessel among them, they are there from the
start. One flag opens the site and all of them. *The owner's choice: "Lock them out."*

The kernel refuses as well as the screens: an order for a bot or a refit that names a locked fitting is refused in the
player's words, since a lock held only by a screen is one a replay script or a later screen walks past. ***My call.***

*Why:* the publisher's demo runs on the campaign, and Robotics lists every purpose and every fitting of a socket's
kind. Without a lock its Robotics screen would gain parts the demo never speaks of.

## Answers to the issue's questions

1. **Who is the enemy first?** A swarm of rogue drones around a ship an AI took over (Decisions 1, 9, 10).
2. **Where are the fights?** In open space first. A hijacked station and a low-gravity wreck are written down under
   *Later*.
3. **What does the player decide?** The weapon, armour or none, the thruster and core, the mix of bots, and the
   program, of which the line that retreats matters most (Decisions 8, 11, 13).
4. **How far is a fight simulated?** Place by place and tick by tick, in whole numbers and with no roll (Decisions 2,
   3, 11).
5. **Can a bot be lost or damaged?** Both (Decisions 4 to 7). #99 does not have to come first (Decision 19).
6. **What is brought home?** Scrap now (Decision 14). The swarm's program, its full data and a hull design later.
7. **What must a program ask and do?** Two kinds, two questions and no new action (Decision 13).
8. **Is one new purpose enough?** Yes, `combat`. Salvaging is to be equipment a fighter carries in place of a second
   weapon, which is a question for its own design.

## What is built, in order

Each step is a ticket, with a plan of its own in `docs/superpowers/plans/`.

1. **Steering.** The second way of flying (Decision 11), as a pure part of the kernel with its tests. Nothing uses it.
2. **A field with a second crew.** A field holds things of more than one kind, and drones that move and run a program,
   with no weapons yet. `tools/replay-diff.sh master` shows every mining trip unchanged, and the Medium tests pass,
   before the next step begins.
3. **The fight.** Weapons, armour, damage, down, the `combat` purpose, the fighter's and the swarm's programs, the new
   words, scrap, how a trip ends, and the report's lines (Decisions 3 to 6 and 8 to 15), on a test site.
4. **What a trip leaves.** Broken sockets on the roster, the lost crew, save version 19 and repair by refit
   (Decisions 6, 7, 18).
5. **The player's side.** The shipped site and the story lock on everything of a fight, the launch screen, Robotics
   with its broken parts and REPAIR, the new words in the Programs view, the Mission Monitor's drawing and the replay
   (Decisions 16, 17, 20).

## Later, each a ticket and none designed here

- **The hijacked station.** The same kind of swarm indoors, weightless. It needs walls, corridors and line of sight,
  and a new drawing.
- **The low-gravity wreck.** Mobile bots and fixed turrets. No site has gravity today, and World Rules §5 only says
  one is not ruled out. It needs a new way of moving.
- **Salvaging.** Equipment that cuts a hull, most likely taking one of two weapon slots on a new frame, so that the
  player gives up firepower to carry it. A frame with two tool sockets breaks today's rule that one tool gives a bot
  its one purpose and that a program is written for that purpose, and its design has to settle that.
- **What a ship gives beyond scrap.** Richer material, the swarm's program for the player's library, the enemy's full
  data, which opens the Simulation for fights and the reasons in a replay, and a new hull design. A find is a piece of
  the ship with a tag, which a program can ask for by name. "Matter Mix with its own make-up" for each site is promised
  by the GDD and not built, and richer material waits for it or for #128.
- **Words a fight may want next:** a line that sets the distance to keep, one that holds the thrusters under full, one that
  drops a target, the kind `friend`, and what an enemy is aiming at.
- **Sensors.** How far a bot sees, in the socket that still has nothing to fit.
- **Wear that is kept**, so that dented armour costs something.
- **Where a fight sits in the story**, and Recon, which finds the ships (Story §3.6).

## Documents that change with the build

- `docs/design/game-design.md`: §3 and §5.13 say what combat is in this game and what it is not: a trip settled at
  its launch and read afterwards, won by equipment and programs, never steered by hand. §5.10 and §5.13 say what is
  fitted and what breaks. The glossary gains *Fight*, *Swarm*, *Down* and *Repair*; a revision note.
- `docs/design/world-rules.md`: §2 gains the lost ship and its swarm, §4.2's two returns become *Settled* as Decision 6
  has them, and §8 gains "a bot never fights by chance".
- `docs/design/programming.md`: the new kinds and questions, and combat-as-hazard pointing here.
- `docs/design/balance.md`: the weapons', armour's and drones' numbers and their reasons, when the owner tunes them.
- `docs/design/mission-monitor.md`: what a fight draws.
- The nested `CLAUDE.md` files of the code each step touches, as an invariant and a pointer to this spec.
- Issue #99, with what Decision 19 says of it, and #124 and #129, with what this leaves them.

## Constraints

- **The kernel keeps its rules.** No `float` or `double`, no Godot, whole numbers only, and declaration order as the
  determinism contract. Steering and the two shares of a shot round down and say so.
- **The seed's draws are part of the save format.** A fight site's field is grown by its own draws, in an order that
  is then fixed, and the Rift's draws do not move.
- **The publisher's demo does not change.** The shipped site waits for a story flag nothing records, so it is closed
  in the campaign and open on the default vessel. If a closed site would still show on a demo screen, the plan finds
  another way to keep it off. The demo's checkpoints are recorded again for the new save version and still verify.
  Decision 20 keeps the weapons, the armour, the purpose and the fighter's program off its screens as well.
- **Mining trips come out the same**, by `tools/replay-diff.sh`.

## Non-goals

- Salvage cut from a hull, any find but Scrap, and a simulated fight.
- A station, a wreck, gravity, walls or line of sight.
- A new frame, a second tool socket, or a sensor.
- Enemies that plan as one, change their plan between trips, or take over a machine.
- A fight steered by hand, paused to give orders, or decided by a roll.
- Any tuning. The numbers that ship are placeholders, and the examples here promise nothing.
- A place for the fight in the story, or in the publisher's demo.

## Anti-goals

- **A fight the player cannot read.** If a lost fight does not say what broke, when and to whom, the feature has failed
  whatever else it does.
- **A fight won by reflexes or by reloading.** The GDD rules out an action combat game.
- **A mining trip that changed** because fights exist.
- **A loss that strands the vessel.** No fight may leave a vessel unable to make a miner again.

## Left to the builder

- The exact sums of steering and of the two shares, within Decisions 3 and 11, and the one number that gives a top
  speed.
- How a field with no rocks is authored, and what a site's `swarm` block is called and holds.
- How the swarm's program is kept out of the library, and what a lock on a purpose, a fitting and a program is called
  in content.
- Whether loading scrap is the cutting leg at another rate or a leg of its own, and how a steered leg is stored so the
  drawing can ask a place at any milli-tick.
- The shipped numbers, as placeholders.
- The wording of the report's lines and of a refusal, in the house style.

## Done when

- On the default vessel, the player builds or refits a fighter, launches it at the lost ship, and watches it circle
  and fight the drones in the Mission Monitor.
- A fighter whose armour runs low flies home by its program, and a trip with one survivor brings every bot home, the
  fallen with broken fittings that REPAIR puts right at a factory.
- A trip on which every bot goes down brings the craft home empty, and those bots are gone from the roster.
- Scrap from downed drones lands in the pad's hold and a reactor recycles it.
- The same seed, crew and programs end the same way after a save and a load, and a replay of the fight agrees with the
  trip.
- `tools/replay-diff.sh master` reports every mining trip identical, the quick and Medium tests pass, and the demo's
  checkpoints verify.
- The GDD says what combat is in this game, and what it is not.
- Each step under *What is built* has a ticket.
