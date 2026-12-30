using Dimenship.Core.Content;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Trips;

/// <summary>
/// The two ways of flying at an enemy that <see cref="Steering.Circle"/> is not (fighter programs spec, Decision 16): straight at it to
/// a range, and straight away. What each promises is tested and no table of places, but for one short flight that pins the sums.
/// </summary>
public class TacticSteeringTests
{
    private const long Range = 60_000;
    private const long Thrust = 5_000;
    private const long Top = 15_000;
    private static readonly FieldPoint Target = new(250_000, 90_000);

    private static long Gap(FieldPoint from, FieldPoint to) => FieldPoint.Length(to.X - from.X, to.Y - from.Y);

    private static Flier HeadOn(Flier flier, FieldPoint target, FieldVelocity going = default, long range = Range) =>
        Steering.HeadOn(flier, target, going, range, Thrust, Top);

    [TestCase(0, 0, TestName = "HeadOn_FromOutside_ComesToItsRange_AndStaysThere")]
    [TestCase(249_000, 80_000, TestName = "HeadOn_FromTooNear_BacksToItsRange_AndStaysThere")]
    public void HeadOn_ComesToItsRange_AndStaysThere(long x, long y)
    {
        var flier = Flier.AtRest(new(x, y));
        for (var tick = 0; tick < 60; tick++)
        {
            flier = HeadOn(flier, Target);
        }

        for (var tick = 0; tick < 20; tick++)
        {
            flier = HeadOn(flier, Target);
            Assert.That(Gap(flier.At, Target), Is.EqualTo(Range).Within(5));
            Assert.That(flier.Velocity.Speed, Is.LessThan(5), "it holds, with no extra flying");
        }
    }

    [Test]
    public void HeadOn_DoesNotFlyPastItsRange_AtAStandingTarget()
    {
        var flier = Flier.AtRest(new(0, 0));
        for (var tick = 0; tick < 60; tick++)
        {
            flier = HeadOn(flier, Target);
            Assert.That(Gap(flier.At, Target), Is.GreaterThanOrEqualTo(Range - 5));
        }
    }

    /// <summary>What the thruster gave is read back as a report would read it, and is on the line to the target.</summary>
    [Test]
    public void HeadOn_NeverPushesAcrossTheLine_AndWhatItHadAcrossDies()
    {
        var target = new FieldPoint(250_000, 0);
        var flier = new Flier(new(0, 0), new(0, 12_000));
        for (var tick = 0; tick < 80; tick++)
        {
            var next = HeadOn(flier, target);
            var push = Steering.Thrust(flier, next.At, Thrust, Top, circles: true);
            var across = (target.X - flier.At.X) * push.Y - (target.Y - flier.At.Y) * push.X;
            Assert.That(Math.Abs(across) / Gap(flier.At, target), Is.LessThanOrEqualTo(3), $"tick {tick}");
            Assert.That(push.Speed, Is.LessThanOrEqualTo(Thrust + 3));
            flier = next;
        }

        Assert.That(flier.Velocity.Speed, Is.LessThan(5));
        Assert.That(Gap(flier.At, target), Is.EqualTo(Range).Within(5));
    }

    [Test]
    public void TwoThatFlyHeadOn_AtOneRange_SettleThere_AndDoNotShake()
    {
        var one = Flier.AtRest(new(0, 0));
        var other = Flier.AtRest(new(250_000, 40_000));
        for (var tick = 0; tick < 120; tick++)
        {
            (one, other) = (HeadOn(one, other.At, other.Velocity), HeadOn(other, one.At, one.Velocity));
            if (tick >= 80)
            {
                Assert.That(Gap(one.At, other.At), Is.EqualTo(Range).Within(20), $"tick {tick}");
                Assert.That(one.Velocity.Speed + other.Velocity.Speed, Is.LessThan(20), $"tick {tick}");
            }
        }
    }

