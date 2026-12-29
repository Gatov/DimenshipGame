using Dimenship.Core.Content;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Trips;

/// <summary>
/// A flight's length and place. The crew's run counts the ticks and the drawing asks for the places, so a number that
/// moves here is a bot drawn where the kernel does not have it.
/// </summary>
public class FlightTests
{
    private const long Thrust = 10_000;
    private const long Turn = 4;

    [TestCase(0, 4)]
    [TestCase(1, 5)]
    [TestCase(16_000, 7)]
    [TestCase(40_000, 8)]
    [TestCase(40_001, 9)]
    [TestCase(100_000, 11)]
    [TestCase(250_000, 14)]
    [TestCase(300_000, 15)]
    public void AFlightsLength_IsItsTurning_AndTheLeastWholeTimeThrustAllows(long distance, long ticks)
    {
        Assert.That(Flight.Ticks(distance, Thrust, Turn), Is.EqualTo(ticks));
    }

    [Test]
    public void AFlight_IsNeverShorterThanATick()
    {
        Assert.That(Flight.Ticks(0, Thrust, 0), Is.EqualTo(1));
    }

    [Test]
    public void EightyMetres_IsFlownLikeThis()
    {
        var ticks = Flight.Ticks(80_000, Thrust, Turn);
        Assert.That(ticks, Is.EqualTo(10));

        var travelled = Enumerable.Range(0, 11)
            .Select(tick => Flight.Travelled(80_000, ticks, Turn, tick * 1000L))
            .ToArray();

        Assert.That(
            travelled,
            Is.EqualTo(new long[] { 0, 0, 1368, 8551, 21887, 40009, 58129, 71460, 78636, 80000, 80000 }));
    }

    [Test]
    public void ABot_NeverGoesBackwards_AndArrivesExactly()
    {
        for (long distance = 1; distance <= 300_000; distance += 7_919)
        {
            var ticks = Flight.Ticks(distance, Thrust, Turn);
            long last = 0;
            for (long moment = 0; moment <= ticks * 1000; moment += 100)
            {
                var travelled = Flight.Travelled(distance, ticks, Turn, moment);
                Assert.That(travelled, Is.InRange(last, distance), $"{distance} mm at {moment}");
                last = travelled;
            }

            Assert.That(last, Is.EqualTo(distance));
        }
    }

    [Test]
    public void TheStages_FollowInOrder_AndMeet()
    {
        var ticks = Flight.Ticks(80_000, Thrust, Turn);
        var seen = new List<FlightStage>();
        var previous = Flight.StageAt(ticks, Turn, 0);
        long travelled = 0;
        Assert.That(previous, Is.EqualTo((FlightStage.TurnOut, 0)));

        for (long moment = 0; moment <= ticks * 1000; moment++)
        {
            var now = Flight.StageAt(ticks, Turn, moment);
            Assert.That(now.Permille, Is.InRange(0, 1000));
            if (seen.Count == 0 || now.Stage != seen[^1])
            {
                seen.Add(now.Stage);
                Assert.That(now.Permille, Is.Zero, $"{now.Stage} starts at its start");
                if (moment > 0)
                {
                    Assert.That(previous.Permille, Is.GreaterThanOrEqualTo(990), $"{previous.Stage} runs to its end");
                }
            }
            else
            {
                Assert.That(now.Permille, Is.GreaterThanOrEqualTo(previous.Permille));
            }

            // A millisecond at the top speed is under 28 mm, so a jump where two stages meet shows here.
            var place = Flight.Travelled(80_000, ticks, Turn, moment);
            Assert.That(place - travelled, Is.InRange(0L, 28L), $"at {moment}");

            travelled = place;
            previous = now;
        }

        Assert.That(seen, Is.EqualTo(Enum.GetValues<FlightStage>()));
        Assert.That(previous, Is.EqualTo((FlightStage.TurnIn, 1000)));
    }

