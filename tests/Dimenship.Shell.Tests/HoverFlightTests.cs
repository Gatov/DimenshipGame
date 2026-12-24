using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class HoverFlightTests
{
    /// <summary>One flight that uses every act: out, up to a ceiling, down and home. The shipped trip is held to the same in <c>CorridorTripTests</c>.</summary>
    private static readonly HoverLeg[] Path =
    {
        new(HoverAct.Fly, (200, 130), (450, 130), 0, 65),
        new(HoverAct.Look, (450, 130), (450, 130), 65, 80),
        new(HoverAct.Fly, (450, 130), (700, 130), 80, 145),
        new(HoverAct.Rise, (700, 130), (700, 85), 145, 170),
        new(HoverAct.Grip, (700, 85), (700, 85), 170, 185),
        new(HoverAct.Cling, (700, 85), (700, 85), 185, 825),
        new(HoverAct.Drop, (700, 85), (700, 130), 825, 850),
        new(HoverAct.Fly, (700, 130), (200, 130), 850, 1000),
    };

    private static double Degrees(double radians) => double.RadiansToDegrees(radians);

    private static IEnumerable<double> Moments(double from, double to, double step = 0.25)
    {
        for (var p = from; p <= to; p += step)
        {
            yield return p;
        }
    }

    [Test]
    public void NothingJumps_BetweenNeighbouringMoments()
    {
        var was = HoverFlight.At(Path, 0);
        foreach (var p in Moments(0.25, 1000))
        {
            var now = HoverFlight.At(Path, p);
            Assert.Multiple(() =>
            {
                Assert.That(Math.Abs(now.X - was.X), Is.LessThan(3), $"x at {p}");
                Assert.That(Math.Abs(now.Y - was.Y), Is.LessThan(3), $"y at {p}");
                Assert.That(Degrees(Math.Abs(now.Tilt - was.Tilt)), Is.LessThan(1.5), $"tilt at {p}");
                Assert.That(Degrees(Math.Abs(now.ThrusterTilt - was.ThrusterTilt)), Is.LessThan(3), $"thrusters at {p}");
                Assert.That(Math.Abs(now.Clamp - was.Clamp), Is.LessThan(0.15), $"clamp at {p}");
                Assert.That(Math.Abs(now.Thrust - was.Thrust), Is.LessThan(0.2), $"thrust at {p}");
            });
            was = now;
        }
    }

    [Test]
    public void ItLeans_WheneverItSpeedsUpOrSlows()
    {
        const double step = 2, seconds = 0.08;
        var most = 0d;
        foreach (var leg in Path.Where(l => l.Act == HoverAct.Fly))
        {
            foreach (var p in Moments(leg.Start + step, leg.End - step))
            {
                double X(double at) => HoverFlight.At(Path, at).X;
                var acceleration = (X(p + step) - (2 * X(p)) + X(p - step)) / (seconds * seconds);
                var tilt = Degrees(HoverFlight.At(Path, p).Tilt);
                most = Math.Max(most, Math.Abs(tilt));
                if (Math.Abs(acceleration) > 40)
                {
                    Assert.That(tilt * Math.Sign(acceleration), Is.GreaterThan(2), $"at {p}");
                }
            }
        }

        Assert.That(most, Is.InRange(8, HoverFlight.MaxTiltDegrees));
    }

    [Test]
    public void ItOvershootsOnce_AndEasesBack()
    {
        var xs = Moments(0, 65).Select(p => HoverFlight.At(Path, p).X).ToList();
        var peak = xs.IndexOf(xs.Max());

        Assert.That(xs[peak] - 450, Is.InRange(1, 8));
        Assert.That(xs.Take(peak + 1), Is.Ordered.Ascending);
        Assert.That(xs.Skip(peak), Is.Ordered.Descending);
        Assert.That(xs[^1], Is.EqualTo(450).Within(0.01));
    }

    [Test]
    public void TheThrustersLead_AndSwingFurther()
    {
        var poses = Moments(0, 30).Select(p => (p, Pose: HoverFlight.At(Path, p))).ToList();
        var body = poses.MaxBy(x => x.Pose.Tilt);
        var thrusters = poses.MaxBy(x => x.Pose.ThrusterTilt);

        Assert.That(thrusters.p, Is.LessThan(body.p));
        Assert.That(thrusters.Pose.ThrusterTilt, Is.GreaterThan(1.5 * body.Pose.Tilt));
    }

    [Test]
    public void FromTheGripToTheRelease_ItDoesNotMove()
    {
        var held = new HoverPose(700, 85, 0, 0, 1, 1, 0);
        foreach (var p in Moments(185, 824.75))
        {
            Assert.That(HoverFlight.At(Path, p), Is.EqualTo(held), $"at {p}");
        }
    }

    [Test]
    public void TheThrustersGoDark_OnlyOnceItIsHeld()
    {
        foreach (var p in Moments(170, 185).Where(p => HoverFlight.At(Path, p).Thrust < 1))
        {
            var pose = HoverFlight.At(Path, p);
            Assert.That(pose.Clamp, Is.EqualTo(1), $"at {p}");
            Assert.That(pose.Y, Is.EqualTo(85).Within(1.5), $"at {p}");
        }
    }

    [Test]
    public void ThrustersLight_BeforeTheClampsLetGo_AndItDropsAndCatchesItself()
    {
        Assert.That(Moments(825, 850).Select(p => HoverFlight.At(Path, p)).Any(x => x is { Clamp: 1, Thrust: > 0.99 }), Is.True);

        var lowest = Moments(825, 850).Max(p => HoverFlight.At(Path, p).Y);
        Assert.That(lowest, Is.InRange(133, 145), "it falls past its hover");
        Assert.That(HoverFlight.At(Path, 850).Y, Is.EqualTo(130).Within(0.01), "and comes back up to it");
    }

    [Test]
    public void GoingBack_ItTurnsRound()
    {
        Assert.That(HoverFlight.At(Path, 849).Heading, Is.EqualTo(1));
        Assert.That(HoverFlight.At(Path, 870).Heading, Is.EqualTo(-1).Within(0.001));
        Assert.That(Moments(0, 1000).Select(p => HoverFlight.At(Path, p).Heading), Is.All.InRange(-1, 1));
    }

    [Test]
    public void OutsideTheLegs_ItRests()
    {
        Assert.That(HoverFlight.At(Path, -5), Is.EqualTo(HoverFlight.At(Path, 0)));
        Assert.That(HoverFlight.At(Path, 1200), Is.EqualTo(HoverFlight.At(Path, 1000)));
        Assert.That(HoverFlight.At(Path, 1000).X, Is.EqualTo(200).Within(0.01));
    }

    [Test]
    public void TheDrift_IsStill_WhenHeldOrWithNoIdleTime()
    {
        Assert.That(HoverFlight.Drift(5000, 0), Is.EqualTo((0d, 0d)));
        Assert.That(HoverFlight.Drift(0, 1), Is.EqualTo((0d, 0d)));
        for (var ms = 0; ms < 60_000; ms += 50)
        {
            var (x, y) = HoverFlight.Drift(ms, 1);
            Assert.That(Math.Max(Math.Abs(x), Math.Abs(y)), Is.LessThanOrEqualTo(1.5));
        }
    }

    private static readonly Gaze[] Gazes =
    {
        new(GazeAt.East, 0), new(GazeAt.Below, 65), new(GazeAt.West, 72), new(GazeAt.East, 80),
        new(GazeAt.Door, 220), new(GazeAt.Cleaner, 305), new(GazeAt.West, 790),
    };

    private static double Eye(double p, bool alone = false)
    {
        (double, double)? cleaner = !alone && p is >= 305 and < 695 ? (1290 - ((p - 305) * 818 / 390), 200) : null;
        return HoverEye.At(Gazes, p, (700, 90), (1290, 180), cleaner);
    }

    [Test]
    public void TheEye_NeverSnaps_WhileAnybodyIsThere()
    {
        // She leaves the corridor at 695, and the gaze falls back to the door: the one jump a caller must smooth by
        // turning the eye away first, which the shipped trip does.
        foreach (var p in Moments(0.25, 694.75).Concat(Moments(695.25, 1000)))
        {
            Assert.That(Degrees(Math.Abs(Eye(p) - Eye(p - 0.25))), Is.LessThan(4), $"at {p}");
        }
    }

    [Test]
    public void TheEye_LooksStraightAtHer_OnceItHasTurned()
    {
        var x = 1290 - ((500 - 305) * 818 / 390d);
        Assert.That(Degrees(Eye(500)), Is.EqualTo(Degrees(Math.Atan2(200 - 90, x - 700))).Within(0.1));
    }

    [Test]
    public void WithNobodyThere_AGazeAtHer_IsTheDoor() =>
        Assert.That(Eye(500, alone: true), Is.EqualTo(Math.Atan2(180 - 90, 1290 - 700)).Within(0.001));

    [Test]
    public void TheEye_StaysOnTheDome() =>
        Assert.That(Moments(0, 1000).Select(p => Eye(p)), Is.All.InRange(0, Math.PI));
}
