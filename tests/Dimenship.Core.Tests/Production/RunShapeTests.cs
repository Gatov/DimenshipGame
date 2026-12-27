using Dimenship.Core.Production;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Production;

/// <summary>The arithmetic of a run (batch size spec, Decisions 3, 5 and 6), on the numbers of the factory that ships.</summary>
[TestFixture]
public class RunShapeTests
{
    private static RunShape Factory(long energy) => new(energy, 8, 2_400);

    [TestCase(150, 16, TestName = "AFullRun_OfComponents")]
    [TestCase(600, 4, TestName = "AFullRun_OfModules")]
    [TestCase(2_400, 1, TestName = "AFullRun_OfBulkheads")]
    [TestCase(4_800, 1, TestName = "AFullRun_OfWhatNeedsMoreThanARun_IsStillOne")]
    [TestCase(48, 50, TestName = "AFullRun_OfMetal")]
    [TestCase(700, 3, TestName = "AFullRun_IsRoundedDown_SinceAMachineDeliversNoMoreThanItHas")]
    [TestCase(0, 1, TestName = "AFullRun_OfWhatTakesNoEnergy_IsOne")]
    public void AFullRun_IsWhatTheMachinesEnergyMakes(long energy, int lots) =>
        Assert.That(Factory(energy).FullRun, Is.EqualTo(lots));

    [TestCase(150, 1, 8)]
    [TestCase(150, 16, 8)]
    [TestCase(4_800, 1, 16)]
    [TestCase(7_200, 1, 24)]
    [TestCase(2_500, 1, 9)]
    [TestCase(0, 1, 8)]
    public void ARun_TakesTheMachinesTime_AndLongerOnlyForOneThingTooBigForIt(long energy, int lots, long ticks) =>
        Assert.That(Factory(energy).TicksOf(lots), Is.EqualTo(ticks));

    [Test]
    public void AFinishedRun_HasDrawnExactlyItsEnergy_HoweverTheTicksDivideIt()
    {
        var shape = Factory(150);
        Assert.Multiple(() =>
        {
            Assert.That(shape.ChargedBy(3, 0), Is.Zero);
            Assert.That(shape.ChargedBy(3, 1), Is.EqualTo(56), "450 over 8 ticks, rounded down until the last");
            Assert.That(shape.ChargedBy(3, shape.TicksOf(3)), Is.EqualTo(450));
        });
    }

    [TestCase(16, 10, 99, 0, TestName = "ALoad_ForLessThanTheRunAskedFor_BringsNothing")]
    [TestCase(40, 35, 99, 32, TestName = "ALoad_OfPartOfAJob_BringsWholeRuns")]
    [TestCase(40, 40, 99, 40, TestName = "ALoad_OfAllOfAJob_BringsTheShortRunToo")]
    [TestCase(4, 3, 99, 0, TestName = "ALoad_ForASmallJobNotAllThere_BringsNothing")]
    [TestCase(4, 9, 99, 4, TestName = "ALoad_NeverBringsMoreThanWasAsked")]
    [TestCase(40, 40, 20, 16, TestName = "ALoad_IsHeldToWhatFits_AsToWhatIsThere")]
    public void ALoad_BringsAllOfAJob_OrWholeRunsOfIt(int asked, long covered, int fits, int brings) =>
        Assert.That(Factory(150).Load(asked, covered, fits), Is.EqualTo(brings));

    [TestCase(150, 20, 16)]
    [TestCase(150, 100, 56)]
    [TestCase(4_800, 2, 32)]
    public void ManyRuns_TakeTheTimeOfEach_TheShortOneIncluded(long energy, long lots, long ticks) =>
        Assert.That(Factory(energy).TicksFor(lots), Is.EqualTo(ticks));
}
