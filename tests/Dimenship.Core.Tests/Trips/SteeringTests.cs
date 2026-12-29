using Dimenship.Core.Content;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Trips;

/// <summary>
/// How a flier steers, a tick at a time. The exact places and velocities are pinned because a fight is worked out from
/// them and never saved: a sum that comes out one millimetre elsewhere is another fight, and the replay of an old trip
/// would show it.
/// </summary>
public class SteeringTests
{
    private const long Thrust = 10_000;
    private const long Top = 30_000;
    private static readonly FieldPoint Target = new(250_000, 0);
    private static readonly FieldVelocity Still = default;

    /// <summary>A distance whose square the sums are shown to take, in millimetres.</summary>
    private const long FurthestReckoned = 3_000_000_000;

    [Test]
    public void AFlierAtRest_ReachesAPlaceAheadOfIt_AndComesToRestThere()
    {
        var flown = Fly(Flier.AtRest(new(0, 0)), 10, f => Steering.Reach(f, new(200_000, 0), Thrust, Top));

        Assert.That(flown.Select(f => f.At.X),
            Is.EqualTo(new long[] { 10_000, 30_000, 60_000, 90_000, 120_000, 150_000, 177_015, 194_030, 201_045, 200_000 }));
        Assert.That(flown.Select(f => f.Velocity.X),
            Is.EqualTo(new long[] { 10_000, 20_000, 30_000, 30_000, 30_000, 30_000, 27_015, 17_015, 7_015, 0 }));
        Assert.That(flown[^1].IsAtRestAt(new(200_000, 0)), Is.True);
    }

    [Test]
    public void AFlierAtRestAtItsPlace_StaysThere()
    {
        var there = Flier.AtRest(new(200_000, 0));
        Assert.That(Steering.Reach(there, new(200_000, 0), Thrust, Top), Is.EqualTo(there));
    }

    [Test]
    public void AFlierGoingAnotherWay_BendsTowardItsPlace_AndComesToRestThere()
    {
        var start = new Flier(new(0, 0), new(0, 30_000));
        var flown = Fly(start, 9, f => Steering.Reach(f, new(150_000, 40_000), Thrust, Top));

        Assert.That(flown[0], Is.EqualTo(new Flier(new(7_929, 23_908), new(7_929, 23_908))));
        Assert.That(flown[^1].IsAtRestAt(new(150_000, 40_000)), Is.True);
    }

    [Test]
    public void AFlierPassingItsPlaceAtSpeed_GoesBy_AndComesBackToRest()
    {
        var start = new Flier(new(0, 0), new(-30_000, 0));
        var flown = Fly(start, 7, f => Steering.Reach(f, new(5_000, 0), Thrust, Top));

        Assert.That(flown[0].Velocity, Is.EqualTo(new FieldVelocity(-20_000, 0)), "it cannot stop in a tick");
        Assert.That(flown.Take(6).Any(f => f.IsAtRestAt(new(5_000, 0))), Is.False);
        Assert.That(flown[^1].IsAtRestAt(new(5_000, 0)), Is.True);
    }

    [Test]
    public void AFlierReachingAPlace_NeverTurnsItsVelocityByMoreThanItsAcceleration_NorFliesFasterThanItsTopSpeed()
    {
        var before = new Flier(new(0, 0), new(0, 30_000));
        foreach (var after in Fly(before, 12, f => Steering.Reach(f, new(150_000, 40_000), Thrust, Top)))
        {
            var change = new FieldVelocity(after.Velocity.X - before.Velocity.X, after.Velocity.Y - before.Velocity.Y);
            Assert.That(change.Speed, Is.LessThanOrEqualTo(Thrust));
            Assert.That(after.Velocity.Speed, Is.LessThanOrEqualTo(Top));
            before = after;
        }
    }

