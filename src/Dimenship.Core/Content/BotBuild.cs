using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>
/// One socket of a build and what is in it, or null for nothing. A <see cref="Broken"/> fitting is still there (drone swarm
/// spec, Decision 7): it fills its space and weighs what it did, and does nothing until a refit puts a whole one in its place.
/// </summary>
public sealed record SocketFitting(string Socket, FittingId? Fitting, bool Broken = false);

/// <summary>
/// A frame and what is fitted in it (bot equipment spec, Decision 2): <b>every</b> socket the frame declares, in the frame's
/// order, the empty ones too, so a socket left out is a fault and never read as empty.
/// <para>
/// Ids and nothing else. What the build costs, holds or can do is worked out from the catalog each time it is asked
/// (<see cref="BotReading"/>), so a retune reaches a bot that is already built. Two builds are equal when they hold the same
/// parts, broken or whole alike, which the list's own equality would not say.
/// </para>
/// </summary>
public sealed record BotBuild(ItemId Frame, IReadOnlyList<SocketFitting> Sockets)
{
    public bool Equals(BotBuild? other) =>
        other is not null && Frame == other.Frame && Sockets.SequenceEqual(other.Sockets);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Frame);
        foreach (var socket in Sockets)
        {
            hash.Add(socket);
        }

        return hash.ToHashCode();
    }
}

/// <summary>How a build is made, changed and judged.</summary>
public static class BotBuilds
{
    /// <summary>The frame with nothing in any socket. Throws for an item that is no frame.</summary>
    public static BotBuild Empty(ContentCatalog catalog, ItemId frame) =>
        catalog.Item(frame) is { Frame: { } definition }
            ? Empty(frame, definition)
            : throw new ArgumentException($"'{frame}' is no frame.", nameof(frame));

    /// <summary>The same of a frame the catalog does not have yet, as one is while a catalog is being made.</summary>
    public static BotBuild Empty(ItemId frame, FrameDefinition definition) =>
        new(frame, definition.Sockets.Select(s => new SocketFitting(s.Name, null)).ToList());

    /// <summary>
    /// The build with one socket changed, to a whole fitting: what a factory puts in was made for it, so a break never carries over
    /// to the next one in its socket. It throws for a socket the build does not have, because a fitting put nowhere would
    /// be dropped without a word. Whether the fitting may go there is <see cref="Fault"/>'s to say.
    /// </summary>
    public static BotBuild With(this BotBuild build, string socket, FittingId? fitting) =>
        build.Sockets.Any(s => s.Socket == socket)
            ? build with { Sockets = build.Sockets.Select(s => s.Socket == socket ? new SocketFitting(socket, fitting) : s).ToList() }
            : throw new ArgumentException($"There is no socket '{socket}' on '{build.Frame}'.", nameof(socket));

    /// <summary>
    /// The build with the fitting of one more socket broken. It throws where there is none to break: a break put nowhere would send the
    /// bot home whole.
    /// </summary>
    public static BotBuild WithBroken(this BotBuild build, string socket) =>
        build.Sockets.Any(s => s.Socket == socket && s.Fitting is not null)
            ? build with { Sockets = build.Sockets.Select(s => s.Socket == socket ? s with { Broken = true } : s).ToList() }
            : throw new ArgumentException($"There is nothing in a socket '{socket}' of '{build.Frame}' to break.", nameof(socket));

    /// <summary>
    /// The build with every broken fitting whole, which is what a repair makes of it (drone swarm spec, Decision 7). The same build
    /// when nothing is broken, so whoever asks for a repair can tell that there is none.
    /// </summary>
    public static BotBuild Repaired(this BotBuild build) =>
        build.IsBroken() ? build with { Sockets = build.Sockets.Select(s => s with { Broken = false }).ToList() } : build;

    /// <summary>Whether anything fitted is broken.</summary>
    public static bool IsBroken(this BotBuild build) => build.Sockets.Any(s => s.Broken);

    /// <summary>
    /// The place among <paramref name="to"/>'s sockets of the first broken fitting that is not in <paramref name="from"/>, broken, already,
    /// or null for none; <paramref name="from"/> is null for a new bot. No factory makes a broken part, so whoever asks for one
    /// would pay for a whole one and get nothing.
    /// </summary>
    internal static int? BreaksAt(BotBuild? from, BotBuild to)
    {
        for (var i = 0; i < to.Sockets.Count; i++)
        {
            if (to.Sockets[i] is { Broken: true, Fitting: not null } && from?.Sockets.Contains(to.Sockets[i]) != true)
            {
                return i;
            }
        }

        return null;
    }

    /// <summary>The build's frame. Throws for one the catalog has lost.</summary>
    internal static FrameDefinition FrameOf(ContentCatalog catalog, BotBuild build) =>
        catalog.Item(build.Frame)?.Frame ?? throw new ArgumentException($"There is no frame '{build.Frame}'.", nameof(build));

