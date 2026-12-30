# The simplification round's ledger, sorted

Status: Agreed and done, 2026-12-30, with the answers recommended below. Step L1 of `docs/superpowers/plans/2026-12-28-simplification-round.md`. The issues are
#163 to #170, and the three commits are `3ec6c5b1`, `d685d720` and `1f5c0e22`.

The ledger (`2026-12-28-simplification-round-ledger.md`) has 281 entries. 47 were done or mended on the way. This sorts the 234 that are open, each once.
A number is the ledger's section and the entry's place in it, counting every entry: 14.1 is the first of section 14. X.2 is the second of the last section.

| Where it goes | Entries |
| :--- | ---: |
| Three small commits that change no behaviour | 67 |
| Eight new issues, for the faults and for rules no test reaches | 51 |
| Issue #159, which is open already | 6 |
| Step L2, the tests' helpers | 5 |
| Settled by an answer (below) | 3 |
| Declined | 102 |

How it was checked: every entry was read again, and each file and member it names is still there. The faults and the untrue comments were looked up in the code of
`4b18eb86`, and all of them still stand but one comment. One fault, 18.1, was tried in a throwaway program. Nothing else was run, and line counts are the ledger's own estimates.

Five things came out differently from what the ledger says:

- **18.1 can happen in the demo's first program lesson.** With UNLOAD already in the rule and the IF put under it, dragging UNLOAD into the IF throws a `NullReferenceException`, and the drop is refused. The other way round, with the IF first, it works.
- **5.1 is seen, and no longer only read.** The listings of the running game, taken for wave 3, have `MISSION DOCK · UNCONFIGURED` on a Launch Pad's card.
- **6.10 needs no answer.** The notes of the content pipeline keep a scenario's intro on purpose, for a guided scenario a later design may want.
- **14.16 is wrong about one member.** `BotState.Serial` is read by a test (`BotNameTests.cs:66`), which can ask the state instead.
- **5.10 has two untrue comments left, and not three.** The one on `ComputingCard.Refresh` has been written again since.

## Three questions, answered

The owner took each recommendation (2026-12-30).

1. **Where does a new `PostponeReason` go?** (13.1) The enum says that adding one means placing it by its priority. The kernel's notes say it is appended, never inserted. *Recommended:* the enum is right. Its order is the priority, and a
   save holds a reason by its name, so putting one in the middle breaks no save. The notes are put right in the first commit.
2. **Is a sorted list of the vessel's materials coming back?** (14.13) `ItemTiers` sorts them, and since the materials strip went only its tests ask it, but for one small question. *Recommended:* it goes, some 125 lines and 90 of tests. The design documents plan no such list, and git keeps the code.
3. **When two machines of one type differ, which one's full run does a program show?** (18.2) A program is for all of them, and today its hint reads the content and not the machine. *Recommended:* decide it with the facility upgrades, which are not built. Until then every machine of a type is alike, and
   both answers are the same.

## Three commits that change no behaviour

The plan said one commit. They are three, since the first changes no code, the second only takes away, and each can be checked for what it is.

### 1. The notes say what is so (40)

Done in `3ec6c5b1`: 40 files, 105 lines in and 96 out. One of the forty, 8.1, had been put right on the way.

Sentences in comments and notes that are no longer true. This is not the sweep of old comments that `CLAUDE.md` forbids: that rule is about how a comment tells its story, and each of these misleads.

- **Kernel (24):** 8.1 to 8.5, 9.1 to 9.4, 11.1, 11.2, 11.4, 11.5, 12.2, 12.3, 13.2 to 13.7 and 14.3 to 14.5.
- **Shell and its models (9):** 15.2 to 15.5, 16.1, 18.3 to 18.5 and 19.1.
- **Godot project (5):** 5.10, 6.14, and 25.2 to 25.4.
- **Notes (2):** 6.9 (`ImplicitUsings` is not on in the Godot project) and 26.8 (`RecipeLoss.EachRun` is `FullRun`).

### 2. What only tests read goes (9)

Done in `d685d720`: 52 files, 174 lines in and 968 out, of which 428 fewer are the game's and 366 the tests'.

Some 200 lines, by the ledger's estimates where it has one, and the tests that hold them. With question 2 it is 125 more, and `ItemTiers` goes with them.

