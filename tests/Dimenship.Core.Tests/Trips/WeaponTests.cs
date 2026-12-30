using Dimenship.Core.Content;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Trips;

/// <summary>What one shot does (drone swarm spec, Decision 3): the damage, less a share for the range and one for the following.</summary>
public class WeaponTests
{
    /// <summary>A million of damage, so that every permille of a share shows. The gun turns a tenth of a radian a tick.</summary>
    private static readonly WeaponPart Gun = new(BestRange: 40_000, FarRange: 80_000, Damage: 1_000_000, FireTicks: 4, TurnSpeed: 100_000);

    private static readonly Flier Here = Flier.AtRest(new FieldPoint(0, 0));

    private static Flier At(long x, long y, long vx = 0, long vy = 0) => new(new FieldPoint(x, y), new FieldVelocity(vx, vy));

    [Test]
    public void AShotInsideTheBestRange_LandsWhole() =>
        Assert.That(new long[] { 0, 1, 39_999, 40_000 }.Select(d => Gun.Hit(Here, At(d, 0))), Is.All.EqualTo(1_000_000));

    [TestCase(50_000, 750_000)]
    [TestCase(60_000, 500_000)]
    [TestCase(79_961, 0, TestName = "LessThanAPermille_IsNothing")]
    [TestCase(79_960, 1_000)]
    [TestCase(80_000, 0)]
    public void ItFallsEvenly_ToNothingAtTheFarRange(long distance, long damage) => Assert.That(Gun.Hit(Here, At(0, distance)), Is.EqualTo(damage));

    [Test]
    public void PastTheFarRange_ItIsNotFired()
    {
        Assert.That((Gun.Reaches(Here, At(80_000, 0)), Gun.Reaches(Here, At(80_001, 0))), Is.EqualTo((true, false)));
        Assert.That(Gun.Hit(Here, At(80_001, 0)), Is.Zero);
        Assert.That((Gun with { FarRange = 40_000 }).Hit(Here, At(40_000, 0)), Is.EqualTo(1_000_000), "one with no falling off is whole to its end");
    }

    /// <summary>At forty metres a tenth of a radian a tick is four metres a tick across.</summary>
    [TestCase(4_000, 1_000_000)]
    [TestCase(4_001, 999_000)]
    [TestCase(8_000, 500_000)]
    [TestCase(40_000, 100_000)]
    public void ATargetThatCrossesFasterThanTheGunTurns_TakesTheShareItIsFollowedBy(long across, long damage) =>
        Assert.That(Gun.Hit(Here, At(40_000, 0, 0, across)), Is.EqualTo(damage));

    [Test]
    public void ATargetComingStraightOn_IsFollowedWhole()
    {
        Assert.That(Gun.Hit(Here, At(30_000, 0, -1_000_000, 0)), Is.EqualTo(1_000_000));
        Assert.That(Gun.Hit(Here, At(0, 0, 500_000, 500_000)), Is.EqualTo(1_000_000), "on the gun there is no line to cross");
    }

    [Test]
    public void BothShares_AreTaken() => Assert.That(Gun.Hit(Here, At(60_000, 0, 0, 12_000)), Is.EqualTo(500_000 / 2));

    [Test]
    public void AShotsShares_SayWhatRangeLeft_AndWhatFollowingDid()
    {
        Assert.That(Gun.Shares(Here, At(40_000, 0)), Is.EqualTo(new ShotShares(1000, 1000)));
        Assert.That(Gun.Shares(Here, At(50_000, 0)), Is.EqualTo(new ShotShares(750, 1000)));
        Assert.That(Gun.Shares(Here, At(40_000, 0, 0, 8_000)), Is.EqualTo(new ShotShares(1000, 500)));
        Assert.That(Gun.Shares(Here, At(60_000, 0, 0, 12_000)), Is.EqualTo(new ShotShares(500, 500)));
        Assert.That(Gun.Shares(Here, At(80_001, 0, 0, 12_000)), Is.EqualTo(new ShotShares(0, 1000)), "out of reach, nothing is followed");
    }

    [Test]
    public void AShootersOwnCircling_SpoilsItsAim()
    {
        var circling = At(0, 0, 0, 8_000);
        Assert.That(Gun.Hit(circling, At(40_000, 0)), Is.EqualTo(500_000));
        Assert.That(Gun.Hit(circling, At(40_000, 0, 0, 8_000)), Is.EqualTo(1_000_000), "and two that go side by side see each other stand");
    }

    /// <summary>Rounded one way on one side of a fight and another on the other, one of the two would shoot better.</summary>
    [Test]
    public void AShot_IsTheSameMirrored()
    {
        foreach (var (x, y, vx, vy) in new[] { (31_234L, 41_119L, 7_001L, -5_003L), (47_001L, 13L, 3L, 9_999L), (11L, 63_333L, -8_888L, 1L) })
        {
            var hit = Gun.Hit(Here, At(x, y, vx, vy));
            Assert.That(
                new[] { Gun.Hit(Here, At(-x, y, -vx, vy)), Gun.Hit(Here, At(x, -y, vx, -vy)), Gun.Hit(Here, At(y, x, vy, vx)), Gun.Hit(At(x, y, vx, vy), Here) },
                Is.All.EqualTo(hit));
        }
    }

    [Test]
    public void TheLargestShot_WrapsNothing()
    {
        var gun = new WeaponPart(
            FieldRules.LongestDistance, FieldRules.LongestDistance, BotPartLimits.MostStrength, 1, BotPartLimits.MostTurnSpeed);
        var fastest = Steering.FastestSpeed * 7 / 10;
        for (var angle = 0; angle < 4; angle++)
        {
            var (x, y) = angle switch { 0 => (353_553L, 353_553L), 1 => (500_000L, 0L), 2 => (0L, -500_000L), _ => (1L, 1L) };
            Assert.That(
                gun.Hit(At(0, 0, fastest, -fastest), At(x, y, -fastest, fastest)), Is.InRange(0, BotPartLimits.MostStrength));
        }
    }
}
