using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel.Computing;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The vessel as a graph: facilities and storages as cards on an authored grid, transport routes
/// as edges coloured by live load. Strictly read-only — it issues no command and mutates nothing.
/// <para>
/// Pan is the canvas's position and zoom is its scale, which means Godot transforms card input
/// coordinates for free and a card's hit area follows the zoom with no extra work. How the camera
/// moves is <see cref="GraphCamera"/>'s: fixed steps, zoom in on the cursor, and zoom out towards
/// the whole scheme centred and never past it.
/// </para>
/// </summary>
public sealed partial class BaseGraphFocus : PanelBase
{
    /// <summary>100% zoom, the resting default, and where <see cref="GraphView.Zoom"/> starts: one value, so the two
    /// cannot differ.</summary>
    internal const int RestingZoom = GraphCamera.RestingStep;

    /// <summary>How near a click must land to count as hitting an edge, in unzoomed pixels.</summary>
    private const int EdgeHitRadius = 12;

    /// <summary>Below this a press-and-release is a click, not a pan.</summary>
    private const float DragThreshold = 4f;

    // Projected from the authored slots alone of the scenario being played, never the default vessel's
    // (issue #102), and so read at the mount, which is where the scenario is handed over. Every slot is
    // placed, built or not: a dock commissioned mid-run has to stay where it was drawn, so built-ness is
    // the card's business and never the layout's.
    private BaseGraphLayout _placements = null!;
    private readonly List<NodeCard> _cards = new();
    // The card each storage is drawn on, as its rectangle in grid space: its own, or the card of the
    // facility that works it. A rectangle and not a cell, because a card may span columns and an
    // edge is routed between the rectangles it joins.
    private readonly Dictionary<StorageId, (int X, int Y, int W, int H)> _storageRects = new();

    // Cells to rectangles for this vessel, built once with the cards. See GraphGrid.
    private GraphGrid _grid = GraphGrid.For(System.Array.Empty<(int, int, int)>());

    /// <summary>
    /// Where grid space's origin stands on the canvas. The router works in grid space, where a
    /// route round the first column or over the first row runs at a negative coordinate; every
    /// card and every route point is moved by this as it is put on the canvas, so the canvas, the
    /// belts, the hit test and the camera all go on working in coordinates that start at zero.
    /// </summary>
    private static readonly Vector2 Origin = new(GraphGrid.LaneMarginX, GraphGrid.LaneMarginY);

    // Every card's rectangle, so an elbow can keep clear of the cards it does not join.
    private readonly List<(int X, int Y, int W, int H)> _cardRects = new();

    // Every drawn edge's polyline by line id, routed once. See Routes.
    private Dictionary<string, IReadOnlyList<(int X, int Y)>>? _routes;

    private ShellContext? _context;
    private Control _viewport = null!;
    private GraphCanvas _canvas = null!;
    private GraphLegend _legend = null!;

    private int _zoom = RestingZoom;
    private Vector2 _pan;

    /// <summary>The camera is the fit, so a resize fits again. See <see cref="GraphView.Fitted"/>.</summary>
    private bool _fitted;

    private bool _dragging;
    private bool _panned;
    private Vector2 _pressedAt;
    private GraphSelection? _selection;

    // Whether a deferred application of the pending frame is already waiting for the next frame.
    private bool _frameRequested;

    // The selection this mount found parked on the context, which has already pulsed.
    private GraphSelection? _mountedSelection;
    private Vector2 _content;
    private bool _built;

    // The last snapshot delivered, for a double-click to read a pad's standing from.
    private WorldSnapshot? _snapshot;

    /// <summary>
    /// The deep glass rather than the ordinary one: the graph is mostly empty space between hairline
    /// routes and micro text, and the nebula's mid-tones sat right behind them. See
    /// <see cref="ShellPalette.BgGlassDeep"/>.
    /// </summary>
    public BaseGraphFocus()
        : base(ShellPalette.BgGlassDeep)
    {
    }

    public override PanelId Id => ShellRoot.OverviewId;

    public override string Title => "Base Graph";

    private float Magnification => GraphCamera.Steps[_zoom] / 100f;

    private GraphCamera.View Camera => new(_zoom, _pan.X, _pan.Y);

