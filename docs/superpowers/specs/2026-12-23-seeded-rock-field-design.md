# A Rock Field Is Grown From a Seed and Flown With Real Motion: Design

Date: 2026-12-23
Status: Built, 2026-12-24. The owner's look at it is still due.
Ticket: #97. It replaces the fixed, one-axis field of `2026-12-20-mining-bot-programs-design.md` ("the bot programs
spec", its Decisions 1, 3, 4 and part of 6) and the rock drawing of `2026-12-14-rift-mining-animation-design.md`.
Mockup: `docs/art/rock-field/mockup.html` (open it in a browser; throwaway, approved for its look).

## Goal

Every trip to the Shallow Rift finds a new field: rocks of many sizes, scattered in a plane. Bots fly between them with
real thrust, cut dust off a rock until they are full or it is gone, and may share a rock or fill up from several. The
player writes programs that do well on fields they have not seen.

## Why

A program today can only choose which of eight equal rocks comes next. Every rock is one full load, so there is never a
question of whether a rock is worth the flight, when to go home, or what to do with half a hold. The owner wants rocks
that differ in size so that a program can keep getting better, for example by ignoring the small ones.

## Source material

The owner, 2026-12-23, in conversation:

- "I think we need rocks that differ in size, smaller ones shouldn't fill the initial mining bot, probably 1/3 of the
  weight, and biggest should be up to 3x of the initial bot capacity. This will give chance to even further improve
  program later on by ignoring smaller rocks for example."
- "The time it takes to break the rock should be a function of rock size (let's start with linear), But the bot mines the
  rock (reducing it's size) until it's full (by the program)."
- "we probably need some 'bells and whistles', like generated nebulas on background that not moves with the screen (it's
  too far)", and particles.
- On when the player sees the field: "Only on arrival. It's not a dice, the whole simulation is repeatable from the seed."
  Rehearsals are to repeat by starting the generator from a fixed seed.
- On two bots at one rock: "yes, they can, but they need to position themselves apart. each one is filling their storage
  from the rock by the mining time (they collect dust using electrostatics as it breaks from the rock)".
- Planned flights (approach A), a first bot that carries **1,600 kg**, and the mockup's look: "Looks right".

Everything not in that list is a proposal, marked *(proposed)* where it is a choice the owner may want to change.

## Non-goals

- Bots that change course in flight, drift, or steer around each other.
- Rocks that move, collide or are lost; hostiles; hazards.
- A field that remembers. Each trip's field is its own and what is left of it is gone when the craft leaves.
- A load that slows a bot down, and upgrades to a bot's capacity, thrust or cutting.
- A second mining site. The rules below are a site's content, so one needs no new code, but none is authored here.
- The corridor's scene, its bot and its background.
- Analysis of a replay (#115).

## Anti-goals

- A trip on screen that is not the trip the kernel flew.
- A number shown before arrival that gives the unseen field away.
- A field no program can fill the hold from.
- A background that makes a rock, a bot or a reading hard to see.
- A trip that never ends, whatever the program.

## Approaches

They differ in how a bot moves; fields, cargo and program words are the same in each.

| | What it is | Trade-off |
|---|---|---|
| **A. Planned flights (chosen by the owner)** | A bot flies straight from stop to stop: turn, burn, flip halfway, brake, arrive at rest. A formula gives the flight's length and the bot's position at any moment | Short hops are slow for their length, which is what makes a small rock poor value. It extends today's run of legs, so replays and scrubbing keep working. A bot cannot change its mind in flight |
| B. Physics every tick | Position and velocity stepped each tick, with steering | Looks the most alive and suits moving rocks or hostiles. Needs a controller that always arrives in integers, and every position kept for the animation |
| C. Distance over speed, thrust only drawn | Today's | Not real motion, and short hops stay cheap, so skipping a small rock would save nothing |

B can replace A later without changing what a site, a bot or a program says.

## Decisions

### 1. The field is grown from a seed the mission saves

- A launch to a field site draws one 64-bit number from the world's `RngDomain.Mission` stream, which nothing uses today,
  and saves it on the mission. The field is a pure function of the site's content and that seed. It is never saved.
- `Mission.RngStream`, always 0 and documented as something else, is replaced by the seed. Saves move to **version 13**;
  version 12 is refused with no upgrader, as each version before it was, and the demo's checkpoints are re-recorded.
- A timed site draws nothing.
- The generator is integer arithmetic only, written in the kernel, with its algorithm fixed by a test that pins the first
  numbers of a seed. .NET's `Random` is not used: its sequence is not promised between versions.
- **Every new game still starts from `ScenarioSeeder.DefaultSeed`**, so the same launches in the same order meet the same
  fields. That is what makes a rehearsal repeat, with nothing added for it. Loading a save cannot change a trip's field.
- A launch that is cancelled has used its number, and the next launch gets the next one. The field was never shown, so this
  gives nothing away.

### 2. A site authors the rules, not the rocks

The Rift's `field` becomes (names are the builder's):

