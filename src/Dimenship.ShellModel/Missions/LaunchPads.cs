using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// The vessel's Launch Pads: which there are, what each is called and which may be offered. Read off the snapshot, and apart from the
/// Missions panel's model, because the launch screen, the roster and a past trip's field name pads and have no monitor.
/// </summary>
public static class LaunchPads
{
    /// <summary>
    /// The pads, built or not, in declaration order, which is the order their feeds keep for good and
    /// the one place a pad's number (<c>PAD 1</c>) comes from. An unbuilt pad and one with no space yet count, or
    /// Launch Pad 2 would change its number on the day it is built.
    /// </summary>
    public static IReadOnlyList<ExecutorId> Of(WorldSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.Executors.Where(e => e.Type == FacilityType.MissionDock).Select(e => e.Id).ToList();
    }

    /// <summary>A pad's short name, <c>PAD 1</c>, by its place in <see cref="Of"/>.</summary>
    public static string NameOf(WorldSnapshot snapshot, ExecutorId pad) => $"PAD {Of(snapshot).ToList().IndexOf(pad) + 1}";

    /// <summary>
    /// The pads of <paramref name="pads"/> whose space is <see cref="SpaceState.Ready"/> in
    /// <paramref name="snapshot"/>, in the same order: the ones the console may offer (unfinished
    /// vessel spec, Decision 8). A pad that is bare hull, or being prepared, is a slot the player
    /// cannot build in yet, let alone launch from, and a monitor or command that named it would point
    /// at a plate the graph draws as nothing. A pad the snapshot does not carry is left out with them.
    /// On every vessel but the unfinished one each space is ready and this is <paramref name="pads"/>.
    /// <para>
    /// The pads' numbering (<c>PAD 1</c>, <c>PAD 2</c>) stays their place in <see cref="Of"/> and
    /// never this one's, so Launch Pad 2 keeps its number on the day its space is ready.
    /// </para>
    /// </summary>
    public static IReadOnlyList<ExecutorId> Ready(IReadOnlyList<ExecutorId> pads, WorldSnapshot snapshot) =>
        pads.Where(pad => snapshot.Executor(pad) is { Space.State: SpaceState.Ready }).ToList();
}
