namespace Dimenship.Core.Content;

/// <summary>
/// How fast a flier goes and which way, in millimetres per tick along each axis. A type of its own beside
/// <see cref="FieldPoint"/>, or a velocity handed over where a place is wanted would compile and put the flier beside
/// the craft.
/// </summary>
public readonly record struct FieldVelocity(long X, long Y)
{
    /// <summary>
    /// The speed, rounded down. Checked, because a velocity past any a flier can have would otherwise wrap to a small
    /// speed and pass for a slow flier.
    /// </summary>
    public long Speed => checked(FieldPoint.Root(X * X + Y * Y));
}

/// <summary>
/// A bot or a drone that steers: where it is and how it is going, at one tick. The two are everything the next tick is
/// worked out from, so whoever keeps a flier's ticks can start again from any of them.
/// </summary>
public readonly record struct Flier(FieldPoint At, FieldVelocity Velocity)
{
    /// <summary>A flier standing at a place.</summary>
    public static Flier AtRest(FieldPoint at) => new(at, default);

    /// <summary>
    /// Whether the flier is at exactly this place and going nowhere. Exactly, because <see cref="Steering.Reach"/> puts
    /// it there: a caller that allowed a nearness of its own would have bots arrive that are still flying by.
    /// </summary>
    public bool IsAtRestAt(FieldPoint place) => At == place && Velocity == default;
}

/// <summary>
/// The second way of flying (<c>docs/superpowers/specs/2026-12-27-bots-fight-a-drone-swarm-design.md</c>, Decision 11): a
/// flier steps a tick at a time, bending its velocity toward the one it wants by no more than its acceleration.
/// <see cref="Flight"/> stays the way a flight from rest to rest is flown, which is planned whole and suits a rock that
/// does not move; a target that moves and circles back leaves nothing to plan.
/// <para>
/// Distances are in millimetres, speeds in millimetres per tick and accelerations in millimetres per tick per tick. No
/// angle is worked out, and every division rounds toward zero, so a mirrored flier flies the mirrored path. Rounding
/// down instead would make one side of a fight faster than the other.
/// </para>
/// <para>
/// Every sum is checked: one too large throws, and never wraps round into a flier beside the craft. Within the bounds
/// below none is. A trip is at most <see cref="FieldRules.LongestWork"/> ticks, so two fliers at
/// <see cref="FastestSpeed"/> are never further apart than 1.8 × 10^9 mm, whose square, 3.3 × 10^18, still fits a
/// <see cref="long"/>. A longer trip or a faster flier needs this looked at.
/// </para>
/// </summary>
public static class Steering
{
    /// <summary>
    /// The least acceleration a flier may have. Under it a wanted velocity can round to nothing on both axes, and the
    /// flier never moves.
    /// </summary>
    public const long LeastAcceleration = 100;

    /// <summary>The fastest any flier goes, a kilometre a tick, which keeps the sums inside a <see cref="long"/>.</summary>
    public const long FastestSpeed = 1_000_000;

    /// <summary>
    /// The top speed of a flier: what it reaches from rest in so many ticks, and never over <see cref="FastestSpeed"/>.
    /// One number of the site gives every flier's, so a heavier bot is slower to turn and slower flat out.
    /// </summary>
    public static long TopSpeed(long acceleration, long sprintTicks)
    {
        if (sprintTicks < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(sprintTicks), sprintTicks, "A flier takes 1 tick or more to reach its top speed.");
        }

        return Math.Min(FastestSpeed, checked(acceleration * sprintTicks));
    }

    /// <summary>
    /// The flier one tick later, on its way to a place where it comes to rest. It keeps the velocity it has and bends
    /// it, so a bot that turns for home in the middle of a circle needs no stop between the two.
    /// <para>
    /// It brakes by whole ticks: the speed it wants is the largest from which it can still stop in the distance left,
    /// counting the tick in hand. The root of twice the acceleration times the distance, which is right for time that
    /// flows, passes the place by a whole tick's flight. What the rounding leaves is closed by putting a flier that is
    /// within a tick's acceleration of its place, and slow enough to stop in a tick, there at rest; without it the
    /// flier would hunt round the place and never be found to have arrived.
    /// </para>
    /// </summary>
    public static Flier Reach(Flier flier, FieldPoint place, long acceleration, long topSpeed)
    {
        Check(flier, acceleration, topSpeed);
        checked
        {
            var (x, y) = (place.X - flier.At.X, place.Y - flier.At.Y);
            var distance = FieldPoint.Root(x * x + y * y);
            if (distance <= acceleration && flier.Velocity.Speed <= acceleration)
            {
                return Flier.AtRest(place);
            }

            if (distance == 0)
            {
                return Moved(flier, 0, 0, acceleration, topSpeed);
            }

            var stopping =
                (FieldPoint.Root(acceleration * acceleration + 8 * acceleration * distance) - acceleration) / 2;
            var speed = Math.Min(topSpeed, Math.Min(stopping, distance));
            return Moved(flier, x * speed / distance, y * speed / distance, acceleration, topSpeed);
        }
    }

    /// <summary>The flier a tick on: its velocity turned toward the one wanted, and its place moved by the new one.</summary>
    private static Flier Moved(Flier flier, long wantedX, long wantedY, long acceleration, long topSpeed)
    {
        var velocity = Toward(flier.Velocity, wantedX, wantedY, acceleration, topSpeed);
        return checked(new Flier(new FieldPoint(flier.At.X + velocity.X, flier.At.Y + velocity.Y), velocity));
    }

    /// <summary>
    /// One tick's turn of a velocity toward the one wanted: by no more than the acceleration, and never past the top
    /// speed.
    /// </summary>
    private static FieldVelocity Toward(
        FieldVelocity now, long wantedX, long wantedY, long acceleration, long topSpeed)
    {
        checked
        {
            var (x, y) = (wantedX - now.X, wantedY - now.Y);
            var change = FieldPoint.Root(x * x + y * y);
            if (change > acceleration)
            {
                (x, y) = (x * acceleration / change, y * acceleration / change);
            }

            (x, y) = (now.X + x, now.Y + y);
            var speed = FieldPoint.Root(x * x + y * y);
            return speed > topSpeed ? new(x * topSpeed / speed, y * topSpeed / speed) : new(x, y);
        }
    }

    /// <summary>
    /// Refuses numbers no flier can have, by name. Content could get any of them wrong, and a flier that never arrives
    /// would hang the launch that works its trip out.
    /// </summary>
    private static void Check(Flier flier, long acceleration, long topSpeed)
    {
        if (acceleration is < LeastAcceleration or > FieldRules.LongestDistance)
        {
            throw new ArgumentOutOfRangeException(
                nameof(acceleration),
                acceleration,
                $"A flier's acceleration is {LeastAcceleration} to {FieldRules.LongestDistance}.");
        }

        if (topSpeed < acceleration || topSpeed > FastestSpeed)
        {
            throw new ArgumentOutOfRangeException(
                nameof(topSpeed), topSpeed, $"A flier's top speed is its acceleration to {FastestSpeed}.");
        }

        if (flier.Velocity.Speed > topSpeed)
        {
            throw new ArgumentOutOfRangeException(
                nameof(flier), flier, $"A flier goes no faster than its top speed, {topSpeed}.");
        }
    }
}
