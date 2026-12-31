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

    private static readonly (float X, float Y) Rock = (400f, 150f), Mouth = (380f, 150f);

    private static float FromRock((float X, float Y) at) =>
        MathF.Sqrt(((at.X - Rock.X) * (at.X - Rock.X)) + ((at.Y - Rock.Y) * (at.Y - Rock.Y)));

    [Test]
    public void TheHotSpot_WandersTheFaceTheMinerCuts_JustInsideTheOutline()
    {
        var spots = Enumerable.Range(0, 200).Select(i => StageMarks.HotSpot(Rock, 14f, Mouth, i / 10f, bay: 1)).ToList();

        Assert.That(spots.Select(FromRock), Is.All.InRange(11f, 14f));
        Assert.That(spots.Select(s => s.X), Is.All.LessThan(Rock.X), "always on the miner's side");
        Assert.That(spots.Max(s => s.Y) - spots.Min(s => s.Y), Is.GreaterThan(4f), "and never at rest on one point");
        Assert.That(StageMarks.HotSpot(Rock, 14f, Mouth, 7.3f, 0), Is.EqualTo(StageMarks.HotSpot(Rock, 14f, Mouth, 7.3f, 0)));
    }

    [Test]
    public void TheFieldCurves_RunFromTheMouthToTheRocksFace()
    {
        for (var i = 0; i < StageMarks.FieldCurveCount; i++)
        {
            var (from, _, to) = StageMarks.FieldCurve(i, Rock, 14f, Mouth);
            Assert.That(MathF.Abs(from.X - Mouth.X), Is.LessThan(2f));
            Assert.That(FromRock(to), Is.EqualTo(14f).Within(1e-3));
        }
    }

    [Test]
    public void TheLaser_IsLitOverTheCutsFirstTick()
    {
        Assert.That(StageMarks.Ram(0f), Is.Zero);
        Assert.That(StageMarks.Ram(0.6f), Is.EqualTo(0.5f).Within(1e-3));
        Assert.That(StageMarks.Ram(5f), Is.EqualTo(1f));
    }

    private static readonly StageBox Under = new(0, 20, 30, 10), Over = new(0, -30, 30, 10), Room = new(-100, -100, 200, 200);

    [Test]
    public void AReading_StandsAtItsFirstPlace_WhileNothingIsInItsWay() =>
        Assert.That(StageMarks.FirstClear([Under, Over], [new StageBox(100, 20, 10, 10)], Room), Is.Zero);

    /// <summary>Two miners stand a bot's width apart at a rock, so the place under it is often another miner's.</summary>
    [Test]
    public void AReading_GivesWayToWhatStandsThere() =>
        Assert.That(StageMarks.FirstClear([Under, Over], [new StageBox(10, 25, 10, 10)], Room), Is.EqualTo(1));

    /// <summary>
    /// The strips are the top and the bottom of the room, and the feed's edges its sides: a weight cut at the edge, "4,059 k",
    /// is a wrong number and not a short one.
    /// </summary>
    [Test]
    public void AReading_IsNeverPutPastAnEdge() => Assert.Multiple(() =>
    {
        Assert.That(StageMarks.FirstClear([Under, Over], [], new StageBox(-100, -100, 200, 125)), Is.EqualTo(1), "the bottom");
        Assert.That(StageMarks.FirstClear([Over, Under], [], new StageBox(-100, -25, 200, 125)), Is.EqualTo(1), "the top");
        Assert.That(StageMarks.FirstClear([Under, new StageBox(-40, 0, 30, 10)], [], new StageBox(-100, -100, 125, 200)), Is.EqualTo(1), "the right");
        Assert.That(StageMarks.FirstClear([Under, new StageBox(40, 0, 30, 10)], [], new StageBox(5, -100, 95, 200)), Is.EqualTo(1), "the left");
    });

    [Test]
    public void AReadingWithNoClearPlace_HasNone() => Assert.Multiple(() =>
    {
        Assert.That(StageMarks.FirstClear([Under, Over], [Under, Over], Room), Is.EqualTo(-1));
        Assert.That(StageMarks.FirstClear([Under, Over], [], new StageBox(-100, -25, 200, 50)), Is.EqualTo(-1));
    });

    private static int[] Weights((long Left, StageBox[] Places)[] rocks, params StageBox[] taken)
    {
        var placed = new int[rocks.Length];
        StageMarks.PlaceWeights(rocks, taken, Room, placed);
        return placed;
    }

    /// <summary>In a wide frame two rocks' numbers want one place, and the rock with the most in it is the one worth reading of.</summary>
    [Test]
    public void OfTwoWeightsForOnePlace_TheHeavierRockKeepsItsNumber() =>
        Assert.That(Weights([(100, [Under]), (900, [Under])]), Is.EqualTo(new[] { -1, 0 }));

    [Test]
    public void ALighterRock_TakesItsNextPlace_BeforeItGoesWithout() =>
        Assert.That(Weights([(100, [Under, Over]), (900, [Under])]), Is.EqualTo(new[] { 1, 0 }));

    [Test]
    public void TwoAlike_AreTakenInTheirOrder() =>
        Assert.That(Weights([(500, [Under]), (500, [Under])]), Is.EqualTo(new[] { 0, -1 }));

    [Test]
    public void AWeight_KeepsClearOfABotAndInsideTheRoom() =>
        Assert.That(Weights([(500, [Under, new StageBox(90, 0, 30, 10), Over])], new StageBox(10, 25, 10, 10)), Is.EqualTo(new[] { 2 }));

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

