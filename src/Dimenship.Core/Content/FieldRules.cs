using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>
/// A place in a rock field, in millimetres. The craft's first dock is (0, 0) and <see cref="X"/> runs away from the
/// craft, so every place a bot flies to has a positive X.
/// </summary>
public readonly record struct FieldPoint(long X, long Y)
{
    /// <summary>
    /// The straight distance to another place, rounded down. In integers, because a root taken in floating point need
    /// not come out the same on two machines, and a flight one millimetre longer can end a tick later.
    /// <para>
    /// Two places more than some three thousand kilometres apart on each axis have no distance a <see cref="long"/> can
    /// reckon, and asking for one throws. Left to wrap, the sum would answer a distance thousands of kilometres short,
    /// which a range check would take for a target in reach, or a negative square, which <see cref="Root"/> refuses.
    /// </para>
    /// </summary>
    public long DistanceTo(FieldPoint other) => checked(Length(X - other.X, Y - other.Y));

    /// <summary>The length of a line so far along each axis, rounded down. Checked here for whoever measures one.</summary>
    internal static long Length(long x, long y) => checked(Root(x * x + y * y));

    /// <summary>
    /// The floor of the square root, found a bit at a time from the highest. A negative square is refused: it has no
    /// root, it is only ever a sum that wrapped, and the search for its highest bit would never end, which would hang
    /// the launch that works a trip out.
    /// </summary>
    internal static long Root(long square)
    {
        if (square < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(square), square, "A square is never negative.");
        }

        long root = 0;
        var bit = 1L << 62;
        while (bit > square)
        {
            bit >>= 2;
        }

        while (bit != 0)
        {
            if (square >= root + bit)
            {
                square -= root + bit;
                root = (root >> 1) + bit;
            }
            else
            {
                root >>= 1;
            }

            bit >>= 2;
        }

        return root;
    }
}

/// <summary>One rock of a grown field: where it lies, and the load it gives in milli-units.</summary>
public sealed record FieldRock(FieldPoint At, long Load)
{
    /// <summary>What a program asks a rock's load by: the word of the kind in <c>targets.json</c>.</summary>
    internal const string LoadProperty = "load";

    /// <summary>
    /// The properties a rock carries for a picker to ask, beside the engine's own. The loader holds a field's kind to
    /// declaring nothing else, or a program could ask a rock for something it has no value for.
    /// </summary>
    public static readonly IReadOnlyList<string> Carried = new[] { LoadProperty };
}

