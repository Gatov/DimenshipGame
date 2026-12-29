using Dimenship.Core.Content;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Trips;

/// <summary>
/// What became of one bot of a crew (drone swarm spec, Decisions 4 to 6). <see cref="Left"/> is whether it ever left the craft,
/// <see cref="DownAt"/> the tick of the work it went down at, null for one that did not, and <see cref="Broken"/> what this trip
/// broke of it, by socket, in the order it did. What was broken as it left is in the build it left with, and not here, or a
/// report would tell an old break as news.
/// <para>
/// The roster is told of it when the craft docks and not before (drone swarm spec, Decision 18), by the step that lands the crew
/// (<see cref="SimulationEngine"/>, <c>Disembark</c>) and by nothing else.
/// </para>
/// </summary>
public sealed record BotOutcome(bool Left, long? DownAt, IReadOnlyList<BrokenPart> Broken)
{
    public bool Equals(BotOutcome? other) =>
        other is not null && Left == other.Left && DownAt == other.DownAt && Broken.SequenceEqual(other.Broken);

    public override int GetHashCode() => HashCode.Combine(Left, DownAt, Broken.Count);
}

/// <summary>
/// One shot (drone swarm spec, Decision 3): the tick it was fired, whether a drone fired it, the shooter's and the target's
/// place in their own crews, from 1, and what it did. It lands at the end of its tick, and may do nothing.
/// </summary>
public readonly record struct Shot(long At, bool ByDrone, int Shooter, int Target, long Damage);
