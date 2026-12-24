using NUnit.Framework;

namespace Dimenship.Shell.Tests;

/// <summary>When a trip's rocks come in behind the scan ring, and when they are simply there (Review Focus 4 of the plan).</summary>
public class FieldRevealTests
{
    private static FieldReveal Bound(bool arrived)
    {
        var reveal = new FieldReveal();
        reveal.Present(arrived, 0, follows: false);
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

    /// <summary>
    /// A moment is watched while it follows from the last one drawn. A scrub past the arrival is no arrival, and nor is one far
    /// ahead while the ring is out, or a console hidden in that second and opened again much later: the ring would go on
    /// over a field found long ago.
    /// </summary>
    [Test]
    public void AJump_WatchesNoArrival_AndEndsTheRingOfOne()
    {
        Assert.That(After(0, 0), Is.EqualTo(400), "the arrival itself");
        Assert.That(After(0, 3_000), Is.EqualTo(400), "the longest frame there is, at x30");
        Assert.That(After(0, 40_000), Is.EqualTo(1000), "a scrub into the work");
        Assert.That(After(4_000, 7_000), Is.EqualTo(400), "the ring's second goes on");
        Assert.That(After(4_000, 44_000), Is.EqualTo(1000), "a scrub on from the ring");
        Assert.That(After(44_000, 1_000), Is.EqualTo(1000), "and one back into where it was");
        Assert.That(After(0, 0, follows: false), Is.EqualTo(1000), "a still, which follows nothing");

        // How far the ring has got with 400 ms of it shown at one moment and the next one then presented.
        static int After(long from, long to, bool follows = true)
        {
            var reveal = Bound(arrived: false);
            reveal.Present(arrived: from > 0, from, follows: true);
            reveal.Step(arrived: false, 0, still: false);
            reveal.Step(arrived: true, 400, still: false);
            reveal.Present(arrived: true, to, follows);
            Assert.That(reveal.RingAlpha, reveal.Permille == 1000 ? Is.Zero : Is.GreaterThan(0f));
            return reveal.Permille;
        }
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