    public override void OnMount(ShellContext context)
    {
        _context = context;
        _placements = BaseGraphLayout.For(context.Scenario);
        _selection = context.CurrentSelection;
        _mountedSelection = _selection;

        // Clamped rather than trusted, for the reason every reading off a shared surface is: the
        // step is an index into GraphCamera.Steps, and a value from outside that range would not misdraw —
        // it would throw on the next read of Magnification.
        var view = context.Parked.Get<GraphView>();
        _zoom = Mathf.Clamp(view.Zoom, 0, GraphCamera.Steps.Count - 1);
        _pan = view.Pan;
        _fitted = view.Fitted;
        _canvas.BindTickPhase(context.TickPhase);

        // Not optional, and the easiest line in this file to leave out. Zone.Show adds the panel to
        // the tree before it mounts it, so _Ready has already run and already applied a transform —
        // built from the field initialisers, which is the resting camera and not the one the player
        // left. ApplyTransform is the only thing that writes the canvas's Position and Scale, so
        // restoring the fields without calling it again would leave the graph parked at its resting
        // zoom until the player next touched the wheel, with the right numbers sitting unused.
        ApplyTransform();

        // On a remount the layout and the viewport may both be ready already, and no resize or
        // first snapshot will come along to frame a session that has not been framed.
        FrameOnce();
        RequestPendingFrame();
    }

    public override void _Ready()
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(column);

        _viewport = new Control
        {
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Stop,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        _viewport.GuiInput += OnViewportInput;
        _viewport.Resized += () =>
        {
            FrameOnce();
            if (_fitted)
            {
                Fit();
            }

            RequestPendingFrame();
        };
        column.AddChild(_viewport);

        _canvas = new GraphCanvas();
        _viewport.AddChild(_canvas);

        // Added after the canvas so it draws over the graph, and anchored to the viewport rather
        // than the canvas so it does not scroll away with it.
        _legend = new GraphLegend
        {
            AnchorTop = 1,
            AnchorBottom = 1,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _viewport.AddChild(_legend);
        _legend.Resized += PlaceLegend;

        ApplyTransform();
    }

    public override void OnSnapshot(WorldSnapshot snapshot)
    {
        var first = !_built;
        if (first)
        {
            Build(snapshot);
            _built = true;
        }

        _snapshot = snapshot;

        foreach (var card in _cards)
        {
            card.Refresh(snapshot);
        }

        _canvas.SetEdges(BuildEdges(snapshot));

        // The first snapshot after a mount builds the cards, and the selection it finds is the one
        // parked on the context from before the view change: it pulsed when it was made, so it is
        // drawn settled. A selection made since the mount, which is what a command that switches
        // here and selects in one breath leaves, has not pulsed and does. Every selection after
        // the first snapshot pulses.
        ApplySelection(pulse: !first || _selection != _mountedSelection);

        // After the edges, not after the cards: a route that goes round the outermost column
        // widens the content (see Routes), and the first frame must hold it.
        if (first)
        {
            FrameOnce();
        }

        RequestPendingFrame();
    }

    /// <summary>
    /// The halo follows a selection made anywhere: a Missions card, a briefing's command or the
    /// attention summary as well as this graph (launch holoscreen spec, Decision 3). The shell
    /// calls this on the centre view for every selection, this graph's own clicks included, which
    /// is harmless: the card already wears it, and <see cref="NodeCard.SetSelected"/> pulses only
    /// on a change.
    /// </summary>
    public override void OnSelectionChanged(GraphSelection? selection)
    {
        _selection = selection;
        ApplySelection();

        RequestPendingFrame();
    }

    /// <summary>
    /// Asks for the parked <see cref="PendingGraphFrame"/> to be applied, one frame from now. Not
    /// at once, from any of the places that can supply what it waits for (a mount, a snapshot, a
    /// resize, a selection): the command that parks it also opens the inspector, which narrows this
    /// viewport on the layout pass that follows, and a resize signal can arrive mid-pass with the
    /// size from before it. Centring then centres the card in a view that is about to be a fifth
    /// smaller and leaves it off to one side of the one the player sees. A frame later the
    /// containers have all sorted. One request is in flight at a time, so a burst of resizes is
    /// one frame's work.
    /// </summary>
    private void RequestPendingFrame()
    {
        if (_frameRequested || _context?.Parked.Find<PendingGraphFrame>() is null)
        {
            return;
        }

        _frameRequested = true;
        _ = ApplyPendingFrameNextFrame();
    }

    private async System.Threading.Tasks.Task ApplyPendingFrameNextFrame()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        _frameRequested = false;
        if (IsInstanceValid(this) && IsInsideTree())
        {
            ApplyPendingFrame();
        }
    }

