# The Fights, Tuned: What Was Measured

Date: 2026-12-30
For: issue #145, `docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decisions 1 and 3
Content: 0.10.0 before, 0.11.0 after. The reasons are in `docs/design/balance.md`, *Fights*; `FightNumbersTests` holds the targets.

## How it was measured

Every crew is Haulers on the basic set, two unless it says one, with a Pulse Gun or a Rail Gun, all on one program, flown by the kernel's own `FieldRun.Of`. A
crew's score is the metal its bill leaves it: what landed at 0.9 kg of metal a kilogram of Scrap, less what REPAIR takes, less 390 kg for each lost bot, which is
what building one takes. The bill itself puts no price on a lost bot.

A few thousand sets of numbers were searched by a throwaway program at 40 to 70 swarms a site each. **The tables are of 10,000 swarms a site that neither the search nor
the tests have met.** The first 1,000 seeds, which the tests use, are unlucky against the freighter's five, by up to 90 kg a crew.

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
| Basic Fighter | 224 kg, 69 % | 75 kg, 32 % | 346 kg, 94 % | -24 kg, 8 % |
| Take Turns | **342 kg, 93 %** | 222 kg, 63 % | **378 kg, 100 %** | **79 kg, 34 %** |
| Focus Fire | 216 kg, 68 % | **311 kg, 80 %** | 109 kg, 37 % | 29 kg, 16 % |
| Stays | 335 kg, 100 % | 159 kg, 76 % | 362 kg, 100 % | -112 kg, 41 % |
| Never leaves | 335 kg, 100 % | 72 kg, 78 % | 362 kg, 100 % | -362 kg, 44 % |

## After: by the number of drones, with Pulse Guns

| Program | Wreck, 3 | Wreck, 4 | Freighter, 3 | Freighter, 4 | Freighter, 5 |
|---|---:|---:|---:|---:|---:|
| Basic Fighter | 323 kg | 125 kg | 272 kg | -3 kg | **-46 kg** |
| Stays | 315 kg | **355 kg** | 288 kg | 300 kg | -115 kg |
| Never leaves | 315 kg | 354 kg | 288 kg | 302 kg | -379 kg, 64 % of crews lost |
| Best preset, fights won | 100 % | 87 % | 100 % | 97 % | 42 % |

## One bot alone

| | Wreck | Freighter |
|---|---:|---:|
| Any preset, Pulse Gun | none won | none won |
| Take Turns, Rail Gun | 198 kg, 60 % | -26 kg, none won |
| The same, breaking away at 80 m, as it did until this pass | 378 kg, 100 % | 420 kg, 98 % |

A bot alone on the old line was ahead of two, 420 kg against 367 kg at the freighter, and never took a scratch: its gun reaches 110 m and the drones' 70 and 75 m, so it left before
they were in reach and shot on the way. It did so before the other numbers moved too. The line is 70 m now. Letting the freighter's drones reach 80 m closes it there as well, but not at
the wreck.

## Against the targets

| Target | Holds by |
|---|---|
| Basic Fighter wins some and not all | 69 % and 32 % |
| A preset beats it on every weapon's build | At both sites with both guns, by 32 kg at the least |
| The best preset differs by site | Pulse Guns only: Take Turns leads by 118 kg at the wreck, Focus Fire by 89 kg at the freighter |
| Focusing is right at one site and not at the other | Pairs that stay, with Rail Guns: one drone at a time leads by 55 kg at the wreck and trails by 22 kg at the freighter, where both lose metal |
| A retreat is sometimes right | Right by 69 kg at the freighter's five, wrong by 230 kg at the wreck's four |
| The fewest are not free, the most not hopeless | A pair that stays breaks something in 9 % of fights with the wreck's three and 38 % with the freighter's. A preset breaks next to nothing on either. The best preset wins 87 % and 42 % against the most |
| A crew can be lost, rarely | Never leaving, 64 % at the freighter's five; a pair on a preset with Pulse Guns, none in 10,000 trips |
| The first fight is won with nothing written | 100 %, nobody lost |

## What it leaves

- **One written program is near the best at both sites.** Basic Fighter with `tactics = circle` and without its armour line wins every fight with Pulse Guns: 345 kg at the wreck, where the best
  found makes 375 kg, and 408 kg at the freighter, the most of any found. Circle is what the first fight teaches. Neither change is enough alone. Turning the
  freighter's guns faster would answer it, and leaves its five drones to no preset at all: at twice the speed even that program wins one fight in four against them, and the presets none.
- **So a retreat is right only for a crew that has not found that program**, and only by a gamble, since nobody aboard counts the drones. Over every size of swarm Basic Fighter's armour line costs
  111 kg a trip at the wreck and 84 kg at the freighter. Take Turns' own line, at 20 %, is behind by 33 kg at the wreck and ahead by 17 kg at the freighter.
- **A player can still write the lone bot.** It is one number in a copy of Take Turns.
- **With Rail Guns one preset is best at both sites**, Take Turns, and it wins one fight in three at the freighter. A pair that spreads, breaks away at 80 m and has no armour line wins
  every fight at either, with 430 kg at the freighter.
- **A pair flies as well as its worse bot.** With one plate broken before the launch, each preset wins next to nothing at either site: that bot turns for home at once, and the other is alone.
- **Trips that land nothing are common before anything is written:** with Pulse Guns, Basic Fighter wins one freighter fight in three, and a campaign has no other preset until it has won one.
- **The wreck costs a careful crew nearly nothing.** Nobody is lost there with two bots, and a preset all but never breaks a part on its three drones. It is the first fight and was left so.
- **Focusing pays more often than spreading.** With Pulse Guns it leads everywhere, and spreading is right only for Rail Guns at the freighter.
- **The bill leaves something out.** A part that is replaced comes back as Scrap as heavy as what it was built from, and nine tenths of that is metal again, so mending costs the vessel about a
  tenth of what the bill says. Counted that way, never leaving is still far the worst against the freighter's five (-337 kg against Basic Fighter's -4 kg), and a crew that leaves only once
  it cannot fire comes out ahead of both (122 kg). The targets are written by the bill, and are met by the bill.
