using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class GlassMotionTests
{
    /// <summary>
    /// The pace these rules are worked against: the first pace as it was tuned before its trace was halved, fixed here so
    /// a tuning of <see cref="GlassPace.First"/> moves no number in a test about the stages' order and shares.
    /// </summary>
    private static readonly GlassPace Pace = new(1000, 600, 200);

    private static readonly (float X, float Y, float W, float H) Target = (100f, 200f, 400f, 300f);

    private static (float X, float Y)[] TargetCorners =>
        new[] { (100f, 200f), (500f, 200f), (500f, 500f), (100f, 500f) };

    [Test]
    public void TheStages_RunRiseThenTraceThenFlicker_AtTheFirstPace()
    {
        var pace = Pace;

        var start = GlassMotion.At(pace, true, 0);
        var traceStart = GlassMotion.At(pace, true, 1000);
        var flickerStart = GlassMotion.At(pace, true, 1600);
        var end = GlassMotion.At(pace, true, 1800);

        Assert.That(start, Is.EqualTo(new GlassMoment(GlassStage.Rising, 0, 0, 0)));
        Assert.That(traceStart, Is.EqualTo(new GlassMoment(GlassStage.Tracing, 1000, 0, 0)));
        Assert.That(flickerStart, Is.EqualTo(new GlassMoment(GlassStage.Flickering, 1000, 1000, 0)));
        Assert.That(end, Is.EqualTo(new GlassMoment(GlassStage.Settled, 1000, 1000, 1000)));
    }

    [Test]
    public void TheStages_ReadTheirShareOfTheirOwnTime_WhileTheyRun()
    {
        var pace = Pace;

        Assert.That(GlassMotion.At(pace, true, 500).RisePermille, Is.EqualTo(500));
        Assert.That(GlassMotion.At(pace, true, 1300).TracePermille, Is.EqualTo(500));
        Assert.That(GlassMotion.At(pace, true, 1700).FlickerPermille, Is.EqualTo(500));
    }

    [Test]
    public void WithNoArt_TheTraceTakesNoTime()
    {
        Assert.That(GlassMotion.Total(Pace, false), Is.EqualTo(1200));
        Assert.That(GlassMotion.Total(Pace, true), Is.EqualTo(1800));

        var moment = GlassMotion.At(Pace, false, 1000);

        Assert.That(moment.Stage, Is.EqualTo(GlassStage.Flickering));
        Assert.That(moment.TracePermille, Is.EqualTo(1000));
    }

    [Test]
    public void AStageOfNoLength_IsSkipped_AndReadsAThousandOncePassed()
    {
        var pace = new GlassPace(500, 0, 100);

        Assert.That(GlassMotion.Total(pace, true), Is.EqualTo(600));
        Assert.That(GlassMotion.At(pace, true, 500).Stage, Is.EqualTo(GlassStage.Flickering));
        Assert.That(GlassMotion.At(pace, true, 500).TracePermille, Is.EqualTo(1000));
        Assert.That(GlassMotion.At(new GlassPace(0, 0, 0), true, 0).Stage, Is.EqualTo(GlassStage.Settled));
    }

    [Test]
    public void TheLaterPace_IsAboutHalfTheFirst()
    {
        Assert.That(
            GlassMotion.Total(GlassPace.Later, true) * 2,
            Is.LessThanOrEqualTo(GlassMotion.Total(GlassPace.First, true) + 100));
    }

    [Test]
    public void PastTheTotal_ItIsSettled_WithEverythingAtAThousand()
    {
        var settled = new GlassMoment(GlassStage.Settled, 1000, 1000, 1000);

        Assert.That(GlassMotion.At(Pace, true, 1801), Is.EqualTo(settled));
        Assert.That(GlassMotion.At(Pace, true, 1_000_000), Is.EqualTo(settled));
    }

    [Test]
    public void ANegativeElapsed_ReadsAsTheStart()
    {
        Assert.That(
            GlassMotion.At(Pace, true, -500),
            Is.EqualTo(GlassMotion.At(Pace, true, 0)));
    }

    [Test]
    public void TheSlab_LandsExactlyOnItsTarget()
    {
        Assert.That(GlassMotion.Slab(Target, 300f, 1000), Is.EqualTo(TargetCorners));
    }

    [Test]
    public void TheSlab_StartsBelowItsTarget_TiltedBack()
    {
        var corners = GlassMotion.Slab(Target, 300f, 0);
        var (tl, tr, br, bl) = (corners[0], corners[1], corners[2], corners[3]);

        Assert.That(br.Y, Is.GreaterThan(Target.Y + Target.H));
        Assert.That(bl.Y, Is.EqualTo(br.Y));
        Assert.That(tr.X - tl.X, Is.LessThan(br.X - bl.X));
        Assert.That(br.Y - tr.Y, Is.LessThan(Target.H));
        Assert.That(bl.X, Is.EqualTo(Target.X));
        Assert.That(br.X, Is.EqualTo(Target.X + Target.W));
    }

    [Test]
    public void TheSlab_OnlyEverRisesAndOpens_AsTheRiseGoesOn()
    {
        var previous = GlassMotion.Slab(Target, 300f, 0);

        for (var rise = 10; rise <= 1000; rise += 10)
        {
            var corners = GlassMotion.Slab(Target, 300f, rise);

            Assert.That(corners[2].Y, Is.LessThanOrEqualTo(previous[2].Y), $"bottom at {rise}");
            Assert.That(corners[1].X - corners[0].X, Is.GreaterThanOrEqualTo(previous[1].X - previous[0].X), $"top width at {rise}");
            Assert.That(corners[2].Y - corners[1].Y, Is.GreaterThanOrEqualTo(previous[2].Y - previous[1].Y), $"height at {rise}");

            previous = corners;
        }
    }

    [Test]
    public void EveryRow_IsLitAtTheEndOfTheFlicker_AndNoneAtItsStart()
    {
        for (var rows = 1; rows <= 8; rows++)
        {
            for (var row = 0; row < rows; row++)
            {
                Assert.That(GlassMotion.FlickerOn(1000, row, rows), Is.True, $"row {row} of {rows} at 1000");
                Assert.That(GlassMotion.FlickerOn(0, row, rows), Is.False, $"row {row} of {rows} at 0");
            }
        }
    }

    [Test]
    public void ARow_IsOnForAWhile_OffForAMoment_ThenOn()
    {
        // Row 0 of 2 starts at 0 and row 1 at 250.
        Assert.That(GlassMotion.FlickerOn(100, 0, 2), Is.True);
        Assert.That(GlassMotion.FlickerOn(149, 0, 2), Is.True);
        Assert.That(GlassMotion.FlickerOn(150, 0, 2), Is.False);
        Assert.That(GlassMotion.FlickerOn(249, 0, 2), Is.False);
        Assert.That(GlassMotion.FlickerOn(250, 0, 2), Is.True);
        Assert.That(GlassMotion.FlickerOn(249, 1, 2), Is.False);
        Assert.That(GlassMotion.FlickerOn(250, 1, 2), Is.True);
    }

    [Test]
    public void AnEarlierRow_LightsBeforeALaterOne()
    {
        // At 100 the first of eight rows is lit and the last (which starts at 437) is not yet.
        Assert.That(GlassMotion.FlickerOn(100, 0, 8), Is.True);
        Assert.That(GlassMotion.FlickerOn(100, 7, 8), Is.False);
    }

    [Test]
    public void NoRows_AreOnlyEverOn_AtTheEnd()
    {
        Assert.That(GlassMotion.FlickerOn(1000, 0, 0), Is.True);
        Assert.That(GlassMotion.FlickerOn(999, 0, 0), Is.False);
    }
}
