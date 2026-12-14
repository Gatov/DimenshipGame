using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class StageMarksTests
{
    private const double Tolerance = 1e-9;

    [Test]
    public void Heading_IsTheScreenAngle_WithYDown()
    {
        Assert.That(StageMarks.Heading((0, 0), (10, 0)), Is.EqualTo(0d).Within(Tolerance));
        Assert.That(StageMarks.Heading((0, 0), (0, 10)), Is.EqualTo(Math.PI / 2).Within(Tolerance));
        Assert.That(StageMarks.Heading((0, 0), (0, -10)), Is.EqualTo(-Math.PI / 2).Within(Tolerance));
    }

    [Test]
    public void Turn_HoldsItsEnds()
    {
        Assert.That(StageMarks.Turn(0.3, 1.2, 0), Is.EqualTo(0.3).Within(Tolerance));
        Assert.That(StageMarks.Turn(0.3, 1.2, 1000), Is.EqualTo(1.2).Within(Tolerance));
    }

    [Test]
    public void Turn_GoesTheShorterWay_AcrossTheSeam()
    {
        var from = Deg(170);
        var to = Deg(-170);

        var half = StageMarks.Turn(from, to, 500);

        Assert.That(Math.Abs(Math.Cos(half) - Math.Cos(Math.PI)), Is.LessThan(1e-9));
        Assert.That(Math.Sin(half), Is.EqualTo(0d).Within(1e-9));
    }

    [TestCase(0d)]
    [TestCase(90d)]
    [TestCase(180d)]
    [TestCase(-135d)]
    public void Turn_AHalfTurn_GoesCounterClockwiseOnScreen(double fromDegrees)
    {
        var from = Deg(fromDegrees);
        var to = from + Math.PI;

        var quarter = StageMarks.Turn(from, to, 500);

        // On a y-down screen counter-clockwise is a falling angle: facing right, it turns up first.
        Assert.That(Math.Cos(quarter), Is.EqualTo(Math.Cos(from - (Math.PI / 2))).Within(1e-9));
        Assert.That(Math.Sin(quarter), Is.EqualTo(Math.Sin(from - (Math.PI / 2))).Within(1e-9));
    }

    [Test]
    public void Toward_IsThePointAtADistanceAlongTheLine()
    {
        var (x, y) = StageMarks.Toward((0, 0), (30, 40), 25f);

        Assert.That(x, Is.EqualTo(15f).Within(1e-4));
        Assert.That(y, Is.EqualTo(20f).Within(1e-4));
    }

    [Test]
    public void Toward_ThePlaceItself_StaysPut()
    {
        Assert.That(StageMarks.Toward((7, 9), (7, 9), 25f), Is.EqualTo((7f, 9f)));
    }

    [Test]
    public void SpallSources_FanAcrossTheRocksFaceTowardTheStandOff()
    {
        var sources = StageMarks.SpallSources((0, 0), (100, 0), 40f);

        Assert.That(sources, Has.Count.EqualTo(StageMarks.SpallSourceCount));
        foreach (var (x, y) in sources)
        {
            Assert.That(Math.Sqrt((x * x) + (y * y)), Is.EqualTo(40d).Within(1e-3));
            Assert.That(x, Is.GreaterThan(0f), "every source is on the face toward the stand-off");
        }
    }

    [Test]
    public void SpallDot_RunsFromItsSourceToTheNose_ByItsStaggeredOffset()
    {
        (float, float) source = (0f, 0f), nose = (100f, 0f);

        Assert.That(StageMarks.SpallDot(source, nose, 0, 0).X, Is.EqualTo(0f).Within(1e-4));
        Assert.That(StageMarks.SpallDot(source, nose, 0, 500).X, Is.EqualTo(50f).Within(1e-4));
        Assert.That(StageMarks.SpallDot(source, nose, 2, 0).X, Is.EqualTo(16.6f).Within(1e-4));
        Assert.That(StageMarks.SpallDot(source, nose, 2, 900).X, Is.EqualTo(6.6f).Within(1e-4), "it wraps back to the rock");
    }

    [Test]
    public void SpallDot_IsAFunctionOfTheMomentOnly()
    {
        (float, float) source = (3f, 4f), nose = (90f, -20f);

        Assert.That(StageMarks.SpallDot(source, nose, 5, 377), Is.EqualTo(StageMarks.SpallDot(source, nose, 5, 377)));
    }

    [TestCase(0, false)]
    [TestCase(6, false)]
    [TestCase(7, true)]
    [TestCase(20, true)]
    [TestCase(21, false)]
    [TestCase(27, false)]
    [TestCase(28, true)]
    public void BeamOn_IsOffOneStepInThree(int permille, bool on)
    {
        Assert.That(StageMarks.BeamOn(permille), Is.EqualTo(on));
    }

    private static double Deg(double degrees) => degrees * Math.PI / 180d;

    [TestCase(0, 1000)]
    [TestCase(4, 1000)]
    [TestCase(5, 760)]
    [TestCase(10, 880)]
    [TestCase(15, 1000)]
    public void FlamePermille_FlickersThroughThreeLengths_ByTheMoment(int permille, int length)
    {
        Assert.That(StageMarks.FlamePermille(permille), Is.EqualTo(length));
    }
}

