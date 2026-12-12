using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class ProjectionTimelineTests
{
    private static readonly ProjectionVariant[] Variants = Enum.GetValues<ProjectionVariant>();

    private static IEnumerable<int> Millis(int length) => Enumerable.Range(0, length + 21);

    private static int[] Parts(ProjectionFrame f) =>
        new[] { f.ScrimPermille, f.PlatePermille, f.LiftPermille, f.TiltPermille, f.SweepPermille, f.TextPermille };

    [Test]
    public void EveryOpening_EndsReady_AndASkipLandsOnTheSameFrame([ValueSource(nameof(Variants))] ProjectionVariant variant)
    {
        var length = ProjectionTimeline.Duration(variant);

        Assert.That(ProjectionTimeline.Opening(variant, length), Is.EqualTo(ProjectionTimeline.Ready));
        Assert.That(ProjectionTimeline.Opening(variant, length * 10), Is.EqualTo(ProjectionTimeline.Ready));
    }

    [Test]
    public void EveryPartButTheFlash_OnlyMovesTowardsSettled_WhileOpening([ValueSource(nameof(Variants))] ProjectionVariant variant)
    {
        var previous = Parts(ProjectionTimeline.Opening(variant, 0));
        foreach (var ms in Millis(ProjectionTimeline.Duration(variant)))
        {
            var parts = Parts(ProjectionTimeline.Opening(variant, ms));
            for (var i = 0; i < parts.Length; i++)
            {
                Assert.That(parts[i], Is.InRange(0, 1000), $"part {i} at {ms} ms");
                Assert.That(parts[i], Is.GreaterThanOrEqualTo(previous[i]), $"part {i} at {ms} ms");
            }

            previous = parts;
        }
    }

    [Test]
    public void WhileOpening_TheShellIsBlocked_ButNothingCanBePressedUntilTheTextIsIn(
        [ValueSource(nameof(Variants))] ProjectionVariant variant)
    {
        foreach (var ms in Millis(ProjectionTimeline.Duration(variant)))
        {
            var frame = ProjectionTimeline.Opening(variant, ms);
            Assert.That(frame.BlocksShell, Is.True, $"a click at {ms} ms must not reach a card");
            Assert.That(frame.ButtonsLive, Is.EqualTo(frame.TextPermille == 1000), $"at {ms} ms");
        }
    }

    [Test]
    public void TheFullOpening_RisesOnlyAfterItHasLifted_AndProjectsOnlyOnceUpright()
    {
        foreach (var ms in Millis(ProjectionTimeline.Duration(ProjectionVariant.Full)))
        {
            var frame = ProjectionTimeline.Opening(ProjectionVariant.Full, ms);
            if (frame.LiftPermille < 1000)
            {
                Assert.That(frame.TiltPermille, Is.Zero, $"at {ms} ms");
            }

            if (frame.TiltPermille < 1000)
            {
                Assert.That(frame.SweepPermille + frame.TextPermille, Is.Zero, $"nothing is drawn tilted, at {ms} ms");
            }
        }
    }

    [Test]
    public void TheFlash_RisesAndFallsBack_AfterThePlateIsUpright()
    {
        var flashes = Millis(ProjectionTimeline.Duration(ProjectionVariant.Full))
            .Select(ms => ProjectionTimeline.Opening(ProjectionVariant.Full, ms))
            .ToList();

        Assert.That(flashes.Max(f => f.FlashPermille), Is.EqualTo(1000));
        Assert.That(flashes.Where(f => f.FlashPermille > 0).All(f => f.TiltPermille == 1000), Is.True);
        Assert.That(ProjectionTimeline.Ready.FlashPermille, Is.Zero, "a settled panel is not still flashing");
    }

    [Test]
    public void TheFullOpening_LastsUnderASecond_AndTheOthersFarLess()
    {
        Assert.That(ProjectionTimeline.Duration(ProjectionVariant.Full), Is.LessThan(1000));
        Assert.That(ProjectionTimeline.Duration(ProjectionVariant.Short), Is.LessThan(ProjectionTimeline.Duration(ProjectionVariant.Full) / 2));
        Assert.That(ProjectionTimeline.Duration(ProjectionVariant.Reduced), Is.LessThanOrEqualTo(ProjectionTimeline.Duration(ProjectionVariant.Short)));
    }

    [Test]
    public void ReducedMotion_NeverMovesThePlate()
    {
        foreach (var ms in Millis(ProjectionTimeline.Duration(ProjectionVariant.Reduced)))
        {
            var opening = ProjectionTimeline.Opening(ProjectionVariant.Reduced, ms);
            var folding = ProjectionTimeline.Folding(ProjectionVariant.Reduced, ms);
            Assert.That((opening.LiftPermille, opening.TiltPermille, opening.SweepPermille), Is.EqualTo((1000, 1000, 1000)), $"at {ms} ms");
            Assert.That(opening.FlashPermille, Is.Zero, $"at {ms} ms");
            if (!folding.Done)
            {
                Assert.That((folding.LiftPermille, folding.TiltPermille), Is.EqualTo((1000, 1000)), $"at {ms} ms");
            }
        }
    }

    [Test]
    public void TheFold_ReleasesTheShellAtOnce_AndTakesTheContentWithIt([ValueSource(nameof(Variants))] ProjectionVariant variant)
    {
        var first = ProjectionTimeline.Folding(variant, 0);

        Assert.That(first.BlocksShell, Is.False, "a player who dismissed the panel is not held by it");
        Assert.That(first.ButtonsLive, Is.False);
        Assert.That(first.TextPermille + first.SweepPermille, Is.Zero, "nothing is drawn on a plate that tips");
    }

    [Test]
    public void TheFold_OnlyMovesTowardsGone_AndEndsThere([ValueSource(nameof(Variants))] ProjectionVariant variant)
    {
        var previous = Parts(ProjectionTimeline.Folding(variant, 0));
        foreach (var ms in Millis(ProjectionTimeline.FoldMs))
        {
            var parts = Parts(ProjectionTimeline.Folding(variant, ms));
            for (var i = 0; i < parts.Length; i++)
            {
                Assert.That(parts[i], Is.LessThanOrEqualTo(previous[i]), $"part {i} at {ms} ms");
            }

            previous = parts;
        }

        Assert.That(ProjectionTimeline.Folding(variant, ProjectionTimeline.FoldMs), Is.EqualTo(ProjectionTimeline.Gone));
    }

    [Test]
    public void TheFold_TipsBackToFlat_BeforeItShrinksIntoTheOrigin()
    {
        foreach (var ms in Millis(ProjectionTimeline.FoldMs))
        {
            var frame = ProjectionTimeline.Folding(ProjectionVariant.Full, ms);
            if (frame.LiftPermille < 1000)
            {
                Assert.That(frame.TiltPermille, Is.Zero, $"at {ms} ms");
            }
        }
    }

    [Test]
    public void TheFoldIsFasterThanTheOpeningItUndoes()
    {
        Assert.That(ProjectionTimeline.FoldMs, Is.LessThan(ProjectionTimeline.Duration(ProjectionVariant.Full) / 2));
    }
}
