# A Fight's Replay and Its Bill: Implementation Plan

Status: Built, 2026-12-30, with what *As built* says at the end.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a fight's replay says what each shot lost to range and to turning and whom each flier fights, its report ends with
what landed and what the repair takes, and a fighter's program shows how its fights came out.

**Architecture:** the kernel keeps a shot's two shares beside its damage, where it already works them out. Everything else is a
reading in `Dimenship.ShellModel` of runs, builds and program copies the mission records hold already. The bill asks
`JobRecipe`, which REPAIR's own order is costed by. Godot scripts only draw.

**Tech Stack:** C# on .NET 8, NUnit 4.5.1, Godot 4.7.1.

**Spec:** `docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decisions 4 and 5. It is a draft: its seven
questions for the owner are open, and none of them is about these two decisions. Issue #146.

## Why

A shot keeps its damage and not why it was small, so a lost fight cannot be explained. What a fight cost is not said anywhere,
and parts are the only thing a fight costs.

## Global Constraints

- No `float`, `double` or `decimal` in `Dimenship.Core` or `Dimenship.ShellModel`, and no Godot in either.
- **The save does not move.** Version 21 stays: a run is never saved, and the bill is read off the log.
- **No fight comes out otherwise.** Every shot does the damage it did. `tools/Dimenship.Replay/TripReport.cs` is not touched.
- **A drone's reasons stay withheld.** Its lane says whom it aims at and what its shots did, and nothing of why.
- **The publisher's demo does not change.** A mining trip's report gets no line, and a mining program's screen no row.
- Words are decided in `Dimenship.ShellModel`, where they have a test. A Godot script draws.
- **No `Slow` or `Medium` tests and no `tools/replay-diff.sh`**: the owner parked them until mid-January. The check after every task
  is `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow&TestCategory!=Medium"`, called *the quick tests* below.
  Never report the others as passed. *Owed at the end* lists them.
- Godot runs one at a time.
- Comments in the house style: the rule and the failure it prevents. A nested `CLAUDE.md` changes in the task that changes its code.

## The ticket's three questions, settled (my call)

1. **A program's record reaches back over the whole campaign.** The log never drops a trip, and each trip keeps its programs' rules as
   flown, its builds and its seed. So nothing is saved.
   - A trip counts for a program when its copy has the same id **and** the same rules. By the id alone, a record would credit an edited
     program with its earlier rules' fights.
   - A run is worked out again under today's catalog. A trip that no longer flies as it did, by the test `REPLAYED UNDER NEWER RULES`
     uses, is left out.
   - Trips left out for either reason are counted in a line of their own, so an edit does not look like a lost record.
2. **A shot's shares are said in the sentence under the lanes, and not on the picture.** The sentence is always there, has tests,
   and shows whole in its tooltip where the view cuts it. The picture already draws a shot that did nothing thin, and numbers
   beside fliers that move would not be read.
   - *Picking a shot is picking a lane and a moment.* The sentence says the flier's **last shot at the target it has now**. Marks
     for shots were rejected: a pulse gun fires every two ticks, and its pips would bury those of the breaks and falls.
   - They stand after what the flier is doing and before the cause, so a narrow view cuts the cause, which holds for the whole span.
3. **A drone's aim is on its lane, and nothing is added to the stage**, where its gun is already drawn turned to its target. The
   sentence names the target already. The lane does not: a drone that turns to another bot has one unbroken `FIGHTING`
   span today. A span will end where the target changes, and its tooltip will name the target, for bots and drones alike.

## Decided here, which the spec left open

- **The bill charges what this trip broke.** REPAIR plans everything broken on the bot now. The two are one for a bot that left whole;
  a bot that left with a broken plate has that plate on the bill of the trip that broke it, and on no other.
- **A lost crew's bill says how many bots are gone**, in place of a repair. It prices no new bots: what replaces them is the player's choice.
- **The bill does not mention the Scrap a refit gives back.** The spec asks what the repair takes.
- **A fight is won when every drone is down and the crew is not lost**, whatever was gathered after.
- **In a crew of two each program is credited with its own bot's share**: what that bot landed, and what broke on it. This is
  `BotRecord`'s rule. The fight and its win count once for each program, also when both bots flew the same one.
- **Only a trip that met a swarm has a bill or counts in a record.** A mining trip breaks nothing.

## Review Focus

1. **A bot leaves with something broken already, and more breaks.** The bill charges the new break alone. (Task 4)
2. **Two shots land on one flier in the tick it falls.** The second did nothing to it, so the words say what a shot was *for* and never
   that it hit. (Task 3)
