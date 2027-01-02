using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.State;

/// <summary>
/// The bars a facility's card draws its last ten minutes as (<c>2027-01-02-busyness-chart-on-buildings-design.md</c>, Decisions 2 and 5):
/// <see cref="UtilizationWindow.WorkedPermille"/>, asked of a ring filled by hand, so that each test is about the ring's own
/// arithmetic and not about what some facility happened to do.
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

    [Test]
    public void ABar_IsTheShareOfItsBucketWorked_OldestFirst()
    {
        var window = Filled(
            UtilizationWindow.Empty(),
            (UtilizationCategory.Working, 14),
            (UtilizationCategory.MissingMaterial, 6),
            (UtilizationCategory.SwitchingOver, 10));

        Assert.That(window.WorkedPermille(), Is.EqualTo(new[] { 1000, 400, 0 }));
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

        Assert.That(window.WorkedPermille(), Is.EqualTo(new[] { 0, 750 }));
    }

    [Test]
    public void AYoungRing_HasABarOnlyForEachBucketThatHoldsTicks()
    {
        Assert.That(UtilizationWindow.Empty().WorkedPermille(), Is.Empty);
        Assert.That(Filled(UtilizationWindow.Empty(), (UtilizationCategory.Working, 1)).WorkedPermille(), Is.EqualTo(new[] { 1000 }));
        Assert.That(Filled(UtilizationWindow.Empty(), (UtilizationCategory.Idle, 25)).WorkedPermille(), Is.EqualTo(new[] { 0, 0, 0 }));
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
        Assert.That(window.WorkedPermille(), Is.EqualTo(new[] { 1000, 1000, 0, 0 }));
    }

    [Test]
    public void TheBars_AddUpToTheWorkingShare_OnceTheRingHasWrapped()
    {
        // The card's chart and the inspector's WORKING share are two readings of one ring, and this is what keeps
        // them so. 730 ticks end on a full bucket, so every bar is of ten ticks and a bar's hundred permille is a tick.
        var window = UtilizationWindow.Empty();
        for (var tick = 0; tick < 730; tick++)
        {
            window.Record(tick % 7 < 3 ? UtilizationCategory.Working : UtilizationCategory.WaitingForDelivery);
        }

        var bars = window.WorkedPermille();

        Assert.That(bars, Has.Length.EqualTo(60));
        Assert.That(window.Measured, Is.EqualTo(600));
        Assert.That(bars.Sum() / 100, Is.EqualTo(window.Total(UtilizationCategory.Working)));
    }
}
