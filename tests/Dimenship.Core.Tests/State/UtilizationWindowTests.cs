using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.State;

/// <summary>
/// The bars a facility's card draws its last ten minutes as (<c>2027-01-02-busyness-chart-on-buildings-design.md</c>, Decisions 2 and 5,
/// and <c>2027-01-02-changeovers-on-the-busyness-chart-design.md</c>, Decision 1): <see cref="UtilizationWindow.Bars"/>, asked of a ring
/// filled by hand, so that each test is about the ring's own arithmetic and not about what some facility happened to do.
/// </summary>
public class UtilizationWindowTests
{
    private static UtilizationWindow Filled(UtilizationWindow window, params (UtilizationCategory Category, int Ticks)[] spans)
    {
        foreach (var (category, ticks) in spans)
        {
            for (var i = 0; i < ticks; i++)
            {
                window.Record(category);
            }
        }

        return window;
    }

    /// <summary>Bars of work and no changeover, for the tests that are about the work alone.</summary>
    private static WorkBar[] Worked(params int[] permille) => permille.Select(worked => new WorkBar(worked, 0)).ToArray();

    [Test]
    public void ABar_IsTheSharesOfItsBucketWorkedAndSpentChangingOver_OldestFirst()
    {
        var window = Filled(
            UtilizationWindow.Empty(),
            (UtilizationCategory.Working, 14),
            (UtilizationCategory.MissingMaterial, 6),
            (UtilizationCategory.SwitchingOver, 13),
            (UtilizationCategory.Working, 7));

        Assert.That(
            window.Bars(),
            Is.EqualTo(new[] { new WorkBar(1000, 0), new WorkBar(400, 0), new WorkBar(0, 1000), new WorkBar(700, 300) }));
    }

    [Test]
    public void OnlyAChangeover_IsMarkedOnABar_AndEveryOtherStopIsFloor()
    {
        // Ten ticks of each. A category added to the enum is on no bar until somebody decides that it is.
        foreach (var category in Enum.GetValues<UtilizationCategory>())
        {
            var bar = Filled(UtilizationWindow.Empty(), (category, 10)).Bars().Single();

            Assert.That(bar.Worked, Is.EqualTo(category == UtilizationCategory.Working ? 1000 : 0), $"{category}");
            Assert.That(bar.ChangingOver, Is.EqualTo(category == UtilizationCategory.SwitchingOver ? 1000 : 0), $"{category}");
        }
    }

    [Test]
    public void ABarsTwoShares_NeverPassTheWhole_HoweverItsTicksFall()
    {
        // Each share is rounded down by itself, so a bar drawn as one on the other cannot stand out of its chart.
        for (var worked = 0; worked <= 10; worked++)
        {
            for (var changing = 0; worked + changing <= 10; changing++)
            {
                var bars = Filled(
                    UtilizationWindow.Empty(),
                    (UtilizationCategory.Working, worked),
                    (UtilizationCategory.SwitchingOver, changing)).Bars();

                Assert.That(bars.Sum(b => b.Worked + b.ChangingOver), Is.LessThanOrEqualTo(1000), $"{worked} and {changing}");
            }
        }
    }

    [Test]
    public void TheNewestBar_IsTheShareOfTheTicksItHasSoFar()
    {
        // Three ticks worked of the four the bucket holds. Against the bucket's full ten it would read 300, and a
        // facility that never stops would be drawn with a short last bar nine ticks in ten.
        var window = Filled(
            UtilizationWindow.Empty(),
            (UtilizationCategory.Idle, 10),
            (UtilizationCategory.Working, 3),
            (UtilizationCategory.Idle, 1));

        Assert.That(window.Bars(), Is.EqualTo(Worked(0, 750)));
    }

    [Test]
    public void AYoungRing_HasABarOnlyForEachBucketThatHoldsTicks()
    {
        Assert.That(UtilizationWindow.Empty().Bars(), Is.Empty);
        Assert.That(Filled(UtilizationWindow.Empty(), (UtilizationCategory.Working, 1)).Bars(), Is.EqualTo(Worked(1000)));
        Assert.That(Filled(UtilizationWindow.Empty(), (UtilizationCategory.Idle, 25)).Bars(), Is.EqualTo(Worked(0, 0, 0)));
    }

    [Test]
    public void AWrappedRing_StartsAtTheBucketAfterTheHead()
    {
        // Four buckets. Forty ticks of work fill them, and fifteen idle ones then take the two oldest, so the ring's own
        // order is idle, idle, worked, worked, and the order of time is the other way about.
        var window = Filled(
            UtilizationWindow.Empty(windowTicks: 40, bucketTicks: 10),
            (UtilizationCategory.Working, 40),
            (UtilizationCategory.Idle, 15));

        Assert.That(window.Head, Is.EqualTo(1));
        Assert.That(window.Bars(), Is.EqualTo(Worked(1000, 1000, 0, 0)));
    }

    [Test]
    public void TheBars_AddUpToTheWorkingAndChangingOverShares_OnceTheRingHasWrapped()
    {
        // The card's chart and the inspector's TIME shares are two readings of one ring, and this is what keeps
        // them so. 730 ticks end on a full bucket, so every bar is of ten ticks and a bar's hundred permille is a tick.
        var window = UtilizationWindow.Empty();
        for (var tick = 0; tick < 730; tick++)
        {
            window.Record((tick % 7) switch
            {
                < 3 => UtilizationCategory.Working,
                < 5 => UtilizationCategory.SwitchingOver,
                _ => UtilizationCategory.WaitingForDelivery,
            });
        }

        var bars = window.Bars();

        Assert.That(bars, Has.Length.EqualTo(60));
        Assert.That(window.Measured, Is.EqualTo(600));
        Assert.That(bars.Sum(b => b.Worked) / 100, Is.EqualTo(window.Total(UtilizationCategory.Working)));
        Assert.That(bars.Sum(b => b.ChangingOver) / 100, Is.EqualTo(window.Total(UtilizationCategory.SwitchingOver)));
    }
}
