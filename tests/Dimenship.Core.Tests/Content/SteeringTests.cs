using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// How a flier steers, a tick at a time. The exact places and velocities are pinned because a fight is worked out from
/// them and never saved: a sum that comes out one millimetre elsewhere is another fight, and the replay of an old trip
/// would show it.
/// </summary>
public class SteeringTests
{
    private const long Thrust = 10_000;
    private const long Top = 30_000;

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
    public void AFlier_NeverTurnsItsVelocityByMoreThanItsAcceleration_NorFliesFasterThanItsTopSpeed()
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