    /// <summary>
    /// Lays out one card per node, once. Nothing in the world definition is built or removed
    /// while the shell runs, so a rebuild would only ever produce the same tree again.
    /// <para>
    /// A facility's buffer gets no card of its own: it is drawn inside the facility that works it,
    /// and a route ending at that buffer ends at that facility's card. Only storages the layout
    /// places — the vessel's central hold — stand on the grid by themselves.
    /// </para>
    /// </summary>
    private void Build(WorldSnapshot snapshot)
    {
        // A zone mounts a panel before it delivers a snapshot, so the scenario's cells and the context are here.
        var context = _context!;
        var used = new HashSet<(int, int)>();
        var maxRow = _placements.Power.Row;
        var placed = _placements.Producers.Values
            .Concat(_placements.Storages.Values)
            .Append(_placements.Power)
            .ToList();

        // The computer's cell counts towards the grid like any card's, on a vessel that has one.
        if (_placements.Computing is { } computer)
        {
            placed.Add(computer);
        }

        foreach (var cell in placed)
        {
            maxRow = Mathf.Max(maxRow, cell.Row);
        }

        _grid = GraphGrid.For(placed.Select(cell => (cell.Column, cell.Row, cell.Span)));

        // The unplaced strip runs along the bottom, one clear row below everything authored.
        var strayColumn = 0;
        var strayRow = maxRow + 2;

        var drawn = BaseGraphNodes.DrawnStorages(
            _placements, snapshot.Executors.Select(e => (e.Id, e.LocalStorage)));

        foreach (var executor in snapshot.Executors)
        {
            (int Column, int Row, int Span) cell;
            string badge;

            if (_placements.Producers.TryGetValue(executor.Id, out var at))
            {
                cell = (at.Column, at.Row, at.Span);
                badge = at.Badge;
            }
            else
            {
                (cell, badge) = Stray(executor.Id.Value, ref strayColumn, strayRow);
            }

            var card = new ExecutorCard(executor, badge, context.Catalog, context.PlanOrder);
            card.ProgramPressed += id => context.Actions.ProgramRequested.Invoke(id);
            Place(card, cell, used);
        }

        foreach (var storage in snapshot.Storages)
        {
            if (_placements.Storages.TryGetValue(storage.Id, out var at))
            {
                _storageRects[storage.Id] = _grid.Rect(at.Column, at.Row, at.Span);
                Place(
                    new StorageCard(storage.Id, storage.Label, at.Badge, at.Span),
                    (at.Column, at.Row, at.Span),
                    used);
                continue;
            }

            // Drawn inside the facility that works it. Its contents are that card's to report, and
            // an edge to it lands on that card.
            if (drawn.TryGetValue(storage.Id, out var owner))
            {
                _storageRects[storage.Id] = _grid.Rect(owner.Column, owner.Row, owner.Span);
                continue;
            }

            var (cell, badge) = Stray(storage.Id.Value, ref strayColumn, strayRow);
            _storageRects[storage.Id] = _grid.Rect(cell.Column, cell.Row, cell.Span);
            Place(new StorageCard(storage.Id, storage.Label, badge), cell, used);
        }

        // Authored like every other card, and edgeless: energy is a global pool, so drawing power
        // lines to the facilities that draw from it would be a lie about how it works.
        Place(
            new PowerCard(_placements.Power.Badge),
            (_placements.Power.Column, _placements.Power.Row, _placements.Power.Span),
            used);

        // Edgeless for another reason than power's: nothing is carried to or from the computer at all. Its card still
        // goes through Place, so the router keeps every line clear of it as of any card. The layout and the report are
        // both read off the one scenario, so a cell without a report is a vessel that has no computer.
        if (_placements.Computing is { } computerCell && ComputingReport.For(context.Scenario, snapshot, context.Catalog) is { } report)
        {
            Place(
                new ComputingCard(
                    report, computerCell.Badge, s => ComputingReport.For(context.Scenario, s, context.Catalog), () => context.Parked.Get<BusyChart>()),
                (computerCell.Column, computerCell.Row, computerCell.Span),
                used);
        }

        // The cards' own extent plus the lane margin either side of the origin: the left and top
        // margins are Origin, and the routes grow the right and bottom if any runs beyond a card.
        _content = Origin + new Vector2(
            _cardRects.Max(rect => rect.X + rect.W),
            _cardRects.Max(rect => rect.Y + rect.H));
        _canvas.CustomMinimumSize = _content;
        _canvas.Size = _content;
    }

