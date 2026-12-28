namespace Dimenship.Core.Content;

/// <summary>
/// What a weapon is (drone swarm spec, Decisions 3, 8 and 9), a bot's tool or what a drone is built with, and what one shot
/// of it does.
/// <para>
/// <see cref="BestRange"/> is the distance its flier circles a target at, and up to which a whole shot lands, in millimetres; from
/// there a shot falls evenly to nothing at <see cref="FarRange"/>. It fires once every <see cref="FireTicks"/>, for
/// <see cref="Damage"/>. <see cref="TurnSpeed"/> is how fast it can follow a target, in millionths of a radian a tick.
/// </para>
/// <para>
/// There is no chance to hit. A shot does what it would do on average, and the same shot always does the same: a roll would make
/// a trip flown again another trip, and no number of a replay could be explained.
/// </para>
/// </summary>
public sealed record WeaponPart(long BestRange, long FarRange, long Damage, long FireTicks, long TurnSpeed)
{
    /// <summary>A share that is the whole.</summary>
    private const long Whole = 1000;

    /// <summary>Whether a target is near enough to be fired at. At the very far range it is, and the shot does nothing.</summary>
    public bool Reaches(Flier shooter, Flier target) => shooter.At.DistanceTo(target.At) <= FarRange;

    /// <summary>
    /// What a shot does, from where the two are and how they go at one moment: the damage, less the range's share and the
    /// following's, each in permille and rounded down, and the product rounded down once. 0 for a target out of reach.
    /// <para>
    /// The gun follows the line between the two, so what counts is how fast that line turns: the speed across it, one flier's
    /// against the other's, over the distance. A shooter's own circling therefore spoils its aim as its target's does, and a
    /// target that comes straight on is followed whole however fast it is. The line times the velocity across it over the square
    /// of the line is that turning in radians, so no angle is worked out.
    /// </para>
    /// </summary>
    public long Hit(Flier shooter, Flier target)
    {
        var distance = shooter.At.DistanceTo(target.At);
        if (distance > FarRange)
        {
            return 0;
        }

        checked
        {
            return Damage * RangeShare(distance) * FollowingShare(shooter, target) / (Whole * Whole);
        }
    }

    private long RangeShare(long distance) =>
        distance <= BestRange ? Whole : (FarRange - distance) * Whole / (FarRange - BestRange);

    private long FollowingShare(Flier shooter, Flier target)
    {
        checked
        {
            var x = target.At.X - shooter.At.X;
            var y = target.At.Y - shooter.At.Y;
            var across = Math.Abs(
                x * (target.Velocity.Y - shooter.Velocity.Y) - y * (target.Velocity.X - shooter.Velocity.X));

            // Of a millionth and a permille, a thousandth is left. A target on the gun crosses nothing and is not divided by.
            return across == 0 ? Whole : Math.Min(Whole, TurnSpeed * (x * x + y * y) / (across * Whole));
        }
    }
}
