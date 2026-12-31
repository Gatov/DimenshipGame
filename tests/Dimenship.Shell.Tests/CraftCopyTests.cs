using Dimenship.Shell;
using NUnit.Framework;

namespace Dimenship.Shell.Tests;

[TestFixture]
public class CraftCopyTests
{
    /// <summary>A minute of frame time, longer than any of the waves takes to come round.</summary>
    private static IEnumerable<long> AMinute => Enumerable.Range(0, 1200).Select(i => i * 50L);

    [Test]
    public void TheCorridorsCopies_StandWhereTheyDid()
    {
        var near = CraftCopy.CorridorNear.StrayAt(0);
        var far = CraftCopy.CorridorFar.StrayAt(0);

        Assert.Multiple(() =>
        {
            Assert.That(near.X, Is.EqualTo(3.5f).Within(0.001f));
            Assert.That(near.Y, Is.EqualTo(1.683f).Within(0.001f));
            Assert.That(CraftCopy.CorridorNear.StrengthAt(0), Is.EqualTo(0.2842f).Within(0.001f));
            Assert.That(far.X, Is.EqualTo(-3.5f).Within(0.001f));
            Assert.That(far.Y, Is.EqualTo(-1.683f).Within(0.001f));
            Assert.That(CraftCopy.CorridorFar.StrengthAt(0), Is.EqualTo(0.1177f).Within(0.001f));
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
    public void TheEcho_IsAlwaysFainterThanTheHull_AndStaysNearIt()
    {
        foreach (var ms in AMinute)
        {
            var (x, y) = CraftCopy.Echo.StrayAt(ms);
            Assert.That(CraftCopy.Echo.StrengthAt(ms), Is.LessThan(CraftCopy.Hull.StrengthAt(ms) / 2), $"{ms} ms");
            Assert.That(Math.Abs(x), Is.LessThanOrEqualTo(5f), $"{ms} ms");
            Assert.That(Math.Abs(y), Is.LessThanOrEqualTo(2f), $"{ms} ms");
        }
    }
}
