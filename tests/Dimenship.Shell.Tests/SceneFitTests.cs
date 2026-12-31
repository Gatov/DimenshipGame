using NUnit.Framework;

namespace Dimenship.Shell.Tests;

/// <summary>How a window of a scene lands on the pixels of the view that shows it, with nothing rounded on the way.</summary>
public class SceneFitTests
{
    [TestCase(0, 0, 800, 200, 1600, 400)]
    [TestCase(-120.25, -51.5, 640.5, 320.25, 957, 478.5)]
    [TestCase(431.125, 17.75, 300, 300, 180, 180)]
    public void AWindowsCorners_AreTheViewsCorners(double x, double y, double width, double height, double across, double down)
    {
        var fit = SceneFit.Of(new FrameView(x, y, width, height), ((float)across, (float)down));

        var (left, top) = fit.Stage((float)x, (float)y);
        var (right, bottom) = fit.Stage((float)(x + width), (float)(y + height));
        Assert.That(new[] { left, top }, Is.All.EqualTo(0f).Within(0.01));
        Assert.That(right, Is.EqualTo(across).Within(0.01));
        Assert.That(bottom, Is.EqualTo(down).Within(0.01));
    }

    [Test]
    public void AWholeDrawing_IsLetterboxedAndCentred() =>
        Assert.That(SceneFit.Whole((1600, 300), (800f, 400f)), Is.EqualTo(new SceneFit(0.5f, 0f, 125f)));

    /// <summary>A console dragged shut: nothing to divide by, and nothing at infinity.</summary>
    [TestCase(0, 400)]
    [TestCase(800, 0)]
    public void AViewWithNoSize_HasNoScale(int width, int height) =>
        Assert.That(SceneFit.Whole((1600, 300), (width, height)), Is.EqualTo(new SceneFit(0f, 0f, 0f)));

    /// <summary>Never under the scale that is drawn, or a line would be magnified and soft.</summary>
    [TestCase(1.2345f, 1235)]
    [TestCase(0.5f, 500)]
    [TestCase(0f, 0)]
    public void ATexture_IsAskedForAtTheScaleRoundedUp(float scale, int permille) =>
        Assert.That(new SceneFit(scale, 0f, 0f).RasterPermille, Is.EqualTo(permille));
}
