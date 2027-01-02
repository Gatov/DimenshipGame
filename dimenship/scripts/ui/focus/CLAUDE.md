# The base graph

Loaded when working under `dimenship/scripts/ui/focus/`: cards, routes, belts, camera, the hangar's clamps.

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

- An edge's colour band reads a line's **intake** (`LoadedLastTick`), not what it delivered:
  intake is what working at a fraction of throughput means for a conveyor, and it is the reading
  that is right on the first tick of a haul. The high band is `FlowHigh`, the accent brightened and never
  `StateWarn`: a conveyor near capacity is working well, and amber means waiting (issue #80). Beside each arrowhead, in that direction's own band
  colour, `GraphCanvas` draws how full that direction's belt is — on the screen's right of a vertical run, clear of the stroke and of the pips
  (which ride the travel's right, so the left of a downward run), and over a level run — per side, with no merged figure,
  because the worse-of-two rule that suits the shared stroke would report a jam on the side that has none. An edge draws no band word along it: the stroke's colour says the band (the legend names the words, `GraphCode`), and the word was written over the fill reading on short routes.
- **Cargo on a line draws where the kernel says it is** (`BeltLayer`, the first child of
  `GraphCanvas`, so it draws over the routes and under the cards). `TransportExecutorState.Parcels`
  lists a belt's occupied slots, head first, beside the summed `Cargo`. Each parcel is a small
  ringed pip in its direction's band colour (a draining, idle-band belt draws in `FlowLow`). Between
  ticks it glides by `SimulationDriver.TickPhase`, which is zero while paused, so a paused graph
  shows the kernel's exact positions. A parcel is in flight for exactly `LengthTicks` ticks, so a
  parcel at slot `p` sits `p + 1 - phase` slots from the head: loaded at the source end, arriving
  at the destination on the tick before it unloads. Slot centres (`p + 0.5`) were tried and are
  wrong: they drop the first and last half slot, which on a two-tick line carrying one load at a
  time puts the cargo in the middle of the route. A frozen belt (`AllQueuedTasksBlocked`) does not
  glide, and its parcels wait at `p`, the head at the destination it cannot unload into: its pips
  stand still while working lines flow, which is how a jam reads at a glance. Every line's
  pips ride a few pixels to the right of travel, a one-way line's included, so a merged pair's two
  directions pass each other and no line's cargo looks different from the rest. Item icons replace pips only
  on the selected edge or above the resting zoom step. The layer redraws per frame only while some
  belt is free to move.
- **The base graph's camera rules are `Dimenship.Shell`'s `GraphCamera`**, tested there: fixed
  zoom steps, zoom in anchored on the cursor, zoom out never below the largest step at which the
  whole scheme fits, each step out blending the pan from the cursor's anchor towards the scheme
  centred by one over the steps left, and a step out at that floor re-centring. `F` is
  `GraphCamera.Fit`, and it is also the session's first view (`GraphView.Framed`, parked), because
  the resting step left both Launch Pads under the event log on a 1080p window. `GraphCamera.Centre`
  pans a card to the middle of the view and **keeps the step**, because a command that points at a card
  has no business changing how much of the scheme the player chose to see. `BaseGraphFocus`
  only holds the step and pan and applies them. **A fitted camera stays fitted**
  (`GraphView.Fitted`): while the camera is the fit and the player has not zoomed, panned or
  pointed it at a card since, a change of the view's size fits again, so the console rising for a demo
  trip, the inspector opening and a window resize keep the whole vessel in view, and a camera the
  player moved is kept. Before it, the raised console hid both Launch Pads for the length of a trip.
- **Edges are routed all together, by `GraphRouting.Route`, once per layout** (`BaseGraphFocus`
  caches the polylines by line id; they never depend on what a line carries). An edge never draws
  through a card, the two it joins included. Each card side spreads its endpoints by
  `PortSpacing`, in the order of where they head, centred on any level edge so a same-row route
  stays straight; edges heading one way nest, the farthest-reaching outermost. An elbow's leg goes
  at the midpoint or a gutter, wherever it crosses no card and the fewest other edges, and legs on
  one x are spread into lanes in the order that crosses least. Then a **detour candidate**: each elbow
  in turn is offered the way round its source, leaving by the side facing away from the target and
  turning in a gutter beyond it, and **keeps it only if the whole layout then crosses strictly fewer**
  and runs through no more cards, so a graph with no reason to go round routes exactly as it did. The
  facing sides alone could not reach the hangar under the Launch Pads from the factory column without
  16 crossings on the four-row vessel that had one. **The shipped vessel is two hubs drawn as wide
  cards with the facilities standing against them**
  (`docs/superpowers/specs/2026-12-15-base-graph-bus-layout-design.md`): the reactors, the extractor
  and the power core in row 0, Resource Storage across all five columns in row 1, the factories and
  the Launch Pads in row 2, and the Hangar across the five in row 3. A placement's `span` (content,
  default 1) is what makes a card wide, and `GraphGrid` turns cells into rectangles: a row whose every
  card spans is `GraphGrid.WideHeight` (72) tall, so the vessel is 1292 by 520 in grid space. The
  router gives every edge a way first. Two cards one over the other, the narrower inside the wider's
  columns, are a **stub**: top to bottom, the wide card's port standing on the narrow card's, so
  every hub link and docking clamp is one vertical line and two lines between a pair are a port
  apart. Two cards with a card between them covering both their columns go **round** its nearer end,
  in the gutter beyond it. A card standing over a stub's own columns is a barrier to that stub in
  the same way. Each end of a way round picks its side by one rule: the side nearer the barrier's
  end where the run to the lane is clear, the top or bottom facing away from the barrier where a
  row neighbour stands in it, and for a wide card the lane runs over, the side facing the barrier,
  met straight off the lane. So the drawing does not depend on which of an opposing pair of routes
  the scenario declares first. Where no gutter beyond the barrier is clear at all the router falls
  back to a straight line through it, and nothing reports that: it is the engine-free layer, so a
  new layout's routes are checked by a test of that layout, as the shipped one's are. A line from Factory Alpha to a reactor would go round the left end of Resource Storage that way,
  Reactor Beta's over the top of Reactor Alpha; the shipped vessel has no such line, so `GraphRoutingTests`
  adds the pair to the shipped edges to keep the way round tested. For a barrier that starts at column 0 that gutter is
  left of the origin, so **the router works in grid space and a route may hold negative
  coordinates**, within `GraphGrid.LaneMarginX` and `LaneMarginY`; `BaseGraphFocus` moves every card
  and every route point by that margin as it reaches the canvas, in `Place` and `Routes` and nowhere
  else, so the belts, the hit test and the camera read canvas coordinates that start at zero. A
  wide `StorageCard` lays its contents across as cells, an item's icon over its quantity, two a column (names in the card's tooltip; see the icons bullet below). The
  vessel crosses nowhere (the four-row vessel before it crossed twice, the six-row one 5, the
  per-edge router 11) and `OnTheShippedVessel_NoTwoEdgesCross` holds that. **To add a facility, give
  it the next column of its row and lengthen both spans in the same edit**; the loader refuses a
  card standing against a spanning one outside its span, because the stub would miss it. The 65%
  step `GraphCamera.Steps` gained for the four-row vessel under the demo's raised console stays;
  tests name a step by its percentage, never its index. Fix a crossing in the
  router before moving a card, and a moved card keeps its routes' lengths (*Content gotchas* in `dimenship/content/CLAUDE.md`). The
  detour makes a route cost a few hundred milliseconds where it cost a few, and the base graph is
  freed and remounted on every view change, so it asks **`GraphRouting.Remembered`**, which answers
  from memory when the layout equals the last one routed (compared by value, because a remount builds
  its lists afresh; one layout is remembered, since a process shows one vessel, and the first mount of
  a process still pays the full route).
