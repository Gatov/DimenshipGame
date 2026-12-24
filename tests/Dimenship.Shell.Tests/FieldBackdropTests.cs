using NUnit.Framework;

namespace Dimenship.Shell.Tests;

/// <summary>What drifts and shines before a field's nebula: how many, how they move, and when the rare things come.</summary>
public class FieldBackdropTests
{
    private static readonly FieldBackdrop Backdrop = FieldBackdrop.Of(7);

    [Test]
    public void ItHas170Stars_AndDustInThreeDepths_TheNearestInFront()
    {
        Assert.That(Backdrop.Stars, Has.Count.EqualTo(170));
        Assert.That(Backdrop.Dust.Select(d => (d.Motes.Count, d.Depth, d.InFront)), Is.EqualTo(new[]
        {
            (70, 0.25f, false), (45, 0.55f, false), (14, 1.5f, true),
        }));
    }

    [Test]
    public void AboutFifteenInAHundredStars_Twinkle()
    {
        var stars = Enumerable.Range(1, 40).SelectMany(seed => FieldBackdrop.Of((ulong)seed).Stars).ToList();
        Assert.That(stars.Count(s => s.Twinkles) / (double)stars.Count, Is.EqualTo(0.15).Within(0.02));

        var steady = stars.First(s => !s.Twinkles);
        Assert.That(steady.Alpha(0), Is.EqualTo(steady.Alpha(1_234)));

        var twinkling = stars.First(s => s.Twinkles);
        var seen = Enumerable.Range(0, 60).Select(i => twinkling.Alpha(i * 100)).ToList();
        Assert.That(seen.Max(), Is.EqualTo(twinkling.Strength).Within(0.01f));
        Assert.That(seen.Min(), Is.EqualTo(twinkling.Strength * 0.2f).Within(0.01f));
    }

    [Test]
    public void TheSameSeed_GivesTheSameSky_AndEveryBitOfItCounts()
    {
        Assert.That(FieldBackdrop.Of(7).Stars, Is.EqualTo(Backdrop.Stars));
        Assert.That(FieldBackdrop.Of(7).Dust.SelectMany(d => d.Motes), Is.EqualTo(Backdrop.Dust.SelectMany(d => d.Motes)));
        Assert.That(FieldBackdrop.Of(8).Stars, Is.Not.EqualTo(Backdrop.Stars));
        Assert.That(FieldBackdrop.Of(7 | (1UL << 63)).Stars, Is.Not.EqualTo(Backdrop.Stars));
    }

    [Test]
    public void Dust_MovesAgainstTheCamera_ByItsDepth()
    {
        foreach (var layer in Backdrop.Dust)
        {
            var mote = layer.Motes[0];
            var from = layer.Place(mote, 0, (0f, 0f), (800f, 300f));
            var to = layer.Place(mote, 0, (10f, 4f), (800f, 300f));

            Assert.That(Wrapped(to.X - from.X, 840f), Is.EqualTo(-10f * layer.Depth).Within(0.01f));
            Assert.That(Wrapped(to.Y - from.Y, 340f), Is.EqualTo(-4f * layer.Depth).Within(0.01f));
        }
    }

    [Test]
    public void Dust_DriftsWithTime_AndNeverLeavesTheView()
    {
        foreach (var layer in Backdrop.Dust)
        {
            Assert.That(layer.Place(layer.Motes[0], 5_000, (0f, 0f), (800f, 300f)), Is.Not.EqualTo(layer.Place(layer.Motes[0], 0, (0f, 0f), (800f, 300f))));

            foreach (var mote in layer.Motes)
            {
                foreach (var (ms, camera) in new[] { (0L, 0f), (3_600_000L, 900f), (90_000L, -400f) })
                {
                    var (x, y) = layer.Place(mote, ms, (camera, camera), (800f, 300f));
                    Assert.That(x, Is.InRange(-20f, 820f));
                    Assert.That(y, Is.InRange(-20f, 320f));
                }
            }
        }
    }

    [TestCase(0, false)]
    [TestCase(6_999, false)]
    [TestCase(7_000, true)]
    [TestCase(8_099, true)]
    [TestCase(8_100, false)]
    [TestCase(19_999, false)]
    [TestCase(20_000, true)]
    [TestCase(21_099, true)]
    [TestCase(21_100, false)]
    [TestCase(33_000, true)]
    public void AStreak_ComesEvery13Seconds_For1100Ms_FirstAt7(long ms, bool seen) =>
        Assert.That(Backdrop.Streak(ms), seen ? Is.Not.Null : Is.Null);

    [TestCase(0, false)]
    [TestCase(12_999, false)]
    [TestCase(13_000, true)]
    [TestCase(14_799, true)]
    [TestCase(14_800, false)]
    [TestCase(31_999, false)]
    [TestCase(32_000, true)]
    [TestCase(33_800, false)]
    public void AFlash_ComesEvery19Seconds_For1800Ms_FirstAt13(long ms, bool seen) =>
        Assert.That(Backdrop.Flash(ms), seen ? Is.Not.Null : Is.Null);

    [Test]
    public void OneStreakOrFlash_IsUnlikeTheNext_AndHoldsItsPlaceWhileItLasts()
    {
        Assert.That(Backdrop.Streak(7_500)!.Value.X, Is.EqualTo(Backdrop.Streak(7_100)!.Value.X));
        Assert.That(Backdrop.Streak(20_500)!.Value.X, Is.Not.EqualTo(Backdrop.Streak(7_500)!.Value.X));
        Assert.That(Backdrop.Flash(14_000)!.Value.X, Is.EqualTo(Backdrop.Flash(13_100)!.Value.X));
        Assert.That(Backdrop.Flash(32_500)!.Value.X, Is.Not.EqualTo(Backdrop.Flash(13_500)!.Value.X));
        Assert.That(FieldBackdrop.Of(8).Streak(7_500)!.Value.X, Is.Not.EqualTo(Backdrop.Streak(7_500)!.Value.X));
    }

    /// <summary>The difference of two wrapped places, the shorter way round.</summary>
    private static float Wrapped(float by, float span) => by > span / 2f ? by - span : by < -span / 2f ? by + span : by;
}
