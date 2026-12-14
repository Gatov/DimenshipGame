namespace Dimenship.Shell;

/// <summary>
/// Where one bay of the launch holoscreen stands, numbered from 1 as the composer numbers them.
/// A boxed bay has its box's centre and the anchor its leader runs to, both in the craft drawing's
/// own units; a bay past the boxed ones has a <paramref name="Slot"/> in the strip under the craft
/// instead, and neither. A bay with none of the three is one the sidecar gave no anchor, which
/// <see cref="BayPlan.Problems"/> names.
/// </summary>
public sealed record BayPlacement(int Bay, (int X, int Y)? Box, (int X, int Y)? Anchor, int? Slot);

/// <summary>
/// Every bay's placement in bay order, and what is wrong with them. A problem's
/// <see cref="StageProblem.First"/> and <see cref="StageProblem.Second"/> are indices into
/// <see cref="Bays"/>, from 0, as <see cref="StageGeometry.Problems"/>' are into its lists.
/// </summary>
public sealed record BayPlan(IReadOnlyList<BayPlacement> Bays, IReadOnlyList<StageProblem> Problems);

/// <summary>
/// The rule that places a craft's bays on the launch holoscreen (launch holoscreen spec, Decision 6,
/// the designer's from the 4-bay mockup <c>C4-flight-plan-4bays.png</c>; Ruling TB5-1), so a craft
/// with more bays needs no new screen. Bays 1 and 2 keep the boxes the craft's sidecar authors, to
/// port and above and below the craft. Bays 3 and 4 stand in a second column one box and a gap
/// <b>starboard</b> of bays 1 and 2, at their heights, so they stand above and below the hull as C4
/// draws them, each joined to the sidecar's anchor for that bay (a hatch on the hull's top or
/// bottom). Past four bays every bay is a slot card in a strip under the craft, with no box and no
/// leader, because a third column would run out over the route and leaders from it would cross the
/// craft.
/// <para>
/// <b>No box stands across the route</b>, which leaves the craft's starboard face at mid-height
/// between the two rows of boxes. The plan's first reading, a second column further to port, was
/// rejected: a leader from it ran at its box's height straight through bay 1's or bay 2's box to
/// reach the hull. <b>Nothing is moved</b>: a collision is
/// reported through <see cref="StageGeometry.Problems"/>, as a loadout frame's is, because a box
/// nudged out of the way would be a second, unauthored answer to where it belongs. A bay the sidecar
/// gives no anchor is a <see cref="StageProblemKind.NoAnchor"/> problem naming it, rather than a box
/// with a leader to nowhere.
/// </para>
/// <para>
/// Everything is in the drawing's units, the box's size and the gap included: the caller converts its
/// pixel box at the scale it draws at, so the second column stands exactly a box and a gap from the
/// first on screen whatever the scale. It holds no float, as the rest of the stage geometry does not.
/// </para>
/// </summary>
public static class BayLayout
{
    /// <summary>The most bays drawn as boxes on leaders: two columns of two.</summary>
    public const int MostBoxed = 4;

    /// <summary>The bays the sidecar's own boxes place; the rest of a column is placed from them.</summary>
    public const int Authored = 2;

    /// <summary>The socket id a bay's placement is read from: <c>bay_1</c>, <c>bay_2</c>, …</summary>
    public static string SocketId(int bay) => $"bay_{bay}";

    public static BayPlan Place(FrameArt craft, int bays, int boxWidth, int boxHeight, int gap)
    {
        if (bays > MostBoxed)
        {
            return new BayPlan(
                Enumerable.Range(0, bays).Select(i => new BayPlacement(i + 1, null, null, i)).ToList(),
                Array.Empty<StageProblem>());
        }

        var placements = new List<BayPlacement>(bays);
        var problems = new List<StageProblem>();

        for (var bay = 1; bay <= bays; bay++)
        {
            var socket = Socket(craft, bay);

            // Bays 3 and 4 take their row from the bay two before them, a box and a gap to starboard.
            var column = bay <= Authored ? socket : Socket(craft, bay - Authored);
            if (socket is null || column is null)
            {
                placements.Add(new BayPlacement(bay, null, null, null));
                problems.Add(new StageProblem(StageProblemKind.NoAnchor, bay - 1, bay - 1));
                continue;
            }

            var box = bay <= Authored ? column.Box : (column.Box.X + boxWidth + gap, column.Box.Y);
            placements.Add(new BayPlacement(bay, box, socket.Anchor, null));
        }

        var boxed = placements.Select((p, i) => (Index: i, p.Box, p.Anchor)).Where(p => p.Box is not null).ToList();
        var rects = boxed
            .Select(p => (p.Box!.Value.X - (boxWidth / 2), p.Box.Value.Y - (boxHeight / 2), boxWidth, boxHeight))
            .ToList();
        var leaders = boxed.Select((p, i) => StageGeometry.Leader(rects[i], p.Anchor!.Value)).ToList();

        problems.AddRange(StageGeometry.Problems(rects, leaders)
            .Select(problem => problem with { First = boxed[problem.First].Index, Second = boxed[problem.Second].Index }));

        return new BayPlan(placements, problems);
    }

    private static FrameArtSocket? Socket(FrameArt craft, int bay) =>
        craft.Sockets.FirstOrDefault(socket => socket.Id == SocketId(bay));
}