    /// <summary>
    /// What is fitted and where, in the frame's order, the empty sockets left out. Throws for a fitting the catalog has lost: skipped,
    /// it would make a lighter and roomier bot, or one with less to break.
    /// </summary>
    internal static IEnumerable<(string Socket, FittingDefinition Fitting, bool Broken)> Fitted(ContentCatalog catalog, BotBuild build)
    {
        foreach (var socket in build.Sockets)
        {
            if (socket.Fitting is { } id)
            {
                yield return (socket.Socket, catalog.Fitting(id) ?? throw new ArgumentException($"There is no fitting '{id}'.", nameof(build)), socket.Broken);
            }
        }
    }

    /// <summary>
    /// Why the build may not be made, in the player's words, or null when it may. Only what cannot be fitted is a fault: a
    /// fitting in a socket of another kind, one for a frame of another size, and fittings larger than the frame. A bot that can do no
    /// work is allowed, and <see cref="BotReading.Lack"/> says why it cannot.
    /// </summary>
    public static string? Fault(ContentCatalog catalog, BotBuild build) => Fault(catalog.Items, catalog.Fittings, build);

    /// <summary>The same over the lists the loader has before there is a catalog, so a basic set is held to the one rule.</summary>
    internal static string? Fault(IReadOnlyList<ItemDefinition> items, IReadOnlyList<FittingDefinition> fittings, BotBuild build) =>
        items.FirstOrDefault(i => i.Id == build.Frame) is { Frame: { } frame } item
            ? Faults(item, frame, fittings, build).Select(fault => fault.Words).FirstOrDefault()
            : $"There is no frame '{build.Frame}'.";

    /// <summary>
    /// Every fault of a build on <paramref name="item"/>, whose frame is <paramref name="frame"/>, in the order a player is told of them,
    /// each with the part of the build it is in: <c>.sockets</c>, <c>.sockets[2].fitting</c>, or nothing for the build as a whole. The
    /// save tells them all, each where it stands in the file, and would otherwise state each of these rules a second time. What the fittings
    /// take together is asked only of ones that may be there.
    /// </summary>
    internal static IEnumerable<(string Part, string Words)> Faults(
        ItemDefinition item, FrameDefinition frame, IReadOnlyList<FittingDefinition> fittings, BotBuild build)
    {
        if (!build.Sockets.Select(s => s.Socket).SequenceEqual(frame.Sockets.Select(s => s.Name)))
        {
            yield return (".sockets", $"The sockets listed are not {item.WithArticle()}'s: {string.Join(", ", frame.Sockets.Select(s => s.Name))}.");
            yield break;
        }

        long used = 0;
        var fit = true;
        for (var i = 0; i < build.Sockets.Count; i++)
        {
            var held = build.Sockets[i];
            var fitting = fittings.FirstOrDefault(f => f.Id == held.Fitting);
            if (SocketFault(fitting, frame, frame.Sockets[i].Kind, held) is { } fault)
            {
                fit = false;
                yield return ($".sockets[{i}].{(held.Fitting is null ? "broken" : "fitting")}", fault);
            }

            used += fitting?.Volume ?? 0;
        }

        if (fit && used > frame.Volume)
        {
            yield return (string.Empty,
                $"{item.WithArticle(capital: true)} has {ItemQuantity.Kilograms(frame.Volume)} of space, and these fittings take {ItemQuantity.Kilograms(used)}.");
        }
    }

    /// <summary>
    /// What is wrong in one socket of a kind on a frame, or null: <paramref name="fitting"/> is what <paramref name="held"/> names, null
    /// for one that is lost or for none. A part for another size says which it is for, since that is the frame to put it on.
    /// </summary>
    private static string? SocketFault(FittingDefinition? fitting, FrameDefinition frame, SocketKind kind, SocketFitting held) =>
        held.Fitting is not { } id ? held.Broken ? $"There is nothing in the {Word(kind)} socket to be broken." : null
        : fitting is null ? $"There is no fitting '{id}'."
        : fitting.Kind != kind ? $"{fitting.Label} does not go in a {Word(kind)} socket."
        : !frame.Takes(fitting.Size) ? $"{fitting.Label} goes only on a {Word(fitting.Size!.Value)} frame."
        : null;

    private static string Word(FrameSize size) => size switch
    {
        FrameSize.Small => "small",
        FrameSize.Large => "large",
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, "a frame size with no word."),
    };

    private static string Word(SocketKind kind) => kind switch
    {
        SocketKind.Tool => "tool",
        SocketKind.Thruster => "thruster",
        SocketKind.Power => "power",
        SocketKind.Sensor => "sensor",
        SocketKind.Defense => "defense",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "a socket kind with no word."),
    };
}
