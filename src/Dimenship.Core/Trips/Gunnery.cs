using Dimenship.Core.Content;

namespace Dimenship.Core.Trips;

/// <summary>
/// What a shot of a weapon does, between two that fly (drone swarm spec, Decisions 3, 8 and 9). It is the fight's and not
/// <see cref="WeaponPart"/>'s own, because a part of the rulebook that knew what a flier is could not be read without the whole trip.
/// <para>
/// There is no chance to hit. A shot does what it would do on average, and the same shot always does the same: a roll would make
/// a trip flown again another trip, and no number of a replay could be explained.
/// </para>
/// </summary>
public static class Gunnery
{
    /// <summary>A share that is the whole.</summary>
    private const long Whole = 1000;

    /// <summary>Whether a target is near enough to be fired at. At the very far range it is, and the shot does nothing.</summary>
    public static bool Reaches(this WeaponPart weapon, Flier shooter, Flier target) => shooter.At.DistanceTo(target.At) <= weapon.FarRange;

    /// <summary>
    /// What a shot does, from where the two are and how they go at one moment: the damage, less the range's share and the
    /// following's, each in permille and rounded down, and the product rounded down once. 0 for a target out of reach.
    /// </summary>
    public static long Hit(this WeaponPart weapon, Flier shooter, Flier target) => weapon.Hit(weapon.Shares(shooter, target));

    /// <summary>What a shot does that is left these shares of its damage.</summary>
    public static long Hit(this WeaponPart weapon, ShotShares shares)
    {
        checked
        {
            return weapon.Damage * shares.Range * shares.Following / (Whole * Whole);
        }
    }

    /// <summary>
    /// The two shares by themselves, which is the whole of why a shot did little.
    /// <para>
    /// The gun follows the line between the two, so what counts is how fast that line turns: the speed across it, one flier's
    /// against the other's, over the distance. A shooter's own circling therefore spoils its aim as its target's does, and a
    /// target that comes straight on is followed whole however fast it is. The line times the velocity across it over the square
    /// of the line is that turning in radians, so no angle is worked out.
    /// </para>
    /// </summary>
    public static ShotShares Shares(this WeaponPart weapon, Flier shooter, Flier target)
    {
        var distance = shooter.At.DistanceTo(target.At);

        // Out of reach the gun follows nothing, and a line of any length is not squared.
        return distance > weapon.FarRange
            ? new ShotShares(0, Whole)
            : new ShotShares(RangeShare(weapon, distance), FollowingShare(weapon, shooter, target));
    }

    private static long RangeShare(WeaponPart weapon, long distance) =>
        distance <= weapon.BestRange ? Whole : (weapon.FarRange - distance) * Whole / (weapon.FarRange - weapon.BestRange);

    private static long FollowingShare(WeaponPart weapon, Flier shooter, Flier target)
    {
        checked
        {
            var x = target.At.X - shooter.At.X;
            var y = target.At.Y - shooter.At.Y;
            var across = Math.Abs(
                x * (target.Velocity.Y - shooter.Velocity.Y) - y * (target.Velocity.X - shooter.Velocity.X));

            // Of a millionth and a permille, a thousandth is left. A target on the gun crosses nothing and is not divided by.
            return across == 0 ? Whole : Math.Min(Whole, weapon.TurnSpeed * (x * x + y * y) / (across * Whole));
        }
    }
}
