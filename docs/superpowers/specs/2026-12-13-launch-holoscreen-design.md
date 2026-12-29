# Launch holoscreen and the hangar: choosing a mission and crewing the craft

Status: Steps A, B and C built

## Goal

After a bot is assembled, the player cannot tell how to get it onto a Launch Pad and away. Today
the path is hidden in the pad's inspector:

1. Select the pad on the base graph.
2. Pick a site.
3. Press LOAD, so the bot is carried down a line into the pad's small hold.
4. Wait for it to arrive.
5. Press LAUNCH.

This design replaces that with two things.

- **A hangar.** A finished bot goes straight to the hangar, a storage under the Launch Pads with
  room for several bots. Both pads reach into it instantly, so a bot never has to be carried to a
  pad and never takes room in a pad's hold.
- **A launch holoscreen.** Pressing LAUNCH opens it. The player picks a mission type, then a site,
  then fills the craft's bot bays from the hangar, and confirms. The craft lifts off at once.

The same change gives bots a reason to be built in numbers: two miners at the Shallow Rift finish
in two rounds of sorties instead of four. It also gates the evidence mission behind the story:
Investigation opens when the lawyer asks for it.

## Source material

**The owner's requests, 2026-12-13, quoted:**

- "It's not obvious how to proceed with the moving the bot (after assembly) to the launchpad.
  Maybe, hitting Launch, should display a holoscreen, with choice of mission (at the start, it's
  only mining available, and only location choice is 'Shallow rift' available. For 'Evidence' we
  will have nothing before we got a mission from the lawyer. Then we will have slots for bots on
  the craft, we can fill it with available bots (and the selection will be stored for that type
  of missions)."
- "Mission will have limit on number of bots, and craft will have a limit that could be upgraded
  in the future. For starters, make the limit 2 (the evidence mission will have limit 1). Having
  2 bots in mining mission will just gather quicker. Some evidence mission may require
  coordination of multiple bots."
- "The lawyer plate unlocks investigation in campaign too."
- "We should put a hangar maybe under lunchpads, assume it's instant transfer to lunchpad/craft
  bay (no need to occupy space in lunchpad). Hangar should have space available. Build bot goes to
  hangar and becomes accessible by the lunchpad."
- "Bots only live in the hangar or in the factory for repair/refit."
- On where a launch starts: "usual path for the player is to start either from the mission briefing
  or from the launchpad itself, and as the game progresses, we will be sending more than 1 bot. So,
  the game start is more like an exception. We could direct the player to launchpad 1 from the
  mission card, but then we probably need to highlight somehow the currently open facility, so,
  player will know what to tap in future (and also good for visibility)."
- On scope: "Keep it one miner for the starters. We will make resources scarce at the start, so
  player will have to send just 1. Still, you can do it multiple steps."
- On saves: "don't care for saves for now, save it only as a validation that we can do it, not as a
  backwards compatibility feature."

**The mockups.** The owner chose direction C, the flight plan. The files are
`C-flight-plan.png` and `C2-flight-plan-picker.png`. The 4-bay variants are
`C4-flight-plan-4bays.png` and `C4-flight-plan-4bays-limit2.png`, with the designer's `notes.md`.
They are committed in `docs/art/launch-holoscreen/`.

**Existing designs this builds on:**

- `docs/superpowers/specs/2026-12-11-publisher-demo-design.md`: expeditions, D6–D7 and D13.
- `2026-12-12-space-mining-bot-design.md`: sorties and `SiteWork`.
- `2026-12-13-mission-monitor-dock-design.md`: the Missions panel.
- `2026-09-14-glass-console-loadout-editor-design.md`: sockets, boxes, leader lines and the picker.
- `2026-12-12-projection-panel-and-campaign-intro-design.md`: the glass and the campaign plate.
- `2026-09-24-storage-topology-and-direct-routes-design.md`: workpieces, whose acceptance rule the
  bot rule copies.
- `2026-08-20-recycling-refit-and-construction-design.md`: refit, not built, which a factory's
  claim on bots leaves room for.
- `docs/design/story.md`: the lawyer plate's sentences.

## Non-goals and anti-goals

- **No multi-bot evidence missions yet.** The archive takes one bot. Limits are per site, so a
  later coordinated investigation needs no new rule.
- **No craft or hangar upgrades yet.** Both are authored numbers. This design only makes sure more
  bays need no new screen (Decision 6).
- **No repair or refit yet.** A factory buffer may accept a bot only where a schematic needs it
  (Decision 2), which is where refit will plug in.
- **No Robot type.** Bots stay stored items, as today.
- **Anti-goal: a second copy of the launch rules in the shell.** The screen shows what the kernel
  will accept, but a launch's refusal is the kernel's and is worded by `Labels.Refusal`.
- **Anti-goal: bots strewn about the vessel.** A bot is in the hangar, a factory, or out on a
  mission, and nowhere else.

## Decisions

### 1. The hangar is a storage, shared by both pads, built from the start

**The archetype.** A new storage archetype, `hangar`, with `capacityPermille` 30. A bot's
`holdCapacity` of 200 units gives 6 bots of room, enough for two full crews and spares.

**The node.** One storage node, `hangar`, is placed on the base graph under the two Launch Pads,
between them. It is built from the start in every scenario that has the pads.

**Which pads reach it.** A mission dock's scenario placement names its hangar
(`"hangar": "hangar"`). This is required on a mission dock and refused on any other facility.
Placement is scenario content, so a vessel with a hangar per pad is a content edit.

**No line between hangar and pad.** "Instant" means the pad reads and writes the hangar directly
in the launch and the landing, as it reads its own hold today.

**A line from the factory.** Bots reach the hangar from the factory that assembles them down an
ordinary authored line, from each factory buffer that can run a bot schematic. Factory Alpha's is
built at the start. Factory Beta's and Factory Gamma's are unbuilt, as their links are.

**On the graph.** The hangar's card shows its bots, as a storage card shows its stock. It sits
directly under the pads, and each pad is joined to it by a short solid **docking clamp**, drawn in
its own style and never as a belt: no band colour, no pips, no fill reading. The clamp says the two
are one structure, so a bot that leaves the hangar and is aboard the craft the same tick does not
read as a bug in a graph where everything else moves on belts you can watch.

### 2. Bots live only in the hangar, or in a factory

**The tier.** An item may author `bot: true` in `items.json`, required beside `workpiece`, with
the two exclusive. `extraction_bot` and `evidence_bot` are bots.

**Where a bot is accepted, derived and never authored per storage**, as workpiece acceptance is:

- by a hangar;
- by the buffer of a facility whose facility type has a schematic that produces or consumes that
  bot (today, the factories' assemble schematics; later, refit and repair).

It is never accepted by the main hold or a pad's hold.

**Refusals.** A misplaced bot is refused at `Enqueue` and in the draft, as a misplaced workpiece
is (`DraftIssueKind`, structural), and never at a belt head.

**Planner legs.** The planner routes a bot leg from the factory buffer straight to the hangar,
the way K5b-w routes a workpiece leg.

**ASSEMBLE.** `RecipeOrder` delivers to the hangar, not the main hold, and `RecipeOrder.UnderWay`
counts a plan delivering a bot to the hangar. A hangar with no room for the bot is reported as a
full destination, as a full buffer is today.

### 3. The holoscreen, direction C

**What it draws.** The screen is the flight plan from the mockups, on the projector glass:

- **The craft** at the centre, its bays as callout boxes on leader lines, as the loadout console's
  sockets are.
- **A dotted route** out and back to the site, which is drawn in a hex window.
- **A ring of segments** around the site, one per round of sorties, splitting into lanes as bots
  are added.
- **A left rail** with the mission type, the site and the hangar's bots.
- **The TRIP readout** with its phase timeline along the foot. With more than one bot it shows the
  saving against a ghost of the one-bot trip, e.g. `2:10 −1:20`.
- **CANCEL and CONFIRM LAUNCH.**

**Where it opens.** A launch starts at the pad. The pad inspector's LAUNCH opens the screen while
the pad has no mission under way, and so does a double-click on a built Launch Pad's card on the
base graph *(my call)*. The screen launches from that pad and says so in its title
(`LAUNCH · PAD 1`). There is deliberately no shortcut from Loadouts or from the hangar: the owner
expects the pad, or the briefing that asks for a mission, to be where a player starts, because
later in the game a launch is a crew of several bots and not the one just assembled.

**A briefing points at the pad.** A story plate or briefing that asks for a mission carries a
command, `GO TO LAUNCH PAD`. It selects the first idle built pad through
`ShellActions.SelectionChanged`, frames it on the base graph, and opens the inspector on it, as a
Missions card does. It does not open the holoscreen itself, so the player learns where LAUNCH
lives. In the campaign this is the lawyer's plate (Decision 10). The demo's directives keep their
copy and their ACKNOWLEDGE; adding the command to the rift and archive directives is a later call
for the owner, because it changes the rehearsal's route. *(Called 2026-12-29: every directive carries a button to the
screen its open step is done on, `GO TO LAUNCH PAD` among them, beside ACKNOWLEDGE and never in its place, so the
rehearsal's route is unchanged.)*

**The facility the inspector shows is highlighted on the graph.** Today a selection is an accent
border and nothing else, which is easy to miss. The card the inspector is open on gets a halo in
the projection colour around its frame, which pulses once when it is selected and then stays
steady, so the player sees what they have open and learns which card to press next time. It is the
selection's signal, not a second one: an unbuilt card keeps its dashed outline inside the halo, and
the halo follows the selection wherever it is made (the graph, a Missions card, a briefing's
command, the attention summary).

**What it is in Godot.** A `Control` over the shell, never a `Window`. It holds
`ShellActions.Suspended` while up, as `CampaignIntro` does. It rises on a `GlassSlab` at
`GlassPace.Later`, and a press during the rise finishes it. Esc and CANCEL close it.

**What it reuses:**

- the briefing's `ProjectorGlass`;
- the loadout console's `FittingBox`, leader lines and `FittingPicker`;
- the site window, a `MissionScene` with `Traced = false`, as a Missions card draws one;
- bot thumbnails, the bots' frame line art through `SvgRaster` and the projection shader.

### 4. Mission types, sites and locks

**Mission types.** These are the catalog's site kinds: mining, scavenging and investigation. A
type shows only if a site of that kind exists. A locked type or site is drawn dashed, with its
reason in a sentence: for Investigation in the Introduction, "Opens when the lawyer asks for
evidence."

**Locks are content.** A site may author an optional `unlock`, a story flag id. A scenario may
author `storyLocks: true`.

- In a scenario with story locks, a site with an `unlock` is closed until the world holds that
  flag.
- In a scenario without them, every site is open.

The Native Strata Archive authors `unlock: "lawyer_request"`. The Introduction authors
`storyLocks: true`, so the loader must accept `storyLocks` beside `basedOn` (before step C only `id`,
`label`, `notes` and `intro` were allowed there). Free play and the demo run the default vessel,
which has no story locks.

**The kernel enforces a lock.** `LaunchExpedition` refuses a closed site and names it.

### 5. Bays, limits and stock

**Two limits, the smaller wins.**

- A mission dock archetype authors `craftBays`, required and positive, and only on a mission dock,
  as `craftHold` is. Both shipped pads author 2.
- A site authors `botLimit`, required and positive: the Shallow Rift 2, the Native Strata Archive
  1.

**What a bay takes.** A site's `requires` keeps naming the bot it takes, at one bot
(1000 milli-units). A bay holds one bot of that item.

**Stock is the hangar's free bots.** Bots held for a plan are not free. The picker lists every
bot type with its free count in the pad's hangar:

- a type the site does not take is greyed with its reason, e.g. "NOT FOR MINING";
- it offers LEAVE EMPTY;
- with none of the site's bot in the hangar, the bay reads "ASSEMBLE ONE IN ROBOTICS".

CONFIRM never orders a bot built.

**Bays drawn closed.** A bay beyond the site's limit, but within the craft's bays, is drawn dashed
and closed, "CLOSED · SITE LIMIT 2".

**An idle bot is said, not hidden.** A bot that adds no speed reads "SAVES NO TIME". At a 4-sortie
site a third bot finishes in the same two rounds as two.

### 6. More bays without a new screen

**Anchors.** The craft's line art gets a JSON sidecar of bay anchors, read by `FrameArtSerializer`
as a loadout frame's sockets are. An upgraded craft is a new drawing with more anchors.

**The placement rule**, the designer's from the 4-bay mockups:

- Bays 1 and 2 stay where C draws them.
- Bays 3 and 4 add a second column of callouts, with the route to the site kept clear.
- Past 4 bays, the bays become a strip of slot cards under the craft, in the picker's style.

**Collisions.** They are reported by `StageGeometry.Problems`, never moved. The rule lives beside
`StageGeometry` and is tested there.

### 7. Launching is instant

**The command.** `LaunchExpedition(Dock, Site, Bots)`. It validates everything first, then:

- withdraws `Bots` of the site's bot from the dock's hangar's free stock, as a launch takes free
  stock today;
- records the mission in `Preparing`.

**Refusals.** It refuses a count outside `1..min(botLimit, craftBays)`, a closed site, a pad with
a mission under way, or too few free bots. The mission's `Manifest` records what went out, as
today. The count is read from it and never stored a second way.

**Where things land.** A return puts the bots back into the hangar and the yield into the pad's
hold. Both land whole or not at all, as a return does today.

- The launch's room check looks at the pad's hold for the yield.
- The return reservation (`ReturningVolume`, `RoomForDelivery`) holds back each part at its own
  destination: the bots at the hangar, the yield at the pad's hold.

So a bot assembled while its brother is away cannot take the room the returning one needs; the
belt from the factory freezes at its head instead.

**Cancel.** `CancelExpedition` in `Preparing` puts the bots back into the hangar.

There is no loading phase and no carrying order, because nothing waits.

### 8. Two miners mine faster

**The work.** `SiteWork.Of(site, craftHold, bots)` keeps the sorties and the amount as they are,
and the work becomes rounds: `ceil(sorties / bots) × sortie ticks`.

| Bots at the Rift (4 sorties of 40 ticks) | Rounds | Work | Trip            |
| :--------------------------------------- | -----: | ---: | :-------------- |
| One                                      |      4 |  160 | 210 ticks, 3:30 |
| Two                                      |      2 |   80 | 130 ticks, 2:10 |

A timed site ignores the count. The work stays derived and is never saved. `Resolver.WorkOf`,
which already reads the mission's pad, also reads its manifest's bot count.

**Readings.**

- `MissionSorties` reports rounds and the sorties each carries.
- The Missions feed's header reads sorties mined so far, `SORTIE 2/4 · 2 BOTS`.
- The cargo bar still shows what has been mined.

**The Missions feed draws one miner per bot.** In each round, bot `b` flies sortie
`round × bots + b` to its own `stand_k`.

- `DemoTimelines.Rift(work)` lays out a lane per bot.
- `StagePose` answers a pose per bot.
- `MissionScene` draws a glyph per bot.
- `PacedSortie` paces each round as it paces a sortie today.

The archive's single bot is unchanged.

### 9. The selection is remembered, by deriving it

The screen opens with the bot count of the most recent mission of the same kind, from any pad.
That count is clipped to the hangar's free bots and both limits. The first time, it is one bot if
one is free. Every mission stays in the ledger with its manifest, so "what I sent last time" is
already saved. *(My call: the owner asked for the choice to be remembered per type and accepted
saving it with the game; deriving it does both with no new state.)*

### 10. The lawyer plate unlocks Investigation in the campaign

**When it plays.** In a scenario with story locks, the first time a mining mission lands with its
yield, the lawyer's story plate plays on the rising glass, as the campaign intro does.

**One copy of the text.** Its text and art move out of `PublisherDemo` into one shared source,
`StoryPlates.Lawyer` in ShellModel, copied from `docs/design/story.md`. The demo's lawyer beat
reads it too. A test holds the plate to the Story document's sentences, as
`IntroductionStoryTests` holds the intro.

**The flag.** Closing the plate records `lawyer_request` through a new kernel command,
`RecordStoryFlag(flag)`, sent through `ShellActions.Execute`.

- The world state gains a sorted set of story flags.
- The kernel never decides when a story beat happens. It remembers that one did, so the lock in
  Decision 4 can read it.

**Replay.** Once the flag is held, the Vessel menu offers *Lawyer's request* beside
*Introduction*.

### 11. Save version 5, with no upgrade from 4

Story flags are new world state, and the hangar is a new storage node, so saves become version 5.
The point is to prove the new state saves and loads, not to carry old saves forward: the owner does
not need them. So:

- The save writes and reads the story flags and the hangar like any other state. The existing
  determinism-across-a-save test, and the test that removes each saved field in turn, cover them.
- A version 4 save is **refused**, with a message saying it predates the hangar, rather than
  upgraded. `WorldSave.Upgraders` gains no step. This is a deliberate exception to "an older save is
  upgraded", recorded in CLAUDE.md beside that rule, so it is not mistaken for an oversight: no
  released build has written a player save, and the demo's checkpoints are re-recorded anyway.

### 12. The pad's controls

- LOAD and the SITE picker leave the inspector.
- LAUNCH opens the screen.
- CANCEL is offered in `Preparing`.
- UNLOAD TO HOLD sends the pad's yield to the main hold. A pad's hold never holds a bot, so it
  keeps nothing back, and `PadCargo.Load` and the keep rule go.

### 13. The demo uses the same screen

**ASSEMBLE.** It delivers the bot to the hangar.

**Launching.** The demo launches through the holoscreen with one bot, so its trips keep their
length.

**The beats' objectives.**

- The rift beat's "The bot is on Launch Pad 1" becomes "The bot is in the hangar". This holds once
  true until the launch, which the latch and `RecipeOrder.UnderWay` already make safe.
- Its "Launched" and "home" objectives stay.
- The archive and fix beats follow the same pattern.

**The playthrough and checkpoints.** `DemoPlaythrough` issues the screen's command. The
checkpoints are re-recorded from it, never hand-edited.

**The rehearsal autopilot.** It opens LAUNCH, picks the mission type and the site on the screen,
the way `PresenterHands.PickSite` picks today, and presses CONFIRM LAUNCH. It loses LOAD and the
"retry LAUNCH after F8" loop, because nothing waits now.

**Rehearse.** Run at 1920x1080 and 1280x720 once this is built.

### 14. Built in three steps

The game and the demo work after each step, and each is its own plan.

- **A. The hangar and the holoscreen, one bot per trip.** The hangar, its clamp and its card; bots
  living only there or in a factory; the instant launch from the hangar and the split return;
  the holoscreen launching one bot, with its bays drawn (bay 2 closed at the archive) but a bay count
  of 1 at every site for now; the pad's controls; the briefing command and the selection halo; save
  version 5 with the hangar; the demo through the screen. This fixes the owner's first complaint on
  its own.
- **B. More bots per trip.** `craftBays`, `botLimit`, the count on the command, rounds of sorties, a
  miner drawn per bot, the bay placement rule for more bays.
- **C. The story lock.** `unlock`, `storyLocks`, `RecordStoryFlag`, the lawyer's plate in the
  campaign with its `GO TO LAUNCH PAD`, story flags in the save.

**Scarcity is content, not this design.** The owner means the start to be poor enough that a player
sends one miner; that is a balance pass on the opening stock and recipes, done when B ships, not a
rule here. Multi-bot trips stay fully supported.

### 15. Where the code goes

- **Core:**
  - the hangar archetype;
  - the docks' `hangar` placement, `craftBays`, `botLimit`, `bot`, `unlock` and `storyLocks`;
  - bot acceptance, beside `WorkpieceAcceptance`;
  - the launch count and the hangar withdrawal;
  - the return's split reservation;
  - `RecordStoryFlag`;
  - `SiteWork`'s rounds;
  - story flags in the state;
  - save version 5 and its upgrader.
- **ShellModel:**
  - `LaunchComposer`, the screen's state and rules: type, site, bays, the pre-filled count, the
    estimate from `SiteWork` and `TripClock.TripLength`, and the command. It is tested on the
    shipped vessel as `ComposerModel` is;
  - `StoryPlates`;
  - the per-bot timelines.
- **Shell:** the bay placement rule.
- **Godot:**
  - `LaunchHoloscreen` under `scripts/ui/launch/`, rendering what the composer says, as
    `OperationsFocus` renders `ComposerModel`;
  - the hangar's card.
- **Content:**
  - the hangar node and its place on the graph;
  - the factory-to-hangar lines;
  - the new fields.

## What is left to the builder

- **Copy:** the exact words of the reasons and readings.
- **Layout:**
  - the screen's proportions, within the mockup;
  - the hex window's crop;
  - the hangar card's place on the grid, as long as the edge router's crossing bound holds.
- **Craft art:** how the bay anchors are drawn on the craft, or a dedicated craft drawing for the
  screen.
- **Tests:** test names, and how the per-bot timeline is split across files.

## Calls made

- **Double-click.** Double-clicking a built pad's card opens the screen.
- **The briefing command.** `GO TO LAUNCH PAD` selects and frames the first idle built pad and opens
  its inspector, never the holoscreen itself.
- **The halo.** The selected card's halo pulses once, then stays steady.
- **One hangar.** Both pads share it, and it is built from the start with room for 6 bots
  (`capacityPermille` 30).
- **A full hangar.** It stops the next bot at the factory's belt head, reported as a full
  destination.
- **CONFIRM never builds.** A bay takes only free bots already in the hangar.
- **Remembered selection.** It is derived from the last mission of the kind, not stored.
- **Story locks.** They are a scenario flag, so Free play and the demo open everything.
- **The lawyer's text.** It moves to one shared ShellModel source.
- **Saves.** Version 4 is refused, not upgraded.

## Decided in building (Step A)

These were settled while `docs/superpowers/plans/2026-12-13-launch-holoscreen-a.md` was built, each
where the design left a choice open or the build showed it was wrong. Step B's and step C's are in the sections
that follow, and the decisions above bind them.

- **The four questions the planner raised, as answered.**
  - A pad's hangar is authored on the scenario facility beside `localStorage` and not inside
    `placement`, then seeded onto `FacilityInstance.Hangar` and saved. The engine is built from
    `(catalog, state)` alone and placement never reaches a save, so the link had to be state. A saved
    dock that names another hangar than the scenario's is reported as drift.
  - Decision 11 is built as written: every save below version 5 is refused before the upgrade chain
    runs. The three existing upgrade steps are kept, unreachable and documented as such, and the tests
    that loaded a version 1 or 3 save became refusal tests.
  - The demo's copy changed only where a sentence named a control A removes (LOAD, SITE, "put the bot on
    the pad"). Its directives still keep their ACKNOWLEDGE.
  - A hangar accepts bots and nothing else (`BotAcceptance`, with `ItemAcceptance` asking it and
    `WorkpieceAcceptance` together), and a draft that sends anything else there says
    `BotNotAccepted`, in the hangar's sentence.
- **Bay 2 reads `CLOSED · ONE BOT PER TRIP`**, at every site, because every trip takes one bot in A.
  Step B replaces it with `CLOSED · SITE LIMIT n` where a site's limit closes a bay.
- **`GO TO LAUNCH PAD` is used only by the Debug menu** (debug builds), so the command can be exercised
  and photographed. No briefing carries it until C, where the lawyer's plate does, and the demo's directives keep their ACKNOWLEDGE,
  because the command would change the rehearsal's route. It never opens the holoscreen.
- **The screen does not pause the vessel.** It holds the accelerators, which is all Decision 3 asks, and
  Space does nothing while it is up.
- **The halo's two constants** are `SelectionHalo.PulseMs` 600 and `SteadyPermille` 600, tuned on screen.
  It pulses once on a change of selection and is settled on a restore, so a view change does not pulse.
- **The hangar stays under the Launch Pads, and the router learned a detour for it.** The facing sides
  could not reach it from the factory column without 16 crossings against a bound of 5, and moving the
  hangar off the pads was the alternative. `GraphRouting` offers each elbow the way round its source and
  keeps it only where the whole layout crosses strictly fewer, so no other route moved. The detour is slow
  enough that `GraphRouting.Remembered` answers a repeat layout from memory.
- **The vessel's power budget did not move.** The hangar's lines draw 100 each, so a fully built vessel
  stands at 9,800 of 10,000, and the energy capacity is unchanged.
- **The hangar card lists bots only**, as `EXTRACTION BOT ×2`, because the snapshot lists every item in
  every storage and a hangar can never hold the rest.
- **A site's `requires` is at most one entry, one whole bot**, checked by the loader (Decision 7 at one
  bot).
- **The holoscreen is framed over the centre view and the console**, so the inspector stays visible,
  where the mockup covers the console too. It is built afresh on each opening and parks nothing.
- **A bay the player emptied stays empty; one emptied because its bot left fills again** when a bot is
  free, so a screen open while ASSEMBLE finishes does not need the bot put in by hand.
- **`ShellRoot.KeysHeld()` is the one question** for releasing the accelerators, and the demo overlay asks
  it without its own hold, or it would block its own release. A briefing acknowledged under an open
  holoscreen leaves Space inert.
- **The rehearsal autopilot waits for the screen to rise** (`LaunchHoloscreen.Revealing`) and confirms
  the launch as its own move, which names a refusal. The demo's checkpoints were re-recorded by
  the tool, and the rehearsal is clean at 1920x1080 and 1280x720 in 4:30.

## Decided in building (Step B)

These were settled while `docs/superpowers/plans/2026-12-14-launch-holoscreen-b.md` was built, each where
the design left a choice open or the build showed it wrong. Step B shipped `craftBays: 2` on the dock,
`botLimit: 2` at the Shallow Rift and `botLimit: 1` at the Native Strata Archive, a crew on the launch
command read back from the mission's manifest, rounds of sorties, a miner drawn per bot, and the bay
placement rule. A world that launches one bot is byte-identical to step A, with the replay's 48 scripts
identical and the demo's checkpoints unchanged. Saves stay version 5 and nothing was added to the world.
Step C's decisions are in the next section.

- **A dock that never authored bays has one** (Ruling TB1-2). `FacilityArchetype.CraftBays` is nullable
  like `CraftHold`, null only on a test-built dock, and the launch and the composer both read null as one
  bay, as every launch did before. The loader requires it on every `mission_dock`, so nothing shipped can
  reach the fallback.
- **The manifest is the site's `requires` grouped by item and summed, times the crew** (Ruling TB2-1). The
  launch's own check already sums an item listed twice, and the manifest should say what left. For a site
  with the one entry the loader allows, it is what it always was. The crew is the bot items' quantity in the
  manifest, so it is stored nowhere else: a count beside it would be a second copy a load could find
  disagreeing, and Decision 11's save version did not have to move.
- **A launch limited to one bot says so in words** (Ruling TB2-2). A count outside `1..min(botLimit,
  craftBays)` is refused before the stock is read, and where the most is 1 the sentence is `'{pad}' can send
  only 1 bot to {site}.`, because the plan's `1 to 1 bots` reads as a typo. Past 1 it is `can send 1 to {n}
  bots to {site}.`
- **The Rift's second dock stands starboard, below the first** (Ruling TB3-1). `dock_2` is at (230, 198),
  on `dock`'s side of the craft and 48 units under it, about one drawn miner's height. Mirroring `dock` to
  port, as first asked, sent all six legs of lane 1's flights through the craft's hull; of the starboard offsets
  tried, only this one clears every rock on every leg to every stand-off. Only two docks are placed, which
  the shipped limits need.
- **A bay the content closes, and a count of bots aboard** (Ruling TB4-1). At a site that requires no bot
  the closed bays read `CLOSED · SITE LIMIT 1`, the kernel's limit there, and not the craft's
  `min(botLimit, craftBays)`, so no closed bay promises a limit the kernel does not hold. `SAVES NO TIME` is
  judged by a bot's place among the bots aboard and not by its bay number, so emptying bay 1 does not make
  the bot in bay 2 a second one. `FlightPlanStage` takes the composer's bay count (`Bays`) and is not
  told one by the craft's sidecar, so the boxes stand for the bays the composer has. A cancelled mission counts toward the remembered crew of Decision 9: a trip
  called back while preparing still says what the player meant to send.
- **Bays 3 and 4 stand starboard of bays 1 and 2, not to port** (Ruling TB5-1). The plan's second column
  further to port was a plan defect: with the shipped boxes a port column's leaders ran at its box's height
  straight through bay 1's or bay 2's box. `BayLayout` follows the 4-bay mockup, which puts them above and
  below the hull in a column starboard of the first pair, clear of the route that leaves the cradle at
  mid-height. Decision 6 asked only for a second column that keeps the route clear. A collision is reported
  and nothing is moved, and a bay the sidecar gives no anchor is a named `NoAnchor` problem. The shipped craft
  has two bays, so the second column is not yet drawn, and a four-bay craft must also move the boxes of
  bays 1 and 2.
- **Details of the screen the design left open** (Ruling TB5-2). The box's point is `(int X, int Y)?`,
  the coordinate type the loadout stage already uses, because `ScenePoint` is a static class. `TripBar`
  draws the one-bot trip as a dashed ghost with a tail to `1 BOT 3:30`, which Decision 3's mockup shows and
  the plan did not list. `StageProblemKind.NoAnchor` is appended to the enum. A bay emptied with LEAVE
  EMPTY reads as an untouched one (ADD A BOT, or ASSEMBLE ONE IN ROBOTICS when none is free), because the
  composer gives the two the same note.
- **The feed's camera and the card's crop keep following the first lane** (Ruling TB6-1). Decision 6 asks
  for a miner per bot, not a reframed camera; `MissionScene.Focus` is unchanged, and the wide feed shows
  both rocks at the shipped sizes. The cost is that on a narrow feed or a card, which is a calm still, the
  second miner may be out of frame while the words say `2 BOTS`. The alarm ring belongs to the first lane.

## Decided in building (Step C)

These were settled while `docs/superpowers/plans/2026-12-14-launch-holoscreen-c.md` was built, each where
the design left a choice open or the build showed it wrong. Step C shipped `unlock` on a site and
`storyLocks` on a scenario (allowed beside `basedOn`), `StoryLock.ClosedBy` as the one test the kernel and
the composer share, the world's `StoryLocks` and `StoryFlags`, the `RecordStoryFlag` command, the launch's
refusal of a closed site, the lawyer's plate on the campaign intro's glass with `GO TO LAUNCH PAD`, the
Vessel menu's *Lawyer's request*, and the holoscreen's dashed locked mission type. Only the Introduction has
locks, and only the Native Strata Archive waits, for `lawyer_request`. Saves stay version 5 with two new
required fields, and Free play and the demo are unchanged.

- **The save grew two fields, and the replay's reports moved by one line** (Ruling PC1). The final-save
  SHA-256 differs in every report because the save now writes `storyLocks` and `storyFlags`. The two
  report sets, diffed with that one line stripped, are identical for all 48 script and policy runs, and removing the two
  fields from a head save and hashing it gives the base's SHA exactly. A SHA-only diff could otherwise hide
  a real change in behaviour; the stripped diff rules that out.
- **The checkpoints were re-recorded and changed by those two fields alone** (Ruling PC2). Content-only
  and shell-only work (the loader, the composer, the plate) left the replay and the checkpoints
  untouched; only the task that changed the save re-recorded them, and each world file differs by
  `"storyLocks": false` and `"storyFlags": []` and the comma the JSON then needs. The director's files are
  byte-identical.
- **The flag's event is in the Planning category, with one line in the event log** (Ruling TC2-1). There is
  no story category, and adding one would change the log's filters; the event carries the flag as its
  subject and is tagged `STORY`. The command refuses a flag outside the id pattern, or a null one, in the
  same words as one no site waits for, and the lock check in the launch comes before the under-way check,
  so a closed site on a busy pad reads as closed. A flag no site waits for is drift, reported at
  `storyFlags` by name.
- **A refresh moves a closed choice to the first open one** (Ruling TC3-1). A composer built before its
  first snapshot opens on the first kind; the refresh that reads the locks moves it to the first open kind
  and its first open site. `ChooseKind` and `ChooseSite` return false for a locked choice and still throw
  for one that does not exist, `KindLock` names the flag of the kind's first site, and where nothing is
  open anywhere the choice stays and the kernel's refusal speaks. None of this is reachable on shipped
  content beyond the first case.
- **The plate's footnote and its guard are the builder's** (Ruling TC4-1). `CampaignIntro` takes a `note`,
  because its footer named the Introduction, and the lawyer's plate says `VESSEL MENU › LAWYER'S REQUEST
  SHOWS THIS AGAIN`, which is copy the owner may reword. A session guard (`_lawyerOffered`) lets the plate
  open once per shell, so a kernel refusal of the flag cannot reopen it every frame. The Vessel menu calls
  the plate's opener directly, as *Return to start screen* and *Quit* do, and not through a new
  `ShellActions` command, and the plate does not switch the centre view, because its own button does.
