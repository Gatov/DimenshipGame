using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class CleanerGaitTests
{
    private const int West = -1;

    private static readonly WalkLeg[] Walk =
    {
        new((1290, 240), (700, 240), 305, 550),
        new((700, 240), (700, 240), 550, 600),
        new((700, 240), (472, 240), 600, 695),
    };

    private static IEnumerable<double> Moments(double from, double to, double step = 0.1)
    {
        for (var p = from; p < to; p += step)
        {
            yield return p;
        }
    }

    private static ((double X, double Y) Near, (double X, double Y) Far) Feet(double p)
    {
        var pose = CleanerGait.At(Walk, p)!.Value;
        return (CleanerGait.Foot(pose, pose.Near, West), CleanerGait.Foot(pose, pose.Far, West));
    }

    [Test]
    public void TheStandingFoot_DoesNotSlide()
    {
        foreach (var (from, to) in new[] { (305d, 550d), (600d, 695d) })
        {
            foreach (var p in Moments(from + 0.1, to))
            {
                var (was, now) = (Feet(p - 0.1), Feet(p));
                if (now.Near.Y > now.Far.Y + 0.3 && was.Near.Y > was.Far.Y + 0.3)
                {
                    Assert.That(Math.Abs(now.Near.X - was.Near.X), Is.LessThan(0.15), $"near foot at {p}");
                }

                if (now.Far.Y > now.Near.Y + 0.3 && was.Far.Y > was.Near.Y + 0.3)
                {
                    Assert.That(Math.Abs(now.Far.X - was.Far.X), Is.LessThan(0.15), $"far foot at {p}");
                }
            }
        }
    }

    [Test]
    public void HerFeet_NeverGoThroughTheFloor_AndOneIsAlwaysOnIt()
    {
        foreach (var p in Moments(305, 695))
        {
            var (near, far) = Feet(p);
            Assert.That(Math.Max(near.Y, far.Y), Is.EqualTo(240).Within(0.1), $"at {p}");
        }
    }

    [Test]
    public void SheStandsOnBothFeet_WhenSheStops()
    {
        var (near, far) = Feet(575);
        Assert.That((near.Y, far.Y), Is.EqualTo((240d, 240d)).Within(0.1));
        Assert.That(near.X, Is.EqualTo(far.X).Within(3));
        Assert.That(CleanerGait.At(Walk, 575)!.Value.X, Is.EqualTo(700));
    }

    [Test]
    public void SheIsInTheCorridor_OnlyWhileSheWalks()
    {
        Assert.That(CleanerGait.At(Walk, 304.9), Is.Null);
        Assert.That(CleanerGait.At(Walk, 695), Is.Null);
        Assert.That(CleanerGait.At(Walk, 305)!.Value.X, Is.EqualTo(1290));
    }

    [Test]
    public void SheNeverJumps()
    {
        foreach (var p in Moments(305.1, 695))
        {
            Assert.That(Math.Abs(CleanerGait.At(Walk, p)!.Value.X - CleanerGait.At(Walk, p - 0.1)!.Value.X), Is.LessThan(0.5), $"at {p}");
        }
    }

    [Test]
    public void TheCartsWheels_TurnAsFarAsSheGoes()
    {
        var turned = CleanerGait.At(Walk, 575)!.Value.Wheel - CleanerGait.At(Walk, 305)!.Value.Wheel;
        Assert.That(turned * CleanerGait.WheelRadius, Is.EqualTo(590).Within(0.1));
    }
}