    [Test]
    public void HeadOn_StaysWithATargetThatRunsSlower_NearItsRange()
    {
        var going = new FieldVelocity(Top / 2, 0);
        var target = new FieldPoint(100_000, 0);
        var flier = Flier.AtRest(new(0, 0));
        for (var tick = 0; tick < 120; tick++)
        {
            flier = HeadOn(flier, target, going);
            target = new(target.X + going.X, target.Y);
        }

        Assert.That(Gap(flier.At, target), Is.EqualTo(Range).Within(Thrust));
        Assert.That(flier.Velocity.X, Is.EqualTo(going.X).Within(5));
    }

    [Test]
    public void Away_PushesStraightFromItsTarget_ToItsTopSpeed_AndTheDistanceOnlyGrows()
    {
        var flier = Flier.AtRest(new(200_000, 60_000));
        var gap = Gap(flier.At, Target);
        for (var tick = 0; tick < 60; tick++)
        {
            flier = Steering.Away(flier, Target, Thrust, Top);
            Assert.That(Gap(flier.At, Target), Is.GreaterThan(gap));
            gap = Gap(flier.At, Target);
        }

        Assert.That(flier.Velocity.Speed, Is.EqualTo(Top).Within(5));
    }

    /// <summary>Its speed toward the target has to die first, with a push that is full on every tick.</summary>
    [Test]
    public void Away_TurnsAFlierThatIsClosing()
    {
        var flier = new Flier(new(0, 0), new(Top, 0));
        var target = new FieldPoint(100_000, 0);
        for (var tick = 0; tick < 10; tick++)
        {
            var next = Steering.Away(flier, target, Thrust, Top);
            Assert.That(Steering.Thrust(flier, next.At, Thrust, Top, circles: true).X, Is.EqualTo(-Thrust).Within(3));
            flier = next;
        }

        Assert.That(flier.Velocity.X, Is.LessThan(0));
    }

    [Test]
    public void OnTopOfItsTarget_AFlierPushesAlongX_AndThrowsNothing()
    {
        var there = Flier.AtRest(Target);

        Assert.That(HeadOn(there, Target).Velocity, Is.EqualTo(new FieldVelocity(Thrust, 0)));
        Assert.That(Steering.Away(there, Target, Thrust, Top).Velocity, Is.EqualTo(new FieldVelocity(Thrust, 0)));
    }

    /// <summary>Review Focus 4: a program that breaks distance for good, at the longest work and the fastest speed there are.</summary>
    [Test]
    public void BreakingDistance_ForTheLongestWork_AtTheFastestSpeed_OverflowsNothing()
    {
        const long Push = FieldRules.LongestDistance;
        var one = Flier.AtRest(new(1, 0));
        var other = Flier.AtRest(new(0, 0));
        for (var tick = 0; tick < FieldRules.LongestWork; tick++)
        {
            (one, other) = (
                Steering.Away(one, other.At, Push, Steering.FastestSpeed), Steering.Away(other, one.At, Push, Steering.FastestSpeed));
        }

        Assert.DoesNotThrow(() => Steering.HeadOn(one, other.At, other.Velocity, 1, Push, Steering.FastestSpeed));
        Assert.DoesNotThrow(() => Steering.Reach(one, new(0, 0), Push, Steering.FastestSpeed));
    }

    [Test]
    public void ANumberNoFlierHas_IsRefused_ByName()
    {
        var flier = Flier.AtRest(new(0, 0));

        Assert.That(() => Steering.HeadOn(flier, Target, default, 0, Thrust, Top), Throws.InstanceOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("range"));
        Assert.That(() => Steering.HeadOn(flier, Target, new(Steering.FastestSpeed + 1, 0), Range, Thrust, Top), Throws.InstanceOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("targetVelocity"));
        Assert.That(() => Steering.Away(flier, Target, 0, Top), Throws.InstanceOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("acceleration"));
    }
}