| It says | The Rift |
|---|---|
| The kind of target the rocks are | `rock`, as now |
| Rock loads: a list of sizes, small to large | 530, 700, 920, 1,210, 1,600, 2,110, 2,780, 3,660, 4,800 kg |
| The least a field holds in all | 16,000 kg, twice the craft's hold |
| The fewest and most rocks | 6 and 16 |
| The area, in metres from the craft's dock | 40 to 300 out, 55 either side |
| The least gap between two rocks' centres | 34 m |
| How far a bot stands from a rock's centre | 20 m |
| `unloadTicks`, `workLimit` | 2 and 600, as now |

- **A load** is drawn by picking a pair of neighbouring sizes evenly, then a whole number of kilograms evenly between them.
  The list is spaced by equal ratios, so small rocks are as common as big ones, without a logarithm in the kernel.
- Rocks are drawn until the field holds the least total and the fewest rocks. A rock's load is raised when the rocks still
  allowed could not otherwise reach the total, so **every field can fill the hold**.
- **A place** is drawn evenly in the area, again when it is too near another rock, up to a fixed number of tries; then the
  try with the widest gap is taken. The generator always ends.
- Rocks are numbered nearest the dock first, as now, so Rock 1 is the nearest.
- The site's `yields` names the item, and its quantity is the least total. The most a trip can land stays
  `min(total, craftHold)`, so a launch keeps back the same 8,000 kg of room and **the economy does not move**.
- The loader refuses, by field: sizes that are not at least two and rising, a least total no pad's `craftHold` is below, a
  most of rocks that cannot reach the total, an area or gap that cannot hold the rocks, and more bots than there are places
  round a rock.

### 3. What the first bot can do

These are the bot's, on its item, and replace `speed` and the field's `cutTicks`, because the job belongs to the equipment:

| Extraction Bot | |
|---|---|
| Carries | **1,600 kg** (it carried a whole 2,000 kg rock) |
| Cuts | 200 kg a tick |
| Thrust | 8 m per tick, every tick |
| Turning | 4 ticks a flight: off the old heading, the flip, onto the new one |

The capacity is the owner's. The other three are proposed starting values, from a throwaway model over 200 fields:

| Program | One bot's work | Two bots' work |
|---|---|---|
| Nearest Rock | 226 ticks (middle nine tenths 185 to 284) | 155 (118 to 228) |
| Fills up before going home | 204 | 132 |
| Also skips small rocks | 192 | 125 |
| Fills up and prefers a free rock | 204 | 118 |

A trip is 50 ticks more than its work, so a typical one-bot trip is 276 ticks, 55 s at ×5: the top of the 35 to 55 s a
shipped trip is held to. **The plan retunes thrust, cutting and the area against the real kernel** until the typical trip
with one bot and with two is inside that window, and records the numbers it settles on in `docs/design/balance.md`. The
capacity, the sizes' range (a third of a bot to three bots) and the 8,000 kg hold are not to move.

### 4. A flight

- A flight over distance `d` at thrust `a` takes the turning ticks plus the least whole `t` for which `a × t² ≥ 4 × d`: burn
  for half, brake for half, arrive at rest. There is no top speed.
- One function in the kernel answers a flight's length and the bot's position at a moment in it, in whole millimetres. The
  drawing asks the same function, so a bot is drawn where the kernel has it.
- A bot ends every flight at rest, facing what it came for. **A flight once begun is finished.** A bot whose rock was cut
  out meanwhile arrives, finds it gone and chooses again from there. A bot recalled in flight does the same and then
  comes home.

### 5. Bots never touch *(proposed, and not objected to)*

- **At a rock** there are eight places, evenly round it at the standing distance. A bot picks its place as it sets off: the
  one nearest to it that is a bot's width (16 m) from every place another bot holds or is flying to, and 18 m from the
  centre of every other rock, which clears the largest rock and half a bot. If none is that clear, the nearest that no bot
  has.
- **At the craft** each bay has its own dock, 16 m apart, and a flight home ends at the bot's own.
- **In flight** each bay flies at its own depth, as aircraft keep to flight levels. Paths may cross on the screen, and one
  bot then passes behind the other. The same holds for a rock lying between two stops.
- Waiting for a path to clear, and flying round, were rejected: a bot cutting on someone's path could block it for a long
  time, and the player would see delays no rule of theirs explains.

### 6. Cutting

- Each tick a cutting bot takes the least of: its cutting rate, the room left in it, what is left of the rock, and the room
  left in the craft's hold beside everything landed and carried. Bots at one rock take in bay order. So cutting time is
  linear in weight, two bots empty a rock twice as fast, and the hold is never overfilled.
