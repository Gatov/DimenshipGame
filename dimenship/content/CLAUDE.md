# Content pipeline

Loaded when editing the JSON content under `dimenship/content/`. The loader itself is `src/Dimenship.Core/Content/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

- Content is JSON under `dimenship/content/` (inside the Godot project, because `res://` is that
  directory and content outside it is content the export never sees).
- `manifest.json` lists every catalog file and every scenario. **A catalog file listed must exist**,
  and the required set is fixed in `JsonContentSource` rather than inferred from the manifest.
  There are two scenarios and the start screen names both (`ShellContent`): `campaign`, which the Campaign door
  starts under the director, and `default_vessel`, labelled *Sandbox*. Scenario ids are
  unique across files, because a save names its scenario by id.
- **A scenario may take another's vessel whole with `basedOn`** instead of copying it, which would
  drift. Beside it only `id`, `label`, `notes`, `intro` and what is the campaign's are allowed: `storyLocks`, `unfinished`, `bots` (which replace
  the base's) and `startSeed` (which is never taken from the base). One level only. The
  linker resolves it into an ordinary `Scenario`, so nothing downstream knows. A scenario may carry an
  `intro`: optional, plain, length-checked text the kernel never reads, carried for the shell's
  campaign intro. Each paragraph is `{ text, art? }`, at most four; `art` names a drawing, never a
  path (`StoryArt.PathOf`). **No shipped scenario has an intro today**: the Introduction, which was
  `basedOn: default_vessel` plus the story's four intro sentences and `storyLocks: true`, was removed
  because Campaign's first plate tells the same opening
  (`docs/superpowers/specs/2026-12-14-start-screen-design.md`, Decision 1). `campaign` is
  `basedOn: default_vessel` plus `storyLocks: true` and nothing else. The loader keeps `intro`, tested
  over in-memory trees, for a guided scenario a later design may want; a shipped intro would be a
  second copy of the story's opening to hold to `PublisherDemo`'s by a test.
- **The story lock** (launch holoscreen spec, step C). A site's optional `unlock` names a story flag, and
  a scenario's optional `storyLocks: true` makes the sites hold to them; it is a bool and not a number,
  and is allowed beside `basedOn`. **Only Campaign has locks** (the `campaign` scenario), so Sandbox
  opens every site and behaves as it did before them (its saves carry the two fields, `storyLocks` and
  `storyFlags`, which moved the replay SHA lines once). In Campaign the Native Strata a day behind waits for
  `lawyer_request` while the Rift has no `unlock`, and **the demo's lawyer chat records it as it is
  acknowledged** (`Beat.RecordsFlags`, asked through `Beat.FlagsToRecord` by the overlay, through the
  `DemoPorts.RecordStoryFlag` port, and by `DemoPlaythrough` alike), so Investigation is dashed on the
  holoscreen through the Rift's trip and opens for the evidence bot's beat. The checkpoints are
  recorded on `campaign`, and from `06-evidence_bot` on they hold the flag. A malformed `unlock` is a collected loader error naming
  `strata[i].unlock`, and a site's `unlock: null` reads as absent. A flag is only a gate: nothing in
  content says when it is recorded, which is the shell's (*Expeditions* in the kernel's notes, and `LawyerRequest`). **A purpose and a fitting that is no tool may
  name a flag too** (drone swarm spec, Decision 20; `CheckUnlocks`), and the loader holds what waits together: some site waits for the
  flag, or nothing could record it; a site of a purpose that waits names the same flag; and a basic set of a purpose that is open holds no
  part that waits. A tool may name none, since it waits with its purpose, and a program has none to name. **Everything of a fight waits for
  `ship_wreck`**, which the campaign's DIRECTIVE 11 records, two lessons after the demo's end, so nothing of it shows in the demo (`LockedFightTests`).
