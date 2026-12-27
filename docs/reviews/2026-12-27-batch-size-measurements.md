# What moved when a run could be short

**Date:** 2026-12-27. Task 9 of `docs/superpowers/plans/2026-12-27-batch-size-from-energy.md`.
**Spec:** `docs/superpowers/specs/2026-12-27-batch-size-from-energy-design.md`

Every replay script under every policy, played on `master` (`779a427`, content `0.3.0`) and on this branch (content `0.5.0`), each with its own content.
Nothing was retuned, so this is what the tuning round starts from. Ticks are game seconds. Nothing here was seen in the running game.

## The short of it

- **Every demand is met and every facility gets built, on both.** Fifteen of the twenty replays of the finished vessel finish every demand at the same
  tick as before, and the unfinished vessel is whole at most 50 ticks later, in 10,900 to 39,500.
- **What moved, moved because factories no longer leave spare parts behind.** An order for 8 Components made 16, and the next order used the other 8 without
  asking a factory. Now it makes 8, and the next order's parts are pressed when it is placed. Where that needs a changeover, the order is about 70 ticks later.
- **Metal from Void Dust takes twice as long,** as decided. The first miner made from nothing takes the time it took, because gathering the dust is what takes long.
- **One piece at a time costs what it should.** 24 Components take 268 ticks at size 1 and 27 at `1 full run`.

## The finished vessel

*Readiness* is the ticks from placing an order to its completion, the mean over the script's demands. *Work* and *changeovers* are the factories' together, and
*reactors* the ticks the reactors work.

| Script, policy | Readiness | Work | Changeovers | Reactors | Commands |
| :--- | ---: | ---: | ---: | ---: | ---: |
| e1-a-sustained, queue order | 238 → 247 | 640 → 656 | 32 → 34 | 160 → 192 | 15 |
| e1-a-sustained, replenishment | 124 → 133 | 776 → 800 | 30 → 33 | 192 → 208 | 48 → 35 |
| e1-b-alone, both | same | same | same | same | same |
| e1-b-urgent, queue order | 562 | same | same | same | 4 |
| e1-b-urgent, replenishment | 676 | 3,000 | 12 | 3,504 → 3,832 | 22 |
| e1-c-held-out, queue order | 366 → 400 | 400 → 416 | 17 → 20 | 64 | 9 |
| e1-c-held-out, replenishment | 942 | 1,544 | 50 | 336 → 352 | 23 |
| situation-a, queue order | 250 → 252 | 592 → 624 | 22 | 168 → 192 | 12 |
| situation-a, replenishment | 160 → 164 | 792 → 840 | 22 | 224 → 232 | 45 → 36 |
| situation-b-contested, replenishment | 720 | 3,768 | 24 | 1,664 → 1,672 | 20 |
| situation-b, -alone, -hold, -contested (queue order), smoke | same | same | same | same | same |

One number is one that did not move. The demands that finish at another tick are these, and no others:

| Script, policy | Demand | Readiness |
| :--- | :--- | ---: |
| e1-a-sustained, queue order | the second and fourth trips' bulkheads | 103 → 175 |
| e1-a-sustained, replenishment | the fourth trip's modules | 18 → 163 |
| e1-c-held-out, queue order | repairs 1, 2, 4 and 6 | 119 → 118, 644 → 716, 83 → 133, 62 → 175 |
| | Factory Beta's construction | 761 → 833 |
| situation-a, queue order | the second and fourth trips' modules | 164 → 184 |
| | the third trip's frames | 205 → 197 |
| situation-a, replenishment | the component reserve, the third trip's frames | 156 → 155, 30 → 87 |

- **Two Bulkheads take 8 Components, and `master` pressed 16.** So every second order found its Components in storage and took 62 to 103 ticks. Every one takes
  about 175 now, which is what the others always took: a changeover of 60 and the pressing.
- **The fourth trip's modules (18 → 163)** came out of storage on `master`, and are made after the order is placed here.
- **The replenishment controller gives fewer commands.** In e1-a-sustained the thirteen it no longer gives are orders for 4 Modules that storage filled in the
  tick they were placed.