    [Test]
    public void ACirclingFlier_KeepsItsThrustersAtFull_OnEveryTick([Values(1, 3, 8)] long sprint)
    {
        var top = Steering.TopSpeed(Thrust, sprint);
        var before = Flier.AtRest(new(0, 0));
        foreach (var after in Fly(before, 300, f => Steering.Circle(f, Target, Still, 100_000, Thrust, top)))
        {
            Assert.That(after.Velocity.Speed, Is.LessThanOrEqualTo(top));

            // What the drag leaves is the velocity less its share; the rest of the change is the thrust.
            var thrust = new FieldVelocity(
                after.Velocity.X - before.Velocity.X + before.Velocity.X * Thrust / top,
                after.Velocity.Y - before.Velocity.Y + before.Velocity.Y * Thrust / top);
            Assert.That(thrust.Speed, Is.InRange(Thrust - 3, Thrust), $"{before} {after}");
            before = after;
        }
    }

    [Test]
    public void ThrustHeldStraight_EndsAtTheTopSpeed_AndNeverOverIt()
    {
        var flown = Fly(Flier.AtRest(new(0, 0)), 60, f => Steering.Circle(f, new(3_000_000, 0), Still, 1_000, Thrust, Top));
        Assert.That(flown.Take(3).Select(f => f.Velocity.X), Is.EqualTo(new long[] { 10_000, 16_667, 21_112 }));
        Assert.That(flown.Select(f => f.Velocity.Speed), Is.All.LessThanOrEqualTo(Top));
        Assert.That(flown[^1].Velocity.X, Is.InRange(Top - 5, Top));
    }

    [Test]
    public void ASmallerCircle_IsASlowerOne()
    {
        long SpeedAt(long range) =>
            Fly(Flier.AtRest(new(0, 0)), 300, f => Steering.Circle(f, Target, Still, range, Thrust, Top))[^1].Velocity.Speed;

        Assert.That(SpeedAt(300_000), Is.InRange(29_170, 29_190));
        Assert.That(SpeedAt(100_000), Is.InRange(25_445, 25_465));
        Assert.That(SpeedAt(60_000), Is.InRange(22_210, 22_230));
        Assert.That(SpeedAt(20_000), Is.InRange(14_615, 14_635));
    }

    [Test]
    public void FromRest_EveryFlierArrives_AndIsNeverFurtherFromItsPlaceThanItStarted()
    {
        var draws = new SeededSequence(5);
        foreach (var thrust in new long[] { 100, 1_000, 3_333, 10_000, 44_000, 500_000 })
        {
            for (var i = 0; i < 150; i++)
            {
                var top = Steering.TopSpeed(thrust, new long[] { 1, 2, 3, 5, 8 }[draws.Below(5)]);
                var span = Math.Min(500_000, Math.Max(50, top * 60));
                FieldPoint Draw() => new(draws.Below(2 * span + 1) - span, draws.Below(2 * span + 1) - span);
                var (from, place) = (Draw(), Draw());
                var start = from.DistanceTo(place);
                var limit = 3 * (start / top) + 6 * (top / thrust) + 60;

                var flier = Flier.AtRest(from);
                for (var tick = 0; tick < limit && !flier.IsAtRestAt(place); tick++)
                {
                    flier = Steering.Reach(flier, place, thrust, top);
                    Assert.That(flier.At.DistanceTo(place), Is.LessThanOrEqualTo(start), $"{thrust} {top} {from} {place}");
                }

                Assert.That(flier.IsAtRestAt(place), Is.True, $"{thrust} {top} {from} {place}");
            }
        }
    }

