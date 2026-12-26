# A Room's Wait Is Read in One Place: Design

Date: 2026-12-23
Status: Approved by the owner, 2026-12-23. Issue #103. Built 2026-12-24 by `docs/superpowers/plans/2026-12-23-one-reading-of-a-rooms-wait.md`.
Refactors what `2026-12-16-room-programs-design.md` (Decisions 2, 6 and 10), `2026-12-18-reactor-program-design.md`
(Decision 6) and `2026-12-18-facility-programs-design.md` (Decision 10) built. It changes none of their rules.

## Goal

Why a room is not working is worked out once, in the kernel. The tick, the reading after a command and the words on the
screen all use that one answer. A new wait, a new way goods leave or a new kind of help is then one edit.

No room does anything different. The save keeps its version, and `tools/replay-diff.sh master` reports no difference
with no switches.

## Source material

- Issue #103, and finding S1 of `docs/reviews/2026-12-23-code-structure-review.md` (on branch
  `claude/kind-lovelace-vyhvwd` until it is merged).
- `src/Dimenship.Core/Simulation/SimulationEngine.Rooms.cs`, `RoomCall.cs`, `Needs.cs`, `SnapshotBuilder.cs`,
  `SimulationEngine.Hauls.cs` and `Presentation/WaitText.cs`, at 425d1a5.
- Probes written for this spec and run in a throwaway copy of the code. They are not in the repository. The figures
  are in the next section.

Everything below is the designer's call. The last section lists the calls the owner should check.

## What the code does today, measured

Random play, both vessels, random part only. The first four rows sampled every 40th tick of 16 sessions a vessel (4,800
worlds). The tally row checked every tick, and the words row every fifth tick, of 30 sessions on Stocked and 31 on
Unfinished.

| Question | Found |
| :--- | :--- |
| Does reading the world again after a tick give the wait the tick gave? | **No.** Of 11,704 room readings, 117 named another wait and 378 another amount |
| Is the saved wait needed to fill the utilization window after a load? | **No.** With every wait wiped, the next tick left the same world, time shares included, in all 4,800 |
| Can the wait be worked out again on load? | **No.** In 926 room readings a run was in hand, and nothing else in the state says what the room reads |
| Did random play meet a room that says help is coming only because another room says the same? | No, though 2 readings were a tick behind. A constructed world does (below) |
| Does the forecast's tally say what the call then does? | **Yes, every time**: 2,583 calls, 774,538 refusals and 54 deliveries |
| Do the words' copies of the kernel's help agree with it? | **Not always.** 2,831 of 1,024,800 "in hand" answers differ, and 1 of 118,481 "somebody has it in work" |

Three worlds built by hand:

- **A command changes a reading it has nothing to do with.** Alpha's changeover goes on after its batch was let go (set
  by hand in the probe), and no rule loads its job. Beta needs Components, which Alpha's program has a line for. Beta
  reads `NOBODY IS MAKING THEM`. Ejecting a little metal while paused turns it to `BEING MADE`, and the next tick turns
  it back. This is the drift the ticket describes, still there. The tick lets Beta read Alpha's refusal, and `ReadRooms`
  has already covered it with `CHANGING OVER`.
- **The saved wait does reach the next tick.** Alpha waits for parts that only a stuck Beta has a line for. With the
  waits wiped, Alpha says `BEING MADE` for one tick, because Alpha is asked first and reads what Beta said last.
- **Two factories promise each other the same parts.** Both run `job = Components, 2`, then `job = Robot Modules, 2`,
  so the second line always wins and both lack Components. Each has a line for Components and neither counts as stuck,
  so both read `NEEDS 32 COMPONENTS · BEING MADE`. They still did after 20,001 ticks, with nobody making any.
  Decision 9 says what to do about it.

## What the ticket has to change

| The ticket says | This spec says | Why |
| :--- | :--- | :--- |
| One function answers from the state and a tally | From the state and **what the room did this turn** | A run that finished this tick leaves no trace in the state, and the tick must still say it worked |
| The tick calls it once it has acted | At two moments: when a room is asked, and after its step | Rooms asked later read what the earlier ones said |
| `Wait` stays saved if the utilization window needs it | It stays saved, for two other reasons | Decision 5 |
| Seven snapshot fields fold in | Four do | Three have readers that are not the words (Decision 7) |
| `replay-diff` guards it | It guards the kernel, and **no sentence** | The replay's report never reads `WaitText`. Words need their own check |

