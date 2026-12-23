using NUnit.Framework;

namespace Dimenship.Shell.Tests;

/// <summary>When a trip's rocks come in behind the scan ring, and when they are simply there (Review Focus 4 of the plan).</summary>
public class FieldRevealTests
{
    private static FieldReveal Bound(bool arrived)
    {
        var reveal = new FieldReveal();
        reveal.Bind(arrived);
        return reveal;
    }

    [Test]
    public void AnArrivalThatIsWatched_TakesASecondOfFrameTime()
    {
        var reveal = Bound(arrived: false);
        reveal.Step(arrived: false, 5_000, still: false);
        Assert.That(reveal.Permille, Is.Zero, "time before the arrival counts for nothing");

        reveal.Step(arrived: true, 250, still: false);
        Assert.That(reveal.Permille, Is.EqualTo(250));
        reveal.Step(arrived: true, 500, still: false);
        Assert.That(reveal.Permille, Is.EqualTo(750));
        reveal.Step(arrived: true, 500, still: false);
        Assert.That(reveal.Permille, Is.EqualTo(1000));
    }

    [Test]
    public void ATripBoundAfterItsArrival_IsThereAtOnce()
    {
        var reveal = Bound(arrived: true);
        Assert.That(reveal.Permille, Is.EqualTo(1000));

        reveal.Step(arrived: true, 16, still: false);
        Assert.That(reveal.Permille, Is.EqualTo(1000));
    }

    /// <summary>A scrub that lands in the work is no arrival: the scene binds again there, which it knows by how far into the work it landed.</summary>
    [Test]
    public void AScrubPastTheArrival_WatchesNone()
    {
        Assert.That(FieldReveal.IsWatched(0), Is.True, "the arrival itself");
        Assert.That(FieldReveal.IsWatched(3_000), Is.True, "the longest frame there is, at x30");
        Assert.That(FieldReveal.IsWatched(40_000), Is.False);

        var reveal = Bound(arrived: false);
        reveal.Step(arrived: false, 16, still: false);
        reveal.Bind(arrived: true);
        Assert.That(reveal.Permille, Is.EqualTo(1000));
    }

    [Test]
    public void UnderReduceMotion_TheRocksAreThereAtOnce()
    {
        var reveal = Bound(arrived: false);
        reveal.Step(arrived: false, 16, still: true);
        Assert.That(reveal.Permille, Is.Zero, "but not before the craft is");

        reveal.Step(arrived: true, 16, still: true);
        Assert.That(reveal.Permille, Is.EqualTo(1000));
    }

    [Test]
    public void ScrubbedBackBeforeIt_TheFieldIsUnseen_AndTheNextArrivalIsWatchedAgain()
    {
        var reveal = Bound(arrived: true);
        reveal.Step(arrived: false, 16, still: false);
        Assert.That(reveal.Permille, Is.Zero);

        reveal.Step(arrived: true, 100, still: false);
        Assert.That(reveal.Permille, Is.EqualTo(100));
    }

    /// <summary>The ring passes the near rock before the far one, no rock is lit ahead of it, and at the end it has passed them all.</summary>
    [Test]
    public void ARock_FadesInAsTheRingPassesIt()
    {
        const float near = 140f, far = 520f;
        var reveal = Bound(arrived: false);
        for (var ms = 0; ms < 1000; ms += 10)
        {
            reveal.Step(arrived: true, 10, still: false);
            Assert.That(reveal.Shown(near, far), Is.GreaterThanOrEqualTo(reveal.Shown(far, far)));
            if (reveal.Radius(far) <= near)
                Assert.That(reveal.Shown(near, far), Is.Zero);
        }

        Assert.That(reveal.Shown(near, far), Is.EqualTo(1f));
        Assert.That(reveal.Shown(far, far), Is.EqualTo(1f));
        Assert.That(reveal.RingAlpha, Is.Zero, "and the ring is gone");
    }
}
