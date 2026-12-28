using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>One socket of a build and what is in it, or null for nothing.</summary>
public sealed record SocketFitting(string Socket, FittingId? Fitting);

/// <summary>
/// A frame and what is fitted in it (bot equipment spec, Decision 2): <b>every</b> socket the frame declares, in the frame's
/// order, the empty ones too, so a socket left out is a fault and never read as empty.
/// <para>
/// Ids and nothing else. What the build costs, holds or can do is worked out from the catalog each time it is asked
/// (<see cref="BotReading"/>), so a retune reaches a bot that is already built. Two builds are equal when they hold the same
/// parts, which the list's own equality would not say.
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

    internal static BotBuild Empty(ItemId frame, FrameDefinition definition) =>
        new(frame, definition.Sockets.Select(s => new SocketFitting(s.Name, null)).ToList());

    /// <summary>
    /// The build with one socket changed. It throws for a socket the build does not have, because a fitting put nowhere would
    /// be dropped without a word. Whether the fitting may go there is <see cref="Fault"/>'s to say.
    /// </summary>
    public static BotBuild With(this BotBuild build, string socket, FittingId? fitting) =>
        build.Sockets.Any(s => s.Socket == socket)
            ? build with { Sockets = build.Sockets.Select(s => s.Socket == socket ? s with { Fitting = fitting } : s).ToList() }
            : throw new ArgumentException($"There is no socket '{socket}' on '{build.Frame}'.", nameof(socket));

    /// <summary>The build's frame. Throws for one the catalog has lost.</summary>
    internal static FrameDefinition FrameOf(ContentCatalog catalog, BotBuild build) =>
        catalog.Item(build.Frame)?.Frame ?? throw new ArgumentException($"There is no frame '{build.Frame}'.", nameof(build));

    /// <summary>
    /// What is fitted and where, in the frame's order, the empty sockets left out. Throws for a fitting the catalog has lost: skipped,
    /// it would make a lighter and roomier bot, or one with less to break.
    /// </summary>
    internal static IEnumerable<(string Socket, FittingDefinition Fitting)> Fitted(ContentCatalog catalog, BotBuild build)
    {
        foreach (var socket in build.Sockets)
        {
            if (socket.Fitting is { } id)
            {
                yield return (socket.Socket, catalog.Fitting(id) ?? throw new ArgumentException($"There is no fitting '{id}'.", nameof(build)));
            }
        }
    }

    /// <summary>
    /// Why the build may not be made, in the player's words, or null when it may. Only what cannot be fitted is a fault: a
    /// fitting in a socket of another kind, and fittings larger than the frame. A bot that can do no work is allowed, and
    /// <see cref="BotReading.Lack"/> says why it cannot.
    /// </summary>
    public static string? Fault(ContentCatalog catalog, BotBuild build) => Fault(catalog.Items, catalog.Fittings, build);

    /// <summary>The same over the lists the loader has before there is a catalog, so a basic set is held to the one rule.</summary>
    internal static string? Fault(IReadOnlyList<ItemDefinition> items, IReadOnlyList<FittingDefinition> fittings, BotBuild build)
    {
        if (items.FirstOrDefault(i => i.Id == build.Frame) is not { Frame: { } frame } item)
        {
            return $"There is no frame '{build.Frame}'.";
        }

        if (!build.Sockets.Select(s => s.Socket).SequenceEqual(frame.Sockets.Select(s => s.Name)))
        {
            return $"The sockets listed are not {item.WithArticle()}'s: {string.Join(", ", frame.Sockets.Select(s => s.Name))}.";
        }

        long used = 0;
        for (var i = 0; i < build.Sockets.Count; i++)
        {
            if (build.Sockets[i].Fitting is not { } id)
            {
                continue;
            }

            if (fittings.FirstOrDefault(f => f.Id == id) is not { } fitting)
            {
                return $"There is no fitting '{id}'.";
            }

            if (fitting.Kind != frame.Sockets[i].Kind)
            {
                return $"{fitting.Label} does not go in a {Word(frame.Sockets[i].Kind)} socket.";
            }

            used += fitting.Volume;
        }

        return used > frame.Volume
            ? $"{item.WithArticle(capital: true)} has {ItemQuantity.Kilograms(frame.Volume)} of space, and these fittings take {ItemQuantity.Kilograms(used)}."
            : null;
    }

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
