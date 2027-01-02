# A Frame's Size Says What Goes on It: Design

Date: 2027-01-02
Status: Built. Two sizes, and a small frame that takes no mining equipment and no big power source, are the owner's (2027-01-02). The rest of the
table is its author's, listed under *Calls to check*.

## Goal

The Surveyor is a small machine, and a player could hang a mining laser and the largest power core on it. Then the two frames differ in nothing but
how much they carry, and the small one reads as a Hauler with less hold. Each frame now has a size, and a part may say which size it is made for.

**Not goals:** a third frame or a third size; any change to a part's numbers, to a frame's space, or to how a bot flies, mines or fights; a new part.

## Source material

- The owner, 2027-01-02: "this bot is small. We should restrict what's in it, making rules. For example, mining equipment and big power source
  shouldn't. Same should be true for other hulls. For now I can think of just 2 types we have - bigger and small".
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
| **Large only** (Hauler) | Mining Laser Mk1, Rail Gun Mk1, Heavy Thruster, Power Core Mk2, Endurance Cell |
| **Small only** (Surveyor) | High-Res Evidence Camera, Camouflage |
| **Either** | Compact Thruster, Standard Thruster, Power Core Mk1, Pulse Gun Mk1, Armour Plate Mk1 |

*Why:*

- The laser and the two big power sources are the owner's. The rail gun and the heavy thruster are of the same kind: the largest tool there is, and a
  thruster that takes two thirds of the Surveyor's space.
- The camera and the camouflage are what a small machine is for. A bot passes for a ceiling light by being about as large as one.
- Both frames may still fight, with the pulse gun and the plate, so a player who wants a light fighter has one. The Surveyor's own 200 of power and
  the core Mk1 run all it can be given.

So `Mining rocks` has one basic set, on the Hauler, and `Story missions` one, on the Surveyor. What a bot is for is still asked of its tool and never
of its frame, in the kernel and on every screen: a Hauler is a miner or a fighter, and a Surveyor a witness or a fighter.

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

## What follows

- **No shipped build is over its frame's space any more.** A Surveyor's largest parts take 950 of its 1,200 kg, and a Hauler's 1,550 of 2,400. The rule
  stays, for parts to come, and its tests use frames of their own.
- **The demo plays as it did.** It builds a Hauler to mine, a Surveyor to film and Haulers to fight. Its checkpoints were recorded again and differ in
  the content version alone.
- **Saves made before are reported as drift**, as on any change of content (0.15.0). A saved bot that breaks the table is named with its reason, and
  nothing is taken off it.

## How we know it works

1. `FrameSizeTests` holds the whole table, so a new part with no thought given to its size fails a test.
2. The loader refuses a frame without a size, a size it does not know, and a basic set its frame does not take; each by a test that breaks one thing.
3. `RoboticsScreenTests` holds the listed refusal, the lost parts and their note, and the box with nothing to fit.
4. The demo's playthrough, its checkpoints and the replays' scripts run with no change to them.

## Calls to check

1. **The rail gun and the heavy thruster are the Hauler's alone.** A Surveyor with a rail gun would be a light sniper, if that is wanted.
2. **The camera and the camouflage are the Surveyor's alone.** Before, AUTO FIT could build a filming Hauler that also passed for a ceiling light.
3. **The standard thruster goes on both.** It takes a third of the Surveyor's space.
4. **Both frames may fight.**
