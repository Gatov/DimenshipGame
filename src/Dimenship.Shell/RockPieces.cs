namespace Dimenship.Shell;

/// <summary>
/// Where the pieces of a worked rock are while it is mined away (rift mining animation spec,
/// Decision 5): two halves drifting apart once it is cut, then three shards drifting into the
/// miner's mouth and gone as each arrives. The stage and how far through it are the moment's
/// (<c>RockWear</c>, in <c>Dimenship.ShellModel</c>, which holds no float), so this is geometry
/// only: a function of the rock, the miner's stand-off and mouth, and a permille, and a paused
/// trip draws the same pieces every frame.
/// <para>
/// The halves part across the line of the cut, which runs from the stand-off to the rock, because a
/// rock cut along the beam falls open either side of it; parting along the beam would push one half
/// into the miner. Each shard leaves from its own side of the rock and they arrive in turn, so the
/// collection reads as three loads taken in and not one blob dragged across.
/// </para>
/// </summary>
public static class RockPieces
{
    /// <summary>A half's size across, in permille of the rock's.</summary>
    public const int HalfPermille = 600;

    /// <summary>A shard's size across, in permille of the rock's.</summary>
    public const int ShardPermille = 350;

    /// <summary>How many shards a rock breaks into.</summary>
    public const int ShardCount = 3;

    /// <summary>How far apart a half starts from the rock's centre, and how far it drifts, in permille of the rock's size.</summary>
    private const int HalfStart = 220, HalfDrift = 300;

    /// <summary>How far from the rock's centre a shard starts, in permille of the rock's size.</summary>
    private const int ShardStart = 280;

    /// <summary>
    /// How much later each shard sets off than the one before it, in permille of the stage, and how
    /// much of the stage one shard's flight takes: the last arrives as the stage ends.
    /// </summary>
    private const int ShardStagger = 200, ShardFlight = 1000 - ((ShardCount - 1) * ShardStagger);

    /// <summary>
    /// One piece: its centre in scene units, its size across, and its number among the rock's pieces,
    /// which the scene turns it by so two pieces do not turn as one.
    /// </summary>
    public readonly record struct Piece((float X, float Y) At, float Size, int Number);

    /// <summary>
    /// The two halves of a rock of <paramref name="size"/> at <paramref name="rock"/>, cut from
    /// <paramref name="stand"/>, <paramref name="permille"/> of the way through drifting apart.
    /// </summary>
    public static IReadOnlyList<Piece> Halves((int X, int Y) rock, int size, (int X, int Y) stand, int permille)
    {
        var (ax, ay) = Across(rock, stand);
        var reach = size * (HalfStart + (HalfDrift * Math.Clamp(permille, 0, 1000) / 1000f)) / 1000f;
        var half = size * HalfPermille / 1000f;

        return new[]
        {
            new Piece((rock.X + (ax * reach), rock.Y + (ay * reach)), half, 0),
            new Piece((rock.X - (ax * reach), rock.Y - (ay * reach)), half, 1),
        };
    }

    /// <summary>
    /// The shards of a rock of <paramref name="size"/> at <paramref name="rock"/>, on their way into
    /// <paramref name="mouth"/>, <paramref name="permille"/> of the way through the stage. A shard
    /// that has arrived is collected and not in the list, so the last leaves as the stage ends.
    /// </summary>
    public static IReadOnlyList<Piece> Shards((int X, int Y) rock, int size, (float X, float Y) mouth, int permille)
    {
        var facing = Math.Atan2(mouth.Y - rock.Y, mouth.X - rock.X);
        var start = size * ShardStart / 1000f;
        var shard = size * ShardPermille / 1000f;
        var shards = new List<Piece>(ShardCount);

        for (var i = 0; i < ShardCount; i++)
        {
            var flown = Math.Clamp(Math.Clamp(permille, 0, 1000) - (i * ShardStagger), 0, ShardFlight) / (float)ShardFlight;
            if (flown >= 1f)
            {
                continue;
            }

            // Spread round the face the mouth looks at, the middle shard nearest, so none starts
            // behind the rock and crosses it on its way in.
            var angle = facing + ((i - 1) * Math.PI / 3d);
            var from = (X: rock.X + (start * (float)Math.Cos(angle)), Y: rock.Y + (start * (float)Math.Sin(angle)));
            var eased = flown * flown;
            shards.Add(new Piece((from.X + ((mouth.X - from.X) * eased), from.Y + ((mouth.Y - from.Y) * eased)), shard, i));
        }

        return shards;
    }

    /// <summary>
    /// The point of <paramref name="piece"/>'s outline nearest <paramref name="from"/>: where a laser
    /// from there stops, and where spall leaves it.
    /// </summary>
    public static (float X, float Y) Face(Piece piece, (float X, float Y) from)
    {
        var dx = from.X - piece.At.X;
        var dy = from.Y - piece.At.Y;
        var length = MathF.Sqrt((dx * dx) + (dy * dy));

        return length == 0f
            ? piece.At
            : (piece.At.X + (dx * piece.Size / 2f / length), piece.At.Y + (dy * piece.Size / 2f / length));
    }

    /// <summary>The piece whose centre is nearest <paramref name="from"/>, which the laser cuts; null for no pieces.</summary>
    public static Piece? Nearest(IReadOnlyList<Piece> pieces, (float X, float Y) from)
    {
        Piece? nearest = null;
        var best = float.MaxValue;

        foreach (var piece in pieces)
        {
            var d = ((piece.At.X - from.X) * (piece.At.X - from.X)) + ((piece.At.Y - from.Y) * (piece.At.Y - from.Y));
            if (d < best)
            {
                best = d;
                nearest = piece;
            }
        }

        return nearest;
    }

    /// <summary>The unit vector across the cut: a quarter turn from the line from the stand-off to the rock.</summary>
    private static (float X, float Y) Across((int X, int Y) rock, (int X, int Y) stand)
    {
        var dx = (float)(rock.X - stand.X);
        var dy = (float)(rock.Y - stand.Y);
        var length = MathF.Sqrt((dx * dx) + (dy * dy));

        return length == 0f ? (0f, 1f) : (-dy / length, dx / length);
    }
}
