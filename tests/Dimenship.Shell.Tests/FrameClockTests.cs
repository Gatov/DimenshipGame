using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class FrameClockTests
{
    [TestCase(0.016, ExpectedResult = 16L)]
    [TestCase(0.0334, ExpectedResult = 33L)]
    public long StepMs_IsTheDeltaInWholeMilliseconds(double delta) => FrameClock.StepMs(delta);

    [Test]
    public void StepMs_CapsAHitchAtOneHundred() =>
        Assert.That(FrameClock.StepMs(0.5), Is.EqualTo(FrameClock.MaxStepMs).And.EqualTo(100));

    [Test]
    public void StepMs_NeverRunsBackwards() => Assert.That(FrameClock.StepMs(-0.01), Is.EqualTo(0));
}
