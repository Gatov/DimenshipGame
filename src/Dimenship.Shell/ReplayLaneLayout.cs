namespace Dimenship.Shell;

/// <summary>
/// Where a replay's lanes stand, in the shell's layout units, and whether they are shown (trip simulation spec,
/// Decision 13; look A of <c>docs/art/trip-simulation/</c>, the owner's choice). The band of lanes lies between a
/// replay's scene and its row of controls: a flat bar a bot like the scrub bar under it, thinner once there are more
/// than four so that eight still fit a short console.
/// <para>
/// <b>The lanes take height from the scene and are given up whole before the scene is</b> (<see cref="HeightIn"/>).
/// A scene under <see cref="SceneLeast"/> is a strip in which nothing can be followed, and half the lanes would be a
/// chart of half the crew that reads as the whole of it, so there is no state between all of them and none. The rule
/// is here and not in the view so that it has a test: nothing under <c>dimenship/scripts/</c> is reached by one.
/// </para>
/// <para>
/// <b>A tick is where the scrub bar's handle stands for it</b> (<see cref="X"/>): the view hands in the scrub's two
/// ends as it finds them each frame, and no width is kept here. Lanes laid out to a width of their own would drift
/// from the scrub as a button in the row came or went, and a mark would then point at another moment than the handle.
/// </para>
/// </summary>
public static class ReplayLaneLayout
{
    /// <summary>A lane's height and the gap to the next, up to <see cref="MostRoomyLanes"/> lanes.</summary>
    private const int RoomyHeight = 10;
    private const int RoomyGap = 4;

    /// <summary>The same for a larger crew.</summary>
    private const int CompactHeight = 6;
    private const int CompactGap = 3;

    /// <summary>The most lanes drawn at full height.</summary>
    public const int MostRoomyLanes = 4;

    /// <summary>The room kept over the first lane and under the last, which is where a mark's pip and the moment's cap stand.</summary>
    public const int Margin = 4;

    /// <summary>The least height a replay's scene is left with while its lanes show.</summary>
    public const int SceneLeast = 96;

    /// <summary>How far from a mark's place a pointer still means the mark.</summary>
    public const float MarkReach = 5f;

    /// <summary>Whether <paramref name="lanes"/> lanes are drawn thin.</summary>
    public static bool Compact(int lanes) => lanes > MostRoomyLanes;

    /// <summary>One lane's height among <paramref name="lanes"/>.</summary>
    public static int LaneHeight(int lanes) => Compact(lanes) ? CompactHeight : RoomyHeight;

    private static int Pitch(int lanes) => LaneHeight(lanes) + (Compact(lanes) ? CompactGap : RoomyGap);

    /// <summary>The band's height for <paramref name="lanes"/> lanes, margins included; 0 for none.</summary>
    public static int Height(int lanes) =>
        lanes <= 0 ? 0 : (2 * Margin) + (lanes * Pitch(lanes)) - (Pitch(lanes) - LaneHeight(lanes));

    /// <summary>The top of lane <paramref name="lane"/>, from 0, in the band.</summary>
    public static int LaneTop(int lane, int lanes) => Margin + (lane * Pitch(lanes));

    /// <summary>
    /// The height the band gets where the scene and the lanes share <paramref name="bodyHeight"/>: all of
    /// <see cref="Height"/>, or 0 where that would leave the scene under <see cref="SceneLeast"/>.
    /// </summary>
    public static int HeightIn(int bodyHeight, int lanes) =>
        lanes > 0 && bodyHeight - Height(lanes) >= SceneLeast ? Height(lanes) : 0;

    /// <summary>
    /// Where <paramref name="tick"/> of a trip <paramref name="length"/> ticks long stands, between the scrub bar's
    /// <paramref name="left"/> end and its <paramref name="right"/>.
    /// </summary>
    public static float X(double tick, long length, float left, float right) =>
        length <= 0 ? left : left + (float)((right - left) * Math.Clamp(tick / length, 0d, 1d));

    /// <summary>The tick a pointer at <paramref name="x"/> means: the nearest whole one, and past either end that end.</summary>
    public static long TickAt(float x, long length, float left, float right) =>
        right <= left ? 0 : Math.Clamp((long)Math.Round(Ticks(x, length, left, right)), 0, length);

    /// <summary>
    /// The tick a pointer at <paramref name="x"/> is inside, for what it reads there, or -1 off the scrub. A press
    /// means the nearest tick and a reading the one the pointer is in: a span runs from its first tick to its end, so a
    /// tooltip rounded as a press is would name the next span over the last half tick of this one.
    /// </summary>
    public static long TickUnder(float x, long length, float left, float right) =>
        right <= left || x < left || x > right ? -1 : Math.Min(length, (long)Math.Floor(Ticks(x, length, left, right)));

    /// <summary>How many ticks of the trip stand left of <paramref name="x"/>, a part of one included. The one sum a press and a reading both start from.</summary>
    private static double Ticks(float x, long length, float left, float right) => (double)(x - left) / (right - left) * length;

