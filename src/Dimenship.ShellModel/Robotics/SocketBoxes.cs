using Dimenship.Core.Content;
using Dimenship.Core.Simulation;

namespace Dimenship.ShellModel.Robotics;

/// <summary>
/// One box beside the drawing, by the socket's name, which the drawing's sidecar places it by. <paramref name="Content"/> is
/// the fitting's label or the words for none, and <paramref name="Mark"/> is set while the box holds something other than the
/// bot does. <paramref name="Fits"/> is false for a socket there is nothing to fit in, by its kind and the frame's size. <paramref name="Broken"/> is a fitting that is there and does
/// nothing, which a view colours by: one that read the word off <paramref name="Content"/> would miss it in another wording.
/// </summary>
public sealed record SocketBox(string Socket, string Kind, FittingId? Fitting, string Content, string? Mark, bool Fits, bool Picked, bool Broken = false)
{
    /// <summary>The one word beside the socket's kind, which a narrow box always has room for where it cuts a label's end off.</summary>
    public string? Tag => Mark ?? (Broken ? SocketBoxes.IsBroken : null);
}

/// <summary>The boxes of a build, and what two builds have in the same socket.</summary>
public static class SocketBoxes
{
    public const string Empty = "EMPTY";
    public const string NothingToFit = "NOTHING TO FIT YET";

    /// <summary>What is said of a fitting that is broken, which is the same fitting and does nothing.</summary>
    public const string IsBroken = "BROKEN";

    /// <summary>The same after its label.</summary>
    public const string Broken = ", " + IsBroken;

    /// <summary>The mark of a box on a bot that exists, whose change is a refit still to be ordered.</summary>
    public const string Planned = "PLANNED";

    /// <summary>The mark of a box on a draft, which differs from the bot it copies or from a bare frame.</summary>
    public const string Changed = "CHANGED";

    /// <summary>
    /// The boxes of <paramref name="shown"/> in the frame's order, those that differ from <paramref name="own"/> marked with
    /// <paramref name="mark"/>. The two may be on different frames, since a copy can be moved to another. <paramref name="onOffer"/> is what there is to
    /// fit: a kind the story still keeps back has nothing to fit yet, and a box that opened on an empty list would say that something is coming
    /// (<see cref="IsAnythingFor"/>).
    /// </summary>
    public static IReadOnlyList<SocketBox> Of(
        ContentCatalog catalog, IReadOnlyList<FittingDefinition> onOffer, BotBuild shown, BotBuild own, string mark, string? picked) =>
        Sockets(catalog, shown).Select(socket =>
        {
            var held = In(catalog, shown, socket);
            var fits = IsAnythingFor(catalog, onOffer, shown, socket);
            return new SocketBox(
                socket.Name, socket.Kind.ToString().ToUpperInvariant(), held.Fitting,
                held.Fitting is { } id ? (catalog.Fitting(id)?.Label ?? id.Value) + (held.Broken ? Broken : "") : fits ? Empty : NothingToFit,
                held != In(catalog, own, socket) ? mark : null, fits, socket.Name == picked, held.Broken);
        }).ToList();

    /// <summary>
    /// What a refit changes, socket by socket in the words of the boxes, on one line: <c>THRUSTER: STANDARD THRUSTER → COMPACT
    /// THRUSTER · POWER: POWER CORE MK1 → EMPTY</c>. Null between two builds that are alike.
    /// </summary>
    public static string? Changes(ContentCatalog catalog, BotBuild now, BotBuild then)
    {
        var changes = Of(catalog, catalog.Fittings, now, then, Planned, null).Zip(Of(catalog, catalog.Fittings, then, now, Planned, null))
            .Where(box => box.First.Mark is not null)
            .Select(box => $"{box.First.Kind}: {box.First.Content} → {box.Second.Content}".ToUpperInvariant())
            .ToList();
        return changes.Count == 0 ? null : string.Join(" · ", changes);
    }

    public static IReadOnlyList<SocketDefinition> Sockets(ContentCatalog catalog, BotBuild build) => FrameOf(catalog, build).Sockets;

    private static FrameDefinition FrameOf(ContentCatalog catalog, BotBuild build) => catalog.Item(build.Frame)!.Frame!;

    /// <summary>
    /// Whether anything on offer may go in this socket of the build. A list of parts that are all for the other size of frame offers as
    /// little as an empty one, and is not opened either.
    /// </summary>
    internal static bool IsAnythingFor(ContentCatalog catalog, IReadOnlyList<FittingDefinition> onOffer, BotBuild build, SocketDefinition socket) =>
        onOffer.Any(f => f.Kind == socket.Kind && FrameOf(catalog, build).Takes(f.Size));

    /// <summary>
    /// The socket of <paramref name="build"/> of this name <b>and</b> kind, and an empty one for a frame with none such. By the name alone, a
    /// frame that gave it another kind would be handed a fitting it cannot take. It is the socket whole, broken or not: two are compared as a
    /// refit is priced, by the record.
    /// </summary>
    internal static SocketFitting In(ContentCatalog catalog, BotBuild build, SocketDefinition socket) =>
        Sockets(catalog, build).Contains(socket) ? build.Sockets.First(s => s.Socket == socket.Name) : new SocketFitting(socket.Name, null);

    /// <summary>
    /// <paramref name="build"/> moved to another frame: each fitting whose socket the new frame has too, and that goes on a frame of its
    /// size, stays in it, and the labels of the rest are answered as dropped. None is put in another socket, where the player did not put it.
    /// </summary>
    public static (BotBuild Build, IReadOnlyList<string> Dropped) OnFrame(ContentCatalog catalog, BotBuild build, ItemId frame)
    {
        var moved = BotBuilds.Empty(catalog, frame);
        var dropped = new List<string>();
        foreach (var socket in Sockets(catalog, build))
        {
            if (In(catalog, build, socket).Fitting is not { } fitting)
            {
                continue;
            }

            // One the catalog has lost stays, for the kernel to name as it refuses the build.
            if (Sockets(catalog, moved).Contains(socket) && FrameOf(catalog, moved).Takes(catalog.Fitting(fitting)?.Size))
            {
                moved = moved.With(socket.Name, fitting);
            }
            else
            {
                dropped.Add(catalog.Fitting(fitting)?.Label ?? fitting.Value);
            }
        }

        return (moved, dropped);
    }
}