3. **A flier turns to another target, or has not fired yet.** No shot at the earlier target is shown as if it were at this one. (Task 3)
4. **The program is edited, or the numbers are retuned, after ten fights.** The record starts again and says how many it left out. (Task 5)
5. **Two bots of one crew fly different programs, or the same one.** Nothing is credited twice. (Task 5)

## File structure

| File | Change |
| :--- | :--- |
| `src/Dimenship.Core/Trips/Gunnery.cs`, `BotOutcome.cs`, `FieldTrip.Fight.cs` | A shot's two shares, worked out once and kept |
| `src/Dimenship.ShellModel/Missions/ReplayLanes.cs`, `ReplayWords.cs` | A span's target; lines after the report's notes |
| `src/Dimenship.ShellModel/Missions/ReplayReasons.cs`, `ReasonWords.cs` | The last shot in the sentence |
| `src/Dimenship.ShellModel/Missions/FightBill.cs` | **New.** What a fight landed, what its repair takes, who is gone, and the words |
| `src/Dimenship.ShellModel/Missions/MissionMonitorModel.cs`, `MissionReplay.cs` | The bill on the report; the newer-rules test shared |
| `src/Dimenship.ShellModel/Programs/ProgramRecord.cs` | **New.** How a program's fights came out |
| `src/Dimenship.ShellModel/Programs/ProgramScreen.cs`, `ProgramEditor.cs` | The record of the program shown; the comparison of rules made public |
| `dimenship/scripts/ui/missions/ReplayLanesView.cs`, `MissionMonitorPanel.cs` | A seam between two spans of one tone; the catalog handed over |
| `dimenship/scripts/ui/focus/programs/FacilityEditor.cs`, `ProgramsFocus.cs` | The record's row |

---

### Task 1: A shot keeps what range and turning left of it

**Files:**
- Modify: `src/Dimenship.Core/Trips/Gunnery.cs`, `BotOutcome.cs`, `FieldTrip.Fight.cs:44`, `src/Dimenship.Core/CLAUDE.md` (the bullet on shots, near line 447)
- Test: `tests/Dimenship.Core.Tests/Trips/WeaponTests.cs`, `FightTests.cs`

**Interfaces:**
- Produces, in `Dimenship.Core.Trips`:
  - `public readonly record struct ShotShares(long Range, long Following)`: permille **left** by each, 1000 for nothing lost. Out of reach is `(0, 1000)`.
  - `public static ShotShares Shares(this WeaponPart weapon, Flier shooter, Flier target)`
  - `public static long Hit(this WeaponPart weapon, ShotShares shares)`; the existing `Hit(weapon, shooter, target)` stays and is the two together.
  - `public readonly record struct Shot(long At, bool ByDrone, int Shooter, int Target, long Damage, ShotShares Shares)`

- [ ] **Step 1: Write the failing tests**

In `WeaponTests`, beside the tests whose places they use:

```csharp
[Test]
public void AShotsShares_SayWhatRangeLeft_AndWhatFollowingDid()
{
    Assert.That(Gun.Shares(Here, At(40_000, 0)), Is.EqualTo(new ShotShares(1000, 1000)));
    Assert.That(Gun.Shares(Here, At(50_000, 0)), Is.EqualTo(new ShotShares(750, 1000)));
    Assert.That(Gun.Shares(Here, At(40_000, 0, 0, 8_000)), Is.EqualTo(new ShotShares(1000, 500)));
    Assert.That(Gun.Shares(Here, At(60_000, 0, 0, 12_000)), Is.EqualTo(new ShotShares(500, 500)));
    Assert.That(Gun.Shares(Here, At(80_001, 0, 0, 12_000)), Is.EqualTo(new ShotShares(0, 1000)), "out of reach, nothing is followed");
}
```

In `FightTests.EveryShot_IsWhatTheWeaponSays_FromTheStartOfItsTick`, after the assertion on `Damage`:

