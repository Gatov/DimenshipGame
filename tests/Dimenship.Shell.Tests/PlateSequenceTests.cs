using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class PlateSequenceTests
{
    // A fixed pace, the shipped one before its trace was halved, so tuning the default moves no number in these rules.
    private static readonly PlatePace Pace = new(700, 150, 1800);

    [Test]
    public void TheIntro_TracesArtOne_ThenItsSentence_ThenHolds_ThenArtTwo()
    {
        Assert.That(PlateSequence.At(Pace, 4, 4, 0), Is.EqualTo(new PlateMoment(0, 0, 0, false)));
        Assert.That(PlateSequence.At(Pace, 4, 4, 350).TracePermille, Is.EqualTo(500));
        Assert.That(PlateSequence.At(Pace, 4, 4, 700), Is.EqualTo(new PlateMoment(0, 1000, 0, false)));
        Assert.That(PlateSequence.At(Pace, 4, 4, 775), Is.EqualTo(new PlateMoment(0, 1000, 500, false)));
        Assert.That(PlateSequence.At(Pace, 4, 4, 850), Is.EqualTo(new PlateMoment(0, 1000, 1000, false)));
        Assert.That(PlateSequence.At(Pace, 4, 4, 2649), Is.EqualTo(new PlateMoment(0, 1000, 1000, false, 1799)));
        Assert.That(PlateSequence.At(Pace, 4, 4, 2650), Is.EqualTo(new PlateMoment(1, 0, 0, false)));
    }

    [Test]
    public void TheHold_IsCountedFromTheSentenceBeingWhole_AndNotBefore()
    {
        Assert.That(PlateSequence.At(Pace, 4, 4, 849).HoldMs, Is.EqualTo(0));
        Assert.That(PlateSequence.At(Pace, 4, 4, 850).HoldMs, Is.EqualTo(0));
        Assert.That(PlateSequence.At(Pace, 4, 4, 1850).HoldMs, Is.EqualTo(1000));
        Assert.That(PlateSequence.At(Pace, 4, 4, 2650).HoldMs, Is.EqualTo(0));
    }

    [Test]
    public void AShift_PlaysInItsOwnStepsHold_AfterTheDelay_AndIsWholeOnceThatStepIsPast()
    {
        // The third drawing's step starts at two steps of 850 + 1800, and its sentence is whole 850 later.
        var whole = (2 * 2650) + 850;

        Assert.That(PlateShift.Permille(PlateSequence.At(Pace, 4, 4, whole - 1), 2), Is.EqualTo(0));
        Assert.That(PlateShift.Permille(PlateSequence.At(Pace, 4, 4, whole + PlateShift.DelayMs), 2), Is.EqualTo(0));
        Assert.That(PlateShift.Permille(PlateSequence.At(Pace, 4, 4, whole + PlateShift.DelayMs + (PlateShift.ShiftMs / 2)), 2), Is.EqualTo(500));
        Assert.That(PlateShift.Permille(PlateSequence.At(Pace, 4, 4, whole + PlateShift.DelayMs + PlateShift.ShiftMs), 2), Is.EqualTo(1000));
        Assert.That(PlateShift.Permille(PlateSequence.At(Pace, 4, 4, 3 * 2650), 2), Is.EqualTo(1000));
        Assert.That(PlateShift.Permille(PlateSequence.At(Pace, 4, 4, whole), 3), Is.EqualTo(0));
        Assert.That(PlateShift.Permille(PlateSequence.At(Pace, 4, 4, long.MaxValue), 2), Is.EqualTo(1000));
    }

    [Test]
    public void TheDefaultHold_IsLongEnoughForAShiftToFinishBeforeTheNextStep()
    {
        Assert.That(PlatePace.Default.HoldMs, Is.GreaterThanOrEqualTo(PlateShift.DelayMs + PlateShift.ShiftMs));
    }

    [Test]
    public void TheLastStep_HasNoHold()
    {
        Assert.That(PlateSequence.Total(Pace, 4, 4), Is.EqualTo((4 * 850) + (3 * 1800)));
    }

    [Test]
    public void MoreLinesThanArts_ShowTheExtraLinesWithNoTrace()
    {
        Assert.That(PlateSequence.Total(Pace, 1, 2), Is.EqualTo(850 + 1800 + 150));

        var moment = PlateSequence.At(Pace, 1, 2, 2650);

        Assert.That(moment.Step, Is.EqualTo(1));
        Assert.That(moment.TracePermille, Is.EqualTo(1000));
        Assert.That(moment.FlickerPermille, Is.EqualTo(0));
        Assert.That(PlateSequence.At(Pace, 1, 2, 2725).FlickerPermille, Is.EqualTo(500));
    }

    [Test]
    public void MoreArtsThanLines_TraceTheExtraArtsWithNoNewLine()
    {
        Assert.That(PlateSequence.Total(Pace, 3, 1), Is.EqualTo(850 + 1800 + 700 + 1800 + 700));

        var tracing = PlateSequence.At(Pace, 3, 1, 2650 + 350);
        var traced = PlateSequence.At(Pace, 3, 1, 2650 + 700);

        Assert.That(tracing, Is.EqualTo(new PlateMoment(1, 500, 0, false)));
        Assert.That(traced, Is.EqualTo(new PlateMoment(1, 1000, 1000, false)));
    }

    [Test]
    public void NoArtAndNoLines_IsDoneAtOnce()
    {
        Assert.That(PlateSequence.Total(Pace, 0, 0), Is.EqualTo(0));
        Assert.That(PlateSequence.At(Pace, 0, 0, 0).Done, Is.True);
    }

    [Test]
    public void AtTheTotal_ItIsDone_OneStepPastTheLast()
    {
        var total = PlateSequence.Total(Pace, 4, 4);

        Assert.That(PlateSequence.At(Pace, 4, 4, total - 1).Done, Is.False);
        Assert.That(PlateSequence.At(Pace, 4, 4, total - 1).Step, Is.EqualTo(3));
        Assert.That(PlateSequence.At(Pace, 4, 4, total), Is.EqualTo(new PlateMoment(4, 1000, 1000, true)));
        Assert.That(PlateSequence.At(Pace, 4, 4, total + 99999), Is.EqualTo(new PlateMoment(4, 1000, 1000, true)));
    }

    [Test]
    public void ANegativeElapsed_ReadsAsTheStart()
    {
        Assert.That(PlateSequence.At(Pace, 2, 2, -10), Is.EqualTo(PlateSequence.At(Pace, 2, 2, 0)));
    }

    [Test]
    public void AStageOfNoLength_IsSkipped_AndReadsAThousandOncePassed()
    {
        var pace = new PlatePace(0, 150, 100);

        Assert.That(PlateSequence.At(pace, 2, 2, 0), Is.EqualTo(new PlateMoment(0, 1000, 0, false)));
    }

    [Test]
    public void AChatsLine_StaysAsLongAsItTakesToRead()
    {
        Assert.That(ChatPace.HoldMs(0), Is.EqualTo(1_200));
        Assert.That(ChatPace.HoldMs(1), Is.EqualTo(1_200));
        Assert.That(ChatPace.HoldMs(26), Is.EqualTo(1_200));
        Assert.That(ChatPace.HoldMs(27), Is.EqualTo(1_215));
        Assert.That(ChatPace.HoldMs(80), Is.EqualTo(3_600));
    }

    [Test]
    public void EachLine_HoldsItsOwnTime_AndTheLastHoldsNone()
    {
        var holds = new[] { 1_200, 3_600, 9_999 };

        Assert.That(PlateSequence.Total(Pace, 1, 3, holds), Is.EqualTo(700 + (3 * 150) + 1_200 + 3_600));

        Assert.That(PlateSequence.At(Pace, 1, 3, 700 + 150 + 1_199, holds).Step, Is.EqualTo(0));
        Assert.That(PlateSequence.At(Pace, 1, 3, 700 + 150 + 1_200, holds).Step, Is.EqualTo(1));
        Assert.That(PlateSequence.At(Pace, 1, 3, 700 + 300 + 1_200 + 3_599, holds).Step, Is.EqualTo(1));
        Assert.That(PlateSequence.At(Pace, 1, 3, 700 + 300 + 1_200 + 3_600, holds).Step, Is.EqualTo(2));

        var total = PlateSequence.Total(Pace, 1, 3, holds);
        Assert.That(PlateSequence.At(Pace, 1, 3, total - 1, holds).Done, Is.False);
        Assert.That(PlateSequence.At(Pace, 1, 3, total, holds).Done, Is.True);
        Assert.That(PlateSequence.At(Pace, 1, 3, long.MaxValue, holds).Done, Is.True);
    }

    [Test]
    public void WithNoHoldsGiven_ThePlateIsTimedAsBefore()
    {
        Assert.That(PlateSequence.Total(Pace, 4, 4, null), Is.EqualTo(PlateSequence.Total(Pace, 4, 4)));

        // A step past the end of the list holds as a plate's does, so a short list cannot run a line away.
        Assert.That(PlateSequence.Total(Pace, 0, 3, new[] { 1_000 }), Is.EqualTo((3 * 150) + 1_000 + 1_800));
    }
}