| Entry | What goes |
| :--- | :--- |
| 12.8 | `StorageMath.Pending` and the two members behind it, about 60 lines |
| 14.14 | `RecipeOrder`, but for `Begun`, which `BotOrder` takes: about 60 lines |
| 14.16, 12.7 | The snapshot's members that no screen asks for. With the rate of a stock goes a sum over every item on every tick |
| 14.15 | `BotOrder.Repair`, to the tests that use it |
| 13.10 | `OperationalClock.Flow` and `TimeFlow`: nobody writes it and it is not saved |
| 5.8 | `GraphGeometry.CellRect` and `GraphGrid.ContentSize` |
| 15.7 | The glass's `drop`, which is always 0 |
| 17.2 | `SimulationComposer.Readout`, a sentence that no screen shows |

### 3. Rules that are still written more than once (18)

Done in `1f5c0e22`: 75 files, 279 lines in and 343 out. The launch pads' home is `LaunchPads`. One of the three labels of 21.3 stays as it was: it has no style of its own, and the factory asks for one.

Some 100 lines. Most were left only because the callers belonged to another component, and all of those are done now. The Godot ones need the look at the running game that each component had.

| Entry | What it does |
| :--- | :--- |
| 8.6 | An item's label, or its id, is asked in one place and not five |
| 9.5 | One constant for a thousand milli-ticks, for five |
| 11.7 | A new bot's order is checked once and not twice: 12 lines |
| 14.11 | The order book says where an order stands: 12 lines |
| 12.6, 13.9 | The engine and its order world find a facility by the resolver |
| 18.7 | What a reason alone means is one question, for three copies |
| 16.2 | The vessel's launch pads have a small home of their own. Today six files that have no monitor ask its model for them, and one of them is asked back |
| 23.3 | The mission scene asks for each bot of a crew in one way |
| 3.10 | The harness's controllers read the first pad off the snapshot: 9 lines |
| 26.7 | One bar of a share, for three: 12 lines |
| 6.7 | A panel's title is said once |
| 21.6 | The spacing that the theme gives already is not set again: 22 lines. The other places stay |
| 21.3 | The last three labels that wrap by hand |
| 21.9 | A corner of the palette's entries that is always empty |
| 5.11, 8.9 | A number and a helper that have a name already |
| 6.11 | `ClearParkedSession` is `ClearParkedWorld`, which is what it does |

## Eight issues

In the order they are best fixed.

1. #163: **A step can be dropped into an `if` below it** (18.1, 21.1, 21.2). Dragging a step down into an `if` in the same list throws and is refused where nothing stands below that `if`, and is judged by the wrong list where another one does. Beside it: a recipe that unlocks while a number is typed can throw, and Tab can leave the bots' stage from the wrong box.
2. #164: **The settings keep what a slider set, and the shell writes and rebuilds only what changed** (6.1 to 6.4). With MUSIC VOLUME at 30%, pressing SOUND EFFECTS puts the music back, on disk too. The interface scale goes the same way. Beside it: a vessel that has faulted can still be
   stepped, the layout is written on every click on a card, and the attention button builds the graph afresh.
3. #165: **The screens' words and colours are what they mean** (5.1, 14.2, 17.1, 20.1, 23.1, 24.2). A Launch Pad at rest calls itself MISSION DOCK, a focused button is whiter than the palette, a bot at a factory is called AWAY, a bot on its way home reads WAITING, a pad has two rules for its name, and on a very low feed the evidence bot is drawn over its own locator.
4. #166: **A facility's queue is listed in the order it is served** (14.1). A program's task can be listed last and served first. The kernel's own order goes on the snapshot.
5. #167: **A mistake in a content or art file is refused in words, at its own place** (2.2, 4.1 to 4.4, 7.1 to 7.11, 23.2). Seventeen, all of them met only by who writes the files: an empty entry throws, an error names its neighbour, a field given twice loses one, a slip in a drawing hangs the game.
   4.4, a division by zero in some layouts, has to be traced first.
6. #168: **What the player must see is decided where a test reaches it** (6.5, 6.6, 21.8, 26.9). What needs attention, how the clock runs, what the program editor says and what the Energy Budget lists are rules in Godot code. An enhancement, and more lines, not fewer.
7. #169: **The replay harness refuses a broken script in words, and writes one report on every machine** (3.1 to 3.5).
8. #170: **A damaged save is refused in words** (1.1 to 1.7, 1.12, 2.1, 10.2, 12.1). No game writes such a save. It would wait with #87, saving and loading from the shell, which is parked. Finding a facility, a storage or a line by its id (1.7, 10.2) comes free with it.

