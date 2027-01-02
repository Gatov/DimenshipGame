# A Frame's Size Says What Goes on It: Design

Date: 2027-01-02
Status: Built, and amended three times the same day by the owner: Decision 6 (only the Hauler fights, and the Surveyor is built for gravity), Decision 7
(the Surveyor has a hover engine and takes no other thruster) and Decision 8 (the corridor asks for it). The owner's are the two sizes, that the small
frame takes no mining equipment, no big power source, no weapon and no thruster of the void, and that the large one takes no camouflage. The rest of the
table is its author's, and so are the hover engine's numbers, listed under *Calls to check*.

## Goal

The Surveyor is a small machine, and a player could hang a mining laser and the largest power core on it. Then the two frames differ in nothing but
how much they carry, and the small one reads as a Hauler with less hold. Each frame now has a size, and a part may say which size it is made for.

**Not goals:** a third frame or a third size; any change to a part's numbers, to a frame's space, or to how a bot flies, mines or fights. (A new part
was one too, until Decision 7.)

## Source material

- The owner, 2027-01-02: "this bot is small. We should restrict what's in it, making rules. For example, mining equipment and big power source
  shouldn't. Same should be true for other hulls. For now I can think of just 2 types we have - bigger and small".
- The owner, later that day: "No current weapons can fit small hull. Camouflage can't fit hauler (it's a lamp). Only hauler frame can equip weapons.
  Also, surveyor bot is for gravity".
- The owner, asked whether the two lighter thrusters should be closed to it as well: "yes, surveyor shouldn't take those thrusters either. But it
  should have hover something engine".
- The owner, asked whether the corridor should refuse a bot with no engine: "yes, corridor mission should require the hover engine".
- `2026-12-25-bot-equipment-and-robotics-design.md` ("the equipment spec"), Decisions 1, 3, 6 and 12, and its third call to check: "either frame can
  be made into a miner". **That no longer holds.**
- `2026-12-29-camouflage-design.md`, Decision 6 and its third call to check: AUTO FIT's story set on both frames. **Only the Surveyor has one now.**

## Decisions

### 1. A frame has a size, and the size is not its space

`frame.size` in `items.json` is `small` or `large`, and required. The Surveyor is small and the Hauler large.

*Rejected:* reading the size off the frame's volume. A retune of a frame's space would then move parts on and off it, and nobody would have said so.
Space still decides how many parts go in, and the size which.

### 2. A fitting names the one size it goes on, or none

`size` on a fitting is optional. With it, the part goes on frames of that size alone; without it, on any. `FrameDefinition.Takes` is the one place
the question is answered, for a player's build, a refit, a basic set, a save and the screen.

*Rejected:* naming frames by id, which a third frame would be left out of until every part was edited; and a list of sizes, which says nothing with two
sizes that one word or none does not.

A build that breaks the rule is refused like any other that cannot be fitted, in words that say which frame to use:
`Mining Laser Mk1 goes only on a large frame.` The loader holds a basic set to it, and a thruster's limit of acceleration is asked only of the frames it
goes on.

### 3. The table

| Goes on | Parts |
|---|---|
| **Large only** (Hauler) | Mining Laser Mk1, Pulse Gun Mk1, Rail Gun Mk1, Compact Thruster, Standard Thruster, Heavy Thruster, Power Core Mk2, Endurance Cell |
| **Small only** (Surveyor) | High-Res Evidence Camera, Camouflage, Hover Engine |
| **Either** | Power Core Mk1, Armour Plate Mk1 |

*Why:*

- The laser, the two weapons, the thrusters and the two big power sources are the owner's.
- The camera and the camouflage are what a small machine is for. A bot passes for a ceiling light by being about as large as one.

So `Mining rocks` and `Fighting drones` have one basic set each, on the Hauler, and `Story missions` one, on the Surveyor. What a bot is for is still
asked of its tool and never of its frame, in the kernel and on every screen: a Hauler is a miner or a fighter, and a frame with no tool is neither.

### 4. Robotics says it

- **A part for the other size stays on the list**, greyed, with the sentence of Decision 2. Left out, the player would look for the laser on a Surveyor
  and never learn where it goes.
- **A socket for which everything on offer is for the other size reads `NOTHING TO FIT YET`** and opens no list. In a campaign that is a Hauler's
  DEFENSE until the story brings the armour plate.
- **A draft moved to the other frame loses what that frame does not take**, and its strip names the parts: `THE SURVEYOR TAKES NO: MINING LASER MK1,
  HEAVY THRUSTER`. It replaces `NO SOCKET FOR:`, which is now one of two reasons.
- **AUTO FIT offers a frame only the work it can do**, as it did.

### 5. Only a small frame is drawn in disguise

`hauler_frame.camouflaged.svg`, drawn earlier the same day, is gone: no Hauler can wear camouflage. A frame that takes camouflage needs the second
drawing, and `BotArtTests` asks for it by the catalog.

### 6. Only the Hauler fights, and the Surveyor is built for gravity

Both weapons are `large`, and the Surveyor's fighting set is gone. The Surveyor is built for places with gravity and the Hauler for the void, where
nothing weighs anything (`docs/design/world-rules.md`, section 5). Every site there is agrees: the corridor is at home, and the rocks and the two
wrecks are in open space.