- A cut ends when the bot is full, the rock is gone or the hold is spoken for. A bot reads its rules between activities and
  not during a cut, as now, so what happens next is the program's.
- What is left of a rock stays there for a later visit by either bot. A small scrap stays a target.
- **The craft recalls its bots** when what is landed and carried fills the hold, or no rock is left, or at the work limit.
  A cut under way at the limit ends there, and what the bot has comes home.
- The old rules go with the whole-rock cut: one bot at a rock at a time, waiting for it, and a rock too heavy for the room
  left counting as gone.

### 7. What a program can say

- **New condition: `cargo is ≥ 100 % full`**, a comparison and a percent of the bot's capacity, in the form the pad's
  `storage is … % full` has. With 0 to 100 it covers "is full" and "half full". `this carries cargo` stays.
- **A rock's `load` is what is left of it**, read each time a target is chosen. **`distance` is in the plane**, from the bot.
- **`locks`** still counts the other bots targeting a rock.
- A target is kept until its rock is gone or a return drops it, as now. Nothing else in the language changes.
- The shipped **Nearest Rock is unchanged**. It goes home with any cargo, so on a field of small rocks it flies back a third
  full. Filling up first is the improvement a player finds: change `if this carries cargo` to `if cargo is ≥ 100 % full`.
- A bot that has cargo and no rule that moves it stays where it is, and the report says so, as now.

### 8. The report

One line per thing a player would ask about. The wait at a taken rock goes, and two lines come *(wording proposed)*:

| Case | It says |
|---|---|
| Two bots were both cutting a rock as it ran out, and one left it not full | `BOTS 1 AND 2 SPLIT ROCK 3: 350 KG EACH` (`350 AND 410 KG` when unequal) |
| A bot arrived at a rock already cut out | `BOT 1 FOUND ROCK 6 GONE: BOT 2 HAD CUT IT` |

The lines for a bot that never left, one that held cargo, one no rock matched, a short trip, a full hold and the work limit
stay. **Held cargo now counts only the ticks a loaded bot stands idle.** Today it counts every tick between a cut and the
flight home, which would scold the very program this design wants players to find, one that goes on to a second rock.

### 9. The field is unseen until the craft arrives

- **The launch screen shows a typical range**, `TYPICAL TRIP 3:10 TO 4:20`, in place of the exact estimate. It flies the crew
  and programs in the bays over 20 sample fields of the site, grown from fixed seeds, and shows the range without the two
  shortest and two longest. Changing a program or a bay changes it, so programs can be compared before a launch.
- The samples are the same for every launch and draw nothing from the world. The real field is never one of them on
  purpose, and the screen never works it out.
- The one-bot ghost, what a crew saves, `SAVES NO TIME` and the trip bar read the samples' middle values. The haul stays
  the most the trip can land.
- The samples are flown again only when the site, the crew or a program changes, never on a tick's refresh.
- **Until arrival, no surface says how long the work is or when the craft is home**: the feed's header reads the time to
  the site, and a bar measures the way there. From arrival, `HOME IN` is exact, as now, since the craft has seen the field.
  This holds for the feed, the cards, the pad's card and the inspector alike.
- **No rock is drawn before arrival**, on the feed or a card. A launch can be cancelled while it prepares, so a field shown
  then could be cancelled and drawn again until a rich one came. The nebula, stars and dust show from the launch: they come
  from the same seed but say nothing about the rocks. When the craft has arrived, a scan ring spreads from it and the rocks
  fade in as it passes, over about a second of frame time. Under reduce motion they appear at once. *(The ring is
  proposed.)*
- **The launch screen's picture of the site is its artwork alone**, cropped to the station and the near field, with
  `6 TO 16 ROCKS` where it counted them. A sample field drawn there would be read as the one the player will get.
- A replay is of a trip that is home, so its readings are exact from the start. Its rocks still appear at arrival, as they
  did on the trip.

### 10. What the Missions panel draws

The look is the approved mockup's. `docs/art/rock-field/mockup.html` is the reference for each part, and the shell's own
rules (palette, projection glow, scrims, reduce motion, frame time) win where the two differ.

- **Every near rock is a real one**, where the kernel has it, at one scale for the whole field (1.5 scene units a metre, so
  the field is 390 by 165 units in the 1600 by 300 scene). The sidecar's `rock_k`, `stand_k` and scenery rocks go; it
  keeps the station and the docks. The far, dashed rocks stay in the artwork.
- **A rock's drawn size follows the cube root of what is left**, about 14 units across at 530 kg and 29 at 4,800. It shrinks
  as it is cut and ends in a puff of dust. The halves and shards go. Its shape and spin come from the seed.
- **Cutting**: the laser, dust breaking off the rock and curving along a faint static field into the bot's mouth, a little
  of it lost.
