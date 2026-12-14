using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class PointOfInterestTests
{
    [Test] public void ASquare_IsTheSceneHeight_CentredOnTheFocus() =>
        Assert.That(PointOfInterest.Frame((1600, 400), (800, 200), (180, 180)), Is.EqualTo((600, 0, 400, 400)));
    [Test] public void ASquareNearAnEdge_IsMovedInsideTheCanvas() =>
        Assert.That(PointOfInterest.Frame((1600, 400), (1590, 10), (96, 96)), Is.EqualTo((1200, 0, 400, 400)));
    [Test] public void AShapeTallerThanTheScene_IsTheWholeHeight_AndPans() =>
        Assert.That(PointOfInterest.Frame((1600, 400), (300, 200), (870, 250)), Is.EqualTo((0, 0, 1392, 400)));
    [Test] public void AShapeWiderThanTheScene_IsAFullWidthSlice_AroundTheFocus() =>
        Assert.That(PointOfInterest.Frame((1600, 400), (820, 178), (870, 110)), Is.EqualTo((0, 77, 1600, 202)));
    [Test] public void ASliceNearTheBottom_IsMovedInsideTheCanvas() =>
        Assert.That(PointOfInterest.Frame((1600, 400), (820, 390), (870, 110)), Is.EqualTo((0, 198, 1600, 202)));
    [Test] public void AnEmptyShape_IsTheWholeCanvas() =>
        Assert.That(PointOfInterest.Frame((1600, 400), (820, 178), (0, 110)), Is.EqualTo((0, 0, 1600, 400)));
    [Test] public void AViewHeight_FramesAShorterWindow_CentredOnTheFocus() =>
        Assert.That(PointOfInterest.Frame((1600, 300), (500, 150), (1100, 210), viewHeight: 200), Is.EqualTo((0, 50, 1047, 200)));
    [Test] public void AViewHeight_FramesACardsSquare_AsTallAsIt() =>
        Assert.That(PointOfInterest.Frame((1600, 300), (500, 150), (180, 180), viewHeight: 200), Is.EqualTo((400, 50, 200, 200)));
    [Test] public void AViewHeightNearTheBottom_IsStillMovedInsideTheCanvas() =>
        Assert.That(PointOfInterest.Frame((1600, 300), (500, 290), (180, 180), viewHeight: 200), Is.EqualTo((400, 100, 200, 200)));
    [Test] public void AViewHeightAsTallAsTheCanvas_FramesAsWithoutOne() =>
        Assert.That(PointOfInterest.Frame((1600, 400), (800, 200), (180, 180), viewHeight: 400),
            Is.EqualTo(PointOfInterest.Frame((1600, 400), (800, 200), (180, 180))));
}