    [TestCase(1332, FlightStage.TurnOut, 999)]
    [TestCase(1333, FlightStage.Burn, 0)]
    [TestCase(4332, FlightStage.Burn, 999)]
    [TestCase(4333, FlightStage.Flip, 0)]
    [TestCase(5665, FlightStage.Flip, 999)]
    [TestCase(5666, FlightStage.Brake, 0)]
    [TestCase(8665, FlightStage.Brake, 999)]
    [TestCase(8666, FlightStage.TurnIn, 0)]
    public void TheStagesOfEightyMetres_ChangeAtTheseMoments(long moment, FlightStage stage, int permille)
    {
        Assert.That(Flight.StageAt(10, Turn, moment), Is.EqualTo((stage, permille)));
    }

    [Test]
    public void AStageOfNoLength_IsNeverAnswered()
    {
        // No turning: nothing but the burn and the brake.
        Assert.That(Flight.StageAt(6, 0, -1), Is.EqualTo((FlightStage.Burn, 0)));
        Assert.That(Flight.StageAt(6, 0, 3000), Is.EqualTo((FlightStage.Brake, 0)));
        Assert.That(Flight.StageAt(6, 0, 7000), Is.EqualTo((FlightStage.Brake, 1000)));

        // No distance: nothing but the turning.
        Assert.That(Flight.StageAt(4, Turn, 1333), Is.EqualTo((FlightStage.Flip, 0)));
        Assert.That(Flight.StageAt(4, Turn, 2666), Is.EqualTo((FlightStage.TurnIn, 0)));
    }

    [Test]
    public void AMomentOutsideAFlight_OrAFlightWithNoThrustTime_IsItsStartOrItsEnd()
    {
        Assert.That(Flight.Travelled(80_000, 10, Turn, -5000), Is.Zero);
        Assert.That(Flight.Travelled(80_000, 10, Turn, 50_000), Is.EqualTo(80_000));
        Assert.That(Flight.Travelled(0, 4, Turn, 2000), Is.Zero);
        Assert.That(Flight.Travelled(80_000, 4, Turn, 3999), Is.Zero);
        Assert.That(Flight.Travelled(80_000, 4, Turn, 4000), Is.EqualTo(80_000));
        Assert.That(Flight.Travelled(80_000, 0, 0, 0), Is.EqualTo(80_000));
        Assert.That(Flight.StageAt(0, 0, 0).Permille, Is.EqualTo(1000));
    }

    [Test]
    public void APlace_IsOnTheStraightLine_AndExactAtBothEnds_WhicheverWayItIsFlown()
    {
        var near = new FieldPoint(10_000, 20_000);
        var far = new FieldPoint(58_000, -44_000);
        var ticks = Flight.Ticks(near.DistanceTo(far), Thrust, Turn);
        var end = ticks * 1000;

        Assert.That(Flight.Place(near, far, ticks, Turn, 0), Is.EqualTo(near));
        Assert.That(Flight.Place(near, far, ticks, Turn, end), Is.EqualTo(far));
        Assert.That(Flight.Place(far, near, ticks, Turn, 0), Is.EqualTo(far));
        Assert.That(Flight.Place(far, near, ticks, Turn, end), Is.EqualTo(near));
        Assert.That(Flight.Place(near, near, Turn, Turn, 2000), Is.EqualTo(near));

        // The way there and the way back are the same distance from where each began, to the millimetre.
        for (long moment = 0; moment <= end; moment += 250)
        {
            var there = Flight.Place(near, far, ticks, Turn, moment);
            var back = Flight.Place(far, near, ticks, Turn, moment);
            var travelled = Flight.Travelled(80_000, ticks, Turn, moment);

            Assert.That(there.X, Is.EqualTo(near.X + 48_000 * travelled / 80_000));
            Assert.That(there.Y, Is.EqualTo(near.Y - 64_000 * travelled / 80_000));
            Assert.That(there.X - near.X, Is.EqualTo(far.X - back.X));
            Assert.That(there.Y - near.Y, Is.EqualTo(far.Y - back.Y));
        }
    }
}