- **Flight**: plume while burning, small thruster puffs at each turn and the flip.
- **The bay 2 miner is drawn a little smaller and dimmer**, and behind, for its depth.
- **Readings on the feed**: what is left in kilograms under each rock, and a cargo bar over each bot.
- **The camera** follows the first miner that is out, closer in: a window 125 units high where it was 200. While bots cut one
  rock it keeps them all in view.
- **The header** counts what is landed and carried, not rocks cut out of a total, since a rock is no longer a unit of work.

### 11. The background

- **A nebula, generated from the trip's seed**, fixed to the view: it does not move with the camera. Four colour pairs
  (cold, violet, ember, green), chosen by the seed, at the mockup's Medium strength. The colours join `ShellPalette`.
- **Stars** fixed with it, a few of which twinkle.
- **Dust in three layers** that move at different rates as the camera does, one of them in front.
- **Rare events**: an ice streak about every 13 s and a far flash about every 19 s.
- The nebula, stars and dust are the same for the same seed, so a replay looks like the trip. Rock dust and thruster puffs
  are functions of the trip's moment, so a pause holds them and a scrub draws them right. Drifting dust, twinkling, streaks
  and flashes run on frame time.
- Under reduce motion, everything on frame time holds still and streaks and flashes do not appear. A card is a still and
  draws the nebula, stars, rocks and bots only.
- It belongs to field sites. The corridor keeps its own background.

### 12. The lesson and the demo

DIRECTIVE 8, *Teach the miners to share the field*, keeps its steps and what ticks them. Its reason is no longer true, so
its briefing becomes *(proposed words, for `docs/design/story.md` first)*:

> Both miners go for the nearest rock. When it is a small one they split it, and each has to fly on nearly empty. One should
> look for a rock nobody has taken.

The payoff is the report: `BOTS 1 AND 2 SPLIT ROCK 3: 350 KG EACH`, and on the player's program, no such line while other
rocks are free.

The publisher's demo flies the Rift on whatever fields the default seed gives. The plan checks the demo's own trips: each
inside the 35 to 55 s window, and rocks of clearly different sizes in the first field. If they are not, **`DefaultSeed` is
changed** to one that gives good ones; the demo gets no field of its own.

### 13. "No dice" is said more exactly

The GDD (§5.12) and `docs/design/world-rules.md` say that the same mission to the same place ends the same way, and that a
field is fixed rocks. They become: **a trip's field is settled the moment it is launched, and nothing during a trip is left to
chance.** The same field, crew and programs always end the same way, the report says why, and no reload changes it.

## What else changes

- **Replay harness.** Its trips meet seeded fields, so every script's report moves once. `tools/replay-diff.sh` is not a check
  for this change.
- **Documents**, in the commit that builds each part: GDD §5.8, §5.12 and glossary; `world-rules.md` §2.6 and its table;
  `mission-monitor.md` §4, which says positions are for presentation only; `story.md` §3.6; `balance.md` for the bot's numbers
  and typical trips; notes on the two specs this replaces parts of; the nested `CLAUDE.md` files.

## How we know it works

1. The same site and seed give the same field, and a test pins one field exactly.
2. Over many seeds, every field holds at least 16,000 kg in 6 to 16 rocks, each 530 to 4,800 kg, in the area, and Nearest Rock
   lands 8,000 kg from it before the work limit with one bot and with two.
3. A world saved mid-trip and loaded finishes byte for byte as one never saved. A version 12 save is refused.
4. A trip replays from the log exactly as it flew after a save, a load and later trips.
5. No bot ever takes more than its capacity, the rock or the hold allows, and what rocks lose equals what lands.
6. Two bots at one rock stand at least a bot's width apart and empty it in half the time.
7. On one field, a program that fills up and one that does not land in different times, and one that skips small rocks never
   targets one while a bigger is left.
8. The bot's drawn place equals the kernel's at every tick of a run.
9. Before arrival, nothing shown but the background differs between two launches that differ only in their seed, and no
   rock is drawn.
10. The typical trip, and the demo's own trips, last 35 to 55 s at ×5.
11. The demo plays to its end, its checkpoints load, and the campaign's lesson ticks through.
12. The owner looks at the feed at the console's default and raised heights, and at a card.

Long runs (the Slow suites, replay sets, an export and a rehearsal) only when the owner says so.

## Left to the builder

- Names of types, fields, files and JSON words, and the generator's algorithm.
- How the scene is told where a trip's rocks and stands are; one way is to give the existing named places a per-trip set
  beside the sidecar's.
- How the nebula is made (a shader or a small generated picture), as long as the same seed looks the same.
- Counts, lifetimes and sizes of particles, and how the static field is drawn.
- The order of building. Kernel first, then the words, the launch screen and feed readings, the scene, and the background last.
