using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// What the base graph draws of a vessel whose hull is not all ready: which lines, and which
/// clamps. A pure projection over a snapshot (unfinished vessel spec, Decision 8).
/// <para>
/// The graph lays out every authored line once, so a route never moves as a slot opens, and this
/// says which of them to put on the screen. Routing only the drawn ones would have lines jump the
/// moment a space was prepared. A line touching a space that is not ready is left out, because it
/// leads nowhere yet, and the one exception is the supply line of a space being prepared: the
/// player has just paid for it and is watching bulkheads travel down it.
/// </para>
/// <para>
/// Nothing here is a vessel with a bare slot. On every other, each space is
/// <see cref="SpaceState.Ready"/>, no line is left out, and the answer is every line, built or not,
/// so Free play, Campaign and the demo draw what they always did.
/// </para>
/// </summary>
public static class DrawnGraph
{
    /// <summary>
    /// The lines to draw: those with neither end at the buffer of a facility whose space is not
    /// <see cref="SpaceState.Ready"/>, and the built ones that end at the buffer of a space being
    /// prepared. The second clause is only ever that space's supply line, since preparation builds
    /// nothing else and a line that touches a bare slot stays unbuilt until its space is ready.
    /// </summary>
    public static IReadOnlySet<ExecutorId> Lines(WorldSnapshot snapshot)
    {
        var unready = new HashSet<StorageId>();
        var preparing = new HashSet<StorageId>();
        foreach (var executor in snapshot.Executors)
        {
            switch (executor.Space.State)
            {
                case SpaceState.Bare:
                    unready.Add(executor.LocalStorage);
                    break;
                case SpaceState.Preparing:
                    unready.Add(executor.LocalStorage);
                    preparing.Add(executor.LocalStorage);
                    break;
            }
        }

        var drawn = new HashSet<ExecutorId>();
        foreach (var line in snapshot.Transports)
        {
            if ((!unready.Contains(line.From) && !unready.Contains(line.To))
                || (line.Built && preparing.Contains(line.To)))
            {
                drawn.Add(line.Id);
            }
        }

        return drawn;
    }

    /// <summary>
    /// Whether to draw a Launch Pad's clamp, which is when its space is ready: a craft is held on
    /// hull, and a pad whose hull is bare or being prepared has none to hold it on.
    /// </summary>
    public static bool Clamp(ExecutorState dock) => dock.Space.State == SpaceState.Ready;
}
