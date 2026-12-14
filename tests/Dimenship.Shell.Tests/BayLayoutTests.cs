using NUnit.Framework;

namespace Dimenship.Shell.Tests;

/// <summary>
/// Where a craft's bays stand on the launch holoscreen (launch holoscreen spec, Decision 6): the
/// sidecar's two authored boxes, a second column starboard of them for bays 3 and 4 (the 4-bay
/// mockup, Ruling TB5-1), and a strip of slots past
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
    /// The second column stands a box and a gap starboard of the first, at its heights, above and
    /// below the hull, and takes each bay's own anchor; the box the sidecar authors for bays 3 and 4
    /// is not read, because the rule places them and two answers to where a box belongs would be one
    /// too many.
    /// </summary>
    [Test]
    public void ThreeAndFour_StandInASecondColumnStarboardOfOneAndTwo()
    {
        var plan = BayLayout.Place(Craft, 4, BoxW, BoxH, Gap);

        Assert.That(plan.Bays.Select(b => b.Bay), Is.EqualTo(new[] { 1, 2, 3, 4 }));
        Assert.That(plan.Bays[2], Is.EqualTo(new BayPlacement(3, (-86 + BoxW + Gap, -10), (40, 50), null)));
        Assert.That(plan.Bays[3], Is.EqualTo(new BayPlacement(4, (-86 + BoxW + Gap, 138), (40, 78), null)));
        Assert.That(plan.Bays.Take(2).Select(b => b.Box), Is.EqualTo(new (int, int)?[] { (-86, -10), (-86, 138) }));
    }

    [Test]
    public void ThreeBays_AddOnlyBayThree()
    {
        var plan = BayLayout.Place(Craft, 3, BoxW, BoxH, Gap);

        Assert.That(plan.Bays.Select(b => b.Bay), Is.EqualTo(new[] { 1, 2, 3 }));
        Assert.That(plan.Bays[2].Box, Is.EqualTo(((int, int)?)(-86 + BoxW + Gap, -10)));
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
    /// The route to the site leaves the craft's starboard face at mid-height: no box, the second
    /// column's included, overlaps the band from that face out toward the site at that height.
    /// </summary>
    [Test]
    public void NoBox_StandsAcrossTheRoute()
    {
        var mid = Craft.Canvas.H / 2;
        for (var bays = 1; bays <= 4; bays++)
        {
            var plan = BayLayout.Place(Craft, bays, BoxW, BoxH, Gap);

            foreach (var bay in plan.Bays)
            {
                var (x, y) = bay.Box!.Value;
                var acrossTheBand = x + (BoxW / 2) > Craft.Canvas.W && y - (BoxH / 2) < mid && y + (BoxH / 2) > mid;
                Assert.That(acrossTheBand, Is.False, $"bay {bay.Bay} of {bays}");
            }
        }
    }

    /// <summary>
    /// A craft drawn for four bays as the 4-bay mockup draws one, its hatches on the hull's top and
    /// bottom under and over the boxes, lays out with no collision: four boxes, four short leaders
    /// straight into the hull, none crossing another or another's box.
    /// </summary>
    [Test]
    public void AFourBayCraft_WithHatchesAboveAndBelowTheHull_HasNoProblems()
    {
        var craft = new FrameArt(
            "craft",
            "craft.svg",
            (128, 128),
            new[]
            {
                new FrameArtSocket("bay_1", (15, 30), (10, -40)),
                new FrameArtSocket("bay_2", (15, 98), (10, 168)),
                new FrameArtSocket("bay_3", (80, 30), (0, 0)),
                new FrameArtSocket("bay_4", (80, 98), (0, 0)),
            });

        var plan = BayLayout.Place(craft, 4, 60, 40, Gap);

        Assert.That(plan.Bays.Select(b => b.Box), Is.EqualTo(new (int, int)?[] { (10, -40), (10, 168), (78, -40), (78, 168) }));
        Assert.That(plan.Problems, Is.Empty);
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