```csharp
Assert.That(shot.Shares, Is.EqualTo(gun.Shares(Path(run, shot.ByDrone, shot.Shooter)[(int)shot.At], Path(run, !shot.ByDrone, shot.Target)[(int)shot.At])));
Assert.That(shot.Damage, Is.EqualTo(gun.Hit(shot.Shares)));
```

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Dimenship.Core.Tests --filter "FullyQualifiedName~WeaponTests|FullyQualifiedName~FightTests"`
Expected: a compile error, `ShotShares` not found.

- [ ] **Step 3: Implement the four signatures.** The two private share functions keep their sums, and `Shares` returns early out of reach as
  `Hit` does today, so no larger product is worked out. `Fire` asks `Shares` once and `Hit(shares)` once. `Shot`'s comment says that
  the shares are kept because the replay cannot work them out again without being a second account of the gun.

- [ ] **Step 4: Run the quick tests.** Expected: all pass, and no expected damage in any test was edited.

- [ ] **Step 5: Commit**

```bash
git add src/Dimenship.Core tests/Dimenship.Core.Tests
git commit -m "feat: a shot keeps what range and turning left of it"
```

### Task 2: A lane's fight says who with

**Files:**
- Modify: `src/Dimenship.ShellModel/Missions/ReplayLanes.cs`, `ReplayWords.cs`, `ReplayReasons.cs` (`Doing`), `src/Dimenship.ShellModel/CLAUDE.md`,
  `dimenship/scripts/ui/missions/ReplayLanesView.cs` (`_Draw`)
- Test: `tests/Dimenship.ShellModel.Tests/ReplayLanesTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record LaneSpan(LaneKind Kind, long Start, long End, string? Whom = null)`: `Whom` is the target's name on a `Fighting` span,
    `DRONE 2` on a bot's lane and the bot's name on a drone's, and null on every other.
  - `ReplayWords.Span(LaneKind kind, long ticks, string? whom = null)`: `FIGHTING HF-K2 12 S`, and as today with no name.

- [ ] **Step 1: Write the failing tests** in `ReplayLanesTests`

```csharp
/// <summary>A drone that turned to the other bot read as one long fight, and the lane never said that it had turned.</summary>
[Test]
public void AFightsSpans_EndWhereTheTargetChanges_AndNameIt()
{
    var turned = 0;
    foreach (var (run, _, _) in Fights.Trips)
    {
        var lanes = Fights.Lanes(run);
        var legs = run.Bots.Concat(run.Drones).ToList();
        for (var i = 0; i < legs.Count; i++)
        {
            string Name(BotLeg leg) => i < run.Bots.Count ? $"DRONE {leg.Rock}" : $"HF-{run.Bays[leg.Rock - 1]}";
            foreach (var leg in legs[i].Where(l => l.Kind == LegKind.Engage && l.End > l.Start))
            {
                var span = lanes.SpanAt(i, lanes.WorkStart + leg.Start)!;
                Assert.That((span.Kind, span.Whom), Is.EqualTo((LaneKind.Fighting, Name(leg))));
                Assert.That(lanes.Tip(i, lanes.WorkStart + leg.Start), Is.EqualTo($"FIGHTING {Name(leg)} {span.End - span.Start} S"));
            }

            var spans = lanes.All[i].Spans;
            Assert.That(spans.Where(s => s.Kind != LaneKind.Fighting).Select(s => s.Whom), Is.All.Null);
            turned += spans.Zip(spans.Skip(1)).Count(p => p.First.Kind == LaneKind.Fighting && p.Second.Kind == LaneKind.Fighting);
            Assert.That(spans.Zip(spans.Skip(1)), Has.None.Matches<(LaneSpan First, LaneSpan Second)>(
                p => p.First.Kind == LaneKind.Fighting && p.First.Whom == p.Second.Whom), "one target is one span");
        }
    }

    Assert.That(turned, Is.Positive, "fixture: nobody turned to another target");
}
```

- [ ] **Step 2: Run it and see it fail.** `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~ReplayLanesTests"`. Expected: `Whom` does not exist.

- [ ] **Step 3: Implement.** `SpansOf` takes a `Func<int, string>` that names an engaged leg's target by its number, and `Add` merges only
  pieces that agree on it too. `ReplayReasons.Doing` words `LaneKind.Fighting` from the span's `Whom`, so a lane and its sentence cannot
  name two targets.

- [ ] **Step 4: Draw the seam** in `ReplayLanesView._Draw`: a span whose predecessor has the same `LaneTone` starts one unit later when it is at
  least three units wide. Without it two fights that touch are one bar.

- [ ] **Step 5: Run the quick tests, and `dotnet build dimenship/Dimenship.csproj`.** Expected: all pass, and the build has no error.

- [ ] **Step 6: Commit**

```bash
git add src/Dimenship.ShellModel dimenship/scripts tests/Dimenship.ShellModel.Tests
git commit -m "feat: a fight's lane says who with, and breaks where the target changes"
```

### Task 3: The sentence says what the last shot lost

**Files:**
- Modify: `src/Dimenship.ShellModel/Missions/ReplayReasons.cs` (`Sentence`), `ReasonWords.cs`, `src/Dimenship.ShellModel/CLAUDE.md`,
  `docs/design/mission-monitor.md` (the bullet *In a fight a number is called what it is*)
- Test: `tests/Dimenship.ShellModel.Tests/ReplayReasonsTests.cs`, `AftermathTests.cs`

**Interfaces:**
- Consumes: `Shot.Shares` (Task 1), `LaneSpan` that ends at a change of target (Task 2).
- Produces: `public static string LastShot(Shot shot)` in `ReasonWords`. A fighting flier's sentence is `{NAME} · {DOING} · {LAST SHOT} · {CAUSE}`, a
  drone's the same without the cause, and either is as today where there is no shot to tell of.