/// <summary>
/// What a site says about its rock fields (seeded rock field spec, Decision 2). The site authors these rules and not the
/// rocks, so each trip finds another field, and a trip is told from any other by its seed alone.
/// <para>
/// Loads are in milli-units, distances in millimetres. <see cref="Sizes"/> is at least two loads, rising: a rock's load
/// falls between two neighbours of the list, every pair as likely as another, so a list spaced by equal ratios makes
/// small rocks as common as big ones without a logarithm in the kernel. <see cref="LeastTotal"/> is what every field
/// holds at the least, in <see cref="Fewest"/> to <see cref="Most"/> rocks. Rocks lie from <see cref="Near"/> to
/// <see cref="Far"/> out and <see cref="Side"/> to either side, their centres <see cref="Gap"/> apart where that can be
/// had. <see cref="Stand"/> is how far from a rock's centre a bot works, and <see cref="UnloadTicks"/> how long a bot takes
/// to put its load into the craft. <see cref="WorkLimit"/> is when the craft recalls a crew whose programs never bring it
/// home, so a trip always ends. <see cref="Kind"/> is the kind of target the rocks are (target picker spec, Decision 2): a
/// program whose target names another kind finds none of them.
/// </para>
/// <para>
/// <see cref="Swarm"/> is the drones the field holds beside its rocks (drone swarm spec, Decision 1), or null for a field
/// where nobody else flies. It decides how the field is flown: with one every flight is steered, a tick at a time, and
/// without one each is planned from rest to rest (<see cref="Trips.Flight"/>). A field may hold a swarm and no rocks
/// (<see cref="WithoutRocks"/>).
/// </para>
/// </summary>
public sealed record FieldRules(
    TargetKindId Kind,
    IReadOnlyList<long> Sizes,
    long LeastTotal,
    int Fewest,
    int Most,
    long Near,
    long Far,
    long Side,
    long Gap,
    long Stand,
    long UnloadTicks,
    long WorkLimit,
    SwarmRules? Swarm = null)
{
    /// <summary>
    /// The longest any distance of a field may be, in millimetres. A flight's sums multiply a distance by the square of its
    /// time (<see cref="Trips.Flight"/>), and in a field this wide or less they stay inside a <c>long</c> for any thrust, so a
    /// typo in content is refused at the load and never wraps round into a rock beside the craft.
    /// </summary>
    public const long LongestDistance = 500_000;

    /// <summary>The largest load a rock may have, in milli-units: a thousand tonnes, past which a field's total could wrap.</summary>
    public const long LargestLoad = 1_000_000_000;

    /// <summary>
    /// The most rocks a field may have. Every one is measured against every other as it is placed, and by every bot that
    /// chooses, so a number typed with a nought too many would hang the launch and not fail it.
    /// </summary>
    public const int MostRocks = 64;

    /// <summary>
    /// The longest an unloading or a flight's turning may be, in ticks: an hour. A trip is worked out whole at its launch,
    /// a tick at a time, so a length of a day would stop the game for seconds.
    /// </summary>
    public const long LongestTicks = 3_600;

    /// <summary>
    /// The longest work limit, in ticks. A moment of a trip is drawn from a permille and its thousandths, which give back
    /// the very milli-tick only for a work of 1,000 ticks or fewer (<c>MissionProgress.MilliTick</c>); past that a header
    /// could count a load a tick off the bot drawn putting it down. A cut under way ends at the limit; 900 leaves a
    /// hundred ticks for what runs past it, a flight already begun, the flight home and the unloading, more than the
    /// shipped thrust needs. It also bounds the launch's working out, in which
    /// a bot that finds nothing to do asks its program again on every tick.
    /// </summary>
    public const long LongestWork = 900;

    /// <summary>
    /// The least a bot may stand from a rock's centre, in millimetres. Nearer, the eight places round a rock run together
    /// (<see cref="PlacesAtARock"/>), and a full crew at one rock has a bot with no place of its own.
    /// </summary>
    public const long LeastStand = 1_000;

    /// <summary>
    /// The places round a rock a bot may cut from (Decision 5), and so the most bots of a crew: with more, there is a
    /// rock at which one of them has nowhere to stand.
    /// </summary>
    public const int PlacesAtARock = 8;

    /// <summary>
    /// How far apart two bots are kept, which is a bot's width: at a rock, and from dock to dock. A swarm's drones are grown no nearer to
    /// each other than this, and a bot stands as far from the scrap it loads.
    /// </summary>
    internal const long BotWidth = 16_000;

    /// <summary>
    /// The least acceleration a flier may have (<see cref="Trips.Steering"/>). At an acceleration of 1 a tick's turn can round to nothing on both axes,
    /// and the flier never moves; this keeps well clear of that.
    /// </summary>
    public const long LeastAcceleration = 100;

    /// <summary>
    /// How many places are tried for a rock or a drone before the best of them is taken. A bound, because an area too crowded for
    /// its gap would otherwise be searched for ever.
    /// </summary>
    private const int PlaceTries = 64;

    /// <summary>
    /// The rules of a field that holds a swarm and nothing to cut. Its rock numbers are all nothing, and it is made here and
    /// not spelled out by its caller, so that no field is left with a few of them.
    /// </summary>
    public static FieldRules WithoutRocks(long unloadTicks, long workLimit, SwarmRules swarm)
    {
        ArgumentNullException.ThrowIfNull(swarm);
        return new FieldRules(default, Array.Empty<long>(), 0, 0, 0, 0, 0, 0, 0, 0, unloadTicks, workLimit, swarm);
    }

    /// <summary>Whether the field grows any rocks. One that does always grows at least one.</summary>
    public bool HasRocks => Most > 0;

    /// <summary>
    /// The field of a seed, its rocks nearest the dock first. The order of the draws (every load, then a place for each
    /// load in turn) is part of the save format: a trip saves its seed and not its rocks, so a change here moves every
    /// saved trip.
    /// </summary>
    public IReadOnlyList<FieldRock> Grow(ulong seed)
    {
        var sequence = new SeededSequence(seed);
        var loads = DrawLoads(sequence);
        var rocks = new List<FieldRock>(loads.Count);
        foreach (var load in loads)
        {
            rocks.Add(new FieldRock(DrawPlace(sequence, rocks), load));
        }

        // OrderBy is stable, so rocks at one distance stay in the order drawn.
        var dock = new FieldPoint(0, 0);
        return rocks.OrderBy(r => r.At.DistanceTo(dock)).ToArray();
    }

    private List<long> DrawLoads(SeededSequence sequence)
    {
        var loads = new List<long>();
        long total = 0;
        while (total < LeastTotal || loads.Count < Fewest)
        {
            var pair = (int)sequence.Below(Sizes.Count - 1);

            // A load is drawn in whole kilograms, which is what the screens show.
            var low = Sizes[pair] / Units.MilliPerUnit;
            var high = Sizes[pair + 1] / Units.MilliPerUnit;
            var load = (low + sequence.Below(high - low + 1)) * Units.MilliPerUnit;

            // Raised where the rocks still allowed after this one, each of the largest size, would fall short of the
            // least total: without it a run of small draws leaves a field that cannot fill the hold.
            load = Math.Max(load, LeastTotal - total - (Most - loads.Count - 1) * Sizes[^1]);

            loads.Add(load);
            total += load;
        }

        return loads;
    }

    private FieldPoint DrawPlace(SeededSequence sequence, List<FieldRock> placed) => Apart(
        () =>
        {
            var x = Near + sequence.Below(Far - Near + 1);
            var y = -Side + sequence.Below(2 * Side + 1);
            return new FieldPoint(x, y);
        },
        placed.Select(r => r.At).ToList(),
        Gap);

    /// <summary>
    /// The first place drawn that keeps the gap from every one placed, or, where none of them does, the one furthest
    /// from its nearest neighbour, the earlier of equals. One rule for the rocks and the drones of a field. How many
    /// numbers it takes from the sequence is how many places it tries, so it is part of the save format too.
    /// </summary>
    internal static FieldPoint Apart(Func<FieldPoint> draw, IReadOnlyList<FieldPoint> placed, long apart)
    {
        var best = default(FieldPoint);
        long widest = -1;
        for (var attempt = 0; attempt < PlaceTries; attempt++)
        {
            var at = draw();
            var gap = placed.Count == 0 ? long.MaxValue : placed.Min(p => p.DistanceTo(at));
            if (gap >= apart)
            {
                return at;
            }

            if (gap > widest)
            {
                widest = gap;
                best = at;
            }
        }

        return best;
    }
}