**Before the London meeting** three of these faults are worth doing, and no more: 6.1, 18.1 and 5.1. That is a step of its own, for the owner to ask for. They are small, and a presenter can meet each: the drag comes up in the demo's first program lesson as soon as UNLOAD is put down before the IF, and a pad's card is on the base graph whenever no craft is out.
Done on 2026-12-30: 6.1 in `5ca2b3e4`, 18.1 in `0e017c2d` and 5.1 in `06e4a62c`. The other faults of issues #163, #164 and #165 stand.

## Already placed

- **Issue #159:** 22.2 and 26.1 to 26.5.
- **Step L2, the tests' helpers:** 2.8 (21 attributes go once three tests write a program as the save does), 2.9, 3.9, 10.3 and X.2. All five are done. What that pass left is section 27 of the ledger, which came
  after this sorting. Its first two entries, the sums that random play still takes from the kernel, are for when the `Medium` tests run again, which is what would show that sums of its own agree.

## Declined (102)

One reason a group, and more where an entry has its own. Declined means closed: an entry comes back when its reason goes, such as a measured cost.

**The work is unmeasured, and doing less of it would be more to read** (22)

- 4.7: a posed rig looks its parts up by name on every draw
- 4.8: the laser trace measures the whole drawing each time it is asked
- 9.8: a circling bot's target speed is worked out three times
- 10.4: a plan hands the stock out again for each question
- 10.5: the first job of every room is found to learn that of one
- 13.13: enrolling asks two questions for each storage and kind of bot on every tick
- 14.9: an unbuilt slot's card words a whole quote
- 14.10: one order's status is found by making every order's row
- 15.9: the covert stage poses everybody twice a frame while the camera moves
- 15.13: posing the covert trip leaves garbage on every frame
- 17.3: a bot's build is read several times for one drawing of the launch screen
- 17.4: the key of a simulated trip is worked out on every reading
- 17.5: a bot's record adds up all its trips on every snapshot
- 18.9: a room's whole reading is made for one path
- 20.7: a pad's card works a trip's cargo out twice
- 20.8: the start screen's sky makes its parameters' names on every frame
- 21.12: the bots' stage is laid out whole on every snapshot
- 23.6: posing the evidence bot and the cleaner makes dictionaries on every frame
- 24.3: a landed trip's report is worded again on every snapshot
- 25.5: the shell's facts are worked out on every frame of every beat
- 25.9: the briefing's checklist asks for hints it never shows
- 26.13: a pad's program is worded again on every snapshot

**It would save no line, or be longer than what it replaces** (26)

- 3.8: "the events since I last looked" is worked out three times
- 7.14: `Link` is handed the thirteen files one by one: thirty lines fewer, but reading and linking are two phases on purpose
- 7.15: a frame and a fitting read six fields the same way
- 10.7: a plan's estimate is its job's again
- 11.8: a run is begun alike by two methods
- 13.8: how many lots a job has left is asked of `RoomList`
- 15.8: "how far through its span, eased" is written in the covert stage too
- 15.10: the settings' reader and the layout's are alike: a dozen lines, for a file with two type parameters
- 15.11: what comes every so often is worked out twice
- 15.15: eighteen public names are used in their own file alone
- 17.6: a known length is written as a range of three equal ones
- 18.11: `SimulationOpen` is always `Simulating.Running`
- 18.13: `Edit` and `Clone` both copy a program and open the copy
- 19.2: `unload this` is looked for in a rule made up for it: one line, for a new method in the kernel
- 19.6: the count of the demo's beats makes a list each time
- 19.7: the miners' programs are worked out again for each bot of each trip
- 20.5: fourteen labels are given a colour in the line after
- 20.6: `ShellTheme` is one file of 917 lines
- 22.4: `LaunchHoloscreen` is still 1,405 lines: a class of its own for a part came out longer
- 24.5: a command held off with its reason is written in five places: eight lines, for a method of ten
- 24.7: the feed and the card bind a trip in much the same words
- 24.8: a mission's card is two kinds of card in one class
- 25.7: the briefing's constructor is some 120 lines, one flat list
- 25.10: the largest 16:9 pane that fits is worked out in two places
- 26.10: `OrderCards.Redraw` is still some 90 lines: its branches are the rule
- 26.11: MAKE's and EJECT's pickers are filled alike