- An unbuilt facility draws dimmed on the base graph, through `ShellPalette.UnbuiltModulate` — an
  alpha-only modulate, not a second colour ramp, applied to a card's readings and badge
  (`NodeCard.SetBuilt` / `ApplyDimming`) or a whole edge (`GraphCanvas.Edge.Built`). **A card's header (its name and
  headline) and the rows it passes to `NodeCard.KeepLegible` stay at full strength**: the unbuilt executor card keeps its
  phase line, because the name and that line are what a player choosing the next build reads (issue #80, UX-07; the
  owner reversed the construction-interface spec's whole-card fade on 2026-12-23). Only its queue, meters and gauge fade. **Never to a card's frame**: the slot's fill is an opaque,
  recessed `BgSlot` (a built card's is a raised `BgCard`), so dimmed text reads against a flat
  surface and not through to the routes and nebula behind it.
- **A built facility's card ends on a `ProgramButton`** (`PROGRAM: F.A`), the extractor's excepted since it runs none. It
  takes its own press, so it neither selects nor opens the card. It is one text row tall and the card's rows stand
  `SpaceXs` apart, because the five rows then need exactly the 128 a cell has: one more row, or a taller one, makes the
  frame outgrow its cell and stand on the ends of the lines that meet it.
- **The graph's contrast order is cards, then slots, then wiring.** An idle route draws in
  `FlowIdle` (its own quiet colour, aliasing nothing), at `IdleLineWidth`; any load
  brings back the band colour and full width. The graph pane
  frosts with `BgGlassDeep` (`PanelBase(glass)`) so the nebula is a hint behind it, not a texture
  under the micro text. A palette alias must be declared **below** its source, or it initialises
  to transparent black. An
  edge reaching an unbuilt facility is dimmed too (`Edge.EndsBuilt`) while it is idle and empty
  (`Edge.Faded`), so a feed carrying the construction unit keeps its live colour. Only an unbuilt
  line is dashed. A double-click on a slot is a click: selecting it opens the inspector on BUILD (facility queues
  spec, Decision 6); only a built Launch Pad's does more. `ActiveOrder`, not `For(...)`, is what a control acts on: `For`
  names a finished build order as the slot's, which is right for a phase and a dead end for a button
  (a cancelled one it reads as unplanned, naming no order).
  `ExecutorCard.Refresh` reads `ExecutorState.Built` off every snapshot delivery, which is what
  re-chromes a card the tick commissioning sets it — there is no separate `FacilityBuilt` event
  handler, because the snapshot already carries the flag on every delivery there is one to read.
- **The hangar is a card on the base graph, docked to the pads by clamps, and the selected card has a
  halo.** `StorageCard` says HANGAR rather than HOLD for exactly the storage some executor names as its
  hangar (read off the snapshot, so a renamed archetype changes nothing) and lists its bots by name
  (the next bullet), and nothing else, because the snapshot lists every item in every storage and a hangar's first
  rows were matter mix, void dust and basic metals at nothing, which it can never hold. A pad is joined
  to its hangar by a **docking clamp**: no transport line and no belt, one structural edge per facility
  that names a hangar (`BaseGraphFocus.Clamps`; its id carries a colon, which no catalog id can),
  routed with the belts by `GraphRouting`, drawn in `ShellPalette.ClampLine` at `ClampWidth` (twice a
  working route's), dimmed with its pad while the pad is unbuilt, not drawn while its space is not ready
  (`DrawnGraph.Clamp`) and skipped by the belt layer. The halo
  is `NodeCard`'s: drawn outside the frame in `ShellPalette.Projection` (`HaloWidth`) at
  `SelectionHalo.StrengthPermille`, with elapsed time summed from `FrameClock.StepMs` and processing on
  only while the pulse runs. **It pulses once on a change of selection and is settled on a restore**: a
  graph remounted with the selection it already had draws the halo steady, so a view change does not
  pulse again. A selection made anywhere reaches the graph through `PanelBase.OnSelectionChanged`,
  because every selection goes through `ShellRoot`'s one handler. An unbuilt card keeps its dashed
  outline inside the halo.
- **A pad's card shows its craft and the hangar's card its bots, and what is away is faint in its own place**
  (`docs/superpowers/specs/2027-01-02-craft-and-bots-on-the-base-graph-design.md`). A built pad's icon is `craft_small`, lit while
  `StandingWords.CraftIsHome`, the rule that words `Craft away` beside it; an unbuilt pad keeps the pad's icon (`NodeCard.Mark`). The hangar's
  wide card is a cell for every bot that keeps a place in it (`HangarCells`, over `HangarBots.Kept`): its roster picture over its name, in roster
  order, so a crew that leaves moves nobody. **Faint, never dashed**, which here means not built, and no motion; the name of one that is out is
  `TextDim`, since a faint name cannot be read at the demo's zoom. Both are mission glyphs drawn
  flat through `IconSlot.SetGlyph`, as the graph's icons are. The craft stands in the icon's place because a pad's mission line already fills its
  card. A hangar's narrow card still lists who is in.
- **A reactor, a factory and the dust collector draw the last ten minutes of their work on their card**
  (`docs/superpowers/specs/2027-01-02-busyness-chart-on-buildings-design.md`): sixty bars of ten seconds, each the share the building worked
  in `Accent` and, standing on that, the share it spent changing over, a dark body under a bright cap
  (`2027-01-02-changeovers-on-the-busyness-chart-design.md`). Every other stop is empty floor, and no bar is ever amber: a changeover is routine.
  The bars are the kernel's (`ExecutorState.History`, off the window the inspector's TIME rows sum), so the chart is right after a
  load or a jump and cannot contradict them. `WorkRow` says who has a chart and what the row beside it reads: only `4 ORDERED`, since the chart
  keeps a **fixed width** (120 units, at the row's right end) and the buffer's percent gave it its room; the gauge still draws the buffer. A pad
  and an unbuilt slot have no chart and read `BUF 0%` as before. It is `BusyChartView`, the computer's control, and adds no row: the card is
  five rows in a cell that holds five.
- **The vessel's computer is a card with no edge** (`ComputingCard`;
  `docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md`, Decision 9). It is placed from the scenario's
  `computing` cell, on a vessel that has one, and is a wall to the router like any card. Every word on it is
  `ComputingReport`'s, read again on each snapshot, and it never fades. A header and four rows, `SpaceXs` apart, which is all a cell
  has (`ProgramButton`, above, has the sum): the chart with its percentage, the power, and one row a service.
  **`BusyChartView` draws the parked `BusyChart`**, here and on the panel, and only when its `Revision` moved. `ShellRoot` feeds the chart
  before it hands the zones a snapshot, so it fills whatever is on screen; a bar over the capacity is full and in `StateWarn`.
- **A factory's two hangar lines are one drawn edge with a head at each end**, as any opposing pair is: a new bot rides one, and a refit
  rides both.
- **An unbuilt slot reads as unbuilt without a second colour.** `UnbuiltModulate` above is still the
  whole of the colour story — one alpha silhouette, no parallel ramp — and the two signals added
  beside it are deliberately not colours. `ExecutorCard` spends an unbuilt card's schematic line on
  the construction phase instead (`UNBUILT`, `QUEUED`, `PRODUCING`, `IN TRANSIT`,
  `BLOCKED — {root cause}`, `COMMISSIONING`, `HELD`, and for `Waiting` the order list's own status, `WAITING: NONE IN
  STORAGE · …`), read off `Presentation/ConstructionProgress.For` rather
  than re-derived, so the card and the inspector cannot name one condition
  two ways. Before any order the card says there whether BUILD would be accepted now, quoting its own build as the
  inspector does (`BuildQuote.For` over `ShellContext.PlanOrder`, then `BuildVerdict.Of`, on every refresh while the
  slot is unordered on a ready space): `READY TO BUILD` (`StateOk`), `SHORT` beside the icon of an item nobody is making
  (`StateWarn`), or `CANNOT BUILD` (`StateFault`, the refusal in the tooltip). Every later phase names itself. `ShellTheme.DrawDashedPolyline` — mark and space as the separate `ShellPalette`
  constants `DashLength` and `DashGap` — outlines an unbuilt card (`NodeCard._Draw`, over a frame
  whose stylebox gives its border up) and strokes an unbuilt route (`GraphCanvas`), both, because
  `factory_link_ab` and `factory_link_bc` ship unbuilt and a vocabulary covering cards but not the
  lines between them would say two different things about one state. Godot's own `DrawDashedLine` is
  **not** used and should not be swapped back in: it spends one length on the mark and the gap alike,
  and it restarts its pattern per call, which over the eight short segments of a `GraphCanvas` elbow
  arc draws a rounded corner solid. Selection stays a border colour and nothing else, so a selected
  unbuilt card is a dashed outline in the accent — the signals compose rather than contend for one
  channel. Anything that reads `_built`, `_selected` or `_focused` must `QueueRedraw()`, which is why
  `NodeCard.ApplyChrome` does it once for all three.
- **The graph lays out everything and draws what exists** (unfinished vessel spec, Decision 8). Every
  line and clamp is still routed, so `GraphRouting`'s input is the same at every stage and nothing on
  screen moves as a slot opens; `BuildEdges` leaves out what `DrawnGraph.Lines` / `Clamp` do not name
  only as it makes each `GraphCanvas.Edge`, which removes its hit area too. An opposing pair with one
  half drawn is a one-way edge, on the pair's route reversed when the drawn half is the second line.
  A **bare** slot is `NodeCard.SetBare`: body, badge and dashed outline hidden, a `ShellTheme.BareSlot`
  plate (`BgSlot` edged in the `Border` hairline, no new colour) with the facility's icon alone at its centre
  (`BareMark`, quieter than an unbuilt card's icon; no name on the card, and a tooltip that says the space has to be prepared) that still selects and wears the halo. A **preparing** slot is an unbuilt card whose detail line reads
  `4/6` beside the material's icon (fitted in whole units, rounded down; `PREPARING 4/6` when the snapshot names no material). Once every space is ready every line is drawn and every card is as before.
- **The cards read in icons; the inspector teaches them** (`docs/superpowers/specs/2026-12-18-base-graph-icons-design.md`).
  Words that were cut to an ellipsis at the resting zoom became icons. A card's headline (`NodeCard.Status` with a
  `StageIcon`) draws a stage icon in the reading's colour, from `StageIcons`, then an item icon where the reading is an
  amount: a room missing material reads `[queue] [item] 800 kg`, Scrap a cancel left `[outgoing] [scrap] {amount}`,
  waiting for a delivery `DELIVERY`, goods leaving `LEAVING` (both in ordinary text, not amber: they end by themselves),
  a program that leaves its room standing `FIX PROGRAM` or `RECIPE LOCKED` in amber, anything else the standing's own short words. The wait
  sentence stays in the tooltip (`StandingWords.Explain`) and the inspector. A facility set up for a recipe draws it as a
  `RecipeRow` (`[inputs] → [output]`, and `» [next recipe]` during a changeover; `»` because the IBM Plex faces
  certainly carry it), rebuilt only when the recipes change; one set up for nothing, a pad at rest included, keeps its
  words. An unbuilt slot's phase line is the phase icon and its word; an unordered slot's verdict is words, with the item's icon for SHORT, which is only what nobody is making. A storage
  card's cells and rows are an icon and a quantity, and its tooltip lists the names, never an amount (a tooltip
  already showing is not redrawn). The mark for material nothing will bring is issue #94, which gives it `status/alert`.
