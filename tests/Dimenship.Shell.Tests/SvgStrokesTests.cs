using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class SvgStrokesTests
{
    private const float Tolerance = 0.01f;

    private static SvgDrawing Drawn(string body, string root = "stroke=\"#ffffff\"") =>
        SvgStrokes.Parse($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 100 50\" {root}>{body}</svg>").Drawing!;

    private static SvgDrawingResult Parsed(string body, string root = "stroke=\"#ffffff\"") =>
        SvgStrokes.Parse($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 100 50\" {root}>{body}</svg>");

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
    public void ALine_IsOneStrokeOfTwoPoints()
    {
        var d = Drawn("<line x1=\"0\" y1=\"0\" x2=\"10\" y2=\"0\" stroke-width=\"2\"/>");
        Assert.That(d.Canvas, Is.EqualTo((100, 50)));
        Assert.That(d.Strokes.Single().Points, Is.EqualTo(new[] { (0f, 0f), (10f, 0f) }));
        Assert.That(d.Strokes.Single().Width, Is.EqualTo(2f));
    }

    [Test]
    public void ARect_IsAClosedStrokeOfFiveCorners()
    {
        var d = Drawn("<rect x=\"0\" y=\"0\" width=\"10\" height=\"5\"/>");
        Assert.That(d.Strokes.Single().Points, Is.EqualTo(new[] { (0f, 0f), (10f, 0f), (10f, 5f), (0f, 5f), (0f, 0f) }));
    }

    [Test]
    public void ARoundedRect_IsClosed_AndStaysInsideItsBox()
    {
        var points = Drawn("<rect x=\"10\" y=\"10\" width=\"40\" height=\"20\" rx=\"6\"/>").Strokes.Single().Points;
        Assert.That(points[0], Is.EqualTo(points[^1]));
        Assert.That(points.Count, Is.GreaterThan(5));
        Assert.That(points.All(p => p.X >= 10 - Tolerance && p.X <= 50 + Tolerance && p.Y >= 10 - Tolerance && p.Y <= 30 + Tolerance));
        Assert.That(points.Any(p => p.X == 10f && p.Y == 10f), Is.False, "the corner is rounded off");
    }

    [Test]
    public void ACircle_IsClosed_WithEveryPointOnItsRadius()
    {
        var points = Drawn("<circle cx=\"50\" cy=\"25\" r=\"10\"/>").Strokes.Single().Points;
        Assert.That(points.Count, Is.GreaterThanOrEqualTo(16));
        Assert.That(points[0], Is.EqualTo(points[^1]));
        foreach (var (x, y) in points)
        {
            Assert.That(Math.Sqrt((x - 50) * (x - 50) + (y - 25) * (y - 25)), Is.EqualTo(10).Within(Tolerance));
        }
    }

    [Test]
    public void AnEllipse_IsClosed_OnItsOwnRadii()
    {
        var points = Drawn("<ellipse cx=\"50\" cy=\"25\" rx=\"20\" ry=\"10\"/>").Strokes.Single().Points;
        Assert.That(points[0], Is.EqualTo(points[^1]));
        foreach (var (x, y) in points)
        {
            var k = ((x - 50) / 20) * ((x - 50) / 20) + ((y - 25) / 10) * ((y - 25) / 10);
            Assert.That(k, Is.EqualTo(1).Within(0.001));
        }
    }

    [Test]
    public void APolylineIsOpen_AndAPolygonIsClosed()
    {
        var line = Drawn("<polyline points=\"0,0 10,0 10,5\"/>").Strokes.Single().Points;
        var shape = Drawn("<polygon points=\"0,0 10,0 10,5\"/>").Strokes.Single().Points;
        Assert.That(line, Is.EqualTo(new[] { (0f, 0f), (10f, 0f), (10f, 5f) }));
        Assert.That(shape, Is.EqualTo(new[] { (0f, 0f), (10f, 0f), (10f, 5f), (0f, 0f) }));
    }

    [Test]
    public void RelativeAndAbsoluteCommands_DrawTheSameShape()
    {
        var absolute = Drawn("<path d=\"M10 10 L20 10 V20 H10 Z\"/>").Strokes.Single().Points;
        var relative = Drawn("<path d=\"M10 10 l10 0 v10 h-10 z\"/>").Strokes.Single().Points;
        Assert.That(relative, Is.EqualTo(absolute));
        Assert.That(absolute, Is.EqualTo(new[] { (10f, 10f), (20f, 10f), (20f, 20f), (10f, 20f), (10f, 10f) }));
    }

    [Test]
    public void ACompactPath_IsReadWithNoSeparatorsBetweenNumbers()
    {
        var points = Drawn("<path d=\"M1.5.5L-2-3\"/>").Strokes.Single().Points;
        Assert.That(points, Is.EqualTo(new[] { (1.5f, 0.5f), (-2f, -3f) }));
    }

    [Test]
    public void MoreThanOnePairAfterAMove_IsLineTo()
    {
        var points = Drawn("<path d=\"M0 0 10 0 10 10\"/>").Strokes.Single().Points;
        Assert.That(points, Is.EqualTo(new[] { (0f, 0f), (10f, 0f), (10f, 10f) }));
    }

    [Test]
    public void EachSubpath_IsItsOwnStroke()
    {
        var d = Drawn("<path d=\"M0 0 L10 0 M0 5 L10 5\"/>");
        Assert.That(d.Strokes.Count, Is.EqualTo(2));
        Assert.That(d.Strokes[1].Points, Is.EqualTo(new[] { (0f, 5f), (10f, 5f) }));
    }

    [Test]
    public void ACubic_EndsOnItsEndPoint_AndStaysInsideItsHull()
    {
        var points = Drawn("<path d=\"M0 0 C0 20 40 20 40 0\"/>").Strokes.Single().Points;
        Assert.That(points[0], Is.EqualTo((0f, 0f)));
        Assert.That(points[^1].X, Is.EqualTo(40f).Within(Tolerance));
        Assert.That(points[^1].Y, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(points.Count, Is.GreaterThan(2));
        Assert.That(points.All(p => p.X >= -Tolerance && p.X <= 40 + Tolerance && p.Y >= -Tolerance && p.Y <= 20 + Tolerance));
    }

    [Test]
    public void ASmoothCubic_ReflectsThePreviousControlPoint()
    {
        var smooth = Drawn("<path d=\"M0 0 C0 10 10 10 10 0 S20 -10 20 0\"/>").Strokes.Single().Points;
        var written = Drawn("<path d=\"M0 0 C0 10 10 10 10 0 C10 -10 20 -10 20 0\"/>").Strokes.Single().Points;
        AssertPoints(smooth, written.ToArray());
    }

    [Test]
    public void AQuadratic_EndsOnItsEndPoint_AndATQuadraticContinuesIt()
    {
        var points = Drawn("<path d=\"M0 0 Q10 10 20 0 T40 0\"/>").Strokes.Single().Points;
        Assert.That(points[^1].X, Is.EqualTo(40f).Within(Tolerance));
        Assert.That(points[^1].Y, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(points.Any(p => p.Y > 1), Is.True, "the first arch rises");
        Assert.That(points.Any(p => p.Y < -1), Is.True, "the reflected second arch falls");
    }

    [Test]
    public void AnArc_EndsOnItsEndPoint_AndKeepsItsRadius()
    {
        var points = Drawn("<path d=\"M0 50 A50 50 0 0 1 100 50\"/>").Strokes.Single().Points;
        Assert.That(points[^1].X, Is.EqualTo(100f).Within(0.5f));
        Assert.That(points[^1].Y, Is.EqualTo(50f).Within(0.5f));
        foreach (var (x, y) in points)
        {
            Assert.That(Math.Sqrt((x - 50) * (x - 50) + (y - 50) * (y - 50)), Is.EqualTo(50).Within(0.5));
            Assert.That(y, Is.LessThanOrEqualTo(50.01f));
        }
    }

    [Test]
    public void AnArcWithTooSmallARadius_IsScaledUpToReachItsEnd()
    {
        var points = Drawn("<path d=\"M0 50 A10 10 0 0 1 100 50\"/>").Strokes.Single().Points;
        Assert.That(points[^1].X, Is.EqualTo(100f).Within(Tolerance));
        foreach (var (x, y) in points)
        {
            Assert.That(Math.Sqrt((x - 50) * (x - 50) + (y - 50) * (y - 50)), Is.EqualTo(50).Within(0.5));
        }
    }

    [Test]
    public void TheArcFlags_ChooseWhichOfTheFourArcsIsDrawn()
    {
        var small = Drawn("<path d=\"M30 25 A20 20 0 0 1 50 5\"/>").Strokes.Single().Points;
        var large = Drawn("<path d=\"M30 25 A20 20 0 1 1 50 5\"/>").Strokes.Single().Points;
        Assert.That(small.All(p => p.X <= 50.5f && p.Y >= 4.5f), Is.True, "the short way is a quarter turn");
        Assert.That(large.Any(p => p.X > 50.5f || p.Y < 4.5f), Is.True, "the long way swings past the end point");
    }

    [Test]
    public void ACompactArc_IsReadWithTheFlagsRunTogether()
    {
        var points = Drawn("<path d=\"M0 50 A50 50 0 01100 50\"/>").Strokes.Single().Points;
        Assert.That(points[^1].X, Is.EqualTo(100f).Within(Tolerance));
    }

    [Test]
    public void AGroupTransform_AppliesToItsChildren()
    {
        var d = Drawn("<g transform=\"translate(10 5) rotate(90)\"><line x1=\"0\" y1=\"0\" x2=\"10\" y2=\"0\"/></g>");
        AssertPoints(d.Strokes.Single().Points, (10f, 5f), (10f, 15f));
    }

    [Test]
    public void ARotationAboutAPoint_LeavesThatPointWhereItIs()
    {
        var d = Drawn("<line x1=\"20\" y1=\"20\" x2=\"30\" y2=\"20\" transform=\"rotate(90 20 20)\"/>");
        AssertPoints(d.Strokes.Single().Points, (20f, 20f), (20f, 30f));
    }

    [Test]
    public void AMatrix_AppliesAsAnAffineMap()
    {
        var d = Drawn("<line x1=\"1\" y1=\"1\" x2=\"2\" y2=\"1\" transform=\"matrix(2 0 0 3 10 20)\"/>");
        AssertPoints(d.Strokes.Single().Points, (12f, 23f), (14f, 23f));
    }

    [Test]
    public void NestedGroups_ComposeOutsideIn()
    {
        var d = Drawn("<g transform=\"translate(10 0)\"><g transform=\"scale(2)\"><line x1=\"0\" y1=\"0\" x2=\"1\" y2=\"0\"/></g></g>");
        AssertPoints(d.Strokes.Single().Points, (10f, 0f), (12f, 0f));
    }

    [Test]
    public void AScale_ScalesTheWidth()
    {
        var d = Drawn("<line x1=\"0\" y1=\"0\" x2=\"1\" y2=\"0\" stroke-width=\"3\" transform=\"scale(2)\"/>");
        Assert.That(d.Strokes.Single().Width, Is.EqualTo(6f).Within(Tolerance));
    }

    [Test]
    public void StrokeWidth_IsInherited_AndAChildOverridesIt()
    {
        var d = Drawn(
            "<g stroke-width=\"4\"><line x2=\"1\"/><line x2=\"1\" stroke-width=\"1\"/></g><line x2=\"1\"/>",
            "stroke=\"#ffffff\" stroke-width=\"2\"");
        Assert.That(d.Strokes.Select(s => s.Width), Is.EqualTo(new[] { 4f, 1f, 2f }));
    }

    [Test]
    public void WithNoStrokeWidthAnywhere_TheWidthIsOne()
    {
        Assert.That(Drawn("<line x2=\"1\"/>").Strokes.Single().Width, Is.EqualTo(1f));
    }

    [Test]
    public void ADashedLine_IsOneStrokePerDash()
    {
        var d = Drawn("<line x1=\"0\" y1=\"0\" x2=\"10\" y2=\"0\" stroke-dasharray=\"2 3\"/>");
        Assert.That(d.Strokes.Count, Is.EqualTo(2), "the dash that starts at 10 has no length and is dropped");
        AssertPoints(d.Strokes[0].Points, (0f, 0f), (2f, 0f));
        AssertPoints(d.Strokes[1].Points, (5f, 0f), (7f, 0f));
    }

    [Test]
    public void ADashedLine_IsDashedByTheDistanceItIsDrawnAt()
    {
        var d = Drawn("<line x1=\"0\" y1=\"0\" x2=\"10\" y2=\"0\" stroke-dasharray=\"1 4\" transform=\"scale(2)\"/>");
        AssertPoints(d.Strokes[0].Points, (0f, 0f), (2f, 0f));
        AssertPoints(d.Strokes[1].Points, (10f, 0f), (12f, 0f));
    }

    [Test]
    public void ADashAcrossACorner_BendsWithThePolyline()
    {
        var d = Drawn("<polyline points=\"0,0 4,0 4,4\" stroke-dasharray=\"6 100\"/>");
        AssertPoints(d.Strokes.Single().Points, (0f, 0f), (4f, 0f), (4f, 2f));
    }

    [Test]
    public void AnOddDashArray_RepeatsOnce()
    {
        var d = Drawn("<line x2=\"12\" stroke-dasharray=\"2\"/>");
        Assert.That(d.Strokes.Count, Is.EqualTo(3));
        AssertPoints(d.Strokes[1].Points, (4f, 0f), (6f, 0f));
    }

    [Test]
    public void ADashPattern_StartsAgainOnEachSubpath()
    {
        var d = Drawn("<path d=\"M0 0 L10 0 M0 5 L10 5\" stroke-dasharray=\"2 3\"/>");
        Assert.That(d.Strokes.Count, Is.EqualTo(4));
        AssertPoints(d.Strokes[2].Points, (0f, 5f), (2f, 5f));
    }

    [Test]
    public void ADashArrayOfNone_IsSolid_AndAChildCanTurnItOff()
    {
        var d = Drawn(
            "<g stroke-dasharray=\"2 3\"><line x2=\"10\" stroke-dasharray=\"none\"/></g>");
        Assert.That(d.Strokes.Single().Points, Is.EqualTo(new[] { (0f, 0f), (10f, 0f) }));
    }

    [Test]
    public void StrokeNone_DrawsNothing()
    {
        var d = Drawn("<line x2=\"10\" stroke=\"none\"/><g stroke=\"none\"><line x2=\"10\"/></g>");
        Assert.That(d.Strokes, Is.Empty);
    }

    [Test]
    public void AChildWithAStroke_DrawsUnderAGroupThatHasNone()
    {
        var d = Drawn("<g stroke=\"none\"><line x2=\"10\" stroke=\"#ffffff\"/></g>");
        Assert.That(d.Strokes.Count, Is.EqualTo(1));
    }

    [Test]
    public void Strokes_AreInDocumentOrder()
    {
        var d = Drawn("<line x2=\"1\"/><path d=\"M5 5 L6 5\"/><circle cx=\"20\" cy=\"20\" r=\"3\"/><line x1=\"9\" x2=\"10\"/>");
        Assert.That(d.Strokes.Select(s => s.Points[0].X), Is.EqualTo(new[] { 0f, 5f, 23f, 9f }));
    }

    [Test]
    public void AttributesThatDoNotAffectStrokes_AreIgnored()
    {
        var result = Parsed(
            "<line id=\"a\" x2=\"1\" fill=\"none\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/><!-- a comment -->",
            "width=\"200\" height=\"100\" fill=\"none\" stroke=\"#ffffff\" stroke-width=\"2\"");
        Assert.That(result.Warnings, Is.Empty);
        Assert.That(result.Drawing!.Strokes.Count, Is.EqualTo(1));
    }

    [Test]
    public void AnElementOutsideTheSubset_IsRefusedByName()
    {
        var result = Parsed("<line x2=\"1\"/><text x=\"1\" y=\"1\">hi</text>");
        Assert.That(result.Drawing, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains("'text'"));
    }

    [Test]
    public void AnElementOutsideTheSubset_InsideAGroup_IsRefusedToo()
    {
        var result = Parsed("<g><use href=\"#a\"/></g>");
        Assert.That(result.Drawing, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains("'use'"));
    }

    [TestCase("<line x2=\"10\" stroke-dasharray=\"2 3\" stroke-dashoffset=\"1\"/>", "stroke-dashoffset")]
    [TestCase("<g stroke-dashoffset=\"1\"><line x2=\"10\"/></g>", "stroke-dashoffset")]
    [TestCase("<path d=\"M0 0 L10 0\" pathLength=\"100\" stroke-dasharray=\"2 3\"/>", "pathLength")]
    public void AnAttributeThatMovesOrRescalesTheDashes_IsRefusedByName(string body, string attribute)
    {
        var result = Parsed(body);
        Assert.That(result.Drawing, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains(attribute));
    }

    [TestCase("<line x2=\"10\" fill=\"red\"/>", "fill")]
    [TestCase("<g fill=\"#ff0000\"><line x2=\"10\"/></g>", "fill")]
    [TestCase("<rect width=\"5\" height=\"5\" fill=\"url(#a)\"/>", "fill")]
    [TestCase("<line x2=\"10\" opacity=\"0.5\"/>", "opacity")]
    [TestCase("<g stroke-opacity=\"0.5\"><line x2=\"10\"/></g>", "stroke-opacity")]
    [TestCase("<line x2=\"10\" visibility=\"hidden\"/>", "visibility")]
    [TestCase("<line x2=\"10\" clip-path=\"url(#c)\"/>", "clip-path")]
    [TestCase("<g mask=\"url(#m)\"><line x2=\"10\"/></g>", "mask")]
    [TestCase("<path d=\"M0 0 L10 0\" marker-start=\"url(#a)\"/>", "marker-start")]
    [TestCase("<path d=\"M0 0 L10 0\" marker-mid=\"url(#a)\"/>", "marker-mid")]
    [TestCase("<path d=\"M0 0 L10 0\" marker-end=\"url(#a)\"/>", "marker-end")]
    [TestCase("<g filter=\"url(#f)\"><line x2=\"10\"/></g>", "filter")]
    public void AnAttributeThatChangesTheRasterButNotTheTrace_IsRefusedByName(string body, string attribute)
    {
        var result = Parsed(body, "stroke=\"#ffffff\"");
        Assert.That(result.Drawing, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains(attribute));
    }

    [Test]
    public void AFillOfNone_IsTheOneFillThatIsAccepted()
    {
        var result = Parsed("<line x2=\"10\" fill=\"none\"/>", "stroke=\"#ffffff\"");
        Assert.That(result.Warnings, Is.Empty);
        Assert.That(result.Drawing!.Strokes.Count, Is.EqualTo(1));
    }

    [Test]
    public void WithNoStrokeOnTheShapeOrAnyAncestor_NothingIsTraced()
    {
        // SVG's default stroke is none, so the finished picture shows nothing for these.
        var d = Drawn("<line x2=\"10\"/><g><circle cx=\"20\" cy=\"20\" r=\"3\"/></g>", root: "");
        Assert.That(d.Strokes, Is.Empty);
    }

    [Test]
    public void AStrokeOnAnAncestor_IsInherited_AndAChildCanSetItOnItsOwn()
    {
        var d = Drawn("<g stroke=\"#fff\"><line x2=\"10\"/></g><line y1=\"5\" x2=\"10\" y2=\"5\" stroke=\"#fff\"/><line y1=\"9\" x2=\"10\" y2=\"9\"/>", root: "");
        Assert.That(d.Strokes.Count, Is.EqualTo(2));
    }

    [Test]
    public void AnUnknownTransformFunction_IsRefusedNamingTheElement()
    {
        var result = Parsed("<line x2=\"1\" transform=\"skewX(10)\"/>");
        Assert.That(result.Drawing, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains("'line'").And.Contains("skewX"));
    }

    [Test]
    public void AMalformedNumber_IsRefusedNamingTheElement()
    {
        var result = Parsed("<rect width=\"ten\" height=\"5\"/>");
        Assert.That(result.Drawing, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains("'rect'"));
    }

    [Test]
    public void AMalformedPath_IsRefusedNamingTheElement()
    {
        var result = Parsed("<path d=\"M0 0 L10\"/>");
        Assert.That(result.Drawing, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains("'path'"));
    }

    [Test]
    public void APathCommandOutsideTheSubset_IsRefused()
    {
        var result = Parsed("<path d=\"M0 0 B1 1\"/>");
        Assert.That(result.Drawing, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains("'B'"));
    }

    [Test]
    public void EveryProblem_IsReported_NotJustTheFirst()
    {
        var result = Parsed("<text/><image/>");
        Assert.That(result.Warnings.Count, Is.EqualTo(2));
    }

    [Test]
    public void NoViewBox_IsRefused()
    {
        var result = SvgStrokes.Parse("<svg xmlns=\"http://www.w3.org/2000/svg\"><line x2=\"1\"/></svg>");
        Assert.That(result.Drawing, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains("viewBox"));
    }

    [TestCase("0 0 100.5 50")]
    [TestCase("5 0 100 50")]
    [TestCase("0 0 100 0")]
    [TestCase("0 0 100")]
    public void AViewBoxThatIsNotZeroZeroAndTwoPositiveIntegers_IsRefused(string viewBox)
    {
        var result = SvgStrokes.Parse($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"{viewBox}\"><line x2=\"1\"/></svg>");
        Assert.That(result.Drawing, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains("viewBox"));
    }

    [Test]
    public void ARootThatIsNotAnSvg_IsRefused()
    {
        var result = SvgStrokes.Parse("<g viewBox=\"0 0 10 10\"/>");
        Assert.That(result.Drawing, Is.Null);
        Assert.That(result.Warnings, Is.Not.Empty);
    }

    [Test]
    public void NotXml_IsRefused()
    {
        var result = SvgStrokes.Parse("this is { not xml");
        Assert.That(result.Drawing, Is.Null);
        Assert.That(result.Warnings, Is.Not.Empty);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Empty_IsRefused(string? svg)
    {
        var result = SvgStrokes.Parse(svg);
        Assert.That(result.Drawing, Is.Null);
        Assert.That(result.Warnings, Is.Not.Empty);
    }

    [Test]
    public void ADrawingIsNull_ExactlyWhenThereAreWarnings()
    {
        var good = Parsed("<line x2=\"1\"/>");
        Assert.That(good.Drawing, Is.Not.Null);
        Assert.That(good.Warnings, Is.Empty);
    }

    private static IEnumerable<string> ShippedSvgs() =>
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "assets"), "*.svg", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(AppContext.BaseDirectory, path));

    private static bool IsGlyph(string file) => file.Replace('\\', '/').Contains("missions/glyphs/");

    /// <summary>
    /// Every shipped SVG but the mission glyphs. A glyph is rasterised and never traced: the scene
    /// traces on and the actors stand on it once it is whole. So a glyph may leave the subset, and
    /// the Rift's miner does, for the lit body that makes it read at 12 pixels
    /// (<c>2026-12-14-rift-mining-animation-design.md</c>, Decision 1). Its own rule is below.
    /// </summary>
    private static IEnumerable<string> ShippedLineArt() => ShippedSvgs().Where(file => !IsGlyph(file));

    [TestCaseSource(nameof(ShippedLineArt))]
    public void EveryShippedLineArt_TracesWithNoWarnings(string file)
    {
        var result = SvgStrokes.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file)));
        Assert.That(result.Warnings, Is.Empty, file);
        Assert.That(result.Drawing!.Strokes, Is.Not.Empty, file);
    }

    /// <summary>
    /// The glyphs that stand whole in a square. A piece of a rig is not one: it is drawn on the canvas its rig's file
    /// gives it, and <see cref="RigSerializerTests"/> holds it to that. Only a piece a shipped rig names is left out, so a
    /// drawing no rig knows is still held to the square.
    /// </summary>
    private static IEnumerable<string> ShippedGlyphs()
    {
        var pieces = RigSerializerTests.ShippedPieces().ToHashSet();
        return ShippedSvgs().Where(file => IsGlyph(file) && !pieces.Contains(Path.GetFileName(file)));
    }

    /// <summary>
    /// A glyph is rasterised at its own size and stood in a square of its actor's size
    /// (<see cref="MissionGlyphs.Side"/>), so a drawing on any other square would be stretched soft or
    /// drawn off its place. It must be well-formed, because Godot's rasteriser takes the process down
    /// on XML it cannot read (<see cref="SvgSource"/>), and its only fill is white: the projection
    /// shader tints by alpha, so a colour of its own would be a literal outside the palette.
    /// </summary>
    [TestCaseSource(nameof(ShippedGlyphs))]
    public void EveryGlyph_IsWellFormed_OnTheSquareItsActorStandsIn_AndFilledOnlyInWhite(string file)
    {
        var svg = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));
        Assert.That(SvgSource.IsWellFormed(svg), Is.True, file);

        var root = System.Xml.Linq.XDocument.Parse(svg).Root!;
        var side = MissionGlyphs.Side(Path.GetFileNameWithoutExtension(file));
        Assert.That(root.Attribute("viewBox")?.Value, Is.EqualTo($"0 0 {side} {side}"), file);

        var fills = root.DescendantsAndSelf().Select(e => e.Attribute("fill")?.Value).OfType<string>();
        Assert.That(fills, Is.All.AnyOf("none", "#ffffff"), file);
    }

    [Test]
    public void TheShippedArt_IncludesTheFramesAndTheScenes_AndTheGlyphsAreHeldToTheirOwnRule()
    {
        var art = ShippedLineArt().Select(Path.GetFileNameWithoutExtension).ToList();
        Assert.That(art, Is.SupersetOf(new[] { "hauler_frame", "surveyor_frame", "surveyor_frame.camouflaged", "shallow_rift", "native_day_behind" }));

        var glyphs = ShippedGlyphs().Select(Path.GetFileNameWithoutExtension).ToList();
        Assert.That(glyphs, Is.SupersetOf(new[] { "craft", "craft_drive", "miner" }));
    }

    [Test]
    public void EveryCraftEmitter_IsACircleOnTheCraftsCorner_InTheDrawing()
    {
        var svg = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, ShippedGlyphs().Single(f => Path.GetFileName(f) == "craft.svg")));
        var circles = System.Xml.Linq.XDocument.Parse(svg).Descendants().Where(e => e.Name.LocalName == "circle")
            .Select(e => (X: float.Parse(e.Attribute("cx")!.Value, System.Globalization.CultureInfo.InvariantCulture),
                          Y: float.Parse(e.Attribute("cy")!.Value, System.Globalization.CultureInfo.InvariantCulture),
                          R: float.Parse(e.Attribute("r")!.Value, System.Globalization.CultureInfo.InvariantCulture)))
            .ToList();

        Assert.That(MissionGlyphs.CraftEmitters, Has.Count.EqualTo(6));
        foreach (var (x, y) in MissionGlyphs.CraftEmitters)
        {
            Assert.That(circles.Any(c => Math.Abs(c.X - x) < 0.01f && Math.Abs(c.Y - y) < 0.01f && Math.Abs(c.R - MissionGlyphs.CraftEmitterRadius) < 0.01f),
                Is.True, $"no emitter circle at ({x}, {y})");
        }
    }
}
