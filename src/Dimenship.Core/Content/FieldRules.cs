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
    /// </summary>
    public long DistanceTo(FieldPoint other)
    {
        var x = X - other.X;
        var y = Y - other.Y;
        return Root(x * x + y * y);
    }

    /// <summary>The floor of the square root, found a bit at a time from the highest.</summary>
    internal static long Root(long square)
    {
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
public sealed record FieldRock(FieldPoint At, long Load);

/// <summary>
/// What a site says about its rock fields (seeded rock field spec, Decision 2). The site authors these rules and not the
/// rocks, so each trip finds another field, and a trip is told from any other by its seed alone.
/// <para>
/// Loads are in milli-units, distances in millimetres. <see cref="Sizes"/> is at least two loads, rising: a rock's load
/// falls between two neighbours of the list, every pair as likely as another, so a list spaced by equal ratios makes
/// small rocks as common as big ones without a logarithm in the kernel. <see cref="LeastTotal"/> is what every field
/// holds at the least, in <see cref="Fewest"/> to <see cref="Most"/> rocks. Rocks lie from <see cref="Near"/> to
/// <see cref="Far"/> out and <see cref="Side"/> to either side, their centres <see cref="Gap"/> apart where that can be
/// had. <see cref="Stand"/> is how far from a rock's centre a bot works; <see cref="UnloadTicks"/>,
/// <see cref="WorkLimit"/> and <see cref="Kind"/> mean what they do on a <see cref="RockField"/>.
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
    long WorkLimit)
{
    /// <summary>A load is drawn in whole kilograms, which is what the screens show.</summary>
    private const long Kilogram = 1000;

    /// <summary>
    /// How many places are tried for a rock before the best of them is taken. A bound, because an area too crowded for
    /// its gap would otherwise be searched for ever.
    /// </summary>
    private const int PlaceTries = 64;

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
            var low = Sizes[pair] / Kilogram;
            var high = Sizes[pair + 1] / Kilogram;
            var load = (low + sequence.Below(high - low + 1)) * Kilogram;

            // Raised where the rocks still allowed after this one, each of the largest size, would fall short of the
            // least total: without it a run of small draws leaves a field that cannot fill the hold.
            load = Math.Max(load, LeastTotal - total - (Most - loads.Count - 1) * Sizes[^1]);

            loads.Add(load);
            total += load;
        }

        return loads;
    }

    /// <summary>
    /// The first place tried that keeps the gap from every rock placed, or, where none of them does, the one furthest
    /// from its nearest neighbour, the earlier of equals.
    /// </summary>
    private FieldPoint DrawPlace(SeededSequence sequence, List<FieldRock> placed)
    {
        var best = default(FieldPoint);
        long widest = -1;
        for (var attempt = 0; attempt < PlaceTries; attempt++)
        {
            var x = Near + sequence.Below(Far - Near + 1);
            var y = -Side + sequence.Below(2 * Side + 1);
            var at = new FieldPoint(x, y);

            var gap = placed.Count == 0 ? long.MaxValue : placed.Min(r => r.At.DistanceTo(at));
            if (gap >= Gap)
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
