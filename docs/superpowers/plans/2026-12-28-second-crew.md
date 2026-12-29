# A Field With a Second Crew: Implementation Plan

Status: Built, 2026-12-28. *As built*, at the end, says where it differs.
Spec: `docs/superpowers/specs/2026-12-27-bots-fight-a-drone-swarm-design.md`, step 2 of *What is built, in order*, and
Decisions 1, 2, 9, 10, 11, 12, 13 and 15. It stands on step 1, `docs/superpowers/plans/2026-12-27-steering.md`. The plan
argues from the spec, and an executor reads both. Issue #127 is the design's ticket.

> **For agentic workers:** REQUIRED SUB-SKILL: use superpowers:subagent-driven-development or superpowers:executing-plans
> to implement this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. It is executed by the session that
> wrote it, with one independent review of the whole branch at the end.

**Goal:** a field can hold a swarm of drones that see, choose, circle and go home by a program of their own, and bots sent
there fly steered. Nobody shoots yet.

**Architecture:** a site's `field` gains a `swarm` block (`SwarmRules`) beside its rocks, which become optional where
there is one. The swarm grows from the trip's seed by a sequence of its own. `FieldTrip` flies both crews in its one loop:
its bot becomes a unit, of which a drone is the second kind, and in a field with a swarm every unit is stepped by
`Steering` and its places are kept tick by tick in the run. A field with no swarm takes none of these branches.

**Tech stack:** C# on .NET 8, NUnit 4.5.1.

## Why

The fight of step 3 is weapons and damage laid over two crews that already move and decide. Built first and alone, the
second crew is held to one question a replay can answer, whether any mining trip changed, before a shot confuses it.

## Global constraints

- No `float`, `double` or `decimal` in `Dimenship.Core`, in a signature or a body. No Godot there. No dice: the seed grows
  the field, and nothing is drawn during a trip.
- A mining field keeps `Flight` and its rest-to-rest flights, and the Rift's draws do not move.
  `tools/replay-diff.sh master` reports every script identical.
- Shipped content, the demo, its checkpoints and the save (version 18) do not change.
- `Steering` is used as it is built. No braking is added to `Circle`, and no drag to `Reach`.
- Every flier of a tick is stepped from the places and velocities at the start of that tick.
- Numbers are placeholders. No timing is measured and no tuning proposed.
- House style: XML doc comments say why and name the failure prevented; test names are sentences with underscores.

## Decided here, which the spec left to the builder

- **`swarm` stands inside the site's `field`**, not beside it. A site with no `field` is a timed site to the launch, the
  save, the snapshot and every screen, and a swarm site is none.
- **A field with no rocks leaves all ten of the rocks' numbers out** (`kind`, `sizes`, `leastTotal`, `fewest`, `most`,
  `near`, `far`, `side`, `gap`, `stand`), which only a field with a swarm may do. Any one of them given makes all of them
  required, so a forgotten line is still found. Its one yield says which item it brings, with a quantity of 0.
- **`swarm` holds** `kind` (what the two crews are to each other's programs), `program`, `distance` (how far straight out
  the ship lies), `ring` (the radius it guards), `fewest` and `most` drones, `near` and `far` (how far from the ship they
  stand), `sprintTicks` (the one number that gives every flier there, bots too, its top speed) and `drone`:
  `acceleration` and `weapon`.
- **The least of a weapon is built**: `weapon: { bestRange }`, on a tool and on a drone. A circle needs a distance and the
  spec gives it to the weapon alone. It fires nothing. A tool of a purpose with targets now has to cut or to be a weapon.
- **`enemy` carries no property yet**: a program sorts it by `distance` and `locks`. `strength` comes with damage.
- **A drone has no strength, scrap or turning yet.** Nothing would read the first two, and a steered flier has no turn.
- **A swarm's program is content of its own list**, `swarmPrograms` in `programs.json`, read into
  `ContentCatalog.SwarmPrograms`. Every list the player sees is built from `Programs`, so none has to remember to leave one out.
