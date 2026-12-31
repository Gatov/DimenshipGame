using Dimenship.Core.Trips;
using Dimenship.Shell;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// The frame a trip to a field is seen in (trip camera spec, Decisions 2 to 5): the craft's station until it arrives, then everything that is there,
/// and after that wider whenever somebody nears an edge.
/// <para>
/// <b>A frame is worked out from the ticks up to its own and from no later one.</b> A run is whole from the moment its craft arrives, so a camera could
/// look up where a fight will go and be there first, and a player would read the end of the trip off the picture. It also makes the frame a function of
/// the run, the view's shape and the tick, so that a replay, a scrub back and a panel opened late show what a feed that was watched did.
/// </para>
/// <para>
/// What it has worked out is kept, or every frame would walk the trip again: where everybody was once for all shapes, and the windows for the shape last
/// asked for alone, since a console being dragged asks for a new one each frame and never for an old one.
/// </para>
/// </summary>
public sealed class TripCamera
{
    /// <summary>
    /// How far the ship of a fight reaches from its place, in scene units: <c>ship_wreck.svg</c>'s hull and <c>lost_freighter.svg</c>'s, whichever goes
    /// farther. The ring its drones guard is not held: it would take a window half as high again, of nothing.
    /// </summary>
    private static readonly FrameBox ShipReach = new(-50, -40, 60, 30);

    /// <summary>How far a bot and a drone reach from their centres: half the square of each one's glyph.</summary>
    private static readonly int BotReach = MissionGlyphs.MinerSide / 2, DroneReach = MissionGlyphs.Side("drone") / 2;

    private readonly (int Width, int Height) _canvas;
    private readonly FrameBox _station, _arrival;
    private readonly long _workTicks;
    private readonly Func<long, IReadOnlyList<(int X, int Y)>> _fliersAt;

    /// <summary>By tick of the work, from its first: who was out, and the window of <see cref="_shape"/>.</summary>
    private readonly List<IReadOnlyList<(int X, int Y)>> _fliers = new();

    private readonly List<(int X, int Y, int Width, int Height)> _windows = new();

    private FrameShape _shape;

    /// <summary>
    /// A camera over a drawing of <paramref name="canvas"/>, whose craft fills <paramref name="station"/> and whose field, as the craft arrives, fills
    /// <paramref name="arrival"/>. <paramref name="fliers"/> gives the centre of each bot that is out and each drone that flies at the start of a tick of
    /// the work, and is asked for no tick past the one a frame is asked for, nor past the work.
    /// </summary>
    public TripCamera(
        (int Width, int Height) canvas, FrameBox station, FrameBox arrival, long workTicks, Func<long, IReadOnlyList<(int X, int Y)>> fliers)
    {
        ArgumentNullException.ThrowIfNull(fliers);
        (_canvas, _station, _arrival, _workTicks, _fliersAt) =
            (canvas, station.Grown(TripFrame.Margin), arrival.Grown(TripFrame.Margin), workTicks, fliers);
    }

    /// <summary>
    /// The camera of <paramref name="timeline"/>, whose places are <paramref name="places"/>. One with no <paramref name="run"/>, whose field nobody has seen,
    /// has the station to show and nothing else.
    /// </summary>
    public static TripCamera Of(
        MissionTimeline timeline, FieldRun? run, IReadOnlyDictionary<string, (int X, int Y)> places, (int Width, int Height) canvas)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        ArgumentNullException.ThrowIfNull(places);
        var station = FrameBox.About(places[SceneArtSerializer.Landing], MissionGlyphs.CraftSide / 2);

        if (run is null)
        {
            return new TripCamera(canvas, station, station, 0, _ => Array.Empty<(int X, int Y)>());
        }

        var arrival = station;
        Func<long, IReadOnlyList<(int X, int Y)>> fliers;

        if (timeline.Fight is { } fight)
        {
            var (x, y) = Units(fight.Ship);
            arrival = arrival.With(new FrameBox(x + ShipReach.Left, y + ShipReach.Top, x + ShipReach.Right, y + ShipReach.Bottom));
            arrival = Out(fight.At(0).Drones).Aggregate(arrival, (box, at) => box.With(FrameBox.About(at, DroneReach)));
            arrival = Out(fight.At(0).Bots).Aggregate(arrival, (box, at) => box.With(FrameBox.About(at, BotReach)));
            fliers = tick => Out(fight.At(tick * 1000).Bots.Concat(fight.At(tick * 1000).Drones));
        }
        else
        {
            for (var rock = 1; rock <= run.Rocks.Count; rock++)
            {
                arrival = arrival.With(FrameBox.About(places[SiteTimelines.RockPlace(rock)], RockLook.Reach(run.Rocks[rock - 1].Load)));
            }

            fliers = tick => Miners(run, tick);
            arrival = Miners(run, 0).Aggregate(arrival, (box, at) => box.With(FrameBox.About(at, BotReach)));
        }

        return new TripCamera(canvas, station, arrival, run.WorkTicks, fliers);
    }

    /// <summary>
    /// The frame at the start of <paramref name="tick"/> of the work, for a view of <paramref name="shape"/>: the station's with null, which is a craft that has
    /// not arrived, and the last of the work for any tick past it, since the way home shows nothing new.
    /// </summary>
    public (int X, int Y, int Width, int Height) At(long? tick, FrameShape shape)
    {
        if (tick is not { } asked)
        {
            return TripFrame.Holding(_station, shape, _canvas);
        }

        if (shape != _shape)
        {
            _windows.Clear();
            _shape = shape;
        }

        var last = (int)Math.Clamp(asked, 0, Math.Max(0, _workTicks - 1));
        var arrival = TripFrame.Holding(_arrival, shape, _canvas);
        for (var i = _windows.Count; i <= last; i++)
        {
            var before = i == 0 ? arrival : _windows[i - 1];
            _windows.Add(TripFrame.Widened(before, FliersAt(i), shape, _canvas, TripFrame.MostTimes * arrival.Height));
        }

        return _windows[last];
    }

    private IReadOnlyList<(int X, int Y)> FliersAt(int tick)
    {
        for (var i = _fliers.Count; i <= tick; i++)
        {
            _fliers.Add(i < _workTicks ? _fliersAt(i) : Array.Empty<(int X, int Y)>());
        }

        return _fliers[tick];
    }

    /// <summary>The miners that are not docked, whom the stage draws aboard.</summary>
    private static List<(int X, int Y)> Miners(FieldRun run, long tick)
    {
        var there = new List<(int X, int Y)>();
        for (var bot = 0; bot < run.Bots.Count; bot++)
        {
            if (run.LegAt(bot, tick * 1000).Kind != LegKind.Docked)
            {
                there.Add(SiteTimelines.OnTheScene(run.Place(bot, tick * 1000)));
            }
        }

        return there;
    }

    /// <summary>The fliers of a fight that are out and still fly. One that lies where it fell asks for nothing: it is in no danger and does nothing.</summary>
    private static List<(int X, int Y)> Out(IEnumerable<FlierPose> crew) =>
        crew.Where(flier => flier.Doing is not FlierDoing.Aboard and not FlierDoing.Down).Select(flier => Units(flier.At)).ToList();

    /// <summary>A stage point in whole scene units, rounded down on both sides of 0.</summary>
    private static (int X, int Y) Units(StagePoint at)
    {
        static int Floor(long thousandths) => (int)Math.DivRem(thousandths, 1000, out var left) - (left < 0 ? 1 : 0);
        return (Floor(at.X), Floor(at.Y));
    }
}
