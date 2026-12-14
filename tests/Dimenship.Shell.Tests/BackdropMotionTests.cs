using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class BackdropMotionTests
{
    [Test]
    public void TheNebula_StartsCentred_SoAStillFrameIsTheCentredOne()
    {
        Assert.That(BackdropMotion.Drift(0), Is.EqualTo((500, 500)));
        Assert.That(BackdropMotion.Drift(-5_000), Is.EqualTo((500, 500)));
    }

    [Test]
    public void TheNebula_SwaysToBothEdges_AndBack_OnEachAxisOwnPeriod()
    {
        var quarterX = BackdropMotion.DriftXPeriodMs / 4;
        var quarterY = BackdropMotion.DriftYPeriodMs / 4;

        Assert.That(BackdropMotion.Drift(quarterX).X, Is.EqualTo(1000));
        Assert.That(BackdropMotion.Drift(3 * quarterX).X, Is.EqualTo(0));
        Assert.That(BackdropMotion.Drift(BackdropMotion.DriftXPeriodMs).X, Is.EqualTo(500));
        Assert.That(BackdropMotion.Drift(quarterY).Y, Is.EqualTo(1000));
        Assert.That(BackdropMotion.Drift(3 * quarterY).Y, Is.EqualTo(0));
    }

    /// <summary>
    /// The pan is slow on purpose: a frame never moves it more than a sliver of its overhang, so it
    /// reads as drift and never as a camera move.
    /// </summary>
    [Test]
    public void TheNebula_MovesAtMostThreePermilleOfItsOverhangInAnyFrame()
    {
        var before = BackdropMotion.Drift(0);
        for (long ms = FrameClock.MaxStepMs; ms <= BackdropMotion.DriftYPeriodMs; ms += FrameClock.MaxStepMs)
        {
            var now = BackdropMotion.Drift(ms);
            Assert.That(Math.Abs(now.X - before.X), Is.LessThanOrEqualTo(3), $"x at {ms} ms");
            Assert.That(Math.Abs(now.Y - before.Y), Is.LessThanOrEqualTo(3), $"y at {ms} ms");
            before = now;
        }
    }

    [Test]
    public void NoRipple_BeforeTheFirst_OrBetweenTwo()
    {
        Assert.That(BackdropMotion.Ripple(0), Is.Null);
        Assert.That(BackdropMotion.Ripple(BackdropMotion.FirstRippleMs - 1), Is.Null);
        Assert.That(BackdropMotion.Ripple(BackdropMotion.FirstRippleMs + BackdropMotion.RippleMs), Is.Null);
        Assert.That(BackdropMotion.Ripple(BackdropMotion.FirstRippleMs + BackdropMotion.RippleIntervalMs - 1), Is.Null);
    }

    [Test]
    public void ARipple_SpreadsOverItsOwnLife_FromTheFirstOrigin()
    {
        var start = BackdropMotion.FirstRippleMs;

        Assert.That(BackdropMotion.Ripple(start), Is.EqualTo(new RippleMoment(0, 0, 160, 240)));
        Assert.That(BackdropMotion.Ripple(start + (BackdropMotion.RippleMs / 2))!.Value.ProgressPermille, Is.EqualTo(500));
        Assert.That(BackdropMotion.Ripple(start + BackdropMotion.RippleMs - 1)!.Value.ProgressPermille, Is.LessThan(1000));
    }

    [Test]
    public void EachRipple_SpreadsFromTheNextOrigin_InTurn()
    {
        var origins = BackdropMotion.RippleOrigins;
        for (var i = 0; i < origins.Count + 2; i++)
        {
            var ripple = BackdropMotion.Ripple(BackdropMotion.FirstRippleMs + (i * BackdropMotion.RippleIntervalMs));
            Assert.That(ripple!.Value.Index, Is.EqualTo(i));
            Assert.That((ripple.Value.OriginXPermille, ripple.Value.OriginYPermille), Is.EqualTo(origins[i % origins.Count]));
        }
    }

    /// <summary>The menu stands at the centre; a ripple born under it would be seen only as it left.</summary>
    [Test]
    public void NoOrigin_IsUnderTheMenu()
    {
        foreach (var (x, y) in BackdropMotion.RippleOrigins)
        {
            Assert.That(Math.Abs(x - 500) > 250 || Math.Abs(y - 500) > 300, Is.True, $"({x}, {y})");
        }
    }

    [Test]
    public void ARippleIsShort_AndTheGapLong_SoTheBackdropIsMostlyStill()
    {
        Assert.That(BackdropMotion.RippleMs * 5, Is.LessThan(BackdropMotion.RippleIntervalMs));
    }
}