    /// <summary>
    /// A node the layout does not place. It is drawn in the strip along the bottom and badged with
    /// a question mark, because a card carrying no badge at all would look like a design choice
    /// rather than the content error it is.
    /// </summary>
    private ((int Column, int Row, int Span) Cell, string Badge) Stray(string id, ref int column, int row)
    {
        // Never silently hidden: an unplaced node is drawn where it can be seen and said out loud.
        GD.PushWarning(
            $"Base graph: '{id}' has no authored placement and is drawn in the unplaced strip.");

        return ((column++, row, 1), "?");
    }

    private void Place(NodeCard card, (int Column, int Row, int Span) cell, HashSet<(int, int)> used)
    {
        var rect = _grid.Rect(cell.Column, cell.Row, cell.Span);
        var offset = Vector2.Zero;

        if (!used.Add((cell.Column, cell.Row)))
        {
            // Both drawn, one nudged, and the collision reported. Hiding either would leave a
            // node missing from the graph with nothing to say why.
            GD.PushWarning(
                $"Base graph: cell ({cell.Column}, {cell.Row}) holds more than one node; " +
                "the later one is offset by half a cell.");
            offset = new Vector2(GraphGeometry.CellWidth / 2f, GraphGeometry.CellHeight / 2f);
        }

        card.Position = Origin + new Vector2(rect.X, rect.Y) + offset;

        // The grid decides a card's size, its minimum included. A control is never smaller than
        // its minimum and a card's own is a whole cell, so a card in a wide row, left alone,
        // would stand 128 tall in a row of 72 and cover the stubs under it.
        card.CustomMinimumSize = new Vector2(rect.W, rect.H);
        card.Size = new Vector2(rect.W, rect.H);
        card.Chosen += chosen => Select(chosen);
        card.Activated += Activate;

        // In grid space, which is the router's: an elbow keeps clear of these.
        _cardRects.Add(rect);
        _cards.Add(card);
        _canvas.AddChild(card);
    }

