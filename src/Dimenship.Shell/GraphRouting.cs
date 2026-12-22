using Rect = (int X, int Y, int W, int H);

namespace Dimenship.Shell;

/// <summary>
/// Routes every edge of a graph at once: orthogonal polylines from one card's side to another's,
/// elbowing in the space between, never through a card, and with as few crossings as a small
/// search can find.
/// <para>
/// All at once, because an edge's place depends on the others. It replaced a per-edge route that
/// took one fan index per card and pushed the whole polyline by it. On the shipped vessel that put
/// Resource Storage's ten routes down its sides 0, 6, 12… 54 pixels below the midline, in content
/// order rather than in the direction each one was going, so they crossed one another right beside
/// the card, and an elbow took the first gap clear of cards, however many lines it then crossed.
/// Factory Alpha's line to Reactor Beta went under the storage across five of them.
/// </para>
/// <para>
/// Three steps. <b>Ports</b>: the endpoints on one side of a card are spread along it in the order
/// of where their far ends lie, so an edge heading up leaves above one heading down, and the
/// spread is centred on any edge whose far card is level with this one, which keeps a same-row
/// route straight. <b>Legs</b>: an elbow's vertical leg goes at the midpoint between the cards or in
/// a gutter between columns, wherever it crosses no card and the fewest other edges, two passes
/// over all edges. Every choice is the same length, since an orthogonal elbow's length does not
/// depend on where it turns. <b>Lanes</b>: legs that land on one x are spread side by side, in
/// whichever order crosses least.
/// </para>
/// <para>
/// Then a <b>detour</b>: each elbow in turn is offered the way round its source, leaving by the
/// side facing away from the target and turning in a gutter beyond it, and keeps it only where the
/// whole layout then crosses strictly less and runs through no more cards. The facing sides alone
/// could not reach the hangar under the Launch Pads from the factory column without cutting across
/// the storage's whole fan into Factory Beta and Factory Gamma: 16 crossings where the vessel had 5.
/// Offered and never imposed, so a graph with no reason to go round routes as it did before.
/// </para>
/// <para>
/// A card may be wider than a cell: the vessel's storage and hangar span the columns of the
/// facilities that use them. Which side an edge takes was once read off the two cards' x alone,
/// and its port off the side's middle, and both are wrong for a card five columns wide: a
/// facility under its fourth column is not "to the left" of it, and the middle of its side is
/// nowhere near that facility. So an edge is first given a <see cref="Way"/>. Two cards one over
/// the other are joined by a <b>stub</b>, top to bottom, at the narrower card's own port, so the
/// line is one vertical run. Two cards with a card between them that covers both their columns,
/// a <b>barrier</b> no gutter between them passes, go <b>round</b> its nearer end, in the gutter
/// beyond it, which for a card starting at column 0 is the lane left of the origin. Every other
/// edge is the facing-sides elbow it always was. A graph of single cells meets no stub wider
/// than a cell, and a barrier only where a card stands between two in one column, which was
/// once drawn straight through; every other such graph routes as it did.
/// </para>
/// <para>
/// Deterministic, integer, and dependent only on the edges in the order given and the cards. It
/// knows nothing about what the edges carry, so it is worked out once per layout, never per tick.
/// </para>
/// </summary>
public static class GraphRouting
{
    /// <summary>Between neighbouring endpoints on one side of a card: clear of an arrowhead's width.</summary>
    public const int PortSpacing = 10;

    /// <summary>Between neighbouring vertical legs that share an x.</summary>
    public const int LaneSpacing = 10;

    /// <summary>How close to a card's corner a port may sit before the spread is compressed.</summary>
    private const int PortMargin = 12;

    /// <summary>How close to a gutter's edge a lane may sit before the spread is compressed.</summary>
    private const int LaneMargin = 8;

    /// <summary>
    /// The largest lane whose every ordering is tried. Six is 720 orderings, which is nothing once
    /// per layout; above it the lane keeps edge order, and the shipped vessel has none so wide.
    /// </summary>
    private const int MaxPermutedLane = 6;

    /// <summary>How many times every elbow is offered its best leg against the others' current ones.</summary>
    private const int LegPasses = 2;

    /// <summary>
    /// The most times every edge is offered the other way round. Each change taken strictly lowers
    /// the crossings, so the passes end on their own; the cap only bounds the cost of a large graph.
    /// </summary>
    private const int DetourPasses = 4;

    /// <summary>An overlap runs two lines into one, which is worse than any single crossing.</summary>
    private const int OverlapWeight = 2;

    private enum Side
    {
        Left,
        Right,
        Top,
        Bottom,
    }

