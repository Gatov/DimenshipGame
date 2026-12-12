using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class StrokeTraceTests
{
    private const float Tolerance = 0.001f;

    private static SvgStroke Line(float x0, float y0, float x1, float y1, float width = 2f) =>
        new(new (float X, float Y)[] { (x0, y0), (x1, y1) }, width);

    private static SvgDrawing Of(params SvgStroke[] strokes) => new((100, 100), strokes);

    private static float DrawnLength(TraceFrame frame) =>
        StrokeTrace.Length(new SvgDrawing((100, 100), frame.Drawn));

    private static void AssertPoints(IReadOnlyList<(float X, float Y)> actual, params (float X, float Y)[] expected)
    {
        Assert.That(actual.Count, Is.EqualTo(expected.Length));
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.That(actual[i].X, Is.EqualTo(expected[i].X).Within(Tolerance), $"x of point {i}");
            Assert.That(actual[i].Y, Is.EqualTo(expected[i].Y).Within(Tolerance), $"y of point {i}");
        }
    }

    [Test]
    public void Length_IsTheSumOfEverySegmentOfEveryStroke()
    {
        var corner = new SvgStroke(new (float X, float Y)[] { (0, 0), (3, 0), (3, 4) }, 1f);
        Assert.That(StrokeTrace.Length(Of(corner, Line(0, 0, 10, 0))), Is.EqualTo(17f).Within(Tolerance));
    }

    [Test]
    public void AtZero_NothingIsDrawn_AndThereIsNoHead()
    {
        var frame = StrokeTrace.At(Of(Line(0, 0, 10, 0), Line(0, 5, 10, 5)), 0);

        Assert.That(frame.Drawn, Is.Empty);
        Assert.That(frame.Head, Is.Null);
    }

    [Test]
    public void AtAThousand_EveryStrokeIsDrawnWhole_AndThereIsNoHead()
    {
        var drawing = Of(Line(0, 0, 10, 0), Line(0, 5, 10, 5), Line(1, 1, 2, 9));

        var frame = StrokeTrace.At(drawing, 1000);

        Assert.That(frame.Drawn, Is.EqualTo(drawing.Strokes));
        Assert.That(frame.Head, Is.Null);
    }

    [Test]
    public void APartialStroke_EndsOnItsHead_PartWayAlongItsSegment()
    {
        var frame = StrokeTrace.At(Of(Line(0, 0, 10, 0, 3f)), 250);

        Assert.That(frame.Drawn, Has.Count.EqualTo(1));
        AssertPoints(frame.Drawn[0].Points, (0, 0), (2.5f, 0));
        Assert.That(frame.Drawn[0].Width, Is.EqualTo(3f), "the partial stroke keeps the original's width");
        Assert.That(frame.Head, Is.Not.Null);
        Assert.That(frame.Head!.Value.X, Is.EqualTo(2.5f).Within(Tolerance));
        Assert.That(frame.Head!.Value.Y, Is.EqualTo(0f).Within(Tolerance));
    }

    [Test]
    public void APartialStroke_StopsInsideTheSegmentItReaches_AndKeepsTheCornersBefore()
    {
        // 3 + 4 = 7 long; at 500 the trace has covered 3.5, which is 0.5 up the second segment.
        var corner = new SvgStroke(new (float X, float Y)[] { (0, 0), (3, 0), (3, 4) }, 1f);

        var frame = StrokeTrace.At(Of(corner), 500);

        AssertPoints(frame.Drawn[0].Points, (0, 0), (3, 0), (3, 0.5f));
        Assert.That(frame.Head!.Value.Y, Is.EqualTo(0.5f).Within(Tolerance));
    }

    [Test]
    public void Halfway_OverTwoEqualStrokes_DrawsTheFirstWhole()
    {
        var first = Line(0, 0, 10, 0);
        var frame = StrokeTrace.At(Of(first, Line(0, 5, 10, 5)), 500);

        Assert.That(frame.Drawn, Has.Count.EqualTo(1));
        Assert.That(frame.Drawn[0], Is.SameAs(first));
        Assert.That(frame.Head, Is.EqualTo((10f, 0f)), "on the boundary the head rests at the end of the stroke just finished");
    }

    [Test]
    public void ALongStroke_TakesLongerThanAShortOne_ByTheLengthOfEach()
    {
        // 90 long, then 10 long: a tenth of the way is only a ninth of the first stroke.
        var frame = StrokeTrace.At(Of(Line(0, 0, 90, 0), Line(0, 5, 10, 5)), 100);

        Assert.That(frame.Drawn, Has.Count.EqualTo(1));
        AssertPoints(frame.Drawn[0].Points, (0, 0), (10, 0));
    }

    [Test]
    public void TheDrawnLength_NeverShrinks_AsThePermilleRises()
    {
        var corner = new SvgStroke(new (float X, float Y)[] { (0, 0), (30, 0), (30, 40) }, 1f);
        var drawing = Of(Line(0, 0, 10, 0), corner, Line(5, 5, 5, 55));
        var last = -1f;

        for (var permille = 0; permille <= 1000; permille += 7)
        {
            var length = DrawnLength(StrokeTrace.At(drawing, permille));
            Assert.That(length, Is.GreaterThanOrEqualTo(last - Tolerance), $"at {permille}");
            last = length;
        }

        Assert.That(DrawnLength(StrokeTrace.At(drawing, 1000)), Is.EqualTo(StrokeTrace.Length(drawing)).Within(Tolerance));
    }

    [Test]
    public void TheDrawnLength_IsTheShareOfTheWhole_ThePermilleNames()
    {
        var drawing = Of(Line(0, 0, 10, 0), Line(0, 5, 30, 5), Line(5, 5, 5, 65));

        foreach (var permille in new[] { 1, 137, 333, 500, 641, 999 })
        {
            var expected = StrokeTrace.Length(drawing) * permille / 1000f;
            Assert.That(DrawnLength(StrokeTrace.At(drawing, permille)), Is.EqualTo(expected).Within(0.01f), $"at {permille}");
        }
    }

    [Test]
    public void OutOfRange_IsClamped()
    {
        var drawing = Of(Line(0, 0, 10, 0), Line(0, 5, 10, 5));

        var below = StrokeTrace.At(drawing, -5);
        Assert.That(below.Drawn, Is.Empty);
        Assert.That(below.Head, Is.Null);

        var above = StrokeTrace.At(drawing, 1200);
        Assert.That(above.Drawn, Is.EqualTo(drawing.Strokes));
        Assert.That(above.Head, Is.Null);
    }

    [Test]
    public void AZeroLengthStroke_IsDrawnWholeOnceReached_AndNeverBecomesTheHead()
    {
        var dot = new SvgStroke(new (float X, float Y)[] { (7, 7), (7, 7) }, 1f);
        var drawing = Of(Line(0, 0, 10, 0), dot, Line(0, 5, 10, 5));

        var frame = StrokeTrace.At(drawing, 500);

        Assert.That(frame.Drawn, Has.Count.EqualTo(2));
        Assert.That(frame.Drawn[1], Is.SameAs(dot));
        Assert.That(frame.Head, Is.EqualTo((10f, 0f)));

        var before = StrokeTrace.At(drawing, 250);
        Assert.That(before.Drawn, Has.Count.EqualTo(1), "a zero-length stroke the trace has not reached is not drawn");
        AssertPoints(before.Drawn[0].Points, (0, 0), (5, 0));
    }

    [Test]
    public void ADrawingWithNoLength_IsNothingAtZero_AndEverythingAfter_WithNoHead()
    {
        var dot = new SvgStroke(new (float X, float Y)[] { (7, 7), (7, 7) }, 1f);
        var drawing = Of(dot, dot);

        Assert.That(StrokeTrace.Length(drawing), Is.EqualTo(0f));
        Assert.That(StrokeTrace.At(drawing, 0).Drawn, Is.Empty);

        var frame = StrokeTrace.At(drawing, 1);
        Assert.That(frame.Drawn, Has.Count.EqualTo(2));
        Assert.That(frame.Head, Is.Null);
    }

    [Test]
    public void ADrawingWithNoStrokes_IsEmptyAtEveryPermille()
    {
        foreach (var permille in new[] { 0, 500, 1000 })
        {
            var frame = StrokeTrace.At(Of(), permille);
            Assert.That(frame.Drawn, Is.Empty);
            Assert.That(frame.Head, Is.Null);
        }
    }
}