    /// <summary>
    /// One drawn edge per route, except that an opposing pair between the same two storages is
    /// merged into a single double-headed edge: two lines a few pixels apart would be two things
    /// on screen where the player sees one link.
    /// <para>
    /// Only the lines <see cref="DrawnGraph.Lines"/> names are put on the canvas, and only the clamps
    /// <see cref="DrawnGraph.Clamp"/> allows (unfinished vessel spec, Decision 8): a line to a slot that
    /// is bare hull leads nowhere yet. Every line and clamp is still routed, so the router's input is
    /// the same at every stage of every vessel and a route never moves when a slot opens; the filter
    /// is applied only as each <see cref="GraphCanvas.Edge"/> is made, which takes the line's hit area
    /// with it. An opposing pair with one half drawn is a one-way edge; when that half is the pair's
    /// second line, it runs the pair's route reversed, so it points the way its cargo goes. On a
    /// vessel with no bare slot every line is drawn, and this is the graph it always was.
    /// </para>
    /// </summary>
    private List<GraphCanvas.Edge> BuildEdges(WorldSnapshot snapshot)
    {
        var pending = new List<(TransportExecutorState Line, TransportExecutorState? Back, (int X, int Y, int W, int H) From, (int X, int Y, int W, int H) To)>(snapshot.Transports.Count);
        var merged = new HashSet<ExecutorId>();

        // The buffers of facilities not yet built. An edge into one is dimmed with the card it
        // reaches, read off every snapshot so commissioning brightens both on the same tick.
        var unbuilt = snapshot.Executors
            .Where(e => !e.Built)
            .Select(e => e.LocalStorage)
            .ToHashSet();

        foreach (var line in snapshot.Transports)
        {
            if (merged.Contains(line.Id))
            {
                continue;
            }

            if (!_storageRects.TryGetValue(line.From, out var from) ||
                !_storageRects.TryGetValue(line.To, out var to))
            {
                continue;
            }

            // Both ends fold into one card — a line between two buffers of one facility, or from a
            // facility to its own buffer. There is no line to draw between a card and itself, and
            // drawing a stub that went nowhere would read as a fault in the vessel rather than in
            // its content. The layout tests assert this never happens.
            if (from == to)
            {
                GD.PushWarning(
                    $"Base graph: '{line.Id}' begins and ends on the same card; it is not drawn.");
                continue;
            }

            merged.Add(line.Id);

            var back = snapshot.Transports.FirstOrDefault(
                other => !merged.Contains(other.Id) && other.From == line.To && other.To == line.From);
            if (back is not null)
            {
                merged.Add(back.Id);
            }

            pending.Add((line, back, from, to));
        }

        var drawn = DrawnGraph.Lines(snapshot);
        var clamps = Clamps(snapshot);
        var routes = Routes(
            pending.Select(edge => (edge.Line.Id.Value, edge.From, edge.To))
                .Concat(clamps.Select(clamp => (clamp.Id, clamp.From, clamp.To)))
                .ToList());
        var edges = new List<GraphCanvas.Edge>(pending.Count + clamps.Count);

        foreach (var (pair, pairBack, _, _) in pending)
        {
            var points = routes[pair.Id.Value];
            var line = pair;
            var back = pairBack;

            if (!drawn.Contains(pair.Id))
            {
                if (pairBack is null || !drawn.Contains(pairBack.Id))
                {
                    continue;
                }

                // Only the return leg exists yet: it is drawn alone, from its own source.
                line = pairBack;
                back = null;
                points = points.Reverse().ToList();
            }
            else if (pairBack is not null && !drawn.Contains(pairBack.Id))
            {
                back = null;
            }

            var forwardBand = Band(line);
            FlowBand? backBand = back is null ? null : Band(back);

            // A merged pair is one drawn edge for two routes, and the same "worse reading wins"
            // rule applies to the shared stroke and to whether it is built: a route commissioned
            // in one direction only is not fully usable yet, and drawing it as built because its
            // opposite leg happens to be would hide exactly the state a player approving a plan
            // needs to see. Arrowheads keep their own bands so an idle reverse tip stays idle.
            var band = backBand is { } other
                ? (FlowBand)Mathf.Max((int)forwardBand, (int)other)
                : forwardBand;
            var built = line.Built && (back?.Built ?? true);

            edges.Add(new GraphCanvas.Edge(
                line.Id.Value,
                back?.Id.Value,
                points,
                band,
                forwardBand,
                backBand,
                line.CargoFillPermille,
                back?.CargoFillPermille ?? 0,
                built,
                !unbuilt.Contains(line.From) && !unbuilt.Contains(line.To),
                BeltOf(line),
                back is null ? null : BeltOf(back)));
        }

        foreach (var (id, _, _, built, shown) in clamps)
        {
            if (!shown)
            {
                continue;
            }

            edges.Add(new GraphCanvas.Edge(
                id,
                null,
                routes[id],
                FlowBand.Idle,
                FlowBand.Idle,
                null,
                0,
                0,
                Built: true,
                EndsBuilt: built,
                NoBelt,
                null,
                Clamp: true));
        }

        return edges;
    }

    private static readonly GraphCanvas.Belt NoBelt = new(System.Array.Empty<BeltParcel>(), 0, false);

    /// <summary>
    /// One docking clamp per facility that names a hangar, from its card to the hangar's, after
    /// every line and in executor declaration order, so the routes they are laid out with are the
    /// same every session. Routed with the belts by <see cref="GraphRouting"/>, because a clamp
    /// drawn over them would be a crossing the router never counted. The id cannot collide with a
    /// line's: a catalog id never holds a colon. <c>Built</c> is the pad's, so the clamp to an
    /// empty slot dims with it. <c>Drawn</c> is <see cref="DrawnGraph.Clamp"/>'s: a clamp to a pad
    /// whose space is not ready is routed with the rest and never drawn.
    /// </summary>
    private List<(string Id, (int X, int Y, int W, int H) From, (int X, int Y, int W, int H) To, bool Built, bool Drawn)> Clamps(
        WorldSnapshot snapshot)
    {
        var clamps = new List<(string, (int, int, int, int), (int, int, int, int), bool, bool)>();

        foreach (var executor in snapshot.Executors)
        {
            if (executor.Hangar is not { } hangar ||
                !_storageRects.TryGetValue(executor.LocalStorage, out var from) ||
                !_storageRects.TryGetValue(hangar, out var to) ||
                from == to)
            {
                continue;
            }

            clamps.Add(($"clamp:{executor.Id.Value}", from, to, executor.Built, DrawnGraph.Clamp(executor)));
        }

        return clamps;
    }

