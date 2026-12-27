# The trip simulation: mockup notes

Three ways to tell a simulation from a launch and a copy from a bot, drawn on 2026-12-27 for the owner to choose from
before anything is drawn in the game. They answer Decision 7 of
`docs/superpowers/specs/2026-12-27-trip-simulation-and-analysis-design.md`, and are Task 0 of
`docs/superpowers/plans/2026-12-27-trip-simulation.md`.

**The owner's choice, 2026-12-27: B, banner and chips**, with another word on the chip. Their words: "go with the banner
and chips, but not copy, maybe "sim" ? Or virtual?"

**The chip's word is `VIRTUAL`.** That is the session's call between the owner's two, not the owner's, and waits for
their eye on the pictures of the built screen. The band already says `SIMULATION`, so the chip says what the bot is,
and "virtual" is the owner's own word for it ("we make virtual copies"). It is one constant, `SimulationWords.Virtual`.

One word is kept for the thing wherever the player reads it, so "copy" leaves the player's words except in the band's
sentence, where it has "virtual" before it:

| The pictures read | The game reads |
| :--- | :--- |
| the `COPY` chip | `VIRTUAL` |
| `HM-K8 (COPY)` in running text | `HM-K8 (VIRTUAL)` |
| `Nothing is sent. Copies of your bots fly a field a past trip found.` | `Nothing is sent. Virtual copies of your bots fly a field a past trip found.` |
| `2 COPIES` | `2 VIRTUAL BOTS` |
| `CHOOSE A PROGRAM FOR THE COPY`, `THE COPY FLIES THIS` | `CHOOSE A PROGRAM FOR THE VIRTUAL BOT`, `THE VIRTUAL BOT FLIES THIS` |
| `A LANE FOR EACH COPY` (Step 2's band) | not drawn in Step 1 |

**The pictures are what the owner chose from and are left as drawn**, with `COPY` on the chip. The pictures of the
built screen are beside them once Task 6 and Task 7 have taken them.

`mockup.html` draws all of them. Every colour is a `ShellPalette` token and every size a `ShellPalette` size; the
faces are the shell's three, read from `dimenship/assets/fonts`, so the file is opened from the repository. The craft,
the Hauler Frame, the miner and the pebbles are the game's own line art, copied in from `dimenship/assets`; `copy`
(one plate in front of its twin) is the one glyph drawn new, in the manner of `assets/icons/control`. The game is laid
out in its 1920 by 1080 units and drawn at 0.8, which is how a 1536 by 864 window shows it. `?only=A`, `B` or `C` with
`&view=setup`, `close` or `result` shows one picture, which is how the pictures were taken. Every number is a
placeholder.

| Picture | What it shows |
| :--- | :--- |
| `compare-setup.png` | The three setups side by side: the launch screen in its simulation form. |
| `compare-closeup.png` | A launch's bay beside a bay holding a copy, two rows of the bot picker and the program picker, at twice their size, one variant under another. |
| `compare-result.png` | The simulation playing in the console's Missions panel, and the report it ends with, one variant under another. |
| `A-setup.png`, `B-setup.png`, `C-setup.png` | Each setup whole, at 1536 by 864. |
| `A-closeup.png`, `B-closeup.png`, `C-closeup.png` | Each close-up. |
| `A-result.png`, `B-result.png`, `C-result.png` | Each result in the whole shell, at 1536 by 864, with the report under it. |

## What all three share

- The glass's frame is dashed where a launch's is solid, and so is the frame of the trip as it plays.
- The title reads `SIMULATION · SHALLOW RIFT` where a launch reads `LAUNCH · PAD 1`.
- The sentence `Nothing is sent. Copies of your bots fly a field a past trip found.` stands on the screen.
- The left column gains `FIELD`, a row a past trip (`T+04:31:02 · PAD 1` over `9 ROCKS · 14,200 KG · FLOWN IN 3:37`),
  and its list of bots is `YOUR BOTS`: every mining bot, with where the real one is (`IN HANGAR`, `AWAY · PAD 1`,
  `WAITING FOR REFIT`).
- The site's drawing shows the rocks, since this field has been seen.
- The reading is exact, with the trip as flown beside it: `2:29` and `AS FLOWN 3:37`, the kilograms the same way, and
  the flown trip's length as a dashed stretch of the bar.
- `RUN SIMULATION` where a launch has `CONFIRM LAUNCH`, and beside `CANCEL` the one real command, `GIVE BIG ROCKS FIRST
  TO HM-K8`, when a copy flies a program its bot does not keep.
- In the console the header opens with `SIMULATION`, the line that reads `RECONSTRUCTED FROM BOT LOGS` on a trip
  reads `SIMULATED · NO CRAFT WAS SENT`, the word stands in the row of controls beside `CHANGE CREW` and the `GIVE`
  button, and the report opens with `SIMULATED 2:29 · AS FLOWN 3:37 · LANDED 8,000 KG · AS FLOWN 8,000 KG`.
- Running text names a copy as `HM-K8 (COPY)`: the report's lines, a tooltip, the scene line.
- The empty band under the scene is where Step 2's lanes will stand. Step 1 draws nothing there.

## A: Dashes and words

- **Idea:** the quietest. The screen is the launch screen, and words and dashed outlines say the rest.
- **The simulation:** the dashed frame, the title, and the sentence beside CANCEL.
- **A copy:** the word after its name, `HM-K8 (COPY)`, in a box whose outline is dashed where a bot's is solid.
- **In the console:** `SIMULATION` opens the header and stands in a dashed chip in the row of controls.
- **It costs** least to build and to read past: at a glance from across a desk it is a launch screen.

## B: Banner and chips

- **Idea:** the loudest. A lit band says `SIMULATION` across the glass, and every copy wears a chip.
- **The simulation:** a filled band under the title carries the word and the sentence, so neither can be missed or cut.
- **A copy:** a filled `COPY` chip beside its name, in a bay, a picker row, the list of bots and the scene's readings.
- **In the console:** a filled chip opens the header and stands in the row of controls.
- **It costs** a row of the glass's height, and the chip is one more filled thing on a screen whose only filled
  things are the trip's bar and the chosen entries.

## C: Watermark and twins

- **Idea:** the most ambient. The whole glass is hatched with the word behind it, and a copy is drawn as a twin.
- **The simulation:** hatching over the glass and the scene, and `SIMULATION` large and faint behind the craft and
  the rocks.
- **A copy:** a twin glyph before its name, and its drawing with a second outline behind it.
- **In the console:** the watermark lies behind the rocks at any size the scene has, and a hatched chip stands in the
  row of controls.
- **It costs** most: the hatch dims every line under it, the watermark is hidden where the craft and the site stand,
  and a twin glyph has to be learned where a word does not.

## Words the mockup adds to the plan's table

- The headline `Try a crew on a field you have seen`, where a launch reads `Send the craft to the Shallow Rift`.
- The list's caption `YOUR BOTS`, where a launch reads `IN HANGAR`.
- A program picker's notes, `HM-K8 KEEPS THIS` and `THE COPY FLIES THIS`.
- The craft's caption `CRAFT · AS PAD 1 FLEW IT`, which says whose craft the bays are.

## As built (Task 6)

The game itself, a new Sandbox at 1536 by 864 with two mining bots, HM-K8 and HM-B3. The chip reads `VIRTUAL`.

- `built-1-no-field-yet.png`: before any trip. SIMULATE is disabled, its chip reads `NO FIELD YET`, the card's line is
  faint. The button's tooltip is `Fly a trip to a rock field first.`, which a picture of the window does not catch.
- `built-2-setup-as-flown.png`: one trip home. SIMULATE opens the setup on that trip's field with the crew it flew, and
  the readout is the same length twice, `3:12` and `AS FLOWN 3:12`.
- `built-3-bots-away.png`: both bots launched again. The setup still offers both, each `VIRTUAL` and `AWAY · PAD 1`,
  in the rail and in a bay's picker.
- `built-4-another-program.png`: a program of the player's picked for bay 1's virtual bot. The readout is `2:42` beside
  `AS FLOWN 3:12`, the bar's dashed stretch is the trip as flown, and `GIVE NEAREST ROCK V2 TO HM-K8` stands disabled
  while the bot is away.
- `built-4b-robotics-keeps-its-own.png`: Robotics after that simulation was run. HM-K8's program is still Nearest Rock.
  The Missions panel under it plays the simulation, not yet marked: Task 7 marks it.
- `built-5-log-links.png`: the log's `missions` list. The trip that is home carries `REPLAY` and `SIMULATE`, the one
  away `WATCH` alone.
- `built-6-a-real-launch.png`: a pad's LAUNCH, unchanged: no band, no chip, a solid edge.

## As built (Task 7)

The same Sandbox. Both bots keep a program of the player's, Nearest Rock v2, and the trip that is home flew on the
built-in Nearest Rock.

- `sim-0-a-replay-offers-simulate.png`: the replay of the trip that is home. Its row has `SIMULATE`, which opens the
  setup on that trip's field.
- `sim-1-plays-while-paused.png`: RUN SIMULATION has closed the glass and the trip plays in the Missions panel. The
  game is paused and the vessel's clock stands at T+06:00:00. The header opens with the filled `SIMULATION` chip, the
  scene line reads `SIMULATED · NO CRAFT WAS SENT`, a dashed edge stands round the picture, and the row carries the
  chip again, `CHANGE CREW` and `GIVE NEAREST ROCK TO HM-K8`.
- `sim-2a-narrow.png`, `sim-2b-narrow-and-shortest.png`: a window of 940 by 660, the feed under 640 pixels wide, and
  then the console at its shortest. In the second the header is gone and the row still says `SIMULATION`.
- `sim-3-paused-and-scrubbed.png`: paused, then the scrub pressed: the simulation's own clock reads T+00:00:58 and the
  vessel's has not moved. Taken before the GIVE button's share of the row was narrowed; it stands as in `sim-1`.
- `sim-4-report.png`: the end. The report opens with `SIMULATED 4:13 · AS FLOWN 3:12 · LANDED 8,000 KG · AS FLOWN
  8,000 KG`, and every bot in it reads `(VIRTUAL)`. (That run flew both virtual bots on the player's program.)
- `sim-5-change-crew.png`: `CHANGE CREW` opens the setup with the same field and bays. HM-K8 was given the program in
  between, so bay 1 reads it as the bot's own and no GIVE button stands.
- `sim-6-a-launch-waits-as-a-card.png`: a real launch from the inspector while the simulation plays. The simulation
  keeps the main space and the pad's trip is a card with a dot. Selecting a pad on the graph closes a simulation, as
  it closes a replay.
- `sim-7-given.png`, `sim-7b-robotics-has-it.png`: GIVE pressed with the bot home. The button is gone from the row, and
  Robotics shows HM-K8 on Nearest Rock.

## After the review

- `built-7-another-field-and-its-rocks.png`: two trips home, of 12 and of 10 rocks. SIMULATE on the computer opened on
  the latest, the field of T+06:00:00, as flown. Here the older field is chosen in the list: the site's entry reads
  `10 ROCKS, AS FOUND`, the readout `3:12` beside `AS FLOWN 3:12`, and the crew is kept. CANCEL and SIMULATE on the
  computer again opens on the latest field, as flown.


# Step 2, the lanes: mockup notes

Three ways to draw a replay's lanes, drawn on 2026-12-27 for the owner to choose from before anything is drawn in the
game. They answer Decision 13 of the spec, and are Task 0 of
`docs/superpowers/plans/2026-12-27-replay-lanes-and-marks.md`. The replay they stand under is the one Step 1 built
(variant B's marks, the chip reading `SIMULATION`).

`mockup.html` draws them too: `?lanes=A`, `B` or `C` with `&view=mid`, `end` or `eight` shows one picture in the whole
shell, and `?lanes=compare` with `&view=mid`, `end`, `eight` or `close` shows the three one under another. Every number
is a placeholder: the trip drawn is 192 ticks, 30 of them before the work and 20 after.

| Picture | What it shows |
| :--- | :--- |
| `lanes-compare-close.png` | The lanes and the row of controls alone, at twice their size, one variant under another. The place to start. |
| `lanes-compare-mid.png` | A flown trip played again, mid-work, with the pointer on a mark, and `REPLAYED UNDER NEWER RULES` in the row and in the scene's line. |
| `lanes-compare-end.png` | A simulation at its end, with its report. The lines in blue lead to their moment. |
| `lanes-compare-eight.png` | Eight bots, with the console as short as each variant lets it go before the lanes are dropped, and under them the console shorter than that. |
| `lanes-A-mid.png` and the eight like it | Each variant and view in the whole shell at 1536 by 864. |

## What all three share

- **A lane a bot, in bay order, between the scene and the row of controls.** Its left end is under the scrub bar's left
  end and its right end under the scrub's right, so a place on a lane and the scrub's handle under it are one moment.
- **The bot's name stands left of its lane**, over PLAY and the speed, where the scrub leaves a gutter. A virtual bot
  reads `HM-K8 (VIRTUAL)` there.
- **Six kinds of span**: flying, cutting, unloading, waiting, holding cargo, idle.
- **The transits are one plain span across all lanes**, before the work and after it, reading `IN TRANSIT`.
- **The moment on screen is one line down all the lanes**, over the scrub's handle.
- **A mark stands on a lane for each line of the report about a moment**: a split (on each lane that shared the rock),
  a rock found gone, a wait and held cargo. The pointer on a mark shows that line.
- **A report line about a moment is blue and underlined**, as a link in the log is. A line about the whole trip is plain.
- **`REPLAYED UNDER NEWER RULES` is a dashed chip in the row of controls**, where a simulation's filled chip stands, and
  replaces `RECONSTRUCTED FROM BOT LOGS` in the scene's line. Dashed is the shell's sign for what is not quite real.
- **The lanes take height from the scene.** With two bots the scene keeps its header, cargo bar and report at the
  console's usual height. With more than four the lanes are drawn thinner. Where the console is too short for the scene
  at its least (96 units, about 77 pixels at 1536 by 864), the lanes are dropped whole and the row of controls stays.
  The report already needs a taller console with many bots, by the feed's own rule that its strips cover at most 45% of
  the scene.

## The owner's choice: A, and not for mining alone

Chosen on 2026-12-27: **A, Tone**, as drawn, with its own marks (the white pip), names left and legend right. The owner
added that the lanes will not stay mining's: a combat mode, not yet designed, is to use them too. So the build keeps
what is mining's out of the drawing:

- **A kind of span names a tone and a word, in one table of the shell model**, and the view draws the tone it is
  handed. It never asks what a kind is. The tones are roles and not activities: travel (dim cyan), work (bright cyan),
  handover (the accent blue), time lost (amber), time lost under load (dim amber) and quiet (an empty slot). Mining's
  six kinds take one each today. A new mode adds its kinds to the table and picks a tone for each, or adds a tone.
- **The legend lists the kinds the lanes on screen hold**, in the table's order, and no fixed list. A combat replay's
  legend is then its own without a change to the view.
- **A mark is the same pip whatever its line says**, which A already drew, so a mark needs no kind to be drawn.
- **Lanes are plain data** (a name, spans, marks) that one reader makes from a mining trip's run. A trip with no reader
  has no lanes, and the band is not drawn.

What this does not settle, and is left for the combat mode's own design: tone alone tells six kinds apart and will not
tell twelve. Kinds of one role would then share a tone and be told apart by the legend and the tooltip, or the lanes
would borrow C's words inside a span.

## A: Tone

- **Idea:** a flat bar a bot, like the scrub bar under it. A kind is a colour of the palette.
- **Kinds:** flying is dim cyan, cutting bright cyan, unloading the accent blue, waiting amber, holding cargo dim amber,
  idle an empty slot. Amber is the shell's colour for a wait that may need the player, and here it is time lost standing.
- **Marks:** a white pip on the bar's top edge, the same for every kind of line.
- **Names and legend:** names left; the legend printed right of the lanes, over the clock and the buttons.
- **Height:** 10 units a lane, 6 with more than four bots. The thinnest: eight lanes fit a console of 191 pixels.
- **It costs** a legend to learn, since nothing but colour tells the kinds apart, and waiting and holding differ only in
  strength. With eight bots the names are very small.

## B: Height

- **Idea:** a trace a bot, like a trend line. Work stands up and standing lies on the floor.
- **Kinds:** cutting is a full-height block, unloading a full-height outline, flying a half-height block, waiting a
  thick amber line on the floor, holding cargo a low amber box, idle a faint line.
- **Marks:** a white flag standing on the lane.
- **Names and legend:** names left; no legend is printed. A span's tooltip names its kind and length.
- **Height:** 16 units a lane, 10 with more than four bots. The tallest: eight lanes need a console of 217 pixels, and
  two leave the scene the least room.
- **It costs** the most height, and a player has to try a tooltip once to learn that half height is flying.

## C: Hatching

- **Idea:** one colour. A kind is a pattern, and a long stand says its own name and length inside its span.
- **Kinds:** cutting is solid, flying slanted lines, unloading upright bars, waiting a dashed box, holding cargo
  cross-hatched, idle empty. `WAITING 24 S` is written in the span where it fits.
- **Marks:** a white tag with a letter, `S` split, `G` found gone, `W` waited, `H` held cargo, with the key printed
  right of the lanes beside the three patterns.
- **Names and legend:** names left; the key right.
- **Height:** 14 units a lane, 9 with more than four bots; eight lanes need a console of 205 pixels.
- **It costs** the calmest reading: hatching is busy at this size, eight hatched lanes are a texture, and no words fit a
  span once the lanes are thin. Nothing stands out as time lost, since waiting has no colour of its own.

Any variant can take another's marks or legend: the three were kept apart so each picture shows one idea.

## A, as built

`lanes-built-*` are the game itself at 1536 by 864, at the demo's `tune_miners` checkpoint, where one trip of one bot,
the corridor's trip and one trip of two bots are home. The side column holds the demo's tracker, which a Sandbox does
not have. The pictures were taken by a driver inside the game that pressed where a pointer would and saved the frame; it
was never committed.

- `1-two-bots-mid-work`: the two-bot Rift trip played again. Two lanes, the transits plain, a pip on both lanes where
  the two split a rock, and the line of the moment over the scrub's handle.
- `2-after-a-press-on-a-lane`: a press on HM-B3's lane at tick 163. The replay went there and kept playing.
- `3a`, `3b`: a simulation of the same field with both virtual bots on a program that takes only free rocks a bot can
  carry whole. HM-K8's copy runs out of such rocks: its lane ends in a waiting span of 28 ticks, under the report's
  `WAITED 28 S AT THE CRAFT`, with a pip at its start whose tooltip is that line (3a). A press on the pip went to
  tick 128 and held the replay there (3b).
- `4a`, `4b`: the end of the flown trip, its report over the cargo strip with the five lines about a moment in blue
  and underlined (4a). A press on `SPLIT ROCK 3` went to tick 98 and held; the scene shows the two at that rock (4b).
- `5`, `5b`: the simulation mid-work and at its end, with `(VIRTUAL)` names beside the lanes, under its `SIMULATION`
  marks.
- `6a`, `6b`, `6c`: the window at 940 by 660. At the console's shortest the lanes are gone and the row is whole (6b);
  they come back once the picture can keep 96 units over them, a console of 203 units (6c).
- `7-the-corridor-has-no-lanes`: the evidence trip's replay, as it was.
- `8-a-pads-live-feed-of-a-landed-trip`: a trip launched and flown at ×30 for the picture. Its report is plain and no
  line takes the pointer.
- `9-replayed-under-newer-rules`: the same replay with the Rift's transit retuned from 20 ticks to 24 for this one
  picture and put back: the dashed chip in the row and the scene's line.

- `10-one-bot-and-its-legend`: the one-bot trip, after the review's fix. One lane is one row of legend, which is wider
  than the clock and the buttons, so the scrub bar gives up what the legend lacks (153 units here, of 1,012) and the
  lane with it. Before the fix a one-bot replay, and a flown trip with a wait, had no legend at any size of window.

Eight bots were not seen in the game: the craft has two bays. Thin lanes and the rule that gives them up whole stand on
`ReplayLaneLayoutTests`. The strips of the feed are 20 units each where the mockup drew 18, which is why the feed now
reckons its limits over the picture and the lanes together: over the picture alone the cargo strip and the report
went at this console's height.


# Step 3, the sentence: mockup notes

Three places for the sentence that says what the bot picked is doing and which rule made it so, and for the rocks its
pick weighed at the log's VERBOSE level, drawn on 2026-12-27 for the owner to choose from before anything is drawn in
the game. They answer Decision 17 of the spec, and are Task 0 of `docs/superpowers/plans/2026-12-27-replay-reasons.md`.
The replay they stand in is the one Steps 1 and 2 built (the lanes of look A).

`mockup.html` draws them too: `?reasons=A`, `B` or `C` with `&view=usual` or `verbose` shows one picture in the whole
shell, and `?reasons=compare` with `&view=usual`, `verbose`, `one`, `eight`, `eightv`, `short`, `narrow` or `close`
shows the three one under another. Every number is a placeholder, and the words are the plan's table as it stands.

`?reasons=side` shows the three beside one another as a page to use and not a picture to take: buttons choose the
picture, columns or rows and the size, and in columns the three scroll as one. The plan's words table stands under them.

| Picture | What it shows |
| :--- | :--- |
| `reasons-compare-close.png` | The foot of the view at twice its size, plain and at VERBOSE, one variant under another. The place to start. |
| `reasons-compare-usual.png` | A flown trip mid-work at the console's usual height, after a press on the second lane: a wait. |
| `reasons-compare-verbose.png` | VERBOSE at a pick, with sixteen rocks. |
| `reasons-compare-one.png` | One bot, VERBOSE, at a wait whose rocks two stages refused. |
| `reasons-compare-eight.png`, `reasons-compare-eight-verbose.png` | Eight bots, with the console as short as each variant lets it go before the lanes are dropped, plain and at VERBOSE. |
| `reasons-compare-short.png` | A console shorter than that. |
| `reasons-compare-narrow.png` | A simulation in a window of 940 by 660, at VERBOSE. A narrow window is the same layout drawn smaller. |
| `reasons-A-usual.png` and the five like it | Each variant in the whole shell at 1536 by 864, plain and at VERBOSE. |

## The owner's choice, 2026-12-27: A

**The sentence is a line of its own under the lanes, as wide as the view** (variant A), chosen from the page that sets
the three beside one another (`?reasons=side`). With A as it is drawn come its other two answers, which the owner was
asked for and did not change: **the bot picked is told by a pointer before its name, and its name is lit**, and **the
VERBOSE rows stand in columns over the picture's foot**, on a dark strip, where a report stands at a replay's end.
**No word of the plan's table was changed.** B and C below are kept for what they cost, which is why they were not
chosen: B loses its sentence before the lanes go, and C takes a quarter of the picture at every size.

## A, as built

`reasons-built-*` are the game itself at 1536 by 864, at the demo's `tune_miners` checkpoint, on the replay of the
two-bot trip to the Rift and on a simulation of its field. They were taken as step 2's were, by a driver inside the game
that pressed where a pointer would and saved the frame, and that was never committed.

- `1-two-bots-before-any-press`: the replay mid-work with nothing pressed. The sentence is about HM-K8, the bot the
  picture follows, and its name is lit behind the pointer.
- `2-after-a-press-on-the-other-lane`: a press on HM-B3's lane. The replay went to that tick, the pointer and the
  sentence are HM-B3's, and the picture is on HM-B3 at its rock.
- `2b-after-a-press-on-the-other-name`: a press on HM-K8's name. The sentence is HM-K8's again and the replay did not
  move.
- `3-a-wait-names-the-stage-that-refused`, `3b-a-wait-verbose`: a simulation whose virtual bots fly a program made for
  the picture, which takes only free rocks of no more than 600 kg. HM-K8's copy runs out of them and waits:
  `WAITING AT THE CRAFT · FIND: where load <= 600 kg refused all 10 rocks left`. At VERBOSE every rock is a dim row
  ending in the stage that refused it (3b).
- `4a-flying-home-under-a-rule`, `4b-flying-home-after-the-recall`: `FLYING HOME · GO HOME: if this carries cargo`, and
  at the trip's end `FLYING HOME · THE CRAFT RECALLED IT: THE HOLD IS FULL`.
- `5-a-simulation-names-a-virtual-bot`: the simulation mid-work. The sentence opens `HM-K8 (VIRTUAL)`, as its lane does.
- `6a-verbose-at-a-pick`, `6b-verbose-at-a-kept-target`: the rows over the picture's foot, a column at a time. The rock
  chosen reads as bright as the heading and ends `1ST`. A target kept says when it was picked:
  `TICK 62 · DECIDED AT TICK 62 · PICKED AT TICK 53`.
- `7a` to `7c`: the shortest console that keeps its lanes, a view of 183 units, plain (7a) and at VERBOSE (7b), where
  the rows take the picture's foot and nothing of the lanes or the row of controls. A step shorter (7c) the lanes, the
  sentence and the rows are gone together.
- `7d-a-narrow-window`, `7e-a-narrow-window-verbose`: the window at 940 by 660.
- `8a-in-transit-no-sentence`, `8b-at-the-end-the-report-as-before`: outside the work the line is empty and keeps its
  place, and the report stands where it stood. HM-K8 is still marked in both because it was pressed for picture 2b: a
  pick stays marked wherever the replay stands, and with nothing pressed no name is lit outside the work.
- `9a-the-corridors-replay-unchanged`, `9b-a-pads-live-feed-unchanged`: the evidence trip's replay and a pad's live
  feed, which have no lanes and so nothing of this.

The pictures were taken before the review of the branch moved the view's choices into the Missions model. The same
driver was run again on the code as it then stood, and every picture came out the same.

**Where the game differs from the drawing.** A press on a bot's name picks it without moving the replay, which the
drawing did not have. The dots between the sentence's parts are not dimmed. Where the rows do not all fit, the last
cell reads `+ 9 MORE ROCKS`.

## What all three share

- **One sentence, of three parts**: the bot's name as its lane has it, what it is doing, and the cause. `HM-B3 · WAITING
  AT ROCK 6 · TARGET: where locks < 1 refused all 4 rocks left`. A virtual bot reads `HM-K8 (VIRTUAL)`.
- **It is the bot picked's**: the lane pressed, and before any press the bot the camera follows. The lane picked is
  told from the others, each variant in its own way, and its name is lit in all three.
- **It is cut short with an ellipsis and never wrapped**, and its place is kept while it is empty (in transit, and at
  the end), so nothing moves as it comes and goes.
- **At VERBOSE a first row gives the ticks** (`TICK 68 · DECIDED AT TICK 64`) and then there is one row a rock the pick
  weighed, in number order: its distance, locks and load, and the stage that refused it or its place among those left.
  The rock chosen is the brightest row, the others left are lit, and the refused are dim.
- **The rows take nothing from the lanes or the row of controls.** They stand over the picture or beside it.

## A: A line under the lanes

- **Idea:** the spec's own words. The sentence is a line of its own between the lanes and the row of controls, as wide
  as the view.
- **The bot picked:** a pointer before its name.
- **VERBOSE:** the rows stand in columns over the picture's foot, on a dark strip, where the report stands at a
  replay's end. Three columns at the usual width, so sixteen rocks are six rows.
- **It costs** 20 units of the picture's height (16 pixels at 1536 by 864) whenever the lanes show, and so the lanes are
  given up 20 units sooner: eight bots need a console of 207 pixels where they need 191 today. The line goes with the
  lanes, so a console shorter than that has no sentence. At VERBOSE the rows cover the lower half of the picture at the
  usual height, and at the shortest console all of it, where the last cell reads `+ 9 MORE ROCKS`.

## B: In the picture's footer

- **Idea:** the sentence stands in the picture's bottom strip beside `CARGO`, where a pad's live feed has its ticker
  and a replay has nothing.
- **The bot picked:** corner brackets round its lane, the shell's sign for the entry chosen.
- **VERBOSE:** the rows stand over the picture's foot, as in A.
- **It costs** no height. But the bottom strip is the first thing the feed drops when it is short (its strips take a
  fifth of the height at most), so the sentence goes before the lanes do: with eight bots at the shortest console there
  are lanes and no sentence, and the VERBOSE rows have no sentence under them. The sentence is also `CARGO`'s width
  shorter than in A.

## C: A panel beside the picture

- **Idea:** the sentence is three short lines in a panel right of the picture: who, what, why.
- **The bot picked:** a lit band behind its whole lane.
- **VERBOSE:** the rows are a list in the panel, one a line, that scrolls. They never cover the picture.
- **It costs** 328 units of the picture's width (a quarter of it) at every size, with or without a sentence to show.
  It is the one variant that still has its sentence when the lanes are given up. A row is cut at the panel's width, so
  `REFUSED BY where locks < 1` loses its end, and sixteen rocks never show at once. A list that scrolls is a new kind
  of control in a replay.

Any variant can take another's mark for the bot picked: the three were kept apart so each picture shows one idea.