- **A site may have to be found** (`2026-12-29-computer-scans-for-sites-design.md`, Decision 5): `"scan": { "goodForTicks" }` on it. An optional
  `after` names a site above it that has a scan too and whose drones teach something; this one is found only once the vessel has learned something from them. A computer's `scan` is `workTicks` and an optional `unlock`, a story flag that need be no site's (`StoryLock.IsWaitedFor`;
  shipped, `recon`, which the campaign's DIRECTIVE 10 records). `goodForTicks` counts from the find, and only stops new launches (`SiteLocation`).
- **A scenario may open with bare slots** (unfinished vessel spec, Decision 6),
  in any scenario and beside `basedOn`. `unfinished`
  (`{ material, prices, linesLeftUnbuilt, slots: [{ facility, supplyLine, history }] }`) names the
  slots that open as bare hull. The linker applies it to the linked vessel (`WithCampaign`), so a based
  scenario's are checked against the vessel it takes, and one that gives none opens with its base's. It refuses, by
  field: a slot built at start, listed twice or with no construction unit; a supply line not from the
  hold to the slot's buffer; a price count other than the slot count; a price not positive, not whole
  units (prices are milli-units) or lower than the one before; a material a slot's buffer refuses; a
  line left unbuilt that is authored built (preparation never unbuilds one, and the seeder does not force
  it: the shipped two are authored unbuilt by the default vessel); a blank history; and any
  `initialTransfers` entry on a line touching a bare slot, the base's included (the line opens unbuilt,
  and the material sent that way would pass round the kernel's surplus refusal). **`default_vessel` names
  the four bare slots and their prices for both scenarios**, because that is how the game opens. Opening
  stock is a storage's own `initial`, and a based scenario takes its base's. A question that needs a second factory at tick 0 asks for
  `Scenario.WithReadyHull()` (a replay script's `readyHull`, the tests' `Shipped.ReadyHull`). `synthesize_basic` (100 kg of Void Dust, the item `hydrogen`, for 20 kg of Basic Metals) is
  shared by every scenario and is the second source in `basic_reactor`, used whenever metal is needed and
  the hold has no Matter Mix for a run (`2026-12-18-reactor-program-design.md`, Decision 3).
- The loader runs in two phases: **parse** (malformed JSON, unknown field, fractional number)
  then **link** (resolve every id and enum name, check every invariant).
- **Errors are collected, not thrown on the first one.** An author fixing eleven dangling ids should
  see eleven messages, not eleven runs. The engine constructor still throws, because a constructor
  is meeting a programmer.
- A content load failure in the game is **fatal and says so** (`ShellContent`), never limped along.
- `catalog/strata.json` is no longer empty: it ships the publisher demo's two sites, the Shallow
  Rift (mining) and the Native Strata a day behind (`native_day_behind`, investigation: a stratum where
  home's night of the murder is still to come). A site may carry an optional `unlock`, a
  flag id of the catalog id pattern, which the day-behind site sets to `lawyer_request`: see the story lock below. A site's `kind`, `purpose` and
  `transitTicks` are required (`travelTicks` is gone, and the loader refuses it), and so is
  **exactly one of** `workTicks` (a timed site, the day behind) and `field` (a rock field, the Rift:
  the rules a trip's rocks are grown by and never the rocks, `FieldRules`, seeded rock field spec, Decision 2). A field's
  `kind` is the kind of target its rocks are (required, a kind in `targets.json` that declares no property but `load`, and
  one the site's `purpose` lists in its `targets`); with it go the sizes a rock may have, the least the field holds in all, the
  fewest and most rocks, how near, how far and how far to either side they lie, the least gap between two, how far off a
  bot stands, `unloadTicks` and `workLimit`. **The loader refuses rules it cannot always grow a field by, and numbers a trip
  could not be worked out with**, so no launch can fail for its seed or stop the game: whole kilograms throughout, a rock at
  most 1,000,000 kg, at most 64 rocks, distances at most 500,000 mm, a stand of 1,000 mm or more, an unloading and a
  flight's turning at most 3,600 ticks and the work limit at most 900, past which the drawn moment is no longer exact
  (`FieldRules`' constants). `purpose` is the work the site takes bots for: a purpose's id, or `""` for a site that takes no bot, never omitted, and refused empty
  at a field, which bots work. A field has exactly one yield, which names its item, and what its bots carry, cut and fly at
  is worked out from their fittings (`BotReading`). **A field may hold a `swarm`** (drone swarm spec, Decisions 1, 9 and 10;
  `JsonContentSource.Swarm.cs`): `kind`, `program`, `distance`, `ring`, `fewest`, `most`, `near`, `far`, `sprintTicks`, `scrapKind`,
  `loadsPerTick` and `drone` (`acceleration`, `weapon`, `strength`, `scrap`), each required. Such a field may leave out all ten numbers of its rocks, from `kind` to `stand`, and then
  yields a quantity of 0; one of them given asks for the rest. Its drones stand inside the ring and the ring stops short of the
  craft, there are at most 32, and every tool for the site's purpose is a weapon.
  **Every fitting a bot sent there may carry has a `strength`**, which is asked of nothing else. Where a drone
  leaves scrap the site's one yield is the Scrap item, whether or not it has rocks, and its purpose targets the `scrapKind`. Shipped, the `ship_wreck` and the `lost_freighter` have one and no rocks. **Their numbers, the weapons' and the presets' are tuned together** (`docs/design/balance.md`, *Fights*), and `FightNumbersTests` fails on a retune that makes one preset, one changed line or one bot alone enough at both. The Rift's fields hold
  at least 16,000 kg, twice the craft hold, so a trip ends when the hold is full
  and never by running out of rocks. A `mission_dock` archetype requires a positive `craftHold` (the most its
  craft brings back, and where a field trip stops) and no other archetype may carry one. **A `mission_dock` likewise requires a positive `craftBays`** (launch holoscreen spec step B: how
  many bays its craft has, each holding one bot, so the most one trip from it may carry), refused
  elsewhere, and **every site requires a positive `botLimit`**, the most bots the site takes. Both are
  required and never defaulted, so a site cannot quietly take a crew no one chose; the shipped dock
  authors `craftBays: 2`, the Shallow Rift `botLimit: 2` and the Native Strata a day behind `botLimit: 1`. A
  launch's count is `1..min(botLimit, craftBays)`, and a site that takes no bot names none.
- **The kinds of thing a bot can target are content** (`catalog/targets.json`, target picker spec, Decision 2). Each
  kind has an id, a label and `properties`, each a `number` with a `unit` (`kg` or `m`, milli-units, or `count`) or a
  `tag` with its `values` and no unit. `distance` and `locks` are the engine's for every kind and a kind declaring either
  is refused. A purpose lists the kinds its programs may target in its `targets`; an unknown kind is refused. Shipped are `rock`, with its `load`, and the fight's `enemy` and `scrap`.
- **Tactics are content too** (`catalog/tactics.json`; fighter programs spec, `2026-12-29-fighter-programs-worth-writing-design.md`, Decision 19): an
  id, a label and the `maneuver` the kernel has for it, at most one a maneuver. A purpose lists its programs' in an optional `tactics`, and a program
  that sets one its purpose does not list is refused by path, so a miner's and a facility's have none. **`range`** (`least` and `most`, percent of the weapon's best
  range; Decision 11) is what a program may say with it, `"percent"` on the step. Only a maneuver that holds a distance may have one, and a percent past it, or on a tactic
  without, is refused by path. `most` is one of the fights' numbers: past it a Rail Gun is hardly shot at (`docs/design/balance.md`, *Fights*).
- **`"find": true` on a tactic, or on a property of a target kind, says that a vessel has to find it** (the same spec, Decision 20). `if any`, `target distance`,
  `drop target` and the number on a tactic are the kernel's own to mark (`ProgramFinds`). What no site's swarm uses could never be found: marked in content it is refused, and one of the four is then open. What a site teaches is what its swarm's program uses and is authored nowhere
  else. A preset that uses a find ships like any other and is listed once the vessel has it all.
- **Frames, fittings and purposes are content** (bot equipment spec, `2026-12-25-bot-equipment-and-robotics-design.md`,
  Decisions 1 and 3; the loader's half is `JsonContentSource.Bots.cs`). A bot's item requires a `frame`, refused on anything else:
  its letter, `size`, volume, mass, power, cost, work, energy and `sockets`, each a `name` and a `kind`, at most one tool and one thruster.
  **`size` is `small` or `large`, and a fitting's optional `size` is the one it goes on** (`2027-01-02-frame-sizes-design.md`; absent is any); a new part needs a row
  in `FrameSizeTests`, and a work no tool of a frame's size does has no basic set there.
  `catalog/fittings.json` holds what goes in them: `tool` is authored exactly on a tool and `thruster` exactly on a thruster, and
  no fitting is an item. `catalog/purposes.json` holds the work a tool is for: its letter, its `targets` (required, may be empty)
  and at least one basic set, at most one a frame, held to `BotBuilds.Fault` as a player's build is. A cost is in items that weigh
  something and are no bot, and a catalog with fittings needs a Scrap item. Caps are `BotPartLimits`' and
  `FieldRules.LongestTicks`, so no sum of a reading wraps. **A tool whose purpose has targets cuts at least 1 or is a `weapon`** (`bestRange`, the distance its bot circles at, `farRange`, `damage`, `fireTicks` and `turnSpeed`, in millionths of a radian a tick), or its bot would stand at a rock to the work
  limit, and **no thruster may fly a frame, bare but for itself, past `FieldRules.LongestDistance`** a tick squared, which is as far as `Flight`'s sums hold. A catalog with no bots leaves both files' lists empty. **What a
  bot can do is read from these and nowhere else**: an item's `mining`, `letters` and `targets` are refused as unknown fields, and so is a schematic that makes or takes a bot. Shipped: two frames
  (`hauler`, large, and `surveyor`, small), four thrusters, three power fittings, a laser, a camera, two weapons, an armour plate and camouflage; nothing fits a `sensor` socket yet.
- **Camouflage is a defense fitting that is no armour** (`2026-12-29-camouflage-design.md`, Decisions 1 to 3): `"camouflage": true`, refused in any other
  socket. Code that means armour asks `FittingDefinition.Part` and never the socket's kind. A timed site's optional `disguise` names a
  pattern of `catalog/patterns.json`, refused on a field; a new look is a pattern and no new part. **Its optional `gravity`**, refused on a field too, takes no bot without a
  thruster that `hovers` (`2027-01-02-frame-sizes-design.md`, Decision 8).
- **The hangar and the bot tier are content** (launch holoscreen spec, Decisions 1 and 2). `storages.json`
  ships a `hangar` archetype (`capacityPermille` 30: six bots, the arithmetic is in its notes), the
  default vessel a placed `hangar` node under the Launch Pads and between them (one for the vessel, not
  one per pad, built from the start) and six `hangar_link` lines, one each way between it and each factory's buffer, since a refit
  takes its bot there and back. Every
  mission dock's scenario facility names it with `hangar`, and the loader requires one on every dock.
  `items.json` requires `bot` on every item, and a bot is none of the other tiers. The letter of its frame and of its tool's purpose
  begin the name a new one is given (`HM-K8`); the name is then the bot's own and saved, so editing them renames no bot of a campaign under way. Every other item a recipe uses
  is stored in the hold; there is no `workpiece` field, and the loader refuses one as an unknown field.
  **`items.json` likewise requires `unit` on every item**, exactly `"kg"` (a weighed material: matter mix, void dust,
  basic metals, technical materials and scrap) or `"count"` (everything else, the bots and construction units
  included), read into `ItemUnit` and never defaulted, so a new item is never written in a unit nobody chose. It is display
  only, applied in one place (`ItemQuantity.Format` / `Short`), and changes no quantity: every amount is still milli-units.
  **A counted item a factory consumes requires `pieceWeight`** (milli-kg per piece, positive; refused on a `"kg"` item),
  because a cancelled run is scrapped by weight (room programs spec, Decision 9), and `ItemDefinition.WeightOf` throws
  for a counted item with none: shipped, a component is 5 kg and a robot module 20.25 kg. Two more fields are optional
  and default to false: `scrap` (the item a cancelled run's half-made work becomes; at most one item, read as
  `ContentCatalog.Scrap`, and it must be a `"kg"` item and not a bot, since a cancel adds its inputs' weight and sends it
  home to storage) and, on a schematic, `byRequestOnly` (never chosen by the order planner; shipped,
  `recycle_scrap`, 80 kg of Scrap for 72 kg of Basic Metals at a reactor, so the planner never turns scrap back into
  metal behind the player's back). **There is no `ejectable` field**, and the loader refuses one as an unknown
  field: the player may eject any item in storage (room programs spec, Decision 5), so content marks none. A
  bulkhead is one factory run of 800 kg of Basic Metals and four Components.
  `hangar_link`'s `standingPowerDraw` is 100 and the vessel's energy
  capacity did not move for it: the power budget is the owner's balance knob, and a new line does not move it.
- **A scenario may open with bots** (`bots`; bot equipment spec, Decision 1): each names its `hangar`, its `frame`, and either a `purpose`, whose basic set it takes, or
  its own `fittings`, never both. A bot in a storage's `initial` is refused, since stock says nothing of what is fitted, and so is anything else in a hangar's.
- `catalog/programs.json` holds the **programs** (`2026-12-18-facility-programs-design.md`), read into
  `ContentCatalog.Programs` in file order as `FacilityProgram` trees (`src/Dimenship.Core/Programs/`). An optional
  `swarmPrograms` beside them, by the same rules and with no id of theirs, is what swarms run (`ContentCatalog.SwarmPrograms`):
  every list the player reads is built from `Programs`, so none has to leave one out. Each is `for`
  one kind of facility (`factory`, `matter_reactor` or `mission_dock`) or the purpose of a bot's tool, by its id
  (`mining`), and **the first for a kind is what that kind starts on** (for a purpose, what a new bot of it starts on until
  the player sets another). A bot's actions are `target`, `tactics` (a tactic's id, with an optional `percent`), `drop` (`target`) and `return` (`craft`), and its conditions `any` (a `kind`, and `stages` that
  are where lines alone), `target_distance` (`compare` and `amount`, milli-metres), `no_target`,
  `carries_cargo`, `at_craft`, `cannot_fire`, `cargo_fill` (`compare` and `percent`, of what the bot can carry) and `armour` (the same two, of
  what it left with), and no other. A pad's
  are `stock`, `storage_fill` (both Resource Storage, as for every facility) and `carries_cargo`, which asks its own hold. A program is `rules`, which may be empty for any kind; a rule is a
  `name` (1 to 24 plain characters, unique in any case) and a `body` of steps, with no kind: what a rule may hold is
  the program's type's (`unload` for a pad alone), and the rules run top to bottom, a later action overwriting an
  earlier one (`2026-12-21-named-rules-design.md`). A rule written with `"rule"` is refused at that field. A step is exactly one verb: `if` (a condition, `then` and optionally `else`), `exit` (`here`; nothing may follow it
  in its list, nor any rule a rule holding it directly),
  `job` (`product` with an `item`, or `ordered_work`; `size` is `exactly` or `up_to_need`, with
  `fullRuns` or `amount` in milli-units, or `all`; `all` is queued work's alone, and queued work takes no `amount`), `load` (`job_needs`, or `item` naming one) or `unload` (`this`). The conditions are `no_job`,
  `ordered_work` (the player reads `queued work`), `job_needs_material`, `job_lacks_material` (what is set aside for the job is
  less than one run of it), `job_is_ordered_work`, `need` and `stock` (an `item`, `compare` and `amount` in
  milli-units), `stock_for` (an `item` and `runs`) and `storage_fill` (`compare` and `percent`). Any other word, one
  a program of that type has no meaning for, and a product or source the kind has no recipe for are collected errors
  naming their path (`programs[0].rules[0].body[0].then[0].job`); `ProgramCheck` is the one judge, for content, saves
  and the player's commands. The text is printed from the tree by `RuleText` and run from it by `RuleRunner`, which
  names no program id, so a new program is JSON only, and a program the player writes is saved in this same form.
  Shipped: `basic`, `full_load`, `basic_reactor` (each `Choose a job` and `Load for it`; the factories' two make only what is
  queued and the reactor's takes its queue before any need, `2026-12-25-tasks-book-their-material-design.md`, Decision 4; no
  shipped program makes a factory's parts, and adding one is the owner's to decide), `empty` and `nearest_rock`
  (mining's: `Go home`, `if carries cargo / return to craft / exit`, and `Find`, `if no target / target = rock` with `stages` `[ { "sort": "distance", "order": "low" } ]`). A
  target's `stages` (optional, none when absent, always written) are each exactly one of `where` (a property, `compare`,
  and an `amount` in milli-units for kg and m or a plain count, or a `tag`) and `sort` (a property and `order`, `low` or
  `high`); the old `"target": "nearest"` and `locks` are refused. The program that prefers a free rock is not shipped:
  the campaign's DIRECTIVE 9 has the player write it. The evidence bot's mission is pre-coded
  (`SiteTimelines.DayBehind` in the shell model) and none of these. A scenario authors no tasks: `initialTasks` is refused
  as an unknown field, and only `initialTransfers` (standing hauls) remain.
- **A recipe is one lot's, the least of the product made at once** (`docs/superpowers/specs/2026-12-27-batch-size-from-energy-design.md`, Decision 2): its `output`, what that
  takes and its `energy`. How much a run makes is worked out from the machine's `runEnergy` and is stated nowhere, so a recipe rewritten for a bigger lot changes the
  least a player can make and not the price. `runTicks` and `runEnergy` are required on every archetype but a dock, which may have neither. A product
  counted in pieces has a lot of whole pieces, or it is refused by path.
- Each JSON file carries a `notes` field explaining its own conventions — read it before editing.
- The test project copies the shipped tree beside the test binary, so the fidelity test reads the
  same files the game will. Every other loader test builds its tree in memory.

## Content gotchas

- A route's `lengthTicks` lives on the **scenario route**, not on the transport archetype: it is
  physical distance, and the four hold-star legs share two archetypes without sharing a distance.
  The shipped vessel's lengths were the Manhattan distance in grid cells between the two cards a
  route joins on the six-row layout, and **neither the four-row layout nor the hub layout that
  replaced it changed a length**: the schematic is a diagram, not a map to scale, and re-deriving the lengths would have moved the economy, the demo's
  checkpoints and every replay hash for a change of drawing. It is optional and defaults to `1`;
  below `1` is rejected.
- A placement may carry `span`, the columns its card covers from `column` rightward (optional,
  default 1, below 1 rejected). It is how the shipped vessel draws Resource Storage and the Hangar
  as wide cards the facilities stand against. A span claims every cell it covers, so a card inside
  one is the same "both sit at" error as two in a cell. And the loader holds the **reach rule**: a
  route between a spanning card and a card in the row directly above or below it, and a dock's
  `hangar`, are refused when the narrow card's column lies outside the span, because the shell joins
  those two by a straight stub and the stub would miss. Two rows apart is not held. So a facility
  added at a new column fails the load until both spans are lengthened, which is the reminder.
- **`catalog/computers.json` holds the computers** (`docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md`, Decision 2): `capacity`, `perProgramStep`,
  `simulation` and `research` in thousandths of a micro-core, a `scan` (above), and `powerDraw` and `powerPerCore`, the draw to be on and for each whole micro-core in use.
  The first one's capacity follows a rule (Decision 8) that `ComputerSizeTests` holds, and its message says which capacities are allowed.
- **A scenario's `computing` is the vessel's computer** (optional; a vessel field, so refused beside `basedOn`): `column`, `row` and `badge` as any
  card's, with no `span`, and `model`, a computer's id. Its cell is held to the "both sit at" rule. The loader counts a full computer's draw in its check
  that what stands fits `energyCapacity`.
- **`coresStanding` and `coresWorking` are required on every facility**: what it uses once built, and what it adds at work. `coresWorking` is 0 on a mission dock, which is never at work,
  and above 0 on all else.
- Adding an item, facility, schematic or scenario means editing JSON in `dimenship/content/`, not
  C#. The vessel is content; there is no longer a hand-written `WorldDefinition` to construct one
  from.
- **A demo trip is timed for ×5, and the two sites are authored to it** (Plan 5). A trip is
  `LaunchPreparationTicks + 2 × transitTicks + workTicks` (`TripClock.TripLength`): 250 ticks to
  the day behind, 50 s at `MissionPace.DemoSpeed`, and at the Rift as many as the trip's field and programs make it.
  `EveryTimedTrip_PlaysInThirtyFiveToFiftyFiveSeconds_AtTheDemoSpeed` holds a timed site to 35 to
  55 s, `TheTypicalTrip_…` the middle of 200 fields (260 ticks with one bot, 188 with two; 257 and 185 over 2,000) and `TheDemosOwnTrips_…` the
  fields a new game meets first and second (267, then 217 with two), so a retune of `strata.json` or of the mining set's fittings
  changes them, and the checkpoints are then re-recorded. `DemoSpeed` must stay one of `SimulationDriver.Speeds`, which ShellModel cannot see.
  A timeline is laid out in permille of the work span, never in seconds, so a retune stretches the
  animation with the trip and the craft still lands as it ends.