    /// <summary>
    /// One polyline per edge, in the order given. An edge whose two ends are one card collapses to
    /// a single point drawn twice: a self-route is a definition error, and a stray backwards line
    /// would be a worse answer than nothing.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<(int X, int Y)>> Route(
        IReadOnlyList<(Rect From, Rect To)> edges,
        IReadOnlyCollection<Rect>? cards = null)
    {
        var walls = cards ?? Array.Empty<Rect>();
        var detours = new bool[edges.Count];

        // Once, here: a way is a function of the two cards and the walls alone, and the port,
        // the lay and the detour pass must all read the same one.
        var ways = edges.Select(edge => WayOf(edge.From, edge.To, walls)).ToArray();
        var best = Lay(edges, walls, ways, detours)!;
        var (bestHits, bestCrossings) = Score(edges, walls, best);

        // Each edge in turn is offered the other way, round its source or back to the facing
        // sides, against the whole layout as it stands, and takes it only if that strictly lowers
        // the crossings and runs through no more cards. Strictly, so a graph that has no reason to
        // go round routes exactly as it did before the detour existed, and so the passes end.
        // Again until a pass changes nothing, because an edge sent round early, while a later one
        // still cut across everything, can be worse off once that later one has gone round too.
        for (var pass = 0; pass < DetourPasses; pass++)
        {
            var changed = false;

            for (var i = 0; i < edges.Count; i++)
            {
                // Only a facing-sides elbow has another way to offer. A stub has nowhere else to
                // go, and an edge already going round a barrier is on the one way there is.
                if (ways[i].Kind != WayKind.Elbow)
                {
                    continue;
                }

                detours[i] = !detours[i];
                if (Lay(edges, walls, ways, detours) is { } trial &&
                    Score(edges, walls, trial) is var (hits, crossings) &&
                    hits <= bestHits && crossings < bestCrossings)
                {
                    (best, bestHits, bestCrossings) = (trial, hits, crossings);
                    changed = true;
                }
                else
                {
                    detours[i] = !detours[i];
                }
            }

            if (!changed)
            {
                break;
            }
        }

        return best;
    }

    private static readonly object MemoryLock = new();
    private static ((Rect From, Rect To)[] Edges, Rect[] Cards, IReadOnlyList<IReadOnlyList<(int X, int Y)>> Routes)? _remembered;

    /// <summary>
    /// <see cref="Route"/>, answered from memory when the layout is the same as the last one
    /// routed. The base graph is freed on every view change and routes again on every mount, and
    /// with the detour a route costs a few hundred milliseconds where it cost a few, so every
    /// Ctrl+1, every return from another view and every presenter jump stalled for it. Route is a pure
    /// function of the edges and the cards, so remembering it changes no answer.
    /// <para>
    /// Compared by value, edge by edge and card by card in the order given, never by reference: a
    /// remount builds its lists afresh, and a reference test would miss every time. One layout is
    /// remembered, because a process shows one vessel; a different one is routed afresh and
    /// replaces it. Shared by every caller, so a caller must not write into what it is handed.
    /// </para>
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<(int X, int Y)>> Remembered(
        IReadOnlyList<(Rect From, Rect To)> edges,
        IReadOnlyCollection<Rect>? cards = null)
    {
        var edgeKey = edges.ToArray();
        var cardKey = (cards ?? Array.Empty<Rect>()).ToArray();

        lock (MemoryLock)
        {
            if (_remembered is { } memory &&
                memory.Edges.SequenceEqual(edgeKey) &&
                memory.Cards.SequenceEqual(cardKey))
            {
                return memory.Routes;
            }
        }

        var routes = Route(edgeKey, cardKey);

        lock (MemoryLock)
        {
            _remembered = (edgeKey, cardKey, routes);
        }

        return routes;
    }

    /// <summary>
    /// The whole layout for one choice of which edges go round: ports, legs and lanes. Null when an
    /// edge sent round has no gutter beyond its source clear of every card, so that choice is not
    /// a layout at all.
    /// </summary>
    private static (int X, int Y)[][]? Lay(
        IReadOnlyList<(Rect From, Rect To)> edges, IReadOnlyCollection<Rect> cards, Way[] ways, bool[] detours)
    {
        var count = edges.Count;
        var ports = Ports(edges, ways, detours);
        var routes = new (int X, int Y)[count][];
        var elbows = new Elbow?[count];

        for (var i = 0; i < count; i++)
        {
            var (from, to) = edges[i];
            var obstacles = cards.Append(from).Append(to).ToList();

            if (from == to)
            {
                var mid = (from.X + (from.W / 2), from.Y + (from.H / 2));
                routes[i] = new[] { mid, mid };
            }
            else if (ways[i] is { Kind: not WayKind.Elbow } way)
            {
                if (way.Kind == WayKind.Round && Round(from, to, way, ports[i], obstacles) is { } round)
                {
                    elbows[i] = round;
                    routes[i] = round.At(round.Candidates[0]);
                }
                else
                {
                    // A stub, or a way round with no leg clear beyond the barrier: straight is
                    // what the router did before it knew a barrier from a gap. For a way round
                    // that is a line through the barrier, which nothing here can report; it is
                    // the layout's to avoid, and a test of the layout's to catch.
                    routes[i] = Vertical(from, to, ports[i]);
                }
            }
            else if (detours[i])
            {
                if (Detour(from, to, ports[i], obstacles) is not { } detour)
                {
                    return null;
                }

                elbows[i] = detour;
                routes[i] = detour.At(detour.Candidates[0]);
            }
            else if (Horizontal(from, to, ports[i], obstacles) is { } elbow)
            {
                elbows[i] = elbow;
                routes[i] = elbow.At(elbow.Candidates[0]);
            }
            else
            {
                routes[i] = Straight(from, to, ports[i]);
            }
        }

        ChooseLegs(elbows, routes);
        SpreadLanes(elbows, routes, cards);

        return routes;
    }

    /// <summary>
    /// How many routes run through a card, the two each joins included, and how many times the
    /// routes cross one another: the two numbers a detour is judged by, in that order.
    /// </summary>
    private static (int Hits, int Crossings) Score(
        IReadOnlyList<(Rect From, Rect To)> edges, IReadOnlyCollection<Rect> cards, (int X, int Y)[][] routes)
    {
        var hits = 0;
        var crossings = 0;

        for (var i = 0; i < routes.Length; i++)
        {
            hits += cards.Append(edges[i].From).Append(edges[i].To).Distinct()
                .Count(card => GraphGeometry.Crosses(routes[i], card));

            for (var j = i + 1; j < routes.Length; j++)
            {
                crossings += Crossings(routes[i], routes[j]);
            }
        }

        return (hits, crossings);
    }

    /// <summary>
    /// How many times two polylines cross, an overlapping run counting <see cref="OverlapWeight"/>.
    /// A touch counts as a crossing: two lines meeting at a point read as a junction, and nothing on
    /// this graph is one.
    /// </summary>
    public static int Crossings(IReadOnlyList<(int X, int Y)> a, IReadOnlyList<(int X, int Y)> b)
    {
        var total = 0;

        for (var i = 1; i < a.Count; i++)
        {
            for (var j = 1; j < b.Count; j++)
            {
                total += SegmentCrossings(a[i - 1], a[i], b[j - 1], b[j]);
            }
        }

        return total;
    }

    /// <summary>
    /// The offset along its side of each edge's two endpoints, from that side's midpoint, centred
    /// on the endpoints whose far end is level with this card, or on the whole group if none is.
    /// </summary>
    private static (int From, int To)[] Ports(
        IReadOnlyList<(Rect From, Rect To)> edges, Way[] ways, bool[] detours)
    {
        var result = new (int From, int To)[edges.Count];

        // A stub's end on the wider of its two cards, which takes the narrower card's port and is
        // spread with nothing: edge, and whether that end is the edge's source.
        var carried = new List<(int Edge, bool AtFrom)>();
        var groups = new Dictionary<(Rect Card, Side Side), List<(int Edge, bool AtFrom, int Far, int Reach)>>();
        var keys = new List<(Rect Card, Side Side)>();

        void Add(Rect card, Side side, int edge, bool atFrom, Rect far, int reach)
        {
            if (!groups.TryGetValue((card, side), out var members))
            {
                members = new List<(int Edge, bool AtFrom, int Far, int Reach)>();
                groups[(card, side)] = members;
                keys.Add((card, side));
            }

            members.Add((edge, atFrom, Along(side, far), reach));
        }

        for (var i = 0; i < edges.Count; i++)
        {
            var (from, to) = edges[i];
            if (from == to)
            {
                continue;
            }

            // How far apart the two facing sides are: where an elbow can turn at the farthest. An
            // edge going round leaves by the source's far side, and reaches the whole way round.
            var way = ways[i];
            var (leave, arrive) = (way.Leave, way.Arrive);
            int reach;
            if (way.Kind == WayKind.Stub)
            {
                // One vertical line, so the port is the narrower card's to choose, and the wider
                // card's end stands wherever that puts it. Spread along the wide card's own side
                // it would sit near that side's middle, columns away from the card it joins.
                if (from.W != to.W)
                {
                    var narrowIsFrom = from.W < to.W;
                    Add(narrowIsFrom ? from : to, narrowIsFrom ? leave : arrive, i, narrowIsFrom, narrowIsFrom ? to : from, 0);
                    carried.Add((i, !narrowIsFrom));
                    continue;
                }

                reach = 0;
            }
            else if (way.Kind == WayKind.Round)
            {
                // The whole way there, so of two edges leaving one side for the same end of a
                // barrier the one going farther leaves outside the other and turns outside it.
                reach = Math.Abs(Along(Side.Left, from) - Along(Side.Left, to)) +
                        Math.Abs(Along(Side.Top, from) - Along(Side.Top, to));
            }
            else if (detours[i])
            {
                leave = leave == Side.Left ? Side.Right : Side.Left;
                reach = Math.Abs(DetourSides(from, to).Arrive - DetourSides(from, to).Leave) +
                        Math.Abs(Along(arrive, from) - Along(arrive, to));
            }
            else
            {
                reach = Math.Abs(HorizontalSides(from, to).Arrive - HorizontalSides(from, to).Leave);
            }

            Add(from, leave, i, atFrom: true, to, reach);
            Add(to, arrive, i, atFrom: false, from, reach);
        }

        foreach (var key in keys)
        {
            var (card, side) = key;
            var own = Along(side, card);

            // Edges heading towards the side's start (up, or left), then level ones, then those
            // heading towards its end, so a fan never crosses itself at the card. Within a heading
            // they nest: the one reaching farthest across stands farthest from where they turn, so
            // every nearer turn happens inside it rather than across it. That, and not the far
            // end's height alone, is what kept Factory Alpha's line to the storage, which turns
            // early, from cutting across the two treatment lines that ran on past it.
            var sorted = groups[key]
                .OrderBy(member => Math.Sign(member.Far - own))
                .ThenBy(member => member.Far < own ? member.Reach : member.Far > own ? -member.Reach : 0)
                .ThenBy(member => member.Far)
                .ThenBy(member => member.Edge)
                .ToList();

            var level = sorted.FindIndex(member => member.Far == own);
            var centre = level < 0
                ? sorted.Count - 1
                : level + sorted.FindLastIndex(member => member.Far == own);

            var offsets = sorted.Select((_, k) => ((2 * k) - centre) * PortSpacing / 2).ToList();

            // Compressed rather than allowed off the side: a port past the corner would draw its
            // line out of the card's edge where nothing is.
            var room = ((side is Side.Left or Side.Right ? card.H : card.W) / 2) - PortMargin;
            var widest = offsets.Count == 0 ? 0 : offsets.Max(Math.Abs);
            if (widest > room)
            {
                offsets = offsets.Select(offset => offset * room / widest).ToList();
            }

            for (var k = 0; k < sorted.Count; k++)
            {
                var (edge, atFrom, _, _) = sorted[k];
                result[edge] = atFrom ? (offsets[k], result[edge].To) : (result[edge].From, offsets[k]);
            }
        }

        foreach (var (edge, atFrom) in carried)
        {
            var (from, to) = edges[edge];
            var (wide, narrow) = atFrom ? (from, to) : (to, from);
            var offset = atFrom ? result[edge].To : result[edge].From;
            var carriedOffset = Along(Side.Top, narrow) + offset - Along(Side.Top, wide);
            result[edge] = atFrom ? (carriedOffset, result[edge].To) : (result[edge].From, carriedOffset);
        }

        return result;
    }

    /// <summary>
    /// Two cards in one column: leave the side facing the other, and arrive at its facing side. A
    /// jog halfway when the two ports differ, which only a crowded side causes.
    /// </summary>
    private static (int X, int Y)[] Vertical(Rect from, Rect to, (int From, int To) ports)
    {
        var (leaveY, arriveY) = to.Y > from.Y ? (from.Y + from.H, to.Y) : (from.Y, to.Y + to.H);
        var midY = (leaveY + arriveY) / 2;
        var x1 = from.X + (from.W / 2) + ports.From;
        var x2 = to.X + (to.W / 2) + ports.To;

        return x1 == x2
            ? new[] { (x1, leaveY), (x1, midY), (x1, arriveY) }
            : new[] { (x1, leaveY), (x1, midY), (x2, midY), (x2, arriveY) };
    }

    /// <summary>A level route between facing sides, with a midpoint vertex for its label.</summary>
    private static (int X, int Y)[] Straight(Rect from, Rect to, (int From, int To) ports)
    {
        var (leaveX, arriveX) = HorizontalSides(from, to);
        var y = from.Y + (from.H / 2) + ports.From;

        return new[] { (leaveX, y), ((leaveX + arriveX) / 2, y), (arriveX, y) };
    }

    /// <summary>
    /// Two cards in different columns: an elbow, unless the two ports are level, when it is
    /// <see cref="Straight"/> and this answers null. Straight routes are not rerouted, because
    /// there is nowhere else for them to go.
    /// <para>
    /// The candidate legs are the midpoint, then every gutter between the two sides, nearest the
    /// midpoint first and nearer the target on a tie, keeping only those that cross no card. The
    /// two cards an edge joins are obstacles too: its legs end on their sides, which does not count
    /// as crossing, but its elbow must not stand inside either. With nothing clear, the midpoint.
    /// </para>
    /// </summary>
    private static Elbow? Horizontal(Rect from, Rect to, (int From, int To) ports, IReadOnlyList<Rect> obstacles)
    {
        var (leaveX, arriveX) = HorizontalSides(from, to);
        var y1 = from.Y + (from.H / 2) + ports.From;
        var y2 = to.Y + (to.H / 2) + ports.To;

        if (y1 == y2)
        {
            return null;
        }

        var midX = (leaveX + arriveX) / 2;
        var lo = Math.Min(leaveX, arriveX);
        var hi = Math.Max(leaveX, arriveX);
        const int stride = GraphGeometry.StrideX;

        var gutters = Enumerable.Range(0, (hi / stride) + 1)
            .Select(column => (column * stride) + GraphGeometry.CellWidth + (GraphGeometry.GutterX / 2))
            .Where(x => x > lo && x < hi && x != midX)
            .OrderBy(x => Math.Abs(x - midX))
            .ThenBy(x => Math.Abs(x - arriveX));

        var elbow = new Elbow(leaveX, y1, arriveX, y2, Array.Empty<int>());
        var clear = gutters.Prepend(midX)
            .Where(x => Clear(elbow.At(x), obstacles))
            .ToArray();

        var candidates = clear.Length > 0 ? clear : new[] { midX };
        return elbow with { Candidates = candidates, Leg = candidates[0] };
    }

    /// <summary>
    /// The way round: leave by the source's side facing away from the target, turn in a gutter
    /// beyond it, and come back past the source to the target's facing side. For the edge a
    /// facing-side elbow cannot reach without cutting across a fan of other routes: the shipped
    /// hangar under the pads, fed from the factory column, whose routes in from the storage stand
    /// between every factory and the hangar on the near side and nowhere on the far one.
    /// <para>
    /// The candidate legs are the gutters beyond the source, nearest first, keeping only those that
    /// cross no card. The two ways are not alike. Rightward, they reach one gutter past the
    /// outermost card, which is the gutter a route round the last column runs in. Leftward, they
    /// stop at the gutter after column 0, because the gutters are counted from the origin and
    /// a detour is a way round one card: a detour can never pass left of column 0, and one leaving
    /// column 0 leftward has no way round at all. The lane left of column 0 is <see cref="Round"/>'s,
    /// for the one edge that needs it, an edge going round a card that starts there. With none clear there is no way round, and this
    /// answers null. It is offered, never imposed: <see cref="Route"/> keeps it
    /// only where it strictly lowers the crossings.
    /// </para>
    /// </summary>
    private static Elbow? Detour(Rect from, Rect to, (int From, int To) ports, IReadOnlyList<Rect> obstacles)
    {
        var (leaveX, arriveX) = DetourSides(from, to);
        var y1 = from.Y + (from.H / 2) + ports.From;
        var y2 = to.Y + (to.H / 2) + ports.To;
        var right = leaveX > arriveX;
        var outermost = obstacles.Max(card => card.X + card.W) + (GraphGeometry.GutterX / 2);
        const int stride = GraphGeometry.StrideX;

        var gutters = Enumerable.Range(0, (outermost / stride) + 1)
            .Select(column => (column * stride) + GraphGeometry.CellWidth + (GraphGeometry.GutterX / 2))
            .Where(x => right ? x > leaveX && x <= outermost : x < leaveX)
            .OrderBy(x => Math.Abs(x - leaveX));

        var elbow = new Elbow(leaveX, y1, arriveX, y2, Array.Empty<int>());
        var clear = gutters
            .Where(x => Clear(elbow.At(x), obstacles))
            .ToArray();

        return clear.Length == 0 ? null : elbow with { Candidates = clear, Leg = clear[0] };
    }

    /// <summary>
    /// Offers each elbow, in edge order, the candidate leg that crosses the fewest other edges as
    /// they stand, keeping the earlier candidate on a tie. A second pass lets an edge answer the
    /// choices made after it.
    /// </summary>
    private static void ChooseLegs(Elbow?[] elbows, (int X, int Y)[][] routes)
    {
        for (var pass = 0; pass < LegPasses; pass++)
        {
            for (var i = 0; i < elbows.Length; i++)
            {
                if (elbows[i] is not { } elbow)
                {
                    continue;
                }

                var best = elbow.Candidates[0];
                var bestScore = int.MaxValue;

                foreach (var leg in elbow.Candidates)
                {
                    var route = elbow.At(leg);
                    var score = 0;
                    for (var j = 0; j < routes.Length; j++)
                    {
                        // An edge whose leg is on this x will share a lane with this one, and the
                        // lanes are ordered afterwards to cross as little as they can. Scored here,
                        // the two would read as one overlap, and two lines that belong side by side
                        // in one gutter would each be sent to a worse one apart.
                        if (j != i && elbows[j]?.Leg != leg)
                        {
                            score += Crossings(route, routes[j]);
                        }
                    }

                    if (score < bestScore)
                    {
                        (best, bestScore) = (leg, score);
                    }
                }

                elbows[i] = elbow with { Leg = best };
                routes[i] = elbow.At(best);
            }
        }
    }

    /// <summary>
    /// Spreads the legs that share an x into side-by-side lanes, centred on it, trying every order
    /// of a lane up to <see cref="MaxPermutedLane"/> and keeping the one with the fewest crossings
    /// that runs through no card. Lanes are compressed to fit a gutter, since that is where most
    /// shared legs stand.
    /// </summary>
    private static void SpreadLanes(Elbow?[] elbows, (int X, int Y)[][] routes, IReadOnlyCollection<Rect> cards)
    {
        var lanes = Enumerable.Range(0, elbows.Length)
            .Where(i => elbows[i] is not null)
            .GroupBy(i => elbows[i]!.Leg)
            .Where(lane => lane.Count() > 1)
            .OrderBy(lane => lane.Key)
            .Select(lane => lane.ToArray())
            .ToList();

        foreach (var members in lanes)
        {
            var size = members.Length;
            var spacing = Math.Min(LaneSpacing, (GraphGeometry.GutterX - (2 * LaneMargin)) / (size - 1));
            var slots = Enumerable.Range(0, size).Select(k => ((2 * k) - (size - 1)) * spacing / 2).ToArray();
            var inLane = members.ToHashSet();

            (int X, int Y)[][] Place(int[] order) =>
                order.Select((edge, slot) => elbows[edge]!.At(elbows[edge]!.Leg + slots[slot])).ToArray();

            int Score((int X, int Y)[][] placed)
            {
                if (placed.Any(route => cards.Any(card => GraphGeometry.Crosses(route, card))))
                {
                    return int.MaxValue;
                }

                var score = 0;
                for (var a = 0; a < placed.Length; a++)
                {
                    for (var j = 0; j < routes.Length; j++)
                    {
                        if (!inLane.Contains(j))
                        {
                            score += Crossings(placed[a], routes[j]);
                        }
                    }

                    for (var b = a + 1; b < placed.Length; b++)
                    {
                        score += Crossings(placed[a], placed[b]);
                    }
                }

                return score;
            }

            var orders = size <= MaxPermutedLane ? Permutations(members) : new[] { members };
            var best = members;
            var bestScore = int.MaxValue;

            foreach (var order in orders)
            {
                var score = Score(Place(order));
                if (score < bestScore)
                {
                    (best, bestScore) = (order, score);
                }
            }

            // Every order runs through a card: the lane stays unspread, which is no worse than the
            // legs it was given, rather than spread through something.
            if (bestScore == int.MaxValue)
            {
                continue;
            }

            var final = Place(best);
            for (var slot = 0; slot < best.Length; slot++)
            {
                routes[best[slot]] = final[slot];
            }
        }
    }

    /// <summary>Every order of the items, the given order first, then lexicographically by position.</summary>
    private static IEnumerable<int[]> Permutations(int[] items)
    {
        if (items.Length <= 1)
        {
            yield return items;
            yield break;
        }

        for (var i = 0; i < items.Length; i++)
        {
            var rest = items.Where((_, k) => k != i).ToArray();
            foreach (var tail in Permutations(rest))
            {
                yield return tail.Prepend(items[i]).ToArray();
            }
        }
    }

    private static int SegmentCrossings((int X, int Y) a1, (int X, int Y) a2, (int X, int Y) b1, (int X, int Y) b2)
    {
        var aLevel = a1.Y == a2.Y;
        var bLevel = b1.Y == b2.Y;

        if (a1 == a2 || b1 == b2)
        {
            return 0;
        }

        if (aLevel != bLevel)
        {
            var (level1, level2, upright1, upright2) = aLevel ? (a1, a2, b1, b2) : (b1, b2, a1, a2);
            var x = upright1.X;
            var y = level1.Y;
            var inLevel = x >= Math.Min(level1.X, level2.X) && x <= Math.Max(level1.X, level2.X);
            var inUpright = y >= Math.Min(upright1.Y, upright2.Y) && y <= Math.Max(upright1.Y, upright2.Y);
            return inLevel && inUpright ? 1 : 0;
        }

        if (aLevel)
        {
            if (a1.Y != b1.Y)
            {
                return 0;
            }

            var overlap = Math.Min(Math.Max(a1.X, a2.X), Math.Max(b1.X, b2.X)) -
                          Math.Max(Math.Min(a1.X, a2.X), Math.Min(b1.X, b2.X));
            return overlap > 0 ? OverlapWeight : 0;
        }

        if (a1.X != b1.X)
        {
            return 0;
        }

        var run = Math.Min(Math.Max(a1.Y, a2.Y), Math.Max(b1.Y, b2.Y)) -
                  Math.Max(Math.Min(a1.Y, a2.Y), Math.Min(b1.Y, b2.Y));
        return run > 0 ? OverlapWeight : 0;
    }

    /// <summary>How an edge gets from one card to the other. See the class's own account of the three.</summary>
    private enum WayKind
    {
        Elbow,
        Stub,
        Round,
    }

    /// <summary>
    /// An edge's kind, the side it leaves by and the side it arrives at, and for one going round,
    /// the card it goes round and which end of it.
    /// </summary>
    private readonly record struct Way(WayKind Kind, Side Leave, Side Arrive, Rect Barrier, Side End);

    /// <summary>
    /// Which way an edge goes, from the two cards and what stands between them, and never from
    /// what any other edge does, so it is the same answer wherever it is asked.
    /// <para>
    /// Two cards one over the other, the narrower inside the wider's columns, are a stub, top to
    /// bottom. For two cards of one width that is the same column, which is what this asked before
    /// any card was wide.
    /// </para>
    /// <para>
    /// A <b>barrier</b> is a card wholly between the two in height that no line between them gets
    /// past: for a stub, one standing over any of the narrower card's columns, and for any other
    /// pair, one covering both their columns, so that every gutter between them runs into it. The
    /// edge goes round the end of it nearer them, the left on a tie. Each end of the edge then
    /// chooses its own side, by one rule (<see cref="EndSide"/>), so the answer does not depend on
    /// which of the two cards the edge is said to start at. Before barriers were known, two cards
    /// in one column with a third between them were joined straight through it.
    /// </para>
    /// <para>
    /// Everything else presents its left and right sides.
    /// </para>
    /// </summary>
    private static Way WayOf(Rect from, Rect to, IReadOnlyCollection<Rect> cards)
    {
        var below = to.Y > from.Y;
        var (upper, lower) = below ? (from, to) : (to, from);
        var apart = upper.Y + upper.H <= lower.Y;

        if (apart)
        {
            var stacked = (from.X >= to.X && from.X + from.W <= to.X + to.W) ||
                          (to.X >= from.X && to.X + to.W <= from.X + from.W);
            var narrow = from.W <= to.W ? from : to;
            var left = stacked ? narrow.X : Math.Min(from.X, to.X);
            var right = stacked ? narrow.X + narrow.W : Math.Max(from.X + from.W, to.X + to.W);

            foreach (var card in cards)
            {
                if (card == from || card == to || card.Y < upper.Y + upper.H || card.Y + card.H > lower.Y)
                {
                    continue;
                }

                var inTheWay = stacked
                    ? card.X < right && card.X + card.W > left
                    : card.X <= left && card.X + card.W >= right;
                if (!inTheWay)
                {
                    continue;
                }

                var end = left - card.X <= card.X + card.W - right ? Side.Left : Side.Right;
                var lane = end == Side.Left ? card.X - 1 : card.X + card.W + 1;

                return new Way(
                    WayKind.Round,
                    EndSide(from, lane, end, facing: below ? Side.Bottom : Side.Top, cards),
                    EndSide(to, lane, end, facing: below ? Side.Top : Side.Bottom, cards),
                    card,
                    end);
            }

            if (stacked)
            {
                return below
                    ? new Way(WayKind.Stub, Side.Bottom, Side.Top, default, default)
                    : new Way(WayKind.Stub, Side.Top, Side.Bottom, default, default);
            }
        }

        return to.X > from.X
            ? new Way(WayKind.Elbow, Side.Right, Side.Left, default, default)
            : new Way(WayKind.Elbow, Side.Left, Side.Right, default, default);
    }

    /// <summary>
    /// The side one end of a way round uses, given the lane just beyond the barrier's end. A card
    /// the lane runs over, a wide one reaching past the barrier, is met on the side that faces the
    /// barrier, straight off the lane. Otherwise it is the side nearer the barrier's end where the
    /// run between that side and the lane is clear, and the side facing away from the barrier
    /// where a row neighbour stands in it: the gutter beyond the card's own row is the one way out
    /// of a row that is full. Asked of the target alone, a source in the middle of its row had no
    /// way to the lane, and the edge was drawn straight through the barrier.
    /// </summary>
    private static Side EndSide(Rect card, int lane, Side end, Side facing, IReadOnlyCollection<Rect> cards)
    {
        if (lane > card.X && lane < card.X + card.W)
        {
            return facing;
        }

        var level = card.Y + (card.H / 2);
        var run = new[] { (lane, level), (end == Side.Left ? card.X : card.X + card.W, level) };
        if (!cards.Any(other => other != card && GraphGeometry.Crosses(run, other)))
        {
            return end;
        }

        return facing == Side.Top ? Side.Bottom : Side.Top;
    }

    /// <summary>
    /// The way round a barrier: turn in a gutter beyond the end <see cref="WayOf"/> chose, leaving
    /// and arriving by the sides it chose. The candidate legs are the gutters beyond the barrier,
    /// nearest first, that cross no card; leftward they include the lane before column 0, which
    /// exists for a barrier that starts there, and rightward one gutter past the last card. An end
    /// met straight off the lane has no port of its own to reach, so its leg must lie over that
    /// card. Null when no leg is clear.
    /// </summary>
    private static Elbow? Round(Rect from, Rect to, Way way, (int From, int To) ports, IReadOnlyList<Rect> obstacles)
    {
        var leftward = way.End == Side.Left;
        var below = to.Y > from.Y;
        const int stride = GraphGeometry.StrideX;
        var end = leftward ? way.Barrier.X : way.Barrier.X + way.Barrier.W;
        var outermost = Math.Max(end, obstacles.Max(card => card.X + card.W)) + (GraphGeometry.GutterX / 2);

        var elbow = new Elbow(0, 0, 0, 0, Array.Empty<int>());

        if (way.Leave == way.End)
        {
            elbow = elbow with { LeaveX = leftward ? from.X : from.X + from.W, Y1 = from.Y + (from.H / 2) + ports.From };
        }
        else
        {
            var top = way.Leave == Side.Top;
            elbow = elbow with { LeaveX = from.X + (from.W / 2) + ports.From, Y1 = top ? from.Y : from.Y + from.H };
            elbow = top == below
                ? elbow with { HeadY = top ? from.Y - (GraphGeometry.GutterY / 2) : from.Y + from.H + (GraphGeometry.GutterY / 2) }
                : elbow with { DropOut = true };
        }

        if (way.Arrive == way.End)
        {
            elbow = elbow with { ArriveX = leftward ? to.X : to.X + to.W, Y2 = to.Y + (to.H / 2) + ports.To };
        }
        else
        {
            var top = way.Arrive == Side.Top;
            elbow = elbow with { ArriveX = to.X + (to.W / 2) + ports.To, Y2 = top ? to.Y : to.Y + to.H };
            elbow = top == below
                ? elbow with { DropIn = true }
                : elbow with { LaneY = top ? to.Y - (GraphGeometry.GutterY / 2) : to.Y + to.H + (GraphGeometry.GutterY / 2) };
        }

        var clear = Enumerable.Range(-1, (outermost / stride) + 2)
            .Select(column => (column * stride) + GraphGeometry.CellWidth + (GraphGeometry.GutterX / 2))
            .Where(x => leftward ? x < end : x > end && x <= outermost)
            .Where(x => !elbow.DropOut || (x > from.X && x < from.X + from.W))
            .Where(x => !elbow.DropIn || (x > to.X && x < to.X + to.W))
            .OrderBy(x => Math.Abs(x - end))
            .Where(x => Clear(elbow.At(x), obstacles))
            .ToArray();

        return clear.Length == 0 ? null : elbow with { Candidates = clear, Leg = clear[0] };
    }

    /// <summary>Whether a candidate route runs through none of the cards. The route is built once and asked of each.</summary>
    private static bool Clear((int X, int Y)[] path, IReadOnlyList<Rect> obstacles) =>
        !obstacles.Any(card => GraphGeometry.Crosses(path, card));

    /// <summary>A card's midpoint along a side's own axis: y for a left or right side, x for top or bottom.</summary>
    private static int Along(Side side, Rect card) =>
        side is Side.Left or Side.Right ? card.Y + (card.H / 2) : card.X + (card.W / 2);

    private static (int Leave, int Arrive) HorizontalSides(Rect from, Rect to) =>
        to.X > from.X ? (from.X + from.W, to.X) : (from.X, to.X + to.W);

    /// <summary>A detour's x at each end: the source's side facing away, the target's facing side.</summary>
    private static (int Leave, int Arrive) DetourSides(Rect from, Rect to) =>
        to.X > from.X ? (from.X, to.X) : (from.X + from.W, to.X + to.W);

    /// <summary>
    /// An elbow between two ports, and the legs it may turn at. The plain one leaves a side, turns
    /// at its leg and arrives at a side. A way round may differ at either end: with a
    /// <see cref="HeadY"/> it leaves a top or bottom and runs along that lane to its leg; with a
    /// <see cref="LaneY"/> it runs from its leg along that lane and turns in to a top or bottom,
    /// which is where <see cref="Y2"/> then is; and an end that is <see cref="DropOut"/> or
    /// <see cref="DropIn"/> is met by the leg itself, on the card's edge at the leg's x.
    /// </summary>
    private sealed record Elbow(int LeaveX, int Y1, int ArriveX, int Y2, int[] Candidates)
    {
        public int Leg { get; init; }

        public int? HeadY { get; init; }

        public int? LaneY { get; init; }

        public bool DropOut { get; init; }

        public bool DropIn { get; init; }

        public (int X, int Y)[] At(int leg)
        {
            var points = new List<(int X, int Y)>(6);

            if (DropOut)
            {
                points.Add((leg, Y1));
            }
            else if (HeadY is { } head)
            {
                points.Add((LeaveX, Y1));
                points.Add((LeaveX, head));
                points.Add((leg, head));
            }
            else
            {
                points.Add((LeaveX, Y1));
                points.Add((leg, Y1));
            }

            if (DropIn)
            {
                points.Add((leg, Y2));
            }
            else if (LaneY is { } lane)
            {
                points.Add((leg, lane));
                points.Add((ArriveX, lane));
                points.Add((ArriveX, Y2));
            }
            else
            {
                points.Add((leg, Y2));
                points.Add((ArriveX, Y2));
            }

            return points.ToArray();
        }
    }
}
