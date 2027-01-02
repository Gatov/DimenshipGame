# The launch holoscreen

Loaded when working under `dimenship/scripts/ui/launch/`. Its model is `LaunchComposer` in `src/Dimenship.ShellModel/Launch/`.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

- **A pad's LAUNCH opens the launch holoscreen, and the launch is chosen and confirmed there**
  (`LaunchHoloscreen`, `scripts/ui/launch/`; `docs/superpowers/specs/2026-12-13-launch-holoscreen-design.md`
  Decisions 3 and 12). It renders `LaunchComposer` as `MakeControls` renders `MakeHereModel`: a choice
  sets state, a refresh follows against the latest snapshot, and the view draws what the model says.
  The player picks the mission type, then the site, sees the craft with its bays (placed by `BayLayout`),
  the hangar's bots on a rail (two cards whole and the rest scrolled to, and down to one where the glass would otherwise grow: **the glass is one size for every mission**,
  and the list is what gives way to a type that locks, a second site or a refusal of two lines, in `FitStock`, **within the layout that finds the need**, or the glass is drawn a frame at the wrong size) and the trip as a bar (`TripBar`, drawn from the kernel's own phase lengths,
  so a timed site's bar and its trip cannot disagree; a rock field's is the middle sample's, and a fight's the site's limit; `TripWords` words all three), and presses CONFIRM LAUNCH, which issues the composer's `LaunchExpedition`
  through `ShellActions.Execute` and closes on an accepted launch; a refusal stays on the screen in the
  kernel's words. `ShellRoot.OpenLaunch` is `ShellActions.LaunchRequested`, from the pad's LAUNCH and from
  a double-click on a built pad's card, and opens it only for a built pad with no craft under way. The
  screen is a `GlassScreen` (`dimenship/scripts/ui/glass/CLAUDE.md`), as the campaign intro is, on the demo's
  projector glass at `GlassPace.Later` (reduce motion opens it whole), framed over the centre view and
  the console so the inspector stays visible. **It holds the accelerators and does not pause the
  vessel**, because the spec asks only that it hold the keys; Space does nothing while it is up, because a focused button
  would take it as a press, and Esc closes the bay picker, then the screen. A key or click during the rise
  finishes it and is spent there, the presenter's keys excepted, and `Revealing` says it is still rising.
  **While the glass rises its content is transparent, never `Visible = false`**: a hidden control is not laid out, so a wrapped sentence with no
  width yet claims a line a letter, more than the hangar's list can give up, and the glass shows far too tall for the first lit frame.
  **A row is lit or fully transparent, never between**: the craft, the thumbnails and
  the site are drawn through the projection shader, which writes its own colour and ignores a modulate, so a fade would show them whole at once;
  at no alpha at all the engine skips the row and its children. **Never wrap the stage in a `ClipChildren`**: the site's `HexWindow` is one, and
  one inside another draws its white mask over the scene.
  **A mission type the story still holds back is drawn, dashed, and cannot be pressed** (step C): in
  Campaign before the lawyer's plate is acknowledged, Investigation is a `DashedPanel` (the glass with a dashed
  `ProjectionLine` outline, a lock, the type's name, and the tag and the reason of the composer's `LaunchLock`, `AWAITING A REQUEST` and a
  wrapped sentence, `Opens when the lawyer asks for evidence.`), `Render` choosing it over the type's button
  by `LaunchComposer.KindLock`, and it takes no press. A locked site inside an open type is a disabled
  dashed button whose detail lines say the same two things and whose tooltip carries the reason. **A site that has to be found is locked in the same
  way with `NO COORDINATES`, in every scenario, and one already chosen can lock while the screen is up**: it stays chosen, CONFIRM LAUNCH is off, and its type's dashed card and its own entry wear the
  brackets and the bright name of a chosen one. The site's entry has one clipped line for the reason, so the line beside CANCEL says the whole of it, in amber and wrapped
  (`LaunchNote`, which chooses between the reason, the mission's note and what the launch would do), and a refusal still showing gives way to it. The screen is built afresh on each opening, so one opened before the
  flag shows Investigation locked and one opened after it shows it open, and in Sandbox no
  lock of the story's is ever drawn.
  **The line beside CANCEL says `MISSION IS UPLOADED`, lit, for an investigation with a bot aboard**, and what the bot passes for where the site names a disguise (`· CAMOUFLAGE: CEILING LIGHT`)
  (`LaunchComposer.MissionNote`), and what CONFIRM LAUNCH will do otherwise; CONFIRM LAUNCH does not read it.
  The craft's bays are authored on its drawing: `assets/missions/glyphs/craft.json` is a
  `FrameArtSerializer` sidecar, as a bot frame's is, naming each bay's anchor and its box, and
  `CraftBaysSidecarTests` holds it. **A bay is filled from its own picker** (`LaunchHoloscreen` opens
  one beside the bay pressed, titled `BAY 2 · CHOOSE A BOT`, and `Pick` calls `Fill(bay, bot)`). It lists the free bots whose tool is for
  the site's work by name (`LaunchComposer.BotsFor`, `HM-K8 · HAULER`), and one greyed `NO BOT FREE` row when there is none. A bot that cannot do the work says why in place of
  its program (`NO THRUSTER`): a field takes it and it stays aboard, and at a timed site its row is greyed. The rail lists every bot in the hangar and puts what a launch refuses under a dark veil, with the reason bright over it (`CardVeil`, which the bay picker lays on a refused bot too; `WAITING FOR REFIT`, `NOT FOR MINING`); an empty
  open bay says `ADD A BOT` when a spare is free and `ASSEMBLE ONE IN ROBOTICS` when none is, a closed one
  `CLOSED · SITE LIMIT 1`; an emptied bay and an untouched one read alike (Ruling TB5-2). **A filled bay at a rock field flies the
  program its bot keeps** (bots are individuals spec, Decision 5): its subline reads `PROGRAM: NEAREST ROCK`, or why its bot will stay aboard, and its picker's last
  row, `PROGRAM: …`, after LEAVE EMPTY so the bot rows keep their places, gives way to a second picker on the same
  bay, `BAY 2 · CHOOSE A PROGRAM`, listing the programs of its bot's purpose (`LaunchComposer.ProgramsFor`), built in first, the
  one it keeps marked; a pick there **gives the bot that program at once** (`ChooseProgram`, a `SetBotProgram`), whether or not the
  launch is then confirmed. There is no button under the box: the stage places its
  boxes against the craft's drawing and has no room under them. The view's own spare count only
  chooses copy and `Fill` stays the arbiter. The route's ring draws one segment for the work, thick for one
  bot and n thin concentric arcs for n, `TripBar` draws the work as one span (a run's bots keep no common rounds;
  the stage's and the bar's reading is `WORK TYPICALLY m:ss`, and a field site's detail `8,000 KG MATTER MIX` over `6 TO 16 ROCKS`), and it scales to the one-bot trip when
  a crew saves time, leaving the crew's trip with a dashed outline run on to `1 BOT 4:21` (`1 BOT ABOUT 4:21` at a field). The hangar's
  rows are its bots by name, and one aboard says `IN BAY 1`.
  **A rock field's trip is shown as a range** (seeded rock field spec, Decision 9): the field is unseen until the craft
  arrives, so the readout is `TYPICAL TRIP 3:56 TO 5:17`, the composer's `Estimate.Typical` over the sample fields
  (`TripSamples`), and everything that is one number (the ghost, the saving, the ×5 reading, the bar, the line's time
  among the rocks) is of the middle sample and says `TYPICALLY` or `ABOUT` (the saving, `ABOUT −1:19`, and the ghost) where it could be read as a promise. A timed site
  keeps `TRIP AT ×1` and its exact length. A field's thumbnail in the rail is a pebble, since its scene has no rocks before a trip. The screen adds no sampling of its own: the composer flies the samples again
  only when the site, a bay's bot or a program's text changes. `FlightPlanStage` takes the composer's bay count, and a bay the
  sidecar gives no anchor falls back to step A's column with the notice `CRAFT ART UNAVAILABLE`.
  **A four-bay craft must also move bays 1 and 2's boxes** in `craft.json`, because bays 3 and 4 stand a
  column starboard of them and the shipped boxes would put that column over the hull. It is held on
  `ModalLayer.Launch` (the modal stack, in `dimenship/scripts/ui/CLAUDE.md`).
- **Over a `SimulationComposer` the screen is a simulation's setup, and every mark of one is drawn only then**
  (`docs/superpowers/specs/2026-12-27-trip-simulation-and-analysis-design.md`, Decisions 7, 8 and 10; variant B of
  `docs/art/trip-simulation/`, the owner's choice). The screen draws an `ILaunchSetup` and holds no word about
  launching, the hangar or assembling: those are the setup's `Words`. The simulation's node is named `SimulationSetup`,
  **never `LaunchHoloscreen`**, which is how the rehearsal finds a launch. Its glass has a dashed edge
  (`ProjectorGlass.Draw(dashed:)`), a lit band under the title says `SIMULATION` and that nothing is sent, and every bot
  wears `ShellTheme.LitChip(SimulationWords.Virtual)` in its bay, its picker row and the rail, where it also says where
  the real bot is. The rail lists the past trips whose field may be flown, the readout is `THIS FIELD` beside
  `AS FLOWN`, and the bar's dashed stretch is the trip as flown where that was the longer (`TripBar.Show(beside:)`). **What those say is the composer's `Readout`**, which over a fight is `FIGHTS WON`
  and how many of twenty (fighter programs spec, Decision 6). The band's sentence and the types of mission are the chosen field's, so both are written again
  as it changes. A
  program pick sends nothing; a GIVE button (`ProgramGift`) is the one command, disabled with its reason while the
  kernel would refuse it; RUN SIMULATION raises `Simulated` and sends none. The site's window shows no rocks, though
  the field is known: the scene draws a field only for a trip at a moment.
