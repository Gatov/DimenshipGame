using Dimenship.Core.Content;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>A rock field grown from a seed (seeded rock field spec, Decision 2), on the Rift's numbers.</summary>
public class FieldRulesTests
{
    private static readonly FieldRules Rift = FieldVessel.Field;

    private static readonly FieldPoint Dock = new(0, 0);

    [Test]
    public void ADistance_IsTheFloorOfTheRoot()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new FieldPoint(1, 1).DistanceTo(Dock), Is.EqualTo(1));
            Assert.That(new FieldPoint(3, -4).DistanceTo(Dock), Is.EqualTo(5));
            Assert.That(new FieldPoint(-2, 7).DistanceTo(new FieldPoint(-2, 7)), Is.Zero);
            Assert.That(new FieldPoint(300_000, 55_000).DistanceTo(Dock), Is.EqualTo(305_000));
            Assert.That(new FieldPoint(300_000, 54_999).DistanceTo(Dock), Is.EqualTo(304_999));
        });
    }

    /// <summary>
    /// Three thousand kilometres on each axis is the furthest two places can be and still have a distance: the square of
    /// anything much longer is more than a <see cref="long"/> holds. Unchecked, the sum wraps, and the places a hair
    /// further apart come out some four thousand kilometres nearer than they are.
    /// </summary>
    [Test]
    public void ADistance_TooLongToReckon_IsRefused_AndNeverComesOutShort()
    {
        const long furthest = 2_147_483_647;
        const long tooFar = 2_200_000_000;
        Assert.Multiple(() =>
        {
            Assert.That(new FieldPoint(furthest, furthest).DistanceTo(Dock), Is.EqualTo(3_037_000_498));
            Assert.Throws<OverflowException>(() => new FieldPoint(tooFar, tooFar).DistanceTo(Dock));
            Assert.Throws<OverflowException>(() => new FieldPoint(long.MaxValue, 0).DistanceTo(new FieldPoint(-1, 0)));
        });
    }

    [Test]
    public void TheRootOfANegativeSquare_IsRefused_AndNeverSearchedFor()
    {
        Assert.Multiple(() =>
        {
            Assert.That(FieldPoint.Root(0), Is.Zero);
            Assert.That(FieldPoint.Root(long.MaxValue), Is.EqualTo(3_037_000_499));
            Assert.Throws<ArgumentOutOfRangeException>(() => FieldPoint.Root(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => FieldPoint.Root(long.MinValue));
        });
    }

    [Test]
    public void SeedSeven_GrowsThisField()
    {
        Assert.That(Rift.Grow(7), Is.EqualTo(new[]
        {
            Rock(44896, -8429, 1835),
            Rock(58275, 38437, 3261),
            Rock(106622, 50138, 1019),
            Rock(121075, -5070, 2993),
            Rock(178275, 7429, 3912),
            Rock(176059, -49637, 580),
            Rock(208391, -27492, 1823),
            Rock(218246, 30661, 1371),
        }));
    }

    [Test]
    public void EveryField_HoldsWhatTheSiteSays()
    {
        for (ulong seed = 1; seed <= 2000; seed++)
        {
            var field = Rift.Grow(seed);
            var at = $"seed {seed}";

            Assert.That(field.Sum(r => r.Load), Is.GreaterThanOrEqualTo(16_000_000), at);
            Assert.That(field.Count, Is.InRange(6, 16), at);
            Assert.That(field.All(r => r.Load is >= 530_000 and <= 4_800_000 && r.Load % 1000 == 0), Is.True, at);
            Assert.That(field.All(r => r.At.X is >= 40_000 and <= 300_000 && r.At.Y is >= -55_000 and <= 55_000), Is.True, at);
            Assert.That(field.Select(r => r.At.DistanceTo(Dock)), Is.Ordered, at);
            Assert.That(NarrowestGap(field), Is.GreaterThanOrEqualTo(34_000), at);
        }
    }

    /// <summary>
    /// With the Rift's numbers as authored the raise never fires in the fields above, so six rocks at most is what makes
    /// it: without it, or with the rocks still allowed miscounted, a field falls short of the hold or holds another load.
    /// </summary>
    [Test]
    public void AFieldShortOfRocks_IsRaisedToWhatTheHoldNeeds()
    {
        var few = Rift with { Most = 6 };
        var seven = few.Grow(7);

        Assert.That(seven, Is.EqualTo(new[]
        {
            Rock(40830, -22315, 1835),
            Rock(106622, 50138, 3912),
            Rock(178275, 7429, 1371),
            Rock(208391, -27492, 4800),
            Rock(218246, 30661, 3063),
            Rock(262846, -28368, 1019),
        }));
        Assert.That(seven.Sum(r => r.Load), Is.EqualTo(16_000_000));

        for (ulong seed = 1; seed <= 500; seed++)
        {
            var field = few.Grow(seed);
            var at = $"seed {seed}";

            Assert.That(field, Has.Count.EqualTo(6), at);
            Assert.That(field.Sum(r => r.Load), Is.GreaterThanOrEqualTo(16_000_000), at);
            Assert.That(field.Max(r => r.Load), Is.LessThanOrEqualTo(4_800_000), at);
        }
    }

    /// <summary>
    /// Sixteen rocks cannot be 34 m apart in 10 by 10 m. The bound is what sets the widest of the tries apart from any
    /// one of them: taking the last try, or the first, leaves rocks all but on top of each other in some of these fields.
    /// </summary>
    [Test]
    public void AFieldTooCrowdedForItsGap_StillEnds_AtTheWidestGapTried()
    {
        var crowded = Rift with { Fewest = 16, Near = 40_000, Far = 50_000, Side = 5_000 };

        for (ulong seed = 1; seed <= 100; seed++)
        {
            var field = crowded.Grow(seed);

            Assert.That(field, Has.Count.EqualTo(16), $"seed {seed}");
            Assert.That(NarrowestGap(field), Is.GreaterThanOrEqualTo(1_500), $"seed {seed}");
        }
    }

    private static FieldRock Rock(long x, long y, long kilograms) => new(new FieldPoint(x, y), kilograms * 1000);

    private static long NarrowestGap(IReadOnlyList<FieldRock> field) =>
        field.SelectMany((a, i) => field.Skip(i + 1).Select(b => a.At.DistanceTo(b.At))).Min();
}