    /// <summary>Whether <paramref name="y"/> is in the band the transits' box crosses: every lane and the gaps between, and neither margin.</summary>
    public static bool InBand(float y, int lanes) => lanes > 0 && y >= Margin && y < Height(lanes) - Margin;

    /// <summary>The lane a pointer at <paramref name="y"/> of the band is on, from 0, or -1 in a margin or a gap.</summary>
    public static int LaneAt(float y, int lanes)
    {
        if (lanes <= 0 || y < Margin)
        {
            return -1;
        }

        var lane = (int)((y - Margin) / Pitch(lanes));
        return lane < lanes && y - Margin - (lane * Pitch(lanes)) < LaneHeight(lanes) ? lane : -1;
    }

    /// <summary>
    /// The lane whose marks a pointer at <paramref name="y"/> may mean: the lane it is on, or from a gap or the top
    /// margin the lane just below, since a mark's pip stands on its lane's top edge and half over it. -1 under the last.
    /// </summary>
    public static int MarkLaneAt(float y, int lanes)
    {
        if (lanes <= 0 || y < 0)
        {
            return -1;
        }

        var on = LaneAt(y, lanes);
        var below = y < Margin ? 0 : (int)((y - Margin) / Pitch(lanes)) + 1;
        return on >= 0 ? on : below < lanes ? below : -1;
    }

    /// <summary>
    /// The mark a pointer at <paramref name="x"/> means among those standing at <paramref name="marks"/>: the nearest
    /// within <see cref="MarkReach"/>, the earlier of two as near, or -1. A mark is a few units wide and a span under
    /// it is pressable too, so the pointer has to be allowed to miss by a little, and not by so much that a press on
    /// the span is taken for the mark.
    /// </summary>
    public static int MarkAt(IReadOnlyList<float> marks, float x)
    {
        var nearest = -1;
        for (var i = 0; i < marks.Count; i++)
        {
            var away = Math.Abs(marks[i] - x);
            if (away <= MarkReach && (nearest < 0 || away < Math.Abs(marks[nearest] - x)))
            {
                nearest = i;
            }
        }

        return nearest;
    }

    /// <summary>The height of one row of the legend: a line of the shell's smallest text.</summary>
    public const int LegendLine = 14;

    /// <summary>The gap between two columns of the legend.</summary>
    public const float LegendGap = 12f;

    /// <summary>How many rows of the legend the band of <paramref name="lanes"/> lanes is tall enough for, at least one.</summary>
    public static int LegendRows(int lanes) => Math.Max(1, Height(lanes) / LegendLine);

    /// <summary>
    /// Where each entry of the legend stands, right of the lanes: its left edge from the legend's own and its row. The
    /// entries fill a column at a time, <paramref name="rows"/> to a column, each column as wide as its widest entry
    /// (<paramref name="widths"/>, swatch and word together). <b>Empty when they do not all fit
    /// <paramref name="room"/></b>: a legend with a kind missing explains less than none, since the kind it left out is
    /// then the one colour on screen with no word, and a span's tooltip names its kind either way.
    /// </summary>
    public static IReadOnlyList<(float X, int Row)> Legend(IReadOnlyList<float> widths, int rows, float room)
    {
        if (rows <= 0 || widths.Count == 0 || LegendWidth(widths, rows) > room)
        {
            return Array.Empty<(float, int)>();
        }

        var places = new List<(float X, int Row)>();
        var left = 0f;
        foreach (var column in widths.Chunk(rows))
        {
            places.AddRange(column.Select((_, row) => (left, row)));
            left += column.Max() + LegendGap;
        }

        return places;
    }

    /// <summary>How wide the whole legend is in <paramref name="rows"/> rows: its columns and the gaps between them. Nothing for no entry or no row.</summary>
    public static float LegendWidth(IReadOnlyList<float> widths, int rows)
    {
        if (rows <= 0 || widths.Count == 0)
        {
            return 0f;
        }

        var wide = 0f;
        foreach (var column in widths.Chunk(rows))
        {
            wide += column.Max() + LegendGap;
        }

        return wide - LegendGap;
    }

    /// <summary>The least the scrub bar keeps when it gives room to the legend. The lanes are to its scale, and under this a short span is under a unit wide.</summary>
    public const float ScrubLeast = 240f;

    /// <summary>
    /// How much of its width the scrub bar gives up so that a legend <paramref name="need"/> wide stands right of it,
    /// where <paramref name="beside"/> is the room there already and <paramref name="scrub"/> the scrub's width with
    /// nothing given. <b>The legend's room is otherwise the width of the row's clock and buttons</b>, since the scrub is
    /// the one control of the row that stretches: a wider window gives the legend nothing, and a flown trip with a wait,
    /// whose legend is an entry longer than fits there, shows its amber with no word. Nothing where the scrub would be left under
    /// <see cref="ScrubLeast"/>; the legend is then left out whole, as <see cref="Legend"/> does.
    /// </summary>
    public static float LegendSpare(float need, float beside, float scrub)
    {
        var lacking = need - beside;
        return need > 0f && lacking > 0f && scrub - lacking >= ScrubLeast ? lacking : 0f;
    }
}
