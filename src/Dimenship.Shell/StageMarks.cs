namespace Dimenship.Shell;

/// <summary>
/// The geometry of what the mission stage draws over its actors while a miner works a sortie: which
/// way the miner faces, where its laser meets the rock, and where each spall dot is on its way into
/// the collector. Every answer is a function of the scene's places and the moment's permilles and
/// nothing else, so a paused trip draws the same marks every frame and a jump lands on the marks of
/// the moment it lands on, never on what a frame counter happened to reach.
/// <para>
/// Angles are a screen's, with y down: zero faces right and a quarter turn faces down. It lives here
/// and not beside the timeline in <c>Dimenship.ShellModel</c>, which holds no float on purpose;
/// the timeline says only which place the miner faces, and this is the one place that turns that
/// into an angle.
/// </para>
/// </summary>
public static class StageMarks
{
    /// <summary>How many points on the rock's face the spall streams from.</summary>
    public const int SpallSourceCount = 4;

    /// <summary>How far either side of the stand-off the sources fan, in degrees.</summary>
    private const double SpallFanDegrees = 60d;

    /// <summary>
    /// The stagger between one spall dot and the next along its path, in permille. Prime to a
    /// thousand, so no two of a dozen dots share an offset and the stream never bunches.
    /// </summary>
    private const int SpallStagger = 83;

    /// <summary>The angle a glyph at <paramref name="from"/> faces to look at <paramref name="to"/>.</summary>
    public static double Heading((int X, int Y) from, (int X, int Y) to) =>
        Math.Atan2(to.Y - from.Y, to.X - from.X);

    /// <summary>
    /// The angle a glyph is drawn at to face <paramref name="toward"/>, or part way through a turn
    /// to it from facing <paramref name="turningFrom"/>. Each place is looked at from the place
    /// <paramref name="viewpoint"/> names for it and never from where the glyph is drawn, because a
    /// drawn point is rounded and a half turn measured from it swings both ways by turns. The
    /// mission scene and its tests both call this, so the tests hold the scene's own sum.
    /// </summary>
    public static double FacingAngle(
        IReadOnlyDictionary<string, (int X, int Y)> places, Func<string, string> viewpoint,
        string toward, string? turningFrom, int turnPermille)
    {
        double Look(string place) => Heading(places[viewpoint(place)], places[place]);

        return turningFrom is null ? Look(toward) : Turn(Look(turningFrom), Look(toward), turnPermille);
    }

    /// <summary>The distance between two points, in their units.</summary>
    public static float Distance((int X, int Y) a, (int X, int Y) b) =>
        MathF.Sqrt(((float)(b.X - a.X) * (b.X - a.X)) + ((float)(b.Y - a.Y) * (b.Y - a.Y)));

    /// <summary>
    /// <paramref name="permille"/> of the turn from facing <paramref name="from"/> to facing
    /// <paramref name="to"/>, the shorter way round. A half turn has no shorter way, and goes
    /// counter-clockwise on the screen (a falling angle), so the miner's mid-flight flip always
    /// swings the same way rather than whichever way rounding in the two headings happens to pick.
    /// </summary>
    public static double Turn(double from, double to, int permille)
    {
        var delta = Math.IEEERemainder(to - from, 2d * Math.PI);

        if (Math.Abs(Math.Abs(delta) - Math.PI) < 1e-6)
        {
            delta = -Math.PI;
        }

        return from + (delta * Math.Clamp(permille, 0, 1000) / 1000d);
    }

    /// <summary>
    /// The point <paramref name="distance"/> along the line from <paramref name="from"/> to
    /// <paramref name="to"/>: the miner's nose from its centre, or a rock's face from the stand-off
    /// before it. A line of no length has no direction, and answers its start.
    /// </summary>
    public static (float X, float Y) Toward((int X, int Y) from, (int X, int Y) to, float distance)
    {
        var dx = (float)(to.X - from.X);
        var dy = (float)(to.Y - from.Y);
        var length = MathF.Sqrt((dx * dx) + (dy * dy));

        return length == 0f
            ? (from.X, from.Y)
            : (from.X + (dx * distance / length), from.Y + (dy * distance / length));
    }

    /// <summary>
    /// <see cref="SpallSourceCount"/> points on a circle of <paramref name="radius"/> about
    /// <paramref name="rock"/>, fanned evenly across the face that looks at
    /// <paramref name="stand"/>, which is the face the laser cuts.
    /// </summary>
    public static IReadOnlyList<(float X, float Y)> SpallSources((int X, int Y) rock, (int X, int Y) stand, float radius)
    {
        var facing = Heading(rock, stand);
        var fan = SpallFanDegrees * Math.PI / 180d;
        var sources = new List<(float X, float Y)>(SpallSourceCount);

        for (var i = 0; i < SpallSourceCount; i++)
        {
            var angle = facing - fan + (2d * fan * i / (SpallSourceCount - 1));
            sources.Add((rock.X + (radius * (float)Math.Cos(angle)), rock.Y + (radius * (float)Math.Sin(angle))));
        }

        return sources;
    }

    /// <summary>
    /// Where spall dot <paramref name="index"/> is at <paramref name="progress"/> permille of the
    /// collection: on the straight path from <paramref name="source"/> to <paramref name="nose"/>,
    /// at <c>(index × 83 + progress) mod 1000</c> of the way. A dot that reaches the mouth starts
    /// again at the rock, so the stream runs for the whole collection and repeats exactly for a
    /// given moment.
    /// </summary>
    public static (float X, float Y) SpallDot((float X, float Y) source, (float X, float Y) nose, int index, int progress)
    {
        var along = (((index * SpallStagger) + progress) % 1000 + 1000) % 1000 / 1000f;

        return (source.X + ((nose.X - source.X) * along), source.Y + ((nose.Y - source.Y) * along));
    }

    /// <summary>
    /// Whether the laser is drawn at <paramref name="phasePermille"/>: off one step in three, each
    /// step seven permille of the phase, so it flickers as it cuts. A function of the moment and
    /// not of the frame, so a paused cut stands still, lit or dark.
    /// </summary>
    public static bool BeamOn(int phasePermille) => phasePermille / 7 % 3 != 0;

    /// <summary>
    /// How long the miner's flame is at <paramref name="phasePermille"/>, in permille of its full
    /// reach: three lengths in turn, each held five permille of the phase, so it flickers as it
    /// burns. A function of the moment like <see cref="BeamOn"/>, so a paused burn stands still.
    /// </summary>
    public static int FlamePermille(int phasePermille) => (phasePermille / 5 % 3) switch
    {
        0 => 1000,
        1 => 760,
        _ => 880,
    };
}
