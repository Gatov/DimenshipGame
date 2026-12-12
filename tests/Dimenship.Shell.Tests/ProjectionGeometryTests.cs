using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class ProjectionGeometryTests
{
    private static readonly (float X, float Y, float W, float H) Plate = (200, 100, 800, 500);

    private static readonly (float X, float Y, float W, float H) Origin = (560, 640, 80, 12);

    private static IEnumerable<int> Tilts() => Enumerable.Range(0, 101).Select(i => i * 10);

    [Test]
    public void Upright_IsExactlyTheRectangle_SoTheContentLandsWithoutASeam()
    {
        Assert.That(ProjectionGeometry.Corners(Plate, ProjectionGeometry.Upright), Is.EqualTo(PlateQuad.Of(Plate)));
    }

    [Test]
    public void TheHinge_NeverMoves()
    {
        foreach (var tilt in Tilts())
        {
            var quad = ProjectionGeometry.Corners(Plate, tilt);
            Assert.That(quad.BottomLeft, Is.EqualTo(new PlatePoint(200, 600)), $"at {tilt}");
            Assert.That(quad.BottomRight, Is.EqualTo(new PlatePoint(1000, 600)), $"at {tilt}");
        }
    }

    [Test]
    public void TheTopEdge_StaysLevelAndCentred()
    {
        foreach (var tilt in Tilts())
        {
            var quad = ProjectionGeometry.Corners(Plate, tilt);
            Assert.That(quad.TopLeft.Y, Is.EqualTo(quad.TopRight.Y), $"at {tilt}");
            Assert.That((quad.TopLeft.X + quad.TopRight.X) / 2, Is.EqualTo(600f).Within(0.01f), $"at {tilt}");
        }
    }

    [Test]
    public void TheTopEdge_IsNeverWiderThanTheBottom_BecauseItIsNeverNearer()
    {
        foreach (var tilt in Tilts())
        {
            var quad = ProjectionGeometry.Corners(Plate, tilt);
            Assert.That(quad.TopWidth, Is.LessThanOrEqualTo(quad.BottomWidth + 0.01f), $"at {tilt}");
        }
    }

    [Test]
    public void TheTopEdge_OnlyWidens_AsThePlateRises()
    {
        var previous = 0f;
        foreach (var tilt in Tilts())
        {
            var width = ProjectionGeometry.Corners(Plate, tilt).TopWidth;
            Assert.That(width, Is.GreaterThanOrEqualTo(previous), $"at {tilt}");
            previous = width;
        }
    }

    [Test]
    public void TheHeight_GrowsToUpright_AndPassesItByNoMoreThanTwoPercent()
    {
        var heights = Tilts().Select(t => ProjectionGeometry.Corners(Plate, t).Height).ToList();

        Assert.That(heights.Max(), Is.LessThanOrEqualTo(Plate.H * 1.02f), "the settle at the top is perspective, not a bounce");
        for (var i = 1; i < heights.Count && heights[i - 1] < Plate.H; i++)
        {
            Assert.That(heights[i], Is.GreaterThan(heights[i - 1]), "below its final height it only grows");
        }
    }

    [Test]
    public void TheFlatAndHalfwayFrames_MatchTheOwnersSketch()
    {
        var flat = ProjectionGeometry.Corners(Plate, 0);
        var halfway = ProjectionGeometry.Corners(Plate, 500);

        // Measured off docs/Dimenship Projection Panel Sketch.jpg: flat about 0.37 high and 0.74
        // across the top, 45 degrees about 0.85 and 0.85.
        Assert.That(flat.Height / Plate.H, Is.EqualTo(0.37f).Within(0.03f));
        Assert.That(flat.TopWidth / Plate.W, Is.EqualTo(0.74f).Within(0.03f));
        Assert.That(halfway.Height / Plate.H, Is.EqualTo(0.85f).Within(0.03f));
        Assert.That(halfway.TopWidth / Plate.W, Is.EqualTo(0.85f).Within(0.05f));
    }

    [Test]
    public void TheLift_StartsOnTheOrigin_AndEndsWhereTheRiseBegins()
    {
        Assert.That(ProjectionGeometry.Lift(Origin, Plate, 0), Is.EqualTo(PlateQuad.Of(Origin)));
        Assert.That(ProjectionGeometry.Lift(Origin, Plate, 1000), Is.EqualTo(ProjectionGeometry.Corners(Plate, 0)));
    }

    [Test]
    public void OutOfRangeTilt_IsClamped_RatherThanDrawingAPlatePastUpright()
    {
        Assert.That(ProjectionGeometry.Corners(Plate, 1400), Is.EqualTo(PlateQuad.Of(Plate)));
        Assert.That(ProjectionGeometry.Corners(Plate, -50), Is.EqualTo(ProjectionGeometry.Corners(Plate, 0)));
    }

    [Test]
    public void OneFrame_LiftsUntilTheLiftIsDone_ThenRises()
    {
        foreach (var ms in Enumerable.Range(0, 95).Select(i => i * 10))
        {
            var frame = ProjectionTimeline.Opening(ProjectionVariant.Full, ms);
            var quad = ProjectionGeometry.At(Origin, Plate, frame);
            var expected = frame.LiftPermille < 1000
                ? ProjectionGeometry.Lift(Origin, Plate, frame.LiftPermille)
                : ProjectionGeometry.Corners(Plate, frame.TiltPermille);
            Assert.That(quad, Is.EqualTo(expected), $"at {ms} ms");
        }
    }
}
