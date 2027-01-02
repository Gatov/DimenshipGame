using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class ScanRevealTests
{
    private const float Top = 100f, Bottom = 300f;

    private static SvgDrawing Of(params SvgStroke[] strokes) => new((400, 300), strokes);

    private static SvgStroke Line(float x1, float y1, float x2, float y2, float width) => new(new[] { (x1, y1), (x2, y2) }, width);

    [Test]
    public void TheRow_StartsAtTheFoot_AndIsAtTheTopWhenTheDrawingIsWhole()
    {
        Assert.That(ScanReveal.At(Top, Bottom, 0).Row, Is.EqualTo(Bottom));
        Assert.That(ScanReveal.At(Top, Bottom, 250).Row, Is.EqualTo(250f));
        Assert.That(ScanReveal.At(Top, Bottom, 1000).Row, Is.EqualTo(Top));
    }

    [Test]
    public void TheRow_OnlyClimbs_AtOneSpeed()
    {
        for (var permille = 1; permille <= 1000; permille++)
        {
            var climbed = ScanReveal.At(Top, Bottom, permille - 1).Row - ScanReveal.At(Top, Bottom, permille).Row;
            Assert.That(climbed, Is.EqualTo((Bottom - Top) / 1000f).Within(0.001f), $"at {permille}");
        }
    }

    [Test]
    public void TheLight_IsOnWhileTheScanRuns_AndAtNeitherEnd()
    {
        Assert.That(ScanReveal.At(Top, Bottom, 0).Lit, Is.False);
        Assert.That(ScanReveal.At(Top, Bottom, 1).Lit, Is.True);
        Assert.That(ScanReveal.At(Top, Bottom, 999).Lit, Is.True);
        Assert.That(ScanReveal.At(Top, Bottom, 1000).Lit, Is.False);
    }

    [Test]
    public void TheTail_IsWhatAFullScanClimbsWhileALineCools()
    {
        var tail = ScanReveal.At(Top, Bottom, 500).Tail;

        Assert.That(tail, Is.EqualTo((Bottom - Top) * ScanReveal.CoolMs / ScanReveal.Ms).Within(0.001f));
        Assert.That(ScanReveal.At(Top, Bottom, 1000).Tail, Is.EqualTo(tail));
    }

    [Test]
    public void AWholeDrawing_GoesOnCooling_AtTheSpeedTheRowClimbedAt()
    {
        // A tick of a scan and a tick of the cooling after it move the row alike, so nothing is seen to change as the scan ends.
        var scanning = ScanReveal.At(Top, Bottom, 0).Row - ScanReveal.At(Top, Bottom, 1000).Row;
        var cooling = ScanReveal.At(Top, Bottom, 1000).Row - ScanReveal.At(Top, Bottom, 1000, ScanReveal.CoolMs).Row;

        Assert.That(cooling / ScanReveal.CoolMs, Is.EqualTo(scanning / ScanReveal.Ms).Within(0.0001f));
    }

    [Test]
    public void OnceCold_NoLineIsHotterThanAnother()
    {
        var moment = ScanReveal.At(Top, Bottom, 1000, ScanReveal.CoolMs);

        Assert.That(moment.Row + moment.Tail, Is.EqualTo(Top).Within(0.001f));
        Assert.That(ScanReveal.At(Top, Bottom, 1000, long.MaxValue), Is.EqualTo(moment));
        Assert.That(ScanReveal.Cold(ScanReveal.CoolMs - 1), Is.False);
        Assert.That(ScanReveal.Cold(ScanReveal.CoolMs), Is.True);
    }

    [Test]
    public void ADrawingNotYetWhole_DoesNotCoolPastItsRow()
    {
        Assert.That(ScanReveal.At(Top, Bottom, 999, 10_000), Is.EqualTo(ScanReveal.At(Top, Bottom, 999)));
    }

    [Test]
    public void APermilleOutsideTheScan_IsItsNearestEnd()
    {
        Assert.That(ScanReveal.At(Top, Bottom, -5), Is.EqualTo(ScanReveal.At(Top, Bottom, 0)));
        Assert.That(ScanReveal.At(Top, Bottom, 1200), Is.EqualTo(ScanReveal.At(Top, Bottom, 1000)));
    }

    [Test]
    public void ABoxWithNoHeight_IsAScanOfOneRow()
    {
        Assert.That(ScanReveal.At(50f, 50f, 500), Is.EqualTo(new ScanMoment(50f, 0f, true)));
    }

    [Test]
    public void TheInk_IsWhatTheStrokesCover_TheirWidthIncluded()
    {
        var ink = InkBox.Of(Of(Line(50, 40, 90, 40, 4), Line(70, 200, 120, 260, 10)));

        Assert.That(ink, Is.EqualTo(new InkBox(48, 38, 125, 265)));
        Assert.That((ink.Width, ink.Height), Is.EqualTo((77f, 227f)));
    }

    [Test]
    public void ADrawingWithNoStrokes_IsScannedOverItsCanvas()
    {
        Assert.That(InkBox.Of(Of()), Is.EqualTo(new InkBox(0, 0, 400, 300)));
    }
}
