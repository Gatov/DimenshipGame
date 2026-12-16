# The Changeover, Measured Again on the New Recipes

Date: 2026-12-16. Task 7 of `docs/superpowers/plans/2026-12-16-kilogram-economy.md`. The Changeover section
of `docs/Dimenship Balance.md` sets `switchOverTicks` to 60 on every facility, down from 120, and says the
October scheduling experiment "is measured again at 60 and 120 before 60 is final". This is that measurement.
No code or content changed; the 120 tree is a scratch copy of the shipped content.

## Goal

Answer one question: **does badly ordered work still cost something at 60?** October found 120 to be the
smallest changeover at which it did (`docs/reviews/2026-10-09-k1-changeover-rebalance.md`). The kilogram economy
changed every recipe and quantity, so that finding is not carried over; it is re-measured.

**These results do not compare with October's.** Content version is `0.3.0`, not `0.1.0`. Every recipe and quantity is
priced in kilograms, the chain now runs through plate blanks, hardened blanks and bulkheads, and a plan's room is
first come, first served (known issue 8). Read this document's 60 against its
120 only. October's tables (A ready 8 / 12, B's cost of queue order +267) describe a vessel that no longer exists.

## Method

The 60 tree is `dimenship/content` as shipped. The 120 tree is a copy of it in a scratch folder with exactly four
lines changed, `"switchOverTicks": 60,` to `"switchOverTicks": 120,`, one per facility archetype (the `notes`
text beside them still says 60, and was not touched). `diff -r` shows eight differing lines, four pairs.

The four scripts were run under `queue-order` (QO) and `improved` (Imp) against both trees, sixteen runs, and
`e1-c-held-out` the same way, four more, twenty in all, with the harness built once (`dotnet build tools/Dimenship.Replay`):

```
dotnet run --no-build --project tools/Dimenship.Replay -- <content root> \
    tools/Dimenship.Replay/scripts/<script>.json <queue-order|improved>
```

Scripts: `e1-a-sustained` (situation A, 9,000 ticks), `e1-a-manual` (A with the manual priorities and
assignments), `e1-b-urgent` (B, the urgent bulkheads under the expansion, 6,000 ticks) and `e1-b-alone` (B's
control, the bulkheads on a quiet vessel). `e1-c-held-out` was run once under each policy and each tree, for the
report below, and was not looked at to choose anything. Every run exited 0 with no stderr.

Times are ticks; one tick is one simulated second, and the demo plays at x5. Readiness is ticks from commit to a
plan's last completion, so a demand that is ready in 4 ticks was already in the hold when it was committed.

## Result

**Every demand in A and B finished at both values, under both policies.** No demand finished at one value and not
the other, so there is no completion finding to set beside the timing.

### Situation A

`e1-a-sustained`. Builds, then four expeditions, each committing frames, modules and bulkheads. Readiness in
ticks.

| Demand | Committed | QO 60 | QO 120 | Imp 60 | Imp 120 |
|---|---:|---:|---:|---:|---:|
| `build_reactor_b` | 0 | 246 | 306 | 246 | 306 |
| `build_factory_b` | 0 | 523 | 643 | 523 | 643 |
| `build_factory_c` | 0 | 743 | 863 | 743 | 863 |
| `expedition_1_frames` | 1200 | 129 | 189 | 129 | 189 |
| `expedition_1_modules` | 1500 | 39 | 39 | 45 | 39 |
| `expedition_1_bulkheads` | 1800 | 398 | 573 | 398 | 573 |
| `expedition_2_frames` | 2400 | 129 | 189 | 4 | 4 |
| `expedition_2_modules` | 2700 | 45 | 45 | 4 | 4 |
| `expedition_2_bulkheads` | 3000 | 336 | 451 | 4 | 4 |
| `expedition_3_frames` | 3600 | 129 | 189 | 4 | 4 |
| `expedition_3_modules` | 3900 | 45 | 45 | 4 | 4 |
| `expedition_3_bulkheads` | 4200 | 338 | 453 | 4 | 4 |
| `expedition_4_frames` | 4800 | 129 | 189 | 4 | 4 |
| `expedition_4_modules` | 5100 | 45 | 45 | 4 | 4 |
| `expedition_4_bulkheads` | 5400 | 336 | 451 | 4 | 4 |
| Changeovers, count / ticks | | 15 / 900 | 15 / 1,800 | 16 / 960 | 13 / 1,560 |