- **The extra work is short runs.** A run of 4 takes as long as a run of 16. It is 16 to 48 ticks in a replay of 9,000.

**Spare Basic Metals at the end** differ by 40 kg at most, where storage ends with up to 39,200 kg: more by 40 kg in five replays and by 15 in one, less by 40 in one and by
10 in one, and the same in twelve. 40 kg is the metal of 8 Components, which is what an order for 8 no longer makes for nobody.

## The unfinished vessel

The tick each vessel's last facility is built, by the slot built first. The first facility of each is 6 to 17 ticks sooner.

| First choice | Attentive | Relaxed |
| :--- | ---: | ---: |
| Pad 2 (`dock_b`) | 11,173 → 11,185 | 39,510 → 39,559 |
| Factory Beta | 11,522 → 11,534 | 39,430 → 39,480 |
| Factory Gamma | 11,527 → 11,539 | 39,430 → 39,480 |
| Reactor Beta | 10,881 → 10,925 | 39,430 → 39,480 |

The largest move in between is Factory Gamma in the attentive play that starts with Reactor Beta, 7,858 → 7,980. The policy orders 24 Components for six Bulkheads now
and not 32.

## Void Dust

Basic Metals ordered from the main reactor with nothing but Void Dust in storage, in ticks from the order to the last kilogram in storage:

| Ordered | `master` | Here |
| ---: | ---: | ---: |
| 50 kg | 113 | 143 |
| 300 kg | 310 | 553 |
| 1,500 kg | 1,300 | 2,521 |

A run was 20 kg in 16 ticks and is 5 kg in 8. The energy of a kilogram is the same, and the draw is half.

**The first miner from nothing** (a pad, an empty hold and an empty collector) is in the hangar 4,633 ticks after its order on `master` and 4,620 here, 77 game minutes.
The collector gathers 20 kg of dust a minute, and that is what the player waits for.

So the slower reactor shows only when a player has dust in storage and no rock, which is the case to look at first when tuning. Pad 1
gets built from dust alone at tick 91,111, where it was 91,124.

## One, four or a full run

Six Bulkheads queued in Factory Beta, which take 24 Components, and Factory Alpha on a program that makes `min(need, size)` of them whenever they are needed. Metal is in
storage. *Components in storage* is the tick the last of the 24 lands there, with Beta loading nothing. *Bulkheads done* is the whole order.

| Size | Components in storage | Bulkheads done | Loads | Runs |
| :--- | ---: | ---: | ---: | ---: |
| `1` | 268 | 297 | 24 | 24 |
| `2` | 136 | 227 | 12 | 12 |
| `4` | 70 | 216 | 6 | 6 |
| `8` | 37 | 216 | 3 | 3 |
| `1 full run` | 27 | 217 | 2 | 2 |
| `2 full runs` | 24 | 217 | 1 | 2 |

- **A small size costs only until the next facility is the slow one.** A Bulkhead takes 4 Components, so from size 4 up Beta sets the pace, and the size of Alpha's job
  no longer matters to the order.
- **It costs Alpha's time all the same.** At size 1 Alpha is busy for 268 ticks with what takes 24.

## The demo

One beat moved: `tune_miners` begins at tick 1,640, where it began at 1,635. Mara's reply is still at 2,081. The first two-bot trip is home at 1,640 (1,635) and the second at
1,804 (1,799), 277 ticks before the reply.

## Random play

The random player now orders amounts that are not whole runs, and one of its programs makes 1 Component or up to 3 Modules at a time. Two things a run could do
wrong without losing any material are checked every tick: a run larger than its machine's energy allows, and a short run with more of its load behind it.

- **Time.** Seeds 1 to 5 on both vessels take 278 seconds of a processor where they took 209, one third more. They also play a fifth more game time, since the orders are other orders.
- **Seeds 1 to 40 pass on both vessels.** Two of the first twenty failed at first, on a fault of the check and not of the game: it reckoned the Scrap of a
  cancelled run by one piece and not by the pieces in the run. The five seeds the Medium tests play never met it.
- The 2,000 seeds of the `Slow` tests have not been played.
