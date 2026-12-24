# A Room's Wait Is Read in One Place: Implementation Plan

Status: Built 2026-12-24. The 2,000-seed random play does not pass: 51 of its 4,000 sessions fail, and all 51 failed before this work too (*The 500-seed set*, below)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Close #104, then #103. Each wait is described in one table, and which wait a room is in, and what help is coming, is worked out once in the kernel.

**Architecture:** `RoomWaitTable` holds one row per `RoomWait`. `RoomWaits` answers a room's wait from the state and the room's turn. `RoomHelp` answers what help is coming, and `WaitText` only words it. The call is decided whole against one tally and then made.

**Tech Stack:** C# / .NET 8, NUnit 4.5.1, `tools/replay-diff.sh`.

**Spec:** `docs/superpowers/specs/2026-12-23-one-reading-of-a-rooms-wait-design.md` (#103). Task 1 is #104, whose issue is its spec.

## Why

Adding one reason a room can wait means finding about ten switches in twelve files. The wait itself is then worked out three times: by the tick, by the reading after a command, and by `WaitText`'s own copy of the kernel's rules. The copies already disagree. A command that touches neither of two rooms can turn one from `NOBODY IS MAKING THEM` to `BEING MADE` until the next tick.

## What was tried before this plan

Tasks 3 and 4 were built once in a throwaway copy of 425d1a5, without comments or new tests, and the copy is not kept. The code in those tasks is from it. Tasks 1, 2 and 5 to 7 have not been tried, except that Task 2's worlds were run.

| Check on the copy | Result |
| :--- | :--- |
| Quick kernel tests | 1,334 of 1,334 pass |
| `tools/replay-diff.sh` against its base | 20 identical, 0 differ, no switches |
| Medium random play | Both vessels pass |
| The paused drift (Task 2, second world) | There on the base, gone in the copy |
| `SetWait` callers | One. `SimulationEngine.Rooms.cs` went from 1,058 lines to 709 |
| Time of the Medium suite, two runs each | 93 and 110 s on the base, 112 and 118 s on the copy. The runs vary too much to call it slower |
| Time of the ten replay scripts, best of three each | 27.1 s on the base, 27.3 s on the copy |

The 500-seed set and the Slow tests were not run on it.

## Four things the spec did not see

1. **The tally must also count what is bound for each storage.** Two orders may send goods to one place in one tick. The call reads the first haul before it sizes the second, but the forecast tallies only stock leaving the hold. With room for 800 components, the call sends 800 and a call made from today's forecast would send 1,600. No screen can place such orders (`docs/known-issues.md`), so random play never met it. Task 3.
2. **`IsStuck` does not list `NoOrderedWorkRule`,** though its doc comment and the kernel notes read as if every wait only the player can end were in it. A room that takes no ordered work can still take up a part its own lines make, so it is help. The table's column is therefore `StopsHelp`, false for that wait and for `OrdersHeld`. Task 1.
3. **An order waiting on its delivery uses only three readings today**: nobody, on the way, being made. Given a room's reading it would start to say `STORAGE IS FULL`. `RoomHelp` answers orders by a method of their own. Task 5.
4. **The words read reactors as the snapshot shows them, not as the state has them.** A reactor whose source has just landed shows the wait its call will leave (`RoomReading.OnceCalled`), and what a reactor looked for comes from the forecast. `RoomHelp` must be handed the forecast's readings. Task 5.

## Global Constraints

- No room calls, makes, sends home or waits for anything different. Save version 12, content and the demo's checkpoints do not move.
- `tools/replay-diff.sh <the commit before the task>` reports no difference after Tasks 1, 3, 4, 5 and 6, with no switches. It compares no `WaitText` sentence, so Tasks 5 and 6 have a check of their own.
- No new sentence, icon or colour.
- `Dimenship.Core` names no Godot type and holds no `float` or `double`. The new classes are stateless and are never handed the engine.
- Every walk over rooms, items and lines keeps its order. A `HashSet` or a dictionary is for lookup only.
- Doc comments move with their code, say the rule as it is and name the failure it prevents. How a rule was found goes in the commit (#110).
- Every task ends with the quick suites, `dotnet test DimenshipGame.sln -c Release --filter "TestCategory!=Slow&TestCategory!=Medium"`, and its own commit in the house form. Without the Godot SDK, test the four projects directly and build `dimenship/Dimenship.csproj` for Task 1.

## Review Focus

1. **Two orders sending to one place in one tick.** Together they send no more than it holds. Task 3's test.
2. **A changeover the call will abandon, read while paused.** It reads `WAITING FOR DELIVERY`, not `CHANGING OVER`. `AChangeoverTheCallWillAbandon_ReadsAsTheCallLeavesIt_WhilePaused` fails if the second pass reads a room the call would serve.
3. **A factory asked after a reactor that has just called.** It must see that batch as help. Whether help is coming is read as each call is made, never while it is decided. Task 4.
4. **A paused game loaded with a run in hand.** The room keeps what it last said, because nothing else says whether it had power.
5. **Time.** The call now keeps a tally every tick, and the help is worked out for every snapshot and not only when a screen asks. The Medium suite is timed before and after Tasks 3, 4 and 5, alone on the machine. CI stops a step at two minutes.

---

### Task 1: One row per wait (#104)

**Files:**
- Create: `src/Dimenship.Core/Simulation/RoomWaitTable.cs`, `tests/Dimenship.Core.Tests/Simulation/RoomWaitTableTests.cs`, `tests/Dimenship.ShellModel.Tests/StageIconsTests.cs`
- Move: `dimenship/scripts/ui/StageIcons.cs` to `src/Dimenship.ShellModel/StageIcons.cs`, namespace `Dimenship.ShellModel`. Delete its `.uid`.
- Modify: `State/VesselState.cs` (`CategoryOf(RoomWait)`), `Simulation/SimulationEngine.Rooms.cs` (`IsStuck`, and `SetWait`'s status and reason), `Presentation/ConstructionProgress.cs` (what blocks a slot's order), `Presentation/WaitText.cs` (`For(RoomState, …)`, and the subject switch in `Reading`), `Presentation/ExecutorCondition.cs` (`StandingOf`); `ExecutorCard.cs`, `NodeCard.cs`, `RoomControls.cs`, `FacilityInspectorPanel.cs` and `Conditions.cs` in the shell

**Interfaces:**

```csharp
/// StopsHelp: the room will make nothing for anyone until the player acts, so it is no help to another.
internal sealed record RoomWaitRow(
    UtilizationCategory Category, bool StopsHelp, string Words,
    ExecutorStanding Standing, PostponeReason? Reason, WaitSubjectKind? Subject);

internal static class RoomWaitTable { public static RoomWaitRow Of(RoomWait wait); }   // throws for a wait with no row
```

| Wait | Category | StopsHelp | Words | Standing | Reason | Subject |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `None` | Working | | WORKING | Working | | |
| `NoOrders` | Idle | | NOTHING TO DO | Idle | | |
| `OrdersHeld` | Held | | ORDERS HELD | Held | SafetyLock | Orders |
| `WaitingForDelivery` | WaitingForDelivery | | WAITING FOR DELIVERY | Waiting | | |
| `ChangingOver` | SwitchingOver | | CHANGING OVER | ChangingOver | | |
| `MissingMaterial` | MissingMaterial | | WAITING FOR MATERIAL | Waiting | InsufficientInputMaterial | |
| `StorageFull` | StorageFull | | STORAGE FULL | Blocked | DestinationFull | Storage |
| `NoPower` | Throttled | | NO POWER | Throttled | InsufficientEnergy | |
| `GoodsLeaving` | WaitingForDelivery | | FINISHED GOODS ARE LEAVING | Waiting | | |
| `NothingNeeded` | Idle | | NOTHING NEEDED | Idle | | |
| `RecipeLocked` | Idle | yes | ITS RECIPE IS NOT UNLOCKED YET | Idle | | |
| `NoLoadRule` | Idle | yes | NO RULE LOADS THIS JOB | Idle | | |
| `SourceNotNamed` | Idle | yes | NAME A SOURCE TO LOAD | Idle | | |
| `NoOrderedWorkRule` | Idle | **no** | NO RULE TAKES ORDERED WORK | Idle | | |

Three readings need more than the wait and stay as code before the table is read: `CLEARING SCRAP`, the locked recipe by name, and `Missing`. `IsStuck` stays `StopsHelp`, or `MissingMaterial` with nobody making it.

- [x] **Step 1: Write the failing tests.** `EveryWait_HasARow` walks `Enum.GetValues<RoomWait>()`. `ARoomThatTakesNoOrderedWork_IsStillHelp_ForWhatItsOwnLinesMake` pins the bold cell: Factory Beta has a job ordered and a program with a line for Components (`min(need, 5)`) but none for ordered work, so it reads `NoOrderedWorkRule`. Alpha is then given `job = Robot Modules, 2` while paused, and must read `NEEDS 32 COMPONENTS · BEING MADE` at once. With that wait counted as stuck it read `NOBODY IS MAKING THEM` until the next tick. `EveryWait_HasAnIconOfItsOwn` asks `StageIcons.HasRow` of every wait, so one left on the quiet default fails and a new one with a row needs no edit to a test.
- [x] **Step 2: Add the table and read it** from every place that maps a wait. The throw for a wait with no row is in `Of` alone.
- [x] **Step 3: Move `StageIcons`.** It uses only Core types. `RecipeLocked`, `NoOrders` and `NothingNeeded` are drawn `idle` by the default arm today, so name them there. A wait with no row still draws `idle` and never throws in a render. Add the card's two short words, `DELIVERY` and `LEAVING`, beside the icons and let `ExecutorCard.Headline` read them. `<see cref>` to a Godot type becomes `<c>`.
- [x] **Step 4: Check.** Quick suites, the Godot assembly builds, `tools/replay-diff.sh`. Update the `StageIcons` bullet in `dimenship/scripts/ui/CLAUDE.md` and add the class to `src/Dimenship.ShellModel/CLAUDE.md`.
- [x] **Step 5: Commit** `refactor: a room's wait is described in one table`, closing #104.

### Task 2: The worlds, as they read today

**Files:**
- Modify: `tests/.../Orders/KnownStallTests.cs`, `ChangingYourMindTests.cs`, `RoomTests.cs`, `docs/known-issues.md`

**Interfaces:** both worlds start from `WithFactoryBeta(new ItemAmount(BasicMetals, 5_000_000), new ItemAmount(TechnicalMaterials, 500_000))`, and use two rules (built as `SpecPrograms.MakesEach` and `SpecPrograms.NeverLoads`):

```csharp
private static ProgramRule Makes(params ItemId[] products) =>
    new("Job", products.Select(p => (RuleStep)new SetJob(p, SpecPrograms.Batches(2))).ToArray());

private static ProgramRule NeverLoads => SpecPrograms.Load(SpecPrograms.If(
    new StorageFillIs(Comparison.GreaterThan, 100), SpecPrograms.LoadWhatJobNeeds.Body));
```

- [x] **Step 1: `TwoFactoriesPromisingEachOtherTheSameParts_BothReadBeingMade_AndNobodyMakesAny`** (`KnownStallTests`). Both run `Makes(Component, Module)` with `LoadWhatJobNeeds`. After 2,000 ticks both read `NEEDS 32 COMPONENTS · BEING MADE` and the hold has none. The comment and a new entry in `docs/known-issues.md` name #114, which will change it.
- [x] **Step 2: `ACommandThatTouchesNeitherRoom_ChangesWhatOneSays_UntilTheNextTick`** (`ChangingYourMindTests`). Beta runs `Makes(Module)` and loads. Alpha runs `Makes(Component)` and `NeverLoads`, while still changing over for an Extraction Bot order cancelled a tick after it was placed. Advance 3, then `EjectStock(BasicMetals, 1_000)`. Beta reads `NOBODY IS MAKING THEM`, then `BEING MADE`, then `NOBODY IS MAKING THEM` a tick later. Task 4 flips the middle one.
- [x] **Step 3: `ARoomAskedFirst_ReadsWhatAStuckRoomSaidLast`** (`RoomTests`). Alpha runs `Makes(Module)` and loads, Beta `Makes(Component)` and `NeverLoads`. Advance 3, then 1. Alpha reads `NOBODY IS MAKING THEM`. With Beta's `Wait` set to `NoOrders` before the last tick it reads `BEING MADE`. This is why the wait stays saved.
- [x] **Step 4: Widen `TheHelpComingReading_ChangesNothingTheRoomsDo`** to the wait. A third play sets every room's `Wait` to `NoOrders`, `Missing` to null and `SomebodyIsMakingIt` to false after each tick. The saves must match with those three fields stripped, utilization windows included. Tried on 425d1a5 over 3,000 ticks, they do; built to stop at 600, before the counted window loses the busy ticks. Rename it `WhatARoomSays_ChangesNothingTheRoomsDo`.
- [x] **Step 5: Commit** `test: three worlds pin what a room's wait reads today`. No source changes.

### Task 3: The call is decided whole, and then made

**Files:**
- Modify: `Simulation/RoomCall.cs` (`CallTally`, `RoomDecision`, `Decide`), `RoomFit.cs`, `StorageMath.cs` (`RoomToSend`), `Needs.cs` (`Forecast`), `SimulationEngine.Rooms.cs` (`CallBatches`, `Call`, `ForecastCall`, `SayWhy`, `Refused`), `SimulationEngine.Hauls.cs` (`Deliver`, `DeliveryToSend`, `DeliveryReadings`)
- Test: `RoomTests.cs`, `RoomCall`'s own tests

**Interfaces:**

```csharp
// CallTally: beside Spoken, what the calls and deliveries before would have on their way into each storage.
public IReadOnlyList<ItemAmount> BoundFor(StorageId storage);
public void Bind(StorageId storage, ItemAmount amount);

// Both add it to StillToLoadInto, which holds the hauls that exist.
RoomFit.MostThatFit(storages, room, schematic, most, IReadOnlyList<ItemAmount>? bound = null)
StorageMath.RoomToSend(storage, item, IReadOnlyList<ItemAmount>? bound = null)

// RoomDecision gains the first input short, and by how much. Null when nothing is short.
ItemAmount? Missing = null

private void ForecastCall(firsts, Action<FacilityInstance, RoomDecision, …>? room,
    Action<Order, long Free, long Send, StorageId To, TransportInstance? Line>? delivery);
```

- [x] **Step 1: Write the failing test.** `TwoOrdersSentToOnePlace_TogetherSendNoMoreThanItHolds`: a hold of 500,000 Components, and two orders of 1,000 each to `FactoryBBuffer`, which has room for 800. After one tick exactly one delivery exists, of 800,000 milli-units. It passes today, and fails at Step 3 until `Bind` is in. See it fail there.
- [x] **Step 2: Move what is missing into `Decide`**, where the free stock is already known. For a refused recipe it is the first input short, for one batch of ordered work or the whole job a program chose. With no line from the hold the free stock counts as nothing, as `Refused` has it. For unmet sources it is the first of them less what is free. `SayWhy` reads `decision.Missing`.
- [x] **Step 3: Decide, then make.**

```csharp
var made = new List<Action>();
ForecastCall(
    firsts,
    (room, decision, _) => made.Add(() => Call(room, decision, firsts.GetValueOrDefault(room.Id))),
    (order, _, send, to, line) => made.Add(() => Deliver(order, send, to, line)));
made.ForEach(make => make());
```

`Call` and `Deliver` no longer decide. `SayWhy` still runs inside `Call`, so a factory sees what a reactor before it has just called. The pads' unloading stays after the list.

- [x] **Step 4: `Bind` in both places** that add to `Spoken`: `Needs.Forecast` for a room's inputs, `ForecastCall` for a delivery.
- [x] **Step 5: Drop the comments** that name `ACommandWhilePaused_ReadsEveryRoomAsTheNextTickWill_UnlessTheTickMovesItOn` as the guard against the two sums drifting: `RoomCall.cs`, `ReadRooms`, the test itself. The test stays.
- [x] **Step 6: Check.** Quick suites, `replay-diff`, Medium suite and its time, and the 500-seed set (below).
- [x] **Step 7: Commit** `refactor: the call is decided whole and then made`.

**Built otherwise than written:**
- `ForecastCall` is `DecideCall`, since the call goes through it too. It hands on no tally, and a delivery is one `Sending` (what is free, how much, by which line).
- `Refused` is gone: what is short is in the decision, and the rest of it is a case of `SayWhy`.
- The tally keeps the decisions themselves (`CallTally.Call`), and `Needs` reads a decided batch by the rules it reads a real one by, so `Needs.Forecast` and its sums are gone. The sums had missed two rules this plan and the prototype did not see: a room on an order's batch has all it sends home spoken for, and only a factory's ordered kit answers an order's need. Neither can matter aboard the shipped vessel: the first takes a third factory, the second a reactor recipe fed by a reactor's product.
- `CallTally.Send` counts a haul at both its ends, in place of `Spoken` and `Bind`.
- One thing is still not in it: a delivery to a **built** room can change what that room sends home, and so what a later room reads as coming, one tick later than before. No screen can place such an order (`docs/known-issues.md`).
- Checked by a copy that decided every call and delivery again, just before it was made, from the world as it then stood, and stopped at any difference.

### Task 4: One reading of the wait

**Files:**
- Create: `Simulation/RoomWaits.cs`, `Simulation/RoomHelp.cs`, `tests/.../Simulation/RoomWaitsTests.cs`
- Modify: `SimulationEngine.Rooms.cs`, `SimulationEngine.cs` (the two fields, and the production phase), `SimulationEngine.Hauls.cs`, `tests/.../Simulation/Collaborators.cs`, `ChangingYourMindTests.cs`

**Interfaces:**

```csharp
internal enum RoomDid { Stood, Worked, HadNoPower, HeldItsOutput, Retooled, PutScrapDown }

internal abstract record RoomTurn
{
    internal sealed record Asked(RoomDecision Decision, RoomList.First First) : RoomTurn;
    internal sealed record Stepped(RoomDid Did) : RoomTurn;
}

internal sealed record RoomSays(RoomWait Wait, ItemAmount? Missing = null, bool HelpComing = false);

internal sealed class RoomWaits(WorldState state, Resolver resolve, StorageMath storages, EngineOrderWorld orders, RoomHelp help)
{
    public RoomSays Of(FacilityInstance room, RoomTurn turn);
    public bool TakesOverChangeover(FacilityInstance room, SchematicDefinition schematic);
    public bool NeedsChangeover(FacilityInstance room, SchematicDefinition schematic);
}

// Moved as they are, with their doc comments. Task 5 adds the reading.
internal sealed class RoomHelp(ContentCatalog catalog, WorldState state, StorageMath storages, EngineOrderWorld orders, RoomCall calls)
{
    public bool SomebodyMakes(FacilityInstance? waiting, ItemId item);
    public bool TakesOrderedWork(FacilityInstance room);
    public ExecutorId? WhoWillMakeIt(FacilityInstance room);
}
```

- [x] **Step 1: Write the failing tests** over `Collaborators` with no engine: one per turn, and one per line of a room that stood (spec, Decision 1). Flip Task 2's second world to `ACommandThatTouchesNeitherRoom_LeavesTheirReadingsAsTheTickDid`.
- [x] **Step 2: Move the help predicates to `RoomHelp`,** and `GoodsCannotGoHome` and `CallCannotLoad` to `RoomWaits`.
- [x] **Step 3: Write `Of`.** The part that is not a plain mapping:

```csharp
private RoomSays Stood(FacilityInstance room)
{
    if (room.SwitchOverRemaining > 0)
    {
        return new(RoomWait.ChangingOver);
    }

    if (room.PendingScrap > 0)
    {
        return new(GoodsCannotGoHome(room) ? RoomWait.StorageFull : RoomWait.GoodsLeaving);
    }

    if (resolve.CurrentOf(room) is { RunActive: true } or { RunAwaitingDeposit: true })
    {
        return Said(room);   // only after a command: in a tick a run in hand always has another turn
    }

    if (room.Batch is { } batch)
    {
        return new(CallCannotLoad(room, batch) && GoodsCannotGoHome(room) ? RoomWait.StorageFull : RoomWait.WaitingForDelivery);
    }

    var nothingToDoButLeave = room.Wait is RoomWait.NoOrders or RoomWait.OrdersHeld or RoomWait.NothingNeeded
        or RoomWait.NoOrderedWorkRule or RoomWait.GoodsLeaving;
    return nothingToDoButLeave && GoodsCannotGoHome(room) ? new(RoomWait.StorageFull) : Said(room);
}

private static RoomSays Said(FacilityInstance room) => new(room.Wait, room.Missing, room.SomebodyIsMakingIt);
```

- [x] **Step 4: The step says what it did.** `StepRoom`, `StartRun`, `WorkRun` and `PutDownScrap` answer a `RoomDid`, and `PutDown` keeps its bool. The production phase becomes `Read(executor, new RoomTurn.Stepped(StepRoom(executor)))`, before the utilization is recorded. `SetUp` only sets up, and `Call` reads the room before it.

```csharp
private void Read(FacilityInstance room, RoomTurn turn) => SetWait(room, _waits.Of(room, turn));
```

- [x] **Step 5: `ReadRooms` goes through the same two moments.**

```csharp
var firsts = RoomList.Of(State);
DecideCall(firsts, (room, decision) => room.Waiting = decision.Waiting, delivery: null);

var served = new HashSet<ExecutorId>();
DecideCall(
    firsts,
    (room, decision) =>
    {
        Read(room, new RoomTurn.Asked(decision, firsts.GetValueOrDefault(room.Id)));
        if (decision.Refusal == CallRefusal.None)
        {
            served.Add(room.Id);
        }
    },
    delivery: null);

foreach (var room in State.Vessel.Facilities)
{
    if (room.Built && IsRoom(room) && !served.Contains(room.Id))
    {
        Read(room, new RoomTurn.Stepped(RoomDid.Stood));
    }
}
```

- [x] **Step 6: Check.** `grep -c "SetWait(" src/Dimenship.Core/Simulation/SimulationEngine.Rooms.cs` answers 2, the definition and `Read`. Quick suites, `replay-diff`, Medium suite and its time, the 500-seed set.
- [x] **Step 7: Commit** `refactor: a room's wait is read in one place`. The body names the one reading that changes, while paused.

**Built otherwise than written:**
- `SetWait` is folded into `Read`, its one caller, so the engine has one method that writes a wait and none that is handed one. The grep above answers 0.
- `RoomHelp` takes the `Resolver` too, and `IsRoom` and `IsReactor` of a facility are asked of it, in place of one copy each in the engine and `EngineOrderWorld`.
- `RoomWaits.OnceCalled` is public, because the snapshot asks what a room reads once called with no turn to hand over.
- What is left of the three copies of "storage full if goods cannot go home, else goods leaving" is one method, `Clearing`.
- Checked beside the plan's list by tracing what every room said after every command and at every change between ticks, over the random part of seeds 1 to 100 on both vessels, before and after: 25,751 commands, no difference. Random play does not meet the one reading that changes, so only its own test shows it.

### Task 5: The kernel says what the help is, beside the old words

**Files:**
- Modify: `Simulation/RoomHelp.cs`, `RoomCall.cs` (`RoomReading`), `SnapshotBuilder.cs`, `WorldSnapshot.cs`, `SimulationEngine.Rooms.cs` (`RoomReadings`), `SimulationEngine.Hauls.cs`, `Presentation/WaitText.cs`
- Create: `tests/.../Simulation/RoomHelpTests.cs`
- Test: `tests/.../Orders/RandomPlayer.cs`

**Interfaces:**

```csharp
public enum HelpKind { Nobody, BeingMade, OnTheWay, StorageFull, Loop, Behind, Lacking, Locked }

/// Equal by what the lists hold, as SiteRun is, so two snapshots of one world stay equal as records.
public sealed record HelpReading(HelpKind Kind, IReadOnlyList<ExecutorId> Facilities, IReadOnlyList<ItemId> Items);

// RoomHelp
public IReadOnlyDictionary<ExecutorId, HelpReading> OfRooms(IReadOnlyDictionary<ExecutorId, RoomReading> readings);
public HelpReading OfOrder(ItemId item);

// The snapshot
RoomState.Help (HelpReading?), OrderReading.Help (HelpReading?)
```

A room's kind is the first line that fits. This is `WaitText`'s order today:

| | When | Answers |
| :-- | :--- | :--- |
| 1 | The room does not lack material, or its call will load now (`OnceCalled`) | null |
| 2 | Its program looked for several sources | `Nobody` if no help is coming, else `StorageFull` if the hold is full, else `OnTheWay` if any of them is going home, else `BeingMade` |
| 3 | `WhoWillMakeIt` names a factory | `Behind`, with that factory and no items |
| 4 | No help is coming | `Lacking` if a reactor with a line for it lacks material, else `Locked` if one is stopped by a locked recipe, else `Nobody` |
| 5 | No room and no passive source makes it, and some is going home | `StorageFull` if the hold is full, else `OnTheWay` |
| 6 | No room and no passive source makes it | What the reactors say (below), else `BeingMade` |
| 7 | No passive source, none in hand, and the room is stuck on a loop | `Loop`, its rooms in the sentence's order |
| 8 | None is going home or the hold is full, every maker reads `StorageFull`, and every passive source is stopped by a full storage | `StorageFull` |
| 9 | No passive source and none going home | What the reactors say, else `BeingMade` |
| 10 | Otherwise | `BeingMade` |

The reactors with a line for the item say nothing if one is making it. Otherwise it is `StorageFull` if all of them read so, else `Behind` with the first busy one and what they are making, else `Lacking` with the first short one and what they looked for, else nothing.

- [x] **Step 1: Write the failing tests** in `RoomHelpTests`, over a world built with `Collaborators`, one per row and per arm of the reactors' answer. The loop cases come from the hand-built tests of `WaitTextTests` (Task 6 has the list).
- [x] **Step 2: Split `OnItsWayToStorage`** into `IsGoingHome` (Scrap waiting, returns, unloadings, cargo and goods going home) and the runs in hand. Rows 5, 8 and 9 read the first, row 7 both.
- [x] **Step 3: Write `OfRooms`.** It runs once a snapshot, after `RoomReadings`, and takes those readings for two things: a reactor with an `OnceCalled` is read as that wait, and what a reactor looked for is its `Decision.Unmet`. Work out who makes what for the loop once for all rooms, and only when a room reaches row 7. `RoomReading.AnsweredBy` goes.
- [x] **Step 4: Write `OfOrder`,** which answers `Nobody`, `OnTheWay` or `BeingMade` and nothing else.
- [x] **Step 5: Word it beside the old words.** An internal `WaitText.FromHelp` words `RoomState.Help` and `OrderReading.Help`, with the sentences and subjects of today. Nothing on screen reads it yet. `Behind` with a facility and no items is `FACTORY ALPHA WILL MAKE THEM`, and with items it is `REACTORS ARE MAKING X FIRST`. A loop's subject is its first room that is not the waiting one. `MINING ONLY` and `NOTHING ABOARD MAKES IT` stay a question to the catalog under `Nobody`.
- [x] **Step 6: Compare the two.** `RandomPlayer` compares the sentence and its subject for every room, and the words of every undelivered order, after every tick and every accepted command. It counts each pair that differs instead of failing, and keeps the seed and tick of the first ten. Run it over the Medium seeds first, then the 500-seed set.
- [x] **Step 7: Account for every difference.** There were none to account for (below). Two are expected (spec, Decision 6), and only the second should change a sentence: a batch called and not yet running, and a room whose program takes no ordered work. For each kind of difference the commit gives a seed and tick, both sentences and which is right. **A difference that is neither is a fault in this task until shown otherwise.** If the old words turn out right, ask the owner before keeping the new ones.
- [x] **Step 8: Check.** Quick suites, `replay-diff`, Medium suite. Time the Medium suite with the comparison switched off.
- [x] **Step 9: Commit** `refactor: the kernel says what help a waiting room can expect`.

**Built otherwise than written:**
- The loop's search is a class of its own, `WaitingLoop`, over a graph of who waits on whom. `HelpReading` has a file of its own.
- Row 7 asks only for the loop. That no passive source makes the item and none is in hand is already what puts a room in the graph.
- `RoomReading.OnceCalled` is now set only for a reactor that lacked material when asked, so the snapshot and the help read one rule and neither repeats it.
- `RoomState.AnsweredBy` and `OrderReading.HelpComing` stay for the old words, filled from the new reading, until Task 6.
- The comparison is a test class, `WordsComparison`, off unless `DIMENSHIP_COMPARE_WORDS` is set. It counts by kind of difference, and also counts a room that lacks material and has no help read.
- Medium seeds, both vessels: 747,772 waits read both ways, none differ. With the comparison off the Medium suite takes 1 m 41 s.
- The 500-seed set, on a copy of this task's code: 68,216,639 waits read both ways, 32,549,559 on Stocked and 35,667,080 on Unfinished, 531 sessions each, and none differ. Neither of the two differences the spec expected was met in a sentence. The set failed on its ten known seeds and no other. It ended on 2026-12-24, after Task 6 was committed.

### Between Tasks 5 and 6: what was simpler

A review of the whole change found three pieces that did no work of their own. The interfaces in Tasks 3 to 5 above are as first built.

- `RoomTurn` and `RoomDid` are gone. Five of `RoomDid`'s six values were `RoomWait` values under other names. A room's step answers the wait it knows, or null when it did nothing, and `RoomWaits` has two methods, `Asked` and `Stood`.
- `DecideCall` answers the call as a list, in order, where it took two callbacks and the call queued closures. The snapshot after a command reads the call `ReadRooms` read the rooms by, so a command decides the call twice, not three or four times.
- `HelpReading` has no equality of its own. Nothing but its tests compared two.
- `Behind` was two things, told apart by an empty list. A factory that will come to it is `WillMake`.

### Task 6: The words only word it

**Files:**
- Modify: `Presentation/WaitText.cs`, `WorldSnapshot.cs`, `SnapshotBuilder.cs`, `StorageMath.cs`, `Presentation/OrderList.cs`, `RandomPlayer.cs`
- Test: `WaitTextTests.cs`, `RoomHelpTests.cs`, `UndeliveredOrderTests.cs`, `SnapshotBuilderTests.cs`
- Docs: `src/Dimenship.Core/CLAUDE.md`, `docs/known-issues.md`

- [x] **Step 1: `Reading` and `Undelivered` read the help,** through `FromHelp`, which takes their names. Delete from `WaitText`: its own `HelpKind` and `HelpReading`, `HelpForAnyOf`, `ReactorsFor`, `IsMaking`, `Lacking`, `FirstLacking`, `ReactorsLack`, `ReactorHelp`, `Help`, `RoomsMaking`, `GoingHome`, `InHand`, `HoldIsFull`, `Loop` and `Reach`. `Making` stays for `RoomReport` and `PassiveMakers` for the plan's warnings.
- [x] **Step 2: Drop the four fields:** `RoomState.SendingHome`, `RoomState.AnsweredBy`, `TaskInstanceState.GoingHome` and `OrderReading.HelpComing`. `StorageMath`'s list form of `SendingHome` goes with them if nothing else reads it. The form for one item stays, because need asks it.
- [x] **Step 3: Split the hand-built tests.** These write a snapshot and assert which help it shows, so the kind moves to `RoomHelpTests` over a world, and one words test per kind stays over a given `HelpReading`:

  `ARoomShortOfAMinedMaterial_ThatIsOnTheWay…`, `TwoRoomsWaitingOnEachOther_AreNamed`, `ARoomWaitingOnAWorkingMaker_IsNotInALoop`, `ARoomShortOfHydrogen_WhoseOnlyMakerIsStopped…`, `ARoomShortOfGoodsAlreadyTravellingHome…`, `ThreeRoomsWaitingInACircle…`, `ARoomWaitingBehindALoop…`, `TwoSeparateLoops…`, the three `ARunInHand_…`, `OnlyAReturnOrAnUnload…`, `GoodsOnTheWay_BesideARoomMakingMore…`, `StorageIsFull_IsNotSaid_WhileOneMakerCanWork`, `AMakerStoppedByAFullStorage…`, `TwoRoomsWaitingOnEachOther_EachNamesTheOther`.

  The tests that play an engine stay as they are and must pass untouched. No case is dropped: the commit lists each old test with where it went.
- [x] **Step 4: Remove the comparison** and the old words it read.
- [x] **Step 5: Rewrite the notes.** In `src/Dimenship.Core/CLAUDE.md`: the collaborators' row gains `RoomWaits` and `RoomHelp`; *Why a room is not working*, the `WaitText` bullet and the note on an accepted command become the rule and a pointer to the spec. In `docs/known-issues.md`, *Formulas written twice* loses whether help is coming, and the fit in a room if Task 3 left it one sum.
- [x] **Step 6: Check.** `git grep -nE "HelpComing|AnsweredBy|\.GoingHome|SendingHome" -- src` shows only `RoomSays`, `SomebodyMakes`' callers and `StorageMath`. Quick suites, `replay-diff`, Medium suite.
- [x] **Step 7: Commit** `refactor: the words of a wait only word the kernel's reading`.

**Built otherwise than written:**
- `FromHelp` did not take the old names: a room's half is `Lacking`, and an order's is `Undelivered`. `WaitText.For(RoomState, ...)`, which worded a room without its vessel, had only tests for readers and is gone.
- `StorageMath`'s list form of `SendingHome` is gone. Nothing else read it.
- Nothing in `WaitTextTests` played an engine and changed except one line, which filled the hold of a finished snapshot by hand.
- Run on the simplified code just before the copy was deleted, the comparison read 747,772 waits both ways over the Medium seeds and none differed. The 500-seed run of Task 5 is on a copy of that task's code, before the simplification. For the code after it there are these Medium seeds, the quick suites and `replay-diff`.
- From the start of the plan to here the code of `src` and `dimenship/scripts`, without comments and blanks, went from 41,584 lines to 41,487, and the tests' from 30,868 to 31,259.

Where each hand-built test went. The kinds are in `RoomHelpTests`, and every sentence and its subject is a case of `WhatARoomLacks_IsNamedWithItsHelp_AndWhatTheSentenceIsAbout`:

| Was in `WaitTextTests` | Its kind is now in |
| :--- | :--- |
| `ARoomShortOfComponents_NobodyIsMaking…`, `…_ThatAreBeingMade…`, `ARoomShortOfScrap…`, `ARoomShortOfAMinedMaterial_NobodyIsBringing…` | They asserted words only |
| `ARoomShortOfAMinedMaterial_ThatIsOnTheWay…`, `ARoomShortOfGoodsAlreadyTravellingHome…`, `OnlyAReturnOrAnUnload…` | `GoodsGoingHome_AreOnTheWay_AndAStandingTransferIsNotThat` |
| `TwoRoomsWaitingOnEachOther_AreNamed`, `…_EachNamesTheOther` | `TwoRoomsWaitingOnEachOther_AreALoop_TheWaitingOneLast` |
| `ThreeRoomsWaitingInACircle…` | `ThreeRoomsWaitingInACircle_AreNamedInTheOrderTheRoomReachesThem` |
| `ARoomWaitingBehindALoop…` | `ARoomBehindALoop_IsToldTheLoop_AndIsNotOnIt` |
| `TwoSeparateLoops…` | The same name |
| `ARoomWaitingOnAWorkingMaker…`, `ARunInHand_OfWhateverOrder…`, `ARunInHand_OfNoOrdersJob…` | `AMakerThatWorks_ARunInHand_OrGoodsGoingHome_BreakALoop` |
| `ARunInHand_WithNobodyElseMakingIt…` | `AnUnfinishedRunOfACancelledOrder_ReadsBeingMade_NotOnTheWay` |
| `ARoomShortOfHydrogen…`, `AMakerStoppedByAFullStorage…` | `AGatheredMaterial_IsBeingMade_UntilItsSourceHasNowhereToPutIt` |
| `StorageIsFull_IsNotSaid…`, `GoodsOnTheWay_BesideARoomMakingMore…` | `StorageIsFull_IsSaid_OnlyWhenNoMakerCanWork` |

### Task 7: The long checks

- [x] **Step 1:** `tools/replay-diff.sh <master before Task 1>`, with no switches. Run on cf2dfd0 against 425d1a5: 20 identical, 0 differ.
- [x] **Step 2:** The kernel's Slow tests, 2,000 seeds on both vessels, `NothingSaidMissingArrives` included. Run on cf2dfd0, a hundred seeds at a time, and ended 2026-12-24: 1,957 of 2,000 sessions pass on Stocked and 1,992 on Unfinished. The 51 that fail are sorted below.
- [x] **Step 3:** Set this plan to Built and the spec to Built, with what ran and what did not. Close #103. The ten seeds that failed before this work (*The 500-seed set*, below) do not keep it open: they are left to #116 (the owner, 2026-12-23). A seed that fails and is not one of them is played on 425d1a5 first. Closed 2026-12-24 with 41 more failing, all as old: the owner had the 27 that never finish added to #116 and the other 14 filed as #117, #118 and #119.

  Run on the merge with master (bb0febd, 2026-12-24): the quick and Medium tests of every suite and the Slow tests of `Dimenship.Replay.Tests` and `Dimenship.ShellModel.Tests` pass, and `replay-diff` against d5a60a8, the master merged in, reads 20 identical. The autopilot played the demo through in Godot, unexported, at 1280x720, and its report is master's own line for line: beats 3 and 8 run 0:10 and 0:07 over target on both. The kernel's 2,000 seeds were not run again on the merge.

## The 500-seed set

`RandomPlay_FirstFiveHundred_AndEverySeedThatEverFailed` is `[Explicit]` and about an hour a run by its own note. Name it to run it:

```bash
dotnet test tests/Dimenship.Core.Tests -c Release --filter "FullyQualifiedName~RandomPlay_FirstFiveHundred"
```

Run it once each for Tasks 3 and 4 and once for Task 5 with the comparison on. The Medium suite comes first each time, because most faults show there in two minutes.

**It does not pass on the code this plan started from.** Nine Stocked seeds never finish their orders: 72, 78, 112, 123, 138, 215, 366, 386 and 487. They were met in Task 3's run and fail on c9b3fca, before Task 3, too; the five whose reports are printed in full match line by line. One Unfinished seed never finishes either: 8, which `docs/known-issues.md` expects, with the same report on c9b3fca. The set is held to that: these ten, and no other. #116 is the ticket for the nine.

Run on Task 4's code (8f23384), it fails on exactly those ten. On Stocked its finishing ticks and its counts of every remedy are those of Task 3's run. The Unfinished half of Task 3's run was stopped before it finished, as this one covers its code.

**Above 500, 41 more sessions fail, and they are as old.** The 2,000-seed run of Task 7 fails on the ten above and on these. Each was played on 425d1a5, before Task 1, and fails there with the same report, line for line:

| What the session reports | Stocked | Unfinished |
| :--- | :--- | :--- |
| Orders never finish, and two factories wait for Components or Robot Modules while the reactors have nothing to do | 565, 606, 678, 966, 1090, 1158, 1174, 1283, 1306, 1312, 1346, 1466, 1773, 1786, 1804, 1860, 1884, 1956, 1972 | none |
| Orders never finish, and a factory waits for Technical Materials | 741, 822, 835, 1849 | 966, 1517, 1589, 1749 |
| A reactor says nobody is making Matter Mix, and 500 kg of it then arrives (`NothingSaidMissingArrives`) | 693, 910, 1177, 1301, 1363, 1390, 1460, 1530, 1690, 1969 | 1390 |
| A factory says nobody is making its Technical Materials, and the simulated player finds help coming, for 3 ticks | none | 1105, 1478 |
| A factory calls a batch of Components for a need already covered | 1966 | none |

The first two rows are sorted by what the rooms lack at the end, and look like the two stalls of #116. None of them was traced further. #116 does not cover the other three, which are #117, #118 and #119 in that order.

**A reactor says nobody is making Matter Mix as it arrives.** Only 693 was traced. At tick 4124 a launch pad's program starts to unload Matter Mix, and Reactor Beta still reads `NEEDS 245 kg MATTER MIX: MINING ONLY` for that one tick; at 4125 it reads `ON THE WAY`. The rooms are read before the pads' programs run in the same tick.

**The last two rows were not traced.** In 1105 (tick 58) and 1478 (tick 715) the only reactor is running out a changeover of a cancelled order. By the code the factory is right and the simulated player's check is not (#118). In 1966 (tick 52,987) Factory Beta calls one batch for a need of -549, and which side is wrong is not known (#119).

**All of it is fixed since (2026-12-24).** The rows above are kept as they were found.

- **The 37 that never finish** (#116) were the simulated player's fault, and nothing under `src/` changed for them. In 26
  it took an idle third factory for help and never broke a ring of two. In eleven the open orders take more metal than
  storage can hold, and it did not give a reactor a program that makes Technical Materials first, which is the known
  answer. One of those, 1849, then ejected bulkheads that its own program made again.
- **The Matter Mix row** (#117) was the kernel's: cargo a pad's program is about to unload now counts as coming.
- **1105 and 1478** (#118) were the kernel's too, against what is said above: a changeover left by a cancel covered what
  the reactor lacked.
- **1966** (#119) was the check's: it did not know the need as it stood when the room was asked.

## Left out

- Two rooms promising each other the same part is #114. Task 2 pins it.
- `Status` and `BlockReason` of a room stay until the save version next moves (spec, Decision 8).
