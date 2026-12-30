using NUnit.Framework;

namespace Dimenship.Shell.Tests;

/// <summary>
/// Where a replay's lanes stand and when they are shown at all (trip simulation spec, Decision 13; look A of
/// <c>docs/art/trip-simulation/</c>).
/// </summary>
public class ReplayLaneLayoutTests
{
    [Test]
    public void TheBand_IsAsTallAsItsLanesNeed_AndNoTaller()
    {
        Assert.That(ReplayLaneLayout.Height(0), Is.Zero, "no bot, no band");
        Assert.That(ReplayLaneLayout.Height(1), Is.EqualTo(8 + 10));
        Assert.That(ReplayLaneLayout.Height(2), Is.EqualTo(8 + 10 + 4 + 10));
        Assert.That(ReplayLaneLayout.Height(4), Is.EqualTo(8 + 4 * 10 + 3 * 4));
    }

    [Test]
    public void PastFourBots_TheLanesAreThinner_SoEightStandWhereFiveWould()
    {
        Assert.That(ReplayLaneLayout.Compact(4), Is.False);
        Assert.That(ReplayLaneLayout.Compact(5), Is.True);
        Assert.That(ReplayLaneLayout.Height(5), Is.EqualTo(8 + 5 * 6 + 4 * 3));
        Assert.That(ReplayLaneLayout.Height(8), Is.EqualTo(8 + 8 * 6 + 7 * 3));
        Assert.That(ReplayLaneLayout.Height(8), Is.LessThan(ReplayLaneLayout.Height(4) + 20));
    }

    [Test]
    public void ALanesTop_FollowsTheOneBefore_ByItsHeightAndTheGap()
    {
        Assert.That(ReplayLaneLayout.LaneTop(0, 2), Is.EqualTo(4));
        Assert.That(ReplayLaneLayout.LaneTop(1, 2), Is.EqualTo(4 + 10 + 4));
        Assert.That(ReplayLaneLayout.LaneTop(7, 8), Is.EqualTo(4 + 7 * 9));
        Assert.That(ReplayLaneLayout.LaneTop(7, 8) + ReplayLaneLayout.LaneHeight(8) + 4, Is.EqualTo(ReplayLaneLayout.Height(8)), "the last lane ends a margin above the band's foot");
    }

    /// <summary>The scene keeps its least height: the lanes are given up whole before any of the scene is.</summary>
    [Test]
    public void WhereTheSceneWouldBeLeftUnderItsLeast_TheLanesAreNotShown()
    {
        var two = ReplayLaneLayout.Height(2);
        var eight = ReplayLaneLayout.Height(8);

        const int line = ReplayLaneLayout.SentenceLine;

        Assert.That(ReplayLaneLayout.HeightIn(ReplayLaneLayout.SceneLeast + two + line, 2), Is.EqualTo(two), "just room for both and their sentence");
        Assert.That(ReplayLaneLayout.HeightIn(ReplayLaneLayout.SceneLeast + two + line - 1, 2), Is.Zero, "a unit short: none of the lanes, and never some of them");
        Assert.That(ReplayLaneLayout.HeightIn(ReplayLaneLayout.SceneLeast + eight + line, 8), Is.EqualTo(eight));
        Assert.That(ReplayLaneLayout.HeightIn(ReplayLaneLayout.SceneLeast + eight + line - 1, 8), Is.Zero);
        Assert.That(ReplayLaneLayout.HeightIn(ReplayLaneLayout.SceneLeast + two + line, 8), Is.Zero, "room for two is not room for eight");
        Assert.That(ReplayLaneLayout.HeightIn(1000, 0), Is.Zero);
        Assert.That(ReplayLaneLayout.HeightIn(0, 2), Is.Zero);
    }

    /// <summary>The strip of a simulation's fights is the only way to another of them, so where the console is short the lanes go before it.</summary>
    [Test]
    public void TheStripOfFights_GoesLast()
    {
        const int least = ReplayLaneLayout.SceneLeast + ReplayLaneLayout.SwarmLine;

        Assert.That(ReplayLaneLayout.SwarmLineIn(1000), Is.EqualTo(ReplayLaneLayout.SwarmLine));
        Assert.That(ReplayLaneLayout.SwarmLineIn(least), Is.EqualTo(ReplayLaneLayout.SwarmLine));
        Assert.That(ReplayLaneLayout.HeightIn(least - ReplayLaneLayout.SwarmLineIn(least), 1), Is.Zero, "no room for one lane beside it");
        Assert.That(ReplayLaneLayout.SwarmLineIn(least - 1), Is.Zero, "the picture keeps its least height");
        Assert.That(ReplayLaneLayout.SwarmLineIn(0), Is.Zero);
    }

