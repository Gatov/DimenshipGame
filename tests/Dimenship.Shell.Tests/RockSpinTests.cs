using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class RockSpinTests
{
    [Test]
    public void ARock_TurnsTheSameWay_EveryTimeItIsAsked()
    {
        Assert.That(RockSpin.Angle(3, 12_345), Is.EqualTo(RockSpin.Angle(3, 12_345)));
        Assert.That(RockSpin.Of(7), Is.EqualTo(RockSpin.Of(7)));
    }

    [Test]
    public void EveryRock_TurnsOnceInThirtyToNinetySeconds()
    {
        for (var i = 0; i < 64; i++)
        {
            var (_, period, _) = RockSpin.Of(i);
            Assert.That(period, Is.InRange(RockSpin.FastestPeriodMs, RockSpin.SlowestPeriodMs), $"rock {i}");
        }
    }

    [Test]
    public void ARock_IsBackWhereItStarted_AfterOneTurn()
    {
        var (start, period, _) = RockSpin.Of(5);
        Assert.That(RockSpin.Angle(5, 0), Is.EqualTo(start));
        Assert.That(RockSpin.Angle(5, period), Is.EqualTo(start).Within(1e-9));
    }

    [Test]
    public void ABeltOfRocks_TurnsBothWays_AtDifferentSpeeds_FromDifferentAngles()
    {
        var spins = Enumerable.Range(0, 24).Select(RockSpin.Of).ToList();
        Assert.That(spins.Select(s => s.Clockwise).Distinct().Count(), Is.EqualTo(2));
        Assert.That(spins.Select(s => s.PeriodMs).Distinct().Count(), Is.GreaterThan(20));
        Assert.That(spins.Select(s => s.Start).Distinct().Count(), Is.GreaterThan(20));
    }

    [Test]
    public void HeldStill_ARockStandsAtItsStartingAngle()
    {
        // Reduce motion passes zero, and the rock stands at the same angle every frame.
        Assert.That(RockSpin.Angle(2, 0), Is.EqualTo(RockSpin.Of(2).Start));
    }
}