`e1-a-manual` differs from it by at most 5 ticks in any cell under `queue-order` and gives the same ready times
under `improved` to within 2 ticks; it is the same story and its table is not repeated here. Its changeovers are
16 / 960 and 16 / 1,920 under QO, and 17 / 1,020 and 14 / 1,680 under Imp, at 60 and 120.

- **Going from 120 to 60 helps A by about a quarter under QO.** Summed over the twelve expedition demands,
  readiness is 2,098 at 60 and 2,858 at 120 (a 27% drop); under Imp it is 608 and 837. The three builds are 60,
  120 and 120 ticks sooner. The whole of A is ready at 5,736 against 5,851 under QO, and at 5,404 under either value
  under Imp, which is bound by when the last expedition is committed.
- **Changeovers paid.** QO pays 15 in both trees, 900 ticks against 1,800. The number does not move because QO
  does not group; only the price does. Imp pays 16 changeovers at 60 and 13 at 120, and so *more* changeover count
  at the lower price, 960 ticks against 1,560.
- **Badly ordered work still costs something at 60 in A.** Under QO every expedition's bulkheads take 336 to 398
  ticks and its frames 129; under Imp, from the second expedition on, they take 4. Both are ready earlier than they
  are asked for, because the controller restocks ahead. The gap is 332 ticks on a bulkhead demand at 60 and 447 at
  120.

### Situation B

`e1-b-urgent` against `e1-b-alone`. The bulkheads are committed at tick 300.

| Demand | Committed | QO 60 | QO 120 | Imp 60 | Imp 120 |
|---|---:|---:|---:|---:|---:|
| `build_factory_c` | 0 | 285 | 345 | 285 | 2,423 |
| `upgrade_modules` | 0 | 1202 | 1406 | 2,195 | 3,460 |
| `upgrade_technical` | 0 | 633 | 693 | 1527 | 2219 |
| `expedition_bulkheads` | 300 | 1858 | 2182 | 978 | 1987 |
| Changeovers, count / ticks | | 8 / 480 | 7 / 840 | 13 / 760 | 32 / 3,094 |

`e1-b-alone`, the bulkheads with nothing else on the vessel:

| Demand | Committed | QO 60 | QO 120 | Imp 60 | Imp 120 |
|---|---:|---:|---:|---:|---:|
| `expedition_bulkheads` | 300 | 988 | 1108 | 988 | 1108 |
| Changeovers, count / ticks | | 3 / 180 | 3 / 360 | 6 / 360 | 6 / 720 |

- **Cost of queue order, the bulkheads under the expansion against alone.** At 60: 1,858 against 988, **+870**
  ticks. At 120: 2,182 against 1,108, **+1,074**. QO also pays the changeovers, 480 ticks of them at 60 and 840 at
  120, but those are a small part of what it loses.
- **The improved controller recovers it at 60 and does not at 120.** At 60 the bulkheads are ready in 978 ticks,
  10 ticks sooner than on the quiet vessel (988). At 120 they take 1,987, 879 ticks over their quiet-vessel time, and
  everything else suffers: `build_factory_c` is ready at 2,423 instead of 285, `upgrade_modules` at 3,460 instead of
  2,195, and the controller pays 32 changeovers and 3,094 ticks of switching against 13 and 760.
- **Under QO the expansion's own demands finish sooner at 60 as well** (`upgrade_modules` 1,202 against 1,406),
  so the lower price helps queue order across the board. The run does not isolate why.

### Situation C, held out, reported once

`e1-c-held-out`, not tuned on and not chased.

