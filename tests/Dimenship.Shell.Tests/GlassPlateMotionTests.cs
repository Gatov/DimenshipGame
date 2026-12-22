using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class GlassPlateMotionTests
{
    // Fixed paces, the shipped ones before their traces were halved, so tuning a pace moves no number in these rules.
    private static readonly GlassPace Glass = new(1000, 600, 200);
    private static readonly PlatePace Plate = new(700, 150, 1800);

    private static long Settles => GlassMotion.Total(Glass, hasArt: false);

    [Test]
    public void TheWhole_IsTheGlassWithNoTrace_ThenThePlate()
    {
        Assert.That(
            GlassPlateMotion.Total(Glass, Plate, 4, 4),
            Is.EqualTo(Glass.RiseMs + Glass.FlickerMs + PlateSequence.Total(Plate, 4, 4)));
    }

    [Test]
    public void WhileTheGlassRises_NothingOfThePlateIsDrawn()
    {
        var moment = GlassPlateMotion.At(Glass, Plate, 4, 4, Glass.RiseMs / 2);

        Assert.That(moment.Glass.Stage, Is.EqualTo(GlassStage.Rising));
        Assert.That(moment.Plate, Is.EqualTo(new PlateMoment(0, 0, 0, false)));
        Assert.That(moment.Done, Is.False);
    }

    [Test]
    public void WhileTheGlassFlickers_ThePlateStillWaits()
    {
        var moment = GlassPlateMotion.At(Glass, Plate, 4, 4, Glass.RiseMs + 1);

        Assert.That(moment.Glass.Stage, Is.EqualTo(GlassStage.Flickering));
        Assert.That(moment.Plate, Is.EqualTo(new PlateMoment(0, 0, 0, false)));
    }

    [Test]
    public void OnceTheGlassSettles_ThePlatePlaysFromItsStart()
    {
        Assert.That(GlassPlateMotion.At(Glass, Plate, 4, 4, Settles).Glass.Stage, Is.EqualTo(GlassStage.Settled));

        foreach (var into in new long[] { 0, 350, 775, 2650, 5000 })
        {
            Assert.That(
                GlassPlateMotion.At(Glass, Plate, 4, 4, Settles + into).Plate,
                Is.EqualTo(PlateSequence.At(Plate, 4, 4, into)),
                $"{into} ms into the plate");
        }
    }

    [Test]
    public void AtTheTotal_EverythingIsDone_AndALargeElapsedIsTheSame()
    {
        var end = GlassPlateMotion.At(Glass, Plate, 4, 4, GlassPlateMotion.Total(Glass, Plate, 4, 4));

        Assert.That(end.Done, Is.True);
        Assert.That(end.Glass, Is.EqualTo(new GlassMoment(GlassStage.Settled, 1000, 1000, 1000)));
        Assert.That(end.Plate, Is.EqualTo(new PlateMoment(4, 1000, 1000, true)));
        Assert.That(GlassPlateMotion.At(Glass, Plate, 4, 4, long.MaxValue), Is.EqualTo(end));
    }

    [Test]
    public void OneMillisecondBeforeTheTotal_IsNotDone()
    {
        Assert.That(GlassPlateMotion.At(Glass, Plate, 4, 4, GlassPlateMotion.Total(Glass, Plate, 4, 4) - 1).Done, Is.False);
    }

    [Test]
    public void ANegativeElapsed_ReadsAsTheStart()
    {
        Assert.That(
            GlassPlateMotion.At(Glass, Plate, 4, 4, -500),
            Is.EqualTo(GlassPlateMotion.At(Glass, Plate, 4, 4, 0)));
    }

    [Test]
    public void TheLaterPace_RisesFaster_AndPlaysTheSamePlate()
    {
        var later = GlassPace.Later;

        Assert.That(
            GlassPlateMotion.Total(later, Plate, 4, 4) - GlassPlateMotion.Total(Glass, Plate, 4, 4),
            Is.EqualTo(GlassMotion.Total(later, false) - GlassMotion.Total(Glass, false)));
    }

    [Test]
    public void AChatOnGlass_PlaysTheSameHolds_AfterTheRise()
    {
        var holds = new[] { 1_200, 3_600 };

        Assert.That(
            GlassPlateMotion.Total(Glass, Plate, 1, 3, holds),
            Is.EqualTo(Settles + PlateSequence.Total(Plate, 1, 3, holds)));
        foreach (var into in new long[] { 0, 850, 2_049, 2_050, 5_800, 5_801 })
        {
            Assert.That(
                GlassPlateMotion.At(Glass, Plate, 1, 3, Settles + into, holds).Plate,
                Is.EqualTo(PlateSequence.At(Plate, 1, 3, into, holds)),
                $"{into} ms after the glass settles");
        }
    }
}