The words, exact. A share is written as what it **took**, in percent, with a tenth only where there is one:

| Shares left | Words |
| :--- | :--- |
| 1000, 1000 | `LAST SHOT FOR 80: NOTHING LOST` |
| 600, 1000 | `LAST SHOT FOR 48: RANGE TOOK 40 %` |
| 1000, 255 | `LAST SHOT FOR 20: TURNING TOOK 74.5 %` |
| 500, 500 | `LAST SHOT FOR 20: RANGE TOOK 50 %, TURNING 50 % OF THE REST` |
| 0, any | `LAST SHOT FOR 0: RANGE TOOK 100 %` |

- [ ] **Step 1: Write the failing tests**

In `ReplayReasonsTests`:

```csharp
[TestCase(80, 1000, 1000, "LAST SHOT FOR 80: NOTHING LOST")]
[TestCase(48, 600, 1000, "LAST SHOT FOR 48: RANGE TOOK 40 %")]
[TestCase(20, 1000, 255, "LAST SHOT FOR 20: TURNING TOOK 74.5 %")]
[TestCase(20, 500, 500, "LAST SHOT FOR 20: RANGE TOOK 50 %, TURNING 50 % OF THE REST")]
[TestCase(0, 0, 400, "LAST SHOT FOR 0: RANGE TOOK 100 %")]
public void AShot_SaysWhatEachShareTook(long damage, long range, long following, string words) =>
    Assert.That(ReasonWords.LastShot(new Shot(3, true, 1, 1, damage, new ShotShares(range, following))), Is.EqualTo(words));

/// <summary>At every tick of every fight: the last shot at the target the flier has now, and none where it has not fired at it.</summary>
[Test]
public void AFightersSentence_SaysItsLastShotAtItsTarget_AndNoOlderOne()
{
    var (told, silent) = (0, 0);
    foreach (var (run, crew, seed) in Fights.Trips)
    {
        var (lanes, reasons) = (Fights.Lanes(run), Fights.Reasons(run, crew, seed));
        for (var lane = 0; lane < lanes.All.Count; lane++)
        {
            var (drone, number) = lane < run.Bots.Count ? (false, lane + 1) : (true, lane - run.Bots.Count + 1);
            for (var tick = lanes.WorkStart; tick < lanes.WorkEnd; tick++)
            {
                var span = lanes.SpanAt(lane, tick)!;
                var shots = run.Shots.Where(s => s.ByDrone == drone && s.Shooter == number
                    && lanes.WorkStart + s.At >= span.Start && lanes.WorkStart + s.At <= tick).ToList();
                var said = reasons.Sentence(lane, tick);
                if (span.Kind == LaneKind.Fighting && shots.Count > 0)
                {
                    Assert.That(said, Does.StartWith($"{lanes.All[lane].Name} · FIGHTING {span.Whom} · {ReasonWords.LastShot(shots[^1])}"));
                    told++;
                }
                else
                {
                    Assert.That(said, Does.Not.Contain("SHOT"));
                    silent += span.Kind == LaneKind.Fighting ? 1 : 0;
                }
            }
        }
    }

    Assert.That((told > 0, silent > 0), Is.EqualTo((true, true)), "fixture: nobody fired, or everybody always had");
}
```

Change `ADrone_SaysWhatItDoes_AndNeverWhy`: an engaged drone's sentence equals `DRONE n · FIGHTING HF-m`, or that and one ` · LAST SHOT FOR …`
with no further ` · `. Its last assertion, that a drone lists no rows, stays.

In `AftermathTests`, for the ticket's first *Done when*, from the replay a player opens:

```csharp
[Test]
public void TheReplayOfALostFight_SaysWhetherRangeOrTurningTookAWeakShot()
{
    var (engine, trip, _) = Lost();
    var model = new MissionMonitorModel(new[] { DockA });
    model.Open(trip, Catalog, engine.Snapshot);
    var gun = trip.Run!.Swarm!.Drone.Weapon.Damage;
    var weak = trip.Run.Shots.Where(s => s.ByDrone && s.Damage * 2 < gun).ToList();
    Assert.That(weak, Is.Not.Empty, "fixture: every shot did much");
    foreach (var shot in weak)
    {
        model.PickLane(trip.Run.Bots.Count + shot.Shooter - 1);
        var said = model.Said(null, model.Lanes!.WorkStart + shot.At, lanesShown: true, verbose: false).Sentence;
        Assert.That(said, Does.Contain("RANGE TOOK").Or.Contain("TURNING TOOK"));
    }
}
```