## Approaches

| Approach | For | Against |
| :--- | :--- | :--- |
| **One reading, told what the room did (chosen)** | One place, and no behaviour moves | The step has to say what it did |
| Read everything from the state when a snapshot is built | Simplest, and nothing is saved | Changes 495 of the 11,704 readings above and the time shares. Cannot tell no power from working |
| Imitate the tick on a copy of the world after a command | No second code path at all | A world copy per press, and the reading would show the tick's moves before they happen |
| Keep the three and add tests | Cheapest | It is what is done today, and the drift above got past it |

## Decisions

### 1. One function reads a room's wait, from the room and its turn

`RoomWaits` is a new internal collaborator beside `RoomCall`: stateless, over the catalog and the state, never handed
the engine. `RoomWaits.Of(room, turn)` answers the wait, what is missing and whether help is coming. It changes nothing.

A **turn** is what happened to the room:

| Turn | Who gives it | It reads |
| :--- | :--- | :--- |
| Asked, and called | The call, before it sets the room up; the reading after a command | `ChangingOver` or `WaitingForDelivery`, as the call will leave it |
| Asked, and refused | The same two | By the refusal, as `SayWhy` does today |
| Re-tooled | The step | `ChangingOver`, on the tick it ends too |
| Put its Scrap down | The step | `GoodsLeaving` |
| Worked, or put its output down | The step | `None` |
| Had no power | The step | `NoPower` |
| Could not put its output down | The step | `StorageFull` |
| Stood | The step, and the reading after a command | See below |

A room that **stood** is read in this order:

1. A changeover under way: `ChangingOver`.
2. Scrap waiting: `StorageFull` if goods in the room cannot go home, else `GoodsLeaving`.
3. A run in hand: what it last said. Only a command meets this, because in a tick a run in hand always has another turn.
4. A batch: `StorageFull` if its call cannot load and goods cannot go home, else `WaitingForDelivery`.
5. No batch: what the call said, except that `NoOrders`, `NothingNeeded`, `OrdersHeld`, `NoOrderedWorkRule` and
   `GoodsLeaving` become `StorageFull` if goods cannot go home now. A `StorageFull` the call said stands for the tick.

One method writes the answer to the room. It is `SetWait`'s one caller, and is itself called from the call, the end of
`StepRoom` and `ReadRooms`.

### 2. The step says what it did, and nothing else

`StepRoom` keeps every action and answers a turn. `WorkRun`, `PutDown`, `PutDownScrap` and `SetUp` lose their `SetWait`
calls. The step no longer names a wait.

*Built otherwise (2026-12-23):* what the step did turned out to be a wait under another name in five cases of six, so
the step answers the wait it knows, or null when it did nothing. It still writes none.

### 3. The reading after a command goes through the tick's two moments

`ReadRooms` settles the waiting jobs as it does now. Then it asks every empty room in the call's order, and after that
reads as having stood every room the call would not serve. That is the order the tick uses, so it holds no branch of its
own. A room the call would serve keeps what it was told when asked: its call may give up a changeover that still stands
in the state (`AChangeoverTheCallWillAbandon_ReadsAsTheCallLeavesIt_WhilePaused`).

This fixes the first world above: Beta reads Alpha's refusal before the changeover covers it. It is the one reading this
change is meant to alter, and only while the game is paused. It gets a test.

### 4. The call is decided whole, and then made

Today the call decides and acts room by room, while the forecast decides against a tally of what the call would have
taken. They are two sums that must agree, and one test watches them.

`CallBatches` will run the forecast's walk to get every room's decision and every delivery's amount, and then make them
in the same order. The tally becomes the only sum. Random play found no case where the two differ, but a world built by hand while planning
did: two orders sending goods to one place in one tick. The tally counts what leaves the hold and not what is bound for
each storage, so with room for 800 components it would send 1,600. It must count both.

Two details:

- **What is missing moves into the decision.** `RoomDecision` carries the first input short and by how much, worked out
  by `RoomCall.Decide` where the free stock is already known. No tally reaches the reading.
- **Whether help is coming is still read as the calls are made**, not as they are decided. A factory asked after a
  reactor must see the batch that reactor has just called.

### 5. `Wait`, `Missing` and `SomebodyIsMakingIt` stay in the save

There are two reasons, and neither is the utilization window:

- **A run in hand cannot be read back.** Whether it had power is the last tick's grant, and nothing else keeps it. A
  game loaded while paused could not tell a room that works from one that stands without power.