**It would change what is drawn, what a key or a press does, or what is refused** (15)

- 5.9: a click applies the selection twice: two lines, for a halo set at another moment
- 7.16: three lookups say `no item 'x'` for themselves: the order of the errors would change
- 13.12: six places compare a transfer's amounts and do not ask what is left
- 14.17: the newest order for a slot is found by a loop: a save's order numbers need not ascend
- 20.9: style boxes are made anew at each call: one box for all would change every control that wears it
- 21.7: an item's row stands its icon in two ways
- 21.10: `+ ADD RULE` is made again with the blocks: one that lives on would keep the focus
- 21.11: four controls build themselves in `_Ready`
- 22.6: `Pick` draws the screen that closing the picker has just drawn
- 22.8: `FittingBox` keeps what it was last told, as 21.11's four do
- 23.4: a point of the scene is turned into pixels by three sums, which differ in a float's last digit
- 23.5: the fight has a cargo bar and a dot of its own
- 25.8: a message's name stands alone in a row made for two
- 26.6: three lists grow at their end where `Rows` makes a list again: twenty lines, but rows would keep a focus and a press they lose today
- 26.12: when a panel's refusal goes is each panel's rule

**The present form says or guards something that the shorter one would lose** (27)

- 6.10: nothing shipped reaches a scenario's intro: the content notes keep it on purpose, for a guided scenario
- 6.12: PAUSE and STEP are bound to the driver: the delegates are the same ones
- 6.13: the settings are applied three times before the first shell: a net, should the autoload go
- 9.6: `FieldRun.Of` is four overloads: fewer would make the trace's recorder public
- 9.7: which rocks were targeted can be read off the legs: only until a bot may change its mind on the way
- 10.6: "what it looked for, or the one thing it lacks" is written four times: one for all makes a list per waiting room on every tick
- 11.11: "refuse it if there is a fault" is written out: a command is read for where it can end
- 14.12: "A, B and C" is put together in four places, which differ in case and in what they do with nothing
- 14.20: `STILL TO BE GATHERED` looks out of reach, and keeps the sentence whole
- 15.12: whether the craft has arrived is held beside a clock that says so
- 17.7: the two composers look more alike than they are
- 18.12: the inspector names five icons that `StageIcons` names too: a row's and not a stage's
- 21.13: a rule's name is typed in a box of its own, which gives the name where the other two drop it
- 22.3: a closed entry's look is put together on the launch screen, the only one with closed entries
- 22.5: the kind last listed is kept beside its sites
- 22.7: a bay the setup has none of is drawn closed, for the moment between two crafts
- 23.7: several fields of `MissionScene` hold what was last shown
- 24.9: the feed keeps the last moment, readings and event
- 24.10: the panel asks whether a pad is ready, and so does the model
- 24.11: the replay keeps the simulation it plays
- 16.4: `TripOnScreen.Pick` is `MaxBy` written out, and makes nothing
- 16.5: bots first and drones after is counted in three places
- 16.6: two docks are the same two numbers, read off two drawings
- 16.7: the long methods were each looked at
- 19.3: `DemoPlaythrough.Run` is one method of some 270 lines
- 19.5: `WaitForOverlay` reads like `Hands.Until` and is not it
- 19.8: `DemoState.CameraFitted` hands on a fact, kept on purpose

**Tests, or many readers, hold the present form, for little** (9)

- 13.11: `PostponeReasons.Priority` and `AlertLedger.Mint`: the one pins the order of question 1, the other waits for alerts
- 14.18: an order has one job, and its readings hold a list
- 14.19: `ConstructionOrder` is an `OrderRequest` under other names
- 15.14: three members are read by tests alone, one of which holds the drawings to their squares
- 18.8: the three stages all have a property and no stage has one: four lines, for records the save reads
- 18.10: `TargetGroup.Type` is read by one test
- 16.3: `StagePose.Followed` is `FollowedOn(null)`
- 19.9: `RehearsalLog.EndMs` is read by two tests
- 19.10: five briefings' hints are joined by hand, and a test holds them

**It touches the autopilot, for eight lines, before the London meeting** (1)

- 19.4: a key's press and release are written three times

**Nothing in play can reach it** (2)

- 5.2: a storage that has left the snapshot keeps its last contents under ABSENT
- 20.2: the start screen's sky would stop listening to the settings if it left the tree