- [ ] **Step 2: Run them and see them fail.** `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~ReplayReasonsTests|FullyQualifiedName~AftermathTests"`. Expected: `LastShot` does not exist.

- [ ] **Step 3: Implement.** The shot is the last of the traced run's `Shots` by this flier from the span's start to the tick. The comment on `LastShot`
  says why it is *for* 20 and never *did* 20: another shot of the tick may have felled the target first.

- [ ] **Step 4: Update `mission-monitor.md`**: a fight's sentence says the last shot and what range and turning took of it, for a drone too; a span ends
  where the target changes and names it. A drone still says nothing of why.

- [ ] **Step 5: Run the quick tests.** Expected: all pass.

- [ ] **Step 6: Commit**

```bash
git add src/Dimenship.ShellModel tests/Dimenship.ShellModel.Tests docs/design/mission-monitor.md
git commit -m "feat: a fight's replay says what range and turning took from the last shot"
```

### Task 4: A fight's report ends with its bill

**Files:**
- Create: `src/Dimenship.ShellModel/Missions/FightBill.cs`, `tests/Dimenship.ShellModel.Tests/FightBillTests.cs`
- Modify: `src/Dimenship.ShellModel/Missions/MissionMonitorModel.cs` (`ReportOf`, `LanesOf`, `Open`), `ReplayLanes.cs` (`Of`), `src/Dimenship.ShellModel/CLAUDE.md`,
  `dimenship/scripts/ui/missions/MissionMonitorPanel.cs:239`, `docs/design/mission-monitor.md`
- Test: the callers of `ReportOf` and `LanesOf` in `tests/Dimenship.ShellModel.Tests` take the catalog as a last argument

**Interfaces:**
- Produces:

```csharp
public sealed record FightBill(IReadOnlyList<ItemAmount> Landed, IReadOnlyList<ItemAmount> Repair, int BotsLost)
{
    /// Null unless the trip is home and its run met a swarm. `flownBy`, by a bot's place in the crew, keeps the shares of those bots alone.
    public static FightBill? Of(MissionState mission, ContentCatalog catalog, Func<int, bool>? flownBy = null);
    public FightBill And(FightBill other);                       // each item once, in the order first met
    public IReadOnlyList<string> Lines(ContentCatalog catalog);
}
```

  - `MissionMonitorModel.ReportOf(MissionState mission, WorldSnapshot snapshot, ContentCatalog catalog)` and
    `LanesOf(MissionState mission, StratumDefinition site, WorldSnapshot snapshot, ContentCatalog catalog)`
  - `ReplayLanes.Of(mission, site, names, leading = null, IReadOnlyList<string>? trailing = null)`: trailing lines are about no moment.

The words, exact, with each item's label in capitals:

| Case | Lines |
| :--- | :--- |
| Something landed and something broke | `LANDED 450 KG OF SCRAP`, `REPAIRING WHAT BROKE TAKES 90 KG OF BASIC METALS` |
| Nothing landed, nothing broke | `LANDED NOTHING`, `NOTHING TO REPAIR` |
| The crew is lost | `LANDED NOTHING`, `LOST 2 BOTS` (`LOST 1 BOT`) |
| Several items | joined as `A, B AND C`; a counted item reads `×2 COMPONENT`, its label as it is |
| A sum with losses and repairs (Task 5) | landed, then lost, then repairing |

- [ ] **Step 1: Write the failing tests** in `FightBillTests`, over `ShippedFight` as `AftermathTests` uses it

```csharp
/// <summary>The bill, the pad's hold and the order REPAIR places are three sums of one fight, and the player sees all three.</summary>
[Test]
public void TheBill_AgreesWithThePadsHold_AndWithWhatRepairPlans()
{
    var engine = WithABadDayAhead(Fighter, Fighter);
    Send(engine, Skirmish, new BotId(1), new BotId(2));
    Missions.AdvanceUntilAllHome(engine);
    var trip = engine.Snapshot.Missions.Single();
    var bill = FightBill.Of(trip, Catalog)!;

    var hold = engine.Snapshot.Storage(trip.Destination)!.Items;
    Assert.That(bill.Landed, Is.EqualTo(new[] { new ItemAmount(trip.Run!.Item, trip.Run.Landed) }));
    Assert.That(hold.Single(i => i.Id == trip.Run.Item).Amount, Is.EqualTo(trip.Run.Landed));

    var planned = trip.Bots.Select(bot => BotOrder.Repair(engine.Snapshot, bot)).OfType<OrderRequest>()
        .SelectMany(request => engine.PlanOrder(request).Takes).GroupBy(t => t.Item).ToDictionary(g => g.Key, g => g.Sum(t => t.Asked));
    Assert.That(planned, Is.Not.Empty, "fixture: nothing broke");
    Assert.That(bill.Repair.ToDictionary(a => a.Item, a => a.Quantity), Is.EquivalentTo(planned));
}

[Test]
public void WhatABotLeftWithBroken_IsNotOnTheBill()
{
    var engine = WithABadDayAhead(Fighter, Fighter.WithBroken("defense"));
    Send(engine, Skirmish, new BotId(1), new BotId(2));
    Missions.AdvanceUntilAllHome(engine);
    var trip = engine.Snapshot.Missions.Single();
    Assert.That(trip.Run!.Outcomes[1].Broken, Is.Not.Empty, "fixture: nothing more broke");

    // REPAIR mends the plate too, so it takes more than this trip's bill by exactly what a plate costs.
    long Metals(IEnumerable<ItemAmount> amounts) => amounts.Where(a => a.Item == BasicMetals).Sum(a => a.Quantity);
    var repair = engine.PlanOrder(BotOrder.Repair(engine.Snapshot, trip.Bots[1])!).Takes.Where(t => t.Item == BasicMetals).Sum(t => t.Asked);
    Assert.That(Metals(FightBill.Of(trip, Catalog, bot => bot == 1)!.Repair), Is.EqualTo(repair - Metals(Catalog.Fitting(Plate)!.Cost)));
}
```

