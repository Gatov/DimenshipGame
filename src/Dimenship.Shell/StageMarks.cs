namespace Dimenship.Shell;

/// <summary>
/// The geometry of what the mission stage draws over its actors while a miner works a rock: which
/// way the miner faces, where its laser meets the rock, the curves of its collector's field, and where a reading
/// stands clear of them. Every answer is a function of the scene's places and the moment and
/// nothing else, so a paused trip draws the same marks every frame and a jump lands on the marks of
/// the moment it lands on, never on what a frame counter happened to reach. Only the laser's and the field's shimmer
/// (<see cref="BeamShimmer"/>) is handed frame time, which the caller holds still under reduce motion. The dust between
/// the two is <see cref="CuttingDust"/>.
/// <para>
/// Angles are a screen's, with y down: zero faces right and a quarter turn faces down. It lives here
/// and not beside the timeline in <c>Dimenship.ShellModel</c>, which holds no float on purpose;
/// the timeline says only which place the miner faces, and this is the one place that turns that
/// into an angle.
/// </para>
/// </summary>
public static class StageMarks
{
    /// <summary>How many of the collector's field lines are drawn.</summary>
    public const int FieldCurveCount = 4;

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
    /// How strong the laser and the field are <paramref name="ticksIntoCut"/> a cut, 0 to 1: they come up over its first
    /// tick or so, and a cut that opened at full strength would snap on in the frame the miner stopped turning.
    /// </summary>
    public static float Ram(float ticksIntoCut)
    {
        var t = Math.Clamp(ticksIntoCut / 1.2f, 0f, 1f);
        return t * t * (3f - (2f * t));
    }

    /// <summary>
    /// Where the laser meets a rock of <paramref name="radius"/>: a point that wanders the face toward
    /// <paramref name="mouth"/>, a little inside the outline, which is a polygon and dips there. A point at rest would drill
    /// a hole, where the whole rock is seen to shrink. By the trip's ticks, so a pause holds it, and by
    /// <paramref name="lane"/>, so that two miners at one rock do not cut in step.
    /// </summary>
    public static (float X, float Y) HotSpot((float X, float Y) rock, float radius, (float X, float Y) mouth, float ticksIntoCut, int lane)
    {
        var (sin, cos) = MathF.SinCos(Face(rock, mouth) + (0.35f * MathF.Sin((ticksIntoCut * 1.7f) + lane)));
        return (rock.X + (cos * radius * 0.86f), rock.Y + (sin * radius * 0.86f));
    }

    /// <summary>
    /// Line <paramref name="index"/> of the static field that draws the dust in, as a quadratic curve from the collector's
    /// mouth to the rock's face: the end points and the point it bends toward.
    /// </summary>
    public static ((float X, float Y) From, (float X, float Y) Bend, (float X, float Y) To) FieldCurve(
        int index, (float X, float Y) rock, float radius, (float X, float Y) mouth)
    {
        var face = Face(rock, mouth);
        var side = (index - ((FieldCurveCount - 1) / 2f)) * 7f;
        var (sin, cos) = MathF.SinCos(face);
        var from = (X: mouth.X + (sin * side * 0.8f), Y: mouth.Y - (cos * side * 0.8f));
        var (toSin, toCos) = MathF.SinCos(face + (side * 0.09f));
        var to = (X: rock.X + (toCos * radius), Y: rock.Y + (toSin * radius));
        return (from, (((from.X + to.X) / 2f) - (sin * side * 0.9f), ((from.Y + to.Y) / 2f) + (cos * side * 0.9f)), to);
    }

    /// <summary>The laser's strength after <paramref name="frameMs"/> of frame time, 0.5 to 1.</summary>
    public static float BeamShimmer(long frameMs) => 0.75f + (0.25f * MathF.Sin(frameMs % 100_000 / 35f));

    /// <summary>The strength of field line <paramref name="index"/> after <paramref name="frameMs"/> of frame time: faint, and no two in step.</summary>
    public static float FieldShimmer(int index, long frameMs) => 0.22f + (0.16f * MathF.Sin((frameMs % 100_000 / 90f) + (index * 2)));

    /// <summary>
    /// Which of <paramref name="places"/>, best first, a reading is drawn at: the first that lies between
    /// <paramref name="top"/> and <paramref name="bottom"/>, which are the edges of the feed's strips, and touches nothing
    /// in <paramref name="taken"/>. With none clear it is the first in sight, because a number over a miner still reads; with
    /// none in sight it is -1, because one under a strip does not.
    /// </summary>
    public static int FirstClear(ReadOnlySpan<StageBox> places, ReadOnlySpan<StageBox> taken, float top, float bottom)
    {
        var inSight = -1;
        for (var i = 0; i < places.Length; i++)
        {
            if (places[i].Y < top || places[i].Y + places[i].Height > bottom)
            {
                continue;
            }

            var clear = true;
            foreach (var box in taken)
            {
                clear &= !places[i].Touches(box);
            }

            if (clear)
            {
                return i;
            }

            inSight = inSight < 0 ? i : inSight;
        }

        return inSight;
    }

    /// <summary>The way a rock's face looks at the miner cutting it, whose mouth is on the line between their centres.</summary>
    private static float Face((float X, float Y) rock, (float X, float Y) mouth) => MathF.Atan2(mouth.Y - rock.Y, mouth.X - rock.X);

    /// <summary>
    /// How long the miner's flame is at <paramref name="phasePermille"/>, in permille of its full
    /// reach: three lengths in turn, each held five permille of the phase, so it flickers as it
    /// burns. A function of the moment, so a paused burn stands still.
    /// </summary>
    public static int FlamePermille(int phasePermille) => (phasePermille / 5 % 3) switch
    {
        0 => 1000,
        1 => 760,
        _ => 880,
    };
}

/// <summary>A box on the stage, by its top left corner: a reading, or something a reading has to stand clear of.</summary>
public readonly record struct StageBox(float X, float Y, float Width, float Height)
{
    public bool Touches(StageBox other) =>
        X < other.X + other.Width && other.X < X + Width && Y < other.Y + other.Height && other.Y < Y + Height;
}
