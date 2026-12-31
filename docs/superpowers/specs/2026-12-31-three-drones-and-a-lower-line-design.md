# Three Drones, and a Lower Line: Design

Date: 2026-12-31
Status: Asked for by the owner, 2026-12-31. Built on `claude/three-drone-lesson`, not merged, and rehearsed to the end of the demo the same day (9:55 as recorded, both fights as told here). The numbers and Decisions 2, 4 and 5 are the builder's, for the owner to correct.
Changes: `2026-12-30-pgc-demo-fights-design.md` (Decisions 5 and 6: the lesson's edit and the seed) and `2026-12-29-fighter-programs-worth-writing-design.md`
(the first fight, which asked for nothing).

## Goal

The owner, 2026-12-31: *"Let's tweak enemies, so, they will barely win with 3 drones and use 3 drones seed. Small improvement in program should make a win. In our
case - reducing the flee treshhold."*

So the first fight a player meets is lost by a hair with nothing written, and one number makes it a win. The lesson was a line deleted; it is now a number lowered,
which is a smaller thing to do and says more: the rule was not wrong, it was too careful.

## What was measured

Two Haulers on the basic set, 300 swarms, three drones, Basic Fighter with only its armour line changed:

| Drone | flees < 30 % | < 25 % | < 20 % | < 15 % | never | drones left when lost at 30 % |
|---|---:|---:|---:|---:|---:|---|
| 240 strength, 45 every 5 ticks (before) | 100 % | | 100 % | 100 % | 100 % | |
| 300, 45 every 4 | 70 % | 85 % | 92 % | 97 % | 100 % | one, 85 times in 90 |
| **315, 45 every 4** | **40 %** | 64 % | 80 % | **91 %** | 100 % | **one, 166 times in 178** |
| 330, 45 every 4 | 28 % | 50 % | 71 % | 86 % | 100 % | one, 199 times in 214 |

Nobody was lost in any of them. Something was broken in 6 % of the fights at 30 %, 48 % at 15 % and 74 % with no line, so each step down has a price.

## Decisions

1. **A drone of the Ship Wreck holds 315 and fires every 4 ticks**, where it held 240 and fired every 5. Its shot, reach, turning and Scrap stay.
2. **The wreck is guarded by three, always.** Four of these cannot be beaten: no program that ships wins one fight in 300. Two are beaten by every program without a scratch, and with
   two to three half the simulation's swarms say nothing about the line. The place and the way they fly still differ from swarm to swarm. The freighter keeps its three to five and its
   own drones, so the number that varies is what the second site brings.
3. **The lesson's edit is `30` to `15`** in `if armour is < 30 %`. The step's rule does not change: it was always ticked by a fighter that stays down to 15 %, however it is written, so a player
   who deletes the line is told they did it too.
4. **The campaign's seed is another.** On it the first fight is lost with one drone left and nothing broken, the same swarm is won at 15 %, and the second fight is won.
   **It is 504**, and not the first that gives those fights: the seed draws the rock fields too, so it was also held to a first mining trip as short as before, and to the miners' lessons after the
   demo paying off as they are told. Of some 2,500 tried, four did all of it. The twenty swarms of the simulation then read 11 won as flown and 18 at 15 %, and three and ten parts broken.
5. **The preset programs are not touched**, and neither are the plate, the guns or the freighter. `FightNumbersTests` holds all it did but one line: the first fight was won with nothing
   written, and is now lost more often than not.

## Done when

`FightNumbersTests` and `DemoFightsTests` hold the above, the words said are the simulation's numbers, the checkpoints are recorded again, and the autopilot types the number.