    [TestCase(99, 99)]          // an acceleration under the least
    [TestCase(10_000, 9_999)]   // a top speed under the acceleration
    [TestCase(10_000, 1_000_001)] // a top speed over the fastest
    [TestCase(500_001, 600_000)]  // an acceleration over the loader's cap, FieldRules.LongestDistance
    public void NumbersNoFlierCanHave_AreRefused(long acceleration, long topSpeed)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Steering.Reach(Flier.AtRest(new(0, 0)), new(1_000, 0), acceleration, topSpeed));
    }

    [Test]
    public void AFlierHandedInFasterThanItsTopSpeed_IsRefused()
    {
        var tooFast = new Flier(new(0, 0), new(30_001, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Steering.Reach(tooFast, new(1_000, 0), Thrust, Top));
    }

    [Test]
    public void ATopSpeed_IsTheAccelerationTimesTheSprint_AndNeverOverTheFastest()
    {
        Assert.That(Steering.TopSpeed(10_000, 3), Is.EqualTo(30_000));
        Assert.That(Steering.TopSpeed(500_000, 8), Is.EqualTo(Steering.FastestSpeed));
        Assert.Throws<ArgumentOutOfRangeException>(() => Steering.TopSpeed(10_000, 0));
    }

    [Test]
    public void AFlierFarFromItsTarget_MakesForTheEdgeOfItsCircle_AndNotItsMiddle()
    {
        var flown = Fly(Flier.AtRest(new(0, 0)), 8, Round);

        Assert.That(flown[0], Is.EqualTo(new Flier(new(10_000, 0), new(10_000, 0))));
        Assert.That(flown[4], Is.EqualTo(new Flier(new(96_681, 4_792), new(24_827, 4_792))));
        Assert.That(flown[7], Is.EqualTo(new Flier(new(162_319, 48_086), new(20_443, 17_956))));
    }

    [Test]
    public void AFlier_SettlesOnItsRange_AndGoesAllTheWayRoundItsTarget()
    {
        var settled = Fly(Flier.AtRest(new(0, 0)), 200, Round).Skip(30).ToArray();

        Assert.That(settled.Select(f => f.At.DistanceTo(Target)), Is.All.InRange(99_990, 100_010));
        Assert.That(QuartersVisited(settled), Is.EqualTo(4));
    }

    [Test]
    public void AFlierInsideItsRange_BacksOutToIt()
    {
        var flown = Fly(Flier.AtRest(new(240_000, 0)), 40, Round);
        Assert.That(flown[^1].At.DistanceTo(Target), Is.InRange(99_990, 100_010));
    }

    [Test]
    public void AFlier_GoesRoundTheSideItIsAlreadyGoing_AndAnticlockwiseFromRest()
    {
        var clockwise = Steering.Circle(new Flier(new(0, 0), new(0, -5_000)), Target, Still, 100_000, Thrust, Top);
        Assert.That(clockwise.At, Is.EqualTo(new FieldPoint(9_999, -3_201)));

        Assert.That(Fly(Flier.AtRest(new(0, 0)), 8, Round)[6].At.Y, Is.GreaterThan(0));
    }

    [Test]
    public void AFlierOnItsTarget_MovesOff_AlongX()
    {
        var on = Steering.Circle(Flier.AtRest(new(5, 5)), new(5, 5), Still, 100_000, Thrust, Top);
        Assert.That(on, Is.EqualTo(new Flier(new(10_005, 5), new(10_000, 0))));
    }

    [Test]
    public void AFlier_HoldsItsRange_HoweverFastItIs(
        [Values(1, 3, 5, 8, 20)] long sprint, [Values(10_000, 20_000, 60_000, 100_000, 200_000, 300_000)] long range)
    {
        var top = Steering.TopSpeed(Thrust, sprint);
        var settled = Fly(Flier.AtRest(new(0, 0)), 400, f => Steering.Circle(f, Target, Still, range, Thrust, top)).Skip(200);
        Assert.That(settled.Select(f => f.At.DistanceTo(Target)), Is.All.InRange(range - 5, range + 150));
    }

    [TestCase(5_000, 10_000, 3)]
    [TestCase(9_999, 10_000, 3)]
    [TestCase(10_000, 10_000, 3)]
    [TestCase(9_999, 10_000, 1)]
    [TestCase(10_000, 10_000, 20)]
    [TestCase(5_000, 44_000, 2)]
    [TestCase(1_000, 44_000, 2)]
    [TestCase(1_000, 500_000, 2)]
    public void ARangeShorterThanATicksThrust_IsStillCircled_AllTheWayRound_AndNeverThroughTheTarget(
        long range, long thrust, long sprint)
    {
        var top = Steering.TopSpeed(thrust, sprint);
        var settled = Fly(Flier.AtRest(new(0, 0)), 400, f => Steering.Circle(f, Target, Still, range, thrust, top))
            .Skip(200).ToArray();

        Assert.That(settled.Select(f => f.At.DistanceTo(Target)), Is.All.InRange(range - 3, range + 3));
        Assert.That(QuartersVisited(settled), Is.EqualTo(4));
        foreach (var (before, after) in settled.Zip(settled.Skip(1)))
        {
            // Less than a quarter turn a tick: the lines to two places on opposite sides of the target give less than 0.
            var turned = (before.At.X - Target.X) * (after.At.X - Target.X) + before.At.Y * after.At.Y;
            Assert.That(turned, Is.GreaterThanOrEqualTo(0), $"{before} {after}");
        }
    }

    [TestCase(3, 99_999)]
    [TestCase(5, 91_835)]
    [TestCase(8, 61_391)]
    public void AFastFlier_ComesInsideItsRangeAsItArrives_BecauseItDoesNotBrake(long sprint, long nearest)
    {
        var target = new FieldPoint(400_000, 0);
        var top = Steering.TopSpeed(Thrust, sprint);
        var flown = Fly(Flier.AtRest(new(0, 0)), 300, f => Steering.Circle(f, target, Still, 100_000, Thrust, top));
        Assert.That(flown.Min(f => f.At.DistanceTo(target)), Is.EqualTo(nearest));
    }

    [Test]
    public void AFlierCoastingExactlyOntoItsTarget_IsStillGivenAThrust()
    {
        // The drag takes a third of 15,000, and the 10,000 left ends on the target.
        var flier = new Flier(new(0, 0), new(15_000, 0));
        var after = Steering.Circle(flier, new(10_000, 0), Still, Thrust, Thrust, Top);
        Assert.That(after.At.DistanceTo(new(10_000, 0)), Is.EqualTo(Thrust));
    }

    /// <summary>It leaves half of its correction to a target that flies, and one that runs straight makes none, so the faster that is the wider it swings.</summary>
    [TestCase(5_000, 61_000, 62_600)]
    [TestCase(10_000, 60_400, 66_800)]
    [TestCase(20_000, 55_100, 79_600)]
    [TestCase(28_000, 51_800, 138_000)]
    public void AFlier_KeepsGoingRoundATargetThatRuns_AndSwingsWiderTheFasterThatIs(
        long targetSpeed, long least, long most)
    {
        Assert.That(GapsChasing(targetSpeed, 60_000).Skip(150), Is.All.InRange(least, most));
    }

    [Test]
    public void AFlier_KeepsGoingRoundATargetThatRuns_AtARangeShorterThanATicksThrust()
    {
        Assert.That(GapsChasing(10_000, 5_000).Skip(150), Is.All.InRange(4_990, 5_010));
    }

    [Test]
    public void ATargetFasterThanTheFliersTopSpeed_IsLost()
    {
        // The drag is against the flier's own velocity. Were it against the target's, a chaser would be towed along.
        Assert.That(GapsChasing(40_000, 60_000)[^1], Is.GreaterThan(5_000_000));
    }

    [Test]
    public void ATargetsVelocityNoFlierCanHave_IsRefused()
    {
        var tooFast = new FieldVelocity(Steering.FastestSpeed + 1, 0);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Steering.Circle(Flier.AtRest(new(0, 0)), Target, tooFast, 100_000, Thrust, Top));
    }

    /// <summary>
    /// Two that circle each other fly smoothly. When each made the whole correction for itself, the two of them made it twice and undid it on the next
    /// tick, so their thrust turned right round every second and a fight was two fliers shaking.
    /// </summary>
    [TestCase(60_000, 60_000)]
    [TestCase(25_000, 30_000)]
    [TestCase(60_000, 30_000)]
    public void TwoThatCircleEachOther_KeepTheirDistance_AndNeverTurnTheirThrustRightRound(long one, long other)
    {
        var (a, b) = (Flier.AtRest(new(0, 0)), new Flier(new(200_000, 30_000), new(0, 12_000)));
        FieldVelocity? lastA = null, lastB = null;
        var gaps = new List<long>();
        for (var tick = 0; tick < 300; tick++)
        {
            var (nextA, nextB) = (
                Steering.Circle(a, b.At, b.Velocity, one, 8_000, 24_000),
                Steering.Circle(b, a.At, a.Velocity, other, 7_000, 21_000));
            var (thrustA, thrustB) = (
                Steering.Thrust(a, nextA.At, 8_000, 24_000, circles: true), Steering.Thrust(b, nextB.At, 7_000, 21_000, circles: true));
            if (tick > 60)
            {
                Assert.That(Along(lastA!.Value, thrustA), Is.GreaterThan(0), $"tick {tick}");
                Assert.That(Along(lastB!.Value, thrustB), Is.GreaterThan(0), $"tick {tick}");
                gaps.Add(nextA.At.DistanceTo(nextB.At));
            }

            (a, b, lastA, lastB) = (nextA, nextB, thrustA, thrustB);
        }

        Assert.That(gaps.Max() - gaps.Min(), Is.LessThan(gaps.Min() / 10));
        Assert.That(gaps, Is.All.InRange(Math.Min(one, other) * 7 / 10, Math.Max(one, other)));

        static long Along(FieldVelocity x, FieldVelocity y) => (x.X * y.X) + (x.Y * y.Y);
    }

    /// <summary>The bounds are what it comes to; what matters is the side of the middle, 100 metres, they lie on.</summary>
    [TestCase(3, 12_000, 10_000, 134_000, 146_000)]
    [TestCase(3, 20_000, 10_000, 138_000, 139_000)]
    [TestCase(3, 10_000, 12_000, 75_000, 76_000)]
    [TestCase(3, 10_000, 20_000, 79_000, 80_000)]
    [TestCase(5, 12_000, 10_000, 134_000, 135_000)]
    [TestCase(5, 20_000, 10_000, 135_000, 136_000)]
    [TestCase(5, 10_000, 12_000, 78_000, 79_000)]
    [TestCase(5, 10_000, 20_000, 80_000, 81_000)]
    public void OfTwoThatWantDifferentDistances_TheFasterGetsNearerItsOwn_WhereverTheyStart(
        long sprint, long longThrust, long shortThrust, long least, long most)
    {
        var draws = new SeededSequence(11);
        for (var start = 0; start < 12; start++)
        {
            var a = new Flier(new(0, 0), new(draws.Below(10_000), draws.Below(10_000)));
            var b = Flier.AtRest(new(150_000 + draws.Below(250_000), draws.Below(300_000) - 150_000));
            for (var tick = 0; tick < 500; tick++)
            {
                (a, b) = (
                    Steering.Circle(
                        a, b.At, b.Velocity, 150_000, longThrust, Steering.TopSpeed(longThrust, sprint)),
                    Steering.Circle(
                        b, a.At, a.Velocity, 50_000, shortThrust, Steering.TopSpeed(shortThrust, sprint)));
                if (tick >= 300)
                {
                    Assert.That(a.At.DistanceTo(b.At), Is.InRange(least, most), $"start {start} tick {tick}");
                }
            }
        }
    }

    [TestCase(50_000)]
    [TestCase(5_000)]
    public void AMirroredFlier_FliesTheMirroredPath(long range)
    {
        var up = new Flier(new(10_000, 20_000), new(3_000, -4_000));
        var down = new Flier(new(10_000, -20_000), new(3_000, 4_000));
        for (var tick = 0; tick < 100; tick++)
        {
            var (x, y) = (90_000 + 4_000 * tick, 5_000 + 1_000 * tick);
            up = Steering.Circle(up, new(x, y), new(4_000, 1_000), range, Thrust, Top);
            down = Steering.Circle(down, new(x, -y), new(4_000, -1_000), range, Thrust, Top);
            Assert.That(down, Is.EqualTo(new Flier(new(up.At.X, -up.At.Y), new(up.Velocity.X, -up.Velocity.Y))));
        }
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(500_001)]
    public void ARangeNoWeaponCanHave_IsRefused(long range)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Steering.Circle(Flier.AtRest(new(0, 0)), Target, Still, range, Thrust, Top));
    }

    /// <summary>
    /// How far a flier is, after each tick, from a target that runs straight. The flier steers by where the target was at
    /// the start of the tick, as in a fight: stepped from where the target has just gone, it would be told the future.
    /// </summary>
    private static List<long> GapsChasing(long targetSpeed, long range)
    {
        var (flier, target) = (Flier.AtRest(new(0, 0)), new FieldPoint(150_000, 0));
        var gaps = new List<long>();
        for (var tick = 0; tick < 700; tick++)
        {
            flier = Steering.Circle(flier, target, new(targetSpeed, 0), range, Thrust, Top);
            target = new(target.X + targetSpeed, 0);
            gaps.Add(flier.At.DistanceTo(target));
        }

        return gaps;
    }

    private static Flier Round(Flier flier) => Steering.Circle(flier, Target, Still, 100_000, Thrust, Top);

    [TestCase(-5, 0, 0)]
    [TestCase(0, 0, 0)]
    [TestCase(250, 2_500, -750)]
    [TestCase(999, 9_990, -2_997)]
    [TestCase(1_000, 10_000, -3_000)]
    [TestCase(1_200, 10_000, -3_000)]
    public void BetweenTwoTicks_AFlierIsOnTheLineBetweenItsTwoPlaces(long milliTick, long x, long y)
    {
        var before = Flier.AtRest(new(0, 0));
        var after = new Flier(new(10_000, -3_000), new(10_000, -3_000));
        Assert.That(Steering.Between(before, after, milliTick), Is.EqualTo(new FieldPoint(x, y)));
    }

    [Test]
    public void TheFastestFlier_ChasingTheFastestTarget_ForAWholeTrip_OverflowsNothing()
    {
        var (flier, target) = (Flier.AtRest(new(0, 0)), new FieldPoint(500_000, 0));
        for (var tick = 0; tick < FieldRules.LongestWork; tick++)
        {
            flier = Steering.Circle(
                flier,
                target,
                new(Steering.FastestSpeed, 0),
                FieldRules.LongestDistance,
                FieldRules.LongestDistance,
                Steering.FastestSpeed);
            target = new(target.X + Steering.FastestSpeed, 0);
        }

        Assert.That(flier.At.DistanceTo(target), Is.InRange(2_050_000, 2_200_000));
    }

    [Test]
    public void TwoFliers_AreNeverFurtherApartThanTheSumsCanTake()
    {
        // Three quarters of what the test below reckons, so that a flight home after the longest work has its room.
        var apart = 2 * Steering.FastestSpeed * FieldRules.LongestWork + 2 * FieldRules.LongestDistance;
        Assert.That(apart, Is.LessThan(FurthestReckoned / 4 * 3));
    }

    [TestCase(1)]
    [TestCase(FieldRules.LongestDistance)]
    public void AFlierThreeMillionMetresFromItsTarget_IsStillReckoned(long range)
    {
        const long OnEachAxis = 2_122_000_000;
        Assert.That(new FieldPoint(OnEachAxis, OnEachAxis).DistanceTo(new(0, 0)), Is.GreaterThan(FurthestReckoned));

        var flier = new Flier(new(0, 0), new(-707_000, -707_000));
        var after = Steering.Circle(
            flier, new(OnEachAxis, OnEachAxis), Still, range, FieldRules.LongestDistance, Steering.FastestSpeed);
        Assert.That(after.Velocity.X, Is.InRange(40, 60), "the drag takes half and a full thrust back is a little more");
    }

    [Test]
    public void TheFastestFlier_ReachesAPlaceAsFarAsATripCanTakeIt()
    {
        var place = new FieldPoint(900_000_000, -900_000_000);
        Assert.That(TicksToRest(place, FieldRules.LongestDistance, Steering.FastestSpeed), Is.EqualTo(1_275));
    }

    [Test]
    public void TheSlowestFlier_StillArrives()
    {
        var place = new FieldPoint(3_000, -4_000);
        Assert.That(TicksToRest(place, FieldRules.LeastAcceleration, FieldRules.LeastAcceleration), Is.EqualTo(50));
    }

    private static int TicksToRest(FieldPoint place, long acceleration, long topSpeed)
    {
        var flier = Flier.AtRest(new(0, 0));
        var ticks = 0;
        for (; ticks < 2_000 && !flier.IsAtRestAt(place); ticks++)
        {
            flier = Steering.Reach(flier, place, acceleration, topSpeed);
        }

        return ticks;
    }

    private static int QuartersVisited(IEnumerable<Flier> flown) =>
        flown.Select(f => (f.At.X >= Target.X, f.At.Y >= Target.Y)).Distinct().Count();

    /// <summary>The flier after each tick, the first tick's first.</summary>
    private static List<Flier> Fly(Flier from, int ticks, Func<Flier, Flier> step)
    {
        var flown = new List<Flier>(ticks);
        for (var tick = 0; tick < ticks; tick++)
        {
            from = step(from);
            flown.Add(from);
        }

        return flown;
    }
}