- **Rooms read what others last said.** A room is no help while it is stuck, and the call asks rooms one at a time. A
  load without the waits would say a different thing for one tick, and the save's promise is byte for byte.

So the last thing a room said is an input to the reading in three places, each named in `RoomWaits`' doc comment: a run
in hand read after a command, an empty room read after transport, and whether another room is stuck. It is never an
input to what a room does. `RoomTests.WhatARoomSays_ChangesNothingTheRoomsDo` holds that for the help and for
the wait.

### 6. The kernel says what the help is

`RoomHelp` is a second collaborator. It takes over `SomebodyMakes`, `OnItsWayToStorage`, `WouldMake`, `IsStuck` and
`WhoWillMakeIt` from the engine, and the private half of `WaitText`. It answers a `HelpReading`: a kind, the facilities
it names, the items it names.

| Kind | Names | Said today as |
| :--- | :--- | :--- |
| `Nobody` | nothing | `NOBODY IS MAKING THEM`, `MINING ONLY`, `NOTHING ABOARD MAKES IT` |
| `BeingMade` | nothing | `BEING MADE` |
| `OnTheWay` | nothing | `ON THE WAY` |
| `StorageFull` | the main hold | `STORAGE IS FULL` |
| `Loop` | its rooms, in the order the sentence names them | `A AND B ARE WAITING ON EACH OTHER` |
| `Behind` | who will get to it, and what they make first | `REACTORS ARE MAKING X FIRST`, `FACTORY ALPHA WILL MAKE THEM` |
| `Lacking` | the first reactor short of a source, and the sources | `REACTORS NEED X OR Y` |
| `Locked` | the first reactor stopped | `REACTORS ARE STOPPED BY A LOCKED RECIPE` |

- **The order the kinds are tried in is `WaitText`'s order today**, moved and not redesigned.
- **It is worked out when a snapshot is built and never saved**, as `AnsweredBy` is now.
- **`SomebodyIsMakingIt` stays the one answer to whether help is coming.** The kind only says how. `Nobody` and `Locked`
  go with false, `Lacking` with either, and the rest with true. If the flag is true and no kind fits, it is `BeingMade`,
  as now.
- **The kernel learns the loop.** The words' algorithm moves whole. It is a reading: no room acts on it.
- **Which of `MINING ONLY` and `NOTHING ABOARD MAKES IT` a room says stays with the words.** It is a question to the
  catalog, not to the vessel.
- **An order waiting on its delivery gets a `HelpReading` too**, in place of `HelpComing`, but only ever `Nobody`,
  `OnTheWay` or `BeingMade`. Those are the three it words today, and more would be new sentences.

Where the words' copy and the kernel disagree today, the kernel's definition is the one kept:

- The words count a batch called and not yet running as "in hand", and the kernel does not. No sentence should change.
  The words use "in hand" only to rule out a loop, and a room with a batch lacks nothing, so it is on no loop.
- The words count a room as a maker though its program takes no ordered work. The kernel does not. A sentence that named
  such a room was wrong.

### 7. Four snapshot fields go

| Field | Read by, besides the words | |
| :--- | :--- | :--- |
| `RoomState.SendingHome` | nobody | Goes |
| `RoomState.AnsweredBy` | nobody | Goes, into `Behind` |
| `TaskInstanceState.GoingHome` | nobody | Goes |
| `OrderReading.HelpComing` | nobody | Goes, replaced by `Help` |
| `RoomState.Kits` | `RoomReport`, `ConstructionProgress` | Stays |
| `RoomState.AnyOf` | `OrderList`, `ExecutorCard` | Stays |
| `OrderReading.Delivering` | `OrderList`, `ConstructionProgress` | Stays |

`RoomState.Help` is added, null unless the room lacks material. A reactor whose source landed after it was asked still
reads as its call will leave it (`RoomReading.OnceCalled`), and that answer now comes from `RoomWaits` too.

### 8. Lines and passive sources keep their own words

A transport line reads a frozen belt, and a passive source its one standing order. Neither has a program, a call or a
batch, so nothing in `RoomWaits` would apply. `ExecutorStatus` and `PostponeReason` stay for them.

For a **room**, `Status` and `BlockReason` are written, saved and shown to nobody: every reader asks for the room's wait
first. They stay for now, written from the wait in the one place, because dropping them moves the save version. They
should go the next time it moves for another reason.

### 9. Two factories promising each other is a separate change

