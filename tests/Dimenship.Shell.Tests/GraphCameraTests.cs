using NUnit.Framework;
using View = Dimenship.Shell.GraphCamera.View;

namespace Dimenship.Shell.Tests;

public class GraphCameraTests
{
    // Content 1000 x 600 in a 900 x 700 view: too wide at 100%, fits at 75% (750 x 450).
    private const float ContentW = 1000;
    private const float ContentH = 600;
    private const float ViewW = 900;
    private const float ViewH = 700;

    private static View Out(View view, float x = 100, float y = 100) =>
        GraphCamera.ZoomOut(view, x, y, ContentW, ContentH, ViewW, ViewH);

    /// <summary>A step by its percentage, so a step added between two others moves no test's meaning.</summary>
    private static int StepOf(int percent) => GraphCamera.Steps.ToList().IndexOf(percent);

    [Test]
    public void RestingStep_Is100Percent() =>
        Assert.That(GraphCamera.Steps[GraphCamera.RestingStep], Is.EqualTo(100));

    [Test]
    public void TheShippedVessel_UnderTheDemosRaisedConsoleAt1080p_FitsAtTwoThirds_NotHalfSize()
    {
        // Four rows of five cards (1292 x 632) in the graph's view while a demo trip plays at
        // 1920x1080 (about 1570 x 430): 75% is 474 tall and does not fit, and 50% left the cards'
        // text unreadable in a view mostly empty.
        Assert.That(GraphCamera.Steps[GraphCamera.FitStep(1292, 632, 1570, 430)], Is.EqualTo(65));
    }

    [Test]
    public void TheHubVessel_UnderTheDemosRaisedConsoleAt1080p_FitsAtThreeQuarters()
    {
        // The wide-card vessel with its lane margin (1340 x 560) in the same view: its two wide
        // rows are short enough that 75% is 420 tall and fits, where the four rows needed 65%.
        // A layout change that costs this step has made the demo's graph smaller.
        var content = (W: GraphGrid.LaneMarginX + 1292, H: GraphGrid.LaneMarginY + 520);
        Assert.That(GraphCamera.Steps[GraphCamera.FitStep(content.W, content.H, 1570, 430)], Is.EqualTo(75));
    }

    [Test]
    public void FitStep_IsTheLargestStepAtWhichEverythingFits()
    {
        Assert.That(GraphCamera.FitStep(ContentW, ContentH, ViewW, ViewH), Is.EqualTo(StepOf(75)), "75%");
        Assert.That(GraphCamera.FitStep(400, 300, ViewW, ViewH), Is.EqualTo(StepOf(200)), "200% still fits");
        Assert.That(GraphCamera.FitStep(5000, 5000, ViewW, ViewH), Is.EqualTo(0), "nothing fits: the smallest step");
    }

    [Test]
    public void FitStep_BeforeAnythingIsMeasured_SetsNoFloor()
    {
        Assert.That(GraphCamera.FitStep(0, 0, ViewW, ViewH), Is.Zero);
        Assert.That(GraphCamera.FitStep(ContentW, ContentH, 0, 0), Is.Zero);
    }

    [Test]
    public void ZoomIn_KeepsThePointUnderTheCursorWhereItIs()
    {
        var view = new View(GraphCamera.RestingStep, 40, 20);
        var (cx, cy) = (300f, 200f);
        var contentX = (cx - view.PanX) / view.Scale;
        var contentY = (cy - view.PanY) / view.Scale;

        var zoomed = GraphCamera.ZoomIn(view, cx, cy);

        Assert.That(zoomed.Step, Is.EqualTo(view.Step + 1));
        Assert.That(zoomed.PanX + (contentX * zoomed.Scale), Is.EqualTo(cx).Within(0.01f));
        Assert.That(zoomed.PanY + (contentY * zoomed.Scale), Is.EqualTo(cy).Within(0.01f));
    }

    [Test]
    public void ZoomIn_AtTheLargestStep_ChangesNothing()
    {
        var view = new View(GraphCamera.Steps.Count - 1, 5, 6);

        Assert.That(GraphCamera.ZoomIn(view, 100, 100), Is.EqualTo(view));
    }

    [Test]
    public void ZoomOut_NeverGoesBelowTheStepAtWhichEverythingFits()
    {
        var view = new View(StepOf(75), -300, 80);

        Assert.That(Out(view).Step, Is.EqualTo(StepOf(75)));
    }

    [Test]
    public void ZoomOut_AtTheFloor_CentresTheScheme()
    {
        var view = Out(new View(StepOf(75), -300, 80));

        Assert.That(view.PanX, Is.EqualTo(MathF.Floor((ViewW - 750) / 2)));
        Assert.That(view.PanY, Is.EqualTo(MathF.Floor((ViewH - 450) / 2)));
    }

    [Test]
    public void ZoomOut_OntoTheFloor_LandsExactlyCentred_WhereverTheCursorIs()
    {
        var view = Out(new View(StepOf(100), -400, -250), x: 850, y: 30);

        Assert.That(view, Is.EqualTo(GraphCamera.Fit(ContentW, ContentH, ViewW, ViewH)));
    }

    [Test]
    public void ZoomOut_TwoStepsAboveTheFloor_GoesHalfwayFromTheCursorsAnchorToTheCentre()
    {
        var start = new View(StepOf(150), -500, -300);
        var (cx, cy) = (100f, 100f);

        var view = Out(start, cx, cy);

        // Anchored on the cursor from 150% to 100%, then halfway to the 100% centre.
        var anchoredX = cx - ((cx - start.PanX) * (100f / 150f));
        var centredX = MathF.Floor((ViewW - ContentW) / 2);
        Assert.That(view.Step, Is.EqualTo(StepOf(100)));
        Assert.That(view.PanX, Is.EqualTo(MathF.Floor(anchoredX + ((centredX - anchoredX) / 2))));
    }

    [Test]
    public void Fit_IsTheFloorStep_Centred()
    {
        var fit = GraphCamera.Fit(ContentW, ContentH, ViewW, ViewH);

        Assert.That(fit, Is.EqualTo(new View(StepOf(75), MathF.Floor((ViewW - 750) / 2), MathF.Floor((ViewH - 450) / 2))));
    }

    [Test]
    public void Centre_KeepsTheStep_AndPutsTheCardsCentreAtTheViewsCentre()
    {
        var view = GraphCamera.Centre(new View(StepOf(100), 0, 0), (100, 200, 180, 120), 800, 600);

        Assert.That(view, Is.EqualTo(new View(StepOf(100), 210, 40)));
    }

    [Test]
    public void Centre_ScalesTheCardByTheStep()
    {
        var view = GraphCamera.Centre(new View(StepOf(150), 0, 0), (100, 200, 180, 120), 800, 600);

        Assert.That(view, Is.EqualTo(new View(StepOf(150), 115, -90)));
    }
}