    private static GraphCanvas.Belt BeltOf(TransportExecutorState line) =>
        new(line.Parcels, line.LengthTicks, line.Status == ExecutorStatus.AllQueuedTasksBlocked);

    /// <summary>
    /// Every edge's polyline, keyed by the line it is drawn for, routed together by
    /// <see cref="GraphRouting"/> so they spread along each card's sides and cross as little as
    /// they can. Worked out on the first snapshot and kept: the routes depend on the layout and the
    /// order of the lines, never on what they carry, and a router that tries orderings of shared
    /// gutters has no business running every tick. Kept across mounts too, by
    /// <see cref="GraphRouting.Remembered"/>: this panel is freed on every view change, and routing
    /// the vessel afresh on each return stalled every Ctrl+1 for a few hundred milliseconds. A set of edges that differs from the one
    /// routed, which nothing in a running session does, is routed afresh rather than drawn with
    /// a gap.
    /// </summary>
    private IReadOnlyDictionary<string, IReadOnlyList<(int X, int Y)>> Routes(
        IReadOnlyList<(string Id, (int X, int Y, int W, int H) From, (int X, int Y, int W, int H) To)> edges)
    {
        if (_routes is not null && edges.All(edge => _routes.ContainsKey(edge.Id)) && _routes.Count == edges.Count)
        {
            return _routes;
        }

        // Routed in grid space and moved onto the canvas here, once, so everything that reads a
        // route afterwards (the strokes, the belts, the hit test) reads canvas coordinates. A new
        // list per route: what Remembered hands back is shared and must not be written into.
        var polylines = GraphRouting.Remembered(
                edges.Select(edge => (edge.From, edge.To)).ToList(),
                _cardRects)
            .Select(route => (IReadOnlyList<(int X, int Y)>)route
                .Select(point => (point.X + (int)Origin.X, point.Y + (int)Origin.Y))
                .ToList())
            .ToList();

        _routes = edges.Select((edge, i) => (edge.Id, Route: polylines[i]))
            .ToDictionary(pair => pair.Id, pair => pair.Route);

        // A route that goes round the outermost column runs in the gutter beyond it, which the
        // cards alone do not reach. The content grows to hold it, or the fit would frame the graph
        // with that route cut off at its edge.
        var points = polylines.SelectMany(route => route).ToList();
        if (points.Count > 0)
        {
            _content = new Vector2(
                Mathf.Max(_content.X, points.Max(point => point.X) + (GraphGeometry.GutterX / 2)),
                Mathf.Max(_content.Y, points.Max(point => point.Y) + (GraphGeometry.GutterY / 2)));
            _canvas.CustomMinimumSize = _content;
            _canvas.Size = _content;
        }

        return _routes;
    }

    /// <summary>
    /// A line's load band, read off what it took on rather than what it put down. Intake is what
    /// working at a fraction of throughput means for a conveyor, and it is the reading that is
    /// right on the first tick of a haul, before anything has crossed the belt yet.
    /// </summary>
    private static FlowBand Band(TransportExecutorState line) =>
        FlowBands.Classify(
            line.LoadedLastTick,
            line.ThroughputPerTick,
            line.Status == ExecutorStatus.AllQueuedTasksBlocked);