| Demand | Committed | QO 60 | QO 120 | Imp 60 | Imp 120 |
|---|---:|---:|---:|---:|---:|
| `repair_1` | 300 | 527 | 647 | 527 | 647 |
| `campaign_frames` | 600 | 507 | 747 | 507 | 747 |
| `repair_2` | 800 | 918 | 1398 | 678 | 1093 |
| `build_factory_b` | 900 | 469 | 769 | — | — |
| `repair_3` | 1300 | 503 | 1178 | — | — |
| `repair_4` | 1800 | 336 | 1104 | — | — |
| `repair_5` | 2300 | 336 | 868 | — | — |
| `repair_6` | 2800 | 336 | 880 | — | — |
| `repair_7` | 3300 | 336 | 678 | — | — |
| Changeovers, count / ticks | | 24 / 1,440 | 26 / 3,120 | 10 / 600 | 10 / 1,200 |

The five demands that never finish under the improved controller are `build_factory_b` and `repair_3` to
`repair_7`, identically at 60 and at 120. That is known issue 10 in `docs/reviews/2026-12-16-known-issues.md`
(a held plan's room keeps a large kit out), caused by the room rules and not by the changeover price, and it is
neither better nor worse at either value. Under QO everything finishes, last at 3,636 against 3,978.

## Does badly ordered work still cost something at 60?

**Yes.** Under plain queue order the urgent bulkheads in B are ready 870 ticks (88%) later than on a quiet vessel,
and the improved controller has them 10 ticks sooner than the quiet time. In A, queue order makes each expedition's
bulkheads wait 336 to 398 ticks where, from the second expedition on, the improved controller has them at 4.

Three cautions, so the answer is not read as more than it is:

- **It is not the changeover price that carries the cost at 60.** QO in B pays only 480 ticks of changeover, the
  improved controller 760, and the improved controller still finishes 880 ticks sooner. So the lost time is
  not changeover ticks. The likely place is the order the queue serves work in and room at a buffer taken first
  come, first served (known issue 8); these runs measure that the loss exists, not which mechanism makes it. The price makes it worse at 120 (+1,074 for QO), and 60 does not remove it.
- **`improved` pays for the bulkheads with the expansion, at 60 as well as at 120.** In B at 60 it is much slower
  than queue order on the expansion work: `upgrade_modules` 2,195 against 1,202 (+993), `upgrade_technical` 1,527
  against 633 (+894), and 13 changeovers against 8. It trades the expansion for the bulkheads. At 120 the trade
  is worse (see Situation B), but it is not a 120-only cost.
- **`improved` is a restock policy as well as a scheduler.** In A its readiness of 4 is a hold already stocked, not
  a shorter changeover. The experiment shows that ordering matters at 60, not that grouping alone is what pays.

## Recommendation

**Keep 60.** Nothing here argues for 120:

- Badly ordered work costs at 60, so a changeover is still a decision worth making (870 ticks in B under QO).
- 120 makes everything slower under QO, by about a quarter in A, 324 ticks in B's bulkheads, and 60 to 120 ticks
  on every build, which the Changeover section's demo timings already count against it.
- 120 hurts the reference controller worst: in B it turns a 978-tick bulkhead run into 1,987 and moves
  `build_factory_c` from 285 to 2,423. At 60 the improved controller's bulkhead gain still comes at the
  expansion's expense (see the cautions above), only a smaller one than at 120. Nothing measured here shows that 60
  makes the controller good, only that it hurts it less than 120 does.

The measurement does not move the kilogram recipes or the Changeover section's reasons for 60 (a new kind of bot
makes a factory change over, an evidence bot makes the reactor change over twice).

**60 ships unless the owner chooses otherwise.**

## Reproducing it

A 120 tree is `dimenship/content` with every `"switchOverTicks": 60,` in `catalog/facilities.json` set to 120.
The runs are deterministic; final-state hash prefixes, in the order QO 60, QO 120, Imp 60, Imp 120:

| Script | Hashes |
|---|---|
| `e1-a-sustained` | `bac70967`, `bf0cf343`, `03b759e9`, `0526d9ad` |
| `e1-a-manual` | `3fe181ea`, `baeb5750`, `e7de5265`, `dd9878f4` |
| `e1-b-urgent` | `73887327`, `20a85093`, `62449bc1`, `11f1082b` |
| `e1-b-alone` | `8353d785`, `4834562a`, `8d1d4d7c`, `233da173` |
| `e1-c-held-out` | `4fc2ec29`, `ca5241a9`, `31bac723`, `6d9d03c4` |