    /// <summary>
    /// The sentence under the lanes is about a place on them, so it has room wherever they have and goes when they go:
    /// lanes that kept their height where the sentence did not fit would leave the scene under its least.
    /// </summary>
    [Test]
    public void TheLanes_AreShownOnlyWhereTheirSentenceFitsToo()
    {
        var two = ReplayLaneLayout.Height(2);

        Assert.That(ReplayLaneLayout.SentenceLine, Is.GreaterThanOrEqualTo(ReplayLaneLayout.TextLine), "a line of the smallest text fits it");
        Assert.That(ReplayLaneLayout.HeightIn(ReplayLaneLayout.SceneLeast + two, 2), Is.Zero, "room for the lanes alone is not enough");
        Assert.That(ReplayLaneLayout.HeightIn(ReplayLaneLayout.SceneLeast + two + ReplayLaneLayout.SentenceLine, 2), Is.EqualTo(two),
            "and the height answered is the lanes' own, the sentence's beside it");
    }

    private const float Column = 380f;

    /// <summary>The width that holds exactly <paramref name="columns"/> columns of the verbose rows.</summary>
    private static float WideFor(int columns) =>
        (2 * ReplayLaneLayout.VerboseInsetX) + (columns * Column) + ((columns - 1) * ReplayLaneLayout.VerboseGap);

    /// <summary>The room that holds exactly <paramref name="rows"/> rows of them.</summary>
    private static float RoomFor(int rows) => ReplayLaneLayout.VerboseHeight(rows);

    /// <summary>Sixteen rocks under their heading at the console's usual width are six rows in three columns.</summary>
    [Test]
    public void TheVerboseRows_StandInAsManyColumnsAsFit_AndNoMoreRowsThanTheyNeed()
    {
        Assert.That(ReplayLaneLayout.Verbose(17, Column, WideFor(3), RoomFor(10)), Is.EqualTo(new VerboseRows(3, 6, 17, 0)));
        Assert.That(ReplayLaneLayout.Verbose(17, Column, WideFor(3) - 1f, RoomFor(10)), Is.EqualTo(new VerboseRows(2, 9, 17, 0)), "a unit short of a third column");
        Assert.That(ReplayLaneLayout.Verbose(17, Column, WideFor(3), RoomFor(6)), Is.EqualTo(new VerboseRows(3, 6, 17, 0)), "just the room");
        Assert.That(ReplayLaneLayout.Verbose(5, Column, WideFor(3), RoomFor(10)), Is.EqualTo(new VerboseRows(3, 2, 5, 0)));
        Assert.That(ReplayLaneLayout.Verbose(1, Column, WideFor(3), RoomFor(10)), Is.EqualTo(new VerboseRows(1, 1, 1, 0)), "the heading alone is one cell and no empty columns");
        Assert.That(ReplayLaneLayout.Verbose(4, Column, WideFor(8), RoomFor(2)), Is.EqualTo(new VerboseRows(4, 1, 4, 0)), "no more columns than there are rows to fill");
    }

    [Test]
    public void AViewNarrowerThanOneColumn_StillHasOne()
    {
        Assert.That(ReplayLaneLayout.Verbose(3, Column, Column / 2f, RoomFor(10)), Is.EqualTo(new VerboseRows(1, 3, 3, 0)));
    }

    /// <summary>
    /// Rows cut off at the picture's top with no word would read as every rock the pick weighed, so the last cell that
    /// fits says how many are left out, and it is one of the cells.
    /// </summary>
    [Test]
    public void WhereTheRowsDoNotAllFit_TheLastCellSaysHowManyAreLeftOut()
    {
        Assert.That(ReplayLaneLayout.Verbose(17, Column, WideFor(3), RoomFor(3)), Is.EqualTo(new VerboseRows(3, 3, 8, 9)), "eight of nine cells, and a word for the nine left");
        Assert.That(ReplayLaneLayout.Verbose(17, Column, WideFor(3), RoomFor(6) - 1f), Is.EqualTo(new VerboseRows(3, 5, 14, 3)), "a unit short of the sixth row");
        Assert.That(ReplayLaneLayout.Verbose(17, Column, WideFor(1), RoomFor(2)), Is.EqualTo(new VerboseRows(1, 2, 1, 16)), "the heading, and every rock left out");
    }