- **A drone's home is the place it grew at.** `return to craft` and `at craft` mean it, so no two drones share one.
- **The ship is a place in the rules and no thing of the run**: it does nothing and nothing targets it.
- **A drone going home is as committed as a bot**: the program is one language, and the two crews are asked by one rule.
- **A unit with no target and no way home in open space brakes to a stand** where it is, by `Reach` to its own place.
- **The run keeps each steered unit's `Flier` at every whole tick**, from 0 to the end of the work, apart from the legs. The
  drawing asks `FieldRun.Place`, as for a miner, and `FieldRun.DronePlace`.
- **An engaged unit has a leg of its own**, `LegKind.Engage`, whose number is its enemy's.
- **A bot's lack is asked of the field**: at a field with a swarm a bot needs an acceleration `Steering` takes, and one
  with no hold flies all the same (Decision 14).

## Review focus

1. **A bot too weak to be steered** (under `Steering.LeastAcceleration`), which a player can build. It stays aboard and the
   report says so; it never throws at the launch. Task 4.
2. **A fighter with no space left for a hold.** It flies, and `cargo is` divides by nothing nowhere. Task 4.
3. **A program that never goes home, on either side.** The bot is recalled at the limit and docks exactly; the drone comes
   to a stand. Task 4.
4. **The largest swarm, the fastest fliers and the longest work content allows.** No sum throws and the trip ends. Task 5.
5. **A trip looked at twice**: traced, saved and loaded, it is the same trip. Tasks 4 and 5.

---

### Task 1: A swarm grows from the trip's seed

**Files:** create `src/Dimenship.Core/Content/SwarmRules.cs`; modify `FieldRules.cs`, `BotParts.cs`; test
`tests/Dimenship.Core.Tests/Content/SwarmRulesTests.cs`.

**Produces:**

```csharp
public sealed record WeaponPart(long BestRange);                              // BotParts.cs
public sealed record ToolPart(PurposeId Purpose, long CutsPerTick, WeaponPart? Weapon = null);
public sealed record DroneDefinition(long Acceleration, WeaponPart Weapon);
public sealed record SwarmRules(
    TargetKindId Kind, ProgramId Program, long Distance, long Ring, int Fewest, int Most, long Near, long Far,
    long SprintTicks, DroneDefinition Drone)
{
    public const int MostDrones = 32;
    public static readonly IReadOnlyList<string> Carried;                      // empty
    public FieldPoint Ship { get; }                                            // (Distance, 0)
    public bool Guards(FieldPoint place);                                      // no further from the ship than Ring
    public IReadOnlyList<FieldPoint> Grow(ulong seed);
}
// FieldRules gains a last parameter `SwarmRules? Swarm = null`, `bool HasRocks`, and:
public static FieldRules WithoutRocks(long unloadTicks, long workLimit, SwarmRules swarm);
```

`Grow` draws from `new SeededSequence(seed ^ Apart)`, a constant of its own, so rocks and drones of one trip do not follow
each other. First the count, then for each drone in turn a place: a distance from the ship, a side of a square, a point
along that side. A place is tried up to 64 times for a bot's width from those placed, then the widest is taken, by the
rule `FieldRules.DrawPlace` has, which both now share. They are numbered nearest the dock first, as rocks are.