`BEING MADE` with nobody making anything is wrong for the player, but it is today's rule and not a fault of the copies.
Facility programs Decision 10 keeps `NOBODY IS MAKING THEM` for a part no other factory's program has a line for, and
here one has. Changing that changes what rooms say in play, which this change promises not to do.

This spec pins it with a test in `KnownStallTests` and an entry in `docs/known-issues.md`. Ticket #114
settles the rule. The likely one: a room counts as help only if something that is not itself waiting stands behind it.
With all the help in one class, that is one edit.

**Settled 2026-12-26 (the owner, #114), by that rule.** An empty room that waits for material is help only when that
material is coming, and not from a room that waits on it, however long the round (`RoomHelp.WouldMake`). Both then say
`NOBODY IS MAKING THEM`. Naming them as a loop was the other choice, and was not taken: `ARE WAITING ON EACH OTHER` is for
ordered jobs, which the player can move or cancel, and here only a program can end the wait. For the same reason a factory
whose program takes no queued work is told only `RUN A PROGRAM THAT MAKES IT`. A room with a batch in hand still counts by its
lines, and so does an ordered job in a room that waits, as before. Nothing any room does has changed.

## Order of work

#104 (one descriptor per wait) goes first (the owner, 2026-12-23). It turns `IsStuck` and the plain words into a table
that this change then moves once and not twice.

Each step is a commit that passes its checks alone.

| Step | What | Its check |
| :--- | :--- | :--- |
| 1 | Tests for the three worlds above, as they read today | They pass on `master` |
| 2 | Decide the call whole, then make it (Decision 4) | `replay-diff`, and the 500-seed set |
| 3 | `RoomWaits`, turns, and `ReadRooms` through the two moments (Decisions 1 to 3) | `replay-diff`. The first world's test flips, as meant |
| 4 | `RoomHelp` in the kernel, beside the words as they are | Random play compares the old sentence with the new after every tick and every command |
| 5 | `WaitText` words the reading. Its copy, the four fields and the comparison go | The quick and Medium suites |

Step 4 is the check on the words that `replay-diff` cannot give. Every sentence that differs is written down in the
commit with which one is right. The two differences in Decision 6 are the ones expected.

About twenty tests in `WaitTextTests` build a snapshot by hand and assert which help it shows. They split: which help is
a kernel test over a world, and the sentence is a words test over a given `HelpReading`.

## Documents and saves

- `src/Dimenship.Core/CLAUDE.md`: *Why a room is not working*, the `WaitText` bullet, and the note that an accepted
  command leaves a fresh snapshot are rewritten shorter, as the rule and a pointer here.
- `docs/known-issues.md`: whether help is coming comes off *Formulas written twice*, and Decision 9's entry goes in.
- No save version, no content and no demo checkpoint changes.

## Non-goals

- Any change to what a room calls, makes, sends home or waits for.
- New sentences, icons or colours.
- Joining `RoomWait` with `ExecutorStatus` and `PostponeReason`.

## Done when

- One method writes a room's wait (`Read`, which took in `SetWait`), and `ReadRooms` names no wait.
- `CallTally` is the only sum of what a call takes. The comments naming one test as the guard against drift are gone,
  and that test still passes.
- For a wait, `WaitText` reads no executor but the waiting room and the ones the kernel's reading names. A plan's
  warnings still read the passive sources, which are no part of a wait.
- `tools/replay-diff.sh master` reports no difference, with no switches.
- The 2,000-seed random play passes on both vessels, `NothingSaidMissingArrives` included. **Not met:** 51 of the 4,000
  sessions fail, 11 of them on `NothingSaidMissingArrives`. All 51 fail on the code from before this work too, with the
  same reports. The plan lists them (*The 500-seed set*), and #116 to #119 are their
  tickets.
- The comparison in step 4 has run over the 500-seed set, and every difference is accounted for.

## Left to the builder

- Names, and whether a turn is an enum beside the decision or a small record.
- Whether `RoomWaits` and `RoomHelp` are two classes or one. They are two here because the snapshot needs only the
  second.

## What the owner was asked to check

The owner answered 3 and 4 directly on 2026-12-23. 1 and 2 stand with the spec's approval.

1. **The wait stays saved** (Decision 5). The save version does not move.
2. **Lines and passive sources stay as they are** (Decision 8).
3. **Two factories promising each other has its own ticket, #114** (Decision 9), so the false `BEING MADE`
   stays in the game until then.
4. **#104 before this one.**