    /// <summary>The heading with nothing under it and no word for the rest would say the pick weighed nothing.</summary>
    [Test]
    public void WhereNotEvenTheHeadingAndTheCountFit_NoRowIsShown()
    {
        Assert.That(ReplayLaneLayout.Verbose(17, Column, WideFor(1), RoomFor(1)), Is.EqualTo(default(VerboseRows)));
        Assert.That(ReplayLaneLayout.Verbose(17, Column, WideFor(3), RoomFor(1) - 1f), Is.EqualTo(default(VerboseRows)), "no room for a row");
        Assert.That(ReplayLaneLayout.Verbose(0, Column, WideFor(3), RoomFor(10)), Is.EqualTo(default(VerboseRows)), "nothing to show");
        Assert.That(default(VerboseRows).Shown, Is.Zero);
        Assert.That(new VerboseRows(3, 3, 8, 9).Shown, Is.EqualTo(9), "the cells kept and the one that counts the rest");
        Assert.That(ReplayLaneLayout.VerboseHeight(0), Is.Zero);
    }

    /// <summary>A place on a lane and the scrub bar's handle over it are one moment, at every width.</summary>
    [TestCase(148f, 758f)]
    [TestCase(96.5f, 301.25f)]
    public void ATick_StandsUnderTheScrubsHandleForIt(float left, float right)
    {
        const long length = 192;

        Assert.That(ReplayLaneLayout.X(0, length, left, right), Is.EqualTo(left));
        Assert.That(ReplayLaneLayout.X(length, length, left, right), Is.EqualTo(right));
        Assert.That(ReplayLaneLayout.X(48, length, left, right), Is.EqualTo(left + (right - left) / 4).Within(0.001f));
        Assert.That(ReplayLaneLayout.X(48.5, length, left, right), Is.GreaterThan(ReplayLaneLayout.X(48, length, left, right)), "a moment inside a tick stands inside it");

        for (long tick = 0; tick <= length; tick++)
        {
            Assert.That(ReplayLaneLayout.TickAt(ReplayLaneLayout.X(tick, length, left, right), length, left, right), Is.EqualTo(tick), "a press where a tick stands is that tick");
        }
    }

    [Test]
    public void APressPastEitherEnd_IsThatEnd()
    {
        Assert.That(ReplayLaneLayout.TickAt(10f, 192, 148f, 758f), Is.Zero);
        Assert.That(ReplayLaneLayout.TickAt(900f, 192, 148f, 758f), Is.EqualTo(192));
        Assert.That(ReplayLaneLayout.TickAt(300f, 192, 148f, 148f), Is.Zero, "a scrub of no width has one place");
    }

    /// <summary>
    /// What a pointer reads is the tick it is inside, where a press means the nearest: a span runs from its first tick
    /// to its end, so a tooltip rounded as a press is would name the next span over the last half tick of this one.
    /// </summary>
    [Test]
    public void APointerIsInsideATick_AndOffTheScrubItIsInNone()
    {
        const long length = 192;
        const float left = 148f, right = 758f;
        var tick = (right - left) / length;

        Assert.That(ReplayLaneLayout.TickUnder(left, length, left, right), Is.Zero);
        Assert.That(ReplayLaneLayout.TickUnder(left + (47.9f * tick), length, left, right), Is.EqualTo(47), "the last of a tick is still that tick");
        Assert.That(ReplayLaneLayout.TickAt(left + (47.9f * tick), length, left, right), Is.EqualTo(48), "fixture: a press there means the next");
        Assert.That(ReplayLaneLayout.TickUnder(left + (48.1f * tick), length, left, right), Is.EqualTo(48));
        Assert.That(ReplayLaneLayout.TickUnder(right, length, left, right), Is.EqualTo(length));

        Assert.That(ReplayLaneLayout.TickUnder(left - 0.5f, length, left, right), Is.EqualTo(-1), "over the names");
        Assert.That(ReplayLaneLayout.TickUnder(right + 0.5f, length, left, right), Is.EqualTo(-1), "over the legend");
        Assert.That(ReplayLaneLayout.TickUnder(300f, length, 148f, 148f), Is.EqualTo(-1), "a scrub of no width");
    }

