namespace Dimenship.Core.Content;

/// <summary>
/// What became of one bot of a crew (drone swarm spec, Decisions 4 to 6). <see cref="Left"/> is whether it ever left the craft,
/// <see cref="DownAt"/> the tick of the work it went down at, null for one that did not, and <see cref="Broken"/> what broke of
/// it, by socket, in the order it did.
/// <para>
/// The run says it and nobody applies it. Until the save has a word for a broken socket, a craft that docks puts every bot of
/// its trip back in the hangar whole.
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