    private void OnViewportInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp } up:
                Look(GraphCamera.ZoomIn(Camera, up.Position.X, up.Position.Y));
                _viewport.AcceptEvent();
                break;

            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown } down:
                Look(GraphCamera.ZoomOut(
                    Camera, down.Position.X, down.Position.Y,
                    _content.X, _content.Y, _viewport.Size.X, _viewport.Size.Y));
                _viewport.AcceptEvent();
                break;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
                if (button.Pressed)
                {
                    _dragging = true;
                    _panned = false;
                    _pressedAt = button.Position;
                }
                else if (_dragging)
                {
                    _dragging = false;

                    // A drag that moved is a pan; one that did not is a click on whatever is
                    // under it, which for the canvas means an edge or nothing.
                    if (!_panned)
                    {
                        SelectAt(button.Position);
                    }
                }

                _viewport.AcceptEvent();
                break;

            case InputEventMouseMotion motion when _dragging:
                if (motion.Position.DistanceTo(_pressedAt) > DragThreshold)
                {
                    _panned = true;
                }

                if (_panned)
                {
                    _pan += motion.Relative;
                    _fitted = false;
                    ApplyTransform();
                }

                break;
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F } key &&
            !key.CtrlPressed)
        {
            Fit();
            AcceptEvent();
        }
    }

    /// <summary>
    /// Everything in view, centred, at the largest fixed step that fits. Snapped to a step rather
    /// than scaled exactly, so a fit never lands the text on a fractional pixel size.
    /// </summary>
    private void Fit()
    {
        if (_content.X <= 0 || _content.Y <= 0 || _viewport.Size.X <= 0 || _viewport.Size.Y <= 0)
        {
            return;
        }

        Look(GraphCamera.Fit(_content.X, _content.Y, _viewport.Size.X, _viewport.Size.Y), fitted: true);
    }

    /// <summary>
    /// The session's first view of the vessel: the whole of it, as <see cref="Fit"/> gives it. Needs
    /// a measured viewport and a built layout, which arrive in either order (the viewport's first
    /// resize, the first snapshot), so both call this and only the second does anything. Once done
    /// it is recorded on the parked view, and a later mount restores the player's own camera instead.
    /// </summary>
    private void FrameOnce()
    {
        if (_context?.Parked.Get<GraphView>() is not { Framed: false } view
            || _content.X <= 0 || _content.Y <= 0 || _viewport.Size.X <= 0 || _viewport.Size.Y <= 0)
        {
            return;
        }

        view.Framed = true;
        Fit();
    }

    /// <summary>
    /// Centres the card the parked <see cref="PendingGraphFrame"/> names, once, keeping the zoom
    /// step. It waits for what it needs, a built layout and a measured viewport, which arrive in
    /// either order, so every place that can supply the second one asks through
    /// <see cref="RequestPendingFrame"/> and only the application that finds both does anything;
    /// the target is cleared then, even when no card answers to it.
    /// </summary>
    private void ApplyPendingFrame()
    {
        if (!_built || _viewport.Size.X <= 0 || _viewport.Size.Y <= 0
            || _context?.Parked.Take<PendingGraphFrame>() is not { Target: var target })
        {
            return;
        }

        var card = _cards.FirstOrDefault(c => c.Selection == target);
        if (card is null)
        {
            return;
        }

        Look(GraphCamera.Centre(
            Camera,
            ((int)card.Position.X, (int)card.Position.Y, (int)card.Size.X, (int)card.Size.Y),
            _viewport.Size.X,
            _viewport.Size.Y));
    }

    /// <summary>
    /// Takes a camera <see cref="GraphCamera"/> worked out, and shows it. Only <see cref="Fit"/>
    /// passes <paramref name="fitted"/>: every other camera is one the player chose, by the wheel or
    /// by a command that points at a card, and a resize keeps it (<see cref="GraphView.Fitted"/>).
    /// </summary>
    private void Look(GraphCamera.View view, bool fitted = false)
    {
        _fitted = fitted;
        _zoom = view.Step;
        _pan = new Vector2(view.PanX, view.PanY);
        ApplyTransform();
    }

    /// <summary>
    /// The one place the camera reaches the canvas, and therefore the one place it is handed back to
    /// the shell. <see cref="Look"/>, <see cref="Fit"/> and the pan drag all already end here, so
    /// the write-back costs one guarded assignment rather than three call sites that can each be
    /// forgotten separately — and a fourth mutator added later gets it for free.
    /// </summary>
    private void ApplyTransform()
    {
        _canvas.Position = _pan;
        _canvas.Scale = new Vector2(Magnification, Magnification);
        _canvas.SetDetailed(_zoom > RestingZoom);

        // Null on the call _Ready makes, which happens before the panel is mounted.
        if (_context is not null)
        {
            var view = _context.Parked.Get<GraphView>();
            view.Zoom = _zoom;
            view.Pan = _pan;
            view.Fitted = _fitted;
        }
    }

    private void PlaceLegend() =>
        _legend.Position = new Vector2(
            ShellPalette.SpaceMd, -_legend.Size.Y - ShellPalette.SpaceMd);

    private void SelectAt(Vector2 point)
    {
        var local = (point - _pan) / Magnification;
        var x = Mathf.RoundToInt(local.X);
        var y = Mathf.RoundToInt(local.Y);

        GraphCanvas.Edge? nearest = null;
        var nearestDistance = int.MaxValue;

        // A clamp is not a line: a click on one selects nothing, as a click on empty space does.
        foreach (var edge in _canvas.Edges.Where(edge => !edge.Clamp))
        {
            var distance = GraphGeometry.HitDistanceSquared(edge.Points, x, y);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = edge;
            }
        }

        if (nearest is null || nearestDistance > EdgeHitRadius * EdgeHitRadius)
        {
            Select(null);
            return;
        }

        // A merged edge stands for two lines. Clicking it again moves to the other one, which is
        // the only way to reach the return leg of a link that is drawn once.
        var id = nearest.BackId is not null &&
                 _selection is { Kind: GraphNodeKind.Transport } current &&
                 current.Id == nearest.Id
            ? nearest.BackId
            : nearest.Id;

        Select(new GraphSelection(GraphNodeKind.Transport, id));
    }

    private void Select(GraphSelection? selection)
    {
        _selection = selection;
        ApplySelection();

        _context?.Actions.SelectionChanged.Invoke(selection);

        if (selection is not null)
        {
            _context?.Actions.InspectRequested.Invoke();
        }
    }

    /// <summary>
    /// A double-click on a built Launch Pad with no craft under way opens the launch holoscreen on it (launch
    /// holoscreen spec, Decision 3), where a launch is planned. Every other card's double-click is its single click,
    /// already handled. A slot's opened the page it was ordered from; selecting it opens the inspector on BUILD, so
    /// a second gesture had nothing to add, and it must not place the order, whose cost the player would not have
    /// seen (facility queues spec, Decision 6).
    /// </summary>
    private void Activate(GraphSelection selection)
    {
        if (selection.Kind != GraphNodeKind.Executor || _snapshot is not { } snapshot)
        {
            return;
        }

        var id = new ExecutorId(selection.Id);
        if (snapshot.Executor(id) is { Built: true, Type: FacilityType.MissionDock }
            && PadMissions.For(snapshot, id).UnderWay is null)
        {
            _context?.Actions.LaunchRequested.Invoke(id);
        }
    }

    private void ApplySelection(bool pulse = true)
    {
        foreach (var card in _cards)
        {
            card.SetSelected(_selection == card.Selection, pulse);
        }

        _canvas.SetSelected(
            _selection is { Kind: GraphNodeKind.Transport } line ? line.Id : null);
    }
}