    /// <summary>The transits' box runs across every lane and the gaps between, inside the band's two margins.</summary>
    [Test]
    public void TheBand_IsEveryLaneAndTheGapsBetween_AndNeitherMargin()
    {
        Assert.That(ReplayLaneLayout.InBand(3.9f, 2), Is.False, "the margin over the first lane");
        Assert.That(ReplayLaneLayout.InBand(4f, 2), Is.True);
        Assert.That(ReplayLaneLayout.InBand(15f, 2), Is.True, "the gap between two");
        Assert.That(ReplayLaneLayout.InBand(ReplayLaneLayout.Height(2) - ReplayLaneLayout.Margin - 0.1f, 2), Is.True);
        Assert.That(ReplayLaneLayout.InBand(ReplayLaneLayout.Height(2) - ReplayLaneLayout.Margin, 2), Is.False, "the margin under the last");
        Assert.That(ReplayLaneLayout.InBand(8f, 0), Is.False);
    }

    [Test]
    public void APointer_IsOnTheLaneItIsOver_AndOnNoneInAGap()
    {
        Assert.That(ReplayLaneLayout.LaneAt(3.9f, 2), Is.EqualTo(-1), "the margin over the first lane");
        Assert.That(ReplayLaneLayout.LaneAt(4f, 2), Is.Zero);
        Assert.That(ReplayLaneLayout.LaneAt(13.9f, 2), Is.Zero);
        Assert.That(ReplayLaneLayout.LaneAt(15f, 2), Is.EqualTo(-1), "the gap between two");
        Assert.That(ReplayLaneLayout.LaneAt(18f, 2), Is.EqualTo(1));
        Assert.That(ReplayLaneLayout.LaneAt(40f, 2), Is.EqualTo(-1), "under the last");
        Assert.That(ReplayLaneLayout.LaneAt(4f + 7 * 9, 8), Is.EqualTo(7));
    }

    /// <summary>A mark is a few units wide, so the pointer need only be near it; of two near ones the nearer is meant.</summary>
    [Test]
    public void AMark_IsTheNearestWithinReach_OrNone()
    {
        var marks = new[] { 100f, 108f, 300f };

        Assert.That(ReplayLaneLayout.MarkAt(marks, 101f), Is.Zero);
        Assert.That(ReplayLaneLayout.MarkAt(marks, 105f), Is.EqualTo(1));
        Assert.That(ReplayLaneLayout.MarkAt(marks, 104f), Is.Zero, "of two as near, the earlier");
        Assert.That(ReplayLaneLayout.MarkAt(marks, 300f + ReplayLaneLayout.MarkReach), Is.EqualTo(2));
        Assert.That(ReplayLaneLayout.MarkAt(marks, 300f + ReplayLaneLayout.MarkReach + 0.5f), Is.EqualTo(-1));
        Assert.That(ReplayLaneLayout.MarkAt(Array.Empty<float>(), 100f), Is.EqualTo(-1));
    }

    /// <summary>The legend stands right of the lanes, in as many rows as the band is tall, filled a column at a time.</summary>
    [Test]
    public void TheLegend_FillsColumnsDownTheBand_EachAsWideAsItsWidestWord()
    {
        Assert.That(ReplayLaneLayout.LegendRows(1), Is.EqualTo(1));
        Assert.That(ReplayLaneLayout.LegendRows(2), Is.EqualTo(2));
        Assert.That(ReplayLaneLayout.LegendRows(8), Is.EqualTo(5));

        var places = ReplayLaneLayout.Legend(new[] { 50f, 60f, 80f, 40f, 100f }, rows: 2, room: 300f);

        Assert.That(places, Is.EqualTo(new[] { (0f, 0), (0f, 1), (72f, 0), (72f, 1), (164f, 0) }),
            "two a column, the second column a gap past the wider of the first two");
    }