- [x] Failing tests: `ASwarm_IsTheSameForASeed_AndAnotherForTheNext`,
  `EverySwarm_HasTheDronesTheSiteSays_AroundItsShip` (2,000 seeds: count in range, distance to the ship within
  `near` to `far` to 2 mm, a bot's width apart), `EveryCount_AndEverySideOfTheShip_ComesUp`,
  `ASwarm_IsNumberedFromTheCraft`, `ASwarmTooCrowdedForItsWidth_StillGrows`,
  `ARockField_GrowsTheSameRocks_WithASwarmAndWithout`, `AFieldWithoutRocks_GrowsNone`, one pinned seed.
- [x] Implement; `FieldRulesTests` still pass, pins untouched. Commit.

### Task 2: The loader takes a swarm, a weapon and a swarm's program

**Files:** modify `Json/ContentFiles.cs`, `JsonContentSource.cs`, `JsonContentSource.Bots.cs`, `ContentCatalog.cs`; create
`JsonContentSource.Swarm.cs`; test `Content/SwarmLoaderTests.cs`, `ContentTree.cs` (`WithFighters()`, `SwarmSite`).

**Produces:** `ContentCatalog.SwarmPrograms` and `SwarmProgram(ProgramId)`; the JSON:

```json
"field": { "unloadTicks": 2, "workLimit": 600, "swarm": {
  "kind": "enemy", "program": "guard", "distance": 250000, "ring": 120000, "fewest": 3, "most": 5,
  "near": 10000, "far": 30000, "sprintTicks": 3,
  "drone": { "acceleration": 8000, "weapon": { "bestRange": 40000 } } } }
```

Refused, each by its field, and each a test that breaks one thing: any field left out; a kind that is unknown, declares a
property a flier does not carry, is the rocks' own, or is not in the purpose's `targets`; a program not in
`swarmPrograms`, or for another purpose than the site's; `ring` not under `distance` (the craft would stand in it); `far`
past `ring`; `near` past `far`; `fewest` past `most`; `most` past 32; a distance or `bestRange` past 500,000; an
acceleration outside `Steering`'s; `sprintTicks` past `FieldRules.LongestTicks`; a tool for the site's purpose that is no weapon,
or, where there are rocks, cuts nothing; a rockless field with no swarm (the ten numbers are then required, as today) or
whose yield is not 0; an id in both program lists.

- [x] Failing tests, among them `ASwarmSite_LoadsItsRules`, `ASwarmsProgram_IsInNoListThePlayerReads` and
  `AFieldMayHoldRocksAndASwarm`; then implement; the shipped tree still loads and is unchanged. Commit.

### Task 3: A bot of a trip becomes a unit, and its target a kind and a number

A refactor with no new behaviour, held to `FieldRunTests`, `FieldCrewTests`, `FieldTraceTests` and the replays.

**Files:** modify `FieldTrip.cs`; create `FieldTrip.Units.cs`, which the nested types move to.

**Produces:** `private abstract class Unit` (home, program, `Flier Motion`, target, legs, `Begin`/`Stand`/`End`) with
`Bot : Unit`; `private readonly record struct Target(TargetKindId Kind, int Number)`; `Cycle(FieldTrip, Unit)` where
`BotCycle` was; `Choose(Unit, SetTarget, out Weighing?)` answering a `Target?`.

- [x] Move and rename, run the kernel's quick tests, commit as `refactor:`.

### Task 4: Two crews fly one field

**Files:** create `FieldTrip.Swarm.cs`; modify `FieldTrip.cs`, `FieldTrip.Units.cs`, `FieldRun.cs`, `FieldTrace.cs`,
`BotReading.cs`; test `Content/SwarmRunTests.cs`, `WorldBuilder.cs` (`Fighter`, `SwarmProgram`), `Simulation/SwarmVessel.cs`.

**Produces:**

```csharp
LegKind.Engage                                      // appended
public const int BotLeg.OpenSpace = -1;             // the Rock of a hover at no rock
BotReading.Weapon                                   // WeaponPart?, the tool's
public BotLack Lack(FieldRules field);              // Lack(true) without a swarm
FieldRun.Of(rules, rocks, item, hold, crew, catalog, IReadOnlyList<FieldPoint>? drones = null)   // and FieldTrace.Of
FieldRun.Drones                                     // IReadOnlyList<IReadOnlyList<BotLeg>>, by number less 1
FieldRun.BotPath(int bot) / DronePath(int drone)    // IReadOnlyList<Flier>, a tick each, 0 to WorkTicks; a miner's is empty
FieldRun.Place(int bot, long milliTick)             // Steering.Between for a steered bot, Flight as before
FieldRun.DronePlace(int drone, long milliTick)
```

The tick, in a field with a swarm: the recall; the free bots decide in bay order; the trip may be found over; the free
drones decide in number order; the cuts; **every unit's step is worked out from the motions as the tick began, and only
then is any of them moved**; arrivals. A unit engaged is free, so it is asked every tick. A target line changes nothing
while a target is held. A drone's candidates are the bots away from the craft and inside the ring, and a target that is no
longer one is dropped before its program runs. A bot's are the drones. A unit docked is nobody's target. The trip is
cleared only where there are no rocks left and no drones, so with no weapon a fight ends by the bots going home or at the
limit.

Tests, on a fighter and a guard program sorting by distance:

- [x] `AFighter_FliesOutAndCirclesItsDrone_AtItsWeaponsRange`: settled, the gap to a drone that stands within 1 % of the range.
- [x] `ADrone_StandsAtHome_UntilABotIsInsideTheRing` and `ADrone_LosesATargetThatLeavesTheRing_AndGoesHomeToRest`.
- [x] `EveryDrone_RunsTheOneProgram_AndLocksAreItsOwnCrews`: with `sort by locks low first`, two drones take a bot each.
- [x] `BothCrews_AreSteppedFromTheStartOfTheTick`: every step of a run is worked out again with `Steering` from the paths and
  legs alone, both sides, and agrees exactly.
- [x] `AnEngagedBot_RunsItsProgramEveryTick`: a program that returns once the enemy is nearer than a distance turns home on
  the first tick it is, and `ABotGoingHome_IsNotAskedAgain_UntilItDocks`.
- [x] `ABotThatTurnsForHome_KeepsItsVelocity`: the first step of the leg changes it by no more than the acceleration.
- [x] `ATrip_EndsWhenItsBotsAreHome`, `ACrewThatNeverReturns_IsRecalledAtTheLimit_AndDocks`,
  `ADroneWhoseProgramNeverReturns_ComesToAStand`.
- [x] `ABotTooWeakToBeSteered_StaysAboard`, `AFighterWithNoHold_FliesAllTheSame`.
- [x] `ABotsPlace_IsItsPathsAtEveryTick_AndBetweenThemAtEveryMilliTick`, before the start and past the end included.
- [x] `ABot_CutsRocksInAFieldWithASwarm`: a bot that does both, flown there steered, and what the rocks lose lands.
- [x] `ASwarmTrip_IsTheSameTrip_FlownAgain_AndTraced`; two runs are unequal when only a drone's path differs.
- [x] `AMiningRun_KeepsNoPaths_AndNoDrones`. Commit.

### Task 5: A launch flies to a swarm

**Files:** test `Simulation/SwarmExpeditionTests.cs`; whatever the kernel turns out to need.

- [x] `ALaunchToASwarm_GrowsItFromTheMissionsSeed_AndBringsEveryBotHome`; `ASwarmTrip_IsWithheldUntilTheCraftArrives`;
  `ASaveMidFight_ComesBackTheSame` (500 ticks, save, load, against the same without); `NothingLands_AndTheHoldIsAsItWas`.
- [x] `TheLargestSwarm_TheFastestFliers_AndTheLongestWork_ThrowNothing`, at the least and the most acceleration. Commit.

### Task 6: Notes

- [x] `src/Dimenship.Core/CLAUDE.md`, `dimenship/content/CLAUDE.md`, the `notes` of no shipped file; the spec's *constraints* on
  the save number and whatever was built otherwise; this plan's *As built*. Review of the whole branch, its fixes, all checks.

## Not in this plan

Damage, armour, down, scrap, the shipped fighter's program, `armour is`, `this cannot fire`, a report line for a fight, a
reason for what a drone did, the roster, the save, any screen, any shipped site, purpose, kind or weapon.

## As built

Everything above, on `claude/second-crew-f7c2be`. What differs, or was found on the way:

- **Three readers took a site's naming an item for its yielding it.** With a quantity of 0 the return wrote an entry of 0 into
  the pad's hold, `EngineOrderWorld.CanMine` counted a fighter as a miner, and `WaitText` said that mining brings the item. Each
  asks `StratumDefinition.Brings` now, the yields there is any of. A mining trip that lands nothing still writes its 0, since changing that
  would change its saves.
- **A bot with no hold is offered no rock** in a field with both. The review found it standing at one to the work limit.
- **The trip ends by its crew alone.** Such a field is cleared only with neither rocks nor drones left, and nothing takes a
  drone yet. Where there are no rocks the hold is never full either, or it would be at tick 0, with a hold of nothing.
- **A drone has no trace.** A `FieldTrace` holds the crew's causes only, and an entry's `Rock` is the number of whatever kind its
  action named.
- **A leg cut short by the end of the trip ends where its flier had got to**, so a drone's last flight home need not end at home.
- **`TheLargestSwarm_AndTheLongestWork_ThrowNothing` stands with the run's tests** (Task 4) and not the launch's, at the
  least and the most thrust of each side, range and sprint.
- **The test bot is `WorldBuilder.Fighter`**, of a purpose `combat` that targets rocks too, so one bot can be asked to do both.
  No combat `MissionKind` was added: the test sites are `scavenging`, and the word is step 3's or 5's to choose.

**Of step 3 this holds the least it could:** a weapon's `bestRange` and nothing else of one, the kind `enemy` with no property,
and a purpose `combat` in test content.

**None of the open questions of `Steering` came up as a fault here.** `Reach` still has no drag, so a bot turning for home flies by
other rules than it fought by; the tests pin only that it keeps its velocity through the turn. The model was not changed.

**For step 3:**

- A drone that goes down has to be dropped as a target before its attacker's program runs, as a rock that is gone is
  (`FieldTrip.Decide`), and left out of `Enemies`, `RecallAt` and the drones that decide and are steered.
- A bot can then stand in open space with no target, which nothing here lets happen, and `RunNote.Text` would say
  `AT ROCK -1` of it (`BotLeg.OpenSpace`). `NO ROCK MATCHED` is the wrong word for an enemy too.
- A drone going home is committed, as a bot is, and does not turn on a bot that comes back into the ring until it is home.
- `strength` goes into `SwarmRules.Carried`, the candidates of `Enemies` and the kind in content together: the loader
  refuses a kind that declares what no flier carries.
- Scrap needs `FieldRun.MostLanded` and the 0 yield of a rockless site settled, since a launch keeps no room for it today.
- Hits have to be worked out from the start of the tick, as the steps are, or the crew that shoots first wins a draw.

**For step 5:** `LaunchComposer`, `SimulationComposer` and `BotReading.LackAtItsWork` still ask `Lack(atField: true)`, and would call a
fighter with no hold unfit where the kernel flies it, and one too weak to steer fit; `DemoTimelines.Rift` and `ReplayLanes` give an
`Engage` leg nothing; `ReplayReasons` words a drone's number as a rock's; and `PastFields.Offers` would offer to simulate a
fight. No shipped site reaches any of them.

**Checked by** the quick tests of the four suites, the Medium tests in Release, the Slow tests of Replay and
ShellModel, `tools/replay-diff.sh master` and a build of the whole solution, the Godot assembly included; the results are in
the hand-over. The kernel's Slow random play was not run, and nor was Godot. One independent reader read the whole branch, flew
6,000 random mining trips on it and on master with one hash for both, and 5,000 random swarm trips, a third of them without
rocks, of which none threw or failed to end. That was before the two last changes, the hold and its tests.
