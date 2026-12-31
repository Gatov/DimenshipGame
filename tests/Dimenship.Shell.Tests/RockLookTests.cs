using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class RockLookTests
{
    [Test]
    public void ARock_IsAsWideAsTheCubeRootOfItsWeight()
    {
        Assert.That(RockLook.Radius(533_000), Is.EqualTo(7f).Within(0.001));
        Assert.That(RockLook.Radius(8 * 533_000), Is.EqualTo(14f).Within(0.001), "eight times the weight, twice the width");
        Assert.That(2 * RockLook.Radius(530_000), Is.EqualTo(14f).Within(0.1), "the least rock of the Rift");
        Assert.That(2 * RockLook.Radius(4_800_000), Is.EqualTo(29f).Within(0.2), "the largest");
    }

    [Test]
    public void ARock_ShrinksAsItIsCut_AndIsGoneAtNothing()
    {
        for (var left = 4_800_000L; left > 0; left -= 200_000)
            Assert.That(RockLook.Radius(left - 200_000), Is.LessThan(RockLook.Radius(left)), $"at {left}");

        Assert.That(RockLook.Radius(0), Is.Zero);
    }

    [TestCase(0, 0)]
    [TestCase(533_000, 7)]
    [TestCase(533_001_000, 71)]
    public void ARocksReach_IsItsRadiusRoundedUp(long left, int reach) => Assert.That(RockLook.Reach(left), Is.EqualTo(reach));

    [Test]
    public void TheSameSeedAndNumber_AreTheSameRock_AndAnotherSeedsAreOthers()
    {
        var one = Enumerable.Range(1, 16).Select(k => RockLook.Index(7, k)).ToList();
        var again = Enumerable.Range(1, 16).Select(k => RockLook.Index(7, k)).ToList();
        var next = Enumerable.Range(1, 16).Select(k => RockLook.Index(8, k)).ToList();

        Assert.That(again, Is.EqualTo(one));
        Assert.That(one, Is.Unique);
        Assert.That(one, Is.All.Not.Negative);
        Assert.That(next.Intersect(one), Is.Empty);
    }

    [Test]
    public void OverManyFields_EveryPebbleIsDrawn()
    {
        var shapes = Enumerable.Range(1, 20).SelectMany(seed => Enumerable.Range(1, 6).Select(k => RockLook.Shape(RockLook.Index((ulong)seed, k))));

        Assert.That(shapes.Distinct(), Is.EquivalentTo(Enumerable.Range(1, RockLook.ShapeCount).Select(i => $"pebble_{i}")));
    }
}