**No launch asks for a frame.** A site takes a tool's purpose and no tool goes on both frames, so each frame is already kept to its places, and a rule
about frames could be broken by nothing a player can build. `EachShippedSite_TakesOneFrame_TheSurveyorUnderGravity_AndTheHaulerInTheVoid` holds it, and
fails the day a tool or a site breaks it. What a launch does ask is whether the bot can hold itself up (Decision 8).

*Rejected:* a loader rule that a weapon is always `large`. The owner speaks of the weapons there are now, and `NoWeapon_GoesOnTheSurveyor` asks it of
each that ships.

### 7. The Surveyor has a hover engine, and no other thruster

The three thrusters there were push a bot through the void, so they are `large`, the Hauler's. The **Hover Engine** is new, `small`, and goes in the
same THRUSTER socket. It is a thruster, and no new kind of fitting or socket.

| | Hover Engine | Compact Thruster, beside it |
|---|---|---|
| Space, mass | 150 kg, 100 kg | 200 kg, 140 kg |
| Power | 100 | 120 |
| Takes | 15 kg Basic Metals, 600 of energy | 30 kg, 600 |
| Force, turn | 3,000, 3 ticks | 10,000, 3 ticks |

- **The Surveyor's own power goes from 200 to 300**, so the camera (150), the camouflage (50) and the engine (100) run on it with no core and nothing
  to spare. Without that the camera and the camouflage leave nothing, and a Surveyor with an engine would need a core as well.
- **AUTO FIT's story set has it.** With it the evidence bot takes 100 kg of metal where it took 85, and 7,500 kg of rock in all: one trip still pays.
- **How fast it flies a bot matters nowhere yet.** A bot is flown by its thruster only in a field, and no field takes a Surveyor, so its force and its
  turn are placeholders.

*Rejected:* a socket kind of its own, which would put an empty box on every Hauler or a second one on the Surveyor.

### 8. A place with gravity asks for an engine that hovers

Content says both halves, as it does of a disguise (camouflage spec, Decision 3). A timed site may have `"gravity": true`, and a thruster may have
`"hovers": true`. The corridor has gravity and the Hover Engine hovers. A launch to a site with gravity refuses a bot with no such thruster, by name
(`SE-K8 has no hover engine.`), and one whose engine is broken as it refuses any broken thruster. Robotics says `NO HOVER ENGINE` on the bot's card.

- **It is told after the camera and before the camouflage**: what keeps a bot from its work, in the order the parts are fitted.
- **Gravity on a field is refused.** A field's bots fly as in the void, and its sums know no weight.
- **A field does not refuse a bot that hovers.** Nothing that hovers carries a tool any field takes, so the rule would have nobody to turn away.

*Rejected:* asking the corridor for any thruster at all, which today comes to the same. The reason a player reads would be `has no thruster`, and a small
thruster for the void, the day there is one, would hang a bot from a ceiling.
*Also rejected:* naming the engine's id at the site. A second engine would be refused there until somebody remembered to list it.

**The demo's bot has one part more.** DIRECTIVE 4 asks for the camera, the hover engine and the camouflage, each with its line, and the briefing, the
hint, the autopilot and the rehearsal sheet say so. The bot takes 100 kg of metal where it took 85 and is home two ticks later, so every beat from there
on opens two ticks later. Nothing else in it moves.

## What follows

- **No shipped build is over its frame's space any more.** A Surveyor's largest parts take 600 of its 1,200 kg, and a Hauler's 1,550 of 2,400. The rule
  stays, for parts to come, and its tests use frames of their own.
- **The demo builds the same bots for the same work**, a Hauler to mine, a Surveyor to film and Haulers to fight, and the Surveyor with one part more
  (Decision 8). Its checkpoints were recorded again.
- **A Surveyor is a witness or nothing, for now.** The core Mk1 and the armour plate still go on it, and neither does anything for it yet: all it can
  be given runs on its own power, and it has to wear camouflage where the plate would be.
- **Nothing that goes on a Surveyor can leave it short of power.** The rule stays, for parts to come, and its tests give a Surveyor a part no order would.
- **Saves made before are reported as drift**, as on any change of content (0.18.0). A saved bot that breaks the table is named with its reason, and
  nothing is taken off it.

## How we know it works

1. `FrameSizeTests` holds the whole table, so a new part with no thought given to its size fails a test.
2. The loader refuses a frame without a size, a size it does not know, and a basic set its frame does not take; each by a test that breaks one thing.
3. `RoboticsScreenTests` holds the listed refusal, the lost parts and their note, and the box with nothing to fit.
4. The demo's playthrough and its checkpoints run with the one part more, and the replays' scripts with no change to them.
5. `NoThruster_GoesOnBothFrames` asks it of every thruster there is, and `ShippedBotTests` holds the Surveyor's set: its cost, and that the corridor
   takes it and not one without the engine.
6. `GravityLoaderTests` breaks each rule of Decision 8 by itself, and `BotPurposeTests` launches a bot with no engine, a broken one, a thruster of the
   void and a repaired one at the corridor.

## Calls to check

1. **The camera is the Surveyor's alone**, as the camouflage is.
2. **The core Mk1 and the armour plate still go on a Surveyor**, though nothing it does today needs them.
3. **The hover engine's numbers**, and the Surveyor's 300 of power that pays for it.
4. **The demo's words for it**, in DIRECTIVE 4 and on the presenter's sheet, and whether that beat still fits its 40 seconds by hand.

Settled by the owner, 2027-01-02: no weapon and no thruster of the void on a Surveyor, no camouflage on a Hauler, and a hover engine for the corridor.
