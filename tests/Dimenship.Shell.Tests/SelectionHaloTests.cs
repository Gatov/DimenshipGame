using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class SelectionHaloTests
{
    [Test]
    public void AtTheMomentOfSelection_TheHaloIsAtFullStrength() =>
        Assert.That(SelectionHalo.StrengthPermille(0), Is.EqualTo(1000));

    [Test]
    public void AtTheEndOfThePulse_ItIsSteady() =>
        Assert.That(SelectionHalo.StrengthPermille(SelectionHalo.PulseMs), Is.EqualTo(SelectionHalo.SteadyPermille));

    [Test]
    public void LongAfter_ItStaysSteady() =>
        Assert.That(SelectionHalo.StrengthPermille(60_000), Is.EqualTo(SelectionHalo.SteadyPermille));

    [Test]
    public void ThePulse_NeverRisesAgain()
    {
        var previous = SelectionHalo.StrengthPermille(0);

        for (var ms = 10; ms <= SelectionHalo.PulseMs; ms += 10)
        {
            var strength = SelectionHalo.StrengthPermille(ms);
            Assert.That(strength, Is.LessThanOrEqualTo(previous), $"at {ms} ms");
            previous = strength;
        }
    }

    [Test]
    public void ThePulse_FallsLinearly_HalfwayIsHalfwayBetween() =>
        Assert.That(
            SelectionHalo.StrengthPermille(SelectionHalo.PulseMs / 2),
            Is.EqualTo((1000 + SelectionHalo.SteadyPermille) / 2));

    [Test]
    public void ANegativeTime_IsTheMomentOfSelection() =>
        Assert.That(SelectionHalo.StrengthPermille(-250), Is.EqualTo(SelectionHalo.StrengthPermille(0)));
}
