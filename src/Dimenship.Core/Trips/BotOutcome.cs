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
/// <para>
/// <paramref name="Shares"/> is what range and following left of it, kept as the gun worked them out: a replay that worked them out again
/// from the paths would be a second account of the gun, and could give another reason than the damage beside it.
/// </para>
/// </summary>
public readonly record struct Shot(long At, bool ByDrone, int Shooter, int Target, long Damage, ShotShares Shares);

/// <summary>
/// What is left of a shot's damage (drone swarm spec, Decisions 8 and 9), in permille, 1000 for nothing lost: <paramref name="Range"/> after
/// the distance has taken its part, and <paramref name="Following"/> after the gun has turned as fast as it can. What is <b>left</b> and not what was
/// taken, since the damage is the product of the two.
/// </summary>
public readonly record struct ShotShares(long Range, long Following);
