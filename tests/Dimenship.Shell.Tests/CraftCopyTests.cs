using Dimenship.Shell;
using NUnit.Framework;

namespace Dimenship.Shell.Tests;

[TestFixture]
public class CraftCopyTests
{
    /// <summary>A minute of frame time, longer than any of the waves takes to come round.</summary>
    private static IEnumerable<long> AMinute => Enumerable.Range(0, 1200).Select(i => i * 50L);

    /// <summary>At rest, which is what a card shows, and a second in, since at 0 ms no wave's length can be told from another's.</summary>
    [TestCase(0, 3.5f, 1.683f, 0.2842f, -3.5f, -1.683f, 0.1177f)]
    [TestCase(1000, 4.8900f, 0.8581f, 0.2160f, -4.8900f, 1.2856f, 0.1457f)]
    public void TheCorridorsCopies_StandWhereTheyDid(int ms, float nearX, float nearY, float near, float farX, float farY, float far)
    {
        Assert.Multiple(() =>
        {
            Assert.That(CraftCopy.CorridorNear.StrayAt(ms).X, Is.EqualTo(nearX).Within(0.001f));
            Assert.That(CraftCopy.CorridorNear.StrayAt(ms).Y, Is.EqualTo(nearY).Within(0.001f));
            Assert.That(CraftCopy.CorridorNear.StrengthAt(ms), Is.EqualTo(near).Within(0.001f));
            Assert.That(CraftCopy.CorridorFar.StrayAt(ms).X, Is.EqualTo(farX).Within(0.001f));
            Assert.That(CraftCopy.CorridorFar.StrayAt(ms).Y, Is.EqualTo(farY).Within(0.001f));
            Assert.That(CraftCopy.CorridorFar.StrengthAt(ms), Is.EqualTo(far).Within(0.001f));
        });
    }

    [Test]
    public void TheHull_NeverMoves_AndHardlyFlickers()
    {
        foreach (var ms in AMinute)
        {
            Assert.That(CraftCopy.Hull.StrayAt(ms), Is.EqualTo((0f, 0f)), $"{ms} ms");
            Assert.That(CraftCopy.Hull.StrengthAt(ms), Is.InRange(0.56f, 0.62f), $"{ms} ms");
        }
    }

    [Test]
    public void TheEcho_IsAlwaysSeenBesideTheHull_FainterThanIt_AndStaysNearIt()
    {
        Assert.That(CraftCopy.Echo.Side, Is.EqualTo(-CraftCopy.Hull.Side), "its drive turns against the hull's");

        foreach (var ms in AMinute)
        {
            var (x, y) = CraftCopy.Echo.StrayAt(ms);
            Assert.That(CraftCopy.Echo.StrengthAt(ms), Is.LessThan(CraftCopy.Hull.StrengthAt(ms) / 2), $"{ms} ms");
            Assert.That(CraftCopy.Echo.StrengthAt(ms), Is.GreaterThan(0.15f), $"{ms} ms");
            Assert.That(Math.Abs(x), Is.InRange(1.99f, 5f), $"{ms} ms");
            Assert.That(Math.Abs(y), Is.LessThanOrEqualTo(2f), $"{ms} ms");
        }
    }
}
