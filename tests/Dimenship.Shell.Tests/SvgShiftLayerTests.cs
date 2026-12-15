using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class SvgShiftLayerTests
{
    private const string Root = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 200 100\" fill=\"none\" stroke=\"#ffffff\">";

    [Test]
    public void ADrawingWithNoShiftLayer_IsNotSplit()
    {
        Assert.That(SvgShiftLayer.Split(Root + "<circle cx=\"50\" cy=\"50\" r=\"10\"/></svg>"), Is.Null);
        Assert.That(SvgShiftLayer.Split(null), Is.Null);
        Assert.That(SvgShiftLayer.Split("<svg"), Is.Null);
    }

    [Test]
    public void AShiftLayerNestedInAnotherGroup_IsNotOne()
    {
        var svg = Root + "<g><g id=\"shift\"><circle cx=\"50\" cy=\"50\" r=\"10\"/></g></g></svg>";

        Assert.That(SvgShiftLayer.Split(svg), Is.Null);
    }

    [Test]
    public void TheTwoHalves_KeepTheRootsCanvasAndStroke_AndTogetherAreTheWholeDrawing()
    {
        var svg = Root + "<line x1=\"0\" y1=\"0\" x2=\"10\" y2=\"0\"/><g id=\"shift\"><circle cx=\"150\" cy=\"50\" r=\"20\"/><line x1=\"120\" y1=\"50\" x2=\"180\" y2=\"50\"/></g></svg>";

        var split = SvgShiftLayer.Split(svg)!;
        var whole = SvgStrokes.Parse(svg).Drawing!;
        var rest = SvgStrokes.Parse(split.Rest).Drawing!;
        var layer = SvgStrokes.Parse(split.Layer).Drawing!;

        Assert.That(rest.Canvas, Is.EqualTo(whole.Canvas));
        Assert.That(layer.Canvas, Is.EqualTo(whole.Canvas));
        Assert.That(rest.Strokes.Count + layer.Strokes.Count, Is.EqualTo(whole.Strokes.Count));
        Assert.That(rest.Strokes, Has.Count.EqualTo(1));
    }

    [Test]
    public void TheRipplesCentre_IsTheLayersLargestRing_AndItsRadius_TheLayersNarrowerHalfExtent()
    {
        var svg = Root + "<g id=\"shift\"><circle cx=\"150\" cy=\"50\" r=\"20\"/><circle cx=\"140\" cy=\"50\" r=\"5\"/><line x1=\"100\" y1=\"50\" x2=\"175\" y2=\"50\"/></g></svg>";

        var split = SvgShiftLayer.Split(svg)!;

        Assert.That(split.Centre, Is.EqualTo((150f, 50f)));
        Assert.That(split.Radius, Is.EqualTo(20f).Within(0.5f));
    }

    [Test]
    public void TheIntrosThirdDrawing_LetsTheVesselGo_AndKeepsTheBlueprintRoundIt()
    {
        var svg = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "demo", "intro_3.svg"));

        var split = SvgShiftLayer.Split(svg);

        Assert.That(split, Is.Not.Null, "intro_3.svg has no shift layer");
        Assert.That(SvgStrokes.Parse(split!.Rest).Warnings, Is.Empty);
        Assert.That(SvgStrokes.Parse(split.Layer).Warnings, Is.Empty);
        Assert.That(split.Centre, Is.EqualTo((800f, 375f)), "the ring's centre");

        // The ripple contracts from beyond the vessel and must stay inside the third quarter.
        Assert.That(split.Centre.X - (split.Radius * PlateShiftRipple.StartRadius), Is.GreaterThanOrEqualTo(640f));
        Assert.That(split.Centre.X + (split.Radius * PlateShiftRipple.StartRadius), Is.LessThanOrEqualTo(960f));
    }
}

public class PlateShiftRippleTests
{
    [Test]
    public void BeforeAndAfterTheShift_ThereIsNoRipple_AndTheLayerIsWholeThenGone()
    {
        Assert.That(PlateShiftRipple.RingsAt(0), Is.Empty);
        Assert.That(PlateShiftRipple.RingsAt(1000), Is.Empty);
        Assert.That(PlateShiftRipple.LayerAt(0), Is.EqualTo(new PlateShiftRipple.Fold(1f, 1f, 1f)));
        Assert.That(PlateShiftRipple.LayerAt(1000).Alpha, Is.EqualTo(0f));
    }

    [Test]
    public void TheLayer_FoldsEdgeOn_KeepingMostOfItsHeight_AndNeverComesBack()
    {
        var last = PlateShiftRipple.LayerAt(0);
        for (var p = 0; p <= 1000; p += 10)
        {
            var now = PlateShiftRipple.LayerAt(p);
            Assert.That(now.ScaleX, Is.LessThanOrEqualTo(last.ScaleX), $"at {p}");
            Assert.That(now.Alpha, Is.LessThanOrEqualTo(last.Alpha), $"at {p}");
            last = now;
        }

        Assert.That(PlateShiftRipple.LayerAt(900).ScaleY, Is.GreaterThan(PlateShiftRipple.LayerAt(900).ScaleX * 5));
    }

    [Test]
    public void NoRing_ReachesPastWhereItStarts()
    {
        for (var p = 1; p < 1000; p++)
        {
            foreach (var ring in PlateShiftRipple.RingsAt(p))
            {
                Assert.That(ring.Radius, Is.InRange(0f, PlateShiftRipple.StartRadius), $"at {p}");
                Assert.That(ring.Alpha, Is.InRange(0f, 1f), $"at {p}");
            }
        }
    }
}
