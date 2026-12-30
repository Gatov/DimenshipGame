# The Fights, Tuned: What Was Measured

Date: 2026-12-30
For: issue #145, `docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decisions 1 and 3
Content: 0.10.0 before, 0.11.0 after. The reasons are in `docs/design/balance.md`, *Fights*; `FightNumbersTests` holds the targets.

## How it was measured

Every crew is two Haulers on the basic set, with a Pulse Gun or a Rail Gun, both on one program, flown by the kernel's own `FieldRun.Of`. A crew's score is
the metal its bill leaves it: what landed at 0.9 kg of metal a kilogram of Scrap, less what REPAIR takes, less 390 kg for each lost bot, which is what building
one takes. The bill itself puts no price on a lost bot.

A few thousand sets of numbers were searched by a throwaway program at 40 to 70 swarms a site each, and what it found was measured again over swarms it had not
seen. The tables are of 1,000 swarms a site for the numbers that ship.

"Stays" is Basic Fighter without its armour line, which goes home once it cannot fire. "Never leaves" is Basic Fighter without its Go home rule.

## Before

Over 300 swarms a site, with Pulse Guns.

- Staying won every fight at both sites, and no crew was ever lost. So the armour line of Basic Fighter was wrong everywhere.
- Basic Fighter won 70 % at the Ship Wreck and 49 % at the Lost Freighter, and it won or lost by the number of drones drawn: 100 % against two, 5 % against four.
- No preset was ahead of it at the freighter.
- With Rail Guns, Basic Fighter won 98 % and more at both, since its best range was the drones' far range.

## After: metal a trip, and fights won

| Program | Wreck, Pulse | Freighter, Pulse | Wreck, Rail | Freighter, Rail |
|---|---:|---:|---:|---:|
| Basic Fighter | 217 kg, 68 % | 78 kg, 33 % | 349 kg, 95 % | -24 kg, 7 % |
| Take Turns | **326 kg, 90 %** | 222 kg, 63 % | **378 kg, 100 %** | **360 kg, 89 %** |
| Focus Fire | 217 kg, 69 % | **295 kg, 76 %** | 107 kg, 37 % | 27 kg, 16 % |
| Stays | 335 kg, 100 % | 142 kg, 74 % | 364 kg, 100 % | -110 kg, 41 % |
| Never leaves | 334 kg, 100 % | 46 kg, 76 % | 364 kg, 100 % | -362 kg, 44 % |

## After: by the number of drones, with Pulse Guns

| Program | Wreck, 3 | Wreck, 4 | Freighter, 3 | Freighter, 4 | Freighter, 5 |
|---|---:|---:|---:|---:|---:|
| Basic Fighter | 322 kg | 112 kg | 272 kg | 1 kg | **-44 kg** |
| Stays | 315 kg | **354 kg** | 287 kg | 300 kg | -159 kg |
| Never leaves | 315 kg | 354 kg | 287 kg | 305 kg | -451 kg, 70 % of crews lost |
| Best preset, fights won | 100 % | 80 % | 100 % | 98 % | 31 % |

## Against the targets

| Target | Holds by |
|---|---|
| Basic Fighter wins some and not all | 68 % and 33 % |
| A preset beats it on every weapon's build | At both sites with both guns, by 29 kg at the least |
| The best preset differs by site | Take Turns leads by 109 kg at the wreck, Focus Fire by 73 kg at the freighter, with Pulse Guns |
| Focusing is right at one site and not at the other | Pairs that stay, with Rail Guns: one drone at a time leads by 58 kg at the wreck and trails by 27 kg at the freighter |
| A retreat is sometimes right | Right by 115 kg at the freighter's five, wrong by 242 kg at the wreck's four |
| The fewest are not free, the most not hopeless | A pair that stays breaks something in 11 % of fights with the wreck's three and 39 % with the freighter's; the best preset wins 80 % and 31 % against the most |
| A crew can be lost, rarely | Never leaving, 70 % at the freighter's five; a preset, none in 1,000 trips |
| The first fight is won with nothing written | 100 %, nobody lost |

## What it leaves

- **The wreck costs a careful crew nearly nothing.** Nobody is ever lost there, and Basic Fighter all but never breaks a part on its three drones. It is the first fight and was
  left so.
- **With Rail Guns one preset is best at both sites.** Take Turns leads at each, so the test of the best preset is of the Pulse Gun, which every fighter starts with. Its 73 % against
  the freighter's five is what is left to win there.
- **The best crew found is one no preset flies:** two Rail Guns on Take Turns that pick the drone their partner has *not*. They win 100 % at the wreck and 99 % at the freighter.
  A third swarm is what would answer it.
- **Focusing pays more often than spreading.** With Pulse Guns it leads everywhere, and spreading is right only for Rail Guns at the freighter.
- **The armour line is right by the bill, and the bill leaves something out.** A part that is replaced comes back as Scrap as heavy as what it was built
  from, and nine tenths of that is metal again, so mending costs the vessel about a tenth of what the bill says. Counted that way, over another 1,000 swarms, never leaving is still far the worst against the
  freighter's five (-332 kg against Basic Fighter's -4 kg), but a crew that leaves only once it cannot fire comes out ahead of both (118 kg). So *that* a crew should leave holds either
  way, and *when* it should depends on whether the Scrap is counted. The targets are written by the bill, and are met by the bill.