Three more, each asserting `Lines(Catalog)` or null:

```csharp
ALostCrew_LandedNothing_AndIsCountedAsGone         // Nest with two fighters: { "LANDED NOTHING", "LOST 2 BOTS" }
ABotThatNeverLeft_IsNotCountedAsLost               // Fighter and Fighter.WithBroken("thruster") to Nest, who stays aboard: "LOST 1 BOT"
AMiningTrip_HasNoBill                              // a Rift trip, and a fight still Unloading: null
```

And in `AftermathTests.ALostTrip_HasItsReport_ItsLogAndItsLanes_UnderItsBotsNames`: `report[^2..]` is `{ "LANDED NOTHING", "LOST 1 BOT" }`, the lanes'
report still equals it line for line, and its last two lines have a null `At`.

- [ ] **Step 2: Run them and see them fail.** `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~FightBillTests"`. Expected: `FightBill` does not exist.

- [ ] **Step 3: Implement `FightBill`.** A bot that `ComesHome` owes `JobRecipe.Of(catalog, new Refit(bot, after, left)).Inputs`, where `left` is its build
  as it left and `after` is `left` with this trip's `Outcomes[i].Broken` broken by `WithBroken`. So what is priced is what goes in, by the
  function the order is costed by, and a fitting broken before the launch is broken in both and goes in nowhere. Landed is `LandedBy`, as an
  amount of the run's item, and no amount at all where it is 0. Lost is each bot that does not come home.

