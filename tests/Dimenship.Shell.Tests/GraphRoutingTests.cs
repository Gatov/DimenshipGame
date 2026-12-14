using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class GraphRoutingTests
{
    private static (int X, int Y, int W, int H) Cell(int column, int row) => GraphGeometry.CellRect(column, row);

    private static IReadOnlyList<(int X, int Y)> One((int, int, int, int) from, (int, int, int, int) to) =>
        GraphRouting.Route(new[] { (from, to) })[0];

    /// <summary>
    /// The shipped vessel's cards, by cell, on its four rows: power under the reactors, the
    /// extractor under Resource Storage and between the pads, both reactors, the three factories,
    /// both pads and the hangar under them.
    /// </summary>
    private static readonly (int X, int Y, int W, int H)[] Cards =
        new[] { (0, 2), (2, 2), (2, 1), (0, 0), (0, 1), (4, 0), (4, 1), (4, 2), (1, 2), (3, 2), (2, 3) }
            .Select(cell => Cell(cell.Item1, cell.Item2))
            .ToArray();

    private static readonly (int X, int Y, int W, int H) Extractor = Cell(2, 2);
    private static readonly (int X, int Y, int W, int H) Storage = Cell(2, 1);
    private static readonly (int X, int Y, int W, int H) ReactorAlpha = Cell(0, 0);
    private static readonly (int X, int Y, int W, int H) ReactorBeta = Cell(0, 1);
    private static readonly (int X, int Y, int W, int H) FactoryAlpha = Cell(4, 0);
    private static readonly (int X, int Y, int W, int H) FactoryBeta = Cell(4, 1);
    private static readonly (int X, int Y, int W, int H) FactoryGamma = Cell(4, 2);
    private static readonly (int X, int Y, int W, int H) PadOne = Cell(1, 2);
    private static readonly (int X, int Y, int W, int H) PadTwo = Cell(3, 2);
    private static readonly (int X, int Y, int W, int H) Hangar = Cell(2, 3);

    /// <summary>
    /// The shipped vessel's drawn edges, as the base graph merges them: one per route, except an
    /// opposing pair, in route declaration order, then the two docking clamps, which are drawn
    /// edges with no route behind them and are routed with the belts so neither crosses the other.
    /// </summary>
    private static readonly ((int X, int Y, int W, int H) From, (int X, int Y, int W, int H) To)[] Edges =
    {
        (Extractor, Storage),           // extractor out
        (Storage, ReactorAlpha),        // reactor alpha feed and return
        (Storage, ReactorBeta),         // reactor beta feed and return
        (Storage, FactoryAlpha),        // factory alpha feed and return
        (Storage, FactoryBeta),         // factory beta feed and return
        (FactoryAlpha, FactoryBeta),    // link a-b
        (FactoryBeta, FactoryGamma),    // link b-c
        (FactoryGamma, Storage),        // factory gamma return and feed
        (Storage, FactoryBeta),         // factory beta component feed
        (FactoryAlpha, ReactorAlpha),   // reactor alpha treatment pair
        (FactoryAlpha, ReactorBeta),    // reactor beta treatment pair
        (FactoryAlpha, Hangar),         // factory alpha to the hangar
        (FactoryBeta, Hangar),          // factory beta to the hangar
        (FactoryGamma, Hangar),         // factory gamma to the hangar
        (Storage, PadOne),              // launch pad 1
        (Storage, PadTwo),              // launch pad 2
        (PadOne, Hangar),               // pad 1's docking clamp
        (PadTwo, Hangar),               // pad 2's docking clamp
    };

    private static IReadOnlyList<IReadOnlyList<(int X, int Y)>> Vessel() => GraphRouting.Route(Edges, Cards);

    [Test]
    public void ALoneSameRowEdge_RunsStraightBetweenTheFacingSides()
    {
        var from = Cell(0, 0);
        var to = Cell(1, 0);

        var midY = from.Y + (from.H / 2);
        Assert.That(One(from, to), Is.EqualTo(new[]
        {
            (from.X + from.W, midY),
            ((from.X + from.W + to.X) / 2, midY),
            (to.X, midY),
        }));
    }

    [Test]
    public void ASameRowEdge_LeavesTheLeftSideWhenTheTargetIsToTheLeft()
    {
        var from = Cell(1, 0);
        var to = Cell(0, 0);

        var points = One(from, to);

        Assert.That(points[0].X, Is.EqualTo(from.X), "it leaves the side facing the target");
        Assert.That(points[^1].X, Is.EqualTo(to.X + to.W), "and arrives at the target's facing side");
    }

    [Test]
    public void ALoneSameColumnEdge_RunsVerticallyBetweenTheFacingSides()
    {
        var from = Cell(0, 0);
        var to = Cell(0, 1);

        var midX = from.X + (from.W / 2);
        Assert.That(One(from, to), Is.EqualTo(new[]
        {
            (midX, from.Y + from.H),
            (midX, (from.Y + from.H + to.Y) / 2),
            (midX, to.Y),
        }));
    }

    [Test]
    public void ALoneDiagonalEdge_ElbowsMidwayBetweenTheCards()
    {
        var from = Cell(0, 0);
        var to = Cell(1, 1);

        var gutterX = (from.X + from.W + to.X) / 2;
        Assert.That(One(from, to), Is.EqualTo(new[]
        {
            (from.X + from.W, from.Y + (from.H / 2)),
            (gutterX, from.Y + (from.H / 2)),
            (gutterX, to.Y + (to.H / 2)),
            (to.X, to.Y + (to.H / 2)),
        }));
    }

    [TestCase(0, 0, 1, 0, TestName = "Same row")]
    [TestCase(0, 0, 0, 1, TestName = "Same column")]
    [TestCase(0, 0, 1, 1, TestName = "Diagonal")]
    public void TwoEdgesBetweenOnePair_NeitherOverprintNorCross(int fromCol, int fromRow, int toCol, int toRow)
    {
        var from = Cell(fromCol, fromRow);
        var to = Cell(toCol, toRow);

        var routes = GraphRouting.Route(new[] { (from, to), (from, to) });

        Assert.That(routes[1], Is.Not.EqualTo(routes[0]));
        Assert.That(GraphRouting.Crossings(routes[0], routes[1]), Is.Zero);
    }

    [Test]
    public void OnTheShippedVessel_EverySegmentIsAxisAligned()
    {
        foreach (var route in Vessel())
        {
            for (var i = 1; i < route.Count; i++)
            {
                Assert.That(
                    route[i].X == route[i - 1].X || route[i].Y == route[i - 1].Y, Is.True,
                    "an orthogonal edge must turn, never slant");
            }
        }
    }

    [Test]
    public void OnTheShippedVessel_NoEdgeRunsThroughACard_IncludingTheTwoItJoins()
    {
        var routes = Vessel();

        for (var i = 0; i < routes.Count; i++)
        {
            Assert.That(Cards.Where(card => GraphGeometry.Crosses(routes[i], card)), Is.Empty, $"edge {i}");
        }
    }

    [Test]
    public void OnTheShippedVessel_EveryEdgeStartsAndEndsOnTheSideOfItsCard()
    {
        var routes = Vessel();

        for (var i = 0; i < routes.Count; i++)
        {
            Assert.That(OnBorder(routes[i][0], Edges[i].From), Is.True, $"edge {i} leaves its card");
            Assert.That(OnBorder(routes[i][^1], Edges[i].To), Is.True, $"edge {i} arrives at its card");
        }
    }

    [Test]
    public void OnTheShippedVessel_NoTwoEdgesShareAnEndpoint()
    {
        var ends = Vessel().SelectMany(route => new[] { route[0], route[^1] }).ToList();

        Assert.That(ends, Is.Unique, "two arrowheads on one point read as one line");
    }

    [Test]
    public void OnTheShippedVessel_SameRowRoutesStayStraight()
    {
        var routes = Vessel();

        foreach (var i in new[] { 2, 4, 8, 9 })
        {
            Assert.That(routes[i].Select(point => point.Y).Distinct().Count(), Is.EqualTo(1), $"edge {i}");
        }
    }

    [Test]
    public void OnOneSide_AnEdgeHeadingUpLeavesAboveOneHeadingDown()
    {
        var routes = Vessel();

        var toFactoryAlpha = routes[3][0].Y;
        var toFactoryBeta = routes[4][0].Y;
        var fromFactoryGamma = routes[7][^1].Y;

        Assert.That(toFactoryAlpha, Is.LessThan(toFactoryBeta));
        Assert.That(toFactoryBeta, Is.LessThan(fromFactoryGamma));
    }

    /// <summary>
    /// The number the router exists to lower. The per-edge route it replaced crossed itself 11
    /// times on the six-row vessel, counting a touch as one and an overlap as two, and the router 5;
    /// the four-row layout that replaced it crosses twice. A change that raises this has made the
    /// graph harder to read; one that lowers it should lower the bound with it.
    /// </summary>
    [Test]
    public void OnTheShippedVessel_TheEdgesCrossAtMostAHandfulOfTimes()
    {
        var routes = Vessel();
        var crossings = 0;

        for (var i = 0; i < routes.Count; i++)
        {
            for (var j = i + 1; j < routes.Count; j++)
            {
                crossings += GraphRouting.Crossings(routes[i], routes[j]);
            }
        }

        Assert.That(crossings, Is.LessThanOrEqualTo(MaxCrossings));
    }

    private const int MaxCrossings = 2;

    /// <summary>
    /// The vessel before the hangar, routed by the router before the detour existed. Nothing on it
    /// has a reason to go round, so every polyline must come out byte for byte as it did: the
    /// detour is offered, never imposed, and taken only where it strictly lowers the crossings.
    /// </summary>
    [Test]
    public void ALayoutWithNoReasonToGoRound_RoutesExactlyAsBeforeTheDetour()
    {
        var cards = new[] { (4, 0), (2, 0), (2, 2), (0, 2), (0, 3), (4, 1), (4, 2), (4, 3), (1, 4), (3, 4) }
            .Select(cell => Cell(cell.Item1, cell.Item2))
            .ToArray();
        // The six-row vessel's own cells, which this test is pinned to, not the shipped ones.
        var storage = Cell(2, 2);
        var reactorAlpha = Cell(0, 2);
        var reactorBeta = Cell(0, 3);
        var factoryAlpha = Cell(4, 1);
        var factoryBeta = Cell(4, 2);
        var factoryGamma = Cell(4, 3);
        var edges = new[]
        {
            (Cell(2, 0), storage), (storage, reactorAlpha), (storage, reactorBeta), (storage, factoryAlpha),
            (storage, factoryBeta), (factoryAlpha, factoryBeta), (factoryBeta, factoryGamma), (factoryGamma, storage),
            (storage, factoryBeta), (factoryAlpha, reactorAlpha), (factoryAlpha, reactorBeta), (storage, Cell(1, 4)),
            (storage, Cell(3, 4)),
        };

        var before = new[]
        {
            new[] { (646, 128), (646, 232), (646, 336) },
            new[] { (536, 400), (378, 400), (220, 400) },
            new[] { (536, 410), (497, 410), (497, 563), (220, 563) },
            new[] { (756, 385), (909, 385), (909, 242), (1072, 242) },
            new[] { (756, 395), (914, 395), (1072, 395) },
            new[] { (1182, 296), (1182, 316), (1182, 336) },
            new[] { (1182, 464), (1182, 484), (1182, 504) },
            new[] { (1072, 568), (919, 568), (919, 415), (756, 415) },
            new[] { (756, 405), (914, 405), (1072, 405) },
            new[] { (1072, 222), (507, 222), (507, 390), (220, 390) },
            new[] { (1072, 232), (517, 232), (517, 573), (220, 573) },
            new[] { (536, 420), (527, 420), (527, 736), (488, 736) },
            new[] { (756, 425), (780, 425), (780, 736), (804, 736) },
        };

        Assert.That(GraphRouting.Route(edges, cards), Is.EqualTo(before));
    }

    /// <summary>
    /// A short wall between two cards stands in the only gutter a facing-side elbow from the top
    /// card to the bottom-left one can use. Going round the source's far side crosses nothing, so
    /// the router takes it.
    /// </summary>
    [Test]
    public void WhereOnlyTheWayRoundIsClear_TheEdgeLeavesByTheFarSide_AndCrossesNothing()
    {
        var wallFrom = Cell(0, 1);
        var wallTo = Cell(1, 1);
        var source = Cell(1, 0);
        var target = Cell(0, 2);
        var cards = new[] { wallFrom, wallTo, source, target };

        var routes = GraphRouting.Route(new[] { (wallFrom, wallTo), (source, target) }, cards);

        Assert.That(GraphRouting.Crossings(routes[0], routes[1]), Is.Zero);
        Assert.That(routes[1][0], Is.EqualTo((source.X + source.W, source.Y + (source.H / 2))), "it leaves by the far side");
        Assert.That(routes[1][^1].X, Is.EqualTo(target.X + target.W), "and arrives at the target's facing side");
        Assert.That(cards.Where(card => GraphGeometry.Crosses(routes[1], card)), Is.Empty);
    }

    /// <summary>
    /// The base graph is freed on every view change and routes again on every mount, and a route
    /// with the detour costs a few hundred milliseconds. The remembered route answers an equal
    /// layout, built afresh from new arrays as a remount builds it, from the last call.
    /// </summary>
    [Test]
    public void AnEqualLayout_IsRoutedOnce_AndAnsweredFromMemoryAfter()
    {
        var first = GraphRouting.Remembered(Edges.ToArray(), Cards.ToArray());
        var again = GraphRouting.Remembered(Edges.ToArray(), Cards.ToList());

        Assert.That(again, Is.SameAs(first), "an equal layout is not routed twice");
        Assert.That(first, Is.EqualTo(Vessel()), "and what it remembers is what Route answers");
    }

    [Test]
    public void ADifferentLayout_IsRoutedAfresh_NeverAnsweredFromAnother()
    {
        var vessel = GraphRouting.Remembered(Edges, Cards);
        var shorter = GraphRouting.Remembered(Edges.Take(Edges.Length - 2).ToArray(), Cards);
        var moved = GraphRouting.Remembered(Edges, Cards.Take(Cards.Length - 1).Append(Cell(2, 6)).ToArray());

        Assert.That(shorter, Is.Not.SameAs(vessel));
        Assert.That(shorter, Has.Count.EqualTo(Edges.Length - 2));
        Assert.That(moved, Is.Not.SameAs(vessel));
        Assert.That(moved, Is.EqualTo(GraphRouting.Route(Edges, Cards.Take(Cards.Length - 1).Append(Cell(2, 6)).ToArray())));
    }

    [Test]
    public void TheRoute_IsTheSameEveryTime()
    {
        Assert.That(Vessel(), Is.EqualTo(Vessel()));
    }

    [Test]
    public void AnIdenticalPair_CollapsesRatherThanDrawingBackwards()
    {
        var cell = Cell(0, 0);

        Assert.That(
            One(cell, cell).Distinct().Count(), Is.EqualTo(1),
            "a self-route is a definition error; the view must not render it as a stray line");
    }

    [Test]
    public void Crossings_CountsAPerpendicularCross_AndAnOverlapDouble()
    {
        var level = new[] { (0, 5), (10, 5) };

        Assert.That(GraphRouting.Crossings(level, new[] { (5, 0), (5, 10) }), Is.EqualTo(1));
        Assert.That(GraphRouting.Crossings(level, new[] { (5, 6), (5, 10) }), Is.Zero);
        Assert.That(GraphRouting.Crossings(level, new[] { (5, 5), (20, 5) }), Is.EqualTo(2));
    }

    private static bool OnBorder((int X, int Y) point, (int X, int Y, int W, int H) card)
    {
        var onVertical = (point.X == card.X || point.X == card.X + card.W) &&
                         point.Y > card.Y && point.Y < card.Y + card.H;
        var onHorizontal = (point.Y == card.Y || point.Y == card.Y + card.H) &&
                           point.X > card.X && point.X < card.X + card.W;
        return onVertical || onHorizontal;
    }
}