/// <summary>
/// The base graph's camera, kept across a trip to another view, which frees the graph. It is the player's and not the
/// world's, so a demo jump keeps it. Deliberately not written to <c>user://layout.json</c>: that would change a file every
/// player already has to promise more than "coming back from another view keeps your place" (vessel construction
/// interface spec, Decision 10).
/// </summary>
public sealed class GraphView : IParked
{
    public static ParkedLifetime Lifetime => ParkedLifetime.Session;

    /// <summary>The index of the zoom step.</summary>
    public int Zoom { get; set; } = BaseGraphFocus.RestingZoom;

    public Vector2 Pan { get; set; }

    /// <summary>
    /// Whether the graph has framed the whole vessel yet this session. The first time it has both a size and a layout it
    /// fits, as F does, and never again on its own: after that the camera is the player's. Opened at the resting zoom
    /// instead, a 1080p window hides the bottom row, both Launch Pads, under the event log.
    /// </summary>
    public bool Framed { get; set; }

    /// <summary>
    /// Whether the camera is the fit and the player has not zoomed, panned or pointed it at a card since. While it is, a
    /// change of the view's size fits again, so the console rising for a trip keeps the Launch Pads in view; once the
    /// player moves the camera, a resize keeps it.
    /// </summary>
    public bool Fitted { get; set; }
}

/// <summary>
/// A node the base graph should centre when it can, parked by <see cref="ShellActions.GoToLaunchPadRequested"/> and read
/// once, as soon as the graph's layout and viewport are both measured. The command may switch to the base graph in the
/// same breath, and a freshly mounted graph has neither yet. The camera keeps its step.
/// </summary>
public sealed record PendingGraphFrame(GraphSelection Target) : IParked
{
    public static ParkedLifetime Lifetime => ParkedLifetime.World;
}
