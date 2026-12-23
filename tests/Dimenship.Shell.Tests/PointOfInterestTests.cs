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

    // Follow: a 400 x 200 window at (600, 100) on a 1600 x 400 canvas, a margin of a quarter, so the
    // focus may wander between x 700 and 900 and y 150 and 250 before the window moves.
    private static readonly (int X, int Y, int Width, int Height) Window = (600, 100, 400, 200);

    [Test] public void Follow_AFocusInsideTheMargins_LeavesTheWindowWhereItIs() =>
        Assert.That(PointOfInterest.Follow((1600, 400), Window, (880, 160), 250), Is.EqualTo(Window));
    [Test] public void Follow_AFocusOnTheMargin_StillLeavesTheWindow() =>
        Assert.That(PointOfInterest.Follow((1600, 400), Window, (900, 250), 250), Is.EqualTo(Window));
    [Test] public void Follow_AFocusPastTheRightMargin_MovesTheWindowJustEnough() =>
        Assert.That(PointOfInterest.Follow((1600, 400), Window, (950, 200), 250), Is.EqualTo((650, 100, 400, 200)));
    [Test] public void Follow_AFocusPastTheLeftAndTopMargins_MovesTheWindowJustEnoughBothWays() =>
        Assert.That(PointOfInterest.Follow((1600, 400), Window, (640, 120), 250), Is.EqualTo((540, 70, 400, 200)));
    [Test] public void Follow_NeverMovesTheWindowOffTheCanvas() =>
        Assert.That(PointOfInterest.Follow((1600, 400), Window, (1590, 390), 250), Is.EqualTo((1200, 200, 400, 200)));
    [Test] public void Follow_AWindowAsWideAsTheCanvas_StaysAtItsEdge() =>
        Assert.That(PointOfInterest.Follow((1600, 400), (0, 100, 1600, 200), (10, 200), 250), Is.EqualTo((0, 100, 1600, 200)));
    [Test] public void Hold_ASpanInTheWindow_LeavesItWhereItIs_EvenWithTheFocusInTheMargin() =>
        Assert.That(PointOfInterest.Hold((1600, 400), Window, (640, 200), (610, 990), 250), Is.EqualTo(Window));
    [Test] public void Hold_ASpanPastAnEdge_MovesTheWindowJustEnough() => Assert.Multiple(() =>
    {
        Assert.That(PointOfInterest.Hold((1600, 400), Window, (700, 200), (680, 1050), 250), Is.EqualTo((650, 100, 400, 200)));
        Assert.That(PointOfInterest.Hold((1600, 400), Window, (700, 200), (520, 720), 250), Is.EqualTo((520, 100, 400, 200)));
    });
    [Test] public void Hold_ASpanTooWideForTheWindow_FollowsTheFocus() =>
        Assert.That(PointOfInterest.Hold((1600, 400), Window, (950, 200), (650, 1300), 250),
            Is.EqualTo(PointOfInterest.Follow((1600, 400), Window, (950, 200), 250)));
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
