using NUnit.Framework;

namespace Dimenship.Shell.Tests;

/// <summary>How a feed's picture comes to the frame it was given: over frame time, all of it together, and at once when nobody watched it get there.</summary>
public class FrameEaseTests
{
    private static readonly (int X, int Y, int Width, int Height) Small = (0, 0, 800, 200), Large = (100, -50, 1200, 300);

    [TestCase(1000, 320)]
    [TestCase(200, 320)]
    [TestCase(33, 52.8)]
    [TestCase(0, 320)]
    public void TheHalfLife_IsTheLesserOfItsOwnAndOnePointSixTicks(int msPerTick, double ms) =>
        Assert.That(FrameEase.HalfLife(msPerTick), Is.EqualTo(ms).Within(0.01));

    [Test]
    public void AfterOneHalfLife_ItIsHalfWayThere_InPlaceAndInSize()
    {
        var ease = From(Small);
        ease.Step(Large, 320, 200);
        var at = ease.At!.Value;

        Assert.That(at.Height, Is.EqualTo(250).Within(0.01));
        Assert.That(at.Width, Is.EqualTo(1000).Within(0.01), "the goal's shape throughout");
        Assert.That(at.X + (at.Width / 2), Is.EqualTo(550).Within(0.01));
        Assert.That(at.Y + (at.Height / 2), Is.EqualTo(100).Within(0.01));
        Assert.That(ease.Settled, Is.False);
    }

    [Test]
    public void OneLongStep_AndManyShortOnes_ComeToTheSamePlace()
    {
        var (once, often) = (From(Small), From(Small));
        once.Step(Large, 320, 1000);
        for (var i = 0; i < 20; i++)
        {
            often.Step(Large, 16, 1000);
        }

        Assert.That(often.At!.Value.X, Is.EqualTo(once.At!.Value.X).Within(0.01));
        Assert.That(often.At!.Value.Y, Is.EqualTo(once.At!.Value.Y).Within(0.01));
        Assert.That(often.At!.Value.Height, Is.EqualTo(once.At!.Value.Height).Within(0.01));
    }

    /// <summary>A game paused as the craft arrives moves no tick, and the picture must not be left half way.</summary>
    [TestCase(1000)]
    [TestCase(0)]
    public void ItArrivesExactly_AndSettles_WhateverTheTicksDo(int msPerTick)
    {
        var ease = From(Small);
        for (var ms = 0; ms < 5000; ms += 16)
        {
            ease.Step(Large, 16, msPerTick);
        }

        Assert.That(ease.At, Is.EqualTo(new FrameView(100, -50, 1200, 300)));
        Assert.That(ease.Settled);
    }

    [Test]
    public void TheFirstStep_AndACut_AreThereAtOnce()
    {
        var ease = new FrameEase();
        Assert.That(ease.At, Is.Null);

        ease.Step(Small, 16, 200);
        Assert.That(ease.At, Is.EqualTo(new FrameView(0, 0, 800, 200)));
        Assert.That(ease.Settled);

        ease.Step(Large, 16, 200);
        ease.Cut(Small);
        Assert.That(ease.At, Is.EqualTo(new FrameView(0, 0, 800, 200)));
        Assert.That(ease.Settled);
    }

    [Test]
    public void AStepOfNoTime_MovesNothing()
    {
        var ease = From(Small);
        ease.Step(Large, 0, 200);

        Assert.That(ease.At, Is.EqualTo(new FrameView(0, 0, 800, 200)));
        Assert.That(ease.Settled, Is.False);
    }

    [TestCase(0, 5_000, false)]
    [TestCase(0, 5_001, true)]
    [TestCase(9_000, 3_000, true)]
    public void AMomentMoreThanFiveTicksOff_IsAJump(long from, long to, bool jump) => Assert.That(FieldReveal.IsJump(from, to), Is.EqualTo(jump));

    private static FrameEase From((int X, int Y, int Width, int Height) window)
    {
        var ease = new FrameEase();
        ease.Cut(window);
        return ease;
    }
}