    /// <summary>A legend with a kind missing explains less than none: a span's tooltip names its kind either way.</summary>
    [Test]
    public void ALegendThatDoesNotFit_IsLeftOutWhole()
    {
        var widths = new[] { 50f, 60f, 80f, 40f, 100f };

        Assert.That(ReplayLaneLayout.Legend(widths, rows: 2, room: 264f), Has.Count.EqualTo(5), "exactly its width");
        Assert.That(ReplayLaneLayout.Legend(widths, rows: 2, room: 263f), Is.Empty);
        Assert.That(ReplayLaneLayout.Legend(widths, rows: 1, room: 300f), Is.Empty, "one row is wider than two");
        Assert.That(ReplayLaneLayout.Legend(Array.Empty<float>(), rows: 2, room: 300f), Is.Empty);
        Assert.That(ReplayLaneLayout.Legend(widths, rows: 0, room: 300f), Is.Empty);
    }

    /// <summary>
    /// The legend's room is what stands right of the scrub bar, which is the one control of the row that stretches. So
    /// the scrub gives up what the legend lacks, or a wider window would give the legend nothing and a replay with a
    /// wait would show its amber with no word.
    /// </summary>
    [Test]
    public void TheLegendAsksTheScrub_ForTheRoomItLacks()
    {
        var widths = new[] { 50f, 60f, 80f, 40f, 100f };

        Assert.That(ReplayLaneLayout.LegendWidth(widths, rows: 2), Is.EqualTo(264f));
        Assert.That(ReplayLaneLayout.LegendWidth(widths, rows: 1), Is.EqualTo(378f), "five columns and four gaps");
        Assert.That(ReplayLaneLayout.LegendWidth(Array.Empty<float>(), rows: 2), Is.Zero);
        Assert.That(ReplayLaneLayout.Legend(widths, rows: 1, room: ReplayLaneLayout.LegendWidth(widths, rows: 1)), Has.Count.EqualTo(5),
            "the width asked for is the width the legend fits");

        Assert.That(ReplayLaneLayout.LegendSpare(need: 264f, beside: 165f, scrub: 1000f), Is.EqualTo(99f));
        Assert.That(ReplayLaneLayout.LegendSpare(need: 264f, beside: 264f, scrub: 1000f), Is.Zero, "it fits as the row stands");
        Assert.That(ReplayLaneLayout.LegendSpare(need: 264f, beside: 400f, scrub: 1000f), Is.Zero);
        Assert.That(ReplayLaneLayout.LegendSpare(need: 0f, beside: 165f, scrub: 1000f), Is.Zero, "no legend asks for nothing");
    }

    /// <summary>The lanes are to the scrub's scale, so a scrub squeezed to nothing for the legend's sake would name spans too short to see.</summary>
    [Test]
    public void AScrubThatWouldBeLeftTooShort_GivesNothing()
    {
        Assert.That(ReplayLaneLayout.LegendSpare(need: 264f, beside: 165f, scrub: ReplayLaneLayout.ScrubLeast + 99f), Is.EqualTo(99f),
            "the scrub keeps exactly its least");
        Assert.That(ReplayLaneLayout.LegendSpare(need: 264f, beside: 165f, scrub: ReplayLaneLayout.ScrubLeast + 98f), Is.Zero);
    }

    /// <summary>A mark's pip stands on its lane's top edge and half over it, so the room just over a lane is that lane's for a mark.</summary>
    [Test]
    public void AMarkIsLookedFor_OnTheLaneUnderThePointer_OrTheOneJustBelowIt()
    {
        Assert.That(ReplayLaneLayout.MarkLaneAt(1f, 2), Is.Zero, "the margin over the first lane");
        Assert.That(ReplayLaneLayout.MarkLaneAt(8f, 2), Is.Zero);
        Assert.That(ReplayLaneLayout.MarkLaneAt(15f, 2), Is.EqualTo(1), "the gap over the second");
        Assert.That(ReplayLaneLayout.MarkLaneAt(20f, 2), Is.EqualTo(1));
        Assert.That(ReplayLaneLayout.MarkLaneAt(29f, 2), Is.EqualTo(-1), "under the last lane there is none");
        Assert.That(ReplayLaneLayout.MarkLaneAt(11f, 8), Is.EqualTo(1), "thin lanes: the gap over the second is the second's");
        Assert.That(ReplayLaneLayout.MarkLaneAt(5f, 0), Is.EqualTo(-1));
    }
}
