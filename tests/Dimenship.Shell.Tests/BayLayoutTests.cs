using NUnit.Framework;

namespace Dimenship.Shell.Tests;

/// <summary>
/// Where a craft's bays stand on the launch holoscreen (launch holoscreen spec, Decision 6): the
/// sidecar's two authored boxes, a second column to port for bays 3 and 4, and a strip of slots past
/// four. Over a sidecar shaped like the shipped one, with anchors for four bays.
/// </summary>
public class BayLayoutTests
{
    private const int BoxW = 120;
    private const int BoxH = 100;
    private const int Gap = 8;

    private static readonly FrameArt Craft = new(
        "craft",
        "craft.svg",
        (128, 128),
        new[]
        {
            new FrameArtSocket("bay_1", (44, 29), (-86, -10)),
            new FrameArtSocket("bay_2", (44, 99), (-86, 138)),
            new FrameArtSocket("bay_3", (40, 50), (0, 0)),
            new FrameArtSocket("bay_4", (40, 78), (0, 0)),
        });

    [Test]
    public void TwoBays_AreTheAuthoredBoxes()
    {
        var plan = BayLayout.Place(Craft, 2, BoxW, BoxH, Gap);

        Assert.That(plan.Bays, Is.EqualTo(new[]
        {
            new BayPlacement(1, (-86, -10), (44, 29), null),
            new BayPlacement(2, (-86, 138), (44, 99), null),
        }));
        Assert.That(plan.Problems, Is.Empty);
    }

    /// <summary>
    /// The second column stands a box and a gap further to port at the first column's heights, and
    /// takes each bay's own anchor; the box the sidecar authors for bays 3 and 4 is not read, because
    /// the rule places them and two answers to where a box belongs would be one too many.
    /// </summary>
    [Test]
    public void ThreeAndFour_StandInASecondColumnToPort()
    {
        var plan = BayLayout.Place(Craft, 4, BoxW, BoxH, Gap);

        Assert.That(plan.Bays.Select(b => b.Bay), Is.EqualTo(new[] { 1, 2, 3, 4 }));
        Assert.That(plan.Bays[2], Is.EqualTo(new BayPlacement(3, (-86 - BoxW - Gap, -10), (40, 50), null)));
        Assert.That(plan.Bays[3], Is.EqualTo(new BayPlacement(4, (-86 - BoxW - Gap, 138), (40, 78), null)));
        Assert.That(plan.Bays.Take(2).Select(b => b.Box), Is.EqualTo(new (int, int)?[] { (-86, -10), (-86, 138) }));
    }

    [Test]
    public void ThreeBays_AddOnlyBayThree()
    {
        var plan = BayLayout.Place(Craft, 3, BoxW, BoxH, Gap);

        Assert.That(plan.Bays.Select(b => b.Bay), Is.EqualTo(new[] { 1, 2, 3 }));
        Assert.That(plan.Bays[2].Box, Is.EqualTo(((int, int)?)(-86 - BoxW - Gap, -10)));
    }

    [Test]
    public void FiveBays_AreAStripOfSlots()
    {
        var plan = BayLayout.Place(Craft, 5, BoxW, BoxH, Gap);

        Assert.That(plan.Bays, Is.EqualTo(Enumerable.Range(0, 5).Select(i => new BayPlacement(i + 1, null, null, i))));
        Assert.That(plan.Problems, Is.Empty);
    }

    [Test]
    public void ABayWithNoAnchor_IsAProblem()
    {
        var two = Craft with { Sockets = Craft.Sockets.Take(2).ToList() };

        var plan = BayLayout.Place(two, 3, BoxW, BoxH, Gap);

        Assert.That(plan.Bays[2], Is.EqualTo(new BayPlacement(3, null, null, null)));
        Assert.That(plan.Problems, Is.EqualTo(new[] { new StageProblem(StageProblemKind.NoAnchor, 2, 2) }));
    }

    /// <summary>
    /// The starboard side is the cradle, and the route to the site leaves from it: every box, the
    /// second column's included, ends before the craft's middle.
    /// </summary>
    [Test]
    public void NoBox_StandsStarboardOfTheCraft()
    {
        for (var bays = 1; bays <= 4; bays++)
        {
            var plan = BayLayout.Place(Craft, bays, BoxW, BoxH, Gap);

            foreach (var bay in plan.Bays)
            {
                Assert.That(bay.Box!.Value.X + (BoxW / 2), Is.LessThan(Craft.Canvas.W / 2), $"bay {bay.Bay} of {bays}");
            }
        }
    }

    /// <summary>A collision is reported by bay, as <see cref="StageGeometry.Problems"/> finds it, and nothing moves.</summary>
    [Test]
    public void BoxesThatOverlap_AreReported_AndStayWhereTheRulePutsThem()
    {
        var tall = BayLayout.Place(Craft, 2, BoxW, 200, Gap);

        Assert.That(tall.Problems, Does.Contain(new StageProblem(StageProblemKind.BoxesOverlap, 0, 1)));
        Assert.That(tall.Bays.Select(b => b.Box), Is.EqualTo(new (int, int)?[] { (-86, -10), (-86, 138) }));
    }
}