- [ ] **Step 4: Put it on the report.** `ReportOf` and `LanesOf` append the bill's lines from one private helper, so the live feed and the replay cannot
  differ. `SimulatedTrip` is not touched: it flies no fight yet (#147).

- [ ] **Step 5: Update `mission-monitor.md`**: a fight's report ends with what landed and what repairing what broke takes, or who is lost.

- [ ] **Step 6: Run the quick tests, and `dotnet build dimenship/Dimenship.csproj`.** Expected: all pass, and no expected line of a mining trip's report was edited.

- [ ] **Step 7: Commit**

```bash
git add src/Dimenship.ShellModel dimenship/scripts tests/Dimenship.ShellModel.Tests docs/design/mission-monitor.md
git commit -m "feat: a fight's report ends with what landed and what the repair takes"
```

### Task 5: A program shows how its fights came out

**Files:**
- Create: `src/Dimenship.ShellModel/Programs/ProgramRecord.cs`, `tests/Dimenship.ShellModel.Tests/ProgramRecordTests.cs`
- Modify: `src/Dimenship.ShellModel/Programs/ProgramEditor.cs:372`, `ProgramScreen.cs`, `src/Dimenship.ShellModel/Missions/MissionReplay.cs:95`,
  `src/Dimenship.ShellModel/CLAUDE.md`, `dimenship/scripts/ui/focus/programs/FacilityEditor.cs`, `ProgramsFocus.cs`, `CLAUDE.md` beside them
- Test: `tests/Dimenship.ShellModel.Tests/ProgramScreenTests.cs`

**Interfaces:**
- Consumes: `FightBill.Of(mission, catalog, flownBy)`, `And`, `Lines` (Task 4).
- Produces:

```csharp
public sealed record ProgramRecord(int Fights, int Won, FightBill? Bill, int EarlierRules, int OlderNumbers)
{
    /// Null for a program whose id no fight that is home was flown by: a mining program's screen shows nothing.
    public static ProgramRecord? Of(WorldSnapshot snapshot, ContentCatalog catalog, FacilityProgram program);
    public IReadOnlyList<string> Lines(ContentCatalog catalog);
}
```

  - `ProgramEditor.Same` becomes `public static bool SameRules(IReadOnlyList<ProgramRule> one, IReadOnlyList<ProgramRule> other)`.
  - `public static bool FliesOtherwise(MissionState trip, StratumDefinition site)` in `MissionReplay`: it docked, and its length under today's rules is
    another, or it was lost and is not today, or the other way round. `UnderNewerRules` asks it. False for a trip that docked nowhere.
  - `public IReadOnlyList<string> RecordLines { get; }` in `ProgramScreen`: the lines for the program shown **as applied**, never the draft, and none
    for a new one. Worked out again only when the program shown, its rules or the number of trips that are home has changed.

The lines, exact:

| Case | Lines |
| :--- | :--- |
| Fights counted | `5 FIGHTS · 4 WON · LANDED 2,150 KG OF SCRAP · LOST 1 BOT · REPAIRING WHAT BROKE TAKES 270 KG OF BASIC METALS` (`1 FIGHT`; the bill's lines, joined) |
| None counted | `NO FIGHTS YET WITH THESE RULES` |
| Some left out, a second line | `NOT COUNTED: 2 WITH EARLIER RULES, 1 UNDER OLDER NUMBERS`, either half alone where the other is 0 |

A trip with both reasons counts as earlier rules.

- [ ] **Step 1: Write the failing tests** in `ProgramRecordTests`, over `ShippedFight`. `Flown(site, programs…)` sends one fighter per program and answers the
  snapshot once the craft is home

```csharp
[Test]
public void TwoBotsOnOneProgram_AreOneFight_AndTheWholeBill()
{
    var snapshot = Flown(Skirmish, Fight, Fight);
    var trip = snapshot.Missions.Single();
    var record = ProgramRecord.Of(snapshot, Catalog, snapshot.Program(Fight)!)!;
    Assert.That((record.Fights, record.Won), Is.EqualTo((1, 1)));
    Assert.That(record.Lines(Catalog)[0], Is.EqualTo("1 FIGHT · 1 WON · " + string.Join(" · ", FightBill.Of(trip, Catalog)!.Lines(Catalog))));
}

[Test]
public void TwoProgramsInOneCrew_EachHaveTheirOwnBotsShare()
{
    var snapshot = Flown(Skirmish, Fight, Other);
    var trip = snapshot.Missions.Single();
    var (one, two) = (ProgramRecord.Of(snapshot, Catalog, snapshot.Program(Fight)!)!, ProgramRecord.Of(snapshot, Catalog, snapshot.Program(Other)!)!);
    Assert.That((one.Fights, two.Fights), Is.EqualTo((1, 1)));
    Assert.That(one.Bill!.And(two.Bill!).Lines(Catalog), Is.EqualTo(FightBill.Of(trip, Catalog)!.Lines(Catalog)), "nothing is credited twice or dropped");
    Assert.That(one.Bill.Landed.Sum(a => a.Quantity), Is.EqualTo(trip.Run!.LandedBy(0)));
}

[Test]
public void AnEditedProgram_StartsAgain_AndSaysWhatItLeftOut()
{
    var snapshot = Flown(Skirmish, Fight);
    var program = snapshot.Program(Fight)!;
    var edited = program with { Rules = program.Rules.Take(1).ToList() };
    Assert.That(ProgramRecord.Of(snapshot, Catalog, edited)!.Lines(Catalog),
        Is.EqualTo(new[] { "NO FIGHTS YET WITH THESE RULES", "NOT COUNTED: 1 WITH EARLIER RULES" }));

    var retold = program with { Rules = program.Rules.Select(r => r with { Body = r.Body.ToList() }).ToList() };
    Assert.That(ProgramRecord.Of(snapshot, Catalog, retold)!.Fights, Is.EqualTo(1), "the same rules in other lists are the same rules");
}

[Test]
public void AFightThatFliesOtherwiseToday_IsLeftOut()
{
    var snapshot = Flown(Skirmish, Fight);
    var older = snapshot with { Missions = snapshot.Missions.Select(m => m with { DockedAtTick = m.DockedAtTick + 1 }).ToList() };
    Assert.That(ProgramRecord.Of(older, Catalog, older.Program(Fight)!)!.Lines(Catalog),
        Is.EqualTo(new[] { "NO FIGHTS YET WITH THESE RULES", "NOT COUNTED: 1 UNDER OLDER NUMBERS" }));
}
```

`Other` is a second program of the fighters with the same rules, added by `AddProgram` and given to the second bot, so the two differ by id alone. Three more:

```csharp
ALostFight_IsAFight_AndNotAWin                     // Nest: (1, 0), and the first line contains "LOST 1 BOT"
AFightStillAway_IsNotCounted                       // null at every tick until the craft is home
AProgramNoFightFlew_HasNoRecord                    // null, for a mining program after a Rift trip too
```

In `ProgramScreenTests`: `TheRecord_IsOfTheProgramApplied_AndNotOfTheDraft` edits a draft without APPLY and finds `RecordLines` unchanged.

- [ ] **Step 2: Run them and see them fail.** `dotnet test tests/Dimenship.ShellModel.Tests --filter "FullyQualifiedName~ProgramRecordTests"`. Expected: `ProgramRecord` does not exist.

- [ ] **Step 3: Implement the four signatures.**

- [ ] **Step 4: Run the quick tests.** Expected: all pass, `MissionReplayTests` on newer rules among them, unedited.

- [ ] **Step 5: Draw it.** `FacilityEditor` has a row under `RUN BY`: the caption `RECORD` and the lines, wrapped, in the micro role, hidden with none. A public
  `MarkRecord()` sets the label's text when it changed. `Refresh` calls it, and so does `ProgramsFocus.OnSnapshot` on the path that only
  marks the job. A trip that comes home must not go through `Redraw`, which would take the focus from a number being typed.

- [ ] **Step 6: Build the Godot project.** `dotnet build dimenship/Dimenship.csproj`. Expected: no error.

- [ ] **Step 7: Commit**

```bash
git add src/Dimenship.ShellModel dimenship/scripts tests/Dimenship.ShellModel.Tests
git commit -m "feat: a fighter's program shows how its fights came out"
```

### Task 6: Look at it, and record what was built

**Files:**
- Modify: `docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, this plan, `docs/README.md` if it lists plans or this spec's status

- [ ] **Step 1: Fly a fight in the game** and look at the Missions panel at the console's usual height and dragged tall. Check that:
  - the report strip still shows with its two more lines. `MissionFeedView` hides the whole strip where it does not fit, so a long fight's
    report could now vanish at the usual height. If it does, that is a fault to fix here, in `ReportHeight`, and not to note;
  - the sentence is cut at its end, and its tooltip has all of it;
  - the seam between two fights shows on a lane of a crew of two and of four drones;
  - the Programs view shows the record for the fighters' program and none for a miners'.

  If no fight can be flown in the session, say so in *As built* and leave it for the owner. Do not report it as looked at.

- [ ] **Step 2: Mark the spec.** Under Decisions 4 and 5: built, by this plan, with the three answers above. Its status stays a draft and says that these two are built.

- [ ] **Step 3: Write *As built*** at the end of this plan: where it differs, and what is owed.

- [ ] **Step 4: Run the quick tests a last time, and commit**

```bash
git add docs
git commit -m "docs: the draft spec and the plan say what a fight's replay and bill became"
```

## Owed at the end

Parked by the owner until mid-January, to be listed in the pull request and never reported as passed:

- `tools/replay-diff.sh master`, expected identical: a shot's damage does not change, and the report of a trip does not print the shares.
- The `Medium` tests in Release, and the `Slow` tests of the kernel and ShellModel suites.
- The demo's checkpoints need no new recording, since no content, save or beat changes.

## As built

Where it differs from the tasks above:

- **A span's tooltip has a dot before its length**, `FIGHTING DRONE 2 · 12 S`: without it two numbers run together.
- **The seam stands only between two spans that name a target**, and not between any two of one tone, so a mining trip's lanes keep every pixel.
- **The lost-fight test is in `ReplayReasonsTests`**, over a lost fight at the shipped wreck. The nest of the made catalog has no scene, so no replay of it opens.
- **A report too long for its strip leaves out its middle** (`ReportLine.LeftOut`, `3 MORE LINES`). Task 6 found that the strip holds 12 lines at the usual
  height. A crew of two in armour, lost to four drones, can write 14, which were 12 before the bill, so its report would have gone whole.
- **`REPLAYED UNDER NEWER RULES` also shows where the crew was lost then and is not today**, or the other way round, since the record asks the same question.

- **After the review**: a renamed rule keeps a program's record, a program whose bot never left the craft is credited with no fight, and a fight that flies
  otherwise today has no bill on its report.

Looked at on 2026-12-30 in the running game, at 1536 by 864, with bots put in the hangar by hand and their fights flown by the kernel: the report at the console's
usual height and dragged tall, for fights won and lost; the sentence for a bot and for a drone; the seams on the lanes of two bots and four drones; the
record on Basic Fighter and none on Nearest Rock. The shortened report was seen on lines repeated by hand, 19 of them, since no fight flown there wrote more than 11.

Not seen: a sentence long enough to be cut, and its tooltip. No sentence flown was.
